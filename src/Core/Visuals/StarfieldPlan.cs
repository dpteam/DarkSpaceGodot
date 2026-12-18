using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Visuals;

/// <summary>
/// Детерминированный план звёздного неба полёта: 2–3 оболочки глубины, из которых
/// <c>SystemFlightView</c> выставляет юниформы <c>space_sky.gdshader</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Зачем.</b> Прежнее небо рисовало звёзды одной решёткой постоянного размера: получалось
/// плоское «поле точек», а субпиксельные точки при повороте корабля превращались в мигающие
/// белые штрихи. План задаёт не позиции (их считает шейдер из <c>seed</c>), а <b>население</b>
/// звёзд: сколько их, насколько глубоко они разделены по слоям, какого размера, яркости и цвета.
/// </para>
/// <para>
/// <b>Детерминизм.</b> Единственный вход — мировой сид и флаг LowSpec; внутри
/// <see cref="DeterministicRandom"/> (SplitMix64) с тегом <see cref="SystemTag"/>. Одинаковый
/// сид всегда даёт одинаковый план (проверяется тестом); <see cref="Signature"/> —
/// стабильный отпечаток плана для журнала и регрессий.
/// </para>
/// <para>
/// <b>Бюджет.</b> <see cref="StarCount"/> — целевое число звёзд на всей небесной сфере
/// (≈7400 на обычных устройствах, как видимый глазом небосвод, и ≈3900 на LowSpec: две оболочки
/// без дальней «дымки»). Плотность слоя выводится из цели и частоты решётки, поэтому число
/// звёзд не зависит от того, во сколько раз слой мельче.
/// </para>
/// <para>
/// <b>Почему ядро.</b> Числа плана обязаны быть проверяемыми без запуска движка (AGENT.md §3):
/// тесты считают звёзды, размеры, температуры и цвета; шейдер только исполняет.
/// </para>
/// </remarks>
public sealed class StarfieldPlan
{
    /// <summary>Максимальное число оболочек (ближняя, средняя, дальняя).</summary>
    public const int MaxLayers = 3;

    /// <summary>Опорная плотность звёзд неба (совпадает с дефолтом <c>star_density</c> шейдера).</summary>
    public const float ReferenceDensity = SeamlessQualityBinding.BaseStarDensity;

    /// <summary>Опорная частота решётки направлений (прежняя сетка 260 — для расчёта бюджета).</summary>
    public const float ReferenceCellCount = 260.0f;

    /// <summary>Радиус точки звезды в единицах ячейки (как в шейдере): задаёт толщину оболочки.</summary>
    public const float DotRadiusCells = 0.16f;

    /// <summary>Нижний множитель температуры слоя: 0.55·T — красные M-карлики.</summary>
    public const float TemperatureLowFactor = 0.55f;

    /// <summary>Верхний множитель температуры слоя: 2.20·T — голубые B-звёзды.</summary>
    public const float TemperatureHighFactor = 2.20f;

    /// <summary>Тег подсистемы для детерминированной соли сида.</summary>
    public const string SystemTag = "starfield";

    /// <summary>Целевое число звёзд на обычных устройствах (≈ видимый глазом небосвод).</summary>
    public const int NormalStarCount = 7400;

    /// <summary>Целевое число звёзд на LowSpec (две оболочки, без дальней «дымки»).</summary>
    public const int LowSpecStarCount = 3900;

    private const int MinStarCount = 200;
    private const double CountJitter = 0.08;
    private const double CellJitter = 0.04;
    private const double SizeJitter = 0.05;
    private const double BrightnessJitter = 0.06;
    private const double TemperatureJitterK = 600.0;
    private const float MinLayerDensity = 0.0002f;
    private const float MaxLayerDensity = 0.12f;
    // Средняя температура оболочки зажата так, чтобы её диапазон (0.55·T…2.20·T) оставался
    // внутри диапазона шейдера (1800…40000 К): иначе самые холодные звёзды упёрлись бы в clamp.
    private const float MinTemperatureK = 3300.0f;
    private const float MaxTemperatureK = 18000.0f;

    // Цели по оболочкам: ближняя яркая, средняя, дальняя «дымка». Сумма = бютжет класса устройства.
    private static readonly int[] NormalStarTargets = { 3200, 2800, 1400 };
    private static readonly int[] LowSpecStarTargets = { 2300, 1600 };
    private static readonly float[] LayerCellCounts = { 130.0f, 260.0f, 520.0f };
    private static readonly float[] LayerSizeScales = { 2.20f, 1.40f, 0.90f };
    private static readonly float[] LayerBrightness = { 1.25f, 0.95f, 0.62f };
    private static readonly double[] LayerTemperaturesK = { 7200.0, 6800.0, 7600.0 };
    private static readonly float[] LayerParallaxWeights = { 0.75f, 0.45f, 0.20f };

    private StarfieldPlan(ulong worldSeed, bool lowSpec, List<StarfieldLayer> layers, int starCount, ulong signature)
    {
        WorldSeed = worldSeed;
        LowSpec = lowSpec;
        Layers = layers;
        StarCount = starCount;
        Signature = signature;
    }

    /// <summary>Мировой сид, из которого построен план.</summary>
    public ulong WorldSeed { get; }

    /// <summary>true — план построен для слабого устройства (две оболочки, меньше звёзд).</summary>
    public bool LowSpec { get; }

    /// <summary>Оболочки от ближней к дальней; непустых всегда не меньше двух.</summary>
    public IReadOnlyList<StarfieldLayer> Layers { get; }

    /// <summary>Число оболочек в плане (2 для LowSpec, 3 на обычных устройствах).</summary>
    public int LayerCount => Layers.Count;

    /// <summary>Целевое число звёзд на всей небесной сфере (сумма целей оболочек).</summary>
    public int StarCount { get; }

    /// <summary>Стабильный 64-битный отпечаток плана (сид + все параметры оболочек).</summary>
    public ulong Signature { get; }

    /// <summary>
    /// Строит план звёздного неба из мирового сида.
    /// </summary>
    /// <param name="worldSeed">Мировой сид (тот же, что у остальной процедурной генерации).</param>
    /// <param name="lowSpec">true — щадящий бюджет (две оболочки, меньше звёзд).</param>
    /// <returns>Неизменяемый план; одинаковый сид и флаг дают одинаковый результат.</returns>
    public static StarfieldPlan Create(ulong worldSeed, bool lowSpec)
    {
        int[] targets = lowSpec ? LowSpecStarTargets : NormalStarTargets;
        var rng = new DeterministicRandom(worldSeed, SeedHelper.FromString(SystemTag));
        var layers = new List<StarfieldLayer>(targets.Length);
        int starCount = 0;
        for (int index = 0; index < targets.Length && index < MaxLayers; index++)
        {
            // Порядок вызовов PRNG фиксирован: иначе одинаковый сид дал бы разный план.
            double countFactor = 1.0 + rng.NextDouble(-CountJitter, CountJitter);
            double cellFactor = 1.0 + rng.NextDouble(-CellJitter, CellJitter);
            double sizeFactor = 1.0 + rng.NextDouble(-SizeJitter, SizeJitter);
            double brightnessFactor = 1.0 + rng.NextDouble(-BrightnessJitter, BrightnessJitter);
            double temperature = LayerTemperaturesK[index] + rng.NextDouble(-TemperatureJitterK, TemperatureJitterK);

            float cells = (float)(LayerCellCounts[index] * cellFactor);
            int target = Math.Max(1, (int)Math.Round(targets[index] * countFactor, MidpointRounding.AwayFromZero));
            float density = (float)Math.Clamp(target / ShellCellCount(cells), MinLayerDensity, MaxLayerDensity);
            layers.Add(new StarfieldLayer(
                Density: density,
                CellCount: cells,
                SizeScale: (float)(LayerSizeScales[index] * sizeFactor),
                Brightness: (float)(LayerBrightness[index] * brightnessFactor),
                TemperatureK: Math.Clamp(temperature, MinTemperatureK, MaxTemperatureK),
                ParallaxWeight: LayerParallaxWeights[index]));
            starCount += target;
        }

        starCount = Math.Max(MinStarCount, starCount);
        ulong signature = BuildSignature(worldSeed, layers);
        return new StarfieldPlan(worldSeed, lowSpec, layers, starCount, signature);
    }

    /// <summary>
    /// Число ячеек решётки, которые пересекает единичная сфера направлений при частоте
    /// <paramref name="cellCount"/>: <c>4π·c²·(2·DotRadiusCells)</c>. Через него плотность слоя
    /// переводится в число звёзд, поэтому оно не зависит от частоты решётки.
    /// </summary>
    /// <param name="cellCount">Частота решётки направлений.</param>
    public static double ShellCellCount(double cellCount)
    {
        if (!double.IsFinite(cellCount) || cellCount <= 0.0)
        {
            return 1.0;
        }

        double shellThicknessCells = 2.0 * DotRadiusCells;
        return Math.Max(1.0, 4.0 * Math.PI * cellCount * cellCount * shellThicknessCells);
    }

    /// <summary>Ожидаемое число звёзд слоя при заданной плотности неба (для тестов и журнала).</summary>
    /// <param name="layer">Оболочка плана.</param>
    /// <param name="starDensity">Плотность неба (<c>star_density</c>), опорная — <see cref="ReferenceDensity"/>.</param>
    public static double EstimateLayerStars(StarfieldLayer layer, double starDensity = ReferenceDensity)
    {
        if (!layer.HasStars || !(starDensity > 0.0))
        {
            return 0.0;
        }

        double densityScale = starDensity / ReferenceDensity;
        return ShellCellCount(layer.CellCount) * layer.Density * densityScale;
    }

    /// <summary>Ожидаемое число звёзд всего плана при заданной плотности неба.</summary>
    /// <param name="starDensity">Плотность неба (<c>star_density</c>).</param>
    public double EstimateStarCount(double starDensity = ReferenceDensity)
    {
        double total = 0.0;
        for (int index = 0; index < Layers.Count; index++)
        {
            total += EstimateLayerStars(Layers[index], starDensity);
        }

        return total;
    }

    /// <summary>Компактное описание плана для журнала (без культуры, стабильный порядок).</summary>
    /// <returns>Строка вида «звёзды 7421 (3 оболочки): 3200/2800/1421, T 7100/6900/7600 K».</returns>
    public string Describe()
    {
        var text = new StringBuilder(128);
        text.Append(CultureInfo.InvariantCulture, $"звёзды {StarCount} ({LayerCount} оболочки)");
        text.Append(": ");
        for (int index = 0; index < Layers.Count; index++)
        {
            if (index > 0)
            {
                text.Append('/');
            }

            text.Append(CultureInfo.InvariantCulture, $"{Layers[index].CellCount:0} яч.");
        }

        text.Append(", T ");
        for (int index = 0; index < Layers.Count; index++)
        {
            if (index > 0)
            {
                text.Append('/');
            }

            text.Append(CultureInfo.InvariantCulture, $"{Layers[index].TemperatureK:0}");
        }

        text.Append(" K");
        return text.ToString();
    }

    private static ulong BuildSignature(ulong worldSeed, List<StarfieldLayer> layers)
    {
        ulong signature = SeedHelper.Combine(worldSeed, SystemTag);
        for (int index = 0; index < layers.Count; index++)
        {
            StarfieldLayer layer = layers[index];
            signature = SeedHelper.Combine(
                signature,
                (ulong)BitConverter.SingleToUInt32Bits(layer.Density),
                (ulong)BitConverter.SingleToUInt32Bits(layer.CellCount),
                (ulong)BitConverter.SingleToUInt32Bits(layer.SizeScale),
                (ulong)BitConverter.SingleToUInt32Bits(layer.Brightness),
                (ulong)BitConverter.DoubleToInt64Bits(layer.TemperatureK),
                (ulong)BitConverter.SingleToUInt32Bits(layer.ParallaxWeight));
        }

        return signature;
    }
}
