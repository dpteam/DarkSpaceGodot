using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.SkyEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Последствия событий неба: детерминизм шага, клампы урона/доз, окна событий, хуки наград и
/// встреч, безопасные значения по умолчанию и устойчивый JSON состояния.
/// </summary>
public sealed class SkyEventsConsequenceTests
{
    private const ulong WorldSeed = 0x51CE5EEDUL;
    private const ulong PlanetSeed = 0x9E3779B9UL;

    [Fact]
    public void Rules_CoverEveryKind_AndPassValidation()
    {
        SkyEventKind[] kinds = Enum.GetValues<SkyEventKind>();

        Assert.Equal(kinds.Length, SkyConsequenceRules.All.Count);
        var seen = new HashSet<SkyEventKind>();
        for (int i = 0; i < SkyConsequenceRules.All.Count; i++)
        {
            SkyConsequenceProfile profile = SkyConsequenceRules.All[i];
            profile.Validate();
            Assert.True(seen.Add(profile.Kind), $"Правило для {profile.Kind} задано дважды.");
            Assert.Same(profile, SkyConsequenceRules.For(profile.Kind));
        }

        // Неизвестный тип не ломает шаг: возвращается нейтральное правило без вреда и хуков.
        SkyConsequenceProfile fallback = SkyConsequenceRules.For((SkyEventKind)99);
        Assert.Equal(SkyConsequenceHookKind.None, fallback.HookKind);
        Assert.Equal(0.0, fallback.DamagePerSecond);
        Assert.Equal(0.0, fallback.RadiationPerSecond);
    }

    [Fact]
    public void Step_IsDeterministic_ForSameContextAndHistory()
    {
        var first = new SkyEventConsequences(Context());
        var second = new SkyEventConsequences(Context());
        SkyEventInstance bolide = Instance(SkyEventKind.Bolide, 10.0, 12.0, 0xB01DEUL, 0x501UL, danger: 1);

        var firstHooks = new List<SkyConsequenceHook>();
        var secondHooks = new List<SkyConsequenceHook>();
        for (double t = 0.0; t <= 40.0; t += 0.1)
        {
            SkyConsequenceStepResult a = first.Step(bolide, t);
            SkyConsequenceStepResult b = second.Step(bolide, t);
            Assert.Equal(a.Modifiers, b.Modifiers);
            Assert.Equal(a.DamageApplied, b.DamageApplied);
            Assert.Equal(a.Warnings.Count, b.Warnings.Count);
            firstHooks.AddRange(a.NewHooks);
            secondHooks.AddRange(b.NewHooks);
        }

        Assert.Equal(firstHooks.Count, secondHooks.Count);
        for (int i = 0; i < firstHooks.Count; i++)
        {
            Assert.Equal(firstHooks[i], secondHooks[i]);
        }

        Assert.Equal(SkyConsequenceState.ToJson(first.State), SkyConsequenceState.ToJson(second.State));
        Assert.True(first.State.DamageTaken > 0.0, "Болид должен нанести урон под открытым небом.");
    }

    [Fact]
    public void Damage_IsClamped_AndShelterReducesIt()
    {
        SkyEventInstance acid = Instance(SkyEventKind.AcidStorm, 0.0, 40.0, 0xAC1DUL, 0xA01UL, danger: 2);

        var exposed = new SkyEventConsequences(Context());
        var sheltered = new SkyEventConsequences(Context());
        for (double t = 0.0; t <= 20.0; t += 0.25)
        {
            exposed.Step(acid, t, SkyConsequenceInput.Default);
            sheltered.Step(acid, t, new SkyConsequenceInput(1.0, 1.0, true));
        }

        Assert.True(exposed.State.DamageTaken > 0.0);
        Assert.True(sheltered.State.DamageTaken < exposed.State.DamageTaken);
        Assert.True(exposed.State.ToxicityLoad > sheltered.State.ToxicityLoad);

        // Огромная дельта не превращается в мгновенную смерть: шаг ограничен, сумма — клампом.
        var jumped = new SkyEventConsequences(Context());
        jumped.Step(acid, 0.0);
        SkyConsequenceStepResult huge = jumped.Step(acid, 1_000_000.0);
        Assert.InRange(huge.DamageApplied, 0.0, SkyEventConsequences.MaxDamagePerStep);
        Assert.InRange(jumped.State.DamageTaken, 0.0, SkyConsequenceState.MaxAccumulatedDamage);
        Assert.InRange(jumped.State.RadiationDose, 0.0, SkyConsequenceState.MaxRadiationDose);
        Assert.InRange(jumped.State.ToxicityLoad, 0.0, SkyConsequenceState.MaxToxicityLoad);

        // Отрицательное время (переход назад) не начисляет урон.
        SkyConsequenceStepResult backwards = jumped.Step(acid, -5.0);
        Assert.Equal(0.0, backwards.DamageApplied);
    }

    [Fact]
    public void EventWindow_GatesModifiersAndResults()
    {
        var engine = new SkyEventConsequences(Context());
        SkyEventInstance storm = Instance(SkyEventKind.DustStorm, 100.0, 20.0, 0xD057UL, 0xD01UL, danger: 1);

        SkyConsequenceStepResult before = engine.Step(storm, 99.0);
        Assert.False(before.HasEvent);
        Assert.Equal(SkyConsequenceModifiers.Neutral, before.Modifiers);
        Assert.Empty(before.Warnings);

        SkyConsequenceStepResult inside = engine.Step(storm, 106.0);
        Assert.True(inside.HasEvent);
        Assert.True(inside.Modifiers.Active);
        Assert.True(inside.Modifiers.Visibility01 < 0.5);
        Assert.NotEmpty(inside.Warnings);

        SkyConsequenceStepResult after = engine.Step(storm, 121.0);
        Assert.False(after.HasEvent);
        Assert.Equal(SkyConsequenceModifiers.Neutral, after.Modifiers);
        Assert.Empty(after.NewHooks);
    }

    [Fact]
    public void ImpactAndScorchLoot_AreEmittedOnce_InsideWindow()
    {
        bool found = false;
        for (ulong seed = 1UL; seed <= 64UL && !found; seed++)
        {
            var engine = new SkyEventConsequences(Context());
            SkyEventInstance bolide = Instance(SkyEventKind.Bolide, 0.0, 30.0, seed * 7919UL, seed, danger: 1);
            var hooks = new List<SkyConsequenceHook>();
            var results = new List<string>();
            for (double t = 0.0; t <= 30.0; t += 0.1)
            {
                SkyConsequenceStepResult step = engine.Step(bolide, t);
                hooks.AddRange(step.NewHooks);
                results.AddRange(step.Results);
            }

            Assert.True(hooks.Count <= 1, "За одно событие может быть не больше одного хука.");
            Assert.Equal(hooks.Count, engine.State.HookCount);
            if (hooks.Count == 0)
            {
                continue;
            }

            Assert.NotEmpty(results);
            found = true;
            SkyConsequenceHook hook = hooks[0];
            Assert.Equal(SkyConsequenceHookKind.Loot, hook.Kind);
            Assert.Equal(bolide.Id, hook.EventId);
            Assert.InRange(hook.Second, bolide.StartSeconds, bolide.EndSeconds);
            Assert.Equal(ItemDefs.IronOreId, hook.ItemId);
            Assert.InRange(hook.Amount, 1, 3);
            Assert.False(string.IsNullOrWhiteSpace(hook.Text));

            for (double t = 30.1; t <= 60.0; t += 0.1)
            {
                SkyConsequenceStepResult repeat = engine.Step(bolide, t);
                Assert.Empty(repeat.NewHooks);
            }
        }

        Assert.True(found, "Ни один детерминированный болид не дал воронку с лутом.");
    }

    [Fact]
    public void TradeAndEncounterHooks_CarryDataOnly_AndRightRoles()
    {
        SkyConsequenceHook trade = RequireHook(SkyEventKind.ShipTrade, SkyEventShipRole.Trade);
        Assert.Equal(SkyConsequenceHookKind.Trade, trade.Kind);
        Assert.Equal(0, trade.ItemId);
        Assert.Equal(0, trade.Amount);
        Assert.InRange(trade.PriceFactor, 0.5, 1.0);
        Assert.Contains("Торговец", trade.Text);

        SkyConsequenceHook pirate = RequireHook(SkyEventKind.ShipPirate, SkyEventShipRole.Pirate);
        Assert.Equal(SkyConsequenceHookKind.Encounter, pirate.Kind);
        Assert.Equal(SkyEventShipRole.Pirate, pirate.ShipRole);
        Assert.Equal(2, pirate.DangerLevel);
        Assert.Contains("Пираты", pirate.Text);

        SkyConsequenceHook station = RequireHook(SkyEventKind.StationPass, null);
        Assert.Equal(SkyConsequenceHookKind.Trade, station.Kind);
        Assert.Null(station.ShipRole);
        Assert.Contains("Станция", station.Text);
    }

    [Fact]
    public void SafeDefaults_KeepNeutralStepAndOrbitSilent()
    {
        var engine = new SkyEventConsequences(Context());
        SkyConsequenceStepResult idle = engine.Step(null, 42.0);
        Assert.False(idle.HasEvent);
        Assert.Equal(SkyConsequenceModifiers.Neutral, idle.Modifiers);
        Assert.Empty(idle.Warnings);
        Assert.Empty(idle.NewHooks);
        Assert.Equal(0.0, idle.DamageApplied);

        // Нечисловые входы трактуются как полная защита, а не как смертельный урон.
        SkyConsequenceInput clamped = new SkyConsequenceInput(double.NaN, double.PositiveInfinity, true).Clamped();
        Assert.Equal(1.0, clamped.Shelter01);
        Assert.Equal(1.0, clamped.Protection01);

        // Наземная буря в орбите — только визуал: последствий нет.
        var orbit = new SkyEventConsequences(Context(SkyEventSite.Orbit));
        SkyEventInstance storm = Instance(SkyEventKind.DustStorm, 0.0, 20.0, 0x0B17UL, 0x0B1UL, danger: 1);
        SkyConsequenceStepResult orbitStep = orbit.Step(storm, 5.0);
        Assert.False(orbitStep.HasEvent);
        Assert.Equal(0.0, orbitStep.Modifiers.DamagePerSecond);
        Assert.Equal(0.0, orbit.State.DamageTaken);
    }

    [Fact]
    public void AuroraEclipseStormAndFlare_ProduceExpectedModifiers()
    {
        SkyConsequenceModifiers aurora = ActiveModifiers(SkyEventKind.Aurora, 0.0, 60.0);
        Assert.True(aurora.RadiationShielding01 > 0.2);
        Assert.True(aurora.SignalInterference01 > 0.2);
        Assert.Equal(0.0, aurora.DamagePerSecond);
        Assert.True(aurora.Visibility01 >= 0.99);

        SkyConsequenceModifiers eclipse = ActiveModifiers(SkyEventKind.Eclipse, 0.0, 60.0);
        Assert.True(eclipse.Light01 < 0.5);
        Assert.True(eclipse.TemperatureDeltaC <= -5.0);

        SkyConsequenceModifiers dust = ActiveModifiers(SkyEventKind.DustStorm, 0.0, 60.0);
        Assert.True(dust.Visibility01 < 0.5);
        Assert.True(dust.ToxicityPerSecond > 0.0);

        SkyConsequenceModifiers flare = ActiveModifiers(SkyEventKind.SolarFlare, 0.0, 60.0);
        Assert.True(flare.ElectronicsRisk01 > 0.2);
        Assert.True(flare.ShieldDrainPerSecond > 0.0);
        Assert.True(flare.SignalInterference01 > 0.5);

        // Щит садится именно на вспышке и подзаряжается в тишине.
        var drained = new SkyEventConsequences(Context());
        SkyEventInstance solar = Instance(SkyEventKind.SolarFlare, 0.0, 40.0, 0xF1A2UL, 0xF01UL, danger: 2);
        for (double t = 0.0; t <= 10.0; t += 0.5)
        {
            drained.Step(solar, t);
        }

        Assert.True(drained.State.ShieldCharge < 1.0);
        for (double t = 10.5; t <= 40.0; t += 0.5)
        {
            drained.Step(null, t);
        }

        Assert.True(drained.State.ShieldCharge > 0.5);
    }

    [Fact]
    public void Text_IsDeterministicAndNonEmpty()
    {
        SkyEventInstance bolide = Instance(SkyEventKind.Bolide, 0.0, 20.0, 0x7E87UL, 0x7E8UL, danger: 1);
        SkyConsequenceProfile profile = SkyConsequenceRules.For(SkyEventKind.Bolide);
        string first = SkyConsequenceText.ImpactResult(bolide, profile, 12345UL);
        string second = SkyConsequenceText.ImpactResult(bolide, profile, 12345UL);
        Assert.Equal(first, second);
        Assert.Contains("воронка", first);

        SkyConsequenceModifiers storm = ActiveModifiers(SkyEventKind.AcidStorm, 0.0, 30.0);
        string effects = SkyConsequenceText.EffectsLine(storm);
        Assert.False(string.IsNullOrWhiteSpace(effects));
        Assert.Contains("ТОКСИНЫ", effects);
        Assert.Equal(string.Empty, SkyConsequenceText.EffectsLine(SkyConsequenceModifiers.Neutral));
        Assert.Equal("25 %", SkyConsequenceText.Percent(0.25));

        foreach (SkyConsequenceHookKind kind in Enum.GetValues<SkyConsequenceHookKind>())
        {
            var hook = new SkyConsequenceHook
            {
                Id = 1UL,
                Kind = kind,
                EventId = 2UL,
                EventTypeId = "test",
                Second = 1.0,
                ItemId = kind is SkyConsequenceHookKind.Loot or SkyConsequenceHookKind.Salvage
                    or SkyConsequenceHookKind.Aid
                    ? ItemDefs.IronOreId
                    : 0,
                Amount = kind is SkyConsequenceHookKind.Loot or SkyConsequenceHookKind.Salvage
                    or SkyConsequenceHookKind.Aid
                    ? 2
                    : 0,
                PriceFactor = 0.85,
            };
            Assert.False(string.IsNullOrWhiteSpace(SkyConsequenceText.HookResult(hook)));
        }
    }

    [Fact]
    public void State_JsonRoundTrip_RepairsAndBounds()
    {
        var state = SkyConsequenceState.Create(Context());
        state.DamageTaken = 12.5;
        state.RadiationDose = 3.0;
        state.ShieldCharge = 0.4;
        state.AddHook(new SkyConsequenceHook
        {
            Id = 11UL,
            Kind = SkyConsequenceHookKind.Loot,
            EventId = 22UL,
            EventTypeId = "bolide",
            Second = 5.0,
            ItemId = ItemDefs.IronOreId,
            Amount = 2,
            Text = "В воронке: железная руда ×2.",
        });
        state.AddResult(5.0, "В воронке: железная руда ×2.");

        string json = SkyConsequenceState.ToJson(state);
        SkyConsequenceState restored = SkyConsequenceState.FromJson(json);
        Assert.Equal(json, SkyConsequenceState.ToJson(restored));
        Assert.Equal(json, SkyConsequenceState.ToJson(restored.Clamped()));
        Assert.True(restored.AddHook(state.PendingHooks[0]) is false, "Повторный хук не должен дублироваться.");

        IReadOnlyList<SkyConsequenceHook> drained = restored.DrainHooks();
        Assert.Single(drained);
        Assert.Empty(restored.PendingHooks);
        Assert.Equal(1L, restored.HookCount);
        Assert.Empty(restored.DrainHooks());

        Assert.Throws<InvalidDataException>(() => SkyConsequenceState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SkyConsequenceState.FromJson("{ broken"));
        Assert.Equal(SkyConsequenceLoadStatus.Empty, SkyConsequenceState.TryLoad(null, out _));
        Assert.Equal(SkyConsequenceLoadStatus.Empty, SkyConsequenceState.TryLoad("  ", out _));
        Assert.Equal(SkyConsequenceLoadStatus.Corrupt, SkyConsequenceState.TryLoad("not-json", out _));
        Assert.Equal(SkyConsequenceLoadStatus.Ok, SkyConsequenceState.TryLoad("{}", out SkyConsequenceState ok));
        Assert.Equal(SkyConsequenceState.CurrentSchemaVersion, ok.SchemaVersion);

        const string dirty =
            "{\"SchemaVersion\":9,\"ContentVersion\":-1,\"RulesetVersion\":-2,\"WorldSeed\":1,"
            + "\"GalaxyIndex\":999,\"SystemIndex\":-3,\"BodyIndex\":-9,\"PlanetSeed\":2,"
            + "\"DamageTaken\":999,\"RadiationDose\":-4,\"ToxicityLoad\":500,\"ShieldCharge\":5,"
            + "\"TemperatureC\":9999,\"LastStepSecond\":-7,\"HookCount\":-8,"
            + "\"ResolvedIds\":[0,5,5],\"ImpactIds\":[7,7],\"PendingHooks\":[],\"Results\":[]}";
        Assert.Equal(SkyConsequenceLoadStatus.Repaired, SkyConsequenceState.TryLoad(dirty, out SkyConsequenceState repaired));
        Assert.Equal(255, repaired.GalaxyIndex);
        Assert.Equal(0, repaired.SystemIndex);
        Assert.Equal(-1, repaired.BodyIndex);
        Assert.Equal(SkyConsequenceState.MaxAccumulatedDamage, repaired.DamageTaken);
        Assert.Equal(0.0, repaired.RadiationDose);
        Assert.Equal(SkyConsequenceState.MaxToxicityLoad, repaired.ToxicityLoad);
        Assert.Equal(1.0, repaired.ShieldCharge);
        Assert.Equal(SkyConsequenceState.MaxAbsTemperatureC, repaired.TemperatureC);
        Assert.Equal(0.0, repaired.LastStepSecond);
        Assert.Equal(0L, repaired.HookCount);
        Assert.Equal(new[] { 5UL }, repaired.ResolvedIds);
        Assert.Equal(new[] { 7UL }, repaired.ImpactIds);
    }

    [Fact]
    public void StateHistory_IsBounded()
    {
        var state = new SkyConsequenceState();
        for (int i = 1; i <= SkyConsequenceState.MaxPendingHooks + 10; i++)
        {
            state.AddHook(new SkyConsequenceHook
            {
                Id = (ulong)i,
                Kind = SkyConsequenceHookKind.Loot,
                Second = i,
                ItemId = ItemDefs.IronOreId,
                Amount = 1,
                Text = "находка " + i,
            });
        }

        for (int i = 0; i < SkyConsequenceState.MaxResults + 5; i++)
        {
            state.AddResult(i, "результат " + i);
        }

        for (int i = 0; i < SkyConsequenceState.MaxResolvedIds + 20; i++)
        {
            state.MarkResolved((ulong)(i + 1));
        }

        Assert.Equal(SkyConsequenceState.MaxPendingHooks, state.PendingHooks.Count);
        Assert.Equal(SkyConsequenceState.MaxResults, state.Results.Count);
        Assert.Equal(SkyConsequenceState.MaxResolvedIds, state.ResolvedIds.Count);
        Assert.Equal(SkyConsequenceState.MaxPendingHooks + 10L, state.HookCount);
    }

    [Fact]
    public void Reconfigure_KeepsAccumulatedState_AndSwitchesSite()
    {
        var engine = new SkyEventConsequences(Context());
        SkyEventInstance storm = Instance(SkyEventKind.AcidStorm, 0.0, 30.0, 0xAC1DUL, 0xA01UL, danger: 2);
        for (double t = 0.0; t <= 5.0; t += 0.5)
        {
            engine.Step(storm, t);
        }

        double damage = engine.State.DamageTaken;
        Assert.True(damage > 0.0);

        engine.Reconfigure(Context(SkyEventSite.Orbit), 6.0);
        SkyConsequenceStepResult orbitStep = engine.Step(storm, 7.0);
        Assert.False(orbitStep.HasEvent);
        Assert.Equal(damage, engine.State.DamageTaken, 6);

        engine.Reset(Context(), 8.0);
        Assert.Equal(0.0, engine.State.DamageTaken);
        Assert.Empty(engine.State.PendingHooks);
    }

    [Fact]
    public void Step_RejectsNonFiniteTime_AndNullContext()
    {
        var engine = new SkyEventConsequences(Context());
        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Step(null, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Step(null, double.PositiveInfinity));
        Assert.Throws<ArgumentNullException>(() => new SkyEventConsequences(null!));
        Assert.Throws<ArgumentNullException>(() => engine.Reconfigure(null!, 0.0));
        Assert.Throws<ArgumentNullException>(() => engine.Reset(null!, 0.0));
    }

    private static SkyConsequenceHook RequireHook(SkyEventKind kind, SkyEventShipRole? role)
    {
        for (ulong seed = 1UL; seed <= 128UL; seed++)
        {
            var engine = new SkyEventConsequences(Context());
            SkyEventInstance instance = Instance(kind, 0.0, 40.0, seed * 104729UL, seed, danger: 2, role: role);
            for (double t = 0.0; t <= 40.0; t += 0.1)
            {
                SkyConsequenceStepResult step = engine.Step(instance, t);
                if (step.NewHooks.Count > 0)
                {
                    return step.NewHooks[0];
                }
            }
        }

        throw new Xunit.Sdk.XunitException($"Событие {kind} не выдало хук ни на одном из 128 сидов.");
    }

    private static SkyConsequenceModifiers ActiveModifiers(SkyEventKind kind, double start, double duration)
    {
        var engine = new SkyEventConsequences(Context());
        SkyEventInstance instance = Instance(kind, start, duration, 0x5EEDUL + (ulong)kind, 0xA11CEUL + (ulong)kind, danger: 1);
        SkyConsequenceStepResult step = engine.Step(instance, start + (duration * 0.5));
        Assert.True(step.HasEvent, $"Событие {kind} должно быть активным в середине окна.");
        return step.Modifiers;
    }

    private static SkyEventPlanetContext Context(SkyEventSite site = SkyEventSite.Ground) => new()
    {
        WorldSeed = WorldSeed,
        GalaxyIndex = 0,
        SystemIndex = 2,
        BodyIndex = 1,
        PlanetSeed = PlanetSeed,
        PlanetType = PlanetType.Desert,
        StarClass = SpectralClass.G,
        Site = site,
        Daylight01 = site == SkyEventSite.Ground ? 0.2 : 0.5,
        HasStation = true,
        HasAsteroidBelt = true,
        HasSurfaceLiquid = true,
        GravityG = 1.0,
    };

    private static SkyEventInstance Instance(
        SkyEventKind kind,
        double start,
        double duration,
        ulong seed,
        ulong id,
        int danger,
        SkyEventShipRole? role = null) => new()
    {
        Id = id,
        TypeId = "test-" + kind,
        Kind = kind,
        Category = kind is SkyEventKind.ShipTrade or SkyEventKind.ShipPatrol or SkyEventKind.ShipPirate
            or SkyEventKind.ShipCult or SkyEventKind.SatellitePass or SkyEventKind.StationPass
            or SkyEventKind.DescentCapsule
            ? SkyEventCategory.Artificial
            : SkyEventCategory.Atmospheric,
        Rarity = SkyEventRarity.Rare,
        Consequence = SkyConsequenceKind.Danger,
        DangerLevel = danger,
        StartSeconds = start,
        EndSeconds = start + duration,
        AzimuthDeg = 45.0,
        AltitudeDeg = 30.0,
        Brightness = 0.8f,
        AngularSpeedDegPerSec = 1.0,
        AngularSizeDeg = 2.0,
        Seed = seed,
        Title = "Тестовое событие",
        ScannerCode = "ТСТ",
        ScannerLine = "Тестовая строка сканера.",
        JournalText = "Тестовая запись журнала.",
        HintText = "Тестовая подсказка.",
        ShipRole = role,
    };
}