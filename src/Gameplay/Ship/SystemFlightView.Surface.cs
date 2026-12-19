using System;
using DarkSpace.Audio;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Onboarding;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Landing;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Gameplay.Landing;
using DarkSpace.UI.Input;
using DarkSpace.UI.Onboarding;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Поверхность планеты: 3D-сцена посадочной площадки, выход из корабля (E), прогулка колобком,
// взаимодействие с точками, возврат в кокпит и взлёт. Чистая логика — в Core.Surface/Core.Landing.
public partial class SystemFlightView
{
    private const float SurfaceMouseSensitivity = 0.0024f;
    private const float SurfaceGamepadLookRate = 2.4f;
    private const double SurfaceToastSeconds = 4.0;

    /// <summary>Радиус укрытия у корабля на поверхности, метры (ближе — считаем кабину).</summary>
    private const double SurfaceStormShipShelterMeters = 8.0;

    /// <summary>Экранирование скафандра/корпуса у пешехода на поверхности (0 — без защиты).</summary>
    private const double SurfaceStormHullShielding = 0.0;

    /// <summary>Экранирование корпуса корабля при заходе/взлёте (доля).</summary>
    private const double ShipStormHullShielding = 0.35;

    private SurfaceWorldView? _surfaceWorld;
    private LandingHudOverlay? _landingHud;
    private SurfaceHudOverlay? _surfaceHud;
    private Godot.Environment? _flightSpaceEnvironment;
    private SurfaceLayout? _surfaceLayout;
    private SurfaceAnchor? _surfaceAnchor;
    private readonly SurfacePresence _surfacePresence = new();
    private readonly SurfaceFeatureSession _surfaceFeatures = new();
    private readonly SurfaceCameraModel _surfaceCamera = new();
    private readonly SurfaceFootstepTracker _surfaceFootsteps = new();
    private readonly SurfaceStealthModel _surfaceStealth = new();
    private readonly SurfaceStaminaModel _surfaceStamina = new();
    private SurfaceGroundKind _surfaceGround = SurfaceGroundKind.Stone;
    private double _surfaceFallSpeed;
    private double _surfaceBreathTimer;
    private bool _surfaceSneaking;
    private int _surfaceBodyIndex = -1;
    private ulong _surfacePlanetSeed;
    private ulong _surfaceSiteSeed;
    private PlanetType _surfacePlanetType;
    private double _surfaceGravityG;
    private LandingVisualIdentity? _surfaceVisual;
    private LandingVisualIdentity? _landingFlightVisual;
    private int _flightPlanetMaterialIndex = -1;
    private double _landingLightBlend;
    private Color _landingSunLightColor = Colors.White;
    private float _landingSunLightEnergy = 1.0f;
    private Vector2 _surfaceLookDelta;
    private string _surfaceToast = string.Empty;
    private double _surfaceToastTimer;
    private double _surfaceAnimClock;
    private LandingPhase _lastSeenLandingPhase = LandingPhase.None;
    private SurfaceHazardWarning _lastHazardWarning = SurfaceHazardWarning.None;
    private StormWarningLevel _lastStormWarningLevel = StormWarningLevel.None;
    private int _lastStormStrikeIndex = -1;

    /// <summary>Идёт ли сейчас прогулка колобка по поверхности (вне кокпита).</summary>
    private bool _surfaceWalking => _surfacePresence.IsWalking;

    /// <summary>
    /// Ведёт ли сейчас свет сцены полёта солнце площадки (<see cref="SyncLandingFlightLight"/>):
    /// пока да, космическое освещение не перебивает цвет/энергию направленного света и uniform
    /// <c>light_color</c> материала планеты. Доля &gt; 0 держится и после выхода на орбиту, пока
    /// свет плавно возвращается к свету звезды.
    /// </summary>
    private bool LandingLightOverridden => _landingLightBlend > 1e-4;

    /// <summary>Создаёт оверлеи посадки/поверхности и 3D-сцену участка (вызывается из <c>_Ready</c>).</summary>
    private void SetupSurfaceUi()
    {
        _landingHud = new LandingHudOverlay { Name = "LandingHud" };
        _hudFrame.AddChild(_landingHud);
        _landingHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _surfaceHud = new SurfaceHudOverlay { Name = "SurfaceHud" };
        _hudFrame.AddChild(_surfaceHud);
        _surfaceHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Последствия событий неба (удар/находка/помехи) — отдельный самодостаточный оверлей в
        // собственной безопасной зоне; сцен не создаёт и мир не меняет.
        _skyConsequenceHud = new SkyConsequenceOverlay { Name = "SkyConsequenceHud" };
        _hudFrame.AddChild(_skyConsequenceHud);
        _skyConsequenceHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _surfaceWorld = new SurfaceWorldView { Name = "SurfaceWorld", Visible = false };
        AddChild(_surfaceWorld);

        // Phase 1B: HUD и флаг ручного полёта в атмосфере (по умолчанию выключен).
        SetupAtmosphericFlight();
    }

    /// <summary>Запоминает исходное космическое окружение полёта, чтобы возвращать его после поверхности.</summary>
    /// <param name="environment">Окружение, построенное в <c>BuildScene</c>.</param>
    private void StoreFlightSpaceEnvironment(Godot.Environment environment)
    {
        _flightSpaceEnvironment = environment;
    }

    /// <summary>Обеспечивает наличие 3D-сцены поверхности под текущую площадку (при необходимости строит заново).</summary>
    /// <param name="landing">Снимок посадки.</param>
    /// <param name="buildIfMissing">Строить ли сцену, если её ещё нет для этой площадки.</param>
    private bool EnsureSurfaceWorld(LandingSnapshot landing, bool buildIfMissing)
    {
        if (landing.BodyIndex < 0 || landing.BodyIndex >= _model.BodyCount || _surfaceWorld is null)
        {
            return false;
        }

        SystemBody body = _model.Body(landing.BodyIndex);
        PlanetData planet = body.Planet;
        bool same = _surfaceLayout is not null
            && _surfaceAnchor is not null
            && _surfaceVisual is not null
            && _surfaceBodyIndex == landing.BodyIndex
            && _surfacePlanetSeed == planet.Seed
            && _surfaceSiteSeed == landing.SiteSeed
            && _surfacePlanetType == planet.Type
            && Math.Abs(_surfaceGravityG - landing.SurfaceGravityG) < 1e-9;
        if (!same)
        {
            if (!buildIfMissing)
            {
                return false;
            }

            _surfaceLayout = SurfaceLayoutGenerator.Create(
                planet.Seed,
                planet.Type,
                landing.SurfaceGravityG,
                landing.SiteSeed,
                landing.SiteKind,
                planet.HasLife);
            double simTime = _lastPresentSnapshot?.SimTime ?? LatestSnapshot?.SimTime ?? _currSnapshot?.SimTime ?? 0.0;
            Vector3D bodyPosition = _model.BodyPosition(landing.BodyIndex, simTime);
            _surfaceAnchor = SurfaceAnchor.Create(
                landing.BodyIndex,
                body,
                bodyPosition,
                landing);
            // Направление НА звезду в мировой системе (звезда в начале координат): та же сторона
            // дня, что у орбитальной 3D-сферы, проецируется в локальный кадр площадки.
            Vector3D worldToSun = bodyPosition.Length > 1e-12 ? bodyPosition * -1.0 : new Vector3D(0.0, 0.0, 1.0);
            _surfaceVisual = LandingVisualIdentity.Create(planet, landing, worldToSun, _surfaceAnchor);
            _surfaceBodyIndex = landing.BodyIndex;
            _surfacePlanetSeed = planet.Seed;
            _surfaceSiteSeed = landing.SiteSeed;
            _surfacePlanetType = planet.Type;
            _surfaceGravityG = landing.SurfaceGravityG;
            _visibleCollectedMask = 0;
            _surfacePresence.ResetExploration();
            _surfaceFeatures.Reset();
            SurfaceQualityPlan surfaceQuality = SurfaceQualityPlan.From(SeamlessQuality);
            _surfaceWorld.Build(
                _surfaceLayout,
                planet,
                PlatformProfile.LowSpec,
                _surfaceAnchor,
                _surfaceVisual,
                surfaceQuality);
            _surfaceQuality = surfaceQuality;
            LandingAtmosphereLook atmosphere = _surfaceVisual.Atmosphere;
            Log.Info(
                "SystemFlightView",
                $"Поверхность построена: тело {landing.BodyIndex}, тип {planet.Type}, площадка {landing.SiteSeed}, визуальный сид {_surfaceVisual.VisualSeed}, день {_surfaceVisual.Sun.Daylight01:0.00}, мировые координаты корабля {_surfaceAnchor.ShipWorldPositionAu} а.е.; "
                + $"качество поверхности {surfaceQuality.Describe()}; "
                + $"атмосфера {atmosphere.Preset}: {atmosphere.CompositionCode} · {atmosphere.SurfacePressureKPa:0.##} кПа · {atmosphere.SurfaceTemperatureC:0.#} °C · облака {atmosphere.CloudKind} (покрытие {atmosphere.CloudCoverage01:0.00}), видимость {atmosphere.VisibilityKm:0.0} км, осадки {atmosphere.Precipitation}.");
        }

        return _surfaceLayout is not null;
    }

    /// <summary>Показывает 3D-сцену поверхности в кокпите/на раннем взлёте и переключает окружение на небо планеты.</summary>
    /// <param name="snapshot">Презентационный снимок.</param>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void ShowSurfaceScene(SimulationSnapshot snapshot, double delta)
    {
        if (!EnsureSurfaceWorld(snapshot.Landing, buildIfMissing: true) || _surfaceWorld is null)
        {
            return;
        }

        _surfaceWorld.Visible = true;
        _surfaceWorld.SetPlayerVisible(false);
        _surfaceWorld.Advance(snapshot.SimTime, delta);
        // Единый кадр перехода: высота посадочной камеры, видимость корабля, атмосферная дымка
        // 3D-площадки и доля «космоса» в небе на всём пути снижение → касание → поверхность → ранний взлёт.
        // Phase 1B: в ручном заходе кадр приходит из модели полёта (высота/дымка/небо по состоянию),
        // иначе — из таймлайна посадки, как раньше.
        _surfaceWorld.ApplyTransition(
            AtmosphericFlightVisible
                ? _atmoFrame.Transition
                : LandingTransitionPolicy.Evaluate(snapshot.Landing));
        if (_flightEnvironment is not null
            && _surfaceWorld.Environment is not null
            && !ReferenceEquals(_flightEnvironment.Environment, _surfaceWorld.Environment))
        {
            // Окружение меняется один раз за заход: к этому кадру небо площадки уже «космическое»
            // (SkySpaceBlend01 = 1), поэтому подмены окружения не видно.
            _flightEnvironment.Environment = _surfaceWorld.Environment;
        }
    }

    /// <summary>Прячет 3D-сцену поверхности и возвращает космическое окружение полёта.</summary>
    private void HideSurfaceScene()
    {
        if (_surfaceWorld is not null)
        {
            _surfaceWorld.Visible = false;
        }

        RestoreFlightSpaceEnvironment();
    }

    /// <summary>Возвращает окружение орбитального/планетарного полёта (только если оно сейчас не стоит).</summary>
    private void RestoreFlightSpaceEnvironment()
    {
        if (_flightEnvironment is not null
            && _flightSpaceEnvironment is not null
            && !ReferenceEquals(_flightEnvironment.Environment, _flightSpaceEnvironment))
        {
            _flightEnvironment.Environment = _flightSpaceEnvironment;
        }
    }

    /// <summary>
    /// Стриминг посадочного участка: 3D-сцена поверхности строится заранее — с первого кадра
    /// захода (<see cref="LandingStreaming.ShouldPrebuildSurface"/>), пока камера ещё в 3D-мире
    /// полёта. Поэтому стык слоёв не требует ни плотной шторки, ни кадра генерации: участок уже
    /// существует к первому кадру, где он виден.
    /// </summary>
    /// <param name="landing">Снимок посадки.</param>
    private void PrebuildLandingSurface(LandingSnapshot landing)
    {
        if (!LandingStreaming.ShouldPrebuildSurface(landing.Phase))
        {
            return;
        }

        EnsureSurfaceWorld(landing, buildIfMissing: true);
    }

    /// <summary>Отслеживает переходы фаз посадки: плавное появление поверхности, сброс исследования, закрытие прогулки.</summary>
    /// <param name="present">Презентационный снимок текущего кадра.</param>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void HandleLandingPhaseTransitions(SimulationSnapshot present, double delta)
    {
        LandingPhase phase = present.Landing.Phase;
        if (phase == LandingPhase.Landed && _lastSeenLandingPhase != LandingPhase.Landed)
        {
            // Касание больше не меняет картинку (3D-площадка на экране ещё с входа в атмосферу),
            // поэтому затемняющая шторка в этот момент не нужна.
            if (_surfaceWorld is not null && _surfaceLayout is not null)
            {
                foreach (SurfacePointOfInterest point in _surfaceLayout.Points)
                {
                    _surfaceWorld.SetPoiCollected(point.Id, _surfacePresence.Exploration.IsCollected(point.Id));
                }

                foreach (SurfaceFeature feature in _surfaceLayout.Features)
                {
                    _surfaceWorld.SetFeatureStatus(feature.Id, _surfaceFeatures.StatusOf(feature.Id));
                }
            }
        }

        if (_lastSeenLandingPhase == LandingPhase.None && phase == LandingPhase.Descent)
        {
            // Маска уже собранных точек придёт из симуляции при касании.
            _visibleCollectedMask = 0;
            _surfacePresence.ResetExploration();
            _surfaceFeatures.Reset();
            _surfaceWorld?.ShowAllPoints();
        }

        if (_surfaceWalking && phase != LandingPhase.Landed)
        {
            ExitSurfaceWalk();
        }

        // Участок готов уже в начале захода — стык «полёт ↔ площадка» не строит мир на кадре.
        PrebuildLandingSurface(present.Landing);
        SyncLandingFlightLight(present, delta);
        _lastSeenLandingPhase = phase;
        UpdateSkyEvents(present);
        // Phase 1B: ручной полёт в атмосфере ведётся чистым ядром (если включён флагом).
        UpdateAtmosphericFlight(present, delta);
    }

    /// <summary>
    /// Согласует освещение 3D-мира полёта на заходе, поверхности и выходе на орбиту с солнцем
    /// площадки (<see cref="LandingSurfaceLook.SunLightColor"/>/<see cref="LandingSurfaceLook.SunLightEnergy"/>):
    /// сфера планеты в полосе P освещена тем же солнцем, что и 3D-площадка, и не выглядит «другой
    /// планетой» (например, ледяной мир под оранжевым светом M-карлика).
    /// </summary>
    /// <remarks>
    /// Возврат к свету звезды — плавный (<see cref="LandingTransitionPolicy.SunBlendSeconds"/>, шаг
    /// <see cref="LandingTransitionPolicy.Step"/>), а не кадром «щёлк» после выхода на орбиту:
    /// раньше в момент <see cref="LandingPhase.None"/> цвет/энергия солнца и uniform
    /// <c>light_color</c> материала планеты менялись мгновенно, и орбита выглядела «другим светом».
    /// </remarks>
    /// <param name="present">Презентационный снимок текущего кадра.</param>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void SyncLandingFlightLight(SimulationSnapshot present, double delta)
    {
        if (_sunLight is null)
        {
            return;
        }

        LandingSnapshot landing = present.Landing;
        if (landing.Phase is LandingPhase.Descent or LandingPhase.Takeoff or LandingPhase.Landed
            && landing.BodyIndex >= 0 && landing.BodyIndex < _model.BodyCount)
        {
            LandingVisualIdentity? visual = ResolveLandingVisual(landing);
            if (visual is not null)
            {
                _landingSunLightColor = PlanetVisuals.ToColor(visual.Look.SunLightColor);
                _landingSunLightEnergy = visual.Look.SunLightEnergy;
                if (landing.BodyIndex < _planetMaterials.Count)
                {
                    _flightPlanetMaterialIndex = landing.BodyIndex;
                }
            }
        }

        LandingTransitionFrame frame = LandingTransitionPolicy.Evaluate(landing);
        _landingLightBlend = LandingTransitionPolicy.Step(
            _landingLightBlend,
            frame.SunBlend01,
            delta,
            LandingTransitionPolicy.SunBlendSeconds);
        float blend = (float)_landingLightBlend;
        (Color starColor, float starEnergy) = PlanetVisuals.Star(_model.System.Star);
        _sunLight.LightColor = starColor.Lerp(_landingSunLightColor, blend);
        _sunLight.LightEnergy = Mathf.Lerp(starEnergy, _landingSunLightEnergy, blend);

        // Самосветящиеся шейдеры сферы (earthlike_ocean, barren_planet и др.) берут цвет солнца
        // из uniform light_color, поэтому его тоже ведём тем же плавным блендом.
        if (_flightPlanetMaterialIndex >= 0 && _flightPlanetMaterialIndex < _planetMaterials.Count)
        {
            _planetMaterials[_flightPlanetMaterialIndex].SetShaderParameter(
                "light_color",
                starColor.Lightened(0.2f).Lerp(_landingSunLightColor, blend));
            if (blend <= 1e-4)
            {
                _flightPlanetMaterialIndex = -1;
            }
        }
    }

    /// <summary>
    /// Паспорт визуала текущей посадки для сцены полёта: сначала берётся уже построенная площадка
    /// (<see cref="_surfaceVisual"/>), затем кэш прошлого захода, иначе паспорт строится заново тем
    /// же детерминированным способом (палитра/сид/сторона дня).
    /// </summary>
    /// <param name="landing">Снимок посадки.</param>
    private LandingVisualIdentity? ResolveLandingVisual(LandingSnapshot landing)
    {
        if (landing.BodyIndex < 0 || landing.BodyIndex >= _model.BodyCount)
        {
            return null;
        }

        SystemBody body = _model.Body(landing.BodyIndex);
        if (IsSameLandingVisual(_surfaceVisual))
        {
            return _surfaceVisual;
        }

        if (IsSameLandingVisual(_landingFlightVisual))
        {
            return _landingFlightVisual;
        }

        double simTime = _lastPresentSnapshot?.SimTime ?? LatestSnapshot?.SimTime ?? _currSnapshot?.SimTime ?? 0.0;
        Vector3D bodyPosition = _model.BodyPosition(landing.BodyIndex, simTime);
        SurfaceAnchor anchor = SurfaceAnchor.Create(landing.BodyIndex, body, bodyPosition, landing);
        Vector3D worldToSun = bodyPosition.Length > 1e-12 ? bodyPosition * -1.0 : new Vector3D(0.0, 0.0, 1.0);
        LandingVisualIdentity created = LandingVisualIdentity.Create(body.Planet, landing, worldToSun, anchor);
        _landingFlightVisual = created;
        return created;

        bool IsSameLandingVisual(LandingVisualIdentity? visual)
            => visual is not null
                && visual.BodyIndex == landing.BodyIndex
                && visual.SiteSeed == landing.SiteSeed
                && visual.Type == body.Planet.Type;
    }

    /// <summary>Вход в прогулку по поверхности из кокпита (клавиша E / контекстная кнопка геймпада).</summary>
    private void EnterSurfaceWalk()
    {
        if (_surfaceWalking || _leaving || _pauseOpen || _photoOpen || _summaryOpen || _dockedHubOpen
            || _netDisconnected || AnyModalOpen())
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot ?? _currSnapshot;
        if (latest is null || latest.Destroyed || latest.Landing.Phase != LandingPhase.Landed)
        {
            return;
        }

        if (!EnsureSurfaceWorld(latest.Landing, buildIfMissing: true)
            || _surfaceLayout is null || _surfaceWorld is null || _surfaceHud is null)
        {
            return;
        }

        if (!_surfacePresence.EnterWalk(_surfaceLayout))
        {
            return;
        }

        _flightInputSuppressed = false;
        ReleaseFlightControls();
        TouchControlsHost.ReportSurfaceWalking(true);
        _surfaceLookDelta = Vector2.Zero;
        _surfaceFootsteps.Reset();
        _surfaceStealth.Reset();
        _surfaceStamina.Reset();
        _surfaceCamera.SnapToMode();
        _surfaceFallSpeed = 0.0;
        _surfaceBreathTimer = 0.0;
        _surfaceSneaking = false;
        _surfaceGround = SurfaceGroundKind.Stone;
        _surfaceWorld.StopSurfaceAudio();
        _surfaceToast = "Вы вышли из корабля. "
            + SurfaceHudFormatter.Prompt("у люка — вернуться", InputAction.UiInteract, Controls.HintDevice, Controls.AsciiFallback)
            + " · " + SurfaceHudFormatter.Prompt("вид", InputAction.SurfaceView, Controls.HintDevice, Controls.AsciiFallback)
            + " · " + SurfaceHudFormatter.Prompt("покачивание", InputAction.SurfaceHeadBob, Controls.HintDevice, Controls.AsciiFallback);
        if (_surfaceVisual is { } walkVisual && LandingAtmosphereHud.IsDangerous(walkVisual.Atmosphere))
        {
            _surfaceToast += " " + LandingAtmosphereHud.ShortWarning(walkVisual.Atmosphere);
        }
        _surfaceToastTimer = SurfaceToastSeconds;
        _surfaceWorld.ResetWalkCamera();
        foreach (SurfacePointOfInterest point in _surfaceLayout.Points)
        {
            _surfaceWorld.SetPoiCollected(point.Id, _surfacePresence.Exploration.IsCollected(point.Id));
        }

        foreach (SurfaceFeature feature in _surfaceLayout.Features)
        {
            _surfaceWorld.SetFeatureStatus(feature.Id, _surfaceFeatures.StatusOf(feature.Id));
        }

        _surfaceWorld.SetPlayerVisible(true);
        _surfaceWorld.Advance(latest.SimTime, 0.0);
        if (_flightEnvironment is not null
            && _surfaceWorld.Environment is not null
            && !ReferenceEquals(_flightEnvironment.Environment, _surfaceWorld.Environment))
        {
            _flightEnvironment.Environment = _surfaceWorld.Environment;
        }

        _camera.Current = true;
        _hud.Visible = false;
        _status.Visible = false;
        _targetInfo.Visible = false;
        _help.Visible = false;
        _systemsHud.Visible = false;
        _warpEffects.Visible = false;
        _runHud.HudVisible = false;
        if (_curiosityOverlay is not null)
        {
            _curiosityOverlay.Visible = false;
        }

        if (_landingHud is not null)
        {
            _landingHud.Visible = false;
            _landingHud.QueueRedraw();
        }

        _landingOverlay.HideOverlay();
        _surfaceHud.Active = true;
        _surfaceHud.QueueRedraw();
        Log.Info("SystemFlightView", $"Выход на поверхность: тело {latest.Landing.BodyIndex}, площадка {latest.Landing.SiteSeed}.");
    }

    /// <summary>Возврат в кокпит на поверхности: закрывает прогулку и восстанавливает полётный HUD.</summary>
    private void ExitSurfaceWalk()
    {
        CloseOutsidePhoto(playSound: false);
        if (!_surfacePresence.ExitWalk())
        {
            return;
        }

        _surfaceLookDelta = Vector2.Zero;
        _lastWalkInput = default;
        _lastHazardWarning = SurfaceHazardWarning.None;
        _surfaceToast = string.Empty;
        _surfaceToastTimer = 0.0;
        _surfaceSneaking = false;
        TouchControlsHost.ReportSurfaceWalking(false);
        _surfaceWorld?.SetPlayerVisible(false);
        _surfaceWorld?.StopSurfaceAudio();
        if (_surfaceHud is not null)
        {
            _surfaceHud.Active = false;
            _surfaceHud.QueueRedraw();
        }

        if (_landingHud is not null)
        {
            _landingHud.Visible = false;
        }

        _hud.Visible = true;
        _status.Visible = true;
        _targetInfo.Visible = true;
        _help.Visible = true;
        _systemsHud.Visible = true;
        _warpEffects.Visible = true;
        if (_curiosityOverlay is not null)
        {
            _curiosityOverlay.Visible = false;
        }

        Log.Info("SystemFlightView", "Возврат в кокпит с поверхности планеты.");
    }

    /// <summary>Обработка ввода в прогулке: взаимодействие (E/A), прыжок, подсказка про взлёт.</summary>
    /// <param name="latest">Последний целый снимок мира.</param>
    private void HandleSurfaceCommands(SimulationSnapshot? latest)
    {
        if (latest is null || latest.Destroyed || latest.Landing.Phase != LandingPhase.Landed || _surfaceLayout is null)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.SurfaceView))
        {
            ToggleSurfaceView();
        }

        if (Controls.PressedOnce(InputAction.SurfaceHeadBob))
        {
            _surfaceCamera.HeadBobEnabled = !_surfaceCamera.HeadBobEnabled;
            _surfaceToast = _surfaceCamera.HeadBobEnabled
                ? "Покачивание камеры включено."
                : "Покачивание камеры выключено.";
            _surfaceToastTimer = 2.0;
        }

        if (Controls.PressedOnce(InputAction.FlightLand))
        {
            _surfaceToast = "Сначала вернитесь в корабль: "
                + SurfaceHudFormatter.Prompt("Сесть в корабль", InputAction.UiInteract, Controls.HintDevice, Controls.AsciiFallback);
            _surfaceToastTimer = 2.5;
        }

        if (Controls.PressedOnce(InputAction.UiInteract))
        {
            SurfaceInteractTarget? target = FindSurfaceTarget(latest.Expedition);
            if (target is { } interactTarget)
            {
                HandleSurfaceInteract(interactTarget);
                return;
            }

            if (Controls.LastDevice != InputDeviceKind.KeyboardMouse)
            {
                // На геймпаде A вне зоны взаимодействия — прыжок (как в хабе станции).
                _surfacePresence.QueueJump();
            }
        }

        if (Controls.PressedOnce(InputAction.Jump))
        {
            _surfacePresence.QueueJump();
        }
    }

    /// <summary>Переключает вид прогулки между первым и третьим лицом и сообщает об этом в HUD.</summary>
    private void ToggleSurfaceView()
    {
        _surfaceCamera.ToggleView();
        bool firstPerson = _surfaceCamera.Mode == SurfaceViewMode.FirstPerson;
        _surfaceToast = (firstPerson ? "Вид: первое лицо" : "Вид: третье лицо")
            + " · " + SurfaceHudFormatter.Prompt(
                firstPerson ? "третье лицо" : "первое лицо",
                InputAction.SurfaceView,
                Controls.HintDevice,
                Controls.AsciiFallback);
        _surfaceToastTimer = 2.0;
        Controls.Vibrate(0.12f, 0.06f, 0.06f);
        Log.Info("SystemFlightView", $"Вид прогулки переключён: {_surfaceCamera.Mode}.");
    }

    /// <summary>Применяет взаимодействие с кораблём или точкой участка и показывает уведомление.</summary>
    /// <param name="target">Выбранная цель.</param>
    private void HandleSurfaceInteract(SurfaceInteractTarget target)
    {
        if (_surfaceLayout is null)
        {
            return;
        }

        if (target.Kind == SurfaceInteractKind.Ship)
        {
            SendExpeditionAction(ExpeditionAction.BoardShip);
            return;
        }

        if (target.Kind == SurfaceInteractKind.Feature)
        {
            HandleSurfaceFeature(target.Id);
            return;
        }

        if (target.Collectible)
        {
            SendExpeditionAction(ExpeditionAction.Collect, SurfacePointIndex(target.Id));
            return;
        }

        SurfaceInteractResult result = _surfacePresence.Interact(_surfaceLayout, target);
        _surfaceToast = result.Message;
        _surfaceToastTimer = SurfaceToastSeconds;
        AudioDirector.PlayUi(UiCue.MapPing, -4f);
        Controls.Vibrate(0.15f, 0.10f, 0.08f);
    }

    /// <summary>
    /// Осматривает руину или вступает в контакт с поселением: локальный статус, реплики,
    /// журнал находок и тост. Снимок мира не меняется.
    /// </summary>
    /// <param name="featureId">Идентификатор крупного объекта.</param>
    private void HandleSurfaceFeature(string featureId)
    {
        if (_surfaceLayout is null)
        {
            return;
        }

        SurfaceFeature? feature = null;
        for (int i = 0; i < _surfaceLayout.Features.Count; i++)
        {
            if (_surfaceLayout.Features[i].Id == featureId)
            {
                feature = _surfaceLayout.Features[i];
                break;
            }
        }

        if (feature is null)
        {
            return;
        }

        SurfaceFeatureInteraction result = _surfaceFeatures.Interact(feature);
        _surfaceWorld?.SetFeatureStatus(feature.Id, _surfaceFeatures.StatusOf(feature.Id));
        _surfaceToast = result.Message;
        _surfaceToastTimer = SurfaceToastSeconds;
        AudioDirector.PlayUi(
            result.FirstVisit || result.LootedNow ? UiCue.Confirm : UiCue.MapPing,
            -4f);
        Controls.Vibrate(0.15f, 0.10f, 0.08f);
        Log.Info(
            "SystemFlightView",
            $"Объект {feature.TypeId} «{feature.Title}»: статус {_surfaceFeatures.StatusOf(feature.Id)}, репутация {_surfaceFeatures.ReputationPermille}‰.");
    }

    /// <summary>Добавляет движение мыши в накопленный обзор прогулки (вместо импульса полёта).</summary>
    /// <param name="relative">Относительное смещение мыши в пикселях.</param>
    private void AccumulateSurfaceLook(Vector2 relative)
    {
        _surfaceLookDelta += relative;
    }

    /// <summary>Полный кадр прогулки: обзор, движение/прыжок, мир, камера от третьего лица и HUD.</summary>
    /// <param name="present">Презентационный снимок.</param>
    /// <param name="currentSnapshot">Последний целый снимок (для таймера смены).</param>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void UpdateSurfaceWalking(SimulationSnapshot present, SimulationSnapshot currentSnapshot, double delta)
    {
        if (_surfaceLayout is null || _surfaceWorld is null || _surfaceHud is null)
        {
            ExitSurfaceWalk();
            return;
        }

        float dt = (float)Math.Min(Math.Max(delta, 0.0), 0.05);
        bool blocked = _pauseOpen || _summaryOpen || AnyModalOpen() || _photoOpen || _outsidePhotoOpen
            || _onboardingExpanded || !Controls.AppFocused;
        ControlsSettings settings = Controls.Settings;
        float sensitivity = SurfaceMouseSensitivity * settings.LookSensitivity;
        if (_surfaceLookDelta != Vector2.Zero)
        {
            if (!blocked)
            {
                double yawDelta = -_surfaceLookDelta.X * sensitivity;
                float pitchDelta = _surfaceLookDelta.Y * sensitivity * (settings.InvertLookY ? -1f : 1f);
                _surfacePresence.ApplyLook(yawDelta, pitchDelta);
            }

            _surfaceLookDelta = Vector2.Zero;
        }

        if (!blocked)
        {
            float lookX = Controls.Axis(InputAction.LookLeft, InputAction.LookRight);
            float lookUp = Controls.Axis(InputAction.LookDown, InputAction.LookUp);
            StationLook padLook = FlightInputMath.StationLook(
                lookX,
                lookUp,
                settings.LookSensitivity,
                settings.InvertLookY,
                SurfaceGamepadLookRate);
            _surfacePresence.ApplyLook(-padLook.YawRate * dt, -padLook.PitchRate * dt);
        }

        float rawX = Controls.Axis(InputAction.MoveLeft, InputAction.MoveRight);
        float rawForward = Controls.Axis(InputAction.MoveBack, InputAction.MoveForward);
        StationMove move = FlightInputMath.StationMove(rawX, rawForward, settings);
        // Красться — удержание Ctrl/Down (контекст поверхности): бег и присед взаимоисключающи.
        bool sneaking = !blocked && Controls.IsPressed(InputAction.SurfaceSneak);
        _surfaceSneaking = sneaking;
        // Профиль «Новичок» включает бег-переключатель (правило MovementAssistRules), остальные — удержание.
        AssistProfile sprintProfile = AssistProfiles.Get(OnboardingStore.Current.Profile);
        bool sprintPressed = !blocked && Controls.PressedOnce(InputAction.Sprint);
        _onboardingSprintLatched = MovementAssistRules.UpdateSprintToggle(_onboardingSprintLatched, sprintPressed, sprintProfile);
        bool sprinting = !blocked && !sneaking
            && MovementAssistRules.ResolveSprint(Controls.IsPressed(InputAction.Sprint), _onboardingSprintLatched, sprintProfile);
        if (sprinting)
        {
            _onboardingSprintUsed = true;
        }

        var input = new SurfaceWalkInput(
            blocked ? 0.0 : move.X,
            blocked ? 0.0 : move.Forward,
            _surfacePresence.CameraYaw,
            sprinting,
            !blocked && _surfacePresence.JumpQueued,
            sneaking);
        _surfacePresence.JumpQueued = false;
        SendWalkInput(input);
        WalkerSnapshot walker = present.Expedition.Walker;
        if (_surfaceToastTimer > 0.0)
        {
            _surfaceToastTimer = Math.Max(0.0, _surfaceToastTimer - delta);
        }

        _surfaceAnimClock += delta;
        UpdateSurfaceMotion(walker, delta, blocked);
        _surfaceWorld.Advance(present.SimTime, delta);
        SurfaceCameraPose pose = _surfaceCamera.Pose();
        _surfaceWorld.UpdatePlayer(
            walker.X,
            walker.Y,
            walker.Z,
            walker.FacingYaw,
            walker.HorizontalSpeed,
            walker.Grounded,
            walker.VelocityY,
            delta,
            pose.Crouch01);
        _surfaceWorld.ApplyWalkCamera(
            _camera,
            walker.X,
            walker.Y,
            walker.Z,
            _surfacePresence.CameraYaw,
            _surfacePresence.CameraPitch,
            pose,
            delta);
        if (_flightEnvironment is not null
            && _surfaceWorld.Environment is not null
            && !ReferenceEquals(_flightEnvironment.Environment, _surfaceWorld.Environment))
        {
            _flightEnvironment.Environment = _surfaceWorld.Environment;
        }

        SurfaceInteractTarget? target = FindSurfaceTarget(currentSnapshot.Expedition);
        UpdateSurfaceHud(present, currentSnapshot, target);
        _landingOverlay.HideOverlay();
        UpdateFlightAudio(currentSnapshot, delta);
    }

    /// <summary>
    /// Продвигает камеру, шум/дыхание и звук шагов прогулки от текущей позы колобка: тип грунта,
    /// первое/третье лицо, присед, шаги по поверхности и тяжёлый вдох при усталости.
    /// </summary>
    /// <param name="walker">Поза пилота на участке из снимка.</param>
    /// <param name="delta">Шаг кадра, секунды.</param>
    /// <param name="blocked">Открыто ли модальное окно/пауза (движение и звук стоят).</param>
    private void UpdateSurfaceMotion(WalkerSnapshot walker, double delta, bool blocked)
    {
        if (_surfaceLayout is null || _surfaceWorld is null)
        {
            return;
        }

        float dt = (float)Math.Clamp(delta, 0.0, SurfaceWalker.MaxStepSeconds);
        _surfaceGround = SurfaceGroundModel.KindAt(_surfaceLayout, walker.X, walker.Z);
        if (!walker.Grounded)
        {
            _surfaceFallSpeed = Math.Min(_surfaceFallSpeed, walker.VelocityY);
        }

        _surfaceCamera.Advance(delta, walker.HorizontalSpeed, walker.Grounded, _surfaceSneaking);
        _surfaceStealth.Advance(delta, walker.HorizontalSpeed, walker.Grounded, _surfaceSneaking, _surfaceGround);
        _surfaceStamina.Advance(delta, walker.HorizontalSpeed, walker.Grounded, _surfaceSneaking);

        if (blocked)
        {
            // На паузе/в модальном окне шаги не считаем и не копим дистанцию.
            _surfaceFootsteps.Reset();
            return;
        }

        if (_surfaceFootsteps.Update(
                dt,
                (float)walker.HorizontalSpeed,
                walker.Grounded,
                (float)_surfaceFallSpeed,
                _surfaceSneaking,
                _surfaceGround,
                out SurfaceStepEvent step))
        {
            _surfaceWorld.PlayStep(walker.X, walker.Y, walker.Z, walker.FacingYaw, step);
        }

        if (walker.Grounded)
        {
            _surfaceFallSpeed = 0.0;
        }

        _surfaceBreathTimer -= delta;
        if (_surfaceStamina.IsWinded && _surfaceBreathTimer <= 0.0)
        {
            _surfaceWorld.PlayBreath((float)_surfaceStamina.Breath01);
            _surfaceBreathTimer = _surfaceStamina.BreathIntervalSeconds;
        }
    }

    /// <summary>
    /// Оценивает локальную опасность среды для HUD тем же чистым кодом, что и тик выживания:
    /// базовый профиль по планете/погоде + добавки у лавы/кислоты, модули из рюкзака.
    /// </summary>
    /// <param name="present">Презентационный снимок.</param>
    /// <param name="expedition">Снаряжение и поза пилота.</param>
    private SurfaceHazardState? EvaluateSurfaceHazard(SimulationSnapshot present, ExpeditionSnapshot expedition)
    {
        if (_surfaceLayout is null || !expedition.Outside)
        {
            return null;
        }

        double planetTemperature = present.Landing.BodyIndex >= 0 && present.Landing.BodyIndex < _model.BodyCount
            ? _model.Body(present.Landing.BodyIndex).Planet.TemperatureCelsius
            : 0.0;
        EnvironmentProfile ambient = EnvironmentTable.Resolve(
            _surfacePlanetType,
            planetTemperature,
            present.Landing.SurfaceGravityG,
            present.Landing.SiteSeed,
            present.SimTime);
        SurvivalSnapshot suit = expedition.Survival;
        return SurfaceHazardModel.Evaluate(
            ambient,
            _surfaceLayout,
            expedition.Walker.X,
            expedition.Walker.Z,
            suit.SuitEnergy,
            suit.BodyTemperatureC,
            suit.RadiationDose,
            SurfaceHazardModel.DetectGear(expedition.Personal.Slots));
    }

    /// <summary>
    /// Выдаёт короткое уведомление при первом переходе в новую опасность (ожог, перегрев, радиация,
    /// токсины, холод) и сбрасывает память, когда опасность ушла. Без спама каждый кадр.
    /// </summary>
    /// <param name="hazard">Текущая опасность среды.</param>
    /// <param name="outside">Идёт ли прогулка (на борту предупреждения не нужны).</param>
    private void WarnAboutHazard(in SurfaceHazardState hazard, bool outside)
    {
        if (!outside)
        {
            _lastHazardWarning = SurfaceHazardWarning.None;
            return;
        }

        SurfaceHazardWarning previous = _lastHazardWarning;
        SurfaceHazardWarning current = hazard.Warnings;
        _lastHazardWarning = current;
        SurfaceHazardWarning added = current & ~previous;
        string message = string.Empty;
        if ((added & SurfaceHazardWarning.Burn) != 0)
        {
            message = "ОЖОГ: вы стоите в лаве. Уходите на камень, пока скафандр держит.";
        }
        else if ((added & SurfaceHazardWarning.Overheat) != 0)
        {
            message = "ПЕРЕГРЕВ: скафандр не успевает охлаждаться. Нужен охладитель или тень от лавы.";
        }
        else if ((added & SurfaceHazardWarning.RadiationSickness) != 0)
        {
            message = "ЛУЧЕВАЯ БОЛЕЗНЬ: доза выше порога. Антирад и назад на корабль.";
        }
        else if ((added & SurfaceHazardWarning.Radiation) != 0)
        {
            message = "РАДИАЦИЯ: дозиметр трещит. Доза растёт, защита не помешает.";
        }
        else if ((added & SurfaceHazardWarning.Toxicity) != 0)
        {
            message = "ТОКСИНЫ: без фильтра атмосфера разъедает скафандр.";
        }
        else if ((added & SurfaceHazardWarning.Hot) != 0)
        {
            message = "ЖАРКО: рядом лава. Охлаждение ест энергию скафандра.";
        }
        else if ((added & SurfaceHazardWarning.Hypothermia) != 0)
        {
            message = "ПЕРЕОХЛАЖДЕНИЕ: тело теряет тепло. Обогрев и обратно на корабль.";
        }
        else if ((added & SurfaceHazardWarning.Cold) != 0)
        {
            message = "ХОЛОД: обогрев ест энергию скафандра.";
        }

        if (!string.IsNullOrEmpty(message))
        {
            _surfaceToast = message;
            _surfaceToastTimer = SurfaceToastSeconds;
        }
    }

    /// <summary>
    /// Считает воздействие грозы на пешехода: открытая площадка или кабина у корабля, высота и скорость.
    /// </summary>
    /// <param name="walker">Состояние колобка (позиция/скорость).</param>
    private StormHazardSample EvaluateStormHazard(WalkerSnapshot walker)
    {
        if (_surfaceWorld is null || !_surfaceWorld.StormProfile.IsActive)
        {
            return StormHazardSample.None;
        }

        double distanceToShip = Math.Sqrt((walker.X * walker.X) + (walker.Z * walker.Z));
        StormShelterKind shelter = distanceToShip <= SurfaceStormShipShelterMeters
            ? StormShelterKind.Cockpit
            : StormShelterKind.Exposed;
        var context = new StormHazardContext(
            AltitudeMeters: walker.Y,
            AirspeedMps: walker.HorizontalSpeed,
            Landed: false,
            Shelter: shelter,
            HullShielding01: SurfaceStormHullShielding);
        return _surfaceWorld.SampleStormHazard(context);
    }

    /// <summary>
    /// Показывает уведомление о новой опасности грозы: попадание, сильный ветер или низкая видимость.
    /// Повтор одного и того же предупреждения не спамит экран.
    /// </summary>
    /// <param name="hazard">Текущее воздействие грозы.</param>
    private void WarnAboutStorm(in StormHazardSample hazard)
    {
        if (!hazard.IsActive)
        {
            _lastStormWarningLevel = StormWarningLevel.None;
            _lastStormStrikeIndex = -1;
            return;
        }

        string message = StormHazardHud.WarningLine(hazard);
        int strikeIndex = hazard.LastStrike?.Index ?? -1;
        bool newStrike = strikeIndex >= 0 && strikeIndex != _lastStormStrikeIndex;
        bool escalated = hazard.Warning >= StormWarningLevel.Warning && hazard.Warning > _lastStormWarningLevel;
        _lastStormWarningLevel = hazard.Warning;
        if (strikeIndex >= 0)
        {
            _lastStormStrikeIndex = strikeIndex;
        }

        if (string.IsNullOrEmpty(message) || (!newStrike && !escalated))
        {
            return;
        }

        _surfaceToast = message;
        _surfaceToastTimer = SurfaceToastSeconds;
    }

    /// <summary>Обновляет HUD прогулки по поверхности (координаты, таймер смены, находки, промпт, уведомление).</summary>
    /// <param name="present">Презентационный снимок.</param>
    /// <param name="currentSnapshot">Последний целый снимок.</param>
    /// <param name="target">Текущий кандидат взаимодействия (или <see langword="null"/>).</param>
    private void UpdateSurfaceHud(SimulationSnapshot present, SimulationSnapshot currentSnapshot, SurfaceInteractTarget? target)
    {
        if (_surfaceHud is null || _surfaceLayout is null || _surfaceWorld is null)
        {
            return;
        }

        LandingSnapshot landing = present.Landing;
        string planetName = landing.BodyIndex >= 0 && landing.BodyIndex < _model.BodyCount
            ? _model.Body(landing.BodyIndex).Planet.Name
            : "?";
        double temperature = landing.BodyIndex >= 0 && landing.BodyIndex < _model.BodyCount
            ? _model.Body(landing.BodyIndex).Planet.TemperatureCelsius
            : 0.0;
        ExpeditionSnapshot expedition = currentSnapshot.Expedition;
        WalkerSnapshot walker = expedition.Walker;
        SurfaceHazardState? hazard = EvaluateSurfaceHazard(present, expedition);
        _surfaceHud.Expedition = expedition;
        _surfaceHud.Site = _surfaceLayout;
        _surfaceHud.Atmosphere = _surfaceVisual?.Atmosphere;
        _surfaceHud.Hazard = hazard;
        _surfaceHud.Storm = _surfaceWorld.StormState;
        StormHazardSample stormHazard = EvaluateStormHazard(walker);
        _surfaceHud.StormHazard = stormHazard.IsActive ? stormHazard : null;
        WarnAboutStorm(stormHazard);
        _surfaceHud.CameraYaw = _surfacePresence.CameraYaw;
        if (hazard is { } localHazard)
        {
            WarnAboutHazard(localHazard, expedition.Outside);
        }
        else
        {
            _lastHazardWarning = SurfaceHazardWarning.None;
        }
        _surfaceHud.PackHint = Controls.HintDevice == InputDeviceKind.KeyboardMouse
            ? "[I] Рюкзак   [1–4] Быстрые слоты"
            : Controls.Prompt(InputAction.FlightSupercruise) + " Рюкзак";
        _surfaceHud.Active = true;
        _surfaceHud.StatusLine = SurfaceHudFormatter.StatusLine(
            planetName,
            landing.SiteLatitudeDeg,
            landing.SiteLongitudeDeg,
            landing.SurfaceGravityG,
            expedition.Environment?.TemperatureC ?? temperature,
            walker.Y,
            walker.HorizontalSpeed);
        _surfaceHud.ShiftLine = currentSnapshot.Run.Status == DarkSpace.Core.Simulation.Run.RunStatus.Active
            ? $"СМЕНА #{currentSnapshot.Run.RunIndex + 1} · {SurfaceHudFormatter.TimeRemaining(currentSnapshot.Run.TimeRemainingSeconds)}"
            : "СМЕНА ЗАВЕРШЕНА";
        _surfaceHud.CollectedLine = SurfaceHudFormatter.Collected(
            _surfacePresence.Exploration.CollectedCount,
            SurfaceInteraction.TotalCollectibles(_surfaceLayout));
        SurfaceFeature? nearestFeature = null;
        double nearestFeatureDistance = double.MaxValue;
        for (int i = 0; i < _surfaceLayout.Features.Count; i++)
        {
            SurfaceFeature feature = _surfaceLayout.Features[i];
            double dx = feature.X - walker.X;
            double dz = feature.Z - walker.Z;
            double distance = (dx * dx) + (dz * dz);
            if (distance < nearestFeatureDistance)
            {
                nearestFeatureDistance = distance;
                nearestFeature = feature;
            }
        }

        _surfaceHud.FeatureLine = nearestFeature is null
            ? string.Empty
            : SurfaceHudFormatter.FeatureLine(
                nearestFeature,
                walker.X,
                walker.Z,
                _surfaceFeatures.StatusOf(nearestFeature.Id));
        _surfaceHud.JournalLine = _surfaceFeatures.LastJournalEntry;
        _surfaceHud.PromptLine = target is { } candidate
            ? SurfaceHudFormatter.Prompt(DescribeTarget(candidate), InputAction.UiInteract, Controls.HintDevice, Controls.AsciiFallback)
            : string.Empty;
        _surfaceHud.HintLine = SurfaceHudFormatter.ControlsHint(Controls.HintDevice, Controls.AsciiFallback);
        _surfaceHud.StealthLine = SurfaceHudFormatter.StealthLine(
            _surfaceCamera.Mode == SurfaceViewMode.FirstPerson,
            _surfaceSneaking,
            _surfaceStealth.AudibleRadiusMeters,
            _surfaceGround);
        _surfaceHud.Sneaking = _surfaceSneaking;
        _surfaceHud.Breath01 = (float)_surfaceStamina.Breath01;
        _surfaceHud.Toast = _surfaceToast;
        _surfaceHud.ToastAlpha = _surfaceToastTimer <= 0.0
            ? 0f
            : Mathf.Clamp((float)(_surfaceToastTimer / 0.6), 0.0f, 1.0f);
        _surfaceHud.PulseTime = (float)_surfaceAnimClock;
        _surfaceHud.QueueRedraw();
    }

    /// <summary>Обновляет посадочный баннер и тексты HUD на снижении/касании/поверхности/взлёте.</summary>
    /// <param name="present">Презентационный снимок.</param>
    /// <param name="latest">Последний целый снимок.</param>
    private LandingHudState? UpdateLandingHud(SimulationSnapshot present, SimulationSnapshot latest)
    {
        LandingSnapshot landing = present.Landing;
        if (landing.Phase == LandingPhase.None || _landingHud is null)
        {
            if (_landingHud is not null)
            {
                _landingHud.State = null;
                _landingHud.Visible = false;
            }

            return null;
        }

        string planetName = landing.BodyIndex >= 0 && landing.BodyIndex < _model.BodyCount
            ? _model.Body(landing.BodyIndex).Planet.Name
            : "?";
        bool canTakeOff = present.Fuel + 1e-9 >= LandingProfile.TakeoffFuelCost;
        LandingHudState state = LandingPresentation.Describe(
            landing,
            planetName,
            present.Fuel,
            _verticalSpeedKmPerSec,
            canTakeOff,
            Controls.HintDevice,
            Controls.AsciiFallback);
        if (_surfaceWorld is not null && _surfaceWorld.StormProfile.IsActive)
        {
            bool landed = landing.Phase == LandingPhase.Landed;
            var stormContext = new StormHazardContext(
                AltitudeMeters: landed ? 0.0 : Math.Max(landing.AltitudeKm * 1000.0, 0.0),
                AirspeedMps: landed ? 0.0 : Math.Abs(_verticalSpeedKmPerSec) * 1000.0,
                Landed: landed,
                Shelter: StormShelterKind.Cockpit,
                HullShielding01: ShipStormHullShielding);
            StormHazardSample storm = _surfaceWorld.SampleStormHazard(stormContext);
            if (storm.IsActive)
            {
                state = state with { StormLine = StormHazardHud.LandingLine(storm, _surfaceWorld.StormProfile) };
            }
        }
        bool show = !_summaryOpen && !_pauseOpen && !_leaving && !_photoOpen && !_surfaceWalking && !_inventoryPanel.IsOpen;
        _landingHud.State = state;
        _landingHud.Visible = show;
        _landingHud.QueueRedraw();
        return state;
    }

    /// <summary>Выход из прогулки/сброс визуала поверхности при завершении смены, разрыве или уходе в меню.</summary>
    private void ResetSurfaceForEnding()
    {
        _inventoryPanel.Close();
        if (_surfaceWalking)
        {
            ExitSurfaceWalk();
        }

        if (_surfaceHud is not null)
        {
            _surfaceHud.Active = false;
            _surfaceHud.QueueRedraw();
        }

        if (_landingHud is not null)
        {
            _landingHud.Visible = false;
        }

        _surfaceWorld?.SetPlayerVisible(false);
        _surfaceWorld?.StopSurfaceAudio();
        ResetSkyEvents();
    }
}
