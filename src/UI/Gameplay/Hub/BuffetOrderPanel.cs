using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation.Buffet;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>Запрос заказа буфета от панели интегратору: позиция меню и режим «здесь/с собой».</summary>
/// <param name="ItemId">Стабильный id позиции меню (<see cref="BarMenu"/>: 0..4).</param>
/// <param name="Takeaway"><see langword="true"/> — «с собой», <see langword="false"/> — «здесь».</param>
public sealed record BarOrderRequest(int ItemId, bool Takeaway);

/// <summary>
/// Модальная панель заказа буфета «Усталый штурман» в PS1-стиле (640×480): пять позиций с ценами,
/// переключатель «здесь / с собой» для выбранной позиции, строка кредитов/запаса «с собой»,
/// реплика бармена или отказ и подсказки управления.
/// </summary>
/// <remarks>
/// <para>
/// Панель не меняет кредиты и снимок сама: по <c>Enter/Space</c> она поднимает
/// <see cref="OrderRequested"/> с <see cref="BarOrderRequest"/>, а интегратор (контроллер хаба)
/// либо отправляет <c>BarOrderCommand</c> в ядро, либо списывает кредиты предрейсового кошелька
/// и обновляет панель через <see cref="UpdateState"/> / <see cref="SetNotice"/>.
/// </para>
/// <para>
/// Управление: <c>W/S</c> или <c>↑/↓</c> — выбор блюда; <c>A/D</c> или <c>←/→</c> — «здесь/с собой»;
/// <c>Enter/Space/E</c> — заказать; <c>Esc</c> — назад; <c>1–5</c> — выбрать блюдо; мышь — наведение,
/// клик по строке выбирает/заказывает, клик по кнопке режима переключает «здесь/с собой»; ПКМ/долгий
/// тап — назад; тап по строке/кнопке — как клик. Пока панель открыта, она перехватывает ввод и помечает события обработанными.
/// </para>
/// </remarks>
public partial class BuffetOrderPanel : Control, IUiHandTarget
{
    private const float PanelX = 18f;
    private const float PanelY = 30f;
    private const float PanelW = 604f;
    private const float PanelH = 426f;
    private const float HeaderTitleBaseline = 24f;
    private const float DividerRelY = 32f;
    private const float SummaryRelY = 48f;
    private const float RowsRelTop = 58f;
    private const float RowHeight = 44f;
    private const float RowGap = 3f;
    private const float RowInsetX = 12f;
    private const float FeedbackRelTop = 298f;
    private const float FeedbackHeight = 68f;
    private const float ModeWidth = 92f;
    private const float ModeHeight = 22f;
    private const float ModeGap = 6f;
    private const int TitleFont = 15;
    private const int InfoFont = 11;
    private const int RowFont = 12;
    private const int RowSmallFont = 10;
    private const int ModeFont = 10;
    private const int FeedbackFont = 11;
    private const int FooterFont = 9;
    private const int FeedbackMaxLines = 3;
    private const int MaxItems = 5;

    private static readonly Color ModeOnBg = StationHubUiTheme.WithAlpha(StationHubUiTheme.Orange, 0.88f);
    private static readonly Color ModeOnText = new(0.06f, 0.045f, 0.03f, 1f);
    private const string DefaultFeedback = "Выбери блюдо и режим: «здесь» — выпить на месте, «с собой» — забрать в запас.";
    private const string FooterHint = "W/S или ↑/↓ — блюдо · A/D или ←/→ — здесь/с собой · Enter/Space — заказать · Esc — назад";

    private readonly Rect2[] _rowRects = new Rect2[MaxItems];
    private Rect2 _hereRect;
    private Rect2 _takeawayRect;
    private bool _isOpen;
    private int _selected;
    private bool _takeaway;
    private double _credits;
    private BuffetSnapshot _buffet = BuffetSnapshot.Empty;
    private string _notice = string.Empty;
    private bool _noticeWarning;
    private ulong _openedFrame;
    private readonly PointerGestureTracker _touch = new();
    private int _generation;
    private string _fittedNotice = string.Empty;

    /// <summary>Игрок подтвердил заказ (позиция + режим); панель остаётся открытой.</summary>
    public event Action<BarOrderRequest>? OrderRequested;

    /// <summary>Панель закрыта (<c>Esc</c>, <see cref="Close"/> или кнопка «назад»).</summary>
    public event Action? Closed;

    /// <summary>Открыта ли панель в данный момент.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Индекс выбранной позиции меню (0..4).</summary>
    public int SelectedIndex => _selected;

    /// <summary>Выбран ли режим «с собой» для текущей позиции (для борща всегда <see langword="false"/>).</summary>
    public bool TakeawaySelected => _takeaway;

    /// <summary>Отображаемый баланс кредитов.</summary>
    public double Credits => _credits;

    /// <summary>Текущий снимок буфета (счётчики смены и запас «с собой»).</summary>
    public BuffetSnapshot Buffet => _buffet;

    /// <summary>Текущая строка обратной связи (реплика бармена или отказ).</summary>
    public string Notice => _notice;

    /// <summary><see langword="true"/> — строка обратной связи является отказом/предупреждением.</summary>
    public bool NoticeWarning => _noticeWarning;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>
    /// Открывает панель заказа: выбор на первой позиции, режим «здесь», заданные кредиты и снимок буфета.
    /// Повторный вызов переоткрывает панель без события <see cref="Closed"/>.
    /// </summary>
    /// <param name="credits">Текущие кредиты (предрейсовый кошелёк или снимок ядра).</param>
    /// <param name="buffet">Снимок буфета для счётчиков и запаса «с собой»; <see langword="null"/> — пустой.</param>
    /// <param name="notice">Необязательная стартовая реплика/отказ.</param>
    /// <param name="noticeWarning">Считать ли стартовую реплику предупреждением.</param>
    public void Open(double credits, BuffetSnapshot? buffet = null, string? notice = null, bool noticeWarning = false)
    {
        _generation++;
        _selected = 0;
        _takeaway = false;
        _credits = credits;
        _buffet = buffet ?? BuffetSnapshot.Empty;
        _notice = notice ?? string.Empty;
        _noticeWarning = noticeWarning;
        _fittedNotice = string.Empty;
        _touch.Reset();
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает панель и вызывает <see cref="Closed"/> (повторный вызов — no-op).</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _generation++;
        _isOpen = false;
        Visible = false;
        _notice = string.Empty;
        _noticeWarning = false;
        _fittedNotice = string.Empty;
        _touch.Reset();
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>Обновляет кредиты, снимок буфета и (опционально) строку обратной связи без сброса выбора.</summary>
    /// <param name="credits">Новый баланс кредитов.</param>
    /// <param name="buffet">Новый снимок буфета; <see langword="null"/> — пустой.</param>
    /// <param name="notice">Новая строка обратной связи; <see langword="null"/> — оставить прежнюю.</param>
    /// <param name="noticeWarning">Предупреждение ли это.</param>
    public void UpdateState(double credits, BuffetSnapshot? buffet, string? notice = null, bool noticeWarning = false)
    {
        _credits = credits;
        _buffet = buffet ?? BuffetSnapshot.Empty;
        if (notice is not null)
        {
            _notice = notice;
            _noticeWarning = noticeWarning;
            _fittedNotice = string.Empty;
        }

        QueueRedraw();
    }

    /// <summary>Задаёт строку обратной связи (реплика бармена или отказ).</summary>
    /// <param name="text">Текст; пустая строка/<see langword="null"/> скрывают реплику.</param>
    /// <param name="warning"><see langword="true"/> — отказ/предупреждение (красноватый акцент).</param>
    public void SetNotice(string? text, bool warning = false)
    {
        _notice = text ?? string.Empty;
        _noticeWarning = warning;
        _fittedNotice = string.Empty;
        QueueRedraw();
    }

    /// <summary>Выбирает позицию меню по индексу (0..4); для борща режим «с собой» сбрасывается на «здесь».</summary>
    /// <param name="index">Индекс позиции.</param>
    public void Select(int index)
    {
        int clamped = Math.Clamp(index, 0, MaxItems - 1);
        BarMenuItem? item = BarMenu.Find(clamped);
        bool changed = clamped != _selected;
        _selected = clamped;
        if (item is not null && !item.TakeawayAllowed && _takeaway)
        {
            _takeaway = false;
            changed = true;
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

    /// <summary>Переводит выбор на следующую позицию по кругу.</summary>
    public void SelectNext() => Select((_selected + 1) % MaxItems);

    /// <summary>Переводит выбор на предыдущую позицию по кругу.</summary>
    public void SelectPrevious() => Select((_selected - 1 + MaxItems) % MaxItems);

    /// <summary>
    /// Переключает режим текущей позиции «здесь ↔ с собой». Для борща «Орбита» остаётся «здесь»
    /// и показывается дружелюбный отказ.
    /// </summary>
    public void ToggleTakeaway() => SetTakeaway(!_takeaway);

    /// <summary>Задаёт режим текущей позиции; «с собой» для борща запрещено.</summary>
    /// <param name="takeaway"><see langword="true"/> — «с собой».</param>
    public void SetTakeaway(bool takeaway)
    {
        if (!_isOpen)
        {
            return;
        }

        BarMenuItem? item = BarMenu.Find(_selected);
        if (takeaway && item is not null && !item.TakeawayAllowed)
        {
            _takeaway = false;
            SetNotice("Борщ «Орбита» — только здесь. В скафандре борщ — это уже вызов.", true);
            return;
        }

        if (_takeaway != takeaway)
        {
            _takeaway = takeaway;
            QueueRedraw();
        }
    }

    /// <summary>
    /// Подтверждает текущий выбор: поднимает <see cref="OrderRequested"/> с позицией и режимом.
    /// Панель не меняет кредиты сама и остаётся открытой.
    /// </summary>
    /// <returns><see langword="true"/>, если запрос отправлен; <see langword="false"/>, если панель закрыта.</returns>
    public bool Confirm()
    {
        if (!_isOpen)
        {
            return false;
        }

        BarMenuItem? item = BarMenu.Find(_selected);
        if (item is null)
        {
            return false;
        }

        if (_takeaway && !item.TakeawayAllowed)
        {
            _takeaway = false;
            SetNotice("Борщ «Орбита» — только здесь. В скафандре борщ — это уже вызов.", true);
            return false;
        }

        OrderRequested?.Invoke(new BarOrderRequest(_selected, _takeaway));
        return true;
    }

    /// <summary>Обрабатывает клавишу, как если бы её нажал игрок (для хоста и синтетических тестов).</summary>
    /// <param name="key">Клавиша Godot.</param>
    public void HandleKey(Key key)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (key)
        {
            case Key.Escape:
                Close();
                return;
            case Key.Up:
            case Key.W:
                SelectPrevious();
                return;
            case Key.Down:
            case Key.S:
                SelectNext();
                return;
            case Key.Left:
            case Key.A:
            case Key.Right:
            case Key.D:
            case Key.Tab:
                ToggleTakeaway();
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
            case Key.E:
                Confirm();
                return;
            case Key.Key1:
            case Key.Kp1:
                Select(0);
                return;
            case Key.Key2:
            case Key.Kp2:
                Select(1);
                return;
            case Key.Key3:
            case Key.Kp3:
                Select(2);
                return;
            case Key.Key4:
            case Key.Kp4:
                Select(3);
                return;
            case Key.Key5:
            case Key.Kp5:
                Select(4);
                return;
        }
    }

    /// <summary>Обрабатывает каноническое действие роутера (клавиатура и геймпад).</summary>
    /// <param name="action">Действие ввода.</param>
    public void HandleAction(InputAction action)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (action)
        {
            case InputAction.UiBack:
            case InputAction.UiPause:
                Close();
                return;
            case InputAction.UiUp:
                SelectPrevious();
                return;
            case InputAction.UiDown:
                SelectNext();
                return;
            case InputAction.UiLeft:
            case InputAction.UiRight:
                ToggleTakeaway();
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                Confirm();
                return;
            case InputAction.DialogueChoice1:
                Select(0);
                return;
            case InputAction.DialogueChoice2:
                Select(1);
                return;
            case InputAction.DialogueChoice3:
                Select(2);
                return;
            case InputAction.DialogueChoice4:
                Select(3);
                return;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            _touch.Reset();
            return;
        }

        HandleActions();
        if (!_isOpen)
        {
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            Close();
        }
    }

    private void HandleActions()
    {
        if (!_isOpen)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            Close();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            SelectNext();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            SelectPrevious();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiLeft) || Controls.PressedOnce(InputAction.UiRight))
        {
            ToggleTakeaway();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            Confirm();
        }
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

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
            PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
            if (gesture is { } value)
            {
                if (value.Kind == PointerGestureKind.Tap)
                {
                    HandleClick(new Vector2(value.X, value.Y));
                }
                else if (value.Kind == PointerGestureKind.LongPress)
                {
                    Close();
                }
            }

            ConsumeInput();
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            // Синтетические/служебные события при захвате/освобождении мыши имеют нулевое смещение
            // и не должны перебивать выбор с клавиатуры.
            if (motion.Relative.LengthSquared() > 0.01f)
            {
                int hit = HitTestRow(PointerGestureTracker.ToLocal(this, motion.Position));
                if (hit >= 0 && hit != _selected)
                {
                    Select(hit);
                }
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleClick(PointerGestureTracker.ToLocal(this, button.Position));
                ConsumeInput();
            }
            else if (button.ButtonIndex == MouseButton.Right)
            {
                Close();
                ConsumeInput();
            }

            return;
        }

        if (@event is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    private void HandleClick(Vector2 position)
    {
        if (_takeawayRect.HasPoint(position))
        {
            SetTakeaway(true);
            return;
        }

        if (_hereRect.HasPoint(position))
        {
            SetTakeaway(false);
            return;
        }

        int hit = HitTestRow(position);
        if (hit < 0)
        {
            return;
        }

        if (hit == _selected)
        {
            Confirm();
        }
        else
        {
            Select(hit);
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible)
        {
            return false;
        }

        Vector2 position = PointerGestureTracker.ToLocal(this, localPosition);
        if (_takeawayRect.HasPoint(position))
        {
            // «С СОБОЙ» недоступно для блюд «только здесь»: там стрелка.
            BarMenuItem? item = BarMenu.Find(_selected);
            return item is null || item.TakeawayAllowed;
        }

        return _hereRect.HasPoint(position) || HitTestRow(position) >= 0;
    }

    private int HitTestRow(Vector2 position)
    {
        for (int i = 0; i < MaxItems; i++)
        {
            if (_rowRects[i].HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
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
            size = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, size), StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, StationHubUiTheme.Orange, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.35f),
            false,
            1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;
        float h = panel.Size.Y;
        float innerW = w - (RowInsetX * 2f);

        string title = "БУФЕТ «УСТАЛЫЙ ШТУРМАН» · ЗАКАЗ";
        DrawString(
            font,
            new Vector2(x + 14f, y + HeaderTitleBaseline),
            StationHubUiTheme.FitSingleLine(font, title, innerW - 190f, TitleFont),
            HorizontalAlignment.Left,
            innerW - 190f,
            TitleFont,
            StationHubUiTheme.Orange);

        string credits = "КРЕДИТЫ: " + StationHubUiTheme.Integer(_credits) + " кр";
        DrawString(
            font,
            new Vector2(x + w - 14f - 180f, y + HeaderTitleBaseline),
            credits,
            HorizontalAlignment.Right,
            180f,
            InfoFont,
            StationHubUiTheme.Cyan);

        DrawLine(
            new Vector2(x + 10f, y + DividerRelY),
            new Vector2(x + w - 10f, y + DividerRelY),
            StationHubUiTheme.DimBorder,
            1f);

        string summary = BuildSummaryLine();
        DrawString(
            font,
            new Vector2(x + 14f, y + SummaryRelY),
            StationHubUiTheme.FitSingleLine(font, summary, innerW, RowSmallFont),
            HorizontalAlignment.Left,
            innerW,
            RowSmallFont,
            StationHubUiTheme.TextDim);

        // Строки меню.
        for (int i = 0; i < MaxItems; i++)
        {
            BarMenuItem item = BarMenu.Items[i];
            float rowY = y + RowsRelTop + (i * (RowHeight + RowGap));
            var row = new Rect2(x + RowInsetX, rowY, innerW, RowHeight);
            _rowRects[i] = row;
            bool selected = i == _selected;

            DrawRect(row, selected ? StationHubUiTheme.Highlight : StationHubUiTheme.ChoiceBg);
            DrawRect(
                row,
                selected ? StationHubUiTheme.Orange : StationHubUiTheme.WithAlpha(StationHubUiTheme.DimBorder, 0.65f),
                false,
                selected ? 1.5f : 1f);
            if (selected)
            {
                DrawRect(new Rect2(row.Position.X, row.Position.Y, 3f, row.Size.Y), StationHubUiTheme.Orange);
            }

            string marker = selected ? "▸" : " ";
            string label = $"{marker} {i + 1}. {item.Name}";
            float nameWidth = row.Size.X - 24f - 300f;
            DrawString(
                font,
                new Vector2(row.Position.X + 10f, row.Position.Y + 17f),
                StationHubUiTheme.FitSingleLine(font, label, nameWidth, RowFont),
                HorizontalAlignment.Left,
                nameWidth,
                RowFont,
                selected ? StationHubUiTheme.Orange.Lerp(StationHubUiTheme.TextMain, 0.3f) : StationHubUiTheme.TextMain);

            string description = item.Description;
            DrawString(
                font,
                new Vector2(row.Position.X + 22f, row.Position.Y + 34f),
                StationHubUiTheme.FitSingleLine(font, description, nameWidth, RowSmallFont),
                HorizontalAlignment.Left,
                nameWidth,
                RowSmallFont,
                StationHubUiTheme.TextDim);

            string price = item.PriceCredits.ToString(CultureInfo.InvariantCulture) + " кр";
            DrawString(
                font,
                new Vector2(row.Position.X + 300f, row.Position.Y + 17f),
                price,
                HorizontalAlignment.Right,
                74f,
                RowFont,
                StationHubUiTheme.Yellow);

            // Кнопки режима для выбранной строки (у остальных — бейдж доступного режима).
            float modeX = row.Position.X + row.Size.X - 12f - (ModeWidth * 2f) - ModeGap;
            float modeY = row.Position.Y + ((RowHeight - ModeHeight) * 0.5f);
            if (selected)
            {
                _hereRect = new Rect2(modeX, modeY, ModeWidth, ModeHeight);
                _takeawayRect = new Rect2(modeX + ModeWidth + ModeGap, modeY, ModeWidth, ModeHeight);
                DrawModeButton(font, _hereRect, "ЗДЕСЬ", !_takeaway, enabled: true);
                DrawModeButton(font, _takeawayRect, item.TakeawayAllowed ? "С СОБОЙ" : "НЕЛЬЗЯ", _takeaway && item.TakeawayAllowed, item.TakeawayAllowed);
            }
            else
            {
                string badge = item.TakeawayAllowed ? "ЗДЕСЬ · С СОБОЙ" : "ТОЛЬКО ЗДЕСЬ";
                DrawString(
                    font,
                    new Vector2(modeX, row.Position.Y + 26f),
                    badge,
                    HorizontalAlignment.Center,
                    (ModeWidth * 2f) + ModeGap,
                    ModeFont,
                    item.TakeawayAllowed ? StationHubUiTheme.TextDim : StationHubUiTheme.WithAlpha(StationHubUiTheme.Yellow, 0.75f));
            }
        }

        // Блок реплики бармена / отказа.
        var feedback = new Rect2(x + RowInsetX, y + FeedbackRelTop, innerW, FeedbackHeight);
        DrawRect(feedback, StationHubUiTheme.InsetBg);
        Color feedbackAccent = _noticeWarning
            ? StationHubUiTheme.Red
            : (_notice.Length > 0 ? StationHubUiTheme.Green : StationHubUiTheme.DimBorder);
        DrawRect(feedback, StationHubUiTheme.WithAlpha(feedbackAccent, 0.7f), false, 1f);
        string noticeText = _notice.Length > 0 ? _notice : DefaultFeedback;
        if (_notice.Length == 0 || _fittedNotice.Length == 0)
        {
            string fitted = StationHubUiTheme.FitMultiline(
                font,
                noticeText,
                feedback.Size.X - 20f,
                FeedbackFont,
                FeedbackMaxLines,
                out _);
            if (_notice.Length > 0)
            {
                _fittedNotice = fitted;
            }

            noticeText = fitted;
        }

        DrawMultilineString(
            font,
            new Vector2(feedback.Position.X + 10f, feedback.Position.Y + 18f),
            noticeText,
            HorizontalAlignment.Left,
            feedback.Size.X - 20f,
            FeedbackFont,
            FeedbackMaxLines,
            _noticeWarning ? new Color(1f, 0.68f, 0.62f, 1f) : StationHubUiTheme.TextMain);

        DrawString(
            font,
            new Vector2(x + 14f, y + h - 9f),
            StationHubUiTheme.FitSingleLine(font, FooterHint, w - 28f, FooterFont),
            HorizontalAlignment.Left,
            w - 28f,
            FooterFont,
            StationHubUiTheme.TextDim);
    }

    private void DrawModeButton(Font font, Rect2 rect, string label, bool active, bool enabled)
    {
        Color border = enabled
            ? (active ? StationHubUiTheme.Orange : StationHubUiTheme.WithAlpha(StationHubUiTheme.Orange, 0.55f))
            : StationHubUiTheme.WithAlpha(StationHubUiTheme.DimBorder, 0.6f);
        DrawRect(rect, active ? ModeOnBg : StationHubUiTheme.ChoiceBg);
        DrawRect(rect, border, false, active ? 1.5f : 1f);
        Color textColor = active
            ? ModeOnText
            : (enabled ? StationHubUiTheme.TextMain : StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.65f));
        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y + 15f),
            label,
            HorizontalAlignment.Center,
            rect.Size.X,
            ModeFont,
            textColor);
    }

    private string BuildSummaryLine()
    {
        var builder = new StringBuilder(96);
        builder.Append("Здесь: ");
        builder.Append(_buffet.OrdersHere.ToString(CultureInfo.InvariantCulture));
        builder.Append(" · С собой: ");
        builder.Append(_buffet.OrdersTakeaway.ToString(CultureInfo.InvariantCulture));
        builder.Append(" · Потрачено: ");
        builder.Append(StationHubUiTheme.Integer(_buffet.SpentCredits));
        builder.Append(" кр · В запасе: ");
        bool any = false;
        for (int i = 0; i < MaxItems; i++)
        {
            int count = _buffet.TakeawayItems.TryGetValue(i, out int value) ? value : 0;
            if (count <= 0)
            {
                continue;
            }

            if (any)
            {
                builder.Append(", ");
            }

            builder.Append(BarMenu.Items[i].ShortName);
            builder.Append(" ×");
            builder.Append(count.ToString(CultureInfo.InvariantCulture));
            any = true;
        }

        if (!any)
        {
            builder.Append("пусто");
        }

        return builder.ToString();
    }
}
