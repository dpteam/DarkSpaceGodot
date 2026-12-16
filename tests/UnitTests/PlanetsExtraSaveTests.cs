using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON round-trip состояний/каталогов, валидации, клампов и запрещённых API.</summary>
public sealed class PlanetsExtraSaveTests
{
    [Fact]
    public void RoundTrip_Planemos_PreservesDataAndFlags()
    {
        IReadOnlyList<PlanemoInstance> generated = PlanemoGenerator.GenerateSystem(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            PlanetsExtraTestKit.ForcedConfig());
        Assert.NotEmpty(generated);
        var snapshots = new List<PlanemoSnapshot>();
        for (int i = 0; i < generated.Count; i++)
        {
            snapshots.Add(generated[i]
                .ToSnapshot(discovered: i % 2 == 0)
                .WithClaimed(i == 0)
                .WithDiscovered(true, 100 + i));
        }

        string json = PlanetsExtraSaveState.Capture(snapshots).ToJson();
        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"planemos\":", json);

        PlanetsExtraSaveState parsed = PlanetsExtraSaveState.FromJson(json);
        IReadOnlyList<PlanemoSnapshot> restored = parsed.ToPlanemos();
        Assert.Equal(snapshots.Count, restored.Count);
        for (int i = 0; i < snapshots.Count; i++)
        {
            Assert.Equal(PlanetsExtraTestKit.FormatPlanemo(snapshots[i].Planemo), PlanetsExtraTestKit.FormatPlanemo(restored[i].Planemo));
            Assert.Equal(snapshots[i].Discovered, restored[i].Discovered);
            Assert.Equal(snapshots[i].Claimed, restored[i].Claimed);
            Assert.Equal(snapshots[i].FirstSeenGameSecond, restored[i].FirstSeenGameSecond);
        }

        Assert.Empty(parsed.ToStructures());
        Assert.Empty(parsed.ToSettlements());
    }

    [Fact]
    public void RoundTrip_Structures_PreservesDataAndFlags()
    {
        IReadOnlyList<StructureInstance> generated = StructureGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            1,
            2,
            PlanetType.Ice,
            PlanetsExtraTestKit.ForcedConfig());
        Assert.NotEmpty(generated);
        var withState = new List<StructureInstance>();
        for (int i = 0; i < generated.Count; i++)
        {
            withState.Add(generated[i].WithState(discovered: i == 0, looted: i == generated.Count - 1));
        }

        string json = PlanetsExtraSaveState.Capture(structures: withState).ToJson();
        Assert.Contains("\"structures\":", json);
        PlanetsExtraSaveState parsed = PlanetsExtraSaveState.FromJson(json);
        IReadOnlyList<StructureInstance> restored = parsed.ToStructures();
        Assert.Equal(withState.Count, restored.Count);
        for (int i = 0; i < withState.Count; i++)
        {
            Assert.Equal(PlanetsExtraTestKit.FormatStructure(withState[i]), PlanetsExtraTestKit.FormatStructure(restored[i]));
            Assert.Equal(withState[i].Discovered, restored[i].Discovered);
            Assert.Equal(withState[i].Looted, restored[i].Looted);
            Assert.Equal(1.0, restored[i].Direction.Length, 9);
        }

        Assert.Empty(parsed.ToPlanemos());
        Assert.Empty(parsed.ToSettlements());
    }

    [Fact]
    public void RoundTrip_Settlements_PreservesDataFlagsAndLines()
    {
        IReadOnlyList<SettlementInstance> generated = SettlementGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            2,
            1,
            PlanetType.Oceanic,
            hasLife: true,
            hasAsteroidBelt: true,
            PlanetsExtraTestKit.ForcedConfig());
        Assert.NotEmpty(generated);
        var withState = new List<SettlementInstance>();
        for (int i = 0; i < generated.Count; i++)
        {
            withState.Add(generated[i].WithState(discovered: true, visited: i == 0).WithReputation(i == 0 ? 321 : -123));
        }

        string json = PlanetsExtraSaveState.Capture(settlements: withState).ToJson();
        Assert.Contains("\"settlements\":", json);
        PlanetsExtraSaveState parsed = PlanetsExtraSaveState.FromJson(json);
        IReadOnlyList<SettlementInstance> restored = parsed.ToSettlements();
        Assert.Equal(withState.Count, restored.Count);
        for (int i = 0; i < withState.Count; i++)
        {
            Assert.Equal(PlanetsExtraTestKit.FormatSettlement(withState[i]), PlanetsExtraTestKit.FormatSettlement(restored[i]));
            Assert.Equal(withState[i].ReactionLines.Count, restored[i].ReactionLines.Count);
            Assert.Equal(withState[i].ReputationPermille, restored[i].ReputationPermille);
        }
    }

    [Fact]
    public void RoundTrip_EmptyState_Works()
    {
        string json = PlanetsExtraSaveState.Capture().ToJson();
        PlanetsExtraSaveState parsed = PlanetsExtraSaveState.FromJson(json);
        Assert.Empty(parsed.ToPlanemos());
        Assert.Empty(parsed.ToStructures());
        Assert.Empty(parsed.ToSettlements());
    }

    [Fact]
    public void RoundTrip_EveryCatalogEntry_IsRestorable()
    {
        var planemos = new List<PlanemoSnapshot>();
        int counter = 1;
        foreach (PlanemoDefinition definition in PlanemoCatalog.Planemos)
        {
            foreach (PlanemoRewardDefinition reward in PlanemoCatalog.PayloadRewards)
            {
                planemos.Add(SyntheticPlanemo(definition, reward, counter++, payload: true));
            }

            foreach (PlanemoRewardDefinition reward in PlanemoCatalog.EmptyRewards)
            {
                planemos.Add(SyntheticPlanemo(definition, reward, counter++, payload: false));
            }
        }

        var structures = new List<StructureInstance>();
        int bodyIndex = 0;
        foreach (StructureDefinition definition in StructureCatalog.Structures)
        {
            structures.Add(new StructureInstance
            {
                Id = (ulong)++counter,
                Seed = (ulong)counter,
                TypeId = definition.Id,
                Name = "Тест",
                Description = "Описание",
                Story = "История",
                Kind = definition.Kind,
                Condition = definition.Conditions[0],
                Hazards = definition.Hazards,
                LootKind = definition.LootKind,
                LootItemId = 0,
                LootQuantity = 1,
                LootText = "Лут",
                ResearchValue = definition.MinResearchValue,
                GalaxyIndex = 0,
                SystemIndex = 0,
                BodyIndex = bodyIndex++,
                Biome = definition.CompatibleBiomes[0],
                SiteIndex = 0,
                LatitudeDeg = 0.0,
                LongitudeDeg = 0.0,
                Direction = new Vector3D(0.0, 0.0, 1.0),
                RadiusMeters = definition.MinFootprintMeters,
                HeightMeters = definition.MinHeightMeters,
            });
        }

        var settlements = new List<SettlementInstance>();
        bodyIndex = 0;
        foreach (SettlementKindDefinition definition in SettlementCatalog.Kinds)
        {
            PlanetType biome = definition.RequiresGasGiant
                ? PlanetType.GasGiant
                : definition.CompatibleBiomes.Count > 0
                    ? definition.CompatibleBiomes[0]
                    : PlanetType.Ice;
            SettlementReactionLine firstLine = SettlementCatalog.GetReaction(SettlementReactionKind.Traders).Lines[0];
            settlements.Add(new SettlementInstance
            {
                Id = (ulong)++counter,
                Seed = (ulong)counter,
                TypeId = definition.Id,
                Name = "Тест",
                Description = "Описание",
                Kind = definition.Kind,
                TechLevel = definition.MinTechLevel,
                Culture = definition.Cultures[0],
                CultureName = SettlementCatalog.CultureDisplayName(definition.Cultures[0]),
                Economy = EconomyType.Technocratic,
                Population = definition.IsRuin ? 0 : definition.MinPopulation,
                LanguageName = "Язык",
                LanguageGreeting = "привет",
                LanguageGreetingTranslation = "перевод",
                SocialNetworkName = "Тест-нет",
                SocialNetworkPurpose = SettlementCatalog.SocialPurposes[0],
                ReactionKind = SettlementReactionKind.Traders,
                Disposition = SettlementDisposition.Friendly,
                ReputationDeltaHint = 10,
                ReactionLines =
                [
                    firstLine,
                    new SettlementReactionLine { SpeakerRole = "клерк", Tone = DialogueTone.Wary, Text = "Вторая реплика." },
                ],
                GalaxyIndex = 0,
                SystemIndex = 0,
                BodyIndex = bodyIndex++,
                Biome = biome,
                SiteIndex = 0,
                IsRuin = definition.IsRuin,
                IsOrbital = definition.IsOrbital,
                LatitudeDeg = 0.0,
                LongitudeDeg = 0.0,
                Direction = definition.IsOrbital ? Vector3D.Zero : new Vector3D(0.0, 0.0, 1.0),
                OrbitRadiusKm = definition.IsOrbital ? 5_000.0 : 0.0,
            });
        }

        string json = PlanetsExtraSaveState.Capture(planemos, structures, settlements).ToJson();
        PlanetsExtraSaveState parsed = PlanetsExtraSaveState.FromJson(json);

        IReadOnlyList<PlanemoSnapshot> restoredPlanemos = parsed.ToPlanemos();
        Assert.Equal(planemos.Count, restoredPlanemos.Count);
        var restoredPlanemoIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (PlanemoSnapshot item in restoredPlanemos)
        {
            Assert.True(PlanemoCatalog.FindPlanemo(item.TypeId) != null);
            Assert.True(PlanemoCatalog.FindReward(item.Planemo.RewardId) != null);
            restoredPlanemoIds.Add(item.TypeId + "/" + item.Planemo.RewardId);
        }

        Assert.Equal(planemos.Count, restoredPlanemoIds.Count);

        IReadOnlyList<StructureInstance> restoredStructures = parsed.ToStructures();
        Assert.Equal(structures.Count, restoredStructures.Count);
        foreach (StructureDefinition definition in StructureCatalog.Structures)
        {
            Assert.Contains(restoredStructures, s => s.TypeId == definition.Id && s.Kind == definition.Kind);
        }

        IReadOnlyList<SettlementInstance> restoredSettlements = parsed.ToSettlements();
        Assert.Equal(settlements.Count, restoredSettlements.Count);
        foreach (SettlementKindDefinition definition in SettlementCatalog.Kinds)
        {
            Assert.Contains(restoredSettlements, s => s.TypeId == definition.Id && s.Kind == definition.Kind);
        }
    }

    [Fact]
    public void FromJson_ClampsNumericOutOfRangeValues()
    {
        IReadOnlyList<SettlementInstance> settlements = SettlementGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            2,
            1,
            PlanetType.Oceanic,
            true,
            true,
            PlanetsExtraTestKit.ForcedConfig());
        IReadOnlyList<StructureInstance> structures = StructureGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            2,
            0,
            PlanetType.Ice,
            PlanetsExtraTestKit.ForcedConfig());
        JsonObject root = JsonNode.Parse(PlanetsExtraSaveState.Capture(structures: structures, settlements: settlements).ToJson())!.AsObject();

        JsonObject settlement = root["settlements"]![0]!.AsObject();
        settlement["population"] = 9_999_999_999_999_999L;
        settlement["reputationPermille"] = 50_000;
        settlement["reputationDeltaHint"] = -50_000;
        settlement["latitudeDeg"] = 500.0;
        settlement["longitudeDeg"] = -900.0;
        settlement["orbitRadiusKm"] = 1.0e15;
        settlement["siteIndex"] = -7;

        JsonObject structure = root["structures"]![0]!.AsObject();
        structure["researchValue"] = 5_000;
        structure["lootQuantity"] = -10;
        structure["latitudeDeg"] = -999.0;
        structure["longitudeDeg"] = 999.0;
        structure["radiusMeters"] = 1.0e12;
        structure["heightMeters"] = -5.0;
        structure["lootItemId"] = 999_999;
        structure["siteIndex"] = -1;

        PlanetsExtraSaveState parsed = PlanetsExtraSaveState.FromJson(root.ToJsonString());

        SettlementInstance restoredSettlement = parsed.ToSettlements()[0];
        Assert.Equal(PlanetsExtraSaveState.MaxPopulationSupported, restoredSettlement.Population);
        Assert.Equal(1000, restoredSettlement.ReputationPermille);
        Assert.Equal(-1000, restoredSettlement.ReputationDeltaHint);
        Assert.Equal(90.0, restoredSettlement.LatitudeDeg);
        Assert.Equal(-180.0, restoredSettlement.LongitudeDeg);
        Assert.Equal(PlanetsExtraSaveState.MaxOrbitRadiusKmSupported, restoredSettlement.OrbitRadiusKm);
        Assert.Equal(0, restoredSettlement.SiteIndex);

        StructureInstance restoredStructure = parsed.ToStructures()[0];
        Assert.Equal(100, restoredStructure.ResearchValue);
        Assert.Equal(0, restoredStructure.LootQuantity);
        Assert.Equal(-90.0, restoredStructure.LatitudeDeg);
        Assert.Equal(180.0, restoredStructure.LongitudeDeg);
        Assert.Equal(1_000_000.0, restoredStructure.RadiusMeters);
        Assert.Equal(0.0, restoredStructure.HeightMeters);
        Assert.Equal(0, restoredStructure.LootItemId);
        Assert.Equal(0, restoredStructure.SiteIndex);
    }

    [Fact]
    public void FromJson_RejectsBrokenData()
    {
        JsonObject root = ValidStateNode();

        root["schemaVersion"] = 2;
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root.Remove("structures");
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["planemos"]![0]!["typeId"] = "unknown_planet";
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["planemos"]![0]!["rewardId"] = "unknown_reward";
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["planemos"]![0]!["anchor"] = "Sideways";
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["planemos"]![0]!["anchor"] = "0";
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["planemos"]![0]!["hazards"] = 1 << 20;
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["planemos"]![0]!["radiusKm"] = "NaN";
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["structures"]![0]!["directionX"] = 0.0;
        root["structures"]![0]!["directionY"] = 0.0;
        root["structures"]![0]!["directionZ"] = 0.0;
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["structures"]![0]!["kind"] = StructureKind.Temple.ToString();
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["settlements"]![0]!["reactionLines"] = null;
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["settlements"]![0]!["kind"] = "Nope";
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["settlements"]![0]!["techLevel"] = "999";
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));

        root = ValidStateNode();
        root["planemos"]![0]!["id"] = root["planemos"]![1]!["id"]!.GetValue<ulong>();
        if (root["planemos"]!.AsArray().Count > 1)
        {
            // Дубль идентификатора ловится валидацией.
            Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(root.ToJsonString()));
        }
    }

    [Fact]
    public void FromJson_RejectsMalformedJsonAndNulls()
    {
        Assert.Throws<ArgumentNullException>(() => PlanetsExtraSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson("{not json"));
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson("[]"));
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.FromJson("{\"schemaVersion\":1}"));

        var state = new PlanetsExtraSaveState
        {
            SchemaVersion = 1,
            Planemos = [null!],
            Structures = [],
            Settlements = [],
        };
        Assert.Throws<InvalidDataException>(() => state.Validate());
    }

    [Fact]
    public void ToJson_ValidatesState()
    {
        var invalid = new PlanetsExtraSaveState
        {
            SchemaVersion = 0,
            Planemos = [],
            Structures = [],
            Settlements = [],
        };
        Assert.Throws<InvalidDataException>(() => invalid.ToJson());

        var missing = new PlanetsExtraSaveState { SchemaVersion = 1 };
        Assert.Throws<InvalidDataException>(() => PlanetsExtraSaveState.ToJson(missing));
        Assert.Throws<ArgumentNullException>(() => PlanetsExtraSaveState.ToJson(null!));
    }

    [Fact]
    public void TryFromJson_ReturnsFalseOnBrokenAndTrueOnValid()
    {
        string valid = ValidStateNode().ToJsonString();
        Assert.True(PlanetsExtraSaveState.TryFromJson(valid, out PlanetsExtraSaveState? parsed));
        Assert.NotNull(parsed);

        Assert.False(PlanetsExtraSaveState.TryFromJson(null, out _));
        Assert.False(PlanetsExtraSaveState.TryFromJson("", out _));
        Assert.False(PlanetsExtraSaveState.TryFromJson("{broken", out _));
        Assert.False(PlanetsExtraSaveState.TryFromJson("{\"schemaVersion\":99}", out _));
    }

    [Fact]
    public void CorePlanetsExtraSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "PlanetsExtra");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);
        Assert.True(files.Length >= 10);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static JsonObject ValidStateNode()
    {
        IReadOnlyList<PlanemoSnapshot> planemos = PlanemoGenerator.GenerateSystem(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            PlanetsExtraTestKit.ForcedConfig()).Select(item => item.ToSnapshot()).ToList();
        IReadOnlyList<StructureInstance> structures = StructureGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            0,
            PlanetType.Ice,
            PlanetsExtraTestKit.ForcedConfig());
        IReadOnlyList<SettlementInstance> settlements = SettlementGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            0,
            PlanetType.Oceanic,
            hasLife: true,
            hasAsteroidBelt: false,
            PlanetsExtraTestKit.ForcedConfig());
        Assert.NotEmpty(planemos);
        Assert.NotEmpty(structures);
        Assert.NotEmpty(settlements);
        string json = PlanetsExtraSaveState.Capture(planemos, structures, settlements).ToJson();
        return JsonNode.Parse(json)!.AsObject();
    }

    private static PlanemoSnapshot SyntheticPlanemo(
        PlanemoDefinition definition,
        PlanemoRewardDefinition reward,
        int index,
        bool payload)
    {
        return new PlanemoSnapshot
        {
            Planemo = new PlanemoInstance
            {
                Id = (ulong)index,
                Seed = (ulong)index * 17UL,
                TypeId = definition.Id,
                RewardId = reward.Id,
                Anchor = PlanemoAnchor.SystemOutskirts,
                GalaxyIndex = 0,
                SystemIndex = index,
                SlotIndex = 0,
                Name = "Тестовая планета",
                Description = "Описание",
                Biome = definition.Biome,
                Rarity = definition.Rarity,
                Atmosphere = definition.Atmosphere,
                Hazards = definition.Hazards | reward.AddedHazards,
                HasResidualHeat = definition.HasResidualHeat,
                IsLandable = definition.IsLandable,
                RadiusKm = definition.MinRadiusKm,
                SurfaceGravityG = definition.MinGravityG,
                SurfaceTemperatureKelvin = definition.MinTemperatureKelvin,
                RadiationMillisievertsPerHour = 1.0,
                GeothermalFluxWattsPerSquareMeter = 0.5,
                Outcome = payload ? PlanemoOutcome.Payload : PlanemoOutcome.Empty,
                RewardKind = reward.Kind,
                RewardText = "Текст награды",
                RewardQuantity = reward.MinQuantity,
                RewardItemId = reward.LootItemId,
                PositionAu = new Vector3D(50.0, 0.0, 0.0),
                VelocityAuPerSecond = new Vector3D(0.0, 0.001, 0.0),
            },
            Discovered = payload,
        };
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}