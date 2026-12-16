using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Law;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты способов сброса розыска: вероятности, стоимость, риск, кулдауны и фракционная репутация.</summary>
public sealed class LawResetTests
{
    private sealed class FakeStandings : IFactionStandingSource
    {
        private readonly Dictionary<FactionId, int> _reputation = new();

        public FakeStandings With(FactionId faction, int reputation)
        {
            _reputation[faction] = reputation;
            return this;
        }

        public int GetReputation(FactionId faction, string? actorId = null)
            => _reputation.TryGetValue(faction, out int value) ? value : 0;

        public FactionRelationStance GetRelationStance(FactionId first, FactionId second)
            => first == second ? FactionRelationStance.Allied : FactionRelationStance.Neutral;
    }

    private static WantedConfig AlwaysSucceed() => new()
    {
        BribeChanceBasePermille = 1000,
        BribeChanceLevelPenalty = 0,
        TransponderChanceBasePermille = 1000,
        TransponderChanceLevelPenalty = 0,
        HideoutChanceBasePermille = 1000,
        HideoutChanceLevelPenalty = 0,
        FrontierChanceBasePermille = 1000,
        FrontierChanceLevelPenalty = 0,
    };

    private static WantedConfig AlwaysFail() => new()
    {
        BribeChanceBasePermille = 0,
        BribeChanceLevelPenalty = 0,
        TransponderChanceBasePermille = 0,
        TransponderChanceLevelPenalty = 0,
        HideoutChanceBasePermille = 0,
        HideoutChanceLevelPenalty = 0,
        FrontierChanceBasePermille = 0,
        FrontierChanceLevelPenalty = 0,
    };

    private static WantedIncidentResult Murder(WantedSystem system, long second = 0) => system.ReportIncident(
        new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
        },
        second);

    [Fact]
    public void ResetChances_CostsAndRulesByLevelAndReputation()
    {
        var standings = new FakeStandings().With(FactionId.EmpireOfDawn, 800);
        var system = new WantedSystem(1001UL, standings: standings);
        Murder(system);
        Assert.Equal(3, system.Level);
        Assert.Equal(2250, system.FineDueCredits);

        var ctx = new WantedResetContext { Credits = 10000, InHideout = true, Faction = FactionId.EmpireOfDawn };
        Assert.Equal(620, system.GetResetChance(WantedResetMethod.Bribe, ctx)); // 880 − 3×120 + 100
        Assert.Equal(490, system.GetResetChance(WantedResetMethod.Hideout, ctx)); // 820 − 3×110
        Assert.Equal(550, system.GetResetChance(WantedResetMethod.TransponderSwap, ctx)); // 940 − 3×130
        Assert.Equal(660, system.GetResetChance(WantedResetMethod.FrontierExit, ctx)); // 900 − 3×80
        Assert.Equal(0, system.GetResetChance(WantedResetMethod.Time, ctx));
        Assert.Equal(0, system.GetResetChance(WantedResetMethod.Amnesty, ctx));
        Assert.Equal(0, system.GetResetChance(WantedResetMethod.PrisonSentence, ctx));

        Assert.Equal(4425L, system.GetResetCost(WantedResetMethod.Bribe, ctx)); // 600 + 3×900 + 2250/2
        Assert.Equal(4200L, system.GetResetCost(WantedResetMethod.TransponderSwap, ctx));
        Assert.Equal(2250L, system.GetResetCost(WantedResetMethod.PrisonSentence, ctx));
        Assert.Equal(0L, system.GetResetCost(WantedResetMethod.Hideout, ctx));
        Assert.Equal(0L, system.GetResetCost(WantedResetMethod.FrontierExit, ctx));

        // Низкая репутация ухудшает шанс взятки: 880 − 360 − 100 = 420.
        var hostile = new FakeStandings().With(FactionId.EmpireOfDawn, -800);
        var hostileSystem = new WantedSystem(1001UL, standings: hostile);
        Murder(hostileSystem);
        Assert.Equal(420, hostileSystem.GetResetChance(WantedResetMethod.Bribe, ctx));

        // Уровень 1 повышает шансы и снижает стоимость взятки.
        var low = new WantedSystem(1002UL, standings: standings);
        low.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.UnauthorizedFire,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 2,
        });
        Assert.Equal(1, low.Level);
        Assert.Equal(860, low.GetResetChance(WantedResetMethod.Bribe, ctx)); // 880 − 120 + 100
        Assert.Equal(710, low.GetResetChance(WantedResetMethod.Hideout, ctx)); // 820 − 110
        Assert.Equal(810, low.GetResetChance(WantedResetMethod.TransponderSwap, ctx)); // 940 − 130
        Assert.Equal(820, low.GetResetChance(WantedResetMethod.FrontierExit, ctx)); // 900 − 80

        // Чистый игрок: время уже всё уладило.
        var clean = new WantedSystem(1003UL);
        Assert.Equal(1000, clean.GetResetChance(WantedResetMethod.Time, ctx));
        WantedResetResult timeResult = clean.TryReset(WantedResetMethod.Time, ctx);
        Assert.Equal(WantedResetStatus.Applied, timeResult.Status);
        Assert.Equal(0L, timeResult.HeatAfterMilli);

        // Без репутации/источника шанс взятки на уровне 3: 880 − 360 = 520.
        var neutral = new WantedSystem(1004UL);
        Murder(neutral);
        Assert.Equal(520, neutral.GetResetChance(WantedResetMethod.Bribe, ctx));
    }

    [Fact]
    public void Bribe_AppliedSpendsClearsAndStartsCooldown()
    {
        var system = new WantedSystem(2001UL, AlwaysSucceed());
        Murder(system);
        var ctx = new WantedResetContext { Credits = 5000, Second = 0 };
        WantedResetResult result = system.TryReset(WantedResetMethod.Bribe, ctx);
        Assert.Equal(WantedResetMethod.Bribe, result.Method);
        Assert.Equal(WantedResetStatus.Applied, result.Status);
        Assert.Equal(4425L, result.CostCredits);
        Assert.False(result.RiskTriggered);
        Assert.Equal(3, result.LevelBefore);
        Assert.Equal(0, result.LevelAfter);
        Assert.Equal(98880L, result.HeatBeforeMilli);
        Assert.Equal(0L, result.HeatAfterMilli);
        Assert.Equal(0, system.EvidenceCount);
        Assert.Equal(0, system.FineDueCredits);

        // Повторный розыск в пределах кулдауна: взятку взять не успевают.
        Murder(system, 10);
        Assert.Equal(3, system.Level);
        WantedResetResult cooldown = system.TryReset(WantedResetMethod.Bribe, new WantedResetContext { Credits = 5000, Second = 11 });
        Assert.Equal(WantedResetStatus.Cooldown, cooldown.Status);
        Assert.Equal(0L, cooldown.CostCredits);
        Assert.Equal(98748L, cooldown.HeatAfterMilli); // 98880 − 132 за секунду до попытки
        Assert.Equal(3, cooldown.LevelAfter);

        // Не хватает кредитов.
        var poor = new WantedSystem(2002UL, AlwaysSucceed());
        Murder(poor);
        WantedResetResult noMoney = poor.TryReset(WantedResetMethod.Bribe, new WantedResetContext { Credits = 100 });
        Assert.Equal(WantedResetStatus.NotEnoughCredits, noMoney.Status);
        Assert.Equal(98880L, poor.HeatMilli);

        // Нечего сбрасывать.
        var clean = new WantedSystem(2003UL, AlwaysSucceed());
        WantedResetResult nothing = clean.TryReset(WantedResetMethod.Bribe, new WantedResetContext { Credits = 5000 });
        Assert.Equal(WantedResetStatus.NotEligible, nothing.Status);

        // В столичном мире взятки не берут.
        var core = new WantedSystem(2004UL, AlwaysSucceed());
        Murder(core);
        core.SetJurisdiction(LawJurisdictionKind.CoreWorld);
        WantedResetResult refused = core.TryReset(WantedResetMethod.Bribe, new WantedResetContext { Credits = 50000 });
        Assert.Equal(WantedResetStatus.Rejected, refused.Status);
        Assert.Equal(3, core.Level);
    }

    [Fact]
    public void Bribe_FailureSpendsMoneyAndRaisesWantedForBribery()
    {
        var system = new WantedSystem(2101UL, AlwaysFail());
        Murder(system);
        Assert.Equal(98880L, system.HeatMilli);

        WantedResetResult result = system.TryReset(WantedResetMethod.Bribe, new WantedResetContext { Credits = 10000 });
        Assert.Equal(WantedResetStatus.Failed, result.Status);
        Assert.True(result.RiskTriggered);
        Assert.Equal(4425L, result.CostCredits);
        Assert.Equal(3, result.LevelBefore);
        Assert.Equal(3, result.LevelAfter);
        Assert.Equal(118880L, result.HeatAfterMilli); // +25000 × 0.8 за попытку подкупа
        Assert.Equal(2, system.EvidenceCount);
        WantedEvidence bribeEvidence = system.Evidence.Single(e => e.Reason == WantedReason.BriberyAttempt);
        Assert.Equal(WantedEvidenceKind.Camera, bribeEvidence.Kind);
        Assert.Equal(2250, system.FineDueCredits);
        Assert.Equal(3, system.Level);
    }

    [Fact]
    public void Hideout_RequiresQuietAndHideoutFailureEscalates()
    {
        var success = new WantedSystem(3001UL, AlwaysSucceed());
        Murder(success, 100);
        Assert.Equal(3, success.Level);

        WantedResetResult tooLoud = success.TryReset(
            WantedResetMethod.Hideout,
            new WantedResetContext { InHideout = true, Second = 150 });
        Assert.Equal(WantedResetStatus.Rejected, tooLoud.Status);

        WantedResetResult noHideout = success.TryReset(
            WantedResetMethod.Hideout,
            new WantedResetContext { InHideout = false, Second = 280 });
        Assert.Equal(WantedResetStatus.Rejected, noHideout.Status);
        // 180 с затухания: 98880 − 180×132 = 75120, всё ещё уровень 3.
        Assert.Equal(75120L, success.HeatMilli);
        Assert.Equal(3, success.Level);

        // Третий вызов на 280-й секунде: тишина 180 с соблюдена.
        WantedResetResult applied = success.TryReset(
            WantedResetMethod.Hideout,
            new WantedResetContext { InHideout = true, Second = 280 });
        Assert.Equal(WantedResetStatus.Applied, applied.Status);
        Assert.False(applied.RiskTriggered);
        Assert.Equal(3, applied.LevelBefore);
        Assert.Equal(0, applied.LevelAfter);
        Assert.Equal(0L, applied.HeatAfterMilli);
        Assert.Equal(1000, applied.ChancePermille);
        Assert.True(success.IsHidden);

        var fail = new WantedSystem(3002UL, AlwaysFail());
        Murder(fail, 0);
        Assert.Equal(98880L, fail.HeatMilli);
        WantedResetResult failed = fail.TryReset(
            WantedResetMethod.Hideout,
            new WantedResetContext { InHideout = true, Second = 180 });
        Assert.Equal(WantedResetStatus.Failed, failed.Status);
        Assert.True(failed.RiskTriggered);
        // 98880 − 180×132 = 75120; провал добавляет 75120×180/1000 = 13521, ×0.8 юрисдикции = 10816.
        Assert.Equal(75120L + 10816L, failed.HeatAfterMilli);
        Assert.Equal(3, fail.Level);
        Assert.False(fail.IsHidden);
        WantedEvidence resist = fail.Evidence.Single(e => e.Reason == WantedReason.ResistingArrest);
        Assert.Equal(LawAreaKind.DeepSpace, resist.Area);
    }

    [Fact]
    public void TransponderSwap_ChangesIdGrantsGraceAndHasRisk()
    {
        var success = new WantedSystem(4001UL, AlwaysSucceed());
        success.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.UnauthorizedFire,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 2,
        });
        Assert.Equal(1, success.Level);
        ulong original = success.TransponderId;
        Assert.NotEqual(0UL, original);

        WantedResetResult applied = success.TryReset(
            WantedResetMethod.TransponderSwap,
            new WantedResetContext { Credits = 5000, Second = 0 });
        Assert.Equal(WantedResetStatus.Applied, applied.Status);
        Assert.Equal(4200L, applied.CostCredits);
        Assert.Equal(0L, applied.HeatAfterMilli);
        Assert.NotEqual(original, success.TransponderId);
        WantedResponsePlan plan = success.GetResponsePlan();
        Assert.Equal(900, plan.TransponderGraceRemainingSeconds);
        Assert.False(plan.ScanDue);

        success.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.UnauthorizedFire,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 2,
        }, 1);
        Assert.Equal(1, success.Level);
        WantedResetResult cooldown = success.TryReset(
            WantedResetMethod.TransponderSwap,
            new WantedResetContext { Credits = 99999, Second = 1 });
        Assert.Equal(WantedResetStatus.Cooldown, cooldown.Status);

        var noClean = new WantedSystem(4002UL, AlwaysSucceed());
        Murder(noClean);
        WantedResetResult rejected = noClean.TryReset(
            WantedResetMethod.TransponderSwap,
            new WantedResetContext { Credits = 99999, HasCleanTransponder = false });
        Assert.Equal(WantedResetStatus.Rejected, rejected.Status);

        var poor = new WantedSystem(4003UL, AlwaysSucceed());
        Murder(poor);
        WantedResetResult noMoney = poor.TryReset(
            WantedResetMethod.TransponderSwap,
            new WantedResetContext { Credits = 100 });
        Assert.Equal(WantedResetStatus.NotEnoughCredits, noMoney.Status);

        var fail = new WantedSystem(4004UL, AlwaysFail());
        Murder(fail);
        ulong beforeFail = fail.TransponderId;
        WantedResetResult failed = fail.TryReset(
            WantedResetMethod.TransponderSwap,
            new WantedResetContext { Credits = 5000 });
        Assert.Equal(WantedResetStatus.Failed, failed.Status);
        Assert.True(failed.RiskTriggered);
        Assert.Equal(4200L, failed.CostCredits);
        Assert.Equal(beforeFail, fail.TransponderId);
        Assert.Equal(98880L + 24000L, failed.HeatAfterMilli); // + подделка транспондера (30000 × 0.8)
        Assert.Contains(fail.Evidence, e => e.Reason == WantedReason.TransponderForgery);
        Assert.Equal(3, fail.Level);
    }

    [Fact]
    public void FrontierExit_NeedsFarJurisdictionClearsOrEscalates()
    {
        var success = new WantedSystem(5001UL, AlwaysSucceed());
        Murder(success);
        WantedResetResult wrongTarget = success.TryReset(
            WantedResetMethod.FrontierExit,
            new WantedResetContext { TargetJurisdiction = LawJurisdictionKind.CoreWorld });
        Assert.Equal(WantedResetStatus.Rejected, wrongTarget.Status);
        Assert.Equal(3, success.Level);

        WantedResetResult applied = success.TryReset(
            WantedResetMethod.FrontierExit,
            new WantedResetContext { TargetJurisdiction = LawJurisdictionKind.PirateHaven });
        Assert.Equal(WantedResetStatus.Applied, applied.Status);
        Assert.Equal(0L, applied.CostCredits);
        Assert.Equal(0L, applied.HeatAfterMilli);
        Assert.Equal(0, success.Level);
        Assert.Equal(LawJurisdictionKind.PirateHaven, success.Jurisdiction);
        Assert.True(success.IsHidden);
        Assert.True(success.GetResponsePlan().DockAccess);
        Assert.Equal(1000, applied.ChancePermille); // в этой конфигурации шанс принудительно 1000‰

        var fail = new WantedSystem(5002UL, AlwaysFail());
        Murder(fail);
        WantedResetResult failed = fail.TryReset(
            WantedResetMethod.FrontierExit,
            new WantedResetContext { TargetJurisdiction = LawJurisdictionKind.Frontier });
        Assert.Equal(WantedResetStatus.Failed, failed.Status);
        Assert.True(failed.RiskTriggered);
        Assert.Equal(98880L + 12000L, failed.HeatAfterMilli); // + сопротивление (15000 × 0.8)
        Assert.Contains(fail.Evidence, e => e.Reason == WantedReason.ResistingArrest);
        Assert.Equal(3, fail.Level);
        Assert.Equal(LawJurisdictionKind.Frontier, fail.Jurisdiction);

        // Lawless тоже подходит как цель ухода; CoreWorld/Corporate/Quarantine — нет.
        var lawless = new WantedSystem(5003UL, AlwaysSucceed());
        Murder(lawless);
        Assert.Equal(
            WantedResetStatus.Applied,
            lawless.TryReset(WantedResetMethod.FrontierExit, new WantedResetContext { TargetJurisdiction = LawJurisdictionKind.Lawless }).Status);
        var corporate = new WantedSystem(5004UL, AlwaysSucceed());
        Murder(corporate);
        Assert.Equal(
            WantedResetStatus.Rejected,
            corporate.TryReset(WantedResetMethod.FrontierExit, new WantedResetContext { TargetJurisdiction = LawJurisdictionKind.Corporate }).Status);
    }

    [Fact]
    public void PrisonSentence_PaysFineReleasesAndAddsRecord()
    {
        var system = new WantedSystem(6001UL);
        Murder(system);
        Assert.Equal(3, system.Level);
        Assert.Equal(2250, system.FineDueCredits);

        WantedResetResult notDetained = system.TryReset(
            WantedResetMethod.PrisonSentence,
            new WantedResetContext { Credits = 99999 });
        Assert.Equal(WantedResetStatus.NotEligible, notDetained.Status);

        Assert.Equal(300, system.Arrest());
        Assert.Equal(PrisonStatus.Detained, system.PrisonStatus);

        WantedResetResult noMoney = system.TryReset(
            WantedResetMethod.PrisonSentence,
            new WantedResetContext { Credits = 1000 });
        Assert.Equal(WantedResetStatus.NotEnoughCredits, noMoney.Status);
        Assert.Equal(PrisonStatus.Detained, system.PrisonStatus);

        WantedResetResult applied = system.TryReset(
            WantedResetMethod.PrisonSentence,
            new WantedResetContext { Credits = 3000 });
        Assert.Equal(WantedResetStatus.Applied, applied.Status);
        Assert.Equal(2250L, applied.CostCredits);
        Assert.Equal(0L, applied.HeatAfterMilli);
        Assert.Equal(0, system.Level);
        Assert.Equal(PrisonStatus.Released, system.PrisonStatus);
        Assert.Equal(1, system.PrisonRecords);
        Assert.Equal(0, system.FineDueCredits);

        // Прошлый срок повышает тяжесть новых правонарушений на 100‰.
        WantedIncidentResult again = Murder(system, 10);
        Assert.Equal(108768, again.HeatDeltaMilli); // 60000 × 0.8 × 2.06 × 1.1

        // Сбежавший не может «отсидеть» срок.
        var runner = new WantedSystem(6002UL);
        Murder(runner);
        Assert.Equal(300, runner.Arrest());
        Assert.NotNull(runner.EscapePrison());
        WantedResetResult rejected = runner.TryReset(
            WantedResetMethod.PrisonSentence,
            new WantedResetContext { Credits = 999999 });
        Assert.Equal(WantedResetStatus.Rejected, rejected.Status);
    }

    [Fact]
    public void Amnesty_RequiresReputationAndHasCooldown()
    {
        var standings = new FakeStandings().With(FactionId.EmpireOfDawn, 700);
        var system = new WantedSystem(7001UL, standings: standings);
        Murder(system);
        WantedResetResult noFaction = system.TryReset(WantedResetMethod.Amnesty, new WantedResetContext());
        Assert.Equal(WantedResetStatus.Rejected, noFaction.Status);

        WantedResetResult applied = system.TryReset(
            WantedResetMethod.Amnesty,
            new WantedResetContext { Faction = FactionId.EmpireOfDawn, Second = 0 });
        Assert.Equal(WantedResetStatus.Applied, applied.Status);
        Assert.Equal(0L, applied.CostCredits);
        Assert.Equal(0L, applied.HeatAfterMilli);
        Assert.Equal(0, system.Level);

        Murder(system, 10);
        Assert.Equal(3, system.Level);
        WantedResetResult cooldown = system.TryReset(
            WantedResetMethod.Amnesty,
            new WantedResetContext { Faction = FactionId.EmpireOfDawn, Second = 10 });
        Assert.Equal(WantedResetStatus.Cooldown, cooldown.Status);
        Assert.Equal(98880L, cooldown.HeatAfterMilli);

        var low = new FakeStandings().With(FactionId.EmpireOfDawn, 400);
        var lowSystem = new WantedSystem(7002UL, standings: low);
        Murder(lowSystem);
        WantedResetResult rejected = lowSystem.TryReset(
            WantedResetMethod.Amnesty,
            new WantedResetContext { Faction = FactionId.EmpireOfDawn });
        Assert.Equal(WantedResetStatus.Rejected, rejected.Status);
        Assert.Equal(3, lowSystem.Level);

        var withReputation = new WantedSystem(7003UL, standings: standings);
        Murder(withReputation);
        WantedResetResult appliedWithReputation = withReputation.TryReset(
            WantedResetMethod.Amnesty,
            new WantedResetContext { Faction = FactionId.EmpireOfDawn });
        Assert.Equal(WantedResetStatus.Applied, appliedWithReputation.Status);
        Assert.Equal(0, withReputation.Level);
    }

    [Fact]
    public void TryReset_IsDeterministicAcrossIdenticalSystems()
    {
        var first = new WantedSystem(8001UL, AlwaysSucceed());
        var second = new WantedSystem(8001UL, AlwaysSucceed());
        Murder(first, 0);
        Murder(second, 0);
        var ctx = new WantedResetContext { Credits = 9000, InHideout = true, Second = 280 };
        WantedResetResult a = first.TryReset(WantedResetMethod.Hideout, ctx);
        WantedResetResult b = second.TryReset(WantedResetMethod.Hideout, ctx);
        Assert.Equal(a.Status, b.Status);
        Assert.Equal(a.ChancePermille, b.ChancePermille);
        Assert.Equal(a.CostCredits, b.CostCredits);
        Assert.Equal(a.HeatBeforeMilli, b.HeatBeforeMilli);
        Assert.Equal(a.HeatAfterMilli, b.HeatAfterMilli);
        Assert.Equal(a.LevelAfter, b.LevelAfter);
        Assert.Equal(first.ToJson(), second.ToJson());
    }
}
