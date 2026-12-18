using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Chat;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.UI;
using DarkSpace.UI.Hud;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Текстовый чат станционного хаба и сетевого лобби (PS1, 640×480, самодрисованный).
/// </summary>
/// <remarks>
/// <para>
/// Закрытый чат занимает компактную зону <see cref="HudLayoutZones.StationChat"/> справа внизу и не
/// перекрывает ни одну зарезервированную зону HUD станции; ввод при этом не перехватывается и
/// движение по хабу не блокируется. Открывается клавишей <c>Y</c>, <c>R3</c> или касанием/кликом по
/// компактной плашке. Раскрытая панель — модальная: владелец (контроллер хаба/лобби) на время
/// открытия прячет свои плашки и вызывает <c>SetInputBlocked(true)</c>, поэтому хаб не ходит под чатом.
/// Закрытие — <c>Esc</c>/<c>B</c>, после отправки сообщения или клика мимо панели.
/// </para>
/// <para>
/// Вся логика каналов, истории, непрочитанного, кулдаунов и слэш-команд живёт в
/// <see cref="HubChatAdapter"/> и <c>src/Core/Chat/**</c>; оверлей только рисует и маршрутизирует
/// ввод. В сети сообщения уходят через <see cref="NetSession.SendChat(string, ChatChannel, string?)"/>, в одиночном хабе —
/// локальным эхом с детерминированными ответами «Вестника». Никаких новых сцен и загрузок:
/// чат — часть того же бесшовного мира, что и станция/лобби.
/// </para>
/// </remarks>
public partial class HubChatOverlay : Control
{
    /// <summary>Символов в строке компактной плашки (закрытый чат).</summary>
    public const int CompactCharsPerLine = 32;

    /// <summary>Максимум строк компактной плашки.</summary>
    public const int CompactLines = 2;

    /// <summary>Символов в строке раскрытой панели.</summary>
    public const int PanelCharsPerLine = HubChatAdapter.DefaultCharsPerLine;

    /// <summary>Строк истории в раскрытой панели.</summary>
    public const int PanelVisibleLines = HubChatAdapter.DefaultVisibleLines;

    private const int ChatFontSize = 10;
    private const int SmallFontSize = 8;
    private const int HeaderFontSize = 9;

    private static readonly HudRect CompactZone = HudLayoutZones.StationChat;

    // В лобби нет свободной зоны HUD станции: показываем однострочную плашку над нижней строкой
    // (область пустой/ошибочной подписи), чтобы не перекрывать кнопки «Начать/Готов/Выйти».
    private static readonly Rect2 LobbyCompactRect = new(408f, 428f, 224f, 20f);

    // Раскрытая панель — модальная: владелец прячет HUD хаба и снимает промпты. Панель не заходит
    // на верхнюю строку станции (y < 26) и на зону нижней подсказки (y ≥ 454).
    private const float PanelX = 96f;
    private const float PanelY = 30f;
    private const float PanelWidth = 448f;
    private const float PanelHeight = 418f;
    private const float PanelPad = 8f;
    private const float HeaderBaseline = PanelY + 14f;
    private const float TabsTop = PanelY + 20f;
    private const float TabsHeight = 14f;
    private const float TabsGap = 2f;
    private const float MessagesTopBaseline = PanelY + 74f;
    private const float ChatLineHeight = 13f;
    private const float QuickRowY = PanelY + 320f;
    private const float QuickRowHeight = 14f;
    private const float QuickGap = 2f;
    private const float InputY = PanelY + 340f;
    private const float InputHeight = 24f;
    private const float HintBaseline = PanelY + 410f;

    private static readonly Color PanelBg = new(0.012f, 0.02f, 0.04f, 0.94f);
    private static readonly Color PanelBorder = new(0.0f, 0.85f, 0.85f, 0.55f);
    private static readonly Color InputBg = new(0.02f, 0.03f, 0.055f, 0.98f);
    private static readonly Color SystemColor = new(1.0f, 0.82f, 0.3f);
    private static readonly Color ErrorColor = new(1.0f, 0.38f, 0.32f);
    private static readonly Color CrewColor = new(0.58f, 0.95f, 0.68f);
    private static readonly Color AiColor = new(0.55f, 0.86f, 1.0f);
    private static readonly Color NewsColor = new(0.90f, 0.72f, 1.0f);
    private static readonly Color PrivateColor = new(1.0f, 0.65f, 0.84f);
    private static readonly Color TextDim = new(0.52f, 0.62f, 0.74f);
    private static readonly Color HintColor = new(0.45f, 0.55f, 0.68f, 0.9f);
    private static readonly Color AccentGreen = new(0.49f, 0.99f, 0.0f);

    private readonly List<Rect2> _tabRects = new();
    private readonly List<Rect2> _quickRects = new();
    private HubChatAdapter? _adapter;
    private Func<bool>? _canOpen;
    private string _fallbackName = "Пилот";
    private ulong _worldSeed;
    private bool _subscribed;
    private bool _settingInput;
    private double _time;

    private LineEdit? _chatInput;
    private bool _compactVisible;

    /// <summary>Открыт ли чат (ввод и панель активны).</summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// Видна ли компактная плашка в этом кадре: только при свежих сообщениях и без модалки.
    /// </summary>
    public bool CompactVisible => _compactVisible;

    /// <summary>Модель чата (для отладки и интеграционных проверок).</summary>
    public ChatModel? Model => _adapter?.Model;

    /// <summary>Адаптер чата (для отладки и интеграционных проверок).</summary>
    public HubChatAdapter? Adapter => _adapter;

    /// <summary>Чат открыт или закрыт (аргумент — открыт ли).</summary>
    public event Action<bool>? ChatStateChanged;

    /// <summary>Сообщение отправлено (для звука/лога).</summary>
    public event Action<string>? ChatSent;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        SetProcess(true);

        _chatInput = new LineEdit
        {
            Visible = false,
            MaxLength = NetDefaults.MaxChatLength,
            PlaceholderText = "Сообщение… (Enter — отправить, Esc — закрыть)",
            CaretBlink = true,
            VirtualKeyboardEnabled = true,
        };
        _chatInput.AddThemeFontSizeOverride("font_size", ChatFontSize + 1);
        _chatInput.AddThemeColorOverride("font_color", new Color(0.85f, 0.95f, 1.0f));
        _chatInput.AddThemeColorOverride("font_placeholder_color", new Color(0.45f, 0.55f, 0.65f));
        _chatInput.AddThemeColorOverride("caret_color", AccentGreen);
        _chatInput.AddThemeStyleboxOverride("normal", CreateInputBox(false));
        _chatInput.AddThemeStyleboxOverride("focus", CreateInputBox(true));
        _chatInput.TextSubmitted += OnChatSubmitted;
        _chatInput.TextChanged += OnChatTextChanged;
        AddChild(_chatInput);
    }

    /// <inheritdoc />
    public override void _ExitTree() => Unsubscribe();

    /// <summary>
    /// Настраивает чат под поверхность и подписывается на сетевую сессию (если она активна).
    /// </summary>
    /// <param name="surface">Хаб станции или лобби.</param>
    /// <param name="worldSeed">Мировой сид для детерминированных новостей/ИИ.</param>
    /// <param name="fallbackName">Имя пилота в одиночном режиме.</param>
    /// <param name="canOpen">Проверка «сейчас можно открыть чат» (контекст ввода, пауза, старт).</param>
    /// <param name="rosterLine">Поставщик строки состава для <c>/who</c> (обычно из лобби).</param>
    public void Configure(
        ChatSurface surface,
        ulong worldSeed,
        string? fallbackName,
        Func<bool>? canOpen,
        Func<string>? rosterLine = null)
    {
        _fallbackName = string.IsNullOrWhiteSpace(fallbackName) ? "Пилот" : fallbackName.Trim();
        _canOpen = canOpen;
        _worldSeed = worldSeed;

        NetSession? session = NetSession.Instance;
        bool online = session is { IsActive: true };
        int localPlayerId = online ? session!.LocalPlayerId : 1;
        string localName = online && !string.IsNullOrWhiteSpace(session!.LocalName)
            ? session.LocalName
            : _fallbackName;

        _adapter = new HubChatAdapter(surface, localPlayerId, localName, worldSeed)
        {
            IsOnline = online,
            RosterLine = rosterLine,
            VisibleLines = PanelVisibleLines,
            CharsPerLine = PanelCharsPerLine,
        };

        Unsubscribe();
        if (session is not null)
        {
            session.ChatReceived += OnChatReceived;
            session.Disconnected += OnDisconnected;
            _subscribed = true;
            if (online)
            {
                ReplayHistory(session);
            }
        }

        QueueRedraw();
    }

    /// <summary>Открывает чат, если владелец разрешил это в текущем контексте.</summary>
    public void OpenChat()
    {
        if (_adapter is null || IsOpen || _chatInput is null || !CanOpen())
        {
            return;
        }

        IsOpen = true;
        _adapter.Open(_time);
        _chatInput.Visible = true;
        SetInputText(string.Empty);
        _adapter.Input.ResetHistoryCursor();
        LayoutChatInput();
        _chatInput.GrabFocus();
        _chatInput.CaretColumn = 0;
        ChatStateChanged?.Invoke(true);
        AudioDirector.PlayUi(UiCue.PanelOpen, -6f);
        QueueRedraw();
    }

    /// <summary>Закрывает чат (Esc/B, отправка, клик мимо панели).</summary>
    public void CloseChat()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        _adapter?.Close();
        if (_chatInput is not null)
        {
            _chatInput.Visible = false;
            SetInputText(string.Empty);
            _chatInput.ReleaseFocus();
        }

        ChatStateChanged?.Invoke(false);
        AudioDirector.PlayUi(UiCue.PanelClose, -6f);
        QueueRedraw();
    }

    /// <summary>
    /// Закрывает чат без события <see cref="ChatStateChanged"/> при сносе хаба/лобби: владелец сам
    /// снимает модальный контекст, чтобы не разбудить уже закрываемую сцену.
    /// </summary>
    public void AbandonChat()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        _adapter?.Close();
        if (_chatInput is not null)
        {
            _chatInput.Visible = false;
            SetInputText(string.Empty);
            _chatInput.ReleaseFocus();
        }

        QueueRedraw();
    }

    /// <summary>Добавляет системную строку в ленту чата (вход в лобби, стыковка, потеря связи).</summary>
    /// <param name="text">Текст.</param>
    public void PushSystem(string? text)
    {
        if (_adapter is null || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _adapter.AddSystem(text, _time, ChatChannel.System, tag: "hub");
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _time += Math.Max(0.0, delta);
        SyncSession();
        if (_chatInput is not null && _chatInput.Visible)
        {
            LayoutChatInput();
        }

        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (_adapter is null)
        {
            return;
        }

        if (IsOpen)
        {
            HandleOpenInput(@event);
            return;
        }

        if (!CanOpen())
        {
            return;
        }

        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
            {
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                if (code == Key.Y && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed)
                {
                    GetViewport().SetInputAsHandled();
                    OpenChat();
                }

                break;
            }

            case InputEventJoypadButton button when button.Pressed && button.ButtonIndex == JoyButton.RightStick:
                GetViewport().SetInputAsHandled();
                OpenChat();
                break;

            case InputEventMouseButton mouse when mouse.Pressed && mouse.ButtonIndex == MouseButton.Left:
            {
                Vector2 point = ToBasePoint(mouse.Position);
                if (_compactVisible && CompactRect().HasPoint(point))
                {
                    GetViewport().SetInputAsHandled();
                    OpenChat();
                }

                break;
            }

            case InputEventScreenTouch touch when touch.Pressed:
            {
                Vector2 point = ToBasePoint(touch.Position);
                if (_compactVisible && CompactRect().HasPoint(point))
                {
                    GetViewport().SetInputAsHandled();
                    OpenChat();
                }

                break;
            }
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        HubChatAdapter? adapter = _adapter;
        if (font is null || adapter is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        float scale = Mathf.Min(size.X / HudLayoutZones.DesignWidth, size.Y / HudLayoutZones.DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (HudLayoutZones.DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (HudLayoutZones.DesignHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        // Закрытая плашка не рисуется поверх модалок/паузы/сцены старта: владелец в эти моменты
        // сообщает CanOpen = false, а раскрытая панель остаётся видимой до Esc/B.
        if (!IsOpen && !CanOpen())
        {
            _compactVisible = false;
            return;
        }

        if (IsOpen)
        {
            _compactVisible = false;
            DrawPanel(font, adapter);
        }
        else
        {
            // Тихий канал не держит пустую плашку «Связь тиха»: карточка живёт столько же,
            // сколько последнее сообщение (HudAmbientPolicy.ChatQuietSeconds).
            _compactVisible = HudAmbientPolicy.ShowAmbientChat(HasRecentActivity(adapter));
            if (_compactVisible)
            {
                DrawCompact(font, adapter);
            }
        }
    }

    /// <summary>
    /// Есть ли в активном канале что показать в компактной плашке: строки активного канала и
    /// свежесть/непрочитанное именно этого канала. Так же ведёт себя полётный
    /// <c>CrewOverlay</c>: карточка чата убирается сама, когда новых сообщений нет.
    /// </summary>
    private bool HasRecentActivity(HubChatAdapter adapter)
    {
        HudSettings hud = HudSettingsAccess.Current;
        ChatChannelModel channel = adapter.Model.Channel(adapter.Model.ActiveChannel);
        IReadOnlyList<ChatMessage> messages = channel.Messages;
        double sinceLast = messages.Count == 0
            ? 0.0
            : _time - messages[messages.Count - 1].TimeSeconds;

        // Строки именно активного канала: системная строка «канал открыт» в «Системе» больше не
        // держит пустую плашку «ЧАТ · ОБЩИЙ».
        return HubChatCompactPolicy.ShouldShowCompact(
            hud.MinimalHud,
            hud.AutoHideAmbient,
            hud.AmbientIdleSeconds,
            messages.Count,
            adapter.Model.Unread(adapter.Model.ActiveChannel),
            sinceLast);
    }

    private bool CanOpen() => _canOpen is null ? false : _canOpen();

    private void SyncSession()
    {
        HubChatAdapter? adapter = _adapter;
        if (adapter is null)
        {
            return;
        }

        NetSession? session = NetSession.Instance;
        bool online = session is { IsActive: true };
        if (online && session!.WorldSeed != _worldSeed)
        {
            _worldSeed = session.WorldSeed;
            adapter.SetWorldSeed(_worldSeed);
        }

        if (adapter.IsOnline == online)
        {
            return;
        }

        adapter.IsOnline = online;
        if (online && !string.IsNullOrWhiteSpace(session!.LocalName))
        {
            adapter.SetLocalName(session.LocalName);
        }
        else
        {
            adapter.SetLocalName(_fallbackName);
        }
    }

    private void ReplayHistory(NetSession session)
    {
        IReadOnlyList<NetChatEntry> history = session.ChatHistory;
        for (int i = 0; i < history.Count; i++)
        {
            AddNetworkEntry(history[i]);
        }
    }

    private void OnChatReceived(NetChatEntry entry) => AddNetworkEntry(entry);

    private void AddNetworkEntry(NetChatEntry entry)
    {
        HubChatAdapter? adapter = _adapter;
        if (adapter is null)
        {
            return;
        }

        adapter.AddNetworkMessage(
            entry.IsSystem,
            entry.Channel,
            entry.From,
            entry.FromName ?? string.Empty,
            entry.Text ?? string.Empty,
            _time,
            entry.To,
            entry.ToName ?? string.Empty);
        QueueRedraw();
    }

    private void OnDisconnected(string message)
    {
        PushSystem("Связь потеряна: " + (message ?? "соединение закрыто."));
        CloseChat();
    }

    private void HandleOpenInput(InputEvent @event)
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
                        SubmitCurrentInput(_adapter?.QuickPhrase ?? string.Empty);
                        break;
                    case JoyButton.A:
                        GetViewport().SetInputAsHandled();
                        string current = _chatInput?.Text ?? string.Empty;
                        SubmitCurrentInput(current.Trim().Length > 0 ? current : _adapter?.QuickPhrase ?? string.Empty);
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
        HubChatAdapter? adapter = _adapter;
        if (adapter is null)
        {
            return false;
        }

        for (int i = 0; i < _tabRects.Count && i < adapter.Channels.Count; i++)
        {
            if (_tabRects[i].HasPoint(point))
            {
                adapter.SetChannel(adapter.Channels[i]);
                QueueRedraw();
                return true;
            }
        }

        for (int i = 0; i < _quickRects.Count; i++)
        {
            if (_quickRects[i].HasPoint(point))
            {
                SubmitCurrentInput(ChatFormatter.QuickPhrases[i]);
                return true;
            }
        }

        if (InputFieldRect().HasPoint(point))
        {
            _chatInput?.GrabFocus();
            return true;
        }

        if (!new Rect2(PanelX, PanelY, PanelWidth, PanelHeight).HasPoint(point))
        {
            CloseChat();
            return true;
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
        _adapter?.Input.ResetHistoryCursor();
    }

    private void HistoryStep(int direction)
    {
        if (_chatInput is null || _adapter is null)
        {
            return;
        }

        string current = _chatInput.Text;
        string next = direction < 0
            ? _adapter.Input.HistoryPrevious(current)
            : _adapter.Input.HistoryNext(current);
        SetInputText(next);
    }

    private void ScrollHistory(int delta)
    {
        _adapter?.ScrollBy(delta);
        QueueRedraw();
    }

    private void CycleChannel(int direction)
    {
        _adapter?.CycleChannel(direction);
        QueueRedraw();
    }

    private void CycleQuickPhrase(int direction)
    {
        _adapter?.CycleQuickPhrase(direction);
        QueueRedraw();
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
            _adapter?.Input.ResetHistoryCursor();
        }
    }

    private void OnChatSubmitted(string text) => SubmitCurrentInput(text);

    private void SubmitCurrentInput(string? raw)
    {
        HubChatAdapter? adapter = _adapter;
        if (adapter is null)
        {
            return;
        }

        HubChatSubmitResult result = adapter.Submit(raw, _time);
        if (!result.Accepted)
        {
            // Причина уже в adapter.ActiveNotice; оставляем строку в поле для правки.
            QueueRedraw();
            return;
        }

        if (result.NeedsNetwork)
        {
            NetSession.Instance?.SendChat(result.Text, result.Channel, result.ToName);
            ChatSent?.Invoke(result.Text);
            CloseChat();
            return;
        }

        if (result.ShouldClose)
        {
            ChatSent?.Invoke(result.Text);
            CloseChat();
            return;
        }

        SetInputText(string.Empty);
        QueueRedraw();
    }

    private void DrawCompact(Font font, HubChatAdapter adapter)
    {
        if (adapter.Surface == ChatSurface.Lobby)
        {
            DrawLobbyCompact(font, adapter);
            return;
        }

        // Пустой активный канал не рисует даже рамку: карточка «ЧАТ · ОБЩИЙ» без сообщений
        // раньше оставалась на экране из-за непрочитанного в другом канале.
        IReadOnlyList<ChatMessage> messages = adapter.Model.Channel(adapter.Model.ActiveChannel).Messages;
        IReadOnlyList<ChatDisplayLine> lines = ChatFormatter.BuildLines(messages, CompactCharsPerLine);
        if (lines.Count == 0)
        {
            _compactVisible = false;
            return;
        }

        DrawRect(new Rect2(CompactZone.X, CompactZone.Y, CompactZone.Width, CompactZone.Height), new Color(0.012f, 0.02f, 0.04f, 0.78f));
        DrawRect(
            new Rect2(CompactZone.X, CompactZone.Y, CompactZone.Width, CompactZone.Height),
            PanelBorder,
            false,
            1f);

        string header = "ЧАТ · " + ChatFormatter.ChannelLabel(adapter.Model.ActiveChannel);
        DrawString(
            font,
            new Vector2(CompactZone.X + 4f, CompactZone.Y + 11f),
            FitText(font, header, CompactZone.Width - 44f, HeaderFontSize),
            HorizontalAlignment.Left,
            -1f,
            HeaderFontSize,
            AccentGreen);

        int unread = adapter.Model.Unread(adapter.Model.ActiveChannel);
        if (unread > 0)
        {
            DrawString(
                font,
                new Vector2(CompactZone.X + 4f, CompactZone.Y + 11f),
                "● " + unread.ToString(System.Globalization.CultureInfo.InvariantCulture),
                HorizontalAlignment.Right,
                CompactZone.Width - 8f,
                HeaderFontSize,
                SystemColor);
        }

        int start = Math.Max(0, lines.Count - CompactLines);
        for (int i = start; i < lines.Count; i++)
        {
            float baseline = CompactZone.Y + 25f + ((i - start) * 11f);
            DrawString(
                font,
                new Vector2(CompactZone.X + 4f, baseline),
                FitText(font, lines[i].Text, CompactZone.Width - 8f, ChatFontSize),
                HorizontalAlignment.Left,
                -1f,
                ChatFontSize,
                ColorForLine(lines[i]));
        }

        string hint = Controls.Format("{chat} — открыть чат");
        DrawString(
            font,
            new Vector2(CompactZone.X + 4f, CompactZone.Y + 55f),
            FitText(font, hint, CompactZone.Width - 8f, SmallFontSize),
            HorizontalAlignment.Left,
            -1f,
            SmallFontSize,
            HintColor);
    }

    private void DrawLobbyCompact(Font font, HubChatAdapter adapter)
    {
        Rect2 rect = CompactRect();
        DrawRect(rect, new Color(0.012f, 0.02f, 0.04f, 0.82f));
        DrawRect(rect, PanelBorder, false, 1f);
        string header = Controls.Format("{chat}") + " чат · " + ChatFormatter.ChannelLabel(adapter.Model.ActiveChannel);
        DrawString(
            font,
            new Vector2(rect.Position.X + 5f, rect.Position.Y + 14f),
            FitText(font, header, rect.Size.X - 44f, SmallFontSize),
            HorizontalAlignment.Left,
            -1f,
            SmallFontSize,
            AccentGreen);

        int unread = adapter.Model.UnreadTotal;
        if (unread > 0)
        {
            DrawString(
                font,
                new Vector2(rect.Position.X + 5f, rect.Position.Y + 14f),
                "● " + unread.ToString(System.Globalization.CultureInfo.InvariantCulture),
                HorizontalAlignment.Right,
                rect.Size.X - 10f,
                SmallFontSize,
                SystemColor);
        }
    }

    private Rect2 CompactRect()
        => _adapter?.Surface == ChatSurface.Lobby
            ? LobbyCompactRect
            : new Rect2(CompactZone.X, CompactZone.Y, CompactZone.Width, CompactZone.Height);

    private void DrawPanel(Font font, HubChatAdapter adapter)
    {
        DrawRect(new Rect2(0f, 0f, HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight), new Color(0f, 0f, 0f, 0.55f));
        var panel = new Rect2(PanelX, PanelY, PanelWidth, PanelHeight);
        DrawRect(panel, PanelBg);
        DrawRect(panel, new Color(0.49f, 0.99f, 0f, 0.75f), false, 1f);

        string title = adapter.Surface == ChatSurface.Lobby ? "ЧАТ ЛОББИ" : "ЧАТ СТАНЦИИ";
        string header = title + " · " + ChatFormatter.ChannelLabel(adapter.Model.ActiveChannel);
        if (adapter.Model.ScrollOffset > 0)
        {
            header += " · ▲" + adapter.Model.ScrollOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        DrawString(font, new Vector2(PanelX + PanelPad, HeaderBaseline), header, HorizontalAlignment.Left, 200f, HeaderFontSize, AccentGreen);
        string notice = adapter.ActiveNotice(_time);
        string hint = notice.Length > 0 ? notice : Controls.ChatHint();
        DrawString(
            font,
            new Vector2(PanelX + PanelPad, HeaderBaseline),
            FitText(font, hint, PanelWidth - PanelPad - 220f, SmallFontSize),
            HorizontalAlignment.Right,
            PanelWidth - (PanelPad * 2f),
            SmallFontSize,
            notice.Length > 0 ? ErrorColor : HintColor);

        // Вкладки каналов.
        _tabRects.Clear();
        IReadOnlyList<ChatChannel> channels = adapter.Channels;
        float tabsTotal = PanelWidth - (PanelPad * 2f);
        float tabWidth = (tabsTotal - (TabsGap * (channels.Count - 1))) / Math.Max(1, channels.Count);
        for (int i = 0; i < channels.Count; i++)
        {
            ChatChannel channel = channels[i];
            float x = PanelX + PanelPad + (i * (tabWidth + TabsGap));
            var rect = new Rect2(x, TabsTop, tabWidth, TabsHeight);
            _tabRects.Add(rect);
            bool active = channel == adapter.Model.ActiveChannel;
            int channelUnread = adapter.Model.Unread(channel);
            DrawRect(rect, active ? new Color(0.04f, 0.10f, 0.08f, 0.98f) : new Color(0.02f, 0.03f, 0.055f, 0.92f));
            DrawRect(rect, active ? AccentGreen : new Color(0.0f, 0.85f, 0.85f, 0.35f), false, 1f);
            string label = ChatFormatter.ChannelShort(channel);
            if (!active && channelUnread > 0)
            {
                label += "•" + channelUnread.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 10f),
                FitText(font, label, rect.Size.X - 2f, SmallFontSize),
                HorizontalAlignment.Center,
                HudTextFit.SafeWrapWidth(rect.Size.X, SmallFontSize),
                SmallFontSize,
                active ? AccentGreen : channelUnread > 0 ? SystemColor : TextDim);
        }

        // История активного канала с прокруткой.
        IReadOnlyList<ChatMessage> messages = adapter.Model.Channel(adapter.Model.ActiveChannel).Messages;
        IReadOnlyList<ChatDisplayLine> lines = ChatFormatter.BuildLines(messages, PanelCharsPerLine);
        if (lines.Count == 0)
        {
            DrawString(
                font,
                new Vector2(PanelX + PanelPad + 2f, MessagesTopBaseline + ChatLineHeight),
                "История пуста. Напишите сообщение или /help.",
                HorizontalAlignment.Left,
                PanelWidth - (PanelPad * 2f),
                ChatFontSize,
                TextDim);
        }
        else
        {
            int maxOffset = Math.Max(0, lines.Count - PanelVisibleLines);
            int offset = Math.Clamp(adapter.Model.ScrollOffset, 0, maxOffset);
            int end = Math.Max(0, lines.Count - offset);
            int start = Math.Max(0, end - PanelVisibleLines);
            int count = end - start;
            for (int i = 0; i < count; i++)
            {
                ChatDisplayLine line = lines[start + i];
                float baseline = MessagesTopBaseline + (i * ChatLineHeight);
                Color color = ColorForLine(line);
                if (line.Continuation)
                {
                    color = new Color(color.R, color.G, color.B, color.A * 0.9f);
                }

                DrawString(
                    font,
                    new Vector2(PanelX + PanelPad + 2f, baseline),
                    FitText(font, line.Text, PanelWidth - (PanelPad * 2f) - 4f, ChatFontSize),
                    HorizontalAlignment.Left,
                    -1f,
                    ChatFontSize,
                    color);
            }
        }

        // Быстрые фразы (мышь/тач/геймпад).
        _quickRects.Clear();
        float quickTotal = PanelWidth - (PanelPad * 2f);
        int quickCount = adapter.QuickPhraseCount;
        float quickWidth = (quickTotal - (QuickGap * (quickCount - 1))) / Math.Max(1, quickCount);
        for (int i = 0; i < quickCount; i++)
        {
            float x = PanelX + PanelPad + (i * (quickWidth + QuickGap));
            var rect = new Rect2(x, QuickRowY, quickWidth, QuickRowHeight);
            _quickRects.Add(rect);
            bool selected = i == adapter.QuickPhraseIndex;
            DrawRect(rect, selected ? new Color(0.04f, 0.10f, 0.08f, 0.98f) : new Color(0.02f, 0.03f, 0.055f, 0.92f));
            DrawRect(rect, selected ? new Color(0.49f, 0.99f, 0f, 0.75f) : new Color(0f, 0.85f, 0.85f, 0.28f), false, 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 10f),
                FitText(font, ChatFormatter.QuickPhrases[i], rect.Size.X - 2f, SmallFontSize),
                HorizontalAlignment.Center,
                HudTextFit.SafeWrapWidth(rect.Size.X, SmallFontSize),
                SmallFontSize,
                selected ? AccentGreen : new Color(0.72f, 0.82f, 0.92f));
        }

        string footer = Controls.Format("{confirm} — отправить · {back} — закрыть · ");
        footer += PromptFormatter.IsGamepad(Controls.HintDevice)
            ? "D-pad — канал/фразы"
            : "Tab — канал · ↑↓ — история";
        DrawString(
            font,
            new Vector2(PanelX + PanelPad, HintBaseline),
            FitText(font, footer, PanelWidth - (PanelPad * 2f), SmallFontSize),
            HorizontalAlignment.Left,
            PanelWidth - (PanelPad * 2f),
            SmallFontSize,
            HintColor);
    }

    private static Color ColorForLine(ChatDisplayLine line)
    {
        switch (line.Kind)
        {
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
            case ChatMessageKind.Activity:
                return SystemColor;
            default:
                return line.FromPlayerId > 0 ? MultiplayerText.PlayerColor(line.FromPlayerId) : StationHubUiTheme.TextMain;
        }
    }

    private static Rect2 InputFieldRect() => new(PanelX + PanelPad, InputY, PanelWidth - (PanelPad * 2f), InputHeight);

    private void LayoutChatInput()
    {
        if (_chatInput is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        float scale = Mathf.Min(size.X / HudLayoutZones.DesignWidth, size.Y / HudLayoutZones.DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        float offX = Mathf.Round((size.X - (HudLayoutZones.DesignWidth * scale)) * 0.5f);
        float offY = Mathf.Round((size.Y - (HudLayoutZones.DesignHeight * scale)) * 0.5f);
        Rect2 field = InputFieldRect();
        _chatInput.Position = new Vector2(offX + (field.Position.X * scale), offY + (field.Position.Y * scale));
        _chatInput.Size = new Vector2(field.Size.X * scale, field.Size.Y * scale);
    }

    private Vector2 ToBasePoint(Vector2 viewportPoint)
    {
        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        float scale = Mathf.Min(size.X / HudLayoutZones.DesignWidth, size.Y / HudLayoutZones.DesignHeight);
        if (scale <= 0.0001f)
        {
            return new Vector2(-1f, -1f);
        }

        float offX = Mathf.Round((size.X - (HudLayoutZones.DesignWidth * scale)) * 0.5f);
        float offY = Mathf.Round((size.Y - (HudLayoutZones.DesignHeight * scale)) * 0.5f);
        return new Vector2((viewportPoint.X - offX) / scale, (viewportPoint.Y - offY) / scale);
    }

    private void Unsubscribe()
    {
        if (!_subscribed)
        {
            return;
        }

        NetSession? session = NetSession.Instance;
        if (session is not null)
        {
            session.ChatReceived -= OnChatReceived;
            session.Disconnected -= OnDisconnected;
        }

        _subscribed = false;
    }

    private static string FitText(Font font, string text, float maxWidth, int fontSize)
    {
        if (text.Length == 0)
        {
            return text;
        }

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