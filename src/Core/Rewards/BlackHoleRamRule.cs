using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Чистое правило достижения «Бонус за безумный трюк»: попытка тарана чёрной дыры на полной скорости.
/// </summary>
/// <remarks>
/// <para>
/// Правило не зависит от системных часов, случайности и культуры: на вход подаются только данные
/// контакта из детерминированной симуляции (класс звезды, тип контакта, скорость сближения,
/// максимальная скорость корабля и факт разрушения). Поэтому одно и то же столкновение всегда
/// даёт один и тот же ответ на клиенте, сервере и в тестах.
/// </para>
/// <para>
/// «Полная скорость» определяется не абсолютным числом, а долей от максимальной скорости корабля
/// (<see cref="MinimumSpeedFraction"/>), а «таран» — скоростью сближения вдоль нормали к звезде.
/// Касательный пролёт на полной скорости не засчитывается: он не является попыткой войти в дыру.
/// </para>
/// </remarks>
public static class BlackHoleRamRule
{
    /// <summary>
    /// Минимальная доля максимальной скорости корабля, при которой удар о чёрную дыру считается
    /// тараном «на полной скорости» (0.9 = 90 %; допускает небольшую просадку от лимитера).
    /// </summary>
    public const double MinimumSpeedFraction = 0.9;

    /// <summary>
    /// Проверяет, является ли контакт попыткой тарана чёрной дыры на полной скорости.
    /// </summary>
    /// <param name="star">Спектральный класс звезды системы.</param>
    /// <param name="contact">Тип контакта, найденный непрерывной проверкой столкновений.</param>
    /// <param name="closingSpeed">Скорость сближения вдоль нормали к звезде, AU/с.</param>
    /// <param name="maxSpeed">Максимальная скорость корабля в обычном полёте, AU/с.</param>
    /// <param name="shipDestroyed">Разрушен ли корабль этим контактом.</param>
    /// <returns><see langword="true"/>, если это таран чёрной дыры на полной скорости.</returns>
    public static bool IsFullSpeedBlackHoleRam(
        SpectralClass star,
        ContactKind contact,
        double closingSpeed,
        double maxSpeed,
        bool shipDestroyed)
    {
        if (star != SpectralClass.BlackHole)
        {
            return false;
        }

        if (contact != ContactKind.Star || !shipDestroyed)
        {
            return false;
        }

        if (!double.IsFinite(closingSpeed) || !double.IsFinite(maxSpeed) || maxSpeed <= 0.0)
        {
            return false;
        }

        if (closingSpeed <= 0.0)
        {
            return false;
        }

        return closingSpeed >= maxSpeed * MinimumSpeedFraction;
    }
}