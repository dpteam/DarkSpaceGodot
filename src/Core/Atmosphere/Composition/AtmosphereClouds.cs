using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Тип (химия) облачного слоя, выводимый из состава атмосферы.</summary>
public enum AtmosphereCloudType
{
    /// <summary>Облаков нет.</summary>
    None = 0,

    /// <summary>Водные облака (капли воды, белые).</summary>
    Water = 1,

    /// <summary>Сернокислотные облака (H2SO4, жёлто-белые, как на Венере).</summary>
    SulfuricAcid = 2,

    /// <summary>Метановые облака (CH4, кремово-оранжевые, как на Титане).</summary>
    Methane = 3,

    /// <summary>Аммиачные облака (NH3, кремово-белые, как на газовых гигантах).</summary>
    Ammonia = 4,

    /// <summary>Пылевые облака/взвеси (охристо-коричневые).</summary>
    Dust = 5,

    /// <summary>Ледяные перистые облака (тонкие, бело-голубые).</summary>
    IceCirrus = 6,

    /// <summary>Вулканический пепел (тёмные серо-коричневые).</summary>
    VolcanicAsh = 7,

    /// <summary>Фотохимическая дымка (оранжевая метановая или жёлто-зелёная хлорная).</summary>
    PhotochemicalHaze = 8,

    /// <summary>Облака паров металлов и силикатов (тёмные, горячие миры).</summary>
    MetalSilicate = 9,
}

/// <summary>Один облачный слой, выведенный из состава и физических параметров колонки.</summary>
/// <param name="Kind">Тип (химия) слоя.</param>
/// <param name="Color">Цвет облаков (display-referred RGB).</param>
/// <param name="Density01">Плотность/непрозрачность слоя (0..1).</param>
/// <param name="Coverage01">Доля покрытия неба слоем (0..1).</param>
/// <param name="BaseAltitudeKm">Нижняя граница слоя, км (для газового гиганта может быть отрицательной).</param>
/// <param name="TopAltitudeKm">Верхняя граница слоя, км.</param>
/// <param name="OpticalDepth">Безразмерная оптическая толща слоя (учитывает плотность, покрытие и химию).</param>
public sealed record AtmosphereCloudLayer(
    AtmosphereCloudType Kind,
    AtmosphereColor Color,
    double Density01,
    double Coverage01,
    double BaseAltitudeKm,
    double TopAltitudeKm,
    double OpticalDepth)
{
    /// <summary>Толщина слоя, км.</summary>
    public double ThicknessKm => TopAltitudeKm - BaseAltitudeKm;

    /// <summary>Средняя высота слоя, км.</summary>
    public double MidAltitudeKm => (BaseAltitudeKm + TopAltitudeKm) * 0.5;

    /// <summary>Непрозрачность слоя (произведение плотности и покрытия, 0..1).</summary>
    public double Opacity01 => Density01 * Coverage01;

    /// <summary>Считается ли слой непрозрачным (непрозрачность не ниже <see cref="AtmosphereCloudProfile.OpaqueThreshold"/>).</summary>
    public bool IsOpaque => Opacity01 >= AtmosphereCloudProfile.OpaqueThreshold;
}

/// <summary>Сводный облачный профиль планеты (все слои + основной визуально доминирующий слой).</summary>
public sealed record AtmosphereCloudProfile
{
    /// <summary>Порог непрозрачности облачного слоя (плотность × покрытие).</summary>
    public const double OpaqueThreshold = 0.85;

    /// <summary>Пустой профиль (облаков нет).</summary>
    public static AtmosphereCloudProfile Empty { get; } = new();

    /// <summary>Слои в порядке возрастания нижней границы (снизу вверх).</summary>
    public IReadOnlyList<AtmosphereCloudLayer> Layers { get; init; } = Array.Empty<AtmosphereCloudLayer>();

    /// <summary>Основной (визуально доминирующий) слой или <see langword="null"/>, если облаков нет.</summary>
    public AtmosphereCloudLayer? Primary { get; init; }

    /// <summary>Есть ли облака.</summary>
    public bool HasClouds => Primary is not null;

    /// <summary>Тип основного слоя (None, если облаков нет).</summary>
    public AtmosphereCloudType PrimaryKind => Primary?.Kind ?? AtmosphereCloudType.None;

    /// <summary>Цвет основного слоя (чёрный, если облаков нет).</summary>
    public AtmosphereColor PrimaryColor => Primary?.Color ?? AtmosphereColor.Black;

    /// <summary>Плотность основного слоя (0, если облаков нет).</summary>
    public double PrimaryDensity01 => Primary?.Density01 ?? 0.0;

    /// <summary>Покрытие основного слоя (0, если облаков нет).</summary>
    public double PrimaryCoverage01 => Primary?.Coverage01 ?? 0.0;

    /// <summary>Нижняя граница основного слоя, км (0, если облаков нет).</summary>
    public double PrimaryBaseAltitudeKm => Primary?.BaseAltitudeKm ?? 0.0;

    /// <summary>Верхняя граница основного слоя, км (0, если облаков нет).</summary>
    public double PrimaryTopAltitudeKm => Primary?.TopAltitudeKm ?? 0.0;

    /// <summary>Суммарная оптическая толща всех слоёв.</summary>
    public double TotalOpticalDepth
    {
        get
        {
            double sum = 0.0;
            for (int i = 0; i < Layers.Count; i++)
            {
                sum += Layers[i].OpticalDepth;
            }

            return sum;
        }
    }

    /// <summary>Максимальное покрытие неба среди слоёв (0..1).</summary>
    public double TotalCoverage01
    {
        get
        {
            double max = 0.0;
            for (int i = 0; i < Layers.Count; i++)
            {
                if (Layers[i].Coverage01 > max)
                {
                    max = Layers[i].Coverage01;
                }
            }

            return max;
        }
    }

    /// <summary>Есть ли хотя бы один непрозрачный слой (плотность × покрытие ≥ 0.85).</summary>
    public bool IsOpaque
    {
        get
        {
            for (int i = 0; i < Layers.Count; i++)
            {
                if (Layers[i].IsOpaque)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Есть ли сернокислотные облака.</summary>
    public bool HasAcidClouds => ContainsKind(AtmosphereCloudType.SulfuricAcid);

    /// <summary>Есть ли облака/дымка, требующие фильтра частиц (пыль, пепел, фотохимическая дымка, пары металлов).</summary>
    public bool HasParticulateClouds
    {
        get
        {
            for (int i = 0; i < Layers.Count; i++)
            {
                if (AtmosphereCloudModel.IsParticulate(Layers[i].Kind))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Возвращает слой указанного типа или <see langword="null"/>, если такого слоя нет.</summary>
    /// <param name="kind">Тип облаков.</param>
    /// <returns>Первый (нижний) слой указанного типа.</returns>
    public AtmosphereCloudLayer? FindLayer(AtmosphereCloudType kind)
    {
        for (int i = 0; i < Layers.Count; i++)
        {
            if (Layers[i].Kind == kind)
            {
                return Layers[i];
            }
        }

        return null;
    }

    /// <summary>Есть ли слой указанного типа.</summary>
    /// <param name="kind">Тип облаков.</param>
    /// <returns><see langword="true"/>, если слой присутствует.</returns>
    public bool ContainsKind(AtmosphereCloudType kind) => FindLayer(kind) is not null;
}

/// <summary>
/// Детерминированный вывод облачного профиля (тип, цвет, плотность, покрытие, высота) из состава колонки.
/// </summary>
/// <remarks>
/// <para>Правила основаны на химии и температуре:</para>
/// <list type="bullet">
/// <item><description>сернокислотные облака: H2SO4 + SO2 + пары воды при давлении ≥ 20 кПа и температуре облачного слоя 260…450 К;</description></item>
/// <item><description>водные: H2O ≥ 0.2 % при 235…345 К и давлении ≥ 30 кПа (приоритетнее прочих, кроме кислотных);</description></item>
/// <item><description>метановые: CH4 ≥ 1 % при 70…120 К и давлении ≥ 20 кПа (Титан), плюс оранжевая фотохимическая дымка;</description></item>
/// <item><description>аммиачные: NH3 ≥ 0.05 % при 120…260 К и давлении ≥ 20 кПа (газовые гиганты), ниже — глубинный водный слой;</description></item>
/// <item><description>ледяные перистые: H2O ≥ 100 ppm при 140…250 К; пылевые: Dust ≥ 500 ppm; пепел: Ash ≥ 200 ppm;
/// хлорная и сернистая дымка; металлосиликатные облака при T ≥ 500 К.</description></item>
/// </list>
/// <para>Все вычисления детерминированы и не используют состояние и генераторы случайных чисел.</para>
/// </remarks>
public static class AtmosphereCloudModel
{
    private const double AcidBaseScaleHeight = 2.8;
    private const double AcidTopScaleHeight = 1.7;
    private const double WaterBaseScaleHeight = 0.15;
    private const double WaterTopScaleHeight = 0.95;
    private const double MethaneBaseScaleHeight = 0.35;
    private const double MethaneTopScaleHeight = 0.9;
    private const double AmmoniaBaseScaleHeight = 0.55;
    private const double AmmoniaTopScaleHeight = 1.1;
    private const double IceBaseScaleHeight = 0.55;
    private const double IceTopScaleHeight = 1.05;
    private const double DustBaseScaleHeight = 0.05;
    private const double DustTopScaleHeight = 0.7;
    private const double AshBaseScaleHeight = 0.08;
    private const double AshTopScaleHeight = 1.1;
    private const double MetalBaseScaleHeight = 0.8;
    private const double MetalTopScaleHeight = 2.2;

    private static readonly AtmosphereColor WaterColor = new(0.96, 0.98, 1.00);
    private static readonly AtmosphereColor AcidColor = new(0.99, 0.95, 0.76);
    private static readonly AtmosphereColor MethaneColor = new(0.92, 0.82, 0.62);
    private static readonly AtmosphereColor AmmoniaColor = new(0.95, 0.92, 0.82);
    private static readonly AtmosphereColor DustColor = new(0.80, 0.60, 0.38);
    private static readonly AtmosphereColor IceColor = new(0.90, 0.95, 1.00);
    private static readonly AtmosphereColor AshColor = new(0.36, 0.32, 0.29);
    private static readonly AtmosphereColor TitanHazeColor = new(0.88, 0.60, 0.28);
    private static readonly AtmosphereColor ChlorineHazeColor = new(0.70, 0.84, 0.32);
    private static readonly AtmosphereColor SulfurHazeColor = new(0.88, 0.74, 0.42);
    private static readonly AtmosphereColor MetalColor = new(0.56, 0.48, 0.44);

    /// <summary>Базовый цвет облаков данного типа (для None — чёрный).</summary>
    /// <param name="kind">Тип облаков.</param>
    /// <returns>Цвет облаков.</returns>
    public static AtmosphereColor BaseColor(AtmosphereCloudType kind) => kind switch
    {
        AtmosphereCloudType.Water => WaterColor,
        AtmosphereCloudType.SulfuricAcid => AcidColor,
        AtmosphereCloudType.Methane => MethaneColor,
        AtmosphereCloudType.Ammonia => AmmoniaColor,
        AtmosphereCloudType.Dust => DustColor,
        AtmosphereCloudType.IceCirrus => IceColor,
        AtmosphereCloudType.VolcanicAsh => AshColor,
        AtmosphereCloudType.PhotochemicalHaze => TitanHazeColor,
        AtmosphereCloudType.MetalSilicate => MetalColor,
        _ => AtmosphereColor.Black,
    };

    /// <summary>Масштаб оптической толщи для типа облаков (безразмерный коэффициент к плотности × покрытию).</summary>
    /// <param name="kind">Тип облаков.</param>
    /// <returns>Оптический масштаб (0 для None).</returns>
    public static double OpticalScale(AtmosphereCloudType kind) => kind switch
    {
        AtmosphereCloudType.Water => 12.0,
        AtmosphereCloudType.SulfuricAcid => 60.0,
        AtmosphereCloudType.Methane => 10.0,
        AtmosphereCloudType.Ammonia => 20.0,
        AtmosphereCloudType.Dust => 3.0,
        AtmosphereCloudType.IceCirrus => 0.8,
        AtmosphereCloudType.VolcanicAsh => 10.0,
        AtmosphereCloudType.PhotochemicalHaze => 4.0,
        AtmosphereCloudType.MetalSilicate => 15.0,
        _ => 0.0,
    };

    /// <summary>Требует ли тип облаков фильтра частиц (пыль, пепел, дымка, металлы).</summary>
    /// <param name="kind">Тип облаков.</param>
    /// <returns><see langword="true"/>, если аэрозоль раздражает дыхательные пути.</returns>
    public static bool IsParticulate(AtmosphereCloudType kind)
        => kind is AtmosphereCloudType.Dust
            or AtmosphereCloudType.VolcanicAsh
            or AtmosphereCloudType.PhotochemicalHaze
            or AtmosphereCloudType.MetalSilicate;

    /// <summary>
    /// Выводит облачный профиль из колонки атмосферы.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <returns>Детерминированный облачный профиль.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    public static AtmosphereCloudProfile Derive(AtmosphereColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        AtmosphereColumn c = column.Clamped();
        if (c.IsAirless || c.ScaleHeightKm <= 0.0)
        {
            return AtmosphereCloudProfile.Empty;
        }

        AtmosphereComposition comp = c.Composition;
        double pressure = c.SurfacePressureKPa;
        double temperature = c.SurfaceTemperatureK;
        double h = c.ScaleHeightKm;
        double fSO2 = comp.GetFraction(AtmosphereSpecies.SO2);
        double fH2O = comp.GetFraction(AtmosphereSpecies.H2O);
        double fH2SO4 = comp.GetFraction(AtmosphereSpecies.H2SO4);
        double fCH4 = comp.GetFraction(AtmosphereSpecies.CH4);
        double fNH3 = comp.GetFraction(AtmosphereSpecies.NH3);
        double fCl2 = comp.GetFraction(AtmosphereSpecies.Cl2);
        double fDust = comp.GetFraction(AtmosphereSpecies.Dust);
        double fAsh = comp.GetFraction(AtmosphereSpecies.Ash);
        double fMetal = comp.GetFraction(AtmosphereSpecies.MetalVapor);
        double fSilicate = comp.GetFraction(AtmosphereSpecies.SilicateVapor);

        var layers = new List<AtmosphereCloudLayer>(4);
        bool hasAcid = false;
        bool hasWater = false;
        bool hasMethane = false;

        // Сернокислотные облака: H2SO4 + SO2 + пары воды в холодном облачном слое (Венера).
        if (fH2SO4 >= 1.0e-6 && fSO2 >= 3.0e-5 && fH2O >= 5.0e-6 && pressure >= 20.0)
        {
            double baseKm = Math.Clamp(AcidBaseScaleHeight * h, 8.0, 60.0);
            // Если у поверхности слишком жарко, кислотный слой конденсируется выше — там, где T ≈ 430 К.
            if (c.LapseRateKPerKm > 0.0 && c.TemperatureAt(baseKm) > 450.0)
            {
                double requiredBase = (temperature - 430.0) / c.LapseRateKPerKm;
                if (requiredBase > baseKm)
                {
                    baseKm = Math.Clamp(requiredBase, baseKm, 120.0);
                }
            }

            double topKm = Math.Clamp(baseKm + (AcidTopScaleHeight * h), baseKm + 4.0, 150.0);
            double cloudTemperature = c.TemperatureAt(baseKm);
            if (cloudTemperature >= 260.0 && cloudTemperature <= 450.0)
            {
                double strength = Clamp01((fSO2 / 3.0e-4) + (fH2SO4 / 2.0e-5));
                double density = Math.Clamp(0.35 + (0.6 * strength), 0.05, 0.98);
                double coverage = Math.Clamp(0.55 + (0.43 * strength), 0.05, 0.99);
                layers.Add(MakeLayer(AtmosphereCloudType.SulfuricAcid, AcidColor, density, coverage, baseKm, topKm));
                hasAcid = true;
            }
        }

        // Водные облака: тёплый влажный тропосферный слой.
        if (!hasAcid && fH2O >= 0.002 && temperature >= 235.0 && temperature <= 345.0 && pressure >= 30.0)
        {
            double baseKm = Math.Clamp(WaterBaseScaleHeight * h, 0.6, 4.0);
            double topKm = Math.Max(baseKm + 1.5, WaterTopScaleHeight * h);
            double wet = Clamp01(fH2O / 0.015);
            double density = Math.Clamp(0.35 + (0.6 * wet), 0.05, 0.95);
            double coverage = Math.Clamp(0.25 + (0.65 * wet), 0.05, 0.95);
            layers.Add(MakeLayer(AtmosphereCloudType.Water, WaterColor, density, coverage, baseKm, topKm));
            hasWater = true;
        }

        // Метановые облака: холодная азотно-метановая атмосфера (Титан).
        if (!hasAcid && !hasWater && fCH4 >= 0.01 && temperature >= 70.0 && temperature <= 120.0 && pressure >= 20.0)
        {
            double baseKm = Math.Clamp(MethaneBaseScaleHeight * h, 3.0, 15.0);
            double topKm = Math.Clamp(MethaneTopScaleHeight * h, baseKm + 3.0, 30.0);
            double strength = Clamp01((fCH4 - 0.01) / 0.08);
            double density = Math.Clamp(0.35 + (0.6 * strength), 0.05, 0.95);
            double coverage = Math.Clamp(0.3 + (0.6 * strength), 0.05, 0.95);
            layers.Add(MakeLayer(AtmosphereCloudType.Methane, MethaneColor, density, coverage, baseKm, topKm));
            hasMethane = true;
        }

        // Аммиачные облака: холодные газовые гиганты.
        if (!hasAcid && !hasWater && !hasMethane && fNH3 >= 5.0e-4 && temperature >= 120.0 && temperature <= 260.0 && pressure >= 20.0)
        {
            double baseKm = Math.Clamp(AmmoniaBaseScaleHeight * h, 8.0, 60.0);
            double topKm = Math.Clamp(AmmoniaTopScaleHeight * h, baseKm + 5.0, 80.0);
            double strength = Clamp01(fNH3 / 0.003);
            double density = Math.Clamp(0.55 + (0.4 * strength), 0.05, 0.95);
            double coverage = Math.Clamp(0.55 + (0.4 * strength), 0.05, 0.95);
            layers.Add(MakeLayer(AtmosphereCloudType.Ammonia, AmmoniaColor, density, coverage, baseKm, topKm));
        }

        // Глубинный водный слой газового гиганта (ниже опорного уровня 1 бар).
        if (!c.HasSolidSurface && !hasAcid && !hasWater && !hasMethane && fH2O >= 3.0e-4 && temperature >= 120.0 && temperature <= 320.0 && pressure >= 50.0)
        {
            double baseKm = -0.8 * h;
            double topKm = -0.3 * h;
            layers.Add(MakeLayer(AtmosphereCloudType.Water, WaterColor, 0.5, 0.5, baseKm, topKm));
        }

        // Ледяные перистые облака: тонкие высокие слои в холодной тропосфере (Марс, ледяные миры, только у миров с поверхностью).
        if (c.HasSolidSurface && !hasAcid && !hasWater && !hasMethane && fH2O >= 1.0e-4 && temperature >= 140.0 && temperature <= 250.0 && pressure >= 0.05)
        {
            double baseKm = Math.Clamp(IceBaseScaleHeight * h, 3.0, 20.0);
            double topKm = Math.Clamp(IceTopScaleHeight * h, baseKm + 2.0, 40.0);
            double strength = Clamp01(fH2O / 0.002);
            double density = Math.Clamp(0.25 + (0.35 * strength), 0.05, 0.6);
            double coverage = Math.Clamp(0.2 + (0.35 * strength), 0.05, 0.55);
            layers.Add(MakeLayer(AtmosphereCloudType.IceCirrus, IceColor, density, coverage, baseKm, topKm));
        }

        // Пылевые облака/взвеси на мирах с твёрдой поверхностью.
        if (c.HasSolidSurface && fDust >= 5.0e-4)
        {
            double baseKm = Math.Clamp(DustBaseScaleHeight * h, 0.3, 6.0);
            double topKm = Math.Clamp(DustTopScaleHeight * h, baseKm + 1.0, 30.0);
            double strength = Clamp01(fDust / 0.006);
            double density = Math.Clamp(0.4 + (0.45 * strength), 0.05, 0.95);
            double coverage = Math.Clamp(0.35 + (0.55 * strength), 0.05, 0.95);
            layers.Add(MakeLayer(AtmosphereCloudType.Dust, DustColor, density, coverage, baseKm, topKm));
        }

        // Вулканический пепел.
        if (fAsh >= 2.0e-4)
        {
            double baseKm = Math.Clamp(AshBaseScaleHeight * h, 0.5, 8.0);
            double topKm = Math.Clamp(AshTopScaleHeight * h, baseKm + 1.0, 60.0);
            double strength = Clamp01(fAsh / 0.002);
            double density = Math.Clamp(0.5 + (0.45 * strength), 0.05, 0.98);
            double coverage = Math.Clamp(0.55 + (0.4 * strength), 0.05, 0.98);
            layers.Add(MakeLayer(AtmosphereCloudType.VolcanicAsh, AshColor, density, coverage, baseKm, topKm));
        }

        // Сернистая фотохимическая дымка горячих SO2-миров (вулканические миры).
        if (fSO2 >= 0.03 && temperature >= 400.0 && !hasAcid)
        {
            double baseKm = Math.Clamp(0.4 * h, 2.0, 30.0);
            double topKm = Math.Clamp(2.2 * h, baseKm + 3.0, 80.0);
            double strength = Clamp01((fSO2 - 0.03) / 0.12);
            double density = Math.Clamp(0.45 + (0.35 * strength), 0.05, 0.9);
            double coverage = Math.Clamp(0.6 + (0.3 * strength), 0.05, 0.95);
            layers.Add(MakeLayer(AtmosphereCloudType.PhotochemicalHaze, SulfurHazeColor, density, coverage, baseKm, topKm));
        }

        // Хлорная фотохимическая дымка (жёлто-зелёная).
        if (fCl2 >= 0.02 && !hasAcid)
        {
            double baseKm = Math.Clamp(0.25 * h, 1.0, 15.0);
            double topKm = Math.Clamp(1.4 * h, baseKm + 2.0, 60.0);
            double strength = Clamp01(fCl2 / 0.2);
            double density = Math.Clamp(0.5 + (0.35 * strength), 0.05, 0.9);
            layers.Add(MakeLayer(AtmosphereCloudType.PhotochemicalHaze, ChlorineHazeColor, density, 0.75, baseKm, topKm));
        }

        // Оранжевая фотохимическая дымка Титана (продукты фотолиза метана).
        if (hasMethane && fCH4 >= 0.01 && temperature <= 150.0)
        {
            double baseKm = Math.Clamp(1.2 * h, 15.0, 80.0);
            double topKm = Math.Clamp(7.0 * h, baseKm + 10.0, 400.0);
            layers.Add(MakeLayer(AtmosphereCloudType.PhotochemicalHaze, TitanHazeColor, 0.7, 0.95, baseKm, topKm));
        }

        // Облака паров металлов и силикатов на горячих экзотических мирах.
        double vaporFraction = fMetal + fSilicate;
        if (vaporFraction >= 0.01 && temperature >= 500.0)
        {
            double baseKm = Math.Clamp(MetalBaseScaleHeight * h, 5.0, 40.0);
            double topKm = Math.Clamp(MetalTopScaleHeight * h, baseKm + 5.0, 120.0);
            double strength = Clamp01(vaporFraction / 0.2);
            double density = Math.Clamp(0.45 + (0.4 * strength), 0.05, 0.95);
            double coverage = Math.Clamp(0.5 + (0.4 * strength), 0.05, 0.95);
            layers.Add(MakeLayer(AtmosphereCloudType.MetalSilicate, MetalColor, density, coverage, baseKm, topKm));
        }

        if (layers.Count == 0)
        {
            return AtmosphereCloudProfile.Empty;
        }

        layers.Sort(CompareLayers);
        AtmosphereCloudLayer primary = SelectPrimary(layers);
        return new AtmosphereCloudProfile
        {
            Layers = layers.ToArray(),
            Primary = primary,
        };
    }

    private static AtmosphereCloudLayer MakeLayer(
        AtmosphereCloudType kind,
        AtmosphereColor color,
        double density01,
        double coverage01,
        double baseKm,
        double topKm)
    {
        double density = Clamp01(density01);
        double coverage = Clamp01(coverage01);
        double opticalDepth = OpticalScale(kind) * density * coverage;
        return new AtmosphereCloudLayer(kind, color, density, coverage, baseKm, topKm, opticalDepth);
    }

    private static int CompareLayers(AtmosphereCloudLayer a, AtmosphereCloudLayer b)
    {
        int byBase = a.BaseAltitudeKm.CompareTo(b.BaseAltitudeKm);
        if (byBase != 0)
        {
            return byBase;
        }

        int byTop = a.TopAltitudeKm.CompareTo(b.TopAltitudeKm);
        if (byTop != 0)
        {
            return byTop;
        }

        return ((int)a.Kind).CompareTo((int)b.Kind);
    }

    private static AtmosphereCloudLayer SelectPrimary(List<AtmosphereCloudLayer> layers)
    {
        AtmosphereCloudLayer best = layers[0];
        for (int i = 1; i < layers.Count; i++)
        {
            AtmosphereCloudLayer candidate = layers[i];
            if (IsBetterPrimary(candidate, best))
            {
                best = candidate;
            }
        }

        return best;
    }

    private static bool IsBetterPrimary(AtmosphereCloudLayer candidate, AtmosphereCloudLayer current)
    {
        if (candidate.OpticalDepth != current.OpticalDepth)
        {
            return candidate.OpticalDepth > current.OpticalDepth;
        }

        if (candidate.Coverage01 != current.Coverage01)
        {
            return candidate.Coverage01 > current.Coverage01;
        }

        if (candidate.Density01 != current.Density01)
        {
            return candidate.Density01 > current.Density01;
        }

        if (candidate.BaseAltitudeKm != current.BaseAltitudeKm)
        {
            return candidate.BaseAltitudeKm < current.BaseAltitudeKm;
        }

        return (int)candidate.Kind < (int)current.Kind;
    }

    private static double Clamp01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }
}
