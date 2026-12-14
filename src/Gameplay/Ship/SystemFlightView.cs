using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Guide;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Полёт по звёздной системе в духе Elite: <b>вид от первого лица</b> из кабины, звёздная пыль,
/// летящая мимо (ощущение скорости), прицел по центру и приборная панель со сканером.
/// </summary>
/// <remarks>
/// <para>
/// Модель полёта — элитовская (см. <see cref="FlightMode.EliteAligned"/>): скорость направлена вдоль
/// носа, тангаж/крен для разворота. Камера стоит в носу корабля и смотрит вперёд, поэтому при
/// манёвре вращается всё звёздное окружение.
/// </para>
/// <para>
/// Звёздная пыль — облако частиц вокруг корабля с заворачиванием (wrap) по границам бокса: корабль
/// «пролетает» сквозь бесконечное поле пыли, что и даёт ощущение скорости.
/// </para>
/// <para>
/// Управление (как в Elite): W/S — тангаж, A/D — крен, Q/E — рыскание, Shift — разгон, Ctrl — торможение,
/// T — цель, F — стыковка, Esc — меню.
/// </para>
/// </remarks>
public partial class SystemFlightView : Node3D
{
    private const double FixedDelta = 1.0 / 60.0;
    private const int DustCount = 420;
    private const float DustBox = 8.0f;
    private const float DustStreakSpeedFactor = 0.5f;
    private const float DustStreakMin = 0.1f;
    private const float DustStreakMax = 4.0f;
    // 0.001 при Far=40000 ломает depth-преcision в Compatibility/ANGLE: вся геометрия пропадает.
    // 0.01 достаточно близко для станции (0.006 SU) и планет (0.012+ SU).
    private const float CameraNear = 0.01f;
    private const float CameraFar = 40000.0f;
    private const float EyeOffset = 0.002f;
    private const float BaseFov = 78.0f;
    private const float SpeedFovKick = 14.0f;
    // Калибровка под тиковый ввод: импульс мыши теперь применяется и затухает на фиксированном шаге 1/60,
    // поэтому 0.035 * 0.92 даёт тот же суммарный угол поворота, что и прежняя 60-fps схема.
    private const float MouseSensitivity = 0.0322f;
    private const float ScannerRange = 9000.0f;
    private const double VelocityMarkerThreshold = 0.05;
    private const double ThrustResponse = 9.0;
    // Не больше ~83 мс симуляции за кадр: после хитча отбрасываем задолженность,
    // иначе телепорт-рывок и риск спирали смерти (тик дороже бюджета кадра).
    private const int MaxSimStepsPerFrame = 5;

    private GameServer _server = null!;
    private GameClient _client = null!;
    private StarSystemModel _model = null!;

    private Camera3D _camera = null!;
    private MeshInstance3D _starNode = null!;
    private Node3D _stationNode = null!;
    private MeshInstance3D? _stationRing;
    private Basis _stationRingBaseBasis = Basis.Identity;
    private ShipHud _hud = null!;
    private MarketPanel _marketPanel = null!;
    private ComputerPanel _computerPanel = null!;
    private GuidePanel _guidePanel = null!;
    private SystemMapOverlay _mapOverlay = null!;
    private WarpOverlay _warp = null!;
    private bool _leaving;
    private bool _marketOpen;
    private bool _computerOpen;
    private bool _guideOpen;
    private bool _mapOpen;
    private bool _ignoreEscapeUntilRelease;
    private bool _prevDockedStation;
    private Label _status = null!;
    private Label _targetInfo = null!;
    private Label _help = null!;

    private readonly List<MeshInstance3D> _planetNodes = new();
    private readonly List<ShaderMaterial> _planetMaterials = new();
    private readonly List<(int BodyIndex, ShaderMaterial Material)> _atmosphereMaterials = new();

    private MultiMesh _dust = null!;
    private MultiMeshInstance3D _dustNode = null!;
    private Vector3[] _dustPositions = null!;
    private DeterministicRandom _dustRandom = null!;

    private double _accumulator;
    private long _commandSequence;
    private Vector3D _lastThrust = new(123.0, 123.0, 123.0);
    private Vector3D _lastRotation = new(123.0, 123.0, 123.0);
    private Vector3D _mouseRotation = Vector3D.Zero;
    private Vector2 _mouseDelta = Vector2.Zero;
    private double _thrustLevel;
    private SimulationSnapshot? _prevSnapshot;
    private SimulationSnapshot? _currSnapshot;
    private readonly HashSet<Key> _pressedLastFrame = new();
    private static readonly Key[] GuideKeys =
    {
        Key.Up, Key.Down, Key.Left, Key.Right, Key.W, Key.S,
        Key.Enter, Key.Space, Key.Tab, Key.Backspace, Key.Pageup, Key.Pagedown,
    };

    /// <inheritdoc />
    public override void _Ready()
    {
        Log.AddSink(new GodotLogSink());
        GameContext.EnsureSaveDirectory();

        _hud = GetNode<ShipHud>("Hud/Scanner");
        _marketPanel = GetNode<MarketPanel>("Hud/Market");
        _computerPanel = GetNode<ComputerPanel>("Hud/Computer");
        _guidePanel = GetNode<GuidePanel>("Hud/Guide");
        _mapOverlay = GetNode<SystemMapOverlay>("Hud/MapOverlay");
        _status = GetNode<Label>("Hud/Status");
        _targetInfo = GetNode<Label>("Hud/TargetInfo");
        _help = GetNode<Label>("Hud/Help");
        _help.Text = "W/S — тангаж · A/D — крен · Q/E — рыскание · мышь — прицел · Shift/Ctrl — тяга · X — суперкруиз · T — цель · F — планета · G — станция · M — рынок · Tab — карта · C — борт. ПК · H — путеводитель · Esc — меню";
        _marketPanel.Visible = false;
        _computerPanel.Visible = false;
        _guidePanel.Visible = false;
        _mapOverlay.Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;

        // Постоянный autoload-оверлей перехода (переживает смену сцены под непрозрачным порталом).
        _warp = GetNode<WarpOverlay>("/root/WarpOverlay");

        StartLocalHost();
        BuildScene();
        BuildStardust();

        if (_model.BodyCount > 0)
        {
            _client.Send(new SetTargetCommand(1, _commandSequence++, 0));
        }

        Log.Info("SystemFlightView", "Полёт (вид от первого лица) запущен.");
    }

    private void StartLocalHost()
    {
        ulong worldSeed = GameContext.GetOrCreate().WorldSeed;
        _server = new GameServer(worldSeed);

        _commandSequence = 0;
        _accumulator = 0.0;
        _prevSnapshot = null;
        _currSnapshot = null;
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        _thrustLevel = 0.0;

        // Ищем первую систему галактики со станцией (для наглядной демонстрации торговли).
        GalaxyData galaxy = GameContext.GetOrCreate().GetGalaxy(0);
        int systemIndex = 0;
        for (int s = 0; s < galaxy.StarCount; s++)
        {
            if (StarSystemModel.Create(galaxy, s).HasStation)
            {
                systemIndex = s;
                break;
            }
        }

        // Сначала переключаем систему, затем подключаем клиента: стартовый снимок (тик 0) сразу
        // относится к нужной системе и служит опорой интерполяции для первых же кадров.
        _server.SetCurrentSystem(0, systemIndex);
        _model = StarSystemModel.Create(galaxy, systemIndex);

        LoopbackTransport.CreatePair(out LoopbackTransport clientEnd, out LoopbackTransport serverEnd);
        _client = new GameClient(clientEnd);
        _server.AddConnection(1, serverEnd);
        _prevSnapshot = _client.Latest;
        _currSnapshot = _client.Latest;
    }

    private void BuildScene()
    {
        // Процедурное небо: звёзды и галактическая полоса считаются из сида мира,
        // поэтому фон детерминирован и не требует текстур/скайбоксов.
        // У холодных красных карликов (M) небо заменяется полярным сиянием.
        bool auroraSky = _model.System.Star == SpectralClass.M;
        var skyMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(auroraSky
                ? "res://assets/shaders/aurora_sky.gdshader"
                : "res://assets/shaders/space_sky.gdshader"),
        };
        float skySeed = (float)(GameContext.GetOrCreate().WorldSeed % 100000UL);
        skyMaterial.SetShaderParameter("seed", skySeed);
        if (auroraSky)
        {
            skyMaterial.SetShaderParameter("intensity", 1.0f);
            skyMaterial.SetShaderParameter("speed", 1.0f);
        }

        var sky = new Sky
        {
            SkyMaterial = skyMaterial,
            RadianceSize = Sky.RadianceSizeEnum.Size256,
            ProcessMode = Sky.ProcessModeEnum.Realtime,
        };

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            BackgroundColor = new Color(0.004f, 0.005f, 0.014f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.18f, 0.20f, 0.28f),
            AmbientLightEnergy = 0.45f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
        AddChild(new WorldEnvironment { Name = "Environment", Environment = environment });

        (Color starColor, float energy) = PlanetVisuals.Star(_model.System.Star);

        // Звезда: лимб-затемнение и грануляция вместо плоского залитого круга.
        var starMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/star_surface.gdshader"),
        };
        starMaterial.SetShaderParameter("star_color", starColor);
        starMaterial.SetShaderParameter("hot_color", starColor.Lightened(0.22f));
        starMaterial.SetShaderParameter("energy", 0.95f);
        starMaterial.SetShaderParameter("granulation", 0.6f);
        starMaterial.SetShaderParameter("seed", (float)(GameContext.GetOrCreate().WorldSeed % 997UL));

        float starRadius = (float)_model.StarRadius;
        _starNode = new MeshInstance3D
        {
            Name = "Star",
            Mesh = new SphereMesh { Radius = starRadius, Height = starRadius * 2.0f, RadialSegments = 64, Rings = 32 },
            MaterialOverride = starMaterial,
        };
        AddChild(_starNode);

        // Корона: аддитивный билборд с процедурными лучами.
        var coronaMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/star_corona.gdshader"),
        };
        coronaMaterial.SetShaderParameter("corona_color", starColor);
        coronaMaterial.SetShaderParameter("core_ratio", 1.0f / 6.0f);
        coronaMaterial.SetShaderParameter("seed", (float)(GameContext.GetOrCreate().WorldSeed % 997UL));
        float coronaSize = starRadius * 6.0f;
        var corona = new MeshInstance3D
        {
            Name = "StarCorona",
            Mesh = new QuadMesh { Size = new Vector2(coronaSize, coronaSize) },
            MaterialOverride = coronaMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _starNode.AddChild(corona);

        if (_model.System.Star != SpectralClass.BlackHole)
        {
            // Свет — ребёнок звезды: при floating origin звезда смещается на -ship,
            // и источник света должен следовать за ней, а не висеть у корабля.
            _starNode.AddChild(new OmniLight3D
            {
                Name = "StarLight",
                LightColor = starColor,
                LightEnergy = energy,
                OmniRange = 20000.0f,
                OmniAttenuation = 0.4f,
            });
        }

        for (int i = 0; i < _model.BodyCount; i++)
        {
            PlanetType planetType = _model.Body(i).Planet.Type;
            PlanetVisuals.Palette palette = PlanetVisuals.For(planetType);
            float radius = (float)_model.Body(i).Radius;
            float planetSeed = (float)(GameContext.GetOrCreate().WorldSeed % 7919UL) + (i * 13.37f);

            // Процедурная сфера: свой шейдер на тип планеты (газовые гиганты, океанические,
            // джунгли, вулканические, каменистые/пустынные); остальные — базовый planet_surface.
            ShaderMaterial material = CreatePlanetMaterial(planetType, palette, planetSeed, starColor);
            _planetMaterials.Add(material);

            var mesh = new MeshInstance3D
            {
                Name = $"Planet_{i}",
                Mesh = new SphereMesh { Radius = radius, Height = radius * 2.0f, RadialSegments = 48, Rings = 24 },
                MaterialOverride = material,
            };
            AddChild(mesh);
            _planetNodes.Add(mesh);

            // Атмосфера: только у планет, которым она физически уместна.
            if (palette.HasWater || palette.Clouds > 0.15f)
            {
                var atmosphereMaterial = new ShaderMaterial
                {
                    Shader = GD.Load<Shader>("res://assets/shaders/planet_atmosphere.gdshader"),
                };
                atmosphereMaterial.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                atmosphereMaterial.SetShaderParameter("intensity", 0.75f);
                atmosphereMaterial.SetShaderParameter("rim_power", 2.6f);
                _atmosphereMaterials.Add((i, atmosphereMaterial));

                mesh.AddChild(new MeshInstance3D
                {
                    Name = "Atmosphere",
                    Mesh = new SphereMesh
                    {
                        Radius = radius * 1.05f,
                        Height = radius * 2.10f,
                        RadialSegments = 48,
                        Rings = 24,
                    },
                    MaterialOverride = atmosphereMaterial,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }

        BuildStation();
        _camera = new Camera3D { Name = "Camera", Current = true, Fov = BaseFov, Near = CameraNear, Far = CameraFar };
        AddChild(_camera);
    }

    private static ShaderMaterial CreatePlanetMaterial(
        PlanetType type,
        PlanetVisuals.Palette palette,
        float planetSeed,
        Color starColor)
    {
        string shaderPath = type switch
        {
            PlanetType.GasGiant => "res://assets/shaders/gas_giant_storm.gdshader",
            PlanetType.Oceanic => "res://assets/shaders/earthlike_ocean.gdshader",
            PlanetType.Jungle => "res://assets/shaders/earthlike_planet.gdshader",
            PlanetType.Volcanic => "res://assets/shaders/boiling_planet.gdshader",
            PlanetType.Ice => "res://assets/shaders/ice_planet.gdshader",
            PlanetType.Rocky or PlanetType.Desert => "res://assets/shaders/barren_planet.gdshader",
            _ => "res://assets/shaders/planet_surface.gdshader",
        };

        var material = new ShaderMaterial { Shader = GD.Load<Shader>(shaderPath) };
        Color lightColor = starColor.Lightened(0.2f);
        material.SetShaderParameter("seed", planetSeed);
        material.SetShaderParameter("sun_direction", new Vector3(0f, 0f, 1f));

        switch (type)
        {
            case PlanetType.GasGiant:
                material.SetShaderParameter("speed", 0.7f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("color_storm", palette.Atmosphere.Darkened(0.25f));
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Oceanic:
                material.SetShaderParameter("speed", 1.0f);
                material.SetShaderParameter("ocean_deep", palette.Deep);
                material.SetShaderParameter("ocean_shallow", palette.Deep.Lerp(palette.Atmosphere, 0.45f));
                material.SetShaderParameter("land_low", palette.Land);
                material.SetShaderParameter("land_high", palette.High);
                material.SetShaderParameter("desert_color", new Color(0.72f, 0.58f, 0.36f));
                material.SetShaderParameter("ice_color", new Color(0.9f, 0.94f, 0.99f));
                material.SetShaderParameter("cloud_color", new Color(0.9f, 0.9f, 0.9f));
                material.SetShaderParameter("cloud_coverage", Mathf.Clamp(palette.Clouds + 0.15f, 0.25f, 0.7f));
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Jungle:
                material.SetShaderParameter("speed", 1.0f);
                material.SetShaderParameter("ocean_color", palette.Deep);
                material.SetShaderParameter("shallow_color", palette.Deep.Lerp(palette.Atmosphere, 0.4f));
                material.SetShaderParameter("land_color_1", palette.Land);
                material.SetShaderParameter("land_color_2", palette.High.Lerp(palette.Land, 0.5f));
                material.SetShaderParameter("cloud_amount", Mathf.Clamp((palette.Clouds * 1.2f) + 0.4f, 0.3f, 0.95f));
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Volcanic:
                material.SetShaderParameter("speed", 1.0f);
                material.SetShaderParameter("heat", 1.0f);
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Ice:
                material.SetShaderParameter("speed", 0.03f);
                material.SetShaderParameter("snow_color", palette.High);
                material.SetShaderParameter("ice_color", palette.Land);
                material.SetShaderParameter("sea_color", palette.Deep);
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("cloud_amount", palette.Clouds);
                break;

            case PlanetType.Rocky:
            case PlanetType.Desert:
                material.SetShaderParameter("color_light", palette.High.Lerp(palette.Land, 0.35f));
                material.SetShaderParameter("color_dark", palette.Deep);
                material.SetShaderParameter("light_color", lightColor);
                break;

            default:
                material.SetShaderParameter("base_color", palette.Land);
                material.SetShaderParameter("accent_color", palette.Deep);
                material.SetShaderParameter("high_color", palette.High);
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("emission_color", palette.EmissiveColor);
                material.SetShaderParameter("emission_strength", palette.Emissive);
                material.SetShaderParameter("bands", palette.GasBands ? 1.0f : 0.0f);
                material.SetShaderParameter("sea_level", palette.SeaLevel);
                material.SetShaderParameter("has_water", palette.HasWater ? 1.0f : 0.0f);
                material.SetShaderParameter("clouds_amount", palette.Clouds);
                break;
        }

        return material;
    }

    private void BuildStation()
    {
        if (!_model.HasStation)
        {
            _stationNode = new MeshInstance3D { Visible = false };
            AddChild(_stationNode);
            return;
        }

        float r = (float)SystemScale.StationRadius;
        var hull = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.52f, 0.56f, 0.62f),
            Metallic = 0.75f,
            Roughness = 0.35f,
        };
        var panel = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.32f, 0.38f),
            Metallic = 0.6f,
            Roughness = 0.5f,
            EmissionEnabled = true,
            Emission = new Color(0.10f, 0.35f, 0.5f),
            EmissionEnergyMultiplier = 0.35f,
        };
        var light = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1.0f, 0.55f, 0.2f),
        };

        // Корпус — «Кориолис»: сплющенный октаэдр из двух пирамид плюс вращающийся тор.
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

        // Вращающийся тор — главный визуальный признак станции.
        var ring = new MeshInstance3D
        {
            Name = "Ring",
            Mesh = new TorusMesh
            {
                InnerRadius = r * 0.92f,
                OuterRadius = r * 1.12f,
                Rings = 48,
                RingSegments = 12,
            },
            MaterialOverride = panel,
        };
        ring.RotateX(Mathf.Pi * 0.5f);
        _stationNode.AddChild(ring);
        _stationRing = ring;
        _stationRingBaseBasis = ring.Basis;

        // Доковый коридор и огни.
        var dock = new MeshInstance3D
        {
            Name = "Dock",
            Mesh = new BoxMesh { Size = new Vector3(r * 0.5f, r * 0.9f, r * 0.5f) },
            MaterialOverride = panel,
        };
        dock.Position = new Vector3(0f, 0f, r * 1.15f);
        _stationNode.AddChild(dock);

        for (int i = 0; i < 4; i++)
        {
            float angle = Mathf.Tau * i / 4f;
            var beacon = new MeshInstance3D
            {
                Name = $"Beacon{i}",
                Mesh = new SphereMesh { Radius = r * 0.06f, Height = r * 0.12f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = light,
            };
            beacon.Position = new Vector3(Mathf.Cos(angle) * r * 1.15f, 0f, Mathf.Sin(angle) * r * 1.15f);
            _stationNode.AddChild(beacon);
        }

        AddChild(_stationNode);
    }

    private void BuildStardust()
    {
        // Тонкие вытянутые «искры» вместо квадратов: при скорости они дают streaks,
        // а не равномерные точки. Геометрия — процедурная, без текстур.
        var shard = new BoxMesh { Size = new Vector3(0.0015f, 0.0015f, 0.35f) };
        shard.Material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.85f, 0.93f, 1.0f, 0.65f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DisableReceiveShadows = true,
        };

        _dust = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = shard,
            InstanceCount = DustCount,
        };

        _dustNode = new MultiMeshInstance3D { Name = "Stardust", Multimesh = _dust };
        AddChild(_dustNode);

        // Детерминированное поле пыли: одинаковый мир — одинаковое звёздное окружение.
        _dustRandom = new DeterministicRandom(GameContext.GetOrCreate().WorldSeed, 0x5DA57UL);
        _dustPositions = new Vector3[DustCount];
        // Floating origin: корабль в начале координат, поэтому пыль строится вокруг нуля.
        for (int i = 0; i < DustCount; i++)
        {
            _dustPositions[i] = RandomInBox(_dustRandom, DustBox);
            _dust.SetInstanceTransform(i, new Transform3D(Basis.Identity, _dustPositions[i]));
        }
    }

    private static Vector3 RandomInBox(DeterministicRandom rng, float half) => new(
        rng.NextFloat(-half, half),
        rng.NextFloat(-half, half),
        rng.NextFloat(-half, half));

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Input.IsKeyPressed(Key.Escape))
        {
            _ignoreEscapeUntilRelease = false;
        }

        // Esc закрывает карту/рынок/терминал/путеводитель, если они открыты; иначе — выход в меню.
        bool modalOpen = _marketOpen || _computerOpen || _guideOpen || _mapOpen;
        if (Input.IsKeyPressed(Key.Escape) && !modalOpen && !_ignoreEscapeUntilRelease && !_leaving && !_warp.IsTransitioning)
        {
            _leaving = true;
            _help.Visible = false;
            _status.Visible = false;
            _targetInfo.Visible = false;
            Input.MouseMode = Input.MouseModeEnum.Visible;
            // Замороженный кадр (3D + HUD) втягивается в портал, под непрозрачным порталом
            // открывается меню, затем портал раскрывает уже кадр меню.
            _warp.ChangeSceneAbsorb(
                "res://src/UI/Menus/MainMenu.tscn",
                WarpOverlay.DefaultAbsorb,
                WarpOverlay.DefaultHold,
                WarpOverlay.DefaultRelease);
            return;
        }

        if (_leaving)
        {
            return;
        }

        HandleCommands();
        modalOpen = _marketOpen || _computerOpen || _guideOpen || _mapOpen;

        // Фиксированный шаг симуляции: затухание мыши и сглаживание тяги выполняются
        // внутри каждого тика (ApplyTickInput), поэтому отклик не зависит от FPS.
        _accumulator += delta;
        double maxBacklog = FixedDelta * MaxSimStepsPerFrame;
        if (_accumulator > maxBacklog)
        {
            // Хитч длиннее бюджета кадра: отбрасываем задолженность, симуляция чуть замедляется
            // вместо многотыкового телепорта и спирали смерти.
            _accumulator = maxBacklog;
        }

        int steps = 0;
        while (_accumulator >= FixedDelta && steps < MaxSimStepsPerFrame)
        {
            if (!modalOpen)
            {
                ApplyTickInput(FixedDelta);
            }

            _server.Step(FixedDelta);
            _accumulator -= FixedDelta;
            steps++;
            CaptureLatestSnapshot();
        }

        if (_accumulator >= FixedDelta)
        {
            _accumulator %= FixedDelta;
        }

        SimulationSnapshot? currentSnapshot = _currSnapshot;
        if (currentSnapshot is null)
        {
            return;
        }

        // Интерполяция представления между двумя последними тиками: alpha — остаток аккумулятора.
        // present отстаёт от последнего тика на (1 − alpha)·dt (в среднем полтика) и растёт линейно
        // с реальным временем кадра независимо от того, сколько тиков выполнилось в кадре.
        double alpha = FlightPresentationInterpolator.ComputeAlpha(_accumulator, FixedDelta);
        SimulationSnapshot previousSnapshot = _prevSnapshot ?? currentSnapshot;
        if (previousSnapshot.Tick != currentSnapshot.Tick - 1
            || FlightPresentationInterpolator.IsDiscontinuity(previousSnapshot, currentSnapshot, FixedDelta))
        {
            // Первый снимок, телепорт, смена системы или аномальный скачок — без смешивания.
            previousSnapshot = currentSnapshot;
            alpha = 1.0;
        }

        SimulationSnapshot present = FlightPresentationInterpolator.Interpolate(previousSnapshot, currentSnapshot, alpha);

        // ПК — дискретное состояние без интерполяции; карта, мир, камера, пыль и HUD — от present.
        _computerPanel.Snapshot = currentSnapshot;
        _mapOverlay.Snapshot = present;
        _mapOverlay.Model = _model;
        UpdatePlanets(present);
        UpdateCamera(present, delta);
        UpdateStardust(present, delta);
        UpdateHud(present);
    }

    private void CaptureLatestSnapshot()
    {
        SimulationSnapshot? snapshot = _client.Latest;
        if (snapshot is null)
        {
            return;
        }

        if (_currSnapshot is null)
        {
            _prevSnapshot = snapshot;
            _currSnapshot = snapshot;
        }
        else if (snapshot.Tick != _currSnapshot.Tick)
        {
            _prevSnapshot = _currSnapshot;
            _currSnapshot = snapshot;
        }
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (_marketOpen || _computerOpen || _guideOpen || _mapOpen || Input.MouseMode != Input.MouseModeEnum.Captured)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            // Копим движение мыши до ближайшего фиксированного тика: без затухания и clamp на событие,
            // иначе импульс зависит от FPS и числа событий в кадре.
            _mouseDelta += motion.Relative;
        }
    }

    private void HandleCommands()
    {
        // Экран рынка: управление только выбором товара и торговлей.
        if (_marketOpen)
        {
            bool closeMarketByEsc = PressedOnce(Key.Escape);
            if (PressedOnce(Key.M) || closeMarketByEsc)
            {
                _ignoreEscapeUntilRelease = closeMarketByEsc;
                _marketOpen = false;
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
            else if (PressedOnce(Key.Up) || PressedOnce(Key.W))
            {
                _marketPanel.Selected = System.Math.Max(0, _marketPanel.Selected - 1);
            }
            else if (PressedOnce(Key.Down) || PressedOnce(Key.S))
            {
                int count = _client.Latest?.Market.Count ?? 0;
                _marketPanel.Selected = System.Math.Min(count - 1, _marketPanel.Selected + 1);
            }
            else if (PressedOnce(Key.B))
            {
                _client.Send(new BuyCommodityCommand(1, _commandSequence++, _marketPanel.Selected, 1));
            }
            else if (PressedOnce(Key.N))
            {
                _client.Send(new SellCommodityCommand(1, _commandSequence++, _marketPanel.Selected, 1));
            }

            return;
        }

        // Живая карта системы: выбор тела и назначение цели без выхода из полёта.
        if (_mapOpen)
        {
            bool closeMapByEsc = PressedOnce(Key.Escape);
            if (PressedOnce(Key.Tab) || closeMapByEsc)
            {
                _ignoreEscapeUntilRelease = closeMapByEsc;
                _mapOpen = false;
                _mapOverlay.Visible = false;
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
            else if (PressedOnce(Key.Up) || PressedOnce(Key.W) || PressedOnce(Key.Left))
            {
                _mapOverlay.SelectNext(-1);
            }
            else if (PressedOnce(Key.Down) || PressedOnce(Key.S) || PressedOnce(Key.Right))
            {
                _mapOverlay.SelectNext(1);
            }
            else if (PressedOnce(Key.Enter) || PressedOnce(Key.T) || PressedOnce(Key.Space))
            {
                if (_mapOverlay.SelectedBody >= 0)
                {
                    _client.Send(new SetTargetCommand(1, _commandSequence++, _mapOverlay.SelectedBody));
                }
            }

            return;
        }

        // Экран путеводителя: навигация по разделам и статьям.
        if (_guideOpen)
        {
            bool closeGuideByEsc = PressedOnce(Key.Escape);
            if (PressedOnce(Key.H) || PressedOnce(Key.F1) || closeGuideByEsc)
            {
                _ignoreEscapeUntilRelease = closeGuideByEsc;
                _guideOpen = false;
                _guidePanel.Close();
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
            else
            {
                foreach (Key key in GuideKeys)
                {
                    if (PressedOnce(key))
                    {
                        _guidePanel.HandleKey(key);
                        break;
                    }
                }
            }

            return;
        }

        // Экран бортового ПК «Архитектор-16»: выбор встроенной прошивки и управление ей.
        if (_computerOpen)
        {
            bool closeComputerByEsc = PressedOnce(Key.Escape);
            if (PressedOnce(Key.C) || closeComputerByEsc)
            {
                _ignoreEscapeUntilRelease = closeComputerByEsc;
                _computerOpen = false;
                _computerPanel.Visible = false;
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
            else if (PressedOnce(Key.Key1))
            {
                _client.Send(new ComputerLoadCommand(1, _commandSequence++, 0));
            }
            else if (PressedOnce(Key.Key2))
            {
                _client.Send(new ComputerLoadCommand(1, _commandSequence++, 1));
            }
            else if (PressedOnce(Key.Key3))
            {
                _client.Send(new ComputerLoadCommand(1, _commandSequence++, 2));
            }
            else if (PressedOnce(Key.Key4))
            {
                _client.Send(new ComputerLoadCommand(1, _commandSequence++, 3));
            }
            else if (PressedOnce(Key.R))
            {
                _client.Send(new ComputerRunCommand(1, _commandSequence++));
            }
            else if (PressedOnce(Key.S))
            {
                _client.Send(new ComputerStopCommand(1, _commandSequence++));
            }

            return;
        }

        if (PressedOnce(Key.C))
        {
            ReleaseFlightControls();
            _computerOpen = true;
            _computerPanel.Snapshot = _client.Latest;
            _computerPanel.Visible = true;
            Input.MouseMode = Input.MouseModeEnum.Visible;
            return;
        }

        if (PressedOnce(Key.H) || PressedOnce(Key.F1))
        {
            ReleaseFlightControls();
            _guideOpen = true;
            _guidePanel.Open();
            Input.MouseMode = Input.MouseModeEnum.Visible;
            return;
        }

        if (PressedOnce(Key.Tab))
        {
            ReleaseFlightControls();
            _mapOpen = true;
            _mapOverlay.Snapshot = _client.Latest;
            _mapOverlay.Model = _model;
            _mapOverlay.SelectedBody = _client.Latest?.TargetBodyIndex ?? 0;
            _mapOverlay.ClampSelection();
            _mapOverlay.Visible = true;
            Input.MouseMode = Input.MouseModeEnum.Visible;
            return;
        }

        if (PressedOnce(Key.T))
        {
            CycleTarget();
        }

        if (PressedOnce(Key.F))
        {
            _client.Send(new DockCommand(1, _commandSequence++));
        }

        if (PressedOnce(Key.G))
        {
            _client.Send(new DockStationCommand(1, _commandSequence++));
        }

        if (PressedOnce(Key.X))
        {
            bool engage = !(_client.Latest?.Supercruise ?? false);
            _client.Send(new SetSupercruiseCommand(1, _commandSequence++, engage));
        }

        if (PressedOnce(Key.M) && (_client.Latest?.DockedStation ?? false))
        {
            ReleaseFlightControls();
            _marketOpen = true;
            _marketPanel.Selected = 0;
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
    }

    /// <summary>Сбрасывает «залипшую» тягу/вращение при открытии модальной панели.</summary>
    private void ReleaseFlightControls()
    {
        _client.Send(new MoveCommand(1, _commandSequence++, 0.0, 0.0, 0.0));
        _client.Send(new RotateCommand(1, _commandSequence++, 0.0, 0.0, 0.0));
        _lastThrust = Vector3D.Zero;
        _lastRotation = Vector3D.Zero;
        _thrustLevel = 0.0;
        _mouseRotation = Vector3D.Zero;
        _mouseDelta = Vector2.Zero;
    }

    /// <summary>
    /// Применяет накопленный за кадры ввод полёта на одном фиксированном тике: шлёт Rotate/Move
    /// ровно те значения, которые тик сейчас применит. Мышь затухает, тяга сглаживается по FixedDelta,
    /// поэтому импульс и рампа не зависят от FPS; при 0 тиков в кадре ввод не теряется.
    /// </summary>
    private void ApplyTickInput(double tickSeconds)
    {
        // Мышь работает как короткий импульс угловой скорости: после движения стик
        // возвращается в центр, поэтому корабль не «уезжает» сам по себе.
        _mouseRotation = new Vector3D(
            Math.Clamp(_mouseRotation.X - (_mouseDelta.Y * MouseSensitivity), -1.0, 1.0),
            Math.Clamp(_mouseRotation.Y + (_mouseDelta.X * MouseSensitivity), -1.0, 1.0),
            0.0);
        _mouseDelta = Vector2.Zero;
        _mouseRotation *= Math.Exp(-10.0 * tickSeconds);
        if (_mouseRotation.Length < 0.002)
        {
            _mouseRotation = Vector3D.Zero;
        }

        Vector3D rotation = ReadRotation();
        if (rotation.X != _lastRotation.X || rotation.Y != _lastRotation.Y || rotation.Z != _lastRotation.Z)
        {
            _client.Send(new RotateCommand(1, _commandSequence++, rotation.X, rotation.Y, rotation.Z));
            _lastRotation = rotation;
        }

        // Аналоговая тяга: Shift/Ctrl задают цель, а уровень тяги плавно к ней подходит.
        // Резкий «вкл/выкл» на полной тяге — главная причина ощущения телепорта.
        double target = 0.0;
        if (Input.IsKeyPressed(Key.Shift) || Input.IsKeyPressed(Key.Space))
        {
            target += 1.0;
        }

        if (Input.IsKeyPressed(Key.Ctrl))
        {
            target -= 1.0;
        }

        _thrustLevel += (target - _thrustLevel) * (1.0 - Math.Exp(-ThrustResponse * tickSeconds));
        if (Math.Abs(_thrustLevel) < 0.002)
        {
            _thrustLevel = 0.0;
        }

        var thrust = new Vector3D(_thrustLevel, 0.0, 0.0);
        if (thrust.X != _lastThrust.X || thrust.Y != _lastThrust.Y || thrust.Z != _lastThrust.Z)
        {
            _client.Send(new MoveCommand(1, _commandSequence++, thrust.X, thrust.Y, thrust.Z));
            _lastThrust = thrust;
        }
    }

    private Vector3D ReadRotation()
    {
        double pitch = 0.0;
        double yaw = 0.0;
        double roll = 0.0;

        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up))
        {
            pitch += 1.0;
        }

        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down))
        {
            pitch -= 1.0;
        }

        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left))
        {
            roll -= 1.0;
        }

        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right))
        {
            roll += 1.0;
        }

        if (Input.IsKeyPressed(Key.Q))
        {
            yaw -= 1.0;
        }

        if (Input.IsKeyPressed(Key.E))
        {
            yaw += 1.0;
        }

        return new Vector3D(
            Math.Clamp(pitch + _mouseRotation.X, -1.0, 1.0),
            Math.Clamp(yaw + _mouseRotation.Y, -1.0, 1.0),
            Math.Clamp(roll, -1.0, 1.0));
    }

    private void CycleTarget()
    {
        int count = _model.BodyCount;
        if (count == 0)
        {
            return;
        }

        int current = _client.Latest?.TargetBodyIndex ?? -1;
        int next = current < 0 ? 0 : (current + 1) % count;
        _client.Send(new SetTargetCommand(1, _commandSequence++, next));
    }

    private bool PressedOnce(Key key)
    {
        bool now = Input.IsKeyPressed(key);
        bool was = _pressedLastFrame.Contains(key);
        if (now && !was)
        {
            _pressedLastFrame.Add(key);
            return true;
        }

        if (!now && was)
        {
            _pressedLastFrame.Remove(key);
        }

        return false;
    }

    private void UpdatePlanets(SimulationSnapshot s)
    {
        // Floating origin: корабль в начале координат, тела рисуются относительно него.
        // Вычитаем позиции в double до приведения к float: на масштабе планет 0.012 SU это критично.
        Vector3 starRelative = ToGodot(Vector3D.Zero - s.Position);
        _starNode.Position = starRelative;

        for (int i = 0; i < _planetNodes.Count; i++)
        {
            Vector3 position = ToGodot(_model.BodyPosition(i, s.SimTime) - s.Position);
            _planetNodes[i].Position = position;

            // Направление на звезду в мировых координатах: терминатор и закат считаются в шейдере.
            Vector3 toStar = (starRelative - position).Normalized();
            if (i < _planetMaterials.Count)
            {
                _planetMaterials[i].SetShaderParameter("sun_direction", toStar);
            }
        }

        foreach ((int bodyIndex, ShaderMaterial atmosphere) in _atmosphereMaterials)
        {
            Vector3 position = _planetNodes[bodyIndex].Position;
            atmosphere.SetShaderParameter("sun_direction", (starRelative - position).Normalized());
        }

        if (_model.HasStation)
        {
            _stationNode.Position = ToGodot(_model.StationPosition(s.SimTime) - s.Position);
        }

        // Станция медленно вращается вокруг своей оси — визуальный признак жизни.
        // Угол абсолютный от SimTime: накопление RotateY каждый кадр давало квадратичный разгон.
        if (_stationRing is not null)
        {
            _stationRing.Basis = _stationRingBaseBasis.Rotated(Vector3.Up, (float)(0.35 * s.SimTime));
        }
    }

    private void UpdateCamera(SimulationSnapshot s, double delta)
    {
        Vector3 forward = ToGodot(s.Orientation.Rotate(ShipAxes.Forward));
        Vector3 up = ToGodot(s.Orientation.Rotate(ShipAxes.Up));

        // FOV-kick: на обычной скорости мир «расширяется»; в суперкруизе FOV фиксирован.
        float speedFraction = s.Supercruise
            ? 0.0f
            : (float)Math.Clamp(s.Speed / ShipPhysicsProfile.Default.MaxSpeed, 0.0, 1.0);
        float targetFov = BaseFov + (SpeedFovKick * speedFraction * speedFraction);
        _camera.Fov = Mathf.Lerp(_camera.Fov, targetFov, (float)(1.0 - Math.Exp(-6.0 * delta)));

        // Камера в носу корабля (корабль в начале координат), смотрит вперёд — вид от первого лица.
        // Никакого трансляционного jitter: прежняя «микродрожь» смещала глаз на 0.01–0.03 SU
        // (2+ радиуса станции) на ~5 Гц и была главной причиной болтанки мира при манёврах.
        Basis basis = CameraBasis(forward, up);
        Vector3 eye = up * EyeOffset;
        _camera.GlobalTransform = new Transform3D(basis, eye);
    }

    /// <summary>
    /// Строит корректный (не зеркальный) базис камеры: x — вправо, y — вверх, z — назад (−z смотрит вперёд).
    /// </summary>
    private static Basis CameraBasis(Vector3 forward, Vector3 up)
    {
        Vector3 f = forward.Normalized();
        Vector3 u = up - (f * up.Dot(f)); // ортогонализация
        u = u.LengthSquared() > 1e-8f ? u.Normalized() : Vector3.Up;
        Vector3 r = f.Cross(u);
        r = r.LengthSquared() > 1e-8f ? r.Normalized() : Vector3.Right;
        return new Basis(r, u, -f);
    }

    private void UpdateStardust(SimulationSnapshot s, double delta)
    {
        // В суперкруизе шаг 200 SU/с даёт 3.33 SU/кадр — пыль мигала бы; скрываем её.
        if (s.Supercruise)
        {
            _dustNode.Visible = false;
            return;
        }

        _dustNode.Visible = true;

        // Floating origin: корабль стоит в центре, поэтому пыль летит навстречу (минус скорость)
        // и заворачивается по границам бокса — бесконечное поле пыли, дающее ощущение скорости.
        Vector3 v = ToGodot(s.Velocity);
        Vector3 step = v * (float)delta;
        float speed = v.Length();

        // Streaks вытянуты вдоль экранной проекции скорости. При движении «вперёд» это
        // радиальные искры от центра — тот самый эффект звёздной пыли из Elite.
        float streak = Mathf.Clamp(speed * DustStreakSpeedFactor, DustStreakMin, DustStreakMax);
        Basis dustBasis = Basis.Identity;
        if (speed > 0.01f)
        {
            Vector3 dir = v / speed;
            Basis camera = _camera.GlobalTransform.Basis;
            Vector3 planar = (camera.X * dir.Dot(camera.X)) + (camera.Y * dir.Dot(camera.Y));
            if (planar.LengthSquared() > 1e-6f)
            {
                Vector3 z = planar.Normalized();
                Vector3 x = Vector3.Up.Cross(z);
                x = x.LengthSquared() > 1e-6f ? x.Normalized() : Vector3.Right;
                Vector3 y = z.Cross(x);
                dustBasis = new Basis(x, y, z).Scaled(new Vector3(1.0f, 1.0f, streak));
            }
        }

        for (int i = 0; i < _dustPositions.Length; i++)
        {
            Vector3 p = _dustPositions[i] - step;
            p.X = Wrap(p.X, 0f);
            p.Y = Wrap(p.Y, 0f);
            p.Z = Wrap(p.Z, 0f);
            _dustPositions[i] = p;
            _dust.SetInstanceTransform(i, new Transform3D(dustBasis, p));
        }
    }

    private static float Wrap(float value, float center)
    {
        float span = DustBox * 2f;
        float rel = value - center;
        rel -= Mathf.Floor((rel + DustBox) / span) * span;
        return center + rel;
    }

    private void UpdateHud(SimulationSnapshot s)
    {
        _hud.MaxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        _hud.SpeedLimit = _server.FlightMode == FlightMode.EliteAligned && !s.Supercruise
            ? _model.SpeedLimitAt(s.Position, s.SimTime, ShipPhysicsProfile.Default.MaxSpeed)
            : double.PositiveInfinity;
        _hud.ScannerRange = ScannerRange;
        _hud.ThrustLevel = (float)Math.Abs(s.Thrust.X);
        _hud.Snapshot = s;

        (double forward, double strafe, double lift) velocityLocal =
            ShipAxes.WorldToLocal(s.Orientation, s.Velocity);
        double speed = s.Velocity.Length;
        _hud.HasVelocityMarker = speed > VelocityMarkerThreshold;
        _hud.VelocityMarker = speed > VelocityMarkerThreshold
            ? new Vector2((float)(velocityLocal.strafe / speed), (float)(velocityLocal.lift / speed))
            : Vector2.Zero;

        _hud.Blips.Clear();
        for (int i = 0; i < _model.BodyCount; i++)
        {
            Vector3D rel = _model.BodyPosition(i, s.SimTime) - s.Position;
            (double forward, double strafe, double lift) local = ShipAxes.WorldToLocal(s.Orientation, rel);
            _hud.Blips.Add(new ShipHud.ScannerBlip(
                (float)local.strafe, (float)local.forward, (float)local.lift, (float)rel.Length,
                local.forward > 0, i == s.TargetBodyIndex));
        }

        if (_model.HasStation)
        {
            Vector3D rel = _model.StationPosition(s.SimTime) - s.Position;
            (double forward, double strafe, double lift) local = ShipAxes.WorldToLocal(s.Orientation, rel);
            _hud.Blips.Add(new ShipHud.ScannerBlip(
                (float)local.strafe, (float)local.forward, (float)local.lift, (float)rel.Length,
                local.forward > 0, false));
        }

        string speedLine = s.Supercruise
            ? $"СУПЕРКРУИЗ {s.Speed.ToString("0", CultureInfo.InvariantCulture)} SU/с"
            : $"Скорость {s.Speed.ToString("0.00", CultureInfo.InvariantCulture)}";
        _status.Text =
            $"Тяга {s.Thrust.X * 100.0:0}%\n" +
            speedLine + "\n" +
            $"Δv {s.RemainingDeltaV:0.00}\n" +
            $"Топливо {s.Fuel:0.0}";

        // Рынок: если состыкованы — панель доступна, иначе закрывается.
        if (!s.DockedStation)
        {
            _marketOpen = false;
        }

        _marketPanel.Visible = _marketOpen;
        _marketPanel.Snapshot = s;

        if (s.DockedStation)
        {
            _targetInfo.Text = $"СТЫКОВКА: «{s.StationName}»   → M: рынок   ·   Shift — отход";
            return;
        }

        if (s.DockedBodyIndex >= 0)
        {
            _targetInfo.Text = $"ПОСАДКА: {_model.Body(s.DockedBodyIndex).Planet.Name}";
            return;
        }

        // Подсказка о стыковке со станцией, если близко.
        if (_model.HasStation)
        {
            double stationDistance = _model.DistanceToStation(s.Position, s.SimTime);
            if (stationDistance <= _model.StationDockRadius)
            {
                _targetInfo.Text = $"Станция «{s.StationName}» · {FormatDistance(stationDistance)} ед.   → G: стыковка";
                return;
            }

            if (stationDistance <= _model.StationDockRadius * 4.0)
            {
                _targetInfo.Text = $"Станция «{s.StationName}» · {FormatDistance(stationDistance)} ед.   → подойдите ближе для стыковки";
                return;
            }
        }

        if (s.TargetBodyIndex >= 0)
        {
            SystemBody body = _model.Body(s.TargetBodyIndex);
            double distance = _model.DistanceToBody(s.TargetBodyIndex, s.Position, s.SimTime);
            string prompt = distance <= _model.DockRadius(s.TargetBodyIndex) ? "   → F: посадка" : string.Empty;
            _targetInfo.Text = $"Цель: {body.Planet.Name}  ·  {FormatDistance(distance)} ед.{prompt}";
        }
        else
        {
            _targetInfo.Text = "Цель не выбрана (T)";
        }
    }

    private static string FormatDistance(double distance) => distance switch
    {
        < 1.0 => distance.ToString("0.000", CultureInfo.InvariantCulture),
        < 100.0 => distance.ToString("0.00", CultureInfo.InvariantCulture),
        _ => distance.ToString("0", CultureInfo.InvariantCulture),
    };

    private static Vector3 ToGodot(Vector3D v) => new((float)v.X, (float)v.Z, (float)v.Y);
}
