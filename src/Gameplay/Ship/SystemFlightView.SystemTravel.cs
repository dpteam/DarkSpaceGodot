using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Net;
using Godot;
using NavigationTargetKind = DarkSpace.Core.Navigation.NavigationTargetKind;

namespace DarkSpace.Gameplay.Ship;

// Креативный переход к другой системе на месте: без смены сцены, загрузочных экранов и
// телепортов-сцен. Авторитетная симуляция (локальный GameServer или RoomHost) переводится
// в целевую систему, затем в той же сцене детерминированно пересобираются модель, меши,
// бесшовный rig/якоря, освещение, диковинки и журнал посещённых мест. HUD/UI переживают переход.
// Куда прибывать, решает CreativeTransitionPlanner (ядро): точная система для звёзд/чёрных дыр,
// порт-система для галактик/скоплений и Аттракторов, ближайшая система для координат.
public partial class SystemFlightView
{
    private const string SystemTravelLogCategory = "SystemTravel";

    private enum CreativeTravelOutcome
    {
        ContractOnly = 0,
        Switched = 1,
        Denied = 2,
    }

    /// <summary>
    /// Выполняет креативный план: локальную цель оставляет обычному выбору/автопилоту,
    /// межсистемную цель (система, чёрная дыра, галактика, Аттрактор, координаты) в креативе
    /// переводит на месте (локальный сервер или хост) в систему прибытия плана.
    /// </summary>
    private CreativeTravelOutcome ExecuteCreativeTravel(
        NavigationIntent intent,
        TravelPlan plan,
        SimulationSnapshot? latest,
        NavigationLocalResolution local,
        out string message)
    {
        NavigationTarget target = intent.Target;
        string contract = plan.SandboxCommand.Length > 0
            ? CreativeTravel.SandboxCommandName + ": " + plan.SandboxCommand
            : CreativeTravel.SandboxCommandName;
        bool hasTargetSystem = TryResolveArrivalSystem(plan, target, out int targetGalaxy, out int targetSystem);

        if (!hasTargetSystem || (targetGalaxy == _galaxyIndex && targetSystem == _systemIndex))
        {
            message = "КРЕАТИВ: КУРС «" + target.Name + "» · " + contract + " · якорь " + plan.AnchorKey;
            if (plan.HasArrivalSystem)
            {
                message += " · " + ArrivalText(plan);
            }

            if (local.IsLocal && local.HasConcreteTarget)
            {
                message += " · ЦЕЛЬ ВЫБРАНА" + (intent.AutoPilot ? " · АВТОПИЛОТ" : string.Empty);
            }

            return CreativeTravelOutcome.ContractOnly;
        }

        if (_netMode == NetSessionMode.Client)
        {
            message = "КРЕАТИВ: ПЕРЕХОД К «" + target.Name + "» НЕДОСТУПЕН КЛИЕНТУ · СМЕНУ СИСТЕМЫ ВЫПОЛНЯЕТ ХОСТ";
            Log.Warning(SystemTravelLogCategory, $"Клиент запросил креативный переход в {targetGalaxy}:{targetSystem}; отклонено (нужен хост).");
            return CreativeTravelOutcome.Denied;
        }

        if (!IsSystemIndexValid(targetGalaxy, targetSystem))
        {
            message = "КРЕАТИВ: СИСТЕМА ЦЕЛИ НЕ НАЙДЕНА (" + targetGalaxy.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ":" + targetSystem.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
            return CreativeTravelOutcome.Denied;
        }

        if (!SwitchSimulationSystem(targetGalaxy, targetSystem, out string switchError))
        {
            message = "КРЕАТИВ: НЕ УДАЛОСЬ СМЕНИТЬ СИСТЕМУ · " + switchError;
            return CreativeTravelOutcome.Denied;
        }

        if (!RebuildSystemInPlace(targetGalaxy, targetSystem, out string rebuildError))
        {
            message = "КРЕАТИВ: СИСТЕМА ПЕРЕКЛЮЧЕНА, НО МИР НЕ ПОСТРОЕН · " + rebuildError;
            return CreativeTravelOutcome.Denied;
        }

        SimulationSnapshot? fresh = LatestSnapshot ?? _lastPresentSnapshot;
        if (fresh is not null && fresh.GalaxyIndex == targetGalaxy && fresh.SystemIndex == targetSystem)
        {
            // Автозапись визита в новую систему (и обновление меток на карте) без ожидания кадра.
            UpdateVisitedPlaces(fresh, fresh);
        }

        if (target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station)
        {
            NavigationLocalResolution arrivalLocal = NavigationContextRules.ResolveLocalTarget(
                target,
                BuildCurrentSystemContext(),
                CurrentSystemNodeId(targetGalaxy, targetSystem));
            if (arrivalLocal.HasConcreteTarget && fresh is not null && !fresh.Destroyed)
            {
                ApplyLocalTargetSelection(arrivalLocal, fresh, engageAutoPilot: intent.AutoPilot);
            }
        }

        if (_navigationSession is not null)
        {
            _navigationSession.Complete();
            _navigationCompletedAtSimTime = fresh?.SimTime ?? 0.0;
        }

        message = "КРЕАТИВ: ПЕРЕХОД ВЫПОЛНЕН · «" + target.Name + "» → система «" + _model.System.Name
            + "» · прибытие галактика " + targetGalaxy.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " · система " + targetSystem.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " · " + contract + " · якорь " + plan.AnchorKey;
        Log.Info(
            SystemTravelLogCategory,
            $"Креативный переход на месте ({plan.TransitionKind}): «{target.Name}» → галактика {targetGalaxy}, система {targetSystem} «{_model.System.Name}»; {contract}; якорь {plan.AnchorKey}.");
        return CreativeTravelOutcome.Switched;
    }

    private static string ArrivalText(TravelPlan plan)
        => "прибытие галактика " + plan.ArrivalGalaxyIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " · система " + plan.ArrivalSystemIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + (string.IsNullOrWhiteSpace(plan.ArrivalSystemName) ? string.Empty : " «" + plan.ArrivalSystemName + "»");

    /// <summary>
    /// Определяет систему прибытия плана: точную из креативного планировщика (система, порт
    /// галактики/Аттрактора, ближайшая к координатам) или досчитывает её для старых сохранений.
    /// </summary>
    private bool TryResolveArrivalSystem(
        TravelPlan plan,
        NavigationTarget target,
        out int targetGalaxy,
        out int targetSystem)
    {
        if (plan.HasArrivalSystem)
        {
            targetGalaxy = plan.ArrivalGalaxyIndex;
            targetSystem = plan.ArrivalSystemIndex;
            return true;
        }

        // Планы из старых сохранений/иных источников могут не нести систему прибытия:
        // досчитываем её тем же чистым планировщиком, чтобы не осталось «только сообщение».
        CreativeTransition transition = CreativeTransitionPlanner.Plan(_worldSeed, target, _galaxyIndex, _systemIndex);
        if (transition.IsCrossSystem(_galaxyIndex, _systemIndex))
        {
            targetGalaxy = transition.GalaxyIndex;
            targetSystem = transition.SystemIndex;
            return true;
        }

        return NavigationContextRules.TryResolveTargetSystem(target, out targetGalaxy, out targetSystem);
    }

    private bool IsSystemIndexValid(int galaxyIndex, int systemIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex >= DarkSpace.Core.UniverseMap.UniverseMapConfig.GalaxyCount || systemIndex < 0)
        {
            return false;
        }

        try
        {
            GalaxyData galaxy = GameContext.GetOrCreate().GetGalaxy(galaxyIndex);
            return systemIndex < galaxy.StarCount;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Warning(SystemTravelLogCategory, $"Проверка системы {galaxyIndex}:{systemIndex} не удалась: {ex.Message}");
            return false;
        }
    }

    private bool SwitchSimulationSystem(int galaxyIndex, int systemIndex, out string error)
    {
        error = string.Empty;
        try
        {
            switch (_netMode)
            {
                case NetSessionMode.HostingRelay:
                case NetSessionMode.HostingDirect:
                    if (_netSession?.Host is null)
                    {
                        error = "хост комнаты недоступен";
                        return false;
                    }

                    _netSession.Host.SetCurrentSystem(galaxyIndex, systemIndex);
                    return true;

                case NetSessionMode.Client:
                    error = "клиент не может менять систему";
                    return false;

                default:
                    _server.SetCurrentSystem(galaxyIndex, systemIndex);
                    return true;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            error = ex.Message;
            Log.Warning(SystemTravelLogCategory, $"Смена системы в симуляции не удалась: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Пересобирает звёздную систему на месте: очищает узлы/материалы прежней системы, строит
    /// новую детерминированную модель из сида мира и индексов, обновляет бесшовный rig/якоря,
    /// освещение, диковинки и снимки полёта. Сцена, HUD и модальные панели не пересоздаются.
    /// </summary>
    /// <param name="galaxyIndex">Индекс новой галактики.</param>
    /// <param name="systemIndex">Индекс новой системы.</param>
    /// <param name="error">Причина отказа или пустая строка.</param>
    /// <returns><see langword="true"/>, если система построена и применена.</returns>
    private bool RebuildSystemInPlace(int galaxyIndex, int systemIndex, out string error)
    {
        error = string.Empty;
        GalaxyData galaxy;
        StarSystemModel newModel;
        try
        {
            galaxy = GameContext.GetOrCreate().GetGalaxy(galaxyIndex);
            newModel = StarSystemModel.Create(galaxy, systemIndex);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            error = ex.Message;
            Log.Warning(SystemTravelLogCategory, $"Не удалось построить модель системы {galaxyIndex}:{systemIndex}: {ex.Message}");
            return false;
        }

        // Старая поверхность/небо/розыск не должны держать ссылки на прежнюю модель и тела.
        if (_surfaceWalking)
        {
            ExitSurfaceWalk();
        }

        _surfaceWorld?.SetPlayerVisible(false);
        _surfaceWorld?.StopSurfaceAudio();
        HideSurfaceScene();
        ResetSkyEvents();
        _surfaceLayout = null;
        _surfaceAnchor = null;
        _surfaceVisual = null;
        _landingFlightVisual = null;
        _surfaceBodyIndex = -1;
        _surfacePlanetSeed = 0UL;
        _surfaceSiteSeed = 0UL;
        _surfacePlanetType = default;
        _surfaceGravityG = 0.0;
        _surfaceToast = string.Empty;
        _surfaceToastTimer = 0.0;
        _surfaceSneaking = false;
        _surfaceFallSpeed = 0.0;
        _surfaceBreathTimer = 0.0;
        _surfacePresence.ResetExploration();
        _surfaceFeatures.Reset();
        _flightLightOverridden = false;
        _flightPlanetMaterialIndex = -1;
        _lastSeenLandingPhase = LandingPhase.None;
        _hasLandingAltitudeSample = false;
        _verticalSpeedKmPerSec = 0.0;
        _dockCameraBlend = 0f;

        TeardownSystemVisuals();

        _galaxyIndex = galaxyIndex;
        _systemIndex = systemIndex;
        _model = newModel;
        _seamlessFocusShipAu = Vector3D.Zero;

        SetupSeamlessWorld();
        BuildSystemVisuals();
        ApplyFlightQuality(_flightQuality, rebuildGeometry: false, announce: false);
        SetupCosmicLighting();
        ReloadCuriositiesForCurrentSystem();
        ResetFlightPresentationAfterSystemChange();

        SimulationSnapshot? fresh = LatestSnapshot;
        if (fresh is not null && fresh.GalaxyIndex == galaxyIndex && fresh.SystemIndex == systemIndex)
        {
            _prevSnapshot = fresh;
            _currSnapshot = fresh;
            _lastPresentSnapshot = fresh;
        }
        else
        {
            _prevSnapshot = null;
            _currSnapshot = null;
            _lastPresentSnapshot = null;
        }

        _mapOverlay.Model = _model;
        _runHud.Model = _model;
        _systemsHud.Model = _model;
        _missionPanel.Model = _model;
        _mapOverlay.Curiosities = _curiositySession.Curiosities;
        _mapOverlay.DiscoveryLog = _curiositySession.Log;

        Log.Info(
            SystemTravelLogCategory,
            $"Система перестроена на месте: галактика {galaxyIndex}, система {systemIndex} «{_model.System.Name}» (тел {_model.BodyCount}, станция {_model.HasStation}).");
        return true;
    }

    private void ResetFlightPresentationAfterSystemChange()
    {
        _band = FlightRenderBand.Orbit;
        _currentBand = FlightRenderBand.Orbit;
        _bandPlanet = -1;
        _accumulator = 0.0;
        _flightInputSuppressed = false;
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        _lastThrust = new Vector3D(123.0, 123.0, 123.0);
        _lastRotation = new Vector3D(123.0, 123.0, 123.0);
        _thrustLevel = 0.0;
        _strafeLevel = 0.0;
        _liftLevel = 0.0;
        _scannerModel = null;
        _scannerContactMask = 0u;
        _hasFlightAudioSample = false;
        _lastAudioNoticeId = 0;
        _audioState = AudioState.None;
        _prevDockedStation = false;
        ResetNetworkPresentationState();
    }

    private void TeardownSystemVisuals()
    {
        if (_stationNode is not null)
        {
            FreeVisualNode(_stationNode);
        }

        if (_starNode is not null)
        {
            FreeVisualNode(_starNode);
        }

        if (_sunLight is not null)
        {
            FreeVisualNode(_sunLight);
        }

        if (_camera is not null)
        {
            FreeVisualNode(_camera);
        }

        _stationNode = null!;
        _starNode = null!;
        _sunLight = null!;
        _camera = null!;

        _stationRing = null;
        _stationRingBaseBasis = Basis.Identity;
        _stationLocalLight = null;
        _starCorona = null;
        _starOrbitLight = null;
        _flightDockedShip = null;
        _flightDockedShipModel = null;

        _planetNodes.Clear();
        _planetMaterials.Clear();
        _planetTypes.Clear();
        _atmosphereMaterials.Clear();
        _stormVisuals.Clear();
        _stationBeacons.Clear();

        _lightingReady = false;
        _lightingSystemSeed = 0UL;
        _lightingBodyCount = -1;
        _lightingContextTimer = 0.0;
        _lightingPlanetFrame = 0UL;
        _cosmicLightingModel = null;
        _cosmicStars = Array.Empty<StarLightSource>();
        _cosmicReflectors = Array.Empty<ReflectedLightSource>();
        _cosmicAtmospheres = Array.Empty<AtmosphereProfile?>();
        _planetLightPlans = Array.Empty<RenderPlanetLighting>();
        if (_secondarySunLight is not null && GodotObject.IsInstanceValid(_secondarySunLight))
        {
            _secondarySunLight.Visible = false;
            _secondarySunLight.LightEnergy = 0f;
        }

        _seamlessWorld = null;
        _seamlessBodyPositions = Array.Empty<Vector3D>();
        _scannerModel = null;
    }

    private static void FreeVisualNode(Node3D node)
    {
        if (!GodotObject.IsInstanceValid(node))
        {
            return;
        }

        node.Visible = false;
        node.GetParent()?.RemoveChild(node);
        node.QueueFree();
    }
}
