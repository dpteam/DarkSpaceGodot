using System;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Simulation;

/// <summary>
/// Чистая математика автонавигации: тормозная кривая, предел скорости по скорости поворота,
/// проверка «успею ли остановиться до поверхности» и демпфированный закон наведения.
/// </summary>
/// <remarks>
/// <para>
/// Вынесено из <see cref="WorldSimulation"/> отдельным статическим классом, чтобы инварианты
/// (тормозной путь, отсутствие проскока, отсутствие колебаний курса) проверялись unit-тестами
/// без запуска полного мира.
/// </para>
/// <para>
/// Единицы: длина — AU, время — игровые секунды, скорость — AU/с, ускорение — AU/с²,
/// углы и угловые скорости — радианы и рад/с. Все функции детерминированы: только арифметика
/// (<see cref="Math.Sqrt"/>, <see cref="Math.Atan2"/>), без сидов, часов и коллекций.
/// </para>
/// <para>
/// Масштаб системы — 1 SU ≡ 1 AU: планета радиусом 6 371 км это 4.26e-5 AU, а корабль на
/// максимальной импульсной скорости 0.02 AU/с проходит 3.3e-4 AU (≫ диаметра планеты) за один
/// тик 1/60 с. Поэтому тормозить «когда увидел планету» уже поздно: профиль скорости обязан
/// учитывать и тормозной путь, и физическую возможность довернуть.
/// </para>
/// </remarks>
public static class AutoNavGuidance
{
    /// <summary>Доля доступной угловой скорости, которую автопилот тратит на слежение за линией визирования.</summary>
    public const double TrackingRateFraction = 0.45;

    /// <summary>Запас тормозного ускорения (0.8 — тормозим раньше точки стоянки, не на пределе).</summary>
    public const double BrakeMargin = 0.8;

    /// <summary>Мёртвая зона ошибки курса, рад (≈0.46°): ниже неё руль не дёргается.</summary>
    public const double HeadingDeadband = 0.008;

    /// <summary>Усиление контура наведения, 1/с: ошибка курса → желаемая угловая скорость.</summary>
    /// <remarks>
    /// Стабилизаторы разгоняют угловую скорость до заданной с откликом
    /// <see cref="DarkSpace.Core.Systems.Physics.ShipPhysicsProfile.TurnResponsiveness"/> (14 1/с),
    /// то есть внутренний контур — апериодическое звено с τ ≈ 0.071 с. Для последовательного
    /// контура коэффициент демпфирования ζ = (1 + Damping)/(2·√(Gain·τ)); при Gain = 10 и
    /// Damping = 0.65 ζ ≈ 0.98 — быстрый переходный процесс без раскачки.
    /// Старое усиление 14 без демпфирования давало ζ ≈ 0.37 и раскачку курса.
    /// </remarks>
    public const double HeadingGain = 10.0;

    /// <summary>Демпфирование по измеренной угловой скорости (доля от желаемой), безразмерная.</summary>
    public const double HeadingRateDamping = 0.65;

    /// <summary>Доля радиуса планеты/станции, добавляемая к тормозному пути как запас безопасности.</summary>
    public const double CollisionMarginRadiusFactor = 0.05;

    /// <summary>Абсолютный минимум запаса безопасности, AU (8 клиренсов корпуса ≈ 160 м).</summary>
    public const double CollisionMarginMinimum = 8.0 * ScaleModelV2.HullClearanceAu;

    /// <summary>
    /// Скорость, с которой ещё можно подойти к точке стоянки и остановиться:
    /// <c>√(2·a·margin·remaining)</c>.
    /// </summary>
    /// <param name="remainingAu">Оставшаяся дистанция до точки остановки, AU (≤0 → 0).</param>
    /// <param name="deceleration">Доступное тормозное ускорение, AU/с².</param>
    /// <param name="margin">Доля тормозного ускорения в запасе (0..1).</param>
    /// <returns>Допустимая скорость, AU/с.</returns>
    public static double BrakingSpeed(double remainingAu, double deceleration, double margin)
    {
        if (!(remainingAu > 0.0) || !(deceleration > 0.0) || !(margin > 0.0))
        {
            return 0.0;
        }

        return Math.Sqrt(2.0 * deceleration * margin * remainingAu);
    }

    /// <summary>Тормозной путь с полной скорости: <c>v²/(2·a)</c>, AU.</summary>
    /// <param name="speed">Скорость, AU/с.</param>
    /// <param name="deceleration">Тормозное ускорение, AU/с².</param>
    /// <returns>Дистанция торможения, AU (0 при неположительных аргументах).</returns>
    public static double StoppingDistance(double speed, double deceleration)
    {
        if (!(speed > 0.0) || !(deceleration > 0.0))
        {
            return 0.0;
        }

        return speed * speed / (2.0 * deceleration);
    }

    /// <summary>
    /// Предел скорости по скорости поворота: <c>v ≤ d·ω·fraction</c>. Если лететь быстрее,
    /// линия визирования вращается быстрее, чем корабль успевает доворачивать нос (а в
    /// EliteAligned скорость всегда направлена вдоль носа), и автопилот уходит в вираж вокруг цели.
    /// </summary>
    /// <param name="distanceAu">Дистанция до точки вращения (цели), AU.</param>
    /// <param name="maxAngularRate">Доступная угловая скорость, рад/с.</param>
    /// <param name="fraction">Доля угловой скорости на слежение (0..1).</param>
    /// <returns>Допустимая скорость, AU/с.</returns>
    public static double TrackingSpeed(double distanceAu, double maxAngularRate, double fraction)
    {
        if (!(distanceAu > 0.0) || !(maxAngularRate > 0.0) || !(fraction > 0.0))
        {
            return 0.0;
        }

        return distanceAu * maxAngularRate * Math.Clamp(fraction, 0.0, 1.0);
    }

    /// <summary>
    /// Итоговая скорость подхода: минимум из тормозной кривой к точке стоянки и предела по
    /// скорости поворота. Крейсерский предел подхода задаёт вызывающий код.
    /// </summary>
    /// <param name="remainingAu">Дистанция до точки остановки (distance − standoff), AU.</param>
    /// <param name="distanceAu">Дистанция до самой цели (ось вращения линии визирования), AU.</param>
    /// <param name="deceleration">Тормозное ускорение, AU/с².</param>
    /// <param name="brakeMargin">Запас тормозного ускорения (0..1).</param>
    /// <param name="maxAngularRate">Доступная угловая скорость, рад/с.</param>
    /// <param name="turnFraction">Доля угловой скорости на слежение (0..1).</param>
    /// <returns>Допустимая скорость, AU/с.</returns>
    public static double PathSpeed(
        double remainingAu,
        double distanceAu,
        double deceleration,
        double brakeMargin,
        double maxAngularRate,
        double turnFraction)
    {
        double braking = BrakingSpeed(remainingAu, deceleration, brakeMargin);
        double tracking = TrackingSpeed(distanceAu, maxAngularRate, turnFraction);
        return Math.Min(braking, tracking);
    }

    /// <summary>Запас безопасности у поверхности цели, AU: доля радиуса, но не меньше 160 м.</summary>
    /// <param name="solidRadiusAu">Радиус планеты/станции, AU.</param>
    public static double CollisionMargin(double solidRadiusAu)
        => Math.Max(CollisionMarginMinimum, CollisionMarginRadiusFactor * Math.Max(0.0, solidRadiusAu));

    /// <summary>
    /// Успевает ли корабль погасить скорость до поверхности: <c>v²/(2·a) ≤ clearance − safety</c>.
    /// </summary>
    /// <param name="speed">Текущая скорость сближения, AU/с.</param>
    /// <param name="deceleration">Доступное тормозное ускорение, AU/с².</param>
    /// <param name="clearanceAu">Зазор до поверхности тела, AU.</param>
    /// <param name="safetyAu">Требуемый остаточный запас, AU.</param>
    /// <returns><see langword="true"/>, если остановка до поверхности физически возможна.</returns>
    public static bool CanStopBeforeSurface(double speed, double deceleration, double clearanceAu, double safetyAu)
    {
        double available = clearanceAu - Math.Max(0.0, safetyAu);
        return StoppingDistance(speed, deceleration) <= available;
    }

    /// <summary>
    /// Множитель скорости по рассогласованию курса: 1 при точном наведении, 0 при ошибке ≥ ~26°.
    /// Не даёт разгоняться «в сторону», пока нос смотрит мимо цели.
    /// </summary>
    /// <param name="alignment">Косинус угла между носом и желаемым направлением, −1..1.</param>
    public static double AlignmentSpeedFactor(double alignment)
    {
        const double full = 0.995;
        const double zero = 0.90;
        if (alignment >= full)
        {
            return 1.0;
        }

        if (alignment <= zero)
        {
            return 0.0;
        }

        return (alignment - zero) / (full - zero);
    }

    /// <summary>
    /// Демпфированный закон наведения: по локальным компонентам желаемого направления и текущей
    /// угловой скорости возвращает команды тангажа/рыскания в −1..1.
    /// </summary>
    /// <param name="forward">Компонента желаемого направления вдоль носа, −1..1.</param>
    /// <param name="strafe">Компонента вправо, −1..1.</param>
    /// <param name="lift">Компонента вверх, −1..1.</param>
    /// <param name="rightRate">Текущая угловая скорость вокруг локальной оси «вправо», рад/с.</param>
    /// <param name="upRate">Текущая угловая скорость вокруг локальной оси «вверх», рад/с.</param>
    /// <param name="maxPitchRate">Максимальная угловая скорость тангажа, рад/с (&gt;0).</param>
    /// <param name="maxYawRate">Максимальная угловая скорость рыскания, рад/с (&gt;0).</param>
    /// <returns>Команды (тангаж, рыскание) в −1..1; (0, 0), если руль в мёртвой зоне.</returns>
    /// <remarks>
    /// Ось оптимального разворота — <c>cross(нос, желаемое)</c>; в локальных осях это
    /// <c>(−lift, 0, strafe)</c>, поэтому команда не «складывает» тангаж и рыскание в случайную
    /// диагональ и не раскачивает корабль. Желаемая угловая скорость пропорциональна углу ошибки
    /// с усилением <see cref="HeadingGain"/>; измеренная угловая скорость вычитается
    /// (<see cref="HeadingRateDamping"/>), чтобы гасить остаточные колебания. В отличие от старого
    /// пропорционального руля (усиление 14 без демпфирования, ζ ≈ 0.37 — раскачка курса), контур
    /// настроен на ζ ≈ 1 и не даёт перерегулирования.
    /// </remarks>
    public static (double Pitch, double Yaw) HeadingCommand(
        double forward,
        double strafe,
        double lift,
        double rightRate,
        double upRate,
        double maxPitchRate,
        double maxYawRate)
    {
        if (!(maxPitchRate > 0.0) || !(maxYawRate > 0.0))
        {
            return (0.0, 0.0);
        }

        double lateral = Math.Sqrt((strafe * strafe) + (lift * lift));
        double error = Math.Atan2(lateral, forward);
        if (error <= HeadingDeadband
            && Math.Abs(rightRate) <= 1.0e-3
            && Math.Abs(upRate) <= 1.0e-3)
        {
            return (0.0, 0.0);
        }

        double axisRight;
        double axisUp;
        if (lateral > 1.0e-9)
        {
            axisRight = -lift / lateral;
            axisUp = strafe / lateral;
        }
        else
        {
            // Цель ровно позади: любая ось годится, берём рыскание (стабильно для кокпита).
            axisRight = 0.0;
            axisUp = 1.0;
        }

        double magnitude = Math.Min(1.0, HeadingGain * error);
        double desiredRightRate = axisRight * magnitude * maxPitchRate;
        double desiredUpRate = axisUp * magnitude * maxYawRate;

        // Положительный rot.X вращает нос вверх (интегратор крутит вокруг −Right), поэтому знак
        // тангажа инвертирован относительно правой тройки. Демпфирование вычитается уже из
        // нормированной команды: на больших ошибках руль остаётся насыщенным, а у цели
        // измеренная угловая скорость гасит перерегулирование.
        double pitch = (-desiredRightRate + (HeadingRateDamping * rightRate)) / maxPitchRate;
        double yaw = (desiredUpRate - (HeadingRateDamping * upRate)) / maxYawRate;
        return (Math.Clamp(pitch, -1.0, 1.0), Math.Clamp(yaw, -1.0, 1.0));
    }
}
