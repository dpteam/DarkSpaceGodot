using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using DarkSpace.Core.UI;
using DarkSpace.UI.Net;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Multiplayer;

/// <summary>
/// Модальный список активных комнат мастера (<c>GET /v1/rooms</c>): выбор комнаты мышью,
/// клавиатурой (стрелки/Enter) или геймпадом; занятые/идущие игры недоступны для входа.
/// </summary>
public partial class RoomBrowserPanel : Control
{
    private readonly ConcurrentQueue<Action> _uiQueue = new();
    private readonly List<Button> _roomButtons = new();

    private Label _statusLabel = null!;
    private VBoxContainer _list = null!;
    private Button _refreshButton = null!;
    private Button _closeButton = null!;
    private readonly PointerGestureTracker _touch = new();
    private bool _loading;
    private bool _open;

    /// <summary>
    /// Открыт ли список логически (сразу после <c>Open</c>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Выбрана комната для входа (код).</summary>
    public event Action<string>? JoinRequested;

    /// <summary>Список закрыт.</summary>
    public event Action? Closed;

    /// <inheritdoc />
    public override void _Ready()
    {
        Theme = PsxMenuTheme.Create();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        BuildUi();
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        while (_uiQueue.TryDequeue(out Action? action))
        {
            action();
        }

        if (!_open || !Visible)
        {
            _touch.Reset();
            return;
        }

        PointerGestureEvent? gesture = _touch.Poll(PointerGestureTracker.NowMs);
        if (gesture is { Kind: PointerGestureKind.LongPress })
        {
            HideBrowser();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
            PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
            if (gesture is { Kind: PointerGestureKind.LongPress })
            {
                GetViewport().SetInputAsHandled();
                HideBrowser();
            }

            return;
        }

        if (@event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            HideBrowser();
        }
        else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            GetViewport().SetInputAsHandled();
            HideBrowser();
        }
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    /// <summary>Открывает список и запрашивает комнаты у мастера.</summary>
    /// <param name="masterUrl">Адрес мастера.</param>
    public void Open(string masterUrl)
    {
        if (_open)
        {
            // Повторное открытие уже показанного списка — обычное обновление без перехода.
            if (Visible)
            {
                StartLoad(masterUrl);
            }

            return;
        }

        _open = true;
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            StartLoad(masterUrl);
        });
    }

    /// <summary>Закрывает список (с коротким портальным переходом).</summary>
    /// <param name="animate">false — скрыть немедленно (родительская панель сама закрывается под порталом).</param>
    /// <param name="afterHidden">Необязательное действие после скрытия/завершения перехода.</param>
    public void HideBrowser(bool animate = true, Action? afterHidden = null)
    {
        if (!_open)
        {
            if (!animate)
            {
                Visible = false;
                afterHidden?.Invoke();
            }

            return;
        }

        _open = false;
        UiPortalTransition.ReleaseFocusInside(this);
        if (!animate)
        {
            Visible = false;
            Closed?.Invoke();
            afterHidden?.Invoke();
            return;
        }

        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            UiPortalTransition.ReleaseFocusInside(this);
            Closed?.Invoke();
            afterHidden?.Invoke();
        });
    }

    private void StartLoad(string masterUrl)
    {
        _statusLabel.Text = "Запрос списка комнат…";
        ClearList();
        _refreshButton.Disabled = true;
        LoadAsync(masterUrl);
    }

    private void BuildUi()
    {
        var dim = new ColorRect
        {
            Color = new Color(0.01f, 0.015f, 0.03f, 0.86f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var panel = new PanelContainer { Name = "BrowserPanel" };
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.OffsetLeft = 44;
        panel.OffsetTop = 24;
        panel.OffsetRight = -44;
        panel.OffsetBottom = -24;
        AddChild(panel);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 5);
        panel.AddChild(root);

        root.AddChild(MultiplayerUi.Label("СПИСОК КОМНАТ (МАСТЕР)", 16, PsxMenuTheme.Green));
        _statusLabel = MultiplayerUi.Label("Загрузка…", 11, MultiplayerUi.WarningColor, 16);
        root.AddChild(_statusLabel);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0, 290),
        };
        root.AddChild(scroll);

        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 3);
        scroll.AddChild(_list);

        _refreshButton = MultiplayerUi.Button("Обновить", 24, 12);
        _refreshButton.Pressed += () => Open(MultiplayerSettings.MasterUrl);
        root.AddChild(_refreshButton);

        _closeButton = MultiplayerUi.Button("Назад", 24, 12);
        _closeButton.Pressed += () => HideBrowser();
        root.AddChild(_closeButton);
    }

    private void LoadAsync(string masterUrl)
    {
        if (_loading)
        {
            return;
        }

        _loading = true;
        string url = MultiplayerSettings.NormalizeMasterUrl(masterUrl);
        _ = Task.Run(async () =>
        {
            try
            {
                IReadOnlyList<MasterRoomListEntry> rooms = await MasterApiClient.ListRoomsAsync(url).ConfigureAwait(false);
                _uiQueue.Enqueue(() => ShowRooms(rooms));
            }
            catch (Exception ex)
            {
                _uiQueue.Enqueue(() =>
                {
                    _loading = false;
                    _refreshButton.Disabled = false;
                    if (_open)
                    {
                        _statusLabel.Text = ex.Message;
                    }
                });
            }
        });
    }

    private void ShowRooms(IReadOnlyList<MasterRoomListEntry> rooms)
    {
        _loading = false;
        _refreshButton.Disabled = false;
        ClearList();
        if (!_open)
        {
            return;
        }

        if (rooms.Count == 0)
        {
            _statusLabel.Text = "Активных комнат нет. Создайте комнату или обновите список (ПКМ/Esc — назад).";
            _closeButton.CallDeferred(Control.MethodName.GrabFocus);
            return;
        }

        _statusLabel.Text = $"Найдено комнат: {rooms.Count}. Enter/клик — войти по коду · ПКМ/Esc — назад.";
        foreach (MasterRoomListEntry room in rooms)
        {
            bool playing = string.Equals(room.Status, "playing", StringComparison.OrdinalIgnoreCase);
            bool full = room.Players >= room.MaxPlayers;
            string status = playing ? "идёт игра" : full ? "заполнена" : "лобби";
            var button = MultiplayerUi.Button($"{room.Code} · {room.RoomName} · {room.HostName} · {room.Players}/{room.MaxPlayers} · {status}", 26, 12);
            string code = room.Code;
            button.Disabled = playing || full;
            button.Pressed += () => HideBrowser(afterHidden: () => JoinRequested?.Invoke(code));
            _roomButtons.Add(button);
            _list.AddChild(button);
        }

        if (_roomButtons.Count > 0)
        {
            _roomButtons[0].CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private void ClearList()
    {
        foreach (Button button in _roomButtons)
        {
            button.QueueFree();
        }

        _roomButtons.Clear();
    }
}
