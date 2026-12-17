using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;
using DarkSpace.Gameplay;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная PS1-панель «Верфь · Гараж»: витрина процедурных кораблей, сборка своего корабля
/// из модулей каталога и гараж с покупкой, ремонтом, продажей и выбором активного корабля.
/// </summary>
/// <remarks>
/// <para>
/// Интерфейс рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/> в палитре
/// <see cref="PsxMenuTheme"/> на 640×480 без внешних ассетов. Слева — 3D-превью корабля
/// (<see cref="ShipyardPreviewScene"/>: собственный <see cref="SubViewport"/>, тёмный космос, подиум,
/// низкополигональная процедурная модель по сборке) и сводка ТТХ; справа — содержимое активной
/// вкладки «Купить» / «Собрать» / «Гараж».
/// </para>
/// <para>
/// Чистая логика (генерация витрины, цены, покупка/продажа/ремонт, сохранение) живёт в
/// <c>DarkSpace.Core.ShipMarket</c>; панель только вызывает её и показывает результат. В игре
/// счёт/гараж общие с сессией (<see cref="LedgerProvider"/>: кошелёк хаба или кредиты смены),
/// а сохранение делает игра в <c>SaveGame.Shipyard</c>. Без провайдера панель работает автономно
/// с JSON-файлом через <see cref="ShipMarketLedgerFileStore"/>.
/// </para>
/// <para>
/// Ввод: клавиатура (стрелки/WASD, Tab, Enter, Q/E, R, Delete, Esc), мышь (вкладки, строки,
/// перетаскивание и колесо над превью, кнопка «Закрыть», правый клик) и геймпад (D-pad, A/B/X/Y,
/// LB/RB, правый стик). Открытие/закрытие идёт через <see cref="UiPortalTransition"/>.
/// </para>
/// </remarks>
public partial class ShipyardPanel : Control, IUiHandTarget
{
    /// <summary>Вкладка панели верфи.</summary>
    public enum ShipyardTab
    {
        /// <summary>Витрина процедурных кораблей на продажу.</summary>
        Buy = 0,

        /// <summary>Сборка своего корабля из модулей каталога.</summary>
        Build = 1,

        /// <summary>Гараж: купленные и собранные корабли.</summary>
        Garage = 2,
    }

    private const float PanelMargin = 14f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 14f;
    private const float ContentTopOffset = 82f;
    private const float ContentBottomInset = 44f;
    private const float FooterLineFromBottom = 36f;
    private const float FooterLine1BaselineFromBottom = 21f;
    private const float FooterLine2BaselineFromBottom = 8f;
    private const float LeftDividerOffset = 284f;
    private const float ColumnGap = 8f;
    private const float TabTopOffset = 58f;
    private const float TabHeight = 18f;
    private const float TabWidth = 98f;
    private const float TabGap = 4f;
    private const float PreviewTopGap = 0f;
    private const float PreviewHeight = 162f;
    private const float PreviewBorderInset = 2f;
    private const float InfoTopOffset = 250f;
    private const float BuyRowHeight = 30f;
    private const float ActionRowHeight = 20f;
    private const float BuildRowHeight = 17f;
    private const float GarageRowHeight = 30f;
    private const float ScrollStepPx = 18f;
    private const float ScrollBarWidth = 2f;
    private const float ScrollBarInset = 3f;
    private const float ScrollBarMinThumb = 12f;
    private const float ValueZoneWidth = 150f;
    private const float InfoStatsLineHeight = 12f;
    private const float CloseButtonWidth = 84f;
    private const float CloseButtonHeight = 20f;
    private const float StatusFlashSeconds = 2.6f;
    private const float PendingSellSeconds = 3.0f;
    private const float ClickDragThresholdPx = 4f;
    private const float OrbitRadPerPixelX = 0.012f;
    private const float OrbitRadPerPixelY = 0.008f;
    private const float KeyOrbitSpeed = 1.9f;
    private const float StickDeadzone = 0.22f;
    private const float StickOrbitSpeed = 2.4f;
    private const float MaxProcessDeltaSeconds = 0.1f;

    private const int HeaderTitleFont = 18;
    private const int HeaderSubtitleFont = 10;
    private const int HeaderStatusFont = 10;
    private const int TabFont = 10;
    private const int RowTitleFont = 11;
    private const int RowSubFont = 9;
    private const int InfoTitleFont = 12;
    private const int InfoLineFont = 10;
    private const int StatsFont = 10;
    private const int HintsFont = 10;
    private const int ButtonFont = 10;
    private const int EmptyHintFont = 10;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color DividerColor = new(0f, 0.9f, 0.9f, 0.25f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color ErrorColor = new(1f, 0.42f, 0.36f);
    private static readonly Color Orange = new(1f, 0.62f, 0.26f);
    private static readonly Color SelectedRowBackground = new(0f, 0.9f, 0.9f, 0.2f);
    private static readonly Color HoverRowBackground = new(0f, 0.9f, 0.9f, 0.08f);
    private static readonly Color SelectedRowText = new(0.85f, 0.97f, 1f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);
    private static readonly Color ButtonHoverBackground = new(0.05f, 0.12f, 0.16f, 0.95f);
    private static readonly Color InsetBackground = new(0.02f, 0.028f, 0.05f, 0.92f);
    private static readonly Color PreviewBorder = new(0f, 0.9f, 0.9f, 0.35f);
    private static readonly Color CameraHintColor = new(0f, 0.9f, 0.9f, 0.72f);
    private static readonly Color DisabledText = new(0.38f, 0.44f, 0.52f);

    private readonly record struct RowLayout(int Index, float Top, float Height, bool Interactive);

    private readonly struct InfoModel
    {
        public InfoModel(
            string title,
            string meta,
            string price,
            Color priceColor,
            string note,
            ShipDerivedStats? stats,
            double condition,
            IReadOnlyList<ShipyardValidationIssue>? errors,
            IReadOnlyList<ShipyardValidationIssue>? warnings)
        {
            Title = title;
            Meta = meta;
            Price = price;
            PriceColor = priceColor;
            Note = note;
            Stats = stats;
            Condition = condition;
            Errors = errors ?? Array.Empty<ShipyardValidationIssue>();
            Warnings = warnings ?? Array.Empty<ShipyardValidationIssue>();
        }

        public string Title { get; }

        public string Meta { get; }

        public string Price { get; }

        public Color PriceColor { get; }

        public string Note { get; }

        public ShipDerivedStats? Stats { get; }

        public double Condition { get; }

        public IReadOnlyList<ShipyardValidationIssue> Errors { get; }

        public IReadOnlyList<ShipyardValidationIssue> Warnings { get; }
    }

    private readonly int[] _selection = new int[3];
    private readonly List<RowLayout> _rowLayouts = new();

    private ShipyardPreviewCamera _camera = ShipyardPreviewCamera.CreateDefault();
    private ShipyardPreviewScene? _preview;
    private ShipMarketLedgerFileStore? _store;
    private ShipMarketLedger _ledger = new();
    private ShipMarketCatalog _catalog;
    private ShipBuild _build = ShipMarketBuildHelper.CreateScratchBuild();
    private ShipBuild? _shownBuild;
    private bool _previewDirty = true;
    private bool _open;
    private bool _closeNotified;
    private ShipyardTab _tab = ShipyardTab.Buy;
    private ulong _worldSeed;
    private int _systemIndex;
    private string _stationName = string.Empty;
    private int _refreshIndex;
    private float _scrollPx;
    private float _maxScrollPx;
    private int _hoverRow = -1;
    private int _hoverTab = -1;
    private bool _hoverClose;
    private int _garageFocusShipIndex;
    private string? _pendingSellShipId;
    private float _pendingSellLeft;
    private float _time;
    private string _statusText = string.Empty;
    private Color _statusColor = PsxMenuTheme.Green;
    private float _statusLeft;
    private MouseButton _orbitButton = MouseButton.None;
    private Vector2 _orbitLastPointer;
    private float _orbitTravel;
    private bool _cameraLeftHeld;
    private bool _cameraRightHeld;
    private ulong _openedFrame;

    /// <summary>Создаёт панель верфи (логика счёта загружается при первом <see cref="Open"/>).</summary>
    public ShipyardPanel()
    {
        _catalog = ShipMarketCatalog.Empty(ShipMarketKey.Create(0UL, 0, 0UL, 0));
    }

    /// <summary>Событие: панель закрыта (портал отработал, можно вернуть управление хабу).</summary>
    public event Action? Closed;

    /// <summary>Открыта ли панель логически (сразу после <see cref="Open"/>).</summary>
    public bool IsOpen => _open;

    /// <summary>Активная вкладка.</summary>
    public ShipyardTab ActiveTab => _tab;

    /// <summary>Индекс выбранной строки в активной вкладке.</summary>
    public int SelectedIndex => _selection[(int)_tab];

    /// <summary>Текущий счёт верфи и гараж.</summary>
    public ShipMarketLedger Ledger => _ledger;

    /// <summary>Текущая витрина станции.</summary>
    public ShipMarketCatalog Catalog => _catalog;

    /// <summary>Номер обновления витрины (растёт при «Обновить витрину»).</summary>
    public int RefreshIndex => _refreshIndex;

    /// <summary>Черновая сборка вкладки «Собрать» (изменяется методами панели).</summary>
    public ShipBuild ScratchBuild => _build;

    /// <summary>Последнее статусное сообщение панели (подтверждение или причина отказа).</summary>
    public string StatusText => _statusText;

    /// <summary>Включены ли короткие процедурные UI-звуки через <see cref="AudioDirector.PlayUi"/>.</summary>
    public bool UiSoundsEnabled { get; set; } = true;

    /// <summary>Поставщик пути к JSON-файлу гаража; по умолчанию — <c>user://saves/shipyard-garage.json</c>.</summary>
    /// <remarks>
    /// Используется только автономным режимом панели (legacy-файл). В игре хаб задаёт
    /// <see cref="LedgerProvider"/> и панель работает с общим счётом/гаражом сессии.
    /// </remarks>
    public Func<string> FilePathProvider { get; set; } = () => ProjectSettings.GlobalizePath("user://saves/shipyard-garage.json");

    /// <summary>
    /// Поставщик общего счёта верфи (кошелёк игры и гараж сессии). Если задан, файловый стор
    /// не используется: панель читает и меняет живой счёт, а сохранение делает игра.
    /// </summary>
    public Func<ShipMarketLedger>? LedgerProvider { get; set; }

    /// <summary>
    /// Уведомление хосту об успешной операции (покупка, продажа, ремонт, сборка, витрина):
    /// удобно помечать прогресс изменённым или обновлять подписи хаба.
    /// </summary>
    public Action? LedgerChanged { get; set; }

    /// <summary>Построена ли 3D-сцена превью (создаётся лениво при первом открытии).</summary>
    public bool PreviewBuilt => _preview is not null;

    /// <summary>Текущий yaw орбитальной камеры превью, радианы.</summary>
    public float PreviewYaw => _camera.Yaw;

    /// <summary>Текущий наклон орбитальной камеры превью, радианы.</summary>
    public float PreviewPitch => _camera.Pitch;

    /// <summary>Текущая дистанция камеры превью.</summary>
    public float PreviewDistance => _camera.Distance;

    /// <summary>Включено ли авто-вращение превью.</summary>
    public bool PreviewAutoRotate => _camera.AutoRotate;

    /// <summary>Выбранное предложение витрины на вкладке «Купить» или <see langword="null"/>.</summary>
    public ShipOffer? SelectedOffer => GetSelectedOffer();

    /// <summary>Корабль гаража, на который сейчас нацелены просмотр и действия, или <see langword="null"/>.</summary>
    public PurchasedShip? GarageTargetShip => GetGarageTargetShip();

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _open;
        SetProcess(true);
        SetProcessInput(true);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        _preview?.SetActive(false);
    }

    /// <summary>
    /// Открывает панель для станции: подключает общий счёт/гараж игры (или legacy-файл), строит
    /// витрину по ключу станции и запускает портальный переход.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы станции.</param>
    /// <param name="stationName">Название станции.</param>
    public void Open(ulong worldSeed, int systemIndex, string stationName)
    {
        if (_open)
        {
            return;
        }

        EnsureLedger(reload: true);
        _worldSeed = worldSeed;
        _systemIndex = Math.Max(0, systemIndex);
        _stationName = string.IsNullOrWhiteSpace(stationName) ? "Станция" : stationName.Trim();
        _refreshIndex = 0;
        _catalog = ShipMarketGenerator.Generate(ShipMarketKey.ForStation(_worldSeed, _systemIndex, _stationName, _refreshIndex));
        _build = ShipMarketBuildHelper.CreateScratchBuild();
        _tab = ShipyardTab.Buy;
        Array.Clear(_selection);
        _scrollPx = 0f;
        _maxScrollPx = 0f;
        _hoverRow = -1;
        _hoverTab = -1;
        _hoverClose = false;
        _garageFocusShipIndex = 0;
        ClearPendingSell();
        _statusLeft = 0f;
        _camera.Reset();
        _orbitButton = MouseButton.None;
        _cameraLeftHeld = false;
        _cameraRightHeld = false;
        _open = true;
        _closeNotified = false;
        _openedFrame = Engine.GetProcessFrames();
        InvalidatePreview();
        EnsurePreview();
        UpdatePreviewBounds();
        SyncPreview();
        _preview?.UpdateCamera(_camera);
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            EnsurePreview();
            UpdatePreviewBounds();
            SyncPreview();
            _preview?.UpdateCamera(_camera);
            _preview?.SetActive(true);
            QueueRedraw();
        });
        PlayCue(UiCue.PanelOpen);
    }

    /// <summary>
    /// Закрывает панель с портальным переходом, сохраняет счёт/гараж и поднимает <see cref="Closed"/>.
    /// Повторный вызов — безопасный no-op.
    /// </summary>
    public void Close()
    {
        if (!_open)
        {
            if (Visible)
            {
                Visible = false;
                _preview?.SetActive(false);
                UiPortalTransition.ReleaseFocusInside(this);
            }

            return;
        }

        _open = false;
        _orbitButton = MouseButton.None;
        _cameraLeftHeld = false;
        _cameraRightHeld = false;
        ClearPendingSell();
        SaveNow();
        UiPortalTransition.ReleaseFocusInside(this);
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            _preview?.SetActive(false);
            UiPortalTransition.ReleaseFocusInside(this);
            QueueRedraw();
            NotifyClosed();
        });
    }

    /// <summary>Немедленно сохраняет счёт и гараж в файл (если стор настроен).</summary>
    /// <returns><see langword="true"/>, если запись удалась или стор не используется.</returns>
    public bool SaveNow()
    {
        // Общий счёт игры сохраняется её собственными слотами/автосейвами: здесь только уведомляем хост.
        LedgerChanged?.Invoke();
        if (_store is null)
        {
            return true;
        }

        _store.Replace(_ledger);
        return _store.SaveNow();
    }

    /// <summary>Переключает вкладку панели.</summary>
    /// <param name="tab">Целевая вкладка.</param>
    public void SetTab(ShipyardTab tab)
    {
        int next = Math.Clamp((int)tab, 0, 2);
        if (next == (int)_tab)
        {
            return;
        }

        _tab = (ShipyardTab)next;
        _scrollPx = 0f;
        _hoverRow = -1;
        ClearPendingSell();
        EnsureSelectionVisible();
        InvalidatePreview();
        QueueRedraw();
        PlayCue(UiCue.Click);
    }

    /// <summary>Перемещает выбор по строкам активной вкладки (с закольцовыванием) и прокручивает к строке.</summary>
    /// <param name="delta">Шаг выбора: −1 вверх, +1 вниз.</param>
    public void MoveSelection(int delta)
    {
        int count = RowCount(_tab);
        if (count <= 0 || delta == 0)
        {
            return;
        }

        int tab = (int)_tab;
        int next = ((_selection[tab] + delta) % count + count) % count;
        SetSelection(tab, next);
        PlayCue(UiCue.Hover, -6f);
    }

    /// <summary>Изменяет значение выбранной строки вкладки «Собрать» (влево/вправо, LB/RB).</summary>
    /// <param name="direction">Направление: −1 назад/меньше, +1 вперёд/больше.</param>
    /// <returns><see langword="true"/>, если значение изменилось.</returns>
    public bool AdjustValue(int direction)
    {
        if (direction == 0 || _tab != ShipyardTab.Build)
        {
            return false;
        }

        int sign = Math.Sign(direction);
        int row = _selection[(int)ShipyardTab.Build];
        ShipyardOperationResult? result = row switch
        {
            0 => ShipMarketBuildHelper.TryCycleHull(_build, sign),
            1 => ShipMarketBuildHelper.TryCycleCabin(_build, sign),
            2 => ShipMarketBuildHelper.TryCycleEngine(_build, sign),
            3 => ShipMarketBuildHelper.TryCycleWings(_build, sign),
            _ => AdjustBuildRowBelowCore(row, sign),
        };
        if (result is null)
        {
            return false;
        }

        if (!result.Accepted)
        {
            ShowStatus(result.Message, ErrorColor);
            PlayCue(UiCue.Denied, -4f);
            QueueRedraw();
            return false;
        }

        ShowStatus(result.Message, PsxMenuTheme.Green);
        InvalidatePreview();
        PlayCue(UiCue.Click, -4f);
        QueueRedraw();
        return true;
    }

    /// <summary>
    /// Действие Enter/Space/A для выбранной строки активной вкладки: купить/обновить витрину,
    /// изменить значение или принять сборку, выбрать/отремонтировать/продать корабль.
    /// </summary>
    /// <returns><see langword="true"/>, если действие выполнено успешно.</returns>
    public bool ActivateSelected()
    {
        bool accepted = _tab switch
        {
            ShipyardTab.Buy => ActivateBuyRow(_selection[(int)ShipyardTab.Buy]),
            ShipyardTab.Build => ActivateBuildRow(_selection[(int)ShipyardTab.Build]),
            _ => ActivateGarageRow(_selection[(int)ShipyardTab.Garage]),
        };
        QueueRedraw();
        return accepted;
    }

    /// <summary>Снимает навеску из выбранного слота вкладки «Собрать» (клавиша Delete/Backspace).</summary>
    /// <returns><see langword="true"/>, если модуль снят.</returns>
    public bool RemoveUtilityFromSelectedSlot()
    {
        if (_tab != ShipyardTab.Build)
        {
            return false;
        }

        int row = _selection[(int)ShipyardTab.Build];
        if (!IsUtilityRow(row, out int slot) || slot >= _build.UtilityCount)
        {
            return false;
        }

        ShipyardOperationResult result = ShipMarketBuildHelper.TryRemoveUtility(_build, slot);
        return ApplyBuildResult(result);
    }

    /// <summary>Обновляет витрину станции (платно): новый номер обновления даёт новый детерминированный набор.</summary>
    /// <returns><see langword="true"/>, если витрина обновлена.</returns>
    public bool RefreshOffers()
    {
        ShipMarketResult fee = _ledger.TryPayRefreshFee();
        if (!fee.Accepted)
        {
            ShowStatus(fee.Message, ErrorColor);
            PlayCue(UiCue.Denied, -4f);
            QueueRedraw();
            return false;
        }

        _refreshIndex++;
        _catalog = ShipMarketGenerator.Generate(ShipMarketKey.ForStation(_worldSeed, _systemIndex, _stationName, _refreshIndex));
        _selection[(int)ShipyardTab.Buy] = 0;
        _scrollPx = 0f;
        ClearPendingSell();
        SaveNow();
        ShowStatus($"Витрина обновлена (сбор за подбор {FormatCredits(ShipMarketLedger.RefreshFeeCredits)}).", PsxMenuTheme.Green);
        InvalidatePreview();
        PlayCue(UiCue.Confirm, -4f);
        QueueRedraw();
        return true;
    }

    /// <summary>Вращает камеру превью (мышь/стик/клавиши): приращения yaw и наклона в радианах.</summary>
    /// <param name="deltaYaw">Приращение yaw.</param>
    /// <param name="deltaPitch">Приращение наклона.</param>
    public void PreviewOrbitBy(float deltaYaw, float deltaPitch)
    {
        _camera.OrbitBy(deltaYaw, deltaPitch);
        QueueRedraw();
    }

    /// <summary>Приближает (положительные шаги) или отдаляет превью.</summary>
    /// <param name="steps">Число шагов зума.</param>
    public void PreviewZoomBy(float steps)
    {
        _camera.ZoomBy(steps);
        QueueRedraw();
    }

    /// <summary>Переключает авто-вращение превью.</summary>
    /// <returns>Новое состояние авто-вращения.</returns>
    public bool TogglePreviewAutoRotate()
    {
        _camera.AutoRotate = !_camera.AutoRotate;
        QueueRedraw();
        return _camera.AutoRotate;
    }

    /// <summary>Возвращает камеру превью к ракурсу 3/4 спереди.</summary>
    public void PreviewResetCamera()
    {
        _camera.Reset();
        QueueRedraw();
    }

    /// <summary>Прокручивает правый список на заданное число шагов (отрицательное — вверх).</summary>
    /// <param name="steps">Число шагов прокрутки.</param>
    public void ScrollBy(int steps)
    {
        if (steps == 0)
        {
            return;
        }

        float next = Math.Clamp(_scrollPx + (steps * ScrollStepPx), 0f, _maxScrollPx);
        if (MathF.Abs(next - _scrollPx) < 0.01f)
        {
            return;
        }

        _scrollPx = next;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (_statusLeft > 0f)
        {
            _statusLeft = MathF.Max(0f, _statusLeft - (float)delta);
        }

        if (_pendingSellShipId is not null)
        {
            _pendingSellLeft -= (float)delta;
            if (_pendingSellLeft <= 0f)
            {
                ClearPendingSell();
            }
        }

        if (_open && Visible)
        {
            float dt = (float)Math.Clamp(double.IsFinite(delta) ? delta : 0.0, 0.0, MaxProcessDeltaSeconds);
            UpdateCameraInput(dt);
            UpdatePreviewBounds();
            SyncPreview();
            _preview?.SetActive(true);
            _preview?.UpdateCamera(_camera);
            QueueRedraw();
        }
        else
        {
            _preview?.SetActive(false);
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            return;
        }

        switch (@event)
        {
            case InputEventKey key:
                HandleKey(key);
                return;
            case InputEventJoypadButton button:
                if (button.Pressed)
                {
                    HandleJoyButton(button.ButtonIndex);
                }

                break;
            case InputEventMouseMotion motion:
                HandleMouseMotion(motion);
                return;
            case InputEventMouseButton mouse:
                HandleMouseButton(mouse);
                return;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, viewport), BackdropColor);
        Rect2 panel = GetPanelRect();
        if (panel.Size.X < 1f || panel.Size.Y < 1f)
        {
            return;
        }

        DrawRect(panel, PanelBackground);
        DrawRect(panel, PsxMenuTheme.Green, false, BorderWidth);
        DrawRect(
            new Rect2(
                panel.Position.X + InnerBorderInset,
                panel.Position.Y + InnerBorderInset,
                panel.Size.X - (InnerBorderInset * 2f),
                panel.Size.Y - (InnerBorderInset * 2f)),
            InnerBorderColor,
            false,
            1f);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawHeader(font, panel);
        DrawTabs(font, panel);

        float contentTop = panel.Position.Y + ContentTopOffset;
        float contentBottom = panel.Position.Y + panel.Size.Y - ContentBottomInset;
        float footerLineY = panel.Position.Y + panel.Size.Y - FooterLineFromBottom;
        DrawLine(
            new Vector2(panel.Position.X + HeaderPaddingX, footerLineY),
            new Vector2(panel.Position.X + panel.Size.X - HeaderPaddingX, footerLineY),
            FooterLineColor,
            1f);
        float left = panel.Position.X + HeaderPaddingX;
        float dividerX = panel.Position.X + LeftDividerOffset;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawLine(new Vector2(dividerX, contentTop), new Vector2(dividerX, contentBottom + 2f), DividerColor, 1f);

        DrawPreviewFrame(font, panel, left, contentTop);
        DrawInfoPane(font, left, panel.Position.Y + InfoTopOffset, dividerX - ColumnGap, contentBottom);
        DrawRows(font, contentTop, contentBottom, dividerX + ColumnGap, right);
        DrawFooter(font, panel);
    }

    // ------------------------------------------------------------------ Отрисовка

    private void DrawHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        Rect2 closeButton = GetCloseButtonRect(panel);

        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 28f),
            "ВЕРФЬ · ГАРАЖ",
            HorizontalAlignment.Left,
            -1f,
            HeaderTitleFont,
            PsxMenuTheme.Green);

        string credits = "СЧЁТ: " + FormatCredits(_ledger.Credits);
        DrawString(
            font,
            new Vector2(closeButton.Position.X - 190f, panel.Position.Y + 27f),
            RunUiFormat.FitSingleLine(font, credits, 184f, HeaderStatusFont + 1),
            HorizontalAlignment.Right,
            184f,
            HeaderStatusFont + 1,
            _ledger.Credits > 0.0 ? Yellow : ErrorColor);

        string subtitle = TabSubtitle(_tab);
        float subtitleWidth = MathF.Max(120f, (right - left) - 236f);
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 45f),
            RunUiFormat.FitSingleLine(font, subtitle, subtitleWidth, HeaderSubtitleFont),
            HorizontalAlignment.Left,
            subtitleWidth,
            HeaderSubtitleFont,
            PsxMenuTheme.TextDim);

        string rightNote = _statusLeft > 0f
            ? _statusText
            : string.Create(CultureInfo.InvariantCulture, $"ГАРАЖ {_ledger.Garage.Count} / {_ledger.Garage.Capacity} · {_stationName}");
        Color rightNoteColor = _statusLeft > 0f ? _statusColor : PsxMenuTheme.TextDim;
        DrawString(
            font,
            new Vector2(right - 226f, panel.Position.Y + 45f),
            RunUiFormat.FitSingleLine(font, rightNote, 222f, HeaderStatusFont),
            HorizontalAlignment.Right,
            222f,
            HeaderStatusFont,
            rightNoteColor);

        DrawLine(
            new Vector2(left, panel.Position.Y + 52f),
            new Vector2(right, panel.Position.Y + 52f),
            HeaderLineColor,
            1f);
        DrawButton(font, closeButton, "ЗАКРЫТЬ", PsxMenuTheme.Cyan, _hoverClose, false);
    }

    private static string TabSubtitle(ShipyardTab tab) => tab switch
    {
        ShipyardTab.Build => "Сборка из модулей каталога: корпус, кабина, двигатель, крылья, навеска, окраска",
        ShipyardTab.Garage => "Гараж: активный корабль, ремонт, продажа (зачёт 55 %) и доработка в редакторе",
        _ => "Витрина станции: 4–6 кораблей с сида станции · цена, состояние и редкость детерминированы",
    };

    private void DrawTabs(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float top = panel.Position.Y + TabTopOffset;
        string[] names = { "1 КУПИТЬ", "2 СОБРАТЬ", "3 ГАРАЖ" };
        for (int i = 0; i < 3; i++)
        {
            var rect = new Rect2(left + (i * (TabWidth + TabGap)), top, TabWidth, TabHeight);
            bool active = (int)_tab == i;
            bool hovered = _hoverTab == i;
            DrawRect(rect, active ? SelectedRowBackground : (hovered ? HoverRowBackground : ButtonBackground));
            DrawRect(rect, active ? PsxMenuTheme.Green : (hovered ? PsxMenuTheme.Cyan : PreviewBorder), false, 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 13f),
                names[i],
                HorizontalAlignment.Center,
                rect.Size.X,
                TabFont,
                active ? PsxMenuTheme.Green : (hovered ? SelectedRowText : PsxMenuTheme.TextMain));
        }
    }

    private void DrawPreviewFrame(Font font, Rect2 panel, float left, float top)
    {
        float width = LeftDividerOffset - HeaderPaddingX - ColumnGap;
        var frame = new Rect2(left, top + PreviewTopGap, width, PreviewHeight);
        DrawRect(frame, InsetBackground);
        DrawRect(frame, PreviewBorder, false, 1f);
        // Уголки рамки: тонкие акценты, чтобы превью читалось как экран верфи.
        DrawRect(new Rect2(frame.Position.X, frame.Position.Y, 10f, 1f), PsxMenuTheme.Green);
        DrawRect(new Rect2(frame.Position.X, frame.Position.Y, 1f, 10f), PsxMenuTheme.Green);
        DrawRect(new Rect2(frame.Position.X + frame.Size.X - 10f, frame.Position.Y + frame.Size.Y - 1f, 10f, 1f), PsxMenuTheme.Green);
        DrawRect(new Rect2(frame.Position.X + frame.Size.X - 1f, frame.Position.Y + frame.Size.Y - 10f, 1f, 10f), PsxMenuTheme.Green);
    }

    private void DrawInfoPane(Font font, float left, float contentTop, float right, float contentBottom)
    {
        InfoModel info = BuildInfo();
        float width = MathF.Max(60f, right - left - 8f);
        float y = contentTop;
        DrawString(font, new Vector2(left, y + 12f), RunUiFormat.FitSingleLine(font, info.Title, width, InfoTitleFont), HorizontalAlignment.Left, -1f, InfoTitleFont, SelectedRowText);
        DrawString(font, new Vector2(left, y + 26f), RunUiFormat.FitSingleLine(font, info.Meta, width, InfoLineFont), HorizontalAlignment.Left, -1f, InfoLineFont, PsxMenuTheme.TextDim);
        DrawString(font, new Vector2(left, y + 40f), RunUiFormat.FitSingleLine(font, info.Price, width, InfoLineFont), HorizontalAlignment.Left, -1f, InfoLineFont, info.PriceColor);
        if (info.Note.Length > 0)
        {
            DrawString(font, new Vector2(left, y + 51f), RunUiFormat.FitSingleLine(font, info.Note, width, RowSubFont + 1), HorizontalAlignment.Left, -1f, RowSubFont + 1, CameraHintColor);
        }

        float lineY = y + 57f;
        DrawLine(new Vector2(left, lineY), new Vector2(left + width, lineY), DividerColor, 1f);

        ShipDerivedStats? stats = info.Stats;
        float statsTop = y + 58f;
        if (stats is null)
        {
            bool noShip = info.Price.Length == 0;
            DrawString(
                font,
                new Vector2(left, statsTop + 20f),
                noShip ? "ТТХ: НЕТ КОРАБЛЯ" : "ТТХ НЕДОСТУПНЫ — ИСПРАВЬТЕ ОШИБКИ СБОРКИ",
                HorizontalAlignment.Left,
                -1f,
                StatsFont,
                noShip ? DisabledText : ErrorColor);
        }
        else
        {
            string[] labels = { "МАССА", "Δv", "ТЯГА", "ТРЮМ", "МАНЁВР", "ЦЕНА" };
            string[] values =
            {
                string.Create(CultureInfo.InvariantCulture, $"сухая {stats.DryMass:0.#} · m₀ {stats.LoadedMass:0.#}"),
                string.Create(CultureInfo.InvariantCulture, $"{stats.DeltaV:0.###} AU/с"),
                string.Create(CultureInfo.InvariantCulture, $"{stats.Thrust:0.##} · a₀ {stats.InitialAcceleration:0.####}"),
                string.Create(CultureInfo.InvariantCulture, $"{stats.CargoCapacity} ед."),
                string.Create(CultureInfo.InvariantCulture, $"{stats.MaxAngularRate:0.##} рад/с"),
                string.Create(CultureInfo.InvariantCulture, $"{FormatNumber(stats.TotalCost)} кр. · ремонт {FormatNumber(stats.RepairCostForCondition(info.Condition))}"),
            };
            for (int i = 0; i < labels.Length; i++)
            {
                float baseline = statsTop + 10f + (i * InfoStatsLineHeight);
                DrawString(font, new Vector2(left, baseline), labels[i], HorizontalAlignment.Left, -1f, StatsFont, CameraHintColor);
                DrawString(
                    font,
                    new Vector2(left + 58f, baseline),
                    RunUiFormat.FitSingleLine(font, values[i], width - 58f, StatsFont),
                    HorizontalAlignment.Left,
                    -1f,
                    StatsFont,
                    PsxMenuTheme.TextMain);
            }
        }

        float issueY = contentBottom - 6f;
        if (info.Errors.Count > 0)
        {
            DrawString(font, new Vector2(left, issueY), RunUiFormat.FitSingleLine(font, "! " + info.Errors[0].Message, width, RowSubFont + 1), HorizontalAlignment.Left, -1f, RowSubFont + 1, ErrorColor);
        }
        else if (info.Warnings.Count > 0)
        {
            DrawString(font, new Vector2(left, issueY), RunUiFormat.FitSingleLine(font, "△ " + info.Warnings[0].Message, width, RowSubFont + 1), HorizontalAlignment.Left, -1f, RowSubFont + 1, Yellow);
        }
    }

    private void DrawRows(Font font, float contentTop, float contentBottom, float left, float right)
    {
        _rowLayouts.Clear();
        float listWidth = right - left;
        float total = TotalRowsHeight(_tab);
        float viewHeight = MathF.Max(1f, contentBottom - contentTop);
        _maxScrollPx = MathF.Max(0f, MathF.Ceiling(total - viewHeight));
        _scrollPx = Math.Clamp(_scrollPx, 0f, _maxScrollPx);

        int count = RowCount(_tab);
        if (count == 0)
        {
            DrawEmptyGarageHint(font, contentTop, left, listWidth);
            return;
        }

        float offset = -_scrollPx;
        int selected = _selection[(int)_tab];
        for (int i = 0; i < count; i++)
        {
            float height = RowHeight(_tab, i);
            float rowTop = contentTop + offset;
            float rowBottom = rowTop + height;
            offset += height;
            if (rowBottom <= contentTop || rowTop >= contentBottom)
            {
                continue;
            }

            var rect = new Rect2(left, rowTop, listWidth, height);
            _rowLayouts.Add(new RowLayout(i, rowTop, height, true));
            DrawRow(font, i, rect, i == selected, i == _hoverRow, contentTop, contentBottom);
        }

        DrawScrollBar(right + ScrollBarInset, contentTop, contentBottom, total, viewHeight);
    }

    private void DrawScrollBar(float x, float contentTop, float contentBottom, float total, float viewHeight)
    {
        if (total <= viewHeight + 0.5f)
        {
            return;
        }

        float track = contentBottom - contentTop;
        DrawRect(new Rect2(x, contentTop, ScrollBarWidth, track), new Color(0f, 0.9f, 0.9f, 0.12f));
        float thumb = MathF.Max(ScrollBarMinThumb, track * (viewHeight / total));
        float maxScroll = MathF.Max(0.001f, total - viewHeight);
        float thumbY = contentTop + ((track - thumb) * Math.Clamp(_scrollPx / maxScroll, 0f, 1f));
        DrawRect(new Rect2(x, thumbY, ScrollBarWidth, thumb), PsxMenuTheme.Cyan);
    }

    private void DrawRow(Font font, int row, Rect2 rect, bool selected, bool hovered, float contentTop, float contentBottom)
    {
        switch (_tab)
        {
            case ShipyardTab.Buy:
                DrawBuyRow(font, row, rect, selected, hovered, contentTop, contentBottom);
                break;
            case ShipyardTab.Build:
                DrawBuildRow(font, row, rect, selected, hovered, contentTop, contentBottom);
                break;
            default:
                DrawGarageRow(font, row, rect, selected, hovered, contentTop, contentBottom);
                break;
        }
    }

    private void DrawBuyRow(Font font, int row, Rect2 rect, bool selected, bool hovered, float contentTop, float contentBottom)
    {
        int offerCount = _catalog.Count;
        if (row >= offerCount)
        {
            bool isHovered = hovered;
            DrawActionSurface(rect, selected, isHovered, contentTop, contentBottom);
            string text = "ОБНОВИТЬ ВИТРИНУ · " + FormatCredits(ShipMarketLedger.RefreshFeeCredits);
            Color color = _ledger.CanAfford(ShipMarketLedger.RefreshFeeCredits)
                ? (selected ? PsxMenuTheme.Green : PsxMenuTheme.Cyan)
                : ErrorColor;
            DrawRowText(font, rect, 0.0f, 13f, text, RowTitleFont, color, contentTop, contentBottom);
            return;
        }

        ShipOffer? offer = _catalog.At(row);
        if (offer is null)
        {
            return;
        }

        bool owned = _ledger.IsOfferOwned(offer.ShipId);
        bool affordable = _ledger.CanAfford(offer.PriceCredits);
        DrawRowBackground(rect, selected, hovered, contentTop, contentBottom);

        Color titleColor = owned ? DisabledText : (selected ? SelectedRowText : PsxMenuTheme.TextMain);
        string title = $"«{offer.Name}» {offer.RegistryCode}";
        DrawRowText(font, rect, 0.0f, 12f, title, RowTitleFont, titleColor, contentTop, contentBottom);

        string priceText = owned ? "КУПЛЕН" : FormatCredits(offer.PriceCredits);
        Color priceColor = owned ? PsxMenuTheme.Cyan : (affordable ? PsxMenuTheme.Green : ErrorColor);
        DrawRowRightText(font, rect, 11f, priceText, RowTitleFont, priceColor, contentTop, contentBottom);

        string sub = $"{offer.ClassName} · {ShipMarketNames.RarityName(offer.Rarity)} · {ShipMarketNames.ConditionName(offer.Condition)} {FormatPercent(offer.ConditionPercent)}%";
        DrawRowText(font, rect, 0.0f, 25f, sub, RowSubFont, selected ? SelectedRowText : PsxMenuTheme.TextDim, contentTop, contentBottom);

        string utilityCount = offer.UtilityIds.Count > 0
            ? string.Create(CultureInfo.InvariantCulture, $"навеска {offer.UtilityIds.Count}")
            : "без навески";
        DrawRowRightText(font, rect, 24f, utilityCount, RowSubFont, PsxMenuTheme.TextDim, contentTop, contentBottom);
    }

    private void DrawBuildRow(Font font, int row, Rect2 rect, bool selected, bool hovered, float contentTop, float contentBottom)
    {
        int utilitySlots = GetBuildUtilitySlots();
        int commissionRow = BuildCommissionRow(utilitySlots);
        if (row == commissionRow)
        {
            DrawActionSurface(rect, selected, hovered, contentTop, contentBottom);
            ShipyardEvaluation evaluation = ShipyardSystem.Evaluate(_build);
            bool valid = evaluation.Stats is not null;
            double price = valid ? ShipMarketPricing.ComputeCommissionPrice(evaluation.Stats!) : 0.0;
            bool affordable = valid && _ledger.CanAfford(price);
            string text = valid
                ? "ПРИНЯТЬ СБОРКУ В ГАРАЖ · " + FormatCredits(price)
                : "ПРИНЯТЬ СБОРКУ В ГАРАЖ · ЕСТЬ ОШИБКИ";
            Color color = valid && affordable
                ? (selected ? PsxMenuTheme.Green : SelectedRowText)
                : ErrorColor;
            DrawRowText(font, rect, 0.0f, 14f, text, ButtonFont, color, contentTop, contentBottom);
            return;
        }

        DrawRowBackground(rect, selected, hovered, contentTop, contentBottom);
        string label;
        string value;
        Color valueColor = selected ? SelectedRowText : PsxMenuTheme.Cyan;
        uint? swatch = null;
        bool adjustable = true;
        if (row == 0)
        {
            label = "Корпус";
            HullModule? hull = ShipyardCatalog.FindHull(_build.HullId);
            value = hull is null ? "—" : $"{hull.Name} · {ShipMarketNames.ClassName(hull.ShipClass)}";
        }
        else if (row == 1)
        {
            label = "Кабина";
            value = ShipyardCatalog.FindCabin(_build.CabinId)?.Name ?? "—";
        }
        else if (row == 2)
        {
            label = "Двигатель";
            value = ShipyardCatalog.FindEngine(_build.EngineId)?.Name ?? "—";
        }
        else if (row == 3)
        {
            label = "Крылья";
            value = ShipyardCatalog.FindWings(_build.WingsId)?.Name ?? "—";
        }
        else if (IsUtilityRow(row, out int slot))
        {
            label = string.Create(CultureInfo.InvariantCulture, $"Навеска {slot + 1}");
            if (slot < _build.UtilityCount)
            {
                value = ShipyardCatalog.FindUtility(_build.UtilityModuleIds[slot])?.Name ?? "—";
            }
            else
            {
                value = slot == _build.UtilityCount ? "— свободно —" : "— пусто —";
                valueColor = DisabledText;
                adjustable = slot == _build.UtilityCount;
            }
        }
        else if (row == utilitySlots + 4)
        {
            label = "Палитра";
            value = ShipyardCatalog.FindPalette(_build.Paint.PaletteId)?.Name ?? "—";
        }
        else if (row == utilitySlots + 5 || row == utilitySlots + 6 || row == utilitySlots + 7)
        {
            int colorSlot = row - (utilitySlots + 5);
            label = colorSlot switch { 0 => "Основной цвет", 1 => "Вторичный цвет", _ => "Акцент" };
            PaintPalette? palette = ShipyardCatalog.FindPalette(_build.Paint.PaletteId);
            int index = colorSlot switch
            {
                0 => _build.Paint.PrimaryColorIndex,
                1 => _build.Paint.SecondaryColorIndex,
                _ => _build.Paint.AccentColorIndex,
            };
            if (palette is not null && palette.Colors.Count > 0)
            {
                int clamped = Math.Clamp(index, 0, palette.Colors.Count - 1);
                swatch = palette.Colors[clamped];
                value = string.Create(CultureInfo.InvariantCulture, $"№{clamped + 1} · #{palette.Colors[clamped]:X6}");
            }
            else
            {
                value = "—";
            }
        }
        else
        {
            label = "Эмблема";
            EmblemGlyph? emblem = ShipyardCatalog.FindEmblem(_build.Paint.EmblemId);
            value = emblem is null ? "—" : $"{emblem.Glyph} {emblem.Name}";
        }

        DrawRowText(font, rect, 0.0f, 12f, label, RowTitleFont, selected ? SelectedRowText : PsxMenuTheme.TextDim, contentTop, contentBottom);
        float valueRight = rect.Position.X + rect.Size.X - 6f;
        float valueLeft = valueRight - ValueZoneWidth;
        if (swatch.HasValue)
        {
            float red = ((swatch.Value >> 16) & 0xFFu) / 255.0f;
            float green = ((swatch.Value >> 8) & 0xFFu) / 255.0f;
            float blue = (swatch.Value & 0xFFu) / 255.0f;
            var swatchRect = new Rect2(valueLeft, rect.Position.Y + 3f, 11f, rect.Size.Y - 6f);
            DrawRect(swatchRect, new Color(red, green, blue, 1f));
            DrawRect(swatchRect, PsxMenuTheme.Cyan, false, 1f);
        }

        float textX = swatch.HasValue ? valueLeft + 15f : valueLeft;
        string arrows = adjustable ? (selected ? "‹ " + value + " ›" : value) : value;
        DrawString(
            font,
            new Vector2(textX, rect.Position.Y + 12f),
            RunUiFormat.FitSingleLine(font, arrows, valueRight - textX, RowTitleFont),
            HorizontalAlignment.Right,
            valueRight - textX,
            RowTitleFont,
            valueColor);
    }

    private void DrawGarageRow(Font font, int row, Rect2 rect, bool selected, bool hovered, float contentTop, float contentBottom)
    {
        int shipCount = _ledger.Garage.Count;
        if (row < shipCount)
        {
            PurchasedShip ship = _ledger.Garage.Ships[row];
            bool active = string.Equals(_ledger.Garage.SelectedShipId, ship.ShipId, StringComparison.Ordinal);
            bool target = row == GarageTargetIndex();
            DrawRowBackground(rect, selected, hovered, contentTop, contentBottom);
            string title = $"«{ship.Name}»";
            if (active)
            {
                title += " · АКТИВЕН";
            }
            else if (target && !selected)
            {
                title = "▶ " + title;
            }

            DrawRowText(font, rect, 0.0f, 12f, title, RowTitleFont, active ? PsxMenuTheme.Green : (selected ? SelectedRowText : PsxMenuTheme.TextMain), contentTop, contentBottom);
            DrawRowRightText(font, rect, 11f, FormatPercent(ship.ConditionPercent) + "%", RowTitleFont, ConditionColor(ship.ConditionPercent), contentTop, contentBottom);
            string sub = $"{ship.ClassName} · {ShipMarketNames.RarityName(ship.Rarity)} · ремонт {FormatNumber(ship.RepairPriceCredits)} · продажа {FormatNumber(ship.SaleValueCredits)}";
            DrawRowText(font, rect, 0.0f, 25f, sub, RowSubFont, selected ? SelectedRowText : PsxMenuTheme.TextDim, contentTop, contentBottom);
            return;
        }

        PurchasedShip? targetShip = GetGarageTargetShip();
        if (targetShip is null)
        {
            return;
        }

        int action = row - shipCount;
        DrawActionSurface(rect, selected, hovered, contentTop, contentBottom);
        string text;
        Color color;
        if (action == 0)
        {
            text = "В РЕДАКТОР";
            color = selected ? PsxMenuTheme.Green : PsxMenuTheme.Cyan;
        }
        else if (action == 1)
        {
            double repair = targetShip.RepairPriceCredits;
            bool pristine = targetShip.ConditionPercent >= 100.0 - 1e-6;
            bool affordable = _ledger.CanAfford(repair);
            text = pristine
                ? "РЕМОНТ НЕ ТРЕБУЕТСЯ"
                : "ОТРЕМОНТИРОВАТЬ · " + FormatCredits(repair);
            color = pristine ? DisabledText : (affordable ? (selected ? PsxMenuTheme.Green : SelectedRowText) : ErrorColor);
        }
        else
        {
            bool pending = string.Equals(_pendingSellShipId, targetShip.ShipId, StringComparison.Ordinal);
            text = pending
                ? "НАЖМИТЕ ЕЩЁ РАЗ — ПРОДАТЬ ЗА " + FormatCredits(targetShip.SaleValueCredits)
                : "ПРОДАТЬ · " + FormatCredits(targetShip.SaleValueCredits);
            color = pending ? Yellow : (selected ? Yellow : Orange);
        }

        DrawRowText(font, rect, 0.0f, 13f, text, ButtonFont, color, contentTop, contentBottom);
    }

    private void DrawEmptyGarageHint(Font font, float contentTop, float left, float width)
    {
        string[] lines =
        {
            "ГАРАЖ ПУСТ",
            "Купите корабль на вкладке «Купить»",
            "или соберите свой на вкладке «Собрать» —",
            "он появится здесь и станет активным.",
        };
        for (int i = 0; i < lines.Length; i++)
        {
            DrawString(
                font,
                new Vector2(left + 8f, contentTop + 24f + (i * 16f)),
                RunUiFormat.FitSingleLine(font, lines[i], width - 16f, i == 0 ? InfoTitleFont : EmptyHintFont),
                HorizontalAlignment.Left,
                -1f,
                i == 0 ? InfoTitleFont : EmptyHintFont,
                i == 0 ? PsxMenuTheme.Cyan : PsxMenuTheme.TextDim);
        }
    }

    private void DrawRowBackground(Rect2 rect, bool selected, bool hovered, float contentTop, float contentBottom)
    {
        Rect2 clipped = ClipRow(rect, contentTop, contentBottom);
        if (clipped.Size.Y <= 0.5f)
        {
            return;
        }

        if (selected)
        {
            DrawRect(clipped, SelectedRowBackground);
            DrawRect(new Rect2(clipped.Position.X, clipped.Position.Y, 2f, clipped.Size.Y), PsxMenuTheme.Green);
        }
        else if (hovered)
        {
            DrawRect(clipped, HoverRowBackground);
        }
    }

    private void DrawActionSurface(Rect2 rect, bool selected, bool hovered, float contentTop, float contentBottom)
    {
        Rect2 inner = new(rect.Position.X, rect.Position.Y + 1f, rect.Size.X, rect.Size.Y - 2f);
        Rect2 clipped = ClipRow(inner, contentTop, contentBottom);
        if (clipped.Size.Y <= 0.5f)
        {
            return;
        }

        DrawRect(clipped, selected ? SelectedRowBackground : (hovered ? ButtonHoverBackground : ButtonBackground));
        DrawRect(clipped, selected ? PsxMenuTheme.Green : PreviewBorder, false, 1f);
    }

    private void DrawRowText(Font font, Rect2 rect, float insetX, float baselineOffset, string text, int fontSize, Color color, float contentTop, float contentBottom)
    {
        float baseline = rect.Position.Y + baselineOffset;
        if (baseline < contentTop + 6f || baseline > contentBottom)
        {
            return;
        }

        float maxWidth = MathF.Max(20f, rect.Size.X - 8f);
        DrawString(
            font,
            new Vector2(rect.Position.X + 6f + insetX, baseline),
            RunUiFormat.FitSingleLine(font, text, maxWidth, fontSize),
            HorizontalAlignment.Left,
            -1f,
            fontSize,
            color);
    }

    private void DrawRowRightText(Font font, Rect2 rect, float baselineOffset, string text, int fontSize, Color color, float contentTop, float contentBottom)
    {
        float baseline = rect.Position.Y + baselineOffset;
        if (baseline < contentTop + 6f || baseline > contentBottom)
        {
            return;
        }

        float width = 132f;
        DrawString(
            font,
            new Vector2(rect.Position.X + rect.Size.X - 6f - width, baseline),
            RunUiFormat.FitSingleLine(font, text, width, fontSize),
            HorizontalAlignment.Right,
            width,
            fontSize,
            color);
    }

    private static Rect2 ClipRow(Rect2 rect, float contentTop, float contentBottom)
    {
        float top = MathF.Max(rect.Position.Y, contentTop);
        float bottom = MathF.Min(rect.Position.Y + rect.Size.Y, contentBottom);
        return new Rect2(rect.Position.X, top, rect.Size.X, MathF.Max(0f, bottom - top));
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float maxWidth = MathF.Max(40f, panel.Size.X - (HeaderPaddingX * 2f));
        float line1Y = panel.Position.Y + panel.Size.Y - FooterLine1BaselineFromBottom;
        float line2Y = panel.Position.Y + panel.Size.Y - FooterLine2BaselineFromBottom;
        DrawString(
            font,
            new Vector2(left, line1Y),
            RunUiFormat.FitSingleLine(font, BuildNavigationHint(), maxWidth, HintsFont),
            HorizontalAlignment.Left,
            -1f,
            HintsFont,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left, line2Y),
            RunUiFormat.FitSingleLine(font, BuildCameraHint(), maxWidth, HintsFont),
            HorizontalAlignment.Left,
            -1f,
            HintsFont,
            CameraHintColor);
    }

    private static string BuildNavigationHint()
    {
        bool gamepad = PromptFormatter.IsGamepad(Controls.HintDevice);
        string template = gamepad
            ? "{pad_v} выбор · {pad_h} изменить · {tab_prev}/{tab_next} вкладка · {confirm} действие · {back} выход"
            : "{move_forward}/{move_back}/{up}/{down} выбор · {move_left}/{move_right}/{left}/{right} изменить · Tab вкладка · {confirm} действие · Del снять · {back} выход";
        return Controls.Format(template);
    }

    private static string BuildCameraHint()
    {
        bool gamepad = PromptFormatter.IsGamepad(Controls.HintDevice);
        return gamepad
            ? "3D-превью: правый стик — вращать/наклон · Y — авто-вращение"
            : "3D-превью: ЛКМ/Q/E — вращать · колесо — зум · R — авто-вращение · ПКМ — закрыть";
    }

    private void DrawButton(Font font, Rect2 rect, string text, Color border, bool hovered, bool primary)
    {
        DrawRect(rect, hovered ? ButtonHoverBackground : ButtonBackground);
        DrawRect(rect, border, false, 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y + 14f),
            text,
            HorizontalAlignment.Center,
            rect.Size.X,
            ButtonFont,
            primary ? PsxMenuTheme.Green : border);
    }

    // ------------------------------------------------------------------ Модель строк

    private static int RowCountInternal(ShipyardTab tab, ShipMarketLedger ledger, ShipMarketCatalog catalog, ShipBuild build)
        => tab switch
        {
            ShipyardTab.Buy => catalog.Count + 1,
            ShipyardTab.Build => 10 + BuildUtilitySlotsFor(build),
            _ => ledger.Garage.Count == 0 ? 0 : ledger.Garage.Count + 3,
        };

    private int RowCount(ShipyardTab tab) => RowCountInternal(tab, _ledger, _catalog, _build);

    private static int BuildUtilitySlotsFor(ShipBuild build)
    {
        HullModule? hull = ShipyardCatalog.FindHull(build.HullId);
        return hull?.UtilitySlots ?? 0;
    }

    private int GetBuildUtilitySlots() => BuildUtilitySlotsFor(_build);

    private int BuildCommissionRow(int utilitySlots) => 9 + utilitySlots;

    private static bool IsUtilityRowInternal(int row, int utilitySlots)
        => row >= 4 && row < 4 + utilitySlots;

    private bool IsUtilityRow(int row, out int slot)
    {
        int slots = GetBuildUtilitySlots();
        if (IsUtilityRowInternal(row, slots))
        {
            slot = row - 4;
            return true;
        }

        slot = -1;
        return false;
    }

    private float RowHeight(ShipyardTab tab, int row)
    {
        switch (tab)
        {
            case ShipyardTab.Buy:
                return row < _catalog.Count ? BuyRowHeight : ActionRowHeight;
            case ShipyardTab.Build:
                return row == BuildCommissionRow(GetBuildUtilitySlots()) ? 22f : BuildRowHeight;
            default:
                if (_ledger.Garage.Count == 0)
                {
                    return 0f;
                }

                return row < _ledger.Garage.Count ? GarageRowHeight : ActionRowHeight;
        }
    }

    private float TotalRowsHeight(ShipyardTab tab)
    {
        int count = RowCount(tab);
        float total = 0f;
        for (int i = 0; i < count; i++)
        {
            total += RowHeight(tab, i);
        }

        return total;
    }

    private void SetSelection(int tab, int index)
    {
        int count = RowCount((ShipyardTab)tab);
        if (count <= 0)
        {
            _selection[tab] = 0;
            return;
        }

        int next = ((index % count) + count) % count;
        _selection[tab] = next;
        _hoverRow = -1;
        ClearPendingSell();
        if (tab == (int)ShipyardTab.Garage && next < _ledger.Garage.Count)
        {
            _garageFocusShipIndex = next;
        }

        EnsureSelectionVisible();
        InvalidatePreview();
        QueueRedraw();
    }

    private void EnsureSelectionVisible()
    {
        if (_tab == ShipyardTab.Garage && _ledger.Garage.Count == 0)
        {
            _scrollPx = 0f;
            return;
        }

        int count = RowCount(_tab);
        if (count <= 0)
        {
            _scrollPx = 0f;
            return;
        }

        int selected = Math.Clamp(_selection[(int)_tab], 0, count - 1);
        float top = 0f;
        for (int i = 0; i < selected; i++)
        {
            top += RowHeight(_tab, i);
        }

        float height = RowHeight(_tab, selected);
        Rect2 panel = GetPanelRect();
        float view = MathF.Max(1f, panel.Size.Y - ContentTopOffset - ContentBottomInset);
        float total = TotalRowsHeight(_tab);
        _maxScrollPx = MathF.Max(0f, MathF.Ceiling(total - view));
        if (top - _scrollPx < 0f)
        {
            _scrollPx = top;
        }
        else if (top + height - _scrollPx > view)
        {
            _scrollPx = top + height - view;
        }

        _scrollPx = Math.Clamp(_scrollPx, 0f, _maxScrollPx);
    }

    // ------------------------------------------------------------------ Действия

    private ShipOffer? GetSelectedOffer()
    {
        if (_tab == ShipyardTab.Buy)
        {
            int index = _selection[(int)ShipyardTab.Buy];
            if (index < _catalog.Count)
            {
                return _catalog.At(index);
            }
        }

        return _catalog.At(0);
    }

    private int GarageTargetIndex()
    {
        int count = _ledger.Garage.Count;
        if (count == 0)
        {
            return -1;
        }

        int selected = _selection[(int)ShipyardTab.Garage];
        int target = selected < count ? selected : Math.Clamp(_garageFocusShipIndex, 0, count - 1);
        return Math.Clamp(target, 0, count - 1);
    }

    private PurchasedShip? GetGarageTargetShip()
    {
        int index = GarageTargetIndex();
        return index >= 0 && index < _ledger.Garage.Count ? _ledger.Garage.Ships[index] : null;
    }

    private bool ActivateBuyRow(int row)
    {
        if (row < _catalog.Count)
        {
            ShipOffer? offer = _catalog.At(row);
            if (offer is null)
            {
                return false;
            }

            ShipMarketResult result = _ledger.TryPurchase(_catalog, offer.OfferIndex, _stationName);
            if (result.Accepted)
            {
                SaveNow();
                ShowStatus(result.Message, PsxMenuTheme.Green);
                PlayCue(UiCue.Confirm, -3f);
                InvalidatePreview();
                return true;
            }

            ShowStatus(result.Message, ErrorColor);
            PlayCue(UiCue.Denied, -4f);
            return false;
        }

        return RefreshOffers();
    }

    private bool ActivateBuildRow(int row)
    {
        int slots = GetBuildUtilitySlots();
        if (row == BuildCommissionRow(slots))
        {
            ShipMarketResult result = _ledger.TryCommission(_build, _stationName);
            if (result.Accepted)
            {
                SaveNow();
                ShowStatus(result.Message, PsxMenuTheme.Green);
                PlayCue(UiCue.Confirm, -3f);
                InvalidatePreview();
                return true;
            }

            ShowStatus(result.Message, ErrorColor);
            PlayCue(UiCue.Denied, -4f);
            return false;
        }

        return AdjustValue(1);
    }

    private bool ActivateGarageRow(int row)
    {
        int shipCount = _ledger.Garage.Count;
        if (shipCount == 0)
        {
            return false;
        }

        if (row < shipCount)
        {
            PurchasedShip ship = _ledger.Garage.Ships[row];
            _garageFocusShipIndex = row;
            ShipMarketResult result = _ledger.TrySelect(ship.ShipId);
            if (result.Accepted)
            {
                SaveNow();
                ShowStatus(result.Message, PsxMenuTheme.Green);
                PlayCue(UiCue.Confirm, -3f);
                InvalidatePreview();
                return true;
            }

            if (result.Code == ShipMarketIssueCode.AlreadySelected)
            {
                ShowStatus(result.Message, Yellow);
                PlayCue(UiCue.Hover, -6f);
            }
            else
            {
                ShowStatus(result.Message, ErrorColor);
                PlayCue(UiCue.Denied, -4f);
            }

            return false;
        }

        PurchasedShip? target = GetGarageTargetShip();
        if (target is null)
        {
            return false;
        }

        int action = row - shipCount;
        if (action == 0)
        {
            _build = target.ToBuild();
            _selection[(int)ShipyardTab.Build] = 0;
            SetTab(ShipyardTab.Build);
            ShowStatus($"Сборка «{_build.Name}» загружена в редактор.", PsxMenuTheme.Cyan);
            InvalidatePreview();
            PlayCue(UiCue.Confirm, -4f);
            return true;
        }

        if (action == 1)
        {
            ShipMarketResult result = _ledger.TryRepair(target.ShipId);
            if (result.Accepted)
            {
                SaveNow();
                ShowStatus(result.Message, PsxMenuTheme.Green);
                PlayCue(UiCue.Confirm, -3f);
                InvalidatePreview();
                return true;
            }

            ShowStatus(result.Message, result.Code == ShipMarketIssueCode.AlreadyPristine ? Yellow : ErrorColor);
            PlayCue(result.Code == ShipMarketIssueCode.AlreadyPristine ? UiCue.Hover : UiCue.Denied, -4f);
            return false;
        }

        if (!string.Equals(_pendingSellShipId, target.ShipId, StringComparison.Ordinal))
        {
            _pendingSellShipId = target.ShipId;
            _pendingSellLeft = PendingSellSeconds;
            ShowStatus($"Продать «{target.Name}» за {FormatCredits(target.SaleValueCredits)}? Нажмите ещё раз.", Yellow);
            PlayCue(UiCue.Hover, -6f);
            return false;
        }

        ClearPendingSell();
        ShipMarketResult sold = _ledger.TrySell(target.ShipId);
        if (sold.Accepted)
        {
            SaveNow();
            ShowStatus(sold.Message, PsxMenuTheme.Green);
            PlayCue(UiCue.Confirm, -3f);
            ClampSelections();
            InvalidatePreview();
            return true;
        }

        ShowStatus(sold.Message, ErrorColor);
        PlayCue(UiCue.Denied, -4f);
        return false;
    }

    private ShipyardOperationResult? AdjustBuildRowBelowCore(int row, int sign)
    {
        int utilitySlots = GetBuildUtilitySlots();
        if (IsUtilityRow(row, out int slot))
        {
            return ShipMarketBuildHelper.TryCycleUtility(_build, slot, sign);
        }

        if (row == utilitySlots + 4)
        {
            return ShipMarketBuildHelper.TryCyclePalette(_build, sign);
        }

        if (row == utilitySlots + 5)
        {
            return ShipMarketBuildHelper.TryCycleColor(_build, 0, sign);
        }

        if (row == utilitySlots + 6)
        {
            return ShipMarketBuildHelper.TryCycleColor(_build, 1, sign);
        }

        if (row == utilitySlots + 7)
        {
            return ShipMarketBuildHelper.TryCycleColor(_build, 2, sign);
        }

        if (row == utilitySlots + 8)
        {
            return ShipMarketBuildHelper.TryCycleEmblem(_build, sign);
        }

        return null;
    }

    private bool ApplyBuildResult(ShipyardOperationResult result)
    {
        if (!result.Accepted)
        {
            ShowStatus(result.Message, ErrorColor);
            PlayCue(UiCue.Denied, -4f);
            QueueRedraw();
            return false;
        }

        ShowStatus(result.Message, PsxMenuTheme.Green);
        InvalidatePreview();
        PlayCue(UiCue.Click, -4f);
        QueueRedraw();
        return true;
    }

    private void ClampSelections()
    {
        for (int tab = 0; tab < 3; tab++)
        {
            int count = RowCount((ShipyardTab)tab);
            _selection[tab] = count <= 0 ? 0 : Math.Clamp(_selection[tab], 0, count - 1);
        }

        _garageFocusShipIndex = _ledger.Garage.Count == 0 ? 0 : Math.Clamp(_garageFocusShipIndex, 0, _ledger.Garage.Count - 1);
        EnsureSelectionVisible();
    }

    private InfoModel BuildInfo()
    {
        switch (_tab)
        {
            case ShipyardTab.Buy:
            {
                ShipOffer? offer = GetSelectedOffer();
                if (offer is null)
                {
                    return new InfoModel("ВИТРИНА ПУСТА", "Обновите витрину, чтобы увидеть предложения.", string.Empty, PsxMenuTheme.TextDim, string.Empty, null, 0.0, null, null);
                }

                bool owned = _ledger.IsOfferOwned(offer.ShipId);
                bool affordable = _ledger.CanAfford(offer.PriceCredits);
                string price = owned
                    ? "КУПЛЕН · В ГАРАЖЕ"
                    : affordable
                        ? "ЦЕНА: " + FormatCredits(offer.PriceCredits) + " · ПОСЛЕ: " + FormatCredits(_ledger.Credits - offer.PriceCredits)
                        : "ЦЕНА: " + FormatCredits(offer.PriceCredits) + " · НЕ ХВАТАЕТ " + FormatCredits(offer.PriceCredits - _ledger.Credits) + " кр.";
                Color priceColor = owned ? PsxMenuTheme.Cyan : (affordable ? PsxMenuTheme.Green : ErrorColor);
                string meta = $"{offer.ClassName} · {ShipMarketNames.RarityName(offer.Rarity)} · {ShipMarketNames.ConditionName(offer.Condition)} {FormatPercent(offer.ConditionPercent)}%";
                return new InfoModel($"«{offer.Name}» {offer.RegistryCode}", meta, price, priceColor, offer.Pitch, offer.Stats, offer.ConditionPercent, null, null);
            }

            case ShipyardTab.Build:
            {
                ShipyardEvaluation evaluation = ShipyardSystem.Evaluate(_build);
                HullModule? hull = ShipyardCatalog.FindHull(_build.HullId);
                string className = hull is null ? "корабль" : ShipMarketNames.ClassName(hull.ShipClass);
                string meta = $"{className} · {hull?.Name ?? "—"} · {_build.Name}";
                string price;
                Color priceColor;
                if (evaluation.Stats is null)
                {
                    price = "СБОРКА НЕВАЛИДНА";
                    priceColor = ErrorColor;
                }
                else
                {
                    double cost = ShipMarketPricing.ComputeCommissionPrice(evaluation.Stats);
                    bool affordable = _ledger.CanAfford(cost);
                    price = affordable
                        ? "СБОРКА: " + FormatCredits(cost) + " · ПОСЛЕ: " + FormatCredits(_ledger.Credits - cost)
                        : "СБОРКА: " + FormatCredits(cost) + " · НЕ ХВАТАЕТ " + FormatCredits(cost - _ledger.Credits) + " кр.";
                    priceColor = affordable ? PsxMenuTheme.Green : ErrorColor;
                }

                string note = string.Create(CultureInfo.InvariantCulture, $"Навеска: {_build.UtilityCount} / {hull?.UtilitySlots ?? 0} слотов · Del — снять");
                return new InfoModel($"«{_build.Name}»", meta, price, priceColor, note, evaluation.Stats, _build.HullConditionPercent, evaluation.Validation.Errors, evaluation.Validation.Warnings);
            }

            default:
            {
                PurchasedShip? ship = GetGarageTargetShip();
                if (ship is null)
                {
                    return new InfoModel("ГАРАЖ ПУСТ", "Купите или соберите корабль — он появится здесь.", string.Empty, PsxMenuTheme.TextDim, string.Empty, null, 0.0, null, null);
                }

                bool active = string.Equals(_ledger.Garage.SelectedShipId, ship.ShipId, StringComparison.Ordinal);
                string title = active ? $"«{ship.Name}» · АКТИВЕН" : $"«{ship.Name}»";
                string meta = $"{ship.ClassName} · {ShipMarketNames.RarityName(ship.Rarity)} · {ShipMarketNames.ConditionName(ShipMarketNames.ConditionFor(ship.ConditionPercent))} {FormatPercent(ship.ConditionPercent)}%";
                string price = $"РЕМОНТ: {FormatCredits(ship.RepairPriceCredits)} · ПРОДАЖА: {FormatCredits(ship.SaleValueCredits)}";
                bool canRepair = _ledger.CanAfford(ship.RepairPriceCredits);
                string balance = canRepair
                    ? "ПОСЛЕ РЕМОНТА: " + FormatCredits(_ledger.Credits - ship.RepairPriceCredits)
                    : "НЕ ХВАТАЕТ " + FormatCredits(ship.RepairPriceCredits - _ledger.Credits) + " кр. на ремонт";
                string note = string.IsNullOrEmpty(ship.StationName) ? $"Куплен за {FormatCredits(ship.PurchasePriceCredits)} · {balance}" : $"Куплен за {FormatCredits(ship.PurchasePriceCredits)} · {ship.StationName} · {balance}";
                ShipDerivedStats stats = ship.ComputeStats();
                return new InfoModel(title, meta, price, Yellow, note, stats, ship.ConditionPercent, null, null);
            }
        }
    }

    // ------------------------------------------------------------------ 3D-превью

    private void EnsurePreview()
    {
        if (_preview is not null || !IsInsideTree())
        {
            return;
        }

        _preview = new ShipyardPreviewScene();
        AddChild(_preview.View);
        UpdatePreviewBounds();
    }

    private void UpdatePreviewBounds()
    {
        if (_preview is null)
        {
            return;
        }

        Rect2 frame = GetPreviewFrameRect();
        var inner = new Rect2(
            frame.Position.X + PreviewBorderInset,
            frame.Position.Y + PreviewBorderInset,
            frame.Size.X - (PreviewBorderInset * 2f),
            frame.Size.Y - (PreviewBorderInset * 2f));
        _preview.SetBounds(inner);
    }

    private void InvalidatePreview()
    {
        _previewDirty = true;
    }

    private ShipBuild ResolveShownBuild()
    {
        switch (_tab)
        {
            case ShipyardTab.Buy:
                return GetSelectedOffer()?.ToBuild() ?? ShipMarketBuildHelper.CreateScratchBuild();
            case ShipyardTab.Garage:
            {
                PurchasedShip? ship = GetGarageTargetShip();
                return ship?.ToBuild() ?? _ledger.Garage.Selected?.ToBuild() ?? ShipMarketBuildHelper.CreateScratchBuild();
            }

            default:
                return _build;
        }
    }

    private void SyncPreview()
    {
        if (_previewDirty)
        {
            _previewDirty = false;
            _shownBuild = ResolveShownBuild();
        }

        _preview?.UpdateModel(_shownBuild);
    }

    private void UpdateCameraInput(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        if (_cameraLeftHeld)
        {
            _camera.OrbitBy(-KeyOrbitSpeed * dt, 0f);
        }

        if (_cameraRightHeld)
        {
            _camera.OrbitBy(KeyOrbitSpeed * dt, 0f);
        }

        Vector2 stick = new(Godot.Input.GetJoyAxis(0, JoyAxis.RightX), Godot.Input.GetJoyAxis(0, JoyAxis.RightY));
        if (stick.Length() > StickDeadzone)
        {
            _camera.OrbitBy(-stick.X * StickOrbitSpeed * dt, -stick.Y * StickOrbitSpeed * dt * 0.6f);
        }

        _camera.Advance(dt);
    }

    // ------------------------------------------------------------------ Ввод

    private void HandleKey(InputEventKey key)
    {
        if (key.Echo)
        {
            if (key.Pressed && key.PhysicalKeycode is Key.Q or Key.E)
            {
                GetViewport()?.SetInputAsHandled();
            }

            return;
        }

        Key code = key.PhysicalKeycode is Key.W or Key.A or Key.S or Key.D or Key.Q or Key.E or Key.R
            ? key.PhysicalKeycode
            : key.Keycode;
        if (!key.Pressed)
        {
            switch (code)
            {
                case Key.Q:
                    _cameraLeftHeld = false;
                    break;
                case Key.E:
                    _cameraRightHeld = false;
                    break;
            }

            return;
        }

        bool consumed = true;
        switch (code)
        {
            case Key.Escape:
                Close();
                break;
            case Key.Tab:
                SetTab((ShipyardTab)(((int)_tab + (key.ShiftPressed ? 2 : 1)) % 3));
                break;
            case Key.Pagedown:
                SetTab((ShipyardTab)(((int)_tab + 1) % 3));
                break;
            case Key.Pageup:
                SetTab((ShipyardTab)(((int)_tab + 2) % 3));
                break;
            case Key.Key1:
                SetTab(ShipyardTab.Buy);
                break;
            case Key.Key2:
                SetTab(ShipyardTab.Build);
                break;
            case Key.Key3:
                SetTab(ShipyardTab.Garage);
                break;
            case Key.Up:
            case Key.W:
                MoveSelection(-1);
                break;
            case Key.Down:
            case Key.S:
                MoveSelection(1);
                break;
            case Key.Left:
            case Key.A:
                if (_tab == ShipyardTab.Build)
                {
                    AdjustValue(-1);
                }
                else
                {
                    MoveSelection(-1);
                }

                break;
            case Key.Right:
            case Key.D:
                if (_tab == ShipyardTab.Build)
                {
                    AdjustValue(1);
                }
                else
                {
                    MoveSelection(1);
                }

                break;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                ActivateSelected();
                break;
            case Key.Delete:
            case Key.Backspace:
                RemoveUtilityFromSelectedSlot();
                break;
            case Key.Q:
                _cameraLeftHeld = true;
                break;
            case Key.E:
                _cameraRightHeld = true;
                break;
            case Key.R:
                TogglePreviewAutoRotate();
                break;
            default:
                consumed = false;
                break;
        }

        if (consumed)
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.A:
                ActivateSelected();
                break;
            case JoyButton.B:
                Close();
                break;
            case JoyButton.X:
                RemoveUtilityFromSelectedSlot();
                break;
            case JoyButton.Y:
                TogglePreviewAutoRotate();
                break;
            case JoyButton.LeftShoulder:
                SetTab((ShipyardTab)(((int)_tab + 2) % 3));
                break;
            case JoyButton.RightShoulder:
                SetTab((ShipyardTab)(((int)_tab + 1) % 3));
                break;
            case JoyButton.DpadUp:
                MoveSelection(-1);
                break;
            case JoyButton.DpadDown:
                MoveSelection(1);
                break;
            case JoyButton.DpadLeft:
                if (_tab == ShipyardTab.Build)
                {
                    AdjustValue(-1);
                }
                else
                {
                    MoveSelection(-1);
                }

                break;
            case JoyButton.DpadRight:
                if (_tab == ShipyardTab.Build)
                {
                    AdjustValue(1);
                }
                else
                {
                    MoveSelection(1);
                }

                break;
        }

        GetViewport()?.SetInputAsHandled();
    }

    private void HandleMouseMotion(InputEventMouseMotion motion)
    {
        Vector2 position = motion.Position;
        if (_orbitButton == MouseButton.Left)
        {
            Vector2 delta = position - _orbitLastPointer;
            _orbitLastPointer = position;
            float travel = delta.Length();
            if (travel > 0f)
            {
                _orbitTravel += travel;
                PreviewOrbitBy(-delta.X * OrbitRadPerPixelX, delta.Y * OrbitRadPerPixelY);
            }

            UpdateHover(position);
            return;
        }

        UpdateHover(position);
    }

    private void HandleMouseButton(InputEventMouseButton mouse)
    {
        Vector2 position = mouse.Position;
        if (mouse.ButtonIndex == MouseButton.Right)
        {
            if (mouse.Pressed)
            {
                Close();
            }

            return;
        }

        if (mouse.ButtonIndex == MouseButton.WheelUp || mouse.ButtonIndex == MouseButton.WheelDown)
        {
            if (!mouse.Pressed)
            {
                return;
            }

            int steps = mouse.ButtonIndex == MouseButton.WheelUp ? 1 : -1;
            if (GetPreviewFrameRect().HasPoint(position))
            {
                PreviewZoomBy(steps);
            }
            else
            {
                ScrollBy(steps);
            }

            return;
        }

        if (mouse.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        if (!mouse.Pressed)
        {
            if (_orbitButton == MouseButton.Left)
            {
                _orbitButton = MouseButton.None;
            }

            return;
        }

        if (GetPreviewFrameRect().HasPoint(position))
        {
            _orbitButton = MouseButton.Left;
            _orbitLastPointer = position;
            _orbitTravel = 0f;
            return;
        }

        Rect2 panel = GetPanelRect();
        if (GetCloseButtonRect(panel).HasPoint(position))
        {
            PlayCue(UiCue.Click, -4f);
            Close();
            return;
        }

        int tab = FindTabAt(panel, position);
        if (tab >= 0)
        {
            SetTab((ShipyardTab)tab);
            return;
        }

        int row = FindRowAt(position);
        if (row < 0)
        {
            return;
        }

        int tabIndex = (int)_tab;
        bool alreadySelected = _selection[tabIndex] == row;
        if (!alreadySelected)
        {
            SetSelection(tabIndex, row);
            if (IsActionOnlyRow(row) && _tab != ShipyardTab.Build)
            {
                ActivateSelected();
            }
            else
            {
                PlayCue(UiCue.Hover, -6f);
            }

            return;
        }

        ActivateSelected();
    }

    private bool IsActionOnlyRow(int row)
    {
        return _tab switch
        {
            ShipyardTab.Buy => row >= _catalog.Count,
            ShipyardTab.Garage => _ledger.Garage.Count > 0 && row >= _ledger.Garage.Count,
            _ => false,
        };
    }

    private void UpdateHover(Vector2 position)
    {
        Rect2 panel = GetPanelRect();
        bool close = GetCloseButtonRect(panel).HasPoint(position);
        int tab = FindTabAt(panel, position);
        int row = close || tab >= 0 || GetPreviewFrameRect().HasPoint(position) ? -1 : FindRowAt(position);
        if (close != _hoverClose || tab != _hoverTab || row != _hoverRow)
        {
            _hoverClose = close;
            _hoverTab = tab;
            _hoverRow = row;
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        UpdateHover(localPosition);

        // Вкладки, строки каталога/гаража, «Закрыть» и 3D-превью (его можно вращать мышью).
        return _hoverClose || _hoverTab >= 0 || _hoverRow >= 0 || GetPreviewFrameRect().HasPoint(localPosition);
    }

    private int FindRowAt(Vector2 position)
    {
        for (int i = 0; i < _rowLayouts.Count; i++)
        {
            RowLayout layout = _rowLayouts[i];
            if (position.Y >= layout.Top && position.Y < layout.Top + layout.Height)
            {
                return layout.Index;
            }
        }

        return -1;
    }

    private int FindTabAt(Rect2 panel, Vector2 position)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float top = panel.Position.Y + TabTopOffset;
        for (int i = 0; i < 3; i++)
        {
            var rect = new Rect2(left + (i * (TabWidth + TabGap)), top, TabWidth, TabHeight);
            if (rect.HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    // ------------------------------------------------------------------ Сохранение и утилиты

    private void EnsureLedger(bool reload = false)
    {
        if (LedgerProvider is { } provider)
        {
            // Живой счёт сессии: кошелёк и гараж общие с игрой, файловый стор не нужен.
            _store = null;
            _ledger = provider() ?? new ShipMarketLedger();
            return;
        }

        if (_store is not null && !reload)
        {
            return;
        }

        string path = FilePathProvider?.Invoke() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            _ledger = new ShipMarketLedger();
            return;
        }

        _store = new ShipMarketLedgerFileStore(path);
        _store.Load();
        _ledger = _store.Current;
    }

    private void NotifyClosed()
    {
        if (_closeNotified)
        {
            return;
        }

        _closeNotified = true;
        Closed?.Invoke();
    }

    private void ClearPendingSell()
    {
        _pendingSellShipId = null;
        _pendingSellLeft = 0f;
    }

    private void ShowStatus(string text, Color color)
    {
        _statusText = text;
        _statusColor = color;
        _statusLeft = StatusFlashSeconds;
    }

    private void PlayCue(UiCue cue, float volumeDb = 0f)
    {
        if (UiSoundsEnabled)
        {
            AudioDirector.PlayUi(cue, volumeDb);
        }
    }

    private Rect2 GetPanelRect()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(640f, 480f);
        }

        return new Rect2(
            PanelMargin,
            PanelMargin,
            MathF.Max(1f, viewport.X - (PanelMargin * 2f)),
            MathF.Max(1f, viewport.Y - (PanelMargin * 2f)));
    }

    private Rect2 GetPreviewFrameRect()
    {
        Rect2 panel = GetPanelRect();
        float left = panel.Position.X + HeaderPaddingX;
        float top = panel.Position.Y + ContentTopOffset + PreviewTopGap;
        float width = LeftDividerOffset - HeaderPaddingX - ColumnGap;
        return new Rect2(left, top, width, PreviewHeight);
    }

    private static Rect2 GetCloseButtonRect(Rect2 panel)
        => new(
            panel.Position.X + panel.Size.X - HeaderPaddingX - CloseButtonWidth,
            panel.Position.Y + 9f,
            CloseButtonWidth,
            CloseButtonHeight);

    private Color ConditionColor(double conditionPercent)
    {
        if (conditionPercent >= 80.0)
        {
            return PsxMenuTheme.Green;
        }

        return conditionPercent >= 50.0 ? Yellow : ErrorColor;
    }

    private static string FormatNumber(double value)
        => double.IsFinite(value) ? Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) : "0";

    private static string FormatPercent(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 100.0).ToString("0.#", CultureInfo.InvariantCulture) : "0";

    private static string FormatCredits(double value)
    {
        double safe = double.IsFinite(value) ? Math.Max(0.0, value) : 0.0;
        long credits = (long)Math.Round(safe, MidpointRounding.AwayFromZero);
        return credits.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ') + " кр.";
    }
}
