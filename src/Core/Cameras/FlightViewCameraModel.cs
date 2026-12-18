using System;

namespace DarkSpace.Core.Cameras;

/// <summary>Вид корабля в полёте: из кабины (первое лицо) или снаружи (третье лицо).</summary>
public enum FlightViewMode
{
    /// <summary>Вид из кабины: камера в носу корабля, внешняя модель скрыта, виден кокпит.</summary>
    Cockpit = 0,

    /// <summary>Внешний вид: камера за кормой, видна процедурная модель «Утренней Звезды».</summary>
    External = 1,
}

/// <summary>
/// Кадр камеры корабля: доля перехода «кабина → снаружи», смещение глаза назад/вверх в единицах
/// текущей полосы масштаба, наклон взгляда вниз и добавка к FOV. Представление собирает из него
/// трансформацию <c>Camera3D</c>; ядро о Godot не знает.
/// </summary>
/// <param name="Blend01">Сглаженная доля внешнего вида 0..1 (0 — кабина).</param>
/// <param name="BackOffsetUnits">Смещение камеры назад по корме, единицы полосы.</param>
/// <param name="UpOffsetUnits">Смещение камеры вверх от плоскости корабля, единицы полосы.</param>
/// <param name="LookPitchRadians">Наклон взгляда (отрицательный — вниз), радианы.</param>
/// <param name="FovKickDegrees">Добавка к углу обзора для внешнего вида, градусы.</param>
/// <param name="ShowHull">Пора ли показывать внешнюю модель корабля.</param>
public readonly record struct FlightViewPose(
    double Blend01,
    double BackOffsetUnits,
    double UpOffsetUnits,
    double LookPitchRadians,
    double FovKickDegrees,
    bool ShowHull)
{
    /// <summary>Камера практически в кабине (внешнюю модель показывать не нужно).</summary>
    public bool IsCockpit => Blend01 < FlightViewCameraModel.ExternalBlendThreshold;
}

/// <summary>
/// Чистая детерминированная модель переключения вида корабля в полёте: режим, плавный переход
/// камеры между кабиной и внешним видом и геометрия внешней камеры по полосе масштаба.
/// </summary>
/// <remarks>
/// <para>
/// Модель не зависит от Godot и от времени кадра: единственный вход — <c>dt</c>, поэтому одинаковые
/// шаги дают одинаковый кадр. Режим — выбор представления, в снимки симуляции он не попадает и
/// golden-хеш мира не меняет.
/// </para>
/// <para>
/// Во внешнем виде камера уходит за корму на <see cref="ExternalDistanceShipLengths"/> длин корпуса,
/// но не ближе <see cref="ExternalMinDistanceNearFactor"/> ближней плоскости: в орбитальной полосе
/// (1 единица = 1 а.е.) физические 20 м корпуса меньше пикселя, поэтому модель масштабируется до
/// видимого углового размера (<see cref="HullScale"/>). Это тот же приём, что и в фоторежиме.
/// </para>
/// </remarks>
public sealed class FlightViewCameraModel
{
    /// <summary>Длительность плавного перехода между видами, секунды.</summary>
    public const double TransitionSeconds = 0.30;

    /// <summary>Дистанция внешней камеры за кормой в длинах корпуса (физический масштаб).</summary>
    public const double ExternalDistanceShipLengths = 3.8;

    /// <summary>Подъём внешней камеры над плоскостью корабля, радианы (≈11°).</summary>
    public const double ExternalElevationRadians = 0.20;

    /// <summary>Добавка к углу обзора во внешнем виде, градусы.</summary>
    public const double ExternalFovKickDegrees = 7.0;

    /// <summary>Доля перехода, после которой внешняя модель считается видимой.</summary>
    public const double ExternalBlendThreshold = 0.90;

    /// <summary>Минимальный угловой размер корпуса снаружи, градусы (иначе в O-полосе он невидим).</summary>
    public const double ExternalMinAngularDegrees = 8.0;

    /// <summary>Минимальная дистанция внешней камеры в ближних плоскостях (не режем корпус).</summary>
    public const double ExternalMinDistanceNearFactor = 2.0;

    /// <summary>Ограничение шага времени, чтобы переход не перескакивал при хичче, секунды.</summary>
    public const double MaxTransitionStepSeconds = 0.1;

    private const double DegreesToRadians = Math.PI / 180.0;

    /// <summary>Текущий режим вида (выбор сессии/настроек, не прогресс мира).</summary>
    public FlightViewMode Mode { get; private set; } = FlightViewMode.Cockpit;

    /// <summary>Текущая доля перехода 0..1 (0 — кабина, 1 — внешний вид).</summary>
    public double Blend01 { get; private set; }

    /// <summary>Переключает вид; возвращает <see langword="true"/>, если режим изменился.</summary>
    public bool Toggle()
    {
        Mode = Mode == FlightViewMode.External ? FlightViewMode.Cockpit : FlightViewMode.External;
        return true;
    }

    /// <summary>Задаёт режим явно.</summary>
    /// <param name="mode">Нужный режим.</param>
    /// <returns><see langword="true"/>, если режим изменился.</returns>
    public bool SetMode(FlightViewMode mode)
    {
        if (!Enum.IsDefined(mode) || Mode == mode)
        {
            return false;
        }

        Mode = mode;
        return true;
    }

    /// <summary>Немедленно ставит переход в целевое состояние (вход в полёт, загрузка).</summary>
    public void SnapToMode()
    {
        Blend01 = Mode == FlightViewMode.External ? 1.0 : 0.0;
    }

    /// <summary>Продвигает плавный переход на шаг времени.</summary>
    /// <param name="deltaSeconds">Шаг времени, секунды (неположительный/NaN игнорируется).</param>
    public void Advance(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        double dt = Math.Min(deltaSeconds, MaxTransitionStepSeconds);
        double target = Mode == FlightViewMode.External ? 1.0 : 0.0;
        double step = dt / TransitionSeconds;
        double delta = target - Blend01;
        Blend01 = Math.Abs(delta) <= step ? target : Blend01 + (Math.Sign(delta) * step);
        Blend01 = Math.Clamp(Blend01, 0.0, 1.0);
    }

    /// <summary>
    /// Собирает кадр камеры для внешней дистанции <paramref name="distanceUnits"/> (единицы полосы).
    /// Переход сглажен кривой smoothstep, чтобы старт/финиш не дёргались.
    /// </summary>
    /// <param name="distanceUnits">Дистанция внешней камеры за кормой, единицы полосы.</param>
    public FlightViewPose Pose(double distanceUnits)
    {
        double eased = Blend01 * Blend01 * (3.0 - (2.0 * Blend01));
        double distance = double.IsFinite(distanceUnits) ? Math.Max(0.0, distanceUnits) : 0.0;
        double back = distance * Math.Cos(ExternalElevationRadians) * eased;
        double up = distance * Math.Sin(ExternalElevationRadians) * eased;
        return new FlightViewPose(
            eased,
            back,
            up,
            -ExternalElevationRadians * eased,
            ExternalFovKickDegrees * eased,
            eased >= ExternalBlendThreshold);
    }

    /// <summary>
    /// Дистанция внешней камеры: не меньше физических <see cref="ExternalDistanceShipLengths"/> длин
    /// корпуса и не ближе двух ближних плоскостей (иначе модель проваливается в near).
    /// </summary>
    /// <param name="shipLengthUnits">Длина корпуса в единицах текущей полосы.</param>
    /// <param name="nearUnits">Ближняя плоскость камеры в единицах полосы.</param>
    public static double ExternalDistance(double shipLengthUnits, double nearUnits)
    {
        double physical = Math.Max(0.0, shipLengthUnits) * ExternalDistanceShipLengths;
        double nearFloor = Math.Max(0.0, nearUnits) * ExternalMinDistanceNearFactor;
        return Math.Max(physical, nearFloor);
    }

    /// <summary>
    /// Масштаб внешней модели корабля: физический, но не меньше видимого углового размера
    /// <see cref="ExternalMinAngularDegrees"/> на дистанции камеры.
    /// </summary>
    /// <param name="distanceUnits">Дистанция камеры до корабля, единицы полосы.</param>
    /// <param name="physicalScale">Физический масштаб модели (единицы полосы на единицу модели).</param>
    /// <param name="modelLengthUnits">Длина модели в её локальных единицах.</param>
    public static double HullScale(double distanceUnits, double physicalScale, double modelLengthUnits)
    {
        if (!double.IsFinite(distanceUnits) || distanceUnits <= 0.0 || modelLengthUnits <= 1e-12)
        {
            return Math.Max(0.0, physicalScale);
        }

        double halfAngle = ExternalMinAngularDegrees * 0.5 * DegreesToRadians;
        double minLengthUnits = 2.0 * distanceUnits * Math.Tan(halfAngle);
        double minScale = minLengthUnits / modelLengthUnits;
        return Math.Max(Math.Max(0.0, physicalScale), minScale);
    }
}