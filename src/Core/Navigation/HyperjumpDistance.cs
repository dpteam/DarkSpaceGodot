using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>
/// Дистанция межзвёздного гиперпрыжка между двумя системами карты мироздания.
/// </summary>
/// <remarks>
/// <para>
/// Позиции систем считаются по тем же детерминированным правилам, что и карта
/// (<see cref="UniverseCosmology.Galaxy"/> + <see cref="StarSystemGenerator"/>): якорь галактики
/// плюс координаты системы, умноженные на <see cref="UniverseMapConfig.GalacticUnitLy"/>.
/// Повторный вызов с теми же аргументами даёт ту же дистанцию; случайности нет.
/// </para>
/// <para>
/// Метод не создаёт и не мутирует карту, не ходит в симуляцию и не тянет движковые типы. Для
/// недопустимых индексов или сбоя генерации возвращается 0 — гиперпрыжок тогда получает
/// минимальную длительность, а не падает.
/// </para>
/// </remarks>
public static class HyperjumpDistance
{
    /// <summary>Дистанция между двумя звёздными системами в св. годах.</summary>
    /// <param name="worldSeed">Мировой сид, определяющий галактики и координаты систем.</param>
    /// <param name="fromGalaxy">Индекс текущей галактики.</param>
    /// <param name="fromSystem">Индекс текущей системы.</param>
    /// <param name="toGalaxy">Индекс галактики прибытия.</param>
    /// <param name="toSystem">Индекс системы прибытия.</param>
    /// <returns>Дистанция в св. годах; 0 для той же системы или недопустимых индексов.</returns>
    public static double Between(
        ulong worldSeed,
        int fromGalaxy,
        int fromSystem,
        int toGalaxy,
        int toSystem)
    {
        if (fromGalaxy == toGalaxy && fromSystem == toSystem)
        {
            return 0.0;
        }

        if (!TrySystemPosition(worldSeed, fromGalaxy, fromSystem, out Vector3D from)
            || !TrySystemPosition(worldSeed, toGalaxy, toSystem, out Vector3D to))
        {
            return 0.0;
        }

        double dx = to.X - from.X;
        double dy = to.Y - from.Y;
        double dz = to.Z - from.Z;
        double distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        return double.IsFinite(distance) ? distance : 0.0;
    }

    /// <summary>Позиция звёздной системы на карте мироздания, св. лет от центра вселенной.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="position">Позиция системы в св. годах.</param>
    /// <returns><see langword="true"/>, если индексы допустимы и позиция вычислена.</returns>
    public static bool TrySystemPosition(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        out Vector3D position)
    {
        position = Vector3D.Zero;
        if (galaxyIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount || systemIndex < 0)
        {
            return false;
        }

        GalaxyData galaxy;
        try
        {
            galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }

        if (systemIndex >= galaxy.StarCount)
        {
            return false;
        }

        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
        Vector3D anchor = UniverseCosmology.Galaxy(worldSeed, galaxyIndex).PositionLy;
        position = new Vector3D(
            anchor.X + (system.X * UniverseMapConfig.GalacticUnitLy),
            anchor.Y + (system.Y * UniverseMapConfig.GalacticUnitLy),
            anchor.Z + (system.Z * UniverseMapConfig.GalacticUnitLy));
        return double.IsFinite(position.X) && double.IsFinite(position.Y) && double.IsFinite(position.Z);
    }
}