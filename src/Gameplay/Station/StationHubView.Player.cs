using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Свободное управление «колобком»: физика CharacterBody3D, камера от третьего лица с проверкой стен,
// процедурная анимация конечностей, спутники экипажа (2–4), взаимодействие и сцена старта.
public partial class StationHubView
{
    private const float PlayerRadius = 0.30f;
    private const float PlayerHeight = 1.05f;
    private const float WalkSpeed = 3.1f;
    private const float SprintSpeed = 5.0f;
    private const float GroundAccel = 22.0f;
    private const float GroundFriction = 26.0f;
    private const float AirAccel = 9.0f;
    private const float AirFriction = 1.5f;
    private const float Gravity = 9.8f;
    private const float JumpVelocity = 4.5f;
    private const float CoyoteTime = 0.10f;
    private const float CameraDistance = 3.3f;
    private const float CameraMinDistance = 0.65f;
    private const float CameraShoulder = 0.36f;
    private const float CameraPivotHeight = 1.30f;
    private const float MinCameraPitch = -0.22f;
    private const float MaxCameraPitch = 1.12f;
    private const float MouseSensitivity = 0.0024f;
    private const float GamepadLookRate = 2.4f;
    private const float CompanionSnapDistance = 7.5f;

    private static readonly float[] CompanionPhaseOffset = { 0.0f, 1.7f, 3.1f, 4.6f };

    private readonly record struct SpawnPoint(string Id, Vector3 Position, float CameraYaw);

    private static readonly SpawnPoint[] SpawnPoints =
    {
        // Литералы, а не ConcourseStart: порядок инициализации статических полей между partial-файлами не задан.
        new("start", new Vector3(-1.75f, 0.0f, 0.9f), 0.0f),
        new("concourse", new Vector3(-1.75f, 0.0f, 0.9f), 0.0f),
        new("window", new Vector3(-0.6f, 0.0f, -4.5f), 0.0f),
        new("monk", new Vector3(-3.6f, 0.0f, -3.25f), 0.0f),
        new("passenger", new Vector3(2.35f, 0.0f, -5.15f), 0.0f),
        new("west_door", new Vector3(-4.9f, 0.0f, -0.1f), Mathf.Pi * 0.5f),
        new("mission", new Vector3(-10.9f, 0.0f, -0.2f), Mathf.Pi * 0.5f),
        new("kiosk", new Vector3(-10.55f, 0.0f, -1.25f), 0.0f),
        new("clerk", new Vector3(-13.4f, 0.0f, -1.0f), 0.0f),
        new("chapel", new Vector3(-4.3f, 0.0f, 9.25f), Mathf.Pi),
        new("confessor", new Vector3(-4.3f, 0.0f, 12.8f), Mathf.Pi),
        new("bar", new Vector3(4.5f, 0.0f, 9.15f), Mathf.Pi),
        new("jukebox", new Vector3(9.05f, 0.0f, 11.70f), -Mathf.Pi * 0.5f),
        new("bartender", new Vector3(6.3f, 0.0f, 11.55f), Mathf.Pi),
        new("crew", new Vector3(13.0f, 0.0f, 6.45f), Mathf.Pi + 0.35f),
        new("engineer", new Vector3(13.5f, 0.0f, 9.0f), Mathf.Pi),
        new("refuel", new Vector3(15.15f, 0.0f, 9.45f), Mathf.Pi),
        new("gate", new Vector3(10.6f, 0.0f, -1.1f), -Mathf.Pi * 0.5f),
        new("airlock", new Vector3(12.9f, 0.0f, -0.5f), -Mathf.Pi * 0.5f),
        // Точки сохранения: «тихий угол» в храме, терминал в зале, койка в кубрике.
        new("save_altar", new Vector3(-8.12f, 0.0f, 9.15f), Mathf.Pi * 0.5f),
        new("save_terminal", new Vector3(-1.0f, 0.0f, 3.52f), Mathf.Pi),
        new("save_bunk", new Vector3(13.18f, 0.0f, 7.55f), Mathf.Pi * 0.5f),
    };

    private CharacterBody3D _player = null!;
    private CrewRig _playerRig = null!;
    private int _playerLookRevision = -1;
    private readonly CrewRig[] _companions = new CrewRig[MaxCrewCount];
    private readonly Vector3[] _companionPositions = new Vector3[MaxCrewCount];
    private readonly float[] _companionYaw = new float[MaxCrewCount];
    private readonly float[] _companionPhase = new float[MaxCrewCount];
    private readonly float[] _companionMove = new float[MaxCrewCount];

    private float _camYaw;
    private float _camPitch = 0.28f;
    private float _camDistance = CameraDistance;
    private float _playerFacingYaw = Mathf.Pi;
    private float _walkPhase;
    private float _playerMoveBlend;
    private float _coyoteTimer;
    private bool _jumpQueued;
    private bool _grounded = true;

    /// <summary>Позиция игрока в локальных координатах станции (пол, метры).</summary>
    public Vector3 PlayerPosition => _player != null ? _player.Position : Vector3.Zero;

    /// <summary>Стоит ли игрок на полу прямо сейчас.</summary>
    public bool PlayerGrounded => _grounded;

    /// <summary>Текущее рыскание камеры (радианы; 0 — взгляд на север, к окну зала).</summary>
    public float CameraYaw => _camYaw;

    /// <summary>Текущий наклон камеры (радианы; положительный — камера выше и смотрит вниз).</summary>
    public float CameraPitch => _camPitch;

    // ---------------------------------------------------------------------------------------------
    // Сборка игрока, спутников и камеры
    // ---------------------------------------------------------------------------------------------

    private void BuildPlayerAndCompanions()
    {
        _player = new CharacterBody3D
        {
            Name = "Player",
            Position = ConcourseStart,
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

        // Видимая модель «колобка» (сфера-тело, конечности, визор, рюкзак, антенна) — как в интро.
        _playerRig = BuildCrewRig(0, "PlayerRig", _player);
        _playerRig.Root.Position = Vector3.Zero;
        _playerRig.Root.Rotation = new Vector3(0.0f, _playerFacingYaw, 0.0f);
        PlayerProfileStore.Changed -= OnPlayerProfileChanged;
        PlayerProfileStore.Changed += OnPlayerProfileChanged;
        ApplyPlayerAppearance(force: true);

        for (int k = 1; k < MaxCrewCount; k++)
        {
            _companions[k] = BuildCrewRig(k, $"Companion{k}", _actors);
            _companions[k].Root.Visible = false;
        }
    }

    /// <summary>
    /// Применяет сохранённый профиль пилота (<see cref="PlayerProfileStore.Current"/>) к модели
    /// локального игрока. Повторный вызов без изменения профиля ничего не пересобирает.
    /// </summary>
    /// <param name="force">Пересобрать модель даже при том же номере версии профиля.</param>
    private void ApplyPlayerAppearance(bool force = false)
    {
        if (_playerRig == null || _playerRig.Torso == null || _playerRig.ArmL == null || _playerRig.ArmR == null
            || _playerRig.LegL == null || _playerRig.LegR == null)
        {
            return;
        }

        PlayerProfileStore.EnsureLoaded();
        int revision = PlayerProfileStore.Revision;
        // Подписи точек сохранения зависят от крестика: обновляем их до раннего выхода по ревизии.
        ApplySaveSiteLabels();
        if (!force && revision == _playerLookRevision)
        {
            return;
        }

        var parts = new PilotRigParts
        {
            Torso = _playerRig.Torso,
            ArmL = _playerRig.ArmL,
            ArmR = _playerRig.ArmR,
            LegL = _playerRig.LegL,
            LegR = _playerRig.LegR,
        };
        PilotAppearance appearance = PlayerProfileStore.Current;
        _playerRig.AntennaLight = PilotRigAppearance.Apply(
            parts,
            appearance,
            PlatformProfile.LowSpec,
            PlayerProfileStore.Secrets);
        _playerLookRevision = revision;
    }

    private void OnPlayerProfileChanged()
    {
        ApplyPlayerAppearance(force: true);
        if (_playerRig != null && _phase == HubPhase.Roam && _player != null)
        {
            PoseRig(_playerRig, Vector3.Zero, _playerFacingYaw, _elapsed, _walkPhase, _playerMoveBlend, _grounded, _player.Velocity.Y);
            ApplyEmotePose(_playerRig);
        }
    }

    private void BuildHubCamera()
    {
        _camera = new Camera3D { Name = "HubCamera", Fov = 62.0f, Near = 0.05f, Far = 300.0f, Current = true };
        _hubRoot.AddChild(_camera);
    }

    private void ApplyCrewVisibility()
    {
        for (int k = 1; k < MaxCrewCount; k++)
        {
            if (_companions[k] != null)
            {
                _companions[k].Root.Visible = k < _crewCount;
            }
        }
    }

    private static Vector3 CompanionTarget(int slot, Vector3 playerPosition, float facingYaw)
    {
        float fx = Mathf.Sin(facingYaw);
        float fz = Mathf.Cos(facingYaw);
        float rx = Mathf.Cos(facingYaw);
        float rz = -Mathf.Sin(facingYaw);
        // Спутники фланкируют игрока (не перекрывают камеру позади): слева/справа и второй ряд.
        float side = slot == 1 ? -0.95f : slot == 2 ? 0.95f : -0.50f;
        float behind = slot == 3 ? 1.20f : 0.35f;
        return new Vector3(playerPosition.X + (rx * side) - (fx * behind), 0.0f, playerPosition.Z + (rz * side) - (fz * behind));
    }

    private void PlaceCompanionsAtStart(Vector3 playerPosition, float facingYaw)
    {
        for (int k = 1; k < MaxCrewCount; k++)
        {
            Vector3 target = CompanionTarget(k, playerPosition, facingYaw);
            _companionPositions[k] = target;
            _companionYaw[k] = facingYaw;
            _companionPhase[k] = 0.0f;
            _companionMove[k] = 0.0f;
            if (_companions[k] != null)
            {
                _companions[k].Root.Position = target;
                _companions[k].Root.Rotation = new Vector3(0.0f, facingYaw, 0.0f);
            }
        }
    }

    private void ResetForSpawn(string spawnId)
    {
        SpawnPoint spawn = SpawnPoints[0];
        for (int i = 0; i < SpawnPoints.Length; i++)
        {
            if (SpawnPoints[i].Id == spawnId)
            {
                spawn = SpawnPoints[i];
                break;
            }
        }

        if (_player != null)
        {
            _player.Position = spawn.Position;
            _player.Velocity = Vector3.Zero;
        }

        _camYaw = spawn.CameraYaw;
        _camPitch = 0.28f;
        _camDistance = CameraDistance;
        _playerFacingYaw = spawn.CameraYaw + Mathf.Pi;
        _activeEmoteId = string.Empty;
        _emoteElapsed = 0f;
        _walkPhase = 0.0f;
        _playerMoveBlend = 0.0f;
        ResetHubAudioState();
        _coyoteTimer = 0.0f;
        _jumpQueued = false;
        _grounded = true;
        _currentInteractable = null;
        _currentPrompt = string.Empty;
        _promptBlend = 0.0f;

        // Зона/комната в точке старта (без события RoomChanged).
        _currentRoomId = string.Empty;
        _currentRoomTitle = string.Empty;
        for (int i = 0; i < RoomZones.Length; i++)
        {
            RoomZone zone = RoomZones[i];
            if (spawn.Position.X >= zone.X0 && spawn.Position.X <= zone.X1 && spawn.Position.Z >= zone.Z0 && spawn.Position.Z <= zone.Z1)
            {
                _currentRoomId = zone.Id;
                _currentRoomTitle = zone.Title;
                break;
            }
        }

        if (_playerRig != null)
        {
            _playerRig.Root.Position = Vector3.Zero;
            _playerRig.Root.Rotation = new Vector3(0.0f, _playerFacingYaw, 0.0f);
            PoseRig(_playerRig, Vector3.Zero, _playerFacingYaw, _elapsed, 0.0f, 0.0f, true, 0.0f);
        }

        ApplyCrewVisibility();
        PlaceCompanionsAtStart(spawn.Position, _playerFacingYaw);
        UpdateHubCamera(0.016f, snap: true);
        UpdateGateState(0.0f);
    }

    // Режим мыши (Captured/Visible) полностью принадлежит autoload'у Controls (стек контекстов).

    // ---------------------------------------------------------------------------------------------
    // Физика игрока и камера
    // ---------------------------------------------------------------------------------------------

    /// <inheritdoc />
    public override void _PhysicsProcess(double delta)
    {
        if (_phase != HubPhase.Roam || _player == null)
        {
            return;
        }

        float dt = Mathf.Clamp((float)delta, 0.0f, 0.05f);
        if (dt <= 0.0f)
        {
            return;
        }

        bool blocked = _inputBlocked || EmoteWheelOpen || !Controls.In(InputContext.StationRoam);
        float inputX = 0.0f;
        float inputZ = 0.0f;
        bool sprint = false;
        if (!blocked)
        {
            // Цифровые клавиши (WASD/стрелки, физические коды) и левый стик — через действия Controls.
            float rawX = Controls.Axis(InputAction.MoveLeft, InputAction.MoveRight);
            float rawForward = Controls.Axis(InputAction.MoveBack, InputAction.MoveForward);
            var controls = Controls.Settings;
            StationMove move = FlightInputMath.StationMove(rawX, rawForward, controls);
            inputX = (float)move.X;
            inputZ = (float)move.Forward;
            sprint = Controls.IsPressed(InputAction.Sprint);

            // Обзор правым стиком (мышь обрабатывается событиями в _Input).
            float lookX = Controls.Axis(InputAction.LookLeft, InputAction.LookRight);
            float lookUp = Controls.Axis(InputAction.LookDown, InputAction.LookUp);
            StationLook look = FlightInputMath.StationLook(lookX, lookUp, controls.LookSensitivity, controls.InvertLookY, GamepadLookRate);
            _camYaw -= (float)(look.YawRate * dt);
            _camPitch = Mathf.Clamp(_camPitch - (float)(look.PitchRate * dt), MinCameraPitch, MaxCameraPitch);
        }

        // Направление движения относительно камеры (горизонтальная плоскость).
        Vector3 forward = new(-Mathf.Sin(_camYaw), 0.0f, -Mathf.Cos(_camYaw));
        Vector3 right = new(Mathf.Cos(_camYaw), 0.0f, -Mathf.Sin(_camYaw));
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
        }

        _jumpQueued = false;

        float verticalSpeedBeforeMove = velocity.Y;
        _player.Velocity = velocity;
        _player.MoveAndSlide();
        _grounded = _player.IsOnFloor();

        // Плавный разворот модели к направлению движения.
        Vector3 planarVelocity = new(_player.Velocity.X, 0.0f, _player.Velocity.Z);
        float planarSpeed = planarVelocity.Length();
        if (planarSpeed > 0.25f)
        {
            float targetYaw = Mathf.Atan2(planarVelocity.X, planarVelocity.Z);
            _playerFacingYaw = Mathf.LerpAngle(_playerFacingYaw, targetYaw, 1.0f - Mathf.Exp(-12.0f * dt));
        }

        float targetBlend = Mathf.Clamp(planarSpeed / WalkSpeed, 0.0f, 1.25f);
        _playerMoveBlend = Mathf.Lerp(_playerMoveBlend, targetBlend, 1.0f - Mathf.Exp(-14.0f * dt));
        _walkPhase += planarSpeed * dt * 3.4f;
        PoseRig(_playerRig, Vector3.Zero, _playerFacingYaw, _elapsed, _walkPhase, _playerMoveBlend, _grounded, _player.Velocity.Y);
        UpdateEmotePlayback(dt, planarSpeed > 0.35f || !_grounded);
        ApplyEmotePose(_playerRig);
        UpdateHubFootsteps(dt, planarSpeed, _grounded, verticalSpeedBeforeMove, !blocked);

        UpdateHubCamera(dt);
    }

    private void UpdateHubCamera(float dt, bool snap = false)
    {
        if (_camera == null || _player == null)
        {
            return;
        }

        float cosPitch = Mathf.Cos(_camPitch);
        float sinPitch = Mathf.Sin(_camPitch);
        Vector3 forward = new(-Mathf.Sin(_camYaw) * cosPitch, -sinPitch, -Mathf.Cos(_camYaw) * cosPitch);
        Vector3 right = new(Mathf.Cos(_camYaw), 0.0f, -Mathf.Sin(_camYaw));

        Vector3 pivot = _player.Position + new Vector3(0.0f, CameraPivotHeight, 0.0f);
        Vector3 target = pivot + (right * CameraShoulder);
        Vector3 desired = target - (forward * CameraDistance);

        // Проверка стен/мебели лучом от плеча к желаемой позиции камеры.
        float allowed = CameraDistance;
        World3D? world = IsInsideTree() ? GetWorld3D() : null;
        if (world != null)
        {
            PhysicsDirectSpaceState3D space = world.DirectSpaceState;
            PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(target, desired, 1u);
            Godot.Collections.Dictionary hit = space.IntersectRay(query);
            if (hit.Count > 0)
            {
                Vector3 hitPosition = hit["position"].AsVector3();
                allowed = Mathf.Clamp(target.DistanceTo(hitPosition) - 0.18f, CameraMinDistance, CameraDistance);
            }
        }

        if (snap)
        {
            _camDistance = allowed;
        }
        else
        {
            _camDistance = allowed < _camDistance
                ? allowed
                : Mathf.Lerp(_camDistance, allowed, 1.0f - Mathf.Exp(-6.0f * dt));
        }

        Vector3 camPosition = target - (forward * _camDistance);
        if (camPosition.Y < 0.16f)
        {
            camPosition.Y = 0.16f;
        }

        _camera.Position = camPosition;
        _camera.Basis = Basis.LookingAt(forward, Vector3.Up);
    }

    // ---------------------------------------------------------------------------------------------
    // Анимация персонажей и наполнение станции
    // ---------------------------------------------------------------------------------------------

    private void PoseRig(CrewRig rig, Vector3 position, float yaw, float time, float walkPhase, float moveBlend, bool grounded, float verticalVelocity)
    {
        rig.Root.Position = position;
        rig.Root.Rotation = new Vector3(0.0f, yaw, 0.0f);
        int idx = rig.Index;

        if (!grounded)
        {
            // Прыжок: руки вверх, ноги поджаты; падение: руки и ноги раскрываются.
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
            float bob = 0.035f * Mathf.Sin((time * 2.4f) + (idx * 1.7f));
            float sway = Mathf.Sin((time * 2.0f) + (idx * 1.3f));
            rig.LegL.Rotation = Vector3.Zero;
            rig.LegR.Rotation = Vector3.Zero;
            rig.ArmL.Rotation = new Vector3(sway * 0.10f, 0.0f, -0.20f - (0.04f * Mathf.Sin((time * 1.9f) + idx)));
            rig.ArmR.Rotation = new Vector3(-sway * 0.10f, 0.0f, 0.20f + (0.04f * Mathf.Sin((time * 1.9f) + idx)));
            rig.Torso.Position = new Vector3(0.0f, bob, 0.0f);
            rig.Torso.Rotation = new Vector3(0.015f * sway, 0.06f * Mathf.Sin((time * 0.9f) + (idx * 2.1f)), 0.02f * sway);
        }

        bool lightOn = Mathf.Sin((time * 6.5f) + idx) > -0.25f;
        rig.AntennaLight.Scale = lightOn ? Vector3.One : new Vector3(1.0f, 0.35f, 1.0f);
    }

    private void UpdateHubVisuals(float dt)
    {
        float t = _elapsed;

        // Спутники экипажа (2–4 «колобка») идут цепочкой за игроком.
        for (int k = 1; k < MaxCrewCount; k++)
        {
            CrewRig rig = _companions[k];
            if (rig == null)
            {
                continue;
            }

            if (k >= _crewCount)
            {
                rig.Root.Visible = false;
                continue;
            }

            rig.Root.Visible = true;
            Vector3 target = CompanionTarget(k, _player.Position, _playerFacingYaw);
            Vector3 pos = _companionPositions[k];
            Vector3 to = new(target.X - pos.X, 0.0f, target.Z - pos.Z);
            float dist = to.Length();
            float targetBlend = 0.0f;
            if (dist > CompanionSnapDistance)
            {
                pos = target;
            }
            else if (dist > 0.14f)
            {
                float speed = Mathf.Min(5.2f, Mathf.Max(1.3f, dist * 3.4f));
                float step = Mathf.Min(dist, speed * dt);
                Vector3 dir = to / dist;
                pos += dir * step;
                float targetYaw = Mathf.Atan2(dir.X, dir.Z);
                _companionYaw[k] = Mathf.LerpAngle(_companionYaw[k], targetYaw, 1.0f - Mathf.Exp(-12.0f * dt));
                _companionPhase[k] += step * 3.6f;
                targetBlend = Mathf.Clamp(speed / WalkSpeed, 0.55f, 1.25f);
            }

            _companionMove[k] = Mathf.Lerp(_companionMove[k], targetBlend, 1.0f - Mathf.Exp(-12.0f * dt));
            pos.Y = 0.0f;
            _companionPositions[k] = pos;
            PoseRig(rig, pos, _companionYaw[k], t + CompanionPhaseOffset[k], _companionPhase[k], _companionMove[k], true, 0.0f);
        }

        // NPC: спокойный idle-bob.
        for (int i = 0; i < _npcs.Count; i++)
        {
            NpcFigure npc = _npcs[i];
            PoseRig(npc.Rig, npc.Position, npc.BaseYaw, t + npc.Phase, 0.0f, 0.0f, true, 0.0f);
        }

        // Удалённые игроки (кооп-присутствие): интерполяция, походка и эмоции.
        UpdateRemotePlayers(dt);

        // Экстерьер за окнами зала.
        if (_windowPlanetView != null)
        {
            _windowPlanetView.Advance(dt);
        }
        else
        {
            _windowPlanet.RotateY(dt * 0.035f);
        }

        _moonPlanetView?.Advance(dt);
        _ringSilhouette.RotateZ(dt * 0.03f);
        _solarArray.RotateZ(dt * 0.025f);
        _solarArray.Position = new Vector3(-13.2f, 4.0f + (Mathf.Sin(t * 0.25f) * 0.25f), -32.0f);

        // Дрон.
        _drone.Position = new Vector3(
            DroneBase.X + (Mathf.Sin(t * 0.33f) * 2.3f),
            DroneBase.Y + (Mathf.Sin(t * 2.1f) * 0.08f),
            DroneBase.Z + (Mathf.Cos(t * 0.33f) * 1.0f));
        _drone.RotateY(dt * 0.8f);

        // Пламя свечей (детерминированное мерцание от времени).
        for (int i = 0; i < _flames.Count; i++)
        {
            Node3D flame = _flames[i];
            float flicker = 1.35f + (0.26f * Mathf.Sin((t * (9.0f + (i * 0.7f))) + (i * 1.9f)) * Mathf.Sin((t * 3.7f) + i));
            flame.Scale = new Vector3(1.0f, flicker, 1.0f);
        }

        // Спящий пассажир: дыхание и всплывающее «Z».
        _sleeperHead.Scale = new Vector3(
            1.0f + (0.02f * Mathf.Sin(t * 1.7f)),
            1.0f + (0.035f * Mathf.Sin(t * 1.7f)),
            1.0f + (0.02f * Mathf.Sin(t * 1.7f)));
        float zPhase = (t * 0.36f) % 1.0f;
        _sleepZLabel.Position = SleeperZBase + new Vector3(zPhase * 0.28f, zPhase * 0.34f, 0.0f);
        _sleepZLabel.Modulate = new Color(0.74f, 0.99f, 1.0f, (1.0f - zPhase) * 0.9f);

        // Огонёк записи на табло.
        float rec = Mathf.Sin(t * 3.2f) > 0.0f ? 1.0f : 0.3f;
        _boardRecLight.Scale = new Vector3(rec, rec, rec);

        // Пристыкованный корабль за окном шлюза: лёгкое покачивание и мигание огней.
        if (_dockedShip != null)
        {
            _dockedShip.Position = _dockedShipBase + new Vector3(0.0f, Mathf.Sin(t * 0.5f) * 0.06f, 0.0f);
            for (int i = 0; i < _dockBlinkLights.Count; i++)
            {
                float pulse = Mathf.Sin((t * 2.6f) + (i * 1.7f)) > -0.1f ? 1.0f : 0.35f;
                _dockBlinkLights[i].Scale = Vector3.One * pulse;
            }
        }

        UpdateGateState(dt);
    }

    private void UpdateGateState(float dt)
    {
        if (_gateRoot == null || _player == null)
        {
            return;
        }

        float distance = PlanarDistance(_player.Position, BoardingInteractPoint);
        bool gateShouldOpen = _phase == HubPhase.Roam && distance < 3.6f;
        if (dt > 0.0f)
        {
            PlayGateMotionCue(_gateOpenTarget > 0.5f, gateShouldOpen);
        }

        _gateOpenTarget = gateShouldOpen ? 1.0f : 0.0f;
        _gateOpen = dt > 0.0f ? Mathf.MoveToward(_gateOpen, _gateOpenTarget, dt * 2.2f) : _gateOpen;
        float open = Smooth01(_gateOpen);
        float slide = 0.86f * open;
        _doorLeft.Position = _gateDoorHomeLeft + new Vector3(-slide, 0.0f, 0.0f);
        Vector3 rightHome = new(-_gateDoorHomeLeft.X, _gateDoorHomeLeft.Y, _gateDoorHomeLeft.Z);
        _doorRight.Position = rightHome + new Vector3(slide, 0.0f, 0.0f);
        bool digitsVisible = open < 0.06f;
        _doorDigitLeft.Visible = digitsVisible;
        _doorDigitRight.Visible = digitsVisible;

        bool opening = open > 0.02f;
        _gateLamp.MaterialOverride = opening ? _lampGreen : _lampRed;
        float lampPulse = opening ? 1.0f : (Mathf.Sin(_elapsed * 5.0f) > 0.0f ? 1.0f : 0.55f);
        _gateLamp.Scale = new Vector3(lampPulse, lampPulse, 1.0f);
        _gateLight.LightEnergy = 3.2f * open;
    }

    // ---------------------------------------------------------------------------------------------
    // Сцена старта корабля (адаптация Launch из StationIntroView)
    // ---------------------------------------------------------------------------------------------

    private void PrepareLaunchStage()
    {
        if (_flameOuterRoot != null)
        {
            _flameOuterRoot.Visible = false;
        }

        if (_shipGlow != null)
        {
            _shipGlow.Visible = false;
        }

        if (_engineLight != null)
        {
            _engineLight.LightEnergy = 0.0f;
        }

        for (int i = 0; i < _embers.Count; i++)
        {
            _embers[i].Visible = false;
        }

        UpdateSpace(0.0f, 0.0f);
    }

    private void UpdateLaunchCutscene(float dt)
    {
        _launchTime += dt;
        float t = _launchTime;
        float total = LaunchSeconds + LaunchFinaleSeconds;
        if (t >= total)
        {
            CompleteBoard();
            return;
        }

        UpdateSpace(Mathf.Min(t, LaunchSeconds), dt);

        Color bright = new(0.90f, 0.98f, 1.0f);
        Color dark = new(0.012f, 0.016f, 0.035f);
        _hud.Mode = HubHudOverlay.HudMode.Launch;
        _hud.LaunchLine1 = $"БОРТ {_registryCode} · «{ShipDisplayUpper}»";
        _hud.LaunchLine2 = "СМЕНА НАЧАЛАСЬ · ДА ХРАНИТ ВАС АРХИТЕКТОР";

        if (t < LaunchSeconds)
        {
            // Белая вспышка после входа в шлюз гаснет, открывая космос.
            float cover = Smooth01(Mathf.Clamp((t - 0.28f) / 0.52f, 0.0f, 1.0f));
            _hud.OverlayColor = bright;
            _hud.OverlayAlpha = 1.0f - cover;
            _hud.LaunchCaptionAlpha = Smooth01(Mathf.Clamp((t - 1.20f) / 0.4f, 0.0f, 1.0f));
            _hud.LaunchVisibleChars = Mathf.Clamp((int)(((t - 1.65f) / 0.8f) * _hud.LaunchLine2.Length) + 1, 0, _hud.LaunchLine2.Length);
            _hud.LaunchCursorVisible = Mathf.Sin(t * 24.0f) > 0.0f;
            _hud.HintAlpha = Mathf.Clamp((t - 0.65f) / 0.3f, 0.0f, 1.0f);
        }
        else
        {
            float ft = t - LaunchSeconds;
            _hud.LaunchCaptionAlpha = 1.0f;
            _hud.LaunchVisibleChars = _hud.LaunchLine2.Length;
            _hud.LaunchCursorVisible = false;
            _hud.HintAlpha = 0.0f;
            if (ft < 0.20f)
            {
                _hud.OverlayColor = bright;
                _hud.OverlayAlpha = Smooth01(ft / 0.20f);
            }
            else if (ft < 0.40f)
            {
                _hud.OverlayColor = bright;
                _hud.OverlayAlpha = 1.0f;
            }
            else
            {
                _hud.OverlayColor = bright.Lerp(dark, Smooth01((ft - 0.40f) / 0.30f));
                _hud.OverlayAlpha = 1.0f;
            }
        }

        _hud.QueueRedraw();
    }

    private void UpdateSpace(float t, float dt)
    {
        float cam = Clamp01((t - 0.9f) / 3.1f);
        float camEase = Smooth01(cam);
        float release = Clamp01((t - 0.95f) / 2.7f);
        float ignition = Clamp01((t - 0.50f) / 0.55f);
        float flicker = 0.72f + (0.28f * Mathf.Sin(t * 34.0f)) + (0.12f * Mathf.Sin(t * 57.0f));

        // Камера старта: медленный наезд и панорама влево вслед за кораблём.
        Vector3 camPos = new Vector3(0.9f, 0.35f, 1.6f).Lerp(new Vector3(-2.3f, -0.45f, -2.2f), camEase);
        Vector3 camLook = new Vector3(1.0f, 0.45f, -30.0f).Lerp(new Vector3(-4.6f, -1.0f, -27.0f), camEase);
        _launchCamera.Transform = new Transform3D(Basis.LookingAt((camLook - camPos).Normalized(), Vector3.Up), camPos);

        // Корабль: стыковка → зажигание → уход по дуге влево-вниз-к камере.
        Vector3 offset = new(
            -9.6f * release * release,
            (1.9f * Mathf.Sin(release * Mathf.Pi)) - (1.2f * release * release),
            11.5f * release * release);
        Vector3 pos = _shipDockPos + offset;

        const float eps = 0.015f;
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

        _nozzleMaterial.AlbedoColor = new Color(0.25f + (0.65f * power), 0.10f + (0.35f * power), 0.05f + (0.15f * power));
        if (power > 0.1f)
        {
            _nozzleMaterial.EmissionEnabled = true;
            _nozzleMaterial.Emission = new Color(1.0f, 0.55f, 0.25f);
            _nozzleMaterial.EmissionEnergyMultiplier = 1.6f * power;
        }
        else
        {
            _nozzleMaterial.EmissionEnabled = false;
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

            float age = ((t * 1.25f) + (i / (float)_embers.Count) + (Hash01(i, 11, 5) * 0.1f)) % 1.0f;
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
        if (_launchPlanetView != null)
        {
            _launchPlanetView.Advance(dt);
        }
        else
        {
            _launchPlanet.RotateY(dt * 0.012f);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Видимость стадий
    // ---------------------------------------------------------------------------------------------

    private void SetStageVisible(bool hub, bool launch)
    {
        if (_hubRoot != null)
        {
            _hubRoot.Visible = hub;
        }

        if (_launchRoot != null)
        {
            _launchRoot.Visible = launch;
        }

        if (_hallSun != null)
        {
            _hallSun.Visible = hub;
        }

        if (_dockSun != null)
        {
            _dockSun.Visible = hub;
        }

        if (_spaceSun != null)
        {
            _spaceSun.Visible = launch;
        }

        if (_crtViewports != null)
        {
            SetCrtViewportsActive(hub);
        }

        if (_hudLayer != null)
        {
            _hudLayer.Visible = hub || launch;
        }

        if (_camera != null)
        {
            _camera.Current = hub;
        }

        if (_launchCamera != null)
        {
            _launchCamera.Current = launch;
        }
    }

    private void HideAllStage()
    {
        SetStageVisible(hub: false, launch: false);
        if (_hudLayer != null)
        {
            _hudLayer.Visible = false;
        }
    }
}
