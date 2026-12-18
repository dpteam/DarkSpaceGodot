using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Rover;
using DarkSpace.Core.Rover.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты правил ровера на всех биомах: выгрузка/возврат, детерминизм, физические границы,
/// батарея, груз, бурение, пыль, навески и опасности среды.
/// </summary>
public sealed class RoverPlanetRulesTests
{
    public static IEnumerable<object[]> LandableTypes
        => RoverPlanetCatalog.LandableTypes.Select(type => new object[] { type });

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void Deploy_OnEveryLandableBiome_SucceedsAndResetsSurfaceState(PlanetType type)
    {
        RoverContext context = RoverTestKit.CreateContext(type, siteSeed: 0x5EEDUL);
        RoverPlanetState state = RoverPlanetState.Create(type, 0UL);

        RoverResult result = RoverPlanetRules.Deploy(state, context);

        Assert.True(result.Success, result.Message);
        Assert.Equal(RoverErrorCode.None, result.Code);
        Assert.True(state.Deployed);
        Assert.Equal(type, state.PlanetType);
        Assert.Equal(0x5EEDUL, state.SiteSeed);
        Assert.Equal(0.0, state.DustLoad01);
        Assert.Equal(0.0, state.BurrowDepthMeters);
        Assert.Equal(0, state.BurrowCycles);
        Assert.Equal(0.0, state.Rover.X);
        Assert.Equal(0.0, state.Rover.Z);
        Assert.True(state.Rover.Cargo.CapacitySlots >= RoverConfig.Default.BaseCargoSlots);
        Assert.True(state.Rover.Cargo.MaxWeightKg > 0.0);
        Assert.True(RoverSystem.IsAtShip(state.Rover));
        Assert.True(RoverPlanetHud.Build(state).Deployed);
    }

    [Fact]
    public void Deploy_RejectsGasGiantAlreadyDeployedWreckedAndUnknownKits()
    {
        RoverContext gas = RoverTestKit.CreateContext(PlanetType.GasGiant);
        RoverPlanetState gasState = RoverPlanetState.Create(PlanetType.Rocky);
        RoverResult gasResult = RoverPlanetRules.Deploy(gasState, gas);
        Assert.False(gasResult.Success);
        Assert.Equal(RoverErrorCode.NotLandable, gasResult.Code);
        Assert.False(gasState.Deployed);

        RoverContext rocky = RoverTestKit.CreateContext(PlanetType.Rocky);
        Assert.True(RoverPlanetRules.Deploy(gasState, rocky).Success);
        RoverResult again = RoverPlanetRules.Deploy(gasState, rocky);
        Assert.False(again.Success);
        Assert.Equal(RoverErrorCode.AlreadyDeployed, again.Code);

        RoverPlanetState wrecked = RoverPlanetState.Create(PlanetType.Rocky);
        wrecked.Rover.HullPercent = 0.0;
        wrecked.Rover.Condition = RoverCondition.Wrecked;
        RoverResult wreckedResult = RoverPlanetRules.Deploy(wrecked, rocky);
        Assert.False(wreckedResult.Success);
        Assert.Equal(RoverErrorCode.Wrecked, wreckedResult.Code);

        RoverPlanetState unknown = RoverPlanetState.Create(PlanetType.Rocky);
        RoverResult unknownResult = RoverPlanetRules.Deploy(unknown, rocky, (RoverPlanetKit)1024);
        Assert.False(unknownResult.Success);
        Assert.Equal(RoverErrorCode.UnknownUpgrade, unknownResult.Code);
        Assert.False(unknown.Deployed);

        Assert.Throws<ArgumentOutOfRangeException>(() => RoverPlanetState.Create(PlanetType.GasGiant));
    }

    [Fact]
    public void Step_RequiresDeployment_AndCorrectPlanet()
    {
        RoverContext rocky = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Rocky);
        string before = RoverPlanetSerialization.ToJson(state);

        RoverPlanetStepResult notDeployed = RoverPlanetRules.Step(
            state,
            new RoverInput(1.0, 0.0, 0.0, true, false),
            RoverTestKit.Tick,
            rocky);

        Assert.False(notDeployed.Valid);
        Assert.Equal(before, RoverPlanetSerialization.ToJson(state));

        Assert.True(RoverPlanetRules.Deploy(state, rocky).Success);
        RoverContext other = RoverTestKit.CreateContext(PlanetType.Oceanic);
        RoverPlanetStepResult wrongPlanet = RoverPlanetRules.Step(
            state,
            RoverInput.Idle,
            RoverTestKit.Tick,
            other);
        Assert.False(wrongPlanet.Valid);
        Assert.Contains("другой планете", wrongPlanet.Message);

        RoverContext gas = RoverTestKit.CreateContext(PlanetType.GasGiant);
        RoverPlanetState gasState = RoverPlanetState.Create(PlanetType.Rocky);
        Assert.False(RoverPlanetRules.Step(gasState, RoverInput.Idle, RoverTestKit.Tick, gas).Valid);
    }

    [Fact]
    public void Step_ThrowsOnInvalidTimeStep()
    {
        RoverContext rocky = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Rocky);
        Assert.True(RoverPlanetRules.Deploy(state, rocky).Success);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RoverPlanetRules.Step(state, RoverInput.Idle, double.NaN, rocky));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RoverPlanetRules.Step(state, RoverInput.Idle, 0.0, rocky));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RoverPlanetRules.Step(state, RoverInput.Idle, RoverConfig.Default.MaxStepSeconds + 0.01, rocky));
    }

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void Step_IsDeterministic_ForIdenticalInputsOnEveryBiome(PlanetType type)
    {
        RoverContext context = RoverTestKit.CreateContext(type, siteSeed: 0xA11CEUL);
        RoverPlanetState first = RoverPlanetState.Create(type, 0UL);
        RoverPlanetState second = RoverPlanetState.Create(type, 0UL);
        Assert.True(RoverPlanetRules.Deploy(first, context).Success);
        Assert.True(RoverPlanetRules.Deploy(second, context).Success);

        var input = new RoverInput(0.8, 0.25, 0.0, true, false);
        for (int i = 0; i < 600; i++)
        {
            RoverPlanetStepResult a = RoverPlanetRules.Step(first, input, RoverTestKit.Tick, context);
            RoverPlanetStepResult b = RoverPlanetRules.Step(second, input, RoverTestKit.Tick, context);
            Assert.Equal(a.Valid, b.Valid);
            Assert.Equal(a.Base.SpeedKmH, b.Base.SpeedKmH);
            Assert.Equal(a.DustLoad01, b.DustLoad01);
            Assert.Equal(a.HazardBatteryDrain, b.HazardBatteryDrain);
            Assert.Equal(a.BurrowDepthMeters, b.BurrowDepthMeters);
        }

        Assert.Equal(
            RoverPlanetSerialization.ToJson(first),
            RoverPlanetSerialization.ToJson(second));
    }

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void Step_KeepsBatteryHullAndPositionInsidePhysicalBounds(PlanetType type)
    {
        RoverContext context = RoverTestKit.CreateContext(type, siteSeed: 0xB0BUL);
        RoverPlanetState state = RoverPlanetState.Create(type, 0UL);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);
        var input = new RoverInput(1.0, -0.4, 0.0, true, false);

        for (int i = 0; i < 900; i++)
        {
            RoverPlanetStepResult result = RoverPlanetRules.Step(state, input, RoverTestKit.Tick, context);
            Assert.True(result.Valid);
            Assert.InRange(state.Rover.BatteryCharge, 0.0, state.Rover.BatteryCapacity);
            Assert.InRange(state.Rover.HullPercent, 0.0, RoverState.MaxDurabilityPercent);
            Assert.InRange(state.DustLoad01, 0.0, RoverPlanetState.MaxDustLoad01);
            Assert.InRange(result.HazardIntensity, RoverPlanetRules.MinHazardIntensity, RoverPlanetRules.MaxHazardIntensity);
            Assert.True(state.Rover.DistanceFromShipKm <= RoverConfig.Default.SiteRadiusKm + 1e-9);
            Assert.True(double.IsFinite(state.Rover.X));
            Assert.True(double.IsFinite(state.Rover.Z));
            Assert.True(Math.Abs(state.Rover.SpeedKmH) <= result.Base.SlopeSpeedLimitKmH + RoverConfig.Default.MaxReverseSpeedKmH + 1e-6);
        }
    }

    [Fact]
    public void HazardBatteryDrain_IsMitigatedByKits_AndBatteryUpgrade()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Volcanic, siteSeed: 0xC0FFEEUL);
        RoverPlanetState bare = RoverPlanetState.Create(PlanetType.Volcanic);
        RoverPlanetState kitted = RoverPlanetState.Create(PlanetType.Volcanic);
        Assert.True(RoverPlanetRules.Deploy(bare, context).Success);
        Assert.True(RoverPlanetRules.Deploy(
            kitted,
            context,
            RoverPlanetKit.ThermalShell | RoverPlanetKit.DustFilter).Success);
        Assert.True(RoverSystem.ApplyUpgrade(kitted.Rover, RoverUpgrade.Battery).Success);
        kitted.Rover.BatteryCharge = kitted.Rover.BatteryCapacity;

        double bareBattery = bare.Rover.BatteryCharge;
        double bareHull = bare.Rover.HullPercent;
        for (int i = 0; i < 900; i++)
        {
            RoverPlanetRules.Step(bare, RoverInput.Idle, RoverTestKit.Tick, context);
            RoverPlanetRules.Step(kitted, RoverInput.Idle, RoverTestKit.Tick, context);
        }

        Assert.True(bare.Rover.BatteryCharge > 0.0);
        Assert.True(kitted.Rover.BatteryCharge > bare.Rover.BatteryCharge,
            $"Навески должны экономить батарею: bare={bare.Rover.BatteryCharge}, kitted={kitted.Rover.BatteryCharge}");
        Assert.True(kitted.Rover.HullPercent > bare.Rover.HullPercent,
            $"Навески должны защищать корпус: bare={bare.Rover.HullPercent}, kitted={kitted.Rover.HullPercent}");
        Assert.True(bare.Rover.HullPercent > 80.0);
        Assert.True(bare.BurrowCycles == 0);
        Assert.True(bare.Rover.BatteryCharge < bareBattery);
        Assert.True(bare.Rover.HullPercent < bareHull);
        Assert.True(bare.HazardExposureSeconds > 10.0);
    }

    [Fact]
    public void HazardBattery_NeverGoesNegative_AndSetsUnpowered()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Radioactive, siteSeed: 0xDEADBEEFUL);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Radioactive);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);
        var input = new RoverInput(1.0, 0.2, 0.0, true, false);

        bool sawUnpowered = false;
        for (int i = 0; i < 12_000; i++)
        {
            RoverPlanetRules.Step(state, input, RoverTestKit.Tick, context);
            Assert.InRange(state.Rover.BatteryCharge, 0.0, state.Rover.BatteryCapacity);
            if (state.Rover.Condition == RoverCondition.Unpowered)
            {
                sawUnpowered = true;
            }

            if (state.Rover.HullPercent <= 0.0)
            {
                break;
            }
        }

        Assert.True(sawUnpowered, "Долгая поездка с фарами должна разрядить батарею до Unpowered.");
        Assert.True(state.Rover.HullPercent > 0.0);
    }

    [Fact]
    public void Return_RequiresShipZoneSamePlanetAndDeployment()
    {
        RoverContext rocky = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Rocky);

        RoverResult notDeployed = RoverPlanetRules.Return(state, rocky);
        Assert.False(notDeployed.Success);
        Assert.Equal(RoverErrorCode.NotDeployed, notDeployed.Code);

        Assert.True(RoverPlanetRules.Deploy(state, rocky).Success);
        var throttle = new RoverInput(1.0, 0.0, 0.0, false, false);
        RoverTestKit.StepMany(state.Rover, throttle, rocky, 900);
        Assert.True(state.Rover.DistanceFromShipKm > RoverConfig.Default.ShipReturnRadiusKm);

        RoverResult far = RoverPlanetRules.Return(state, rocky);
        Assert.False(far.Success);
        Assert.Equal(RoverErrorCode.NotAtShip, far.Code);

        RoverContext other = RoverTestKit.CreateContext(PlanetType.Oceanic);
        RoverResult wrongPlanet = RoverPlanetRules.Return(state, other);
        Assert.False(wrongPlanet.Success);
        Assert.Equal(RoverErrorCode.WrongPlanet, wrongPlanet.Code);

        Assert.True(RoverSystem.ReturnToShip(state.Rover).Success);
        RoverResult home = RoverPlanetRules.Return(state, rocky);
        Assert.True(home.Success, home.Message);
        Assert.False(state.Deployed);
        Assert.Equal(0.0, state.DustLoad01);
        Assert.Equal(0.0, state.BurrowDepthMeters);
        Assert.True(RoverSystem.IsAtShip(state.Rover));
        Assert.True(home.Message.Contains("возвращён", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void Cargo_IsNeverLostWhenDeployingOnAnyBiome(PlanetType type)
    {
        RoverContext context = RoverTestKit.CreateContext(type);
        RoverPlanetState state = RoverPlanetState.Create(type);
        Assert.True(RoverSystem.ApplyUpgrade(state.Rover, RoverUpgrade.CargoRack).Success);
        Assert.True(RoverSystem.AddCargo(state.Rover, ItemDefs.StoneId, 3).Success);
        int slotsBefore = state.Rover.Cargo.CapacitySlots;
        double weightBefore = state.Rover.Cargo.MaxWeightKg;
        int stonesBefore = state.Rover.Cargo.CountOf(ItemDefs.StoneId);

        Assert.True(RoverPlanetRules.Deploy(state, context).Success);

        Assert.Equal(stonesBefore, state.Rover.Cargo.CountOf(ItemDefs.StoneId));
        Assert.True(state.Rover.Cargo.CapacitySlots >= slotsBefore);
        Assert.True(state.Rover.Cargo.MaxWeightKg >= weightBefore);
        Assert.True(state.Rover.Cargo.WeightKg > 0.0);

        int expectedBonus = type is PlanetType.Desert or PlanetType.Ice or PlanetType.Oceanic ? 1 : 0;
        Assert.Equal(slotsBefore + expectedBonus, state.Rover.Cargo.CapacitySlots);
        if (type is PlanetType.Desert or PlanetType.Ice)
        {
            Assert.True(state.Rover.Cargo.MaxWeightKg > weightBefore);
        }
    }

    [Fact]
    public void Burrow_DepthRespectsLimitAndMatchesCompletedCycles()
    {
        ulong seed = FindSeedWithSufficientTier(PlanetType.Rocky, ToolTier.MkII, cycles: 1);
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky, siteSeed: seed);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Rocky);
        Assert.True(RoverSystem.ApplyUpgrade(state.Rover, RoverUpgrade.Drill).Success);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);

        double limit = RoverPlanetRules.GetBurrowLimitMeters(state);
        double perCycle = RoverPlanetRules.BurrowPerCycleMeters * RoverPlanetCatalog.Get(PlanetType.Rocky).BurrowFactor;
        var drill = new RoverInput(0.0, 0.0, 0.0, false, true);
        for (int i = 0; i < 600; i++)
        {
            RoverPlanetRules.Step(state, drill, RoverTestKit.Tick, context);
            Assert.InRange(state.BurrowDepthMeters, 0.0, limit + 1e-9);
            double expected = Math.Min(limit, state.BurrowCycles * perCycle);
            RoverTestKit.Close(expected, state.BurrowDepthMeters, 1e-9);
        }

        Assert.True(state.BurrowCycles >= 1, "Бур должен завершить хотя бы один цикл.");
        Assert.True(state.DustLoad01 > 0.0);
    }

    [Fact]
    public void BurrowLimit_FromRestoredState_BlocksDrillAndReportsReason()
    {
        ulong seed = FindSeedWithSufficientTier(PlanetType.Desert, ToolTier.MkII, cycles: 1);
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Desert, siteSeed: seed);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Desert);
        Assert.True(RoverSystem.ApplyUpgrade(state.Rover, RoverUpgrade.Drill).Success);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);
        Assert.True(RoverPlanetRules.InstallKit(state, RoverPlanetKit.DeepAuger).Success);

        RoverPlanetSaveState save = RoverPlanetSerialization.Capture(state);
        save.BurrowDepthMeters = 999.0;
        RoverPlanetState restored = RoverPlanetSerialization.FromSave(save);
        double limit = RoverPlanetRules.GetBurrowLimitMeters(restored);
        Assert.Equal(limit, restored.BurrowDepthMeters, 9);
        Assert.True(RoverPlanetRules.IsBurrowLimitReached(restored));

        RoverPlanetStepResult result = RoverPlanetRules.Step(
            restored,
            new RoverInput(0.0, 0.0, 0.0, false, true),
            RoverTestKit.Tick,
            context);

        Assert.True(result.Valid);
        Assert.True(result.BurrowLimitReached);
        Assert.False(result.Base.Drill.CycleCompleted);
        Assert.Contains("выработан", result.Message, StringComparison.Ordinal);
        Assert.Equal(limit, restored.BurrowDepthMeters, 9);

        RoverPlanetHudData hud = RoverPlanetHud.Build(restored);
        Assert.True(hud.BurrowLimitReached);
        Assert.Equal(1.0, hud.BurrowProgress01, 9);
    }

    [Fact]
    public void Dust_AccumulatesAndDustFilterReducesIt()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Desert, siteSeed: 0x2EEDUL);
        RoverPlanetState bare = RoverPlanetState.Create(PlanetType.Desert);
        RoverPlanetState filtered = RoverPlanetState.Create(PlanetType.Desert);
        Assert.True(RoverPlanetRules.Deploy(bare, context).Success);
        Assert.True(RoverPlanetRules.Deploy(filtered, context, RoverPlanetKit.DustFilter).Success);

        var input = new RoverInput(1.0, 0.0, 0.0, false, false);
        for (int i = 0; i < 900; i++)
        {
            RoverPlanetRules.Step(bare, input, RoverTestKit.Tick, context);
            RoverPlanetRules.Step(filtered, input, RoverTestKit.Tick, context);
        }

        Assert.True(bare.DustLoad01 > 0.0);
        Assert.True(filtered.DustLoad01 < bare.DustLoad01);
        Assert.InRange(filtered.DustLoad01, 0.0, RoverPlanetState.MaxDustLoad01);
        Assert.True(filtered.DustPercent < bare.DustPercent);

        RoverConfig bareConfig = RoverPlanetRules.GetEffectiveConfig(bare);
        RoverConfig filteredConfig = RoverPlanetRules.GetEffectiveConfig(filtered);
        Assert.True(bareConfig.BaseGrip <= filteredConfig.BaseGrip);
    }

    [Fact]
    public void ClearDust_RequiresShipAndClearsAccumulatedDust()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Desert, siteSeed: 0x3EEDUL);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Desert);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);
        var throttle = new RoverInput(1.0, 0.0, 0.0, false, false);
        for (int i = 0; i < 900; i++)
        {
            RoverPlanetRules.Step(state, throttle, RoverTestKit.Tick, context);
        }

        RoverResult far = RoverPlanetRules.ClearDust(state);
        Assert.False(far.Success);
        Assert.Equal(RoverErrorCode.NotAtShip, far.Code);

        Assert.True(RoverSystem.ReturnToShip(state.Rover).Success);
        double dustBefore = state.DustLoad01;
        Assert.True(dustBefore > 0.0);
        RoverResult cleared = RoverPlanetRules.ClearDust(state);
        Assert.True(cleared.Success, cleared.Message);
        Assert.Equal(0.0, state.DustLoad01);

        RoverResult again = RoverPlanetRules.ClearDust(state);
        Assert.False(again.Success);
        Assert.Equal(RoverErrorCode.AlreadyAtMaximum, again.Code);
    }

    [Fact]
    public void Kits_InstallOnce_AndRejectUnknownOrCombinedFlags()
    {
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Ice);

        Assert.True(RoverPlanetRules.InstallKit(state, RoverPlanetKit.ThermalShell).Success);
        Assert.True(state.Kits.HasFlag(RoverPlanetKit.ThermalShell));

        RoverResult again = RoverPlanetRules.InstallKit(state, RoverPlanetKit.ThermalShell);
        Assert.False(again.Success);
        Assert.Equal(RoverErrorCode.AlreadyInstalled, again.Code);

        Assert.Equal(
            RoverErrorCode.UnknownUpgrade,
            RoverPlanetRules.InstallKit(state, RoverPlanetKit.None).Code);
        Assert.Equal(
            RoverErrorCode.UnknownUpgrade,
            RoverPlanetRules.InstallKit(state, (RoverPlanetKit)2048).Code);
        Assert.Equal(
            RoverErrorCode.UnknownUpgrade,
            RoverPlanetRules.InstallKit(state, RoverPlanetKit.ThermalShell | RoverPlanetKit.DustFilter).Code);

        foreach (RoverPlanetKit kit in new[]
                 {
                     RoverPlanetKit.DustFilter,
                     RoverPlanetKit.RadiationLiner,
                     RoverPlanetKit.AcidCoating,
                     RoverPlanetKit.DeepAuger,
                 })
        {
            Assert.True(RoverPlanetRules.InstallKit(state, kit).Success);
        }

        Assert.Equal(RoverPlanetKit.All, state.Kits);
        Assert.Equal(5, RoverPlanetHud.KitNames(RoverPlanetKit.All).Count);
    }

    [Fact]
    public void HazardIntensity_IsDeterministicAndBounded()
    {
        double first = RoverPlanetRules.GetHazardIntensity(0x1234UL, 0.0);
        double second = RoverPlanetRules.GetHazardIntensity(0x1234UL, 0.0);
        Assert.Equal(first, second);
        Assert.InRange(first, RoverPlanetRules.MinHazardIntensity, RoverPlanetRules.MaxHazardIntensity);
        Assert.Equal(first, RoverPlanetRules.GetHazardIntensity(0x1234UL, double.NaN));

        bool anyDifferent = false;
        for (int bucket = 1; bucket <= 8; bucket++)
        {
            double value = RoverPlanetRules.GetHazardIntensity(0x1234UL, bucket * RoverPlanetRules.HazardBucketSeconds);
            Assert.InRange(value, RoverPlanetRules.MinHazardIntensity, RoverPlanetRules.MaxHazardIntensity);
            anyDifferent |= Math.Abs(value - first) > 1e-9;
        }

        Assert.True(anyDifferent, "Волна опасностей должна меняться по времени.");
        double baseValue = RoverPlanetRules.GetHazardIntensity(0x1234UL, 0.0);
        bool seedVariation = false;
        for (ulong seed = 1; seed <= 32; seed++)
        {
            seedVariation |= Math.Abs(RoverPlanetRules.GetHazardIntensity(seed, 0.0) - baseValue) > 1e-9;
        }

        Assert.True(seedVariation, "Волна опасностей должна зависеть от сида площадки.");
    }

    [Fact]
    public void HazardMitigation_CoversEveryChannelAndKit()
    {
        foreach (RoverBiomeHazard channel in RoverPlanetRules.HazardChannels)
        {
            double noKit = RoverPlanetRules.GetHazardMitigation(RoverPlanetKit.None, channel);
            Assert.Equal(1.0, noKit);

            RoverPlanetKit covering = channel switch
            {
                RoverBiomeHazard.Dust or RoverBiomeHazard.Ash or RoverBiomeHazard.Silt => RoverPlanetKit.DustFilter,
                RoverBiomeHazard.Heat or RoverBiomeHazard.Cold => RoverPlanetKit.ThermalShell,
                RoverBiomeHazard.Spore or RoverBiomeHazard.Acid or RoverBiomeHazard.Toxic => RoverPlanetKit.AcidCoating,
                _ => RoverPlanetKit.RadiationLiner,
            };
            Assert.Equal(
                RoverPlanetRules.MitigatedHazardFactor,
                RoverPlanetRules.GetHazardMitigation(covering, channel));
        }

        Assert.Equal(
            1.0,
            RoverPlanetRules.GetHazardMitigation(RoverPlanetKit.All, RoverBiomeHazard.None));
    }

    [Fact]
    public void Clone_SeparatesSurfaceStateAndRoverCargo()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Jungle, siteSeed: 0x777UL);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Jungle);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);
        RoverSystem.AddCargo(state.Rover, ItemDefs.StoneId, 1);
        var input = new RoverInput(1.0, 0.0, 0.0, false, false);
        for (int i = 0; i < 300; i++)
        {
            RoverPlanetRules.Step(state, input, RoverTestKit.Tick, context);
        }

        RoverPlanetState copy = state.Clone();
        Assert.True(copy.Deployed);
        Assert.Equal(state.DustLoad01, copy.DustLoad01, 9);
        Assert.Equal(state.BurrowCycles, copy.BurrowCycles);
        RoverSystem.AddCargo(copy.Rover, ItemDefs.StoneId, 1);
        copy.Rover.X = 1.5;
        for (int i = 0; i < 180; i++)
        {
            RoverPlanetRules.Step(copy, input, RoverTestKit.Tick, context);
        }

        Assert.True(copy.DustLoad01 > state.DustLoad01);
        Assert.Equal(1, state.Rover.Cargo.CountOf(ItemDefs.StoneId));
        Assert.Equal(2, copy.Rover.Cargo.CountOf(ItemDefs.StoneId));
        Assert.True(copy.Rover.X > 1.4);
        Assert.True(state.Rover.X < 1.4);
        Assert.NotEqual(copy.ElapsedSeconds, state.ElapsedSeconds);
    }

    [Fact]
    public void Hud_ReflectsRoverCondition_AndDeployment()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Volcanic, siteSeed: 0x10UL);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Volcanic);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);

        state.Rover.BatteryCharge = 0.0;
        state.Rover.Condition = RoverCondition.Unpowered;
        Assert.Contains("БАТАРЕЯ ПУСТА", RoverPlanetHud.Build(state).StatusLine);

        state.Rover.Condition = RoverCondition.RolledOver;
        Assert.Contains("ОПРОКИНУТ", RoverPlanetHud.Build(state).StatusLine);

        state.Rover.Condition = RoverCondition.Wrecked;
        Assert.Contains("РАЗРУШЕН", RoverPlanetHud.Build(state).StatusLine);

        Assert.False(RoverPlanetRules.Return(state, context).Success);
        Assert.True(state.Deployed);
    }

    private static ulong FindSeedWithSufficientTier(PlanetType type, ToolTier tier, int cycles = 1)
    {
        for (ulong seed = 1; seed <= 2_000; seed++)
        {
            bool ok = true;
            for (int cycle = 0; cycle < cycles && ok; cycle++)
            {
                BiomeResourceRoll? roll = RoverSystem.RollDrillResource(type, seed, 0.0, 0.0, tier, cycle);
                ok = roll is not null && roll.TierSufficient;
            }

            if (ok)
            {
                return seed;
            }
        }

        throw new InvalidOperationException("Не найден сид с подходящим тиром.");
    }
}