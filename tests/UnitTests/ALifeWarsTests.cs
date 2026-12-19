using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты опционального слоя звёздных войн A-Life Phase 3a:
/// детерминизм, переходы, новости, беженцы, заказы, сохранение и no-op по умолчанию.
/// </summary>
public sealed class ALifeWarsTests
{
    [Fact]
    public void Wars_DefaultDisabled_IsNoOpAndKeepsPhase0Digest()
    {
        var legacy = new ALifeConfig { Enabled = true };
        var explicitOff = new ALifeConfig
        {
            Enabled = true,
            Wars = new ALifeWarsConfig { Enabled = false },
        };
        Assert.Null(legacy.Wars);
        Assert.True(ALifeConfig.Phase3WarsEnabled.Wars is { Enabled: true });

        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var baseline = ALifeTestKit.CreateEnabled();
        var warsOff = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, explicitOff);
        var explicitNoOp = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, legacy);

        foreach (LivingUniverse universe in new[] { baseline, warsOff, explicitNoOp })
        {
            universe.WakeSystem(a, 0);
            universe.WakeSystem(b, 0);
            for (int day = 1; day <= 30; day++)
            {
                universe.AdvanceTo(day * 300L);
            }

            universe.AdvanceTo(32 * 300L);
        }

        Assert.Equal(baseline.ComputeMetaDigest(), warsOff.ComputeMetaDigest());
        Assert.Equal(baseline.ComputeMetaDigest(), explicitNoOp.ComputeMetaDigest());
        Assert.False(warsOff.WarsEnabled);
        Assert.Empty(warsOff.GetWars());
        Assert.Empty(warsOff.GetAlliances());
        Assert.Empty(warsOff.GetRefugeeFlows());
        Assert.Empty(warsOff.GetBlockades());
        Assert.Empty(warsOff.GetMilitaryOrders());
        Assert.False(warsOff.AreAtWar(FactionType.EmpireOfDawn, FactionType.VoidSyndicate));
        Assert.False(warsOff.AreAllied(FactionType.EmpireOfDawn, FactionType.VoidSyndicate));
        Assert.False(warsOff.IsBlockaded(a));
        Assert.Equal(0, warsOff.GetWarDemandBiasPermille(a, 10));
        Assert.Equal(0, warsOff.GetWarPriceBiasPermille(a, 10));
        Assert.Equal(0, warsOff.GetFactionWarReputationModifier(FactionType.EmpireOfDawn));
        Assert.Null(warsOff.GetWarController(a));
        Assert.Equal(0, warsOff.Metrics.WarSteps);
        Assert.False(warsOff.CaptureWarSnapshot().Enabled);
        Assert.Empty(warsOff.CaptureWarSnapshot().Wars);
    }

    [Fact]
    public void Wars_DefaultPhase3Config_CanDeclareWars()
    {
        var universe = new LivingUniverse(ALifeConfig.Phase3WarsEnabled, ALifeTestKit.WorldSeed);
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);

        universe.AdvanceTo(200 * 300L);

        Assert.True(universe.Metrics.WarsDeclared > 0, "Дефолтная конфигурация Phase 3a должна уметь объявлять войны.");
        Assert.NotEmpty(universe.GetNews(64));
    }

    [Fact]
    public void Wars_ConfigValidation_RejectsInvalidValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ALifeWarsConfig { WarChancePermille = 1001 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ALifeWarsConfig { WarDeclarationRelation = -1001 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ALifeWarsConfig { AllianceRelation = -900, WarDeclarationRelation = -100 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ALifeWarsConfig { MaxActiveWars = 0 }.Validate());
        new ALifeWarsConfig().Validate();
    }

    [Fact]
    public void Wars_DeclareDeterministically_AndPublishNews()
    {
        ALifeConfig config = WarsConfig(LongWar());
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();

        WarScenario first = RunWarScenario(config, a, b, 900);
        WarScenario second = RunWarScenario(config, a, b, 900);

        Assert.Equal(first.Digest, second.Digest);
        Assert.Equal(first.Wars, second.Wars);
        Assert.Equal(first.News, second.News);
        Assert.NotEmpty(first.Wars);
        Assert.NotEmpty(first.News);
        Assert.Contains(first.News, item => item.Contains("|War|war-start|", StringComparison.Ordinal));
        Assert.True(first.WarsDeclared > 0);
        Assert.True(first.WarSteps > 0);
    }

    [Fact]
    public void Wars_Transitions_BlockadeCapturePeace_AndNews()
    {
        ALifeWarsConfig aggressive = LongWar();
        aggressive = Copy(aggressive, durationSeconds: 2 * 300, frontCaptureLead: 1000);
        ALifeConfig config = WarsConfig(aggressive);
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);

        universe.AdvanceTo(300);
        Assert.NotEmpty(universe.GetWars(false));
        Assert.Contains(universe.GetNews(64), item => item.Code == "war-start" && item.Category == NewsCategory.War);

        universe.AdvanceTo(600);
        Assert.True(universe.Metrics.Battles > 0);
        Assert.NotEmpty(universe.GetBlockades());
        Assert.Contains(universe.GetNews(64), item => item.Code == "blockade-start");

        FactionType attacker = universe.GetWars(false)[0].Attacker;
        FactionType defender = universe.GetWars(false)[0].Defender;
        Assert.True(universe.AreAtWar(attacker, defender));
        Assert.True(universe.GetWarRelationModifier(attacker, defender) < 0);

        universe.AdvanceTo(900);
        Assert.Contains(universe.GetWars(true), war => war.Outcome != WarOutcome.Ongoing);
        Assert.Contains(universe.GetNews(64), item => item.Code == "war-end");
        Assert.False(universe.AreAtWar(attacker, defender));
        Assert.True(universe.Metrics.WarsEnded > 0);

        WarScenario repeat = RunWarScenario(config, a, b, 900);
        Assert.Equal(universe.ComputeMetaDigest(), repeat.Digest);
        Assert.Equal(FormatWars(universe.GetWars(true)), repeat.Wars);
    }

    [Fact]
    public void Wars_FrontCapture_ChangesMapControlAndWritesNews()
    {
        ALifeConfig config = WarsConfig(Copy(LongWar(), durationSeconds: 100_000, frontCaptureLead: 1));
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);

        universe.AdvanceTo(600);

        List<WarSnapshot> capturedWars = universe.GetWars(true)
            .Where(war => war.CapturedSystems.Length > 0)
            .ToList();
        Assert.NotEmpty(capturedWars);
        WarSnapshot capturedWar = capturedWars[0];
        SystemKey captured = capturedWar.CapturedSystems[0];
        FactionType? controller = universe.GetWarController(captured);
        Assert.NotNull(controller);
        StationSnapshot snapshot = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(captured));
        Assert.Equal(controller!.Value, snapshot.ControllingFaction);
        Assert.Contains(universe.GetNews(64), item => item.Code == "front-captured" && item.Category == NewsCategory.War);
    }

    [Fact]
    public void Wars_RefugeesMovePopulation_AndRaiseDemand()
    {
        ALifeWarsConfig longWar = Copy(
            LongWar(),
            durationSeconds: 100_000,
            frontCaptureLead: 1000,
            maxRefugeeFlows: 6,
            refugeePerStep: 50);
        ALifeConfig config = WarsConfig(longWar);
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);

        universe.AdvanceTo(900);

        IReadOnlyList<RefugeeFlowSnapshot> flows = universe.GetRefugeeFlows();
        Assert.NotEmpty(flows);
        Assert.Contains(flows, flow => flow.MovedPopulation > 0);
        Assert.Contains(universe.GetNews(64), item => item.Code == "refugee-start" && item.Category == NewsCategory.Refugee);
        Assert.True(universe.Metrics.RefugeesMoved > 0);

        RefugeeFlowSnapshot moved = flows[0];
        Assert.True(universe.GetWarDemandBiasPermille(moved.To, 0) > 0);
    }

    [Fact]
    public void Wars_MilitaryOrdersPricingAndReputation_AreDerivedFromWar()
    {
        ALifeConfig config = WarsConfig(Copy(
            LongWar(),
            durationSeconds: 100_000,
            frontCaptureLead: 1000,
            maxActiveWars: 1));
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);
        universe.AdvanceTo(600);

        IReadOnlyList<WarSnapshot> wars = universe.GetWars(false);
        Assert.NotEmpty(wars);
        WarSnapshot war = wars[0];
        Assert.True(war.FrontSystem.HasValue);
        SystemKey front = war.FrontSystem!.Value;
        Assert.True(universe.GetWarPriceBiasPermille(front, 10) > 0);
        Assert.True(universe.GetWarDemandBiasPermille(front, 10) > 0);
        Assert.True(universe.GetFactionWarReputationModifier(war.Attacker) < 0);
        Assert.True(universe.GetFactionWarReputationModifier(war.Defender) >= 0);

        IReadOnlyList<MilitaryOrder> orders = universe.GetMilitaryOrders(16);
        Assert.NotEmpty(orders);
        Assert.Contains(orders, order => order.Destination == front);
        foreach (MilitaryOrder order in orders)
        {
            Assert.True(order.Volume > 0);
            Assert.True(order.RewardCredits > 0);
            Assert.Contains(order.CommodityId, new[] { 0, 9, 10 });
            Assert.True(order.ExpiresSecond > order.CreatedSecond);
        }
    }

    [Fact]
    public void Wars_AlliancesForm_AndProduceDiplomacyNews()
    {
        ALifeWarsConfig allianceOnly = new()
        {
            Enabled = true,
            WarDeclarationRelation = -1000,
            AllianceRelation = -1000,
            AllianceBreakRelation = FactionState.MinRelation,
            WarDeclarationAggression = 1000,
            MinMilitaryForWar = 1000,
            WarChancePermille = 0,
            AllianceChancePermille = 1000,
            MaxAlliances = 6,
            MaxActiveWars = 1,
        };
        var universe = ALifeTestKit.CreateEnabled(
            ALifeTestKit.WorldSeed,
            new ALifeConfig { Enabled = true, Wars = allianceOnly });
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);

        universe.AdvanceTo(300);

        Assert.NotEmpty(universe.GetAlliances());
        Assert.Contains(universe.GetNews(64), item => item.Code == "alliance-start" && item.Category == NewsCategory.Diplomacy);
        foreach (AllianceSnapshot alliance in universe.GetAlliances())
        {
            Assert.True(universe.AreAllied(alliance.First, alliance.Second));
            Assert.True(universe.GetWarRelationModifier(alliance.First, alliance.Second) > 0);
        }
    }

    [Fact]
    public void Wars_SaveLoad_RoundTrip_PreservesDigestAndContinuesIdentically()
    {
        ALifeConfig config = WarsConfig(Copy(LongWar(), durationSeconds: 100_000, frontCaptureLead: 1000));
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var original = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        original.WakeSystem(a, 0);
        original.WakeSystem(b, 0);
        original.AdvanceTo(900);

        string json = original.WriteState();
        Assert.Contains("\"Wars\"", json, StringComparison.Ordinal);
        LivingUniverse restored = LivingUniverse.ReadState(json, config);

        Assert.Equal(original.ComputeMetaDigest(), restored.ComputeMetaDigest());
        Assert.Equal(FormatWars(original.GetWars(true)), FormatWars(restored.GetWars(true)));
        Assert.Equal(FormatFlows(original.GetRefugeeFlows()), FormatFlows(restored.GetRefugeeFlows()));
        Assert.Equal(FormatAlliances(original.GetAlliances()), FormatAlliances(restored.GetAlliances()));
        Assert.Equal(FormatOrders(original.GetMilitaryOrders()), FormatOrders(restored.GetMilitaryOrders()));
        Assert.Equal(original.WarControllerProbe(), restored.WarControllerProbe());

        original.AdvanceTo(1800);
        restored.AdvanceTo(1800);
        Assert.Equal(original.ComputeMetaDigest(), restored.ComputeMetaDigest());
        Assert.Equal(FormatWars(original.GetWars(true)), FormatWars(restored.GetWars(true)));
    }

    [Fact]
    public void Wars_SaveLoad_RejectsCorruptWarState()
    {
        ALifeConfig config = WarsConfig(LongWar());
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);
        universe.AdvanceTo(900);

        ALifeSaveState save = universe.CaptureSave();
        Assert.NotNull(save.Wars);
        save.Wars!.Wars.Add(new ALifeSaveState.WarSaveData
        {
            WarId = save.Wars.Wars.Count == 0 ? 1 : save.Wars.Wars[0].WarId,
            Attacker = FactionType.EmpireOfDawn,
            Defender = FactionType.EmpireOfDawn,
            Outcome = WarOutcome.Ongoing,
        });
        Assert.Throws<System.IO.InvalidDataException>(() => LivingUniverse.Restore(config, save));

        ALifeSaveState badSchema = universe.CaptureSave();
        badSchema.Wars!.Alliances.Add(new ALifeSaveState.AllianceSaveData
        {
            First = FactionType.EmpireOfDawn,
            Second = FactionType.EmpireOfDawn,
        });
        Assert.Throws<System.IO.InvalidDataException>(() => LivingUniverse.Restore(config, badSchema));
    }

    private static ALifeConfig WarsConfig(ALifeWarsConfig wars)
        => new() { Enabled = true, Wars = wars };

    private static ALifeWarsConfig LongWar() => new()
    {
        Enabled = true,
        WarDeclarationRelation = 1000,
        AllianceRelation = 1000,
        WarDeclarationAggression = 0,
        MinMilitaryForWar = 0,
        WarChancePermille = 1000,
        AllianceChancePermille = 0,
        MaxActiveWars = 6,
        MaxAlliances = 6,
        MaxWarDurationSeconds = 100_000,
        WarCooldownSeconds = 10 * 300,
        WarVictoryScore = 1_000_000,
        WarDecisiveScore = 1_000_000,
        FrontCaptureLead = 1,
        BlockadeIntensityThreshold = 200,
        IntensityStartMin = 180,
        IntensityStartMax = 360,
        IntensityGainPerStep = 400,
        MaxRefugeeFlows = 6,
        RefugeePerStep = 50,
    };

    private static ALifeWarsConfig Copy(
        ALifeWarsConfig source,
        long? durationSeconds = null,
        int? frontCaptureLead = null,
        int? maxRefugeeFlows = null,
        int? refugeePerStep = null,
        int? maxActiveWars = null)
        => new()
        {
            Enabled = source.Enabled,
            WarDeclarationRelation = source.WarDeclarationRelation,
            AllianceRelation = source.AllianceRelation,
            AllianceBreakRelation = source.AllianceBreakRelation,
            WarDeclarationAggression = source.WarDeclarationAggression,
            MinMilitaryForWar = source.MinMilitaryForWar,
            MaxActiveWars = maxActiveWars ?? source.MaxActiveWars,
            MaxAlliances = source.MaxAlliances,
            WarChancePermille = source.WarChancePermille,
            AllianceChancePermille = source.AllianceChancePermille,
            WarVictoryScore = source.WarVictoryScore,
            WarDecisiveScore = source.WarDecisiveScore,
            FrontCaptureLead = frontCaptureLead ?? source.FrontCaptureLead,
            MaxWarDurationSeconds = durationSeconds ?? source.MaxWarDurationSeconds,
            WarCooldownSeconds = source.WarCooldownSeconds,
            WarWearinessPerStep = source.WarWearinessPerStep,
            PeaceWearinessPermille = source.PeaceWearinessPermille,
            IntensityStartMin = source.IntensityStartMin,
            IntensityStartMax = source.IntensityStartMax,
            IntensityGainPerStep = source.IntensityGainPerStep,
            BlockadeIntensityThreshold = source.BlockadeIntensityThreshold,
            BattleScoreStep = source.BattleScoreStep,
            BattleScoreDivisor = source.BattleScoreDivisor,
            BattleNoise = source.BattleNoise,
            AllianceSupportPower = source.AllianceSupportPower,
            MaxRefugeeFlows = maxRefugeeFlows ?? source.MaxRefugeeFlows,
            RefugeePerStep = refugeePerStep ?? source.RefugeePerStep,
            RefugeeHappinessPenalty = source.RefugeeHappinessPenalty,
            MaxWarHistory = source.MaxWarHistory,
            WarNewsImportance = source.WarNewsImportance,
            PeaceNewsImportance = source.PeaceNewsImportance,
            BlockadeNewsImportance = source.BlockadeNewsImportance,
            RefugeeNewsImportance = source.RefugeeNewsImportance,
            MilitaryOrderNewsImportance = source.MilitaryOrderNewsImportance,
            WarRelationPressurePerStep = source.WarRelationPressurePerStep,
            AllianceRelationPressurePerStep = source.AllianceRelationPressurePerStep,
            AggressorReputationPenalty = source.AggressorReputationPenalty,
            DefenderReputationBonus = source.DefenderReputationBonus,
            WarDemandBiasPermille = source.WarDemandBiasPermille,
            RefugeeDemandBiasPermille = source.RefugeeDemandBiasPermille,
            BlockadePriceBiasPermille = source.BlockadePriceBiasPermille,
            WarPriceBiasPermille = source.WarPriceBiasPermille,
            MilitaryOrderBaseVolume = source.MilitaryOrderBaseVolume,
            MilitaryOrderVolumePerIntensity = source.MilitaryOrderVolumePerIntensity,
            MilitaryOrderRewardMarginPermille = source.MilitaryOrderRewardMarginPermille,
            MilitaryOrderLifetimeSeconds = source.MilitaryOrderLifetimeSeconds,
            MaxMilitaryOrders = source.MaxMilitaryOrders,
        };

    private static WarScenario RunWarScenario(ALifeConfig config, SystemKey a, SystemKey b, long target)
    {
        var universe = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);
        universe.AdvanceTo(target);
        var news = new List<string>();
        foreach (WorldNewsItem item in universe.GetNews(64))
        {
            news.Add(ALifeTestKit.FormatNews(item));
        }

        return new WarScenario(
            universe.ComputeMetaDigest(),
            FormatWars(universe.GetWars(true)),
            news,
            universe.Metrics.WarsDeclared,
            universe.Metrics.WarSteps);
    }

    private static List<string> FormatWars(IReadOnlyList<WarSnapshot> wars)
    {
        var list = new List<string>();
        foreach (WarSnapshot war in wars)
        {
            list.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{war.WarId}|{war.Attacker}|{war.Defender}|{war.StartSecond}|{war.Outcome}|{war.EndedSecond}|{war.AttackerScore}|{war.DefenderScore}|{war.IntensityPermille}|{war.Battles}|{war.FrontSystem}|{war.IsBlockaded}|{war.CapturedSystems.Length}|{war.RefugeesMoved}"));
        }

        return list;
    }

    private static List<string> FormatFlows(IReadOnlyList<RefugeeFlowSnapshot> flows)
    {
        var list = new List<string>();
        foreach (RefugeeFlowSnapshot flow in flows)
        {
            list.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{flow.FlowId}|{flow.From}|{flow.To}|{flow.Origin}|{flow.WarId}|{flow.StartSecond}|{flow.MovedPopulation}|{flow.Active}"));
        }

        return list;
    }

    private static List<string> FormatAlliances(IReadOnlyList<AllianceSnapshot> alliances)
    {
        var list = new List<string>();
        foreach (AllianceSnapshot alliance in alliances)
        {
            list.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{alliance.First}|{alliance.Second}|{alliance.SinceSecond}|{alliance.CohesionPermille}"));
        }

        return list;
    }

    private static List<string> FormatOrders(IReadOnlyList<MilitaryOrder> orders)
    {
        var list = new List<string>();
        foreach (MilitaryOrder order in orders)
        {
            list.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{order.OrderId}|{order.Buyer}|{order.Enemy}|{order.Destination}|{order.CommodityId}|{order.Volume}|{order.RewardCredits}|{order.CreatedSecond}|{order.ExpiresSecond}|{order.BlockadeSupply}"));
        }

        return list;
    }

    private sealed record WarScenario(
        string Digest,
        List<string> Wars,
        List<string> News,
        long WarsDeclared,
        long WarSteps);
}

internal static class LivingUniverseWarProbeExtensions
{
    /// <summary>Ключи захваченных систем текущих войн (для сравнения после save/load).</summary>
    public static string WarControllerProbe(this LivingUniverse universe)
    {
        var parts = new List<string>();
        foreach (WarSnapshot war in universe.GetWars(true))
        {
            foreach (SystemKey key in war.CapturedSystems)
            {
                parts.Add($"{key}={universe.GetWarController(key)}");
            }
        }

        parts.Sort(StringComparer.Ordinal);
        return string.Join(";", parts);
    }
}