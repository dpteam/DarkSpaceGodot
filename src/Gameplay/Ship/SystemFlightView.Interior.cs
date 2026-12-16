using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.ShipInterior;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Прогулка внутри корабля (клавиша K / L3): отдельный 3D-слой ShipInteriorView, PS1-оверлей,
// собственный контекст ввода ShipInterior, интерактивные точки и возврат в кокпит.
// Симуляция полёта продолжается (корабль летит по инерции/автопилоту/суперкруизу), но полётные
// команды не отправляются; в сети локальный ввод полёта заблокирован, мир тикает у хоста.
public partial class SystemFlightView
{
    private const int ShipInteriorLayerIndex = 12;

    private CanvasLayer? _interiorLayer;
    private ShipInteriorOverlay? _interiorOverlay;
    private ShipInteriorView? _interiorView;
    private bool _interiorOpen;
    private readonly ShipInteriorModel _interiorModel = new();
    private float _interiorPromptBlend;
    private float _interiorToastBlend;
    private float _interiorPanelBlend;

    /// <summary>Открыта ли сейчас прогулка внутри корабля.</summary>
    private bool ShipInteriorOpen => _interiorOpen;

    /// <inheritdoc />
    public override void _ExitTree()
    {
        // Интерьер снимается с дерева на время полёта; при выходе из сцены освобождаем его вручную,
        // иначе StaticBody3D/меши/Environment остались бы висеть в памяти до выхода из игры.
        if (_interiorView != null && GodotObject.IsInstanceValid(_interiorView) && _interiorView.GetParent() == null)
        {
            _interiorView.Free();
        }

        _interiorView = null;
        _interiorLayer = null;
        _interiorOverlay = null;
    }

    /// <summary>Создаёт отдельный CanvasLayer и PS1-оверлей интерьера (скрыт до входа в прогулку).</summary>
    private void SetupShipInteriorUi()
    {
        if (_interiorLayer != null)
        {
            return;
        }

        var layer = new CanvasLayer { Name = "ShipInteriorLayer", Layer = ShipInteriorLayerIndex, Visible = false };
        AddChild(layer);
        var overlay = new ShipInteriorOverlay { Name = "ShipInteriorOverlay", Active = false };
        layer.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _interiorLayer = layer;
        _interiorOverlay = overlay;
    }

    /// <summary>Лениво создаёт и строит 3D-интерьер (сид мира влияет на небо и планету за окном).</summary>
    private ShipInteriorView EnsureShipInteriorView()
    {
        if (_interiorView is null)
        {
            _interiorView = new ShipInteriorView { Name = "ShipInterior" };
        }

        _interiorView.EnsureBuilt(_worldSeed);
        return _interiorView;
    }

    /// <summary>Можно ли сейчас войти в прогулку по кораблю (чистая проверка + контекст полёта).</summary>
    private bool CanOpenShipInterior(SimulationSnapshot? latest)
    {
        if (latest is null)
        {
            return false;
        }

        if (!Controls.AppFocused || Controls.Current != InputContext.Flight)
        {
            return false;
        }

        return ShipInteriorCatalog.CanEnter(
            leaving: _leaving,
            transitioning: _warp.IsTransitioning,
            dockedHubOpen: _dockedHubOpen,
            photoOpen: _photoOpen,
            pauseOpen: _pauseOpen,
            summaryOpen: _summaryOpen,
            netDisconnected: _netDisconnected,
            modalOpen: AnyModalOpen(),
            runActive: latest.Run.Status == RunStatus.Active,
            landingActive: latest.Landing.Phase != LandingPhase.None,
            destroyed: latest.Destroyed,
            wheelGuardActive: WheelOpen || WheelGuardTimer > 0f);
    }

    /// <summary>
    /// Открывает прогулку по кораблю: прячет полётный HUD/3D и окружение, отпускает управление,
    /// добавляет 3D-интерьер в дерево, ставит колобка в кокпит и поднимает контекст <see cref="InputContext.ShipInterior"/>.
    /// </summary>
    /// <param name="latest">Последний снимок мира.</param>
    private void OpenShipInterior(SimulationSnapshot latest)
    {
        if (_interiorOpen || !CanOpenShipInterior(latest))
        {
            return;
        }

        SetupShipInteriorUi();
        _interiorOpen = true;
        _interiorModel.Open();
        _interiorPromptBlend = 0f;
        _interiorToastBlend = 0f;
        _interiorPanelBlend = 0f;

        _flightInputSuppressed = false;
        ReleaseFlightControls();
        _exitHold.Reset();
        SetHoldVisuals(0f, string.Empty);
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        DismissEmoteWheel();
        DismissPingWheel();

        // Прячем полётный HUD, 3D-мир и его Environment (у интерьера свой sky/свет).
        _hudLayer.Visible = false;
        _warpEffects.Visible = false;
        ClearDockFade();
        SetFlightWorldVisible(false);
        if (_flightEnvironment != null && _flightEnvironment.GetParent() == this)
        {
            RemoveChild(_flightEnvironment);
        }

        ShipInteriorView view = EnsureShipInteriorView();
        if (view.GetParent() == null)
        {
            AddChild(view);
        }

        view.UpdateDockState(latest.DockedStation);
        view.Activate();

        if (_interiorLayer != null)
        {
            _interiorLayer.Visible = true;
        }

        if (_interiorOverlay != null)
        {
            _interiorOverlay.Active = true;
            _interiorOverlay.PanelOpen = false;
            _interiorOverlay.PromptAlpha = 0f;
            _interiorOverlay.ToastAlpha = 0f;
            _interiorOverlay.OverlayAlpha = 0f;
            _interiorOverlay.QueueRedraw();
        }

        Controls.Push(InputContext.ShipInterior);
        AudioDirector.PlayUi(UiCue.PanelOpen, -4f);
        Log.Info("SystemFlightView", $"Открыта прогулка по кораблю (режим сети: {_netMode}, док: {latest.DockedStation}).");
    }

    /// <summary>Закрывает прогулку по кораблю и возвращает полётный HUD, 3D-мир, камеру и контекст Flight.</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия панели.</param>
    /// <param name="fadeToFlight">Показывать ли короткое затемнение возврата в кокпит.</param>
    private void CloseShipInterior(bool playSound = true, bool fadeToFlight = true)
    {
        if (!_interiorOpen)
        {
            return;
        }

        CloseShipInteriorPanel(playSound: false);
        _interiorOpen = false;
        _interiorModel.Close();

        if (_interiorView != null)
        {
            _interiorView.Deactivate();
            if (_interiorView.GetParent() == this)
            {
                RemoveChild(_interiorView);
            }
        }

        if (_interiorLayer != null)
        {
            _interiorLayer.Visible = false;
        }

        if (_interiorOverlay != null)
        {
            _interiorOverlay.Active = false;
            _interiorOverlay.PanelOpen = false;
            _interiorOverlay.QueueRedraw();
        }

        if (_hudLayer != null)
        {
            _hudLayer.Visible = true;
        }

        if (_systemsHud != null)
        {
            _systemsHud.Visible = true;
        }

        if (_warpEffects != null)
        {
            _warpEffects.Visible = true;
        }

        if (_flightEnvironment != null && _flightEnvironment.GetParent() == null)
        {
            AddChild(_flightEnvironment);
        }

        SetFlightWorldVisible(true);
        _camera.Current = true;
        if (Controls.In(InputContext.ShipInterior))
        {
            // Смена контекста взводит release-гейт: зажатый K/Esc не откроет прогулку/паузу повторно.
            Controls.Pop(InputContext.ShipInterior);
        }

        _exitHold.Reset();
        SetHoldVisuals(0f, string.Empty);
        _flightInputSuppressed = false;
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        _audioState = AudioState.None;
        if (fadeToFlight)
        {
            StartDockFade();
        }
        else
        {
            ClearDockFade();
        }

        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose, -4f);
            Log.Info("SystemFlightView", "Прогулка по кораблю закрыта: возврат в кокпит.");
        }
    }

    /// <summary>
    /// Кадр прогулки по кораблю: симуляция продолжается (соло-сервер или хост; клиент принимает
    /// снимки), но полётный ввод и команды не отправляются; обрабатываются прогулка, панель и HUD.
    /// </summary>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void ProcessShipInterior(double delta)
    {
        _interiorModel.Tick(delta);
        StepShipInteriorSimulation(delta);

        SimulationSnapshot? latest = LatestSnapshot ?? _currSnapshot;
        if (latest is null)
        {
            return;
        }

        if (latest.Run.Status != RunStatus.Active)
        {
            // Смена закончилась, пока игрок ходил: закрываем прогулку, сводка откроется на следующем кадре.
            CloseShipInterior(playSound: false, fadeToFlight: false);
            return;
        }

        ShipInteriorView view = EnsureShipInteriorView();
        view.UpdateDockState(latest.DockedStation);
        HandleShipInteriorInput(latest, (float)Math.Clamp(delta, 0.0, 0.1));
        UpdateShipInteriorOverlay(latest, (float)Math.Clamp(delta, 0.0, 0.1));
        UpdateFlightAudio(latest, delta);
    }

    /// <summary>Тикает симуляцию во время прогулки (аналог докового хаба, без полётного ввода).</summary>
    private void StepShipInteriorSimulation(double delta)
    {
        _accumulator += delta;
        double maxBacklog = FixedDelta * MaxSimStepsPerFrame;
        if (_accumulator > maxBacklog)
        {
            _accumulator = maxBacklog;
        }

        int steps = 0;
        while (_netMode != NetSessionMode.Client && _accumulator >= FixedDelta && steps < MaxSimStepsPerFrame)
        {
            StepSimulation(FixedDelta);
            _accumulator -= FixedDelta;
            steps++;
            CaptureLatestSnapshot();
            if (_currSnapshot is { } tickSnapshot && tickSnapshot.Run.Status != RunStatus.Active)
            {
                break;
            }
        }

        if (_accumulator >= FixedDelta)
        {
            _accumulator %= FixedDelta;
        }
    }

    /// <summary>Обрабатывает дискретные действия прогулки: панель, возврат в кокпит, взаимодействие, прыжок.</summary>
    private void HandleShipInteriorInput(SimulationSnapshot latest, float dt)
    {
        ShipInteriorView? view = _interiorView;
        if (view is null)
        {
            return;
        }

        if (_interiorModel.PanelOpen)
        {
            HandleShipInteriorPanelInput();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiPause) || Controls.PressedOnce(InputAction.UiBack)
            || Controls.PressedOnce(InputAction.ShipInterior))
        {
            CloseShipInterior();
            return;
        }

        ShipInteriorInteractable? target = view.CurrentInteractable;
        if (Controls.PressedOnce(InputAction.UiInteract))
        {
            if (target != null)
            {
                InteractWithShipInterior(target, latest);
                return;
            }

            if (Controls.LastDevice != InputDeviceKind.KeyboardMouse)
            {
                // На геймпаде A вне зоны взаимодействия = прыжок.
                view.QueueJump();
            }
        }

        if (Controls.PressedOnce(InputAction.Jump))
        {
            view.QueueJump();
        }
    }

    /// <summary>Ввод открытой информационной панели: прокрутка и закрытие (клавиатура/геймпад; мышь — в <see cref="_Input"/>).</summary>
    private void HandleShipInteriorPanelInput()
    {
        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause)
            || Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            CloseShipInteriorPanel();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            _interiorModel.ScrollPanel(-1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            _interiorModel.ScrollPanel(1);
        }
    }

    /// <summary>Выполняет взаимодействие с точкой интерьера: панель, отдых, возврат в кокпит или выход на станцию.</summary>
    private void InteractWithShipInterior(ShipInteriorInteractable target, SimulationSnapshot latest)
    {
        switch (target.Kind)
        {
            case ShipInteriorInteractableKind.PilotSeat:
                CloseShipInterior();
                ShowMessage("КРЕСЛО ПИЛОТА: ВОЗВРАТ В КОКПИТ");
                return;

            case ShipInteriorInteractableKind.CargoTerminal:
                AudioDirector.PlayUi(UiCue.Confirm, -6f);
                OpenShipInteriorPanel(ShipInteriorCatalog.BuildCargoPanel(ShipInteriorCatalog.BuildCargoInfo(
                    latest.TradeCargo,
                    latest.Cargo,
                    latest.TradeCargoCapacity,
                    latest.ShipMass)));
                return;

            case ShipInteriorInteractableKind.EngineeringConsole:
                AudioDirector.PlayUi(UiCue.Confirm, -6f);
                OpenShipInteriorPanel(ShipInteriorCatalog.BuildEngineeringPanel(new ShipInteriorEngineeringInfo(
                    latest.Fuel,
                    latest.ShipMass,
                    latest.RemainingDeltaV,
                    latest.Speed,
                    latest.Supercruise,
                    latest.DockedStation,
                    latest.StationName,
                    latest.Destroyed,
                    latest.AutoNav.Active,
                    CurrentFlightMode == FlightMode.Newtonian,
                    latest.Run.RunIndex,
                    latest.Run.TimeRemainingSeconds)));
                return;

            case ShipInteriorInteractableKind.Bunk:
                AudioDirector.PlayUi(UiCue.Confirm, -6f);
                OpenShipInteriorPanel(ShipInteriorCatalog.BuildBunkPanel(_worldSeed));
                _interiorModel.StartRest();
                return;

            case ShipInteriorInteractableKind.LoreCrate:
                AudioDirector.PlayUi(UiCue.Click, -6f);
                OpenShipInteriorPanel(ShipInteriorCatalog.BuildLorePanel(_worldSeed));
                return;

            case ShipInteriorInteractableKind.Airlock:
                if (latest.DockedStation)
                {
                    CloseShipInterior(playSound: false, fadeToFlight: false);
                    OpenDockedHub(LatestSnapshot ?? latest);
                }
                else
                {
                    AudioDirector.PlayUi(UiCue.Denied, -4f);
                    _interiorModel.ShowToast(ShipInteriorCatalog.AirlockDeniedMessage);
                    OpenShipInteriorPanel(ShipInteriorCatalog.BuildAirlockDeniedPanel());
                }

                return;
        }
    }

    /// <summary>Открывает информационную панель и переводит ввод в модальный контекст (мышь видна).</summary>
    private void OpenShipInteriorPanel(ShipInteriorPanel panel)
    {
        _interiorModel.OpenPanel(panel);
        _interiorPanelBlend = 0f;
        _interiorView?.SetInputBlocked(true);
        Controls.Push(InputContext.FlightModal);
    }

    /// <summary>Закрывает информационную панель и возвращает управление прогулке.</summary>
    private void CloseShipInteriorPanel(bool playSound = true)
    {
        if (!_interiorModel.PanelOpen)
        {
            return;
        }

        _interiorModel.ClosePanel();
        _interiorView?.SetInputBlocked(false);
        if (Controls.In(InputContext.FlightModal))
        {
            Controls.Pop(InputContext.FlightModal);
        }

        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose, -4f);
        }
    }

    /// <summary>Обновляет поля PS1-оверлея интерьера по позиции игрока и модели прогулки.</summary>
    private void UpdateShipInteriorOverlay(SimulationSnapshot latest, float dt)
    {
        ShipInteriorOverlay? overlay = _interiorOverlay;
        ShipInteriorView? view = _interiorView;
        if (overlay is null || view is null)
        {
            return;
        }

        ShipInteriorRoom? room = view.CurrentRoom;
        ShipInteriorInteractable? target = view.CurrentInteractable;
        bool panelOpen = _interiorModel.PanelOpen;
        bool showPrompt = !panelOpen && target != null;
        _interiorPromptBlend = Mathf.MoveToward(_interiorPromptBlend, showPrompt ? 1f : 0f, dt * 9f);
        _interiorToastBlend = Mathf.MoveToward(_interiorToastBlend, _interiorModel.ToastRemaining > 0.0 ? 1f : 0f, dt * 7f);
        _interiorPanelBlend = panelOpen ? Mathf.MoveToward(_interiorPanelBlend, 1f, dt * 12f) : 0f;

        overlay.Active = true;
        overlay.Caption = "БОРТ «УТРЕННЯЯ ЗВЕЗДА» · ПРОГУЛКА";
        overlay.RoomTitle = room?.Title ?? string.Empty;
        overlay.HintText = panelOpen ? string.Empty : Controls.ShipInteriorHint();
        overlay.PromptText = target is null
            ? string.Empty
            : target.Kind == ShipInteriorInteractableKind.Airlock
                ? ShipInteriorCatalog.AirlockLabel(latest.DockedStation, latest.StationName)
                : target.Label;
        overlay.PromptKey = Controls.Glyph(InputAction.UiInteract);
        overlay.PromptAlpha = _interiorPromptBlend;
        overlay.ToastText = _interiorModel.Toast;
        overlay.ToastAlpha = _interiorToastBlend;
        overlay.PulseTime = (float)_interiorModel.Elapsed;
        overlay.PanelOpen = panelOpen && _interiorModel.Panel != null;
        if (overlay.PanelOpen)
        {
            ShipInteriorPanel panel = _interiorModel.Panel!;
            overlay.PanelTitle = panel.Title;
            overlay.PanelLines = ShipInteriorPanelFormatter.VisibleLines(_interiorModel);
            overlay.PanelHint = Controls.ShipInteriorPanelHint();
            overlay.PanelScroll = _interiorModel.PanelScroll;
            overlay.PanelMaxScroll = panel.MaxScroll;
            overlay.PanelAlpha = Mathf.Clamp(_interiorPanelBlend, 0.0f, 1.0f);
        }

        overlay.OverlayAlpha = (float)_interiorModel.RestFade;
        overlay.QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_interiorOpen)
        {
            return;
        }

        if (_interiorModel.PanelOpen)
        {
            if (@event is InputEventMouseButton button && button.Pressed)
            {
                if (button.ButtonIndex == MouseButton.Left)
                {
                    CloseShipInteriorPanel();
                    GetViewport()?.SetInputAsHandled();
                }
                else if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    _interiorModel.ScrollPanel(-1);
                    GetViewport()?.SetInputAsHandled();
                }
                else if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    _interiorModel.ScrollPanel(1);
                    GetViewport()?.SetInputAsHandled();
                }
            }

            return;
        }

        if (!Controls.In(InputContext.ShipInterior) || !Controls.AppFocused)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            _interiorView?.AddLook(motion.Relative);
            GetViewport()?.SetInputAsHandled();
        }
        else if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left)
        {
            // Возврат захвата мыши после alt-tab выполняет Controls; здесь гасим клик.
            Controls.ApplyPointerMode(force: true);
            GetViewport()?.SetInputAsHandled();
        }
    }
}
