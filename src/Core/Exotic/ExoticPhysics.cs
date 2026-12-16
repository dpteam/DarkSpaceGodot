using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Exotic;

/// <summary>
/// Детерминированная физика экзотических объектов Phase 0: чёрные дыры, пульсары/магнетары,
/// кварковые звёзды, газовые гиганты и активные звёзды.
/// </summary>
/// <remarks>
/// <para>
/// Единицы согласованы с физикой V2: длина — AU, время — игровые секунды (κ = 52 596,
/// один земной год = 600 игровых секунд), масса — массы Солнца, гравитационный параметр
/// <c>μ = M/M☉ · ScaleModelV2.MuSun</c> (AU³/с²). Для радиации, температуры диска и атмосферы
/// используются физические константы СИ с явным пересчётом AU↔м и κ при переходе от физического
/// времени к игровому: <c>dM/dt_игра = κ · dM/dt_физ</c>, <c>L = η·(Ṁ_игра/κ)·c²</c>,
/// доза за игровую секунду = физическая мощность дозы × κ (сведено в коэффициент
/// <see cref="DoseRateSvPerGameSecondPerFlux"/>).
/// </para>
/// <para>
/// Пространственные аргументы методов — положение относительно центра объекта в AU.
/// Все функции чистые, без состояния, без внешнего RNG и без обращений ко времени системы;
/// детерминизм зависит только от аргументов и констант модуля.
/// </para>
/// </remarks>
public static partial class ExoticPhysics
{
    /// <summary>Светимость Солнца, Вт (IAU 2015 nominal).</summary>
    public const double SolarLuminosityW = 3.828e26;

    /// <summary>Гравитационная постоянная СИ, м³·кг⁻¹·с⁻² (CODATA 2018).</summary>
    public const double GravitationalConstantSi = 6.67430e-11;

    /// <summary>Скорость света в вакууме, м/с.</summary>
    public const double SpeedOfLightMps = 299_792_458.0;

    /// <summary>Постоянная Стефана — Больцмана, Вт·м⁻²·К⁻⁴.</summary>
    public const double StefanBoltzmannSi = 5.670374419e-8;

    /// <summary>Длина 1 AU в метрах.</summary>
    public const double AuMeters = ScaleModelV2.AuKm * 1000.0;

    /// <summary>Масса Солнца в килограммах (совпадает с <see cref="ScaleModelV2.SolarMassKg"/>).</summary>
    public const double SolarMassKg = ScaleModelV2.SolarMassKg;

    /// <summary>Множитель сжатия времени κ (игровых секунд в земном году — 600).</summary>
    public const double SecondsPerGameSecond = ScaleModelV2.SecondsPerGameSecond;

    /// <summary>Радиус Шварцшильда на одну массу Солнца: 2GM☉/c² ≈ 2.95325 км.</summary>
    public const double SchwarzschildRadiusKmPerSolarMass =
        2.0 * GravitationalConstantSi * SolarMassKg / (SpeedOfLightMps * SpeedOfLightMps) / 1000.0;

    /// <summary>Длина корабля по умолчанию для оценки приливного растяжения, км (50 м).</summary>
    public const double DefaultShipLengthKm = 0.05;

    /// <summary>Длина корабля по умолчанию для оценки приливного растяжения, AU.</summary>
    public const double DefaultShipLengthAu = DefaultShipLengthKm / ScaleModelV2.AuKm;

    /// <summary>
    /// Мощность дозы, Зв за игровую секунду, на 1 Вт/м² потока радиации.
    /// </summary>
    /// <remarks>
    /// Игровой коэффициент: поглощённая энергия на единицу потока, переведённая в эквивалентную
    /// дозу и умноженная на κ (1 игровая секунда = 52 596 физических секунд). При 1 AU от
    /// G-звезды (≈1361 Вт/м²) даёт ≈1.36e-5 Зв/игровую с (уровень Low).
    /// </remarks>
    public const double DoseRateSvPerGameSecondPerFlux = 1.0e-8;

    /// <summary>Порог дозы для уровня Low, Зв/игровую с.</summary>
    public const double RadiationLowDoseRate = 1.0e-5;

    /// <summary>Порог дозы для уровня Moderate, Зв/игровую с.</summary>
    public const double RadiationModerateDoseRate = 1.0e-4;

    /// <summary>Порог дозы для уровня High, Зв/игровую с.</summary>
    public const double RadiationHighDoseRate = 1.0e-3;

    /// <summary>Порог дозы для уровня Critical, Зв/игровую с.</summary>
    public const double RadiationCriticalDoseRate = 1.0e-2;

    /// <summary>Порог дозы для уровня Lethal, Зв/игровую с.</summary>
    public const double RadiationLethalDoseRate = 1.0e-1;

    /// <summary>Порог приливного ускорения поперёк корабля для уровня Low, g.</summary>
    public const double TidalLowG = 0.01;

    /// <summary>Порог приливного ускорения поперёк корабля для уровня Moderate, g.</summary>
    public const double TidalModerateG = 0.1;

    /// <summary>Порог приливного ускорения поперёк корабля для уровня High, g.</summary>
    public const double TidalHighG = 1.0;

    /// <summary>Порог спагеттификации: приливное ускорение поперёк корабля длиной по умолчанию, g.</summary>
    public const double SpaghettificationTidalAccelerationG = 10.0;

    /// <summary>Порог гравитации для уровня High и флага HighGravity, g.</summary>
    public const double GravityHighG = 6.0;

    /// <summary>Порог магнитного поля для уровня High, тесла.</summary>
    public const double MagneticHighTesla = 1.0e4;

    /// <summary>Порог магнитного поля для уровня Critical, тесла.</summary>
    public const double MagneticCriticalTesla = 1.0e8;

    /// <summary>Порог магнитного поля для уровня Lethal, тесла.</summary>
    public const double MagneticLethalTesla = 1.0e10;

    /// <summary>Порог плотности атмосферы газового гиганта для уровня High, кг/м³.</summary>
    public const double AtmosphereHighDensityKgM3 = 0.1;

    /// <summary>Порог плотности атмосферы газового гиганта для уровня Moderate, кг/м³.</summary>
    public const double AtmosphereModerateDensityKgM3 = 0.01;

    /// <summary>Давление атмосферы газового гиганта, начиная с которого опасность Critical, Па.</summary>
    public const double AtmosphereCriticalPressurePascal = 1.0e7;

    /// <summary>Давление атмосферы газового гиганта, начиная с которого опасность Lethal, Па.</summary>
    public const double AtmosphereLethalPressurePascal = 1.0e9;

    /// <summary>Порог динамического давления звёздного ветра для флага опасности, Па.</summary>
    public const double StellarWindHazardPressurePascal = 1.0e-5;

    /// <summary>Минимальная интенсивность вспышки, при которой выставляется флаг Flare.</summary>
    public const double FlareHazardIntensity01 = 0.5;

    /// <summary>Вспомогательный минимальный радиус для регуляризации полей в центре, AU.</summary>
    private const double MinimumRadiusAu = 1.0e-15;

    /// <summary>Радиус Шварцшильда r_s = 2GM/c² для массы в массах Солнца, км.</summary>
    /// <param name="massSolar">Масса в массах Солнца (положительная и конечная).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если масса не положительна или не конечна.</exception>
    public static double SchwarzschildRadiusKm(double massSolar)
    {
        RequirePositiveFinite(massSolar, nameof(massSolar));
        return SchwarzschildRadiusKmPerSolarMass * massSolar;
    }

    /// <summary>Радиус Шварцшильда r_s = 2GM/c² для массы в массах Солнца, AU.</summary>
    /// <param name="massSolar">Масса в массах Солнца (положительная и конечная).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если масса не положительна или не конечна.</exception>
    public static double SchwarzschildRadiusAu(double massSolar)
        => SchwarzschildRadiusKm(massSolar) / ScaleModelV2.AuKm;

    /// <summary>Радиус горизонта (Шварцшильда) для определения объекта, AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double HorizonRadiusAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        return SchwarzschildRadiusAu(definition.MassSolar);
    }

    /// <summary>Радиус фотонной сферы r_ph = 1.5·r_s = 3GM/c², км.</summary>
    /// <param name="massSolar">Масса в массах Солнца.</param>
    public static double PhotonSphereRadiusKm(double massSolar) => 1.5 * SchwarzschildRadiusKm(massSolar);

    /// <summary>Радиус фотонной сферы r_ph = 1.5·r_s для определения объекта, AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double PhotonSphereRadiusAu(ExoticObjectDefinition definition)
        => 1.5 * HorizonRadiusAu(definition);

    /// <summary>Радиус внутренней устойчивой круговой орбиты (ISCO) Шварцшильда r_isco = 3·r_s = 6GM/c², км.</summary>
    /// <param name="massSolar">Масса в массах Солнца.</param>
    public static double IscoRadiusKm(double massSolar) => 3.0 * SchwarzschildRadiusKm(massSolar);

    /// <summary>Радиус ISCO r_isco = 3·r_s для определения объекта, AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double IscoRadiusAu(ExoticObjectDefinition definition)
        => 3.0 * HorizonRadiusAu(definition);

    /// <summary>Видимый радиус тени чёрной дыры r_sh = (3√3/2)·r_s ≈ 2.598·r_s, км.</summary>
    /// <param name="massSolar">Масса в массах Солнца.</param>
    public static double ShadowRadiusKm(double massSolar)
        => 0.5 * Math.Sqrt(27.0) * SchwarzschildRadiusKm(massSolar);

    /// <summary>Видимый радиус тени чёрной дыры (3√3/2)·r_s для определения объекта, AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double ShadowRadiusAu(ExoticObjectDefinition definition)
        => 0.5 * Math.Sqrt(27.0) * HorizonRadiusAu(definition);

    /// <summary>Опорный радиус поверхности объекта, AU (для чёрной дыры — радиус Шварцшильда).</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double SurfaceRadiusAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        return definition.Kind == ExoticObjectKind.BlackHole
            ? HorizonRadiusAu(definition)
            : definition.RadiusAu;
    }

    /// <summary>Внешняя граница атмосферы газового гиганта, AU (0 для объектов без атмосферы).</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double AtmosphereTopRadiusAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        if (!definition.HasAtmosphere)
        {
            return 0.0;
        }

        return definition.RadiusAu * definition.Parameters.AtmosphereTopRadiusFactor;
    }

    /// <summary>
    /// Минимальный радиус устойчивой круговой орбиты для объекта, AU:
    /// для чёрной дыры — ISCO, для компактных звёзд — 2R, для газового гиганта — верх атмосферы,
    /// для активной звезды — 2R. Оценочная игровая граница, не заменяет расчёт радиации и приливов.
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    public static double MinimumStableOrbitAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        return definition.Kind switch
        {
            ExoticObjectKind.BlackHole => IscoRadiusAu(definition),
            ExoticObjectKind.GasGiant => Math.Max(AtmosphereTopRadiusAu(definition), definition.RadiusAu),
            _ => 2.0 * definition.RadiusAu,
        };
    }

    /// <summary>Радиус, на котором приливное растяжение поперёк корабля достигает порога спагеттификации, AU.</summary>
    /// <remarks>
    /// Решается <c>2·μ·L/r³ = a_порог</c>, где <c>a_порог = 10·g⊕</c>, <c>L</c> — длина корабля.
    /// Для сверхмассивных чёрных дыр радиус может оказаться внутри горизонта — тогда опасен
    /// именно горизонт, а не прилив (см. <see cref="HazardLevelAt(ExoticObjectDefinition, Vector3D, double)"/>).
    /// </remarks>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="shipLengthAu">Характерная длина корабля, AU.</param>
    public static double SpaghettificationRadiusAu(
        ExoticObjectDefinition definition,
        double shipLengthAu = DefaultShipLengthAu)
    {
        RequireValidDefinition(definition);
        RequirePositiveFinite(shipLengthAu, nameof(shipLengthAu));
        double mu = definition.MassSolar * ScaleModelV2.MuSun;
        double threshold = SpaghettificationTidalAccelerationG * ScaleModelV2.StandardGravity;
        return Math.Cbrt(2.0 * mu * shipLengthAu / threshold);
    }

    /// <summary>
    /// Внешний радиус зоны, где доза радиации не ниже порога Low (без учёта модуляции вспышкой), AU.
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    public static double RadiationDangerRadiusAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        double luminosity = LuminosityWatts(definition);
        if (luminosity <= 0.0)
        {
            return 0.0;
        }

        double thresholdFlux = RadiationLowDoseRate / DoseRateSvPerGameSecondPerFlux;
        double radiusMeters = Math.Sqrt(luminosity / (4.0 * Math.PI * thresholdFlux));
        return radiusMeters / AuMeters;
    }

    /// <summary>Максимальный характерный радиус опасной зоны объекта (поверхность, приливы, радиация, атмосфера, магнитосфера), AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double DangerRadiusAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        double danger = Math.Max(
            SurfaceRadiusAu(definition),
            SpaghettificationRadiusAu(definition));
        danger = Math.Max(danger, RadiationDangerRadiusAu(definition));
        danger = Math.Max(danger, AtmosphereTopRadiusAu(definition));
        danger = Math.Max(danger, MagneticDangerRadiusAu(definition));
        return danger;
    }

    /// <summary>
    /// Гравитационное ускорение точечной массы объекта в точке: <c>a = −μ·r/|r|³</c>, AU/с².
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static Vector3D GravityAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        double mu = definition.MassSolar * ScaleModelV2.MuSun;
        return Astro.PointMassAcceleration(mu, positionAu);
    }

    /// <summary>Модуль гравитационного ускорения в точке, AU/с².</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static double GravityMagnitudeAt(ExoticObjectDefinition definition, Vector3D positionAu)
        => GravityAt(definition, positionAu).Length;

    /// <summary>Приливный тензор поля объекта в точке.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static ExoticTidalTensor TidalTensorAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        double radius = positionAu.Length;
        if (radius <= MinimumRadiusAu)
        {
            return ExoticTidalTensor.Zero;
        }

        double mu = definition.MassSolar * ScaleModelV2.MuSun;
        double factor = mu / (radius * radius * radius);
        double nx = positionAu.X / radius;
        double ny = positionAu.Y / radius;
        double nz = positionAu.Z / radius;
        return new ExoticTidalTensor(
            factor * ((3.0 * nx * nx) - 1.0),
            factor * 3.0 * nx * ny,
            factor * 3.0 * nx * nz,
            factor * 3.0 * ny * nx,
            factor * ((3.0 * ny * ny) - 1.0),
            factor * 3.0 * ny * nz,
            factor * 3.0 * nz * nx,
            factor * 3.0 * nz * ny,
            factor * ((3.0 * nz * nz) - 1.0));
    }

    /// <summary>Приливное ускорение на разнесении <paramref name="separationAu"/>: T·s, AU/с².</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    /// <param name="separationAu">Вектор разнесения между точками, AU.</param>
    public static Vector3D TidalAccelerationAt(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        Vector3D separationAu)
    {
        RequireFiniteVector(separationAu, nameof(separationAu));
        return TidalTensorAt(definition, positionAu).Apply(separationAu);
    }

    /// <summary>Радиальный градиент приливного растяжения 2μ/r³, с⁻².</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static double TidalStretchAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        double radius = positionAu.Length;
        if (radius <= MinimumRadiusAu)
        {
            return 0.0;
        }

        double mu = definition.MassSolar * ScaleModelV2.MuSun;
        return 2.0 * mu / (radius * radius * radius);
    }

    /// <summary>
    /// Максимальное приливное ускорение поперёк корабля длиной <paramref name="shipLengthAu"/>:
    /// <c>2μ·L/r³</c>, AU/с² (растяжение вдоль радиального направления).
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    /// <param name="shipLengthAu">Характерная длина корабля, AU.</param>
    public static double TidalAccelerationAcrossShip(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        double shipLengthAu = DefaultShipLengthAu)
    {
        RequirePositiveFinite(shipLengthAu, nameof(shipLengthAu));
        return TidalStretchAt(definition, positionAu) * shipLengthAu;
    }

    /// <summary>Индукция дипольного магнитного поля в точке: B = B_пов·(R/r)³, тесла.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static double MagneticFieldAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        double surfaceField = definition.Parameters.MagneticFieldTesla;
        if (!double.IsFinite(surfaceField) || surfaceField <= 0.0)
        {
            return 0.0;
        }

        double radius = positionAu.Length;
        if (radius <= MinimumRadiusAu)
        {
            return 0.0;
        }

        double surfaceRadius = SurfaceRadiusAu(definition);
        double ratio = surfaceRadius / radius;
        return surfaceField * ratio * ratio * ratio;
    }

    /// <summary>Внешний радиус зоны опасного магнитного поля (порог High), AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double MagneticDangerRadiusAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        double surfaceField = definition.Parameters.MagneticFieldTesla;
        if (!double.IsFinite(surfaceField) || surfaceField < MagneticHighTesla)
        {
            return 0.0;
        }

        return SurfaceRadiusAu(definition) * Math.Cbrt(surfaceField / MagneticHighTesla);
    }

    /// <summary>Набор опасностей, действующих в точке в момент времени <paramref name="timeSeconds"/>.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static ExoticHazardFlags HazardFlagsAt(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        double timeSeconds)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        ExoticHazardFlags flags = ExoticHazardFlags.None;
        double radius = positionAu.Length;
        double surfaceRadius = SurfaceRadiusAu(definition);
        double gravityG = GravityMagnitudeAt(definition, positionAu) / ScaleModelV2.StandardGravity;
        double tidalG = TidalAccelerationAcrossShip(definition, positionAu) / ScaleModelV2.StandardGravity;
        double dose = DoseRateAt(definition, positionAu, timeSeconds);

        if (definition.Kind == ExoticObjectKind.BlackHole && radius <= HorizonRadiusAu(definition))
        {
            flags |= ExoticHazardFlags.Horizon;
        }

        if (tidalG >= SpaghettificationTidalAccelerationG)
        {
            flags |= ExoticHazardFlags.Spaghettification;
        }

        if (dose >= RadiationLowDoseRate)
        {
            flags |= ExoticHazardFlags.Radiation;
        }

        if (definition.Kind == ExoticObjectKind.GasGiant)
        {
            if (IsInsideAtmosphereRadius(definition, positionAu))
            {
                flags |= ExoticHazardFlags.Atmosphere;
            }
        }
        else if (radius <= surfaceRadius)
        {
            flags |= ExoticHazardFlags.Thermal;
        }

        if (StellarWindPressureAt(definition, positionAu) >= StellarWindHazardPressurePascal)
        {
            flags |= ExoticHazardFlags.StellarWind;
        }

        if (FlareIntensityAt(definition, timeSeconds) >= FlareHazardIntensity01)
        {
            flags |= ExoticHazardFlags.Flare;
        }

        if (MagneticFieldAt(definition, positionAu) >= MagneticHighTesla)
        {
            flags |= ExoticHazardFlags.Magnetic;
        }

        if (gravityG >= GravityHighG)
        {
            flags |= ExoticHazardFlags.HighGravity;
        }

        return flags;
    }

    /// <summary>Набор опасностей в точке на эпохе t = 0.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static ExoticHazardFlags HazardFlagsAt(ExoticObjectDefinition definition, Vector3D positionAu)
        => HazardFlagsAt(definition, positionAu, 0.0);

    /// <summary>Итоговый уровень опасности объекта в точке в заданный момент игрового времени.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static ExoticHazardLevel HazardLevelAt(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        double timeSeconds)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));

        double radius = positionAu.Length;
        double surfaceRadius = SurfaceRadiusAu(definition);
        double g = ScaleModelV2.StandardGravity;

        if (definition.Kind == ExoticObjectKind.BlackHole && radius <= HorizonRadiusAu(definition))
        {
            return ExoticHazardLevel.Lethal;
        }

        if (definition.Kind != ExoticObjectKind.GasGiant && radius <= surfaceRadius)
        {
            return ExoticHazardLevel.Lethal;
        }

        ExoticHazardLevel level = ExoticHazardLevel.None;

        // Высокая гравитация сама по себе в свободном падении не убивает (ощущается только прилив),
        // поэтому она поднимает уровень максимум до High и выставляет флаг HighGravity;
        // смертельные зоны у поверхностей и горизонта обрабатываются отдельно выше.
        double gravityG = GravityMagnitudeAt(definition, positionAu) / g;
        if (gravityG >= GravityHighG)
        {
            level = MaxHazard(level, ExoticHazardLevel.High);
        }

        double tidalG = TidalAccelerationAcrossShip(definition, positionAu) / g;
        if (tidalG >= SpaghettificationTidalAccelerationG)
        {
            level = MaxHazard(level, ExoticHazardLevel.Critical);
        }
        else if (tidalG >= TidalHighG)
        {
            level = MaxHazard(level, ExoticHazardLevel.High);
        }
        else if (tidalG >= TidalModerateG)
        {
            level = MaxHazard(level, ExoticHazardLevel.Moderate);
        }
        else if (tidalG >= TidalLowG)
        {
            level = MaxHazard(level, ExoticHazardLevel.Low);
        }

        double dose = DoseRateAt(definition, positionAu, timeSeconds);
        level = MaxHazard(level, LevelFromDose(dose));

        double magnetic = MagneticFieldAt(definition, positionAu);
        if (magnetic >= MagneticLethalTesla)
        {
            level = MaxHazard(level, ExoticHazardLevel.Lethal);
        }
        else if (magnetic >= MagneticCriticalTesla)
        {
            level = MaxHazard(level, ExoticHazardLevel.Critical);
        }
        else if (magnetic >= MagneticHighTesla)
        {
            level = MaxHazard(level, ExoticHazardLevel.High);
        }

        if (definition.Kind == ExoticObjectKind.GasGiant && IsInsideAtmosphereRadius(definition, positionAu))
        {
            double density = AtmosphereDensityAt(definition, positionAu);
            double pressure = AtmospherePressureAt(definition, positionAu);
            if (pressure >= AtmosphereLethalPressurePascal)
            {
                level = MaxHazard(level, ExoticHazardLevel.Lethal);
            }
            else if (pressure >= AtmosphereCriticalPressurePascal)
            {
                level = MaxHazard(level, ExoticHazardLevel.Critical);
            }
            else if (density >= AtmosphereHighDensityKgM3)
            {
                level = MaxHazard(level, ExoticHazardLevel.High);
            }
            else if (density >= AtmosphereModerateDensityKgM3)
            {
                level = MaxHazard(level, ExoticHazardLevel.Moderate);
            }
            else if (density > 0.0)
            {
                level = MaxHazard(level, ExoticHazardLevel.Low);
            }
        }

        if (StellarWindPressureAt(definition, positionAu) >= StellarWindHazardPressurePascal)
        {
            level = MaxHazard(level, ExoticHazardLevel.Low);
        }

        return level;
    }

    /// <summary>Итоговый уровень опасности в точке на эпохе t = 0.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static ExoticHazardLevel HazardLevelAt(ExoticObjectDefinition definition, Vector3D positionAu)
        => HazardLevelAt(definition, positionAu, 0.0);

    private static ExoticHazardLevel LevelFromDose(double dose)
    {
        if (dose >= RadiationLethalDoseRate)
        {
            return ExoticHazardLevel.Lethal;
        }

        if (dose >= RadiationCriticalDoseRate)
        {
            return ExoticHazardLevel.Critical;
        }

        if (dose >= RadiationHighDoseRate)
        {
            return ExoticHazardLevel.High;
        }

        if (dose >= RadiationModerateDoseRate)
        {
            return ExoticHazardLevel.Moderate;
        }

        if (dose >= RadiationLowDoseRate)
        {
            return ExoticHazardLevel.Low;
        }

        return ExoticHazardLevel.None;
    }

    private static ExoticHazardLevel MaxHazard(ExoticHazardLevel left, ExoticHazardLevel right)
        => left >= right ? left : right;

    private static void RequireValidDefinition(ExoticObjectDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!double.IsFinite(definition.MassSolar) || definition.MassSolar <= 0.0)
        {
            throw new ArgumentException("Масса экзотического объекта должна быть положительной и конечной.", nameof(definition));
        }

        if (!double.IsFinite(definition.RadiusAu) || definition.RadiusAu <= 0.0)
        {
            throw new ArgumentException("Радиус экзотического объекта должен быть положительным и конечным.", nameof(definition));
        }
    }

    private static void RequireFiniteVector(Vector3D vector, string parameterName)
    {
        if (!double.IsFinite(vector.X) || !double.IsFinite(vector.Y) || !double.IsFinite(vector.Z))
        {
            throw new ArgumentOutOfRangeException(parameterName, vector, "Вектор положения должен быть конечным.");
        }
    }

    private static void RequireFiniteTime(double timeSeconds, string parameterName)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(parameterName, timeSeconds, "Время должно быть конечным.");
        }
    }

    private static void RequirePositiveFinite(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Значение должно быть положительным и конечным.");
        }
    }

    private static void RequireNonNegativeFinite(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value < 0.0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Значение должно быть неотрицательным и конечным.");
        }
    }
}
