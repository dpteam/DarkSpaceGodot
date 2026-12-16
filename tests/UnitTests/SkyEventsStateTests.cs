using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.SkyEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Состояние наблюдений за небом: JSON round-trip, восстановление после повреждённых данных,
/// клампы полей, ограничение журнала и дедупликация записей.
/// </summary>
public sealed class SkyEventsStateTests
{
    private const ulong WorldSeed = 0x5B1E7AUL;

    [Fact]
    public void Json_RoundTripsWithoutLoss()
    {
        SkyEventState state = SkyEventState.Create(Context());
        SkyEventPlan plan = SkyEventPlanner.Plan(Context(), new SkyEventWindow(0.0, 4800.0));
        Assert.NotEmpty(plan.Events);
        foreach (SkyEventInstance item in plan.Events)
        {
            state.Record(item);
        }

        string json = SkyEventState.ToJson(state);
        SkyEventState restored = SkyEventState.FromJson(json);

        Assert.Equal(SkyEventState.ToJson(restored), json);
        Assert.Equal(state.ObservedCount, restored.ObservedCount);
        Assert.Equal(state.Journal.Count, restored.Journal.Count);
        Assert.Equal(state.WorldSeed, restored.WorldSeed);
        Assert.Equal(state.PlanetSeed, restored.PlanetSeed);
        Assert.Equal(state.LastObservedTypeId, restored.LastObservedTypeId);
        Assert.Equal(state.Journal[0].EventId, restored.Journal[0].EventId);

        // Повторная сериализация стабильна (инвариантная культура, без плавающей точки в тексте).
        Assert.Equal(json, SkyEventState.ToJson(SkyEventState.FromJson(json)));
    }

    [Fact]
    public void Record_IsIdempotentAndCountsObservations()
    {
        SkyEventState state = SkyEventState.Create(Context());
        SkyEventInstance item = SkyEventPlanner.Plan(Context(), new SkyEventWindow(0.0, 600.0)).Events[0];

        Assert.True(state.Record(item));
        Assert.False(state.Record(item));
        Assert.Equal(1L, state.ObservedCount);
        Assert.Single(state.Journal);
        Assert.Equal(item.StartSeconds, state.LastObservedSecond);
        Assert.Equal(item.TypeId, state.LastObservedTypeId);

        state.ClearJournal();
        Assert.Empty(state.Journal);
        Assert.Equal(0L, state.ObservedCount);
        Assert.Equal(string.Empty, state.LastObservedTypeId);
    }

    [Fact]
    public void Journal_IsCappedAndKeepsNewestEntries()
    {
        SkyEventState state = SkyEventState.Create(Context());
        SkyEventPlan plan = SkyEventPlanner.Plan(Context(), new SkyEventWindow(0.0, 60000.0));
        Assert.True(plan.Count > SkyEventState.MaxJournalEntries);
        foreach (SkyEventInstance item in plan.Events)
        {
            state.Record(item);
        }

        Assert.Equal(SkyEventState.MaxJournalEntries, state.Journal.Count);
        Assert.Equal(plan.Events[plan.Count - 1].StartSeconds, state.Journal[^1].Second);
    }

    [Fact]
    public void TryLoad_HandlesEmptyAndCorruptPayloads()
    {
        Assert.Equal(SkyEventStateLoadStatus.Empty, SkyEventState.TryLoad(null, out SkyEventState empty));
        Assert.Equal(0L, empty.ObservedCount);
        Assert.Equal(SkyEventStateLoadStatus.Empty, SkyEventState.TryLoad("   ", out _));
        Assert.Equal(SkyEventStateLoadStatus.Corrupt, SkyEventState.TryLoad("{ это не json", out SkyEventState broken));
        Assert.Equal(0L, broken.ObservedCount);
        Assert.Equal(SkyEventStateLoadStatus.Corrupt, SkyEventState.TryLoad("[1,2,3]", out _));
        Assert.Equal(SkyEventStateLoadStatus.Corrupt, SkyEventState.TryLoad("null", out _));
        Assert.Equal(SkyEventStateLoadStatus.Ok, SkyEventState.TryLoad(SkyEventState.ToJson(new SkyEventState()), out _));
        Assert.Throws<InvalidDataException>(() => SkyEventState.FromJson(string.Empty));
        Assert.Throws<ArgumentNullException>(() => SkyEventState.FromJson(null!));
    }

    [Fact]
    public void Clamped_RepairsBrokenFieldsAndDropsBadEntries()
    {
        var state = new SkyEventState
        {
            SchemaVersion = 99,
            ContentVersion = -5,
            RulesetVersion = -1,
            GalaxyIndex = 9999,
            SystemIndex = -3,
            BodyIndex = -42,
            ObservedCount = -7,
            LastObservedSecond = double.NaN,
            LastObservedTypeId = new string('я', 400),
            Journal = new List<SkyEventState.JournalEntryData>
            {
                new() { EventId = 1, TypeId = "meteor-shower", Title = "Метеорный поток", Second = 10.0, AzimuthDeg = -30.0, AltitudeDeg = 400.0, DangerLevel = 9 },
                new() { EventId = 1, TypeId = "meteor-shower", Title = "Дубль", Second = 11.0 },
                null!,
                new() { EventId = 2, TypeId = " ", Second = 20.0 },
                new() { EventId = 3, TypeId = "aurora", Title = "Сияние", Second = double.PositiveInfinity },
                new() { EventId = 4, TypeId = "eclipse", Title = "Затмение", Second = 40.0, AzimuthDeg = 730.0, AltitudeDeg = -5.0, DangerLevel = -2 },
            },
        };

        SkyEventStateLoadStatus status = SkyEventState.TryLoad(SkyEventState.ToJson(state), out SkyEventState clamped);

        Assert.Equal(SkyEventStateLoadStatus.Repaired, status);
        Assert.Equal(SkyEventState.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.Equal(0, clamped.ContentVersion);
        Assert.Equal(0, clamped.RulesetVersion);
        Assert.Equal(255, clamped.GalaxyIndex);
        Assert.Equal(0, clamped.SystemIndex);
        Assert.Equal(-1, clamped.BodyIndex);
        Assert.Equal(0L, clamped.ObservedCount);
        Assert.Equal(0.0, clamped.LastObservedSecond);
        Assert.Equal(SkyEventState.MaxTextLength, clamped.LastObservedTypeId.Length);
        Assert.Equal(2, clamped.Journal.Count);
        Assert.Equal(1UL, clamped.Journal[0].EventId);
        Assert.Equal(10.0, clamped.Journal[0].Second);
        Assert.Equal(330.0, clamped.Journal[0].AzimuthDeg, 6);
        Assert.Equal(90.0, clamped.Journal[0].AltitudeDeg, 6);
        Assert.Equal(3, clamped.Journal[0].DangerLevel);
        Assert.Equal(4UL, clamped.Journal[1].EventId);
        Assert.Equal(10.0, clamped.Journal[1].AzimuthDeg, 6);
        Assert.Equal(0.0, clamped.Journal[1].AltitudeDeg, 6);
        Assert.Equal(0, clamped.Journal[1].DangerLevel);
    }

    [Fact]
    public void State_Create_CopiesContextIdentity()
    {
        SkyEventState state = SkyEventState.Create(Context());
        Assert.Equal(WorldSeed, state.WorldSeed);
        Assert.Equal(0, state.GalaxyIndex);
        Assert.Equal(3, state.SystemIndex);
        Assert.Equal(1, state.BodyIndex);
        Assert.Equal(0x9E3779B9UL, state.PlanetSeed);
        Assert.Equal(SkyEventSeeds.ContentVersion, state.ContentVersion);
        Assert.Equal(SkyEventSeeds.RulesetVersion, state.RulesetVersion);
        Assert.Empty(state.Journal);
        Assert.Throws<ArgumentNullException>(() => SkyEventState.Create(null!));
    }

    [Fact]
    public void State_DoesNotDependOnSnapshotOrClock()
    {
        // Состояние — чистый JSON: часы/снимок в него не попадают, только игровые секунды событий.
        SkyEventState state = SkyEventState.Create(Context());
        state.Record(SkyEventPlanner.Plan(Context(), new SkyEventWindow(0.0, 600.0)).Events[0]);
        string json = SkyEventState.ToJson(state);

        Assert.DoesNotContain("Now", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Tick", json, StringComparison.Ordinal);
        Assert.DoesNotContain("SimulationSnapshot", json, StringComparison.Ordinal);
    }

    private static SkyEventPlanetContext Context() => new()
    {
        WorldSeed = WorldSeed,
        GalaxyIndex = 0,
        SystemIndex = 3,
        BodyIndex = 1,
        PlanetSeed = 0x9E3779B9UL,
        PlanetType = PlanetType.Ice,
        StarClass = SpectralClass.G,
        Site = SkyEventSite.Ground,
        Daylight01 = 0.2,
        HasStation = true,
        HasAsteroidBelt = true,
        HasSurfaceLiquid = true,
        GravityG = 1.0,
    };
}