using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.Core.Station.Elevator;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// PS1-панель лифта станции (640×480): список всех палуб мега-плана, текущая/целевая палуба,
/// темы и число комнат, подсказки управления. Рисуется процедурно, без внешних ассетов.
/// </summary>
/// <remarks>
/// <para>
/// Панель — тонкий слой над <see cref="StationElevatorModel"/>: она не двигает кабину и не меняет
/// состояние мира, а только показывает палубы и поднимает <see cref="DeckChosen"/>. Поездку
/// выполняет модель и 3D-адаптер хаба (непрерывное движение, без загрузок и телепортов).
/// </para>
/// <para>
/// Управление: <c>↑/↓</c> или стик — выбор палубы; <c>Enter/A</c> — ехать; <c>Esc/B/ПКМ</c> — закрыть;
/// <c>ЛКМ/тап</c> по строке — выбрать и поехать; колесо — прокрутка списка.
/// </para>
/// </remarks>
public partial class StationElevatorPanel : Control
{
    private const float PanelX = 112f;
    private const float PanelY = 48f;
    private const float PanelW = 416f;
    private const float PanelH = 384f;
    private const float ListX = 124f;
    private const float ListY = 126f;
    private const float ListW = 392f;
    private const float RowH = 20f;
    private const int VisibleRows = 12;
    private const int TitleFont = 12;
    private const int InfoFont = 8;
    private const int RowFont = 8;
    private const int SmallFont = 7;

    private StationElevatorPlan? _plan;
    private StationElevatorModel? _model;
    private int _selectedIndex;
    private int _scroll;
    private int _hoverIndex = -1;
    private ulong _openedFrame;
    private bool _isOpen;

    /// <summary>Панель открыта.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Выбранная строка списка (индекс палубы).</summary>
    public int SelectedDeckIndex => _plan is null ? -1 : Math.Clamp(_selectedIndex, 0, _plan.Decks.Count - 1);

    /// <summary>Панель открыта (интегратор блокирует ввод хаба).</summary>
    public event Action? Opened;

    /// <summary>Панель закрыта (интегратор возвращает управление).</summary>
    public event Action? Closed;

    /// <summary>Игрок выбрал палубу (индекс палубы мега-плана).</summary>
    public event Action<int>? DeckChosen;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>Открывает панель лифта на текущей/целевой палубе модели.</summary>
    /// <param name="plan">План лифта.</param>
    /// <param name="model">Живая модель лифта (для статуса и текущей палубы).</param>
    /// <exception cref="ArgumentNullException">Если план или модель равны <see langword="null"/>.</exception>
    public void Open(StationElevatorPlan plan, StationElevatorModel model)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(model);
        if (plan.Decks.Count == 0)
        {
            return;
        }

        _plan = plan;
        _model = model;
        _selectedIndex = model.TargetDeckIndex >= 0 ? model.TargetDeckIndex : model.CurrentDeckIndex;
        _selectedIndex = Math.Clamp(_selectedIndex, 0, plan.Decks.Count - 1);
        _scroll = Math.Clamp(_selectedIndex - (VisibleRows / 2), 0, Math.Max(0, plan.Decks.Count - VisibleRows));
        _hoverIndex = -1;
        _openedFrame = Engine.GetProcessFrames();
        _isOpen = true;
        Visible = true;
        QueueRedraw();
        Opened?.Invoke();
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
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen || _plan is null)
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
        if (!_isOpen || _plan is null)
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
                    _selectedIndex = row;
                    ConfirmSelection();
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
                _selectedIndex = row;
                ConfirmSelection();
            }

            GetViewport()?.SetInputAsHandled();
        }
    }

    private void MoveSelection(int delta)
    {
        if (_plan is null)
        {
            return;
        }

        _selectedIndex = Math.Clamp(_selectedIndex + delta, 0, _plan.Decks.Count - 1);
        if (_selectedIndex < _scroll)
        {
            _scroll = _selectedIndex;
        }
        else if (_selectedIndex >= _scroll + VisibleRows)
        {
            _scroll = _selectedIndex - VisibleRows + 1;
        }

        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _plan.Decks.Count - VisibleRows));
    }

    private void ConfirmSelection()
    {
        if (_plan is null || _plan.Decks.Count == 0)
        {
            return;
        }

        int deckIndex = _plan.Decks[Math.Clamp(_selectedIndex, 0, _plan.Decks.Count - 1)].DeckIndex;
        Close();
        DeckChosen?.Invoke(deckIndex);
    }

    private int RowAt(Vector2 local)
    {
        if (_plan is null || local.X < ListX || local.X > ListX + ListW)
        {
            return -1;
        }

        int row = (int)((local.Y - ListY) / RowH);
        if (local.Y < ListY || row < 0 || row >= VisibleRows)
        {
            return -1;
        }

        int index = _scroll + row;
        return index >= 0 && index < _plan.Decks.Count ? index : -1;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _plan is null || _model is null)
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
        DrawRect(panel, StationHubUiTheme.Green, false, 2f);
        DrawRect(new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)), StationHubUiTheme.DimBorder, false, 1f);

        string title = StationHubUiTheme.FitSingleLine(font, $"ЛИФТ · {_plan.ShaftCode.ToUpperInvariant()}", PanelW - 150f, TitleFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + 21f), title, HorizontalAlignment.Left, -1f, TitleFont, StationHubUiTheme.Green);

        string close = "Esc/B — закрыть";
        float closeWidth = font.GetStringSize(close, HorizontalAlignment.Left, -1f, InfoFont).X;
        DrawString(font, new Vector2(PanelX + PanelW - 10f - closeWidth, PanelY + 20f), close, HorizontalAlignment.Left, -1f, InfoFont, StationHubUiTheme.TextDim);

        string status = _model.StatusLine;
        status = StationHubUiTheme.FitSingleLine(font, status, PanelW - 20f, InfoFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + 38f), status, HorizontalAlignment.Left, -1f, InfoFont, StationHubUiTheme.Cyan);

        string summary = $"ПАЛУБ {_plan.DeckCount} · ВЫБОР → П{_plan.Decks[Math.Clamp(_selectedIndex, 0, _plan.DeckCount - 1)].Code}";
        DrawString(font, new Vector2(PanelX + 10f, PanelY + 54f), summary, HorizontalAlignment.Left, -1f, InfoFont, StationHubUiTheme.TextDim);
        DrawRect(new Rect2(ListX - 4f, PanelY + 60f, ListW + 8f, 1f), StationHubUiTheme.DimBorder);

        DrawDeckRows(font);
        DrawScrollBar();

        string footer = "↑/↓ — этаж · Enter/A — ехать · ЛКМ — выбрать";
        footer = StationHubUiTheme.FitSingleLine(font, footer, PanelW - 20f, SmallFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + PanelH - 12f), footer, HorizontalAlignment.Left, -1f, SmallFont, StationHubUiTheme.TextDim);
    }

    private void DrawDeckRows(Font font)
    {
        if (_plan is null || _model is null)
        {
            return;
        }

        int current = _model.CurrentDeckIndex;
        int target = _model.TargetDeckIndex;
        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _scroll + row;
            if (index >= _plan.Decks.Count)
            {
                break;
            }

            ElevatorDeckStop stop = _plan.Decks[index];
            var rect = new Rect2(ListX, ListY + (row * RowH), ListW, RowH - 2f);
            bool selected = index == _selectedIndex;
            bool hovered = index == _hoverIndex;
            bool isCurrent = index == current;
            bool isTarget = index == target;

            Color fill = selected
                ? StationHubUiTheme.WithAlpha(StationHubUiTheme.Highlight, 0.9f)
                : isCurrent ? StationHubUiTheme.CardBg : StationHubUiTheme.ChoiceBg;
            DrawRect(rect, fill);
            Color border = selected ? StationHubUiTheme.Green : hovered ? StationHubUiTheme.Cyan : StationHubUiTheme.DimBorder;
            DrawRect(rect, border, false, selected ? 2f : 1f);

            // Код палубы в «шахматном» бейдже.
            var badge = new Rect2(rect.Position + new Vector2(3f, 2f), new Vector2(22f, RowH - 6f));
            DrawRect(badge, isCurrent ? StationHubUiTheme.ActiveBg : StationHubUiTheme.InsetBg);
            DrawRect(badge, isCurrent ? StationHubUiTheme.Green : StationHubUiTheme.DimBorder, false, 1f);
            DrawString(font, new Vector2(badge.Position.X, badge.Position.Y + 12f), stop.Code, HorizontalAlignment.Center, badge.Size.X, RowFont, isCurrent ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);

            string theme = stop.IsSecret ? "СКРЫТА" : stop.ThemeLabel;
            string line = $"{stop.Name} · {theme} · КОМНАТ {stop.RoomIds.Count}";
            line = StationHubUiTheme.FitSingleLine(font, line, ListW - 160f, RowFont);
            DrawString(font, new Vector2(badge.Position.X + badge.Size.X + 6f, rect.Position.Y + 12f), line, HorizontalAlignment.Left, -1f, RowFont, isCurrent ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);

            string marker = isCurrent ? "• ЗДЕСЬ" : isTarget ? "→ ЦЕЛЬ" : string.Empty;
            if (marker.Length > 0)
            {
                float markerWidth = font.GetStringSize(marker, HorizontalAlignment.Left, -1f, SmallFont).X;
                Color markerColor = isTarget ? StationHubUiTheme.Orange : StationHubUiTheme.Green;
                DrawString(font, new Vector2(rect.Position.X + rect.Size.X - markerWidth - 5f, rect.Position.Y + 12f), marker, HorizontalAlignment.Left, -1f, SmallFont, markerColor);
            }
        }
    }

    private void DrawScrollBar()
    {
        if (_plan is null || _plan.Decks.Count <= VisibleRows)
        {
            return;
        }

        var track = new Rect2(ListX + ListW - 5f, ListY, 3f, VisibleRows * RowH);
        DrawRect(track, StationHubUiTheme.InsetBg);
        float ratio = VisibleRows / (float)_plan.Decks.Count;
        float height = Mathf.Max(12f, track.Size.Y * ratio);
        float maxScroll = _plan.Decks.Count - VisibleRows;
        float t = maxScroll <= 0 ? 0f : _scroll / (float)maxScroll;
        var thumb = new Rect2(track.Position.X, track.Position.Y + ((track.Size.Y - height) * t), track.Size.X, height);
        DrawRect(thumb, StationHubUiTheme.Green);
    }
}