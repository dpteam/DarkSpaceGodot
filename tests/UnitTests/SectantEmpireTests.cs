using System;
using DarkSpace.Core.Sectants;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты Империи Сектантов: отношения, эскалация, штрафы, союз и уничтожение.</summary>
public sealed class SectantEmpireTests
{
    [Fact]
    public void Create_StartsAtMinusSeventy_AndIgnore()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(0x51A7UL);

        Assert.Equal(-70, empire.Relation);
        Assert.Equal(0, empire.Aggression);
        Assert.Equal(SectantPhase.Ignore, empire.Phase);
        Assert.Equal(SectantOutcomeKind.None, empire.Outcome);
        Assert.False(empire.Eradicated);
        Assert.False(empire.Allied);
        Assert.Equal(0, empire.ActionCount);
    }

    [Fact]
    public void WeaponUse_LowersRelation_AndCircles()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(1UL);

        SectantActionResult result = empire.ApplyAction(SectantActionKind.WeaponUse, second: 10);

        Assert.True(result.Accepted);
        Assert.Equal(-40, result.RelationDelta);
        Assert.Equal(-110, result.Relation);
        Assert.Equal(1, result.Aggression);
        Assert.Equal(SectantPhase.Circle, result.Phase);
        Assert.Contains("автобластер", result.Advice, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(result.Reaction));
        Assert.Equal(10L, empire.CaptureState().LastActionSecond);
    }

    [Fact]
    public void ShipDestroyed_EscalatesToAttack()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(2UL);
        empire.ApplyAction(SectantActionKind.WeaponUse);

        SectantActionResult result = empire.ApplyAction(SectantActionKind.ShipDestroyed);

        Assert.Equal(-210, result.Relation);
        Assert.Equal(3, result.Aggression);
        Assert.Equal(SectantPhase.Attack, result.Phase);
    }

    [Fact]
    public void ArtifactTheft_HasHundredPenalty()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(3UL);

        SectantActionResult result = empire.ApplyAction(SectantActionKind.ArtifactTheft);

        Assert.Equal(-100, result.RelationDelta);
        Assert.Equal(-170, result.Relation);
        Assert.Equal(2, result.Aggression);
        Assert.Equal(SectantPhase.Circle, result.Phase);
    }

    [Fact]
    public void AidAndRespect_RaiseRelation_AndReduceAggression()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(4UL);
        empire.ApplyAction(SectantActionKind.WeaponUse);

        SectantActionResult aid = empire.ApplyAction(SectantActionKind.Aid);
        SectantActionResult respect = empire.ApplyAction(SectantActionKind.Respect);

        Assert.Equal(60, aid.RelationDelta);
        Assert.Equal(0, aid.Aggression);
        Assert.Equal(15, respect.RelationDelta);
        Assert.Equal(-110 + 60 + 15, empire.Relation);
        Assert.Equal(SectantPhase.Ignore, empire.Phase);
    }

    [Fact]
    public void TrespassingAndProbe_AreMinorPenalties()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(5UL);

        SectantActionResult trespass = empire.ApplyAction(SectantActionKind.Trespassing);
        SectantActionResult probe = empire.ApplyAction(SectantActionKind.Probe);

        Assert.Equal(-25, trespass.RelationDelta);
        Assert.Equal(-10, probe.RelationDelta);
        Assert.Equal(-70 - 25 - 10, empire.Relation);
        Assert.Equal(2, empire.Aggression);
        Assert.Equal(SectantPhase.Circle, empire.Phase);
    }

    [Fact]
    public void Relation_ClampsAtBothEnds()
    {
        SectantEmpireSystem hostile = SectantEmpireSystem.Create(6UL);
        for (int i = 0; i < 20; i++)
        {
            hostile.ApplyAction(SectantActionKind.ShipDestroyed);
        }

        Assert.Equal(SectantConfig.MinRelation, hostile.Relation);
        Assert.Equal(SectantPhase.Attack, hostile.Phase);

        SectantEmpireSystem friendly = SectantEmpireSystem.Create(7UL);
        for (int i = 0; i < 20; i++)
        {
            friendly.ApplyAction(SectantActionKind.Aid);
        }

        Assert.Equal(SectantConfig.MaxRelation, friendly.Relation);
        Assert.Equal(0, friendly.Aggression);
        Assert.Equal(SectantPhase.Ignore, friendly.Phase);
    }

    [Fact]
    public void Alliance_RequiresRelationAndZeroAggression()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(8UL);
        Assert.False(empire.TryDeclareAlliance(out _));

        for (int i = 0; i < 5; i++)
        {
            empire.ApplyAction(SectantActionKind.Aid);
        }

        Assert.Equal(230, empire.Relation);
        Assert.False(empire.TryDeclareAlliance(out _));

        empire.ApplyAction(SectantActionKind.Aid);
        Assert.True(empire.TryDeclareAlliance(out _));

        var aggressiveConfig = new SectantConfig { AllianceRelationThreshold = -1000 };
        SectantEmpireSystem aggressive = SectantEmpireSystem.Create(9UL, aggressiveConfig);
        aggressive.ApplyAction(SectantActionKind.WeaponUse);
        Assert.False(aggressive.TryDeclareAlliance(out _));
    }

    [Fact]
    public void Alliance_Succeeds_ReturnsGalacticWarAndBadge()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(10UL);
        for (int i = 0; i < 6; i++)
        {
            empire.ApplyAction(SectantActionKind.Aid);
        }

        bool ok = empire.TryDeclareAlliance(out SectantOutcome outcome);

        Assert.True(ok);
        Assert.Equal(SectantOutcomeKind.Allied, outcome.Kind);
        Assert.Equal(-200, outcome.GalacticRelationDelta);
        Assert.True(outcome.GalacticWar);
        Assert.Equal(SectantEmpireCatalog.AllianceBadgeId, outcome.BadgeId);
        Assert.True(empire.Allied);
        Assert.Equal(SectantOutcomeKind.Allied, empire.Outcome);
        Assert.Equal(SectantEmpireCatalog.AllianceBadgeId, empire.CaptureState().AwardedBadgeId);
        Assert.False(empire.TryEradicate(out _));
    }

    [Fact]
    public void HostileAction_BreaksAlliance()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(11UL);
        for (int i = 0; i < 6; i++)
        {
            empire.ApplyAction(SectantActionKind.Aid);
        }

        Assert.True(empire.TryDeclareAlliance(out _));

        SectantActionResult result = empire.ApplyAction(SectantActionKind.WeaponUse);

        Assert.True(result.BrokeAlliance);
        Assert.False(empire.Allied);
        Assert.Equal(SectantOutcomeKind.None, empire.Outcome);
        Assert.Equal(string.Empty, empire.CaptureState().AwardedBadgeId);
        Assert.Equal(250, empire.Relation);
    }

    [Fact]
    public void Eradicate_Succeeds_AwardsBadgeAndPlusTwoHundred()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(12UL);

        bool ok = empire.TryEradicate(out SectantOutcome outcome);

        Assert.True(ok);
        Assert.Equal(SectantOutcomeKind.Eradicated, outcome.Kind);
        Assert.Equal(200, outcome.GalacticRelationDelta);
        Assert.False(outcome.GalacticWar);
        Assert.Equal(SectantEmpireCatalog.EradicationBadgeId, outcome.BadgeId);
        Assert.True(empire.Eradicated);
        Assert.Equal(SectantOutcomeKind.Eradicated, empire.Outcome);
        Assert.Equal(SectantPhase.Ignore, empire.Phase);
    }

    [Fact]
    public void Eradicate_ThenAllianceFails_AndActionsIgnored()
    {
        SectantEmpireSystem empire = SectantEmpireSystem.Create(13UL);
        Assert.True(empire.TryEradicate(out _));
        int relation = empire.Relation;

        Assert.False(empire.TryDeclareAlliance(out _));
        SectantActionResult result = empire.ApplyAction(SectantActionKind.ShipDestroyed);

        Assert.False(result.Accepted);
        Assert.Equal(0, result.RelationDelta);
        Assert.Equal(relation, empire.Relation);
        Assert.Equal(0, empire.ActionCount);
    }

    [Fact]
    public void PhaseFrom_Thresholds_AndCatalogContent()
    {
        Assert.Equal(SectantPhase.Ignore, SectantState.PhaseFrom(0, 0));
        Assert.Equal(SectantPhase.Circle, SectantState.PhaseFrom(-120, 0));
        Assert.Equal(SectantPhase.Attack, SectantState.PhaseFrom(-250, 0));
        Assert.Equal(SectantPhase.Circle, SectantState.PhaseFrom(0, 1));
        Assert.Equal(SectantPhase.Attack, SectantState.PhaseFrom(0, 3));

        Assert.Equal(4, SectantEmpireCatalog.UniqueShips.Count);
        Assert.Equal(4, SectantEmpireCatalog.UniqueTechnologies.Count);
        Assert.Equal(4, SectantEmpireCatalog.UniqueLoot.Count);
        Assert.False(string.IsNullOrWhiteSpace(SectantEmpireCatalog.WantedHint));
        Assert.False(string.IsNullOrWhiteSpace(SectantEmpireCatalog.ReligionHint));
        Assert.False(string.IsNullOrWhiteSpace(SectantEmpireCatalog.ArchitectHint));
        Assert.Equal("Центр галактики", SectantEmpireCatalog.HomeRegion);
        Assert.Equal("Асимметричные киборги", SectantEmpireCatalog.Appearance);
        Assert.Equal("Бесплодные планеты", SectantEmpireCatalog.SettlementKind);
    }

    [Fact]
    public void Normalize_FixesInconsistentFlags()
    {
        var state = new SectantState
        {
            Relation = 99999,
            Aggression = -5,
            Eradicated = true,
            Allied = true,
            Outcome = SectantOutcomeKind.None,
            AwardedBadgeId = string.Empty,
            ActionCount = -3,
            LastRelationDelta = 9999,
        };

        state.Normalize();

        Assert.Equal(SectantConfig.MaxRelation, state.Relation);
        Assert.Equal(0, state.Aggression);
        Assert.False(state.Allied);
        Assert.Equal(SectantOutcomeKind.Eradicated, state.Outcome);
        Assert.Equal(SectantEmpireCatalog.EradicationBadgeId, state.AwardedBadgeId);
        Assert.Equal(0, state.ActionCount);
        Assert.Equal(SectantConfig.MaxActionDelta, state.LastRelationDelta);
        Assert.Equal(SectantPhase.Ignore, state.Phase);
    }
}