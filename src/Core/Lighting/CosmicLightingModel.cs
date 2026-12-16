using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Детерминированная модель космического освещения: суммирует вклады звёзд, отражённого света
/// тел и локальных источников в точке пространства с учётом затмений и атмосферы.
/// </summary>
/// <remarks>
/// <para>
/// Вход — <see cref="LightingContext"/> (сцена: звёзды, отражающие тела, локальные источники,
/// окклюдеры, атмосфера), позиция точки (AU), нормаль поверхности (единичный вектор) и игровое
/// время (с). Выход — <see cref="LightingSample"/> с направлением/цветом/интенсивностью,
/// ambient, тенями, фазами день-ночь, атмосферной передачей и рекомендацией экспозиции.
/// </para>
/// <para>
/// Физика Phase 0 (см. <c>docs/cosmic-lighting-phase0.md</c>):
/// звёзды — закон обратных квадратов <c>E = L/(4πd²)</c> и световая отдача по спектру;
/// затмения — пересечение угловых дисков звезды и сферического окклюдера;
/// отражённый свет — ламбертовский диск/кольцо с фазовой функцией;
/// локальные источники — <c>Ev = I/d²</c>; атмосфера — <see cref="AtmosphericLighting"/>.
/// </para>
/// <para>
/// Класс не хранит изменяемого состояния: экземпляр кэширует только нормализованный контекст и
/// световую отдачу звёзд (интеграл Планка), поэтому выборки воспроизводимы и потокобезопасны.
/// </para>
/// </remarks>
public sealed class CosmicLightingModel
{
    /// <summary>Минимальное расстояние до точечного источника, м (защита от бесконечности).</summary>
    public const double MinDistanceMeters = 1.0;

    /// <summary>Опорная освещённость для экспозиционной величины EV100, лк (формула <c>EV = log₂(Ev / 2.5)</c>).</summary>
    public const double ExposureReferenceLux = 2.5;

    /// <summary>Минимальная экспозиционная величина, EV.</summary>
    public const double MinExposureEv = -15.0;

    /// <summary>Максимальная экспозиционная величина, EV.</summary>
    public const double MaxExposureEv = 30.0;

    /// <summary>
    /// Порог «практически темно», лк: вклады и признак <c>HasLight</c> ниже порога считаются шумом
    /// (например, отражённый свет тела в новолуние).
    /// </summary>
    public const double MinimumLightLux = 1.0e-6;

    private readonly LightingContext _context;
    private readonly double[] _starEfficacy;

    /// <summary>Создаёт модель для сцены; <see langword="null"/> трактуется как пустая сцена.</summary>
    /// <param name="context">Сцена освещения.</param>
    public CosmicLightingModel(LightingContext? context)
    {
        _context = (context ?? LightingContext.Empty).Clamped();
        _starEfficacy = new double[_context.Stars.Count];
        for (int i = 0; i < _context.Stars.Count; i++)
        {
            StarLightSource star = _context.Stars[i];
            _starEfficacy[i] = star.IsEmitting ? star.Profile.LuminousEfficacyLmPerW : 0.0;
        }
    }

    /// <summary>Нормализованный контекст сцены, с которым работает модель.</summary>
    public LightingContext Context => _context;

    /// <summary>Освещённость солнечным полднем на 1 AU, лк (опорная единица относительной интенсивности).</summary>
    public static double SunNoonIlluminanceLux => StarLightProfile.SolarIlluminanceLux;

    /// <summary>Экспозиционная величина солнечного полдня на 1 AU, EV100.</summary>
    public static double SunNoonExposureEv => ExposureEvFor(SunNoonIlluminanceLux);

    /// <summary>
    /// Разовая выборка освещения для сцены (создаёт модель; для многократных выборок переиспользуйте экземпляр).
    /// </summary>
    /// <param name="context">Сцена освещения.</param>
    /// <param name="positionAu">Позиция точки в системе координат сцены, AU.</param>
    /// <param name="normal">Нормаль поверхности в точке (единичный вектор; нулевая — авто).</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static LightingSample Sample(LightingContext? context, Vector3D positionAu, Vector3D normal, double timeSeconds)
        => new CosmicLightingModel(context).Sample(positionAu, normal, timeSeconds);

    /// <summary>Выборка освещения в точке в момент <paramref name="timeSeconds"/>.</summary>
    /// <param name="positionAu">Позиция точки в системе координат сцены, AU.</param>
    /// <param name="normal">Нормаль поверхности (единичный вектор; нулевая — авто по ближайшему телу/радиусу).</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public LightingSample Sample(Vector3D positionAu, Vector3D normal, double timeSeconds)
    {
        LightingContext ctx = _context;
        LightingSettings settings = ctx.Settings;
        Vector3D position = LightingMath.IsFinite(positionAu) ? positionAu : Vector3D.Zero;
        double time = double.IsFinite(timeSeconds) ? timeSeconds : 0.0;
        Vector3D resolvedNormal = ResolveNormal(ctx, position, normal);

        var raw = new List<LightContribution>(8);
        double starReflectedLux = 0.0;
        double directIrradiance = 0.0;
        double localLux = 0.0;

        bool hasPrimaryStar = false;
        double primaryLuxUnattenuated = 0.0;
        double primaryVisibility = 1.0;
        double primaryTemperatureK = 0.0;
        Vector3D primaryDirection = resolvedNormal;
        LightingRgb primaryColor = LightingRgb.White;

        // 1. Прямой свет звёзд (обратный квадрат, активность, затмения).
        IReadOnlyList<StarLightSource> stars = ctx.Stars;
        for (int i = 0; i < stars.Count; i++)
        {
            StarLightSource star = stars[i];
            StarLightProfile profile = star.Profile;
            if (profile is null || !star.IsEmitting)
            {
                continue;
            }

            Vector3D delta = star.PositionAu - position;
            double distanceAu = LightingMath.SafeLength(delta);
            Vector3D direction = distanceAu > LightingMath.Epsilon
                ? new Vector3D(delta.X / distanceAu, delta.Y / distanceAu, delta.Z / distanceAu)
                : resolvedNormal;
            double activity = profile.Activity.ModulationFactor(time);
            double distanceMeters = Math.Max(distanceAu * StarLightProfile.AuMeters, MinDistanceMeters);
            double irradiance = profile.IrradianceWPerM2(distanceMeters) * activity;
            double efficacy = _starEfficacy[i];
            double lux = irradiance * efficacy;
            if (!(lux > 0.0) || !double.IsFinite(lux))
            {
                continue;
            }

            double visibility = settings.EnableEclipses
                ? EclipseVisibility(position, direction, distanceAu, profile, ctx.Occluders, ctx.Reflectors)
                : 1.0;
            LightingRgb color = profile.Color.Normalized();
            if (!(color.MaxChannel > LightingMath.Epsilon))
            {
                continue;
            }

            if (lux > primaryLuxUnattenuated)
            {
                primaryLuxUnattenuated = lux;
                primaryVisibility = visibility;
                primaryDirection = direction;
                primaryColor = color;
                primaryTemperatureK = profile.ColorTemperatureK;
                hasPrimaryStar = true;
            }

            double visibleLux = lux * visibility;
            if (visibleLux > 0.0)
            {
                raw.Add(new LightContribution
                {
                    Kind = LightContributionKind.Star,
                    Name = star.Name,
                    Direction = direction,
                    Color = color,
                    Intensity = visibleLux / StarLightProfile.SolarIlluminanceLux,
                    IlluminanceLux = visibleLux,
                    Visibility01 = visibility,
                });
                starReflectedLux += visibleLux;
                directIrradiance += irradiance * visibility;
            }
        }

        // 2. Отражённый свет планет, лун и колец.
        if (settings.EnableReflectedLight && ctx.Reflectors.Count > 0)
        {
            EvaluateReflectors(ctx, position, time, raw, ref starReflectedLux);
        }

        // 3. Локальные источники (станции, корабли, двигатели, эмиссия).
        IReadOnlyList<LocalLightSource> localLights = ctx.LocalLights;
        for (int i = 0; i < localLights.Count; i++)
        {
            LocalLightSource light = localLights[i];
            if (!(light.LuminousIntensityCandela > 0.0))
            {
                continue;
            }

            Vector3D delta = light.PositionAu - position;
            double distanceAu = LightingMath.SafeLength(delta);
            Vector3D direction = distanceAu > LightingMath.Epsilon
                ? new Vector3D(delta.X / distanceAu, delta.Y / distanceAu, delta.Z / distanceAu)
                : resolvedNormal;
            double distanceMeters = Math.Max(distanceAu * StarLightProfile.AuMeters, MinDistanceMeters);
            double lux = light.LuminousIntensityCandela / (distanceMeters * distanceMeters);
            if (light.RangeAu > 0.0)
            {
                double rangeMeters = light.RangeAu * StarLightProfile.AuMeters;
                if (!(rangeMeters > 0.0) || distanceMeters >= rangeMeters)
                {
                    continue;
                }

                double ratio = distanceMeters / rangeMeters;
                double fade = 1.0 - (ratio * ratio);
                lux *= fade * fade;
            }

            if (!(lux > 0.0) || !double.IsFinite(lux))
            {
                continue;
            }

            LightingRgb color = light.Color.Normalized();
            if (!(color.MaxChannel > LightingMath.Epsilon))
            {
                color = LightingRgb.White;
            }

            raw.Add(new LightContribution
            {
                Kind = LightContributionKind.Local,
                Name = light.Name,
                Direction = direction,
                Color = color,
                Intensity = lux / StarLightProfile.SolarIlluminanceLux,
                IlluminanceLux = lux,
                Visibility01 = 1.0,
            });
            localLux += lux;
        }

        // 4. Геометрия главного светила, сумерки, фаза суток и атмосферная передача.
        double elevationDegrees;
        AtmosphericTransfer transfer;
        if (hasPrimaryStar)
        {
            double sinElevation = LightingMath.ClampCosine(Vector3D.Dot(resolvedNormal, primaryDirection));
            elevationDegrees = Math.Asin(sinElevation) * (180.0 / Math.PI);
            transfer = AtmosphericLighting.Compute(
                ctx.Atmosphere,
                ctx.SurfaceAltitudeKm,
                elevationDegrees,
                settings.EnableAtmosphericScattering);
        }
        else
        {
            elevationDegrees = -90.0;
            transfer = AtmosphericTransfer.Vacuum with { ElevationDegrees = -90.0 };
        }

        double extinction = transfer.HasAtmosphere
            ? LightingMath.ClampFinite(transfer.Transmission.Luminance, 0.0, 1.0, 1.0)
            : 1.0;
        double attenuatedStarReflectedLux = starReflectedLux * extinction;
        double attenuatedIrradiance = directIrradiance * extinction;
        double totalLux = attenuatedStarReflectedLux + localLux;

        // 5. Применяем атмосферное ослабление к звездным и отражённым вкладам, сортируем по яркости.
        var contributions = new List<LightContribution>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
        {
            LightContribution item = raw[i];
            if (item.Kind != LightContributionKind.Local && extinction < 1.0)
            {
                item = item with
                {
                    Intensity = item.Intensity * extinction,
                    IlluminanceLux = item.IlluminanceLux * extinction,
                };
            }

            contributions.Add(item);
        }

        SortByIntensityDescending(contributions);
        int maxContributions = Math.Max(1, settings.MaxContributions);
        if (contributions.Count > maxContributions)
        {
            contributions.RemoveRange(maxContributions, contributions.Count - maxContributions);
        }

        LightContribution? dominant = contributions.Count > 0 ? contributions[0] : null;
        bool hasLight = totalLux > MinimumLightLux && double.IsFinite(totalLux);

        // 6. День/ночь, тени, ambient.
        double dayFactor = hasPrimaryStar
            ? AtmosphericLighting.SurfaceDayFactor01(elevationDegrees, settings.TwilightWidthDegrees)
            : 0.0;
        DayPhase phase = hasPrimaryStar
            ? AtmosphericLighting.PhaseForElevation(elevationDegrees)
            : DayPhase.Night;
        double shadowStrength = hasPrimaryStar ? primaryVisibility * dayFactor : 0.0;
        Vector3D shadowDirection = hasPrimaryStar
            ? new Vector3D(-primaryDirection.X, -primaryDirection.Y, -primaryDirection.Z)
            : Vector3D.Zero;

        LightingRgb ambient = (ctx.AmbientBaseColor * settings.NightAmbientScale01).Sanitized();
        double skyBrightness = 0.0;
        LightingRgb skyColor = LightingRgb.Zero;
        if (transfer.HasAtmosphere)
        {
            double primaryRelative = Math.Clamp(primaryLuxUnattenuated / StarLightProfile.SolarIlluminanceLux, 0.0, 1.0);
            double skyDrive = transfer.SkyBrightness01 * primaryRelative * (0.35 + (0.65 * dayFactor));
            skyBrightness = LightingMath.ClampFinite(skyDrive, 0.0, 1.0, 0.0);
            skyColor = transfer.SkyColor.Normalized();
            ambient += skyColor * (0.20 * skyDrive);
        }

        ambient = new LightingRgb(
            LightingMath.ClampFinite(ambient.R, 0.0, 10.0, 0.0),
            LightingMath.ClampFinite(ambient.G, 0.0, 10.0, 0.0),
            LightingMath.ClampFinite(ambient.B, 0.0, 10.0, 0.0));
        double ambientIntensity = ambient.Luminance;

        // 7. Рекомендация экспозиции.
        double exposureLux = Math.Max(totalLux, 1.0e-4);
        double recommendedEv = ExposureEvFor(exposureLux);
        double compensation = Math.Clamp(
            (SunNoonExposureEv - recommendedEv) + settings.ExposureBiasEv,
            -20.0,
            30.0);

        double dominantTemperatureK = dominant is null
            ? 0.0
            : (dominant.Kind == LightContributionKind.Local ? 0.0 : primaryTemperatureK);

        return new LightingSample
        {
            HasLight = hasLight,
            Direction = dominant is not null ? dominant.Direction : resolvedNormal,
            Color = dominant is not null ? dominant.Color : LightingRgb.White,
            Intensity = LightingMath.Safe(totalLux / StarLightProfile.SolarIlluminanceLux),
            IlluminanceLux = LightingMath.Safe(totalLux),
            IrradianceWPerM2 = LightingMath.Safe(attenuatedIrradiance),
            AmbientColor = ambient,
            AmbientIntensity = LightingMath.Safe(ambientIntensity),
            SunElevationDegrees = elevationDegrees,
            DayFactor01 = dayFactor,
            Phase = phase,
            ShadowStrength01 = shadowStrength,
            ShadowDirection = shadowDirection,
            AtmosphericTransmission = transfer.Transmission,
            OpticalDepth = transfer.OpticalDepth,
            AirMass = transfer.AirMass,
            RefractionDegrees = transfer.RefractionDegrees,
            SkyColor = skyColor,
            SkyBrightness01 = skyBrightness,
            Twilight01 = transfer.Twilight01,
            RecommendedExposureEv = recommendedEv,
            ExposureCompensationEv = compensation,
            DominantColorTemperatureK = dominantTemperatureK,
            Contributions = contributions.Count == 0 ? Array.Empty<LightContribution>() : contributions,
        };
    }

    /// <summary>
    /// Выборка освещения в точке без явной нормали: нормаль выводится из ближайшего отражающего
    /// тела (радиально от его центра), иначе из положения относительно начала координат.
    /// </summary>
    /// <param name="positionAu">Позиция точки, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public LightingSample Sample(Vector3D positionAu, double timeSeconds)
        => Sample(positionAu, Vector3D.Zero, timeSeconds);

    /// <summary>
    /// Доля площади диска A, перекрытая диском B (пересечение двух кругов), 0..1.
    /// </summary>
    /// <param name="radiusA">Угловой радиус перекрываемого диска (например, звезды) &gt; 0.</param>
    /// <param name="radiusB">Угловой радиус перекрывающего диска (окклюдера) &gt; 0.</param>
    /// <param name="separation">Угловое расстояние между центрами дисков (в тех же единицах).</param>
    public static double DiscOverlapFraction(double radiusA, double radiusB, double separation)
    {
        if (!double.IsFinite(radiusA) || !double.IsFinite(radiusB) || !double.IsFinite(separation))
        {
            return 0.0;
        }

        if (!(radiusA > 0.0) || !(radiusB > 0.0))
        {
            return 0.0;
        }

        double d = Math.Abs(separation);
        if (d >= radiusA + radiusB)
        {
            return 0.0;
        }

        if (d <= Math.Abs(radiusA - radiusB))
        {
            if (radiusB >= radiusA)
            {
                return 1.0;
            }

            double ratio = radiusB / radiusA;
            return ratio * ratio;
        }

        double d2 = d * d;
        double a2 = radiusA * radiusA;
        double b2 = radiusB * radiusB;
        double cosA = LightingMath.ClampCosine((d2 + a2 - b2) / (2.0 * d * radiusA));
        double cosB = LightingMath.ClampCosine((d2 + b2 - a2) / (2.0 * d * radiusB));
        double term1 = a2 * Math.Acos(cosA);
        double term2 = b2 * Math.Acos(cosB);
        double product = (-d + radiusA + radiusB) * (d + radiusA - radiusB) * (d - radiusA + radiusB) * (d + radiusA + radiusB);
        double term3 = 0.5 * Math.Sqrt(Math.Max(0.0, product));
        double overlap = term1 + term2 - term3;
        double fraction = overlap / (Math.PI * a2);
        return double.IsFinite(fraction) ? Math.Clamp(fraction, 0.0, 1.0) : 0.0;
    }

    /// <summary>
    /// Фазовая функция сферы Ламберта: <c>Φ(α) = (sin α + (π − α)·cos α) / π</c>, 0..1
    /// (1 — полная фаза, 0 — новолуние/затмение тела).
    /// </summary>
    /// <param name="phaseAngleRadians">Фазовый угол (звезда — тело — наблюдатель), радианы.</param>
    public static double LambertPhase(double phaseAngleRadians)
    {
        if (!double.IsFinite(phaseAngleRadians))
        {
            return 0.0;
        }

        double angle = Math.Clamp(phaseAngleRadians, 0.0, Math.PI);
        double value = (Math.Sin(angle) + ((Math.PI - angle) * Math.Cos(angle))) / Math.PI;
        return Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>
    /// Экспозиционная величина EV100 по освещённости: <c>EV = log₂(Ev / 2.5)</c>, ограничена [−15, 30].
    /// </summary>
    /// <param name="illuminanceLux">Освещённость, лк.</param>
    public static double ExposureEvFor(double illuminanceLux)
    {
        double lux = double.IsFinite(illuminanceLux) ? Math.Max(illuminanceLux, 1.0e-4) : 1.0e-4;
        double ev = Math.Log2(lux / ExposureReferenceLux);
        return double.IsFinite(ev) ? Math.Clamp(ev, MinExposureEv, MaxExposureEv) : MinExposureEv;
    }

    private void EvaluateReflectors(
        LightingContext ctx,
        Vector3D position,
        double time,
        List<LightContribution> raw,
        ref double starReflectedLux)
    {
        IReadOnlyList<ReflectedLightSource> reflectors = ctx.Reflectors;
        IReadOnlyList<StarLightSource> stars = ctx.Stars;
        for (int r = 0; r < reflectors.Count; r++)
        {
            ReflectedLightSource body = reflectors[r];
            if (!(body.RadiusAu > 0.0))
            {
                continue;
            }

            double reflectingRadiusSquared = body.EffectiveReflectingRadiusSquared();
            if (!(reflectingRadiusSquared > 0.0) || !(body.Albedo > 0.0))
            {
                continue;
            }

            Vector3D toObserver = position - body.PositionAu;
            double observerDistanceAu = LightingMath.SafeLength(toObserver);
            // Точка на поверхности/внутри тела не освещается отражённым светом самого тела;
            // вблизи поверхности (до 5% радиуса) вклад плавно гасится, чтобы не было скачка на грунте.
            if (!(observerDistanceAu > body.RadiusAu))
            {
                continue;
            }

            double surfaceFade = LightingMath.SmoothStep01(((observerDistanceAu / body.RadiusAu) - 1.0) / 0.05);
            if (!(surfaceFade > 0.0))
            {
                continue;
            }

            double bodyLux = 0.0;
            LightingRgb bodyColorSum = LightingRgb.Zero;
            Vector3D bodyStarDirection = Vector3D.Zero;
            double brightestAtBody = 0.0;
            for (int i = 0; i < stars.Count; i++)
            {
                StarLightSource star = stars[i];
                StarLightProfile profile = star.Profile;
                if (profile is null || !star.IsEmitting)
                {
                    continue;
                }

                Vector3D fromBody = star.PositionAu - body.PositionAu;
                double starDistanceAu = LightingMath.SafeLength(fromBody);
                if (!(starDistanceAu > LightingMath.Epsilon))
                {
                    continue;
                }

                double starDistanceMeters = Math.Max(starDistanceAu * StarLightProfile.AuMeters, MinDistanceMeters);
                double luxAtBody = profile.IrradianceWPerM2(starDistanceMeters)
                    * _starEfficacy[i]
                    * profile.Activity.ModulationFactor(time);
                if (!(luxAtBody > 0.0) || !double.IsFinite(luxAtBody))
                {
                    continue;
                }

                LightingRgb color = profile.Color.Normalized();
                bodyLux += luxAtBody;
                bodyColorSum += color * luxAtBody;
                if (luxAtBody > brightestAtBody)
                {
                    brightestAtBody = luxAtBody;
                    bodyStarDirection = new Vector3D(
                        fromBody.X / starDistanceAu,
                        fromBody.Y / starDistanceAu,
                        fromBody.Z / starDistanceAu);
                }
            }

            if (!(bodyLux > 0.0) || !double.IsFinite(bodyLux) || !(brightestAtBody > 0.0))
            {
                continue;
            }

            Vector3D observerDirection = new(
                toObserver.X / observerDistanceAu,
                toObserver.Y / observerDistanceAu,
                toObserver.Z / observerDistanceAu);
            double cosPhase = LightingMath.ClampCosine(Vector3D.Dot(bodyStarDirection, observerDirection));
            double phase = LambertPhase(Math.Acos(cosPhase));
            double reflectedLux = bodyLux * body.Albedo * phase * reflectingRadiusSquared * surfaceFade / (observerDistanceAu * observerDistanceAu);
            if (!(reflectedLux > MinimumLightLux) || !double.IsFinite(reflectedLux))
            {
                continue;
            }

            LightingRgb bodyColor = bodyColorSum.MaxChannel > LightingMath.Epsilon
                ? bodyColorSum.Normalized()
                : LightingRgb.White;
            Vector3D directionToBody = new(-observerDirection.X, -observerDirection.Y, -observerDirection.Z);
            raw.Add(new LightContribution
            {
                Kind = LightContributionKind.Reflected,
                Name = body.Name,
                Direction = directionToBody,
                Color = bodyColor,
                Intensity = reflectedLux / StarLightProfile.SolarIlluminanceLux,
                IlluminanceLux = reflectedLux,
                Visibility01 = 1.0,
            });
            starReflectedLux += reflectedLux;
        }
    }

    private static double EclipseVisibility(
        Vector3D position,
        Vector3D toStarDirection,
        double starDistanceAu,
        StarLightProfile profile,
        IReadOnlyList<LightOccluder> occluders,
        IReadOnlyList<ReflectedLightSource> reflectors)
    {
        if (occluders.Count == 0 && reflectors.Count == 0)
        {
            return 1.0;
        }

        double starDistanceMeters = Math.Max(starDistanceAu * StarLightProfile.AuMeters, MinDistanceMeters);
        double starAngular = profile.AngularRadiusRadians(starDistanceMeters);
        if (!(starAngular > 0.0) || starAngular >= Math.PI * 0.5)
        {
            return 1.0;
        }

        double visibility = 1.0;
        for (int i = 0; i < occluders.Count && visibility > 0.0; i++)
        {
            LightOccluder occluder = occluders[i];
            visibility *= OccluderFactor(
                position,
                toStarDirection,
                starDistanceAu,
                starAngular,
                occluder.PositionAu,
                occluder.RadiusAu,
                transparency: occluder.Transparency01);
        }

        // Отражающие тела (планеты, луны) сами заслоняют свет звёзд: это даёт горизонт/ночь на
        // поверхности, закатное покрытие диска светила и планетарные затмения с орбиты.
        for (int i = 0; i < reflectors.Count && visibility > 0.0; i++)
        {
            ReflectedLightSource body = reflectors[i];
            visibility *= OccluderFactor(
                position,
                toStarDirection,
                starDistanceAu,
                starAngular,
                body.PositionAu,
                body.IsRing ? 0.0 : body.RadiusAu,
                0.0);
        }

        return Math.Clamp(visibility, 0.0, 1.0);
    }

    private static double OccluderFactor(
        Vector3D position,
        Vector3D toStarDirection,
        double starDistanceAu,
        double starAngular,
        Vector3D occluderPosition,
        double occluderRadiusAu,
        double transparency)
    {
        if (!(occluderRadiusAu > 0.0) || !(occluderRadiusAu <= LightOccluder.MaxRadiusAu) || transparency >= 1.0)
        {
            return 1.0;
        }

        Vector3D delta = occluderPosition - position;
        double occluderDistanceAu = LightingMath.SafeLength(delta);
        if (!(occluderDistanceAu > LightingMath.Epsilon) || occluderDistanceAu >= starDistanceAu)
        {
            return 1.0;
        }

        double cosAngle = LightingMath.ClampCosine(Vector3D.Dot(
            toStarDirection,
            new Vector3D(delta.X / occluderDistanceAu, delta.Y / occluderDistanceAu, delta.Z / occluderDistanceAu)));
        if (cosAngle <= 0.0)
        {
            return 1.0;
        }

        double separation = Math.Acos(cosAngle);
        double occluderAngular = occluderDistanceAu <= occluderRadiusAu
            ? Math.PI * 0.5
            : Math.Asin(Math.Clamp(occluderRadiusAu / occluderDistanceAu, 0.0, 1.0));
        if (separation >= starAngular + occluderAngular)
        {
            return 1.0;
        }

        double coverage = DiscOverlapFraction(starAngular, occluderAngular, separation);
        double opacity = 1.0 - LightingMath.ClampFinite(transparency, 0.0, 1.0, 0.0);
        return Math.Clamp(1.0 - (coverage * opacity), 0.0, 1.0);
    }

    private static Vector3D ResolveNormal(LightingContext ctx, Vector3D position, Vector3D normal)
    {
        if (LightingMath.IsFinite(normal))
        {
            double length = normal.Length;
            if (length > LightingMath.Epsilon && double.IsFinite(length))
            {
                return new Vector3D(normal.X / length, normal.Y / length, normal.Z / length);
            }
        }

        double bestDistance = double.MaxValue;
        Vector3D fallback = Vector3D.Zero;
        bool found = false;
        IReadOnlyList<ReflectedLightSource> reflectors = ctx.Reflectors;
        for (int i = 0; i < reflectors.Count; i++)
        {
            Vector3D delta = position - reflectors[i].PositionAu;
            double distance = LightingMath.SafeLength(delta);
            if (distance > LightingMath.Epsilon && distance < bestDistance)
            {
                bestDistance = distance;
                fallback = new Vector3D(delta.X / distance, delta.Y / distance, delta.Z / distance);
                found = true;
            }
        }

        if (found)
        {
            return fallback;
        }

        double radial = LightingMath.SafeLength(position);
        if (radial > LightingMath.Epsilon)
        {
            return new Vector3D(position.X / radial, position.Y / radial, position.Z / radial);
        }

        return new Vector3D(0.0, 1.0, 0.0);
    }

    private static void SortByIntensityDescending(List<LightContribution> items)
    {
        // Устойчивая сортировка вставками: детерминированный порядок при равных интенсивностях.
        for (int i = 1; i < items.Count; i++)
        {
            LightContribution current = items[i];
            int j = i - 1;
            while (j >= 0 && items[j].Intensity < current.Intensity)
            {
                items[j + 1] = items[j];
                j--;
            }

            items[j + 1] = current;
        }
    }
}
