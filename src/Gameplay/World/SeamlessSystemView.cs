using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.World;

/// <summary>
/// Устаревшие быстрые уровни качества демо (клавиши 1/2/3 и <c>--quality=0..2</c>).
/// Сейчас это псевдонимы пресетов <see cref="WorldQualityPreset"/>: <c>LowSpec → Potato PC</c>,
/// <c>Normal → Гадалка</c> (эталон прежнего Normal), <c>High → High School</c>.
/// </summary>
public enum SeamlessQuality
{
    /// <summary>Щадящий режим: пресет Potato PC (бывший LowSpec, клавиша 1).</summary>
    LowSpec = 0,

    /// <summary>Обычное качество: пресет Гадалка (клавиша 2).</summary>
    Normal = 1,

    /// <summary>Высокое качество: пресет High School (клавиша 3).</summary>
    High = 2,
}

/// <summary>
/// Прототип единой бесшовной 3D-сцены звёздной системы: звезда, планеты, станция, корабль
/// «Утренняя Звезда», атмосфера и низкополигональный рельеф живут в одном <see cref="Node3D"/>-мире.
/// </summary>
/// <remarks>
/// <para>
/// <b>Бесшовность.</b> Все объекты хранятся в инерциальных координатах AU в <see cref="double"/>
/// (<see cref="Vector3D"/>, <see cref="StarSystemModel"/>). Каждый кадр мир пересчитывается
/// относительно камеры (floating origin) с непрерывным масштабом рендера
/// <c>unitsPerAu = AuKm^w</c>, где <c>w∈[0,1]</c> плавно растёт при приближении к планете/станции.
/// Никаких смен сцен, чёрных шторок и CanvasLayer-оверлеев: меняются только масштаб, плоскости
/// отсечения, LOD сферы и плавные юниформы шейдеров.
/// </para>
/// <para>
/// <b>Управление.</b> <c>Tab</c> — ручной режим (WASD/QE + мышь, ЛКМ захватывает мышь, Shift — ускорение),
/// <c>Space</c> — пауза автодемо, <c>R</c> — перезапуск демо, <c>1/2/3</c> — быстрые пресеты качества
/// (Potato PC / Гадалка / High School), <c>4/5</c> — следующий/предыдущий пресет качества мира
/// (<see cref="WorldQualityPreset"/>), <c>P</c> — вывод текущего плана в журнал. Автодемо по умолчанию
/// циклично проходит орбиту → пролёт станции → атмосферу → посадку → поверхность → взлёт → возврат на орбиту.
/// </para>
/// <para>
/// <b>Качество.</b> Параметры сцены (масштаб рендера, лимит FPS, тени, звёзды/пыль, октавы и сегменты
/// сфер/атмосферы/террейна, дальность и лимит объектов, бюджеты генерации/ОЗУ, энергосбережение)
/// выводятся из <see cref="SettingsStore.Current"/> через <see cref="QualityRenderPlan"/>; без
/// <c>user://settings.json</c> действует авто-пресет (<see cref="WorldQualityPreset.HighSchool"/> на ПК,
/// <see cref="WorldQualityPreset.IlyaAnbernic"/> при <c>PlatformProfile.LowSpec</c>).
/// </para>
/// <para>
/// <b>Запуск.</b> <c>Godot --path . --rendering-method gl_compatibility res://src/Gameplay/World/SeamlessSystemView.tscn</c>.
/// Для детерминированных кадров: <c>-- --capture-dir=zz_shots --capture=orbit:2.6,entry:20.5,...</c>,
/// выбор пресета: <c>-- --preset=potato|anbernic|easy|gadalka|high|steamdeck|dpt|auto|&lt;0..7&gt;</c>.
/// </para>
/// </remarks>
public partial class SeamlessSystemView : Node3D
{
    private const double MaxDepthRatio = 250000.0;
    private const double FarMinRender = 200.0;
    private const float CameraFov = 76.0f;
    private const double FixedEpochSeconds = 40.0;
    private const double NearMinRender = 1e-4;
    private const double NearMaxRender = 50.0;
    private const double ShowcaseShipLiftKm = 0.0008;
    private const double MaxPatchAltitudeFactor = 2.0;

    private const string PlanetShaderPath = "res://assets/shaders/seamless_planet.gdshader";
    private const string AtmosphereShaderPath = "res://assets/shaders/seamless_atmosphere.gdshader";
    private const string SkyShaderPath = "res://assets/shaders/seamless_sky.gdshader";
    private const string TerrainShaderPath = "res://assets/shaders/seamless_terrain.gdshader";
    private const string MarkerShaderPath = "res://assets/shaders/seamless_marker.gdshader";
    private const string LineShaderPath = "res://assets/shaders/seamless_line.gdshader";
    private const string StarSurfaceShaderPath = "res://assets/shaders/star_surface.gdshader";
    private const string StarCoronaShaderPath = "res://assets/shaders/star_corona.gdshader";

    private sealed class PlanetNode
    {
        public int Index;
        public PlanetType Type;
        public PlanetVisuals.Palette Palette;
        public MeshInstance3D Sphere = null!;
        public ShaderMaterial Surface = null!;
        public MeshInstance3D Atmosphere = null!;
        public ShaderMaterial AtmosphereMaterial = null!;
        public float AtmoBase;
        /// <summary>Множитель силы ореола от состава атмосферы (выводится один раз при сборке).</summary>
        public float AtmoRimFactor = 1.0f;
        public MeshInstance3D Marker = null!;
        public ShaderMaterial MarkerMaterial = null!;
        public Color MarkerColor;
        public int CurrentLod = -1;
    }

    private readonly List<PlanetNode> _planets = new();
    private readonly List<Vector3D[]> _orbitPaths = new();
    private readonly List<Color> _orbitColors = new();
    private readonly List<(string Name, double Time)> _captures = new();

    private StarSystemModel _model = null!;
    private ulong _worldSeed;
    private int _systemIndex;
    private int _targetBody = -1;
    private PlanetVisuals.Palette _targetPalette;
    private SeamlessTerrain? _terrain;
    private SeamlessAutopilotGeometry _geometry = null!;
    private SeamlessAutopilot _autopilot = null!;
    private int _targetBodyIndex = -1;
    private double _patchRadiusKm = 110.0;
    private Color _starColor;
    private float _starEnergy;

    private WorldEnvironment _worldEnvironment = null!;
    private ShaderMaterial _skyMaterial = null!;
    private Camera3D _camera = null!;
    private DirectionalLight3D _sunLight = null!;
    private DirectionalLight3D _fillLight = null!;
    private MeshInstance3D _starNode = null!;
    private MeshInstance3D _starGlare = null!;
    private ShaderMaterial _starGlareMaterial = null!;
    private ImmediateMesh _orbitMesh = null!;
    private MeshInstance3D _orbitNode = null!;
    private ShaderMaterial _orbitMaterial = null!;
    private Node3D? _stationNode;
    private MeshInstance3D? _stationRing;
    private Basis _stationRingBase = Basis.Identity;
    private MeshInstance3D? _stationMarker;
    private ShaderMaterial? _stationMarkerMaterial;
    private Node3D? _terrainAnchor;
    private MeshInstance3D? _terrainNode;
    private ShaderMaterial? _terrainMaterial;
    private Node3D? _padNode;
    private Node3D? _shipRig;
    private DockedShipModel? _shipModel;

    private QuadMesh _markerQuad = null!;
    private SphereMesh[] _lodMeshes = new SphereMesh[3];
    private SphereMesh _atmosphereMesh = null!;
    private Shader _planetShader = null!;
    private Shader _atmosphereShader = null!;
    private Shader _skyShader = null!;
    private Shader _terrainShader = null!;
    private Shader _markerShader = null!;
    private Shader _lineShader = null!;

    private SeamlessQuality _quality = SeamlessQuality.Normal;
    private bool _qualityParsed;
    private WorldQualityPreset? _requestedPreset;
    private SeamlessRenderSettings _basePlan = QualityRenderPlan.Default;
    private SeamlessRenderSettings _plan = QualityRenderPlan.Default;
    private SeamlessGenerationQueue _buildQueue = new();
    private readonly Dictionary<WorldAnchorId, SeamlessBuildJobKind> _buildJobs = new();
    private int _generationFrame;
    private double _generationCredits;
    private int _powerFrame;
    private int _activeBodiesRendered;
    private double _effectivePatchRadiusKm = 110.0;
    private readonly List<MeshInstance3D> _rocks = new();
    private readonly List<MeshInstance3D> _padLights = new();
    private readonly List<MeshInstance3D> _stationBeacons = new();
    private Node3D? _rocksNode;
    private double _demoTime;
    private bool _paused;
    private bool _manualMode;
    private bool _mouseCaptured;
    private bool _manualMoving;
    private double _animTime;
    private double _manualHeat;
    private double _manualYaw;
    private double _manualPitch;
    private Vector3D _manualShipAu;
    private Vector3D _cameraAu;
    private double _unitsPerAu = 1.0;
    private double _unitsPerKm = 1.0;
    private Vector3D[] _bodyPositions = Array.Empty<Vector3D>();
    private double[] _bodyDistances = Array.Empty<double>();
    private int[] _bodyOrder = Array.Empty<int>();
    private bool[] _bodyActiveMask = Array.Empty<bool>();
    private bool _captureMode;
    private bool _selfTest;
    private string _captureDir = string.Empty;
    private string _debugPhase = "—";
    private double _debugAltitudeKm;
    private double _debugDensity;
    private double _debugHeat;
    private double _debugFocusW;
    private int _debugFocus = -1;
    private double _debugNear;
    private double _debugFar;

    /// <inheritdoc />
    public override void _Ready()
    {
        Log.AddSink(new GodotLogSink());
        ParseCommandLine();
        RegisterBuildJobs();
        _basePlan = LoadRequestedPlan();
        _quality = LegacyQualityLabel(_basePlan.Preset);
        _plan = _basePlan;

        BuildModelAndGeometry();
        BuildWorld();
        ApplyPlan(_basePlan, flush: true);
        UpdateWorld(0.0);

        if (_selfTest)
        {
            RunSelfTest();
            return;
        }

        if (_captureMode)
        {
            if (DisplayServer.GetName() == "headless")
            {
                Log.Info("SeamlessSystemView", "Headless: захват кадров пропущен, сцена построена без ошибок.");
                GetTree().Quit(0);
                return;
            }

            RunCaptureSequence();
        }
    }

    private void RunSelfTest()
    {
        int exitCode = 0;
        try
        {
            const double step = 0.25;
            double minW = 1.0;
            double maxW = 0.0;
            Vector3D previous = _autopilot.Evaluate(0.0).CameraPositionAu;
            double maxStepJumpAu = 0.0;
            for (double t = 0.0; t <= SeamlessAutopilot.LoopDuration + 1e-9; t += step)
            {
                _demoTime = t % SeamlessAutopilot.LoopDuration;
                _animTime = _demoTime;
                UpdateWorld(0.0);
                if (!float.IsFinite(_camera.Near) || !float.IsFinite(_camera.Far) || _camera.Near <= 0.0f || _camera.Far <= _camera.Near)
                {
                    throw new InvalidOperationException($"Некорректные плоскости отсечения на t={t:0.00}: near={_camera.Near}, far={_camera.Far}.");
                }

                if (!double.IsFinite(_debugFocusW) || _debugFocusW < -1e-9 || _debugFocusW > 1.0 + 1e-9)
                {
                    throw new InvalidOperationException($"Вес масштаба вне [0,1] на t={t:0.00}: {_debugFocusW}.");
                }

                minW = Math.Min(minW, _debugFocusW);
                maxW = Math.Max(maxW, _debugFocusW);
                Vector3D current = _autopilot.Evaluate(_demoTime).CameraPositionAu;
                maxStepJumpAu = Math.Max(maxStepJumpAu, (current - previous).Length);
                previous = current;
            }

            Vector3D loopStart = _autopilot.Evaluate(0.0).CameraPositionAu;
            Vector3D loopEnd = _autopilot.Evaluate(SeamlessAutopilot.LoopDuration - 1e-6).CameraPositionAu;
            double loopGapAu = (loopEnd - loopStart).Length;

            // Проверка всех пресетов качества мира и ручного режима.
            foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
            {
                ApplyPreset(preset, flush: true);
                _demoTime = 37.0;
                _animTime = _demoTime;
                UpdateWorld(0.0);
                if (_lodMeshes[0] is null || _lodMeshes[1] is null || _lodMeshes[2] is null || _atmosphereMesh is null || _terrainNode?.Mesh is null)
                {
                    throw new InvalidOperationException(
                        $"Пресет {preset}: меши не построены (lod0={_lodMeshes[0] is not null}, lod1={_lodMeshes[1] is not null}, "
                        + $"lod2={_lodMeshes[2] is not null}, atmo={_atmosphereMesh is not null}, terrain={_terrainNode?.Mesh is not null}, queue={_buildQueue.Count}).");
                }
            }

            ApplyPreset(WorldQualityPreset.Auto, flush: true);
            _demoTime = 37.0;
            _animTime = _demoTime;
            UpdateWorld(0.0);

            for (int q = 0; q <= 2; q++)
            {
                ApplyQuality((SeamlessQuality)q);
                _demoTime = 37.0;
                _animTime = _demoTime;
                UpdateWorld(0.0);
            }

            // Потоковая сборка по бюджету (без немедленного flush): очередь обязана сойтись.
            ApplyPlan(QualityRenderPlan.FromPreset(WorldQualityPreset.Gadalka, lowSpec: false), flush: false);
            if (_buildQueue.Count == 0)
            {
                throw new InvalidOperationException("Потоковая очередь сборки пуста сразу после постановки задач.");
            }

            int pumpGuard = 0;
            while (_buildQueue.Count > 0 && pumpGuard++ < 400)
            {
                PumpGeneration(0.25);
            }

            if (_buildQueue.Count != 0)
            {
                throw new InvalidOperationException($"Потоковая очередь сборки не завершилась за {pumpGuard} шагов (осталось {_buildQueue.Count}).");
            }

            ApplyPlan(_basePlan, flush: true);
            _quality = LegacyQualityLabel(_basePlan.Preset);
            ToggleManualMode();
            if (!_manualMode)
            {
                throw new InvalidOperationException("Ручной режим не включился.");
            }

            _manualPitch = 0.25;
            _manualYaw = 1.1;
            UpdateManual(0.016);
            UpdateWorld(0.016);
            if (!float.IsFinite(_camera.Near) || !float.IsFinite(_camera.Far))
            {
                throw new InvalidOperationException("Ручной режим дал нефинитные плоскости отсечения.");
            }

            ToggleManualMode();
            if (_manualMode)
            {
                throw new InvalidOperationException("Ручной режим не выключился.");
            }

            Log.Info(
                "SeamlessSystemView",
                $"SELFTEST OK: шаг {step}с по циклу {SeamlessAutopilot.LoopDuration}с, w∈[{minW:0.000};{maxW:0.000}], "
                + $"max шаг позиции={maxStepJumpAu:0.0000} AU, разрыв цикла={loopGapAu:0.000000} AU; все пресеты качества мира, быстрые уровни 0/1/2 и ручной режим проверены.");
        }
        catch (Exception ex)
        {
            exitCode = 1;
            Log.Error("SeamlessSystemView", $"SELFTEST FAILED: {ex.Message}");
        }

        GetTree().Quit(exitCode);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_captureMode || _autopilot is null)
        {
            return;
        }

        double dt = Math.Min(delta, 0.1);
        if (_manualMode)
        {
            _animTime += dt;
            UpdateManual(dt);
        }
        else
        {
            if (!_paused)
            {
                _demoTime += dt;
                if (_demoTime >= SeamlessAutopilot.LoopDuration)
                {
                    _demoTime -= SeamlessAutopilot.LoopDuration;
                }
            }

            _animTime = _demoTime;
        }

        UpdateWorld(dt);
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (_captureMode)
        {
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            switch (key.Keycode)
            {
                case Key.Key1:
                    ApplyQuality(SeamlessQuality.LowSpec);
                    break;
                case Key.Key2:
                    ApplyQuality(SeamlessQuality.Normal);
                    break;
                case Key.Key3:
                    ApplyQuality(SeamlessQuality.High);
                    break;
                case Key.Key4:
                    ApplyPreset(WorldQualityPresets.NextPreset(_plan.Preset, 1), flush: false);
                    break;
                case Key.Key5:
                    ApplyPreset(WorldQualityPresets.NextPreset(_plan.Preset, -1), flush: false);
                    break;
                case Key.P:
                    Log.Info(
                        "SeamlessSystemView",
                        $"План качества: {_plan.Describe()}; активных тел {_activeBodiesRendered}; в очереди сборки {_buildQueue.Count}.");
                    break;
                case Key.Space:
                    if (!_manualMode)
                    {
                        _paused = !_paused;
                    }

                    break;
                case Key.R:
                    _manualMode = false;
                    _mouseCaptured = false;
                    Input.MouseMode = Input.MouseModeEnum.Visible;
                    _paused = false;
                    _demoTime = 0.0;
                    break;
                case Key.Tab:
                    ToggleManualMode();
                    break;
                case Key.Escape:
                    if (_manualMode && _mouseCaptured)
                    {
                        _mouseCaptured = false;
                        Input.MouseMode = Input.MouseModeEnum.Visible;
                    }

                    break;
            }
        }
        else if (@event is InputEventMouseButton button && button.Pressed)
        {
            if (_manualMode && button.ButtonIndex == MouseButton.Left)
            {
                _mouseCaptured = true;
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
        }
        else if (@event is InputEventMouseMotion motion)
        {
            if (_manualMode && _mouseCaptured)
            {
                Vector2 look = MouseLookMotion.Delta(motion);
                _manualYaw += look.X * 0.003;
                _manualPitch = Math.Clamp(_manualPitch - (look.Y * 0.003), -1.45, 1.45);
            }
        }
    }

    private void ParseCommandLine()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--capture-dir=", StringComparison.Ordinal))
            {
                _captureDir = arg.Substring("--capture-dir=".Length);
            }
            else if (arg.StartsWith("--capture=", StringComparison.Ordinal))
            {
                foreach (string item in arg.Substring("--capture=".Length).Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    int sep = item.IndexOf(':');
                    if (sep <= 0 || sep >= item.Length - 1)
                    {
                        continue;
                    }

                    string name = item.Substring(0, sep).Trim();
                    string timeText = item.Substring(sep + 1).Trim();
                    if (double.TryParse(timeText, NumberStyles.Float, CultureInfo.InvariantCulture, out double time))
                    {
                        _captures.Add((name, time));
                    }
                }
            }
            else if (arg == "--selftest")
            {
                _selfTest = true;
            }
            else if (arg.StartsWith("--quality=", StringComparison.Ordinal))
            {
                string text = arg.Substring("--quality=".Length);
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int q))
                {
                    SeamlessQuality legacy = (SeamlessQuality)Math.Clamp(q, 0, 2);
                    _qualityParsed = true;
                    _requestedPreset = PresetForLegacy(legacy);
                }
            }
            else if (arg.StartsWith("--preset=", StringComparison.Ordinal))
            {
                if (TryParsePreset(arg.Substring("--preset=".Length), out WorldQualityPreset preset))
                {
                    _requestedPreset = preset;
                }
            }
        }

        if (_captures.Count > 0 && string.IsNullOrEmpty(_captureDir))
        {
            _captureDir = "zz_seamless_shots";
        }

        _captureMode = _captures.Count > 0 && !string.IsNullOrEmpty(_captureDir);
    }

    private async void RunCaptureSequence()
    {
        try
        {
            string dir = _captureDir;
            if (!Path.IsPathRooted(dir))
            {
                dir = Path.Combine(ProjectSettings.GlobalizePath("res://"), dir);
            }

            Directory.CreateDirectory(dir);
            _manualMode = false;
            _paused = true;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            foreach ((string name, double time) in _captures)
            {
                _demoTime = time;
                _animTime = time;
                UpdateWorld(0.0);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Image image = GetViewport().GetTexture().GetImage();
                string path = Path.Combine(dir, name + ".png");
                Error error = image.SavePng(path);
                Log.Info(
                    "SeamlessSystemView",
                    $"Кадр «{name}» t={time:0.00}с -> {path} ({image.GetWidth()}x{image.GetHeight()}, {error}); фаза={_debugPhase}, h={_debugAltitudeKm:0.00} км, "
                    + $"d={_debugDensity:0.00}, heat={_debugHeat:0.00}, focus={_debugFocus} w={_debugFocusW:0.000}, near={_debugNear:0.####} far={_debugFar:0.#}; "
                    + $"пресет={_plan.PresetTitle} render={_plan.RenderScalePercent}% fps={_plan.FpsLimit} тени={_plan.Shadows} звёзд={_plan.StarCount}/порог={_plan.StarPresenceThreshold:0.0000} "
                    + $"пыль={_plan.DustAmount:0.00} сфера={_plan.FarSegments}/{_plan.MidSegments}/{_plan.NearSegments} атмо={_plan.AtmosphereSegments} "
                    + $"террейн={_plan.TerrainRings}x{_plan.TerrainSegments} (R={_effectivePatchRadiusKm:0} км) тел={_activeBodiesRendered}/{_planets.Count} камней={_plan.RockCount}.");
            }

            Log.Info("SeamlessSystemView", $"Захват завершён: {_captures.Count} кадров.");
        }
        catch (Exception ex)
        {
            Log.Error("SeamlessSystemView", $"Ошибка захвата кадров: {ex.Message}");
        }

        GetTree().Quit(0);
    }

    private void BuildModelAndGeometry()
    {
        _worldSeed = GameContext.GetOrCreate().WorldSeed;
        GalaxyData galaxy = GameContext.GetOrCreate().GetGalaxy(0);
        _systemIndex = GameContext.FindFirstStationSystemIndex(_worldSeed);
        _model = StarSystemModel.Create(galaxy, _systemIndex);

        int target = -1;
        if (_model.Station is { } station && station.HostBodyIndex >= 0 && station.HostBodyIndex < _model.BodyCount
            && IsLandable(_model.Body(station.HostBodyIndex).Planet.Type))
        {
            target = station.HostBodyIndex;
        }

        if (target < 0)
        {
            for (int i = 0; i < _model.BodyCount; i++)
            {
                if (IsLandable(_model.Body(i).Planet.Type))
                {
                    target = i;
                    break;
                }
            }
        }

        if (target < 0)
        {
            target = 0;
        }

        _targetBody = target;
        _targetBodyIndex = target;
        SystemBody body = _model.Body(target);
        _targetPalette = PlanetVisuals.For(body.Planet.Type);
        double radiusKm = body.Radius * ScaleModelV2.AuKm;
        double atmoTopKm = Math.Clamp(radiusKm * 0.02, 30.0, 600.0);
        _patchRadiusKm = Math.Clamp(radiusKm * 0.0050, 80.0, 140.0);
        _effectivePatchRadiusKm = _patchRadiusKm;

        Vector3D planetPos = _model.BodyPosition(target, FixedEpochSeconds);
        bool hostStation = _model.Station is { } st && st.HostBodyIndex == target;
        Vector3D stationPos = hostStation ? _model.StationPosition(FixedEpochSeconds) : Vector3D.Zero;
        Vector3D stationRel = hostStation ? stationPos - planetPos : Vector3D.Zero;

        // Площадка — на дневной стороне: от подсолнечной точки отступаем на 48° по азимуту от сида.
        Vector3D toStar = (planetPos * -1.0).Normalized();
        SeamlessDeterministic.TangentBasis(toStar, out Vector3D sunEast, out Vector3D sunNorth);
        double azimuth = ((body.Planet.Seed % 360UL) * Math.PI) / 180.0;
        const double tiltFromSubsolar = 48.0 * Math.PI / 180.0;
        Vector3D sunTangentDir = ((sunEast * Math.Cos(azimuth)) + (sunNorth * Math.Sin(azimuth))).Normalized();
        Vector3D preferred = ((toStar * Math.Cos(tiltFromSubsolar)) + (sunTangentDir * Math.Sin(tiltFromSubsolar))).Normalized();
        Vector3D siteDir = PickLandingSite(body, preferred, toStar);
        _terrain = new SeamlessTerrain(body.Planet, body.Radius, siteDir);

        // Курс посадки: 60° от направления на звезду в касательной плоскости (боковой свет).
        Vector3D sunTangent = toStar - (siteDir * Vector3D.Dot(toStar, siteDir));
        if (sunTangent.Length < 1e-6)
        {
            sunTangent = _terrain.East;
        }

        sunTangent = sunTangent.Normalized();
        Vector3D tangentSide = Vector3D.Cross(siteDir, sunTangent).Normalized();
        Vector3D heading = ((sunTangent * 0.5) + (tangentSide * 0.8660254037844386)).Normalized();
        Vector3D sideRight = Vector3D.Cross(heading, siteDir).Normalized();

        // Дуга облёта станции: камера идёт снаружи от станции навстречу планете за станцией.
        Vector3D stationSide = Vector3D.Zero;
        double stationOrbitKm = 0.0;
        if (hostStation && stationRel.Length > 1e-12)
        {
            Vector3D stationDir = stationRel.Normalized();
            SeamlessDeterministic.TangentBasis(stationDir, out Vector3D stEast, out Vector3D stNorth);
            double stationAzimuth = ((body.Planet.Seed % 360UL) * Math.PI) / 180.0;
            stationSide = ((stEast * Math.Cos(stationAzimuth)) + (stNorth * Math.Sin(stationAzimuth))).Normalized();
            stationOrbitKm = stationRel.Length * ScaleModelV2.AuKm;
        }

        double startAltKm = Math.Max(3.0 * radiusKm, 6.0 * atmoTopKm);

        _geometry = new SeamlessAutopilotGeometry
        {
            PlanetCenterAu = planetPos,
            RadiusAu = body.Radius,
            RadiusKm = radiusKm,
            SiteDir = siteDir,
            HeadingDir = heading,
            SideRightDir = sideRight,
            SiteTerrainKm = _terrain.SiteHeightKm,
            SiteSurfaceRadiusAu = _terrain.SiteSurfaceRadiusAu,
            AtmoTopKm = atmoTopKm,
            HasStation = hostStation,
            StationPositionAu = stationPos,
            StationArcRadiusKm = 22.0,
            StationArcHalfAngleRad = 0.35,
            StationSideDir = stationSide,
            StationOrbitKm = stationOrbitKm,
            StartAltitudeKm = startAltKm,
            OverviewPositionAu = new Vector3D(2.2, 2.8, 2.2),
            OverviewTargetAu = new Vector3D(0.12, -0.05, 0.0),
        };
        _autopilot = new SeamlessAutopilot(_geometry);

        double patchMinKm = double.MaxValue;
        double patchMaxKm = double.MinValue;
        const int reliefSamples = 12;
        for (int iy = -reliefSamples; iy <= reliefSamples; iy++)
        {
            for (int ix = -reliefSamples; ix <= reliefSamples; ix++)
            {
                double gx = _patchRadiusKm * ix / reliefSamples;
                double gy = _patchRadiusKm * iy / reliefSamples;
                if ((gx * gx) + (gy * gy) > _patchRadiusKm * _patchRadiusKm)
                {
                    continue;
                }

                Vector3D sampleDir = ((siteDir * _terrain.RadiusKm) + (_terrain.East * gx) + (_terrain.North * gy)).Normalized();
                double hSample = _terrain.HeightKm(sampleDir);
                patchMinKm = Math.Min(patchMinKm, hSample);
                patchMaxKm = Math.Max(patchMaxKm, hSample);
            }
        }

        (Color starColor, float starEnergy) = PlanetVisuals.Star(_model.System.Star);
        _starColor = starColor;
        _starEnergy = starEnergy;

        Log.Info(
            "SeamlessSystemView",
            $"Система {_systemIndex} «{_model.System.Name}», звезда {_model.System.Star}; цель — тело {target} «{body.Planet.Name}» ({body.Planet.Type}, R={radiusKm:0} км); "
            + $"площадка elev={PlanetTerrain.Elevation01(body.Planet, siteDir):0.000} h={_terrain.SiteHeightKm:0.00} км, солнце={Vector3D.Dot(siteDir, toStar):0.00}; "
            + $"рельеф патча {patchMinKm:0.00}..{patchMaxKm:0.00} км; атмосфера до {atmoTopKm:0} км; станция на орбите: {hostStation} ({stationOrbitKm:0} км).");
    }

    private static bool IsLandable(PlanetType type) => type != PlanetType.GasGiant;

    private static Vector3D PickLandingSite(SystemBody body, Vector3D preferred, Vector3D toStar)
    {
        PlanetVisuals.Palette palette = PlanetVisuals.For(body.Planet.Type);
        double minElevation = palette.HasWater ? Math.Max(0.45, palette.SeaLevel + 0.03) : 0.25;
        Vector3D pref = preferred.Normalized();
        if (pref.Length <= 0.0)
        {
            pref = new Vector3D(0.0, 0.0, 1.0);
        }

        bool Accept(Vector3D dir, double minSun) =>
            PlanetTerrain.Elevation01(body.Planet, dir) >= minElevation && Vector3D.Dot(dir, toStar) >= minSun;

        if (Accept(pref, 0.18))
        {
            return pref;
        }

        SeamlessDeterministic.TangentBasis(pref, out Vector3D east, out Vector3D north);
        double[] angles = { 0.015, 0.04, 0.08, 0.14, 0.22, 0.32, 0.45, 0.6, 0.8 };
        for (int a = 0; a < angles.Length; a++)
        {
            double cone = angles[a];
            for (int k = 0; k < 12; k++)
            {
                double phi = k * Math.PI / 6.0;
                Vector3D tangent = (east * Math.Cos(phi)) + (north * Math.Sin(phi));
                Vector3D dir = ((pref * Math.Cos(cone)) + (tangent * Math.Sin(cone))).Normalized();
                if (Accept(dir, 0.18))
                {
                    return dir;
                }
            }
        }

        double[] sunLimits = { 0.18, 0.05, -0.2 };
        foreach (double sunLimit in sunLimits)
        {
            var attemptRandom = new DeterministicRandom(SeedHelper.Derive(body.Planet.Seed, "seamless-site"));
            for (int attempt = 0; attempt < 256; attempt++)
            {
                double z = attemptRandom.NextDouble(-1.0, 1.0);
                double phi = attemptRandom.NextDouble(0.0, Math.Tau);
                double r = Math.Sqrt(Math.Max(0.0, 1.0 - (z * z)));
                Vector3D dir = new(r * Math.Cos(phi), z, r * Math.Sin(phi));
                if (Accept(dir, sunLimit))
                {
                    return dir;
                }
            }
        }

        return pref;
    }

    private static int PlanetKind(PlanetType type) => type switch
    {
        PlanetType.Oceanic => 1,
        PlanetType.Jungle => 2,
        PlanetType.GasGiant => 3,
        PlanetType.Ice => 4,
        PlanetType.Volcanic => 5,
        PlanetType.Toxic => 6,
        PlanetType.Radioactive => 7,
        PlanetType.Exotic => 8,
        _ => 0,
    };

    private static Color MarkerColorFor(PlanetType type, in PlanetVisuals.Palette palette) => type switch
    {
        PlanetType.GasGiant => palette.Land.Lerp(palette.High, 0.45f),
        PlanetType.Oceanic or PlanetType.Jungle => palette.Atmosphere.Lerp(palette.Land, 0.25f),
        PlanetType.Ice => palette.High.Lerp(palette.Atmosphere, 0.35f),
        PlanetType.Volcanic => new Color(1.0f, 0.42f, 0.18f),
        PlanetType.Toxic => new Color(0.62f, 0.92f, 0.25f),
        PlanetType.Radioactive => new Color(0.5f, 1.0f, 0.3f),
        PlanetType.Exotic => new Color(0.85f, 0.42f, 1.0f),
        _ => palette.High.Lerp(palette.Land, 0.4f),
    };

    private static Shader LoadShader(string path) => GD.Load<Shader>(path);

    private static Vector3 ToGodot(Vector3D v) => new((float)v.X, (float)v.Y, (float)v.Z);

    private void BuildWorld()
    {
        _planetShader = LoadShader(PlanetShaderPath);
        _atmosphereShader = LoadShader(AtmosphereShaderPath);
        _skyShader = LoadShader(SkyShaderPath);
        _terrainShader = LoadShader(TerrainShaderPath);
        _markerShader = LoadShader(MarkerShaderPath);
        _lineShader = LoadShader(LineShaderPath);

        // --- Небо и окружение ---
        _skyMaterial = new ShaderMaterial { Shader = _skyShader };
        var sky = new Sky
        {
            SkyMaterial = _skyMaterial,
            RadianceSize = Sky.RadianceSizeEnum.Size256,
            ProcessMode = Sky.ProcessModeEnum.Realtime,
        };
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            BackgroundColor = new Color(0.004f, 0.005f, 0.014f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.22f, 0.26f, 0.36f),
            AmbientLightEnergy = 0.65f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
        _worldEnvironment = new WorldEnvironment { Name = "Environment", Environment = environment };
        AddChild(_worldEnvironment);

        _sunLight = new DirectionalLight3D
        {
            Name = "SunLight",
            LightColor = _starColor,
            LightEnergy = Mathf.Clamp(_starEnergy * 0.55f, 0.8f, 2.2f),
            ShadowEnabled = false,
        };
        AddChild(_sunLight);

        // Мягкая подсветка со стороны камеры для StandardMaterial-моделей корабля/станции/площадки.
        _fillLight = new DirectionalLight3D
        {
            Name = "FillLight",
            LightColor = new Color(0.62f, 0.74f, 1.0f),
            LightEnergy = 0.85f,
            ShadowEnabled = false,
        };
        AddChild(_fillLight);

        // --- Звезда ---
        var starMaterial = new ShaderMaterial { Shader = LoadShader(StarSurfaceShaderPath) };
        starMaterial.SetShaderParameter("star_color", _starColor);
        starMaterial.SetShaderParameter("hot_color", _starColor.Lightened(0.22f));
        starMaterial.SetShaderParameter("energy", 0.95f);
        starMaterial.SetShaderParameter("granulation", 0.6f);
        starMaterial.SetShaderParameter("seed", (float)(_worldSeed % 997UL));
        _starNode = new MeshInstance3D
        {
            Name = "Star",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 48, Rings = 24 },
            MaterialOverride = starMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_starNode);

        var coronaMaterial = new ShaderMaterial { Shader = LoadShader(StarCoronaShaderPath) };
        coronaMaterial.SetShaderParameter("corona_color", _starColor);
        coronaMaterial.SetShaderParameter("core_ratio", 1.0f / 6.0f);
        coronaMaterial.SetShaderParameter("seed", (float)(_worldSeed % 997UL));
        var corona = new MeshInstance3D
        {
            Name = "StarCorona",
            Mesh = new QuadMesh { Size = new Vector2(6.0f, 6.0f) },
            MaterialOverride = coronaMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _starNode.AddChild(corona);

        // --- Орбитальные маркеры/линии/сияние звезды ---
        _markerQuad = new QuadMesh { Size = new Vector2(2.0f, 2.0f) };

        _starGlareMaterial = new ShaderMaterial { Shader = _markerShader };
        _starGlareMaterial.SetShaderParameter("marker_color", _starColor.Lightened(0.15f));
        _starGlareMaterial.SetShaderParameter("marker_kind", 2.0f);
        _starGlareMaterial.SetShaderParameter("alpha", 1.0f);
        _starGlare = new MeshInstance3D
        {
            Name = "StarGlare",
            Mesh = _markerQuad,
            MaterialOverride = _starGlareMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_starGlare);

        _orbitMaterial = new ShaderMaterial { Shader = _lineShader };
        _orbitMaterial.SetShaderParameter("alpha", 0.3f);
        _orbitMesh = new ImmediateMesh();
        _orbitNode = new MeshInstance3D
        {
            Name = "OrbitRings",
            Mesh = _orbitMesh,
            MaterialOverride = _orbitMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_orbitNode);
        PrecomputeOrbitPaths();

        // --- Планеты ---
        for (int i = 0; i < _model.BodyCount; i++)
        {
            SystemBody body = _model.Body(i);
            PlanetVisuals.Palette palette = PlanetVisuals.For(body.Planet.Type);
            int kind = PlanetKind(body.Planet.Type);
            var material = new ShaderMaterial { Shader = _planetShader };
            material.SetShaderParameter("seed", (float)(body.Planet.Seed % 100000UL));
            material.SetShaderParameter("planet_kind", kind);
            material.SetShaderParameter("color_deep", palette.Deep);
            material.SetShaderParameter("color_land", palette.Land);
            material.SetShaderParameter("color_high", palette.High);
            material.SetShaderParameter("color_atmo", palette.Atmosphere);
            material.SetShaderParameter("color_emissive", palette.EmissiveColor);
            material.SetShaderParameter("emissive_strength", palette.Emissive);
            material.SetShaderParameter("cloud_cover", palette.Clouds);
            material.SetShaderParameter("sea_level", palette.SeaLevel);
            material.SetShaderParameter("sun_direction", new Vector3(0.0f, 0.0f, 1.0f));
            material.SetShaderParameter("detail", 0.3f);
            material.SetShaderParameter("anim_time", 0.0f);
            material.SetShaderParameter("entry_heat", 0.0f);
            material.SetShaderParameter("octaves", 3);
            material.SetShaderParameter("low_spec", 0.0f);

            // Состав атмосферы планеты (тот же сид, что у поверхности): цвет/плотность облаков и терминатор.
            AtmosphereShaderLook atmosphereLook = AtmosphereVisuals.ForPlanet(
                body.Planet.Seed,
                body.Planet.Seed,
                body.Planet.Type,
                AtmosphereBiome.Auto,
                AtmosphereVisuals.TierFromAtmosphereQuality(_plan.AtmosphereQuality));
            AtmosphereShaderBinding.ApplyPlanetSurface(material, atmosphereLook);

            float atmoBase = palette.HasWater || palette.Clouds > 0.15f
                ? Mathf.Clamp(0.24f + (palette.Clouds * 1.15f) + (palette.HasWater ? 0.34f : 0.0f), 0.22f, 0.95f)
                : 0.10f;
            material.SetShaderParameter("atmo_strength", atmoBase);

            var sphere = new MeshInstance3D
            {
                Name = $"Planet_{i}",
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(sphere);

            var atmoMaterial = new ShaderMaterial { Shader = _atmosphereShader };
            AtmosphereShaderBinding.ApplyAtmosphereShell(atmoMaterial, atmosphereLook, atmoBase * 1.1f);
            atmoMaterial.SetShaderParameter("rim_power", 2.8f);
            atmoMaterial.SetShaderParameter("sun_direction", new Vector3(0.0f, 0.0f, 1.0f));
            atmoMaterial.SetShaderParameter("entry_heat", 0.0f);
            var atmosphere = new MeshInstance3D
            {
                Name = "Atmosphere",
                MaterialOverride = atmoMaterial,
                Scale = Vector3.One * 1.045f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            sphere.AddChild(atmosphere);

            Color markerColor = MarkerColorFor(body.Planet.Type, palette);
            var markerMaterial = new ShaderMaterial { Shader = _markerShader };
            markerMaterial.SetShaderParameter("marker_color", markerColor);
            markerMaterial.SetShaderParameter("marker_kind", 0.0f);
            markerMaterial.SetShaderParameter("alpha", 1.0f);
            markerMaterial.SetShaderParameter("anim_time", 0.0f);
            var marker = new MeshInstance3D
            {
                Name = "Marker",
                Mesh = _markerQuad,
                MaterialOverride = markerMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(marker);

            _planets.Add(new PlanetNode
            {
                Index = i,
                Type = body.Planet.Type,
                Palette = palette,
                Sphere = sphere,
                Surface = material,
                Atmosphere = atmosphere,
                AtmosphereMaterial = atmoMaterial,
                AtmoBase = atmoBase,
                AtmoRimFactor = 0.55f + (0.65f * atmosphereLook.PlanetRimIntensity01),
                Marker = marker,
                MarkerMaterial = markerMaterial,
                MarkerColor = markerColor,
            });
        }

        BuildStation();
        BuildTerrainAndPad();
        BuildShip();

        _camera = new Camera3D
        {
            Name = "Camera",
            Current = true,
            Fov = CameraFov,
            Near = (float)NearMinRender,
            Far = (float)FarMinRender,
        };
        AddChild(_camera);
    }

    private void PrecomputeOrbitPaths()
    {
        int samples = Math.Clamp(_plan.OrbitSamples, 8, 512);
        for (int i = 0; i < _model.BodyCount; i++)
        {
            SystemBody body = _model.Body(i);
            var points = new Vector3D[samples];
            double period = Math.Max(body.Orbit.PeriodSeconds, 1.0);
            for (int k = 0; k < samples; k++)
            {
                double t = FixedEpochSeconds + (period * k / samples);
                points[k] = _model.BodyPosition(i, t);
            }

            _orbitPaths.Add(points);
            _orbitColors.Add(MarkerColorFor(body.Planet.Type, PlanetVisuals.For(body.Planet.Type)));
        }
    }

    private void BuildStation()
    {
        if (!_model.HasStation)
        {
            return;
        }

        const float r = (float)ScaleModelV2.StationRadiusKm;
        var hull = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.68f, 0.73f, 0.82f),
            Metallic = 0.55f,
            Roughness = 0.45f,
        };
        var panel = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.34f, 0.41f, 0.54f),
            Metallic = 0.45f,
            Roughness = 0.5f,
            EmissionEnabled = true,
            Emission = new Color(0.12f, 0.42f, 0.62f),
            EmissionEnergyMultiplier = 0.85f,
        };
        var light = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1.0f, 0.58f, 0.22f),
        };

        _stationNode = new Node3D { Name = "Station" };
        var core = new MeshInstance3D
        {
            Name = "Hull",
            Mesh = new PrismMesh { Size = new Vector3(r * 1.6f, r * 1.1f, r * 1.6f) },
            MaterialOverride = hull,
        };
        core.RotateX(Mathf.Pi * 0.5f);
        _stationNode.AddChild(core);

        var lower = new MeshInstance3D
        {
            Name = "HullLower",
            Mesh = new PrismMesh { Size = new Vector3(r * 1.6f, r * 1.1f, r * 1.6f) },
            MaterialOverride = hull,
        };
        lower.RotateX(-Mathf.Pi * 0.5f);
        _stationNode.AddChild(lower);

        var ring = new MeshInstance3D
        {
            Name = "Ring",
            Mesh = new TorusMesh
            {
                InnerRadius = r * 0.92f,
                OuterRadius = r * 1.12f,
                Rings = 40,
                RingSegments = 10,
            },
            MaterialOverride = panel,
        };
        ring.RotateX(Mathf.Pi * 0.5f);
        _stationNode.AddChild(ring);
        _stationRing = ring;
        _stationRingBase = ring.Basis;

        var dock = new MeshInstance3D
        {
            Name = "Dock",
            Mesh = new BoxMesh { Size = new Vector3(r * 0.5f, r * 0.9f, r * 0.5f) },
            MaterialOverride = panel,
        };
        dock.Position = new Vector3(0.0f, 0.0f, r * 1.15f);
        _stationNode.AddChild(dock);

        for (int i = 0; i < 4; i++)
        {
            float angle = Mathf.Tau * i / 4.0f;
            var beacon = new MeshInstance3D
            {
                Name = $"Beacon{i}",
                Mesh = new SphereMesh { Radius = r * 0.07f, Height = r * 0.14f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = light,
                Position = new Vector3(Mathf.Cos(angle) * r * 1.15f, 0.0f, Mathf.Sin(angle) * r * 1.15f),
            };
            _stationNode.AddChild(beacon);
            _stationBeacons.Add(beacon);
        }

        _stationNode.Visible = false;
        AddChild(_stationNode);

        _stationMarkerMaterial = new ShaderMaterial { Shader = _markerShader };
        _stationMarkerMaterial.SetShaderParameter("marker_color", new Color(0.35f, 0.95f, 1.0f));
        _stationMarkerMaterial.SetShaderParameter("marker_kind", 1.0f);
        _stationMarkerMaterial.SetShaderParameter("alpha", 1.0f);
        _stationMarkerMaterial.SetShaderParameter("anim_time", 0.0f);
        _stationMarker = new MeshInstance3D
        {
            Name = "StationMarker",
            Mesh = _markerQuad,
            MaterialOverride = _stationMarkerMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_stationMarker);
    }

    private void BuildTerrainAndPad()
    {
        if (_terrain is null)
        {
            return;
        }

        _terrainMaterial = new ShaderMaterial { Shader = _terrainShader };
        _terrainMaterial.SetShaderParameter("sun_direction", new Vector3(0.0f, 0.0f, 1.0f));
        _terrainMaterial.SetShaderParameter("fog_color", _targetPalette.Atmosphere);
        _terrainMaterial.SetShaderParameter("fog_start", 2.0f);
        _terrainMaterial.SetShaderParameter("fog_end", 70.0f);
        _terrainMaterial.SetShaderParameter("detail_strength", 0.6f);
        _terrainMaterial.SetShaderParameter("anim_time", 0.0f);
        _terrainMaterial.SetShaderParameter("entry_heat", 0.0f);
        _terrainMaterial.SetShaderParameter("low_spec", 0.0f);

        _terrainAnchor = new Node3D { Name = "TerrainAnchor", Visible = false };
        AddChild(_terrainAnchor);

        _terrainNode = new MeshInstance3D
        {
            Name = "TerrainPatch",
            MaterialOverride = _terrainMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _terrainAnchor.AddChild(_terrainNode);

        // Посадочная площадка (нативные единицы — км, как и вершины патча).
        _padNode = new Node3D { Name = "LandingPad" };
        _terrainAnchor.AddChild(_padNode);
        _padNode.Basis = BasisFromAxes(
            ToGodot(_geometry.HeadingDir),
            ToGodot(_geometry.SiteDir),
            ToGodot(_geometry.SideRightDir));

        var padMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.44f, 0.50f, 0.62f),
            Metallic = 0.20f,
            Roughness = 0.7f,
            EmissionEnabled = true,
            Emission = new Color(0.34f, 0.46f, 0.62f),
            EmissionEnergyMultiplier = 1.35f,
        };
        var padDisc = new MeshInstance3D
        {
            Name = "PadDisc",
            Mesh = new CylinderMesh
            {
                TopRadius = 0.0030f,
                BottomRadius = 0.0035f,
                Height = 0.0005f,
                RadialSegments = 12,
                Rings = 1,
            },
            MaterialOverride = padMaterial,
            Position = new Vector3(0.0f, 0.00025f, 0.0f),
        };
        _padNode.AddChild(padDisc);

        var beaconMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1.0f, 0.58f, 0.20f),
        };
        var beaconMesh = new BoxMesh { Size = new Vector3(0.0004f, 0.0006f, 0.0004f) };
        for (int i = 0; i < 8; i++)
        {
            double angle = Math.Tau * i / 8.0;
            var beacon = new MeshInstance3D
            {
                Name = $"PadLight{i}",
                Mesh = beaconMesh,
                MaterialOverride = beaconMaterial,
                Position = new Vector3((float)(Math.Cos(angle) * 0.0048), 0.0005f, (float)(Math.Sin(angle) * 0.0048)),
            };
            _padNode.AddChild(beacon);
            _padLights.Add(beacon);
        }

        BuildRocks();
    }

    private void BuildRocks()
    {
        if (_terrain is null || _terrainAnchor is null)
        {
            return;
        }

        var rocksNode = new Node3D { Name = "IceRocks" };
        _rocksNode = rocksNode;
        _terrainAnchor.AddChild(rocksNode);
        var rockMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.62f, 0.74f, 0.88f),
            Roughness = 0.85f,
            Metallic = 0.0f,
            EmissionEnabled = true,
            Emission = new Color(0.10f, 0.16f, 0.24f),
            EmissionEnergyMultiplier = 0.35f,
        };
        var rockMesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 6, Rings = 3 };
        Vector3D anchorKm = _terrain.SiteDirection * (_terrain.RadiusKm + _terrain.SiteHeightKm);
        var random = new DeterministicRandom(SeedHelper.Derive(_terrain.Planet.Seed, "seamless-rocks"));
        for (int i = 0; i < 26; i++)
        {
            double angle = random.NextDouble(0.0, Math.Tau);
            double distanceKm = 0.022 + (random.NextDouble() * random.NextDouble() * 1.6);
            double x = Math.Cos(angle) * distanceKm;
            double y = Math.Sin(angle) * distanceKm;
            Vector3D dir = ((_terrain.SiteDirection * _terrain.RadiusKm) + (_terrain.East * x) + (_terrain.North * y)).Normalized();
            double height = _terrain.HeightKm(dir);
            Vector3D local = (dir * (_terrain.RadiusKm + height)) - anchorKm;
            float baseSize = (float)(0.0035 + (random.NextDouble() * 0.011));
            Vector3D lifted = local + (_terrain.SiteDirection * (baseSize * 0.35));
            var rock = new MeshInstance3D
            {
                Name = $"Rock{i}",
                Mesh = rockMesh,
                MaterialOverride = rockMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3((float)lifted.X, (float)lifted.Y, (float)lifted.Z),
                Rotation = new Vector3(
                    (float)random.NextDouble(0.0, Math.Tau),
                    (float)random.NextDouble(0.0, Math.Tau),
                    (float)random.NextDouble(0.0, Math.Tau)),
                Scale = new Vector3(
                    baseSize * (float)random.NextDouble(0.7, 1.5),
                    baseSize * (float)random.NextDouble(0.55, 1.05),
                    baseSize * (float)random.NextDouble(0.7, 1.5)),
            };
            rocksNode.AddChild(rock);
            _rocks.Add(rock);
        }
    }

    private void BuildShip()
    {
        _shipRig = new Node3D { Name = "PlayerShipRig", Visible = false };
        AddChild(_shipRig);
        _shipModel = DockedShipModel.Create(includeNameLabel: false);
        // Нос модели направлен вдоль -X; поворачиваем в -Z рига, чтобы -Z рига был «вперёд».
        _shipModel.Root.RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f);
        _shipRig.AddChild(_shipModel.Root);
    }

    private static Basis BasisFromAxes(Vector3 x, Vector3 y, Vector3 z)
        => new(x.Normalized(), y.Normalized(), z.Normalized());

    /// <summary>Виды отложенных задач сборки мешей, управляемых бюджетом генерации.</summary>
    private enum SeamlessBuildJobKind
    {
        /// <summary>Дальний LOD-меш планеты.</summary>
        FarLod = 0,

        /// <summary>Средний LOD-меш планеты.</summary>
        MidLod = 1,

        /// <summary>Ближний LOD-меш планеты.</summary>
        NearLod = 2,

        /// <summary>Сфера атмосферной оболочки.</summary>
        Atmosphere = 3,

        /// <summary>Патч террейна посадочного региона.</summary>
        TerrainPatch = 4,

        /// <summary>Полосы орбит (число точек на орбиту).</summary>
        OrbitPaths = 5,
    }

    private static WorldAnchorId AnchorFor(SeamlessBuildJobKind kind) => WorldAnchorId.FromStableKey($"seamless:build:{kind}");

    private void RegisterBuildJobs()
    {
        foreach (SeamlessBuildJobKind kind in Enum.GetValues<SeamlessBuildJobKind>())
        {
            _buildJobs[AnchorFor(kind)] = kind;
        }
    }

    /// <summary>
    /// Загружает план качества: аргумент <c>--preset</c>/<c>--quality</c>, иначе
    /// <see cref="SettingsStore.Current"/> с учётом <see cref="PlatformProfile.LowSpec"/>,
    /// а при ошибке — эталон <see cref="QualityRenderPlan.Default"/>.
    /// </summary>
    private SeamlessRenderSettings LoadRequestedPlan()
    {
        if (_requestedPreset is { } requested)
        {
            SeamlessRenderSettings fromArgument = QualityRenderPlan.FromPreset(requested, PlatformProfile.LowSpec);
            Log.Info("SeamlessSystemView", $"План качества из аргументов: {fromArgument.Describe()}");
            return fromArgument;
        }

        try
        {
            SettingsStore.EnsureLoaded();
            WorldQualitySettings stored = SettingsStore.Current.WorldQuality;
            SeamlessRenderSettings fromStore = QualityRenderPlan.From(stored, PlatformProfile.LowSpec);
            Log.Info(
                "SeamlessSystemView",
                $"План качества из настроек (пресет {stored.Preset}, LowSpec={PlatformProfile.LowSpec}): {fromStore.Describe()}");
            return fromStore;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SeamlessRenderSettings fallback = QualityRenderPlan.Default;
            Log.Warning(
                "SeamlessSystemView",
                $"Настройки качества недоступны ({ex.Message}); фолбэк {fallback.PresetTitle}: {fallback.Describe()}");
            return fallback;
        }
    }

    private static bool TryParsePreset(string text, out WorldQualityPreset preset)
    {
        preset = WorldQualityPreset.Auto;
        string key = text.Trim();
        if (key.Length == 0)
        {
            return false;
        }

        if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric)
            && Enum.IsDefined(typeof(WorldQualityPreset), numeric))
        {
            preset = (WorldQualityPreset)numeric;
            return true;
        }

        preset = key.ToLowerInvariant() switch
        {
            "auto" or "авто" => WorldQualityPreset.Auto,
            "potato" or "potato_pc" or "potatopc" or "lowspec" or "low" or "минимум" => WorldQualityPreset.PotatoPc,
            "anbernic" or "ilya" or "ilya_anbernic" or "ilyaanbernic" or "h700" => WorldQualityPreset.IlyaAnbernic,
            "easy" or "низкое" => WorldQualityPreset.Easy,
            "gadalka" or "medium" or "normal" or "среднее" => WorldQualityPreset.Gadalka,
            "high" or "highschool" or "high_school" or "высокое" => WorldQualityPreset.HighSchool,
            "deck" or "steamdeck" or "steam_deck" => WorldQualityPreset.SteamDeck,
            "dpt" or "quantum" or "dptquantumpc2" or "dpt_quantum_pc2" or "ultra" or "максимум" => WorldQualityPreset.DptQuantumPc2,
            _ => WorldQualityPreset.Auto,
        };
        bool known = key.ToLowerInvariant() is "auto" or "авто" or "potato" or "potato_pc" or "potatopc" or "lowspec" or "low"
            or "минимум" or "anbernic" or "ilya" or "ilya_anbernic" or "ilyaanbernic" or "h700" or "easy" or "низкое"
            or "gadalka" or "medium" or "normal" or "среднее" or "high" or "highschool" or "high_school" or "высокое"
            or "deck" or "steamdeck" or "steam_deck" or "dpt" or "quantum" or "dptquantumpc2" or "dpt_quantum_pc2"
            or "ultra" or "максимум";
        if (!known)
        {
            Log.Warning("SeamlessSystemView", $"Неизвестный пресет качества «{text}»; используется авто-выбор.");
        }

        return known;
    }

    private static WorldQualityPreset PresetForLegacy(SeamlessQuality quality) => quality switch
    {
        SeamlessQuality.LowSpec => WorldQualityPreset.PotatoPc,
        SeamlessQuality.Normal => WorldQualityPreset.Gadalka,
        _ => WorldQualityPreset.HighSchool,
    };

    private static SeamlessQuality LegacyQualityLabel(WorldQualityPreset preset) => preset switch
    {
        WorldQualityPreset.PotatoPc or WorldQualityPreset.IlyaAnbernic or WorldQualityPreset.Easy => SeamlessQuality.LowSpec,
        WorldQualityPreset.Gadalka => SeamlessQuality.Normal,
        _ => SeamlessQuality.High,
    };

    /// <summary>Быстрый уровень 1/2/3: псевдоним пресета качества мира.</summary>
    private void ApplyQuality(SeamlessQuality quality)
        => ApplyPreset(PresetForLegacy(quality), flush: _captureMode || _selfTest);

    /// <summary>
    /// Применяет пресет качества мира: пересобирает план и, если <paramref name="flush"/>,
    /// сразу доводит очередь мешей до конца (стенд кадров/селфтест), иначе — потоково по бюджету.
    /// </summary>
    private void ApplyPreset(WorldQualityPreset preset, bool flush)
    {
        SeamlessRenderSettings plan = QualityRenderPlan.FromPreset(preset, PlatformProfile.LowSpec);
        ApplyPlan(plan, flush);
    }

    /// <summary>
    /// Применяет план качества к сцене: viewport/лимит FPS/тени — сразу, материалы и видимость — сразу,
    /// тяжёлые меши — задачами в <see cref="SeamlessGenerationQueue"/> с бюджетом пресета.
    /// </summary>
    private void ApplyPlan(SeamlessRenderSettings plan, bool flush)
    {
        ArgumentNullException.ThrowIfNull(plan);
        _plan = plan;
        _quality = LegacyQualityLabel(plan.Preset);
        ApplyViewportSettings(plan);
        ApplyMaterialQuality(plan);
        ApplySceneVisibility(plan);
        ApplyShadowCasting(plan);
        EnqueueBuildJobs(plan);
        if (flush)
        {
            FlushGeneration();
        }

        _activeBodiesRendered = Math.Min(plan.MaxActiveBodies, _planets.Count);
        Log.Info("SeamlessSystemView", $"Применён {plan.Describe()}");
    }

    /// <summary>Масштаб рендера (<c>Scaling3DScale</c>), лимит FPS и тени направленного света.</summary>
    private void ApplyViewportSettings(SeamlessRenderSettings plan)
    {
        Viewport? viewport = GetViewport();
        if (viewport is not null)
        {
            viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
            viewport.Scaling3DScale = (float)Math.Clamp(plan.RenderScale, 0.5, 1.0);
        }

        Engine.MaxFps = Math.Clamp(plan.FpsLimit, WorldQualitySettings.MinFpsLimit, WorldQualitySettings.MaxFpsLimit);
        if (_sunLight is not null)
        {
            _sunLight.ShadowEnabled = plan.Shadows > 0;
            _sunLight.DirectionalShadowMode = plan.ShadowSplits switch
            {
                1 => DirectionalLight3D.ShadowMode.Orthogonal,
                4 => DirectionalLight3D.ShadowMode.Parallel4Splits,
                _ => DirectionalLight3D.ShadowMode.Parallel2Splits,
            };
            _sunLight.DirectionalShadowMaxDistance = Math.Max(1.0f, plan.ShadowMaxDistance);
        }
    }

    /// <summary>Юниформы шейдеров: звёзды/пыль/октавы неба, октавы планет, микродеталь террейна.</summary>
    private void ApplyMaterialQuality(SeamlessRenderSettings plan)
    {
        float lowSpecShader = plan.LowSpecShaders ? 1.0f : 0.0f;
        if (_skyMaterial is not null)
        {
            _skyMaterial.SetShaderParameter("star_threshold", (float)plan.StarPresenceThreshold);
            _skyMaterial.SetShaderParameter("bright_threshold", (float)plan.BrightStarPresenceThreshold);
            _skyMaterial.SetShaderParameter("dust_amount", (float)plan.DustAmount);
            _skyMaterial.SetShaderParameter("nebula_octaves", plan.NebulaOctaves);
            _skyMaterial.SetShaderParameter("cloud_octaves", plan.CloudOctaves);
            _skyMaterial.SetShaderParameter("low_spec", lowSpecShader);
        }

        foreach (PlanetNode planet in _planets)
        {
            planet.Surface.SetShaderParameter("octaves", plan.PlanetOctaves);
            planet.Surface.SetShaderParameter("low_spec", lowSpecShader);
        }

        if (_terrainMaterial is not null)
        {
            _terrainMaterial.SetShaderParameter("detail_strength", (float)plan.TerrainDetailStrength);
            _terrainMaterial.SetShaderParameter("low_spec", lowSpecShader);
        }
    }

    /// <summary>Видимость камней, огней площадки, маяков станции и мигающих огней корабля.</summary>
    private void ApplySceneVisibility(SeamlessRenderSettings plan)
    {
        if (_rocksNode is not null)
        {
            _rocksNode.Visible = plan.ShowRockField && plan.RockCount > 0;
        }

        for (int i = 0; i < _rocks.Count; i++)
        {
            _rocks[i].Visible = plan.ShowRockField && i < plan.RockCount;
        }

        for (int i = 0; i < _padLights.Count; i++)
        {
            _padLights[i].Visible = i < plan.PadLightCount;
        }

        for (int i = 0; i < _stationBeacons.Count; i++)
        {
            _stationBeacons[i].Visible = i < plan.StationBeaconCount;
        }

        if (_shipModel is not null)
        {
            foreach (MeshInstance3D light in _shipModel.BlinkLights)
            {
                light.Visible = plan.ShowShipBlinkLights;
            }
        }
    }

    /// <summary>Включает/выключает отбрасывание теней для рельефа, площадки, станции и корабля.</summary>
    private void ApplyShadowCasting(SeamlessRenderSettings plan)
    {
        GeometryInstance3D.ShadowCastingSetting mode = plan.Shadows > 0
            ? GeometryInstance3D.ShadowCastingSetting.On
            : GeometryInstance3D.ShadowCastingSetting.Off;
        SetShadowCastingRecursive(_terrainAnchor, mode);
        SetShadowCastingRecursive(_stationNode, mode);
        SetShadowCastingRecursive(_shipRig, mode);
    }

    private static void SetShadowCastingRecursive(Node? node, GeometryInstance3D.ShadowCastingSetting mode)
    {
        if (node is null)
        {
            return;
        }

        if (node is GeometryInstance3D geometry)
        {
            geometry.CastShadow = mode;
        }

        foreach (Node child in node.GetChildren())
        {
            SetShadowCastingRecursive(child, mode);
        }
    }

    /// <summary>Ставит в очередь сборку мешей по плану (приоритет: LOD → атмосфера → террейн → орбиты).</summary>
    private void EnqueueBuildJobs(SeamlessRenderSettings plan)
    {
        _buildQueue.Clear();
        _buildQueue.Enqueue(CreateBuildTask(SeamlessBuildJobKind.FarLod, plan, 100.0));
        _buildQueue.Enqueue(CreateBuildTask(SeamlessBuildJobKind.MidLod, plan, 90.0));
        if (plan.BuildNearLod)
        {
            _buildQueue.Enqueue(CreateBuildTask(SeamlessBuildJobKind.NearLod, plan, 80.0));
        }

        _buildQueue.Enqueue(CreateBuildTask(SeamlessBuildJobKind.Atmosphere, plan, 70.0));
        _buildQueue.Enqueue(CreateBuildTask(SeamlessBuildJobKind.TerrainPatch, plan, 60.0));
        _buildQueue.Enqueue(CreateBuildTask(SeamlessBuildJobKind.OrbitPaths, plan, 50.0));
    }

    private SeamlessGenerationTask CreateBuildTask(SeamlessBuildJobKind kind, SeamlessRenderSettings plan, double priority)
    {
        (int chunks, int triangles, long memory) = BuildJobCost(kind, plan);
        SeamlessLodClass lodClass = kind switch
        {
            SeamlessBuildJobKind.TerrainPatch => SeamlessLodClass.Surface,
            SeamlessBuildJobKind.OrbitPaths => SeamlessLodClass.Star,
            _ => SeamlessLodClass.Planet,
        };
        return new SeamlessGenerationTask(
            AnchorFor(kind),
            lodClass,
            (int)kind,
            0.5,
            priority,
            chunks,
            triangles,
            memory,
            _generationFrame);
    }

    private (int Chunks, int Triangles, long Memory) BuildJobCost(SeamlessBuildJobKind kind, SeamlessRenderSettings plan)
    {
        switch (kind)
        {
            case SeamlessBuildJobKind.TerrainPatch:
            {
                long vertices = 1L + ((long)plan.TerrainRings * plan.TerrainSegments);
                long triangles = Math.Max(1L, (long)plan.TerrainRings * plan.TerrainSegments * 2L);
                return (1, ClampToInt(triangles), Math.Max(1L, vertices * 40L));
            }

            case SeamlessBuildJobKind.OrbitPaths:
            {
                int bodies = Math.Max(1, _model?.BodyCount ?? 1);
                int samples = Math.Clamp(plan.OrbitSamples, 8, 512);
                long triangles = Math.Max(1L, (long)bodies * samples * 2L);
                return (1, ClampToInt(triangles), Math.Max(1L, (long)bodies * samples * 32L));
            }

            default:
            {
                (int segments, int rings) = kind switch
                {
                    SeamlessBuildJobKind.FarLod => (plan.FarSegments, plan.FarRings),
                    SeamlessBuildJobKind.MidLod => (plan.MidSegments, plan.MidRings),
                    SeamlessBuildJobKind.NearLod => (plan.NearSegments, plan.NearRings),
                    _ => (plan.AtmosphereSegments, plan.AtmosphereRings),
                };
                long triangles = Math.Max(1L, (long)segments * rings * 2L);
                long memory = Math.Max(1L, (long)segments * (rings + 1L) * 32L);
                return (1, ClampToInt(triangles), memory);
            }
        }
    }

    private static int ClampToInt(long value)
        => (int)Math.Clamp(value, 1L, SeamlessStreamingBudget.MaxTrianglesPerFrameCap);

    /// <summary>
    /// Потоковая обработка очереди мешей: не более <see cref="SeamlessRenderSettings.ChunkBudget"/>
    /// задач за кадр и не чаще <see cref="SeamlessRenderSettings.GenerationRatePerSecond"/>
    /// (энергосбережение снижает темп вдвое).
    /// </summary>
    private void PumpGeneration(double dt)
    {
        if (_buildQueue.Count == 0)
        {
            return;
        }

        double rate = Math.Max(0.0, _plan.GenerationRatePerSecond) * (_plan.PowerSaving ? 0.5 : 1.0);
        double cap = Math.Max(1.0, _plan.ChunkBudget);
        _generationCredits = Math.Min(_generationCredits + (rate * Math.Max(0.0, dt)), cap);
        int allowed = (int)Math.Floor(_generationCredits + 1e-9);
        if (allowed <= 0)
        {
            return;
        }

        allowed = Math.Min(allowed, (int)cap);
        SeamlessGenerationBatch batch = _buildQueue.Drain(_plan.ToStreamingBudget(), _generationFrame++);
        int applied = 0;
        foreach (SeamlessGenerationTask task in batch.Started)
        {
            if (applied >= allowed)
            {
                _buildQueue.Enqueue(task);
                continue;
            }

            ApplyBuildJob(task);
            applied++;
        }

        _generationCredits = Math.Max(0.0, _generationCredits - applied);
    }

    /// <summary>Доводит очередь мешей до конца без бюджета (стенд кадров, селфтест, первый кадр).</summary>
    private void FlushGeneration()
    {
        var budget = new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = SeamlessStreamingBudget.MaxObjectsPerFrameCap,
            MaxChunksPerFrame = SeamlessStreamingBudget.MaxChunksPerFrameCap,
            MaxTrianglesPerFrame = SeamlessStreamingBudget.MaxTrianglesPerFrameCap,
            MaxMemoryBytesPerFrame = SeamlessStreamingBudget.MaxMemoryBytesPerFrameCap,
            MaxCachedObjects = SeamlessStreamingBudget.MaxCachedObjectsCap,
            MaxCachedChunks = SeamlessStreamingBudget.MaxCachedChunksCap,
            MaxCachedTriangles = SeamlessStreamingBudget.MaxCachedTrianglesCap,
            MaxCachedMemoryBytes = SeamlessStreamingBudget.MaxCachedMemoryBytesCap,
            GenerationSpeedMultiplier = 1.0,
            LodDetailScale = 1.0,
        };

        for (int guard = 0; guard < 32 && _buildQueue.Count > 0; guard++)
        {
            SeamlessGenerationBatch batch = _buildQueue.Drain(budget, _generationFrame++);
            if (batch.Started.Count == 0)
            {
                break;
            }

            foreach (SeamlessGenerationTask task in batch.Started)
            {
                ApplyBuildJob(task);
            }
        }

        _generationCredits = 0.0;
    }

    private void ApplyBuildJob(SeamlessGenerationTask task)
    {
        if (!_buildJobs.TryGetValue(task.AnchorId, out SeamlessBuildJobKind kind))
        {
            return;
        }

        switch (kind)
        {
            case SeamlessBuildJobKind.FarLod:
                BuildLodSphere(0);
                break;
            case SeamlessBuildJobKind.MidLod:
                BuildLodSphere(1);
                break;
            case SeamlessBuildJobKind.NearLod:
                BuildLodSphere(2);
                break;
            case SeamlessBuildJobKind.Atmosphere:
                BuildAtmosphereSphere();
                break;
            case SeamlessBuildJobKind.TerrainPatch:
                BuildTerrainPatch();
                break;
            case SeamlessBuildJobKind.OrbitPaths:
                RebuildOrbitPaths();
                break;
        }
    }

    private void BuildLodSphere(int lod)
    {
        (int segments, int rings) = lod switch
        {
            0 => (_plan.FarSegments, _plan.FarRings),
            1 => (_plan.MidSegments, _plan.MidRings),
            _ => (_plan.NearSegments, _plan.NearRings),
        };

        if (lod == 2 && !_plan.BuildNearLod)
        {
            // Бюджет ОЗУ мал (Potato PC/Илья Anbernic): ближний LOD использует средний меш.
            _lodMeshes[2] = _lodMeshes[1] ?? new SphereMesh
            {
                Radius = 1.0f,
                Height = 2.0f,
                RadialSegments = _plan.MidSegments,
                Rings = _plan.MidRings,
            };
        }
        else
        {
            _lodMeshes[lod] = new SphereMesh
            {
                Radius = 1.0f,
                Height = 2.0f,
                RadialSegments = Math.Clamp(segments, SeamlessRenderSettings.MinPlanetSegments, SeamlessRenderSettings.MaxPlanetSegments),
                Rings = Math.Max(4, rings),
            };
            if (lod == 1 && !_plan.BuildNearLod)
            {
                // Бюджет ОЗУ мал: ближний LOD переиспользует средний меш (ближняя задача не ставилась).
                _lodMeshes[2] = _lodMeshes[1];
            }
        }

        foreach (PlanetNode planet in _planets)
        {
            planet.CurrentLod = -1;
            planet.Sphere.Mesh = _lodMeshes[0];
        }
    }

    private void BuildAtmosphereSphere()
    {
        _atmosphereMesh = new SphereMesh
        {
            Radius = 1.0f,
            Height = 2.0f,
            RadialSegments = Math.Clamp(_plan.AtmosphereSegments, SeamlessRenderSettings.MinPlanetSegments, SeamlessRenderSettings.MaxPlanetSegments),
            Rings = Math.Max(4, _plan.AtmosphereRings),
        };
        foreach (PlanetNode planet in _planets)
        {
            planet.Atmosphere.Mesh = _atmosphereMesh;
        }
    }

    private void BuildTerrainPatch()
    {
        if (_terrainNode is null || _terrain is null)
        {
            return;
        }

        _effectivePatchRadiusKm = _patchRadiusKm * _plan.TerrainPatchScale;
        _terrainNode.Mesh = _terrain.BuildPatchMesh(
            Math.Clamp(_plan.TerrainRings, SeamlessRenderSettings.MinTerrainRings, SeamlessRenderSettings.MaxTerrainRings),
            Math.Clamp(_plan.TerrainSegments, SeamlessRenderSettings.MinTerrainSegments, SeamlessRenderSettings.MaxTerrainSegments),
            _effectivePatchRadiusKm,
            _targetPalette,
            _targetPalette.HasWater);
    }

    private void RebuildOrbitPaths()
    {
        _orbitPaths.Clear();
        _orbitColors.Clear();
        PrecomputeOrbitPaths();
    }

    private void ToggleManualMode()
    {
        if (!_manualMode)
        {
            SeamlessAutoState state = _autopilot.Evaluate(_demoTime);
            _manualShipAu = state.CameraPositionAu;
            Vector3D forward = state.Forward.Normalized();
            _manualPitch = Math.Asin(Math.Clamp(forward.Y, -1.0, 1.0));
            _manualYaw = Math.Atan2(forward.X, -forward.Z);
            _manualHeat = state.EntryHeat;
            _manualMoving = false;
            _manualMode = true;
            Log.Info("SeamlessSystemView", "Ручной режим: WASD/QE — полёт, мышь (ЛКМ — захват) — обзор, Shift — ускорение, Tab — назад.");
        }
        else
        {
            _manualMode = false;
            _mouseCaptured = false;
            Input.MouseMode = Input.MouseModeEnum.Visible;
            Log.Info("SeamlessSystemView", "Автодемо.");
        }
    }

    private (Vector3D Forward, Vector3D Up) ManualOrientation()
    {
        double cp = Math.Cos(_manualPitch);
        double sp = Math.Sin(_manualPitch);
        double cy = Math.Cos(_manualYaw);
        double sy = Math.Sin(_manualYaw);
        Vector3D forward = new(sy * cp, sp, -cy * cp);
        var worldUp = new Vector3D(0.0, 1.0, 0.0);
        Vector3D up = (worldUp - (forward * Vector3D.Dot(worldUp, forward))).Normalized();
        if (up.Length <= 0.0)
        {
            up = new Vector3D(0.0, 0.0, -1.0);
        }

        return (forward, up);
    }

    private void UpdateManual(double dt)
    {
        (Vector3D forward, Vector3D up) = ManualOrientation();
        Vector3D right = Vector3D.Cross(forward, up).Normalized();
        double axisForward = (Input.IsKeyPressed(Key.W) ? 1.0 : 0.0) - (Input.IsKeyPressed(Key.S) ? 1.0 : 0.0);
        double axisRight = (Input.IsKeyPressed(Key.D) ? 1.0 : 0.0) - (Input.IsKeyPressed(Key.A) ? 1.0 : 0.0);
        double axisUp = (Input.IsKeyPressed(Key.E) ? 1.0 : 0.0) - (Input.IsKeyPressed(Key.Q) ? 1.0 : 0.0);
        bool boost = Input.IsKeyPressed(Key.Shift);
        double speedRender = 0.30 * (boost ? 6.0 : 1.0);
        Vector3D direction = (forward * axisForward) + (right * axisRight) + (up * axisUp);
        _manualMoving = direction.Length > 0.0;
        if (!_manualMoving)
        {
            return;
        }

        _manualShipAu = _manualShipAu + (direction.Normalized() * (speedRender * dt / Math.Max(_unitsPerAu, 1e-12)));
        if (_terrain is not null && _targetBodyIndex >= 0)
        {
            Vector3D planetPos = _model.BodyPosition(_targetBodyIndex, FixedEpochSeconds);
            Vector3D rel = _manualShipAu - planetPos;
            double distKm = rel.Length * ScaleModelV2.AuKm;
            Vector3D dir = rel.Length > 1e-15 ? rel.Normalized() : _geometry.SiteDir;
            double surfaceKm = _terrain.RadiusKm + _terrain.HeightKm(dir);
            double minDistKm = surfaceKm + 0.012;
            if (distKm < minDistKm)
            {
                _manualShipAu = planetPos + (dir * (minDistKm / ScaleModelV2.AuKm));
            }
        }
    }

    private double TargetAltitudeKm(Vector3D cameraAu, Vector3D targetPosAu)
    {
        if (_terrain is null)
        {
            return 1e12;
        }

        Vector3D rel = cameraAu - targetPosAu;
        double dist = rel.Length;
        Vector3D dir = dist > 1e-12 ? rel.Normalized() : _geometry.SiteDir;
        double surfaceKm = _terrain.RadiusKm + _terrain.HeightKm(dir);
        return Math.Max(0.0, (dist * ScaleModelV2.AuKm) - surfaceKm);
    }

    private double AtmoTopFor(int index)
        => Math.Clamp(_model.Body(index).Radius * ScaleModelV2.AuKm * 0.02, 30.0, 600.0);

    private static Basis CameraBasis(Vector3 forward, Vector3 up)
    {
        Vector3 f = forward.Normalized();
        Vector3 u = up - (f * up.Dot(f));
        u = u.LengthSquared() > 1e-8f ? u.Normalized() : Vector3.Up;
        Vector3 r = f.Cross(u);
        r = r.LengthSquared() > 1e-8f ? r.Normalized() : Vector3.Right;
        return new Basis(r, u, -f);
    }

    private void UpdateWorld(double dt)
    {
        if (_model is null || _autopilot is null)
        {
            return;
        }

        PumpGeneration(dt);
        bool throttleBackground = _plan.PowerSaving && !_captureMode && !_selfTest && ((_powerFrame++ & 1) == 1);

        SeamlessAutoState auto = default;
        Vector3D camPosAu;
        Vector3D shipPosAu;
        Vector3D forward;
        Vector3D up;
        double atmoDensity;
        double entryHeat;
        double showcase;
        double overviewRig;
        if (!_manualMode)
        {
            auto = _autopilot.Evaluate(_demoTime);
            camPosAu = auto.CameraPositionAu;
            shipPosAu = auto.ShipPositionAu;
            forward = auto.Forward;
            up = auto.Up;
            atmoDensity = auto.AtmoDensity;
            entryHeat = auto.EntryHeat;
            showcase = auto.ShowcaseBlend;
            overviewRig = auto.OverviewShipRigAlpha;
        }
        else
        {
            camPosAu = _manualShipAu;
            shipPosAu = camPosAu;
            (forward, up) = ManualOrientation();
            atmoDensity = 0.0;
            entryHeat = 0.0;
            showcase = 0.0;
            overviewRig = 0.0;
        }

        _cameraAu = camPosAu;

        int bodyCount = _model.BodyCount;
        if (_bodyPositions.Length != bodyCount)
        {
            _bodyPositions = new Vector3D[bodyCount];
        }

        for (int i = 0; i < bodyCount; i++)
        {
            _bodyPositions[i] = _model.BodyPosition(i, FixedEpochSeconds);
        }

        Vector3D stationPos = _model.HasStation ? _model.StationPosition(FixedEpochSeconds) : Vector3D.Zero;

        // --- Непрерывный масштаб рендера (floating origin) ---
        double maxW = 0.0;
        int focus = _targetBody;
        for (int i = 0; i < bodyCount; i++)
        {
            double dist = (_bodyPositions[i] - camPosAu).Length;
            double lfr = Math.Max(_model.LocalFrameRadius(i), 1e-12);
            double x = dist / lfr;
            double w = 1.0 - SeamlessDeterministic.SmoothStep(0.35, 1.25, x);
            if (w > maxW)
            {
                maxW = w;
                focus = i;
            }
        }

        double unitsPerAu = Math.Exp(maxW * Math.Log(ScaleModelV2.AuKm));
        double unitsPerKm = unitsPerAu / ScaleModelV2.AuKm;
        _unitsPerAu = unitsPerAu;
        _unitsPerKm = unitsPerKm;
        _debugPhase = _manualMode ? "РУЧНОЙ ПОЛЁТ" : auto.Phase;
        _debugFocusW = maxW;
        _debugFocus = focus;

        SystemBody focusBody = _model.Body(focus);
        PlanetVisuals.Palette focusPalette = PlanetVisuals.For(focusBody.Planet.Type);
        Vector3D focusRel = _bodyPositions[focus] - camPosAu;
        double focusDistAu = focusRel.Length;
        Vector3D radialUp = (focusRel * -1.0).Normalized();
        if (radialUp.Length <= 0.0)
        {
            radialUp = new Vector3D(0.0, 1.0, 0.0);
        }

        double focusAtmoTopKm = AtmoTopFor(focus);
        double focusAltKm;
        if (focus == _targetBody && _terrain is not null)
        {
            focusAltKm = Math.Max(0.0, (focusDistAu * ScaleModelV2.AuKm) - (_terrain.RadiusKm + _terrain.HeightKm(radialUp)));
            if (showcase > 0.01 && focusAltKm < 0.005)
            {
                // Внешний показ корабля: не даём камере провалиться под склон рельефа.
                double liftAu = (0.005 - focusAltKm) / ScaleModelV2.AuKm;
                camPosAu = camPosAu + (radialUp * liftAu);
                focusRel = _bodyPositions[focus] - camPosAu;
                focusDistAu = focusRel.Length;
                radialUp = (focusRel * -1.0).Normalized();
                focusAltKm = Math.Max(0.0, (focusDistAu * ScaleModelV2.AuKm) - (_terrain.RadiusKm + _terrain.HeightKm(radialUp)));
            }
        }
        else
        {
            focusAltKm = Math.Max(0.0, (focusDistAu * ScaleModelV2.AuKm) - focusBody.Radius * ScaleModelV2.AuKm);
        }

        if (_manualMode)
        {
            atmoDensity = focusAtmoTopKm > 0.0
                ? Math.Pow(Math.Clamp(1.0 - (focusAltKm / focusAtmoTopKm), 0.0, 1.0), 1.35)
                : 0.0;
            double speedRender = 0.30 * (Input.IsKeyPressed(Key.Shift) ? 6.0 : 1.0);
            double targetHeat = SeamlessAutopilot.HeatShape(atmoDensity) * Math.Clamp(speedRender * 2.4, 0.0, 1.0);
            _manualHeat = _manualMoving
                ? SeamlessDeterministic.Lerp(_manualHeat, targetHeat, 1.0 - Math.Exp(-dt * 2.5))
                : _manualHeat * Math.Exp(-dt * 1.8);
            entryHeat = _manualHeat;
        }

        double targetAltKm = TargetAltitudeKm(camPosAu, _bodyPositions[_targetBody]);

        // --- Плоскости отсечения ---
        double clearanceRender = double.MaxValue;
        for (int i = 0; i < bodyCount; i++)
        {
            double cl = Math.Max(0.0, (((_bodyPositions[i] - camPosAu).Length - _model.Body(i).Radius) * unitsPerAu));
            if (i == _targetBody && _terrain is not null)
            {
                cl = Math.Max(0.0, targetAltKm) * unitsPerKm;
            }

            clearanceRender = Math.Min(clearanceRender, cl);
        }

        if (_model.HasStation)
        {
            double stationCl = Math.Max(0.0, (((stationPos - camPosAu).Length - _model.StationRadius) * unitsPerAu));
            clearanceRender = Math.Min(clearanceRender, stationCl);
        }

        if (!double.IsFinite(clearanceRender) || clearanceRender < 0.0)
        {
            clearanceRender = 0.0;
        }

        double distFocusR = focusDistAu * unitsPerAu;
        double radFocusR = focusBody.Radius * unitsPerAu;
        double altFocusR = Math.Max(0.0, distFocusR - radFocusR);
        double limb = Math.Sqrt(Math.Max(0.0, altFocusR * ((2.0 * radFocusR) + altFocusR)));
        double farPlanet = distFocusR + radFocusR;
        double farWanted = Math.Max(FarMinRender, Math.Min(farPlanet, Math.Max(FarMinRender, (1.05 * limb) + 0.5)));
        double near = Math.Clamp(Math.Max(0.02 * clearanceRender, farWanted / MaxDepthRatio), NearMinRender, NearMaxRender);
        double far = Math.Min(farWanted, near * MaxDepthRatio);
        far = Math.Max(far, near * 8.0);
        if (!double.IsFinite(near) || near <= 0.0)
        {
            near = NearMinRender;
        }

        if (!double.IsFinite(far) || far <= near)
        {
            far = near * 100.0;
        }

        _camera.Near = (float)near;
        _camera.Far = (float)far;
        _debugNear = near;
        _debugFar = far;
        _debugAltitudeKm = focusAltKm;
        _debugDensity = atmoDensity;
        _debugHeat = entryHeat;

        Basis camBasis = CameraBasis(ToGodot(forward), ToGodot(up));
        _camera.Transform = new Transform3D(camBasis, Vector3.Zero);

        // --- Небо, свет, туман ---
        Color atmoColor = focusPalette.Atmosphere;
        Color zenithColor = new(atmoColor.R * 0.34f, atmoColor.G * 0.50f, atmoColor.B * 0.84f);
        Color horizonColor = new(
            Mathf.Clamp((atmoColor.R * 0.82f) + 0.06f, 0.0f, 1.0f),
            Mathf.Clamp((atmoColor.G * 0.86f) + 0.08f, 0.0f, 1.0f),
            Mathf.Clamp((atmoColor.B * 0.94f) + 0.04f, 0.0f, 1.0f));
        Color fogColor = horizonColor.Darkened(0.10f);
        float lowSpec = _plan.LowSpecShaders ? 1.0f : 0.0f;
        Vector3 sunDirWorld = ToGodot((camPosAu * -1.0).Normalized());

        _skyMaterial.SetShaderParameter("seed", (float)(_worldSeed % 100000UL));
        _skyMaterial.SetShaderParameter("atmo_density", (float)Math.Clamp(atmoDensity, 0.0, 1.0));
        _skyMaterial.SetShaderParameter("atmo_color", atmoColor);
        _skyMaterial.SetShaderParameter("zenith_color", zenithColor);
        _skyMaterial.SetShaderParameter("horizon_color", horizonColor);
        _skyMaterial.SetShaderParameter("sun_color", _starColor);
        _skyMaterial.SetShaderParameter("up_direction", ToGodot(radialUp));
        _skyMaterial.SetShaderParameter("sun_direction", sunDirWorld);
        _skyMaterial.SetShaderParameter("cloud_amount", focusBody.Planet.Type == PlanetType.GasGiant ? 0.0f : focusPalette.Clouds);
        _skyMaterial.SetShaderParameter("star_brightness", 1.0f);
        _skyMaterial.SetShaderParameter("entry_heat", (float)Math.Clamp(entryHeat, 0.0, 1.0));
        if (!throttleBackground)
        {
            _skyMaterial.SetShaderParameter("anim_time", (float)_animTime);
        }

        _skyMaterial.SetShaderParameter("low_spec", lowSpec);

        Vector3 toStarGodot = sunDirWorld;
        Vector3 lightUp = Mathf.Abs(toStarGodot.Y) > 0.95f ? Vector3.Right : Vector3.Up;
        _sunLight.LookAtFromPosition(Vector3.Zero, -toStarGodot, lightUp);
        Vector3 fillUp = Mathf.Abs(forward.Y) > 0.95 ? Vector3.Right : Vector3.Up;
        _fillLight.LookAtFromPosition(Vector3.Zero, ToGodot(forward), fillUp);

        double fogNearKm;
        double fogFarKm;
        if (focusAltKm < focusAtmoTopKm * 1.4 && atmoDensity > 0.01)
        {
            double baseFar = Math.Max(30.0, Math.Min(180.0, _effectivePatchRadiusKm * 0.80));
            fogNearKm = 3.5 + (focusAltKm * 0.3);
            fogFarKm = baseFar + (focusAltKm * 3.5);
        }
        else
        {
            fogNearKm = 1e15;
            fogFarKm = 2e15;
        }

        double fogStartRender = fogNearKm * unitsPerKm;
        double fogEndRender = fogFarKm * unitsPerKm;

        // --- Звезда ---
        Vector3D starLocal = (Vector3D.Zero - camPosAu) * unitsPerAu;
        double starDistRender = starLocal.Length;
        _starNode.Position = ToGodot(starLocal);
        _starNode.Scale = Vector3.One * (float)(_model.StarRadius * unitsPerAu);
        _starNode.Visible = unitsPerAu < 20.0 && starDistRender < far * 1.5;

        double overviewAlpha = 1.0 - SeamlessDeterministic.SmoothStep(0.004, 0.12, maxW);

        bool glareVisible = overviewAlpha > 0.01 && starDistRender > 1e-9 && starDistRender < far * 1.6;
        _starGlare.Visible = glareVisible;
        if (glareVisible)
        {
            _starGlare.Position = ToGodot(starLocal);
            _starGlare.Scale = Vector3.One * (float)(starDistRender * 0.085);
            _starGlareMaterial.SetShaderParameter("alpha", (float)overviewAlpha);
            _starGlareMaterial.SetShaderParameter("anim_time", (float)_animTime);
        }

        bool ringsVisible = overviewAlpha > 0.01;
        _orbitNode.Visible = ringsVisible;
        if (ringsVisible)
        {
            UpdateOrbitRings(camPosAu, unitsPerAu, overviewAlpha);
        }

        // --- Планеты ---
        double sinkFactor = 1.0 - SeamlessDeterministic.SmoothStep(_geometry.AtmoTopKm * 0.8, _geometry.AtmoTopKm * 2.2, targetAltKm);
        double sinkKm = 0.25 * sinkFactor;
        double targetDetail = 0.2 + (0.8 * (1.0 - SeamlessDeterministic.SmoothStep(0.0, Math.Max(_geometry.AtmoTopKm * 2.5, 1.0), targetAltKm)));

        // Лимит активных объектов (MaxActiveObjects): полностью рендерятся только ближайшие тела,
        // остальные остаются орбитальными маркерами.
        if (_bodyDistances.Length != bodyCount)
        {
            _bodyDistances = new double[bodyCount];
            _bodyOrder = new int[bodyCount];
            _bodyActiveMask = new bool[bodyCount];
        }

        for (int i = 0; i < bodyCount; i++)
        {
            _bodyDistances[i] = (_bodyPositions[i] - camPosAu).Length;
            _bodyOrder[i] = i;
            _bodyActiveMask[i] = false;
        }

        for (int a = 1; a < bodyCount; a++)
        {
            int key = _bodyOrder[a];
            double keyDistance = _bodyDistances[key];
            int b = a - 1;
            while (b >= 0 && _bodyDistances[_bodyOrder[b]] > keyDistance)
            {
                _bodyOrder[b + 1] = _bodyOrder[b];
                b--;
            }

            _bodyOrder[b + 1] = key;
        }

        int fullBodies = Math.Clamp(_plan.MaxActiveBodies, 1, bodyCount);
        for (int k = 0; k < fullBodies; k++)
        {
            _bodyActiveMask[_bodyOrder[k]] = true;
        }

        _activeBodiesRendered = fullBodies;
        double objectDistanceScale = Math.Clamp(_plan.ObjectDistanceScale, WorldQualitySettings.MinObjectDistance / 100.0, WorldQualitySettings.MaxObjectDistance / 100.0);
        // Пороги LOD и видимости калиброваны по High School (150%): меньше дальность — раньше упрощение.
        double objectLodFactor = 1.5 / objectDistanceScale;
        double objectVisibility = far * 1.6 * (objectDistanceScale / 1.5);

        for (int i = 0; i < _planets.Count; i++)
        {
            PlanetNode planet = _planets[i];
            bool bodyActive = i < _bodyActiveMask.Length && _bodyActiveMask[i];
            planet.Sphere.Visible = bodyActive;
            Vector3D rel = (_bodyPositions[i] - camPosAu) * unitsPerAu;
            double distRender = rel.Length;
            float radiusRender = (float)(_model.Body(i).Radius * unitsPerAu);
            float sphereScale = radiusRender;
            if (i == _targetBody)
            {
                sphereScale = Math.Max(1e-6f, radiusRender - (float)(sinkKm * unitsPerKm));
            }

            planet.Sphere.Position = ToGodot(rel);
            planet.Sphere.Scale = Vector3.One * sphereScale;

            int lod = 0;
            if (i == _targetBody && bodyActive)
            {
                double angular = radiusRender / Math.Max(distRender, 1e-12);
                int current = planet.CurrentLod < 0 ? 0 : planet.CurrentLod;
                double nearThreshold = (current >= 2 ? 0.10 : 0.13) * objectLodFactor;
                double midThreshold = (current >= 1 ? 0.016 : 0.022) * objectLodFactor;
                lod = angular > nearThreshold ? 2 : angular > midThreshold ? 1 : 0;
            }

            if (lod != planet.CurrentLod)
            {
                planet.CurrentLod = lod;
                planet.Sphere.Mesh = _lodMeshes[lod] ?? _lodMeshes[0];
            }

            double angularRadius = radiusRender / Math.Max(distRender, 1e-12);
            double markerAlpha = (1.0 - SeamlessDeterministic.SmoothStep(0.0028, 0.0075, angularRadius)) * overviewAlpha;
            bool markerVisible = markerAlpha > 0.01 && distRender < objectVisibility;
            planet.Marker.Visible = markerVisible;

            if (throttleBackground)
            {
                // Энергосбережение: фоновые юниформы планет обновляются через кадр.
                if (markerVisible)
                {
                    planet.Marker.Position = ToGodot(rel);
                    float halfExtent = (float)Math.Max(radiusRender * 2.0, distRender * 0.055);
                    planet.Marker.Scale = Vector3.One * halfExtent;
                    planet.MarkerMaterial.SetShaderParameter("alpha", (float)markerAlpha);
                }

                continue;
            }

            Vector3D starFromPlanet = _bodyPositions[i] * -1.0;
            Vector3 sunDir = ToGodot(starFromPlanet.Normalized());
            planet.Surface.SetShaderParameter("sun_direction", sunDir);
            planet.Surface.SetShaderParameter("anim_time", (float)_animTime);
            planet.Surface.SetShaderParameter("detail", i == _targetBody ? (float)targetDetail : 0.15f);
            planet.Surface.SetShaderParameter("entry_heat", i == focus ? (float)Math.Clamp(entryHeat, 0.0, 1.0) : 0.0f);
            planet.Surface.SetShaderParameter("fog_color", fogColor);
            planet.Surface.SetShaderParameter("fog_start", (float)fogStartRender);
            planet.Surface.SetShaderParameter("fog_end", (float)fogEndRender);
            planet.AtmosphereMaterial.SetShaderParameter("sun_direction", sunDir);
            planet.AtmosphereMaterial.SetShaderParameter("entry_heat", i == focus ? (float)Math.Clamp(entryHeat, 0.0, 1.0) : 0.0f);
            double shellBoost = i == focus ? 0.3 * entryHeat : 0.0;
            planet.AtmosphereMaterial.SetShaderParameter("intensity", planet.AtmoBase * (float)(1.1 + shellBoost) * planet.AtmoRimFactor);

            if (markerVisible)
            {
                planet.Marker.Position = ToGodot(rel);
                float halfExtent = (float)Math.Max(radiusRender * 2.0, distRender * 0.055);
                planet.Marker.Scale = Vector3.One * halfExtent;
                planet.MarkerMaterial.SetShaderParameter("alpha", (float)markerAlpha);
                planet.MarkerMaterial.SetShaderParameter("anim_time", (float)_animTime);
            }
        }

        // --- Станция ---
        if (_stationNode is not null)
        {
            Vector3D stRel = (stationPos - camPosAu) * unitsPerAu;
            double stDist = stRel.Length;
            bool stationVisible = _model.HasStation && unitsPerAu > (200.0 * objectLodFactor);
            _stationNode.Visible = stationVisible;
            if (stationVisible)
            {
                _stationNode.Position = ToGodot(stRel);
                _stationNode.Scale = Vector3.One * (float)unitsPerKm;
                if (_stationRing is not null)
                {
                    _stationRing.Basis = _stationRingBase.Rotated(Vector3.Up, (float)(0.35 * _animTime));
                }
            }

            if (_stationMarker is not null && _stationMarkerMaterial is not null)
            {
                double stationAngular = (_model.StationRadius * unitsPerAu) / Math.Max(stDist, 1e-12);
                double stationMarkerAlpha = (1.0 - SeamlessDeterministic.SmoothStep(0.0015, 0.005, stationAngular)) * overviewAlpha;
                bool stMarkerVisible = _model.HasStation && stationMarkerAlpha > 0.01 && stDist < objectVisibility;
                _stationMarker.Visible = stMarkerVisible;
                if (stMarkerVisible)
                {
                    _stationMarker.Position = ToGodot(stRel);
                    _stationMarker.Scale = Vector3.One * (float)Math.Max(_model.StationRadius * unitsPerAu * 2.0, stDist * 0.06);
                    _stationMarkerMaterial.SetShaderParameter("alpha", (float)stationMarkerAlpha);
                    _stationMarkerMaterial.SetShaderParameter("anim_time", (float)_animTime);
                }
            }
        }

        // --- Рельеф и площадка ---
        bool patchVisible = focus == _targetBody && targetAltKm < (_geometry.AtmoTopKm * MaxPatchAltitudeFactor) + 1.0
            && _terrainAnchor is not null && _terrain is not null;
        if (_terrainAnchor is not null && _terrainMaterial is not null)
        {
            _terrainAnchor.Visible = patchVisible;
            if (patchVisible)
            {
                Vector3D anchorAu = _bodyPositions[_targetBody] + (_geometry.SiteDir * _geometry.SiteSurfaceRadiusAu);
                _terrainAnchor.Position = ToGodot((anchorAu - camPosAu) * unitsPerAu);
                _terrainAnchor.Basis = Basis.Identity.Scaled(Vector3.One * (float)unitsPerKm);
                _terrainMaterial.SetShaderParameter("sun_direction", ToGodot((_bodyPositions[_targetBody] * -1.0).Normalized()));
                _terrainMaterial.SetShaderParameter("fog_color", fogColor);
                _terrainMaterial.SetShaderParameter("fog_start", (float)fogStartRender);
                _terrainMaterial.SetShaderParameter("fog_end", (float)fogEndRender);
                _terrainMaterial.SetShaderParameter("anim_time", (float)_animTime);
                _terrainMaterial.SetShaderParameter("entry_heat", (float)Math.Clamp(entryHeat, 0.0, 1.0));
            }
        }

        // --- Корабль игрока ---
        if (_shipRig is not null && _shipModel is not null)
        {
            bool showShip = false;
            if (!_manualMode && showcase > 0.55)
            {
                showShip = true;
                Vector3D local = ((shipPosAu - camPosAu) * unitsPerAu)
                    + (_geometry.SiteDir * (ShowcaseShipLiftKm * unitsPerKm));
                Basis rot = BasisFromAxes(
                    ToGodot(_geometry.SideRightDir),
                    ToGodot(_geometry.SiteDir),
                    ToGodot(_geometry.HeadingDir * -1.0));
                float shipScale = 0.001f * (float)unitsPerKm;
                _shipRig.Transform = new Transform3D(rot.Scaled(Vector3.One * shipScale), ToGodot(local));
            }
            else if (!_manualMode && overviewRig > 0.03)
            {
                showShip = true;
                float distance = (float)Math.Max(near * 11.0, 1e-5);
                Vector3 rigPosition = camBasis * new Vector3(0.26f * distance, -0.16f * distance, -distance);
                Basis rigRotation = camBasis * Basis.FromEuler(new Vector3(-0.08f, 0.22f, 0.10f));
                float shipScale = distance * 0.052f;
                _shipRig.Transform = new Transform3D(rigRotation.Scaled(Vector3.One * shipScale), rigPosition);
            }

            _shipRig.Visible = showShip;
            if (showShip && !throttleBackground && _plan.ShowShipBlinkLights)
            {
                IReadOnlyList<MeshInstance3D> lights = _shipModel.BlinkLights;
                for (int k = 0; k < lights.Count; k++)
                {
                    float pulse = Math.Sin((_animTime * 2.6) + (k * 1.7)) > -0.1 ? 1.0f : 0.35f;
                    lights[k].Scale = Vector3.One * pulse;
                }
            }
        }
    }

    private void UpdateOrbitRings(Vector3D camPosAu, double unitsPerAu, double overviewAlpha)
    {
        _orbitMesh.ClearSurfaces();
        _orbitMesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        for (int i = 0; i < _orbitPaths.Count; i++)
        {
            Vector3D[] path = _orbitPaths[i];
            int count = path.Length;
            if (count < 2)
            {
                continue;
            }

            Color color = _orbitColors[i] * 0.85f;
            _orbitMesh.SurfaceSetColor(new Color(color.R, color.G, color.B, 1.0f));
            Vector3 previous = ToGodot((path[count - 1] - camPosAu) * unitsPerAu);
            for (int k = 0; k < count; k++)
            {
                Vector3 current = ToGodot((path[k] - camPosAu) * unitsPerAu);
                _orbitMesh.SurfaceAddVertex(previous);
                _orbitMesh.SurfaceAddVertex(current);
                previous = current;
            }
        }

        _orbitMesh.SurfaceEnd();
        _orbitMaterial.SetShaderParameter("alpha", (float)(0.34 * overviewAlpha));
    }
}
