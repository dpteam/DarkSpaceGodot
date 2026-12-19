using System;
using System.Collections.Generic;

namespace DarkSpace.Core.MapUx;

/// <summary>Логические действия карты мироздания для справки и подсказок.</summary>
public enum MapUxAction
{
    /// <summary>Панорама карты.</summary>
    Pan,

    /// <summary>Зум ближе/дальше.</summary>
    Zoom,

    /// <summary>Прямой выбор уровня масштаба.</summary>
    Levels,

    /// <summary>Уровень выше (к родителю фокуса).</summary>
    Parent,

    /// <summary>Фокус на выбранном узле.</summary>
    FocusSelected,

    /// <summary>Центрировать карту (сбросить панораму).</summary>
    Center,

    /// <summary>Поворот/наклон карты.</summary>
    Rotate,

    /// <summary>Переключить объёмную (3D) и плоскую (2D) карту.</summary>
    ToggleViewMode,

    /// <summary>Перебрать видимые узлы с клавиатуры/геймпада.</summary>
    CycleSelection,

    /// <summary>Выбрать узел под указателем.</summary>
    Select,

    /// <summary>Прямой маршрут к выбранному узлу (просмотр плана).</summary>
    ConfirmRoute,

    /// <summary>Лететь к выбранному узлу/цели: заказ на полёт и закрытие карты.</summary>
    FlyToTarget,

    /// <summary>Открыть посещённые места и возврат.</summary>
    VisitedPlaces,

    /// <summary>Показать/скрыть метки посещённых мест на карте.</summary>
    ToggleVisitedMarkers,

    /// <summary>Добавить выбранный узел точкой маршрута.</summary>
    AddWaypoint,

    /// <summary>Убрать последнюю точку маршрута.</summary>
    RemoveWaypoint,

    /// <summary>Очистить маршрут.</summary>
    ClearRoute,

    /// <summary>Поставить/снять закладку.</summary>
    Bookmark,

    /// <summary>Сменить вид закладки.</summary>
    BookmarkKind,

    /// <summary>Поиск по имени/типу/id.</summary>
    Search,

    /// <summary>Слои и фильтры.</summary>
    Layers,

    /// <summary>Быстро переключить подписи.</summary>
    ToggleLabels,

    /// <summary>Прогноз технологии.</summary>
    TechPreview,

    /// <summary>Справка и легенда.</summary>
    Help,

    /// <summary>Назад / отмена / закрыть.</summary>
    Back,
}

/// <summary>Одна строка справки по управлению картой.</summary>
/// <param name="Action">Действие.</param>
/// <param name="Group">Группа строки справки.</param>
/// <param name="Keys">Клавиши/мышь для клавиатуры.</param>
/// <param name="Pad">Глифы/шаблоны геймпада (подставляются через <c>Controls.Format</c>).</param>
/// <param name="Description">Что делает действие.</param>
public sealed record MapUxHotkeyInfo(MapUxAction Action, string Group, string Keys, string Pad, string Description);

/// <summary>Каталог горячих клавиш карты мироздания: единый источник для справки и футера.</summary>
public static class MapUxHotkeys
{
    /// <summary>Группа «Навигация».</summary>
    public const string GroupNavigation = "НАВИГАЦИЯ";

    /// <summary>Группа «Маршрут».</summary>
    public const string GroupRoute = "МАРШРУТ";

    /// <summary>Группа «Слои и поиск».</summary>
    public const string GroupLayers = "СЛОИ И ПОИСК";

    /// <summary>Группа «Прочее».</summary>
    public const string GroupOther = "ПРОЧЕЕ";

    private static readonly MapUxHotkeyInfo[] Entries =
    {
        new(MapUxAction.Pan, GroupNavigation, "WASD / стрелки / drag ЛКМ", "{pad_v} / LS", "панорама карты"),
        new(MapUxAction.Zoom, GroupNavigation, "+ − / PgUp PgDn / колесо", "{page_up} / {page_down}", "зум ближе / дальше"),
        new(MapUxAction.Levels, GroupNavigation, "1–6", "{tab_prev} / {tab_next}", "уровень: 1 вселенная … 6 системы"),
        new(MapUxAction.Parent, GroupNavigation, "Backspace / ПКМ", "—", "назад по иерархии и истории"),
        new(MapUxAction.Select, GroupNavigation, "ЛКМ по маркеру", "—", "выбрать узел"),
        new(MapUxAction.FocusSelected, GroupNavigation, "F / двойной клик", "R3", "сфокусироваться на выбранном"),
        new(MapUxAction.Center, GroupNavigation, "Space / кнопка ◎", "L3", "центрировать карту"),
        new(MapUxAction.Rotate, GroupNavigation, "Q / E / Home / End", "RS", "поворот и наклон карты"),
        new(MapUxAction.ToggleViewMode, GroupNavigation, "Z", "{ship_view}", "режим карты: объёмный 3D ↔ плоский 2D"),
        new(MapUxAction.CycleSelection, GroupNavigation, "[ / ]", "{autonav}/{map_toggle}", "следующий / предыдущий видимый узел"),
        new(MapUxAction.ConfirmRoute, GroupRoute, "T", "{map_target}", "подготовить маршрут к выбранному (план)"),
        new(MapUxAction.FlyToTarget, GroupRoute, "Enter / 2×клик", "{confirm}/{abandon}", "ЛЕТЕТЬ СЮДА: заказ на полёт и возврат в полёт"),
        new(MapUxAction.VisitedPlaces, GroupRoute, "I", "—", "посещённые места и возврат"),
        new(MapUxAction.ToggleVisitedMarkers, GroupLayers, "M", "—", "метки посещённых мест на карте"),
        new(MapUxAction.AddWaypoint, GroupRoute, "R", "—", "добавить выбранный точкой маршрута"),
        new(MapUxAction.RemoveWaypoint, GroupRoute, "Shift+R", "—", "убрать последнюю точку маршрута"),
        new(MapUxAction.ClearRoute, GroupRoute, "C", "—", "очистить маршрут"),
        new(MapUxAction.Bookmark, GroupRoute, "B", "—", "поставить / снять закладку"),
        new(MapUxAction.BookmarkKind, GroupRoute, "Shift+B", "—", "сменить вид закладки"),
        new(MapUxAction.Search, GroupLayers, "/", "—", "поиск по имени, id или типу"),
        new(MapUxAction.Layers, GroupLayers, "Tab", "{guide}", "слои и фильтры"),
        new(MapUxAction.ToggleLabels, GroupLayers, "L", "—", "быстро скрыть / показать подписи"),
        new(MapUxAction.TechPreview, GroupOther, "X", "—", "прогноз технологии"),
        new(MapUxAction.Help, GroupOther, "? / H / F1", "{palette}", "справка и легенда"),
        new(MapUxAction.Back, GroupOther, "Esc", "{back}", "закрыть слой (поиск/слои/справка), затем карту"),
    };

    /// <summary>Полный каталог строк справки в фиксированном порядке.</summary>
    public static IReadOnlyList<MapUxHotkeyInfo> Catalog { get; } = Array.AsReadOnly(Entries);

    /// <summary>Находит строку справки по действию.</summary>
    /// <param name="action">Действие.</param>
    /// <returns>Строка справки или <see langword="null"/>.</returns>
    public static MapUxHotkeyInfo? Find(MapUxAction action)
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Action == action)
            {
                return Entries[i];
            }
        }

        return null;
    }

    /// <summary>Клавиши действия для клавиатуры.</summary>
    /// <param name="action">Действие.</param>
    /// <returns>Строка клавиш или пустая строка.</returns>
    public static string KeysFor(MapUxAction action) => Find(action)?.Keys ?? string.Empty;

    /// <summary>Шаблон глифов геймпада для действия.</summary>
    /// <param name="action">Действие.</param>
    /// <returns>Шаблон с токенами <c>{confirm}</c> и т. п. или «—».</returns>
    public static string PadFor(MapUxAction action) => Find(action)?.Pad ?? "—";
}

/// <summary>Контекст подсказок футера карты.</summary>
public enum MapUxHintContext
{
    /// <summary>Обычный просмотр карты.</summary>
    Map,

    /// <summary>Ввод строки поиска.</summary>
    Search,

    /// <summary>Панель слоёв и фильтров.</summary>
    Layers,

    /// <summary>Экран справки.</summary>
    Help,
}

/// <summary>Сборка двухстрочных подсказок футера под устройство и контекст.</summary>
public static class MapUxHints
{
    /// <summary>Строки подсказок футера: первая и вторая.</summary>
    /// <param name="context">Контекст панели.</param>
    /// <param name="gamepad">true — подсказки с токенами геймпада для <c>Controls.Format</c>.</param>
    /// <returns>Пара строк подсказок.</returns>
    public static (string First, string Second) Footer(MapUxHintContext context, bool gamepad)
    {
        if (gamepad)
        {
            return context switch
            {
                MapUxHintContext.Search => (
                    "{pad_v} выбор · {confirm} прыжок · {back} отмена",
                    "поиск по имени, id или типу: «звезда:имя», «галактика:»"),
                MapUxHintContext.Layers => (
                    "{pad_v} фильтр · {confirm} вкл/выкл · {back} закрыть",
                    "фильтры [–] — честные заглушки: данных в карте Phase 0 нет"),
                MapUxHintContext.Help => (
                    "{back}/{confirm} закрыть справку",
                    "все действия работают и на клавиатуре, и на геймпаде"),
                _ => (
                    "{pad_v}/LS панорама · {page_up}/{page_down} зум · {tab_prev}/{tab_next} уровень · RS поворот",
                    "{autonav}/{map_toggle} выбор · {ship_view} 2D/3D · {confirm} лететь · {guide} слои · {back} слой/карта"),
            };
        }

        return context switch
        {
            MapUxHintContext.Search => (
                "ввод: имя, id или тип · ↑↓ выбор · Enter прыжок · Esc отмена · Backspace стереть",
                "примеры: «звезда:имя», «галактика:имя», «скопление:», точный id узла"),
            MapUxHintContext.Layers => (
                "↑↓/W S выбор · Enter вкл/выкл · 1–9 быстрый выбор · ЛКМ по строке · Tab/Esc закрыть",
                "фильтры [–] — честные заглушки: данных в карте Phase 0 нет"),
            MapUxHintContext.Help => (
                "Esc/Enter/H закрыть справку · ? помощь · Tab слои · / поиск",
                "легенда слева, управление справа; глифы геймпада подставлены по устройству"),
            _ => (
                "WASD панорама · +/−/колесо зум · 1–6 уровень · ЛКМ выбор · [ ] выбор с клавиатуры · Space центр",
                "Q/E поворот · Home/End наклон · Z 2D/3D · F фокус · Tab слои · Enter лететь · T план · / поиск"),
        };
    }

    /// <summary>Строки справки для экрана «?»: действие, клавиатура, геймпад (шаблон), описание.</summary>
    /// <param name="gamepad">Форматировать ли колонку геймпада под устройство (иначе вернуть шаблоны).</param>
    /// <returns>Строки справки в порядке каталога.</returns>
    public static IReadOnlyList<string> HelpRows(bool gamepad = false)
    {
        var rows = new List<string>(MapUxHotkeys.Catalog.Count);
        for (int i = 0; i < MapUxHotkeys.Catalog.Count; i++)
        {
            MapUxHotkeyInfo info = MapUxHotkeys.Catalog[i];
            string pad = gamepad ? info.Pad : "—";
            rows.Add(info.Keys + "  |  " + pad + "  |  " + info.Description);
        }

        return rows;
    }
}
