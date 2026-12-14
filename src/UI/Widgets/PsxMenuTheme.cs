using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Процедурная PS1-тема меню: тёмные панели, прямые углы и неоновые акценты
/// без внешних ассетов и шрифтов.
/// </summary>
/// <remarks>
/// Тема рассчитана на базовое разрешение 640x480 с последующей PS1-постобработкой
/// (пикселизация x2, дизеринг, 14 уровней цвета), поэтому использует только плоские
/// заливки, рамки в 1 px и нулевые радиусы скругления. Назначается корневому
/// <see cref="Control"/> через <see cref="Control.Theme"/>; дочерние узлы наследуют её.
/// </remarks>
public static class PsxMenuTheme
{
    /// <summary>Неоново-зелёный акцент: основные действия и активные состояния.</summary>
    public static readonly Color Green = new(0.49f, 0.99f, 0.0f);

    /// <summary>Неоново-голубой акцент: фокус, наведение, рамки.</summary>
    public static readonly Color Cyan = new(0.0f, 0.9f, 0.9f);

    /// <summary>Тёмный фон панелей и кнопок (непрозрачная база).</summary>
    public static readonly Color PanelBg = new(0.015f, 0.02f, 0.035f);

    /// <summary>Основной цвет текста.</summary>
    public static readonly Color TextMain = new(0.75f, 0.82f, 0.9f);

    /// <summary>Приглушённый цвет текста: подписи и второстепенные элементы.</summary>
    public static readonly Color TextDim = new(0.5f, 0.6f, 0.75f);

    /// <summary>Цвет текста недоступных (disabled) элементов.</summary>
    public static readonly Color TextDisabled = new(0.34f, 0.4f, 0.46f);

    private const int ButtonFontSize = 14;
    private const int CheckButtonFontSize = 12;
    private const int BorderWidth = 1;
    private const int ButtonMarginLeft = 10;
    private const int ButtonMarginRight = 8;
    private const int ButtonMarginVertical = 4;
    private const int PanelMarginHorizontal = 12;
    private const int PanelMarginVertical = 10;

    // Прозрачность заливок и примесей акцента в фоне кнопок.
    internal const float ButtonBgAlpha = 0.78f;
    internal const float ButtonHoverBgAlpha = 0.9f;
    internal const float ButtonPressedBgAlpha = 0.95f;
    internal const float ButtonDisabledBgAlpha = 0.5f;
    internal const float ButtonIdleBorderAlpha = 0.32f;
    internal const float ButtonActiveBorderAlpha = 0.9f;
    internal const float ButtonHoverTint = 0.12f;
    internal const float ButtonPressedTint = 0.22f;

    // Насколько осветляется акцентный цвет текста в фокусе/наведении (0 — акцент, 1 — белый).
    internal const float ActiveTextWhiten = 0.35f;

    private const float PanelBgAlpha = 0.92f;
    private const float PanelBorderAlpha = 0.55f;

    internal static readonly Color HoverBg = PanelBg.Lerp(Cyan, ButtonHoverTint);
    internal static readonly Color PressedBg = PanelBg.Lerp(Green, ButtonPressedTint);
    internal static readonly Color TextActive = Cyan.Lerp(Colors.White, ActiveTextWhiten);
    internal static readonly Color DisabledBorder = new(0.14f, 0.17f, 0.2f);

    /// <summary>
    /// Создаёт тему PS1-меню для назначения в <see cref="Control.Theme"/> корневого узла.
    /// </summary>
    /// <returns>
    /// Новый экземпляр <see cref="Theme"/> с оформлением <c>Button</c>, <c>CheckButton</c>,
    /// <c>PanelContainer</c> и <c>Label</c>.
    /// </returns>
    public static Theme Create()
    {
        var theme = new Theme();

        ApplyButton(theme);
        ApplyCheckButton(theme);
        ApplyPanelContainer(theme);
        ApplyLabel(theme);

        return theme;
    }

    /// <summary>Создаёт плоский stylebox кнопки с общими отступами содержимого.</summary>
    internal static StyleBoxFlat CreateBox(Color background, Color border, bool drawCenter = true)
    {
        return CreateFlatBox(background, border, ButtonMarginLeft, ButtonMarginRight, ButtonMarginVertical, drawCenter);
    }

    /// <summary>Возвращает тот же цвет с заданной прозрачностью.</summary>
    internal static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    private static void ApplyButton(Theme theme)
    {
        StyleBoxFlat normal = CreateBox(WithAlpha(PanelBg, ButtonBgAlpha), WithAlpha(Cyan, ButtonIdleBorderAlpha));
        StyleBoxFlat hover = CreateBox(
            WithAlpha(HoverBg, ButtonHoverBgAlpha),
            WithAlpha(Cyan, ButtonActiveBorderAlpha));
        StyleBoxFlat pressed = CreateBox(WithAlpha(PressedBg, ButtonPressedBgAlpha), Green);

        theme.SetStylebox("normal", "Button", normal);
        theme.SetStylebox("hover", "Button", hover);
        theme.SetStylebox("pressed", "Button", pressed);
        // Переключаемая кнопка в состоянии «наведена и нажата» выглядит как нажатая.
        theme.SetStylebox("hover_pressed", "Button", pressed);
        theme.SetStylebox("disabled", "Button", CreateBox(WithAlpha(PanelBg, ButtonDisabledBgAlpha), DisabledBorder));
        // Focus рисуется поверх остальных состояний, поэтому только рамка без заливки.
        theme.SetStylebox("focus", "Button", CreateBox(Colors.Transparent, Cyan, drawCenter: false));

        theme.SetColor("font_color", "Button", TextMain);
        theme.SetColor("font_hover_color", "Button", TextActive);
        theme.SetColor("font_focus_color", "Button", TextActive);
        theme.SetColor("font_pressed_color", "Button", Green);
        theme.SetColor("font_hover_pressed_color", "Button", Green);
        theme.SetColor("font_disabled_color", "Button", TextDisabled);

        theme.SetFontSize("font_size", "Button", ButtonFontSize);
    }

    private static void ApplyCheckButton(Theme theme)
    {
        // Иконки переключателя остаются из стандартной темы Godot; меняем только текст,
        // чтобы он читался на тёмной панели, а включённое состояние выделялось зелёным.
        theme.SetColor("font_color", "CheckButton", TextMain);
        theme.SetColor("font_hover_color", "CheckButton", TextActive);
        theme.SetColor("font_focus_color", "CheckButton", TextActive);
        theme.SetColor("font_pressed_color", "CheckButton", Green);
        theme.SetColor("font_hover_pressed_color", "CheckButton", Green);
        theme.SetColor("font_disabled_color", "CheckButton", TextDisabled);

        theme.SetFontSize("font_size", "CheckButton", CheckButtonFontSize);
    }

    private static void ApplyPanelContainer(Theme theme)
    {
        StyleBoxFlat panel = CreateFlatBox(
            WithAlpha(PanelBg, PanelBgAlpha),
            WithAlpha(Cyan, PanelBorderAlpha),
            PanelMarginHorizontal,
            PanelMarginHorizontal,
            PanelMarginVertical,
            drawCenter: true);

        theme.SetStylebox("panel", "PanelContainer", panel);
    }

    private static void ApplyLabel(Theme theme)
    {
        theme.SetColor("font_color", "Label", TextMain);
    }

    private static StyleBoxFlat CreateFlatBox(
        Color background,
        Color border,
        int marginLeft,
        int marginRight,
        int marginVertical,
        bool drawCenter)
    {
        return new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = BorderWidth,
            BorderWidthTop = BorderWidth,
            BorderWidthRight = BorderWidth,
            BorderWidthBottom = BorderWidth,
            // PS1-стиль: прямые углы, без сглаживания и градиентов.
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomLeft = 0,
            CornerRadiusBottomRight = 0,
            CornerDetail = 1,
            AntiAliasing = false,
            DrawCenter = drawCenter,
            ContentMarginLeft = marginLeft,
            ContentMarginTop = marginVertical,
            ContentMarginRight = marginRight,
            ContentMarginBottom = marginVertical,
        };
    }
}
