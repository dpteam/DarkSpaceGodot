using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Social.DrawingBoard;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Модальная панель стенной доски буфета «Усталый штурман»: сетка 48×32, палитра из 15 цветов,
/// ластик, отмена и очистка, вердикт NPC-критика и галерея прежних рисунков.
/// </summary>
/// <remarks>
/// <para>
/// Панель рисуется кодом в PS1-стиле 640×480 без ассетов. Локальный слой
/// <see cref="DrawingBoardHost"/> — единственный источник клеток для отрисовки: в одиночной игре он
/// авторитетен, в сети он рисует оптимистично и принимает хост-снимки через
/// <see cref="NetSession.DrawingBoardStateReceived"/>. Сама панель не меняет мир: рисунок живёт
/// только на стене буфета и не пишется в снимок симуляции.
/// </para>
/// <para>
/// Управление: ЛКМ/тап — рисовать, ПКМ — стирать, <c>1–9</c> — цвет, <c>E</c> — ластик,
/// <c>Tab</c> — следующий цвет, <c>U</c> — отмена, <c>C</c> — очистить, <c>Esc</c> — закрыть.
/// Геймпад: крестовина/стик двигают курсор, <c>Confirm</c> ставит точку, <c>TabPrev/TabNext</c>
/// меняют цвет, <c>Back/Pause</c> закрывают.
/// </para>
/// </remarks>
public partial class DrawingBoardPanel : Control, IUiHandTarget
{
    private const float DesignWidth = 640f;
    private const float DesignHeight = 480f;
    private const float PanelX = 18f;
    private const float PanelY = 26f;
    private const float PanelW = 604f;
    private const float PanelH = 430f;
    private const float GridX = 30f;
    private const float GridY = 78f;
    private const int CellSize = 8;
    private const float PaletteX = 426f;
    private const float PaletteY = 78f;
    private const float SwatchSize = 26f;
    private const float SwatchGap = 4f;
    private const int PaletteColumns = 3;
    private const float ButtonWidth = 86f;
    private const float ButtonHeight = 22f;

    private const int TitleFont = 14;
    private const int InfoFont = 10;
    private const int LineFont = 11;
    private const int SmallFont = 9;

    private const float HeaderBaseline = 22f;
    private const float DividerY = 32f;
    private const float FooterTop = 340f;
    private const float FooterStep = 16f;

    private readonly DrawingBoardHost _board = new();
    private readonly DrawingBoardGallery _gallery = new();
    private readonly List<DrawingBoardPoint> _pending = new();
    private readonly Rect2[] _swatchRects = new Rect2[DrawingBoardPalette.ColorCount];
    private Rect2 _gridRect;
    private Rect2 _eraserRect;
    private Rect2 _undoRect;
    private Rect2 _clearRect;
    private Rect2 _closeRect;

    private ulong _worldSeed;
    private string _stationName = string.Empty;
    private string _npcId = DrawingBoardCritic.BartenderId;
    private DrawingBoardSnapshot _snapshot;
    private DrawingBoardReview? _review;
    private DrawingBoardReview? _patronReview;
    private int _ink = 1;
    private int _cursorX;
    private int _cursorY;
    private bool _eraser;
    private bool _drawing;
    private int _strokeInk = 1;
    private bool _isOpen;
    private ulong _openedFrame;

    // Клавиатура приходит двумя путями: сырые клавиши в _Input и действия Controls (опрос в _Process).
    // SetInputAsHandled не отключает опрос, поэтому без флага одно нажатие E сразу включало ластик и
    // ставило точку (UiInteract), а стрелки двигали курсор на две клетки.
    private bool _rawKeyHandledFrame;
    private string _status = string.Empty;
    private NetSession? _net;
    private bool _netWired;
    private bool _networked;

    /// <summary>Создаёт панель доски (скрыта до <see cref="Open"/>).</summary>
    public DrawingBoardPanel()
    {
        _snapshot = _board.Snapshot();
        _cursorX = _snapshot.Width / 2;
        _cursorY = _snapshot.Height / 2;
    }

    /// <summary>Панель открыта и перехватывает ввод.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущий снимок рисунка (для стены буфета и отчётов).</summary>
    public DrawingBoardSnapshot Snapshot => _snapshot;

    /// <summary>Последний вердикт критика по текущему рисунку (может быть <see langword="null"/>).</summary>
    public DrawingBoardReview? Review => _review;

    /// <summary>Галерея прежних рисунков стены (в памяти сессии).</summary>
    public DrawingBoardGallery Gallery => _gallery;

    /// <summary>Панель работает через сеть (хост-авторитетная доска комнаты).</summary>
    public bool IsNetworked => _networked;

    /// <summary>Панель закрыта (контроллер возвращает управление хабу).</summary>
    public event Action? Closed;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
        LayoutRects();
    }

    /// <summary>
    /// Открывает панель: пустой/текущий холст, палитра «Мел», запрос снимка у хоста (если есть сеть).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной (входит в сид вердикта критика).</param>
    /// <param name="stationName">Название станции для заголовка.</param>
    /// <param name="npcId">Id NPC-критика (<c>bartender</c> по умолчанию).</param>
    public void Open(ulong worldSeed, string? stationName = null, string npcId = DrawingBoardCritic.BartenderId)
    {
        _worldSeed = worldSeed;
        _stationName = string.IsNullOrWhiteSpace(stationName) ? "станция" : stationName.Trim();
        _npcId = string.IsNullOrWhiteSpace(npcId) ? DrawingBoardCritic.BartenderId : npcId.Trim().ToLowerInvariant();
        _ink = 1;
        _eraser = false;
        _drawing = false;
        _pending.Clear();
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        _rawKeyHandledFrame = false;
        _status = string.Empty;
        LayoutRects();
        AttachNetwork();
        Refresh();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает панель и отписывается от сети (повторный вызов безопасен).</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        _drawing = false;
        _pending.Clear();
        DetachNetwork();
        Visible = false;
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>Выбирает цвет палитры (1..15) и выключает ластик.</summary>
    /// <param name="index">Индекс палитры 1..15.</param>
    public void SelectInk(int index)
    {
        if (!DrawingBoardPalette.IsInk(index))
        {
            return;
        }

        _ink = index;
        _eraser = false;
        QueueRedraw();
    }

    /// <summary>Переключает режим ластика.</summary>
    public void ToggleEraser()
    {
        _eraser = !_eraser;
        _status = _eraser ? "ЛАСТИК: стираем" : "КИСТЬ: " + DrawingBoardPalette.NameOf(_ink);
        QueueRedraw();
    }

    /// <summary>Отменяет последний мазок (хост-авторитетно в сети, локально без сети).</summary>
    public void Undo()
    {
        if (!_isOpen)
        {
            return;
        }

        _eraser = false;
        Commit(DrawingBoardAction.UndoLast());
        PlayCue(UiCue.Back, -4f);
    }

    /// <summary>Очищает доску; прежний непустой рисунок уходит в галерею стены.</summary>
    public void ClearBoard()
    {
        if (!_isOpen)
        {
            return;
        }

        ArchiveCurrent();
        Commit(DrawingBoardAction.ClearBoard());
        PlayCue(UiCue.Confirm, -4f);
    }

    /// <summary>Ставит точку в позиции курсора (геймпад/клавиатура).</summary>
    public void StampCursor()
    {
        if (!_isOpen)
        {
            return;
        }

        BeginStroke(_cursorX, _cursorY);
        FinishStroke();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            return;
        }

        HandleGamepad();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventScreenTouch touch)
        {
            HandleTouchPress(touch.Pressed, touch.Position);
            ConsumeInput();
            return;
        }

        if (@event is InputEventScreenDrag drag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, drag.Position);
            ContinueStroke(local);
            ConsumeInput();
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseButton button)
        {
            HandleMouseButton(button);
            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, motion.Position);
            if (TryCellAt(local, out int gx, out int gy) && (gx != _cursorX || gy != _cursorY))
            {
                _cursorX = gx;
                _cursorY = gy;
                QueueRedraw();
            }

            ContinueStroke(local);
            ConsumeInput();
            return;
        }

        if (@event is InputEventKey key)
        {
            if (key.Pressed && !key.Echo)
            {
                _rawKeyHandledFrame = true;
                HandleKey(key.Keycode);
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    /// <summary>Проверяет, нужно ли показать «руку» над палитрой/кнопками/холстом.</summary>
    /// <param name="localPosition">Позиция указателя в локальных координатах панели.</param>
    /// <returns><see langword="true"/> над кликабельным элементом.</returns>
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible)
        {
            return false;
        }

        Vector2 position = PointerGestureTracker.ToLocal(this, localPosition);
        if (_gridRect.HasPoint(position) || _eraserRect.HasPoint(position) || _undoRect.HasPoint(position)
            || _clearRect.HasPoint(position) || _closeRect.HasPoint(position))
        {
            return true;
        }

        for (int i = 0; i < _swatchRects.Length; i++)
        {
            if (_swatchRects[i].HasPoint(position))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        DrawRect(new Rect2(Vector2.Zero, size), StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, StationHubUiTheme.Cyan, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            StationHubUiTheme.WithAlpha(StationHubUiTheme.Orange, 0.30f),
            false,
            1f);

        DrawHeader(font);
        DrawCanvas(font);
        DrawPalette(font);
        DrawFooter(font);
    }

    // ------------------------------------------------------------------ Отрисовка

    private void DrawHeader(Font font)
    {
        string title = "СТЕНА ЭКИПАЖА · " + _stationName.ToUpperInvariant();
        DrawString(
            font,
            new Vector2(PanelX + 14f, PanelY + HeaderBaseline),
            StationHubUiTheme.FitSingleLine(font, title, 330f, TitleFont),
            HorizontalAlignment.Left,
            330f,
            TitleFont,
            StationHubUiTheme.Cyan);

        string revision = "РЕВ. " + _snapshot.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + (_networked ? " · ЭКИПАЖ" : " · ОДИН");
        DrawString(
            font,
            new Vector2(PanelX + PanelW - 14f - 220f, PanelY + HeaderBaseline),
            revision,
            HorizontalAlignment.Right,
            220f,
            InfoFont,
            _networked ? StationHubUiTheme.Green : StationHubUiTheme.TextDim);

        DrawLine(
            new Vector2(PanelX + 10f, PanelY + DividerY),
            new Vector2(PanelX + PanelW - 10f, PanelY + DividerY),
            StationHubUiTheme.DimBorder,
            1f);
    }

    private void DrawCanvas(Font font)
    {
        DrawRect(_gridRect, new Color(0.035f, 0.045f, 0.055f, 1f));

        int width = _snapshot.Width;
        int height = _snapshot.Height;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = _snapshot.CellAt(x, y);
                if (index == DrawingBoardPalette.EmptyIndex)
                {
                    continue;
                }

                DrawRect(CellRect(x, y), InkColor(index));
            }
        }

        // Незавершённый мазок виден сразу (оптимистичный слой до ответа хоста).
        if (_drawing && _pending.Count > 0)
        {
            Color color = InkColor(_strokeInk);
            if (_pending.Count == 1)
            {
                DrawRect(CellRect(_pending[0].X, _pending[0].Y), color);
            }
            else
            {
                for (int i = 1; i < _pending.Count; i++)
                {
                    Vector2 from = CellCenter(_pending[i - 1]);
                    Vector2 to = CellCenter(_pending[i]);
                    DrawLine(from, to, color, CellSize);
                }
            }
        }

        DrawRect(_gridRect, StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.45f), false, 1f);

        // Курсор геймпада/мыши: рамка вокруг клетки.
        if (_cursorX >= 0 && _cursorY >= 0 && _cursorX < width && _cursorY < height)
        {
            Rect2 cursor = CellRect(_cursorX, _cursorY).Grow(1f);
            DrawRect(cursor, StationHubUiTheme.Yellow, false, 1f);
        }

        string inkLine = "КИСТЬ: " + (_eraser ? "ЛАСТИК" : DrawingBoardPalette.NameOf(_ink));
        DrawString(
            font,
            new Vector2(PaletteX, PaletteY + 160f),
            inkLine,
            HorizontalAlignment.Left,
            ButtonWidth,
            SmallFont,
            _eraser ? StationHubUiTheme.Orange : StationHubUiTheme.TextMain);
    }

    private void DrawPalette(Font font)
    {
        for (int i = 0; i < DrawingBoardPalette.ColorCount; i++)
        {
            int index = i + 1;
            Rect2 rect = _swatchRects[i];
            DrawRect(rect, InkColor(index));
            bool selected = !_eraser && _ink == index;
            DrawRect(
                rect,
                selected ? StationHubUiTheme.TextMain : StationHubUiTheme.WithAlpha(StationHubUiTheme.DimBorder, 0.9f),
                false,
                selected ? 2f : 1f);
        }

        DrawButton(font, _eraserRect, "ЛАСТИК", _eraser, StationHubUiTheme.Orange);
        DrawButton(font, _undoRect, "ОТМЕНА (U)", false, StationHubUiTheme.Cyan);
        DrawButton(font, _clearRect, "ОЧИСТИТЬ (C)", false, StationHubUiTheme.Red);
        DrawButton(font, _closeRect, "ЗАКРЫТЬ", false, StationHubUiTheme.TextDim);
    }

    private void DrawFooter(Font font)
    {
        float y = PanelY + FooterTop;
        float width = PanelW - 28f;

        string review = _review is null
            ? "ОЦЕНКА: ждём бармена…"
            : "ОЦЕНКА · " + _review.Summary;
        DrawString(
            font,
            new Vector2(PanelX + 14f, y),
            StationHubUiTheme.FitSingleLine(font, review, width, LineFont),
            HorizontalAlignment.Left,
            width,
            LineFont,
            ReviewColor());

        y += FooterStep;
        string comment = _review?.Comment ?? "Нарисуй что-нибудь — бармен скажет, что думает. Он всегда говорит.";
        DrawString(
            font,
            new Vector2(PanelX + 14f, y),
            StationHubUiTheme.FitSingleLine(font, "«" + comment + "»", width, InfoFont),
            HorizontalAlignment.Left,
            width,
            InfoFont,
            StationHubUiTheme.TextMain);

        y += FooterStep;
        string gallery = BuildGalleryLine();
        DrawString(
            font,
            new Vector2(PanelX + 14f, y),
            StationHubUiTheme.FitSingleLine(font, "ПАТРОН · " + (_patronReview?.Summary ?? "—"), width, SmallFont),
            HorizontalAlignment.Left,
            width,
            SmallFont,
            StationHubUiTheme.Orange);

        y += FooterStep;
        DrawString(
            font,
            new Vector2(PanelX + 14f, y),
            StationHubUiTheme.FitSingleLine(font, gallery, width, SmallFont),
            HorizontalAlignment.Left,
            width,
            SmallFont,
            StationHubUiTheme.TextDim);

        y += FooterStep;
        const string hints = "ЛКМ — рисовать · ПКМ — стирать · 1–9 — цвет · E — ластик · U — отмена · C — очистить · Esc — закрыть";
        DrawString(
            font,
            new Vector2(PanelX + 14f, y),
            StationHubUiTheme.FitSingleLine(font, hints, width, SmallFont),
            HorizontalAlignment.Left,
            width,
            SmallFont,
            StationHubUiTheme.TextDim);

        y += FooterStep;
        string status = _status.Length > 0
            ? _status
            : _networked ? "СЕТЬ: доска общая, хост авторитетен" : "ЛОКАЛЬНО: рисунок живёт на этой станции";
        DrawString(
            font,
            new Vector2(PanelX + 14f, y),
            StationHubUiTheme.FitSingleLine(font, status, width, SmallFont),
            HorizontalAlignment.Left,
            width,
            SmallFont,
            StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.9f));
    }

    private void DrawButton(Font font, Rect2 rect, string label, bool active, Color accent)
    {
        DrawRect(rect, active ? StationHubUiTheme.WithAlpha(accent, 0.30f) : StationHubUiTheme.ChoiceBg);
        DrawRect(rect, StationHubUiTheme.WithAlpha(accent, 0.85f), false, 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X + 6f, rect.Position.Y + 15f),
            StationHubUiTheme.FitSingleLine(font, label, rect.Size.X - 12f, SmallFont),
            HorizontalAlignment.Left,
            rect.Size.X - 12f,
            SmallFont,
            active ? accent : StationHubUiTheme.TextMain);
    }

    private Color ReviewColor()
    {
        if (_review is null)
        {
            return StationHubUiTheme.TextDim;
        }

        return _review.Score switch
        {
            >= 8 => StationHubUiTheme.Green,
            >= 5 => StationHubUiTheme.Cyan,
            >= 3 => StationHubUiTheme.Yellow,
            _ => StationHubUiTheme.Orange,
        };
    }

    private string BuildGalleryLine()
    {
        if (_gallery.Count == 0)
        {
            return "ГАЛЕРЕЯ: пусто. Стена ждёт первого шедевра.";
        }

        string latest = _gallery.Latest!.Caption + " · " + _gallery.Latest.Review.CriticName;
        return _gallery.Count == 1
            ? "ГАЛЕРЕЯ: " + latest
            : "ГАЛЕРЕЯ: " + latest + " · ещё " + (_gallery.Count - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static Color InkColor(int index)
    {
        if (!DrawingBoardPalette.TryGet(index, out DrawingBoardInk ink) || index == DrawingBoardPalette.EmptyIndex)
        {
            return new Color(0.08f, 0.10f, 0.12f);
        }

        return StationHubUiTheme.ToColor(ink.Rgb);
    }

    private Rect2 CellRect(int x, int y)
        => new(GridX + (x * CellSize), GridY + (y * CellSize), CellSize, CellSize);

    private Vector2 CellCenter(DrawingBoardPoint point)
        => new(GridX + (point.X * CellSize) + (CellSize * 0.5f), GridY + (point.Y * CellSize) + (CellSize * 0.5f));

    private void LayoutRects()
    {
        int width = _board.Board.Width;
        int height = _board.Board.Height;
        _gridRect = new Rect2(GridX, GridY, width * CellSize, height * CellSize);
        for (int i = 0; i < _swatchRects.Length; i++)
        {
            int column = i % PaletteColumns;
            int row = i / PaletteColumns;
            _swatchRects[i] = new Rect2(
                PaletteX + (column * (SwatchSize + SwatchGap)),
                PaletteY + (row * (SwatchSize + SwatchGap)),
                SwatchSize,
                SwatchSize);
        }

        float buttonsY = PaletteY + 168f;
        _eraserRect = new Rect2(PaletteX, buttonsY, ButtonWidth, ButtonHeight);
        _undoRect = new Rect2(PaletteX, buttonsY + 26f, ButtonWidth, ButtonHeight);
        _clearRect = new Rect2(PaletteX, buttonsY + 52f, ButtonWidth, ButtonHeight);
        _closeRect = new Rect2(PaletteX, buttonsY + 78f, ButtonWidth, ButtonHeight);
    }

    // ------------------------------------------------------------------ Ввод

    private void HandleMouseButton(InputEventMouseButton button)
    {
        Vector2 local = PointerGestureTracker.ToLocal(this, button.Position);
        if (button.ButtonIndex == MouseButton.Left && !button.Pressed)
        {
            FinishStroke();
            return;
        }

        if (button.ButtonIndex == MouseButton.Right && !button.Pressed)
        {
            FinishStroke();
            return;
        }

        if (!button.Pressed)
        {
            return;
        }

        if (button.ButtonIndex == MouseButton.Right && !_gridRect.HasPoint(local))
        {
            Close();
            return;
        }

        if (HandlePanelClick(local, button.ButtonIndex == MouseButton.Right))
        {
            return;
        }

        if (TryCellAt(local, out int gx, out int gy))
        {
            _eraser = button.ButtonIndex == MouseButton.Right;
            BeginStroke(gx, gy);
        }
    }

    private bool HandlePanelClick(Vector2 local, bool eraserButton)
    {
        if (_closeRect.HasPoint(local))
        {
            Close();
            return true;
        }

        if (_eraserRect.HasPoint(local))
        {
            ToggleEraser();
            return true;
        }

        if (_undoRect.HasPoint(local))
        {
            Undo();
            return true;
        }

        if (_clearRect.HasPoint(local))
        {
            ClearBoard();
            return true;
        }

        for (int i = 0; i < _swatchRects.Length; i++)
        {
            if (_swatchRects[i].HasPoint(local))
            {
                SelectInk(i + 1);
                PlayCue(UiCue.Click, -8f);
                return true;
            }
        }

        return eraserButton && !_gridRect.HasPoint(local);
    }

    private void HandleTouchPress(bool pressed, Vector2 screenPosition)
    {
        Vector2 local = PointerGestureTracker.ToLocal(this, screenPosition);
        if (!pressed)
        {
            FinishStroke();
            return;
        }

        if (HandlePanelClick(local, eraserButton: false))
        {
            return;
        }

        if (TryCellAt(local, out int gx, out int gy))
        {
            BeginStroke(gx, gy);
        }
    }

    private void HandleKey(Key key)
    {
        switch (key)
        {
            case Key.Escape:
                Close();
                return;
            case Key.U:
                Undo();
                return;
            case Key.C:
                ClearBoard();
                return;
            case Key.E:
                ToggleEraser();
                return;
            case Key.Tab:
                CycleInk(1);
                return;
            case Key.Key1:
            case Key.Key2:
            case Key.Key3:
            case Key.Key4:
            case Key.Key5:
            case Key.Key6:
            case Key.Key7:
            case Key.Key8:
            case Key.Key9:
                SelectInk((int)key - (int)Key.Key1 + 1);
                PlayCue(UiCue.Click, -8f);
                return;
        }

        int dx = 0;
        int dy = 0;
        switch (key)
        {
            case Key.Left:
            case Key.A:
                dx = -1;
                break;
            case Key.Right:
            case Key.D:
                dx = 1;
                break;
            case Key.Up:
            case Key.W:
                dy = -1;
                break;
            case Key.Down:
            case Key.S:
                dy = 1;
                break;
            case Key.Space:
            case Key.Enter:
            case Key.KpEnter:
                StampCursor();
                return;
        }

        if (dx != 0 || dy != 0)
        {
            MoveCursor(dx, dy);
        }
    }

    private void HandleGamepad()
    {
        if (_rawKeyHandledFrame)
        {
            // Клавиша уже обработана в _Input: Controls опрашивает InputMap независимо от
            // SetInputAsHandled, поэтому без этого выхода шаг/переключение применились бы дважды.
            _rawKeyHandledFrame = false;
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            Close();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiTabNext))
        {
            CycleInk(1);
        }
        else if (Controls.PressedOnce(InputAction.UiTabPrev))
        {
            CycleInk(-1);
        }

        if (Controls.RepeatPressed(InputAction.UiLeft))
        {
            MoveCursor(-1, 0);
        }
        else if (Controls.RepeatPressed(InputAction.UiRight))
        {
            MoveCursor(1, 0);
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveCursor(0, -1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveCursor(0, 1);
        }

        if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            StampCursor();
        }
    }

    private void MoveCursor(int dx, int dy)
    {
        int width = _board.Board.Width;
        int height = _board.Board.Height;
        _cursorX = Math.Clamp(_cursorX + dx, 0, width - 1);
        _cursorY = Math.Clamp(_cursorY + dy, 0, height - 1);
        QueueRedraw();
    }

    private void CycleInk(int delta)
    {
        int current = _eraser ? 0 : _ink;
        int next = current + delta;
        if (next < 1)
        {
            next = DrawingBoardPalette.ColorCount;
        }
        else if (next > DrawingBoardPalette.ColorCount)
        {
            next = 1;
        }

        SelectInk(next);
        PlayCue(UiCue.Click, -8f);
    }

    private bool TryCellAt(Vector2 local, out int x, out int y)
    {
        x = Mathf.FloorToInt((local.X - GridX) / CellSize);
        y = Mathf.FloorToInt((local.Y - GridY) / CellSize);
        return x >= 0 && y >= 0 && x < _board.Board.Width && y < _board.Board.Height;
    }

    // ------------------------------------------------------------------ Мазки и синхронизация

    private void BeginStroke(int x, int y)
    {
        _strokeInk = _eraser ? DrawingBoardPalette.EmptyIndex : _ink;
        _drawing = true;
        _pending.Clear();
        _pending.Add(new DrawingBoardPoint(x, y));
        _cursorX = x;
        _cursorY = y;
        QueueRedraw();
    }

    private void ContinueStroke(Vector2 local)
    {
        if (!_drawing || !TryCellAt(local, out int x, out int y))
        {
            return;
        }

        var point = new DrawingBoardPoint(x, y);
        if (_pending.Count > 0 && _pending[^1] == point)
        {
            return;
        }

        if (_pending.Count >= DrawingBoard.MaxPointsPerStroke)
        {
            // Длинный жест: отправляем накопленное, чтобы не потерять линию.
            DrawingBoardPoint last = _pending[^1];
            FinishStroke();
            BeginStroke(last.X, last.Y);
        }

        _pending.Add(point);
        _cursorX = x;
        _cursorY = y;
        QueueRedraw();
    }

    private void FinishStroke()
    {
        if (!_drawing)
        {
            return;
        }

        _drawing = false;
        if (_pending.Count == 0)
        {
            QueueRedraw();
            return;
        }

        var points = new DrawingBoardPoint[_pending.Count];
        _pending.CopyTo(points);
        _pending.Clear();
        Commit(DrawingBoardAction.Paint(new DrawingStroke(_strokeInk, points)));
    }

    private void Commit(DrawingBoardAction action)
    {
        string wire = DrawingBoardActionCodec.Encode(action);
        if (_networked && _net is not null)
        {
            if (!_net.SubmitDrawingBoardAction(wire, _board.Revision))
            {
                SetStatus("ХОСТ НЕ ПРИНЯЛ ДЕЙСТВИЕ: слишком часто или старая версия игры. Попробуй ещё раз.");
                return;
            }

            _board.ApplyLocal(action, _net.LocalPlayerId);
            Refresh();
            return;
        }

        _board.ApplyLocal(action, 1);
        Refresh();
    }

    private void AttachNetwork()
    {
        _net = NetSession.Instance;
        _networked = _net is { IsActive: true, IsGameStarted: true };
        if (!_networked || _net is null)
        {
            _net = null;
            _networked = false;
            return;
        }

        if (!_netWired)
        {
            _net.DrawingBoardStateReceived += OnNetworkSnapshot;
            _netWired = true;
        }

        // Панель могла открыться позже широковещательного снимка — просим актуальный.
        _net.RequestDrawingBoardSnapshot();
    }

    private void DetachNetwork()
    {
        if (_net is not null && _netWired)
        {
            _net.DrawingBoardStateReceived -= OnNetworkSnapshot;
        }

        _netWired = false;
    }

    private void OnNetworkSnapshot(DrawingBoardStateMessage message)
    {
        if (!_isOpen || !_networked || message.State is null)
        {
            return;
        }

        if (!_board.TryAdoptAuthority(message.State, out string? error))
        {
            if (error is "snapshot_stale")
            {
                return;
            }

            SetStatus("СНИМОК ДОСКИ ПРОПУЩЕН: " + error);
            return;
        }

        Refresh();
    }

    private void Refresh()
    {
        _snapshot = _board.Snapshot();
        _review = DrawingBoardCritic.Review(_snapshot, _worldSeed, _npcId);
        // Второй оценщик — пассажир с чемоданом: у него свой характер и своя реплика.
        _patronReview = DrawingBoardCritic.Review(_snapshot, _worldSeed, "passenger");
        QueueRedraw();
    }

    private void ArchiveCurrent()
    {
        if (_snapshot.IsEmpty)
        {
            return;
        }

        DrawingBoardReview review = _review ?? DrawingBoardCritic.Review(_snapshot, _worldSeed, _npcId);
        _gallery.Add(_snapshot, review);
    }

    private void SetStatus(string text)
    {
        _status = text ?? string.Empty;
        QueueRedraw();
    }

    private void PlayCue(UiCue cue, float volumeOffsetDb = 0f)
    {
        try
        {
            AudioDirector.PlayUi(cue, volumeOffsetDb);
        }
        catch (Exception)
        {
            // Звук UI не должен ломать рисование (например, до инициализации AudioDirector).
        }
    }

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }
}