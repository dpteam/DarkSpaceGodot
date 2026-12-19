using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Input;
using DarkSpace.Core.Station;
using DarkSpace.Core.StationGen;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.Station.Nav;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// PS1-панель карты мега-станции (640×480): палубы, комнаты, коридоры, лифты, службы, слухи,
/// тайны/«???», маршрут от игрока к выбранной комнате и фильтр по службам.
/// </summary>
/// <remarks>
/// <para>
/// Панель автономна: все данные приходят из <see cref="MegaStationPlan"/> и <see cref="MegaStationState"/>
/// через <see cref="Open"/>. Рисование полностью процедурное (<see cref="_Draw"/>), без внешних ассетов.
/// В закрытом состоянии может перехватывать клавишу <c>M</c> (<see cref="HandleShortcut"/>), если заданы
/// <see cref="ShortcutPlan"/> и <see cref="CanOpenShortcut"/>; контроллер хаба подписывается на
/// <see cref="Opened"/>/<see cref="Closed"/>, чтобы заблокировать ввод 3D-хаба и мышь.
/// </para>
/// <para>
/// Управление: <c>W/A/S/D</c> или стрелки — выбор комнаты; <c>Q/E</c>, <c>Tab/Shift+Tab</c>,
/// <c>PgUp/PgDn</c>, <c>LB/RB</c>, колесо мыши или клик по вкладке палубы — смена палубы;
/// <c>F</c> или клик по кнопке фильтра — фильтр служб; <c>/</c> — поиск службы/NPC/комнаты/лифта
/// (печатные клавиши идут в строку, Enter — выбрать); <c>L</c> — вызвать/посадить лифт маршрута;
/// <c>T</c> — вести по станции в 3D (карта закрывается, хаб ставит маяк); <c>Enter/A</c> — перейти
/// к комнате игрока; <c>Esc/B/ПКМ/долгий тап</c> — закрыть; <c>ЛКМ/тап</c> — выбрать комнату/палубу.
/// </para>
/// </remarks>
public partial class StationMegaMapPanel : Control, IUiHandTarget
{
    private const float PanelX = 8f;
    private const float PanelY = 6f;
    private const float PanelW = 624f;
    private const float PanelH = 468f;
    private const float MapX = 16f;
    private const float MapY = 72f;
    private const float MapW = 404f;
    private const float MapH = 340f;
    private const float InfoX = 428f;
    private const float InfoY = 72f;
    private const float InfoW = 196f;
    private const float InfoH = 340f;
    private const float LegendY = 415f;
    private const float TabsY = 48f;
    private const float TabsH = 20f;
    private const int TitleFont = 12;
    private const int HeaderFont = 9;
    private const int RoomCodeFont = 7;
    private const int InfoTitleFont = 10;
    private const int InfoFont = 8;
    private const int SmallFont = 8;

    private static readonly Color MapBg = new(0.015f, 0.025f, 0.04f, 0.94f);
    private static readonly Color RoomBg = new(0.05f, 0.065f, 0.09f, 0.92f);
    private static readonly Color UnknownBg = new(0.035f, 0.04f, 0.055f, 0.9f);
    private static readonly Color Orange = new(1.0f, 0.62f, 0.28f);
    private static readonly Color RouteEdge = new(1.0f, 0.56f, 0.2f, 0.95f);
    private static readonly Color CorridorColor = new(0.35f, 0.75f, 0.9f, 0.42f);
    private static readonly Color Violet = new(0.72f, 0.52f, 1.0f);

    private MegaStationPlan? _plan;
    private MegaStationState? _state;
    private Action? _onClosed;
    private bool _isOpen;
    private int _selectedDeckIndex;
    private int _selectedRoomId = -1;
    private int _playerRoomId = -1;
    private int _hoverRoomId = -1;
    private int _hoverDeckIndex = -1;
    private StationServiceKind? _filter;
    private string _statusLine = string.Empty;
    private int _serviceCount;
    private ulong _openedFrame;
    private readonly List<int> _route = new();
    private readonly HashSet<int> _routeRooms = new();
    private readonly List<(int RoomA, int RoomB)> _routeEdges = new();
    private readonly PointerGestureTracker _touch = new();

    // «СХЕМА ХАБА»: реальная геометрия той же сцены (зал, коридоры, комнаты, отсеки, район, галерея).
    private HubAsBuiltScheme? _hubScheme;
    private bool _showHubScheme;
    private int _hubSelectedArea = -1;
    private int _hubPlayerArea = -1;
    private int _hubHoverArea = -1;
    private readonly List<string> _hubRoute = new();
    private readonly HashSet<string> _hubRouteAreas = new(StringComparer.Ordinal);
    private readonly List<(string A, string B)> _hubRouteEdges = new();

    // Навигация: маршрут по реальному графу связей, поиск службы/NPC/комнаты, вызов лифта.
    private StationNavigator? _navigator;
    private StationLiftDirector? _liftDirector;
    private readonly List<int> _routeLiftIndexes = new();
    private int _routeLiftTargetDeck = -1;
    private int _activeLiftIndex = -1;
    private double _liftAccumulatorMs;
    private bool _searchActive;
    private string _searchQuery = string.Empty;
    private IReadOnlyList<StationSearchHit> _searchHits = Array.Empty<StationSearchHit>();
    private int _searchSelected;
    private int _hoverSearchHit = -1;
    private int _navTargetRoomId = -1;
    private string _navTargetLabel = string.Empty;
    private string _liftStatus = string.Empty;
    private StationLiftPhase _lastLiftPhase = StationLiftPhase.Idle;
    private int _lastLiftDeck = -1;

    // Клавиатура приходит двумя путями: сырые клавиши в _Input и действия Controls (опрос в _Process).
    // SetInputAsHandled не отключает опрос Controls, поэтому без этого флага один тап двигал бы
    // выбор на две комнаты (а E — менял палубу и «вставал» в комнате одновременно).
    private bool _rawKeyHandledFrame;

    /// <summary>Панель открыта (отображается и перехватывает ввод).</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущий план станции или <see langword="null"/>.</summary>
    public MegaStationPlan? Plan => _plan;

    /// <summary>Состояние исследования, привязанное к открытой станции.</summary>
    public MegaStationState? State => _state;

    /// <summary>Индекс выбранной палубы.</summary>
    public int SelectedDeckIndex => _selectedDeckIndex;

    /// <summary>Идентификатор выбранной комнаты или -1.</summary>
    public int SelectedRoomId => _selectedRoomId;

    /// <summary>Идентификатор комнаты, в которой находится игрок («вы здесь»).</summary>
    public int PlayerRoomId => _playerRoomId;

    /// <summary>Активный фильтр служб или <see langword="null"/> (все комнаты).</summary>
    public StationServiceKind? FilterService => _filter;

    /// <summary>Маршрут от комнаты игрока до выбранной комнаты (идентификаторы комнат).</summary>
    public IReadOnlyList<int> RouteRoomIds => _route;

    /// <summary>Строка статуса/подсказки под картой.</summary>
    public string StatusLine => _statusLine;

    /// <summary>План, открываемый по клавише-шорткату <c>M</c>.</summary>
    public MegaStationPlan? ShortcutPlan { get; set; }

    /// <summary>Состояние исследования для шортката <c>M</c> (если <see langword="null"/> — создаётся заново).</summary>
    public MegaStationState? ShortcutState { get; set; }

    /// <summary>Разрешить открытие панели клавишей <c>M</c> из закрытого состояния.</summary>
    public bool HandleShortcut { get; set; }

    /// <summary>Дополнительное условие открытия по шорткату (например, хаб в игре и ввод не заблокирован).</summary>
    public Func<bool>? CanOpenShortcut { get; set; }

    /// <summary>Поставщик текущей комнаты игрока (индекс комнаты мега-плана) для шортката.</summary>
    public Func<int>? PlayerRoomProvider { get; set; }

    /// <summary>Поставщик схемы хаба «как построено» (зоны и проёмы реальной геометрии сцены).</summary>
    public Func<HubAsBuiltScheme?>? HubSchemeProvider { get; set; }

    /// <summary>Поставщик текущей зоны хаба (<c>StationHubView.CurrentRoomId</c>) для маркера «вы здесь».</summary>
    public Func<string?>? HubZoneProvider { get; set; }

    /// <summary>Показана ли схема хаба «как построено» (иначе — план палуб мега-плана).</summary>
    public bool ShowHubScheme => _showHubScheme;

    /// <summary>Схема хаба, по которой сейчас рисуется карта (или <see langword="null"/>).</summary>
    public HubAsBuiltScheme? HubScheme => _hubScheme;

    /// <summary>Выбранная зона схемы хаба или -1.</summary>
    public int HubSelectedAreaIndex => _hubSelectedArea;

    /// <summary>Зона схемы, в которой стоит игрок, или -1.</summary>
    public int HubPlayerAreaIndex => _hubPlayerArea;

    /// <summary>Маршрут по реальным проёмам от зоны игрока до выбранной зоны (идентификаторы зон).</summary>
    public IReadOnlyList<string> HubRoute => _hubRoute;

    /// <summary>Навигатор по станции (маршруты, поиск, лифты) или <see langword="null"/> до открытия.</summary>
    public StationNavigator? Navigator => _navigator;

    /// <summary>Детерминированный диспетчер лифтов открытой станции или <see langword="null"/>.</summary>
    public StationLiftDirector? LiftDirector => _liftDirector;

    /// <summary>Активен ли ввод строки поиска по станции.</summary>
    public bool IsSearchActive => _searchActive;

    /// <summary>Текущая строка поиска.</summary>
    public string SearchQuery => _searchQuery;

    /// <summary>Результаты поиска по станции (службы, NPC, комнаты, лифты).</summary>
    public IReadOnlyList<StationSearchHit> SearchHits => _searchHits;

    /// <summary>Идентификатор комнаты, назначенной целью навигации в 3D-хабе, или -1.</summary>
    public int NavigationTargetRoomId => _navTargetRoomId;

    /// <summary>Текущая строка статуса лифта (вызов/поездка) или пустая строка.</summary>
    public string LiftStatus => _liftStatus;

    /// <summary>Игрок запросил ведение к комнате мега-плана (карта закрывается, хаб ставит маркер).</summary>
    public event Action<int, string>? NavigationTargetSelected;

    /// <summary>Игрок запросил ведение к зоне реальной схемы хаба (подписи/маркер в 3D).</summary>
    public event Action<string, string>? HubZoneNavigationSelected;

    /// <summary>Панель открыта (для интегратора: заблокировать ввод хаба и показать мышь).</summary>
    public event Action? Opened;

    /// <summary>Панель закрыта (для интегратора: вернуть ввод хабу).</summary>
    public event Action? Closed;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>
    /// Открывает карту станции.
    /// </summary>
    /// <param name="plan">План мега-станции.</param>
    /// <param name="state">Состояние исследования; <see langword="null"/> — новое <see cref="MegaStationState.Create"/>.</param>
    /// <param name="playerRoomId">Текущая комната игрока или -1 (тогда вход/док).</param>
    /// <param name="onClosed">Необязательный колбэк закрытия (вызывается после <see cref="Closed"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public void Open(MegaStationPlan plan, MegaStationState? state = null, int playerRoomId = -1, Action? onClosed = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Rooms.Count == 0)
        {
            // План без комнат (пустая заготовка/битый план): открывать нечего, индексировать нельзя.
            Log.Warning("StationMegaMap", "План станции без комнат: карта не открывается.");
            return;
        }

        _plan = plan;
        _state = state ?? MegaStationState.Create(plan);
        _navigator = StationNavigator.Create(plan, _state);
        _liftDirector = StationLiftDirector.Create(_navigator.Lifts);
        _activeLiftIndex = -1;
        _liftAccumulatorMs = 0.0;
        _liftStatus = string.Empty;
        _onClosed = onClosed;
        int entryRoomId = plan.EntryRoomId >= 0 && plan.EntryRoomId < plan.Rooms.Count ? plan.EntryRoomId : 0;
        _playerRoomId = playerRoomId >= 0 && playerRoomId < plan.Rooms.Count ? playerRoomId : entryRoomId;
        _state.DiscoverRoom(_playerRoomId);
        _state.MarkRoomVisited(_playerRoomId);
        _filter = null;
        _statusLine = string.Empty;
        _serviceCount = CountServices(plan);
        _selectedDeckIndex = plan.Rooms[_playerRoomId].DeckIndex;
        if (!IsDeckRevealed(_selectedDeckIndex))
        {
            _selectedDeckIndex = 0;
        }

        _selectedRoomId = plan.Rooms[_playerRoomId].DeckIndex == _selectedDeckIndex
            ? _playerRoomId
            : PickDefaultRoomOnDeck(_selectedDeckIndex);
        _hoverRoomId = -1;
        _hoverDeckIndex = -1;
        _searchActive = false;
        _searchQuery = string.Empty;
        _searchHits = Array.Empty<StationSearchHit>();
        _searchSelected = 0;
        _hoverSearchHit = -1;
        _navTargetRoomId = -1;
        _navTargetLabel = string.Empty;
        RefreshHubScheme();
        _openedFrame = Engine.GetProcessFrames();
        _rawKeyHandledFrame = false;
        _isOpen = true;
        Visible = true;
        _touch.Reset();
        RebuildRoute();
        QueueRedraw();
        Opened?.Invoke();
    }

    /// <summary>
    /// Переключает карту между планом палуб мега-плана и схемой хаба «как построено».
    /// </summary>
    /// <returns><see langword="true"/>, если режим переключён (схема доступна).</returns>
    public bool ToggleHubScheme()
    {
        if (!_isOpen)
        {
            return false;
        }

        if (!_showHubScheme)
        {
            RefreshHubScheme();
            if (_hubScheme is null)
            {
                _statusLine = "Схема хаба недоступна: геометрия ещё не построена";
                QueueRedraw();
                return false;
            }

            _showHubScheme = true;
            _hubSelectedArea = _hubPlayerArea >= 0 ? _hubPlayerArea : 0;
            _statusLine = "СХЕМА ХАБА · проходы и маршрут по реальной геометрии";
        }
        else
        {
            _showHubScheme = false;
            _statusLine = "ПЛАН СТАНЦИЙ · палубы и комнаты мега-плана";
        }

        _hubHoverArea = -1;
        _hoverRoomId = -1;
        RebuildHubRoute();
        QueueRedraw();
        return true;
    }

    /// <summary>Пересобирает схему хаба из поставщика и обновляет маркер «вы здесь» и маршрут.</summary>
    public void RefreshHubScheme()
    {
        _hubScheme = HubSchemeProvider?.Invoke();
        _hubPlayerArea = -1;
        if (_hubScheme is null)
        {
            _showHubScheme = false;
            _hubSelectedArea = -1;
            _hubHoverArea = -1;
            RebuildHubRoute();
            return;
        }

        HubAreaSpec? area = _hubScheme.FindAreaByZone(HubZoneProvider?.Invoke());
        if (area is not null)
        {
            _hubPlayerArea = area.Index;
        }

        if (_hubSelectedArea < 0 || _hubSelectedArea >= _hubScheme.Areas.Count)
        {
            _hubSelectedArea = _hubPlayerArea >= 0 ? _hubPlayerArea : 0;
        }

        RebuildHubRoute();
    }

    /// <summary>Закрывает карту и поднимает <see cref="Closed"/> (повторный вызов безопасен).</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _statusLine = string.Empty;
        _showHubScheme = false;
        _hubHoverArea = -1;
        _searchActive = false;
        _searchHits = Array.Empty<StationSearchHit>();
        _searchSelected = 0;
        _hoverSearchHit = -1;
        _onClosed?.Invoke();
        Closed?.Invoke();
    }

    /// <summary>Выбирает палубу по индексу (если она раскрыта).</summary>
    /// <param name="deckIndex">Индекс палубы.</param>
    /// <returns><see langword="true"/>, если палуба выбрана.</returns>
    public bool SelectDeck(int deckIndex)
    {
        if (_plan is null || deckIndex < 0 || deckIndex >= _plan.Decks.Count || !IsDeckRevealed(deckIndex))
        {
            return false;
        }

        _showHubScheme = false;
        _selectedDeckIndex = deckIndex;
        _selectedRoomId = PickDefaultRoomOnDeck(deckIndex);
        _hoverRoomId = -1;
        _statusLine = string.Empty;
        if (_searchActive)
        {
            EndSearch();
        }

        RebuildRoute();
        QueueRedraw();
        return true;
    }

    /// <summary>Переключает палубу на следующую/предыдущую среди раскрытых.</summary>
    /// <param name="delta">+1 — следующая, -1 — предыдущая.</param>
    public void ChangeDeck(int delta)
    {
        if (_plan is null)
        {
            return;
        }

        if (_showHubScheme)
        {
            CycleHubArea(delta);
            return;
        }

        List<int> revealed = GetRevealedDeckIndexes();
        if (revealed.Count <= 1)
        {
            return;
        }

        int position = revealed.IndexOf(_selectedDeckIndex);
        if (position < 0)
        {
            position = 0;
        }

        int next = ((position + delta) % revealed.Count + revealed.Count) % revealed.Count;
        SelectDeck(revealed[next]);
    }

    /// <summary>Выбирает комнату по идентификатору (скрытые нераскрытые комнаты недоступны).</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    /// <returns><see langword="true"/>, если комната выбрана.</returns>
    public bool SelectRoom(int roomId)
    {
        if (_plan is null || roomId < 0 || roomId >= _plan.Rooms.Count)
        {
            return false;
        }

        StationRoom room = _plan.Rooms[roomId];
        if (!IsRoomSelectable(room) || !IsDeckRevealed(room.DeckIndex))
        {
            return false;
        }

        _selectedDeckIndex = room.DeckIndex;
        _selectedRoomId = roomId;
        _statusLine = string.Empty;
        if (_searchActive)
        {
            EndSearch();
        }

        RebuildRoute();
        QueueRedraw();
        return true;
    }

    /// <summary>Перемещает выбор на ближайшую комнату палубы в заданном направлении.</summary>
    /// <param name="dx">Направление по X (-1/0/+1).</param>
    /// <param name="dy">Направление по Y (-1/0/+1).</param>
    public void MoveSelection(int dx, int dy)
    {
        if (_plan is null || (dx == 0 && dy == 0))
        {
            return;
        }

        if (_showHubScheme)
        {
            MoveHubSelection(dx, dy);
            return;
        }

        StationDeck? deck = _plan.FindDeck(_selectedDeckIndex);
        if (deck is null)
        {
            return;
        }

        StationRoom? current = _plan.FindRoom(_selectedRoomId);
        int currentX = current?.CenterX ?? 0;
        int currentY = current?.CenterY ?? 0;
        int bestId = -1;
        double bestScore = double.MaxValue;
        for (int i = 0; i < deck.RoomIds.Count; i++)
        {
            StationRoom candidate = _plan.Rooms[deck.RoomIds[i]];
            if (candidate.Id == _selectedRoomId || !IsRoomSelectable(candidate) || !MatchesFilter(candidate))
            {
                continue;
            }

            int vx = candidate.CenterX - currentX;
            int vy = candidate.CenterY - currentY;
            int along = (vx * dx) + (vy * dy);
            if (along <= 0)
            {
                continue;
            }

            int side = Math.Abs((vx * dy) - (vy * dx));
            double score = along + (side * 2.5);
            if (score < bestScore || (Math.Abs(score - bestScore) < 0.0001 && candidate.Id < bestId))
            {
                bestScore = score;
                bestId = candidate.Id;
            }
        }

        if (bestId >= 0)
        {
            _selectedRoomId = bestId;
            _statusLine = string.Empty;
            RebuildRoute();
            QueueRedraw();
        }
    }

    /// <summary>Переходит к комнате игрока («вы здесь»).</summary>
    public void SelectPlayerRoom()
    {
        if (_plan is null)
        {
            return;
        }

        if (_showHubScheme)
        {
            if (_hubScheme is not null && _hubPlayerArea >= 0)
            {
                _hubSelectedArea = _hubPlayerArea;
                _statusLine = "ВЫ ЗДЕСЬ: " + _hubScheme.Areas[_hubPlayerArea].Title;
                RebuildHubRoute();
                QueueRedraw();
            }

            return;
        }

        SelectRoom(_playerRoomId);
    }

    /// <summary>
    /// Включает поиск по станции (служба/NPC/комната/лифт). Ввод строки идёт в <see cref="_Input"/>,
    /// поэтому WASD/стрелки при активном поиске не двигают выбор карты.
    /// </summary>
    public void BeginSearch()
    {
        if (!_isOpen || _plan is null)
        {
            return;
        }

        _searchActive = true;
        _searchSelected = 0;
        _statusLine = "ПОИСК: введите службу, NPC, код комнаты или «лифт» · Enter — выбрать · Esc — отмена";
        RefreshSearch();
        QueueRedraw();
    }

    /// <summary>Выключает поиск и очищает результаты (строка запроса сохраняется для подсказки).</summary>
    public void EndSearch()
    {
        if (!_searchActive)
        {
            return;
        }

        _searchActive = false;
        _hoverSearchHit = -1;
        _searchHits = Array.Empty<StationSearchHit>();
        QueueRedraw();
    }

    /// <summary>Задаёт строку поиска программно (мышь/тест) и обновляет результаты.</summary>
    /// <param name="query">Новая строка поиска.</param>
    public void SetSearchQuery(string? query)
    {
        _searchQuery = query ?? string.Empty;
        if (_searchQuery.Length > 24)
        {
            _searchQuery = _searchQuery.Substring(0, 24);
        }

        _searchSelected = 0;
        if (_searchActive)
        {
            RefreshSearch();
        }

        QueueRedraw();
    }

    /// <summary>Перемещает выбор в списке результатов поиска.</summary>
    /// <param name="delta">+1 — вниз, -1 — вверх.</param>
    public void MoveSearchSelection(int delta)
    {
        if (_searchHits.Count == 0)
        {
            return;
        }

        _searchSelected = ((_searchSelected + delta) % _searchHits.Count + _searchHits.Count) % _searchHits.Count;
        QueueRedraw();
    }

    /// <summary>Выбирает текущий результат поиска и завершает поиск.</summary>
    /// <returns><see langword="true"/>, если результат выбран.</returns>
    public bool CommitSearchHit()
    {
        if (!_searchActive || _searchHits.Count == 0)
        {
            return false;
        }

        return SelectSearchHit(_searchSelected);
    }

    /// <summary>Выбирает результат поиска по индексу и завершает поиск.</summary>
    /// <param name="index">Индекс в <see cref="SearchHits"/>.</param>
    /// <returns><see langword="true"/>, если результат выбран.</returns>
    public bool SelectSearchHit(int index)
    {
        if (index < 0 || index >= _searchHits.Count)
        {
            return false;
        }

        StationSearchHit hit = _searchHits[index];
        if (hit.LiftIndex >= 0)
        {
            _activeLiftIndex = hit.LiftIndex;
            RefreshLiftStatus();
        }

        EndSearch();
        if (hit.RoomId >= 0 && SelectRoom(hit.RoomId))
        {
            _statusLine = $"НАЙДЕНО: {hit.Title} · {hit.Subtitle} · T — вести, L — лифт";
            QueueRedraw();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Назначает выбранную комнату (или зону схемы хаба) целью навигации и закрывает карту:
    /// хаб получает маркер/подсказки в 3D по реальной геометрии.
    /// </summary>
    /// <returns><see langword="true"/>, если цель назначена.</returns>
    public bool RequestNavigation()
    {
        if (!_isOpen)
        {
            return false;
        }

        if (_showHubScheme && _hubScheme is not null)
        {
            if (_hubSelectedArea < 0 || _hubSelectedArea >= _hubScheme.Areas.Count)
            {
                return false;
            }

            HubAreaSpec area = _hubScheme.Areas[_hubSelectedArea];
            if (area.MegaRoomId >= 0)
            {
                _navTargetRoomId = area.MegaRoomId;
                _navTargetLabel = area.Title;
                NavigationTargetSelected?.Invoke(area.MegaRoomId, area.Title);
            }
            else
            {
                HubZoneNavigationSelected?.Invoke(area.ZoneId, area.Title);
            }

            _statusLine = "ВЕДЕНИЕ: " + area.Title;
            Close();
            return true;
        }

        if (_plan is null || _selectedRoomId < 0 || _selectedRoomId >= _plan.Rooms.Count)
        {
            return false;
        }

        StationRoom room = _plan.Rooms[_selectedRoomId];
        if (!IsRoomSelectable(room))
        {
            _statusLine = "ВЕДЕНИЕ: скрытая комната сначала должна быть найдена";
            QueueRedraw();
            return false;
        }

        _navTargetRoomId = room.Id;
        _navTargetLabel = room.Name;
        NavigationTargetSelected?.Invoke(room.Id, room.Name);
        _statusLine = "ВЕДЕНИЕ: " + room.Name;
        Close();
        return true;
    }

    /// <summary>
    /// Вызывает лифт для текущего маршрута (клавиша <c>L</c>): первый вертикальный переход
    /// маршрута. Если двери уже открыты на палубе игрока — начинается поездка на палубу маршрута.
    /// </summary>
    /// <returns><see langword="true"/>, если вызов/посадка приняты.</returns>
    public bool CallRouteLift()
    {
        if (!_isOpen || _plan is null || _navigator is null || _liftDirector is null)
        {
            return false;
        }

        if (_activeLiftIndex < 0 || _activeLiftIndex >= _navigator.Lifts.Count)
        {
            _statusLine = "ЛИФТ: выберите комнату на другой палубе — маршрут покажет лифт";
            QueueRedraw();
            return false;
        }

        StationLiftSpec lift = _navigator.Lifts[_activeLiftIndex];
        int playerDeck = _plan.Rooms[_playerRoomId].DeckIndex;
        StationLiftState state = _liftDirector.GetState(_activeLiftIndex);
        if (state.CanBoard && state.CabinDeck == playerDeck && _routeLiftTargetDeck >= 0)
        {
            if (_liftDirector.Board(_activeLiftIndex, _routeLiftTargetDeck))
            {
                _statusLine = $"ЛИФТ {lift.Label}: поездка на палубу {_plan.Decks[_routeLiftTargetDeck].Code}";
                RefreshLiftStatus();
                QueueRedraw();
                return true;
            }
        }

        if (_liftDirector.Call(_activeLiftIndex, playerDeck))
        {
            _statusLine = $"ЛИФТ {lift.Label}: вызов на палубу {_plan.Decks[playerDeck].Code}";
            RefreshLiftStatus();
            QueueRedraw();
            return true;
        }

        return false;
    }

    /// <summary>Обновляет результаты поиска по текущей строке (детерминированный порядок).</summary>
    private void RefreshSearch()
    {
        if (_navigator is null || !_searchActive)
        {
            _searchHits = Array.Empty<StationSearchHit>();
            return;
        }

        _searchHits = _navigator.Search(_searchQuery, 5);
        if (_searchSelected >= _searchHits.Count)
        {
            _searchSelected = Math.Max(0, _searchHits.Count - 1);
        }
    }

    /// <summary>Пересобирает строку статуса активного лифта (без обращения к времени/движку).</summary>
    private void RefreshLiftStatus()
    {
        if (_liftDirector is null || _navigator is null || _activeLiftIndex < 0
            || _activeLiftIndex >= _navigator.Lifts.Count)
        {
            _liftStatus = string.Empty;
            return;
        }

        StationLiftSpec lift = _navigator.Lifts[_activeLiftIndex];
        StationLiftState state = _liftDirector.GetState(_activeLiftIndex);
        _liftStatus = $"ЛИФТ {lift.Label} · {state.StatusLine}";
    }

    /// <summary>
    /// Продвигает детерминированный диспетчер лифтов на прошедшее время кадра. Время подаётся
    /// целыми миллисекундами, поэтому состояние не зависит от частоты кадров и рантайма.
    /// </summary>
    /// <param name="delta">Секунды с прошлого кадра.</param>
    private void AdvanceLifts(double delta)
    {
        if (_liftDirector is null || _activeLiftIndex < 0)
        {
            return;
        }

        _liftAccumulatorMs += delta * 1000.0;
        int step = (int)_liftAccumulatorMs;
        if (step <= 0)
        {
            return;
        }

        // Скачок кадра после паузы не должен «телепортировать» кабину: диспетчер тоже клампит шаг.
        step = (int)Math.Min(step, StationLiftDirector.MaxAdvanceMilliseconds);
        _liftAccumulatorMs -= step;
        _liftDirector.Advance(step);
        StationLiftState state = _liftDirector.GetState(_activeLiftIndex);
        RefreshLiftStatus();
        if (state.Phase != _lastLiftPhase || state.CabinDeck != _lastLiftDeck)
        {
            _lastLiftPhase = state.Phase;
            _lastLiftDeck = state.CabinDeck;
            if (state.Phase == StationLiftPhase.DoorsOpen && _plan is not null)
            {
                _statusLine = $"ЛИФТ: двери открыты · палуба {_plan.Decks[state.CabinDeck].Code}";
            }

            QueueRedraw();
        }
    }

    /// <summary>Циклически переключает фильтр служб: все → службы станции по порядку → все.</summary>
    public void CycleFilter()
    {
        if (_plan is null)
        {
            return;
        }

        if (_showHubScheme)
        {
            _statusLine = "ФИЛЬТР СЛУЖБ доступен на плане станций [G]";
            QueueRedraw();
            return;
        }

        List<StationServiceKind?> options = GetFilterOptions();
        int index = 0;
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i] == _filter)
            {
                index = i;
                break;
            }
        }

        _filter = options[(index + 1) % options.Count];
        if (_filter.HasValue)
        {
            int count = 0;
            for (int i = 0; i < _plan.Rooms.Count; i++)
            {
                StationRoom room = _plan.Rooms[i];
                if (!room.IsSecret && room.Service == _filter.Value)
                {
                    count++;
                }
            }

            _statusLine = $"ФИЛЬТР: {ServiceTitle(_filter.Value)} · комнат: {count}";
            StationRoom? selected = _plan.FindRoom(_selectedRoomId);
            if (selected is null || !MatchesFilter(selected))
            {
                JumpToMatchingRoom();
            }
        }
        else
        {
            _statusLine = "ФИЛЬТР СНЯТ · показаны все комнаты";
        }

        QueueRedraw();
    }

    /// <summary>Обрабатывает клавишу, как если бы её нажал игрок (для хоста и синтетических тестов).</summary>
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
            case Key.M:
                Close();
                return;
            case Key.Up:
            case Key.W:
                MoveSelection(0, -1);
                return;
            case Key.Down:
            case Key.S:
                MoveSelection(0, 1);
                return;
            case Key.Left:
            case Key.A:
                MoveSelection(-1, 0);
                return;
            case Key.Right:
            case Key.D:
                MoveSelection(1, 0);
                return;
            case Key.Q:
            case Key.Pageup:
                ChangeDeck(-1);
                return;
            case Key.E:
            case Key.Pagedown:
            case Key.Tab:
                ChangeDeck(1);
                return;
            case Key.F:
                CycleFilter();
                return;
            case Key.Slash:
                BeginSearch();
                return;
            case Key.T:
                RequestNavigation();
                return;
            case Key.L:
                if (_showHubScheme)
                {
                    _statusLine = "ЛИФТ доступен на плане палуб [G]";
                    QueueRedraw();
                    return;
                }

                CallRouteLift();
                return;
            case Key.Backspace:
                if (_searchActive)
                {
                    SetSearchQuery(_searchQuery.Length > 0 ? _searchQuery[..^1] : string.Empty);
                }

                return;
            case Key.G:
                ToggleHubScheme();
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                SelectPlayerRoom();
                return;
        }
    }

    /// <summary>
    /// Обрабатывает клавишу в режиме поиска: печатные символы идут в запрос, стрелки — выбор
    /// результата, Enter — переход к комнате, Esc — отмена поиска (карта остаётся открытой).
    /// </summary>
    /// <param name="code">Код клавиши.</param>
    /// <param name="unicode">Юникод-символ нажатия (учитывает раскладку).</param>
    private void HandleSearchKey(Key code, long unicode)
    {
        switch (code)
        {
            case Key.Escape:
                EndSearch();
                _statusLine = string.Empty;
                return;
            case Key.Enter:
            case Key.KpEnter:
                CommitSearchHit();
                return;
            case Key.Backspace:
                SetSearchQuery(_searchQuery.Length > 0 ? _searchQuery[..^1] : string.Empty);
                return;
            case Key.Up:
                MoveSearchSelection(-1);
                return;
            case Key.Down:
                MoveSearchSelection(1);
                return;
            case Key.Tab:
                EndSearch();
                return;
        }

        if (unicode >= 32L && unicode < 0x10000L)
        {
            char symbol = (char)unicode;
            if (!char.IsControl(symbol))
            {
                SetSearchQuery(_searchQuery + symbol);
            }
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition) => _isOpen;

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            _touch.Reset();
            PollGamepadShortcut();
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            return;
        }

        // Лифт живёт по тем же часам, что и карта: целые миллисекунды, без DateTime/таймеров.
        AdvanceLifts(delta);

        // Сырая клавиша уже обработана в _Input в этом кадре: не повторяем шаг через Controls.
        bool keyboardHandled = _rawKeyHandledFrame;
        _rawKeyHandledFrame = false;
        if (!keyboardHandled)
        {
            if (Controls.PressedOnce(InputAction.UiBack))
            {
                Close();
                return;
            }

            // Геймпад в схеме хаба: MapToggle (D-pad вправо / Y) переключает «план ↔ схема»,
            // а на плане палуб ведёт игрока к выбранной комнате (или сажает в вызванный лифт).
            if (Controls.LastDevice != InputDeviceKind.KeyboardMouse
                && Controls.PressedOnce(InputAction.MapToggle))
            {
                Controls.Consume(InputAction.MapToggle);
                if (_showHubScheme)
                {
                    ToggleHubScheme();
                }
                else if (_liftDirector is not null && _activeLiftIndex >= 0
                    && _liftDirector.GetState(_activeLiftIndex).CanBoard)
                {
                    CallRouteLift();
                }
                else
                {
                    RequestNavigation();
                }
            }

            if (Controls.PressedOnce(InputAction.UiTabNext) || Controls.RepeatPressed(InputAction.UiPageDown))
            {
                ChangeDeck(1);
            }
            else if (Controls.PressedOnce(InputAction.UiTabPrev) || Controls.RepeatPressed(InputAction.UiPageUp))
            {
                ChangeDeck(-1);
            }
            else if (Controls.RepeatPressed(InputAction.UiLeft))
            {
                MoveSelection(-1, 0);
            }
            else if (Controls.RepeatPressed(InputAction.UiRight))
            {
                MoveSelection(1, 0);
            }
            else if (Controls.RepeatPressed(InputAction.UiUp))
            {
                MoveSelection(0, -1);
            }
            else if (Controls.RepeatPressed(InputAction.UiDown))
            {
                MoveSelection(0, 1);
            }
            else if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
            {
                SelectPlayerRoom();
            }
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            Close();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
        {
            if (HandleShortcut && ShortcutPlan is not null && @event is InputEventKey shortcutKey
                && shortcutKey.Pressed && !shortcutKey.Echo
                && (shortcutKey.Keycode == Key.M || shortcutKey.PhysicalKeycode == Key.M)
                && (CanOpenShortcut is null || CanOpenShortcut()))
            {
                Open(ShortcutPlan, ShortcutState, PlayerRoomProvider?.Invoke() ?? -1);
                GetViewport()?.SetInputAsHandled();
            }

            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
            PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
            if (gesture is { } value)
            {
                if (value.Kind == PointerGestureKind.Tap)
                {
                    HandleClick(new Vector2(value.X, value.Y));
                }
                else if (value.Kind == PointerGestureKind.LongPress)
                {
                    Close();
                }
            }

            ConsumeInput();
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, motion.Position);
            UpdateHover(local);
            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, button.Position);
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleClick(local);
            }
            else if (button.ButtonIndex == MouseButton.Right)
            {
                Close();
            }
            else if (button.ButtonIndex == MouseButton.WheelUp)
            {
                ChangeDeck(-1);
            }
            else if (button.ButtonIndex == MouseButton.WheelDown)
            {
                ChangeDeck(1);
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventKey { Pressed: true } key && !key.Echo)
        {
            Key code = key.Keycode != Key.None ? key.Keycode : key.PhysicalKeycode;
            _rawKeyHandledFrame = true;
            if (_searchActive)
            {
                // При активном поиске весь ввод уходит в строку: WASD — это буквы, а не выбор комнаты.
                HandleSearchKey(code, key.Unicode);
                ConsumeInput();
                return;
            }

            if (code == Key.M)
            {
                // Повторное M закрывает карту (как и подсказка в шапке «M / Esc — закрыть»).
                Close();
            }
            else if (code != Key.Escape)
            {
                // Esc закрывается в _Process через Controls.PressedOnce(UiBack): так хаб успевает
                // обработать кадр ещё заблокированным и не получает Esc как паузу/выход.
                HandleKey(code);
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void ConsumeInput() => GetViewport()?.SetInputAsHandled();

    /// <summary>
    /// Открытие карты с геймпада (D-pad вправо / MapToggle): клавиша M обрабатывается в <see cref="_Input"/>,
    /// а геймпад приходит через действия <c>Controls</c>.
    /// </summary>
    private void PollGamepadShortcut()
    {
        if (!HandleShortcut || ShortcutPlan is null || !IsInsideTree())
        {
            return;
        }

        if (Controls.LastDevice == InputDeviceKind.KeyboardMouse)
        {
            return;
        }

        if (!Controls.PressedOnce(InputAction.MapToggle))
        {
            return;
        }

        if (CanOpenShortcut is not null && !CanOpenShortcut())
        {
            return;
        }

        Controls.Consume(InputAction.MapToggle);
        Open(ShortcutPlan, ShortcutState, PlayerRoomProvider?.Invoke() ?? -1);
        GetViewport()?.SetInputAsHandled();
    }

    private static int CountServices(MegaStationPlan plan)
    {
        var services = new HashSet<StationServiceKind>();
        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (room.IsSecret)
            {
                continue;
            }

            if (room.Service.HasValue)
            {
                services.Add(room.Service.Value);
            }

            if (room.Services is not null)
            {
                for (int s = 0; s < room.Services.Count; s++)
                {
                    services.Add(room.Services[s]);
                }
            }
        }

        return services.Count;
    }

    private void HandleClick(Vector2 local)
    {
        if (HubModeButtonRect().HasPoint(local))
        {
            ToggleHubScheme();
            return;
        }

        if (_showHubScheme)
        {
            HandleHubSchemeClick(local);
            return;
        }

        if (SearchButtonRect().HasPoint(local))
        {
            BeginSearch();
            return;
        }

        if (LiftButtonRect().HasPoint(local))
        {
            CallRouteLift();
            return;
        }

        if (_searchActive)
        {
            int hit = SearchHitAt(local);
            if (hit >= 0)
            {
                SelectSearchHit(hit);
                return;
            }
        }

        if (FilterButtonRect().HasPoint(local))
        {
            CycleFilter();
            return;
        }

        List<(int DeckIndex, Rect2 Rect)> tabs = GetDeckTabRects();
        for (int i = 0; i < tabs.Count; i++)
        {
            if (tabs[i].Rect.HasPoint(local))
            {
                SelectDeck(tabs[i].DeckIndex);
                return;
            }
        }

        if (_plan is null)
        {
            return;
        }

        StationDeck? deck = _plan.FindDeck(_selectedDeckIndex);
        if (deck is null || !new Rect2(MapX, MapY, MapW, MapH).HasPoint(local))
        {
            return;
        }

        Vector2 design = local;
        float scale = MapScale(deck);
        Vector2 origin = MapOrigin(deck);
        for (int i = 0; i < deck.RoomIds.Count; i++)
        {
            StationRoom room = _plan.Rooms[deck.RoomIds[i]];
            if (!IsRoomSelectable(room))
            {
                continue;
            }

            Rect2 rect = RoomRect(room, origin, scale);
            if (rect.HasPoint(design))
            {
                SelectRoom(room.Id);
                return;
            }
        }
    }

    private void UpdateHover(Vector2 local)
    {
        int newHoverRoom = -1;
        int newHoverDeck = -1;
        if (_showHubScheme)
        {
            int newHoverArea = HubAreaAtPoint(local);
            if (newHoverArea != _hubHoverArea)
            {
                _hubHoverArea = newHoverArea;
                QueueRedraw();
            }

            return;
        }

        List<(int DeckIndex, Rect2 Rect)> tabs = GetDeckTabRects();
        int hoverHit = _searchActive ? SearchHitAt(local) : -1;
        if (hoverHit != _hoverSearchHit)
        {
            _hoverSearchHit = hoverHit;
            QueueRedraw();
        }

        for (int i = 0; i < tabs.Count; i++)
        {
            if (tabs[i].Rect.HasPoint(local))
            {
                newHoverDeck = tabs[i].DeckIndex;
                break;
            }
        }

        if (newHoverDeck < 0 && _plan is not null && new Rect2(MapX, MapY, MapW, MapH).HasPoint(local))
        {
            StationDeck? deck = _plan.FindDeck(_selectedDeckIndex);
            if (deck is not null)
            {
                Vector2 origin = MapOrigin(deck);
                float scale = MapScale(deck);
                for (int i = 0; i < deck.RoomIds.Count; i++)
                {
                    StationRoom room = _plan.Rooms[deck.RoomIds[i]];
                    if (IsRoomSelectable(room) && RoomRect(room, origin, scale).HasPoint(local))
                    {
                        newHoverRoom = room.Id;
                        break;
                    }
                }
            }
        }

        if (newHoverRoom != _hoverRoomId || newHoverDeck != _hoverDeckIndex)
        {
            _hoverRoomId = newHoverRoom;
            _hoverDeckIndex = newHoverDeck;
            QueueRedraw();
        }
    }

    // ------------------------------------------------------------------ Состояние/выбор

    private bool IsDeckRevealed(int deckIndex)
    {
        if (_plan is null || deckIndex < 0 || deckIndex >= _plan.Decks.Count)
        {
            return false;
        }

        StationDeck deck = _plan.Decks[deckIndex];
        if (!deck.IsSecret)
        {
            return true;
        }

        for (int i = 0; i < _plan.Secrets.Count; i++)
        {
            StationSecret secret = _plan.Secrets[i];
            if (secret.DeckIndex == deckIndex && _state is not null && _state.IsSecretDiscovered(secret.Id))
            {
                return true;
            }
        }

        return false;
    }

    private List<int> GetRevealedDeckIndexes()
    {
        var result = new List<int>();
        if (_plan is null)
        {
            return result;
        }

        for (int d = 0; d < _plan.Decks.Count; d++)
        {
            if (IsDeckRevealed(d))
            {
                result.Add(d);
            }
        }

        return result;
    }

    private StationSecret? FindHiddenRoomSecret(StationRoom room)
    {
        if (_plan is null || !room.IsSecret)
        {
            return null;
        }

        for (int i = 0; i < _plan.Secrets.Count; i++)
        {
            StationSecret secret = _plan.Secrets[i];
            if (secret.IsHiddenRoom && secret.RoomId == room.Id)
            {
                return secret;
            }
        }

        return null;
    }

    private bool IsRoomSelectable(StationRoom room)
    {
        if (!room.IsSecret)
        {
            return true;
        }

        StationSecret? secret = FindHiddenRoomSecret(room);
        if (secret is not null)
        {
            return _state?.IsSecretDiscovered(secret.Id) == true;
        }

        return _plan is not null && _plan.Decks[room.DeckIndex].IsSecret && IsDeckRevealed(room.DeckIndex);
    }

    private bool IsRoomKnownForMap(StationRoom room)
    {
        if (_plan is null || _state is null)
        {
            return false;
        }

        if (room.IsSecret)
        {
            return IsRoomSelectable(room) && (_state.IsRoomKnown(room.Id) || IsDeckRevealed(room.DeckIndex));
        }

        if (_state.IsRoomKnown(room.Id))
        {
            return true;
        }

        return _plan.Decks[room.DeckIndex].IsSecret && IsDeckRevealed(room.DeckIndex);
    }

    private bool MatchesFilter(StationRoom room)
    {
        if (!_filter.HasValue)
        {
            return true;
        }

        return room.Service == _filter.Value || (room.Services is not null && room.Services.Contains(_filter.Value));
    }

    private int PickDefaultRoomOnDeck(int deckIndex)
    {
        if (_plan is null)
        {
            return -1;
        }

        StationDeck? deck = _plan.FindDeck(deckIndex);
        if (deck is null || deck.RoomIds.Count == 0)
        {
            return -1;
        }

        bool playerOnDeck = _playerRoomId >= 0 && _playerRoomId < _plan.Rooms.Count
            && _plan.Rooms[_playerRoomId].DeckIndex == deckIndex
            && IsRoomSelectable(_plan.Rooms[_playerRoomId]);
        if (playerOnDeck)
        {
            return _playerRoomId;
        }

        int fallback = -1;
        for (int i = 0; i < deck.RoomIds.Count; i++)
        {
            StationRoom room = _plan.Rooms[deck.RoomIds[i]];
            if (!IsRoomSelectable(room))
            {
                continue;
            }

            fallback = fallback < 0 ? room.Id : fallback;
            if (IsRoomKnownForMap(room) && MatchesFilter(room))
            {
                return room.Id;
            }
        }

        return fallback;
    }

    private void JumpToMatchingRoom()
    {
        if (_plan is null)
        {
            return;
        }

        StationDeck? deck = _plan.FindDeck(_selectedDeckIndex);
        if (deck is not null)
        {
            for (int i = 0; i < deck.RoomIds.Count; i++)
            {
                StationRoom room = _plan.Rooms[deck.RoomIds[i]];
                if (!room.IsSecret && MatchesFilter(room))
                {
                    _selectedRoomId = room.Id;
                    RebuildRoute();
                    return;
                }
            }
        }

        for (int i = 0; i < _plan.Rooms.Count; i++)
        {
            StationRoom room = _plan.Rooms[i];
            if (!room.IsSecret && MatchesFilter(room))
            {
                _selectedDeckIndex = room.DeckIndex;
                _selectedRoomId = room.Id;
                RebuildRoute();
                return;
            }
        }
    }

    private List<StationServiceKind?> GetFilterOptions()
    {
        var options = new List<StationServiceKind?> { null };
        if (_plan is null)
        {
            return options;
        }

        var present = new HashSet<StationServiceKind>();
        for (int i = 0; i < _plan.Rooms.Count; i++)
        {
            StationRoom room = _plan.Rooms[i];
            if (!room.IsSecret && room.Service.HasValue)
            {
                present.Add(room.Service.Value);
            }
        }

        foreach (StationServiceKind service in Enum.GetValues(typeof(StationServiceKind)))
        {
            if (present.Contains(service))
            {
                options.Add(service);
            }
        }

        return options;
    }

    private void RebuildRoute()
    {
        _route.Clear();
        _routeRooms.Clear();
        _routeEdges.Clear();
        _routeLiftIndexes.Clear();
        _routeLiftTargetDeck = -1;
        _activeLiftIndex = -1;
        _liftStatus = string.Empty;
        if (_plan is null || _selectedRoomId < 0 || _selectedRoomId >= _plan.Rooms.Count)
        {
            return;
        }

        if (_selectedRoomId == _playerRoomId)
        {
            _route.Add(_selectedRoomId);
            _routeRooms.Add(_selectedRoomId);
            return;
        }

        StationRoom selected = _plan.Rooms[_selectedRoomId];
        List<int> route = _plan.ComputeRoute(_playerRoomId, _selectedRoomId, allowSecrets: false);
        if (route.Count == 0 && selected.IsSecret && IsRoomSelectable(selected))
        {
            route = _plan.ComputeRoute(_playerRoomId, _selectedRoomId, allowSecrets: true);
        }

        _route.AddRange(route);
        for (int i = 0; i < route.Count; i++)
        {
            _routeRooms.Add(route[i]);
            if (i + 1 < route.Count)
            {
                _routeEdges.Add((route[i], route[i + 1]));
            }
        }

        CollectRouteLifts();
    }

    /// <summary>
    /// Собирает лифты маршрута по реальным вертикальным связям: первый используется кнопкой вызова,
    /// остальные подхватываются после поездки. Маршрут в пределах палубы лифтов не даёт.
    /// </summary>
    private void CollectRouteLifts()
    {
        if (_navigator is null || _route.Count < 2)
        {
            return;
        }

        for (int i = 1; i < _route.Count; i++)
        {
            StationRoom previous = _plan!.Rooms[_route[i - 1]];
            StationRoom current = _plan.Rooms[_route[i]];
            if (previous.DeckIndex == current.DeckIndex)
            {
                continue;
            }

            for (int l = 0; l < _navigator.Lifts.Count; l++)
            {
                StationLiftSpec lift = _navigator.Lifts[l];
                bool pairs = (lift.RoomAId == previous.Id && lift.RoomBId == current.Id)
                    || (lift.RoomAId == current.Id && lift.RoomBId == previous.Id);
                if (!pairs)
                {
                    continue;
                }

                _routeLiftIndexes.Add(lift.Index);
                if (_routeLiftTargetDeck < 0)
                {
                    _routeLiftTargetDeck = current.DeckIndex;
                }

                break;
            }
        }

        if (_routeLiftIndexes.Count > 0)
        {
            _activeLiftIndex = _routeLiftIndexes[0];
            // Выбор маршрута сам вызывает кабину (как кнопка у шахты): это подсказка на карте,
            // игрок не телепортируется — поездка идёт по реальной вертикальной связи.
            if (_liftDirector is not null && _plan is not null)
            {
                StationLiftState state = _liftDirector.GetState(_activeLiftIndex);
                if (state.Phase == StationLiftPhase.Idle)
                {
                    _liftDirector.Call(_activeLiftIndex, _plan.Rooms[_playerRoomId].DeckIndex);
                }
            }

            RefreshLiftStatus();
        }
    }

    private bool IsRouteEdge(int a, int b)
    {
        for (int i = 0; i < _routeEdges.Count; i++)
        {
            if ((_routeEdges[i].RoomA == a && _routeEdges[i].RoomB == b)
                || (_routeEdges[i].RoomA == b && _routeEdges[i].RoomB == a))
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ Геометрия карты

    private static float MapScale(StationDeck deck)
    {
        float sx = (MapW - 20f) / Math.Max(1, deck.GridWidth);
        float sy = (MapH - 20f) / Math.Max(1, deck.GridDepth);
        return Math.Max(0.5f, Math.Min(sx, sy));
    }

    private static Vector2 MapOrigin(StationDeck deck)
    {
        float scale = MapScale(deck);
        float usedW = deck.GridWidth * scale;
        float usedH = deck.GridDepth * scale;
        return new Vector2(
            MapX + ((MapW - usedW) * 0.5f),
            MapY + ((MapH - usedH) * 0.5f));
    }

    private static Rect2 RoomRect(StationRoom room, Vector2 origin, float scale)
    {
        var pos = new Vector2(origin.X + (room.X * scale), origin.Y + (room.Y * scale));
        var size = new Vector2(Math.Max(4f, (room.Width * scale) - 1f), Math.Max(4f, (room.Depth * scale) - 1f));
        return new Rect2(pos, size);
    }

    private static Rect2 FilterButtonRect() => new(488f, LegendY - 1f, 140f, 20f);

    /// <summary>Кнопка «ПОИСК» в нижней части информационной колонки.</summary>
    private static Rect2 SearchButtonRect() => new(InfoX + 1f, InfoY + InfoH - 24f, 92f, 20f);

    /// <summary>Кнопка «ЛИФТ» рядом с поиском (вызов/посадка по маршруту).</summary>
    private static Rect2 LiftButtonRect() => new(InfoX + 97f, InfoY + InfoH - 24f, InfoW - 98f, 20f);

    /// <summary>Прямоугольник строки результата поиска по индексу.</summary>
    /// <param name="index">Индекс результата.</param>
    private static Rect2 SearchHitRect(int index)
        => new(InfoX + 4f, InfoY + 58f + (index * 34f), InfoW - 8f, 32f);

    /// <summary>Индекс результата поиска под курсором или -1.</summary>
    /// <param name="local">Локальная точка клика.</param>
    private int SearchHitAt(Vector2 local)
    {
        if (!_searchActive)
        {
            return -1;
        }

        for (int i = 0; i < _searchHits.Count && i < 5; i++)
        {
            if (SearchHitRect(i).HasPoint(local))
            {
                return i;
            }
        }

        return -1;
    }

    private List<(int DeckIndex, Rect2 Rect)> GetDeckTabRects()
    {
        var result = new List<(int DeckIndex, Rect2 Rect)>();
        List<int> revealed = GetRevealedDeckIndexes();
        if (revealed.Count == 0)
        {
            return result;
        }

        const float startX = 16f;
        const float totalWidth = 608f;
        const float gap = 2f;
        float width = Math.Min(66f, (totalWidth - (gap * (revealed.Count - 1))) / revealed.Count);
        for (int i = 0; i < revealed.Count; i++)
        {
            result.Add((revealed[i], new Rect2(startX + (i * (width + gap)), TabsY, width, TabsH)));
        }

        return result;
    }

    // ------------------------------------------------------------------ Рисование

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _plan is null || _state is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, new Vector2(640f, 480f)), StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, StationHubUiTheme.Green, false, 2f);
        DrawRect(new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)), StationHubUiTheme.DimBorder, false, 1f);

        DrawHeader(font);
        DrawTabs(font);
        if (_showHubScheme && _hubScheme is not null)
        {
            DrawHubScheme(font);
            DrawHubInfoPanel(font);
        }
        else
        {
            DrawMap(font);
            DrawInfoPanel(font);
        }

        DrawHubModeButton(font);
        DrawLegend(font);
        DrawFooter(font);
    }

    private void DrawHeader(Font font)
    {
        string title = StationHubUiTheme.FitSingleLine(
            font,
            $"КАРТА СТАНЦИИ · {_plan!.Name.ToUpperInvariant()}",
            PanelW - 180f,
            TitleFont);
        DrawString(font, new Vector2(PanelX + 9f, PanelY + 20f), title, HorizontalAlignment.Left, -1f, TitleFont, StationHubUiTheme.Green);
        string closeHint = "M / Esc — закрыть";
        float closeWidth = font.GetStringSize(closeHint, HorizontalAlignment.Left, -1f, HeaderFont).X;
        DrawString(
            font,
            new Vector2(PanelX + PanelW - 9f - closeWidth, PanelY + 19f),
            closeHint,
            HorizontalAlignment.Left,
            -1f,
            HeaderFont,
            StationHubUiTheme.TextDim);

        int secretRooms = _plan.SecretRoomCount;
        string info = _showHubScheme && _hubScheme is not null
            ? $"СХЕМА ХАБА · зон {_hubScheme.Areas.Count} · проёмов {_hubScheme.Passages.Count} · комнат {_hubScheme.RoomCount} · связана из зала: {(_hubScheme.IsConnectedFrom(_hubScheme.EntryAreaId) ? "да" : "нет")} · якорей {_hubScheme.Areas.Count(area => area.AnchorValue != 0UL)}"
            : $"{_plan.StationTypeName} · {TierTitle(_plan.Tier)} · палуб {_plan.Decks.Count} · комнат {_plan.Rooms.Count} (скрытых {secretRooms}) · служб {_serviceCount} · тайн {_plan.Secrets.Count} · население {_plan.Population} · {_plan.ReligionName}";
        info = StationHubUiTheme.FitSingleLine(font, info, PanelW - 22f, HeaderFont);
        DrawString(font, new Vector2(PanelX + 9f, PanelY + 35f), info, HorizontalAlignment.Left, -1f, HeaderFont, StationHubUiTheme.Cyan);
    }

    private static Rect2 HubModeButtonRect() => new(MapX + MapW - 118f, MapY + 4f, 110f, 16f);

    private void DrawHubModeButton(Font font)
    {
        Rect2 rect = HubModeButtonRect();
        bool available = _hubScheme is not null || HubSchemeProvider is not null;
        DrawRect(rect, StationHubUiTheme.CardBg);
        DrawRect(rect, _showHubScheme ? StationHubUiTheme.Green : StationHubUiTheme.DimBorder, false, 1f);
        string label = _showHubScheme ? "ПЛАН [G]" : "СХЕМА ХАБА [G]";
        label = StationHubUiTheme.FitSingleLine(font, label, rect.Size.X - 8f, SmallFont);
        Color color = !available
            ? StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.6f)
            : _showHubScheme ? StationHubUiTheme.Green : StationHubUiTheme.TextMain;
        DrawString(font, new Vector2(rect.Position.X + 4f, rect.Position.Y + 12f), label, HorizontalAlignment.Left, rect.Size.X - 8f, SmallFont, color);
    }

    private void DrawTabs(Font font)
    {
        if (_showHubScheme && _hubScheme is not null)
        {
            string caption = $"СХЕМА ХАБА · ЗОН {_hubScheme.Areas.Count} · ПРОЁМОВ {_hubScheme.Passages.Count} · ЯРУСОВ {_hubScheme.LevelCount}";
            caption = StationHubUiTheme.FitSingleLine(font, caption, PanelW - 20f, HeaderFont);
            DrawString(font, new Vector2(PanelX + 16f, TabsY + 14f), caption, HorizontalAlignment.Left, PanelW - 32f, HeaderFont, StationHubUiTheme.Green);
            return;
        }

        List<(int DeckIndex, Rect2 Rect)> tabs = GetDeckTabRects();
        for (int i = 0; i < tabs.Count; i++)
        {
            int deckIndex = tabs[i].DeckIndex;
            Rect2 rect = tabs[i].Rect;
            StationDeck deck = _plan!.Decks[deckIndex];
            bool selected = deckIndex == _selectedDeckIndex;
            bool hovered = deckIndex == _hoverDeckIndex;
            Color fill = selected ? StationHubUiTheme.WithAlpha(StationHubUiTheme.Highlight, 0.9f) : StationHubUiTheme.CardBg;
            Color border = selected ? StationHubUiTheme.Green : hovered ? StationHubUiTheme.Cyan : StationHubUiTheme.DimBorder;
            DrawRect(rect, fill);
            DrawRect(rect, border, false, selected ? 2f : 1f);
            string label = deck.IsSecret ? "? " + deck.Code : deck.Code;
            DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + 14f), label, HorizontalAlignment.Center, rect.Size.X, 9, selected ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);
        }

        StationDeck? current = _plan!.FindDeck(_selectedDeckIndex);
        if (current is not null)
        {
            string deckName = current.IsSecret ? "Скрытая палуба «???»" : current.Name;
            string deckLine = $"{current.Code} · {deckName}";
            float available = 606f - (tabs.Count * 60f);
            if (available > 80f)
            {
                deckLine = StationHubUiTheme.FitSingleLine(font, deckLine, 170f, HeaderFont);
                DrawString(font, new Vector2(PanelX + PanelW - 10f - 168f, PanelY + 61f), deckLine, HorizontalAlignment.Right, 168f, HeaderFont, StationHubUiTheme.TextDim);
            }
        }
    }

    private void DrawMap(Font font)
    {
        StationDeck? deck = _plan!.FindDeck(_selectedDeckIndex);
        var mapRect = new Rect2(MapX, MapY, MapW, MapH);
        DrawRect(mapRect, MapBg);
        DrawRect(mapRect, StationHubUiTheme.DimBorder, false, 1f);
        if (deck is null)
        {
            return;
        }

        float scale = MapScale(deck);
        Vector2 origin = MapOrigin(deck);

        // Сетка палубы (лёгкие линии каждые 10 ячеек).
        for (int gx = 0; gx <= deck.GridWidth; gx += 10)
        {
            float x = origin.X + (gx * scale);
            DrawLine(new Vector2(x, origin.Y), new Vector2(x, origin.Y + (deck.GridDepth * scale)), new Color(1f, 1f, 1f, 0.04f), 1f);
        }

        for (int gy = 0; gy <= deck.GridDepth; gy += 10)
        {
            float y = origin.Y + (gy * scale);
            DrawLine(new Vector2(origin.X, y), new Vector2(origin.X + (deck.GridWidth * scale), y), new Color(1f, 1f, 1f, 0.04f), 1f);
        }

        // Связи на палубе.
        for (int i = 0; i < _plan.Connections.Count; i++)
        {
            StationConnection c = _plan.Connections[i];
            if (c.IsVertical || c.DeckA != _selectedDeckIndex || c.DeckB != _selectedDeckIndex)
            {
                continue;
            }

            StationRoom a = _plan.Rooms[c.RoomAId];
            StationRoom b = _plan.Rooms[c.RoomBId];
            bool selectableA = IsRoomSelectable(a);
            bool selectableB = IsRoomSelectable(b);
            if (!selectableA || !selectableB)
            {
                continue;
            }

            Vector2 pa = RoomRect(a, origin, scale).GetCenter();
            Vector2 pb = RoomRect(b, origin, scale).GetCenter();
            bool onRoute = IsRouteEdge(c.RoomAId, c.RoomBId);
            Color color;
            float width;
            if (onRoute)
            {
                color = RouteEdge;
                width = 2.4f;
            }
            else if (c.IsSecret)
            {
                color = new Color(Violet.R, Violet.G, Violet.B, 0.7f);
                width = 1.4f;
            }
            else
            {
                color = c.IsLoop ? StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.55f) : CorridorColor;
                width = c.IsLoop ? 1.4f : 1f;
            }

            DrawLine(pa, pb, color, width);
        }

        // Комнаты.
        for (int i = 0; i < deck.RoomIds.Count; i++)
        {
            StationRoom room = _plan.Rooms[deck.RoomIds[i]];
            Rect2 rect = RoomRect(room, origin, scale);
            bool selectable = IsRoomSelectable(room);
            bool known = IsRoomKnownForMap(room);
            bool selected = room.Id == _selectedRoomId;
            bool player = room.Id == _playerRoomId;
            bool hovered = room.Id == _hoverRoomId;

            if (!selectable || !known)
            {
                DrawRect(rect, UnknownBg);
                Color unknownBorder = selected ? StationHubUiTheme.Green : hovered ? StationHubUiTheme.Cyan : StationHubUiTheme.DimBorder;
                DrawRect(rect, unknownBorder, false, selected ? 2f : 1f);
                if (rect.Size.X >= 16f && rect.Size.Y >= 12f)
                {
                    DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + (rect.Size.Y * 0.5f) + 3f), "???", HorizontalAlignment.Center, rect.Size.X, SmallFont, StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.75f));
                }

                if (player)
                {
                    DrawCircle(rect.Position + new Vector2(4f, 4f), 2.4f, StationHubUiTheme.Yellow);
                }

                continue;
            }

            Color serviceColor = RoomColor(room);
            bool matchesFilter = MatchesFilter(room);
            bool onRoute = _routeRooms.Contains(room.Id);
            float fillAlpha = matchesFilter ? 0.26f : 0.09f;
            DrawRect(rect, new Color(serviceColor.R, serviceColor.G, serviceColor.B, fillAlpha));

            Color border;
            float borderWidth;
            if (player)
            {
                border = StationHubUiTheme.Yellow;
                borderWidth = 2.6f;
            }
            else if (selected)
            {
                border = StationHubUiTheme.Green;
                borderWidth = 2.4f;
            }
            else if (onRoute)
            {
                border = Orange;
                borderWidth = 1.8f;
            }
            else if (room.IsSecret)
            {
                border = Violet;
                borderWidth = 1.4f;
            }
            else
            {
                border = StationHubUiTheme.WithAlpha(serviceColor, matchesFilter ? 0.9f : 0.35f);
                borderWidth = 1f;
            }

            DrawRect(rect, border, false, borderWidth);
            if (hovered && !selected)
            {
                DrawRect(rect, StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.55f), false, 1f);
            }

            if (rect.Size.X >= 20f && rect.Size.Y >= 14f)
            {
                Color textColor = matchesFilter ? StationHubUiTheme.TextMain : StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.55f);
                DrawString(font, new Vector2(rect.Position.X + 2f, rect.Position.Y + 8f), room.Code, HorizontalAlignment.Left, rect.Size.X - 3f, RoomCodeFont, StationHubUiTheme.WithAlpha(textColor, 0.8f));
                string glyph = IconGlyph(room.IconKey);
                int glyphSize = rect.Size.Y >= 28f ? 10 : 8;
                DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + (rect.Size.Y * 0.62f)), glyph, HorizontalAlignment.Center, rect.Size.X, glyphSize, StationHubUiTheme.WithAlpha(StationHubUiTheme.TextMain, matchesFilter ? 0.95f : 0.4f));
            }

            if (player)
            {
                DrawCircle(rect.Position + new Vector2(4f, 4f), 2.6f, StationHubUiTheme.Yellow);
                if (rect.Size.X >= 34f && rect.Size.Y >= 22f)
                {
                    DrawString(font, new Vector2(rect.Position.X + 2f, rect.Position.Y + rect.Size.Y - 2f), "ВЫ", HorizontalAlignment.Left, rect.Size.X - 3f, 7, StationHubUiTheme.Yellow);
                }
            }

            // Маркер лифта/вертикальной связи.
            // Маркер лифта: реальная вертикальная связь плана и палуба кабины (детерминированный диспетчер).
            string liftBadge = string.Empty;
            Color liftBadgeColor = StationHubUiTheme.Cyan;
            if (_navigator is not null)
            {
                for (int l = 0; l < _navigator.Lifts.Count; l++)
                {
                    StationLiftSpec spec = _navigator.Lifts[l];
                    if (spec.RoomAId != room.Id && spec.RoomBId != room.Id)
                    {
                        continue;
                    }

                    StationLiftState? liftState = _liftDirector?.GetState(spec.Index);
                    liftBadge = liftState is null ? "ЛФ" : $"↕{liftState.CabinDeck + 1}";
                    liftBadgeColor = _routeLiftIndexes.Contains(spec.Index) ? Orange : StationHubUiTheme.Cyan;
                    break;
                }
            }

            if (liftBadge.Length > 0 && rect.Size.X >= 26f)
            {
                DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + rect.Size.Y - 2f), liftBadge, HorizontalAlignment.Right, rect.Size.X - 2f, 7, liftBadgeColor);
            }

            // Маркер узла-якоря текущего 3D-хаба (комната, в которую ведёт зона хаба).
            if (room.IsHubAnchor && room.HubRoomId.Length > 0 && rect.Size.X >= 16f && rect.Size.Y >= 12f)
            {
                DrawCircle(rect.Position + new Vector2(rect.Size.X - 4f, 4f), 2.0f, StationHubUiTheme.Cyan);
            }
        }
    }

    private void DrawInfoPanel(Font font)
    {
        var infoRect = new Rect2(InfoX, InfoY, InfoW, InfoH);
        DrawRect(infoRect, StationHubUiTheme.InsetBg);
        DrawRect(infoRect, StationHubUiTheme.DimBorder, false, 1f);
        if (_plan is null || _state is null)
        {
            return;
        }

        if (_searchActive)
        {
            DrawSearchPanel(font);
            DrawNavButtons(font);
            return;
        }

        float x = InfoX + 8f;
        float width = InfoW - 16f;
        float y = InfoY + 14f;
        StationRoom? room = _plan.FindRoom(_selectedRoomId);
        if (room is null)
        {
            DrawString(font, new Vector2(x, y), "Комната не выбрана", HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.TextDim);
            return;
        }

        bool selectable = IsRoomSelectable(room);
        bool known = IsRoomKnownForMap(room);
        if (!selectable || !known)
        {
            DrawString(font, new Vector2(x, y), "??? · НЕИЗВЕСТНАЯ КОМНАТА", HorizontalAlignment.Left, width, InfoTitleFont, StationHubUiTheme.TextDim);
            y += 16f;
            string text = room.IsSecret
                ? "Здесь что-то скрыто. Слушайте слухи, осматривайте стены и вентиляцию."
                : "Комната ещё не исследована. Загляните в неё или расспросите местных.";
            text = StationHubUiTheme.FitMultiline(font, text, width, InfoFont, 4, out _);
            DrawMultilineString(font, new Vector2(x, y), text, HorizontalAlignment.Left, width, InfoFont, 4, StationHubUiTheme.TextDim);
            return;
        }

        string title = StationHubUiTheme.FitMultiline(font, room.Name, width, InfoTitleFont, 2, out _);
        DrawMultilineString(font, new Vector2(x, y), title, HorizontalAlignment.Left, width, InfoTitleFont, 2, room.IsSecret ? Violet : StationHubUiTheme.Green);
        y += 28f;

        StationDeck? deck = _plan.FindDeck(room.DeckIndex);
        string badge = room.IsSecret ? " · ТАЙНА" : string.Empty;
        string codeLine = $"{room.Code} · палуба {deck?.Code ?? "?"}{badge}";
        DrawString(font, new Vector2(x, y), StationHubUiTheme.FitSingleLine(font, codeLine, width, SmallFont), HorizontalAlignment.Left, width, SmallFont, room.IsSecret ? Violet : StationHubUiTheme.Cyan);
        y += 13f;

        if (room.IsHubAnchor && !string.IsNullOrEmpty(room.HubRoomId))
        {
            string anchorLine = "УЗЕЛ ХАБА: " + room.HubRoomId;
            DrawString(font, new Vector2(x, y), StationHubUiTheme.FitSingleLine(font, anchorLine, width, SmallFont), HorizontalAlignment.Left, width, SmallFont, StationHubUiTheme.Green);
            y += 11f;
        }

        string services = room.Service.HasValue ? ServiceTitle(room.Service.Value) : "нет службы";
        DrawString(font, new Vector2(x, y), StationHubUiTheme.FitSingleLine(font, "СЛУЖБА: " + services, width, InfoFont), HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.Yellow);
        y += 12f;

        string description = StationHubUiTheme.FitMultiline(font, room.Description, width, InfoFont, 3, out _);
        DrawMultilineString(font, new Vector2(x, y), description, HorizontalAlignment.Left, width, InfoFont, 3, StationHubUiTheme.TextMain);
        y += 43f;

        string slots = BuildSlotsLine(room);
        if (slots.Length > 0)
        {
            string slotText = StationHubUiTheme.FitMultiline(font, "ТОЧКИ: " + slots, width, InfoFont, 2, out _);
            DrawMultilineString(font, new Vector2(x, y), slotText, HorizontalAlignment.Left, width, InfoFont, 2, StationHubUiTheme.TextDim);
            y += 30f;
        }

        y = DrawSecretsAndRumors(font, room, x, y, width);
        y = Math.Min(y, InfoY + InfoH - 56f);

        if (room.Id == _playerRoomId)
        {
            DrawString(font, new Vector2(x, y), "ВЫ ЗДЕСЬ", HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.Yellow);
            y += 12f;
        }
        else if (_route.Count > 0)
        {
            int transitions = _route.Count - 1;
            var decksOnRoute = new HashSet<int>();
            for (int i = 0; i < _route.Count; i++)
            {
                decksOnRoute.Add(_plan.Rooms[_route[i]].DeckIndex);
            }

            string routeLine = $"МАРШРУТ: {transitions} переходов · палуб {decksOnRoute.Count}";
            DrawString(font, new Vector2(x, y), StationHubUiTheme.FitSingleLine(font, routeLine, width, InfoFont), HorizontalAlignment.Left, width, InfoFont, Orange);
            y += 12f;
        }
        else
        {
            DrawString(font, new Vector2(x, y), "Маршрут не найден", HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.TextDim);
            y += 12f;
        }

        // Лифт маршрута: реальная вертикальная связь плана + детерминированный статус кабины.
        if (_liftStatus.Length > 0 && y < InfoY + InfoH - 28f)
        {
            StationLiftState? liftState = _activeLiftIndex >= 0 ? _liftDirector?.GetState(_activeLiftIndex) : null;
            Color liftColor = liftState is { CanBoard: true } ? StationHubUiTheme.Green : StationHubUiTheme.Cyan;
            DrawString(
                font,
                new Vector2(x, y),
                StationHubUiTheme.FitSingleLine(font, _liftStatus, width, SmallFont),
                HorizontalAlignment.Left,
                width,
                SmallFont,
                liftColor);
            y += 11f;
        }

        if (_navTargetRoomId == room.Id && y < InfoY + InfoH - 26f)
        {
            DrawString(font, new Vector2(x, y), "ЦЕЛЬ ВЕДЕНИЯ В 3D · T", HorizontalAlignment.Left, width, SmallFont, StationHubUiTheme.Green);
        }

        DrawNavButtons(font);
    }

    /// <summary>
    /// Рисует панель поиска: строка запроса, результаты (служба/NPC/комната/лифт) и подсказки.
    /// Выбор и переход делает <see cref="SelectSearchHit"/>; панель ничего не меняет сама.
    /// </summary>
    private void DrawSearchPanel(Font font)
    {
        float x = InfoX + 8f;
        float width = InfoW - 16f;
        float y = InfoY + 14f;
        DrawString(font, new Vector2(x, y), "ПОИСК ПО СТАНЦИИ", HorizontalAlignment.Left, width, InfoTitleFont, StationHubUiTheme.Green);
        y += 18f;
        string query = _searchQuery.Length == 0 ? ">" : "> " + _searchQuery + "_";
        DrawString(
            font,
            new Vector2(x, y),
            StationHubUiTheme.FitSingleLine(font, query, width, InfoFont),
            HorizontalAlignment.Left,
            width,
            InfoFont,
            StationHubUiTheme.Yellow);
        y += 13f;
        string hint = "служба · NPC · код · «лифт»";
        DrawString(font, new Vector2(x, y), hint, HorizontalAlignment.Left, width, SmallFont, StationHubUiTheme.TextDim);

        if (_searchHits.Count == 0)
        {
            DrawString(
                font,
                new Vector2(x, y + 26f),
                _searchQuery.Length == 0 ? "Начните вводить запрос" : "Ничего не найдено",
                HorizontalAlignment.Left,
                width,
                InfoFont,
                StationHubUiTheme.TextDim);
            return;
        }

        for (int i = 0; i < _searchHits.Count && i < 5; i++)
        {
            StationSearchHit hit = _searchHits[i];
            Rect2 rect = SearchHitRect(i);
            bool selected = i == _searchSelected;
            bool hovered = i == _hoverSearchHit;
            Color kindColor = hit.Kind switch
            {
                StationNavHitKind.Service => StationHubUiTheme.Cyan,
                StationNavHitKind.Npc => StationHubUiTheme.Yellow,
                StationNavHitKind.Lift => Violet,
                _ => StationHubUiTheme.TextMain,
            };
            DrawRect(rect, StationHubUiTheme.CardBg);
            DrawRect(
                rect,
                selected ? StationHubUiTheme.Green : hovered ? StationHubUiTheme.Cyan : StationHubUiTheme.DimBorder,
                false,
                selected ? 2f : 1f);
            string title = StationHubUiTheme.FitSingleLine(font, $"{hit.Code} · {hit.Title}", rect.Size.X - 8f, InfoFont);
            DrawString(font, rect.Position + new Vector2(4f, 12f), title, HorizontalAlignment.Left, rect.Size.X - 8f, InfoFont, kindColor);
            string subtitle = StationHubUiTheme.FitSingleLine(font, hit.Subtitle, rect.Size.X - 8f, SmallFont);
            DrawString(font, rect.Position + new Vector2(4f, 25f), subtitle, HorizontalAlignment.Left, rect.Size.X - 8f, SmallFont, StationHubUiTheme.TextDim);
        }

        string footer = "Enter — выбрать · T — вести · Esc — отмена";
        DrawString(
            font,
            new Vector2(x, InfoY + InfoH - 34f),
            StationHubUiTheme.FitSingleLine(font, footer, width, SmallFont),
            HorizontalAlignment.Left,
            width,
            SmallFont,
            StationHubUiTheme.TextDim);
    }

    /// <summary>Рисует кнопки «ПОИСК [/]» и «ЛИФТ [L]» в нижней части информационной колонки.</summary>
    private void DrawNavButtons(Font font)
    {
        Rect2 search = SearchButtonRect();
        DrawRect(search, StationHubUiTheme.CardBg);
        DrawRect(search, _searchActive ? StationHubUiTheme.Green : StationHubUiTheme.DimBorder, false, 1f);
        DrawString(
            font,
            search.Position + new Vector2(5f, 13f),
            "ПОИСК [/]",
            HorizontalAlignment.Left,
            search.Size.X - 8f,
            SmallFont,
            _searchActive ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);

        Rect2 liftRect = LiftButtonRect();
        bool hasLift = _activeLiftIndex >= 0;
        StationLiftState? liftState = hasLift ? _liftDirector?.GetState(_activeLiftIndex) : null;
        DrawRect(liftRect, StationHubUiTheme.CardBg);
        DrawRect(
            liftRect,
            liftState is { CanBoard: true } ? StationHubUiTheme.Green : hasLift ? StationHubUiTheme.Cyan : StationHubUiTheme.DimBorder,
            false,
            1f);
        string liftLabel = hasLift ? "ЛИФТ [L]" : "ЛИФТ ·";
        DrawString(
            font,
            liftRect.Position + new Vector2(5f, 13f),
            StationHubUiTheme.FitSingleLine(font, liftLabel, liftRect.Size.X - 8f, SmallFont),
            HorizontalAlignment.Left,
            liftRect.Size.X - 8f,
            SmallFont,
            hasLift ? StationHubUiTheme.TextMain : StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.7f));
    }

    private string BuildSlotsLine(StationRoom room)
    {
        var builder = new System.Text.StringBuilder();
        for (int i = 0; i < room.Slots.Count && i < 4; i++)
        {
            if (builder.Length > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(room.Slots[i].Label);
        }

        return builder.ToString();
    }

    private float DrawSecretsAndRumors(Font font, StationRoom room, float x, float y, float width)
    {
        if (_plan is null || _state is null)
        {
            return y;
        }

        // Тайны, связанные с комнатой.
        for (int i = 0; i < _plan.Secrets.Count; i++)
        {
            StationSecret secret = _plan.Secrets[i];
            if (secret.RoomId != room.Id && secret.EntryRoomId != room.Id)
            {
                continue;
            }

            if (_state.IsSecretDiscovered(secret.Id))
            {
                string secretLine = StationHubUiTheme.FitSingleLine(
                    font,
                    $"ТАЙНА: {secret.Name} · {secret.RewardLabel}",
                    width,
                    InfoFont);
                DrawString(font, new Vector2(x, y), secretLine, HorizontalAlignment.Left, width, InfoFont, Violet);
                y += 11f;
                string hint = StationHubUiTheme.FitMultiline(font, secret.Hint, width, InfoFont, 2, out _);
                DrawMultilineString(font, new Vector2(x, y), hint, HorizontalAlignment.Left, width, InfoFont, 2, StationHubUiTheme.TextDim);
                y += 24f;
            }
            else if (_state.IsRumorHeard(secret.Id))
            {
                string rumorText = StationHubUiTheme.FitMultiline(font, "СЛУХ: " + secret.RumorText, width, InfoFont, 2, out _);
                DrawMultilineString(font, new Vector2(x, y), rumorText, HorizontalAlignment.Left, width, InfoFont, 2, StationHubUiTheme.Yellow);
                y += 24f;
            }
        }

        // Слухи, привязанные к комнате (бар/конкорс/кубрик).
        int shown = 0;
        for (int i = 0; i < _plan.Rumors.Count && shown < 2; i++)
        {
            StationRumor rumor = _plan.Rumors[i];
            if (rumor.RoomId != room.Id || rumor.SecretId < 0)
            {
                continue;
            }

            if (_state.IsSecretDiscovered(rumor.SecretId))
            {
                continue;
            }

            string line = StationHubUiTheme.FitMultiline(font, "СЛУХ: " + rumor.Text, width, InfoFont, 2, out _);
            if (y + 26f > InfoY + InfoH - 40f)
            {
                break;
            }

            DrawMultilineString(font, new Vector2(x, y), line, HorizontalAlignment.Left, width, InfoFont, 2, StationHubUiTheme.Yellow);
            y += 24f;
            shown++;
        }

        return y;
    }

    private void DrawLegend(Font font)
    {
        float x = MapX;
        float y = LegendY + 10f;
        if (_showHubScheme)
        {
            DrawLegendItem(font, ref x, y, "ВЫ", StationHubUiTheme.Yellow);
            DrawLegendItem(font, ref x, y, "маршрут", Orange);
            DrawLegendItem(font, ref x, y, "дверь", new Color(1.0f, 0.78f, 0.4f));
            DrawLegendItem(font, ref x, y, "проход", new Color(0.35f, 0.85f, 1.0f));
            DrawLegendItem(font, ref x, y, "ворота", new Color(1.0f, 0.58f, 0.22f));
            DrawLegendItem(font, ref x, y, "пандус", Violet);
            return;
        }

        DrawLegendItem(font, ref x, y, "ВЫ", StationHubUiTheme.Yellow);
        DrawLegendItem(font, ref x, y, "маршрут", Orange);
        DrawLegendItem(font, ref x, y, "служба", StationHubUiTheme.Cyan);
        DrawLegendItem(font, ref x, y, "лифт", new Color(0.55f, 0.9f, 1.0f));
        DrawLegendItem(font, ref x, y, "???", StationHubUiTheme.TextDim);
        DrawLegendItem(font, ref x, y, "тайна", Violet);
        DrawLegendItem(font, ref x, y, "узел хаба", StationHubUiTheme.Cyan);

        Rect2 filterRect = FilterButtonRect();
        DrawRect(filterRect, StationHubUiTheme.CardBg);
        DrawRect(filterRect, _filter.HasValue ? StationHubUiTheme.Green : StationHubUiTheme.DimBorder, false, 1f);
        string label = _filter.HasValue ? $"ФИЛЬТР: {ServiceShort(_filter.Value)} [F]" : "ФИЛЬТР: ВСЕ [F]";
        label = StationHubUiTheme.FitSingleLine(font, label, filterRect.Size.X - 8f, HeaderFont);
        DrawString(font, new Vector2(filterRect.Position.X + 4f, filterRect.Position.Y + 13f), label, HorizontalAlignment.Left, filterRect.Size.X - 8f, HeaderFont, _filter.HasValue ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);
    }

    private void DrawLegendItem(Font font, ref float x, float y, string text, Color color)
    {
        DrawRect(new Rect2(x, y - 8f, 8f, 8f), color);
        DrawString(font, new Vector2(x + 11f, y), text, HorizontalAlignment.Left, -1f, SmallFont, StationHubUiTheme.TextMain);
        x += 11f + font.GetStringSize(text, HorizontalAlignment.Left, -1f, SmallFont).X + 10f;
    }

    private void DrawFooter(Font font)
    {
        string firstLine;
        string second;
        if (_showHubScheme)
        {
            firstLine = _statusLine.Length > 0
                ? _statusLine
                : "СХЕМА ХАБА · ЛКМ/тап — зона · WASD/стрелки — выбор · Q/E, Tab — зона · T — вести · G — план станций";
            second = "Маршрут строится по реальным проёмам сцены: зал ↔ коридоры ↔ комнаты ↔ район ↔ галерея";
            if (_hubScheme is not null)
            {
                second += $" · зон {_hubScheme.Areas.Count}, проёмов {_hubScheme.Passages.Count}";
            }
        }
        else
        {
            firstLine = _statusLine.Length > 0
                ? _statusLine
                : "WASD — выбор · Q/E — палуба · F — фильтр · / — поиск · L — лифт · T — вести · G — схема хаба · Esc — закрыть";
            second = "Enter/A — к комнате игрока · лифты — реальные вертикальные связи плана · ПКМ — закрыть";
            if (_plan is not null)
            {
                second += $" · сид 0x{_plan.StationSeed:X16}";
            }
        }

        firstLine = StationHubUiTheme.FitSingleLine(font, firstLine, PanelW - 20f, SmallFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + 438f), firstLine, HorizontalAlignment.Left, PanelW - 20f, SmallFont, _statusLine.Length > 0 ? StationHubUiTheme.Yellow : StationHubUiTheme.TextDim);
        second = StationHubUiTheme.FitSingleLine(font, second, PanelW - 20f, SmallFont);
        DrawString(font, new Vector2(PanelX + 10f, PanelY + 452f), second, HorizontalAlignment.Left, PanelW - 20f, SmallFont, StationHubUiTheme.TextDim);
    }

    // ------------------------------------------------------------------ Схема хаба «как построено»

    /// <summary>Масштаб схемы: метры мира → пиксели карты.</summary>
    private static float HubScale(HubAsBuiltScheme scheme)
    {
        float width = Math.Max(1f, scheme.Bounds.Width);
        float depth = Math.Max(1f, scheme.Bounds.Depth);
        return Math.Min((MapW - 28f) / width, (MapH - 32f) / depth);
    }

    private static Vector2 HubOrigin(HubAsBuiltScheme scheme)
    {
        float scale = HubScale(scheme);
        float usedW = scheme.Bounds.Width * scale;
        float usedH = scheme.Bounds.Depth * scale;
        return new Vector2(
            MapX + ((MapW - usedW) * 0.5f),
            MapY + ((MapH - usedH) * 0.5f) + 6f);
    }

    private static Rect2 HubAreaRect(HubAsBuiltScheme scheme, HubAreaSpec area, Vector2 origin, float scale)
    {
        float x = origin.X + ((area.Rect.MinX - scheme.Bounds.MinX) * scale);
        float y = origin.Y + ((area.Rect.MinZ - scheme.Bounds.MinZ) * scale);
        return new Rect2(x, y, Math.Max(3f, area.Rect.Width * scale), Math.Max(3f, area.Rect.Depth * scale));
    }

    private static Vector2 HubWorldToScreen(HubAsBuiltScheme scheme, Vector2 origin, float scale, float x, float z)
        => new(origin.X + ((x - scheme.Bounds.MinX) * scale), origin.Y + ((z - scheme.Bounds.MinZ) * scale));

    private static Color HubAreaColor(HubAreaSpec area) => area.Kind switch
    {
        HubAreaKind.Hall => new Color(0.35f, 0.85f, 1.0f),
        HubAreaKind.Corridor => new Color(0.28f, 0.62f, 0.9f),
        HubAreaKind.Ramp => new Color(0.72f, 0.55f, 1.0f),
        HubAreaKind.Gallery => new Color(0.42f, 0.92f, 0.92f),
        HubAreaKind.Stairs => new Color(0.95f, 0.55f, 1.0f),
        _ => area.IsSecret ? Violet : new Color(1.0f, 0.72f, 0.36f),
    };

    private static Color HubPassageColor(HubPassageSpec passage) => passage.Kind switch
    {
        HubPassageKind.Opening => new Color(0.35f, 0.85f, 1.0f),
        HubPassageKind.Gate => new Color(1.0f, 0.58f, 0.22f),
        HubPassageKind.Ramp => Violet,
        HubPassageKind.Stair => new Color(0.95f, 0.55f, 1.0f),
        HubPassageKind.Lift => new Color(0.55f, 1.0f, 0.65f),
        _ => new Color(1.0f, 0.78f, 0.4f),
    };

    /// <summary>Рисует схему хаба по реальным зонам и проёмам сцены (без абстрактной сетки палуб).</summary>
    private void DrawHubScheme(Font font)
    {
        if (_hubScheme is null)
        {
            return;
        }

        var mapRect = new Rect2(MapX, MapY, MapW, MapH);
        DrawRect(mapRect, MapBg);
        DrawRect(mapRect, StationHubUiTheme.DimBorder, false, 1f);

        HubAsBuiltScheme scheme = _hubScheme;
        float scale = HubScale(scheme);
        Vector2 origin = HubOrigin(scheme);

        // Маршрут по проёмам — из реальных центров зон и дверей.
        if (_hubRoute.Count > 1)
        {
            for (int i = 1; i < _hubRoute.Count; i++)
            {
                HubAreaSpec? from = scheme.FindArea(_hubRoute[i - 1]);
                HubAreaSpec? to = scheme.FindArea(_hubRoute[i]);
                if (from is null || to is null)
                {
                    continue;
                }

                HubPassageSpec? passage = scheme.FindPassage(from.AreaId, to.AreaId);
                Vector2 start = HubWorldToScreen(scheme, origin, scale, from.CenterX, from.CenterZ);
                Vector2 end = HubWorldToScreen(scheme, origin, scale, to.CenterX, to.CenterZ);
                if (passage is not null)
                {
                    Vector2 door = HubWorldToScreen(scheme, origin, scale, passage.CenterX, passage.CenterZ);
                    DrawLine(start, door, RouteEdge, 1.8f);
                    DrawLine(door, end, RouteEdge, 1.8f);
                }
                else
                {
                    DrawLine(start, end, RouteEdge, 1.6f);
                }
            }
        }

        // Зоны: сначала нижний ярус, поверх — галерея, чтобы верх читался отдельно.
        for (int level = 0; level < Math.Max(2, scheme.LevelCount); level++)
        {
            for (int i = 0; i < scheme.Areas.Count; i++)
            {
                HubAreaSpec area = scheme.Areas[i];
                if (area.Level != level)
                {
                    continue;
                }

                Rect2 rect = HubAreaRect(scheme, area, origin, scale);
                Color color = HubAreaColor(area);
                bool selected = i == _hubSelectedArea;
                bool player = i == _hubPlayerArea;
                bool hovered = i == _hubHoverArea;
                bool onRoute = _hubRouteAreas.Contains(area.AreaId);
                float fillAlpha = level > 0 ? 0.12f : 0.20f;
                DrawRect(rect, new Color(color.R, color.G, color.B, area.IsSecret ? fillAlpha * 0.6f : fillAlpha));

                Color border;
                float borderWidth;
                if (player)
                {
                    border = StationHubUiTheme.Yellow;
                    borderWidth = 2.4f;
                }
                else if (selected)
                {
                    border = StationHubUiTheme.Green;
                    borderWidth = 2.2f;
                }
                else if (onRoute)
                {
                    border = Orange;
                    borderWidth = 1.6f;
                }
                else if (area.IsSecret)
                {
                    border = Violet;
                    borderWidth = 1.2f;
                }
                else
                {
                    border = StationHubUiTheme.WithAlpha(color, 0.85f);
                    borderWidth = 1f;
                }

                if (hovered && !selected && !player)
                {
                    border = StationHubUiTheme.Cyan;
                    borderWidth = 1.4f;
                }

                DrawRect(rect, border, false, borderWidth);
                if (rect.Size.X >= 22f && rect.Size.Y >= 12f)
                {
                    DrawString(
                        font,
                        new Vector2(rect.Position.X + 2f, rect.Position.Y + 8f),
                        area.Code,
                        HorizontalAlignment.Left,
                        rect.Size.X - 3f,
                        RoomCodeFont,
                        StationHubUiTheme.WithAlpha(StationHubUiTheme.TextMain, 0.85f));
                }

                if (level > 0 && rect.Size.X >= 26f && rect.Size.Y >= 18f)
                {
                    DrawString(
                        font,
                        new Vector2(rect.Position.X + 2f, rect.Position.Y + rect.Size.Y - 2f),
                        $"ЯРУС {level + 1}",
                        HorizontalAlignment.Left,
                        rect.Size.X - 3f,
                        7,
                        StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.8f));
                }

                if (player)
                {
                    DrawCircle(rect.Position + new Vector2(4f, 4f), 2.6f, StationHubUiTheme.Yellow);
                    if (rect.Size.X >= 32f && rect.Size.Y >= 20f)
                    {
                        DrawString(font, new Vector2(rect.Position.X + 2f, rect.Position.Y + rect.Size.Y - 2f), "ВЫ", HorizontalAlignment.Left, rect.Size.X - 3f, 7, StationHubUiTheme.Yellow);
                    }
                }
            }
        }

        // Проёмы: короткая перекладина поперёк стены в реальном центре двери.
        for (int i = 0; i < scheme.Passages.Count; i++)
        {
            HubPassageSpec passage = scheme.Passages[i];
            float half = passage.Width * 0.5f;
            Vector2 a;
            Vector2 b;
            if (passage.IsAcrossX)
            {
                a = HubWorldToScreen(scheme, origin, scale, passage.CenterX, passage.CenterZ - half);
                b = HubWorldToScreen(scheme, origin, scale, passage.CenterX, passage.CenterZ + half);
            }
            else
            {
                a = HubWorldToScreen(scheme, origin, scale, passage.CenterX - half, passage.CenterZ);
                b = HubWorldToScreen(scheme, origin, scale, passage.CenterX + half, passage.CenterZ);
            }

            bool onRoute = IsHubRouteEdge(passage.FromAreaId, passage.ToAreaId);
            DrawLine(a, b, onRoute ? RouteEdge : HubPassageColor(passage), onRoute ? 3.0f : 1.6f);
        }
    }

    /// <summary>Информационная колонка схемы: зона, ярус, якорь, служба и реальные проёмы.</summary>
    private void DrawHubInfoPanel(Font font)
    {
        var infoRect = new Rect2(InfoX, InfoY, InfoW, InfoH);
        DrawRect(infoRect, StationHubUiTheme.InsetBg);
        DrawRect(infoRect, StationHubUiTheme.DimBorder, false, 1f);
        if (_hubScheme is null)
        {
            return;
        }

        float x = InfoX + 8f;
        float width = InfoW - 16f;
        float y = InfoY + 14f;
        if (_hubSelectedArea < 0 || _hubSelectedArea >= _hubScheme.Areas.Count)
        {
            DrawString(font, new Vector2(x, y), "Зона не выбрана", HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.TextDim);
            return;
        }

        HubAreaSpec area = _hubScheme.Areas[_hubSelectedArea];
        Color titleColor = area.IsSecret ? Violet : StationHubUiTheme.Green;
        string title = StationHubUiTheme.FitMultiline(font, area.Title, width, InfoTitleFont, 2, out _);
        DrawMultilineString(font, new Vector2(x, y), title, HorizontalAlignment.Left, width, InfoTitleFont, 2, titleColor);
        y += 28f;

        string deck = area.DeckCode.Length > 0 ? " · палуба " + area.DeckCode : string.Empty;
        string badge = area.IsSecret ? " · ТАЙНА" : string.Empty;
        string codeLine = $"{area.Code} · ярус {area.Level + 1}{deck}{badge}";
        DrawString(font, new Vector2(x, y), StationHubUiTheme.FitSingleLine(font, codeLine, width, SmallFont), HorizontalAlignment.Left, width, SmallFont, area.IsSecret ? Violet : StationHubUiTheme.Cyan);
        y += 13f;

        if (area.AnchorValue != 0UL)
        {
            string anchor = "ЯКОРЬ: " + (area.AnchorStableKey.Length > 0
                ? StationHubUiTheme.FitSingleLine(font, area.AnchorStableKey, width - 40f, SmallFont)
                : $"0x{area.AnchorValue:X16}");
            DrawString(font, new Vector2(x, y), anchor, HorizontalAlignment.Left, width, SmallFont, StationHubUiTheme.Green);
            y += 11f;
        }

        string kind = area.Kind switch
        {
            HubAreaKind.Hall => "ЗАЛ",
            HubAreaKind.Corridor => "КОРИДОР",
            HubAreaKind.Ramp => "ПАНДУС",
            HubAreaKind.Gallery => "ГАЛЕРЕЯ",
            HubAreaKind.Stairs => "ЛЕСТНИЦА",
            _ => "КОМНАТА",
        };
        string service = area.ServiceLabel.Length > 0 ? " · " + area.ServiceLabel.ToUpperInvariant() : string.Empty;
        DrawString(font, new Vector2(x, y), StationHubUiTheme.FitSingleLine(font, kind + service, width, InfoFont), HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.Yellow);
        y += 12f;

        string size = $"ГАБАРИТ: {area.Rect.Width:0.0}×{area.Rect.Depth:0.0} м · ПОТОЛОК {area.HeightMeters:0.0} м";
        DrawString(font, new Vector2(x, y), StationHubUiTheme.FitSingleLine(font, size, width, SmallFont), HorizontalAlignment.Left, width, SmallFont, StationHubUiTheme.TextDim);
        y += 14f;

        List<HubPassageSpec> passages = _hubScheme.PassagesOf(area.AreaId);
        string header = $"ПРОХОДЫ: {passages.Count}";
        DrawString(font, new Vector2(x, y), header, HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.TextMain);
        y += 12f;
        for (int i = 0; i < passages.Count && i < 5; i++)
        {
            HubPassageSpec passage = passages[i];
            string otherId = string.Equals(passage.FromAreaId, area.AreaId, StringComparison.Ordinal)
                ? passage.ToAreaId
                : passage.FromAreaId;
            HubAreaSpec? other = _hubScheme.FindArea(otherId);
            string label = other is null ? otherId : other.Code + " · " + other.Title;
            string kindText = passage.Kind switch
            {
                HubPassageKind.Opening => "проход",
                HubPassageKind.Gate => "ворота",
                HubPassageKind.Ramp => "пандус",
                HubPassageKind.Stair => "лестница",
                HubPassageKind.Lift => "лифт",
                _ => "дверь",
            };
            string line = $"→ {kindText} {passage.Width:0.0} м · {label}";
            line = StationHubUiTheme.FitSingleLine(font, line, width, SmallFont);
            DrawString(font, new Vector2(x, y), line, HorizontalAlignment.Left, width, SmallFont, HubPassageColor(passage));
            y += 11f;
            if (y > InfoY + InfoH - 40f)
            {
                break;
            }
        }

        y = Math.Min(y, InfoY + InfoH - 34f);
        if (area.Index == _hubPlayerArea)
        {
            DrawString(font, new Vector2(x, y), "ВЫ ЗДЕСЬ · проходы ведут дальше без загрузок", HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.Yellow);
        }
        else if (_hubRoute.Count > 1)
        {
            DrawString(
                font,
                new Vector2(x, y),
                StationHubUiTheme.FitSingleLine(font, $"МАРШРУТ: {_hubRoute.Count - 1} проходов по геометрии", width, InfoFont),
                HorizontalAlignment.Left,
                width,
                InfoFont,
                Orange);
        }
        else
        {
            DrawString(font, new Vector2(x, y), "Маршрут не найден", HorizontalAlignment.Left, width, InfoFont, StationHubUiTheme.TextDim);
        }
    }

    private int HubAreaAtPoint(Vector2 local)
    {
        if (_hubScheme is null || !new Rect2(MapX, MapY, MapW, MapH).HasPoint(local))
        {
            return -1;
        }

        HubAsBuiltScheme scheme = _hubScheme;
        float scale = HubScale(scheme);
        Vector2 origin = HubOrigin(scheme);
        for (int level = 0; level < Math.Max(2, scheme.LevelCount); level++)
        {
            for (int i = 0; i < scheme.Areas.Count; i++)
            {
                HubAreaSpec area = scheme.Areas[i];
                if (area.Level == level && HubAreaRect(scheme, area, origin, scale).HasPoint(local))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private void HandleHubSchemeClick(Vector2 local)
    {
        int area = HubAreaAtPoint(local);
        if (area < 0)
        {
            return;
        }

        _hubSelectedArea = area;
        _statusLine = string.Empty;
        RebuildHubRoute();
        QueueRedraw();
    }

    private void CycleHubArea(int delta)
    {
        if (_hubScheme is null || _hubScheme.Areas.Count == 0)
        {
            return;
        }

        int count = _hubScheme.Areas.Count;
        _hubSelectedArea = ((_hubSelectedArea + delta) % count + count) % count;
        _statusLine = string.Empty;
        RebuildHubRoute();
        QueueRedraw();
    }

    private void MoveHubSelection(int dx, int dy)
    {
        if (_hubScheme is null || (dx == 0 && dy == 0))
        {
            return;
        }

        HubAreaSpec? current = _hubSelectedArea >= 0 && _hubSelectedArea < _hubScheme.Areas.Count
            ? _hubScheme.Areas[_hubSelectedArea]
            : null;
        float currentX = current?.CenterX ?? 0f;
        float currentZ = current?.CenterZ ?? 0f;
        int bestIndex = -1;
        double bestScore = double.MaxValue;
        for (int i = 0; i < _hubScheme.Areas.Count; i++)
        {
            HubAreaSpec candidate = _hubScheme.Areas[i];
            if (candidate.Index == _hubSelectedArea)
            {
                continue;
            }

            float vx = candidate.CenterX - currentX;
            float vz = candidate.CenterZ - currentZ;
            float along = (vx * dx) + (vz * dy);
            if (along <= 0f)
            {
                continue;
            }

            float side = Math.Abs((vx * dy) - (vz * dx));
            double score = along + (side * 2.5);
            if (score < bestScore || (Math.Abs(score - bestScore) < 0.0001 && candidate.Index < bestIndex))
            {
                bestScore = score;
                bestIndex = candidate.Index;
            }
        }

        if (bestIndex >= 0)
        {
            _hubSelectedArea = bestIndex;
            _statusLine = string.Empty;
            RebuildHubRoute();
            QueueRedraw();
        }
    }

    private void RebuildHubRoute()
    {
        _hubRoute.Clear();
        _hubRouteAreas.Clear();
        _hubRouteEdges.Clear();
        if (_hubScheme is null || _hubSelectedArea < 0 || _hubSelectedArea >= _hubScheme.Areas.Count)
        {
            return;
        }

        string from = _hubPlayerArea >= 0 && _hubPlayerArea < _hubScheme.Areas.Count
            ? _hubScheme.Areas[_hubPlayerArea].AreaId
            : _hubScheme.EntryAreaId;
        string to = _hubScheme.Areas[_hubSelectedArea].AreaId;
        List<string> route = _hubScheme.Route(from, to);
        _hubRoute.AddRange(route);
        for (int i = 0; i < route.Count; i++)
        {
            _hubRouteAreas.Add(route[i]);
            if (i + 1 < route.Count)
            {
                _hubRouteEdges.Add((route[i], route[i + 1]));
            }
        }
    }

    private bool IsHubRouteEdge(string a, string b)
    {
        for (int i = 0; i < _hubRouteEdges.Count; i++)
        {
            if ((string.Equals(_hubRouteEdges[i].A, a, StringComparison.Ordinal)
                    && string.Equals(_hubRouteEdges[i].B, b, StringComparison.Ordinal))
                || (string.Equals(_hubRouteEdges[i].A, b, StringComparison.Ordinal)
                    && string.Equals(_hubRouteEdges[i].B, a, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ Палитра/подписи

    private static Color RoomColor(StationRoom room)
    {
        if (room.IsSecret)
        {
            return Violet;
        }

        return room.Service switch
        {
            StationServiceKind.Dock => StationHubUiTheme.Orange,
            StationServiceKind.Market => new Color(1.0f, 0.52f, 0.86f),
            StationServiceKind.Contracts => StationHubUiTheme.Cyan,
            StationServiceKind.Food => new Color(1.0f, 0.78f, 0.36f),
            StationServiceKind.Shipyard => new Color(1.0f, 0.7f, 0.42f),
            StationServiceKind.Refuel => new Color(1.0f, 0.6f, 0.3f),
            StationServiceKind.Medical => new Color(0.68f, 0.95f, 1.0f),
            StationServiceKind.SaveNetwork => new Color(0.5f, 0.92f, 1.0f),
            StationServiceKind.InfoNpc => new Color(0.9f, 0.92f, 1.0f),
            StationServiceKind.Evacuation => new Color(0.55f, 0.78f, 1.0f),
            StationServiceKind.Chapel => StationHubUiTheme.Violet,
            StationServiceKind.Lodging => new Color(0.55f, 0.7f, 0.92f),
            StationServiceKind.Arcade => new Color(1.0f, 0.45f, 0.85f),
            StationServiceKind.Karaoke => new Color(1.0f, 0.55f, 0.8f),
            StationServiceKind.Hydroponics => new Color(0.62f, 1.0f, 0.62f),
            StationServiceKind.Observatory => new Color(0.7f, 0.8f, 1.0f),
            StationServiceKind.Engineering => new Color(1.0f, 0.86f, 0.45f),
            StationServiceKind.Reactor => new Color(1.0f, 0.42f, 0.35f),
            StationServiceKind.Cargo => new Color(0.86f, 0.7f, 0.45f),
            StationServiceKind.Security => new Color(0.72f, 0.82f, 1.0f),
            StationServiceKind.Armory => new Color(0.82f, 0.86f, 0.95f),
            StationServiceKind.Administration => new Color(0.8f, 0.86f, 1.0f),
            StationServiceKind.Garage => new Color(0.95f, 0.78f, 0.45f),
            StationServiceKind.Smuggling => new Color(0.74f, 0.55f, 1.0f),
            StationServiceKind.Quarantine => new Color(0.6f, 1.0f, 0.55f),
            StationServiceKind.Research => new Color(0.6f, 0.9f, 0.95f),
            StationServiceKind.BountyBoard => new Color(0.9f, 0.75f, 0.5f),
            StationServiceKind.Storage => new Color(0.8f, 0.72f, 0.55f),
            StationServiceKind.ShipMarket => new Color(1.0f, 0.86f, 0.55f),
            _ => room.Kind switch
            {
                MegaRoomKind.TransitHub => StationHubUiTheme.Cyan,
                MegaRoomKind.Concourse => new Color(0.85f, 0.9f, 1.0f),
                MegaRoomKind.Atrium => new Color(0.75f, 0.85f, 1.0f),
                MegaRoomKind.MaintenanceTunnel or MegaRoomKind.VentChamber => new Color(0.5f, 0.72f, 0.82f),
                _ => StationHubUiTheme.TextDim,
            },
        };
    }

    private static string IconGlyph(string? iconKey) => iconKey switch
    {
        "dock" => "ДК",
        "market" => "РН",
        "contracts" => "КТ",
        "food" => "БР",
        "shipyard" => "ВФ",
        "refuel" => "ТП",
        "medical" => "МД",
        "save" => "СВ",
        "info" => "ИН",
        "evacuation" => "ЭВ",
        "chapel" => "ХР",
        "lodging" => "ЖЛ",
        "arcade" => "АР",
        "karaoke" => "КР",
        "hydroponics" => "ГД",
        "observatory" => "ОБ",
        "engineering" => "ИН",
        "reactor" => "РК",
        "cargo" => "ГР",
        "security" => "ОХ",
        "admin" => "АД",
        "garage" => "ГР",
        "smuggling" => "КН",
        "quarantine" => "КН",
        "research" => "НЛ",
        "bounty" => "РЗ",
        "storage" => "СК",
        "ship_market" => "КР",
        "transit" => "ЛФ",
        "concourse" => "ЗЛ",
        "luxury" => "ЛК",
        "archive" => "АР",
        "museum" => "МЗ",
        "industrial" => "ПР",
        "technical" => "ТХ",
        "secret" => "??",
        _ => "·",
    };

    private static string ServiceTitle(StationServiceKind service) => service switch
    {
        StationServiceKind.Dock => "Док / причал",
        StationServiceKind.Market => "Рынок и торговля",
        StationServiceKind.Contracts => "Контракты и клерк",
        StationServiceKind.Food => "Бар / еда",
        StationServiceKind.Shipyard => "Верфь и ремонт",
        StationServiceKind.Refuel => "Заправка топливом",
        StationServiceKind.Medical => "Медблок / аптека",
        StationServiceKind.SaveNetwork => "Связь и сохранение",
        StationServiceKind.InfoNpc => "Информация и NPC",
        StationServiceKind.Evacuation => "Эвакуация",
        StationServiceKind.Chapel => "Храм",
        StationServiceKind.Lodging => "Жильё",
        StationServiceKind.Arcade => "Аркада",
        StationServiceKind.Karaoke => "Караоке",
        StationServiceKind.Hydroponics => "Гидропоника",
        StationServiceKind.Observatory => "Обсерватория",
        StationServiceKind.Engineering => "Инженерия",
        StationServiceKind.Reactor => "Реактор",
        StationServiceKind.Cargo => "Грузовой трюм",
        StationServiceKind.Security => "Охрана",
        StationServiceKind.Armory => "Арсенал",
        StationServiceKind.Administration => "Администрация",
        StationServiceKind.Garage => "Гараж",
        StationServiceKind.Smuggling => "Контрабанда",
        StationServiceKind.Quarantine => "Карантин",
        StationServiceKind.Research => "Наука",
        StationServiceKind.BountyBoard => "Розыск и награды",
        StationServiceKind.Storage => "Склад",
        StationServiceKind.ShipMarket => "Корабельный рынок",
        _ => service.ToString(),
    };

    private static string ServiceShort(StationServiceKind service) => service switch
    {
        StationServiceKind.Dock => "ДОК",
        StationServiceKind.Market => "РЫНОК",
        StationServiceKind.Contracts => "КОНТРАКТЫ",
        StationServiceKind.Food => "ЕДА",
        StationServiceKind.Shipyard => "ВЕРФЬ",
        StationServiceKind.Refuel => "ТОПЛИВО",
        StationServiceKind.Medical => "МЕДИЦИНА",
        StationServiceKind.SaveNetwork => "СВЯЗЬ",
        StationServiceKind.InfoNpc => "ИНФО",
        StationServiceKind.Evacuation => "ЭВАКУАЦИЯ",
        StationServiceKind.Chapel => "ХРАМ",
        StationServiceKind.Lodging => "ЖИЛЬЁ",
        StationServiceKind.Arcade => "АРКАДА",
        StationServiceKind.Karaoke => "КАРАОКЕ",
        StationServiceKind.Hydroponics => "САДЫ",
        StationServiceKind.Observatory => "ОБСЕРВ.",
        StationServiceKind.Engineering => "ИНЖЕНЕРИЯ",
        StationServiceKind.Reactor => "РЕАКТОР",
        StationServiceKind.Cargo => "ГРУЗ",
        StationServiceKind.Security => "ОХРАНА",
        StationServiceKind.Armory => "АРСЕНАЛ",
        StationServiceKind.Administration => "АДМИН",
        StationServiceKind.Garage => "ГАРАЖ",
        StationServiceKind.Smuggling => "КОНТРАБАНДА",
        StationServiceKind.Quarantine => "КАРАНТИН",
        StationServiceKind.Research => "НАУКА",
        StationServiceKind.BountyBoard => "РОЗЫСК",
        StationServiceKind.Storage => "СКЛАД",
        StationServiceKind.ShipMarket => "КОРАБЛИ",
        _ => service.ToString(),
    };

    private static string TierTitle(MegaStationTier tier) => StationMegaIntegration.TierTitle(tier);
}
