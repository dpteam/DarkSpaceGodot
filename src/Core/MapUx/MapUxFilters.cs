using System;
using System.Collections.Generic;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.MapUx;

/// <summary>
/// Фильтры слоёв и оверлеев карты мироздания (UX-уровень). Структурные и маркерные биты
/// отображаются в <see cref="UniverseMapLayer"/>, оверлейные (маршруты/подписи/туман) рисуются
/// поверх, а фильтры без данных честно помечены заглушками.
/// </summary>
[Flags]
public enum MapUxFilter
{
    /// <summary>Ничего не выбрано.</summary>
    None = 0,

    /// <summary>Скопления галактик.</summary>
    Clusters = 1 << 0,

    /// <summary>Местные группы.</summary>
    LocalGroups = 1 << 1,

    /// <summary>Галактики.</summary>
    Galaxies = 1 << 2,

    /// <summary>Звёзды и их окрестности.</summary>
    Stars = 1 << 3,

    /// <summary>Чёрные дыры (маркеры слоя).</summary>
    BlackHoles = 1 << 4,

    /// <summary>Пульсары (маркеры слоя).</summary>
    Pulsars = 1 << 5,

    /// <summary>Станции/поселения (маркеры слоя).</summary>
    Settlements = 1 << 6,

    /// <summary>Показывать линии и номера точек маршрута.</summary>
    Routes = 1 << 7,

    /// <summary>Показывать подписи узлов (LOD-антиколлизия).</summary>
    Labels = 1 << 8,

    /// <summary>Туман «неизвестное» для неисследованных узлов.</summary>
    UnknownFog = 1 << 9,

    /// <summary>Планеты: узлов на карте Phase 0 нет, состав показывается в карточке системы.</summary>
    Planets = 1 << 10,

    /// <summary>POI/аномалии: карта Phase 0 не хранит POI (честная заглушка).</summary>
    Poi = 1 << 11,

    /// <summary>Секреты: скрытые системы не входят в карту Phase 0 (честная заглушка).</summary>
    Secrets = 1 << 12,

    /// <summary>
    /// Аттракторы: отдельный слой 256 инвертированных галактик −1…−256 (ХАРДКОР · уровень
    /// Архитектора). По умолчанию выключен, чтобы не ломать привычный вид карты обычных галактик.
    /// </summary>
    Attractors = 1 << 13,
}

/// <summary>Описание фильтра карты для панели слоёв.</summary>
/// <param name="Filter">Флаг фильтра (один бит).</param>
/// <param name="Title">Короткое русское название.</param>
/// <param name="HasData">Есть ли данные для отображения в карте Phase 0.</param>
/// <param name="Note">Пояснение: источник данных или честная пометка о заглушке.</param>
public readonly record struct MapUxFilterInfo(MapUxFilter Filter, string Title, bool HasData, string Note);

/// <summary>
/// Каталог фильтров карты и правила переключения/отображения в слои ядра.
/// </summary>
public static class MapUxFilters
{
    /// <summary>Структурные фильтры: определяют, какие узлы иерархии видны.</summary>
    public const MapUxFilter Structural = MapUxFilter.Clusters | MapUxFilter.LocalGroups
        | MapUxFilter.Galaxies | MapUxFilter.Stars;

    /// <summary>Маркерные фильтры, отображаемые в маркерные слои ядра.</summary>
    public const MapUxFilter Markers = MapUxFilter.BlackHoles | MapUxFilter.Pulsars | MapUxFilter.Settlements;

    /// <summary>Оверлейные фильтры UI (не меняют набор узлов).</summary>
    public const MapUxFilter Overlays = MapUxFilter.Routes | MapUxFilter.Labels | MapUxFilter.UnknownFog;

    /// <summary>Фильтры без данных в карте Phase 0 (честные заглушки).</summary>
    public const MapUxFilter NoData = MapUxFilter.Planets | MapUxFilter.Poi | MapUxFilter.Secrets;

    /// <summary>Фильтры, которые реально влияют на отображение.</summary>
    public const MapUxFilter WithData = Structural | Markers | Overlays | MapUxFilter.Attractors;

    /// <summary>Описание отдельного слоя «Аттракторы» (вне основного каталога из 13 строк).</summary>
    public static readonly MapUxFilterInfo AttractorsInfo = new(
        MapUxFilter.Attractors,
        "аттракторы",
        true,
        "инвертированные галактики −1…−256 · ХАРДКОР · уровень Архитектора");

    /// <summary>Полный набор фильтров, включая заглушки.</summary>
    public const MapUxFilter All = WithData | NoData;

    /// <summary>Набор по умолчанию: вся иерархия, маршруты, подписи и туман неизвестного.</summary>
    public const MapUxFilter Default = Structural | MapUxFilter.Routes | MapUxFilter.Labels | MapUxFilter.UnknownFog;

    private static readonly MapUxFilterInfo[] Entries =
    {
        new(MapUxFilter.Clusters, "скопления", true, "карта Phase 0: 6 скоплений"),
        new(MapUxFilter.LocalGroups, "местные группы", true, "карта Phase 0: 12 групп"),
        new(MapUxFilter.Galaxies, "галактики", true, "GalaxyData: имя, тип, сид"),
        new(MapUxFilter.Stars, "звёзды", true, "StarSystemData и окрестности звёзд"),
        new(MapUxFilter.Planets, "планеты", false, "узлов планет нет: состав системы в карточке"),
        new(MapUxFilter.Settlements, "станции", true, "системы со станцией (StarSystemData)"),
        new(MapUxFilter.BlackHoles, "чёрные дыры", true, "ядра галактик и звёзды класса «чёрная дыра»"),
        new(MapUxFilter.Pulsars, "пульсары", true, "нейтронные звёзды (спектральный класс)"),
        new(MapUxFilter.Poi, "POI", false, "заглушка: карта Phase 0 не хранит POI"),
        new(MapUxFilter.Secrets, "секреты", false, "заглушка: скрытые системы вне карты Phase 0"),
        new(MapUxFilter.Routes, "маршруты", true, "линии, точки и сводка маршрута"),
        new(MapUxFilter.Labels, "подписи", true, "LOD-подписи без наложения"),
        new(MapUxFilter.UnknownFog, "неизвестное", true, "туман и «???» для неисследованных узлов"),
    };

    /// <summary>Каталог фильтров в фиксированном порядке панели слоёв.</summary>
    public static IReadOnlyList<MapUxFilterInfo> Catalog { get; } = Array.AsReadOnly(Entries);

    /// <summary>Включён ли фильтр в наборе.</summary>
    /// <param name="mask">Набор фильтров.</param>
    /// <param name="filter">Проверяемый фильтр.</param>
    /// <returns><see langword="true"/>, если фильтр включён.</returns>
    public static bool IsEnabled(MapUxFilter mask, MapUxFilter filter) => (mask & filter) == filter;

    /// <summary>Есть ли у фильтра данные для отображения.</summary>
    /// <param name="filter">Флаг фильтра.</param>
    /// <returns><see langword="false"/> для честных заглушек и нулевого фильтра.</returns>
    public static bool HasData(MapUxFilter filter)
    {
        if (filter == MapUxFilter.None || (filter & ~All) != 0)
        {
            return false;
        }

        return (filter & NoData) == 0;
    }

    /// <summary>Возвращает описание фильтра (одного бита) или <see langword="null"/>.</summary>
    /// <param name="filter">Флаг фильтра.</param>
    /// <returns>Описание либо <see langword="null"/>.</returns>
    public static MapUxFilterInfo? Find(MapUxFilter filter)
    {
        if (filter == MapUxFilter.Attractors)
        {
            return AttractorsInfo;
        }

        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Filter == filter)
            {
                return Entries[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Переключает фильтр. Заглушки без данных и неизвестные биты не меняют набор;
    /// последний структурный слой выключить нельзя; фильтр «неизвестное» и оверлеи
    /// переключаются свободно.
    /// </summary>
    /// <param name="mask">Текущий набор.</param>
    /// <param name="filter">Один флаг для переключения.</param>
    /// <returns>Новый набор (или исходный, если переключение запрещено).</returns>
    public static MapUxFilter Toggle(MapUxFilter mask, MapUxFilter filter)
    {
        if (filter == MapUxFilter.None || (filter & (filter - 1)) != 0 || (filter & All) == 0)
        {
            return Sanitize(mask);
        }

        MapUxFilter normalized = Sanitize(mask);
        if ((filter & NoData) != 0)
        {
            return normalized;
        }

        if ((normalized & filter) == filter)
        {
            MapUxFilter candidate = normalized & ~filter;
            if ((filter & Structural) != 0 && (candidate & Structural) == MapUxFilter.None)
            {
                return normalized;
            }

            return candidate;
        }

        return normalized | filter;
    }

    /// <summary>
    /// Приводит набор к безопасному виду: убирает неизвестные и no-data биты, гарантирует
    /// хотя бы один структурный слой.
    /// </summary>
    /// <param name="mask">Исходный набор.</param>
    /// <returns>Безопасный набор.</returns>
    public static MapUxFilter Sanitize(MapUxFilter mask)
    {
        MapUxFilter result = mask & WithData;
        if ((result & Structural) == MapUxFilter.None)
        {
            result |= Structural;
        }

        return result;
    }

    /// <summary>Переводит UX-фильтры в набор слоёв ядра карты (корень включается всегда).</summary>
    /// <param name="mask">Набор фильтров.</param>
    /// <returns>Набор слоёв для <see cref="UniverseMapNavigator.SetLayers"/>.</returns>
    public static UniverseMapLayer ToLayers(MapUxFilter mask)
    {
        UniverseMapLayer layers = UniverseMapLayer.Universe;
        if (IsEnabled(mask, MapUxFilter.Clusters))
        {
            layers |= UniverseMapLayer.Clusters;
        }

        if (IsEnabled(mask, MapUxFilter.LocalGroups))
        {
            layers |= UniverseMapLayer.LocalGroups;
        }

        if (IsEnabled(mask, MapUxFilter.Galaxies))
        {
            layers |= UniverseMapLayer.Galaxies;
        }

        if (IsEnabled(mask, MapUxFilter.Stars))
        {
            layers |= UniverseMapLayer.Stars;
        }

        if (IsEnabled(mask, MapUxFilter.BlackHoles))
        {
            layers |= UniverseMapLayer.BlackHoles;
        }

        if (IsEnabled(mask, MapUxFilter.Pulsars))
        {
            layers |= UniverseMapLayer.Pulsars;
        }

        if (IsEnabled(mask, MapUxFilter.Settlements))
        {
            layers |= UniverseMapLayer.Settlements;
        }

        return layers;
    }

    /// <summary>Собирает UX-фильтры из слоёв ядра и оверлеев.</summary>
    /// <param name="layers">Слои навигатора.</param>
    /// <param name="overlays">Оверлейные фильтры (маршруты/подписи/туман).</param>
    /// <returns>Набор фильтров.</returns>
    public static MapUxFilter FromLayers(UniverseMapLayer layers, MapUxFilter overlays = MapUxFilter.Routes | MapUxFilter.Labels | MapUxFilter.UnknownFog)
    {
        MapUxFilter mask = overlays & Overlays;
        if (UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.Clusters))
        {
            mask |= MapUxFilter.Clusters;
        }

        if (UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.LocalGroups))
        {
            mask |= MapUxFilter.LocalGroups;
        }

        if (UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.Galaxies))
        {
            mask |= MapUxFilter.Galaxies;
        }

        if (UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.Stars))
        {
            mask |= MapUxFilter.Stars;
        }

        if (UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.BlackHoles))
        {
            mask |= MapUxFilter.BlackHoles;
        }

        if (UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.Pulsars))
        {
            mask |= MapUxFilter.Pulsars;
        }

        if (UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.Settlements))
        {
            mask |= MapUxFilter.Settlements;
        }

        return Sanitize(mask);
    }

    /// <summary>Число включённых фильтров с данными.</summary>
    /// <param name="mask">Набор фильтров.</param>
    /// <returns>Количество включённых битов.</returns>
    public static int CountEnabled(MapUxFilter mask)
    {
        int count = 0;
        int value = (int)(mask & WithData);
        while (value != 0)
        {
            count += value & 1;
            value >>= 1;
        }

        return count;
    }
}
