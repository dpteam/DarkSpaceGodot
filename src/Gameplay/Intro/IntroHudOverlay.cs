using Godot;

namespace DarkSpace.Gameplay.Intro;

/// <summary>
/// Двухмерный HUD-слой поверх 3D-интро: заголовок локации, подсказки, карточка рейса и вспышки/затемнение.
/// </summary>
/// <remarks>
/// Рисуется кодом в логической сетке 640×480 (масштабируется по размеру контрола) шрифтом
/// <see cref="ThemeDB.FallbackFont"/>; поверх работает <c>Ps1Overlay</c>. Все параметры выставляет
/// <see cref="StationIntroView"/> каждый кадр, сам оверлей ввод не перехватывает и не хранит состояние.
/// </remarks>
public partial class IntroHudOverlay : Control
{
    /// <summary>Режим отображения текстового слоя.</summary>
    public enum HudMode
    {
        /// <summary>Ничего не рисовать (кроме полноэкранной заливки).</summary>
        None,

        /// <summary>Зал станции: заголовок локации и нижняя подсказка.</summary>
        Hall,

        /// <summary>Сцена старта: карточка рейса и подсказка.</summary>
        Launch,
    }

    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColHudText = new(0.74f, 0.82f, 0.90f);
    private static readonly Color ColTextDim = new(0.50f, 0.62f, 0.78f);
    private static readonly Color ColDark = new(0.012f, 0.016f, 0.035f);

    private Vector2 _rootOffset;
    private float _rootScale = 1.0f;

    /// <summary>Текущий режим текстового слоя.</summary>
    public HudMode Mode { get; set; } = HudMode.None;

    /// <summary>Заголовок станции в левом верхнем углу (режим <see cref="HudMode.Hall"/>).</summary>
    public string StationCaption { get; set; } = string.Empty;

    /// <summary>Правая подпись в верхнем углу (режим <see cref="HudMode.Hall"/>).</summary>
    public string RightCaption { get; set; } = "ДЕПАРТАЦИЯ ДАЛЬНИХ РЕЙСОВ";

    /// <summary>Прозрачность заголовка локации 0..1.</summary>
    public float LocationAlpha { get; set; }

    /// <summary>Текст нижней подсказки.</summary>
    public string HintText { get; set; } = string.Empty;

    /// <summary>Прозрачность нижней подсказки 0..1.</summary>
    public float HintAlpha { get; set; }

    /// <summary>Первая строка карточки рейса (режим <see cref="HudMode.Launch"/>).</summary>
    public string LaunchLine1 { get; set; } = string.Empty;

    /// <summary>Вторая строка карточки рейса (печатается по буквам).</summary>
    public string LaunchLine2 { get; set; } = string.Empty;

    /// <summary>Сколько символов второй строки уже видно.</summary>
    public int LaunchVisibleChars { get; set; }

    /// <summary>Прозрачность карточки рейса 0..1.</summary>
    public float LaunchCaptionAlpha { get; set; }

    /// <summary>Показывать ли курсор в конце печатаемой строки.</summary>
    public bool LaunchCursorVisible { get; set; }

    /// <summary>Цвет полноэкранной заливки поверх всего (вспышка/затемнение).</summary>
    public Color OverlayColor { get; set; } = ColDark;

    /// <summary>Прозрачность полноэкранной заливки 0..1.</summary>
    public float OverlayAlpha { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            return;
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        _rootOffset = offset;
        _rootScale = scale;

        // Фон за пределами кадра 640×480 (непропорциональный контрол) — тёмная заливка.
        float inverse = 1.0f / scale;
        float left = -offset.X * inverse;
        float top = -offset.Y * inverse;
        float right = (size.X - offset.X) * inverse;
        float bottom = (size.Y - offset.Y) * inverse;
        DrawSetTransform(Vector2.Zero, 0.0f, Vector2.One);
        if (left > 0.0f)
        {
            DrawRect(new Rect2(0.0f, 0.0f, offset.X, size.Y), ColDark);
        }

        if (top > 0.0f)
        {
            DrawRect(new Rect2(0.0f, 0.0f, size.X, offset.Y), ColDark);
        }

        if (right > 640.0f)
        {
            DrawRect(new Rect2(offset.X + (640.0f * scale), 0.0f, size.X - offset.X - (640.0f * scale), size.Y), ColDark);
        }

        if (bottom > 480.0f)
        {
            DrawRect(new Rect2(0.0f, offset.Y + (480.0f * scale), size.X, size.Y - offset.Y - (480.0f * scale)), ColDark);
        }

        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        Font? font = ThemeDB.FallbackFont;
        switch (Mode)
        {
            case HudMode.Hall:
                DrawHall(font);
                break;

            case HudMode.Launch:
                DrawLaunch(font);
                break;
        }

        if (OverlayAlpha > 0.004f)
        {
            DrawRect(new Rect2(0.0f, 0.0f, 640.0f, 480.0f), WithA(OverlayColor, OverlayAlpha));
        }
    }

    private void DrawHall(Font? font)
    {
        if (font != null && LocationAlpha > 0.01f)
        {
            DrawText(font, new Vector2(12.0f, 23.0f), StationCaption, 12, WithA(ColCyanBright, LocationAlpha), shadow: true);
            DrawTextRight(font, 630.0f, 23.0f, RightCaption, 10, WithA(ColTextDim, LocationAlpha));
        }

        if (font != null)
        {
            DrawHintBar(font, HintText, HintAlpha);
        }
    }

    private void DrawLaunch(Font? font)
    {
        float capA = LaunchCaptionAlpha;
        if (capA > 0.01f && font != null)
        {
            DrawRect(new Rect2(150.0f, 380.0f, 340.0f, 58.0f), new Color(0.012f, 0.02f, 0.045f, 0.74f * capA));
            DrawRect(new Rect2(150.0f, 380.0f, 340.0f, 2.0f), WithA(ColCyan, 0.6f * capA));
            DrawRect(new Rect2(150.0f, 436.0f, 340.0f, 2.0f), WithA(ColCyan, 0.35f * capA));
            DrawTextCentered(font, 320.0f, 400.0f, LaunchLine1, 13, WithA(ColCyanBright, capA), shadow: true);

            int chars = Mathf.Clamp(LaunchVisibleChars, 0, LaunchLine2.Length);
            if (chars > 0)
            {
                string shown = LaunchLine2[..chars];
                DrawTextCentered(font, 320.0f, 424.0f, shown, 11, WithA(ColAmber, capA), shadow: true);
                if (chars < LaunchLine2.Length && LaunchCursorVisible)
                {
                    float fullW = font.GetStringSize(LaunchLine2, HorizontalAlignment.Left, -1.0f, 11).X;
                    float shownW = font.GetStringSize(shown, HorizontalAlignment.Left, -1.0f, 11).X;
                    float cx = 320.0f - (fullW * 0.5f) + shownW + 2.0f;
                    DrawRect(new Rect2(cx, 415.0f, 6.0f, 10.0f), WithA(ColAmber, capA));
                }
            }
        }

        if (font != null)
        {
            DrawHintBar(font, HintText, HintAlpha);
        }
    }

    private void DrawHintBar(Font font, string text, float alpha)
    {
        if (alpha <= 0.01f || string.IsNullOrEmpty(text))
        {
            return;
        }

        float textWidth = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, 11).X;
        float barWidth = Mathf.Ceil((textWidth + 28.0f) * 0.5f) * 2.0f;
        float x = Mathf.Round((640.0f - barWidth) * 0.5f);
        DrawRect(new Rect2(x, 454.0f, barWidth, 22.0f), new Color(0.012f, 0.02f, 0.045f, 0.86f * alpha));
        DrawRect(new Rect2(x, 454.0f, barWidth, 2.0f), WithA(ColCyan, 0.45f * alpha));
        DrawRect(new Rect2(x, 474.0f, barWidth, 2.0f), WithA(ColCyan, 0.25f * alpha));
        DrawTextCentered(font, 320.0f, 470.0f, text, 11, WithA(ColHudText, alpha), shadow: true);
    }

    private void DrawText(Font font, Vector2 position, string text, int fontSize, Color color, bool shadow = false)
    {
        if (shadow)
        {
            DrawString(
                font,
                position + new Vector2(1.0f, 1.0f),
                text,
                HorizontalAlignment.Left,
                -1.0f,
                fontSize,
                new Color(0.0f, 0.01f, 0.04f, color.A * 0.85f));
        }

        DrawString(font, position, text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }

    private void DrawTextCentered(Font font, float centerX, float baseline, string text, int fontSize, Color color, bool shadow = false)
    {
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        DrawText(font, new Vector2(Mathf.Round(centerX - (width * 0.5f)), baseline), text, fontSize, color, shadow);
    }

    private void DrawTextRight(Font font, float rightX, float baseline, string text, int fontSize, Color color, bool shadow = false)
    {
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        DrawText(font, new Vector2(Mathf.Round(rightX - width), baseline), text, fontSize, color, shadow);
    }

    private static Color WithA(Color c, float alpha) => new(c.R, c.G, c.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
}
