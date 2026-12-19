using System;
using System.Collections.Generic;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.Station;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Процедурная 3D-геометрия станции: общие помощники, материалы, оболочка/коридоры, зал ожидания,
// NPC-фигуры, интерактивные точки и применение процедурных данных сида.
public partial class StationHubView
{
    // То же небо, что в полёте (SystemFlightView): шаг 1 «станция в космосе» — окно хаба показывает
    // реальный процедурный космос системы, а не отдельную статичную картинку.
    private const string SkyShaderPath = "res://assets/shaders/space_sky.gdshader";
    private const float WallThickness = 0.30f;
    private const float TileGap = 0.055f;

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

    private static readonly Vector3 ConcourseStart = new(-1.75f, 0.0f, 0.9f);
    private static readonly Vector3 SleeperZBase = new(0.23f, 1.34f, -5.97f);
    private static readonly Vector3 BoothPosition = new(-3.6f, 0.0f, -4.9f);
    private static readonly Vector3 PassengerPosition = new(2.35f, 0.0f, -6.0f);
    private static readonly Vector3 DroneBase = new(1.2f, 1.25f, -3.8f);

    // Планета за панорамным окном зала: центр и радиус (единицы сцены). Диск целиком попадает
    // в проём окна, поэтому лимб не обрезан, а атмосферный ореол и терминатор читаются.
    private static readonly Vector3 WindowPlanetPosition = new(10.2f, 0.9f, -63.0f);
    private const float WindowPlanetRadius = 11.5f;
    private static readonly Vector3 WindowMoonPosition = new(-13.0f, 9.5f, -56.0f);
    private const float WindowMoonRadius = 1.6f;

    // Мировое направление НА звезду для планет за окном: свет с правого верхнего борта,
    // чтобы в кадре был виден и день, и мягкий терминатор.
    private static readonly Vector3 WindowPlanetSun = new Vector3(0.62f, 0.40f, 0.68f).Normalized();

    // Планета-лимб в сцене старта (далеко внизу слева).
    private static readonly Vector3 LaunchPlanetPosition = new(-130.0f, -155.0f, -215.0f);
    private const float LaunchPlanetRadius = 150.0f;
    private static readonly Vector3 LaunchPlanetSun = new Vector3(-0.20f, 0.50f, 0.84f).Normalized();

    // Точки взаимодействия (локальные координаты станции, пол).
    private static readonly Vector3 MissionInteractPoint = new(-10.55f, 0.0f, -1.72f);
    private static readonly Vector3 ClerkInteractPoint = new(-13.4f, 0.0f, -1.42f);
    private static readonly Vector3 ConfessorInteractPoint = new(-2.95f, 0.0f, 12.55f);
    private static readonly Vector3 BartenderInteractPoint = new(6.3f, 0.0f, 11.95f);
    private static readonly Vector3 KioskInteractPoint = new(15.3f, 0.0f, 9.85f);
    private static readonly Vector3 EngineerInteractPoint = new(13.5f, 0.0f, 9.55f);
    private static readonly Vector3 BoardingInteractPoint = new(14.0f, 0.0f, -0.5f);
    private static readonly Vector3 ArcadeInteractPoint = new(8.95f, 0.0f, 12.65f);
    private static readonly Vector3 CurrencyInteractPoint = new(4.20f, 0.0f, 12.30f);
    private static readonly Vector3 JukeboxInteractPoint = new(9.15f, 0.0f, 11.65f);
    private static readonly Vector3 DrawingBoardInteractPoint = new(3.15f, 0.0f, 10.9f);
    private static readonly Vector3 ShipyardInteractPoint = new(12.86f, 0.0f, 10.35f);
    // Терминал «Галнет» на северной стене зала справа от окна (плоскость стены z = −7.0).
    private static readonly Vector3 MediaInteractPoint = new(4.55f, 0.0f, -5.90f);

    // Точки сохранения: «тихий угол» в храме, терминал в зале, койка в кубрике. Подписи и визуал
    // зависят от крестика пилота (см. SaveSitePolicy и ApplySaveSiteLabels).
    private static readonly Vector3 SaveAltarVisualPosition = new(-9.02f, 0.0f, 9.15f);
    private static readonly Vector3 SaveAltarInteractPoint = new(-8.30f, 0.0f, 9.15f);
    private static readonly Vector3 SaveTerminalVisualPosition = new(-1.0f, 0.0f, 4.62f);
    private static readonly Vector3 SaveTerminalInteractPoint = new(-1.0f, 0.0f, 3.95f);
    private static readonly Vector3 BunkLogInteractPoint = new(12.78f, 0.0f, 7.55f);

    private readonly record struct WallOpening(float Min, float Max, float Bottom, float Top)
    {
        public WallOpening(float min, float max, float top)
            : this(min, max, 0.0f, top)
        {
        }
    }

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

    private sealed class NpcFigure
    {
        public CrewRig Rig = null!;
        public Vector3 Position;
        public float BaseYaw;
        public float Phase;
    }

    // --- Построенные 3D-узлы ---
    private bool _built;
    private WorldEnvironment _worldEnvironment = null!;
    private ShaderMaterial _skyMaterial = null!;
    private Node3D _hubRoot = null!;
    private Node3D _world = null!;
    private Node3D _actors = null!;
    private Node3D _launchRoot = null!;
    private Camera3D _camera = null!;
    private Camera3D _launchCamera = null!;
    private CanvasLayer _hudLayer = null!;
    private HubHudOverlay _hud = null!;
    private readonly List<SubViewport> _crtViewports = new();
    private HubCrtScreen _crtDeparture = null!;
    private HubCrtScreen _crtGate = null!;
    private HubCrtScreen _crtContracts = null!;
    private HubCrtScreen _crtMenu = null!;
    private HubCrtScreen _crtKiosk = null!;
private HubCrtScreen _crtMedia = null!;
    private HubCrtScreen _crtDrawing = null!;
    private MeshInstance3D _boardRecLight = null!;
    private LivingStationSnapshot? _livingStation;

    private DirectionalLight3D _hallSun = null!;
    private DirectionalLight3D _dockSun = null!;
    private Node3D _concourse = null!;
    private MeshInstance3D _windowPlanet = null!;
    private ProceduralPlanetView? _windowPlanetView;
    private ProceduralPlanetView? _moonPlanetView;
    private Node3D _ringSilhouette = null!;
    private Node3D _solarArray = null!;
    private Node3D _dockedShip = null!;
    private Vector3 _dockedShipBase;
    private readonly List<MeshInstance3D> _dockBlinkLights = new();
    private Node3D _drone = null!;
    private MeshInstance3D _sleeperHead = null!;
    private Label3D _sleepZLabel = null!;
    private Node3D _kioskFlame = null!;
    private readonly List<Node3D> _flames = new();

    // Шлюз «ШЛЮЗ 3» (анимация створок при приближении).
    private Node3D _gateRoot = null!;
    private MeshInstance3D _doorLeft = null!;
    private MeshInstance3D _doorRight = null!;
    private Label3D _doorDigitLeft = null!;
    private Label3D _doorDigitRight = null!;
    private MeshInstance3D _gateLamp = null!;
    private Material _lampRed = null!;
    private Material _lampGreen = null!;
    private OmniLight3D _gateLight = null!;
    private float _gateOpen;
    private float _gateOpenTarget;
    private Vector3 _gateDoorHomeLeft;

    // Сцена старта корабля.
    private DirectionalLight3D _spaceSun = null!;
    private MeshInstance3D _launchPlanet = null!;
    private ProceduralPlanetView? _launchPlanetView;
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
    private StandardMaterial3D _nozzleMaterial = null!;
    private readonly List<MeshInstance3D> _embers = new();
    private Vector3 _shipDockPos;
    private Basis _shipDockBasis = Basis.Identity;

    private StandardMaterial3D _planetMaterial = null!;
    private ArrayMesh? _planetMesh;
    private readonly List<NpcFigure> _npcs = new();
    private readonly List<HubInteractable> _interactables = new();
    private readonly Dictionary<string, StandardMaterial3D> _materialCache = new();
    // Пресеты Serious-стиля для поверхностей хаба (неон, стекло, пол/стены, свечение).
    private HubMaterialTheme _materialTheme = null!;
    private Texture2D? _glowTextureWarm;
    private Texture2D? _glowTextureCyan;
    private Texture2D? _glowTextureWhite;

    // ---------------------------------------------------------------------------------------------
    // Материалы и примитивы
    // ---------------------------------------------------------------------------------------------

    private static Color WithA(Color c, float alpha) => new(c.R, c.G, c.B, Mathf.Clamp(alpha, 0.0f, 1.0f));

    private static float Clamp01(float value) => Mathf.Clamp(value, 0.0f, 1.0f);

    private static float Smooth01(float x)
    {
        x = Clamp01(x);
        return x * x * (3.0f - (2.0f * x));
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return Mathf.Sqrt((dx * dx) + (dz * dz));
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

    private Material Unshaded(Color color)
    {
        // Неон/вывески/LED — пресет Color full bright: unshaded-цвет ровно той же палитры,
        // что и раньше, но теперь через общую карту пресетов (и с шейдером, если он есть).
        return _materialTheme.Surface(HubSurfaceKind.NeonSign, color);
    }

    private static StandardMaterial3D VertexColorUnshadedMaterial()
    {
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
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

    private Material AdditiveGlow(Texture2D texture, Color tint, bool billboard = true)
    {
        // Пресет Add: аддитивный слой без записи глубины — то же свечение, что и раньше,
        // но флаги берутся из карты пресетов (LowSpec не тянет отражений/блик-слоёв).
        return _materialTheme.Glow(texture, tint, billboard);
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

    private MeshInstance3D AddTorus(Node3D parent, string name, Vector3 position, float inner, float outer, Material material, Vector3? rotationDegrees = null, int rings = 14, int ringSegments = 6)
        => AddMesh(parent, name, new TorusMesh { InnerRadius = inner, OuterRadius = outer, Rings = rings, RingSegments = ringSegments }, material, position, rotationDegrees);

    private Label3D AddLabel(
        Node3D parent,
        string name,
        Vector3 position,
        string text,
        int fontSize,
        float pixelSize,
        Color color,
        HorizontalAlignment alignment = HorizontalAlignment.Center,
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
            // Label3D.Width — в пикселях (для переноса и fill-выравнивания), не в метрах.
            // Автоперенос здесь выключен, поэтому 0 — «ширина по тексту».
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

    private static StaticBody3D AddSolidBox(Node3D parent, string name, Vector3 position, Vector3 size, Material material, Vector3? rotationDegrees = null)
    {
        var body = new StaticBody3D
        {
            Name = name,
            Position = position,
            CollisionLayer = 1u,
            CollisionMask = 0u,
        };
        if (rotationDegrees.HasValue)
        {
            body.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(body);
        AddMesh(body, "Mesh", new BoxMesh { Size = size }, material, Vector3.Zero);
        body.AddChild(new CollisionShape3D { Name = "Shape", Shape = new BoxShape3D { Size = size } });
        return body;
    }

    private static StaticBody3D AddColliderBox(Node3D parent, string name, Vector3 position, Vector3 size)
    {
        var body = new StaticBody3D
        {
            Name = name,
            Position = position,
            CollisionLayer = 1u,
            CollisionMask = 0u,
        };
        parent.AddChild(body);
        body.AddChild(new CollisionShape3D { Name = "Shape", Shape = new BoxShape3D { Size = size } });
        return body;
    }

    private static void SetVisualLayers(Node node, uint layers)
    {
        if (node is VisualInstance3D visual)
        {
            visual.Layers = layers;
        }

        foreach (Node child in node.GetChildren())
        {
            SetVisualLayers(child, layers);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Сборка сцены
    // ---------------------------------------------------------------------------------------------

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _materialTheme = HubMaterialTheme.CreateForPlatform();
        _glowTextureWarm = MakeGlowTexture(new Color(1.0f, 0.78f, 0.45f, 1.0f), new Color(1.0f, 0.35f, 0.10f, 0.0f));
        _glowTextureCyan = MakeGlowTexture(new Color(0.80f, 0.98f, 1.0f, 1.0f), new Color(0.15f, 0.65f, 1.0f, 0.0f));
        _glowTextureWhite = MakeGlowTexture(new Color(1.0f, 1.0f, 1.0f, 1.0f), new Color(0.6f, 0.8f, 1.0f, 0.0f));

        BuildEnvironment();

        _hubRoot = new Node3D { Name = "Hub" };
        AddChild(_hubRoot);
        _world = new Node3D { Name = "World" };
        _hubRoot.AddChild(_world);
        _actors = new Node3D { Name = "Actors" };
        _hubRoot.AddChild(_actors);

        BuildConcourse();
        BuildCorridorWest();
        BuildMissionOffice();
        BuildCorridorChapel();
        BuildChapel();
        BuildCorridorBar();
        BuildBar();
        BuildCorridorEast();
        BuildGateHall();
        BuildCorridorCrew();
        BuildCrewQuarters();
        BuildFloorCollision();

        BuildNpcs();
        EnsureCrowdBuilt();
        RegisterInteractables();
        BuildPlayerAndCompanions();
        BuildRemotePlayers();
        BuildHubCamera();
        BuildLaunchStage();
        BuildHudLayer();
    }

    private void BuildEnvironment()
    {
        _skyMaterial = new ShaderMaterial { Shader = GD.Load<Shader>(SkyShaderPath) };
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
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.42f, 0.48f, 0.70f),
            AmbientLightEnergy = 0.78f,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
            BackgroundEnergyMultiplier = 1.0f,
        };
        _worldEnvironment = new WorldEnvironment { Name = "HubEnvironment", Environment = environment };
        AddChild(_worldEnvironment);
    }

    /// <summary>
    /// Согласует ambient и «планетный» свет хаба с единой моделью космического освещения
    /// (<see cref="InteriorLightingPlan"/>): цвет светила, фаза/затмение и тёплый свет дока.
    /// Геометрия, лампы зала и палитра комнат не меняются — только цвет/яркость ambient и
    /// окна-«PlanetShine», чтобы интерьер станции жил в том же свете, что орбита.
    /// </summary>
    /// <param name="plan">План освещения интерьера из чистого ядра (обычно с <c>docked: true</c>).</param>
    public void ApplyCosmicInteriorLighting(in InteriorLightingPlan plan)
    {
        if (_worldEnvironment?.Environment is { } environment)
        {
            float weight = Mathf.Clamp((float)plan.AmbientTintWeight01 * 0.7f, 0.0f, 0.35f);
            environment.AmbientLightColor = new Color(0.42f, 0.48f, 0.70f).Lerp(ToColor(plan.AmbientTint), weight);
            environment.AmbientLightEnergy = Mathf.Clamp(
                0.78f * (float)plan.AmbientScale01,
                0.55f,
                1.10f);
        }

        // Окно-«планетный свет» в зале: цвет звезды/дока и читаемая яркость даже ночью.
        float windowScale = Mathf.Clamp(0.55f + (0.45f * (float)plan.WindowEnergy), 0.60f, 1.25f);
        if (_hallSun is not null)
        {
            _hallSun.LightColor = new Color(0.60f, 0.74f, 1.0f).Lerp(ToColor(plan.WindowColor), 0.35f);
            _hallSun.LightEnergy = 0.95f * windowScale;
        }

        if (_dockSun is not null)
        {
            _dockSun.LightColor = _dockSun.LightColor.Lerp(ToColor(plan.WindowColor), 0.30f);
            _dockSun.LightEnergy = Mathf.Clamp(_dockSun.LightEnergy, 0.25f, 1.6f) * windowScale;
        }

        if (_spaceSun is not null)
        {
            _spaceSun.LightColor = _spaceSun.LightColor.Lerp(ToColor(plan.WindowColor), 0.30f);
            _spaceSun.LightEnergy = Mathf.Clamp(_spaceSun.LightEnergy, 0.25f, 1.6f) * windowScale;
        }
    }

    /// <summary>Линейный цвет ядра освещения → Godot <see cref="Color"/> (display-referred 1:1).</summary>
    private static Color ToColor(LightingRgb color) => new((float)color.R, (float)color.G, (float)color.B);

    private void BuildHudLayer()
    {
        var layer = new CanvasLayer { Name = "HubHudLayer", Layer = DarkSpace.Core.UI.HudLayerOrder.WorldHud };
        AddChild(layer);
        _hudLayer = layer;
        _hud = new HubHudOverlay { Name = "HubHud" };
        layer.AddChild(_hud);
        _hud.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        _hud.Position = Vector2.Zero;
        _hud.Size = new Vector2(640.0f, 480.0f);
        BuildFanOverlay();
        BuildEmoteWheel();
    }

    private void BuildFloorCollision()
    {
        // Один общий пол-коллайдер под всей станцией (все комнаты и коридоры на y = 0).
        AddColliderBox(_world, "StationFloorCollider", new Vector3(1.0f, -0.25f, 3.9f), new Vector3(37.0f, 0.5f, 24.0f));
    }

    // ---------------------------------------------------------------------------------------------
    // Оболочка: пол/потолок/стены с проёмами
    // ---------------------------------------------------------------------------------------------

    private ArrayMesh BuildTiledFloorMesh(float x0, float x1, float z0, float z1, Color tileA, Color tileB, Color tileAccent, int accentEvery, int salt)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();
        // UV в метрах: зерно пресета Detail (пол) тайлится ровно раз в метр, без растяжения
        // на больших залах и без отдельного шейдера-генератора.
        var uvs = new List<Vector2>();
        int col = 0;
        for (float x = x0; x < x1 - 0.01f; x += 1.0f, col++)
        {
            int row = 0;
            for (float z = z0; z < z1 - 0.01f; z += 1.0f, row++)
            {
                Color c = ((col + row) & 1) == 0 ? tileA : tileB;
                if (accentEvery > 0 && ((col * 3) + (row * 5) + salt) % accentEvery == 0)
                {
                    c = tileAccent;
                }

                float jitter = 0.95f + (0.10f * Hash01(col + (salt * 7), row - (salt * 3), salt));
                c = new Color(Mathf.Clamp(c.R * jitter, 0f, 1f), Mathf.Clamp(c.G * jitter, 0f, 1f), Mathf.Clamp(c.B * jitter, 0f, 1f));
                float ax = x + TileGap;
                float bx = Mathf.Min(x + 1.0f, x1) - TileGap;
                float az = z + TileGap;
                float bz = Mathf.Min(z + 1.0f, z1) - TileGap;
                if (bx <= ax || bz <= az)
                {
                    continue;
                }

                Vector3 p0 = new(ax, 0.0f, az);
                Vector3 p1 = new(bx, 0.0f, az);
                Vector3 p2 = new(bx, 0.0f, bz);
                Vector3 p3 = new(ax, 0.0f, bz);
                PushQuad(vertices, normals, colors, uvs, p0, p1, p2, p3, Vector3.Up, c);
            }
        }

        return BuildArrayMesh(vertices, normals, colors, uvs);
    }

    private static void PushQuad(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<Vector2>? uvs, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color color)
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

        if (uvs is null)
        {
            return;
        }

        // Кромки плитки (метры) — база для тайлинга Detail-слоя пола.
        uvs.Add(new Vector2(p0.X, p0.Z));
        uvs.Add(new Vector2(p1.X, p1.Z));
        uvs.Add(new Vector2(p2.X, p2.Z));
        uvs.Add(new Vector2(p0.X, p0.Z));
        uvs.Add(new Vector2(p2.X, p2.Z));
        uvs.Add(new Vector2(p3.X, p3.Z));
    }

    private static ArrayMesh BuildArrayMesh(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<Vector2>? uvs = null)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        if (uvs is not null)
        {
            arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        }

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private void BuildRoomFloorAndCeiling(
        Node3D parent,
        float x0,
        float x1,
        float z0,
        float z1,
        float height,
        Color tileA,
        Color tileB,
        Color tileAccent,
        int salt,
        Color ceilingColor,
        Color beamColor,
        bool beamsAlongZ)
    {
        float w = x1 - x0;
        float d = z1 - z0;
        float cx = (x0 + x1) * 0.5f;
        float cz = (z0 + z1) * 0.5f;

        // Тёмное основание под плиткой (видно в швах) и потолочная плита.
        AddBox(parent, "FloorBase", new Vector3(cx, -0.05f, cz), new Vector3(w + 0.5f, 0.10f, d + 0.5f), Lit(new Color(0.03f, 0.045f, 0.09f)));
        ArrayMesh floorMesh = BuildTiledFloorMesh(x0, x1, z0, z1, tileA, tileB, tileAccent, 11, salt);
        AddMesh(parent, "FloorTiles", floorMesh, _materialTheme.VertexColorSurface(HubSurfaceKind.FloorTile), new Vector3(0.0f, 0.002f, 0.0f));
        AddBox(parent, "Ceiling", new Vector3(cx, height + 0.12f, cz), new Vector3(w + 0.5f, 0.24f, d + 0.5f), Lit(ceilingColor));
        // Коллайдер потолка: без него сферический запрос камеры не видит плиту и третье лицо
        // при взгляде вниз уходит выше перекрытия — видно внешнюю геометрию станции (Issue #3.24).
        AddColliderBox(parent, "CeilingCollider", new Vector3(cx, height + 0.12f, cz), new Vector3(w + 0.5f, 0.24f, d + 0.5f));

        const float beamStep = 2.1f;
        if (beamsAlongZ)
        {
            for (float x = x0 + 1.0f; x < x1 - 0.4f; x += beamStep)
            {
                AddBox(parent, "CeilingBeam", new Vector3(x, height - 0.10f, cz), new Vector3(0.2f, 0.2f, d), Lit(beamColor));
            }
        }
        else
        {
            for (float z = z0 + 1.0f; z < z1 - 0.4f; z += beamStep)
            {
                AddBox(parent, "CeilingBeam", new Vector3(cx, height - 0.10f, z), new Vector3(w, 0.2f, 0.2f), Lit(beamColor));
            }
        }
    }

    private void BuildWallX(Node3D parent, string name, float z, float x0, float x1, float height, Color wallColor, Color trimColor, Color accentColor, params WallOpening[] openings)
    {
        Array.Sort(openings, (a, b) => a.Min.CompareTo(b.Min));
        float cursor = x0;
        int index = 0;
        foreach (WallOpening opening in openings)
        {
            if (opening.Min > cursor + 0.01f)
            {
                AddWallSegmentX(parent, $"{name}_{index++}", z, cursor, opening.Min, height, wallColor, trimColor, accentColor);
            }

            float top = Mathf.Min(opening.Top, height);
            float width = opening.Max - opening.Min;
            float mid = (opening.Min + opening.Max) * 0.5f;
            if (height - top > 0.05f)
            {
                AddSolidBox(parent, $"{name}_{index++}_Lintel", new Vector3(mid, (top + height) * 0.5f, z), new Vector3(width, height - top, WallThickness), Lit(wallColor));
                AddBox(parent, $"{name}_LintelTrim", new Vector3(mid, top - 0.04f, z), new Vector3(width + 0.14f, 0.09f, WallThickness + 0.10f), Lit(trimColor));
            }

            cursor = Mathf.Max(cursor, opening.Max);
        }

        if (x1 > cursor + 0.01f)
        {
            AddWallSegmentX(parent, $"{name}_{index}_End", z, cursor, x1, height, wallColor, trimColor, accentColor);
        }
    }

    private void BuildWallZ(Node3D parent, string name, float x, float z0, float z1, float height, Color wallColor, Color trimColor, Color accentColor, params WallOpening[] openings)
    {
        Array.Sort(openings, (a, b) => a.Min.CompareTo(b.Min));
        float cursor = z0;
        int index = 0;
        foreach (WallOpening opening in openings)
        {
            if (opening.Min > cursor + 0.01f)
            {
                AddWallSegmentZ(parent, $"{name}_{index++}", x, cursor, opening.Min, height, wallColor, trimColor, accentColor);
            }

            float top = Mathf.Min(opening.Top, height);
            float width = opening.Max - opening.Min;
            float mid = (opening.Min + opening.Max) * 0.5f;
            if (height - top > 0.05f)
            {
                AddSolidBox(parent, $"{name}_{index++}_Lintel", new Vector3(x, (top + height) * 0.5f, mid), new Vector3(WallThickness, height - top, width), Lit(wallColor));
                AddBox(parent, $"{name}_LintelTrim", new Vector3(x, top - 0.04f, mid), new Vector3(WallThickness + 0.10f, 0.09f, width + 0.14f), Lit(trimColor));
            }

            cursor = Mathf.Max(cursor, opening.Max);
        }

        if (z1 > cursor + 0.01f)
        {
            AddWallSegmentZ(parent, $"{name}_{index}_End", x, cursor, z1, height, wallColor, trimColor, accentColor);
        }
    }

    private void AddWallSegmentX(Node3D parent, string name, float z, float x0, float x1, float height, Color wallColor, Color trimColor, Color accentColor)
    {
        float len = x1 - x0;
        float cx = (x0 + x1) * 0.5f;
        // Стена/панель — пресет MultiLayer: базовый слой + зерно с другим тайлингом.
        AddSolidBox(parent, name, new Vector3(cx, height * 0.5f, z), new Vector3(len, height, WallThickness), _materialTheme.Surface(HubSurfaceKind.WallPanel, wallColor));
        if (len < 0.9f)
        {
            return;
        }

        Color baseCol = new(0.028f, 0.04f, 0.085f);
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            float zo = z + (side * ((WallThickness * 0.5f) + 0.025f));
            AddBox(parent, name + "_Baseboard", new Vector3(cx, 0.13f, zo), new Vector3(len, 0.26f, 0.05f), Lit(baseCol));
            AddBox(parent, name + "_Rail", new Vector3(cx, 1.08f, zo), new Vector3(len, 0.06f, 0.04f), Lit(trimColor));
            if (len > 1.4f)
            {
                AddBox(parent, name + "_Accent", new Vector3(cx, height - 0.42f, zo), new Vector3(len, 0.045f, 0.035f), Lit(accentColor, 0.55f));
            }
        }
    }

    private void AddWallSegmentZ(Node3D parent, string name, float x, float z0, float z1, float height, Color wallColor, Color trimColor, Color accentColor)
    {
        float len = z1 - z0;
        float cz = (z0 + z1) * 0.5f;
        AddSolidBox(parent, name, new Vector3(x, height * 0.5f, cz), new Vector3(WallThickness, height, len), _materialTheme.Surface(HubSurfaceKind.WallPanel, wallColor));
        if (len < 0.9f)
        {
            return;
        }

        Color baseCol = new(0.028f, 0.04f, 0.085f);
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            float xo = x + (side * ((WallThickness * 0.5f) + 0.025f));
            AddBox(parent, name + "_Baseboard", new Vector3(xo, 0.13f, cz), new Vector3(0.05f, 0.26f, len), Lit(baseCol));
            AddBox(parent, name + "_Rail", new Vector3(xo, 1.08f, cz), new Vector3(0.04f, 0.06f, len), Lit(trimColor));
            if (len > 1.4f)
            {
                AddBox(parent, name + "_Accent", new Vector3(xo, height - 0.42f, cz), new Vector3(0.035f, 0.045f, len), Lit(accentColor, 0.55f));
            }
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Мелкие помощники декора
    // ---------------------------------------------------------------------------------------------

    private void AddCeilingTubeLamp(Node3D parent, Vector3 position, float yawDegrees, Color glow, float tubeLength = 1.4f)
    {
        var lamp = new Node3D { Name = "CeilingLamp", Position = position, RotationDegrees = new Vector3(0.0f, yawDegrees, 0.0f) };
        parent.AddChild(lamp);
        AddBox(lamp, "Housing", Vector3.Zero, new Vector3(0.36f, 0.07f, tubeLength + 0.2f), Lit(new Color(0.10f, 0.14f, 0.26f)));
        AddBox(lamp, "Tube", new Vector3(0.0f, -0.05f, 0.0f), new Vector3(0.20f, 0.04f, tubeLength), Unshaded(glow));
    }

    private void AddPendantLamp(Node3D parent, Vector3 ceilingPoint, float drop, Color glow, Color lightColor, float energy, float range)
    {
        Vector3 pos = ceilingPoint - new Vector3(0.0f, drop, 0.0f);
        AddCylinder(parent, "LampCord", new Vector3(ceilingPoint.X, ceilingPoint.Y - (drop * 0.5f), ceilingPoint.Z), 0.02f, 0.02f, drop, Lit(ColSteelDark), null, 5);
        AddCylinder(parent, "LampShade", pos, 0.08f, 0.34f, 0.26f, Lit(new Color(0.12f, 0.15f, 0.26f)), null, 8);
        AddSphere(parent, "LampBulb", pos - new Vector3(0.0f, 0.10f, 0.0f), 0.11f, Unshaded(glow), 8, 4);
        AddOmni(parent, "LampLight", pos - new Vector3(0.0f, 0.25f, 0.0f), lightColor, energy, range);
    }

    private void AddPoster(Node3D parent, string name, Vector3 position, float yawDegrees, float width, float height, Color background, Color frame, string line1, string line2, Color color1, Color color2)
    {
        var poster = new Node3D { Name = name, Position = position, RotationDegrees = new Vector3(0.0f, yawDegrees, 0.0f) };
        parent.AddChild(poster);
        AddBox(poster, "Paper", Vector3.Zero, new Vector3(width, height, 0.05f), Lit(background));
        AddBox(poster, "FrameTop", new Vector3(0.0f, (height * 0.5f) + 0.025f, 0.02f), new Vector3(width + 0.06f, 0.04f, 0.05f), Lit(frame));
        AddBox(poster, "FrameBottom", new Vector3(0.0f, (-height * 0.5f) - 0.025f, 0.02f), new Vector3(width + 0.06f, 0.04f, 0.05f), Lit(frame));
        AddBox(poster, "FrameLeft", new Vector3((-width * 0.5f) - 0.02f, 0.0f, 0.02f), new Vector3(0.04f, height, 0.05f), Lit(frame));
        AddBox(poster, "FrameRight", new Vector3((width * 0.5f) + 0.02f, 0.0f, 0.02f), new Vector3(0.04f, height, 0.05f), Lit(frame));
        float px = 0.0024f;
        AddLabel(poster, "Line1", new Vector3(0.0f, height * 0.16f, 0.035f), line1, 36, px, color1, HorizontalAlignment.Center, 0.0f);
        AddLabel(poster, "Line2", new Vector3(0.0f, -height * 0.18f, 0.035f), line2, 36, px, color2, HorizontalAlignment.Center, 0.0f);
    }

    private void AddDoorwaySign(Node3D parent, string name, Vector3 position, float yawDegrees, string text, Color textColor, float width = 2.0f)
    {
        var sign = new Node3D { Name = name, Position = position, RotationDegrees = new Vector3(0.0f, yawDegrees, 0.0f) };
        parent.AddChild(sign);
        AddBox(sign, "Plate", Vector3.Zero, new Vector3(width, 0.44f, 0.05f), Lit(new Color(0.03f, 0.05f, 0.11f)));
        AddBox(sign, "PlateTop", new Vector3(0.0f, 0.235f, 0.01f), new Vector3(width, 0.03f, 0.045f), Unshaded(textColor));
        AddBox(sign, "PlateBottom", new Vector3(0.0f, -0.235f, 0.01f), new Vector3(width, 0.03f, 0.045f), Unshaded(textColor));
        AddLabel(sign, "Label", new Vector3(0.0f, 0.0f, 0.04f), text, 40, 0.0042f, textColor, HorizontalAlignment.Center, 0.0f);
    }

    private void AddFloorGuide(Node3D parent, Vector3 from, Vector3 to, Color color, float step = 0.72f, float width = 0.085f, float dashLength = 0.34f, float startOffset = 0.35f, float endOffset = 0.35f)
    {
        Vector3 delta = new(to.X - from.X, 0.0f, to.Z - from.Z);
        float length = delta.Length();
        if (length < 0.5f)
        {
            return;
        }

        Vector3 unit = delta / length;
        float yaw = Mathf.Atan2(-unit.Z, unit.X);
        for (float s = startOffset; s < length - endOffset; s += step)
        {
            Vector3 p = new(from.X + (unit.X * s), 0.014f, from.Z + (unit.Z * s));
            AddBox(parent, "FloorGuide", p, new Vector3(dashLength, 0.022f, width), Unshaded(color), new Vector3(0.0f, Mathf.RadToDeg(yaw), 0.0f));
        }
    }

    private void AddFloorChevron(Node3D parent, Vector3 position, Vector3 direction, Color color)
    {
        float yaw = Mathf.RadToDeg(Mathf.Atan2(-direction.Z, direction.X));
        AddBox(parent, "FloorChevron", new Vector3(position.X, 0.014f, position.Z), new Vector3(0.18f, 0.022f, 0.42f), Unshaded(color), new Vector3(0.0f, yaw + 28.0f, 0.0f));
        AddBox(parent, "FloorChevron", new Vector3(position.X, 0.014f, position.Z), new Vector3(0.18f, 0.022f, 0.42f), Unshaded(color), new Vector3(0.0f, yaw - 28.0f, 0.0f));
    }

    private void AddFloorStrip(Node3D parent, float x0, float x1, float z0, float z1, Color color, float y = 0.012f)
    {
        AddBox(parent, "FloorStrip", new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.016f, z1 - z0), Unshaded(color));
    }

    private void AddBench(Node3D parent, string name, Vector3 position, float yawDegrees = 0.0f, float length = 1.6f)
    {
        var bench = new Node3D { Name = name, Position = position, RotationDegrees = new Vector3(0.0f, yawDegrees, 0.0f) };
        parent.AddChild(bench);
        AddBox(bench, "Seat", new Vector3(0.0f, 0.46f, 0.0f), new Vector3(length, 0.10f, 0.50f), Lit(ColSteel));
        AddBox(bench, "SeatTop", new Vector3(0.0f, 0.515f, 0.0f), new Vector3(length, 0.02f, 0.50f), Lit(ColSteelLight));
        AddBox(bench, "Backrest", new Vector3(0.0f, 0.76f, -0.24f), new Vector3(length, 0.46f, 0.09f), Lit(new Color(0.22f, 0.33f, 0.54f)));
        AddBox(bench, "BackrestTop", new Vector3(0.0f, 0.995f, -0.24f), new Vector3(length + 0.04f, 0.04f, 0.11f), Lit(ColSteelLight));
        foreach (float lx in new[] { -(length * 0.5f) + 0.14f, (length * 0.5f) - 0.14f })
        {
            AddBox(bench, "Leg", new Vector3(lx, 0.21f, 0.0f), new Vector3(0.09f, 0.42f, 0.44f), Lit(ColSteelDark));
        }

        AddColliderBox(bench, "BenchCollider", new Vector3(0.0f, 0.5f, -0.04f), new Vector3(length, 1.0f, 0.56f));
    }

    private void AddStool(Node3D parent, string name, Vector3 position, Color seatColor)
    {
        var stool = new Node3D { Name = name, Position = position };
        parent.AddChild(stool);
        AddCylinder(stool, "Seat", new Vector3(0.0f, 0.52f, 0.0f), 0.20f, 0.20f, 0.08f, Lit(seatColor), null, 8);
        AddCylinder(stool, "Pole", new Vector3(0.0f, 0.26f, 0.0f), 0.04f, 0.05f, 0.50f, Lit(ColSteelDark), null, 6);
        AddCylinder(stool, "Base", new Vector3(0.0f, 0.025f, 0.0f), 0.17f, 0.19f, 0.05f, Lit(ColSteel), null, 8);
        AddColliderBox(stool, "Collider", new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.36f, 0.56f, 0.36f));
    }

    private void AddRoundTable(Node3D parent, string name, Vector3 position, float radius, Color topColor, Color legColor)
    {
        var table = new Node3D { Name = name, Position = position };
        parent.AddChild(table);
        AddCylinder(table, "Top", new Vector3(0.0f, 0.93f, 0.0f), radius, radius, 0.07f, Lit(topColor), null, 12);
        AddCylinder(table, "Pedestal", new Vector3(0.0f, 0.46f, 0.0f), 0.07f, 0.09f, 0.88f, Lit(legColor), null, 6);
        AddCylinder(table, "Base", new Vector3(0.0f, 0.025f, 0.0f), 0.26f, 0.32f, 0.05f, Lit(ColSteelDark), null, 10);
        AddColliderBox(table, "Collider", new Vector3(0.0f, 0.5f, 0.0f), new Vector3(radius * 1.7f, 1.0f, radius * 1.7f));
    }

    private void AddPlant(Node3D parent, string name, Vector3 position, float scale = 1.0f)
    {
        var plant = new Node3D { Name = name, Position = position, Scale = Vector3.One * scale };
        parent.AddChild(plant);
        Color leafA = new(0.16f, 0.52f, 0.24f);
        Color leafB = new(0.24f, 0.68f, 0.30f);
        AddCylinder(plant, "Pot", new Vector3(0.0f, 0.20f, 0.0f), 0.24f, 0.17f, 0.40f, Lit(new Color(0.40f, 0.20f, 0.12f)), null, 8);
        AddCylinder(plant, "Soil", new Vector3(0.0f, 0.41f, 0.0f), 0.20f, 0.20f, 0.03f, Lit(new Color(0.10f, 0.07f, 0.05f)), null, 8);
        AddCylinder(plant, "Stem", new Vector3(0.0f, 0.66f, 0.0f), 0.035f, 0.045f, 0.52f, Lit(new Color(0.22f, 0.34f, 0.16f)), null, 5);
        AddSphere(plant, "LeavesA", new Vector3(0.0f, 1.02f, 0.0f), 0.30f, Lit(leafA), 8, 4, new Vector3(1.0f, 0.85f, 1.0f));
        AddSphere(plant, "LeavesB", new Vector3(0.17f, 0.86f, 0.08f), 0.22f, Lit(leafB), 8, 4, new Vector3(1.0f, 0.8f, 1.0f));
        AddSphere(plant, "LeavesC", new Vector3(-0.16f, 0.88f, -0.06f), 0.21f, Lit(leafB), 8, 4, new Vector3(1.0f, 0.85f, 1.0f));
        AddColliderBox(plant, "Collider", new Vector3(0.0f, 0.26f, 0.0f), new Vector3(0.42f, 0.52f, 0.42f));
    }

    private HubCrtScreen CreateCrt(Node3D parent, string name, Vector3 position, Vector2 size, int pxWidth, int pxHeight, out SubViewport viewport, Vector3? rotationDegrees = null)
    {
        var view = new SubViewport
        {
            Name = name + "Viewport",
            Size = new Vector2I(pxWidth, pxHeight),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            GuiDisableInput = true,
            HandleInputLocally = false,
        };
        parent.AddChild(view);
        var screen = new HubCrtScreen { Name = name, Position = Vector2.Zero, Size = new Vector2(pxWidth, pxHeight) };
        view.AddChild(screen);
        // Экран объявляет свой элемент сам (HubCrtScreen.SurfaceKind): контент — full-bright
        // Color (яркость 1:1), а свечение вокруг — отдельный аддитивный слой.
        Material material = _materialTheme.Screen(screen.SurfaceKind, view.GetTexture());
        AddQuad(parent, name + "Screen", position, size, material, rotationDegrees);
        _crtViewports.Add(view);
        viewport = view;
        return screen;
    }

    private void SetCrtViewportsActive(bool active)
    {
        SubViewport.UpdateMode mode = active ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        for (int i = 0; i < _crtViewports.Count; i++)
        {
            _crtViewports[i].RenderTargetUpdateMode = mode;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Зал ожидания (центральная комната)
    // ---------------------------------------------------------------------------------------------

    private void BuildConcourse()
    {
        var hall = new Node3D { Name = "Concourse" };
        _world.AddChild(hall);
        _concourse = hall;

        const float h = 3.9f;
        Color wall = new(0.075f, 0.12f, 0.255f);
        Color wallDark = new(0.035f, 0.058f, 0.13f);
        Color trim = new(0.19f, 0.29f, 0.48f);
        Color accent = new(0.16f, 0.72f, 0.86f);

        BuildRoomFloorAndCeiling(
            hall, -6.0f, 6.0f, -7.0f, 5.0f, h,
            new Color(0.075f, 0.12f, 0.25f), new Color(0.095f, 0.15f, 0.30f), new Color(0.055f, 0.20f, 0.33f), 17,
            new Color(0.03f, 0.05f, 0.11f), new Color(0.07f, 0.11f, 0.22f), beamsAlongZ: false);

        // Свет: «планетный» из окна, две холодные потолочные лампы и тёплая заполняющая.
        _hallSun = AddSun(hall, "PlanetShine", new Vector3(0.16f, -0.40f, 0.90f), new Color(0.60f, 0.74f, 1.0f), 0.95f);
        AddOmni(hall, "HallLampA", new Vector3(-3.2f, 3.4f, -3.0f), new Color(0.78f, 0.89f, 1.0f), 2.2f, 10.0f);
        AddOmni(hall, "HallLampB", new Vector3(1.9f, 3.4f, -2.8f), new Color(0.78f, 0.89f, 1.0f), 2.3f, 10.0f);
        AddOmni(hall, "HallLampC", new Vector3(0.8f, 3.0f, 0.9f), new Color(1.0f, 0.80f, 0.58f), 1.3f, 8.5f);
        AddCeilingTubeLamp(hall, new Vector3(-3.2f, h - 0.16f, -3.2f), 0.0f, new Color(0.80f, 0.95f, 1.0f));
        AddCeilingTubeLamp(hall, new Vector3(1.9f, h - 0.16f, -3.0f), 0.0f, new Color(0.80f, 0.95f, 1.0f));
        AddCeilingTubeLamp(hall, new Vector3(0.8f, h - 0.16f, 0.9f), 0.0f, new Color(1.0f, 0.86f, 0.66f));

        // Стены с проёмами в коридоры.
        BuildConcourseBackWall(hall, wall, wallDark);
        BuildWallX(hall, "WallSouth", 5.0f, -6.0f, 6.0f, h, wall, trim, accent, new WallOpening(-5.3f, -3.3f, 2.5f), new WallOpening(3.4f, 5.6f, 2.5f));
        BuildWallZ(hall, "WallWest", -6.0f, -7.0f, 5.0f, h, wall, trim, accent, new WallOpening(-1.1f, 0.9f, 2.5f));
        BuildWallZ(hall, "WallEast", 6.0f, -7.0f, 5.0f, h, wall, trim, accent, new WallOpening(-2.1f, -0.1f, 2.5f));

        // Указатели направлений над проёмами (внутри зала, вплотную к стенам: толщина стены 0.30,
        // плита знака толще 0.05 — центр = плоскость стены ± 0.025).
        AddDoorwaySign(hall, "SignMission", new Vector3(-5.825f, 2.98f, -0.1f), 90.0f, "← КОНТРАКТЫ", ColAmber, 1.8f);
        AddDoorwaySign(hall, "SignGate", new Vector3(5.825f, 2.98f, -1.1f), -90.0f, "ШЛЮЗ 3 →", ColCyanBright, 1.8f);
        AddDoorwaySign(hall, "SignChapel", new Vector3(-4.3f, 2.98f, 4.825f), 180.0f, "ХРАМ", new Color(0.86f, 0.70f, 1.0f), 1.7f);
        AddDoorwaySign(hall, "SignBar", new Vector3(4.5f, 2.98f, 4.825f), 180.0f, "БУФЕТ", ColAmber, 1.7f);

        // Экстерьер за окном.
        BuildConcourseExterior(hall);

        // Подвесное CRT-табло рейсов.
        BuildHangingDepartureBoard(hall);

        // Плакаты и настенный терминал на простенке под окном.
        BuildConcoursePosters(hall, wall);
        // Терминал инопланетных СМИ «Галнет» на северной стене справа от окна.
        BuildMediaTerminal(hall);
        AddPoster(hall, "PosterEast", new Vector3(5.825f, 2.05f, 2.6f), -90.0f, 1.6f, 0.55f, new Color(0.04f, 0.075f, 0.18f), ColSteel, "ТИШИНА —", "ЭТО ТОЖЕ МОЛИТВА", ColCyanBright, ColAmber);
        AddPoster(hall, "PosterWest", new Vector3(-5.825f, 2.05f, 3.1f), 90.0f, 1.6f, 0.55f, new Color(0.035f, 0.085f, 0.15f), ColSteel, "НЕ ЗАБУДЬТЕ", "ЗАКРЫТЬ ЛЮК", ColAmber, ColCyanBright);

        // Терминал сохранения у южной стены (между проёмами в храм и буфет).
        BuildSaveTerminal(hall);

        // Научный пост: видимая стойка-терминал лабораторий (правее терминала сохранения).
        BuildScienceCounter(hall);

        // Стойка «ПРИЁМ ГРЕХОВ».
        BuildConfessionBooth(hall);

        // Скамьи и спящий пассажир.
        BuildBenchAndSleeper(hall);
        AddBench(hall, "BenchEast", new Vector3(5.32f, 0.0f, 2.6f), -90.0f, 1.7f);
        AddBench(hall, "BenchWest", new Vector3(-5.32f, 0.0f, 2.9f), 90.0f, 1.7f);

        // Служебный дрон.
        _drone = new Node3D { Name = "ServiceDrone", Position = DroneBase };
        hall.AddChild(_drone);
        AddSphere(_drone, "Body", Vector3.Zero, 0.16f, Lit(new Color(0.55f, 0.65f, 0.82f)), 10, 5);
        AddTorus(_drone, "Ring", Vector3.Zero, 0.19f, 0.27f, Lit(ColOrangeDeep), new Vector3(90.0f, 0.0f, 0.0f), 12, 5);
        AddSphere(_drone, "Eye", new Vector3(0.0f, -0.02f, 0.155f), 0.055f, Unshaded(ColCyanBright), 8, 4);
        AddCylinder(_drone, "Antenna", new Vector3(0.0f, 0.24f, 0.0f), 0.012f, 0.012f, 0.18f, Lit(ColSteelDark), null, 5);
        AddSphere(_drone, "Beacon", new Vector3(0.0f, 0.35f, 0.0f), 0.035f, Unshaded(ColRed), 6, 4);

        // Направляющие на полу: оранжевая к шлюзу, янтарная к канцелярии, фиолетовая к храму, тёплая к буфету.
        Vector3 gateEntry = new(5.7f, 0.0f, -1.1f);
        AddFloorGuide(hall, ConcourseStart, gateEntry, ColOrange, 0.72f, 0.085f, 0.34f, 0.45f, 0.25f);
        Vector3 dirGate = new Vector3(gateEntry.X - ConcourseStart.X, 0.0f, gateEntry.Z - ConcourseStart.Z).Normalized();
        AddFloorChevron(hall, new Vector3(5.15f, 0.0f, -1.18f), dirGate, ColAmber);
        AddFloorChevron(hall, new Vector3(5.5f, 0.0f, -1.12f), dirGate, ColAmber);
        AddFloorGuide(hall, new Vector3(-2.2f, 0.0f, -2.5f), new Vector3(-5.7f, 0.0f, -0.1f), ColAmber, 0.72f, 0.075f, 0.30f, 0.3f, 0.3f);
        AddFloorGuide(hall, new Vector3(-2.6f, 0.0f, -1.6f), new Vector3(-4.3f, 0.0f, 4.7f), new Color(0.74f, 0.55f, 0.95f), 0.76f, 0.075f, 0.30f, 0.5f, 0.3f);
        AddFloorGuide(hall, new Vector3(-0.6f, 0.0f, -1.4f), new Vector3(4.5f, 0.0f, 4.7f), new Color(0.95f, 0.55f, 0.25f), 0.76f, 0.075f, 0.30f, 0.5f, 0.3f);

        // Входная метка (лёгкий шеврон под стартом).
        AddFloorChevron(hall, new Vector3(ConcourseStart.X, 0.0f, ConcourseStart.Z + 0.55f), new Vector3(0.0f, 0.0f, -1.0f), new Color(0.24f, 0.82f, 0.95f));

        // Дополнительные ПК-терминалы вдоль стен зала (справка, банк, карта, диагностика,
        // реестр, вендинг, профиль). Корпуса в существующей геометрии, без новых сцен.
        BuildConcourseTerminals(hall);
    }

    private void BuildConcourseBackWall(Node3D hall, Color wall, Color wallDark)
    {
        const float backZ = -7.0f;
        const float thickness = 0.35f;
        const float windowLeft = -4.4f;
        const float windowRight = 3.0f;
        const float windowBottom = 0.75f;
        const float windowTop = 3.4f;
        float wallZ = backZ - (thickness * 0.5f);
        float midX = (windowLeft + windowRight) * 0.5f;
        float winWidth = windowRight - windowLeft;

        AddSolidBox(hall, "BackLeft", new Vector3((-6.0f + windowLeft) * 0.5f, 1.95f, wallZ), new Vector3(windowLeft + 6.0f, 3.9f, thickness), _materialTheme.Surface(HubSurfaceKind.WallPanel, wall));
        AddSolidBox(hall, "BackRight", new Vector3((windowRight + 6.0f) * 0.5f, 1.95f, wallZ), new Vector3(6.0f - windowRight, 3.9f, thickness), _materialTheme.Surface(HubSurfaceKind.WallPanel, wall));
        AddSolidBox(hall, "BackBottom", new Vector3(midX, windowBottom * 0.5f, wallZ), new Vector3(winWidth, windowBottom, thickness), Lit(new Color(0.06f, 0.10f, 0.21f)));
        AddSolidBox(hall, "BackTop", new Vector3(midX, windowTop + ((3.9f - windowTop) * 0.5f), wallZ), new Vector3(winWidth, 3.9f - windowTop, thickness), _materialTheme.Surface(HubSurfaceKind.WallPanel, wall));
        AddBox(hall, "BackBaseboard", new Vector3(midX, 0.13f, backZ + 0.03f), new Vector3(winWidth, 0.26f, 0.08f), Lit(wallDark));
        // Невидимый коллайдер стекла: сквозь окно нельзя выпрыгнуть.
        AddColliderBox(hall, "WindowGlassCollider", new Vector3(midX, (windowBottom + windowTop) * 0.5f, backZ - 0.1f), new Vector3(winWidth, windowTop - windowBottom, 0.12f));

        // Рама окна.
        const float fz = backZ + 0.06f;
        Color frameCol = new(0.18f, 0.28f, 0.47f);
        Color frameHi = new(0.28f, 0.41f, 0.63f);
        AddBox(hall, "WindowTop", new Vector3(midX, windowTop + 0.06f, fz), new Vector3(winWidth + 0.32f, 0.16f, 0.16f), Lit(frameCol));
        AddBox(hall, "WindowTopHi", new Vector3(midX, windowTop + 0.13f, fz + 0.06f), new Vector3(winWidth + 0.32f, 0.03f, 0.04f), Lit(frameHi));
        AddBox(hall, "WindowBottom", new Vector3(midX, windowBottom - 0.06f, fz), new Vector3(winWidth + 0.32f, 0.16f, 0.16f), Lit(frameCol));
        AddBox(hall, "WindowSill", new Vector3(midX, windowBottom - 0.16f, backZ + 0.20f), new Vector3(winWidth + 0.5f, 0.10f, 0.44f), Lit(frameHi));
        AddBox(hall, "WindowLeft", new Vector3(windowLeft - 0.06f, (windowBottom + windowTop) * 0.5f, fz), new Vector3(0.16f, windowTop - windowBottom + 0.2f, 0.16f), Lit(frameCol));
        AddBox(hall, "WindowRight", new Vector3(windowRight + 0.06f, (windowBottom + windowTop) * 0.5f, fz), new Vector3(0.16f, windowTop - windowBottom + 0.2f, 0.16f), Lit(frameCol));
        foreach (float mx in new[] { -1.5f, 0.72f })
        {
            AddBox(hall, "WindowMullion", new Vector3(mx, (windowBottom + windowTop) * 0.5f, fz), new Vector3(0.12f, windowTop - windowBottom, 0.13f), Lit(frameCol));
            AddBox(hall, "WindowMullionHi", new Vector3(mx - 0.045f, (windowBottom + windowTop) * 0.5f, fz + 0.055f), new Vector3(0.025f, windowTop - windowBottom, 0.03f), Lit(frameHi));
        }
    }

    private void BuildConcourseExterior(Node3D hall)
    {
        // Планета за окном: шейдерный вид создаётся в ApplyProceduralVisuals (нужен сид),
        // а низкополигональная сфера остаётся запасным вариантом, если шейдер недоступен.
        _planetMaterial = VertexColorUnshadedMaterial();
        _windowPlanet = MeshInstance3DForPlanet("WindowPlanet", WindowPlanetPosition, WindowPlanetRadius);
        // Якорь пресета Invisible: до готовности шейдерной планеты меш-заглушка не рисуется и не
        // отбрасывает тень; включится только как fallback (RebuildPlanetVisuals).
        _materialTheme.ApplyInvisible(_windowPlanet);
        hall.AddChild(_windowPlanet);

        // Далёкое колесо-станция за окном.
        _ringSilhouette = new Node3D { Name = "RingSilhouette", Position = new Vector3(-17.5f, 6.2f, -46.0f), RotationDegrees = new Vector3(72.0f, 24.0f, 10.0f) };
        hall.AddChild(_ringSilhouette);
        Color silhouette = new(0.10f, 0.15f, 0.30f);
        AddTorus(_ringSilhouette, "Ring", Vector3.Zero, 4.4f, 5.5f, Lit(silhouette), null, 20, 6);
        AddSphere(_ringSilhouette, "Hub", Vector3.Zero, 1.0f, Lit(new Color(0.14f, 0.21f, 0.38f)), 8, 4);
        for (int i = 0; i < 4; i++)
        {
            float a = (i * Mathf.Pi * 0.5f) + 0.4f;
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
            AddBox(_ringSilhouette, "RingLight", new Vector3(Mathf.Cos(a) * 4.95f, Mathf.Sin(a) * 4.95f, 0.35f), new Vector3(0.20f, 0.20f, 0.12f), Unshaded(col));
        }

        // Солнечная ферма.
        _solarArray = new Node3D { Name = "SolarArray", Position = new Vector3(-13.2f, 4.0f, -32.0f), RotationDegrees = new Vector3(12.0f, -22.0f, -16.0f) };
        hall.AddChild(_solarArray);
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

    private void BuildHangingDepartureBoard(Node3D hall)
    {
        var boardRoot = new Node3D { Name = "HangingBoard", Position = new Vector3(-1.6f, 2.62f, -3.3f) };
        hall.AddChild(boardRoot);
        AddCylinder(boardRoot, "RodLeft", new Vector3(-1.05f, 1.05f, -0.05f), 0.035f, 0.035f, 0.42f, Lit(ColSteelDark), null, 6);
        AddCylinder(boardRoot, "RodRight", new Vector3(1.05f, 1.05f, -0.05f), 0.035f, 0.035f, 0.42f, Lit(ColSteelDark), null, 6);
        AddBox(boardRoot, "Casing", new Vector3(0.0f, 0.0f, -0.08f), new Vector3(2.9f, 1.74f, 0.14f), Lit(new Color(0.09f, 0.14f, 0.27f)));
        AddBox(boardRoot, "CasingTop", new Vector3(0.0f, 0.875f, -0.03f), new Vector3(2.94f, 0.04f, 0.18f), Lit(ColSteelLight));
        AddBox(boardRoot, "CasingBottom", new Vector3(0.0f, -0.875f, -0.03f), new Vector3(2.94f, 0.04f, 0.18f), Lit(ColSteelDark));
        _crtDeparture = CreateCrt(boardRoot, "DepartureCrt", new Vector3(0.0f, 0.0f, 0.005f), new Vector2(2.64f, 1.485f), 320, 180, out _);
        _boardRecLight = AddBox(boardRoot, "RecLight", new Vector3(1.3f, 0.81f, 0.0f), new Vector3(0.07f, 0.07f, 0.04f), _materialTheme.Surface(HubSurfaceKind.CrtGlow, ColRed));
        // Коллайдер по корпусу подвесного табло (низ на 1.73 м): пешком под ним проходят,
        // в прыжке головой упираешься в реальный видимый корпус, а не в невидимую стену.
        AddColliderBox(boardRoot, "BoardCollider", new Vector3(0.0f, 0.0f, -0.06f), new Vector3(2.94f, 1.78f, 0.20f));
    }

    private void BuildConcoursePosters(Node3D hall, Color wallDark)
    {
        // Внутренняя плоскость северной стены зала — z = -7.0; плита плаката толщиной 0.05
        // прижата к стене центром на +0.025.
        const float pz = -7.0f + 0.025f;
        const float py = 0.42f;

        // Плакат 1: «БЭКАП ДУШИ СДЕЛАН» с пиксельным трёхперекладистым крестом.
        AddBox(hall, "Poster1", new Vector3(-1.9f, py, pz), new Vector3(1.30f, 0.56f, 0.05f), Lit(new Color(0.04f, 0.075f, 0.18f)));
        AddBox(hall, "Poster1FrameTop", new Vector3(-1.9f, py + 0.285f, pz + 0.03f), new Vector3(1.30f, 0.03f, 0.025f), Lit(ColSteel));
        AddBox(hall, "Poster1FrameBottom", new Vector3(-1.9f, py - 0.285f, pz + 0.03f), new Vector3(1.30f, 0.03f, 0.025f), Lit(ColSteel));
        AddBox(hall, "CrossV", new Vector3(-2.38f, py, pz + 0.035f), new Vector3(0.05f, 0.34f, 0.02f), Unshaded(ColAmber));
        AddBox(hall, "CrossH1", new Vector3(-2.38f, py + 0.08f, pz + 0.04f), new Vector3(0.20f, 0.05f, 0.02f), Unshaded(ColAmber));
        AddBox(hall, "CrossH2", new Vector3(-2.39f, py - 0.03f, pz + 0.04f), new Vector3(0.15f, 0.05f, 0.02f), Unshaded(ColAmber));
        AddBox(hall, "CrossH3", new Vector3(-2.40f, py - 0.10f, pz + 0.04f), new Vector3(0.11f, 0.045f, 0.02f), Unshaded(ColOrangeDeep));
        AddLabel(hall, "Poster1Line1", new Vector3(-2.14f, py + 0.07f, pz + 0.045f), "БЭКАП ДУШИ", 36, 0.0026f, ColCyanBright, HorizontalAlignment.Left);
        AddLabel(hall, "Poster1Line2", new Vector3(-2.14f, py - 0.09f, pz + 0.045f), "СДЕЛАН", 36, 0.0026f, ColAmber, HorizontalAlignment.Left);

        // Плакат 2: «КАЛИБРОВКА ДУШИ 10:00».
        AddBox(hall, "Poster2", new Vector3(-0.55f, py, pz), new Vector3(1.28f, 0.56f, 0.05f), Lit(new Color(0.035f, 0.085f, 0.15f)));
        AddBox(hall, "Poster2FrameTop", new Vector3(-0.55f, py + 0.285f, pz + 0.03f), new Vector3(1.28f, 0.03f, 0.025f), Lit(ColSteel));
        AddBox(hall, "Poster2FrameBottom", new Vector3(-0.55f, py - 0.285f, pz + 0.03f), new Vector3(1.28f, 0.03f, 0.025f), Lit(ColSteel));
        AddLabel(hall, "Poster2Line1", new Vector3(-1.1f, py + 0.07f, pz + 0.045f), "КАЛИБРОВКА", 36, 0.0026f, new Color(0.42f, 0.95f, 0.52f), HorizontalAlignment.Left);
        AddLabel(hall, "Poster2Line2", new Vector3(-1.1f, py - 0.09f, pz + 0.045f), "ДУШИ 10:00", 36, 0.0026f, ColCyanBright, HorizontalAlignment.Left);

        // Настенный терминал с индикаторами справа от окна.
        AddBox(hall, "TerminalBox", new Vector3(2.66f, py, pz), new Vector3(0.58f, 0.56f, 0.08f), Lit(ColSteelDark));
        AddBox(hall, "TerminalScreen", new Vector3(2.66f, py + 0.10f, pz + 0.05f), new Vector3(0.42f, 0.20f, 0.02f), Unshaded(new Color(0.02f, 0.08f, 0.06f)));
        AddBox(hall, "TerminalLedA", new Vector3(2.56f, py - 0.16f, pz + 0.05f), new Vector3(0.10f, 0.05f, 0.02f), Unshaded(new Color(0.49f, 0.99f, 0.0f)));
        AddBox(hall, "TerminalLedB", new Vector3(2.75f, py - 0.16f, pz + 0.05f), new Vector3(0.18f, 0.05f, 0.02f), Unshaded(new Color(0.42f, 0.95f, 0.52f)));

        // Табличка департации на левом простенке: плита вплотную к стене + надпись перед плитой.
        AddBox(hall, "StationWallPlateBack", new Vector3(-5.2f, 2.15f, pz), new Vector3(1.36f, 0.52f, 0.05f), Lit(new Color(0.035f, 0.06f, 0.14f)));
        AddBox(hall, "StationWallPlateFrameTop", new Vector3(-5.2f, 2.43f, pz + 0.035f), new Vector3(1.40f, 0.035f, 0.03f), Lit(ColSteel));
        AddBox(hall, "StationWallPlateFrameBottom", new Vector3(-5.2f, 1.87f, pz + 0.035f), new Vector3(1.40f, 0.035f, 0.03f), Lit(ColSteel));
        AddLabel(hall, "StationWallPlate", new Vector3(-5.2f, 2.15f, pz + 0.04f), "ДЕПАРТАЦИЯ\nДАЛЬНИХ РЕЙСОВ", 34, 0.003f, new Color(0.55f, 0.72f, 0.92f), HorizontalAlignment.Center);
        _ = wallDark;
    }

    private void BuildMediaTerminal(Node3D hall)
    {
        // Северная стена зала: плоскость z = −7.0, корпус толщиной 0.12 прижат к ней,
        // экран на 3 см впереди корпуса. Экран смотрит в зал (+Z), как настенный терминал рядом.
        var root = new Node3D { Name = "MediaTerminal", Position = new Vector3(4.55f, 1.55f, -6.94f) };
        hall.AddChild(root);
        AddBox(root, "Casing", new Vector3(0.0f, 0.0f, -0.04f), new Vector3(1.42f, 0.86f, 0.12f), Lit(new Color(0.10f, 0.10f, 0.17f)));
        AddBox(root, "CasingTop", new Vector3(0.0f, 0.455f, -0.01f), new Vector3(1.46f, 0.05f, 0.16f), Lit(ColSteelLight));
        AddBox(root, "CasingBottom", new Vector3(0.0f, -0.455f, -0.01f), new Vector3(1.46f, 0.05f, 0.16f), Lit(ColSteelDark));
        AddBox(root, "Keyboard", new Vector3(0.0f, -0.55f, 0.06f), new Vector3(0.86f, 0.06f, 0.26f), Lit(ColSteelDark));
        AddBox(root, "KeyboardLed", new Vector3(0.34f, -0.55f, 0.20f), new Vector3(0.10f, 0.03f, 0.02f), Unshaded(ColCyanBright));
        AddLabel(root, "MediaLabel", new Vector3(0.0f, 0.62f, 0.05f), "ГАЛНЕТ", 46, 0.0034f, ColCyanBright, HorizontalAlignment.Center, 0.0f);
        _crtMedia = CreateCrt(root, "MediaCrt", new Vector3(0.0f, 0.0f, 0.03f), new Vector2(1.28f, 0.72f), 320, 180, out _);
        _crtMedia.ConfigureMedia(Array.Empty<string>(), "E — ОТКРЫТЬ ЧИТАЛКУ ИНОПЛАНЕТНЫХ СМИ");
    }

    /// <summary>
    /// Задаёт заголовки на CRT-табло терминала инопланетных СМИ в зале (до четырёх строк).
    /// Вызывается UI-контроллером хаба после публикации станционных новостей в ленту СМИ.
    /// </summary>
    /// <param name="headlines">Заголовки ленты; пустой список оставляет табло в режиме ожидания.</param>
    public void SetMediaHeadlines(IReadOnlyList<string>? headlines)
    {
        if (_crtMedia is null)
        {
            return;
        }

        string[] lines;
        if (headlines is null || headlines.Count == 0)
        {
            lines = Array.Empty<string>();
        }
        else
        {
            int count = Math.Min(headlines.Count, MediaCrtLineCount);
            lines = new string[count];
            for (int i = 0; i < count; i++)
            {
                lines[i] = headlines[i] ?? string.Empty;
            }
        }

        _crtMedia.ConfigureMedia(lines, "E — ОТКРЫТЬ ЧИТАЛКУ ИНОПЛАНЕТНЫХ СМИ");
    }

    private void BuildConfessionBooth(Node3D hall)
    {
        var kiosk = new Node3D { Name = "ConfessionKiosk", Position = BoothPosition };
        hall.AddChild(kiosk);
        AddBox(kiosk, "CounterBase", new Vector3(0.0f, 0.48f, 0.0f), new Vector3(1.8f, 0.95f, 0.66f), Lit(ColSteelDark));
        AddBox(kiosk, "CounterTop", new Vector3(0.0f, 0.99f, 0.0f), new Vector3(1.96f, 0.08f, 0.80f), Lit(ColSteel));
        AddBox(kiosk, "CounterTopHi", new Vector3(0.0f, 1.035f, 0.0f), new Vector3(1.96f, 0.02f, 0.80f), Lit(ColSteelLight));
        AddBox(kiosk, "CounterFront", new Vector3(0.0f, 0.56f, 0.34f), new Vector3(1.56f, 0.50f, 0.04f), Lit(new Color(0.05f, 0.09f, 0.20f)));
        AddLabel(kiosk, "KioskLabel", new Vector3(0.0f, 0.56f, 0.37f), "ПРИЁМ ГРЕХОВ", 54, 0.0036f, ColAmber, HorizontalAlignment.Center, 300.0f);
        AddColliderBox(kiosk, "KioskCollider", new Vector3(0.0f, 0.53f, 0.0f), new Vector3(1.96f, 1.06f, 0.80f));
        // Подиум за стойкой: монах виден поверх стойки.
        AddBox(kiosk, "MonkPlatform", new Vector3(0.0f, 0.16f, -0.62f), new Vector3(1.9f, 0.32f, 0.60f), Lit(new Color(0.05f, 0.08f, 0.17f)));

        AddBox(kiosk, "LedgerCover", new Vector3(0.16f, 1.055f, 0.02f), new Vector3(0.42f, 0.04f, 0.30f), Lit(new Color(0.35f, 0.12f, 0.12f)));
        AddBox(kiosk, "LedgerPages", new Vector3(0.16f, 1.075f, 0.02f), new Vector3(0.36f, 0.04f, 0.26f), Lit(new Color(0.92f, 0.88f, 0.74f)));
        AddCylinder(kiosk, "Candle", new Vector3(-0.62f, 1.13f, 0.10f), 0.035f, 0.035f, 0.18f, Lit(new Color(0.92f, 0.88f, 0.78f)), null, 6);
        _kioskFlame = AddSphere(kiosk, "CandleFlame", new Vector3(-0.62f, 1.27f, 0.10f), 0.055f, Unshaded(ColAmber), 6, 4, new Vector3(1.0f, 1.5f, 1.0f));
        _flames.Add(_kioskFlame);
        AddOmni(kiosk, "CandleLight", new Vector3(-0.62f, 1.32f, 0.28f), new Color(1.0f, 0.62f, 0.28f), 0.55f, 2.2f);
    }

    private void BuildBenchAndSleeper(Node3D hall)
    {
        var bench = new Node3D { Name = "Bench", Position = new Vector3(0.4f, 0.0f, -6.2f) };
        hall.AddChild(bench);
        AddBox(bench, "Seat", new Vector3(0.0f, 0.46f, 0.0f), new Vector3(1.6f, 0.10f, 0.50f), Lit(ColSteel));
        AddBox(bench, "SeatTop", new Vector3(0.0f, 0.515f, 0.0f), new Vector3(1.6f, 0.02f, 0.50f), Lit(ColSteelLight));
        AddBox(bench, "Backrest", new Vector3(0.0f, 0.76f, -0.24f), new Vector3(1.6f, 0.46f, 0.09f), Lit(new Color(0.22f, 0.33f, 0.54f)));
        AddBox(bench, "BackrestTop", new Vector3(0.0f, 0.995f, -0.24f), new Vector3(1.64f, 0.04f, 0.11f), Lit(ColSteelLight));
        foreach (float lx in new[] { -0.68f, 0.68f })
        {
            AddBox(bench, "Leg", new Vector3(lx, 0.21f, 0.0f), new Vector3(0.09f, 0.42f, 0.44f), Lit(ColSteelDark));
        }

        AddColliderBox(bench, "BenchCollider", new Vector3(0.0f, 0.52f, -0.04f), new Vector3(1.64f, 1.04f, 0.58f));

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

        _sleepZLabel = AddLabel(hall, "SleeperZ", SleeperZBase, "Z", 52, 0.0036f, ColCyanBright, HorizontalAlignment.Center, 0.0f);
    }

    // ---------------------------------------------------------------------------------------------
    // Коридоры
    // ---------------------------------------------------------------------------------------------

    private void BuildCorridorShell(
        string name,
        float x0,
        float x1,
        float z0,
        float z1,
        float height,
        Color wallColor,
        Color trimColor,
        Color accentColor,
        Color tileA,
        Color tileB,
        Color lampGlow,
        Color lightColor,
        bool alongX,
        int salt,
        WallOpening[]? wallAOpenings = null,
        WallOpening[]? wallBOpenings = null)
    {
        var group = new Node3D { Name = name };
        _world.AddChild(group);
        BuildRoomFloorAndCeiling(group, x0, x1, z0, z1, height, tileA, tileB, accentColor, salt, new Color(0.03f, 0.045f, 0.10f), new Color(0.07f, 0.10f, 0.20f), beamsAlongZ: !alongX);

        float cx = (x0 + x1) * 0.5f;
        float cz = (z0 + z1) * 0.5f;
        if (alongX)
        {
            BuildWallX(group, name + "_WallA", z0, x0, x1, height, wallColor, trimColor, accentColor, wallAOpenings ?? Array.Empty<WallOpening>());
            BuildWallX(group, name + "_WallB", z1, x0, x1, height, wallColor, trimColor, accentColor, wallBOpenings ?? Array.Empty<WallOpening>());
            AddBox(group, "PipeA", new Vector3(cx, height - 0.22f, z0 + 0.14f), new Vector3(x1 - x0, 0.09f, 0.09f), Lit(ColSteel));
            AddBox(group, "PipeB", new Vector3(cx, height - 0.22f, z1 - 0.14f), new Vector3(x1 - x0, 0.09f, 0.09f), Lit(ColSteelDark));
            AddCeilingTubeLamp(group, new Vector3(cx, height - 0.16f, cz), 90.0f, lampGlow, Mathf.Min(1.8f, (x1 - x0) - 1.0f));
            // Портал у входа.
            foreach (float px in new[] { x0 + 0.10f, x1 - 0.10f })
            {
                AddBox(group, "PortalPost", new Vector3(px, 1.22f, z0 + 0.08f), new Vector3(0.16f, 2.44f, 0.14f), Lit(ColSteel));
                AddBox(group, "PortalPost", new Vector3(px, 1.22f, z1 - 0.08f), new Vector3(0.16f, 2.44f, 0.14f), Lit(ColSteel));
                AddBox(group, "PortalTop", new Vector3(px, 2.47f, cz), new Vector3(0.16f, 0.10f, z1 - z0), Lit(ColSteelDark));
            }
        }
        else
        {
            BuildWallZ(group, name + "_WallA", x0, z0, z1, height, wallColor, trimColor, accentColor, wallAOpenings ?? Array.Empty<WallOpening>());
            BuildWallZ(group, name + "_WallB", x1, z0, z1, height, wallColor, trimColor, accentColor, wallBOpenings ?? Array.Empty<WallOpening>());
            AddBox(group, "PipeA", new Vector3(x0 + 0.14f, height - 0.22f, cz), new Vector3(0.09f, 0.09f, z1 - z0), Lit(ColSteel));
            AddBox(group, "PipeB", new Vector3(x1 - 0.14f, height - 0.22f, cz), new Vector3(0.09f, 0.09f, z1 - z0), Lit(ColSteelDark));
            AddCeilingTubeLamp(group, new Vector3(cx, height - 0.16f, cz), 0.0f, lampGlow, Mathf.Min(1.8f, (z1 - z0) - 1.0f));
            foreach (float pz in new[] { z0 + 0.10f, z1 - 0.10f })
            {
                AddBox(group, "PortalPost", new Vector3(x0 + 0.08f, 1.22f, pz), new Vector3(0.14f, 2.44f, 0.16f), Lit(ColSteel));
                AddBox(group, "PortalPost", new Vector3(x1 - 0.08f, 1.22f, pz), new Vector3(0.14f, 2.44f, 0.16f), Lit(ColSteel));
                AddBox(group, "PortalTop", new Vector3(cx, 2.47f, pz), new Vector3(x1 - x0, 0.10f, 0.16f), Lit(ColSteelDark));
            }
        }

        AddOmni(group, "CorridorLight", new Vector3(cx, height - 0.45f, cz), lightColor, 1.5f, 6.5f);
    }

    private void BuildCorridorWest()
    {
        BuildCorridorShell(
            "CorridorWest", -9.5f, -6.0f, -1.1f, 0.9f, 2.7f,
            new Color(0.07f, 0.11f, 0.23f), ColSteel, new Color(0.16f, 0.72f, 0.86f),
            new Color(0.07f, 0.11f, 0.22f), new Color(0.09f, 0.14f, 0.27f),
            new Color(0.80f, 0.95f, 1.0f), new Color(0.78f, 0.89f, 1.0f), alongX: true, salt: 31,
            wallAOpenings: new[] { new WallOpening(-9.1f, -7.9f, MegaHubDoorTop) },
            wallBOpenings: new[] { new WallOpening(-9.1f, -7.9f, MegaHubDoorTop) });
        AddPoster(_world.GetNode<Node3D>("CorridorWest"), "CorridorPoster", new Vector3(-7.0f, 1.6f, 0.725f), 180.0f, 1.2f, 0.42f, new Color(0.04f, 0.07f, 0.16f), ColSteel, "КОНТРАКТЫ ЖДУТ", "ВАС. ДАЖЕ НОЧЬЮ.", ColAmber, ColCyanBright);
        AddFloorGuide(_world.GetNode<Node3D>("CorridorWest"), new Vector3(-6.05f, 0.0f, -0.1f), new Vector3(-9.45f, 0.0f, -0.1f), ColAmber, 0.7f, 0.075f, 0.30f, 0.2f, 0.2f);
    }

    private void BuildCorridorChapel()
    {
        BuildCorridorShell(
            "CorridorChapel", -5.3f, -3.3f, 5.0f, 8.2f, 2.6f,
            new Color(0.10f, 0.075f, 0.17f), new Color(0.42f, 0.30f, 0.22f), new Color(0.62f, 0.42f, 0.86f),
            new Color(0.085f, 0.07f, 0.14f), new Color(0.105f, 0.085f, 0.165f),
            new Color(0.95f, 0.78f, 0.55f), new Color(0.90f, 0.72f, 0.58f), alongX: false, salt: 37,
            wallAOpenings: new[] { new WallOpening(5.5f, 6.7f, MegaHubDoorTop) },
            wallBOpenings: new[] { new WallOpening(5.5f, 6.7f, MegaHubDoorTop) });
        Node3D group = _world.GetNode<Node3D>("CorridorChapel");
        AddPoster(group, "CorridorPoster", new Vector3(-3.475f, 1.55f, 7.4f), -90.0f, 1.25f, 0.44f, new Color(0.07f, 0.04f, 0.12f), new Color(0.42f, 0.30f, 0.22f), "ИСПОВЕДЬ — ЭТО", "УДАЛЕНИЕ ЛОГОВ", new Color(0.86f, 0.70f, 1.0f), ColAmber);
        AddFloorGuide(group, new Vector3(-4.3f, 0.0f, 5.1f), new Vector3(-4.3f, 0.0f, 8.1f), new Color(0.74f, 0.55f, 0.95f), 0.72f, 0.075f, 0.30f, 0.2f, 0.2f);
    }

    private void BuildCorridorBar()
    {
        BuildCorridorShell(
            "CorridorBar", 3.4f, 5.6f, 5.0f, 8.0f, 2.7f,
            new Color(0.18f, 0.10f, 0.09f), new Color(0.46f, 0.30f, 0.20f), new Color(0.90f, 0.58f, 0.26f),
            new Color(0.115f, 0.085f, 0.075f), new Color(0.14f, 0.10f, 0.085f),
            new Color(1.0f, 0.84f, 0.60f), new Color(1.0f, 0.76f, 0.52f), alongX: false, salt: 41,
            wallAOpenings: new[] { new WallOpening(5.5f, 6.7f, MegaHubDoorTop) },
            wallBOpenings: new[] { new WallOpening(5.5f, 6.7f, MegaHubDoorTop) });
        Node3D group = _world.GetNode<Node3D>("CorridorBar");
        AddPoster(group, "CorridorPoster", new Vector3(3.575f, 1.55f, 7.35f), 90.0f, 1.25f, 0.44f, new Color(0.14f, 0.07f, 0.06f), new Color(0.46f, 0.30f, 0.20f), "БОРЩ «ОРБИТА»", "СЕГОДНЯ ЕСТЬ", ColAmber, new Color(0.95f, 0.80f, 0.55f));
        AddFloorGuide(group, new Vector3(4.5f, 0.0f, 5.1f), new Vector3(4.5f, 0.0f, 7.9f), new Color(0.95f, 0.55f, 0.25f), 0.72f, 0.075f, 0.30f, 0.2f, 0.2f);
    }

    private void BuildCorridorEast()
    {
        BuildCorridorShell(
            "CorridorEast", 6.0f, 9.0f, -2.1f, -0.1f, 2.8f,
            new Color(0.08f, 0.115f, 0.21f), ColSteel, new Color(0.20f, 0.78f, 0.90f),
            new Color(0.075f, 0.105f, 0.19f), new Color(0.095f, 0.135f, 0.235f),
            new Color(0.78f, 0.95f, 1.0f), new Color(0.76f, 0.88f, 1.0f), alongX: true, salt: 43,
            wallAOpenings: new[] { new WallOpening(7.15f, 8.35f, MegaHubDoorTop) },
            wallBOpenings: new[] { new WallOpening(7.15f, 8.35f, MegaHubDoorTop) });
        Node3D group = _world.GetNode<Node3D>("CorridorEast");
        AddPoster(group, "CorridorPoster", new Vector3(6.55f, 1.65f, -1.925f), 0.0f, 0.9f, 0.42f, new Color(0.035f, 0.065f, 0.14f), ColSteel, "ШЛЮЗ 3 · ПОСАДКА", "ПО РАСПИСАНИЮ", ColCyanBright, ColAmber);
        AddFloorGuide(group, new Vector3(6.05f, 0.0f, -1.1f), new Vector3(8.95f, -0.0f, -1.1f), ColOrange, 0.7f, 0.08f, 0.32f, 0.2f, 0.2f);
        AddBox(group, "HazardStripeA", new Vector3(7.5f, 0.013f, -1.95f), new Vector3(2.6f, 0.02f, 0.10f), Unshaded(ColOrange));
        AddBox(group, "HazardStripeB", new Vector3(7.5f, 0.013f, -0.25f), new Vector3(2.6f, 0.02f, 0.10f), Unshaded(ColOrange));
    }

    private void BuildCorridorCrew()
    {
        BuildCorridorShell(
            "CorridorCrew", 12.0f, 14.0f, 2.6f, 5.6f, 2.6f,
            new Color(0.065f, 0.135f, 0.15f), new Color(0.22f, 0.42f, 0.44f), new Color(0.23f, 0.78f, 0.62f),
            new Color(0.07f, 0.105f, 0.115f), new Color(0.085f, 0.125f, 0.135f),
            new Color(0.76f, 0.98f, 0.90f), new Color(0.72f, 0.94f, 0.86f), alongX: false, salt: 47,
            wallAOpenings: new[] { new WallOpening(3.0f, 4.2f, MegaHubDoorTop) },
            wallBOpenings: new[] { new WallOpening(3.0f, 4.2f, MegaHubDoorTop) });
        Node3D group = _world.GetNode<Node3D>("CorridorCrew");
        AddPoster(group, "CorridorPoster", new Vector3(13.825f, 1.55f, 4.95f), -90.0f, 0.9f, 0.44f, new Color(0.035f, 0.085f, 0.085f), new Color(0.22f, 0.42f, 0.44f), "КУБРИК ЭКИПАЖА", "ЗАПРАВКА · СКЛАД", new Color(0.70f, 0.95f, 0.85f), ColAmber);
        AddFloorGuide(group, new Vector3(13.0f, 0.0f, 2.7f), new Vector3(13.0f, 0.0f, 5.5f), new Color(0.35f, 0.85f, 0.62f), 0.72f, 0.075f, 0.30f, 0.2f, 0.2f);
    }

    // ---------------------------------------------------------------------------------------------
    // NPC-фигуры («колобки») и интерактивные точки
    // ---------------------------------------------------------------------------------------------

    private CrewRig BuildCrewRig(int lookIndex, string name, Node3D parent, string style = "crew")
    {
        CrewLook look = CrewLooks[Mathf.Clamp(lookIndex, 0, CrewLooks.Length - 1)];
        var rig = new CrewRig { Index = lookIndex };
        var root = new Node3D { Name = name };
        parent.AddChild(root);
        rig.Root = root;

        var torso = new Node3D { Name = "Torso" };
        root.AddChild(torso);
        rig.Torso = torso;

        Color boot = new(0.09f, 0.12f, 0.22f);
        Color glove = new(0.90f, 0.86f, 0.74f);
        Color visor = new(0.03f, 0.065f, 0.16f);

        AddSphere(torso, "Body", new Vector3(0.0f, 0.64f, 0.0f), 0.34f, Lit(look.Suit), 12, 6);
        AddTorus(torso, "Belt", new Vector3(0.0f, 0.42f, 0.0f), 0.30f, 0.355f, Lit(look.SuitDark), null, 12, 5);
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

        switch (style)
        {
            case "clerk":
                // Белый воротничок, галстук и очки клерка.
                AddBox(torso, "Collar", new Vector3(0.0f, 0.56f, 0.30f), new Vector3(0.26f, 0.07f, 0.06f), Lit(new Color(0.92f, 0.94f, 0.96f)));
                AddBox(torso, "Tie", new Vector3(0.0f, 0.46f, 0.335f), new Vector3(0.07f, 0.20f, 0.03f), Lit(new Color(0.70f, 0.14f, 0.14f)), new Vector3(-14.0f, 0.0f, 0.0f));
                AddBox(torso, "GlassesL", new Vector3(-0.085f, 0.71f, 0.34f), new Vector3(0.11f, 0.08f, 0.02f), Unshaded(new Color(0.08f, 0.10f, 0.16f)));
                AddBox(torso, "GlassesR", new Vector3(0.085f, 0.71f, 0.34f), new Vector3(0.11f, 0.08f, 0.02f), Unshaded(new Color(0.08f, 0.10f, 0.16f)));
                AddBox(torso, "GlassesBridge", new Vector3(0.0f, 0.72f, 0.345f), new Vector3(0.06f, 0.02f, 0.02f), Unshaded(ColSteelLight));
                break;
            case "bartender":
                // Фартук, бабочка и усы.
                AddBox(torso, "Apron", new Vector3(0.0f, 0.44f, 0.30f), new Vector3(0.44f, 0.50f, 0.07f), Lit(new Color(0.86f, 0.84f, 0.78f)));
                AddBox(torso, "BowL", new Vector3(-0.05f, 0.56f, 0.335f), new Vector3(0.08f, 0.05f, 0.03f), Lit(new Color(0.55f, 0.12f, 0.12f)));
                AddBox(torso, "BowR", new Vector3(0.05f, 0.56f, 0.335f), new Vector3(0.08f, 0.05f, 0.03f), Lit(new Color(0.55f, 0.12f, 0.12f)));
                AddBox(torso, "Mustache", new Vector3(0.0f, 0.58f, 0.345f), new Vector3(0.20f, 0.045f, 0.03f), Lit(new Color(0.22f, 0.16f, 0.12f)));
                break;
            case "engineer":
                // Жёлтая каска и ремень с инструментами.
                AddSphere(torso, "HardHat", new Vector3(0.0f, 0.93f, 0.0f), 0.27f, Lit(new Color(1.0f, 0.80f, 0.22f)), 10, 5, new Vector3(1.0f, 0.62f, 1.0f));
                AddCylinder(torso, "HardHatBrim", new Vector3(0.0f, 0.86f, 0.05f), 0.33f, 0.33f, 0.04f, Lit(new Color(0.95f, 0.74f, 0.18f)), null, 10);
                AddBox(torso, "BeltWrench", new Vector3(0.27f, 0.44f, 0.16f), new Vector3(0.06f, 0.26f, 0.07f), Unshaded(ColSteelLight), new Vector3(0.0f, 0.0f, 12.0f));
                break;
            case "passenger":
                // Оранжевый шарф путешественника.
                AddTorus(torso, "Scarf", new Vector3(0.0f, 0.90f, 0.02f), 0.20f, 0.30f, Lit(ColOrange), new Vector3(8.0f, 0.0f, 0.0f), 10, 5);
                AddBox(torso, "ScarfTail", new Vector3(0.18f, 0.74f, 0.30f), new Vector3(0.10f, 0.28f, 0.05f), Lit(ColOrangeDeep), new Vector3(0.0f, 0.0f, -14.0f));
                break;
        }

        return rig;
    }

    private CrewRig BuildMonkRig(string name, Node3D parent, Color robe, Color hood, Color trim, bool withMiter, float phaseOffset)
    {
        var rig = new CrewRig { Index = (int)(phaseOffset * 10.0f) };
        var root = new Node3D { Name = name };
        parent.AddChild(root);
        rig.Root = root;

        var torso = new Node3D { Name = "Torso" };
        root.AddChild(torso);
        rig.Torso = torso;

        AddSphere(torso, "Robe", new Vector3(0.0f, 0.62f, 0.0f), 0.37f, Lit(robe), 12, 6, new Vector3(1.0f, 1.02f, 1.0f));
        AddSphere(torso, "Hood", new Vector3(0.0f, 0.84f, -0.05f), 0.36f, Lit(hood), 12, 6, new Vector3(1.0f, 0.84f, 1.0f));
        if (withMiter)
        {
            // Золотая митра настоятеля.
            AddCylinder(torso, "Miter", new Vector3(0.0f, 1.10f, 0.0f), 0.10f, 0.20f, 0.34f, Lit(new Color(0.86f, 0.66f, 0.20f), 0.25f), null, 4);
            AddBox(torso, "MiterCrossV", new Vector3(0.0f, 1.12f, 0.17f), new Vector3(0.045f, 0.20f, 0.03f), Unshaded(ColAmber));
            AddBox(torso, "MiterCrossH", new Vector3(0.0f, 1.14f, 0.175f), new Vector3(0.13f, 0.04f, 0.03f), Unshaded(ColAmber));
        }

        AddSphere(torso, "Face", new Vector3(0.0f, 0.80f, 0.20f), 0.20f, Lit(new Color(0.90f, 0.72f, 0.56f)), 10, 5, new Vector3(1.0f, 1.0f, 0.62f));
        AddSphere(torso, "Beard", new Vector3(0.0f, 0.64f, 0.25f), 0.20f, Lit(new Color(0.88f, 0.92f, 0.97f)), 10, 5, new Vector3(1.02f, 1.12f, 0.55f));
        AddBox(torso, "EyeL", new Vector3(-0.075f, 0.84f, 0.322f), new Vector3(0.055f, 0.028f, 0.02f), Unshaded(new Color(0.12f, 0.09f, 0.10f)));
        AddBox(torso, "EyeR", new Vector3(0.075f, 0.84f, 0.322f), new Vector3(0.055f, 0.028f, 0.02f), Unshaded(new Color(0.12f, 0.09f, 0.10f)));
        AddBox(torso, "GoldTrim", new Vector3(0.0f, 0.50f, 0.26f), new Vector3(0.46f, 0.055f, 0.10f), Unshaded(trim), new Vector3(-12.0f, 0.0f, 0.0f));

        // Нагрудный крест-эмблема (используется как «огонёк» антенны в idle-анимации).
        rig.AntennaLight = AddBox(torso, "ChestCrossV", new Vector3(0.0f, 0.84f, 0.345f), new Vector3(0.045f, 0.17f, 0.03f), Unshaded(trim));
        AddBox(torso, "ChestCrossH", new Vector3(0.0f, 0.87f, 0.35f), new Vector3(0.13f, 0.045f, 0.03f), Unshaded(trim));

        rig.ArmL = new Node3D { Name = "ArmL", Position = new Vector3(-0.36f, 0.72f, 0.0f) };
        torso.AddChild(rig.ArmL);
        AddCapsule(rig.ArmL, "SleeveL", new Vector3(0.0f, -0.15f, 0.0f), 0.085f, 0.38f, Lit(robe));
        AddSphere(rig.ArmL, "HandL", new Vector3(0.0f, -0.35f, 0.0f), 0.075f, Lit(new Color(0.90f, 0.72f, 0.56f)), 8, 4);

        rig.ArmR = new Node3D { Name = "ArmR", Position = new Vector3(0.36f, 0.72f, 0.0f) };
        torso.AddChild(rig.ArmR);
        AddCapsule(rig.ArmR, "SleeveR", new Vector3(0.0f, -0.15f, 0.0f), 0.085f, 0.38f, Lit(robe));
        AddSphere(rig.ArmR, "HandR", new Vector3(0.0f, -0.35f, 0.0f), 0.075f, Lit(new Color(0.90f, 0.72f, 0.56f)), 8, 4);

        rig.LegL = new Node3D { Name = "LegL", Position = new Vector3(-0.14f, 0.30f, 0.0f) };
        torso.AddChild(rig.LegL);
        AddCapsule(rig.LegL, "LegMesh", new Vector3(0.0f, -0.13f, 0.0f), 0.085f, 0.30f, Lit(hood));
        AddBox(rig.LegL, "Boot", new Vector3(0.0f, -0.27f, 0.05f), new Vector3(0.18f, 0.09f, 0.26f), Lit(new Color(0.09f, 0.08f, 0.10f)));

        rig.LegR = new Node3D { Name = "LegR", Position = new Vector3(0.14f, 0.30f, 0.0f) };
        torso.AddChild(rig.LegR);
        AddCapsule(rig.LegR, "LegMesh", new Vector3(0.0f, -0.13f, 0.0f), 0.085f, 0.30f, Lit(robe));
        AddBox(rig.LegR, "Boot", new Vector3(0.0f, -0.27f, 0.05f), new Vector3(0.18f, 0.09f, 0.26f), Lit(new Color(0.09f, 0.08f, 0.10f)));
        return rig;
    }

    private void AddNpc(CrewRig rig, Vector3 position, float yaw, float phase, float scale = 1.0f)
    {
        rig.Root.Position = position;
        rig.Root.Rotation = new Vector3(0.0f, yaw, 0.0f);
        rig.Root.Scale = Vector3.One * scale;
        _npcs.Add(new NpcFigure { Rig = rig, Position = position, BaseYaw = yaw, Phase = phase });
    }

    private void BuildNpcs()
    {
        // Монах-бухгалтер за стойкой «ПРИЁМ ГРЕХОВ» (смотрит на +Z, в зал).
        CrewRig monk = BuildMonkRig("MonkAccountant", _actors, new Color(0.25f, 0.17f, 0.44f), new Color(0.16f, 0.11f, 0.30f), ColAmber, withMiter: false, 0.3f);
        AddNpc(monk, new Vector3(BoothPosition.X, 0.32f, BoothPosition.Z - 0.52f), 0.0f, 0.3f, 1.42f);

        // Пассажир с чемоданом в зале.
        CrewRig passenger = BuildCrewRig(1, "Passenger", _actors, "passenger");
        AddNpc(passenger, PassengerPosition, 1.15f, 1.9f);
        var suitcase = new Node3D { Name = "Suitcase", Position = new Vector3(PassengerPosition.X + 0.48f, 0.0f, PassengerPosition.Z + 0.10f), RotationDegrees = new Vector3(0.0f, -20.0f, 0.0f) };
        _actors.AddChild(suitcase);
        AddBox(suitcase, "Case", new Vector3(0.0f, 0.20f, 0.0f), new Vector3(0.42f, 0.36f, 0.20f), Lit(ColOrangeDeep));
        AddBox(suitcase, "CaseStripe", new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.44f, 0.08f, 0.22f), Unshaded(ColAmber));
        AddBox(suitcase, "Handle", new Vector3(0.0f, 0.42f, 0.0f), new Vector3(0.20f, 0.05f, 0.05f), Lit(ColSteelDark));

        // Клерк контрактов за стойкой в канцелярии (смотрит на +Z).
        CrewRig clerk = BuildCrewRig(2, "Clerk", _actors, "clerk");
        AddNpc(clerk, new Vector3(-13.4f, 0.22f, -2.72f), 0.0f, 4.1f);

        // Отец-Настоятель в храме (стоит справа от алтаря, лицом к прихожанам, -Z).
        CrewRig confessor = BuildMonkRig("Confessor", _actors, new Color(0.46f, 0.30f, 0.12f), new Color(0.24f, 0.15f, 0.08f), new Color(1.0f, 0.82f, 0.40f), withMiter: true, 0.7f);
        AddNpc(confessor, new Vector3(-2.95f, 0.0f, 13.35f), Mathf.Pi, 0.7f, 1.30f);

        // Бармен за стойкой буфета (смотрит в зал, -Z).
        CrewRig bartender = BuildCrewRig(3, "Bartender", _actors, "bartender");
        AddNpc(bartender, new Vector3(6.3f, 0.36f, 13.20f), Mathf.Pi, 2.6f, 0.96f);

        // Инженер-снабженец у терминала заправки в кубрике.
        CrewRig engineer = BuildCrewRig(0, "Engineer", _actors, "engineer");
        AddNpc(engineer, new Vector3(13.5f, 0.0f, 9.95f), 2.5f, 3.4f);
    }

    private void RegisterInteractable(HubInteractable item)
    {
        _interactables.Add(item);
    }

    private void RegisterInteractables()
    {
        _interactables.Clear();
        RegisterInteractable(new HubInteractable
        {
            Id = "npc:monk",
            Kind = HubInteractableKind.Npc,
            Label = "Беседовать: монах-бухгалтер",
            NpcId = "monk",
            DisplayName = "Монах-бухгалтер",
            Position = new Vector3(BoothPosition.X, 0.0f, BoothPosition.Z + 0.62f),
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "npc:passenger",
            Kind = HubInteractableKind.Npc,
            Label = "Беседовать: пассажир с чемоданом",
            NpcId = "passenger",
            DisplayName = "Пассажир с чемоданом",
            Position = new Vector3(PassengerPosition.X, 0.0f, PassengerPosition.Z + 0.65f),
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "mission_terminal",
            Kind = HubInteractableKind.MissionTerminal,
            Label = "Терминал контрактов",
            Position = MissionInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "npc:clerk",
            Kind = HubInteractableKind.Npc,
            Label = "Беседовать: клерк контрактов",
            NpcId = "clerk",
            DisplayName = "Клерк контрактов",
            Position = ClerkInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "npc:confessor",
            Kind = HubInteractableKind.Npc,
            Label = "Беседовать: отец-настоятель",
            NpcId = "confessor",
            DisplayName = "Отец-Настоятель",
            Position = ConfessorInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "npc:bartender",
            Kind = HubInteractableKind.Npc,
            Label = "Беседовать: бармен",
            NpcId = "bartender",
            DisplayName = "Бармен",
            Position = BartenderInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "refuel_kiosk",
            Kind = HubInteractableKind.RefuelKiosk,
            Label = "Терминал заправки",
            Position = KioskInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "npc:engineer",
            Kind = HubInteractableKind.Npc,
            Label = "Беседовать: инженер-снабженец",
            NpcId = "engineer",
            DisplayName = "Инженер-снабженец",
            Position = EngineerInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "currency_terminal",
            Kind = HubInteractableKind.CurrencyTerminal,
            Label = "Обменный терминал: валюты и Архикоин",
            Position = CurrencyInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "arcade_terminal",
            Kind = HubInteractableKind.ArcadeTerminal,
            Label = "Аркадный автомат «Archi-16»",
            Position = ArcadeInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "jukebox",
            Kind = HubInteractableKind.Jukebox,
            Label = "Музыкальный автомат «Хиты смены»",
            Position = JukeboxInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "drawing_board",
            Kind = HubInteractableKind.DrawingBoard,
            Label = "Стенная доска «Рисунки экипажа»",
            Position = DrawingBoardInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "shipyard_terminal",
            Kind = HubInteractableKind.ShipyardTerminal,
            Label = "Терминал верфи: купить или собрать корабль",
            Position = ShipyardInteractPoint,
            Radius = DefaultInteractRange,
        });
        // «Галнет»: читалка инопланетных СМИ на северной стене зала (см. BuildMediaTerminal).
        RegisterInteractable(new HubInteractable
        {
            Id = "media_terminal",
            Kind = HubInteractableKind.MediaTerminal,
            Label = "Терминал инопланетных СМИ «Галнет»",
            Position = MediaInteractPoint,
            Radius = DefaultInteractRange,
        });
        // Точки сохранения: одно взаимодействие = панель слотов (см. docs/save-rituals.md).
        // Подпись «тихого угла» зависит от крестика и обновляется в ApplySaveSiteLabels.
        RegisterInteractable(new HubInteractable
        {
            Id = "save_altar",
            Kind = HubInteractableKind.SavePoint,
            Site = SaveSiteKind.RitualCorner,
            Label = "Храм · Тихий груз (свеча)",
            Position = SaveAltarInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "save_terminal",
            Kind = HubInteractableKind.SavePoint,
            Site = SaveSiteKind.SaveTerminal,
            Label = "Терминал сохранения",
            Position = SaveTerminalInteractPoint,
            Radius = DefaultInteractRange,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "save_bunk",
            Kind = HubInteractableKind.SavePoint,
            Site = SaveSiteKind.Bunk,
            Label = "Койка · лог смены",
            Position = BunkLogInteractPoint,
            Radius = DefaultInteractRange - 0.3f,
        });
        RegisterInteractable(new HubInteractable
        {
            Id = "boarding_gate",
            Kind = HubInteractableKind.BoardingGate,
            Label = "Сесть на корабль",
            Position = BoardingInteractPoint,
            Radius = DefaultInteractRange + 0.2f,
        });

        // Научный пост лабораторий (визуал строится в StationHubView.Labs.cs).
        RegisterScienceInteractable();

        // Дополнительные терминалы/ПК хаба: id и подсказки — из HubTerminalCatalog.
        RegisterHubTerminalInteractables();
    }

    // ---------------------------------------------------------------------------------------------
    // Применение процедурных данных сида
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Достаёт сид планеты-хозяина станции из той же модели системы, что использует полёт
    /// (<see cref="GalaxyGenerator"/> + <see cref="StarSystemModel"/>), чтобы планета за окном хаба
    /// совпадала с планетой в полёте. При любой ошибке/отсутствии станции возвращает <paramref name="worldSeed"/>.
    /// </summary>
    private static ulong ResolveHostPlanetSeed(ulong worldSeed, int systemIndex)
    {
        try
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            if (systemIndex < 0 || systemIndex >= galaxy.StarCount)
            {
                return worldSeed;
            }

            StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);
            if (model.HasStation && model.Station is { } station && model.BodyCount > 0)
            {
                int host = Math.Clamp(station.HostBodyIndex, 0, model.BodyCount - 1);
                ulong seed = model.Body(host).Planet.Seed;
                if (seed != 0UL)
                {
                    return seed;
                }
            }
        }
        catch (Exception)
        {
            // Некорректный сид/индекс не должен ронять хаб — остаёмся на мировом сиде.
        }

        return worldSeed;
    }

    private void ApplyProceduralVisuals()
    {
        // Те же параметры неба, что в SystemFlightView.BuildScene: одинаковый сид мира и low_spec.
        _skyMaterial.SetShaderParameter("seed", (float)(_worldSeed % 100000UL));
        _skyMaterial.SetShaderParameter("low_spec", PlatformProfile.LowSpec ? 1.0f : 0.0f);

        // Процедурная планета (общая для окон и сцены старта).
        RebuildPlanetVisuals();

        string targetLine = $"ЦЕЛЬ  {BoardPlanetName(_planetType)} {_planetDesignation}";
        _crtDeparture?.ConfigureDeparture(_registryCode, targetLine, _boardJokes);
        _crtGate?.ConfigureDeparture(_registryCode, targetLine, _boardJokes);
        _crtContracts?.ConfigureContracts(_contractRows);
        _crtMenu?.ConfigureMenu(
            new[]
            {
                "БОРЩ «ОРБИТА»            18 кр.",
                "ПЕЛЬМЕНИ «ГИПЕРСКОРОСТЬ» 24 кр.",
                "ЧАЙ «ТИХАЯ ПРИСТАНЬ»      6 кр.",
                "КОФЕ «ПЕРЕГРУЗКА»          9 кр.",
                "ПАЁК СМЕНЫ (СУХОЙ)        12 кр.",
                "ПРИЧАСТИЕ (КОМПОТ)         0 кр.",
            },
            "ОПЛАТА: КРЕДИТЫ ИЛИ ДОБРОЕ СЛОВО");
        _crtKiosk?.ConfigureKiosk(
            new[]
            {
                "ТОПЛИВО: 87% · ЗАПРАВКА [E]",
                "РЕМОНТ КОРПУСА: 100%",
                "НАБОР НОВОБРАНЦА: 1 ШТ.",
            },
            new[]
            {
                "СКИДКА ДЛЯ ЭКИПАЖА: ДА ХРАНИТ ВАС АРХИТЕКТОР",
                "ТОПЛИВО ДОРОЖАЕТ НОЧЬЮ. КАК И ВСЁ ОСТАЛЬНОЕ",
                "ЗАПРАВКА БЕЗ ПАЛАТЫ СГОРАНИЯ — ЭТО ЛОТЕРЕЯ",
            });
        if (_livingStation is not null)
        {
            ApplyLivingStationVisuals();
        }
    }

    /// <summary>
    /// Задаёт снимок «живой станции» (Phase 1 A-Life) и обновляет CRT-табло в зале шлюза:
    /// настроение/трафик, свежие новости и бегущую строку ценовых слухов. Вызывается UI-контроллером
    /// хаба при входе/возврате; повторный вызов перерисовывает табло новыми данными.
    /// </summary>
    /// <param name="snapshot">Снимок из <c>LivingStationGenerator</c> или <see langword="null"/>, чтобы сбросить табло.</param>
    public void SetLivingStation(LivingStationSnapshot? snapshot)
    {
        _livingStation = snapshot;
        if (_livingStation is null)
        {
            _crtGate?.ConfigureDeparture(_registryCode, $"ЦЕЛЬ  {BoardPlanetName(_planetType)} {_planetDesignation}", _boardJokes);
            return;
        }

        ApplyLivingStationVisuals();
    }

    /// <summary>
    /// Обновляет CRT-превью стенной доски «Рисунки экипажа» в буфете: сетку рисунка,
    /// подпись (ревизия/автор) и строку вердикта. Вызывается контроллером хаба при открытии
    /// и закрытии панели доски; <see langword="null"/> показывает пустой холст-приглашение.
    /// </summary>
    /// <param name="snapshot">Снимок рисунка или <see langword="null"/> (стена пуста).</param>
    /// <param name="caption">Верхняя подпись под сеткой (ревизия, автор).</param>
    /// <param name="review">Строка вердикта критика (может быть пустой).</param>
    public void SetDrawingBoardPreview(
        DarkSpace.Core.Social.DrawingBoard.DrawingBoardSnapshot? snapshot,
        string? caption = null,
        string? review = null)
    {
        _crtDrawing?.ConfigureDrawingBoard(snapshot, caption, review);
    }

    private void ApplyLivingStationVisuals()
    {
        LivingStationSnapshot? snapshot = _livingStation;
        if (snapshot is null || _crtGate is null)
        {
            return;
        }

        int newsCount = Math.Min(4, snapshot.News.Count);
        var newsLines = new string[newsCount];
        for (int i = 0; i < newsCount; i++)
        {
            newsLines[i] = snapshot.News[i].Text;
        }

        int rumorCount = snapshot.PriceRumors.Count;
        var tickerLines = new string[rumorCount];
        for (int i = 0; i < rumorCount; i++)
        {
            tickerLines[i] = snapshot.PriceRumors[i].Text;
        }

        string moodLine = "НАСТРОЕНИЕ: " + snapshot.MoodLabel.ToUpperInvariant()
            + " · ТРАФИК: " + snapshot.TrafficLabel.ToUpperInvariant();
        _crtGate.ConfigureStationNews(snapshot.Mood, moodLine, newsLines, tickerLines);
    }

    // ---------------------------------------------------------------------------------------------
    // Планета за окнами и в сцене старта: шейдерный вид (ProceduralPlanetView) + запасная
    // низкополигональная сфера с вершинными цветами, если шейдер поверхности недоступен.
    // ---------------------------------------------------------------------------------------------

    private void RebuildPlanetVisuals()
    {
        if (_windowPlanetView != null)
        {
            _windowPlanetView.QueueFree();
            _windowPlanetView = null;
        }

        if (_moonPlanetView != null)
        {
            _moonPlanetView.QueueFree();
            _moonPlanetView = null;
        }

        if (_launchPlanetView != null)
        {
            _launchPlanetView.QueueFree();
            _launchPlanetView = null;
        }

        _windowPlanet.Visible = false;
        _launchPlanet.Visible = false;

        // Планета в панорамном окне зала: гладкий силуэт, атмосферный ореол, облака в шейдере,
        // кольца — только у газовых гигантов (и у ледяных, если сид выбрал кольцо): кольцо
        // вокруг землеподобного мира читается как артефакт, а не как украшение.
        bool ringSystem = _planetType == PlanetType.GasGiant
            || (_planetType == PlanetType.Ice && _look.HasRing);
        ulong windowSeed = _hostPlanetSeed != 0UL ? _hostPlanetSeed : _worldSeed;
        _windowPlanetView = ProceduralPlanetView.Create(
            _planetType,
            windowSeed,
            WindowPlanetPosition,
            WindowPlanetRadius,
            WindowPlanetSun,
            new PlanetViewOptions(
                Atmosphere: true,
                RingSystem: ringSystem,
                Quality: PlatformProfile.LowSpec ? 0 : 1,
                RadialSegments: 96,
                LatitudeRings: 48,
                SpinRadiansPerSecond: 0.035f));

        // Небольшой спутник/соседняя планета — второй силуэт в окне.
        _moonPlanetView = ProceduralPlanetView.Create(
            PlanetType.Rocky,
            windowSeed ^ 0x4D4F4F4EUL,
            WindowMoonPosition,
            WindowMoonRadius,
            WindowPlanetSun,
            new PlanetViewOptions(
                Atmosphere: false,
                Quality: 0,
                RadialSegments: 48,
                LatitudeRings: 24,
                SpinRadiansPerSecond: 0.05f));

        // Планета-лимб в сцене старта: экономное качество (кадр перекрыт кораблём и вспышками).
        _launchPlanetView = ProceduralPlanetView.Create(
            _planetType,
            _worldSeed,
            LaunchPlanetPosition,
            LaunchPlanetRadius,
            LaunchPlanetSun,
            new PlanetViewOptions(
                Atmosphere: true,
                AtmosphereStrength: 0.55f,
                Quality: 0,
                RadialSegments: 96,
                LatitudeRings: 48,
                SpinRadiansPerSecond: 0.012f));

        Node3D host = _concourse;
        if (_windowPlanetView != null)
        {
            host.AddChild(_windowPlanetView);
        }

        if (_moonPlanetView != null)
        {
            host.AddChild(_moonPlanetView);
        }

        if (_launchPlanetView != null)
        {
            _launchRoot.AddChild(_launchPlanetView);
        }

        if (_windowPlanetView != null && _launchPlanetView != null)
        {
            return;
        }

        // Запасной вариант: запечённые вершинные цвета (без внешних текстур).
        ArrayMesh fallbackMesh = BuildPlanetMesh();
        _planetMesh = fallbackMesh;
        if (_windowPlanetView == null)
        {
            _windowPlanet.Mesh = fallbackMesh;
            _windowPlanet.Visible = true;
        }

        if (_launchPlanetView == null)
        {
            _launchPlanet.Mesh = fallbackMesh;
            _launchPlanet.Visible = true;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Процедурная планета: низкополигональная сфера с вершинными цветами (запечённый свет)
    // ---------------------------------------------------------------------------------------------

    private static Vector3 SphereDirection(float theta, float phi)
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
