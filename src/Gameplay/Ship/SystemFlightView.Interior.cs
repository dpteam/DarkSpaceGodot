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
    private const int ShipInteriorPauseLayerIndex = 31;

    private CanvasLayer? _interiorLayer;
    private ShipInteriorOverlay? _interiorOverlay;
    private ShipInteriorView? _interiorView;
    private CanvasLayer? _interiorPauseLayer;
    private PauseMenuPanel? _interiorPauseMenu;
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
        // Фотосессия вне полёта снимает свой контекст ввода, иначе он остался бы в стеке Controls.
        CloseOutsidePhoto(playSound: false);
        if (_outsidePhotoOpen)
        {
            _outsidePhotoOpen = false;
            if (Controls.In(InputContext.PhotoMode))
            {
                Controls.Pop(InputContext.PhotoMode);
            }
        }

        // Интерьер снимается с дерева на время полёта; при выходе из сцены освобождаем его вручную,
        // иначе StaticBody3D/меши/Environment остались бы висеть в памяти до выхода из игры.
        if (_interiorView != null && GodotObject.IsInstanceValid(_interiorView) && _interiorView.GetParent() == null)
        {
            _interiorView.Free();
        }

        _interiorView = null;
        _interiorLayer = null;
        _interiorOverlay = null;
        _interiorPauseLayer = null;
        _interiorPauseMenu = null;
        Achievements.Unlocked -= OnDiaryAchievementUnlocked;
        TeardownTts();
        TeardownRanks();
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

    /// <summary>
    /// Лениво создаёт отдельный слой паузы поверх интерьера (Layer 31 — выше HUD интерьера 12,
    /// ниже портала/PS1; HUD полёта скрыт, поэтому панель паузы не может жить в _hudLayer).
    /// </summary>
    private void EnsureShipInteriorPauseUi()
    {
        if (_interiorPauseLayer != null || _interiorPauseMenu != null)
        {
            return;
        }

        var layer = new CanvasLayer { Name = "ShipInteriorPauseLayer", Layer = ShipInteriorPauseLayerIndex };
        AddChild(layer);
        var panel = new PauseMenuPanel { Name = "ShipInteriorPauseMenu", Visible = false };
        layer.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        panel.WorldSeed = _worldSeed;
        panel.ResumeRequested += OnShipInteriorPauseResumeRequested;
        panel.LeaveRequested += OnShipInteriorPauseLeaveRequested;
        panel.FinishRunRequested += OnShipInteriorPauseFinishRunRequested;
        // Дневник общий с полётом и хабом: тот же хост, поэтому в паузе интерьера появляется
        // пункт «Дневник пилота» (раньше его там не было вовсе).
        panel.Diary = _diaryHost;
        _interiorPauseLayer = layer;
        _interiorPauseMenu = panel;
    }

    /// <summary>
    /// Открывает паузу поверх прогулки по кораблю (Esc/B/Start/тач-назад): блокирует ввод интерьера,
    /// поднимает <see cref="InputContext.Pause"/> (мышь видна) и показывает PS1-панель паузы.
    /// В одиночной игре симуляция замирает в <see cref="ProcessShipInterior"/>; в сети продолжается.
    /// </summary>
    private void OpenShipInteriorPause()
    {
        if (!_interiorOpen || _interiorModel.PauseOpen || _leaving || _warp.IsTransitioning)
        {
            return;
        }

        if (_interiorModel.PanelOpen)
        {
            CloseShipInteriorPanel(playSound: false);
        }

        EnsureShipInteriorPauseUi();
        if (!_interiorModel.OpenPause())
        {
            return;
        }

        _interiorView?.SetInputBlocked(true);
        bool runActive = (LatestSnapshot ?? _currSnapshot)?.Run.Status == RunStatus.Active;
        _interiorPauseMenu!.Open(PauseMenuModeForNet, PauseSessionInfo(), runActive);
        Controls.Push(InputContext.Pause);
        _interiorPromptBlend = 0f;
        _interiorToastBlend = 0f;
        if (_interiorOverlay != null)
        {
            _interiorOverlay.HintText = string.Empty;
            _interiorOverlay.PromptAlpha = 0f;
            _interiorOverlay.ToastAlpha = 0f;
            _interiorOverlay.QueueRedraw();
        }

        Log.Info("SystemFlightView", $"Пауза в интерьере корабля открыта (режим сети: {_netMode}).");
    }

    /// <summary>Закрывает паузу интерьера и возвращает управление прогулке (мышь снова захвачена).</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия панели.</param>
    private void CloseShipInteriorPause(bool playSound = true)
    {
        if (!_interiorModel.PauseOpen)
        {
            return;
        }

        _interiorModel.ClosePause();
        _interiorPauseMenu?.Close(playSound);
        if (Controls.In(InputContext.Pause))
        {
            // Смена контекста взводит release-гейт: зажатый Esc не откроет паузу снова и не выйдет из корабля.
            Controls.Pop(InputContext.Pause);
        }

        if (_netMode == NetSessionMode.Off)
        {
            _accumulator = 0.0;
        }

        if (_interiorOpen && _interiorView != null)
        {
            _interiorView.SetInputBlocked(false);
        }
    }

    private void OnShipInteriorPauseResumeRequested()
    {
        if (!_interiorModel.PauseOpen)
        {
            return;
        }

        CloseShipInteriorPause();
        Log.Info("SystemFlightView", "Пауза в интерьере корабля закрыта: возврат в прогулку.");
    }

    private void OnShipInteriorPauseLeaveRequested(PauseLeaveKind kind)
    {
        if (_leaving)
        {
            return;
        }

        if (kind == PauseLeaveKind.Quit)
        {
            RequestQuit();
            return;
        }

        // «В меню» / сетевая очистка: снимаем паузу и интерьер, дальше существующий LeaveToMenu.
        CloseShipInteriorPause(playSound: false);
        CloseShipInterior(playSound: false, fadeToFlight: false);
        LeaveToMenu();
    }

    private void OnShipInteriorPauseFinishRunRequested()
    {
        if (_leaving || _netMode == NetSessionMode.Client)
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot ?? _currSnapshot;
        if (latest is null || latest.Run.Status != RunStatus.Active)
        {
            CloseShipInteriorPause();
            return;
        }

        CloseShipInteriorPause(playSound: false);
        SendCommand(new AbandonRunCommand(1, _commandSequence++));
        Log.Info("SystemFlightView", "Смена завершается досрочно из паузы интерьера (AbandonRunCommand).");
    }

    /// <summary>Строит контекстный фон интерьера из текущей модели системы и снимка корабля.</summary>
    private ShipInteriorBackdrop BuildShipInteriorBackdrop(SimulationSnapshot snapshot)
        => ShipInteriorBackdropBuilder.Build(
            _model,
            snapshot.Position,
            snapshot.Orientation,
            snapshot.SimTime,
            snapshot.DockedStation,
            snapshot.StationName);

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

        view.UpdateSpaceContext(BuildShipInteriorBackdrop(latest));
        view.UpdateDockState(latest.DockedStation);
        // То же космическое освещение, что в полёте: ambient/окно/лампы интерьера.
        UpdateShipInteriorLighting(view, latest, InteriorLightingRefreshSeconds);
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

        CloseOutsidePhoto(playSound: false);
        CloseShipInteriorPanel(playSound: false);
        CloseShipInteriorPause(playSound: false);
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
        // В одиночной игре пауза поверх интерьера замораживает мир/таймеры, как пауза полёта и дока.
        // В сети симуляция обязана продолжаться (хост тикает, клиент принимает снимки).
        if (_interiorModel.PauseOpen && _netMode == NetSessionMode.Off)
        {
            return;
        }

        if (_outsidePhotoOpen)
        {
            // Фоторежим интерьера: ввод и HUD принадлежат слою фотосессии. В одиночке мир уже
            // заморожен вызывающим кодом; в сети продолжаем тикать смену и фон, но без управления.
            if (_netMode == NetSessionMode.Off)
            {
                return;
            }

            StepShipInteriorSimulation(delta);
            SimulationSnapshot? photoLatest = LatestSnapshot ?? _currSnapshot;
            if (photoLatest is not null)
            {
                ShipInteriorView photoView = EnsureShipInteriorView();
                photoView.UpdateSpaceContext(BuildShipInteriorBackdrop(photoLatest));
                photoView.UpdateDockState(photoLatest.DockedStation);
                UpdateFlightAudio(photoLatest, delta);
            }

            return;
        }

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
        view.UpdateSpaceContext(BuildShipInteriorBackdrop(latest));
        view.UpdateDockState(latest.DockedStation);
        UpdateShipInteriorLighting(view, latest, delta);
        if (_interiorModel.PauseOpen)
        {
            // Сетевая пауза: локальный ввод/подсказки заморожены, но снимки и звук идут.
            UpdateFlightAudio(latest, delta);
            return;
        }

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

        if (DiaryOpen)
        {
            // Дневник — модальный оверлей поверх интерьера: ходьба, обзор и взаимодействия
            // ждут, пока панель не закроют (поведение как у паузы, без смены сцены).
            return;
        }

        if (_interiorModel.PanelOpen)
        {
            HandleShipInteriorPanelInput();
            return;
        }

        // U — дневник пилота: тот же общий хост, что в полёте и хабе.
        if (Controls.PressedOnce(InputAction.Diary))
        {
            OpenDiaryPanel();
            return;
        }

        // Esc/B/Start/тач-назад — пауза (не выход из корабля); K/L3 — возврат в кокпит.
        ShipInteriorInputCommand command = ShipInteriorInputPolicy.Resolve(
            panelOpen: false,
            pauseOpen: _interiorModel.PauseOpen,
            uiPausePressed: Controls.PressedOnce(InputAction.UiPause),
            uiBackPressed: Controls.PressedOnce(InputAction.UiBack),
            uiConfirmPressed: false,
            uiInteractPressed: false,
            shipInteriorPressed: Controls.PressedOnce(InputAction.ShipInterior));
        if (command == ShipInteriorInputCommand.OpenPause)
        {
            OpenShipInteriorPause();
            return;
        }

        if (command == ShipInteriorInputCommand.ExitCockpit)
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

        // Z / R3: плавный переход 1-е ↔ 3-е лицо (как на поверхности и в хабе станции).
        if (Controls.PressedOnce(InputAction.SurfaceView) && view.ToggleView())
        {
            _interiorModel.ShowToast(view.IsFirstPerson ? "Вид: первое лицо" : "Вид: третье лицо");
            AudioDirector.PlayUi(UiCue.Click, -8f);
        }
    }

    /// <summary>Ввод открытой информационной панели: прокрутка и закрытие (клавиатура/геймпад; мышь — в <see cref="_Input"/>).</summary>
    private void HandleShipInteriorPanelInput()
    {
        ShipInteriorInputCommand command = ShipInteriorInputPolicy.Resolve(
            panelOpen: true,
            pauseOpen: false,
            uiPausePressed: Controls.PressedOnce(InputAction.UiPause),
            uiBackPressed: Controls.PressedOnce(InputAction.UiBack),
            uiConfirmPressed: Controls.PressedOnce(InputAction.UiConfirm),
            uiInteractPressed: Controls.PressedOnce(InputAction.UiInteract),
            shipInteriorPressed: false);
        if (command == ShipInteriorInputCommand.ClosePanel)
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
        overlay.HintText = panelOpen ? string.Empty : Controls.ShipInteriorHint(view.IsFirstPerson);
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
    public override void _Notification(int what)
    {
        // Аппаратная «назад» на тач-устройствах ведёт себя как Esc: панель → закрыть, иначе пауза, не выход.
        if (what == NotificationWMGoBackRequest && _interiorOpen)
        {
            if (_interiorModel.PanelOpen)
            {
                CloseShipInteriorPanel();
            }
            else if (_interiorModel.PauseOpen)
            {
                CloseShipInteriorPause();
            }
            else if (Controls.In(InputContext.ShipInterior))
            {
                OpenShipInteriorPause();
            }
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        // Обзор мышью в полёте/на поверхности — до GUI: HUD-панели не должны «съедать» движение.
        if (!_interiorOpen && TryHandleFlightPointerLook(@event))
        {
            return;
        }

        if (_inventoryPanel.IsOpen)
        {
            _inventoryPanel.HandleInput(@event);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (!_interiorOpen)
        {
            return;
        }

        if (DiaryOpen)
        {
            // Открытая панель дневника сама читает клавиатуру/мышь: камера и тач-жесты
            // интерьера не должны вращаться под ней.
            return;
        }

        if (_outsidePhotoOpen)
        {
            // Фоторежим интерьера сам обрабатывает ввод слоя (обзор/зум/фильтр/скриншот).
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
            _interiorView?.AddLook(MouseLookMotion.Delta(motion));
            GetViewport()?.SetInputAsHandled();
        }
        else if (@event is InputEventScreenDrag drag)
        {
            // Тач: палец по экрану вращает камеру, двойной тап переключает вид (Z/R3).
            _interiorView?.AddTouchLook(drag.Relative);
            GetViewport()?.SetInputAsHandled();
        }
        else if (@event is InputEventScreenTouch touch && touch.Pressed)
        {
            if (_interiorView is not null && _interiorView.RegisterTouchTap())
            {
                _interiorModel.ShowToast(_interiorView.IsFirstPerson ? "Вид: первое лицо" : "Вид: третье лицо");
                GetViewport()?.SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left)
        {
            // Возврат захвата мыши после alt-tab выполняет Controls; здесь гасим клик.
            Controls.ApplyPointerMode(force: true);
            GetViewport()?.SetInputAsHandled();
        }
    }
}
