using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.SkyEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Планировщик событий неба: детерминизм, зависимость от сида, окна/частоты, условия по биомам
/// и месту наблюдения, границы полей события.
/// </summary>
public sealed class SkyEventsPlannerTests
{
    private const ulong WorldSeed = 0x5B1E7AUL; // "SKY"

    [Fact]
    public void Plan_IsDeterministicForSameContextAndWindow()
    {
        SkyEventPlanetContext context = Ground(PlanetType.Desert, daylight: 0.2);
        var window = new SkyEventWindow(0.0, 1920.0);
        SkyEventPlan first = SkyEventPlanner.Plan(context, window);
        SkyEventPlan second = SkyEventPlanner.Plan(context, window);

        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first.Events[i], second.Events[i]);
        }

        // Два одинаковых контекста дают одинаковую подпись и расписание.
        Assert.Equal(context.Signature, Ground(PlanetType.Desert, daylight: 0.2).Signature);
    }

    [Fact]
    public void Plan_DiffersForDifferentWorldSeeds()
    {
        var window = new SkyEventWindow(0.0, 3840.0);
        SkyEventPlan first = SkyEventPlanner.Plan(Ground(PlanetType.Desert, worldSeed: 1UL), window);
        SkyEventPlan second = SkyEventPlanner.Plan(Ground(PlanetType.Desert, worldSeed: 2UL), window);

        Assert.NotEmpty(first.Events);
        Assert.NotEmpty(second.Events);
        var firstIds = new HashSet<ulong>();
        foreach (SkyEventInstance item in first.Events)
        {
            firstIds.Add(item.Id);
        }

        bool differs = false;
        foreach (SkyEventInstance item in second.Events)
        {
            differs |= !firstIds.Contains(item.Id);
        }

        Assert.True(differs, "Разные мировые сиды дали одинаковое расписание неба.");

        SkyEventPlan planetA = SkyEventPlanner.Plan(Ground(PlanetType.Desert, planetSeed: 11UL), window);
        SkyEventPlan planetB = SkyEventPlanner.Plan(Ground(PlanetType.Desert, planetSeed: 12UL), window);
        var planetAIds = new HashSet<ulong>();
        foreach (SkyEventInstance item in planetA.Events)
        {
            planetAIds.Add(item.Id);
        }

        bool planetDiffers = false;
        foreach (SkyEventInstance item in planetB.Events)
        {
            planetDiffers |= !planetAIds.Contains(item.Id);
        }

        Assert.True(planetDiffers, "Разные планеты дали одинаковое расписание неба.");
    }

    [Fact]
    public void Plan_OverlappingWindowsAgreeOnSharedSlots()
    {
        SkyEventPlanetContext context = Ground(PlanetType.Desert, daylight: 0.2);
        SkyEventPlan wide = SkyEventPlanner.Plan(context, new SkyEventWindow(0.0, 4800.0));
        SkyEventPlan shifted = SkyEventPlanner.Plan(context, new SkyEventWindow(480.0, 5280.0));

        const double overlapStart = 480.0;
        const double overlapEnd = 4800.0;
        var wideIds = new HashSet<ulong>();
        foreach (SkyEventInstance item in wide.Events)
        {
            if (item.StartSeconds >= overlapStart)
            {
                wideIds.Add(item.Id);
            }
        }

        int compared = 0;
        foreach (SkyEventInstance item in shifted.Events)
        {
            if (item.StartSeconds >= overlapEnd)
            {
                continue;
            }

            Assert.Contains(item.Id, wideIds);
            compared++;
        }

        Assert.True(compared > 0, "Окна не пересеклись событиями — тест не проверил инвариант.");
        Assert.Equal(wideIds.Count, compared);
    }

    [Fact]
    public void Plan_EventsStayInsideOneSlotAndRespectDefinitionBounds()
    {
        SkyEventPlanConfig config = SkyEventPlanConfig.Default;
        SkyEventPlanetContext context = Ground(PlanetType.Ice, daylight: 0.2, station: true, belt: true, liquid: true);
        SkyEventPlan plan = SkyEventPlanner.Plan(context, new SkyEventWindow(0.0, 9600.0));

        Assert.True(plan.Count > 0);
        var slots = new HashSet<long>();
        double previousEnd = double.NegativeInfinity;
        foreach (SkyEventInstance item in plan.Events)
        {
            SkyEventDefinition definition = SkyEventCatalog.ById(item.TypeId)!;
            double slotStart = Math.Floor(item.StartSeconds / config.SlotSeconds) * config.SlotSeconds;
            Assert.Equal(config.SlotIndexAt(item.StartSeconds), config.SlotIndexAt(Math.BitDecrement(item.EndSeconds)));
            Assert.True(slots.Add(config.SlotIndexAt(item.StartSeconds)), "В одном слоте больше одного события.");
            Assert.InRange(item.DurationSeconds, definition.MinDuration - 1e-6, Math.Min(definition.MaxDuration, config.SlotSeconds));
            Assert.True(item.EndSeconds <= slotStart + config.SlotSeconds);
            Assert.InRange(item.AltitudeDeg, definition.MinAltitudeDeg, definition.MaxAltitudeDeg);
            Assert.InRange(item.Brightness, 0.05f, 1.0f);
            Assert.InRange(item.AngularSpeedDegPerSec, 0.0, SkyEventDefinition.MaxAngularSpeedDegPerSec);
            Assert.True(item.AngularSizeDeg > 0.0);
            Assert.True(item.StartSeconds >= previousEnd, "События пересекаются по времени.");
            previousEnd = item.EndSeconds;
        }
    }

    [Fact]
    public void Aurora_OnlyOnNightSideWithAtmosphere()
    {
        SkyEventPlan night = SkyEventPlanner.Plan(
            Ground(PlanetType.Ice, daylight: 0.05),
            new SkyEventWindow(0.0, 19200.0));
        SkyEventPlan day = SkyEventPlanner.Plan(
            Ground(PlanetType.Ice, daylight: 1.0),
            new SkyEventWindow(0.0, 19200.0));
        SkyEventPlan airless = SkyEventPlanner.Plan(
            Ground(PlanetType.Rocky, daylight: 0.05),
            new SkyEventWindow(0.0, 19200.0));

        Assert.Contains(night.Events, static e => e.Kind == SkyEventKind.Aurora);
        Assert.DoesNotContain(day.Events, static e => e.Kind == SkyEventKind.Aurora);
        Assert.DoesNotContain(airless.Events, static e => e.Kind == SkyEventKind.Aurora);
    }

    [Fact]
    public void StationAndAsteroidEvents_RequireSystemFeatures()
    {
        var window = new SkyEventWindow(0.0, 19200.0);
        SkyEventPlan bare = SkyEventPlanner.Plan(Ground(PlanetType.Desert, daylight: 0.2), window);
        SkyEventPlan rich = SkyEventPlanner.Plan(
            Ground(PlanetType.Desert, daylight: 0.2, station: true, belt: true),
            window);

        Assert.DoesNotContain(bare.Events, static e => e.Kind == SkyEventKind.StationPass);
        Assert.DoesNotContain(bare.Events, static e => e.Kind == SkyEventKind.AsteroidPass);
        Assert.Contains(rich.Events, static e => e.Kind == SkyEventKind.StationPass);
        Assert.Contains(rich.Events, static e => e.Kind == SkyEventKind.AsteroidPass);
    }

    [Fact]
    public void PlanetSpecificWeather_FollowsBiome()
    {
        var window = new SkyEventWindow(0.0, 60000.0);
        SkyEventPlan desert = SkyEventPlanner.Plan(Ground(PlanetType.Desert, daylight: 0.2), window);
        SkyEventPlan toxic = SkyEventPlanner.Plan(Ground(PlanetType.Toxic, daylight: 0.2), window);
        SkyEventPlan ocean = SkyEventPlanner.Plan(
            Ground(PlanetType.Oceanic, daylight: 0.2, liquid: true),
            window);

        Assert.Contains(desert.Events, static e => e.Kind == SkyEventKind.DustStorm);
        Assert.DoesNotContain(desert.Events, static e => e.Kind == SkyEventKind.AcidStorm);
        Assert.Contains(toxic.Events, static e => e.Kind == SkyEventKind.AcidStorm);
        Assert.DoesNotContain(toxic.Events, static e => e.Kind == SkyEventKind.DustStorm);
        Assert.Contains(ocean.Events, static e => e.Kind == SkyEventKind.TideSurge);
        Assert.DoesNotContain(desert.Events, static e => e.Kind == SkyEventKind.TideSurge);
        Assert.DoesNotContain(ocean.Events, static e => e.Kind == SkyEventKind.AcidStorm);
    }

    [Fact]
    public void GasGiantGround_HasNoEventsAtAll()
    {
        SkyEventPlan plan = SkyEventPlanner.Plan(
            Ground(PlanetType.GasGiant, daylight: 0.5),
            new SkyEventWindow(0.0, 9600.0));

        Assert.Empty(plan.Events);
        Assert.Equal(0, SkyEventPlanner.CompatibleWeight(Ground(PlanetType.GasGiant, daylight: 0.5)));
    }

    [Fact]
    public void OrbitSite_ExcludesGroundOnlyWeather()
    {
        SkyEventPlanetContext orbit = Ground(PlanetType.Toxic, daylight: 0.2) with
        {
            Site = SkyEventSite.Orbit,
            Daylight01 = 0.5,
            HasSurfaceLiquid = true,
        };
        SkyEventPlan plan = SkyEventPlanner.Plan(orbit, new SkyEventWindow(0.0, 19200.0));

        Assert.NotEmpty(plan.Events);
        Assert.DoesNotContain(plan.Events, static e => e.Kind == SkyEventKind.AcidStorm);
        Assert.DoesNotContain(plan.Events, static e => e.Kind == SkyEventKind.DustStorm);
        Assert.DoesNotContain(plan.Events, static e => e.Kind == SkyEventKind.Aurora);
        Assert.DoesNotContain(plan.Events, static e => e.Kind == SkyEventKind.TideSurge);
    }

    [Fact]
    public void Frequency_IsSparseButPresent_AndRarityIsOrdered()
    {
        SkyEventPlanConfig config = SkyEventPlanConfig.Default;
        const int slots = 300;
        SkyEventPlan plan = SkyEventPlanner.Plan(
            Ground(PlanetType.Ice, daylight: 0.2, station: true, belt: true, liquid: true),
            new SkyEventWindow(0.0, slots * config.SlotSeconds));

        // Один слот — максимум одно событие; треть слотов — пустая, но небо не молчит сутками.
        Assert.InRange(plan.Count, slots / 10, (slots * 3) / 4);
        double averageGap = (slots * config.SlotSeconds) / Math.Max(1, plan.Count);
        Assert.InRange(averageGap, 100.0, 1200.0);

        var byKind = new Dictionary<SkyEventKind, int>();
        foreach (SkyEventInstance item in plan.Events)
        {
            byKind.TryGetValue(item.Kind, out int count);
            byKind[item.Kind] = count + 1;
        }

        byKind.TryGetValue(SkyEventKind.ShipTrade, out int trade);
        byKind.TryGetValue(SkyEventKind.ShipCult, out int cult);
        byKind.TryGetValue(SkyEventKind.MeteorShower, out int meteors);
        byKind.TryGetValue(SkyEventKind.Bolide, out int bolides);
        byKind.TryGetValue(SkyEventKind.Eclipse, out int eclipses);

        Assert.True(trade > cult, $"Торговцы ({trade}) должны встречаться чаще сектантов ({cult}).");
        Assert.True(meteors > bolides, $"Метеорные потоки ({meteors}) должны быть чаще болидов ({bolides}).");
        Assert.True(meteors > eclipses, $"Затмения ({eclipses}) должны быть реже метеоров ({meteors}).");
    }

    [Fact]
    public void EmptyChance_ProducesEmptyPlan()
    {
        var config = new SkyEventPlanConfig { EventChanceBasisPoints = 0 };
        SkyEventPlan plan = SkyEventPlanner.Plan(
            Ground(PlanetType.Desert, daylight: 0.2),
            new SkyEventWindow(0.0, 4800.0),
            config);

        Assert.Empty(plan.Events);
        Assert.Null(plan.PrimaryAt(100.0));
        Assert.Null(plan.NextAfter(0.0));
        Assert.False(plan.Covers(5000.0));
        Assert.True(plan.Covers(100.0));
    }

    [Fact]
    public void InvalidArguments_AreRejected()
    {
        SkyEventPlanetContext context = Ground(PlanetType.Desert, daylight: 0.2);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SkyEventPlanner.Plan(context, new SkyEventWindow(0.0, SkyEventPlanner.MaxPlanWindowSeconds + 1.0)));
        Assert.Throws<ArgumentNullException>(() => SkyEventPlanner.Plan(null!, new SkyEventWindow(0.0, 10.0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SkyEventPlanner.Plan(
            context,
            new SkyEventWindow(0.0, 4800.0),
            new SkyEventPlanConfig { SlotSeconds = 1.0 }));
        Assert.ThrowsAny<ArgumentException>(() => SkyEventPlanner.Plan(
            context,
            new SkyEventWindow(0.0, 4800.0),
            new SkyEventPlanConfig { SlotSeconds = 120.0, WindowSeconds = 130.0 }));
        Assert.ThrowsAny<ArgumentException>(() => SkyEventPlanner.Plan(
            context,
            new SkyEventWindow(0.0, 4800.0),
            new SkyEventPlanConfig { SlotSeconds = 120.0, WindowSeconds = 1000.0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SkyEventWindow(10.0, 10.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SkyEventWindow(0.0, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => (context with { Daylight01 = 1.5 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (context with { GalaxyIndex = 300 }).Validate());
        Assert.Throws<ArgumentException>(() => (context with { Site = SkyEventSite.None }).Validate());
    }

    private static SkyEventPlanetContext Ground(
        PlanetType type,
        double daylight = 0.2,
        bool station = false,
        bool belt = false,
        bool liquid = false,
        ulong worldSeed = WorldSeed,
        ulong planetSeed = 0x9E3779B9UL)
    {
        return new SkyEventPlanetContext
        {
            WorldSeed = worldSeed,
            GalaxyIndex = 0,
            SystemIndex = 3,
            BodyIndex = 1,
            PlanetSeed = planetSeed,
            PlanetType = type,
            StarClass = SpectralClass.G,
            Site = SkyEventSite.Ground,
            Daylight01 = daylight,
            HasStation = station,
            HasAsteroidBelt = belt,
            HasSurfaceLiquid = liquid,
            GravityG = 1.0,
        };
    }
}