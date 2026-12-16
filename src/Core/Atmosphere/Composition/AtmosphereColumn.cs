using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Atmosphere;

/// <summary>
/// Физическая колонка атмосферы планеты: состав, давление, температура, гравитация, профиль и производные
/// свойства (плотность, шкала высот, скорость звука, ветер).
/// </summary>
/// <remarks>
/// <para>
/// Единицы: давление — кПа (и производное атм), температура — К, гравитация — м/с², высоты и шкала
/// высот — км, плотность — кг/м³, скорость — м/с, период вращения — часы. Давление на высоте и плотность
/// вычисляются в изотермическом приближении по шкале высот у поверхности; для полноценного профиля
/// с политропной тропосферой используйте <see cref="ToAtmosphereProfile"/> и существующую
/// <see cref="AtmosphereModel"/>.
/// </para>
/// <para>
/// Экземпляр неизменяем. <see cref="Clamped"/> мягко приводит произвольные данные к допустимым
/// диапазонам (для доверия внешним данным); для строгой проверки JSON служит <see cref="AtmosphereSaveState"/>.
/// </para>
/// </remarks>
public sealed record AtmosphereColumn
{
    /// <summary>Стандартное атмосферное давление, кПа (1 атм).</summary>
    public const double StandardAtmosphereKPa = 101.325;

    /// <summary>Стандартное ускорение свободного падения, м/с².</summary>
    public const double StandardGravityMps2 = 9.80665;

    /// <summary>Универсальная газовая постоянная, Дж/(кмоль·К).</summary>
    public const double UniversalGasConstant = 8314.46261815324;

    /// <summary>Минимальная допустимая температура, К.</summary>
    public const double MinTemperatureK = 40.0;

    /// <summary>Максимальная допустимая температура, К.</summary>
    public const double MaxTemperatureK = 2000.0;

    /// <summary>Минимальная допустимая гравитация, м/с².</summary>
    public const double MinGravityMps2 = 0.5;

    /// <summary>Максимальная допустимая гравитация, м/с².</summary>
    public const double MaxGravityMps2 = 200.0;

    /// <summary>Максимальное допустимое давление у поверхности, кПа.</summary>
    public const double MaxPressureKPa = 1.0e7;

    /// <summary>Максимальная допустимая протяжённость атмосферы вверх, км.</summary>
    public const double MaxTopAltitudeKm = 5000.0;

    /// <summary>Максимальная допустимая глубина ниже опорного уровня (газовый гигант), км.</summary>
    public const double MaxDepthLimitKm = 2000.0;

    /// <summary>Максимальный допустимый температурный градиент, К/км.</summary>
    public const double MaxLapseRateKPerKm = 200.0;

    /// <summary>Минимальный допустимый период вращения, ч.</summary>
    public const double MinRotationPeriodHours = 0.5;

    /// <summary>Максимальный допустимый период вращения, ч.</summary>
    public const double MaxRotationPeriodHours = 10000.0;

    /// <summary>Эталонная шкала высот Земли для относительных оценок, км.</summary>
    public const double EarthScaleHeightKm = 8.43;

    /// <summary>Эталонная плотность воздуха у поверхности Земли, кг/м³.</summary>
    public const double EarthSurfaceDensityKgM3 = 1.225;

    /// <summary>Эталонное давление у поверхности Земли, кПа.</summary>
    public const double EarthSurfacePressureKPa = 101.325;

    /// <summary>Эталонная средняя молярная масса сухого воздуха, г/моль.</summary>
    public const double EarthMeanMolarMassGPerMol = 28.97;

    /// <summary>Молярный (объёмный) состав атмосферы.</summary>
    public AtmosphereComposition Composition { get; init; } = AtmosphereComposition.Empty;

    /// <summary>Давление у поверхности (для газового гиганта — на опорном уровне), кПа.</summary>
    public double SurfacePressureKPa { get; init; }

    /// <summary>Температура у поверхности, К.</summary>
    public double SurfaceTemperatureK { get; init; } = 288.15;

    /// <summary>Ускорение свободного падения у поверхности, м/с².</summary>
    public double SurfaceGravityMps2 { get; init; } = StandardGravityMps2;

    /// <summary>Температурный градиент в тропосфере (положительный — похолодание с высотой), К/км.</summary>
    public double LapseRateKPerKm { get; init; }

    /// <summary>Температурный пол (изотермический слой выше тропопаузы), К.</summary>
    public double TemperatureFloorK { get; init; } = 288.15;

    /// <summary>Верхняя граница атмосферы, км.</summary>
    public double TopAltitudeKm { get; init; }

    /// <summary>Верх тропосферы, км.</summary>
    public double TroposphereTopKm { get; init; }

    /// <summary>Верх стратосферы, км.</summary>
    public double StratosphereTopKm { get; init; }

    /// <summary>Верх мезосферы, км.</summary>
    public double MesosphereTopKm { get; init; }

    /// <summary>Период вращения планеты, ч (влияет на оценку приповерхностного ветра).</summary>
    public double RotationPeriodHours { get; init; } = 24.0;

    /// <summary>Есть ли твёрдая поверхность (ложь для газовых гигантов).</summary>
    public bool HasSolidSurface { get; init; } = true;

    /// <summary>Максимальная глубина ниже опорного уровня для мира без твёрдой поверхности, км.</summary>
    public double MaxDepthKm { get; init; }

    /// <summary>Давление у поверхности в атмосферах (1 атм = 101.325 кПа).</summary>
    public double PressureAtm => SurfacePressureKPa / StandardAtmosphereKPa;

    /// <summary>Есть ли у мира атмосфера (положительное давление и непустой состав).</summary>
    public bool HasAtmosphere => SurfacePressureKPa > 0.0 && !Composition.IsEmpty;

    /// <summary>Безвоздушный ли мир (нет давления или состава).</summary>
    public bool IsAirless => !HasAtmosphere;

    /// <summary>Температура поверхности в градусах Цельсия.</summary>
    public double SurfaceTemperatureCelsius => SurfaceTemperatureK - 273.15;

    /// <summary>Средняя молярная масса газа, г/моль (0 для безвоздушного мира).</summary>
    public double MeanMolarMassGPerMol => HasAtmosphere ? Composition.MeanMolarMassGPerMol : 0.0;

    /// <summary>Удельная газовая постоянная R/M, Дж/(кг·К) (0 для безвоздушного мира).</summary>
    public double SpecificGasConstantJPerKgK
        => HasAtmosphere && MeanMolarMassGPerMol > 0.0 ? UniversalGasConstant / MeanMolarMassGPerMol : 0.0;

    /// <summary>Средний показатель адиабаты смеси (1.4 для безвоздушного мира).</summary>
    public double AdiabaticIndex => HasAtmosphere ? Composition.AdiabaticIndex : 1.4;

    /// <summary>Шкала высот у поверхности H = R_specific·T/g, км (0 для безвоздушного мира).</summary>
    public double ScaleHeightKm
    {
        get
        {
            if (!HasAtmosphere || SurfaceGravityMps2 <= 0.0 || SurfaceTemperatureK <= 0.0)
            {
                return 0.0;
            }

            return SpecificGasConstantJPerKgK * SurfaceTemperatureK / (SurfaceGravityMps2 * 1000.0);
        }
    }

    /// <summary>Плотность газа у поверхности по уравнению идеального газа, кг/м³ (0 для безвоздушного мира).</summary>
    public double SurfaceDensityKgM3
    {
        get
        {
            if (!HasAtmosphere || SurfaceTemperatureK <= 0.0)
            {
                return 0.0;
            }

            return SurfacePressureKPa * 1000.0 * MeanMolarMassGPerMol / (UniversalGasConstant * SurfaceTemperatureK);
        }
    }

    /// <summary>Скорость звука у поверхности √(γ·R_specific·T), м/с (0 для безвоздушного мира).</summary>
    public double SoundSpeedMps
    {
        get
        {
            if (!HasAtmosphere || SpecificGasConstantJPerKgK <= 0.0 || SurfaceTemperatureK <= 0.0)
            {
                return 0.0;
            }

            return Math.Sqrt(AdiabaticIndex * SpecificGasConstantJPerKgK * SurfaceTemperatureK);
        }
    }

    /// <summary>
    /// Оценка приповерхностного ветра по давлению, температуре и периоду вращения, м/с (0 для безвоздушного мира).
    /// </summary>
    /// <remarks>
    /// Полуэмпирическая формула:
    /// <c>v = 0.5 + 14·√(p/101.325)·(1 + |T − 288.15|/200)/(1 + T_rot/24)</c>, ограничение 0.2…250 м/с.
    /// Даёт около 7.5 м/с для Земли, 4 м/с для Венеры, 2.5 м/с для Титана, 1.3 м/с для Марса.
    /// </remarks>
    public double SurfaceWindMps
    {
        get
        {
            if (!HasAtmosphere)
            {
                return 0.0;
            }

            double pressureRatio = Math.Max(0.0, SurfacePressureKPa / StandardAtmosphereKPa);
            double thermal = 1.0 + (Math.Abs(SurfaceTemperatureK - 288.15) / 200.0);
            double rotationRatio = 1.0 + (Math.Max(0.0, RotationPeriodHours) / 24.0);
            double wind = 0.5 + (14.0 * Math.Sqrt(pressureRatio) * thermal / rotationRatio);
            return Math.Clamp(wind, 0.2, 250.0);
        }
    }

    /// <summary>Создаёт колонку из параметров и мягко нормализует её (см. <see cref="Clamped"/>).</summary>
    /// <param name="composition">Состав атмосферы.</param>
    /// <param name="pressureKPa">Давление у поверхности, кПа.</param>
    /// <param name="temperatureK">Температура у поверхности, К.</param>
    /// <param name="gravityMps2">Ускорение свободного падения, м/с².</param>
    /// <param name="lapseRateKPerKm">Температурный градиент, К/км.</param>
    /// <param name="temperatureFloorK">Температурный пол, К.</param>
    /// <param name="topAltitudeKm">Верхняя граница атмосферы, км.</param>
    /// <param name="troposphereTopKm">Верх тропосферы, км.</param>
    /// <param name="stratosphereTopKm">Верх стратосферы, км.</param>
    /// <param name="mesosphereTopKm">Верх мезосферы, км.</param>
    /// <param name="rotationPeriodHours">Период вращения, ч.</param>
    /// <param name="hasSolidSurface">Есть ли твёрдая поверхность.</param>
    /// <param name="maxDepthKm">Максимальная глубина для мира без твёрдой поверхности, км.</param>
    /// <returns>Нормированная и прижатая к допустимым диапазонам колонка.</returns>
    public static AtmosphereColumn Create(
        AtmosphereComposition composition,
        double pressureKPa,
        double temperatureK,
        double gravityMps2,
        double lapseRateKPerKm,
        double temperatureFloorK,
        double topAltitudeKm,
        double troposphereTopKm,
        double stratosphereTopKm,
        double mesosphereTopKm,
        double rotationPeriodHours = 24.0,
        bool hasSolidSurface = true,
        double maxDepthKm = 0.0)
    {
        var column = new AtmosphereColumn
        {
            Composition = composition ?? AtmosphereComposition.Empty,
            SurfacePressureKPa = pressureKPa,
            SurfaceTemperatureK = temperatureK,
            SurfaceGravityMps2 = gravityMps2,
            LapseRateKPerKm = lapseRateKPerKm,
            TemperatureFloorK = temperatureFloorK,
            TopAltitudeKm = topAltitudeKm,
            TroposphereTopKm = troposphereTopKm,
            StratosphereTopKm = stratosphereTopKm,
            MesosphereTopKm = mesosphereTopKm,
            RotationPeriodHours = rotationPeriodHours,
            HasSolidSurface = hasSolidSurface,
            MaxDepthKm = maxDepthKm,
        };
        return column.Clamped();
    }

    /// <summary>
    /// Мягко нормализует колонку: состав нормируется, нефинитные значения заменяются безопасными,
    /// величины прижимаются к допустимым диапазонам, границы слоёв упорядочиваются, безвоздушный мир
    /// приводится к согласованному виду.
    /// </summary>
    /// <returns>Корректная колонка (для уже корректной — эквивалентная копия).</returns>
    public AtmosphereColumn Clamped()
    {
        AtmosphereComposition composition = (Composition ?? AtmosphereComposition.Empty).Clamped();
        double temperature = ClampFinite(SurfaceTemperatureK, MinTemperatureK, MaxTemperatureK, 288.15);
        double gravity = ClampFinite(SurfaceGravityMps2, MinGravityMps2, MaxGravityMps2, StandardGravityMps2);
        double pressure = ClampFinite(SurfacePressureKPa, 0.0, MaxPressureKPa, 0.0);
        double rotation = ClampFinite(RotationPeriodHours, MinRotationPeriodHours, MaxRotationPeriodHours, 24.0);
        double maxDepth = ClampFinite(MaxDepthKm, 0.0, MaxDepthLimitKm, 0.0);

        if (HasSolidSurface)
        {
            maxDepth = 0.0;
        }

        if (composition.IsEmpty || pressure <= 0.0)
        {
            return new AtmosphereColumn
            {
                Composition = AtmosphereComposition.Empty,
                SurfacePressureKPa = 0.0,
                SurfaceTemperatureK = temperature,
                SurfaceGravityMps2 = gravity,
                LapseRateKPerKm = 0.0,
                TemperatureFloorK = temperature,
                TopAltitudeKm = 0.0,
                TroposphereTopKm = 0.0,
                StratosphereTopKm = 0.0,
                MesosphereTopKm = 0.0,
                RotationPeriodHours = rotation,
                HasSolidSurface = HasSolidSurface,
                MaxDepthKm = maxDepth,
            };
        }

        double lapse = ClampFinite(LapseRateKPerKm, 0.0, MaxLapseRateKPerKm, 0.0);
        double floor = ClampFinite(TemperatureFloorK, 1.0, temperature, temperature);
        if (lapse <= 0.0)
        {
            floor = Math.Min(floor, temperature);
        }

        double top = ClampFinite(TopAltitudeKm, 1.0, MaxTopAltitudeKm, 100.0);
        double troposphere = ClampFinite(TroposphereTopKm, 0.0, top, top);
        double stratosphere = ClampFinite(StratosphereTopKm, troposphere, top, top);
        double mesosphere = ClampFinite(MesosphereTopKm, stratosphere, top, top);

        return new AtmosphereColumn
        {
            Composition = composition,
            SurfacePressureKPa = pressure,
            SurfaceTemperatureK = temperature,
            SurfaceGravityMps2 = gravity,
            LapseRateKPerKm = lapse,
            TemperatureFloorK = floor,
            TopAltitudeKm = top,
            TroposphereTopKm = troposphere,
            StratosphereTopKm = stratosphere,
            MesosphereTopKm = mesosphere,
            RotationPeriodHours = rotation,
            HasSolidSurface = HasSolidSurface,
            MaxDepthKm = maxDepth,
        };
    }

    /// <summary>
    /// Приближённая температура на высоте <paramref name="altitudeKm"/> (линейное падение до пола), К.
    /// </summary>
    /// <param name="altitudeKm">Высота над опорным уровнем, км (отрицательная прижимается к 0).</param>
    /// <returns>Температура, К.</returns>
    public double TemperatureAt(double altitudeKm)
    {
        double h = double.IsFinite(altitudeKm) ? Math.Max(0.0, altitudeKm) : 0.0;
        if (!HasAtmosphere || h <= 0.0 || LapseRateKPerKm <= 0.0)
        {
            return SurfaceTemperatureK;
        }

        return Math.Max(Math.Min(TemperatureFloorK, SurfaceTemperatureK), SurfaceTemperatureK - (LapseRateKPerKm * h));
    }

    /// <summary>
    /// Приближённое давление на высоте <paramref name="altitudeKm"/> по шкале высот у поверхности, кПа.
    /// </summary>
    /// <param name="altitudeKm">Высота над опорным уровнем, км (отрицательная прижимается к 0).</param>
    /// <returns>Давление, кПа (0 для безвоздушного мира).</returns>
    public double PressureAt(double altitudeKm)
    {
        double h = double.IsFinite(altitudeKm) ? Math.Max(0.0, altitudeKm) : 0.0;
        double scale = ScaleHeightKm;
        if (!HasAtmosphere || scale <= 0.0)
        {
            return 0.0;
        }

        if (h <= 0.0)
        {
            return SurfacePressureKPa;
        }

        double exponent = -(h / scale);
        if (exponent < -700.0)
        {
            return 0.0;
        }

        return SurfacePressureKPa * Math.Exp(exponent);
    }

    /// <summary>
    /// Приближённая плотность на высоте <paramref name="altitudeKm"/> по шкале высот у поверхности, кг/м³.
    /// </summary>
    /// <param name="altitudeKm">Высота над опорным уровнем, км (отрицательная прижимается к 0).</param>
    /// <returns>Плотность, кг/м³ (0 для безвоздушного мира).</returns>
    public double DensityAt(double altitudeKm)
    {
        double h = double.IsFinite(altitudeKm) ? Math.Max(0.0, altitudeKm) : 0.0;
        double scale = ScaleHeightKm;
        if (!HasAtmosphere || scale <= 0.0)
        {
            return 0.0;
        }

        if (h <= 0.0)
        {
            return SurfaceDensityKgM3;
        }

        double exponent = -(h / scale);
        if (exponent < -700.0)
        {
            return 0.0;
        }

        return SurfaceDensityKgM3 * Math.Exp(exponent);
    }

    /// <summary>Локальная шкала высот на высоте <paramref name="altitudeKm"/>, км (0 для безвоздушного мира).</summary>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <returns>Шкала высот R_specific·T(h)/g, км.</returns>
    public double ScaleHeightAt(double altitudeKm)
    {
        if (!HasAtmosphere || SpecificGasConstantJPerKgK <= 0.0 || SurfaceGravityMps2 <= 0.0)
        {
            return 0.0;
        }

        return SpecificGasConstantJPerKgK * TemperatureAt(altitudeKm) / (SurfaceGravityMps2 * 1000.0);
    }

    /// <summary>
    /// Строит совместимый <see cref="AtmosphereProfile"/> (существующее ядро атмосферы) по колонке состава.
    /// </summary>
    /// <param name="planetType">Тип планеты для профиля.</param>
    /// <returns>Профиль атмосферы с молярной массой, плотностью, шкалой высот, токсичностью и нагревом входа из состава.</returns>
    /// <remarks>
    /// Метод только читает существующие типы и не изменяет мир; используется для будущей интеграции.
    /// Для газового гиганта профиль принудительно без твёрдой поверхности.
    /// </remarks>
    public AtmosphereProfile ToAtmosphereProfile(PlanetType planetType)
    {
        AtmosphereColumn clamped = Clamped();
        bool hasAtmosphere = clamped.HasAtmosphere;
        bool solid = planetType == PlanetType.GasGiant ? false : clamped.HasSolidSurface;
        double maxDepth = solid ? 0.0 : (clamped.MaxDepthKm > 0.0 ? clamped.MaxDepthKm : (planetType == PlanetType.GasGiant ? 300.0 : 0.0));

        AtmosphereCloudProfile clouds = AtmosphereCloudModel.Derive(clamped);
        AtmosphereEntryImpact entry = AtmosphereEntryModel.Derive(clamped);
        AtmosphereToxicityAssessment toxicity = AtmosphereHazards.DeriveToxicity(clamped, clouds);
        AtmosphereWeather weather = AtmosphereWeatherModel.Derive(clamped, clouds);
        double molarMass = hasAtmosphere ? clamped.MeanMolarMassGPerMol : 0.0;
        double density = hasAtmosphere ? clamped.SurfaceDensityKgM3 : 0.0;
        double scaleHeight = hasAtmosphere ? clamped.ScaleHeightKm : 0.0;
        string code = hasAtmosphere ? Truncate(clamped.Composition.CompositionCode, 64) : "vacuum";
        string description = hasAtmosphere ? Truncate(clamped.Composition.Description, 512) : "вакуум";

        return new AtmosphereProfile
        {
            PlanetType = planetType,
            AtmosphereClass = ClassifyClass(planetType, hasAtmosphere, clamped.SurfacePressureKPa, solid),
            CompositionCode = string.IsNullOrEmpty(code) ? "vacuum" : code,
            CompositionDescription = description,
            MeanMolarMassGPerMol = molarMass,
            HasAtmosphere = hasAtmosphere,
            HasSolidSurface = solid,
            SurfaceGravityMps2 = clamped.SurfaceGravityMps2,
            SurfacePressureKPa = hasAtmosphere ? clamped.SurfacePressureKPa : 0.0,
            SurfaceDensityKgM3 = density,
            SurfaceTemperatureK = clamped.SurfaceTemperatureK,
            LapseRateKPerKm = hasAtmosphere ? clamped.LapseRateKPerKm : 0.0,
            TemperatureFloorK = hasAtmosphere ? clamped.TemperatureFloorK : clamped.SurfaceTemperatureK,
            ScaleHeightKm = scaleHeight,
            TopAltitudeKm = hasAtmosphere ? clamped.TopAltitudeKm : 0.0,
            TroposphereTopKm = hasAtmosphere ? clamped.TroposphereTopKm : 0.0,
            StratosphereTopKm = hasAtmosphere ? clamped.StratosphereTopKm : 0.0,
            MesosphereTopKm = hasAtmosphere ? clamped.MesosphereTopKm : 0.0,
            EntryHeatCoefficient = hasAtmosphere ? entry.EntryHeatCoefficient : 0.0,
            SurfaceHeatFluxWPerM2 = 0.0,
            SurfaceHeatTransferWPerM2K = hasAtmosphere ? 30.0 : 20.0,
            SurfaceRadiationSvPerHour = 0.0,
            SurfaceToxicity = hasAtmosphere ? toxicity.ToxicityIndex01 : 0.0,
            TurbulenceFactor = hasAtmosphere ? weather.StormIntensity01 : 0.0,
            MaxDepthKm = maxDepth,
        };
    }

    private static AtmosphereClass ClassifyClass(PlanetType planetType, bool hasAtmosphere, double pressureKPa, bool solid)
    {
        if (!solid && planetType == PlanetType.GasGiant)
        {
            return AtmosphereClass.GasGiant;
        }

        if (!hasAtmosphere)
        {
            return AtmosphereClass.None;
        }

        if (pressureKPa < 1.0)
        {
            return AtmosphereClass.Trace;
        }

        if (pressureKPa < 40.0)
        {
            return AtmosphereClass.Thin;
        }

        if (pressureKPa > 400.0)
        {
            return AtmosphereClass.Dense;
        }

        return AtmosphereClass.Standard;
    }

    private static double ClampFinite(double value, double min, double max, double fallback)
    {
        if (!double.IsFinite(value))
        {
            return Math.Clamp(fallback, min, max);
        }

        return Math.Clamp(value, min, max);
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value ?? string.Empty;
        }

        return value.Substring(0, maxLength);
    }
}
