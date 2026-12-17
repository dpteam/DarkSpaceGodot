using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Ranks;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Автономная PS1-панель «Знаки отличия и ранги» (640×480): ранг 1…10 с полосой баллов,
/// вкладки разделов, сетка или список знаков с глифами и пипсами степеней (0…5) и подробная
/// карточка выбранного знака с критерием, прогрессом, пререквизитом и косметическим титулом.
/// </summary>
/// <remarks>
/// <para>
/// Панель ничего не меняет в мире: она рисует готовый снимок <see cref="RankBadgesUiModel"/>
/// (или строит его из <see cref="RankService"/>), а подтверждение на открытом знаке лишь
/// поднимает <see cref="TitleRequested"/> с идентификатором титула. Хост (профиль/пауза/доска
/// почёта) сам решает, надеть ли титул через <see cref="RankService.SetActiveTitle"/>.
/// Панель не добавлена в сцены и не подключена к игре (Phase 1, standalone).
/// </para>
/// <para>
/// Управление: <c>W/A/S/D</c> или стрелки/D-pad — выбор карточки (в сетке 4 колонки),
/// <c>Tab</c>/<c>Shift+Tab</c> или LB/RB — раздел, <c>PgUp</c>/<c>PgDn</c> или LT/RT — сетка/список,
/// <c>Enter/Space/A</c> — надеть титул открытого знака, <c>Esc/B/ПКМ</c> — закрыть.
/// Мышь: наведение выбирает карточку, клик выбирает/подтверждает, колесо листает,
/// клик по вкладке переключает раздел, клик по кнопке вида меняет сетку/список.
/// Ассеты и сцены не используются: всё рисуется примитивами и системным шрифтом.
/// </para>
/// </remarks>
public partial class RankBadgesPanel : Control, IUiHandTarget
{
    private const float PanelMarginX = 12f;
    private const float PanelMarginY = 10f;
    private const float InnerInset = 12f;
    private const float HeaderBaseline = 20f;
    private const float SubBaseline = 36f;
    private const float RankBarOffsetY = 42f;
    private const float RankBarHeight = 7f;
    private const float RankProgressOffsetY = 58f;
    private const float TabsTop = 64f;
    private const float TabsHeight = 17f;
    private const float ContentTop = 89f;
    private const float FooterReserve = 24f;
    private const float DetailWidth = 182f;
    private const float ColumnGap = 8f;
    private const float GridGap = 6f;
    private const float ListGap = 4f;
    private const float PageHintHeight = 14f;
    private const int GridColumns = 4;
    private const int GridRows = 3;
    private const int ListRows = 6;
    private const int GridPerPage = GridColumns * GridRows;
    private const int ListPerPage = ListRows;
    private const int TitleFont = 15;
    private const int HeaderFont = 11;
    private const int RowFont = 9;
    private const int SmallFont = 8;
    private const int CardGlyphFont = 20;
    private const int DetailGlyphFont = 34;
    private const int DetailNameFont = 11;
    private const int DetailBodyFont = 8;
    private const int MaxTabsAreaWidth = 462;
    private const float ViewButtonWidth = 58f;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.74f);
    private static readonly Color PanelBackground = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color CardBackground = new(0.02f, 0.03f, 0.05f, 0.92f);
    private static readonly Color CardSelected = new(0.08f, 0.16f, 0.11f, 0.96f);
    private static readonly Color DetailBackground = new(0.016f, 0.024f, 0.044f, 0.96f);
    private static readonly Color Gold = new(1f, 0.82f, 0.28f);
    private static readonly Color[] Accents =
    {
        new(0.55f, 0.82f, 1f),
        new(0.70f, 0.53f, 1f),
        new(1f, 0.66f, 0.32f),
        new(0.42f, 0.95f, 0.68f),
    };

    private readonly List<RankBadgeCardUi> _cards = new();
    private readonly List<RankBadgeCategory?> _tabs = new();
    private RankBadgesUiModel? _model;
    private int _tabIndex;
    private int _selected;
    private int _hoveredCard = -1;
    private int _hoveredTab = -1;
    private bool _hoveredView;
    private bool _gridView = true;

    /// <summary>Панель открыта (логически; <c>Visible</c> может меняться владельцем).</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Снимок для отрисовки; задаётся хостом или через <see cref="Open(RankService)"/>.</summary>
    public RankBadgesUiModel? Model
    {
        get => _model;
        set
        {
            _model = value;
            _tabIndex = 0;
            _selected = 0;
            _hoveredCard = -1;
            _hoveredTab = -1;
            _hoveredView = false;
            RebuildTabs();
            ApplyFilter();
            QueueRedraw();
        }
    }

    /// <summary>Выбран режим сетки (иначе — список).</summary>
    public bool IsGridView => _gridView;

    /// <summary>Индекс выбранной карточки в текущем разделе.</summary>
    public int SelectedIndex => _selected;

    /// <summary>Индекс выбранной вкладки раздела (0 — «Все»).</summary>
    public int SelectedTab => _tabIndex;

    /// <summary>Игрок запросил надеть косметический титул знака (идентификатор награды).</summary>
    public event Action<string>? TitleRequested;

    /// <summary>Игрок закрыл панель (Esc/B/ПКМ/повторный вызов).</summary>
    public event Action? CloseRequested;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        Theme = PsxMenuTheme.Create();
        Visible = false;
        SetProcess(true);
    }

    /// <summary>Строит снимок по сервису и открывает панель.</summary>
    /// <param name="service">Сервис знаков отличия и рангов.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="service"/> равен <see langword="null"/>.</exception>
    public void Open(RankService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        Open(RankBadgesUiModel.From(service));
    }

    /// <summary>Открывает панель с готовым снимком.</summary>
    /// <param name="model">Снимок экрана знаков и рангов.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public void Open(RankBadgesUiModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        Open();
    }

    /// <summary>Открывает панель с уже заданной моделью (или пустым состоянием).</summary>
    public void Open()
    {
        IsOpen = true;
        _hoveredCard = -1;
        _hoveredTab = -1;
        _hoveredView = false;
        RebuildTabs();
        ApplyFilter();
        AudioDirector.PlayUi(UiCue.PanelOpen);
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает панель.</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия.</param>
    public void Close(bool playSound = true)
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        Visible = false;
        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose);
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!IsOpen || !Visible)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            CloseRequested?.Invoke();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiTabPrev))
        {
            ChangeTab(-1);
        }
        else if (Controls.PressedOnce(InputAction.UiTabNext))
        {
            ChangeTab(1);
        }
        else if (Controls.PressedOnce(InputAction.UiPageUp) || Controls.PressedOnce(InputAction.UiPageDown))
        {
            ToggleView();
        }
        else if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveSelection(_gridView ? -GridColumns : -1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveSelection(_gridView ? GridColumns : 1);
        }
        else if (Controls.RepeatPressed(InputAction.UiLeft))
        {
            if (_gridView)
            {
                MoveSelection(-1);
            }
            else
            {
                ChangeTab(-1);
            }
        }
        else if (Controls.RepeatPressed(InputAction.UiRight))
        {
            if (_gridView)
            {
                MoveSelection(1);
            }
            else
            {
                ChangeTab(1);
            }
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            ActivateSelected();
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!IsOpen || !Visible)
        {
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
                if (motion.Relative.LengthSquared() < 0.01f)
                {
                    return;
                }

                UpdateHover(motion.Position, selectCard: true);
                break;

            case InputEventMouseButton button:
                if (!button.Pressed)
                {
                    return;
                }

                if (button.ButtonIndex == MouseButton.Right)
                {
                    MarkInputHandled();
                    CloseRequested?.Invoke();
                    return;
                }

                if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    MarkInputHandled();
                    MoveSelection(-(_gridView ? GridColumns : 1));
                    return;
                }

                if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    MarkInputHandled();
                    MoveSelection(_gridView ? GridColumns : 1);
                    return;
                }

                if (button.ButtonIndex != MouseButton.Left)
                {
                    return;
                }

                MarkInputHandled();
                int tab = HitTestTab(button.Position);
                if (tab >= 0)
                {
                    SelectTab(tab);
                    return;
                }

                if (HitTestViewButton(button.Position))
                {
                    ToggleView();
                    return;
                }

                int card = HitTestCard(button.Position);
                if (card >= 0)
                {
                    if (card == _selected)
                    {
                        ActivateSelected();
                    }
                    else
                    {
                        _selected = card;
                        AudioDirector.PlayUi(UiCue.Hover, -6f);
                        QueueRedraw();
                    }
                }

                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = GetViewportSize();
        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        Rect2 panel = GetPanelRect(size);
        DrawRect(panel, PanelBackground);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(4f, 4f), panel.Size - new Vector2(8f, 8f)),
            RunUiFormat.DimBorder,
            false,
            1f);

        float innerX = panel.Position.X + InnerInset;
        float innerWidth = panel.Size.X - (InnerInset * 2f);
        if (_model is null)
        {
            DrawString(
                font,
                new Vector2(innerX, panel.Position.Y + HeaderBaseline),
                "ЗНАКИ ОТЛИЧИЯ И РАНГИ",
                HorizontalAlignment.Left,
                -1f,
                TitleFont,
                RunUiFormat.Green);
            DrawString(
                font,
                new Vector2(innerX, panel.Position.Y + ContentTop + 14f),
                "Нет данных о знаках отличия.",
                HorizontalAlignment.Left,
                -1f,
                HeaderFont,
                RunUiFormat.TextDim);
            DrawFooter(font, panel);
            return;
        }

        DrawHeader(font, panel, innerX, innerWidth);
        DrawTabs(font, panel, innerX, innerWidth);

        float contentTop = panel.Position.Y + ContentTop;
        float contentHeight = panel.Size.Y - ContentTop - FooterReserve;
        float leftWidth = innerWidth - DetailWidth - ColumnGap;
        DrawContent(font, innerX, contentTop, leftWidth, contentHeight);
        DrawDetail(font, innerX + leftWidth + ColumnGap, contentTop, DetailWidth, contentHeight);
        DrawFooter(font, panel);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!IsOpen || !Visible)
        {
            return false;
        }

        return HitTestCard(localPosition) >= 0
            || HitTestTab(localPosition) >= 0
            || HitTestViewButton(localPosition);
    }

    private void DrawHeader(Font font, Rect2 panel, float innerX, float innerWidth)
    {
        float y = panel.Position.Y;
        DrawString(font, new Vector2(innerX, y + HeaderBaseline), "ЗНАКИ ОТЛИЧИЯ И РАНГИ", HorizontalAlignment.Left, -1f, TitleFont, RunUiFormat.Green);
        RankBadgesUiModel model = _model!;
        string rankLine = string.Create(
            CultureInfo.InvariantCulture,
            $"Ранг {model.RankNumber} / {model.MaxRank} · {model.RankTitle}");
        DrawString(
            font,
            new Vector2(innerX, y + HeaderBaseline),
            RunUiFormat.FitSingleLine(font, rankLine, innerWidth * 0.6f, HeaderFont),
            HorizontalAlignment.Right,
            innerWidth,
            HeaderFont,
            model.SandboxIsolated ? RunUiFormat.Red : RunUiFormat.Cyan);

        string pointsLine = string.Create(CultureInfo.InvariantCulture, $"Баллы отличия: {model.TotalPoints}");
        DrawString(font, new Vector2(innerX, y + SubBaseline), pointsLine, HorizontalAlignment.Left, -1f, RowFont, Gold);
        string titleLine = string.IsNullOrEmpty(model.ActiveTitle)
            ? "Титул: не выбран"
            : "Титул: " + model.ActiveTitle;
        if (model.SandboxIsolated)
        {
            titleLine = "ПЕСОЧНИЦА · прогресс изолирован";
        }

        DrawString(
            font,
            new Vector2(innerX, y + SubBaseline),
            RunUiFormat.FitSingleLine(font, titleLine, innerWidth * 0.62f, RowFont),
            HorizontalAlignment.Right,
            innerWidth,
            RowFont,
            model.SandboxIsolated ? RunUiFormat.Red : RunUiFormat.Cyan);

        // Сегментная полоса рангов 1…10: заполнено по текущий ранг.
        const float gap = 3f;
        float segmentWidth = (innerWidth - (gap * (RankTiers.MaxRank - 1))) / RankTiers.MaxRank;
        float barY = y + RankBarOffsetY;
        for (int i = 0; i < RankTiers.MaxRank; i++)
        {
            var cell = new Rect2(innerX + (i * (segmentWidth + gap)), barY, segmentWidth, RankBarHeight);
            bool filled = i < model.RankNumber;
            Color color = filled
                ? (i == model.RankNumber - 1 ? Gold : RunUiFormat.Green)
                : CardBackground;
            DrawRect(cell, color);
            DrawRect(cell, filled ? color : RunUiFormat.DimBorder, false, 1f);
        }

        string rankProgress = model.RankProgressText;
        if (model.RankNumber < RankTiers.MaxRank && model.PointsToNextRank > 0)
        {
            int permille = Math.Clamp(model.RankProgressPermille, 0, 1000);
            rankProgress += string.Create(CultureInfo.InvariantCulture, $" · {permille / 10}%");
        }

        DrawString(
            font,
            new Vector2(innerX, y + RankProgressOffsetY),
            RunUiFormat.FitSingleLine(font, rankProgress, innerWidth, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private void DrawTabs(Font font, Rect2 panel, float innerX, float innerWidth)
    {
        float y = panel.Position.Y + TabsTop;
        float tabAreaWidth = Math.Min(MaxTabsAreaWidth, innerWidth - ViewButtonWidth - 8f);
        int count = Math.Max(1, _tabs.Count);
        float tabWidth = tabAreaWidth / count;
        for (int i = 0; i < _tabs.Count; i++)
        {
            RankBadgeCategory? category = _tabs[i];
            var rect = new Rect2(innerX + (i * tabWidth), y, Math.Max(1f, tabWidth - 2f), TabsHeight);
            bool selected = i == _tabIndex;
            bool hovered = i == _hoveredTab;
            DrawRect(rect, selected ? RunUiFormat.Highlight : CardBackground);
            DrawRect(rect, selected || hovered ? RunUiFormat.Green : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);
            string label = category is null ? "Все" : RankText.CategoryShortTitle(category.Value);
            Color color = selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : RunUiFormat.TextDim;
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 12f),
                RunUiFormat.FitSingleLine(font, label, rect.Size.X - 4f, SmallFont),
                HorizontalAlignment.Center,
                rect.Size.X,
                SmallFont,
                color);
        }

        Rect2 viewRect = GetViewButtonRect(panel);
        DrawRect(viewRect, _hoveredView ? RunUiFormat.Highlight : CardBackground);
        DrawRect(viewRect, _hoveredView ? RunUiFormat.Cyan : RunUiFormat.DimBorder, false, 1f);
        DrawString(
            font,
            new Vector2(viewRect.Position.X, viewRect.Position.Y + 12f),
            _gridView ? "СЕТКА" : "СПИСОК",
            HorizontalAlignment.Center,
            viewRect.Size.X,
            SmallFont,
            _hoveredView ? RunUiFormat.Cyan : RunUiFormat.Green);
    }

    private void DrawContent(Font font, float x, float top, float width, float height)
    {
        if (_cards.Count == 0)
        {
            DrawString(
                font,
                new Vector2(x, top + 16f),
                "В этом разделе пока нет знаков.",
                HorizontalAlignment.Left,
                -1f,
                RowFont,
                RunUiFormat.TextDim);
            return;
        }

        if (_gridView)
        {
            DrawGrid(font, x, top, width, height - PageHintHeight);
        }
        else
        {
            DrawList(font, x, top, width, height - PageHintHeight);
        }

        int perPage = _gridView ? GridPerPage : ListPerPage;
        int pages = Math.Max(1, (_cards.Count + perPage - 1) / perPage);
        int page = (_selected / perPage) + 1;
        string pageLine = string.Create(
            CultureInfo.InvariantCulture,
            $"Стр. {page} / {pages} · знаков: {_cards.Count} · выбран {((_selected < _cards.Count ? _cards[_selected].Name : "—"))}");
        DrawString(
            font,
            new Vector2(x, top + height - 2f),
            RunUiFormat.FitSingleLine(font, pageLine, width, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private void DrawGrid(Font font, float x, float top, float width, float height)
    {
        float cardWidth = (width - (GridGap * (GridColumns - 1))) / GridColumns;
        float cardHeight = (height - (GridGap * (GridRows - 1))) / GridRows;
        int start = (_selected / GridPerPage) * GridPerPage;
        for (int i = start; i < _cards.Count && i < start + GridPerPage; i++)
        {
            int local = i - start;
            int col = local % GridColumns;
            int row = local / GridColumns;
            var rect = new Rect2(
                x + (col * (cardWidth + GridGap)),
                top + (row * (cardHeight + GridGap)),
                cardWidth,
                cardHeight);
            DrawCard(font, _cards[i], rect, i == _selected, i == _hoveredCard);
        }
    }

    private void DrawCard(Font font, RankBadgeCardUi card, Rect2 rect, bool selected, bool hovered)
    {
        Color accent = Accents[Math.Abs(card.AccentIndex) % Accents.Length];
        Color bg = selected ? CardSelected : CardBackground;
        DrawRect(rect, bg);
        DrawRect(rect, selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);
        if (card.IsComplete)
        {
            DrawRect(new Rect2(rect.Position.X + 2f, rect.Position.Y + 2f, rect.Size.X - 4f, 2f), Gold);
        }
        else if (card.IsLocked)
        {
            DrawRect(new Rect2(rect.Position.X + 2f, rect.Position.Y + 2f, rect.Size.X - 4f, 2f), RunUiFormat.Red);
        }

        Color glyphColor = card.IsLocked ? RunUiFormat.TextDim : card.IsComplete ? Gold : accent;
        DrawString(
            font,
            new Vector2(rect.Position.X + 6f, rect.Position.Y + 26f),
            card.Glyph,
            HorizontalAlignment.Left,
            -1f,
            CardGlyphFont,
            glyphColor);
        if (card.Degree > 0)
        {
            string degreeText = RankText.DegreeLabel(card.Degree, card.MaxDegree);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 24f),
                degreeText,
                HorizontalAlignment.Right,
                rect.Size.X - 5f,
                SmallFont,
                card.IsComplete ? Gold : RunUiFormat.Cyan);
        }

        DrawString(
            font,
            new Vector2(rect.Position.X + 5f, rect.Position.Y + 44f),
            RunUiFormat.FitSingleLine(font, card.Name, rect.Size.X - 10f, RowFont),
            HorizontalAlignment.Left,
            -1f,
            RowFont,
            card.IsLocked ? RunUiFormat.TextDim : selected ? RunUiFormat.Green : RunUiFormat.TextMain);

        var pipsRect = new Rect2(rect.Position.X + 5f, rect.Position.Y + 51f, rect.Size.X - 10f, 6f);
        DrawPips(pipsRect, card.Degree, card.MaxDegree, card.IsComplete, card.IsLocked);

        var barRect = new Rect2(rect.Position.X + 5f, rect.Position.Y + 62f, rect.Size.X - 10f, 4f);
        DrawProgressBar(barRect, card.Ratio, card.IsLocked ? RunUiFormat.TextDim : card.IsComplete ? Gold : accent);

        string info = card.IsLocked
            ? "закрыт"
            : string.Create(CultureInfo.InvariantCulture, $"{card.Points} б.");
        DrawString(
            font,
            new Vector2(rect.Position.X + 5f, rect.Position.Y + 79f),
            info,
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            card.IsLocked ? RunUiFormat.Red : card.IsComplete ? Gold : RunUiFormat.TextDim);
        string progress = card.IsLocked ? "нужен знак" : card.ProgressText;
        DrawString(
            font,
            new Vector2(rect.Position.X + 5f, rect.Position.Y + 92f),
            RunUiFormat.FitSingleLine(font, progress, rect.Size.X - 10f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private void DrawList(Font font, float x, float top, float width, float height)
    {
        float rowHeight = (height - (ListGap * (ListRows - 1))) / ListRows;
        int start = (_selected / ListPerPage) * ListPerPage;
        for (int i = start; i < _cards.Count && i < start + ListPerPage; i++)
        {
            int local = i - start;
            var rect = new Rect2(x, top + (local * (rowHeight + ListGap)), width, rowHeight);
            DrawListRow(font, _cards[i], rect, i == _selected, i == _hoveredCard);
        }
    }

    private void DrawListRow(Font font, RankBadgeCardUi card, Rect2 rect, bool selected, bool hovered)
    {
        Color accent = Accents[Math.Abs(card.AccentIndex) % Accents.Length];
        DrawRect(rect, selected ? CardSelected : CardBackground);
        DrawRect(rect, selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);
        DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 3f, rect.Size.Y), card.IsLocked ? RunUiFormat.Red : card.IsComplete ? Gold : accent);

        Color glyphColor = card.IsLocked ? RunUiFormat.TextDim : card.IsComplete ? Gold : accent;
        DrawString(font, new Vector2(rect.Position.X + 8f, rect.Position.Y + 23f), card.Glyph, HorizontalAlignment.Left, -1f, CardGlyphFont - 3, glyphColor);

        float textX = rect.Position.X + 34f;
        float textWidth = rect.Size.X - 40f;
        string category = card.CategoryTitle;
        DrawString(
            font,
            new Vector2(textX, rect.Position.Y + 14f),
            RunUiFormat.FitSingleLine(font, card.Name, textWidth * 0.58f, RowFont + 1),
            HorizontalAlignment.Left,
            -1f,
            RowFont + 1,
            card.IsLocked ? RunUiFormat.TextDim : selected ? RunUiFormat.Green : RunUiFormat.TextMain);
        DrawString(
            font,
            new Vector2(textX, rect.Position.Y + 14f),
            RunUiFormat.FitSingleLine(font, category + " · " + RankText.DegreeLabel(card.Degree, card.MaxDegree), textWidth * 0.42f, SmallFont),
            HorizontalAlignment.Right,
            textWidth,
            SmallFont,
            card.IsComplete ? Gold : RunUiFormat.Cyan);

        var pipsRect = new Rect2(textX, rect.Position.Y + 21f, 96f, 6f);
        DrawPips(pipsRect, card.Degree, card.MaxDegree, card.IsComplete, card.IsLocked);
        var barRect = new Rect2(textX + 102f, rect.Position.Y + 22f, Math.Max(8f, textWidth - 102f), 4f);
        DrawProgressBar(barRect, card.Ratio, card.IsLocked ? RunUiFormat.TextDim : card.IsComplete ? Gold : accent);
        DrawString(
            font,
            new Vector2(textX, rect.Position.Y + 38f),
            RunUiFormat.FitSingleLine(font, card.CriteriaText, textWidth, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
        DrawString(
            font,
            new Vector2(textX, rect.Position.Y + 49f),
            RunUiFormat.FitSingleLine(font, card.IsLocked ? card.PrerequisiteText : card.ProgressText, textWidth, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            card.IsLocked ? RunUiFormat.Red : RunUiFormat.TextDim);
    }

    private void DrawDetail(Font font, float x, float top, float width, float height)
    {
        var panel = new Rect2(x, top, width, height);
        DrawRect(panel, DetailBackground);
        DrawRect(panel, RunUiFormat.DimBorder, false, 1f);
        RankBadgeCardUi? selected = SelectedCard();
        if (selected is null)
        {
            DrawString(font, new Vector2(x + 8f, top + 18f), "Выберите знак.", HorizontalAlignment.Left, -1f, RowFont, RunUiFormat.TextDim);
            return;
        }

        float innerX = x + 8f;
        float innerWidth = width - 16f;
        float y = top + 15f;
        Color accent = Accents[Math.Abs(selected.AccentIndex) % Accents.Length];
        DrawString(
            font,
            new Vector2(innerX, y),
            RunUiFormat.FitSingleLine(font, RankText.CategoryTitle(selected.Category), innerWidth, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.Cyan);
        if (selected.IsExceptional)
        {
            DrawString(
                font,
                new Vector2(innerX, y),
                "ОСОБЫЙ",
                HorizontalAlignment.Right,
                innerWidth,
                SmallFont,
                Gold);
        }

        y += 36f;
        DrawString(
            font,
            new Vector2(innerX, y),
            selected.Glyph,
            HorizontalAlignment.Center,
            innerWidth,
            DetailGlyphFont,
            selected.IsLocked ? RunUiFormat.TextDim : selected.IsComplete ? Gold : accent);
        if (selected.TitleUnlocked)
        {
            DrawString(
                font,
                new Vector2(innerX, y - 24f),
                "★",
                HorizontalAlignment.Right,
                innerWidth - 2f,
                HeaderFont,
                Gold);
        }

        y += 16f;
        DrawString(
            font,
            new Vector2(innerX, y),
            RunUiFormat.FitSingleLine(font, selected.Name, innerWidth, DetailNameFont),
            HorizontalAlignment.Left,
            -1f,
            DetailNameFont,
            selected.IsLocked ? RunUiFormat.TextDim : selected.IsComplete ? Gold : RunUiFormat.Green);
        DrawLine(new Vector2(innerX, y + 5f), new Vector2(innerX + innerWidth, y + 5f), RunUiFormat.DimBorder, 1f);
        y += 14f;

        // Пипсы степеней крупно: 5 сегментов (или 1 у особого знака).
        var pipsRect = new Rect2(innerX, y, innerWidth, 10f);
        DrawPips(pipsRect, selected.Degree, selected.MaxDegree, selected.IsComplete, selected.IsLocked);
        y += 14f;
        string degreeLine = selected.IsComplete
            ? string.Create(CultureInfo.InvariantCulture, $"Степень {selected.Degree} / {selected.MaxDegree} · максимум")
            : string.Create(CultureInfo.InvariantCulture, $"Степень {selected.Degree} / {selected.MaxDegree} · {selected.Points} б.");
        DrawString(font, new Vector2(innerX, y), degreeLine, HorizontalAlignment.Left, -1f, SmallFont, selected.IsComplete ? Gold : RunUiFormat.TextMain);
        y += 6f;
        var progressRect = new Rect2(innerX, y, innerWidth, 5f);
        DrawProgressBar(progressRect, selected.Ratio, selected.IsLocked ? RunUiFormat.TextDim : selected.IsComplete ? Gold : accent);
        y += 15f;

        y = DrawWrapped(font, selected.Description, innerX, y, innerWidth, DetailBodyFont, 3, RunUiFormat.TextDim);
        y += 3f;
        DrawString(font, new Vector2(innerX, y), "КРИТЕРИЙ", HorizontalAlignment.Left, -1f, SmallFont, RunUiFormat.Cyan);
        y += 11f;
        y = DrawWrapped(font, selected.CriteriaText, innerX, y, innerWidth, DetailBodyFont, 2, RunUiFormat.TextMain);
        y += 2f;
        DrawString(
            font,
            new Vector2(innerX, y),
            string.Create(CultureInfo.InvariantCulture, $"Прогресс: {selected.ProgressText}"),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            selected.IsComplete ? Gold : RunUiFormat.TextMain);
        y += 12f;
        DrawString(
            font,
            new Vector2(innerX, y),
            string.Create(CultureInfo.InvariantCulture, $"Баллы: {selected.Points} · след. +{selected.NextPoints}"),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
        y += 13f;
        y = DrawWrapped(
            font,
            selected.PrerequisiteText,
            innerX,
            y,
            innerWidth,
            DetailBodyFont,
            2,
            selected.IsLocked ? RunUiFormat.Red : RunUiFormat.TextDim);
        y += 2f;
        DrawString(font, new Vector2(innerX, y), "НАГРАДА", HorizontalAlignment.Left, -1f, SmallFont, RunUiFormat.Cyan);
        y += 11f;
        y = DrawWrapped(font, selected.RewardText, innerX, y, innerWidth, DetailBodyFont, 2, Gold);
        string titleState = selected.TitleUnlocked
            ? (_model is not null && string.Equals(_model.ActiveTitleId, selected.TitleId, StringComparison.Ordinal)
                ? "Титул надет · Enter — снять/надеть у хоста"
                : "Титул открыт · Enter — надеть")
            : "Титул откроется на максимальной степени";
        if (y < top + height - 30f)
        {
            y += 2f;
            y = DrawWrapped(
                font,
                titleState,
                innerX,
                y,
                innerWidth,
                DetailBodyFont,
                2,
                selected.TitleUnlocked ? RunUiFormat.Green : RunUiFormat.TextDim);
        }

        if (!string.IsNullOrEmpty(selected.LinkedAchievementId) && y < top + height - 12f)
        {
            DrawString(
                font,
                new Vector2(innerX, top + height - 7f),
                RunUiFormat.FitSingleLine(font, "Достижение: " + selected.LinkedAchievementId, innerWidth, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                RunUiFormat.TextDim);
        }
    }

    private void DrawPips(Rect2 rect, int degree, int maxDegree, bool complete, bool locked)
    {
        int pips = Math.Max(1, maxDegree);
        float gap = pips > 1 ? 3f : 0f;
        float pipWidth = (rect.Size.X - (gap * (pips - 1))) / pips;
        Color filledColor = locked ? RunUiFormat.TextDim : complete ? Gold : RunUiFormat.Cyan;
        for (int i = 0; i < pips; i++)
        {
            var pip = new Rect2(rect.Position.X + (i * (pipWidth + gap)), rect.Position.Y, Math.Max(1f, pipWidth), rect.Size.Y);
            bool filled = i < degree;
            DrawRect(pip, filled ? filledColor : CardBackground);
            DrawRect(pip, filled ? filledColor : RunUiFormat.DimBorder, false, 1f);
        }
    }

    private void DrawProgressBar(Rect2 rect, double ratio, Color fill)
    {
        DrawRect(rect, CardBackground);
        DrawRect(rect, RunUiFormat.DimBorder, false, 1f);
        double clamped = Math.Clamp(ratio, 0.0, 1.0);
        float fillWidth = Math.Max(0f, (float)(rect.Size.X * clamped));
        if (fillWidth > 0f)
        {
            DrawRect(new Rect2(rect.Position.X, rect.Position.Y, fillWidth, rect.Size.Y), fill);
        }
    }

    private float DrawWrapped(Font font, string text, float x, float y, float width, int fontSize, int maxLines, Color color)
    {
        if (string.IsNullOrWhiteSpace(text) || maxLines <= 0)
        {
            return y;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string line = string.Empty;
        int drawn = 0;
        for (int i = 0; i < words.Length; i++)
        {
            string candidate = line.Length == 0 ? words[i] : line + " " + words[i];
            if (line.Length == 0
                || font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= width)
            {
                line = candidate;
                continue;
            }

            DrawString(
                font,
                new Vector2(x, y),
                RunUiFormat.FitSingleLine(font, line, width, fontSize),
                HorizontalAlignment.Left,
                -1f,
                fontSize,
                color);
            y += fontSize + 3f;
            drawn++;
            line = words[i];
            if (drawn >= maxLines)
            {
                line = string.Empty;
                break;
            }
        }

        if (drawn < maxLines && line.Length > 0)
        {
            DrawString(
                font,
                new Vector2(x, y),
                RunUiFormat.FitSingleLine(font, line, width, fontSize),
                HorizontalAlignment.Left,
                -1f,
                fontSize,
                color);
            y += fontSize + 3f;
        }

        return y;
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        Color hintColor = RunUiFormat.TextDim;
        bool keyboardMouse = Controls.HintDevice == InputDeviceKind.KeyboardMouse;
        string hint = keyboardMouse
            ? "WASD/стрелки — выбор · Tab/Shift+Tab — раздел · PgUp/PgDn — сетка/список · Enter — титул · Esc — назад"
            : "D-pad — выбор · LB/RB — раздел · LT/RT — сетка/список · A — титул · B — назад";
        float y = panel.Position.Y + panel.Size.Y;
        DrawLine(
            new Vector2(panel.Position.X + 12f, y - FooterReserve + 4f),
            new Vector2(panel.Position.X + panel.Size.X - 12f, y - FooterReserve + 4f),
            RunUiFormat.DimBorder,
            1f);
        DrawString(
            font,
            new Vector2(panel.Position.X + 12f, y - 8f),
            RunUiFormat.FitSingleLine(font, hint, panel.Size.X - 24f, SmallFont),
            HorizontalAlignment.Center,
            panel.Size.X - 24f,
            SmallFont,
            hintColor);
    }

    private void RebuildTabs()
    {
        _tabs.Clear();
        _tabs.Add(null);
        if (_model is null)
        {
            return;
        }

        var seen = new HashSet<RankBadgeCategory>();
        for (int i = 0; i < _model.Cards.Count; i++)
        {
            RankBadgeCategory category = _model.Cards[i].Category;
            if (seen.Add(category))
            {
                _tabs.Add(category);
            }
        }
    }

    private void ApplyFilter()
    {
        _cards.Clear();
        if (_model is not null)
        {
            RankBadgeCategory? filter = _tabIndex >= 0 && _tabIndex < _tabs.Count ? _tabs[_tabIndex] : null;
            for (int i = 0; i < _model.Cards.Count; i++)
            {
                RankBadgeCardUi card = _model.Cards[i];
                if (filter is null || card.Category == filter.Value)
                {
                    _cards.Add(card);
                }
            }
        }

        _selected = Math.Clamp(_selected, 0, Math.Max(0, _cards.Count - 1));
        _hoveredCard = -1;
        _hoveredTab = -1;
        _hoveredView = false;
    }

    private void ChangeTab(int delta)
    {
        if (_tabs.Count <= 0)
        {
            return;
        }

        SelectTab(((_tabIndex + delta) % _tabs.Count + _tabs.Count) % _tabs.Count);
    }

    private void SelectTab(int index)
    {
        if (_tabs.Count <= 0)
        {
            return;
        }

        int clamped = ((index % _tabs.Count) + _tabs.Count) % _tabs.Count;
        if (clamped == _tabIndex)
        {
            return;
        }

        _tabIndex = clamped;
        _selected = 0;
        _hoveredCard = -1;
        _hoveredTab = -1;
        ApplyFilter();
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        QueueRedraw();
    }

    private void ToggleView()
    {
        _gridView = !_gridView;
        _selected = 0;
        _hoveredCard = -1;
        AudioDirector.PlayUi(UiCue.Click, -6f);
        QueueRedraw();
    }

    private void MoveSelection(int delta)
    {
        if (_cards.Count == 0 || delta == 0)
        {
            return;
        }

        int next = Math.Clamp(_selected + delta, 0, _cards.Count - 1);
        if (next == _selected)
        {
            return;
        }

        _selected = next;
        AudioDirector.PlayUi(UiCue.Hover, -8f);
        QueueRedraw();
    }

    private void ActivateSelected()
    {
        RankBadgeCardUi? card = SelectedCard();
        if (card is null)
        {
            return;
        }

        if (card.TitleUnlocked)
        {
            AudioDirector.PlayUi(UiCue.Confirm);
            TitleRequested?.Invoke(card.TitleId);
        }
        else
        {
            AudioDirector.PlayUi(UiCue.Denied);
        }
    }

    private RankBadgeCardUi? SelectedCard()
        => _selected >= 0 && _selected < _cards.Count ? _cards[_selected] : null;

    private void UpdateHover(Vector2 position, bool selectCard)
    {
        int card = HitTestCard(position);
        int tab = HitTestTab(position);
        bool view = HitTestViewButton(position);
        bool changed = false;
        if (card != _hoveredCard)
        {
            _hoveredCard = card;
            changed = true;
            if (selectCard && card >= 0 && card != _selected)
            {
                _selected = card;
                AudioDirector.PlayUi(UiCue.Hover, -8f);
            }
        }

        if (tab != _hoveredTab)
        {
            _hoveredTab = tab;
            changed = true;
        }

        if (view != _hoveredView)
        {
            _hoveredView = view;
            changed = true;
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

    private Rect2 GetPanelRect(Vector2 size)
        => new(
            PanelMarginX,
            PanelMarginY,
            size.X - (PanelMarginX * 2f),
            size.Y - (PanelMarginY * 2f));

    private Vector2 GetViewportSize()
    {
        Vector2 size = Size;
        return size.X < 1f || size.Y < 1f ? new Vector2(640f, 480f) : size;
    }

    private Rect2 GetViewButtonRect(Rect2 panel)
    {
        float innerRight = panel.Position.X + panel.Size.X - InnerInset;
        return new Rect2(innerRight - ViewButtonWidth, panel.Position.Y + TabsTop, ViewButtonWidth, TabsHeight);
    }

    private int HitTestTab(Vector2 position)
    {
        if (_tabs.Count == 0)
        {
            return -1;
        }

        Rect2 panel = GetPanelRect(GetViewportSize());
        float innerX = panel.Position.X + InnerInset;
        float innerWidth = panel.Size.X - (InnerInset * 2f);
        float tabAreaWidth = Math.Min(MaxTabsAreaWidth, innerWidth - ViewButtonWidth - 8f);
        float tabWidth = tabAreaWidth / _tabs.Count;
        float y = panel.Position.Y + TabsTop;
        for (int i = 0; i < _tabs.Count; i++)
        {
            var rect = new Rect2(innerX + (i * tabWidth), y, Math.Max(1f, tabWidth - 2f), TabsHeight);
            if (rect.Grow(2f).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private bool HitTestViewButton(Vector2 position)
        => GetViewButtonRect(GetPanelRect(GetViewportSize())).Grow(2f).HasPoint(position);

    private int HitTestCard(Vector2 position)
    {
        if (_cards.Count == 0)
        {
            return -1;
        }

        Rect2 panel = GetPanelRect(GetViewportSize());
        float innerX = panel.Position.X + InnerInset;
        float innerWidth = panel.Size.X - (InnerInset * 2f);
        float leftWidth = innerWidth - DetailWidth - ColumnGap;
        float top = panel.Position.Y + ContentTop;
        float height = panel.Size.Y - ContentTop - FooterReserve - PageHintHeight;
        int perPage = _gridView ? GridPerPage : ListPerPage;
        int start = (_selected / perPage) * perPage;
        if (_gridView)
        {
            float cardWidth = (leftWidth - (GridGap * (GridColumns - 1))) / GridColumns;
            float cardHeight = (height - (GridGap * (GridRows - 1))) / GridRows;
            for (int i = start; i < _cards.Count && i < start + GridPerPage; i++)
            {
                int local = i - start;
                int col = local % GridColumns;
                int row = local / GridColumns;
                var rect = new Rect2(
                    innerX + (col * (cardWidth + GridGap)),
                    top + (row * (cardHeight + GridGap)),
                    cardWidth,
                    cardHeight);
                if (rect.HasPoint(position))
                {
                    return i;
                }
            }
        }
        else
        {
            float rowHeight = (height - (ListGap * (ListRows - 1))) / ListRows;
            for (int i = start; i < _cards.Count && i < start + ListPerPage; i++)
            {
                int local = i - start;
                var rect = new Rect2(innerX, top + (local * (rowHeight + ListGap)), leftWidth, rowHeight);
                if (rect.HasPoint(position))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private void MarkInputHandled() => GetViewport()?.SetInputAsHandled();
}
