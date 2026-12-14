using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using Godot;

namespace DarkSpace.Gameplay.Intro;

/// <summary>
/// 3D-часть интро: процедурная сцена станции (зал, шлюз, экстерьер за окном), сцена старта
/// (планета, колесо станции, корабль), персонажи-«колобки» и анимация камер/объектов по стадиям.
/// </summary>
/// <remarks>
/// Вся геометрия — примитивы Godot (BoxMesh, SphereMesh, CylinderMesh, TorusMesh, QuadMesh) и
/// несколько процедурных ArrayMesh (плитка пола, планета с вершинными цветами). Внешних текстур
/// нет; фон неба — шейдер <c>assets/shaders/station_intro_sky.gdshader</c>. Единицы — метры,
/// камера — перспективная (FOV 55°, near 0.05, far 500).
/// </remarks>
public partial class StationIntroView
{
    private const string SkyShaderPath = "res://assets/shaders/station_intro_sky.gdshader";

    // Размеры зала (метры).
    private const float HallHalfWidth = 6.0f;
    private const float HallBackZ = -6.8f;
    private const float HallHeight = 3.9f;
    private const float GateCenterX = 4.5f;
    private const float DoorWidth = 1.5f;
    private const float DoorHeight = 2.3f;
    private const float DoorPanelZ = -6.75f;
    private const float WindowLeft = -4.4f;
    private const float WindowRight = 3.0f;
    private const float WindowBottom = 0.75f;
    private const float WindowTop = 3.55f;

    // Ключевые точки персонажей (пол, метры).
    private static readonly Vector3 HeroStartPoint = new(-1.75f, 0.0f, -4.1f);
    private static readonly Vector3 DoorStopPoint = new(4.5f, 0.0f, -6.1f);
    private static readonly Vector3 DoorEnterPoint = new(4.5f, 0.0f, -6.98f);
    private static readonly Vector3[] CrewSlots =
    {
        new(-1.75f, 0.0f, -4.1f),
        new(-2.45f, 0.0f, -3.65f),
        new(-0.95f, 0.0f, -3.8f),
        new(-1.6f, 0.0f, -4.85f),
    };
    private const float IdleHeroYaw = 0.38f;

    // Камеры зала.
    private static readonly Vector3 HallCamStartPos = new(0.5f, 1.9f, 1.95f);
    private static readonly Vector3 HallCamEndPos = new(0.42f, 1.86f, 1.45f);
    private static readonly Vector3 HallCamLook = new(0.05f, 1.68f, -6.8f);

    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColOrange = new(1.0f, 0.60f, 0.24f);
    private static readonly Color ColOrangeDeep = new(0.85f, 0.38f, 0.11f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColRed = new(1.0f, 0.30f, 0.28f);
    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColWhite = new(0.93f, 0.97f, 1.0f);
    private static readonly Color ColSteel = new(0.19f, 0.29f, 0.48f);
    private static readonly Color ColSteelLight = new(0.31f, 0.45f, 0.68f);
    private static readonly Color ColSteelDark = new(0.085f, 0.13f, 0.26f);
    private static readonly Color ColDoor = new(0.25f, 0.38f, 0.60f);
    private static readonly Color ColHull = new(0.86f, 0.91f, 0.98f);

    private readonly record struct CrewLook(Color Suit, Color SuitDark, Color SuitLight, Color Accent);

    private static readonly CrewLook[] CrewLooks =
    {
        new(new Color(1.0f, 0.58f, 0.20f), new Color(0.74f, 0.33f, 0.10f), new Color(1.0f, 0.78f, 0.45f), new Color(0.15f, 0.89f, 1.0f)),
        new(new Color(0.15f, 0.66f, 0.76f), new Color(0.07f, 0.38f, 0.48f), new Color(0.48f, 0.90f, 0.94f), new Color(1.0f, 0.74f, 0.30f)),
        new(new Color(0.40f, 0.74f, 0.22f), new Color(0.21f, 0.44f, 0.13f), new Color(0.70f, 0.90f, 0.48f), new Color(1.0f, 0.80f, 0.35f)),
        new(new Color(0.92f, 0.76f, 0.24f), new Color(0.58f, 0.43f, 0.11f), new Color(1.0f, 0.90f, 0.52f), new Color(0.15f, 0.89f, 1.0f)),
    };

    private sealed class CrewRig
    {
        public Node3D Root = null!;
        public Node3D Torso = null!;
        public Node3D ArmL = null!;
        public Node3D ArmR = null!;
        public Node3D LegL = null!;
        public Node3D LegR = null!;
        public MeshInstance3D AntennaLight = null!;
        public int Index;
    }

    // --- Построенные 3D-узлы ---
    private bool _built;
    private WorldEnvironment _worldEnvironment = null!;
    private ShaderMaterial _skyMaterial = null!;
    private Node3D _hall = null!;
    private Node3D _space = null!;
    private Camera3D _cameraA = null!;
    private Camera3D _cameraB = null!;

    private SubViewport _boardViewport = null!;
    private IntroCrtBoard _board = null!;
    private StandardMaterial3D _boardMaterial = null!;

    private MeshInstance3D _doorLeft = null!;
    private MeshInstance3D _doorRight = null!;
    private Label3D _doorDigitLeft = null!;
    private Label3D _doorDigitRight = null!;
    private MeshInstance3D _doorCurtain = null!;
    private StandardMaterial3D _curtainMaterial = null!;
    private MeshInstance3D _gateLamp = null!;
    private StandardMaterial3D _lampRed = null!;
    private StandardMaterial3D _lampGreen = null!;
    private OmniLight3D _gateLight = null!;
    private MeshInstance3D _gateArrow = null!;
    private MeshInstance3D _heroMarker = null!;
    private MeshInstance3D _boardRecLight = null!;

    private readonly CrewRig[] _crew = new CrewRig[MaxCrewCount];
    private readonly List<CrewRig> _idleNpcs = new();
    private readonly List<Label3D> _loreLabels = new();
    private Label3D _gateSignLabel = null!;
    private Label3D _sleepZLabel = null!;
    private MeshInstance3D _sleeperHead = null!;
    private Node3D _kioskFlame = null!;
    private Node3D _drone = null!;

    private MeshInstance3D _windowPlanet = null!;
    private Node3D _ringSilhouette = null!;
    private Node3D _solarArray = null!;

    private MeshInstance3D _launchPlanet = null!;
    private Node3D _station = null!;
    private Node3D _stationRing = null!;
    private MeshInstance3D _stationBeacon = null!;
    private Node3D _ship = null!;
    private Node3D _flameOuterRoot = null!;
    private MeshInstance3D _flameOuter = null!;
    private MeshInstance3D _flameInner = null!;
    private MeshInstance3D _shipGlow = null!;
    private MeshInstance3D[] _engineNozzles = Array.Empty<MeshInstance3D>();
    private OmniLight3D _engineLight = null!;
    private readonly List<MeshInstance3D> _embers = new();
    private Vector3 _shipDockPos;
    private Basis _shipDockBasis = Basis.Identity;

    private StandardMaterial3D _planetMaterial = null!;
    private ArrayMesh? _planetMesh;
    private DirectionalLight3D _hallSun = null!;
    private OmniLight3D _hallLampA = null!;
    private OmniLight3D _hallLampB = null!;
    private OmniLight3D _hallLampC = null!;
    private DirectionalLight3D _spaceSun = null!;

    private Vector3 _camPos;
    private Vector3 _camLook;
    private bool _cameraInitialized;

    private readonly Dictionary<string, StandardMaterial3D> _materialCache = new();
    private Texture2D? _glowTextureWarm;
    private Texture2D? _glowTextureCyan;
    private Texture2D? _glowTextureWhite;

    // ---------------------------------------------------------------------------------------------
    // Общие математические помощники
    // ---------------------------------------------------------------------------------------------

    private static Color WithA(Color c, float alpha) => new(c.R, c.G, c.B, Mathf.Clamp(alpha, 0.0f, 1.0f));

    private static float Clamp01(float value) => Mathf.Clamp(value, 0.0f, 1.0f);

    private static float Smooth01(float x)
    {
        x = Clamp01(x);
        return x * x * (3.0f - (2.0f * x));
    }

    // Лёгкий ease-in-out в основном линейный: шаг остаётся равномерным, без «пробуксовки» на старте.
    private static float SmoothWalk(float p)
    {
        p = Clamp01(p);
        return (p * p * (3.0f - (2.0f * p)) * 0.35f) + (p * 0.65f);
    }

    private static float Hash01(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)((x * 374761393) + (y * 668265263) + (seed * 1274126177));
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFF) / 65535.0f;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Материалы и примитивы
    // ---------------------------------------------------------------------------------------------

    private StandardMaterial3D Lit(Color color, float emission = 0.0f)
    {
        string key = $"L|{color.ToHtml(false)}|{emission:F2}";
        if (_materialCache.TryGetValue(key, out StandardMaterial3D? cached))
        {
            return cached;
        }

        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = 1.0f,
            Metallic = 0.0f,
            MetallicSpecular = 0.05f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
        if (emission > 0.0f)
        {
            material.EmissionEnabled = true;
            material.Emission = color;
            material.EmissionEnergyMultiplier = emission;
        }

        _materialCache[key] = material;
        return material;
    }

    private StandardMaterial3D Unshaded(Color color)
    {
        string key = $"U|{color.ToHtml(true)}";
        if (_materialCache.TryGetValue(key, out StandardMaterial3D? cached))
        {
            return cached;
        }

        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _materialCache[key] = material;
        return material;
    }

    private static StandardMaterial3D VertexColorMaterial(bool cullDisabled)
    {
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = cullDisabled ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back,
        };
    }

    private static Texture2D MakeGlowTexture(Color center, Color edge)
    {
        var gradient = new Gradient
        {
            Colors = new[] { center, new Color(edge.R, edge.G, edge.B, edge.A * 0.55f), edge },
            Offsets = new[] { 0.0f, 0.42f, 1.0f },
        };
        return new GradientTexture2D
        {
            Gradient = gradient,
            Width = 64,
            Height = 64,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1.0f, 0.5f),
        };
    }

    private StandardMaterial3D AdditiveGlow(Texture2D texture, Color tint, bool billboard = true)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = tint,
            AlbedoTexture = texture,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            BillboardMode = billboard ? BaseMaterial3D.BillboardModeEnum.Enabled : BaseMaterial3D.BillboardModeEnum.Disabled,
            BillboardKeepScale = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    private static MeshInstance3D AddMesh(Node3D parent, string name, Mesh mesh, Material material, Vector3 position, Vector3? rotationDegrees = null)
    {
        var instance = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            Position = position,
        };
        if (rotationDegrees.HasValue)
        {
            instance.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(instance);
        return instance;
    }

    private MeshInstance3D AddBox(Node3D parent, string name, Vector3 position, Vector3 size, Material material, Vector3? rotationDegrees = null)
        => AddMesh(parent, name, new BoxMesh { Size = size }, material, position, rotationDegrees);

    private MeshInstance3D AddSphere(Node3D parent, string name, Vector3 position, float radius, Material material, int segments = 12, int rings = 6, Vector3? scale = null)
    {
        MeshInstance3D instance = AddMesh(
            parent,
            name,
            new SphereMesh { Radius = radius, Height = radius * 2.0f, RadialSegments = segments, Rings = rings },
            material,
            position);
        if (scale.HasValue)
        {
            instance.Scale = scale.Value;
        }

        return instance;
    }

    private MeshInstance3D AddCylinder(Node3D parent, string name, Vector3 position, float topRadius, float bottomRadius, float height, Material material, Vector3? rotationDegrees = null, int segments = 10)
        => AddMesh(
            parent,
            name,
            new CylinderMesh { TopRadius = topRadius, BottomRadius = bottomRadius, Height = height, RadialSegments = segments, Rings = 1 },
            material,
            position,
            rotationDegrees);

    private MeshInstance3D AddCapsule(Node3D parent, string name, Vector3 position, float radius, float height, Material material, int segments = 8)
        => AddMesh(parent, name, new CapsuleMesh { Radius = radius, Height = height, RadialSegments = segments, Rings = 4 }, material, position);

    private MeshInstance3D AddQuad(Node3D parent, string name, Vector3 position, Vector2 size, Material material, Vector3? rotationDegrees = null)
        => AddMesh(parent, name, new QuadMesh { Size = size }, material, position, rotationDegrees);

    private Label3D AddLabel(
        Node3D parent,
        string name,
        Vector3 position,
        string text,
        int fontSize,
        float pixelSize,
        Color color,
        HorizontalAlignment alignment = HorizontalAlignment.Left,
        float width = 0.0f,
        Vector3? rotationDegrees = null)
    {
        var label = new Label3D
        {
            Name = name,
            Text = text,
            FontSize = fontSize,
            PixelSize = pixelSize,
            Modulate = color,
            OutlineSize = 0,
            Shaded = false,
            DoubleSided = false,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
            Width = width,
            Position = position,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        if (rotationDegrees.HasValue)
        {
            label.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(label);
        return label;
    }

    private static OmniLight3D AddOmni(Node3D parent, string name, Vector3 position, Color color, float energy, float range)
    {
        var light = new OmniLight3D
        {
            Name = name,
            Position = position,
            LightColor = color,
            LightEnergy = energy,
            OmniRange = range,
            OmniAttenuation = 1.1f,
            ShadowEnabled = false,
        };
        parent.AddChild(light);
        return light;
    }

    private static DirectionalLight3D AddSun(Node3D parent, string name, Vector3 travelDirection, Color color, float energy)
    {
        var light = new DirectionalLight3D
        {
            Name = name,
            LightColor = color,
            LightEnergy = energy,
            ShadowEnabled = false,
            Transform = new Transform3D(Basis.LookingAt(travelDirection.Normalized(), Vector3.Up), Vector3.Zero),
        };
        parent.AddChild(light);
        return light;
    }

    // ---------------------------------------------------------------------------------------------
    // Сборка сцены
    // ---------------------------------------------------------------------------------------------

    private void EnsureStageBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _glowTextureWarm = MakeGlowTexture(new Color(1.0f, 0.78f, 0.45f, 1.0f), new Color(1.0f, 0.35f, 0.10f, 0.0f));
        _glowTextureCyan = MakeGlowTexture(new Color(0.80f, 0.98f, 1.0f, 1.0f), new Color(0.15f, 0.65f, 1.0f, 0.0f));
        _glowTextureWhite = MakeGlowTexture(new Color(1.0f, 1.0f, 1.0f, 1.0f), new Color(0.6f, 0.8f, 1.0f, 0.0f));

        BuildEnvironment();
        BuildHall();
        BuildSpace();
        BuildHudLayer();
    }

    private void BuildEnvironment()
    {
        _skyMaterial = new ShaderMaterial { Shader = GD.Load<Shader>(SkyShaderPath) };
        var sky = new Sky { SkyMaterial = _skyMaterial };
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.44f, 0.52f, 0.76f),
            AmbientLightEnergy = 0.80f,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
            BackgroundEnergyMultiplier = 1.0f,
        };
        _worldEnvironment = new WorldEnvironment { Name = "IntroEnvironment", Environment = environment };
        AddChild(_worldEnvironment);
    }

    private void BuildHudLayer()
    {
        var layer = new CanvasLayer { Name = "IntroHudLayer", Layer = 10 };
        AddChild(layer);
        _hudLayer = layer;
        _hud = new IntroHudOverlay { Name = "IntroHud" };
        layer.AddChild(_hud);
        // Верхний левый угол + явный размер: размер синхронизируется с логическим вьюпортом в UpdateStage.
        _hud.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        _hud.Position = Vector2.Zero;
        _hud.Size = new Vector2(640.0f, 480.0f);
    }

    private void BuildHall()
    {
        _hall = new Node3D { Name = "Hall" };
        AddChild(_hall);

        // Свет: холодный «планетный» свет из окна + тёпло-холодные потолочные лампы + свет шлюза.
        _hallSun = AddSun(_hall, "PlanetShine", new Vector3(0.16f, -0.40f, 0.90f), new Color(0.60f, 0.74f, 1.0f), 0.95f);
        _hallLampA = AddOmni(_hall, "LampA", new Vector3(-3.2f, 3.4f, -3.0f), new Color(0.78f, 0.89f, 1.0f), 2.2f, 10.0f);
        _hallLampB = AddOmni(_hall, "LampB", new Vector3(1.9f, 3.4f, -2.8f), new Color(0.78f, 0.89f, 1.0f), 2.3f, 10.0f);
        _hallLampC = AddOmni(_hall, "LampC", new Vector3(0.8f, 3.0f, 1.0f), new Color(1.0f, 0.80f, 0.58f), 1.25f, 8.5f);
        _gateLight = AddOmni(_hall, "GateLight", new Vector3(GateCenterX, 1.45f, -5.85f), new Color(0.74f, 0.95f, 1.0f), 0.0f, 6.5f);

        Color wall = new(0.075f, 0.12f, 0.255f);
        Color wallDark = new(0.035f, 0.058f, 0.13f);
        Color wallPanel = new(0.09f, 0.14f, 0.285f);

        // Пол: процедурная плитка (ArrayMesh с вершинными цветами, освещается лампами).
        var floorMesh = BuildFloorMesh();
        AddMesh(_hall, "FloorTiles", floorMesh, VertexColorLitMaterial(), Vector3.Zero);
        AddBox(_hall, "FloorBase", new Vector3(0.0f, -0.07f, -1.3f), new Vector3(12.4f, 0.12f, 11.4f), Lit(wallDark));

        // Потолок и балки.
        AddBox(_hall, "Ceiling", new Vector3(0.0f, HallHeight + 0.12f, -1.3f), new Vector3(12.6f, 0.24f, 11.6f), Lit(new Color(0.03f, 0.05f, 0.11f)));
        foreach (float z in new[] { -6.0f, -4.2f, -2.4f, -0.6f, 1.2f, 3.0f })
        {
            AddBox(_hall, "CeilingBeam", new Vector3(0.0f, HallHeight - 0.11f, z), new Vector3(12.2f, 0.22f, 0.22f), Lit(new Color(0.07f, 0.11f, 0.22f)));
        }

        // Потолочные лампы: корпус + светящаяся полоса.
        Color lampGlow = new(0.80f, 0.95f, 1.0f);
        foreach (var (x, z, yaw) in new[] { (-3.2f, -3.2f, 0.0f), (1.9f, -3.0f, 0.0f) })
        {
            var lamp = new Node3D { Name = "CeilingLamp", Position = new Vector3(x, HallHeight - 0.16f, z), RotationDegrees = new Vector3(0.0f, yaw, 0.0f) };
            _hall.AddChild(lamp);
            AddBox(lamp, "Housing", Vector3.Zero, new Vector3(0.36f, 0.07f, 1.5f), Lit(new Color(0.10f, 0.14f, 0.26f)));
            AddBox(lamp, "Tube", new Vector3(0.0f, -0.05f, 0.0f), new Vector3(0.20f, 0.04f, 1.3f), Unshaded(lampGlow));
        }

        // Боковые стены с панелями и трубами.
        AddBox(_hall, "WallLeft", new Vector3(-HallHalfWidth - 0.15f, HallHeight * 0.5f, -1.3f), new Vector3(0.3f, HallHeight, 11.4f), Lit(wall));
        AddBox(_hall, "WallRight", new Vector3(HallHalfWidth + 0.15f, HallHeight * 0.5f, -1.3f), new Vector3(0.3f, HallHeight, 11.4f), Lit(wall));
        foreach (float z in new[] { -5.3f, -3.2f, -1.1f, 1.0f, 3.1f })
        {
            AddBox(_hall, "LeftPanel", new Vector3(-HallHalfWidth + 0.04f, 1.55f, z), new Vector3(0.08f, 2.0f, 1.72f), Lit(wallPanel));
            AddBox(_hall, "LeftPanelTrim", new Vector3(-HallHalfWidth + 0.07f, 2.6f, z), new Vector3(0.05f, 0.07f, 1.8f), Lit(ColSteel));
            AddBox(_hall, "RightPanel", new Vector3(HallHalfWidth - 0.04f, 1.55f, z), new Vector3(0.08f, 2.0f, 1.72f), Lit(wallPanel));
            AddBox(_hall, "RightPanelTrim", new Vector3(HallHalfWidth - 0.07f, 2.6f, z), new Vector3(0.05f, 0.07f, 1.8f), Lit(ColSteel));
        }

        AddBox(_hall, "LeftPipe", new Vector3(-HallHalfWidth + 0.10f, 3.25f, -1.3f), new Vector3(0.1f, 0.1f, 10.8f), Lit(ColSteel));
        AddBox(_hall, "RightPipe", new Vector3(HallHalfWidth - 0.10f, 3.25f, -1.3f), new Vector3(0.1f, 0.1f, 10.8f), Lit(ColSteel));
        AddBox(_hall, "LeftBaseboard", new Vector3(-HallHalfWidth + 0.08f, 0.16f, -1.3f), new Vector3(0.1f, 0.32f, 11.0f), Lit(wallDark));
        AddBox(_hall, "RightBaseboard", new Vector3(HallHalfWidth - 0.08f, 0.16f, -1.3f), new Vector3(0.1f, 0.32f, 11.0f), Lit(wallDark));
        AddBox(_hall, "LeftNeon", new Vector3(-HallHalfWidth + 0.12f, 2.92f, -2.1f), new Vector3(0.05f, 0.06f, 3.6f), Unshaded(new Color(0.16f, 0.72f, 0.86f)));
        AddBox(_hall, "RightNeon", new Vector3(HallHalfWidth - 0.12f, 2.92f, -2.1f), new Vector3(0.05f, 0.06f, 3.6f), Unshaded(new Color(0.16f, 0.72f, 0.86f)));

        BuildBackWall(wall, wallDark);
        BuildExteriorThroughWindow();
        BuildGate();
        BuildPosters();
        BuildHangingBoard();
        BuildKiosk();
        BuildBenchAndSleeper();
        BuildWaitingPassenger();
        BuildDrone();

        // «Колобки»-члены экипажа (1–4).
        for (int i = 0; i < MaxCrewCount; i++)
        {
            _crew[i] = BuildCrewRig(i, $"Crew{i}");
        }

        // Указатель над пилотом.
        _heroMarker = AddCylinder(_hall, "HeroMarker", new Vector3(0.0f, 0.0f, 0.0f), 0.0f, 0.13f, 0.24f, Unshaded(ColOrange), new Vector3(180.0f, 0.0f, 0.0f), 4);
        _heroMarker.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        // Оранжевая направляющая по полу от старта к шлюзу.
        Vector3 pathDir = (DoorStopPoint - HeroStartPoint);
        float pathLen = pathDir.Length();
        Vector3 pathUnit = pathDir / pathLen;
        float pathYaw = Mathf.Atan2(-pathUnit.Z, pathUnit.X);
        for (float s = 0.55f; s < pathLen - 0.35f; s += 0.72f)
        {
            Vector3 p = HeroStartPoint + (pathUnit * s);
            AddBox(
                _hall,
                "FloorGuide",
                new Vector3(p.X, 0.012f, p.Z),
                new Vector3(0.34f, 0.022f, 0.085f),
                Unshaded(ColOrange),
                new Vector3(0.0f, Mathf.RadToDeg(pathYaw), 0.0f));
        }

        // Стрелка-шеврон на полу перед шлюзом.
        foreach (float s in new[] { pathLen - 0.15f, pathLen + 0.12f })
        {
            Vector3 p = HeroStartPoint + (pathUnit * s);
            AddBox(
                _hall,
                "FloorChevron",
                new Vector3(p.X, 0.012f, p.Z),
                new Vector3(0.18f, 0.022f, 0.42f),
                Unshaded(ColAmber),
                new Vector3(0.0f, Mathf.RadToDeg(pathYaw) + 28.0f, 0.0f));
            AddBox(
                _hall,
                "FloorChevron",
                new Vector3(p.X, 0.012f, p.Z),
                new Vector3(0.18f, 0.022f, 0.42f),
                Unshaded(ColAmber),
                new Vector3(0.0f, Mathf.RadToDeg(pathYaw) - 28.0f, 0.0f));
        }

        _cameraA = new Camera3D { Name = "HallCamera", Fov = 55.0f, Near = 0.05f, Far = 400.0f };
        _hall.AddChild(_cameraA);
    }

    private static StandardMaterial3D VertexColorLitMaterial()
    {
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
            Roughness = 1.0f,
            Metallic = 0.0f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    private ArrayMesh BuildFloorMesh()
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();
        Color tileA = new(0.075f, 0.12f, 0.25f);
        Color tileB = new(0.095f, 0.15f, 0.30f);
        Color tileAccent = new(0.055f, 0.20f, 0.33f);
        const float gap = 0.055f;
        float x0 = -HallHalfWidth;
        float z0 = HallBackZ;
        int col = 0;
        for (float x = x0; x < HallHalfWidth - 0.01f; x += 1.0f, col++)
        {
            int row = 0;
            for (float z = z0; z < 4.2f - 0.01f; z += 1.0f, row++)
            {
                Color c = ((col + row) & 1) == 0 ? tileA : tileB;
                if (col == 5 && row == 2)
                {
                    c = tileAccent;
                }

                float jitter = 0.96f + (0.08f * Hash01(col, row, 17));
                c = new Color(c.R * jitter, c.G * jitter, c.B * jitter);
                float ax = x + gap;
                float bx = x + 1.0f - gap;
                float az = z + gap;
                float bz = z + 1.0f - gap;
                const float y = 0.0f;
                Vector3 p0 = new(ax, y, az);
                Vector3 p1 = new(bx, y, az);
                Vector3 p2 = new(bx, y, bz);
                Vector3 p3 = new(ax, y, bz);
                PushQuad(vertices, normals, colors, p0, p1, p2, p3, Vector3.Up, c);
            }
        }

        return BuildArrayMesh(vertices, normals, colors);
    }

    private static void PushQuad(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color color)
    {
        vertices.Add(p0);
        vertices.Add(p1);
        vertices.Add(p2);
        vertices.Add(p0);
        vertices.Add(p2);
        vertices.Add(p3);
        for (int i = 0; i < 6; i++)
        {
            normals.Add(normal);
            colors.Add(color);
        }
    }

    private static ArrayMesh BuildArrayMesh(List<Vector3> vertices, List<Vector3> normals, List<Color> colors)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private void BuildBackWall(Color wall, Color wallDark)
    {
        const float thickness = 0.35f;
        float wallZ = HallBackZ - (thickness * 0.5f);
        float midX = (WindowLeft + WindowRight) * 0.5f;
        float winWidth = WindowRight - WindowLeft;
        float topHeight = HallHeight - WindowTop;
        float bottomHeight = WindowBottom;

        // Простенки вокруг окна.
        AddBox(_hall, "BackLeft", new Vector3((WindowLeft - HallHalfWidth) * 0.5f, HallHeight * 0.5f, wallZ), new Vector3(WindowLeft + HallHalfWidth, HallHeight, thickness), Lit(wall));
        AddBox(_hall, "BackRight", new Vector3((WindowRight + HallHalfWidth) * 0.5f, HallHeight * 0.5f, wallZ), new Vector3(HallHalfWidth - WindowRight, HallHeight, thickness), Lit(wall));
        AddBox(_hall, "BackBottom", new Vector3(midX, bottomHeight * 0.5f, wallZ), new Vector3(winWidth, bottomHeight, thickness), Lit(new Color(0.06f, 0.10f, 0.21f)));
        AddBox(_hall, "BackTop", new Vector3(midX, WindowTop + (topHeight * 0.5f), wallZ), new Vector3(winWidth, topHeight, thickness), Lit(wall));
        AddBox(_hall, "BackBaseboard", new Vector3(midX, 0.13f, HallBackZ + 0.03f), new Vector3(winWidth, 0.26f, 0.08f), Lit(wallDark));

        // Рама окна (выступает вперёд от стены).
        const float fz = HallBackZ + 0.06f;
        Color frameCol = new(0.18f, 0.28f, 0.47f);
        Color frameHi = new(0.28f, 0.41f, 0.63f);
        AddBox(_hall, "WindowTop", new Vector3(midX, WindowTop + 0.06f, fz), new Vector3(winWidth + 0.32f, 0.16f, 0.16f), Lit(frameCol));
        AddBox(_hall, "WindowTopHi", new Vector3(midX, WindowTop + 0.13f, fz + 0.06f), new Vector3(winWidth + 0.32f, 0.03f, 0.04f), Lit(frameHi));
        AddBox(_hall, "WindowBottom", new Vector3(midX, WindowBottom - 0.06f, fz), new Vector3(winWidth + 0.32f, 0.16f, 0.16f), Lit(frameCol));
        AddBox(_hall, "WindowSill", new Vector3(midX, WindowBottom - 0.16f, HallBackZ + 0.20f), new Vector3(winWidth + 0.5f, 0.10f, 0.44f), Lit(frameHi));
        AddBox(_hall, "WindowLeft", new Vector3(WindowLeft - 0.06f, (WindowBottom + WindowTop) * 0.5f, fz), new Vector3(0.16f, WindowTop - WindowBottom + 0.2f, 0.16f), Lit(frameCol));
        AddBox(_hall, "WindowRight", new Vector3(WindowRight + 0.06f, (WindowBottom + WindowTop) * 0.5f, fz), new Vector3(0.16f, WindowTop - WindowBottom + 0.2f, 0.16f), Lit(frameCol));
        foreach (float mx in new[] { -1.5f, 0.72f })
        {
            AddBox(_hall, "WindowMullion", new Vector3(mx, (WindowBottom + WindowTop) * 0.5f, fz), new Vector3(0.12f, WindowTop - WindowBottom, 0.13f), Lit(frameCol));
            AddBox(_hall, "WindowMullionHi", new Vector3(mx - 0.045f, (WindowBottom + WindowTop) * 0.5f, fz + 0.055f), new Vector3(0.025f, WindowTop - WindowBottom, 0.03f), Lit(frameHi));
        }
    }

    private void BuildExteriorThroughWindow()
    {
        // Планета за окном (процедурная низкополигональная сфера; меш пересобирается в ApplyProceduralVisuals).
        _planetMaterial = VertexColorMaterial(cullDisabled: true);
        _windowPlanet = MeshInstance3DForPlanet("WindowPlanet", new Vector3(9.8f, 1.0f, -58.0f), 10.2f);
        _hall.AddChild(_windowPlanet);

        // Далёкое колесо-станция и солнечная ферма за окном (силуэты для глубины).
        _ringSilhouette = new Node3D { Name = "RingSilhouette", Position = new Vector3(-17.5f, 6.2f, -46.0f), RotationDegrees = new Vector3(72.0f, 24.0f, 10.0f) };
        _hall.AddChild(_ringSilhouette);
        Color silhouette = new(0.10f, 0.15f, 0.30f);
        AddMesh(_ringSilhouette, "Ring", new TorusMesh { InnerRadius = 4.4f, OuterRadius = 5.5f, Rings = 20, RingSegments = 6 }, Lit(silhouette), Vector3.Zero);
        AddSphere(_ringSilhouette, "Hub", Vector3.Zero, 1.0f, Lit(new Color(0.14f, 0.21f, 0.38f)), 8, 4);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi * 0.5f + 0.4f;
            AddBox(
                _ringSilhouette,
                "Spoke",
                new Vector3(Mathf.Cos(a) * 2.6f, Mathf.Sin(a) * 2.6f, 0.0f),
                new Vector3(0.22f, 5.0f, 0.22f),
                Lit(silhouette),
                new Vector3(0.0f, 0.0f, Mathf.RadToDeg(a) - 90.0f));
        }

        foreach (var (a, col) in new[] { (0.5f, ColAmber), (1.9f, ColCyan), (3.3f, ColAmber), (4.6f, ColCyan) })
        {
            AddBox(
                _ringSilhouette,
                "RingLight",
                new Vector3(Mathf.Cos(a) * 4.95f, Mathf.Sin(a) * 4.95f, 0.35f),
                new Vector3(0.20f, 0.20f, 0.12f),
                Unshaded(col));
        }

        _solarArray = new Node3D { Name = "SolarArray", Position = new Vector3(-13.2f, 4.0f, -32.0f), RotationDegrees = new Vector3(12.0f, -22.0f, -16.0f) };
        _hall.AddChild(_solarArray);
        AddCylinder(_solarArray, "Truss", Vector3.Zero, 0.09f, 0.09f, 8.2f, Lit(new Color(0.16f, 0.22f, 0.38f)), new Vector3(0.0f, 0.0f, 90.0f), 6);
        Color panelCol = new(0.055f, 0.11f, 0.32f);
        Color panelLine = new(0.12f, 0.24f, 0.52f);
        foreach (float px in new[] { -2.75f, 2.75f })
        {
            AddBox(_solarArray, "SolarPanel", new Vector3(px, 0.0f, 0.0f), new Vector3(3.3f, 0.06f, 1.55f), Lit(panelCol));
            foreach (float gx in new[] { -1.1f, 0.0f, 1.1f })
            {
                AddBox(_solarArray, "PanelLineX", new Vector3(px + gx, 0.045f, 0.0f), new Vector3(0.05f, 0.03f, 1.55f), Lit(panelLine));
            }

            AddBox(_solarArray, "PanelLineZ", new Vector3(px, 0.045f, 0.0f), new Vector3(3.3f, 0.03f, 0.05f), Lit(panelLine));
        }
    }

    private MeshInstance3D MeshInstance3DForPlanet(string name, Vector3 position, float radius)
    {
        return new MeshInstance3D
        {
            Name = name,
            MaterialOverride = _planetMaterial,
            Position = position,
            Scale = Vector3.One * radius,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private void BuildGate()
    {
        const float cx = GateCenterX;
        var gate = new Node3D { Name = "AirlockGate" };
        _hall.AddChild(gate);

        // Светящийся проём за створками (в плоскости стены, чуть впереди неё).
        AddQuad(gate, "DoorwayGlow", new Vector3(cx, DoorHeight * 0.5f, HallBackZ + 0.02f), new Vector2(DoorWidth, DoorHeight), Unshaded(new Color(0.84f, 0.97f, 1.0f)));
        AddQuad(gate, "DoorwayCore", new Vector3(cx, DoorHeight * 0.55f, HallBackZ + 0.025f), new Vector2(0.5f, DoorHeight * 0.72f), Unshaded(ColWhite));

        // Створки двери (каждая — узел с декором; сдвигаются к краям проёма).
        _doorLeft = BuildDoorPanel(gate, "DoorLeft", DoorWidth * 0.25f, isRight: false);
        _doorRight = BuildDoorPanel(gate, "DoorRight", DoorWidth * 0.75f, isRight: true);
        _doorLeft.Position = new Vector3(cx - (DoorWidth * 0.25f), DoorHeight * 0.5f, DoorPanelZ);
        _doorRight.Position = new Vector3(cx + (DoorWidth * 0.25f), DoorHeight * 0.5f, DoorPanelZ);
        _doorDigitLeft = _doorLeft.GetNode<Label3D>("Digit");
        _doorDigitRight = _doorRight.GetNode<Label3D>("Digit");

        // Рама шлюза: стойки, перекладина, «зебра».
        AddBox(gate, "PostLeft", new Vector3(cx - 0.9f, 1.38f, HallBackZ + 0.19f), new Vector3(0.30f, 2.76f, 0.42f), Lit(ColSteel));
        AddBox(gate, "PostRight", new Vector3(cx + 0.9f, 1.38f, HallBackZ + 0.19f), new Vector3(0.30f, 2.76f, 0.42f), Lit(ColSteel));
        AddBox(gate, "Lintel", new Vector3(cx, 2.58f, HallBackZ + 0.19f), new Vector3(2.10f, 0.26f, 0.44f), Lit(ColSteelDark));
        AddBox(gate, "LintelFront", new Vector3(cx, 2.60f, HallBackZ + 0.42f), new Vector3(2.10f, 0.05f, 0.05f), Lit(ColSteelLight));
        foreach (float sx in new[] { -0.9f, 0.9f })
        {
            AddBox(gate, "PostTrim", new Vector3(cx + sx, 1.38f, HallBackZ + 0.41f), new Vector3(0.05f, 2.7f, 0.05f), Lit(ColSteelLight));
            foreach (float sy in new[] { 0.55f, 0.95f, 1.35f, 1.75f })
            {
                AddBox(gate, "PostHazard", new Vector3(cx + sx, sy, HallBackZ + 0.42f), new Vector3(0.22f, 0.18f, 0.03f), Unshaded(ColOrange));
            }
        }

        // Табличка «ШЛЮЗ 3».
        AddBox(gate, "SignPlate", new Vector3(cx, 3.08f, HallBackZ + 0.16f), new Vector3(2.04f, 0.48f, 0.08f), Lit(new Color(0.03f, 0.055f, 0.13f)));
        Color signBorder = new(0.16f, 0.72f, 0.86f);
        AddBox(gate, "SignBorderTop", new Vector3(cx, 3.31f, HallBackZ + 0.205f), new Vector3(2.04f, 0.035f, 0.02f), Unshaded(signBorder));
        AddBox(gate, "SignBorderBottom", new Vector3(cx, 2.85f, HallBackZ + 0.205f), new Vector3(2.04f, 0.035f, 0.02f), Unshaded(signBorder));
        AddBox(gate, "SignBorderLeft", new Vector3(cx - 1.0f, 3.08f, HallBackZ + 0.205f), new Vector3(0.035f, 0.48f, 0.02f), Unshaded(signBorder));
        AddBox(gate, "SignBorderRight", new Vector3(cx + 1.0f, 3.08f, HallBackZ + 0.205f), new Vector3(0.035f, 0.48f, 0.02f), Unshaded(signBorder));
        _gateSignLabel = AddLabel(gate, "GateSignLabel", new Vector3(cx, 3.08f, HallBackZ + 0.22f), "ШЛЮЗ 3", 72, 0.0055f, ColCyanBright, HorizontalAlignment.Center, 900.0f);

        // Лампа статуса (красная/зелёная) и парящая стрелка-указатель.
        _lampRed = Unshaded(ColRed);
        _lampGreen = Unshaded(new Color(0.30f, 0.95f, 0.36f));
        _gateLamp = AddBox(gate, "GateLamp", new Vector3(cx, 2.58f, HallBackZ + 0.44f), new Vector3(0.24f, 0.12f, 0.06f), _lampRed);
        _gateArrow = AddCylinder(gate, "GateArrow", new Vector3(cx, 3.56f, HallBackZ + 0.35f), 0.0f, 0.15f, 0.28f, Unshaded(ColOrange), new Vector3(180.0f, 0.0f, 0.0f), 4);

        // Световой занавес в проёме: растёт при входе пилота и «проглатывает» его.
        _curtainMaterial = new StandardMaterial3D
        {
            AlbedoColor = ColCyanBright,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _doorCurtain = AddQuad(gate, "DoorCurtain", new Vector3(cx, DoorHeight * 0.5f, DoorPanelZ + 0.09f), new Vector2(1.0f, 1.0f), _curtainMaterial);
        _doorCurtain.Visible = false;
    }

    private MeshInstance3D BuildDoorPanel(Node3D parent, string name, float centerX, bool isRight)
    {
        var panel = new MeshInstance3D
        {
            Name = name,
            Mesh = new BoxMesh { Size = new Vector3(DoorWidth * 0.5f, DoorHeight, 0.08f) },
            MaterialOverride = Lit(ColDoor),
        };
        parent.AddChild(panel);
        float w = DoorWidth * 0.5f;
        float dir = isRight ? 1.0f : -1.0f;
        // Вертикальный блик у внешнего края и тёмный стык у центрального.
        AddBox(panel, "EdgeLight", new Vector3(-dir * (w * 0.5f - 0.04f), 0.0f, 0.045f), new Vector3(0.06f, DoorHeight - 0.06f, 0.02f), Lit(ColSteelLight));
        AddBox(panel, "EdgeDark", new Vector3(dir * (w * 0.5f - 0.03f), 0.0f, 0.045f), new Vector3(0.05f, DoorHeight - 0.06f, 0.02f), Lit(new Color(0.10f, 0.16f, 0.30f)));
        // Горизонтальные швы.
        foreach (float sy in new[] { 0.42f, -0.18f, -0.78f })
        {
            AddBox(panel, "Seam", new Vector3(0.0f, sy, 0.045f), new Vector3(w - 0.08f, 0.035f, 0.02f), Lit(new Color(0.12f, 0.19f, 0.34f)));
        }

        // Иллюминатор-щель.
        AddBox(panel, "Porthole", new Vector3(dir * 0.10f, 0.26f, 0.05f), new Vector3(0.11f, 0.36f, 0.03f), Unshaded(new Color(0.24f, 0.82f, 0.95f)));
        AddBox(panel, "PortholeGlint", new Vector3(dir * 0.10f, 0.32f, 0.07f), new Vector3(0.04f, 0.14f, 0.02f), Unshaded(ColCyanBright));
        // «Зебра» внизу.
        for (int i = 0; i < 3; i++)
        {
            float hx = -w * 0.5f + 0.125f + (i * 0.25f);
            AddBox(panel, "Hazard", new Vector3(hx, -DoorHeight * 0.5f + 0.16f, 0.05f), new Vector3(0.13f, 0.26f, 0.02f), Unshaded(ColOrange));
        }

        // Номер «0» / «3» на створках.
        AddLabel(panel, "Digit", new Vector3(0.0f, 0.66f, 0.06f), isRight ? "3" : "0", 64, 0.0042f, ColCyanBright, HorizontalAlignment.Center, 300.0f);
        return panel;
    }

    private void BuildPosters()
    {
        const float pz = HallBackZ + 0.035f;
        Color frameCol = ColSteel;
        Color posterBg = new(0.04f, 0.075f, 0.18f);

        // Плакат 1 (слева от скамьи): «БЭКАП ДУШИ СДЕЛАН» с пиксельным крестом.
        AddBox(_hall, "Poster1", new Vector3(-1.9f, 0.40f, pz), new Vector3(1.30f, 0.56f, 0.05f), Lit(posterBg));
        AddBox(_hall, "Poster1FrameTop", new Vector3(-1.9f, 0.685f, pz + 0.03f), new Vector3(1.30f, 0.03f, 0.025f), Lit(frameCol));
        AddBox(_hall, "Poster1FrameBottom", new Vector3(-1.9f, 0.115f, pz + 0.03f), new Vector3(1.30f, 0.03f, 0.025f), Lit(frameCol));
        // Крест (три перекладины, нижняя — ступеньками).
        AddBox(_hall, "CrossV", new Vector3(-2.38f, 0.40f, pz + 0.035f), new Vector3(0.05f, 0.34f, 0.02f), Unshaded(ColAmber));
        AddBox(_hall, "CrossH1", new Vector3(-2.38f, 0.48f, pz + 0.04f), new Vector3(0.20f, 0.05f, 0.02f), Unshaded(ColAmber));
        AddBox(_hall, "CrossH2", new Vector3(-2.39f, 0.37f, pz + 0.04f), new Vector3(0.15f, 0.05f, 0.02f), Unshaded(ColAmber));
        AddBox(_hall, "CrossH3", new Vector3(-2.40f, 0.30f, pz + 0.04f), new Vector3(0.11f, 0.045f, 0.02f), Unshaded(ColOrangeDeep));
        AddLabel(_hall, "Poster1Line1", new Vector3(-2.22f, 0.47f, pz + 0.045f), "БЭКАП ДУШИ", 38, 0.0027f, ColCyanBright);
        AddLabel(_hall, "Poster1Line2", new Vector3(-2.22f, 0.31f, pz + 0.045f), "СДЕЛАН", 38, 0.0027f, ColAmber);

        // Плакат 2: «КАЛИБРОВКА ДУШИ 10:00».
        AddBox(_hall, "Poster2", new Vector3(-0.55f, 0.40f, pz), new Vector3(1.28f, 0.56f, 0.05f), Lit(new Color(0.035f, 0.085f, 0.15f)));
        AddBox(_hall, "Poster2FrameTop", new Vector3(-0.55f, 0.685f, pz + 0.03f), new Vector3(1.28f, 0.03f, 0.025f), Lit(frameCol));
        AddBox(_hall, "Poster2FrameBottom", new Vector3(-0.55f, 0.115f, pz + 0.03f), new Vector3(1.28f, 0.03f, 0.025f), Lit(frameCol));
        AddLabel(_hall, "Poster2Line1", new Vector3(-1.10f, 0.47f, pz + 0.045f), "КАЛИБРОВКА", 38, 0.0027f, new Color(0.42f, 0.95f, 0.52f));
        AddLabel(_hall, "Poster2Line2", new Vector3(-1.10f, 0.31f, pz + 0.045f), "ДУШИ 10:00", 38, 0.0027f, ColCyanBright);

        // Настенный терминал с индикаторами (правее окна, у шлюза).
        AddBox(_hall, "TerminalBox", new Vector3(2.66f, 0.40f, pz), new Vector3(0.58f, 0.56f, 0.08f), Lit(ColSteelDark));
        AddBox(_hall, "TerminalScreen", new Vector3(2.66f, 0.50f, pz + 0.05f), new Vector3(0.42f, 0.20f, 0.02f), Unshaded(new Color(0.02f, 0.08f, 0.06f)));
        AddBox(_hall, "TerminalLedA", new Vector3(2.56f, 0.24f, pz + 0.05f), new Vector3(0.10f, 0.05f, 0.02f), Unshaded(new Color(0.49f, 0.99f, 0.0f)));
        AddBox(_hall, "TerminalLedB", new Vector3(2.75f, 0.24f, pz + 0.05f), new Vector3(0.18f, 0.05f, 0.02f), Unshaded(new Color(0.42f, 0.95f, 0.52f)));

        // Табличка станции на правом простоенке (над шлюзом не помещается — вешаем на стену слева от окна).
        AddLabel(_hall, "StationWallPlate", new Vector3(-5.2f, 2.15f, HallBackZ + 0.03f), "ДЕПАРТАЦИЯ\nДАЛЬНИХ РЕЙСОВ", 34, 0.003f, new Color(0.55f, 0.72f, 0.92f), HorizontalAlignment.Center, 700.0f);
    }

    private void BuildHangingBoard()
    {
        var boardRoot = new Node3D { Name = "HangingBoard", Position = new Vector3(-1.6f, 2.62f, -3.2f) };
        _hall.AddChild(boardRoot);

        // Подвесы к потолку.
        AddCylinder(boardRoot, "RodLeft", new Vector3(-1.05f, 1.05f, -0.05f), 0.035f, 0.035f, 0.42f, Lit(ColSteelDark), null, 6);
        AddCylinder(boardRoot, "RodRight", new Vector3(1.05f, 1.05f, -0.05f), 0.035f, 0.035f, 0.42f, Lit(ColSteelDark), null, 6);

        // Корпус и экран.
        AddBox(boardRoot, "Casing", new Vector3(0.0f, 0.0f, -0.08f), new Vector3(2.9f, 1.74f, 0.14f), Lit(new Color(0.09f, 0.14f, 0.27f)));
        AddBox(boardRoot, "CasingTop", new Vector3(0.0f, 0.875f, -0.03f), new Vector3(2.94f, 0.04f, 0.18f), Lit(ColSteelLight));
        AddBox(boardRoot, "CasingBottom", new Vector3(0.0f, -0.875f, -0.03f), new Vector3(2.94f, 0.04f, 0.18f), Lit(ColSteelDark));

        // SubViewport с CRT-табло.
        _boardViewport = new SubViewport
        {
            Name = "BoardViewport",
            Size = new Vector2I(320, 180),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            GuiDisableInput = true,
            HandleInputLocally = false,
        };
        boardRoot.AddChild(_boardViewport);
        _board = new IntroCrtBoard { Name = "CrtBoard", Position = Vector2.Zero, Size = new Vector2(320.0f, 180.0f) };
        _boardViewport.AddChild(_board);

        _boardMaterial = new StandardMaterial3D
        {
            AlbedoTexture = _boardViewport.GetTexture(),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        AddQuad(boardRoot, "Screen", new Vector3(0.0f, 0.0f, 0.005f), new Vector2(2.64f, 1.485f), _boardMaterial);

        // Красный огонёк записи на корпусе.
        _boardRecLight = AddBox(boardRoot, "RecLight", new Vector3(1.3f, 0.81f, -0.0f), new Vector3(0.07f, 0.07f, 0.04f), Unshaded(ColRed));
    }

    private void BuildKiosk()
    {
        var kiosk = new Node3D { Name = "ConfessionKiosk", Position = new Vector3(-3.45f, 0.0f, -4.8f) };
        _hall.AddChild(kiosk);
        AddBox(kiosk, "CounterBase", new Vector3(0.0f, 0.48f, 0.0f), new Vector3(1.8f, 0.95f, 0.66f), Lit(ColSteelDark));
        AddBox(kiosk, "CounterTop", new Vector3(0.0f, 0.99f, 0.0f), new Vector3(1.96f, 0.08f, 0.80f), Lit(ColSteel));
        AddBox(kiosk, "CounterTopHi", new Vector3(0.0f, 1.035f, 0.0f), new Vector3(1.96f, 0.02f, 0.80f), Lit(ColSteelLight));
        AddBox(kiosk, "CounterFront", new Vector3(0.0f, 0.56f, 0.34f), new Vector3(1.56f, 0.50f, 0.04f), Lit(new Color(0.05f, 0.09f, 0.20f)));
        AddLabel(kiosk, "KioskLabel", new Vector3(0.0f, 0.56f, 0.37f), "ПРИЁМ ГРЕХОВ", 54, 0.0036f, ColAmber, HorizontalAlignment.Center, 520.0f);

        // Книга учёта грехов и свеча на стойке.
        AddBox(kiosk, "LedgerCover", new Vector3(0.16f, 1.055f, 0.02f), new Vector3(0.42f, 0.04f, 0.30f), Lit(new Color(0.35f, 0.12f, 0.12f)));
        AddBox(kiosk, "LedgerPages", new Vector3(0.16f, 1.075f, 0.02f), new Vector3(0.36f, 0.04f, 0.26f), Lit(new Color(0.92f, 0.88f, 0.74f)));
        AddCylinder(kiosk, "Candle", new Vector3(-0.62f, 1.13f, 0.10f), 0.035f, 0.035f, 0.18f, Lit(new Color(0.92f, 0.88f, 0.78f)), null, 6);
        _kioskFlame = AddSphere(kiosk, "CandleFlame", new Vector3(-0.62f, 1.27f, 0.10f), 0.055f, Unshaded(ColAmber), 6, 4, new Vector3(1.0f, 1.5f, 1.0f));
        AddOmni(kiosk, "CandleLight", new Vector3(-0.62f, 1.32f, 0.28f), new Color(1.0f, 0.62f, 0.28f), 0.55f, 2.2f);

        // Священник-бухгалтер за стойкой (круглый «колобок» в куколе с белой бородой).
        var monk = new Node3D { Name = "Monk", Position = new Vector3(0.0f, 0.0f, -0.52f) };
        kiosk.AddChild(monk);
        Color robe = new(0.25f, 0.17f, 0.44f);
        AddSphere(monk, "Body", new Vector3(0.0f, 1.12f, 0.0f), 0.35f, Lit(robe), 12, 6);
        AddSphere(monk, "Hood", new Vector3(0.0f, 1.27f, -0.06f), 0.37f, Lit(new Color(0.16f, 0.11f, 0.30f)), 12, 6, new Vector3(1.0f, 0.8f, 1.0f));
        AddSphere(monk, "Face", new Vector3(0.0f, 1.21f, 0.20f), 0.20f, Lit(new Color(0.90f, 0.72f, 0.56f)), 10, 5, new Vector3(1.0f, 1.0f, 0.62f));
        AddSphere(monk, "Beard", new Vector3(0.0f, 1.05f, 0.25f), 0.20f, Lit(new Color(0.88f, 0.92f, 0.97f)), 10, 5, new Vector3(1.02f, 1.12f, 0.55f));
        AddBox(monk, "EyeL", new Vector3(-0.075f, 1.25f, 0.322f), new Vector3(0.055f, 0.028f, 0.02f), Unshaded(new Color(0.12f, 0.09f, 0.10f)));
        AddBox(monk, "EyeR", new Vector3(0.075f, 1.25f, 0.322f), new Vector3(0.055f, 0.028f, 0.02f), Unshaded(new Color(0.12f, 0.09f, 0.10f)));
        AddBox(monk, "GoldTrim", new Vector3(0.0f, 0.92f, 0.24f), new Vector3(0.46f, 0.055f, 0.10f), Unshaded(ColAmber));
    }

    private void BuildBenchAndSleeper()
    {
        var bench = new Node3D { Name = "Bench", Position = new Vector3(0.72f, 0.0f, -5.88f) };
        _hall.AddChild(bench);
        AddBox(bench, "Seat", new Vector3(0.0f, 0.46f, 0.0f), new Vector3(1.52f, 0.10f, 0.50f), Lit(ColSteel));
        AddBox(bench, "SeatTop", new Vector3(0.0f, 0.515f, 0.0f), new Vector3(1.52f, 0.02f, 0.50f), Lit(ColSteelLight));
        AddBox(bench, "Backrest", new Vector3(0.0f, 0.76f, -0.24f), new Vector3(1.52f, 0.46f, 0.09f), Lit(new Color(0.22f, 0.33f, 0.54f)));
        AddBox(bench, "BackrestTop", new Vector3(0.0f, 0.995f, -0.24f), new Vector3(1.56f, 0.04f, 0.11f), Lit(ColSteelLight));
        foreach (float lx in new[] { -0.64f, 0.64f })
        {
            AddBox(bench, "Leg", new Vector3(lx, 0.21f, 0.0f), new Vector3(0.09f, 0.42f, 0.44f), Lit(ColSteelDark));
        }

        // Спящий пассажир (сидит на скамье).
        var sleeper = new Node3D { Name = "Sleeper", Position = new Vector3(-0.30f, 0.0f, 0.03f) };
        bench.AddChild(sleeper);
        Color coat = new(0.36f, 0.44f, 0.62f);
        _sleeperHead = AddSphere(sleeper, "Body", new Vector3(0.0f, 0.82f, 0.0f), 0.28f, Lit(coat), 12, 6);
        AddSphere(sleeper, "Beanie", new Vector3(0.0f, 1.02f, 0.0f), 0.22f, Lit(ColOrangeDeep), 12, 5, new Vector3(1.02f, 0.60f, 1.02f));
        AddSphere(sleeper, "Pom", new Vector3(0.0f, 1.17f, 0.0f), 0.065f, Lit(ColAmber), 6, 4);
        AddBox(sleeper, "EyeL", new Vector3(-0.085f, 0.86f, 0.262f), new Vector3(0.07f, 0.028f, 0.02f), Unshaded(new Color(0.12f, 0.09f, 0.12f)));
        AddBox(sleeper, "EyeR", new Vector3(0.085f, 0.86f, 0.262f), new Vector3(0.07f, 0.028f, 0.02f), Unshaded(new Color(0.12f, 0.09f, 0.12f)));
        foreach (float ax in new[] { -0.27f, 0.27f })
        {
            AddSphere(sleeper, "Arm", new Vector3(ax, 0.80f, 0.10f), 0.095f, Lit(coat), 8, 4);
        }

        foreach (float lx in new[] { -0.11f, 0.11f })
        {
            AddCapsule(sleeper, "Leg", new Vector3(lx, 0.34f, 0.32f), 0.07f, 0.34f, Lit(new Color(0.24f, 0.30f, 0.46f)));
            AddBox(sleeper, "Boot", new Vector3(lx, 0.17f, 0.38f), new Vector3(0.15f, 0.11f, 0.24f), Lit(new Color(0.09f, 0.12f, 0.22f)));
        }

        _sleepZLabel = AddLabel(_hall, "SleeperZ", new Vector3(0.55f, 1.34f, -5.68f), "Z", 52, 0.0036f, ColCyanBright, HorizontalAlignment.Center, 120.0f);
    }

    private void BuildWaitingPassenger()
    {
        CrewRig rig = BuildCrewRig(1, "WaitingPassenger");
        _idleNpcs.Add(rig);
        rig.Root.Position = new Vector3(2.08f, 0.0f, -6.14f);
        rig.Root.Rotation = new Vector3(0.0f, 1.15f, 0.0f);
        // Чемодан в руке (со стороны шлюза).
        var suitcase = new Node3D { Name = "Suitcase", Position = new Vector3(2.56f, 0.0f, -6.04f) };
        _hall.AddChild(suitcase);
        AddBox(suitcase, "Case", new Vector3(0.0f, 0.20f, 0.0f), new Vector3(0.42f, 0.36f, 0.20f), Lit(ColOrangeDeep));
        AddBox(suitcase, "CaseStripe", new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.44f, 0.08f, 0.22f), Unshaded(ColAmber));
        AddBox(suitcase, "Handle", new Vector3(0.0f, 0.42f, 0.0f), new Vector3(0.20f, 0.05f, 0.05f), Lit(ColSteelDark));
    }

    private void BuildDrone()
    {
        _drone = new Node3D { Name = "ServiceDrone", Position = new Vector3(1.6f, 1.25f, -4.3f) };
        _hall.AddChild(_drone);
        AddSphere(_drone, "Body", Vector3.Zero, 0.16f, Lit(new Color(0.55f, 0.65f, 0.82f)), 10, 5);
        AddMesh(_drone, "Ring", new TorusMesh { InnerRadius = 0.19f, OuterRadius = 0.27f, Rings = 12, RingSegments = 5 }, Lit(ColOrangeDeep), Vector3.Zero, new Vector3(90.0f, 0.0f, 0.0f));
        AddSphere(_drone, "Eye", new Vector3(0.0f, -0.02f, 0.155f), 0.055f, Unshaded(ColCyanBright), 8, 4);
        AddCylinder(_drone, "Antenna", new Vector3(0.0f, 0.24f, 0.0f), 0.012f, 0.012f, 0.18f, Lit(ColSteelDark), null, 5);
        AddSphere(_drone, "Beacon", new Vector3(0.0f, 0.35f, 0.0f), 0.035f, Unshaded(ColRed), 6, 4);
    }

    private CrewRig BuildCrewRig(int lookIndex, string name)
    {
        CrewLook look = CrewLooks[Mathf.Clamp(lookIndex, 0, CrewLooks.Length - 1)];
        var rig = new CrewRig { Index = lookIndex };
        var root = new Node3D { Name = name };
        _hall.AddChild(root);
        rig.Root = root;

        var torso = new Node3D { Name = "Torso" };
        root.AddChild(torso);
        rig.Torso = torso;

        Color boot = new(0.09f, 0.12f, 0.22f);
        Color glove = new(0.90f, 0.86f, 0.74f);
        Color visor = new(0.03f, 0.065f, 0.16f);

        AddSphere(torso, "Body", new Vector3(0.0f, 0.64f, 0.0f), 0.34f, Lit(look.Suit), 12, 6);
        // Лёгкая тень-пояс снизу и бейдж.
        AddMesh(torso, "Belt", new TorusMesh { InnerRadius = 0.30f, OuterRadius = 0.355f, Rings = 12, RingSegments = 5 }, Lit(look.SuitDark), new Vector3(0.0f, 0.42f, 0.0f));
        AddBox(torso, "Badge", new Vector3(0.0f, 0.74f, 0.33f), new Vector3(0.13f, 0.08f, 0.05f), Unshaded(look.Accent));

        // Визор со бликами.
        AddBox(torso, "Visor", new Vector3(0.0f, 0.68f, 0.275f), new Vector3(0.36f, 0.19f, 0.11f), Unshaded(visor));
        AddBox(torso, "Glint", new Vector3(-0.08f, 0.735f, 0.335f), new Vector3(0.10f, 0.05f, 0.02f), Unshaded(look.Accent));
        AddBox(torso, "Glint2", new Vector3(0.03f, 0.72f, 0.335f), new Vector3(0.04f, 0.03f, 0.02f), Unshaded(ColWhite));

        // Рюкзак с лампой.
        AddBox(torso, "Backpack", new Vector3(0.0f, 0.66f, -0.35f), new Vector3(0.26f, 0.30f, 0.16f), Lit(new Color(0.55f, 0.63f, 0.80f)));
        AddBox(torso, "PackLamp", new Vector3(-0.08f, 0.66f, -0.438f), new Vector3(0.05f, 0.09f, 0.02f), Unshaded(look.Accent));

        // Антенна с мигающим огоньком.
        AddCylinder(torso, "Antenna", new Vector3(0.11f, 1.0f, -0.05f), 0.014f, 0.014f, 0.20f, Lit(new Color(0.30f, 0.38f, 0.55f)), null, 5);
        rig.AntennaLight = AddSphere(torso, "AntennaLight", new Vector3(0.11f, 1.12f, -0.05f), 0.045f, Unshaded(ColRed), 8, 4);

        // Руки (капсулы на шарнирах-плечах).
        rig.ArmL = new Node3D { Name = "ArmL", Position = new Vector3(-0.34f, 0.76f, 0.0f) };
        torso.AddChild(rig.ArmL);
        AddCapsule(rig.ArmL, "ArmMesh", new Vector3(0.0f, -0.15f, 0.0f), 0.07f, 0.34f, Lit(look.SuitDark));
        AddSphere(rig.ArmL, "Glove", new Vector3(0.0f, -0.33f, 0.0f), 0.078f, Lit(glove), 8, 4);

        rig.ArmR = new Node3D { Name = "ArmR", Position = new Vector3(0.34f, 0.76f, 0.0f) };
        torso.AddChild(rig.ArmR);
        AddCapsule(rig.ArmR, "ArmMesh", new Vector3(0.0f, -0.15f, 0.0f), 0.07f, 0.34f, Lit(look.Suit));
        AddSphere(rig.ArmR, "Glove", new Vector3(0.0f, -0.33f, 0.0f), 0.078f, Lit(glove), 8, 4);

        // Ноги (капсулы на шарнирах-бёдрах) + ботинки.
        rig.LegL = new Node3D { Name = "LegL", Position = new Vector3(-0.145f, 0.34f, 0.0f) };
        torso.AddChild(rig.LegL);
        AddCapsule(rig.LegL, "LegMesh", new Vector3(0.0f, -0.16f, 0.0f), 0.085f, 0.36f, Lit(look.SuitDark));
        AddBox(rig.LegL, "Boot", new Vector3(0.0f, -0.305f, 0.05f), new Vector3(0.18f, 0.10f, 0.28f), Lit(boot));

        rig.LegR = new Node3D { Name = "LegR", Position = new Vector3(0.145f, 0.34f, 0.0f) };
        torso.AddChild(rig.LegR);
        AddCapsule(rig.LegR, "LegMesh", new Vector3(0.0f, -0.16f, 0.0f), 0.085f, 0.36f, Lit(look.Suit));
        AddBox(rig.LegR, "Boot", new Vector3(0.0f, -0.305f, 0.05f), new Vector3(0.18f, 0.10f, 0.28f), Lit(boot));
        return rig;
    }

    // ---------------------------------------------------------------------------------------------
    // Сцена старта: космос, колесо станции, корабль
    // ---------------------------------------------------------------------------------------------

    private void BuildSpace()
    {
        _space = new Node3D { Name = "LaunchSpace" };
        AddChild(_space);

        _spaceSun = AddSun(_space, "SunLight", new Vector3(0.36f, -0.55f, 0.75f), new Color(1.0f, 0.93f, 0.82f), 1.35f);

        // Планета-лимб внизу слева.
        _launchPlanet = MeshInstance3DForPlanet("LaunchPlanet", new Vector3(-130.0f, -155.0f, -215.0f), 150.0f);
        _space.AddChild(_launchPlanet);

        // Колесо станции.
        _station = new Node3D { Name = "Station", Position = new Vector3(7.2f, 3.8f, -36.0f) };
        _space.AddChild(_station);
        Color stationSteel = new(0.22f, 0.32f, 0.52f);
        Color stationDark = new(0.10f, 0.15f, 0.28f);
        Color stationLight = new(0.40f, 0.54f, 0.78f);

        // Кольцо-тор лежит в локальной плоскости XZ (ось — локальный Y). Поворот (90°, -48°, 0)
        // ставит кольцо вертикально к камере и слегка разворачивает, давая перспективный эллипс.
        _stationRing = new Node3D { Name = "StationRing", RotationDegrees = new Vector3(90.0f, -48.0f, 0.0f) };
        _station.AddChild(_stationRing);
        AddMesh(_stationRing, "Torus", new TorusMesh { InnerRadius = 5.3f, OuterRadius = 6.5f, Rings = 28, RingSegments = 8 }, Lit(stationSteel), Vector3.Zero);
        // Светящиеся окна на ободе (локальные XZ + смещение по оси Y к камере).
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.Tau / 16.0f + 0.2f;
            bool lit = (i % 4) != 1;
            Color wc = (i % 2) == 0 ? ColAmber : ColCyanBright;
            Vector3 wpos = new(Mathf.Cos(a) * 5.9f, 0.62f, Mathf.Sin(a) * 5.9f);
            if (lit)
            {
                AddBox(_stationRing, "Window", wpos, new Vector3(0.34f, 0.10f, 0.34f), Unshaded(wc));
            }
            else
            {
                AddBox(_stationRing, "WindowOff", wpos, new Vector3(0.34f, 0.10f, 0.34f), Lit(stationDark));
            }
        }

        // Спицы и ступица (в локальной плоскости кольца XZ).
        for (int i = 0; i < 4; i++)
        {
            float deg = 35.0f + (i * 90.0f);
            float a = Mathf.DegToRad(deg);
            AddBox(
                _stationRing,
                "Spoke",
                new Vector3(Mathf.Cos(a) * 3.4f, 0.0f, Mathf.Sin(a) * 3.4f),
                new Vector3(0.34f, 0.30f, 4.4f),
                Lit(stationDark),
                new Vector3(0.0f, 90.0f - deg, 0.0f));
        }

        AddSphere(_stationRing, "Hub", Vector3.Zero, 1.55f, Lit(stationSteel), 12, 6);
        AddSphere(_stationRing, "HubCore", new Vector3(0.0f, 1.35f, 0.0f), 0.55f, Lit(ColCyan, 0.6f), 10, 5);
        AddBox(_stationRing, "HubWindow", new Vector3(0.0f, 1.86f, 0.0f), new Vector3(0.42f, 0.10f, 0.42f), Unshaded(ColCyanBright));

        // Мачта-антенна с маяком (в координатах станции, не кольца).
        AddCylinder(_station, "Mast", new Vector3(0.0f, 7.6f, 0.0f), 0.10f, 0.12f, 2.8f, Lit(stationDark), null, 6);
        AddBox(_station, "MastCross", new Vector3(0.0f, 7.8f, 0.0f), new Vector3(1.9f, 0.14f, 0.14f), Lit(stationDark));
        _stationBeacon = AddSphere(_station, "Beacon", new Vector3(0.0f, 9.15f, 0.0f), 0.24f, Unshaded(ColRed), 8, 4);

        // Стыковочная стрела и бухта внизу слева.
        var bay = new Node3D { Name = "DockingBay", Position = new Vector3(-6.3f, -3.3f, 2.2f) };
        _station.AddChild(bay);
        AddBox(bay, "Arm", new Vector3(1.4f, 0.75f, -0.55f), new Vector3(2.9f, 0.34f, 0.34f), Lit(stationDark), new Vector3(0.0f, 0.0f, -28.0f));
        AddBox(bay, "BayBody", Vector3.Zero, new Vector3(1.7f, 1.3f, 1.4f), Lit(stationSteel));
        AddBox(bay, "BayStripe", new Vector3(0.0f, 0.18f, 0.71f), new Vector3(1.72f, 0.26f, 0.04f), Unshaded(ColOrange));
        AddBox(bay, "BayMouth", new Vector3(-0.25f, -0.08f, 0.71f), new Vector3(0.62f, 0.46f, 0.04f), Unshaded(new Color(0.05f, 0.08f, 0.13f)));
        AddBox(bay, "BayLight", new Vector3(0.42f, -0.42f, 0.72f), new Vector3(0.22f, 0.18f, 0.05f), Unshaded(new Color(0.30f, 0.95f, 0.36f)));

        // Точка стыковки корабля (мировые координаты).
        Vector3 bayWorld = _station.Position + new Vector3(-6.3f, -3.3f, 2.2f);
        _shipDockPos = bayWorld + new Vector3(-2.35f, 0.35f, 1.15f);
        _shipDockBasis = Basis.Identity;

        BuildShip();

        // Искры-эмиттеры двигателя.
        var emberAmber = AdditiveGlow(_glowTextureWarm!, new Color(1.0f, 0.72f, 0.36f, 0.9f));
        var emberCyan = AdditiveGlow(_glowTextureCyan!, new Color(0.65f, 0.95f, 1.0f, 0.9f));
        for (int i = 0; i < 10; i++)
        {
            var ember = AddQuad(_space, "Ember", Vector3.Zero, new Vector2(0.6f, 0.6f), (i % 3) == 0 ? emberCyan : emberAmber);
            ember.Visible = false;
            _embers.Add(ember);
        }

        _cameraB = new Camera3D { Name = "LaunchCamera", Fov = 55.0f, Near = 0.05f, Far = 500.0f };
        _space.AddChild(_cameraB);
    }

    private void BuildShip()
    {
        _ship = new Node3D { Name = "Ship", Position = _shipDockPos };
        _space.AddChild(_ship);

        Color hullShade = new(0.56f, 0.66f, 0.84f);
        Color hullDark = new(0.22f, 0.30f, 0.48f);

        // Нос — четырёхгранный конус, сопряжённый с корпусом.
        MeshInstance3D nose = AddCylinder(_ship, "Nose", new Vector3(-1.72f, 0.0f, 0.0f), 0.0f, 0.42f, 1.5f, Lit(ColHull), new Vector3(0.0f, 0.0f, 90.0f), 4);
        nose.Scale = new Vector3(1.0f, 1.0f, 0.86f);
        // Основной корпус.
        AddBox(_ship, "Hull", new Vector3(0.55f, 0.0f, 0.0f), new Vector3(3.0f, 0.56f, 0.78f), Lit(ColHull));
        AddBox(_ship, "HullTop", new Vector3(0.45f, 0.295f, 0.0f), new Vector3(2.3f, 0.05f, 0.52f), Lit(ColWhite));
        AddBox(_ship, "HullBelly", new Vector3(0.55f, -0.295f, 0.0f), new Vector3(2.7f, 0.06f, 0.66f), Lit(hullShade));
        // Оранжевая ливрея по бортам.
        foreach (float sz in new[] { -0.40f, 0.40f })
        {
            AddBox(_ship, "Livery", new Vector3(0.55f, 0.02f, sz), new Vector3(2.5f, 0.14f, 0.035f), Lit(ColOrange, 0.25f));
            AddBox(_ship, "LiveryNose", new Vector3(-1.25f, 0.02f, sz * 0.72f), new Vector3(0.42f, 0.11f, 0.035f), Lit(ColOrangeDeep));
        }

        AddBox(_ship, "NoseStripe", new Vector3(-0.98f, 0.0f, 0.0f), new Vector3(0.18f, 0.60f, 0.80f), Lit(ColOrange));
        // Кабина.
        AddBox(_ship, "CanopyFrame", new Vector3(-0.58f, 0.36f, 0.0f), new Vector3(1.0f, 0.28f, 0.50f), Lit(hullDark));
        AddBox(_ship, "Canopy", new Vector3(-0.62f, 0.40f, 0.0f), new Vector3(0.78f, 0.18f, 0.38f), Unshaded(ColCyan));
        AddBox(_ship, "CanopyGlint", new Vector3(-0.80f, 0.455f, 0.06f), new Vector3(0.28f, 0.05f, 0.16f), Unshaded(ColCyanBright));

        // Крылья и кили.
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            AddBox(_ship, "Wing", new Vector3(0.95f, -0.06f, side * 1.15f), new Vector3(0.95f, 0.07f, 1.75f), Lit(hullShade), new Vector3(side * -8.0f, 0.0f, 0.0f));
            AddBox(_ship, "WingTip", new Vector3(1.15f, -0.06f, side * 1.95f), new Vector3(0.55f, 0.085f, 0.34f), Lit(ColOrange));
            AddBox(_ship, "Fin", new Vector3(1.55f, 0.45f, side * 0.36f), new Vector3(0.85f, 0.72f, 0.075f), Lit(hullShade), new Vector3(side * 16.0f, 0.0f, -8.0f));
            AddBox(_ship, "FinTip", new Vector3(1.82f, 0.80f, side * 0.44f), new Vector3(0.34f, 0.16f, 0.08f), Lit(ColOrange));
            AddBox(_ship, "RunLightCyan", new Vector3(1.15f, -0.01f, side * 2.13f), new Vector3(0.10f, 0.06f, 0.08f), Unshaded(ColCyanBright));
            // Гондолы и сопла.
            AddCylinder(_ship, "Nacelle", new Vector3(1.85f, -0.02f, side * 0.34f), 0.17f, 0.20f, 0.55f, Lit(hullDark), new Vector3(0.0f, 0.0f, 90.0f), 8);
        }

        // Сопла (светящиеся диски) и пламя.
        _engineNozzles = new MeshInstance3D[2];
        for (int i = 0; i < 2; i++)
        {
            float sz = i == 0 ? -0.34f : 0.34f;
            _engineNozzles[i] = AddSphere(_ship, "NozzleGlow", new Vector3(2.14f, -0.02f, sz), 0.15f, Unshaded(new Color(0.25f, 0.10f, 0.05f)), 8, 4, new Vector3(0.5f, 1.0f, 1.0f));
        }

        _flameOuterRoot = new Node3D { Name = "FlameRoot", Position = new Vector3(2.1f, -0.02f, 0.0f) };
        _ship.AddChild(_flameOuterRoot);
        Color flameColor = new(1.0f, 0.45f, 0.14f);
        Color flameCore = new(1.0f, 0.90f, 0.62f);
        _flameOuter = AddCylinder(_flameOuterRoot, "FlameOuter", new Vector3(0.75f, 0.0f, 0.0f), 0.0f, 0.30f, 1.5f, Unshaded(flameColor), new Vector3(0.0f, 0.0f, -90.0f), 8);
        _flameInner = AddCylinder(_flameOuterRoot, "FlameInner", new Vector3(0.45f, 0.0f, 0.0f), 0.0f, 0.17f, 0.9f, Unshaded(flameCore), new Vector3(0.0f, 0.0f, -90.0f), 8);
        _flameInner.Position = new Vector3(0.0f, 0.0f, -0.34f);

        _shipGlow = AddQuad(_ship, "EngineGlow", new Vector3(2.42f, -0.02f, 0.0f), new Vector2(2.4f, 2.4f), AdditiveGlow(_glowTextureWarm!, new Color(1.0f, 0.72f, 0.36f, 0.95f)));
        _engineLight = AddOmni(_ship, "EngineLight", new Vector3(2.7f, 0.0f, 0.7f), new Color(1.0f, 0.60f, 0.30f), 0.0f, 7.0f);
    }

    // ---------------------------------------------------------------------------------------------
    // Применение процедурных данных и сброс/переключение стадий
    // ---------------------------------------------------------------------------------------------

    private void ApplyProceduralVisuals()
    {
        _skyMaterial.SetShaderParameter("seed", Mathf.PosMod((float)(_worldSeed % 1000UL) * 0.137f, 7.0f));
        _skyMaterial.SetShaderParameter("star_density", 0.72f);
        _skyMaterial.SetShaderParameter("nebula_strength", 1.0f);

        // Процедурная планета (общая для окна и сцены старта).
        ArrayMesh mesh = BuildPlanetMesh();
        _planetMesh = mesh;
        _windowPlanet.Mesh = mesh;
        _launchPlanet.Mesh = mesh;

        _board.Configure(_registryCode, _registryCode.Length > 0 ? $"ЦЕЛЬ  {BoardPlanetName(_planetType)} {_planetDesignation}" : "ЦЕЛЬ  НЕИЗВЕСТНА", _boardJokes);
        _gateSignLabel.Text = "ШЛЮЗ 3";
    }

    private void SetStageNodesVisible(bool hallVisible)
    {
        _hall.Visible = hallVisible;
        _space.Visible = !hallVisible;
        _boardViewport.RenderTargetUpdateMode = hallVisible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    private void HideAllStageNodes()
    {
        _hall.Visible = false;
        _space.Visible = false;
        _hudLayer.Visible = false;
        _boardViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    private void UpdateStage(float dt)
    {
        // HUD занимает весь логический вьюпорт (640×480 при stretch-режиме проекта).
        Viewport? viewport = GetViewport();
        if (viewport != null)
        {
            Vector2 visible = viewport.GetVisibleRect().Size;
            if (visible.X >= 1.0f && visible.Y >= 1.0f && _hud.Size != visible)
            {
                _hud.Size = visible;
            }
        }

        float flashAlpha = 0.0f;
        Color bright = new(0.90f, 0.98f, 1.0f);
        Color dark = new(0.012f, 0.016f, 0.035f);
        Color overlayColor = dark;
        switch (_stage)
        {
            case IntroStage.Concourse:
            {
                SetStageNodesVisible(true);
                _cameraA.Current = true;
                overlayColor = dark;
                flashAlpha = UpdateHall(dt);
                break;
            }

            case IntroStage.Airlock:
            {
                SetStageNodesVisible(true);
                _cameraA.Current = true;
                // Посадка в шлюз уходит в белую вспышку.
                overlayColor = bright;
                flashAlpha = UpdateHall(dt);
                break;
            }

            case IntroStage.Launch:
            {
                SetStageNodesVisible(false);
                _cameraB.Current = true;
                // Стартовая сцена выныривает из белой вспышки посадки.
                overlayColor = bright;
                flashAlpha = UpdateSpace(_stageTime, dt);
                break;
            }

            case IntroStage.Finale:
            {
                SetStageNodesVisible(false);
                _cameraB.Current = true;
                UpdateSpace(LaunchSeconds, 0.0f);
                float t = _stageTime;
                if (t < 0.24f)
                {
                    overlayColor = bright;
                    flashAlpha = Smooth01(t / 0.24f);
                }
                else if (t < 0.46f)
                {
                    overlayColor = bright;
                    flashAlpha = 1.0f;
                }
                else if (t < 0.80f)
                {
                    overlayColor = bright.Lerp(dark, Smooth01((t - 0.46f) / 0.34f));
                    flashAlpha = 1.0f;
                }
                else
                {
                    overlayColor = dark;
                    flashAlpha = 1.0f;
                }

                break;
            }

            case IntroStage.Done:
            {
                if (_hall.Visible || _space.Visible)
                {
                    _hall.Visible = false;
                    _space.Visible = false;
                    _boardViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
                }

                overlayColor = new(0.012f, 0.016f, 0.035f);
                flashAlpha = 1.0f;
                break;
            }

            default:
                HideAllStageNodes();
                break;
        }

        if (_stage is IntroStage.Concourse or IntroStage.Airlock or IntroStage.Launch)
        {
            _hud.OverlayColor = overlayColor;
            _hud.OverlayAlpha = flashAlpha;
        }
        else
        {
            _hud.OverlayColor = overlayColor;
            _hud.OverlayAlpha = flashAlpha;
        }

        _hud.QueueRedraw();
    }

    // ---------------------------------------------------------------------------------------------
    // Зал: анимация и камера
    // ---------------------------------------------------------------------------------------------

    private float UpdateHall(float dt)
    {
        bool airlock = _stage == IntroStage.Airlock;
        float airT = airlock ? _stageTime : 0.0f;
        float t = _elapsed;
        float walkT = airlock ? Mathf.Clamp(airT, 0.0f, WalkDuration) : 0.0f;
        float walkProgress = walkT / WalkDuration;
        bool walking = airlock && airT < WalkDuration;
        float doorOpen = airlock ? Clamp01((airT - (WalkDuration - DoorLeadSeconds)) / 0.5f) : 0.0f;
        float enter = airlock ? Clamp01((airT - WalkDuration) / 0.4f) : 0.0f;
        float flash = airlock ? Smooth01(Clamp01((airT - (WalkDuration + 0.30f)) / 0.4f)) : 0.0f;
        float fadeIn = 1.0f - Clamp01(_elapsed / FadeInSeconds);
        float promptAlpha = Clamp01((t - 0.8f) / 0.45f);

        // --- Камера A ---
        Vector3 desiredPos;
        Vector3 desiredLook;
        if (!airlock)
        {
            float k = Smooth01(Clamp01(t / ConcourseAutoWalkSeconds));
            desiredPos = HallCamStartPos.Lerp(HallCamEndPos, k);
            desiredLook = HallCamLook;
        }
        else
        {
            float w = walkProgress;
            Vector3 hero = HeroStartPoint.Lerp(DoorStopPoint, SmoothWalk(w));
            // Сопровождающая камера: от фронтального 3/4 (виден визор и походка) к обзору шлюза.
            Vector3 camPosFollow = new(
                Mathf.Lerp(0.85f, 4.75f, w),
                Mathf.Lerp(1.52f, 1.46f, w),
                Mathf.Lerp(-0.55f, -2.0f, Smooth01(w)));
            Vector3 heroLook = hero + new Vector3(0.20f, 0.66f, -0.10f);
            float gateBlend = Smooth01(Clamp01((w - 0.70f) / 0.30f));
            Vector3 gateLook = new(4.56f, 1.16f, -6.8f);
            Vector3 lookFollow = heroLook.Lerp(gateLook, gateBlend * 0.90f);

            // Плавный переход от широкого кадра к сопровождающему в начале прохода.
            float blend = Smooth01(Clamp01(airT / 0.55f));
            Vector3 a1Pos = HallCamEndPos;
            desiredPos = a1Pos.Lerp(camPosFollow, blend);
            desiredLook = HallCamLook.Lerp(lookFollow, blend);

            if (!_cameraInitialized)
            {
                _camPos = desiredPos;
                _camLook = desiredLook;
                _cameraInitialized = true;
            }
            else
            {
                float smooth = 1.0f - Mathf.Exp(-7.5f * Mathf.Max(dt, 0.0f));
                _camPos = _camPos.Lerp(desiredPos, smooth);
                _camLook = _camLook.Lerp(desiredLook, smooth);
            }

            desiredPos = _camPos;
            desiredLook = _camLook;
        }

        if (!airlock)
        {
            // В широком кадре камера движется детерминированно от времени (без накопления сглаживания).
            _camPos = desiredPos;
            _camLook = desiredLook;
        }

        _cameraA.Transform = new Transform3D(Basis.LookingAt((desiredLook - desiredPos).Normalized(), Vector3.Up), desiredPos);

        // --- Дверь шлюза ---
        float slide = DoorWidth * 0.5f * doorOpen;
        _doorLeft.Position = new Vector3(GateCenterX - (DoorWidth * 0.25f) - slide, DoorHeight * 0.5f, DoorPanelZ);
        _doorRight.Position = new Vector3(GateCenterX + (DoorWidth * 0.25f) + slide, DoorHeight * 0.5f, DoorPanelZ);
        // Номера «0»/«3» видны только на закрытых створках (иначе выглядывают из-за стоек).
        _doorDigitLeft.Visible = doorOpen < 0.06f;
        _doorDigitRight.Visible = doorOpen < 0.06f;
        bool opening = doorOpen > 0.02f;
        _gateLamp.MaterialOverride = opening ? _lampGreen : _lampRed;
        float lampPulse = opening ? 1.0f : (Mathf.Sin(t * 5.0f) > 0.0f ? 1.0f : 0.55f);
        _gateLamp.Scale = new Vector3(lampPulse, lampPulse, 1.0f);
        _gateLight.LightEnergy = (3.4f * Smooth01(doorOpen)) + (1.2f * Smooth01(enter));
        _gateArrow.Visible = !airlock;
        _gateArrow.Position = new Vector3(GateCenterX, 3.56f + (Mathf.Sin(t * 4.0f) * 0.07f), HallBackZ + 0.35f);
        _gateArrow.RotateY(dt * 2.4f);

        if (enter > 0.01f)
        {
            float grow = Smooth01(enter);
            _doorCurtain.Visible = true;
            _doorCurtain.Scale = new Vector3(Mathf.Lerp(0.04f, 1.0f, grow), Mathf.Lerp(0.9f, 1.0f, grow), 1.0f);
            _curtainMaterial.AlbedoColor = new Color(0.74f, 0.99f, 1.0f).Lerp(Colors.White, grow);
        }
        else
        {
            _doorCurtain.Visible = false;
        }

        // --- Экипаж ---
        float walkRate = 11.0f;
        Vector3 baseDir = (DoorStopPoint - HeroStartPoint).Normalized();
        float baseYaw = Mathf.Atan2(baseDir.X, baseDir.Z);
        // В зале экипаж стоит вполоборота к камере; на старте прохода разворачивается к шлюзу.
        float turnToPath = Smooth01(Clamp01(walkT / 0.50f));

        for (int k = MaxCrewCount - 1; k >= 1; k--)
        {
            if (k >= _crewCount)
            {
                _crew[k].Root.Visible = false;
                continue;
            }

            float lag = k * 0.045f;
            float pk = airlock ? Clamp01((walkProgress - lag) / (1.0f - lag)) : 0.0f;
            Vector3 kpos = CrewSlots[k].Lerp(DoorStopPoint, SmoothWalk(pk));
            float enterK = airlock ? Smooth01(Clamp01((airT - WalkDuration - (k * 0.045f)) / 0.4f)) : 0.0f;
            if (enterK > 0.0f)
            {
                kpos = kpos.Lerp(DoorEnterPoint, enterK);
            }

            bool walkingK = airlock && pk < 1.0f;
            float idleYawK = IdleHeroYaw + ((k - 1.5f) * 0.16f);
            float kyaw = Mathf.LerpAngle(idleYawK, baseYaw, turnToPath);
            kyaw = Mathf.LerpAngle(kyaw, Mathf.Pi, Clamp01(enterK * 1.6f));
            _crew[k].Root.Visible = enterK < 0.98f;
            if (_crew[k].Root.Visible)
            {
                PoseCrew(_crew[k], kpos, kyaw, t, airT * walkRate, walkingK);
            }
        }

        // Пилот.
        Vector3 heroPos = HeroStartPoint.Lerp(DoorStopPoint, SmoothWalk(walkProgress));
        float enterS = Smooth01(enter);
        heroPos = heroPos.Lerp(DoorEnterPoint, enterS);
        float heroYaw = Mathf.LerpAngle(IdleHeroYaw, baseYaw, turnToPath);
        heroYaw = Mathf.LerpAngle(heroYaw, Mathf.Pi, Clamp01(enterS * 1.6f));
        bool heroVisible = enter < 0.94f;
        _crew[0].Root.Visible = heroVisible;
        if (heroVisible)
        {
            PoseCrew(_crew[0], heroPos, heroYaw, t, airT * walkRate, walking);
        }

        _heroMarker.Visible = !airlock;
        _heroMarker.Position = new Vector3(HeroStartPoint.X, 1.52f + (Mathf.Sin(t * 4.0f) * 0.05f), HeroStartPoint.Z);
        _heroMarker.RotateY(dt * 2.2f);

        // --- Экстерьер за окном и мелкая анимация ---
        _windowPlanet.RotateY(dt * 0.035f);
        _ringSilhouette.RotateZ(dt * 0.03f);
        _solarArray.RotateZ(dt * 0.025f);
        _solarArray.Position = new Vector3(-13.2f, 4.0f + (Mathf.Sin(t * 0.25f) * 0.25f), -32.0f);

        _drone.Position = new Vector3(1.5f + (Mathf.Sin(t * 0.33f) * 2.1f), 1.22f + (Mathf.Sin(t * 2.1f) * 0.08f), -4.3f + (Mathf.Cos(t * 0.33f) * 0.4f));
        _drone.RotateY(dt * 0.8f);
        _kioskFlame.Scale = new Vector3(1.0f, 1.35f + (0.25f * Mathf.Sin(t * 11.0f) * Mathf.Sin((t * 4.1f) + 1.0f)), 1.0f);
        _sleeperHead.Scale = new Vector3(1.0f + (0.02f * Mathf.Sin(t * 1.7f)), 1.0f + (0.035f * Mathf.Sin(t * 1.7f)), 1.0f + (0.02f * Mathf.Sin(t * 1.7f)));

        // «Z-z-z» над спящим: поднимается и тает по кругу.
        float zPhase = (t * 0.36f) % 1.0f;
        _sleepZLabel.Position = new Vector3(0.55f + (zPhase * 0.28f), 1.34f + (zPhase * 0.34f), -5.68f);
        _sleepZLabel.Modulate = new Color(0.74f, 0.99f, 1.0f, (1.0f - zPhase) * 0.9f);

        _boardRecLight.Scale = Vector3.One * (Mathf.Sin(t * 3.2f) > 0.0f ? 1.0f : 0.3f);

        // Спокойные NPC в зале (ожидающий пассажир с чемоданом).
        PoseWaitingPassenger(t);

        // --- HUD зала ---
        _hud.Mode = IntroHudOverlay.HudMode.Hall;
        _hud.StationCaption = $"СТАНЦИЯ «{_stationName}»";
        _hud.LocationAlpha = Clamp01((t - 0.22f) / 0.4f);
        _hud.HintText = airlock ? "[Esc] — пропустить" : "[Enter / D / клик] — к шлюзу · [Esc] — пропустить";
        _hud.HintAlpha = promptAlpha;

        if (fadeIn > 0.004f)
        {
            return fadeIn;
        }

        return flash;
    }

    private void PoseWaitingPassenger(float t)
    {
        foreach (CrewRig npc in _idleNpcs)
        {
            if (npc.Root.Name != "WaitingPassenger")
            {
                continue;
            }

            PoseCrew(npc, npc.Root.Position, 1.15f, t + 2.3f, 0.0f, false);
        }
    }

    private void PoseCrew(CrewRig rig, Vector3 position, float yaw, float time, float walkPhase, bool walking)
    {
        rig.Root.Position = position;
        rig.Root.Rotation = new Vector3(0.0f, yaw, 0.0f);
        int idx = rig.Index;

        if (walking)
        {
            float s = Mathf.Sin(walkPhase);
            float c = Mathf.Cos(walkPhase);
            rig.LegL.Rotation = new Vector3(s * 0.64f, 0.0f, 0.0f);
            rig.LegR.Rotation = new Vector3(-s * 0.64f, 0.0f, 0.0f);
            rig.ArmL.Rotation = new Vector3(-s * 0.58f, 0.0f, -0.20f);
            rig.ArmR.Rotation = new Vector3(s * 0.58f, 0.0f, 0.20f);
            rig.Torso.Position = new Vector3(0.0f, 0.03f * Mathf.Abs(c), 0.0f);
            rig.Torso.Rotation = new Vector3(0.11f, 0.0f, s * 0.055f);
        }
        else
        {
            float bob = 0.035f * Mathf.Sin((time * 2.4f) + (idx * 1.7f));
            float sway = Mathf.Sin((time * 2.0f) + (idx * 1.3f));
            rig.LegL.Rotation = Vector3.Zero;
            rig.LegR.Rotation = Vector3.Zero;
            rig.ArmL.Rotation = new Vector3(sway * 0.10f, 0.0f, -0.20f - (0.04f * Mathf.Sin(time * 1.9f + idx)));
            rig.ArmR.Rotation = new Vector3(-sway * 0.10f, 0.0f, 0.20f + (0.04f * Mathf.Sin(time * 1.9f + idx)));
            rig.Torso.Position = new Vector3(0.0f, bob, 0.0f);
            rig.Torso.Rotation = new Vector3(0.015f * sway, 0.06f * Mathf.Sin((time * 0.9f) + (idx * 2.1f)), 0.02f * sway);
        }

        float blink = Mathf.Sin((time * 6.5f) + idx) > -0.25f ? 1.0f : 0.35f;
        rig.AntennaLight.Scale = Vector3.One * blink;
    }

    // ---------------------------------------------------------------------------------------------
    // Космос: старт корабля и камера
    // ---------------------------------------------------------------------------------------------

    private float UpdateSpace(float t, float dt)
    {
        float cam = Clamp01((t - 0.9f) / 3.1f);
        float camEase = Smooth01(cam);
        float release = Clamp01((t - 0.95f) / 2.7f);
        float ignition = Clamp01((t - 0.50f) / 0.55f);
        float flicker = 0.72f + (0.28f * Mathf.Sin(t * 34.0f)) + (0.12f * Mathf.Sin(t * 57.0f));

        // Камера B: медленный наезд и панорама влево вслед за кораблём.
        Vector3 camPos = new Vector3(0.9f, 0.35f, 1.6f).Lerp(new Vector3(-2.3f, -0.45f, -2.2f), camEase);
        Vector3 camLook = new Vector3(1.0f, 0.45f, -30.0f).Lerp(new Vector3(-4.6f, -1.0f, -27.0f), camEase);
        _cameraB.Transform = new Transform3D(Basis.LookingAt((camLook - camPos).Normalized(), Vector3.Up), camPos);

        // Корабль: стыковка → зажигание → уход по дуге влево-вниз-к камере.
        Vector3 offset = new(
            -9.6f * release * release,
            (1.9f * Mathf.Sin(release * Mathf.Pi)) - (1.2f * release * release),
            11.5f * release * release);
        Vector3 pos = _shipDockPos + offset;

        float eps = 0.015f;
        float pA = Mathf.Max(0.0f, release - eps);
        float pB = Mathf.Min(1.0f, release + eps);
        Vector3 dA = new(-9.6f * pA * pA, (1.9f * Mathf.Sin(pA * Mathf.Pi)) - (1.2f * pA * pA), 11.5f * pA * pA);
        Vector3 dB = new(-9.6f * pB * pB, (1.9f * Mathf.Sin(pB * Mathf.Pi)) - (1.2f * pB * pB), 11.5f * pB * pB);
        Vector3 vel = dB - dA;
        float horiz = Mathf.Sqrt((vel.X * vel.X) + (vel.Z * vel.Z));
        float yaw = release > 0.001f ? Mathf.Atan2(vel.Z, -vel.X) : 0.0f;
        float pitch = release > 0.001f ? -Mathf.Atan2(vel.Y, Mathf.Max(horiz, 0.001f)) * 0.65f : 0.0f;
        float roll = (0.22f * Mathf.Sin(release * Mathf.Pi)) - (0.08f * release);
        Basis basis = _shipDockBasis * new Basis(Vector3.Up, yaw) * new Basis(Vector3.Back, pitch) * new Basis(Vector3.Right, roll);
        _ship.Transform = new Transform3D(basis, pos);

        // Пламя и свечение двигателя.
        float power = ignition;
        bool flameVisible = power > 0.02f;
        _flameOuterRoot.Visible = flameVisible;
        _shipGlow.Visible = flameVisible;
        if (flameVisible)
        {
            float len = (0.55f + (1.55f * power) + (0.85f * release)) * (0.84f + (0.16f * flicker));
            float widthScale = 0.75f + (0.35f * power);
            _flameOuter.Scale = new Vector3(widthScale, len, widthScale);
            _flameOuter.Position = new Vector3(0.75f * len, 0.0f, 0.0f);
            _flameInner.Scale = new Vector3(widthScale * 0.95f, len * 0.62f, widthScale * 0.95f);
            _flameInner.Position = new Vector3(0.45f * len * 0.62f, 0.0f, 0.0f);
            float glowScale = (0.55f + (0.9f * power) + (0.25f * flicker)) * 1.6f;
            _shipGlow.Scale = new Vector3(glowScale, glowScale, glowScale);
        }

        Material nozzleMat = Lit(new Color(0.25f + (0.65f * power), 0.10f + (0.35f * power), 0.05f + (0.15f * power)), power > 0.1f ? 1.6f * power : 0.0f);
        foreach (MeshInstance3D nozzle in _engineNozzles)
        {
            nozzle.MaterialOverride = nozzleMat;
        }

        _engineLight.LightEnergy = 3.2f * power;

        // Искры-эмиттеры позади сопла.
        Vector3 tail = pos + (basis * new Vector3(2.3f, -0.02f, 0.0f));
        Vector3 back = basis * new Vector3(1.0f, 0.0f, 0.0f);
        for (int i = 0; i < _embers.Count; i++)
        {
            MeshInstance3D ember = _embers[i];
            if (release <= 0.02f || power < 0.25f)
            {
                ember.Visible = false;
                continue;
            }

            float age = (t * 1.25f + (i / (float)_embers.Count) + (Hash01(i, 11, 5) * 0.1f)) % 1.0f;
            Vector3 spread = new(
                (Hash01(i, 3, 9) - 0.5f) * 0.55f,
                (Hash01(i, 7, 13) - 0.5f) * 0.55f,
                (Hash01(i, 5, 21) - 0.5f) * 0.55f);
            Vector3 emberPos = tail + (back * (0.2f + (age * 3.4f * (0.4f + release)))) + (spread * (0.4f + (age * 1.6f)));
            float size = (1.0f - age) * 0.75f * (0.7f + (0.5f * release));
            ember.Visible = true;
            ember.Position = emberPos;
            ember.Scale = new Vector3(size, size, size);
        }

        // Маяк станции и медленное вращение планеты.
        float beacon = Mathf.Sin(t * 3.4f) > 0.2f ? 1.0f : 0.3f;
        _stationBeacon.Scale = Vector3.One * beacon;
        _launchPlanet.RotateY(dt * 0.012f);

        // --- HUD космоса ---
        float capA = Clamp01((t - 1.45f) / 0.4f);
        string line2 = "СМЕНА НАЧАЛАСЬ · ДА ХРАНИТ ВАС АРХИТЕКТОР";
        int visible = Mathf.Clamp((int)(((t - 1.9f) / 0.8f) * line2.Length) + 1, 0, line2.Length);
        _hud.Mode = IntroHudOverlay.HudMode.Launch;
        _hud.LaunchLine1 = $"БОРТ {_registryCode} · «УТРЕННЯЯ ЗВЕЗДА»";
        _hud.LaunchLine2 = line2;
        _hud.LaunchVisibleChars = visible;
        _hud.LaunchCaptionAlpha = capA;
        _hud.LaunchCursorVisible = Mathf.Sin(t * 24.0f) > 0.0f;
        _hud.HintText = "[Enter / Esc] — пропустить";
        _hud.HintAlpha = Clamp01((t - 0.7f) / 0.3f);

        return 1.0f - Smooth01(Clamp01(t / 0.62f));
    }

    // ---------------------------------------------------------------------------------------------
    // Процедурная планета: низкополигональная сфера с вершинными цветами (запечённый свет)
    // ---------------------------------------------------------------------------------------------

    private Vector3 SphereDirection(float theta, float phi)
        => new(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));

    private Color PlanetColorAt(Vector3 dir)
    {
        PlanetLook look = _look;
        Color baseCol = look.Land;
        if (look.GasBands)
        {
            float wobble = Mathf.Sin((dir.Y * 3.1f) + look.BandPhase) * 0.25f;
            float band = Mathf.Sin((dir.Y * look.BandFreq) + look.BandPhase + wobble);
            if (band > 0.30f)
            {
                baseCol = look.High;
            }
            else if (band < -0.25f)
            {
                baseCol = look.Deep.Lerp(look.Land, 0.35f);
            }
        }
        else
        {
            foreach (PlanetSpot spot in _planetSpots)
            {
                if (dir.Dot(spot.Direction) < spot.Cosine)
                {
                    continue;
                }

                baseCol = spot.Kind switch
                {
                    0 => look.Deep.Lerp(look.Land, 0.20f),
                    1 => look.High,
                    _ => look.Emissive > 0.0f ? look.EmissiveColor : look.High,
                };
            }
        }

        return baseCol;
    }

    private ArrayMesh BuildPlanetMesh()
    {
        const int lon = 22;
        const int lat = 11;
        Vector3 sunDir = new Vector3(-0.45f, 0.55f, 0.70f).Normalized();
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();

        void AddTriangle(Vector3 a, Vector3 b, Vector3 c, int fi)
        {
            Vector3 centroid = (a + b + c).Normalized();
            Color baseCol = PlanetColorAt(centroid);
            float nd = centroid.Dot(sunDir);
            float lit = nd >= 0.0f ? 0.44f + (0.72f * nd) : 0.44f + (0.16f * nd);
            float jitter = 0.97f + (0.06f * Hash01(fi, 3, 41));
            Color col = new(
                Mathf.Clamp(baseCol.R * lit * jitter, 0.0f, 1.0f),
                Mathf.Clamp(baseCol.G * lit * jitter, 0.0f, 1.0f),
                Mathf.Clamp(baseCol.B * lit * jitter, 0.0f, 1.0f));
            // Тонкая примесь цвета атмосферы на лимбе/ночной стороне.
            float atmLerp = 0.10f + (0.16f * Clamp01(1.0f - nd));
            col = col.Lerp(new Color(_look.Atmosphere.R * 0.55f, _look.Atmosphere.G * 0.55f, _look.Atmosphere.B * 0.55f), atmLerp);
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            normals.Add(centroid);
            normals.Add(centroid);
            normals.Add(centroid);
            colors.Add(col);
            colors.Add(col);
            colors.Add(col);
        }

        int faceIndex = 0;
        for (int j = 0; j < lat; j++)
        {
            float t0 = Mathf.Pi * j / lat;
            float t1 = Mathf.Pi * (j + 1) / lat;
            for (int i = 0; i < lon; i++)
            {
                float p0 = Mathf.Tau * i / lon;
                float p1 = Mathf.Tau * (i + 1) / lon;
                Vector3 a = SphereDirection(t0, p0);
                Vector3 b = SphereDirection(t1, p0);
                Vector3 c = SphereDirection(t0, p1);
                Vector3 d = SphereDirection(t1, p1);
                if (j > 0)
                {
                    AddTriangle(a, c, b, faceIndex++);
                }

                if (j < lat - 1)
                {
                    AddTriangle(b, c, d, faceIndex++);
                }
            }
        }

        return BuildArrayMesh(vertices, normals, colors);
    }
}
