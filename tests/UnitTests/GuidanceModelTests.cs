using System;
using System.Globalization;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Unit-тесты режима «СДВГ» (ведение за ручки): выбор шага в хабе и полёте, тексты под устройство,
/// дистанции, проекция маркера/стрелки у края, настройка <see cref="GameSettings.AdhdMode"/> и
/// заготовка сюжетного предложения «Отключить ведение за ручки».
/// </summary>
public sealed class GuidanceModelTests
{
    private static HubGuidanceInput HubInput(
        bool enabled = true,
        bool hasActiveMission = false,
        bool hasPendingOffer = false,
        bool hasOffers = true,
        bool modalOpen = false,
        bool launching = false,
        bool hasTarget = true,
        double playerX = 0.0,
        double playerZ = 0.0,
        double targetX = 10.0,
        double targetZ = 0.0,
        string targetLabel = "Терминал контрактов",
        bool inRange = false,
        InputDeviceKind device = InputDeviceKind.KeyboardMouse,
        bool asciiOnly = false) => new()
    {
        Enabled = enabled,
        DockedMode = false,
        HasActiveMission = hasActiveMission,
        HasPendingOffer = hasPendingOffer,
        HasOffers = hasOffers,
        ModalOpen = modalOpen,
        Launching = launching,
        HasTarget = hasTarget,
        PlayerX = playerX,
        PlayerZ = playerZ,
        TargetX = targetX,
        TargetZ = targetZ,
        TargetLabel = targetLabel,
        InRange = inRange,
        Device = device,
        AsciiOnly = asciiOnly,
    };

    private static FlightGuidanceInput FlightInput(
        bool enabled = true,
        bool hasTarget = true,
        bool targetIsStation = false,
        int targetBodyIndex = 1,
        string targetName = "Аврора",
        PlanetType targetPlanetType = PlanetType.Rocky,
        double targetDistanceAu = 1.0,
        double targetApproachRadiusAu = 0.01,
        double stationDistanceAu = 1.0,
        double stationDockAssistRadiusAu = 0.5,
        bool canAutoNav = true,
        bool autoNavActive = false,
        bool supercruise = false,
        bool dockedStation = false,
        LandingPhase landingPhase = LandingPhase.None,
        bool landingCancellable = true,
        int landingBodyIndex = -1,
        bool surfaceWalking = false,
        CascadeDrivePhase cascadePhase = CascadeDrivePhase.Idle,
        bool landingFuelEnough = true,
        bool missionReadyToReport = false,
        bool destroyed = false,
        InputDeviceKind device = InputDeviceKind.KeyboardMouse) => new()
    {
        Enabled = enabled,
        Destroyed = destroyed,
        DockedStation = dockedStation,
        StationName = "Тихая Пристань",
        HasStation = true,
        StationDistanceAu = stationDistanceAu,
        StationCaptureRadiusAu = 0.05,
        StationDockAssistRadiusAu = stationDockAssistRadiusAu,
        CanAutoNav = canAutoNav,
        CanSupercruise = canAutoNav,
        AutoNavActive = autoNavActive,
        Supercruise = supercruise,
        CascadePhase = cascadePhase,
        LandingPhase = landingPhase,
        LandingCancellable = landingCancellable,
        LandingBodyIndex = landingBodyIndex,
        SurfaceWalking = surfaceWalking,
        HasTarget = hasTarget,
        TargetIsStation = targetIsStation,
        TargetBodyIndex = targetIsStation ? -1 : targetBodyIndex,
        TargetName = targetIsStation ? "Тихая Пристань" : targetName,
        TargetPlanetType = targetPlanetType,
        TargetDistanceAu = targetDistanceAu,
        TargetApproachRadiusAu = targetApproachRadiusAu,
        LandingFuelEnough = landingFuelEnough,
        MissionReadyToReport = missionReadyToReport,
        Device = device,
    };

    // ------------------------------------------------------------------ Настройки

    [Fact]
    public void Settings_AdhdMode_DefaultsTrue_AndOldJsonStaysTrue()
    {
        var defaults = new GameSettings();
        Assert.True(defaults.AdhdMode);

        Assert.True(GameSettings.TryFromJson("""{"muted":true,"controls":{"invertFlightY":true}}""", out GameSettings old));
        Assert.True(old.AdhdMode);
        Assert.True(old.Muted);
        Assert.True(old.Controls.InvertFlightY);

        Assert.True(GameSettings.TryFromJson("{}", out GameSettings empty));
        Assert.True(empty.AdhdMode);
    }

    [Fact]
    public void Settings_AdhdModeOff_RoundTripsAndClones()
    {
        var settings = new GameSettings { AdhdMode = false, MasterVolume = 0.5f };
        Assert.True(GameSettings.TryFromJson(settings.ToJson(), out GameSettings loaded));
        Assert.False(loaded.AdhdMode);
        Assert.Equal(0.5f, loaded.MasterVolume, 3);

        GameSettings copy = settings.Clone();
        Assert.False(copy.AdhdMode);
        settings.AdhdMode = true;
        Assert.False(copy.AdhdMode);
        Assert.True(settings.AdhdMode);
    }

    [Fact]
    public void GuidanceTexts_ExposeStoryHandoffOffer()
    {
        Assert.Equal("Отключить ведение за ручки", GuidanceTexts.StoryDisableOfferTitle);
        Assert.Contains("Отключить ведение за ручки", GuidanceTexts.StoryOfferLine(enabled: true));
        Assert.Contains("выключено", GuidanceTexts.StoryOfferLine(enabled: false));
        Assert.Equal("Режим СДВГ: вкл", GuidanceTexts.ModeLabel(true));
        Assert.Equal("Режим СДВГ: выкл", GuidanceTexts.ModeLabel(false));
        Assert.Equal("2.4 м", GuidanceTexts.FormatMeters(2.4));
        Assert.Equal("12 м", GuidanceTexts.FormatMeters(12.3));
        Assert.Equal("—", GuidanceTexts.FormatMeters(double.NaN));
    }

    // ------------------------------------------------------------------ Хаб станции

    [Fact]
    public void Hub_NoContract_GuidesToMissionTerminal()
    {
        GuidanceState state = HubGuidance.Evaluate(HubInput(targetX: -10.55, targetZ: -1.72));

        Assert.Equal(GuidancePhase.Hub, state.Phase);
        Assert.Equal(HubGuidanceStep.TakeContract, state.HubStep);
        Assert.Equal(HubGuidance.MissionTerminalId, state.DestinationId);
        Assert.StartsWith("Следующий шаг: ", state.BarText);
        Assert.Contains("[E] Терминал контрактов", state.BarText);
        Assert.EndsWith(" м", state.DistanceText);
        Assert.Contains("Терминал контрактов", state.MarkerLabel);
        Assert.False(state.HighlightInteractable);
    }

    [Fact]
    public void Hub_EmptyBoard_GuidesToClerk()
    {
        GuidanceState state = HubGuidance.Evaluate(HubInput(hasOffers: false, targetLabel: "Беседовать: клерк контрактов"));

        Assert.Equal(HubGuidanceStep.TakeContract, state.HubStep);
        Assert.Equal(HubGuidance.ClerkId, state.DestinationId);
        Assert.Contains("клерк", state.StepTitle);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Hub_ContractAcceptedOrActive_GuidesToBoardingGate(bool active, bool pending)
    {
        GuidanceState state = HubGuidance.Evaluate(HubInput(
            hasActiveMission: active,
            hasPendingOffer: pending,
            targetLabel: "Сесть на корабль",
            targetX: 12.9,
            targetZ: -0.5));

        Assert.Equal(HubGuidanceStep.GoToShip, state.HubStep);
        Assert.Equal(HubGuidance.BoardingGateId, state.DestinationId);
        Assert.Contains("шлюзу", state.BarText);
        Assert.Contains("[E] Сесть на корабль", state.BarText);
    }

    [Fact]
    public void Hub_InRangeAndDeviceGlyphs_UpdateBarText()
    {
        GuidanceState keyboard = HubGuidance.Evaluate(HubInput(inRange: true));
        Assert.True(keyboard.HighlightInteractable);
        Assert.Contains("нажмите [E] — Терминал контрактов", keyboard.BarText);

        GuidanceState xbox = HubGuidance.Evaluate(HubInput(inRange: true, device: InputDeviceKind.GamepadXbox));
        Assert.Contains("нажмите (A) — Терминал контрактов", xbox.BarText);

        GuidanceState ps = HubGuidance.Evaluate(HubInput(device: InputDeviceKind.GamepadPlayStation));
        Assert.Contains("✕", ps.BarText);
    }

    [Fact]
    public void Hub_DisabledOrBlocked_HidesGuidance()
    {
        Assert.False(HubGuidance.Evaluate(HubInput(enabled: false)).Visible);
        Assert.False(HubGuidance.Evaluate(HubInput(modalOpen: true)).Visible);
        Assert.False(HubGuidance.Evaluate(HubInput(launching: true)).Visible);
        Assert.False(HubGuidance.Evaluate(HubInput(hasTarget: false)).Visible);
        Assert.Equal(string.Empty, HubGuidance.Evaluate(HubInput(enabled: false)).BarText);
    }

    [Fact]
    public void Hub_Deterministic_SameInputSameState()
    {
        HubGuidanceInput input = HubInput(targetX: -3.0, targetZ: 7.0, device: InputDeviceKind.GamepadXbox);
        Assert.Equal(HubGuidance.Evaluate(input), HubGuidance.Evaluate(input));
    }

    // ------------------------------------------------------------------ Полёт

    [Fact]
    public void Flight_Disabled_HidesEverything()
    {
        GuidanceState state = FlightGuidance.Evaluate(FlightInput(enabled: false));
        Assert.Equal(GuidancePhase.Disabled, state.Phase);
        Assert.False(state.Visible);
        Assert.Equal(string.Empty, state.BarText);
        Assert.Equal(GuidanceDestinationKind.None, state.DestinationKind);
    }

    [Fact]
    public void Flight_NoTarget_AsksToSelectTarget()
    {
        GuidanceState state = FlightGuidance.Evaluate(FlightInput(hasTarget: false));

        Assert.Equal(FlightGuidanceStep.SelectTarget, state.FlightStep);
        Assert.Equal(GuidanceDestinationKind.None, state.DestinationKind);
        Assert.Contains("[T] — следующая цель", state.ActionHint);
        Assert.Contains("[Tab] — карта", state.ActionHint);
        Assert.StartsWith("Следующий шаг: Выберите цель", state.BarText);

        GuidanceState xbox = FlightGuidance.Evaluate(FlightInput(hasTarget: false, device: InputDeviceKind.GamepadXbox));
        Assert.Contains("(D↑)", xbox.ActionHint);
    }

    [Fact]
    public void Flight_PlanetFar_GuidesWithAutopilotOrFrontierThrust()
    {
        GuidanceState classic = FlightGuidance.Evaluate(FlightInput(targetDistanceAu: 1.0));
        Assert.Equal(FlightGuidanceStep.PlanetApproach, classic.FlightStep);
        Assert.Equal(GuidanceDestinationKind.Body, classic.DestinationKind);
        Assert.Equal(1, classic.DestinationBodyIndex);
        Assert.Contains("Летите к планете «Аврора»", classic.StepTitle);
        Assert.Contains("[N] — автопилот", classic.ActionHint);
        Assert.Contains("[T] — цель", classic.ActionHint);
        Assert.Contains("Аврора", classic.MarkerLabel);
        Assert.Contains("а.е.", classic.DistanceText);
        Assert.False(classic.HighlightInteractable);

        GuidanceState frontier = FlightGuidance.Evaluate(FlightInput(targetDistanceAu: 1.0, canAutoNav: false));
        Assert.Equal(FlightGuidanceStep.PlanetApproach, frontier.FlightStep);
        Assert.DoesNotContain("[N]", frontier.ActionHint);
        Assert.Contains("смещение", frontier.ActionHint);
        Assert.DoesNotContain("— посадка", frontier.ActionHint);
    }

    [Fact]
    public void Flight_Supercruise_MentionsCruiseToggle()
    {
        GuidanceState state = FlightGuidance.Evaluate(FlightInput(supercruise: true, targetDistanceAu: 1.0));
        Assert.Equal(FlightGuidanceStep.PlanetApproach, state.FlightStep);
        Assert.Contains("[X] — снять суперкруиз", state.ActionHint);
        Assert.Contains("[N] — автопилот", state.ActionHint);
    }

    [Fact]
    public void Flight_PlanetInApproachCorridor_GuidesToLand()
    {
        GuidanceState ready = FlightGuidance.Evaluate(FlightInput(targetDistanceAu: 0.005, targetApproachRadiusAu: 0.01));
        Assert.Equal(FlightGuidanceStep.PlanetLand, ready.FlightStep);
        Assert.Contains("[F] — посадка", ready.ActionHint);
        Assert.True(ready.HighlightInteractable);
        Assert.Equal(GuidanceDestinationKind.Body, ready.DestinationKind);

        GuidanceState noFuel = FlightGuidance.Evaluate(FlightInput(
            targetDistanceAu: 0.005,
            targetApproachRadiusAu: 0.01,
            landingFuelEnough: false));
        Assert.Equal(FlightGuidanceStep.PlanetLand, noFuel.FlightStep);
        Assert.Contains("топлива", noFuel.ActionHint);
        Assert.DoesNotContain("[F] — посадка", noFuel.ActionHint);
    }

    [Fact]
    public void Flight_GasGiant_NoLanding()
    {
        GuidanceState state = FlightGuidance.Evaluate(FlightInput(
            targetPlanetType: PlanetType.GasGiant,
            targetDistanceAu: 0.001,
            targetApproachRadiusAu: 0.01));
        Assert.Equal(FlightGuidanceStep.GasGiant, state.FlightStep);
        Assert.Contains("посадка невозможна", state.ActionHint);
        Assert.Contains("[T] — другая цель", state.ActionHint);
        Assert.Equal(GuidanceDestinationKind.Body, state.DestinationKind);
    }

    [Fact]
    public void Flight_StationApproachAndDock_RespectRadii()
    {
        GuidanceState approach = FlightGuidance.Evaluate(FlightInput(
            targetIsStation: true,
            stationDistanceAu: 1.0,
            targetDistanceAu: 1.0));
        Assert.Equal(FlightGuidanceStep.StationApproach, approach.FlightStep);
        Assert.Equal(GuidanceDestinationKind.Station, approach.DestinationKind);
        Assert.Equal(-1, approach.DestinationBodyIndex);
        Assert.Contains("Станция «Тихая Пристань»", approach.MarkerLabel);
        Assert.Contains("[N] — автопилот", approach.ActionHint);

        GuidanceState assist = FlightGuidance.Evaluate(FlightInput(
            targetIsStation: true,
            stationDistanceAu: 0.25,
            stationDockAssistRadiusAu: 0.5));
        Assert.Equal(FlightGuidanceStep.StationDockAssist, assist.FlightStep);
        Assert.Contains("[G] — авто-доводка", assist.ActionHint);
        Assert.True(assist.HighlightInteractable);

        GuidanceState frontierAssistOff = FlightGuidance.Evaluate(FlightInput(
            targetIsStation: true,
            stationDistanceAu: 0.25,
            stationDockAssistRadiusAu: 0.0,
            canAutoNav: false));
        Assert.Equal(FlightGuidanceStep.StationApproach, frontierAssistOff.FlightStep);

        GuidanceState dock = FlightGuidance.Evaluate(FlightInput(
            targetIsStation: true,
            stationDistanceAu: 0.04));
        Assert.Equal(FlightGuidanceStep.StationDock, dock.FlightStep);
        Assert.Contains("[G] — стыковка", dock.ActionHint);
        Assert.True(dock.HighlightInteractable);
        Assert.Equal(GuidanceDestinationKind.Station, dock.DestinationKind);
    }

    [Fact]
    public void Flight_MissionReadyToReport_GuidesToStationEvenIfTargetIsPlanet()
    {
        GuidanceState assist = FlightGuidance.Evaluate(FlightInput(
            missionReadyToReport: true,
            stationDistanceAu: 0.2,
            targetName: "Аврора",
            targetDistanceAu: 1.0));
        Assert.Equal(FlightGuidanceStep.StationDockAssist, assist.FlightStep);
        Assert.Equal(GuidanceDestinationKind.Station, assist.DestinationKind);
        Assert.Contains("Тихая Пристань", assist.StepTitle);

        GuidanceState approach = FlightGuidance.Evaluate(FlightInput(
            missionReadyToReport: true,
            stationDistanceAu: 2.0));
        Assert.Equal(FlightGuidanceStep.StationApproach, approach.FlightStep);
        Assert.Equal(GuidanceDestinationKind.Station, approach.DestinationKind);
        Assert.Contains("Тихая Пристань", approach.MarkerLabel);
    }

    [Fact]
    public void Flight_AutoNavEngaged_ShowsCancelAndMarker()
    {
        GuidanceState body = FlightGuidance.Evaluate(FlightInput(autoNavActive: true, targetDistanceAu: 1.5));
        Assert.Equal(FlightGuidanceStep.AutoNavEngaged, body.FlightStep);
        Assert.Contains("[N] — отменить", body.ActionHint);
        Assert.Contains("Аврора", body.StepTitle);
        Assert.Equal(GuidanceDestinationKind.Body, body.DestinationKind);
        Assert.Equal(1, body.DestinationBodyIndex);
        Assert.Contains("Аврора", body.MarkerLabel);

        GuidanceState station = FlightGuidance.Evaluate(FlightInput(
            autoNavActive: true,
            targetIsStation: true,
            stationDistanceAu: 1.5));
        Assert.Equal(GuidanceDestinationKind.Station, station.DestinationKind);
        Assert.Contains("Тихая Пристань", station.MarkerLabel);
    }

    [Fact]
    public void Flight_DockedStation_ShowsExitToStationAndUndock()
    {
        GuidanceState state = FlightGuidance.Evaluate(FlightInput(dockedStation: true));
        Assert.Equal(FlightGuidanceStep.DockedAtStation, state.FlightStep);
        Assert.Equal(GuidanceDestinationKind.None, state.DestinationKind);
        Assert.Contains("[E] — выйти на станцию", state.ActionHint);
        Assert.Contains("[Shift] — отход", state.ActionHint);
        Assert.Contains("Тихая Пристань", state.StepTitle);
    }

    [Fact]
    public void Flight_LandingAndSurfaceStates_HaveStepText()
    {
        GuidanceState descent = FlightGuidance.Evaluate(FlightInput(
            landingPhase: LandingPhase.Descent,
            landingBodyIndex: 2));
        Assert.Equal(FlightGuidanceStep.LandingDescent, descent.FlightStep);
        Assert.Contains("[F] — отменить заход", descent.ActionHint);
        Assert.Equal(GuidanceDestinationKind.Body, descent.DestinationKind);
        Assert.Equal(2, descent.DestinationBodyIndex);

        GuidanceState descentLocked = FlightGuidance.Evaluate(FlightInput(
            landingPhase: LandingPhase.Descent,
            landingCancellable: false));
        Assert.Contains("Точка невозврата", descentLocked.ActionHint);

        GuidanceState takeoff = FlightGuidance.Evaluate(FlightInput(landingPhase: LandingPhase.Takeoff));
        Assert.Equal(FlightGuidanceStep.LandingTakeoff, takeoff.FlightStep);

        GuidanceState landed = FlightGuidance.Evaluate(FlightInput(
            landingPhase: LandingPhase.Landed,
            landingBodyIndex: 1));
        Assert.Equal(FlightGuidanceStep.LandedOnSurface, landed.FlightStep);
        Assert.Contains("[E] — выйти на поверхность", landed.ActionHint);
        Assert.Contains("[F] — взлёт", landed.ActionHint);

        GuidanceState walk = FlightGuidance.Evaluate(FlightInput(
            landingPhase: LandingPhase.Landed,
            surfaceWalking: true,
            landingBodyIndex: 1));
        Assert.Equal(FlightGuidanceStep.SurfaceWalk, walk.FlightStep);
        Assert.Contains("вернитесь к кораблю", walk.ActionHint);
    }

    [Fact]
    public void Flight_CascadeAndDestroyed_ShowStatus()
    {
        GuidanceState charging = FlightGuidance.Evaluate(FlightInput(cascadePhase: CascadeDrivePhase.Charging));
        Assert.Equal(FlightGuidanceStep.CascadeCharging, charging.FlightStep);
        Assert.Contains("[J] — отменить", charging.ActionHint);
        Assert.Equal(GuidanceDestinationKind.Body, charging.DestinationKind);
        Assert.Contains("Аврора", charging.MarkerLabel);

        GuidanceState transit = FlightGuidance.Evaluate(FlightInput(cascadePhase: CascadeDrivePhase.Stage2));
        Assert.Equal(FlightGuidanceStep.CascadeTransit, transit.FlightStep);
        Assert.Contains("Отмена недоступна", transit.ActionHint);
        Assert.Equal(GuidanceDestinationKind.Body, transit.DestinationKind);

        GuidanceState dead = FlightGuidance.Evaluate(FlightInput(destroyed: true));
        Assert.Equal(FlightGuidanceStep.Destroyed, dead.FlightStep);
        Assert.Contains("[Esc] — пауза", dead.ActionHint);
        Assert.Equal(GuidanceDestinationKind.None, dead.DestinationKind);
    }

    [Fact]
    public void Flight_FormatsInvariantUnderForeignCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            GuidanceState state = FlightGuidance.Evaluate(FlightInput(targetDistanceAu: 1.25));
            Assert.Contains("1.25", state.DistanceText);
            Assert.DoesNotContain(",", state.DistanceText);
            Assert.Equal(state, FlightGuidance.Evaluate(FlightInput(targetDistanceAu: 1.25)));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    // ------------------------------------------------------------------ Проекция маркера

    private static readonly GuidanceRect FlightRect = new(28.0, 64.0, 584.0, 236.0);

    [Fact]
    public void Projection_AheadMapsToCenter_AndRightUpMapsRightUp()
    {
        GuidanceMarker center = GuidanceProjection.Project(new GuidanceVec3(0.0, 0.0, 10.0), 78.0, 640.0, 480.0, FlightRect);
        Assert.True(center.OnScreen);
        Assert.False(center.Behind);
        Assert.Equal(320.0, center.X, 6);
        Assert.Equal(240.0, center.Y, 6);
        Assert.Equal(0.0, center.AngleRadians, 6);

        GuidanceMarker upperRight = GuidanceProjection.Project(new GuidanceVec3(5.0, 5.0, 10.0), 78.0, 640.0, 480.0, FlightRect);
        Assert.True(upperRight.OnScreen);
        Assert.True(upperRight.X > 320.0);
        Assert.True(upperRight.Y < 240.0);
        Assert.True(upperRight.AngleRadians < 0.0 && upperRight.AngleRadians > -Math.PI * 0.5);
    }

    [Fact]
    public void Projection_BehindClampsToBottomArrow()
    {
        GuidanceMarker marker = GuidanceProjection.Project(new GuidanceVec3(0.0, 0.0, -10.0), 78.0, 640.0, 480.0, FlightRect);
        Assert.False(marker.OnScreen);
        Assert.True(marker.Behind);
        Assert.Equal(320.0, marker.X, 6);
        Assert.Equal(300.0, marker.Y, 6);
        Assert.Equal(Math.PI * 0.5, marker.AngleRadians, 6);
    }

    [Fact]
    public void Projection_OffscreenFrontClampsToEdgeWithDeterministicAngle()
    {
        GuidanceMarker left = GuidanceProjection.Project(new GuidanceVec3(-100.0, 0.0, 1.0), 78.0, 640.0, 480.0, FlightRect);
        Assert.False(left.OnScreen);
        Assert.False(left.Behind);
        Assert.Equal(28.0, left.X, 6);
        Assert.Equal(240.0, left.Y, 6);
        Assert.Equal(Math.PI, Math.Abs(left.AngleRadians), 6);

        GuidanceMarker repeat = GuidanceProjection.Project(new GuidanceVec3(-100.0, 0.0, 1.0), 78.0, 640.0, 480.0, FlightRect);
        Assert.Equal(left, repeat);
    }

    [Fact]
    public void Projection_AllDirectionsStayInsideClampRect()
    {
        for (int deg = 0; deg < 360; deg += 15)
        {
            double rad = deg * Math.PI / 180.0;
            double x = Math.Cos(rad);
            double y = Math.Sin(rad);
            var front = new GuidanceVec3(x * 1000.0, y * 1000.0, 1.0);
            GuidanceMarker marker = GuidanceProjection.Project(front, 78.0, 640.0, 480.0, FlightRect);
            Assert.False(marker.OnScreen);
            Assert.InRange(marker.X, 28.0 - 1e-6, 612.0 + 1e-6);
            Assert.InRange(marker.Y, 64.0 - 1e-6, 300.0 + 1e-6);

            var behind = new GuidanceVec3(x, y, -5.0);
            GuidanceMarker back = GuidanceProjection.Project(behind, 78.0, 640.0, 480.0, FlightRect);
            Assert.False(back.OnScreen);
            Assert.True(back.Behind);
            Assert.InRange(back.X, 28.0 - 1e-6, 612.0 + 1e-6);
            Assert.InRange(back.Y, 64.0 - 1e-6, 300.0 + 1e-6);
        }
    }

    [Fact]
    public void Projection_ZeroAndNonFinite_DoNotThrow()
    {
        GuidanceMarker zero = GuidanceProjection.Project(new GuidanceVec3(0.0, 0.0, 0.0), 78.0, 640.0, 480.0, FlightRect);
        Assert.False(zero.OnScreen);
        Assert.True(zero.Behind);
        Assert.Equal(320.0, zero.X, 6);
        Assert.Equal(300.0, zero.Y, 6);

        GuidanceMarker nan = GuidanceProjection.Project(new GuidanceVec3(double.NaN, double.NaN, double.NaN), 78.0, 640.0, 480.0, FlightRect);
        Assert.False(nan.OnScreen);
        Assert.True(nan.Behind);
        Assert.True(double.IsFinite(nan.X) && double.IsFinite(nan.Y) && double.IsFinite(nan.AngleRadians));
    }
}
