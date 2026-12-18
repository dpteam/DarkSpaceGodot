using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Audio;
using DarkSpace.Core.Activities;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Chat;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay.Activities;
using DarkSpace.UI.Hud;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// HUD полёта (PS1, 640×480): компактный список экипажа (в сети), текстовый чат с каналами,
/// раскрываемой панелью, историей/прокруткой, счётчиком непрочитанного, быстрыми фразами,
/// полем ввода (<c>Y</c>/<c>R3</c>) и модальным уведомлением о потере связи.
/// </summary>
/// <remarks>
/// <para>
/// Чат живёт и в одиночной игре (локальная история, «Вестник»/Галнет и бортовой ИИ), и в
/// сетевой комнате (<see cref="NetSession"/>: общий/экипаж/рядом/личка, системные сообщения).
/// Вся логика истории, каналов, непрочитанного, фильтра и антиспама — в <see cref="ChatModel"/>,
/// <see cref="ChatInputModel"/>, <see cref="ChatFormatter"/> и <see cref="ChatSinglePlayerService"/>
/// (<c>src/Core/Chat/**</c>); оверлей только рисует и маршрутизирует ввод.
/// </para>
/// <para>
/// Пока открыт ввод чата, оверлей поднимает <see cref="InputContext.FlightModal"/> (полётный ввод
/// заблокирован, мышь видима). <c>Enter</c> — отправить, <c>Esc</c> — закрыть, <c>Tab</c>/клик —
/// канал, <c>↑/↓</c> — история ввода, <c>PgUp/PgDn</c>/колесо — прокрутка истории,
/// <c>Ctrl+V</c> — вставка из буфера; на геймпаде — каналы LB/RB, быстрые фразы D-pad/X/A/B,
/// на тач-экране — касания вкладок/фраз и поле ввода с экранной клавиатурой.
/// </para>
/// <para>
/// Чат-активности экипажа (<c>/quiz</c>, <c>/score</c>, <c>/dice</c>, <c>/coin</c>, <c>/games</c>)
/// обслуживаются <see cref="ChatActivityController"/> поверх обычных сообщений чата; служебный
/// протокол <c>~A~</c> скрывается из ленты, панель вопроса/итогов рисует <see cref="ChatActivityPanel"/>.
/// </para>
/// </remarks>
public partial class CrewOverlay : Control
{
    /// <summary>Время жизни сообщения чата на экране в компактном режиме, секунды.</summary>
    public const double ChatLifeSeconds = 8.0;

    /// <summary>Максимум видимых строк компактной ленты (закрытый чат).</summary>
    public const int MaxVisibleChatLines = 3;

    /// <summary>Максимум видимых строк в раскрытой панели чата.</summary>
    public const int MaxExpandedLines = 9;

    private const int ChatFontSize = 10;
    private const int CrewFontSize = 9;
    private const int CrewHeaderFontSize = 8;
    private const int ModalTitleFontSize = 18;
    private const int ModalTextFontSize = 11;

    // Раскладка в координатах 640×480: компактный чат и строка экипажа — в нижней левой
    // зоне HudLayoutZones.BottomLeftChat; раскрытая панель — в правой колонке (x=326..632),
    // не залезая на нижнюю строку главного промпта (y≥300). При открытом чате фоновый HUD
    // скрывается политикой HudOverlayPolicy.
    private static readonly HudRect ChatZone = HudLayoutZones.BottomLeftChat;
    private const float CrewX = 8.0f;
    private static readonly float CrewY = ChatZone.Y;
    private const float CrewWidth = 196.0f;
    private const float CrewHeight = 13.0f;

    private static readonly float ChatX = ChatZone.X;
    private static readonly float ChatWidth = ChatZone.Width;
    private static readonly float ExpandedTop = HudLayoutZones.RightTracker.Y;
    private static readonly float ExpandedHeight = 246.0f;
    private const float HeaderBaselineOffset = 12.0f;
    private const float TabsOffsetY = 17.0f;
    private const float TabsHeight = 14.0f;
    private static readonly float MessagesTopY = ExpandedTop + 34.0f;
    private static readonly float MessagesBottomBaseline = ExpandedTop + 159.0f;
    private const float ChatLineHeight = 13.0f;
    private static readonly float QuickRowY = ExpandedTop + 162.0f;
    private const float QuickRowHeight = 12.0f;
    private static readonly float ChatInputX = HudLayoutZones.RightTracker.X + 1.0f;
    private static readonly float ChatInputY = ExpandedTop + 175.0f;
    private const float ChatInputWidth = 304.0f;
    private const float ChatInputHeight = 23.0f;

    private static readonly float CompactStatusBaselineOffline = ChatZone.Y + 10.0f;
    private static readonly float CompactStatusBaselineOnline = ChatZone.Y + 24.0f;
    private static readonly float CompactFirstMessageBaselineOffline = ChatZone.Y + 23.0f;
    private static readonly float CompactFirstMessageBaselineOnline = ChatZone.Y + 34.0f;
    private const float CompactLineHeight = 11.0f;
    private const int CompactMessageLinesOffline = 2;
    private const int CompactMessageLinesOnline = 1;
    private const int ExpandedCharsPerLine = 48;
    private const int CompactCharsPerLine = 30;

    private const float TabsPad = 4.0f;
    private const float TabsGap = 2.0f;
    private const float QuickGap = 2.0f;

    private static readonly Color PanelBg = new(0.012f, 0.02f, 0.04f, 0.92f);
    private static readonly Color PanelBorder = new(0.0f, 0.85f, 0.85f, 0.55f);
    private static readonly Color InputBg = new(0.02f, 0.03f, 0.055f, 0.96f);
    private static readonly Color SystemColor = new(1.0f, 0.82f, 0.3f);
    private static readonly Color ErrorColor = new(1.0f, 0.38f, 0.32f);
    private static readonly Color CrewColor = new(0.58f, 0.95f, 0.68f);
    private static readonly Color AiColor = new(0.55f, 0.86f, 1.0f);
    private static readonly Color NewsColor = new(0.90f, 0.72f, 1.0f);
    private static readonly Color PrivateColor = new(1.0f, 0.65f, 0.84f);
    private static readonly Color TextDim = new(0.52f, 0.62f, 0.74f);
    private static readonly Color HintColor = new(0.45f, 0.55f, 0.68f, 0.9f);
    private static readonly Color AccentGreen = new(0.49f, 0.99f, 0.0f);
    private static readonly Color ActivityQuestionColor = new(0.0f, 0.9f, 0.9f);
    private static readonly Color ActivityAckColor = new(0.72f, 0.9f, 1.0f);
    private static readonly Color ActivityRevealColor = new(0.49f, 0.99f, 0.0f);
    private static readonly Color ActivityFinishedColor = new(1.0f, 0.86f, 0.36f);
    private static readonly Color ActivityFunColor = new(0.82f, 0.66f, 1.0f);

    private ChatModel _model = new(localPlayerId: 0);
    private readonly ChatInputModel _input = new();
    private ChatSinglePlayerService? _single;
    private string _localName = "Пилот";
    private bool _localEnabled;
    private bool _singleWelcomeShown;
    private double _time;
    private double _simTime;
    private bool _hasDockSample;
    private bool _lastDocked;
    private string _inputNotice = string.Empty;
    private double _inputNoticeUntil;
    private bool _settingInput;
    private int _quickIndex;

    private LineEdit? _chatInput;
    private ChatActivityPanel? _activityPanel;
    private ChatActivityController? _activity;
    private NetSession? _session;
    private bool _disconnectVisible;
    private string _disconnectText = string.Empty;
    private bool _ambientSuppressed;
    private bool _compactVisible;

    /// <summary>
    /// Виден ли компактный чат в этом кадре. Пустая лента не рисует ни строку-статус, ни фон:
    /// карточка живёт ровно столько же, сколько последнее сообщение (см. <see cref="ChatLifeSeconds"/>).
    /// </summary>
    public bool CompactChatVisible => _compactVisible;

    /// <summary>Открыт ли ввод/панель чата (полётный ввод должен быть заблокирован).</summary>
    public bool ChatOpen { get; private set; }

    /// <summary>
    /// Временно скрыть компактный чат, сетевую панель экипажа и ленту активности, пока открыта
    /// полноэкранная панель (путеводитель, достижения, настройки, пауза и т.п.).
    /// </summary>
    /// <remarks>
    /// При включении открытый ввод чата закрывается, чтобы клавиши и клики уходили панели.
    /// История, непрочитанные и сетевые данные не сбрасываются: при выключении всё возвращается.
    /// Модалка потери связи рисуется и принимает подтверждение даже при подавлении.
    /// </remarks>
    public bool AmbientSuppressed
    {
        get => _ambientSuppressed;
        set
        {
            if (_ambientSuppressed == value)
            {
                return;
            }

            _ambientSuppressed = value;
            if (value)
            {
                CloseChat();
            }

            QueueRedraw();
        }
    }

    /// <summary>Показано ли модальное окно потери связи.</summary>
    public bool DisconnectModalVisible => _disconnectVisible;

    /// <summary>Показывать ли предупреждение «связь с хостом…» (нет снимков > 0.5 с).</summary>
    public bool LinkWarning { get; set; }

    /// <summary>Открыт ли чат или модалка потери связи (блокирует полётный ввод).</summary>
    public bool BlocksFlightInput => ChatOpen || _disconnectVisible;

    /// <summary>Активный канал чата (для отладки/тестов сцены).</summary>
    public ChatChannel ActiveChannel => _model.ActiveChannel;

    /// <summary>Модель чата (для отладки/интеграционных проверок).</summary>
    public ChatModel Model => _model;

    /// <summary>Ввод чата открыт или закрыт (аргумент — открыт ли).</summary>
    public event Action<bool>? ChatStateChanged;

    /// <summary>Игрок подтвердил возврат в меню после потери связи.</summary>
    public event Action? DisconnectConfirmed;

    /// <summary>Отправлено сообщение чата (для звука/лога).</summary>
    public event Action<string>? ChatSent;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        SetProcess(true);

        _session = NetSession.Instance;
        bool online = _session is { IsActive: true };
        _model = new ChatModel(online ? _session!.LocalPlayerId : 1);

        _chatInput = new LineEdit
        {
            Visible = false,
            MaxLength = NetDefaults.MaxChatLength,
            PlaceholderText = "Сообщение чата… (Enter — отправить, Esc — отмена)",
            CaretBlink = true,
            VirtualKeyboardEnabled = true,
        };
        _chatInput.AddThemeFontSizeOverride("font_size", 11);
        _chatInput.AddThemeColorOverride("font_color", new Color(0.85f, 0.95f, 1.0f));
        _chatInput.AddThemeColorOverride("font_placeholder_color", new Color(0.45f, 0.55f, 0.65f));
        _chatInput.AddThemeColorOverride("caret_color", new Color(0.49f, 0.99f, 0.0f));
        _chatInput.AddThemeStyleboxOverride("normal", CreateInputBox(false));
        _chatInput.AddThemeStyleboxOverride("focus", CreateInputBox(true));
        _chatInput.TextSubmitted += OnChatSubmitted;
        _chatInput.TextChanged += OnChatTextChanged;
        AddChild(_chatInput);

        _activityPanel = new ChatActivityPanel { Name = "ChatActivityPanel", Visible = false };
        AddChild(_activityPanel);
        _activityPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        if (_session is not null)
        {
            _session.ChatReceived += OnChatReceived;
            _session.ErrorOccurred += OnErrorOccurred;
            _session.LobbyChanged += OnLobbyChanged;
            _session.PingMarkerReceived += OnPingMarkerReceived;
            ReplayHistory(_session);
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_session is not null)
        {
            _session.ChatReceived -= OnChatReceived;
            _session.ErrorOccurred -= OnErrorOccurred;
            _session.LobbyChanged -= OnLobbyChanged;
            _session.PingMarkerReceived -= OnPingMarkerReceived;
        }
    }

    /// <summary>
    /// Настраивает локальный контекст чата (сид для «Вестника», имя пилота, приветствие в одиночной игре).
    /// Вызывается после добавления оверлея в дерево сцены.
    /// </summary>
    /// <param name="worldSeed">Мировой сид рейса/комнаты.</param>
    /// <param name="playerName">Имя локального игрока в одиночной игре.</param>
    /// <param name="singlePlayer">Одиночный ли рейс (показывать приветствие и периодические новости).</param>
    public void ConfigureLocalChat(ulong worldSeed, string playerName, bool singlePlayer)
    {
        _localName = string.IsNullOrWhiteSpace(playerName) ? "Пилот" : playerName.Trim();
        _localEnabled = true;
        _single = new ChatSinglePlayerService(worldSeed);
        if (singlePlayer && !_singleWelcomeShown)
        {
            _singleWelcomeShown = true;
            IReadOnlyList<ChatSpawn> welcome = _single.Welcome();
            for (int i = 0; i < welcome.Count; i++)
            {
                AddSpawn(welcome[i]);
            }
        }
    }

    /// <summary>
    /// Обновляет контекст полёта: модельное время для сводок «Вестника» и системные сообщения
    /// о стыковке/отстыковке. Вызывается из <c>SystemFlightView.Chat.cs</c>.
    /// </summary>
    /// <param name="simTime">Модельное время текущего снимка, секунды.</param>
    /// <param name="docked">Пристыкован ли корабль сейчас.</param>
    public void UpdateFlightChat(double simTime, bool docked)
    {
        if (double.IsFinite(simTime))
        {
            _simTime = simTime;
        }

        bool online = _session is { IsActive: true };
        if (!online && _single is not null)
        {
            IReadOnlyList<ChatSpawn> feed = _single.Tick(_simTime);
            for (int i = 0; i < feed.Count; i++)
            {
                AddSpawn(feed[i]);
            }
        }

        if (_hasDockSample && docked != _lastDocked)
        {
            _model.AddSystem(
                docked ? "Стыковка со станцией выполнена." : "Корабль отстыковался от станции.",
                _time,
                ChatChannel.System,
                tag: "dock");
        }

        _lastDocked = docked;
        _hasDockSample = true;
    }

    /// <summary>Открывает поле ввода/панель чата (клавиша Y / R3 в полёте).</summary>
    public void OpenChat()
    {
        if (ChatOpen || _chatInput is null || _disconnectVisible || _ambientSuppressed || !IsChatAvailable())
        {
            return;
        }

        ChatOpen = true;
        _model.SetOpen(true);
        _chatInput.Visible = true;
        SetInputText(string.Empty);
        _input.ResetHistoryCursor();
        _quickIndex = 0;
        _inputNotice = string.Empty;
        LayoutChatInput();
        Controls.Push(InputContext.FlightModal);
        _chatInput.GrabFocus();
        _chatInput.CaretColumn = 0;
        ChatStateChanged?.Invoke(true);
        QueueRedraw();
    }

    /// <summary>Закрывает ввод/панель чата (Esc/после отправки).</summary>
    public void CloseChat()
    {
        if (!ChatOpen)
        {
            return;
        }

        ChatOpen = false;
        _model.SetOpen(false);
        if (_chatInput is not null)
        {
            _chatInput.Visible = false;
            SetInputText(string.Empty);
            _chatInput.ReleaseFocus();
        }

        _inputNotice = string.Empty;
        if (Controls.In(InputContext.FlightModal))
        {
            Controls.Pop(InputContext.FlightModal);
        }

        ChatStateChanged?.Invoke(false);
        QueueRedraw();
    }

    /// <summary>Показывает модальное окно потери связи/закрытия комнаты хостом.</summary>
    /// <param name="message">Текст для игрока.</param>
    public void ShowDisconnected(string message)
    {
        CloseChat();
        _disconnectVisible = true;
        _disconnectText = message ?? "Соединение потеряно.";
        Controls.Push(InputContext.FlightModal);
        QueueRedraw();
    }

    /// <summary>Добавляет системное сообщение в ленту (например, «связь с хостом…»).</summary>
    /// <param name="text">Текст.</param>
    public void PushSystem(string text)
    {
        _model.AddSystem(text, _time, ChatChannel.System, tag: "system");
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _time += delta;
        if (_chatInput is not null && _chatInput.Visible)
        {
            LayoutChatInput();
        }

        NetSession? session = _session;
        ChatActivityController? activity = session is { IsActive: true } ? EnsureActivity(session) : _activity;
        activity?.Tick(delta);
        if (_activityPanel is not null)
        {
            _activityPanel.Visible = session is { IsActive: true } && activity is not null
                && activity.HasVisibleContent && !_disconnectVisible && !ChatOpen && !_ambientSuppressed;
        }

        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (_disconnectVisible)
        {
            if (@event.IsActionPressed("ui_accept") || @event.IsActionPressed("ui_cancel"))
            {
                GetViewport().SetInputAsHandled();
                _disconnectVisible = false;
                DisconnectConfirmed?.Invoke();
            }

            return;
        }

        // Пока поверх HUD открыта модальная панель, клики/быстрые ответы/чат принадлежат ей.
        if (_ambientSuppressed)
        {
            return;
        }

        if (ChatOpen)
        {
            HandleChatOpenInput(@event);
            return;
        }

        ChatActivityController? activity = _activity;
        if (activity is { HelpVisible: true } && @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            activity.CloseHelp();
            if (_activityPanel is not null)
            {
                _activityPanel.Visible = activity.HasVisibleContent;
            }

            return;
        }

        // Быстрый ответ 1–4 без открытия чата: только во время вопроса, когда верхний контекст —
        // обычный полёт (пауза/рынок/путеводитель/диалог не перехватываются).
        if (activity is not null
            && _session is { IsActive: true }
            && activity.View.Phase == ActivityPhase.Question
            && Controls.In(InputContext.Flight)
            && TryGetChoiceKey(@event, out int choice))
        {
            GetViewport().SetInputAsHandled();
            ActivityInputResult result = activity.TryDirectAnswer(choice);
            AppendActivityLines(result.LocalLines);
            if (result.Send)
            {
                _session.SendChat(result.Text);
                ChatSent?.Invoke(result.Text);
                AudioDirector.PlayUi(UiCue.Click, -4f);
            }
            else
            {
                AudioDirector.PlayUi(UiCue.Denied, -8f);
            }

            return;
        }

        // Касание/клик по компактной строке чата открывает панель (мышь/тач).
        if (IsChatAvailable() && _compactVisible && Controls.In(InputContext.Flight) && Controls.AppFocused
            && TryGetOverlayPoint(@event, out Vector2 point)
            && CompactStatusRect().HasPoint(point))
        {
            GetViewport().SetInputAsHandled();
            OpenChat();
        }
    }

    private bool IsChatAvailable() => _localEnabled || _session is { IsActive: true };

    private void HandleChatOpenInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
            {
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                if (code == Key.Escape)
                {
                    GetViewport().SetInputAsHandled();
                    CloseChat();
                    return;
                }

                if (key.CtrlPressed && !key.AltPressed && !key.MetaPressed && code == Key.V)
                {
                    GetViewport().SetInputAsHandled();
                    PasteClipboard();
                    return;
                }

                if (code == Key.Tab)
                {
                    GetViewport().SetInputAsHandled();
                    CycleChannel(key.ShiftPressed ? -1 : 1);
                    return;
                }

                if (code == Key.Pageup)
                {
                    GetViewport().SetInputAsHandled();
                    ScrollHistory(3);
                    return;
                }

                if (code == Key.Pagedown)
                {
                    GetViewport().SetInputAsHandled();
                    ScrollHistory(-3);
                    return;
                }

                if (code == Key.Up && !key.CtrlPressed && !key.AltPressed)
                {
                    GetViewport().SetInputAsHandled();
                    HistoryStep(-1);
                    return;
                }

                if (code == Key.Down && !key.CtrlPressed && !key.AltPressed)
                {
                    GetViewport().SetInputAsHandled();
                    HistoryStep(1);
                    return;
                }

                break;
            }

            case InputEventMouseButton mouse when mouse.Pressed:
            {
                if (mouse.ButtonIndex == MouseButton.WheelUp)
                {
                    GetViewport().SetInputAsHandled();
                    ScrollHistory(1);
                    return;
                }

                if (mouse.ButtonIndex == MouseButton.WheelDown)
                {
                    GetViewport().SetInputAsHandled();
                    ScrollHistory(-1);
                    return;
                }

                if (mouse.ButtonIndex == MouseButton.Left)
                {
                    Vector2 point = ToBasePoint(mouse.Position);
                    if (TryHandlePanelClick(point))
                    {
                        GetViewport().SetInputAsHandled();
                    }
                }

                break;
            }

            case InputEventScreenTouch touch when touch.Pressed:
            {
                Vector2 point = ToBasePoint(touch.Position);
                if (TryHandlePanelClick(point))
                {
                    GetViewport().SetInputAsHandled();
                }
                else if (InputFieldRect().HasPoint(point))
                {
                    _chatInput?.GrabFocus();
                }

                break;
            }

            case InputEventJoypadButton button when button.Pressed:
            {
                switch (button.ButtonIndex)
                {
                    case JoyButton.LeftShoulder:
                    case JoyButton.DpadLeft:
                        GetViewport().SetInputAsHandled();
                        CycleChannel(-1);
                        break;
                    case JoyButton.RightShoulder:
                    case JoyButton.DpadRight:
                        GetViewport().SetInputAsHandled();
                        CycleChannel(1);
                        break;
                    case JoyButton.DpadUp:
                        GetViewport().SetInputAsHandled();
                        CycleQuickPhrase(-1);
                        break;
                    case JoyButton.DpadDown:
                        GetViewport().SetInputAsHandled();
                        CycleQuickPhrase(1);
                        break;
                    case JoyButton.X:
                        GetViewport().SetInputAsHandled();
                        SendQuickPhrase(_quickIndex);
                        break;
                    case JoyButton.A:
                        GetViewport().SetInputAsHandled();
                        string current = _chatInput?.Text ?? string.Empty;
                        if (current.Trim().Length > 0)
                        {
                            SubmitCurrentInput(current);
                        }
                        else
                        {
                            SendQuickPhrase(_quickIndex);
                        }

                        break;
                    case JoyButton.B:
                        GetViewport().SetInputAsHandled();
                        CloseChat();
                        break;
                }

                break;
            }
        }
    }

    private bool TryHandlePanelClick(Vector2 point)
    {
        for (int i = 0; i < ChatChannels.Count; i++)
        {
            if (TabRect(i).HasPoint(point))
            {
                _model.SetActiveChannel(ChatChannels.Order[i]);
                QueueRedraw();
                return true;
            }
        }

        for (int i = 0; i < ChatFormatter.QuickPhrases.Count; i++)
        {
            if (QuickRect(i).HasPoint(point))
            {
                _quickIndex = i;
                SendQuickPhrase(i);
                return true;
            }
        }

        return false;
    }

    private void PasteClipboard()
    {
        if (_chatInput is null)
        {
            return;
        }

        string clip;
        try
        {
            clip = DisplayServer.ClipboardGet() ?? string.Empty;
        }
        catch (Exception)
        {
            return;
        }

        string clean = ChatTextSanitizer.Sanitize(clip);
        if (clean.Length == 0)
        {
            return;
        }

        int room = NetDefaults.MaxChatLength - _chatInput.Text.Length;
        if (room <= 0)
        {
            return;
        }

        if (clean.Length > room)
        {
            clean = clean[..room];
        }

        _chatInput.InsertTextAtCaret(clean);
        _input.ResetHistoryCursor();
    }

    private void HistoryStep(int direction)
    {
        if (_chatInput is null)
        {
            return;
        }

        string current = _chatInput.Text;
        string next = direction < 0 ? _input.HistoryPrevious(current) : _input.HistoryNext(current);
        SetInputText(next);
    }

    private void ScrollHistory(int delta)
    {
        IReadOnlyList<ChatMessage> messages = _model.Channel(_model.ActiveChannel).Messages;
        int totalLines = ChatFormatter.BuildLines(messages, ExpandedCharsPerLine).Count;
        int maxOffset = Math.Max(0, totalLines - MaxExpandedLines);
        _model.ScrollBy(delta, maxOffset);
        QueueRedraw();
    }

    private void CycleChannel(int direction)
    {
        _model.CycleChannel(direction);
        _model.ResetScroll();
        QueueRedraw();
    }

    private void CycleQuickPhrase(int direction)
    {
        int count = ChatFormatter.QuickPhrases.Count;
        _quickIndex = ((_quickIndex + direction) % count + count) % count;
        QueueRedraw();
    }

    private void SendQuickPhrase(int index)
    {
        if (_chatInput is null || ChatFormatter.QuickPhrases.Count == 0)
        {
            return;
        }

        int normalized = ((index % ChatFormatter.QuickPhrases.Count) + ChatFormatter.QuickPhrases.Count)
            % ChatFormatter.QuickPhrases.Count;
        _quickIndex = normalized;
        string phrase = ChatFormatter.QuickPhrases[normalized];
        SubmitCurrentInput(phrase);
    }

    private void SetInputText(string text)
    {
        if (_chatInput is null)
        {
            return;
        }

        _settingInput = true;
        _chatInput.Text = text ?? string.Empty;
        _chatInput.CaretColumn = _chatInput.Text.Length;
        _settingInput = false;
    }

    private void OnChatTextChanged(string newText)
    {
        _ = newText;
        if (!_settingInput)
        {
            _input.ResetHistoryCursor();
        }
    }

    private void ShowInputNotice(string text)
    {
        _inputNotice = text ?? string.Empty;
        _inputNoticeUntil = _time + 2.5;
        QueueRedraw();
    }

    private void OnChatSubmitted(string text) => SubmitCurrentInput(text);

    private void SubmitCurrentInput(string? raw)
    {
        string clean = ChatTextSanitizer.Sanitize(raw);
        if (clean.Length == 0)
        {
            CloseChat();
            return;
        }

        if (_model.ActiveChannel == ChatChannel.System)
        {
            ShowInputNotice("Канал «Система» только для чтения.");
            return;
        }

        bool online = _session is { IsActive: true };
        ChatCommand cmd = ChatCommands.Parse(clean);

        // Чат-активности (/games, /quiz, /dice, /coin, /score, /1..4) — только в сети и не в личке.
        if (online && _model.ActiveChannel is not (ChatChannel.Direct or ChatChannel.Onboard) && _activity is not null)
        {
            ActivityInputResult result = _activity.HandleLocalInput(clean);
            AppendActivityLines(result.LocalLines);
            if (!result.Send)
            {
                _input.RememberSent(clean);
                SetInputText(string.Empty);
                CloseChat();
                return;
            }

            if (!string.Equals(result.Text, clean, StringComparison.Ordinal))
            {
                clean = result.Text;
                cmd = ChatCommands.Parse(clean);
            }
        }

        if (TryHandleLocalCommand(cmd, clean))
        {
            return;
        }

        ChatChannel channel = cmd.Kind switch
        {
            ChatCommandKind.Whisper => ChatChannel.Direct,
            ChatCommandKind.Me => ChatChannels.IsWritable(_model.ActiveChannel) ? _model.ActiveChannel : ChatChannel.General,
            _ => _model.ActiveChannel,
        };

        if (cmd.Kind == ChatCommandKind.Whisper && !online)
        {
            _model.AddSystem(
                "В одиночном рейсе некому шептать — напишите в общий канал или спросите «Вестника».",
                _time,
                ChatChannels.IsWritable(_model.ActiveChannel) ? _model.ActiveChannel : ChatChannel.General);
            _input.RememberSent(clean);
            SetInputText(string.Empty);
            return;
        }

        if (channel == ChatChannel.Direct && cmd.Kind != ChatCommandKind.Whisper)
        {
            ShowInputNotice("Личное сообщение: /w имя текст.");
            return;
        }

        if (channel == ChatChannel.Onboard)
        {
            string text = cmd.Kind == ChatCommandKind.Me ? cmd.Text : clean;
            _model.AddLocalPlayer(text, _localName, _time, ChatChannel.Onboard, emote: cmd.Kind == ChatCommandKind.Me);
            IReadOnlyList<ChatSpawn> replies = _single?.OnPlayerMessage(text, ChatChannel.Onboard) ?? Array.Empty<ChatSpawn>();
            for (int i = 0; i < replies.Count; i++)
            {
                AddSpawn(replies[i]);
            }

            _input.RememberSent(clean);
            ChatSent?.Invoke(text);
            CloseChat();
            return;
        }

        ChatSubmitResult submit = _input.Submit(clean, _time);
        if (!submit.Accepted)
        {
            ShowInputNotice(submit.Error);
            return;
        }

        if (online)
        {
            if (cmd.Kind == ChatCommandKind.Whisper)
            {
                _session!.SendChat(cmd.Text, ChatChannel.Direct, cmd.TargetName);
                ChatSent?.Invoke(cmd.Text);
            }
            else if (cmd.Kind == ChatCommandKind.Me)
            {
                _session!.SendChat("/me " + cmd.Text, channel);
                ChatSent?.Invoke("/me " + cmd.Text);
            }
            else
            {
                _session!.SendChat(submit.Text, channel);
                ChatSent?.Invoke(submit.Text);
            }

            CloseChat();
            return;
        }

        bool emote = cmd.Kind == ChatCommandKind.Me;
        string localText = emote ? cmd.Text : submit.Text;
        _model.AddLocalPlayer(localText, _localName, _time, channel, emote);
        if (_single is not null)
        {
            IReadOnlyList<ChatSpawn> replies = _single.OnPlayerMessage(localText, channel);
            for (int i = 0; i < replies.Count; i++)
            {
                AddSpawn(replies[i]);
            }
        }

        ChatSent?.Invoke(localText);
        CloseChat();
    }

    private bool TryHandleLocalCommand(ChatCommand cmd, string clean)
    {
        bool online = _session is { IsActive: true };
        ChatChannel writable = ChatChannels.IsWritable(_model.ActiveChannel) ? _model.ActiveChannel : ChatChannel.General;
        switch (cmd.Kind)
        {
            case ChatCommandKind.Help:
            {
                IReadOnlyList<string> lines = ChatFormatter.HelpLines();
                for (int i = 0; i < lines.Count; i++)
                {
                    _model.AddSystem(lines[i], _time, writable, tag: "help");
                }

                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.Channel:
            {
                if (cmd.IsValid)
                {
                    _model.SetActiveChannel(cmd.Channel);
                }
                else
                {
                    ShowInputNotice("Каналы: общий, экипаж, рядом, вестник, личка, система.");
                }

                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.Clear:
            {
                ChatChannel active = _model.ActiveChannel;
                _model.ClearChannel(active);
                _model.AddSystem("Канал очищен.", _time, writable, tag: "help");
                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.Filter:
            {
                if (cmd.IsValid)
                {
                    _model.FilterEnabled = cmd.ToggleOn;
                    _model.AddSystem(
                        cmd.ToggleOn ? "Фильтр чата: ВКЛ." : "Фильтр чата: ВЫКЛ.",
                        _time,
                        writable,
                        tag: "help");
                    ShowInputNotice(cmd.ToggleOn ? "Фильтр чата включён." : "Фильтр чата выключен.");
                }
                else
                {
                    ShowInputNotice("Использование: /filter on|off");
                }

                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.Who:
            {
                _model.AddSystem(BuildRosterLine(), _time, writable, tag: "help");
                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.Ping:
            {
                _model.AddSystem("Понг: бортовая шина отвечает.", _time, writable, tag: "help");
                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.News:
            {
                _model.SetActiveChannel(ChatChannel.Onboard);
                AddSpawn(_single?.NextNews()
                    ?? new ChatSpawn(ChatChannel.Onboard, ChatMessageKind.News, "Галнет молчит: связи с редакцией нет."));
                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.Ai:
            {
                if (!cmd.IsValid)
                {
                    ShowInputNotice("Использование: /ai вопрос");
                    return true;
                }

                _model.SetActiveChannel(ChatChannel.Onboard);
                _model.AddLocalPlayer(cmd.Text, _localName, _time, ChatChannel.Onboard);
                AddSpawn(_single?.AnswerAi(cmd.Text)
                    ?? new ChatSpawn(ChatChannel.Onboard, ChatMessageKind.Ai, "«Вестник» молчит: нет связи."));
                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.Echo:
            {
                if (!cmd.IsValid)
                {
                    ShowInputNotice("Использование: /echo текст");
                    return true;
                }

                _model.AddSystem("ЭХО: " + cmd.Text, _time, writable, tag: "echo");
                _input.RememberSent(clean);
                SetInputText(string.Empty);
                return true;
            }

            case ChatCommandKind.Me:
            {
                if (!cmd.IsValid)
                {
                    ShowInputNotice("Использование: /me действие");
                    return true;
                }

                return false;
            }

            case ChatCommandKind.Whisper:
            {
                if (!cmd.IsValid)
                {
                    ShowInputNotice("Использование: /w имя текст");
                    return true;
                }

                if (!online)
                {
                    _model.AddSystem(
                        "В одиночном рейсе некому шептать — напишите в общий канал или спросите «Вестника».",
                        _time,
                        writable);
                    _input.RememberSent(clean);
                    SetInputText(string.Empty);
                    return true;
                }

                return false;
            }

            default:
                return false;
        }
    }

    private string BuildRosterLine()
    {
        LobbyState? lobby = _session?.Lobby;
        if (_session is not { IsActive: true } || lobby?.Players is not { Count: > 0 } players)
        {
            return "В канале: только вы (" + _localName + ").";
        }

        var builder = new StringBuilder("В канале: ");
        for (int i = 0; i < players.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            builder.Append(players[i].Name);
            if (players[i].PlayerId == _session.LocalPlayerId)
            {
                builder.Append(" (вы)");
            }
        }

        builder.Append('.');
        return builder.ToString();
    }

    private void AddSpawn(ChatSpawn spawn)
    {
        switch (spawn.Kind)
        {
            case ChatMessageKind.Ai:
                _model.AddAi(spawn.Text, _time);
                break;
            case ChatMessageKind.News:
                _model.AddNews(spawn.Text, _time);
                break;
            default:
                _model.AddSystem(spawn.Text, _time, spawn.Channel, tag: "spawn");
                break;
        }
    }

    private void ReplayHistory(NetSession session)
    {
        IReadOnlyList<NetChatEntry> history = session.ChatHistory;
        for (int i = 0; i < history.Count; i++)
        {
            if (ChatActivityProtocol.IsProtocol(history[i].Text))
            {
                continue;
            }

            AddNetEntry(history[i]);
        }
    }

    private ChatActivityController? EnsureActivity(NetSession session)
    {
        if (_activity is null)
        {
            _activity = new ChatActivityController(session.IsHost, session.LocalPlayerId, session.WorldSeed, session.SendChat);
            _activityPanel?.Initialize(_activity);
            ApplyRoster(session);
        }

        return _activity;
    }

    private void OnLobbyChanged()
    {
        if (_session is { IsActive: true } session)
        {
            EnsureActivity(session);
            ApplyRoster(session);
        }
    }

    private void ApplyRoster(NetSession session)
    {
        if (_activity is null)
        {
            return;
        }

        var players = new List<KeyValuePair<int, string>>();
        LobbyState? lobby = session.Lobby;
        if (lobby?.Players is { } list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                players.Add(new KeyValuePair<int, string>(list[i].PlayerId, list[i].Name ?? string.Empty));
            }
        }

        _activity.SetRoster(players);
    }

    private void OnPingMarkerReceived(PingMarkerMessage message)
    {
        string name = string.IsNullOrWhiteSpace(message.PlayerName) ? "Игрок" : message.PlayerName;
        string title = PingMarkerCatalog.TryParseWire(message.Kind, out PingMarkerKind kind)
            ? PingMarkerCatalog.Items[PingMarkerCatalog.IndexOf(kind)].Title
            : message.Kind;
        _model.AddSystem($"{name}: пинг «{title}».", _time, ChatChannel.System, tag: "ping");
    }

    private static bool TryGetChoiceKey(InputEvent @event, out int choice)
    {
        choice = 0;
        if (@event is not InputEventKey key || !key.Pressed || key.Echo || key.CtrlPressed || key.AltPressed || key.MetaPressed || key.ShiftPressed)
        {
            return false;
        }

        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        switch (code)
        {
            case Key.Key1:
            case Key.Kp1:
                choice = 1;
                return true;
            case Key.Key2:
            case Key.Kp2:
                choice = 2;
                return true;
            case Key.Key3:
            case Key.Kp3:
                choice = 3;
                return true;
            case Key.Key4:
            case Key.Kp4:
                choice = 4;
                return true;
            default:
                return false;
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

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(640.0f, 480.0f);
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        NetSession? session = _session;
        bool online = session is { IsActive: true };
        if (!online && !_localEnabled)
        {
            _compactVisible = false;
            if (_disconnectVisible)
            {
                DrawDisconnectModal(font);
            }

            return;
        }

        if (!_disconnectVisible && !_ambientSuppressed)
        {
            if (online)
            {
                DrawCrewPanel(font, session!);
            }

            if (_localEnabled || online)
            {
                DrawChat(font);
            }
        }
        else
        {
            _compactVisible = false;
        }

        if (_disconnectVisible)
        {
            DrawDisconnectModal(font);
        }
    }

    private void DrawCrewPanel(Font font, NetSession session)
    {
        DrawRect(new Rect2(CrewX, CrewY, CrewWidth, CrewHeight), PanelBg);
        DrawRect(new Rect2(CrewX, CrewY, CrewWidth, CrewHeight), LinkWarning ? ErrorColor : PanelBorder, false, 1f);

        string header = new StringBuilder("СЕТЬ")
            .Append(" · ").Append(session.RoomCode.Length > 0 ? "КОД " + session.RoomCode : "LAN")
            .Append(" · ").Append(session.IsHost ? "ХОСТ" : session.PingMs > 0 ? session.PingMs.ToString(CultureInfo.InvariantCulture) + " мс" : "… мс").ToString();
        if (LinkWarning)
        {
            header = "СВЯЗЬ С ХОСТОМ…";
        }

        // Компактная однострочная полоса экипажа в нижней левой зоне: имя/роль/пинг игроков
        // перечисляются в той же строке, чтобы не занимать отдельную панель поверх помощи/чата.
        LobbyState? lobby = session.Lobby;
        IReadOnlyList<LobbyPlayerDto>? players = lobby?.Players;
        if (players is not null && players.Count > 0)
        {
            var names = new StringBuilder(header);
            for (int i = 0; i < players.Count; i++)
            {
                LobbyPlayerDto player = players[i];
                NetRole role = MultiplayerText.ParseRole(player.Role);
                int ping = player.PingMs;
                if (session.IsClient && player.PlayerId == session.LocalPlayerId)
                {
                    ping = Math.Max(ping, session.PingMs);
                }

                string pingText = player.IsHost ? "хост" : ping > 0 ? ping.ToString(CultureInfo.InvariantCulture) : "…";
                names.Append(" · ").Append(player.Name).Append(player.IsHost ? "★" : string.Empty)
                    .Append(' ').Append(MultiplayerText.RoleShort(role)).Append(' ').Append(pingText);
            }

            header = names.ToString();
        }

        string fitted = FitText(font, header, CrewWidth - 10f, CrewHeaderFontSize);
        DrawString(
            font,
            new Vector2(CrewX + 5f, CrewY + 9f),
            fitted,
            HorizontalAlignment.Left,
            -1f,
            CrewHeaderFontSize,
            LinkWarning ? ErrorColor : new Color(0f, 0.9f, 0.9f, 0.9f));
    }

    private void DrawChat(Font font)
    {
        if (ChatOpen)
        {
            _compactVisible = false;
            DrawExpandedChat(font);
            return;
        }

        DrawCompactChat(font);
    }

    /// <summary>
    /// Время жизни строки компактной ленты. При включённом авто-скрытии ambient-строк (раздел
    /// «ИНТЕРФЕЙС / HUD») чат не висит дольше паузы без событий, но раскрытая панель не затрагивается.
    /// </summary>
    /// <param name="kind">Тип сообщения (системные живут немного дольше).</param>
    /// <returns>Секунды до исчезновения строки.</returns>
    private static double CompactLineLifeSeconds(ChatMessageKind kind)
    {
        double baseLife = kind is ChatMessageKind.System or ChatMessageKind.Activity
            ? ChatLifeSeconds * 1.5
            : ChatLifeSeconds;
        HudSettings hud = HudSettingsAccess.Current;
        if (!hud.AutoHideAmbient)
        {
            return baseLife;
        }

        double idleLimit = Math.Clamp(
            hud.AmbientIdleSeconds,
            HudSettings.MinAmbientIdleSeconds,
            HudSettings.MaxAmbientIdleSeconds);
        return Math.Min(baseLife, idleLimit);
    }

    private void DrawCompactChat(Font font)
    {
        double now = _time;
        ChatChannelModel channel = _model.Channel(_model.ActiveChannel);
        IReadOnlyList<ChatMessage> messages = channel.Messages;
        var visibleMessages = new List<ChatMessage>();
        for (int i = messages.Count - 1; i >= 0 && visibleMessages.Count < 12; i--)
        {
            ChatMessage message = messages[i];
            double life = CompactLineLifeSeconds(message.Kind);
            if (message.TimeSeconds + life > now)
            {
                visibleMessages.Add(message);
            }
        }

        int drawn = 0;
        bool online = _session is { IsActive: true };
        float statusBaseline = online ? CompactStatusBaselineOnline : CompactStatusBaselineOffline;
        float firstBaseline = online ? CompactFirstMessageBaselineOnline : CompactFirstMessageBaselineOffline;
        int maxLines = online ? CompactMessageLinesOnline : CompactMessageLinesOffline;
        if (visibleMessages.Count > 0)
        {
            visibleMessages.Reverse();

            // Перенос по словам вместо обрезки: два системных уведомления (стыковка/отстыковка)
            // помещаются двумя строками и не наезжают друг на друга и на строку-статус.
            IReadOnlyList<ChatDisplayLine> lines = ChatFormatter.BuildLines(visibleMessages, CompactCharsPerLine);
            const double fadeEdge = 1.5;
            int start = Math.Max(0, lines.Count - maxLines);
            for (int i = start; i < lines.Count; i++)
            {
                ChatDisplayLine line = lines[i];
                double life = CompactLineLifeSeconds(line.Kind);
                double remaining = line.TimeSeconds + life - now;
                if (remaining <= 0.0)
                {
                    continue;
                }

                float alpha = (float)Math.Clamp(remaining / fadeEdge, 0.0, 1.0);
                Color color = ColorForLine(line);
                color = new Color(color.R, color.G, color.B, alpha);
                string fitted = FitText(font, line.Text, ChatWidth - 10f, ChatFontSize);
                float width = Math.Min(ChatWidth, font.GetStringSize(fitted, HorizontalAlignment.Left, -1f, ChatFontSize).X + 10f);
                float baseline = firstBaseline + ((i - start) * CompactLineHeight);
                DrawRect(new Rect2(ChatX, baseline - 9f, width, 11f), new Color(0.01f, 0.015f, 0.03f, 0.62f * alpha));
                DrawString(font, new Vector2(ChatX + 4f, baseline), fitted, HorizontalAlignment.Left, -1f, ChatFontSize, color);
                drawn++;
            }
        }

        // Пустая/оттихшая лента не оставляет вечную строку-статус: карточка убирается сама.
        _compactVisible = HudAmbientPolicy.ShowAmbientChat(drawn);
        if (!_compactVisible)
        {
            return;
        }

        // Компактная строка-статус: подсказка открытия, текущий канал и счётчик непрочитанного.
        int unread = _model.UnreadTotal;
        HudSettings hud = HudSettingsAccess.Current;
        double lastMessageTime = _model.LastMessage?.TimeSeconds ?? _time;
        bool showStatus = unread > 0
            || !HudVisibilityPolicy.AmbientIdle(hud, _time - lastMessageTime);
        if (!showStatus)
        {
            return;
        }

        string status = $"{Controls.Prompt(InputAction.FlightChat)} чат · {ChatFormatter.ChannelLabel(_model.ActiveChannel)}";
        DrawString(font, new Vector2(ChatX + 4f, statusBaseline), status, HorizontalAlignment.Left, ChatWidth - 10f, CrewHeaderFontSize, new Color(0.56f, 0.68f, 0.82f, 0.9f));
        if (unread > 0)
        {
            string badge = "● " + unread.ToString(CultureInfo.InvariantCulture);
            DrawString(font, new Vector2(ChatX + 4f, statusBaseline), badge, HorizontalAlignment.Right, ChatWidth - 8f, CrewHeaderFontSize, AccentGreen);
        }
    }

    private void DrawExpandedChat(Font font)
    {
        DrawRect(new Rect2(ChatX, ExpandedTop, ChatWidth, ExpandedHeight), PanelBg);
        DrawRect(new Rect2(ChatX, ExpandedTop, ChatWidth, ExpandedHeight), new Color(0.49f, 0.99f, 0.0f, 0.75f), false, 1f);

        // Заголовок: название чата/канал/прокрутка и подсказка управления (или уведомление).
        string header = $"ЧАТ · {ChatFormatter.ChannelLabel(_model.ActiveChannel)}";
        if (_model.ScrollOffset > 0)
        {
            header += $" · ▲{_model.ScrollOffset}";
        }

        DrawString(font, new Vector2(ChatX + 4f, ExpandedTop + HeaderBaselineOffset), header, HorizontalAlignment.Left, 120f, 8, AccentGreen);
        string hint = _inputNotice.Length > 0 && _inputNoticeUntil > _time
            ? _inputNotice
            : Controls.ChatHint();
        Color hintColor = _inputNotice.Length > 0 && _inputNoticeUntil > _time ? ErrorColor : HintColor;
        string fittedHint = FitText(font, hint, ChatWidth - 92f, 7);
        DrawString(font, new Vector2(ChatX + 4f, ExpandedTop + HeaderBaselineOffset), fittedHint, HorizontalAlignment.Right, ChatWidth - 8f, 7, hintColor);

        // Вкладки каналов.
        for (int i = 0; i < ChatChannels.Count; i++)
        {
            ChatChannel channel = ChatChannels.Order[i];
            Rect2 rect = TabRect(i);
            bool active = channel == _model.ActiveChannel;
            int channelUnread = _model.Unread(channel);
            DrawRect(rect, active ? new Color(0.04f, 0.10f, 0.08f, 0.98f) : new Color(0.02f, 0.03f, 0.055f, 0.92f));
            DrawRect(rect, active ? AccentGreen : new Color(0.0f, 0.85f, 0.85f, 0.35f), false, 1f);
            string label = ChatFormatter.ChannelShort(channel);
            if (!active && channelUnread > 0)
            {
                label += "•" + channelUnread.ToString(CultureInfo.InvariantCulture);
            }

            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 10f),
                FitText(font, label, rect.Size.X - 2f, 8),
                HorizontalAlignment.Center,
                HudTextFit.SafeWrapWidth(rect.Size.X, 8),
                8,
                active ? AccentGreen : channelUnread > 0 ? SystemColor : TextDim);
        }

        // История активного канала с прокруткой.
        ChatChannelModel channelModel = _model.Channel(_model.ActiveChannel);
        IReadOnlyList<ChatMessage> messages = channelModel.Messages;
        IReadOnlyList<ChatDisplayLine> lines = ChatFormatter.BuildLines(messages, ExpandedCharsPerLine);
        if (lines.Count == 0)
        {
            DrawString(font, new Vector2(ChatX + 6f, MessagesTopY + 12f), "История пуста. Напишите сообщение или /help.", HorizontalAlignment.Left, ChatWidth - 12f, 9, TextDim);
        }
        else
        {
            int maxOffset = Math.Max(0, lines.Count - MaxExpandedLines);
            int offset = Math.Clamp(_model.ScrollOffset, 0, maxOffset);
            int end = Math.Max(0, lines.Count - offset);
            int start = Math.Max(0, end - MaxExpandedLines);
            int count = end - start;
            for (int i = 0; i < count; i++)
            {
                ChatDisplayLine line = lines[start + i];
                float baseline = MessagesBottomBaseline - ((count - 1 - i) * ChatLineHeight);
                Color color = ColorForLine(line);
                if (line.Continuation)
                {
                    color = new Color(color.R, color.G, color.B, color.A * 0.9f);
                }

                DrawString(font, new Vector2(ChatX + 5f, baseline), FitText(font, line.Text, ChatWidth - 10f, ChatFontSize), HorizontalAlignment.Left, -1f, ChatFontSize, color);
            }
        }

        // Быстрые фразы (геймпад/тач/мышь).
        for (int i = 0; i < ChatFormatter.QuickPhrases.Count; i++)
        {
            Rect2 rect = QuickRect(i);
            bool selected = i == _quickIndex;
            DrawRect(rect, selected ? new Color(0.04f, 0.10f, 0.08f, 0.98f) : new Color(0.02f, 0.03f, 0.055f, 0.92f));
            DrawRect(rect, selected ? new Color(0.49f, 0.99f, 0.0f, 0.75f) : new Color(0.0f, 0.85f, 0.85f, 0.28f), false, 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 9f),
                FitText(font, ChatFormatter.QuickPhrases[i], rect.Size.X - 2f, 8),
                HorizontalAlignment.Center,
                HudTextFit.SafeWrapWidth(rect.Size.X, 8),
                8,
                selected ? AccentGreen : new Color(0.72f, 0.82f, 0.92f));
        }
    }

    private static Color ColorForLine(ChatDisplayLine line)
    {
        switch (line.Kind)
        {
            case ChatMessageKind.Activity:
                return ActivityColor(line.Tag);
            case ChatMessageKind.System:
                return SystemColor;
            case ChatMessageKind.Ai:
                return AiColor;
            case ChatMessageKind.News:
                return NewsColor;
            case ChatMessageKind.Crew:
                return CrewColor;
            case ChatMessageKind.Private:
                return PrivateColor;
            default:
                return line.FromPlayerId > 0 ? MultiplayerText.PlayerColor(line.FromPlayerId) : PsxMenuTheme.TextMain;
        }
    }

    private static Color ActivityColor(string tag) => tag switch
    {
        nameof(ActivityFeedKind.Question) => ActivityQuestionColor,
        nameof(ActivityFeedKind.Ack) => ActivityAckColor,
        nameof(ActivityFeedKind.Reveal) => ActivityRevealColor,
        nameof(ActivityFeedKind.Finished) => ActivityFinishedColor,
        nameof(ActivityFeedKind.Score) => ActivityQuestionColor,
        nameof(ActivityFeedKind.Fun) => ActivityFunColor,
        _ => SystemColor,
    };

    private static Rect2 TabRect(int index)
    {
        float total = ChatWidth - (TabsPad * 2f);
        float width = (total - (TabsGap * (ChatChannels.Count - 1))) / ChatChannels.Count;
        float x = ChatX + TabsPad + (index * (width + TabsGap));
        float y = ExpandedTop + TabsOffsetY;
        return new Rect2(x, y, width, TabsHeight);
    }

    private static Rect2 QuickRect(int index)
    {
        float total = ChatWidth - (TabsPad * 2f);
        float count = ChatFormatter.QuickPhrases.Count;
        float width = (total - (QuickGap * (count - 1))) / count;
        float x = ChatX + TabsPad + (index * (width + QuickGap));
        return new Rect2(x, QuickRowY, width, QuickRowHeight);
    }

    private Rect2 CompactStatusRect()
    {
        // Вся компактная карточка кликабельна (статус + строки уведомлений) в пределах зоны.
        return new Rect2(ChatX, ChatZone.Y, ChatWidth, ChatZone.Height);
    }

    private static Rect2 InputFieldRect()
        => new(ChatInputX, ChatInputY, ChatInputWidth, ChatInputHeight);

    private void DrawDisconnectModal(Font font)
    {
        DrawRect(new Rect2(0f, 0f, 640f, 480f), new Color(0f, 0f, 0f, 0.68f));
        const float x = 120f;
        const float y = 168f;
        const float w = 400f;
        const float h = 132f;
        DrawRect(new Rect2(x, y, w, h), new Color(0.02f, 0.025f, 0.045f, 0.98f));
        DrawRect(new Rect2(x, y, w, h), ErrorColor, false, 2f);
        DrawString(font, new Vector2(x + 16f, y + 28f), "СВЯЗЬ ПОТЕРЯНА", HorizontalAlignment.Left, -1f, ModalTitleFontSize, ErrorColor);
        DrawString(font, new Vector2(x + 16f, y + 78f), FitText(font, _disconnectText, w - 32f, ModalTextFontSize), HorizontalAlignment.Left, -1f, ModalTextFontSize, new Color(0.85f, 0.9f, 0.95f));
        DrawString(font, new Vector2(x + 16f, y + 112f), "Enter / Esc — вернуться в главное меню", HorizontalAlignment.Left, -1f, ModalTextFontSize, new Color(0f, 0.9f, 0.9f));
    }

    private void LayoutChatInput()
    {
        if (_chatInput is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(640.0f, 480.0f);
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        float offX = Mathf.Round((size.X - (640.0f * scale)) * 0.5f);
        float offY = Mathf.Round((size.Y - (480.0f * scale)) * 0.5f);
        _chatInput.Position = new Vector2(offX + (ChatInputX * scale), offY + (ChatInputY * scale));
        _chatInput.Size = new Vector2(ChatInputWidth * scale, ChatInputHeight * scale);
    }

    private Vector2 ToBasePoint(Vector2 viewportPoint)
    {
        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(640.0f, 480.0f);
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return new Vector2(-1f, -1f);
        }

        float offX = Mathf.Round((size.X - (640.0f * scale)) * 0.5f);
        float offY = Mathf.Round((size.Y - (480.0f * scale)) * 0.5f);
        return new Vector2((viewportPoint.X - offX) / scale, (viewportPoint.Y - offY) / scale);
    }

    private bool TryGetOverlayPoint(InputEvent @event, out Vector2 point)
    {
        switch (@event)
        {
            case InputEventMouseButton mouse when mouse.Pressed && mouse.ButtonIndex == MouseButton.Left:
                point = ToBasePoint(mouse.Position);
                return true;
            case InputEventScreenTouch touch when touch.Pressed:
                point = ToBasePoint(touch.Position);
                return true;
            default:
                point = default;
                return false;
        }
    }

    private void OnChatReceived(NetChatEntry entry)
    {
        NetSession? session = _session;
        if (session is not { IsActive: true })
        {
            return;
        }

        if (!entry.IsSystem && entry.Channel is ChatChannel.General or ChatChannel.Crew or ChatChannel.Local)
        {
            ChatActivityController? activity = EnsureActivity(session);
            if (activity is not null)
            {
                ActivityInboundResult result = activity.OnChatReceived(entry.From, entry.FromName, entry.Text, entry.IsSystem);
                AppendActivityLines(result.FeedLines);
                if (result.SuppressGeneric)
                {
                    return;
                }
            }
        }

        AddNetEntry(entry);
    }

    private void AddNetEntry(NetChatEntry entry)
    {
        if (entry.IsSystem || entry.Channel == ChatChannel.System || entry.From <= 0)
        {
            _model.AddSystem(entry.Text, _time, ChatChannel.System, tag: "net");
            return;
        }

        ChatChannel channel = entry.Channel == ChatChannel.Onboard ? ChatChannel.General : entry.Channel;
        string text = entry.Text ?? string.Empty;
        bool emote = false;
        if (text.StartsWith("/me ", StringComparison.Ordinal))
        {
            emote = true;
            text = text[4..].Trim();
        }

        if (text.Length == 0)
        {
            return;
        }

        _model.AddIncomingPlayer(
            channel,
            entry.From,
            entry.FromName,
            text,
            _time,
            entry.To,
            entry.ToName ?? string.Empty,
            emote);
    }

    private void AppendActivityLines(IReadOnlyList<ActivityFeedLine> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            ActivityFeedLine line = lines[i];
            _model.AddActivity(line.Text, _time, line.Kind.ToString());
            PlayFeedCue(line.Kind);
        }
    }

    private static void PlayFeedCue(ActivityFeedKind kind)
    {
        switch (kind)
        {
            case ActivityFeedKind.Question:
                AudioDirector.PlayUi(UiCue.MapPing, -5f);
                break;
            case ActivityFeedKind.Ack:
                AudioDirector.PlayUi(UiCue.Click, -8f);
                break;
            case ActivityFeedKind.Reveal:
                AudioDirector.PlayUi(UiCue.Confirm, -5f);
                break;
            case ActivityFeedKind.Finished:
                AudioDirector.PlayUi(UiCue.Confirm, 0f);
                break;
            case ActivityFeedKind.Fun:
                AudioDirector.PlayUi(UiCue.Click, -5f);
                break;
            case ActivityFeedKind.Notice:
                AudioDirector.PlayUi(UiCue.Denied, -7f);
                break;
            case ActivityFeedKind.Info:
                AudioDirector.PlayUi(UiCue.PanelOpen, -7f);
                break;
        }
    }

    private void OnErrorOccurred(string message)
    {
        // Ошибки-отказы команд уже приходят в ленту чата как системные сообщения; здесь хуков не нужно.
        _ = message;
    }

    private static string FitText(Font font, string text, float maxWidth, int fontSize)
    {
        if (text.Length == 0)
        {
            return text;
        }

        // Обрезка по словам: длинная системная строка не превращается в «Стыковка со станцие…».
        return HudTextLayout.FitWordsMeasured(
            text,
            value => font.GetStringSize(value, HorizontalAlignment.Left, -1f, fontSize).X,
            maxWidth);
    }

    private static StyleBoxFlat CreateInputBox(bool focused)
    {
        return new StyleBoxFlat
        {
            BgColor = InputBg,
            BorderColor = focused ? new Color(0.49f, 0.99f, 0f, 0.9f) : new Color(0f, 0.85f, 0.85f, 0.5f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomLeft = 0,
            CornerRadiusBottomRight = 0,
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 2,
            ContentMarginBottom = 2,
        };
    }
}
