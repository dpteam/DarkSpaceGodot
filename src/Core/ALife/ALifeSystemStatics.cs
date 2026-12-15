using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Мост к существующим процедурным генераторам: выводит статические данные клетки из сида.
/// </summary>
/// <remarks>
/// Генераторы только читаются; A-Life не изменяет их и не кэширует все 46 тыс. систем —
/// описание запрашивается лениво при материализации клетки.
/// </remarks>
public static class ALifeSystemStatics
{
    /// <summary>Генерирует статическое описание системы по мировому сиду и ключу.</summary>
    /// <param name="worldSeed">Общий мировой сид.</param>
    /// <param name="key">Ключ системы (галактика 0..255, система внутри галактики).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы галактики/системы вне допустимого диапазона.</exception>
    public static SystemStaticInfo Describe(ulong worldSeed, SystemKey key)
    {
        if (key.GalaxyIndex < 0 || key.GalaxyIndex >= GalaxyGenerator.MaxGalaxyCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(key),
                key,
                $"Индекс галактики должен быть в диапазоне 0–{GalaxyGenerator.MaxGalaxyCount - 1}.");
        }

        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, key.GalaxyIndex);
        if (key.SystemIndex < 0 || key.SystemIndex >= galaxy.StarCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(key),
                key,
                $"Индекс системы должен быть в диапазоне 0–{galaxy.StarCount - 1}.");
        }

        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, key.SystemIndex);
        return new SystemStaticInfo(
            key,
            system.Name,
            system.HasStation,
            system.Economy,
            system.ControllingFaction,
            system.Seed);
    }
}
