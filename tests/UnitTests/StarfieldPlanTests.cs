using System;
using System.Collections.Generic;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.Visuals;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Детерминизм и бюджет звёздного неба полёта: оболочки глубины, число звёзд, размеры, температуры
/// и цвета. Тесты не запускают движок — план неба обязан быть проверяемым без рендера (AGENT.md §6).
/// </summary>
public sealed class StarfieldPlanTests
{
    [Fact]
    public void Create_IsDeterministicForSameSeedAndDevice()
    {
        StarfieldPlan first = StarfieldPlan.Create(4242UL, lowSpec: false);
        StarfieldPlan second = StarfieldPlan.Create(4242UL, lowSpec: false);

        Assert.Equal(first.Signature, second.Signature);
        Assert.Equal(first.StarCount, second.StarCount);
        Assert.Equal(first.LayerCount, second.LayerCount);
        for (int index = 0; index < first.LayerCount; index++)
        {
            Assert.Equal(first.Layers[index], second.Layers[index]);
        }
    }

    [Fact]
    public void Create_DifferentSeedsGiveDifferentSky()
    {
        // Позиции звёзд считает шейдер из seed, а население оболочек разводит план: у разных миров
        // должна отличаться и подпись плана, иначе «детерминизм» вырождается в один и тот же небосвод.
        Assert.NotEqual(StarfieldPlan.Create(4242UL, false).Signature, StarfieldPlan.Create(777UL, false).Signature);
        Assert.NotEqual(StarfieldPlan.Create(1UL, false).Signature, StarfieldPlan.Create(2UL, false).Signature);
    }

    [Fact]
    public void LowSpec_UsesTwoShelsAndSmallerBudget()
    {
        StarfieldPlan normal = StarfieldPlan.Create(4242UL, lowSpec: false);
        StarfieldPlan low = StarfieldPlan.Create(4242UL, lowSpec: true);

        Assert.Equal(StarfieldPlan.MaxLayers, normal.LayerCount);
        Assert.Equal(2, low.LayerCount);
        Assert.True(low.LowSpec);
        Assert.True(low.StarCount < normal.StarCount, $"{low.StarCount} < {normal.StarCount}");
        (int normalMin, int normalMax) = StarCountRange(StarfieldPlan.NormalStarCount);
        (int lowMin, int lowMax) = StarCountRange(StarfieldPlan.LowSpecStarCount);
        Assert.InRange(normal.StarCount, normalMin, normalMax);
        Assert.InRange(low.StarCount, lowMin, lowMax);
        foreach (StarfieldLayer layer in low.Layers)
        {
            Assert.True(layer.HasStars, "У оболочки LowSpec должны быть звёзды");
        }
    }

    [Fact]
    public void Layers_AreOrderedFromNearBrightToFarFaint()
    {
        StarfieldPlan plan = StarfieldPlan.Create(2026UL, lowSpec: false);

        for (int index = 1; index < plan.LayerCount; index++)
        {
            StarfieldLayer near = plan.Layers[index - 1];
            StarfieldLayer far = plan.Layers[index];
            // Дальняя оболочка мельче: решётка чаще, точки меньше и тусклее, параллакс слабее.
            Assert.True(far.CellCount > near.CellCount, "Частота решётки должна расти с глубиной");
            Assert.True(far.SizeScale < near.SizeScale, "Дальние звёзды меньше ближних");
            Assert.True(far.Brightness < near.Brightness, "Дальние звёзды тусклее ближних");
            Assert.True(far.ParallaxWeight < near.ParallaxWeight, "Дальняя оболочка смещается слабее");
            Assert.True(far.Density < near.Density, "В дальней оболочке реже встречаются звёзды");
        }
    }

    [Fact]
    public void LayerDensity_TranslatesBackToTheStarBudget()
    {
        StarfieldPlan plan = StarfieldPlan.Create(4242UL, lowSpec: false);

        // Плотность слоя выведена из цели и частоты решётки, поэтому обратный пересчёт обязан
        // попасть в бюджет: иначе «сколько звёзд» перестаёт быть проверяемым числом.
        double estimated = plan.EstimateStarCount(StarfieldPlan.ReferenceDensity);
        Assert.InRange(estimated, plan.StarCount * 0.98, plan.StarCount * 1.02);

        foreach (StarfieldLayer layer in plan.Layers)
        {
            double stars = StarfieldPlan.EstimateLayerStars(layer);
            Assert.InRange(stars, 100.0, plan.StarCount * 0.75);
            Assert.InRange(layer.Density, 0.0002f, 0.12f);
        }
    }

    [Fact]
    public void StarDensityScalesTheWholeSky()
    {
        StarfieldPlan plan = StarfieldPlan.Create(4242UL, lowSpec: false);
        double baseCount = plan.EstimateStarCount(StarfieldPlan.ReferenceDensity);

        Assert.Equal(0.0, plan.EstimateStarCount(0.0), 6);
        Assert.InRange(plan.EstimateStarCount(StarfieldPlan.ReferenceDensity * 2.0), baseCount * 1.999, baseCount * 2.001);
        Assert.InRange(plan.EstimateStarCount(StarfieldPlan.ReferenceDensity * 0.25), baseCount * 0.249, baseCount * 0.251);
    }

    [Fact]
    public void LayerColors_AreBlackbodyWithColdAndHotEnds()
    {
        StarfieldPlan plan = StarfieldPlan.Create(101UL, lowSpec: false);

        foreach (StarfieldLayer layer in plan.Layers)
        {
            (double minK, double maxK) = layer.TemperatureRange;
            // Диапазон слоя обязан оставаться внутри диапазона шейдера (1800…40000 К).
            Assert.InRange(minK, 1800.0, 40000.0);
            Assert.InRange(maxK, 1800.0, 40000.0);
            Assert.True(maxK > minK);

            // Холодный конец — краснее, горячий — голубее: цвет из температуры, а не из палитры.
            LightingRgb cold = LightingRgb.FromBlackbodyKelvin(minK);
            LightingRgb hot = LightingRgb.FromBlackbodyKelvin(maxK);
            Assert.True(cold.R > cold.B, $"Холодная звезда должна быть красной ({minK:0} K)");
            Assert.True(hot.B > hot.R, $"Горячая звезда должна быть голубой ({maxK:0} K)");

            LightingRgb color = layer.Color;
            Assert.InRange(color.R, 0.0, 1.0);
            Assert.InRange(color.G, 0.0, 1.0);
            Assert.InRange(color.B, 0.0, 1.0);
            Assert.True(color.MaxChannel > 0.5, "Средний цвет оболочки не должен быть чёрным");
        }
    }

    [Fact]
    public void LayerSizes_StayInsideShaderRange()
    {
        StarfieldPlan plan = StarfieldPlan.Create(9UL, lowSpec: false);
        foreach (StarfieldLayer layer in plan.Layers)
        {
            // Шейдер рисует точку радиусом (0.05 + 0.24·magnitude)·size_scale ячейки;
            // множитель обязан оставаться положительным и небольшим, иначе звёзды станут кляксами.
            Assert.InRange(layer.SizeScale, 0.5f, 2.6f);
            Assert.InRange(layer.Brightness, 0.4f, 1.6f);
            Assert.InRange(layer.ParallaxWeight, 0.0f, 1.0f);
        }
    }

    [Fact]
    public void Describe_MentionsBudgetAndLayers()
    {
        StarfieldPlan plan = StarfieldPlan.Create(4242UL, lowSpec: true);
        string text = plan.Describe();

        Assert.Contains(plan.StarCount.ToString(System.Globalization.CultureInfo.InvariantCulture), text, StringComparison.Ordinal);
        Assert.Contains("2 оболочки", text, StringComparison.Ordinal);
        Assert.Contains(" K", text, StringComparison.Ordinal);
    }

    private static (int Min, int Max) StarCountRange(int target)
    {
        // Юстировка ±8% на оболочку: суммарный бюджет может уехать, но не произвольно.
        return ((int)(target * 0.85), (int)(target * 1.15));
    }

    [Fact]
    public void CoreStarfieldSources_UseOnlyDeterministicAllowedApis()
    {
        string directory = System.IO.Path.Combine(RequireRepoRoot(), "src", "Core", "Visuals");
        string[] files = System.IO.Directory.GetFiles(directory, "*.cs");
        Assert.True(files.Length >= 3, $"Файлов модуля звёздного неба: {files.Length}");
        string[] forbidden =
        {
            "Godot",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "DateTime",
            "Stopwatch",
            "Environment.TickCount",
            "Console.WriteLine",
            "Thread.Sleep",
            "res://",
        };
        foreach (string file in files)
        {
            string code = System.IO.File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }
    }

    private static string RequireRepoRoot()
    {
        System.IO.DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}
