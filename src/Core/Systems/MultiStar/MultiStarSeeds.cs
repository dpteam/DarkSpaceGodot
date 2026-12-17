using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Чистые детерминированные сиды подсистемы кратных систем.
/// </summary>
/// <remarks>
/// Сид системы выводится из мирового сида и индекса системы с отдельным тегом
/// <see cref="SystemTag"/>, поэтому генерация не пересекается с существующей golden-генерацией
/// <c>StarSystemGenerator</c> (тег «system») и не меняет её результат.
/// </remarks>
public static class MultiStarSeeds
{
    /// <summary>Тег подсистемы кратных систем.</summary>
    public const string SystemTag = "multistar";

    /// <summary>Тег сида звезды.</summary>
    public const string StarTag = "star";

    /// <summary>Тег сида орбитального узла.</summary>
    public const string OrbitTag = "orbit";

    /// <summary>Тег сида планетной зоны.</summary>
    public const string ZoneTag = "zone";

    /// <summary>Чистый детерминированный сид системы из мирового сида и индекса.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="systemIndex">Неотрицательный индекс системы.</param>
    /// <returns>64-битный сид, одинаковый на всех платформах.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="systemIndex"/> отрицателен.</exception>
    public static ulong ForSystem(ulong worldSeed, int systemIndex)
    {
        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }

        return SeedHelper.Combine(worldSeed, SystemTag, (ulong)(uint)systemIndex);
    }

    /// <summary>Сид звезды внутри системы.</summary>
    /// <param name="systemSeed">Сид системы.</param>
    /// <param name="starIndex">Индекс звезды.</param>
    public static ulong ForStar(ulong systemSeed, int starIndex)
        => SeedHelper.Combine(systemSeed, StarTag, (ulong)(uint)starIndex);

    /// <summary>Сид орбитального узла внутри системы.</summary>
    /// <param name="systemSeed">Сид системы.</param>
    /// <param name="orbitIndex">Индекс орбитального узла.</param>
    public static ulong ForOrbit(ulong systemSeed, int orbitIndex)
        => SeedHelper.Combine(systemSeed, OrbitTag, (ulong)(uint)orbitIndex);

    /// <summary>Сид планетной зоны.</summary>
    /// <param name="systemSeed">Сид системы.</param>
    /// <param name="zoneIndex">Индекс зоны.</param>
    public static ulong ForZone(ulong systemSeed, int zoneIndex)
        => SeedHelper.Combine(systemSeed, ZoneTag, (ulong)(uint)zoneIndex);

    /// <summary>Смешивает два сида с солью (без <see cref="object.GetHashCode"/>).</summary>
    /// <param name="seedA">Первый сид.</param>
    /// <param name="seedB">Второй сид.</param>
    /// <param name="salt">Соль.</param>
    public static ulong Mix(ulong seedA, ulong seedB, ulong salt)
        => SeedHelper.Combine(seedA, seedB, salt);
}
