using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Cameras;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.ShipInterior;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Core.Visuals;
using DarkSpace.Gameplay.Cameras;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Процедурный 3D-интерьер корабля «Утренняя Звезда» (PS1 low-poly, без внешних ассетов):
/// отсеки (кокпит, коридор, кубрик, трюм, реакторный отсек, шлюз), коллизии, «колобок» игрока
/// от третьего лица, камера с проверкой стен и освещение. Узел добавляется в дерево только
/// на время прогулки (<c>SystemFlightView.Interior</c>), поэтому его свет, физика и Environment
/// не влияют на полёт.
/// </summary>
/// <remarks>
/// Координаты совпадают с <see cref="ShipInteriorCatalog"/> (метры, пол на <c>y = 0</c>, нос — <c>-Z</c>).
/// Ввод идёт через autoload <see cref="Controls"/> (контекст <see cref="InputContext.ShipInterior"/>),
/// движение — в <c>_PhysicsProcess</c>, обзор мышью — через <see cref="AddLook"/> из <c>_Input</c>.
/// </remarks>
public partial class ShipInteriorView : Node3D
{
    private const float WallThickness = 0.22f;
    private const float WallHeight = 2.6f;
    private const float DoorTop = 2.1f;
    private const float PlayerRadius = 0.30f;
    private const float PlayerHeight = 1.05f;
    private const float WalkSpeed = 3.0f;
    private const float SprintSpeed = 4.7f;
    private const float GroundAccel = 22.0f;
    private const float GroundFriction = 26.0f;
    private const float AirAccel = 9.0f;
    private const float AirFriction = 1.5f;
    private const float Gravity = 9.8f;
    private const float JumpVelocity = 4.4f;
    private const float CoyoteTime = 0.10f;
    // Дистанция/плечо/пределы наклона камеры — в WalkCameraProfile.ShipInterior (ShipInteriorCameraRig).
    private const float GamepadLookRate = 2.4f;
    // Контекстный фон за иллюминаторами: дистанции/пределы углов для честного диска планеты/звезды.
    private const float BackdropPlanetDistance = 46.0f;
    private const float BackdropStarDistance = 110.0f;
    private const float BackdropMinPlanetAngularRadius = 0.00045f;
    private const float BackdropMaxPlanetAngularRadius = 0.55f;
    private const float BackdropMinStarAngularRadius = 0.0012f;
    private const float BackdropMaxStarAngularRadius = 0.30f;
    private const int BackdropMaxVisibleSecondary = 2;
    private static readonly Vector3 BackdropAnchor = new(0.0f, 1.55f, -4.5f);

    private static readonly Color ColHull = new(0.18f, 0.23f, 0.34f);
    private static readonly Color ColHullLight = new(0.27f, 0.34f, 0.47f);
    private static readonly Color ColHullDark = new(0.09f, 0.12f, 0.20f);
    private static readonly Color ColFloorCockpit = new(0.11f, 0.15f, 0.23f);
    private static readonly Color ColFloorCorridor = new(0.14f, 0.17f, 0.23f);
    private static readonly Color ColFloorCrew = new(0.19f, 0.16f, 0.19f);
    private static readonly Color ColFloorCargo = new(0.17f, 0.14f, 0.11f);
    private static readonly Color ColFloorEngineering = new(0.11f, 0.15f, 0.16f);
    private static readonly Color ColFloorAirlock = new(0.13f, 0.17f, 0.18f);
    private static readonly Color ColCeiling = new(0.07f, 0.10f, 0.16f);
    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColOrange = new(1.0f, 0.55f, 0.20f);
    private static readonly Color ColRed = new(1.0f, 0.28f, 0.26f);
    private static readonly Color ColGreen = new(0.35f, 1.0f, 0.45f);
    private static readonly Color ColTeal = new(0.16f, 0.46f, 0.50f);
    private static readonly Color ColSuit = new(1.0f, 0.58f, 0.20f);
    private static readonly Color ColSuitDark = new(0.74f, 0.33f, 0.10f);
    private static readonly Color ColSuitLight = new(1.0f, 0.78f, 0.45f);

    // Базовый ambient интерьера до космической модели (авторский цвет/яркость; план задаёт только
    // относительные tint/scale, чтобы не переписывать палитру отсеков).
    private static readonly Color InteriorAmbientBaseColor = new(0.48f, 0.54f, 0.70f);
    private const float InteriorAmbientBaseEnergy = 0.92f;

    /// <summary>Дальность света из иллюминатора кокпита, метры.</summary>
    private const float WindowLightRange = 9.0f;

    private sealed class Rig
    {
        public Node3D Root = null!;
        public Node3D Torso = null!;
        public Node3D ArmL = null!;
        public Node3D ArmR = null!;
        public Node3D LegL = null!;
        public Node3D LegR = null!;
        public MeshInstance3D AntennaLight = null!;
    }

    private readonly Dictionary<string, StandardMaterial3D> _materials = new();
    // Меши, которым в интерьере назначаются пресеты полёта (экраны/панели): цвет берётся из
    // прежнего материала, поэтому палитра отсеков не меняется, меняется только фактура.
    private static readonly string[] InteriorScreenParts =
    {
        "CockpitScreenCyan", "CockpitScreenGreen", "CockpitScreenAmber",
        "CargoTerminalScreen", "EngConsoleScreenA", "EngConsoleScreenB",
    };
    private static readonly string[] InteriorPanelParts =
    {
        "CockpitScreenBack", "CockpitConsole", "CargoTerminalBody",
    };
    private static readonly Color ReactorCoreTint = new(0.20f, 0.78f, 1.0f);
    private bool _built;
    private ulong _worldSeed;
    private bool _active;
    private bool _inputBlocked;

    private Node3D _world = null!;
    private Node3D _actors = null!;
    private Camera3D _camera = null!;
    private CharacterBody3D _player = null!;
    private Rig _rig = null!;
    private int _playerLookRevision = -1;
    private StandardMaterial3D _airlockLampMaterial = null!;
    private OmniLight3D _airlockLampLight = null!;
    private OmniLight3D _reactorLight = null!;
    private MeshInstance3D _reactorCore = null!;
    private WorldEnvironment? _interiorEnvironment;
    private OmniLight3D? _windowLight;
    private InteriorLightingPlan? _lastInteriorLighting;
    private float _interiorWindowGlow01 = 1.0f;
    private readonly List<(OmniLight3D Light, float BaseEnergy, InteriorLightKind Kind)> _interiorLamps = new();
    private Node3D _spaceBackdrop = null!;
    private MeshInstance3D _backdropStar = null!;
    private StandardMaterial3D _backdropStarMaterial = null!;
    private Node3D _backdropPlanets = null!;
    private Node3D _dockBackdrop = null!;
    private Label3D _dockBackdropSign = null!;
    private readonly Dictionary<int, Node3D> _backdropPlanetNodes = new();
    private readonly List<ShipInteriorCelestialDisc> _builtBackdropDiscs = new();
    private readonly List<ShipInteriorCelestialDisc> _visibleBackdropDiscs = new();
    private ShipInteriorBackdrop? _spaceContext;

    private float _facingYaw = Mathf.Pi;
    private float _walkPhase;
    private float _moveBlend;
    private float _coyoteTimer;
    private float _elapsed;
    private bool _jumpQueued;
    private bool _grounded = true;

    /// <summary>Позиция игрока в локальных координатах интерьера (пол, метры).</summary>
    public Vector3 PlayerPosition => _player != null ? _player.Position : Vector3.Zero;

    /// <summary>Стоит ли игрок на полу.</summary>
    public bool PlayerGrounded => _grounded;

    /// <summary>Текущее рыскание камеры, радианы (0 — взгляд на нос).</summary>
    public float CameraYaw => _cameraRig?.Yaw ?? 0.0f;

    /// <summary>Текущий наклон камеры, радианы.</summary>
    public float CameraPitch => _cameraRig?.Pitch ?? DefaultCameraPitch;

    /// <summary>Построен ли интерьер.</summary>
    public bool IsBuilt => _built;

    /// <summary>Текущий контекст окружения за иллюминаторами (реальная позиция корабля/системы).</summary>
    public ShipInteriorBackdrop? SpaceContext => _spaceContext;

    /// <summary>Текущий отсек по позиции игрока (или <see langword="null"/>).</summary>
    public ShipInteriorRoom? CurrentRoom
    {
        get
        {
            Vector3 p = PlayerPosition;
            return ShipInteriorCatalog.RoomAt(p.X, p.Z);
        }
    }

    /// <summary>Ближайшая интерактивная точка в радиусе (или <see langword="null"/>).</summary>
    public ShipInteriorInteractable? CurrentInteractable
    {
        get
        {
            Vector3 p = PlayerPosition;
            return ShipInteriorCatalog.FindNearest(p.X, p.Y + 0.2f, p.Z);
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        if (!_built)
        {
            Build(_worldSeed);
        }
    }

    /// <summary>Строит интерьер (идемпотентно; сид мира влияет на небо и планету за окном).</summary>
    /// <param name="worldSeed">Сид мира для детерминированного неба/планеты.</param>
    public void EnsureBuilt(ulong worldSeed)
    {
        _worldSeed = worldSeed;
        if (!_built)
        {
            Build(worldSeed);
        }
    }

    /// <summary>Активирует прогулку: ставит колобка в точку появления, включает камеру и физику.</summary>
    public void Activate()
    {
        _active = true;
        _inputBlocked = false;
        ApplyPlayerAppearance();
        ResetSpawn();
        if (_camera != null)
        {
            _camera.Current = true;
        }
    }

    /// <summary>Выключает прогулку (узел снимается с дерева владельцем).</summary>
    public void Deactivate()
    {
        _active = false;
        _inputBlocked = false;
        _jumpQueued = false;
        if (_camera != null)
        {
            _camera.Current = false;
        }
    }

    /// <summary>Блокирует движение и обзор (пока открыта информационная панель).</summary>
    /// <param name="blocked"><see langword="true"/> — ввод прогулки заморожен.</param>
    public void SetInputBlocked(bool blocked)
    {
        _inputBlocked = blocked;
        if (blocked)
        {
            _jumpQueued = false;
        }
    }

    /// <summary>Ставит колобка в точку появления за креслом пилота и сбрасывает камеру.</summary>
    public void ResetSpawn()
    {
        if (_player == null)
        {
            return;
        }

        _player.Position = new Vector3(ShipInteriorCatalog.SpawnX, ShipInteriorCatalog.SpawnY, ShipInteriorCatalog.SpawnZ);
        _player.Velocity = Vector3.Zero;
        _facingYaw = ShipInteriorCatalog.SpawnCameraYaw + Mathf.Pi;
        _walkPhase = 0.0f;
        _moveBlend = 0.0f;
        _coyoteTimer = 0.0f;
        _jumpQueued = false;
        _grounded = true;
        _cameraRig?.SetLook(ShipInteriorCatalog.SpawnCameraYaw, DefaultCameraPitch);
        _cameraRig?.SnapToMode();
        if (_rig != null)
        {
            _rig.Root.Position = Vector3.Zero;
            _rig.Root.Rotation = new Vector3(0.0f, _facingYaw, 0.0f);
            PoseRig(_rig, Vector3.Zero, _facingYaw, _elapsed, 0.0f, 0.0f, true, 0.0f);
        }

        UpdateCamera(0.016f, snap: true);
    }

    /// <summary>Добавляет относительное движение мыши к обзору от третьего лица.</summary>
    /// <param name="relative">Относительное смещение мыши в пикселях.</param>
    public void AddLook(Vector2 relative)
    {
        if (!_active || _inputBlocked || _cameraRig is null || !Controls.In(InputContext.ShipInterior))
        {
            return;
        }

        var settings = Controls.Settings;
        _cameraRig.ApplyMouseLook(relative, settings.LookSensitivity, settings.InvertLookY);
    }

    /// <summary>Ставит прыжок в очередь (на земле/в пределах coyote time).</summary>
    public void QueueJump()
    {
        if (_active && !_inputBlocked)
        {
            _jumpQueued = true;
        }
    }

    /// <summary>Обновляет лампу шлюза: зелёная при стыковке, красная в полёте.</summary>
    /// <param name="docked">Пристыкован ли корабль к станции.</param>
    public void UpdateDockState(bool docked)
    {
        if (!_built)
        {
            return;
        }

        Color lamp = docked ? ColGreen : ColRed;
        if (_airlockLampMaterial != null)
        {
            _airlockLampMaterial.AlbedoColor = lamp;
            _airlockLampMaterial.Emission = lamp;
        }

        if (_airlockLampLight != null)
        {
            _airlockLampLight.LightColor = lamp;
            _airlockLampLight.LightEnergy = docked ? 1.1f : 0.7f;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_active || !_built || _reactorLight == null)
        {
            return;
        }

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        _elapsed += dt;
        _reactorLight.LightEnergy = 1.35f + (0.25f * Mathf.Sin(_elapsed * 2.4f));
        if (_reactorCore != null)
        {
            _reactorCore.Scale = new Vector3(1.0f, 1.0f + (0.035f * Mathf.Sin(_elapsed * 3.1f)), 1.0f);
        }

        // Планеты за окном медленно вращаются (как ProceduralPlanetView в хабе/полёте).
        foreach (Node3D node in _backdropPlanetNodes.Values)
        {
            if (node is ProceduralPlanetView planet)
            {
                planet.Advance(dt);
            }
        }
    }

    /// <inheritdoc />
    public override void _PhysicsProcess(double delta)
    {
        if (!_active || !_built || _player == null)
        {
            return;
        }

        float dt = Mathf.Clamp((float)delta, 0.0f, 0.05f);
        if (dt <= 0.0f)
        {
            return;
        }

        bool blocked = _inputBlocked || !Controls.In(InputContext.ShipInterior);
        float inputX = 0.0f;
        float inputZ = 0.0f;
        bool sprint = false;
        if (!blocked)
        {
            float rawX = Controls.Axis(InputAction.MoveLeft, InputAction.MoveRight);
            float rawForward = Controls.Axis(InputAction.MoveBack, InputAction.MoveForward);
            var controls = Controls.Settings;
            StationMove move = FlightInputMath.StationMove(rawX, rawForward, controls);
            inputX = (float)move.X;
            inputZ = (float)move.Forward;
            sprint = Controls.IsPressed(InputAction.Sprint);

            float lookX = Controls.Axis(InputAction.LookLeft, InputAction.LookRight);
            float lookUp = Controls.Axis(InputAction.LookDown, InputAction.LookUp);
            StationLook look = FlightInputMath.StationLook(lookX, lookUp, controls.LookSensitivity, controls.InvertLookY, GamepadLookRate);
            _cameraRig?.ApplyGamepadLook(look.YawRate, look.PitchRate, dt);
        }

        float camYaw = _cameraRig?.Yaw ?? 0.0f;
        Vector3 forward = new(-Mathf.Sin(camYaw), 0.0f, -Mathf.Cos(camYaw));
        Vector3 right = new(Mathf.Cos(camYaw), 0.0f, -Mathf.Sin(camYaw));
        Vector3 wishDir = (forward * inputZ) + (right * inputX);
        if (wishDir.LengthSquared() > 0.0001f)
        {
            wishDir = wishDir.Normalized();
        }

        float speed = sprint ? SprintSpeed : WalkSpeed;
        Vector3 wishVelocity = wishDir * speed;
        Vector3 velocity = _player.Velocity;
        Vector3 horizontal = new(velocity.X, 0.0f, velocity.Z);
        bool onFloorBeforeMove = _player.IsOnFloor();
        if (wishVelocity.LengthSquared() > 0.01f)
        {
            float accel = onFloorBeforeMove ? GroundAccel : AirAccel;
            horizontal = horizontal.MoveToward(wishVelocity, accel * dt);
        }
        else
        {
            float friction = onFloorBeforeMove ? GroundFriction : AirFriction;
            horizontal = horizontal.MoveToward(Vector3.Zero, friction * dt);
        }

        velocity.X = horizontal.X;
        velocity.Z = horizontal.Z;
        if (onFloorBeforeMove)
        {
            if (velocity.Y < 0.0f)
            {
                velocity.Y = 0.0f;
            }

            _coyoteTimer = CoyoteTime;
        }
        else
        {
            _coyoteTimer -= dt;
            velocity.Y -= Gravity * dt;
        }

        if (_jumpQueued && _coyoteTimer > 0.0f && !blocked)
        {
            velocity.Y = JumpVelocity;
            _coyoteTimer = 0.0f;
            _grounded = false;
            AudioDirector.PlayUi(UiCue.Click, -12f);
        }

        _jumpQueued = false;
        _player.Velocity = velocity;
        _player.MoveAndSlide();
        _grounded = _player.IsOnFloor();

        Vector3 planarVelocity = new(_player.Velocity.X, 0.0f, _player.Velocity.Z);
        float planarSpeed = planarVelocity.Length();
        if (planarSpeed > 0.25f)
        {
            float targetYaw = Mathf.Atan2(planarVelocity.X, planarVelocity.Z);
            _facingYaw = Mathf.LerpAngle(_facingYaw, targetYaw, 1.0f - Mathf.Exp(-12.0f * dt));
        }

        float targetBlend = Mathf.Clamp(planarSpeed / WalkSpeed, 0.0f, 1.25f);
        _moveBlend = Mathf.Lerp(_moveBlend, targetBlend, 1.0f - Mathf.Exp(-14.0f * dt));
        _walkPhase += planarSpeed * dt * 3.4f;
        PoseRig(_rig, Vector3.Zero, _facingYaw, _elapsed, _walkPhase, _moveBlend, _grounded, _player.Velocity.Y);
        UpdateCamera(dt);
    }

    // ---------------------------------------------------------------------------------------------
    // Сборка геометрии
    // ---------------------------------------------------------------------------------------------

    private void Build(ulong worldSeed)
    {
        _built = true;
        _worldSeed = worldSeed;
        Name = string.IsNullOrEmpty(Name) ? "ShipInterior" : Name;

        BuildEnvironment(worldSeed);

        _world = new Node3D { Name = "World" };
        AddChild(_world);
        _actors = new Node3D { Name = "Actors" };
        AddChild(_actors);

        BuildSpaceBackdrop();
        BuildCockpit();
        BuildCorridor();
        BuildCrewQuarters();
        BuildCargoHold();
        BuildEngineering();
        BuildAirlock();
        BuildDecorLines();
        BuildDecorLabels();
        BuildDoorways();
        BuildFloorCollider();

        // Лампы отсеков собираются после геометрии: космическая модель масштабирует их энергию
        // по фазе суток/доке, не меняя их положения и цвета.
        CollectInteriorLamps();
        EnsureWindowLight();

        ApplyMaterialTheme();
        BuildPlayerAndCamera();
        PlayerProfileStore.Changed -= OnPlayerProfileChanged;
        PlayerProfileStore.Changed += OnPlayerProfileChanged;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        PlayerProfileStore.Changed -= OnPlayerProfileChanged;
        base._ExitTree();
    }

    private void BuildEnvironment(ulong worldSeed)
    {
        var skyMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/space_sky.gdshader"),
        };
        skyMaterial.SetShaderParameter("seed", (float)(worldSeed % 100000UL));
        skyMaterial.SetShaderParameter("low_spec", PlatformProfile.LowSpec ? 1.0f : 0.0f);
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
            BackgroundColor = new Color(0.004f, 0.006f, 0.018f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = InteriorAmbientBaseColor,
            AmbientLightEnergy = InteriorAmbientBaseEnergy,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
        };
        _interiorEnvironment = new WorldEnvironment { Name = "InteriorEnvironment", Environment = environment };
        AddChild(_interiorEnvironment);
    }

    private void BuildSpaceBackdrop()
    {
        // Фон за иллюминаторами больше не фиксированная планета: узлы создаются один раз,
        // а UpdateSpaceContext() каждый кадр расставляет реальные тела системы/станцию по позиции корабля.
        _spaceBackdrop = new Node3D { Name = "SpaceBackdrop" };
        _world.AddChild(_spaceBackdrop);

        _backdropStarMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1.0f, 0.92f, 0.65f),
        };
        _backdropStar = new MeshInstance3D
        {
            Name = "BackdropStar",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 16, Rings = 8 },
            MaterialOverride = _backdropStarMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _spaceBackdrop.AddChild(_backdropStar);

        _backdropPlanets = new Node3D { Name = "BackdropPlanets" };
        _spaceBackdrop.AddChild(_backdropPlanets);

        BuildDockBackdrop();
    }

    /// <summary>
    /// Процедурный док-узел станции для режима стыковки: рама/гантри и огни вокруг иллюминатора
    /// (визуальный контекст «корабль в доке», показывается только при <see cref="ShipInteriorBackdropMode.DockedStation"/>).
    /// </summary>
    private void BuildDockBackdrop()
    {
        _dockBackdrop = new Node3D { Name = "DockBackdrop", Visible = false };
        _spaceBackdrop.AddChild(_dockBackdrop);
        Material hull = Lit(new Color(0.42f, 0.48f, 0.58f), 0.22f);
        Material panel = Lit(new Color(0.22f, 0.28f, 0.40f), 0.18f);
        Material warning = Unshaded(ColAmber);
        Material beacon = Unshaded(ColOrange);
        Material glass = Unshaded(new Color(0.25f, 0.75f, 0.95f));

        // Верхняя и нижняя балки дока + боковые пилоны станции (вокруг окна кокпита, вне комнаты).
        AddVisualBox(_dockBackdrop, "DockTopGirder", new Vector3(0.0f, 4.35f, -18.0f), new Vector3(15.0f, 2.4f, 3.4f), hull);
        AddVisualBox(_dockBackdrop, "DockTopTrim", new Vector3(0.0f, 3.10f, -16.35f), new Vector3(14.0f, 0.20f, 0.22f), warning);
        AddVisualBox(_dockBackdrop, "DockBottomGirder", new Vector3(0.0f, -1.35f, -18.0f), new Vector3(15.0f, 2.2f, 3.4f), hull);
        AddVisualBox(_dockBackdrop, "DockBottomTrim", new Vector3(0.0f, -0.20f, -16.35f), new Vector3(14.0f, 0.20f, 0.22f), warning);
        AddVisualBox(_dockBackdrop, "DockPylonL", new Vector3(-6.2f, 1.5f, -18.0f), new Vector3(2.6f, 8.2f, 3.4f), hull);
        AddVisualBox(_dockBackdrop, "DockPylonR", new Vector3(6.2f, 1.5f, -18.0f), new Vector3(2.6f, 8.2f, 3.4f), hull);
        AddVisualBox(_dockBackdrop, "DockPanelL", new Vector3(-4.6f, 1.8f, -17.2f), new Vector3(0.5f, 4.4f, 1.8f), panel);
        AddVisualBox(_dockBackdrop, "DockPanelR", new Vector3(4.6f, 1.8f, -17.2f), new Vector3(0.5f, 4.4f, 1.8f), panel);

        // Стыковочное кольцо-обойма (тор в плоскости XY, перед окном).
        AddMesh(_dockBackdrop, "DockRing", new TorusMesh { InnerRadius = 4.6f, OuterRadius = 5.3f, Rings = 24, RingSegments = 8 },
            hull, new Vector3(0.0f, 1.65f, -15.6f), new Vector3(90.0f, 0.0f, 0.0f));
        AddVisualBox(_dockBackdrop, "DockClampTop", new Vector3(0.0f, 3.2f, -15.4f), new Vector3(2.2f, 0.32f, 0.5f), panel);
        AddVisualBox(_dockBackdrop, "DockClampBottom", new Vector3(0.0f, 0.55f, -15.4f), new Vector3(2.2f, 0.32f, 0.5f), panel);
        AddVisualBox(_dockBackdrop, "DockWindowL", new Vector3(-4.2f, 2.2f, -16.9f), new Vector3(0.12f, 2.2f, 1.0f), glass);
        AddVisualBox(_dockBackdrop, "DockWindowR", new Vector3(4.2f, 2.2f, -16.9f), new Vector3(0.12f, 2.2f, 1.0f), glass);
        for (int i = 0; i < 5; i++)
        {
            float x = -4.0f + (i * 2.0f);
            AddSphere(_dockBackdrop, $"DockBeacon{i}", new Vector3(x, 3.62f, -16.35f), 0.13f, i % 2 == 0 ? beacon : warning, 8, 4);
        }

        // Ближний план дока: корпус станции, балка с табличкой и стыковочная лапа в поле иллюминатора.
        AddVisualBox(_dockBackdrop, "DockInnerHullL", new Vector3(-3.0f, 1.7f, -13.0f), new Vector3(2.4f, 3.2f, 1.2f), hull);
        AddVisualBox(_dockBackdrop, "DockInnerPanelL", new Vector3(-3.0f, 1.7f, -12.37f), new Vector3(1.8f, 2.4f, 0.08f), panel);
        AddVisualBox(_dockBackdrop, "DockInnerWindowL", new Vector3(-3.0f, 2.25f, -12.31f), new Vector3(0.9f, 0.20f, 0.05f), glass);
        AddVisualBox(_dockBackdrop, "DockInnerStripeL", new Vector3(-3.0f, 0.62f, -12.31f), new Vector3(1.6f, 0.14f, 0.05f), warning);
        AddVisualBox(_dockBackdrop, "DockInnerHullR", new Vector3(3.2f, 1.5f, -13.2f), new Vector3(2.0f, 2.6f, 1.2f), hull);
        AddVisualBox(_dockBackdrop, "DockInnerPanelR", new Vector3(3.2f, 1.5f, -12.57f), new Vector3(1.4f, 1.9f, 0.08f), panel);
        AddVisualBox(_dockBackdrop, "DockInnerWindowR", new Vector3(3.2f, 2.0f, -12.51f), new Vector3(0.7f, 0.18f, 0.05f), glass);
        AddVisualBox(_dockBackdrop, "DockInnerGantry", new Vector3(0.0f, 2.18f, -12.8f), new Vector3(5.2f, 0.26f, 0.5f), hull);
        AddVisualBox(_dockBackdrop, "DockInnerGantryTrim", new Vector3(0.0f, 2.04f, -12.55f), new Vector3(5.2f, 0.06f, 0.06f), warning);
        AddVisualBox(_dockBackdrop, "DockInnerArm", new Vector3(-1.4f, 1.35f, -12.6f), new Vector3(1.6f, 0.16f, 0.30f), hull);
        AddVisualBox(_dockBackdrop, "DockInnerClamp", new Vector3(-0.55f, 1.35f, -12.55f), new Vector3(0.42f, 0.36f, 0.42f), panel);
        AddVisualBox(_dockBackdrop, "DockInnerClampLight", new Vector3(-0.34f, 1.35f, -12.32f), new Vector3(0.10f, 0.10f, 0.05f), beacon);
        AddVisualBox(_dockBackdrop, "DockInnerBottomRail", new Vector3(0.0f, 0.55f, -12.8f), new Vector3(3.4f, 0.16f, 0.4f), panel);
        AddSphere(_dockBackdrop, "DockInnerBeaconL", new Vector3(-1.8f, 2.18f, -12.5f), 0.09f, beacon, 8, 4);
        AddSphere(_dockBackdrop, "DockInnerBeaconR", new Vector3(1.8f, 2.18f, -12.5f), 0.09f, warning, 8, 4);

        AddOmniLight(_dockBackdrop, "DockBackdropLight", new Vector3(0.0f, 1.8f, -11.4f), new Color(0.58f, 0.78f, 1.0f), 1.35f, 10.0f);
        _dockBackdropSign = AddLabel3D(_dockBackdrop, "DockBackdropSign", new Vector3(0.0f, 2.18f, -12.48f), "ДОК СТАНЦИИ", 26, 0.0056f, ColAmber);
        _dockBackdropSign.OutlineSize = 4;
    }

    /// <summary>
    /// Пересчитывает фон интерьера по реальному контексту (позиция/система/док): главная планета,
    /// остальные тела, звезда и док-узел. Пересоздаёт узлы планет только при смене типа/сида/набора тел.
    /// </summary>
    /// <param name="context">Контекст, построенный <see cref="ShipInteriorBackdropBuilder"/> из снимка и модели системы.</param>
    public void UpdateSpaceContext(ShipInteriorBackdrop context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!_built)
        {
            return;
        }

        _spaceContext = context;
        BuildVisibleBackdropDiscs(context);
        if (BackdropNeedsRebuild(context))
        {
            RebuildBackdropPlanets();
        }

        UpdateBackdropTransforms(context);
        UpdateBackdropStar(context);
        UpdateDockBackdrop(context);
    }

    private void BuildVisibleBackdropDiscs(ShipInteriorBackdrop context)
    {
        _visibleBackdropDiscs.Clear();
        if (context.PrimaryBody is { } primary)
        {
            _visibleBackdropDiscs.Add(primary);
        }

        int secondaryAdded = 0;
        for (int i = 0; i < context.SecondaryBodies.Count && secondaryAdded < BackdropMaxVisibleSecondary; i++)
        {
            ShipInteriorCelestialDisc disc = context.SecondaryBodies[i];
            if (disc.AngularRadiusRadians < BackdropMinPlanetAngularRadius)
            {
                continue;
            }

            _visibleBackdropDiscs.Add(disc);
            secondaryAdded++;
        }
    }

    private bool BackdropNeedsRebuild(ShipInteriorBackdrop context)
    {
        if (_builtBackdropDiscs.Count != _visibleBackdropDiscs.Count)
        {
            return true;
        }

        for (int i = 0; i < _visibleBackdropDiscs.Count; i++)
        {
            ShipInteriorCelestialDisc built = _builtBackdropDiscs[i];
            ShipInteriorCelestialDisc next = _visibleBackdropDiscs[i];
            if (built.BodyIndex != next.BodyIndex || built.Type != next.Type || built.Seed != next.Seed)
            {
                return true;
            }
        }

        return false;
    }

    private void RebuildBackdropPlanets()
    {
        foreach (Node3D node in _backdropPlanetNodes.Values)
        {
            if (GodotObject.IsInstanceValid(node))
            {
                if (node.GetParent() == _backdropPlanets)
                {
                    _backdropPlanets.RemoveChild(node);
                }

                node.QueueFree();
            }
        }

        _backdropPlanetNodes.Clear();
        _builtBackdropDiscs.Clear();
        Vector3 sunDirection = _spaceContext is null
            ? new Vector3(0.0f, 0.0f, 1.0f)
            : ToGodotDirection(_spaceContext.StarDirection);
        for (int i = 0; i < _visibleBackdropDiscs.Count; i++)
        {
            ShipInteriorCelestialDisc disc = _visibleBackdropDiscs[i];
            _builtBackdropDiscs.Add(disc);
            ProceduralPlanetView? view = ProceduralPlanetView.Create(
                disc.Type,
                disc.Seed,
                Vector3.Zero,
                1.0f,
                sunDirection,
                new PlanetViewOptions(
                    Atmosphere: true,
                    AtmosphereStrength: -1.0f,
                    RingSystem: disc.Type == PlanetType.GasGiant,
                    Quality: PlatformProfile.LowSpec ? 0 : 1,
                    RadialSegments: 32,
                    LatitudeRings: 16,
                    SpinRadiansPerSecond: 0.02f,
                    RingTiltDegrees: 18.0f));
            Node3D node;
            if (view is not null)
            {
                node = view;
            }
            else
            {
                // Фолбэк без шейдера: плоская сфера палитры типа планеты.
                node = AddMesh(_backdropPlanets, $"BackdropPlanetFallback{disc.BodyIndex}",
                    new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 24, Rings = 12 },
                    Unshaded(PlanetVisuals.For(disc.Type).Land), Vector3.Zero);
            }

            node.Name = $"BackdropPlanet_{disc.BodyIndex}";
            if (node.GetParent() != _backdropPlanets)
            {
                _backdropPlanets.AddChild(node);
            }

            _backdropPlanetNodes[disc.BodyIndex] = node;
        }
    }

    private void UpdateBackdropTransforms(ShipInteriorBackdrop context)
    {
        Vector3 sunDirection = ToGodotDirection(context.StarDirection);
        for (int i = 0; i < _visibleBackdropDiscs.Count; i++)
        {
            ShipInteriorCelestialDisc disc = _visibleBackdropDiscs[i];
            if (!_backdropPlanetNodes.TryGetValue(disc.BodyIndex, out Node3D? node) || !GodotObject.IsInstanceValid(node))
            {
                continue;
            }

            Vector3 direction = ToGodotDirection(disc.Direction);
            float angular = Mathf.Clamp((float)disc.AngularRadiusRadians, BackdropMinPlanetAngularRadius, BackdropMaxPlanetAngularRadius);
            float visualRadius = BackdropPlanetDistance * Mathf.Tan(angular);
            node.Position = BackdropAnchor + (direction * BackdropPlanetDistance);
            node.Scale = Vector3.One * visualRadius;
            if (node is ProceduralPlanetView planet)
            {
                planet.SetSunDirection(sunDirection);
            }
        }
    }

    private void UpdateBackdropStar(ShipInteriorBackdrop context)
    {
        bool visible = context.StarVisible && _backdropStar != null;
        if (_backdropStar != null)
        {
            _backdropStar.Visible = visible;
        }

        if (!visible || _backdropStar == null)
        {
            return;
        }

        (Color starColor, float energy) = PlanetVisuals.Star(context.StarClass);
        float glow = Mathf.Clamp(_interiorWindowGlow01, 0.12f, 1.0f);
        _backdropStarMaterial.AlbedoColor = new Color(
            Mathf.Clamp(starColor.R * (0.7f + (0.25f * energy)) * glow, 0.0f, 1.0f),
            Mathf.Clamp(starColor.G * (0.7f + (0.25f * energy)) * glow, 0.0f, 1.0f),
            Mathf.Clamp(starColor.B * (0.7f + (0.25f * energy)) * glow, 0.0f, 1.0f));
        Vector3 direction = ToGodotDirection(context.StarDirection);
        float angular = Mathf.Clamp((float)context.StarAngularRadiusRadians, BackdropMinStarAngularRadius, BackdropMaxStarAngularRadius);
        float visualRadius = BackdropStarDistance * Mathf.Tan(angular);
        _backdropStar.Position = BackdropAnchor + (direction * BackdropStarDistance);
        _backdropStar.Scale = Vector3.One * visualRadius;
    }

    private void UpdateDockBackdrop(ShipInteriorBackdrop context)
    {
        if (_dockBackdrop == null)
        {
            return;
        }

        bool docked = context.Mode == ShipInteriorBackdropMode.DockedStation;
        _dockBackdrop.Visible = docked;
        if (docked && _dockBackdropSign != null)
        {
            string station = context.StationName?.Trim() ?? string.Empty;
            if (station.Length > 18)
            {
                station = string.Concat(station.AsSpan(0, 17), "…");
            }

            string text = station.Length == 0 ? "ДОК СТАНЦИИ" : $"ДОК СТАНЦИИ «{station}»";
            if (!string.Equals(_dockBackdropSign.Text, text, StringComparison.Ordinal))
            {
                _dockBackdropSign.Text = text;
            }
        }
    }

    private static Vector3 ToGodotDirection(ShipInteriorDirection direction)
    {
        ShipInteriorDirection normalized = direction.Normalized();
        var result = new Vector3((float)normalized.Right, (float)normalized.Up, (float)-normalized.Forward);
        return result.LengthSquared() > 1e-8f ? result.Normalized() : Vector3.Forward;
    }

    /// <summary>Линейный цвет ядра освещения → Godot <see cref="Color"/> (display-referred 1:1).</summary>
    private static Color ToColor(LightingRgb color) => new((float)color.R, (float)color.G, (float)color.B);

    /// <summary>
    /// Применяет единый план освещения интерьера (<see cref="InteriorLightingPlan"/>): ambient
    /// подмешивает цвет звезды/дока, лампы отсеков масштабируются по фазе суток, из иллюминатора
    /// кокпита появляется (на Medium+) источник света звезды/станции.
    /// </summary>
    /// <param name="plan">План интерьера из чистого ядра освещения.</param>
    public void ApplyInteriorLighting(in InteriorLightingPlan plan)
    {
        _lastInteriorLighting = plan;
        _interiorWindowGlow01 = Mathf.Clamp((float)plan.WindowGlow01, 0.12f, 1.0f);
        if (!_built)
        {
            return;
        }

        if (_interiorEnvironment?.Environment is { } environment)
        {
            float weight = Mathf.Clamp((float)plan.AmbientTintWeight01, 0.0f, 0.5f);
            environment.AmbientLightColor = InteriorAmbientBaseColor.Lerp(ToColor(plan.AmbientTint), weight);
            environment.AmbientLightEnergy = Mathf.Clamp(
                InteriorAmbientBaseEnergy * (float)plan.AmbientScale01,
                0.55f,
                1.20f);
        }

        for (int i = 0; i < _interiorLamps.Count; i++)
        {
            (OmniLight3D light, float baseEnergy, InteriorLightKind kind) = _interiorLamps[i];
            if (!IsInstanceValid(light))
            {
                continue;
            }

            double scale = plan.ScaleFor(kind);
            if (kind == InteriorLightKind.Airlock)
            {
                // Док-фонарь и подсветка дока сильнее при стыковке, тусклее в открытом космосе.
                scale *= 0.85 + (0.35 * plan.DockGlow01);
            }

            light.LightEnergy = Mathf.Clamp(baseEnergy * (float)scale, 0.0f, 4.0f);
        }

        EnsureWindowLight();
        if (_windowLight is not null)
        {
            // LowSpec: отдельный источник из окна не добавляется — ambient уже несёт цвет звезды.
            bool visible = plan.WindowLightEnabled && plan.HasWindowLight;
            _windowLight.Visible = visible;
            if (visible)
            {
                _windowLight.LightColor = ToColor(plan.WindowColor);
                // Яркая звезда вблизи не должна пересвечивать тесный кокпит: презентационный
                // потолок ниже физического максимума плана.
                _windowLight.LightEnergy = Mathf.Clamp((float)plan.WindowEnergy, 0.1f, 1.25f);
            }
        }
    }

    /// <summary>Последний применённый план освещения интерьера (для QA/HUD), или <see langword="null"/>.</summary>
    public InteriorLightingPlan? LastInteriorLighting => _lastInteriorLighting;

    /// <summary>Собирает все лампы отсеков (кроме реактора/шлюза с собственной анимацией) с базовой энергией.</summary>
    private void CollectInteriorLamps()
    {
        _interiorLamps.Clear();
        if (_world is not null)
        {
            CollectInteriorLamps(_world);
        }
    }

    private void CollectInteriorLamps(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is OmniLight3D light
                && light != _reactorLight
                && light != _airlockLampLight
                && light != _windowLight)
            {
                _interiorLamps.Add((
                    light,
                    Mathf.Max(0.0f, light.LightEnergy),
                    ClassifyLamp(light.Name.ToString())));
            }

            CollectInteriorLamps(child);
        }
    }

    private static InteriorLightKind ClassifyLamp(string name)
    {
        if (name.Contains("Dock", StringComparison.Ordinal))
        {
            return InteriorLightKind.Airlock;
        }

        if (name.Contains("Console", StringComparison.Ordinal))
        {
            return InteriorLightKind.Console;
        }

        return InteriorLightKind.Cabin;
    }

    /// <summary>Источник света из иллюминатора кокпита (создаётся один раз, управляется планом).</summary>
    private void EnsureWindowLight()
    {
        if (_windowLight is not null || _spaceBackdrop is null)
        {
            return;
        }

        _windowLight = new OmniLight3D
        {
            Name = "InteriorWindowLight",
            Position = BackdropAnchor + new Vector3(0.0f, 0.35f, -3.6f),
            LightColor = Colors.White,
            LightEnergy = 0.0f,
            OmniRange = WindowLightRange,
            OmniAttenuation = 1.1f,
            ShadowEnabled = false,
            Visible = false,
        };
        _spaceBackdrop.AddChild(_windowLight);
    }

    private void BuildPlayerAndCamera()
    {
        _player = new CharacterBody3D
        {
            Name = "InteriorPlayer",
            Position = new Vector3(ShipInteriorCatalog.SpawnX, ShipInteriorCatalog.SpawnY, ShipInteriorCatalog.SpawnZ),
            CollisionLayer = 2u,
            CollisionMask = 1u,
            FloorSnapLength = 0.25f,
            FloorMaxAngle = Mathf.DegToRad(46.0f),
            SafeMargin = 0.02f,
            SlideOnCeiling = true,
            MotionMode = CharacterBody3D.MotionModeEnum.Grounded,
        };
        _actors.AddChild(_player);
        _player.AddChild(new CollisionShape3D
        {
            Name = "Capsule",
            Position = new Vector3(0.0f, PlayerHeight * 0.5f, 0.0f),
            Shape = new CapsuleShape3D { Radius = PlayerRadius, Height = PlayerHeight },
        });
        _rig = BuildCrewRig(_player);
        _rig.Root.Position = Vector3.Zero;
        _rig.Root.Rotation = new Vector3(0.0f, _facingYaw, 0.0f);
        ApplyPlayerAppearance(force: true);

        _camera = new Camera3D { Name = "InteriorCamera", Far = 220.0f, Current = false };
        AddChild(_camera);
        _cameraRig = new ShipInteriorCameraRig(_camera, _rig.Root);
        WalkViewPreferences.Restore(WalkViewLocation.ShipInterior, _cameraRig.Model);
        UpdateCamera(0.016f, snap: true);
    }

    /// <summary>
    /// Применяет сохранённый профиль пилота (<see cref="PlayerProfileStore.Current"/>) к колобку
    /// прогулки по кораблю; без изменения профиля модель не пересобирается.
    /// </summary>
    /// <param name="force">Пересобрать модель даже при том же номере версии профиля.</param>
    private void ApplyPlayerAppearance(bool force = false)
    {
        if (_rig == null || _rig.Torso == null || _rig.ArmL == null || _rig.ArmR == null
            || _rig.LegL == null || _rig.LegR == null)
        {
            return;
        }

        PlayerProfileStore.EnsureLoaded();
        int revision = PlayerProfileStore.Revision;
        if (!force && revision == _playerLookRevision)
        {
            return;
        }

        var parts = new PilotRigParts
        {
            Torso = _rig.Torso,
            ArmL = _rig.ArmL,
            ArmR = _rig.ArmR,
            LegL = _rig.LegL,
            LegR = _rig.LegR,
        };
        PilotAppearance appearance = PlayerProfileStore.Current;
        _rig.AntennaLight = PilotRigAppearance.Apply(
            parts,
            appearance,
            PlatformProfile.LowSpec,
            PlayerProfileStore.Secrets);
        _playerLookRevision = revision;
    }

    private void OnPlayerProfileChanged()
    {
        ApplyPlayerAppearance(force: true);
        if (_rig != null && _player != null)
        {
            PoseRig(_rig, Vector3.Zero, _facingYaw, _elapsed, _walkPhase, _moveBlend, _grounded, _player.Velocity.Y);
        }
    }

    private Rig BuildCrewRig(Node3D parent)
    {
        var rig = new Rig();
        var root = new Node3D { Name = "PlayerRig" };
        parent.AddChild(root);
        rig.Root = root;
        var torso = new Node3D { Name = "Torso" };
        root.AddChild(torso);
        rig.Torso = torso;

        Color boot = new(0.09f, 0.12f, 0.22f);
        Color glove = new(0.90f, 0.86f, 0.74f);
        Color visor = new(0.03f, 0.065f, 0.16f);

        AddSphere(torso, "Body", new Vector3(0.0f, 0.64f, 0.0f), 0.34f, Lit(ColSuit), 12, 6);
        AddTorus(torso, "Belt", new Vector3(0.0f, 0.42f, 0.0f), 0.30f, 0.355f, Lit(ColSuitDark));
        AddBox(torso, "Badge", new Vector3(0.0f, 0.74f, 0.33f), new Vector3(0.13f, 0.08f, 0.05f), Unshaded(ColCyan));
        AddBox(torso, "Visor", new Vector3(0.0f, 0.68f, 0.275f), new Vector3(0.36f, 0.19f, 0.11f), Unshaded(visor));
        AddBox(torso, "Glint", new Vector3(-0.08f, 0.735f, 0.335f), new Vector3(0.10f, 0.05f, 0.02f), Unshaded(ColCyan));
        AddBox(torso, "Backpack", new Vector3(0.0f, 0.66f, -0.35f), new Vector3(0.26f, 0.30f, 0.16f), Lit(new Color(0.55f, 0.63f, 0.80f)));
        AddCylinder(torso, "Antenna", new Vector3(0.11f, 1.0f, -0.05f), 0.014f, 0.014f, 0.20f, Lit(new Color(0.30f, 0.38f, 0.55f)), 5);
        rig.AntennaLight = AddSphere(torso, "AntennaLight", new Vector3(0.11f, 1.12f, -0.05f), 0.045f, Unshaded(ColRed), 8, 4);

        rig.ArmL = new Node3D { Name = "ArmL", Position = new Vector3(-0.34f, 0.76f, 0.0f) };
        torso.AddChild(rig.ArmL);
        AddCapsule(rig.ArmL, "ArmMesh", new Vector3(0.0f, -0.15f, 0.0f), 0.07f, 0.34f, Lit(ColSuitDark));
        AddSphere(rig.ArmL, "Glove", new Vector3(0.0f, -0.33f, 0.0f), 0.078f, Lit(glove), 8, 4);

        rig.ArmR = new Node3D { Name = "ArmR", Position = new Vector3(0.34f, 0.76f, 0.0f) };
        torso.AddChild(rig.ArmR);
        AddCapsule(rig.ArmR, "ArmMesh", new Vector3(0.0f, -0.15f, 0.0f), 0.07f, 0.34f, Lit(ColSuit));
        AddSphere(rig.ArmR, "Glove", new Vector3(0.0f, -0.33f, 0.0f), 0.078f, Lit(glove), 8, 4);

        rig.LegL = new Node3D { Name = "LegL", Position = new Vector3(-0.145f, 0.34f, 0.0f) };
        torso.AddChild(rig.LegL);
        AddCapsule(rig.LegL, "LegMesh", new Vector3(0.0f, -0.16f, 0.0f), 0.085f, 0.36f, Lit(ColSuitDark));
        AddBox(rig.LegL, "Boot", new Vector3(0.0f, -0.305f, 0.05f), new Vector3(0.18f, 0.10f, 0.28f), Lit(boot));

        rig.LegR = new Node3D { Name = "LegR", Position = new Vector3(0.145f, 0.34f, 0.0f) };
        torso.AddChild(rig.LegR);
        AddCapsule(rig.LegR, "LegMesh", new Vector3(0.0f, -0.16f, 0.0f), 0.085f, 0.36f, Lit(ColSuit));
        AddBox(rig.LegR, "Boot", new Vector3(0.0f, -0.305f, 0.05f), new Vector3(0.18f, 0.10f, 0.28f), Lit(boot));
        return rig;
    }

    private void PoseRig(Rig rig, Vector3 position, float yaw, float time, float walkPhase, float moveBlend, bool grounded, float verticalVelocity)
    {
        rig.Root.Position = position;
        rig.Root.Rotation = new Vector3(0.0f, yaw, 0.0f);
        if (!grounded)
        {
            float fall = Mathf.Clamp(-verticalVelocity / 6.0f, 0.0f, 1.0f);
            rig.LegL.Rotation = new Vector3(Mathf.Lerp(0.55f, -0.18f, fall), 0.0f, 0.0f);
            rig.LegR.Rotation = new Vector3(Mathf.Lerp(-0.35f, 0.22f, fall), 0.0f, 0.0f);
            rig.ArmL.Rotation = new Vector3(Mathf.Lerp(-2.30f, -1.25f, fall), 0.0f, -0.55f + (0.30f * fall));
            rig.ArmR.Rotation = new Vector3(Mathf.Lerp(-2.30f, -1.25f, fall), 0.0f, 0.55f - (0.30f * fall));
            rig.Torso.Position = new Vector3(0.0f, 0.02f, 0.0f);
            rig.Torso.Rotation = new Vector3(-0.06f + (0.14f * fall), 0.0f, 0.0f);
        }
        else if (moveBlend > 0.03f)
        {
            float m = Mathf.Clamp(moveBlend, 0.0f, 1.25f);
            float s = Mathf.Sin(walkPhase);
            float c = Mathf.Cos(walkPhase);
            rig.LegL.Rotation = new Vector3(s * 0.66f * m, 0.0f, 0.0f);
            rig.LegR.Rotation = new Vector3(-s * 0.66f * m, 0.0f, 0.0f);
            rig.ArmL.Rotation = new Vector3(-s * 0.58f * m, 0.0f, -0.20f);
            rig.ArmR.Rotation = new Vector3(s * 0.58f * m, 0.0f, 0.20f);
            rig.Torso.Position = new Vector3(0.0f, 0.035f * Mathf.Abs(c) * m, 0.0f);
            float lean = (0.11f + (0.04f * Mathf.Max(0.0f, m - 1.0f))) * Mathf.Min(1.0f, m);
            rig.Torso.Rotation = new Vector3(lean, 0.0f, s * 0.055f * m);
        }
        else
        {
            float bob = 0.03f * Mathf.Sin(time * 2.4f);
            float sway = Mathf.Sin(time * 2.0f);
            rig.LegL.Rotation = Vector3.Zero;
            rig.LegR.Rotation = Vector3.Zero;
            rig.ArmL.Rotation = new Vector3(sway * 0.10f, 0.0f, -0.20f);
            rig.ArmR.Rotation = new Vector3(-sway * 0.10f, 0.0f, 0.20f);
            rig.Torso.Position = new Vector3(0.0f, bob, 0.0f);
            rig.Torso.Rotation = new Vector3(0.015f * sway, 0.0f, 0.02f * sway);
        }

        bool lightOn = Mathf.Sin(time * 6.5f) > -0.25f;
        rig.AntennaLight.Scale = lightOn ? Vector3.One : new Vector3(1.0f, 0.35f, 1.0f);
    }

    private void UpdateCamera(float dt, bool snap = false)
    {
        if (_cameraRig == null || _player == null)
        {
            return;
        }

        // Переход вида, безопасная дистанция и трансформация камеры — в ShipInteriorCameraRig
        // (чистая математика — WalkCameraModel).
        _cameraRig.Advance(dt, _player.Position, snap);
    }

    // ---------------------------------------------------------------------------------------------
    // Геометрия отсеков
    // ---------------------------------------------------------------------------------------------

    private void BuildFloorCollider()
    {
        AddColliderBox(_world, "ShipFloorCollider", new Vector3(0.2f, -0.25f, -1.0f), new Vector3(12.4f, 0.5f, 17.6f));
    }

    private void BuildRoomShell(string name, float x0, float x1, float z0, float z1, Color floorColor)
    {
        float cx = (x0 + x1) * 0.5f;
        float cz = (z0 + z1) * 0.5f;
        float sx = x1 - x0;
        float sz = z1 - z0;
        AddVisualBox(_world, name + "_Floor", new Vector3(cx, -0.04f, cz), new Vector3(sx + WallThickness, 0.08f, sz + WallThickness), Lit(floorColor));
        AddVisualBox(_world, name + "_Ceiling", new Vector3(cx, WallHeight + 0.05f, cz), new Vector3(sx + WallThickness, 0.10f, sz + WallThickness), Lit(ColCeiling));
        // Коллайдер потолка отсека: сфера камеры не должна проходить выше обшивки и видеть космос.
        AddColliderBox(_world, name + "_CeilingCollider", new Vector3(cx, WallHeight + 0.05f, cz), new Vector3(sx + WallThickness, 0.10f, sz + WallThickness));
    }

    private void BuildCockpit()
    {
        BuildRoomShell("CockpitShell", -2.6f, 2.6f, -9.0f, -4.0f, ColFloorCockpit);

        // Северная стена с панорамным иллюминатором (проём x[-2.2;2.2], y[0.9;2.2]).
        BuildWallX("CockpitWindowWall", -9.0f, -2.6f, 2.6f, WallHeight, Lit(ColHull),
            new WallOpening(-2.2f, 2.2f, 0.9f, 2.2f));
        AddColliderBox(_world, "CockpitGlassCollider", new Vector3(0.0f, 1.55f, -9.0f), new Vector3(4.4f, 1.3f, 0.12f));
        Material frameMat = Lit(ColHullDark);
        AddBox(_world, "WindowMullionL", new Vector3(-0.95f, 1.55f, -8.86f), new Vector3(0.07f, 1.3f, 0.10f), frameMat);
        AddBox(_world, "WindowMullionR", new Vector3(0.95f, 1.55f, -8.86f), new Vector3(0.07f, 1.3f, 0.10f), frameMat);
        AddBox(_world, "WindowRailBottom", new Vector3(0.0f, 0.94f, -8.86f), new Vector3(4.4f, 0.07f, 0.14f), frameMat);
        AddBox(_world, "WindowRailTop", new Vector3(0.0f, 2.16f, -8.86f), new Vector3(4.4f, 0.07f, 0.14f), frameMat);

        BuildWallZ("CockpitWestWall", -2.6f, -9.0f, -4.0f, WallHeight, Lit(ColHull));
        BuildWallZ("CockpitEastWall", 2.6f, -9.0f, -4.0f, WallHeight, Lit(ColHull));
        BuildWallX("CockpitSouthWall", -4.0f, -2.6f, 2.6f, WallHeight, Lit(ColHull),
            new WallOpening(-1.0f, 1.0f, 0.0f, DoorTop));

        // Приборная панель у иллюминатора.
        AddSolidBox(_world, "CockpitConsole", new Vector3(0.0f, 0.40f, -8.62f), new Vector3(3.9f, 0.80f, 0.48f), Lit(ColHullDark));
        AddVisualBox(_world, "CockpitConsoleTop", new Vector3(0.0f, 0.84f, -8.56f), new Vector3(3.5f, 0.08f, 0.46f), Lit(ColHullLight), new Vector3(-16.0f, 0.0f, 0.0f));
        AddVisualBox(_world, "CockpitScreenBack", new Vector3(0.0f, 1.04f, -8.33f), new Vector3(2.9f, 0.42f, 0.05f), Lit(ColHullDark));
        AddVisualBox(_world, "CockpitScreenCyan", new Vector3(-0.95f, 1.04f, -8.29f), new Vector3(0.78f, 0.30f, 0.03f), Unshaded(new Color(0.22f, 0.85f, 0.95f)));
        AddVisualBox(_world, "CockpitScreenGreen", new Vector3(0.0f, 1.04f, -8.29f), new Vector3(0.78f, 0.30f, 0.03f), Unshaded(new Color(0.35f, 0.95f, 0.45f)));
        AddVisualBox(_world, "CockpitScreenAmber", new Vector3(0.95f, 1.04f, -8.29f), new Vector3(0.78f, 0.30f, 0.03f), Unshaded(ColAmber));
        for (int i = 0; i < 6; i++)
        {
            float x = -1.25f + (i * 0.5f);
            AddVisualBox(_world, $"CockpitButton{i}", new Vector3(x, 0.89f, -8.38f), new Vector3(0.14f, 0.04f, 0.10f), Unshaded(i % 2 == 0 ? ColOrange : ColCyan));
        }

        // Кресло пилота (спинка к корме, лицом к иллюминатору).
        AddSolidBox(_world, "PilotSeatBase", new Vector3(0.0f, 0.24f, -7.46f), new Vector3(0.82f, 0.48f, 0.80f), Lit(ColHullDark));
        AddSolidBox(_world, "PilotSeatCushion", new Vector3(0.0f, 0.60f, -7.42f), new Vector3(0.72f, 0.16f, 0.68f), Lit(ColSuitDark));
        AddSolidBox(_world, "PilotSeatBack", new Vector3(0.0f, 1.00f, -7.80f), new Vector3(0.72f, 0.82f, 0.16f), Lit(ColHullLight));
        AddVisualBox(_world, "PilotSeatHeadrest", new Vector3(0.0f, 1.48f, -7.82f), new Vector3(0.42f, 0.22f, 0.14f), Lit(ColSuitDark));
        AddVisualBox(_world, "PilotArmL", new Vector3(-0.45f, 0.82f, -7.42f), new Vector3(0.12f, 0.08f, 0.56f), Lit(ColHullDark));
        AddVisualBox(_world, "PilotArmR", new Vector3(0.45f, 0.82f, -7.42f), new Vector3(0.12f, 0.08f, 0.56f), Lit(ColHullDark));
        AddVisualBox(_world, "PilotStick", new Vector3(0.0f, 0.98f, -7.02f), new Vector3(0.06f, 0.26f, 0.06f), Lit(ColHullLight));
        AddVisualBox(_world, "PilotStickGrip", new Vector3(0.0f, 1.12f, -7.02f), new Vector3(0.14f, 0.08f, 0.14f), Unshaded(ColOrange));

        // Боковые приборные тумбы.
        AddSolidBox(_world, "CockpitCabinetL", new Vector3(-2.10f, 0.34f, -6.7f), new Vector3(0.62f, 0.68f, 1.7f), Lit(ColHullDark));
        AddSolidBox(_world, "CockpitCabinetR", new Vector3(2.10f, 0.34f, -6.7f), new Vector3(0.62f, 0.68f, 1.7f), Lit(ColHullDark));
        AddVisualBox(_world, "CockpitCabinetStripL", new Vector3(-1.78f, 0.56f, -6.7f), new Vector3(0.03f, 0.08f, 1.3f), Unshaded(ColCyan));
        AddVisualBox(_world, "CockpitCabinetStripR", new Vector3(1.78f, 0.56f, -6.7f), new Vector3(0.03f, 0.08f, 1.3f), Unshaded(ColCyan));

        AddOmniLight(_world, "CockpitLightMain", new Vector3(0.0f, 2.30f, -6.4f), new Color(0.50f, 0.76f, 1.0f), 1.30f, 6.0f);
        AddOmniLight(_world, "CockpitLightConsole", new Vector3(0.0f, 1.35f, -8.0f), new Color(0.35f, 0.85f, 0.95f), 0.65f, 3.2f);
        AddVisualBox(_world, "CockpitCeilingLamp", new Vector3(0.0f, 2.58f, -6.4f), new Vector3(1.6f, 0.04f, 0.16f), Unshaded(new Color(0.65f, 0.85f, 1.0f)));
    }

    private void BuildCorridor()
    {
        BuildRoomShell("CorridorShell", -1.0f, 1.0f, -4.0f, 4.2f, ColFloorCorridor);

        BuildWallZ("CorridorWestWall", -1.0f, -4.0f, 4.2f, WallHeight, Lit(ColHull),
            new WallOpening(-3.1f, -1.3f, 0.0f, DoorTop));
        BuildWallZ("CorridorEastWall", 1.0f, -4.0f, 4.2f, WallHeight, Lit(ColHull),
            new WallOpening(-3.1f, -1.3f, 0.0f, DoorTop),
            new WallOpening(1.1f, 2.9f, 0.0f, DoorTop));
        BuildWallX("CorridorSouthWall", 4.2f, -1.0f, 1.0f, WallHeight, Lit(ColHull),
            new WallOpening(-0.85f, 0.85f, 0.0f, DoorTop));

        // Потолочные лампы; направляющие, полосы и трубы строятся из ShipInteriorDecorCatalog (BuildDecorLines).
        AddVisualBox(_world, "CorridorCeilingLampA", new Vector3(0.0f, 2.58f, -2.2f), new Vector3(0.42f, 0.04f, 0.14f), Unshaded(new Color(0.70f, 0.88f, 1.0f)));
        AddVisualBox(_world, "CorridorCeilingLampB", new Vector3(0.0f, 2.58f, 0.6f), new Vector3(0.42f, 0.04f, 0.14f), Unshaded(new Color(0.70f, 0.88f, 1.0f)));
        AddVisualBox(_world, "CorridorCeilingLampC", new Vector3(0.0f, 2.58f, 3.0f), new Vector3(0.42f, 0.04f, 0.14f), Unshaded(new Color(0.70f, 0.88f, 1.0f)));

        AddOmniLight(_world, "CorridorLightA", new Vector3(0.0f, 2.25f, -2.4f), new Color(0.58f, 0.80f, 1.0f), 1.05f, 4.6f);
        AddOmniLight(_world, "CorridorLightB", new Vector3(0.0f, 2.25f, 1.4f), new Color(0.58f, 0.80f, 1.0f), 1.05f, 4.6f);
    }

    private void BuildCrewQuarters()
    {
        BuildRoomShell("CrewShell", -5.2f, -1.0f, -4.0f, 0.0f, ColFloorCrew);

        BuildWallX("CrewNorthWall", -4.0f, -5.2f, -1.0f, WallHeight, Lit(ColHull));
        BuildWallZ("CrewWestWall", -5.2f, -4.0f, 0.0f, WallHeight, Lit(ColHull));
        BuildWallX("CrewSouthWall", 0.0f, -5.2f, -1.0f, WallHeight, Lit(ColHull));

        // Двухъярусная койка вдоль западной стены.
        AddSolidBox(_world, "BunkBase", new Vector3(-4.75f, 0.28f, -2.0f), new Vector3(0.82f, 0.56f, 2.0f), Lit(ColHullDark));
        AddSolidBox(_world, "BunkTop", new Vector3(-4.75f, 1.42f, -2.0f), new Vector3(0.82f, 0.12f, 2.0f), Lit(ColHullLight));
        AddVisualBox(_world, "BunkMattressLow", new Vector3(-4.75f, 0.64f, -2.0f), new Vector3(0.74f, 0.14f, 1.86f), Lit(ColTeal));
        AddVisualBox(_world, "BunkBlanketLow", new Vector3(-4.75f, 0.73f, -1.62f), new Vector3(0.72f, 0.08f, 0.9f), Lit(ColOrange));
        AddVisualBox(_world, "BunkPillowLow", new Vector3(-4.75f, 0.76f, -2.72f), new Vector3(0.5f, 0.12f, 0.34f), Lit(new Color(0.86f, 0.88f, 0.92f)));
        AddVisualBox(_world, "BunkMattressTop", new Vector3(-4.75f, 1.53f, -2.0f), new Vector3(0.74f, 0.12f, 1.86f), Lit(ColTeal));
        AddVisualBox(_world, "BunkPillowTop", new Vector3(-4.75f, 1.63f, -2.72f), new Vector3(0.5f, 0.12f, 0.34f), Lit(new Color(0.86f, 0.88f, 0.92f)));
        AddVisualBox(_world, "BunkLadderRail", new Vector3(-4.30f, 0.9f, -2.64f), new Vector3(0.05f, 1.1f, 0.05f), Lit(ColHullLight));
        for (int i = 0; i < 3; i++)
        {
            AddVisualBox(_world, $"BunkRung{i}", new Vector3(-4.30f, 0.45f + (i * 0.32f), -2.64f), new Vector3(0.05f, 0.04f, 0.30f), Lit(ColHullLight));
        }

        // Шкафчики на северной стене.
        for (int i = 0; i < 2; i++)
        {
            float x = -3.55f + (i * 0.62f);
            AddSolidBox(_world, $"CrewLocker{i}", new Vector3(x, 0.95f, -3.72f), new Vector3(0.56f, 1.9f, 0.40f), Lit(ColHullDark));
            AddVisualBox(_world, $"CrewLockerVent{i}", new Vector3(x, 1.52f, -3.50f), new Vector3(0.34f, 0.10f, 0.03f), Unshaded(new Color(0.05f, 0.08f, 0.13f)));
            AddVisualBox(_world, $"CrewLockerHandle{i}", new Vector3(x + 0.18f, 1.02f, -3.50f), new Vector3(0.04f, 0.16f, 0.04f), Unshaded(ColAmber));
        }

        // Стол экипажа у южной стены.
        AddSolidBox(_world, "CrewTableTop", new Vector3(-2.25f, 0.42f, -0.42f), new Vector3(1.2f, 0.08f, 0.62f), Lit(ColHullLight));
        AddSolidBox(_world, "CrewTableLeg", new Vector3(-2.25f, 0.20f, -0.42f), new Vector3(0.16f, 0.40f, 0.16f), Lit(ColHullDark));
        AddVisualBox(_world, "CrewStarmap", new Vector3(-2.5f, 0.465f, -0.42f), new Vector3(0.42f, 0.02f, 0.32f), Unshaded(new Color(0.15f, 0.35f, 0.58f)), new Vector3(0.0f, 14.0f, 0.0f));
        AddCylinder(_world, "CrewMug", new Vector3(-1.85f, 0.54f, -0.5f), 0.06f, 0.05f, 0.14f, Unshaded(ColOrange), 8);
        AddVisualBox(_world, "CrewLamp", new Vector3(-3.60f, 1.75f, -3.90f), new Vector3(0.5f, 0.06f, 0.10f), Unshaded(new Color(1.0f, 0.78f, 0.48f)));
        AddOmniLight(_world, "CrewLight", new Vector3(-3.2f, 2.20f, -1.8f), new Color(1.0f, 0.74f, 0.48f), 1.20f, 5.0f);
    }

    private void BuildCargoHold()
    {
        BuildRoomShell("CargoShell", 1.0f, 5.6f, -4.0f, -0.6f, ColFloorCargo);

        BuildWallX("CargoNorthWall", -4.0f, 1.0f, 5.6f, WallHeight, Lit(ColHull));
        BuildWallZ("CargoEastWall", 5.6f, -4.0f, -0.6f, WallHeight, Lit(ColHull));
        BuildWallX("CargoSouthWall", -0.6f, 1.0f, 5.6f, WallHeight, Lit(ColHull));

        // Ящик с личными вещами (интерактивная точка lore_crate).
        AddSolidBox(_world, "LoreCrate", new Vector3(1.6f, 0.5f, -3.5f), new Vector3(1.0f, 1.0f, 0.95f), Lit(new Color(0.72f, 0.46f, 0.20f)));
        AddVisualBox(_world, "LoreCrateLid", new Vector3(1.6f, 1.02f, -3.5f), new Vector3(1.04f, 0.08f, 0.99f), Lit(ColHullDark));
        AddVisualBox(_world, "LoreCrateBand", new Vector3(1.6f, 0.52f, -3.01f), new Vector3(0.14f, 1.0f, 0.03f), Unshaded(ColAmber));
        // Контейнеры и грузовые ящики вдоль стен.
        AddSolidBox(_world, "ContainerTeal", new Vector3(3.6f, 0.65f, -3.55f), new Vector3(1.5f, 1.3f, 0.8f), Lit(ColTeal));
        AddVisualBox(_world, "ContainerTealRibA", new Vector3(3.2f, 0.65f, -3.14f), new Vector3(0.08f, 1.3f, 0.03f), Lit(ColHullDark));
        AddVisualBox(_world, "ContainerTealRibB", new Vector3(4.0f, 0.65f, -3.14f), new Vector3(0.08f, 1.3f, 0.03f), Lit(ColHullDark));
        AddSolidBox(_world, "ContainerOrange", new Vector3(3.5f, 1.66f, -3.55f), new Vector3(1.1f, 0.70f, 0.7f), Lit(ColOrange));
        AddSolidBox(_world, "ContainerBlue", new Vector3(4.85f, 0.62f, -3.5f), new Vector3(0.9f, 1.24f, 0.9f), Lit(ColHullLight));
        AddSolidBox(_world, "CargoCrateGreen", new Vector3(2.0f, 0.34f, -0.98f), new Vector3(0.70f, 0.68f, 0.52f), Lit(new Color(0.30f, 0.48f, 0.26f)));
        AddSolidBox(_world, "CargoCrateGrey", new Vector3(2.86f, 0.40f, -0.98f), new Vector3(0.82f, 0.80f, 0.56f), Lit(ColHullLight));
        AddVisualBox(_world, "CargoStripeA", new Vector3(2.0f, 0.50f, -0.71f), new Vector3(0.50f, 0.10f, 0.03f), Unshaded(ColAmber));
        AddVisualBox(_world, "CargoStripeB", new Vector3(2.86f, 0.58f, -0.69f), new Vector3(0.56f, 0.10f, 0.03f), Unshaded(ColOrange));

        // Терминал трюма на восточной стене (экран смотрит в отсек, на -X).
        AddSolidBox(_world, "CargoTerminalBody", new Vector3(5.35f, 0.75f, -2.1f), new Vector3(0.44f, 1.50f, 1.05f), Lit(ColHullDark));
        AddVisualBox(_world, "CargoTerminalScreen", new Vector3(5.11f, 1.15f, -2.1f), new Vector3(0.04f, 0.46f, 0.74f), Unshaded(new Color(0.25f, 0.95f, 0.50f)));
        AddVisualBox(_world, "CargoTerminalKeys", new Vector3(5.11f, 0.82f, -2.1f), new Vector3(0.05f, 0.10f, 0.66f), Unshaded(new Color(0.08f, 0.12f, 0.16f)));
        AddVisualBox(_world, "CargoTerminalLed", new Vector3(5.10f, 1.45f, -1.76f), new Vector3(0.04f, 0.07f, 0.07f), Unshaded(ColAmber));
        AddOmniLight(_world, "CargoLight", new Vector3(3.2f, 2.25f, -2.2f), new Color(1.0f, 0.76f, 0.46f), 1.20f, 5.4f);
        AddOmniLight(_world, "CargoTerminalLight", new Vector3(4.75f, 1.25f, -2.1f), new Color(0.30f, 0.95f, 0.50f), 0.55f, 2.6f);
        AddVisualBox(_world, "CargoCeilingLamp", new Vector3(3.3f, 2.58f, -2.2f), new Vector3(1.2f, 0.04f, 0.16f), Unshaded(new Color(1.0f, 0.80f, 0.55f)));
    }

    private void BuildEngineering()
    {
        BuildRoomShell("EngineeringShell", 1.0f, 5.6f, -0.6f, 4.2f, ColFloorEngineering);

        BuildWallZ("EngineeringEastWall", 5.6f, -0.6f, 4.2f, WallHeight, Lit(ColHull));
        BuildWallX("EngineeringSouthWall", 4.2f, 1.0f, 5.6f, WallHeight, Lit(ColHull));

        // Реактор в юго-восточном углу: корпус, светящееся ядро, крышки, трубы.
        AddMesh(_world, "ReactorHousing", new CylinderMesh { TopRadius = 0.72f, BottomRadius = 0.78f, Height = 1.8f, RadialSegments = 10, Rings = 2 },
            Lit(ColHullDark), new Vector3(3.8f, 0.95f, 3.15f));
        _reactorCore = AddMesh(_world, "ReactorCore", new CylinderMesh { TopRadius = 0.40f, BottomRadius = 0.40f, Height = 1.1f, RadialSegments = 10, Rings = 2 },
            Lit(new Color(0.20f, 0.78f, 1.0f), 2.2f), new Vector3(3.8f, 0.95f, 3.15f));
        AddMesh(_world, "ReactorCapTop", new CylinderMesh { TopRadius = 0.82f, BottomRadius = 0.82f, Height = 0.16f, RadialSegments = 10, Rings = 1 },
            Lit(ColHullLight), new Vector3(3.8f, 1.90f, 3.15f));
        AddMesh(_world, "ReactorBase", new CylinderMesh { TopRadius = 0.86f, BottomRadius = 0.90f, Height = 0.20f, RadialSegments = 10, Rings = 1 },
            Lit(ColHullLight), new Vector3(3.8f, 0.10f, 3.15f));
        AddColliderBox(_world, "ReactorCollider", new Vector3(3.8f, 0.95f, 3.15f), new Vector3(1.15f, 1.9f, 1.15f));
        AddVisualBox(_world, "ReactorHazardStrip", new Vector3(3.8f, 0.012f, 2.25f), new Vector3(2.2f, 0.024f, 0.14f), Unshaded(ColAmber));

        // Инженерный пульт на восточной стене.
        AddSolidBox(_world, "EngConsoleBody", new Vector3(5.32f, 0.80f, 1.4f), new Vector3(0.46f, 1.60f, 1.15f), Lit(ColHullDark));
        AddVisualBox(_world, "EngConsoleScreenA", new Vector3(5.08f, 1.28f, 1.16f), new Vector3(0.04f, 0.40f, 0.42f), Unshaded(ColAmber));
        AddVisualBox(_world, "EngConsoleScreenB", new Vector3(5.08f, 1.28f, 1.64f), new Vector3(0.04f, 0.40f, 0.42f), Unshaded(new Color(0.25f, 0.80f, 1.0f)));
        AddVisualBox(_world, "EngConsoleKeys", new Vector3(5.08f, 0.90f, 1.4f), new Vector3(0.05f, 0.10f, 0.78f), Unshaded(new Color(0.08f, 0.12f, 0.16f)));
        // Щиток на южной стене и ящик с инструментами.
        AddVisualBox(_world, "EngBreakerPanel", new Vector3(2.2f, 1.35f, 4.07f), new Vector3(1.3f, 1.0f, 0.12f), Lit(ColHullDark));
        for (int i = 0; i < 4; i++)
        {
            AddVisualBox(_world, $"EngBreaker{i}", new Vector3(1.78f + (i * 0.28f), 1.42f, 3.99f), new Vector3(0.12f, 0.22f, 0.04f), Unshaded(i == 1 ? ColRed : ColGreen));
        }

        AddSolidBox(_world, "EngToolCrate", new Vector3(2.2f, 0.32f, 0.25f), new Vector3(0.86f, 0.64f, 0.52f), Lit(new Color(0.55f, 0.20f, 0.16f)));
        AddVisualBox(_world, "EngToolCrateHandle", new Vector3(2.2f, 0.70f, 0.25f), new Vector3(0.40f, 0.08f, 0.08f), Lit(ColHullDark));

        _reactorLight = AddOmniLight(_world, "ReactorLight", new Vector3(3.3f, 1.6f, 2.3f), new Color(0.25f, 0.75f, 1.0f), 1.40f, 5.0f);
        AddOmniLight(_world, "EngineeringLight", new Vector3(2.6f, 2.25f, 1.4f), new Color(0.62f, 0.82f, 1.0f), 1.05f, 5.4f);
        AddVisualBox(_world, "EngineeringCeilingLamp", new Vector3(2.6f, 2.58f, 1.4f), new Vector3(1.1f, 0.04f, 0.16f), Unshaded(new Color(0.70f, 0.86f, 1.0f)));
    }

    private void BuildAirlock()
    {
        BuildRoomShell("AirlockShell", -1.6f, 1.6f, 4.2f, 7.0f, ColFloorAirlock);

        BuildWallZ("AirlockWestWall", -1.6f, 4.2f, 7.0f, WallHeight, Lit(ColHull));
        BuildWallZ("AirlockEastWall", 1.6f, 4.2f, 7.0f, WallHeight, Lit(ColHull));
        BuildWallX("AirlockSouthWall", 7.0f, -1.6f, 1.6f, WallHeight, Lit(ColHull));
        BuildWallX("AirlockNorthWallL", 4.2f, -1.6f, -1.0f, WallHeight, Lit(ColHull));
        BuildWallX("AirlockNorthWallR", 4.2f, 1.0f, 1.6f, WallHeight, Lit(ColHull));

        // Створки шлюза на южной стене.
        AddSolidBox(_world, "AirlockDoorL", new Vector3(-0.56f, 0.95f, 6.84f), new Vector3(1.02f, 1.90f, 0.14f), Lit(ColHullLight));
        AddSolidBox(_world, "AirlockDoorR", new Vector3(0.56f, 0.95f, 6.84f), new Vector3(1.02f, 1.90f, 0.14f), Lit(ColHullLight));
        AddVisualBox(_world, "AirlockDoorStripeL", new Vector3(-0.56f, 0.30f, 6.76f), new Vector3(0.90f, 0.16f, 0.03f), Unshaded(ColAmber));
        AddVisualBox(_world, "AirlockDoorStripeR", new Vector3(0.56f, 0.30f, 6.76f), new Vector3(0.90f, 0.16f, 0.03f), Unshaded(ColAmber));
        AddMesh(_world, "AirlockPortholeL", new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.13f, Height = 0.04f, RadialSegments = 10, Rings = 1 },
            Unshaded(new Color(0.05f, 0.12f, 0.22f)), new Vector3(-0.56f, 1.35f, 6.75f), new Vector3(90.0f, 0.0f, 0.0f));
        AddMesh(_world, "AirlockPortholeR", new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.13f, Height = 0.04f, RadialSegments = 10, Rings = 1 },
            Unshaded(new Color(0.05f, 0.12f, 0.22f)), new Vector3(0.56f, 1.35f, 6.75f), new Vector3(90.0f, 0.0f, 0.0f));
        AddMesh(_world, "AirlockWheel", new TorusMesh { InnerRadius = 0.14f, OuterRadius = 0.22f, Rings = 12, RingSegments = 6 },
            Lit(ColOrange), new Vector3(0.0f, 1.02f, 6.72f), new Vector3(90.0f, 0.0f, 0.0f));
        AddVisualBox(_world, "AirlockWheelSpokeV", new Vector3(0.0f, 1.02f, 6.72f), new Vector3(0.05f, 0.34f, 0.04f), Lit(ColOrange));
        AddVisualBox(_world, "AirlockWheelSpokeH", new Vector3(0.0f, 1.02f, 6.72f), new Vector3(0.34f, 0.05f, 0.04f), Lit(ColOrange));

        // Лампа шлюза (цвет обновляется из UpdateDockState).
        _airlockLampMaterial = new StandardMaterial3D
        {
            AlbedoColor = ColRed,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        AddSphere(_world, "AirlockLamp", new Vector3(0.0f, 2.16f, 6.78f), 0.11f, _airlockLampMaterial, 10, 5);
        _airlockLampLight = AddOmniLight(_world, "AirlockLampLight", new Vector3(0.0f, 2.05f, 6.45f), ColRed, 0.70f, 3.0f);

        // Скафандровые шкафчики по бокам.
        AddSolidBox(_world, "AirlockSuitLockerL", new Vector3(-1.30f, 0.95f, 5.55f), new Vector3(0.40f, 1.90f, 0.75f), Lit(ColHullDark));
        AddSolidBox(_world, "AirlockSuitLockerR", new Vector3(1.30f, 0.95f, 5.55f), new Vector3(0.40f, 1.90f, 0.75f), Lit(ColHullDark));
        AddVisualBox(_world, "AirlockSuitMarkL", new Vector3(-1.08f, 1.25f, 5.55f), new Vector3(0.03f, 0.36f, 0.34f), Unshaded(new Color(0.25f, 0.65f, 0.72f)));
        AddVisualBox(_world, "AirlockSuitMarkR", new Vector3(1.08f, 1.25f, 5.55f), new Vector3(0.03f, 0.36f, 0.34f), Unshaded(new Color(0.25f, 0.65f, 0.72f)));

        AddOmniLight(_world, "AirlockLight", new Vector3(0.0f, 2.20f, 5.5f), new Color(0.58f, 0.88f, 0.78f), 1.05f, 4.6f);
        AddVisualBox(_world, "AirlockFloorStripe", new Vector3(0.0f, 0.012f, 6.15f), new Vector3(2.4f, 0.024f, 0.16f), Unshaded(ColAmber));
    }

    // ---------------------------------------------------------------------------------------------
    // Декоративная разметка: линии/трубы, таблички, дверные рамы и створки
    // ---------------------------------------------------------------------------------------------

    private void BuildDecorLines()
    {
        foreach (ShipInteriorLine line in ShipInteriorDecorCatalog.Lines)
        {
            AddVisualBox(
                _world,
                line.Id,
                new Vector3(line.X, line.Y, line.Z),
                new Vector3(line.SizeX, line.SizeY, line.SizeZ),
                LineMaterial(line.Style));
        }
    }

    private Material LineMaterial(ShipInteriorLineStyle style) => style switch
    {
        ShipInteriorLineStyle.HullLight => Lit(ColHullLight),
        ShipInteriorLineStyle.CyanPipe => Unshaded(new Color(0.20f, 0.60f, 0.70f)),
        ShipInteriorLineStyle.RustPipe => Lit(new Color(0.55f, 0.25f, 0.20f)),
        ShipInteriorLineStyle.TealPipe => Lit(new Color(0.20f, 0.50f, 0.56f)),
        ShipInteriorLineStyle.OrangeGuide => Unshaded(ColOrange),
        ShipInteriorLineStyle.CyanGuide => Unshaded(ColCyan),
        _ => Lit(new Color(0.26f, 0.44f, 0.62f)),
    };

    private void BuildDecorLabels()
    {
        foreach (ShipInteriorLabel label in ShipInteriorDecorCatalog.Labels)
        {
            Vector3? rotation = Math.Abs(label.YawDegrees) > 0.001f
                ? new Vector3(0.0f, label.YawDegrees, 0.0f)
                : null;
            AddLabel3D(
                _world,
                label.Id,
                new Vector3(label.X, label.Y, label.Z),
                label.Text,
                label.FontSize,
                label.PixelSize,
                LabelColor(label.Style),
                rotation);
        }
    }

    private Color LabelColor(ShipInteriorLabelStyle style) => style switch
    {
        ShipInteriorLabelStyle.Cyan => ColCyan,
        ShipInteriorLabelStyle.Amber => ColAmber,
        ShipInteriorLabelStyle.Orange => ColOrange,
        ShipInteriorLabelStyle.Green => ColGreen,
        ShipInteriorLabelStyle.Warm => new Color(1.0f, 0.80f, 0.55f),
        _ => new Color(0.15f, 0.10f, 0.05f),
    };

    private void BuildDoorways()
    {
        foreach (ShipInteriorDoorway doorway in ShipInteriorDecorCatalog.Doorways)
        {
            BuildDoorway(doorway);
        }
    }

    /// <summary>
    /// Визуальная рама и припаркованные открытые створки дверного проёма (без коллайдеров):
    /// проход, триггеры и интерактивные точки остаются прежними.
    /// </summary>
    private void BuildDoorway(ShipInteriorDoorway doorway)
    {
        bool acrossX = doorway.Axis == ShipInteriorWallAxis.AcrossX;
        Material frameMaterial = Lit(ColHullLight);
        Material darkMaterial = Lit(ColHullDark);
        Material panelMaterial = Lit(new Color(0.14f, 0.19f, 0.28f));
        Material accentMaterial = Unshaded(ColAmber);
        Material slitMaterial = Unshaded(ColCyan);

        Vector3 Point(float along, float y, float normal) => acrossX
            ? new Vector3(along, y, normal)
            : new Vector3(normal, y, along);
        Vector3 Size(float along, float y, float normal) => acrossX
            ? new Vector3(along, y, normal)
            : new Vector3(normal, y, along);

        float span = doorway.OpeningMax - doorway.OpeningMin;
        float centerAlong = (doorway.OpeningMin + doorway.OpeningMax) * 0.5f;
        float frameWidth = ShipInteriorDecorCatalog.FrameWidth;
        float frameDepth = ShipInteriorDecorCatalog.FrameDepth;
        float wallThickness = ShipInteriorDecorCatalog.WallThickness;
        float leafThickness = ShipInteriorDecorCatalog.LeafThickness;
        string id = doorway.Id;

        AddVisualBox(_world, id + "_FrameJambA", Point(doorway.OpeningMin - (frameWidth * 0.5f), doorway.OpeningTop * 0.5f, doorway.Plane),
            Size(frameWidth, doorway.OpeningTop, frameDepth), frameMaterial);
        AddVisualBox(_world, id + "_FrameJambB", Point(doorway.OpeningMax + (frameWidth * 0.5f), doorway.OpeningTop * 0.5f, doorway.Plane),
            Size(frameWidth, doorway.OpeningTop, frameDepth), frameMaterial);
        AddVisualBox(_world, id + "_FrameLintel", Point(centerAlong, doorway.OpeningTop + (frameWidth * 0.5f), doorway.Plane),
            Size(span + (frameWidth * 2.0f), frameWidth, frameDepth), frameMaterial);
        AddVisualBox(_world, id + "_FrameAccent", Point(centerAlong, doorway.OpeningTop + frameWidth - 0.02f, doorway.Plane),
            Size(span + (frameWidth * 2.0f), 0.035f, frameDepth + 0.03f), accentMaterial);
        AddVisualBox(_world, id + "_Threshold", Point(centerAlong, 0.01f, doorway.Plane),
            Size(span, 0.02f, frameDepth * 0.85f), darkMaterial);

        float leafHeight = Math.Max(0.1f, doorway.OpeningTop - 0.06f);
        float leafCenterY = 0.02f + (leafHeight * 0.5f);
        float normalCenter = doorway.Plane
            + (doorway.LeafSide * ((wallThickness * 0.5f) + ShipInteriorDecorCatalog.LeafWallClearance + (leafThickness * 0.5f)));
        float panelNormal = normalCenter + (doorway.LeafSide * ((leafThickness * 0.5f) + 0.012f));
        float[] alongCenters =
        {
            doorway.OpeningMin - frameWidth - (doorway.LeafWidth * 0.5f),
            doorway.OpeningMax + frameWidth + (doorway.LeafWidth * 0.5f),
        };
        string[] suffixes = { "A", "B" };
        for (int i = 0; i < 2; i++)
        {
            float along = alongCenters[i];
            string suffix = suffixes[i];
            AddVisualBox(_world, $"{id}_Leaf{suffix}", Point(along, leafCenterY, normalCenter),
                Size(doorway.LeafWidth, leafHeight, leafThickness), frameMaterial);
            AddVisualBox(_world, $"{id}_LeafPanel{suffix}", Point(along, leafCenterY + 0.14f, panelNormal),
                Size(doorway.LeafWidth * 0.62f, leafHeight * 0.60f, 0.02f), panelMaterial);
            AddVisualBox(_world, $"{id}_LeafStripe{suffix}", Point(along, 0.34f, panelNormal),
                Size(doorway.LeafWidth * 0.78f, 0.12f, 0.026f), accentMaterial);
            AddVisualBox(_world, $"{id}_LeafSlit{suffix}", Point(along, leafCenterY + 0.62f, panelNormal),
                Size(doorway.LeafWidth * 0.34f, 0.07f, 0.03f), slitMaterial);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Стеновые хелперы (проёмы и коллайдеры)
    // ---------------------------------------------------------------------------------------------

    private readonly record struct WallOpening(float Min, float Max, float Bottom, float Top);

    private void BuildWallX(string name, float z, float x0, float x1, float height, Material material, params WallOpening[] openings)
    {
        Array.Sort(openings, static (a, b) => a.Min.CompareTo(b.Min));
        float cursor = x0;
        int index = 0;
        foreach (WallOpening opening in openings)
        {
            if (opening.Min > cursor)
            {
                AddWallSegmentX($"{name}_Seg{index}", z, cursor, opening.Min, 0.0f, height, material);
                index++;
            }

            if (opening.Bottom > 0.0f)
            {
                AddWallSegmentX($"{name}_Sill{index}", z, opening.Min, opening.Max, 0.0f, opening.Bottom, material);
                index++;
            }

            if (opening.Top < height)
            {
                AddWallSegmentX($"{name}_Header{index}", z, opening.Min, opening.Max, opening.Top, height, material);
                index++;
            }

            cursor = Math.Max(cursor, opening.Max);
        }

        if (cursor < x1)
        {
            AddWallSegmentX($"{name}_End{index}", z, cursor, x1, 0.0f, height, material);
        }
    }

    private void BuildWallZ(string name, float x, float z0, float z1, float height, Material material, params WallOpening[] openings)
    {
        Array.Sort(openings, static (a, b) => a.Min.CompareTo(b.Min));
        float cursor = z0;
        int index = 0;
        foreach (WallOpening opening in openings)
        {
            if (opening.Min > cursor)
            {
                AddWallSegmentZ($"{name}_Seg{index}", x, cursor, opening.Min, 0.0f, height, material);
                index++;
            }

            if (opening.Bottom > 0.0f)
            {
                AddWallSegmentZ($"{name}_Sill{index}", x, opening.Min, opening.Max, 0.0f, opening.Bottom, material);
                index++;
            }

            if (opening.Top < height)
            {
                AddWallSegmentZ($"{name}_Header{index}", x, opening.Min, opening.Max, opening.Top, height, material);
                index++;
            }

            cursor = Math.Max(cursor, opening.Max);
        }

        if (cursor < z1)
        {
            AddWallSegmentZ($"{name}_End{index}", x, cursor, z1, 0.0f, height, material);
        }
    }

    private void AddWallSegmentX(string name, float z, float x0, float x1, float y0, float y1, Material material)
    {
        if (x1 - x0 <= 0.001f || y1 - y0 <= 0.001f)
        {
            return;
        }

        AddSolidBox(_world, name, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z), new Vector3(x1 - x0, y1 - y0, WallThickness), material);
    }

    private void AddWallSegmentZ(string name, float x, float z0, float z1, float y0, float y1, Material material)
    {
        if (z1 - z0 <= 0.001f || y1 - y0 <= 0.001f)
        {
            return;
        }

        AddSolidBox(_world, name, new Vector3(x, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(WallThickness, y1 - y0, z1 - z0), material);
    }

    // ---------------------------------------------------------------------------------------------
    // Материалы и примитивы
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Накладывает пресеты материалов полёта на интерьер: экраны/пульты — Add (светятся без
    /// расчёта света), панели — Detail (швы и потёртости), ядро реактора — Glow. Каталог тот же,
    /// что у корпуса и станции снаружи, поэтому корабль остаётся одной машиной внутри и снаружи.
    /// </summary>
    private void ApplyMaterialTheme()
    {
        if (_world is null || !GodotObject.IsInstanceValid(_world))
        {
            return;
        }

        bool lowSpec = PlatformProfile.LowSpec;
        int screens = FlightMaterialTheme.ApplyToNamed(
            _world,
            InteriorScreenParts,
            FlightSurfaceKind.InteriorScreen,
            lowSpec,
            _worldSeed);
        int panels = FlightMaterialTheme.ApplyToNamed(
            _world,
            InteriorPanelParts,
            FlightSurfaceKind.InteriorPanel,
            lowSpec,
            _worldSeed);
        bool reactor = FlightMaterialTheme.Apply(
            _reactorCore,
            FlightSurfaceKind.Glow,
            ReactorCoreTint,
            lowSpec,
            _worldSeed);
        Log.Info(
            "ShipInterior",
            $"Пресеты материалов интерьера: экранов {screens}, панелей {panels}, ядро реактора {reactor}, LowSpec {lowSpec}.");
    }

    private StandardMaterial3D Lit(Color color, float emission = 0.0f)
    {
        string key = $"L|{color.ToHtml(false)}|{emission:F2}";
        if (_materials.TryGetValue(key, out StandardMaterial3D? cached))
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

        _materials[key] = material;
        return material;
    }

    private StandardMaterial3D Unshaded(Color color)
    {
        string key = $"U|{color.ToHtml(true)}";
        if (_materials.TryGetValue(key, out StandardMaterial3D? cached))
        {
            return cached;
        }

        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _materials[key] = material;
        return material;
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

    private static MeshInstance3D AddBox(Node3D parent, string name, Vector3 position, Vector3 size, Material material, Vector3? rotationDegrees = null)
    {
        return AddMesh(parent, name, new BoxMesh { Size = size }, material, position, rotationDegrees);
    }

    private MeshInstance3D AddVisualBox(Node3D parent, string name, Vector3 position, Vector3 size, Material material, Vector3? rotationDegrees = null)
    {
        return AddBox(parent, name, position, size, material, rotationDegrees);
    }

    private static MeshInstance3D AddSphere(Node3D parent, string name, Vector3 position, float radius, Material material, int segments = 10, int rings = 5)
    {
        return AddMesh(parent, name, new SphereMesh { Radius = radius, Height = radius * 2.0f, RadialSegments = segments, Rings = rings }, material, position);
    }

    private static MeshInstance3D AddCylinder(Node3D parent, string name, Vector3 position, float topRadius, float bottomRadius, float height, Material material, int segments = 10, Vector3? rotationDegrees = null)
    {
        return AddMesh(parent, name, new CylinderMesh { TopRadius = topRadius, BottomRadius = bottomRadius, Height = height, RadialSegments = segments, Rings = 1 }, material, position, rotationDegrees);
    }

    private static MeshInstance3D AddCapsule(Node3D parent, string name, Vector3 position, float radius, float height, Material material)
    {
        return AddMesh(parent, name, new CapsuleMesh { Radius = radius, Height = height, RadialSegments = 8, Rings = 3 }, material, position);
    }

    private static MeshInstance3D AddTorus(Node3D parent, string name, Vector3 position, float inner, float outer, Material material, Vector3? rotationDegrees = null)
    {
        return AddMesh(parent, name, new TorusMesh { InnerRadius = inner, OuterRadius = outer, Rings = 12, RingSegments = 6 }, material, position, rotationDegrees);
    }

    private static Label3D AddLabel3D(Node3D parent, string name, Vector3 position, string text, int fontSize, float pixelSize, Color color, Vector3? rotationDegrees = null)
    {
        var label = new Label3D
        {
            Name = name,
            Text = text,
            FontSize = fontSize,
            PixelSize = pixelSize,
            Modulate = color,
            OutlineSize = 4,
            OutlineModulate = new Color(0.02f, 0.03f, 0.05f, 0.95f),
            Shaded = false,
            DoubleSided = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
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

    private static OmniLight3D AddOmniLight(Node3D parent, string name, Vector3 position, Color color, float energy, float range)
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
        AddBox(body, "Mesh", Vector3.Zero, size, material);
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
}
