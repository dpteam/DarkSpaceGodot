using System;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Профиль звезды как источника света: класс, температура, радиус, светимость, спектр, лимб-затемнение и активность.
/// </summary>
/// <remarks>
/// <para>
/// Единицы СИ: температура — кельвины, радиус и светимость — в солнечных единицах
/// (R☉ = 695 700 км, L☉ = 3.828·10²⁶ Вт), расстояние в методах — метры (или AU в методах с суффиксом
/// <c>At</c>). Светимость выводится из температуры и радиуса по закону Стефана — Больцмана:
/// <c>L = L_scale · R² · (T / T☉)⁴</c> (в единицах L☉), поэтому профиль не может быть внутренне
/// противоречивым. Для чёрной дыры (T = 0) светимость и цвет равны нулю.
/// </para>
/// <para>
/// Цвет — линейный RGB по цветовой температуре (та же аппроксимация чёрного тела, что и в
/// <c>ExoticPhysics.BlackbodyColor</c>, с линеаризацией sRGB). Спектральные веса — доли мощности
/// УФ/видимого/ИК из интеграла Планка (<see cref="SpectralPowerFractions"/>); они задают световую
/// отдачу (люмен на ватт), поэтому горячие O-звёзды дают больше люменов на ватт в УФ-сдвинутом спектре,
/// а холодные M-звёзды — меньше.
/// </para>
/// <para>
/// Освещённость на расстоянии: <c>E = L / (4π·d²)</c> (закон обратных квадратов), люксы:
/// <c>Ev = E · K(T)</c>, где K(T) — световая отдача. Опорная величина — солнечный полдень на 1 AU
/// (<see cref="SolarIlluminanceLux"/> ≈ 1.28·10⁵ лк), она соответствует относительной интенсивности 1.
/// </para>
/// <para>Профиль неизменяем; <see cref="Clamped"/> возвращает нормализованную копию.</para>
/// </remarks>
public sealed record StarLightProfile
{
    /// <summary>Светимость Солнца, Вт.</summary>
    public const double SolarLuminosityWatts = 3.828e26;

    /// <summary>Радиус Солнца, км.</summary>
    public const double SolarRadiusKm = 695_700.0;

    /// <summary>Эффективная температура поверхности Солнца, К.</summary>
    public const double SolarSurfaceTemperatureK = 5772.0;

    /// <summary>Один астрономический юнит, м (IAU 2012, точно).</summary>
    public const double AuMeters = 149_597_870_700.0;

    /// <summary>Световая отдача солнечного спектра (чёрное тело 5772 К), лм/Вт.</summary>
    public const double LuminousEfficacySunLmPerW = 94.0;

    /// <summary>Минимальная температура, используемая в расчётах цвета, К.</summary>
    public const double MinTemperatureK = 0.0;

    /// <summary>Максимальная допустимая температура, К.</summary>
    public const double MaxTemperatureK = 1.0e9;

    /// <summary>Максимальный допустимый радиус, R☉.</summary>
    public const double MaxRadiusSolar = 100_000.0;

    /// <summary>Солнечная постоянная на 1 AU, Вт/м² (выводится из L☉ и AU).</summary>
    public static readonly double SolarConstantWPerM2 = SolarLuminosityWatts / (4.0 * Math.PI * AuMeters * AuMeters);

    /// <summary>Освещённость солнечным полднем на 1 AU, лк (опорная единица относительной интенсивности).</summary>
    public static readonly double SolarIlluminanceLux = SolarConstantWPerM2 * LuminousEfficacySunLmPerW;

    private static readonly double SunVisibleFraction = SpectralPowerFractions.FromTemperature(SolarSurfaceTemperatureK).Visible;

    /// <summary>Профиль Солнца (G2V, 5772 К, 1 R☉).</summary>
    public static StarLightProfile Sun { get; } = new()
    {
        SpectralClass = SpectralClass.G,
        LuminosityClass = StellarLuminosityClass.MainSequence,
        SurfaceTemperatureK = SolarSurfaceTemperatureK,
        RadiusSolar = 1.0,
        LuminosityScale = 1.0,
        LimbDarkeningCoefficient = 0.6,
        Activity = StellarActivityProfile.Quiet,
    };

    /// <summary>Спектральный класс звезды (O..M, нейтронная звезда, чёрная дыра, двойная).</summary>
    public SpectralClass SpectralClass { get; init; } = SpectralClass.G;

    /// <summary>Класс светимости (главная последовательность, гигант, сверхгигант, белый карлик).</summary>
    public StellarLuminosityClass LuminosityClass { get; init; } = StellarLuminosityClass.MainSequence;

    /// <summary>Эффективная температура поверхности (она же цветовая температура), К.</summary>
    public double SurfaceTemperatureK { get; init; } = SolarSurfaceTemperatureK;

    /// <summary>Радиус звезды в солнечных радиусах.</summary>
    public double RadiusSolar { get; init; } = 1.0;

    /// <summary>Множитель светимости (1 — закон Стефана — Больцмана без поправки; 0 — источник не светит).</summary>
    public double LuminosityScale { get; init; } = 1.0;

    /// <summary>Коэффициент лимб-затемнения u в законе <c>I(μ) = 1 − u·(1 − μ)</c>, 0..1.</summary>
    public double LimbDarkeningCoefficient { get; init; } = 0.6;

    /// <summary>Профиль мерцания/вспышек звезды.</summary>
    public StellarActivityProfile Activity { get; init; } = StellarActivityProfile.Quiet;

    /// <summary>Цветовая температура (совпадает с эффективной температурой поверхности), К.</summary>
    [JsonIgnore]
    public double ColorTemperatureK => SurfaceTemperatureK;

    /// <summary>Радиус звезды, метры.</summary>
    [JsonIgnore]
    public double RadiusMeters => Math.Max(0.0, LightingMath.Safe(RadiusSolar)) * SolarRadiusKm * 1000.0;

    /// <summary>Светимость в единицах L☉: <c>L_scale · R² · (T / T☉)⁴</c>.</summary>
    [JsonIgnore]
    public double LuminositySolar
    {
        get
        {
            double scale = LightingMath.Safe(LuminosityScale);
            double radius = LightingMath.Safe(RadiusSolar);
            double temperature = LightingMath.Safe(SurfaceTemperatureK);
            if (!(scale > 0.0) || !(radius > 0.0) || !(temperature > 0.0))
            {
                return 0.0;
            }

            double ratio = temperature / SolarSurfaceTemperatureK;
            double ratio2 = ratio * ratio;
            return scale * radius * radius * ratio2 * ratio2;
        }
    }

    /// <summary>Светимость, Вт.</summary>
    [JsonIgnore]
    public double LuminosityWatts => LuminositySolar * SolarLuminosityWatts;

    /// <summary>Линейный цвет излучения по цветовой температуре (максимум компоненты ≈ 1).</summary>
    [JsonIgnore]
    public LightingRgb Color => LightingRgb.FromBlackbodyKelvin(SurfaceTemperatureK);

    /// <summary>Спектральные веса (доли мощности УФ/видимого/ИК из интеграла Планка).</summary>
    [JsonIgnore]
    public SpectralPowerFractions SpectralPower => SpectralPowerFractions.FromTemperature(SurfaceTemperatureK);

    /// <summary>
    /// Световая отдача спектра, лм/Вт: солнечная отдача, масштабированная долей видимой мощности
    /// относительно Солнца (горячие звёзды отдают больше в УФ, холодные — в ИК).
    /// </summary>
    [JsonIgnore]
    public double LuminousEfficacyLmPerW
    {
        get
        {
            if (!(SurfaceTemperatureK > 0.0) || !(LuminositySolar > 0.0) || !(SunVisibleFraction > 0.0))
            {
                return 0.0;
            }

            double visible = SpectralPower.Visible;
            double ratio = Math.Clamp(visible / SunVisibleFraction, 0.1, 4.0);
            return LuminousEfficacySunLmPerW * ratio;
        }
    }

    /// <summary>Профиль по спектральному классу и классу светимости (архетипы диаграммы Герцшпрунга — Рассела).</summary>
    /// <param name="spectralClass">Спектральный класс/тип звезды.</param>
    /// <param name="luminosityClass">Класс светимости.</param>
    public static StarLightProfile FromSpectralClass(
        SpectralClass spectralClass,
        StellarLuminosityClass luminosityClass = StellarLuminosityClass.MainSequence)
    {
        if (spectralClass == SpectralClass.BlackHole)
        {
            return new StarLightProfile
            {
                SpectralClass = spectralClass,
                LuminosityClass = luminosityClass,
                SurfaceTemperatureK = 0.0,
                RadiusSolar = 150.0 / SolarRadiusKm,
                LuminosityScale = 1.0,
                LimbDarkeningCoefficient = 0.0,
                Activity = StellarActivityProfile.Quiet,
            };
        }

        if (spectralClass == SpectralClass.NeutronStar)
        {
            return new StarLightProfile
            {
                SpectralClass = spectralClass,
                LuminosityClass = luminosityClass,
                SurfaceTemperatureK = 600_000.0,
                RadiusSolar = 12.0 / SolarRadiusKm,
                LuminosityScale = 1.0,
                LimbDarkeningCoefficient = 0.1,
                Activity = StellarActivityProfile.Quiet,
            };
        }

        if (luminosityClass == StellarLuminosityClass.WhiteDwarf)
        {
            return WhiteDwarf(12_000.0) with { SpectralClass = spectralClass };
        }

        return new StarLightProfile
        {
            SpectralClass = spectralClass,
            LuminosityClass = luminosityClass,
            SurfaceTemperatureK = MainSequenceTemperature(spectralClass),
            RadiusSolar = MainSequenceRadius(spectralClass) * LuminosityRadiusMultiplier(spectralClass, luminosityClass),
            LuminosityScale = 1.0,
            LimbDarkeningCoefficient = LimbDarkeningFor(spectralClass, luminosityClass),
            Activity = StellarActivityProfile.Quiet,
        };
    }

    /// <summary>Белый карлик заданной температуры (радиус ≈ 0.012 R☉, как у типичного остатка).</summary>
    /// <param name="temperatureK">Эффективная температура, К.</param>
    public static StarLightProfile WhiteDwarf(double temperatureK = 12_000.0) => new()
    {
        SpectralClass = SpectralClass.G,
        LuminosityClass = StellarLuminosityClass.WhiteDwarf,
        SurfaceTemperatureK = LightingMath.ClampFinite(temperatureK, 2_000.0, 200_000.0, 12_000.0),
        RadiusSolar = 0.012,
        LuminosityScale = 1.0,
        LimbDarkeningCoefficient = 0.3,
        Activity = StellarActivityProfile.Quiet,
    };

    /// <summary>Гигант спектрального класса (архетип).</summary>
    /// <param name="spectralClass">Спектральный класс.</param>
    public static StarLightProfile Giant(SpectralClass spectralClass)
        => FromSpectralClass(spectralClass, StellarLuminosityClass.Giant);

    /// <summary>Сверхгигант спектрального класса (архетип).</summary>
    /// <param name="spectralClass">Спектральный класс.</param>
    public static StarLightProfile Supergiant(SpectralClass spectralClass)
        => FromSpectralClass(spectralClass, StellarLuminosityClass.Supergiant);

    /// <summary>
    /// Объединяет несколько звёзд (бинарная/тройная пара) в один эффективный профиль:
    /// суммарная светимость и температура по Стефану — Больцману для суммы площадей и светимостей.
    /// </summary>
    /// <param name="components">Профили компонент (не менее одного).</param>
    /// <remarks>
    /// Используется только для сводных оценок (суммарный поток, эффективный цвет). Для расчёта
    /// направлений и затмений в сцене задавайте звёзды отдельными <see cref="StarLightSource"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Если <paramref name="components"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если список пуст.</exception>
    public static StarLightProfile Combine(IReadOnlyList<StarLightProfile> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        if (components.Count == 0)
        {
            throw new ArgumentException("Нужен хотя бы один компонент.", nameof(components));
        }

        double luminositySum = 0.0;
        double radiusSquaredSum = 0.0;
        double fourthPowerSum = 0.0;
        int valid = 0;
        for (int i = 0; i < components.Count; i++)
        {
            StarLightProfile component = components[i];
            if (component is null)
            {
                continue;
            }

            double luminosity = component.LuminositySolar;
            double radius = Math.Max(0.0, LightingMath.Safe(component.RadiusSolar));
            double temperature = Math.Max(0.0, LightingMath.Safe(component.SurfaceTemperatureK));
            luminositySum += luminosity;
            radiusSquaredSum += radius * radius;
            fourthPowerSum += radius * radius * temperature * temperature * temperature * temperature;
            valid++;
        }

        if (valid == 0 || !(radiusSquaredSum > 0.0))
        {
            return new StarLightProfile { SurfaceTemperatureK = 0.0, RadiusSolar = 0.0, LuminosityScale = 0.0 };
        }

        double effectiveTemperature = Math.Pow(fourthPowerSum / radiusSquaredSum, 0.25);
        double radiusSolar = Math.Sqrt(radiusSquaredSum);
        // Множитель светимости подбирается так, чтобы L = L_scale·R²·(T/T☉)⁴ равнялась сумме светимостей компонент.
        double ratio = effectiveTemperature / SolarSurfaceTemperatureK;
        double denominator = radiusSquaredSum * ratio * ratio * ratio * ratio;
        double scale = denominator > 0.0 && double.IsFinite(denominator) ? luminositySum / denominator : 0.0;
        return new StarLightProfile
        {
            SpectralClass = SpectralClass.Binary,
            LuminosityClass = StellarLuminosityClass.MainSequence,
            SurfaceTemperatureK = effectiveTemperature,
            RadiusSolar = radiusSolar,
            LuminosityScale = scale,
            LimbDarkeningCoefficient = 0.6,
            Activity = StellarActivityProfile.Quiet,
        };
    }

    /// <summary>Поток энергии на расстоянии <paramref name="distanceMeters"/> от центра звезды, Вт/м².</summary>
    /// <remarks>
    /// Закон обратных квадратов: <c>E = L / (4π·d²)</c>. Для нефинитного/нулевого расстояния,
    /// а также неположительной светимости возвращает 0; расстояния меньше 1 м зажимаются к 1 м,
    /// чтобы не получить бесконечность внутри звезды.
    /// </remarks>
    /// <param name="distanceMeters">Расстояние от центра звезды, м.</param>
    public double IrradianceWPerM2(double distanceMeters)
    {
        if (!double.IsFinite(distanceMeters) || !(distanceMeters > 0.0))
        {
            return 0.0;
        }

        double luminosity = LuminosityWatts;
        if (!(luminosity > 0.0) || !double.IsFinite(luminosity))
        {
            return 0.0;
        }

        double d = Math.Max(distanceMeters, 1.0);
        double d2 = d * d;
        if (!(d2 > 0.0) || !double.IsFinite(d2))
        {
            return 0.0;
        }

        return luminosity / (4.0 * Math.PI * d2);
    }

    /// <summary>Поток энергии на расстоянии в астрономических единицах, Вт/м².</summary>
    /// <param name="distanceAu">Расстояние от центра звезды, AU.</param>
    public double IrradianceAtAu(double distanceAu)
    {
        if (!double.IsFinite(distanceAu) || !(distanceAu > 0.0))
        {
            return 0.0;
        }

        double meters = distanceAu * AuMeters;
        return double.IsFinite(meters) ? IrradianceWPerM2(meters) : 0.0;
    }

    /// <summary>Освещённость на расстоянии <paramref name="distanceMeters"/>, лк.</summary>
    /// <param name="distanceMeters">Расстояние от центра звезды, м.</param>
    public double IlluminanceLux(double distanceMeters)
        => IrradianceWPerM2(distanceMeters) * LuminousEfficacyLmPerW;

    /// <summary>Освещённость на расстоянии в астрономических единицах, лк.</summary>
    /// <param name="distanceAu">Расстояние от центра звезды, AU.</param>
    public double IlluminanceAtAu(double distanceAu)
        => IrradianceAtAu(distanceAu) * LuminousEfficacyLmPerW;

    /// <summary>Относительная интенсивность (1 — солнечный полдень на 1 AU) на расстоянии в AU.</summary>
    /// <param name="distanceAu">Расстояние от центра звезды, AU.</param>
    public double RelativeIntensityAtAu(double distanceAu)
    {
        if (!(SolarIlluminanceLux > 0.0))
        {
            return 0.0;
        }

        return IlluminanceAtAu(distanceAu) / SolarIlluminanceLux;
    }

    /// <summary>Угловой радиус диска звезды на расстоянии <paramref name="distanceMeters"/>, радианы.</summary>
    /// <remarks>
    /// <c>θ = asin(R / d)</c> (конус касательных к сфере); внутри звезды или при нулевом расстоянии
    /// диск занимает полусферу (π/2).
    /// </remarks>
    /// <param name="distanceMeters">Расстояние от наблюдателя до центра, м.</param>
    public double AngularRadiusRadians(double distanceMeters)
    {
        if (!double.IsFinite(distanceMeters) || !(distanceMeters > 0.0))
        {
            return 0.0;
        }

        double radius = RadiusMeters;
        if (!(radius > 0.0))
        {
            return 0.0;
        }

        if (distanceMeters <= radius)
        {
            return Math.PI * 0.5;
        }

        double ratio = Math.Clamp(radius / distanceMeters, 0.0, 1.0);
        return Math.Asin(ratio);
    }

    /// <summary>Угловой диаметр диска звезды на расстоянии <paramref name="distanceMeters"/>, градусы.</summary>
    /// <param name="distanceMeters">Расстояние от наблюдателя до центра, м.</param>
    public double AngularDiameterDegrees(double distanceMeters)
        => AngularRadiusRadians(distanceMeters) * 2.0 * (180.0 / Math.PI);

    /// <summary>Телесный угол диска звезды на расстоянии <paramref name="distanceMeters"/>, стерадианы.</summary>
    /// <param name="distanceMeters">Расстояние от наблюдателя до центра, м.</param>
    public double SolidAngleSteradians(double distanceMeters)
    {
        if (!double.IsFinite(distanceMeters) || !(distanceMeters > 0.0))
        {
            return 0.0;
        }

        double radius = RadiusMeters;
        if (!(radius > 0.0))
        {
            return 0.0;
        }

        if (distanceMeters <= radius)
        {
            return 2.0 * Math.PI;
        }

        // Телесный угол сферы: Ω = 2π·(1 − √(1 − (R/d)²)); форма без вычитания близких чисел:
        // 1 − √(1 − x) = x / (1 + √(1 − x)), где x = (R/d)².
        double x = (radius / distanceMeters) * (radius / distanceMeters);
        x = Math.Clamp(x, 0.0, 1.0);
        double denominator = 1.0 + Math.Sqrt(Math.Max(0.0, 1.0 - x));
        if (!(denominator > 0.0))
        {
            return 0.0;
        }

        return 2.0 * Math.PI * x / denominator;
    }

    /// <summary>
    /// Интенсивность лимба звезды относительно центра диска при <paramref name="mu"/> = cos(угла от центра).
    /// </summary>
    /// <remarks>Линейный закон <c>I(μ) = 1 − u·(1 − μ)</c>; μ зажимается в [0, 1].</remarks>
    /// <param name="mu">Косинус угла от центра диска (0 — край, 1 — центр).</param>
    public double LimbDarkeningIntensity01(double mu)
    {
        double clamped = double.IsFinite(mu) ? Math.Clamp(mu, 0.0, 1.0) : 1.0;
        double u = LightingMath.ClampFinite(LimbDarkeningCoefficient, 0.0, 1.0, 0.0);
        return 1.0 - (u * (1.0 - clamped));
    }

    /// <summary>Возвращает копию с конечными и допустимыми значениями полей.</summary>
    public StarLightProfile Clamped()
    {
        SpectralClass spectralClass = Enum.IsDefined(typeof(SpectralClass), SpectralClass) ? SpectralClass : SpectralClass.G;
        StellarLuminosityClass luminosityClass = Enum.IsDefined(typeof(StellarLuminosityClass), LuminosityClass)
            ? LuminosityClass
            : StellarLuminosityClass.MainSequence;
        double temperature = LightingMath.ClampFinite(SurfaceTemperatureK, MinTemperatureK, MaxTemperatureK, SolarSurfaceTemperatureK);
        double radius = LightingMath.ClampFinite(RadiusSolar, 0.0, MaxRadiusSolar, 1.0);
        return this with
        {
            SpectralClass = spectralClass,
            LuminosityClass = luminosityClass,
            SurfaceTemperatureK = temperature,
            RadiusSolar = radius,
            LuminosityScale = LightingMath.ClampFinite(LuminosityScale, 0.0, 1.0e6, 1.0),
            LimbDarkeningCoefficient = LightingMath.ClampFinite(LimbDarkeningCoefficient, 0.0, 1.0, 0.6),
            Activity = Activity.Clamped(),
        };
    }

    private static double MainSequenceTemperature(SpectralClass spectralClass) => spectralClass switch
    {
        SpectralClass.O => 40_000.0,
        SpectralClass.B => 25_000.0,
        SpectralClass.A => 9_500.0,
        SpectralClass.F => 7_000.0,
        SpectralClass.G => SolarSurfaceTemperatureK,
        SpectralClass.K => 4_500.0,
        SpectralClass.M => 3_200.0,
        SpectralClass.Binary => 5_500.0,
        _ => SolarSurfaceTemperatureK,
    };

    private static double MainSequenceRadius(SpectralClass spectralClass) => spectralClass switch
    {
        SpectralClass.O => 10.0,
        SpectralClass.B => 4.0,
        SpectralClass.A => 1.8,
        SpectralClass.F => 1.3,
        SpectralClass.G => 1.0,
        SpectralClass.K => 0.78,
        SpectralClass.M => 0.35,
        SpectralClass.Binary => 1.2,
        _ => 1.0,
    };

    private static double LuminosityRadiusMultiplier(SpectralClass spectralClass, StellarLuminosityClass luminosityClass)
    {
        return luminosityClass switch
        {
            StellarLuminosityClass.MainSequence => 1.0,
            StellarLuminosityClass.Subgiant => 1.8,
            StellarLuminosityClass.Giant => spectralClass switch
            {
                SpectralClass.O => 2.0,
                SpectralClass.B => 4.0,
                SpectralClass.A => 6.0,
                SpectralClass.F => 8.0,
                SpectralClass.G => 11.0,
                SpectralClass.K => 15.0,
                SpectralClass.M => 150.0,
                _ => 11.0,
            },
            StellarLuminosityClass.BrightGiant => spectralClass switch
            {
                SpectralClass.O => 2.5,
                SpectralClass.B => 5.0,
                SpectralClass.A => 9.0,
                SpectralClass.F => 13.0,
                SpectralClass.G => 33.0,
                SpectralClass.K => 60.0,
                SpectralClass.M => 320.0,
                _ => 33.0,
            },
            StellarLuminosityClass.Supergiant => spectralClass switch
            {
                SpectralClass.O => 3.0,
                SpectralClass.B => 6.0,
                SpectralClass.A => 12.0,
                SpectralClass.F => 20.0,
                SpectralClass.G => 100.0,
                SpectralClass.K => 200.0,
                SpectralClass.M => 700.0,
                _ => 100.0,
            },
            _ => 1.0,
        };
    }

    private static double LimbDarkeningFor(SpectralClass spectralClass, StellarLuminosityClass luminosityClass)
    {
        if (luminosityClass != StellarLuminosityClass.MainSequence)
        {
            return 0.7;
        }

        return spectralClass switch
        {
            SpectralClass.O => 0.35,
            SpectralClass.B => 0.4,
            SpectralClass.A => 0.5,
            SpectralClass.F => 0.55,
            SpectralClass.G => 0.6,
            SpectralClass.K => 0.7,
            SpectralClass.M => 0.8,
            _ => 0.6,
        };
    }
}
