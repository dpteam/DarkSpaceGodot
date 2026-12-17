using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Инвентарь вылазки. Выбор ячеек и вкладок локальный, предметы, экипировка и результат
/// любого действия приходят только со следующим снимком симуляции.
/// </summary>
public partial class InventoryPanel : Control, IUiHandTarget
{
    private enum Page { Backpack, Hold, Workshop }

    private const int QuickCount = PlayerInventory.QuickSlotCount;
    private const int BackpackColumns = 4;
    private const int HoldColumns = 6;
    private const int SlotsPerPage = 24;
    private readonly int[] _selection = new int[TabTitles.Length];
    private Page _page;
    private int _quick = -1;
    private bool _wholeStack;
    private bool _stickHeld;
    private Vector2 _pointer = Vector2.Inf;
    private SimulationSnapshot? _snapshot;
    private long _openingNotice;

    /// <summary>Запрос симуляции. Аргументы совпадают с действием, индексом и количеством команды вылазки.</summary>
    public event Action<ExpeditionAction, int, int>? Requested;

    /// <summary>Панель закрылась, можно восстановить контекст ввода предыдущего экрана.</summary>
    public event Action? Closed;

    /// <summary>Сейчас ввод принадлежит инвентарю.</summary>
    public bool IsOpen => _snapshot is not null;

    /// <summary>Для членов экипажа без права управления разрешён только просмотр снаряжения пилота.</summary>
    public bool ReadOnly { get; set; }

    private bool CanOperate => !ReadOnly && _snapshot is { Landing.Phase: not (LandingPhase.Descent or LandingPhase.Takeoff) };

    private ExpeditionSnapshot Expedition => _snapshot!.Expedition;
    private ContainerSnapshot CurrentContainer => _page == Page.Hold ? Expedition.ShipHold : Expedition.Personal;
    private int Selected => _selection[(int)_page];
    private ItemStack? Stack => _page == Page.Workshop ? null : CurrentContainer.Slots[Selected];
    private int Quantity => _wholeStack ? Stack?.Count ?? 1 : 1;
    private int Count => _page == Page.Workshop ? RecipeCatalog.All.Count : CurrentContainer.Slots.Count;
    private int Columns => _page == Page.Workshop ? 1 : Count > PlayerInventory.DefaultCapacitySlots
        ? HoldColumns : BackpackColumns;
    private int FirstVisible => Selected / SlotsPerPage * SlotsPerPage;
    private int EndVisible => Math.Min(Count, FirstVisible + SlotsPerPage);
    private SimulationNotice? LatestNotice => _snapshot is { Notices.Count: > 0 } s ? s.Notices[^1] : null;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = IsOpen;
    }

    /// <summary>Показывает рюкзак. Уведомления, поступившие до открытия, не повторяются.</summary>
    public void Open(SimulationSnapshot snapshot)
    {
        _page = Page.Backpack;
        _quick = -1;
        _wholeStack = false;
        _stickHeld = false;
        _pointer = Vector2.Inf;
        _snapshot = snapshot;
        UpdateState(snapshot);
        _openingNotice = LatestNotice?.Id ?? 0;
        Visible = true;
        AudioDirector.PlayUi(UiCue.Click);
    }

    /// <summary>Обновляет состояние, сохраняя выбор на каждой вкладке.</summary>
    public void UpdateState(SimulationSnapshot snapshot)
    {
        if (!IsOpen)
        {
            return;
        }

        _snapshot = snapshot;
        _selection[(int)_page] = Math.Clamp(Selected, 0, Count - 1);
        QueueRedraw();
    }

    /// <summary>Закрывает инвентарь, не ожидая ответа симуляции.</summary>
    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        _snapshot = null;
        Visible = false;
        AudioDirector.PlayUi(UiCue.Back);
        Closed?.Invoke();
    }

    /// <summary>Обработка события из модального контекста вида полёта, включая мышь и геймпад.</summary>
    public void HandleInput(InputEvent input)
    {
        if (!IsOpen)
        {
            return;
        }

        switch (input)
        {
            case InputEventMouseMotion motion:
                _pointer = PointerGestureTracker.ToLocal(this, motion.Position);
                QueueRedraw();
                return;
            case InputEventMouseButton { Pressed: true } mouse:
                if (mouse.ButtonIndex == MouseButton.Right)
                {
                    Close();
                }
                else if (mouse.ButtonIndex == MouseButton.Left)
                {
                    Click(PointerGestureTracker.ToLocal(this, mouse.Position));
                }
                else if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                {
                    MoveSelection(0, mouse.ButtonIndex == MouseButton.WheelDown ? 1 : -1);
                }

                return;
            case InputEventJoypadMotion motion:
                HandleStick(motion);
                return;
            case InputEventKey { Pressed: true, Echo: false }:
            case InputEventJoypadButton { Pressed: true }:
                break;
            default:
                return;
        }

        _pointer = Vector2.Inf;
        Key key = input is InputEventKey k ? (k.PhysicalKeycode == Key.None ? k.Keycode : k.PhysicalKeycode) : Key.None;
        bool Pressed(InputAction action) => Controls.EventIsActionPressed(input, action);
        if (Pressed(InputAction.Inventory) || Pressed(InputAction.UiBack) || Pressed(InputAction.UiPause))
        {
            Close();
        }
        else if (Pressed(InputAction.UiTabPrev) || Pressed(InputAction.UiTabNext))
        {
            SelectTab((int)_page + (Pressed(InputAction.UiTabPrev) ? -1 : 1));
        }
        else if (Pressed(InputAction.UiLeft) || Pressed(InputAction.UiRight))
        {
            MoveSelection(Pressed(InputAction.UiLeft) ? -1 : 1, 0);
        }
        else if (Pressed(InputAction.UiUp) || Pressed(InputAction.UiDown))
        {
            MoveSelection(0, Pressed(InputAction.UiUp) ? -1 : 1);
        }
        else if (Pressed(InputAction.UiConfirm) || Pressed(InputAction.UiInteract))
        {
            Confirm();
        }
        else if (key == Key.T || input is InputEventJoypadButton { ButtonIndex: JoyButton.Y })
        {
            TransferOrBind();
        }
        else if (Pressed(InputAction.MarketSell))
        {
            Sell();
        }
        else if (input is InputEventJoypadButton { ButtonIndex: JoyButton.LeftStick })
        {
            // Переход к быстрым слотам из любой строки без потери исходного предмета для привязки.
            SelectSlot(Selected, _quick < 0 ? 0 : -1);
        }
        else if (key == Key.Q || input is InputEventJoypadButton { ButtonIndex: JoyButton.RightStick })
        {
            ToggleQuantity();
        }
        else if (input is InputEventKey digit)
        {
            for (int i = 0; i < QuickCount; i++)
            {
                if (Pressed(InputAction.DialogueChoice1 + i))
                {
                    if (digit.ShiftPressed)
                    {
                        Request(ExpeditionAction.QuickUse, i);
                    }
                    else if (_page == Page.Backpack)
                    {
                        Request(ExpeditionAction.BindQuick, Selected, i);
                    }

                    break;
                }
            }
        }
    }

    private void HandleStick(InputEventJoypadMotion motion)
    {
        if (motion.Axis is not (JoyAxis.LeftX or JoyAxis.LeftY))
        {
            return;
        }

        // Шум стика не должен пролистывать весь рюкзак за один наклон.
        Vector2 stick = Godot.Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
        if (stick.Length() < InputTuning.UiActionDeadzone)
        {
            _stickHeld = false;
        }
        else if (!_stickHeld)
        {
            _stickHeld = true;
            _pointer = Vector2.Inf;
            bool vertical = Math.Abs(stick.Y) > Math.Abs(stick.X);
            MoveSelection(vertical ? 0 : Math.Sign(stick.X), vertical ? Math.Sign(stick.Y) : 0);
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!IsOpen || !Visible)
        {
            return false;
        }

        // Выбор вкладки, слота и быстрого слота доступен всегда — это просмотр.
        if (CloseRect.HasPoint(localPosition))
        {
            return true;
        }

        for (int i = 0; i < TabTitles.Length; i++)
        {
            if (TabRect(i).HasPoint(localPosition))
            {
                return true;
            }
        }

        for (int i = FirstVisible; i < EndVisible; i++)
        {
            if (SlotRect(i).HasPoint(localPosition))
            {
                return true;
            }
        }

        for (int i = 0; i < QuickCount; i++)
        {
            if (QuickRect(i).HasPoint(localPosition))
            {
                return true;
            }
        }

        if (!CanOperate)
        {
            // Посадка/взлёт: действия недоступны, кнопки рисуются как disabled — стрелка.
            return false;
        }

        if (PrimaryRect.HasPoint(localPosition)
            || SecondaryRect.HasPoint(localPosition)
            || QuantityRect.HasPoint(localPosition))
        {
            return true;
        }

        return SaleRect.HasPoint(localPosition)
            && Selected >= 0 && Selected < CurrentContainer.Slots.Count
            && Stack is { } stack
            && ItemDefs.GetById(stack.ItemId).Kind == InventoryItemKind.Resource;
    }

    private void Click(Vector2 point)
    {
        if (CloseRect.HasPoint(point))
        {
            Close();
            return;
        }

        for (int i = 0; i < TabTitles.Length; i++)
        {
            if (TabRect(i).HasPoint(point))
            {
                SelectTab(i);
                return;
            }
        }

        for (int i = FirstVisible; i < EndVisible; i++)
        {
            if (SlotRect(i).HasPoint(point))
            {
                SelectSlot(i);
                return;
            }
        }

        for (int i = 0; i < QuickCount; i++)
        {
            if (QuickRect(i).HasPoint(point))
            {
                SelectSlot(Selected, i);
                return;
            }
        }

        if (PrimaryRect.HasPoint(point))
        {
            Confirm();
        }
        else if (SecondaryRect.HasPoint(point))
        {
            TransferOrBind();
        }
        else if (SaleRect.HasPoint(point))
        {
            Sell();
        }
        else if (QuantityRect.HasPoint(point))
        {
            ToggleQuantity();
        }
    }

    private void SelectTab(int tab)
    {
        _page = (Page)Mathf.PosMod(tab, TabTitles.Length);
        SelectSlot(Math.Min(Selected, Count - 1));
    }

    private void MoveSelection(int dx, int dy)
    {
        if (_quick >= 0)
        {
            SelectSlot(Selected, dy == 0 ? Mathf.PosMod(_quick + dx, QuickCount) : -1);
            return;
        }

        int next = Selected + dx + dy * Columns;
        if (dy != 0 && (next < 0 || next >= Count))
        {
            // Сохраняем выбранный предмет для привязки с геймпада к ячейке нижнего ряда.
            SelectSlot(Selected, Selected % QuickCount);
            return;
        }

        SelectSlot(Mathf.PosMod(next, Count));
    }

    private void SelectSlot(int index, int quick = -1)
    {
        _selection[(int)_page] = index;
        _quick = quick;
        _wholeStack = false;
        AudioDirector.PlayUi(UiCue.Hover);
        QueueRedraw();
    }

    private void ToggleQuantity()
    {
        if (_quick < 0 && Stack is { Count: > 1 })
        {
            _wholeStack = !_wholeStack;
            AudioDirector.PlayUi(UiCue.Click);
            QueueRedraw();
        }
    }

    private void Confirm()
    {
        if (_quick >= 0)
        {
            Request(ExpeditionAction.QuickUse, _quick);
        }
        else if (_page == Page.Workshop)
        {
            Request(ExpeditionAction.Craft, Selected);
        }
        else if (_page == Page.Hold && Stack is not null)
        {
            Request(ExpeditionAction.Retrieve, Selected, Quantity);
        }
        else if (Stack is { } stack && CanUse(ItemDefs.GetById(stack.ItemId)))
        {
            Request(ExpeditionAction.Use, Selected);
        }
    }

    private void TransferOrBind()
    {
        if (_page == Page.Backpack && Stack is not null)
        {
            if (_quick >= 0)
            {
                Request(ExpeditionAction.BindQuick, Selected, _quick);
            }
            else
            {
                Request(ExpeditionAction.Stow, Selected, Quantity);
            }
        }
    }

    private void Sell()
    {
        if (_quick < 0 && _page == Page.Backpack && Stack is { } stack
            && ItemDefs.GetById(stack.ItemId).Kind == InventoryItemKind.Resource)
        {
            Request(ExpeditionAction.Sell, Selected, Quantity);
        }
    }

    private static bool CanUse(ItemDef item) => item.IsMultitool || item.Consumable is not null;

    private void Request(ExpeditionAction action, int index, int amount = 1)
    {
        if (!CanOperate)
        {
            AudioDirector.PlayUi(UiCue.Denied);
            return;
        }

        AudioDirector.PlayUi(UiCue.Click);
        Requested?.Invoke(action, index, amount);
    }
}
