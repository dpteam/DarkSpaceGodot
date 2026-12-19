using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Travel;
using DarkSpace.Core.UI;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Widgets;
using Godot;
using GodotFileAccess = Godot.FileAccess;
using NavigationTargetKind = DarkSpace.Core.Navigation.NavigationTargetKind;

namespace DarkSpace.Gameplay.Ship;

// Навигация с карты мироздания/посещённых мест в полёте: приём NavigationIntent, телеметрия
// шага/ETA/угла/подсказок «жми J/X/N», маркер цели, автозапись посещённых мест и возврат.
// Локальные цели идут через существующие команды SetTargetCommand/SetAutoNavigateCommand;
// креативный межсистемный переход выполняется на месте через SystemTravel (GameServer/RoomHost
// SetCurrentSystem + пересборка мира в той же сцене, без новых сцен и загрузок);
// обычный межсистемный курс ведёт по шагам/подсказкам (см. docs/map-navigation-visited-phase1.md).
public partial class SystemFlightView
{
    private const string VisitedPlacesPath = "user://visited_places.json";
    private const double NavigationCompletedDisplaySeconds = 6.0;

    private NavigationMarkerOverlay? _navigationOverlay;
    private NavigationSession? _navigationSession;
    private double _navigationCompletedAtSimTime = -1.0;
    private UniverseMapPanel? _wiredUniverseMap;
    private VisitedPlacesPanel? _visitedPlacesPanel;
    private bool _visitedPlacesOpen;
    private VisitedPlaceLedger? _visitedLedger;
    private bool _visitedLedgerLoaded;
    private TravelProgress? _travelProgress;
    private string _lastVisitedSystemKey = string.Empty;
    private string _lastVisitedStationKey = string.Empty;
    private string _lastVisitedBodyKey = string.Empty;

    /// <summary>Создаёт оверлей навигации и панель посещённых мест, подписывается на заказы карты.</summary>
    private void SetupNavigationUi()
    {
        _navigationOverlay = new NavigationMarkerOverlay
        {
            Name = "NavigationOverlay",
            Visible = false,
        };
        _hudFrame.AddChild(_navigationOverlay);
        _navigationOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _visitedPlacesPanel = new VisitedPlacesPanel
        {
            Name = "VisitedPlaces",
            Visible = false,
        };
        _hudLayer.AddChild(_visitedPlacesPanel);
        _visitedPlacesPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _visitedPlacesPanel.TravelRequested += OnVisitedPlacesTravelRequested;
        _visitedPlacesPanel.CloseRequested += OnVisitedPlacesCloseRequested;
        _visitedPlacesPanel.LedgerChanged += OnVisitedPlacesLedgerChanged;

        WireUniverseMapEvents();
    }

    /// <summary>
    /// Идемпотентно подписывает обработчики заказов на панель карты мироздания. Вызывается и сразу
    /// после создания панели в <c>SetupM0Ui</c>, и из <c>SetupNavigationUi</c> — порядок вызовов
    /// больше не может оставить «ЛЕТЕТЬ СЮДА» без обработчика.
    /// </summary>
    private void WireUniverseMapEvents()
    {
        if (_universeMap is null || ReferenceEquals(_wiredUniverseMap, _universeMap))
        {
            return;
        }

        if (_wiredUniverseMap is not null && GodotObject.IsInstanceValid(_wiredUniverseMap))
        {
            _wiredUniverseMap.TravelRequested -= OnUniverseMapTravelRequested;
            _wiredUniverseMap.VisitedPlacesRequested -= OnVisitedPlacesRequestedFromMap;
        }

        _universeMap.TravelRequested += OnUniverseMapTravelRequested;
        _universeMap.VisitedPlacesRequested += OnVisitedPlacesRequestedFromMap;
        _wiredUniverseMap = _universeMap;
    }

    /// <summary>Фактический креативный режим текущей игры (план старта новой сессии/сессии).</summary>
    private static bool IsCreativeRun()
        => NavigationContextRules.ResolveCreativeMode(GameContext.CurrentStartPlan, GameContext.Session?.StartPlan);

    private VisitedPlaceLedger EnsureVisitedLedger()
    {
        if (_visitedLedgerLoaded && _visitedLedger is not null && _visitedLedger.WorldSeed == _worldSeed)
        {
            return _visitedLedger;
        }

        var ledger = new VisitedPlaceLedger(_worldSeed);
        if (_worldSeed != 0UL && GodotFileAccess.FileExists(VisitedPlacesPath))
        {
            try
            {
                string json = GodotFileAccess.GetFileAsString(VisitedPlacesPath);
                if (VisitedPlacesState.TryFromJson(json, out VisitedPlacesState? state, out string error)
                    && state is not null && state.WorldSeed == _worldSeed)
                {
                    ledger.LoadState(state, out _);
                }
                else if (!string.IsNullOrEmpty(error))
                {
                    Log.Warning("Navigation", $"Посещённые места не загружены: {error}");
                }
            }
            catch (Exception ex)
            {
                Log.Warning("Navigation", $"Посещённые места не загружены: {ex.Message}");
            }
        }

        _visitedLedger = ledger;
        _visitedLedgerLoaded = true;
        _lastVisitedSystemKey = string.Empty;
        _lastVisitedStationKey = string.Empty;
        _lastVisitedBodyKey = string.Empty;
        return ledger;
    }

    private void SaveVisitedLedger()
    {
        if (_visitedLedger is null)
        {
            return;
        }

        try
        {
            using GodotFileAccess? file = GodotFileAccess.Open(VisitedPlacesPath, GodotFileAccess.ModeFlags.Write);
            file?.StoreString(_visitedLedger.ToJson());
        }
        catch (Exception ex)
        {
            Log.Warning("Navigation", $"Посещённые места не сохранены: {ex.Message}");
        }
    }

    private void OnVisitedPlacesLedgerChanged()
    {
        SaveVisitedLedger();
        _universeMap?.SetVisitedPlaces(_visitedLedger);
    }

    /// <summary>
    /// Профиль путешествий текущего рейса: восстанавливается из аддитивного блока сейва,
    /// синхронизируется с исследованием (посещённые системы и находки) и топливом снимка.
    /// </summary>
    private TravelProgress EnsureTravelProgress(SimulationSnapshot? latest)
    {
        TravelProgress progress;
        GameSession session = GameContext.GetOrCreate();
        if (TravelProgress.TryFromJson(session.InitialTravelJson, out TravelProgress? restored, out string error)
            && restored is not null
            && (restored.WorldSeed == 0UL || restored.WorldSeed == _worldSeed))
        {
            progress = restored;
        }
        else
        {
            if (!string.IsNullOrEmpty(error))
            {
                Log.Warning("Navigation", $"Профиль путешествий не загружен: {error}");
            }

            progress = TravelProgress.Create(_worldSeed, latest?.Fuel ?? 0.0);
        }

        VisitedPlaceLedger ledger = EnsureVisitedLedger();
        CountExploration(ledger, out int systems, out int research);
        progress = progress.SyncExploration(systems, research);
        if (latest is not null)
        {
            progress = progress.WithFuel(latest.Fuel);
        }

        _travelProgress = progress.Normalized(_worldSeed, out _);
        return _travelProgress;
    }

    private static void CountExploration(VisitedPlaceLedger ledger, out int systems, out int research)
    {
        systems = 0;
        research = 0;
        for (int i = 0; i < ledger.Places.Count; i++)
        {
            VisitedPlaceKind kind = ledger.Places[i].Kind;
            if (kind == VisitedPlaceKind.System)
            {
                systems++;
            }
            else if (kind is VisitedPlaceKind.Ruin or VisitedPlaceKind.Poi or VisitedPlaceKind.PowerPlace
                or VisitedPlaceKind.Oasis or VisitedPlaceKind.Attractor)
            {
                research++;
            }
        }

        // Стартовая система засчитывается даже без записи в журнале.
        systems = Math.Max(1, systems);
    }

    private void OpenUniverseMapWithContext()
    {
        if (_universeMap is null)
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot;
        bool creative = IsCreativeRun();
        _universeMap.SetVisitedPlaces(EnsureVisitedLedger());
        TravelProgress progress = EnsureTravelProgress(latest);
        _universeMap.Open(
            GameContext.GetOrCreate().WorldSeed,
            _galaxyIndex,
            _systemIndex,
            progress.Tech,
            progress.Fuel,
            latest?.SimTime ?? 0.0,
            creative,
            progress);
        if (creative)
        {
            // Креативная игра сразу отражается в панели: жёлтый баннер, бесплатные кнопки/маршрут.
            _universeMap.SetCreativeMode(true);
        }
    }

    private void OnUniverseMapTravelRequested(NavigationIntent intent)
    {
        AcceptNavigationIntent(intent, fromMap: true);
    }

    private void OnVisitedPlacesTravelRequested(NavigationIntent intent)
    {
        AcceptNavigationIntent(intent, fromMap: false);
    }

    private void OnVisitedPlacesRequestedFromMap()
    {
        if (_visitedPlacesPanel is null || _visitedPlacesOpen)
        {
            return;
        }

        VisitedPlaceLedger ledger = EnsureVisitedLedger();
        SimulationSnapshot? present = _lastPresentSnapshot ?? LatestSnapshot;
        if (_universeMap is not null)
        {
            _universeMap.SetInputSuppressed(true);
            _universeMap.Visible = false;
        }

        _visitedPlacesOpen = true;
        TravelProgress progress = EnsureTravelProgress(present);
        _visitedPlacesPanel.Open(
            ledger,
            _worldSeed,
            present?.GalaxyIndex ?? _galaxyIndex,
            present?.SystemIndex ?? _systemIndex,
            progress.Tech,
            progress.Fuel,
            present?.SimTime ?? 0.0,
            IsCreativeRun(),
            progress);
        _hudLayer.MoveChild(_visitedPlacesPanel, _hudLayer.GetChildCount() - 1);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnVisitedPlacesCloseRequested()
    {
        if (!_visitedPlacesOpen)
        {
            return;
        }

        _visitedPlacesOpen = false;
        _visitedPlacesPanel?.Close();
        if (_universeMapOpen && _universeMap is not null)
        {
            _universeMap.Visible = true;
            _universeMap.SetInputSuppressed(false);
            _hudLayer.MoveChild(_universeMap, _hudLayer.GetChildCount() - 1);
        }

        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        Controls.RequireRelease(InputAction.UiConfirm);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void AcceptNavigationIntent(NavigationIntent intent, bool fromMap)
    {
        if (intent is null)
        {
            return;
        }

        VisitedPlaceLedger ledger = EnsureVisitedLedger();
        SimulationSnapshot? latest = LatestSnapshot ?? _lastPresentSnapshot;
        NavigationLocalResolution local = ResolveLocalNavigationTarget(intent.Target, latest);
        if (TryBuildLocalIntent(intent, local, latest, out NavigationIntent resolvedIntent))
        {
            intent = resolvedIntent;
            local = ResolveLocalNavigationTarget(intent.Target, latest);
        }

        TravelPlan plan = intent.Plan;
        _navigationSession = new NavigationSession(intent);
        _navigationCompletedAtSimTime = -1.0;
        if (!plan.IsFeasible)
        {
            ShowMessage("ЦЕЛЬ НЕДОСТУПНА: " + plan.Message);
            AudioDirector.PlayUi(UiCue.Denied);
            CloseNavigationPanels(fromMap);
            return;
        }

        if (local.IsLocal && local.HasConcreteTarget && !plan.IsReposition && latest is not null && !latest.Destroyed)
        {
            ApplyLocalTargetSelection(local, latest, engageAutoPilot: intent.AutoPilot);
        }

        if (plan.IsCreative)
        {
            if (intent.Target.Kind is NavigationTargetKind.Attractor or NavigationTargetKind.NegativeIndex
                && intent.Target.AttractorIndex != 0)
            {
                PlaceVisitEvent visit = PlaceVisitRules.ForAttractorIndex(
                    intent.Target.AttractorIndex,
                    intent.Target.Name,
                    latest?.SimTime ?? 0.0);
                if (ledger.RecordVisit(visit, out _) is not null)
                {
                    SaveVisitedLedger();
                }
            }

            if (TryBeginHyperjump(intent, plan, latest, local, out _))
            {
                // Панели карты закрываем сразу: оверлей гиперпрыжка перехватывает ввод,
                // а смена системы происходит на вспышке прибытия (без загрузочного экрана).
                CloseNavigationPanels(fromMap);
                return;
            }

            CreativeTravelOutcome outcome = ExecuteCreativeTravel(intent, plan, latest, local, out string message);
            ShowMessage(message);
            if (outcome == CreativeTravelOutcome.Denied)
            {
                _runHud.PushLocalToast(NoticeKind.Warning, "КРЕАТИВ: ПЕРЕХОД НЕ ВЫПОЛНЕН");
                AudioDirector.PlayUi(UiCue.Denied);
            }
            else
            {
                _runHud.PushLocalToast(
                    NoticeKind.Success,
                    outcome switch
                    {
                        CreativeTravelOutcome.Switched => "КРЕАТИВ: ПЕРЕХОД ВЫПОЛНЕН · «" + intent.Target.Name + "»",
                        CreativeTravelOutcome.Repositioned => "КРЕАТИВ: ПЕРЕСТАНОВКА · «" + intent.Target.Name + "»",
                        _ => "КРЕАТИВ: ЦЕЛЬ УЖЕ ЗДЕСЬ · «" + intent.Target.Name + "»",
                    });
                AudioDirector.PlayUi(UiCue.Confirm);
            }
        }
        else
        {
            string hint = plan.Steps.Count > 0 ? plan.Steps[0].Hint : "ЖМИ N — АВТОПИЛОТ";
            string where = local.IsLocal ? " · ЛОКАЛЬНАЯ ЦЕЛЬ" : " · МЕЖСИСТЕМНЫЙ КУРС";
            ShowMessage("КУРС ПРИНЯТ: «" + intent.Target.Name + "»" + where + " · " + hint);
            _runHud.PushLocalToast(NoticeKind.Success, "КУРС ПРИНЯТ: «" + intent.Target.Name + "»");
            AudioDirector.PlayUi(UiCue.Confirm);
        }

        CloseNavigationPanels(fromMap);
    }

    private NavigationCurrentSystem BuildCurrentSystemContext()
    {
        string? stationName = _model.Station?.Name;
        string? firstBodyName = _model.BodyCount > 0 ? _model.Body(0).Planet.Name : null;
        return new NavigationCurrentSystem(
            _galaxyIndex,
            _systemIndex,
            _model.System.Name,
            _model.BodyCount,
            _model.HasStation,
            stationName,
            firstBodyName);
    }

    private NavigationLocalResolution ResolveLocalNavigationTarget(NavigationTarget target, SimulationSnapshot? latest)
    {
        int galaxy = latest?.GalaxyIndex ?? _galaxyIndex;
        int system = latest?.SystemIndex ?? _systemIndex;
        if (galaxy != _galaxyIndex || system != _systemIndex)
        {
            // Снимок ещё от прежней системы (например, в кадре смены) — используем модель текущей системы.
            galaxy = _galaxyIndex;
            system = _systemIndex;
        }

        string? nodeId = CurrentSystemNodeId(galaxy, system);
        return NavigationContextRules.ResolveLocalTarget(target, BuildCurrentSystemContext(), nodeId);
    }

    private void ApplyLocalTargetSelection(NavigationLocalResolution local, SimulationSnapshot? latest, bool engageAutoPilot)
    {
        if (!local.HasConcreteTarget)
        {
            return;
        }

        if (local.IsStation)
        {
            if (_model.HasStation)
            {
                SendCommand(new SetTargetCommand(1, _commandSequence++, WorldSimulation.StationTargetIndex));
            }
        }
        else if (local.TargetIndex >= 0 && local.TargetIndex < _model.BodyCount)
        {
            SendCommand(new SetTargetCommand(1, _commandSequence++, local.TargetIndex));
        }

        if (engageAutoPilot && latest is not null && !latest.Destroyed && CurrentFlightMode == FlightMode.EliteAligned
            && !latest.DockedStation && latest.Landing.Phase == LandingPhase.None)
        {
            SendCommand(new SetAutoNavigateCommand(1, _commandSequence++, true));
        }
    }

    private bool TryBuildLocalIntent(
        NavigationIntent intent,
        NavigationLocalResolution local,
        SimulationSnapshot? latest,
        out NavigationIntent resolved)
    {
        resolved = intent;
        if (!local.IsLocal || !local.HasConcreteTarget || !local.IsCurrentSystemNode
            || intent.Plan.IsFeasible || intent.Plan.DenialReason != NavigationDenialReason.SameLocation)
        {
            return false;
        }

        try
        {
            var map = new UniverseMap(_worldSeed);
            int galaxy = latest?.GalaxyIndex ?? _galaxyIndex;
            int system = latest?.SystemIndex ?? _systemIndex;
            var order = new MapTravelOrder
            {
                Target = local.Target,
                Capability = TravelCapabilityCatalog.Starter,
                ShipNodeId = CurrentSystemNodeId(galaxy, system),
                GalaxyIndex = galaxy,
                SystemIndex = system,
                CurrentFuel = latest?.Fuel ?? double.NaN,
                GameTime = latest?.SimTime ?? 0.0,
                Source = string.IsNullOrWhiteSpace(intent.Source) ? "map" : intent.Source,
                AutoPilot = intent.AutoPilot,
                Creative = intent.Plan.IsCreative,
                WorldSeed = _worldSeed,
            };
            TravelPlan plan = TravelPlanner.Plan(
                map,
                order,
                new UniverseRoutePlannerOptions { MaxExpandedNodes = 512, MaxJumpsPerLeg = 64 });
            if (!plan.IsFeasible)
            {
                return false;
            }

            resolved = NavigationIntent.FromOrder(order, plan, order.Source);
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Warning("Navigation", $"Не удалось построить локальный план к «{local.Target.Name}»: {ex.Message}");
            return false;
        }
    }

    private void CloseNavigationPanels(bool fromMap)
    {
        if (_visitedPlacesOpen)
        {
            _visitedPlacesOpen = false;
            _visitedPlacesPanel?.Close();
        }

        if (_universeMapOpen)
        {
            OnUniverseMapCloseRequested();
        }

        if (_mapOpen)
        {
            CloseMapPanel();
        }

        if (_universeMap is not null)
        {
            _universeMap.SetInputSuppressed(false);
        }

        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        Controls.RequireRelease(InputAction.MapSetTarget);
    }

    private string? CurrentSystemNodeId(int galaxy, int system)
    {
        if (galaxy < 0 || system < 0 || galaxy >= UniverseMapConfig.GalaxyCount)
        {
            return null;
        }

        try
        {
            return NavigationTarget.SystemNodeId(galaxy, system);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private void UpdateNavigationOverlay(SimulationSnapshot present, SimulationSnapshot latest)
    {
        if (_navigationOverlay is null)
        {
            return;
        }

        if (!IsFlightGuidanceAllowed())
        {
            _navigationOverlay.Clear();
            return;
        }

        NavigationTelemetry? telemetry = null;
        NavMarkerPoint? marker = null;
        if (_navigationSession is not null)
        {
            NavigationReading reading = BuildNavigationReading(present);
            telemetry = _navigationSession.Update(reading);
            if (_navigationSession.State == NavigationSessionState.Active)
            {
                NavigationTarget target = _navigationSession.Intent.Target;
                bool arrived = target.Kind == NavigationTargetKind.Station && present.DockedStation
                    || target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body
                        && target.BodyIndex >= 0
                        && (present.DockedBodyIndex == target.BodyIndex
                            || (present.Landing.BodyIndex == target.BodyIndex && present.Landing.Phase != LandingPhase.None));
                if (arrived)
                {
                    _navigationSession.Complete();
                    _navigationCompletedAtSimTime = present.SimTime;
                    telemetry = _navigationSession.Telemetry;
                    ShowMessage("ЦЕЛЬ ДОСТИГНУТА: «" + target.Name + "»");
                }
            }

            if (_navigationSession.State == NavigationSessionState.Completed)
            {
                if (_navigationCompletedAtSimTime < 0.0)
                {
                    _navigationCompletedAtSimTime = present.SimTime;
                }

                if (present.SimTime - _navigationCompletedAtSimTime > NavigationCompletedDisplaySeconds)
                {
                    _navigationSession = null;
                    telemetry = null;
                }
            }

            if (telemetry is not null && (telemetry.Active || telemetry.State == NavigationSessionState.Completed))
            {
                Vector3? world = ResolveNavigationWorldPoint(present, _navigationSession!.Intent.Target);
                if (world is { } point)
                {
                    Vector3 local = _camera.GlobalTransform.AffineInverse() * point;
                    // Камера проецирует в пиксели логического viewport; оверлей рисует в кадре
                    // 640×480, поэтому маркер переводится в координаты кадра.
                    Vector2 viewport = GetViewport().GetVisibleRect().Size;
                    if (viewport.X < 1.0f || viewport.Y < 1.0f)
                    {
                        viewport = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
                    }

                    HudFrameTransform frame = UiDesignFrame.ResolveHudFrame(_navigationOverlay!);
                    HudRect field = frame.ToViewportRect(HudLayoutZones.FlightMarkerField);
                    GuidanceMarker projected = GuidanceProjection.Project(
                        new GuidanceVec3(local.X, local.Y, -local.Z),
                        _camera.Fov,
                        viewport.X,
                        viewport.Y,
                        new GuidanceRect(field.X, field.Y, field.Width, field.Height));
                    (float markerX, float markerY) = frame.ToDesign((float)projected.X, (float)projected.Y);
                    marker = new NavMarkerPoint(markerX, markerY, projected.OnScreen);

                    // Цель навигации совпала с выбранной — маркер и дистанцию уже рисует ShipHud;
                    // вторая подпись в центре только дублировала бы текст.
                    NavigationTarget navTarget = _navigationSession!.Intent.Target;
                    bool navStation = navTarget.Kind == NavigationTargetKind.Station;
                    if (HudOverlayPolicy.IsSameSelectedTarget(
                        present.TargetBodyIndex,
                        navStation,
                        navTarget.BodyIndex,
                        WorldSimulation.StationTargetIndex))
                    {
                        marker = null;
                    }
                }
            }
        }

        string? returnHint = null;
        if (_navigationSession is null && _visitedLedger?.ReturnPlace is { } returnPlace)
        {
            returnHint = "↩ ВОЗВРАТ: " + returnPlace.Name + " · Tab → Shift+Tab → I";
        }

        _navigationOverlay.Present(telemetry, marker, returnHint, (float)present.SimTime);
    }

    private NavigationReading BuildNavigationReading(SimulationSnapshot present)
    {
        Vector3D forward = Vector3D.Zero;
        Vector3D targetDirection = Vector3D.Zero;
        double distanceAu = -1.0;
        if (_navigationSession is not null
            && ResolveNavigationWorldPoint(present, _navigationSession.Intent.Target) is { } world)
        {
            Vector3 camPos = _camera.GlobalPosition;
            Vector3 toTarget = world - camPos;
            Vector3 cameraForward = -_camera.GlobalTransform.Basis.Z;
            forward = new Vector3D(cameraForward.X, cameraForward.Z, cameraForward.Y);
            targetDirection = new Vector3D(toTarget.X, toTarget.Z, toTarget.Y).Normalized();
            NavigationTarget target = _navigationSession.Intent.Target;
            if (target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body
                && target.BodyIndex >= 0 && target.BodyIndex < _model.BodyCount)
            {
                distanceAu = _model.DistanceToBody(target.BodyIndex, present.Position, present.SimTime);
            }
            else if (target.Kind == NavigationTargetKind.Station && _model.HasStation)
            {
                distanceAu = _model.DistanceToStation(present.Position, present.SimTime);
            }
        }

        return new NavigationReading
        {
            GalaxyIndex = present.GalaxyIndex,
            SystemIndex = present.SystemIndex,
            SystemName = present.SystemName ?? string.Empty,
            NodeId = CurrentSystemNodeId(present.GalaxyIndex, present.SystemIndex) ?? string.Empty,
            SimTime = present.SimTime,
            Fuel = present.Fuel,
            DockedStation = present.DockedStation,
            Supercruise = present.Supercruise,
            AutoNavActive = present.AutoNav.Active,
            Destroyed = present.Destroyed,
            Landing = present.Landing.Phase != LandingPhase.None,
            Forward = forward,
            TargetDirection = targetDirection,
            DistanceAu = distanceAu,
        };
    }

    private Vector3? ResolveNavigationWorldPoint(SimulationSnapshot present, NavigationTarget target)
    {
        bool sameSystem = target.GalaxyIndex == present.GalaxyIndex && target.SystemIndex == present.SystemIndex;
        if (!sameSystem && target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station)
        {
            return null;
        }

        Vector3D targetAu;
        if (target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body
            && target.BodyIndex >= 0 && target.BodyIndex < _model.BodyCount)
        {
            targetAu = _model.BodyPosition(target.BodyIndex, present.SimTime);
        }
        else if (target.Kind == NavigationTargetKind.Station && _model.HasStation)
        {
            targetAu = _model.StationPosition(present.SimTime);
        }
        else
        {
            return null;
        }

        if (!double.IsFinite(targetAu.X) || !double.IsFinite(targetAu.Y) || !double.IsFinite(targetAu.Z))
        {
            return null;
        }

        double unitsPerAu = SeamlessUnitsPerAu(_currentBand);
        return ToGodot(SeamlessRenderAu(targetAu) * unitsPerAu);
    }

    private void UpdateVisitedPlaces(SimulationSnapshot present, SimulationSnapshot latest)
    {
        if (present.Destroyed || _leaving)
        {
            return;
        }

        VisitedPlaceLedger ledger = EnsureVisitedLedger();
        bool changed = false;
        int galaxy = present.GalaxyIndex;
        int system = present.SystemIndex;
        string? nodeId = CurrentSystemNodeId(galaxy, system);
        if (nodeId is null)
        {
            return;
        }

        double time = present.SimTime;
        string systemKey = galaxy.ToString(CultureInfo.InvariantCulture) + ":" + system.ToString(CultureInfo.InvariantCulture);
        if (!string.Equals(_lastVisitedSystemKey, systemKey, StringComparison.Ordinal))
        {
            string systemName = string.IsNullOrWhiteSpace(present.SystemName)
                ? "Система " + system.ToString(CultureInfo.InvariantCulture)
                : present.SystemName;
            PlaceVisitEvent visit = PlaceVisitRules.ForSystem(galaxy, system, systemName, time, nodeId);
            if (ledger.RecordVisit(visit, out _) is not null)
            {
                changed = true;
            }

            _lastVisitedSystemKey = systemKey;
            _lastVisitedStationKey = string.Empty;
            _lastVisitedBodyKey = string.Empty;
        }

        bool dockedStation = present.DockedStation;
        bool autoNavStation = present.AutoNav.Active && present.AutoNav.Phase == AutoNavPhase.Arrived
            && present.AutoNav.TargetKind == DarkSpace.Core.Simulation.NavigationTargetKind.Station;
        if (dockedStation || autoNavStation)
        {
            string stationName = string.IsNullOrWhiteSpace(present.StationName)
                ? (_model.Station?.Name is { Length: > 0 } modelName ? modelName : "Станция")
                : present.StationName;
            string stationKey = systemKey + ":" + stationName;
            if (!string.Equals(_lastVisitedStationKey, stationKey, StringComparison.Ordinal))
            {
                PlaceVisitEvent visit = PlaceVisitRules.ForStation(galaxy, system, stationName, time, nodeId) with
                {
                    Offers = new[]
                    {
                        new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Trader, Text = "Рынок и торговцы" },
                        new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Terminal, Text = "Терминалы станции" },
                    },
                };
                if (ledger.RecordVisit(visit, out _) is not null)
                {
                    changed = true;
                }

                _lastVisitedStationKey = stationKey;
            }
        }
        else
        {
            _lastVisitedStationKey = string.Empty;
        }

        int landedBody = -1;
        if (present.DockedBodyIndex >= 0)
        {
            landedBody = present.DockedBodyIndex;
        }
        else if (present.Landing.Phase != LandingPhase.None && present.Landing.BodyIndex >= 0)
        {
            landedBody = present.Landing.BodyIndex;
        }
        else if (present.AutoNav.Active && present.AutoNav.Phase == AutoNavPhase.Arrived
            && present.AutoNav.TargetKind == DarkSpace.Core.Simulation.NavigationTargetKind.Body && present.AutoNav.TargetBodyIndex >= 0)
        {
            landedBody = present.AutoNav.TargetBodyIndex;
        }

        if (landedBody >= 0 && landedBody < _model.BodyCount)
        {
            string bodyKey = systemKey + ":b" + landedBody.ToString(CultureInfo.InvariantCulture);
            if (!string.Equals(_lastVisitedBodyKey, bodyKey, StringComparison.Ordinal))
            {
                string bodyName = _model.Body(landedBody).Planet.Name;
                PlaceVisitEvent visit = PlaceVisitRules.ForPlanet(galaxy, system, landedBody, bodyName, time, nodeId);
                if (ledger.RecordVisit(visit, out _) is not null)
                {
                    changed = true;
                }

                _lastVisitedBodyKey = bodyKey;
            }
        }
        else
        {
            _lastVisitedBodyKey = string.Empty;
        }

        if (changed)
        {
            SaveVisitedLedger();
            _universeMap?.SetVisitedPlaces(ledger);
        }
    }

    private void CleanupNavigationOnLeave()
    {
        AbortHyperjump();
        _navigationSession = null;
        _visitedPlacesOpen = false;
        _visitedPlacesPanel?.Close();
        _navigationOverlay?.Clear();
        SaveVisitedLedger();
    }
}
