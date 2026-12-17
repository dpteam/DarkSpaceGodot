using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная PS1-панель «Что нового» главного меню: версия сборки и список последних изменений.
/// </summary>
/// <remarks>
/// <para>
/// Вся графика рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/>
/// в палитре <see cref="PsxMenuTheme"/> на 640×480, без внешних ассетов. Данные берутся из
/// чистого <see cref="WhatsNewCatalog"/>.
/// </para>
/// <para>
/// Ввод клавиатуры и геймпада (назад/закрыть, прокрутка) маршрутизирует хост — <c>MainMenu</c>;
/// мышь (кнопка «Закрыть», правый клик, колесо, перетаскивание бегунка и клик по дорожке) и тач
/// (тап/долгий тап/перетаскивание списка или бегунка) обрабатываются панелью и поднимают
/// <see cref="CloseRequested"/>.
/// </para>
/// </remarks>
public partial class WhatsNewPanel : Control, IUiHandTarget
{
    /// <summary>Пользователь запросил закрыть панель (кнопка мышью, правый клик).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const float PanelMargin = 14f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 14f;
    private const float ContentTopOffset = 62f;
    private const float FooterLineFromBottom = 34f;
    private const float CloseButtonWidth = 118f;
    private const float CloseButtonHeight = 20f;
    private const float CloseButtonRightGap = 14f;
    private const float CloseButtonBottomGap = 8f;
    private const float ScrollBarWidth = 2f;
    private const float ScrollBarInset = 7f;
    private const float ScrollBarMinThumb = 12f;
    private const float EntryGap = 9f;
    private const float EntryIndent = 12f;
    private const float TitleLineHeight = 15f;
    private const float BodyLineHeight = 14f;
    private const float ScrollStepPx = 18f;
    private const int MaxBodyLines = 3;

    private const int HeaderTitleFont = 18;
    private const int HeaderVersionFont = 13;
    private const int HeaderSubtitleFont = 10;
    private const int EntryTitleFont = 12;
    private const int EntryBodyFont = 11;
    private const int HintsFont = 11;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);
    private static readonly Color ScrollTrackColor = new(0f, 0.9f, 0.9f, 0.18f);
    private static readonly Color ScrollThumbColor = new(0.49f, 0.99f, 0f, 0.85f);

    private readonly List<TextLine> _lines = new();
    private readonly PointerGestureTracker _touch = new();
    private readonly DragScrollModel _dragScroll = new();
    private bool _open;
    private string _version = WhatsNewCatalog.DefaultVersion;
    private int _scrollPx;
    private int _maxScrollPx;
    private bool _closeHover;
    private bool _thumbDragging;
    private int _thumbDragStartScroll;
    private float _thumbDragStartY;

    private readonly record struct TextLine(string Text, float Baseline, Color Color, int FontSize, float Indent);

    /// <summary>
    /// Открыта ли панель логически (сразу после <c>Open</c>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Версия сборки, показываемая в заголовке (нормализуется при отрисовке).</summary>
    public string Version
    {
        get => _version;
        set => _version = WhatsNewCatalog.NormalizeVersion(value);
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () =>
        {
            if (_closeHover)
            {
                _closeHover = false;
                QueueRedraw();
            }
        };
    }

    /// <summary>Открывает панель, сбрасывает прокрутку и запускает портальный переход.</summary>
    public void Open()
    {
        _open = true;
        _scrollPx = 0;
        _closeHover = false;
        _thumbDragging = false;
        _touch.Reset();
        _dragScroll.Reset();
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            QueueRedraw();
        });
    }

    /// <summary>Закрывает панель с портальным переходом; сигнал <see cref="CloseRequested"/> не эмитится.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        _thumbDragging = false;
        _touch.Reset();
        _dragScroll.Reset();
        UiPortalTransition.ReleaseFocusInside(this);
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            QueueRedraw();
        });
    }

    /// <summary>
    /// Прокручивает список на заданное число шагов (отрицательное — вверх, положительное — вниз).
    /// </summary>
    /// <param name="steps">Число шагов прокрутки (один шаг — строка).</param>
    public void ScrollBy(int steps)
    {
        if (steps == 0)
        {
            return;
        }

        int next = PointerScrollModel.Clamp(_scrollPx + (steps * (int)ScrollStepPx), _maxScrollPx);
        if (next == _scrollPx)
        {
            return;
        }

        _scrollPx = next;
        QueueRedraw();
    }

    /// <summary>Текущее смещение прокрутки в пикселях (0 — верх списка).</summary>
    public int ScrollOffset => _scrollPx;

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open || !Visible)
        {
            _touch.Reset();
            _dragScroll.Reset();
            _thumbDragging = false;
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            EmitSignal(SignalName.CloseRequested);
            return;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            HandleTouch(@event);
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion && _thumbDragging)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, motion.Position);
            DragThumbTo(local.Y);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.ButtonIndex == MouseButton.Left)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, mouseButton.Position);
            if (mouseButton.Pressed && _maxScrollPx > 0 && IsOnScrollBarZone(local, touch: false))
            {
                if (IsOnScrollBarThumb(local, touch: false))
                {
                    _thumbDragging = true;
                    _thumbDragStartScroll = _scrollPx;
                    _thumbDragStartY = local.Y;
                }
                else
                {
                    _scrollPx = ScrollForTrackClick(local.Y);
                    QueueRedraw();
                }

                GetViewport().SetInputAsHandled();
            }
            else if (!mouseButton.Pressed && _thumbDragging)
            {
                _thumbDragging = false;
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void HandleTouch(InputEvent @event)
    {
        Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        if (gesture is { } value)
        {
            switch (value.Kind)
            {
                case PointerGestureKind.Tap:
                    if (IsOnCloseButton(new Vector2(value.X, value.Y), touch: true))
                    {
                        EmitSignal(SignalName.CloseRequested);
                    }
                    else if (_maxScrollPx > 0 && IsOnScrollBarZone(new Vector2(value.X, value.Y), touch: true)
                        && !IsOnScrollBarThumb(new Vector2(value.X, value.Y), touch: true))
                    {
                        _scrollPx = ScrollForTrackClick(value.Y);
                        QueueRedraw();
                    }

                    break;

                case PointerGestureKind.LongPress:
                    EmitSignal(SignalName.CloseRequested);
                    break;

                case PointerGestureKind.DragBegin:
                    if (_maxScrollPx > 0 && IsOnScrollBarZone(new Vector2(value.X, value.Y), touch: true))
                    {
                        _thumbDragging = true;
                        _thumbDragStartScroll = _scrollPx;
                        _thumbDragStartY = value.Y;
                    }
                    else
                    {
                        _thumbDragging = false;
                        _dragScroll.Begin();
                    }

                    break;

                case PointerGestureKind.Drag:
                    if (_thumbDragging)
                    {
                        DragThumbTo(value.Y);
                    }
                    else if (_dragScroll.IsDragging)
                    {
                        int pixels = _dragScroll.Accumulate(-value.DeltaY, 1f);
                        if (pixels != 0)
                        {
                            _scrollPx = PointerScrollModel.Clamp(_scrollPx + pixels, _maxScrollPx);
                            QueueRedraw();
                        }
                    }

                    break;

                case PointerGestureKind.DragEnd:
                    _thumbDragging = false;
                    _dragScroll.End();
                    break;
            }
        }

        GetViewport().SetInputAsHandled();
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void DragThumbTo(float localY)
    {
        if (!_thumbDragging)
        {
            return;
        }

        float trackHeight = GetScrollTrackHeight();
        if (trackHeight <= 0f)
        {
            return;
        }

        int next = ScrollBarModel.ScrollForThumbDrag(
            _thumbDragStartScroll,
            localY - _thumbDragStartY,
            trackHeight,
            trackHeight,
            _maxScrollPx,
            ScrollBarMinThumb);
        if (next != _scrollPx)
        {
            _scrollPx = next;
            QueueRedraw();
        }
    }

    private int ScrollForTrackClick(float localY)
    {
        float trackHeight = GetScrollTrackHeight();
        float trackTop = GetPanelRect().Position.Y + ContentTopOffset;
        if (trackHeight <= 0f)
        {
            return _scrollPx;
        }

        return ScrollBarModel.ScrollForTrackClick(
            localY - trackTop,
            trackHeight,
            trackHeight,
            _maxScrollPx,
            ScrollBarMinThumb);
    }

    private float GetScrollTrackHeight()
    {
        Rect2 panel = GetPanelRect();
        return Math.Max(0f, panel.Position.Y + panel.Size.Y - FooterLineFromBottom - 6f - (panel.Position.Y + ContentTopOffset));
    }

    private bool IsOnScrollBarZone(Vector2 position, bool touch)
    {
        Rect2 panel = GetPanelRect();
        float trackTop = panel.Position.Y + ContentTopOffset;
        float trackHeight = GetScrollTrackHeight();
        float x = panel.Position.X + panel.Size.X - ScrollBarInset;
        float halfWidth = touch ? 18f : 6f;
        return position.X >= x - halfWidth && position.X <= x + Math.Max(ScrollBarWidth, halfWidth)
            && position.Y >= trackTop && position.Y <= trackTop + trackHeight;
    }

    private bool IsOnScrollBarThumb(Vector2 position, bool touch)
    {
        Rect2 panel = GetPanelRect();
        float trackTop = panel.Position.Y + ContentTopOffset;
        float trackHeight = GetScrollTrackHeight();
        ScrollBarMetrics metrics = ScrollBarModel.Compute(trackHeight, trackHeight, _maxScrollPx, ScrollBarMinThumb, _scrollPx);
        float x = panel.Position.X + panel.Size.X - ScrollBarInset;
        var thumb = new Rect2(x, trackTop + metrics.ThumbOffset, ScrollBarWidth, metrics.ThumbSize);
        return touch ? thumb.ExpandToTouch().HasPoint(position) : thumb.Grow(4f).HasPoint(position);
    }

    private bool IsOnCloseButton(Vector2 position, bool touch)
    {
        Rect2 rect = GetCloseButtonRect(GetPanelRect());
        return touch ? rect.ExpandToTouch().HasPoint(position) : rect.Grow(4f).HasPoint(position);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        // «×» и полоса прокрутки (тянуть бегунок или кликнуть по треку) — остальное текст.
        return IsOnCloseButton(localPosition, touch: false)
            || (_maxScrollPx > 0 && IsOnScrollBarZone(localPosition, touch: false));
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || !Visible || PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            bool hover = IsOnCloseButton(motion.Position, touch: false);
            if (hover != _closeHover)
            {
                _closeHover = hover;
                QueueRedraw();
            }

            return;
        }

        if (@event is not InputEventMouseButton mouse || !mouse.Pressed)
        {
            return;
        }

        if (mouse.ButtonIndex == MouseButton.WheelUp)
        {
            ScrollBy(-1);
            AcceptEvent();
            return;
        }

        if (mouse.ButtonIndex == MouseButton.WheelDown)
        {
            ScrollBy(1);
            AcceptEvent();
            return;
        }

        bool onCloseButton = mouse.ButtonIndex == MouseButton.Left
            && IsOnCloseButton(mouse.Position, touch: false);
        if (onCloseButton || mouse.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            EmitSignal(SignalName.CloseRequested);
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, viewport), BackdropColor);
        Rect2 panel = GetPanelRect();
        if (panel.Size.X < 1f || panel.Size.Y < 1f)
        {
            return;
        }

        DrawRect(panel, PanelBackground);
        DrawRect(panel, PsxMenuTheme.Green, false, BorderWidth);
        DrawRect(
            new Rect2(
                panel.Position.X + InnerBorderInset,
                panel.Position.Y + InnerBorderInset,
                panel.Size.X - (InnerBorderInset * 2f),
                panel.Size.Y - (InnerBorderInset * 2f)),
            InnerBorderColor,
            false,
            1f);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawHeader(font, panel);
        float contentTop = panel.Position.Y + ContentTopOffset;
        float footerLineY = panel.Position.Y + panel.Size.Y - FooterLineFromBottom;
        DrawLine(
            new Vector2(panel.Position.X + HeaderPaddingX, footerLineY),
            new Vector2(panel.Position.X + panel.Size.X - HeaderPaddingX, footerLineY),
            FooterLineColor,
            1f);

        BuildLayout(font, panel);
        float contentBottom = footerLineY - 6f;
        float contentHeight = Math.Max(0f, contentBottom - contentTop);
        int maxScroll = Math.Max(0, (int)MathF.Ceiling(GetContentHeight() - contentHeight));
        _maxScrollPx = maxScroll;
        _scrollPx = Math.Clamp(_scrollPx, 0, _maxScrollPx);

        if (_lines.Count == 0)
        {
            DrawString(
                font,
                new Vector2(panel.Position.X + HeaderPaddingX, contentTop + 16f),
                "Пока пусто.",
                HorizontalAlignment.Left,
                -1f,
                EntryBodyFont,
                PsxMenuTheme.TextDim);
            DrawFooter(font, panel);
            return;
        }

        foreach (TextLine line in _lines)
        {
            float baseline = contentTop + line.Baseline - _scrollPx;
            if (baseline < contentTop + line.FontSize || baseline > contentBottom)
            {
                continue;
            }

            DrawString(
                font,
                new Vector2(panel.Position.X + HeaderPaddingX + line.Indent, baseline),
                line.Text,
                HorizontalAlignment.Left,
                -1f,
                line.FontSize,
                line.Color);
        }

        DrawScrollBar(panel, contentTop, contentBottom);
        DrawFooter(font, panel);
    }

    private void DrawHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 28f),
            "ЧТО НОВОГО",
            HorizontalAlignment.Left,
            -1f,
            HeaderTitleFont,
            PsxMenuTheme.Green);
        DrawString(
            font,
            new Vector2(right - 220f, panel.Position.Y + 26f),
            WhatsNewCatalog.VersionBadge(_version),
            HorizontalAlignment.Right,
            220f,
            HeaderVersionFont,
            PsxMenuTheme.Cyan);
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 45f),
            "Dark Space · последние изменения сборки · без спойлеров",
            HorizontalAlignment.Left,
            -1f,
            HeaderSubtitleFont,
            PsxMenuTheme.TextDim);
        DrawLine(
            new Vector2(left, panel.Position.Y + 52f),
            new Vector2(right, panel.Position.Y + 52f),
            HeaderLineColor,
            1f);
    }

    private void BuildLayout(Font font, Rect2 panel)
    {
        _lines.Clear();
        float width = Math.Max(1f, panel.Size.X - (HeaderPaddingX * 2f));
        float bodyWidth = Math.Max(1f, width - EntryIndent - (ScrollBarInset * 2f));
        float y = 0f;
        IReadOnlyList<WhatsNewEntry> entries = WhatsNewCatalog.Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            WhatsNewEntry entry = entries[i];
            y += TitleLineHeight;
            _lines.Add(new TextLine(
                "▸ " + RunUiFormat.FitSingleLine(font, entry.Title, width - 2f, EntryTitleFont),
                y,
                Yellow,
                EntryTitleFont,
                0f));

            List<string> bodyLines = WrapLines(font, entry.Summary, bodyWidth, EntryBodyFont, MaxBodyLines);
            for (int line = 0; line < bodyLines.Count; line++)
            {
                y += BodyLineHeight;
                _lines.Add(new TextLine(
                    RunUiFormat.FitSingleLine(font, bodyLines[line], bodyWidth, EntryBodyFont),
                    y,
                    PsxMenuTheme.TextMain,
                    EntryBodyFont,
                    EntryIndent));
            }

            if (i < entries.Count - 1)
            {
                y += EntryGap;
            }
        }
    }

    private float GetContentHeight() => _lines.Count == 0 ? 0f : _lines[^1].Baseline + 4f;

    private void DrawScrollBar(Rect2 panel, float contentTop, float contentBottom)
    {
        if (_maxScrollPx <= 0)
        {
            return;
        }

        float height = Math.Max(1f, contentBottom - contentTop);
        float x = panel.Position.X + panel.Size.X - ScrollBarInset;
        DrawRect(new Rect2(x, contentTop, ScrollBarWidth, height), ScrollTrackColor);
        ScrollBarMetrics metrics = ScrollBarModel.Compute(height, height, _maxScrollPx, ScrollBarMinThumb, _scrollPx);
        Color thumbColor = _thumbDragging ? PsxMenuTheme.Green : ScrollThumbColor;
        DrawRect(new Rect2(x, contentTop + metrics.ThumbOffset, ScrollBarWidth, metrics.ThumbSize), thumbColor);
        if (_thumbDragging)
        {
            DrawRect(new Rect2(x - 2f, contentTop + metrics.ThumbOffset, ScrollBarWidth + 4f, metrics.ThumbSize), PsxMenuTheme.Green, false, 1f);
        }
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + panel.Size.Y - 12f),
            BuildHint(),
            HorizontalAlignment.Left,
            -1f,
            HintsFont,
            PsxMenuTheme.TextDim);

        Rect2 closeButton = GetCloseButtonRect(panel);
        DrawRect(closeButton, _closeHover ? PsxMenuTheme.HoverBg : ButtonBackground);
        DrawRect(closeButton, _closeHover ? PsxMenuTheme.Green : PsxMenuTheme.Cyan, false, _closeHover ? 2f : 1f);
        DrawString(
            font,
            new Vector2(closeButton.Position.X, closeButton.Position.Y + 14f),
            "ЗАКРЫТЬ",
            HorizontalAlignment.Center,
            closeButton.Size.X,
            HintsFont,
            _closeHover ? PsxMenuTheme.Green : PsxMenuTheme.Cyan);
    }

    private string BuildHint()
    {
        if (_maxScrollPx <= 0)
        {
            return Controls.Format("мышь: кнопка ЗАКРЫТЬ / ПКМ · {back} — назад");
        }

        bool gamepad = PromptFormatter.IsGamepad(Controls.HintDevice);
        string template = gamepad
            ? "{pad_v} — прокрутка · {tab_prev}/{tab_next} — страница · {back} — назад"
            : "{up}/{down} — прокрутка · колесо/бегунок/перетаскивание · {page_up}/{page_down} — страница · {back} — назад";
        return Controls.Format(template);
    }

    private Rect2 GetPanelRect()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        return new Rect2(
            PanelMargin,
            PanelMargin,
            Math.Max(0f, size.X - (PanelMargin * 2f)),
            Math.Max(0f, size.Y - (PanelMargin * 2f)));
    }

    private static Rect2 GetCloseButtonRect(Rect2 panel)
        => new(
            panel.Position.X + panel.Size.X - CloseButtonWidth - CloseButtonRightGap,
            panel.Position.Y + panel.Size.Y - CloseButtonHeight - CloseButtonBottomGap,
            CloseButtonWidth,
            CloseButtonHeight);

    private static List<string> WrapLines(Font font, string text, float maxWidth, int fontSize, int maxLines)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0f || maxLines <= 0)
        {
            return lines;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
                if (lines.Count >= maxLines)
                {
                    return lines;
                }
            }

            current = word;
        }

        if (current.Length > 0 && lines.Count < maxLines)
        {
            lines.Add(current);
        }

        return lines;
    }
}
