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
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.UI;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using Godot;
using GodotFileAccess = Godot.FileAccess;
using NavigationTargetKind = DarkSpace.Core.Navigation.NavigationTargetKind;

namespace DarkSpace.Gameplay.Ship;

// Навигация с карты мироздания/посещённых мест в полёте: приём NavigationIntent, телеметрия
// шага/ETA/угла/подсказок «жми J/X/N», маркер цели, автозапись посещённых мест и возврат.
// Симуляция не мутируется напрямую: локальные цели идут через существующие команды
// SetTargetCommand/SetAutoNavigateCommand; межсистемный/креативный переход — контракт
// (см. docs/map-navigation-visited-phase1.md), без новых сцен и загрузок.
public partial class SystemFlightView
{
    private const string VisitedPlacesPath = "user://visited_places.json";
    private const double NavigationCompletedDisplaySeconds = 6.0;

    private NavigationMarkerOverlay? _navigationOverlay;
    private NavigationSession? _navigationSession;
    private double _navigationCompletedAtSimTime = -1.0;
    private VisitedPlacesPanel? _visitedPlacesPanel;
    private bool _visitedPlacesOpen;
    private VisitedPlaceLedger? _visitedLedger;
    private bool _visitedLedgerLoaded;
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
        _hudLayer.AddChild(_navigationOverlay);
        _navigationOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudLayer.MoveChild(_navigationOverlay, 0);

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

        if (_universeMap is not null)
        {
            _universeMap.TravelRequested += OnUniverseMapTravelRequested;
            _universeMap.VisitedPlacesRequested += OnVisitedPlacesRequestedFromMap;
        }
    }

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

    private void OpenUniverseMapWithContext()
    {
        if (_universeMap is null)
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot;
        _universeMap.SetVisitedPlaces(EnsureVisitedLedger());
        _universeMap.Open(
            GameContext.GetOrCreate().WorldSeed,
            _galaxyIndex,
            _systemIndex,
            JumpTech.Standard,
            latest?.Fuel,
            latest?.SimTime ?? 0.0,
            _navigationSession?.Plan.IsCreative ?? false);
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
        _visitedPlacesPanel.Open(
            ledger,
            _worldSeed,
            present?.GalaxyIndex ?? _galaxyIndex,
            present?.SystemIndex ?? _systemIndex,
            JumpTech.Standard,
            present?.Fuel,
            present?.SimTime ?? 0.0,
            _navigationSession?.Plan.IsCreative ?? false);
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
        _navigationSession = new NavigationSession(intent);
        _navigationCompletedAtSimTime = -1.0;
        SimulationSnapshot? latest = LatestSnapshot;
        TravelPlan plan = intent.Plan;
        if (!plan.IsFeasible)
        {
            ShowMessage("ЦЕЛЬ НЕДОСТУПНА: " + plan.Message);
            AudioDirector.PlayUi(UiCue.Denied);
            CloseNavigationPanels(fromMap);
            return;
        }

        bool local = IsLocalNavigationTarget(intent.Target, latest);
        bool concreteLocal = intent.Target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station;
        if (local && concreteLocal && latest is not null && !latest.Destroyed)
        {
            if (intent.Target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body)
            {
                int body = intent.Target.BodyIndex;
                if (body >= 0 && body < _model.BodyCount)
                {
                    SendCommand(new SetTargetCommand(1, _commandSequence++, body));
                }
            }
            else if (intent.Target.Kind == NavigationTargetKind.Station && _model.HasStation)
            {
                SendCommand(new SetTargetCommand(1, _commandSequence++, WorldSimulation.StationTargetIndex));
            }

            if (intent.AutoPilot && CurrentFlightMode == FlightMode.EliteAligned
                && !latest.DockedStation && latest.Landing.Phase == LandingPhase.None)
            {
                SendCommand(new SetAutoNavigateCommand(1, _commandSequence++, true));
            }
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

            string contract = plan.SandboxCommand.Length > 0
                ? CreativeTravel.SandboxCommandName + ": " + plan.SandboxCommand
                : CreativeTravel.SandboxCommandName;
            ShowMessage("КРЕАТИВ: КУРС «" + intent.Target.Name + "» · " + contract + " · якорь " + plan.AnchorKey);
            AudioDirector.PlayUi(UiCue.Confirm);
        }
        else
        {
            string hint = plan.Steps.Count > 0 ? plan.Steps[0].Hint : "ЖМИ N — АВТОПИЛОТ";
            string where = local ? " · ЛОКАЛЬНАЯ ЦЕЛЬ" : " · МЕЖСИСТЕМНЫЙ КУРС";
            ShowMessage("КУРС ПРИНЯТ: «" + intent.Target.Name + "»" + where + " · " + hint);
            AudioDirector.PlayUi(UiCue.Confirm);
        }

        CloseNavigationPanels(fromMap);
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

    private bool IsLocalNavigationTarget(NavigationTarget target, SimulationSnapshot? latest)
    {
        int galaxy = latest?.GalaxyIndex ?? _galaxyIndex;
        int system = latest?.SystemIndex ?? _systemIndex;
        if (target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station)
        {
            return target.GalaxyIndex == galaxy && target.SystemIndex == system;
        }

        if (target.Kind is NavigationTargetKind.MapNode or NavigationTargetKind.System)
        {
            string? current = CurrentSystemNodeId(galaxy, system);
            return !string.IsNullOrEmpty(current) && !string.IsNullOrEmpty(target.NodeId)
                && string.Equals(current, target.NodeId, StringComparison.Ordinal);
        }

        return false;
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
                    GuidanceMarker projected = GuidanceProjection.Project(
                        new GuidanceVec3(local.X, local.Y, -local.Z),
                        _camera.Fov,
                        GuidanceLogicalWidth,
                        GuidanceLogicalHeight,
                        FlightGuidanceRect);
                    marker = new NavMarkerPoint((float)projected.X, (float)projected.Y, projected.OnScreen);
                }
            }
        }

        string? returnHint = null;
        if (_navigationSession is null && _visitedLedger?.ReturnPlace is { } returnPlace)
        {
            returnHint = "↩ ВОЗВРАТ: " + returnPlace.Name + " · Tab → Tab → I";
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
        _navigationSession = null;
        _visitedPlacesOpen = false;
        _visitedPlacesPanel?.Close();
        _navigationOverlay?.Clear();
        SaveVisitedLedger();
    }
}
