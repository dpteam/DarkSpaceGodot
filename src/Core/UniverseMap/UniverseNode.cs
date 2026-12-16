using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Узел многоуровневой карты мироздания: вселенная, скопление, местная группа, галактика,
/// окрестности звезды или отдельная звезда.
/// </summary>
/// <remarks>
/// <para>
/// Узел — чистая неизменяемая запись: идентификатор, иерархия, координаты и производный сид.
/// Никаких ссылок на движок, состояние симуляции или кэши здесь нет; узлы строит
/// <see cref="UniverseMap"/> детерминированно из мирового сида.
/// </para>
/// <para>
/// Координаты — в световых годах в абсолютной системе координат карты. Иерархический
/// идентификатор (<see cref="Id"/>) канонический: его можно сохранить в JSON и восстановить
/// через <see cref="UniverseNodeId"/> без хранения всего дерева.
/// </para>
/// </remarks>
/// <param name="Id">Канонический иерархический идентификатор (см. <see cref="UniverseNodeId"/>).</param>
/// <param name="ParentId">Идентификатор родительского узла или <see langword="null"/> у корня.</param>
/// <param name="Level">Уровень масштаба карты.</param>
/// <param name="Kind">Тип узла.</param>
/// <param name="Name">Процедурное имя (галактика/система) или служебное имя группы.</param>
/// <param name="PositionLy">Абсолютные координаты центра узла, световые годы.</param>
/// <param name="RadiusLy">Радиус узла на карте, световые годы.</param>
/// <param name="Seed">Сид, из которого выведены имя и данные узла.</param>
/// <param name="StarClass">Спектральный класс для звёздных узлов; <see langword="null"/> для остальных.</param>
/// <param name="ClusterIndex">Индекс скопления (−1, если не применимо).</param>
/// <param name="GroupIndex">Индекс местной группы (−1, если не применимо).</param>
/// <param name="GalaxyIndex">Индекс галактики (−1, если не применимо).</param>
/// <param name="SystemIndex">Индекс системы внутри галактики (−1, если не применимо).</param>
/// <param name="NeighborIndex">Индекс сгенерированной соседней звезды (−1 для каталожных систем).</param>
/// <param name="NeighborDepth">Глубина вложенности окрестностей (0 — каталожная звезда).</param>
/// <param name="IsDerived">
/// <see langword="true"/> для сгенерированных соседних звёзд, которых нет в <c>GalaxyData</c>.
/// </param>
public sealed record UniverseNode(
    string Id,
    string? ParentId,
    UniverseMapLevel Level,
    UniverseNodeKind Kind,
    string Name,
    Vector3D PositionLy,
    double RadiusLy,
    ulong Seed,
    SpectralClass? StarClass,
    int ClusterIndex,
    int GroupIndex,
    int GalaxyIndex,
    int SystemIndex,
    int NeighborIndex,
    int NeighborDepth,
    bool IsDerived)
{
    /// <summary>Расстояние до другого узла в световых годах.</summary>
    /// <param name="other">Другой узел карты.</param>
    /// <returns>Евклидово расстояние между центрами узлов, св. лет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public double DistanceTo(UniverseNode other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return DistanceTo(other.PositionLy);
    }

    /// <summary>Расстояние от центра узла до точки в световых годах.</summary>
    /// <param name="point">Точка в абсолютных координатах карты, св. лет.</param>
    /// <returns>Евклидово расстояние, св. лет.</returns>
    public double DistanceTo(Vector3D point)
    {
        double dx = PositionLy.X - point.X;
        double dy = PositionLy.Y - point.Y;
        double dz = PositionLy.Z - point.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    /// <summary>Каталожная ли это звезда (существует в <c>GalaxyData</c>, а не сгенерирована как соседняя).</summary>
    public bool IsCatalogStar => Kind == UniverseNodeKind.Star && !IsDerived;
}
