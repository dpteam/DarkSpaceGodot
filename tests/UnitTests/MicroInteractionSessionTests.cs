using System;
using System.Collections.Generic;
using DarkSpace.Core.Interaction.MicroInteractions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Сессия микро-взаимодействий: выбор одной подсказки по близости, кулдауны, визиты,
/// одноразовые действия, награды, детерминизм и объяснимые отказы.
/// </summary>
public sealed class MicroInteractionSessionTests
{
    private const ulong Seed = 0xDA12C0DEUL;

    [Fact]
    public void Hint_PicksNearestEligibleActionAndIgnoresOtherContext()
    {
        var session = new MicroInteractionSession(Seed);
        var samples = new List<MicroInteractionProximitySample>
        {
            new("station.coffee_vendor", 1.4),
            new("station.plant_water", 0.7),
            new("ship.window_gaze", 0.2),
            new("station.knock_airlock", 9.0),
        };

        MicroInteractionHint? hint = session.Hint(MicroInteractionContext.Station, samples, 10L);

        Assert.NotNull(hint);
        Assert.Equal("station.plant_water", hint!.InteractionId);
        Assert.Equal(MicroInteractionContext.Station, hint.Context);
        Assert.Equal(0.7, hint.DistanceMeters, 6);
        Assert.True(hint.Available);
        Assert.Equal(MicroInteractionHintAvailability.Ready, hint.Availability);
        Assert.False(string.IsNullOrWhiteSpace(hint.FlavorLine));
        Assert.Equal(MicroInteractionText.DefaultKeyHint, hint.KeyHint);
    }

    [Fact]
    public void Hint_TieBreaksByStableCatalogOrder()
    {
        var session = new MicroInteractionSession(Seed);
        var samples = new List<MicroInteractionProximitySample>
        {
            new("station.coffee_vendor", 1.0),
            new("station.knock_airlock", 1.0),
        };

        MicroInteractionHint? hint = session.Hint(MicroInteractionContext.Station, samples, 5L);

        Assert.NotNull(hint);
        Assert.Equal("station.knock_airlock", hint!.InteractionId);
    }

    [Fact]
    public void Hint_ReturnsNullWhenNothingIsInRangeOrInputIsInvalid()
    {
        var session = new MicroInteractionSession(Seed);

        Assert.Null(session.Hint(MicroInteractionContext.Station, null, 0L));
        Assert.Null(session.Hint(MicroInteractionContext.Station, Array.Empty<MicroInteractionProximitySample>(), 0L));
        Assert.Null(session.Hint(MicroInteractionContext.Station, new[]
        {
            new MicroInteractionProximitySample("station.coffee_vendor", 2.5),
            new MicroInteractionProximitySample("station.nope", 0.1),
            new MicroInteractionProximitySample("ship.window_gaze", 0.2),
            new MicroInteractionProximitySample("station.plant_water", double.NaN),
            new MicroInteractionProximitySample("station.light_switch", -1.0),
            new MicroInteractionProximitySample(string.Empty, 0.5),
        }, 0L));
    }

    [Fact]
    public void Hint_ExposesCooldownAndOneShotReasons()
    {
        var session = new MicroInteractionSession(Seed);

        MicroInteractionOutcome first = session.Attempt("station.coffee_vendor", 100L, MicroInteractionContext.Station, 1.0);
        Assert.True(first.Accepted);

        MicroInteractionHint? cooling = session.Hint(
            MicroInteractionContext.Station,
            new[] { new MicroInteractionProximitySample("station.coffee_vendor", 1.0) },
            130L);
        Assert.NotNull(cooling);
        Assert.Equal(MicroInteractionHintAvailability.CoolingDown, cooling!.Availability);
        Assert.Equal(60L, cooling.CooldownRemainingSeconds);
        Assert.Contains("Остывает", MicroInteractionText.AvailabilityLine(cooling), StringComparison.Ordinal);

        MicroInteractionHint? ready = session.Hint(
            MicroInteractionContext.Station,
            new[] { new MicroInteractionProximitySample("station.coffee_vendor", 1.0) },
            190L);
        Assert.NotNull(ready);
        Assert.Equal(MicroInteractionHintAvailability.Ready, ready!.Availability);
        Assert.Equal(0L, ready.CooldownRemainingSeconds);

        MicroInteractionOutcome graffiti = session.Attempt("station.graffiti", 200L, MicroInteractionContext.Station, 1.0);
        Assert.True(graffiti.Accepted);
        MicroInteractionHint? used = session.Hint(
            MicroInteractionContext.Station,
            new[] { new MicroInteractionProximitySample("station.graffiti", 1.0) },
            200L);
        Assert.NotNull(used);
        Assert.Equal(MicroInteractionHintAvailability.AlreadyUsed, used!.Availability);
    }

    [Fact]
    public void Attempt_EnforcesCooldownAndRecovers()
    {
        var session = new MicroInteractionSession(Seed);

        Assert.True(session.Attempt("station.coffee_vendor", 0L, MicroInteractionContext.Station, 1.0).Accepted);

        MicroInteractionOutcome blocked = session.Attempt("station.coffee_vendor", 89L, MicroInteractionContext.Station, 1.0);
        Assert.False(blocked.Accepted);
        Assert.Equal(MicroInteractionDenialReason.Cooldown, blocked.Reason);
        Assert.Equal(1L, blocked.CooldownRemainingSeconds);
        Assert.NotEmpty(blocked.ResultText);

        MicroInteractionOutcome again = session.Attempt("station.coffee_vendor", 90L, MicroInteractionContext.Station, 1.0);
        Assert.True(again.Accepted);
        Assert.Equal(2, session.State.FindEntry("station.coffee_vendor")!.Uses);
    }

    [Fact]
    public void Attempt_OncePerVisitResetsOnlyOnBeginVisit()
    {
        var session = new MicroInteractionSession(Seed);

        Assert.True(session.Attempt("station.knock_airlock", 0L, MicroInteractionContext.Station, 1.0).Accepted);

        MicroInteractionOutcome blocked = session.Attempt("station.knock_airlock", 1L, MicroInteractionContext.Station, 1.0);
        Assert.False(blocked.Accepted);
        Assert.Equal(MicroInteractionDenialReason.UsedThisVisit, blocked.Reason);

        session.BeginVisit(5L);
        Assert.Equal(1, session.VisitIndex);

        MicroInteractionOutcome again = session.Attempt("station.knock_airlock", 6L, MicroInteractionContext.Station, 1.0);
        Assert.True(again.Accepted);
    }

    [Fact]
    public void Attempt_OneShotNeverResets()
    {
        var session = new MicroInteractionSession(Seed);

        Assert.True(session.Attempt("station.graffiti", 0L, MicroInteractionContext.Station, 1.0).Accepted);
        Assert.False(session.Attempt("station.graffiti", 1L, MicroInteractionContext.Station, 1.0).Accepted);

        session.BeginVisit(2L);
        MicroInteractionOutcome blocked = session.Attempt("station.graffiti", 3L, MicroInteractionContext.Station, 1.0);
        Assert.False(blocked.Accepted);
        Assert.Equal(MicroInteractionDenialReason.AlreadyUsed, blocked.Reason);
        Assert.Contains("раз и навсегда", blocked.ResultText, StringComparison.Ordinal);
    }

    [Fact]
    public void Attempt_RejectsInvalidInputContextAndDistanceWithReasons()
    {
        var session = new MicroInteractionSession(Seed);
        int entriesBefore = session.State.Entries.Count;

        AssertDenied(session.Attempt(null, 0L, MicroInteractionContext.Station, 1.0), MicroInteractionDenialReason.InvalidInput);
        AssertDenied(session.Attempt(string.Empty, 0L, MicroInteractionContext.Station, 1.0), MicroInteractionDenialReason.InvalidInput);
        AssertDenied(session.Attempt(new string('x', MicroInteractionLimits.MaxIdLength + 1), 0L, MicroInteractionContext.Station, 1.0), MicroInteractionDenialReason.InvalidInput);
        AssertDenied(session.Attempt("station.nope", 0L, MicroInteractionContext.Station, 1.0), MicroInteractionDenialReason.UnknownInteraction);
        AssertDenied(session.Attempt("station.coffee_vendor", 0L, MicroInteractionContext.Ship, 1.0), MicroInteractionDenialReason.WrongContext);
        AssertDenied(session.Attempt("station.coffee_vendor", 0L, MicroInteractionContext.Station, 2.5), MicroInteractionDenialReason.TooFar);
        AssertDenied(session.Attempt("station.coffee_vendor", 0L, MicroInteractionContext.Station, double.NaN), MicroInteractionDenialReason.InvalidInput);
        AssertDenied(session.Attempt("station.coffee_vendor", 0L, MicroInteractionContext.Station, double.PositiveInfinity), MicroInteractionDenialReason.InvalidInput);
        AssertDenied(session.Attempt("station.coffee_vendor", 0L, MicroInteractionContext.Station, -1.0), MicroInteractionDenialReason.InvalidInput);
        AssertDenied(session.Attempt("station.coffee_vendor", -1L, MicroInteractionContext.Station, 1.0), MicroInteractionDenialReason.InvalidInput);

        Assert.Equal(entriesBefore, session.State.Entries.Count);
    }

    [Fact]
    public void Attempt_AppliesSmallRewardsAsStateData()
    {
        var session = new MicroInteractionSession(Seed);

        Assert.True(session.Attempt("surface.cat", 0L, MicroInteractionContext.Surface, 1.0).Accepted);
        Assert.True(session.Attempt("surface.cat", 61L, MicroInteractionContext.Surface, 1.0).Accepted);

        Assert.Equal(0, session.State.MoodPoints);
        Assert.Single(session.State.SocialFlags);
        Assert.Contains("social:cat-purr", session.State.SocialFlags);
        Assert.Empty(session.State.Collectibles);
        Assert.Equal(MicroRewardKind.Social, session.Attempt("surface.cat", 122L, MicroInteractionContext.Surface, 1.0).Reward.Kind);

        MicroInteractionOutcome coffee = session.Attempt("station.coffee_vendor", 0L, MicroInteractionContext.Station, 1.0);
        Assert.True(coffee.Accepted);
        Assert.Equal(MicroRewardKind.Consumable, coffee.Reward.Kind);
        Assert.Contains("В рюкзак", coffee.RewardLine, StringComparison.Ordinal);
        Assert.Empty(session.State.Collectibles);

        MicroInteractionOutcome graffiti = session.Attempt("station.graffiti", 0L, MicroInteractionContext.Station, 1.0);
        Assert.True(graffiti.Accepted);
        Assert.Equal(MicroRewardKind.Cosmetic, graffiti.Reward.Kind);
        Assert.Contains("cosmetic:sticker-wall-autograph", session.State.Collectibles);

        MicroInteractionOutcome mood = session.Attempt("surface.storm_shelter", 0L, MicroInteractionContext.Surface, 1.0);
        Assert.True(mood.Accepted);
        Assert.Equal(MicroRewardKind.Mood, mood.Reward.Kind);
        Assert.Equal(1, session.State.MoodPoints);
    }

    [Fact]
    public void Attempt_IsDeterministicForSameSeedAndSequence()
    {
        var left = new MicroInteractionSession(Seed);
        var right = new MicroInteractionSession(Seed);

        MicroInteractionHint? leftHint = left.Hint(
            MicroInteractionContext.Station,
            new[] { new MicroInteractionProximitySample("station.light_switch", 1.0) },
            10L);
        MicroInteractionHint? rightHint = right.Hint(
            MicroInteractionContext.Station,
            new[] { new MicroInteractionProximitySample("station.light_switch", 1.0) },
            10L);

        Assert.NotNull(leftHint);
        Assert.NotNull(rightHint);
        Assert.Equal(leftHint!.FlavorLine, rightHint!.FlavorLine);

        MicroInteractionOutcome leftOutcome = left.Attempt("station.light_switch", 10L, MicroInteractionContext.Station, 1.0);
        MicroInteractionOutcome rightOutcome = right.Attempt("station.light_switch", 10L, MicroInteractionContext.Station, 1.0);

        Assert.Equal(leftOutcome, rightOutcome);
        Assert.Equal(
            MicroInteractionState.ToJson(left.CaptureState(10L)),
            MicroInteractionState.ToJson(right.CaptureState(10L)));
    }

    [Fact]
    public void Flavor_ChangesWithSeedButIsStablePerSeed()
    {
        var flavors = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 1UL; seed <= 64UL; seed++)
        {
            var first = new MicroInteractionSession(seed);
            var second = new MicroInteractionSession(seed);
            MicroInteractionHint? hint = first.Hint(
                MicroInteractionContext.Station,
                new[] { new MicroInteractionProximitySample("station.light_switch", 1.0) },
                0L);
            MicroInteractionHint? repeat = second.Hint(
                MicroInteractionContext.Station,
                new[] { new MicroInteractionProximitySample("station.light_switch", 1.0) },
                0L);

            Assert.NotNull(hint);
            Assert.NotNull(repeat);
            Assert.Equal(hint!.FlavorLine, repeat!.FlavorLine);
            flavors.Add(hint.FlavorLine);
        }

        Assert.True(flavors.Count > 1, "разные сиды должны давать разные варианты флейвора");
    }

    [Fact]
    public void VisitIndexAndClockAreMonotonic()
    {
        var session = new MicroInteractionSession(Seed);

        session.BeginVisit(50L);
        session.BeginVisit(40L);
        session.TouchClock(30L);

        Assert.Equal(2, session.VisitIndex);
        Assert.Equal(50L, session.State.ClockSecond);

        MicroInteractionState saved = session.CaptureState(70L);
        Assert.Equal(70L, saved.ClockSecond);
        Assert.Equal(2, saved.VisitIndex);
    }

    [Fact]
    public void ProximityMath_IsDeterministicAndGuarded()
    {
        Assert.Equal(5.0, MicroInteractionProximity.DistanceMeters(0.0, 0.0, 0.0, 3.0, 4.0, 0.0), 9);
        Assert.Equal(0.0, MicroInteractionProximity.DistanceMeters(1.0, 2.0, 3.0, 1.0, 2.0, 3.0), 9);
        Assert.Equal(double.PositiveInfinity, MicroInteractionProximity.DistanceMeters(double.NaN, 0.0, 0.0, 0.0, 0.0, 0.0));
        Assert.Equal(double.PositiveInfinity, MicroInteractionProximity.DistanceMeters(0.0, 0.0, 0.0, double.PositiveInfinity, 0.0, 0.0));

        Assert.True(MicroInteractionProximity.IsWithinRadius(2.0, 2.0));
        Assert.False(MicroInteractionProximity.IsWithinRadius(2.0001, 2.0));
        Assert.False(MicroInteractionProximity.IsWithinRadius(double.NaN, 2.0));
        Assert.False(MicroInteractionProximity.IsWithinRadius(-0.1, 2.0));
        Assert.False(MicroInteractionProximity.IsWithinRadius(1.0, double.NaN));
        Assert.False(MicroInteractionProximity.IsWithinRadius(1.0, 0.0));
    }

    [Fact]
    public void OutcomeText_LinesAreReadyForOverlay()
    {
        var session = new MicroInteractionSession(Seed);
        MicroInteractionOutcome outcome = session.Attempt("station.coffee_vendor", 0L, MicroInteractionContext.Station, 1.0);

        Assert.Equal("СДЕЛАНО · Кофейный автомат", MicroInteractionText.ToastTitle(outcome));
        Assert.False(string.IsNullOrWhiteSpace(outcome.ResultText));
        Assert.Contains("Кофейный автомат", MicroInteractionText.ToastTitle(outcome), StringComparison.Ordinal);

        MicroInteractionOutcome denied = session.Attempt("station.coffee_vendor", 1L, MicroInteractionContext.Station, 1.0);
        Assert.Equal("НЕ ПОЛУЧИЛОСЬ · Кофейный автомат", MicroInteractionText.ToastTitle(denied));
        Assert.Contains("ещё 89 с", denied.ResultText, StringComparison.Ordinal);
    }

    private static void AssertDenied(MicroInteractionOutcome outcome, MicroInteractionDenialReason reason)
    {
        Assert.False(outcome.Accepted);
        Assert.Equal(reason, outcome.Reason);
        Assert.False(string.IsNullOrWhiteSpace(outcome.ResultText));
        Assert.Empty(outcome.RewardLine);
    }
}