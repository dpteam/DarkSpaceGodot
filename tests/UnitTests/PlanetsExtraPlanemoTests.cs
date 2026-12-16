using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.PlanetsExtra;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога, генератора и 50/50-механики планет-сирот (планемо).</summary>
public sealed class PlanetsExtraPlanemoTests
{
    [Fact]
    public void Catalog_Planemos_HaveUniqueIdsAndValidRanges()
    {
        IReadOnlyList<PlanemoDefinition> planemos = PlanemoCatalog.Planemos;
        Assert.True(planemos.Count >= 8);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (PlanemoDefinition definition in planemos)
        {
            Assert.True(seen.Add(definition.Id), $"Дублирующийся id: {definition.Id}.");
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.True(definition.MinRadiusKm > 0.0 && definition.MaxRadiusKm > definition.MinRadiusKm);
            Assert.True(definition.MinTemperatureKelvin > 0.0);
            Assert.True(definition.MaxTemperatureKelvin >= definition.MinTemperatureKelvin);
            Assert.True(definition.MaxGravityG > definition.MinGravityG);
            Assert.NotEmpty(definition.NamePatterns);
            Assert.NotEmpty(definition.Descriptions);
            Assert.True(definition.AllowsOutskirts || definition.AllowsInterstellar);
            Assert.Contains("{0}", definition.NamePatterns[0]);
            Assert.True(PlanemoCatalog.FindPlanemo(definition.Id) == definition);
        }

        Assert.Null(PlanemoCatalog.FindPlanemo("nope"));
        Assert.Null(PlanemoCatalog.FindPlanemo(null));
    }

    [Fact]
    public void Catalog_Rewards_HaveUniqueIdsAndPositiveWeights()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Assert.NotEmpty(PlanemoCatalog.PayloadRewards);
        Assert.NotEmpty(PlanemoCatalog.EmptyRewards);
        foreach (PlanemoRewardDefinition reward in PlanemoCatalog.PayloadRewards)
        {
            Assert.True(seen.Add(reward.Id), $"Дублирующийся наградной id: {reward.Id}.");
            Assert.NotEqual(PlanemoRewardKind.None, reward.Kind);
            Assert.True(reward.Weight > 0);
            Assert.True(reward.MaxQuantity >= reward.MinQuantity);
            Assert.True(reward.MinQuantity >= 1);
            Assert.NotEmpty(reward.TextPatterns);
            Assert.Equal(PlanemoHazard.None, reward.AddedHazards);
            Assert.Same(reward, PlanemoCatalog.FindReward(reward.Id));
        }

        foreach (PlanemoRewardDefinition reward in PlanemoCatalog.EmptyRewards)
        {
            Assert.True(seen.Add(reward.Id), $"Дублирующийся пустой id: {reward.Id}.");
            Assert.Equal(PlanemoRewardKind.None, reward.Kind);
            Assert.True(reward.Weight > 0);
            Assert.Equal(0, reward.MinQuantity);
            Assert.Equal(0, reward.MaxQuantity);
            Assert.Equal(0, reward.LootItemId);
            Assert.NotEmpty(reward.TextPatterns);
            Assert.Same(reward, PlanemoCatalog.FindReward(reward.Id));
        }

        Assert.Contains(PlanemoCatalog.EmptyRewards, r => r.AddedHazards != PlanemoHazard.None);
        Assert.True(PlanemoCatalog.WeightOf(PlanemoRarity.Common) > PlanemoCatalog.WeightOf(PlanemoRarity.Rare));
        Assert.True(PlanemoCatalog.WeightOf(PlanemoRarity.Rare) > PlanemoCatalog.WeightOf(PlanemoRarity.Legendary));
    }

    [Fact]
    public void Generator_SameSeedTwice_IsIdentical()
    {
        for (int system = 0; system < 12; system++)
        {
            IReadOnlyList<PlanemoInstance> first = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system,
                PlanetsExtraTestKit.ForcedConfig());
            IReadOnlyList<PlanemoInstance> second = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system,
                PlanetsExtraTestKit.ForcedConfig());
            Assert.Equal(
                PlanetsExtraTestKit.FormatPlanemos(first),
                PlanetsExtraTestKit.FormatPlanemos(second));
        }
    }

    [Fact]
    public void Generator_DifferentWorldSeedOrSystem_Differs()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        string baseline = string.Join(
            "\n",
            PlanetsExtraTestKit.FormatPlanemos(
                PlanemoGenerator.GenerateSystem(PlanetsExtraTestKit.DefaultWorldSeed, 0, 3, config)));

        string otherSeed = string.Join(
            "\n",
            PlanetsExtraTestKit.FormatPlanemos(
                PlanemoGenerator.GenerateSystem(0xBADF00DUL, 0, 3, config)));
        string otherSystem = string.Join(
            "\n",
            PlanetsExtraTestKit.FormatPlanemos(
                PlanemoGenerator.GenerateSystem(PlanetsExtraTestKit.DefaultWorldSeed, 0, 4, config)));

        Assert.NotEqual(baseline, otherSeed);
        Assert.NotEqual(baseline, otherSystem);
    }

    [Fact]
    public void Generator_DefaultConfig_IsRare()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(PlanetsExtraTestKit.DefaultWorldSeed, 0);
        int systems = Math.Min(galaxy.StarCount, 160);
        int systemsWithPlanemo = 0;
        int total = 0;
        for (int system = 0; system < systems; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system);
            Assert.True(items.Count <= PlanetsExtraConfig.Default.MaxPlanemosTotalPerSystem);
            total += items.Count;
            if (items.Count > 0)
            {
                systemsWithPlanemo++;
            }
        }

        Assert.True(total > 0, "За 160 систем не нашлось ни одной планеты-сироты.");
        // Ожидание ~19 % систем (12 % окраина + 7 % дрейф); допускаем широкий статистический коридор.
        Assert.InRange(systemsWithPlanemo, 8, systems / 2);
        Assert.True(total < systems, "Планемо должны оставаться редкими.");
    }

    [Fact]
    public void Generator_ForcedConfig_UsesAllSlotsWithinLimits()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        for (int system = 0; system < 8; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                1,
                system,
                config);
            Assert.Equal(3, items.Count);
            int outskirts = 0;
            int interstellar = 0;
            foreach (PlanemoInstance item in items)
            {
                if (item.Anchor == PlanemoAnchor.SystemOutskirts)
                {
                    outskirts++;
                }
                else
                {
                    interstellar++;
                }
            }

            Assert.Equal(2, outskirts);
            Assert.Equal(1, interstellar);
        }
    }

    [Fact]
    public void Generator_ZeroChance_ReturnsEmpty()
    {
        var config = new PlanetsExtraConfig
        {
            PlanemoOutskirtsChanceBasisPoints = 0,
            PlanemoInterstellarChanceBasisPoints = 0,
        };
        for (int system = 0; system < 10; system++)
        {
            Assert.Empty(PlanemoGenerator.GenerateSystem(PlanetsExtraTestKit.DefaultWorldSeed, 0, system, config));
        }

        Assert.Empty(PlanemoGenerator.GenerateOutskirts(PlanetsExtraTestKit.DefaultWorldSeed, 0, 0, config));
        Assert.Empty(PlanemoGenerator.GenerateInterstellar(PlanetsExtraTestKit.DefaultWorldSeed, 0, 0, config));
    }

    [Fact]
    public void Generator_OutskirtsAndInterstellar_AreSeparatedAndOrdered()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        IReadOnlyList<PlanemoInstance> outskirts = PlanemoGenerator.GenerateOutskirts(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            5,
            config);
        IReadOnlyList<PlanemoInstance> interstellar = PlanemoGenerator.GenerateInterstellar(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            5,
            config);
        IReadOnlyList<PlanemoInstance> all = PlanemoGenerator.GenerateSystem(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            5,
            config);

        Assert.Equal(2, outskirts.Count);
        Assert.Single(interstellar);
        Assert.Equal(3, all.Count);
        Assert.All(outskirts, item => Assert.Equal(PlanemoAnchor.SystemOutskirts, item.Anchor));
        Assert.All(interstellar, item => Assert.Equal(PlanemoAnchor.InterstellarDrift, item.Anchor));
        Assert.Equal(PlanetsExtraTestKit.FormatPlanemo(outskirts[0]), PlanetsExtraTestKit.FormatPlanemo(all[0]));
        Assert.Equal(PlanetsExtraTestKit.FormatPlanemo(outskirts[1]), PlanetsExtraTestKit.FormatPlanemo(all[1]));
        // Межзвёздный объект в объединённом списке может получить другой архетип (уникальность в системе
        // учитывает и объекты окраины), но идентификатор и привязка стабильны.
        Assert.Equal(interstellar[0].Id, all[2].Id);
        Assert.Equal(interstellar[0].Seed, all[2].Seed);
        Assert.Equal(PlanemoAnchor.InterstellarDrift, all[2].Anchor);
    }

    [Fact]
    public void Generator_RespectsTotalLimit()
    {
        var config = new PlanetsExtraConfig
        {
            PlanemoOutskirtsChanceBasisPoints = 10000,
            PlanemoInterstellarChanceBasisPoints = 10000,
            MaxPlanemosOnOutskirts = 2,
            MaxPlanemosInterstellar = 1,
            MaxPlanemosTotalPerSystem = 2,
        };
        IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            config);
        Assert.Equal(2, items.Count);
    }

    [Fact]
    public void Generator_PositionsAndSpeeds_MatchAnchorRangesAndPhysics()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        var speeds = new List<double>();
        for (int system = 0; system < 24; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system,
                config);
            foreach (PlanemoInstance item in items)
            {
                double distance = item.PositionAu.Length;
                Assert.True(distance > 0.0);
                Assert.Equal(distance, item.OrbitRadiusAu, 9);
                double speed = item.SpeedKmPerSecond;
                if (item.Anchor == PlanemoAnchor.SystemOutskirts)
                {
                    Assert.InRange(distance, PlanemoGenerator.OutskirtsMinDistanceAu - 0.001, PlanemoGenerator.OutskirtsMaxDistanceAu + 0.001);
                    Assert.InRange(speed, PlanemoGenerator.OutskirtsMinDriftKmPerSecond - 1e-6, PlanemoGenerator.OutskirtsMaxDriftKmPerSecond + 1e-6);
                }
                else
                {
                    Assert.InRange(distance, PlanemoGenerator.InterstellarMinDistanceAu - 0.001, PlanemoGenerator.InterstellarMaxDistanceAu + 0.001);
                    Assert.InRange(speed, PlanemoGenerator.InterstellarMinDriftKmPerSecond - 1e-6, PlanemoGenerator.InterstellarMaxDriftKmPerSecond + 1e-6);
                }

                // Свободный дрейф: P(t) = P0 + V0·t, скорость постоянна.
                Vector3D expected = item.PositionAu + (item.VelocityAuPerSecond * 42.0);
                Vector3D actual = item.PositionAt(42.0);
                Assert.Equal(expected.X, actual.X, 10);
                Assert.Equal(expected.Y, actual.Y, 10);
                Assert.Equal(expected.Z, actual.Z, 10);
                Assert.Equal(item.VelocityAuPerSecond, item.VelocityAt(123.0));
                speeds.Add(speed);
            }
        }

        Assert.NotEmpty(speeds);
    }

    [Fact]
    public void Planemo_PositionHelpers_ValidateInput()
    {
        PlanemoInstance item = FirstPlanemo();
        Assert.Throws<ArgumentOutOfRangeException>(() => item.PositionAt(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => item.VelocityAt(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => item.IsWithinScannerRadius(Vector3D.Zero, 0.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => item.IsWithinScannerRadius(Vector3D.Zero, 0.0, -1.0));

        Vector3D position = item.PositionAt(100.0);
        Assert.True(item.IsWithinScannerRadius(position, 100.0, 0.001));
        Assert.False(item.IsWithinScannerRadius(position + new Vector3D(10.0, 0.0, 0.0), 100.0, 1.0));
        Assert.Equal(0.0, item.DistanceTo(position, 100.0), 9);
    }

    [Fact]
    public void Generator_OutcomeIsFiftyFifty_AndRespectsOverride()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int payloads = 0;
        int empties = 0;
        for (int system = 0; system < 220; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system,
                config);
            foreach (PlanemoInstance item in items)
            {
                if (item.Outcome == PlanemoOutcome.Payload)
                {
                    payloads++;
                }
                else
                {
                    empties++;
                }
            }
        }

        int total = payloads + empties;
        Assert.True(total >= 600, $"Слишком мало объектов для статистики: {total}.");
        double payloadShare = (double)payloads / total;
        Assert.InRange(payloadShare, 0.44, 0.56);

        var alwaysPayload = new PlanetsExtraConfig
        {
            PlanemoOutskirtsChanceBasisPoints = 10000,
            PlanemoInterstellarChanceBasisPoints = 0,
            MaxPlanemosOnOutskirts = 1,
            PayloadChanceBasisPoints = 10000,
        };
        var neverPayload = new PlanetsExtraConfig
        {
            PlanemoOutskirtsChanceBasisPoints = 10000,
            PlanemoInterstellarChanceBasisPoints = 0,
            MaxPlanemosOnOutskirts = 1,
            PayloadChanceBasisPoints = 0,
        };
        Assert.All(
            PlanemoGenerator.GenerateOutskirts(PlanetsExtraTestKit.DefaultWorldSeed, 0, 0, alwaysPayload),
            item => Assert.Equal(PlanemoOutcome.Payload, item.Outcome));
        Assert.All(
            PlanemoGenerator.GenerateOutskirts(PlanetsExtraTestKit.DefaultWorldSeed, 0, 0, neverPayload),
            item => Assert.Equal(PlanemoOutcome.Empty, item.Outcome));
    }

    [Fact]
    public void Generator_PayloadHasLoot_EmptyHasNoLootAndMayAddHazard()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        bool sawAddedHazard = false;
        for (int system = 0; system < 60; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system,
                config);
            foreach (PlanemoInstance item in items)
            {
                PlanemoDefinition definition = PlanemoCatalog.FindPlanemo(item.TypeId)!;
                PlanemoRewardDefinition reward = PlanemoCatalog.FindReward(item.RewardId)!;
                Assert.Equal(definition.Id, item.TypeId);
                Assert.Equal(reward.Id, item.RewardId);
                Assert.Equal(definition.Hazards | reward.AddedHazards, item.Hazards);
                if (reward.AddedHazards != PlanemoHazard.None && item.Outcome == PlanemoOutcome.Empty)
                {
                    sawAddedHazard = true;
                }

                Assert.False(string.IsNullOrWhiteSpace(item.Name));
                Assert.False(string.IsNullOrWhiteSpace(item.Description));
                Assert.False(string.IsNullOrWhiteSpace(item.RewardText));
                Assert.DoesNotContain("{0}", item.RewardText);

                if (item.Outcome == PlanemoOutcome.Payload)
                {
                    Assert.Equal(PlanemoOutcome.Payload, item.Outcome);
                    Assert.True(item.HasPayload);
                    Assert.NotEqual(PlanemoRewardKind.None, item.RewardKind);
                    Assert.True(item.RewardQuantity >= 1);
                    Assert.InRange(item.RewardQuantity, reward.MinQuantity, reward.MaxQuantity);
                    Assert.Equal(reward.Kind, item.RewardKind);
                    Assert.Equal(reward.LootItemId, item.RewardItemId);
                }
                else
                {
                    Assert.False(item.HasPayload);
                    Assert.Equal(PlanemoRewardKind.None, item.RewardKind);
                    Assert.Equal(0, item.RewardQuantity);
                    Assert.Equal(0, item.RewardItemId);
                }
            }
        }

        Assert.True(sawAddedHazard, "Пустышка ни разу не добавила опасность за выборку.");
    }

    [Fact]
    public void Generator_InstanceValues_StayWithinArchetypeRanges()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        for (int system = 0; system < 20; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system,
                config);
            foreach (PlanemoInstance item in items)
            {
                PlanemoDefinition definition = PlanemoCatalog.FindPlanemo(item.TypeId)!;
                Assert.Equal(definition.Biome, item.Biome);
                Assert.Equal(definition.Rarity, item.Rarity);
                Assert.Equal(definition.Atmosphere, item.Atmosphere);
                Assert.Equal(definition.HasResidualHeat, item.HasResidualHeat);
                Assert.Equal(definition.IsLandable, item.IsLandable);
                Assert.InRange(item.RadiusKm, definition.MinRadiusKm, definition.MaxRadiusKm);
                Assert.InRange(item.SurfaceTemperatureKelvin, definition.MinTemperatureKelvin, definition.MaxTemperatureKelvin);
                Assert.InRange(item.SurfaceGravityG, definition.MinGravityG, definition.MaxGravityG);
                Assert.True(item.RadiationMillisievertsPerHour >= 0.0);
                Assert.True(item.GeothermalFluxWattsPerSquareMeter >= 0.0);
                if (item.HasGeothermalZones)
                {
                    Assert.True(item.GeothermalFluxWattsPerSquareMeter > 0.0);
                }

                if (item.Anchor == PlanemoAnchor.InterstellarDrift)
                {
                    Assert.True(definition.AllowsInterstellar);
                }
                else
                {
                    Assert.True(definition.AllowsOutskirts);
                }

                Assert.Equal(item.RadiusKm, item.RadiusAu * DarkSpace.Core.Systems.Orbital.ScaleModelV2.AuKm, 6);
                Assert.Equal(item.SurfaceTemperatureKelvin - 273.15, item.SurfaceTemperatureCelsius, 9);
            }
        }
    }

    [Fact]
    public void Generator_DoesNotRepeatArchetypeWithinSystem()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        for (int system = 0; system < 40; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system,
                config);
            var types = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlanemoInstance item in items)
            {
                Assert.True(types.Add(item.TypeId), $"Повтор архетипа {item.TypeId} в системе {system}.");
            }
        }
    }

    [Fact]
    public void Generator_HasAtmosphereFlagAndUniqueIds()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        var ids = new HashSet<ulong>();
        for (int system = 0; system < 16; system++)
        {
            foreach (PlanemoInstance item in PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                system,
                config))
            {
                Assert.True(ids.Add(item.Id), $"Дублирующийся id планеты-сироты: {item.Id}.");
                Assert.Equal(item.Atmosphere != PlanemoAtmosphereKind.None, item.HasAtmosphere);
                Assert.True(item.RadiusKm > 0.0);
            }
        }

        Assert.NotEmpty(ids);
    }

    [Fact]
    public void Snapshot_DecoratesInstanceAndValidates()
    {
        PlanemoInstance item = FirstPlanemo();
        PlanemoSnapshot snapshot = item.ToSnapshot();
        Assert.False(snapshot.Discovered);
        Assert.Equal(item.Id, snapshot.Id);
        Assert.Equal(item.Name, snapshot.Name);
        Assert.Equal(item.TypeId, snapshot.TypeId);
        Assert.Same(item, snapshot.ToInstance());

        PlanemoSnapshot opened = snapshot.WithDiscovered(true, 500).WithClaimed(true);
        Assert.True(opened.Discovered);
        Assert.True(opened.Claimed);
        Assert.Equal(500, opened.FirstSeenGameSecond);
        // Повторное открытие не перезаписывает время первого обнаружения.
        Assert.Equal(500, opened.WithDiscovered(true, 900).FirstSeenGameSecond);
        Assert.Equal(500, opened.WithDiscovered(false, 900).FirstSeenGameSecond);
        Assert.Equal(0, snapshot.WithDiscovered(true).FirstSeenGameSecond);

        Vector3D pos = opened.PositionAt(50.0);
        Assert.Equal(0.0, opened.DistanceTo(pos, 50.0), 9);
        Assert.True(opened.IsWithinScannerRadius(pos, 50.0, 0.01));
    }

    [Fact]
    public void Generator_ValidatesArguments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanemoGenerator.GenerateSystem(1UL, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanemoGenerator.GenerateSystem(1UL, 256, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanemoGenerator.GenerateSystem(1UL, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PlanemoGenerator.GenerateSystem(1UL, 0, 0, new PlanetsExtraConfig { PlanemoOutskirtsChanceBasisPoints = 10001 }));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PlanemoGenerator.GenerateSystem(1UL, 0, 0, new PlanetsExtraConfig { MaxPlanemosInterstellar = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PlanemoGenerator.GenerateSystem(1UL, 0, 0, new PlanetsExtraConfig { PayloadChanceBasisPoints = 20000 }));
    }

    [Fact]
    public void Config_Clamped_IsIdempotentAndClampsValues()
    {
        var raw = new PlanetsExtraConfig
        {
            PlanemoOutskirtsChanceBasisPoints = 99999,
            PlanemoInterstellarChanceBasisPoints = -5,
            MaxPlanemosOnOutskirts = 500,
            MaxPlanemosInterstellar = -1,
            MaxPlanemosTotalPerSystem = 100,
            StructureChanceBasisPoints = -1,
            MaxStructuresPerBody = 999,
            SettlementChanceBasisPoints = 12345,
            MaxSettlementsPerBody = -2,
            PayloadChanceBasisPoints = 10001,
        };
        PlanetsExtraConfig clamped = raw.Clamped();
        clamped.Validate();
        Assert.Equal(10000, clamped.PlanemoOutskirtsChanceBasisPoints);
        Assert.Equal(0, clamped.PlanemoInterstellarChanceBasisPoints);
        Assert.Equal(PlanetsExtraConfig.MaxSupportedSlots, clamped.MaxPlanemosOnOutskirts);
        Assert.Equal(0, clamped.MaxPlanemosInterstellar);
        Assert.Equal(PlanetsExtraConfig.MaxSupportedSlots, clamped.MaxPlanemosTotalPerSystem);
        Assert.Equal(0, clamped.StructureChanceBasisPoints);
        Assert.Equal(PlanetsExtraConfig.MaxSupportedSlots, clamped.MaxStructuresPerBody);
        Assert.Equal(10000, clamped.SettlementChanceBasisPoints);
        Assert.Equal(0, clamped.MaxSettlementsPerBody);
        Assert.Equal(10000, clamped.PayloadChanceBasisPoints);

        Assert.Equal(clamped.MaxPlanemosOnOutskirts, clamped.Clamped().MaxPlanemosOnOutskirts);
        Assert.Equal(clamped.PayloadChanceBasisPoints, clamped.Clamped().PayloadChanceBasisPoints);
    }

    [Fact]
    public void Seeds_AreDomainSeparatedAndStable()
    {
        ulong root = PlanetsExtraSeeds.Root(PlanetsExtraTestKit.DefaultWorldSeed);
        ulong key = PlanetsExtraSeeds.PackSystem(0, 0);
        ulong a = PlanetsExtraSeeds.For(root, PlanetsExtraDomain.Planemo, key, PlanetsExtraSeeds.PurposePlanemoSpawn, 0);
        ulong b = PlanetsExtraSeeds.For(root, PlanetsExtraDomain.Structure, key, PlanetsExtraSeeds.PurposePlanemoSpawn, 0);
        ulong c = PlanetsExtraSeeds.For(root, PlanetsExtraDomain.Planemo, key, PlanetsExtraSeeds.PurposePlanemoPick, 0);
        Assert.NotEqual(a, b);
        Assert.NotEqual(a, c);
        Assert.Equal(a, PlanetsExtraSeeds.For(root, PlanetsExtraDomain.Planemo, key, PlanetsExtraSeeds.PurposePlanemoSpawn, 0));
        Assert.InRange(PlanetsExtraSeeds.BasisPoints(a), 0, 9999);
        Assert.NotEqual(root, PlanetsExtraSeeds.Root(PlanetsExtraTestKit.DefaultWorldSeed + 1));
    }

    private static PlanemoInstance FirstPlanemo()
    {
        IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            PlanetsExtraTestKit.ForcedConfig());
        Assert.NotEmpty(items);
        return items[0];
    }
}