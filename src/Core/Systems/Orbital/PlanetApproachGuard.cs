using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Результат оценки коридора подхода к планете на текущем тике.
/// </summary>
/// <param name="Braking">
/// <see langword="true"/>, если скорость сближения с выбранным телом больше разрешённой по кривой
/// торможения до оболочки коридора: скорость сближения обязана снижаться.
/// </param>
/// <param name="BodyIndex">Индекс планеты, задающей ограничение, или -1.</param>
/// <param name="ClearanceAu">Зазор от поверхности планеты до корабля, AU.</param>
/// <param name="ClosingSpeedAu">Скорость сближения с планетой (радиальная, к центру), AU/с.</param>
/// <param name="AllowedClosingSpeedAu">Разрешённая скорость сближения на этом зазоре, AU/с.</param>
/// <param name="CorridorHit">Корабль уже на границе коридора (или глубже), AU.</param>
public readonly record struct PlanetApproachGuardResult(
    bool Braking,
    int BodyIndex,
    double ClearanceAu,
    double ClosingSpeedAu,
    double AllowedClosingSpeedAu,
    bool CorridorHit)
{
    /// <summary>Ограничения нет: коридор подхода не активен.</summary>
    public static PlanetApproachGuardResult None => new(false, -1, 0.0, 0.0, 0.0, false);
}

/// <summary>
/// Коридор подхода к планетам: масштабируемый радиусом запрет контакта для <b>любого</b> способа
/// подлёта (ручная тяга, автонавигация, выход из суперкруиза, вставка корабля командой).
/// </summary>
/// <remarks>
/// <para>
/// Почему это отдельный контур, а не только <see cref="StarSystemModel.SpeedLimitAt"/>: мягкий
/// лимитер подлёта режет скорость на величину <c>SpeedAcceleration·dt</c> уже <i>после</i> тяги,
/// поэтому на полном газе (a_тяги = F/m₀ = SpeedAcceleration) приращение тяги и сброс лимитера
/// компенсируют друг друга, и корабль летит к планете с неизменной скоростью до самого контакта.
/// На масштабе 1 SU ≡ 1 AU планета радиусом 6 371 км — это 4.26e-5 AU, а тормозной путь с
/// MaxSpeed = 0.02 AU/с равен 0.0444 AU (≫ радиуса), поэтому «тормозить, когда увидел планету»
/// физически поздно.
/// </para>
/// <para>
/// Контур работает по <b>скорости сближения</b> (радиальной составляющей к центру), а не по модулю
/// скорости: пролёт по касательной, орбита и уход от планеты не тормозятся. Разрешённая скорость
/// сближения — кривая торможения до <i>оболочки коридора</i> с остатком
/// <see cref="ImpactSpeedLimit"/>: <c>v ≤ √(2·a·max(0, c − corridor) + v_impact²)</c>. Это тот же
/// закон <c>v² = v₀² + 2·a·s</c>, что и у мягкого лимитера, поэтому оба контура согласованы и
/// корабль снижает скорость монотонно с уменьшением зазора.
/// </para>
/// <para>
/// Второй рубеж — геометрический: если корабль всё же дошёл до оболочки коридора (большой шаг,
/// вставка командой, вход в локальный фрейм на полной скорости), он прижимается к оболочке, а
/// радиальная составляющая скорости снимается (<c>WorldSimulation.EnforcePlanetApproachCorridor</c>),
/// поэтому контакт с планетой не наступает. Оболочка лежит глубоко внутри коридора посадки 40R,
/// так что посадка (DockCommand → таймлайн снижения) и стыковка со станцией не затрагиваются.
/// </para>
/// <para>
/// Всё детерминировано: только арифметика над позициями/скоростями текущего тика, без сидов, часов
/// и коллекций; снимок мира и формат сети не меняются.
/// </para>
/// </remarks>
public static class PlanetApproachGuard
{
    /// <summary>Радиус оболочки коридора в долях радиуса планеты (5 %).</summary>
    public const double CorridorRadiusFactor = 0.05;

    /// <summary>Минимальный радиус оболочки коридора в клиренсах корпуса (8 × 20 м = 160 м).</summary>
    public const double CorridorHullFactor = 8.0;

    /// <summary>
    /// Доля <see cref="LandingProfile.CrashSpeed"/>, остающаяся как скорость сближения на оболочке
    /// коридора: 0.5 → к оболочке корабль подходит не быстрее половины креш-скорости, после чего
    /// оболочка останавливает его. Порог оставляет запас на касательные проходы у поверхности, не
    /// требующие торможения (контрольный регрессионный пролёт даёт не более 0.36 от CrashSpeed).
    /// </summary>
    public const double CrashImpactFraction = 0.5;

    /// <summary>Остаточная скорость сближения на оболочке коридора, AU/с.</summary>
    public const double ImpactSpeedLimit = CrashImpactFraction * LandingProfile.CrashSpeed;

    /// <summary>
    /// Радиус оболочки коридора вокруг планеты, AU: <c>max(0.05·R, 8·HullClearance)</c>.
    /// Для планеты радиусом 6 371 км это ≈ 320 км над поверхностью, для газового гиганта — ≈ 3 600 км.
    /// </summary>
    /// <param name="bodyRadiusAu">Радиус планеты, AU.</param>
    /// <returns>Зазор от поверхности до оболочки коридора, AU (неотрицательный).</returns>
    public static double CorridorClearance(double bodyRadiusAu)
    {
        double radius = Math.Max(0.0, bodyRadiusAu);
        return Math.Max(CorridorRadiusFactor * radius, CorridorHullFactor * ScaleModelV2.HullClearanceAu);
    }

    /// <summary>
    /// Максимальная скорость сближения, при которой торможение до оболочки коридора оставляет
    /// скорость контакта не выше <see cref="ImpactSpeedLimit"/>:
    /// <c>√(v_impact² + 2·a·max(0, c − corridor))</c>.
    /// </summary>
    /// <param name="clearanceAu">Зазор от поверхности, AU.</param>
    /// <param name="corridorClearanceAu">Зазор от поверхности до оболочки коридора, AU.</param>
    /// <param name="deceleration">Доступное тормозное ускорение, AU/с².</param>
    /// <param name="impactLimit">Предельная скорость контакта, AU/с.</param>
    /// <returns>Разрешённая скорость сближения, AU/с.</returns>
    public static double AllowedClosingSpeed(
        double clearanceAu,
        double corridorClearanceAu,
        double deceleration,
        double impactLimit)
    {
        double remaining = Math.Max(0.0, clearanceAu - Math.Max(0.0, corridorClearanceAu));
        double a = Math.Max(0.0, deceleration);
        double limit = Math.Max(0.0, impactLimit);
        return Math.Sqrt((limit * limit) + (2.0 * a * remaining));
    }

    /// <summary>
    /// Скорость, с которой корабль войдёт в оболочку коридора, если начнёт тормозить прямо сейчас:
    /// <c>√(max(0, v² − 2·a·max(0, c − corridor)))</c>.
    /// </summary>
    /// <param name="closingSpeedAu">Текущая скорость сближения, AU/с.</param>
    /// <param name="clearanceAu">Зазор от поверхности, AU.</param>
    /// <param name="corridorClearanceAu">Зазор до оболочки коридора, AU.</param>
    /// <param name="deceleration">Доступное тормозное ускорение, AU/с².</param>
    /// <returns>Скорость входа в коридор, AU/с (0, если успеваем остановиться).</returns>
    public static double ImpactSpeed(
        double closingSpeedAu,
        double clearanceAu,
        double corridorClearanceAu,
        double deceleration)
    {
        double closing = Math.Max(0.0, closingSpeedAu);
        double remaining = Math.Max(0.0, clearanceAu - Math.Max(0.0, corridorClearanceAu));
        double square = (closing * closing) - (2.0 * Math.Max(0.0, deceleration) * remaining);
        return square > 0.0 ? Math.Sqrt(square) : 0.0;
    }

    /// <summary>Скорость сближения точки с телом: <c>max(0, −v_rel·n)</c>, AU/с.</summary>
    /// <param name="relativePosition">Позиция корабля относительно тела, AU.</param>
    /// <param name="relativeVelocity">Скорость корабля относительно тела, AU/с.</param>
    /// <returns>Радиальная скорость к центру тела (0 при удалении).</returns>
    public static double ClosingSpeed(Vector3D relativePosition, Vector3D relativeVelocity)
    {
        double distance = relativePosition.Length;
        if (distance <= 1e-18)
        {
            return Math.Max(0.0, relativeVelocity.Length);
        }

        return Math.Max(0.0, -Vector3D.Dot(relativeVelocity, relativePosition * (1.0 / distance)));
    }

    /// <summary>
    /// Оценивает коридор подхода по всем планетам системы и возвращает самое строгое ограничение
    /// для корабля, который <i>сближается</i> с телом.
    /// </summary>
    /// <param name="model">Модель звёздной системы.</param>
    /// <param name="position">Позиция корабля в инерциальной системе, AU.</param>
    /// <param name="inertialVelocity">Скорость корабля в инерциальной системе, AU/с.</param>
    /// <param name="timeSeconds">Модельное время тика, с.</param>
    /// <param name="deceleration">Доступное тормозное ускорение, AU/с² (&gt; 0).</param>
    /// <param name="impactLimit">Предельная скорость контакта, AU/с (обычно <see cref="ImpactSpeedLimit"/>).</param>
    /// <returns>
    /// Ограничение с минимальной разрешённой скоростью сближения или <see cref="PlanetApproachGuardResult.None"/>,
    /// если ни одно тело не ограничивает движение (удаление, касательный пролёт, безопасная скорость).
    /// </returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public static PlanetApproachGuardResult Evaluate(
        StarSystemModel model,
        Vector3D position,
        Vector3D inertialVelocity,
        double timeSeconds,
        double deceleration,
        double impactLimit)
    {
        ArgumentNullException.ThrowIfNull(model);

        PlanetApproachGuardResult best = PlanetApproachGuardResult.None;
        for (int i = 0; i < model.BodyCount; i++)
        {
            Vector3D relativePosition = position - model.BodyPosition(i, timeSeconds);
            double distance = relativePosition.Length;
            double radius = model.BodyRadius(i);
            double clearance = distance - radius;
            if (clearance <= 0.0)
            {
                // Внутри сферы тела: контакт разрешает существующий свип-тест, коридор уже пройден.
                continue;
            }

            Vector3D relativeVelocity = inertialVelocity - model.BodyVelocity(i, timeSeconds);
            double closing = ClosingSpeed(relativePosition, relativeVelocity);
            if (closing <= 0.0)
            {
                continue;
            }

            double corridor = CorridorClearance(radius);
            double allowed = AllowedClosingSpeed(clearance, corridor, deceleration, impactLimit);
            if (closing <= allowed)
            {
                continue;
            }

            if (best.Braking && allowed >= best.AllowedClosingSpeedAu)
            {
                continue;
            }

            best = new PlanetApproachGuardResult(
                true,
                i,
                clearance,
                closing,
                allowed,
                clearance <= corridor + 1e-15);
        }

        return best;
    }
}