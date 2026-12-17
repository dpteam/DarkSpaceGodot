using System;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Субтитры бортового компьютера: короткая панель в нижней левой части кадра 640×480,
/// две строки русского текста и (опционально) строка инопланетного оригинала.
/// </summary>
/// <remarks>
/// <para>
/// Оверлей не перехватывает ввод, не спорит с правой колонкой чата/ленты уведомлений и не
/// рисуется поверх модальных панелей: <c>SystemFlightView</c> скрывает его вместе с
/// фоновым HUD через <c>HudOverlayPolicy</c>. Ввод и игровые правила оверлей не трогает.
/// </para>
/// <para>
/// Панель рисуется кодом в логической сетке 640×480 с letterbox-масштабом, как тосты
/// достижений: на других разрешениях текст остаётся читаемым без внешних ассетов.
/// </para>
/// </remarks>
public partial class SubtitleOverlay : Control
{
    private const float ReferenceWidth = 640f;
    private const float ReferenceHeight = 480f;
    private const float BaselineBottom = 302f;
    private const float PanelLeft = 12f;
    private const float PanelWidth = 322f;
    private const float PanelPadX = 7f;
    private const float PanelPadY = 5f;
    private const float LineGap = 2f;
    private const float FadeSeconds = 0.18f;
    private const int NormalFontSize = 11;
    private const int LargeFontSize = 13;

    private static readonly Color PanelBackground = new(0.01f, 0.02f, 0.035f, 0.86f);
    private static readonly Color PanelBorder = new(0.0f, 0.85f, 0.95f, 0.75f);
    private static readonly Color TextColor = new(0.93f, 0.97f, 1.0f);
    private static readonly Color AlienColor = new(0.55f, 0.86f, 0.72f, 0.92f);

    private string[] _lines = Array.Empty<string>();
    private string _alienLine = string.Empty;
    private float _remaining;
    private float _duration;
    private bool _large;
    private bool _suppressed;

    /// <summary>Временно не рисовать субтитры (открыта панель, фоторежим, пауза).</summary>
    public bool Suppressed
    {
        get => _suppressed;
        set
        {
            if (_suppressed == value)
            {
                return;
            }

            _suppressed = value;
            if (value)
            {
                Clear();
            }
            else
            {
                QueueRedraw();
            }
        }
    }

    /// <summary>Показывается ли субтитр прямо сейчас (для QA и логов).</summary>
    public bool IsShowing => !_suppressed && _remaining > 0f && _lines.Length > 0;

    /// <summary>Текущие строки русского субтитра (для QA).</summary>
    public string[] Lines => _lines;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <summary>Показывает субтитр на заданное время.</summary>
    /// <param name="subtitle">Готовые строки (не более двух по умолчанию).</param>
    /// <param name="seconds">Сколько секунд держать на экране.</param>
    /// <param name="size">Размер шрифта.</param>
    /// <param name="alienLine">Инопланетный оригинал или пустая строка.</param>
    public void Show(TtsSubtitle subtitle, float seconds, TtsSubtitleSize size, string? alienLine = null)
    {
        if (_suppressed || subtitle is null || !subtitle.HasText)
        {
            return;
        }

        _lines = subtitle.Lines;
        _alienLine = string.IsNullOrWhiteSpace(alienLine) ? string.Empty : alienLine.Trim();
        _large = size == TtsSubtitleSize.Large;
        _duration = Math.Max(0.35f, seconds);
        _remaining = _duration;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Убирает субтитр с экрана.</summary>
    public void Clear()
    {
        _lines = Array.Empty<string>();
        _alienLine = string.Empty;
        _remaining = 0f;
        _duration = 0f;
        Visible = false;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_remaining <= 0f)
        {
            return;
        }

        _remaining -= (float)Math.Clamp(delta, 0.0, 0.25);
        if (_remaining <= 0f)
        {
            _remaining = 0f;
            _lines = Array.Empty<string>();
            _alienLine = string.Empty;
            Visible = false;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (_suppressed || _remaining <= 0f || _lines.Length == 0)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(ReferenceWidth, ReferenceHeight);
        }

        float scale = Mathf.Min(viewport.X / ReferenceWidth, viewport.Y / ReferenceHeight);
        if (scale <= 0f)
        {
            scale = 1f;
        }

        Vector2 offset = new(
            Mathf.Round((viewport.X - (ReferenceWidth * scale)) * 0.5f),
            Mathf.Round((viewport.Y - (ReferenceHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        float alpha = Mathf.Clamp(Mathf.Min(_remaining, _duration - _remaining) / FadeSeconds, 0f, 1f);
        int fontSize = _large ? LargeFontSize : NormalFontSize;
        float lineHeight = fontSize + LineGap;
        int lineCount = _lines.Length + (_alienLine.Length > 0 ? 1 : 0);
        float panelHeight = (lineCount * lineHeight) + (PanelPadY * 2f) - LineGap;
        float top = BaselineBottom - panelHeight;

        DrawRect(new Rect2(PanelLeft, top, PanelWidth, panelHeight), PanelBackground.Lerp(Colors.Transparent, 1f - alpha));
        DrawRect(
            new Rect2(PanelLeft, top, PanelWidth, panelHeight),
            PanelBorder.Lerp(Colors.Transparent, 1f - alpha),
            false,
            1f);

        float y = top + PanelPadY + fontSize;
        for (int i = 0; i < _lines.Length; i++)
        {
            DrawString(
                font,
                new Vector2(PanelLeft + PanelPadX, y),
                _lines[i],
                HorizontalAlignment.Left,
                PanelWidth - (PanelPadX * 2f),
                fontSize,
                TextColor.Lerp(Colors.Transparent, 1f - alpha));
            y += lineHeight;
        }

        if (_alienLine.Length > 0)
        {
            DrawString(
                font,
                new Vector2(PanelLeft + PanelPadX, y),
                _alienLine,
                HorizontalAlignment.Left,
                PanelWidth - (PanelPadX * 2f),
                fontSize - 1,
                AlienColor.Lerp(Colors.Transparent, 1f - alpha));
        }
    }
}
