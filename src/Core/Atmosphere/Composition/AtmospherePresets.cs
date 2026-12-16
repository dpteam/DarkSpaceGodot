using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Идентификатор детерминированного пресета состава атмосферы.</summary>
public enum AtmospherePresetKind
{
    /// <summary>Произвольная колонка без привязки к пресету (используется по умолчанию в анализаторе и сохранениях).</summary>
    Custom = 0,

    /// <summary>Безвоздушный каменистый мир (вакуум).</summary>
    Airless = 1,

    /// <summary>Венероподобная плотная CO2-атмосфера с сернокислотными облаками.</summary>
    VenusianAcid = 2,

    /// <summary>Землеподобная азотно-кислородная атмосфера с водными облаками.</summary>
    Earthlike = 3,

    /// <summary>Тонкая марсианская CO2-атмосфера с пылью и ледяными перистыми облаками.</summary>
    ThinMartian = 4,

    /// <summary>Титаноподобная азотно-метановая атмосфера с метановыми облаками и оранжевой дымкой.</summary>
    TitanMethane = 5,

    /// <summary>Холодная тонкая ледяная атмосфера с ледяными перистыми облаками.</summary>
    Icy = 6,

    /// <summary>Вулканическая атмосфера SO2/пепла с тёмным небом.</summary>
    Volcanic = 7,

    /// <summary>Газовый гигант: водород/гелий с аммиачными и глубинными водными облаками.</summary>
    GasGiant = 8,

    /// <summary>Экзотический хлорный мир: HCl/Cl2/SO2, жёлто-зелёная дымка и кислотные дожди.</summary>
    ExoticChlorine = 9,

    /// <summary>Экзотический горячий мир паров металлов и силикатов.</summary>
    ExoticMetalVapor = 10,

    /// <summary>Радиоактивный мир: аргон/ксенон/криптон/CO2 с радоном и пылью.</summary>
    Radioactive = 11,
}

/// <summary>Детерминированный пресет колонки атмосферы (архетип состава и физических параметров).</summary>
public sealed record AtmospherePreset
{
    /// <summary>Идентификатор пресета.</summary>
    public AtmospherePresetKind Kind { get; init; }

    /// <summary>Тип планеты, к которому относится архетип.</summary>
    public PlanetType PlanetType { get; init; }

    /// <summary>Молярный состав атмосферы.</summary>
    public AtmosphereComposition Composition { get; init; } = AtmosphereComposition.Empty;

    /// <summary>Давление у поверхности, кПа.</summary>
    public double SurfacePressureKPa { get; init; }

    /// <summary>Температура у поверхности, К.</summary>
    public double SurfaceTemperatureK { get; init; }

    /// <summary>Ускорение свободного падения, м/с².</summary>
    public double SurfaceGravityMps2 { get; init; }

    /// <summary>Температурный градиент, К/км.</summary>
    public double LapseRateKPerKm { get; init; }

    /// <summary>Температурный пол, К.</summary>
    public double TemperatureFloorK { get; init; }

    /// <summary>Верхняя граница атмосферы, км.</summary>
    public double TopAltitudeKm { get; init; }

    /// <summary>Верх тропосферы, км.</summary>
    public double TroposphereTopKm { get; init; }

    /// <summary>Верх стратосферы, км.</summary>
    public double StratosphereTopKm { get; init; }

    /// <summary>Верх мезосферы, км.</summary>
    public double MesosphereTopKm { get; init; }

    /// <summary>Период вращения, ч.</summary>
    public double RotationPeriodHours { get; init; }

    /// <summary>Есть ли твёрдая поверхность.</summary>
    public bool HasSolidSurface { get; init; } = true;

    /// <summary>Максимальная глубина для мира без твёрдой поверхности, км.</summary>
    public double MaxDepthKm { get; init; }

    /// <summary>Строит нормированную колонку атмосферы из пресета.</summary>
    /// <returns>Колонка атмосферы.</returns>
    public AtmosphereColumn ToColumn() => AtmosphereColumn.Create(
        Composition,
        SurfacePressureKPa,
        SurfaceTemperatureK,
        SurfaceGravityMps2,
        LapseRateKPerKm,
        TemperatureFloorK,
        TopAltitudeKm,
        TroposphereTopKm,
        StratosphereTopKm,
        MesosphereTopKm,
        RotationPeriodHours,
        HasSolidSurface,
        MaxDepthKm);
}

/// <summary>
/// Каталог детерминированных пресетов атмосферы (Венера, Земля, Марс, Титан, лёд, вулканизм, газовый гигант,
/// экзотические и радиоактивные миры).
/// </summary>
/// <remarks>
/// <para>
/// Пресеты — физические архетипы: гравитация, давление и температура заданы явно (Венера 8.87 м/с², Земля 9.81,
/// Марс 3.71, Титан 1.352), а не через <c>ScaleModelV2</c>; генератор по типу планеты, напротив, берёт гравитацию
/// типа из <c>ScaleModelV2</c> и варьирует параметры пресета сидом.
/// </para>
/// <para>Каждый пресет нормирован и согласован: O2 велик только у Земли (жизнь/фотосинтез), H2SO4/кислотные
/// облака — при SO2 + парах воды в холодном облачном слое, высокое давление даёт плотную дымку и сильный парниковый эффект.</para>
/// </remarks>
public static class AtmospherePresets
{
    private static readonly AtmospherePresetKind[] PresetKinds =
    {
        AtmospherePresetKind.Airless,
        AtmospherePresetKind.VenusianAcid,
        AtmospherePresetKind.Earthlike,
        AtmospherePresetKind.ThinMartian,
        AtmospherePresetKind.TitanMethane,
        AtmospherePresetKind.Icy,
        AtmospherePresetKind.Volcanic,
        AtmospherePresetKind.GasGiant,
        AtmospherePresetKind.ExoticChlorine,
        AtmospherePresetKind.ExoticMetalVapor,
        AtmospherePresetKind.Radioactive,
    };

    /// <summary>Все определённые пресеты (без <see cref="AtmospherePresetKind.Custom"/>) в фиксированном порядке.</summary>
    public static IReadOnlyList<AtmospherePresetKind> AllPresets => PresetKinds;

    /// <summary>Возвращает пресет по идентификатору.</summary>
    /// <param name="kind">Идентификатор пресета.</param>
    /// <returns>Детерминированный пресет.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если пресет не определён или указан <see cref="AtmospherePresetKind.Custom"/>.</exception>
    public static AtmospherePreset Get(AtmospherePresetKind kind) => kind switch
    {
        AtmospherePresetKind.Airless => Airless(),
        AtmospherePresetKind.VenusianAcid => VenusianAcid(),
        AtmospherePresetKind.Earthlike => Earthlike(),
        AtmospherePresetKind.ThinMartian => ThinMartian(),
        AtmospherePresetKind.TitanMethane => TitanMethane(),
        AtmospherePresetKind.Icy => Icy(),
        AtmospherePresetKind.Volcanic => Volcanic(),
        AtmospherePresetKind.GasGiant => GasGiant(),
        AtmospherePresetKind.ExoticChlorine => ExoticChlorine(),
        AtmospherePresetKind.ExoticMetalVapor => ExoticMetalVapor(),
        AtmospherePresetKind.Radioactive => Radioactive(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный или неопределённый пресет атмосферы."),
    };

    private static AtmospherePreset Airless() => new()
    {
        Kind = AtmospherePresetKind.Airless,
        PlanetType = PlanetType.Rocky,
        Composition = AtmosphereComposition.Empty,
        SurfacePressureKPa = 0.0,
        SurfaceTemperatureK = 283.15,
        SurfaceGravityMps2 = 3.73,
        LapseRateKPerKm = 0.0,
        TemperatureFloorK = 283.15,
        TopAltitudeKm = 0.0,
        TroposphereTopKm = 0.0,
        StratosphereTopKm = 0.0,
        MesosphereTopKm = 0.0,
        RotationPeriodHours = 24.0,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset VenusianAcid() => new()
    {
        Kind = AtmospherePresetKind.VenusianAcid,
        PlanetType = PlanetType.Toxic,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, 0.9645),
            (AtmosphereSpecies.N2, 0.0346),
            (AtmosphereSpecies.SO2, 0.0004),
            (AtmosphereSpecies.Ar, 0.00007),
            (AtmosphereSpecies.H2O, 0.00002),
            (AtmosphereSpecies.H2SO4, 0.00002),
            (AtmosphereSpecies.CO, 0.000017),
            (AtmosphereSpecies.He, 0.000012),
            (AtmosphereSpecies.Ne, 0.000004),
            (AtmosphereSpecies.HCl, 0.0000005),
            (AtmosphereSpecies.HF, 0.00000003),
            (AtmosphereSpecies.Kr, 0.0000001)),
        SurfacePressureKPa = 9200.0,
        SurfaceTemperatureK = 737.0,
        SurfaceGravityMps2 = 8.87,
        LapseRateKPerKm = 8.0,
        TemperatureFloorK = 350.0,
        TopAltitudeKm = 250.0,
        TroposphereTopKm = 65.0,
        StratosphereTopKm = 130.0,
        MesosphereTopKm = 190.0,
        RotationPeriodHours = 2802.4,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset Earthlike() => new()
    {
        Kind = AtmospherePresetKind.Earthlike,
        PlanetType = PlanetType.Oceanic,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.78084),
            (AtmosphereSpecies.O2, 0.20946),
            (AtmosphereSpecies.Ar, 0.00934),
            (AtmosphereSpecies.H2O, 0.004),
            (AtmosphereSpecies.CO2, 0.0004),
            (AtmosphereSpecies.Ne, 0.000018),
            (AtmosphereSpecies.He, 0.000005),
            (AtmosphereSpecies.CH4, 0.000002),
            (AtmosphereSpecies.Kr, 0.000001),
            (AtmosphereSpecies.O3, 0.00000004),
            (AtmosphereSpecies.H2, 0.0000005),
            (AtmosphereSpecies.CO, 0.0000002),
            (AtmosphereSpecies.SO2, 0.0000001)),
        SurfacePressureKPa = 101.325,
        SurfaceTemperatureK = 288.15,
        SurfaceGravityMps2 = 9.81,
        LapseRateKPerKm = 6.5,
        TemperatureFloorK = 216.65,
        TopAltitudeKm = 100.0,
        TroposphereTopKm = 11.0,
        StratosphereTopKm = 50.0,
        MesosphereTopKm = 85.0,
        RotationPeriodHours = 24.0,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset ThinMartian() => new()
    {
        Kind = AtmospherePresetKind.ThinMartian,
        PlanetType = PlanetType.Desert,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, 0.95),
            (AtmosphereSpecies.N2, 0.027),
            (AtmosphereSpecies.Ar, 0.018),
            (AtmosphereSpecies.O2, 0.0013),
            (AtmosphereSpecies.CO, 0.0007),
            (AtmosphereSpecies.H2O, 0.0002),
            (AtmosphereSpecies.SO2, 0.00001),
            (AtmosphereSpecies.Dust, 0.003),
            (AtmosphereSpecies.Ne, 0.000002)),
        SurfacePressureKPa = 0.636,
        SurfaceTemperatureK = 210.0,
        SurfaceGravityMps2 = 3.71,
        LapseRateKPerKm = 2.5,
        TemperatureFloorK = 130.0,
        TopAltitudeKm = 80.0,
        TroposphereTopKm = 25.0,
        StratosphereTopKm = 50.0,
        MesosphereTopKm = 70.0,
        RotationPeriodHours = 24.6,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset TitanMethane() => new()
    {
        Kind = AtmospherePresetKind.TitanMethane,
        PlanetType = PlanetType.Exotic,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.944),
            (AtmosphereSpecies.CH4, 0.052),
            (AtmosphereSpecies.H2, 0.0015),
            (AtmosphereSpecies.Ar, 0.0002),
            (AtmosphereSpecies.NH3, 0.00001),
            (AtmosphereSpecies.H2O, 0.000001)),
        SurfacePressureKPa = 146.7,
        SurfaceTemperatureK = 94.0,
        SurfaceGravityMps2 = 1.352,
        LapseRateKPerKm = 1.3,
        TemperatureFloorK = 70.0,
        TopAltitudeKm = 300.0,
        TroposphereTopKm = 40.0,
        StratosphereTopKm = 120.0,
        MesosphereTopKm = 220.0,
        RotationPeriodHours = 382.0,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset Icy() => new()
    {
        Kind = AtmospherePresetKind.Icy,
        PlanetType = PlanetType.Ice,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.895),
            (AtmosphereSpecies.CH4, 0.06),
            (AtmosphereSpecies.CO, 0.025),
            (AtmosphereSpecies.Ar, 0.012),
            (AtmosphereSpecies.H2, 0.0025),
            (AtmosphereSpecies.H2O, 0.0004),
            (AtmosphereSpecies.He, 0.0005),
            (AtmosphereSpecies.Ne, 0.0001)),
        SurfacePressureKPa = 0.35,
        SurfaceTemperatureK = 160.0,
        SurfaceGravityMps2 = 1.8,
        LapseRateKPerKm = 0.8,
        TemperatureFloorK = 70.0,
        TopAltitudeKm = 60.0,
        TroposphereTopKm = 10.0,
        StratosphereTopKm = 25.0,
        MesosphereTopKm = 45.0,
        RotationPeriodHours = 40.0,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset Volcanic() => new()
    {
        Kind = AtmospherePresetKind.Volcanic,
        PlanetType = PlanetType.Volcanic,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, 0.62),
            (AtmosphereSpecies.N2, 0.10),
            (AtmosphereSpecies.SO2, 0.14),
            (AtmosphereSpecies.H2O, 0.07),
            (AtmosphereSpecies.H2S, 0.02),
            (AtmosphereSpecies.CO, 0.015),
            (AtmosphereSpecies.HCl, 0.01),
            (AtmosphereSpecies.H2, 0.008),
            (AtmosphereSpecies.HF, 0.004),
            (AtmosphereSpecies.Ash, 0.002),
            (AtmosphereSpecies.CH4, 0.001),
            (AtmosphereSpecies.MetalVapor, 0.0005),
            (AtmosphereSpecies.SilicateVapor, 0.0005)),
        SurfacePressureKPa = 180.0,
        SurfaceTemperatureK = 673.15,
        SurfaceGravityMps2 = 9.0,
        LapseRateKPerKm = 3.0,
        TemperatureFloorK = 350.0,
        TopAltitudeKm = 120.0,
        TroposphereTopKm = 10.0,
        StratosphereTopKm = 45.0,
        MesosphereTopKm = 90.0,
        RotationPeriodHours = 30.0,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset GasGiant() => new()
    {
        Kind = AtmospherePresetKind.GasGiant,
        PlanetType = PlanetType.GasGiant,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.H2, 0.86),
            (AtmosphereSpecies.He, 0.13),
            (AtmosphereSpecies.CH4, 0.005),
            (AtmosphereSpecies.NH3, 0.0015),
            (AtmosphereSpecies.H2O, 0.001),
            (AtmosphereSpecies.H2S, 0.0001),
            (AtmosphereSpecies.CO, 0.0003),
            (AtmosphereSpecies.Ne, 0.0002),
            (AtmosphereSpecies.Ar, 0.0001),
            (AtmosphereSpecies.Kr, 0.00001),
            (AtmosphereSpecies.Xe, 0.000001)),
        SurfacePressureKPa = 100.0,
        SurfaceTemperatureK = 153.15,
        SurfaceGravityMps2 = 24.2,
        LapseRateKPerKm = 0.5,
        TemperatureFloorK = 85.0,
        TopAltitudeKm = 1500.0,
        TroposphereTopKm = 50.0,
        StratosphereTopKm = 350.0,
        MesosphereTopKm = 900.0,
        RotationPeriodHours = 9.9,
        HasSolidSurface = false,
        MaxDepthKm = 300.0,
    };

    private static AtmospherePreset ExoticChlorine() => new()
    {
        Kind = AtmospherePresetKind.ExoticChlorine,
        PlanetType = PlanetType.Toxic,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, 0.45),
            (AtmosphereSpecies.N2, 0.20),
            (AtmosphereSpecies.Cl2, 0.12),
            (AtmosphereSpecies.HCl, 0.08),
            (AtmosphereSpecies.SO2, 0.06),
            (AtmosphereSpecies.H2O, 0.05),
            (AtmosphereSpecies.H2S, 0.02),
            (AtmosphereSpecies.CH4, 0.015),
            (AtmosphereSpecies.CO, 0.005)),
        SurfacePressureKPa = 220.0,
        SurfaceTemperatureK = 393.15,
        SurfaceGravityMps2 = 8.9,
        LapseRateKPerKm = 5.0,
        TemperatureFloorK = 230.0,
        TopAltitudeKm = 110.0,
        TroposphereTopKm = 12.0,
        StratosphereTopKm = 50.0,
        MesosphereTopKm = 90.0,
        RotationPeriodHours = 36.0,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset ExoticMetalVapor() => new()
    {
        Kind = AtmospherePresetKind.ExoticMetalVapor,
        PlanetType = PlanetType.Exotic,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, 0.45),
            (AtmosphereSpecies.CO, 0.20),
            (AtmosphereSpecies.MetalVapor, 0.12),
            (AtmosphereSpecies.SilicateVapor, 0.10),
            (AtmosphereSpecies.SO2, 0.06),
            (AtmosphereSpecies.N2, 0.05),
            (AtmosphereSpecies.H2O, 0.02)),
        SurfacePressureKPa = 60.0,
        SurfaceTemperatureK = 780.0,
        SurfaceGravityMps2 = 12.0,
        LapseRateKPerKm = 2.0,
        TemperatureFloorK = 300.0,
        TopAltitudeKm = 120.0,
        TroposphereTopKm = 15.0,
        StratosphereTopKm = 55.0,
        MesosphereTopKm = 95.0,
        RotationPeriodHours = 30.0,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };

    private static AtmospherePreset Radioactive() => new()
    {
        Kind = AtmospherePresetKind.Radioactive,
        PlanetType = PlanetType.Radioactive,
        Composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.Ar, 0.45),
            (AtmosphereSpecies.N2, 0.24),
            (AtmosphereSpecies.CO2, 0.17),
            (AtmosphereSpecies.Kr, 0.045),
            (AtmosphereSpecies.Xe, 0.035),
            (AtmosphereSpecies.CO, 0.02),
            (AtmosphereSpecies.He, 0.012),
            (AtmosphereSpecies.Dust, 0.003),
            (AtmosphereSpecies.H2O, 0.00005),
            (AtmosphereSpecies.SO2, 0.00001),
            (AtmosphereSpecies.Rn, 0.0000001)),
        SurfacePressureKPa = 85.0,
        SurfaceTemperatureK = 455.0,
        SurfaceGravityMps2 = 8.26,
        LapseRateKPerKm = 4.0,
        TemperatureFloorK = 240.0,
        TopAltitudeKm = 100.0,
        TroposphereTopKm = 12.0,
        StratosphereTopKm = 48.0,
        MesosphereTopKm = 85.0,
        RotationPeriodHours = 28.0,
        HasSolidSurface = true,
        MaxDepthKm = 0.0,
    };
}
