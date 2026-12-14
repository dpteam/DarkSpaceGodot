using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Нижняя строка состояния главного меню: статус слева и подсказка по управлению справа.
/// </summary>
/// <remarks>
/// Рисуется процедурно шрифтом <see cref="ThemeDB.FallbackFont"/> без внешних ассетов.
/// Поддерживает эффект печатной машинки (<see cref="SetText"/>) и лёгкое «дыхание» яркости.
/// При растягивании на всю ширину статус выравнивается по левому краю с отступом 8 px,
/// подсказка — по правому; слишком длинный текст обрезается по границе доступной области.
/// </remarks>
public partial class MenuStatusBar : Control
{
    /// <summary>Подсказка по управлению по умолчанию.</summary>
    public const string DefaultHints = "↑↓ выбор · Enter подтвердить · Esc назад";

    private const float MinWidth = 0f;
    private const float MinHeight = 22f;

    private const float HorizontalPadding = 8f;
    private const float HintGap = 12f;
    private const float MaxHintsFraction = 0.6f;

    // Длительность анимации печатной машинки, секунды.
    private const float RevealDuration = 0.4f;

    private const int TextFontSize = 12;
    private const int HintFontSize = 11;

    // Лёгкое «дыхание» яркости: не более 8% от базовой непрозрачности.
    private const float FlickerSpeed = 2.4f;
    private const float MinAlphaFactor = 0.92f;
    private const float MaxAlphaFactor = 1f;

    private const float TopLineThickness = 1f;
    private const float CursorWidth = 4f;
    private const float CursorHeight = 10f;
    private const float CursorGap = 2f;

    private static readonly Color StripBackground = new(0.015f, 0.02f, 0.035f, 0.78f);
    private static readonly Color StripTopLine = new(0.49f, 0.99f, 0.0f, 0.32f);
    private static readonly Color DefaultTextColor = new(0.5f, 0.6f, 0.75f, 1f);
    private static readonly Color DefaultHintColor = new(0.36f, 0.43f, 0.55f, 1f);
    private static readonly Color CursorColor = new(0.49f, 0.99f, 0.0f, 0.85f);

    private string _text = string.Empty;
    private string _hints = DefaultHints;
    private Color _textColor = DefaultTextColor;
    private Color _hintColor = DefaultHintColor;

    private float _time;
    private int _visibleChars;
    private bool _revealing;
    private float _revealElapsed;

    /// <summary>Создаёт строку состояния, не перехватывающую мышь.</summary>
    public MenuStatusBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Текст статуса (левая часть строки). Присваивание показывает текст мгновенно.</summary>
    public string Text
    {
        get => _text;
        set => SetText(value, false);
    }

    /// <summary>Подсказка по управлению (правая часть строки).</summary>
    public string Hints
    {
        get => _hints;
        set => SetHints(value);
    }

    /// <summary>Цвет текста статуса.</summary>
    public Color TextColor
    {
        get => _textColor;
        set
        {
            _textColor = value;
            QueueRedraw();
        }
    }

    /// <summary>Цвет текста подсказки.</summary>
    public Color HintColor
    {
        get => _hintColor;
        set
        {
            _hintColor = value;
            QueueRedraw();
        }
    }

    /// <summary>
    /// Задаёт текст статуса.
    /// </summary>
    /// <param name="text">Новый текст; пустая строка очищает статус.</param>
    /// <param name="animate">
    /// <see langword="true"/> — раскрывать текст печатной машинкой за ~0.4 с;
    /// <see langword="false"/> — показать мгновенно.
    /// </param>
    public void SetText(string text, bool animate = true)
    {
        _text = text ?? string.Empty;
        _revealElapsed = 0f;

        if (animate && _text.Length > 0)
        {
            _revealing = true;
            _visibleChars = 0;
        }
        else
        {
            _revealing = false;
            _visibleChars = _text.Length;
        }

        QueueRedraw();
    }

    /// <summary>
    /// Задаёт подсказку по управлению.
    /// </summary>
    /// <param name="hints">Новый текст подсказки; пустая строка скрывает её.</param>
    public void SetHints(string hints)
    {
        _hints = hints ?? string.Empty;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override Vector2 _GetMinimumSize() => new(MinWidth, MinHeight);

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;

        if (_revealing)
        {
            _revealElapsed += dt;
            float progress = Mathf.Clamp(_revealElapsed / RevealDuration, 0f, 1f);
            _visibleChars = Mathf.Min(_text.Length, Mathf.CeilToInt(progress * _text.Length));
            if (progress >= 1f)
            {
                _visibleChars = _text.Length;
                _revealing = false;
            }
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 size = Size;
        if (size.X <= 0f || size.Y <= 0f)
        {
            return;
        }

        DrawRect(new Rect2(0f, 0f, size.X, size.Y), StripBackground);
        float lineY = TopLineThickness * 0.5f;
        DrawLine(new Vector2(0f, lineY), new Vector2(size.X, lineY), StripTopLine, TopLineThickness);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        float contentWidth = size.X - (HorizontalPadding * 2f);
        if (contentWidth <= 0f)
        {
            return;
        }

        // Лёгкое «дыхание» яркости текста и подсказки.
        float breath = 0.5f + (0.5f * Mathf.Sin(_time * FlickerSpeed));
        float fade = MinAlphaFactor + ((MaxAlphaFactor - MinAlphaFactor) * breath);

        float hintsReserve = DrawHints(font, size, contentWidth, fade);
        DrawStatus(font, size, contentWidth - hintsReserve, fade);
    }

    private float DrawHints(Font font, Vector2 size, float contentWidth, float fade)
    {
        if (_hints.Length == 0)
        {
            return 0f;
        }

        float hintsWidth = font.GetStringSize(_hints, HorizontalAlignment.Left, -1f, HintFontSize).X;
        float hintsReserve = Mathf.Min(hintsWidth, contentWidth * MaxHintsFraction) + HintGap;
        float baseline = GetBaseline(font, HintFontSize, size.Y);
        Color color = WithAlpha(_hintColor, _hintColor.A * fade);

        // Правое выравнивание в пределах всей контентной ширины: длинная подсказка обрезается.
        DrawString(
            font,
            new Vector2(HorizontalPadding, baseline),
            _hints,
            HorizontalAlignment.Right,
            contentWidth,
            HintFontSize,
            color);

        return _text.Length > 0 ? hintsReserve : 0f;
    }

    private void DrawStatus(Font font, Vector2 size, float textWidth, float fade)
    {
        if (_text.Length == 0 || textWidth <= 0f)
        {
            return;
        }

        int shown = Mathf.Clamp(_visibleChars, 0, _text.Length);
        if (shown == 0)
        {
            return;
        }

        // Не разрываем суррогатную пару при посимвольном раскрытии.
        if (shown < _text.Length && char.IsHighSurrogate(_text[shown - 1]))
        {
            shown--;
        }

        string visible = _text[..shown];
        float baseline = GetBaseline(font, TextFontSize, size.Y);
        Color color = WithAlpha(_textColor, _textColor.A * fade);
        DrawString(
            font,
            new Vector2(HorizontalPadding, baseline),
            visible,
            HorizontalAlignment.Left,
            textWidth,
            TextFontSize,
            color);

        if (!_revealing)
        {
            return;
        }

        // Курсор печатной машинки сразу после последнего раскрытого символа.
        float usedWidth = font.GetStringSize(visible, HorizontalAlignment.Left, -1f, TextFontSize).X;
        float cursorX = HorizontalPadding + Mathf.Min(usedWidth + CursorGap, Mathf.Max(0f, textWidth - CursorWidth));
        DrawRect(new Rect2(cursorX, baseline - CursorHeight + 1f, CursorWidth, CursorHeight), CursorColor);
    }

    private static float GetBaseline(Font font, int fontSize, float height)
    {
        float ascent = font.GetAscent(fontSize);
        float descent = font.GetDescent(fontSize);
        return ((height - (ascent + descent)) * 0.5f) + ascent;
    }

    private static Color WithAlpha(Color color, float alpha)
        => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0f, 1f));
}
