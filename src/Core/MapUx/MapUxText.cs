using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.MapUx;

/// <summary>Уровень опасности объекта на карте (оценка по известным данным, не выдумка).</summary>
public enum MapUxDangerLevel
{
    /// <summary>Данных для оценки нет.</summary>
    Unknown = 0,

    /// <summary>Низкая опасность.</summary>
    Low = 1,

    /// <summary>Умеренная опасность.</summary>
    Moderate = 2,

    /// <summary>Высокая опасность.</summary>
    High = 3,

    /// <summary>Экстремальная опасность.</summary>
    Extreme = 4,
}

/// <summary>
/// Русские подписи и короткие тексты UX-слоя карты мироздания (типы, опасность, фракции,
/// экономика, закладки, подсказки к отказам). Все методы детерминированы и культура-инвариантны.
/// </summary>
public static class MapUxText
{
    /// <summary>Короткий символ типа узла для маркеров и списков.</summary>
    /// <param name="kind">Тип узла.</param>
    /// <returns>Символ из шрифта по умолчанию.</returns>
    public static string NodeKindGlyph(UniverseNodeKind kind) => kind switch
    {
        UniverseNodeKind.Universe => "◈",
        UniverseNodeKind.Cluster => "◎",
        UniverseNodeKind.LocalGroup => "○",
        UniverseNodeKind.Galaxy => "●",
        UniverseNodeKind.LocalStars => "∴",
        UniverseNodeKind.Star => "·",
        _ => "•",
    };

    /// <summary>Русское название вида закладки.</summary>
    /// <param name="kind">Вид закладки.</param>
    /// <returns>Название в именительном падеже.</returns>
    public static string BookmarkKindLabel(MapUxBookmarkKind kind) => kind switch
    {
        MapUxBookmarkKind.Resource => "ресурс",
        MapUxBookmarkKind.Danger => "опасность",
        MapUxBookmarkKind.Interesting => "интересно",
        _ => "заметка",
    };

    /// <summary>Короткий символ закладки для карты и списков.</summary>
    /// <param name="kind">Вид закладки.</param>
    /// <returns>Один символ.</returns>
    public static string BookmarkKindGlyph(MapUxBookmarkKind kind) => kind switch
    {
        MapUxBookmarkKind.Resource => "+",
        MapUxBookmarkKind.Danger => "!",
        MapUxBookmarkKind.Interesting => "*",
        _ => "◆",
    };

    /// <summary>Русская подпись уровня опасности.</summary>
    /// <param name="danger">Уровень опасности.</param>
    /// <returns>Слово для карточки объекта.</returns>
    public static string DangerLabel(MapUxDangerLevel danger) => danger switch
    {
        MapUxDangerLevel.Low => "низкая",
        MapUxDangerLevel.Moderate => "умеренная",
        MapUxDangerLevel.High => "высокая",
        MapUxDangerLevel.Extreme => "экстремальная",
        _ => "нет данных",
    };

    /// <summary>Русская подпись спектрального класса звезды.</summary>
    /// <param name="spectral">Спектральный класс или <see langword="null"/>.</param>
    /// <returns>Подпись класса.</returns>
    public static string StarClassLabel(SpectralClass? spectral) => spectral switch
    {
        null => "—",
        SpectralClass.NeutronStar => "нейтронная",
        SpectralClass.BlackHole => "чёрная дыра",
        SpectralClass.Binary => "двойная",
        { } value => value.ToString(),
    };

    /// <summary>Русская подпись типа галактики.</summary>
    /// <param name="type">Тип галактики.</param>
    /// <returns>Подпись типа.</returns>
    public static string GalaxyTypeLabel(GalaxyType type) => type switch
    {
        GalaxyType.Spiral => "спиральная",
        GalaxyType.Elliptical => "эллиптическая",
        GalaxyType.Irregular => "неправильная",
        GalaxyType.Dwarf => "карликовая",
        GalaxyType.Ring => "кольцевая",
        GalaxyType.Lenticular => "линзовидная",
        GalaxyType.Peculiar => "пекулярная",
        _ => type.ToString(),
    };

    /// <summary>Русское название контролирующей фракции.</summary>
    /// <param name="faction">Фракция системы.</param>
    /// <returns>Название фракции.</returns>
    public static string FactionLabel(FactionType faction) => faction switch
    {
        FactionType.EmpireOfDawn => "Империя Зари",
        FactionType.VoidSyndicate => "Синдикат Пустоты",
        FactionType.OrderOfKeepers => "Орден Хранителей",
        FactionType.FreeClans => "Свободные Кланы",
        _ => faction.ToString(),
    };

    /// <summary>Русское название типа экономики системы.</summary>
    /// <param name="economy">Тип экономики.</param>
    /// <returns>Подпись экономики.</returns>
    public static string EconomyLabel(EconomyType economy) => economy switch
    {
        EconomyType.Agricultural => "аграрная",
        EconomyType.Industrial => "индустриальная",
        EconomyType.Technocratic => "технократическая",
        EconomyType.Religious => "религиозная",
        EconomyType.Military => "военная",
        EconomyType.Pirate => "пиратская",
        _ => economy.ToString(),
    };

    /// <summary>Короткий практический совет к причине отказа маршрута.</summary>
    /// <param name="reason">Причина отказа.</param>
    /// <returns>Подсказка, что можно сделать, или пустая строка для <see cref="RouteDenialReason.None"/>.</returns>
    public static string DenialHint(RouteDenialReason reason) => reason switch
    {
        RouteDenialReason.None => string.Empty,
        RouteDenialReason.SameNode => "выберите другой узел карты",
        RouteDenialReason.UnknownNode => "узел не найден на карте",
        RouteDenialReason.TechLocked => "переключите прогноз технологии клавишей X",
        RouteDenialReason.NoPath => "нет пути по иерархии карты",
        RouteDenialReason.RangeExceeded => "разбейте путь промежуточными точками (R)",
        RouteDenialReason.FuelInsufficient => "нужен меньший путь или больший бак",
        RouteDenialReason.TimeExceeded => "сократите маршрут или смените технологию",
        RouteDenialReason.RiskTooHigh => "выберите более безопасный маршрут",
        _ => string.Empty,
    };
}
