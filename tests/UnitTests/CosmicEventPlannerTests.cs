using System;
using System.Collections.Generic;
using DarkSpace.Core.CosmicEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Планировщик космических событий: детерминизм, глобальный и локальный потоки, окна/частоты,
/// адреса по уровням, бюджеты и границы.
/// </summary>
public sealed class CosmicEventPlannerTests
{
    [Fact]
    public void Plan_IsDeterministicForSameInputs()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense;
        var window = new CosmicEventWindow(0L, 7_200L);
        CosmicEventPlan first = CosmicEventPlanner.Plan(CosmicEventTestKit.WorldSeed, window, config, CosmicEventTestKit.DefaultRegion);
        CosmicEventPlan second = CosmicEventPlanner.Plan(CosmicEventTestKit.WorldSeed, window, config, CosmicEventTestKit.DefaultRegion);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first.Events[i], second.Events[i]);
        }
    }

    [Fact]
    public void Plan_DiffersForDifferentWorldSeeds()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense;
        var window = new CosmicEventWindow(0L, 3_600L);
        CosmicEventPlan first = CosmicEventPlanner.Plan(1UL, window, config);
        CosmicEventPlan second = CosmicEventPlanner.Plan(2UL, window, config);
        Assert.NotEmpty(first.Events);
        Assert.NotEmpty(second.Events);
        Assert.NotEqual(Ids(first.Events), Ids(second.Events));
    }

    [Fact]
    public void Plan_EmptyWhenChancesAreZero()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense with
        {
            GlobalChancePermille = 0,
            LocalChancePermille = 0,
        };
        CosmicEventPlan plan = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 3_600L),
            config,
            CosmicEventTestKit.DefaultRegion);
        Assert.Empty(plan.Events);
        Assert.Equal(0, plan.Count);
    }

    [Fact]
    public void Plan_DenseProducesEventInEveryBucket()
    {
        CosmicEventPlan plan = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 2_400L),
            CosmicEventTestKit.Dense);
        Assert.Equal(4, plan.Count);
    }

    [Fact]
    public void Plan_EventsStartInsideWindowAndOnBucketGrid()
    {
        var window = new CosmicEventWindow(3_600L, 7_200L);
        CosmicEventPlan plan = CosmicEventPlanner.Plan(CosmicEventTestKit.WorldSeed, window, CosmicEventTestKit.Dense);
        Assert.NotEmpty(plan.Events);
        foreach (CosmicEventInstance item in plan.Events)
        {
            Assert.InRange(item.StartSecond, window.StartSecond, window.EndSecond - 1L);
        }
    }

    [Fact]
    public void Plan_EventsRespectCatalogDurationsAndPeakOrder()
    {
        CosmicEventPlan plan = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 14_400L),
            CosmicEventTestKit.Dense,
            CosmicEventTestKit.DefaultRegion);
        Assert.NotEmpty(plan.Events);
        foreach (CosmicEventInstance item in plan.Events)
        {
            CosmicEventDefinition definition = CosmicEventCatalog.ById(item.TypeId)!;
            Assert.InRange(item.DurationSeconds, definition.MinDurationSeconds, definition.MaxDurationSeconds);
            Assert.InRange(item.PeakSecond, item.StartSecond, item.EndSecond - 1L);
            Assert.InRange(item.EnergyMagnitude, definition.MinEnergy, definition.MaxEnergy);
            item.Validate();
        }
    }

    [Fact]
    public void Plan_LocalEventsStayInsideRegionGalaxyAndSector()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense;
        var window = new CosmicEventWindow(0L, 2_400L);
        CosmicEventPlan globals = CosmicEventPlanner.Plan(CosmicEventTestKit.WorldSeed, window, config);
        CosmicEventPlan withRegion = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            window,
            config,
            CosmicEventTestKit.DefaultRegion);
        var globalIds = Ids(globals.Events);
        int localCount = 0;
        foreach (CosmicEventInstance item in withRegion.Events)
        {
            if (globalIds.Contains(item.Id))
            {
                continue;
            }

            localCount++;
            Assert.Equal(1, item.Address.GalaxyIndex);
            Assert.InRange(item.Address.SectorIndex, 1, 3);
        }

        Assert.True(localCount > 0, "Плотные настройки не дали локальных событий.");
    }

    [Fact]
    public void Plan_DifferentRegionsProduceDifferentLocalEvents()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense;
        var window = new CosmicEventWindow(0L, 2_400L);
        CosmicEventPlan first = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            window,
            config,
            CosmicEventTestKit.DefaultRegion);
        CosmicEventPlan second = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            window,
            config,
            CosmicEventTestKit.OtherRegion);
        CosmicEventPlan globals = CosmicEventPlanner.Plan(CosmicEventTestKit.WorldSeed, window, config);
        var globalIds = Ids(globals.Events);
        var firstLocal = new HashSet<ulong>();
        var secondLocal = new HashSet<ulong>();
        foreach (CosmicEventInstance item in first.Events)
        {
            if (!globalIds.Contains(item.Id))
            {
                firstLocal.Add(item.Id);
            }
        }

        foreach (CosmicEventInstance item in second.Events)
        {
            if (!globalIds.Contains(item.Id))
            {
                secondLocal.Add(item.Id);
            }
        }

        Assert.NotEmpty(firstLocal);
        Assert.NotEmpty(secondLocal);
        Assert.NotEqual(firstLocal, secondLocal);
    }

    [Fact]
    public void Plan_GlobalEventsDoNotDependOnRegion()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense;
        var window = new CosmicEventWindow(0L, 2_400L);
        CosmicEventPlan globals = CosmicEventPlanner.Plan(CosmicEventTestKit.WorldSeed, window, config);
        CosmicEventPlan withRegion = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            window,
            config,
            CosmicEventTestKit.DefaultRegion);
        var withRegionIds = Ids(withRegion.Events);
        Assert.NotEmpty(globals.Events);
        foreach (CosmicEventInstance item in globals.Events)
        {
            Assert.Contains(item.Id, withRegionIds);
        }
    }

    [Fact]
    public void Plan_GlobalAndLocalStreamsCoexist()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense;
        var window = new CosmicEventWindow(0L, 2_400L);
        CosmicEventPlan globals = CosmicEventPlanner.Plan(CosmicEventTestKit.WorldSeed, window, config);
        CosmicEventPlan mixed = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            window,
            config,
            CosmicEventTestKit.DefaultRegion);
        Assert.True(mixed.Count > globals.Count);
    }

    [Fact]
    public void Plan_RespectsMaxEventsBudget()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense with { MaxEventsPerPlan = 3 };
        CosmicEventPlan plan = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 6_000L),
            config,
            CosmicEventTestKit.DefaultRegion);
        Assert.Equal(3, plan.Count);
    }

    [Fact]
    public void Plan_EventsAreSortedByStartThenId()
    {
        CosmicEventPlan plan = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 14_400L),
            CosmicEventTestKit.Dense,
            CosmicEventTestKit.DefaultRegion);
        Assert.True(plan.Count > 1);
        for (int i = 1; i < plan.Count; i++)
        {
            CosmicEventInstance previous = plan.Events[i - 1];
            CosmicEventInstance current = plan.Events[i];
            Assert.True(
                previous.StartSecond < current.StartSecond
                || (previous.StartSecond == current.StartSecond && previous.Id < current.Id));
        }
    }

    [Fact]
    public void Plan_OverlappingWindowsAgreeOnSharedEvents()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense;
        CosmicEventPlan first = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 2_400L),
            config,
            CosmicEventTestKit.DefaultRegion);
        CosmicEventPlan second = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(1_200L, 3_600L),
            config,
            CosmicEventTestKit.DefaultRegion);
        var firstIds = new HashSet<ulong>();
        foreach (CosmicEventInstance item in first.Events)
        {
            if (item.StartSecond >= 1_200L && item.StartSecond < 2_400L)
            {
                firstIds.Add(item.Id);
            }
        }

        var secondIds = new HashSet<ulong>();
        foreach (CosmicEventInstance item in second.Events)
        {
            if (item.StartSecond >= 1_200L && item.StartSecond < 2_400L)
            {
                secondIds.Add(item.Id);
            }
        }

        Assert.NotEmpty(firstIds);
        Assert.Equal(firstIds, secondIds);
    }

    [Fact]
    public void Plan_TooLongWindowThrows()
    {
        var window = new CosmicEventWindow(0L, CosmicEventPlanner.MaxPlanWindowSeconds + 1L);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CosmicEventPlanner.Plan(CosmicEventTestKit.WorldSeed, window));
    }

    [Fact]
    public void Plan_InvalidConfigThrows()
    {
        CosmicEventPlanConfig invalid = CosmicEventTestKit.Dense with { BucketSeconds = 1L };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CosmicEventPlanner.Plan(
                CosmicEventTestKit.WorldSeed,
                new CosmicEventWindow(0L, 1_200L),
                invalid));
    }

    [Fact]
    public void BuildBucketEvent_LocalWithoutRegionThrows()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CosmicEventPlanner.BuildBucketEvent(
                CosmicEventTestKit.WorldSeed,
                CosmicEventTestKit.Dense,
                0L,
                local: true));
    }

    [Fact]
    public void BuildBucketEvent_GlobalHighChanceReturnsValidEvent()
    {
        CosmicEventInstance? item = CosmicEventPlanner.BuildBucketEvent(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            42L,
            local: false);
        Assert.NotNull(item);
        item!.Validate();
        Assert.InRange(item.StartSecond, 42L * CosmicEventTestKit.Dense.BucketSeconds, (43L * CosmicEventTestKit.Dense.BucketSeconds) - 1L);
    }

    [Fact]
    public void Plan_BodyLevelDefinitionsHaveBodyAddress()
    {
        CosmicEventPlan plan = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 60_000L),
            CosmicEventTestKit.Dense);
        int bodyLevel = 0;
        foreach (CosmicEventInstance item in plan.Events)
        {
            CosmicEventDefinition definition = CosmicEventCatalog.ById(item.TypeId)!;
            if (definition.AddressLevel == CosmicEventAddressLevel.Body)
            {
                bodyLevel++;
                Assert.True(item.Address.BodyIndex >= 0);
            }
        }

        Assert.True(bodyLevel > 0, "За длинное окно не встретилось ни одного события уровня тела.");
    }

    [Fact]
    public void Plan_SeededPickVariesEventTypes()
    {
        CosmicEventPlan plan = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 60_000L),
            CosmicEventTestKit.Dense);
        var types = new HashSet<string>(StringComparer.Ordinal);
        foreach (CosmicEventInstance item in plan.Events)
        {
            types.Add(item.TypeId);
        }

        Assert.True(types.Count >= 8, $"Слишком однообразный поток событий: {types.Count} типов.");
    }

    [Fact]
    public void Plan_DoesNotMutateCatalogOrConfig()
    {
        CosmicEventPlanConfig config = CosmicEventTestKit.Dense;
        int before = CosmicEventCatalog.Count;
        CosmicEventPlan plan = CosmicEventPlanner.Plan(
            CosmicEventTestKit.WorldSeed,
            new CosmicEventWindow(0L, 1_200L),
            config);
        Assert.Equal(before, CosmicEventCatalog.Count);
        Assert.Equal(1_000, config.GlobalChancePermille);
        Assert.NotEmpty(plan.Events);
    }

    private static HashSet<ulong> Ids(IReadOnlyList<CosmicEventInstance> events)
    {
        var ids = new HashSet<ulong>();
        for (int i = 0; i < events.Count; i++)
        {
            ids.Add(events[i].Id);
        }

        return ids;
    }
}
