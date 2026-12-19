using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.MultiStar;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.MapUx;

/// <summary>Тон строки карточки объекта (для цвета в UI).</summary>
public enum MapUxCardTone
{
    /// <summary>Обычный текст.</summary>
    Normal = 0,

    /// <summary>Приглушённый текст.</summary>
    Dim = 1,

    /// <summary>Акцент (корабль, статус).</summary>
    Accent = 2,

    /// <summary>Хороший/доступный статус.</summary>
    Good = 3,

    /// <summary>Предупреждение.</summary>
    Warning = 4,

    /// <summary>Опасность/отказ.</summary>
    Danger = 5,

    /// <summary>Выбранный объект.</summary>
    Selection = 6,
}

/// <summary>Строка карточки объекта: подпись и значение.</summary>
/// <param name="Label">Короткая подпись поля (может быть пустой для свободной строки).</param>
/// <param name="Value">Значение.</param>
/// <param name="Tone">Тон отображения.</param>
public readonly record struct MapUxCardLine(string Label, string Value, MapUxCardTone Tone = MapUxCardTone.Normal);

/// <summary>Секция карточки объекта с заголовком.</summary>
/// <param name="Title">Заголовок секции.</param>
/// <param name="Lines">Строки секции.</param>
public sealed record MapUxCardSection(string Title, IReadOnlyList<MapUxCardLine> Lines);

/// <summary>Готовая карточка выбранного объекта для боковой колонки.</summary>
/// <param name="Title">Имя объекта или «???» для неизвестного.</param>
/// <param name="Subtitle">Короткая строка типа/уровня.</param>
/// <param name="Breadcrumb">Путь по иерархии.</param>
/// <param name="IsKnown">Известен ли объект.</param>
/// <param name="Danger">Оценка опасности.</param>
/// <param name="Sections">Секции карточки.</param>
public sealed record MapUxCard(
    string Title,
    string Subtitle,
    string Breadcrumb,
    bool IsKnown,
    MapUxDangerLevel Danger,
    IReadOnlyList<MapUxCardSection> Sections);

/// <summary>Входные данные карточки выбранного объекта (только доступные данные карты).</summary>
public sealed record MapUxCardInput
{
    /// <summary>Выбранный узел.</summary>
    public required UniverseNode Node { get; init; }

    /// <summary>Расстояние от центра карты (ViewFocus), св. лет.</summary>
    public double DistanceToFocusLy { get; init; }

    /// <summary>Расстояние от текущего узла корабля, св. лет.</summary>
    public double DistanceToHomeLy { get; init; }

    /// <summary>Совпадает ли узел с текущим узлом корабля.</summary>
    public bool IsHome { get; init; }

    /// <summary>Известен ли объект (для тумана неизвестного).</summary>
    public bool IsKnown { get; init; } = true;

    /// <summary>Строка хлебных крошек (может быть пустой).</summary>
    public string Breadcrumb { get; init; } = string.Empty;

    /// <summary>Закладка узла или <see langword="null"/>.</summary>
    public MapUxBookmarkEntry? Bookmark { get; init; }

    /// <summary>Данные системы для звезды (если доступны).</summary>
    public StarSystemData? System { get; init; }

    /// <summary>Данные галактики для узла-галактики (если доступны).</summary>
    public GalaxyData? Galaxy { get; init; }

    /// <summary>Спланированный маршрут по точкам (или <see langword="null"/>).</summary>
    public MapUxRouteResult? Route { get; init; }

    /// <summary>
    /// Производная сводка кратной системы для этой звезды (или <see langword="null"/> для одиночной).
    /// </summary>
    /// <remarks>
    /// Считается отдельным детерминированным слоем (<c>MultiStarComposition</c> /
    /// <c>MultiStarMapInfo</c>) и не меняет golden-данные <see cref="System"/>. UI кэширует её по узлу,
    /// чтобы не пересчитывать расписание затмений каждый кадр.
    /// </remarks>
    public MultiStarMapInfo? MultiStar { get; init; }
}

/// <summary>
/// Детерминированная сборка карточки выбранного объекта из доступных данных карты:
/// тип, путь, расстояние, опасность, станция/фракция/экономика, статус исследования,
/// закладка и сводка маршрута. Недоступные данные не выдумываются, а честно помечаются.
/// </summary>
public static class MapUxCardBuilder
{
    /// <summary>Максимум строк участков маршрута в карточке.</summary>
    public const int MaxRouteStepLines = 4;

    /// <summary>Собирает карточку выбранного объекта.</summary>
    /// <param name="input">Данные узла и окружения.</param>
    /// <returns>Готовая карточка для отрисовки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="input"/> равен <see langword="null"/>.</exception>
    public static MapUxCard Build(MapUxCardInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        UniverseNode node = input.Node;
        if (!input.IsKnown)
        {
            return BuildUnknown(input);
        }

        MapUxDangerLevel danger = EvaluateDanger(node, input.Galaxy);
        string kindLabel = UniverseMapText.Kind(node.Kind);
        string levelLabel = UniverseMapText.Level(node.Level);
        string subtitle = kindLabel + " · " + levelLabel;

        var sections = new List<MapUxCardSection> { BuildObjectSection(input, danger) };
        MapUxCardSection? details = BuildDetailsSection(input, node, danger);
        if (details is not null)
        {
            sections.Add(details);
        }

        if (input.Route is not null)
        {
            sections.Add(BuildRouteSection(input.Route));
        }

        return new MapUxCard(node.Name, subtitle, input.Breadcrumb, true, danger, sections);
    }

    /// <summary>Оценивает опасность объекта по известным признакам (класс звезды, ЧД в ядре галактики).</summary>
    /// <param name="node">Узел карты.</param>
    /// <param name="galaxy">Данные галактики или <see langword="null"/>.</param>
    /// <returns>Уровень опасности.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static MapUxDangerLevel EvaluateDanger(UniverseNode node, GalaxyData? galaxy)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Kind == UniverseNodeKind.Star)
        {
            return node.StarClass switch
            {
                SpectralClass.BlackHole => MapUxDangerLevel.Extreme,
                SpectralClass.NeutronStar => MapUxDangerLevel.High,
                SpectralClass.Binary => MapUxDangerLevel.Moderate,
                _ => MapUxDangerLevel.Low,
            };
        }

        if (node.Kind == UniverseNodeKind.Galaxy)
        {
            if (galaxy is null)
            {
                return MapUxDangerLevel.Unknown;
            }

            return galaxy.HasCentralBlackHole ? MapUxDangerLevel.High : MapUxDangerLevel.Low;
        }

        if (node.Kind is UniverseNodeKind.Universe or UniverseNodeKind.Cluster or UniverseNodeKind.LocalGroup)
        {
            return MapUxDangerLevel.Low;
        }

        return MapUxDangerLevel.Unknown;
    }

    private static MapUxCard BuildUnknown(MapUxCardInput input)
    {
        var lines = new List<MapUxCardLine>
        {
            new("тип", "неизвестно", MapUxCardTone.Dim),
            new("статус", "не исследовано", MapUxCardTone.Warning),
            new("от центра", UniverseMapText.Distance(input.DistanceToFocusLy), MapUxCardTone.Dim),
            new(string.Empty, "туман скрывает объект: летите ближе или отключите слой «неизвестное»", MapUxCardTone.Dim),
        };
        var sections = new List<MapUxCardSection>
        {
            new("ОБЪЕКТ", lines),
        };
        return new MapUxCard("???", "неизвестный объект", string.Empty, false, MapUxDangerLevel.Unknown, sections);
    }

    private static MapUxCardSection BuildObjectSection(MapUxCardInput input, MapUxDangerLevel danger)
    {
        UniverseNode node = input.Node;
        var lines = new List<MapUxCardLine>
        {
            new("тип", UniverseMapText.Kind(node.Kind) + " · " + UniverseMapText.Level(node.Level), MapUxCardTone.Normal),
        };
        if (input.Breadcrumb.Length > 0)
        {
            lines.Add(new MapUxCardLine("путь", input.Breadcrumb, MapUxCardTone.Dim));
        }

        lines.Add(new MapUxCardLine("от центра", UniverseMapText.Distance(input.DistanceToFocusLy), MapUxCardTone.Normal));
        lines.Add(new MapUxCardLine("от корабля", UniverseMapText.Distance(input.DistanceToHomeLy), MapUxCardTone.Normal));
        lines.Add(input.IsHome
            ? new MapUxCardLine("статус", "ЗДЕСЬ КОРАБЛЬ", MapUxCardTone.Accent)
            : new MapUxCardLine("статус", "исследовано", MapUxCardTone.Good));
        lines.Add(new MapUxCardLine("опасность", MapUxText.DangerLabel(danger), DangerTone(danger)));
        if (input.Bookmark is { } bookmark)
        {
            string label = bookmark.Label.Length > 0 ? bookmark.Label : "без подписи";
            lines.Add(new MapUxCardLine(
                "закладка",
                label + " · " + MapUxText.BookmarkKindLabel(bookmark.Kind),
                MapUxCardTone.Good));
        }

        lines.Add(new MapUxCardLine("координаты", UniverseMapText.Coordinates(node.PositionLy), MapUxCardTone.Dim));
        return new MapUxCardSection("ОБЪЕКТ", lines);
    }

    private static MapUxCardSection? BuildDetailsSection(MapUxCardInput input, UniverseNode node, MapUxDangerLevel danger)
    {
        var lines = new List<MapUxCardLine>();
        if (node.Kind == UniverseNodeKind.Star)
        {
            string starClass = MapUxText.StarClassLabel(node.StarClass);
            if (input.System is { } system)
            {
                lines.Add(new MapUxCardLine(
                    "класс",
                    starClass + " · планет: " + system.PlanetCount.ToString(CultureInfo.InvariantCulture),
                    MapUxCardTone.Normal));
                lines.Add(new MapUxCardLine("станция", system.HasStation ? "есть" : "нет", system.HasStation ? MapUxCardTone.Good : MapUxCardTone.Dim));
                lines.Add(new MapUxCardLine("фракция", MapUxText.FactionLabel(system.ControllingFaction), MapUxCardTone.Normal));
                lines.Add(new MapUxCardLine("экономика", MapUxText.EconomyLabel(system.Economy), MapUxCardTone.Dim));
            }
            else
            {
                lines.Add(new MapUxCardLine("класс", starClass + (node.IsDerived ? " · соседняя звезда" : " · данные системы недоступны"), MapUxCardTone.Normal));
                if (danger >= MapUxDangerLevel.High)
                {
                    lines.Add(new MapUxCardLine("особенность", danger == MapUxDangerLevel.Extreme ? "чёрная дыра: прыжок с риском" : "нейтронная звезда: излучение", MapUxCardTone.Warning));
                }
            }

            if (input.MultiStar is { } multi)
            {
                AppendMultiStarLines(lines, multi);
            }
        }
        else if (node.Kind == UniverseNodeKind.Galaxy)
        {
            if (input.Galaxy is { } galaxy)
            {
                lines.Add(new MapUxCardLine(
                    "систем",
                    galaxy.StarCount.ToString(CultureInfo.InvariantCulture) + " · " + MapUxText.GalaxyTypeLabel(galaxy.Type),
                    MapUxCardTone.Normal));
                lines.Add(new MapUxCardLine("ЧД в ядре", galaxy.HasCentralBlackHole ? "да" : "нет",
                    galaxy.HasCentralBlackHole ? MapUxCardTone.Danger : MapUxCardTone.Dim));
            }
            else
            {
                lines.Add(new MapUxCardLine("систем", "данные галактики недоступны", MapUxCardTone.Dim));
            }
        }
        else if (node.Kind == UniverseNodeKind.Cluster || node.Kind == UniverseNodeKind.LocalGroup)
        {
            lines.Add(new MapUxCardLine("радиус", UniverseMapText.Distance(node.RadiusLy), MapUxCardTone.Normal));
        }

        return lines.Count == 0 ? null : new MapUxCardSection("СИСТЕМА", lines);
    }

    /// <summary>
    /// Добавляет строки кратной системы (иерархия, свет, зоны, затмения, устойчивость) в карточку.
    /// </summary>
    /// <param name="lines">Список строк секции «СИСТЕМА».</param>
    /// <param name="multi">Производная сводка кратной системы.</param>
    private static void AppendMultiStarLines(List<MapUxCardLine> lines, MultiStarMapInfo multi)
    {
        lines.Add(new MapUxCardLine(
            "кратность",
            multi.StarCount.ToString(CultureInfo.InvariantCulture) + " светила · " + multi.ConfigurationLabel,
            MapUxCardTone.Accent));
        lines.Add(new MapUxCardLine("иерархия", multi.Notation, MapUxCardTone.Normal));
        lines.Add(new MapUxCardLine(
            "свет",
            string.Create(
                CultureInfo.InvariantCulture,
                $"доминирует {multi.DominantStarLabel} · L {multi.TotalLuminositySolar:0.###} L☉"),
            MapUxCardTone.Normal));
        if (multi.ZoneText.Length > 0)
        {
            lines.Add(new MapUxCardLine("зоны", multi.ZoneText, MapUxCardTone.Dim));
        }

        if (multi.EclipseText.Length > 0)
        {
            lines.Add(new MapUxCardLine("затмение", multi.EclipseText, MapUxCardTone.Warning));
        }

        lines.Add(new MapUxCardLine("устойчивость", multi.StabilityText, MultiStarTone(multi)));
    }

    private static MapUxCardTone MultiStarTone(MultiStarMapInfo multi)
        => multi.HasErrors || !multi.IsStable
            ? MapUxCardTone.Danger
            : (multi.AccentColor == MultiStarPaletteColor.Yellow ? MapUxCardTone.Warning : MapUxCardTone.Good);

    private static MapUxCardSection BuildRouteSection(MapUxRouteResult route)
    {
        var lines = new List<MapUxCardLine>();
        if (route.IsEmpty)
        {
            lines.Add(new MapUxCardLine("маршрут", "не задан: выберите цель", MapUxCardTone.Dim));
            lines.Add(new MapUxCardLine(string.Empty, "Enter — прямой маршрут · R — добавить точку", MapUxCardTone.Dim));
            return new MapUxCardSection("МАРШРУТ", lines);
        }

        if (route.IsFeasible)
        {
            lines.Add(new MapUxCardLine("можно",
                UniverseMapText.Distance(route.DistanceLy) + " · " + UniverseMapText.Eta(route.EtaSeconds),
                MapUxCardTone.Good));
            lines.Add(new MapUxCardLine("итого",
                "точек: " + route.WaypointIds.Count.ToString(CultureInfo.InvariantCulture)
                + " · прыжков: " + route.JumpCount.ToString(CultureInfo.InvariantCulture)
                + " · топливо: " + UniverseMapText.Fuel(route.FuelCost)
                + " · риск: " + UniverseMapText.Risk(route.Risk),
                MapUxCardTone.Normal));
        }
        else
        {
            string section = route.FailedStepIndex >= 0
                ? "участок " + (route.FailedStepIndex + 1).ToString(CultureInfo.InvariantCulture) + " · "
                : string.Empty;
            lines.Add(new MapUxCardLine("нельзя", section + UniverseMapText.Denial(route.DenialReason), MapUxCardTone.Danger));
            string hint = MapUxText.DenialHint(route.DenialReason);
            if (hint.Length > 0)
            {
                lines.Add(new MapUxCardLine("совет", hint, MapUxCardTone.Dim));
            }
        }

        int shown = Math.Min(route.Steps.Count, MaxRouteStepLines);
        for (int i = 0; i < shown; i++)
        {
            MapUxRouteStep step = route.Steps[i];
            string value = step.IsFeasible
                ? "→ «" + step.ToName + "» ✓"
                : "→ «" + step.ToName + "» × " + UniverseMapText.Denial(step.DenialReason);
            lines.Add(new MapUxCardLine(
                (i + 1).ToString(CultureInfo.InvariantCulture) + ".",
                value,
                step.IsFeasible ? MapUxCardTone.Normal : MapUxCardTone.Danger));
        }

        if (route.Steps.Count > shown)
        {
            lines.Add(new MapUxCardLine("…", "ещё участков: " + (route.Steps.Count - shown).ToString(CultureInfo.InvariantCulture), MapUxCardTone.Dim));
        }

        return new MapUxCardSection("МАРШРУТ", lines);
    }

    private static MapUxCardTone DangerTone(MapUxDangerLevel danger) => danger switch
    {
        MapUxDangerLevel.Extreme => MapUxCardTone.Danger,
        MapUxDangerLevel.High => MapUxCardTone.Warning,
        MapUxDangerLevel.Moderate => MapUxCardTone.Warning,
        MapUxDangerLevel.Low => MapUxCardTone.Good,
        _ => MapUxCardTone.Dim,
    };
}
