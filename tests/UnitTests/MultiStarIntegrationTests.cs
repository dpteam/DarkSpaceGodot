using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.Systems.MultiStar;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Интеграция кратных систем в генерацию вселенной/карту/рендер: детерминированный отбор,
/// совпадение главной звезды с golden-классом, многосветовые источники, диски неба, карточка
/// системы и неприкосновенность golden-данных.
/// </summary>
public sealed class MultiStarIntegrationTests
{
    private const ulong WorldSeed = 0x0D41524B53504143UL; // "DARKSPAC"

    [Theory]
    [InlineData(SpectralClass.O)]
    [InlineData(SpectralClass.B)]
    [InlineData(SpectralClass.A)]
    [InlineData(SpectralClass.F)]
    [InlineData(SpectralClass.G)]
    [InlineData(SpectralClass.K)]
    [InlineData(SpectralClass.M)]
    public void PrimaryStar_MatchesGoldenClass_AndKeepsHierarchy(SpectralClass starClass)
    {
        MultiStarSpectralType expected = MultiStarComposition.ToMultiStarSpectral(starClass);
        int found = 0;
        for (int index = 0; index < 120; index++)
        {
            ulong systemSeed = SeedHelper.Combine(WorldSeed, "system", (ulong)index);
            MultiStarSystem? multi = MultiStarComposition.TryCreate(systemSeed, index, starClass);
            if (multi is null)
            {
                continue;
            }

            found++;
            Assert.Equal(expected, multi.Stars[0].SpectralType);
            Assert.Equal(MultiStarStarKind.MainSequence, multi.Stars[0].Kind);
            Assert.InRange(multi.StarCount, MultiStarGenerator.MinStars, MultiStarGenerator.MaxStars);
            Assert.Equal(multi.StarCount - 1, multi.Orbits.Count);
            Assert.Equal(multi.StarCount + multi.Orbits.Count, multi.Zones.Count);
            Assert.Equal(index, multi.SystemIndex);
        }

        Assert.True(found > 0, $"Ни одной кратной системы класса {starClass} — отбор сломан.");
    }

    [Fact]
    public void Presence_IsDeterministicForBinaryBlackHoleAndNeutronStar()
    {
        Assert.True(MultiStarComposition.IsMultiStar(11UL, 2, SpectralClass.Binary));
        Assert.False(MultiStarComposition.IsMultiStar(11UL, 2, SpectralClass.BlackHole));
        Assert.False(MultiStarComposition.IsMultiStar(11UL, 2, SpectralClass.NeutronStar));
        Assert.False(MultiStarComposition.SupportsEnrichment(SpectralClass.Binary));
        Assert.False(MultiStarComposition.SupportsEnrichment(SpectralClass.BlackHole));

        // Бинарная метка: главная звезда выбирается детерминированно и остаётся стабильной.
        MultiStarSpectralType first = MultiStarComposition.PrimarySpectralType(11UL, 2, SpectralClass.Binary);
        Assert.Equal(first, MultiStarComposition.PrimarySpectralType(11UL, 2, SpectralClass.Binary));
        MultiStarSystem binary = MultiStarComposition.TryCreate(11UL, 2, SpectralClass.Binary)!;
        Assert.Equal(first, binary.Stars[0].SpectralType);

        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarComposition.IsMultiStar(1UL, -1, SpectralClass.G));
    }

    [Fact]
    public void Presence_SplitsSingleSystemsDeterministically()
    {
        int multi = 0;
        int single = 0;
        for (int index = 0; index < 400; index++)
        {
            ulong systemSeed = SeedHelper.Combine(WorldSeed, "system", (ulong)index);
            bool yes = MultiStarComposition.IsMultiStar(systemSeed, index, SpectralClass.G);
            Assert.Equal(yes, MultiStarComposition.IsMultiStar(systemSeed, index, SpectralClass.G));
            if (yes)
            {
                multi++;
            }
            else
            {
                single++;
            }
        }

        Assert.True(multi > 0 && single > 0, $"Отбор не разделяет системы: кратных {multi}, одиночных {single}.");
        Assert.InRange(multi / 400.0, 0.05, 0.40);
    }

    [Fact]
    public void Compose_DoesNotChangeGoldenStarSystemData()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 0);
        int sample = Math.Min(galaxy.StarCount, 60);
        for (int index = 0; index < sample; index++)
        {
            StarSystemData before = StarSystemGenerator.GenerateSystem(galaxy, index);
            MultiStarSystem? multi = MultiStarComposition.TryCreate(before);
            StarSystemData after = StarSystemGenerator.GenerateSystem(galaxy, index);
            Assert.Equal(before, after);
            if (multi is not null)
            {
                Assert.Equal(before.Index, multi.SystemIndex);
            }
        }
    }

    [Fact]
    public void Compose_RejectsInvalidForcedPrimaryType()
    {
        var config = new MultiStarConfig
        {
            WorldSeed = 7UL,
            SystemIndex = 1,
            ForcedPrimarySpectralType = (MultiStarSpectralType)1234,
        };
        Assert.Throws<ArgumentException>(() => config.Validate());
    }

    [Fact]
    public void LightProfiles_MatchCatalogLuminosity()
    {
        for (int index = 0; index < 40; index++)
        {
            MultiStarSystem system = MultiStarGenerator.Generate(909UL, index, forcedStarCount: 5);
            foreach (MultiStarStar star in system.Stars)
            {
                if (!star.IsLuminous)
                {
                    continue;
                }

                double profileLuminosity = MultiStarRender.ProfileFor(star).LuminositySolar;
                double tolerance = Math.Max(1.0, star.LuminositySolar) * 1.0e-11;
                Assert.True(
                    Math.Abs(profileLuminosity - star.LuminositySolar) <= tolerance,
                    $"Светимость профиля {profileLuminosity} ≠ каталога {star.LuminositySolar} для {star.SpectralLabel}");
            }
        }
    }

    [Fact]
    public void LightSources_KeepPrimaryFirstAndCompanionsBrightestFirst()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(4242UL, 3, forcedStarCount: 4);
        IReadOnlyList<DarkSpace.Core.Lighting.StarLightSource> sources =
            MultiStarRender.BuildLightSources(system, 12_345.0, MultiStarRenderBudget.Full);

        Assert.InRange(sources.Count, 1, MultiStarRenderBudget.FullLightSources);
        // Главная звезда A — всегда первая и стоит в начале координат (как golden-модель системы).
        Assert.Equal("multistar-a", sources[0].Name);
        Assert.True(sources[0].PositionAu.Length <= 1.0e-12, "Звезда A должна стоять в начале координат.");
        for (int i = 0; i < sources.Count; i++)
        {
            Assert.True(double.IsFinite(sources[i].PositionAu.X));
            Assert.True(double.IsFinite(sources[i].PositionAu.Y));
            Assert.True(double.IsFinite(sources[i].PositionAu.Z));
            if (i >= 2)
            {
                Assert.True(
                    sources[i - 1].Profile.LuminositySolar >= sources[i].Profile.LuminositySolar,
                    "Компаньоны должны идти от самого яркого к слабому.");
            }
        }
    }

    [Fact]
    public void LightSources_LowSpecBudgetCapsSourcesButKeepsPrimary()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(5150UL, 9, forcedStarCount: 5);
        IReadOnlyList<DarkSpace.Core.Lighting.StarLightSource> sources =
            MultiStarRender.BuildLightSources(system, 0.0, MultiStarRenderBudget.LowSpec);
        Assert.InRange(sources.Count, 1, MultiStarRenderBudget.LowSpecLightSources);
        Assert.Equal("multistar-a", sources[0].Name);
    }

    [Fact]
    public void SkyDiscs_AreDeterministicNormalizedAndExcludePrimary()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(777UL, 5, forcedStarCount: 4);
        var observer = new MultiStarVec3(0.6, 0.1, -0.2);
        List<MultiStarSkyDisc> first = MultiStarRender.BuildSkyDiscs(
            system,
            86_400.0,
            observer,
            MultiStarRenderBudget.Full);
        List<MultiStarSkyDisc> second = MultiStarRender.BuildSkyDiscs(
            system,
            86_400.0,
            observer,
            MultiStarRenderBudget.Full);

        Assert.Equal(SerializeDiscs(first), SerializeDiscs(second));
        Assert.True(first.Count <= MultiStarRenderBudget.FullSkyDiscs);
        Assert.DoesNotContain(first, disc => disc.StarIndex == 0);
        foreach (MultiStarSkyDisc disc in first)
        {
            Assert.InRange(disc.RelativeBrightness, 0.0, 1.0);
            Assert.True(disc.RelativeBrightness > 0.0, "Нулевые диски не должны попадать в список.");
            Assert.InRange(disc.EclipseFactor, 0.0, 1.0);
            Assert.InRange(disc.AngularRadiusRadians, 0.0, Math.PI * 0.5);
            double directionLength = Math.Sqrt(
                (disc.DirectionX * disc.DirectionX) + (disc.DirectionY * disc.DirectionY) + (disc.DirectionZ * disc.DirectionZ));
            Assert.Equal(1.0, directionLength, 9);
        }

        List<MultiStarSkyDisc> low = MultiStarRender.BuildSkyDiscs(
            system,
            86_400.0,
            observer,
            MultiStarRenderBudget.LowSpec);
        Assert.True(low.Count <= MultiStarRenderBudget.LowSpecSkyDiscs);
    }

    [Fact]
    public void SkyDiscs_FollowInverseSquareLawWithEclipseFactor()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(31337UL, 12, forcedStarCount: 3);
        const double timeSeconds = 500_000.0;
        var observer = new MultiStarVec3(0.2, -0.05, 0.1);
        List<MultiStarSkyDisc> discs = MultiStarRender.BuildSkyDiscs(
            system,
            timeSeconds,
            observer,
            MultiStarRenderBudget.Full);

        MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(system, timeSeconds);
        MultiStarVec3 anchor = positions[0];
        foreach (MultiStarSkyDisc disc in discs)
        {
            MultiStarStar star = system.Stars[disc.StarIndex];
            MultiStarVec3 delta = (positions[disc.StarIndex] - anchor) - observer;
            double distance = delta.Length;
            double expectedFlux = star.LuminositySolar / (distance * distance) * disc.EclipseFactor;
            double tolerance = Math.Max(1.0e-12, expectedFlux * 1.0e-9);
            Assert.True(
                Math.Abs(disc.RelativeFlux - expectedFlux) <= tolerance,
                $"Поток диска {disc.RelativeFlux} ≠ L/d² {expectedFlux}.");
        }
    }

    [Fact]
    public void MapInfo_DescribesHierarchyZonesEclipsesAndStability()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(2026UL, 4, forcedStarCount: 3);
        MultiStarMapInfo info = MultiStarMapInfo.Describe(system);

        Assert.Equal(system.StarCount, info.StarCount);
        Assert.Equal(system.HierarchyNotation, info.Notation);
        Assert.Equal(MultiStarSummary.ConfigurationLabel(system.HierarchyKind), info.ConfigurationLabel);
        Assert.Equal(system.TotalMassSolar, info.TotalMassSolar, 9);
        Assert.Equal(system.TotalLuminositySolar, info.TotalLuminositySolar, 9);
        Assert.False(string.IsNullOrWhiteSpace(info.DominantStarLabel));
        Assert.Contains("а.е.", info.ZoneText, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(info.EclipseText));
        Assert.Contains(info.IsStable ? "устойчива" : "неустойчива", info.StabilityText, StringComparison.Ordinal);

        int dominant = MultiStarMapInfo.DominantStarIndex(system);
        Assert.InRange(dominant, 0, system.StarCount - 1);
        Assert.Equal(system.Stars[dominant].Id, info.DominantStarLabel[..1]);

        MultiStarMapInfo cheap = MultiStarMapInfo.Describe(system, includeEclipses: false);
        Assert.Equal(string.Empty, cheap.EclipseText);
    }

    [Fact]
    public void MapCard_AddsMultiStarSectionOnlyWhenDerivedLayerIsPresent()
    {
        var map = new UniverseMap(WorldSeed);
        UniverseNode star = map.GetSystem(0, 0)!;
        Assert.Equal(UniverseNodeKind.Star, star.Kind);

        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, star.GalaxyIndex);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, star.SystemIndex);
        MultiStarSystem multi = MultiStarGenerator.Generate(system.Seed, system.Index, forcedStarCount: 3);
        MultiStarMapInfo info = MultiStarMapInfo.Describe(multi);

        MapUxCard withMulti = MapUxCardBuilder.Build(new MapUxCardInput
        {
            Node = star,
            System = system,
            MultiStar = info,
            IsKnown = true,
        });
        List<MapUxCardLine> lines = withMulti.Sections.SelectMany(section => section.Lines).ToList();
        Assert.Contains(lines, line => line.Label == "кратность");
        Assert.Contains(lines, line => line.Label == "иерархия" && line.Value == multi.HierarchyNotation);
        Assert.Contains(lines, line => line.Label == "свет");
        Assert.Contains(lines, line => line.Label == "устойчивость");

        MapUxCard withoutMulti = MapUxCardBuilder.Build(new MapUxCardInput
        {
            Node = star,
            System = system,
            IsKnown = true,
        });
        Assert.DoesNotContain(
            withoutMulti.Sections.SelectMany(section => section.Lines),
            line => line.Label == "кратность");
    }

    [Fact]
    public void Presentation_WiresDerivedLayerIntoSkyAndShaders()
    {
        string root = MultiStarTestKit.RequireRepoRoot();
        string lighting = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.Lighting.cs"));
        Assert.Contains("MultiStarComposition.TryCreate", lighting, StringComparison.Ordinal);
        Assert.Contains("MultiStarRender.BuildLightSources", lighting, StringComparison.Ordinal);
        Assert.Contains("MultiStarRender.BuildSkyDiscs", lighting, StringComparison.Ordinal);
        Assert.Contains("MultiStarRenderBudget.From(PlatformProfile.LowSpec)", lighting, StringComparison.Ordinal);
        Assert.Contains("ApplyMultiSunSky", lighting, StringComparison.Ordinal);
        Assert.Contains("multi_sun_count", lighting, StringComparison.Ordinal);

        string shader = File.ReadAllText(Path.Combine(root, "assets", "shaders", "space_sky.gdshader"));
        string[] uniforms =
        {
            "multi_sun_count",
            "multi_sun_direction_0",
            "multi_sun_direction_1",
            "multi_sun_direction_2",
            "multi_sun_color_0",
            "multi_sun_radius_0",
            "multi_sun_energy_0",
        };
        foreach (string uniform in uniforms)
        {
            Assert.Contains(uniform, shader, StringComparison.Ordinal);
        }

        Assert.Contains("vec3 multi_sun_disc(", shader, StringComparison.Ordinal);
        Assert.Contains("if (multi_sun_count > 2)", shader, StringComparison.Ordinal);

        string panel = File.ReadAllText(Path.Combine(root, "src", "UI", "Menus", "UniverseMapPanel.cs"));
        Assert.Contains("MultiStarComposition.TryCreate", panel, StringComparison.Ordinal);
        string render = File.ReadAllText(Path.Combine(root, "src", "UI", "Menus", "UniverseMapPanel.Render.cs"));
        Assert.Contains("MultiStar = ", render, StringComparison.Ordinal);
    }

    [Fact]
    public void GeometryEclipseFactor_MatchesPerStarApi()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(1234UL, 2, forcedStarCount: 3);
        const double timeSeconds = 420_000.0;
        var observer = new MultiStarVec3(0.35, 0.0, 0.0);
        MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(system, timeSeconds);
        int count = system.Stars.Count;
        var distance = new double[count];
        var direction = new MultiStarVec3[count];
        var angularRadius = new double[count];
        for (int i = 0; i < count; i++)
        {
            MultiStarVec3 delta = positions[i] - observer;
            double d = delta.Length;
            distance[i] = d;
            direction[i] = d > 1.0e-12 ? delta * (1.0 / d) : new MultiStarVec3(0.0, 0.0, 1.0);
            double radiusAu = Math.Max(0.0, system.Stars[i].RadiusAu);
            angularRadius[i] = d <= radiusAu && radiusAu > 0.0
                ? Math.PI * 0.5
                : (d > 0.0 ? Math.Asin(Math.Clamp(radiusAu / d, 0.0, 1.0)) : 0.0);
        }

        for (int i = 0; i < count; i++)
        {
            double expected = MultiStarLighting.EclipseFactorForStar(system, timeSeconds, observer, i);
            double actual = MultiStarLighting.EclipseFactorFromGeometry(i, distance, direction, angularRadius);
            Assert.Equal(expected, actual, 12);
        }

        Assert.Throws<ArgumentOutOfRangeException>(
            () => MultiStarLighting.EclipseFactorFromGeometry(count, distance, direction, angularRadius));
    }

    [Fact]
    public void Golden_MultiStarDefaultGenerationDigestIsUnchanged()
    {
        // Страховка: правки генератора (например, принудительный класс A) не меняют системы,
        // сгенерированные без принуждения — иначе поехали бы существующие тесты/сохранения.
        var builder = new StringBuilder();
        for (int index = 0; index < 24; index++)
        {
            builder.Append(MultiStarJson.SerializeSystem(MultiStarGenerator.Generate(2026UL, index)));
            builder.Append('\n');
        }

        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()))).ToLowerInvariant();
        Assert.Equal("a56e19c89bf58304883dfec82077cf6dd860bb15d2fc41b9db28aadfb30449a2", digest);
    }

    private static string SerializeDiscs(IReadOnlyList<MultiStarSkyDisc> discs)
    {
        var builder = new StringBuilder();
        foreach (MultiStarSkyDisc disc in discs)
        {
            builder.Append(JsonSerializer.Serialize(disc));
            builder.Append('\n');
        }

        return builder.ToString();
    }
}