using System;
using DarkSpace.Core.Cameras;
using Godot;

namespace DarkSpace.Gameplay.Cameras;

/// <summary>
/// Общий контроллер камеры пешей прогулки (станция, интерьер корабля): рыскание/наклон, плавный
/// переход третье→первое лицо, безопасная дистанция до стен/пола/потолка и скрытие модели игрока.
/// </summary>
/// <remarks>
/// <para>
/// Вся математика кадра — в чистой модели <see cref="WalkCameraModel"/>, границы — в
/// <see cref="CameraCollisionModel"/> (детерминированные, без Godot); этот класс — тонкий адаптер:
/// читает ввод (мышь, геймпад, тач), делает сферу от головы (shape cast, а не один луч) до
/// желаемой точки камеры и ставит <see cref="Camera3D"/>. Сфера не даёт камере пройти сквозь стены,
/// пол и потолок и увидеть внешнюю геометрию станции или пустоту; вертикальный кламп по лучам
/// вверх/вниз работает даже там, где у визуального потолка нет коллайдера.
/// </para>
/// <para>
/// Камера — ребёнок корня локации, а позиции игрока заданы в той же локальной системе, поэтому
/// <c>Camera3D.Position</c> ставится напрямую (как в прежних <c>UpdateHubCamera</c>/
/// <c>UpdateCamera</c>), а физические запросы переводятся в глобальные координаты через родителя.
/// Ничего не загружает и не меняет сцену: переключение вида — непрерывный управляемый переход
/// без кат-сцен и телепортов (AGENT §3.2).
/// </para>
/// </remarks>
public abstract class WalkCameraRig
{
    /// <summary>Чувствительность мыши по умолчанию, радиан на пиксель.</summary>
    public const float MouseSensitivity = 0.0024f;

    /// <summary>Чувствительность тач-перетаскивания (палец проходит больше пикселей), радиан на пиксель.</summary>
    public const float TouchSensitivity = 0.0042f;

    /// <summary>Максимальный шаг кадра для камеры, секунды.</summary>
    public const float MaxFrameDelta = 0.1f;

    /// <summary>Окно двойного тапа для переключения вида на тач-экране, секунды.</summary>
    public const float TouchDoubleTapSeconds = 0.32f;

    /// <summary>Слой физики статической геометрии станции/интерьера (стены, пол, потолок).</summary>
    private const uint CameraCollisionMask = 1u;

    /// <summary>Длина вертикального луча-зонда пола/потолка, метры.</summary>
    private const float VerticalProbeMeters = 4.0f;

    private readonly Camera3D _camera;
    private readonly Node3D? _body;

    // Переиспользуемые объекты физических запросов: на LowSpec/60 к/с не аллоцируем каждый кадр.
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new();
    private readonly PhysicsRayQueryParameters3D _downRay =
        PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Zero, CameraCollisionMask);
    private readonly PhysicsRayQueryParameters3D _upRay =
        PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Zero, CameraCollisionMask);
    private SphereShape3D? _castSphere;
    private float _castSphereRadius = -1.0f;

    private float _yaw;
    private float _pitch;
    // Текущая допустимая длина хода сферы от головы до камеры, м (сглаживается).
    private float _distance;
    private float _tapTimer;

    /// <summary>Создаёт камеру прогулки для профиля локации.</summary>
    /// <param name="camera">Камера локации (ребёнок корня станции/интерьера).</param>
    /// <param name="profile">Параметры камеры локации.</param>
    /// <param name="body">Модель игрока, скрываемая в первом лице (или <see langword="null"/>).</param>
    protected WalkCameraRig(Camera3D camera, WalkCameraProfile profile, Node3D? body)
    {
        _camera = camera ?? throw new ArgumentNullException(nameof(camera));
        Model = new WalkCameraModel(profile);
        _body = body;
        _distance = (float)profile.ThirdPersonDistanceMeters;
        _camera.Fov = (float)profile.ThirdPersonFovDegrees;
        _camera.Near = (float)profile.ThirdPersonNearMeters;
    }

    /// <summary>Чистая модель камеры (режим, доля перехода, кадр).</summary>
    public WalkCameraModel Model { get; }

    /// <summary>Профиль камеры локации.</summary>
    public WalkCameraProfile Profile => Model.Profile;

    /// <summary>Текущий режим обзора (выбор игрока).</summary>
    public WalkViewMode Mode => Model.Mode;

    /// <summary>Выбран режим первого лица (для подсказок HUD).</summary>
    public bool IsFirstPerson => Model.IsFirstPerson;

    /// <summary>Текущее рыскание камеры, радианы.</summary>
    public float Yaw => _yaw;

    /// <summary>Текущий наклон камеры, радианы.</summary>
    public float Pitch => _pitch;

    /// <summary>Задаёт рыскание и наклон камеры (спавн, телепорт, отладка).</summary>
    /// <param name="yawRadians">Рыскание, радианы.</param>
    /// <param name="pitchRadians">Наклон, радианы (клампится в пределы профиля).</param>
    public void SetLook(float yawRadians, float pitchRadians)
    {
        if (float.IsFinite(yawRadians))
        {
            _yaw = yawRadians;
        }

        _pitch = (float)Model.ClampPitch(pitchRadians);
    }

    /// <summary>Задаёт только рыскание камеры (оставляя наклон).</summary>
    /// <param name="yawRadians">Рыскание, радианы.</param>
    public void SetYaw(float yawRadians)
    {
        if (float.IsFinite(yawRadians))
        {
            _yaw = yawRadians;
        }
    }

    /// <summary>Добавляет смещение мыши к обзору.</summary>
    /// <param name="relative">Смещение мыши в пикселях за кадр.</param>
    /// <param name="sensitivityScale">Множитель из настроек (1 — по умолчанию).</param>
    /// <param name="invertY">Инвертировать вертикаль (настройка игрока).</param>
    public void ApplyMouseLook(Vector2 relative, float sensitivityScale, bool invertY) =>
        ApplyLook(relative, MouseSensitivity * Scale(sensitivityScale), invertY);

    /// <summary>Добавляет смещение пальца к обзору (тач-экран).</summary>
    /// <param name="relative">Смещение касания в пикселях за кадр.</param>
    /// <param name="sensitivityScale">Множитель из настроек (1 — по умолчанию).</param>
    /// <param name="invertY">Инвертировать вертикаль (настройка игрока).</param>
    public void ApplyTouchLook(Vector2 relative, float sensitivityScale, bool invertY) =>
        ApplyLook(relative, TouchSensitivity * Scale(sensitivityScale), invertY);

    /// <summary>Применяет обзор правым стиком (скорости уже с учётом чувствительности и инверсии).</summary>
    /// <param name="yawRate">Скорость рыскания, радиан в секунду.</param>
    /// <param name="pitchRate">Скорость наклона, радиан в секунду.</param>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    public void ApplyGamepadLook(double yawRate, double pitchRate, float deltaSeconds)
    {
        if (!double.IsFinite(yawRate) || !double.IsFinite(pitchRate) || !float.IsFinite(deltaSeconds) || deltaSeconds <= 0.0f)
        {
            return;
        }

        float dt = Mathf.Min(deltaSeconds, MaxFrameDelta);
        _yaw -= (float)(yawRate * dt);
        _pitch = (float)Model.ClampPitch(_pitch - (pitchRate * dt));
    }

    /// <summary>
    /// Регистрирует касание экрана и сообщает, было ли это вторым тапом (переключение вида).
    /// Окно двойного тапа тикает в <see cref="Advance"/>.
    /// </summary>
    /// <returns><see langword="true"/>, если касание — второй тап подряд.</returns>
    public bool RegisterTap()
    {
        bool secondTap = _tapTimer > 0.0f;
        _tapTimer = secondTap ? 0.0f : TouchDoubleTapSeconds;
        return secondTap;
    }

    /// <summary>Переключает вид (1-е ↔ 3-е лицо) плавным переходом.</summary>
    /// <returns><see langword="true"/>, если режим изменился.</returns>
    public bool ToggleView() => Model.ToggleView();

    /// <summary>Задаёт вид явно (восстановление сохранённого выбора сессии).</summary>
    /// <param name="mode">Нужный режим.</param>
    /// <returns><see langword="true"/>, если режим изменился.</returns>
    public bool SetView(WalkViewMode mode) => Model.SetView(mode);

    /// <summary>Ставит переход в текущий режим мгновенно (вход в прогулку, спавн).</summary>
    public void SnapToMode()
    {
        Model.SnapToMode();
        _distance = (float)Model.Pose().DistanceMeters;
    }

    /// <summary>Продвигает переход и ставит камеру по позиции игрока.</summary>
    /// <param name="deltaSeconds">Шаг кадра, секунды (неположительный/NaN не двигает переход).</param>
    /// <param name="playerPosition">Позиция игрока в локальных координатах локации.</param>
    /// <param name="snap">Мгновенно применить целевой режим и дистанцию (спавн).</param>
    public void Advance(float deltaSeconds, Vector3 playerPosition, bool snap = false)
    {
        float dt = float.IsFinite(deltaSeconds) ? Mathf.Clamp(deltaSeconds, 0.0f, MaxFrameDelta) : 0.0f;
        if (snap)
        {
            Model.SnapToMode();
        }
        else if (dt > 0.0f)
        {
            Model.Advance(dt);
        }

        _tapTimer = Mathf.Max(0.0f, _tapTimer - dt);
        ApplyCamera(Model.Pose(), playerPosition, dt, snap);
    }

    private void ApplyLook(Vector2 relative, float sensitivity, bool invertY)
    {
        if (!float.IsFinite(relative.X) || !float.IsFinite(relative.Y) || sensitivity <= 0.0f)
        {
            return;
        }

        _yaw -= relative.X * sensitivity;
        float pitchDelta = relative.Y * sensitivity * (invertY ? -1.0f : 1.0f);
        _pitch = (float)Model.ClampPitch(_pitch + pitchDelta);
    }

    private void ApplyCamera(WalkCameraPose pose, Vector3 playerPosition, float dt, bool snap)
    {
        float cosPitch = Mathf.Cos(_pitch);
        float sinPitch = Mathf.Sin(_pitch);
        Vector3 forward = new(-Mathf.Sin(_yaw) * cosPitch, -sinPitch, -Mathf.Cos(_yaw) * cosPitch);
        Vector3 right = new(Mathf.Cos(_yaw), 0.0f, -Mathf.Sin(_yaw));

        // Голова — начало сферы: плечо и желаемая дистанция задают конец, а не старт луча.
        // Поэтому смещение к плечу не может «закопать» начало запроса в стену (баг #3.24).
        Vector3 pivot = playerPosition + new Vector3(0.0f, (float)pose.PivotHeightMeters, 0.0f);
        Vector3 desiredPosition = pivot
            + (right * (float)pose.ShoulderOffsetMeters)
            - (forward * (float)pose.DistanceMeters)
            + (forward * (float)pose.ForwardOffsetMeters);

        Vector3 startGlobal = ToGlobal(pivot);
        Vector3 desiredGlobal = ToGlobal(desiredPosition);
        float segmentLength = startGlobal.DistanceTo(desiredGlobal);
        float allowedLength = segmentLength;

        World3D? world = _camera.IsInsideTree() ? _camera.GetWorld3D() : null;
        if (world != null && segmentLength > (float)CameraCollisionModel.MinCastLengthMeters)
        {
            // Радиус сферы не меньше near-clip текущего вида: в первом лице near меньше,
            // но профильный радиус остаётся страховкой от прохода сквозь тонкую стену.
            float radius = Mathf.Max(
                (float)Profile.CameraRadiusMeters,
                (float)CameraCollisionModel.RadiusFromNearPlane(pose.NearPlaneMeters, 1.5));
            allowedLength = CastAllowedLength(world, startGlobal, desiredGlobal, segmentLength, radius);
        }

        _distance = snap
            ? allowedLength
            : (float)WalkCameraModel.SmoothDistance(_distance, allowedLength, dt);

        float used = Mathf.Clamp(_distance, 0.0f, segmentLength);
        Vector3 direction = segmentLength > 0.0001f
            ? (desiredGlobal - startGlobal) / segmentLength
            : Vector3.Zero;
        Vector3 cameraGlobal = startGlobal + (direction * used);

        if (world != null)
        {
            cameraGlobal = ClampCameraHeight(world, startGlobal, cameraGlobal);
        }

        _camera.Position = ToLocal(cameraGlobal);
        _camera.Basis = Basis.LookingAt(forward, Vector3.Up);
        _camera.Fov = (float)pose.FovDegrees;
        _camera.Near = (float)pose.NearPlaneMeters;

        if (_body != null)
        {
            // В узком коридоре камера поджимается к голове — модель игрока не должна закрывать кадр.
            _body.Visible = !(pose.IsFirstPersonView || used <= (float)Profile.BodyHideDistanceMeters);
        }
    }

    /// <summary>
    /// Допустимая длина хода сферы камеры от головы: shape cast ловит стены, пол и потолок даже
    /// на тонкой геометрии, а <see cref="CameraCollisionModel"/> вычитает радиус и зазор.
    /// </summary>
    private float CastAllowedLength(World3D world, Vector3 startGlobal, Vector3 endGlobal, float segmentLength, float radius)
    {
        if (_castSphere is null || Mathf.Abs(_castSphereRadius - radius) > 0.0001f)
        {
            _castSphere = new SphereShape3D { Radius = radius };
            _castSphereRadius = radius;
        }

        _shapeQuery.Shape = _castSphere;
        _shapeQuery.Transform = new Transform3D(Basis.Identity, startGlobal);
        _shapeQuery.Motion = endGlobal - startGlobal;
        _shapeQuery.CollisionMask = CameraCollisionMask;
        _shapeQuery.CollideWithBodies = true;
        _shapeQuery.CollideWithAreas = false;

        float[] motion = world.DirectSpaceState.CastMotion(_shapeQuery);
        float safeFraction = motion.Length > 0 ? motion[0] : 1.0f;
        return (float)CameraCollisionModel.ResolveCastDistance(
            segmentLength,
            safeFraction,
            Profile.WallMarginMeters);
    }

    /// <summary>
    /// Клампит камеру по высоте между фактическим полом и потолком под/над головой: лучи 4 м
    /// вверх/вниз работают в комнатах, лифте и узких коридорах без знания разметки помещений.
    /// </summary>
    private Vector3 ClampCameraHeight(World3D world, Vector3 headGlobal, Vector3 cameraGlobal)
    {
        PhysicsDirectSpaceState3D space = world.DirectSpaceState;
        float floorY = float.NegativeInfinity;
        float ceilingY = float.PositiveInfinity;

        _downRay.From = headGlobal;
        _downRay.To = headGlobal + (Vector3.Down * VerticalProbeMeters);
        Godot.Collections.Dictionary floorHit = space.IntersectRay(_downRay);
        if (floorHit.Count > 0)
        {
            floorY = floorHit["position"].AsVector3().Y;
        }

        _upRay.From = headGlobal;
        _upRay.To = headGlobal + (Vector3.Up * VerticalProbeMeters);
        Godot.Collections.Dictionary ceilingHit = space.IntersectRay(_upRay);
        if (ceilingHit.Count > 0)
        {
            ceilingY = ceilingHit["position"].AsVector3().Y;
        }

        double clampedY = CameraCollisionModel.ClampHeight(
            cameraGlobal.Y,
            floorY,
            ceilingY,
            Profile.FloorClearanceMeters,
            Profile.CeilingClearanceMeters);
        return new Vector3(cameraGlobal.X, (float)clampedY, cameraGlobal.Z);
    }

    /// <summary>Локальная точка относительно родителя камеры → глобальные координаты физики.</summary>
    private Vector3 ToGlobal(Vector3 localPosition) =>
        _camera.GetParent() is Node3D parent ? parent.ToGlobal(localPosition) : localPosition;

    /// <summary>Глобальная точка физики → локальные координаты родителя камеры.</summary>
    private Vector3 ToLocal(Vector3 globalPosition) =>
        _camera.GetParent() is Node3D parent ? parent.ToLocal(globalPosition) : globalPosition;

    private static float Scale(float sensitivityScale) =>
        float.IsFinite(sensitivityScale) && sensitivityScale > 0.0f ? sensitivityScale : 1.0f;
}
