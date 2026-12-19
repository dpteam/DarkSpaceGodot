using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Input;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.Systems.MultiStar;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Travel;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;
using GodotFileAccess = Godot.FileAccess;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная PS1-панель «Карта мироздания»: шесть уровней масштаба от вселенной до звёздных
/// систем, объёмный 3D-режим (поворот, наклон, перспектива, высота узлов) с переключением в
/// плоский 2D, плавный зум/панорама, слои и фильтры, LOD-подписи, поиск с прыжком по типу/имени,
/// закладки, маршрут с промежуточными точками, карточка объекта, мини-обзор, справка и история.
/// </summary>
/// <remarks>
/// <para>
/// Вся логика навигации, проекции, слоёв, поиска, маршрута, карточки и форматирования живёт в
/// чистом ядре <see cref="UniverseMapNavigator"/>, <see cref="UniverseMapFrame"/>,
/// <see cref="UniverseMapLayers"/> и <see cref="MapUxCardBuilder"/> и покрыта unit-тестами.
/// Панель — тонкое представление: читает карту, рисует процедурно на логическом кадре 640×480
/// шрифтом <see cref="ThemeDB.FallbackFont"/> и не мутирует мир.
/// </para>
/// <para>
/// Мышь: drag — панорама, колесо — зум с якорем под курсором, ЛКМ — выбор, двойной клик — фокус,
/// ПКМ — назад по истории, кнопки на карте. Клавиатура: WASD/стрелки, +/−, 1–6 — уровни, Tab — слои,
/// Q/E — поворот, Home/End — наклон, Z — режим 2D/3D, [ и ] — перебор видимых узлов,
/// Enter — маршрут, R — точка маршрута, F — фокус, Space — центр, B — закладка, / — поиск, X — прогноз
/// технологии, Esc — закрыть верхний слой (поиск/слои/справка), затем карту. Геймпад: D-pad/стик —
/// панорама, LT/RT — зум, LB/RB — уровни, правый стик — поворот/наклон, Share — 2D/3D,
/// D-pad ←/→ — перебор узлов, A — маршрут, X — закладка, Y — слои, B — назад,
/// R3 — фокус, L3 — центр, Back/View — справка. Тач: drag/тап.
/// </para>
/// </remarks>
public partial class UniverseMapPanel : Control, IUiHandTarget
{
    /// <summary>Хост просит закрыть панель (Esc, кнопка «назад», отпускание вне карты).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    /// <summary>Игрок подтвердил полёт к выбранной цели: заказ на полёт для хоста/полёта.</summary>
    public event Action<NavigationIntent>? TravelRequested;

    /// <summary>Игрок открыл список посещённых мест и возврата (клавиша I / кнопка).</summary>
    public event Action? VisitedPlacesRequested;

    /// <summary>Сцена панели для загрузки из кода.</summary>
    public const string ScenePath = "res://src/UI/Menus/UniverseMapPanel.tscn";

    // ---------------------------------------------------------------------
    // Тексты интерфейса
    // ---------------------------------------------------------------------

    private const string TitleText = "КАРТА МИРОЗДАНИЯ";
    private const string LegendText = "◎ скопление  ● галактика  · звезда  ◉ ЧД  ✳ пульсар  ▣ станция  ◆ закладка";
    private const string NoSelectionText = "выбрано: —";
    private const string EmptySearchText = "поиск: введите имя, id или тип (звезда:, галактика:)";
    private const string TechPreviewLabel = "прогноз технологии";
    private const string PreferencesPath = "user://universe_map_ux.json";

    // ---------------------------------------------------------------------
    // Геометрия логического кадра 640x480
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
    private const int HeaderInfoMaxWidth = 300;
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
    private const int InfoFirstBaselineOffset = 17;
    private const int InfoBottomMargin = 7;
    private const int LineStep = 14;
    private const int HeaderStep = 15;
    private const int BlockGap = 2;

    private const int InfoFirstBaseline = InfoTop + InfoFirstBaselineOffset;
    private const int InfoContentWidth = InfoWidth - (2 * InfoPaddingX);

    private const int FooterSeparatorY = 423;
    private const int FooterHintBaseline = 436;
    private const int FooterHintBaselineSecond = 448;
    private const int FooterStatusBaseline = 462;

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
    private const int MapButtonCount = 7;

    private const int MiniMapWidth = 66;
    private const int MiniMapHeight = 76;
    private const int MiniMapRadius = 56;

    private const int LayerPanelLeft = MapLeft + 8;
    private const int LayerPanelTop = MapTop + 38;
    private const int LayerPanelWidth = 356;
    private const int LayerPanelRowHeight = 20;
    private const int LayerPanelPadding = 10;
    private const int LayerPanelTitleHeight = 20;

    private const int HelpLeft = 30;
    private const int HelpTop = 52;
    private const int HelpWidth = 580;
    private const int HelpHeight = 366;

    // ---------------------------------------------------------------------
    // Размеры шрифтов (не меньше 10-11 px, иначе PS1-пикселизация съедает текст)
    // ---------------------------------------------------------------------

    private const int TitleFontSize = 17;
    private const int HeaderNameFontSize = 15;
    private const int HeaderInfoFontSize = 11;
    private const int SectionFontSize = 13;
    private const int BodyFontSize = 12;
    private const int FooterFontSize = 11;
    private const int ChipFontSize = 11;
    private const int LayerFontSize = 12;
    private const int HelpFontSize = 11;
    private const int HelpSmallFontSize = 10;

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
    private const int MaxLabelCount = 12;
    private const float SmoothZoomSharpness = 18.0f;
    private const float SmoothPanSharpness = 26.0f;
    private const int SearchBufferMaxLength = 32;
    private const int BackdropStarCount = 90;
    private const int BackdropBlobCount = 4;
    private const float AnalogZoomPressThreshold = 0.5f;
    private const float AnalogRotateThreshold = 0.18f;
    private const double AnalogRotateYawSpeed = 95.0;
    private const double AnalogRotatePitchSpeed = 60.0;

    // ---------------------------------------------------------------------
    // Палитра (производная от PsxMenuTheme)
    // ---------------------------------------------------------------------

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.82f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color PanelBorder = PsxMenuTheme.Green;
    private static readonly Color InnerBorder = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLine = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLine = new(0.49f, 0.99f, 0f, 0.35f);
    private static readonly Color MapBackground = new(0.005f, 0.008f, 0.018f, 0.97f);
    private static readonly Color MapBorder = new(0f, 0.9f, 0.9f, 0.5f);
    private static readonly Color InfoBackground = new(0.022f, 0.03f, 0.05f, 0.96f);
    private static readonly Color InfoBorder = new(0f, 0.9f, 0.9f, 0.4f);
    private static readonly Color GridColor = new(0.2f, 0.3f, 0.45f, 0.1f);
    private static readonly Color RingColor = new(0.22f, 0.36f, 0.55f, 0.12f);
    private static readonly Color CrosshairColor = new(0.2f, 0.3f, 0.45f, 0.18f);
    private static readonly Color EdgeColor = new(0.3f, 0.4f, 0.55f, 0.22f);
    private static readonly Color EdgeHighlight = new(0.45f, 0.7f, 0.9f, 0.4f);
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
    private static readonly Color LabelBackdrop = new(0.005f, 0.012f, 0.028f, 0.78f);
    private static readonly Color ChipBackground = new(0.01f, 0.016f, 0.03f, 0.92f);
    private static readonly Color ScaleBarColor = new(0.75f, 0.82f, 0.9f, 1f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.92f);
    private static readonly Color ButtonHoverBackground = new(0.05f, 0.12f, 0.16f, 0.95f);
    private static readonly Color LayerPanelBackground = new(0.01f, 0.016f, 0.03f, 0.97f);
    private static readonly Color LayerSelectedBackground = new(0f, 0.9f, 0.9f, 0.18f);
    private static readonly Color RouteColor = new(1f, 0.78f, 0.28f, 0.95f);
    private static readonly Color RoutePreparedColor = new(0.4f, 1f, 0.8f, 0.95f);
    private static readonly Color RouteDeniedColor = new(1f, 0.42f, 0.36f, 0.8f);
    private static readonly Color FogColor = new(0.32f, 0.4f, 0.55f, 0.5f);
    private static readonly Color BookmarkNoteColor = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Color BookmarkResourceColor = new(0.4f, 1f, 0.75f, 1f);
    private static readonly Color BookmarkDangerColor = new(1f, 0.42f, 0.36f, 1f);
    private static readonly Color BookmarkInterestingColor = new(0f, 0.9f, 0.9f, 1f);
    private static readonly Color TextDisabledColor = new(0.34f, 0.4f, 0.46f);

    private static readonly Rect2 PanelRect = new(PanelX, PanelY, PanelWidth, PanelHeight);
    private static readonly Rect2 MapRect = new(MapLeft, MapTop, MapSize, MapSize);
    private static readonly Rect2 InfoRect = new(InfoLeft, InfoTop, InfoWidth, InfoHeight);
    private static readonly Rect2 HelpRect = new(HelpLeft, HelpTop, HelpWidth, HelpHeight);
    private static readonly Rect2 MiniMapRect = new(MapLeft + 6, BottomChipTop - 6 - MiniMapHeight, MiniMapWidth, MiniMapHeight);
    private static readonly Vector2 MapCenter = new(MapLeft + (MapSize * 0.5f), MapTop + (MapSize * 0.5f));

    private static readonly Rect2 ZoomInButtonRect = new(
        MapLeft + MapSize - MapChipMargin - (MapButtonCount * ZoomButtonSize) - ((MapButtonCount - 1) * ZoomButtonGap),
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
    private static readonly Rect2 HelpButtonRect = new(
        LayersButtonRect.Position.X + ZoomButtonSize + ZoomButtonGap,
        ZoomButtonTop,
        ZoomButtonSize,
        ZoomButtonSize);
    private static readonly Rect2 CenterButtonRect = new(
        HelpButtonRect.Position.X + ZoomButtonSize + ZoomButtonGap,
        ZoomButtonTop,
        ZoomButtonSize,
        ZoomButtonSize);
    private static readonly Rect2 BackButtonRect = new(
        CenterButtonRect.Position.X + ZoomButtonSize + ZoomButtonGap,
        ZoomButtonTop,
        ZoomButtonSize,
        ZoomButtonSize);
    private static readonly Rect2 VisitedButtonRect = new(
        BackButtonRect.Position.X + ZoomButtonSize + ZoomButtonGap,
        ZoomButtonTop,
        ZoomButtonSize,
        ZoomButtonSize);
    private const int LayerRowCount = 14;

    private static readonly Rect2 LayerPanelRect = new(
        LayerPanelLeft,
        LayerPanelTop,
        LayerPanelWidth,
        LayerPanelTitleHeight + (LayerRowCount * LayerPanelRowHeight) + (LayerPanelPadding * 2));

    private static readonly UniverseRoutePlannerOptions PlanOptions = new()
    {
        MaxExpandedNodes = 512,
        MaxJumpsPerLeg = 64,
    };

    private static readonly MapUxSearchOptions SearchOptions = new() { MaxResults = SearchResultLimit };

    private sealed class GalaxyCache
    {
        public GalaxyCache(GalaxyData data)
        {
            Data = data;
        }

        public GalaxyData Data { get; }

        public Dictionary<int, StarSystemData> Systems { get; } = new();
    }

    // ---------------------------------------------------------------------
    // Состояние
    // ---------------------------------------------------------------------

    private readonly Dictionary<int, GalaxyCache> _galaxies = new();

    // Кэш производного слоя кратных систем: сводка строится один раз на узел, а не каждый кадр.
    private readonly Dictionary<string, MultiStarMapInfo> _multiStarCards = new();
    private readonly MapUxHistory _history = new();
    private readonly List<string> _waypoints = new();
    private MapUxPreferences _preferences = new();
    private HashSet<string>? _knownIds;
    private MapUxBackdrop.MapUxBackdropField? _backdrop;
    private UniverseMap? _map;
    private UniverseMapNavigator? _nav;
    private UniverseNode? _homeNode;
    private ulong _worldSeed;
    private int _homeGalaxyIndex;
    private int _homeSystemIndex;
    private string? _homeNodeId;
    private JumpTech _tech = JumpTech.Standard;
    private TravelCapability _capability = TravelCapabilityCatalog.Starter;
    private TravelProgress? _travelProgress;
    private TravelUnlockStatus? _unlockStatus;
    private JumpTech _unlockedTech = JumpTech.PhysicsHack;
    private IReadOnlyList<UniverseDestinationStatus> _targets = Array.Empty<UniverseDestinationStatus>();
    private string _targetsKey = string.Empty;
    private MapUxFilter _filters = MapUxFilters.Default;
    private MapUxRouteResult? _routeResult;
    private string _routeKey = string.Empty;
    private MapUxRouteResult? _previewRoute;
    private string _previewKey = string.Empty;
    private readonly MapUxOverlayStack _overlays = new();
    private bool _open;
    private Vector2 _pointer = new(-1f, -1f);
    private int _layerCursor;
    private string _searchBuffer = string.Empty;
    private IReadOnlyList<MapUxSearchResult> _searchResults = Array.Empty<MapUxSearchResult>();
    private int _searchIndex;
    private string? _hoverNodeId;
    private string? _preparedTargetId;
    private string _statusText = string.Empty;
    private Color _statusColor = Green;
    private float _statusLeft;
    private bool _dragging;
    private float _dragTravel;
    private bool _closeRequested;
    private float _animTime;
    private double _viewRadius = UniverseMapConfig.LocalStarsZoomLy;
    private double _viewPanX;
    private double _viewPanY;
    private int _lastTriggerZoomDirection;
    private double _triggerZoomTimer;
    private AttractorLayer? _attractors;
    private AttractorSaveState _attractorState = new();
    private int _selectedAttractorOrdinal;
    private IReadOnlyList<AttractorSearchResult> _attractorResults = Array.Empty<AttractorSearchResult>();
    private bool _creativeMode;
    private NavigationTarget? _flightTarget;
    private TravelPlan? _flightPlan;
    private TravelGateReport? _flightGates;
    private string _flightPlanKey = string.Empty;
    private double _currentFuel = double.NaN;
    private double _shipGameTime;
    private NavigationCurrentSystem? _currentSystemContext;
    private VisitedPlaceLedger? _visitedLedger;
    private bool _showVisited = true;
    private bool _suppressed;
    private static readonly Color VisitedColor = new(0.35f, 0.95f, 1f, 1f);
    private static readonly Color ReturnPinColor = new(1f, 0.55f, 0.85f, 1f);

    /// <summary>Последний рассчитанный план полёта к выбранной цели (для отладки/визуального прогона).</summary>
    public TravelPlan? FlightPlan => _flightPlan;

    /// <summary>Гейты последнего плана полёта (или <see langword="null"/> в демо-режиме).</summary>
    public TravelGateReport? FlightGates => _flightGates;

    /// <summary>Журнал посещённых мест, переданный панели (или <see langword="null"/>).</summary>
    public VisitedPlaceLedger? VisitedPlaces => _visitedLedger;

    /// <summary>Ввод панели временно подавлен (например, поверх открыт список посещённых мест).</summary>
    public bool InputSuppressed => _suppressed;

    /// <summary>Передаёт журнал посещённых мест для меток на карте и быстрого возврата.</summary>
    /// <param name="ledger">Журнал или <see langword="null"/>.</param>
    public void SetVisitedPlaces(VisitedPlaceLedger? ledger)
    {
        _visitedLedger = ledger;
        QueueRedraw();
    }

    /// <summary>Подавляет/возобновляет обработку ввода панели (пока поверх открыт дочерний список).</summary>
    /// <param name="suppressed">Подавить ввод.</param>
    public void SetInputSuppressed(bool suppressed)
    {
        _suppressed = suppressed;
    }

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

    /// <summary>Режим выбора слоёв и фильтров открыт.</summary>
    public bool LayerModeOpen => LayerMode;

    /// <summary>Режим ввода строки поиска открыт.</summary>
    public bool SearchModeOpen => SearchMode;

    /// <summary>Экран справки и легенды открыт.</summary>
    public bool HelpModeOpen => HelpMode;

    /// <summary>Верхний слой панели (карта, поиск, слои или справка).</summary>
    public MapUxOverlay Overlay => _overlays.Current;

    private bool SearchMode => _overlays.SearchOpen;

    private bool LayerMode => _overlays.LayersOpen;

    private bool HelpMode => _overlays.HelpOpen;

    /// <summary>Текущий текст поиска.</summary>
    public string SearchText => _searchBuffer;

    /// <summary>Текущий набор фильтров/слоёв.</summary>
    public MapUxFilter Filters => _filters;

    /// <summary>Точки маршрута в порядке посещения (только чтение).</summary>
    public IReadOnlyList<string> Waypoints => _waypoints;

    /// <summary>Текущий результат цепочки маршрута (или <see langword="null"/>).</summary>
    public MapUxRouteResult? RouteResult => _routeResult;

    /// <summary>Итоговый текст последнего действия (для подсказки в футере).</summary>
    public string StatusText => _statusText;

    /// <summary>Текущие закладки и настройки карты (для отладки и тестов).</summary>
    public MapUxPreferences Preferences => _preferences;

    /// <summary>Слой инвертированных галактик «Аттракторы» или <see langword="null"/> до открытия карты.</summary>
    public AttractorLayer? Attractors => _attractors;

    /// <summary>Выбранный Аттрактор (знаковый индекс −1…−256) или <see langword="null"/>.</summary>
    public int? SelectedAttractorIndex => _selectedAttractorOrdinal > 0 ? -_selectedAttractorOrdinal : null;

    /// <summary>Активен ли креативный/хаотичный режим Аттракторов.</summary>
    public bool AttractorCreativeMode => _creativeMode;

    /// <summary>Состояние Аттракторов (прогресс Архитектора, рекорды, ачивки).</summary>
    public AttractorSaveState AttractorState => _attractorState;

    /// <summary>Задаёт прогресс Архитектора для проверки допуска к Аттракторам.</summary>
    /// <param name="progress">Прогресс Архитектора.</param>
    public void SetArchitectProgress(ArchitectProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        _attractorState.SetArchitectProgress(progress);
        QueueRedraw();
    }

    /// <summary>Задаёт состояние Аттракторов (нормализуется под текущий мировой сид).</summary>
    /// <param name="state">Состояние или <see langword="null"/> для сброса.</param>
    public void SetAttractorState(AttractorSaveState? state)
    {
        if (state is null)
        {
            _attractorState = new AttractorSaveState { WorldSeed = _worldSeed };
        }
        else
        {
            _attractorState = state.Normalize(_worldSeed, out _);
        }

        _creativeMode = _attractorState.Mode == AttractorMode.Creative;
        QueueRedraw();
    }

    /// <summary>Включает/выключает креативный хаос Аттракторов (гейт снимается, сейв безопасен).</summary>
    /// <param name="creative">Креативный режим.</param>
    public void SetCreativeMode(bool creative)
    {
        _creativeMode = creative;
        _attractorState.SetCreativeMode(creative);
        if (creative && !MapUxFilters.IsEnabled(_filters, MapUxFilter.Attractors))
        {
            // В креативе слой Аттракторов включён сразу: любую инвертированную галактику
            // можно выбрать кликом и перейти без гейта Архитектора.
            _filters = MapUxFilters.Toggle(_filters, MapUxFilter.Attractors);
        }

        ShowStatus(creative ? AttractorCreativePolicy.Banner : "АТТРАКТОРЫ: ХАРДКОР · уровень Архитектора", creative ? Yellow : ErrorColor);
        QueueRedraw();
    }

    /// <summary>Профиль путешествий, переданный панели (или <see langword="null"/>).</summary>
    public TravelProgress? TravelProgress => _travelProgress;

    /// <summary>Состояние анлока технологий для карточки/футера (или <see langword="null"/>).</summary>
    public TravelUnlockStatus? UnlockStatus => _unlockStatus;

    /// <summary>
    /// Передаёт профиль путешествий: карта берёт текущую технологию, топливо и анлоки из него,
    /// а не из свободного прогноза. <see langword="null"/> возвращает демо-режим (все технологии).
    /// </summary>
    /// <param name="progress">Профиль путешествий или <see langword="null"/>.</param>
    public void SetTravelProgress(TravelProgress? progress)
    {
        if (progress is null)
        {
            _travelProgress = null;
            _unlockStatus = null;
            _unlockedTech = JumpTech.PhysicsHack;
            QueueRedraw();
            return;
        }

        TravelProgress normalized = progress.Normalized(_worldSeed == 0UL ? progress.WorldSeed : _worldSeed, out _);
        _travelProgress = normalized;
        _unlockStatus = TravelProgression.Evaluate(normalized);
        _unlockedTech = normalized.UnlockedTech;
        _tech = normalized.Tech;
        _capability = normalized.Capability;
        _currentFuel = normalized.Fuel;
        InvalidateFlightCache();
        QueueRedraw();
    }

    /// <summary>Включает слой «Аттракторы» (без выключения остальных слоёв).</summary>
    /// <returns><see langword="true"/>, если слой теперь включён.</returns>
    public bool EnsureAttractorLayer()
    {
        if (!MapUxFilters.IsEnabled(_filters, MapUxFilter.Attractors))
        {
            _filters = MapUxFilters.Toggle(_filters, MapUxFilter.Attractors);
            _preferences.Filters = _filters;
        }

        return MapUxFilters.IsEnabled(_filters, MapUxFilter.Attractors);
    }

    /// <summary>Выбирает Аттрактор по знаковому индексу (включает слой при необходимости).</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns><see langword="true"/>, если индекс корректен и узел выбран.</returns>
    public bool SelectAttractor(int signedIndex)
    {
        if (_attractors is null || !AttractorIndex.TryFromSigned(signedIndex, out AttractorIndex index))
        {
            return false;
        }

        EnsureAttractorLayer();
        _selectedAttractorOrdinal = index.Ordinal;
        ShowAttractorStatus(_attractors.FindByOrdinal(index.Ordinal)!);
        QueueRedraw();
        return true;
    }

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
    /// <param name="currentFuel">Текущее топливо корабля или <see langword="null"/> (проверять только бак).</param>
    /// <param name="gameTime">Игровое время для детерминированного id заказа.</param>
    /// <param name="creativeMode">Включить креативный режим карты (бесплатный/мгновенный маршрут).</param>
    /// <param name="travelProgress">Профиль путешествий (технология/топливо/анлоки) или <see langword="null"/>.</param>
    public void Open(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        JumpTech tech = JumpTech.Standard,
        double? currentFuel = null,
        double gameTime = 0.0,
        bool creativeMode = false,
        TravelProgress? travelProgress = null)
    {
        _worldSeed = worldSeed;
        _homeGalaxyIndex = galaxyIndex;
        _homeSystemIndex = systemIndex;
        _tech = tech;
        _capability = TravelCapabilityCatalog.For(tech).Normalized();
        _currentFuel = currentFuel ?? double.NaN;
        if (travelProgress is not null)
        {
            SetTravelProgress(travelProgress);
        }
        _shipGameTime = gameTime;
        _currentSystemContext = null;
        _suppressed = false;

        if (_map is null || _map.WorldSeed != worldSeed)
        {
            _map = new UniverseMap(worldSeed);
            _galaxies.Clear();
        }

        _backdrop = MapUxBackdrop.Generate(worldSeed, BackdropStarCount, BackdropBlobCount);
        if (_attractors is null || _attractors.WorldSeed != worldSeed)
        {
            _attractors = new AttractorLayer(worldSeed);
            _attractorState = new AttractorSaveState { WorldSeed = worldSeed };
        }

        _attractorState = _attractorState.Normalize(worldSeed, out _);
        if (creativeMode)
        {
            _attractorState.SetCreativeMode(true);
        }

        _creativeMode = _attractorState.Mode == AttractorMode.Creative;
        _flightTarget = null;
        _flightPlan = null;
        _flightPlanKey = string.Empty;
        _selectedAttractorOrdinal = 0;
        _attractorResults = Array.Empty<AttractorSearchResult>();
        _knownIds = null;
        _homeNode = _map.GetSystem(galaxyIndex, systemIndex);
        _homeNodeId = _homeNode?.Id ?? _map.Root.Id;

        LoadPreferences(worldSeed);
        _filters = _preferences.Filters;
        _nav = new UniverseMapNavigator(_map, _homeNodeId, UniverseMapConfig.LocalStarsZoomLy);
        _nav.SetLayers(MapUxFilters.ToLayers(_filters));
        _nav.SetOrientation(_preferences.YawDegrees, _preferences.PitchDegrees);
        _nav.SetViewMode(_preferences.ViewMode);
        _nav.Select(_homeNodeId);
        _preparedTargetId = null;
        _waypoints.Clear();
        _routeResult = null;
        _routeKey = string.Empty;
        _previewRoute = null;
        _previewKey = string.Empty;
        _history.Reset();
        RecordHistoryNow();
        _overlays.Reset();
        _layerCursor = 0;
        _searchBuffer = string.Empty;
        _searchResults = Array.Empty<MapUxSearchResult>();
        _attractorResults = Array.Empty<AttractorSearchResult>();
        _searchIndex = 0;
        _hoverNodeId = null;
        _targets = Array.Empty<UniverseDestinationStatus>();
        _targetsKey = string.Empty;
        _closeRequested = false;
        _dragging = false;
        _dragTravel = 0f;
        _animTime = 0f;
        _viewRadius = _nav.VisibleRadiusLy;
        _viewPanX = 0.0;
        _viewPanY = 0.0;
        _pointer = new Vector2(-1f, -1f);
        _lastTriggerZoomDirection = 0;
        _triggerZoomTimer = 0.0;
        _open = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        SetProcess(true);

        // Панель открывается той же клавишей Tab, которая в карте системы означает «слои»:
        // ждём отпускания, иначе первый кадр открыл бы список слоёв сам.
        Controls.RequireRelease(InputAction.UiTabNext);
        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        Controls.RequireRelease(InputAction.GuideToggle);
        Controls.RequireRelease(InputAction.PaletteOpen);
        Controls.RequireRelease(InputAction.MissionAbandon);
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

    /// <summary>
    /// Задаёт множество известных (исследованных) узлов для тумана «неизвестное».
    /// <see langword="null"/> — все узлы считаются известными (режим демо/без интеграции).
    /// </summary>
    /// <param name="knownNodeIds">Идентификаторы известных узлов или <see langword="null"/>.</param>
    public void SetKnownNodes(IEnumerable<string>? knownNodeIds)
    {
        if (knownNodeIds is null)
        {
            _knownIds = null;
            QueueRedraw();
            return;
        }

        _knownIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? id in knownNodeIds)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                _knownIds.Add(id.Trim());
            }
        }

        QueueRedraw();
    }

    /// <summary>Закрывает панель и снимает модальность.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        SavePreferences();
        _open = false;
        _overlays.Reset();
        _dragging = false;
        _suppressed = false;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        QueueRedraw();
    }

    /// <summary>
    /// Обрабатывает клавиатуру и геймпад панели (действия через <see cref="Controls"/>).
    /// </summary>
    /// <returns><see langword="true"/>, если хост должен закрыть панель (Esc на корне карты).</returns>
    /// <remarks>
    /// Порядок единый для всех устройств: сначала Esc/B закрывает только верхний слой (поиск, слои,
    /// справка), затем саму карту. Один нажатый Esc никогда не закрывает два слоя и не оставляет
    /// режим «включённым» после серии открытий, потому что состояние слоёв живёт в
    /// <see cref="MapUxOverlayStack"/>, а не в трёх независимых флагах.
    /// </remarks>
    public bool ProcessInput()
    {
        if (!_open || _nav is null || _suppressed)
        {
            return false;
        }

        // Верхний слой: Esc/B/P закрывают ровно один уровень.
        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            return CloseTopLayer();
        }

        if (SearchMode)
        {
            // Ввод строки поиска: текст, Enter, Backspace и ↑↓ — в _Input (там же курсор ввода).
            return false;
        }

        if (HelpMode)
        {
            if (Controls.PressedOnce(InputAction.UiConfirm)
                || Controls.PressedOnce(InputAction.GuideToggle)
                || Controls.PressedOnce(InputAction.PaletteOpen))
            {
                CloseTopMode();
            }

            return false;
        }

        if (LayerMode)
        {
            ProcessLayerInput();
            return false;
        }

        bool keyboard = Controls.LastDevice == InputDeviceKind.KeyboardMouse;

        // Tab — слои на клавиатуре и переход по уровням на геймпаде (RB/LB).
        if (keyboard && Controls.PressedOnce(InputAction.UiTabNext))
        {
            OpenLayerMode();
            return false;
        }

        if (keyboard && Controls.PressedOnce(InputAction.GuideToggle))
        {
            ToggleHelp();
            return false;
        }

        if (!keyboard && Controls.PressedOnce(InputAction.GuideToggle))
        {
            OpenLayerMode();
            return false;
        }

        if (!keyboard && Controls.PressedOnce(InputAction.PaletteOpen))
        {
            ToggleHelp();
            return false;
        }

        if (!keyboard && Controls.PressedOnce(InputAction.UiTabNext))
        {
            LevelAdjacent(1);
        }
        else if (!keyboard && Controls.PressedOnce(InputAction.UiTabPrev))
        {
            LevelAdjacent(-1);
        }

        if (keyboard)
        {
            if (Controls.PressedOnce(InputAction.UiPageUp))
            {
                ZoomBy(1);
            }
            else if (Controls.PressedOnce(InputAction.UiPageDown))
            {
                ZoomBy(-1);
            }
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
            PanView(panX, panY);
            QueueRedraw();
        }

        if (!keyboard && Controls.PressedOnce(InputAction.MissionAbandon))
        {
            TryFlySelected(false);
            return false;
        }

        if (!keyboard && Controls.PressedOnce(InputAction.FlightChat))
        {
            FocusSelected();
        }

        if (!keyboard && Controls.PressedOnce(InputAction.ShipInterior))
        {
            CenterView();
        }

        // Геймпад: Share — 2D/3D, D-pad ←/→ — перебор видимых узлов. Левая/правая
        // панорама остаётся на стике, поэтому D-pad влево/вправо больше не дублирует её
        // и отдан выбору — на карте это удобнее, чем «пустой» повтор панорамы.
        if (!keyboard && Controls.PressedOnce(InputAction.FlightView))
        {
            ToggleViewMode();
            return false;
        }

        if (!keyboard && Controls.PressedOnce(InputAction.FlightAutonav))
        {
            CycleSelectionOnScreen(-1);
        }

        if (!keyboard && Controls.PressedOnce(InputAction.MapToggle))
        {
            CycleSelectionOnScreen(1);
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            TryFlySelected(false);
            return false;
        }

        if (keyboard && Controls.PressedOnce(InputAction.MapSetTarget))
        {
            PrepareRoute();
        }

        return false;
    }

    /// <summary>
    /// Шаг «назад» по слоям: закрывает верхний слой, а с карты — просит закрыть панель.
    /// </summary>
    /// <returns><see langword="true"/>, если панель нужно закрыть.</returns>
    private bool CloseTopLayer()
    {
        MapUxBackResult result = _overlays.Back();
        if (result.ClosePanel)
        {
            return true;
        }

        ShowStatus(
            result.Closed switch
            {
                MapUxOverlay.Search => "ПОИСК ОТМЕНЁН",
                MapUxOverlay.Layers => "СЛОИ: закрыто",
                MapUxOverlay.Help => "СПРАВКА ЗАКРЫТА",
                _ => "КАРТА МИРОЗДАНИЯ",
            },
            TextDim);
        if (result.Closed == MapUxOverlay.Search)
        {
            // Незавершённый ввод больше не «висит» на карте: следующая буква не продолжила бы поиск.
            _searchBuffer = string.Empty;
            _searchResults = Array.Empty<MapUxSearchResult>();
            _attractorResults = Array.Empty<AttractorSearchResult>();
            _searchIndex = 0;
        }

        QueueRedraw();
        return false;
    }

    /// <summary>Закрывает верхний режим (поиск/слои/справка), оставляя карту открытой.</summary>
    /// <returns><see langword="true"/>, если режим был закрыт.</returns>
    private bool CloseTopMode()
    {
        if (!_overlays.Close())
        {
            return false;
        }

        QueueRedraw();
        return true;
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
        // Карта мироздания — панель кадра 640×480: центрируем её в логическом viewport.
        UiDesignFrame.Apply(this);

        if (!_open)
        {
            return;
        }

        double dt = Math.Max(0.0, delta);
        _animTime = (_animTime + (float)dt) % 3600f;

        if (_statusLeft > 0f)
        {
            _statusLeft = Mathf.Max(0f, _statusLeft - (float)delta);
            if (_statusLeft <= 0f)
            {
                _statusText = string.Empty;
            }
        }

        UpdateSmoothView(dt);
        ProcessAnalogControls(dt);

        // Панель сама читает клавиатуру и геймпад: хост только открывает/закрывает её и блокирует полёт.
        if (ProcessInput())
        {
            RequestClose();
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Ввод панели читается в <c>_Input</c>, а не в <c>_GuiInput</c>: панель — полноэкранный модальный
    /// слой, и так клики не теряются из-за <c>MouseFilter</c>, наложенных Control-ов (кнопок демо-сцены,
    /// HUD-оверлеев) и порядка сортировки GUI. Позиция мыши берётся в локальных координатах панели.
    /// </remarks>
    public override void _Input(InputEvent @event)
    {
        if (!_open || _nav is null || _suppressed)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton button:
                _pointer = ToLocal(button.Position);
                HandleMouseButton(button);
                GetViewport().SetInputAsHandled();
                return;
            case InputEventMouseMotion motion:
                _pointer = ToLocal(motion.Position);
                HandlePointerMotion(_pointer, motion.Relative);
                GetViewport().SetInputAsHandled();
                return;
            case InputEventScreenTouch touch:
                _pointer = ToLocal(touch.Position);
                HandleTouch(_pointer, touch.Pressed);
                GetViewport().SetInputAsHandled();
                return;
            case InputEventScreenDrag drag:
                _pointer = ToLocal(drag.Position);
                HandlePointerMotion(_pointer, drag.Relative);
                GetViewport().SetInputAsHandled();
                return;
        }

        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (SearchMode)
        {
            HandleSearchKey(key);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (HelpMode)
        {
            // Enter/Esc/H/F1 — действия Controls (их обрабатывает ProcessInput), здесь только
            // клавиши без действия: «/» и «?» переключают справку.
            if (key.PhysicalKeycode == Key.Slash)
            {
                CloseTopMode();
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        if (LayerMode)
        {
            if (key.PhysicalKeycode == Key.Backspace)
            {
                CloseTopMode();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (TryGetDigit(key.PhysicalKeycode, out int row))
            {
                if (row >= 1 && row <= LayerRowCount)
                {
                    _layerCursor = row - 1;
                    ToggleLayerAtCursor();
                }

                GetViewport().SetInputAsHandled();
            }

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
            case Key.Home:
                _nav.RotateBy(0.0, RotateStepDegrees);
                QueueRedraw();
                GetViewport().SetInputAsHandled();
                break;
            case Key.End:
                _nav.RotateBy(0.0, -RotateStepDegrees);
                QueueRedraw();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Z:
                ToggleViewMode();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Bracketleft:
                CycleSelectionOnScreen(-1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Bracketright:
                CycleSelectionOnScreen(1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.R:
                if (key.ShiftPressed)
                {
                    RemoveLastWaypoint();
                }
                else
                {
                    AddWaypointSelected();
                }

                GetViewport().SetInputAsHandled();
                break;
            case Key.X:
                CycleTech();
                GetViewport().SetInputAsHandled();
                break;
            case Key.F:
                FocusSelected();
                GetViewport().SetInputAsHandled();
                break;
            case Key.B:
                if (key.ShiftPressed)
                {
                    CycleBookmarkKind();
                }
                else
                {
                    ToggleBookmark();
                }

                GetViewport().SetInputAsHandled();
                break;
            case Key.C:
                ClearRoute();
                GetViewport().SetInputAsHandled();
                break;
            case Key.L:
                ToggleLabels();
                GetViewport().SetInputAsHandled();
                break;
            case Key.G:
                ToggleAttractorLayer();
                GetViewport().SetInputAsHandled();
                break;
            case Key.V:
                SetCreativeMode(!_creativeMode);
                GetViewport().SetInputAsHandled();
                break;
            case Key.I:
                VisitedPlacesRequested?.Invoke();
                GetViewport().SetInputAsHandled();
                break;
            case Key.M:
                ToggleVisitedMarkers();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Space:
                CenterView();
                Controls.RequireRelease(InputAction.UiConfirm);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Slash:
                if (key.ShiftPressed || key.Unicode == '?')
                {
                    ToggleHelp();
                }
                else
                {
                    BeginSearch();
                }

                GetViewport().SetInputAsHandled();
                break;
            case Key.Backspace:
                BackOneLevel();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Key1:
            case Key.Key2:
            case Key.Key3:
            case Key.Key4:
            case Key.Key5:
            case Key.Key6:
            case Key.Key7:
            case Key.Key8:
            case Key.Key9:
                if (TryGetDigit(key.PhysicalKeycode, out int hotkey))
                {
                    if (MapUxLevels.TryGetByHotkey(hotkey, out MapUxLevelInfo levelInfo))
                    {
                        JumpToLevel(levelInfo.Level);
                    }
                }

                GetViewport().SetInputAsHandled();
                break;
        }
    }

    // ---------------------------------------------------------------------
    // Ввод: мышь, тач, режимы
    // ---------------------------------------------------------------------

    /// <summary>Переводит позицию события в локальные координаты панели (логический кадр 640×480).</summary>
    private Vector2 ToLocal(Vector2 viewportPosition)
        => UiDesignFrame.ToDesign(this, viewportPosition);

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (_nav is null)
        {
            return;
        }

        if (HelpMode)
        {
            if (button.Pressed)
            {
                CloseTopMode();
            }

            return;
        }

        switch (button.ButtonIndex)
        {
            case MouseButton.WheelUp:
                if (!SearchMode && !LayerMode)
                {
                    ZoomBy(1, _pointer);
                }

                return;
            case MouseButton.WheelDown:
                if (!SearchMode && !LayerMode)
                {
                    ZoomBy(-1, _pointer);
                }

                return;
            case MouseButton.Right:
                if (button.Pressed)
                {
                    if (SearchMode)
                    {
                        return;
                    }

                    if (!CloseTopMode())
                    {
                        BackOneLevel();
                    }
                }

                return;
            case MouseButton.Left:
                if (LayerMode)
                {
                    if (button.Pressed)
                    {
                        HandleLayerClick(_pointer);
                    }

                    return;
                }

                if (SearchMode)
                {
                    return;
                }

                if (button.Pressed && button.DoubleClick && MapRect.HasPoint(_pointer))
                {
                    _dragging = false;
                    SelectAt(_pointer);
                    TryFlySelected(false);
                    return;
                }

                HandleTouch(_pointer, button.Pressed);
                return;
        }
    }

    private void HandleLayerClick(Vector2 position)
    {
        if (!LayerPanelRect.HasPoint(position))
        {
            CloseTopMode();
            return;
        }

        float rowsTop = LayerPanelTop + LayerPanelPadding + LayerPanelTitleHeight - 8f;
        int index = (int)((position.Y - rowsTop + 12f) / LayerPanelRowHeight);
        if (index >= 0 && index < LayerRowCount)
        {
            _layerCursor = index;
            ToggleLayerAtCursor();
        }
    }

    /// <summary>Клик/тап по панели: кнопки карты, начало drag и выбор узла на отпускании.</summary>
    private void HandleTouch(Vector2 position, bool pressed)
    {
        if (_nav is null || SearchMode)
        {
            return;
        }

        if (HelpMode)
        {
            if (pressed)
            {
                CloseTopMode();
            }

            return;
        }

        if (LayerMode)
        {
            if (pressed)
            {
                HandleLayerClick(position);
            }

            return;
        }

        if (pressed)
        {
            if (HasFlightTarget() && CreativeButtonRect.HasPoint(position) && _creativeMode)
            {
                TryFlySelected(true);
                return;
            }

            if (FlyButtonRect().HasPoint(position))
            {
                TryFlySelected(false);
                return;
            }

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
                if (!CloseTopMode())
                {
                    OpenLayerMode();
                }

                return;
            }

            if (VisitedButtonRect.HasPoint(position))
            {
                VisitedPlacesRequested?.Invoke();
                return;
            }

            if (HelpButtonRect.HasPoint(position))
            {
                ToggleHelp();
                return;
            }

            if (CenterButtonRect.HasPoint(position))
            {
                CenterView();
                return;
            }

            if (BackButtonRect.HasPoint(position))
            {
                if (BackOrClose())
                {
                    RequestClose();
                }

                return;
            }

            if (!MapRect.HasPoint(position) || IsMapChromeAt(position))
            {
                // Плашки/легенда/мини-обзор — не «пустая карта»: drag с них не начинается.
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

    /// <summary>Попадает ли точка в плашки интерфейса поверх карты (не в саму карту).</summary>
    private static bool IsMapChromeAt(Vector2 position)
    {
        bool topRow = position.Y >= SelectedChipTop - 2f && position.Y <= SelectedChipTop + ChipHeight + 2f;
        bool bottomRow = position.Y >= BottomChipTop - 2f && position.Y <= BottomChipTop + ChipHeight + 2f;
        return topRow || bottomRow || MiniMapRect.HasPoint(position);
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
            PanView(relative.X, relative.Y);
            _viewPanX = _nav.PanXPixels;
            _viewPanY = _nav.PanYPixels;
            QueueRedraw();
            return;
        }

        if (!MapRect.HasPoint(position) || LayerMode || HelpMode || SearchMode)
        {
            if (_hoverNodeId is not null)
            {
                _hoverNodeId = null;
                QueueRedraw();
            }

            return;
        }

        UniverseMapFrame frame = CreateDisplayFrame();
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

        if (LayerMode || HelpMode)
        {
            return;
        }

        AttractorNode? attractor = IsFilterEnabled(MapUxFilter.Attractors) ? HitAttractorAt(position) : null;
        if (attractor is not null)
        {
            _selectedAttractorOrdinal = attractor.Index.Ordinal;
            ShowAttractorStatus(attractor);
            QueueRedraw();
            return;
        }

        UniverseMapFrame frame = CreateDisplayFrame();
        if (_nav.SelectAt(position.X, position.Y, frame, UniverseMapHitTest.ClickSlackPixels))
        {
            _selectedAttractorOrdinal = 0;
            RecordHistoryNow();
            ShowStatus("ВЫБРАНО: " + (IsKnownNode(_nav.Selected) ? _nav.Selected?.Name ?? "???" : "???"), SelectionColor);
        }
        else
        {
            ShowStatus("ПУСТО: под указателем нет узла карты", TextDim);
        }

        QueueRedraw();
    }

    private void ShowAttractorStatus(AttractorNode node)
    {
        ArchitectProgress progress = _attractorState.GetArchitectProgress();
        ArchitectGateResult gate = ArchitectGate.Evaluate(progress, node.SignedIndex, _creativeMode);
        if (_creativeMode)
        {
            ShowStatus("АТТРАКТОР −" + node.Index.Ordinal.ToString(CultureInfo.InvariantCulture) + ": " + AttractorCreativePolicy.Banner, Yellow);
        }
        else if (gate.Allowed)
        {
            ShowStatus("АТТРАКТОР −" + node.Index.Ordinal.ToString(CultureInfo.InvariantCulture)
                + ": ХАРДКОР · уровень Архитектора · вход разрешён", ErrorColor);
        }
        else
        {
            ShowStatus("АТТРАКТОР −" + node.Index.Ordinal.ToString(CultureInfo.InvariantCulture) + ": " + gate.Message, ErrorColor);
        }
    }

    private void ToggleAttractorLayer()
    {
        _filters = MapUxFilters.Toggle(_filters, MapUxFilter.Attractors);
        _preferences.Filters = _filters;
        bool enabled = MapUxFilters.IsEnabled(_filters, MapUxFilter.Attractors);
        if (!enabled)
        {
            _selectedAttractorOrdinal = 0;
        }

        ShowStatus(
            enabled ? "АТТРАКТОРЫ: слой включён · 256 инвертированных галактик −1…−256 · ХАРДКОР · уровень Архитектора"
                : "АТТРАКТОРЫ: слой выключен",
            enabled ? ErrorColor : TextDim);
        QueueRedraw();
    }

    private static MapUxFilterInfo LayerInfoAt(int index)
        => index >= MapUxFilters.Catalog.Count
            ? MapUxFilters.AttractorsInfo
            : MapUxFilters.Catalog[Math.Clamp(index, 0, MapUxFilters.Catalog.Count - 1)];

    private void BackOneLevel()
    {
        if (_nav is null)
        {
            return;
        }

        if (CloseTopMode())
        {
            return;
        }

        if (_nav.FocusOnParent())
        {
            RecordHistoryNow();
            ShowStatus("ВЫШЕ: " + _nav.ViewFocus.Name, Accent);
        }
        else if (_history.CanGoBack && _history.Back(out MapUxViewState previous))
        {
            ApplyHistory(previous);
            ShowStatus("НАЗАД: " + _nav.ViewFocus.Name, Accent);
        }
        else
        {
            ShowStatus("ВЫШЕ НЕКУДА: это корень карты", TextDim);
        }

        QueueRedraw();
    }

    /// <summary>Возвращает <see langword="true"/>, если историю/режим закрывать не нужно; иначе — закрыть панель.</summary>
    private bool BackOrClose()
    {
        if (_nav is null)
        {
            return true;
        }

        if (CloseTopMode())
        {
            return false;
        }

        if (_history.CanGoBack && _history.Back(out MapUxViewState previous))
        {
            ApplyHistory(previous);
            ShowStatus("НАЗАД: " + _nav.ViewFocus.Name, Accent);
            QueueRedraw();
            return false;
        }

        return true;
    }

    private void ApplyHistory(MapUxViewState state)
    {
        if (_nav is null)
        {
            return;
        }

        _nav.SetVisibleRadius(state.VisibleRadiusLy);
        if (!string.IsNullOrEmpty(state.FocusId))
        {
            _nav.FocusOn(state.FocusId!);
        }

        _nav.Select(state.SelectedId);
        _nav.ResetPan();
        _nav.PanBy(state.PanXPixels, state.PanYPixels);
        _hoverNodeId = null;
    }

    private void RecordHistoryNow()
    {
        if (_nav is null)
        {
            return;
        }

        _history.Record(new MapUxViewState(
            _nav.Level,
            _nav.VisibleRadiusLy,
            _nav.PanXPixels,
            _nav.PanYPixels,
            _nav.FocusId,
            _nav.SelectedId));
    }

    private void PanView(double deltaX, double deltaY)
    {
        if (_nav is null)
        {
            return;
        }

        double targetX = MapUxCamera.ClampPan(_nav.PanXPixels + deltaX, MapUxCamera.DefaultMaxPanPixels);
        double targetY = MapUxCamera.ClampPan(_nav.PanYPixels + deltaY, MapUxCamera.DefaultMaxPanPixels);
        double moveX = targetX - _nav.PanXPixels;
        double moveY = targetY - _nav.PanYPixels;
        if (Math.Abs(moveX) > 1e-9 || Math.Abs(moveY) > 1e-9)
        {
            _nav.PanBy(moveX, moveY);
        }
    }

    private void ZoomBy(int steps, Vector2? anchor = null)
    {
        if (_nav is null)
        {
            return;
        }

        UniverseMapLevel before = _nav.Level;
        bool anchored = anchor is { } point && MapRect.HasPoint(point);
        Vector2 pivot = anchored ? anchor!.Value : MapCenter;
        bool zoomed = anchored
            ? _nav.ZoomAt(steps, pivot.X, pivot.Y, MapCenter.X, MapCenter.Y)
            : _nav.Zoom(steps);
        if (!zoomed)
        {
            ShowStatus(
                steps > 0 ? "МАКСИМАЛЬНОЕ ПРИБЛИЖЕНИЕ" : "МАКСИМАЛЬНОЕ ОТДАЛЕНИЕ",
                TextDim);
            return;
        }

        if (_nav.Level != before)
        {
            RecordHistoryNow();
        }

        ShowStatus("УРОВЕНЬ: " + MapUxLevels.ProgressLabel(_nav.Level)
            + " · " + UniverseMapText.Distance(_nav.VisibleRadiusLy), Accent);
        QueueRedraw();
    }

    private void JumpToLevel(UniverseMapLevel level)
    {
        if (_nav is null)
        {
            return;
        }

        if (!_nav.ZoomToLevel(level))
        {
            ShowStatus("УРОВЕНЬ УЖЕ ВЫБРАН: " + UniverseMapText.Level(level), TextDim);
            return;
        }

        RecordHistoryNow();
        ShowStatus("УРОВЕНЬ: " + MapUxLevels.ProgressLabel(_nav.Level)
            + " · " + UniverseMapText.Distance(_nav.VisibleRadiusLy), Accent);
        QueueRedraw();
    }

    private void LevelAdjacent(int direction)
    {
        if (_nav is null)
        {
            return;
        }

        UniverseMapLevel? adjacent = MapUxLevels.Adjacent(_nav.Level, direction);
        if (adjacent is null)
        {
            ShowStatus(direction > 0 ? "МАКСИМАЛЬНОЕ ПРИБЛИЖЕНИЕ" : "МАКСИМАЛЬНОЕ ОТДАЛЕНИЕ", TextDim);
            return;
        }

        JumpToLevel(adjacent.Value);
    }

    private void FocusSelected()
    {
        if (_nav is null)
        {
            return;
        }

        if (_nav.Selected is null)
        {
            ShowStatus("ЦЕЛЬ НЕ ВЫБРАНА: выберите узел карты", ErrorColor);
            return;
        }

        string name = IsKnownNode(_nav.Selected) ? _nav.Selected.Name : "???";
        if (_nav.FocusSelected())
        {
            RecordHistoryNow();
            ShowStatus("ФОКУС: «" + name + "»", Accent);
        }
        else
        {
            ShowStatus("ФОКУС УЖЕ ЗДЕСЬ: «" + name + "»", TextDim);
        }

        QueueRedraw();
    }

    private void CenterView()
    {
        if (_nav is null)
        {
            return;
        }

        bool changed = _nav.PanXPixels != 0.0 || _nav.PanYPixels != 0.0;
        _nav.ResetPan();
        ShowStatus(changed ? "ЦЕНТР: «" + _nav.ViewFocus.Name + "»" : "КАРТА УЖЕ В ЦЕНТРЕ", changed ? Accent : TextDim);
        QueueRedraw();
    }

    private void ToggleViewMode()
    {
        if (_nav is null)
        {
            return;
        }

        if (!_nav.ToggleViewMode())
        {
            ShowStatus("РЕЖИМ КАРТЫ НЕ ИЗМЕНЁН", TextDim);
            return;
        }

        // Наведение сбрасывается: маркеры под указателем в другом режиме стоят иначе.
        _hoverNodeId = null;
        bool flat = _nav.ViewMode == UniverseMapViewMode.Planar2D;
        ShowStatus(
            flat
                ? "КАРТА: 2D · плоский вид сверху (Z — вернуть 3D)"
                : "КАРТА: 3D · поворот Q/E, наклон Home/End, зум колесом (Z — 2D)",
            flat ? Accent : Green);
        QueueRedraw();
    }

    private void CycleSelectionOnScreen(int delta)
    {
        if (_nav is null)
        {
            return;
        }

        UniverseMapFrame frame = _nav.CreateFrame(MapCenter.X, MapCenter.Y, MapSize);
        if (!_nav.SelectNextOnScreen(delta, frame))
        {
            ShowStatus("ВЫБОР: видимых узлов нет", TextDim);
            return;
        }

        RecordHistoryNow();
        ShowStatus(
            "ВЫБРАНО: " + (IsKnownNode(_nav.Selected) ? _nav.Selected?.Name ?? "???" : "???"),
            SelectionColor);
        QueueRedraw();
    }

    private void CycleTech()
    {
        JumpTech previous = _tech;
        if (_travelProgress is not null && !_creativeMode)
        {
            // Прогресс ограничивает прогноз: доступны только изученные технологии, а следующая
            // показывается с условиями анлока (прыжки/системы/исследования).
            _tech = previous switch
            {
                JumpTech.Standard => _unlockedTech >= JumpTech.PartialLightCheat ? JumpTech.PartialLightCheat : JumpTech.Standard,
                JumpTech.PartialLightCheat => _unlockedTech >= JumpTech.PhysicsHack ? JumpTech.PhysicsHack : JumpTech.Standard,
                _ => JumpTech.Standard,
            };
            if (_tech == previous)
            {
                string message = _unlockStatus is null ? "технология ещё не изучена" : _unlockStatus.Message;
                ShowStatus("ТЕХНОЛОГИЯ ЗАКРЫТА · " + message, Yellow);
                return;
            }
        }
        else
        {
            _tech = previous switch
            {
                JumpTech.Standard => JumpTech.PartialLightCheat,
                JumpTech.PartialLightCheat => JumpTech.PhysicsHack,
                _ => JumpTech.Standard,
            };
        }

        _capability = TravelCapabilityCatalog.For(_tech).Normalized();
        _targets = Array.Empty<UniverseDestinationStatus>();
        _targetsKey = string.Empty;
        _routeResult = null;
        _routeKey = string.Empty;
        _previewRoute = null;
        _previewKey = string.Empty;
        ShowStatus(TechPreviewLabel + ": " + UniverseRouteRules.DescribeTech(_tech), Yellow);
        EnsureChainRoute();
        QueueRedraw();
    }

    private void InvalidateFlightCache()
    {
        _flightPlan = null;
        _flightGates = null;
        _flightPlanKey = string.Empty;
        _targets = Array.Empty<UniverseDestinationStatus>();
        _targetsKey = string.Empty;
        _routeResult = null;
        _routeKey = string.Empty;
        _previewRoute = null;
        _previewKey = string.Empty;
    }

    private void BeginSearch()
    {
        _overlays.Open(MapUxOverlay.Search);
        _searchBuffer = string.Empty;
        _searchResults = Array.Empty<MapUxSearchResult>();
        _attractorResults = Array.Empty<AttractorSearchResult>();
        _searchIndex = 0;
        ShowStatus(EmptySearchText, Accent);
        QueueRedraw();
    }

    private void HandleSearchKey(InputEventKey key)
    {
        if (_nav is null || _map is null)
        {
            return;
        }

        switch (key.PhysicalKeycode)
        {
            case Key.Escape:
                // Esc закрывает только поиск: общий путь ProcessInput/CloseTopLayer, чтобы
                // один Esc не закрывал заодно карту. Событие здесь не потребляем: решение
                // принимает слой (иначе RequireRelease съел бы само нажатие).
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
                Controls.RequireRelease(InputAction.UiConfirm);
                return;
            case Key.Up:
                MoveSearchSelection(-1);
                return;
            case Key.Down:
                MoveSearchSelection(1);
                return;
            case Key.Tab:
                MoveSearchSelection(key.ShiftPressed ? -1 : 1);
                return;
        }

        if (key.Unicode > 0 && !char.IsControl((char)key.Unicode))
        {
            if (_searchBuffer.Length < SearchBufferMaxLength)
            {
                _searchBuffer += (char)key.Unicode;
                RefreshSearch();
            }
        }
    }

    private void MoveSearchSelection(int delta)
    {
        if (_nav is null || delta == 0)
        {
            return;
        }

        int total = _searchResults.Count + _attractorResults.Count;
        if (total == 0)
        {
            return;
        }

        _searchIndex = ((_searchIndex + delta) % total + total) % total;
        if (_searchIndex < _searchResults.Count)
        {
            MapUxSearchResult result = _searchResults[_searchIndex];
            _selectedAttractorOrdinal = 0;
            _nav.Select(result.Node.Id);
            ShowStatus(
                "НАЙДЕНО: " + UniverseMapText.Number(total, "0") + " · «"
                + (IsKnownNode(result.Node) ? result.Node.Name : "???") + "»",
                Accent);
        }
        else
        {
            AttractorSearchResult result = _attractorResults[_searchIndex - _searchResults.Count];
            _selectedAttractorOrdinal = result.Node.Index.Ordinal;
            ShowStatus(
                "НАЙДЕНО: " + UniverseMapText.Number(total, "0") + " · АТТРАКТОР −"
                + result.Node.Index.Ordinal.ToString(CultureInfo.InvariantCulture) + " «" + result.Node.Name + "»",
                ErrorColor);
        }

        QueueRedraw();
    }

    private void RefreshSearch()
    {
        if (_nav is null || _map is null)
        {
            return;
        }

        IReadOnlyList<UniverseNode> candidates = MapUxSearch.CollectCandidates(
            _map,
            _nav.Focus,
            _nav.VisibleNodes(),
            _searchBuffer);
        _searchResults = MapUxSearch.Search(candidates, _searchBuffer, SearchOptions);
        _attractorResults = _attractors is null
            ? Array.Empty<AttractorSearchResult>()
            : _attractors.Search(_searchBuffer, 4);
        _searchIndex = 0;
        int total = _searchResults.Count + _attractorResults.Count;
        if (total == 0)
        {
            ShowStatus(MapUxSearch.EmptyHint(_searchBuffer), TextDim);
            QueueRedraw();
            return;
        }

        if (_searchResults.Count > 0)
        {
            _selectedAttractorOrdinal = 0;
            UniverseNode first = _searchResults[0].Node;
            _nav.Select(first.Id);
            ShowStatus(
                "НАЙДЕНО: " + UniverseMapText.Number(total, "0") + " · «"
                + (IsKnownNode(first) ? first.Name : "???") + "»",
                Accent);
        }
        else
        {
            AttractorNode first = _attractorResults[0].Node;
            _selectedAttractorOrdinal = first.Index.Ordinal;
            ShowStatus(
                "НАЙДЕНО: " + UniverseMapText.Number(total, "0") + " · АТТРАКТОР −"
                + first.Index.Ordinal.ToString(CultureInfo.InvariantCulture) + " · ХАРДКОР · уровень Архитектора",
                ErrorColor);
        }

        QueueRedraw();
    }

    private void ApplySearch()
    {
        if (_nav is null)
        {
            return;
        }

        if (_searchResults.Count + _attractorResults.Count == 0 && _searchBuffer.Trim().Length > 0)
        {
            RefreshSearch();
        }

        int total = _searchResults.Count + _attractorResults.Count;
        if (total == 0)
        {
            CloseTopMode();
            ShowStatus("ПОИСК: ничего не найдено", TextDim);
            return;
        }

        CloseTopMode();
        int pickedIndex = Math.Clamp(_searchIndex, 0, total - 1);
        if (pickedIndex >= _searchResults.Count)
        {
            AttractorNode attractor = _attractorResults[pickedIndex - _searchResults.Count].Node;
            EnsureAttractorLayer();
            _selectedAttractorOrdinal = attractor.Index.Ordinal;
            ShowAttractorStatus(attractor);
            Log.Info("UniverseMap", $"Поиск: выбран Аттрактор {attractor.SignedIndex} «{attractor.Name}».");
            QueueRedraw();
            return;
        }

        MapUxSearchResult picked = _searchResults[pickedIndex];
        UniverseNode node = picked.Node;
        _selectedAttractorOrdinal = 0;
        _nav.FocusOn(node.Id);
        UniverseMapLevel targetLevel = node.Kind switch
        {
            UniverseNodeKind.Universe => UniverseMapLevel.Universe,
            UniverseNodeKind.Cluster => UniverseMapLevel.Clusters,
            UniverseNodeKind.LocalGroup => UniverseMapLevel.LocalGroup,
            UniverseNodeKind.Galaxy => UniverseMapLevel.Galaxy,
            UniverseNodeKind.Star => UniverseMapLevel.LocalStars,
            UniverseNodeKind.LocalStars => UniverseMapLevel.LocalStars,
            _ => _nav.Level,
        };
        _nav.ZoomToLevel(targetLevel);
        _nav.Select(node.Id);
        RecordHistoryNow();
        string name = IsKnownNode(node) ? node.Name : "???";
        ShowStatus("ПЕРЕХОД К «" + name + "» · " + UniverseMapText.Level(_nav.Level), Accent);
        Log.Info("UniverseMap", $"Поиск: переход к «{name}» ({node.Id}).");
        QueueRedraw();
    }

    private void OpenLayerMode()
    {
        _overlays.Open(MapUxOverlay.Layers);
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
            || (!keyboard && Controls.PressedOnce(InputAction.GuideToggle))
            || Controls.PressedOnce(InputAction.PaletteOpen))
        {
            // Ранний выход ProcessInput уже отдал Esc общему CloseTopLayer, поэтому здесь
            // остаются только Tab/Esc-дубли на один кадр — слой закрывается один раз.
            CloseTopMode();
            return;
        }

        int count = LayerRowCount;
        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            _layerCursor = (_layerCursor + 1) % count;
            QueueRedraw();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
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

        if (_layerCursor < 0 || _layerCursor >= LayerRowCount)
        {
            return;
        }

        MapUxFilterInfo info = LayerInfoAt(_layerCursor);
        if (!info.HasData)
        {
            ShowStatus("ФИЛЬТР «" + info.Title + "»: заглушка, данных нет", TextDim);
            return;
        }

        MapUxFilter updated = MapUxFilters.Toggle(_filters, info.Filter);
        if (updated == _filters)
        {
            ShowStatus("НЕЛЬЗЯ СКРЫТЬ ПОСЛЕДНИЙ СЛОЙ КАРТЫ", ErrorColor);
            return;
        }

        _filters = updated;
        _preferences.Filters = _filters;
        _nav.SetLayers(MapUxFilters.ToLayers(_filters));
        bool enabled = MapUxFilters.IsEnabled(_filters, info.Filter);
        if (!enabled && info.Filter == MapUxFilter.Attractors)
        {
            _selectedAttractorOrdinal = 0;
        }

        ShowStatus(
            info.Filter == MapUxFilter.Attractors
                ? "СЛОЙ «АТТРАКТОРЫ»: " + (enabled ? "вкл · 256 инвертированных галактик −1…−256 · ХАРДКОР" : "выкл")
                : "ФИЛЬТР «" + info.Title + "»: " + (enabled ? "вкл" : "выкл"),
            enabled ? (info.Filter == MapUxFilter.Attractors ? ErrorColor : Green) : TextDim);
        QueueRedraw();
    }

    private void ToggleLabels()
    {
        _filters = MapUxFilters.Toggle(_filters, MapUxFilter.Labels);
        _preferences.Filters = _filters;
        bool enabled = MapUxFilters.IsEnabled(_filters, MapUxFilter.Labels);
        ShowStatus("ПОДПИСИ: " + (enabled ? "вкл" : "выкл") + " (L)", enabled ? Green : TextDim);
        QueueRedraw();
    }

    private void ToggleHelp()
    {
        if (HelpMode)
        {
            CloseHelp();
            return;
        }

        _overlays.Open(MapUxOverlay.Help);
        QueueRedraw();
    }

    private void CloseHelp()
    {
        if (!CloseTopMode())
        {
            return;
        }

        ShowStatus("СПРАВКА ЗАКРЫТА", TextDim);
    }

    private void PrepareRoute()
    {
        if (_selectedAttractorOrdinal > 0 && _attractors is not null)
        {
            AttractorNode? attractor = _attractors.FindByOrdinal(_selectedAttractorOrdinal);
            if (attractor is not null)
            {
                ArchitectProgress progress = _attractorState.GetArchitectProgress();
                ArchitectGateResult gate = ArchitectGate.Evaluate(progress, attractor.SignedIndex, _creativeMode);
                AttractorTravelEstimate estimate = AttractorRouteEstimator.Estimate(attractor, progress, _creativeMode);
                if (_creativeMode)
                {
                    ShowStatus("КРЕАТИВ −" + attractor.Index.Ordinal.ToString(CultureInfo.InvariantCulture)
                        + ": гейт снят · хаос · рекорды и ачивки отключены", Yellow);
                }
                else if (!gate.Allowed)
                {
                    ShowStatus("ВХОД ЗАКРЫТ: " + gate.Message + " · " + gate.Warning, ErrorColor);
                }
                else
                {
                    ShowStatus(
                        "МАРШРУТ ДО АТТРАКТОРА −" + attractor.Index.Ordinal.ToString(CultureInfo.InvariantCulture)
                        + " · риск " + ((int)Math.Round(estimate.Risk * 100)).ToString(CultureInfo.InvariantCulture)
                        + "% · ~" + estimate.EtaSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " с · " + gate.Warning,
                        ErrorColor);
                }

                QueueRedraw();
                return;
            }
        }

        if (_map is null || _nav?.Selected is not { } selected)
        {
            ShowStatus("ЦЕЛЬ НЕ ВЫБРАНА: выберите узел карты", ErrorColor);
            return;
        }

        if (_creativeMode)
        {
            // В креативе «показать маршрут» не должно упираться в топливо/технологию/дальность:
            // показываем готовый креативный план с конкретной системой прибытия.
            TravelPlan? creativePlan = EnsureFlightPlan(true);
            if (creativePlan is not null)
            {
                if (!creativePlan.IsFeasible)
                {
                    ShowStatus("ЦЕЛЬ НЕДОСТУПНА: " + creativePlan.Message, ErrorColor);
                }
                else
                {
                    string arrival = creativePlan.HasArrivalSystem
                        ? " · прибытие " + creativePlan.ArrivalGalaxyIndex.ToString(CultureInfo.InvariantCulture)
                            + ":" + creativePlan.ArrivalSystemIndex.ToString(CultureInfo.InvariantCulture)
                            + " (" + CreativeTransitionKindText(creativePlan.TransitionKind) + ")"
                        : string.Empty;
                    ShowStatus(
                        "КРЕАТИВ: переход разрешён · " + NavigationText.PlanSummary(creativePlan) + arrival,
                        Yellow);
                }

                QueueRedraw();
                return;
            }
        }

        if (_homeNodeId is null)
        {
            ShowStatus("ТЕКУЩИЙ УЗЕЛ НЕ ОПРЕДЕЛЁН", ErrorColor);
            return;
        }

        _waypoints.Clear();
        _waypoints.Add(selected.Id);
        _preparedTargetId = selected.Id;
        _routeKey = string.Empty;
        EnsureChainRoute();
        MapUxRouteResult route = _routeResult!;
        if (route.IsFeasible)
        {
            ShowStatus(
                "МАРШРУТ ПОДГОТОВЛЕН: " + UniverseMapText.Distance(route.DistanceLy)
                + " · " + UniverseMapText.Eta(route.EtaSeconds),
                Green);
        }
        else
        {
            ShowStatus("ЦЕЛЬ НЕДОСТУПНА: " + route.Message, ErrorColor);
        }

        Log.Info("UniverseMap", $"Маршрут к «{selected.Name}» ({selected.Id}): {route.Message}");
        QueueRedraw();
    }

    private void AddWaypointSelected()
    {
        if (_map is null || _nav?.Selected is not { } selected)
        {
            ShowStatus("ТОЧКА НЕ ВЫБРАНА: выберите узел карты", ErrorColor);
            return;
        }

        if (_homeNodeId is null)
        {
            ShowStatus("ТЕКУЩИЙ УЗЕЛ НЕ ОПРЕДЕЛЁН", ErrorColor);
            return;
        }

        if (_waypoints.Count >= MapUxRoutePlanner.MaxWaypoints)
        {
            ShowStatus("МАРШРУТ ЗАПОЛНЕН: не больше " + MapUxRoutePlanner.MaxWaypoints.ToString(CultureInfo.InvariantCulture) + " точек", ErrorColor);
            return;
        }

        if (_waypoints.Count > 0 && string.Equals(_waypoints[^1], selected.Id, StringComparison.Ordinal))
        {
            ShowStatus("УЖЕ ПОСЛЕДНЯЯ ТОЧКА МАРШРУТА: «" + selected.Name + "»", TextDim);
            return;
        }

        _waypoints.Add(selected.Id);
        _preparedTargetId = selected.Id;
        _routeKey = string.Empty;
        EnsureChainRoute();
        MapUxRouteResult route = _routeResult!;
        string pointLabel = "ТОЧКА " + _waypoints.Count.ToString(CultureInfo.InvariantCulture) + " ДОБАВЛЕНА: «" + selected.Name + "»";
        if (route.IsFeasible)
        {
            ShowStatus(pointLabel + " · " + UniverseMapText.Distance(route.DistanceLy) + " · " + UniverseMapText.Eta(route.EtaSeconds), Green);
        }
        else
        {
            ShowStatus(pointLabel + " · " + route.Message, ErrorColor);
        }

        Log.Info("UniverseMap", $"Точка маршрута {_waypoints.Count}: {selected.Id}; {route.Message}");
        QueueRedraw();
    }

    private void RemoveLastWaypoint()
    {
        if (_waypoints.Count == 0)
        {
            ShowStatus("МАРШРУТ ПУСТ: добавляйте точки клавишей R", TextDim);
            return;
        }

        string removedId = _waypoints[^1];
        _waypoints.RemoveAt(_waypoints.Count - 1);
        if (_waypoints.Count == 0)
        {
            _preparedTargetId = null;
            _routeResult = null;
            _routeKey = string.Empty;
            ShowStatus("МАРШРУТ ОЧИЩЕН", TextDim);
            QueueRedraw();
            return;
        }

        _preparedTargetId = _waypoints[^1];
        _routeKey = string.Empty;
        EnsureChainRoute();
        string name = _map?.GetNode(removedId)?.Name ?? removedId;
        ShowStatus("ТОЧКА УБРАНА: «" + name + "» · точек: " + _waypoints.Count.ToString(CultureInfo.InvariantCulture), Accent);
        QueueRedraw();
    }

    private void ClearRoute()
    {
        if (_waypoints.Count == 0)
        {
            ShowStatus("МАРШРУТ УЖЕ ПУСТ", TextDim);
            return;
        }

        _waypoints.Clear();
        _preparedTargetId = null;
        _routeResult = null;
        _routeKey = string.Empty;
        ShowStatus("МАРШРУТ ОЧИЩЕН", Accent);
        QueueRedraw();
    }

    private void ToggleBookmark()
    {
        if (_map is null || _nav?.Selected is not { } selected)
        {
            ShowStatus("ЗАКЛАДКА: выберите узел карты", ErrorColor);
            return;
        }

        if (MapUxBookmarks.IsBookmarked(_preferences, selected.Id))
        {
            MapUxBookmarks.Remove(_preferences, selected.Id);
            SavePreferences();
            ShowStatus("ЗАКЛАДКА СНЯТА: «" + selected.Name + "» · " + MapUxBookmarks.CountLabel(_preferences), TextDim);
        }
        else if (MapUxBookmarks.Set(_preferences, selected.Id, selected.Name, MapUxBookmarkKind.Note, _map))
        {
            SavePreferences();
            ShowStatus("ЗАКЛАДКА: «" + selected.Name + "» · " + MapUxBookmarks.CountLabel(_preferences), Green);
        }
        else
        {
            ShowStatus("ЗАКЛАДКА НЕ СОХРАНЕНА: лимит " + MapUxPreferences.MaxBookmarks.ToString(CultureInfo.InvariantCulture), ErrorColor);
        }

        QueueRedraw();
    }

    private void CycleBookmarkKind()
    {
        if (_nav?.Selected is not { } selected)
        {
            ShowStatus("ЗАКЛАДКА: выберите узел карты", ErrorColor);
            return;
        }

        if (!MapUxBookmarks.CycleKind(_preferences, selected.Id, out MapUxBookmarkKind kind))
        {
            ShowStatus("НЕТ ЗАКЛАДКИ: нажмите B, затем Shift+B сменит вид", TextDim);
            return;
        }

        SavePreferences();
        ShowStatus("ВИД ЗАКЛАДКИ: " + MapUxText.BookmarkKindLabel(kind), Yellow);
        QueueRedraw();
    }

    private void EnsureChainRoute()
    {
        if (_map is null || _homeNodeId is null)
        {
            _routeResult = null;
            return;
        }

        if (_waypoints.Count == 0)
        {
            _routeResult = null;
            _routeKey = string.Empty;
            return;
        }

        string key = _homeNodeId + "|" + ((int)_tech).ToString(CultureInfo.InvariantCulture)
            + "|" + string.Join(",", _waypoints);
        if (_routeResult is not null && string.Equals(key, _routeKey, StringComparison.Ordinal))
        {
            return;
        }

        _routeKey = key;
        _routeResult = MapUxRoutePlanner.Plan(_map, _homeNodeId, _waypoints, _capability, PlanOptions);
    }

    private void EnsurePreviewRoute(UniverseNode selected)
    {
        if (_map is null || _homeNodeId is null)
        {
            _previewRoute = null;
            return;
        }

        string key = _homeNodeId + "|" + selected.Id + "|" + ((int)_tech).ToString(CultureInfo.InvariantCulture);
        if (_previewRoute is not null && string.Equals(key, _previewKey, StringComparison.Ordinal))
        {
            return;
        }

        _previewKey = key;
        _previewRoute = MapUxRoutePlanner.Plan(_map, _homeNodeId, new[] { selected.Id }, _capability, PlanOptions);
    }

    private static Rect2 FlyButtonRect()
        => new(InfoLeft + InfoPaddingX, InfoTop + InfoHeight - 26, InfoWidth - (2 * InfoPaddingX), 20);

    private static Rect2 CreativeButtonRect
        => new(InfoLeft + InfoPaddingX, InfoTop + InfoHeight - 48, InfoWidth - (2 * InfoPaddingX), 20);

    private NavigationCurrentSystem GetCurrentSystemContext()
    {
        if (_currentSystemContext is { } cached)
        {
            return cached;
        }

        NavigationCurrentSystem context = new(_homeGalaxyIndex, _homeSystemIndex, string.Empty, 0, false);
        try
        {
            GalaxyData? galaxy = GetGalaxyData(_homeGalaxyIndex);
            if (galaxy is not null && _homeSystemIndex >= 0 && _homeSystemIndex < galaxy.StarCount)
            {
                StarSystemModel model = StarSystemModel.Create(galaxy, _homeSystemIndex);
                string? stationName = model.Station?.Name;
                string? firstBodyName = model.BodyCount > 0 ? model.Bodies[0].Planet.Name : null;
                context = new NavigationCurrentSystem(
                    _homeGalaxyIndex,
                    _homeSystemIndex,
                    model.System.Name,
                    model.BodyCount,
                    model.HasStation,
                    stationName,
                    firstBodyName);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Warning("UniverseMap", $"Контекст текущей системы недоступен: {ex.Message}");
        }

        _currentSystemContext = context;
        return context;
    }

    private NavigationTarget ResolveTravelTarget(NavigationTarget target)
    {
        if (target.Kind == NavigationTargetKind.None)
        {
            return target;
        }

        NavigationLocalResolution local = NavigationContextRules.ResolveLocalTarget(
            target,
            GetCurrentSystemContext(),
            _homeNodeId);
        return local.IsLocal && local.HasConcreteTarget ? local.Target : target;
    }

    private bool HasFlightTarget()
        => _selectedAttractorOrdinal > 0 ? _attractors?.FindByOrdinal(_selectedAttractorOrdinal) is not null : _nav?.Selected is not null;

    private NavigationTarget BuildFlightTarget()
    {
        if (_selectedAttractorOrdinal > 0 && _attractors is not null
            && _attractors.FindByOrdinal(_selectedAttractorOrdinal) is { } attractor)
        {
            return NavigationTarget.FromAttractor(attractor);
        }

        if (_nav?.Selected is { } selected)
        {
            return NavigationTarget.FromMapNode(selected) with { IsKnown = IsKnownNode(selected) };
        }

        return NavigationTarget.None;
    }

    private AttractorNode? SelectedAttractorNode()
        => _selectedAttractorOrdinal > 0 && _attractors is not null ? _attractors.FindByOrdinal(_selectedAttractorOrdinal) : null;

    private MapTravelOrder BuildFlightOrder(NavigationTarget target, bool creative)
    {
        AttractorNode? attractor = SelectedAttractorNode();
        IReadOnlyList<string> waypoints = _waypoints.Count > 0 && target.Kind != NavigationTargetKind.Attractor
            && target.Kind != NavigationTargetKind.NegativeIndex
            ? new List<string>(_waypoints)
            : Array.Empty<string>();
        return new MapTravelOrder
        {
            Target = target,
            WaypointIds = waypoints,
            Capability = _capability,
            Creative = creative,
            ShipNodeId = _homeNodeId,
            GalaxyIndex = _homeGalaxyIndex,
            SystemIndex = _homeSystemIndex,
            CurrentFuel = _currentFuel,
            GameTime = _shipGameTime,
            Source = "map",
            AutoPilot = true,
            ArchitectProgress = _attractorState.GetArchitectProgress(),
            AttractorNode = attractor is not null && attractor.SignedIndex == target.AttractorIndex ? attractor : null,
            WorldSeed = _worldSeed,
        };
    }

    private TravelPlan? EnsureFlightPlan(bool creative)
    {
        if (_map is null)
        {
            _flightPlan = null;
            return null;
        }

        NavigationTarget target = ResolveTravelTarget(BuildFlightTarget());
        _flightTarget = target;
        if (target.Kind == NavigationTargetKind.None)
        {
            _flightPlan = null;
            _flightPlanKey = string.Empty;
            return null;
        }

        string fuelKey = double.IsNaN(_currentFuel) ? "nan" : _currentFuel.ToString("0.###", CultureInfo.InvariantCulture);
        string waypointKey = string.Join(",", _waypoints);
        string key = target.StableKey() + "|" + target.Name + "|" + ((int)_tech).ToString(CultureInfo.InvariantCulture)
            + "|" + fuelKey + "|" + waypointKey + "|" + (creative ? "c" : "n")
            + "|" + _homeGalaxyIndex.ToString(CultureInfo.InvariantCulture)
            + ":" + _homeSystemIndex.ToString(CultureInfo.InvariantCulture)
            + "|" + AttractorIndexKey(target);
        if (_flightPlan is not null && string.Equals(key, _flightPlanKey, StringComparison.Ordinal))
        {
            return _flightPlan;
        }

        _flightPlanKey = key;
        MapTravelOrder order = BuildFlightOrder(target, creative);
        if (_travelProgress is not null)
        {
            // Профиль ограничивает прыжок: план + явные гейты технологии/топлива/дальности/ETA/риска.
            TravelJumpDecision decision = TravelJumpPlanner.Prepare(_map, _travelProgress, order, PlanOptions);
            _flightGates = decision.Gates;
            _flightPlan = decision.Plan;
        }
        else
        {
            _flightGates = null;
            _flightPlan = TravelPlanner.Plan(_map, order, PlanOptions);
        }

        return _flightPlan;
    }

    private static string AttractorIndexKey(NavigationTarget target)
        => target.AttractorIndex != 0 ? target.AttractorIndex.ToString(CultureInfo.InvariantCulture) : string.Empty;

    private static string CreativeTransitionKindText(CreativeTransitionKind kind) => kind switch
    {
        CreativeTransitionKind.System => "точная система",
        CreativeTransitionKind.Galaxy => "порт галактики",
        CreativeTransitionKind.Attractor => "порт Аттрактора",
        CreativeTransitionKind.Coordinates => "ближайшая система",
        CreativeTransitionKind.Local => "текущая система",
        _ => "креатив",
    };

    /// <summary>
    /// Проверяет доступность действия полёта по правилам ядра (кнопка карты, Enter, геймпад):
    /// в креативе цель в текущей системе не блокирует действие, а вне креатива — блокирует.
    /// </summary>
    private void TryFlySelected(bool creative)
    {
        TravelPlan? plan = EnsureFlightPlan(creative || _creativeMode);
        if (NavigationActionRules.CanTravel(_flightTarget, plan))
        {
            FlyToSelected(creative);
            return;
        }

        string text = plan is null
            ? "ЦЕЛЬ НЕ ВЫБРАНА: выберите узел карты или Аттрактор"
            : "ДЕЙСТВИЕ НЕДОСТУПНО: " + plan.Message
                + (plan.DenialHint.Length > 0 ? " · " + plan.DenialHint : string.Empty);
        ShowStatus(text, ErrorColor);
    }

    private void FlyToSelected(bool creative)
    {
        if (_map is null)
        {
            ShowStatus("КАРТА НЕ ГОТОВА", ErrorColor);
            return;
        }

        NavigationTarget target = ResolveTravelTarget(BuildFlightTarget());
        if (target.Kind == NavigationTargetKind.None)
        {
            ShowStatus("ЦЕЛЬ НЕ ВЫБРАНА: выберите узел карты или Аттрактор", ErrorColor);
            return;
        }

        // В креативном режиме карты основная кнопка/Enter тоже ведут креативным планом:
        // игрок уже выбрал бесплатный мгновенный переход и не должен упираться в отказ топлива/технологии.
        bool useCreative = creative || _creativeMode;
        MapTravelOrder order = BuildFlightOrder(target, useCreative);
        TravelPlan plan = _travelProgress is not null
            ? TravelJumpPlanner.Prepare(_map, _travelProgress, order, PlanOptions).Plan
            : TravelPlanner.Plan(_map, order, PlanOptions);
        _flightTarget = target;
        _flightPlan = plan;
        _flightPlanKey = string.Empty;
        if (!NavigationActionRules.CanTravel(target, plan))
        {
            string hint = plan.DenialHint.Length > 0 ? " · " + plan.DenialHint : string.Empty;
            ShowStatus("ЦЕЛЬ НЕДОСТУПНА: " + plan.Message + hint, ErrorColor);
            QueueRedraw();
            return;
        }

        NavigationIntent intent = NavigationIntent.FromOrder(order, plan, "map");
        _preparedTargetId = target.NodeId ?? target.Id;
        string prefix = plan.IsReposition ? "КРЕАТИВ: ПЕРЕСТАНОВКА" : plan.IsCreative ? "КРЕАТИВ: КУРС" : "КУРС ПРОЛОЖЕН";
        string suffix = plan.IsCreative && plan.SandboxCommand.Length > 0 ? " · " + plan.SandboxCommand : string.Empty;
        string arrival = plan.IsCreative && plan.HasArrivalSystem
            ? " · прибытие: " + plan.ArrivalGalaxyIndex.ToString(CultureInfo.InvariantCulture)
                + ":" + plan.ArrivalSystemIndex.ToString(CultureInfo.InvariantCulture)
                + (string.IsNullOrWhiteSpace(plan.ArrivalSystemName) ? string.Empty : " «" + plan.ArrivalSystemName + "»")
                + " (" + CreativeTransitionKindText(plan.TransitionKind) + ")"
            : string.Empty;
        ShowStatus(prefix + ": «" + target.Name + "» · " + plan.Steps.Count.ToString(CultureInfo.InvariantCulture) + " шаг." + suffix + arrival, Green);
        Log.Info("UniverseMap", $"Заказ на полёт к «{target.Name}» ({target.Id}): {plan.Message}; sandbox={plan.SandboxCommand}");
        bool hasHost = TravelRequested is not null;
        TravelRequested?.Invoke(intent);
        if (hasHost && _open)
        {
            RequestClose();
        }

        QueueRedraw();
    }

    private void ToggleVisitedMarkers()
    {
        _showVisited = !_showVisited;
        ShowStatus(_showVisited ? "МЕТКИ ПОСЕЩЁННЫХ МЕСТ: вкл" : "МЕТКИ ПОСЕЩЁННЫХ МЕСТ: выкл", _showVisited ? VisitedColor : TextDim);
        QueueRedraw();
    }

    private VisitedPlace? FindVisitedPlaceForNode(string nodeId)
    {
        if (_visitedLedger is null)
        {
            return null;
        }

        for (int i = 0; i < _visitedLedger.Places.Count; i++)
        {
            VisitedPlace place = _visitedLedger.Places[i];
            if (string.Equals(place.SystemNodeId, nodeId, StringComparison.Ordinal))
            {
                return place;
            }
        }

        return null;
    }

    private VisitedPlace? FindVisitedAttractor(int signedIndex)
    {
        if (_visitedLedger is null)
        {
            return null;
        }

        for (int i = 0; i < _visitedLedger.Places.Count; i++)
        {
            VisitedPlace place = _visitedLedger.Places[i];
            if (place.Kind == VisitedPlaceKind.Attractor && place.AttractorIndex == signedIndex)
            {
                return place;
            }
        }

        return null;
    }

    private void ShowStatus(string text, Color color)
    {
        _statusText = text;
        _statusColor = color;
        _statusLeft = StatusSeconds;
        QueueRedraw();
    }

    private bool IsKnownNode(UniverseNode? node)
        => node is not null && (_knownIds is null || _knownIds.Contains(node.Id));

    private bool IsFilterEnabled(MapUxFilter filter) => MapUxFilters.IsEnabled(_filters, filter);

    private void UpdateSmoothView(double delta)
    {
        if (_nav is null)
        {
            return;
        }

        _viewRadius = MapUxSmoothStep.ApproachLog(_viewRadius, _nav.VisibleRadiusLy, delta, SmoothZoomSharpness);
        if (_dragging)
        {
            _viewPanX = _nav.PanXPixels;
            _viewPanY = _nav.PanYPixels;
        }
        else
        {
            _viewPanX = MapUxSmoothStep.Approach(_viewPanX, _nav.PanXPixels, delta, SmoothPanSharpness);
            _viewPanY = MapUxSmoothStep.Approach(_viewPanY, _nav.PanYPixels, delta, SmoothPanSharpness);
        }
    }

    private void ProcessAnalogControls(double delta)
    {
        if (_nav is null || SearchMode || LayerMode || HelpMode)
        {
            return;
        }

        if (Controls.LastDevice == InputDeviceKind.KeyboardMouse)
        {
            _lastTriggerZoomDirection = 0;
            return;
        }

        float yawAxis = Controls.Axis(InputAction.LookLeft, InputAction.LookRight);
        float pitchAxis = Controls.Axis(InputAction.LookUp, InputAction.LookDown);
        if (Math.Abs(yawAxis) > AnalogRotateThreshold || Math.Abs(pitchAxis) > AnalogRotateThreshold)
        {
            _nav.RotateBy(yawAxis * AnalogRotateYawSpeed * delta, pitchAxis * AnalogRotatePitchSpeed * delta);
        }

        float zoomIn = Controls.Strength(InputAction.UiPageUp);
        float zoomOut = Controls.Strength(InputAction.UiPageDown);
        int direction = zoomIn > AnalogZoomPressThreshold ? 1 : zoomOut > AnalogZoomPressThreshold ? -1 : 0;
        if (direction == 0)
        {
            _lastTriggerZoomDirection = 0;
            _triggerZoomTimer = 0.0;
            return;
        }

        if (direction != _lastTriggerZoomDirection)
        {
            _lastTriggerZoomDirection = direction;
            _triggerZoomTimer = 0.35;
            ZoomBy(direction);
            return;
        }

        _triggerZoomTimer -= delta;
        if (_triggerZoomTimer <= 0.0)
        {
            _triggerZoomTimer = 0.12;
            ZoomBy(direction);
        }
    }

    private UniverseMapFrame CreateDisplayFrame()
    {
        double radius = Math.Max(_viewRadius, UniverseMapFrame.MinVisibleRadiusLy);
        double perspective = _nav?.IsPerspective3D == true
            ? radius * UniverseMapViewModes.DefaultPerspectiveDepthFactor
            : 0.0;
        return new UniverseMapFrame(
            MapCenter.X,
            MapCenter.Y,
            MapSize,
            radius,
            _nav?.ProjectionYawDegrees ?? 0.0,
            _nav?.ProjectionPitchDegrees ?? 0.0,
            _viewPanX,
            _viewPanY,
            perspective);
    }

    private void LoadPreferences(ulong worldSeed)
    {
        _preferences = new MapUxPreferences { WorldSeed = worldSeed };
        try
        {
            if (!GodotFileAccess.FileExists(PreferencesPath))
            {
                return;
            }

            string json = GodotFileAccess.GetFileAsString(PreferencesPath);
            MapUxPreferences loaded = MapUxPreferences.FromJson(json);
            if (loaded.WorldSeed != worldSeed)
            {
                return;
            }

            _preferences = loaded.Normalize(_map, out _);
            _preferences.WorldSeed = worldSeed;
        }
        catch (Exception ex)
        {
            Log.Warning("UniverseMap", $"Настройки карты не загружены: {ex.Message}");
            _preferences = new MapUxPreferences { WorldSeed = worldSeed };
        }
    }

    private void SavePreferences()
    {
        if (_nav is not null)
        {
            _preferences.VisibleRadiusLy = _nav.VisibleRadiusLy;
            _preferences.ViewMode = _nav.ViewMode;
            _preferences.YawDegrees = _nav.YawDegrees;
            _preferences.PitchDegrees = _nav.PitchDegrees;
        }

        _preferences.Filters = _filters;
        try
        {
            using GodotFileAccess? file = GodotFileAccess.Open(PreferencesPath, GodotFileAccess.ModeFlags.Write);
            file?.StoreString(_preferences.ToJson());
        }
        catch (Exception ex)
        {
            Log.Warning("UniverseMap", $"Настройки карты не сохранены: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible || _nav is null)
        {
            return false;
        }

        if (ZoomInButtonRect.HasPoint(localPosition) || ZoomOutButtonRect.HasPoint(localPosition)
            || LayersButtonRect.HasPoint(localPosition) || HelpButtonRect.HasPoint(localPosition)
            || CenterButtonRect.HasPoint(localPosition) || BackButtonRect.HasPoint(localPosition)
            || VisitedButtonRect.HasPoint(localPosition)
            || (HasFlightTarget() && FlyButtonRect().HasPoint(localPosition))
            || (_creativeMode && HasFlightTarget() && CreativeButtonRect.HasPoint(localPosition))
            || HelpMode)
        {
            return true;
        }

        // Режим слоёв/поиска и пустое место карты не выбирают узел: там остаётся стрелка.
        if (LayerMode || SearchMode || !MapRect.HasPoint(localPosition))
        {
            return false;
        }

        UniverseMapFrame frame = CreateDisplayFrame();
        return _nav.HitTestAt(localPosition.X, localPosition.Y, frame) is not null;
    }

    private static bool TryGetDigit(Key key, out int digit)
    {
        digit = key switch
        {
            Key.Key1 => 1,
            Key.Key2 => 2,
            Key.Key3 => 3,
            Key.Key4 => 4,
            Key.Key5 => 5,
            Key.Key6 => 6,
            Key.Key7 => 7,
            Key.Key8 => 8,
            Key.Key9 => 9,
            _ => 0,
        };
        return digit > 0;
    }

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);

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

    /// <summary>
    /// Производная сводка кратной системы для карточки карты. Кэшируется по идентификатору узла:
    /// golden-данные <paramref name="system"/> не меняются, кратность — отдельный слой от своего сида.
    /// </summary>
    private MultiStarMapInfo? GetMultiStarCard(UniverseNode node, StarSystemData system)
    {
        if (_multiStarCards.TryGetValue(node.Id, out MultiStarMapInfo? cached))
        {
            return cached;
        }

        MultiStarSystem? multiStar = MultiStarComposition.TryCreate(system);
        MultiStarMapInfo? info = multiStar is null ? null : MultiStarMapInfo.Describe(multiStar);
        if (info is not null)
        {
            _multiStarCards[node.Id] = info;
        }

        return info;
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
}
