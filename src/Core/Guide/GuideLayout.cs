using System;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Guide;

/// <summary>Размеры шрифтов панели «Путеводителя» в логических пикселях.</summary>
/// <param name="HeaderTitle">Заголовок панели.</param>
/// <param name="HeaderSubtitle">Подзаголовок панели.</param>
/// <param name="List">Строки списка.</param>
/// <param name="ListCaption">Подпись колонки статей.</param>
/// <param name="ScrollHint">Индикаторы прокрутки.</param>
/// <param name="Title">Заголовок статьи.</param>
/// <param name="Body">Тело статьи.</param>
/// <param name="Meta">Метаданные статьи (подпись источника).</param>
/// <param name="Loading">Шуточная «загрузка» DLC.</param>
/// <param name="Prompt">Кнопка предзаказа.</param>
/// <param name="FinePrint">Мелкий шрифт и оговорки.</param>
/// <param name="Disclaimer">Дисклеймер в футере.</param>
/// <param name="Hint">Строка клавиш в футере.</param>
public readonly record struct GuideFontSizes(
    int HeaderTitle,
    int HeaderSubtitle,
    int List,
    int ListCaption,
    int ScrollHint,
    int Title,
    int Body,
    int Meta,
    int Loading,
    int Prompt,
    int FinePrint,
    int Disclaimer,
    int Hint);

/// <summary>Колонки режима списка: разделы слева, статьи справа.</summary>
/// <param name="SectionsColumn">Область строк разделов.</param>
/// <param name="DividerX">X разделительной вертикали.</param>
/// <param name="DividerTop">Верх разделителя.</param>
/// <param name="DividerBottom">Низ разделителя.</param>
/// <param name="EntriesColumn">Область строк статей (уже без подписи колонки).</param>
/// <param name="CaptionBaseline">Базовая линия подписи «Раздел «…» · статей: N».</param>
/// <param name="SectionRowHeight">Высота строки раздела.</param>
/// <param name="EntryRowHeight">Высота строки статьи.</param>
/// <param name="SectionVisibleRows">Сколько строк разделов помещается.</param>
/// <param name="EntryVisibleRows">Сколько строк статей помещается.</param>
/// <param name="SectionHintBaseline">Базовая линия индикатора прокрутки разделов.</param>
/// <param name="EntryHintBaseline">Базовая линия индикатора прокрутки статей.</param>
public readonly record struct GuideListLayout(
    HudRect SectionsColumn,
    float DividerX,
    float DividerTop,
    float DividerBottom,
    HudRect EntriesColumn,
    float CaptionBaseline,
    float SectionRowHeight,
    float EntryRowHeight,
    int SectionVisibleRows,
    int EntryVisibleRows,
    float SectionHintBaseline,
    float EntryHintBaseline);

/// <summary>
/// Нижняя зона статьи: статус тизера, DlcNote, кнопка предзаказа, сообщение и подпись.
/// </summary>
/// <param name="Top">Верх упакованных строк (тело статьи заканчивается выше).</param>
/// <param name="ShowStatus">Помещается ли строка «СОЕДИНЕНИЕ ПРЕРВАНО».</param>
/// <param name="StatusBaseline">Базовая линия статуса.</param>
/// <param name="NoteLines">Сколько строк DlcNote помещается (0–2).</param>
/// <param name="NoteBaseline">Базовая линия первой строки DlcNote.</param>
/// <param name="NoteLineHeight">Шаг строк DlcNote.</param>
/// <param name="ShowPrompt">Помещается ли кнопка предзаказа.</param>
/// <param name="PromptTop">Верх кнопки предзаказа.</param>
/// <param name="PromptHeight">Высота кнопки предзаказа.</param>
/// <param name="ReserveMessage">Зарезервирована ли строка сообщения о предзаказе.</param>
/// <param name="MessageBaseline">Базовая линия сообщения о предзаказе.</param>
/// <param name="FooterBaseline">Базовая линия подписи/счётчика.</param>
public readonly record struct GuideTrayLayout(
    float Top,
    bool ShowStatus,
    float StatusBaseline,
    int NoteLines,
    float NoteBaseline,
    float NoteLineHeight,
    bool ShowPrompt,
    float PromptTop,
    float PromptHeight,
    bool ReserveMessage,
    float MessageBaseline,
    float FooterBaseline);

/// <summary>Вёрстка одной статьи: заголовок, тело и нижняя зона.</summary>
/// <param name="Left">Левая граница текста.</param>
/// <param name="Width">Ширина текстовой колонки (без дорожки прокрутки).</param>
/// <param name="TitleBaseline">Базовая линия первой строки заголовка.</param>
/// <param name="TitleLineHeight">Шаг строк заголовка.</param>
/// <param name="TitleMaxLines">Сколько строк заголовка допускается.</param>
/// <param name="SeparatorY">Y разделителя под заголовком.</param>
/// <param name="BodyTop">Верх области тела.</param>
/// <param name="BodyBottom">Низ области тела (выше нижней зоны).</param>
/// <param name="BodyLineHeight">Шаг строк тела.</param>
/// <param name="BodyBaselineOffset">Смещение базовой линии от верха строки.</param>
/// <param name="VisibleBodyLines">Сколько строк тела помещается.</param>
/// <param name="ScrollGutter">Дорожка индикатора прокрутки справа от текста.</param>
/// <param name="Tray">Нижняя зона статьи.</param>
public readonly record struct GuideArticleLayout(
    float Left,
    float Width,
    float TitleBaseline,
    float TitleLineHeight,
    int TitleMaxLines,
    float SeparatorY,
    float BodyTop,
    float BodyBottom,
    float BodyLineHeight,
    float BodyBaselineOffset,
    int VisibleBodyLines,
    HudRect ScrollGutter,
    GuideTrayLayout Tray);

/// <summary>
/// Чистая сетка панели «Путеводителя»: считает все прямоугольники и отступы по фактическому
/// размеру Control, поэтому вёрстка не ломается ни на 640×480, ни при масштабе интерфейса
/// (75–200 %), когда логический кадр становится меньше или больше базового.
/// </summary>
/// <remarks>
/// <para>
/// Все константы заданы в логических пикселях базового кадра 640×480 и умножаются на
/// <see cref="Scale"/>: <c>min(width / 640, height / 480)</c>, зажатый в
/// <c>[<see cref="MinScale"/>, <see cref="MaxScale"/>]</c>. Шрифты масштабируются вместе с
/// сеткой (но не мельче <see cref="MinFontSize"/>), поэтому текст всегда влезает в колонки.
/// </para>
/// <para>
/// Нижняя зона статьи пакуется снизу вверх по приоритету (подпись → сообщение → кнопка →
/// DlcNote → статус): на маленьком экране необязательные строки отбрасываются, а тело
/// никогда не пересекается с футером.
/// </para>
/// </remarks>
public sealed class GuideLayout
{
    /// <summary>Базовая ширина кадра PS1-интерфейса.</summary>
    public const float DesignWidth = 640f;

    /// <summary>Базовая высота кадра PS1-интерфейса.</summary>
    public const float DesignHeight = 480f;

    /// <summary>Минимальный масштаб сетки (соответствует масштабу интерфейса 200 %).</summary>
    public const float MinScale = 0.6f;

    /// <summary>Максимальный масштаб сетки.</summary>
    public const float MaxScale = 1.5f;

    /// <summary>Минимальный размер шрифта, px: ниже текст нечитаем даже в PS1-стиле.</summary>
    public const int MinFontSize = 7;

    /// <summary>Максимум строк заголовка статьи.</summary>
    public const int MaxTitleLines = 4;

    /// <summary>Максимум строк DlcNote в нижней зоне тизера.</summary>
    public const int MaxTeaserNoteLines = 2;

    // --- Базовые константы кадра 640×480 (умножаются на Scale) -------------

    private const float MarginBase = 14f;
    private const float BorderWidthBase = 2f;
    private const float InnerBorderInsetBase = 4f;
    private const float HeaderPaddingBase = 10f;
    private const float TitleBaselineBase = 28f;
    private const float SubtitleBaselineBase = 26f;
    private const float HeaderLineBase = 38f;
    private const float ContentTopBase = 48f;
    private const float FooterLineFromBottomBase = 40f;
    private const float DisclaimerBaselineBase = 15f;
    private const float HintsBaselineBase = 29f;

    private const float SectionsInsetBase = 8f;
    private const float SectionsWidthBase = 170f;
    private const float DividerOffsetBase = 184f;
    private const float EntriesOffsetBase = 194f;
    private const float ListRightInsetBase = 10f;
    private const float SectionRowHeightBase = 24f;
    private const float EntryRowHeightBase = 23f;
    private const float EntryCaptionHeightBase = 18f;
    private const float CaptionBaselineBase = 11f;
    private const float ListBottomGapBase = 4f;
    private const float ScrollHintBandBase = 16f;
    private const float ScrollHintBaselineBase = 12f;
    private const float DividerBottomGapBase = 6f;

    private const float ArticlePaddingBase = 14f;
    private const float ArticleGutterWidthBase = 10f;
    private const float ArticleGutterGapBase = 6f;
    private const float ArticleTitleBaselineBase = 16f;
    private const float ArticleTitleLineHeightBase = 21f;
    private const float ArticleTitleSeparatorGapBase = 7f;
    private const float ArticleBodyTopGapBase = 8f;
    private const float ArticleBodyLineHeightBase = 16f;
    private const float ArticleBodyBaselineOffsetBase = 12f;
    private const float ArticleBodyBottomGapBase = 6f;

    private const float TrayFooterGapBase = 8f;
    private const float TrayRowTextHeightBase = 12f;
    private const float TrayRowBaselineInRowBase = 11f;
    private const float TrayRowGapBase = 4f;
    private const float TrayNoteLineHeightBase = 14f;
    private const float TrayPromptHeightBase = 20f;
    private const float TrayPromptBaselineInRowBase = 14f;

    private const int HeaderTitleFontBase = 18;
    private const int HeaderSubtitleFontBase = 11;
    private const int ListFontBase = 12;
    private const int ListCaptionFontBase = 10;
    private const int ScrollHintFontBase = 10;
    private const int TitleFontBase = 16;
    private const int BodyFontBase = 12;
    private const int MetaFontBase = 11;
    private const int LoadingFontBase = 14;
    private const int PromptFontBase = 12;
    private const int FinePrintFontBase = 10;
    private const int DisclaimerFontBase = 10;
    private const int HintFontBase = 11;

    private GuideLayout(float width, float height)
    {
        Width = Math.Max(1f, width);
        Height = Math.Max(1f, height);
        Scale = Math.Clamp(Math.Min(Width / DesignWidth, Height / DesignHeight), MinScale, MaxScale);

        Margin = MarginBase * Scale;
        BorderWidth = BorderWidthBase * Scale;
        InnerBorderInset = InnerBorderInsetBase * Scale;
        HeaderPadding = HeaderPaddingBase * Scale;

        Panel = new HudRect(Margin, Margin, Math.Max(0f, Width - (Margin * 2f)), Math.Max(0f, Height - (Margin * 2f)));
        TitleBaseline = Panel.Y + (TitleBaselineBase * Scale);
        SubtitleBaseline = Panel.Y + (SubtitleBaselineBase * Scale);
        HeaderLineY = Panel.Y + (HeaderLineBase * Scale);
        ContentTop = Panel.Y + (ContentTopBase * Scale);
        FooterLineY = Panel.Bottom - (FooterLineFromBottomBase * Scale);
        DisclaimerBaseline = FooterLineY + (DisclaimerBaselineBase * Scale);
        HintsBaseline = FooterLineY + (HintsBaselineBase * Scale);
        InnerLeft = Panel.X + HeaderPadding;
        InnerRight = Panel.Right - HeaderPadding;

        Fonts = new GuideFontSizes(
            ScaleFont(HeaderTitleFontBase),
            ScaleFont(HeaderSubtitleFontBase),
            ScaleFont(ListFontBase),
            ScaleFont(ListCaptionFontBase),
            ScaleFont(ScrollHintFontBase),
            ScaleFont(TitleFontBase),
            ScaleFont(BodyFontBase),
            ScaleFont(MetaFontBase),
            ScaleFont(LoadingFontBase),
            ScaleFont(PromptFontBase),
            ScaleFont(FinePrintFontBase),
            ScaleFont(DisclaimerFontBase),
            ScaleFont(HintFontBase));

        float rowsBottom = FooterLineY - ((ListBottomGapBase + ScrollHintBandBase) * Scale);
        float rowsTop = ContentTop;
        List = new GuideListLayout(
            new HudRect(
                Panel.X + (SectionsInsetBase * Scale),
                rowsTop,
                SectionsWidthBase * Scale,
                Math.Max(0f, rowsBottom - rowsTop)),
            Panel.X + (DividerOffsetBase * Scale),
            ContentTop,
            FooterLineY - (DividerBottomGapBase * Scale),
            new HudRect(
                Panel.X + (EntriesOffsetBase * Scale),
                rowsTop + (EntryCaptionHeightBase * Scale),
                Math.Max(0f, Panel.Right - (ListRightInsetBase * Scale) - (Panel.X + (EntriesOffsetBase * Scale))),
                Math.Max(0f, rowsBottom - rowsTop - (EntryCaptionHeightBase * Scale))),
            ContentTop + (CaptionBaselineBase * Scale),
            SectionRowHeightBase * Scale,
            EntryRowHeightBase * Scale,
            GuideListWindow.VisibleRows(rowsTop, rowsBottom, SectionRowHeightBase * Scale),
            GuideListWindow.VisibleRows(
                rowsTop + (EntryCaptionHeightBase * Scale),
                rowsBottom,
                EntryRowHeightBase * Scale),
            rowsBottom + (ScrollHintBaselineBase * Scale),
            rowsBottom + (ScrollHintBaselineBase * Scale));

        ArticleLeft = Panel.X + (ArticlePaddingBase * Scale);
        ArticleGutterWidth = ArticleGutterWidthBase * Scale;
        ArticleGutterGap = ArticleGutterGapBase * Scale;
        ArticleWidth = Math.Max(
            GuideTextLayout.MinColumnWidth,
            Panel.Width - ((ArticlePaddingBase * 2f) * Scale) - ArticleGutterGap - ArticleGutterWidth);
        ArticleTitleBaseline = ContentTop + (ArticleTitleBaselineBase * Scale);
        ArticleTitleLineHeight = ArticleTitleLineHeightBase * Scale;
        ArticleTitleSeparatorGap = ArticleTitleSeparatorGapBase * Scale;
        ArticleBodyTopGap = ArticleBodyTopGapBase * Scale;
        ArticleBodyLineHeight = ArticleBodyLineHeightBase * Scale;
        ArticleBodyBaselineOffset = ArticleBodyBaselineOffsetBase * Scale;
        ArticleBodyBottomGap = ArticleBodyBottomGapBase * Scale;
    }

    /// <summary>Считает сетку по фактическому размеру Control (логические пиксели).</summary>
    /// <param name="width">Ширина Control.</param>
    /// <param name="height">Высота Control.</param>
    /// <returns>Готовая неизменяемая сетка.</returns>
    public static GuideLayout Compute(float width, float height) => new(width, height);

    /// <summary>Логическая ширина кадра.</summary>
    public float Width { get; }

    /// <summary>Логическая высота кадра.</summary>
    public float Height { get; }

    /// <summary>Масштаб сетки (1 — базовый кадр 640×480).</summary>
    public float Scale { get; }

    /// <summary>Внешний отступ панели.</summary>
    public float Margin { get; }

    /// <summary>Толщина внешней рамки.</summary>
    public float BorderWidth { get; }

    /// <summary>Отступ внутренней рамки.</summary>
    public float InnerBorderInset { get; }

    /// <summary>Горизонтальный отступ шапки и футера.</summary>
    public float HeaderPadding { get; }

    /// <summary>Внутренние границы панели для шапки и футера.</summary>
    public float InnerLeft { get; }

    /// <summary>Правая внутренняя граница панели.</summary>
    public float InnerRight { get; }

    /// <summary>Область панели.</summary>
    public HudRect Panel { get; }

    /// <summary>Шрифты панели.</summary>
    public GuideFontSizes Fonts { get; }

    /// <summary>Базовая линия заголовка панели.</summary>
    public float TitleBaseline { get; }

    /// <summary>Базовая линия подзаголовка панели.</summary>
    public float SubtitleBaseline { get; }

    /// <summary>Y линии под шапкой.</summary>
    public float HeaderLineY { get; }

    /// <summary>Верх контента (под шапкой).</summary>
    public float ContentTop { get; }

    /// <summary>Y линии над строкой клавиш.</summary>
    public float FooterLineY { get; }

    /// <summary>Базовая линия дисклеймера.</summary>
    public float DisclaimerBaseline { get; }

    /// <summary>Базовая линия строки клавиш.</summary>
    public float HintsBaseline { get; }

    /// <summary>Колонки режима списка.</summary>
    public GuideListLayout List { get; }

    /// <summary>Левая граница текста статьи.</summary>
    public float ArticleLeft { get; }

    /// <summary>Ширина текстовой колонки статьи (без дорожки прокрутки).</summary>
    public float ArticleWidth { get; }

    /// <summary>Ширина дорожки прокрутки.</summary>
    public float ArticleGutterWidth { get; }

    /// <summary>Зазор между текстом и дорожкой прокрутки.</summary>
    public float ArticleGutterGap { get; }

    /// <summary>Базовая линия первой строки заголовка статьи.</summary>
    public float ArticleTitleBaseline { get; }

    /// <summary>Шаг строк заголовка.</summary>
    public float ArticleTitleLineHeight { get; }

    /// <summary>Отступ разделителя от последней строки заголовка.</summary>
    public float ArticleTitleSeparatorGap { get; }

    /// <summary>Отступ тела от разделителя.</summary>
    public float ArticleBodyTopGap { get; }

    /// <summary>Шаг строк тела.</summary>
    public float ArticleBodyLineHeight { get; }

    /// <summary>Смещение базовой линии от верха строки тела.</summary>
    public float ArticleBodyBaselineOffset { get; }

    /// <summary>Зазор между телом и нижней зоной.</summary>
    public float ArticleBodyBottomGap { get; }

    /// <summary>
    /// Считает вёрстку статьи для известного числа строк заголовка.
    /// </summary>
    /// <param name="titleLineCount">
    /// Сколько строк занял заголовок (зажимается в [1, <see cref="MaxTitleLines"/>]).
    /// </param>
    /// <param name="teaser">true — DLC-тизер: резервируются кнопка предзаказа и место под DlcNote.</param>
    /// <param name="hasNote">true — у статьи есть DlcNote.</param>
    /// <param name="reserveMessage">true — держать строку сообщения о предзаказе (чтобы не «прыгать»).</param>
    /// <returns>Вёрстка статьи, у которой тело никогда не пересекается с нижней зоной.</returns>
    public GuideArticleLayout Article(int titleLineCount, bool teaser, bool hasNote, bool reserveMessage)
    {
        int lines = Math.Clamp(titleLineCount, 1, MaxTitleLines);
        float separatorY = ArticleTitleBaseline
            + ((lines - 1) * ArticleTitleLineHeight)
            + ArticleTitleSeparatorGap;
        float bodyTop = separatorY + ArticleBodyTopGap;
        GuideTrayLayout tray = BuildTray(bodyTop, teaser, hasNote, reserveMessage);
        float bodyBottom = Math.Max(bodyTop, tray.Top - ArticleBodyBottomGap);
        int visibleLines = GuideListWindow.VisibleRows(bodyTop, bodyBottom, ArticleBodyLineHeight);
        var gutter = new HudRect(
            ArticleLeft + ArticleWidth + ArticleGutterGap,
            bodyTop,
            ArticleGutterWidth,
            Math.Max(0f, bodyBottom - bodyTop));

        return new GuideArticleLayout(
            ArticleLeft,
            ArticleWidth,
            ArticleTitleBaseline,
            ArticleTitleLineHeight,
            MaxTitleLines,
            separatorY,
            bodyTop,
            bodyBottom,
            ArticleBodyLineHeight,
            ArticleBodyBaselineOffset,
            visibleLines,
            gutter,
            tray);
    }

    /// <summary>Масштабирует базовый размер шрифта с округлением и нижним пределом.</summary>
    /// <param name="baseSize">Размер в базовом кадре.</param>
    /// <returns>Размер в логических пикселях текущего кадра.</returns>
    public int ScaleFont(int baseSize) => Math.Max(MinFontSize, (int)MathF.Round(baseSize * Scale));

    /// <summary>
    /// Пакует нижнюю зону снизу вверх: подпись обязательна, остальные строки — по остатку места.
    /// </summary>
    private GuideTrayLayout BuildTray(float bodyTop, bool teaser, bool hasNote, bool reserveMessage)
    {
        float rowTextHeight = TrayRowTextHeightBase * Scale;
        float baselineInRow = TrayRowBaselineInRowBase * Scale;
        float gap = TrayRowGapBase * Scale;
        // Необязательные строки не должны съедать тело: минимум две строки текста остаётся.
        float minOptionalTop = bodyTop + (2f * ArticleBodyLineHeight);

        float footerBaseline = FooterLineY - (TrayFooterGapBase * Scale);
        float cursor = footerBaseline - rowTextHeight;
        float top = cursor;

        bool reserve = teaser && reserveMessage;
        float messageBaseline = 0f;
        if (reserve)
        {
            float messageTop = cursor - gap - rowTextHeight;
            if (messageTop >= minOptionalTop)
            {
                messageBaseline = messageTop + baselineInRow;
                cursor = messageTop;
                top = messageTop;
            }
            else
            {
                reserve = false;
            }
        }

        bool showPrompt = false;
        float promptTop = 0f;
        float promptHeight = 0f;
        if (teaser)
        {
            promptHeight = TrayPromptHeightBase * Scale;
            float candidate = cursor - gap - promptHeight;
            if (candidate >= minOptionalTop)
            {
                promptTop = candidate;
                cursor = candidate;
                top = candidate;
                showPrompt = true;
            }
        }

        int noteLines = 0;
        float noteBaseline = 0f;
        float noteLineHeight = TrayNoteLineHeightBase * Scale;
        if (teaser && hasNote && showPrompt)
        {
            // Блок DlcNote пакуется целиком: сначала пробуем две строки, потом одну.
            for (int lines = MaxTeaserNoteLines; lines >= 1; lines--)
            {
                float blockTop = cursor - gap - (lines * noteLineHeight);
                if (blockTop < minOptionalTop)
                {
                    continue;
                }

                noteLines = lines;
                noteBaseline = blockTop + baselineInRow;
                cursor = blockTop;
                top = blockTop;
                break;
            }
        }

        bool showStatus = false;
        float statusBaseline = 0f;
        if (teaser && noteLines > 0)
        {
            float candidate = cursor - gap - rowTextHeight;
            if (candidate >= minOptionalTop)
            {
                cursor = candidate;
                top = candidate;
                statusBaseline = candidate + baselineInRow;
                showStatus = true;
            }
        }

        return new GuideTrayLayout(
            top,
            showStatus,
            statusBaseline,
            noteLines,
            noteBaseline,
            noteLineHeight,
            showPrompt,
            promptTop,
            promptHeight,
            reserve,
            messageBaseline,
            footerBaseline);
    }
}