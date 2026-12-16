using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Atmosphere;

/// <summary>
/// Неизменяемый профиль атмосферы планеты и связанных поверхностных опасностей.
/// </summary>
/// <remarks>
/// <para>
/// Все физические величины хранятся в СИ-совместимых единицах: высоты и шкала высот — километры,
/// давление — килопаскали, плотность — кг/м³, температура — кельвины, скорость — км/с,
/// тепловой поток — Вт/м², мощность теплообмена — Вт/(м²·К), радиация — Зв/ч.
/// </para>
/// <para>
/// Профиль строится детерминированно по <see cref="PlanetType"/> (<see cref="DefaultFor"/>) или по
/// данным планеты (<see cref="FromPlanet"/>): температура и гравитация берутся из <see cref="PlanetData"/>,
/// но клампятся в допустимые пределы, а плотность и шкала высот пересчитываются по уравнению состояния
/// идеального газа. Безвоздушные миры (<see cref="PlanetType.Rocky"/>) имеют нулевые давление/плотность
/// и нулевую границу атмосферы; ледяные — следовую атмосферу; газовые гиганты — протяжённую плотную
/// атмосферу без твёрдой поверхности (<see cref="HasSolidSurface"/> = <see langword="false"/>).
/// </para>
/// <para>Чистые данные без состояния; JSON round-trip выполняет <see cref="AtmosphereJson"/>.</para>
/// </remarks>
public sealed record AtmosphereProfile
{
    /// <summary>Минимальная допустимая температура поверхности, К.</summary>
    public const double MinSurfaceTemperatureK = 40.0;

    /// <summary>Максимальная допустимая температура поверхности, К.</summary>
    public const double MaxSurfaceTemperatureK = 2000.0;

    /// <summary>Минимальная допустимая гравитация поверхности, м/с².</summary>
    public const double MinSurfaceGravityMps2 = 0.5;

    /// <summary>Максимальная допустимая гравитация поверхности, м/с².</summary>
    public const double MaxSurfaceGravityMps2 = 200.0;

    /// <summary>Максимальная допустимая протяжённость атмосферы вверх, км.</summary>
    public const double MaxTopAltitudeKm = 5000.0;

    /// <summary>Максимальная допустимая глубина газового гиганта ниже опорного уровня, км.</summary>
    public const double MaxDepthLimitKm = 2000.0;

    /// <summary>Тип планеты, к которому относится профиль.</summary>
    public PlanetType PlanetType { get; init; }

    /// <summary>Класс плотности атмосферы.</summary>
    public AtmosphereClass AtmosphereClass { get; init; }

    /// <summary>Машиночитаемый слаг состава атмосферы (латиница, например <c>n2-o2</c>).</summary>
    public string CompositionCode { get; init; } = string.Empty;

    /// <summary>Человекочитаемое описание состава атмосферы.</summary>
    public string CompositionDescription { get; init; } = string.Empty;

    /// <summary>Средняя молярная масса газа, г/моль (0 для безвоздушных миров).</summary>
    public double MeanMolarMassGPerMol { get; init; }

    /// <summary>Есть ли у планеты атмосфера (ненулевые давление и плотность).</summary>
    public bool HasAtmosphere { get; init; }

    /// <summary>Есть ли твёрдая поверхность (ложь для газовых гигантов).</summary>
    public bool HasSolidSurface { get; init; } = true;

    /// <summary>Гравитация поверхности, м/с².</summary>
    public double SurfaceGravityMps2 { get; init; }

    /// <summary>Давление у поверхности (для газового гиганта — на опорном уровне 1 бар), кПа.</summary>
    public double SurfacePressureKPa { get; init; }

    /// <summary>Плотность у поверхности (для газового гиганта — на опорном уровне 1 бар), кг/м³.</summary>
    public double SurfaceDensityKgM3 { get; init; }

    /// <summary>Температура у поверхности, К.</summary>
    public double SurfaceTemperatureK { get; init; }

    /// <summary>Температурный градиент в тропосфере, К/км (положительный — похолодание с высотой).</summary>
    public double LapseRateKPerKm { get; init; }

    /// <summary>Температурный пол (температура стратопаузы/изотермического слоя), К.</summary>
    public double TemperatureFloorK { get; init; }

    /// <summary>Шкала высот у поверхности H = R_specific·T/g, км (0 для безвоздушных).</summary>
    public double ScaleHeightKm { get; init; }

    /// <summary>Верхняя граница атмосферы (карман/линия Кармана), км.</summary>
    public double TopAltitudeKm { get; init; }

    /// <summary>Верх тропосферы (тропопауза), км.</summary>
    public double TroposphereTopKm { get; init; }

    /// <summary>Верх стратосферы (стратопауза), км.</summary>
    public double StratosphereTopKm { get; init; }

    /// <summary>Верх мезосферы (мезопауза), км.</summary>
    public double MesosphereTopKm { get; init; }

    /// <summary>Коэффициент эффективного теплового потока входа (доля кинетической энергии потока).</summary>
    public double EntryHeatCoefficient { get; init; }

    /// <summary>Внешний тепловой поток от поверхности (магма/вулканизм/внутренний нагрев), Вт/м².</summary>
    public double SurfaceHeatFluxWPerM2 { get; init; }

    /// <summary>Коэффициент конвективного/контактного теплообмена с поверхностью, Вт/(м²·К).</summary>
    public double SurfaceHeatTransferWPerM2K { get; init; }

    /// <summary>Мощность дозы радиации у поверхности, Зв/ч.</summary>
    public double SurfaceRadiationSvPerHour { get; init; }

    /// <summary>Индекс токсичности поверхности/атмосферы (0 — безопасно, 1 — предельно токсично).</summary>
    public double SurfaceToxicity { get; init; }

    /// <summary>Коэффициент турбулентности атмосферы (0..1).</summary>
    public double TurbulenceFactor { get; init; }

    /// <summary>Максимальная глубина ниже опорного уровня для мира без твёрдой поверхности, км (0 для твёрдых).</summary>
    public double MaxDepthKm { get; init; }

    /// <summary>Удельная газовая постоянная R_specific = R/M, Дж/(кг·К).</summary>
    public double SpecificGasConstantJPerKgK
        => HasAtmosphere && MeanMolarMassGPerMol > 0.0
            ? AtmosphereMath.UniversalGasConstant / MeanMolarMassGPerMol
            : 0.0;

    /// <summary>Температура поверхности в градусах Цельсия.</summary>
    public double SurfaceTemperatureCelsius => SurfaceTemperatureK - AtmosphereMath.KelvinOffset;

    /// <summary>Безвоздушная ли планета (нет ни давления, ни плотности).</summary>
    public bool IsAirless => !HasAtmosphere || SurfacePressureKPa <= 0.0 || SurfaceDensityKgM3 <= 0.0;

    /// <summary>
    /// Возвращает профиль атмосферы по умолчанию для типа планеты.
    /// </summary>
    /// <param name="type">Тип планеты.</param>
    /// <returns>Детерминированный профиль с физически согласованными плотностью и шкалой высот.</returns>
    public static AtmosphereProfile DefaultFor(PlanetType type) => type switch
    {
        PlanetType.GasGiant => Create(
            PlanetType.GasGiant,
            AtmosphereClass.GasGiant,
            "h2-he",
            "водород, гелий и следы метана",
            molarMassGPerMol: 2.3,
            hasAtmosphere: true,
            hasSolidSurface: false,
            pressureKPa: 100.0,
            temperatureK: 153.15,
            lapseKPerKm: 0.5,
            floorK: 85.0,
            topKm: 1500.0,
            tropKm: 50.0,
            stratoKm: 350.0,
            mesoKm: 900.0,
            heatCoefficient: 2.2e-4,
            surfaceHeatFlux: 20.0,
            heatTransfer: 20.0,
            radiationSvPerHour: 15.0,
            toxicity: 0.0,
            turbulence: 1.0,
            maxDepthKm: 300.0),
        PlanetType.Ice => Create(
            PlanetType.Ice,
            AtmosphereClass.Trace,
            "n2-ch4-trace",
            "следы азота и метана",
            molarMassGPerMol: 28.0,
            hasAtmosphere: true,
            hasSolidSurface: true,
            pressureKPa: 0.05,
            temperatureK: 113.15,
            lapseKPerKm: 0.8,
            floorK: 70.0,
            topKm: 30.0,
            tropKm: 8.0,
            stratoKm: 18.0,
            mesoKm: 26.0,
            heatCoefficient: 1.2e-4,
            surfaceHeatFlux: 0.0,
            heatTransfer: 25.0,
            radiationSvPerHour: 0.3,
            toxicity: 0.05,
            turbulence: 0.25),
        PlanetType.Oceanic => Create(
            PlanetType.Oceanic,
            AtmosphereClass.Standard,
            "n2-o2",
            "азот, кислород, аргон",
            molarMassGPerMol: 28.97,
            hasAtmosphere: true,
            hasSolidSurface: true,
            pressureKPa: 101.325,
            temperatureK: 288.15,
            lapseKPerKm: 6.5,
            floorK: 216.65,
            topKm: 100.0,
            tropKm: 11.0,
            stratoKm: 50.0,
            mesoKm: 85.0,
            heatCoefficient: 2.0e-4,
            surfaceHeatFlux: 0.0,
            heatTransfer: 40.0,
            radiationSvPerHour: 0.03,
            toxicity: 0.0,
            turbulence: 0.4),
        PlanetType.Jungle => Create(
            PlanetType.Jungle,
            AtmosphereClass.Standard,
            "n2-o2-h2o",
            "влажный азот, кислород, пары воды",
            molarMassGPerMol: 28.5,
            hasAtmosphere: true,
            hasSolidSurface: true,
            pressureKPa: 110.0,
            temperatureK: 303.15,
            lapseKPerKm: 6.0,
            floorK: 225.0,
            topKm: 100.0,
            tropKm: 13.0,
            stratoKm: 52.0,
            mesoKm: 85.0,
            heatCoefficient: 2.0e-4,
            surfaceHeatFlux: 0.0,
            heatTransfer: 45.0,
            radiationSvPerHour: 0.05,
            toxicity: 0.1,
            turbulence: 0.6),
        PlanetType.Desert => Create(
            PlanetType.Desert,
            AtmosphereClass.Thin,
            "co2-n2",
            "углекислый газ и азот, пылевые взвеси",
            molarMassGPerMol: 43.0,
            hasAtmosphere: true,
            hasSolidSurface: true,
            pressureKPa: 85.0,
            temperatureK: 353.15,
            lapseKPerKm: 4.0,
            floorK: 200.0,
            topKm: 90.0,
            tropKm: 12.0,
            stratoKm: 45.0,
            mesoKm: 75.0,
            heatCoefficient: 2.0e-4,
            surfaceHeatFlux: 30.0,
            heatTransfer: 35.0,
            radiationSvPerHour: 0.25,
            toxicity: 0.05,
            turbulence: 0.5),
        PlanetType.Volcanic => Create(
            PlanetType.Volcanic,
            AtmosphereClass.Dense,
            "co2-so2",
            "углекислый газ, сернистый газ, пепел",
            molarMassGPerMol: 44.0,
            hasAtmosphere: true,
            hasSolidSurface: true,
            pressureKPa: 180.0,
            temperatureK: 673.15,
            lapseKPerKm: 3.0,
            floorK: 350.0,
            topKm: 120.0,
            tropKm: 10.0,
            stratoKm: 45.0,
            mesoKm: 90.0,
            heatCoefficient: 2.4e-4,
            surfaceHeatFlux: 30000.0,
            heatTransfer: 60.0,
            radiationSvPerHour: 0.6,
            toxicity: 0.25,
            turbulence: 0.9),
        PlanetType.Toxic => Create(
            PlanetType.Toxic,
            AtmosphereClass.Dense,
            "co2-so2-cl2",
            "углекислый газ, сернистые и хлорные соединения",
            molarMassGPerMol: 45.0,
            hasAtmosphere: true,
            hasSolidSurface: true,
            pressureKPa: 220.0,
            temperatureK: 393.15,
            lapseKPerKm: 5.0,
            floorK: 230.0,
            topKm: 110.0,
            tropKm: 12.0,
            stratoKm: 50.0,
            mesoKm: 90.0,
            heatCoefficient: 2.2e-4,
            surfaceHeatFlux: 0.0,
            heatTransfer: 50.0,
            radiationSvPerHour: 0.1,
            toxicity: 0.85,
            turbulence: 0.8),
        PlanetType.Radioactive => Create(
            PlanetType.Radioactive,
            AtmosphereClass.Thin,
            "ar-xe",
            "аргон, ксенон, радиоактивная пыль",
            molarMassGPerMol: 50.0,
            hasAtmosphere: true,
            hasSolidSurface: true,
            pressureKPa: 95.0,
            temperatureK: 473.15,
            lapseKPerKm: 4.0,
            floorK: 240.0,
            topKm: 100.0,
            tropKm: 12.0,
            stratoKm: 48.0,
            mesoKm: 85.0,
            heatCoefficient: 2.1e-4,
            surfaceHeatFlux: 150.0,
            heatTransfer: 35.0,
            radiationSvPerHour: 25.0,
            toxicity: 0.3,
            turbulence: 0.5),
        PlanetType.Exotic => Create(
            PlanetType.Exotic,
            AtmosphereClass.Thin,
            "n2-ch4-haze",
            "азотно-метановая дымка неизвестной природы",
            molarMassGPerMol: 18.5,
            hasAtmosphere: true,
            hasSolidSurface: true,
            pressureKPa: 60.0,
            temperatureK: 323.15,
            lapseKPerKm: 2.5,
            floorK: 180.0,
            topKm: 90.0,
            tropKm: 10.0,
            stratoKm: 43.0,
            mesoKm: 75.0,
            heatCoefficient: 1.8e-4,
            surfaceHeatFlux: 0.0,
            heatTransfer: 30.0,
            radiationSvPerHour: 1.2,
            toxicity: 0.4,
            turbulence: 0.7),
        _ => Create(
            PlanetType.Rocky,
            AtmosphereClass.None,
            "none",
            "атмосфера отсутствует",
            molarMassGPerMol: 0.0,
            hasAtmosphere: false,
            hasSolidSurface: true,
            pressureKPa: 0.0,
            temperatureK: 283.15,
            lapseKPerKm: 0.0,
            floorK: 283.15,
            topKm: 0.0,
            tropKm: 0.0,
            stratoKm: 0.0,
            mesoKm: 0.0,
            heatCoefficient: 0.0,
            surfaceHeatFlux: 0.0,
            heatTransfer: 8.0,
            radiationSvPerHour: 1.6,
            toxicity: 0.0,
            turbulence: 0.0),
    };

    /// <summary>
    /// Строит профиль по данным планеты: тип задаёт состав и структуру, а температура поверхности
    /// и гравитация берутся из <see cref="PlanetData"/> и клампятся; плотность и шкала высот
    /// пересчитываются по идеальному газу.
    /// </summary>
    /// <param name="planet">Данные планеты.</param>
    /// <returns>Детерминированный профиль атмосферы.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static AtmosphereProfile FromPlanet(PlanetData planet)
    {
        ArgumentNullException.ThrowIfNull(planet);
        AtmosphereProfile baseline = DefaultFor(planet.Type);
        double temperatureK = ClampSurfaceTemperature(planet.TemperatureCelsius + AtmosphereMath.KelvinOffset);
        double gravity = planet.Gravity > 0.0 && double.IsFinite(planet.Gravity)
            ? Math.Clamp(planet.Gravity * AtmosphereMath.StandardGravityMps2, MinSurfaceGravityMps2, MaxSurfaceGravityMps2)
            : baseline.SurfaceGravityMps2;
        double floorK = baseline.HasAtmosphere
            ? Math.Min(baseline.TemperatureFloorK, temperatureK)
            : temperatureK;
        double density = baseline.HasAtmosphere
            ? baseline.SurfacePressureKPa * 1000.0 / (baseline.SpecificGasConstantJPerKgK * temperatureK)
            : 0.0;
        double scaleHeight = baseline.HasAtmosphere
            ? baseline.SpecificGasConstantJPerKgK * temperatureK / (gravity * 1000.0)
            : 0.0;
        string description = string.IsNullOrWhiteSpace(planet.Atmosphere)
            ? baseline.CompositionDescription
            : planet.Atmosphere;
        return baseline with
        {
            CompositionDescription = description,
            SurfaceTemperatureK = temperatureK,
            TemperatureFloorK = floorK,
            SurfaceGravityMps2 = gravity,
            SurfaceDensityKgM3 = density,
            ScaleHeightKm = scaleHeight,
        };
    }

    /// <summary>
    /// Возвращает копию профиля с клампированными числовыми полями и упорядоченными границами слоёв.
    /// </summary>
    /// <remarks>
    /// Используется для защиты от некорректных внешних данных перед расчётом; JSON-загрузка при этом
    /// строго отвергает битые значения, чтобы не скрывать повреждённый сейв.
    /// </remarks>
    public AtmosphereProfile Clamped()
    {
        double gravity = AtmosphereMath.ClampFinite(SurfaceGravityMps2, MinSurfaceGravityMps2, MaxSurfaceGravityMps2, 9.80665);
        double temperature = ClampSurfaceTemperature(SurfaceTemperatureK);
        bool hasAtmosphere = HasAtmosphere && !IsAirless;
        double pressure = hasAtmosphere ? Math.Clamp(Safe(SurfacePressureKPa), 0.0, 1.0e7) : 0.0;
        double molarMass = hasAtmosphere ? Math.Clamp(Safe(MeanMolarMassGPerMol), 0.2, 500.0) : 0.0;
        double density;
        if (hasAtmosphere)
        {
            double specific = AtmosphereMath.UniversalGasConstant / molarMass;
            density = pressure > 0.0 && SurfaceDensityKgM3 > 0.0 && double.IsFinite(SurfaceDensityKgM3)
                ? SurfaceDensityKgM3
                : pressure * 1000.0 / (specific * temperature);
            density = Math.Clamp(density, 1.0e-12, 1.0e6);
        }
        else
        {
            density = 0.0;
        }

        double top = hasAtmosphere ? Math.Clamp(Safe(TopAltitudeKm), 0.0, MaxTopAltitudeKm) : 0.0;
        if (hasAtmosphere && top <= 0.0)
        {
            top = 1.0;
        }

        double lapse = hasAtmosphere ? Math.Clamp(Safe(LapseRateKPerKm), 0.0, 200.0) : 0.0;
        double floorK = hasAtmosphere ? Math.Clamp(Safe(TemperatureFloorK), 1.0, temperature) : temperature;
        double scale = hasAtmosphere
            ? Math.Clamp(Safe(ScaleHeightKm) > 0.0 ? ScaleHeightKm : (AtmosphereMath.UniversalGasConstant / molarMass) * temperature / (gravity * 1000.0), 0.01, 1000.0)
            : 0.0;

        double trop = hasAtmosphere ? Math.Clamp(Safe(TroposphereTopKm), 0.0, top) : 0.0;
        double strato = hasAtmosphere ? Math.Clamp(Safe(StratosphereTopKm), trop, top) : 0.0;
        double meso = hasAtmosphere ? Math.Clamp(Safe(MesosphereTopKm), strato, top) : 0.0;
        bool solid = HasSolidSurface;
        double maxDepth = solid ? 0.0 : Math.Clamp(Safe(MaxDepthKm), 0.0, MaxDepthLimitKm);
        double heatCoefficient = Math.Clamp(Safe(EntryHeatCoefficient), 0.0, 1.0);
        string code = string.IsNullOrWhiteSpace(CompositionCode) ? "unknown" : CompositionCode.Trim();

        return this with
        {
            CompositionCode = code,
            CompositionDescription = CompositionDescription ?? string.Empty,
            MeanMolarMassGPerMol = molarMass,
            HasAtmosphere = hasAtmosphere,
            SurfaceGravityMps2 = gravity,
            SurfacePressureKPa = pressure,
            SurfaceDensityKgM3 = density,
            SurfaceTemperatureK = temperature,
            LapseRateKPerKm = lapse,
            TemperatureFloorK = floorK,
            ScaleHeightKm = scale,
            TopAltitudeKm = top,
            TroposphereTopKm = trop,
            StratosphereTopKm = strato,
            MesosphereTopKm = meso,
            EntryHeatCoefficient = heatCoefficient,
            SurfaceHeatFluxWPerM2 = Math.Clamp(Safe(SurfaceHeatFluxWPerM2), 0.0, 1.0e9),
            SurfaceHeatTransferWPerM2K = Math.Clamp(Safe(SurfaceHeatTransferWPerM2K), 0.0, 1.0e5),
            SurfaceRadiationSvPerHour = Math.Clamp(Safe(SurfaceRadiationSvPerHour), 0.0, 1.0e6),
            SurfaceToxicity = Math.Clamp(Safe(SurfaceToxicity), 0.0, 10.0),
            TurbulenceFactor = Math.Clamp(Safe(TurbulenceFactor), 0.0, 1.0),
            MaxDepthKm = maxDepth,
        };
    }

    private static AtmosphereProfile Create(
        PlanetType type,
        AtmosphereClass atmosphereClass,
        string compositionCode,
        string compositionDescription,
        double molarMassGPerMol,
        bool hasAtmosphere,
        bool hasSolidSurface,
        double pressureKPa,
        double temperatureK,
        double lapseKPerKm,
        double floorK,
        double topKm,
        double tropKm,
        double stratoKm,
        double mesoKm,
        double heatCoefficient,
        double surfaceHeatFlux,
        double heatTransfer,
        double radiationSvPerHour,
        double toxicity,
        double turbulence,
        double maxDepthKm = 0.0)
    {
        double gravity = ScaleModelV2.PlanetSurfaceGravityG(type) * AtmosphereMath.StandardGravityMps2;
        double specific = hasAtmosphere && molarMassGPerMol > 0.0
            ? AtmosphereMath.UniversalGasConstant / molarMassGPerMol
            : 0.0;
        double density = hasAtmosphere && specific > 0.0
            ? pressureKPa * 1000.0 / (specific * temperatureK)
            : 0.0;
        double scaleHeight = hasAtmosphere && specific > 0.0
            ? specific * temperatureK / (gravity * 1000.0)
            : 0.0;

        return new AtmosphereProfile
        {
            PlanetType = type,
            AtmosphereClass = atmosphereClass,
            CompositionCode = compositionCode,
            CompositionDescription = compositionDescription,
            MeanMolarMassGPerMol = molarMassGPerMol,
            HasAtmosphere = hasAtmosphere,
            HasSolidSurface = hasSolidSurface,
            SurfaceGravityMps2 = gravity,
            SurfacePressureKPa = hasAtmosphere ? pressureKPa : 0.0,
            SurfaceDensityKgM3 = density,
            SurfaceTemperatureK = temperatureK,
            LapseRateKPerKm = hasAtmosphere ? lapseKPerKm : 0.0,
            TemperatureFloorK = hasAtmosphere ? floorK : temperatureK,
            ScaleHeightKm = scaleHeight,
            TopAltitudeKm = hasAtmosphere ? topKm : 0.0,
            TroposphereTopKm = hasAtmosphere ? tropKm : 0.0,
            StratosphereTopKm = hasAtmosphere ? stratoKm : 0.0,
            MesosphereTopKm = hasAtmosphere ? mesoKm : 0.0,
            EntryHeatCoefficient = hasAtmosphere ? heatCoefficient : 0.0,
            SurfaceHeatFluxWPerM2 = surfaceHeatFlux,
            SurfaceHeatTransferWPerM2K = heatTransfer,
            SurfaceRadiationSvPerHour = radiationSvPerHour,
            SurfaceToxicity = toxicity,
            TurbulenceFactor = turbulence,
            MaxDepthKm = hasSolidSurface ? 0.0 : maxDepthKm,
        };
    }

    private static double ClampSurfaceTemperature(double kelvin)
    {
        if (!double.IsFinite(kelvin))
        {
            return 288.15;
        }

        return Math.Clamp(kelvin, MinSurfaceTemperatureK, MaxSurfaceTemperatureK);
    }

    private static double Safe(double value) => double.IsFinite(value) ? value : 0.0;
}
