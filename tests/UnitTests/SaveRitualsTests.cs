using DarkSpace.Core.Data.Save;
using DarkSpace.Core.PlayerEditor;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты точек сохранения (крестик/«Атеист», храм, терминал, койка) и «спонтанного» сейва
/// «Архитектор спас»: условия, детерминизм, кулдаун и «раз в смену».
/// </summary>
public sealed class SaveRitualsTests
{
    // ------------------------------------------------------------------ Точки сохранения

    [Fact]
    public void RitualCorner_WithCross_IsChapelRitual()
    {
        SaveSitePlan plan = SaveSitePolicy.ResolveForCross(SaveSiteKind.RitualCorner, PilotCrossCatalog.Orthodox);

        Assert.True(plan.Ritual);
        Assert.Contains(SaveSitePolicy.CrossRitualTitle, plan.Label);
        Assert.Equal(SaveSitePolicy.CrossRitualReason, plan.Reason);
        Assert.Equal(SaveSitePolicy.CrossRitualBanner, plan.Banner);
        Assert.NotEqual(SaveSiteKind.None, plan.Site);
    }

    [Fact]
    public void RitualCorner_Atheist_UsesSecularBlackBox()
    {
        SaveSitePlan plan = SaveSitePolicy.ResolveForCross(SaveSiteKind.RitualCorner, PilotCrossCatalog.Atheist);

        Assert.False(plan.Ritual);
        Assert.Contains(SaveSitePolicy.AtheistRitualTitle, plan.Label);
        Assert.Equal(SaveSitePolicy.AtheistRitualReason, plan.Reason);
        Assert.Contains("атеист", plan.Reason);
        Assert.NotEqual(SaveSitePolicy.CrossRitualReason, plan.Reason);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("мусор")]
    [InlineData(PilotCrossCatalog.Atheist)]
    public void AthleteId_IsTreatedAsNoCross(string? crossId)
    {
        Assert.False(SaveSitePolicy.HasCross(crossId));
        Assert.False(SaveSitePolicy.ResolveForCross(SaveSiteKind.RitualCorner, crossId).Ritual);
    }

    [Theory]
    [InlineData(PilotCrossCatalog.Orthodox)]
    [InlineData(PilotCrossCatalog.OldBeliever)]
    [InlineData(PilotCrossCatalog.Order)]
    [InlineData(PilotCrossCatalog.Architect)]
    [InlineData(PilotCrossCatalog.Amulet)]
    public void AnyCross_OpensRitual(string crossId)
    {
        Assert.True(SaveSitePolicy.HasCross(crossId));
        Assert.True(SaveSitePolicy.ResolveForCross(SaveSiteKind.RitualCorner, crossId).Ritual);
    }

    [Theory]
    [InlineData(SaveSiteKind.SaveTerminal)]
    [InlineData(SaveSiteKind.Bunk)]
    public void TerminalAndBunk_AreIdenticalForCrossAndAtheist(SaveSiteKind site)
    {
        SaveSitePlan withCross = SaveSitePolicy.Resolve(site, hasCross: true);
        SaveSitePlan without = SaveSitePolicy.Resolve(site, hasCross: false);

        Assert.Equal(withCross.Label, without.Label);
        Assert.Equal(withCross.Reason, without.Reason);
        Assert.Equal(withCross.MoodLine, without.MoodLine);
        Assert.False(withCross.Ritual);
        Assert.False(without.Ritual);
    }

    [Fact]
    public void AllSites_AreAvailableForBothVariantsAndNeedSingleInteraction()
    {
        Assert.Equal(1, SaveSitePolicy.InteractionsPerSave);
        Assert.Equal(3, SaveSitePolicy.AllSites.Count);
        foreach (SaveSiteKind site in SaveSitePolicy.AllSites)
        {
            SaveSitePlan cross = SaveSitePolicy.Resolve(site, hasCross: true);
            SaveSitePlan atheist = SaveSitePolicy.Resolve(site, hasCross: false);
            Assert.False(string.IsNullOrWhiteSpace(cross.Label));
            Assert.False(string.IsNullOrWhiteSpace(atheist.Label));
            Assert.False(string.IsNullOrWhiteSpace(cross.Reason));
            Assert.False(string.IsNullOrWhiteSpace(atheist.Reason));
            Assert.False(string.IsNullOrWhiteSpace(cross.MoodLine));
            Assert.False(string.IsNullOrWhiteSpace(atheist.MoodLine));
            Assert.Equal(site, cross.Site);
            Assert.Equal(site, atheist.Site);
        }
    }

    [Fact]
    public void Resolve_UnknownSite_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveSitePolicy.Resolve(SaveSiteKind.None, hasCross: true));
    }

    [Fact]
    public void SiteReasons_AreDistinct_SoSlotListShowsWhereTheSaveWasMade()
    {
        string[] reasons =
        {
            SaveSitePolicy.CrossRitualReason,
            SaveSitePolicy.AtheistRitualReason,
            SaveSitePolicy.TerminalReason,
            SaveSitePolicy.BunkReason,
        };

        Assert.Equal(reasons.Length, reasons.Distinct(StringComparer.Ordinal).Count());
    }

    // ------------------------------------------------------------------ Спонтанный сейв

    private static SpontaneousSaveState State(
        double health = 100.0,
        bool pursuit = false,
        bool combat = false,
        bool outside = false,
        bool landed = false,
        bool dangerousLanding = false,
        double oxygen = 600.0,
        bool runActive = true) => new(runActive, combat, pursuit, health, landed, dangerousLanding, outside, oxygen, 0.0);

    [Fact]
    public void Spontaneous_NoDanger_NoDecision()
    {
        SpontaneousSaveDecision decision = SpontaneousSavePolicy.Evaluate(
            State(), State(), hasCross: true, worldSeed: 7UL, shiftNumber: 1, occasion: 0, simTimeSeconds: 0.0);

        Assert.False(decision.Trigger);
        Assert.Equal(SpontaneousSaveCause.None, decision.Cause);
        Assert.Equal(string.Empty, decision.Reason);
    }

    [Fact]
    public void Spontaneous_DetectsOnsetOfEveryDangerOnlyOnce()
    {
        SpontaneousSaveState calm = State();

        Assert.Equal(SpontaneousSaveCause.Pursuit,
            SpontaneousSavePolicy.DetectCause(calm, State(pursuit: true)));
        Assert.Equal(SpontaneousSaveCause.None,
            SpontaneousSavePolicy.DetectCause(State(pursuit: true), State(pursuit: true, health: 90.0)));
        Assert.Equal(SpontaneousSaveCause.HullCritical,
            SpontaneousSavePolicy.DetectCause(State(health: 60.0), State(health: 30.0)));
        Assert.Equal(SpontaneousSaveCause.DangerousLanding,
            SpontaneousSavePolicy.DetectCause(State(), State(landed: true, dangerousLanding: true)));
        Assert.Equal(SpontaneousSaveCause.ExpeditionDistress,
            SpontaneousSavePolicy.DetectCause(State(), State(outside: true, health: 90.0, oxygen: 40.0)));
        Assert.Equal(SpontaneousSaveCause.Combat,
            SpontaneousSavePolicy.DetectCause(State(), State(combat: true)));
    }

    [Fact]
    public void Spontaneous_DoesNotFireWhenRunIsClosed()
    {
        SpontaneousSaveDecision decision = SpontaneousSavePolicy.Evaluate(
            State(runActive: false), State(runActive: false, pursuit: true),
            hasCross: true, worldSeed: 7UL, shiftNumber: 1, occasion: 0, simTimeSeconds: 10.0);

        Assert.False(decision.Trigger);
        Assert.Equal(SpontaneousSaveCause.None, decision.Cause);
    }

    [Fact]
    public void Spontaneous_RollIsDeterministicForSameInputs()
    {
        bool first = SpontaneousSavePolicy.Roll(42UL, SpontaneousSaveCause.Pursuit, shiftNumber: 2, occasion: 3, chance: 0.5);
        bool second = SpontaneousSavePolicy.Roll(42UL, SpontaneousSaveCause.Pursuit, shiftNumber: 2, occasion: 3, chance: 0.5);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Spontaneous_CrossPilotIsLuckyMoreOftenThanAtheist()
    {
        int crossHits = 0;
        int atheistHits = 0;
        for (int occasion = 0; occasion < 400; occasion++)
        {
            if (SpontaneousSavePolicy.Roll(0xC0FFEEUL, SpontaneousSaveCause.Pursuit, shiftNumber: 1, occasion, SpontaneousSavePolicy.CrossChance))
            {
                crossHits++;
            }

            if (SpontaneousSavePolicy.Roll(0xC0FFEEUL, SpontaneousSaveCause.Pursuit, shiftNumber: 1, occasion, SpontaneousSavePolicy.AtheistChance))
            {
                atheistHits++;
            }
        }

        Assert.True(crossHits > atheistHits, $"крестик {crossHits} должен срабатывать чаще атеиста {atheistHits}");
        Assert.True(crossHits > 0, "у крестика событие не должно быть невозможным");
        Assert.True(atheistHits > 0, "у атеиста событие не должно быть невозможным");
        // 55% против 30% на 400 случаях: разрыв с большим запасом от случайного шума.
        Assert.True(crossHits - atheistHits >= 40, $"разрыв {crossHits - atheistHits} слишком мал для 400 случаев");
    }

    [Fact]
    public void Spontaneous_FiresAtMostOncePerShift()
    {
        SpontaneousSaveState calm = State();
        SpontaneousSaveState danger = State(pursuit: true);

        SpontaneousSaveDecision first = SpontaneousSavePolicy.Evaluate(
            calm, danger, hasCross: true, worldSeed: 123UL, shiftNumber: 3, occasion: 0, simTimeSeconds: 100.0);
        Assert.True(first.Trigger, "первый фронт опасности должен давать милость при этом сиде");
        Assert.Contains(SpontaneousSavePolicy.ReasonPrefix, first.Reason);
        Assert.Contains("погоня", first.Reason);
        Assert.Equal(SpontaneousSavePolicy.GraceMessage, first.Message);
        Assert.Equal(SpontaneousSavePolicy.CrossChance, first.Chance);

        SpontaneousSaveDecision second = SpontaneousSavePolicy.Evaluate(
            calm, danger,
            hasCross: true,
            worldSeed: 123UL,
            shiftNumber: 3,
            occasion: 1,
            simTimeSeconds: 100_000.0,
            lastSavedShiftNumber: 3,
            lastSavedSimTime: 100.0);
        Assert.False(second.Trigger);
        Assert.Equal(SpontaneousSaveCause.Pursuit, second.Cause);
    }

    [Fact]
    public void Spontaneous_RespectsMinimumGapBetweenShifts()
    {
        SpontaneousSaveDecision decision = SpontaneousSavePolicy.Evaluate(
            State(), State(pursuit: true),
            hasCross: true,
            worldSeed: 123UL,
            shiftNumber: 4,
            occasion: 5,
            simTimeSeconds: 200.0,
            lastSavedShiftNumber: 3,
            lastSavedSimTime: 100.0);

        Assert.False(decision.Trigger);
    }

    [Fact]
    public void Spontaneous_DifferentOccasionsProduceDifferentRolls()
    {
        var results = new List<bool>();
        for (int occasion = 0; occasion < 64; occasion++)
        {
            results.Add(SpontaneousSavePolicy.Roll(9UL, SpontaneousSaveCause.HullCritical, shiftNumber: 1, occasion, chance: 0.5));
        }

        Assert.Contains(true, results);
        Assert.Contains(false, results);
    }

    [Fact]
    public void Spontaneous_ChanceIsAlwaysPositive_SoAtheistIsNotPunished()
    {
        Assert.True(SpontaneousSavePolicy.ChanceFor(hasCross: false) > 0.0);
        Assert.True(SpontaneousSavePolicy.ChanceFor(hasCross: true) > SpontaneousSavePolicy.ChanceFor(hasCross: false));
    }

    [Fact]
    public void Spontaneous_ReasonDescribesCause()
    {
        Assert.Equal("погоня", SpontaneousSavePolicy.DescribeCause(SpontaneousSaveCause.Pursuit));
        Assert.Equal("корпус на грани", SpontaneousSavePolicy.DescribeCause(SpontaneousSaveCause.HullCritical));
        Assert.Equal("посадка на опасный мир", SpontaneousSavePolicy.DescribeCause(SpontaneousSaveCause.DangerousLanding));
        Assert.Equal("вылазка на грани", SpontaneousSavePolicy.DescribeCause(SpontaneousSaveCause.ExpeditionDistress));
        Assert.Equal("бой", SpontaneousSavePolicy.DescribeCause(SpontaneousSaveCause.Combat));
    }
}