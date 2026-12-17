using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.CosmicEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Сохранение космических событий: JSON round-trip, версии, клампы, битые данные,
/// восстановление директора и независимость от культуры.
/// </summary>
public sealed class CosmicEventPersistenceTests
{
    [Fact]
    public void State_RoundTripPreservesFields()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            120L,
            CosmicEventTestKit.DefaultRegion,
            CosmicEventTestKit.DefaultAddress);
        CosmicEventInstance item = director.Plan.Events[0];
        director.Step(item.StartSecond);
        Assert.NotNull(director.Observe(item, director.ClockSecond));
        string json = CosmicEventState.ToJson(director.CaptureSave());
        CosmicEventState restored = CosmicEventState.FromJson(json);
        Assert.Equal(director.WorldSeed, restored.WorldSeed);
        Assert.Equal(director.ClockSecond, restored.ClockSecond);
        Assert.Equal(CosmicEventSeeds.ContentVersion, restored.ContentVersion);
        Assert.Equal(CosmicEventSeeds.RulesetVersion, restored.RulesetVersion);
        Assert.NotNull(restored.Region);
        Assert.NotNull(restored.Region!.Center);
        Assert.True(restored.Region.Center!.TryToAddress(out CosmicEventAddress? center));
        Assert.Equal(director.Region!.Center.CanonicalId, center!.CanonicalId);
        Assert.NotNull(restored.Observer);
        Assert.True(restored.Observer!.TryToAddress(out CosmicEventAddress? observerAddress));
        Assert.Equal(director.Observer!.CanonicalId, observerAddress!.CanonicalId);
        Assert.Equal(director.Log.Count, restored.Log.Count);
        Assert.Equal(director.ObservedTotal, restored.ObservedTotal);
        Assert.Equal(director.PlannedTotal, restored.PlannedTotal);
    }

    [Fact]
    public void State_TryLoadReportsStatuses()
    {
        Assert.Equal(CosmicEventStateLoadStatus.Empty, CosmicEventState.TryLoad(null, out CosmicEventState emptyNull));
        Assert.Equal(0L, emptyNull.ClockSecond);
        Assert.Equal(CosmicEventStateLoadStatus.Empty, CosmicEventState.TryLoad("   ", out _));
        Assert.Equal(CosmicEventStateLoadStatus.Corrupt, CosmicEventState.TryLoad("{", out _));
        Assert.Equal(CosmicEventStateLoadStatus.Corrupt, CosmicEventState.TryLoad("null", out _));

        var valid = new CosmicEventState { ClockSecond = 10L };
        Assert.Equal(
            CosmicEventStateLoadStatus.Ok,
            CosmicEventState.TryLoad(CosmicEventState.ToJson(valid), out CosmicEventState loaded));
        Assert.Equal(10L, loaded.ClockSecond);

        var broken = new CosmicEventState { ClockSecond = -5L, PlannedTotal = -1L };
        Assert.Equal(
            CosmicEventStateLoadStatus.Repaired,
            CosmicEventState.TryLoad(CosmicEventState.ToJson(broken), out CosmicEventState repaired));
        Assert.Equal(0L, repaired.ClockSecond);
        Assert.Equal(0L, repaired.PlannedTotal);
    }

    [Fact]
    public void State_ClampsInvalidFieldsAndDropsBrokenEntries()
    {
        var state = new CosmicEventState
        {
            SchemaVersion = 0,
            ContentVersion = -1,
            RulesetVersion = -2,
            ClockSecond = -100L,
            PlannedTotal = -3L,
            ObservedTotal = -4L,
            Region = new CosmicEventRegionData
            {
                Center = new CosmicEventAddressData { GalaxyIndex = -1 },
                RadiusLy = -5.0,
            },
            Observer = new CosmicEventAddressData { BodyIndex = 3 },
            Log = new List<CosmicEventLogEntryData>
            {
                null!,
                new() { TypeId = string.Empty, Title = string.Empty },
                new()
                {
                    EventId = 1UL,
                    TypeId = "supernova",
                    Title = "Сверхновая",
                    Address = CosmicEventAddressData.FromAddress(CosmicEventTestKit.DefaultAddress),
                    StartSecond = 10L,
                    ObservedSecond = 11L,
                    Channels = CosmicEventObservability.Instruments,
                    DangerLevel = 3,
                    Text = "ok",
                },
                new()
                {
                    EventId = 1UL,
                    TypeId = "supernova",
                    Title = "Сверхновая",
                    Address = CosmicEventAddressData.FromAddress(CosmicEventTestKit.DefaultAddress),
                    StartSecond = 10L,
                    ObservedSecond = 12L,
                    Channels = CosmicEventObservability.Rumors,
                    DangerLevel = 3,
                    Text = "duplicate",
                },
            },
        };
        CosmicEventState clamped = state.Clamped();
        Assert.Equal(CosmicEventState.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.Equal(0, clamped.ContentVersion);
        Assert.Equal(0, clamped.RulesetVersion);
        Assert.Equal(0L, clamped.ClockSecond);
        Assert.Equal(0L, clamped.PlannedTotal);
        Assert.Equal(0L, clamped.ObservedTotal);
        Assert.Null(clamped.Region);
        Assert.Null(clamped.Observer);
        Assert.Single(clamped.Log);
    }

    [Fact]
    public void State_LogIsTrimmedToLimit()
    {
        var state = new CosmicEventState();
        var address = CosmicEventAddressData.FromAddress(CosmicEventTestKit.DefaultAddress);
        for (ulong id = 1UL; id <= 150UL; id++)
        {
            state.Log.Add(new CosmicEventLogEntryData
            {
                EventId = id,
                TypeId = "supernova",
                Title = "Сверхновая",
                Address = address,
                StartSecond = (long)id,
                ObservedSecond = (long)id,
                Channels = CosmicEventObservability.Rumors,
                DangerLevel = 3,
                Text = "entry",
            });
        }

        CosmicEventState clamped = state.Clamped();
        Assert.Equal(CosmicEventState.MaxLogEntries, clamped.Log.Count);
        Assert.Equal(150UL, clamped.Log[clamped.Log.Count - 1].EventId);
        Assert.Equal(23UL, clamped.Log[0].EventId);
    }

    [Fact]
    public void AddressData_RoundTrips()
    {
        CosmicEventAddress original = CosmicEventAddress.Body(0, 1, 2, 3, 4, 5, "S", "B");
        CosmicEventAddressData data = CosmicEventAddressData.FromAddress(original);
        Assert.True(data.TryToAddress(out CosmicEventAddress? restored));
        Assert.NotNull(restored);
        Assert.Equal(original.CanonicalId, restored!.CanonicalId);
        Assert.Equal(original.SystemName, restored.SystemName);
        Assert.Equal(original.BodyName, restored.BodyName);
        Assert.Equal(original.PositionLy, restored.PositionLy);
    }

    [Fact]
    public void RegionData_RejectsInvalidCenter()
    {
        var universe = new CosmicEventRegionData
        {
            Center = CosmicEventAddressData.FromAddress(CosmicEventAddress.Universe()),
            RadiusLy = 10.0,
        };
        Assert.False(universe.TryToRegion(out _));

        var negativeRadius = new CosmicEventRegionData
        {
            Center = CosmicEventAddressData.FromAddress(CosmicEventTestKit.DefaultAddress),
            RadiusLy = -1.0,
        };
        Assert.False(negativeRadius.TryToRegion(out _));

        var valid = new CosmicEventRegionData
        {
            Center = CosmicEventAddressData.FromAddress(CosmicEventTestKit.DefaultAddress),
            RadiusLy = 10.0,
        };
        Assert.True(valid.TryToRegion(out CosmicEventRegion? region));
        Assert.NotNull(region);
    }

    [Fact]
    public void State_JsonIsCultureInvariant()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L,
            CosmicEventTestKit.DefaultRegion,
            CosmicEventTestKit.DefaultAddress);
        string baseline = null!;
        CultureInfo original = CultureInfo.CurrentCulture;
        CultureInfo originalUi = CultureInfo.CurrentUICulture;
        try
        {
            foreach (string cultureName in new[] { "en-US", "ru-RU", "de-DE", "fr-FR" })
            {
                var culture = new CultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                string json = director.WriteState();
                if (baseline == null)
                {
                    baseline = json;
                }
                else
                {
                    Assert.Equal(baseline, json);
                }

                Assert.Contains("\"ClockSecond\"", json, StringComparison.Ordinal);
                CosmicEventState parsed = CosmicEventState.FromJson(json);
                Assert.Equal(director.ClockSecond, parsed.ClockSecond);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }

    [Fact]
    public void State_RejectsBrokenJson()
    {
        Assert.Throws<ArgumentNullException>(() => CosmicEventState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => CosmicEventState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => CosmicEventState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => CosmicEventState.FromJson("{"));
        Assert.Throws<InvalidDataException>(() => CosmicEventState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => CosmicEventState.FromJson("[]"));
    }

    [Fact]
    public void Director_RestoreRejectsBrokenLogEntry()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L);
        CosmicEventState state = director.CaptureSave();
        state.Log.Add(new CosmicEventLogEntryData
        {
            EventId = 999UL,
            TypeId = "supernova",
            Title = "Сверхновая",
            Address = null,
            StartSecond = 1L,
            ObservedSecond = 1L,
            Channels = CosmicEventObservability.Rumors,
            DangerLevel = 1,
            Text = "broken",
        });
        Assert.Throws<InvalidDataException>(() => director.RestoreFromSave(state));
    }

    [Fact]
    public void Director_RestoreRejectsBrokenRegion()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L);
        CosmicEventState state = director.CaptureSave();
        state.Region = new CosmicEventRegionData
        {
            Center = CosmicEventAddressData.FromAddress(CosmicEventAddress.Universe()),
            RadiusLy = 10.0,
        };
        Assert.Throws<InvalidDataException>(() => director.RestoreFromSave(state));
    }

    [Fact]
    public void Director_ReadStateRejectsBrokenJson()
    {
        Assert.Throws<ArgumentNullException>(() => CosmicEventDirector.ReadState(null!));
        Assert.Throws<InvalidDataException>(() => CosmicEventDirector.ReadState("{"));
    }

    [Fact]
    public void Planner_IsCultureInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        CultureInfo originalUi = CultureInfo.CurrentUICulture;
        try
        {
            string? baseline = null;
            foreach (string cultureName in new[] { "en-US", "ru-RU", "tr-TR" })
            {
                var culture = new CultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                CosmicEventPlan plan = CosmicEventPlanner.Plan(
                    CosmicEventTestKit.WorldSeed,
                    new CosmicEventWindow(0L, 3_600L),
                    CosmicEventTestKit.Dense,
                    CosmicEventTestKit.DefaultRegion,
                    CosmicEventTestKit.DefaultAddress);
                string signature = string.Join(
                    ";",
                    plan.Events.Select(item => item.Id.ToString(CultureInfo.InvariantCulture)
                        + ":" + item.Address.CanonicalId));
                if (baseline == null)
                {
                    baseline = signature;
                }
                else
                {
                    Assert.Equal(baseline, signature);
                }
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }
}
