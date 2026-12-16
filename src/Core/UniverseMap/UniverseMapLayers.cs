using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Слои отображения карты мироздания (флаги). Структурные слои задают, какие узлы иерархии
/// показываются; маркерные — подсвечивают особые объекты, не меняя набор узлов.
/// </summary>
/// <remarks>
/// Слой <see cref="Universe"/> (корень всей вселенной) всегда включён и не переключается:
/// иначе карта теряет точку отсчёта. Структурные слои нельзя выключить все сразу — карта стала бы
/// пустой, и пользователь решил бы, что она сломана.
/// </remarks>
[Flags]
public enum UniverseMapLayer
{
    /// <summary>Ничего не выбрано.</summary>
    None = 0,

    /// <summary>Корень карты — вся вселенная.</summary>
    Universe = 1 << 0,

    /// <summary>Скопления галактик.</summary>
    Clusters = 1 << 1,

    /// <summary>Местные группы галактик.</summary>
    LocalGroups = 1 << 2,

    /// <summary>Галактики.</summary>
    Galaxies = 1 << 3,

    /// <summary>Звёзды и их системные окрестности.</summary>
    Stars = 1 << 4,

    /// <summary>Чёрные дыры: ядра галактик и звёзды класса «чёрная дыра».</summary>
    BlackHoles = 1 << 5,

    /// <summary>Пульсары: нейтронные звёзды.</summary>
    Pulsars = 1 << 6,

    /// <summary>Аномалии: слой-заглушка, данных карты пока нет.</summary>
    Anomalies = 1 << 7,

    /// <summary>Поселения: системы со станцией (данные <c>StarSystemData</c>).</summary>
    Settlements = 1 << 8,
}

/// <summary>Описание слоя карты: название, наличие данных и пояснение.</summary>
/// <param name="Layer">Флаг слоя.</param>
/// <param name="Title">Короткое русское название для легенды.</param>
/// <param name="HasData">Есть ли источник данных в карте Phase 0.</param>
/// <param name="Note">Пояснение для панели слоёв (источник данных или честная пометка о заглушке).</param>
public readonly record struct UniverseMapLayerInfo(UniverseMapLayer Layer, string Title, bool HasData, string Note);

/// <summary>
/// Каталог слоёв карты мироздания и правила видимости узлов по слоям.
/// </summary>
/// <remarks>
/// Все методы детерминированы и не зависят от порядка вызова. Слои «чёрные дыры» и «пульсары»
/// используют реальные данные: спектральный класс звезды (<see cref="UniverseNode.StarClass"/>) и
/// признак ядра галактики (<c>GalaxyData.HasCentralBlackHole</c>). Слой «поселения» опирается на
/// <c>StarSystemData.HasStation</c>, а «аномалии» — честная заглушка: карта Phase 0 не хранит
/// аномалии, поэтому маркеров нет.
/// </remarks>
public static class UniverseMapLayers
{
    /// <summary>Структурные слои: определяют, какие узлы иерархии видны.</summary>
    public const UniverseMapLayer Structural =
        UniverseMapLayer.Clusters | UniverseMapLayer.LocalGroups | UniverseMapLayer.Galaxies | UniverseMapLayer.Stars;

    /// <summary>Слои по умолчанию: вся иерархия и корень без маркерных подсветок.</summary>
    public const UniverseMapLayer Default = UniverseMapLayer.Universe | Structural;

    /// <summary>Полный набор слоёв (включая маркерные).</summary>
    public const UniverseMapLayer All = UniverseMapLayer.Universe | Structural
        | UniverseMapLayer.BlackHoles | UniverseMapLayer.Pulsars | UniverseMapLayer.Anomalies
        | UniverseMapLayer.Settlements;

    private static readonly UniverseMapLayerInfo[] Entries =
    {
        new(UniverseMapLayer.Clusters, "скопления", true, "карта Phase 0: 6 скоплений"),
        new(UniverseMapLayer.LocalGroups, "местные группы", true, "карта Phase 0: 12 групп"),
        new(UniverseMapLayer.Galaxies, "галактики", true, "GalaxyData: имя, тип, сид"),
        new(UniverseMapLayer.Stars, "звёзды", true, "StarSystemData и окрестности звёзд"),
        new(UniverseMapLayer.BlackHoles, "чёрные дыры", true, "ядра галактик и звёзды класса «чёрная дыра»"),
        new(UniverseMapLayer.Pulsars, "пульсары", true, "нейтронные звёзды (спектральный класс)"),
        new(UniverseMapLayer.Settlements, "поселения", true, "системы со станцией (StarSystemData)"),
        new(UniverseMapLayer.Anomalies, "аномалии", false, "заглушка: данных нет (аномалии — Phase 2)"),
    };

    /// <summary>Каталог переключаемых слоёв в фиксированном порядке легенды.</summary>
    public static IReadOnlyList<UniverseMapLayerInfo> Catalog { get; } = Array.AsReadOnly(Entries);

    /// <summary>Включён ли слой в наборе.</summary>
    /// <param name="mask">Набор слоёв.</param>
    /// <param name="layer">Проверяемый слой.</param>
    /// <returns><see langword="true"/>, если слой включён.</returns>
    public static bool IsEnabled(UniverseMapLayer mask, UniverseMapLayer layer) => (mask & layer) == layer;

    /// <summary>
    /// Переключает слой. Последний структурный слой выключить нельзя (набор вернётся без изменений),
    /// корень <see cref="UniverseMapLayer.Universe"/> не переключается.
    /// </summary>
    /// <param name="mask">Текущий набор слоёв.</param>
    /// <param name="layer">Переключаемый слой.</param>
    /// <returns>Новый набор слоёв.</returns>
    public static UniverseMapLayer Toggle(UniverseMapLayer mask, UniverseMapLayer layer)
    {
        if (layer == UniverseMapLayer.None || layer == UniverseMapLayer.Universe)
        {
            return mask | UniverseMapLayer.Universe;
        }

        UniverseMapLayer normalized = mask | UniverseMapLayer.Universe;
        if ((normalized & layer) == layer)
        {
            UniverseMapLayer candidate = normalized & ~layer;
            return (candidate & Structural) == UniverseMapLayer.None ? normalized : candidate;
        }

        return normalized | layer;
    }

    /// <summary>
    /// Виден ли узел при заданном наборе слоёв. Звёзды с особым классом (чёрная дыра, нейтронная
    /// звезда) остаются видимыми, если включён соответствующий маркерный слой.
    /// </summary>
    /// <param name="mask">Набор слоёв.</param>
    /// <param name="node">Узел карты.</param>
    /// <returns><see langword="true"/>, если узел нужно рисовать.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static bool IsNodeVisible(UniverseMapLayer mask, UniverseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        UniverseMapLayer normalized = mask | UniverseMapLayer.Universe;
        switch (node.Kind)
        {
            case UniverseNodeKind.Universe:
                return true;
            case UniverseNodeKind.Cluster:
                return IsEnabled(normalized, UniverseMapLayer.Clusters);
            case UniverseNodeKind.LocalGroup:
                return IsEnabled(normalized, UniverseMapLayer.LocalGroups);
            case UniverseNodeKind.Galaxy:
                return IsEnabled(normalized, UniverseMapLayer.Galaxies);
            case UniverseNodeKind.Star:
            case UniverseNodeKind.LocalStars:
                if (IsEnabled(normalized, UniverseMapLayer.Stars))
                {
                    return true;
                }

                if (node.StarClass == SpectralClass.BlackHole)
                {
                    return IsEnabled(normalized, UniverseMapLayer.BlackHoles);
                }

                if (node.StarClass == SpectralClass.NeutronStar)
                {
                    return IsEnabled(normalized, UniverseMapLayer.Pulsars);
                }

                return false;
            default:
                return false;
        }
    }

    /// <summary>Возвращает описание слоя или <see langword="null"/> для неизвестного флага.</summary>
    /// <param name="layer">Флаг слоя.</param>
    /// <returns>Описание слоя либо <see langword="null"/>.</returns>
    public static UniverseMapLayerInfo? Find(UniverseMapLayer layer)
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Layer == layer)
            {
                return Entries[i];
            }
        }

        return null;
    }
}