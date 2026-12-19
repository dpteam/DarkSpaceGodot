using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.Gameplay.Station;

/// <summary>
/// Двухмерный HUD-слой поверх 3D-хаба станции: заголовок станции и комнаты, верхняя подсказка
/// управления, контекстный промпт взаимодействия «[E] …», карточка старта корабля и вспышки/затемнение.
/// </summary>
/// <remarks>
/// Рисуется кодом в логической сетке 640×480 (масштабируется по размеру контрола) шрифтом
/// <see cref="ThemeDB.FallbackFont"/>; поверх работает <c>Ps1Overlay</c>. Все параметры выставляет
/// <see cref="StationHubView"/>; сам оверлей ввод не перехватывает и не хранит состояние.
/// </remarks>
public partial class HubHudOverlay : Control
{
    /// <summary>Режим отображения HUD.</summary>
    public enum HudMode
    {
        /// <summary>Ничего не рисовать, кроме полноэкранной заливки (затемнение/вспышка).</summary>
        None,

        /// <summary>Свободная прогулка по станции: заголовки, подсказка управления, промпт.</summary>
        Roam,

        /// <summary>Короткая сцена старта корабля после посадки в шлюз.</summary>
        Launch,
    }

    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColOrange = new(1.0f, 0.60f, 0.24f);
    private static readonly Color ColHudText = new(0.74f, 0.82f, 0.90f);
    private static readonly Color ColTextDim = new(0.56f, 0.68f, 0.84f);
    private static readonly Color ColDark = new(0.012f, 0.016f, 0.035f);

    /// <summary>Текущий режим отображения.</summary>
    public HudMode Mode { get; set; } = HudMode.None;

    /// <summary>
    /// Рисовать ли фоновые элементы прогулки (шапка станции/комнаты, подсказка управления,
    /// контекстный промпт, тост и полоса удержания). Хаб выставляет <see langword="false"/>
    /// при открытой модалке, паузе, путеводителе, колесе эмоций и сцене старта, чтобы фоновая
    /// обвязка не перекрывала текст панели; затемнение/вспышка (<see cref="OverlayAlpha"/>)
    /// продолжают работать в любом режиме.
    /// </summary>
    public bool AmbientVisible { get; set; } = true;

    /// <summary>Заголовок станции в левом верхнем углу: «СТАНЦИЯ «…»».</summary>
    public string StationCaption { get; set; } = string.Empty;

    /// <summary>Название текущей комнаты в правом верхнем углу.</summary>
    public string RoomTitle { get; set; } = string.Empty;

    /// <summary>Прозрачность заголовков 0..1.</summary>
    public float HeaderAlpha { get; set; }

    /// <summary>Текст верхней подсказки управления.</summary>
    public string HintText { get; set; } = string.Empty;

    /// <summary>Прозрачность верхней подсказки 0..1.</summary>
    public float HintAlpha { get; set; }

    /// <summary>Текст контекстного промпта без клавиши (например, «Терминал контрактов»).</summary>
    public string PromptText { get; set; } = string.Empty;

    /// <summary>Глиф клавиши промпта под текущее устройство («E», «A», «✕»).</summary>
    public string PromptKey { get; set; } = "E";

    /// <summary>Прозрачность промпта 0..1.</summary>
    public float PromptAlpha { get; set; }

    /// <summary>Короткая строка-тост над промптом (например, «ТИХИЙ ГРУЗ СНЯТ · СВЕЧА ГОРИТ»).</summary>
    public string BannerText { get; set; } = string.Empty;

    /// <summary>Прозрачность строки-тоста 0..1 (0 — не показывать).</summary>
    public float BannerAlpha { get; set; }

    /// <summary>Строка ведения по станции: «→ БАР · 14 м · ВОСТОК · T — сброс» (пусто — скрыта).</summary>
    public string NavHintText { get; set; } = string.Empty;

    /// <summary>Прозрачность строки ведения 0..1.</summary>
    public float NavHintAlpha { get; set; }

    /// <summary>Прогресс удержания для выхода в меню 0..1 (0 — не показывать).</summary>
    public float HoldProgress { get; set; }

    /// <summary>Подпись удержания (например, «Удерживайте (Start) — выход в меню»).</summary>
    public string HoldLabel { get; set; } = string.Empty;

    /// <summary>Фаза пульсации клавиши промпта (секунды) для лёгкого мерцания рамки.</summary>
    public float PulseTime { get; set; }

    /// <summary>Первая строка карточки старта корабля.</summary>
    public string LaunchLine1 { get; set; } = string.Empty;

    /// <summary>Вторая строка карточки старта (печатается по буквам).</summary>
    public string LaunchLine2 { get; set; } = string.Empty;

    /// <summary>Сколько символов второй строки уже видно.</summary>
    public int LaunchVisibleChars { get; set; }

    /// <summary>Прозрачность карточки старта 0..1.</summary>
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

        // Поля за пределами кадра 640×480 (непропорциональный контрол) — тёмная заливка.
        DrawSetTransform(Vector2.Zero, 0.0f, Vector2.One);
        float rightEdge = offset.X + (640.0f * scale);
        float bottomEdge = offset.Y + (480.0f * scale);
        if (offset.X > 0.0f)
        {
            DrawRect(new Rect2(0.0f, 0.0f, offset.X, size.Y), ColDark);
        }

        if (offset.Y > 0.0f)
        {
            DrawRect(new Rect2(0.0f, 0.0f, size.X, offset.Y), ColDark);
        }

        if (rightEdge < size.X)
        {
            DrawRect(new Rect2(rightEdge, 0.0f, size.X - rightEdge, size.Y), ColDark);
        }

        if (bottomEdge < size.Y)
        {
            DrawRect(new Rect2(0.0f, bottomEdge, size.X, size.Y - bottomEdge), ColDark);
        }

        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        Font? font = ThemeDB.FallbackFont;
        switch (Mode)
        {
            case HudMode.Roam:
                // Модалка/пауза/путеводитель уступают экран панели: не рисуем шапку, подсказки
                // и промпт, иначе они лезут поверх текста путеводителя и карты станции.
                if (AmbientVisible)
                {
                    DrawRoam(font);
                }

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

    private void DrawRoam(Font? font)
    {
        if (font != null && HeaderAlpha > 0.01f)
        {
            HudRect topZone = HudLayoutZones.StationTopBar;
            const int stationFont = 12;
            const int roomFont = 10;
            const float padX = 12.0f;
            const float columnGap = 10.0f;

            // Правая колонка (название комнаты) резервируется первой: заголовок станции
            // получает только остаток ширины и переносится/обрезается по словам, поэтому
            // «СТАНЦИЯ «Институт «Светлый»»» больше не наезжает на «ЗАЛ ОЖИДАНИЯ».
            float roomLimit = Math.Max(0.0f, (topZone.Width * 0.45f));
            string room = string.IsNullOrEmpty(RoomTitle)
                ? string.Empty
                : HudTextLayout.FitWordsMeasured(RoomTitle, text => Measure(font, text, roomFont), roomLimit);
            float roomWidth = Measure(font, room, roomFont);
            float titleLimit = HudTextLayout.ReserveWidth(topZone.Width, padX, padX, roomWidth, columnGap);
            string caption = HudTextLayout.FitWordsMeasured(
                StationCaption,
                text => Measure(font, text, stationFont),
                titleLimit);

            DrawText(
                font,
                new Vector2(topZone.X + padX, 20.0f),
                caption,
                stationFont,
                WithA(ColCyanBright, HeaderAlpha),
                shadow: true);
            if (roomWidth > 0.0f)
            {
                DrawTextRight(
                    font,
                    topZone.Right - padX,
                    20.0f,
                    room,
                    roomFont,
                    WithA(ColAmber, HeaderAlpha),
                    shadow: true);
            }
        }

        if (font != null)
        {
            DrawTopHintBar(font, HintText, HintAlpha);
            DrawNavHintBar(font);
            DrawPrompt(font);
            DrawHold(font);
            DrawBanner(font);
        }
    }

    /// <summary>Тост-настроение после точки сохранения: узкая плашка над промптом.</summary>
    private void DrawBanner(Font font)
    {
        float alpha = BannerAlpha;
        if (alpha <= 0.01f || string.IsNullOrEmpty(BannerText))
        {
            return;
        }

        const int fontSize = 10;
        HudRect zone = HudLayoutZones.StationBanner;
        string fitted = HudTextLayout.FitWordsMeasured(
            BannerText,
            text => Measure(font, text, fontSize),
            zone.Width - 24.0f);
        float textWidth = font.GetStringSize(fitted, HorizontalAlignment.Left, -1.0f, fontSize).X;
        float barWidth = Mathf.Min(zone.Width, Mathf.Ceil((textWidth + 24.0f) * 0.5f) * 2.0f);
        float x = Mathf.Round(zone.CenterX - (barWidth * 0.5f));
        float y = zone.Y;
        DrawRect(new Rect2(x, y, barWidth, zone.Height), new Color(0.012f, 0.02f, 0.045f, 0.82f * alpha));
        DrawRect(new Rect2(x, y, barWidth, 1.0f), WithA(ColAmber, 0.62f * alpha));
        DrawRect(new Rect2(x, y + zone.Height - 1.0f, barWidth, 1.0f), WithA(ColCyan, 0.35f * alpha));
        DrawTextCentered(font, zone.CenterX, y + 13.0f, fitted, fontSize, WithA(ColAmber, alpha), shadow: true);
    }

    private void DrawHold(Font font)
    {
        if (HoldProgress <= 0.001f)
        {
            return;
        }

        HudRect zone = HudLayoutZones.StationHold;
        float barW = zone.Width;
        const float barH = 8.0f;
        float x = zone.X;
        float y = zone.Y + 6.0f;
        float progress = Mathf.Clamp(HoldProgress, 0.0f, 1.0f);
        DrawRect(new Rect2(x - 2.0f, y - 2.0f, barW + 4.0f, barH + 4.0f), new Color(0.012f, 0.02f, 0.045f, 0.86f));
        DrawRect(new Rect2(x, y, barW, barH), new Color(0.10f, 0.14f, 0.22f, 1.0f));
        DrawRect(new Rect2(x, y, barW * progress, barH), ColAmber);
        if (!string.IsNullOrEmpty(HoldLabel))
        {
            DrawTextCentered(font, 320.0f, y - 6.0f, HoldLabel, 10, ColCyanBright, shadow: true);
        }
    }

    /// <summary>
    /// Строка ведения по станции в нижней безопасной зоне HUD (над приборной полосой):
    /// цель, расстояние, направление и подсказка сброса. Рисуется только при активной цели.
    /// </summary>
    private void DrawNavHintBar(Font font)
    {
        float alpha = NavHintAlpha;
        if (alpha <= 0.01f || string.IsNullOrEmpty(NavHintText))
        {
            return;
        }

        HudRect zone = HudLayoutZones.StationBottomHint;
        string fitted = HudTextLayout.FitWordsMeasured(
            NavHintText,
            value => Measure(font, value, 10),
            zone.Width - 28.0f);
        float textWidth = font.GetStringSize(fitted, HorizontalAlignment.Left, -1.0f, 10).X;
        float barWidth = Mathf.Min(zone.Width, Mathf.Ceil((textWidth + 28.0f) * 0.5f) * 2.0f);
        float x = Mathf.Round(zone.CenterX - (barWidth * 0.5f));
        float y = zone.Y;
        DrawRect(new Rect2(x, y, barWidth, zone.Height), new Color(0.012f, 0.02f, 0.045f, 0.86f * alpha));
        DrawRect(new Rect2(x, y, barWidth, 2.0f), WithA(ColAmber, 0.70f * alpha));
        DrawRect(new Rect2(x, y + zone.Height - 2.0f, barWidth, 2.0f), WithA(ColCyan, 0.30f * alpha));
        DrawTextCentered(font, zone.CenterX, y + 15.0f, fitted, 10, WithA(ColAmber, alpha), shadow: true);
    }

    private void DrawTopHintBar(Font font, string text, float alpha)
    {
        if (alpha <= 0.01f || string.IsNullOrEmpty(text))
        {
            return;
        }

        HudRect zone = HudLayoutZones.StationHint;
        string fitted = HudTextLayout.FitWordsMeasured(
            text,
            value => Measure(font, value, 9),
            zone.Width - 26.0f);
        float textWidth = font.GetStringSize(fitted, HorizontalAlignment.Left, -1.0f, 9).X;
        float barWidth = Mathf.Min(zone.Width, Mathf.Ceil((textWidth + 26.0f) * 0.5f) * 2.0f);
        float x = Mathf.Round(zone.CenterX - (barWidth * 0.5f));
        float y = zone.Y + 2.0f;
        DrawRect(new Rect2(x, y, barWidth, 20.0f), new Color(0.012f, 0.02f, 0.045f, 0.74f * alpha));
        DrawRect(new Rect2(x, y, barWidth, 1.0f), WithA(ColCyan, 0.32f * alpha));
        DrawRect(new Rect2(x, y + 19.0f, barWidth, 1.0f), WithA(ColCyan, 0.20f * alpha));
        DrawTextCentered(font, zone.CenterX, y + 14.0f, fitted, 9, WithA(ColHudText, alpha), shadow: true);
    }

    private void DrawPrompt(Font font)
    {
        float alpha = PromptAlpha;
        if (alpha <= 0.01f || string.IsNullOrEmpty(PromptText))
        {
            return;
        }

        string key = string.IsNullOrEmpty(PromptKey) ? "E" : PromptKey;
        const int fontSize = 13;
        float keyBox = 26.0f;
        HudRect zone = HudLayoutZones.StationPrompt;
        string fitted = HudTextLayout.FitWordsMeasured(
            PromptText,
            text => Measure(font, text, fontSize),
            zone.Width - 60.0f);
        float labelWidth = font.GetStringSize(fitted, HorizontalAlignment.Left, -1.0f, fontSize).X;
        float boxWidth = Mathf.Min(zone.Width, Mathf.Ceil((16.0f + keyBox + 10.0f + labelWidth + 16.0f) * 0.5f) * 2.0f);
        float x = Mathf.Round(zone.CenterX - (boxWidth * 0.5f));
        float y = zone.Y;
        float pulse = 0.72f + (0.28f * Mathf.Sin(PulseTime * 5.0f));

        DrawRect(new Rect2(x, y, boxWidth, zone.Height), new Color(0.012f, 0.02f, 0.045f, 0.90f * alpha));
        DrawRect(new Rect2(x, y, boxWidth, 2.0f), WithA(ColAmber, 0.85f * alpha * pulse));
        DrawRect(new Rect2(x, y + zone.Height - 2.0f, boxWidth, 2.0f), WithA(ColCyan, 0.45f * alpha));

        float kx = x + 12.0f;
        float ky = y + 7.0f;
        DrawRect(new Rect2(kx, ky, keyBox, 22.0f), WithA(ColAmber, 0.92f * alpha));
        DrawRect(new Rect2(kx + 2.0f, ky + 2.0f, keyBox - 4.0f, 18.0f), WithA(new Color(0.08f, 0.06f, 0.03f), alpha));
        DrawTextCentered(font, kx + (keyBox * 0.5f), ky + 17.0f, key, 14, WithA(ColAmber, alpha));

        float tx = kx + keyBox + 10.0f;
        DrawText(font, new Vector2(tx, y + 23.0f), fitted, fontSize, WithA(ColCyanBright, alpha), shadow: true);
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
            DrawBottomHintBar(font, HintText, HintAlpha);
        }
    }

    private void DrawBottomHintBar(Font font, string text, float alpha)
    {
        if (alpha <= 0.01f || string.IsNullOrEmpty(text))
        {
            return;
        }

        HudRect zone = HudLayoutZones.StationBottomHint;
        string fitted = HudTextLayout.FitWordsMeasured(
            text,
            value => Measure(font, value, 11),
            zone.Width - 28.0f);
        float textWidth = font.GetStringSize(fitted, HorizontalAlignment.Left, -1.0f, 11).X;
        float barWidth = Mathf.Min(zone.Width, Mathf.Ceil((textWidth + 28.0f) * 0.5f) * 2.0f);
        float x = Mathf.Round(zone.CenterX - (barWidth * 0.5f));
        float y = zone.Y;
        DrawRect(new Rect2(x, y, barWidth, zone.Height), new Color(0.012f, 0.02f, 0.045f, 0.86f * alpha));
        DrawRect(new Rect2(x, y, barWidth, 2.0f), WithA(ColCyan, 0.45f * alpha));
        DrawRect(new Rect2(x, y + zone.Height - 2.0f, barWidth, 2.0f), WithA(ColCyan, 0.25f * alpha));
        DrawTextCentered(font, zone.CenterX, y + 16.0f, fitted, 11, WithA(ColHudText, alpha), shadow: true);
    }

    private static float Measure(Font font, string text, int fontSize)
        => string.IsNullOrEmpty(text) ? 0.0f : font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;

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
