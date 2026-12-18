using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Generation;

/// <summary>
/// «Стартовый район» — детерминированная безопасная зона в ядре галактики 0.
/// </summary>
/// <remarks>
/// <para>
/// Район задаётся только данными системы (индекс галактики и галактические координаты), поэтому
/// его одинаково видят все подсистемы: генератор планет, поселения, диковинки, карта и полёт.
/// Никакого скрытого состояния или мирового сида не требуется.
/// </para>
/// <para>
/// <see cref="StarSystemGenerator"/> ставит центры систем на расстоянии 2..40 единиц от центра
/// галактики, поэтому нижняя граница <see cref="MinRadius"/> отсекает синтетические системы-заглушки
/// с координатами (0, 0, 0), а верхняя <see cref="MaxRadius"/> оставляет компактное ядро, где
/// игрок начинает игру. Планеты района генерируются по «мягкому» профилю (см. <see cref="PlanetGenerator"/>),
/// а стартовая система всегда выбирается внутри района (<see cref="StartingSystemSelector"/>).
/// </para>
/// </remarks>
public static class StarterNeighborhood
{
    /// <summary>Галактика, в которой находится стартовый район.</summary>
    public const int NeighborhoodGalaxyIndex = 0;

    /// <summary>Минимальное расстояние от центра галактики: ниже него расположены только заглушки, не район.</summary>
    public const double MinRadius = 2.0;

    /// <summary>Максимальное расстояние от центра галактики для стартового района.</summary>
    public const double MaxRadius = 14.0;

    /// <summary>Проверяет, входит ли система в стартовый район.</summary>
    /// <param name="system">Данные системы.</param>
    /// <returns><see langword="true"/>, если система в галактике 0 и внутри радиуса района.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static bool Contains(StarSystemData system)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (system.GalaxyIndex != NeighborhoodGalaxyIndex)
        {
            return false;
        }

        double squaredRadius = (system.X * system.X) + (system.Y * system.Y) + (system.Z * system.Z);
        return squaredRadius >= MinRadius * MinRadius && squaredRadius <= MaxRadius * MaxRadius;
    }

    /// <summary>Проверяет, входит ли система по индексу галактики и координатам в стартовый район.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="x">Галактическая координата X.</param>
    /// <param name="y">Галактическая координата Y.</param>
    /// <param name="z">Галактическая координата Z.</param>
    public static bool Contains(int galaxyIndex, double x, double y, double z)
    {
        if (galaxyIndex != NeighborhoodGalaxyIndex)
        {
            return false;
        }

        double squaredRadius = (x * x) + (y * y) + (z * z);
        return squaredRadius >= MinRadius * MinRadius && squaredRadius <= MaxRadius * MaxRadius;
    }
}