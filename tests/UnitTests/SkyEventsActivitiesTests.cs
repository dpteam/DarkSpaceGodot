using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.SkyEvents;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Активности на планете и в полёте: видимость процедурных объектов, кулдауны планировщика и
/// детерминированные уведомления без спама. Всё — презентационный слой, мир/снимок не меняются.
/// </summary>
public sealed class SkyEventsActivitiesTests
{
    private const ulong WorldSeed = 0x5B1E7AUL; // "SKY"

    // ---------------------------------------------------------------- видимость

    [Fact]
    public void Catalog_EveryEventKindHasVisibleProceduralChannel()
    {
        foreach (SkyEventKind kind in Enum.GetValues<SkyEventKind>())
        {
            Assert.NotEqual(SkyVisualChannel.None, SkyEventVisualRules.ChannelOf(kind));
        }

        foreach (SkyEventDefinition definition in SkyEventCatalog.All)
        {
            // Нет «невидимых» событий: у каждого типа есть меш/полоса и место наблюдения.
            Assert.True(
                SkyEventVisualRules.HasVisibleChannel(definition),
                $"Событие {definition.Id} не имеет видимого процедурного представления.");
        }
    }

    [Fact]
    public void Orbit_KeepsShipsAsteroidsAndDebris_ButHidesWeather()
    {
        Assert.True(SkyEventVisualRules.ShowsInSite(SkyEventKind.ShipTrade, SkyEventSite.Orbit));
        Assert.True(SkyEventVisualRules.ShowsInSite(SkyEventKind.ShipPirate, SkyEventSite.Orbit));
        Assert.True(SkyEventVisualRules.ShowsInSite(SkyEventKind.AsteroidPass, SkyEventSite.Orbit));
        Assert.True(SkyEventVisualRules.ShowsInSite(SkyEventKind.DescentCapsule, SkyEventSite.Orbit));
        Assert.True(SkyEventVisualRules.ShowsInSite(SkyEventKind.DebrisFall, SkyEventSite.Orbit));
        Assert.True(SkyEventVisualRules.ShowsInSite(SkyEventKind.Eclipse, SkyEventSite.Orbit));

        // Атмосферные явления остаются над площадкой: в вакууме их нет.
        Assert.False(SkyEventVisualRules.ShowsInSite(SkyEventKind.Aurora, SkyEventSite.Orbit));
        Assert.False(SkyEventVisualRules.ShowsInSite(SkyEventKind.DustStorm, SkyEventSite.Orbit));
        Assert.False(SkyEventVisualRules.ShowsInSite(SkyEventKind.AcidStorm, SkyEventSite.Orbit));
        Assert.False(SkyEventVisualRules.ShowsInSite(SkyEventKind.TideSurge, SkyEventSite.Orbit));

        // Станция в полёте — настоящий якорь сцены, синтетическую точку не рисуем (но с площадки
        // «станция над горизонтом» по-прежнему видна).
        Assert.False(SkyEventVisualRules.ShowsInSite(SkyEventKind.StationPass, SkyEventSite.Orbit));
        Assert.True(SkyEventVisualRules.ShowsInSite(SkyEventKind.StationPass, SkyEventSite.Ground));

        // С поверхности видно всё, включая погоду.
        foreach (SkyEventKind kind in Enum.GetValues<SkyEventKind>())
        {
            Assert.True(SkyEventVisualRules.ShowsInSite(kind, SkyEventSite.Ground));
        }

        Assert.False(SkyEventVisualRules.ShowsInSite(SkyEventKind.MeteorShower, SkyEventSite.None));
    }

    [Fact]
    public void PlannedOrbitEvents_AreAllVisibleInFlight()
    {
        SkyEventPlanetContext orbit = Orbit(PlanetType.Ice, station: true, belt: true);
        SkyEventPlan plan = SkyEventPlanner.Plan(orbit, new SkyEventWindow(0.0, 9600.0));

        Assert.NotEmpty(plan.Events);
        foreach (SkyEventInstance item in plan.Events)
        {
            // Станция — реальный якорь сцены: в полёте её не дублируем синтетической точкой.
            if (item.Kind == SkyEventKind.StationPass)
            {
                continue;
            }

            Assert.True(
                SkyEventVisualRules.ShowsInSite(item.Kind, SkyEventSite.Orbit),
                $"Событие {item.TypeId} попало в орбитальный план, но в полёте невидимо.");
        }
    }

    [Fact]
    public void LowSpec_UsesSmallerRenderBudgets()
    {
        Assert.True(SkyEventVisualRules.StreakCount(SkyEventKind.MeteorShower, lowSpec: true)
            < SkyEventVisualRules.StreakCount(SkyEventKind.MeteorShower, lowSpec: false));
        Assert.True(SkyEventVisualRules.StreakCount(SkyEventKind.DebrisFall, lowSpec: true)
            < SkyEventVisualRules.StreakCount(SkyEventKind.DebrisFall, lowSpec: false));
        Assert.True(SkyEventVisualRules.AuroraBandCount(lowSpec: true)
            < SkyEventVisualRules.AuroraBandCount(lowSpec: false));
        Assert.True(SkyEventVisualRules.StormSheetCount(lowSpec: true)
            < SkyEventVisualRules.StormSheetCount(lowSpec: false));
        Assert.True(SkyEventVisualRules.TideFoamCount(lowSpec: true)
            < SkyEventVisualRules.TideFoamCount(lowSpec: false));

        Assert.InRange(SkyEventVisualRules.StreakCount(SkyEventKind.MeteorShower, lowSpec: true), 1, 4);
        Assert.InRange(SkyEventVisualRules.NormalStreakCount, 4, 16);
    }

    [Fact]
    public void RenderAngularSize_IsClampedPerSite()
    {
        Assert.Equal(
            SkyEventVisualRules.MinRenderableAngularSizeDeg,
            SkyEventVisualRules.RenderAngularSizeDeg(0.001, SkyEventSite.Orbit));
        Assert.Equal(
            SkyEventVisualRules.MaxFlightAngularSizeDeg,
            SkyEventVisualRules.RenderAngularSizeDeg(40.0, SkyEventSite.Orbit));
        Assert.Equal(40.0, SkyEventVisualRules.RenderAngularSizeDeg(40.0, SkyEventSite.Ground));
        Assert.Equal(
            SkyEventVisualRules.MinRenderableAngularSizeDeg,
            SkyEventVisualRules.RenderAngularSizeDeg(double.NaN, SkyEventSite.Ground));
    }

    // ---------------------------------------------------------------- направления

    [Fact]
    public void Directions_FollowShipFrameAndOrientation()
    {
        // Азимут 0 — по носу (−Y в осях ядра), 90 — вправо (+X), высота 90 — вверх (+Z).
        Vector3D forward = SkyEventDirections.Local(0.0, 0.0);
        Assert.Equal(0.0, forward.X, 9);
        Assert.Equal(-1.0, forward.Y, 9);
        Assert.Equal(0.0, forward.Z, 9);

        Vector3D right = SkyEventDirections.Local(90.0, 0.0);
        Assert.Equal(1.0, right.X, 9);
        Assert.Equal(0.0, right.Y, 9);

        Vector3D up = SkyEventDirections.Local(0.0, 90.0);
        // Высота клампится к ±89°, чтобы зенит не давал вырожденный горизонт: почти строго вверх.
        Assert.True(up.Z > 0.999, $"Зенит должен смотреть вверх, получено Z={up.Z}.");
        Assert.InRange(up.X, -0.02, 0.02);
        Assert.InRange(up.Y, -0.02, 0.02);

        // Поворот корабля на 90° вокруг вертикали уводит «нос» на +X: событие по курсу — туда же.
        Quaternion yaw = Quaternion.FromAxisAngle(ShipAxes.Up, Math.PI / 2.0);
        Vector3D world = SkyEventDirections.World(yaw, 0.0, 0.0);
        Assert.Equal(1.0, world.X, 6);
        Assert.Equal(0.0, world.Y, 6);
        Assert.Equal(0.0, world.Z, 6);

        // Направление всегда единичное — представление умножает его на дистанцию показа.
        foreach (double azimuth in new[] { 0.0, 45.0, 137.0, 270.0, 359.0 })
        {
            Vector3D local = SkyEventDirections.Local(azimuth, 20.0);
            Assert.Equal(1.0, local.Length, 9);
        }

        // NaN-азимут не ломает кадр: направление остаётся конечным.
        Vector3D safe = SkyEventDirections.Local(double.NaN, 10.0);
        Assert.True(double.IsFinite(safe.X) && double.IsFinite(safe.Y) && double.IsFinite(safe.Z));
    }

    // ---------------------------------------------------------------- кулдауны планировщика

    [Fact]
    public void Plan_RespectsCategoryAndRareCooldowns()
    {
        SkyEventPlanConfig config = new()
        {
            EventChanceBasisPoints = 9000,
            CategoryCooldownSeconds = 600.0,
            RareCooldownSeconds = 1800.0,
        };
        SkyEventPlanetContext context = Ground(PlanetType.Ice, daylight: 0.2, station: true, belt: true, liquid: true);
        SkyEventPlan plan = SkyEventPlanner.Plan(context, new SkyEventWindow(0.0, 24000.0), config);

        Assert.True(plan.Count > 5, $"План слишком беден для проверки кулдаунов: {plan.Count}.");

        var lastByCategory = new Dictionary<SkyEventCategory, double>();
        double lastRare = double.NegativeInfinity;
        foreach (SkyEventInstance item in plan.Events)
        {
            if (lastByCategory.TryGetValue(item.Category, out double previous))
            {
                Assert.True(
                    item.StartSeconds - previous >= config.CategoryCooldownSeconds - 1e-9,
                    $"Категория {item.Category} повторилась через {item.StartSeconds - previous:0.#} с.");
            }

            if (item.Rarity >= SkyEventRarity.Rare)
            {
                Assert.True(
                    item.StartSeconds - lastRare >= config.RareCooldownSeconds - 1e-9,
                    $"Редкое событие {item.TypeId} пришло через {item.StartSeconds - lastRare:0.#} с.");
                lastRare = item.StartSeconds;
            }

            lastByCategory[item.Category] = item.StartSeconds;
        }
    }

    [Fact]
    public void Plan_WithCooldownsIsSubsetOfUnfilteredSchedule()
    {
        SkyEventPlanetContext context = Ground(PlanetType.Desert);
        var window = new SkyEventWindow(0.0, 9600.0);
        SkyEventPlan raw = SkyEventPlanner.Plan(context, window, new SkyEventPlanConfig
        {
            CategoryCooldownSeconds = 0.0,
            RareCooldownSeconds = 0.0,
        });
        SkyEventPlan cooled = SkyEventPlanner.Plan(context, window, new SkyEventPlanConfig());

        Assert.NotEmpty(cooled.Events);
        var rawIds = new HashSet<ulong>();
        foreach (SkyEventInstance item in raw.Events)
        {
            rawIds.Add(item.Id);
        }

        foreach (SkyEventInstance item in cooled.Events)
        {
            // Кулдаун только вычёркивает кандидатов, но не сдвигает и не добавляет события.
            Assert.Contains(item.Id, rawIds);
        }

        Assert.True(cooled.Count <= raw.Count);
    }

    [Fact]
    public void Plan_CooldownIsDeterministicAndWindowIndependent()
    {
        SkyEventPlanetContext context = Ground(PlanetType.Toxic, daylight: 0.1, station: true, belt: true, liquid: true);
        SkyEventPlanConfig config = new()
        {
            EventChanceBasisPoints = 6000,
            CategoryCooldownSeconds = 480.0,
            RareCooldownSeconds = 960.0,
        };

        SkyEventPlan first = SkyEventPlanner.Plan(context, new SkyEventWindow(0.0, 9600.0), config);
        SkyEventPlan second = SkyEventPlanner.Plan(context, new SkyEventWindow(0.0, 9600.0), config);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first.Events[i], second.Events[i]);
        }

        SkyEventPlan shifted = SkyEventPlanner.Plan(context, new SkyEventWindow(2400.0, 12000.0), config);
        var shiftedIds = new HashSet<ulong>();
        foreach (SkyEventInstance item in shifted.Events)
        {
            if (item.StartSeconds < 9600.0)
            {
                shiftedIds.Add(item.Id);
            }
        }

        var firstIds = new HashSet<ulong>();
        foreach (SkyEventInstance item in first.Events)
        {
            if (item.StartSeconds >= 2400.0)
            {
                firstIds.Add(item.Id);
            }
        }

        Assert.NotEmpty(firstIds);
        Assert.Equal(firstIds, shiftedIds);
    }

    // ---------------------------------------------------------------- уведомления

    [Fact]
    public void Announcer_AnnouncesFirstEventAndHoldsGap()
    {
        var announcer = new SkyEventAnnouncer(SkyAnnouncementScope.Ground);
        SkyEventInstance meteor = Instance(SkyEventKind.MeteorShower, id: 1UL, start: 0.0);
        SkyEventInstance ship = Instance(SkyEventKind.ShipTrade, id: 2UL, start: 3.0);

        SkyEventAnnouncement? first = announcer.Consider(meteor, 0.0);
        Assert.NotNull(first);
        Assert.Equal(1UL, first!.Value.Id);
        Assert.Equal(1, announcer.AnnouncedCount);

        // Второе событие через 3 с того же «слота» уже не превращается во второй тост.
        Assert.Null(announcer.Consider(ship, 3.0));
        Assert.Equal(1, announcer.AnnouncedCount);

        // После зазора и кулдауна категории сообщение снова разрешено.
        SkyEventInstance later = Instance(SkyEventKind.ShipTrade, id: 3UL, start: 400.0);
        Assert.NotNull(announcer.Consider(later, 400.0));
        Assert.Equal(2, announcer.AnnouncedCount);
    }

    [Fact]
    public void Announcer_CategoryCooldownSilencesRepeat()
    {
        var policy = new SkyEventAnnouncementPolicy
        {
            MinGapSeconds = 10.0,
            ImportantGapSeconds = 5.0,
            CategoryCooldownSeconds = 300.0,
            RareCooldownSeconds = 0.0,
        };
        var announcer = new SkyEventAnnouncer(SkyAnnouncementScope.Ground, policy);

        Assert.NotNull(announcer.Consider(Instance(SkyEventKind.MeteorShower, id: 1UL), 0.0));
        // Зазор выдержан, но категория «метеоры» ещё остывает.
        Assert.Null(announcer.Consider(Instance(SkyEventKind.Bolide, id: 2UL), 120.0));
        // Другая категория — можно.
        Assert.NotNull(announcer.Consider(Instance(SkyEventKind.ShipTrade, id: 3UL), 140.0));
        // Метеоры снова доступны после кулдауна категории.
        Assert.NotNull(announcer.Consider(Instance(SkyEventKind.MeteorShower, id: 4UL), 320.0));
    }

    [Fact]
    public void Announcer_NeverRepeatsTheSameEvent()
    {
        var announcer = new SkyEventAnnouncer(SkyAnnouncementScope.Ground);
        SkyEventInstance meteor = Instance(SkyEventKind.MeteorShower, id: 42UL);

        Assert.NotNull(announcer.Consider(meteor, 0.0));
        Assert.Null(announcer.Consider(meteor, 1000.0));
        Assert.Equal(1, announcer.AnnouncedCount);
    }

    [Fact]
    public void Announcer_FlightIsQuietForRoutineButLoudForDangerAndRare()
    {
        var routine = new SkyEventAnnouncer(SkyAnnouncementScope.Flight);
        Assert.Null(routine.Consider(Instance(SkyEventKind.ShipTrade, id: 1UL), 0.0));
        Assert.Null(routine.Consider(Instance(SkyEventKind.ShipPatrol, id: 2UL), 30.0));
        Assert.Null(routine.Consider(Instance(SkyEventKind.SatellitePass, id: 3UL), 60.0));

        var danger = new SkyEventAnnouncer(SkyAnnouncementScope.Flight);
        Assert.NotNull(danger.Consider(Instance(SkyEventKind.ShipPirate, id: 4UL), 0.0));

        var rare = new SkyEventAnnouncer(SkyAnnouncementScope.Flight);
        Assert.NotNull(rare.Consider(Instance(SkyEventKind.Eclipse, id: 5UL), 0.0));
        Assert.NotNull(rare.Consider(Instance(SkyEventKind.AsteroidPass, id: 6UL), 900.0));
    }

    [Fact]
    public void Announcer_IsDeterministicAndDoesNotSpam()
    {
        SkyEventPlanetContext context = Ground(PlanetType.Desert, daylight: 0.15);
        SkyEventPlan plan = SkyEventPlanner.Plan(context, new SkyEventWindow(0.0, 14400.0), new SkyEventPlanConfig
        {
            // Частый поток специально: проверяем, что фильтр гасит спам, а не расписание.
            EventChanceBasisPoints = 9000,
            CategoryCooldownSeconds = 0.0,
            RareCooldownSeconds = 0.0,
        });
        Assert.True(plan.Count > 20, $"Нужен плотный поток событий, получено {plan.Count}.");

        var first = new SkyEventAnnouncer(SkyAnnouncementScope.Ground);
        var second = new SkyEventAnnouncer(SkyAnnouncementScope.Ground);
        var firstLog = new List<(ulong Id, double Second)>();
        var secondLog = new List<(ulong Id, double Second)>();
        double previousSecond = double.NegativeInfinity;
        double previousImportant = double.NegativeInfinity;
        foreach (SkyEventInstance item in plan.Events)
        {
            SkyEventAnnouncement? left = first.Consider(item, item.StartSeconds);
            SkyEventAnnouncement? right = second.Consider(item, item.StartSeconds);
            Assert.Equal(left.HasValue, right.HasValue);
            if (left is { } value && right is { } other)
            {
                Assert.Equal(value.Id, other.Id);
                Assert.Equal(value.Second, other.Second);
                firstLog.Add((value.Id, value.Second));
                secondLog.Add((other.Id, other.Second));
            }

            if (left is { } announced)
            {
                double gap = announced.Important
                    ? announced.Second - previousImportant
                    : announced.Second - previousSecond;
                Assert.True(
                    gap >= first.Policy.ImportantGapSeconds - 1e-9,
                    $"Спам: уведомления через {gap:0.#} с ({announced.TypeId}).");
                previousSecond = announced.Second;
                if (announced.Important)
                {
                    previousImportant = announced.Second;
                }
            }
        }

        Assert.Equal(firstLog, secondLog);
        Assert.NotEmpty(firstLog);
        Assert.True(
            firstLog.Count < plan.Count,
            $"Фильтр не гасит спам: {firstLog.Count} уведомлений из {plan.Count} событий.");
    }

    [Fact]
    public void Policy_InvalidSettingsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SkyEventAnnouncementPolicy { MinGapSeconds = -1.0 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SkyEventAnnouncementPolicy { CategoryCooldownSeconds = SkyEventAnnouncementPolicy.MaxCooldownSeconds + 1.0 }
                .Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SkyEventAnnouncementPolicy { RareCooldownSeconds = double.NaN }.Validate());
        Assert.Throws<ArgumentException>(
            () => new SkyEventAnnouncementPolicy { MinGapSeconds = 10.0, ImportantGapSeconds = 20.0 }.Validate());

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SkyEventPlanConfig { CategoryCooldownSeconds = -1.0 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SkyEventPlanConfig { RareCooldownSeconds = SkyEventPlanConfig.MaxCooldownSeconds + 1.0 }.Validate());

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SkyEventAnnouncer(SkyAnnouncementScope.Flight).Consider(
                Instance(SkyEventKind.MeteorShower, id: 1UL),
                double.NaN));
    }

    // ---------------------------------------------------------------- helpers

    private static SkyEventPlanetContext Ground(
        PlanetType type,
        double daylight = 0.2,
        bool station = false,
        bool belt = false,
        bool liquid = false)
    {
        return new SkyEventPlanetContext
        {
            WorldSeed = WorldSeed,
            GalaxyIndex = 0,
            SystemIndex = 3,
            BodyIndex = 1,
            PlanetSeed = 0x9E3779B9UL,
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

    private static SkyEventPlanetContext Orbit(PlanetType type, bool station, bool belt)
    {
        return new SkyEventPlanetContext
        {
            WorldSeed = WorldSeed,
            GalaxyIndex = 0,
            SystemIndex = 3,
            BodyIndex = 1,
            PlanetSeed = 0x9E3779B9UL,
            PlanetType = type,
            StarClass = SpectralClass.G,
            Site = SkyEventSite.Orbit,
            Daylight01 = 0.5,
            HasStation = station,
            HasAsteroidBelt = belt,
            HasSurfaceLiquid = false,
            GravityG = 1.0,
        };
    }

    private static SkyEventInstance Instance(SkyEventKind kind, ulong id, double start = 0.0)
    {
        SkyEventDefinition definition = DefinitionOf(kind);
        return new SkyEventInstance
        {
            Id = id,
            TypeId = definition.Id,
            Kind = definition.Kind,
            Category = definition.Category,
            Rarity = definition.Rarity,
            Consequence = definition.Consequence,
            DangerLevel = definition.DangerLevel,
            StartSeconds = start,
            EndSeconds = start + definition.MinDuration,
            AzimuthDeg = 90.0,
            AltitudeDeg = 30.0,
            Brightness = definition.Brightness,
            AngularSpeedDegPerSec = definition.AngularSpeedDegPerSec,
            AngularSizeDeg = definition.AngularSizeDeg,
            Seed = SkyEventSeeds.Mix(id),
            Title = definition.Title,
            ScannerCode = definition.ScannerCode,
            ScannerLine = definition.ScannerLine,
            JournalText = definition.JournalText,
            HintText = definition.HintText,
            ShipRole = definition.ShipRole,
        };
    }

    private static SkyEventDefinition DefinitionOf(SkyEventKind kind)
    {
        foreach (SkyEventDefinition definition in SkyEventCatalog.All)
        {
            if (definition.Kind == kind)
            {
                return definition;
            }
        }

        throw new InvalidOperationException($"В каталоге нет события типа {kind}.");
    }
}