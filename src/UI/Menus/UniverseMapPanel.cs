using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Input;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная PS1-панель «Карта мироздания» (Phase 1): шесть уровней масштаба от вселенной до
/// звёздных систем, свободный зум/поворот/панорама, поиск и выбор узла, слои, расстояния,
/// достижимость целей и подготовка маршрута без изменения симуляции.
/// </summary>
/// <remarks>
/// <para>
/// Вся логика навигации, проекции, слоёв, поиска и форматирования живёт в чистом ядре
/// <see cref="UniverseMapNavigator"/>, <see cref="UniverseMapFrame"/>, <see cref="UniverseMapLayers"/>
/// и <see cref="UniverseMapText"/> и покрыта unit-тестами. Панель — тонкое представление: читает карту,
/// рисует процедурно на логическом кадре 640×480 шрифтом <see cref="ThemeDB.FallbackFont"/> в палитре
/// <see cref="PsxMenuTheme"/> и не мутирует мир.
/// </para>
/// <para>
/// Управление: мышь (колесо — зум, перетаскивание — панорама, ЛКМ — выбор, двойной клик — фокус,
/// ПКМ — уровень выше), клавиатура (стрелки/WASD — панорама, PgUp/PgDn и +/− — зум, Q/E — поворот,
/// Tab — слои, Enter — цель, / — поиск, Backspace — уровень выше, R — прогноз технологии,
/// Esc — назад/закрыть), геймпад (D-pad/стик — панорама, LB/RB — зум, A — цель, B — назад),
/// тач (панорама и выбор пальцем, кнопки зума на карте).
/// </para>
/// <para>
/// Панель не отправляет игровых команд и не меняет <c>SimulationSnapshot</c>: выбор цели и маршрут —
/// только подготовка и прогноз. Команда прыжка — отдельная фаза интеграции.
/// </para>
/// </remarks>
public partial class UniverseMapPanel : Control, IUiHandTarget
{
    /// <summary>Хост просит закрыть панель (Esc, кнопка «назад», отпускание вне карты).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    /// <summary>Сцена панели для загрузки из кода.</summary>
    public const string ScenePath = "res://src/UI/Menus/UniverseMapPanel.tscn";

    // ---------------------------------------------------------------------
    // Тексты интерфейса
    // ---------------------------------------------------------------------

    private const string TitleText = "КАРТА МИРОЗДАНИЯ";
    private const string LegendText = "◎ скопление  ● галактика  · звезда  ◉ ЧД  ✳ пульсар  ▣ станция";
    private const string NoSelectionText = "выбрано: —";
    private const string EmptySearchText = "поиск: введите имя узла";
    private const string LayerStubMark = "—";
    private const string TechPreviewLabel = "прогноз технологии";

    // ---------------------------------------------------------------------
    // Геометрия логического кадра 640x480 (как у карты системы)
    // ---------------------------------------------------------------------

    private const int PanelX = 10;
    private const int PanelY = 10;
    private const int PanelWidth = 620;
    private const int PanelHeight = 460;
    private const int PanelBorderWidth = 2;
    private const int InnerBorderInset = 3;

    private const int HeaderLeft = 22;
    private const int HeaderRight = 618;
    private const int HeaderTitleBaseline = 33;
    private const int HeaderNameGap = 12;
    private const int HeaderInfoGap = 8;
    private const int HeaderInfoMaxWidth = 320;
    private const int HeaderMinNameWidth = 90;
    private const int HeaderSeparatorY = 46;

    private const int MapLeft = 22;
    private const int MapTop = 54;
    private const int MapSize = 372;
    private const int MapInnerInset = 3;
    private const int GridDivisions = 4;

    private const int InfoLeft = 404;
    private const int InfoTop = 54;
    private const int InfoWidth = 214;
    private const int InfoHeight = 372;
    private const int InfoPaddingX = 10;
    private const int InfoFirstBaselineOffset = 18;
    private const int InfoBottomMargin = 9;
    private const int LineStep = 15;
    private const int HeaderStep = 17;
    private const int BlockGap = 5;

    private const int InfoFirstBaseline = InfoTop + InfoFirstBaselineOffset;
    private const int InfoContentWidth = InfoWidth - (2 * InfoPaddingX);

    private const int FooterSeparatorY = 423;
    private const int FooterHintBaseline = 436;
    private const int FooterHintBaselineSecond = 448;
    private const int FooterStatusBaseline = 462;

    // Угловые плашки карты и кнопки зума.
    private const int MapChipMargin = 6;
    private const int ChipHeight = 22;
    private const int ChipPaddingX = 6;
    private const int ChipBaselineOffset = 15;
    private const int ChipGap = 6;
    private const int SelectedChipLeft = MapLeft + MapChipMargin;
    private const int SelectedChipTop = MapTop + MapChipMargin;
    private const int BottomChipTop = MapTop + MapSize - MapChipMargin - ChipHeight;
    private const int ZoomButtonSize = 20;
    private const int ZoomButtonGap = 3;
    private const int ZoomButtonTop = MapTop + MapChipMargin;

    // Панель слоёв.
    private const int LayerPanelLeft = MapLeft + 26;
    private const int LayerPanelTop = MapTop + 40;
    private const int LayerPanelWidth = 318;
    private const int LayerPanelRowHeight = 21;
    private const int LayerPanelPadding = 10;
    private const int LayerPanelTitleHeight = 20;

    // ---------------------------------------------------------------------
    // Размеры шрифтов (не меньше 10 px, иначе PS1-пикселизация съедает текст)
    // ---------------------------------------------------------------------

    private const int TitleFontSize = 17;
    private const int HeaderNameFontSize = 15;
    private const int HeaderInfoFontSize = 11;
    private const int SectionFontSize = 13;
    private const int BodyFontSize = 12;
    private const int FooterFontSize = 11;
    private const int ChipFontSize = 11;
    private const int LayerFontSize = 12;

    // ---------------------------------------------------------------------
    // Поведение ввода
    // ---------------------------------------------------------------------

    private const float DragThresholdPx = 4f;
    private const float PanStepPx = 16f;
    private const double RotateStepDegrees = 12.0;
    private const float StatusSeconds = 3.0f;
    private const int SearchResultLimit = 8;
    private const double ZoomScaleBarTargetPx = 34.0;
    private const double ZoomScaleBarMinPx = 8.0;
    private const double ZoomScaleBarMaxPx = 64.0;
    private const int MaxLabelCount = 8;

    // ---------------------------------------------------------------------
    // Палитра (производная от PsxMenuTheme)
    // ---------------------------------------------------------------------

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.82f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color PanelBorder = PsxMenuTheme.Green;
    private static readonly Color InnerBorder = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLine = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLine = new(0.49f, 0.99f, 0f, 0.35f);
    private static readonly Color MapBackground = new(0.005f, 0.008f, 0.018f, 0.94f);
    private static readonly Color MapBorder = new(0f, 0.9f, 0.9f, 0.5f);
    private static readonly Color InfoBackground = new(0.022f, 0.03f, 0.05f, 0.96f);
    private static readonly Color InfoBorder = new(0f, 0.9f, 0.9f, 0.4f);
    private static readonly Color GridColor = new(0.2f, 0.3f, 0.45f, 0.1f);
    private static readonly Color CrosshairColor = new(0.2f, 0.3f, 0.45f, 0.18f);
    private static readonly Color EdgeColor = new(0.3f, 0.4f, 0.55f, 0.22f);
    private static readonly Color TextDim = PsxMenuTheme.TextDim;
    private static readonly Color TextMain = PsxMenuTheme.TextMain;
    private static readonly Color Accent = PsxMenuTheme.Cyan;
    private static readonly Color Green = PsxMenuTheme.Green;
    private static readonly Color Yellow = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Color ErrorColor = new(1f, 0.42f, 0.36f);
    private static readonly Color SelectionColor = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Color HoverColor = new(0.85f, 0.97f, 1f, 1f);
    private static readonly Color ReachableColor = new(0.4f, 1f, 0.8f, 1f);
    private static readonly Color UnreachableColor = new(0.9f, 0.45f, 0.4f, 1f);
    private static readonly Color GalaxyColor = new(0.85f, 0.88f, 1f, 1f);
    private static readonly Color GroupColor = new(0.55f, 0.75f, 1f, 1f);
    private static readonly Color ClusterColor = new(0.45f, 0.95f, 1f, 1f);
    private static readonly Color BlackHoleColor = new(1f, 0.45f, 0.85f, 1f);
    private static readonly Color PulsarColor = new(0.6f, 0.9f, 1f, 1f);
    private static readonly Color StationColor = new(0.4f, 1f, 0.75f, 1f);
    private static readonly Color MarkerOutline = new(0f, 0f, 0f, 0.9f);
    private static readonly Color LabelBackdrop = new(0.005f, 0.008f, 0.018f, 0.75f);
    private static readonly Color ChipBackground = new(0.01f, 0.016f, 0.03f, 0.92f);
    private static readonly Color ScaleBarColor = new(0.75f, 0.82f, 0.9f, 1f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.92f);
    private static readonly Color ButtonHoverBackground = new(0.05f, 0.12f, 0.16f, 0.95f);
    private static readonly Color LayerPanelBackground = new(0.01f, 0.016f, 0.03f, 0.97f);
    private static readonly Color LayerSelectedBackground = new(0f, 0.9f, 0.9f, 0.18f);

    private static readonly Rect2 PanelRect = new(PanelX, PanelY, PanelWidth, PanelHeight);
    private static readonly Rect2 MapRect = new(MapLeft, MapTop, MapSize, MapSize);
    private static readonly Rect2 InfoRect = new(InfoLeft, InfoTop, InfoWidth, InfoHeight);
    private static readonly Vector2 MapCenter = new(MapLeft + (MapSize * 0.5f), MapTop + (MapSize * 0.5f));

    private static readonly Rect2 ZoomInButtonRect = new(
        MapLeft + MapSize - MapChipMargin - (4 * ZoomButtonSize) - (3 * ZoomButtonGap),
        ZoomButtonTop,
        ZoomButtonSize,
        ZoomButtonSize);
    private static readonly Rect2 ZoomOutButtonRect = new(
        ZoomInButtonRect.Position.X + ZoomButtonSize + ZoomButtonGap,
        ZoomButtonTop,
        ZoomButtonSize,
        ZoomButtonSize);
    private static readonly Rect2 LayersButtonRect = new(
        ZoomOutButtonRect.Position.X + ZoomButtonSize + ZoomButtonGap,
        ZoomButtonTop,
        ZoomButtonSize,
        ZoomButtonSize);
    private static readonly Rect2 BackButtonRect = new(
        LayersButtonRect.Position.X + ZoomButtonSize + ZoomButtonGap,
        ZoomButtonTop,
        ZoomButtonSize,
        ZoomButtonSize);

    private static readonly UniverseRoutePlannerOptions PlanOptions = new()
    {
        MaxExpandedNodes = 512,
        MaxJumpsPerLeg = 64,
    };

    private sealed class GalaxyCache
    {
        public GalaxyCache(GalaxyData data)
        {
            Data = data;
        }

        public GalaxyData Data { get; }

        public Dictionary<int, StarSystemData> Systems { get; } = new();
    }

    private readonly Dictionary<int, GalaxyCache> _galaxies = new();
    private UniverseMap? _map;
    private UniverseMapNavigator? _nav;
    private ulong _worldSeed;
    private int _homeGalaxyIndex;
    private int _homeSystemIndex;
    private string? _homeNodeId;
    private JumpTech _tech = JumpTech.Standard;
    private TravelCapability _capability = TravelCapabilityCatalog.Starter;
    private IReadOnlyList<UniverseDestinationStatus> _targets = Array.Empty<UniverseDestinationStatus>();
    private string _targetsKey = string.Empty;
    private UniverseRoutePlan? _plan;
    private string _planKey = string.Empty;
    private bool _open;
    private bool _searchMode;
    private bool _layerMode;
    private int _layerCursor;
    private string _searchBuffer = string.Empty;
    private IReadOnlyList<UniverseNode> _searchResults = Array.Empty<UniverseNode>();
    private string? _hoverNodeId;
    private string? _preparedTargetId;
    private string _statusText = string.Empty;
    private Color _statusColor = Green;
    private float _statusLeft;
    private bool _dragging;
    private float _dragTravel;
    private bool _closeRequested;

    /// <summary>Открыта ли панель логически.</summary>
    public bool IsOpen => _open;

    /// <summary>Активный навигатор карты (для отладки и визуального прогона) или <see langword="null"/>.</summary>
    public UniverseMapNavigator? Navigator => _nav;

    /// <summary>Текущий уровень детализации карты.</summary>
    public UniverseMapLevel Level => _nav?.Level ?? UniverseMapLevel.Universe;

    /// <summary>Идентификатор выбранного узла или <see langword="null"/>.</summary>
    public string? SelectedNodeId => _nav?.SelectedId;

    /// <summary>Идентификатор узла, для которого подготовлен маршрут, или <see langword="null"/>.</summary>
    public string? PreparedTargetId => _preparedTargetId;

    /// <summary>Режим выбора слоёв открыт.</summary>
    public bool LayerModeOpen => _layerMode;

    /// <summary>Режим ввода строки поиска открыт.</summary>
    public bool SearchModeOpen => _searchMode;

    /// <summary>Текущий текст поиска.</summary>
    public string SearchText => _searchBuffer;

    /// <summary>Итоговый текст последнего действия (для подсказки в футере).</summary>
    public string StatusText => _statusText;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetProcess(true);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // Демо-запуск сценой напрямую (обзор/визуальная проверка без полёта): если панель —
        // корневая сцена, она сразу показывает карту по сиду текущей сессии.
        if (GetTree() is { CurrentScene: { } currentScene } && ReferenceEquals(currentScene, this))
        {
            OpenDemo();
        }
    }

    /// <summary>
    /// Открывает карту мироздания для мирового сида и текущего узла корабля.
    /// </summary>
    /// <param name="worldSeed">Мировой сид (тот же, что в сессии и генерации).</param>
    /// <param name="galaxyIndex">Индекс текущей галактики корабля.</param>
    /// <param name="systemIndex">Индекс текущей звёздной системы корабля.</param>
    /// <param name="tech">Технология путешествий для прогноза достижимости.</param>
    public void Open(ulong worldSeed, int galaxyIndex, int systemIndex, JumpTech tech = JumpTech.Standard)
    {
        _worldSeed = worldSeed;
        _homeGalaxyIndex = galaxyIndex;
        _homeSystemIndex = systemIndex;
        _tech = tech;
        _capability = TravelCapabilityCatalog.For(tech).Normalized();

        if (_map is null || _map.WorldSeed != worldSeed)
        {
            _map = new UniverseMap(worldSeed);
            _galaxies.Clear();
        }

        UniverseNode? home = _map.GetSystem(galaxyIndex, systemIndex);
        _homeNodeId = home?.Id ?? _map.Root.Id;
        _nav = new UniverseMapNavigator(_map, _homeNodeId, UniverseMapConfig.LocalStarsZoomLy);
        _nav.Select(_homeNodeId);
        _preparedTargetId = null;
        _searchMode = false;
        _layerMode = false;
        _layerCursor = 0;
        _searchBuffer = string.Empty;
        _searchResults = Array.Empty<UniverseNode>();
        _hoverNodeId = null;
        _targets = Array.Empty<UniverseDestinationStatus>();
        _targetsKey = string.Empty;
        _plan = null;
        _planKey = string.Empty;
        _closeRequested = false;
        _open = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        SetProcess(true);

        // Панель открывается той же клавишей Tab, которая в карте системы означает «слои»:
        // ждём отпускания, иначе первый кадр открыл бы список слоёв сам.
        Controls.RequireRelease(InputAction.UiTabNext);
        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.UiBack);
        ShowStatus("КАРТА МИРОЗДАНИЯ: " + UniverseMapText.Distance(_nav.VisibleRadiusLy), Green);
        Log.Info(
            "UniverseMap",
            $"Карта открыта: сид 0x{worldSeed:X16}, узел {_homeNodeId}, технология {_tech}.");
    }

    /// <summary>Открывает карту в демонстрационном режиме по текущей сессии игры (безопасно, без команд).</summary>
    public void OpenDemo()
    {
        GameSession session = GameContext.GetOrCreate();
        Open(session.WorldSeed, 0, 0);
    }

    /// <summary>Закрывает панель и снимает модальность.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        _searchMode = false;
        _layerMode = false;
        _dragging = false;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        QueueRedraw();
    }

    /// <summary>
    /// Обрабатывает клавиатуру и геймпад панели.
    /// </summary>
    /// <returns><see langword="true"/>, если хост должен закрыть панель (Esc на корне карты).</returns>
    public bool ProcessInput()
    {
        if (!_open || _nav is null)
        {
            return false;
        }

        if (_searchMode)
        {
            return false;
        }

        if (_layerMode)
        {
            ProcessLayerInput();
            return false;
        }

        bool keyboard = Controls.LastDevice == InputDeviceKind.KeyboardMouse;
        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            RequestClose();
            return true;
        }

        if (keyboard && Controls.PressedOnce(InputAction.UiTabNext))
        {
            OpenLayerMode();
            return false;
        }

        if (!keyboard && Controls.PressedOnce(InputAction.GuideToggle))
        {
            OpenLayerMode();
            return false;
        }

        if (Controls.PressedOnce(InputAction.UiPageUp)
            || (!keyboard && Controls.PressedOnce(InputAction.UiTabNext)))
        {
            ZoomBy(1);
        }
        else if (Controls.PressedOnce(InputAction.UiPageDown)
                 || (!keyboard && Controls.PressedOnce(InputAction.UiTabPrev)))
        {
            ZoomBy(-1);
        }

        double panX = 0.0;
        double panY = 0.0;
        if (Controls.RepeatPressed(InputAction.UiLeft))
        {
            panX += PanStepPx;
        }

        if (Controls.RepeatPressed(InputAction.UiRight))
        {
            panX -= PanStepPx;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            panY += PanStepPx;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            panY -= PanStepPx;
        }

        if (panX != 0.0 || panY != 0.0)
        {
            _nav.PanBy(panX, panY);
            QueueRedraw();
        }

        if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.MapSetTarget))
        {
            PrepareRoute();
        }

        return false;
    }

    /// <summary>Закрывает панель по запросу (Esc, кнопка «назад») и уведомляет хост.</summary>
    /// <remarks>
    /// Если хост подключён, он закрывает панель синхронно в обработчике сигнала. Автономный
    /// демо-запуск (сцена напрямую) хоста не имеет — тогда панель закрывается сама, чтобы
    /// Esc не выглядел «молчаливым отказом».
    /// </remarks>
    public void RequestClose()
    {
        if (!_open || _closeRequested)
        {
            return;
        }

        _closeRequested = true;
        EmitSignal(SignalName.CloseRequested);
        if (_open)
        {
            Log.Info("UniverseMap", "Карта закрыта без хоста (автономный демонстрационный режим).");
            Close();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open)
        {
            return;
        }

        if (_statusLeft > 0f)
        {
            _statusLeft = Mathf.Max(0f, _statusLeft - (float)delta);
            if (_statusLeft <= 0f)
            {
                _statusText = string.Empty;
            }
        }

        // Панель сама читает клавиатуру и геймпад: хост только открывает/закрывает её и блокирует полёт.
        if (ProcessInput())
        {
            RequestClose();
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || _nav is null)
        {
            return;
        }

        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (_searchMode)
        {
            HandleSearchKey(key);
            GetViewport().SetInputAsHandled();
            return;
        }

        switch (key.PhysicalKeycode)
        {
            case Key.Equal:
            case Key.KpAdd:
                ZoomBy(1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Minus:
            case Key.KpSubtract:
                ZoomBy(-1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Q:
                _nav.RotateBy(-RotateStepDegrees, 0.0);
                QueueRedraw();
                GetViewport().SetInputAsHandled();
                break;
            case Key.E:
                _nav.RotateBy(RotateStepDegrees, 0.0);
                QueueRedraw();
                GetViewport().SetInputAsHandled();
                break;
            case Key.R:
                CycleTech();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Escape:
                // Esc — «назад/закрыть»: сначала закрывает список слоёв, затем саму панель.
                if (_layerMode)
                {
                    _layerMode = false;
                    ShowStatus("СЛОИ: закрыто", TextDim);
                    QueueRedraw();
                }
                else
                {
                    RequestClose();
                }

                GetViewport().SetInputAsHandled();
                break;
            case Key.Slash:
                BeginSearch();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Backspace:
                if (_layerMode)
                {
                    _layerMode = false;
                }
                else if (!_nav.FocusOnParent())
                {
                    ShowStatus("ВЫШЕ НЕКУДА: это корень карты", TextDim);
                }

                QueueRedraw();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || _nav is null)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton button:
                HandleMouseButton(button);
                break;
            case InputEventMouseMotion motion:
                HandlePointerMotion(motion.Position, motion.Relative);
                break;
            case InputEventScreenTouch touch:
                HandleTouch(touch.Position, touch.Pressed);
                break;
            case InputEventScreenDrag drag:
                HandlePointerMotion(drag.Position, drag.Relative);
                break;
        }
    }

    // ---------------------------------------------------------------------
    // Ввод: мышь, тач, режимы
    // ---------------------------------------------------------------------

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (_nav is null)
        {
            return;
        }

        switch (button.ButtonIndex)
        {
            case MouseButton.WheelUp:
                ZoomBy(1);
                AcceptEvent();
                return;
            case MouseButton.WheelDown:
                ZoomBy(-1);
                AcceptEvent();
                return;
            case MouseButton.Right:
                if (button.Pressed)
                {
                    BackOneLevel();
                    AcceptEvent();
                }

                return;
            case MouseButton.Left:
                if (button.Pressed && button.DoubleClick && MapRect.HasPoint(button.Position))
                {
                    _dragging = false;
                    _nav.FocusSelected();
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }

                HandleTouch(button.Position, button.Pressed);
                AcceptEvent();
                return;
        }
    }

    private void HandleTouch(Vector2 position, bool pressed)
    {
        if (_nav is null)
        {
            return;
        }

        if (pressed)
        {
            if (ZoomInButtonRect.HasPoint(position))
            {
                ZoomBy(1);
                return;
            }

            if (ZoomOutButtonRect.HasPoint(position))
            {
                ZoomBy(-1);
                return;
            }

            if (LayersButtonRect.HasPoint(position))
            {
                if (_layerMode)
                {
                    _layerMode = false;
                    QueueRedraw();
                }
                else
                {
                    OpenLayerMode();
                }

                return;
            }

            if (BackButtonRect.HasPoint(position))
            {
                RequestClose();
                return;
            }

            if (!MapRect.HasPoint(position))
            {
                return;
            }

            _dragging = true;
            _dragTravel = 0f;
            return;
        }

        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        if (_dragTravel <= DragThresholdPx && MapRect.HasPoint(position))
        {
            SelectAt(position);
        }
    }

    private void HandlePointerMotion(Vector2 position, Vector2 relative)
    {
        if (_nav is null)
        {
            return;
        }

        if (_dragging)
        {
            _dragTravel += Mathf.Abs(relative.X) + Mathf.Abs(relative.Y);
            _nav.PanBy(relative.X, relative.Y);
            QueueRedraw();
            return;
        }

        if (!MapRect.HasPoint(position))
        {
            if (_hoverNodeId is not null)
            {
                _hoverNodeId = null;
                QueueRedraw();
            }

            return;
        }

        UniverseMapFrame frame = _nav.CreateFrame(MapCenter.X, MapCenter.Y, MapSize);
        string? hover = _nav.HitTestAt(position.X, position.Y, frame);
        if (!string.Equals(hover, _hoverNodeId, StringComparison.Ordinal))
        {
            _hoverNodeId = hover;
            QueueRedraw();
        }
    }

    private void SelectAt(Vector2 position)
    {
        if (_nav is null)
        {
            return;
        }

        if (_layerMode)
        {
            return;
        }

        UniverseMapFrame frame = _nav.CreateFrame(MapCenter.X, MapCenter.Y, MapSize);
        if (_nav.SelectAt(position.X, position.Y, frame))
        {
            ShowStatus("ВЫБРАНО: " + (_nav.Selected?.Name ?? "—"), SelectionColor);
        }
        else
        {
            ShowStatus("ПУСТО: под указателем нет узла карты", TextDim);
        }

        QueueRedraw();
    }

    private void BackOneLevel()
    {
        if (_nav is null)
        {
            return;
        }

        if (_layerMode)
        {
            _layerMode = false;
            QueueRedraw();
            return;
        }

        if (!_nav.FocusOnParent())
        {
            ShowStatus("ВЫШЕ НЕКУДА: это корень карты", TextDim);
        }

        QueueRedraw();
    }

    private void ZoomBy(int steps)
    {
        if (_nav is null)
        {
            return;
        }

        if (!_nav.Zoom(steps))
        {
            ShowStatus(
                steps > 0 ? "МАКСИМАЛЬНОЕ ПРИБЛИЖЕНИЕ" : "МАКСИМАЛЬНОЕ ОТДАЛЕНИЕ",
                TextDim);
            return;
        }

        ShowStatus("УРОВЕНЬ: " + UniverseMapText.Level(_nav.Level)
            + " · " + UniverseMapText.Distance(_nav.VisibleRadiusLy), Accent);
        QueueRedraw();
    }

    private void CycleTech()
    {
        _tech = _tech switch
        {
            JumpTech.Standard => JumpTech.PartialLightCheat,
            JumpTech.PartialLightCheat => JumpTech.PhysicsHack,
            _ => JumpTech.Standard,
        };
        _capability = TravelCapabilityCatalog.For(_tech).Normalized();
        _targets = Array.Empty<UniverseDestinationStatus>();
        _targetsKey = string.Empty;
        _plan = null;
        _planKey = string.Empty;
        ShowStatus(TechPreviewLabel + ": " + UniverseRouteRules.DescribeTech(_tech), Yellow);
        QueueRedraw();
    }

    private void BeginSearch()
    {
        _searchMode = true;
        _layerMode = false;
        _searchBuffer = string.Empty;
        _searchResults = Array.Empty<UniverseNode>();
        ShowStatus(EmptySearchText, Accent);
        QueueRedraw();
    }

    private void HandleSearchKey(InputEventKey key)
    {
        if (_nav is null)
        {
            return;
        }

        switch (key.PhysicalKeycode)
        {
            case Key.Escape:
                _searchMode = false;
                ShowStatus("ПОИСК ОТМЕНЁН", TextDim);
                return;
            case Key.Backspace:
                if (_searchBuffer.Length > 0)
                {
                    _searchBuffer = _searchBuffer[..^1];
                    RefreshSearch();
                }

                return;
            case Key.Enter:
            case Key.KpEnter:
                ApplySearch();
                return;
        }

        if (key.Unicode > 0 && !char.IsControl((char)key.Unicode))
        {
            if (_searchBuffer.Length < 32)
            {
                _searchBuffer += (char)key.Unicode;
                RefreshSearch();
            }
        }
    }

    private void RefreshSearch()
    {
        if (_nav is null)
        {
            return;
        }

        _searchResults = _nav.Search(_searchBuffer, SearchResultLimit);
        if (_searchResults.Count == 0)
        {
            ShowStatus(_searchBuffer.Length == 0 ? EmptySearchText : "НИЧЕГО НЕ НАЙДЕНО", TextDim);
            QueueRedraw();
            return;
        }

        UniverseNode first = _searchResults[0];
        _nav.Select(first.Id);
        if (!ContainsVisible(first.Id))
        {
            _nav.FocusOn(first.Id);
        }

        ShowStatus("НАЙДЕНО: " + UniverseMapText.Number(_searchResults.Count, "0") + " · «" + first.Name + "»", Accent);
        QueueRedraw();
    }

    private void ApplySearch()
    {
        if (_nav is null)
        {
            return;
        }

        if (_searchResults.Count == 0)
        {
            RefreshSearch();
        }

        _searchMode = false;
        if (_searchResults.Count == 0)
        {
            ShowStatus("ПОИСК: ничего не найдено", TextDim);
            return;
        }

        ShowStatus("ПЕРЕХОД К «" + _searchResults[0].Name + "»", Accent);
        QueueRedraw();
    }

    private bool ContainsVisible(string nodeId)
    {
        if (_nav is null)
        {
            return false;
        }

        IReadOnlyList<UniverseNode> visible = _nav.VisibleNodes();
        for (int i = 0; i < visible.Count; i++)
        {
            if (string.Equals(visible[i].Id, nodeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void OpenLayerMode()
    {
        _layerMode = true;
        _searchMode = false;
        _layerCursor = 0;
        QueueRedraw();
    }

    private void ProcessLayerInput()
    {
        if (_nav is null)
        {
            return;
        }

        bool keyboard = Controls.LastDevice == InputDeviceKind.KeyboardMouse;
        if ((keyboard && Controls.PressedOnce(InputAction.UiTabNext))
            || Controls.PressedOnce(InputAction.UiBack)
            || Controls.PressedOnce(InputAction.UiPause)
            || Controls.PressedOnce(InputAction.PaletteOpen))
        {
            _layerMode = false;
            QueueRedraw();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            _layerCursor = (_layerCursor + 1) % UniverseMapLayers.Catalog.Count;
            QueueRedraw();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            int count = UniverseMapLayers.Catalog.Count;
            _layerCursor = (_layerCursor - 1 + count) % count;
            QueueRedraw();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            ToggleLayerAtCursor();
        }
    }

    private void ToggleLayerAtCursor()
    {
        if (_nav is null)
        {
            return;
        }

        UniverseMapLayerInfo info = UniverseMapLayers.Catalog[_layerCursor];
        if (!info.HasData)
        {
            ShowStatus("СЛОЙ «" + info.Title + "»: заглушка, данных нет", TextDim);
            return;
        }

        if (_nav.ToggleLayer(info.Layer))
        {
            bool enabled = UniverseMapLayers.IsEnabled(_nav.Layers, info.Layer);
            ShowStatus("СЛОЙ «" + info.Title + "»: " + (enabled ? "вкл" : "выкл"), enabled ? Green : TextDim);
        }
        else
        {
            ShowStatus("НЕЛЬЗЯ СКРЫТЬ ПОСЛЕДНИЙ СЛОЙ КАРТЫ", ErrorColor);
        }

        QueueRedraw();
    }

    private void PrepareRoute()
    {
        if (_map is null || _nav?.Selected is not { } selected)
        {
            ShowStatus("ЦЕЛЬ НЕ ВЫБРАНА: выберите узел карты", ErrorColor);
            return;
        }

        if (_homeNodeId is null)
        {
            ShowStatus("ТЕКУЩИЙ УЗЕЛ НЕ ОПРЕДЕЛЁН", ErrorColor);
            return;
        }

        UniverseRoutePlan plan = UniverseRoutePlanner.Plan(_map, _homeNodeId, selected.Id, _capability, PlanOptions);
        UniverseRouteSummary summary = UniverseMapText.DescribePlan(plan);
        _preparedTargetId = selected.Id;
        _plan = plan;
        _planKey = BuildPlanKey(selected.Id);
        if (plan.IsFeasible)
        {
            ShowStatus("МАРШРУТ ПОДГОТОВЛЕН: " + summary.Headline.Replace("МОЖНО: ", string.Empty, StringComparison.Ordinal), Green);
        }
        else
        {
            ShowStatus("ЦЕЛЬ НЕДОСТУПНА: " + summary.Reason, ErrorColor);
        }

        Log.Info(
            "UniverseMap",
            $"Цель «{selected.Name}» ({selected.Id}): {(plan.IsFeasible ? "маршрут подготовлен" : plan.Message)}");
        QueueRedraw();
    }

    private void ShowStatus(string text, Color color)
    {
        _statusText = text;
        _statusColor = color;
        _statusLeft = StatusSeconds;
        QueueRedraw();
    }

    private string BuildPlanKey(string targetId)
        => (_homeNodeId ?? string.Empty) + "|" + targetId + "|" + ((int)_tech).ToString(CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------------
    // Отрисовка
    // ---------------------------------------------------------------------

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_open || _map is null || _nav is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, Size), Backdrop);
        DrawRect(PanelRect, PanelBackground);
        DrawRect(PanelRect, PanelBorder, false, PanelBorderWidth);
        DrawRect(
            new Rect2(
                PanelX + InnerBorderInset,
                PanelY + InnerBorderInset,
                PanelWidth - (2 * InnerBorderInset),
                PanelHeight - (2 * InnerBorderInset)),
            InnerBorder,
            false,
            1f);

        DrawHeader(font);
        DrawMap(font);
        DrawInfo(font);
        DrawFooter(font);
        if (_layerMode)
        {
            DrawLayerPanel(font);
        }
    }

    private void DrawHeader(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        DrawString(
            font,
            new Vector2(HeaderLeft, HeaderTitleBaseline),
            TitleText,
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            Green);
        float titleWidth = Measure(font, TitleText, TitleFontSize);

        float headerWidth = HeaderRight - HeaderLeft;
        float fixedWidth = titleWidth + HeaderNameGap + HeaderInfoGap + HeaderMinNameWidth;
        float infoMaxWidth = Mathf.Max(80f, Mathf.Min(HeaderInfoMaxWidth, headerWidth - fixedWidth));
        string infoText = FitText(font, BuildHeaderInfo(), infoMaxWidth, HeaderInfoFontSize);
        float infoWidth = Measure(font, infoText, HeaderInfoFontSize);
        float infoX = HeaderRight - infoWidth;
        DrawString(
            font,
            new Vector2(infoX, HeaderTitleBaseline - 2),
            infoText,
            HorizontalAlignment.Left,
            -1f,
            HeaderInfoFontSize,
            TextDim);

        float nameX = HeaderLeft + titleWidth + HeaderNameGap;
        float nameMaxWidth = Mathf.Max(24f, infoX - HeaderInfoGap - nameX);
        if (_searchMode)
        {
            var searchRect = new Rect2(nameX, HeaderTitleBaseline - 16, nameMaxWidth, 21);
            DrawRect(searchRect, ButtonBackground);
            DrawRect(searchRect, Yellow, false, 1f);
            string typed = _searchBuffer.Length == 0 ? "_" : _searchBuffer + "_";
            DrawString(
                font,
                new Vector2(nameX + 5, HeaderTitleBaseline),
                FitText(font, "поиск: " + typed, nameMaxWidth - 10, HeaderNameFontSize),
                HorizontalAlignment.Left,
                -1f,
                HeaderNameFontSize,
                Yellow);
        }
        else
        {
            string focusName = _nav.ViewFocus.Name;
            DrawString(
                font,
                new Vector2(nameX, HeaderTitleBaseline),
                FitText(font, "«" + focusName + "»", nameMaxWidth, HeaderNameFontSize),
                HorizontalAlignment.Left,
                -1f,
                HeaderNameFontSize,
                TextMain);
        }

        DrawLine(
            new Vector2(HeaderLeft, HeaderSeparatorY),
            new Vector2(HeaderRight, HeaderSeparatorY),
            HeaderLine,
            1f);
    }

    private string BuildHeaderInfo()
    {
        if (_nav is null)
        {
            return string.Empty;
        }

        return "ур.: " + UniverseMapText.Level(_nav.Level)
            + " · " + UniverseMapText.Distance(_nav.VisibleRadiusLy)
            + " · " + ShortTechLabel(_tech);
    }

    private static string ShortTechLabel(JumpTech tech) => tech switch
    {
        JumpTech.PartialLightCheat => "обман ×2.5",
        JumpTech.PhysicsHack => "взлом физики",
        _ => "обычный прыжок",
    };

    private string BuildBreadcrumb(UniverseNode node)
    {
        var parts = new List<string>(8);
        IReadOnlyList<UniverseNode> ancestors = _nav?.Map.GetAncestors(node) ?? Array.Empty<UniverseNode>();
        for (int i = ancestors.Count - 1; i >= 0; i--)
        {
            parts.Add(ancestors[i].Name);
        }

        parts.Add("«" + node.Name + "»");
        return string.Join(" / ", parts);
    }

    private void DrawMap(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        DrawRect(MapRect, MapBackground);
        DrawGrid();
        DrawRect(MapRect, MapBorder, false, 1f);

        UniverseMapFrame frame = _nav.CreateFrame(MapCenter.X, MapCenter.Y, MapSize);
        UniverseNode viewFocus = _nav.ViewFocus;
        Vector3D origin = viewFocus.PositionLy;

        IReadOnlyList<UniverseNode> visible = _nav.VisibleNodes();
        var points = new (UniverseNode Node, double X, double Y, double Depth, double Radius)[visible.Count];
        for (int i = 0; i < visible.Count; i++)
        {
            UniverseNode node = visible[i];
            (double x, double y, double depth) = frame.Project(node.PositionLy, origin);
            points[i] = (node, x, y, depth, UniverseMapMarkers.RadiusPixels(node, frame.PixelsPerLightYear));
        }

        DrawEdges(points);
        DrawNodes(points);
        DrawLabels(font, points);
        DrawMapChips(font);
    }

    private void DrawGrid()
    {
        float left = MapRect.Position.X + 1f;
        float right = MapRect.End.X - 1f;
        float top = MapRect.Position.Y + 1f;
        float bottom = MapRect.End.Y - 1f;

        for (int i = 1; i < GridDivisions; i++)
        {
            int gridX = MapLeft + ((MapSize * i) / GridDivisions);
            int gridY = MapTop + ((MapSize * i) / GridDivisions);
            Color color = i == GridDivisions / 2 ? CrosshairColor : GridColor;
            DrawLine(new Vector2(gridX, top), new Vector2(gridX, bottom), color, 1f);
            DrawLine(new Vector2(left, gridY), new Vector2(right, gridY), color, 1f);
        }
    }

    private void DrawEdges((UniverseNode Node, double X, double Y, double Depth, double Radius)[] points)
    {
        if (points.Length < 2)
        {
            return;
        }

        var index = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        for (int i = 0; i < points.Length; i++)
        {
            index[points[i].Node.Id] = (points[i].X, points[i].Y);
        }

        Rect2 bounds = MapRect.Grow(-MapInnerInset);
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i].Node.ParentId is not { } parentId
                || !index.TryGetValue(parentId, out (double X, double Y) parent))
            {
                continue;
            }

            var from = new Vector2((float)parent.X, (float)parent.Y);
            var to = new Vector2((float)points[i].X, (float)points[i].Y);
            // Рёбра за пределы карты не обрезаем по рамке: иначе к границе тянутся ложные лучи.
            if (!bounds.HasPoint(from) || !bounds.HasPoint(to))
            {
                continue;
            }

            DrawLine(from, to, EdgeColor, 1f);
        }
    }

    private void DrawNodes((UniverseNode Node, double X, double Y, double Depth, double Radius)[] points)
    {
        if (_nav is null)
        {
            return;
        }

        var order = new List<int>(points.Length);
        for (int i = 0; i < points.Length; i++)
        {
            order.Add(i);
        }

        order.Sort((a, b) => points[b].Depth.CompareTo(points[a].Depth));

        Rect2 bounds = MapRect.Grow(-MapInnerInset);
        for (int k = 0; k < order.Count; k++)
        {
            int i = order[k];
            UniverseNode node = points[i].Node;
            var center = new Vector2((float)points[i].X, (float)points[i].Y);
            if (!bounds.HasPoint(center))
            {
                continue;
            }

            float radius = (float)Math.Max(1.5, points[i].Radius);
            Color color = NodeColor(node);
            bool isSelected = string.Equals(node.Id, _nav.SelectedId, StringComparison.Ordinal);
            bool isFocus = string.Equals(node.Id, _nav.FocusId, StringComparison.Ordinal);
            bool isHover = string.Equals(node.Id, _hoverNodeId, StringComparison.Ordinal);
            bool isTarget = string.Equals(node.Id, _preparedTargetId, StringComparison.Ordinal);

            DrawNodeMarker(node, center, radius, color);

            if (UniverseMapLayers.IsEnabled(_nav.Layers, UniverseMapLayer.BlackHoles)
                && node.StarClass == SpectralClass.BlackHole)
            {
                DrawArc(center, radius + 3f, 0f, Mathf.Tau, 16, BlackHoleColor, 1.4f);
            }

            if (UniverseMapLayers.IsEnabled(_nav.Layers, UniverseMapLayer.Pulsars)
                && node.StarClass == SpectralClass.NeutronStar)
            {
                DrawLine(center + new Vector2(-radius - 2f, 0f), center + new Vector2(radius + 2f, 0f), PulsarColor, 1f);
                DrawLine(center + new Vector2(0f, -radius - 2f), center + new Vector2(0f, radius + 2f), PulsarColor, 1f);
            }

            if (UniverseMapLayers.IsEnabled(_nav.Layers, UniverseMapLayer.Settlements)
                && node.IsCatalogStar
                && GetSystemData(node) is { HasStation: true })
            {
                var stationPoint = center + new Vector2(radius + 3f, -radius - 2f);
                DrawRect(new Rect2(stationPoint.X - 1.5f, stationPoint.Y - 1.5f, 3f, 3f), StationColor);
            }

            if (isTarget)
            {
                DrawArc(center, radius + 5f, 0f, Mathf.Tau, 18, Green, 1.5f);
            }

            if (isHover && !isSelected)
            {
                DrawArc(center, radius + 2.5f, 0f, Mathf.Tau, 14, HoverColor, 1f);
            }

            if (isSelected)
            {
                DrawArc(center, radius + 5f, 0f, Mathf.Tau, 20, SelectionColor, 2f);
            }

            if (isFocus && !isSelected)
            {
                DrawArc(center, radius + 4f, 0f, Mathf.Tau, 18, Accent, 1.2f);
            }

            if (isFocus)
            {
                DrawLine(center + new Vector2(-radius - 7f, 0f), center + new Vector2(-radius - 3f, 0f), Accent, 1.4f);
                DrawLine(center + new Vector2(radius + 3f, 0f), center + new Vector2(radius + 7f, 0f), Accent, 1.4f);
                DrawLine(center + new Vector2(0f, -radius - 7f), center + new Vector2(0f, -radius - 3f), Accent, 1.4f);
                DrawLine(center + new Vector2(0f, radius + 3f), center + new Vector2(0f, radius + 7f), Accent, 1.4f);
            }
        }
    }

    private void DrawNodeMarker(UniverseNode node, Vector2 center, float radius, Color color)
    {
        (Color starColor, _) = PlanetVisuals.Star(node.StarClass ?? SpectralClass.G);
        switch (node.Kind)
        {
            case UniverseNodeKind.Universe:
                DrawCircle(center, radius + 1f, MarkerOutline);
                DrawCircle(center, radius, Green);
                DrawArc(center, radius + 4f, 0f, Mathf.Tau, 20, Green, 1f);
                break;
            case UniverseNodeKind.Cluster:
                DrawArc(center, radius, 0f, Mathf.Tau, 24, MarkerOutline, 3f);
                DrawArc(center, radius, 0f, Mathf.Tau, 24, color, 1.4f);
                DrawCircle(center, 1.6f, color);
                break;
            case UniverseNodeKind.LocalGroup:
                DrawArc(center, radius, 0f, Mathf.Tau, 18, MarkerOutline, 2.6f);
                DrawArc(center, radius, 0f, Mathf.Tau, 18, color, 1.2f);
                break;
            case UniverseNodeKind.Galaxy:
                DrawCircle(center, radius + 1.2f, MarkerOutline);
                DrawCircle(center, radius, color);
                DrawArc(center, radius + 2.2f, 0f, Mathf.Tau, 16, WithAlpha(color, 0.55f), 1f);
                break;
            default:
                DrawCircle(center, radius + 1f, MarkerOutline);
                DrawCircle(center, radius, starColor);
                break;
        }
    }

    private void DrawLabels(
        Font font,
        (UniverseNode Node, double X, double Y, double Depth, double Radius)[] points)
    {
        if (_nav is null)
        {
            return;
        }

        var placed = new List<Rect2>(MaxLabelCount);
        var order = new List<int>(MaxLabelCount);
        for (int i = 0; i < points.Length && order.Count < MaxLabelCount; i++)
        {
            UniverseNode node = points[i].Node;
            bool important = string.Equals(node.Id, _nav.SelectedId, StringComparison.Ordinal)
                || string.Equals(node.Id, _nav.FocusId, StringComparison.Ordinal)
                || string.Equals(node.Id, _hoverNodeId, StringComparison.Ordinal)
                || string.Equals(node.Id, _preparedTargetId, StringComparison.Ordinal);
            if (important)
            {
                order.Add(i);
            }
        }

        for (int i = 0; i < points.Length && order.Count < MaxLabelCount; i++)
        {
            if (!order.Contains(i))
            {
                order.Add(i);
            }
        }

        Rect2 clip = MapRect.Grow(-MapInnerInset);
        float minX = clip.Position.X + 1f;
        float maxX = clip.End.X - 1f;
        float minY = clip.Position.Y + 10f;
        float maxY = clip.End.Y - 4f;

        foreach (int i in order)
        {
            UniverseNode node = points[i].Node;
            var center = new Vector2((float)points[i].X, (float)points[i].Y);
            if (!clip.HasPoint(center))
            {
                continue;
            }

            float radius = (float)Math.Max(1.5, points[i].Radius);
            string text = node.Name;
            float textWidth = Measure(font, text, ChipFontSize);
            float labelX = center.X + radius + 4f;
            if (labelX + textWidth > maxX)
            {
                labelX = center.X - radius - 4f - textWidth;
            }

            labelX = Mathf.Clamp(labelX, minX, Mathf.Max(minX, maxX - textWidth));
            float labelY = Mathf.Clamp(center.Y - 4f, minY, maxY);
            var rect = new Rect2(labelX, labelY - 9f, textWidth, 12f);
            if (IsLabelBlocked(rect, placed))
            {
                continue;
            }

            placed.Add(rect);
            DrawRect(rect.Grow(1f), LabelBackdrop);
            Color color = string.Equals(node.Id, _nav.SelectedId, StringComparison.Ordinal)
                ? SelectionColor
                : string.Equals(node.Id, _nav.FocusId, StringComparison.Ordinal) ? Accent : TextMain;
            DrawString(font, new Vector2(labelX, labelY), text, HorizontalAlignment.Left, -1f, ChipFontSize, color);
        }
    }

    private static bool IsLabelBlocked(Rect2 rect, List<Rect2> placed)
    {
        Rect2 padded = rect.Grow(1f);
        for (int i = 0; i < placed.Count; i++)
        {
            if (padded.Intersects(placed[i].Grow(1f)))
            {
                return true;
            }
        }

        return false;
    }

    private void DrawMapChips(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        string selectedText = _nav.Selected is { } selected
            ? "выбрано: " + selected.Name
            : NoSelectionText;
        float maxChipWidth = MapSize - (2 * MapChipMargin) - (2 * ChipPaddingX) - (3 * ZoomButtonSize);
        selectedText = FitText(font, selectedText, Mathf.Max(60f, maxChipWidth), ChipFontSize);
        int chipWidth = Mathf.CeilToInt(Measure(font, selectedText, ChipFontSize)) + (2 * ChipPaddingX);
        var selectedChip = new Rect2(SelectedChipLeft, SelectedChipTop, chipWidth, ChipHeight);
        DrawRect(selectedChip, ChipBackground);
        DrawRect(selectedChip, WithAlpha(SelectionColor, 0.7f), false, 1f);
        DrawString(
            font,
            new Vector2(selectedChip.Position.X + ChipPaddingX, selectedChip.Position.Y + ChipBaselineOffset),
            selectedText,
            HorizontalAlignment.Left,
            -1f,
            ChipFontSize,
            SelectionColor);

        DrawMapButton(font, ZoomInButtonRect, "+");
        DrawMapButton(font, ZoomOutButtonRect, "−");
        DrawMapButton(font, LayersButtonRect, "≡");
        DrawMapButton(font, BackButtonRect, "<");

        // Наведение на цель из списка: строка «цель: ✓ 12 св. лет · 1 мин · 12 ед.» под плашкой выбора.
        if (_hoverNodeId is { } hoverId && FindTargetStatus(hoverId) is { } hoverStatus)
        {
            string hoverText = "цель: " + UniverseMapText.Status(hoverStatus);
            float maxWidth = MapSize - (2 * MapChipMargin) - (2 * ChipPaddingX);
            hoverText = FitText(font, hoverText, Mathf.Max(80f, maxWidth), ChipFontSize);
            int width = Mathf.CeilToInt(Measure(font, hoverText, ChipFontSize)) + (2 * ChipPaddingX);
            var hoverChip = new Rect2(SelectedChipLeft, SelectedChipTop + ChipHeight + 3, width, ChipHeight);
            DrawRect(hoverChip, ChipBackground);
            DrawRect(
                hoverChip,
                hoverStatus.IsReachable ? ReachableColor : UnreachableColor,
                false,
                1f);
            DrawString(
                font,
                new Vector2(hoverChip.Position.X + ChipPaddingX, hoverChip.Position.Y + ChipBaselineOffset),
                hoverText,
                HorizontalAlignment.Left,
                -1f,
                ChipFontSize,
                hoverStatus.IsReachable ? ReachableColor : UnreachableColor);
        }

        (string scaleText, int barPixels) = LayoutScaleBar(font);
        int scaleChipWidth = ChipPaddingX + barPixels + ChipGap + Mathf.CeilToInt(Measure(font, scaleText, ChipFontSize)) + ChipPaddingX;
        int scaleLeft = MapLeft + MapSize - MapChipMargin - scaleChipWidth;
        var scaleChip = new Rect2(scaleLeft, BottomChipTop, scaleChipWidth, ChipHeight);
        DrawRect(scaleChip, ChipBackground);
        DrawRect(scaleChip, WithAlpha(Accent, 0.45f), false, 1f);
        int barStartX = (int)scaleChip.Position.X + ChipPaddingX;
        int barEndX = barStartX + barPixels;
        int barY = BottomChipTop + (ChipHeight / 2) + 2;
        DrawLine(new Vector2(barStartX, barY), new Vector2(barEndX, barY), ScaleBarColor, 2f);
        DrawLine(new Vector2(barStartX, barY - 4), new Vector2(barStartX, barY + 4), ScaleBarColor, 2f);
        DrawLine(new Vector2(barEndX, barY - 4), new Vector2(barEndX, barY + 4), ScaleBarColor, 2f);
        DrawString(
            font,
            new Vector2(barEndX + ChipGap, scaleChip.Position.Y + ChipBaselineOffset),
            scaleText,
            HorizontalAlignment.Left,
            -1f,
            ChipFontSize,
            TextMain);

        float legendMaxWidth = scaleChip.Position.X - ChipGap - SelectedChipLeft - (2 * ChipPaddingX);
        string legend = FitText(font, LegendText, Mathf.Max(60f, legendMaxWidth), ChipFontSize);
        int legendWidth = Mathf.CeilToInt(Measure(font, legend, ChipFontSize)) + (2 * ChipPaddingX);
        var legendChip = new Rect2(SelectedChipLeft, BottomChipTop, legendWidth, ChipHeight);
        DrawRect(legendChip, ChipBackground);
        DrawRect(legendChip, WithAlpha(Accent, 0.45f), false, 1f);
        DrawString(
            font,
            new Vector2(legendChip.Position.X + ChipPaddingX, legendChip.Position.Y + ChipBaselineOffset),
            legend,
            HorizontalAlignment.Left,
            -1f,
            ChipFontSize,
            TextMain);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible || _nav is null)
        {
            return false;
        }

        if (ZoomInButtonRect.HasPoint(localPosition) || ZoomOutButtonRect.HasPoint(localPosition)
            || LayersButtonRect.HasPoint(localPosition) || BackButtonRect.HasPoint(localPosition))
        {
            return true;
        }

        // Режим слоёв и пустое место карты не выбирают узел: там остаётся стрелка.
        if (_layerMode || !MapRect.HasPoint(localPosition))
        {
            return false;
        }

        UniverseMapFrame frame = _nav.CreateFrame(MapCenter.X, MapCenter.Y, MapSize);
        return _nav.HitTestAt(localPosition.X, localPosition.Y, frame) is not null;
    }

    private void DrawMapButton(Font font, Rect2 rect, string label)
    {
        Vector2 mouse = GetLocalMousePosition();
        bool hover = rect.HasPoint(mouse);
        DrawRect(rect, hover ? ButtonHoverBackground : ButtonBackground);
        DrawRect(rect, hover ? Accent : WithAlpha(Accent, 0.5f), false, 1f);
        float width = Measure(font, label, 12);
        DrawString(
            font,
            new Vector2(rect.Position.X + ((rect.Size.X - width) * 0.5f), rect.Position.Y + 15f),
            label,
            HorizontalAlignment.Left,
            -1f,
            12,
            hover ? HoverColor : TextMain);
    }

    private (string Text, int BarPixels) LayoutScaleBar(Font font)
    {
        if (_nav is null)
        {
            return ("—", 8);
        }

        double pixelsPerLy = (MapSize * 0.5) / Math.Max(_nav.VisibleRadiusLy, UniverseMapFrame.MinVisibleRadiusLy);
        double units = ZoomScaleBarTargetPx / Math.Max(pixelsPerLy, 1e-12);
        double nice = NiceScaleValue(units);
        int pixels = (int)Math.Round(Math.Clamp(nice * pixelsPerLy, ZoomScaleBarMinPx, ZoomScaleBarMaxPx));
        return (UniverseMapText.Distance(nice), Mathf.Max(pixels, 4));
    }

    private static double NiceScaleValue(double raw)
    {
        if (!(raw > 0.0) || double.IsNaN(raw) || double.IsInfinity(raw))
        {
            return 1.0;
        }

        double exponent = Math.Floor(Math.Log10(raw));
        double power = Math.Pow(10.0, exponent);
        double fraction = raw / power;
        double niceFraction = fraction < 1.5 ? 1.0 : fraction < 3.5 ? 2.0 : fraction < 7.5 ? 5.0 : 10.0;
        return niceFraction * power;
    }

    private void DrawInfo(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        DrawRect(InfoRect, InfoBackground);
        DrawRect(InfoRect, InfoBorder, false, 1f);

        UniverseNode? selected = _nav.Selected;
        var blocks = new List<(string Header, List<(string Text, Color Color)> Lines)>
        {
            ("УЗЕЛ", BuildNodeLines(selected)),
            ("МАРШРУТ", BuildRouteLines(selected)),
            ("ЦЕЛИ ИЗ ТЕКУЩЕГО УЗЛА", BuildTargetLines()),
        };

        float x = InfoLeft + InfoPaddingX;
        float y = InfoFirstBaseline;
        float bottom = InfoTop + InfoHeight - InfoBottomMargin;

        for (int b = 0; b < blocks.Count; b++)
        {
            if (y > bottom)
            {
                break;
            }

            DrawString(font, new Vector2(x, y), blocks[b].Header, HorizontalAlignment.Left, -1f, SectionFontSize, Green);
            y += HeaderStep;

            List<(string Text, Color Color)> lines = blocks[b].Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                if (y > bottom)
                {
                    break;
                }

                string text = FitText(font, lines[i].Text, InfoContentWidth, BodyFontSize);
                DrawString(font, new Vector2(x, y), text, HorizontalAlignment.Left, -1f, BodyFontSize, lines[i].Color);
                y += LineStep;
            }

            y += BlockGap;
        }
    }

    private List<(string Text, Color Color)> BuildNodeLines(UniverseNode? node)
    {
        var lines = new List<(string Text, Color Color)>(8);
        if (_nav is null)
        {
            return lines;
        }

        if (node is null)
        {
            lines.Add((NoSelectionText, TextDim));
            return lines;
        }

        lines.Add((node.Name, SelectionColor));
        lines.Add(("путь: " + BuildBreadcrumb(node), TextDim));
        lines.Add(("уровень: " + UniverseMapText.Level(node.Level) + " · " + UniverseMapText.Kind(node.Kind), TextMain));

        double distance = node.DistanceTo(_nav.ViewFocusPosition);
        lines.Add(("от центра: " + UniverseMapText.Distance(distance), TextMain));

        if (node.Kind == UniverseNodeKind.Star)
        {
            StarSystemData? system = GetSystemData(node);
            string starClass = StarClassLabel(node.StarClass);
            if (system is not null)
            {
                string station = system.HasStation ? "есть" : "нет";
                lines.Add(("класс: " + starClass + " · планет: " + UniverseMapText.Number(system.PlanetCount, "0"), TextMain));
                lines.Add(("станция: " + station, system.HasStation ? ReachableColor : TextDim));
            }
            else
            {
                lines.Add(("класс: " + starClass + " · соседняя звезда", TextMain));
            }
        }
        else if (node.Kind == UniverseNodeKind.Galaxy)
        {
            GalaxyData? galaxy = GetGalaxyData(node.GalaxyIndex);
            if (galaxy is not null)
            {
                lines.Add(("систем: " + UniverseMapText.Number(galaxy.StarCount, "0") + " · " + GalaxyTypeLabel(galaxy.Type), TextMain));
                lines.Add(("ЧД в ядре: " + (galaxy.HasCentralBlackHole ? "да" : "нет"),
                    galaxy.HasCentralBlackHole ? BlackHoleColor : TextDim));
            }
        }
        else if (node.Kind == UniverseNodeKind.Cluster || node.Kind == UniverseNodeKind.LocalGroup)
        {
            lines.Add(("радиус: " + UniverseMapText.Distance(node.RadiusLy), TextMain));
        }

        if (string.Equals(node.Id, _homeNodeId, StringComparison.Ordinal))
        {
            lines.Add(("ЗДЕСЬ КОРАБЛЬ", Accent));
        }

        lines.Add(("координаты: " + UniverseMapText.Coordinates(node.PositionLy), TextDim));
        return lines;
    }

    private UniverseDestinationStatus? FindTargetStatus(string nodeId)
    {
        EnsureTargets();
        for (int i = 0; i < _targets.Count; i++)
        {
            if (string.Equals(_targets[i].NodeId, nodeId, StringComparison.Ordinal))
            {
                return _targets[i];
            }
        }

        return null;
    }

    private void EnsureTargets()
    {
        if (_map is null || _homeNodeId is null)
        {
            _targets = Array.Empty<UniverseDestinationStatus>();
            return;
        }

        string key = _homeNodeId + "|" + ((int)_tech).ToString(CultureInfo.InvariantCulture);
        if (string.Equals(key, _targetsKey, StringComparison.Ordinal))
        {
            return;
        }

        _targetsKey = key;
        _targets = UniverseRoutePlanner.Reachable(_map, _homeNodeId, _capability, 5, PlanOptions);
    }

    private List<(string Text, Color Color)> BuildRouteLines(UniverseNode? selected)
    {
        var lines = new List<(string Text, Color Color)>(6);
        if (_map is null || selected is null || _homeNodeId is null)
        {
            lines.Add(("нет цели", TextDim));
            return lines;
        }

        string key = BuildPlanKey(selected.Id);
        if (!string.Equals(key, _planKey, StringComparison.Ordinal) || _plan is null)
        {
            _planKey = key;
            _plan = UniverseRoutePlanner.Plan(_map, _homeNodeId, selected.Id, _capability, PlanOptions);
        }

        UniverseRouteSummary summary = UniverseMapText.DescribePlan(_plan);
        lines.Add((summary.Headline, summary.IsFeasible ? ReachableColor : ErrorColor));
        for (int i = 0; i < summary.Details.Count && i < 2; i++)
        {
            lines.Add((summary.Details[i], TextMain));
        }

        if (string.Equals(selected.Id, _preparedTargetId, StringComparison.Ordinal))
        {
            lines.Add(("цель подготовлена к прыжку", Green));
        }

        return lines;
    }

    private List<(string Text, Color Color)> BuildTargetLines()
    {
        var lines = new List<(string Text, Color Color)>(8);
        if (_map is null || _homeNodeId is null)
        {
            lines.Add(("нет исходного узла", TextDim));
            return lines;
        }

        EnsureTargets();
        if (_targets.Count == 0)
        {
            lines.Add(("нет доступных целей", TextDim));
            return lines;
        }

        for (int i = 0; i < _targets.Count; i++)
        {
            UniverseDestinationStatus status = _targets[i];
            bool isSelected = string.Equals(status.NodeId, _nav?.SelectedId, StringComparison.Ordinal);
            lines.Add((
                UniverseMapText.TargetLine(status),
                isSelected ? SelectionColor : status.IsReachable ? ReachableColor : UnreachableColor));
        }

        return lines;
    }

    private void DrawFooter(Font font)
    {
        DrawLine(
            new Vector2(HeaderLeft, FooterSeparatorY),
            new Vector2(HeaderRight, FooterSeparatorY),
            FooterLine,
            1f);

        (string first, string second) hints = _layerMode ? BuildLayerHints() : BuildFooterHints();
        float width = HeaderRight - HeaderLeft;
        DrawString(
            font,
            new Vector2(HeaderLeft, FooterHintBaseline),
            FitText(font, hints.first, width, FooterFontSize),
            HorizontalAlignment.Left,
            -1f,
            FooterFontSize,
            TextDim);

        if (_statusText.Length > 0)
        {
            DrawString(
                font,
                new Vector2(HeaderLeft, FooterStatusBaseline),
                FitText(font, _statusText, width, FooterFontSize),
                HorizontalAlignment.Left,
                -1f,
                FooterFontSize,
                _statusColor);
            return;
        }

        DrawString(
            font,
            new Vector2(HeaderLeft, FooterStatusBaseline),
            FitText(font, hints.second, width, FooterFontSize),
            HorizontalAlignment.Left,
            -1f,
            FooterFontSize,
            TextDim);
    }

    private (string First, string Second) BuildFooterHints()
    {
        if (Controls.LastDevice == InputDeviceKind.KeyboardMouse)
        {
            return (
                "колесо/PgUp/PgDn/+−: зум · drag: панорама · ЛКМ: выбор · двойной клик: фокус · ПКМ/Backspace: выше",
                "Tab: слои · Enter: цель · /: поиск · Q/E: поворот · R: тех · Esc: назад");
        }

        return (
            Controls.Format(
                "{pad_v}: панорама · LT/RT: зум · {confirm}: цель · {back}: назад · Y: слои"),
            Controls.Format("{confirm}: подготовить маршрут к выбранному узлу · {back}: вернуться к карте системы"));
    }

    private (string First, string Second) BuildLayerHints()
    {
        if (Controls.LastDevice == InputDeviceKind.KeyboardMouse)
        {
            return (
                "↑↓ / W S: выбор слоя · Enter: включить/выключить · Tab: закрыть список слоёв",
                "слои без данных помечены [–]: это честные заглушки, маркеров у них нет");
        }

        return (
            Controls.Format("{pad_v}: выбор слоя · {confirm}: включить/выключить · {back}: закрыть список"),
            "слои без данных помечены [–]: это честные заглушки, маркеров у них нет");
    }

    private void DrawLayerPanel(Font font)
    {
        if (_nav is null)
        {
            return;
        }

        int rows = UniverseMapLayers.Catalog.Count;
        int height = LayerPanelTitleHeight + (rows * LayerPanelRowHeight) + (LayerPanelPadding * 2);
        var rect = new Rect2(LayerPanelLeft, LayerPanelTop, LayerPanelWidth, height);
        DrawRect(rect, LayerPanelBackground);
        DrawRect(rect, WithAlpha(Accent, 0.7f), false, 1f);

        float x = rect.Position.X + LayerPanelPadding;
        float y = rect.Position.Y + LayerPanelPadding + 13f;
        DrawString(font, new Vector2(x, y), "СЛОИ КАРТЫ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
        y += LayerPanelTitleHeight - 8f;

        for (int i = 0; i < rows; i++)
        {
            UniverseMapLayerInfo info = UniverseMapLayers.Catalog[i];
            bool enabled = info.HasData && UniverseMapLayers.IsEnabled(_nav.Layers, info.Layer);
            var row = new Rect2(x - 4f, y - 12f, rect.Size.X - (2 * LayerPanelPadding) + 8f, LayerPanelRowHeight - 2f);
            if (i == _layerCursor)
            {
                DrawRect(row, LayerSelectedBackground);
                DrawRect(row, Accent, false, 1f);
            }

            string mark = info.HasData ? (enabled ? "[x]" : "[ ]") : "[–]";
            DrawString(
                font,
                new Vector2(x, y),
                mark + " " + info.Title,
                HorizontalAlignment.Left,
                -1f,
                LayerFontSize,
                info.HasData ? (enabled ? TextMain : TextDim) : TextDisabledColor);

            string note = info.HasData
                ? info.Note
                : info.Note + " " + LayerStubMark;
            DrawString(
                font,
                new Vector2(x + 108f, y),
                FitText(font, note, rect.Size.X - 118f - LayerPanelPadding, FooterFontSize),
                HorizontalAlignment.Left,
                -1f,
                FooterFontSize,
                info.HasData ? TextDim : ErrorColor);

            y += LayerPanelRowHeight;
        }
    }

    private static readonly Color TextDisabledColor = new(0.34f, 0.4f, 0.46f);

    // ---------------------------------------------------------------------
    // Данные о галактиках и системах (только чтение, кэш панели)
    // ---------------------------------------------------------------------

    private GalaxyData? GetGalaxyData(int galaxyIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount)
        {
            return null;
        }

        if (_galaxies.TryGetValue(galaxyIndex, out GalaxyCache? cached))
        {
            return cached.Data;
        }

        GalaxyData data = GalaxyGenerator.GenerateGalaxy(_worldSeed, galaxyIndex);
        _galaxies[galaxyIndex] = new GalaxyCache(data);
        return data;
    }

    private StarSystemData? GetSystemData(UniverseNode node)
    {
        if (!node.IsCatalogStar || node.GalaxyIndex < 0 || node.SystemIndex < 0)
        {
            return null;
        }

        GalaxyData? galaxy = GetGalaxyData(node.GalaxyIndex);
        if (galaxy is null)
        {
            return null;
        }

        GalaxyCache cache = _galaxies[node.GalaxyIndex];
        if (cache.Systems.TryGetValue(node.SystemIndex, out StarSystemData? cached))
        {
            return cached;
        }

        StarSystemData data = StarSystemGenerator.GenerateSystem(galaxy, node.SystemIndex);
        cache.Systems[node.SystemIndex] = data;
        return data;
    }

    // ---------------------------------------------------------------------
    // Мелкие помощники
    // ---------------------------------------------------------------------

    private Color NodeColor(UniverseNode node) => node.Kind switch
    {
        UniverseNodeKind.Universe => Green,
        UniverseNodeKind.Cluster => ClusterColor,
        UniverseNodeKind.LocalGroup => GroupColor,
        UniverseNodeKind.Galaxy => GalaxyColor,
        _ => node.StarClass == SpectralClass.BlackHole
            ? BlackHoleColor
            : node.StarClass == SpectralClass.NeutronStar ? PulsarColor : PlanetVisuals.Star(node.StarClass ?? SpectralClass.G).Color,
    };

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

    private static string StarClassLabel(SpectralClass? spectral) => spectral switch
    {
        null => "—",
        SpectralClass.NeutronStar => "нейтронная",
        SpectralClass.BlackHole => "чёрная дыра",
        SpectralClass.Binary => "двойная",
        { } value => value.ToString(),
    };

    private static string GalaxyTypeLabel(GalaxyType type) => type switch
    {
        GalaxyType.Spiral => "спиральная",
        GalaxyType.Elliptical => "эллиптическая",
        GalaxyType.Irregular => "неправильная",
        GalaxyType.Dwarf => "карликовая",
        GalaxyType.Ring => "кольцевая",
        GalaxyType.Lenticular => "линзовидная",
        GalaxyType.Peculiar => "пекулярная",
        _ => type.ToString(),
    };

    private static float Measure(Font font, string text, int size)
        => font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X;

    private static string FitText(Font font, string text, float maxWidth, int size)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        if (Measure(font, text, size) <= maxWidth)
        {
            return text;
        }

        const string Ellipsis = "…";
        int length = text.Length;
        while (length > 0 && Measure(font, text[..length] + Ellipsis, size) > maxWidth)
        {
            length--;
        }

        return length <= 0 ? Ellipsis : text[..length] + Ellipsis;
    }
}