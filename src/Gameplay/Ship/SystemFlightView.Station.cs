using System;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Start;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Core.Visuals;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Доковый хаб станции: пауза поверх хаба (Esc/B/Start не выбрасывает в космос),
// пристыкованный корабль «Утренняя Звезда» у станции в полёте и плавное возвращение в полёт.
public partial class SystemFlightView
{
    private const int HubPauseLayerIndex = 30;
    private const float DockFadeSeconds = 0.35f;
    // Модель «Утренней Звезды» (~4.7 локальной единицы) приводится к реальной длине 20 м:
    // 0.004255 км/ед.; раньше 0.075 давало ~352 м — корабль выглядел крупнее станции/планеты.
    private static readonly float FlightDockedShipScale = (float)CosmicScale.DockedShipModelScaleKmPerUnit;
    private const float FlightDockedShipDockOffsetFactor = 1.38f;

    // Меши корпуса «Утренней Звезды», которым в полёте назначается пресет Base+Specular
    // (тинт берётся из прежнего альбедо узла, геометрия модели не меняется).
    private static readonly string[] DockedShipHullParts =
    {
        "Nose", "Hull", "HullTop", "HullBelly", "Wing", "Fin", "Nacelle",
    };

    private CanvasLayer? _hubPauseLayer;
    private PauseMenuPanel? _hubPauseMenu;
    private bool _hubPauseOpen;
    private Node3D? _flightDockedShip;
    private DockedShipModel? _flightDockedShipModel;
    private ColorRect? _dockFadeRect;
    private float _dockFadeAlpha;

    /// <summary>
    /// Применяет запрошенный главным меню бесшовный старт: ставит корабль в док станции на тике 0,
    /// чтобы первая же сцена уже была миром в доке (3D-хаб открывается поверх неё).
    /// </summary>
    /// <param name="systemIndex">Индекс стартовой системы полёта.</param>
    /// <remarks>
    /// Ничего не создаёт и не меняет, если план не запрошен или в системе нет станции: тогда
    /// смена начинается обычным стартом в открытом космосе у станции (как раньше).
    /// </remarks>
    private void ApplySeamlessStartDock(int systemIndex)
    {
        if (_startPlan is not { StartDocked: true } plan)
        {
            return;
        }

        if (!_server.StartDockedAtStation())
        {
            Log.Warning(
                "SystemFlightView",
                $"Бесшовный старт недоступен: в системе {systemIndex} нет станции. Смена начинается в полёте у точки спавна.");
            return;
        }

        _currDockedAtStart = true;
        if (plan.SystemIndex != systemIndex)
        {
            Log.Warning(
                "SystemFlightView",
                $"План старта указывает систему {plan.SystemIndex}, а полёт стартует в {systemIndex}: используется система полёта.");
        }

        Log.Info(
            "SystemFlightView",
            $"Бесшовный старт смены: корабль в доке станции «{plan.StationName}» (система {systemIndex}), планета {plan.PlanetType}. "
            + "Фаза "
            + RunStartPlan.ResolvePhase(stationHubOpen: true, dockedAtStation: true)
            + ": 3D-хаб станции открывается поверх этого же полёта.");
    }

    /// <summary>
    /// Открывает 3D-хаб станции сразу при бесшовном старте: игрок оказывается в том же мире,
    /// внутри станции, и идёт к кораблю сам — без отдельной сцены, интро-карточки и шторки.
    /// </summary>
    private void TryOpenSeamlessStartHub()
    {
        if (_startPlan is not { OpenStationHub: true } plan || !_currDockedAtStart)
        {
            return;
        }

        SimulationSnapshot? latest = _currSnapshot ?? LatestSnapshot;
        if (latest is not { DockedStation: true })
        {
            Log.Warning("SystemFlightView", "Бесшовный старт: снимок тика 0 не в доке, хаб станции не открыт.");
            return;
        }

        OpenDockedHub(latest);
        Log.Info(
            "SystemFlightView",
            $"Бесшовный старт: фаза {RunStartPlan.ResolvePhase(stationHubOpen: _dockedHubOpen, dockedAtStation: true)} — "
            + $"игрок на станции «{plan.StationName}». Выход к кораблю — через шлюз, без смены сцены.");
    }

    private void EnsureDockedHubPauseUi()
    {
        if (_hubPauseLayer != null || _hubPauseMenu != null)
        {
            return;
        }

        var layer = new CanvasLayer { Name = "DockedHubPauseLayer", Layer = HubPauseLayerIndex };
        AddChild(layer);
        var panel = new PauseMenuPanel { Name = "DockedHubPauseMenu", Visible = false };
        layer.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        panel.WorldSeed = _worldSeed;
        panel.ResumeRequested += OnDockedHubPauseResumeRequested;
        panel.LeaveRequested += OnDockedHubPauseLeaveRequested;
        panel.Diary = _diaryHost;
        _hubPauseLayer = layer;
        _hubPauseMenu = panel;
    }

    private void OnDockedHubPauseRequested()
    {
        OpenDockedHubPause(openRanks: false);
    }

    /// <summary>
    /// Быстрая клавиша <c>J</c> в доковом хабе: пауза станции сразу с экраном «Знаки и ранги»
    /// (паритет с прежним хабом в главном меню, который закрыт в пользу бесшовного старта).
    /// </summary>
    private void OnDockedHubRanksRequested()
    {
        OpenDockedHubPause(openRanks: true);
    }

    private void OpenDockedHubPause(bool openRanks)
    {
        if (_dockedHub is null || _hubPauseOpen || _leaving || _warp.IsTransitioning
            || !_dockedHub.IsPlaying || _dockedHub.IsInputBlocked || _dockedHub.IsLaunching)
        {
            return;
        }

        EnsureDockedHubPauseUi();
        _hubPauseOpen = true;
        _dockedHub.SetInputBlocked(true);
        BindWantedToPause(_hubPauseMenu);
        _hubPauseMenu!.OpenForStation(_dockedHub.StationName, PauseMenuModeForNet, PauseSessionInfo(), dockedRun: true);
        Controls.Push(InputContext.Pause);
        if (openRanks)
        {
            _hubPauseMenu.OpenRanks();
        }

        Log.Info(
            "SystemFlightView",
            openRanks
                ? $"Экран знаков и рангов открыт из докового хаба «{_dockedHub.StationName}» (режим сети: {_netMode})."
                : $"Пауза в доковом хабе станции открыта (режим сети: {_netMode}).");
    }

    private void OnDockedHubPauseResumeRequested()
    {
        if (!_hubPauseOpen)
        {
            return;
        }

        CloseDockedHubPause();
        Log.Info("SystemFlightView", "Пауза в доковом хабе закрыта: возврат в хаб.");
    }

    private void OnDockedHubPauseLeaveRequested(PauseLeaveKind kind)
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

        // «В меню» / «Закрыть комнату» / «Покинуть комнату»: убираем хаб и панель,
        // дальше существующий LeaveToMenu выполняет выход по текущему сетевому режиму.
        CloseDockedHubPause(playSound: false);
        if (_dockedHubOpen)
        {
            CloseDockedHubCore(fadeToFlight: false);
        }

        LeaveToMenu();
    }

    private void CloseDockedHubPause(bool playSound = true)
    {
        if (!_hubPauseOpen)
        {
            return;
        }

        _hubPauseOpen = false;
        _hubPauseMenu?.Close(playSound);
        if (Controls.In(InputContext.Pause))
        {
            // Смена контекста взводит release-гейт: зажатый Esc не переоткрыет паузу и не уйдёт в хаб.
            Controls.Pop(InputContext.Pause);
        }

        if (_netMode == NetSessionMode.Off)
        {
            _accumulator = 0.0;
        }

        if (_dockedHub != null && GodotObject.IsInstanceValid(_dockedHub) && _dockedHub.IsPlaying)
        {
            _dockedHub.SetInputBlocked(false);
        }
    }

    private void StartDockFade()
    {
        if (_hudLayer == null || _leaving)
        {
            return;
        }

        if (_dockFadeRect == null)
        {
            _dockFadeRect = new ColorRect
            {
                Name = "DockFade",
                Color = new Color(0.012f, 0.016f, 0.035f, 0f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Visible = false,
            };
            _hudLayer.AddChild(_dockFadeRect);
            _dockFadeRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }

        _dockFadeAlpha = 1f;
        _dockFadeRect.Visible = true;
        _dockFadeRect.Color = new Color(0.012f, 0.016f, 0.035f, 1f);
        _hudLayer.MoveChild(_dockFadeRect, _hudLayer.GetChildCount() - 1);
    }

    private void UpdateDockFade(double delta)
    {
        if (_dockFadeAlpha <= 0f || _dockFadeRect == null)
        {
            return;
        }

        _dockFadeAlpha = Math.Max(0f, _dockFadeAlpha - (float)(delta / DockFadeSeconds));
        if (_dockFadeAlpha <= 0f)
        {
            ClearDockFade();
            return;
        }

        _dockFadeRect.Color = new Color(0.012f, 0.016f, 0.035f, _dockFadeAlpha);
    }

    private void ClearDockFade()
    {
        _dockFadeAlpha = 0f;
        if (_dockFadeRect != null)
        {
            _dockFadeRect.Visible = false;
            _dockFadeRect.Color = new Color(0.012f, 0.016f, 0.035f, 0f);
        }
    }

    /// <summary>
    /// Строит пристыкованную «Утреннюю Звезду» как ребёнка узла станции в полёте.
    /// Скрыта вне доки; при <c>DockedStation</c> ставится у швартовного порта со стороны камеры.
    /// </summary>
    private void BuildFlightDockedShip()
    {
        if (_stationNode == null)
        {
            return;
        }

        var holder = new Node3D { Name = "FlightDockedShip", Visible = false };
        _stationNode.AddChild(holder);
        DockedShipModel model = DockedShipModel.Create(includeNameLabel: false);
        model.Root.Scale = Vector3.One * FlightDockedShipScale;
        // Нос модели направлен вдоль -X; поворачиваем его в -Z, чтобы holder.LookAt/базис смотрел носом в станцию.
        model.Root.RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f);
        holder.AddChild(model.Root);
        // Корпус — тот же пресет Base+Specular, что у станции: корабль в полёте и его интерьер
        // выглядят одной машиной (бесшовный мир), а не разными моделями из разных сцен.
        FlightMaterialTheme.ApplyToNamed(
            model.Root,
            DockedShipHullParts,
            FlightSurfaceKind.ShipHull,
            FlightQuality.LowSpecShaders,
            _worldSeed);
        _flightDockedShip = holder;
        _flightDockedShipModel = model;
    }

    /// <summary>
    /// Обновляет видимость и положение пристыкованного корабля в полёте (только при <c>DockedStation</c>).
    /// </summary>
    private void UpdateFlightDockedShip(SimulationSnapshot snapshot, bool stationVisible)
    {
        if (_flightDockedShip == null)
        {
            return;
        }

        bool dockedView = stationVisible && snapshot.DockedStation && _model.HasStation;
        _flightDockedShip.Visible = dockedView;
        if (!dockedView)
        {
            return;
        }

        // Станция смещена floating origin на -dockOffset: направление на корабль/камеру = -station.Position.
        Vector3 toShip = _stationNode.Position.LengthSquared() > 1e-10f
            ? (-_stationNode.Position).Normalized()
            : Vector3.Back;
        float r = StationBuildRadiusKm;
        Vector3 position = toShip * (r * FlightDockedShipDockOffsetFactor);
        Vector3 upRef = Mathf.Abs(toShip.Y) > 0.98f ? Vector3.Right : Vector3.Up;
        Basis basis = Basis.LookingAt(-toShip, upRef);
        _flightDockedShip.Transform = new Transform3D(basis, position);

        if (_flightDockedShipModel != null)
        {
            double time = snapshot.SimTime;
            var lights = _flightDockedShipModel.BlinkLights;
            for (int i = 0; i < lights.Count; i++)
            {
                float pulse = Math.Sin((time * 2.6) + (i * 1.7)) > -0.1 ? 1.0f : 0.35f;
                lights[i].Scale = Vector3.One * pulse;
            }
        }
    }
}
