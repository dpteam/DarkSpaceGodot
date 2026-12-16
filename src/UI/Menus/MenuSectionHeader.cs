using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Заголовок смысловой секции главного меню: акцентная черта, подпись в верхнем регистре
/// и тонкая линия до правого края колонки.
/// </summary>
/// <remarks>
/// Рисуется процедурно шрифтом <see cref="ThemeDB.FallbackFont"/> без внешних ассетов,
/// в стиле PS1-меню (плоские цвета, 1–2 px линии, без скруглений). Позицию, ширину,
/// высоту и размер шрифта задаёт <see cref="DarkSpace.Core.UI.MainMenuLayout"/>, поэтому
/// секции остаются выровненными с кнопками при уплотнении списка.
/// </remarks>
public partial class MenuSectionHeader : Control
{
    private const float AccentBarWidth = 2f;
    private const float AccentBarHeight = 10f;
    private const float TextLeft = 8f;
    private const float LineGap = 6f;
    private const float LineThickness = 1f;

    private static readonly Color AccentColor = new(0.0f, 0.9f, 0.9f, 0.75f);
    private static readonly Color TextColor = new(0.5f, 0.6f, 0.75f);
    private static readonly Color LineColor = new(0.0f, 0.9f, 0.9f, 0.22f);

    private string _title = string.Empty;
    private int _fontSize = 10;

    /// <summary>Создаёт заголовок секции, не перехватывающий мышь.</summary>
    public MenuSectionHeader()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Текст заголовка; рисуется в верхнем регистре.</summary>
    public string Title
    {
        get => _title;
        set
        {
            string next = value ?? string.Empty;
            if (_title == next)
            {
                return;
            }

            _title = next;
            QueueRedraw();
        }
    }

    /// <summary>Размер шрифта заголовка в логических пикселях.</summary>
    public int FontSize
    {
        get => _fontSize;
        set
        {
            int next = Mathf.Max(6, value);
            if (_fontSize == next)
            {
                return;
            }

            _fontSize = next;
            UpdateMinimumSize();
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override Vector2 _GetMinimumSize() => new(0f, Mathf.Max(8f, _fontSize + 4f));

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 size = Size;
        if (size.X <= 0f || size.Y <= 0f)
        {
            return;
        }

        float barY = (size.Y - AccentBarHeight) * 0.5f;
        DrawRect(new Rect2(0f, barY, AccentBarWidth, AccentBarHeight), AccentColor);

        Font? font = ThemeDB.FallbackFont;
        if (font is null || _title.Length == 0)
        {
            return;
        }

        string text = _title.ToUpperInvariant();
        float ascent = font.GetAscent(_fontSize);
        float descent = font.GetDescent(_fontSize);
        float baseline = ((size.Y - (ascent + descent)) * 0.5f) + ascent;
        float textWidth = font.GetStringSize(text, HorizontalAlignment.Left, -1f, _fontSize).X;

        DrawString(
            font,
            new Vector2(TextLeft, baseline),
            text,
            HorizontalAlignment.Left,
            Mathf.Max(0f, size.X - TextLeft),
            _fontSize,
            TextColor);

        float lineStart = TextLeft + textWidth + LineGap;
        float lineY = Mathf.Floor(size.Y * 0.5f) + (LineThickness * 0.5f);
        if (lineStart < size.X - LineThickness)
        {
            DrawLine(
                new Vector2(lineStart, lineY),
                new Vector2(size.X, lineY),
                LineColor,
                LineThickness);
        }
    }
}