using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Net;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Multiplayer;

/// <summary>
/// Экран лобби сетевой комнаты (640×480, PS1-тема): код комнаты и подсказка-приглашение,
/// список игроков (слот, имя, роль, готовность, пинг, значок хоста), управление ролями и
/// «Свободным доступом» у хоста, кнопка «Начать игру» / «Готов» / «Выйти».
/// </summary>
/// <remarks>
/// Хост: клик/Enter по кнопке роли игрока или клавиши Q/E циклически меняют роль выбранного
/// слота, W/S — выбор слота. Кнопка «Начать игру» запускает <see cref="NetSession.StartGame"/>;
/// после события <see cref="NetSession.GameStarted"/> главное меню уводит сцену в полёт.
/// Клиенты видят «Ждём хоста…» и переключают готовность.
/// </remarks>
public partial class MultiplayerLobbyPanel : Control
{
    private const float RefreshIntervalSeconds = 0.25f;
    private const float CopyFeedbackSeconds = 5.0f;

    private readonly Dictionary<int, Label> _pingLabels = new();
    private readonly List<Button> _roleButtons = new();

    private Label _codeLabel = null!;
    private Label _inviteLabel = null!;
    private Label _infoLabel = null!;
    private Label _modeLabel = null!;
    private Label _readySummaryLabel = null!;
    private Label _copyFeedbackLabel = null!;
    private Button _copyButton = null!;
    private float _copyFeedbackTimer;
    private Label _statusLabel = null!;
    private Label _errorLabel = null!;
    private VBoxContainer _playersBox = null!;
    private VBoxContainer _hostBox = null!;
    private VBoxContainer _clientBox = null!;
    private CheckButton _freeAccessToggle = null!;
    private Button _startButton = null!;
    private Button _readyButton = null!;
    private Label _waitHostLabel = null!;
    private Button _leaveButton = null!;
    private string _rowSignature = string.Empty;
    private string _lastError = string.Empty;
    private bool _updating;
    private float _refreshTimer;
    private int _selectedPlayerId = -1;
    private readonly PointerGestureTracker _touch = new();
    private bool _leaving;
    private bool _open;

    /// <summary>
    /// Открыто ли лобби логически (сразу после <c>Open</c>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Лобби закрыто игроком (или после разрыва); аргумент — текст ошибки для меню (или null).</summary>
    public event Action<string?>? Closed;

    /// <inheritdoc />
    public override void _Ready()
    {
        Theme = PsxMenuTheme.Create();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        BuildUi();
        SetupLobbyChat();
        Visible = false;

        NetSession? session = NetSession.Instance;
        if (session is not null)
        {
            session.LobbyChanged += Refresh;
            session.Disconnected += OnDisconnected;
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        NetSession? session = NetSession.Instance;
        if (session is not null)
        {
            session.LobbyChanged -= Refresh;
            session.Disconnected -= OnDisconnected;
        }
    }

    /// <summary>Показывает лобби и подписывается на актуальное состояние сессии.</summary>
    /// <remarks>Появление лобби происходит на пике короткого портального перехода.</remarks>
    public void Open()
    {
        _leaving = false;
        _lastError = string.Empty;
        _errorLabel.Text = string.Empty;
        _selectedPlayerId = -1;
        _rowSignature = string.Empty;
        _copyFeedbackTimer = 0f;
        _copyFeedbackLabel.Text = string.Empty;
        _startButton.Disabled = false;
        _readyButton.Disabled = false;
        _freeAccessToggle.Disabled = false;
        _open = true;
        NotifyLobbyChatOpened();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            Refresh();
            NetSession? session = NetSession.Instance;
            if (session is { IsHost: true })
            {
                _startButton.CallDeferred(Control.MethodName.GrabFocus);
            }
            else
            {
                _readyButton.CallDeferred(Control.MethodName.GrabFocus);
            }
        });
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible)
        {
            _touch.Reset();
            return;
        }

        // Пока открыт чат, лобби не должно реагировать на удержания/жесты под панелью.
        if (_chat is { IsOpen: true })
        {
            _touch.Reset();
            return;
        }

        if (_open && !_leaving && _touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            LeaveAndClose();
            return;
        }

        _refreshTimer += (float)delta;
        if (_refreshTimer >= RefreshIntervalSeconds)
        {
            _refreshTimer = 0f;
            UpdatePings();
        }

        if (_copyFeedbackTimer > 0f)
        {
            _copyFeedbackTimer = Math.Max(0f, _copyFeedbackTimer - (float)delta);
            if (_copyFeedbackTimer <= 0f && _copyFeedbackLabel is not null)
            {
                _copyFeedbackLabel.Text = string.Empty;
            }
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        // Открытый чат забирает клавиши/клики: роли, готовность и выход ждут Esc после чата.
        if (_chat is { IsOpen: true })
        {
            return;
        }

        NetSession? session = NetSession.Instance;
        if (session is null)
        {
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
            PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
            if (gesture is { Kind: PointerGestureKind.LongPress } && !_leaving)
            {
                GetViewport().SetInputAsHandled();
                LeaveAndClose();
            }

            return;
        }

        if (@event.IsActionPressed("ui_cancel")
            || (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } && !_leaving))
        {
            GetViewport().SetInputAsHandled();
            if (!_leaving)
            {
                LeaveAndClose();
            }

            return;
        }

        if (session.IsHost && session.Lobby is { IsPlaying: false } && session.Mode != NetSessionMode.Off
            && @event is InputEventKey { Pressed: true, Echo: false } key && !_leaving)
        {
            switch (key.PhysicalKeycode)
            {
                case Key.Q:
                    CycleSelectedRole(session, -1);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.E:
                    CycleSelectedRole(session, 1);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.W:
                    MoveSelection(session, -1);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.S:
                    MoveSelection(session, 1);
                    GetViewport().SetInputAsHandled();
                    break;
            }
        }

        if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.C } && !_leaving
            && (session.Lobby is null || !session.Lobby.IsPlaying))
        {
            CopyInvite();
            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildUi()
    {
        // Космос сетевой комнаты просвечивает за лобби: градиентная шторка + полупрозрачная панель.
        TextureRect dim = MenuCosmosView.CreateBackdropShade(0.62f, 0.30f);
        dim.MouseFilter = MouseFilterEnum.Stop;
        AddChild(dim);

        var panel = new PanelContainer { Name = "LobbyPanel" };
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.AddThemeStyleboxOverride(
            "panel",
            MultiplayerUi.Box(new Color(0.015f, 0.020f, 0.035f, 0.52f), new Color(0.0f, 0.55f, 0.55f, 0.55f)));
        panel.OffsetLeft = 14;
        panel.OffsetTop = 8;
        panel.OffsetRight = -14;
        panel.OffsetBottom = -8;
        AddChild(panel);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 4);
        panel.AddChild(root);

        HBoxContainer header = MultiplayerUi.Row(10);
        header.AddChild(MultiplayerUi.Label("ЛОББИ", 16, PsxMenuTheme.Green));
        _readySummaryLabel = MultiplayerUi.Label(string.Empty, 11, MultiplayerUi.WarningColor);
        _readySummaryLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _readySummaryLabel.HorizontalAlignment = HorizontalAlignment.Right;
        header.AddChild(_readySummaryLabel);
        _modeLabel = MultiplayerUi.Label(string.Empty, 10, PsxMenuTheme.TextDim);
        _modeLabel.HorizontalAlignment = HorizontalAlignment.Right;
        header.AddChild(_modeLabel);
        root.AddChild(header);

        HBoxContainer codeRow = MultiplayerUi.Row(10);
        codeRow.AddChild(MultiplayerUi.Label("КОД КОМНАТЫ:", 12, PsxMenuTheme.TextDim));
        _codeLabel = MultiplayerUi.Label("—", 28, PsxMenuTheme.Green);
        codeRow.AddChild(_codeLabel);
        _inviteLabel = MultiplayerUi.Label("Сообщите код друзьям", 12, PsxMenuTheme.TextMain);
        _inviteLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _inviteLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _inviteLabel.VerticalAlignment = VerticalAlignment.Center;
        codeRow.AddChild(_inviteLabel);
        root.AddChild(codeRow);

        HBoxContainer copyRow = MultiplayerUi.Row(8);
        _copyButton = MultiplayerUi.Button("Скопировать код и приглашение (C)", 24, 11);
        _copyButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _copyButton.CustomMinimumSize = new Vector2(292, 24);
        _copyButton.Pressed += CopyInvite;
        copyRow.AddChild(_copyButton);
        _copyFeedbackLabel = MultiplayerUi.Label(string.Empty, 11, PsxMenuTheme.Green);
        _copyFeedbackLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _copyFeedbackLabel.VerticalAlignment = VerticalAlignment.Center;
        _copyFeedbackLabel.ClipText = true;
        copyRow.AddChild(_copyFeedbackLabel);
        root.AddChild(copyRow);

        _infoLabel = MultiplayerUi.Label(string.Empty, 10, PsxMenuTheme.TextDim, 28);
        _infoLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_infoLabel);

        var listPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        // Полупрозрачный список: строки игроков всё равно на своих тёмных плашках, а сквозь
        // пустые слоты просвечивает планета сетевой системы (живой космос за лобби).
        listPanel.AddThemeStyleboxOverride("panel", MultiplayerUi.Box(new Color(0.008f, 0.012f, 0.025f, 0.62f), new Color(0.0f, 0.55f, 0.55f, 0.55f)));
        root.AddChild(listPanel);
        _playersBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _playersBox.AddThemeConstantOverride("separation", 2);
        listPanel.AddChild(_playersBox);

        _hostBox = new VBoxContainer { Visible = false };
        _hostBox.AddThemeConstantOverride("separation", 4);
        root.AddChild(_hostBox);

        _freeAccessToggle = new CheckButton
        {
            Text = "Свободный доступ (общее управление): всем можно летать, торговать и брать контракты",
            FocusMode = FocusModeEnum.All,
        };
        _freeAccessToggle.AddThemeFontSizeOverride("font_size", 11);
        _freeAccessToggle.Toggled += OnFreeAccessToggled;
        _hostBox.AddChild(_freeAccessToggle);

        HBoxContainer hostRow = MultiplayerUi.Row(8);
        _startButton = MultiplayerUi.Button("Начать игру", 30, 14, primary: true);
        _startButton.Pressed += OnStartPressed;
        hostRow.AddChild(_startButton);
        hostRow.AddChild(MultiplayerUi.Label("W/S — слот · Q/E — роль · C — копировать приглашение", 9, PsxMenuTheme.TextDim));
        _hostBox.AddChild(hostRow);

        _clientBox = new VBoxContainer { Visible = false };
        _clientBox.AddThemeConstantOverride("separation", 4);
        root.AddChild(_clientBox);
        _readyButton = MultiplayerUi.Button("Готов: НЕТ", 30, 14, primary: true);
        _readyButton.Pressed += OnReadyPressed;
        _clientBox.AddChild(_readyButton);
        _waitHostLabel = MultiplayerUi.Label("Ждём хоста… Хост настроит роли и начнёт игру.", 11, MultiplayerUi.WarningColor);
        _clientBox.AddChild(_waitHostLabel);

        _statusLabel = MultiplayerUi.Label(string.Empty, 10, MultiplayerUi.WarningColor, 14);
        root.AddChild(_statusLabel);
        _errorLabel = MultiplayerUi.Label(string.Empty, 11, MultiplayerUi.ErrorColor, 16);
        _errorLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_errorLabel);

        HBoxContainer bottom = MultiplayerUi.Row(8);
        _leaveButton = MultiplayerUi.Button("Выйти из комнаты (Esc)", 26, 12);
        _leaveButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _leaveButton.CustomMinimumSize = new Vector2(220, 26);
        _leaveButton.Pressed += () =>
        {
            if (!_leaving)
            {
                LeaveAndClose();
            }
        };
        bottom.AddChild(_leaveButton);
        Label hint = MultiplayerUi.Label("Игра начнётся сразу в полёте у станции. Чат — Y · ПКМ/удержание — выйти.", 9, PsxMenuTheme.TextDim);
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        bottom.AddChild(hint);
        root.AddChild(bottom);
    }

    private void OnFreeAccessToggled(bool pressed)
    {
        if (_updating)
        {
            return;
        }

        NetSession.Instance?.SetFreeAccess(pressed);
    }

    private void OnStartPressed()
    {
        NetSession? session = NetSession.Instance;
        if (session is null || !session.IsHost)
        {
            return;
        }

        _startButton.Disabled = true;
        if (!session.StartGame())
        {
            _startButton.Disabled = false;
            _errorLabel.Text = "Не удалось начать игру: комната уже запущена или закрыта.";
        }
    }

    private void OnReadyPressed()
    {
        NetSession? session = NetSession.Instance;
        if (session is null || !session.IsClient || session.Lobby is null)
        {
            return;
        }

        LobbyPlayerDto? me = session.Lobby.FindPlayer(session.LocalPlayerId);
        bool ready = !(me?.Ready ?? false);
        session.SendReady(ready);
    }

    private void OnDisconnected(string message)
    {
        if (!_open || !Visible)
        {
            return;
        }

        _lastError = message;
        _chat?.AbandonChat();
        _errorLabel.Text = message + " Нажмите Esc или «Выйти», чтобы вернуться в меню.";
        _startButton.Disabled = true;
        _readyButton.Disabled = true;
        _freeAccessToggle.Disabled = true;
        foreach (Button button in _roleButtons)
        {
            button.Disabled = true;
        }

        _leaveButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>Обновляет экран по текущему состоянию <see cref="NetSession"/>.</summary>
    public void Refresh()
    {
        NetSession? session = NetSession.Instance;
        if (session is null || !_open || !Visible)
        {
            return;
        }

        bool host = session.IsHost;
        LobbyState? lobby = session.Lobby;
        _leaving = false;
        _modeLabel.Text = MultiplayerText.ModeLabel(session.Mode);

        _codeLabel.Text = session.IsClient
            ? (session.RoomCode.Length > 0 ? session.RoomCode : "LAN")
            : session.Mode == NetSessionMode.HostingRelay ? session.RoomCode : "LAN / IP";

        bool relayRoom = session.Mode == NetSessionMode.HostingRelay || (session.IsClient && session.RoomCode.Length > 0);
        if (relayRoom)
        {
            _infoLabel.Text = $"Приглашение: код {session.RoomCode} · мастер {session.MasterUrl} · relay {session.RelayHost}:{session.RelayPort} · "
                + $"Сид 0x{session.WorldSeed:X16} · слоты: хост + до 3 друзей";
        }
        else if (host)
        {
            _infoLabel.Text = $"Приглашение (LAN/IP): порт {NetDefaults.DirectPort} (TCP) · Сид 0x{session.WorldSeed:X16} · "
                + $"друзья вводят «Прямой IP:порт» → ваш IP:{NetDefaults.DirectPort}";
        }
        else
        {
            _infoLabel.Text = $"Прямое подключение · Хост: {session.Client?.HostName ?? "?"} · порт {NetDefaults.DirectPort} · Сид 0x{session.WorldSeed:X16}";
        }

        if (_copyButton is not null)
        {
            _copyButton.Text = relayRoom
                ? "Скопировать код и приглашение (C)"
                : "Скопировать приглашение (C)";
        }

        _inviteLabel.Text = session.IsClient
            ? (session.RoomCode.Length > 0 ? "Сообщите код друзьям" : "Прямое подключение")
            : session.Mode == NetSessionMode.HostingRelay
                ? "Сообщите код друзьям"
                : $"Друзья вводят ваш IP и порт {NetDefaults.DirectPort}";

        int readyCount = 0;
        int totalPlayers = lobby?.Players.Count ?? 0;
        if (lobby is not null)
        {
            foreach (LobbyPlayerDto player in lobby.Players)
            {
                if (player.IsHost || player.Ready)
                {
                    readyCount++;
                }
            }
        }

        _readySummaryLabel.Text = lobby is null
            ? "ГОТОВЫ: —"
            : $"ГОТОВЫ: {readyCount.ToString(CultureInfo.InvariantCulture)}/{totalPlayers.ToString(CultureInfo.InvariantCulture)}";
        _readySummaryLabel.AddThemeColorOverride(
            "font_color",
            lobby is not null && totalPlayers > 0 && readyCount >= totalPlayers
                ? PsxMenuTheme.Green
                : MultiplayerUi.WarningColor);

        _hostBox.Visible = host && session.IsActive;
        _clientBox.Visible = session.IsClient;

        if (host && _selectedPlayerId < 0 && lobby is not null)
        {
            foreach (LobbyPlayerDto candidate in lobby.Players)
            {
                if (!candidate.IsHost)
                {
                    _selectedPlayerId = candidate.PlayerId;
                    break;
                }
            }
        }

        var signature = new StringBuilder();
        if (lobby is not null)
        {
            foreach (LobbyPlayerDto player in lobby.Players)
            {
                signature.Append(player.PlayerId).Append('|').Append(player.Name).Append('|')
                    .Append(player.Role).Append('|').Append(player.Ready ? '1' : '0').Append(';');
            }
        }

        signature.Append(host ? "H" : "C").Append(_selectedPlayerId);
        if (signature.ToString() != _rowSignature)
        {
            _rowSignature = signature.ToString();
            RebuildPlayerRows(session, lobby, host);
        }

        UpdatePings();

        if (host)
        {
            _updating = true;
            _freeAccessToggle.ButtonPressed = session.FreeAccess;
            _updating = false;
            _statusLabel.Text = session.FreeAccess
                ? "Свободный доступ ВКЛ: общее управление кораблём и все команды клиентов (NextRun — только хост)."
                : "Свободный доступ ВЫКЛ: раздельное управление по ролям — Пилот ведёт корабль, Штурман строит курс, Квартирмейстер торгует. Хост — Пилот.";
            if (!_lastError.Contains("Выйти", StringComparison.Ordinal))
            {
                _startButton.Disabled = false;
            }
        }
        else
        {
            LobbyPlayerDto? me = lobby?.FindPlayer(session.LocalPlayerId);
            bool ready = me?.Ready ?? false;
            _readyButton.Text = ready ? "Готов: ДА (Enter — отменить)" : "Готов: НЕТ (Enter — подтвердить)";
            _waitHostLabel.Text = ready
                ? "Вы готовы. Ждём хоста…"
                : "Ждём хоста… Отметьте готовность и дождитесь старта.";
            string roleLabel = MultiplayerText.RoleLabel(me?.Role);
            _statusLabel.Text = lobby is null
                ? "Ожидание списка игроков от хоста…"
                : $"Ваша роль: {roleLabel} · Свободный доступ: {(session.FreeAccess ? "ВКЛ" : "ВЫКЛ")}. Роль назначает хост в лобби; штурвал — у Пилота.";
        }
    }

    private void RebuildPlayerRows(NetSession session, LobbyState? lobby, bool host)
    {
        foreach (Node child in _playersBox.GetChildren())
        {
            child.QueueFree();
        }

        _pingLabels.Clear();
        _roleButtons.Clear();
        IReadOnlyList<LobbyPlayerDto>? players = lobby?.Players;
        int maxPlayers = lobby?.MaxPlayers ?? NetDefaults.MaxPlayers;
        int count = players?.Count ?? 0;

        if (players is not null)
        {
            foreach (LobbyPlayerDto player in players)
            {
                _playersBox.AddChild(BuildPlayerRow(session, player, host));
            }
        }

        for (int i = count; i < maxPlayers; i++)
        {
            HBoxContainer emptyRow = MultiplayerUi.Row(6);
            emptyRow.CustomMinimumSize = new Vector2(0, 24);
            emptyRow.AddChild(MultiplayerUi.Label("  ", 12, PsxMenuTheme.TextDim));
            emptyRow.AddChild(MultiplayerUi.Label("#" + i.ToString(CultureInfo.InvariantCulture), 12, PsxMenuTheme.TextDim));
            emptyRow.AddChild(MultiplayerUi.Label("●", 14, MultiplayerText.PlayerColor(i + 1)));
            emptyRow.AddChild(MultiplayerUi.Label("свободный слот — ждём игрока…", 11, PsxMenuTheme.TextDisabled));
            _playersBox.AddChild(emptyRow);
        }
    }

    /// <summary>Собирает текст приглашения (код комнаты, мастер/relay или LAN-порт) для буфера обмена.</summary>
    private static string BuildInviteText(NetSession session)
    {
        var text = new StringBuilder();
        text.AppendLine("Dark Space — сетевая игра");
        bool relayRoom = session.Mode == NetSessionMode.HostingRelay
            || (session.IsClient && session.RoomCode.Length > 0);
        if (relayRoom)
        {
            string code = session.RoomCode;
            text.AppendLine("Код комнаты: " + code);
            text.AppendLine("Мастер: " + session.MasterUrl);
            text.AppendLine("Relay: " + session.RelayHost + ":" + session.RelayPort.ToString(CultureInfo.InvariantCulture));
            text.AppendLine("Вход: главное меню → «Сетевая игра» → введите код " + code + " → «Присоединиться по коду».");
            if (session.IsClient && session.Client?.HostName is { Length: > 0 } hostName)
            {
                text.AppendLine("Хост: " + hostName);
            }
        }
        else
        {
            text.AppendLine("Прямое подключение (LAN/IP): порт " + NetDefaults.DirectPort.ToString(CultureInfo.InvariantCulture) + " (TCP)");
            text.AppendLine("Вход: «Сетевая игра» → «Прямой IP:порт» → <IP хоста>:" + NetDefaults.DirectPort.ToString(CultureInfo.InvariantCulture));
            if (session.IsClient && session.Client?.HostName is { Length: > 0 } hostName)
            {
                text.AppendLine("Хост: " + hostName);
            }
        }

        return text.ToString().TrimEnd();
    }

    /// <summary>Копирует код/приглашение в буфер обмена и показывает подтверждение «Код скопирован: …».</summary>
    private void CopyInvite()
    {
        NetSession? session = NetSession.Instance;
        if (session is null || !session.IsActive || _leaving)
        {
            return;
        }

        string invite = BuildInviteText(session);
        bool copied;
        try
        {
            DisplayServer.ClipboardSet(invite);
            copied = true;
        }
        catch (Exception)
        {
            copied = false;
        }

        string code = session.RoomCode;
        if (copied)
        {
            _copyFeedbackLabel.Text = code.Length > 0
                ? $"Код скопирован: {code} (с приглашением)"
                : $"Приглашение скопировано (порт {NetDefaults.DirectPort})";
            _copyFeedbackLabel.AddThemeColorOverride("font_color", PsxMenuTheme.Green);
            AudioDirector.PlayUi(UiCue.Confirm);
        }
        else
        {
            _copyFeedbackLabel.Text = "Буфер обмена недоступен — перепишите код вручную";
            _copyFeedbackLabel.AddThemeColorOverride("font_color", MultiplayerUi.ErrorColor);
        }

        _copyFeedbackTimer = CopyFeedbackSeconds;
    }

    private Control BuildPlayerRow(NetSession session, LobbyPlayerDto player, bool host)
    {
        Color color = MultiplayerText.PlayerColor(player.PlayerId);
        bool selected = host && player.PlayerId == _selectedPlayerId && !player.IsHost;
        var row = new PanelContainer();
        if (host && !player.IsHost)
        {
            // Клик/тап по строке выбирает слот для клавиш W/S и Q/E (раньше слот выбирался только клавиатурой).
            row.MouseFilter = MouseFilterEnum.Stop;
            row.MouseDefaultCursorShape = CursorShape.PointingHand;
            int rowPlayerId = player.PlayerId;
            row.GuiInput += @event =>
            {
                if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    Callable.From(() => SelectPlayer(session, rowPlayerId)).CallDeferred();
                }
            };
        }

        row.AddThemeStyleboxOverride(
            "panel",
            MultiplayerUi.Box(
                selected ? new Color(0.03f, 0.07f, 0.07f, 0.95f) : new Color(0.012f, 0.018f, 0.032f, 0.9f),
                selected ? PsxMenuTheme.Cyan : new Color(0.18f, 0.24f, 0.32f, 0.9f)));

        HBoxContainer line = MultiplayerUi.Row(6);
        row.AddChild(line);

        line.AddChild(MultiplayerUi.Label(selected ? "►" : " ", 12, PsxMenuTheme.Cyan));
        line.AddChild(MultiplayerUi.Label("#" + player.Slot.ToString(CultureInfo.InvariantCulture), 12, PsxMenuTheme.TextDim));
        line.AddChild(MultiplayerUi.Label("●", 14, color));
        Label nameLabel = MultiplayerUi.Label(player.Name + (player.IsHost ? "  ★ ХОСТ" : string.Empty), 13, color);
        nameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(nameLabel);

        bool canEditRole = host && !player.IsHost && session.Lobby is { IsPlaying: false };
        if (canEditRole)
        {
            var roleButton = MultiplayerUi.Button("Роль: " + MultiplayerText.RoleLabel(player.Role), 24, 11);
            roleButton.CustomMinimumSize = new Vector2(178, 24);
            roleButton.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            int playerId = player.PlayerId;
            roleButton.Pressed += () => CyclePlayerRole(session, playerId, 1);
            _roleButtons.Add(roleButton);
            line.AddChild(roleButton);
        }
        else
        {
            Label roleLabel = MultiplayerUi.Label("Роль: " + MultiplayerText.RoleLabel(player.Role), 11, PsxMenuTheme.TextMain);
            roleLabel.CustomMinimumSize = new Vector2(178, 0);
            roleLabel.HorizontalAlignment = HorizontalAlignment.Center;
            line.AddChild(roleLabel);
        }

        Label readyLabel = MultiplayerUi.Label(player.IsHost || player.Ready ? "ГОТОВ" : "не готов", 11, player.IsHost || player.Ready ? PsxMenuTheme.Green : PsxMenuTheme.TextDim);
        readyLabel.CustomMinimumSize = new Vector2(64, 0);
        readyLabel.HorizontalAlignment = HorizontalAlignment.Center;
        line.AddChild(readyLabel);

        Label pingLabel = MultiplayerUi.Label(player.IsHost ? "хост" : "— мс", 11, PsxMenuTheme.TextDim);
        pingLabel.CustomMinimumSize = new Vector2(56, 0);
        pingLabel.HorizontalAlignment = HorizontalAlignment.Right;
        line.AddChild(pingLabel);
        _pingLabels[player.PlayerId] = pingLabel;
        return row;
    }

    private void UpdatePings()
    {
        NetSession? session = NetSession.Instance;
        LobbyState? lobby = session?.Lobby;
        if (session is null || lobby is null)
        {
            return;
        }

        foreach (LobbyPlayerDto player in lobby.Players)
        {
            if (!_pingLabels.TryGetValue(player.PlayerId, out Label? label))
            {
                continue;
            }

            if (player.IsHost)
            {
                label.Text = "хост";
                continue;
            }

            int ping = player.PingMs;
            if (session.IsClient && player.PlayerId == session.LocalPlayerId)
            {
                ping = Math.Max(ping, session.PingMs);
            }

            label.Text = ping > 0 ? $"{ping} мс" : "… мс";
            label.AddThemeColorOverride(
                "font_color",
                ping <= 0 ? PsxMenuTheme.TextDim : ping < 80 ? PsxMenuTheme.Green : ping < 200 ? MultiplayerUi.WarningColor : MultiplayerUi.ErrorColor);
        }
    }

    private void SelectPlayer(NetSession session, int playerId)
    {
        if (_leaving || _selectedPlayerId == playerId)
        {
            return;
        }

        _selectedPlayerId = playerId;
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        Refresh();
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void MoveSelection(NetSession session, int direction)
    {
        LobbyState? lobby = session.Lobby;
        if (lobby is null)
        {
            return;
        }

        var remote = new List<int>();
        foreach (LobbyPlayerDto player in lobby.Players)
        {
            if (!player.IsHost)
            {
                remote.Add(player.PlayerId);
            }
        }

        if (remote.Count == 0)
        {
            return;
        }

        int index = remote.IndexOf(_selectedPlayerId);
        index = index < 0 ? 0 : (index + direction + remote.Count) % remote.Count;
        _selectedPlayerId = remote[index];
        Refresh();
    }

    private void CycleSelectedRole(NetSession session, int direction)
    {
        if (_selectedPlayerId < 0)
        {
            MoveSelection(session, 1);
            return;
        }

        CyclePlayerRole(session, _selectedPlayerId, direction);
    }

    private void CyclePlayerRole(NetSession session, int playerId, int direction)
    {
        LobbyState? lobby = session.Lobby;
        LobbyPlayerDto? player = lobby?.FindPlayer(playerId);
        if (player is null || player.IsHost)
        {
            return;
        }

        NetRole current = MultiplayerText.ParseRole(player.Role);
        NetRole next = direction >= 0 ? MultiplayerText.NextRole(current) : PreviousRole(current);
        session.SetPlayerRole(playerId, next);
    }

    private static NetRole PreviousRole(NetRole role) => role switch
    {
        NetRole.Pilot => NetRole.Crew,
        NetRole.Navigator => NetRole.Pilot,
        NetRole.Quartermaster => NetRole.Navigator,
        _ => NetRole.Quartermaster,
    };

    /// <summary>
    /// Немедленно скрывает лобби при старте сетевой игры (смена сцены): без анимации и без
    /// события <see cref="Closed"/>. Вызывается на пике портала под сменой сцены.
    /// </summary>
    public void HideForGameStart()
    {
        _chat?.AbandonChat();
        _open = false;
        _leaving = true;
        Visible = false;
        UiPortalTransition.ReleaseFocusInside(this);
    }

    private void LeaveAndClose()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        _leaving = true;
        _chat?.AbandonChat();
        string? error = _lastError.Length > 0 ? _lastError : null;
        UiPortalTransition.ReleaseFocusInside(this);
        NetSession.Instance?.Leave();
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            UiPortalTransition.ReleaseFocusInside(this);
            _lastError = string.Empty;
            Closed?.Invoke(error);
        });
    }
}
