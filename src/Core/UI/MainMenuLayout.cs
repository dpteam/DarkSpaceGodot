using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>
/// Смысловая секция главного меню: игра, мир/творчество или системные действия.
/// </summary>
public enum MainMenuSection
{
    /// <summary>Основные игровые действия: продолжить, новая игра, загрузка, сеть.</summary>
    Game = 0,

    /// <summary>Мир и творчество: пилот, достижения, сходка, «Что нового».</summary>
    World = 1,

    /// <summary>Системные действия: настройки, путеводитель, выход.</summary>
    System = 2,
}

/// <summary>
/// Идентификатор пункта главного меню. Идентификаторы не зависят от подписи и используются
/// раскладкой и тестами, чтобы порядок/группы проверялись отдельно от локализации.
/// </summary>
public enum MainMenuItemId
{
    /// <summary>Продолжить сохранённый мир (всегда первый пункт списка).</summary>
    Continue = 0,

    /// <summary>Новая игра (новый сид и станция).</summary>
    NewGame = 1,

    /// <summary>Загрузить ручной, быстрый или автослот.</summary>
    Load = 2,

    /// <summary>Сетевая игра и лобби.</summary>
    Multiplayer = 3,

    /// <summary>Редактор внешности пилота.</summary>
    PlayerEditor = 4,

    /// <summary>Достижения и прогресс пилота.</summary>
    Achievements = 5,

    /// <summary>Сходка недели.</summary>
    WeeklyGathering = 6,

    /// <summary>Что нового в сборке.</summary>
    WhatsNew = 7,

    /// <summary>Настройки звука, вида и управления.</summary>
    Settings = 8,

    /// <summary>Путеводитель по игре.</summary>
    Guide = 9,

    /// <summary>Выход из игры.</summary>
    Quit = 10,
}

/// <summary>
/// Описание пункта списка главного меню для чистой раскладки.
/// </summary>
/// <param name="Id">Идентификатор пункта.</param>
/// <param name="Section">Смысловая секция.</param>
/// <param name="Label">Каноническая подпись (сцена может подставлять динамический текст).</param>
/// <param name="FullWidth">Пункт занимает всю ширину секции, а не половину колонки.</param>
public sealed record MainMenuItemSpec(
    MainMenuItemId Id,
    MainMenuSection Section,
    string Label,
    bool FullWidth = false);

/// <summary>
/// Прямоугольник раскладки главного меню в логических пикселях 640×480 без зависимости от Godot.
/// </summary>
/// <param name="X">Левый край.</param>
/// <param name="Y">Верхний край.</param>
/// <param name="Width">Ширина (не меньше нуля).</param>
/// <param name="Height">Высота (не меньше нуля).</param>
public readonly record struct MainMenuRect(float X, float Y, float Width, float Height)
{
    /// <summary>Правый край (не включительно при проверке пересечений).</summary>
    public float Right => X + Width;

    /// <summary>Нижний край (не включительно при проверке пересечений).</summary>
    public float Bottom => Y + Height;

    /// <summary>Пустой прямоугольник (нулевая или отрицательная ширина/высота).</summary>
    public bool IsEmpty => Width <= 0f || Height <= 0f;

    /// <summary>
    /// Проверяет строгое пересечение площадей: касание краями пересечением не считается.
    /// </summary>
    /// <param name="other">Второй прямоугольник.</param>
    /// <returns><see langword="true"/>, если площади перекрываются.</returns>
    public bool Intersects(MainMenuRect other)
        => !IsEmpty && !other.IsEmpty
            && X < other.Right && other.X < Right
            && Y < other.Bottom && other.Y < Bottom;
}

/// <summary>Размещённый пункт меню: идентификатор, секция, строка/колонка и прямоугольник.</summary>
/// <param name="Id">Идентификатор пункта.</param>
/// <param name="Section">Секция пункта.</param>
/// <param name="Order">Порядок в общем списке (0 — первый пункт).</param>
/// <param name="Row">Строка внутри секции (0 — первая).</param>
/// <param name="Column">Колонка внутри строки (0/1; у широкого пункта — 0).</param>
/// <param name="FullWidth">Пункт занимает всю ширину секции.</param>
/// <param name="Rect">Итоговый прямоугольник в кадре.</param>
public readonly record struct MainMenuItemLayout(
    MainMenuItemId Id,
    MainMenuSection Section,
    int Order,
    int Row,
    int Column,
    bool FullWidth,
    MainMenuRect Rect);

/// <summary>Размещённая секция меню с заголовком и списком пунктов.</summary>
public sealed class MainMenuSectionLayout
{
    /// <summary>Создаёт размещённую секцию.</summary>
    /// <param name="section">Смысловая секция.</param>
    /// <param name="title">Заголовок секции.</param>
    /// <param name="order">Порядок секции сверху вниз.</param>
    /// <param name="headerRect">Прямоугольник заголовка.</param>
    /// <param name="bounds">Границы секции вместе с заголовком.</param>
    /// <param name="items">Пункты секции в порядке отображения.</param>
    public MainMenuSectionLayout(
        MainMenuSection section,
        string title,
        int order,
        MainMenuRect headerRect,
        MainMenuRect bounds,
        IReadOnlyList<MainMenuItemLayout> items)
    {
        Section = section;
        Title = title ?? string.Empty;
        Order = order;
        HeaderRect = headerRect;
        Bounds = bounds;
        Items = items ?? Array.Empty<MainMenuItemLayout>();
    }

    /// <summary>Смысловая секция.</summary>
    public MainMenuSection Section { get; }

    /// <summary>Заголовок секции («ИГРА», «МИР И ТВОРЧЕСТВО», «СИСТЕМА»).</summary>
    public string Title { get; }

    /// <summary>Порядок секции сверху вниз.</summary>
    public int Order { get; }

    /// <summary>Прямоугольник заголовка секции.</summary>
    public MainMenuRect HeaderRect { get; }

    /// <summary>Границы секции вместе с заголовком.</summary>
    public MainMenuRect Bounds { get; }

    /// <summary>Пункты секции в порядке отображения.</summary>
    public IReadOnlyList<MainMenuItemLayout> Items { get; }
}

/// <summary>
/// Итог раскладки главного меню: прямоугольники заголовка, секций и пунктов, а также
/// выбранный масштаб/размеры шрифтов для текущего числа пунктов.
/// </summary>
public sealed class MainMenuLayoutResult
{
    /// <summary>Создаёт результат раскладки.</summary>
    public MainMenuLayoutResult(
        MainMenuRect titleRect,
        MainMenuRect menuBounds,
        IReadOnlyList<MainMenuSectionLayout> sections,
        IReadOnlyList<MainMenuItemLayout> items,
        float scale,
        int buttonFontSize,
        int sectionFontSize,
        float buttonHeight,
        float rowGap,
        float columnGap,
        float columnWidth,
        bool fits)
    {
        TitleRect = titleRect;
        MenuBounds = menuBounds;
        Sections = sections ?? Array.Empty<MainMenuSectionLayout>();
        Items = items ?? Array.Empty<MainMenuItemLayout>();
        Scale = scale;
        ButtonFontSize = buttonFontSize;
        SectionFontSize = sectionFontSize;
        ButtonHeight = buttonHeight;
        RowGap = rowGap;
        ColumnGap = columnGap;
        ColumnWidth = columnWidth;
        Fits = fits;
    }

    /// <summary>Прямоугольник заголовка игры.</summary>
    public MainMenuRect TitleRect { get; }

    /// <summary>Границы всего блока меню (заголовки секций и пункты).</summary>
    public MainMenuRect MenuBounds { get; }

    /// <summary>Секции сверху вниз.</summary>
    public IReadOnlyList<MainMenuSectionLayout> Sections { get; }

    /// <summary>Все пункты в порядке отображения.</summary>
    public IReadOnlyList<MainMenuItemLayout> Items { get; }

    /// <summary>Масштаб вертикальных размеров (1 — проектный, меньше — уплотнение под число пунктов).</summary>
    public float Scale { get; }

    /// <summary>Размер шрифта кнопок в логических пикселях.</summary>
    public int ButtonFontSize { get; }

    /// <summary>Размер шрифта заголовков секций.</summary>
    public int SectionFontSize { get; }

    /// <summary>Высота кнопки в логических пикселях.</summary>
    public float ButtonHeight { get; }

    /// <summary>Вертикальный зазор между строками внутри секции.</summary>
    public float RowGap { get; }

    /// <summary>Горизонтальный зазор между колонками.</summary>
    public float ColumnGap { get; }

    /// <summary>Ширина одной колонки (половина доступной ширины минус зазор).</summary>
    public float ColumnWidth { get; }

    /// <summary>
    /// Все пункты помещаются между заголовком и строкой подсказок (с нижним отступом).
    /// </summary>
    public bool Fits { get; }

    /// <summary>
    /// Ищет размещённый пункт по идентификатору (первое совпадение).
    /// </summary>
    /// <param name="id">Идентификатор пункта.</param>
    /// <param name="item">Найденный пункт либо значение по умолчанию.</param>
    /// <returns><see langword="true"/>, если пункт найден.</returns>
    public bool TryGetItem(MainMenuItemId id, out MainMenuItemLayout item)
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (Items[i].Id == id)
            {
                item = Items[i];
                return true;
            }
        }

        item = default;
        return false;
    }
}

/// <summary>
/// Входные параметры раскладки главного меню. По умолчанию — базовый кадр PS1 640×480,
/// левая колонка 20…360 px (правее — планета), заголовок сверху, подсказки снизу.
/// </summary>
public sealed record MainMenuLayoutRequest
{
    /// <summary>Ширина кадра (по умолчанию 640).</summary>
    public float FrameWidth { get; init; } = MenuPlanetComposition.RenderWidth;

    /// <summary>Высота кадра (по умолчанию 480).</summary>
    public float FrameHeight { get; init; } = MenuPlanetComposition.RenderHeight;

    /// <summary>Левый край колонки меню.</summary>
    public float Left { get; init; } = MainMenuLayout.LeftMargin;

    /// <summary>Правый край колонки меню: левее лимба планеты (≈366 px).</summary>
    public float Right { get; init; } = MainMenuLayout.ColumnRight;

    /// <summary>Верхний край заголовка.</summary>
    public float TitleTop { get; init; } = MainMenuLayout.TitleTop;

    /// <summary>Высота заголовка.</summary>
    public float TitleHeight { get; init; } = MainMenuLayout.TitleHeight;

    /// <summary>Зазор между заголовком и первой секцией.</summary>
    public float TitleGap { get; init; } = MainMenuLayout.TitleGap;

    /// <summary>Верхний край строки подсказок (ниже меню ничего не должно заходить).</summary>
    public float StatusTop { get; init; } = MainMenuLayout.StatusTop;

    /// <summary>Нижний отступ от строки подсказок.</summary>
    public float BottomGap { get; init; } = MainMenuLayout.BottomGap;

    /// <summary>Пункты меню; <see langword="null"/> — канонический список из 11 пунктов.</summary>
    public IReadOnlyList<MainMenuItemSpec>? Items { get; init; }
}

/// <summary>
/// Чистая раскладка списка главного меню: три смысловые секции, двухколоночная сетка,
/// широкие основные кнопки и динамическое уплотнение под высоту кадра и число пунктов.
/// </summary>
/// <remarks>
/// <para>
/// Геометрия рассчитана на базовое разрешение 640×480 и левую колонку шириной 340 px:
/// правая граница 360 px остаётся левее лимба крупной планеты (≈366 px в
/// <see cref="MenuPlanetComposition"/>), поэтому меню не наезжает на диск.
/// </para>
/// <para>
/// Модель не знает о Godot: <c>MainMenu</c> только переносит прямоугольники в позиции узлов,
/// а unit-тесты проверяют помещение пунктов, отсутствие пересечений и масштабирование.
/// Результат детерминирован: при одинаковом запросе прямоугольники совпадают.
/// </para>
/// </remarks>
public static class MainMenuLayout
{
    /// <summary>Левая граница колонки меню в логических пикселях.</summary>
    public const float LeftMargin = 20f;

    /// <summary>Правая граница колонки меню: левее лимба планеты и её затемнения.</summary>
    public const float ColumnRight = 360f;

    /// <summary>Верхний край заголовка.</summary>
    public const float TitleTop = 10f;

    /// <summary>Высота заголовка (совпадает с минимумом <c>MenuTitle</c>).</summary>
    public const float TitleHeight = 64f;

    /// <summary>Зазор между заголовком и первой секцией.</summary>
    public const float TitleGap = 6f;

    /// <summary>Верхний край строки подсказок (480 − 24).</summary>
    public const float StatusTop = 456f;

    /// <summary>Нижний отступ до строки подсказок.</summary>
    public const float BottomGap = 8f;

    /// <summary>Проектная высота кнопки до уплотнения.</summary>
    public const float BaseButtonHeight = 36f;

    /// <summary>Проектный размер шрифта кнопки.</summary>
    public const int BaseButtonFontSize = 15;

    /// <summary>Проектный вертикальный зазор между строками.</summary>
    public const float BaseRowGap = 6f;

    /// <summary>Проектный горизонтальный зазор между колонками.</summary>
    public const float BaseColumnGap = 8f;

    /// <summary>Проектная высота заголовка секции.</summary>
    public const float BaseSectionHeaderHeight = 18f;

    /// <summary>Проектный размер шрифта заголовка секции.</summary>
    public const int BaseSectionFontSize = 10;

    /// <summary>Зазор между заголовком секции и её первой строкой.</summary>
    public const float BaseHeaderGap = 4f;

    /// <summary>Зазор между секциями.</summary>
    public const float BaseGroupGap = 10f;

    /// <summary>Минимальный масштаб уплотнения при большом числе пунктов.</summary>
    public const float MinScale = 0.35f;

    /// <summary>Минимальная высота кнопки после уплотнения (крупнее прежних 30 px при штатном списке).</summary>
    public const float MinButtonHeight = 22f;

    /// <summary>Минимальный размер шрифта кнопки после уплотнения.</summary>
    public const int MinButtonFontSize = 10;

    /// <summary>Минимальная высота заголовка секции после уплотнения.</summary>
    public const float MinSectionHeaderHeight = 11f;

    /// <summary>Минимальный размер шрифта заголовка секции после уплотнения.</summary>
    public const int MinSectionFontSize = 7;

    private const float MinRowGap = 2f;
    private const float MinColumnGap = 4f;
    private const float MinHeaderGap = 1f;
    private const float MinGroupGap = 4f;
    private const float FitEpsilon = 0.01f;

    private static readonly MainMenuItemSpec[] DefaultItemSpecs =
    {
        new(MainMenuItemId.Continue, MainMenuSection.Game, "Продолжить", FullWidth: true),
        new(MainMenuItemId.NewGame, MainMenuSection.Game, "Новая игра", FullWidth: true),
        new(MainMenuItemId.Load, MainMenuSection.Game, "Загрузить"),
        new(MainMenuItemId.Multiplayer, MainMenuSection.Game, "Сетевая игра"),
        new(MainMenuItemId.PlayerEditor, MainMenuSection.World, "Редактор пилота"),
        new(MainMenuItemId.Achievements, MainMenuSection.World, "Достижения"),
        new(MainMenuItemId.WeeklyGathering, MainMenuSection.World, "Сходка недели"),
        new(MainMenuItemId.WhatsNew, MainMenuSection.World, "Что нового"),
        new(MainMenuItemId.Settings, MainMenuSection.System, "Настройки"),
        new(MainMenuItemId.Guide, MainMenuSection.System, "Путеводитель"),
        new(MainMenuItemId.Quit, MainMenuSection.System, "Выход", FullWidth: true),
    };

    /// <summary>Канонический список главного меню: 11 пунктов, «Продолжить» первым.</summary>
    public static IReadOnlyList<MainMenuItemSpec> DefaultItems => DefaultItemSpecs;

    /// <summary>Заголовок секции для интерфейса и тестов.</summary>
    /// <param name="section">Смысловая секция.</param>
    /// <returns>Короткий заголовок в верхнем регистре.</returns>
    public static string SectionTitle(MainMenuSection section) => section switch
    {
        MainMenuSection.Game => "ИГРА",
        MainMenuSection.World => "МИР И ТВОРЧЕСТВО",
        MainMenuSection.System => "СИСТЕМА",
        _ => "МЕНЮ",
    };

    /// <summary>Строит раскладку канонического списка для базового кадра 640×480.</summary>
    /// <returns>Результат раскладки всех 11 пунктов.</returns>
    public static MainMenuLayoutResult Compute() => Compute(new MainMenuLayoutRequest());

    /// <summary>Строит раскладку заданного списка для базового кадра 640×480.</summary>
    /// <param name="items">Пункты меню; <see langword="null"/> — канонический список.</param>
    /// <returns>Результат раскладки.</returns>
    public static MainMenuLayoutResult Compute(IReadOnlyList<MainMenuItemSpec>? items)
        => Compute(new MainMenuLayoutRequest { Items = items });

    /// <summary>
    /// Строит раскладку по явному запросу: секции сверху вниз, строки — сеткой из двух колонок,
    /// широкие пункты занимают всю ширину. При нехватке высоты размеры плавно уменьшаются.
    /// </summary>
    /// <param name="request">Параметры кадра, колонки и список пунктов.</param>
    /// <returns>Прямоугольники заголовка, секций и пунктов, масштаб и размеры шрифтов.</returns>
    /// <exception cref="ArgumentNullException">Запрос равен <see langword="null"/>.</exception>
    public static MainMenuLayoutResult Compute(MainMenuLayoutRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        IReadOnlyList<MainMenuItemSpec> items = request.Items ?? DefaultItems;
        float frameWidth = request.FrameWidth > 0f ? request.FrameWidth : request.Right;
        float frameHeight = request.FrameHeight > 0f ? request.FrameHeight : request.StatusTop;
        float left = Math.Clamp(request.Left, 0f, frameWidth);
        float right = Math.Clamp(request.Right, left, frameWidth);
        float contentWidth = Math.Max(0f, right - left);
        float titleTop = Math.Max(0f, request.TitleTop);
        float menuTop = titleTop + Math.Max(0f, request.TitleHeight) + Math.Max(0f, request.TitleGap);
        float statusTop = request.StatusTop > 0f ? Math.Min(request.StatusTop, frameHeight) : frameHeight;
        float bottomLimit = statusTop - Math.Max(0f, request.BottomGap);
        float available = Math.Max(0f, bottomLimit - menuTop);
        var titleRect = new MainMenuRect(left, titleTop, contentWidth, Math.Max(0f, request.TitleHeight));

        List<SectionPlan> sections = BuildSectionPlans(items);
        float naturalHeight = MeasureNaturalHeight(sections);
        float scale = naturalHeight <= 0f
            ? 1f
            : Math.Clamp(available / naturalHeight, MinScale, 1f);

        Metrics metrics = ScaleMetrics(scale, contentWidth);
        var placedSections = new List<MainMenuSectionLayout>(sections.Count);
        var placedItems = new List<MainMenuItemLayout>(items.Count);
        float y = menuTop;
        int order = 0;
        for (int sectionIndex = 0; sectionIndex < sections.Count; sectionIndex++)
        {
            SectionPlan plan = sections[sectionIndex];
            float sectionTop = y;
            var headerRect = new MainMenuRect(left, y, contentWidth, metrics.SectionHeaderHeight);
            y += metrics.SectionHeaderHeight + metrics.HeaderGap;

            var sectionItems = new List<MainMenuItemLayout>(plan.Rows.Count * 2);
            for (int rowIndex = 0; rowIndex < plan.Rows.Count; rowIndex++)
            {
                List<MainMenuItemSpec> row = plan.Rows[rowIndex];
                for (int columnIndex = 0; columnIndex < row.Count; columnIndex++)
                {
                    MainMenuItemSpec spec = row[columnIndex];
                    float itemX = spec.FullWidth
                        ? left
                        : left + (columnIndex * (metrics.ColumnWidth + metrics.ColumnGap));
                    float itemWidth = spec.FullWidth ? contentWidth : metrics.ColumnWidth;
                    var itemLayout = new MainMenuItemLayout(
                        spec.Id,
                        spec.Section,
                        order,
                        rowIndex,
                        spec.FullWidth ? 0 : columnIndex,
                        spec.FullWidth,
                        new MainMenuRect(itemX, y, itemWidth, metrics.ButtonHeight));
                    placedItems.Add(itemLayout);
                    sectionItems.Add(itemLayout);
                    order++;
                }

                y += metrics.ButtonHeight;
                if (rowIndex < plan.Rows.Count - 1)
                {
                    y += metrics.RowGap;
                }
            }

            var bounds = new MainMenuRect(left, sectionTop, contentWidth, y - sectionTop);
            placedSections.Add(new MainMenuSectionLayout(
                plan.Section,
                SectionTitle(plan.Section),
                sectionIndex,
                headerRect,
                bounds,
                sectionItems));

            if (sectionIndex < sections.Count - 1)
            {
                y += metrics.GroupGap;
            }
        }

        var menuBounds = new MainMenuRect(left, menuTop, contentWidth, Math.Max(0f, y - menuTop));
        return new MainMenuLayoutResult(
            titleRect,
            menuBounds,
            placedSections,
            placedItems,
            scale,
            metrics.ButtonFontSize,
            metrics.SectionFontSize,
            metrics.ButtonHeight,
            metrics.RowGap,
            metrics.ColumnGap,
            metrics.ColumnWidth,
            y <= bottomLimit + FitEpsilon);
    }

    private static List<SectionPlan> BuildSectionPlans(IReadOnlyList<MainMenuItemSpec> items)
    {
        var plans = new List<SectionPlan>(3);
        foreach (MainMenuSection section in Enum.GetValues<MainMenuSection>())
        {
            var groupItems = new List<MainMenuItemSpec>();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] is { } spec && spec.Section == section)
                {
                    groupItems.Add(spec);
                }
            }

            if (groupItems.Count == 0)
            {
                continue;
            }

            plans.Add(new SectionPlan(section, PackRows(groupItems)));
        }

        return plans;
    }

    private static List<List<MainMenuItemSpec>> PackRows(IReadOnlyList<MainMenuItemSpec> items)
    {
        var rows = new List<List<MainMenuItemSpec>>();
        var current = new List<MainMenuItemSpec>(2);
        for (int i = 0; i < items.Count; i++)
        {
            MainMenuItemSpec spec = items[i];
            if (spec.FullWidth)
            {
                if (current.Count > 0)
                {
                    rows.Add(current);
                    current = new List<MainMenuItemSpec>(2);
                }

                rows.Add(new List<MainMenuItemSpec> { spec });
                continue;
            }

            current.Add(spec);
            if (current.Count == 2)
            {
                rows.Add(current);
                current = new List<MainMenuItemSpec>(2);
            }
        }

        if (current.Count > 0)
        {
            rows.Add(current);
        }

        return rows;
    }

    private static float MeasureNaturalHeight(IReadOnlyList<SectionPlan> sections)
    {
        float height = 0f;
        for (int i = 0; i < sections.Count; i++)
        {
            SectionPlan plan = sections[i];
            height += BaseSectionHeaderHeight + BaseHeaderGap;
            height += plan.Rows.Count * BaseButtonHeight;
            height += Math.Max(0, plan.Rows.Count - 1) * BaseRowGap;
            if (i < sections.Count - 1)
            {
                height += BaseGroupGap;
            }
        }

        return height;
    }

    private static Metrics ScaleMetrics(float scale, float contentWidth)
    {
        float safeScale = float.IsFinite(scale) ? Math.Clamp(scale, MinScale, 1f) : 1f;
        float buttonHeight = Math.Max(MinButtonHeight, MathF.Floor(BaseButtonHeight * safeScale));
        float rowGap = Math.Max(MinRowGap, MathF.Floor(BaseRowGap * safeScale));
        float columnGap = Math.Max(MinColumnGap, MathF.Floor(BaseColumnGap * safeScale));
        float headerHeight = Math.Max(MinSectionHeaderHeight, MathF.Floor(BaseSectionHeaderHeight * safeScale));
        float headerGap = Math.Max(MinHeaderGap, MathF.Floor(BaseHeaderGap * safeScale));
        float groupGap = Math.Max(MinGroupGap, MathF.Floor(BaseGroupGap * safeScale));
        float columnWidth = Math.Max(0f, (contentWidth - columnGap) * 0.5f);
        int buttonFontSize = Math.Clamp(
            (int)MathF.Round(BaseButtonFontSize * safeScale),
            MinButtonFontSize,
            BaseButtonFontSize);
        int sectionFontSize = Math.Clamp(
            (int)MathF.Round(BaseSectionFontSize * safeScale),
            MinSectionFontSize,
            BaseSectionFontSize);
        return new Metrics(
            buttonHeight,
            rowGap,
            columnGap,
            headerHeight,
            headerGap,
            groupGap,
            columnWidth,
            buttonFontSize,
            sectionFontSize);
    }

    private readonly record struct SectionPlan(MainMenuSection Section, IReadOnlyList<List<MainMenuItemSpec>> Rows);

    private readonly record struct Metrics(
        float ButtonHeight,
        float RowGap,
        float ColumnGap,
        float SectionHeaderHeight,
        float HeaderGap,
        float GroupGap,
        float ColumnWidth,
        int ButtonFontSize,
        int SectionFontSize);
}