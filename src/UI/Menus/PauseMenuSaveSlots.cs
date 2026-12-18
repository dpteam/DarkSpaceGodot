using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>Режим панели слотов: запись или чтение.</summary>
public enum SaveSlotsMode
{
    /// <summary>Запись в ручные слоты и быстрое сохранение.</summary>
    Save,

    /// <summary>Чтение любого слота (ручные, быстрое, авто).</summary>
    Load,
}

/// <summary>
/// PS1-панель слотов сохранений (640×480): список ручных/быстрых/автослотов с метаданными,
/// превью выбранного слота и подтверждением перезаписи/загрузки.
/// </summary>
/// <remarks>
/// <para>
/// Панель ничего не пишет и не читает сама: она рисует переданные <see cref="SaveSlotMetadata"/>
/// и поднимает <see cref="SlotActivated"/>, а решение и ввод-вывод выполняет вид полёта или
/// главное меню. Контекст ввода (<see cref="InputContext.Pause"/> или
/// <see cref="InputContext.MenuModal"/>) поднимает и снимает вызывающий.
/// </para>
/// <para>
/// Управление: W/S/↑/↓/D-pad — выбор, Enter/Space/A — действие, Esc/B — назад/закрыть,
/// мышь и тап по строке (в т.ч. тач). Перезапись ручного слота и загрузка требуют подтверждения.
/// </para>
/// </remarks>
public partial class SaveSlotsPanel : Control, IUiHandTarget
{
    private const float PanelWidth = 560f;
    private const float HeaderHeight = 66f;
    private const float RowHeight = 25f;
    private const float RowGap = 2f;
    private const float RowInset = 12f;
    private const float PreviewHeight = 78f;
    private const float PreviewGap = 8f;
    private const float FooterHeight = 28f;
    private const float ConfirmHeight = 150f;
    private const float ConfirmHoldSeconds = (float)DangerCooldown.StandardDurationSeconds;

    private const int TitleFontSize = 16;
    private const int SubtitleFontSize = 9;
    private const int RowFontSize = 11;
    private const int RowDetailFontSize = 9;
    private const int PreviewFontSize = 9;
    private const int FooterFontSize = 9;
    private const int ConfirmTitleFontSize = 12;
    private const int ConfirmFontSize = 10;

    private static readonly Color ItemBg = new(0.02f, 0.03f, 0.05f, 0.9f);
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color Backdrop = new(0.0f, 0.0f, 0.0f, 0.66f);

    private readonly List<SaveSlotMetadata> _slots = new();
    private readonly PointerGestureTracker _touch = new();
    private SaveSlotsMode _mode = SaveSlotsMode.Load;
    private SaveDecision _decision = SaveDecision.Allow;
    private string _note = string.Empty;
    private int _selected;
    private bool _open;
    private bool _confirming;
    private int _confirmHover = -1;
    private bool _busy;
    private readonly DangerCooldown _confirmCooldown = new();
    private float _animTime;
    private bool _confirmMouseHeld;
    private bool _confirmTouchHeld;

    /// <summary>Панель открыта логически.</summary>
    public bool IsOpen => _open;

    /// <summary>Текущий режим панели.</summary>
    public SaveSlotsMode Mode => _mode;

    /// <summary>Игрок выбрал слот (после подтверждения для загрузки/перезаписи).</summary>
    public event Action<SaveSlotId>? SlotActivated;

    /// <summary>Игрок закрыл панель (Esc/B/тап «назад»).</summary>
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

    /// <summary>
    /// Открывает панель в нужном режиме с готовым списком слотов.
    /// </summary>
    /// <param name="mode">Запись или чтение.</param>
    /// <param name="slots">Метаданные слотов в порядке отображения.</param>
    /// <param name="decision">Разрешение на запись (для режима записи).</param>
    /// <param name="selectedSlot">Слот, на котором стоит курсор (может отсутствовать в списке).</param>
    public void Open(
        SaveSlotsMode mode,
        IReadOnlyList<SaveSlotMetadata> slots,
        SaveDecision decision = default,
        SaveSlotId? selectedSlot = null)
    {
        _mode = mode;
        _decision = decision.Message is null ? SaveDecision.Allow : decision;
        _note = _decision.Allowed ? string.Empty : _decision.Message;
        _confirming = false;
        _confirmHover = -1;
        _busy = false;
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        _animTime = 0f;
        SetSlots(slots);

        _selected = 0;
        if (selectedSlot is { } wanted)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Slot.Equals(wanted))
                {
                    _selected = i;
                    break;
                }
            }
        }

        _open = true;
        _touch.Reset();
        Visible = true;
        // Enter/Esc, которыми открыли панель, не должны «протечь» в первый пункт панели.
        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        QueueRedraw();
    }

    /// <summary>Заменяет список слотов (после записи или перечитывания каталога).</summary>
    /// <param name="slots">Новые метаданные.</param>
    public void SetSlots(IReadOnlyList<SaveSlotMetadata> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        _slots.Clear();
        foreach (SaveSlotMetadata slot in slots)
        {
            _slots.Add(slot);
        }

        if (_selected >= _slots.Count)
        {
            _selected = Math.Max(0, _slots.Count - 1);
        }

        QueueRedraw();
    }

    /// <summary>Строка-подсказка в футере (результат записи, ошибка диска).</summary>
    /// <param name="note">Текст; пустая строка убирает подсказку.</param>
    public void SetNote(string note)
    {
        _note = note ?? string.Empty;
        QueueRedraw();
    }

    /// <summary>Обновляет политику записи (например, после смены фазы посадки).</summary>
    /// <param name="decision">Новое решение политики.</param>
    public void SetDecision(SaveDecision decision)
    {
        _decision = decision;
        QueueRedraw();
    }

    /// <summary>Блокирует ввод на время записи/чтения (файлы на диске не терпят двойных кликов).</summary>
    /// <param name="busy">Идёт операция.</param>
    public void SetBusy(bool busy)
    {
        _busy = busy;
        QueueRedraw();
    }

    /// <summary>Скрывает панель (без событий).</summary>
    public void Close()
    {
        if (!_open)
        {
            Visible = false;
            return;
        }

        _open = false;
        _confirming = false;
        _busy = false;
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        _touch.Reset();
        Visible = false;
        UiPortalTransition.ReleaseFocusInside(this);
        // Возврат в паузу/меню: тот же Esc не должен закрыть и родительскую панель.
        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        AudioDirector.PlayUi(UiCue.PanelClose);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open || !Visible)
        {
            _touch.Reset();
            return;
        }

        if (_busy)
        {
            QueueRedraw();
            return;
        }

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        _animTime += dt;

        PointerGestureEvent? gesture = _touch.Poll(PointerGestureTracker.NowMs);
        if (gesture is { Kind: PointerGestureKind.LongPress })
        {
            HandleBack();
            return;
        }

        if (_confirming)
        {
            if (Controls.PressedOnce(InputAction.UiPause) || Controls.PressedOnce(InputAction.UiBack))
            {
                CancelConfirm();
                return;
            }

            bool held = IsConfirmHeld();
            if (held)
            {
                if (!_confirmCooldown.IsActive)
                {
                    _confirmCooldown.Begin(ConfirmHoldSeconds);
                    AudioDirector.PlayUi(UiCue.Click, -6f);
                }

                if (_confirmCooldown.Advance(dt, held: true))
                {
                    ExecuteConfirmYes();
                    return;
                }
            }
            else if (_confirmCooldown.IsActive)
            {
                _confirmCooldown.Cancel();
                AudioDirector.PlayUi(UiCue.Back, -8f);
            }

            QueueRedraw();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiPause) || Controls.PressedOnce(InputAction.UiBack))
        {
            CloseRequested?.Invoke();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveSelection(-1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveSelection(1);
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            ActivateSelected();
            return;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible || _busy)
        {
            return;
        }

        if (@event is InputEventScreenTouch confirmTouch && _confirming)
        {
            Vector2 confirmLocal = PointerGestureTracker.ToLocal(this, confirmTouch.Position);
            if (confirmTouch.Pressed)
            {
                if (GetConfirmRect(true).ExpandToTouch().HasPoint(confirmLocal))
                {
                    _confirmTouchHeld = true;
                    GetViewport().SetInputAsHandled();
                }
                else if (GetConfirmRect(false).ExpandToTouch().HasPoint(confirmLocal))
                {
                    CancelConfirm();
                    GetViewport().SetInputAsHandled();
                }
            }
            else if (_confirmTouchHeld)
            {
                _confirmTouchHeld = false;
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_confirming || @event is not (InputEventScreenTouch or InputEventScreenDrag))
        {
            return;
        }

        Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        switch (gesture?.Kind)
        {
            case PointerGestureKind.Tap:
                GetViewport().SetInputAsHandled();
                HandlePointerTap(new Vector2(gesture.Value.X, gesture.Value.Y));
                break;
            case PointerGestureKind.LongPress:
                GetViewport().SetInputAsHandled();
                HandleBack();
                break;
            case PointerGestureKind.DragBegin:
            case PointerGestureKind.Drag:
            case PointerGestureKind.DragEnd:
            case PointerGestureKind.Cancel:
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || !Visible || _busy || PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
            {
                if (_confirming)
                {
                    UpdateConfirmHover(motion.Position);
                    return;
                }

                if (motion.Relative.LengthSquared() < 0.01f)
                {
                    return;
                }

                int hovered = HitTestRow(motion.Position);
                if (hovered >= 0 && hovered != _selected)
                {
                    _selected = hovered;
                    AudioDirector.PlayUi(UiCue.Hover, -6f);
                    QueueRedraw();
                }

                break;
            }

            case InputEventMouseButton button:
            {
                if (button.ButtonIndex == MouseButton.Left && !button.Pressed)
                {
                    if (_confirmMouseHeld)
                    {
                        _confirmMouseHeld = false;
                        AcceptEvent();
                    }

                    return;
                }

                if (!button.Pressed)
                {
                    return;
                }

                if (button.ButtonIndex == MouseButton.Right)
                {
                    AcceptEvent();
                    HandleBack();
                    return;
                }

                if (button.ButtonIndex != MouseButton.Left)
                {
                    return;
                }

                AcceptEvent();
                if (_confirming)
                {
                    if (GetConfirmRect(true).Grow(4f).HasPoint(button.Position))
                    {
                        _confirmMouseHeld = true;
                    }
                    else if (GetConfirmRect(false).Grow(4f).HasPoint(button.Position))
                    {
                        CancelConfirm();
                    }

                    return;
                }

                int index = HitTestRow(button.Position);
                if (index >= 0)
                {
                    _selected = index;
                    ActivateSelected();
                }

                break;
            }
        }
    }

    private void HandleBack()
    {
        if (_confirming)
        {
            CancelConfirm();
            return;
        }

        CloseRequested?.Invoke();
    }

    private void HandlePointerTap(Vector2 position)
    {
        if (_confirming)
        {
            return;
        }

        int index = HitTestRow(position);
        if (index >= 0)
        {
            _selected = index;
            ActivateSelected();
        }
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void MoveSelection(int delta)
    {
        if (_slots.Count == 0)
        {
            return;
        }

        int next = ((_selected + delta) % _slots.Count + _slots.Count) % _slots.Count;
        if (next == _selected)
        {
            return;
        }

        _selected = next;
        AudioDirector.PlayUi(UiCue.Hover);
        QueueRedraw();
    }

    private void ActivateSelected()
    {
        if (_selected < 0 || _selected >= _slots.Count)
        {
            return;
        }

        SaveSlotMetadata meta = _slots[_selected];
        if (_mode == SaveSlotsMode.Save)
        {
            if (!_decision.Allowed)
            {
                AudioDirector.PlayUi(UiCue.Denied);
                _note = _decision.Message;
                QueueRedraw();
                return;
            }

            if (SavePolicy.RequiresConfirmationToOverwrite(meta.Slot) && meta.CanLoad)
            {
                BeginConfirm();
                return;
            }

            AudioDirector.PlayUi(UiCue.Confirm);
            SlotActivated?.Invoke(meta.Slot);
            return;
        }

        if (!meta.CanLoad)
        {
            AudioDirector.PlayUi(UiCue.Denied);
            _note = meta.Corrupted
                ? "Слот повреждён: загрузка невозможна (бэкапа нет)."
                : "Слот пуст: загружать нечего.";
            QueueRedraw();
            return;
        }

        BeginConfirm();
    }

    private void BeginConfirm()
    {
        _confirming = true;
        _confirmHover = -1;
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        Controls.RequireRelease(InputAction.UiConfirm);
        AudioDirector.PlayUi(UiCue.Click);
        QueueRedraw();
    }

    private void CancelConfirm()
    {
        _confirming = false;
        _confirmHover = -1;
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        AudioDirector.PlayUi(UiCue.Back);
        QueueRedraw();
    }

    private bool IsConfirmHeld()
    {
        if (Controls.IsPressed(InputAction.UiConfirm))
        {
            return true;
        }

        if (_confirmMouseHeld)
        {
            if (!Godot.Input.IsMouseButtonPressed(MouseButton.Left)
                || !GetConfirmRect(true).Grow(4f).HasPoint(GetLocalMousePosition()))
            {
                _confirmMouseHeld = false;
            }
            else
            {
                return true;
            }
        }

        return _confirmTouchHeld;
    }

    private void ExecuteConfirmYes()
    {
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        if (_selected < 0 || _selected >= _slots.Count)
        {
            CancelConfirm();
            return;
        }

        SaveSlotMetadata meta = _slots[_selected];
        _confirming = false;
        _confirmHover = -1;
        AudioDirector.PlayUi(UiCue.Confirm);
        SlotActivated?.Invoke(meta.Slot);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);

        Rect2 panel = GetPanelRect(size);
        DrawRect(panel, PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.5f),
            false,
            1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;

        DrawString(
            font,
            new Vector2(x + RowInset, y + 24f),
            _mode == SaveSlotsMode.Save ? "СЛОТЫ · СОХРАНИТЬ" : "СЛОТЫ · ЗАГРУЗИТЬ",
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            RunUiFormat.Green);

        string subtitle = _mode == SaveSlotsMode.Save
            ? "F5 — быстрое сохранение · автосейвы пишутся сами"
            : "Enter — загрузить · автолесейвы ротируются, ручные не перезаписываются";
        DrawString(
            font,
            new Vector2(x + RowInset, y + 41f),
            RunUiFormat.FitSingleLine(font, subtitle, w - RowInset * 2f, SubtitleFontSize),
            HorizontalAlignment.Left,
            -1f,
            SubtitleFontSize,
            RunUiFormat.TextDim);

        if (_mode == SaveSlotsMode.Save && !_decision.Allowed)
        {
            DrawString(
                font,
                new Vector2(x + RowInset, y + 56f),
                RunUiFormat.FitSingleLine(font, "СОХРАНЕНИЕ НЕДОСТУПНО: " + _decision.Message, w - RowInset * 2f, SubtitleFontSize),
                HorizontalAlignment.Left,
                -1f,
                SubtitleFontSize,
                RunUiFormat.Red);
        }

        DrawLine(
            new Vector2(x + RowInset, y + HeaderHeight - 8f),
            new Vector2(x + w - RowInset, y + HeaderHeight - 8f),
            RunUiFormat.DimBorder,
            1f);

        if (_confirming)
        {
            DrawConfirmation(font, panel);
        }
        else
        {
            DrawRows(font, panel);
            DrawPreview(font, panel);
        }

        DrawLine(
            new Vector2(x + RowInset, y + panel.Size.Y - FooterHeight),
            new Vector2(x + w - RowInset, y + panel.Size.Y - FooterHeight),
            RunUiFormat.DimBorder,
            1f);
        DrawString(
            font,
            new Vector2(x + RowInset, y + panel.Size.Y - 9f),
            RunUiFormat.FitSingleLine(font, FooterHint(), w - RowInset * 2f, FooterFontSize),
            HorizontalAlignment.Left,
            -1f,
            FooterFontSize,
            _note.Length > 0 ? RunUiFormat.Yellow : RunUiFormat.TextDim);
    }

    private string FooterHint()
    {
        if (_note.Length > 0)
        {
            return _note;
        }

        if (_confirming)
        {
            if (_confirmCooldown.IsActive)
            {
                string busy = DangerButtonFx.BusyLabel("ДЕРЖИТЕ", _confirmCooldown.Percent);
                return KeyboardHints
                    ? busy + " · отпустите/Esc — отмена"
                    : busy + " · отпустите/B — отмена";
            }

            return KeyboardHints
                ? "Удерживайте Enter/Space на «да» 3 с · Esc — нет"
                : "Удерживайте A на «да» 3 с · B — нет";
        }

        if (_busy)
        {
            return "ЧТЕНИЕ/ЗАПИСЬ…";
        }

        return KeyboardHints
            ? "W/S или ↑/↓ — выбор · Enter — выбрать · Esc — назад"
            : "D-pad — выбор · A — выбрать · B — назад";
    }

    private static bool KeyboardHints => Controls.HintDevice == InputDeviceKind.KeyboardMouse;

    private void DrawRows(Font font, Rect2 panel)
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            Rect2 rect = GetRowRect(i, panel);
            SaveSlotMetadata meta = _slots[i];
            bool selected = i == _selected;
            bool dimmed = (_mode == SaveSlotsMode.Save && !_decision.Allowed)
                || (_mode == SaveSlotsMode.Load && !meta.CanLoad);

            DrawRect(rect, selected ? RunUiFormat.Highlight : ItemBg);
            DrawRect(rect, selected ? RunUiFormat.Green : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);

            Color nameColor = dimmed ? RunUiFormat.TextDim : selected ? RunUiFormat.Green : RunUiFormat.TextMain;
            if (meta.Corrupted)
            {
                nameColor = RunUiFormat.Red;
            }

            DrawString(
                font,
                new Vector2(rect.Position.X + 8f, rect.Position.Y + 17f),
                meta.DisplayName,
                HorizontalAlignment.Left,
                -1f,
                RowFontSize,
                nameColor);

            string detail = RowDetail(meta);
            DrawString(
                font,
                new Vector2(rect.Position.X + 118f, rect.Position.Y + 17f),
                RunUiFormat.FitSingleLine(font, detail, rect.Size.X - 126f, RowDetailFontSize),
                HorizontalAlignment.Left,
                -1f,
                RowDetailFontSize,
                dimmed ? RunUiFormat.TextDim : RunUiFormat.Cyan);
        }
    }

    private string RowDetail(SaveSlotMetadata meta)
    {
        if (meta.Corrupted)
        {
            return "ПОВРЕЖДЁН";
        }

        if (!meta.Exists)
        {
            return "пусто";
        }

        string where = meta.StationName.Length > 0
            ? $"{meta.SystemName} · {meta.StationName}"
            : meta.PlanetName.Length > 0 ? $"{meta.SystemName} · {meta.PlanetName}" : meta.SystemName;
        string credits = RunUiFormat.Integer(meta.Credits) + " кр.";
        string shift = meta.ShiftNumber > 0 ? $"смена {meta.ShiftNumber}" : "смена —";
        string stamp = meta.SavedAtUtc == DateTimeOffset.MinValue
            ? string.Empty
            : meta.SavedAtUtc.ToLocalTime().ToString("dd.MM HH:mm", CultureInfo.InvariantCulture);
        // Режим важен при загрузке: креатив вернётся в песочницу, поэтому он первый и не теряется при обрезке.
        string mode = meta.Sandbox ? "КРЕАТИВ · " : string.Empty;
        return string.IsNullOrWhiteSpace(where)
            ? $"{mode}{credits} · {shift} · {stamp}"
            : $"{mode}{where} · {credits} · {shift} · {stamp}";
    }

    private void DrawPreview(Font font, Rect2 panel)
    {
        Rect2 box = GetPreviewRect(panel);
        DrawRect(box, ItemBg);
        DrawRect(box, RunUiFormat.DimBorder, false, 1f);

        if (_selected < 0 || _selected >= _slots.Count)
        {
            return;
        }

        SaveSlotMetadata meta = _slots[_selected];
        float textX = box.Position.X + 8f;
        float lineY = box.Position.Y + 15f;
        const int lineStep = 14;

        if (!meta.Exists)
        {
            DrawString(font, new Vector2(textX, lineY), "ПУСТО — нет сохранения", HorizontalAlignment.Left, -1f,
                PreviewFontSize, RunUiFormat.TextDim);
            DrawString(font, new Vector2(textX, lineY + lineStep), PreviewText(_mode), HorizontalAlignment.Left, -1f,
                PreviewFontSize, RunUiFormat.TextDim);
            return;
        }

        if (meta.Corrupted)
        {
            DrawString(font, new Vector2(textX, lineY), "СЛОТ ПОВРЕЖДЁН", HorizontalAlignment.Left, -1f,
                PreviewFontSize, RunUiFormat.Red);
            DrawString(
                font,
                new Vector2(textX, lineY + lineStep),
                RunUiFormat.FitSingleLine(font, meta.Error ?? "Не читается.", box.Size.X - 16f, PreviewFontSize),
                HorizontalAlignment.Left,
                -1f,
                PreviewFontSize,
                RunUiFormat.TextDim);
            return;
        }

        string location = meta.StationName.Length > 0
            ? $"{meta.SystemName} · {meta.StationName}"
            : meta.PlanetName.Length > 0 ? $"{meta.SystemName} · {meta.PlanetName}" : meta.SystemName;
        string line1 = location.Length > 0 ? location : "в космосе";
        string line2 = $"{RunUiFormat.Integer(meta.Credits)} кр. · " +
            (meta.ShiftNumber > 0 ? $"смена {meta.ShiftNumber}" : "смена —") +
            $" · игровое время {meta.PlayTimeLabel()}";
        string line3 = $"схема v{meta.SchemaVersion} · " +
            (meta.SnapshotFormat.Length > 0 ? meta.SnapshotFormat : "снимок —") +
            (meta.ShortDigest.Length > 0 ? $" · digest {meta.ShortDigest}" : string.Empty);
        string line4 = meta.Reason.Length > 0
            ? $"режим: {meta.ModeLabel} · {meta.Reason}"
            : $"режим: {meta.ModeLabel} · {PreviewText(_mode)}";

        DrawString(
            font,
            new Vector2(textX, lineY),
            RunUiFormat.FitSingleLine(font, line1, box.Size.X - 16f, PreviewFontSize),
            HorizontalAlignment.Left,
            -1f,
            PreviewFontSize,
            RunUiFormat.TextMain);
        DrawString(
            font,
            new Vector2(textX, lineY + lineStep),
            RunUiFormat.FitSingleLine(font, line2, box.Size.X - 16f, PreviewFontSize),
            HorizontalAlignment.Left,
            -1f,
            PreviewFontSize,
            RunUiFormat.Cyan);
        DrawString(
            font,
            new Vector2(textX, lineY + (lineStep * 2)),
            RunUiFormat.FitSingleLine(font, line3, box.Size.X - 16f, PreviewFontSize),
            HorizontalAlignment.Left,
            -1f,
            PreviewFontSize,
            RunUiFormat.TextDim);
        DrawString(
            font,
            new Vector2(textX, lineY + (lineStep * 3)),
            RunUiFormat.FitSingleLine(font, line4, box.Size.X - 16f, PreviewFontSize),
            HorizontalAlignment.Left,
            -1f,
            PreviewFontSize,
            RunUiFormat.TextDim);
    }

    private string PreviewText(SaveSlotsMode mode) => mode == SaveSlotsMode.Save
        ? "Enter — записать сюда"
        : "Выберите слот для загрузки";

    private void DrawConfirmation(Font font, Rect2 panel)
    {
        (string title, string line1, string line2) = ConfirmationText();
        Rect2 box = GetConfirmBoxRect(panel);
        DrawRect(box, ItemBg);
        DrawRect(box, RunUiFormat.Yellow, false, 2f);

        DrawString(
            font,
            new Vector2(box.Position.X + 8f, box.Position.Y + 26f),
            RunUiFormat.FitSingleLine(font, title, box.Size.X - 16f, ConfirmTitleFontSize),
            HorizontalAlignment.Center,
            box.Size.X - 16f,
            ConfirmTitleFontSize,
            RunUiFormat.Yellow);
        DrawString(
            font,
            new Vector2(box.Position.X + 8f, box.Position.Y + 48f),
            RunUiFormat.FitSingleLine(font, line1, box.Size.X - 16f, ConfirmFontSize),
            HorizontalAlignment.Center,
            box.Size.X - 16f,
            ConfirmFontSize,
            RunUiFormat.TextMain);
        DrawString(
            font,
            new Vector2(box.Position.X + 8f, box.Position.Y + 64f),
            RunUiFormat.FitSingleLine(font, line2, box.Size.X - 16f, ConfirmFontSize),
            HorizontalAlignment.Center,
            box.Size.X - 16f,
            ConfirmFontSize,
            RunUiFormat.TextDim);

        Rect2 yes = GetConfirmRect(true);
        Rect2 no = GetConfirmRect(false);
        bool yesHover = _confirmHover == 1;
        bool noHover = _confirmHover == 0;
        bool cooling = _confirmCooldown.IsActive;
        DrawRect(yes, yesHover || cooling ? RunUiFormat.Highlight.Lerp(RunUiFormat.Green, 0.22f) : RunUiFormat.Highlight);
        DrawRect(yes, RunUiFormat.Green, false, yesHover || cooling ? 2f : 1.5f);
        DrawRect(no, noHover ? ItemBg.Lerp(RunUiFormat.Cyan, 0.16f) : ItemBg);
        DrawRect(no, RunUiFormat.Cyan, false, noHover ? 2f : 1f);
        if (cooling)
        {
            DangerButtonFx.DrawCooldownFill(this, yes, _confirmCooldown.Progress01, _animTime, RunUiFormat.Green);
        }

        DrawString(font, new Vector2(yes.Position.X + 4f, yes.Position.Y + 18f),
            cooling ? DangerButtonFx.BusyLabel("ДЕРЖИ", _confirmCooldown.Percent) : "Enter — да",
            HorizontalAlignment.Center, yes.Size.X - 8f, ConfirmFontSize, RunUiFormat.Green);
        DrawString(font, new Vector2(no.Position.X + 4f, no.Position.Y + 18f), "Esc — нет",
            HorizontalAlignment.Center, no.Size.X - 8f, ConfirmFontSize, RunUiFormat.Cyan);
    }

    private (string Title, string Line1, string Line2) ConfirmationText()
    {
        SaveSlotMetadata meta = _selected >= 0 && _selected < _slots.Count
            ? _slots[_selected]
            : SaveSlotMetadata.Missing(SaveSlotId.Quick);
        if (_mode == SaveSlotsMode.Save)
        {
            return (
                $"ПЕРЕЗАПИСАТЬ {meta.DisplayName}?",
                "Текущий прогресс заменит это сохранение.",
                "Бэкап слота останется в папке backups.");
        }

        return (
            $"ЗАГРУЗИТЬ {meta.DisplayName}?",
            "Несохранённый прогресс смены будет потерян.",
            "Откатятся кредиты, груз и состояние пилота.");
    }

    private Rect2 GetPanelRect(Vector2 size)
    {
        int rows = Math.Max(1, _slots.Count);
        float rowsHeight = (rows * RowHeight) + ((rows - 1) * RowGap);
        float body = _confirming ? ConfirmHeight : rowsHeight + PreviewGap + PreviewHeight;
        float height = HeaderHeight + body + FooterHeight + 10f;
        float width = Math.Min(PanelWidth, size.X - 24f);
        height = Math.Min(height, size.Y - 16f);
        return new Rect2((size.X - width) * 0.5f, (size.Y - height) * 0.5f, width, height);
    }

    private Rect2 GetRowRect(int index, Rect2 panel) => new(
        panel.Position.X + RowInset,
        panel.Position.Y + HeaderHeight + 2f + (index * (RowHeight + RowGap)),
        panel.Size.X - (RowInset * 2f),
        RowHeight);

    private Rect2 GetPreviewRect(Rect2 panel)
    {
        int rows = Math.Max(1, _slots.Count);
        float top = panel.Position.Y + HeaderHeight + 2f + (rows * (RowHeight + RowGap)) + PreviewGap;
        float height = Math.Max(48f, panel.Position.Y + panel.Size.Y - FooterHeight - 6f - top);
        return new Rect2(panel.Position.X + RowInset, top, panel.Size.X - (RowInset * 2f), height);
    }

    private Rect2 GetConfirmBoxRect(Rect2 panel) => new(
        panel.Position.X + RowInset,
        panel.Position.Y + HeaderHeight + 2f,
        panel.Size.X - (RowInset * 2f),
        Math.Min(ConfirmHeight, panel.Size.Y - HeaderHeight - FooterHeight - 8f));

    private Rect2 GetConfirmRect(bool yes)
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        Rect2 box = GetConfirmBoxRect(GetPanelRect(size));
        float totalWidth = 136f * 2f + 16f;
        float left = box.Position.X + ((box.Size.X - totalWidth) * 0.5f);
        float top = box.Position.Y + box.Size.Y - 40f;
        return new Rect2(yes ? left : left + 136f + 16f, top, 136f, 26f);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible || _busy)
        {
            return false;
        }

        if (_confirming)
        {
            return GetConfirmRect(true).Grow(4f).HasPoint(localPosition)
                || GetConfirmRect(false).Grow(4f).HasPoint(localPosition);
        }

        return HitTestRow(localPosition) >= 0;
    }

    private int HitTestRow(Vector2 position)
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        Rect2 panel = GetPanelRect(size);
        for (int i = 0; i < _slots.Count; i++)
        {
            if (GetRowRect(i, panel).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private void UpdateConfirmHover(Vector2 position)
    {
        int hovered = GetConfirmRect(true).Grow(4f).HasPoint(position)
            ? 1
            : GetConfirmRect(false).Grow(4f).HasPoint(position) ? 0 : -1;
        if (hovered == _confirmHover)
        {
            return;
        }

        _confirmHover = hovered;
        if (hovered >= 0)
        {
            AudioDirector.PlayUi(UiCue.Hover, -6f);
        }

        QueueRedraw();
    }
}