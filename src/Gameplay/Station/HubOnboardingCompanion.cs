using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Onboarding;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Onboarding;
using Godot;

namespace DarkSpace.Gameplay.Station;

/// <summary>
/// Готовый standalone-компонент онбординга для 3D-хаба станции: подключается к
/// <see cref="StationHubView"/> снаружи (без правок <c>StationHubView.cs</c>), создаёт свой
/// <see cref="CanvasLayer"/> с <see cref="OnboardingOverlay"/> и показывает «Что дальше?»:
/// клерк → контракт → шлюз, а также заправку/рынок/верфь по контексту.
/// </summary>
/// <remarks>
/// <para>
/// Подключается из <c>StationHubController</c> (и для предрейсового хаба из <c>MainMenu</c>, и для
/// докового хаба поверх полёта) и получает контекст контракта/топлива/груза через <see cref="Configure"/>.
/// </para>
/// <para>
/// Компонент только читает публичные свойства хаба (<c>IsPlaying</c>, <c>IsInputBlocked</c>,
/// <c>IsLaunching</c>, <c>EmoteWheelOpen</c>, <c>CurrentInteractable</c>) и состояние из
/// <c>OnboardingStore</c> (тот же <c>user://onboarding.json</c>, что и у полёта). Ввод хаба не меняется:
/// F2 открывает панель помощи, F3 переключает профиль помощи, клики/тапы обрабатывает сам оверлей,
/// пока указатель доступен. Карточка скрывается в модалках, паузе, путеводителе и сцене старта.
/// </para>
/// </remarks>
public partial class HubOnboardingCompanion : Node
{
    private const float DefaultPanelX = 8.0f;
    // Левая середина экрана: ниже верхней строки/плашки цели справа (y 32..121) и выше
    // тоста/промпта/нижней строки ведения (y 296..469), читаемо на 640×480.
    private const float DefaultPanelY = 148.0f;

    private readonly GameplayHintDirector _director = new();
    private readonly List<GameplayHint> _candidates = new();
    private StationHubView? _hub;
    private CanvasLayer? _layer;
    private OnboardingOverlay? _overlay;
    private double _clock;
    private double _lastShownAt = -1.0;
    private bool _expanded;
    private bool _subscribed;

    /// <summary>Оверлей помощи (или <see langword="null"/> до <see cref="Attach"/>).</summary>
    public OnboardingOverlay? Overlay => _overlay;

    /// <summary>Есть ли у игрока активный контракт (задаёт интегратор).</summary>
    public bool HasActiveMission { get; set; }

    /// <summary>Контракт уже выбран в предрейсовом хабе.</summary>
    public bool HasPendingOffer { get; set; }

    /// <summary>На доске есть предложения контрактов.</summary>
    public bool HasOffers { get; set; } = true;

    /// <summary>Топлива мало — пора к терминалу заправки.</summary>
    public bool LowFuel { get; set; }

    /// <summary>В трюме есть товар на продажу.</summary>
    public bool HasCargoToSell { get; set; }

    /// <summary>На верфи есть предложение.</summary>
    public bool ShipyardAvailable { get; set; }

    /// <summary>Подключает компонент к хабу и создаёт слой с оверлеем.</summary>
    /// <param name="hub">3D-хаб станции.</param>
    /// <param name="layer">Номер CanvasLayer (по умолчанию 19 — выше HUD хаба (10), ниже модалок контроллера (20)).</param>
    public void Attach(StationHubView hub, int layer = 19)
    {
        ArgumentNullException.ThrowIfNull(hub);
        if (ReferenceEquals(_hub, hub) && _overlay is not null)
        {
            return;
        }

        Detach();
        _hub = hub;
        _layer = new CanvasLayer { Name = "HubOnboardingLayer", Layer = layer };
        AddChild(_layer);
        _overlay = new OnboardingOverlay
        {
            Name = "HubOnboardingOverlay",
            PanelX = DefaultPanelX,
            PanelY = DefaultPanelY,
        };
        _layer.AddChild(_overlay);
        _overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _overlay.ToggleExpandedRequested += OnToggleExpanded;
        _overlay.ProfileSelected += OnProfileSelected;
        _overlay.HintsEnabledToggled += OnHintsToggled;
        _overlay.CardCollapsedToggled += OnCardCollapsedToggled;
        _overlay.DismissRequested += OnDismissRequested;
        _subscribed = true;
    }

    /// <summary>Отключает компонент и удаляет созданный слой.</summary>
    public void Detach()
    {
        if (_overlay is not null && _subscribed)
        {
            _overlay.ToggleExpandedRequested -= OnToggleExpanded;
            _overlay.ProfileSelected -= OnProfileSelected;
            _overlay.HintsEnabledToggled -= OnHintsToggled;
            _overlay.CardCollapsedToggled -= OnCardCollapsedToggled;
            _overlay.DismissRequested -= OnDismissRequested;
        }

        _subscribed = false;
        if (_layer is not null && IsInstanceValid(_layer))
        {
            _layer.QueueFree();
        }

        _layer = null;
        _overlay = null;
        _hub = null;
        _expanded = false;
        _director.Clear();
    }

    /// <summary>Задаёт контекст контрактов/экономики для выбора следующего шага.</summary>
    /// <param name="hasActiveMission">Есть активный контракт.</param>
    /// <param name="hasPendingOffer">Контракт уже выбран в хабе.</param>
    /// <param name="hasOffers">На доске есть предложения.</param>
    /// <param name="lowFuel">Мало топлива.</param>
    /// <param name="hasCargoToSell">Есть товар на продажу.</param>
    /// <param name="shipyardAvailable">Доступна верфь.</param>
    public void Configure(
        bool hasActiveMission,
        bool hasPendingOffer,
        bool hasOffers = true,
        bool lowFuel = false,
        bool hasCargoToSell = false,
        bool shipyardAvailable = false)
    {
        HasActiveMission = hasActiveMission;
        HasPendingOffer = hasPendingOffer;
        HasOffers = hasOffers;
        LowFuel = lowFuel;
        HasCargoToSell = hasCargoToSell;
        ShipyardAvailable = shipyardAvailable;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_hub is null || _overlay is null)
        {
            return;
        }

        // Модалки контроллера ставят IsInputBlocked, путеводитель/пауза меняют контекст ввода,
        // колесо эмоций и сцена старта прячут карточку, чтобы не перекрывать чужой оверлей.
        if (!_hub.IsPlaying || !_hub.IsInsideTree() || _hub.IsInputBlocked || _hub.IsLaunching
            || _hub.EmoteWheelOpen || Controls.Current != InputContext.StationRoam)
        {
            _expanded = false;
            _overlay.HideOverlay();
            OnboardingStore.SaveNowIfDirty();
            return;
        }

        _clock += Math.Max(0.0, delta);
        if (Controls.AppFocused && Controls.Current == InputContext.StationRoam
            && Controls.PressedOnce(InputAction.OnboardingHelp))
        {
            Controls.Consume(InputAction.OnboardingHelp);
            ToggleExpanded();
        }

        OnboardingStore.EnsureLoaded();
        OnboardingState state = OnboardingStore.Current;
        AssistProfile profile = AssistProfiles.Get(state.Profile);
        var situation = new OnboardingSituation
        {
            Stage = OnboardingStage.StationHub,
            Device = Controls.HintDevice,
            AsciiOnly = Controls.AsciiFallback,
            HasActiveMission = HasActiveMission,
            HasPendingOffer = HasPendingOffer,
            HasOffers = HasOffers,
            LowFuel = LowFuel,
            HasCargoToSell = HasCargoToSell,
            ShipyardAvailable = ShipyardAvailable,
            CurrentInteractableId = _hub.CurrentInteractable?.Id ?? string.Empty,
        };
        OnboardingStep? step = NextStepAdvisor.Advise(situation);
        _candidates.Clear();
        if (state.HintsEnabled && profile.ShowContextCard && step is not null)
        {
            _candidates.Add(new GameplayHint
            {
                Id = step.Id,
                Kind = GameplayHintKind.NextStep,
                Title = step.Title,
                Body = step.Detail,
                ActionHint = step.ActionHint,
                Priority = step.Priority,
                Dismissible = true,
                GuideArticleId = step.GuideArticleId,
            });
        }

        HintPresentation? presentation = _director.Evaluate(_candidates, state, profile, _clock);
        if (presentation is { } shown && Math.Abs(shown.ShownAtSeconds - _lastShownAt) > 1.0e-9)
        {
            _lastShownAt = shown.ShownAtSeconds;
            OnboardingStore.MarkDirty();
        }

        _overlay.Present(
            state,
            profile,
            step,
            presentation?.Hint,
            _expanded,
            OnboardingStage.StationHub,
            (float)_clock);
        OnboardingStore.SaveNowIfDirty();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (_overlay is not { Active: true } || _hub is null || !_hub.IsPlaying || _hub.IsInputBlocked || _hub.IsLaunching
            || _hub.EmoteWheelOpen || !Controls.AppFocused || Controls.Current != InputContext.StationRoam)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true, Echo: false } key)
        {
            Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
            if (code == Key.F3)
            {
                CycleProfile();
                GetViewport()?.SetInputAsHandled();
                return;
            }

            if (!_expanded)
            {
                return;
            }

            switch (code)
            {
                case Key.Key1:
                    SelectProfile(AssistProfileKind.Beginner);
                    break;
                case Key.Key2:
                    SelectProfile(AssistProfileKind.Standard);
                    break;
                case Key.Key3:
                    SelectProfile(AssistProfileKind.Veteran);
                    break;
                case Key.Key0:
                    ToggleHints();
                    break;
                case Key.C:
                    ToggleCollapsed();
                    break;
                default:
                    return;
            }

            GetViewport()?.SetInputAsHandled();
            return;
        }

        // Геймпад в развёрнутой панели: D-pad ←/→ — профиль, ↓ — подсказки (как в полёте).
        if (_expanded && @event is InputEventJoypadButton { Pressed: true } button)
        {
            switch (button.ButtonIndex)
            {
                case JoyButton.DpadLeft:
                    CycleProfile(-1);
                    break;
                case JoyButton.DpadRight:
                    CycleProfile(1);
                    break;
                case JoyButton.DpadDown:
                    ToggleHints();
                    break;
                default:
                    return;
            }

            GetViewport()?.SetInputAsHandled();
        }
    }

    private void CycleProfile(int direction = 1)
    {
        OnboardingState state = OnboardingStore.Current;
        SelectProfile(AssistProfiles.Cycle(state.Profile, direction));
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        Detach();
    }

    private void ToggleExpanded()
    {
        _expanded = !_expanded;
        AudioDirector.PlayUi(_expanded ? UiCue.PanelOpen : UiCue.PanelClose, -6f);
    }

    private void SelectProfile(AssistProfileKind kind)
    {
        OnboardingState state = OnboardingStore.Current;
        if (state.Profile == kind)
        {
            return;
        }

        state.Profile = AssistProfiles.NormalizeKind(kind);
        OnboardingStore.MarkDirty();
        OnboardingStore.SaveNowIfDirty();
        _director.Clear();
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    private void ToggleHints()
    {
        OnboardingState state = OnboardingStore.Current;
        state.HintsEnabled = !state.HintsEnabled;
        OnboardingStore.MarkDirty();
        OnboardingStore.SaveNowIfDirty();
        _director.Clear();
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    private void ToggleCollapsed()
    {
        OnboardingState state = OnboardingStore.Current;
        state.CardCollapsed = !state.CardCollapsed;
        OnboardingStore.MarkDirty();
        OnboardingStore.SaveNowIfDirty();
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    private void OnToggleExpanded() => ToggleExpanded();

    private void OnProfileSelected(AssistProfileKind kind) => SelectProfile(kind);

    private void OnHintsToggled() => ToggleHints();

    private void OnCardCollapsedToggled() => ToggleCollapsed();

    private void OnDismissRequested()
    {
        OnboardingState state = OnboardingStore.Current;
        if (_director.DismissActive(state))
        {
            OnboardingStore.MarkDirty();
            OnboardingStore.SaveNowIfDirty();
            AudioDirector.PlayUi(UiCue.Click, -6f);
        }
    }
}
