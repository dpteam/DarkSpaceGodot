using System;
using System.Collections.Generic;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты плена, мучений, побега, выкупа, спасения и fail-forward эвакуации.</summary>
public sealed class HorrorCaptivityTests
{
    [Fact]
    public void Capture_RequiresChaseStage()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(31UL, out HorrorDirector director);
        Assert.Throws<InvalidOperationException>(() => director.Capture(encounter));
    }

    [Fact]
    public void Capture_MovesEncounterToCaptivity()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(34UL, out HorrorDirector director);
        director.AdvanceTo(encounter.SpawnedAtSecond + 10000);
        HorrorCaptivity? captivity = director.Capture(encounter);
        Assert.NotNull(captivity);
        Assert.Empty(director.ActiveEncounters);
        Assert.Single(director.Captivities);
        Assert.NotEqual(0UL, captivity!.Id);
        Assert.Equal(encounter.RaceId, captivity.RaceId);
        Assert.Equal(encounter.SiteKey, captivity.SiteKey);
        Assert.False(captivity.Ended);
        Assert.Equal(10, captivity.FearContribution);

        HorrorCaptivityOutcome observed = director.ResolveCaptivity(captivity, HorrorCaptivityAction.Observe);
        Assert.True(captivity.FearContribution > 10);
        Assert.Equal(8, observed.FearAdded);
        Assert.Equal(8, director.Stress);
    }

    [Fact]
    public void Escape_SucceedsOnSomeSeeds_WithInjuries()
    {
        HorrorConfig config = HorrorTestKit.ForcedConfig(escapeBonus: 500);
        int escaped = 0;
        for (ulong seed = 0; seed < 40; seed++)
        {
            HorrorCaptivity captivity = HorrorTestKit.Capture(seed, out HorrorDirector director, config);
            HorrorCaptivityOutcome outcome = director.ResolveCaptivity(captivity, HorrorCaptivityAction.Escape);
            if (outcome.Kind != HorrorCaptivityOutcomeKind.Escaped)
            {
                continue;
            }

            escaped++;
            Assert.True(outcome.Ended);
            Assert.True(captivity.Ended);
            Assert.True((outcome.Injuries & HorrorInjuries.Wounds) != 0);
            Assert.True((outcome.Injuries & HorrorInjuries.FearTrauma) != 0);
            Assert.Empty(director.Captivities);
        }

        Assert.True(escaped > 0, "Хотя бы один побег обязан удаться на тестовом наборе сидов.");
    }

    [Fact]
    public void Escape_FailureKeepsCaptiveWithWounds()
    {
        HorrorConfig config = HorrorTestKit.ForcedConfig();
        bool foundFailure = false;
        for (ulong seed = 0; seed < 40 && !foundFailure; seed++)
        {
            HorrorCaptivity captivity = HorrorTestKit.Capture(seed, out HorrorDirector director, config);
            HorrorCaptivityOutcome outcome = director.ResolveCaptivity(captivity, HorrorCaptivityAction.Escape);
            if (outcome.Kind != HorrorCaptivityOutcomeKind.StillCaptive)
            {
                continue;
            }

            foundFailure = true;
            Assert.False(outcome.Ended);
            Assert.Equal(1, captivity.FailedAttempts);
            Assert.Equal(1, captivity.TormentCount);
            Assert.True((outcome.Injuries & HorrorInjuries.Wounds) != 0);
            Assert.Single(director.Captivities);
        }

        Assert.True(foundFailure, "На тестовом наборе сидов обязан найтись провал побега.");
    }

    [Fact]
    public void Escape_LethalityRequiresFullModeAndFlag()
    {
        HorrorConfig lethal = HorrorTestKit.ForcedConfig(lethal: true);
        int killed = 0;
        for (ulong seed = 0; seed < 120; seed++)
        {
            HorrorCaptivity captivity = HorrorTestKit.Capture(seed, out HorrorDirector director, lethal);
            HorrorCaptivityOutcome outcome = director.ResolveCaptivity(captivity, HorrorCaptivityAction.Escape);
            if (outcome.Kind == HorrorCaptivityOutcomeKind.Killed)
            {
                killed++;
                Assert.True(outcome.IsLethal);
                Assert.True(outcome.Ended);
                Assert.Equal(HorrorEncounterVerdict.Killed, outcome.ToVerdict());
            }
        }

        Assert.True(killed > 0, "При включённой летальности гибель должна быть достижима.");

        HorrorConfig safe = HorrorTestKit.ForcedConfig();
        for (ulong seed = 0; seed < 120; seed++)
        {
            HorrorCaptivity captivity = HorrorTestKit.Capture(seed, out HorrorDirector director, safe);
            HorrorCaptivityOutcome outcome = director.ResolveCaptivity(captivity, HorrorCaptivityAction.Escape);
            Assert.NotEqual(HorrorCaptivityOutcomeKind.Killed, outcome.Kind);
        }
    }

    [Fact]
    public void Evacuate_AlwaysEndsWithLossesAndCannotRepeat()
    {
        HorrorCaptivity captivity = HorrorTestKit.Capture(41UL, out HorrorDirector director);
        HorrorCaptivityOutcome outcome = director.ResolveCaptivity(captivity, HorrorCaptivityAction.Evacuate);
        Assert.True(outcome.Ended);
        Assert.Equal(HorrorCaptivityOutcomeKind.Evacuated, outcome.Kind);
        Assert.True(outcome.LostGearUnits > 0);
        Assert.True(outcome.LostCredits > 0);
        Assert.True((outcome.Injuries & HorrorInjuries.LostGear) != 0);
        Assert.True((outcome.Injuries & HorrorInjuries.LostCredits) != 0);
        Assert.True((outcome.Injuries & HorrorInjuries.Wounds) != 0);
        Assert.Empty(director.Captivities);
        Assert.Throws<InvalidOperationException>(
            () => director.ResolveCaptivity(captivity, HorrorCaptivityAction.Evacuate));
    }

    [Fact]
    public void Ransom_IsRefusedForNonNegotiatingRace()
    {
        HorrorCaptivity captivity = HorrorTestKit.CaptureRace(
            HorrorCatalog.WhisperKinId,
            out HorrorDirector director);
        HorrorCaptivityOutcome outcome = director.ResolveCaptivity(captivity, HorrorCaptivityAction.Ransom);
        Assert.Equal(HorrorCaptivityOutcomeKind.StillCaptive, outcome.Kind);
        Assert.False(outcome.Ended);
        Assert.Equal(0, outcome.LostCredits);
        Assert.Equal(1, captivity.TormentCount);
    }

    [Fact]
    public void Ransom_NegotiatingRaceBothAcceptsAndRefuses()
    {
        HorrorConfig config = HorrorTestKit.ForcedConfig();
        int ransomed = 0;
        int refused = 0;
        for (ulong worldSeed = 0; worldSeed < 400; worldSeed++)
        {
            HorrorEncounter encounter = HorrorTestKit.Spawn(worldSeed, out HorrorDirector director, config);
            if (encounter.RaceId != HorrorCatalog.TallyManId)
            {
                continue;
            }

            director.AdvanceTo(encounter.SpawnedAtSecond + 10000);
            HorrorCaptivity? captivity = director.Capture(encounter);
            Assert.NotNull(captivity);
            HorrorCaptivityOutcome outcome = director.ResolveCaptivity(captivity!, HorrorCaptivityAction.Ransom);
            if (outcome.Kind == HorrorCaptivityOutcomeKind.Ransomed)
            {
                ransomed++;
                Assert.True(outcome.Ended);
                Assert.True(outcome.LostCredits > 0);
            }
            else
            {
                refused++;
                Assert.Equal(HorrorCaptivityOutcomeKind.StillCaptive, outcome.Kind);
            }
        }

        Assert.True(ransomed > 0, "Счётчик иногда берёт выкуп.");
        Assert.True(refused > 0, "Счётчик иногда откладывает торг.");
    }

    [Fact]
    public void Observe_SometimesRevealsWeakness()
    {
        int revealed = 0;
        for (ulong seed = 0; seed < 60; seed++)
        {
            HorrorCaptivity captivity = HorrorTestKit.Capture(seed, out HorrorDirector director);
            HorrorCaptivityOutcome outcome = director.ResolveCaptivity(captivity, HorrorCaptivityAction.Observe);
            if (outcome.WeaknessRevealed)
            {
                revealed++;
            }

            Assert.Equal(HorrorCaptivityOutcomeKind.StillCaptive, outcome.Kind);
        }

        Assert.InRange(revealed, 1, 59);
    }

    [Fact]
    public void OverdueCaptivity_IsEvacuatedFailForward()
    {
        HorrorCaptivity captivity = HorrorTestKit.Capture(51UL, out HorrorDirector director);
        long deadline = captivity.CapturedAtSecond + director.Config.CaptivityMaxSeconds;
        director.AdvanceTo(deadline);
        IReadOnlyList<HorrorCaptivityOutcome> outcomes = director.ResolveOverdueCaptivities();
        Assert.Single(outcomes);
        Assert.Equal(HorrorCaptivityOutcomeKind.Evacuated, outcomes[0].Kind);
        Assert.True(outcomes[0].IsLethal == false);
        Assert.Empty(director.Captivities);
    }

    [Fact]
    public void CaptureAndResolve_RejectForeignObjects()
    {
        HorrorEncounter foreignEncounter = HorrorTestKit.Spawn(32UL, out _);
        HorrorCaptivity foreign = HorrorTestKit.Capture(61UL, out _);
        HorrorDirector other = HorrorDirector.Create(62UL, HorrorTestKit.ForcedConfig());
        Assert.Null(other.Capture(foreignEncounter));
        Assert.Throws<InvalidOperationException>(
            () => other.ResolveCaptivity(foreign, HorrorCaptivityAction.Observe));
    }
}