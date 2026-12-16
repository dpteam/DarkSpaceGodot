using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Input;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using DarkSpace.UI.Widgets;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Gameplay.Minigames;

/// <summary>
/// PS1-панель сетевых столов аркадного автомата «Archi-16» в буфете: создание стола,
/// приглашение в чат, занятие места/наблюдение, готовность и старт у хоста, ходы в трёх
/// играх («Змейка», «Дартс», «Очко 21»), итоги, реванш и выход без поломки партии.
/// </summary>
/// <remarks>
/// <para>
/// Панель — тонкий слой представления: всё состояние приходит от хоста сообщениями
/// <c>arcade_state</c>/<c>arcade_result</c> через autoload <see cref="NetSession"/>
/// (события уже маршалятся в главный поток), а вводы уходят через <see cref="NetSession"/>.
/// В одиночной игре (без активной сетевой сессии) панель честно сообщает, что сетевые столы
/// недоступны, и позволяет вернуться к соло-автомату.
/// </para>
/// <para>
/// Ввод: клавиатура (<c>↑↓←→/WASD</c>, <c>Enter/Space</c>, <c>X</c>, <c>Tab</c>, <c>Esc</c>),
/// геймпад (D-pad/стик, <c>A</c>, <c>X</c>, <c>LB/RB</c>, <c>Start/B</c>) и мышь (строки меню,
/// кнопки, ПКМ — назад). Пока панель открыта, она поглощает весь ввод и (если родитель не
/// положил модальный контекст) кладёт <see cref="InputContext.StationModal"/>.
/// </para>
/// </remarks>
public partial class ArcadeMatchPanel : Control
{
    private const double NavRepeatDelay = 0.28;
    private const double NavRepeatInterval = 0.055;
    private const double MaxProcessDeltaSeconds = 1.0;
    private const int MaxRepeatStepsPerFrame = 6;
    private const float StickPressThreshold = 0.5f;
    private const float StickReleaseThreshold = 0.35f;
    private const int MaxVisibleMenuTables = 8;

    private readonly Dictionary<string, ArcadeTableView> _tables = new(StringComparer.Ordinal);
    private readonly HashSet<string> _invitedTables = new(StringComparer.Ordinal);
    private readonly List<ClickTarget> _clickTargets = new();

    private NetSession? _net;
    private ArcadeGameKind _selectedKind = ArcadeGameKind.Snake;
    private string? _myTableId;
    private ArcadeResultView? _lastResult;
    private string _seenTableId = string.Empty;
    private int _seenMatchIndex = -1;
    private double _dartsAimDegrees = DartsRules.DefaultAimDegrees;
    private double _dartsPower = DartsRules.DefaultPower;

    private int _menuIndex;
    private int _menuScroll;
    private string _notice = string.Empty;
    private bool _noticeIsError;

    private bool _isOpen;
    private ulong _openedFrame;
    private Key _heldNavKey = Key.None;
    private ArcadeCommand? _stickDirection;
    private float _stickX;
    private float _stickY;
    private double _repeatCountdown;
    private int _hoverIndex = -1;
    private readonly PointerGestureTracker _touch = new();
    private bool _pushedModalContext;
    private bool _mouseModeCaptured;
    private GodotInput.MouseModeEnum _previousMouseMode = GodotInput.MouseModeEnum.Visible;

    private readonly struct ClickTarget
    {
        public ClickTarget(Rect2 rect, Action action, int menuIndex = -1)
        {
            Rect = rect;
            Action = action;
            MenuIndex = menuIndex;
        }

        public Rect2 Rect { get; }

        public Action Action { get; }

        /// <summary>Индекс строки меню столов для синхронизации наведения с клавиатурным выбором (-1 — не меню).</summary>
        public int MenuIndex { get; }
    }

    /// <summary>Панель закрыта (возврат к автомату/хабу).</summary>
    public event Action? Closed;

    /// <summary>Открыта ли панель.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Идентификатор стола, за которым сейчас локальный игрок (или <see langword="null"/>).</summary>
    public string? MyTableId => _myTableId;

    /// <summary>Вид игры, выбранный для создания стола в меню.</summary>
    public ArcadeGameKind SelectedKind => _selectedKind;

    /// <summary>Включены ли короткие процедурные UI-звуки через <see cref="AudioDirector.PlayUi"/>.</summary>
    public bool UiSoundsEnabled { get; set; } = true;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
        SetProcessInput(true);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        UnsubscribeSession();
        ReleasePointerState();
    }

    /// <summary>
    /// Открывает панель сетевых столов на выбранной для создания игре и подписывается на
    /// события <see cref="NetSession"/>. Повторный вызов переоткрывает панель без <see cref="Closed"/>.
    /// </summary>
    /// <param name="initialGame">Индекс игры 0..2 (0 — змейка, 1 — дартс, 2 — очко 21).</param>
    public void Open(int initialGame = 0)
    {
        bool wasOpen = _isOpen;
        _selectedKind = (ArcadeGameKind)Math.Clamp(initialGame, 0, ArcadePanel.GameCount - 1);
        _tables.Clear();
        _invitedTables.Clear();
        _myTableId = null;
        _lastResult = null;
        _seenTableId = string.Empty;
        _seenMatchIndex = -1;
        _dartsAimDegrees = DartsRules.DefaultAimDegrees;
        _dartsPower = DartsRules.DefaultPower;
        _menuIndex = 0;
        _menuScroll = 0;
        _notice = string.Empty;
        _noticeIsError = false;
        _heldNavKey = Key.None;
        _stickDirection = null;
        _stickX = 0f;
        _stickY = 0f;
        _repeatCountdown = 0.0;
        _hoverIndex = -1;
        _clickTargets.Clear();
        _touch.Reset();
        _openedFrame = Engine.GetProcessFrames();
        _isOpen = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        SubscribeSession();
        if (!wasOpen)
        {
            AcquirePointerRelease();
            PlayCue(UiCue.PanelOpen);
        }

        if (_net is null || !_net.IsActive)
        {
            SetNotice("Сетевая игра недоступна: создайте комнату в меню «Сетевая игра».", true);
        }

        QueueRedraw();
    }

    /// <summary>
    /// Закрывает панель, выходит из-за стола (если игрок за ним), отписывается от сети и
    /// поднимает <see cref="Closed"/>. Повторный вызов — безопасный no-op.
    /// </summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        if (!string.IsNullOrEmpty(_myTableId))
        {
            _net?.LeaveArcadeTable(_myTableId);
        }

        _isOpen = false;
        _myTableId = null;
        _lastResult = null;
        _heldNavKey = Key.None;
        _stickDirection = null;
        _repeatCountdown = 0.0;
        _hoverIndex = -1;
        _clickTargets.Clear();
        _touch.Reset();
        Visible = false;
        UnsubscribeSession();
        ReleasePointerState();
        PlayCue(UiCue.PanelClose);
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>
    /// Обрабатывает команду управления (клавиатура/геймпад/мышь/API). Удобно для headless-тестов:
    /// при закрытой панели возвращает <see langword="false"/>, при открытой — <see langword="true"/>.
    /// </summary>
    /// <param name="command">Команда.</param>
    /// <returns><see langword="true"/>, если панель открыта и команда обработана.</returns>
    public bool HandleCommand(ArcadeCommand command)
    {
        if (!_isOpen)
        {
            return false;
        }

        ArcadeTableView? view = CurrentView();
        if (view is null)
        {
            return HandleMenuCommand(command);
        }

        return HandleTableCommand(command, view);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            _touch.Reset();
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            HandleCommand(ArcadeCommand.Pause);
        }

        double dt = double.IsFinite(delta) ? Math.Clamp(delta, 0.0, MaxProcessDeltaSeconds) : 0.0;
        UpdateHeldNavigation(dt);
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

        switch (@event)
        {
            case InputEventKey keyEvent:
                HandleKeyEvent(keyEvent);
                ConsumeInput();
                return;

            case InputEventJoypadButton joyButton:
                if (joyButton.Pressed)
                {
                    ArcadeCommand? command = MapJoyButton(joyButton.ButtonIndex);
                    if (command.HasValue)
                    {
                        HandleCommand(command.Value);
                    }
                }

                ConsumeInput();
                return;

            case InputEventJoypadMotion joyMotion:
                HandleJoyAxis(joyMotion);
                ConsumeInput();
                return;

            case InputEventScreenTouch:
            case InputEventScreenDrag:
                HandleTouchEvent(@event);
                ConsumeInput();
                return;

            case InputEventMouseMotion mouseMotion:
                if (PointerGestureTracker.IsEmulatedMouse(mouseMotion))
                {
                    ConsumeInput();
                    return;
                }

                UpdateHover(PointerGestureTracker.ToLocal(this, mouseMotion.Position));
                ConsumeInput();
                return;

            case InputEventMouseButton mouseButton:
                if (PointerGestureTracker.IsEmulatedMouse(mouseButton))
                {
                    ConsumeInput();
                    return;
                }

                if (mouseButton.Pressed)
                {
                    Vector2 local = PointerGestureTracker.ToLocal(this, mouseButton.Position);
                    if (mouseButton.ButtonIndex == MouseButton.Left)
                    {
                        ClickAt(local);
                    }
                    else if (mouseButton.ButtonIndex == MouseButton.Right)
                    {
                        HandleCommand(ArcadeCommand.Pause);
                    }
                    else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
                    {
                        if (CurrentView() is null)
                        {
                            HandleCommand(ArcadeCommand.Down);
                        }
                    }
                    else if (mouseButton.ButtonIndex == MouseButton.WheelUp)
                    {
                        if (CurrentView() is null)
                        {
                            HandleCommand(ArcadeCommand.Up);
                        }
                    }
                }

                ConsumeInput();
                return;
        }
    }

    private void HandleTouchEvent(InputEvent @event)
    {
        Vector2 viewportPosition = @event switch
        {
            InputEventScreenTouch touch => touch.Position,
            InputEventScreenDrag drag => drag.Position,
            _ => Vector2.Zero,
        };
        Vector2 local = PointerGestureTracker.ToLocal(this, viewportPosition);
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        if (gesture is not { } value)
        {
            return;
        }

        switch (value.Kind)
        {
            case PointerGestureKind.Tap:
                ClickAt(new Vector2(value.X, value.Y));
                break;
            case PointerGestureKind.LongPress:
                HandleCommand(ArcadeCommand.Pause);
                break;
        }
    }

    // ------------------------------------------------------------------ Сеть

    private void SubscribeSession()
    {
        UnsubscribeSession();
        _net = NetSession.Instance;
        if (_net is null)
        {
            return;
        }

        _net.ArcadeStateReceived += OnArcadeState;
        _net.ArcadeResultReceived += OnArcadeResult;
        _net.ErrorOccurred += OnNetError;
        _net.Disconnected += OnNetDisconnected;
        _net.LobbyChanged += OnNetLobbyChanged;
    }

    private void UnsubscribeSession()
    {
        if (_net is null)
        {
            return;
        }

        _net.ArcadeStateReceived -= OnArcadeState;
        _net.ArcadeResultReceived -= OnArcadeResult;
        _net.ErrorOccurred -= OnNetError;
        _net.Disconnected -= OnNetDisconnected;
        _net.LobbyChanged -= OnNetLobbyChanged;
        _net = null;
    }

    private void OnArcadeState(ArcadeStateMessage message)
    {
        if (!_isOpen || message is null || !ArcadeViewValidator.IsValid(message.State))
        {
            return;
        }

        ArcadeTableView view = message.State;
        string id = view.TableId;
        if (view.Phase == (int)ArcadeTablePhase.Closed)
        {
            _tables.Remove(id);
            _invitedTables.Remove(id);
            if (string.Equals(_myTableId, id, StringComparison.Ordinal))
            {
                _myTableId = null;
                _lastResult = null;
                SetNotice("Стол закрыт хостом.", true);
            }

            QueueRedraw();
            return;
        }

        if (_tables.TryGetValue(id, out ArcadeTableView? existing) && existing.Revision > view.Revision)
        {
            return;
        }

        _tables[id] = view;
        int localId = _net?.LocalPlayerId ?? 0;
        bool member = IsParticipant(view, localId);
        if (member)
        {
            _myTableId = id;
            if (!string.Equals(_seenTableId, id, StringComparison.Ordinal) || _seenMatchIndex != view.MatchIndex)
            {
                _seenTableId = id;
                _seenMatchIndex = view.MatchIndex;
                _dartsAimDegrees = DartsRules.DefaultAimDegrees;
                _dartsPower = DartsRules.DefaultPower;
                _lastResult = null;
                _menuIndex = 0;
                _notice = string.Empty;
                _noticeIsError = false;
            }

            if (view.Phase == (int)ArcadeTablePhase.Waiting
                && view.Seats.Count == 1
                && view.Seats[0].PlayerId == localId
                && _invitedTables.Add(id))
            {
                SendInvite(id, view.Kind);
            }
        }
        else if (string.Equals(_myTableId, id, StringComparison.Ordinal))
        {
            _myTableId = null;
            _lastResult = null;
        }

        QueueRedraw();
    }

    private void OnArcadeResult(ArcadeResultMessage message)
    {
        if (!_isOpen || message is null || !ArcadeViewValidator.IsValid(message.Result))
        {
            return;
        }

        if (string.Equals(_myTableId, message.TableId, StringComparison.Ordinal)
            || string.Equals(_seenTableId, message.TableId, StringComparison.Ordinal))
        {
            _lastResult = message.Result;
            QueueRedraw();
        }
    }

    private void OnNetError(string text)
    {
        if (!_isOpen)
        {
            return;
        }

        SetNotice(text, true);
        QueueRedraw();
    }

    private void OnNetDisconnected(string reason)
    {
        if (!_isOpen)
        {
            return;
        }

        _tables.Clear();
        _invitedTables.Clear();
        _myTableId = null;
        _lastResult = null;
        _seenMatchIndex = -1;
        SetNotice("Связь потеряна: " + reason, true);
        QueueRedraw();
    }

    private void OnNetLobbyChanged()
    {
        if (_isOpen)
        {
            QueueRedraw();
        }
    }

    private static bool IsParticipant(ArcadeTableView view, int playerId)
    {
        if (playerId <= 0)
        {
            return false;
        }

        for (int i = 0; i < view.Seats.Count; i++)
        {
            if (view.Seats[i].PlayerId == playerId)
            {
                return true;
            }
        }

        for (int i = 0; i < view.Observers.Count; i++)
        {
            if (view.Observers[i].PlayerId == playerId)
            {
                return true;
            }
        }

        return false;
    }

    private void SetNotice(string text, bool error)
    {
        _notice = text ?? string.Empty;
        _noticeIsError = error;
    }

    // ------------------------------------------------------------------ Меню столов

    private sealed class MenuEntry
    {
        public MenuEntry(int kind, string tableId, string title, string subtitle, ArcadeTableView? view)
        {
            Kind = kind;
            TableId = tableId;
            Title = title;
            Subtitle = subtitle;
            View = view;
        }

        public int Kind { get; }

        public string TableId { get; }

        public string Title { get; }

        public string Subtitle { get; }

        public ArcadeTableView? View { get; }
    }

    private const int MenuEntryCreate = 0;
    private const int MenuEntryTable = 1;
    private const int MenuEntryBack = 2;

    private ArcadeTableView? CurrentView()
    {
        if (string.IsNullOrEmpty(_myTableId) || !_tables.TryGetValue(_myTableId, out ArcadeTableView? view))
        {
            return null;
        }

        return view.Phase == (int)ArcadeTablePhase.Closed ? null : view;
    }

    private List<ArcadeTableView> SortedTables()
    {
        var list = new List<ArcadeTableView>(_tables.Count);
        foreach (ArcadeTableView view in _tables.Values)
        {
            if (view.Phase != (int)ArcadeTablePhase.Closed)
            {
                list.Add(view);
            }
        }

        list.Sort((a, b) => string.CompareOrdinal(a.TableId, b.TableId));
        return list;
    }

    private int VisibleTableCount() => Math.Min(MaxVisibleMenuTables, SortedTables().Count);

    private int MenuEntryCount()
    {
        int tables = VisibleTableCount();
        return 1 + tables + 1;
    }

    private MenuEntry GetMenuEntry(int index)
    {
        int count = MenuEntryCount();
        if (index <= 0)
        {
            return new MenuEntry(
                MenuEntryCreate,
                string.Empty,
                "СОЗДАТЬ СТОЛ: " + ArcadeTableRules.KindTitle(_selectedKind).ToUpperInvariant(),
                "←→/AD — выбрать игру · Enter/A — создать и пригласить в чат",
                null);
        }

        if (index >= count - 1)
        {
            return new MenuEntry(MenuEntryBack, string.Empty, "НАЗАД К АВТОМАТУ", "Esc/B — вернуться к соло-игре", null);
        }

        List<ArcadeTableView> tables = SortedTables();
        int tableIndex = _menuScroll + (index - 1);
        if (tableIndex < 0 || tableIndex >= tables.Count)
        {
            return new MenuEntry(MenuEntryBack, string.Empty, "НАЗАД К АВТОМАТУ", "Esc/B — вернуться к соло-игре", null);
        }

        ArcadeTableView view = tables[tableIndex];
        string kindTitle = ArcadeTableRules.TryParseKind(view.Kind, out ArcadeGameKind kind)
            ? ArcadeTableRules.KindTitle(kind).ToUpperInvariant()
            : view.Kind.ToUpperInvariant();
        string phase = PhaseLabel(view);
        string title = $"{view.TableId} · {kindTitle} · {view.Seats.Count}/{view.MaxSeats} · {phase}";
        string subtitle = view.Phase == (int)ArcadeTablePhase.Playing && view.ActivePlayerId > 0
            ? "Идёт матч · ход: " + NameOf(view, view.ActivePlayerId) + " · Enter — занять место · X — наблюдать"
            : "Enter/A — занять место · X — наблюдать";
        return new MenuEntry(MenuEntryTable, view.TableId, title, subtitle, view);
    }

    private void ClampMenuScroll()
    {
        int tables = SortedTables().Count;
        int maxScroll = Math.Max(0, tables - MaxVisibleMenuTables);
        _menuScroll = Math.Clamp(_menuScroll, 0, maxScroll);
        int count = MenuEntryCount();
        _menuIndex = Math.Clamp(_menuIndex, 0, count - 1);
        if (_menuIndex > 0 && _menuIndex < count - 1)
        {
            int visibleIndex = _menuIndex - 1;
            if (visibleIndex < _menuScroll)
            {
                _menuScroll = visibleIndex;
            }
            else if (visibleIndex >= _menuScroll + MaxVisibleMenuTables)
            {
                _menuScroll = visibleIndex - MaxVisibleMenuTables + 1;
            }

            _menuScroll = Math.Clamp(_menuScroll, 0, maxScroll);
        }
    }

    private bool HandleMenuCommand(ArcadeCommand command)
    {
        ClampMenuScroll();
        int count = MenuEntryCount();
        switch (command)
        {
            case ArcadeCommand.Up:
                _menuIndex = (_menuIndex - 1 + count) % count;
                ClampMenuScroll();
                PlayCue(UiCue.Hover);
                QueueRedraw();
                return true;

            case ArcadeCommand.Down:
                _menuIndex = (_menuIndex + 1) % count;
                ClampMenuScroll();
                PlayCue(UiCue.Hover);
                QueueRedraw();
                return true;

            case ArcadeCommand.Left:
            case ArcadeCommand.TabPrev:
                if (_menuIndex == 0)
                {
                    CycleSelectedKind(-1);
                }

                return true;

            case ArcadeCommand.Right:
            case ArcadeCommand.TabNext:
                if (_menuIndex == 0)
                {
                    CycleSelectedKind(1);
                }

                return true;

            case ArcadeCommand.Confirm:
            {
                MenuEntry entry = GetMenuEntry(_menuIndex);
                if (entry.Kind == MenuEntryCreate)
                {
                    CreateSelectedTable();
                }
                else if (entry.Kind == MenuEntryTable)
                {
                    JoinTable(entry.TableId, observe: false);
                }
                else
                {
                    Close();
                }

                return true;
            }

            case ArcadeCommand.Secondary:
            {
                MenuEntry entry = GetMenuEntry(_menuIndex);
                if (entry.Kind == MenuEntryTable)
                {
                    JoinTable(entry.TableId, observe: true);
                }

                return true;
            }

            case ArcadeCommand.Restart:
                if (_menuIndex == 0)
                {
                    CycleSelectedKind(1);
                }

                return true;

            case ArcadeCommand.Pause:
                Close();
                return true;

            default:
                return true;
        }
    }

    private void CycleSelectedKind(int delta)
    {
        int next = ((int)_selectedKind + delta + ArcadePanel.GameCount) % ArcadePanel.GameCount;
        _selectedKind = (ArcadeGameKind)next;
        PlayCue(UiCue.Hover);
        QueueRedraw();
    }

    private void CreateSelectedTable()
    {
        NetSession? net = _net ?? NetSession.Instance;
        if (net is null || !net.IsActive)
        {
            SetNotice("Сетевая игра недоступна: создайте комнату в меню «Сетевая игра».", true);
            PlayCue(UiCue.Denied);
            return;
        }

        bool sent = net.CreateArcadeTable(_selectedKind, ArcadeTableRules.MaxSeats);
        if (!sent)
        {
            SetNotice("Не удалось создать стол (нужна активная фаза полёта).", true);
            PlayCue(UiCue.Denied);
            return;
        }

        SetNotice("Создаём стол…", false);
        PlayCue(UiCue.Confirm);
        QueueRedraw();
    }

    private void JoinTable(string tableId, bool observe)
    {
        NetSession? net = _net ?? NetSession.Instance;
        if (net is null || !net.IsActive)
        {
            SetNotice("Сетевая игра недоступна.", true);
            PlayCue(UiCue.Denied);
            return;
        }

        if (!net.JoinArcadeTable(tableId, observe))
        {
            SetNotice("Не удалось отправить запрос за стол.", true);
            PlayCue(UiCue.Denied);
            return;
        }

        SetNotice(observe ? "Входим наблюдателем…" : "Занимаем место…", false);
        PlayCue(UiCue.Confirm);
        QueueRedraw();
    }

    private void SendInvite(string tableId, string kindWire)
    {
        NetSession? net = _net ?? NetSession.Instance;
        if (net is null || !net.IsActive)
        {
            return;
        }

        ArcadeTableRules.TryParseKind(kindWire, out ArcadeGameKind kind);
        string message = $"Аркада «Archi-16»: стол {tableId} · {ArcadeTableRules.KindTitle(kind)}. "
            + "Занять место — автомат в буфете → «СТОЛ [M]» (можно наблюдать).";
        net.SendChat(message);
        SetNotice("Приглашение отправлено в чат экипажа.", false);
    }

    private void LeaveMyTable()
    {
        string? id = _myTableId;
        if (!string.IsNullOrEmpty(id))
        {
            (_net ?? NetSession.Instance)?.LeaveArcadeTable(id);
        }

        _myTableId = null;
        _lastResult = null;
        _seenMatchIndex = -1;
        _menuIndex = 0;
        _menuScroll = 0;
        SetNotice("Вы вышли из-за стола — партия остальных не прервана.", false);
        PlayCue(UiCue.Back);
        QueueRedraw();
    }

    // ------------------------------------------------------------------ Стол

    private bool HandleTableCommand(ArcadeCommand command, ArcadeTableView view)
    {
        int localId = (_net ?? NetSession.Instance)?.LocalPlayerId ?? 0;
        ArcadeSeatView? seat = FindSeat(view, localId);
        bool isObserver = false;
        for (int i = 0; i < view.Observers.Count; i++)
        {
            if (view.Observers[i].PlayerId == localId)
            {
                isObserver = true;
                break;
            }
        }

        if (seat is null && !isObserver)
        {
            // Локальный игрок больше не за столом (например, стол закрыт/исключён).
            if (command == ArcadeCommand.Pause)
            {
                LeaveMyTable();
            }

            return true;
        }

        switch ((ArcadeTablePhase)view.Phase)
        {
            case ArcadeTablePhase.Waiting:
                return HandleWaitingCommand(command, view, seat);
            case ArcadeTablePhase.Playing:
                return HandlePlayingCommand(command, view, seat);
            case ArcadeTablePhase.Finished:
                return HandleFinishedCommand(command, view, seat);
            default:
                return true;
        }
    }

    private bool HandleWaitingCommand(ArcadeCommand command, ArcadeTableView view, ArcadeSeatView? seat)
    {
        if (command == ArcadeCommand.Pause)
        {
            LeaveMyTable();
            return true;
        }

        if (command == ArcadeCommand.Secondary)
        {
            SendInvite(view.TableId, view.Kind);
            QueueRedraw();
            return true;
        }

        if (command == ArcadeCommand.Confirm)
        {
            if (seat is null)
            {
                LeaveMyTable();
                return true;
            }

            NetSession? net = _net ?? NetSession.Instance;
            bool host = net?.IsHost ?? false;
            if (host)
            {
                if (net is null || !net.StartArcadeTable(view.TableId))
                {
                    SetNotice("Старт недоступен: нужно минимум 2 игрока и готовность всех.", true);
                    PlayCue(UiCue.Denied);
                }
                else
                {
                    SetNotice(string.Empty, false);
                    PlayCue(UiCue.Confirm);
                }
            }
            else
            {
                bool ready = !seat.Ready;
                if (net is null || !net.SetArcadeReady(view.TableId, ready))
                {
                    SetNotice("Не удалось изменить готовность.", true);
                    PlayCue(UiCue.Denied);
                }
                else
                {
                    SetNotice(string.Empty, false);
                    PlayCue(ready ? UiCue.ToggleOn : UiCue.ToggleOff);
                }
            }

            QueueRedraw();
        }

        return true;
    }

    private bool HandlePlayingCommand(ArcadeCommand command, ArcadeTableView view, ArcadeSeatView? seat)
    {
        if (command == ArcadeCommand.Pause)
        {
            LeaveMyTable();
            return true;
        }

        if (seat is null || !seat.Connected)
        {
            // Наблюдатель во время матча: только смотреть или выйти.
            if (command == ArcadeCommand.Confirm || command == ArcadeCommand.Secondary)
            {
                SetNotice("Вы наблюдаете за столом. Esc — вернуться в меню.", false);
            }

            return true;
        }

        if (!ArcadeTableRules.TryParseKind(view.Kind, out ArcadeGameKind kind))
        {
            return true;
        }

        int localId = seat.PlayerId;
        switch (kind)
        {
            case ArcadeGameKind.Snake:
                return HandleSnakeInput(command, view, localId);
            case ArcadeGameKind.Darts:
                return HandleDartsInput(command, view, localId);
            default:
                return HandleCardsInput(command, view, localId);
        }
    }

    private bool HandleFinishedCommand(ArcadeCommand command, ArcadeTableView view, ArcadeSeatView? seat)
    {
        if (command == ArcadeCommand.Pause)
        {
            LeaveMyTable();
            return true;
        }

        if (command == ArcadeCommand.Secondary)
        {
            SendInvite(view.TableId, view.Kind);
            QueueRedraw();
            return true;
        }

        if (command == ArcadeCommand.Confirm)
        {
            NetSession? net = _net ?? NetSession.Instance;
            if (seat is null)
            {
                LeaveMyTable();
                return true;
            }

            if (net is null || !net.RequestArcadeRematch(view.TableId))
            {
                SetNotice("Реванш недоступен: нужно минимум 2 игрока за столом.", true);
                PlayCue(UiCue.Denied);
            }
            else
            {
                SetNotice("Голос за реванш учтён — ждём остальных.", false);
                PlayCue(UiCue.Confirm);
            }

            QueueRedraw();
        }

        return true;
    }

    private bool HandleSnakeInput(ArcadeCommand command, ArcadeTableView view, int localId)
    {
        ArcadeInputAction? action = command switch
        {
            ArcadeCommand.Up => ArcadeInputAction.Up,
            ArcadeCommand.Down => ArcadeInputAction.Down,
            ArcadeCommand.Left => ArcadeInputAction.Left,
            ArcadeCommand.Right => ArcadeInputAction.Right,
            _ => null,
        };
        if (action.HasValue)
        {
            SendInput(view.TableId, action.Value);
        }

        return true;
    }

    private bool HandleDartsInput(ArcadeCommand command, ArcadeTableView view, int localId)
    {
        switch (command)
        {
            case ArcadeCommand.Left:
                _dartsAimDegrees = DartsRules.NormalizeAngle(_dartsAimDegrees - DartsRules.AimStepDegrees);
                PlayCue(UiCue.Slider);
                QueueRedraw();
                return true;

            case ArcadeCommand.Right:
                _dartsAimDegrees = DartsRules.NormalizeAngle(_dartsAimDegrees + DartsRules.AimStepDegrees);
                PlayCue(UiCue.Slider);
                QueueRedraw();
                return true;

            case ArcadeCommand.Up:
                _dartsPower = SnapPower(_dartsPower + DartsRules.PowerStep);
                PlayCue(UiCue.Slider);
                QueueRedraw();
                return true;

            case ArcadeCommand.Down:
                _dartsPower = SnapPower(_dartsPower - DartsRules.PowerStep);
                PlayCue(UiCue.Slider);
                QueueRedraw();
                return true;

            case ArcadeCommand.Secondary:
                _dartsAimDegrees = DartsRules.SnapAngleToSectorCenter(_dartsAimDegrees);
                PlayCue(UiCue.Click);
                QueueRedraw();
                return true;

            case ArcadeCommand.Confirm:
                if (view.ActivePlayerId != localId)
                {
                    string turnOwner = view.ActivePlayerId > 0 ? NameOf(view, view.ActivePlayerId) : "никто";
                    SetNotice("Сейчас ход: " + turnOwner + ". Дождитесь своего броска.", false);
                    PlayCue(UiCue.Denied);
                    return true;
                }

                if (SendInput(view.TableId, ArcadeInputAction.ThrowDart, _dartsAimDegrees, _dartsPower))
                {
                    PlayCue(UiCue.Click);
                }

                return true;

            default:
                return true;
        }
    }

    private bool HandleCardsInput(ArcadeCommand command, ArcadeTableView view, int localId)
    {
        if (view.BettingOpen)
        {
            switch (command)
            {
                case ArcadeCommand.Left:
                    if (SendInput(view.TableId, ArcadeInputAction.CardsBetDown))
                    {
                        PlayCue(UiCue.Slider);
                    }

                    return true;

                case ArcadeCommand.Right:
                    if (SendInput(view.TableId, ArcadeInputAction.CardsBetUp))
                    {
                        PlayCue(UiCue.Slider);
                    }

                    return true;

                case ArcadeCommand.Confirm:
                case ArcadeCommand.Secondary:
                    if (SendInput(view.TableId, ArcadeInputAction.CardsDeal))
                    {
                        PlayCue(UiCue.Confirm);
                    }

                    return true;

                default:
                    return true;
            }
        }

        bool myTurn = view.ActivePlayerId == localId;
        switch (command)
        {
            case ArcadeCommand.Confirm:
                if (!myTurn)
                {
                    string turnOwner = view.ActivePlayerId > 0 ? NameOf(view, view.ActivePlayerId) : "никто";
                    SetNotice("Сейчас ход: " + turnOwner + ".", false);
                    PlayCue(UiCue.Denied);
                    return true;
                }

                if (SendInput(view.TableId, ArcadeInputAction.CardsHit))
                {
                    PlayCue(UiCue.Click);
                }

                return true;

            case ArcadeCommand.Secondary:
            case ArcadeCommand.Down:
                if (!myTurn)
                {
                    return true;
                }

                if (SendInput(view.TableId, ArcadeInputAction.CardsStand))
                {
                    PlayCue(UiCue.Confirm);
                }

                return true;

            default:
                return true;
        }
    }

    private bool SendInput(string tableId, ArcadeInputAction action, double value = 0.0, double value2 = 0.0)
    {
        NetSession? net = _net ?? NetSession.Instance;
        if (net is null || !net.IsActive)
        {
            SetNotice("Сетевая игра недоступна.", true);
            return false;
        }

        bool sent = net.SendArcadeInput(tableId, action, value, value2);
        if (!sent)
        {
            SetNotice("Ввод не отправлен (проверьте соединение).", true);
            return false;
        }

        if (_noticeIsError)
        {
            SetNotice(string.Empty, false);
        }

        return true;
    }

    private static ArcadeSeatView? FindSeat(ArcadeTableView view, int playerId)
    {
        for (int i = 0; i < view.Seats.Count; i++)
        {
            if (view.Seats[i].PlayerId == playerId)
            {
                return view.Seats[i];
            }
        }

        return null;
    }

    private static string NameOf(ArcadeTableView view, int playerId)
    {
        ArcadeSeatView? seat = FindSeat(view, playerId);
        if (seat is not null)
        {
            return seat.Name;
        }

        for (int i = 0; i < view.Observers.Count; i++)
        {
            if (view.Observers[i].PlayerId == playerId)
            {
                return view.Observers[i].Name;
            }
        }

        return "Игрок " + playerId.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string PhaseLabel(ArcadeTableView view) => (ArcadeTablePhase)view.Phase switch
    {
        ArcadeTablePhase.Waiting => "ОЖИДАНИЕ",
        ArcadeTablePhase.Playing => "ИДЁТ МАТЧ",
        ArcadeTablePhase.Finished => "ЗАВЕРШЁН",
        _ => "ЗАКРЫТ",
    };

    private static double SnapPower(double power) => Math.Clamp(Math.Round(power, 4), 0.0, 1.0);

    // ------------------------------------------------------------------ Ввод (клавиатура/пад/мышь)

    private void HandleKeyEvent(InputEventKey keyEvent)
    {
        Key heldKey = GetEffectiveKey(keyEvent);
        if (keyEvent.Pressed && !keyEvent.Echo)
        {
            ArcadeCommand? command = MapKey(keyEvent, heldKey);
            if (command.HasValue)
            {
                if (heldKey != Key.None && MapNavKey(heldKey).HasValue)
                {
                    _heldNavKey = heldKey;
                    _repeatCountdown = NavRepeatDelay;
                }

                HandleCommand(command.Value);
            }

            return;
        }

        if (!keyEvent.Pressed && heldKey == _heldNavKey)
        {
            _heldNavKey = Key.None;
        }
    }

    private void HandleJoyAxis(InputEventJoypadMotion motion)
    {
        if (motion.Axis == JoyAxis.LeftX)
        {
            _stickX = motion.AxisValue;
        }
        else if (motion.Axis == JoyAxis.LeftY)
        {
            _stickY = motion.AxisValue;
        }
        else
        {
            return;
        }

        float threshold = _stickDirection.HasValue ? StickReleaseThreshold : StickPressThreshold;
        ArcadeCommand? direction = null;
        float absX = Math.Abs(_stickX);
        float absY = Math.Abs(_stickY);
        if (absX >= threshold || absY >= threshold)
        {
            if (absX >= absY)
            {
                direction = _stickX < 0f ? ArcadeCommand.Left : ArcadeCommand.Right;
            }
            else
            {
                direction = _stickY < 0f ? ArcadeCommand.Up : ArcadeCommand.Down;
            }
        }

        if (direction == _stickDirection)
        {
            return;
        }

        _stickDirection = direction;
        if (direction.HasValue)
        {
            _repeatCountdown = NavRepeatDelay;
            HandleCommand(direction.Value);
        }
    }

    private void UpdateHover(Vector2 position)
    {
        int hovered = -1;
        for (int i = 0; i < _clickTargets.Count; i++)
        {
            if (_clickTargets[i].Rect.HasPoint(position))
            {
                hovered = i;
                break;
            }
        }

        if (hovered == _hoverIndex)
        {
            return;
        }

        _hoverIndex = hovered;
        if (hovered >= 0)
        {
            ClickTarget target = _clickTargets[hovered];
            if (CurrentView() is null && target.MenuIndex >= 0 && target.MenuIndex != _menuIndex)
            {
                // Наведение мышью двигает тот же выбор, что и стрелки/W/S.
                _menuIndex = target.MenuIndex;
                ClampMenuScroll();
            }

            PlayCue(UiCue.Hover);
        }

        QueueRedraw();
    }

    private void ClickAt(Vector2 position)
    {
        for (int i = 0; i < _clickTargets.Count; i++)
        {
            if (!_clickTargets[i].Rect.HasPoint(position))
            {
                continue;
            }

            _hoverIndex = i;
            ClickTarget target = _clickTargets[i];
            if (CurrentView() is null && target.MenuIndex >= 0)
            {
                _menuIndex = target.MenuIndex;
                ClampMenuScroll();
            }

            target.Action();
            QueueRedraw();
            return;
        }
    }

    private static Key GetEffectiveKey(InputEventKey keyEvent)
        => keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;

    private static ArcadeCommand? MapKey(InputEventKey keyEvent, Key key)
    {
        Key code = keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;
        switch (code)
        {
            case Key.Up:
            case Key.W:
                return ArcadeCommand.Up;
            case Key.Down:
            case Key.S:
                return ArcadeCommand.Down;
            case Key.Left:
            case Key.A:
                return ArcadeCommand.Left;
            case Key.Right:
            case Key.D:
                return ArcadeCommand.Right;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                return ArcadeCommand.Confirm;
            case Key.X:
                return ArcadeCommand.Secondary;
            case Key.R:
                return ArcadeCommand.Restart;
            case Key.Escape:
                return ArcadeCommand.Pause;
            case Key.Tab:
                return keyEvent.ShiftPressed ? ArcadeCommand.TabPrev : ArcadeCommand.TabNext;
            case Key.Q:
                return ArcadeCommand.TabPrev;
            case Key.E:
                return ArcadeCommand.TabNext;
            default:
                return null;
        }
    }

    private static ArcadeCommand? MapNavKey(Key key) => key switch
    {
        Key.Up or Key.W => ArcadeCommand.Up,
        Key.Down or Key.S => ArcadeCommand.Down,
        Key.Left or Key.A => ArcadeCommand.Left,
        Key.Right or Key.D => ArcadeCommand.Right,
        _ => null,
    };

    private static ArcadeCommand? MapJoyButton(JoyButton button) => button switch
    {
        JoyButton.A => ArcadeCommand.Confirm,
        JoyButton.B => ArcadeCommand.Pause,
        JoyButton.X => ArcadeCommand.Secondary,
        JoyButton.Y => ArcadeCommand.Restart,
        JoyButton.Start => ArcadeCommand.Pause,
        JoyButton.Back => ArcadeCommand.Pause,
        JoyButton.LeftShoulder => ArcadeCommand.TabPrev,
        JoyButton.RightShoulder => ArcadeCommand.TabNext,
        JoyButton.DpadUp => ArcadeCommand.Up,
        JoyButton.DpadDown => ArcadeCommand.Down,
        JoyButton.DpadLeft => ArcadeCommand.Left,
        JoyButton.DpadRight => ArcadeCommand.Right,
        _ => null,
    };

    private void UpdateHeldNavigation(double dt)
    {
        ArcadeCommand? held = GetHeldNavigationCommand();
        if (!held.HasValue || !IsNavigationRepeatable(held.Value))
        {
            _repeatCountdown = NavRepeatDelay;
            return;
        }

        _repeatCountdown -= dt;
        int guard = 0;
        while (_repeatCountdown <= 0.0 && guard < MaxRepeatStepsPerFrame)
        {
            _repeatCountdown += NavRepeatInterval;
            guard++;
            HandleCommand(held.Value);
            if (!_isOpen || CurrentView() is null)
            {
                return;
            }
        }

        if (_repeatCountdown <= 0.0)
        {
            _repeatCountdown = NavRepeatInterval;
        }
    }

    private ArcadeCommand? GetHeldNavigationCommand()
    {
        if (_heldNavKey != Key.None)
        {
            return MapNavKey(_heldNavKey);
        }

        return _stickDirection;
    }

    private bool IsNavigationRepeatable(ArcadeCommand command)
    {
        if (command is not (ArcadeCommand.Up or ArcadeCommand.Down or ArcadeCommand.Left or ArcadeCommand.Right))
        {
            return false;
        }

        ArcadeTableView? view = CurrentView();
        if (view is null || view.Phase != (int)ArcadeTablePhase.Playing
            || !ArcadeTableRules.TryParseKind(view.Kind, out ArcadeGameKind kind))
        {
            return false;
        }

        return kind switch
        {
            ArcadeGameKind.Darts => true,
            ArcadeGameKind.Cards => view.BettingOpen && (command is ArcadeCommand.Left or ArcadeCommand.Right),
            _ => false,
        };
    }

    // ------------------------------------------------------------------ Служебное

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }

    private void PlayCue(UiCue cue)
    {
        if (UiSoundsEnabled)
        {
            AudioDirector.PlayUi(cue);
        }
    }

    private void AcquirePointerRelease()
    {
        if (Controls.Instance != null)
        {
            if (!Controls.Current.IsModal())
            {
                Controls.Push(InputContext.StationModal);
                _pushedModalContext = true;
            }

            return;
        }

        if (IsHeadlessDisplay())
        {
            return;
        }

        _previousMouseMode = GodotInput.MouseMode;
        if (_previousMouseMode != GodotInput.MouseModeEnum.Visible)
        {
            GodotInput.MouseMode = GodotInput.MouseModeEnum.Visible;
            _mouseModeCaptured = true;
        }
    }

    private void ReleasePointerState()
    {
        if (_pushedModalContext)
        {
            _pushedModalContext = false;
            if (Controls.Instance != null && Controls.Current == InputContext.StationModal)
            {
                Controls.Pop(InputContext.StationModal);
            }
        }

        if (_mouseModeCaptured)
        {
            _mouseModeCaptured = false;
            if (!IsHeadlessDisplay())
            {
                GodotInput.MouseMode = _previousMouseMode;
            }
        }
    }

    private static bool IsHeadlessDisplay()
        => string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
}
