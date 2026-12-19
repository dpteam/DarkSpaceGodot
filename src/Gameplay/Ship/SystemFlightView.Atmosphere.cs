using System;
using System.Globalization;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Landing;
using DarkSpace.UI.Gameplay.Landing;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Бесшовный мир, Phase 1B: реальный полёт в атмосфере в той же сцене. Пока ядро ведёт заход
// таймлайном (golden не трогаем), представление берёт снижение под управление игрока:
// высота/скорость/нагрев/турбулентность/горизонт/рельеф/LOD идут из чистого
// AtmosphericFlightModel, камера и дымка — из AtmosphericFlightPresentation.
//
// Включается переменной окружения DARKSPACE_ATMO_FLIGHT=1 (по умолчанию выключено, поэтому
// дефолтные кадры, снимок и golden не меняются). Никаких новых сцен, шторок и телепортов:
// сцена поверхности уже на экране — мы лишь ведём её камеру и HUD.
public partial class SystemFlightView
{
    /// <summary>Дальняя плоскость камеры атмосферного полёта, метры (как у захода в SurfaceWorldView).</summary>
    private const float AtmosphericFarPlaneMeters = 3200.0f;

    /// <summary>Длительность плавной передачи камеры кокпиту после закрытия окна 3D-сцены площадки, с.</summary>
    private const double AtmosphericHandoffSeconds = 0.8;

    private AtmosphericFlightModel? _atmoFlight;
    private AtmosphericFlightHud? _atmoHud;
    private AtmosphericFlightPresentationSettings _atmoSettings = AtmosphericFlightPresentationSettings.Default;
    private AtmosphericFlightFrame _atmoFrame;
    private AtmosphericFlightPhase _atmoLastPhase = AtmosphericFlightPhase.Orbital;
    private bool _atmoEnabled;
    private bool _atmoActive;
    private double _atmoBlend01;

    /// <summary>Идёт ли сейчас ручной атмосферный полёт (представление ведут модель и её HUD).</summary>
    private bool AtmosphericFlightVisible => _atmoFlight is not null && _atmoBlend01 < 1.0;

    /// <summary>Создаёт HUD атмосферного полёта и читает флаг включения (вызывается из <c>SetupSurfaceUi</c>).</summary>
    private void SetupAtmosphericFlight()
    {
        _atmoEnabled = ReadAtmosphericFlightFlag();
        _atmoHud = new AtmosphericFlightHud { Name = "AtmosphericFlightHud" };
        _hudFrame.AddChild(_atmoHud);
        _atmoHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (_atmoEnabled)
        {
            Log.Info(
                "SystemFlightView",
                "Phase 1B: ручной полёт в атмосфере включён (DARKSPACE_ATMO_FLIGHT=1); заход и взлёт ведутся моделью.");
        }
    }

    /// <summary>Читает флаг <c>DARKSPACE_ATMO_FLIGHT</c> (1/true/on — включено, иначе выключено).</summary>
    private static bool ReadAtmosphericFlightFlag()
    {
        string? value = System.Environment.GetEnvironmentVariable("DARKSPACE_ATMO_FLIGHT");
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        return !(trimmed == "0"
            || trimmed.Equals("false", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("off", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("no", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Обновляет ручной полёт в атмосфере: включает сессию на входе в заход/взлёт, ведёт модель по
    /// вводу игрока, обновляет HUD и плавно отдаёт камеру кокпиту в конце окна посадки.
    /// </summary>
    /// <param name="present">Презентационный снимок кадра.</param>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void UpdateAtmosphericFlight(SimulationSnapshot present, double delta)
    {
        if (!_atmoEnabled)
        {
            return;
        }

        LandingSnapshot landing = present.Landing;
        // Окно 3D-сцены площадки: с проявления поверхности при входе в атмосферу (Descent 0.25)
        // до выхода на орбиту на взлёте. За его пределами картинка планеты — ещё 3D-мир полёта,
        // и ручная модель не должна подменять камеру.
        bool surfaceWindow = LandingOverlay.ShowsSurfaceWorld(landing.Phase, landing.Progress);
        bool descent = surfaceWindow && landing.Phase == LandingPhase.Descent;
        bool takeoff = surfaceWindow && landing.Phase == LandingPhase.Takeoff;
        if (_atmoFlight is null)
        {
            if (descent || takeoff)
            {
                TryBeginAtmosphericFlight(present);
            }

            return;
        }

        if (!descent && !takeoff)
        {
            // Окно посадки закрылось (касание/выход на орбиту): камера уходит к кокпиту плавно,
            // без кадра-переключения; сама модель остаётся только на время передачи.
            _atmoActive = false;
            _atmoBlend01 = Math.Min(1.0, _atmoBlend01 + (delta / AtmosphericHandoffSeconds));
            if (_atmoHud is not null)
            {
                _atmoHud.Active = false;
                _atmoHud.Refresh();
            }

            if (_atmoBlend01 >= 1.0)
            {
                EndAtmosphericFlight();
            }

            return;
        }

        if (!_atmoActive)
        {
            return;
        }

        // Мышь в заходе не проходит через ApplyTickInput (полётный ввод подавлен), поэтому
        // сглаживание курсора повторяем здесь — иначе в режиме работали бы только клавиши/стик.
        FoldAtmosphericMouse(delta);
        AtmosphericFlightControls controls = ReadAtmosphericControls();
        _atmoFlight.Advance(controls, delta);
        AtmosphericFlightState state = _atmoFlight.State;
        _atmoFrame = AtmosphericFlightPresentation.Evaluate(state, _atmoSettings);
        _atmoBlend01 = 0.0;

        if (_atmoHud is not null)
        {
            _atmoHud.Active = true;
            _atmoHud.Lines = AtmosphericFlightHudFormatter.Create(state);
            _atmoHud.WarningCritical = state.IsDestroyed || state.IsOverheated;
            _atmoHud.Refresh();
        }

        if (state.Phase != _atmoLastPhase)
        {
            AnnounceAtmosphericPhase(state);
            _atmoLastPhase = state.Phase;
        }
    }

    /// <summary>Создаёт сессию атмосферного полёта из снимка посадки (та же планета, площадка и высота).</summary>
    /// <param name="present">Презентационный снимок кадра.</param>
    private void TryBeginAtmosphericFlight(SimulationSnapshot present)
    {
        LandingSnapshot landing = present.Landing;
        if (landing.BodyIndex < 0 || landing.BodyIndex >= _model.BodyCount)
        {
            return;
        }

        SystemBody body = _model.Body(landing.BodyIndex);
        PlanetData planet = body.Planet;
        Vector3D direction = SurfaceGeometry.DirectionFromLatLon(landing.SiteLatitudeDeg, landing.SiteLongitudeDeg);
        double elevationKm = PlanetTerrain.ElevationKm(planet, direction);
        if (!double.IsFinite(elevationKm))
        {
            elevationKm = 0.0;
        }

        var site = new LandingSite(
            landing.SiteLatitudeDeg,
            landing.SiteLongitudeDeg,
            landing.SiteHeadingDeg,
            direction,
            elevationKm,
            landing.SiteSeed,
            landing.SiteKind);
        bool takeoff = landing.Phase == LandingPhase.Takeoff;
        double altitudeKm = takeoff ? 0.002 : Math.Max(0.05, landing.AltitudeKm);
        var setup = new AtmosphericFlightSetup
        {
            Planet = planet,
            Site = site,
            Seed = DeriveAtmosphericSeed(planet.Seed, landing.SiteSeed),
            StartAltitudeKm = altitudeKm,
            StartVerticalSpeedMps = takeoff ? 0.0 : 60.0,
            StartHorizontalSpeedMps = takeoff ? 0.0 : 90.0,
            StartHeadingDeg = landing.SiteHeadingDeg,
        };

        _atmoFlight = new AtmosphericFlightModel(setup);
        _atmoActive = true;
        _atmoBlend01 = 0.0;
        _atmoLastPhase = _atmoFlight.State.Phase;
        _atmoFrame = AtmosphericFlightPresentation.Evaluate(_atmoFlight.State, _atmoSettings);
        Log.Info(
            "SystemFlightView",
            $"Phase 1B: ручной заход — «{planet.Name}», площадка {landing.SiteSeed}, старт {altitudeKm:0.0} км, "
            + $"сид {setup.Seed:X16}, атмосфера «{_atmoFlight.Atmosphere.CompositionCode}».");
    }

    /// <summary>Производный сид турбулентности (не влияет на снимок/golden — только на порывы).</summary>
    private static ulong DeriveAtmosphericSeed(ulong planetSeed, ulong siteSeed)
    {
        ulong mixed = planetSeed ^ (siteSeed * 0x9E3779B97F4A7C15UL);
        mixed ^= mixed >> 29;
        mixed *= 0xBF58476D1CE4E5B9UL;
        mixed ^= mixed >> 32;
        return mixed;
    }

    /// <summary>Сбрасывает сессию атмосферного полёта и прячет её HUD.</summary>
    private void EndAtmosphericFlight()
    {
        _atmoFlight = null;
        _atmoActive = false;
        _atmoBlend01 = 0.0;
        if (_atmoHud is not null)
        {
            _atmoHud.Active = false;
            _atmoHud.Refresh();
        }
    }

    /// <summary>Повторяет сглаживание курсора полёта в заходе (полётный ввод симуляции подавлен).</summary>
    private void FoldAtmosphericMouse(double delta)
    {
        double scale = MouseSensitivity * Controls.Settings.MouseSensitivity;
        _mouseRotation = new Vector3D(
            Math.Clamp(_mouseRotation.X - (_mouseDelta.Y * scale), -1.0, 1.0),
            Math.Clamp(_mouseRotation.Y + (_mouseDelta.X * scale), -1.0, 1.0),
            0.0);
        _mouseDelta = Vector2.Zero;
        _mouseRotation *= Math.Exp(-10.0 * Math.Max(0.0, delta));
        if (_mouseRotation.Length < 0.002)
        {
            _mouseRotation = Vector3D.Zero;
        }
    }

    /// <summary>Читает органы управления атмосферным полётом (тангаж/рыскание/крен/тяга/щитки).</summary>
    private AtmosphericFlightControls ReadAtmosphericControls()
    {
        Vector3D rotation = ReadRotation();
        double throttle = Controls.Strength(InputAction.FlightThrustForward);
        double brake = Controls.Strength(InputAction.FlightThrustBack);
        return new AtmosphericFlightControls(rotation.X, rotation.Y, rotation.Z, throttle, brake).Clamped();
    }

    /// <summary>Сообщает игроку о смене фазы атмосферного полёта (касание, разрушение, второй круг).</summary>
    private void AnnounceAtmosphericPhase(in AtmosphericFlightState state)
    {
        switch (state.Phase)
        {
            case AtmosphericFlightPhase.Landed:
                ShowMessage("КАСАНИЕ: " + Math.Max(0.0, state.TouchdownSpeedMps).ToString("0", CultureInfo.InvariantCulture)
                    + " М/С · ПЛОЩАДКА " + state.DistanceToSiteKm.ToString("0.00", CultureInfo.InvariantCulture) + " КМ");
                break;
            case AtmosphericFlightPhase.Crashed:
                ShowMessage("КОРПУС РАЗРУШЕН: " + (state.IsDestroyed ? "ПЕРЕГРУЗКА ИЛИ УДАР" : "ПРЕДЕЛ"));
                break;
            case AtmosphericFlightPhase.GoAround:
                ShowMessage("ВТОРОЙ КРУГ: НАБОР " + state.GoAroundTargetKm.ToString("0.0", CultureInfo.InvariantCulture) + " КМ");
                break;
            case AtmosphericFlightPhase.Flare:
                ShowMessage("ВЫРАВНИВАНИЕ: ГАСИ СНИЖЕНИЕ");
                break;
            case AtmosphericFlightPhase.Touchdown:
                ShowMessage("КАСАНИЕ: ТОРМОЗИ");
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Ставит камеру по кадру атмосферного полёта: позиция/взгляд/крен/FOV из чистой модели,
    /// тряска от турбулентности и плавная передача кокпиту в конце окна посадки.
    /// </summary>
    /// <param name="camera">Камера полёта.</param>
    private void ApplyAtmosphericFlightCamera(Camera3D camera)
    {
        LandingCameraPose pose = _atmoFrame.Camera;
        double shake = _atmoFrame.ShakeMeters;
        var position = new Vector3(
            (float)(pose.Position.X + (_atmoFrame.ShakeRight * shake)),
            (float)(pose.Position.Y + (_atmoFrame.ShakeUp * shake)),
            (float)pose.Position.Z);
        Vector3 forward = new((float)pose.Forward.X, (float)pose.Forward.Y, (float)pose.Forward.Z);
        forward = forward.LengthSquared() > 1e-8f ? forward.Normalized() : new Vector3(0.0f, 0.0f, -1.0f);
        float roll = (float)_atmoFrame.RollRadians
            + (float)(_atmoFrame.ShakeRight * _atmoFrame.ShakeRadians);
        Basis basis = Basis.LookingAt(forward, Vector3.Up).Rotated(forward, roll);
        float near = 0.25f;
        float fov = (float)pose.Fov;
        float far = AtmosphericFarPlaneMeters;

        if (_atmoBlend01 > 0.0)
        {
            // Конец окна: плавно к позе кокпита у площадки, без кадра-переключения.
            LandingCameraPose cockpit = LandingCameraRig.Cockpit;
            var cockpitPosition = new Vector3(
                (float)cockpit.Position.X,
                (float)cockpit.Position.Y,
                (float)cockpit.Position.Z);
            Vector3 cockpitForward = new((float)cockpit.Forward.X, (float)cockpit.Forward.Y, (float)cockpit.Forward.Z);
            Basis cockpitBasis = Basis.LookingAt(cockpitForward, Vector3.Up);
            float t = (float)(_atmoBlend01 * _atmoBlend01 * (3.0 - (2.0 * _atmoBlend01)));
            position = position.Lerp(cockpitPosition, t);
            Quaternion start = basis.GetRotationQuaternion();
            Quaternion target = cockpitBasis.GetRotationQuaternion();
            basis = new Basis(start.Slerp(target, t));
            fov = Mathf.Lerp(fov, (float)cockpit.Fov, t);
        }

        camera.GlobalTransform = new Transform3D(basis, position);
        camera.Fov = fov;
        camera.Near = near;
        camera.Far = far;
    }
}



