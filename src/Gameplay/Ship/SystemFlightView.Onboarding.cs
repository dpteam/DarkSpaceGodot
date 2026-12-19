using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Onboarding;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Onboarding;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Онбординг и помощь игроку в полёте/на поверхности: компактная карточка «Что дальше?»,
// одноразовые советы и разворачиваемая панель краткой помощи (F2). Правила и тексты — в
// DarkSpace.Core.Onboarding; сохранение — user://onboarding.json (отдельно от settings.json).
public partial class SystemFlightView
{
    private const float OnboardingFlightPanelX = 8.0f;
    private const float OnboardingFlightPanelY = 150.0f;
    private const float OnboardingSurfacePanelX = 8.0f;
    private const float OnboardingSurfacePanelY = 198.0f;
    private const double OnboardingSprintHintDelaySeconds = 1.2;
    private const double OnboardingNearShipMeters = 2.6;

    private readonly GameplayHintDirector _onboardingDirector = new();
    private readonly List<GameplayHint> _onboardingCandidates = new();
    private OnboardingOverlay? _onboardingOverlay;
    private OnboardingStage _onboardingStage = OnboardingStage.Flight;
    private double _onboardingClock;
    private double _onboardingStageEnteredAt;
    private double _lastOnboardingShownAt = -1.0;
    private bool _onboardingExpanded;
    private bool _onboardingSprintUsed;
    private bool _onboardingSprintLatched;

    /// <summary>Создаёт оверлей онбординга первым ребёнком HUD-слоя (под штампами и модалками).</summary>
    private void SetupOnboardingUi()
    {
        OnboardingStore.EnsureLoaded();
        _onboardingOverlay = new OnboardingOverlay
        {
            Name = "OnboardingOverlay",
            PanelX = OnboardingFlightPanelX,
            PanelY = OnboardingFlightPanelY,
        };
        _hudFrame.AddChild(_onboardingOverlay);
        _onboardingOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // Карточка/вкладка «? F2» рисуется поверх рамы кокпита: иначе левый пилон обрезает её.
        _hudFrame.MoveChild(_onboardingOverlay, _hudFrame.GetChildCount() - 1);
        _onboardingOverlay.ToggleExpandedRequested += OnOnboardingToggleExpandedRequested;
        _onboardingOverlay.ProfileSelected += OnOnboardingProfileSelected;
        _onboardingOverlay.HintsEnabledToggled += OnOnboardingHintsToggled;
        _onboardingOverlay.CardCollapsedToggled += OnOnboardingCardCollapsedToggled;
        _onboardingOverlay.DismissRequested += OnOnboardingDismissRequested;
    }

    /// <summary>
    /// Ранний кадр онбординга: горячие клавиши (F2, Esc, D-pad), часы подсказок и быстрое скрытие
    /// при паузе/модалке/фото/интерьере/док-хабе. Вызывается в начале <c>_Process</c>.
    /// </summary>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void SyncOnboardingFrame(double delta)
    {
        if (_onboardingOverlay is null)
        {
            return;
        }

        if (!IsOnboardingAllowed())
        {
            if (_onboardingExpanded)
            {
                _onboardingExpanded = false;
            }

            _onboardingOverlay.HideOverlay();
            OnboardingStore.SaveNowIfDirty();
            return;
        }

        _onboardingClock += Math.Max(0.0, delta);
        ProcessOnboardingHotkeys();
        OnboardingStore.SaveNowIfDirty();
    }

    /// <summary>
    /// Разрешён ли показ карточки/советов сейчас: корень полёта или прогулка по поверхности,
    /// без паузы, модалок, фоторежима, сводки, док-хаба, интерьера и чата.
    /// </summary>
    /// <returns><see langword="true"/>, если онбординг можно показывать.</returns>
    private bool IsOnboardingAllowed()
    {
        if (_onboardingOverlay is null)
        {
            return false;
        }

        if (_leaving || _warp.IsTransitioning || _netDisconnected || _pauseOpen || _photoOpen || _summaryOpen
            || _dockedHubOpen || _interiorOpen)
        {
            return false;
        }

        if (AnyModalOpen() || WheelOpen || WheelGuardTimer > 0f || DiagnosticsOverlay.IsOpen || _inventoryPanel.IsOpen)
        {
            return false;
        }

        if (!Controls.AppFocused || !HudOverlayPolicy.FlightMarkersVisible(_overlayStack))
        {
            return false;
        }

        if (_surfaceWalking)
        {
            return true;
        }

        LandingPhase phase = _lastPresentSnapshot?.Landing.Phase ?? LandingPhase.None;
        return phase == LandingPhase.None;
    }

    /// <summary>
    /// Пересчитывает ситуацию, следующий шаг и активную подсказку; обновляет оверлей.
    /// Вызывается после <c>UpdateGuidance</c> в полёте и после <c>UpdateSurfaceWalking</c> на поверхности.
    /// </summary>
    /// <param name="present">Интерполированный снимок текущего кадра.</param>
    /// <param name="currentSnapshot">Последний целый снимок.</param>
    private void UpdateOnboarding(SimulationSnapshot present, SimulationSnapshot currentSnapshot)
    {
        if (_onboardingOverlay is null)
        {
            return;
        }

        if (!IsOnboardingAllowed())
        {
            _onboardingOverlay.HideOverlay();
            return;
        }

        OnboardingStore.EnsureLoaded();
        OnboardingState state = OnboardingStore.Current;
        AssistProfile profile = AssistProfiles.Get(state.Profile);
        OnboardingSituation situation = BuildOnboardingSituation(present, currentSnapshot);
        OnboardingStage stage = situation.Stage;
        if (stage != _onboardingStage)
        {
            _onboardingStage = stage;
            _onboardingStageEnteredAt = _onboardingClock;
            _onboardingSprintUsed = false;
            _onboardingSprintLatched = false;
            _onboardingDirector.Clear();
        }

        if (stage == OnboardingStage.Surface && Controls.IsPressed(InputAction.Sprint))
        {
            _onboardingSprintUsed = true;
        }

        OnboardingStep? step = NextStepAdvisor.Advise(situation);
        _onboardingCandidates.Clear();
        if (state.HintsEnabled && profile.ShowContextCard && step is not null)
        {
            _onboardingCandidates.Add(new GameplayHint
            {
                Id = step.Id,
                Kind = GameplayHintKind.NextStep,
                Title = step.Title,
                Body = step.Detail,
                ActionHint = step.ActionHint,
                Priority = step.Priority,
                OneShot = false,
                // Карточка шага больше не висит вечно: 4–6 секунд, затем пауза до повторного
                // показа. Подробности шага всегда доступны в путеводителе (H/F1) и по F2.
                CooldownSeconds = HudHintLifetime.ResolveRepeatCooldownSeconds(0.0),
                DurationSeconds = HudHintLifetime.ResolveVisibleSeconds(profile.QuickTipDurationSeconds),
                Dismissible = false,
                GuideArticleId = step.GuideArticleId,
            });
            AddOnboardingTips(situation, state, profile);
        }

        HintPresentation? presentation = _onboardingDirector.Evaluate(_onboardingCandidates, state, profile, _onboardingClock);
        if (presentation is { } shown && Math.Abs(shown.ShownAtSeconds - _lastOnboardingShownAt) > 1.0e-9)
        {
            _lastOnboardingShownAt = shown.ShownAtSeconds;
            OnboardingStore.MarkDirty();
        }

        float tipLeft = 0.0f;
        float tipTotal = 0.0f;
        if (presentation is { } current && current.Hint.DurationSeconds > 0.0 && !double.IsPositiveInfinity(current.ExpiresAtSeconds))
        {
            tipLeft = (float)Math.Max(0.0, current.ExpiresAtSeconds - _onboardingClock);
            tipTotal = (float)current.Hint.DurationSeconds;
        }

        _onboardingOverlay.PanelX = stage == OnboardingStage.Surface ? OnboardingSurfacePanelX : OnboardingFlightPanelX;
        _onboardingOverlay.PanelY = stage == OnboardingStage.Surface ? OnboardingSurfacePanelY : OnboardingFlightPanelY;
        _onboardingOverlay.Present(
            state,
            profile,
            step,
            presentation?.Hint,
            _onboardingExpanded,
            stage,
            (float)_onboardingClock,
            tipLeft,
            tipTotal);
    }

    private OnboardingSituation BuildOnboardingSituation(SimulationSnapshot present, SimulationSnapshot currentSnapshot)
    {
        InputDeviceKind device = Controls.HintDevice;
        bool ascii = Controls.AsciiFallback;
        if (_surfaceWalking)
        {
            ExpeditionSnapshot expedition = currentSnapshot.Expedition;
            WalkerSnapshot walker = expedition.Walker;
            bool nearShip = false;
            int total = 0;
            if (_surfaceLayout is not null)
            {
                double dx = walker.X - _surfaceLayout.HatchX;
                double dz = walker.Z - _surfaceLayout.HatchZ;
                nearShip = Math.Sqrt((dx * dx) + (dz * dz)) <= OnboardingNearShipMeters;
                total = SurfaceInteraction.TotalCollectibles(_surfaceLayout);
            }

            bool hazardUrgent = expedition.Outside && _surfaceHud?.Hazard is { IsAlarm: true };
            return new OnboardingSituation
            {
                Stage = OnboardingStage.Surface,
                Device = device,
                AsciiOnly = ascii,
                SurfaceCollected = _surfacePresence.Exploration.CollectedCount,
                SurfaceTotal = total,
                SurfaceNearShip = nearShip,
                SurfaceHazardUrgent = hazardUrgent,
            };
        }

        int targetIndex = present.TargetBodyIndex;
        bool targetIsStation = targetIndex == WorldSimulation.StationTargetIndex && _model.HasStation;
        bool targetIsBody = targetIndex >= 0 && targetIndex < _model.BodyCount;
        bool hasTarget = targetIsStation || targetIsBody;
        string stationName = _model.Station?.Name is { Length: > 0 } modelStation
            ? modelStation
            : present.StationName ?? string.Empty;
        double stationDistance = _model.HasStation
            ? _model.DistanceToStation(present.Position, present.SimTime)
            : 0.0;
        string targetName = string.Empty;
        PlanetType targetType = PlanetType.Rocky;
        double targetDistance = 0.0;
        double targetApproach = 0.0;
        if (targetIsStation)
        {
            targetName = stationName.Length > 0 ? stationName : "станция";
            targetDistance = stationDistance;
        }
        else if (targetIsBody)
        {
            SystemBody body = _model.Body(targetIndex);
            targetName = body.Planet.Name;
            targetType = body.Planet.Type;
            targetDistance = _model.DistanceToBody(targetIndex, present.Position, present.SimTime);
            targetApproach = _model.LandingApproachRadius(targetIndex);
        }

        bool classic = CurrentFlightMode == FlightMode.EliteAligned;
        bool missionReady = currentSnapshot.Mission is { Status: MissionStatus.ReadyToReport };
        bool landingCancellable = LandingPresentation.IsCancellable(present.Landing.Phase, present.Landing.Progress);
        bool fuelEnough = present.Fuel + 1.0e-9 >= LandingFuelReserve;
        return new OnboardingSituation
        {
            Stage = OnboardingStage.Flight,
            Device = device,
            AsciiOnly = ascii,
            Destroyed = present.Destroyed,
            DockedStation = present.DockedStation,
            StationName = stationName,
            HasStation = _model.HasStation,
            StationDistanceAu = stationDistance,
            StationCaptureRadiusAu = _model.StationCaptureRadius,
            StationDockAssistRadiusAu = classic ? StationDockAssistRadius : 0.0,
            CanAutoNav = classic,
            CanSupercruise = classic,
            AutoNavActive = present.AutoNav.Active,
            Supercruise = present.Supercruise,
            CascadePhase = present.CascadeDrive.Phase,
            HasTarget = hasTarget,
            TargetIsStation = targetIsStation,
            TargetBodyIndex = targetIsBody ? targetIndex : -1,
            TargetName = targetName,
            TargetPlanetType = targetType,
            TargetDistanceAu = targetDistance,
            TargetApproachRadiusAu = targetApproach,
            LandingFuelEnough = fuelEnough,
            MissionReadyToReport = missionReady,
            LandingPhase = present.Landing.Phase,
            LandingCancellable = landingCancellable,
            LandingBodyIndex = present.Landing.BodyIndex,
        };
    }

    private void AddOnboardingTips(
        OnboardingSituation situation,
        OnboardingState state,
        AssistProfile profile)
    {
        if (!state.HintsEnabled || !profile.ShowQuickTips)
        {
            return;
        }

        double duration = profile.QuickTipDurationSeconds > 0.0 ? profile.QuickTipDurationSeconds : 6.0;
        if (situation.Stage == OnboardingStage.Flight)
        {
            bool flying = !situation.Destroyed && !situation.DockedStation
                && situation.LandingPhase == LandingPhase.None
                && situation.CascadePhase == CascadeDrivePhase.Idle;

            if (profile.ShowMovementTips && flying)
            {
                AddTip(
                    "tip.flight.thrust",
                    GameplayHintKind.Movement,
                    "Как лететь",
                    "Shift — лететь вперёд, Ctrl — тормозить. Мышь поворачивает корабль.",
                    Controls.Format("{thrust_forward} — лететь вперёд · {thrust_back} — тормозить"),
                    175,
                    true,
                    0.0,
                    duration,
                    "flight-controls");
            }

            if (flying && situation.CanAutoNav && situation.HasTarget && !situation.AutoNavActive)
            {
                bool targetFar = situation.TargetIsStation
                    ? situation.StationDistanceAu > situation.StationCaptureRadiusAu
                    : situation.TargetDistanceAu > situation.TargetApproachRadiusAu;
                if (targetFar)
                {
                    AddTip(
                        "tip.flight.autopilot",
                        GameplayHintKind.Docking,
                        "Автопилот",
                        "Автопилот сам доведёт корабль к выбранной цели. Нажмите ещё раз, чтобы отменить.",
                        Controls.Format("{autonav} — автопилот · {target_next} — другая цель"),
                        170,
                        true,
                        0.0,
                        duration,
                        "flight-controls");
                }
            }

            bool guideStation = situation.MissionReadyToReport && situation.HasStation;
            bool stationTarget = guideStation || (situation.HasTarget && situation.TargetIsStation && situation.HasStation);
            if (stationTarget && profile.ShowDockingHints)
            {
                DockAssistSignal dock = MovementAssistRules.EvaluateDockAssist(
                    situation.StationDistanceAu,
                    situation.StationCaptureRadiusAu,
                    situation.StationDockAssistRadiusAu);
                if (dock.Proximity == ApproachProximity.Assisted)
                {
                    AddTip(
                        "tip.dock.assist",
                        GameplayHintKind.Docking,
                        "Станция в зоне доводки",
                        "Корабль сам подойдёт к доку и пристыкуется — можно не целиться вручную.",
                        Controls.Format("{dock} — авто-доводка к станции"),
                        195,
                        true,
                        0.0,
                        duration,
                        "station-free-roam");
                }
            }

            if (situation.HasTarget && !situation.TargetIsStation && profile.ShowLandingHints
                && situation.LandingPhase == LandingPhase.None)
            {
                LandingAssistSignal landing = MovementAssistRules.EvaluateLandingAssist(
                    situation.TargetDistanceAu,
                    situation.TargetApproachRadiusAu,
                    situation.LandingFuelEnough,
                    situation.TargetPlanetType == PlanetType.GasGiant);
                if (landing.CanLand)
                {
                    AddTip(
                        "tip.flight.landing",
                        GameplayHintKind.Landing,
                        "Можно садиться",
                        "Автопосадка сама посадит корабль на площадку.",
                        Controls.Format("{land} — посадка"),
                        195,
                        true,
                        0.0,
                        duration,
                        "flight-controls");
                }
                else if (landing.NeedsFuel)
                {
                    AddTip(
                        "warn.landing.fuel",
                        GameplayHintKind.Warning,
                        "Мало топлива для посадки и взлёта",
                        "На посадку и взлёт нужно топливо — сначала заправьтесь на станции.",
                        "Стыкуйтесь со станцией (" + Controls.Prompt(InputAction.FlightDock)
                            + ") и заправьтесь (" + Controls.Prompt(InputAction.FlightRefuel) + ")",
                        280,
                        false,
                        45.0,
                        duration,
                        "fuel-delta-v-v2");
                }
            }

            if (situation.DockedStation && !situation.Destroyed)
            {
                AddTip(
                    "tip.docked.save",
                    GameplayHintKind.Surface,
                    "Сохранение",
                    "F5 — быстро сохранить рейс, F9 — быстро загрузить. Слоты — в паузе.",
                    Controls.Format("{save} — сохранить · {pause} — пауза и слоты"),
                    185,
                    true,
                    0.0,
                    duration,
                    string.Empty);
            }
        }
        else if (situation.Stage == OnboardingStage.Surface)
        {
            bool seenSprint = state.HintSeenCount("tip.surface.sprint") > 0;
            if (MovementAssistRules.ShouldShowSprintHint(
                    profile,
                    _onboardingSprintUsed || seenSprint,
                    _onboardingClock - _onboardingStageEnteredAt,
                    OnboardingSprintHintDelaySeconds))
            {
                string body = profile.ToggleSprint
                    ? "Нажмите Shift один раз, чтобы включить бег, ещё раз — чтобы перейти на шаг."
                    : "Удерживайте Shift, чтобы бежать быстрее. Прыжок — Space.";
                AddTip(
                    "tip.surface.sprint",
                    GameplayHintKind.Movement,
                    "Бег на поверхности",
                    body,
                    Controls.Format("{sprint} — бег · {jump} — прыжок"),
                    135,
                    true,
                    0.0,
                    duration,
                    string.Empty);
            }
        }
    }

    private void AddTip(
        string id,
        GameplayHintKind kind,
        string title,
        string body,
        string actionHint,
        int priority,
        bool oneShot,
        double cooldownSeconds,
        double durationSeconds,
        string guideArticleId)
    {
        _onboardingCandidates.Add(new GameplayHint
        {
            Id = id,
            Kind = kind,
            Title = title,
            Body = body,
            ActionHint = actionHint,
            Priority = priority,
            OneShot = oneShot,
            // Все советы ограничены 4–6 секундами; повторяемые — не чаще кулдауна,
            // чтобы HUD не превращался в бесконечную ленту подсказок.
            CooldownSeconds = cooldownSeconds > 0.0
                ? HudHintLifetime.ResolveRepeatCooldownSeconds(cooldownSeconds)
                : 0.0,
            DurationSeconds = HudHintLifetime.ResolveVisibleSeconds(durationSeconds),
            Dismissible = true,
            GuideArticleId = guideArticleId,
        });
    }

    private void ProcessOnboardingHotkeys()
    {
        if (!Controls.AppFocused || Controls.Current != InputContext.Flight)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.OnboardingHelp))
        {
            Controls.Consume(InputAction.OnboardingHelp);
            ToggleOnboardingExpanded();
            return;
        }

        if (!_onboardingExpanded)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiPause) || Controls.PressedOnce(InputAction.UiBack)
            || Controls.PressedOnce(InputAction.UiConfirm))
        {
            Controls.Consume(InputAction.UiPause);
            Controls.Consume(InputAction.UiBack);
            Controls.Consume(InputAction.UiConfirm);
            _onboardingExpanded = false;
            AudioDirector.PlayUi(UiCue.PanelClose, -6f);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiLeft))
        {
            Controls.Consume(InputAction.UiLeft);
            Controls.Consume(InputAction.FlightRollLeft);
            SelectOnboardingProfile(AssistProfiles.Cycle(OnboardingStore.Current.Profile, -1));
        }

        if (Controls.PressedOnce(InputAction.UiRight))
        {
            Controls.Consume(InputAction.UiRight);
            Controls.Consume(InputAction.FlightRollRight);
            SelectOnboardingProfile(AssistProfiles.Cycle(OnboardingStore.Current.Profile, 1));
        }

        if (Controls.PressedOnce(InputAction.UiDown))
        {
            Controls.Consume(InputAction.UiDown);
            Controls.Consume(InputAction.FlightTargetPrev);
            ToggleOnboardingHints();
        }
    }

    /// <summary>
    /// Клавиши 1/2/3/0/C, пока открыта панель помощи (и 1–4 на поверхности — быстрые слоты,
    /// когда панель закрыта). Вызывается из <c>_UnhandledInput</c> до обработки остальных клавиш.
    /// </summary>
    /// <param name="event">Событие ввода.</param>
    /// <returns><see langword="true"/>, если событие обработано онбордингом.</returns>
    private bool HandleOnboardingRawEvent(InputEvent @event)
    {
        if (_onboardingOverlay is not { Active: true }
            || !Controls.AppFocused
            || @event is not InputEventKey { Pressed: true, Echo: false } key
            || Controls.Current != InputContext.Flight)
        {
            return false;
        }

        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;

        // F3 — быстрое переключение профиля помощи по кругу (Новичок → Стандарт → Ветеран)
        // без открытия панели: эффект профиля виден сразу по карточке и подсказкам.
        if (code == Key.F3)
        {
            SelectOnboardingProfile(AssistProfiles.Cycle(OnboardingStore.Current.Profile, 1));
            GetViewport()?.SetInputAsHandled();
            return true;
        }

        if (!_onboardingExpanded)
        {
            return false;
        }

        switch (code)
        {
            case Key.Key1:
                SelectOnboardingProfile(AssistProfileKind.Beginner);
                break;
            case Key.Key2:
                SelectOnboardingProfile(AssistProfileKind.Standard);
                break;
            case Key.Key3:
                SelectOnboardingProfile(AssistProfileKind.Veteran);
                break;
            case Key.Key0:
                ToggleOnboardingHints();
                break;
            case Key.C:
                ToggleOnboardingCardCollapsed();
                break;
            default:
                return false;
        }

        GetViewport()?.SetInputAsHandled();
        return true;
    }

    private void ToggleOnboardingExpanded()
    {
        _onboardingExpanded = !_onboardingExpanded;
        if (_onboardingExpanded && !_surfaceWalking)
        {
            ReleaseFlightControls();
        }

        AudioDirector.PlayUi(_onboardingExpanded ? UiCue.PanelOpen : UiCue.PanelClose, -6f);
    }

    private void SelectOnboardingProfile(AssistProfileKind kind)
    {
        OnboardingState state = OnboardingStore.Current;
        if (state.Profile == kind)
        {
            return;
        }

        state.Profile = AssistProfiles.NormalizeKind(kind);
        OnboardingStore.MarkDirty();
        OnboardingStore.SaveNowIfDirty();
        _onboardingDirector.Clear();
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    private void ToggleOnboardingHints()
    {
        OnboardingState state = OnboardingStore.Current;
        state.HintsEnabled = !state.HintsEnabled;
        OnboardingStore.MarkDirty();
        OnboardingStore.SaveNowIfDirty();
        _onboardingDirector.Clear();
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    private void ToggleOnboardingCardCollapsed()
    {
        OnboardingState state = OnboardingStore.Current;
        state.CardCollapsed = !state.CardCollapsed;
        OnboardingStore.MarkDirty();
        OnboardingStore.SaveNowIfDirty();
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    private void OnOnboardingToggleExpandedRequested() => ToggleOnboardingExpanded();

    private void OnOnboardingProfileSelected(AssistProfileKind kind) => SelectOnboardingProfile(kind);

    private void OnOnboardingHintsToggled() => ToggleOnboardingHints();

    private void OnOnboardingCardCollapsedToggled() => ToggleOnboardingCardCollapsed();

    private void OnOnboardingDismissRequested()
    {
        OnboardingState state = OnboardingStore.Current;
        if (_onboardingDirector.DismissActive(state))
        {
            OnboardingStore.MarkDirty();
            OnboardingStore.SaveNowIfDirty();
            AudioDirector.PlayUi(UiCue.Click, -6f);
        }
    }
}
