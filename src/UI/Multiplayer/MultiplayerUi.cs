using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Multiplayer;

/// <summary>
/// Мелкие фабрики контролов в PS1-стиле для экранов сетевой игры (640×480, без внешних ассетов).
/// </summary>
internal static class MultiplayerUi
{
    /// <summary>Цвет ошибки (красный PS1).</summary>
    public static readonly Color ErrorColor = new(1.0f, 0.38f, 0.32f);

    /// <summary>Цвет предупреждения/статуса (жёлтый PS1).</summary>
    public static readonly Color WarningColor = new(1.0f, 0.82f, 0.3f);

    /// <summary>Создаёт подпись с заданным размером шрифта и цветом.</summary>
    public static Label Label(string text, int fontSize = 12, Color? color = null, int minHeight = 0)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        if (color.HasValue)
        {
            label.AddThemeColorOverride("font_color", color.Value);
        }

        if (minHeight > 0)
        {
            label.CustomMinimumSize = new Vector2(0, minHeight);
        }

        return label;
    }

    /// <summary>Создаёт кнопку темы PSX с минимальной высотой и размером шрифта.</summary>
    public static Button Button(string text, int minHeight = 26, int fontSize = 12, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, minHeight),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.All,
        };
        button.AddThemeFontSizeOverride("font_size", fontSize);
        if (primary)
        {
            button.AddThemeColorOverride("font_color", PsxMenuTheme.Green);
            button.AddThemeColorOverride("font_focus_color", PsxMenuTheme.Green);
        }

        return button;
    }

    /// <summary>Создаёт поле ввода в тёмном стиле PS1.</summary>
    public static LineEdit LineEdit(string placeholder, int maxLength, int minWidth = 0, int minHeight = 24)
    {
        var edit = new LineEdit
        {
            PlaceholderText = placeholder,
            MaxLength = maxLength,
            CustomMinimumSize = new Vector2(minWidth, minHeight),
            CaretBlink = true,
        };
        edit.AddThemeFontSizeOverride("font_size", 12);
        edit.AddThemeColorOverride("font_color", PsxMenuTheme.TextMain);
        edit.AddThemeColorOverride("font_placeholder_color", new Color(0.42f, 0.5f, 0.62f));
        edit.AddThemeColorOverride("caret_color", PsxMenuTheme.Cyan);
        edit.AddThemeColorOverride("selection_color", new Color(0.0f, 0.6f, 0.6f, 0.6f));
        edit.AddThemeStyleboxOverride("normal", Box(PsxMenuTheme.PanelBg, new Color(0.32f, 0.4f, 0.5f, 0.8f)));
        edit.AddThemeStyleboxOverride("focus", Box(PsxMenuTheme.PanelBg.Lerp(PsxMenuTheme.Cyan, 0.12f), PsxMenuTheme.Cyan));
        edit.AddThemeStyleboxOverride("read_only", Box(PsxMenuTheme.PanelBg, new Color(0.2f, 0.25f, 0.3f, 0.8f)));
        return edit;
    }

    /// <summary>Создаёт плоский StyleBox с рамкой 1px (PS1).</summary>
    public static StyleBoxFlat Box(Color background, Color border)
    {
        return new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomLeft = 0,
            CornerRadiusBottomRight = 0,
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 3,
            ContentMarginBottom = 3,
        };
    }

    /// <summary>Создаёт строку-контейнер с горизонтальной раскладкой.</summary>
    public static HBoxContainer Row(int separation = 6)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", separation);
        return row;
    }
}
