using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Заголовок главного меню: название игры и подзаголовок, нарисованные процедурно.
/// </summary>
/// <remarks>
/// Не использует растровых ассетов и внешних шрифтов — рисует текст шрифтом
/// <see cref="ThemeDB.FallbackFont"/> в <see cref="_Draw"/> с мягким свечением, тенью,
/// тонкими сканлайнами и медленной пульсацией яркости. Размер рассчитан на базовое
/// разрешение 640×480 (эффективное 320×240 после PS1-постобработки), поэтому эффекты
/// намеренно слабые и не мешают читаемости.
/// </remarks>
public partial class MenuTitle : Control
{
    /// <summary>Название игры по умолчанию.</summary>
    public const string DefaultTitle = "DARK SPACE";

    /// <summary>Подзаголовок по умолчанию.</summary>
    public const string DefaultSubtitle = "256 галактик. Один пилот. Ноль инструкций.";

    private const float MinWidth = 340f;
    private const float MinHeight = 64f;
    private const int TitleFontSize = 40;
    private const int SubtitleFontSize = 12;

    // Зазор между базовыми линиями заголовка и подзаголовка: подзаголовок идёт сразу под названием.
    private const float SubtitleGap = 15f;

    // Свечение: три смещённых прохода полупрозрачным акцентным цветом.
    private const float GlowOffset = 1.5f;
    private const float GlowMinAlpha = 0.12f;
    private const float GlowMaxAlpha = 0.26f;

    // Тень под буквами для контраста на фоне планеты.
    private const float ShadowOffset = 2f;

    // Пульсация: медленная (период ~3.5 с), яркость меняется не более чем на 6%.
    private const float PulseSpeed = 1.8f;
    private const float PulseBrightnessDip = 0.06f;

    // Сканлайны поверх области заголовка.
    private const float ScanlineSpacing = 2f;
    private const float ScanlineHeight = 1f;
    private const float ScanlineAlpha = 0.18f;
    private const float ScanlineTopFraction = 0.8f;

    private static readonly Color DefaultAccent = new(0.49f, 0.99f, 0.0f);
    private static readonly Color SubtitleColor = new(0.6f, 0.65f, 0.75f);
    private static readonly Color SubtitleShadow = new(0f, 0.02f, 0.05f, 0.65f);
    private static readonly Color TitleShadow = new(0f, 0.05f, 0f, 0.75f);
    private static readonly Color ScanlineColor = new(0f, 0f, 0f, ScanlineAlpha);

    private string _title = DefaultTitle;
    private string _subtitle = DefaultSubtitle;
    private Color _accent = DefaultAccent;
    private float _time;

    /// <summary>Создаёт заголовок меню, не перехватывающий мышь.</summary>
    public MenuTitle()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Название игры, рисуемое крупным шрифтом.</summary>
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

    /// <summary>Подзаголовок под названием игры.</summary>
    public string Subtitle
    {
        get => _subtitle;
        set
        {
            string next = value ?? string.Empty;
            if (_subtitle == next)
            {
                return;
            }

            _subtitle = next;
            QueueRedraw();
        }
    }

    /// <summary>Акцентный цвет заголовка (по умолчанию зелёный 0.49, 0.99, 0.0).</summary>
    public Color Accent
    {
        get => _accent;
        set
        {
            _accent = value;
            QueueRedraw();
        }
    }

    /// <summary>
    /// Задаёт подзаголовок и перерисовывает виджет.
    /// </summary>
    /// <param name="subtitle">Новый текст подзаголовка; пустая строка скрывает его.</param>
    public void SetSubtitle(string subtitle)
    {
        Subtitle = subtitle ?? string.Empty;
    }

    /// <inheritdoc />
    public override Vector2 _GetMinimumSize() => new(MinWidth, MinHeight);

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        float width = Mathf.Max(1f, Size.X);

        // Медленная пульсация: 0..1, управляет прозрачностью свечения и лёгким притуханием текста.
        float pulse = 0.5f + (0.5f * Mathf.Sin(_time * PulseSpeed));
        float glowAlpha = GlowMinAlpha + ((GlowMaxAlpha - GlowMinAlpha) * pulse);
        float brightness = 1f - (PulseBrightnessDip * (1f - pulse));

        float titleBaseline = font.GetAscent(TitleFontSize);

        if (!string.IsNullOrEmpty(_title))
        {
            DrawTitle(font, width, titleBaseline, glowAlpha, brightness);
        }

        if (!string.IsNullOrEmpty(_subtitle))
        {
            float subtitleBaseline = titleBaseline + SubtitleGap;
            DrawString(
                font,
                new Vector2(1f, subtitleBaseline + 1f),
                _subtitle,
                HorizontalAlignment.Left,
                width,
                SubtitleFontSize,
                SubtitleShadow);
            DrawString(
                font,
                new Vector2(0f, subtitleBaseline),
                _subtitle,
                HorizontalAlignment.Left,
                width,
                SubtitleFontSize,
                SubtitleColor);
        }
    }

    private void DrawTitle(Font font, float width, float baseline, float glowAlpha, float brightness)
    {
        // Мягкое свечение: три полупрозрачных смещённых прохода вокруг букв.
        var glow = new Color(_accent.R, _accent.G, _accent.B, _accent.A * glowAlpha);
        DrawGlowPass(font, width, new Vector2(-GlowOffset, baseline), glow);
        DrawGlowPass(font, width, new Vector2(GlowOffset, baseline), glow);
        DrawGlowPass(font, width, new Vector2(0f, baseline + GlowOffset), glow);

        // Тень под буквами.
        DrawString(
            font,
            new Vector2(ShadowOffset, baseline + ShadowOffset),
            _title,
            HorizontalAlignment.Left,
            width,
            TitleFontSize,
            TitleShadow);

        // Основной текст с лёгкой пульсацией яркости.
        var main = new Color(
            Mathf.Min(1f, _accent.R * brightness),
            Mathf.Min(1f, _accent.G * brightness),
            Mathf.Min(1f, _accent.B * brightness),
            _accent.A);
        DrawString(font, new Vector2(0f, baseline), _title, HorizontalAlignment.Left, width, TitleFontSize, main);

        DrawScanlines(font, width, baseline);
    }

    private void DrawGlowPass(Font font, float width, Vector2 position, Color color)
    {
        DrawString(font, position, _title, HorizontalAlignment.Left, width, TitleFontSize, color);
    }

    private void DrawScanlines(Font font, float width, float baseline)
    {
        float titleWidth = Mathf.Min(width, font.GetStringSize(_title, HorizontalAlignment.Left, -1f, TitleFontSize).X);
        if (titleWidth <= 0f)
        {
            return;
        }

        float top = Mathf.Max(0f, baseline - (TitleFontSize * ScanlineTopFraction));
        for (float y = top; y <= baseline + ScanlineHeight; y += ScanlineSpacing)
        {
            DrawRect(new Rect2(0f, y, titleWidth, ScanlineHeight), ScanlineColor);
        }
    }
}
