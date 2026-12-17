using System;
using DarkSpace.Core.Input;

namespace DarkSpace.Core.Onboarding;

/// <summary>Степень близости к точке стыковки/посадки для подсказок ассистента.</summary>
public enum ApproachProximity
{
    /// <summary>Цель отсутствует или данные некорректны.</summary>
    None = 0,

    /// <summary>Цель далеко — нужно лететь к ней.</summary>
    Far = 1,

    /// <summary>Цель в расширенной зоне помощи — можно нажать кнопку авто-доводки.</summary>
    Assisted = 2,

    /// <summary>Цель в зоне захвата — можно стыковаться/садиться.</summary>
    InRange = 3,
}

/// <summary>Сигнал помощи сближения со станцией (чистые данные для маркера и подсказки).</summary>
/// <param name="Proximity">Степень близости.</param>
/// <param name="HintId">Стабильный идентификатор подсказки.</param>
/// <param name="Highlight">Подсвечивать ли маркер/строку как активное действие.</param>
/// <param name="PulseRateHz">Частота пульсации маркера, Гц.</param>
/// <param name="MarkerScale">Масштаб маркера (1 — обычный).</param>
public readonly record struct DockAssistSignal(
    ApproachProximity Proximity,
    string HintId,
    bool Highlight,
    double PulseRateHz,
    double MarkerScale);

/// <summary>Сигнал помощи захода на посадку (чистые данные для маркера и подсказки).</summary>
/// <param name="CanLand">Можно ли начинать посадку (в коридоре и хватает топлива).</param>
/// <param name="InCorridor">Планета в коридоре посадки.</param>
/// <param name="NeedsFuel">Планета в коридоре, но не хватает топлива.</param>
/// <param name="MarkerScale">Масштаб маркера.</param>
/// <param name="HintId">Стабильный идентификатор подсказки.</param>
public readonly record struct LandingAssistSignal(
    bool CanLand,
    bool InCorridor,
    bool NeedsFuel,
    double MarkerScale,
    string HintId);

/// <summary>Результат мягкой наводки на цель (только для UI-маркера, физика не меняется).</summary>
/// <param name="InCone">Цель в конусе наводки.</param>
/// <param name="AngleDegrees">Угол между направлением на цель и осью корабля, градусы.</param>
/// <param name="YawCorrection">Рекомендуемая поправка рыскания −1…1.</param>
/// <param name="PitchCorrection">Рекомендуемая поправка тангажа −1…1.</param>
/// <param name="MarkerAlpha">Желаемая прозрачность/яркость маркера 0…1.</param>
public readonly record struct SteeringAssist(
    bool InCone,
    double AngleDegrees,
    double YawCorrection,
    double PitchCorrection,
    double MarkerAlpha);

/// <summary>Углы обзора камеры (рыскание и тангаж), радианы.</summary>
/// <param name="Yaw">Рыскание.</param>
/// <param name="Pitch">Тангаж.</param>
public readonly record struct CameraAngles(double Yaw, double Pitch);

/// <summary>
/// Чистые правила помощи передвижению и навигации: подсказки сближения/посадки, мягкая наводка
/// маркера, автодоворот камеры, бег по удержанию/переключателю и обнаружение «застрял».
/// </summary>
/// <remarks>
/// Правила только возвращают данные для интерфейса и не меняют физику, симуляцию, снимок или
/// golden-сценарии. Все функции детерминированы, устойчивы к NaN/∞ и не зависят от культуры.
/// </remarks>
public static class MovementAssistRules
{
    /// <summary>Стандартный порог «застрял», секунды непрерывных попыток движения без смещения.</summary>
    public const double DefaultStuckSeconds = 1.6;

    /// <summary>Угол конуса наводки по умолчанию, градусы.</summary>
    public const double DefaultAssistConeDegrees = 25.0;

    /// <summary>Оценивает близость к станции и возвращает сигнал для маркера/подсказки.</summary>
    /// <param name="distanceAu">Дистанция до станции, а.е.</param>
    /// <param name="captureRadiusAu">Радиус зоны захвата/стыковки, а.е.</param>
    /// <param name="assistRadiusAu">Радиус расширенной авто-доводки, а.е. (0 — недоступна).</param>
    /// <returns>Сигнал помощи сближения.</returns>
    public static DockAssistSignal EvaluateDockAssist(double distanceAu, double captureRadiusAu, double assistRadiusAu)
    {
        if (!double.IsFinite(distanceAu) || distanceAu < 0.0)
        {
            return new DockAssistSignal(ApproachProximity.None, "dock.none", false, 0.0, 1.0);
        }

        double capture = double.IsFinite(captureRadiusAu) && captureRadiusAu > 0.0 ? captureRadiusAu : 0.05;
        double assist = double.IsFinite(assistRadiusAu) && assistRadiusAu > capture ? assistRadiusAu : 0.0;
        if (distanceAu <= capture)
        {
            return new DockAssistSignal(ApproachProximity.InRange, "dock.range", true, 5.0, 1.5);
        }

        if (assist > 0.0 && distanceAu <= assist)
        {
            return new DockAssistSignal(ApproachProximity.Assisted, "dock.assist", true, 3.5, 1.25);
        }

        return new DockAssistSignal(ApproachProximity.Far, "dock.approach", false, 2.0, 1.0);
    }

    /// <summary>Оценивает заход на посадку: коридор, топливо и запрет для газового гиганта.</summary>
    /// <param name="distanceAu">Дистанция до планеты, а.е.</param>
    /// <param name="approachRadiusAu">Радиус коридора посадки, а.е.</param>
    /// <param name="fuelEnough">Хватает ли топлива на посадку и взлёт.</param>
    /// <param name="gasGiant">Является ли цель газовым гигантом.</param>
    /// <returns>Сигнал помощи посадке.</returns>
    public static LandingAssistSignal EvaluateLandingAssist(
        double distanceAu,
        double approachRadiusAu,
        bool fuelEnough,
        bool gasGiant)
    {
        if (gasGiant)
        {
            return new LandingAssistSignal(false, false, false, 0.5, "land.gas_giant");
        }

        if (!double.IsFinite(distanceAu) || distanceAu < 0.0 || !double.IsFinite(approachRadiusAu) || approachRadiusAu <= 0.0)
        {
            return new LandingAssistSignal(false, false, false, 1.0, "land.none");
        }

        if (distanceAu > approachRadiusAu)
        {
            return new LandingAssistSignal(false, false, false, 1.0, "land.approach");
        }

        return fuelEnough
            ? new LandingAssistSignal(true, true, false, 1.5, "land.ready")
            : new LandingAssistSignal(false, true, true, 1.25, "land.fuel");
    }

    /// <summary>
    /// Считает мягкую наводку по направлению на цель в локальных осях корабля (X — вправо,
    /// Y — вверх, Z — вперёд). Результат — только рекомендация для маркера/подсказки.
    /// </summary>
    /// <param name="localX">Направление на цель вправо.</param>
    /// <param name="localY">Направление на цель вверх.</param>
    /// <param name="localZ">Направление на цель вперёд.</param>
    /// <param name="maxAngleDegrees">Полуугол конуса наводки, градусы.</param>
    /// <returns>Угол, поправки и яркость маркера.</returns>
    public static SteeringAssist ComputeSteeringAssist(
        double localX,
        double localY,
        double localZ,
        double maxAngleDegrees = DefaultAssistConeDegrees)
    {
        if (!double.IsFinite(localX) || !double.IsFinite(localY) || !double.IsFinite(localZ))
        {
            return new SteeringAssist(false, 180.0, 0.0, 0.0, 0.0);
        }

        double length = Math.Sqrt((localX * localX) + (localY * localY) + (localZ * localZ));
        if (!double.IsFinite(length) || length <= 1.0e-9)
        {
            return new SteeringAssist(false, 180.0, 0.0, 0.0, 0.0);
        }

        double maxAngle = double.IsFinite(maxAngleDegrees) && maxAngleDegrees > 0.0 && maxAngleDegrees < 180.0
            ? maxAngleDegrees
            : DefaultAssistConeDegrees;
        double nx = localX / length;
        double ny = localY / length;
        double nz = localZ / length;
        double angleRadians = Math.Acos(Math.Clamp(nz, -1.0, 1.0));
        double angleDegrees = angleRadians * 180.0 / Math.PI;
        double maxRadians = maxAngle * Math.PI / 180.0;
        bool inCone = angleRadians <= maxRadians;
        double yawRadians = Math.Atan2(nx, nz);
        double pitchRadians = Math.Atan2(ny, Math.Sqrt((nx * nx) + (nz * nz)));
        double yawCorrection = ClampUnit(yawRadians / maxRadians);
        double pitchCorrection = ClampUnit(pitchRadians / maxRadians);
        double factor = inCone ? Math.Clamp(1.0 - (angleRadians / maxRadians), 0.0, 1.0) : 0.0;
        double alpha = inCone ? 0.55 + (0.45 * factor) : 0.35;
        return new SteeringAssist(inCone, angleDegrees, yawCorrection * factor, pitchCorrection * factor, alpha);
    }

    /// <summary>
    /// Плавно доворачивает камеру к целевому углу за один шаг (без рывка и без перескока через
    /// границу ±π). Чистая функция для кнопки «выровнять камеру» в хабе/интерьере/поверхности.
    /// </summary>
    /// <param name="currentYaw">Текущее рыскание, радианы.</param>
    /// <param name="currentPitch">Текущий тангаж, радианы.</param>
    /// <param name="targetYaw">Целевое рыскание, радианы.</param>
    /// <param name="targetPitch">Целевой тангаж, радианы.</param>
    /// <param name="maxStepRadians">Максимальный шаг за кадр, радианы.</param>
    /// <param name="pitchMin">Нижняя граница тангажа, радианы.</param>
    /// <param name="pitchMax">Верхняя граница тангажа, радианы.</param>
    /// <returns>Новые углы камеры.</returns>
    public static CameraAngles AutoCenterCamera(
        double currentYaw,
        double currentPitch,
        double targetYaw,
        double targetPitch,
        double maxStepRadians,
        double pitchMin,
        double pitchMax)
    {
        double yaw = double.IsFinite(currentYaw) ? currentYaw : 0.0;
        double pitch = double.IsFinite(currentPitch) ? currentPitch : 0.0;
        double desiredYaw = double.IsFinite(targetYaw) ? targetYaw : yaw;
        double desiredPitch = double.IsFinite(targetPitch) ? targetPitch : pitch;
        double step = double.IsFinite(maxStepRadians) && maxStepRadians > 0.0 ? maxStepRadians : 0.1;
        double minPitch = double.IsFinite(pitchMin) ? pitchMin : -1.5;
        double maxPitch = double.IsFinite(pitchMax) ? pitchMax : 1.5;
        if (minPitch > maxPitch)
        {
            (minPitch, maxPitch) = (maxPitch, minPitch);
        }

        double yawDelta = WrapAngle(desiredYaw - yaw);
        double pitchDelta = desiredPitch - pitch;
        yaw = WrapAngle(yaw + Math.Clamp(yawDelta, -step, step));
        pitch = Math.Clamp(pitch + Math.Clamp(pitchDelta, -step, step), minPitch, maxPitch);
        return new CameraAngles(yaw, pitch);
    }

    /// <summary>Включён ли бег с учётом профиля (удержание или переключатель).</summary>
    /// <param name="sprintHeld">Зажата ли кнопка бега.</param>
    /// <param name="toggleLatched">Включён ли переключатель бега (для профиля с переключателем).</param>
    /// <param name="profile">Профиль помощи.</param>
    /// <returns><see langword="true"/>, если персонаж должен бежать.</returns>
    public static bool ResolveSprint(bool sprintHeld, bool toggleLatched, AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.ToggleSprint ? toggleLatched : sprintHeld;
    }

    /// <summary>Обновляет защёлку переключателя бега по фронту нажатия.</summary>
    /// <param name="latched">Текущее состояние защёлки.</param>
    /// <param name="sprintPressed">Было ли нажатие кнопки бега в этом кадре.</param>
    /// <param name="profile">Профиль помощи.</param>
    /// <returns>Новое состояние защёлки.</returns>
    public static bool UpdateSprintToggle(bool latched, bool sprintPressed, AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.ToggleSprint)
        {
            return false;
        }

        return sprintPressed ? !latched : latched;
    }

    /// <summary>Пора ли показать одноразовую подсказку про бег (если игрок ещё не бегал).</summary>
    /// <param name="profile">Профиль помощи.</param>
    /// <param name="sprintUsed">Игрок уже бегал в этой сессии/стадии.</param>
    /// <param name="secondsInStage">Сколько секунд длится текущая стадия.</param>
    /// <param name="minSeconds">Минимальная задержка перед подсказкой.</param>
    /// <returns><see langword="true"/>, если подсказка уместна.</returns>
    public static bool ShouldShowSprintHint(AssistProfile profile, bool sprintUsed, double secondsInStage, double minSeconds = 1.0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.ShowContextCard
            && profile.ShowQuickTips
            && profile.ShowMovementTips
            && !sprintUsed
            && double.IsFinite(secondsInStage)
            && secondsInStage >= Math.Max(0.0, double.IsFinite(minSeconds) ? minSeconds : 1.0);
    }

    /// <summary>Короткая подсказка «застрял?» под устройство ввода.</summary>
    /// <param name="profile">Профиль помощи.</param>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">ASCII-глифы для PlayStation.</param>
    /// <returns>Короткая строка-подсказка.</returns>
    public static string StuckRecoverySuggestion(AssistProfile profile, InputDeviceKind device, bool asciiOnly = false)
    {
        ArgumentNullException.ThrowIfNull(profile);
        string sprint = PromptFormatter.Prompt(InputAction.Sprint, device, asciiOnly);
        string jump = PromptFormatter.Prompt(InputAction.Jump, device, asciiOnly);
        return "Застряли? " + sprint + " — бег · " + jump + " — прыжок · вернитесь к кораблю по метке.";
    }

    /// <summary>Кратчайшая разница углов в диапазоне (−π; π].</summary>
    /// <param name="angle">Угол, радианы.</param>
    /// <returns>Нормализованная разница.</returns>
    public static double WrapAngle(double angle)
    {
        if (!double.IsFinite(angle))
        {
            return 0.0;
        }

        double tau = Math.PI * 2.0;
        double wrapped = angle % tau;
        if (wrapped > Math.PI)
        {
            wrapped -= tau;
        }
        else if (wrapped <= -Math.PI)
        {
            wrapped += tau;
        }

        return wrapped;
    }

    private static double ClampUnit(double value) => double.IsFinite(value) ? Math.Clamp(value, -1.0, 1.0) : 0.0;
}

/// <summary>
/// Чистый детектор «застрял»: копит время, когда игрок пытается идти, но не сдвигается.
/// Не использует системные часы — вызывающий передаёт шаг времени явно.
/// </summary>
public sealed class StuckDetector
{
    private readonly double _thresholdSeconds;

    /// <summary>Создаёт детектор с порогом срабатывания.</summary>
    /// <param name="thresholdSeconds">Сколько секунд без движения при попытке идти считать «застрял».</param>
    public StuckDetector(double thresholdSeconds = MovementAssistRules.DefaultStuckSeconds)
    {
        _thresholdSeconds = double.IsFinite(thresholdSeconds) && thresholdSeconds > 0.0
            ? thresholdSeconds
            : MovementAssistRules.DefaultStuckSeconds;
    }

    /// <summary>Накопленное время попыток движения без смещения, секунды.</summary>
    public double StuckSeconds { get; private set; }

    /// <summary>Сработал ли порог «застрял».</summary>
    public bool IsStuck => StuckSeconds >= _thresholdSeconds;

    /// <summary>Продвигает детектор на шаг времени.</summary>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    /// <param name="wantsMove">Игрок пытается двигаться.</param>
    /// <param name="isMoving">Фактическая скорость/смещение выше порога.</param>
    public void Advance(double deltaSeconds, bool wantsMove, bool isMoving)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        if (!wantsMove || isMoving)
        {
            StuckSeconds = 0.0;
            return;
        }

        StuckSeconds = Math.Min(60.0, StuckSeconds + deltaSeconds);
    }

    /// <summary>Сбрасывает накопленное время (например, после помощи/смены стадии).</summary>
    public void Reset() => StuckSeconds = 0.0;
}
