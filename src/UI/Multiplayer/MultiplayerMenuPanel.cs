using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Net;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Multiplayer;

/// <summary>
/// Экран «Сетевая игра» главного меню: имя пилота, адрес мастера, создание комнаты
/// (через мастер+relay или напрямую LAN/IP), вход по коду, прямой IP:порт и список комнат.
/// </summary>
/// <remarks>
/// Полноэкранный оверлей 640×480 в теме <see cref="PsxMenuTheme"/>; собирается кодом.
/// Сетевые операции идут через autoload <see cref="NetSession"/> и не блокируют главный поток.
/// </remarks>
public partial class MultiplayerMenuPanel : Control
{
    private const string LobbyScene = "res://src/Gameplay/Ship/SystemFlightView.tscn";

    private readonly List<Button> _actionButtons = new();

    private LineEdit _nameEdit = null!;
    private LineEdit _masterEdit = null!;
    private LineEdit _codeEdit = null!;
    private LineEdit _directEdit = null!;
    private Label _statusLabel = null!;
    private Label _errorLabel = null!;
    private Button _createButton = null!;
    private Button _hostDirectButton = null!;
    private Button _joinCodeButton = null!;
    private Button _joinDirectButton = null!;
    private Button _browseButton = null!;
    private Button _backButton = null!;
    private RoomBrowserPanel? _browser;
    private readonly PointerGestureTracker _touch = new();
    private bool _busy;
    private bool _open;

    /// <summary>Сессия успешно создана/подключена — можно показывать лобби.</summary>
    public event Action? LobbyEntered;

    /// <summary>Панель закрыта (Назад/Esc).</summary>
    public event Action? Closed;

    /// <summary>
    /// Открыта ли панель логически (сразу после <c>Open</c>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Идёт ли сейчас подключение/создание комнаты.</summary>
    public bool IsBusy => _busy;

    /// <inheritdoc />
    public override void _Ready()
    {
        Theme = PsxMenuTheme.Create();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        BuildUi();
        Visible = false;

        NetSession? session = NetSession.Instance;
        if (session is not null)
        {
            session.LobbyChanged += OnSessionLobbyChanged;
            session.ErrorOccurred += OnSessionError;
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        NetSession? session = NetSession.Instance;
        if (session is not null)
        {
            session.LobbyChanged -= OnSessionLobbyChanged;
            session.ErrorOccurred -= OnSessionError;
        }
    }

    /// <summary>Показывает экран и обновляет поля из сохранённых настроек.</summary>
    /// <remarks>Появление панели происходит на пике короткого портального перехода.</remarks>
    public void Open()
    {
        MultiplayerSettings.EnsureLoaded();
        _nameEdit.Text = MultiplayerSettings.PlayerName;
        _masterEdit.Text = MultiplayerSettings.MasterUrl;
        _directEdit.Text = MultiplayerSettings.DirectAddress;
        _codeEdit.Text = string.Empty;
        _errorLabel.Text = string.Empty;
        _statusLabel.Text = $"По умолчанию мастер: {MultiplayerSettings.DefaultMasterUrl} (порты 27500/27501/27502). Локально: http://127.0.0.1:27500.";
        SetBusy(false, string.Empty);
        _open = true;
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            _createButton.CallDeferred(Control.MethodName.GrabFocus);
        });
    }

    /// <summary>Скрывает экран с коротким портальным переходом.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        SaveFields();
        _open = false;
        UiPortalTransition.ReleaseFocusInside(this);
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            _browser?.HideBrowser(animate: false);
            UiPortalTransition.ReleaseFocusInside(this);
            Closed?.Invoke();
        });
    }

    /// <summary>
    /// Немедленно скрывает панель при переходе в лобби (без анимации и без события
    /// <see cref="Closed"/>): вызывается на пике портала, когда лобби уже готово открыться.
    /// </summary>
    public void HideForLobby()
    {
        _open = false;
        Visible = false;
        _browser?.HideBrowser(animate: false);
        UiPortalTransition.ReleaseFocusInside(this);
    }

    /// <summary>Показывает ошибку в панели (например, после разрыва соединения в лобби).</summary>
    /// <param name="message">Текст ошибки.</param>
    public void ShowError(string message)
    {
        _errorLabel.Text = message ?? string.Empty;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open || !Visible || _busy)
        {
            _touch.Reset();
            return;
        }

        PointerGestureEvent? gesture = _touch.Poll(PointerGestureTracker.NowMs);
        if (gesture is { Kind: PointerGestureKind.LongPress })
        {
            Close();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible || _browser is { IsOpen: true } or { Visible: true })
        {
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
            PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
            if (gesture is { Kind: PointerGestureKind.LongPress } && !_busy)
            {
                GetViewport().SetInputAsHandled();
                Close();
            }

            return;
        }

        if (@event.IsActionPressed("ui_cancel") && !_busy)
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
        else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } && !_busy)
        {
            GetViewport().SetInputAsHandled();
            if (GetViewport().GuiGetFocusOwner() is LineEdit)
            {
                // ПКМ в поле ввода сначала выводит фокус, повторный ПКМ уже закрывает панель.
                GetViewport().GuiReleaseFocus();
                return;
            }

            Close();
        }
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void BuildUi()
    {
        // Живой космос меню остаётся видимым за панелью: мягкая градиентная шторка
        // (слева темнее — текст читается, справа планета просвечивает), а не глухая заливка.
        TextureRect dim = MenuCosmosView.CreateBackdropShade(0.60f, 0.28f);
        dim.MouseFilter = MouseFilterEnum.Stop;
        AddChild(dim);

        var panel = new PanelContainer { Name = "Panel" };
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.AddThemeStyleboxOverride(
            "panel",
            MultiplayerUi.Box(new Color(0.015f, 0.020f, 0.035f, 0.52f), new Color(0.0f, 0.55f, 0.55f, 0.55f)));
        panel.OffsetLeft = 18;
        panel.OffsetTop = 8;
        panel.OffsetRight = -18;
        panel.OffsetBottom = -8;
        AddChild(panel);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 4);
        panel.AddChild(root);

        var title = MultiplayerUi.Label("СЕТЕВАЯ ИГРА", 18, PsxMenuTheme.Green);
        root.AddChild(title);
        root.AddChild(MultiplayerUi.Label("Общий корабль · до 4 игроков · хост авторитетен", 10, PsxMenuTheme.TextDim));

        HBoxContainer nameRow = MultiplayerUi.Row();
        nameRow.AddChild(MultiplayerUi.Label("Имя пилота:", 12, PsxMenuTheme.TextMain));
        _nameEdit = MultiplayerUi.LineEdit("Пилот", 24, 220, 24);
        _nameEdit.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        nameRow.AddChild(_nameEdit);
        root.AddChild(nameRow);

        HBoxContainer masterRow = MultiplayerUi.Row();
        masterRow.AddChild(MultiplayerUi.Label("Мастер:", 12, PsxMenuTheme.TextMain));
        _masterEdit = MultiplayerUi.LineEdit(MultiplayerSettings.DefaultMasterUrl, 160, 400, 24);
        _masterEdit.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        masterRow.AddChild(_masterEdit);
        root.AddChild(masterRow);

        Label masterHint = MultiplayerUi.Label(
            "Мастер по умолчанию: play.dartpower.xyz:27500 (порты 27500/27501/27502). Локально: http://127.0.0.1:27500. Прямой хост работает без мастера.",
            9,
            PsxMenuTheme.TextDim,
            22);
        masterHint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(masterHint);

        _statusLabel = MultiplayerUi.Label(string.Empty, 11, MultiplayerUi.WarningColor, 16);
        _statusLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_statusLabel);

        _errorLabel = MultiplayerUi.Label(string.Empty, 11, MultiplayerUi.ErrorColor, 28);
        _errorLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        root.AddChild(_errorLabel);

        _createButton = MultiplayerUi.Button("Создать комнату (мастер + relay)", 28, 13, primary: true);
        _createButton.Pressed += OnCreateViaMaster;
        _actionButtons.Add(_createButton);
        root.AddChild(_createButton);

        _hostDirectButton = MultiplayerUi.Button("Хост напрямую (LAN/IP, порт 27502)", 26, 12);
        _hostDirectButton.Pressed += OnHostDirect;
        _actionButtons.Add(_hostDirectButton);
        root.AddChild(_hostDirectButton);

        HBoxContainer joinCodeRow = MultiplayerUi.Row();
        _codeEdit = MultiplayerUi.LineEdit("Код комнаты (ABC123)", 8, 140, 26);
        _codeEdit.Alignment = HorizontalAlignment.Center;
        _codeEdit.TextSubmitted += _ => OnJoinByCode();
        joinCodeRow.AddChild(_codeEdit);
        _joinCodeButton = MultiplayerUi.Button("Присоединиться по коду", 26, 12);
        _joinCodeButton.Pressed += OnJoinByCode;
        _actionButtons.Add(_joinCodeButton);
        joinCodeRow.AddChild(_joinCodeButton);
        root.AddChild(joinCodeRow);

        HBoxContainer joinDirectRow = MultiplayerUi.Row();
        _directEdit = MultiplayerUi.LineEdit("IP:порт", 64, 140, 26);
        _directEdit.Alignment = HorizontalAlignment.Center;
        _directEdit.TextSubmitted += _ => OnJoinDirect();
        joinDirectRow.AddChild(_directEdit);
        _joinDirectButton = MultiplayerUi.Button("Прямой IP:порт", 26, 12);
        _joinDirectButton.Pressed += OnJoinDirect;
        _actionButtons.Add(_joinDirectButton);
        joinDirectRow.AddChild(_joinDirectButton);
        root.AddChild(joinDirectRow);

        _browseButton = MultiplayerUi.Button("Список комнат (мастер)", 24, 12);
        _browseButton.Pressed += OnBrowseRooms;
        _actionButtons.Add(_browseButton);
        root.AddChild(_browseButton);

        _backButton = MultiplayerUi.Button("Назад", 26, 12);
        _backButton.Pressed += Close;
        root.AddChild(_backButton);

        var hint = MultiplayerUi.Label("Esc/ПКМ/удержание — назад · Enter — нажать · в лобби C/кнопка копирует код", 9, PsxMenuTheme.TextDim);
        root.AddChild(hint);

        _browser = new RoomBrowserPanel { Name = "RoomBrowser" };
        AddChild(_browser);
        _browser.JoinRequested += code =>
        {
            _codeEdit.Text = code;
            OnJoinByCode();
        };
        _browser.Closed += () => _browseButton.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void SaveFields()
    {
        MultiplayerSettings.PlayerName = MultiplayerSettings.NormalizeName(_nameEdit.Text);
        MultiplayerSettings.MasterUrl = MultiplayerSettings.NormalizeMasterUrl(_masterEdit.Text);
        MultiplayerSettings.DirectAddress = MultiplayerSettings.NormalizeDirectAddress(_directEdit.Text);
        MultiplayerSettings.Save();
        _nameEdit.Text = MultiplayerSettings.PlayerName;
        _masterEdit.Text = MultiplayerSettings.MasterUrl;
        _directEdit.Text = MultiplayerSettings.DirectAddress;
    }

    private void SetBusy(bool busy, string status)
    {
        _busy = busy;
        foreach (Button button in _actionButtons)
        {
            button.Disabled = busy;
        }

        _backButton.Disabled = busy;
        _nameEdit.Editable = !busy;
        _masterEdit.Editable = !busy;
        _codeEdit.Editable = !busy;
        _directEdit.Editable = !busy;
        if (status.Length > 0)
        {
            _statusLabel.Text = status;
        }
    }

    private void StartAction(Func<Task> starter, string busyText)
    {
        if (_busy)
        {
            return;
        }

        _errorLabel.Text = string.Empty;
        _statusLabel.Text = busyText;
        SetBusy(true, busyText);
        Task task = starter();
        _ = task.ContinueWith(
            t => _ = t.Exception,
            System.Threading.CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void OnCreateViaMaster()
    {
        SaveFields();
        NetSession? session = NetSession.Instance;
        if (session is null)
        {
            _errorLabel.Text = "Сервис NetSession не загружен.";
            return;
        }

        StartAction(() => session.HostViaMasterAsync(), "Создание комнаты на мастере и регистрация на relay…");
    }

    private void OnHostDirect()
    {
        SaveFields();
        NetSession? session = NetSession.Instance;
        if (session is null)
        {
            _errorLabel.Text = "Сервис NetSession не загружен.";
            return;
        }

        StartAction(() => session.HostDirectAsync(), $"Запуск прямого хоста на порту {DarkSpace.Core.Network.Net.NetDefaults.DirectPort}…");
    }

    private void OnJoinByCode()
    {
        SaveFields();
        string code = MasterApiClient.NormalizeCode(_codeEdit.Text);
        if (!DarkSpace.Core.Network.Net.NetRoomCode.IsValid(code))
        {
            _errorLabel.Text = "Введите код комнаты (6 символов, например ABC123). Проверьте раскладку клавиатуры (рус/англ).";
            _codeEdit.CallDeferred(Control.MethodName.GrabFocus);
            return;
        }

        NetSession? session = NetSession.Instance;
        if (session is null)
        {
            _errorLabel.Text = "Сервис NetSession не загружен.";
            return;
        }

        StartAction(() => session.JoinByCodeAsync(code), $"Поиск комнаты {code} на мастере и подключение через relay…");
    }

    private void OnJoinDirect()
    {
        SaveFields();
        if (!MultiplayerSettings.TryParseDirectAddress(_directEdit.Text, out string host, out int port))
        {
            _errorLabel.Text = "Некорректный адрес. Формат: IP:порт, например 127.0.0.1:27502.";
            _directEdit.CallDeferred(Control.MethodName.GrabFocus);
            return;
        }

        NetSession? session = NetSession.Instance;
        if (session is null)
        {
            _errorLabel.Text = "Сервис NetSession не загружен.";
            return;
        }

        StartAction(() => session.JoinDirectAsync($"{host}:{port}"), $"Прямое подключение к {host}:{port}…");
    }

    private void OnBrowseRooms()
    {
        SaveFields();
        _errorLabel.Text = string.Empty;
        _browser?.Open(MultiplayerSettings.MasterUrl);
    }

    private void OnSessionLobbyChanged()
    {
        if (!Visible || !_busy)
        {
            return;
        }

        NetSession? session = NetSession.Instance;
        if (session is null || !session.IsActive)
        {
            return;
        }

        SetBusy(false, string.Empty);
        LobbyEntered?.Invoke();
    }

    private void OnSessionError(string message)
    {
        if (!Visible)
        {
            return;
        }

        SetBusy(false, string.Empty);
        _statusLabel.Text = "Не удалось подключиться.";
        _errorLabel.Text = message;
    }
}
