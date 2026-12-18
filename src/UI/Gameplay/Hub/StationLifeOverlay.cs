using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Необязательная плашка хаба «Пока вас не было» (1–3 изменения с прошлого визита на станцию).
/// </summary>
/// <remarks>
/// <para>
/// Рисуется кодом в логической сетке 640×480 и не перехватывает ввод
/// (<see cref="Control.MouseFilter"/> = <c>Ignore</c>). Показывается при возврате в хаб
/// (после рейса или новой смены), если <c>LivingStationSnapshot.HasWhileAway</c> истинно,
/// и сама гаснет через несколько секунд; модальные панели диалога/доски её перекрывают.
/// </para>
/// </remarks>
public partial class StationLifeOverlay : Control
{
    private const float DesignWidth = HudLayoutZones.DesignWidth;
    private const float DesignHeight = HudLayoutZones.DesignHeight;
    private static readonly HudRect CardZone = HudLayoutZones.StationLife;
    private static readonly float CardLeft = CardZone.X + 4.0f;
    private static readonly float CardBottom = CardZone.Bottom;
    private const float CardPadX = 10.0f;
    private const float CardPadY = 5.0f;
    private static readonly float MaxCardWidth = CardZone.Width - 8.0f;
    private const float VisibleSeconds = 12.0f;
    private const float FadeSeconds = 1.2f;
    private const int TitleFont = 11;
    private const int LineFont = 10;

    private string _title = "ПОКА ВАС НЕ БЫЛО";
    private string[] _lines = Array.Empty<string>();
    private float _remaining;
    private bool _suppressedDrawn;

    /// <summary>
    /// Условие хоста: <see langword="true"/>, когда открыта модалка/пауза/путеводитель — плашка
    /// не рисуется поверх панели и возвращается (если не истекла) после её закрытия.
    /// </summary>
    public Func<bool>? SuppressedProvider { get; set; }

    /// <summary>Показывает сводку «Пока вас не было» с автозатуханием.</summary>
    /// <param name="elapsedSeconds">Сколько игровых секунд прошло с прошлого визита (0 — не показывать).</param>
    /// <param name="lines">1–3 готовых строки изменений.</param>
    public void ShowWhileAway(long elapsedSeconds, IReadOnlyList<string> lines)
    {
        if (lines is null || lines.Count == 0)
        {
            HideOverlay();
            return;
        }

        int count = Math.Min(3, lines.Count);
        var copy = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            string line = (lines[i] ?? string.Empty).Trim();
            if (line.Length > 0)
            {
                copy.Add(line);
            }
        }

        if (copy.Count == 0)
        {
            HideOverlay();
            return;
        }

        _title = "ПОКА ВАС НЕ БЫЛО";
        if (elapsedSeconds >= 60)
        {
            _title += " · " + (elapsedSeconds / 60).ToString(CultureInfo.InvariantCulture) + " мин";
        }
        else if (elapsedSeconds > 0)
        {
            _title += " · " + elapsedSeconds.ToString(CultureInfo.InvariantCulture) + " с";
        }

        _lines = copy.ToArray();
        _remaining = VisibleSeconds;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Немедленно скрывает плашку (модальная панель, посадка на корабль, dispose).</summary>
    public void HideOverlay()
    {
        _remaining = 0.0f;
        _lines = Array.Empty<string>();
        _suppressedDrawn = false;
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        // Под модалкой таймер стоит: карточка не «сгорает» за спиной открытой панели.
        bool suppressed = SuppressedProvider?.Invoke() == true;
        if (suppressed)
        {
            if (!_suppressedDrawn)
            {
                // Один кадр перерисовки нужен, чтобы стереть уже нарисованную плашку.
                _suppressedDrawn = true;
                QueueRedraw();
            }

            return;
        }

        _suppressedDrawn = false;
        _remaining -= (float)delta;
        if (_remaining <= 0.0f)
        {
            HideOverlay();
            return;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!Visible || _lines.Length == 0 || SuppressedProvider?.Invoke() == true)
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
            size = new Vector2(DesignWidth, DesignHeight);
        }

        float scale = Mathf.Min(size.X / DesignWidth, size.Y / DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (DesignHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        float alpha = Mathf.Clamp(_remaining / FadeSeconds, 0.0f, 1.0f);
        float textLimit = MaxCardWidth - (CardPadX * 2.0f);
        string title = StationHubUiTheme.FitSingleLine(font, _title, textLimit, TitleFont);
        var fitted = new string[_lines.Length];
        float contentWidth = Measure(font, title, TitleFont);
        for (int i = 0; i < _lines.Length; i++)
        {
            fitted[i] = StationHubUiTheme.FitSingleLine(font, "• " + _lines[i], textLimit, LineFont);
            contentWidth = Mathf.Max(contentWidth, Measure(font, fitted[i], LineFont));
        }

        float cardWidth = Mathf.Min(MaxCardWidth, contentWidth + (CardPadX * 2.0f));
        float cardHeight = Mathf.Min(CardZone.Height, (CardPadY * 2.0f) + 12.0f + (_lines.Length * 12.0f));
        float cardTop = CardBottom - cardHeight;
        var card = new Rect2(CardLeft, cardTop, cardWidth, cardHeight);
        DrawRect(card, StationHubUiTheme.WithAlpha(StationHubUiTheme.HudBg, 0.92f * alpha));
        DrawRect(card, StationHubUiTheme.WithAlpha(StationHubUiTheme.DimBorder, alpha), false, 1.0f);
        DrawRect(new Rect2(CardLeft, cardTop, 3.0f, cardHeight), StationHubUiTheme.WithAlpha(StationHubUiTheme.Yellow, alpha));

        float y = cardTop + CardPadY + 9.0f;
        DrawString(
            font,
            new Vector2(CardLeft + CardPadX + 1.0f, y + 1.0f),
            title,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            new Color(0.0f, 0.0f, 0.0f, 0.75f * alpha));
        DrawString(
            font,
            new Vector2(CardLeft + CardPadX, y),
            title,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            StationHubUiTheme.WithAlpha(StationHubUiTheme.Yellow, alpha));
        y += 3.0f;
        for (int i = 0; i < fitted.Length; i++)
        {
            y += 12.0f;
            DrawString(
                font,
                new Vector2(CardLeft + CardPadX + 1.0f, y + 1.0f),
                fitted[i],
                HorizontalAlignment.Left,
                -1.0f,
                LineFont,
                new Color(0.0f, 0.0f, 0.0f, 0.75f * alpha));
            DrawString(
                font,
                new Vector2(CardLeft + CardPadX, y),
                fitted[i],
                HorizontalAlignment.Left,
                -1.0f,
                LineFont,
                StationHubUiTheme.WithAlpha(StationHubUiTheme.TextMain, alpha));
        }
    }

    private static float Measure(Font font, string text, int fontSize)
        => text.Length == 0 ? 0.0f : font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
}
