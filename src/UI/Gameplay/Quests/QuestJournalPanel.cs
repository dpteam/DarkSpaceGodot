using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Quests;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Quests;

/// <summary>
/// PS1-журнал заданий (640×480): вкладки «Сюжет/Побочные/Личные/Активности/Завершённые»,
/// прокручиваемый список, карточка задания (тип, заказчик/место, описание, цели с прогрессом,
/// срок, награда, риск, выбор при сдаче, метка/waypoint) и кнопки действий.
/// </summary>
/// <remarks>
/// <para>
/// Панель — чистое представление: она не мутирует <see cref="QuestService"/> и не меняет мир.
/// Хост передаёт журнал в <see cref="Open"/> / <see cref="Refresh"/> и обрабатывает события
/// <see cref="AcceptRequested"/>, <see cref="TrackRequested"/>, <see cref="AbandonRequested"/>,
/// <see cref="ReturnToNpcRequested"/> вызовом сервиса, после чего вызывает <see cref="Refresh"/>.
/// </para>
/// <para>
/// Управление: W/S или ↑/↓ — выбор; A/D, Q/E, LB/RB — вкладки; Enter/Space — основное действие
/// (принять / отследить / вернуться к NPC / выбрать вариант); T — отслеживать; R — вернуться к NPC;
/// X — отказаться (два нажатия подряд); 1–4 — выбор при сдаче; Esc/ПКМ — закрыть; мышь — наведение,
/// клик по вкладке/строке/кнопке/выбору; тач — тап, долгий тап — назад. Ввод перехватывается
/// в <c>_Input</c> и помечается обработанным, пока панель открыта.
/// </para>
/// </remarks>
public partial class QuestJournalPanel : Control, IUiHandTarget
{
    private const float PanelX = 18f;
    private const float PanelY = 10f;
    private const float PanelW = 604f;
    private const float PanelH = 460f;
    private const float HeaderBottom = 54f;
    private const float TabsTop = 56f;
    private const float TabHeight = 20f;
    private const float ContentTop = 82f;
    private const float ContentBottomInset = 34f;
    private const float ListInsetX = 12f;
    private const float ListWidth = 206f;
    private const float CardGap = 8f;
    private const float RowHeight = 52f;
    private const float RowGap = 3f;
    private const int VisibleRows = 5;
    private const float ButtonHeight = 21f;
    private const float ButtonGap = 4f;
    private const int MaxButtons = 4;
    private const int TitleFont = 15;
    private const int InfoFont = 10;
    private const int TabFont = 9;
    private const int ListTitleFont = 11;
    private const int ListSmallFont = 9;
    private const int CardTitleFont = 13;
    private const int CardFont = 10;
    private const int CardSmallFont = 8;
    private const int FooterFont = 8;

    private static readonly string[] TabTitles = { "СЮЖЕТ", "ПОБОЧНЫЕ", "ЛИЧНЫЕ", "АКТИВНОСТИ", "ЗАВЕРШЁННЫЕ" };

    private readonly List<QuestEntry> _entries = new();
    private readonly List<QuestEntry> _filtered = new();
    private readonly Rect2[] _tabRects = new Rect2[TabTitles.Length];
    private readonly Rect2[] _rowRects = new Rect2[VisibleRows];
    private readonly List<ActionButton> _buttons = new(MaxButtons);
    private readonly List<Rect2> _choiceRects = new();
    private readonly PointerGestureTracker _touch = new();
    private bool _isOpen;
    private int _tabIndex;
    private int _selected;
    private int _scrollRow;
    private int _selectedChoice;
    private string _notice = string.Empty;
    private bool _noticeWarning;
    private string _pendingAbandonId = string.Empty;
    private double _simTime;
    private bool _sandboxIsolated;
    private string _headerInfo = string.Empty;
    private ulong _openedFrame;
    private int _hoveredTab = -1;

    /// <summary>Панель открыта.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Игрок запросил принятие задания (хост вызывает <see cref="QuestService.Accept"/>).</summary>
    public event Action<QuestEntry>? AcceptRequested;

    /// <summary>Игрок запросил переключение отслеживания (хост вызывает <see cref="QuestService.Track"/>).</summary>
    public event Action<QuestEntry>? TrackRequested;

    /// <summary>Игрок подтвердил отказ от задания (хост вызывает <see cref="QuestService.Abandon"/>).</summary>
    public event Action<QuestEntry>? AbandonRequested;

    /// <summary>Игрок запросил возврат к NPC с отчётом (хост вызывает <see cref="QuestService.ReturnToNpc"/>).</summary>
    public event Action<QuestEntry, string>? ReturnToNpcRequested;

    /// <summary>Панель закрыта (Esc/ПКМ/долгий тап).</summary>
    public event Action? Closed;

    /// <summary>Текущая вкладка (0..4).</summary>
    public int SelectedTab => _tabIndex;

    /// <summary>Индекс выбранной строки в отфильтрованном списке.</summary>
    public int SelectedRow => _selected;

    /// <summary>Число строк на текущей вкладке.</summary>
    public int VisibleCount => _filtered.Count;

    /// <summary>Выбранная запись журнала или <see langword="null"/>.</summary>
    public QuestEntry? SelectedEntry
        => _filtered.Count > 0 ? _filtered[Math.Clamp(_selected, 0, _filtered.Count - 1)] : null;

    /// <summary>Текущая строка уведомления.</summary>
    public string Notice => _notice;

    /// <summary>Выбранный вариант при сдаче (индекс в списке выборов выбранной записи).</summary>
    public int SelectedChoice => _selectedChoice;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>Открывает журнал с текущим журналом заданий (снимок записей для отображения).</summary>
    /// <param name="log">Журнал заданий.</param>
    /// <param name="simTime">Игровое время для сроков (отрицательное — взять из журнала).</param>
    /// <param name="notice">Необязательная строка уведомления.</param>
    public void Open(QuestLog log, double simTime = -1.0, string? notice = null)
    {
        ArgumentNullException.ThrowIfNull(log);
        CopyEntries(log);
        _simTime = simTime >= 0.0 ? simTime : log.SimTime;
        _sandboxIsolated = log.SandboxIsolated;
        _tabIndex = 0;
        _selected = 0;
        _scrollRow = 0;
        _selectedChoice = 0;
        _pendingAbandonId = string.Empty;
        _notice = notice ?? string.Empty;
        _noticeWarning = false;
        _headerInfo = BuildHeaderInfo(log);
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        _touch.Reset();
        RebuildFiltered();
        RebuildButtons();
        Visible = true;
        AudioDirector.PlayUi(UiCue.PanelOpen);
        QueueRedraw();
    }

    /// <summary>Обновляет отображаемые данные без сброса вкладки/выбора.</summary>
    /// <param name="log">Журнал заданий.</param>
    /// <param name="simTime">Игровое время (отрицательное — из журнала).</param>
    public void Refresh(QuestLog log, double simTime = -1.0)
    {
        if (log is null)
        {
            return;
        }

        CopyEntries(log);
        _simTime = simTime >= 0.0 ? simTime : log.SimTime;
        _sandboxIsolated = log.SandboxIsolated;
        _headerInfo = BuildHeaderInfo(log);
        RebuildFiltered();
        RebuildButtons();
        if (_isOpen)
        {
            QueueRedraw();
        }
    }

    /// <summary>Устанавливает строку уведомления под списком/карточкой.</summary>
    /// <param name="text">Текст (null очищает).</param>
    /// <param name="warning">Жёлтый цвет предупреждения.</param>
    public void SetNotice(string? text, bool warning = false)
    {
        _notice = text ?? string.Empty;
        _noticeWarning = warning;
        if (_isOpen)
        {
            QueueRedraw();
        }
    }

    /// <summary>Закрывает журнал.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _entries.Clear();
        _filtered.Clear();
        _buttons.Clear();
        _choiceRects.Clear();
        _pendingAbandonId = string.Empty;
        _touch.Reset();
        AudioDirector.PlayUi(UiCue.PanelClose);
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>Переключает вкладку (с зажимом по кругу).</summary>
    /// <param name="delta">Сдвиг вкладки.</param>
    public void ChangeTab(int delta)
    {
        if (!_isOpen || delta == 0)
        {
            return;
        }

        _tabIndex = ((_tabIndex + delta) % TabTitles.Length + TabTitles.Length) % TabTitles.Length;
        _selected = 0;
        _scrollRow = 0;
        _selectedChoice = 0;
        _pendingAbandonId = string.Empty;
        RebuildFiltered();
        RebuildButtons();
        AudioDirector.PlayUi(UiCue.Click, -6f);
        QueueRedraw();
    }

    /// <summary>Выбирает строку в текущей вкладке.</summary>
    /// <param name="index">Индекс строки.</param>
    public void SelectRow(int index)
    {
        if (_filtered.Count <= 0)
        {
            _selected = 0;
            return;
        }

        int clamped = Math.Clamp(index, 0, _filtered.Count - 1);
        if (clamped == _selected)
        {
            return;
        }

        _selected = clamped;
        _selectedChoice = 0;
        _pendingAbandonId = string.Empty;
        EnsureVisible();
        RebuildButtons();
        AudioDirector.PlayUi(UiCue.Hover, -8f);
        QueueRedraw();
    }

    /// <summary>Переключает выбор строки на <paramref name="delta"/> (по кругу).</summary>
    /// <param name="delta">Сдвиг.</param>
    public void MoveSelection(int delta)
    {
        if (_filtered.Count <= 0)
        {
            return;
        }

        int next = ((_selected + delta) % _filtered.Count + _filtered.Count) % _filtered.Count;
        SelectRow(next);
    }

    /// <summary>Выполняет основное действие для выбранной записи (Enter/Space).</summary>
    public bool Confirm()
    {
        if (!_isOpen)
        {
            return false;
        }

        QuestEntry? entry = SelectedEntry;
        if (entry is null)
        {
            SetNotice("В этой вкладке пока нет заданий.", warning: true);
            return false;
        }

        if (entry.Status == QuestStatus.Offered)
        {
            return RaiseAccept(entry);
        }

        if (entry.Status is QuestStatus.Active or QuestStatus.ReadyToReturn)
        {
            if (entry.Status == QuestStatus.ReadyToReturn)
            {
                return RaiseReturn(entry);
            }

            return RaiseTrack(entry);
        }

        SetNotice("Задание уже закрыто.", warning: false);
        return false;
    }

    /// <summary>Выбирает вариант при сдаче по индексу (0..3) и обновляет карточку.</summary>
    /// <param name="index">Индекс варианта.</param>
    public bool SelectChoice(int index)
    {
        QuestEntry? entry = SelectedEntry;
        if (entry is null || entry.Definition.Choices is null || index < 0 || index >= entry.Definition.Choices.Count)
        {
            return false;
        }

        _selectedChoice = index;
        AudioDirector.PlayUi(UiCue.Click, -6f);
        QueueRedraw();
        return true;
    }

    /// <summary>Обрабатывает действие роутера (клавиатура/геймпад).</summary>
    /// <param name="action">Каноническое действие.</param>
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
            case InputAction.QuestJournal:
                Close();
                return;
            case InputAction.UiUp:
                MoveSelection(-1);
                return;
            case InputAction.UiDown:
                MoveSelection(1);
                return;
            case InputAction.UiLeft:
            case InputAction.UiTabPrev:
                ChangeTab(-1);
                return;
            case InputAction.UiRight:
            case InputAction.UiTabNext:
                ChangeTab(1);
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                Confirm();
                return;
        }
    }

    /// <summary>Обрабатывает клавишу, как если бы её нажал игрок (для хоста/тестов).</summary>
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
            case Key.F3:
                Close();
                return;
            case Key.Up:
            case Key.W:
                MoveSelection(-1);
                return;
            case Key.Down:
            case Key.S:
                MoveSelection(1);
                return;
            case Key.Left:
            case Key.A:
            case Key.Q:
                ChangeTab(-1);
                return;
            case Key.Right:
            case Key.D:
            case Key.E:
                ChangeTab(1);
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                Confirm();
                return;
            case Key.T:
                ToggleTrack();
                return;
            case Key.R:
                RequestReturn();
                return;
            case Key.X:
            case Key.Delete:
                RequestAbandon();
                return;
            case Key.Key1:
            case Key.Kp1:
                SelectChoice(0);
                return;
            case Key.Key2:
            case Key.Kp2:
                SelectChoice(1);
                return;
            case Key.Key3:
            case Key.Kp3:
                SelectChoice(2);
                return;
            case Key.Key4:
            case Key.Kp4:
                SelectChoice(3);
                return;
        }
    }

    /// <summary>Переключает отслеживание выбранной записи.</summary>
    public void ToggleTrack()
    {
        QuestEntry? entry = SelectedEntry;
        if (entry is null || !entry.IsActive)
        {
            SetNotice("Отслеживать можно только активные задания.", warning: true);
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            return;
        }

        RaiseTrack(entry);
    }

    /// <summary>Запрашивает возврат к NPC с отчётом для выбранной записи.</summary>
    public void RequestReturn()
    {
        QuestEntry? entry = SelectedEntry;
        if (entry is null)
        {
            return;
        }

        if (!entry.IsActive || !entry.AllRequiredComplete())
        {
            SetNotice("Сначала выполните обязательные цели задания.", warning: true);
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            return;
        }

        RaiseReturn(entry);
    }

    /// <summary>Запрашивает отказ от выбранного задания (двухшаговое подтверждение).</summary>
    public void RequestAbandon()
    {
        QuestEntry? entry = SelectedEntry;
        if (entry is null)
        {
            return;
        }

        if (entry.Status is not (QuestStatus.Offered or QuestStatus.Active or QuestStatus.ReadyToReturn or QuestStatus.Deferred))
        {
            SetNotice("Задание уже закрыто.", warning: false);
            return;
        }

        if (!string.Equals(_pendingAbandonId, entry.InstanceId, StringComparison.Ordinal))
        {
            _pendingAbandonId = entry.InstanceId;
            SetNotice("Нажмите X/Отказаться ещё раз, чтобы подтвердить.", warning: true);
            AudioDirector.PlayUi(UiCue.Click, -6f);
            return;
        }

        _pendingAbandonId = string.Empty;
        AbandonRequested?.Invoke(entry);
        SetNotice("Запрос на отказ отправлен.", warning: true);
        AudioDirector.PlayUi(UiCue.Back, -6f);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            _touch.Reset();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack)
            || (Engine.GetProcessFrames() != _openedFrame && Controls.PressedOnce(InputAction.QuestJournal)))
        {
            Close();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveSelection(1);
        }
        else if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveSelection(-1);
        }
        else if (Controls.PressedOnce(InputAction.UiLeft) || Controls.PressedOnce(InputAction.UiTabPrev))
        {
            ChangeTab(-1);
        }
        else if (Controls.PressedOnce(InputAction.UiRight) || Controls.PressedOnce(InputAction.UiTabNext))
        {
            ChangeTab(1);
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            Confirm();
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            Close();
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
            Vector2 local = PointerGestureTracker.ToLocal(this, motion.Position);
            int hoveredTab = HitTestTab(local);
            if (hoveredTab != _hoveredTab)
            {
                _hoveredTab = hoveredTab;
                if (hoveredTab >= 0)
                {
                    AudioDirector.PlayUi(UiCue.Hover, -10f);
                }

                QueueRedraw();
            }

            int hoveredRow = HitTestRow(local);
            if (hoveredRow >= 0 && hoveredRow != _selected)
            {
                SelectRow(hoveredRow);
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, button.Position);
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleClick(local);
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.Right)
            {
                Close();
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.WheelDown)
            {
                MoveSelection(1);
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.WheelUp)
            {
                MoveSelection(-1);
                ConsumeInput();
                return;
            }
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            Key key = ResolveKey(keyEvent);
            if (key is Key.F3 or Key.T or Key.R or Key.X or Key.Delete or Key.Key1 or Key.Key2 or Key.Key3 or Key.Key4 or Key.Kp1 or Key.Kp2 or Key.Kp3 or Key.Kp4)
            {
                HandleKey(key);
            }
        }

        if (@event is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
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

        DrawRect(new Rect2(Vector2.Zero, size), RunUiFormat.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, RunUiFormat.PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(panel, RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.55f), false, 1f);
        DrawRect(new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)), RunUiFormat.DimBorder, false, 1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;

        DrawString(font, new Vector2(x + 16f, y + 25f), "ЖУРНАЛ ЗАДАНИЙ", HorizontalAlignment.Left, -1f, TitleFont, RunUiFormat.Green);
        string info = _headerInfo;
        if (_sandboxIsolated)
        {
            info = "ПЕСОЧНИЦА · " + info;
        }

        DrawString(
            font,
            new Vector2(x + 16f, y + 42f),
            RunUiFormat.FitSingleLine(font, info, w - 30f, InfoFont),
            HorizontalAlignment.Left,
            -1f,
            InfoFont,
            _sandboxIsolated ? RunUiFormat.Yellow : RunUiFormat.Cyan);
        DrawLine(new Vector2(x + 12f, y + HeaderBottom), new Vector2(x + w - 12f, y + HeaderBottom), RunUiFormat.DimBorder, 1f);

        DrawTabs(font, x, y, w);
        DrawList(font, x, y);
        DrawCard(font, x, y);
        DrawFooter(font, x, y, w);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible)
        {
            return false;
        }

        Vector2 local = PointerGestureTracker.ToLocal(this, localPosition);
        if (HitTestTab(local) >= 0 || HitTestRow(local) >= 0)
        {
            return true;
        }

        for (int i = 0; i < _buttons.Count; i++)
        {
            if (_buttons[i].Enabled && _buttons[i].Rect.HasPoint(local))
            {
                return true;
            }
        }

        for (int i = 0; i < _choiceRects.Count; i++)
        {
            if (_choiceRects[i].HasPoint(local))
            {
                return true;
            }
        }

        return false;
    }

    private void CopyEntries(QuestLog log)
    {
        _entries.Clear();
        if (log.Entries is not null)
        {
            for (int i = 0; i < log.Entries.Count; i++)
            {
                if (log.Entries[i] is not null)
                {
                    _entries.Add(log.Entries[i]);
                }
            }
        }
    }

    private static string BuildHeaderInfo(QuestLog log)
    {
        int active = 0;
        int completed = 0;
        int tracked = 0;
        for (int i = 0; i < log.Entries.Count; i++)
        {
            QuestEntry entry = log.Entries[i];
            if (entry.IsActive)
            {
                active++;
            }

            if (entry.Status == QuestStatus.Completed)
            {
                completed++;
            }

            if (entry.Tracked)
            {
                tracked++;
            }
        }

        return "АКТИВНЫХ " + active + " · ВЫПОЛНЕНО " + completed + " · ОТСЛЕЖИВАЕТСЯ " + tracked + " / " + QuestLimits.MaxTracked;
    }

    private void RebuildFiltered()
    {
        _filtered.Clear();
        for (int i = 0; i < _entries.Count; i++)
        {
            QuestEntry entry = _entries[i];
            bool terminal = entry.Status is QuestStatus.Completed or QuestStatus.Failed or QuestStatus.Abandoned or QuestStatus.Expired or QuestStatus.Declined;
            bool include;
            if (_tabIndex == 4)
            {
                include = terminal;
            }
            else
            {
                if (terminal)
                {
                    include = false;
                }
                else
                {
                    include = _tabIndex switch
                    {
                        0 => entry.Definition.Kind == QuestKind.Story,
                        1 => entry.Definition.Kind == QuestKind.Side,
                        2 => entry.Definition.Kind == QuestKind.Personal,
                        3 => entry.Definition.Kind is QuestKind.Activity or QuestKind.Seasonal,
                        _ => false,
                    };
                }
            }

            if (include)
            {
                _filtered.Add(entry);
            }
        }

        if (_filtered.Count == 0)
        {
            _selected = 0;
            _scrollRow = 0;
        }
        else
        {
            _selected = Math.Clamp(_selected, 0, _filtered.Count - 1);
            EnsureVisible();
        }
    }

    private void EnsureVisible()
    {
        if (_selected < _scrollRow)
        {
            _scrollRow = _selected;
        }

        if (_selected >= _scrollRow + VisibleRows)
        {
            _scrollRow = _selected - VisibleRows + 1;
        }

        _scrollRow = Math.Clamp(_scrollRow, 0, Math.Max(0, _filtered.Count - VisibleRows));
    }

    private void RebuildButtons()
    {
        _buttons.Clear();
        _choiceRects.Clear();
        QuestEntry? entry = SelectedEntry;
        if (entry is null)
        {
            return;
        }

        Rect2 card = CardRect();
        float y = card.Position.Y + card.Size.Y - ButtonHeight - 4f;
        float totalWidth = card.Size.X - 16f;
        float buttonWidth = (totalWidth - (ButtonGap * (MaxButtons - 1))) / MaxButtons;
        var specs = new List<(string Label, string Code, bool Enabled)>();
        if (entry.Status == QuestStatus.Offered)
        {
            specs.Add(("Принять", "accept", true));
            specs.Add(("Отказаться", "abandon", true));
        }
        else if (entry.Status is QuestStatus.Active or QuestStatus.ReadyToReturn)
        {
            specs.Add((entry.Tracked ? "Не следить" : "Отслеживать", "track", true));
            specs.Add((entry.Status == QuestStatus.ReadyToReturn ? "Вернуться к NPC" : "К NPC", "return", entry.AllRequiredComplete()));
            specs.Add(("Отказаться", "abandon", true));
        }
        else
        {
            specs.Add(("Закрыто", "none", false));
        }

        for (int i = 0; i < specs.Count && i < MaxButtons; i++)
        {
            Rect2 rect = new(card.Position.X + 8f + (i * (buttonWidth + ButtonGap)), y, buttonWidth, ButtonHeight);
            _buttons.Add(new ActionButton(specs[i].Label, specs[i].Code, specs[i].Enabled, rect));
        }
    }

    private void DrawTabs(Font font, float x, float y, float w)
    {
        float left = x + ListInsetX;
        float total = w - (ListInsetX * 2f);
        float gap = 3f;
        float tabWidth = (total - (gap * (TabTitles.Length - 1))) / TabTitles.Length;
        for (int i = 0; i < TabTitles.Length; i++)
        {
            var rect = new Rect2(left + (i * (tabWidth + gap)), y + TabsTop, tabWidth, TabHeight);
            _tabRects[i] = rect;
            bool selected = i == _tabIndex;
            bool hovered = i == _hoveredTab;
            Color bg = selected ? RunUiFormat.Highlight : hovered ? new Color(0.04f, 0.07f, 0.1f, 0.92f) : new Color(0.025f, 0.035f, 0.055f, 0.88f);
            DrawRect(rect, bg);
            DrawRect(rect, selected ? RunUiFormat.Green : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X + 4f, rect.Position.Y + 14f),
                TabTitles[i],
                HorizontalAlignment.Center,
                HudTextFit.SafeWrapWidth(rect.Size.X - 8f, TabFont),
                TabFont,
                selected ? RunUiFormat.Green : RunUiFormat.TextDim);
        }
    }

    private void DrawList(Font font, float x, float y)
    {
        for (int i = 0; i < VisibleRows; i++)
        {
            _rowRects[i] = default;
        }

        var listRect = new Rect2(x + ListInsetX, y + ContentTop, ListWidth, PanelH - ContentTop - ContentBottomInset);
        DrawRect(listRect, new Color(0.02f, 0.03f, 0.05f, 0.9f));
        DrawRect(listRect, RunUiFormat.DimBorder, false, 1f);

        if (_filtered.Count == 0)
        {
            DrawString(
                font,
                new Vector2(listRect.Position.X + 10f, listRect.Position.Y + 24f),
                "Нет заданий",
                HorizontalAlignment.Left,
                -1f,
                ListTitleFont,
                RunUiFormat.TextDim);
            DrawString(
                font,
                new Vector2(listRect.Position.X + 10f, listRect.Position.Y + 42f),
                "Загляните к NPC, на доску или в активности.",
                HorizontalAlignment.Left,
                listRect.Size.X - 20f,
                ListSmallFont,
                RunUiFormat.TextDim);
            return;
        }

        int end = Math.Min(_filtered.Count, _scrollRow + VisibleRows);
        for (int index = _scrollRow; index < end; index++)
        {
            int row = index - _scrollRow;
            float top = listRect.Position.Y + 6f + (row * (RowHeight + RowGap));
            var rect = new Rect2(listRect.Position.X + 5f, top, listRect.Size.X - 10f, RowHeight);
            _rowRects[row] = rect;
            QuestEntry entry = _filtered[index];
            bool selected = index == _selected;
            DrawRect(rect, selected ? RunUiFormat.Highlight : new Color(0.025f, 0.04f, 0.06f, 0.9f));
            DrawRect(rect, selected ? RunUiFormat.Green : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);
            if (selected)
            {
                DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 3f, rect.Size.Y), RunUiFormat.Green);
            }

            Color statusColor = StatusColor(entry.Status);
            string marker = (entry.Tracked ? "◆ " : entry.Favorite ? "★ " : "") + (selected ? "▸ " : "");
            string title = marker + QuestTypes.Title(entry.Definition.Type) + " · " + entry.Definition.Title;
            DrawString(
                font,
                new Vector2(rect.Position.X + 8f, rect.Position.Y + 15f),
                RunUiFormat.FitSingleLine(font, title, rect.Size.X - 14f, ListTitleFont),
                HorizontalAlignment.Left,
                -1f,
                ListTitleFont,
                selected ? RunUiFormat.Green : RunUiFormat.TextMain);
            string issuer = string.IsNullOrEmpty(entry.IssuerNpcName)
                ? (string.IsNullOrEmpty(entry.LocationName) ? "доска заданий" : entry.LocationName)
                : entry.IssuerNpcName + (string.IsNullOrEmpty(entry.LocationName) ? "" : " · " + entry.LocationName);
            DrawString(
                font,
                new Vector2(rect.Position.X + 8f, rect.Position.Y + 29f),
                RunUiFormat.FitSingleLine(font, issuer, rect.Size.X - 14f, ListSmallFont),
                HorizontalAlignment.Left,
                -1f,
                ListSmallFont,
                RunUiFormat.TextDim);
            string bottom = QuestEnumText.StatusTitle(entry.Status);
            if (entry.IsActive && entry.DeadlineSimTime > 0.0)
            {
                bottom += " · " + RunUiFormat.Time(entry.RemainingSeconds(_simTime));
            }
            else if ((entry.Status is QuestStatus.Offered or QuestStatus.Deferred) && entry.Definition.DeadlineSeconds > 0.0)
            {
                // Срок виден ещё до принятия: решение принимается с оглядкой на дорогу.
                bottom += " · " + QuestDeadline.FormatSpan(entry.Definition.DeadlineSeconds);
            }

            DrawString(
                font,
                new Vector2(rect.Position.X + 8f, rect.Position.Y + 43f),
                RunUiFormat.FitSingleLine(font, bottom, rect.Size.X - 14f, ListSmallFont),
                HorizontalAlignment.Left,
                -1f,
                ListSmallFont,
                statusColor);
        }

        if (_filtered.Count > VisibleRows)
        {
            string scroll = (_scrollRow + 1) + "–" + end + " / " + _filtered.Count;
            DrawString(
                font,
                new Vector2(listRect.Position.X + listRect.Size.X - 66f, listRect.Position.Y + listRect.Size.Y - 4f),
                scroll,
                HorizontalAlignment.Right,
                60f,
                ListSmallFont,
                RunUiFormat.TextDim);
        }
    }

    private void DrawCard(Font font, float x, float y)
    {
        Rect2 card = CardRect();
        DrawRect(card, new Color(0.02f, 0.03f, 0.05f, 0.92f));
        DrawRect(card, RunUiFormat.DimBorder, false, 1f);

        QuestEntry? entry = SelectedEntry;
        if (entry is null)
        {
            DrawString(
                font,
                new Vector2(card.Position.X + 12f, card.Position.Y + 26f),
                "Выберите задание слева.",
                HorizontalAlignment.Left,
                -1f,
                CardTitleFont,
                RunUiFormat.TextDim);
            return;
        }

        QuestDefinition definition = entry.Definition;
        float left = card.Position.X + 10f;
        float width = card.Size.X - 20f;
        float line = card.Position.Y + 18f;

        DrawString(
            font,
            new Vector2(left, line),
            RunUiFormat.FitSingleLine(font, QuestTypes.Title(definition.Type) + " · " + definition.Title, width, CardTitleFont),
            HorizontalAlignment.Left,
            -1f,
            CardTitleFont,
            StatusColor(entry.Status));
        line += 14f;

        string details = "Статус: " + QuestEnumText.StatusTitle(entry.Status)
            + " · Сложность " + definition.Difficulty
            + " · Риск: " + QuestEnumText.RiskTitle(definition.Risk);
        DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, details, width, CardSmallFont), HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.Cyan);
        line += 12f;

        string issuer = string.IsNullOrEmpty(entry.IssuerNpcName) ? "Заказчик: доска/событие" : "Заказчик: " + entry.IssuerNpcName;
        if (!string.IsNullOrEmpty(entry.IssuerRaceName))
        {
            issuer += " (" + entry.IssuerRaceName + ")";
        }

        if (!string.IsNullOrEmpty(entry.LocationName))
        {
            issuer += " · " + entry.LocationName;
        }

        DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, issuer, width, CardSmallFont), HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.TextDim);
        line += 12f;

        if (!string.IsNullOrEmpty(entry.RequestLine))
        {
            DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, "«" + entry.RequestLine + "»", width, CardFont), HorizontalAlignment.Left, -1f, CardFont, RunUiFormat.TextMain);
            line += 12f;
        }

        if (!string.IsNullOrEmpty(definition.Summary))
        {
            DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, definition.Summary, width, CardFont), HorizontalAlignment.Left, -1f, CardFont, RunUiFormat.TextMain);
            line += 12f;
        }

        if (!string.IsNullOrEmpty(definition.Description) && definition.Description != definition.Summary)
        {
            string description = RunUiFormat.FitSingleLine(font, definition.Description, width, CardSmallFont);
            DrawString(font, new Vector2(left, line), description, HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.TextDim);
            line += 12f;
        }

        line += 2f;
        DrawLine(new Vector2(left, line), new Vector2(left + width, line), RunUiFormat.DimBorder, 1f);
        line += 12f;

        DrawString(font, new Vector2(left, line), "ЦЕЛИ", HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.Cyan);
        line += 11f;
        for (int i = 0; i < entry.Progress.Count && i < 6; i++)
        {
            QuestObjectiveProgress progress = entry.Progress[i];
            QuestObjectiveDefinition? objective = definition.FindObjective(progress.ObjectiveId);
            string prefix = progress.Completed ? "✓ " : progress.Optional ? "◇ " : "• ";
            string text = prefix + (objective?.Description ?? progress.ObjectiveId)
                + " [" + progress.Current + "/" + progress.Required + "]"
                + (progress.Optional ? " (необяз.)" : "");
            DrawString(
                font,
                new Vector2(left, line),
                RunUiFormat.FitSingleLine(font, text, width, CardSmallFont),
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                progress.Completed ? RunUiFormat.Green : progress.Optional ? RunUiFormat.TextDim : RunUiFormat.TextMain);
            line += 11f;
        }

        if (entry.Progress.Count > 6)
        {
            DrawString(font, new Vector2(left, line), "+ ещё целей: " + (entry.Progress.Count - 6), HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.TextDim);
            line += 11f;
        }

        line += 2f;
        string reward = "Награда: " + definition.Rewards.Describe();
        DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, reward, width, CardSmallFont), HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.Yellow);
        line += 11f;

        string risk = "Провал: " + definition.Penalty.Describe();
        DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, risk, width, CardSmallFont), HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.TextDim);
        line += 11f;

        if (entry.DeadlineSimTime > 0.0 && entry.IsActive)
        {
            string deadline = QuestDeadline.Describe(definition.DeadlineSeconds)
                + " · осталось " + QuestDeadline.Format(entry.RemainingSeconds(_simTime));
            DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, deadline, width, CardSmallFont), HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.Cyan);
            line += 11f;
        }
        else if (definition.DeadlineSeconds > 0.0 && (entry.Status is QuestStatus.Offered or QuestStatus.Deferred))
        {
            string deadline = "Срок: " + QuestDeadline.FormatSpan(definition.DeadlineSeconds)
                + " (" + QuestDeadline.Format(definition.DeadlineSeconds) + ")";
            DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, deadline, width, CardSmallFont), HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.Cyan);
            line += 11f;
        }

        if (definition.HasChoices)
        {
            line += 2f;
            DrawString(font, new Vector2(left, line), "ВЫБОР ПРИ СДАЧЕ (1–4):", HorizontalAlignment.Left, -1f, CardSmallFont, RunUiFormat.Cyan);
            line += 11f;
            _choiceRects.Clear();
            for (int i = 0; i < definition.Choices.Count && i < 4 && line < card.Position.Y + card.Size.Y - 58f; i++)
            {
                QuestChoiceDefinition choice = definition.Choices[i];
                bool chosen = i == _selectedChoice;
                var choiceRect = new Rect2(left, line - 9f, width, 12f);
                _choiceRects.Add(choiceRect);
                DrawRect(choiceRect, chosen ? RunUiFormat.Highlight : new Color(0.02f, 0.03f, 0.05f, 0.0f));
                string choiceText = "[" + (i + 1) + "] " + choice.Label + (chosen ? " ◂" : "") + " — " + choice.Description;
                DrawString(
                    font,
                    new Vector2(left + 3f, line),
                    RunUiFormat.FitSingleLine(font, choiceText, width - 6f, CardSmallFont),
                    HorizontalAlignment.Left,
                    -1f,
                    CardSmallFont,
                    chosen ? RunUiFormat.Green : RunUiFormat.TextDim);
                line += 12f;
            }
        }
        else
        {
            _choiceRects.Clear();
        }

        if (!string.IsNullOrEmpty(entry.OutcomeSummary) || !string.IsNullOrEmpty(entry.FailureReason))
        {
            string outcome = string.IsNullOrEmpty(entry.OutcomeSummary) ? entry.FailureReason : entry.OutcomeSummary;
            DrawString(
                font,
                new Vector2(left, line),
                RunUiFormat.FitSingleLine(font, "Итог: " + outcome, width, CardSmallFont),
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                RunUiFormat.TextDim);
            line += 11f;
        }

        // Метка/waypoint-данные для бесшовного мира (якорь, локальные координаты, радиус стриминга).
        QuestMarker? marker = definition.Marker;
        if (marker is not null)
        {
            string markerLine = "Метка: " + (string.IsNullOrEmpty(marker.Label) ? definition.Title : marker.Label);
            if (!string.IsNullOrEmpty(marker.LocationName))
            {
                markerLine += " · " + marker.LocationName;
            }

            if (marker.HasLocalPosition)
            {
                markerLine += " · якорь " + RunUiFormat.Decimal1(marker.LocalX) + ", " + RunUiFormat.Decimal1(marker.LocalZ);
            }

            if (marker.StreamRadiusMeters > 0.0)
            {
                markerLine += " · стрим " + RunUiFormat.Decimal1(marker.StreamRadiusMeters) + " м";
            }

            DrawString(
                font,
                new Vector2(left, card.Position.Y + card.Size.Y - 32f),
                RunUiFormat.FitSingleLine(font, markerLine, width, CardSmallFont),
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                RunUiFormat.Cyan);
        }

        DrawButtons(font);
    }

    private void DrawButtons(Font font)
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            ActionButton button = _buttons[i];
            Color bg = button.Enabled ? new Color(0.04f, 0.08f, 0.07f, 0.94f) : new Color(0.025f, 0.03f, 0.04f, 0.8f);
            DrawRect(button.Rect, bg);
            DrawRect(button.Rect, button.Enabled ? RunUiFormat.Green : RunUiFormat.DimBorder, false, 1f);
            DrawString(
                font,
                new Vector2(button.Rect.Position.X + 2f, button.Rect.Position.Y + 14f),
                button.Label,
                HorizontalAlignment.Center,
                HudTextFit.SafeWrapWidth(button.Rect.Size.X - 4f, CardSmallFont),
                CardSmallFont,
                button.Enabled ? RunUiFormat.Green : RunUiFormat.TextDim);
        }
    }

    private void DrawFooter(Font font, float x, float y, float w)
    {
        if (!string.IsNullOrWhiteSpace(_notice))
        {
            DrawString(
                font,
                new Vector2(x + 14f, y + PanelH - 22f),
                RunUiFormat.FitSingleLine(font, "▸ " + _notice, w - 28f, InfoFont),
                HorizontalAlignment.Left,
                -1f,
                InfoFont,
                _noticeWarning ? RunUiFormat.Yellow : RunUiFormat.Cyan);
        }

        const string hints = "W/S — выбор · A/D — вкладки · Enter — действие · T — следить · R — к NPC · X — отказаться · 1–4 — выбор · Esc — закрыть";
        DrawString(
            font,
            new Vector2(x + 14f, y + PanelH - 8f),
            RunUiFormat.FitSingleLine(font, hints, w - 28f, FooterFont),
            HorizontalAlignment.Left,
            -1f,
            FooterFont,
            RunUiFormat.TextDim);
    }

    private Rect2 CardRect()
        => new(PanelX + ListInsetX + ListWidth + CardGap, PanelY + ContentTop, PanelW - ListInsetX - ListWidth - CardGap - ListInsetX, PanelH - ContentTop - ContentBottomInset);

    private void HandleClick(Vector2 position)
    {
        int tab = HitTestTab(position);
        if (tab >= 0)
        {
            if (tab != _tabIndex)
            {
                int delta = tab - _tabIndex;
                _tabIndex = tab;
                _selected = 0;
                _scrollRow = 0;
                _selectedChoice = 0;
                _pendingAbandonId = string.Empty;
                _ = delta;
                RebuildFiltered();
                RebuildButtons();
                AudioDirector.PlayUi(UiCue.Click, -6f);
                QueueRedraw();
            }

            return;
        }

        for (int i = 0; i < _buttons.Count; i++)
        {
            if (!_buttons[i].Rect.HasPoint(position))
            {
                continue;
            }

            if (!_buttons[i].Enabled)
            {
                AudioDirector.PlayUi(UiCue.Denied, -8f);
                return;
            }

            InvokeButton(_buttons[i].Code);
            return;
        }

        for (int i = 0; i < _choiceRects.Count; i++)
        {
            if (_choiceRects[i].HasPoint(position))
            {
                SelectChoice(i);
                return;
            }
        }

        int row = HitTestRow(position);
        if (row >= 0)
        {
            SelectRow(row);
        }
    }

    private void InvokeButton(string code)
    {
        switch (code)
        {
            case "accept":
                Confirm();
                break;
            case "track":
                ToggleTrack();
                break;
            case "return":
                RequestReturn();
                break;
            case "abandon":
                RequestAbandon();
                break;
        }
    }

    private bool RaiseAccept(QuestEntry entry)
    {
        _pendingAbandonId = string.Empty;
        AudioDirector.PlayUi(UiCue.Confirm, -4f);
        AcceptRequested?.Invoke(entry);
        return true;
    }

    private bool RaiseTrack(QuestEntry entry)
    {
        AudioDirector.PlayUi(UiCue.ToggleOn, -6f);
        TrackRequested?.Invoke(entry);
        return true;
    }

    private bool RaiseReturn(QuestEntry entry)
    {
        string choiceId = string.Empty;
        if (entry.Definition.Choices is { Count: > 0 })
        {
            int index = Math.Clamp(_selectedChoice, 0, entry.Definition.Choices.Count - 1);
            choiceId = entry.Definition.Choices[index].Id;
        }

        AudioDirector.PlayUi(UiCue.Confirm, -4f);
        ReturnToNpcRequested?.Invoke(entry, choiceId);
        return true;
    }

    private int HitTestTab(Vector2 position)
    {
        for (int i = 0; i < _tabRects.Length; i++)
        {
            if (_tabRects[i].HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private int HitTestRow(Vector2 position)
    {
        for (int i = 0; i < VisibleRows; i++)
        {
            if (_rowRects[i].HasPoint(position))
            {
                int index = _scrollRow + i;
                return index >= 0 && index < _filtered.Count ? index : -1;
            }
        }

        return -1;
    }

    private static Color StatusColor(QuestStatus status) => status switch
    {
        QuestStatus.Offered => RunUiFormat.Green,
        QuestStatus.Active => RunUiFormat.Cyan,
        QuestStatus.ReadyToReturn => RunUiFormat.Yellow,
        QuestStatus.Completed => RunUiFormat.TextDim,
        QuestStatus.Failed or QuestStatus.Expired => RunUiFormat.Red,
        QuestStatus.Abandoned or QuestStatus.Declined => RunUiFormat.TextDim,
        QuestStatus.Deferred => RunUiFormat.Yellow,
        _ => RunUiFormat.TextMain,
    };

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private static Key ResolveKey(InputEventKey keyEvent)
    {
        Key code = keyEvent.Keycode;
        if (code != Key.None)
        {
            return code;
        }

        return keyEvent.PhysicalKeycode;
    }

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }

    private readonly record struct ActionButton(string Label, string Code, bool Enabled, Rect2 Rect);
}
