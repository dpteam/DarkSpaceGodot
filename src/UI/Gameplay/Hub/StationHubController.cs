using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Diary;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Input;
using DarkSpace.Core.Media;
using DarkSpace.Core.Population;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Buffet;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Social.DrawingBoard;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Gameplay.Minigames;
using DarkSpace.UI.Gameplay.Media;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Интеграционный контроллер свободного 3D-хаба станции: связывает события мира E1
/// (<see cref="StationHubView"/>) с панелями диалога, доски контрактов и информационной плашкой,
/// а также с ядром через колбэки хоста (выбор контракта, заправка).
/// </summary>
/// <remarks>
/// <para>
/// Используется в двух сценариях: до старта полёта (главное меню, «Новая игра») и как оверлей
/// на пристыкованной станции поверх <c>SystemFlightView</c> (клавиша <c>E</c>). В первом случае
/// принятый контракт сохраняется в <see cref="DarkSpace.Gameplay.GameContext.PendingMissionOfferIndex"/>
/// и передаётся в <c>GameServer</c> при старте полёта; во втором — <c>AcceptMissionCommand</c>
/// отправляется в ядро сразу. Визуальные узлы панелей живут на собственном <see cref="CanvasLayer"/>
/// (слой 20: выше HUD мира E1 и полётного HUD, ниже <c>WarpOverlay</c> 90 и <c>Ps1Overlay</c> 100).
/// </para>
/// <para>
/// Пока открыт диалог или доска, контроллер вызывает <see cref="StationHubView.SetInputBlocked"/>(true)
/// и скрывает информационную плашку; после закрытия возвращает управление игроку. Повторный вызов
/// <see cref="Dispose"/> безопасен. Терминал инопланетных СМИ «Галнет» (<c>media_terminal</c>)
/// открывает панель чтения поверх хаба: живое состояние приходит из <c>MediaStationDesk</c>
/// (издания региона + новости табло A-Life), закладки сохраняются в <c>user://</c>.
/// </para>
/// </remarks>
public sealed partial class StationHubController
{
    /// <summary>Слой CanvasLayer для панелей UI хаба (выше HUD хаба E1 = 10).</summary>
    public const int UiCanvasLayer = DarkSpace.Core.UI.HudLayerOrder.StationModal;

    /// <summary>Видимая подсказка открытия процедурной карты станции в карточке хаба.</summary>
    public const string MegaMapPromptText = "КАРТА СТАНЦИИ (M)";

    /// <summary>Слой CanvasLayer карточки «Что дальше?»: выше HUD хаба (10), ниже модалок контроллера (20).</summary>
    public const int OnboardingCanvasLayer = DarkSpace.Core.UI.HudLayerOrder.Onboarding;

    /// <summary>Порог «топлива мало» для подсказки «Что дальше?» в хабе (20 % бака).</summary>
    private const double OnboardingLowFuelThreshold = 10.0;

    private static readonly double FuelBarCapacity = ShipPhysicsProfile.Default.FuelMass;

    private readonly StationHubView _hub;
    private readonly ulong _worldSeed;
    private readonly string _stationName;
    private readonly PlanetType _planetType;
    private readonly int _systemIndex;
    private readonly int _runIndex;
    private readonly StarSystemModel? _model;
    private readonly bool _dockedMode;
    private readonly Func<SimulationSnapshot?>? _dockedSnapshot;
    private readonly Action<MissionOffer>? _acceptOffer;
    private readonly Action? _requestRefuel;
    private readonly Action? _abandonMission;
    private readonly Action<BarOrderRequest>? _orderBar;
    private readonly Func<string?>? _wantedLine;
    private readonly Func<int>? _wantedLevel;
    private readonly HubSaveBridge? _saveBridge;
    private readonly DiaryJournal? _diaryJournal;
    private readonly DiaryHost? _diaryHost;
    private readonly CanvasLayer _uiLayer;
    private readonly StationLifeOverlay _lifeOverlay;
    private readonly StationHubInfoOverlay _info;
    private readonly StationDialoguePanel _dialogue;
    private readonly PopulationRosterPanel _populationPanel;
    private readonly PopulationPlan _populationPlan;
    private readonly PopulationStateStore _populationStore;
    private readonly StationMissionBoardPanel _board;
    private readonly BuffetOrderPanel _buffetPanel;
    private readonly ArcadePanel _arcade;
    private readonly ArcadeMatchPanel _arcadeMatch;
    private readonly KaraokePanel _karaoke;
    private readonly DrawingBoardPanel _drawingBoardPanel;
    private readonly ShipyardPanel _shipyard;
    private readonly SaveSlotsPanel _saveSlots;
    private readonly StationMegaMapPanel _megaMap;
    private readonly MegaStationPlan _megaPlan;
    private readonly MegaStationState _megaState;
    private readonly MegaStationHubPlan _megaHubPlan;
    private readonly StationMegaSummary _megaSummary;
    private readonly string _megaStationLine;
    private readonly string _megaStationDetail;
    private readonly StationNpcCatalog _catalog;
    private readonly Dictionary<string, int> _npcVisits = new(StringComparer.Ordinal);
    private readonly LivingStationSnapshot _livingStation;
    private readonly MediaStationDesk _mediaDesk;
    private readonly AlienMediaHost _mediaHost;
    private HubOnboardingCompanion? _onboarding;

    private int _arcadeGameIndex;
    private ulong _arcadeSeed;

    private MissionOffer? _pendingOffer;
    private SaveSitePlan? _pendingSaveSite;
    // Чтение слотов асинхронное: пока оно идёт, хаб ещё не заблокирован, и повторное
    // взаимодействие с точкой сохранения открыло бы вторую панель и второй StationModal.
    private bool _savePointOpening;
    private bool _monkBlessed;
    private bool _switchingToBoard;
    private bool _switchingToBuffet;
    private bool _switchingToPopulationDialogue;
    private PopulationState _populationState;
    private PopulationRosterModel? _populationRoster;
    private NpcPopulationMember? _populationDialogueMember;
    private PopulationDialogueTree? _populationDialogueTree;
    private bool _disposed;
    private long _lastRefreshTick = long.MinValue;
    private string _statusLine = string.Empty;
    private string _objective = string.Empty;

    // Память NPC/буфета в рамках сессии хаба (в снимок не пишется, сбрасывается при новом контроллере).
    private int _lastHereItemId = -1;
    private int _lastTakeawayItemId = -1;
    private int _barOrdersHereSession;
    private int _contractsAcceptedSession;
    private int _blipCounter;
    private long _lastBarNoticeId;
    private BarOrderRequest? _pendingBarRequest;

    /// <summary>
    /// Создаёт контроллер и подписывается на события хаба; панели создаются сразу и скрыты до первого открытия.
    /// </summary>
    /// <param name="host">Узел-владелец (главное меню или сцена полёта), в дерево которого добавляется слой UI.</param>
    /// <param name="hub">Уже запущенный хаб (<c>Begin</c> должен быть вызван до создания контроллера).</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="stationName">Название станции (нормализованное хабом).</param>
    /// <param name="planetType">Тип планеты-хозяина станции.</param>
    /// <param name="systemIndex">Индекс системы станции (входит в сид каталога NPC и доску контрактов).</param>
    /// <param name="runIndex">Номер смены (0 до старта полёта; текущий индекс смены в доке).</param>
    /// <param name="model">Модель системы для карточек контрактов; может быть <see langword="null"/> (доска покажет «планета»).</param>
    /// <param name="dockedMode"><see langword="true"/> — оверлей на пристыкованной станции поверх полёта; <see langword="false"/> — старт новой игры.</param>
    /// <param name="dockedSnapshot">Поставщик актуального снимка полёта (только для <paramref name="dockedMode"/>).</param>
    /// <param name="acceptOffer">Колбэк принятия контракта с доски (при абсолютном <see cref="MissionOffer.OfferIndex"/>).</param>
    /// <param name="requestRefuel">Колбэк подтверждения заправки из диалога терминала (только в доке).</param>
    /// <param name="abandonMission">Колбэк расторжения активного контракта с доски (только в доке; удержание).</param>
    /// <param name="orderBar">
    /// Колбэк заказа буфета в доке: интегратор отправляет <c>BarOrderCommand(1, seq, request.ItemId, request.Takeaway)</c>
    /// в ядро (через <c>SendCommand</c>). В предрейсовом хабе (<c>dockedMode=false</c>) не нужен:
    /// заказ проводится через <see cref="GameContext.TryBuyHubBuffet"/>. Если в доке колбэк не передан,
    /// панель покажет честный отказ «касса не подключена к ядру».
    /// </param>
    /// <param name="wantedLine">
    /// Поставщик строки розыска для статуса хаба («Розыск 2/5 · В розыске»); <see langword="null"/> — строки нет.
    /// </param>
    /// <param name="wantedLevel">
    /// Поставщик числового уровня розыска 0…6 для реакций жителей населения; <see langword="null"/> — 0.
    /// </param>
    /// <param name="saveBridge">
    /// Мост точек сохранения (доковый хаб): панель слотов, запись через <c>GameSession</c> и возврат
    /// управления. <see langword="null"/> — предрейсовый хаб: точка честно сообщает, что смена ещё
    /// не началась, и ничего не пишет.
    /// </param>
    /// <param name="diary">
    /// Дневник пилота для клавиши U и автозаписей хаба (принятый контракт, знакомство с NPC,
    /// заправка). <see langword="null"/> — дневник в этом хабе недоступен.
    /// </param>
    public StationHubController(
        Node host,
        StationHubView hub,
        ulong worldSeed,
        string stationName,
        PlanetType planetType,
        int systemIndex,
        int runIndex,
        StarSystemModel? model,
        bool dockedMode,
        Func<SimulationSnapshot?>? dockedSnapshot = null,
        Action<MissionOffer>? acceptOffer = null,
        Action? requestRefuel = null,
        Action? abandonMission = null,
        Action<BarOrderRequest>? orderBar = null,
        Func<string?>? wantedLine = null,
        Func<int>? wantedLevel = null,
        HubSaveBridge? saveBridge = null,
        DiaryJournal? diary = null)
    {
        _hub = hub;
        _worldSeed = worldSeed;
        _stationName = stationName;
        _planetType = planetType;
        _systemIndex = Math.Max(0, systemIndex);
        _runIndex = Math.Max(0, runIndex);
        _model = model;
        _dockedMode = dockedMode;
        _dockedSnapshot = dockedSnapshot;
        _acceptOffer = acceptOffer;
        _requestRefuel = requestRefuel;
        _abandonMission = abandonMission;
        _orderBar = orderBar;
        _wantedLine = wantedLine;
        _wantedLevel = wantedLevel;
        _saveBridge = saveBridge;
        _diaryJournal = diary;

        _catalog = StationNpcCatalog.Generate(_worldSeed, _stationName, _planetType, _systemIndex, _runIndex);
        _livingStation = BuildLivingStationSnapshot();

        // Жители станции (Phase 2): тот же детерминированный план, что и ростер населения.
        // Состояние отношений хранится отдельным JSON в user:// и не входит в golden/снимок.
        _populationPlan = HubPopulationCompanion.BuildStationPlan(_worldSeed, _stationName, _planetType, _systemIndex, _runIndex);
        _populationStore = new PopulationStateStore(
            ProjectSettings.GlobalizePath("user://population_memory.json"));
        _populationStore.Load(_worldSeed);
        _populationState = _populationStore.Current;

        // Терминал «Галнет»: живой стол СМИ станции (издания региона + новости табло A-Life).
        _mediaDesk = CreateMediaDesk();

        _uiLayer = new CanvasLayer { Name = "HubUiLayer", Layer = UiCanvasLayer };
        host.AddChild(_uiLayer);

        if (_diaryJournal is not null)
        {
            _diaryHost = new DiaryHost { Name = "HubDiary" };
            _uiLayer.AddChild(_diaryHost);
            _diaryHost.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            // Без привязки к миру хост не может открыть панель (журнал не загружен), и пункт
            // «Дневник пилота»/клавиша U в хабе молча не работали.
            _diaryHost.Configure(_worldSeed);
            _diaryHost.Closed += OnDiaryClosed;
        }

        _lifeOverlay = new StationLifeOverlay { Name = "HubStationLife" };
        _uiLayer.AddChild(_lifeOverlay);
        _lifeOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _lifeOverlay.SuppressedProvider = IsHubChromeSuppressed;

        _info = new StationHubInfoOverlay { Name = "HubInfo" };
        _uiLayer.AddChild(_info);
        _info.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Фоновые карточки уступают модалке/паузе/путеводителю и сворачиваются при долгом простое.
        _info.SuppressedProvider = IsHubChromeSuppressed;
        _info.ActivityProvider = () => GodotObject.IsInstanceValid(_hub) ? _hub.ActivitySequence : 0L;

        _dialogue = new StationDialoguePanel { Name = "HubDialogue" };
        _uiLayer.AddChild(_dialogue);
        _dialogue.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _populationPanel = new PopulationRosterPanel
        {
            Name = "HubPopulation",
            HandleShortcut = true,
            PlanProvider = () => _populationPlan,
            RosterProvider = plan => _populationRoster ??= PopulationRosterModel.ForPlan(plan, 96),
            CanOpenShortcut = CanOpenPopulationRoster,
        };
        _uiLayer.AddChild(_populationPanel);
        _populationPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _board = new StationMissionBoardPanel { Name = "HubMissionBoard" };
        _uiLayer.AddChild(_board);
        _board.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _buffetPanel = new BuffetOrderPanel { Name = "HubBuffetOrder" };
        _uiLayer.AddChild(_buffetPanel);
        _buffetPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _arcade = new ArcadePanel { Name = "HubArcade" };
        _uiLayer.AddChild(_arcade);
        _arcade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _arcadeMatch = new ArcadeMatchPanel { Name = "HubArcadeMatch" };
        _uiLayer.AddChild(_arcadeMatch);
        _arcadeMatch.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _karaoke = new KaraokePanel { Name = "HubKaraoke" };
        _uiLayer.AddChild(_karaoke);
        _karaoke.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _drawingBoardPanel = new DrawingBoardPanel { Name = "HubDrawingBoard" };
        _uiLayer.AddChild(_drawingBoardPanel);
        _drawingBoardPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _shipyard = new ShipyardPanel
        {
            Name = "HubShipyard",
            // Верфь работает с общим кошельком и гаражом сессии: покупка в предрейсовом хабе
            // уменьшает стартовый баланс полёта, в доке — кредиты текущей смены; сохранение делает игра.
            LedgerProvider = () => GameContext.Shipyard,
        };
        _uiLayer.AddChild(_shipyard);
        _shipyard.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _saveSlots = new SaveSlotsPanel { Name = "HubSaveSlots" };
        _uiLayer.AddChild(_saveSlots);
        _saveSlots.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _saveSlots.SlotActivated += OnSaveSlotActivated;
        _saveSlots.CloseRequested += OnSavePanelCloseRequested;

// Научный пост в зале: панель лабораторий и сохранённая история результатов.
        SetupLabTerminal();

        // Терминал инопланетных СМИ: панель на том же слое, стартует закрытой; открывается
        // по E у «Галнета» в зале и забирает ввод через StationModal (см. OpenMediaTerminal).
        _mediaHost = new AlienMediaHost { Name = "HubAlienMedia" };
        _uiLayer.AddChild(_mediaHost);
        _mediaHost.Attach(_uiLayer, _mediaDesk);
        _mediaHost.Closed += OnMediaTerminalClosed;
        _hub.SetMediaHeadlines(_mediaDesk.CaptureHeadlines());

        // Карта мега-станции по сиду локации: стартовая/текущая станция всегда получает
        // детерминированный крупный план (Grand/Megastructure), генерируется один раз на сессию
        // хаба (с кэшем) и открывается клавишей M / D-pad вправо.
        int megaSystemIndex = Math.Clamp(_systemIndex, 0, MegaStationGenerator.MaxSystemIndexExclusive - 1);
        _megaPlan = StationMegaIntegration.ResolveStartingPlan(
            _worldSeed,
            megaSystemIndex,
            StationMegaIntegration.StartingStationIndex,
            StationMegaIntegration.ConfigFor(PlatformProfile.LowSpec));
        _megaState = MegaStationState.Create(_megaPlan);
        _megaHubPlan = MegaStationHubAdapter.Build(_megaPlan);
        _megaSummary = StationMegaIntegration.BuildSummary(_megaPlan, _megaHubPlan);
        _megaStationLine = $"СТАНЦИЯ «{_megaSummary.Name}» · {_megaSummary.TierTitle.ToUpperInvariant()} · нас. {_megaSummary.Population}";
        _megaStationDetail = $"палуб {_megaSummary.DeckCount} · комнат {_megaSummary.RoomCount} · служб {_megaSummary.ServiceCount} · тайн {_megaSummary.SecretCount} · якорей {_megaSummary.AnchorSlotCount}";
        _megaMap = new StationMegaMapPanel
        {
            Name = "HubMegaMap",
            ShortcutPlan = _megaPlan,
            ShortcutState = _megaState,
            HandleShortcut = true,
            PlayerRoomProvider = ResolveMegaPlayerRoom,
            // Схема хаба «как построено»: реальные зоны и проёмы той же 3D-сцены (без загрузок).
            // Карта по G показывает её вместо абстрактной сетки палуб и строит маршрут по проёмам.
            HubSchemeProvider = () => _hub.HubScheme,
            HubZoneProvider = () => _hub.CurrentRoomId,
            CanOpenShortcut = CanOpenMegaMapShortcut,
        };
        _uiLayer.AddChild(_megaMap);
        _megaMap.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _megaMap.Opened += OnMegaMapOpened;
        _megaMap.Closed += OnMegaMapClosed;
        _megaMap.NavigationTargetSelected += OnMapNavigationTarget;
        _megaMap.HubZoneNavigationSelected += OnMapHubZoneNavigation;

        // Дополнительные терминалы/ПК хаба: общая панель 640×480. Банк/контракты/Галнет/карта
        // переиспользуют существующие модалки; корпуса стоят в геометрии зала и зала шлюза.
        SetupHubTerminals();

        _hub.NpcInteracted += OnNpcInteracted;
        _hub.MissionTerminalActivated += OnMissionTerminal;
        _hub.RefuelKioskActivated += OnRefuelKiosk;
        _hub.JukeboxActivated += OnJukeboxActivated;
        _hub.DrawingBoardActivated += OnDrawingBoardActivated;
        _hub.ShipyardTerminalActivated += OpenShipyard;
        _hub.MediaTerminalActivated += OpenMediaTerminal;
        _hub.BoardingRequested += OnBoardingRequested;
        _hub.InteractableActivated += OnHubInteractableActivated;
        _hub.DiaryRequested += OnDiaryRequested;

        _dialogue.Closed += OnDialogueClosed;
        _dialogue.ChoiceSelected += OnDialogueChoiceSelected;
        _dialogue.ChoiceActivated += OnDialogueChoiceActivated;
        _dialogue.TextBlip += OnDialogueTextBlip;

        _populationPanel.Opened += OnPopulationRosterOpened;
        _populationPanel.Closed += OnPopulationRosterClosed;
        _populationPanel.MemberConfirmed += OnPopulationMemberConfirmed;

        _board.Closed += OnBoardClosed;
        _board.OfferAccepted += OnOfferAccepted;
        _board.AbandonRequested += OnBoardAbandonRequested;

        _buffetPanel.OrderRequested += OnBuffetOrderRequested;
        _buffetPanel.Closed += OnBuffetClosed;

        _arcade.Closed += OnArcadeClosed;
        _arcade.MultiplayerRequested += OnArcadeMultiplayerRequested;
        _arcadeMatch.Closed += OnArcadeMatchClosed;
        _karaoke.Closed += OnKaraokeClosed;
        _drawingBoardPanel.Closed += OnDrawingBoardClosed;
        _shipyard.Closed += OnShipyardClosed;

        // Карточка «Что дальше?» в хабе: подключается к самому хабу и живёт на слое ниже модалок,
        // чтобы новый игрок сразу видел один следующий шаг с клавишей взаимодействия.
        _onboarding = new HubOnboardingCompanion { Name = "HubOnboarding" };
        hub.AddChild(_onboarding);
        _onboarding.Attach(hub, OnboardingCanvasLayer);

        SetupHubChat();
        SetupCurrencyExchange();

        SetupQuests();

        Refresh(force: true);
        ApplyLivingStationToHub();
        Log.Info(
            "StationHubUi",
            $"UI хаба подключён ({(dockedMode ? "док" : "старт")}): «{_stationName}», система {_systemIndex}, смена {_runIndex + 1}.");
    }

    private LivingStationSnapshot BuildLivingStationSnapshot()
    {
        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        LivingStationVisitLedger ledger = StationLivingSession.Ledger;
        LivingStationVisitRecord? previous = ledger.GetPrevious(_worldSeed, 0, _systemIndex, _stationName);
        int visitNumber = (previous?.VisitNumber ?? 0) + 1;
        long timeSeconds;
        if (snapshot is not null)
        {
            timeSeconds = Math.Max(previous?.TimeSeconds ?? 0L, ALifeClock.FromSimTime(snapshot.SimTime));
        }
        else if (previous is not null)
        {
            timeSeconds = previous.TimeSeconds + LivingStationGenerator.NewsCycleSeconds;
        }
        else
        {
            timeSeconds = 0;
        }

        EconomyType? economy = snapshot?.Economy;
        FactionType? faction = snapshot?.Faction;
        if (_model is not null)
        {
            economy ??= _model.System.Economy;
            faction ??= _model.System.ControllingFaction;
        }

        var request = new LivingStationRequest(
            _worldSeed,
            _systemIndex,
            _stationName,
            _planetType,
            _runIndex,
            timeSeconds,
            visitNumber,
            economy,
            faction,
            previous);
        LivingStationSnapshot living = LivingStationGenerator.Generate(request);
        ledger.Record(_worldSeed, 0, _systemIndex, _stationName, living.ToVisitRecord());
        return living;
    }

    /// <summary>Процедурный мега-план текущей станции (стартовая станция — тир Grand/Megastructure).</summary>
    public MegaStationPlan MegaPlan => _megaPlan;

    /// <summary>Состояние исследования мега-плана (известные комнаты, тайны, награды).</summary>
    public MegaStationState MegaState => _megaState;

    /// <summary>План привязки мега-станции к зонам и якорям текущего 3D-хаба.</summary>
    public MegaStationHubPlan MegaHubPlan => _megaHubPlan;

    /// <summary>Сводка мега-станции для HUD/карточки хаба.</summary>
    public StationMegaSummary MegaSummary => _megaSummary;

    /// <summary>Открыта ли процедурная карта станции.</summary>
    public bool IsMegaMapOpen => _megaMap.IsOpen;

    /// <summary>Дневник пилота хаба (клавиша U) или <see langword="null"/>, если он не подключён.</summary>
    public DiaryHost? Diary => _diaryHost;

    /// <summary>Строка идентичности станции в карточке хаба (название, тир, население).</summary>
    public string MegaStationLine => _megaStationLine;

    /// <summary>Строка параметров станции в карточке хаба (палубы, комнаты, службы, тайны, якоря).</summary>
    public string MegaStationDetail => _megaStationDetail;

    /// <summary>
    /// Программно открывает процедурную карту станции из хаба (то же, что клавиша M / D-pad вправо).
    /// Не открывается во время старта корабля, при заблокированном вводе или после Dispose.
    /// </summary>
    /// <returns><see langword="true"/>, если карта открыта.</returns>
    public bool OpenMegaMap()
    {
        if (_disposed || _megaMap.IsOpen)
        {
            return _megaMap.IsOpen && !_disposed;
        }

        if (!CanOpenMegaMapShortcut())
        {
            return false;
        }

        _megaMap.Open(_megaPlan, _megaState, ResolveMegaPlayerRoom());
        return _megaMap.IsOpen;
    }

    /// <summary>Закрывает процедурную карту станции, если она открыта (безопасно вне открытой карты).</summary>
    public void CloseMegaMap()
    {
        if (_megaMap.IsOpen)
        {
            _megaMap.Close();
        }
    }

    private bool CanOpenMegaMapShortcut()
        => !_disposed
            && GodotObject.IsInstanceValid(_hub)
            && GodotObject.IsInstanceValid(_megaMap)
            && _hub.IsPlaying
            && !_hub.IsInputBlocked
            && !_hub.IsLaunching;

    private string BuildLivingStationLine()
    {
        string rumor = _livingStation.PriceRumors.Count > 0 ? _livingStation.PriceRumors[0].Text
            : _livingStation.News.Count > 0 ? _livingStation.News[0].Text
            : string.Empty;
        return rumor.Length > 0 ? _livingStation.MoodSummary + " · " + rumor : _livingStation.MoodSummary;
    }

    private void ApplyLivingStationToHub()
    {
        _hub.SetLivingStation(_livingStation);
        _info.SetLivingStationLine(BuildLivingStationLine());
        if (!_livingStation.HasWhileAway)
        {
            return;
        }

        var lines = new List<string>(_livingStation.WhileAway.Count);
        for (int i = 0; i < _livingStation.WhileAway.Count; i++)
        {
            lines.Add(_livingStation.WhileAway[i].Text);
        }

        _lifeOverlay.ShowWhileAway(_livingStation.WhileAwayElapsedSeconds, lines);
    }

    /// <summary>
    /// Обновляет информационную плашку по текущему состоянию (в доке — из снимка полёта).
    /// Повторные вызовы в пределах одного тика ядра ничего не делают.
    /// </summary>
    public void Refresh() => Refresh(force: false);

    private void Refresh(bool force)
    {
        if (_disposed)
        {
            return;
        }

        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        if (_dockedMode && snapshot is not null)
        {
            if (!force && snapshot.Tick == _lastRefreshTick)
            {
                return;
            }

            _lastRefreshTick = snapshot.Tick;
        }

        SyncMediaClock(snapshot);
        _statusLine = BuildStatusLine(snapshot);
        _objective = BuildObjective(snapshot);
        bool hasActiveMission = snapshot?.Mission is not null;
        bool hasOffers = snapshot is not null ? snapshot.MissionOffers.Count > 0 : _model is not null;
        _hub.SetGuidanceContext(_dockedMode, hasActiveMission, _pendingOffer is not null, hasOffers);
        bool lowFuel = snapshot is not null && snapshot.Fuel < OnboardingLowFuelThreshold;
        bool hasCargoToSell = snapshot is not null && HasPositiveTradeCargo(snapshot.TradeCargo);
        _onboarding?.Configure(
            hasActiveMission: hasActiveMission,
            hasPendingOffer: _pendingOffer is not null,
            hasOffers: hasOffers,
            lowFuel: lowFuel,
            hasCargoToSell: hasCargoToSell,
            shipyardAvailable: false);
        string contractText = string.Empty;
        Color contractColor = RunUiFormat.Green;

        if (snapshot?.Mission is { } active)
        {
            contractText = "АКТИВЕН: " + RunUiFormat.TypeTitle(active.Offer.Type) + " · " + StationHubUiTheme.OfferShortTitle(active.Offer);
            contractColor = RunUiFormat.Yellow;
        }
        else if (_pendingOffer is { } pending)
        {
            contractText = "ПРИНЯТО: " + RunUiFormat.TypeTitle(pending.Type) + " · " + StationHubUiTheme.OfferShortTitle(pending);
            contractColor = RunUiFormat.Green;
        }

        _info.SetStatus(_statusLine);
        _info.SetObjective(_objective);
        _info.SetContract(contractText, contractColor);
        _info.SetLivingStationLine(BuildLivingStationLine());
        _info.SetStationProfile(_megaStationLine, _megaStationDetail, MegaMapPromptText);
        _hub.SetMegaStationProfile(_megaSummary);
        if (_dialogue.IsOpen)
        {
            _dialogue.StatusLine = _statusLine;
        }

        if (_buffetPanel.IsOpen && snapshot is not null)
        {
            UpdateBuffetFromSnapshot(snapshot);
        }
    }

    private static bool HasPositiveTradeCargo(IReadOnlyDictionary<int, int>? cargo)
    {
        if (cargo is null)
        {
            return false;
        }

        foreach (KeyValuePair<int, int> item in cargo)
        {
            if (item.Value > 0)
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateBuffetFromSnapshot(SimulationSnapshot snapshot)
    {
        SimulationNotice? barNotice = FindLatestBarNotice(snapshot.Notices);
        if (barNotice is not null && barNotice.Id > _lastBarNoticeId)
        {
            _lastBarNoticeId = barNotice.Id;
            bool warning = barNotice.Kind is NoticeKind.Warning or NoticeKind.Danger;
            _buffetPanel.UpdateState(DisplayCredits(snapshot), snapshot.Buffet, barNotice.Text, warning);
            if (!warning && _pendingBarRequest is { } request
                && BarMenu.Find(request.ItemId) is { } item)
            {
                if (request.Takeaway)
                {
                    _lastTakeawayItemId = item.Id;
                }
                else
                {
                    _lastHereItemId = item.Id;
                    _barOrdersHereSession++;
                }
            }

            AudioDirector.PlayUi(warning ? UiCue.Denied : UiCue.Confirm, -2f);
            _pendingBarRequest = null;
        }
        else
        {
            _buffetPanel.UpdateState(DisplayCredits(snapshot), snapshot.Buffet, notice: null);
        }
    }

    private static SimulationNotice? FindLatestBarNotice(IReadOnlyList<SimulationNotice> notices)
    {
        for (int i = notices.Count - 1; i >= 0; i--)
        {
            SimulationNotice notice = notices[i];
            if (string.Equals(notice.Code, BarOrderRules.HereCode, StringComparison.Ordinal)
                || string.Equals(notice.Code, BarOrderRules.TakeawayCode, StringComparison.Ordinal)
                || string.Equals(notice.Code, BarOrderRules.DeniedCode, StringComparison.Ordinal)
                || string.Equals(notice.Code, BarOrderRules.CreditsCode, StringComparison.Ordinal))
            {
                return notice;
            }
        }

        return null;
    }

    private string BuildStatusLine(SimulationSnapshot? snapshot)
    {
        double credits = DisplayCredits(snapshot);
        double fuel = snapshot?.Fuel ?? FuelBarCapacity;
        string text = "Кредиты: " + credits.ToString("0", CultureInfo.InvariantCulture)
            + " · Топливо " + fuel.ToString("0.0", CultureInfo.InvariantCulture)
            + " / " + FuelBarCapacity.ToString("0.0", CultureInfo.InvariantCulture);
        if (_monkBlessed)
        {
            text += " · Бэкап души сделан";
        }

        // Розыск — локальное состояние сессии: строка честно показывает уровень и «нет», когда чисто.
        string? wanted = _wantedLine?.Invoke();
        if (!string.IsNullOrWhiteSpace(wanted))
        {
            text += " · " + wanted;
        }

        return text;
    }

    /// <summary>
    /// Кредиты для плашек хаба: в доке — живой баланс смены (верфь в паузе симуляции уже могла его
    /// изменить), в предрейсовом хабе — общий предрейсовый кошелёк, он же кошелёк верфи.
    /// </summary>
    private double DisplayCredits(SimulationSnapshot? snapshot)
        => _dockedMode
            ? GameContext.DockedShipyardCredits ?? snapshot?.Credits ?? WorldSimulation.StartingCredits
            : GameContext.HubCredits;

    private string BuildObjective(SimulationSnapshot? snapshot)
    {
        if (snapshot is not null)
        {
            if (snapshot.Mission is { } mission)
            {
                return "Контракт активен: " + RunUiFormat.TypeTitle(mission.Offer.Type)
                    + Controls.Format(". Закройте доску ({back}) и летите к цели");
            }

            if (_pendingOffer is not null)
            {
                return Controls.Format("Контракт выбран — закройте доску ({back}) и займите штурвал");
            }

            return "Терминал контрактов или NPC · шлюз «ШЛЮЗ 3» — вернуться на корабль";
        }

        if (_pendingOffer is not null)
        {
            return "Контракт выбран — идите в шлюз «ШЛЮЗ 3» и садитесь на корабль";
        }

        return "Терминал контрактов или NPC: клерк, монах, инженер…";
    }

    /// <summary>
    /// Отписывается от событий хаба и удаляет слой с панелями (сам узел хаба освобождает владелец).
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // Закрываем карту до отписки: OnMegaMapClosed снимет StationModal и вернёт ввод, если хаб ещё играет.
        if (_megaMap.IsOpen)
        {
            _megaMap.Close();
        }

        // Панель лабораторий закрываем до отписки: её обработчик вернёт ввод хаба.
        if (_labs is not null && _labs.IsOpen)
        {
            _labs.Close();
        }

        if (_populationPanel.IsOpen)
        {
            _populationPanel.Close();
        }

        // Панель терминалов закрываем до _disposed: обработчик снимет StationModal и вернёт ввод.
        DisposeHubTerminals();

        CloseHubChatForTeardown();
        if (_diaryHost is { IsOpen: true })
        {
            _diaryHost.Close();
        }

        DisposeQuests();
        PersistPopulationState(force: true);
        _disposed = true;
        _megaMap.HandleShortcut = false;
        _populationPanel.HandleShortcut = false;
        _hub.DiaryRequested -= OnDiaryRequested;
        if (_diaryHost is not null)
        {
            _diaryHost.Closed -= OnDiaryClosed;
        }

        _hub.NpcInteracted -= OnNpcInteracted;
        _hub.MissionTerminalActivated -= OnMissionTerminal;
        _hub.RefuelKioskActivated -= OnRefuelKiosk;
        _hub.JukeboxActivated -= OnJukeboxActivated;
        _hub.DrawingBoardActivated -= OnDrawingBoardActivated;
        _hub.ShipyardTerminalActivated -= OpenShipyard;
        _hub.MediaTerminalActivated -= OpenMediaTerminal;
        _hub.BoardingRequested -= OnBoardingRequested;
        _hub.InteractableActivated -= OnHubInteractableActivated;
        _dialogue.Closed -= OnDialogueClosed;
        _dialogue.ChoiceSelected -= OnDialogueChoiceSelected;
        _dialogue.ChoiceActivated -= OnDialogueChoiceActivated;
        _dialogue.TextBlip -= OnDialogueTextBlip;
        _populationPanel.Opened -= OnPopulationRosterOpened;
        _populationPanel.Closed -= OnPopulationRosterClosed;
        _populationPanel.MemberConfirmed -= OnPopulationMemberConfirmed;
        _board.Closed -= OnBoardClosed;
        _board.OfferAccepted -= OnOfferAccepted;
        _board.AbandonRequested -= OnBoardAbandonRequested;
        _buffetPanel.OrderRequested -= OnBuffetOrderRequested;
        _buffetPanel.Closed -= OnBuffetClosed;
        _arcade.Closed -= OnArcadeClosed;
        _arcade.MultiplayerRequested -= OnArcadeMultiplayerRequested;
        _arcadeMatch.Closed -= OnArcadeMatchClosed;
        _karaoke.Closed -= OnKaraokeClosed;
        _drawingBoardPanel.Closed -= OnDrawingBoardClosed;
        _shipyard.Closed -= OnShipyardClosed;
        _saveSlots.SlotActivated -= OnSaveSlotActivated;
        _saveSlots.CloseRequested -= OnSavePanelCloseRequested;
        DisposeLabTerminal();
        _megaMap.Opened -= OnMegaMapOpened;
        _megaMap.Closed -= OnMegaMapClosed;
        _megaMap.NavigationTargetSelected -= OnMapNavigationTarget;
        _megaMap.HubZoneNavigationSelected -= OnMapHubZoneNavigation;
TearDownCurrencyExchange();
        _mediaHost.Closed -= OnMediaTerminalClosed;
        if (_onboarding != null && GodotObject.IsInstanceValid(_onboarding))
        {
            _onboarding.Detach();
            _onboarding.QueueFree();
        }

        _onboarding = null;
        if (GodotObject.IsInstanceValid(_uiLayer))
        {
            _uiLayer.QueueFree();
        }
    }

    // ------------------------------------------------------------------ Карта мега-станции

    private void OnMegaMapOpened()
    {
        if (_disposed)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnMegaMapClosed()
    {
        if (_disposed)
        {
            return;
        }

        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (_hub.IsPlaying && !_hub.IsLaunching)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    // ------------------------------------------------------------------ Ведение по станции из карты

    /// <summary>
    /// Карта выбрала комнату мега-плана целью ведения: хаб ставит маркер над следующей зоной
    /// реального маршрута и показывает подсказку в HUD. Комната без якоря в 3D-хабе честно
    /// сообщает, что вести некуда, вместо телепорта или подмены сцены.
    /// </summary>
    /// <param name="roomId">Комната мега-плана.</param>
    /// <param name="label">Подпись цели.</param>
    private void OnMapNavigationTarget(int roomId, string label)
    {
        if (_disposed)
        {
            return;
        }

        if (!_hub.SetNavigationTarget(roomId, label))
        {
            _hub.ShowBanner("ЦЕЛЬ ВНЕ 3D-ХАБА: " + label.ToUpperInvariant());
            return;
        }

        _hub.ShowBanner("ВЕДЕНИЕ: " + label.ToUpperInvariant());
    }

    /// <summary>Карта выбрала зону «как построено» целью ведения в 3D-хабе.</summary>
    /// <param name="zoneId">Идентификатор зоны схемы хаба.</param>
    /// <param name="label">Подпись цели.</param>
    private void OnMapHubZoneNavigation(string zoneId, string label)
    {
        if (_disposed)
        {
            return;
        }

        if (_hub.SetNavigationTargetZone(zoneId, label))
        {
            _hub.ShowBanner("ВЕДЕНИЕ: " + label.ToUpperInvariant());
        }
    }

    /// <summary>Индекс комнаты мега-плана, соответствующей текущей зоне 3D-хаба (или док).</summary>
    public int ResolveMegaPlayerRoom()
    {
        string hubRoomId = _hub.CurrentRoomId;
        int annexRoomId = _hub.ResolveMegaRoomIdForZone(hubRoomId);
        if (annexRoomId >= 0 && annexRoomId < _megaPlan.Rooms.Count)
        {
            return annexRoomId;
        }

        for (int i = 0; i < _megaPlan.Rooms.Count; i++)
        {
            StationRoom room = _megaPlan.Rooms[i];
            if (!room.IsSecret && room.IsHubAnchor && string.Equals(room.HubRoomId, hubRoomId, StringComparison.Ordinal))
            {
                return room.Id;
            }
        }

        return _megaPlan.EntryRoomId;
    }

    // ------------------------------------------------------------------ События хаба E1

    private void OnHubInteractableActivated(HubInteractable item)
    {
        if (_disposed)
        {
            return;
        }

        if (TryOpenHubTerminal(item))
        {
            return;
        }

        if (string.Equals(item.Id, "arcade_terminal", StringComparison.Ordinal))
        {
            OpenArcade();
            return;
        }

        if (item.Kind == HubInteractableKind.CurrencyTerminal
            || string.Equals(item.Id, CurrencyTerminalId, StringComparison.Ordinal))
        {
            OpenCurrencyExchange();
            return;
        }

        if (TryOpenLabTerminal(item))
        {
            return;
        }

        if (item.Kind == HubInteractableKind.SavePoint)
        {
            OpenSavePoint(item);
        }
    }

    private void OnJukeboxActivated()
    {
        if (_disposed)
        {
            return;
        }

        OpenKaraoke();
    }

// ------------------------------------------------------------------ Терминал инопланетных СМИ

    private MediaStationDesk CreateMediaDesk()
    {
        var desk = new MediaStationDesk(
            _worldSeed,
            0,
            _systemIndex,
            _model?.System.Name ?? string.Empty,
            _stationName,
            MediaFactionOf(_livingStation.Faction),
            Math.Max(0L, _livingStation.TimeSeconds));
        int published = desk.PublishNews(_livingStation.News);
        Log.Info(
            "StationHubUi",
            $"Терминал «Галнет»: изданий {desk.State.Outlets.Count}, новостей табло {published}, статей в ленте {desk.State.Feed.CaptureArticles().Length}.");
        return desk;
    }

    private static FactionId MediaFactionOf(FactionType faction) => faction switch
    {
        FactionType.EmpireOfDawn => FactionId.EmpireOfDawn,
        FactionType.OrderOfKeepers => FactionId.OrderOfKeepers,
        FactionType.FreeClans => FactionId.RustRaiders,
        _ => FactionId.VoidSyndicate,
    };

    /// <summary>
    /// Открывает терминал инопланетных СМИ: блокирует прогулку, входит в StationModal и
    /// показывает панель чтения на живом состоянии станции. Повторно/поверх другой модалки
    /// ничего не делает.
    /// </summary>
    public void OpenMediaTerminal()
    {
        if (_disposed || IsAnyHubModalOpen())
        {
            return;
        }

        SyncMediaClock(_dockedMode ? _dockedSnapshot?.Invoke() : null);
        _mediaHost.Bind(_mediaDesk);
        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        if (!_mediaHost.Open())
        {
            // Честный откат: терминал не открылся — возвращаем управление игроку.
            if (Controls.In(InputContext.StationModal))
            {
                Controls.Pop(InputContext.StationModal);
            }

            if (_hub.IsPlaying)
            {
                _hub.SetInputBlocked(false);
            }

            _info.Visible = true;
            return;
        }

        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    /// <summary>Закрывает терминал инопланетных СМИ, если он открыт (безопасно вне терминала).</summary>
    public void CloseMediaTerminal()
    {
        if (!_disposed)
        {
            _mediaHost.Close();
        }
    }

    private void OnMediaTerminalClosed()
    {
        if (_disposed)
        {
            return;
        }

        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (_hub.IsPlaying && !_hub.IsLaunching)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void SyncMediaClock(SimulationSnapshot? snapshot)
    {
        long second = Math.Max(0L, _livingStation.TimeSeconds);
        if (snapshot is not null)
        {
            second = Math.Max(second, ALifeClock.FromSimTime(snapshot.SimTime));
        }

        _mediaDesk.AdvanceTo(second);
        _mediaHost.SyncClock(second);
    }

    private bool IsAnyHubModalOpen()
        => _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _saveSlots.IsOpen || _megaMap.IsOpen
            || _mediaHost.IsOpen || _drawingBoardPanel.IsOpen || IsTerminalPanelOpen;

    /// <summary>
    /// Должен ли фоновый HUD хаба (карточка станции, плашка «Пока вас не было», чат-плашка,
    /// трекер заданий) уступить экран модалке. Одна точка истины: панели хаба, пауза, экран
    /// рангов, путеводитель, колесо эмоций и сцена старта. Хаб сам знает про блокировку ввода,
    /// путеводитель и старт, поэтому контроллер не дублирует список панелей.
    /// </summary>
    /// <returns><see langword="true"/> — фоновые карточки хаба нужно скрыть.</returns>
    private bool IsHubChromeSuppressed()
        // Освобождённый хаб (закрытие дока) считаем модалкой: карточки не должны лезть на экран.
        => !GodotObject.IsInstanceValid(_hub)
            || _hub.IsInputBlocked
            || _hub.IsDialogueOpen
            || _hub.IsGuideOpen
            || _hub.EmoteWheelOpen
            || _hub.IsLaunching;

    // ------------------------------------------------------------------ Стенная доска буфета

    private void OnDrawingBoardActivated()
    {
        if (_disposed)
        {
            return;
        }

        OpenDrawingBoard();
    }

    /// <summary>
    /// Открывает панель стенной доски буфета (без новых сцен и загрузки): хаб остаётся на месте,
    /// ввод блокируется, рисунок живёт на стене буфета и не пишется в снимок симуляции.
    /// </summary>
    private void OpenDrawingBoard()
    {
        if (_disposed || _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _drawingBoardPanel.Open(_worldSeed, _stationName, DrawingBoardCritic.BartenderId);
        ApplyDrawingBoardPreview();
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnDrawingBoardClosed()
    {
        if (_disposed)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        ApplyDrawingBoardPreview();
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    /// <summary>Переносит свежий рисунок и вердикт бармена на CRT-превью стены в буфете.</summary>
    private void ApplyDrawingBoardPreview()
    {
        DrawingBoardSnapshot snapshot = _drawingBoardPanel.Snapshot;
        DrawingBoardReview? review = _drawingBoardPanel.Review;
        if (snapshot.IsEmpty)
        {
            _hub.SetDrawingBoardPreview(null, null, null);
            return;
        }

        string author = snapshot.LastAuthorId > 1 ? "ЭКИПАЖ" : "КАПИТАН";
        string caption = "РЕВ. " + snapshot.Revision.ToString(CultureInfo.InvariantCulture) + " · " + author
            + (review is null
                ? string.Empty
                : "\n" + review.Score.ToString(CultureInfo.InvariantCulture) + "/10 · " + review.Headline);
        string footer = review is null ? string.Empty : review.CriticName + ": " + review.Comment;
        _hub.SetDrawingBoardPreview(snapshot, caption, footer);
    }
    // ------------------------------------------------------------------ Верфь и гараж

    private void OpenShipyard()
    {
        if (_disposed || _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _shipyard.Open(_worldSeed, _systemIndex, _stationName);
    }

    private void OnShipyardClosed()
    {
        if (_disposed)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OpenKaraoke()
    {
        if (_disposed || _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _karaoke.Open(_worldSeed, _stationName, _systemIndex);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnKaraokeClosed()
    {
        if (_disposed)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OpenArcade()
    {
        if (_disposed || _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        ulong seed = SeedHelper.Combine(_worldSeed, "arcade", unchecked((ulong)(uint)_runIndex));
        _arcade.Open(initialGame: 0, seed: seed);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnArcadeMultiplayerRequested()
    {
        if (_disposed || !_arcade.IsOpen || _arcadeMatch.IsOpen)
        {
            return;
        }

        _arcadeGameIndex = _arcade.ActiveGameIndex;
        _arcadeSeed = _arcade.Session.RootSeed;
        _arcade.Close(); // OnArcadeClosed вернёт хаб в обычное состояние; дальше откроем сетевой стол.
        OpenArcadeMatch();
    }

    private void OpenArcadeMatch()
    {
        if (_disposed || _arcadeMatch.IsOpen || _arcade.IsOpen || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _arcadeMatch.Open(_arcadeGameIndex);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnArcadeMatchClosed()
    {
        if (_disposed)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        // Возвращаемся к соло-автомату на той же игре и с тем же сидом сессии.
        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        ulong seed = _arcadeSeed != 0UL
            ? _arcadeSeed
            : SeedHelper.Combine(_worldSeed, "arcade", unchecked((ulong)(uint)_runIndex));
        _arcade.Open(initialGame: _arcadeGameIndex, seed: seed);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OnArcadeClosed()
    {
        if (_disposed)
        {
            return;
        }

        if (_arcade.Snake.Won)
        {
            Achievements.Apply(svc => svc.RecordArcadeWin(1, 0));
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OnDiaryRequested()
    {
        if (_disposed || _diaryHost is null || !_hub.IsPlaying || _hub.IsInputBlocked
            || _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen
            || _arcadeMatch.IsOpen || _karaoke.IsOpen || _shipyard.IsOpen || _saveSlots.IsOpen || _megaMap.IsOpen)
        {
            return;
        }

        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        _diaryHost.Sync(DiarySecond(snapshot), BuildDiaryPlace(snapshot));
        _diaryHost.Open();
        if (!_diaryHost.IsOpen)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnDiaryClosed()
    {
        if (_disposed)
        {
            return;
        }

        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private static long DiarySecond(SimulationSnapshot? snapshot)
        => snapshot is not null && double.IsFinite(snapshot.SimTime) && snapshot.SimTime > 0.0
            ? (long)Math.Floor(snapshot.SimTime)
            : 0L;

    private DiaryPlace BuildDiaryPlace(SimulationSnapshot? snapshot)
    {
        int galaxy = Math.Clamp(snapshot?.GalaxyIndex ?? 0, 0, DiaryPlace.MaxGalaxyIndex);
        int system = Math.Min(_systemIndex, DiaryPlace.MaxSystemIndex);
        int planet = -1;
        string planetName = string.Empty;
        if (_model is { Station: { } station } && _model.BodyCount > 0)
        {
            int host = Math.Clamp(station.HostBodyIndex, 0, _model.BodyCount - 1);
            if (host <= DiaryPlace.MaxPlanetIndex)
            {
                planet = host;
                planetName = _model.Body(host).Planet.Name;
            }
        }

        return planet >= 0
            ? new DiaryPlace(galaxy, -1, system, planet, -1, systemName: snapshot?.SystemName, planetName: planetName)
            : new DiaryPlace(galaxy, -1, system, -1, -1, systemName: snapshot?.SystemName);
    }

    private void OnNpcInteracted(string npcId, string displayName)
    {
        if (_disposed || _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen)
        {
            return;
        }

        string normalized = NormalizeNpcId(npcId);
        StationNpc? npc = _catalog.Find(normalized);
        if (npc is null)
        {
            Log.Warning("StationHubUi", $"NPC «{npcId}» ({displayName}) не найден в каталоге станции.");
            return;
        }

        int priorVisits = _npcVisits.TryGetValue(npc.Id, out int known) ? known : 0;
        _npcVisits[npc.Id] = priorVisits + 1;
        if (priorVisits == 0)
        {
            // Первое знакомство — единственная автозапись о NPC, чтобы дневник не превращался в лог визитов.
            SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
            _diaryJournal?.FriendMet(npc.Id, npc.DisplayName, DiarySecond(snapshot), BuildDiaryPlace(snapshot));
        }
        var memory = new NpcMemory(
            priorVisits,
            _lastHereItemId,
            _lastTakeawayItemId,
            _barOrdersHereSession,
            _contractsAcceptedSession,
            _monkBlessed);
        StationNpc personalized = StationNpcCatalog.WithMemory(npc, memory);
        if (personalized.Role == StationNpcRole.Monk)
        {
            SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
            personalized = StationNpcCatalog.WithConfessionDiff(personalized, BuildConfessionSummary(snapshot));
        }
        else if (personalized.Role == StationNpcRole.Bartender)
        {
            personalized = StationNpcCatalog.WithLivingStationRumors(personalized, _livingStation.BartenderRumors);
        }

        personalized = ApplyQuestDialogue(personalized);

        _hub.SetInputBlocked(true);
        _hub.SetDialogueOpen(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _dialogue.StatusLine = _statusLine;
        _dialogue.Open(personalized);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        AudioDirector.PlayUi(UiCue.Click, -3f);
    }

    private static ConfessionSummary BuildConfessionSummary(SimulationSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return StationNpcCatalog.PreRunConfession;
        }

        RunSnapshot run = snapshot.Run;
        double fuelBurned = Math.Max(0.0, ShipPhysicsProfile.Default.FuelMass - snapshot.Fuel);
        BuffetSnapshot buffet = snapshot.Buffet;
        return new ConfessionSummary(
            run.Status == RunStatus.Active,
            run.MissionsCompleted,
            run.MissionsFailed,
            run.MissionsAbandoned,
            run.MissionsExpired,
            fuelBurned,
            run.RefuelSpentCredits,
            buffet.SpentCredits,
            buffet.OrdersHere + buffet.OrdersTakeaway,
            run.EarnedCredits);
    }

    private void OnDialogueTextBlip()
    {
        StationNpc? npc = _dialogue.CurrentNpc;
        if (_disposed || npc is null)
        {
            return;
        }

        VoiceBlipKind kind = npc.Species switch
        {
            StationNpcSpecies.Cyborg => VoiceBlipKind.Cyborg,
            StationNpcSpecies.Reptilian => VoiceBlipKind.Reptilian,
            StationNpcSpecies.Insectoid => VoiceBlipKind.Insectoid,
            StationNpcSpecies.EnergyBeing => VoiceBlipKind.EnergyBeing,
            _ => VoiceBlipKind.Human,
        };
        int variant = _blipCounter++ % UiSynth.VoiceVariantCount;
        AudioDirector.PlayVoiceBlip(kind, variant);
    }

    private static string NormalizeNpcId(string? npcId)
    {
        string id = (npcId ?? string.Empty).Trim();
        if (id.StartsWith("npc:", StringComparison.OrdinalIgnoreCase))
        {
            id = id[4..];
        }
        else if (id.StartsWith("npc_", StringComparison.OrdinalIgnoreCase))
        {
            id = id[4..];
        }

        return id;
    }

    // ------------------------------------------------------------------ Жители станции (Population Phase 2)

    private bool CanOpenPopulationRoster()
    {
        if (_disposed || !_hub.IsPlaying || _hub.IsInputBlocked || _populationPanel.IsOpen)
        {
            return false;
        }

        return !_dialogue.IsOpen && !_board.IsOpen && !_buffetPanel.IsOpen && !_arcade.IsOpen
            && !_arcadeMatch.IsOpen && !_karaoke.IsOpen && !_shipyard.IsOpen && !_drawingBoardPanel.IsOpen
            && !_saveSlots.IsOpen && !_megaMap.IsOpen;
    }

    private void OnPopulationRosterOpened()
    {
        if (_disposed)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        if (!Controls.In(InputContext.StationModal))
        {
            Controls.Push(InputContext.StationModal);
        }

        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnPopulationRosterClosed()
    {
        if (_disposed || _switchingToPopulationDialogue || _dialogue.IsOpen)
        {
            return;
        }

        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OnPopulationMemberConfirmed(NpcPopulationMember member)
    {
        if (_disposed || member is null || _dialogue.IsOpen)
        {
            return;
        }

        _switchingToPopulationDialogue = true;
        _populationPanel.Close();
        _switchingToPopulationDialogue = false;
        OpenPopulationDialogue(member);
    }

    private void OpenPopulationDialogue(NpcPopulationMember member)
    {
        if (_disposed)
        {
            return;
        }

        long second = PopulationGameSecond();
        bool firstMeeting = _populationState.FindMember(_populationPlan.SiteKey, member.Slot) is null;
        _populationState.MeetMember(_populationPlan, member, second, 0);
        if (firstMeeting)
        {
            SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
            _diaryJournal?.FriendMet(
                "population:" + _populationPlan.SiteKey + ":" + member.Slot.ToString(CultureInfo.InvariantCulture),
                member.Name,
                DiarySecond(snapshot),
                BuildDiaryPlace(snapshot));
        }

        PopulationPlayerContext context = BuildPopulationPlayerContext();
        PopulationDialogueTree tree = PopulationDialogueBuilder.Build(_populationPlan, member, context);
        _populationDialogueMember = member;
        _populationDialogueTree = tree;
        _hub.SetInputBlocked(true);
        _hub.SetDialogueOpen(true);
        if (!Controls.In(InputContext.StationModal))
        {
            Controls.Push(InputContext.StationModal);
        }

        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _dialogue.StatusLine = PopulationDialogueAdapter.StatusLine(tree);
        _dialogue.Open(PopulationDialogueAdapter.ToStationNpc(tree));
        AudioDirector.PlayUi(UiCue.PanelOpen);
        AudioDirector.PlayUi(UiCue.Click, -3f);
    }

    private PopulationPlayerContext BuildPopulationPlayerContext()
    {
        PopulationSiteStandingEntry? relation = _populationState.FindRelation(_populationPlan.SiteKey, _populationPlan.FactionId);
        string playerName = GameContext.CurrentStartPlan?.PlayerName ?? string.Empty;
        return new PopulationPlayerContext
        {
            PlayerName = playerName,
            Standing = relation?.Standing ?? 0,
            WantedLevel = Math.Clamp(_wantedLevel?.Invoke() ?? 0, 0, 6),
            RaceRelation = 0,
            WeaponDrawn = false,
            SameFaith = false,
            // Станционный переводчик считаем доступным: иначе инопланетные жители были бы
            // недоступны в хабе до отдельной механики переводчика.
            TranslatorAvailable = true,
        };
    }

    private long PopulationGameSecond()
    {
        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        return DiarySecond(snapshot);
    }

    private void ApplyPopulationDialogueChoice(string choiceId)
    {
        if (_populationDialogueMember is null || _disposed)
        {
            return;
        }

        int delta = choiceId switch
        {
            "pop.talk" => 2,
            "pop.talk.back" => 1,
            "pop.rumors" => 1,
            "pop.trade" => 1,
            "pop.trade.confirm" => 1,
            "pop.quest.accept" => 2,
            _ => 0,
        };
        if (delta == 0)
        {
            return;
        }

        int standing = _populationState.AdjustMemberStanding(
            _populationPlan,
            _populationDialogueMember,
            delta,
            PopulationGameSecond());
        _populationStore.MarkDirty();
        if (_populationDialogueTree is not null)
        {
            _dialogue.StatusLine = PopulationDialogueAdapter.StatusLine(_populationDialogueTree)
                + " · отношение " + standing.ToString(CultureInfo.InvariantCulture);
        }
    }

    private void ApplyPopulationBarter()
    {
        if (_populationDialogueMember is null || _disposed)
        {
            return;
        }

        int standing = _populationState.AdjustMemberStanding(
            _populationPlan,
            _populationDialogueMember,
            5,
            PopulationGameSecond());
        _populationStore.MarkDirty();
        if (_populationDialogueTree is not null)
        {
            _dialogue.StatusLine = PopulationDialogueAdapter.StatusLine(_populationDialogueTree)
                + " · обмен, отношение " + standing.ToString(CultureInfo.InvariantCulture);
        }

        AudioDirector.PlayUi(UiCue.Confirm);
    }

    private void PersistPopulationState(bool force)
    {
        if (force)
        {
            _populationStore.MarkDirty();
        }

        _populationStore.SaveNowIfDirty();
    }

    private void OnBoardingRequested()
    {
        // Чат закрывается молча: сцена старта уже забирает управление и прячет плашки.
        CloseHubChatForTeardown();
        // Во время сцены старта корабля информационная плашка хаба не нужна (E1 показывает карточку рейса).
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
    }

    private void OnMissionTerminal()
    {
        if (_disposed || _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen)
        {
            return;
        }

        OpenMissionBoard();
    }

    private void OnRefuelKiosk()
    {
        if (_disposed || _dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen)
        {
            return;
        }

        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        StationNpc npc = BuildRefuelTerminal(snapshot);
        _hub.SetInputBlocked(true);
        _hub.SetDialogueOpen(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _dialogue.StatusLine = _statusLine;
        _dialogue.Open(npc);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        if (snapshot is not null
            && snapshot.Fuel < FuelBarCapacity - 1e-9
            && DisplayCredits(snapshot) + 1e-9 < Math.Ceiling((FuelBarCapacity - snapshot.Fuel) * WorldSimulation.RefuelPricePerUnit - 1e-9))
        {
            AudioDirector.PlayUi(UiCue.Denied, -2f);
        }
    }

    private StationNpc BuildRefuelTerminal(SimulationSnapshot? snapshot)
    {
        string price = WorldSimulation.RefuelPricePerUnit.ToString("0.#", CultureInfo.InvariantCulture);
        string capacity = FuelBarCapacity.ToString("0.0", CultureInfo.InvariantCulture);
        var okChoice = new StationDialogueChoice("refuel.ok", "Понятно", null, StationNpcAction.Close);
        var cancelChoice = new StationDialogueChoice("refuel.cancel", "Не сейчас", null, StationNpcAction.Close);

        if (snapshot is null)
        {
            // До старта полёта бак полон и заправка не нужна: показываем памятку о R на станции.
            return BuildRefuelNpc(
                new[]
                {
                    $"Корабль заправлен под завязку: бак {capacity} / {capacity}.",
                    $"В полёте на станции жми R: {price} кр./ед., цена ceil((50 − остаток) × {price}).",
                    "Топливо тратят суперкруиз (X), «Каскадёр» (J), посадка (F) и взлёт (F).",
                },
                okChoice);
        }

        double missing = Math.Max(0.0, FuelBarCapacity - snapshot.Fuel);
        double credits = DisplayCredits(snapshot);
        int cost = Math.Max(0, (int)Math.Ceiling((missing * WorldSimulation.RefuelPricePerUnit) - 1e-9));
        string fuelText = snapshot.Fuel.ToString("0.0", CultureInfo.InvariantCulture);
        if (missing <= 1e-9)
        {
            return BuildRefuelNpc(
                new[]
                {
                    $"Бак полон: {capacity} / {capacity}. Заправка не нужна.",
                    $"Цена топлива — {price} кр./ед. (ceil((50 − остаток) × {price})).",
                    "В полёте на станции всегда доступна клавиша R.",
                },
                okChoice);
        }

        if (credits + 1e-9 < cost)
        {
            return BuildRefuelNpc(
                new[]
                {
                    $"Топливо: {fuelText} / {capacity}. До полного бака — {cost} кр. ({price} кр./ед.).",
                    $"Кредитов не хватает: есть {credits.ToString("0", CultureInfo.InvariantCulture)} кр. В долг Архитектор не даёт.",
                    "Нажмите R в полёте на станции — ядро сообщит точную причину отказа.",
                },
                okChoice);
        }

        var confirmChoice = new StationDialogueChoice(
            "refuel.confirm",
            $"Заправиться — {cost} кр.",
            null,
            StationNpcAction.None);
        return BuildRefuelNpc(
            new[]
            {
                $"Топливо: {fuelText} / {capacity}. Полный бак: +{missing.ToString("0.0", CultureInfo.InvariantCulture)} ед. за {cost} кр.",
                $"Тариф — {price} кр./ед.: ceil((50 − остаток) × {price}). Округление вверх.",
                "Заправка спишет кредиты и зальёт бак до 50.0. Или нажмите R в полёте.",
            },
            confirmChoice,
            cancelChoice);
    }

    private static StationNpc BuildRefuelNpc(string[] lines, params StationDialogueChoice[] choices)
    {
        var root = new StationDialogueNode("root", lines, choices);
        var portrait = new NpcPortrait(
            StationNpcSpecies.Cyborg,
            1,
            1,
            0,
            2,
            0x8FA6B8u,
            0x2A3540u,
            0x7DFF5Au,
            0x7DFF5Au);
        return new StationNpc(
            "refuel_kiosk",
            StationNpcRole.StationAi,
            "Терминал заправки",
            "Кубрик экипажа · топливо",
            StationNpcSpecies.Cyborg,
            "считает топливо и не спорит",
            0x7DFF5Au,
            portrait,
            lines.Length > 0 ? lines[0] : "Терминал заправки.",
            new[] { "Бак — 50 единиц, тариф — 3 кр./ед." },
            "root",
            new[] { root });
    }

    // ------------------------------------------------------------------ Диалог

    private void OnDialogueChoiceSelected(string choiceId)
    {
        if (_disposed)
        {
            return;
        }

        if (_populationDialogueMember is not null && choiceId.StartsWith("pop.", StringComparison.Ordinal))
        {
            ApplyPopulationDialogueChoice(choiceId);
        }

        if (string.Equals(choiceId, "refuel.confirm", StringComparison.Ordinal))
        {
            SimulationSnapshot? refuel = _dockedMode ? _dockedSnapshot?.Invoke() : null;
            _diaryJournal?.VisitLogged(
                "refuel-" + _systemIndex.ToString(CultureInfo.InvariantCulture) + "-" + DiaryHookCatalog.CleanId(_stationName),
                "заправка на «" + _stationName + "»",
                DiarySecond(refuel),
                BuildDiaryPlace(refuel));
            _requestRefuel?.Invoke();
            AudioDirector.PlayUi(UiCue.Confirm);
            return;
        }

        AudioDirector.PlayUi(UiCue.Click, -4f);
    }

    private void OnDialogueChoiceActivated(string choiceId, StationNpcAction action)
    {
        if (_disposed)
        {
            return;
        }

        switch (action)
        {
            case StationNpcAction.OpenMissionBoard:
                _switchingToBoard = true;
                _dialogue.Close();
                _switchingToBoard = false;
                OpenMissionBoard();
                break;

            case StationNpcAction.MonkBlessing:
                _monkBlessed = true;
                Refresh(force: true);
                _dialogue.StatusLine = _statusLine;
                AudioDirector.PlayUi(UiCue.Confirm);
                break;

            case StationNpcAction.BarOrder:
                _switchingToBuffet = true;
                _dialogue.Close();
                _switchingToBuffet = false;
                OpenBuffet();
                break;

            case StationNpcAction.PersonalQuest:
                StationNpc? questNpc = _dialogue.CurrentNpc;
                _switchingToQuestOffer = true;
                _dialogue.Close();
                _switchingToQuestOffer = false;
                if (questNpc is not null)
                {
                    OpenPersonalQuestOffer(questNpc);
                }

                if (!_questOfferActive)
                {
                    // Панель не открылась — возвращаем управление хабу, чтобы не остаться в модалке.
                    Controls.Pop(InputContext.StationModal);
                    if (_hub.IsPlaying)
                    {
                        _hub.SetInputBlocked(false);
                        _info.Visible = true;
                    }
                }

                break;

            case StationNpcAction.Close:
                AudioDirector.PlayUi(UiCue.Back, -3f);
                break;

            case StationNpcAction.PopulationTrade:
                // Витрина жителя — данные ядра; реальная покупка/перенос в трюм выполняется
                // интегратором экономики, UI не мутирует мир напрямую (AGENT.md §4.7).
                AudioDirector.PlayUi(UiCue.Click, -4f);
                break;

            case StationNpcAction.PopulationBarter:
                ApplyPopulationBarter();
                break;

            default:
                // Действия с Action == None (например, refuel.confirm) обрабатываются в OnDialogueChoiceSelected.
                break;
        }
    }

    private void OnDialogueClosed()
    {
        if (_disposed)
        {
            return;
        }

        // Диалог закрыт: даже если сразу открывается доска/бар/поручение, слой диалога снимаем,
        // иначе амбиентный HUD хаба остался бы скрытым под следующей панелью.
        _hub.SetDialogueOpen(false);

        if (_populationDialogueMember is not null)
        {
            PersistPopulationState(force: true);
            _populationDialogueMember = null;
            _populationDialogueTree = null;
        }

        if (_switchingToBoard || _switchingToBuffet || _switchingToQuestOffer)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    // ------------------------------------------------------------------ Доска контрактов

    private void OpenMissionBoard()
    {
        if (_disposed)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;

        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        IReadOnlyList<MissionOffer> offers;
        MissionState? activeMission;
        double credits;
        double fuel;
        string runInfo;
        string stationName;
        double simTime;
        IReadOnlyDictionary<int, int>? tradeCargo;

        if (snapshot is not null)
        {
            offers = snapshot.MissionOffers;
            activeMission = snapshot.Mission;
            credits = DisplayCredits(snapshot);
            fuel = snapshot.Fuel;
            runInfo = BuildRunInfo(snapshot.Run);
            stationName = string.IsNullOrWhiteSpace(snapshot.StationName) ? _stationName : snapshot.StationName;
            simTime = snapshot.SimTime;
            tradeCargo = snapshot.TradeCargo;
        }
        else
        {
            offers = GeneratePreRunOffers();
            activeMission = _pendingOffer is { } pending
                ? new MissionState(pending, MissionStatus.Accepted, 0.0, pending.DeadlineSeconds, 0.0)
                : null;
            credits = _dockedMode ? WorldSimulation.StartingCredits : GameContext.HubCredits;
            fuel = FuelBarCapacity;
            runInfo = "СМЕНА " + (_runIndex + 1).ToString(CultureInfo.InvariantCulture)
                + " · КВОТА 0 / " + RunUiFormat.Integer(WorldSimulation.RunQuotaCredits) + " кр"
                + " · ДО КОНЦА СМЕНЫ " + RunUiFormat.Time(WorldSimulation.RunTimeLimitSeconds);
            stationName = _stationName;
            simTime = 0.0;
            tradeCargo = null;
        }

        _board.AbandonEnabled = _dockedMode && activeMission is not null && _abandonMission is not null;
        _board.Open(
            offers,
            activeMission: activeMission,
            credits: credits,
            fuel: fuel,
            runInfo: runInfo,
            stationName: stationName,
            model: _model,
            simTime: simTime,
            maxFuel: FuelBarCapacity,
            tradeCargo: tradeCargo);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private IReadOnlyList<MissionOffer> GeneratePreRunOffers()
    {
        if (_model is null)
        {
            return Array.Empty<MissionOffer>();
        }

        try
        {
            return MissionGenerator.GenerateOffers(_worldSeed, 0, _systemIndex, _runIndex, 0, _model);
        }
        catch (Exception ex)
        {
            Log.Warning("StationHubUi", $"Не удалось сгенерировать доску контрактов: {ex.Message}");
            return Array.Empty<MissionOffer>();
        }
    }

    private static string BuildRunInfo(RunSnapshot run)
    {
        string remaining = RunUiFormat.Time(Math.Max(0.0, run.TimeRemainingSeconds));
        return "СМЕНА " + (run.RunIndex + 1).ToString(CultureInfo.InvariantCulture)
            + " · КВОТА " + RunUiFormat.Integer(run.EarnedCredits) + " / " + RunUiFormat.Integer(run.QuotaCredits) + " кр"
            + " · ДО КОНЦА СМЕНЫ " + remaining;
    }

    private void OnBoardClosed()
    {
        if (_disposed)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OnBoardAbandonRequested()
    {
        if (_disposed)
        {
            return;
        }

        _abandonMission?.Invoke();
        AudioDirector.PlayUi(UiCue.Denied, -3f);
        Refresh(force: true);
    }

    private void OnOfferAccepted(MissionOffer offer)
    {
        if (_disposed)
        {
            return;
        }

        _pendingOffer = offer;
        _contractsAcceptedSession++;
        SimulationSnapshot? accepted = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        _diaryJournal?.ContractSigned(
            "contract-" + _systemIndex.ToString(CultureInfo.InvariantCulture) + "-" + offer.OfferIndex.ToString(CultureInfo.InvariantCulture),
            offer.Title,
            DiarySecond(accepted),
            BuildDiaryPlace(accepted),
            offer.RewardCredits);
        _acceptOffer?.Invoke(offer);
        Refresh(force: true);
        _board.SetNotice(
            Controls.Format(
                "ЗАЯВКА №" + offer.OfferIndex.ToString(CultureInfo.InvariantCulture)
                + " · ПЕЧАТЬ ПОСТАВЛЕНА. Закройте доску ({back}) и следуйте к кораблю."),
            false);
        AudioDirector.PlayUi(UiCue.Type, -2f);
        AudioDirector.PlayUi(UiCue.Confirm);
    }

    // ------------------------------------------------------------------ Буфет «здесь или с собой»

    private void OpenBuffet()
    {
        if (_disposed)
        {
            return;
        }

        _hub.SetInputBlocked(true);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        if (_dockedMode)
        {
            SimulationSnapshot? snapshot = _dockedSnapshot?.Invoke();
            SimulationNotice? latest = snapshot is null ? null : FindLatestBarNotice(snapshot.Notices);
            _lastBarNoticeId = latest?.Id ?? 0;
            string? notice = latest?.Text;
            bool warning = latest?.Kind is NoticeKind.Warning or NoticeKind.Danger;
            _buffetPanel.Open(
                DisplayCredits(snapshot),
                snapshot?.Buffet ?? BuffetSnapshot.Empty,
                notice,
                warning);
        }
        else
        {
            _buffetPanel.Open(GameContext.HubCredits, GameContext.HubBuffet);
        }

        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void OnBuffetOrderRequested(BarOrderRequest request)
    {
        if (_disposed)
        {
            return;
        }

        if (_dockedMode)
        {
            if (_orderBar is null)
            {
                _buffetPanel.SetNotice(
                    "Касса буфета не подключена к ядру: интегратору нужен колбэк orderBar.",
                    true);
                AudioDirector.PlayUi(UiCue.Denied, -3f);
                return;
            }

            _pendingBarRequest = request;
            _orderBar(request);
            return;
        }

        BarOrderOutcome outcome = GameContext.TryBuyHubBuffet(request.ItemId, request.Takeaway);
        if (!outcome.Success)
        {
            _buffetPanel.UpdateState(GameContext.HubCredits, GameContext.HubBuffet, outcome.Text, true);
            AudioDirector.PlayUi(UiCue.Denied, -2f);
            return;
        }

        if (outcome.Item is { } item)
        {
            if (request.Takeaway)
            {
                _lastTakeawayItemId = item.Id;
            }
            else
            {
                _lastHereItemId = item.Id;
                _barOrdersHereSession++;
            }
        }

        string notice = outcome.Text;
        if (!request.Takeaway && _barOrdersHereSession == 5)
        {
            notice += " " + BarOrderRules.FifthOrderLine;
        }

        _buffetPanel.UpdateState(GameContext.HubCredits, GameContext.HubBuffet, notice, false);
        AudioDirector.PlayUi(UiCue.Confirm, -2f);
        Achievements.Apply(svc => svc.RecordBuffetVisit(1, 0));
        Refresh(force: true);
    }

    private void OnBuffetClosed()
    {
        if (_disposed)
        {
            return;
        }

        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        _pendingBarRequest = null;
        Refresh(force: true);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    // ------------------------------------------------------------------ Точки сохранения

    /// <summary>
    /// Точка сохранения (храм/терминал/койка): одно взаимодействие → панель слотов.
    /// Подпись и причина берутся из <see cref="SaveSitePolicy"/> по крестику пилота, поэтому
    /// «Атеист» видит светский «чёрный ящик» там, где носящий крестик видит «Тихий груз».
    /// </summary>
    /// <param name="item">Интерактивная точка хаба.</param>
    private async void OpenSavePoint(HubInteractable item)
    {
        if (_disposed || _savePointOpening || item.Site == SaveSiteKind.None)
        {
            return;
        }

        if (_dialogue.IsOpen || _populationPanel.IsOpen || _board.IsOpen || _buffetPanel.IsOpen || _arcade.IsOpen || _arcadeMatch.IsOpen
            || _karaoke.IsOpen || _shipyard.IsOpen || _drawingBoardPanel.IsOpen || _saveSlots.IsOpen
            || IsAnyHubModalOpen())
        {
            return;
        }

        PlayerProfileStore.EnsureLoaded();
        SaveSitePlan plan = SaveSitePolicy.Resolve(item.Site, SaveSitePolicy.HasCross(PlayerProfileStore.Current.CrossId));
        if (_saveBridge is null)
        {
            // Предрейсовый хаб: смена ещё не начиналась — честный отказ вместо пустого слота.
            _hub.ShowBanner("СМЕНА ЕЩЁ НЕ НАЧАЛАСЬ · СОХРАНЕНИЕ — ПОСЛЕ СТАРТА РЕЙСА");
            AudioDirector.PlayUi(UiCue.Denied, -2f);
            return;
        }

        HubSaveOffer offer;
        _savePointOpening = true;
        try
        {
            offer = await _saveBridge.OfferAsync(plan);
        }
        catch (Exception ex)
        {
            Log.Warning("StationHubUi", $"Точка сохранения «{item.Id}»: слоты не читаются: {ex.Message}");
            _hub.ShowBanner("СЛОТЫ НЕДОСТУПНЫ · ПРОВЕРЬТЕ ПАПКУ СОХРАНЕНИЙ");
            AudioDirector.PlayUi(UiCue.Denied, -2f);
            return;
        }
        finally
        {
            _savePointOpening = false;
        }

        // Пока читали слоты, хаб мог закрыться (посадка/смена закончилась) или открыться другая
        // модалка — панель не открываем, чтобы не оставить лишний StationModal в стеке ввода.
        if (_disposed || !_hub.IsPlaying || _hub.IsLaunching || IsAnyHubModalOpen())
        {
            return;
        }

        _pendingSaveSite = plan;
        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        _saveSlots.Open(SaveSlotsMode.Save, offer.Slots, offer.Decision, offer.Suggested);
        _saveSlots.SetNote(plan.MoodLine);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        Log.Info("StationHubUi", $"Точка сохранения «{item.Id}» ({plan.Reason}): панель слотов открыта.");
    }

    private async void OnSaveSlotActivated(SaveSlotId slot)
    {
        if (_disposed || _saveBridge is null || _pendingSaveSite is not { } plan)
        {
            return;
        }

        _saveSlots.SetBusy(true);
        HubSaveReport report;
        try
        {
            report = await _saveBridge.SaveAsync(plan, slot);
        }
        catch (Exception ex)
        {
            Log.Warning("StationHubUi", $"Ошибка записи слота {slot} из хаба: {ex.Message}");
            report = HubSaveReport.Failed("НЕ УДАЛОСЬ СОХРАНИТЬ · ПРОВЕРЬТЕ МЕСТО НА ДИСКЕ");
        }

        if (_disposed || !_hub.IsPlaying)
        {
            return;
        }

        if (!report.Saved)
        {
            _saveSlots.SetBusy(false);
            _saveSlots.SetNote(report.Note);
            AudioDirector.PlayUi(UiCue.Denied);
            return;
        }

        _saveSlots.SetSlots(report.Slots);
        CloseSavePanel();
        _hub.ShowBanner(plan.Banner);
        AudioDirector.PlayUi(UiCue.Confirm);
        Log.Info("StationHubUi", $"Сохранено из хаба: {slot} ({plan.Reason}).");
    }

    private void OnSavePanelCloseRequested()
    {
        if (_disposed)
        {
            return;
        }

        CloseSavePanel();
    }

    /// <summary>Закрывает панель слотов и возвращает управление станции (идемпотентно).</summary>
    private void CloseSavePanel()
    {
        _pendingSaveSite = null;
        if (_saveSlots.IsOpen)
        {
            _saveSlots.Close();
        }

        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
    }
}
