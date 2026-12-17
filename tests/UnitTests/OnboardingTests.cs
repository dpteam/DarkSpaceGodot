using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Onboarding;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class AssistProfileTests
{
    [Fact]
    public void All_HasThreeProfilesInCanonicalOrderWithLabels()
    {
        Assert.Equal(3, AssistProfiles.All.Count);
        Assert.Equal(AssistProfileKind.Beginner, AssistProfiles.All[0].Kind);
        Assert.Equal(AssistProfileKind.Standard, AssistProfiles.All[1].Kind);
        Assert.Equal(AssistProfileKind.Veteran, AssistProfiles.All[2].Kind);
        Assert.Equal("Новичок", AssistProfiles.Get(AssistProfileKind.Beginner).Label);
        Assert.Equal("Стандарт", AssistProfiles.Get(AssistProfileKind.Standard).Label);
        Assert.Equal("Ветеран", AssistProfiles.Get(AssistProfileKind.Veteran).Label);
        Assert.All(AssistProfiles.All, profile =>
        {
            Assert.False(string.IsNullOrWhiteSpace(profile.Label));
            Assert.False(string.IsNullOrWhiteSpace(profile.Summary));
            Assert.True(profile.QuickTipDurationSeconds > 0.0);
            Assert.True(profile.CooldownScale > 0.0);
        });
    }

    [Fact]
    public void GetAndNormalize_InvalidKindFallBackToStandard()
    {
        Assert.Equal(AssistProfileKind.Standard, AssistProfiles.Get((AssistProfileKind)99).Kind);
        Assert.Equal(AssistProfileKind.Standard, AssistProfiles.NormalizeKind((AssistProfileKind)(-5)));
        Assert.Equal(AssistProfileKind.Beginner, AssistProfiles.NormalizeKind(AssistProfileKind.Beginner));
    }

    [Fact]
    public void Cycle_WrapsForwardAndBackward()
    {
        Assert.Equal(AssistProfileKind.Standard, AssistProfiles.Cycle(AssistProfileKind.Beginner, 1));
        Assert.Equal(AssistProfileKind.Veteran, AssistProfiles.Cycle(AssistProfileKind.Standard, 1));
        Assert.Equal(AssistProfileKind.Beginner, AssistProfiles.Cycle(AssistProfileKind.Veteran, 1));
        Assert.Equal(AssistProfileKind.Veteran, AssistProfiles.Cycle(AssistProfileKind.Beginner, -1));
        Assert.Equal(AssistProfileKind.Beginner, AssistProfiles.Cycle((AssistProfileKind)42, -1));
    }

    [Fact]
    public void Profiles_DifferInVerbosityAndHelpers()
    {
        AssistProfile beginner = AssistProfiles.Get(AssistProfileKind.Beginner);
        AssistProfile standard = AssistProfiles.Get(AssistProfileKind.Standard);
        AssistProfile veteran = AssistProfiles.Get(AssistProfileKind.Veteran);
        Assert.Equal(HintDetailLevel.Full, beginner.Detail);
        Assert.True(beginner.ToggleSprint);
        Assert.True(beginner.ShowQuickTips && beginner.ShowMovementTips && beginner.ShowDockingHints);
        Assert.Equal(HintDetailLevel.Normal, standard.Detail);
        Assert.True(standard.ShowQuickTips);
        Assert.False(standard.ToggleSprint);
        Assert.Equal(HintDetailLevel.Minimal, veteran.Detail);
        Assert.False(veteran.ShowQuickTips);
        Assert.False(veteran.ShowMovementTips);
        Assert.False(veteran.ToggleSprint);
        Assert.True(veteran.ShowWarnings);
        Assert.True(beginner.QuickTipDurationSeconds > standard.QuickTipDurationSeconds);
        Assert.True(beginner.CooldownScale < standard.CooldownScale);
    }

    [Fact]
    public void StatusLine_IncludesProfileLabel()
    {
        Assert.Contains("Стандарт", AssistProfiles.StatusLine(AssistProfiles.Get(AssistProfileKind.Standard)));
        Assert.Throws<ArgumentNullException>(() => AssistProfiles.StatusLine(null!));
    }

    [Fact]
    public void CardLegend_ShowsHelpAndOneKeyProfileCycle()
    {
        AssistProfile beginner = AssistProfiles.Get(AssistProfileKind.Beginner);
        string keyboard = AssistProfiles.CardLegend(beginner, InputDeviceKind.KeyboardMouse);
        Assert.Contains("F2", keyboard);
        Assert.Contains(AssistProfiles.ProfileCycleKey, keyboard);
        Assert.Contains("профиль", keyboard);
        string gamepad = AssistProfiles.CardLegend(beginner, InputDeviceKind.GamepadXbox);
        Assert.Contains("F2", gamepad);
        Assert.DoesNotContain(AssistProfiles.ProfileCycleKey, gamepad);
        Assert.Throws<ArgumentNullException>(() => AssistProfiles.CardLegend(null!, InputDeviceKind.KeyboardMouse));
    }

    [Fact]
    public void CardTip_IsOnlyShownForDetailedBeginnerProfile()
    {
        Assert.True(AssistProfiles.CardTip(AssistProfiles.Get(AssistProfileKind.Beginner)).Length > 0);
        Assert.Equal(string.Empty, AssistProfiles.CardTip(AssistProfiles.Get(AssistProfileKind.Standard)));
        Assert.Equal(string.Empty, AssistProfiles.CardTip(AssistProfiles.Get(AssistProfileKind.Veteran)));
        Assert.Throws<ArgumentNullException>(() => AssistProfiles.CardTip(null!));
    }

    [Fact]
    public void Cycle_ProfileLegend_StartsFromBeginnerDefault()
    {
        var state = new OnboardingState();
        Assert.Equal(AssistProfileKind.Beginner, state.Profile);
        Assert.Equal(AssistProfileKind.Standard, AssistProfiles.Cycle(state.Profile, 1));
        Assert.Equal(AssistProfileKind.Veteran, AssistProfiles.Cycle(AssistProfiles.Cycle(state.Profile, 1), 1));
        Assert.Equal(AssistProfileKind.Beginner, AssistProfiles.Cycle(AssistProfileKind.Veteran, 1));
    }
}

public class OnboardingStateTests
{
    [Fact]
    public void Defaults_AreBeginnerHintsOnSchema1()
    {
        var state = new OnboardingState();
        Assert.Equal(OnboardingState.CurrentSchemaVersion, state.SchemaVersion);
        Assert.Equal(AssistProfileKind.Beginner, state.Profile);
        Assert.True(state.HintsEnabled);
        Assert.False(state.CardCollapsed);
        Assert.Empty(state.DismissedHints);
        Assert.Empty(state.CompletedSteps);
        Assert.Empty(state.HintSeenCounts);
        Assert.Empty(state.HintLastShownAt);
    }

    [Fact]
    public void FreshInstall_DefaultState_ShowsHubNextStepCard()
    {
        var state = new OnboardingState();
        AssistProfile profile = AssistProfiles.Get(state.Profile);
        OnboardingStep? step = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            Device = InputDeviceKind.KeyboardMouse,
            HasOffers = true,
        });
        Assert.NotNull(step);
        Assert.True(state.HintsEnabled);
        Assert.True(profile.ShowContextCard);
        Assert.False(state.CardCollapsed);
        Assert.True(AssistProfiles.CardTip(profile).Length > 0);
        var director = new GameplayHintDirector();
        var candidates = new[]
        {
            new GameplayHint
            {
                Id = step!.Id,
                Kind = GameplayHintKind.NextStep,
                Title = step.Title,
                Body = step.Detail,
                ActionHint = step.ActionHint,
                Priority = step.Priority,
                Dismissible = true,
                GuideArticleId = step.GuideArticleId,
            },
        };
        HintPresentation? shown = director.Evaluate(candidates, state, profile, 0.0);
        Assert.NotNull(shown);
        Assert.Equal(OnboardingStepIds.StationTakeContract, shown!.Value.Hint.Id);
        Assert.Contains("[E]", shown.Value.Hint.ActionHint);
        Assert.True(shown.Value.Hint.Dismissible);
    }

    [Fact]
    public void JsonRoundTrip_PreservesAllFields()
    {
        var original = new OnboardingState
        {
            Profile = AssistProfileKind.Beginner,
            HintsEnabled = false,
            CardCollapsed = true,
        };
        original.DismissHint("tip.flight.thrust");
        original.MarkStepCompleted(OnboardingStepIds.StationTakeContract);
        original.RecordHintShown("tip.flight.thrust", 12.5);
        original.RecordHintShown("tip.flight.thrust", 30.0);
        string json = original.ToJson();

        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"profile\": \"Beginner\"", json);
        Assert.True(OnboardingState.TryFromJson(json, out OnboardingState parsed));
        Assert.Equal(AssistProfileKind.Beginner, parsed.Profile);
        Assert.False(parsed.HintsEnabled);
        Assert.True(parsed.CardCollapsed);
        Assert.True(parsed.IsHintDismissed("tip.flight.thrust"));
        Assert.True(parsed.IsStepCompleted(OnboardingStepIds.StationTakeContract));
        Assert.Equal(2, parsed.HintSeenCount("tip.flight.thrust"));
        Assert.Equal(30.0, parsed.HintLastShown("tip.flight.thrust"), 6);
    }

    [Fact]
    public void OldJsonWithoutSchemaOrCollections_StaysSchema1AndDefaults()
    {
        const string json = "{\"profile\": \"Veteran\"}";
        Assert.True(OnboardingState.TryFromJson(json, out OnboardingState state));
        Assert.Equal(1, state.SchemaVersion);
        Assert.Equal(AssistProfileKind.Veteran, state.Profile);
        Assert.True(state.HintsEnabled);
        Assert.Empty(state.DismissedHints ?? new HashSet<string>());
        Assert.Empty(state.HintSeenCounts ?? new Dictionary<string, int>());
    }

    [Fact]
    public void BrokenAndFutureJson_ReturnFalseWithDefaults()
    {
        Assert.False(OnboardingState.TryFromJson(null, out OnboardingState fromNull));
        Assert.Equal(AssistProfileKind.Beginner, fromNull.Profile);
        Assert.False(OnboardingState.TryFromJson("   ", out _));
        Assert.False(OnboardingState.TryFromJson("{not valid json", out OnboardingState broken));
        Assert.True(broken.HintsEnabled);
        Assert.False(OnboardingState.TryFromJson("{\"schemaVersion\": 99, \"profile\": \"Veteran\"}", out OnboardingState future));
        Assert.Equal(AssistProfileKind.Beginner, future.Profile);
        Assert.False(OnboardingState.TryFromJson("null", out _));
        Assert.False(OnboardingState.TryFromJson("{\"profile\": \"UnknownProfile\"}", out _));
    }

    [Fact]
    public void Normalize_ClampsBrokenValuesAndDropsInvalidIds()
    {
        var state = new OnboardingState
        {
            SchemaVersion = 77,
            Profile = (AssistProfileKind)99,
            DismissedHints = new HashSet<string> { " ok ", "", "   ", new string('x', 200) },
            CompletedSteps = new HashSet<string> { "step.one", "step.one" },
            HintSeenCounts = new Dictionary<string, int>
            {
                ["good"] = -50,
                ["high"] = 99999999,
                ["  "] = 3,
            },
            HintLastShownAt = new Dictionary<string, double>
            {
                ["good"] = double.NaN,
                ["high"] = 1.0e30,
                ["neg"] = -4.0,
            },
        };
        state.Normalize();
        Assert.Equal(1, state.SchemaVersion);
        Assert.Equal(AssistProfileKind.Standard, state.Profile);
        Assert.Equal(2, state.DismissedHints.Count);
        Assert.Contains("ok", state.DismissedHints);
        Assert.Contains(new string('x', OnboardingState.MaxIdLength), state.DismissedHints);
        Assert.Single(state.CompletedSteps);
        Assert.Equal(0, state.HintSeenCount("good"));
        Assert.Equal(OnboardingState.MaxSeenCount, state.HintSeenCount("high"));
        Assert.Equal(0.0, state.HintLastShown("good"));
        Assert.Equal(OnboardingState.MaxTimeSeconds, state.HintLastShown("high"));
        Assert.Equal(0.0, state.HintLastShown("neg"));
    }

    [Fact]
    public void Normalize_CapsCollectionSizesAndSortsJsonDeterministically()
    {
        var state = new OnboardingState();
        for (int i = 0; i < 300; i++)
        {
            state.DismissHint("hint." + i.ToString("000"));
            state.MarkStepCompleted("step." + i.ToString("000"));
            state.RecordHintShown("tip." + i.ToString("000"), i * 0.5);
        }

        state.Normalize();
        Assert.Equal(OnboardingState.MaxEntries, state.DismissedHints.Count);
        Assert.Equal(OnboardingState.MaxEntries, state.CompletedSteps.Count);
        Assert.Equal(OnboardingState.MaxEntries, state.HintSeenCounts.Count);
        Assert.Equal(OnboardingState.MaxEntries, state.HintLastShownAt.Count);
        string first = state.ToJson();
        string second = state.ToJson();
        Assert.Equal(first, second);

        var same = new OnboardingState();
        same.DismissHint("b");
        same.DismissHint("a");
        var same2 = new OnboardingState();
        same2.DismissHint("a");
        same2.DismissHint("b");
        Assert.Equal(same.ToJson(), same2.ToJson());
        Assert.True(same.ToJson().IndexOf("\"a\"", StringComparison.Ordinal) < same.ToJson().IndexOf("\"b\"", StringComparison.Ordinal));
    }

    [Fact]
    public void HintMemory_CountsTimeDismissAndClamp()
    {
        var state = new OnboardingState();
        Assert.Equal(0, state.HintSeenCount("tip"));
        Assert.False(state.IsHintDismissed("tip"));
        state.RecordHintShown("tip", double.NaN);
        Assert.Equal(1, state.HintSeenCount("tip"));
        Assert.Equal(0.0, state.HintLastShown("tip"));
        state.RecordHintShown("tip", -10.0);
        Assert.Equal(2, state.HintSeenCount("tip"));
        Assert.Equal(0.0, state.HintLastShown("tip"));
        state.RecordHintShown("", 5.0);
        state.RecordHintShown(null, 5.0);
        Assert.Equal(2, state.HintSeenCount("tip"));

        state.DismissHint("tip");
        state.DismissHint("tip");
        Assert.True(state.IsHintDismissed("tip"));
        Assert.True(state.UndismissHint("tip"));
        Assert.False(state.UndismissHint("tip"));
        Assert.False(state.IsHintDismissed("tip"));
    }

    [Fact]
    public void StepProgress_ResetProgressAndResetToDefaults()
    {
        var state = new OnboardingState { Profile = AssistProfileKind.Veteran, HintsEnabled = false, CardCollapsed = true };
        state.DismissHint("tip");
        state.RecordHintShown("tip", 1.0);
        state.MarkStepCompleted(OnboardingStepIds.FlightLand);
        Assert.True(state.IsStepCompleted(OnboardingStepIds.FlightLand));
        Assert.False(state.IsStepCompleted(""));

        state.ResetProgress();
        Assert.False(state.IsHintDismissed("tip"));
        Assert.Equal(0, state.HintSeenCount("tip"));
        Assert.False(state.IsStepCompleted(OnboardingStepIds.FlightLand));
        Assert.Equal(AssistProfileKind.Veteran, state.Profile);
        Assert.False(state.HintsEnabled);
        Assert.True(state.CardCollapsed);

        state.ResetToDefaults();
        Assert.Equal(AssistProfileKind.Beginner, state.Profile);
        Assert.True(state.HintsEnabled);
        Assert.False(state.CardCollapsed);
    }

    [Fact]
    public void Clone_IsDeepAndIndependent()
    {
        var original = new OnboardingState { Profile = AssistProfileKind.Beginner };
        original.DismissHint("a");
        original.RecordHintShown("a", 3.0);
        OnboardingState clone = original.Clone();
        clone.DismissHint("b");
        clone.RecordHintShown("a", 9.0);
        clone.Profile = AssistProfileKind.Veteran;
        Assert.False(original.IsHintDismissed("b"));
        Assert.Equal(1, original.HintSeenCount("a"));
        Assert.Equal(3.0, original.HintLastShown("a"), 6);
        Assert.Equal(AssistProfileKind.Beginner, original.Profile);
    }

    [Fact]
    public void Json_IsCultureInvariant()
    {
        CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo previousUi = Thread.CurrentThread.CurrentUICulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("ru-RU");
            var state = new OnboardingState();
            state.RecordHintShown("tip", 12.5);
            string json = state.ToJson();
            Assert.Contains("12.5", json);
            Assert.DoesNotContain("12,5", json);
            Assert.True(OnboardingState.TryFromJson(json, out OnboardingState parsed));
            Assert.Equal(12.5, parsed.HintLastShown("tip"), 6);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previousCulture;
            Thread.CurrentThread.CurrentUICulture = previousUi;
        }
    }
}

public class NextStepAdvisorTests
{
    [Fact]
    public void MainMenu_GuidesContinueOrNewGame()
    {
        OnboardingStep? withSave = NextStepAdvisor.Advise(new OnboardingSituation { Stage = OnboardingStage.MainMenu, HasSave = true });
        OnboardingStep? noSave = NextStepAdvisor.Advise(new OnboardingSituation { Stage = OnboardingStage.MainMenu, HasSave = false });
        Assert.Equal(OnboardingStepIds.MenuContinue, withSave!.Id);
        Assert.Contains("Продолжить", withSave.ActionHint);
        Assert.Equal(OnboardingStepIds.MenuNewGame, noSave!.Id);
        Assert.Contains("Новая игра", noSave.ActionHint);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Station_ActiveOrPendingMission_GuidesToShip(bool active, bool pending)
    {
        OnboardingStep? step = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasActiveMission = active,
            HasPendingOffer = pending,
        });
        Assert.Equal(OnboardingStepIds.StationGoToShip, step!.Id);
        Assert.Equal(StepTargetKind.HubInteractable, step.TargetKind);
        Assert.Equal("boarding_gate", step.TargetId);
    }

    [Fact]
    public void Station_PrioritiesForContractClerkRefuelMarketShipyard()
    {
        OnboardingStep? take = NextStepAdvisor.Advise(new OnboardingSituation { Stage = OnboardingStage.StationHub, HasOffers = true });
        Assert.Equal(OnboardingStepIds.StationTakeContract, take!.Id);
        Assert.Equal("mission_terminal", take.TargetId);
        Assert.Equal("mission-board-l", take.GuideArticleId);

        OnboardingStep? clerk = NextStepAdvisor.Advise(new OnboardingSituation { Stage = OnboardingStage.StationHub, HasOffers = false });
        Assert.Equal(OnboardingStepIds.StationTalkToClerk, clerk!.Id);
        Assert.Equal("npc:clerk", clerk.TargetId);

        OnboardingStep? refuel = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasPendingOffer = true,
            LowFuel = true,
        });
        Assert.Equal(OnboardingStepIds.StationRefuel, refuel!.Id);
        Assert.Equal("refuel_kiosk", refuel.TargetId);
        Assert.True(refuel.Priority > take.Priority);

        OnboardingStep? sell = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = false,
            HasCargoToSell = true,
        });
        Assert.Equal(OnboardingStepIds.StationSellCargo, sell!.Id);

        OnboardingStep? shipyard = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = false,
            ShipyardAvailable = true,
        });
        Assert.Equal(OnboardingStepIds.StationShipyard, shipyard!.Id);
        Assert.True(sell.Priority > shipyard.Priority);
    }

    [Fact]
    public void Flight_NoTargetAndSelectTargetDeviceGlyphs()
    {
        OnboardingStep? keyboard = NextStepAdvisor.Advise(new OnboardingSituation { Stage = OnboardingStage.Flight });
        OnboardingStep? xbox = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            Device = InputDeviceKind.GamepadXbox,
        });
        Assert.Equal(OnboardingStepIds.FlightSelectTarget, keyboard!.Id);
        Assert.Contains("[T]", keyboard.ActionHint);
        Assert.Contains("(D↑)", xbox!.ActionHint);
        Assert.DoesNotContain("[T]", xbox.ActionHint);
    }

    [Fact]
    public void Flight_StationApproachDistancesUseMovementAssist()
    {
        OnboardingStep? far = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasStation = true,
            StationName = "Тихая",
            HasTarget = true,
            TargetIsStation = true,
            StationDistanceAu = 2.0,
            StationDockAssistRadiusAu = 0.5,
        });
        Assert.Equal(OnboardingStepIds.FlightApproachStation, far!.Id);
        Assert.Equal(StepTargetKind.Station, far.TargetKind);
        Assert.Contains("N", far.ActionHint);

        OnboardingStep? assist = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasStation = true,
            StationName = "Тихая",
            HasTarget = true,
            TargetIsStation = true,
            StationDistanceAu = 0.2,
            StationDockAssistRadiusAu = 0.5,
        });
        Assert.Equal(OnboardingStepIds.FlightDockAssist, assist!.Id);
        Assert.Contains("авто-доводка", assist.ActionHint);

        OnboardingStep? dock = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasStation = true,
            StationName = "Тихая",
            HasTarget = true,
            TargetIsStation = true,
            StationDistanceAu = 0.01,
            StationDockAssistRadiusAu = 0.5,
        });
        Assert.Equal(OnboardingStepIds.FlightDock, dock!.Id);
        Assert.True(dock.Priority > assist.Priority);
        Assert.Contains("[G]", dock.ActionHint);
    }

    [Fact]
    public void Flight_FrontierMode_DoesNotOfferAutopilotOrSupercruise()
    {
        OnboardingStep? step = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasTarget = true,
            TargetIsStation = false,
            TargetName = "Ледяная",
            TargetDistanceAu = 1.0,
            TargetApproachRadiusAu = 0.1,
            CanAutoNav = false,
            CanSupercruise = false,
        });
        Assert.Equal(OnboardingStepIds.FlightApproachPlanet, step!.Id);
        Assert.DoesNotContain("автопилот", step.ActionHint);
        Assert.DoesNotContain("быстрый полёт", step.ActionHint);
        Assert.Contains("тяга", step.ActionHint);
    }

    [Fact]
    public void Flight_PlanetLandingRefuelGasGiantAndMissionReport()
    {
        OnboardingStep? land = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasTarget = true,
            TargetBodyIndex = 2,
            TargetName = "Земля",
            TargetDistanceAu = 0.05,
            TargetApproachRadiusAu = 0.1,
            LandingFuelEnough = true,
        });
        Assert.Equal(OnboardingStepIds.FlightLand, land!.Id);
        Assert.Equal(2, land.TargetBodyIndex);
        Assert.Contains("[F]", land.ActionHint);

        OnboardingStep? fuel = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasTarget = true,
            TargetBodyIndex = 2,
            TargetName = "Земля",
            TargetDistanceAu = 0.05,
            TargetApproachRadiusAu = 0.1,
            LandingFuelEnough = false,
        });
        Assert.Equal(OnboardingStepIds.FlightRefuelForLanding, fuel!.Id);
        Assert.True(fuel.Priority > land.Priority);

        OnboardingStep? gas = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasTarget = true,
            TargetBodyIndex = 3,
            TargetName = "Юпитер",
            TargetPlanetType = PlanetType.GasGiant,
            TargetDistanceAu = 0.05,
            TargetApproachRadiusAu = 0.1,
        });
        Assert.Equal(OnboardingStepIds.FlightGasGiant, gas!.Id);
        Assert.Equal(3, gas.TargetBodyIndex);

        OnboardingStep? report = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasStation = true,
            StationName = "Тихая",
            HasTarget = true,
            TargetIsStation = false,
            TargetName = "Земля",
            TargetDistanceAu = 0.05,
            TargetApproachRadiusAu = 0.1,
            MissionReadyToReport = true,
            StationDistanceAu = 2.0,
        });
        Assert.Equal(OnboardingStepIds.FlightReportMission, report!.Id);
        Assert.Equal(StepTargetKind.Station, report.TargetKind);
        Assert.True(report.Priority > 100);
    }

    [Fact]
    public void Flight_DockedReportAndAutoNav()
    {
        OnboardingStep? docked = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            DockedStation = true,
            StationName = "Тихая",
        });
        Assert.Equal(OnboardingStepIds.FlightDocked, docked!.Id);
        Assert.Contains("Тихая", docked.Title);
        Assert.Contains("[E]", docked.ActionHint);

        OnboardingStep? report = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            DockedStation = true,
            StationName = "Тихая",
            MissionReadyToReport = true,
        });
        Assert.Equal(OnboardingStepIds.FlightReportDocked, report!.Id);
        Assert.True(report.Priority > docked.Priority);

        OnboardingStep? auto = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasTarget = true,
            TargetName = "Земля",
            AutoNavActive = true,
        });
        Assert.Equal(OnboardingStepIds.FlightAutoNav, auto!.Id);
        Assert.Contains("[N]", auto.ActionHint);
    }

    [Fact]
    public void Flight_LandingPhasesCascadeAndDestroyed()
    {
        OnboardingStep? cancel = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            LandingPhase = LandingPhase.Descent,
            LandingCancellable = true,
            LandingBodyIndex = 1,
        });
        Assert.Equal(OnboardingStepIds.FlightLandingDescent, cancel!.Id);
        Assert.Contains("отменить", cancel.ActionHint);

        OnboardingStep? locked = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            LandingPhase = LandingPhase.Descent,
            LandingCancellable = false,
        });
        Assert.Equal(OnboardingStepIds.FlightLandingLocked, locked!.Id);

        OnboardingStep? takeoff = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            LandingPhase = LandingPhase.Takeoff,
        });
        Assert.Equal(OnboardingStepIds.FlightLandingTakeoff, takeoff!.Id);

        OnboardingStep? landed = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            LandingPhase = LandingPhase.Landed,
            LandingBodyIndex = 0,
        });
        Assert.Equal(OnboardingStepIds.FlightLanded, landed!.Id);
        Assert.Contains("[E]", landed.ActionHint);
        Assert.Contains("[F]", landed.ActionHint);

        OnboardingStep? charging = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            CascadePhase = CascadeDrivePhase.Charging,
        });
        Assert.Equal(OnboardingStepIds.FlightCascadeCharging, charging!.Id);

        OnboardingStep? transit = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            CascadePhase = CascadeDrivePhase.Stage2,
        });
        Assert.Equal(OnboardingStepIds.FlightCascadeTransit, transit!.Id);

        OnboardingStep? destroyed = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            Destroyed = true,
        });
        Assert.Equal(OnboardingStepIds.FlightDestroyed, destroyed!.Id);
        Assert.True(destroyed.Priority >= 1000);
    }

    [Fact]
    public void Surface_ExploreNearShipAllFoundAndHazard()
    {
        OnboardingStep? explore = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Surface,
            SurfaceCollected = 1,
            SurfaceTotal = 5,
        });
        Assert.Equal(OnboardingStepIds.SurfaceExplore, explore!.Id);

        OnboardingStep? allFound = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Surface,
            SurfaceCollected = 5,
            SurfaceTotal = 5,
        });
        Assert.Equal(OnboardingStepIds.SurfaceAllFound, allFound!.Id);

        OnboardingStep? atShip = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Surface,
            SurfaceNearShip = true,
            SurfaceCollected = 5,
            SurfaceTotal = 5,
        });
        Assert.Equal(OnboardingStepIds.SurfaceAtShip, atShip!.Id);
        Assert.Contains("[E]", atShip.ActionHint);

        OnboardingStep? hazard = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.Surface,
            SurfaceHazardUrgent = true,
            SurfaceNearShip = true,
        });
        Assert.Equal(OnboardingStepIds.SurfaceHazard, hazard!.Id);
        Assert.True(hazard.Priority > atShip.Priority);
    }

    [Fact]
    public void Advice_IsDeterministicAndNonEmpty()
    {
        var situation = new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            HasStation = true,
            StationName = "Тихая",
            HasTarget = true,
            TargetIsStation = true,
            StationDistanceAu = 0.2,
            StationDockAssistRadiusAu = 0.5,
        };
        OnboardingStep? first = NextStepAdvisor.Advise(situation);
        OnboardingStep? second = NextStepAdvisor.Advise(situation);
        Assert.Equal(first, second);
        Assert.NotNull(first);
        Assert.False(string.IsNullOrWhiteSpace(first!.Title));
        Assert.False(string.IsNullOrWhiteSpace(first.ActionHint));
        Assert.False(string.IsNullOrWhiteSpace(first.Detail));
        Assert.True(first.Title.Length <= 90);
        Assert.True(first.ActionHint.Length <= 140);
    }

    [Fact]
    public void PlayStationAsciiFallback_IsUsedInActionHints()
    {
        OnboardingStep? step = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = true,
            Device = InputDeviceKind.GamepadPlayStation,
            AsciiOnly = true,
        });
        Assert.Contains("[A]", step!.ActionHint);
        Assert.DoesNotContain("✕", step.ActionHint);
    }

    [Fact]
    public void Station_NearInteractable_SwitchesToSinglePrimaryKeyPrompt()
    {
        OnboardingStep? far = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = true,
        });
        Assert.Equal(OnboardingStepIds.StationTakeContract, far!.Id);
        Assert.Contains("[E]", far.ActionHint);
        Assert.Equal("mission_terminal", far.TargetId);
        // Одно основное действие — одна клавиша взаимодействия, без цепочки «confirm».
        Assert.DoesNotContain("принять", far.ActionHint);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(far.ActionHint, "\\[[A-Za-z0-9]+\\]"));

        OnboardingStep? nearTerminal = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = true,
            CurrentInteractableId = "mission_terminal",
        });
        Assert.Equal(OnboardingStepIds.StationTakeContract, nearTerminal!.Id);
        Assert.Equal("Откройте доску контрактов", nearTerminal.Title);
        Assert.Equal("[E] — открыть доску контрактов", nearTerminal.ActionHint);
        Assert.Equal(far.TargetId, nearTerminal.TargetId);

        OnboardingStep? nearGate = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasPendingOffer = true,
            CurrentInteractableId = "boarding_gate",
        });
        Assert.Equal(OnboardingStepIds.StationGoToShip, nearGate!.Id);
        Assert.Equal("Сядьте на корабль", nearGate.Title);
        Assert.Contains("[E] — сесть на корабль", nearGate.ActionHint);

        OnboardingStep? nearKiosk = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = true,
            LowFuel = true,
            CurrentInteractableId = "refuel_kiosk",
        });
        Assert.Equal(OnboardingStepIds.StationRefuel, nearKiosk!.Id);
        Assert.Equal("Заправьтесь", nearKiosk.Title);
        Assert.Equal("[E] — терминал заправки", nearKiosk.ActionHint);

        OnboardingStep? unrelated = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = true,
            CurrentInteractableId = "npc:monk",
        });
        Assert.Equal(OnboardingStepIds.StationTakeContract, unrelated!.Id);
        Assert.Equal(far.Title, unrelated.Title);
        Assert.Equal(far.ActionHint, unrelated.ActionHint);
    }

    [Fact]
    public void Station_AllPrimaryHubSteps_UseSingleKeyInteractionGlyph()
    {
        OnboardingSituation[] situations =
        {
            new() { Stage = OnboardingStage.StationHub, HasOffers = true },
            new() { Stage = OnboardingStage.StationHub, HasPendingOffer = true },
            new() { Stage = OnboardingStage.StationHub, HasOffers = true, LowFuel = true },
            new() { Stage = OnboardingStage.StationHub, HasOffers = false },
        };
        foreach (OnboardingSituation situation in situations)
        {
            OnboardingStep? step = NextStepAdvisor.Advise(situation);
            Assert.NotNull(step);
            Assert.Contains("[E]", step!.ActionHint);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(step.ActionHint, "\\[[A-Za-z0-9]+\\]"));
        }
    }

    [Fact]
    public void Station_RouteHintsForCargoAndShipyard_StaySinglePrimaryKey()
    {
        OnboardingStep? cargo = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = false,
            HasCargoToSell = true,
        });
        Assert.Equal(OnboardingStepIds.StationSellCargo, cargo!.Id);
        Assert.Contains("[M]", cargo.ActionHint);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(cargo.ActionHint, "\\[[A-Za-z0-9]+\\]"));

        OnboardingStep? shipyard = NextStepAdvisor.Advise(new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            HasOffers = false,
            ShipyardAvailable = true,
            CurrentInteractableId = "shipyard_terminal",
        });
        Assert.Equal(OnboardingStepIds.StationShipyard, shipyard!.Id);
        Assert.Equal("Откройте верфь", shipyard.Title);
        Assert.Equal("[E] — открыть верфь", shipyard.ActionHint);
        Assert.Equal(StepTargetKind.HubInteractable, shipyard.TargetKind);
        Assert.Equal("shipyard_terminal", shipyard.TargetId);
    }
}

public class MovementAssistRulesTests
{
    [Fact]
    public void DockAssist_ClassifiesFarAssistedAndInRange()
    {
        DockAssistSignal far = MovementAssistRules.EvaluateDockAssist(1.0, 0.05, 0.5);
        Assert.Equal(ApproachProximity.Far, far.Proximity);
        Assert.False(far.Highlight);
        Assert.Equal("dock.approach", far.HintId);

        DockAssistSignal assisted = MovementAssistRules.EvaluateDockAssist(0.2, 0.05, 0.5);
        Assert.Equal(ApproachProximity.Assisted, assisted.Proximity);
        Assert.True(assisted.Highlight);
        Assert.True(assisted.MarkerScale > far.MarkerScale);
        Assert.Equal("dock.assist", assisted.HintId);

        DockAssistSignal range = MovementAssistRules.EvaluateDockAssist(0.01, 0.05, 0.5);
        Assert.Equal(ApproachProximity.InRange, range.Proximity);
        Assert.True(range.Highlight);
        Assert.True(range.MarkerScale > assisted.MarkerScale);
        Assert.Equal("dock.range", range.HintId);
    }

    [Fact]
    public void DockAssist_HandlesInvalidValuesAndDisabledAssist()
    {
        Assert.Equal(ApproachProximity.None, MovementAssistRules.EvaluateDockAssist(double.NaN, 0.05, 0.5).Proximity);
        Assert.Equal(ApproachProximity.None, MovementAssistRules.EvaluateDockAssist(-1.0, 0.05, 0.5).Proximity);
        DockAssistSignal noAssist = MovementAssistRules.EvaluateDockAssist(0.2, 0.05, 0.0);
        Assert.Equal(ApproachProximity.Far, noAssist.Proximity);
        // Радиус захвата важнее радиуса доводки: внутри захвата это уже стыковка.
        Assert.Equal(ApproachProximity.InRange, MovementAssistRules.EvaluateDockAssist(0.02, 0.05, 0.01).Proximity);
    }

    [Fact]
    public void LandingAssist_ClassifiesApproachGasReadyAndFuel()
    {
        Assert.Equal("land.approach", MovementAssistRules.EvaluateLandingAssist(1.0, 0.1, true, false).HintId);
        LandingAssistSignal gas = MovementAssistRules.EvaluateLandingAssist(0.05, 0.1, true, true);
        Assert.False(gas.CanLand);
        Assert.Equal("land.gas_giant", gas.HintId);
        LandingAssistSignal ready = MovementAssistRules.EvaluateLandingAssist(0.05, 0.1, true, false);
        Assert.True(ready.CanLand);
        Assert.True(ready.InCorridor);
        Assert.False(ready.NeedsFuel);
        Assert.Equal("land.ready", ready.HintId);
        LandingAssistSignal fuel = MovementAssistRules.EvaluateLandingAssist(0.05, 0.1, false, false);
        Assert.False(fuel.CanLand);
        Assert.True(fuel.InCorridor);
        Assert.True(fuel.NeedsFuel);
        Assert.Equal("land.fuel", fuel.HintId);
        Assert.Equal("land.none", MovementAssistRules.EvaluateLandingAssist(double.NaN, 0.1, true, false).HintId);
        Assert.Equal("land.none", MovementAssistRules.EvaluateLandingAssist(0.05, 0.0, true, false).HintId);
    }

    [Fact]
    public void SteeringAssist_CenterTargetIsInConeWithZeroCorrection()
    {
        SteeringAssist center = MovementAssistRules.ComputeSteeringAssist(0.0, 0.0, 1.0);
        Assert.True(center.InCone);
        Assert.InRange(center.AngleDegrees, 0.0, 1e-6);
        Assert.Equal(0.0, center.YawCorrection, 6);
        Assert.Equal(0.0, center.PitchCorrection, 6);
        Assert.True(center.MarkerAlpha > 0.9);
    }

    [Fact]
    public void SteeringAssist_OffAxisAndBehindAndInvalid()
    {
        SteeringAssist right = MovementAssistRules.ComputeSteeringAssist(1.0, 0.0, 1.0, 90.0);
        Assert.True(right.InCone);
        Assert.InRange(right.AngleDegrees, 44.9, 45.1);
        Assert.True(right.YawCorrection > 0.0);
        Assert.True(right.PitchCorrection >= 0.0);
        Assert.True(right.YawCorrection <= 1.0);

        SteeringAssist behind = MovementAssistRules.ComputeSteeringAssist(0.0, 0.0, -1.0);
        Assert.False(behind.InCone);
        Assert.InRange(behind.AngleDegrees, 179.9, 180.1);
        Assert.Equal(0.0, behind.YawCorrection, 6);

        SteeringAssist zero = MovementAssistRules.ComputeSteeringAssist(0.0, 0.0, 0.0);
        Assert.False(zero.InCone);
        Assert.Equal(0.0, zero.MarkerAlpha);
        SteeringAssist nan = MovementAssistRules.ComputeSteeringAssist(double.NaN, 0.0, 1.0);
        Assert.False(nan.InCone);
        Assert.Equal(0.0, nan.MarkerAlpha);
    }

    [Fact]
    public void AutoCenterCamera_ClampsStepHandlesWrapAndPitchBounds()
    {
        CameraAngles step = MovementAssistRules.AutoCenterCamera(0.0, 0.0, 1.0, 1.0, 0.2, -1.0, 1.0);
        Assert.Equal(0.2, step.Yaw, 6);
        Assert.Equal(0.2, step.Pitch, 6);
        CameraAngles reached = MovementAssistRules.AutoCenterCamera(0.0, 0.0, 0.1, 0.1, 1.0, -1.0, 1.0);
        Assert.Equal(0.1, reached.Yaw, 6);
        Assert.Equal(0.1, reached.Pitch, 6);

        // Переход через ±π идёт коротким путём и приводит к цели, а не по длинной дуге.
        CameraAngles wrap = MovementAssistRules.AutoCenterCamera(Math.PI - 0.1, 0.0, -Math.PI + 0.1, 0.0, 1.0, -1.0, 1.0);
        Assert.Equal(-Math.PI + 0.1, wrap.Yaw, 6);
        Assert.InRange(wrap.Yaw, -Math.PI, Math.PI);

        CameraAngles clamped = MovementAssistRules.AutoCenterCamera(0.0, 0.0, 0.0, 99.0, 5.0, -0.5, 0.5);
        Assert.Equal(0.5, clamped.Pitch, 6);
        CameraAngles swapped = MovementAssistRules.AutoCenterCamera(0.0, 0.0, 0.0, -99.0, 5.0, 0.5, -0.5);
        Assert.Equal(-0.5, swapped.Pitch, 6);
        CameraAngles invalid = MovementAssistRules.AutoCenterCamera(double.NaN, double.PositiveInfinity, double.NaN, double.NaN, -1.0, double.NaN, double.NaN);
        Assert.True(double.IsFinite(invalid.Yaw));
        Assert.True(double.IsFinite(invalid.Pitch));
    }

    [Fact]
    public void SprintRules_ResolveHoldAndToggleProfiles()
    {
        AssistProfile standard = AssistProfiles.Get(AssistProfileKind.Standard);
        AssistProfile beginner = AssistProfiles.Get(AssistProfileKind.Beginner);
        Assert.True(MovementAssistRules.ResolveSprint(true, false, standard));
        Assert.False(MovementAssistRules.ResolveSprint(false, true, standard));
        Assert.True(MovementAssistRules.ResolveSprint(false, true, beginner));
        Assert.False(MovementAssistRules.ResolveSprint(true, false, beginner));

        Assert.False(MovementAssistRules.UpdateSprintToggle(false, true, standard));
        bool latched = false;
        latched = MovementAssistRules.UpdateSprintToggle(latched, true, beginner);
        Assert.True(latched);
        Assert.True(MovementAssistRules.UpdateSprintToggle(latched, false, beginner));
        Assert.False(MovementAssistRules.UpdateSprintToggle(latched, true, beginner));
        Assert.True(MovementAssistRules.ShouldShowSprintHint(standard, sprintUsed: false, secondsInStage: 2.0));
        Assert.False(MovementAssistRules.ShouldShowSprintHint(standard, sprintUsed: true, secondsInStage: 2.0));
        Assert.False(MovementAssistRules.ShouldShowSprintHint(standard, sprintUsed: false, secondsInStage: 0.2));
        Assert.False(MovementAssistRules.ShouldShowSprintHint(AssistProfiles.Get(AssistProfileKind.Veteran), false, 5.0));
    }

    [Fact]
    public void StuckDetector_AccumulatesOnlyWhenTryingWithoutMoving()
    {
        var detector = new StuckDetector(1.0);
        detector.Advance(0.4, wantsMove: true, isMoving: false);
        Assert.False(detector.IsStuck);
        Assert.Equal(0.4, detector.StuckSeconds, 6);
        detector.Advance(0.3, wantsMove: true, isMoving: true);
        Assert.Equal(0.0, detector.StuckSeconds, 6);
        detector.Advance(0.6, wantsMove: false, isMoving: false);
        Assert.False(detector.IsStuck);
        detector.Advance(0.6, wantsMove: true, isMoving: false);
        detector.Advance(0.5, wantsMove: true, isMoving: false);
        Assert.True(detector.IsStuck);
        detector.Advance(double.NaN, true, false);
        detector.Advance(-1.0, true, false);
        Assert.True(detector.StuckSeconds >= 1.0);
        detector.Reset();
        Assert.False(detector.IsStuck);
        Assert.Equal(0.0, detector.StuckSeconds);
        Assert.True(new StuckDetector(double.NaN).StuckSeconds == 0.0);
    }

    [Fact]
    public void StuckSuggestion_UsesDeviceGlyphsAndWrapAngleNormalizes()
    {
        string keyboard = MovementAssistRules.StuckRecoverySuggestion(AssistProfiles.Get(AssistProfileKind.Standard), InputDeviceKind.KeyboardMouse);
        string xbox = MovementAssistRules.StuckRecoverySuggestion(AssistProfiles.Get(AssistProfileKind.Standard), InputDeviceKind.GamepadXbox);
        Assert.Contains("[Shift]", keyboard);
        Assert.Contains("[Space]", keyboard);
        Assert.Contains("(LB)", xbox);
        Assert.DoesNotContain("[", xbox);
        Assert.Equal(0.0, MovementAssistRules.WrapAngle(0.0), 6);
        Assert.InRange(MovementAssistRules.WrapAngle(Math.PI * 3.0), -Math.PI, Math.PI);
        Assert.InRange(MovementAssistRules.WrapAngle(-Math.PI * 3.0), -Math.PI, Math.PI);
        Assert.Equal(0.0, MovementAssistRules.WrapAngle(double.NaN), 6);
        Assert.Equal(0.25, MovementAssistRules.WrapAngle(0.25), 6);
        Assert.Equal(-0.25, MovementAssistRules.WrapAngle(-0.25), 6);
    }
}

public class GameplayHintDirectorTests
{
    private static readonly GameplayHint StepHint = new()
    {
        Id = OnboardingStepIds.StationTakeContract,
        Kind = GameplayHintKind.NextStep,
        Title = "Возьмите контракт",
        Body = "Терминал в канцелярии",
        ActionHint = "[E] — терминал",
        Priority = 90,
    };

    private static readonly GameplayHint MovementTip = new()
    {
        Id = "tip.move",
        Kind = GameplayHintKind.Movement,
        Title = "Бег",
        ActionHint = "[Shift] — бежать",
        Priority = 120,
        OneShot = true,
        DurationSeconds = 5.0,
    };

    private static GameplayHint RepeatableTip(int priority = 80, double cooldown = 10.0) => new()
    {
        Id = "warn.fuel",
        Kind = GameplayHintKind.Warning,
        Title = "Мало топлива",
        ActionHint = "[R] — заправка",
        Priority = priority,
        OneShot = false,
        CooldownSeconds = cooldown,
        DurationSeconds = 4.0,
    };

    [Fact]
    public void Evaluate_SelectsHighestPriorityDeterministically()
    {
        var director = new GameplayHintDirector();
        var state = new OnboardingState();
        AssistProfile profile = AssistProfiles.Get(AssistProfileKind.Standard);
        var candidates = new[] { StepHint, MovementTip };
        HintPresentation? shown = director.Evaluate(candidates, state, profile, 1.0);
        Assert.NotNull(shown);
        Assert.Equal(MovementTip.Id, shown!.Value.Hint.Id);
        Assert.False(shown.Value.IsRepeat);
        Assert.Equal(1, shown.Value.SeenCount);
        Assert.Equal(1.0, shown.Value.ShownAtSeconds, 6);
        Assert.Equal(6.0, shown.Value.ExpiresAtSeconds, 6);

        var tieA = new GameplayHint { Id = "b", Kind = GameplayHintKind.Surface, Priority = 50 };
        var tieB = new GameplayHint { Id = "a", Kind = GameplayHintKind.Surface, Priority = 50 };
        var director2 = new GameplayHintDirector();
        HintPresentation? tie = director2.Evaluate(new[] { tieA, tieB }, new OnboardingState(), profile, 0.0);
        Assert.Equal("a", tie!.Value.Hint.Id);
    }

    [Fact]
    public void Evaluate_RespectsDisabledDismissedAndInvalid()
    {
        AssistProfile profile = AssistProfiles.Get(AssistProfileKind.Standard);
        var director = new GameplayHintDirector();
        var disabled = new OnboardingState { HintsEnabled = false };
        Assert.Null(director.Evaluate(new[] { StepHint }, disabled, profile, 0.0));

        var state = new OnboardingState();
        state.DismissHint(StepHint.Id);
        Assert.Null(director.Evaluate(new[] { StepHint }, state, profile, 0.0));
        Assert.Null(director.Evaluate(Array.Empty<GameplayHint>(), state, profile, 0.0));
        Assert.Null(director.Evaluate(null, state, profile, 0.0));
        Assert.False(GameplayHintDirector.IsAllowed(new GameplayHint { Id = "  " }, state, profile, 0.0));
        Assert.False(GameplayHintDirector.IsAllowed(null, state, profile, 0.0));
    }

    [Fact]
    public void OneShot_IsShownOnceAndNeverReturns()
    {
        AssistProfile profile = AssistProfiles.Get(AssistProfileKind.Standard);
        var state = new OnboardingState();
        var director = new GameplayHintDirector();
        HintPresentation? first = director.Evaluate(new[] { MovementTip }, state, profile, 1.0);
        Assert.Equal(MovementTip.Id, first!.Value.Hint.Id);
        Assert.Equal(1, state.HintSeenCount(MovementTip.Id));

        // Пока активная подсказка не истекла — возвращается кэш без повторной записи счётчика.
        HintPresentation? cached = director.Evaluate(new[] { MovementTip }, state, profile, 2.0);
        Assert.Equal(first, cached);
        Assert.Equal(1, state.HintSeenCount(MovementTip.Id));

        // После истечения одноразовая подсказка больше не выбирается.
        Assert.Null(director.Evaluate(new[] { MovementTip }, state, profile, 7.0));
        Assert.Equal(1, state.HintSeenCount(MovementTip.Id));
    }

    [Fact]
    public void ActiveHint_StaysWhileCandidateExistsAndClearsWhenRemoved()
    {
        AssistProfile profile = AssistProfiles.Get(AssistProfileKind.Standard);
        var state = new OnboardingState();
        var director = new GameplayHintDirector();
        HintPresentation? step = director.Evaluate(new[] { StepHint }, state, profile, 0.0);
        Assert.True(step!.Value.IsPersistent);
        HintPresentation? again = director.Evaluate(new[] { StepHint }, state, profile, 100.0);
        Assert.Equal(step, again);
        Assert.Equal(1, state.HintSeenCount(StepHint.Id));
        Assert.True(director.ActiveHint is not null);
        Assert.False(director.WasRepeat);

        var next = new GameplayHint { Id = "next.step", Kind = GameplayHintKind.NextStep, Title = "Дальше", Priority = 90 };
        HintPresentation? changed = director.Evaluate(new[] { next }, state, profile, 101.0);
        Assert.Equal("next.step", changed!.Value.Hint.Id);
        Assert.Equal(1, state.HintSeenCount("next.step"));
        Assert.Equal(1, state.HintSeenCount(StepHint.Id));
    }

    [Fact]
    public void Cooldown_BlocksRepeatUntilElapsedAndScalesWithProfile()
    {
        AssistProfile standard = AssistProfiles.Get(AssistProfileKind.Standard);
        var state = new OnboardingState();
        var director = new GameplayHintDirector();
        GameplayHint warn = RepeatableTip(cooldown: 10.0);
        HintPresentation? first = director.Evaluate(new[] { warn }, state, standard, 0.0);
        Assert.Equal("warn.fuel", first!.Value.Hint.Id);

        // Истекла длительность показа (4 с), но кулдаун 10 с ещё не прошёл.
        Assert.Null(director.Evaluate(new[] { warn }, state, standard, 5.0));
        HintPresentation? repeat = director.Evaluate(new[] { warn }, state, standard, 10.0);
        Assert.NotNull(repeat);
        Assert.True(repeat!.Value.IsRepeat);
        Assert.Equal(2, repeat.Value.SeenCount);
        Assert.Equal(2, state.HintSeenCount("warn.fuel"));

        // Новичок: кулдаун умножается на 0.5 → повтор раньше.
        AssistProfile beginner = AssistProfiles.Get(AssistProfileKind.Beginner);
        var state2 = new OnboardingState();
        var director2 = new GameplayHintDirector();
        director2.Evaluate(new[] { warn }, state2, beginner, 0.0);
        Assert.Null(director2.Evaluate(new[] { warn }, state2, beginner, 4.9));
        Assert.NotNull(director2.Evaluate(new[] { warn }, state2, beginner, 5.0));
    }

    [Fact]
    public void ProfileFiltering_HidesKindsDisallowedByPreset()
    {
        var director = new GameplayHintDirector();
        var state = new OnboardingState();
        var candidates = new[] { StepHint, MovementTip };
        HintPresentation? veteran = director.Evaluate(candidates, state, AssistProfiles.Get(AssistProfileKind.Veteran), 0.0);
        Assert.NotNull(veteran);
        Assert.Equal(StepHint.Id, veteran!.Value.Hint.Id);
        Assert.Equal(0, state.HintSeenCount(MovementTip.Id));
        Assert.False(GameplayHintDirector.IsKindAllowed(GameplayHintKind.Movement, AssistProfiles.Get(AssistProfileKind.Veteran)));
        Assert.False(GameplayHintDirector.IsKindAllowed(GameplayHintKind.Docking, AssistProfiles.Get(AssistProfileKind.Veteran)));
        Assert.True(GameplayHintDirector.IsKindAllowed(GameplayHintKind.Warning, AssistProfiles.Get(AssistProfileKind.Veteran)));
        Assert.True(GameplayHintDirector.IsKindAllowed(GameplayHintKind.Movement, AssistProfiles.Get(AssistProfileKind.Beginner)));
    }

    [Fact]
    public void DismissActive_PersistsDismissalAndStopsShowing()
    {
        AssistProfile profile = AssistProfiles.Get(AssistProfileKind.Standard);
        var state = new OnboardingState();
        var director = new GameplayHintDirector();
        Assert.NotNull(director.Evaluate(new[] { MovementTip, StepHint }, state, profile, 0.0));
        Assert.True(director.DismissActive(state));
        Assert.True(state.IsHintDismissed(MovementTip.Id));
        Assert.Null(director.ActiveHint);
        Assert.False(director.DismissActive(state));
        HintPresentation? fallback = director.Evaluate(new[] { MovementTip, StepHint }, state, profile, 0.0);
        Assert.Equal(StepHint.Id, fallback!.Value.Hint.Id);
    }

    [Fact]
    public void ActiveHint_UpdatesContentWhenSameIdCandidateChanges()
    {
        var director = new GameplayHintDirector();
        var state = new OnboardingState();
        AssistProfile profile = AssistProfiles.Get(AssistProfileKind.Beginner);
        var far = new GameplayHint
        {
            Id = OnboardingStepIds.StationTakeContract,
            Kind = GameplayHintKind.NextStep,
            Title = "Возьмите контракт на доске",
            Body = "Терминал в канцелярии",
            ActionHint = "канцелярия → [E] — открыть доску контрактов",
            Priority = 90,
            Dismissible = true,
        };
        GameplayHint near = far with { Title = "Откройте доску контрактов", ActionHint = "[E] — открыть доску контрактов" };

        HintPresentation? first = director.Evaluate(new[] { far }, state, profile, 0.0);
        Assert.NotNull(first);
        HintPresentation? second = director.Evaluate(new[] { near }, state, profile, 0.5);
        Assert.NotNull(second);
        Assert.Equal(first!.Value.ShownAtSeconds, second!.Value.ShownAtSeconds, 6);
        Assert.Equal("Откройте доску контрактов", second.Value.Hint.Title);
        Assert.Equal("[E] — открыть доску контрактов", second.Value.Hint.ActionHint);
        Assert.Equal(1, state.HintSeenCount(OnboardingStepIds.StationTakeContract));

        // Тот же контент не плодит записи и возвращает стабильную презентацию.
        HintPresentation? third = director.Evaluate(new[] { near }, state, profile, 0.6);
        Assert.Equal(second, third);
    }

    [Fact]
    public void Clear_AndNegativeTime_AreSafe()
    {
        AssistProfile profile = AssistProfiles.Get(AssistProfileKind.Standard);
        var state = new OnboardingState();
        var director = new GameplayHintDirector();
        director.Evaluate(new[] { MovementTip }, state, profile, double.NaN);
        Assert.Equal(0.0, state.HintLastShown(MovementTip.Id), 6);
        director.Clear();
        Assert.Null(director.ActiveHint);
        Assert.Null(director.ActivePresentation);
        Assert.False(director.WasRepeat);
        // После Clear одноразовый совет уже не возвращается, но его счётчик сохраняется.
        Assert.Null(director.Evaluate(new[] { MovementTip }, state, profile, -50.0));
        Assert.Equal(1, state.HintSeenCount(MovementTip.Id));
    }
}

public class QuickHelpAndPromptCatalogTests
{
    private static readonly HashSet<string> KnownGuideArticles = new(StringComparer.Ordinal)
    {
        "seven-priorities",
        "flight-controls",
        "station-free-roam",
        "mission-board-l",
        "market-cargo-refuel",
        "fuel-delta-v-v2",
    };

    [Fact]
    public void QuickHelp_EntriesAreShortUniqueAndReferenceRealGuideArticles()
    {
        IReadOnlyList<QuickHelpEntry> all = QuickHelpCatalog.All;
        Assert.True(all.Count >= 15);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (QuickHelpEntry entry in all)
        {
            Assert.True(ids.Add(entry.Id), "Дубликат id: " + entry.Id);
            Assert.False(string.IsNullOrWhiteSpace(entry.Title));
            Assert.False(string.IsNullOrWhiteSpace(entry.ShortLine));
            Assert.False(string.IsNullOrWhiteSpace(entry.Detail));
            Assert.True(entry.Title.Length <= 48, entry.Id + ": длинный заголовок");
            Assert.True(entry.ShortLine.Length <= 100, entry.Id + ": длинная строка");
            Assert.True(entry.Detail.Length <= 160, entry.Id + ": длинное пояснение");
            Assert.True(string.IsNullOrEmpty(entry.GuideArticleId) || KnownGuideArticles.Contains(entry.GuideArticleId),
                entry.Id + ": неизвестная статья путеводителя " + entry.GuideArticleId);
            Assert.NotNull(QuickHelpCatalog.Find(entry.Id));
        }

        Assert.Null(QuickHelpCatalog.Find("does-not-exist"));
        Assert.Null(QuickHelpCatalog.Find(null));
        Assert.Null(QuickHelpCatalog.Find("  "));
    }

    [Fact]
    public void QuickHelp_ForCategoryAndStageCoverAllStages()
    {
        IReadOnlyList<QuickHelpEntry> movement = QuickHelpCatalog.ForCategory(QuickHelpCategory.Movement);
        Assert.True(movement.Count >= 3);
        Assert.All(movement, entry => Assert.Equal(QuickHelpCategory.Movement, entry.Category));
        foreach (OnboardingStage stage in Enum.GetValues<OnboardingStage>())
        {
            IReadOnlyList<QuickHelpEntry> entries = QuickHelpCatalog.ForStage(stage);
            Assert.NotEmpty(entries);
            Assert.All(entries, entry => Assert.True(QuickHelpCatalog.Find(entry.Id) is not null));
        }

        Assert.Contains(QuickHelpCatalog.ForStage(OnboardingStage.StationHub), e => e.Id == "station-contracts");
        Assert.Contains(QuickHelpCatalog.ForStage(OnboardingStage.Surface), e => e.Id == "surface-return");
    }

    [Fact]
    public void QuickHelp_KeysLineRendersDeviceGlyphs()
    {
        QuickHelpEntry sprint = QuickHelpCatalog.Find("move-station")!;
        string keyboard = QuickHelpCatalog.KeysLine(sprint, InputDeviceKind.KeyboardMouse);
        string xbox = QuickHelpCatalog.KeysLine(sprint, InputDeviceKind.GamepadXbox);
        Assert.Contains("[Shift]", keyboard);
        Assert.Contains("(LB)", xbox);
        Assert.DoesNotContain("[", xbox);
        Assert.True(QuickHelpCatalog.KeysLine(new QuickHelpEntry(), InputDeviceKind.KeyboardMouse) == string.Empty);
        Assert.Throws<ArgumentNullException>(() => QuickHelpCatalog.KeysLine(null!, InputDeviceKind.KeyboardMouse));
    }

    [Fact]
    public void ContextualPrompts_AllContextsResolveShortTextForAllDevices()
    {
        foreach (PromptContext context in Enum.GetValues<PromptContext>())
        {
            Assert.NotNull(ContextualPromptCatalog.Find(context));
            foreach (InputDeviceKind device in Enum.GetValues<InputDeviceKind>())
            {
                ResolvedPrompt? prompt = ContextualPromptCatalog.Resolve(context, device, asciiOnly: device == InputDeviceKind.GamepadPlayStation);
                Assert.NotNull(prompt);
                Assert.False(string.IsNullOrWhiteSpace(prompt!.Text));
                Assert.DoesNotContain("{", prompt.Text);
                Assert.DoesNotContain("?", prompt.Text);
                Assert.DoesNotContain("  ", prompt.Text);
                Assert.True(prompt.Text.Length <= 110, prompt.Id + ": " + prompt.Text);
                if (device != InputDeviceKind.KeyboardMouse)
                {
                    Assert.DoesNotContain("[Shift]", prompt.Text);
                    Assert.DoesNotContain("[E]", prompt.Text);
                }
                else
                {
                    Assert.Contains("[", prompt.Text);
                }
            }
        }
    }

    [Fact]
    public void ContextualPrompts_ResolveAllIsSortedAndDeterministic()
    {
        IReadOnlyList<ResolvedPrompt> all = ContextualPromptCatalog.ResolveAll(InputDeviceKind.KeyboardMouse);
        Assert.Equal(ContextualPromptCatalog.All.Count, all.Count);
        for (int i = 1; i < all.Count; i++)
        {
            Assert.True(all[i - 1].Priority >= all[i].Priority);
        }

        ResolvedPrompt? dock = ContextualPromptCatalog.Resolve(PromptContext.FlightDock, InputDeviceKind.KeyboardMouse);
        Assert.Equal("[G]", dock!.Text.Substring(dock.Text.IndexOf('['), 3));
        Assert.Contains("пристыковаться", dock.Text);
        ResolvedPrompt? xbox = ContextualPromptCatalog.Resolve(PromptContext.SurfaceSprint, InputDeviceKind.GamepadXbox);
        Assert.Contains("(LB)", xbox!.Text);
        Assert.Null(ContextualPromptCatalog.Resolve((PromptContext)999, InputDeviceKind.KeyboardMouse));
        Assert.Equal(
            ContextualPromptCatalog.ResolveAll(InputDeviceKind.KeyboardMouse).Select(p => p.Text),
            ContextualPromptCatalog.ResolveAll(InputDeviceKind.KeyboardMouse).Select(p => p.Text));
    }

    [Fact]
    public void OnboardingHelpBinding_IsFreeF2AndAllowedInFlight()
    {
        IReadOnlyList<Binding> keyboard = BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.OnboardingHelp);
        Assert.Contains(keyboard, b => b.Device == BindingDevice.Keyboard && b.Code == (int)KeyId.F2 && b.IsPhysical);
        Assert.Empty(BindingTable.GetDeviceDefaults(InputDeviceKind.GamepadXbox, InputAction.OnboardingHelp));
        Assert.Null(BindingTable.FindConflict(InputAction.OnboardingHelp, Binding.Key(KeyId.F2)));
        Assert.Empty(BindingTable.Validate());
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.OnboardingHelp));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.OnboardingHelp));
        Assert.Equal("[F2]", PromptFormatter.Prompt(InputAction.OnboardingHelp, InputDeviceKind.KeyboardMouse));
        Assert.Equal("—", PromptFormatter.Glyph(InputAction.OnboardingHelp, InputDeviceKind.GamepadXbox));
        Assert.Contains("[F2]", PromptFormatter.Format("{onboarding} — помощь", InputDeviceKind.KeyboardMouse));
    }
}

public class OnboardingArchitectureTests
{
    [Fact]
    public void OnboardingCoreSources_HaveNoForbiddenApisGodotOrConsole()
    {
        string root = FindRepositoryRoot();
        string dir = Path.Combine(root, "src", "Core", "Onboarding");
        string[] files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Guid.NewGuid",
            "GetHashCode",
            "Environment.TickCount",
            "Console.WriteLine",
            "GD.Print",
            "using Godot",
            "TODO: [TECH]",
            "System.IO",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.False(
                    text.Contains(token, StringComparison.OrdinalIgnoreCase),
                    $"{Path.GetFileName(file)} содержит запрещённый токен «{token}».");
            }
        }
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, "src", "Core", "Onboarding")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Не удалось найти корень репозитория от каталога тестов.");
    }
}
