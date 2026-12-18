using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Bases;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.UI;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Автономная PS1-панель строительства базы (640×480): палитра модулей, сетка участка,
/// призрак футпринта с поворотом, стоимость/лимиты, проверка уклона и связей питания/кислорода.
/// </summary>
/// <remarks>
/// <para>
/// Панель — тонкое представление: она не мутирует <see cref="BaseState"/> и
/// <see cref="BasePlacementState"/>. Призрак считается чистым
/// <see cref="BasePlacementValidator.Evaluate"/>, а подтверждение поднимает
/// <see cref="BuildRequested"/>/<see cref="DemolishRequested"/>/<see cref="UpgradeRequested"/>.
/// Команду исполняет хост бесшовного мира и возвращает результат через <see cref="ReportResult"/>.
/// </para>
/// <para>
/// Управление: W/A/S/D или ↑/↓/←/→ — призрак по сетке; Q/E — тип модуля; 1–3 — тир;
/// R — поворот; Tab — режим (постройка/снос/апгрейд); Enter/Space — подтвердить; Esc — закрыть.
/// Мышь: клик по вкладке/палитре/клетке/кнопке, колесо — тир, ПКМ — закрыть. Геймпад:
/// D-pad/стик — сетка, A — подтвердить, B — закрыть, X — поворот, Y — режим, LB/RB — тир,
/// LT/RT — тип модуля.
/// </para>
/// </remarks>
public partial class BaseBuilderPanel : Control, IUiHandTarget
{
    /// <summary>Режим «постройка» (индекс вкладки).</summary>
    public const int BuildMode = 0;

    /// <summary>Режим «снос».</summary>
    public const int DemolishMode = 1;

    /// <summary>Режим «апгрейд».</summary>
    public const int UpgradeMode = 2;

    /// <summary>Число режимов панели.</summary>
    public const int ModeCount = 3;

    private const float ReferenceWidth = 640f;
    private const float ReferenceHeight = 480f;
    private const float PanelMarginX = 10f;
    private const float PanelMarginY = 8f;
    private const float InnerPadding = 10f;
    private const float HeaderBaseline = 30f;
    private const float SubBaseline = 48f;
    private const float HeaderDividerY = 58f;
    private const float TabsTop = 64f;
    private const float TabHeight = 20f;
    private const float TabGap = 4f;
    private const float ContentTop = 92f;
    private const float PaletteWidth = 190f;
    private const float PaletteRowHeight = 24f;
    private const float PaletteRowGap = 2f;
    private const float TierChipsTopOffset = 286f;
    private const float TierChipHeight = 20f;
    private const float GridPanelXOffset = 208f;
    private const float GridPanelWidth = 240f;
    private const float GridPanelHeight = 224f;
    private const float InfoPanelXOffset = 456f;
    private const float InfoPanelWidth = 160f;
    private const float ActionsTopOffset = 232f;
    private const float ActionHeight = 22f;
    private const float ActionGap = 4f;
    private const float CellGap = 2f;
    private const float MaxCellSize = 62f;
    private const float StatusFromBottom = 52f;
    private const float IssueLineStep = 13f;
    private const float FooterDividerFromBottom = 16f;
    private const float FooterBaselineFromBottom = 6f;
    private const float JoyStickThreshold = 0.55f;
    private const float JoyTriggerThreshold = 0.55f;
    private const float JoyNavCooldownSeconds = 0.22f;
    private const int MaxPaletteRows = 10;
    private const int MaxIssuesShown = 2;
    private const int TitleFont = 15;
    private const int HeadingFont = 10;
    private const int BodyFont = 9;
    private const int SmallFont = 8;
    private const int TabFont = 9;

    private static readonly string[] ModeTitles = { "ПОСТРОЙКА", "СНОС", "АПГРЕЙД" };

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.72f);
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color PanelInner = new(0.016f, 0.024f, 0.042f, 0.95f);
    private static readonly Color RowBg = new(0.025f, 0.035f, 0.055f, 0.92f);
    private static readonly Color CellBg = new(0.03f, 0.045f, 0.07f, 0.95f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f);
    private static readonly Color Cyan = new(0f, 0.9f, 0.9f);
    private static readonly Color TextMain = new(0.86f, 0.91f, 0.96f);
    private static readonly Color TextDim = new(0.5f, 0.6f, 0.75f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color Red = new(1f, 0.32f, 0.28f);
    private static readonly Color Highlight = new(0.1f, 0.2f, 0.11f, 0.94f);
    private static readonly Color DimBorder = new(0.22f, 0.38f, 0.26f, 0.85f);
    private static readonly Color ActiveTabText = new(0.04f, 0.08f, 0.03f, 1f);

    private static readonly Color[] TypeColors =
    {
        new(0.95f, 0.78f, 0.25f), // генератор
        new(0.55f, 0.72f, 0.95f), // склад
        new(0.85f, 0.55f, 0.95f), // фабрикатор
        new(0.95f, 0.55f, 0.35f), // ангар
        new(0.45f, 0.9f, 0.6f),   // жилой блок
        new(0.8f, 0.65f, 0.4f),   // буровая
        new(0.95f, 0.35f, 0.35f), // защита
        new(0.35f, 0.85f, 0.95f), // сенсор
        new(0.7f, 0.9f, 0.95f),   // медотсек
        new(0.4f, 0.85f, 0.35f),  // оранжерея
    };

    private BaseState? _base;
    private BasePlacementState? _placement;
    private BasePlacementPreview? _preview;
    private BasePlacementMode _mode;
    private BaseModuleType _selectedType = BaseModuleType.Generator;
    private int _tier = 1;
    private BaseRotation _rotation = BaseRotation.Deg0;
    private BaseGridCell _anchorCell;
    private bool _isOpen;
    private bool _usingGamepad;
    private string _status = string.Empty;
    private bool _statusIsNotice;
    private int _hoverTab = -1;
    private int _hoverPalette = -1;
    private int _hoverTier = -1;
    private int _hoverAction = -1;
    private BaseGridCell? _hoverCell;
    private float _joyCooldown;
    private ulong _openedFrame;

    /// <summary>Открыта ли панель логически.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Активный режим (<see cref="BuildMode"/>..<see cref="UpgradeMode"/>).</summary>
    public int ActiveMode => (int)_mode;

    /// <summary>Текущий режим.</summary>
    public BasePlacementMode Mode => _mode;

    /// <summary>Выбранный тип модуля в режиме постройки.</summary>
    public BaseModuleType SelectedType => _selectedType;

    /// <summary>Текущий тир 1..3.</summary>
    public int Tier => _tier;

    /// <summary>Текущий поворот призрака.</summary>
    public BaseRotation GhostRotation => _rotation;

    /// <summary>Текущий якорный слот (по координате призрака).</summary>
    public int AnchorSlot { get; private set; } = -1;

    /// <summary>Клетка призрака.</summary>
    public BaseGridCell AnchorCell => _anchorCell;

    /// <summary>Последний предпросмотр постройки (в других режимах — <see langword="null"/>).</summary>
    public BasePlacementPreview? Preview => _preview;

    /// <summary>Текущая строка статуса/подсказки.</summary>
    public string StatusText => _status;

    /// <summary>Панель закрыта (Esc, ПКМ, B/Back/Start или <see cref="Close"/>).</summary>
    public event Action? Closed;

    /// <summary>Игрок подтвердил постройку (кандидат с якорем, типом, тиром и поворотом).</summary>
    public event Action<BasePlacementCandidate>? BuildRequested;

    /// <summary>Игрок подтвердил снос модуля в слоте.</summary>
    public event Action<int>? DemolishRequested;

    /// <summary>Игрок подтвердил апгрейд модуля в слоте.</summary>
    public event Action<int>? UpgradeRequested;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>Привязывает базу и состояние размещения (панель только читает их).</summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="placement">Состояние редактора размещения.</param>
    public void Bind(BaseState? state, BasePlacementState? placement)
    {
        _base = state;
        _placement = placement;
        _anchorCell = new BaseGridCell(0, 0);
        _mode = BasePlacementMode.Build;
        _selectedType = BaseModuleType.Generator;
        _tier = 1;
        _rotation = BaseRotation.Deg0;
        _status = string.Empty;
        _statusIsNotice = false;
        ClampAnchor();
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Открывает панель и ставит призрак в начало сетки.</summary>
    public void Open()
    {
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        _hoverTab = -1;
        _hoverPalette = -1;
        _hoverTier = -1;
        _hoverAction = -1;
        _hoverCell = null;
        _joyCooldown = 0f;
        ClampAnchor();
        RefreshPreview();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает панель и поднимает <see cref="Closed"/> один раз.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _hoverTab = -1;
        _hoverPalette = -1;
        _hoverTier = -1;
        _hoverAction = -1;
        _hoverCell = null;
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>Переключает режим панели.</summary>
    /// <param name="mode">Режим.</param>
    public void SetMode(BasePlacementMode mode)
    {
        if (!Enum.IsDefined(typeof(BasePlacementMode), mode))
        {
            return;
        }

        _mode = mode;
        _status = string.Empty;
        _statusIsNotice = false;
        _hoverPalette = -1;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Циклически переключает режим.</summary>
    /// <param name="delta">Сдвиг (±1).</param>
    public void CycleMode(int delta)
    {
        if (delta == 0)
        {
            return;
        }

        int next = ((((int)_mode + delta) % ModeCount) + ModeCount) % ModeCount;
        SetMode((BasePlacementMode)next);
    }

    /// <summary>Задаёт тир 1..3 (клампится).</summary>
    /// <param name="tier">Тир.</param>
    public void SetTier(int tier)
    {
        int clamped = Math.Clamp(tier, BaseCatalog.MinTier, BaseCatalog.MaxTier);
        if (clamped == _tier)
        {
            return;
        }

        _tier = clamped;
        _status = string.Empty;
        _statusIsNotice = false;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Циклически меняет тир.</summary>
    /// <param name="delta">Сдвиг (±1).</param>
    public void CycleTier(int delta)
    {
        int count = BaseCatalog.MaxTier - BaseCatalog.MinTier + 1;
        int next = ((((_tier - BaseCatalog.MinTier) + delta) % count) + count) % count;
        SetTier(next + BaseCatalog.MinTier);
    }

    /// <summary>Выбирает тип модуля из каталога.</summary>
    /// <param name="type">Тип модуля.</param>
    public void SelectType(BaseModuleType type)
    {
        if (!Enum.IsDefined(typeof(BaseModuleType), type))
        {
            return;
        }

        _selectedType = type;
        _status = string.Empty;
        _statusIsNotice = false;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Циклически меняет выбранный тип модуля.</summary>
    /// <param name="delta">Сдвиг (±1).</param>
    public void CycleType(int delta)
    {
        if (delta == 0)
        {
            return;
        }

        IReadOnlyList<BaseModuleType> types = BaseCatalog.AllTypes;
        int index = 0;
        for (int i = 0; i < types.Count; i++)
        {
            if (types[i] == _selectedType)
            {
                index = i;
                break;
            }
        }

        int next = (((index + delta) % types.Count) + types.Count) % types.Count;
        SelectType(types[next]);
    }

    /// <summary>Поворачивает призрак на 90° по часовой стрелке.</summary>
    public void Rotate()
    {
        _rotation = BasePlacementRules.NextRotation(_rotation);
        _status = string.Empty;
        _statusIsNotice = false;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Перемещает призрак по сетке (с клампом по границам).</summary>
    /// <param name="deltaX">Сдвиг по X.</param>
    /// <param name="deltaY">Сдвиг по Y.</param>
    public void MoveAnchor(int deltaX, int deltaY)
    {
        if (_placement is null)
        {
            return;
        }

        int x = Math.Clamp(_anchorCell.X + deltaX, 0, Math.Max(0, _placement.Grid.Width - 1));
        int y = Math.Clamp(_anchorCell.Y + deltaY, 0, Math.Max(0, _placement.Grid.Height - 1));
        var next = new BaseGridCell(x, y);
        if (next == _anchorCell)
        {
            return;
        }

        _anchorCell = next;
        _status = string.Empty;
        _statusIsNotice = false;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Ставит призрак на конкретную клетку (клик по сетке).</summary>
    /// <param name="cell">Клетка.</param>
    public void SetAnchorCell(BaseGridCell cell)
    {
        if (_placement is null || !_placement.Grid.Contains(cell.X, cell.Y))
        {
            return;
        }

        if (cell == _anchorCell)
        {
            return;
        }

        _anchorCell = cell;
        _status = string.Empty;
        _statusIsNotice = false;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>
    /// Подтверждает операцию текущего режима: поднимает событие запроса, но не меняет базу.
    /// </summary>
    public void Confirm()
    {
        if (_placement is null || _base is null)
        {
            _status = "База не привязана: нечего строить.";
            _statusIsNotice = true;
            QueueRedraw();
            return;
        }

        switch (_mode)
        {
            case BasePlacementMode.Build:
                if (_preview is null || !_preview.CanBuild)
                {
                    _status = _preview?.Message ?? "Нет призрака для постройки.";
                    _statusIsNotice = true;
                    break;
                }

                BuildRequested?.Invoke(new BasePlacementCandidate(
                    _preview.AnchorSlot,
                    _selectedType,
                    _tier,
                    _rotation));
                _status = "Заявка на постройку отправлена.";
                _statusIsNotice = true;
                break;
            case BasePlacementMode.Demolish:
                if (_base.GetModule(AnchorSlot) is null)
                {
                    _status = BaseMessages.SlotEmpty(AnchorSlot);
                    _statusIsNotice = true;
                    break;
                }

                DemolishRequested?.Invoke(AnchorSlot);
                _status = "Заявка на снос отправлена.";
                _statusIsNotice = true;
                break;
            case BasePlacementMode.Upgrade:
                if (_base.GetModule(AnchorSlot) is null)
                {
                    _status = BaseMessages.SlotEmpty(AnchorSlot);
                    _statusIsNotice = true;
                    break;
                }

                UpgradeRequested?.Invoke(AnchorSlot);
                _status = "Заявка на апгрейд отправлена.";
                _statusIsNotice = true;
                break;
        }

        QueueRedraw();
    }

    /// <summary>Показывает результат выполнения команды хостом и обновляет призрак.</summary>
    /// <param name="result">Результат операции.</param>
    public void ReportResult(BasePlacementActionResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        _status = result.Success
            ? _mode switch
            {
                BasePlacementMode.Build => "Модуль поставлен в очередь строительства.",
                BasePlacementMode.Demolish => "Модуль снесён.",
                _ => "Апгрейд запущен.",
            }
            : result.Message;
        _statusIsNotice = result.Success;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Обрабатывает клавишу напрямую (как если бы её нажал игрок).</summary>
    /// <param name="key">Клавиша Godot.</param>
    /// <param name="shift">Зажат ли Shift.</param>
    public void HandleKey(Key key, bool shift = false)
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
            case Key.Tab:
                CycleMode(shift ? -1 : 1);
                return;
            case Key.Up:
            case Key.W:
                MoveAnchor(0, -1);
                return;
            case Key.Down:
            case Key.S:
                MoveAnchor(0, 1);
                return;
            case Key.Left:
            case Key.A:
                MoveAnchor(-1, 0);
                return;
            case Key.Right:
            case Key.D:
                MoveAnchor(1, 0);
                return;
            case Key.Q:
                CycleType(-1);
                return;
            case Key.E:
                CycleType(1);
                return;
            case Key.Key1:
                SetTier(1);
                return;
            case Key.Key2:
                SetTier(2);
                return;
            case Key.Key3:
                SetTier(3);
                return;
            case Key.R:
                Rotate();
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                Confirm();
                return;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_joyCooldown > 0f)
        {
            _joyCooldown = Math.Max(0f, _joyCooldown - (float)delta);
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || !Visible)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            ConsumeInput();
            return;
        }

        bool handled = false;
        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
                _usingGamepad = false;
                HandleKey(ResolveKey(key), key.ShiftPressed);
                handled = true;
                break;
            case InputEventMouseMotion motion:
                HandlePointer(PointerGestureTracker.ToLocal(this, motion.Position));
                handled = true;
                break;
            case InputEventMouseButton button:
                HandleMouseButton(button);
                handled = true;
                break;
            case InputEventJoypadButton joy when joy.Pressed:
                _usingGamepad = true;
                HandleJoyButton(joy.ButtonIndex);
                handled = true;
                break;
            case InputEventJoypadMotion motion:
                if (HandleJoyMotion(motion))
                {
                    handled = true;
                }

                break;
        }

        if (handled)
        {
            ConsumeInput();
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible)
        {
            return false;
        }

        Rect2 panel = GetPanelRect();
        if (!panel.Grow(2f).HasPoint(localPosition))
        {
            return false;
        }

        for (int i = 0; i < ModeCount; i++)
        {
            if (GetTabRect(panel, i).Grow(2f).HasPoint(localPosition))
            {
                return true;
            }
        }

        return HitTestPalette(localPosition) >= 0
            || HitTestTier(localPosition) >= 0
            || HitTestCell(localPosition) is not null
            || HitTestAction(localPosition) >= 0;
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

        Vector2 size = CurrentSize();
        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        Rect2 panel = GetPanelRect();
        DrawRect(panel, PanelBg);
        DrawRect(panel, Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(4f, 4f), panel.Size - new Vector2(8f, 8f)),
            DimBorder,
            false,
            1f);

        DrawHeader(font, panel);
        DrawTabs(font, panel);
        DrawPalette(font, panel);
        DrawTierChips(font, panel);
        DrawGridPanel(font, panel);
        DrawInfoPanel(font, panel);
        DrawActions(font, panel);
        DrawStatusAndFooter(font, panel);
    }

    private void DrawHeader(Font font, Rect2 panel)
    {
        float x = panel.Position.X + InnerPadding;
        float y = panel.Position.Y;
        float width = panel.Size.X - (InnerPadding * 2f);
        DrawString(
            font,
            new Vector2(x, y + HeaderBaseline),
            "СТРОИТЕЛЬСТВО БАЗЫ",
            HorizontalAlignment.Left,
            -1f,
            TitleFont,
            Green);

        if (_base is null || _placement is null)
        {
            DrawString(
                font,
                new Vector2(x, y + HeaderBaseline),
                "БАЗА НЕ ПРИВЯЗАНА",
                HorizontalAlignment.Right,
                width,
                HeadingFont,
                Red);
            return;
        }

        string meta = string.Create(
            CultureInfo.InvariantCulture,
            $"{SiteClassTitle(_base.Site.SiteClass)} · {BaseMessages.SiteKindName(_base.Site.Kind)} · сетка {_placement.Grid.Width}×{_placement.Grid.Height}");
        DrawString(
            font,
            new Vector2(x, y + HeaderBaseline),
            RunUiFormat.FitSingleLine(font, meta, width * 0.52f, HeadingFont),
            HorizontalAlignment.Right,
            width,
            HeadingFont,
            Cyan);

        string sub = string.Create(
            CultureInfo.InvariantCulture,
            $"{_base.Name} · модулей {OperationalCount()}/{_base.Site.SlotCount} · призрак {BasePlacementRules.RotationTitle(_rotation)} · слот {AnchorSlot}");
        DrawString(
            font,
            new Vector2(x, y + SubBaseline),
            RunUiFormat.FitSingleLine(font, sub, width, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            TextDim);

        DrawLine(
            new Vector2(panel.Position.X + 12f, y + HeaderDividerY),
            new Vector2(panel.Position.X + panel.Size.X - 12f, y + HeaderDividerY),
            DimBorder,
            1f);
    }

    private void DrawTabs(Font font, Rect2 panel)
    {
        for (int i = 0; i < ModeCount; i++)
        {
            Rect2 rect = GetTabRect(panel, i);
            bool active = i == (int)_mode;
            bool hovered = i == _hoverTab;
            DrawRect(rect, active ? Green : RowBg);
            DrawRect(rect, active ? Green : hovered ? Cyan : DimBorder, false, 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X + 2f, rect.Position.Y + 14f),
                ModeTitles[i],
                HorizontalAlignment.Center,
                rect.Size.X - 4f,
                TabFont,
                active ? ActiveTabText : hovered ? Cyan : TextDim);
        }
    }

    private void DrawPalette(Font font, Rect2 panel)
    {
        float x = panel.Position.X + InnerPadding;
        float y = panel.Position.Y + ContentTop;
        DrawString(
            font,
            new Vector2(x, y - 4f),
            _mode == BasePlacementMode.Build ? "МОДУЛИ" : "МОДУЛИ НА БАЗЕ",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            Cyan);

        int rows = PaletteRowCount();
        for (int i = 0; i < rows && i < MaxPaletteRows; i++)
        {
            Rect2 rect = GetPaletteRect(panel, i);
            bool selected = IsPaletteRowSelected(i);
            bool hovered = i == _hoverPalette;
            bool available = IsPaletteRowAvailable(i);
            DrawRect(rect, selected ? Highlight : RowBg);
            DrawRect(
                rect,
                selected ? Green : hovered ? Cyan : DimBorder,
                false,
                selected ? 2f : 1f);

            Color textColor = !available ? TextDim : selected ? Green : TextMain;
            DrawString(
                font,
                new Vector2(rect.Position.X + 5f, rect.Position.Y + 16f),
                RunUiFormat.FitSingleLine(font, PaletteLabel(i), rect.Size.X - 10f, BodyFont),
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                textColor);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 16f),
                FitRight(font, PaletteRightLabel(i), rect.Size.X - 6f, SmallFont),
                HorizontalAlignment.Right,
                rect.Size.X - 6f,
                SmallFont,
                available ? Cyan : Red);
        }

        if (rows == 0)
        {
            DrawString(
                font,
                new Vector2(x, y + 20f),
                _mode == BasePlacementMode.Build ? "Каталог пуст." : "На базе нет модулей.",
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                TextDim);
        }
    }

    private void DrawTierChips(Font font, Rect2 panel)
    {
        float x = panel.Position.X + InnerPadding;
        float y = panel.Position.Y + ContentTop + TierChipsTopOffset;
        DrawString(
            font,
            new Vector2(x, y - 4f),
            "ТИР МОДУЛЯ",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            Cyan);
        for (int i = 0; i < 3; i++)
        {
            Rect2 rect = GetTierRect(panel, i);
            bool active = _tier == i + 1;
            bool hovered = i == _hoverTier;
            DrawRect(rect, active ? Green : RowBg);
            DrawRect(rect, active ? Green : hovered ? Cyan : DimBorder, false, 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 14f),
                "Mk-" + RomanTier(i + 1),
                HorizontalAlignment.Center,
                rect.Size.X,
                BodyFont,
                active ? ActiveTabText : hovered ? Cyan : TextMain);
        }
    }

    private void DrawGridPanel(Font font, Rect2 panel)
    {
        Rect2 rect = GetGridPanelRect(panel);
        DrawRect(rect, PanelInner);
        DrawRect(rect, DimBorder, false, 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X + 8f, rect.Position.Y + 14f),
            "УЧАСТОК",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            Cyan);

        if (_placement is null || _base is null)
        {
            DrawString(
                font,
                new Vector2(rect.Position.X + 8f, rect.Position.Y + 36f),
                "Привяжите базу, чтобы увидеть сетку.",
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                TextDim);
            return;
        }

        bool surface = _base.Site.Kind == BaseSiteKind.Planetary || _base.Site.Kind == BaseSiteKind.Asteroid;
        DrawString(
            font,
            new Vector2(rect.Position.X + rect.Size.X - 8f, rect.Position.Y + 14f),
            surface ? "УКЛОН УЧТЁН" : "ПЛОСКАЯ ОПОРА",
            HorizontalAlignment.Right,
            HudTextFit.NoWrap,
            SmallFont,
            surface ? Yellow : TextDim);

        float cellSize = CellSize(_placement.Grid);

        BaseGridCell[] ghost = _mode == BasePlacementMode.Build && _preview is not null
            ? ToArray(_preview.Cells)
            : Array.Empty<BaseGridCell>();
        BaseGridCell[] selectedModuleCells = _mode != BasePlacementMode.Build
            ? _placement.GetCells(AnchorSlot)
            : Array.Empty<BaseGridCell>();

        for (int y = 0; y < _placement.Grid.Height; y++)
        {
            for (int x = 0; x < _placement.Grid.Width; x++)
            {
                Rect2 cell = GetCellRect(panel, new BaseGridCell(x, y));
                DrawRect(cell, CellBg);
                DrawRect(cell, DimBorder, false, 1f);
                DrawString(
                    font,
                    new Vector2(cell.Position.X + 3f, cell.Position.Y + 10f),
                    string.Create(CultureInfo.InvariantCulture, $"{x}:{y}"),
                    HorizontalAlignment.Left,
                    -1f,
                    SmallFont,
                    new Color(TextDim.R, TextDim.G, TextDim.B, 0.65f));
            }
        }

        for (int i = 0; i < _base.Site.Slots.Count; i++)
        {
            int slotIndex = _base.Site.Slots[i].Index;
            BaseModuleState? module = _base.GetModule(slotIndex);
            if (module is null)
            {
                continue;
            }

            BaseGridCell[] cells = _placement.GetCells(slotIndex);
            Color color = TypeColor(module.Type);
            for (int c = 0; c < cells.Length; c++)
            {
                Rect2 cell = GetCellRect(panel, cells[c]).Grow(-CellGap);
                DrawRect(cell, new Color(color.R, color.G, color.B, 0.32f));
                DrawRect(cell, color, false, 1.5f);
            }

            if (cells.Length > 0)
            {
                Vector2 center = CellCenter(panel, cells[0]);
                DrawString(
                    font,
                    new Vector2(center.X - cellSize / 2f, center.Y + 3f),
                    ShortType(module.Type),
                    HorizontalAlignment.Center,
                    cellSize,
                    SmallFont,
                    color);
            }
        }

        for (int i = 0; i < ghost.Length; i++)
        {
            Rect2 cell = GetCellRect(panel, ghost[i]).Grow(-CellGap);
            bool ok = _preview?.CanBuild == true;
            Color tint = ok ? Green : Red;
            DrawRect(cell, new Color(tint.R, tint.G, tint.B, 0.24f));
            DrawRect(cell, tint, false, 2f);
        }

        for (int i = 0; i < selectedModuleCells.Length; i++)
        {
            Rect2 cell = GetCellRect(panel, selectedModuleCells[i]).Grow(-CellGap);
            Color tint = _mode == BasePlacementMode.Demolish ? Red : Yellow;
            DrawRect(cell, new Color(tint.R, tint.G, tint.B, 0.2f));
            DrawRect(cell, tint, false, 2f);
        }

        if (_placement.Grid.TryGetSlot(_anchorCell.X, _anchorCell.Y, out BaseSlot? anchor) && anchor is not null)
        {
            Rect2 anchorRect = GetCellRect(panel, _anchorCell).Grow(-1f);
            DrawRect(anchorRect, Cyan, false, 1f);
        }

        if (_mode == BasePlacementMode.Build && _preview is not null)
        {
            DrawLinks(panel);
            if (_preview.Cells.Count > 0)
            {
                Vector2 center = CellCenter(panel, _preview.Cells[0]);
                DrawString(
                    font,
                    new Vector2(center.X - cellSize / 2f, center.Y + 3f),
                    BasePlacementRules.RotationTitle(_rotation),
                    HorizontalAlignment.Center,
                    cellSize,
                    SmallFont,
                    _preview.CanBuild ? Green : Red);
            }
        }
    }

    private void DrawLinks(Rect2 panel)
    {
        if (_preview is null || _placement is null || _preview.Cells.Count == 0)
        {
            return;
        }

        Vector2 ghostCenter = CellCenter(panel, _preview.Cells[0]);
        if (_preview.PowerSourceSlot >= 0)
        {
            BaseGridCell[] source = _placement.GetCells(_preview.PowerSourceSlot);
            if (source.Length > 0)
            {
                DrawLine(ghostCenter, CellCenter(panel, source[0]), Cyan, 1f);
            }
        }

        if (_preview.OxygenSourceSlot >= 0)
        {
            BaseGridCell[] source = _placement.GetCells(_preview.OxygenSourceSlot);
            if (source.Length > 0)
            {
                DrawLine(ghostCenter, CellCenter(panel, source[0]), Green, 1f);
            }
        }
    }

    private void DrawInfoPanel(Font font, Rect2 panel)
    {
        Rect2 rect = GetInfoPanelRect(panel);
        DrawRect(rect, PanelInner);
        DrawRect(rect, DimBorder, false, 1f);
        float x = rect.Position.X + 8f;
        float width = rect.Size.X - 16f;
        float y = rect.Position.Y + 14f;
        DrawString(font, new Vector2(x, y), "СВОДКА", HorizontalAlignment.Left, -1f, SmallFont, Cyan);

        if (_base is null || _placement is null)
        {
            DrawString(font, new Vector2(x, y + 18f), "Нет данных.", HorizontalAlignment.Left, -1f, BodyFont, TextDim);
            return;
        }

        y += 16f;
        if (_mode == BasePlacementMode.Build)
        {
            DrawBuildInfo(font, x, y, width);
            return;
        }

        BaseModuleState? module = _base.GetModule(AnchorSlot);
        if (module is null)
        {
            DrawString(font, new Vector2(x, y + 12f), "Слот пуст: выберите модуль.", HorizontalAlignment.Left, width, BodyFont, TextDim);
            return;
        }

        BaseModuleDefinition definition = module.Definition;
        DrawString(
            font,
            new Vector2(x, y + 2f),
            RunUiFormat.FitSingleLine(font, definition.Name, width, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            TypeColor(module.Type));
        y += 16f;
        string status = module.IsUnderConstruction
            ? "строится"
            : module.IsDestroyed
                ? "разрушен"
                : module.IsActive
                    ? "работает"
                    : "без питания";
        DrawString(font, new Vector2(x, y), "Состояние: " + status, HorizontalAlignment.Left, -1f, SmallFont, module.IsActive ? Green : Yellow);
        y += 14f;
        DrawString(
            font,
            new Vector2(x, y),
            string.Create(CultureInfo.InvariantCulture, $"Тир {module.Tier} · прочность {module.Durability:0}/{definition.MaxDurability}"),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            TextMain);
        y += 14f;
        DrawString(
            font,
            new Vector2(x, y),
            string.Create(CultureInfo.InvariantCulture, $"Футпринт {FootprintLabel(AnchorSlot)} · {BasePlacementRules.RotationTitle(_placement.GetEntry(AnchorSlot)?.Rotation ?? BaseRotation.Deg0)}"),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            TextDim);
        y += 16f;
        string hint = _mode == BasePlacementMode.Demolish
            ? "Enter: снести модуль без возврата."
            : "Enter: апгрейд до следующего тира.";
        DrawString(
            font,
            new Vector2(x, y + 10f),
            RunUiFormat.FitSingleLine(font, hint, width, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            TextDim);
    }

    private void DrawBuildInfo(Font font, float x, float y, float width)
    {
        if (_preview is null)
        {
            DrawString(font, new Vector2(x, y + 8f), "Нет предпросмотра.", HorizontalAlignment.Left, -1f, BodyFont, TextDim);
            return;
        }

        BasePlacementPreview preview = _preview;
        BaseModuleDefinition? definition = BaseCatalog.TryGet(preview.Type, preview.Tier, out BaseModuleDefinition? found)
            ? found
            : null;
        DrawString(
            font,
            new Vector2(x, y + 2f),
            RunUiFormat.FitSingleLine(font, definition?.Name ?? preview.Type.ToString(), width, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            TypeColor(preview.Type));

        y += 16f;
        DrawString(
            font,
            new Vector2(x, y),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Футпринт {FootprintLabel(preview.AnchorSlot)} · {BasePlacementRules.RotationTitle(preview.Rotation)}"),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            TextMain);

        y += 14f;
        bool surface = _base is not null && (_base.Site.Kind == BaseSiteKind.Planetary || _base.Site.Kind == BaseSiteKind.Asteroid);
        string slope = surface
            ? string.Create(CultureInfo.InvariantCulture, $"Уклон: {preview.MaxSlopeDegrees:0.0}° / {preview.SlopeLimitDegrees:0.0}°")
            : "Уклон: плоская опора";
        DrawString(
            font,
            new Vector2(x, y),
            RunUiFormat.FitSingleLine(font, slope, width, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            surface && preview.MaxSlopeDegrees > preview.SlopeLimitDegrees ? Red : TextDim);

        y += 14f;
        string power = preview.PowerLinked
            ? preview.PowerSourceSlot >= 0 ? "Питание: сеть #" + preview.PowerSourceSlot.ToString(CultureInfo.InvariantCulture) : "Питание: не требуется"
            : "Питание: НЕТ СВЯЗИ";
        DrawString(
            font,
            new Vector2(x, y),
            RunUiFormat.FitSingleLine(font, power, width, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            preview.PowerLinked ? Green : Red);

        y += 14f;
        string oxygen = !preview.RequiresOxygen
            ? "Кислород: не требуется"
            : preview.OxygenLinked
                ? "Кислород: сеть #" + preview.OxygenSourceSlot.ToString(CultureInfo.InvariantCulture)
                : "Кислород: НЕТ СВЯЗИ";
        DrawString(
            font,
            new Vector2(x, y),
            RunUiFormat.FitSingleLine(font, oxygen, width, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            preview.OxygenLinked ? Green : Red);

        y += 16f;
        DrawString(
            font,
            new Vector2(x, y),
            "СТОИМОСТЬ",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            Cyan);
        y += 13f;
        if (definition is not null)
        {
            for (int i = 0; i < definition.Cost.Count && i < 4; i++)
            {
                BaseResourceCost line = definition.Cost[i];
                int have = _base?.Stockpile.CountOf(line.ItemId) ?? 0;
                string name = ItemDefs.TryGet(line.ItemId, out ItemDef? item) && item is not null
                    ? item.Name
                    : line.ItemId.ToString(CultureInfo.InvariantCulture);
                string text = string.Create(CultureInfo.InvariantCulture, $"{name} ×{line.Count} ({have})");
                DrawString(
                    font,
                    new Vector2(x, y),
                    RunUiFormat.FitSingleLine(font, text, width, SmallFont),
                    HorizontalAlignment.Left,
                    -1f,
                    SmallFont,
                    have >= line.Count ? TextMain : Red);
                y += 12f;
            }
        }
    }

    private void DrawActions(Font font, Rect2 panel)
    {
        bool canConfirm = _mode == BasePlacementMode.Build
            ? _preview?.CanBuild == true
            : _base?.GetModule(AnchorSlot) is not null;
        for (int i = 0; i < 3; i++)
        {
            Rect2 rect = GetActionRect(panel, i);
            bool hovered = i == _hoverAction;
            Color border = i == 0
                ? canConfirm ? Green : Red
                : i == 1 ? TextDim : Cyan;
            DrawRect(rect, hovered ? Highlight : RowBg);
            DrawRect(rect, border, false, hovered ? 2f : 1f);
            string label = i switch
            {
                0 => canConfirm ? "ПОДТВЕРДИТЬ (Enter/A)" : "НЕЛЬЗЯ ПОДТВЕРДИТЬ",
                1 => "ОТМЕНА / ЗАКРЫТЬ (Esc/B)",
                _ => "ПОВОРОТ (R/X): " + BasePlacementRules.RotationTitle(_rotation),
            };
            DrawString(
                font,
                new Vector2(rect.Position.X + 4f, rect.Position.Y + 15f),
                RunUiFormat.FitSingleLine(font, label, rect.Size.X - 8f, BodyFont),
                HorizontalAlignment.Center,
                rect.Size.X - 8f,
                BodyFont,
                i == 0 ? (canConfirm ? Green : Red) : border);
        }
    }

    private void DrawStatusAndFooter(Font font, Rect2 panel)
    {
        float x = panel.Position.X + InnerPadding;
        float width = panel.Size.X - (InnerPadding * 2f);
        float statusBaseline = panel.Position.Y + panel.Size.Y - StatusFromBottom;
        string status = _status.Length > 0 ? _status : DefaultStatus();
        Color statusColor = _statusIsNotice
            ? Green
            : _preview is not null && !_preview.CanBuild
                ? Red
                : _preview?.HasWarnings == true
                    ? Yellow
                    : TextDim;
        DrawString(
            font,
            new Vector2(x, statusBaseline),
            RunUiFormat.FitSingleLine(font, status, width, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            statusColor);

        if (_mode == BasePlacementMode.Build && _preview is not null)
        {
            int shown = 0;
            for (int i = 0; i < _preview.Issues.Count && shown < MaxIssuesShown; i++)
            {
                BasePlacementIssue issue = _preview.Issues[i];
                if (issue.Blocking)
                {
                    continue;
                }

                DrawString(
                    font,
                    new Vector2(x, statusBaseline + IssueLineStep * (shown + 1)),
                    RunUiFormat.FitSingleLine(font, "! " + issue.Message, width, SmallFont),
                    HorizontalAlignment.Left,
                    -1f,
                    SmallFont,
                    Yellow);
                shown++;
            }
        }

        float dividerY = panel.Position.Y + panel.Size.Y - FooterDividerFromBottom;
        DrawLine(
            new Vector2(panel.Position.X + 12f, dividerY),
            new Vector2(panel.Position.X + panel.Size.X - 12f, dividerY),
            DimBorder,
            1f);
        DrawString(
            font,
            new Vector2(x, panel.Position.Y + panel.Size.Y - FooterBaselineFromBottom),
            RunUiFormat.FitSingleLine(font, BuildControlHint(), width, SmallFont),
            HorizontalAlignment.Center,
            width,
            SmallFont,
            TextDim);
    }

    private string BuildControlHint()
    {
        return _usingGamepad
            ? "D-pad/стик — сетка · A — подтвердить · X — поворот · Y — режим · LB/RB — тир · LT/RT — модуль · B — закрыть"
            : "W/A/S/D — сетка · Q/E — модуль · 1–3 — тир · R — поворот · Tab — режим · Enter — подтвердить · Esc — закрыть";
    }

    private string DefaultStatus()
    {
        if (_base is null || _placement is null)
        {
            return "Ожидание привязки базы (Phase 0 core).";
        }

        if (_mode == BasePlacementMode.Build)
        {
            if (_preview is null)
            {
                return "Выберите модуль и клетку.";
            }

            return _preview.CanBuild
                ? "Призрак зелёный: можно строить. Клик/Enter — подтвердить."
                : _preview.Message;
        }

        BaseModuleState? module = _base.GetModule(AnchorSlot);
        return module is null
            ? "Выберите занятую клетку с модулем."
            : _mode == BasePlacementMode.Demolish
                ? "Enter — снести «" + module.Definition.Name + "»."
                : "Enter — апгрейд «" + module.Definition.Name + "».";
    }

    private void RefreshPreview()
    {
        if (_mode != BasePlacementMode.Build || _base is null || _placement is null)
        {
            _preview = null;
            AnchorSlot = ResolveAnchorSlot();
            return;
        }

        AnchorSlot = ResolveAnchorSlot();
        BasePlacementPreview preview = BasePlacementSystem.Preview(
            _placement,
            new BasePlacementCandidate(AnchorSlot, _selectedType, _tier, _rotation));
        _preview = preview;
    }

    private int ResolveAnchorSlot()
    {
        if (_placement is null)
        {
            return -1;
        }

        return _placement.Grid.TryGetSlot(_anchorCell.X, _anchorCell.Y, out BaseSlot? slot) && slot is not null
            ? slot.Index
            : -1;
    }

    private void ClampAnchor()
    {
        if (_placement is null)
        {
            _anchorCell = new BaseGridCell(0, 0);
            AnchorSlot = -1;
            return;
        }

        _anchorCell = new BaseGridCell(
            Math.Clamp(_anchorCell.X, 0, Math.Max(0, _placement.Grid.Width - 1)),
            Math.Clamp(_anchorCell.Y, 0, Math.Max(0, _placement.Grid.Height - 1)));
        AnchorSlot = ResolveAnchorSlot();
    }

    private int PaletteRowCount()
    {
        if (_base is null || _placement is null)
        {
            return 0;
        }

        return _mode == BasePlacementMode.Build
            ? BaseCatalog.AllTypes.Count
            : PlacedSlots().Count;
    }

    private string PaletteLabel(int row)
    {
        if (_base is null || _placement is null)
        {
            return string.Empty;
        }

        if (_mode == BasePlacementMode.Build)
        {
            BaseBuildOption? option = BasePlacementCatalog.FindOption(_base, BaseCatalog.AllTypes[row], _tier);
            if (option is null)
            {
                return BaseCatalog.AllTypes[row].ToString();
            }

            string limit = option.AtLimit
                ? "лимит"
                : string.Create(CultureInfo.InvariantCulture, $"{option.ExistingCount}/{option.Definition.MaxPerBase}");
            return option.Definition.Name + " · " + limit;
        }

        int slot = PlacedSlots()[row];
        BaseModuleState? module = _base.GetModule(slot);
        return module is null
            ? "слот " + slot.ToString(CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{slot}: {ShortType(module.Type)} · T{module.Tier}");
    }

    private string PaletteRightLabel(int row)
    {
        if (_base is null)
        {
            return string.Empty;
        }

        if (_mode == BasePlacementMode.Build)
        {
            BaseBuildOption? option = BasePlacementCatalog.FindOption(_base, BaseCatalog.AllTypes[row], _tier);
            if (option is null)
            {
                return string.Empty;
            }

            return option.Available ? option.TotalCostUnits.ToString(CultureInfo.InvariantCulture) + " ед." : "—";
        }

        BaseModuleState? module = _base.GetModule(PlacedSlots()[row]);
        return module is null ? string.Empty : "T" + module.Tier.ToString(CultureInfo.InvariantCulture);
    }

    private bool IsPaletteRowSelected(int row)
    {
        if (_mode == BasePlacementMode.Build)
        {
            return BaseCatalog.AllTypes[row] == _selectedType;
        }

        return PlacedSlots()[row] == AnchorSlot;
    }

    private bool IsPaletteRowAvailable(int row)
    {
        if (_base is null)
        {
            return false;
        }

        if (_mode != BasePlacementMode.Build)
        {
            return true;
        }

        BaseBuildOption? option = BasePlacementCatalog.FindOption(_base, BaseCatalog.AllTypes[row], _tier);
        return option?.Available == true;
    }

    private List<int> PlacedSlots()
    {
        var result = new List<int>();
        if (_base is null)
        {
            return result;
        }

        for (int i = 0; i < _base.Site.Slots.Count; i++)
        {
            int slotIndex = _base.Site.Slots[i].Index;
            if (_base.GetModule(slotIndex) is not null)
            {
                result.Add(slotIndex);
            }
        }

        return result;
    }

    private int OperationalCount()
    {
        if (_base is null)
        {
            return 0;
        }

        int count = 0;
        for (int i = 0; i < _base.Site.Slots.Count; i++)
        {
            if (_base.GetModule(_base.Site.Slots[i].Index) is not null)
            {
                count++;
            }
        }

        return count;
    }

    private void HandlePointer(Vector2 local)
    {
        Rect2 panel = GetPanelRect();
        int tab = HitTestTab(panel, local);
        int palette = HitTestPalette(local);
        int tier = HitTestTier(local);
        int action = HitTestAction(local);
        BaseGridCell? cell = HitTestCell(local);
        bool changed = tab != _hoverTab
            || palette != _hoverPalette
            || tier != _hoverTier
            || action != _hoverAction
            || cell != _hoverCell;
        _hoverTab = tab;
        _hoverPalette = palette;
        _hoverTier = tier;
        _hoverAction = action;
        _hoverCell = cell;
        if (changed)
        {
            QueueRedraw();
        }
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (button.ButtonIndex == MouseButton.Right)
        {
            if (button.Pressed)
            {
                Close();
            }

            return;
        }

        if (button.ButtonIndex == MouseButton.WheelUp)
        {
            CycleTier(-1);
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelDown)
        {
            CycleTier(1);
            return;
        }

        if (!button.Pressed || button.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        Vector2 local = PointerGestureTracker.ToLocal(this, button.Position);
        Rect2 panel = GetPanelRect();
        int tab = HitTestTab(panel, local);
        if (tab >= 0)
        {
            SetMode((BasePlacementMode)tab);
            return;
        }

        int tier = HitTestTier(local);
        if (tier >= 0)
        {
            SetTier(tier + 1);
            return;
        }

        int palette = HitTestPalette(local);
        if (palette >= 0)
        {
            if (_mode == BasePlacementMode.Build)
            {
                SelectType(BaseCatalog.AllTypes[palette]);
            }
            else
            {
                List<int> slots = PlacedSlots();
                if (palette < slots.Count)
                {
                    SelectSlot(slots[palette]);
                }
            }

            return;
        }

        BaseGridCell? cell = HitTestCell(local);
        if (cell is not null)
        {
            SetAnchorCell(cell.Value);
            if (_mode != BasePlacementMode.Build)
            {
                SelectSlot(AnchorSlot);
            }

            return;
        }

        int action = HitTestAction(local);
        switch (action)
        {
            case 0:
                Confirm();
                break;
            case 1:
                Close();
                break;
            case 2:
                Rotate();
                break;
        }
    }

    private void SelectSlot(int slotIndex)
    {
        if (_placement is null || !_placement.Grid.TryGetSlot(slotIndex, out BaseSlot? slot) || slot is null)
        {
            return;
        }

        _anchorCell = new BaseGridCell(slot.GridX, slot.GridY);
        AnchorSlot = slotIndex;
        _status = string.Empty;
        _statusIsNotice = false;
        RefreshPreview();
        QueueRedraw();
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.DpadUp:
                MoveAnchor(0, -1);
                break;
            case JoyButton.DpadDown:
                MoveAnchor(0, 1);
                break;
            case JoyButton.DpadLeft:
                MoveAnchor(-1, 0);
                break;
            case JoyButton.DpadRight:
                MoveAnchor(1, 0);
                break;
            case JoyButton.A:
                Confirm();
                break;
            case JoyButton.B:
            case JoyButton.Back:
            case JoyButton.Start:
                Close();
                break;
            case JoyButton.X:
                Rotate();
                break;
            case JoyButton.Y:
                CycleMode(1);
                break;
            case JoyButton.LeftShoulder:
                CycleTier(-1);
                break;
            case JoyButton.RightShoulder:
                CycleTier(1);
                break;
            case JoyButton.LeftStick:
                CycleType(-1);
                break;
            case JoyButton.RightStick:
                CycleType(1);
                break;
        }
    }

    private bool HandleJoyMotion(InputEventJoypadMotion motion)
    {
        if (_joyCooldown > 0f)
        {
            return false;
        }

        if (motion.Axis == JoyAxis.LeftY && Math.Abs(motion.AxisValue) >= JoyStickThreshold)
        {
            _joyCooldown = JoyNavCooldownSeconds;
            MoveAnchor(0, motion.AxisValue > 0f ? 1 : -1);
            return true;
        }

        if (motion.Axis == JoyAxis.LeftX && Math.Abs(motion.AxisValue) >= JoyStickThreshold)
        {
            _joyCooldown = JoyNavCooldownSeconds;
            MoveAnchor(motion.AxisValue > 0f ? 1 : -1, 0);
            return true;
        }

        if (motion.Axis == JoyAxis.TriggerLeft && motion.AxisValue >= JoyTriggerThreshold)
        {
            _joyCooldown = JoyNavCooldownSeconds;
            CycleType(-1);
            return true;
        }

        if (motion.Axis == JoyAxis.TriggerRight && motion.AxisValue >= JoyTriggerThreshold)
        {
            _joyCooldown = JoyNavCooldownSeconds;
            CycleType(1);
            return true;
        }

        return false;
    }

    private Vector2 CurrentSize()
    {
        Vector2 size = Size;
        return size.X < 1f || size.Y < 1f ? new Vector2(ReferenceWidth, ReferenceHeight) : size;
    }

    private Rect2 GetPanelRect()
    {
        Vector2 size = CurrentSize();
        return new Rect2(
            PanelMarginX,
            PanelMarginY,
            size.X - (PanelMarginX * 2f),
            size.Y - (PanelMarginY * 2f));
    }

    private static Rect2 GetTabRect(Rect2 panel, int index)
    {
        float available = panel.Size.X - (InnerPadding * 2f) - (TabGap * (ModeCount - 1));
        float tabWidth = available / ModeCount;
        return new Rect2(
            panel.Position.X + InnerPadding + (index * (tabWidth + TabGap)),
            panel.Position.Y + TabsTop,
            tabWidth,
            TabHeight);
    }

    private static Rect2 GetPaletteRect(Rect2 panel, int index)
        => new(
            panel.Position.X + InnerPadding,
            panel.Position.Y + ContentTop + 8f + (index * (PaletteRowHeight + PaletteRowGap)),
            PaletteWidth,
            PaletteRowHeight);

    private static Rect2 GetTierRect(Rect2 panel, int index)
    {
        float width = (PaletteWidth - (2f * TabGap)) / 3f;
        return new Rect2(
            panel.Position.X + InnerPadding + (index * (width + TabGap)),
            panel.Position.Y + ContentTop + TierChipsTopOffset + 8f,
            width,
            TierChipHeight);
    }

    private static Rect2 GetGridPanelRect(Rect2 panel)
        => new(
            panel.Position.X + GridPanelXOffset,
            panel.Position.Y + ContentTop,
            GridPanelWidth,
            GridPanelHeight);

    private static Rect2 GetInfoPanelRect(Rect2 panel)
        => new(
            panel.Position.X + InfoPanelXOffset,
            panel.Position.Y + ContentTop,
            InfoPanelWidth,
            GridPanelHeight);

    private static Rect2 GetActionRect(Rect2 panel, int index)
        => new(
            panel.Position.X + GridPanelXOffset,
            panel.Position.Y + ContentTop + ActionsTopOffset + (index * (ActionHeight + ActionGap)),
            InfoPanelXOffset + InfoPanelWidth - GridPanelXOffset,
            ActionHeight);

    private static float CellSize(BasePlacementGrid grid)
    {
        float availableWidth = (GridPanelWidth - 16f) / Math.Max(1, grid.Width);
        float availableHeight = (GridPanelHeight - 46f) / Math.Max(1, grid.Height);
        return Math.Min(MaxCellSize, Math.Min(availableWidth, availableHeight));
    }

    private Rect2 GetCellRect(Rect2 panel, BaseGridCell cell)
    {
        if (_placement is null)
        {
            return new Rect2();
        }

        Rect2 rect = GetGridPanelRect(panel);
        float cellSize = CellSize(_placement.Grid);
        float gridWidth = cellSize * _placement.Grid.Width;
        float gridHeight = cellSize * _placement.Grid.Height;
        float originX = rect.Position.X + ((rect.Size.X - gridWidth) / 2f);
        float originY = rect.Position.Y + 26f + ((rect.Size.Y - 46f - gridHeight) / 2f);
        return new Rect2(
            originX + (cell.X * cellSize),
            originY + (cell.Y * cellSize),
            cellSize,
            cellSize);
    }

    private Vector2 CellCenter(Rect2 panel, BaseGridCell cell)
    {
        Rect2 rect = GetCellRect(panel, cell);
        return rect.Position + (rect.Size / 2f);
    }

    private int HitTestTab(Rect2 panel, Vector2 position)
    {
        for (int i = 0; i < ModeCount; i++)
        {
            if (GetTabRect(panel, i).Grow(1f).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private int HitTestPalette(Vector2 position)
    {
        if (_placement is null)
        {
            return -1;
        }

        Rect2 panel = GetPanelRect();
        int rows = PaletteRowCount();
        for (int i = 0; i < rows && i < MaxPaletteRows; i++)
        {
            if (GetPaletteRect(panel, i).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private int HitTestTier(Vector2 position)
    {
        Rect2 panel = GetPanelRect();
        for (int i = 0; i < 3; i++)
        {
            if (GetTierRect(panel, i).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private int HitTestAction(Vector2 position)
    {
        Rect2 panel = GetPanelRect();
        for (int i = 0; i < 3; i++)
        {
            if (GetActionRect(panel, i).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private BaseGridCell? HitTestCell(Vector2 position)
    {
        if (_placement is null)
        {
            return null;
        }

        Rect2 panel = GetPanelRect();
        for (int y = 0; y < _placement.Grid.Height; y++)
        {
            for (int x = 0; x < _placement.Grid.Width; x++)
            {
                var cell = new BaseGridCell(x, y);
                if (GetCellRect(panel, cell).HasPoint(position))
                {
                    return cell;
                }
            }
        }

        return null;
    }

    private static BaseGridCell[] ToArray(IReadOnlyList<BaseGridCell> cells)
    {
        if (cells.Count == 0)
        {
            return Array.Empty<BaseGridCell>();
        }

        var array = new BaseGridCell[cells.Count];
        for (int i = 0; i < cells.Count; i++)
        {
            array[i] = cells[i];
        }

        return array;
    }

    private string FootprintLabel(int slotIndex)
    {
        if (_placement is null)
        {
            return "—";
        }

        BaseFootprint footprint = _placement.GetFootprint(slotIndex);
        return string.Create(CultureInfo.InvariantCulture, $"{footprint.RotatedWidth}×{footprint.RotatedHeight}");
    }

    private static Color TypeColor(BaseModuleType type)
    {
        int index = (int)type;
        return index >= 0 && index < TypeColors.Length ? TypeColors[index] : TextMain;
    }

    private static string ShortType(BaseModuleType type) => type switch
    {
        BaseModuleType.Generator => "ГЕН",
        BaseModuleType.Storage => "СКЛ",
        BaseModuleType.Fabricator => "ФАБ",
        BaseModuleType.Hangar => "АНГ",
        BaseModuleType.Habitat => "ЖИЛ",
        BaseModuleType.Drill => "БУР",
        BaseModuleType.Defense => "ЗАЩ",
        BaseModuleType.Sensor => "СЕН",
        BaseModuleType.Medbay => "МЕД",
        BaseModuleType.Greenhouse => "ТЕП",
        _ => "?",
    };

    private static string SiteClassTitle(BaseSiteClass siteClass) => siteClass switch
    {
        BaseSiteClass.Outpost => "ФОРПОСТ",
        BaseSiteClass.Station => "СТАНЦИЯ",
        BaseSiteClass.Fortress => "ЦИТАДЕЛЬ",
        _ => "УЧАСТОК",
    };

    private static string RomanTier(int tier) => tier switch
    {
        1 => "I",
        2 => "II",
        3 => "III",
        _ => "?",
    };

    private static string FitRight(Font font, string text, float width, int fontSize)
        => RunUiFormat.FitSingleLine(font, text, width, fontSize);

    private static Key ResolveKey(InputEventKey keyEvent)
    {
        Key physical = keyEvent.PhysicalKeycode;
        return physical != Key.None ? physical : keyEvent.Keycode;
    }

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }
}