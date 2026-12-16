using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты руин и поселений на посадочном участке: детерминизм планировщика, биомная
/// совместимость, реакции местных, награды/повторный визит, JSON и запрещённые API.
/// </summary>
public sealed class SurfaceSettlementTests
{
    private const ulong PlanetSeed = 0x51A7_1234UL;
    private const ulong SiteSeed = 0xC0FF_EE01UL;

    [Fact]
    public void SurfaceLayout_Features_AreDeterministic_AndKeepBasePoints()
    {
        SurfaceLayout first = Create(PlanetType.Ice, hasLife: false);
        SurfaceLayout second = Create(PlanetType.Ice, hasLife: false);
        SurfaceLayout withLife = Create(PlanetType.Ice, hasLife: true);

        Assert.InRange(first.Features.Count, SurfaceSettlementPlanner.MinFeatures, SurfaceSettlementPlanner.MaxFeatures);
        Assert.Equal(first.Features.Count, second.Features.Count);
        Assert.Equal(FeatureSignatures(first), FeatureSignatures(second));

        // Шесть базовых точек и их сиды не зависят от появления крупных объектов.
        Assert.Equal(SurfaceLayoutGenerator.PoiCount, first.Points.Count);
        Assert.Equal(first.Points, withLife.Points);
        Assert.Equal(5, SurfaceInteraction.TotalCollectibles(first));

        for (int i = 0; i < first.Features.Count; i++)
        {
            SurfaceFeature feature = first.Features[i];
            Assert.True(first.IsWithinWalkableBounds(feature.X, feature.Z));
            Assert.InRange(feature.GroundHeightMeters, -3.5, 16.0);
            Assert.Equal(first.HeightAt(feature.X, feature.Z), feature.GroundHeightMeters, 12);
            Assert.True(feature.InteractRadius > feature.CollisionRadius);
            Assert.True(feature.CollisionRadius > 0.0);
            Assert.InRange(feature.VisualVariant, 0, 6);
            Assert.False(string.IsNullOrWhiteSpace(feature.Title));
            Assert.False(string.IsNullOrWhiteSpace(feature.TypeTitle));

            for (int p = 0; p < first.Points.Count; p++)
            {
                SurfacePointOfInterest point = first.Points[p];
                double dx = feature.X - point.X;
                double dz = feature.Z - point.Z;
                double distance = Math.Sqrt((dx * dx) + (dz * dz));
                Assert.True(
                    distance >= feature.FootprintMeters + point.CollisionRadius + 2.0,
                    $"Объект {feature.Id} перекрывает точку {point.Id}: {distance:0.0} м.");
            }
        }

        // Разные сиды площадки/планеты меняют расстановку крупных объектов.
        bool differs = false;
        for (ulong offset = 1; offset <= 8 && !differs; offset++)
        {
            SurfaceLayout other = SurfaceLayoutGenerator.Create(
                PlanetSeed + offset,
                PlanetType.Ice,
                1.0,
                SiteSeed + offset,
                LandingSiteKind.OpenGround,
                hasLife: false);
            differs = !FeatureSignatures(first).SequenceEqual(FeatureSignatures(other));
        }

        Assert.True(differs, "Планировщик должен зависеть от сидов планеты/площадки.");
    }

    [Fact]
    public void SurfaceSettlementPlanner_BiomeRuinCompatibility()
    {
        AssertIceRuin(PlanetType.Ice, StructureKind.FrozenRuin);
        AssertIceRuin(PlanetType.Volcanic, StructureKind.BurntRuin);
        AssertIceRuin(PlanetType.Oceanic, StructureKind.OvergrownRuin);
        AssertIceRuin(PlanetType.Jungle, StructureKind.OvergrownRuin);

        PlanetType[] biomes =
        {
            PlanetType.Rocky, PlanetType.Desert, PlanetType.Ice, PlanetType.Volcanic,
            PlanetType.Oceanic, PlanetType.Jungle, PlanetType.Toxic, PlanetType.Radioactive,
            PlanetType.Exotic,
        };
        foreach (PlanetType biome in biomes)
        {
            for (ulong offset = 0; offset < 6; offset++)
            {
                SurfaceLayout layout = SurfaceLayoutGenerator.Create(
                    PlanetSeed + offset,
                    biome,
                    1.0,
                    SiteSeed + offset,
                    LandingSiteKind.OpenGround,
                    hasLife: offset % 2 == 0);
                Assert.InRange(layout.Features.Count, 1, SurfaceSettlementPlanner.MaxFeatures);
                foreach (SurfaceFeature feature in layout.Features)
                {
                    if (feature.IsRuin)
                    {
                        StructureDefinition? definition = StructureCatalog.Find(feature.TypeId);
                        Assert.NotNull(definition);
                        Assert.True(
                            StructureCatalog.SupportsBiome(definition!, biome),
                            $"{feature.TypeId} несовместим с биомом {biome}.");
                        Assert.Equal(biome, feature.Structure!.Biome);
                    }
                    else
                    {
                        SettlementKindDefinition? definition = SettlementCatalog.FindKind(feature.TypeId);
                        Assert.NotNull(definition);
                        Assert.True(
                            SettlementGenerator.IsCompatible(definition!, biome, offset % 2 == 0, hasAsteroidBelt: false),
                            $"{feature.TypeId} несовместим с биомом {biome}.");
                        Assert.Equal(biome, feature.Settlement!.Biome);
                    }
                }
            }
        }
    }

    [Fact]
    public void SurfaceSettlementPlanner_SettlementsByEnvironmentAndReactions()
    {
        SurfaceFeature ocean = RequireSettlement(PlanetType.Oceanic, hasLife: true);
        Assert.Contains(ocean.Settlement!.Kind, new[] { SettlementKind.Tribal, SettlementKind.ModernCity });
        Assert.NotEmpty(ocean.ReactionLines);
        Assert.True(ocean.ReactionLines.Count is >= 2 and <= 4);
        Assert.Equal(SettlementCatalog.GetReaction(ocean.Settlement.ReactionKind).Disposition, ocean.Disposition);
        Assert.Equal(ocean.Settlement.ReactionKind, ocean.ReactionKind);
        foreach (SettlementReactionLine line in ocean.ReactionLines)
        {
            Assert.False(string.IsNullOrWhiteSpace(line.SpeakerRole));
            Assert.False(string.IsNullOrWhiteSpace(line.Text));
            Assert.DoesNotContain("{0}", line.Text);
            Assert.DoesNotContain("{1}", line.Text);
        }

        // Племена на живом мире получают реакцию «что вы за демоны?», пока технология ≤ Bronze.
        SurfaceFeature? primitive = FindSettlement(
            PlanetType.Jungle,
            hasLife: true,
            settlement => settlement.Kind == SettlementKind.Tribal);
        if (primitive is not null)
        {
            Assert.Equal(SettlementReactionKind.Primitives, primitive.ReactionKind);
            Assert.Equal(SettlementDisposition.Fearful, primitive.Disposition);
            Assert.Contains(primitive.ReactionLines, line => line.Text.Contains("демон", StringComparison.OrdinalIgnoreCase));
        }

        SurfaceFeature dome = RequireSettlement(PlanetType.Ice, hasLife: false);
        Assert.Equal(SettlementKind.DomeHabitat, dome.Settlement!.Kind);
        Assert.False(string.IsNullOrWhiteSpace(dome.Settlement.SocialNetworkName));

        SurfaceFeature ruinSettlement = RequireSettlement(PlanetType.Rocky, hasLife: false);
        Assert.Equal(SettlementKind.RuinedSettlement, ruinSettlement.Settlement!.Kind);
        Assert.True(ruinSettlement.Settlement.IsRuin);
        Assert.Equal(0L, ruinSettlement.Settlement.Population);
    }

    [Fact]
    public void SurfaceFeatureSession_RuinLoot_AndRepeatVisit()
    {
        SurfaceFeature ruin = RequireRuinWithLoot(PlanetType.Oceanic);
        var session = new SurfaceFeatureSession();

        SurfaceFeatureInteraction inspect = session.Interact(ruin);
        Assert.True(inspect.FirstVisit);
        Assert.True(inspect.InspectedNow);
        Assert.False(inspect.LootedNow);
        Assert.Equal(0, inspect.ReputationDelta);
        Assert.Equal(SurfaceFeatureStatus.Inspected, session.StatusOf(ruin.Id));
        Assert.Contains("Ценность исследования", inspect.Message);
        Assert.Contains(ruin.ResearchValue.ToString(CultureInfo.InvariantCulture), inspect.Message);
        Assert.Single(session.Journal);

        SurfaceFeatureInteraction loot = session.Interact(ruin);
        Assert.False(loot.FirstVisit);
        Assert.False(loot.InspectedNow);
        Assert.True(loot.LootedNow);
        Assert.Equal(SurfaceFeatureStatus.Looted, session.StatusOf(ruin.Id));
        Assert.True(session.IsLooted(ruin.Id));
        Assert.False(string.IsNullOrWhiteSpace(loot.Message));
        Assert.Equal(2, session.Journal.Count);
        Assert.Equal(loot.JournalEntry, session.LastJournalEntry);

        SurfaceFeatureInteraction repeat = session.Interact(ruin);
        Assert.False(repeat.FirstVisit);
        Assert.False(repeat.LootedNow);
        Assert.Equal(SurfaceFeatureStatus.Looted, session.StatusOf(ruin.Id));
        Assert.Equal(2, session.Journal.Count);

        session.Reset();
        Assert.Equal(SurfaceFeatureStatus.Unexplored, session.StatusOf(ruin.Id));
        Assert.Empty(session.Journal);
        Assert.Equal(0, session.ReputationPermille);
    }

    [Fact]
    public void SurfaceFeatureSession_SettlementContact_ReactionAndReputationOnce()
    {
        SurfaceFeature settlement = RequireSettlement(PlanetType.Oceanic, hasLife: true);
        var session = new SurfaceFeatureSession();
        int hint = Math.Clamp(settlement.ReputationDeltaHint, -1000, 1000);

        SurfaceFeatureInteraction first = session.Interact(settlement);
        Assert.True(first.FirstVisit);
        Assert.True(first.InspectedNow);
        Assert.False(first.LootedNow);
        Assert.Equal(hint, first.ReputationDelta);
        Assert.Equal(hint, session.ReputationPermille);
        Assert.Equal(SurfaceFeatureStatus.Contacted, session.StatusOf(settlement.Id));
        Assert.Contains(settlement.ReactionLines[0].Text, first.Message);
        Assert.False(string.IsNullOrWhiteSpace(settlement.Settlement!.SocialNetworkName));
        Assert.Contains(settlement.Settlement.SocialNetworkName, first.Message);

        SurfaceFeatureInteraction second = session.Interact(settlement);
        Assert.False(second.FirstVisit);
        Assert.False(second.InspectedNow);
        Assert.Equal(0, second.ReputationDelta);
        Assert.Equal(hint, session.ReputationPermille);
        Assert.Equal(SurfaceFeatureStatus.Contacted, session.StatusOf(settlement.Id));
        Assert.Single(session.Journal);

        // Сброс и повторный контакт дают то же изменение, не накапливая репутацию дважды за визит.
        session.Reset();
        session.Interact(settlement);
        session.Interact(settlement);
        Assert.Equal(hint, session.ReputationPermille);
    }

    [Fact]
    public void SurfaceInteraction_FindsFeature_AndFeatureBlocksWalking()
    {
        SurfaceLayout layout = Create(PlanetType.Ice, hasLife: false);
        SurfaceFeature feature = layout.Features[0];
        var state = new SurfaceSessionState();

        SurfaceInteractTarget? target = SurfaceInteraction.FindCandidate(layout, state, feature.X, feature.Z);
        Assert.NotNull(target);
        Assert.Equal(SurfaceInteractKind.Feature, target!.Value.Kind);
        Assert.Equal(feature.Id, target.Value.Id);
        Assert.Equal(feature.Prompt, target.Value.Prompt);
        Assert.False(target.Value.Collectible);

        SurfaceInteractResult result = SurfaceInteraction.Interact(layout, state, target.Value);
        Assert.True(result.FirstInteraction);
        Assert.False(result.CollectedNow);
        Assert.True(state.IsInspected(feature.Id));
        Assert.Equal(0, state.CollectedCount);

        // Коллизия объекта: колобок выталкивается на радиус объекта + свой радиус.
        double x = feature.X + 0.1;
        double z = feature.Z;
        double vx = 0.0;
        double vz = 0.0;
        layout.ResolveWalkCollision(ref x, ref z, ref vx, ref vz, 0.42, null);
        double distance = Math.Sqrt(
            ((x - feature.X) * (x - feature.X)) + ((z - feature.Z) * (z - feature.Z)));
        Assert.True(distance >= feature.CollisionRadius + 0.42 - 1e-6);
    }

    [Fact]
    public void SurfaceHudFormatter_FeatureLine_FormatsTypeDistanceAndStatus()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            SurfaceLayout layout = Create(PlanetType.Ice, hasLife: false);
            SurfaceFeature ruin = layout.Features.First(feature => feature.IsRuin);
            string unexplored = SurfaceHudFormatter.FeatureLine(ruin, ruin.X, ruin.Z, SurfaceFeatureStatus.Unexplored);
            string inspected = SurfaceHudFormatter.FeatureLine(ruin, ruin.X, ruin.Z, SurfaceFeatureStatus.Inspected);
            string looted = SurfaceHudFormatter.FeatureLine(ruin, ruin.X, ruin.Z, SurfaceFeatureStatus.Looted);

            Assert.StartsWith("РУИНЫ:", unexplored);
            Assert.Contains(ruin.TypeTitle, unexplored);
            Assert.Contains("0 м", unexplored);
            Assert.Contains("не осмотрено", unexplored);
            Assert.Contains("осмотрено", inspected);
            Assert.DoesNotContain("не осмотрено", inspected);
            Assert.Contains("разграблено", looted);

            SurfaceFeature settlement = RequireSettlement(PlanetType.Oceanic, hasLife: true);
            string settlementLine = SurfaceHudFormatter.FeatureLine(
                settlement,
                settlement.X + 12.0,
                settlement.Z,
                SurfaceFeatureStatus.Contacted);
            Assert.StartsWith("ПОСЕЛЕНИЕ:", settlementLine);
            Assert.Contains("12 м", settlementLine);
            Assert.Contains("осмотрено", settlementLine);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void SurfaceSettlementPlanner_NonLandableAndInvalidArguments()
    {
        SurfaceLayout gas = SurfaceLayoutGenerator.Create(
            PlanetSeed,
            PlanetType.GasGiant,
            1.0,
            SiteSeed,
            LandingSiteKind.OpenGround,
            hasLife: false);
        Assert.Empty(gas.Features);
        Assert.Null(StructureGenerator.CreateSurfaceSite(PlanetType.GasGiant, 1UL));
        Assert.Null(SettlementGenerator.CreateSurfaceSite(PlanetType.GasGiant, hasLife: false, hasAsteroidBelt: false, 1UL));
        Assert.Null(StructureGenerator.CreateSurfaceSite(PlanetType.Rocky, 1UL, slot: -1));
        Assert.Null(SettlementGenerator.CreateSurfaceSite(PlanetType.Rocky, hasLife: true, hasAsteroidBelt: false, 1UL, slot: -1));
        Assert.Throws<ArgumentNullException>(() => SurfaceSettlementPlanner.Plan(null!, 1UL, 2UL, true));

        // Локальные фабрики детерминированы.
        StructureInstance? a = StructureGenerator.CreateSurfaceSite(PlanetType.Ice, 42UL, 0, StructureKind.FrozenRuin);
        StructureInstance? b = StructureGenerator.CreateSurfaceSite(PlanetType.Ice, 42UL, 0, StructureKind.FrozenRuin);
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.Equal(a!.TypeId, b!.TypeId);
        Assert.Equal(a.Kind, b.Kind);
        Assert.Equal(a.Seed, b.Seed);
        Assert.Equal(StructureKind.FrozenRuin, a.Kind);
        Assert.Equal(a.Name, b.Name);
        Assert.Equal(a.Story, b.Story);
        Assert.Equal(a.LootQuantity, b.LootQuantity);
    }

    [Fact]
    public void SurfaceSettlementPlanetsExtra_JsonRoundTrip_AndBrokenData()
    {
        SurfaceLayout ice = Create(PlanetType.Ice, hasLife: false);
        SurfaceLayout ocean = SurfaceLayoutGenerator.Create(
            PlanetSeed,
            PlanetType.Oceanic,
            1.0,
            SiteSeed,
            LandingSiteKind.OpenGround,
            hasLife: true);
        List<StructureInstance> structures = ice.Features
            .Where(feature => feature.Structure is not null)
            .Select(feature => feature.Structure!)
            .ToList();
        List<SettlementInstance> settlements = ocean.Features
            .Where(feature => feature.Settlement is not null)
            .Select(feature => feature.Settlement!)
            .ToList();
        Assert.NotEmpty(structures);
        Assert.NotEmpty(settlements);

        string json = PlanetsExtraSaveState.Capture(null, structures, settlements).ToJson();
        PlanetsExtraSaveState restored = PlanetsExtraSaveState.FromJson(json);
        IReadOnlyList<StructureInstance> restoredStructures = restored.ToStructures();
        IReadOnlyList<SettlementInstance> restoredSettlements = restored.ToSettlements();
        Assert.Equal(structures.Count, restoredStructures.Count);
        Assert.Equal(settlements.Count, restoredSettlements.Count);
        Assert.Equal(structures[0].TypeId, restoredStructures[0].TypeId);
        Assert.Equal(structures[0].Name, restoredStructures[0].Name);
        Assert.Equal(settlements[0].TypeId, restoredSettlements[0].TypeId);
        Assert.Equal(settlements[0].ReactionKind, restoredSettlements[0].ReactionKind);
        Assert.Equal(settlements[0].ReactionLines.Count, restoredSettlements[0].ReactionLines.Count);

        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson("{broken"));
        Assert.False(PlanetsExtraSaveState.TryFromJson("{\"schemaVersion\":99}", out _));
    }

    [Fact]
    public void CoreSurfaceSettlementSources_DoNotUseForbiddenApis()
    {
        string root = FindRepositoryRoot();
        string[] files =
        {
            Path.Combine(root, "src", "Core", "Surface", "SurfaceFeature.cs"),
            Path.Combine(root, "src", "Core", "Surface", "SurfaceFeatureSession.cs"),
            Path.Combine(root, "src", "Core", "Surface", "SurfaceSettlementPlanner.cs"),
            Path.Combine(root, "src", "Core", "PlanetsExtra", "StructureGenerator.cs"),
            Path.Combine(root, "src", "Core", "PlanetsExtra", "SettlementGenerator.cs"),
        };
        string[] forbidden =
        {
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "HttpClient",
            "Environment.GetEnvironmentVariable",
        };
        foreach (string file in files)
        {
            Assert.True(File.Exists(file), file);
            foreach (string line in File.ReadLines(file))
            {
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (string token in forbidden)
                {
                    Assert.False(
                        line.Contains(token, StringComparison.Ordinal),
                        $"{Path.GetFileName(file)}: запрещённый API «{token}» в строке: {line.Trim()}");
                }
            }
        }
    }

    private static SurfaceLayout Create(PlanetType biome, bool hasLife)
        => SurfaceLayoutGenerator.Create(
            PlanetSeed,
            biome,
            1.0,
            SiteSeed,
            LandingSiteKind.OpenGround,
            hasLife);

    private static void AssertIceRuin(PlanetType biome, StructureKind expected)
    {
        bool found = false;
        for (ulong offset = 0; offset < 8 && !found; offset++)
        {
            SurfaceLayout layout = SurfaceLayoutGenerator.Create(
                PlanetSeed + offset,
                biome,
                1.0,
                SiteSeed + offset,
                LandingSiteKind.OpenGround,
                hasLife: offset % 2 == 0);
            foreach (SurfaceFeature feature in layout.Features)
            {
                if (feature.IsRuin && feature.Structure?.Kind == expected)
                {
                    found = true;
                    Assert.True(StructureCatalog.SupportsBiome(StructureCatalog.Find(feature.TypeId)!, biome));
                    break;
                }
            }
        }

        Assert.True(found, $"Для биома {biome} ожидалась руина {expected}.");
    }

    private static SurfaceFeature RequireSettlement(PlanetType biome, bool hasLife)
    {
        for (ulong offset = 0; offset < 16; offset++)
        {
            SurfaceLayout layout = SurfaceLayoutGenerator.Create(
                PlanetSeed + offset,
                biome,
                1.0,
                SiteSeed + offset,
                LandingSiteKind.OpenGround,
                hasLife);
            foreach (SurfaceFeature feature in layout.Features)
            {
                if (feature.IsSettlement)
                {
                    return feature;
                }
            }
        }

        throw new InvalidOperationException($"Не найдено поселение для {biome} (hasLife={hasLife}).");
    }

    private static SurfaceFeature? FindSettlement(
        PlanetType biome,
        bool hasLife,
        Func<SettlementInstance, bool> predicate)
    {
        for (ulong offset = 0; offset < 32; offset++)
        {
            SurfaceLayout layout = SurfaceLayoutGenerator.Create(
                PlanetSeed + offset,
                biome,
                1.0,
                SiteSeed + offset,
                LandingSiteKind.OpenGround,
                hasLife);
            foreach (SurfaceFeature feature in layout.Features)
            {
                if (feature.IsSettlement && predicate(feature.Settlement!))
                {
                    return feature;
                }
            }
        }

        return null;
    }

    private static SurfaceFeature RequireRuinWithLoot(PlanetType biome)
    {
        for (ulong offset = 0; offset < 16; offset++)
        {
            SurfaceLayout layout = SurfaceLayoutGenerator.Create(
                PlanetSeed + offset,
                biome,
                1.0,
                SiteSeed + offset,
                LandingSiteKind.OpenGround,
                hasLife: true);
            foreach (SurfaceFeature feature in layout.Features)
            {
                if (feature.IsRuin && feature.HasLoot)
                {
                    return feature;
                }
            }
        }

        throw new InvalidOperationException($"Не найдена руина с лутом для {biome}.");
    }

    private static List<string> FeatureSignatures(SurfaceLayout layout)
    {
        var result = new List<string>(layout.Features.Count);
        foreach (SurfaceFeature feature in layout.Features)
        {
            result.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{feature.Id}|{feature.Kind}|{feature.TypeId}|{feature.Title}|{feature.X:R}|{feature.Z:R}|{feature.GroundHeightMeters:R}|{feature.FootprintMeters:R}|{feature.Seed}|{feature.Structure?.Condition}|{feature.Settlement?.ReactionKind}"));
        }

        return result;
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}