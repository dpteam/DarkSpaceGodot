using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Encounters;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты генератора встреч: детерминизм, достижимость типов, редкость, геометрия и снимки.</summary>
public sealed class EncounterGeneratorTests
{
    private const ulong BaseWorldSeed = 0x51A7D0FFEE1234UL;

    private static EncounterDirectorConfig EqualRarityConfig => new()
    {
        SpawnChanceBasisPoints = 10000,
        SpawnSlotSeconds = 10,
        MaxEncountersPerSlot = 1,
        MinSpawnGapSeconds = 0,
        RarityWeightCommon = 1000,
        RarityWeightUncommon = 1000,
        RarityWeightRare = 1000,
        RarityWeightLegendary = 1000,
    };

    [Fact]
    public void Seeds_AreDeterministicAndDistinct()
    {
        ulong root = EncounterSeeds.Root(BaseWorldSeed);
        Assert.Equal(root, EncounterSeeds.Root(BaseWorldSeed));
        Assert.NotEqual(root, EncounterSeeds.Root(BaseWorldSeed + 1));
        Assert.Equal(root, EncounterSeeds.Root(BaseWorldSeed, 1, 1));
        Assert.Equal(EncounterSeeds.Root(BaseWorldSeed, 0, 0), root);
        Assert.NotEqual(root, EncounterSeeds.Root(BaseWorldSeed, 2, 1));
        Assert.NotEqual(root, EncounterSeeds.Root(BaseWorldSeed, 1, 2));

        ulong key = EncounterSeeds.PackSystem(3, 7);
        Assert.Equal(key, EncounterSeeds.PackSystem(3, 7));
        Assert.NotEqual(key, EncounterSeeds.PackSystem(4, 7));
        Assert.NotEqual(key, EncounterSeeds.PackSystem(3, 8));

        ulong a = EncounterSeeds.For(root, EncounterDomain.Schedule, key, EncounterSeeds.PurposeSpawnRoll, 5);
        Assert.Equal(a, EncounterSeeds.For(root, EncounterDomain.Schedule, key, EncounterSeeds.PurposeSpawnRoll, 5));
        Assert.NotEqual(a, EncounterSeeds.For(root, EncounterDomain.Schedule, key, EncounterSeeds.PurposeSpawnRoll, 6));
        Assert.NotEqual(a, EncounterSeeds.For(root, EncounterDomain.Schedule, key, EncounterSeeds.PurposeTypePick, 5));
        Assert.NotEqual(a, EncounterSeeds.For(root, EncounterDomain.Outcome, key, EncounterSeeds.PurposeSpawnRoll, 5));
        Assert.NotEqual(a, EncounterSeeds.For(root, EncounterDomain.Schedule, key + 1, EncounterSeeds.PurposeSpawnRoll, 5));
        Assert.InRange(EncounterSeeds.BasisPoints(a), 0, 9999);
    }

    [Fact]
    public void GenerateAt_SameInputs_ProducesIdenticalEncounters()
    {
        EncounterDirectorConfig config = EqualRarityConfig;
        bool any = false;
        for (long slot = 0; slot < 40; slot++)
        {
            long tick = slot * config.SpawnSlotSeconds;
            IReadOnlyList<EncounterInstance> first = EncounterGenerator.GenerateAt(BaseWorldSeed, 1, 2, tick, config);
            IReadOnlyList<EncounterInstance> second = EncounterGenerator.GenerateAt(BaseWorldSeed, 1, 2, tick, config);
            Assert.Equal(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                any = true;
                Assert.Equal(first[i].ToInvariantString(), second[i].ToInvariantString());
                Assert.Equal(first[i].Choices.Count, second[i].Choices.Count);
                for (int c = 0; c < first[i].Choices.Count; c++)
                {
                    Assert.Equal(first[i].Choices[c], second[i].Choices[c]);
                }
            }
        }

        Assert.True(any, "За 40 слотов должна появиться хотя бы одна встреча.");
    }

    [Fact]
    public void GenerateAt_DifferentSeedsSystemsOrTicks_Differ()
    {
        EncounterDirectorConfig config = EqualRarityConfig;
        var baseline = new List<string>();
        for (long slot = 0; slot < 20; slot++)
        {
            foreach (EncounterInstance item in EncounterGenerator.GenerateAt(BaseWorldSeed, 0, 0, slot * 10, config))
            {
                baseline.Add(item.ToInvariantString());
            }
        }

        Assert.NotEmpty(baseline);
        Assert.NotEqual(baseline, Collect(EncounterGenerator.GenerateAt(BaseWorldSeed + 1, 0, 0, 0, config), config));
        var otherSystem = new List<string>();
        for (long slot = 0; slot < 20; slot++)
        {
            foreach (EncounterInstance item in EncounterGenerator.GenerateAt(BaseWorldSeed, 0, 1, slot * 10, config))
            {
                otherSystem.Add(item.ToInvariantString());
            }
        }

        Assert.NotEqual(baseline, otherSystem);

        var shiftedTicks = new List<string>();
        for (long slot = 0; slot < 20; slot++)
        {
            foreach (EncounterInstance item in EncounterGenerator.GenerateAt(BaseWorldSeed, 0, 0, (slot * 10) + 7, config))
            {
                shiftedTicks.Add(item.ToInvariantString());
            }
        }

        Assert.NotEqual(baseline, shiftedTicks);
    }

    [Fact]
    public void GenerateAt_AllNineTypesReachable_OnSeedSet()
    {
        EncounterDirectorConfig config = EqualRarityConfig;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seedIndex = 1; seedIndex <= 6 && seen.Count < EncounterCatalog.Count; seedIndex++)
        {
            ulong worldSeed = BaseWorldSeed * seedIndex + 0x9E3779B9UL;
            for (long slot = 0; slot < 160 && seen.Count < EncounterCatalog.Count; slot++)
            {
                IReadOnlyList<EncounterInstance> list =
                    EncounterGenerator.GenerateAt(worldSeed, 0, 0, slot * config.SpawnSlotSeconds, config);
                foreach (EncounterInstance item in list)
                {
                    seen.Add(item.TypeId);
                }
            }
        }

        foreach (EncounterDefinition definition in EncounterCatalog.All)
        {
            Assert.True(seen.Contains(definition.Id), $"Тип не достигнут на наборе сидов: {definition.Id}");
        }
    }

    [Fact]
    public void GenerateAt_DefaultConfig_RarityOrderingHolds()
    {
        var config = new EncounterDirectorConfig
        {
            SpawnChanceBasisPoints = 10000,
            SpawnSlotSeconds = 10,
            MaxEncountersPerSlot = 1,
        };
        int common = 0;
        int uncommon = 0;
        int rare = 0;
        int legendary = 0;
        for (ulong seedIndex = 1; seedIndex <= 4; seedIndex++)
        {
            ulong worldSeed = BaseWorldSeed + (seedIndex * 977UL);
            for (long slot = 0; slot < 300; slot++)
            {
                foreach (EncounterInstance item in EncounterGenerator.GenerateAt(worldSeed, 0, 0, slot * 10, config))
                {
                    switch (item.Rarity)
                    {
                        case EncounterRarity.Common:
                            common++;
                            break;
                        case EncounterRarity.Uncommon:
                            uncommon++;
                            break;
                        case EncounterRarity.Rare:
                            rare++;
                            break;
                        case EncounterRarity.Legendary:
                            legendary++;
                            break;
                    }
                }
            }
        }

        Assert.True(common > uncommon, $"Common={common}, Uncommon={uncommon}");
        Assert.True(uncommon > rare, $"Uncommon={uncommon}, Rare={rare}");
        Assert.True(rare > legendary, $"Rare={rare}, Legendary={legendary}");
    }

    [Fact]
    public void GenerateAt_ZeroChance_ProducesNothing()
    {
        var config = new EncounterDirectorConfig { SpawnChanceBasisPoints = 0 };
        for (long slot = 0; slot < 30; slot++)
        {
            Assert.Empty(EncounterGenerator.GenerateAt(BaseWorldSeed, 0, 0, slot * 10, config));
        }
    }

    [Fact]
    public void GenerateAt_MaxPerSlotAndNoDuplicateTypesInSlot()
    {
        var config = new EncounterDirectorConfig
        {
            SpawnChanceBasisPoints = 10000,
            SpawnSlotSeconds = 10,
            MaxEncountersPerSlot = 3,
            RarityWeightCommon = 1000,
            RarityWeightUncommon = 1000,
            RarityWeightRare = 1000,
            RarityWeightLegendary = 1000,
        };
        int maxSeen = 0;
        for (ulong seedIndex = 1; seedIndex <= 4; seedIndex++)
        {
            ulong worldSeed = BaseWorldSeed + (seedIndex * 131UL);
            for (long slot = 0; slot < 80; slot++)
            {
                IReadOnlyList<EncounterInstance> list =
                    EncounterGenerator.GenerateAt(worldSeed, 0, 0, slot * 10, config);
                Assert.InRange(list.Count, 1, 3);
                maxSeen = Math.Max(maxSeen, list.Count);
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var encounterIds = new HashSet<ulong>();
                foreach (EncounterInstance item in list)
                {
                    Assert.True(ids.Add(item.TypeId), "Тип встречи не должен повторяться в одном слоте.");
                    Assert.True(encounterIds.Add(item.Id), "Идентификатор встречи должен быть уникальным в слоте.");
                    Assert.NotEqual(0UL, item.Id);
                }
            }
        }

        Assert.True(maxSeen >= 2, "На наборе слотов должны встречаться дополнительные встречи в слоте.");
    }

    [Fact]
    public void GenerateAt_InstancesMatchCatalogMetadata()
    {
        EncounterDirectorConfig config = EqualRarityConfig;
        bool any = false;
        for (long slot = 0; slot < 60; slot++)
        {
            long tick = slot * 10;
            foreach (EncounterInstance item in EncounterGenerator.GenerateAt(BaseWorldSeed, 2, 1, tick, config))
            {
                any = true;
                EncounterDefinition definition = EncounterCatalog.GetById(item.TypeId);
                Assert.Equal(definition.Title, item.Title);
                Assert.Equal(definition.Kind, item.Kind);
                Assert.Equal(definition.Rarity, item.Rarity);
                Assert.Equal(definition.Faction, item.Faction);
                Assert.Equal(definition.Anchor, item.Anchor);
                Assert.Equal(2, item.GalaxyIndex);
                Assert.Equal(1, item.SystemIndex);
                Assert.Equal(tick, item.SpawnedAtSecond);
                Assert.Equal(tick + definition.LifetimeSeconds, item.ExpiresAtSecond);
                Assert.Equal(definition.TimeoutChoiceIndex, item.TimeoutChoiceIndex);
                Assert.Equal(definition.SignalRadiusAu, item.SignalRadiusAu);
                Assert.Equal(definition.InteractionRadiusAu, item.InteractionRadiusAu);
                Assert.InRange(item.RadiusAu, definition.MinRadiusAu, definition.MaxRadiusAu);
                Assert.InRange(item.Signature, Math.Max(0, definition.Signature - 5), Math.Min(100, definition.Signature + 5));
                Assert.InRange(item.RadiusAu, 0.0, 1.0);
                Assert.Equal(definition.TelegraphText, item.TelegraphText);
                Assert.Equal(definition.Choices.Count, item.Choices.Count);
                for (int c = 0; c < item.Choices.Count; c++)
                {
                    EncounterChoice choice = item.Choices[c];
                    Assert.Equal(c, choice.Index);
                    Assert.Equal(definition.Choices[c].Id, choice.Id);
                    Assert.Equal(definition.Choices[c].Kind, choice.Kind);
                    Assert.Equal(definition.Choices[c].Text, choice.Text);
                    Assert.Equal(definition.Choices[c].RiskBasisPoints, choice.RiskBasisPoints);
                }
            }
        }

        Assert.True(any);
    }

    [Fact]
    public void GenerateAt_NegativeTick_EqualsZeroTick()
    {
        IReadOnlyList<EncounterInstance> negative = EncounterGenerator.GenerateAt(BaseWorldSeed, 0, 0, -12345, EqualRarityConfig);
        IReadOnlyList<EncounterInstance> zero = EncounterGenerator.GenerateAt(BaseWorldSeed, 0, 0, 0, EqualRarityConfig);
        Assert.Equal(zero.Count, negative.Count);
        for (int i = 0; i < zero.Count; i++)
        {
            Assert.Equal(zero[i].ToInvariantString(), negative[i].ToInvariantString());
        }
    }

    [Fact]
    public void GenerateAt_InvalidGalaxyOrSystem_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EncounterGenerator.GenerateAt(BaseWorldSeed, -1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EncounterGenerator.GenerateAt(BaseWorldSeed, 256, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EncounterGenerator.GenerateAt(BaseWorldSeed, 0, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EncounterGenerator.GenerateAt(BaseWorldSeed, 0, 100000, 0));
    }

    [Fact]
    public void Instance_StarOrbitAnchor_FollowsKeplerMotion()
    {
        EncounterInstance instance = FindByType(EncounterCatalog.MorningStarGhostId, out long tick);
        Assert.Equal(EncounterAnchor.StarOrbit, instance.Anchor);
        Assert.NotNull(instance.Orbit);
        Assert.Equal(-1, instance.HostBodyIndex);
        Assert.Equal(instance.Seed, instance.Orbit!.Seed);

        double time = tick;
        Vector3D position = instance.PositionAt(time);
        Vector3D later = instance.PositionAt(time + 5.0);
        Assert.True((later - position).Length > 0.0, "Орбитальная встреча должна двигаться.");
        Assert.Equal(OrbitalMechanics.PositionAt(instance.Orbit, time).X, position.X, 12);
        Assert.Equal(OrbitalMechanics.PositionAt(instance.Orbit, time).Y, position.Y, 12);
        Assert.Equal(OrbitalMechanics.PositionAt(instance.Orbit, time).Z, position.Z, 12);

        double radius = position.Length;
        double a = instance.Orbit.SemiMajorAxis;
        double e = instance.Orbit.Eccentricity;
        Assert.InRange(radius, a * (1.0 - e) - 1e-6, a * (1.0 + e) + 1e-6);

        Vector3D velocity = instance.VelocityAt(time);
        Assert.True(double.IsFinite(velocity.X) && double.IsFinite(velocity.Y) && double.IsFinite(velocity.Z));
        Assert.True(velocity.Length > 0.0);
        Vector3D heading = instance.HeadingAt(time);
        Assert.InRange(heading.Length, 0.999999, 1.000001);
        Assert.Equal(instance.PositionAt(time), instance.PositionAt(time, new Vector3D(10, 20, 30)));
    }

    [Fact]
    public void Instance_FixedPointAnchor_IsStatic()
    {
        EncounterInstance instance = FindByType(EncounterCatalog.DistressSosId, out long tick);
        Assert.Equal(EncounterAnchor.FixedPoint, instance.Anchor);
        Assert.Null(instance.Orbit);
        Assert.Equal(-1, instance.HostBodyIndex);
        Assert.Equal(instance.FixedPositionAu, instance.PositionAt(tick));
        Assert.Equal(instance.FixedPositionAu, instance.PositionAt(tick + 10000));
        Assert.Equal(Vector3D.Zero, instance.VelocityAt(tick));
        Vector3D heading = instance.HeadingAt(tick);
        Assert.InRange(heading.Length, 0.999999, 1.000001);
    }

    [Fact]
    public void Instance_PlanetBodyAnchor_RequiresHostPosition()
    {
        EncounterInstance instance = FindByType(EncounterCatalog.OrderPatrolId, out long tick);
        Assert.Equal(EncounterAnchor.PlanetBody, instance.Anchor);
        Assert.Null(instance.Orbit);
        Assert.True(instance.HostBodyIndex >= 0);
        Assert.Throws<InvalidOperationException>(() => instance.PositionAt(tick));
        Assert.Throws<InvalidOperationException>(() => instance.VelocityAt(tick));

        var host = new Vector3D(3.0, -4.0, 5.0);
        Assert.Equal(host + instance.LocalOffsetAu, instance.PositionAt(tick, host));
        var hostVelocity = new Vector3D(0.1, 0.2, 0.3);
        Assert.Equal(hostVelocity, instance.VelocityAt(tick, hostVelocity));
        Vector3D heading = instance.HeadingAt(tick);
        Assert.InRange(heading.Length, 0.999999, 1.000001);

        StarSystemData system = ResolveSystem(BaseWorldSeed, 2, 1);
        Assert.InRange(instance.HostBodyIndex, 0, system.PlanetCount - 1);
    }

    [Fact]
    public void Instance_ComputeLod_UsesRadiiBoundaries()
    {
        EncounterInstance instance = FindByType(EncounterCatalog.DistressSosId, out _);
        Assert.Equal(EncounterLod.Detailed, instance.ComputeLod(0.0));
        Assert.Equal(EncounterLod.Detailed, instance.ComputeLod(instance.InteractionRadiusAu));
        Assert.Equal(EncounterLod.Signal, instance.ComputeLod(instance.InteractionRadiusAu + 1e-6));
        Assert.Equal(EncounterLod.Signal, instance.ComputeLod(instance.SignalRadiusAu));
        Assert.Equal(EncounterLod.Dormant, instance.ComputeLod(instance.SignalRadiusAu + 1e-6));
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.ComputeLod(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.ComputeLod(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.ComputeLod(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.PositionAt(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.DistanceTo(Vector3D.Zero, double.NegativeInfinity));
    }

    [Fact]
    public void Instance_ToSnapshot_ComputesDistanceLodAndExpiry()
    {
        EncounterInstance instance = FindByType(EncounterCatalog.DistressSosId, out long tick);
        Vector3D position = instance.PositionAt(tick);

        EncounterSnapshot near = instance.ToSnapshot(position, tick, tick);
        Assert.Equal(0.0, near.DistanceAu, 12);
        Assert.Equal(EncounterLod.Detailed, near.Lod);
        Assert.False(near.Expired);
        Assert.Equal(instance.Id, near.Id);
        Assert.Equal(instance.PositionAt(tick), near.PositionAu);
        Assert.Equal(instance.Choices.Count, near.Choices.Count);

        Vector3D farPosition = position + new Vector3D(instance.SignalRadiusAu + 2.0, 0.0, 0.0);
        EncounterSnapshot far = instance.ToSnapshot(farPosition, tick, instance.ExpiresAtSecond + 1);
        Assert.Equal(EncounterLod.Dormant, far.Lod);
        Assert.True(far.Expired);
        Assert.True(far.DistanceAu > instance.SignalRadiusAu);

        Vector3D midPosition = position + new Vector3D((instance.InteractionRadiusAu + instance.SignalRadiusAu) / 2.0, 0.0, 0.0);
        Assert.Equal(EncounterLod.Signal, instance.ToSnapshot(midPosition, tick).Lod);
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.ToSnapshot(new Vector3D(double.NaN, 0, 0), tick));
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.ToSnapshot(position, double.NaN));
    }

    [Fact]
    public void Snapshot_JsonRoundTrip_AndBrokenData()
    {
        EncounterInstance instance = FindByType(EncounterCatalog.MorningStarGhostId, out long tick);
        EncounterSnapshot snapshot = instance.ToSnapshot(new Vector3D(1, 2, 3), tick, tick);
        string json = snapshot.ToJson();
        Assert.Equal(json, snapshot.ToJson());

        EncounterSnapshot restored = EncounterSnapshot.FromJson(json);
        Assert.Equal(snapshot.Id, restored.Id);
        Assert.Equal(snapshot.Seed, restored.Seed);
        Assert.Equal(snapshot.TypeId, restored.TypeId);
        Assert.Equal(snapshot.Title, restored.Title);
        Assert.Equal(snapshot.Kind, restored.Kind);
        Assert.Equal(snapshot.Rarity, restored.Rarity);
        Assert.Equal(snapshot.Faction, restored.Faction);
        Assert.Equal(snapshot.Anchor, restored.Anchor);
        Assert.Equal(snapshot.GalaxyIndex, restored.GalaxyIndex);
        Assert.Equal(snapshot.SystemIndex, restored.SystemIndex);
        Assert.Equal(snapshot.HostBodyIndex, restored.HostBodyIndex);
        Assert.Equal(snapshot.PositionAu, restored.PositionAu);
        Assert.Equal(snapshot.Heading, restored.Heading);
        Assert.Equal(snapshot.RadiusAu, restored.RadiusAu);
        Assert.Equal(snapshot.SignalRadiusAu, restored.SignalRadiusAu);
        Assert.Equal(snapshot.InteractionRadiusAu, restored.InteractionRadiusAu);
        Assert.Equal(snapshot.Signature, restored.Signature);
        Assert.Equal(snapshot.TelegraphText, restored.TelegraphText);
        Assert.Equal(snapshot.SpawnedAtSecond, restored.SpawnedAtSecond);
        Assert.Equal(snapshot.ExpiresAtSecond, restored.ExpiresAtSecond);
        Assert.Equal(snapshot.Lod, restored.Lod);
        Assert.Equal(snapshot.DistanceAu, restored.DistanceAu);
        Assert.Equal(snapshot.Expired, restored.Expired);
        Assert.Equal(snapshot.Choices.Count, restored.Choices.Count);
        for (int i = 0; i < snapshot.Choices.Count; i++)
        {
            Assert.Equal(snapshot.Choices[i], restored.Choices[i]);
        }

        Assert.Equal(json, restored.ToJson());
        Assert.Throws<ArgumentNullException>(() => EncounterSnapshot.FromJson(null!));
        foreach (string broken in new[] { "", "   ", "{not-json", "null", "[]", "{}" })
        {
            Assert.Throws<InvalidDataException>(() => EncounterSnapshot.FromJson(broken));
        }

        string unknownType = json.Replace(
            "\"TypeId\":\"" + snapshot.TypeId + "\"",
            "\"TypeId\":\"no_such_type\"",
            StringComparison.Ordinal);
        Assert.NotEqual(json, unknownType);
        Assert.Throws<InvalidDataException>(() => EncounterSnapshot.FromJson(unknownType));

        int choicesIndex = json.IndexOf("\"Choices\":", StringComparison.Ordinal);
        Assert.True(choicesIndex > 0);
        string emptyChoices = json[..choicesIndex] + "\"Choices\":[]}";
        Assert.Throws<InvalidDataException>(() => EncounterSnapshot.FromJson(emptyChoices));

        string badSignature = json.Replace(
            $"\"Signature\":{snapshot.Signature}",
            "\"Signature\":101",
            StringComparison.Ordinal);
        Assert.NotEqual(json, badSignature);
        Assert.Throws<InvalidDataException>(() => EncounterSnapshot.FromJson(badSignature));
    }

    [Fact]
    public void Snapshot_PlanetBody_RequiresHostPosition()
    {
        EncounterInstance instance = FindByType(EncounterCatalog.OrderPatrolId, out long tick);
        Assert.Throws<InvalidOperationException>(() => instance.ToSnapshot(Vector3D.Zero, tick));
        var host = new Vector3D(2, 3, 4);
        EncounterSnapshot snapshot = instance.ToSnapshot(Vector3D.Zero, tick, tick, host);
        Assert.Equal(host + instance.LocalOffsetAu, snapshot.PositionAu);
    }

    [Fact]
    public void Config_Normalize_ClampsAndHandlesNonFiniteValues()
    {
        var config = new EncounterDirectorConfig
        {
            ContentVersion = 0,
            RulesetVersion = -5,
            SpawnSlotSeconds = 1,
            SpawnChanceBasisPoints = 99999,
            MaxEncountersPerSlot = 99,
            MaxActiveEncounters = 0,
            MinSpawnGapSeconds = -10,
            RarityWeightCommon = 0,
            RarityWeightUncommon = 9999999,
            RarityWeightRare = -3,
            RarityWeightLegendary = 0,
            MinSpawnRadiusAu = double.NaN,
            MaxSpawnRadiusAu = double.PositiveInfinity,
        };
        EncounterDirectorConfig normalized = config.Normalize();
        Assert.Equal(1, normalized.ContentVersion);
        Assert.Equal(1, normalized.RulesetVersion);
        Assert.Equal(EncounterDirectorConfig.MinSpawnSlotSeconds, normalized.SpawnSlotSeconds);
        Assert.Equal(10000, normalized.SpawnChanceBasisPoints);
        Assert.Equal(EncounterDirectorConfig.MaxEncountersPerSlotLimit, normalized.MaxEncountersPerSlot);
        Assert.Equal(1, normalized.MaxActiveEncounters);
        Assert.Equal(0, normalized.MinSpawnGapSeconds);
        Assert.Equal(1, normalized.RarityWeightCommon);
        Assert.Equal(EncounterDirectorConfig.MaxRarityWeight, normalized.RarityWeightUncommon);
        Assert.Equal(1, normalized.RarityWeightRare);
        Assert.Equal(1, normalized.RarityWeightLegendary);
        Assert.Equal(EncounterDirectorConfig.DefaultMinSpawnRadiusAu, normalized.MinSpawnRadiusAu);
        Assert.Equal(EncounterDirectorConfig.DefaultMaxSpawnRadiusAu, normalized.MaxSpawnRadiusAu);

        var inverted = new EncounterDirectorConfig { MinSpawnRadiusAu = 30.0, MaxSpawnRadiusAu = 1.0 };
        EncounterDirectorConfig invertedNormalized = inverted.Normalize();
        Assert.True(invertedNormalized.MaxSpawnRadiusAu > invertedNormalized.MinSpawnRadiusAu);

        Assert.Equal(normalized.RarityWeightCommon, normalized.GetRarityWeight(EncounterRarity.Common));
        Assert.Equal(normalized.RarityWeightUncommon, normalized.GetRarityWeight(EncounterRarity.Uncommon));
        Assert.Equal(normalized.RarityWeightRare, normalized.GetRarityWeight(EncounterRarity.Rare));
        Assert.Equal(normalized.RarityWeightLegendary, normalized.GetRarityWeight(EncounterRarity.Legendary));
        Assert.Equal(normalized.RarityWeightCommon, normalized.GetRarityWeight((EncounterRarity)99));
    }

    private static List<string> Collect(IReadOnlyList<EncounterInstance> first, EncounterDirectorConfig config)
    {
        var result = new List<string>();
        foreach (EncounterInstance item in first)
        {
            result.Add(item.ToInvariantString());
        }

        for (long slot = 1; slot < 20; slot++)
        {
            foreach (EncounterInstance item in EncounterGenerator.GenerateAt(BaseWorldSeed + 1, 0, 0, slot * 10, config))
            {
                result.Add(item.ToInvariantString());
            }
        }

        return result;
    }

    private static EncounterInstance FindByType(string typeId, out long tick)
    {
        EncounterDirectorConfig config = EqualRarityConfig;
        for (long slot = 0; slot < 2000; slot++)
        {
            long currentTick = slot * config.SpawnSlotSeconds;
            foreach (EncounterInstance item in EncounterGenerator.GenerateAt(BaseWorldSeed, 2, 1, currentTick, config))
            {
                if (string.Equals(item.TypeId, typeId, StringComparison.Ordinal))
                {
                    tick = currentTick;
                    return item;
                }
            }
        }

        throw new InvalidOperationException($"Не удалось найти встречу типа {typeId}.");
    }

    private static StarSystemData ResolveSystem(ulong worldSeed, int galaxyIndex, int systemIndex)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
        return StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
    }
}
