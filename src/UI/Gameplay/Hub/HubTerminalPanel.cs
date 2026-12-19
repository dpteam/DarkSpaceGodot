using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.Core.Station.Terminals;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Общая PS1-панель терминалов хаба (640×480): справка, расписание, диагностика, вендинг,
/// реестр кораблей, профиль и питомцы. Рисуется процедурно, без новых сцен и ассетов.
/// </summary>
/// <remarks>
/// <para>
/// Панель — тонкий слой над <see cref="HubTerminalContent"/>: она не меняет мир и не пишет
/// в снимок симуляции. Корпуса терминалов стоят в геометрии хаба, а панель открывается по
/// <c>E</c> и блокирует ввод хаба через <c>StationModal</c> (см. <c>StationHubController</c>).
/// </para>
/// <para>
/// Управление: <c>↑/↓</c> или стик — страница; <c>Enter/A/E</c> — действие страницы
/// (купить в вендинге, сменить позывной, повторить проверку); <c>Esc/B/ПКМ</c> — закрыть;
/// <c>ЛКМ/тап</c> по странице — выбрать.
/// </para>
/// </remarks>
public partial class HubTerminalPanel : Control
{
    private const float PanelX = 88f;
    private const float PanelY = 40f;
    private const float PanelW = 464f;
    private const float PanelH = 400f;
    private const float TabsX = 100f;
    private const float TabsY = 118f;
    private const float TabsW = 152f;
    private const float RowH = 24f;
    private const int VisibleRows = 10;
    private const float ContentX = 264f;
    private const float ContentW = 278f;
    private const int TitleFont = 12;
    private const int InfoFont = 8;
    private const int RowFont = 8;
    private const int LineFont = 8;
    private const int SmallFont = 7;
    private const int MaxContentLines = 11;

    private HubTerminalDefinition? _definition;
    private HubTerminalView? _view;
    private int _selected;
    private int _scroll;
    private int _hoverIndex = -1;
    private ulong _openedFrame;
    private bool _isOpen;

    /// <summary>Панель открыта.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущее действие терминала.</summary>
    public HubTerminalAction Action => _definition?.Action ?? HubTerminalAction.Info;

    /// <summary>Панель закрыта; контроллер возвращает ввод хаба.</summary>
    public event Action? Closed;

    /// <summary>Игрок подтвердил покупку в вендинге (цена в кредитах).</summary>
    public event Action<int>? PurchaseRequested;

    /// <summary>Игрок запросил следующий вариант страницы (позывной, повторная проверка).</summary>
    public event Action<int>? VariantRequested;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>Открывает панель на первой странице терминала.</summary>
    /// <param name="definition">Определение терминала (id, действие, подписи).</param>
    /// <param name="view">Готовое содержимое из ядра.</param>
    /// <exception cref="ArgumentNullException">Если определение или содержимое равны <see langword="null"/>.</exception>
    public void Open(HubTerminalDefinition definition, HubTerminalView view)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(view);

        _definition = definition;
        _view = view;
        _selected = 0;
        _scroll = 0;
        _hoverIndex = -1;
        _openedFrame = Engine.GetProcessFrames();
        _isOpen = true;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Заменяет содержимое открытой панели (после покупки/смены варианта), сохраняя страницу.</summary>
    /// <param name="view">Новое содержимое.</param>
    public void SetView(HubTerminalView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        _view = view;
        ClampSelection();
        QueueRedraw();
    }

    /// <summary>Закрывает панель и поднимает <see cref="Closed"/>.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _hoverIndex = -1;
        _definition = null;
        _view = null;
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen || _view is null)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack))
        {
            Close();
            return;
        }

        bool moved = false;
        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveSelection(-1);
            moved = true;
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveSelection(1);
            moved = true;
        }
        else if (Controls.RepeatPressed(InputAction.UiPageUp))
        {
            MoveSelection(-VisibleRows);
            moved = true;
        }
        else if (Controls.RepeatPressed(InputAction.UiPageDown))
        {
            MoveSelection(VisibleRows);
            moved = true;
        }

        if (moved)
        {
            QueueRedraw();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            ConfirmSelection();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || _view is null)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            int hover = RowAt(PointerGestureTracker.ToLocal(this, motion.Position));
            if (hover != _hoverIndex)
            {
                _hoverIndex = hover;
                QueueRedraw();
            }

            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton button && button.Pressed)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, button.Position);
            if (button.ButtonIndex == MouseButton.Left)
            {
                int row = RowAt(local);
                if (row >= 0)
                {
                    _selected = row;
                    QueueRedraw();
                }
            }
            else if (button.ButtonIndex == MouseButton.Right)
            {
                Close();
            }
            else if (button.ButtonIndex == MouseButton.WheelUp)
            {
                MoveSelection(-1);
                QueueRedraw();
            }
            else if (button.ButtonIndex == MouseButton.WheelDown)
            {
                MoveSelection(1);
                QueueRedraw();
            }

            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (@event is InputEventScreenTouch touch && touch.Pressed)
        {
            int row = RowAt(PointerGestureTracker.ToLocal(this, touch.Position));
            if (row >= 0)
            {
                _selected = row;
                QueueRedraw();
            }

            GetViewport()?.SetInputAsHandled();
        }
    }

    private void ConfirmSelection()
    {
        if (_definition is null || _view is null || _view.Pages.Count == 0)
        {
            return;
        }

        int index = Math.Clamp(_selected, 0, _view.Pages.Count - 1);
        HubTerminalPage page = _view.Pages[index];
        switch (_definition.Action)
        {
            case HubTerminalAction.Vending:
                if (page.PriceCredits > 0)
                {
                    PurchaseRequested?.Invoke(page.PriceCredits);
                }

                break;
            case HubTerminalAction.Profile:
            case HubTerminalAction.Diagnostics:
                VariantRequested?.Invoke(1);
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        if (_view is null || _view.Pages.Count == 0)
        {
            return;
        }

        int max = _view.Pages.Count - 1;
        _selected = Math.Clamp(_selected + delta, 0, max);
        _scroll = Math.Clamp(_scroll, _selected - VisibleRows + 1, _selected);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _view.Pages.Count - VisibleRows));
        QueueRedraw();
    }

    private void ClampSelection()
    {
        if (_view is null || _view.Pages.Count == 0)
        {
            _selected = 0;
            _scroll = 0;
            return;
        }

        _selected = Math.Clamp(_selected, 0, _view.Pages.Count - 1);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _view.Pages.Count - VisibleRows));
    }

    private int RowAt(Vector2 local)
    {
        if (_view is null || local.X < TabsX || local.X > TabsX + TabsW)
        {
            return -1;
        }

        int row = (int)((local.Y - TabsY) / RowH);
        if (local.Y < TabsY || row < 0 || row >= VisibleRows)
        {
            return -1;
        }

        int index = _scroll + row;
        return index >= 0 && index < _view.Pages.Count ? index : -1;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _definition is null || _view is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, new Vector2(640f, 480f)), StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, StationHubUiTheme.Cyan, false, 2f);
        DrawRect(new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)), StationHubUiTheme.DimBorder, false, 1f);

        string title = StationHubUiTheme.FitSingleLine(font, _view.Title, PanelW - 150f, TitleFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + 21f), title, HorizontalAlignment.Left, -1f, TitleFont, StationHubUiTheme.Cyan);

        string close = "Esc/B — закрыть";
        float closeWidth = font.GetStringSize(close, HorizontalAlignment.Left, -1f, InfoFont).X;
        DrawString(font, new Vector2(PanelX + PanelW - 10f - closeWidth, PanelY + 20f), close, HorizontalAlignment.Left, -1f, InfoFont, StationHubUiTheme.TextDim);

        string status = StationHubUiTheme.FitSingleLine(font, _view.Status, PanelW - 20f, InfoFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + 38f), status, HorizontalAlignment.Left, -1f, InfoFont, StationHubUiTheme.Green);

        string summary = "ТЕРМИНАЛ · " + _definition.Sign + " · страниц " + _view.Pages.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        summary = StationHubUiTheme.FitSingleLine(font, summary, PanelW - 20f, InfoFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + 54f), summary, HorizontalAlignment.Left, -1f, InfoFont, StationHubUiTheme.TextDim);
        DrawRect(new Rect2(TabsX - 4f, PanelY + 60f, PanelW - 2f * (TabsX - PanelX), 1f), StationHubUiTheme.DimBorder);

        DrawPageTabs(font);
        DrawPageContent(font);
        DrawScrollBar();

        string footer = FooterHint();
        footer = StationHubUiTheme.FitSingleLine(font, footer, PanelW - 20f, SmallFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + PanelH - 12f), footer, HorizontalAlignment.Left, -1f, SmallFont, StationHubUiTheme.TextDim);
    }

    private void DrawPageTabs(Font font)
    {
        if (_view is null)
        {
            return;
        }

        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _scroll + row;
            if (index >= _view.Pages.Count)
            {
                break;
            }

            HubTerminalPage page = _view.Pages[index];
            var rect = new Rect2(TabsX, TabsY + (row * RowH), TabsW, RowH - 3f);
            bool selected = index == _selected;
            bool hovered = index == _hoverIndex;
            DrawRect(rect, selected ? StationHubUiTheme.WithAlpha(StationHubUiTheme.Highlight, 0.9f) : StationHubUiTheme.ChoiceBg);
            DrawRect(rect, selected ? StationHubUiTheme.Cyan : hovered ? StationHubUiTheme.Green : StationHubUiTheme.DimBorder, false, selected ? 2f : 1f);

            string heading = StationHubUiTheme.FitSingleLine(font, page.Heading, TabsW - 12f, RowFont);
            DrawString(font, new Vector2(rect.Position.X + 6f, rect.Position.Y + 14f), heading, HorizontalAlignment.Left, -1f, RowFont, selected ? StationHubUiTheme.Cyan : StationHubUiTheme.TextMain);

            if (page.PriceCredits > 0)
            {
                string price = page.PriceCredits.ToString(System.Globalization.CultureInfo.InvariantCulture);
                float width = font.GetStringSize(price, HorizontalAlignment.Left, -1f, SmallFont).X;
                DrawString(font, new Vector2(rect.Position.X + rect.Size.X - width - 5f, rect.Position.Y + 14f), price, HorizontalAlignment.Left, -1f, SmallFont, StationHubUiTheme.Orange);
            }
        }
    }

    private void DrawPageContent(Font font)
    {
        if (_view is null || _view.Pages.Count == 0)
        {
            return;
        }

        int index = Math.Clamp(_selected, 0, _view.Pages.Count - 1);
        HubTerminalPage page = _view.Pages[index];
        DrawRect(new Rect2(ContentX - 8f, TabsY - 6f, ContentW + 10f, PanelH - 122f), StationHubUiTheme.InsetBg);

        string heading = StationHubUiTheme.FitSingleLine(font, page.Heading, ContentW, InfoFont);
        DrawString(font, new Vector2(ContentX, TabsY + 8f), heading, HorizontalAlignment.Left, -1f, InfoFont, StationHubUiTheme.Cyan);
        DrawRect(new Rect2(ContentX, TabsY + 14f, ContentW, 1f), StationHubUiTheme.DimBorder);

        int count = Math.Min(page.Lines.Count, MaxContentLines);
        for (int i = 0; i < count; i++)
        {
            string line = StationHubUiTheme.FitSingleLine(font, page.Lines[i], ContentW, LineFont);
            DrawString(
                font,
                new Vector2(ContentX, TabsY + 34f + (i * 15f)),
                line,
                HorizontalAlignment.Left,
                -1f,
                LineFont,
                StationHubUiTheme.TextMain);
        }

        if (page.PriceCredits > 0)
        {
            string action = "E — купить за " + page.PriceCredits.ToString(System.Globalization.CultureInfo.InvariantCulture) + " кр";
            DrawString(font, new Vector2(ContentX, TabsY + 34f + (count * 15f) + 6f), action, HorizontalAlignment.Left, -1f, InfoFont, StationHubUiTheme.Orange);
        }
    }

    private void DrawScrollBar()
    {
        if (_view is null || _view.Pages.Count <= VisibleRows)
        {
            return;
        }

        var track = new Rect2(TabsX + TabsW - 4f, TabsY, 3f, VisibleRows * RowH);
        DrawRect(track, StationHubUiTheme.InsetBg);
        float ratio = VisibleRows / (float)_view.Pages.Count;
        float height = Mathf.Max(12f, track.Size.Y * ratio);
        int maxScroll = _view.Pages.Count - VisibleRows;
        float t = maxScroll <= 0 ? 0f : _scroll / (float)maxScroll;
        var thumb = new Rect2(track.Position.X, track.Position.Y + ((track.Size.Y - height) * t), track.Size.X, height);
        DrawRect(thumb, StationHubUiTheme.Cyan);
    }

    private string FooterHint()
    {
        if (_definition is null)
        {
            return string.Empty;
        }

        return _definition.Action switch
        {
            HubTerminalAction.Vending => "↑/↓ — выбор · Enter/A/E — купить · ЛКМ — страница",
            HubTerminalAction.Profile => "↑/↓ — раздел · Enter/A/E — сменить позывной",
            HubTerminalAction.Diagnostics => "↑/↓ — раздел · Enter/A/E — повторить проверку",
            _ => "↑/↓ — страница · ЛКМ — выбрать · Esc/B — закрыть",
        };
    }
}