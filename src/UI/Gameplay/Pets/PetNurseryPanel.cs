using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Input;
using DarkSpace.Core.Pets;
using DarkSpace.Gameplay.Pets;
using DarkSpace.UI.Gameplay.Hub;
using Godot;

namespace DarkSpace.UI.Gameplay.Pets;

/// <summary>
/// Панель питомника в PS1-стиле (логическая сетка 640×480): список «1 активный + 8 в питомнике»,
/// карточка выбранного питомца (внешность, статы, способность, черты, потребности, эволюция),
/// действия (сделать активным, призвать/убрать, следовать/ждать/защищать/возвращаться, атака,
/// особая, кормить, играть) и вкладка «МАГАЗИН» — витрина станционного питомника за кредиты.
/// </summary>
/// <remarks>
/// <para>
/// Панель только отображает <see cref="PetNurseryModel"/> и <see cref="PetShopModel"/> и поднимает
/// события-намерения <see cref="ActivateRequested"/> / <see cref="CommandRequested"/> /
/// <see cref="SummonRequested"/> / <see cref="PurchaseRequested"/>; мир решает и применяет покупку
/// и команды через <c>PetCompanionHost</c> + <c>PetRuntime</c>. Внешних ассетов нет: портрет
/// питомца рисуется процедурно по <see cref="PetVisualPlan"/> того же сида, что и 3D-модель.
/// </para>
/// <para>
/// Управление: <c>W/S</c>/<c>↑/↓</c> — выбор питомца; <c>A/D</c>/<c>←/→</c>/<c>Tab</c> — действие;
/// <c>Enter/Space/E</c> — выполнить (в магазине — купить); <c>V</c> — активировать;
/// <c>C</c> — призвать/убрать; <c>M</c> — вкладка «магазин»; <c>F</c> — кормить; <c>G</c> — играть;
/// <c>PgUp/PgDn</c> — прокрутка; <c>Esc</c>/ПКМ — закрыть. Мышь — клик по строке/действию/вкладке,
/// колесо — выбор. Геймпад — D-pad/стик, плечи (Tab), <c>Y</c> — вкладка, <c>X</c> — призвать/убрать,
/// Confirm — выполнить/купить, Back — закрыть.
/// </para>
/// </remarks>
public partial class PetNurseryPanel : Control
{
    private const float PanelX = 10.0f;
    private const float PanelY = 8.0f;
    private const float PanelW = 620.0f;
    private const float PanelH = 464.0f;
    private const float ListX = 20.0f;
    private const float ListY = 66.0f;
    private const float ListW = 240.0f;
    private const float RowH = 33.0f;
    private const int VisibleRows = 10;
    // Геометрия карточки живёт в ядре (PetNurseryLayout): раскладка проверяется юнит-тестом,
    // чтобы чипы команд и «призвать/убрать» не наезжали друг на друга.
    private const float CardX = PetNurseryLayout.CardX;
    private const float CardY = PetNurseryLayout.CardY;
    private const float CardW = PetNurseryLayout.CardW;
    private const float CardH = PetNurseryLayout.CardH;
    private const int TitleFont = 13;
    private const int BodyFont = 10;
    private const int SmallFont = 8;

    private static readonly PetCommand[] Actions =
    {
        PetCommand.Follow,
        PetCommand.Stay,
        PetCommand.Defend,
        PetCommand.Return,
        PetCommand.Attack,
        PetCommand.Special,
        PetCommand.Feed,
        PetCommand.Play,
    };

    private static readonly string[] ActionLabels =
    {
        "СЛЕД.",
        "ЖДАТЬ",
        "ЗАЩИТА",
        "ВОЗВР.",
        "АТАКА",
        "ОСОБАЯ",
        "КОРМ",
        "ИГРА",
    };

    private static readonly Rect2 ActivateChip = ToRect2(PetNurseryLayout.ActivateChip);

    /// <summary>Чип «призвать/убрать» в ряду над сеткой команд (не перекрывает команды).</summary>
    private static readonly Rect2 SummonChip = ToRect2(PetNurseryLayout.SummonChip);

    /// <summary>Чип «купить» на вкладке магазина.</summary>
    private static readonly Rect2 BuyChip = new(282.0f, 376.0f, 328.0f, 18.0f);

    private static readonly Rect2 KennelTabChip = new(20.0f, 36.0f, 116.0f, 16.0f);

    private static readonly Rect2 ShopTabChip = new(140.0f, 36.0f, 160.0f, 16.0f);

    /// <summary>Индекс слота «призвать/убрать» в цикле действий (после восьми команд).</summary>
    private const int SummonSlotIndex = 8;

    private const int ActionSlotCount = 9;
    private const float ShopRowH = 60.0f;
    private const float TabRowTextY = 48.0f;

    private PetNurseryModel? _model;
    private PetShopModel? _shop;
    private PetVisualPlan? _portrait;
    private ulong _portraitSeed;
    private Action? _onClosed;
    private bool _isOpen;
    private bool _shopTab;
    private int _actionIndex;
    private int _scrollTop;
    private ulong _openedFrame;
    private string _status = string.Empty;

    /// <summary>Панель закрыта (<c>Esc</c>, ПКМ, Back или <see cref="Close"/>).</summary>
    public event Action? Closed;

    /// <summary>Игрок просит сделать питомца активным (сид экземпляра).</summary>
    public event Action<ulong>? ActivateRequested;

    /// <summary>Игрок просит выполнить команду для питомца (сид экземпляра, команда).</summary>
    public event Action<ulong, PetCommand>? CommandRequested;

    /// <summary>Игрок просит призвать или убрать активного питомца.</summary>
    public event Action? SummonRequested;

    /// <summary>Игрок просит купить предложение витрины (индекс предложения).</summary>
    public event Action<int>? PurchaseRequested;

    /// <summary>Открыта ли панель.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущая модель списка (или <see langword="null"/>, если панель закрыта).</summary>
    public PetNurseryModel? Model => _model;

    /// <summary>Текущая витрина питомника (или <see langword="null"/>, если магазин недоступен).</summary>
    public PetShopModel? Shop => _shop;

    /// <summary>Открыта ли вкладка «МАГАЗИН» (иначе — питомник).</summary>
    public bool IsShopTab => _shopTab;

    /// <summary>Сид выбранного питомца (0 — список пуст).</summary>
    public ulong SelectedSeed => _model?.Selected?.InstanceSeed ?? 0UL;

    /// <summary>Выбранное действие (по умолчанию «следовать»).</summary>
    public PetCommand SelectedAction => Actions[Math.Min(_actionIndex, Actions.Length - 1)];

    /// <summary>Выбран слот «призвать/убрать» (девятый слот цикла действий).</summary>
    public bool IsSummonSlot => _actionIndex == SummonSlotIndex;

    /// <summary>Подпись выбранного действия.</summary>
    public string SelectedActionLabel => IsSummonSlot ? "ВЫЗВАТЬ/УБРАТЬ" : ActionLabels[_actionIndex];

    /// <summary>Верхняя позиция окна списка.</summary>
    public int ScrollTop => _scrollTop;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        SetProcess(true);
    }

    /// <summary>Открывает панель по снимку питомника.</summary>
    /// <param name="model">Модель списка питомцев.</param>
    /// <param name="onClosed">Колбэк после <see cref="Closed"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public void Open(PetNurseryModel model, Action? onClosed = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _onClosed = onClosed;
        _isOpen = true;
        _shopTab = false;
        _actionIndex = 0;
        _scrollTop = model.EnsureVisible(0, VisibleRows);
        _openedFrame = Engine.GetProcessFrames();
        _status = string.Empty;
        _portrait = null;
        _portraitSeed = 0UL;
        UpdatePortrait();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Обновляет модель, сохраняя выбранного питомца и прокрутку, если он ещё в списке.</summary>
    /// <param name="model">Новый снимок питомника.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public void Refresh(PetNurseryModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!_isOpen)
        {
            return;
        }

        ulong seed = SelectedSeed;
        _model = model;
        if (seed != 0UL)
        {
            model.SelectSeed(seed);
        }

        _scrollTop = model.EnsureVisible(_scrollTop, VisibleRows);
        UpdatePortrait();
        QueueRedraw();
    }

    /// <summary>
    /// Задаёт витрину питомника. <see langword="null"/> означает, что магазин недоступен
    /// (вне станции); в этом случае вкладка «МАГАЗИН» показывает пояснение.
    /// </summary>
    /// <param name="model">Снимок витрины или <see langword="null"/>.</param>
    public void SetShop(PetShopModel? model)
    {
        int previousIndex = _shop?.SelectedIndex ?? 0;
        _shop = model;
        if (model is not null && previousIndex > 0)
        {
            model.Select(previousIndex);
        }

        UpdatePortrait();
        QueueRedraw();
    }

    /// <summary>Переключает вкладку «ПИТОМНИК» ↔ «МАГАЗИН».</summary>
    /// <param name="shop">Открыть вкладку магазина.</param>
    public void ShowShopTab(bool shop)
    {
        if (!_isOpen || _shopTab == shop)
        {
            return;
        }

        _shopTab = shop;
        _status = string.Empty;
        if (_shop is not null)
        {
            _shop.Select(0);
        }

        UpdatePortrait();
        QueueRedraw();
    }

    /// <summary>Задаёт строку статуса под карточкой (результат команды/ошибка).</summary>
    /// <param name="message">Текст (пустой — очистить).</param>
    public void SetStatus(string? message)
    {
        _status = message ?? string.Empty;
        QueueRedraw();
    }

    /// <summary>Закрывает панель, поднимая <see cref="Closed"/> и колбэк ровно один раз.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _model = null;
        _shop = null;
        _shopTab = false;
        _portrait = null;
        _portraitSeed = 0UL;
        _status = string.Empty;
        _scrollTop = 0;
        _actionIndex = 0;
        Action? callback = _onClosed;
        _onClosed = null;
        QueueRedraw();
        Closed?.Invoke();
        callback?.Invoke();
    }

    /// <summary>Переводит выбор на следующего питомца (по кругу) или на следующее предложение магазина.</summary>
    public void SelectNext()
    {
        if (_shopTab)
        {
            if (_shop?.SelectNext() == true)
            {
                AfterShopSelectionChanged();
            }

            return;
        }

        if (_model?.SelectNext() == true)
        {
            AfterSelectionChanged();
        }
    }

    /// <summary>Переводит выбор на предыдущего питомца (по кругу) или на предыдущее предложение.</summary>
    public void SelectPrevious()
    {
        if (_shopTab)
        {
            if (_shop?.SelectPrevious() == true)
            {
                AfterShopSelectionChanged();
            }

            return;
        }

        if (_model?.SelectPrevious() == true)
        {
            AfterSelectionChanged();
        }
    }

    /// <summary>Сдвигает выбор на <paramref name="delta"/> строк (PgUp/PgDn).</summary>
    /// <param name="delta">Сдвиг.</param>
    public void MoveSelection(int delta)
    {
        if (_shopTab)
        {
            int count = _shop?.Offers.Count ?? 0;
            if (count == 0 || delta == 0)
            {
                return;
            }

            int next = Math.Clamp((_shop!.SelectedIndex) + delta, 0, count - 1);
            if (_shop.Select(next))
            {
                AfterShopSelectionChanged();
            }

            return;
        }

        if (_model?.MoveSelection(delta) == true)
        {
            AfterSelectionChanged();
        }
    }

    /// <summary>Переключает действие по кругу (Tab/плечи/стрелки).</summary>
    /// <param name="step">Шаг (+1 или −1).</param>
    public void CycleAction(int step)
    {
        if (!_isOpen)
        {
            return;
        }

        int count = ActionSlotCount;
        _actionIndex = ((_actionIndex + (step % count)) + count) % count;
        QueueRedraw();
    }

    /// <summary>Выбирает действие по индексу 0…8 (8 — «призвать/убрать»); иной индекс игнорируется.</summary>
    /// <param name="index">Индекс действия.</param>
    public void SelectAction(int index)
    {
        if (!_isOpen || index < 0 || index >= ActionSlotCount)
        {
            return;
        }

        _actionIndex = index;
        QueueRedraw();
    }

    /// <summary>Поднимает намерение «сделать выбранного питомца активным».</summary>
    public void RequestActivate()
    {
        ulong seed = SelectedSeed;
        if (_isOpen && seed != 0UL)
        {
            ActivateRequested?.Invoke(seed);
        }
    }

    /// <summary>
    /// Поднимает намерение выполнить выбранное действие: купить предложение (вкладка магазина),
    /// призвать/убрать питомца (девятый слот) или выполнить команду выбранному питомцу.
    /// </summary>
    public void RequestSelectedAction()
    {
        if (!_isOpen)
        {
            return;
        }

        if (_shopTab)
        {
            if (_shop?.Selected is { } offer)
            {
                PurchaseRequested?.Invoke(offer.Index);
            }

            return;
        }

        if (IsSummonSlot)
        {
            SummonRequested?.Invoke();
            return;
        }

        ulong seed = SelectedSeed;
        if (seed != 0UL)
        {
            CommandRequested?.Invoke(seed, Actions[_actionIndex]);
        }
    }

    /// <summary>Обрабатывает клавишу, как если бы её нажал игрок.</summary>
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
                Close();
                return;
            case Key.M:
                ShowShopTab(!_shopTab);
                return;
            case Key.Up:
            case Key.W:
                SelectPrevious();
                return;
            case Key.Down:
            case Key.S:
                SelectNext();
                return;
            case Key.Left:
            case Key.A:
                if (_shopTab)
                {
                    SelectPrevious();
                    return;
                }

                CycleAction(-1);
                return;
            case Key.Right:
            case Key.D:
                if (_shopTab)
                {
                    SelectNext();
                    return;
                }

                CycleAction(1);
                return;
            case Key.Tab:
                if (_shopTab)
                {
                    ShowShopTab(false);
                    return;
                }

                CycleAction(1);
                return;
            case Key.Q:
                CycleAction(-1);
                return;
            case Key.Pageup:
                MoveSelection(-VisibleRows);
                return;
            case Key.Pagedown:
                MoveSelection(VisibleRows);
                return;
            case Key.V:
                if (!_shopTab)
                {
                    RequestActivate();
                }

                return;
            case Key.C:
                if (!_shopTab)
                {
                    SelectAction(SummonSlotIndex);
                    RequestSelectedAction();
                }

                return;
            case Key.F:
                if (_shopTab)
                {
                    return;
                }

                SelectAction(6);
                RequestSelectedAction();
                return;
            case Key.G:
                if (_shopTab)
                {
                    return;
                }

                SelectAction(7);
                RequestSelectedAction();
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
            case Key.E:
                RequestSelectedAction();
                return;
        }
    }

    /// <summary>Обрабатывает каноническое действие ввода (клавиатура/геймпад).</summary>
    /// <param name="action">Действие ввода.</param>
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
                Close();
                return;
            case InputAction.UiUp:
                SelectPrevious();
                return;
            case InputAction.UiDown:
                SelectNext();
                return;
            case InputAction.UiLeft:
                if (_shopTab)
                {
                    SelectPrevious();
                    return;
                }

                CycleAction(-1);
                return;
            case InputAction.UiRight:
                if (_shopTab)
                {
                    SelectNext();
                    return;
                }

                CycleAction(1);
                return;
            case InputAction.UiTabPrev:
                if (_shopTab)
                {
                    SelectPrevious();
                    return;
                }

                CycleAction(-1);
                return;
            case InputAction.UiTabNext:
                if (_shopTab)
                {
                    SelectNext();
                    return;
                }

                CycleAction(1);
                return;
            case InputAction.UiPageUp:
                MoveSelection(-VisibleRows);
                return;
            case InputAction.UiPageDown:
                MoveSelection(VisibleRows);
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                RequestSelectedAction();
                return;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            return;
        }

        if (DarkSpace.UI.Input.Controls.RepeatPressed(InputAction.UiDown))
        {
            SelectNext();
        }
        else if (DarkSpace.UI.Input.Controls.RepeatPressed(InputAction.UiUp))
        {
            SelectPrevious();
        }
        else if (DarkSpace.UI.Input.Controls.RepeatPressed(InputAction.UiRight))
        {
            if (_shopTab)
            {
                SelectNext();
            }
            else
            {
                CycleAction(1);
            }
        }
        else if (DarkSpace.UI.Input.Controls.RepeatPressed(InputAction.UiLeft))
        {
            if (_shopTab)
            {
                SelectPrevious();
            }
            else
            {
                CycleAction(-1);
            }
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiTabNext))
        {
            if (_shopTab)
            {
                SelectNext();
            }
            else
            {
                CycleAction(1);
            }
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiTabPrev))
        {
            if (_shopTab)
            {
                SelectPrevious();
            }
            else
            {
                CycleAction(-1);
            }
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiPageDown))
        {
            MoveSelection(VisibleRows);
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiPageUp))
        {
            MoveSelection(-VisibleRows);
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiConfirm)
            || DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiInteract))
        {
            RequestSelectedAction();
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiBack)
            || DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiPause))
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

        if (@event is InputEventScreenTouch touch)
        {
            if (touch.Pressed)
            {
                HandleClick(ToDesign(touch.Position));
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventScreenDrag)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseMotion)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            switch (button.ButtonIndex)
            {
                case MouseButton.Left:
                    HandleClick(ToDesign(button.Position));
                    ConsumeInput();
                    return;
                case MouseButton.Right:
                    Close();
                    ConsumeInput();
                    return;
                case MouseButton.WheelUp:
                    SelectPrevious();
                    ConsumeInput();
                    return;
                case MouseButton.WheelDown:
                    SelectNext();
                    ConsumeInput();
                    return;
            }
        }

        if (@event is InputEventKey { Pressed: true, Echo: false } keyEvent)
        {
            Key code = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
            HandleKey(code);
            ConsumeInput();
            return;
        }

        if (@event is InputEventJoypadButton { Pressed: true } padButton)
        {
            // Y — вкладка «питомник/магазин», X — призвать/убрать питомца (в модальной панели свободны).
            JoyButton padButtonId = (JoyButton)padButton.ButtonIndex;
            if (padButtonId == JoyButton.Y)
            {
                ShowShopTab(!_shopTab);
            }
            else if (padButtonId == JoyButton.X && !_shopTab)
            {
                SelectAction(SummonSlotIndex);
                RequestSelectedAction();
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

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

        DrawRect(new Rect2(Vector2.Zero, new Vector2(640.0f, 480.0f)), StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, StationHubUiTheme.Cyan, false, 2.0f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3.0f, 3.0f), panel.Size - new Vector2(6.0f, 6.0f)),
            StationHubUiTheme.WithAlpha(StationHubUiTheme.Green, 0.35f),
            false,
            1.0f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(5.0f, 5.0f), panel.Size - new Vector2(10.0f, 10.0f)),
            StationHubUiTheme.DimBorder,
            false,
            1.0f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;

        string title = _shopTab
            ? StationHubUiTheme.FitSingleLine(font, "ПИТОМНИК СТАНЦИИ · ВИТРИНА ЗА КРЕДИТЫ", w - 250.0f, TitleFont)
            : StationHubUiTheme.FitSingleLine(font, "ПИТОМНИК · 1 АКТИВНЫЙ + 8 В ПИТОМНИКЕ", w - 250.0f, TitleFont);
        DrawString(font, new Vector2(x + 14.0f, y + 22.0f), title, HorizontalAlignment.Left, w - 250.0f, TitleFont, StationHubUiTheme.Green);
        string counter = _shopTab
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{PetShopModel.CreditsLabel(_shop?.Credits ?? 0.0)} · предложений {_shop?.Offers.Count ?? 0}")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"питомцев {_model.Count}/{PetNurseryModel.MaxRosterCount} · активный: {ActiveName()}");
        DrawString(
            font,
            new Vector2(x + w - 236.0f, y + 21.0f),
            StationHubUiTheme.FitSingleLine(font, counter, 224.0f, SmallFont),
            HorizontalAlignment.Right,
            224.0f,
            SmallFont,
            StationHubUiTheme.Cyan);
        DrawLine(new Vector2(x + 10.0f, y + 30.0f), new Vector2(x + w - 10.0f, y + 30.0f), StationHubUiTheme.DimBorder, 1.0f);

        DrawTabs(font);
        if (_shopTab)
        {
            DrawShopList(font);
            DrawShopCard(font);
        }
        else
        {
            DrawList(font);
            DrawCard(font);
        }

        string status = string.IsNullOrWhiteSpace(_status)
            ? (_shopTab
                ? "Стрелки — выбор питомца, Enter — купить. M — вкладка «питомник»."
                : "Выберите питомца слева и действие справа.")
            : _status;
        DrawString(
            font,
            new Vector2(x + 20.0f, y + 426.0f),
            StationHubUiTheme.FitSingleLine(font, status, w - 40.0f, BodyFont),
            HorizontalAlignment.Left,
            w - 40.0f,
            BodyFont,
            string.IsNullOrWhiteSpace(_status) ? StationHubUiTheme.TextDim : StationHubUiTheme.Orange);
        string footer = _shopTab
            ? "W/S питомец · Enter купить · M питомник · Y вкладка · Esc закрыть"
            : "W/S питомец · A/D действие · Enter выполнить · C вызов · V активный · M магазин · Esc закрыть";
        DrawString(
            font,
            new Vector2(x + 20.0f, y + 440.0f),
            StationHubUiTheme.FitSingleLine(font, footer, w - 40.0f, SmallFont),
            HorizontalAlignment.Left,
            w - 40.0f,
            SmallFont,
            StationHubUiTheme.TextDim);
        string bottom = _shopTab
            ? "Кредиты общие с верфью и буфетом · питомец покупается один раз"
            : IsSummonSlot
                ? "Действие: ВЫЗВАТЬ/УБРАТЬ · призвать или убрать активного питомца (C)"
                : "Действие: " + SelectedActionLabel + " · " + PetNaming.CommandLabel(SelectedAction);
        DrawString(
            font,
            new Vector2(x + 20.0f, y + 452.0f),
            StationHubUiTheme.FitSingleLine(font, bottom, w - 40.0f, SmallFont),
            HorizontalAlignment.Left,
            w - 40.0f,
            SmallFont,
            StationHubUiTheme.Cyan);
    }

    private void DrawTabs(Font font)
    {
        DrawChip(font, KennelTabChip, "ПИТОМНИК", !_shopTab, false, StationHubUiTheme.Green);
        DrawChip(font, ShopTabChip, "МАГАЗИН (M)", _shopTab, false, StationHubUiTheme.Cyan);
        string hint = _shop is null ? "магазин доступен только на станции" : "Y — вкладка";
        DrawString(
            font,
            new Vector2(ShopTabChip.Position.X + ShopTabChip.Size.X + 10.0f, TabRowTextY),
            StationHubUiTheme.FitSingleLine(font, hint, 300.0f, SmallFont),
            HorizontalAlignment.Left,
            300.0f,
            SmallFont,
            _shop is null ? StationHubUiTheme.Orange : StationHubUiTheme.TextDim);
    }

    private void DrawList(Font font)
    {
        var listRect = new Rect2(ListX, ListY, ListW, 356.0f);
        DrawRect(listRect, StationHubUiTheme.InsetBg);
        DrawRect(listRect, StationHubUiTheme.DimBorder, false, 1.0f);
        if (_model is null)
        {
            return;
        }

        if (_model.Count == 0)
        {
            DrawString(
                font,
                new Vector2(ListX + 10.0f, ListY + 24.0f),
                "Питомник пуст.",
                HorizontalAlignment.Left,
                ListW - 20.0f,
                BodyFont,
                StationHubUiTheme.TextDim);
            DrawString(
                font,
                new Vector2(ListX + 10.0f, ListY + 40.0f),
                "Первый питомец выдаётся на станции.",
                HorizontalAlignment.Left,
                ListW - 20.0f,
                SmallFont,
                StationHubUiTheme.TextDim);
            return;
        }

        IReadOnlyList<PetNurseryRow> rows = _model.Rows;
        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _scrollTop + row;
            if (index >= rows.Count)
            {
                break;
            }

            PetNurseryRow pet = rows[index];
            var rect = new Rect2(ListX + 3.0f, ListY + 4.0f + (row * RowH), ListW - 6.0f, RowH - 2.0f);
            bool selected = index == _model.SelectedIndex;
            if (selected)
            {
                DrawRect(rect, StationHubUiTheme.Highlight);
                DrawRect(new Rect2(rect.Position, new Vector2(3.0f, rect.Size.Y)), StationHubUiTheme.Green);
                DrawRect(rect, StationHubUiTheme.Green, false, 1.0f);
            }
            else if (pet.IsActive)
            {
                DrawRect(rect, StationHubUiTheme.WithAlpha(StationHubUiTheme.Green, 0.08f));
            }

            string marker = pet.IsActive ? "◆ " : string.Empty;
            string line1 = string.Create(
                CultureInfo.InvariantCulture,
                $"{marker}{pet.Name} · ур. {pet.Level}");
            string line2 = string.Create(
                CultureInfo.InvariantCulture,
                $"{pet.Title} · {PetNaming.RarityLabel(pet.Rarity)} · {PetNaming.ArchetypeLabel(pet.Archetype)}");
            DrawString(
                font,
                new Vector2(rect.Position.X + 8.0f, rect.Position.Y + 13.0f),
                StationHubUiTheme.FitSingleLine(font, line1, rect.Size.X - 12.0f, BodyFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12.0f,
                BodyFont,
                selected ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);
            DrawString(
                font,
                new Vector2(rect.Position.X + 8.0f, rect.Position.Y + 26.0f),
                StationHubUiTheme.FitSingleLine(font, line2, rect.Size.X - 12.0f, SmallFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12.0f,
                SmallFont,
                pet.CanEvolve ? StationHubUiTheme.Orange : StationHubUiTheme.Cyan);
        }

        if (_model.Count > VisibleRows)
        {
            string scroll = string.Create(
                CultureInfo.InvariantCulture,
                $"{_model.SelectedIndex + 1}/{_model.Count}");
            DrawString(
                font,
                new Vector2(ListX + ListW - 58.0f, ListY + 356.0f - 6.0f),
                scroll,
                HorizontalAlignment.Right,
                52.0f,
                SmallFont,
                StationHubUiTheme.TextDim);
        }
    }

    private void DrawCard(Font font)
    {
        var card = new Rect2(CardX, CardY, CardW, CardH);
        DrawRect(card, StationHubUiTheme.InsetBg);
        DrawRect(card, StationHubUiTheme.DimBorder, false, 1.0f);

        PetNurseryRow? pet = _model?.Selected;
        PetDefinition? definition = pet is null ? null : PetCatalog.Find(pet.DefinitionKey);
        if (pet is null || definition is null)
        {
            if (_portrait is null)
            {
                DrawString(
                    font,
                    new Vector2(CardX + 16.0f, CardY + 30.0f),
                    "Нет питомца для отображения.",
                    HorizontalAlignment.Left,
                    CardW - 32.0f,
                    BodyFont,
                    StationHubUiTheme.TextDim);
            }

            return;
        }

        Color accent = PetVisualFactoryColor(definition.Appearance.AccentHex);
        DrawRect(card, accent, false, 1.0f);

        var portrait = new Rect2(CardX + 10.0f, CardY + 10.0f, 96.0f, 96.0f);
        DrawPortrait(portrait);
        if (pet.IsActive)
        {
            DrawRect(new Rect2(portrait.Position.X, portrait.Position.Y, portrait.Size.X, 12.0f), StationHubUiTheme.WithAlpha(StationHubUiTheme.Green, 0.8f));
            DrawString(
                font,
                new Vector2(portrait.Position.X + 4.0f, portrait.Position.Y + 10.0f),
                "АКТИВЕН",
                HorizontalAlignment.Left,
                portrait.Size.X - 8.0f,
                SmallFont,
                new Color(0.01f, 0.05f, 0.03f));
        }

        float tx = CardX + 116.0f;
        float tw = CardW - 128.0f;
        DrawString(
            font,
            new Vector2(tx, CardY + 22.0f),
            StationHubUiTheme.FitSingleLine(font, pet.Name, tw, TitleFont),
            HorizontalAlignment.Left,
            tw,
            TitleFont,
            accent.Lerp(StationHubUiTheme.TextMain, 0.25f));
        string kindLine = string.Create(
            CultureInfo.InvariantCulture,
            $"{pet.Title} · {PetNaming.RarityLabel(pet.Rarity)}");
        DrawString(
            font,
            new Vector2(tx, CardY + 36.0f),
            StationHubUiTheme.FitSingleLine(font, kindLine, tw, BodyFont),
            HorizontalAlignment.Left,
            tw,
            BodyFont,
            StationHubUiTheme.Cyan);
        string roleLine = string.Create(
            CultureInfo.InvariantCulture,
            $"{PetNaming.ArchetypeLabel(pet.Archetype)} · {PetNaming.SizeLabel(pet.Size)} · {definition.Appearance.BodyKind}");
        DrawString(
            font,
            new Vector2(tx, CardY + 49.0f),
            StationHubUiTheme.FitSingleLine(font, roleLine, tw, SmallFont),
            HorizontalAlignment.Left,
            tw,
            SmallFont,
            StationHubUiTheme.TextDim);

        DrawString(font, new Vector2(tx, CardY + 62.0f), "УРОВЕНЬ", HorizontalAlignment.Left, tw, SmallFont, StationHubUiTheme.TextDim);
        DrawString(
            font,
            new Vector2(tx, CardY + 73.0f),
            StationHubUiTheme.FitSingleLine(font, PetNurseryModel.ExperienceLabel(pet), tw, SmallFont),
            HorizontalAlignment.Left,
            tw,
            SmallFont,
            StationHubUiTheme.TextMain);
        DrawBar(new Rect2(tx, CardY + 78.0f, tw, 5.0f), (float)PetNurseryModel.LevelProgress(pet), StationHubUiTheme.Green);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 122.0f), "СТАТЫ", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 135.0f),
            StationHubUiTheme.FitSingleLine(font, PetNurseryModel.StatsLabel(definition, pet.Level), CardW - 20.0f, BodyFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            BodyFont,
            StationHubUiTheme.Green);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 148.0f),
            StationHubUiTheme.FitSingleLine(font, PetNurseryModel.RangeLabel(definition), CardW - 20.0f, SmallFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            StationHubUiTheme.Cyan);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 160.0f),
            StationHubUiTheme.FitSingleLine(font, "Черты: " + PetNurseryModel.TraitsLabel(pet.Traits), CardW - 20.0f, SmallFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            StationHubUiTheme.TextMain);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 177.0f), "ОСОБАЯ СПОСОБНОСТЬ", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawMultilineString(
            font,
            new Vector2(CardX + 10.0f, CardY + 190.0f),
            PetNurseryModel.AbilityLabel(definition),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            2,
            definition.HasSpecial ? StationHubUiTheme.Orange : StationHubUiTheme.TextDim);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 216.0f),
            StationHubUiTheme.FitSingleLine(font, "Эволюция: " + PetNurseryModel.EvolutionLabel(definition, pet.Level), CardW - 20.0f, SmallFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            pet.CanEvolve ? StationHubUiTheme.Green : StationHubUiTheme.TextDim);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 233.0f), "ПОТРЕБНОСТИ", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawNeed(font, CardY + 244.0f, "настроение", pet.Mood, StationHubUiTheme.Cyan);
        DrawNeed(font, CardY + 258.0f, "голод", pet.Hunger, StationHubUiTheme.Orange);
        DrawNeed(font, CardY + 272.0f, "усталость", pet.Fatigue, StationHubUiTheme.Yellow);
        DrawNeed(font, CardY + 286.0f, "привязанность", pet.Affection, StationHubUiTheme.Green);

        DrawChip(
            font,
            ActivateChip,
            pet.IsActive ? "АКТИВЕН · СЛЕДУЕТ" : "СДЕЛАТЬ АКТИВНЫМ (V)",
            pet.IsActive,
            false,
            StationHubUiTheme.Green);

        for (int i = 0; i < Actions.Length; i++)
        {
            Rect2 rect = ActionRect(i);
            bool selected = i == _actionIndex;
            bool disabled = !pet.IsActive && (Actions[i] is PetCommand.Attack or PetCommand.Special);
            DrawChip(
                font,
                rect,
                ActionLabels[i] + (disabled ? "!" : string.Empty),
                selected,
                false,
                disabled ? StationHubUiTheme.Red : selected ? StationHubUiTheme.Green : StationHubUiTheme.Cyan);
        }

        DrawChip(
            font,
            SummonChip,
            IsSummonSlot ? "ВЫЗВАТЬ/УБРАТЬ (C) ◂" : "ВЫЗВАТЬ/УБРАТЬ (C)",
            IsSummonSlot,
            false,
            StationHubUiTheme.Yellow);
    }

    private void DrawShopList(Font font)
    {
        var listRect = new Rect2(ListX, ListY, ListW, 356.0f);
        DrawRect(listRect, StationHubUiTheme.InsetBg);
        DrawRect(listRect, StationHubUiTheme.DimBorder, false, 1.0f);
        if (_shop is null)
        {
            DrawString(
                font,
                new Vector2(ListX + 10.0f, ListY + 24.0f),
                "Питомник станции закрыт.",
                HorizontalAlignment.Left,
                ListW - 20.0f,
                BodyFont,
                StationHubUiTheme.TextDim);
            DrawString(
                font,
                new Vector2(ListX + 10.0f, ListY + 40.0f),
                "Витрина с питомцами есть в хабе станции.",
                HorizontalAlignment.Left,
                ListW - 20.0f,
                SmallFont,
                StationHubUiTheme.TextDim);
            return;
        }

        IReadOnlyList<PetShopOffer> offers = _shop.Offers;
        if (offers.Count == 0)
        {
            DrawString(
                font,
                new Vector2(ListX + 10.0f, ListY + 24.0f),
                "Прилавок пуст.",
                HorizontalAlignment.Left,
                ListW - 20.0f,
                BodyFont,
                StationHubUiTheme.TextDim);
            return;
        }

        for (int row = 0; row < offers.Count; row++)
        {
            PetShopOffer offer = offers[row];
            var rect = new Rect2(ListX + 3.0f, ListY + 4.0f + (row * ShopRowH), ListW - 6.0f, ShopRowH - 3.0f);
            bool selected = row == _shop.SelectedIndex;
            if (selected)
            {
                DrawRect(rect, StationHubUiTheme.Highlight);
                DrawRect(new Rect2(rect.Position, new Vector2(3.0f, rect.Size.Y)), StationHubUiTheme.Green);
                DrawRect(rect, StationHubUiTheme.Green, false, 1.0f);
            }

            Color accent = PetVisualFactoryColor(
                PetCatalog.Find(offer.DefinitionKey)?.Appearance.AccentHex ?? string.Empty);
            string line1 = string.Create(
                CultureInfo.InvariantCulture,
                $"{offer.PetName} · {PetShopModel.PriceLabel(offer)}");
            string line2 = string.Create(
                CultureInfo.InvariantCulture,
                $"{offer.Title} · {PetNaming.RarityLabel(offer.Rarity)}");
            string? denial = _shop.DenialReason(offer);
            DrawString(
                font,
                new Vector2(rect.Position.X + 8.0f, rect.Position.Y + 15.0f),
                StationHubUiTheme.FitSingleLine(font, line1, rect.Size.X - 12.0f, BodyFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12.0f,
                BodyFont,
                selected ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);
            DrawString(
                font,
                new Vector2(rect.Position.X + 8.0f, rect.Position.Y + 31.0f),
                StationHubUiTheme.FitSingleLine(font, line2, rect.Size.X - 12.0f, SmallFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12.0f,
                SmallFont,
                accent.Lerp(StationHubUiTheme.Cyan, 0.5f));
            DrawString(
                font,
                new Vector2(rect.Position.X + 8.0f, rect.Position.Y + 47.0f),
                StationHubUiTheme.FitSingleLine(font, denial ?? "можно купить", rect.Size.X - 12.0f, SmallFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12.0f,
                SmallFont,
                denial is null ? StationHubUiTheme.TextMain : StationHubUiTheme.Orange);
        }
    }

    private void DrawShopCard(Font font)
    {
        var card = new Rect2(CardX, CardY, CardW, CardH);
        DrawRect(card, StationHubUiTheme.InsetBg);
        DrawRect(card, StationHubUiTheme.DimBorder, false, 1.0f);
        if (_shop is null)
        {
            DrawString(
                font,
                new Vector2(CardX + 16.0f, CardY + 30.0f),
                "Магазин доступен в хабе станции.",
                HorizontalAlignment.Left,
                CardW - 32.0f,
                BodyFont,
                StationHubUiTheme.TextDim);
            return;
        }

        PetShopOffer? offer = _shop.Selected;
        PetDefinition? definition = offer is null ? null : PetCatalog.Find(offer.DefinitionKey);
        if (offer is null || definition is null)
        {
            DrawString(
                font,
                new Vector2(CardX + 16.0f, CardY + 30.0f),
                "Прилавок пуст.",
                HorizontalAlignment.Left,
                CardW - 32.0f,
                BodyFont,
                StationHubUiTheme.TextDim);
            return;
        }

        Color accent = PetVisualFactoryColor(definition.Appearance.AccentHex);
        DrawRect(card, accent, false, 1.0f);

        var portrait = new Rect2(CardX + 10.0f, CardY + 10.0f, 96.0f, 96.0f);
        DrawPortrait(portrait);

        float tx = CardX + 116.0f;
        float tw = CardW - 128.0f;
        DrawString(
            font,
            new Vector2(tx, CardY + 22.0f),
            StationHubUiTheme.FitSingleLine(font, offer.PetName, tw, TitleFont),
            HorizontalAlignment.Left,
            tw,
            TitleFont,
            accent.Lerp(StationHubUiTheme.TextMain, 0.25f));
        string kindLine = string.Create(
            CultureInfo.InvariantCulture,
            $"{offer.Title} · {PetNaming.RarityLabel(offer.Rarity)}");
        DrawString(
            font,
            new Vector2(tx, CardY + 36.0f),
            StationHubUiTheme.FitSingleLine(font, kindLine, tw, BodyFont),
            HorizontalAlignment.Left,
            tw,
            BodyFont,
            StationHubUiTheme.Cyan);
        string roleLine = string.Create(
            CultureInfo.InvariantCulture,
            $"{PetNaming.ArchetypeLabel(offer.Archetype)} · {PetNaming.SizeLabel(definition.Size)}");
        DrawString(
            font,
            new Vector2(tx, CardY + 49.0f),
            StationHubUiTheme.FitSingleLine(font, roleLine, tw, SmallFont),
            HorizontalAlignment.Left,
            tw,
            SmallFont,
            StationHubUiTheme.TextDim);
        string priceLine = string.Create(
            CultureInfo.InvariantCulture,
            $"ЦЕНА: {PetShopModel.PriceLabel(offer)} · {PetShopModel.CreditsLabel(_shop.Credits)}");
        DrawString(
            font,
            new Vector2(tx, CardY + 66.0f),
            StationHubUiTheme.FitSingleLine(font, priceLine, tw, BodyFont),
            HorizontalAlignment.Left,
            tw,
            BodyFont,
            StationHubUiTheme.Yellow);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 122.0f), "СТАТЫ НА УР. 1", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 135.0f),
            StationHubUiTheme.FitSingleLine(font, PetNurseryModel.StatsLabel(definition, 1), CardW - 20.0f, BodyFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            BodyFont,
            StationHubUiTheme.Green);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 148.0f),
            StationHubUiTheme.FitSingleLine(font, PetNurseryModel.RangeLabel(definition), CardW - 20.0f, SmallFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            StationHubUiTheme.Cyan);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 165.0f), "ОСОБАЯ СПОСОБНОСТЬ", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawMultilineString(
            font,
            new Vector2(CardX + 10.0f, CardY + 178.0f),
            PetNurseryModel.AbilityLabel(definition),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            2,
            definition.HasSpecial ? StationHubUiTheme.Orange : StationHubUiTheme.TextDim);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 210.0f), "ПРИЛАВОК", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawMultilineString(
            font,
            new Vector2(CardX + 10.0f, CardY + 223.0f),
            offer.FlavorText,
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            2,
            StationHubUiTheme.TextMain);

        string? denial = _shop.DenialReason(offer);
        string denialText = denial ?? "Питомец будет добавлен в коллекцию и ждать вызова.";
        DrawMultilineString(
            font,
            new Vector2(CardX + 10.0f, CardY + 250.0f),
            denialText,
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            2,
            denial is null ? StationHubUiTheme.TextDim : StationHubUiTheme.Orange);

        DrawChip(
            font,
            BuyChip,
            denial is null
                ? "КУПИТЬ · " + PetShopModel.PriceLabel(offer) + " (Enter)"
                : "НЕЛЬЗЯ · " + denial,
            denial is null,
            false,
            denial is null ? StationHubUiTheme.Green : StationHubUiTheme.Red);
    }

    private void DrawNeed(Font font, float y, string label, double value, Color color)
    {
        const float x = CardX + 10.0f;
        const float w = 88.0f;
        float v = (float)Math.Clamp(double.IsFinite(value) ? value : 0.0, 0.0, PetRules.MaxNeed);
        DrawString(
            font,
            new Vector2(x, y),
            PetNurseryModel.NeedLabel(label, v),
            HorizontalAlignment.Left,
            w,
            SmallFont,
            StationHubUiTheme.TextMain);
        DrawBar(new Rect2(x + w + 4.0f, y - 6.0f, 228.0f, 6.0f), v / (float)PetRules.MaxNeed, color);
    }

    private void DrawPortrait(Rect2 box)
    {
        DrawRect(box, new Color(0.015f, 0.025f, 0.045f, 1.0f));
        DrawRect(box, StationHubUiTheme.DimBorder, false, 1.0f);
        if (_portrait is null)
        {
            return;
        }

        PetVisualPlan plan = _portrait;
        float scale = Mathf.Min(box.Size.X, box.Size.Y) / Mathf.Max(0.2f, (float)(plan.HeightMeters * plan.Scale * 1.75));
        Vector2 center = new(box.Position.X + (box.Size.X * 0.5f), box.Position.Y + (box.Size.Y * 0.82f));
        var parts = new List<PetVisualPart>(plan.Parts);
        parts.Sort((left, right) => left.Z.CompareTo(right.Z));

        foreach (PetVisualPart part in parts)
        {
            Color color = PetVisualFactory.ToColor(part.ColorHex);
            float px = center.X + ((float)part.X * scale * (float)plan.Scale);
            float py = center.Y - ((float)part.Y * scale * (float)plan.Scale);
            float sw = Math.Max(1.0f, (float)part.SizeX * scale);
            float sh = Math.Max(1.0f, (float)part.SizeY * scale);
            var rect = new Rect2(px - (sw * 0.5f), py - (sh * 0.5f), sw, sh);
            switch (part.Shape)
            {
                case PetVisualShape.Sphere:
                    DrawCircle(new Vector2(px, py), Math.Max(sw, sh) * 0.5f, color);
                    if (part.Unshaded)
                    {
                        DrawCircle(new Vector2(px, py), Math.Max(sw, sh) * 0.18f, new Color(1.0f, 1.0f, 1.0f, 0.75f));
                    }

                    break;
                case PetVisualShape.Prism:
                    DrawColoredPolygon(
                        new[]
                        {
                            new Vector2(px, rect.Position.Y),
                            new Vector2(rect.Position.X + rect.Size.X, rect.Position.Y + rect.Size.Y),
                            new Vector2(rect.Position.X, rect.Position.Y + rect.Size.Y),
                        },
                        color);
                    break;
                default:
                    DrawRect(rect, color);
                    break;
            }
        }

        DrawRect(box, StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.35f), false, 1.0f);
    }

    private void DrawChip(
        Font font,
        Rect2 rect,
        string text,
        bool selected,
        bool highlight,
        Color accent)
    {
        DrawRect(rect, selected || highlight ? StationHubUiTheme.Highlight : StationHubUiTheme.ChoiceBg);
        DrawRect(rect, selected || highlight ? accent : StationHubUiTheme.DimBorder, false, selected ? 1.5f : 1.0f);
        DrawString(
            font,
            new Vector2(rect.Position.X + 6.0f, rect.Position.Y + 13.0f),
            StationHubUiTheme.FitSingleLine(font, text, rect.Size.X - 12.0f, SmallFont),
            HorizontalAlignment.Left,
            rect.Size.X - 12.0f,
            SmallFont,
            selected ? accent : StationHubUiTheme.TextMain);
    }

    private void DrawBar(Rect2 rect, float value, Color color)
    {
        DrawRect(rect, StationHubUiTheme.WithAlpha(StationHubUiTheme.DimBorder, 0.6f));
        DrawRect(
            new Rect2(rect.Position, new Vector2(Mathf.Round(rect.Size.X * Mathf.Clamp(value, 0.0f, 1.0f)), rect.Size.Y)),
            color);
    }

    private static Rect2 ActionRect(int index)
    {
        int safe = Math.Clamp(index, 0, PetNurseryLayout.ActionChipCount - 1);
        return ToRect2(PetNurseryLayout.ActionChip(safe));
    }

    private static Rect2 ToRect2(PetLayoutRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private string ActiveName()
    {
        if (_model is null)
        {
            return "—";
        }

        foreach (PetNurseryRow row in _model.Rows)
        {
            if (row.IsActive)
            {
                return row.Name;
            }
        }

        return "не выбран";
    }

    private void AfterSelectionChanged()
    {
        if (_model is null)
        {
            return;
        }

        _scrollTop = _model.EnsureVisible(_scrollTop, VisibleRows);
        _status = string.Empty;
        UpdatePortrait();
        QueueRedraw();
    }

    private void AfterShopSelectionChanged()
    {
        _status = string.Empty;
        UpdatePortrait();
        QueueRedraw();
    }

    private void UpdatePortrait()
    {
        if (_shopTab)
        {
            PetShopOffer? offer = _shop?.Selected;
            if (offer is null)
            {
                _portrait = null;
                _portraitSeed = 0UL;
                return;
            }

            if (_portraitSeed == offer.InstanceSeed && _portrait is not null)
            {
                return;
            }

            PetDefinition? shopDefinition = PetCatalog.Find(offer.DefinitionKey);
            _portrait = shopDefinition is null ? null : PetVisualPlan.For(shopDefinition, offer.InstanceSeed);
            _portraitSeed = offer.InstanceSeed;
            return;
        }

        PetNurseryRow? pet = _model?.Selected;
        if (pet is null)
        {
            _portrait = null;
            _portraitSeed = 0UL;
            return;
        }

        if (_portraitSeed == pet.InstanceSeed && _portrait is not null)
        {
            return;
        }

        PetDefinition? definition = PetCatalog.Find(pet.DefinitionKey);
        _portrait = definition is null ? null : PetVisualPlan.For(definition, pet.InstanceSeed);
        _portraitSeed = pet.InstanceSeed;
    }

    private void HandleClick(Vector2 local)
    {
        if (KennelTabChip.HasPoint(local))
        {
            ShowShopTab(false);
            return;
        }

        if (ShopTabChip.HasPoint(local))
        {
            ShowShopTab(true);
            return;
        }

        if (_shopTab)
        {
            HandleShopClick(local);
            return;
        }

        if (_model is null)
        {
            return;
        }

        if (ActivateChip.HasPoint(local))
        {
            RequestActivate();
            return;
        }

        if (SummonChip.HasPoint(local))
        {
            SelectAction(SummonSlotIndex);
            RequestSelectedAction();
            return;
        }

        for (int i = 0; i < Actions.Length; i++)
        {
            if (ActionRect(i).HasPoint(local))
            {
                _actionIndex = i;
                RequestSelectedAction();
                return;
            }
        }

        int row = HitTestRow(local);
        if (row >= 0 && row < _model.Count)
        {
            _model.Select(row);
            AfterSelectionChanged();
        }
    }

    private void HandleShopClick(Vector2 local)
    {
        if (_shop is null)
        {
            return;
        }

        if (BuyChip.HasPoint(local))
        {
            RequestSelectedAction();
            return;
        }

        int row = HitTestShopRow(local);
        if (row >= 0 && row < _shop.Offers.Count && _shop.Select(row))
        {
            AfterShopSelectionChanged();
        }
    }

    private int HitTestShopRow(Vector2 local)
    {
        if (_shop is null || local.X < ListX || local.X > ListX + ListW || local.Y < ListY + 4.0f)
        {
            return -1;
        }

        float relative = local.Y - ListY - 4.0f;
        int row = (int)(relative / ShopRowH);
        return row >= 0 && row < _shop.Offers.Count ? row : -1;
    }

    private int HitTestRow(Vector2 local)
    {
        if (_model is null || local.X < ListX || local.X > ListX + ListW || local.Y < ListY + 4.0f)
        {
            return -1;
        }

        float relative = local.Y - ListY - 4.0f;
        int row = (int)(relative / RowH);
        if (row < 0 || row >= VisibleRows)
        {
            return -1;
        }

        int index = _scrollTop + row;
        return index < _model.Count ? index : -1;
    }

    private Vector2 ToDesign(Vector2 viewport)
    {
        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            return viewport;
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return viewport;
        }

        Vector2 offset = new(
            (size.X - (640.0f * scale)) * 0.5f,
            (size.Y - (480.0f * scale)) * 0.5f);
        return (viewport - offset) / scale;
    }

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }

    private static Color PetVisualFactoryColor(string hex) => PetVisualFactory.ToColor(hex);
}