using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.MultiStar;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>
/// Интеграция кратных систем в генерацию вселенной: производный слой детерминирован, не меняет
/// golden-системы, а свет/небо укладываются в бюджет LowSpec.
/// </summary>
public sealed class MultiStarUniverseIntegrationTests
{
    private const ulong WorldSeed = 0x0D41524B53504143UL; // "DARKSPAC"

    [Fact]
    public void DerivedMultiStarLayer_IsDeterministicAndDoesNotTouchGoldenSystems()
    {
        GalaxyData[] universe = GalaxyGenerator.GenerateUniverse(WorldSeed);
        int examined = 0;
        int multiCount = 0;

        foreach (GalaxyData galaxy in universe)
        {
            // Сэмпл как в прочих интеграционных тестах: генерация всей вселенной слишком велика.
            int sample = Math.Min(galaxy.StarCount, 3);
            for (int index = 0; index < sample; index++)
            {
                StarSystemData before = StarSystemGenerator.GenerateSystem(galaxy, index);
                MultiStarSystem? first = MultiStarComposition.TryCreate(before);
                MultiStarSystem? second = MultiStarComposition.TryCreate(before);
                StarSystemData after = StarSystemGenerator.GenerateSystem(galaxy, index);

                Assert.Equal(before, after);
                Assert.Equal(
                    first is null ? string.Empty : MultiStarJson.SerializeSystem(first),
                    second is null ? string.Empty : MultiStarJson.SerializeSystem(second));
                if (first is null)
                {
                    continue;
                }

                multiCount++;
                Assert.Equal(before.Index, first.SystemIndex);
                Assert.InRange(first.StarCount, MultiStarGenerator.MinStars, MultiStarGenerator.MaxStars);
                Assert.Equal(first.StarCount - 1, first.Orbits.Count);
                Assert.True(MultiStarStability.Validate(first).ErrorCount == 0);
            }

            examined += sample;
        }

        Assert.True(examined > 0);
        Assert.True(multiCount > 0, "За сэмпл не встретилось ни одной кратной системы.");
    }

    [Fact]
    public void MultiStarLights_FitLowSpecBudgetAcrossUniverseSample()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 0);
        int checkedSystems = 0;
        for (int index = 0; index < galaxy.StarCount && checkedSystems < 20; index++)
        {
            StarSystemData data = StarSystemGenerator.GenerateSystem(galaxy, index);
            MultiStarSystem? multi = MultiStarComposition.TryCreate(data);
            if (multi is null)
            {
                continue;
            }

            checkedSystems++;
            IReadOnlyList<DarkSpace.Core.Lighting.StarLightSource> sources =
                MultiStarRender.BuildLightSources(multi, 0.0, MultiStarRenderBudget.LowSpec);
            Assert.InRange(sources.Count, 1, MultiStarRenderBudget.LowSpecLightSources);
            Assert.Equal("multistar-a", sources[0].Name);

            var observer = new MultiStarVec3(1.0, 0.0, 0.0);
            List<MultiStarSkyDisc> discs = MultiStarRender.BuildSkyDiscs(
                multi,
                0.0,
                observer,
                MultiStarRenderBudget.LowSpec);
            Assert.True(discs.Count <= MultiStarRenderBudget.LowSpecSkyDiscs);
            foreach (MultiStarSkyDisc disc in discs)
            {
                Assert.InRange(disc.RelativeBrightness, 0.0, 1.0);
                Assert.True(disc.StarIndex > 0, "Главная звезда рисуется мешем, а не диском неба.");
            }
        }

        Assert.True(checkedSystems > 0, "В галактике не нашлось кратных систем для проверки бюджета.");
    }

    [Fact]
    public void MultiStarPresence_IsStableAcrossParallelGeneration()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 3);
        var sequential = new string[galaxy.StarCount];
        for (int index = 0; index < galaxy.StarCount; index++)
        {
            sequential[index] = Describe(galaxy, index);
        }

        var parallel = new string[galaxy.StarCount];
        Parallel.For(0, galaxy.StarCount, index => parallel[index] = Describe(galaxy, index));

        Assert.Equal(sequential, parallel);
    }

    private static string Describe(GalaxyData galaxy, int index)
    {
        StarSystemData data = StarSystemGenerator.GenerateSystem(galaxy, index);
        MultiStarSystem? multi = MultiStarComposition.TryCreate(data);
        return multi is null
            ? "single:" + data.Seed
            : "multi:" + multi.Seed + ":" + multi.HierarchyNotation + ":" + multi.Stars[0].SpectralType;
    }
}