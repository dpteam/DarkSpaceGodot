using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Secrets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Сохранение секретных систем: JSON round-trip, статусы загрузки, клампы, битые данные,
/// переполнение журнала и независимость от культуры.
/// </summary>
public sealed class SecretSystemPersistenceTests
{
    [Fact]
    public void State_RoundTripPreservesProgress()
    {
        var solar = new SecretAccessState("solar-system");
        solar.RevealCoordinates();
        solar.RecordRumor();
        solar.RecordRumor();
        solar.RecordVisit(1_200L);
        solar.RecordVisit(3_600L);
        solar.TryConsumeEvent("solar-homecoming");
        solar.TryDestroyBody(5);
        solar.TryUnlockAchievement("secret-sol-oh-humanity");

        var state = SecretSystemState.Create(197_457_255UL, 3_700L, new[] { solar });
        string json = SecretSystemState.ToJson(state);
        SecretSystemState restored = SecretSystemState.FromJson(json);

        Assert.Equal(state.WorldSeed, restored.WorldSeed);
        Assert.Equal(state.ClockSecond, restored.ClockSecond);
        Assert.Equal(SecretSystemSeeds.ContentVersion, restored.ContentVersion);
        Assert.Equal(SecretSystemSeeds.RulesetVersion, restored.RulesetVersion);

        SecretAccessState? copy = restored.Find("solar-system");
        Assert.NotNull(copy);
        Assert.True(copy!.CoordinatesKnown);
        Assert.Equal(2, copy.RumorsHeard);
        Assert.Equal(2, copy.VisitCount);
        Assert.Equal(1_200L, copy.FirstVisitSecond);
        Assert.Equal(3_600L, copy.LastVisitSecond);
        Assert.True(copy.IsEventConsumed("solar-homecoming"));
        Assert.Contains(5, copy.DestroyedBodyIndices);
        Assert.True(copy.HasAchievement("secret-sol-oh-humanity"));
        Assert.Equal(SecretAvailability.Altered, copy.Availability);
    }

    [Fact]
    public void TryLoad_ReportsStatuses()
    {
        Assert.Equal(SecretSystemStateLoadStatus.Empty, SecretSystemState.TryLoad(null, out SecretSystemState emptyNull));
        Assert.Equal(0L, emptyNull.ClockSecond);
        Assert.Equal(SecretSystemStateLoadStatus.Empty, SecretSystemState.TryLoad("   ", out _));
        Assert.Equal(SecretSystemStateLoadStatus.Corrupt, SecretSystemState.TryLoad("{", out _));
        Assert.Equal(SecretSystemStateLoadStatus.Corrupt, SecretSystemState.TryLoad("null", out _));

        var valid = new SecretSystemState { ClockSecond = 10L };
        Assert.Equal(
            SecretSystemStateLoadStatus.Ok,
            SecretSystemState.TryLoad(SecretSystemState.ToJson(valid), out SecretSystemState loaded));
        Assert.Equal(10L, loaded.ClockSecond);

        var broken = new SecretSystemState { ClockSecond = -5L };
        Assert.Equal(
            SecretSystemStateLoadStatus.Repaired,
            SecretSystemState.TryLoad(SecretSystemState.ToJson(broken), out SecretSystemState repaired));
        Assert.Equal(0L, repaired.ClockSecond);

        Assert.Throws<ArgumentNullException>(() => SecretSystemState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => SecretSystemState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SecretSystemState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => SecretSystemState.FromJson("["));
    }

    [Fact]
    public void Clamped_DropsBrokenAndDuplicateEntries()
    {
        var state = new SecretSystemState
        {
            Secrets = new List<SecretAccessStateData>
            {
                new() { SecretId = "solar-system", RumorsHeard = 99, VisitCount = -3, LastVisitSecond = -99L },
                new() { SecretId = string.Empty },
                new() { SecretId = "solar-system", RumorsHeard = 1 },
                new() { SecretId = "architect-paradise", Availability = (SecretAvailability)77 },
                new()
                {
                    SecretId = "ghost-fleet",
                    AlteredBodyIndices = new List<int> { -1, 99, 2 },
                    DestroyedBodyIndices = new List<int> { 5 },
                    ConsumedEventIds = new List<string> { "fleet-roll-call", string.Empty },
                    AchievementIds = new List<string> { "secret-fleet-witness" },
                },
                null!,
            },
        };

        SecretSystemState clamped = state.Clamped();
        Assert.Equal(3, clamped.Secrets.Count);
        Assert.Equal(SecretAccessState.MaxRumors, clamped.Secrets[0].RumorsHeard);
        Assert.Equal(0, clamped.Secrets[0].VisitCount);
        Assert.Equal(-1L, clamped.Secrets[0].LastVisitSecond);
        Assert.Equal(SecretAvailability.Available, clamped.Secrets[1].Availability);

        SecretAccessState? fleet = clamped.Find("ghost-fleet");
        Assert.NotNull(fleet);
        Assert.Equal(new[] { 2 }, fleet!.AlteredBodyIndices);
        Assert.Equal(new[] { 5 }, fleet.DestroyedBodyIndices);
        Assert.Single(fleet.ConsumedEventIds);
        Assert.Single(fleet.AchievementIds);
    }

    [Fact]
    public void State_PutFindAndGetOrCreate()
    {
        var state = new SecretSystemState { WorldSeed = 5UL };
        Assert.Null(state.Find("solar-system"));
        Assert.Null(state.Find(null));

        SecretAccessState created = state.GetOrCreate("solar-system");
        Assert.NotNull(created);
        Assert.Equal(0, created.RumorsHeard);

        created.RecordRumor();
        state.Put(created);
        Assert.Equal(1, state.Find("solar-system")!.RumorsHeard);

        created.RecordRumor();
        state.Put(created);
        Assert.Single(state.Secrets);
        Assert.Equal(2, state.Find("solar-system")!.RumorsHeard);
    }

    [Fact]
    public void State_PutRejectsOverflow()
    {
        var state = new SecretSystemState();
        for (int i = 0; i < SecretSystemState.MaxSecrets; i++)
        {
            state.Put(new SecretAccessState("secret-" + i.ToString(CultureInfo.InvariantCulture)));
        }

        Assert.Equal(SecretSystemState.MaxSecrets, state.Secrets.Count);
        Assert.Throws<InvalidOperationException>(() => state.Put(new SecretAccessState("secret-overflow")));
    }

    [Fact]
    public void Data_RejectsEmptyIdentifierAndClampsValues()
    {
        var invalid = new SecretAccessStateData { SecretId = "  " };
        Assert.False(invalid.TryToState(out SecretAccessState? state));
        Assert.Null(state);

        var valid = new SecretAccessStateData
        {
            SecretId = "solar-system",
            RumorsHeard = 50,
            VisitCount = -10,
            FirstVisitSecond = 900L,
            LastVisitSecond = 100L,
        };
        Assert.True(valid.TryToState(out SecretAccessState? restored));
        Assert.NotNull(restored);
        Assert.Equal(SecretAccessState.MaxRumors, restored!.RumorsHeard);
        Assert.Equal(0, restored.VisitCount);
        Assert.Equal(100L, restored.FirstVisitSecond);
        Assert.Equal(900L, restored.LastVisitSecond);
    }

    [Fact]
    public void State_CaptureStatesSkipsBrokenRecords()
    {
        var state = new SecretSystemState
        {
            Secrets = new List<SecretAccessStateData>
            {
                new() { SecretId = string.Empty },
                new() { SecretId = "solar-system" },
                null!,
            },
        };

        IReadOnlyList<SecretAccessState> captured = state.CaptureStates();
        Assert.Single(captured);
        Assert.Equal("solar-system", captured[0].SecretId);
    }

    [Fact]
    public void State_JsonIsCultureInvariant()
    {
        var solar = new SecretAccessState("solar-system");
        solar.RecordVisit(1_234L);
        solar.TryAlterBody(5);
        var state = SecretSystemState.Create(42UL, 1_300L, new[] { solar });
        string before = SecretSystemState.ToJson(state);
        Assert.Equal(before, SecretSystemState.ToJson(state));

        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            Assert.Equal(before, SecretSystemState.ToJson(state));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
