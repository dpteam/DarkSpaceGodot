using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Audio;
using DarkSpace.Core.Activities;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network.Net;
using DarkSpace.UI.Gameplay.Activities;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Сетевой HUD поверх полёта (PS1, 640×480): компактный список экипажа (имя, роль, цвет,
/// пинг, значок хоста) в правой нижней полосе над приборной панелью, лента сетевого чата
/// справа (последние 5 сообщений, затухание ~8 с), поле ввода чата по клавише Y и модальное
/// уведомление о потере связи/закрытии комнаты хостом.
/// </summary>
/// <remarks>
/// <para>
/// Данные берутся из <see cref="NetSession"/> (Lobby, PingMs, ChatHistory); собственных правил
/// игры здесь нет. Пока открыт ввод чата, оверлей поднимает <see cref="InputContext.FlightModal"/>
/// (полётный ввод блокируется в <c>SystemFlightView</c>, мышь отпускается), Enter отправляет,
/// Esc отменяет. Ввод чата не перехватывает мышь вне поля ввода.
/// </para>
/// <para>
/// Чат-активности экипажа (<c>/quiz</c>, <c>/score</c>, <c>/dice</c>, <c>/coin</c>, <c>/games</c>,
/// ответы <c>/1</c>…<c>/4</c> и клавиши 1–4) обслуживаются <see cref="ChatActivityController"/>:
/// команды и служебный протокол <c>~A~</c> скрываются из общей ленты, панель вопроса/итогов/справки
/// рисует дочерний <see cref="ChatActivityPanel"/>. Сетевой протокол не меняется — всё идёт
/// обычными сообщениями чата.
/// </para>
/// </remarks>
public partial class CrewOverlay : Control
{
    /// <summary>Время жизни сообщения чата на экране, секунды.</summary>
    public const double ChatLifeSeconds = 8.0;

    /// <summary>Максимум видимых строк чата.</summary>
    public const int MaxVisibleChatLines = 5;

    private const int ChatFontSize = 10;
    private const int CrewFontSize = 9;
    private const int CrewHeaderFontSize = 8;
    private const int ModalTitleFontSize = 18;
    private const int ModalTextFontSize = 11;

    // Раскладка в координатах 640×480 (как FlightSystemsOverlay / RunHudOverlay).
    private const float CrewX = 326.0f;
    private const float CrewY = 334.0f;
    private const float CrewWidth = 306.0f;
    private const float CrewHeight = 40.0f;
    // Чат — в правой колонке (x 326..632), над полосой экипажа: левая колонка занята
    // FlightSystemsOverlay/подсказками, а справа лента уведомлений появляется лишь событийно.
    private const float ChatX = 326.0f;
    private const float ChatWidth = 304.0f;
    private const float ChatBottomBaseline = 330.0f;
    private const float ChatLineHeight = 13.0f;
    private const float ChatInputY = 307.0f;
    private const float ChatInputHeight = 23.0f;

    private static readonly Color PanelBg = new(0.012f, 0.02f, 0.04f, 0.86f);
    private static readonly Color PanelBorder = new(0.0f, 0.85f, 0.85f, 0.45f);
    private static readonly Color InputBg = new(0.02f, 0.03f, 0.055f, 0.96f);
    private static readonly Color SystemColor = new(1.0f, 0.82f, 0.3f);
    private static readonly Color ErrorColor = new(1.0f, 0.38f, 0.32f);
    private static readonly Color ActivityQuestionColor = new(0.0f, 0.9f, 0.9f);
    private static readonly Color ActivityAckColor = new(0.72f, 0.9f, 1.0f);
    private static readonly Color ActivityRevealColor = new(0.49f, 0.99f, 0.0f);
    private static readonly Color ActivityFinishedColor = new(1.0f, 0.86f, 0.36f);
    private static readonly Color ActivityFunColor = new(0.82f, 0.66f, 1.0f);

    private readonly List<ChatLine> _lines = new();
    private LineEdit? _chatInput;
    private ChatActivityPanel? _activityPanel;
    private ChatActivityController? _activity;
    private NetSession? _session;
    private double _time;
    private bool _disconnectVisible;
    private string _disconnectText = string.Empty;

    /// <summary>Открыт ли ввод чата (полётный ввод должен быть заблокирован).</summary>
    public bool ChatOpen { get; private set; }

    /// <summary>Показано ли модальное окно потери связи.</summary>
    public bool DisconnectModalVisible => _disconnectVisible;

    /// <summary>Показывать ли предупреждение «связь с хостом…» (нет снимков > 0.5 с).</summary>
    public bool LinkWarning { get; set; }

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

        _chatInput = new LineEdit
        {
            Visible = false,
            MaxLength = NetDefaults.MaxChatLength,
            PlaceholderText = "Сообщение чата… (Enter — отправить, Esc — отмена)",
            CaretBlink = true,
        };
        _chatInput.AddThemeFontSizeOverride("font_size", 11);
        _chatInput.AddThemeColorOverride("font_color", new Color(0.85f, 0.95f, 1.0f));
        _chatInput.AddThemeColorOverride("font_placeholder_color", new Color(0.45f, 0.55f, 0.65f));
        _chatInput.AddThemeColorOverride("caret_color", new Color(0.49f, 0.99f, 0.0f));
        _chatInput.AddThemeStyleboxOverride("normal", CreateInputBox(false));
        _chatInput.AddThemeStyleboxOverride("focus", CreateInputBox(true));
        _chatInput.TextSubmitted += OnChatSubmitted;
        AddChild(_chatInput);

        _activityPanel = new ChatActivityPanel { Name = "ChatActivityPanel", Visible = false };
        AddChild(_activityPanel);
        _activityPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _session = NetSession.Instance;
        if (_session is not null)
        {
            _session.ChatReceived += OnChatReceived;
            _session.ErrorOccurred += OnErrorOccurred;
            _session.LobbyChanged += OnLobbyChanged;
            // Подтягиваем уже накопленную историю (сообщения лобби/подключения); служебный
            // протокол активностей в общую ленту не попадает.
            IReadOnlyList<NetChatEntry> history = _session.ChatHistory;
            int start = Math.Max(0, history.Count - MaxVisibleChatLines);
            for (int i = start; i < history.Count; i++)
            {
                if (ChatActivityProtocol.IsProtocol(history[i].Text))
                {
                    continue;
                }

                AppendLine(history[i], lifeSeconds: ChatLifeSeconds * 2.0);
            }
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
        }
    }

    /// <summary>Открывает поле ввода чата (клавиша Y в полёте).</summary>
    public void OpenChat()
    {
        if (ChatOpen || _chatInput is null || _disconnectVisible || _session is null || !_session.IsActive)
        {
            return;
        }

        ChatOpen = true;
        _chatInput.Text = string.Empty;
        _chatInput.Visible = true;
        LayoutChatInput();
        Controls.Push(InputContext.FlightModal);
        _chatInput.GrabFocus();
        _chatInput.CaretColumn = 0;
        ChatStateChanged?.Invoke(true);
        QueueRedraw();
    }

    /// <summary>Закрывает ввод чата (Esc/после отправки).</summary>
    public void CloseChat()
    {
        if (!ChatOpen)
        {
            return;
        }

        ChatOpen = false;
        if (_chatInput is not null)
        {
            _chatInput.Visible = false;
            _chatInput.Text = string.Empty;
            _chatInput.ReleaseFocus();
        }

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
        AppendLine(new NetChatEntry(0, string.Empty, text, IsSystem: true), ChatLifeSeconds * 1.5);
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
            _activityPanel.Visible = session is { IsActive: true } && activity is not null && activity.HasVisibleContent && !_disconnectVisible;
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

        if (ChatOpen)
        {
            if (@event.IsActionPressed("ui_cancel"))
            {
                GetViewport().SetInputAsHandled();
                CloseChat();
            }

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
        if (session is null || !session.IsActive)
        {
            if (_disconnectVisible)
            {
                DrawDisconnectModal(font);
            }

            return;
        }

        if (!_disconnectVisible)
        {
            DrawCrewPanel(font, session);
            DrawChat(font, session);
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
        DrawString(font, new Vector2(CrewX + 6f, CrewY + 10f), header, HorizontalAlignment.Left, -1f, CrewHeaderFontSize, new Color(0f, 0.9f, 0.9f, 0.9f));

        if (LinkWarning)
        {
            DrawString(
                font,
                new Vector2(CrewX + 6f, CrewY + 10f),
                "СВЯЗЬ С ХОСТОМ…",
                HorizontalAlignment.Right,
                CrewWidth - 12f,
                CrewHeaderFontSize,
                ErrorColor);
        }

        LobbyState? lobby = session.Lobby;
        IReadOnlyList<LobbyPlayerDto>? players = lobby?.Players;
        if (players is null)
        {
            return;
        }

        int slotIndex = 0;
        foreach (LobbyPlayerDto player in players)
        {
            float columnX = CrewX + 6f + ((slotIndex % 2) * 152f);
            float rowY = CrewY + 22f + ((slotIndex / 2) * 11f);
            Color color = MultiplayerText.PlayerColor(player.PlayerId);
            DrawCircle(new Vector2(columnX + 3f, rowY - 3f), 2.4f, color);

            NetRole role = MultiplayerText.ParseRole(player.Role);
            int ping = player.PingMs;
            if (session.IsClient && player.PlayerId == session.LocalPlayerId)
            {
                ping = Math.Max(ping, session.PingMs);
            }

            string pingText = player.IsHost ? "хост" : ping > 0 ? ping.ToString(CultureInfo.InvariantCulture) : "…";
            string line = new StringBuilder()
                .Append(player.Name).Append(player.IsHost ? "★" : string.Empty)
                .Append(' ').Append(MultiplayerText.RoleShort(role))
                .Append(' ').Append(pingText).ToString();
            if (session.IsClient && player.PlayerId == session.LocalPlayerId)
            {
                line = "►" + line;
            }

            string fitted = FitText(font, line, 142f, CrewFontSize);
            DrawString(font, new Vector2(columnX + 9f, rowY), fitted, HorizontalAlignment.Left, -1f, CrewFontSize, color);
            slotIndex++;
        }
    }

    private void DrawChat(Font font, NetSession session)
    {
        double now = _time;
        // Сначала рисуем фон поля ввода, затем строки снизу вверх от него.
        if (ChatOpen)
        {
            DrawRect(new Rect2(ChatX - 2f, ChatInputY - 2f, ChatWidth + 4f, ChatInputHeight + 4f), InputBg);
            DrawRect(new Rect2(ChatX - 2f, ChatInputY - 2f, ChatWidth + 4f, ChatInputHeight + 4f), new Color(0.49f, 0.99f, 0f, 0.8f), false, 1f);
        }

        float baseline = ChatOpen ? ChatInputY - 6f : ChatBottomBaseline;
        int drawn = 0;
        double fadeEdge = 1.5;

        for (int i = _lines.Count - 1; i >= 0 && drawn < MaxVisibleChatLines; i--)
        {
            ChatLine line = _lines[i];
            double remaining = line.ExpireAt - now;
            if (remaining <= 0.0)
            {
                continue;
            }

            float alpha = (float)Math.Clamp(remaining / fadeEdge, 0.0, 1.0);
            Color color = line.Color;
            color = new Color(color.R, color.G, color.B, alpha);
            string text = line.Text;
            if (!line.System && line.Prefix.Length > 0)
            {
                text = line.Prefix + ": " + line.Text;
            }

            string fitted = FitText(font, text, ChatWidth - 10f, ChatFontSize);
            float width = Math.Min(ChatWidth, font.GetStringSize(fitted, HorizontalAlignment.Left, -1f, ChatFontSize).X + 10f);
            DrawRect(new Rect2(ChatX, baseline - 10f, width, 13f), new Color(0.01f, 0.015f, 0.03f, 0.62f * alpha));
            DrawString(font, new Vector2(ChatX + 4f, baseline), fitted, HorizontalAlignment.Left, -1f, ChatFontSize, color);
            baseline -= ChatLineHeight;
            drawn++;
        }

        if (!ChatOpen && drawn == 0)
        {
            DrawString(font, new Vector2(ChatX + 4f, ChatBottomBaseline), "Y — чат", HorizontalAlignment.Right, ChatWidth - 8f, CrewHeaderFontSize, new Color(0.5f, 0.6f, 0.75f, 0.75f));
        }
    }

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
        _chatInput.Position = new Vector2(offX + (ChatX * scale), offY + (ChatInputY * scale));
        _chatInput.Size = new Vector2(ChatWidth * scale, ChatInputHeight * scale);
    }

    private void OnChatSubmitted(string text)
    {
        string clean = NetTextSanitizer.SanitizeChat(text);
        if (clean.Length > 0)
        {
            ChatActivityController? activity = _session is { IsActive: true } session ? EnsureActivity(session) : null;
            if (activity is not null)
            {
                ActivityInputResult result = activity.HandleLocalInput(clean);
                AppendActivityLines(result.LocalLines);
                if (result.Send)
                {
                    _session?.SendChat(result.Text);
                    ChatSent?.Invoke(result.Text);
                }
            }
            else
            {
                _session?.SendChat(clean);
                ChatSent?.Invoke(clean);
            }
        }

        CloseChat();
    }

    private void OnChatReceived(NetChatEntry entry)
    {
        ChatActivityController? activity = _session is { IsActive: true } session ? EnsureActivity(session) : null;
        if (activity is not null)
        {
            ActivityInboundResult result = activity.OnChatReceived(entry.From, entry.FromName, entry.Text, entry.IsSystem);
            AppendActivityLines(result.FeedLines);
            if (result.SuppressGeneric)
            {
                return;
            }
        }

        AppendLine(entry, entry.IsSystem ? ChatLifeSeconds * 1.5 : ChatLifeSeconds);
    }

    private void AppendActivityLines(IReadOnlyList<ActivityFeedLine> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            AppendActivityLine(lines[i]);
        }
    }

    private void AppendActivityLine(ActivityFeedLine line)
    {
        Color color;
        if (line.PlayerId > 0 && (line.Kind == ActivityFeedKind.Ack || line.Kind == ActivityFeedKind.Fun))
        {
            color = MultiplayerText.PlayerColor(line.PlayerId);
        }
        else
        {
            color = FeedColor(line.Kind);
        }

        _lines.Add(new ChatLine
        {
            Prefix = string.Empty,
            Text = line.Text,
            Color = color,
            System = true,
            ExpireAt = _time + (ChatLifeSeconds * 1.5),
        });
        TrimLines();
        PlayFeedCue(line.Kind);
    }

    private static Color FeedColor(ActivityFeedKind kind) => kind switch
    {
        ActivityFeedKind.Question => ActivityQuestionColor,
        ActivityFeedKind.Ack => ActivityAckColor,
        ActivityFeedKind.Reveal => ActivityRevealColor,
        ActivityFeedKind.Finished => ActivityFinishedColor,
        ActivityFeedKind.Score => ActivityQuestionColor,
        ActivityFeedKind.Fun => ActivityFunColor,
        _ => SystemColor,
    };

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

    private void TrimLines()
    {
        while (_lines.Count > 40)
        {
            _lines.RemoveAt(0);
        }
    }

    private void OnErrorOccurred(string message)
    {
        // Ошибки-отказы команд уже приходят в ленту чата как системные сообщения; здесь хуков не нужно.
        _ = message;
    }

    private void AppendLine(NetChatEntry entry, double lifeSeconds)
    {
        string prefix = string.Empty;
        Color color = PsxMenuTheme.TextMain;
        if (!entry.IsSystem)
        {
            prefix = entry.From > 0 ? entry.FromName.Length > 0 ? entry.FromName : $"#{entry.From}" : string.Empty;
            color = entry.From > 0 ? MultiplayerText.PlayerColor(entry.From) : color;
        }
        else
        {
            color = SystemColor;
        }

        _lines.Add(new ChatLine
        {
            Prefix = prefix,
            Text = entry.Text,
            Color = color,
            System = entry.IsSystem,
            ExpireAt = _time + lifeSeconds,
        });
        TrimLines();
    }

    private static string FitText(Font font, string text, float maxWidth, int fontSize)
    {
        if (text.Length == 0)
        {
            return text;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
        {
            return text;
        }

        string trimmed = text;
        while (trimmed.Length > 1 && font.GetStringSize(trimmed + "…", HorizontalAlignment.Left, -1f, fontSize).X > maxWidth)
        {
            trimmed = trimmed[..^1];
        }

        return trimmed + "…";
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

    private sealed class ChatLine
    {
        public string Prefix = string.Empty;
        public string Text = string.Empty;
        public Color Color;
        public bool System;
        public double ExpireAt;
    }
}
