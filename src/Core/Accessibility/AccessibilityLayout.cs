using System;

namespace DarkSpace.Core.Accessibility;

/// <summary>Прямоугольник в координатах интерфейса (левый верхний угол, ширина и высота).</summary>
/// <param name="X">Левый край.</param>
/// <param name="Y">Верхний край.</param>
/// <param name="Width">Ширина (не меньше нуля у результатов расчёта).</param>
/// <param name="Height">Высота (не меньше нуля у результатов расчёта).</param>
public readonly record struct UiRect(float X, float Y, float Width, float Height)
{
    /// <summary>Правый край (X + Width).</summary>
    public float Right => X + Width;

    /// <summary>Нижний край (Y + Height).</summary>
    public float Bottom => Y + Height;

    /// <summary>Пустой ли прямоугольник (нулевая или отрицательная ширина/высота).</summary>
    public bool IsEmpty => Width <= 0f || Height <= 0f;

    /// <summary>Содержит ли прямоугольник точку (включая границы).</summary>
    /// <param name="x">Горизонтальная координата.</param>
    /// <param name="y">Вертикальная координата.</param>
    public bool Contains(float x, float y) => x >= X && x <= Right && y >= Y && y <= Bottom;

    /// <summary>Полностью ли вложен другой прямоугольник (включая границы).</summary>
    /// <param name="other">Проверяемый прямоугольник.</param>
    public bool Contains(UiRect other)
        => other.X >= X && other.Y >= Y && other.Right <= Right && other.Bottom <= Bottom;
}

/// <summary>Рассчитанные границы и кегли читаемого UI под текущий масштаб текста и субтитров.</summary>
/// <param name="ViewportWidth">Итоговая ширина вьюпорта после санитизации.</param>
/// <param name="ViewportHeight">Итоговая высота вьюпорта после санитизации.</param>
/// <param name="TextScale">Итоговый масштаб текста после зажима.</param>
/// <param name="ScaleClamped">Был ли масштаб вне диапазона или нечисловым (заменён/зажат).</param>
/// <param name="HeadingFontSize">Кегль заголовка.</param>
/// <param name="BodyFontSize">Кегль основного текста.</param>
/// <param name="SmallFontSize">Кегль мелких подписей и подсказок.</param>
/// <param name="SubtitleFontSize">Кегль субтитров с учётом масштаба текста и размера субтитров.</param>
/// <param name="LineHeight">Высота строки основного текста.</param>
/// <param name="RowHeight">Высота строки списка настроек.</param>
/// <param name="MaxVisibleRows">Сколько строк списка помещается в <see cref="ListBounds"/>.</param>
/// <param name="MaxSubtitleLines">Сколько строк субтитров помещается в <see cref="SubtitleBounds"/>.</param>
/// <param name="HeaderBounds">Область заголовка.</param>
/// <param name="ContentBounds">Основная область между заголовком и подвалом.</param>
/// <param name="ListBounds">Область списка (основная область без субтитров).</param>
/// <param name="SubtitleBounds">Область субтитров у нижнего края основной области.</param>
/// <param name="FooterBounds">Область подвала с подсказками.</param>
public readonly record struct AccessibilityLayoutMetrics(
    float ViewportWidth,
    float ViewportHeight,
    float TextScale,
    bool ScaleClamped,
    int HeadingFontSize,
    int BodyFontSize,
    int SmallFontSize,
    int SubtitleFontSize,
    float LineHeight,
    float RowHeight,
    int MaxVisibleRows,
    int MaxSubtitleLines,
    UiRect HeaderBounds,
    UiRect ContentBounds,
    UiRect ListBounds,
    UiRect SubtitleBounds,
    UiRect FooterBounds);

/// <summary>
/// Детерминированный расчёт читаемых границ UI (базовое разрешение PS1 640x480) под масштаб текста
/// 0.85x..1.5x и размер субтитров: кегли, высоты строк, области заголовка/списка/субтитров/подвала.
/// </summary>
/// <remarks>
/// Чистые функции без Godot: панели и HUD используют результат для отрисовки и hit-testing.
/// Все области гарантированно лежат внутри вьюпорта и не перекрывают друг друга; при нехватке
/// места субтитры сжимаются до одной строки, а число видимых строк списка уменьшается.
/// </remarks>
public static class AccessibilityLayout
{
    /// <summary>Базовое разрешение PS1-интерфейса по ширине.</summary>
    public const float DesignWidth = 640f;

    /// <summary>Базовое разрешение PS1-интерфейса по высоте.</summary>
    public const float DesignHeight = 480f;

    /// <summary>Минимальная поддерживаемая ширина вьюпорта.</summary>
    public const float MinViewportWidth = 320f;

    /// <summary>Минимальная поддерживаемая высота вьюпорта.</summary>
    public const float MinViewportHeight = 240f;

    /// <summary>Внешний отступ от краёв вьюпорта.</summary>
    public const float OuterMargin = 16f;

    /// <summary>Зазор между секциями.</summary>
    public const float SectionGap = 8f;

    /// <summary>Внутренний отступ секций и подложки субтитров.</summary>
    public const float InnerPadding = 8f;

    /// <summary>Минимальный кегль любого текста.</summary>
    public const int MinFontSize = 8;

    /// <summary>Базовый кегль заголовка при масштабе 1.0.</summary>
    public const int BaseHeadingFontSize = 17;

    /// <summary>Базовый кегль основного текста при масштабе 1.0.</summary>
    public const int BaseBodyFontSize = 12;

    /// <summary>Базовый кегль мелких подписей при масштабе 1.0.</summary>
    public const int BaseSmallFontSize = 9;

    /// <summary>Базовый кегль субтитров при масштабе 1.0 и среднем размере.</summary>
    public const int BaseSubtitleFontSize = 12;

    /// <summary>Множитель высоты строки основного текста.</summary>
    public const float LineHeightFactor = 1.5f;

    /// <summary>Множитель высоты строки субтитров.</summary>
    public const float SubtitleLineHeightFactor = 1.4f;

    /// <summary>Максимальная доля ширины вьюпорта под подложку субтитров.</summary>
    public const float SubtitleWidthFraction = 0.9f;

    /// <summary>Максимальное число строк субтитров при достатке места.</summary>
    public const int MaxSubtitleLinesLimit = 2;

    /// <summary>Кегль шрифта для базового размера и масштаба текста (зажимается в [0.85; 1.5] и не меньше <see cref="MinFontSize"/>).</summary>
    /// <param name="baseFontSize">Базовый кегль при масштабе 1.0.</param>
    /// <param name="textScale">Масштаб текста; NaN/∞ трактуются как 1.0.</param>
    public static int ScaleFont(int baseFontSize, float textScale)
    {
        float scale = float.IsFinite(textScale)
            ? Math.Clamp(textScale, AccessibilityProfile.MinTextScale, AccessibilityProfile.MaxTextScale)
            : AccessibilityProfile.DefaultTextScale;
        int scaled = (int)MathF.Round(baseFontSize * scale, MidpointRounding.AwayFromZero);
        return Math.Max(MinFontSize, scaled);
    }

    /// <summary>Считает раскладку по значениям профиля доступности.</summary>
    /// <param name="profile">Профиль доступности.</param>
    /// <param name="viewportWidth">Ширина вьюпорта (по умолчанию 640).</param>
    /// <param name="viewportHeight">Высота вьюпорта (по умолчанию 480).</param>
    /// <exception cref="ArgumentNullException"><paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static AccessibilityLayoutMetrics Compute(
        AccessibilityProfile profile,
        float viewportWidth = DesignWidth,
        float viewportHeight = DesignHeight)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return Compute(viewportWidth, viewportHeight, profile.TextScale, profile.SubtitleSize);
    }

    /// <summary>
    /// Считает раскладку для вьюпорта, масштаба текста (0.85..1.5) и размера субтитров.
    /// Вьюпорт меньше минимального (320x240) поднимается до минимума; нечисловой или
    /// неположительный вьюпорт заменяется дизайнерским 640x480. Масштаб вне диапазона зажимается,
    /// NaN/∞ заменяются на 1.0 (флаг <see cref="AccessibilityLayoutMetrics.ScaleClamped"/>).
    /// </summary>
    /// <param name="viewportWidth">Ширина вьюпорта.</param>
    /// <param name="viewportHeight">Высота вьюпорта.</param>
    /// <param name="textScale">Желаемый масштаб текста.</param>
    /// <param name="subtitleSize">Размер субтитров; неизвестное значение трактуется как средний.</param>
    public static AccessibilityLayoutMetrics Compute(
        float viewportWidth,
        float viewportHeight,
        float textScale,
        SubtitleSize subtitleSize = SubtitleSize.Medium)
    {
        float width = float.IsFinite(viewportWidth) && viewportWidth > 0f
            ? MathF.Max(MinViewportWidth, viewportWidth)
            : DesignWidth;
        float height = float.IsFinite(viewportHeight) && viewportHeight > 0f
            ? MathF.Max(MinViewportHeight, viewportHeight)
            : DesignHeight;

        bool scaleValid = float.IsFinite(textScale);
        bool scaleClamped = !scaleValid
            || textScale < AccessibilityProfile.MinTextScale
            || textScale > AccessibilityProfile.MaxTextScale;
        float scale = scaleValid
            ? Math.Clamp(textScale, AccessibilityProfile.MinTextScale, AccessibilityProfile.MaxTextScale)
            : AccessibilityProfile.DefaultTextScale;
        SubtitleSize safeSubtitleSize = Enum.IsDefined(subtitleSize) ? subtitleSize : SubtitleSize.Medium;

        int headingFont = ScaleFont(BaseHeadingFontSize, scale);
        int bodyFont = ScaleFont(BaseBodyFontSize, scale);
        int smallFont = ScaleFont(BaseSmallFontSize, scale);
        // Размер субтитров — надмножитель поверх масштаба текста (до 1.5 × 1.25 = 1.875),
        // поэтому здесь не используем ScaleFont с его клампом текстового масштаба 1.5.
        float subtitleCombinedScale = scale * AccessibilityCatalog.SubtitleSizeScale(safeSubtitleSize);
        int subtitleFont = Math.Max(
            MinFontSize,
            (int)MathF.Round(BaseSubtitleFontSize * subtitleCombinedScale, MidpointRounding.AwayFromZero));

        float lineHeight = MathF.Ceiling(bodyFont * LineHeightFactor);
        float rowHeight = lineHeight + InnerPadding;
        float subtitleLineHeight = MathF.Ceiling(subtitleFont * SubtitleLineHeightFactor);

        float margin = OuterMargin;
        float contentWidth = MathF.Max(0f, width - (margin * 2f));
        float headerHeight = MathF.Min(
            MathF.Max(0f, height - (margin * 2f)),
            (InnerPadding * 2f) + headingFont + 4f + smallFont);
        float footerHeight = MathF.Min(
            MathF.Max(0f, height - (margin * 2f) - headerHeight),
            (InnerPadding * 2f) + smallFont);

        var headerBounds = new UiRect(margin, margin, contentWidth, headerHeight);
        float footerTop = height - margin - footerHeight;
        var footerBounds = new UiRect(margin, footerTop, contentWidth, footerHeight);

        float contentTop = headerBounds.Bottom + SectionGap;
        float contentBottom = footerTop - SectionGap;
        float contentHeight = MathF.Max(0f, contentBottom - contentTop);
        var contentBounds = new UiRect(margin, contentTop, contentWidth, contentHeight);

        int maxSubtitleLines = 0;
        float subtitleHeight = 0f;
        if (contentHeight > 0f)
        {
            float twoLines = (subtitleLineHeight * MaxSubtitleLinesLimit) + (InnerPadding * 2f);
            float oneLine = subtitleLineHeight + (InnerPadding * 2f);
            float listMinimum = lineHeight + SectionGap;

            if (contentHeight - MathF.Min(contentHeight, twoLines) >= listMinimum)
            {
                maxSubtitleLines = MaxSubtitleLinesLimit;
                subtitleHeight = MathF.Min(contentHeight, twoLines);
            }
            else if (contentHeight - MathF.Min(contentHeight, oneLine) >= listMinimum)
            {
                maxSubtitleLines = 1;
                subtitleHeight = MathF.Min(contentHeight, oneLine);
            }
            else
            {
                maxSubtitleLines = 1;
                subtitleHeight = MathF.Max(0f, contentHeight - listMinimum);
            }
        }

        float subtitleWidth = MathF.Min(contentWidth, MathF.Floor(width * SubtitleWidthFraction));
        float subtitleX = margin + MathF.Floor((contentWidth - subtitleWidth) / 2f);
        var subtitleBounds = new UiRect(
            subtitleX,
            contentBounds.Bottom - subtitleHeight,
            subtitleWidth,
            subtitleHeight);
        float listHeight = MathF.Max(0f, contentHeight - subtitleHeight - SectionGap);
        var listBounds = new UiRect(margin, contentTop, contentWidth, listHeight);
        int maxVisibleRows = rowHeight > 0f ? Math.Max(0, (int)MathF.Floor(listHeight / rowHeight)) : 0;

        return new AccessibilityLayoutMetrics(
            ViewportWidth: width,
            ViewportHeight: height,
            TextScale: scale,
            ScaleClamped: scaleClamped,
            HeadingFontSize: headingFont,
            BodyFontSize: bodyFont,
            SmallFontSize: smallFont,
            SubtitleFontSize: subtitleFont,
            LineHeight: lineHeight,
            RowHeight: rowHeight,
            MaxVisibleRows: maxVisibleRows,
            MaxSubtitleLines: maxSubtitleLines,
            HeaderBounds: headerBounds,
            ContentBounds: contentBounds,
            ListBounds: listBounds,
            SubtitleBounds: subtitleBounds,
            FooterBounds: footerBounds);
    }
}
