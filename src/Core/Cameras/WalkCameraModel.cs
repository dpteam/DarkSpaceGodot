using System;

namespace DarkSpace.Core.Cameras;

/// <summary>Режим обзора в пешей прогулке по станции или внутри корабля.</summary>
public enum WalkViewMode
{
    /// <summary>Третье лицо: камера за плечом «колобка» (по умолчанию).</summary>
    ThirdPerson = 0,

    /// <summary>Первое лицо: камера в «глазах» колобка, модель скрыта.</summary>
    FirstPerson = 1,
}

/// <summary>
/// Параметры камеры прогулки для конкретной локации: дистанция третьего лица, высота глаз,
/// плечо, пределы наклона, FOV и ближняя плоскость.
/// </summary>
/// <remarks>
/// Профиль — чистые данные без Godot: представление (станция/интерьер корабля) передаёт его
/// в <see cref="WalkCameraModel"/>, поэтому переходы и клампы одинаковы во всех пеших локациях
/// и проверяются unit-тестами без запуска движка.
/// </remarks>
/// <param name="ThirdPersonDistanceMeters">Дистанция камеры за плечом в третьем лице, метры.</param>
/// <param name="MinDistanceMeters">Минимальная дистанция при столкновении со стеной, метры.</param>
/// <param name="ShoulderOffsetMeters">Смещение камеры к правому плечу в третьем лице, метры.</param>
/// <param name="ThirdPersonPivotHeightMeters">Высота точки вращения камеры в третьем лице, метры.</param>
/// <param name="EyeHeightMeters">Высота глаз в первом лице, метры.</param>
/// <param name="MinPitchRadians">Нижний предел наклона камеры, радианы.</param>
/// <param name="MaxPitchRadians">Верхний предел наклона камеры, радианы.</param>
/// <param name="ThirdPersonFovDegrees">Угол обзора в третьем лице, градусы.</param>
/// <param name="FirstPersonFovDegrees">Угол обзора в первом лице, градусы.</param>
/// <param name="ThirdPersonNearMeters">Ближняя плоскость отсечения в третьем лице, метры.</param>
/// <param name="FirstPersonNearMeters">Ближняя плоскость отсечения в первом лице, метры.</param>
/// <param name="FirstPersonForwardOffsetMeters">Смещение камеры вперёд от центра головы в первом лице, метры.</param>
/// <param name="WallMarginMeters">Зазор между камерой и стеной при столкновении, метры.</param>
/// <param name="FloorClearanceMeters">Минимальная высота камеры над полом, метры.</param>
/// <param name="CameraRadiusMeters">Радиус сферы камеры для столкновений, метры.</param>
/// <param name="CeilingClearanceMeters">Минимальный зазор камеры под потолком, метры.</param>
/// <param name="BodyHideDistanceMeters">Дистанция, ближе которой модель игрока скрывается, метры.</param>
public readonly record struct WalkCameraProfile(
    double ThirdPersonDistanceMeters,
    double MinDistanceMeters,
    double ShoulderOffsetMeters,
    double ThirdPersonPivotHeightMeters,
    double EyeHeightMeters,
    double MinPitchRadians,
    double MaxPitchRadians,
    double ThirdPersonFovDegrees,
    double FirstPersonFovDegrees,
    double ThirdPersonNearMeters,
    double FirstPersonNearMeters,
    double FirstPersonForwardOffsetMeters,
    double WallMarginMeters,
    double FloorClearanceMeters,
    double CameraRadiusMeters = 0.12,
    double CeilingClearanceMeters = 0.14,
    double BodyHideDistanceMeters = 0.55)
{
    /// <summary>Профиль хаба орбитальной станции (совпадает с прежней камерой <c>StationHubView</c>).</summary>
    public static WalkCameraProfile StationHub { get; } = new(
        ThirdPersonDistanceMeters: 3.3,
        MinDistanceMeters: 0.65,
        ShoulderOffsetMeters: 0.36,
        ThirdPersonPivotHeightMeters: 1.30,
        EyeHeightMeters: 1.62,
        MinPitchRadians: -0.22,
        MaxPitchRadians: 1.12,
        ThirdPersonFovDegrees: 62.0,
        FirstPersonFovDegrees: 72.0,
        ThirdPersonNearMeters: 0.05,
        FirstPersonNearMeters: 0.04,
        FirstPersonForwardOffsetMeters: 0.10,
        WallMarginMeters: 0.18,
        FloorClearanceMeters: 0.16,
        CameraRadiusMeters: 0.12,
        CeilingClearanceMeters: 0.14,
        BodyHideDistanceMeters: 0.55);

    /// <summary>Профиль интерьера корабля «Утренняя Звезда» (совпадает с прежней камерой <c>ShipInteriorView</c>).</summary>
    public static WalkCameraProfile ShipInterior { get; } = new(
        ThirdPersonDistanceMeters: 3.1,
        MinDistanceMeters: 0.55,
        ShoulderOffsetMeters: 0.34,
        ThirdPersonPivotHeightMeters: 1.25,
        EyeHeightMeters: 1.62,
        MinPitchRadians: -0.22,
        MaxPitchRadians: 1.10,
        ThirdPersonFovDegrees: 62.0,
        FirstPersonFovDegrees: 72.0,
        ThirdPersonNearMeters: 0.05,
        FirstPersonNearMeters: 0.04,
        FirstPersonForwardOffsetMeters: 0.10,
        WallMarginMeters: 0.16,
        FloorClearanceMeters: 0.18,
        CameraRadiusMeters: 0.10,
        CeilingClearanceMeters: 0.12,
        BodyHideDistanceMeters: 0.50);

    /// <summary>Корректны ли параметры (конечные числа, дистанции и пределы согласованы).</summary>
    public bool IsValid =>
        IsFiniteNonNegative(ThirdPersonDistanceMeters)
        && IsFiniteNonNegative(MinDistanceMeters)
        && MinDistanceMeters <= ThirdPersonDistanceMeters
        && double.IsFinite(ShoulderOffsetMeters)
        && double.IsFinite(ThirdPersonPivotHeightMeters) && ThirdPersonPivotHeightMeters > 0.0
        && double.IsFinite(EyeHeightMeters) && EyeHeightMeters > 0.0
        && double.IsFinite(MinPitchRadians) && double.IsFinite(MaxPitchRadians) && MinPitchRadians <= MaxPitchRadians
        && IsFiniteInRange(ThirdPersonFovDegrees, 1.0, 179.0)
        && IsFiniteInRange(FirstPersonFovDegrees, 1.0, 179.0)
        && IsFinitePositive(ThirdPersonNearMeters)
        && IsFinitePositive(FirstPersonNearMeters)
        && IsFiniteNonNegative(FirstPersonForwardOffsetMeters)
        && IsFiniteNonNegative(WallMarginMeters)
        && IsFiniteNonNegative(FloorClearanceMeters)
        && IsFinitePositive(CameraRadiusMeters)
        && IsFiniteNonNegative(CeilingClearanceMeters)
        && IsFiniteNonNegative(BodyHideDistanceMeters);

    private static bool IsFiniteNonNegative(double value) => double.IsFinite(value) && value >= 0.0;

    private static bool IsFinitePositive(double value) => double.IsFinite(value) && value > 0.0;

    private static bool IsFiniteInRange(double value, double min, double max) =>
        double.IsFinite(value) && value >= min && value <= max;
}

/// <summary>
/// Кадр камеры прогулки: доля перехода в первое лицо, высота точки вращения (глаз), дистанция,
/// плечо, смещение вперёд, FOV и ближняя плоскость.
/// </summary>
/// <param name="ViewBlend01">Переход третье→первое лицо 0..1 (0 — третье).</param>
/// <param name="PivotHeightMeters">Высота точки вращения камеры над полом, метры.</param>
/// <param name="DistanceMeters">Дистанция камеры назад по взгляду, метры (0 — камера в голове).</param>
/// <param name="ShoulderOffsetMeters">Смещение к плечу, метры (0 в первом лице).</param>
/// <param name="ForwardOffsetMeters">Смещение вперёд от головы в первом лице, метры.</param>
/// <param name="FovDegrees">Угол обзора, градусы.</param>
/// <param name="NearPlaneMeters">Ближняя плоскость отсечения, метры.</param>
public readonly record struct WalkCameraPose(
    double ViewBlend01,
    double PivotHeightMeters,
    double DistanceMeters,
    double ShoulderOffsetMeters,
    double ForwardOffsetMeters,
    double FovDegrees,
    double NearPlaneMeters)
{
    /// <summary>Камера практически в первом лице (модель колобка можно скрыть).</summary>
    public bool IsFirstPersonView => ViewBlend01 >= WalkCameraModel.FirstPersonHideThreshold;
}

/// <summary>
/// Чистая детерминированная модель камеры пешей прогулки: плавный переход первого/третьего лица,
/// интерполяция высоты глаз и FOV, кламп наклона и безопасная дистанция до стены.
/// </summary>
/// <remarks>
/// <para>
/// Не зависит от Godot и не хранит время кадра: единственный вход — <c>dt</c>, поэтому одинаковая
/// последовательность шагов даёт одинаковый кадр. Никаких <see cref="Random"/>, <c>DateTime.Now</c>
/// и <c>GetHashCode</c> — только арифметика.
/// </para>
/// <para>
/// Режим (<see cref="Mode"/>) — выбор игрока; он живёт в модели и переживает выход из прогулки.
/// Для сохранения выбора между экземплярами представления используйте <see cref="WalkViewSession"/>.
/// </para>
/// </remarks>
public sealed class WalkCameraModel
{
    /// <summary>Длительность плавного перехода между видами, секунды.</summary>
    public const double TransitionSeconds = 0.30;

    /// <summary>Порог перехода, после которого первое лицо считается включённым (скрытие модели).</summary>
    public const double FirstPersonHideThreshold = 0.90;

    /// <summary>Максимальный шаг времени за кадр, секунды (защита от «телепорта» на лагах).</summary>
    public const double MaxStepSeconds = 0.10;

    /// <summary>Скорость возврата камеры от стены, 1/с.</summary>
    public const double DistanceEaseOutRate = 6.0;

    private double _viewBlend;

    /// <summary>Создаёт модель камеры для профиля локации.</summary>
    /// <param name="profile">Параметры камеры; некорректный профиль — <see cref="ArgumentException"/>.</param>
    public WalkCameraModel(WalkCameraProfile profile)
    {
        if (!profile.IsValid)
        {
            throw new ArgumentException("Некорректный профиль камеры прогулки.", nameof(profile));
        }

        Profile = profile;
    }

    /// <summary>Параметры камеры текущей локации.</summary>
    public WalkCameraProfile Profile { get; }

    /// <summary>Текущий режим обзора (выбор игрока, переживает сессию прогулки).</summary>
    public WalkViewMode Mode { get; private set; } = WalkViewMode.ThirdPerson;

    /// <summary>Текущая доля перехода в первое лицо 0..1.</summary>
    public double ViewBlend01 => _viewBlend;

    /// <summary>Выбран ли сейчас режим первого лица.</summary>
    public bool IsFirstPerson => Mode == WalkViewMode.FirstPerson;

    /// <summary>Переключает режим обзора; возвращает <see langword="true"/>, если режим изменился.</summary>
    public bool ToggleView()
    {
        Mode = Mode == WalkViewMode.FirstPerson ? WalkViewMode.ThirdPerson : WalkViewMode.FirstPerson;
        return true;
    }

    /// <summary>Задаёт режим обзора явно (например, из сохранённого выбора сессии).</summary>
    /// <param name="mode">Нужный режим.</param>
    /// <returns><see langword="true"/>, если режим изменился.</returns>
    public bool SetView(WalkViewMode mode)
    {
        if (!Enum.IsDefined(mode) || Mode == mode)
        {
            return false;
        }

        Mode = mode;
        return true;
    }

    /// <summary>Немедленно ставит переход в целевое состояние (вход в прогулку, респавн).</summary>
    public void SnapToMode()
    {
        _viewBlend = Mode == WalkViewMode.FirstPerson ? 1.0 : 0.0;
    }

    /// <summary>Продвигает плавный переход между видами на шаг времени.</summary>
    /// <param name="deltaSeconds">Шаг времени, секунды (неположительный/NaN игнорируется).</param>
    public void Advance(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        double dt = Math.Min(deltaSeconds, MaxStepSeconds);
        double target = Mode == WalkViewMode.FirstPerson ? 1.0 : 0.0;
        _viewBlend = MoveToward(_viewBlend, target, dt / TransitionSeconds);
    }

    /// <summary>Собирает текущий кадр камеры (высота глаз, дистанция, плечо, FOV).</summary>
    public WalkCameraPose Pose()
    {
        double blend = Math.Clamp(_viewBlend, 0.0, 1.0);
        return new WalkCameraPose(
            blend,
            Lerp(Profile.ThirdPersonPivotHeightMeters, Profile.EyeHeightMeters, blend),
            Lerp(Profile.ThirdPersonDistanceMeters, 0.0, blend),
            Lerp(Profile.ShoulderOffsetMeters, 0.0, blend),
            Profile.FirstPersonForwardOffsetMeters * blend,
            Lerp(Profile.ThirdPersonFovDegrees, Profile.FirstPersonFovDegrees, blend),
            Lerp(Profile.ThirdPersonNearMeters, Profile.FirstPersonNearMeters, blend));
    }

    /// <summary>Клампит наклон камеры в пределы профиля; нечисловой наклон считается нулевым.</summary>
    /// <param name="pitchRadians">Желаемый наклон, радианы.</param>
    public double ClampPitch(double pitchRadians)
    {
        if (!double.IsFinite(pitchRadians))
        {
            return 0.0;
        }

        return Math.Clamp(pitchRadians, Profile.MinPitchRadians, Profile.MaxPitchRadians);
    }

    /// <summary>
    /// Безопасная дистанция камеры по результату луча/сферы от головы: попадание поджимает камеру
    /// к стене с зазором и радиусом сферы. «Минимальная» дистанция не может затащить камеру в
    /// геометрию: если стена ближе, камера прижимается к голове (Issue #3.24).
    /// </summary>
    /// <param name="desiredDistanceMeters">Желаемая дистанция из <see cref="Pose"/>, метры.</param>
    /// <param name="hitDistanceMeters">Расстояние до стены по лучу, метры; 0/NaN — попадания нет.</param>
    /// <param name="wallMarginMeters">Зазор до стены, метры.</param>
    /// <param name="minDistanceMeters">Комфортная минимальная дистанция, метры (уступает безопасности).</param>
    /// <param name="cameraRadiusMeters">Радиус сферы камеры, метры (0 — только луч).</param>
    /// <returns>Разрешённая дистанция камеры, метры.</returns>
    /// <remarks>
    /// <paramref name="minDistanceMeters"/> оставлен в контракте ради профилей и тестов «комфортного»
    /// клампа, но при близкой стене всегда побеждает безопасная дистанция: камера лучше окажется
    /// у головы, чем за стеной.
    /// </remarks>
    public static double ResolveCollisionDistance(
        double desiredDistanceMeters,
        double hitDistanceMeters,
        double wallMarginMeters,
        double minDistanceMeters,
        double cameraRadiusMeters = 0.0)
    {
        if (!double.IsFinite(desiredDistanceMeters) || desiredDistanceMeters <= 0.0)
        {
            // Первое лицо: дистанции за плечом нет, луч не нужен.
            return 0.0;
        }

        if (!double.IsFinite(hitDistanceMeters) || hitDistanceMeters <= 0.0)
        {
            return desiredDistanceMeters;
        }

        double margin = double.IsFinite(wallMarginMeters) ? Math.Max(0.0, wallMarginMeters) : 0.0;
        double radius = double.IsFinite(cameraRadiusMeters) ? Math.Max(0.0, cameraRadiusMeters) : 0.0;
        double safe = hitDistanceMeters - margin - radius;

        // Безопасность важнее комфорта: если до стены меньше профильного минимума, камера
        // прижимается к голове, а не остаётся внутри стены (прошлое поведение — баг #3.24).
        if (safe <= minDistanceMeters)
        {
            return Math.Clamp(safe, 0.0, desiredDistanceMeters);
        }

        return Math.Min(safe, desiredDistanceMeters);
    }

    /// <summary>
    /// Сглаживает дистанцию камеры: к стене поджимается сразу (камера не проходит сквозь геометрию),
    /// обратно отходит плавно.
    /// </summary>
    /// <param name="currentDistanceMeters">Текущая дистанция, метры.</param>
    /// <param name="allowedDistanceMeters">Дистанция, разрешённая стеной, метры.</param>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    public static double SmoothDistance(double currentDistanceMeters, double allowedDistanceMeters, double deltaSeconds)
    {
        if (!double.IsFinite(allowedDistanceMeters))
        {
            return double.IsFinite(currentDistanceMeters) ? Math.Max(0.0, currentDistanceMeters) : 0.0;
        }

        double allowed = Math.Max(0.0, allowedDistanceMeters);
        double current = double.IsFinite(currentDistanceMeters) ? Math.Max(0.0, currentDistanceMeters) : allowed;
        if (allowed <= current)
        {
            return allowed;
        }

        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return current;
        }

        double dt = Math.Min(deltaSeconds, MaxStepSeconds);
        return current + ((allowed - current) * (1.0 - Math.Exp(-DistanceEaseOutRate * dt)));
    }

    private static double Lerp(double from, double to, double t) => from + ((to - from) * t);

    private static double MoveToward(double current, double target, double maxDelta)
    {
        double delta = target - current;
        if (Math.Abs(delta) <= maxDelta)
        {
            return target;
        }

        return current + (Math.Sign(delta) * maxDelta);
    }
}
