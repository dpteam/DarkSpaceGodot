using System;
using DarkSpace.Core.Companion;
using Godot;

namespace DarkSpace.UI.Gameplay.Companion;

/// <summary>
/// Автономный PS1-оверлей одной реплики «Фаната Архитектора» (640×480, логическая сетка):
/// тёмная панель с оранжевой рамкой в правой нижней части экрана, пиксельная иконка-колобок,
/// подпись «Фанат» и текст до двух строк с плавным затуханием за 2 секунды.
/// </summary>
/// <remarks>
/// <para>
/// Оверлей сам владеет <see cref="FanCompanionChat"/> и по умолчанию прокачивает его в
/// <see cref="_Process"/> (<see cref="AutoPump"/> = <see langword="true"/>, активность —
/// <see cref="Active"/>). Ввод не перехватывает (<c>MouseFilter = Ignore</c>), внешних
/// ассетов/шрифтов не использует (<see cref="ThemeDB.FallbackFont"/>). Подходит как для
/// 3D-хаба станции, так и для полёта, если не хочется встраиваться в <c>CrewOverlay</c>.
/// </para>
/// <para>
/// Интеграция: добавить на <see cref="CanvasLayer"/> (слой ≥ 20), якорь FullRect, вызвать
/// <see cref="Configure"/> с сидом сессии, при событиях вызывать <see cref="Notify"/> /
/// <see cref="OnLine"/>; при паузе/скрытии выставлять <see cref="Active"/> = false.
/// </para>
/// </remarks>
public partial class FanCompanionOverlay : Control
{
    /// <summary>Имя говорящего в чате.</summary>
    public const string SpeakerName = "Фанат";

    /// <summary>X панели по умолчанию в логических координатах 640×480.</summary>
    public const float DefaultPanelX = 326.0f;

    /// <summary>Y панели по умолчанию в логических координатах 640×480.</summary>
    public const float DefaultPanelY = 380.0f;

    /// <summary>Ширина панели в логических координатах.</summary>
    public const float PanelWidth = 304.0f;

    /// <summary>Высота панели в логических координатах.</summary>
    public const float PanelHeight = 54.0f;

    private const int SpeakerFontSize = 11;
    private const int MessageFontSize = 10;
    private const float MessageLeftInset = 36.0f;
    private const float MessageRightInset = 8.0f;
    private const float MaxTextWidth = PanelWidth - MessageLeftInset - MessageRightInset;
    private const float AvatarCenterX = 20.0f;
    private const float AvatarCenterY = 18.0f;

    private static readonly Color PanelBg = new(0.022f, 0.016f, 0.02f, 0.88f);
    private static readonly Color PanelBorder = new(1.0f, 0.68f, 0.25f, 0.82f);
    private static readonly Color Accent = new(1.0f, 0.77f, 0.20f, 1.0f);
    private static readonly Color SpeakerColor = new(1.0f, 0.78f, 0.32f, 1.0f);
    private static readonly Color MessageColor = new(0.96f, 0.92f, 0.82f, 1.0f);

    private readonly FanCompanionChat _chat = new();
    private bool _subscribed;
    private bool _hadVisibleLine;

    /// <summary>Чат-планировщик (сид, событие <see cref="FanCompanionChatScheduler.LineEmitted"/>, свойства строки).</summary>
    public FanCompanionChat Chat => _chat;

    /// <summary>Прокачивать ли чат автоматически в <see cref="_Process"/> (по умолчанию да).</summary>
    public bool AutoPump { get; set; } = true;

    /// <summary>Активен ли чат (при <see langword="false"/> планировщик заморожен и реплики не выдаются).</summary>
    public bool Active { get; set; } = true;

    /// <summary>Текущий сид планировщика.</summary>
    public ulong Seed => _chat.Seed;

    /// <summary>Текущая показываемая реплика (пусто, если ничего не показывается).</summary>
    public string CurrentLine => _chat.CurrentLine;

    /// <summary>Показывается ли сейчас реплика.</summary>
    public bool IsLineVisible => _chat.IsLineVisible;

    /// <summary>Левый верхний угол панели в логических координатах 640×480.</summary>
    public Vector2 PanelOrigin { get; set; } = new(DefaultPanelX, DefaultPanelY);

    /// <summary>Дополнительная прозрачность панели 0..1 (поверх затухания реплики).</summary>
    public float PanelOpacity { get; set; } = 1.0f;

    /// <summary>Реплика показана (дублирует <see cref="FanCompanionChatScheduler.LineEmitted"/> для удобства).</summary>
    public event Action<string>? LineShown;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        SetProcess(true);
        if (!_subscribed)
        {
            _chat.LineEmitted += HandleLineEmitted;
            _subscribed = true;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_subscribed)
        {
            _chat.LineEmitted -= HandleLineEmitted;
            _subscribed = false;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (AutoPump)
        {
            _chat.Pump(delta, Active);
        }

        bool visible = _chat.IsLineVisible;
        if (visible || _hadVisibleLine)
        {
            _hadVisibleLine = visible;
            QueueRedraw();
        }
    }

    /// <summary>
    /// Перенастраивает чат на новый сид (сбрасывает таймеры, очередь и текущую строку).
    /// </summary>
    /// <param name="seed">Сид сессии/станции.</param>
    public void Configure(ulong seed)
    {
        _chat.Configure(seed);
        _hadVisibleLine = false;
        QueueRedraw();
    }

    /// <summary>Запрашивает контекстную реакцию на событие (found/join/follow/fuel_low/…).</summary>
    /// <param name="eventTag">Тег события или алиас.</param>
    public void Notify(string eventTag)
    {
        _chat.Notify(eventTag);
        QueueRedraw();
    }

    /// <summary>Ставит в очередь готовую реплику (очищается и ограничивается планировщиком).</summary>
    /// <param name="text">Текст реплики.</param>
    public void OnLine(string text)
    {
        _chat.OnLine(text);
        QueueRedraw();
    }

    /// <summary>
    /// Ручной шаг планировщика (для <see cref="AutoPump"/> = <see langword="false"/>).
    /// </summary>
    /// <param name="delta">Шаги времени, секунды.</param>
    /// <param name="active">Активен ли чат.</param>
    public void Pump(double delta, bool active)
    {
        _chat.Pump(delta, active);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_chat.IsLineVisible)
        {
            return;
        }

        float alpha = (float)_chat.CurrentLineAlpha * Mathf.Clamp(PanelOpacity, 0.0f, 1.0f);
        if (alpha <= 0.004f)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(640.0f, 480.0f);
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        float x = PanelOrigin.X;
        float y = PanelOrigin.Y;
        var panel = new Rect2(x, y, PanelWidth, PanelHeight);
        DrawRect(panel, WithAlpha(PanelBg, PanelBg.A * alpha));
        DrawRect(panel, WithAlpha(PanelBorder, PanelBorder.A * alpha), false, 1.5f);
        DrawRect(new Rect2(x, y, 3.0f, PanelHeight), WithAlpha(Accent, alpha));

        DrawAvatar(x + AvatarCenterX, y + AvatarCenterY, alpha);

        DrawString(
            font,
            new Vector2(x + MessageLeftInset, y + 17.0f),
            SpeakerName,
            HorizontalAlignment.Left,
            -1.0f,
            SpeakerFontSize,
            WithAlpha(SpeakerColor, alpha));

        string text = _chat.CurrentLine;
        WrapTwoLines(font, text, MaxTextWidth, MessageFontSize, out string line1, out string line2);
        Color messageColor = WithAlpha(MessageColor, alpha);
        DrawString(font, new Vector2(x + MessageLeftInset, y + 31.0f), line1, HorizontalAlignment.Left, -1.0f, MessageFontSize, messageColor);
        if (line2.Length > 0)
        {
            DrawString(font, new Vector2(x + MessageLeftInset, y + 44.0f), line2, HorizontalAlignment.Left, -1.0f, MessageFontSize, messageColor);
        }
    }

    private void DrawAvatar(float cx, float cy, float alpha)
    {
        // Пиксельный «колобок-фанат»: жёлтый шар, оранжевая кепка с пропеллером и два глаза.
        DrawCircle(new Vector2(cx, cy), 10.5f, WithAlpha(new Color(0.08f, 0.06f, 0.07f, 0.9f), alpha));
        DrawCircle(new Vector2(cx, cy), 9.0f, WithAlpha(new Color(1.0f, 0.76f, 0.16f, 1.0f), alpha));
        DrawRect(new Rect2(cx - 8.0f, cy - 7.5f, 16.0f, 4.0f), WithAlpha(new Color(0.95f, 0.34f, 0.10f, 1.0f), alpha));
        DrawRect(new Rect2(cx - 1.0f, cy - 11.5f, 2.0f, 4.0f), WithAlpha(new Color(0.35f, 0.42f, 0.58f, 1.0f), alpha));
        DrawRect(new Rect2(cx - 5.0f, cy - 12.3f, 10.0f, 1.6f), WithAlpha(new Color(1.0f, 0.93f, 0.42f, 1.0f), alpha));
        DrawCircle(new Vector2(cx - 3.4f, cy - 0.5f), 2.8f, WithAlpha(new Color(0.98f, 0.98f, 0.95f, 1.0f), alpha));
        DrawCircle(new Vector2(cx + 3.4f, cy - 0.5f), 2.8f, WithAlpha(new Color(0.98f, 0.98f, 0.95f, 1.0f), alpha));
        DrawCircle(new Vector2(cx - 3.2f, cy - 0.4f), 1.3f, WithAlpha(new Color(0.06f, 0.06f, 0.10f, 1.0f), alpha));
        DrawCircle(new Vector2(cx + 3.6f, cy - 0.4f), 1.3f, WithAlpha(new Color(0.06f, 0.06f, 0.10f, 1.0f), alpha));
        DrawRect(new Rect2(cx - 2.5f, cy + 4.2f, 5.0f, 1.5f), WithAlpha(new Color(0.30f, 0.12f, 0.08f, 1.0f), alpha));
    }

    private void HandleLineEmitted(string text)
    {
        _hadVisibleLine = true;
        _ = text;
        LineShown?.Invoke(text);
        QueueRedraw();
    }

    private static Color WithAlpha(Color color, float alpha)
        => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));

    private static void WrapTwoLines(Font font, string text, float maxWidth, int fontSize, out string line1, out string line2)
    {
        line1 = string.Empty;
        line2 = string.Empty;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int index = 0;
        line1 = TakeWords(font, words, ref index, string.Empty, maxWidth, fontSize);
        line2 = TakeWords(font, words, ref index, string.Empty, maxWidth, fontSize);

        if (index < words.Length)
        {
            string rest = string.Join(" ", words, index, words.Length - index);
            string tail = line2.Length > 0 ? line2 + " " + rest : rest;
            line2 = FitText(font, tail, maxWidth, fontSize);
        }
    }

    private static string TakeWords(Font font, string[] words, ref int index, string initial, float maxWidth, int fontSize)
    {
        string line = initial;
        while (index < words.Length)
        {
            string candidate = line.Length == 0 ? words[index] : line + " " + words[index];
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1.0f, fontSize).X > maxWidth)
            {
                break;
            }

            line = candidate;
            index++;
        }

        if (line.Length == 0 && index < words.Length)
        {
            // Одиночное слово шире строки — обрезаем с многоточием и пропускаем его.
            line = FitText(font, words[index], maxWidth, fontSize);
            index++;
        }

        return line;
    }

    private static string FitText(Font font, string text, float maxWidth, int fontSize)
    {
        if (text.Length == 0)
        {
            return text;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X <= maxWidth)
        {
            return text;
        }

        string trimmed = text;
        while (trimmed.Length > 1 && font.GetStringSize(trimmed + "…", HorizontalAlignment.Left, -1.0f, fontSize).X > maxWidth)
        {
            trimmed = trimmed[..^1];
        }

        return trimmed + "…";
    }
}
