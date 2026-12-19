using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Input;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Guide;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Station;

/// <summary>
/// Свободная 3D-локация орбитальной станции: вид от третьего лица, бег, прыжки, несколько комнат
/// (зал ожидания, канцелярия контрактов, храм, буфет, кубрик, шлюз «ШЛЮЗ 3») и взаимодействие с NPC
/// и терминалами. Заменяет линейное интро <c>StationIntroView</c> для «Новой игры».
/// </summary>
/// <remarks>
/// <para>
/// Сцена полностью процедурная (примитивы Godot + несколько <see cref="ArrayMesh"/> + CRT-экраны в
/// <see cref="SubViewport"/> + шейдер неба <c>assets/shaders/station_intro_sky.gdshader</c>); внешних
/// текстур и ассетов нет. Координаты — метры, пол всех комнат на <c>y = 0</c>, начало координат — в
/// центре зала ожидания. Компоновка: зал (центр), западный коридор → канцелярия контрактов,
/// юго-западный коридор → храм, юго-восточный коридор → буфет, восточный коридор → шлюз «ШЛЮЗ 3»
/// (с окном на пристыкованный корабль), южный коридор из шлюза → кубрик экипажа с терминалом заправки.
/// </para>
/// <para>
/// Интеграция: <c>Begin</c> запускает прогулку; UI-агент подписывается на события
/// <see cref="MissionTerminalActivated"/>, <see cref="RefuelKioskActivated"/>, <see cref="NpcInteracted"/>,
/// <see cref="BoardingRequested"/>, <see cref="MediaTerminalActivated"/>, <see cref="InteractableActivated"/>
/// и вызывает <see cref="SetInputBlocked"/>, пока открыта модальная панель. Посадка на корабль вызывает
/// <c>onBoardShip</c>: в доковом хабе (<see cref="BoardingCutsceneEnabled"/> = <see langword="false"/>)
/// сразу, без кат-сцены, — игрок возвращается в кабину той же сцены (бесшовный мир, AGENT.md §3.2);
/// в автономной сцене — после короткой сцены старта. <c>Esc</c> без модальной панели
/// поднимает <see cref="PauseRequested"/> (если есть подписчик — пауза интегратора), иначе вызывает
/// <see cref="Cancel"/>.
/// </para>
/// </remarks>
public partial class StationHubView : Node3D
{
    /// <summary>Сигнал: посадка завершена (сцена старта доиграла, Skip или прямой вызов) — можно переходить в полёт.</summary>
    [Signal]
    public delegate void FinishedEventHandler();

    /// <summary>Сигнал: прогулка отменена (Esc/выход в меню); <see cref="Finished"/> не поднимается.</summary>
    [Signal]
    public delegate void CancelledEventHandler();

    /// <summary>Сигнал: сработала интерактивная точка (стабильный id: mission_terminal, refuel_kiosk, npc:monk, boarding_gate, …).</summary>
    /// <param name="interactableId">Стабильный идентификатор точки.</param>
    [Signal]
    public delegate void InteractedEventHandler(string interactableId);

    /// <summary>Сигнал: игрок перешёл в другую комнату/коридор (id зоны).</summary>
    /// <param name="roomId">Идентификатор зоны, например concourse, mission_office, chapel, bar, crew_quarters, gate_hall.</param>
    [Signal]
    public delegate void RoomChangedEventHandler(string roomId);

    /// <summary>Станция по умолчанию для автономного запуска и пустого имени.</summary>
    public const string FallbackStationName = "ТИХАЯ ПРИСТАНЬ";

    /// <summary>Название корабля экипажа (канон «Утренняя Звезда»).</summary>
    public const string ShipName = "Утренняя Звезда";

    /// <summary>Максимальный размер экипажа (задел под кооператив 2–4: спутники идут следом за игроком).</summary>
    public const int MaxCrewCount = 4;

    /// <summary>Длительность сцены старта корабля (полёт до финальной вспышки), секунды.</summary>
    public const float LaunchSeconds = 3.8f;

    /// <summary>Длительность финальной вспышки/затемнения после сцены старта, секунды.</summary>
    public const float LaunchFinaleSeconds = 0.7f;

    /// <summary>Максимальная дистанция взаимодействия по умолчанию, метры.</summary>
    public const float DefaultInteractRange = 2.2f;

    /// <summary>Текст верхней подсказки управления.</summary>
    public const string ControlsHint = "WASD — идти · Shift — бег · Space — прыжок · E — взаимодействовать · U — дневник · Z — вид 1-е/3-е · Esc — меню";

    /// <summary>Видимая подсказка открытия процедурной карты станции в хабе.</summary>
    public const string MegaMapPromptText = "КАРТА СТАНЦИИ (M)";

    private StationMegaSummary? _megaStation;

    private const float MaxFrameDelta = 0.1f;
    private const int BoardJokeCount = 4;
    private const int MediaCrtLineCount = 4;
    private const ulong SeedSalt = 0x4855425354415431UL; // "HUBSTAT1"
    private const string ShipDisplayUpper = "УТРЕННЯЯ ЗВЕЗДА";

    private enum HubPhase
    {
        Idle,
        Roam,
        Launch,
        Done,
    }

    /// <summary>Автозапуск при открытии сцены напрямую (F6 / отдельный запуск).</summary>
    [Export]
    public bool AutoStartOnReady { get; set; } = true;

    /// <summary>Мировой сид для автономного запуска.</summary>
    [Export]
    public ulong DefaultWorldSeed { get; set; } = 0x4F4459414C555441UL; // "ODYALUTA"

    /// <summary>Станция для автономного запуска.</summary>
    [Export]
    public string DefaultStationName { get; set; } = FallbackStationName;

    /// <summary>Тип планеты для автономного запуска (палитра планеты за окнами и на старте).</summary>
    [Export]
    public PlanetType DefaultPlanetType { get; set; } = PlanetType.Desert;

    /// <summary>Размер экипажа для автономного запуска (1–4).</summary>
    [Export(PropertyHint.Range, "1,4,1")]
    public int DefaultCrewCount { get; set; } = 1;

    /// <summary>Событие: активирован терминал контрактов (канцелярия). UI открывает панель контрактов и вызывает <see cref="SetInputBlocked"/>.</summary>
    public event Action? MissionTerminalActivated;

    /// <summary>Событие: активирован терминал заправки/снаряжения (кубрик).</summary>
    public event Action? RefuelKioskActivated;

    /// <summary>Событие: игрок заговорил с NPC (<c>npcId</c> из каталога, <c>displayName</c> — отображаемое имя).</summary>
    public event Action<string, string>? NpcInteracted;

    /// <summary>Событие: активирован музыкальный автомат «Хиты смены» в буфете (id <c>jukebox</c>). UI открывает панель караоке и вызывает <see cref="SetInputBlocked"/>.</summary>
    public event Action? JukeboxActivated;

    /// <summary>Событие: активирована стенная доска «Рисунки экипажа» в буфете (id <c>drawing_board</c>). UI открывает панель рисования и вызывает <see cref="SetInputBlocked"/>.</summary>
    public event Action? DrawingBoardActivated;

    /// <summary>Событие: активирован терминал верфи/гаража в кубрике (id <c>shipyard_terminal</c>). UI открывает панель верфи и вызывает <see cref="SetInputBlocked"/>.</summary>
    public event Action? ShipyardTerminalActivated;

    /// <summary>
    /// Событие: игрок активировал точку сохранения (<c>save_altar</c> в храме, <c>save_terminal</c> в зале
    /// или <c>save_bunk</c> в кубрике). Интегратор открывает панель слотов, пишет слот и возвращает
    /// управление; подпись точки уже учитывает крестик пилота (см. <see cref="HubInteractable.Label"/>).
    /// </summary>
    public event Action<HubInteractable>? SavePointActivated;

    /// <summary>
    /// Событие: активирован терминал инопланетных СМИ «Галнет» в зале ожидания (<c>media_terminal</c>).
    /// UI открывает панель чтения СМИ и вызывает <see cref="SetInputBlocked"/>.
    /// </summary>
    public event Action? MediaTerminalActivated;

    /// <summary>Событие: запрошена посадка на корабль (шлюз «ШЛЮЗ 3»); сразу после него запускается сцена старта.</summary>
    public event Action? BoardingRequested;

    /// <summary>Общее событие: сработала любая интерактивная точка (поднимается вместе со специфичным событием).</summary>
    public event Action<HubInteractable>? InteractableActivated;

    /// <summary>
    /// Событие: игрок нажал Esc/B/Start в прогулке по станции и интегратор хочет открыть паузу.
    /// Если на событие кто-то подписан, <c>Esc</c> не вызывает <see cref="Cancel"/> и не завершает прогулку:
    /// интегратор сам блокирует ввод (<see cref="SetInputBlocked"/>) и показывает панель паузы.
    /// Если подписчиков нет (например, доковый хаб поверх полёта), сохраняется прежнее поведение <c>Esc</c>.
    /// </summary>
    public event Action? PauseRequested;

    /// <summary>
    /// Событие: игрок нажал U в прогулке по станции — интегратор открывает дневник пилота
    /// (<c>DiaryPanel</c>) поверх хаба и возвращает управление после закрытия.
    /// </summary>
    public event Action? DiaryRequested;

    /// <summary>
    /// Событие: игрок нажал <c>J</c> в прогулке по станции — открыть экран «Знаки и ранги».
    /// Интегратор блокирует ввод и показывает панель поверх паузы хаба.
    /// </summary>
    public event Action? RanksRequested;

    private HubPhase _phase = HubPhase.Idle;
    private bool _startedOnce;
    private float _elapsed;
    private float _launchTime;
    private Action? _onBoardShip;
    private Action? _onCancel;

    private ulong _worldSeed;
    private ulong _hostPlanetSeed;
    private string _stationName = FallbackStationName;
    private PlanetType _planetType = PlanetType.Desert;
    private int _crewCount = 1;
    private bool _inputBlocked;
    private GuidePanel? _guidePanel;
    private bool _guideOpen;

    // Путеводитель хаба — та же модалка-переключатель, что и в полёте: H/F1 открывает и закрывает,
    // во время портального закрытия нажатие игнорируется, а GuideModal в стеке ввода ровно один
    // (см. ModalContextModel). Иначе повторные циклы оставляли «съеденный» Esc.
    private readonly ModalContextModel _guideModal = new();

    // Стек слоёв хаба для общей политики HUD: пока путеводитель открыт, он модалка
    // (HudOverlayKind.Guide), и ambient-подсказки уступают ему.
    private readonly OverlayStackModel _overlayStack = new();
    // Диалог NPC — тоже модалка (HudOverlayKind.Dialogue): его выставляет StationHubController,
    // чтобы ambient HUD хаба (шапка/подсказки/карточки) не просвечивал за панелью.
    private bool _dialogueOpen;
    private readonly HoldTracker _exitHold = new();
    private const string GuidePanelScene = "res://src/UI/Guide/GuidePanel.tscn";
    private static readonly InputAction[] GuideNavigateActions =
    {
        InputAction.UiLeft,
        InputAction.UiRight,
        InputAction.UiPageUp,
        InputAction.UiPageDown,
        InputAction.UiTabPrev,
        InputAction.UiTabNext,
        InputAction.UiConfirm,
        InputAction.GuideBackToList,
    };

    // Процедурные данные, детерминированно построенные из мирового сида.
    private PlanetLook _look;
    private PlanetSpot[] _planetSpots = Array.Empty<PlanetSpot>();
    private string[] _boardJokes = new string[BoardJokeCount];
    private string[] _contractRows = Array.Empty<string>();
    private string _planetDesignation = "X-47";
    private string _registryCode = "7K2";

    // Зоны для HUD/события смены комнаты. Y0/Y1 — границы яруса: у legacy-зон они «бесконечные»,
    // у комнат верхней галереи процедурного района — от пола яруса до потолка.
    private readonly record struct RoomZone(
        string Id,
        string Title,
        float X0,
        float X1,
        float Z0,
        float Z1,
        float Y0 = -50.0f,
        float Y1 = 50.0f);

    private static readonly RoomZone[] RoomZones =
    {
        new("concourse", "ЗАЛ ОЖИДАНИЯ", -6.0f, 6.0f, -7.0f, 5.0f),
        new("corridor_west", "КОРИДОР · КАНЦЕЛЯРИЯ", -9.5f, -6.0f, -1.1f, 0.9f),
        new("mission_office", "КАНЦЕЛЯРИЯ КОНТРАКТОВ", -16.0f, -9.5f, -3.4f, 2.8f),
        new("corridor_chapel", "КОРИДОР · ХРАМ", -5.3f, -3.3f, 5.0f, 8.2f),
        new("chapel", "ВСЕЛЕНСКОЕ ПРАВОСЛАВИЕ", -9.5f, 0.9f, 8.2f, 14.8f),
        new("corridor_bar", "КОРИДОР · БУФЕТ", 3.4f, 5.6f, 5.0f, 8.0f),
        new("bar", "БУФЕТ «УСТАЛЫЙ ШТОРМАН»", 2.4f, 10.4f, 8.0f, 13.8f),
        new("corridor_east", "КОРИДОР · ШЛЮЗ 3", 6.0f, 9.0f, -2.1f, -0.1f),
        new("gate_hall", "ШЛЮЗ 3 · ПОСАДКА", 9.0f, 15.2f, -3.6f, 2.6f),
        new("corridor_crew", "КОРИДОР · КУБРИК", 12.0f, 14.0f, 2.6f, 5.6f),
        new("crew_quarters", "КУБРИК ЭКИПАЖА", 11.4f, 18.2f, 5.6f, 11.4f),
    };

    private string _currentRoomId = string.Empty;
    private string _currentRoomTitle = string.Empty;
    private HubInteractable? _currentInteractable;
    private string _currentPrompt = string.Empty;
    private float _promptBlend;

    // Тост-настроение в HUD хаба (результат сохранения в точке/ритуале).
    private const float BannerSeconds = 4.5f;
    private const float BannerFadeSeconds = 0.6f;
    private string _bannerText = string.Empty;
    private float _bannerTimer;
    private long _activitySequence;

    // Визуал точек сохранения: «тихий угол» (крест/свеча) и светский «чёрный ящик» на той же стене.
    private Node3D? _ritualCrossRoot;
    private Node3D? _ritualCandleRoot;
    private Node3D? _blackBoxRoot;
    private Label3D? _ritualCornerLabel;

    /// <summary>Идёт ли прогулка/сцена старта прямо сейчас.</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>Заблокирован ли ввод игрока модальной панелью UI (см. <see cref="SetInputBlocked"/>).</summary>
    public bool IsInputBlocked => _inputBlocked;

    /// <summary>Идёт ли сейчас сцена старта корабля (после посадки в шлюз).</summary>
    public bool IsLaunching => _phase == HubPhase.Launch;

/// <summary>Открыт ли «Путеводитель» внутри хаба (панель H, отдельно от паузы интегратора).</summary>
    public bool IsGuideOpen => _guideOpen;

    /// <summary>
    /// Открыта ли модальная панель диалога NPC. Выставляет <c>StationHubController</c> через
    /// <see cref="SetDialogueOpen"/>; пока флаг включён, ambient HUD хаба уступает панели.
    /// </summary>
    public bool IsDialogueOpen => _dialogueOpen;

    /// <summary>
    /// Счётчик действий игрока в хабе: растёт при движении, взаимодействиях и смене комнаты.
    /// Хост сравнивает значения, чтобы сбрасывать простой и возвращать фоновым карточкам полный вид.
    /// </summary>
    public long ActivitySequence => _activitySequence;

    /// <summary>
    /// Проигрывать ли кат-сцену старта (карточка «БОРТ … · СМЕНА НАЧАЛАСЬ» и подсказка «пропустить»)
    /// после посадки на корабль. По умолчанию <see langword="true"/> — для автономной сцены хаба
    /// и «Пролога»; доковый хаб в полёте выключает её (<see langword="false"/>), потому что посадка
    /// там сразу возвращает игрока в кабину в той же сцене (AGENT.md §3.2).
    /// </summary>
    public bool BoardingCutsceneEnabled { get; private set; } = true;

    /// <summary>Полное время с начала прогулки, секунды (останавливается по завершении/отмене).</summary>
    public float Elapsed => _elapsed;

    /// <summary>Синоним <see cref="Elapsed"/>.</summary>
    public float Time => _elapsed;

    /// <summary>Синоним <see cref="Elapsed"/>.</summary>
    public float ElapsedSeconds => _elapsed;

    /// <summary>Мировой сид текущего запуска.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Название станции (нормализованное, верхний регистр).</summary>
    public string StationName => _stationName;

    /// <summary>Тип планеты, определяющий палитру планеты за окнами и в сцене старта.</summary>
    public PlanetType PlanetType => _planetType;

    /// <summary>Текущий размер экипажа (1–4).</summary>
    public int CrewCount => _crewCount;

    /// <summary>Код борта, детерминированно выведенный из сида (например, «7K2»).</summary>
    public string RegistryCode => _registryCode;

    /// <summary>Обозначение планеты назначения (например, «X-47»).</summary>
    public string PlanetDesignation => _planetDesignation;

    /// <summary>Идентификатор текущей зоны (concourse, mission_office, chapel, bar, crew_quarters, gate_hall или коридор).</summary>
    public string CurrentRoomId => _currentRoomId;

    /// <summary>Название текущей зоны для HUD.</summary>
    public string CurrentRoomTitle => _currentRoomTitle;

    /// <summary>Интерактивная точка в радиусе действия игрока (или <see langword="null"/>).</summary>
    public HubInteractable? CurrentInteractable => _currentInteractable;

    /// <summary>Текущая подсказка взаимодействия с клавишей, например «[E] Терминал контрактов» (пусто, если рядом ничего нет).</summary>
    public string CurrentPrompt => _currentPrompt;

    /// <summary>Текст тоста-настроения в HUD хаба (результат сохранения/ритуала; пусто, если тоста нет).</summary>
    public string BannerText => _bannerText;

    /// <summary>Остаток времени показа тоста-настроения, секунды (0 — тост скрыт).</summary>
    public float BannerRemainingSeconds => _bannerTimer;

    /// <summary>Все интерактивные точки станции (стабильные id, подписи, NPC-каталог).</summary>
    public IReadOnlyList<HubInteractable> Interactables => _interactables;

    /// <summary>Сводка процедурной мега-станции (идентичность, тир, размеры, службы, тайны) или <see langword="null"/>.</summary>
    public StationMegaSummary? MegaStation => _megaStation;

    /// <summary>Задана ли сводка мега-станции для хаба.</summary>
    public bool HasMegaStationProfile => _megaStation is not null;

    /// <summary>Отображаемое название станции: процедурное имя мега-плана или legacy-имя хаба.</summary>
    public string DisplayStationName => _megaStation?.Name ?? _stationName;

    /// <summary>Число палуб мега-станции (0, если сводка ещё не задана).</summary>
    public int MegaDeckCount => _megaStation?.DeckCount ?? 0;

    /// <summary>Число комнат мега-станции (0, если сводка ещё не задана).</summary>
    public int MegaRoomCount => _megaStation?.RoomCount ?? 0;

    /// <summary>Число различных служб мега-станции (0, если сводка ещё не задана).</summary>
    public int MegaServiceCount => _megaStation?.ServiceCount ?? 0;

    /// <summary>Число тайн мега-станции (0, если сводка ещё не задана).</summary>
    public int MegaSecretCount => _megaStation?.SecretCount ?? 0;

    /// <summary>
    /// Задаёт сводку процедурной мега-станции для HUD/карточки хаба и обновляет заголовок станции.
    /// Не меняет 3D-сцену, не переключает сцены и не трогает состояние мира.
    /// </summary>
    /// <param name="summary">Сводка мега-плана или <see langword="null"/> — вернуть legacy-название.</param>
    public void SetMegaStationProfile(StationMegaSummary? summary)
    {
        if (ReferenceEquals(_megaStation, summary))
        {
            return;
        }

        _megaStation = summary;
        if (_hud != null)
        {
            _hud.StationCaption = $"СТАНЦИЯ «{DisplayStationName}»";
            _hud.QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetProcessInput(true);
        EnsureBuilt();
        SetupGuidanceUi();
        EnsureGuidePanel();

        if (!_startedOnce)
        {
            BuildProceduralData();
            ApplyProceduralVisuals();
            HideAllStage();
        }

        if (AutoStartOnReady)
        {
            // Отложенный старт: если родитель вызывает Begin() сразу после AddChild, автостарт не сработает.
            CallDeferred(nameof(StartStandaloneIfIdle));
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        // Режим мыши — зона ответственности autoload'а Controls (контекстный стек).
        DarkSpace.UI.Menus.PlayerProfileStore.Changed -= OnPlayerProfileChanged;
    }

    private void EnsureGuidePanel()
    {
        if (_guidePanel != null || _hudLayer == null)
        {
            return;
        }

        var scene = GD.Load<PackedScene>(GuidePanelScene);
        if (scene is null)
        {
            return;
        }

        _guidePanel = scene.Instantiate<GuidePanel>();
        _guidePanel.Name = "HubGuide";
        _guidePanel.Visible = false;
        _guidePanel.MouseFilter = Control.MouseFilterEnum.Stop;
        _hudLayer.AddChild(_guidePanel);
        _guidePanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private void StartStandaloneIfIdle()
    {
        if (_startedOnce || IsPlaying)
        {
            return;
        }

        Begin(DefaultWorldSeed, DefaultStationName, DefaultPlanetType, DefaultCrewCount);
    }

    /// <summary>Упрощённый запуск без callback-делегатов (удобно для GDScript/сигналов <see cref="FinishedEventHandler"/> и <see cref="CancelledEventHandler"/>).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="stationName">Название станции.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="crewCount">Размер экипажа 1–4.</param>
    public void Begin(ulong worldSeed, string stationName, PlanetType planetType, int crewCount)
    {
        Begin(worldSeed, stationName, planetType, crewCount, null, null, 0);
    }

    /// <summary>
    /// Запускает свободную прогулку по станции с указанными параметрами (повторный вызов перезапускает её с нуля).
    /// </summary>
    /// <param name="worldSeed">Мировой сид: детерминированно задаёт небо, облик планеты, код борта, шутки табло, строки контрактов и меню.</param>
    /// <param name="stationName">Название станции; пустая строка заменяется на <see cref="FallbackStationName"/>.</param>
    /// <param name="planetType">Тип планеты для палитры планеты за окнами и в сцене старта.</param>
    /// <param name="crewCount">Размер экипажа 1–4: спутники с другими окрасами идут следом за игроком.</param>
    /// <param name="onBoardShip">Callback после завершения сцены старта корабля (переход в полёт); также поднимается <see cref="FinishedEventHandler"/>.</param>
    /// <param name="onCancel">Callback отмены (<see cref="Cancel"/> или Esc без модальной панели и без подписчика <see cref="PauseRequested"/>); также поднимается <see cref="CancelledEventHandler"/>.</param>
    /// <param name="systemIndex">Индекс системы станции (для детерминированного спавна редкого фаната-компаньона и его тайника).</param>
    /// <param name="hostPlanetSeed">
    /// Сид планеты-хозяина из реальной модели системы (для вида планеты за окном, совпадающего с полётом).
    /// Если не задан, хаб сам вычисляет его по <paramref name="worldSeed"/> и <paramref name="systemIndex"/>.
    /// </param>
    /// <param name="boardingCutscene">
    /// Проигрывать ли кат-сцену старта корабля (карточка рейса + «пропустить») после посадки:
    /// <see langword="true"/> — автономная сцена/«Пролог»; <see langword="false"/> — доковый хаб
    /// в полёте, где посадка сразу возвращает в кабину в той же сцене без карточки и шторки.
    /// </param>
    public void Begin(
        ulong worldSeed,
        string stationName,
        PlanetType planetType,
        int crewCount = 1,
        Action? onBoardShip = null,
        Action? onCancel = null,
        int systemIndex = 0,
        ulong? hostPlanetSeed = null,
        bool boardingCutscene = true)
    {
        EnsureBuilt();

        DismissPhotoSession();
        _worldSeed = worldSeed;
        _stationName = NormalizeStationName(stationName);
        _planetType = planetType;
        _crewCount = Mathf.Clamp(crewCount, 1, MaxCrewCount);
        _onBoardShip = onBoardShip;
        _onCancel = onCancel;
        BoardingCutsceneEnabled = boardingCutscene;
        _fanSystemIndex = Mathf.Max(0, systemIndex);
        _hostPlanetSeed = hostPlanetSeed ?? ResolveHostPlanetSeed(worldSeed, _fanSystemIndex);
        _elapsed = 0.0f;
        _launchTime = 0.0f;
        _phase = HubPhase.Roam;
        ConfigureSecretCodes(worldSeed);
        _inputBlocked = false;
        ResetEmoteState();
        ClearRemotePlayers();
        _startedOnce = true;
        _livingStation = null;
        try
        {
            // Стартовая/текущая станция всегда получает детерминированный крупный мега-план
            // (Grand/Megastructure); контроллер хаба затем передаёт ту же сводку и открывает карту.
            int megaSystem = Math.Clamp(_fanSystemIndex, 0, MegaStationGenerator.MaxSystemIndexExclusive - 1);
            MegaStationPlan megaPlan = StationMegaIntegration.ResolveStartingPlan(
                worldSeed,
                megaSystem,
                StationMegaIntegration.StartingStationIndex,
                StationMegaIntegration.ConfigFor(PlatformProfile.LowSpec));
            _megaStation = StationMegaIntegration.BuildSummary(megaPlan);
            try
            {
                // Отсеки строятся в той же сцене до первого кадра прогулки: проёмы уже проходимы.
                BuildMegaHubAnnexes(megaPlan);
            }
            catch (Exception annexEx)
            {
                ClearMegaHubAnnexes();
                Log.Warning("StationHub", $"Не удалось построить отсеки мега-палубы: {annexEx.Message}");
            }
        }
        catch (Exception ex)
        {
            _megaStation = null;
            ClearMegaHubAnnexes();
            Log.Warning("StationHub", $"Не удалось построить мега-план станции: {ex.Message}");
        }

        _currentInteractable = null;
        _currentPrompt = string.Empty;
        _promptBlend = 0.0f;
        _bannerText = string.Empty;
        _bannerTimer = 0.0f;
        ResetElevatorSession();
        IsPlaying = true;
        Visible = true;

        BuildProceduralData();
        ApplyProceduralVisuals();
        ApplyPlayerAppearance();
        RebuildCrowd();
        ResetForSpawn("start");

        // Компаньон-питомец (issue #3): отдельный standalone-узел рядом с игроком; логику хаба не меняет.
        if (FindChild("PetCompanion", recursive: false, owned: false) is null)
        {
            AddChild(new DarkSpace.Gameplay.Pets.PetCompanionHost { Name = "PetCompanion" });
        }

        SetupFanCompanion(worldSeed, _fanSystemIndex);

        SetStageVisible(hub: true, launch: false);
        _hudLayer.Visible = true;
        _hud.Mode = HubHudOverlay.HudMode.Roam;
        _hud.AmbientVisible = true;
        _activitySequence = 0L;
        _hud.StationCaption = $"СТАНЦИЯ «{DisplayStationName}»";
        _hud.RoomTitle = _currentRoomTitle;
        _hud.HeaderAlpha = 1.0f;
        _hud.HintText = Controls.StationHint(IsFirstPerson);
        _hud.HintAlpha = 1.0f;
        _hud.PromptText = string.Empty;
        _hud.PromptAlpha = 0.0f;
        _hud.HoldProgress = 0f;
        _hud.HoldLabel = string.Empty;
        _hud.OverlayColor = new Color(0.012f, 0.016f, 0.035f);
        _hud.OverlayAlpha = 1.0f;

        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);
        SetPhysicsProcess(true);
        SetProcessInput(true);
        _exitHold.Reset();
        _guideOpen = false;
        _guidePanel?.Close();
        _guideModal.Reset();
        _overlayStack.Clear();
        _dialogueOpen = false;
        Controls.Reset(InputContext.StationRoam);
        UpdateHud(0.0f);
        Log.Info("StationHub", $"Хаб станции запущен: «{_stationName}», планета {_planetType}, экипаж {_crewCount}, сид 0x{_worldSeed:X16}.");
    }

    /// <summary>
    /// Сообщает хабу, что модальная панель диалога NPC открыта или закрыта. Пока диалог открыт,
    /// его слой (<see cref="HudOverlayKind.Dialogue"/>) лежит в стеке, поэтому по общей политике
    /// <see cref="HudOverlayPolicy"/> фоновая шапка/подсказки/карточки хаба не рисуются, а после
    /// закрытия возвращаются без потери состояния.
    /// </summary>
    /// <param name="open"><see langword="true"/> — диалог открыт; <see langword="false"/> — закрыт.</param>
    public void SetDialogueOpen(bool open)
    {
        if (_dialogueOpen == open)
        {
            return;
        }

        _dialogueOpen = open;
        if (open)
        {
            _overlayStack.Push(HudOverlayKind.Dialogue);
        }
        else
        {
            _overlayStack.Remove(HudOverlayKind.Dialogue);
        }

        _hud?.QueueRedraw();
    }

    /// <summary>
    /// Блокирует ввод игрока на время модальной панели UI (диалог/контракты/рынок): игрок замирает,
    /// промпт и захват мыши снимаются, чтобы панель могла принимать клики и клавиши. Снятие блокировки
    /// возвращает захват мыши.
    /// </summary>
    /// <param name="blocked"><see langword="true"/> — заморозить ввод и отпустить мышь; <see langword="false"/> — вернуть управление.</param>
    public void SetInputBlocked(bool blocked)
    {
        if (_inputBlocked == blocked)
        {
            return;
        }

        _inputBlocked = blocked;
        _jumpQueued = false;
        _exitHold.Reset();
        if (_phase != HubPhase.Roam)
        {
            return;
        }

        if (blocked)
        {
            ResetEmoteState();
        }

        if (blocked && _player != null)
        {
            Vector3 v = _player.Velocity;
            _player.Velocity = new Vector3(0.0f, v.Y, 0.0f);
            _footsteps.Reset();
        }

        // Режим мыши (Visible/Captured) выводится из стека контекстов Controls (StationRoam/StationModal).
    }

    /// <summary>Показывает короткую строку-тост в HUD хаба (результат сохранения, фраза ритуала).</summary>
    /// <param name="text">Текст; пустая строка сразу прячет тост.</param>
    public void ShowBanner(string text)
    {
        _bannerText = text ?? string.Empty;
        _bannerTimer = string.IsNullOrWhiteSpace(_bannerText) ? 0.0f : BannerSeconds;
        if (_hud != null)
        {
            _hud.BannerText = _bannerText;
        }
    }

    /// <summary>
    /// Обновляет подписи и визуал точек сохранения под профиль пилота: с крестиком в «тихом углу»
    /// горят свеча и икона («Тихий груз»), у «Атеиста» там же стоит светский «чёрный ящик».
    /// </summary>
    /// <remarks>
    /// Вызывается после постройки мира и после каждой смены профиля (<c>PlayerProfileStore.Changed</c>),
    /// чтобы подсказка <c>[E] …</c> всегда совпадала с текущим крестиком.
    /// </remarks>
    private void ApplySaveSiteLabels()
    {
        DarkSpace.UI.Menus.PlayerProfileStore.EnsureLoaded();
        bool hasCross = SaveSitePolicy.HasCross(DarkSpace.UI.Menus.PlayerProfileStore.Current.CrossId);
        for (int i = 0; i < _interactables.Count; i++)
        {
            HubInteractable item = _interactables[i];
            if (item.Kind != HubInteractableKind.SavePoint || item.Site == SaveSiteKind.None)
            {
                continue;
            }

            item.Label = SaveSitePolicy.Resolve(item.Site, hasCross).Label;
        }

        if (_ritualCrossRoot is not null)
        {
            _ritualCrossRoot.Visible = hasCross;
        }

        if (_ritualCandleRoot is not null)
        {
            _ritualCandleRoot.Visible = hasCross;
        }

        if (_blackBoxRoot is not null)
        {
            _blackBoxRoot.Visible = !hasCross;
        }

        if (_ritualCornerLabel is not null)
        {
            _ritualCornerLabel.Text = hasCross ? "ТИХИЙ ГРУЗ" : "ЧЁРНЫЙ ЯЩИК";
        }
    }

    /// <summary>Немедленно завершает прогулку и посадку: поднимает <see cref="FinishedEventHandler"/> и вызывает <c>onBoardShip</c>.</summary>
    /// <remarks>В фазе старта корабля пропускает сцену старта; вне активной сессии — безопасный no-op.</remarks>
    public void Skip()
    {
        if (!IsPlaying)
        {
            return;
        }

        CompleteBoard();
    }

    /// <summary>
    /// Немедленно отменяет прогулку: скрывает сцену, отпускает мышь, поднимает <see cref="CancelledEventHandler"/>
    /// и вызывает <c>onCancel</c>. <see cref="FinishedEventHandler"/> и <c>onBoardShip</c> не вызываются.
    /// </summary>
    public void Cancel()
    {
        if (!IsPlaying)
        {
            return;
        }

        DismissPhotoSession();
        Action? callback = _onCancel;
        IsPlaying = false;
        _phase = HubPhase.Idle;
        _elapsed = 0.0f;
        _startedOnce = false;
        _onBoardShip = null;
        _onCancel = null;
        _inputBlocked = false;
        ResetElevatorSession();
        ResetEmoteState();
        ResetHubAudioState();
        ClearRemotePlayers();
        TeardownFanCompanion();
        _currentInteractable = null;
        _currentPrompt = string.Empty;
        _guideOpen = false;
        _guidePanel?.Close();
        _guideModal.Reset();
        _overlayStack.Clear();
        _dialogueOpen = false;
        _exitHold.Reset();
        HideAllStage();
        Visible = false;
        if (Controls.In(InputContext.StationRoam) || Controls.In(InputContext.StationModal) || Controls.In(InputContext.StationLaunch))
        {
            Controls.Reset(InputContext.Menu);
        }

        SetProcess(false);
        SetPhysicsProcess(false);

        EmitSignal(SignalName.Cancelled);
        callback?.Invoke();
    }

    /// <summary>
    /// Запускает сцену старта корабля «Утренняя Звезда» (отход от станции, ~4.5 с) и по её завершении
    /// вызывает <c>onBoardShip</c>. Событие <see cref="BoardingRequested"/> при этом не поднимается.
    /// </summary>
    /// <remarks>
    /// Если <see cref="BoardingCutsceneEnabled"/> = <see langword="false"/> (доковый хаб в полёте),
    /// кат-сцена не показывается: посадка сразу завершает хаб и возвращает в кабину той же сцены.
    /// </remarks>
    public void PlayLaunchSequence()
    {
        if (!IsPlaying || _phase != HubPhase.Roam)
        {
            return;
        }

        if (!BoardingCutsceneEnabled)
        {
            CompleteBoard();
            return;
        }

        DismissPhotoSession();
        _phase = HubPhase.Launch;
        _launchTime = 0.0f;
        _jumpQueued = false;
        ResetEmoteState();
        ResetHubAudioState();
        SetFanOverlayActive(false);
        _currentInteractable = null;
        _currentPrompt = string.Empty;
        _promptBlend = 0.0f;
        _exitHold.Reset();
        if (_player != null)
        {
            _player.Velocity = Vector3.Zero;
        }

        Controls.Reset(InputContext.StationLaunch);
        _guideModal.Reset();
        _overlayStack.Clear();
        _dialogueOpen = false;
        SetStageVisible(hub: false, launch: true);
        _launchCamera.Current = true;
        PrepareLaunchStage();

        _hud.Mode = HubHudOverlay.HudMode.Launch;
        _hud.PromptAlpha = 0.0f;
        _hud.LaunchLine1 = $"БОРТ {_registryCode} · «{ShipDisplayUpper}»";
        _hud.LaunchLine2 = "СМЕНА НАЧАЛАСЬ · ДА ХРАНИТ ВАС АРХИТЕКТОР";
        _hud.LaunchVisibleChars = 0;
        _hud.LaunchCaptionAlpha = 0.0f;
        _hud.HintText = Controls.StationLaunchHint();
        _hud.HintAlpha = 0.0f;
        _hud.OverlayColor = new Color(0.90f, 0.98f, 1.0f);
        _hud.OverlayAlpha = 1.0f;
        Log.Info("StationHub", $"Посадка на корабль: сцена старта борта {_registryCode}.");
    }

    /// <summary>
    /// Прямой запрос посадки на корабль (минуя шлюз): поднимает <see cref="BoardingRequested"/> /
    /// <see cref="InteractableActivated"/> и запускает сцену старта. Вне прогулки — no-op.
    /// </summary>
    public void RequestBoardShip()
    {
        if (!IsPlaying || _phase != HubPhase.Roam)
        {
            return;
        }

        PlayBoardingGateCue();
        HubInteractable? gate = FindInteractableById("boarding_gate");
        if (gate != null)
        {
            RaiseInteractable(gate);
        }
        else
        {
            BoardingRequested?.Invoke();
        }

        // Подписчик мог уже завершить хаб по BoardingRequested (доковый хаб сразу возвращает
        // в кабину): тогда кат-сцену старта не запускаем.
        if (IsPlaying && _phase == HubPhase.Roam)
        {
            PlayLaunchSequence();
        }
    }

    /// <summary>Телепортирует игрока в именованную точку станции (например, «start», «mission», «chapel», «bar», «crew», «gate», «save_altar», «save_terminal», «save_bunk»).</summary>
    /// <param name="spawnId">Идентификатор точки; неизвестный идентификатор игнорируется.</param>
    public void Teleport(string spawnId)
    {
        if (!IsPlaying || _phase != HubPhase.Roam)
        {
            return;
        }

        ResetForSpawn(spawnId);
    }

    /// <summary>Принудительно задаёт рыскание камеры (радианы; 0 — взгляд на север, в сторону окна зала).</summary>
    /// <param name="yawRadians">Угол рыскания камеры.</param>
    public void SetCameraYaw(float yawRadians)
    {
        _cameraRig?.SetYaw(yawRadians);
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!IsPlaying)
        {
            return;
        }

        if (_phase == HubPhase.Launch)
        {
            // Клавиши/геймпад сцены старта обрабатываются действиями в _Process; клик ЛКМ — здесь.
            if (@event is InputEventMouseButton button && button.Pressed && button.ButtonIndex == MouseButton.Left)
            {
                Skip();
                GetViewport()?.SetInputAsHandled();
            }

            return;
        }

        if (_phase != HubPhase.Roam || _inputBlocked || _guideOpen || EmoteWheelOpen)
        {
            return;
        }

        // J — знаки отличия и ранги: панель открывает интегратор (хаб — хост/меню), ввод блокируется.
        if (@event is InputEventKey { Pressed: true, Echo: false } ranksKey && ranksKey.PhysicalKeycode == Key.J
            && Controls.In(InputContext.StationRoam) && RanksRequested != null)
        {
            RanksRequested.Invoke();
            GetViewport()?.SetInputAsHandled();
            return;
        }

        // T — сброс ведения по станции: маркер и подсказка исчезают, игрок снова гуляет сам.
        if (@event is InputEventKey { Pressed: true, Echo: false } navKey && navKey.PhysicalKeycode == Key.T
            && HasNavigationTarget && Controls.In(InputContext.StationRoam) && !_inputBlocked)
        {
            ClearNavigationTarget();
            ShowBanner("ВЕДЕНИЕ ОТКЛЮЧЕНО");
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (Controls.In(InputContext.StationRoam) && Controls.AppFocused && _cameraRig != null)
            {
                var lookSettings = Controls.Settings;
                _cameraRig.ApplyMouseLook(
                    MouseLookMotion.Delta(motion),
                    lookSettings.LookSensitivity,
                    lookSettings.InvertLookY);
                GetViewport()?.SetInputAsHandled();
            }
        }
        else if (@event is InputEventScreenDrag drag)
        {
            // Тач-эквивалент мыши: палец по экрану вращает камеру (клавиша/двойной тап — вид).
            if (Controls.In(InputContext.StationRoam) && _cameraRig != null)
            {
                var lookSettings = Controls.Settings;
                _cameraRig.ApplyTouchLook(drag.Relative, lookSettings.LookSensitivity, lookSettings.InvertLookY);
                GetViewport()?.SetInputAsHandled();
            }
        }
        else if (@event is InputEventScreenTouch touch && touch.Pressed)
        {
            if (Controls.In(InputContext.StationRoam) && _cameraRig != null && _cameraRig.RegisterTap())
            {
                ToggleView();
                GetViewport()?.SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouseButton button && button.Pressed && button.ButtonIndex == MouseButton.Left)
        {
            // Возврат захвата мыши после alt-tab выполняет Controls; здесь гасим клик, чтобы он не ушёл в мир.
            if (Controls.In(InputContext.StationRoam))
            {
                Controls.ApplyPointerMode(force: true);
                GetViewport()?.SetInputAsHandled();
            }
        }
    }

    private void HandleLaunchActions()
    {
        if (!Controls.In(InputContext.StationLaunch))
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiBack)
            || Controls.PressedOnce(InputAction.UiInteract) || Controls.PressedOnce(InputAction.Jump))
        {
            Skip();
        }
    }

    private void HandleGuideActions()
    {
        if (!_guideOpen || _guidePanel is null)
        {
            return;
        }

        bool keyboardBack = Controls.PressedOnce(InputAction.UiBack) && Controls.LastDevice == InputDeviceKind.KeyboardMouse;
        if (Controls.PressedOnce(InputAction.GuideToggle) || Controls.PressedOnce(InputAction.FlightGuide)
            || Controls.PressedOnce(InputAction.UiPause) || Controls.PressedOnce(InputAction.PaletteOpen)
            || keyboardBack)
        {
            // Та же клавиша/крест, что открыла путеводитель, его и закрывает — без повторного открытия.
            CloseHubGuide();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack))
        {
            if (!_guidePanel.HandleAction(InputAction.UiBack))
            {
                CloseHubGuide();
            }

            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            _guidePanel.HandleAction(InputAction.UiDown);
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            _guidePanel.HandleAction(InputAction.UiUp);
            return;
        }

        if (Controls.PressedOnce(InputAction.GuideBackToList))
        {
            _guidePanel.HandleAction(InputAction.GuideBackToList);
            return;
        }

        foreach (InputAction action in GuideNavigateActions)
        {
            if (action is InputAction.UiUp or InputAction.UiDown)
            {
                continue;
            }

            if (Controls.PressedOnce(action))
            {
                _guidePanel.HandleAction(action);
                return;
            }
        }
    }

    private void OpenHubGuide()
    {
        EnsureGuidePanel();
        if (_guideOpen || _guidePanel is null)
        {
            return;
        }

        _guideOpen = true;
        _guidePanel.Open();
        if (_guideModal.Open(panelOpen: false) == ModalContextRequest.Push)
        {
            Controls.Push(InputContext.GuideModal);
        }

        // Путеводитель — верхний слой хаба: поднимаем его над подсказками/тостами HUD-слоя.
        _hudLayer?.MoveChild(_guidePanel, _hudLayer.GetChildCount() - 1);
        Controls.Vibrate(0.15f, 0.1f, 0.08f);
    }

    /// <summary>
    /// Переключает путеводитель хаба по H/F1: открывает закрытую панель, закрывает открытую и
    /// игнорирует нажатие внутри портального перехода закрытия (<see cref="ModalContextModel"/>).
    /// </summary>
    private void ToggleHubGuide()
    {
        switch (_guideModal.Toggle(_elapsed, _guideOpen))
        {
            case ModalContextRequest.Pop:
                CloseHubGuide();
                break;

            case ModalContextRequest.Push:
                OpenHubGuide();
                break;
        }
    }

    private void CloseHubGuide()
    {
        bool wasOpen = _guideOpen;
        _guideOpen = false;
        _guidePanel?.Close();
        // Контекст снимается только если он реально лежит в стеке: застрявший GuideModal
        // «съедал» Esc и не давал открыть паузу после серии закрытий.
        if (_guideModal.Close(_elapsed, wasOpen) == ModalContextRequest.Pop
            && Controls.In(InputContext.GuideModal))
        {
            Controls.Pop(InputContext.GuideModal);
        }
    }

    /// <summary>
    /// Сверяет флаг панели путеводителя хаба с её реальным состоянием и с контекстом ввода:
    /// закрытая панель не оставляет <see cref="InputContext.GuideModal"/> в стеке, а открытая —
    /// не остаётся без него. Безопасно вызывать каждый кадр.
    /// </summary>
    private void SyncHubGuideContext()
    {
        bool panelOpen = _guidePanel?.IsOpen ?? false;
        _guideOpen = panelOpen;
        if (panelOpen)
        {
            _overlayStack.Push(HudOverlayKind.Guide);
        }
        else
        {
            _overlayStack.Remove(HudOverlayKind.Guide);
        }

        switch (_guideModal.Sync(panelOpen))
        {
            case ModalContextRequest.Push:
                Controls.Push(InputContext.GuideModal);
                break;

            case ModalContextRequest.Pop when Controls.In(InputContext.GuideModal):
                Controls.Pop(InputContext.GuideModal);
                break;
        }
    }

    private void HandleRoamActions(double dt)
    {
        if (_inputBlocked || _guideOpen || !Controls.In(InputContext.StationRoam))
        {
            _exitHold.Reset();
            _hud.HoldProgress = 0f;
            return;
        }

        if (EmoteWheelOpen || _emoteWheelGuard > 0f)
        {
            _exitHold.Reset();
            _hud.HoldProgress = 0f;
            _hud.HoldLabel = string.Empty;
            return;
        }

        if (Controls.PressedOnce(InputAction.Diary))
        {
            DiaryRequested?.Invoke();
            return;
        }

        // F10 — фоторежим станции: камера облетает колобка, кадр уходит в общий альбом.
        if (Controls.PressedOnce(InputAction.PhotoMode))
        {
            if (TryOpenPhotoSession())
            {
                return;
            }
        }

        if (Controls.PressedOnce(InputAction.UiInteract))
        {
            if (_currentInteractable != null)
            {
                TryInteract();
            }
            else if (Controls.LastDevice != InputDeviceKind.KeyboardMouse)
            {
                // На геймпаде A вне зоны взаимодействия = прыжок.
                _jumpQueued = true;
            }
        }

        if (Controls.PressedOnce(InputAction.Jump))
        {
            _jumpQueued = true;
        }

        // Z / R3 (и тач-двойной-тап): плавный переход 1-е ↔ 3-е лицо, как на поверхности планеты.
        if (Controls.PressedOnce(InputAction.SurfaceView))
        {
            ToggleView();
        }

        if (Controls.PressedOnce(InputAction.GuideToggle))
        {
            ToggleHubGuide();
            return;
        }

        if (Controls.PressedOnce(InputAction.PaletteOpen))
        {
            OpenHubGuide();
            return;
        }

        if (PauseRequested != null)
        {
            // Интегратор открывает паузу (MainMenu): Esc/B/Start — мгновенно, без удержания и выхода в меню.
            _exitHold.Reset();
            _hud.HoldProgress = 0f;
            _hud.HoldLabel = string.Empty;
            if (Controls.PressedOnce(InputAction.UiPause))
            {
                PauseRequested.Invoke();
            }

            return;
        }

        bool exitPressed = Controls.IsPressed(InputAction.UiPause);
        bool holdRequired = Controls.Settings.HoldToConfirm
            && (Controls.LastDevice != InputDeviceKind.KeyboardMouse || Controls.Settings.HoldToExitKeyboard);
        if (!holdRequired)
        {
            _exitHold.Reset();
            _hud.HoldProgress = 0f;
            _hud.HoldLabel = string.Empty;
            if (Controls.PressedOnce(InputAction.UiPause))
            {
                TriggerHubExit();
            }

            return;
        }

        if (_exitHold.Advance(dt, exitPressed, InputTuning.HoldSeconds))
        {
            TriggerHubExit();
            return;
        }

        _hud.HoldProgress = exitPressed ? (float)_exitHold.Progress01(InputTuning.HoldSeconds) : 0f;
        _hud.HoldLabel = exitPressed ? Controls.HoldExitLabel() : string.Empty;
    }

    private void TriggerHubExit()
    {
        _exitHold.Reset();
        _hud.HoldProgress = 0f;
        if (_onCancel != null)
        {
            Cancel();
        }
        else
        {
            Skip();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!IsPlaying)
        {
            return;
        }

        SyncGuidanceVisibility();
        float dt = Mathf.Clamp((float)delta, 0.0f, MaxFrameDelta);
        _elapsed += dt;

        // HUD занимает весь логический вьюпорт (640×480 при stretch-режиме проекта).
        Viewport? viewport = GetViewport();
        if (viewport != null)
        {
            Vector2 visible = viewport.GetVisibleRect().Size;
            if (visible.X >= 1.0f && visible.Y >= 1.0f && _hud.Size != visible)
            {
                _hud.Size = visible;
            }
        }

        if (_phase == HubPhase.Launch)
        {
            HandleLaunchActions();
            UpdateLaunchCutscene(dt);
            return;
        }

        if (_phase == HubPhase.Roam)
        {
            // Фоторежим станции: кадр/камера заморожены, ввод и отрисовку ведёт слой фоторежима.
            if (PhotoSessionOpen)
            {
                return;
            }

            UpdateEmoteWheelInput(dt);
            SyncHubGuideContext();
            if (_guideOpen)
            {
                HandleGuideActions();
            }

            UpdateHubVisuals(dt);
            UpdateFanCompanion(dt);
            UpdateInteraction(dt);
            HandleRoamActions(dt);
            UpdateHud(dt);
            UpdateGuidance();
            UpdateNavigation(dt);
        }
    }

    private void UpdateHud(float dt)
    {
        if (_phase == HubPhase.Launch || _phase == HubPhase.Done)
        {
            _hud.QueueRedraw();
            return;
        }
        Color dark = new(0.012f, 0.016f, 0.035f);
        float fade = 1.0f - Mathf.Clamp(_elapsed / 0.45f, 0.0f, 1.0f);
        _hud.OverlayColor = dark;
        _hud.OverlayAlpha = fade * fade;

        _hud.Mode = HubHudOverlay.HudMode.Roam;
        _hud.AmbientVisible = IsHubAmbientChromeVisible();
        _hud.StationCaption = $"СТАНЦИЯ «{DisplayStationName}»";
        string elevatorLine = ElevatorHudLine;
        _hud.RoomTitle = elevatorLine.Length > 0 ? elevatorLine : _currentRoomTitle;
        _hud.HeaderAlpha = 1.0f;

        // Ambient HUD (подсказка, промпт, тост) уступает модалке по общей политике:
        // путеводитель хаба — HudOverlayKind.Guide, как и в полёте, чтобы правила не расходились.
        bool ambient = HudOverlayPolicy.AmbientHudVisible(_overlayStack);
        _hud.HintText = Controls.StationHint(IsFirstPerson);
        _hud.HintAlpha = _inputBlocked || !ambient
            ? 0.0f
            : Mathf.Clamp((_elapsed - 0.25f) / 0.4f, 0.0f, 1.0f);

        // Строка ведения по станции: маркер в 3D + цель/расстояние/направление в нижней зоне.
        _hud.NavHintText = HasNavigationTarget ? NavigationHintLine : string.Empty;
        _hud.NavHintAlpha = _inputBlocked || !ambient ? 0.0f : 1.0f;

        // Тост-настроение (результат сохранения) гаснет сам; модальная панель его прячет.
        _bannerTimer = Mathf.Max(0.0f, _bannerTimer - dt);
        _hud.BannerText = _bannerText;
        _hud.BannerAlpha = _inputBlocked || !ambient
            ? 0.0f
            : Mathf.Clamp(_bannerTimer / BannerFadeSeconds, 0.0f, 1.0f);

        bool showPrompt = ambient && !_inputBlocked && _currentInteractable != null;
        _promptBlend = Mathf.MoveToward(_promptBlend, showPrompt ? 1.0f : 0.0f, dt * 9.0f);
        _hud.PromptText = _currentInteractable?.Label ?? string.Empty;
        _hud.PromptKey = Controls.Glyph(InputAction.UiInteract);
        _hud.PromptAlpha = _promptBlend;
        _hud.PulseTime = _elapsed;
        _hud.QueueRedraw();
    }

    /// <summary>
    /// Должен ли фоновый HUD хаба (шапка, подсказка, промпт, тост) уступать экран модалке, паузе,
    /// путеводителю, колесу эмоций, фоторежиму и сцене старта. Одна точка истины для оверлея HUD и
    /// карточек контроллера: так подсказки не перекрывают текст путеводителя и карты станции.
    /// </summary>
    /// <returns><see langword="true"/> — фоновые элементы можно рисовать.</returns>
    internal bool IsHubAmbientChromeVisible()
        => HubHudChromePolicy.AmbientChromeVisible(
            hubRoam: _phase == HubPhase.Roam,
            modalOpen: _inputBlocked || _guideOpen || EmoteWheelOpen || PhotoSessionOpen || _dialogueOpen);

    private void UpdateInteraction(float dt)
    {
        if (_inputBlocked)
        {
            _currentInteractable = null;
            _currentPrompt = string.Empty;
            return;
        }

        AdvanceHubDoorAudio(dt);
        string previousZoneId = _currentRoomId;
        Vector3 playerPos = _player.Position;
        HubInteractable? best = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < _interactables.Count; i++)
        {
            HubInteractable item = _interactables[i];
            float dx = item.Position.X - playerPos.X;
            float dz = item.Position.Z - playerPos.Z;
            float dist = Mathf.Sqrt((dx * dx) + (dz * dz));
            // Точки на верхнем ярусе района недоступны снизу: сравниваем и высоту.
            float dy = Mathf.Abs(item.Position.Y - playerPos.Y);
            if (dist > item.Radius || dy > 1.8f || playerPos.Y < -1.0f)
            {
                continue;
            }

            if (dist < bestScore)
            {
                bestScore = dist;
                best = item;
            }
        }

        // Редкий фанат: динамическая точка взаимодействия (в тайнике или рядом с завербованным).
        if (TryGetFanInteractable(out HubInteractable? fanItem))
        {
            float fdx = fanItem.Position.X - playerPos.X;
            float fdz = fanItem.Position.Z - playerPos.Z;
            float fanDist = Mathf.Sqrt((fdx * fdx) + (fdz * fdz));
            if (fanDist <= fanItem.Radius && fanDist < bestScore && playerPos.Y <= 1.4f && playerPos.Y >= -1.0f)
            {
                best = fanItem;
            }
        }

        // Панель лифта движется вместе с кабиной: её позиция не статична, поэтому фокус
        // считается по кабине, а не по списку точек с фиксированными координатами.
        if (TryGetElevatorPanelFocus(out HubInteractable? elevatorPanel, out float elevatorDistance)
            && elevatorDistance < bestScore)
        {
            best = elevatorPanel;
        }

        _currentInteractable = best;
        _currentPrompt = best != null ? Controls.Prompt(InputAction.UiInteract) + " " + best.Label : string.Empty;

        // Зона/комната для HUD и события смены комнаты.
        string zoneId = string.Empty;
        string zoneTitle = string.Empty;
        for (int i = 0; i < RoomZones.Length; i++)
        {
            RoomZone zone = RoomZones[i];
            if (playerPos.X >= zone.X0 && playerPos.X <= zone.X1 && playerPos.Z >= zone.Z0 && playerPos.Z <= zone.Z1)
            {
                zoneId = zone.Id;
                zoneTitle = zone.Title;
                break;
            }
        }

        // Процедурные отсеки мега-палубы: своя зона/заголовок для HUD и события смены комнаты.
        if (zoneId.Length == 0 && TryResolveMegaHubZone(playerPos, out string megaZoneId, out string megaZoneTitle))
        {
            zoneId = megaZoneId;
            zoneTitle = megaZoneTitle;
        }

        if (zoneId.Length > 0 && zoneId != _currentRoomId)
        {
            _currentRoomId = zoneId;
            _currentRoomTitle = zoneTitle;
            _activitySequence++;
            PlayRoomTransitionCue(previousZoneId, zoneId);
            EmitSignal(SignalName.RoomChanged, zoneId);
        }
    }

    private void TryInteract()
    {
        if (_phase != HubPhase.Roam || _inputBlocked)
        {
            return;
        }

        HubInteractable? target = _currentInteractable;
        if (target == null)
        {
            return;
        }

        if (target.Kind == HubInteractableKind.BoardingGate)
        {
            RequestBoardShip();
            return;
        }

        RaiseInteractable(target);
    }

    private void RaiseInteractable(HubInteractable item)
    {
        // Любое взаимодействие — активность игрока: фоновые карточки хаба возвращаются в полный вид.
        _activitySequence++;
        InteractableActivated?.Invoke(item);
        EmitSignal(SignalName.Interacted, item.Id);
        switch (item.Kind)
        {
            case HubInteractableKind.MissionTerminal:
                MissionTerminalActivated?.Invoke();
                break;
            case HubInteractableKind.RefuelKiosk:
                RefuelKioskActivated?.Invoke();
                break;
            case HubInteractableKind.Npc:
                NpcInteracted?.Invoke(item.NpcId, item.DisplayName);
                break;
            case HubInteractableKind.FanCompanion:
                InteractWithFan();
                break;
            case HubInteractableKind.Jukebox:
                JukeboxActivated?.Invoke();
                break;
            case HubInteractableKind.DrawingBoard:
                DrawingBoardActivated?.Invoke();
                break;
            case HubInteractableKind.ShipyardTerminal:
                ShipyardTerminalActivated?.Invoke();
                break;
            case HubInteractableKind.SavePoint:
                SavePointActivated?.Invoke(item);
                break;
            case HubInteractableKind.MediaTerminal:
                MediaTerminalActivated?.Invoke();
                break;
            case HubInteractableKind.BoardingGate:
                BoardingRequested?.Invoke();
                break;
            case HubInteractableKind.MegaTerminal:
                OnMegaTerminalActivated(item);
                break;
            case HubInteractableKind.HubTerminal:
                // Действие терминала обрабатывает UI-контроллер по item.TerminalAction
                // в ответ на InteractableActivated; здесь ничего дополнительно не делаем.
                break;
            case HubInteractableKind.ElevatorPanel:
                OpenElevatorPanel();
                break;
            case HubInteractableKind.ElevatorCall:
                HandleElevatorCall(item.Id);
                break;
            case HubInteractableKind.LiftCall:
                OnLiftCallActivated(item);
                break;
        }
    }

    private HubInteractable? FindInteractableById(string id)
    {
        for (int i = 0; i < _interactables.Count; i++)
        {
            if (_interactables[i].Id == id)
            {
                return _interactables[i];
            }
        }

        return null;
    }

    private void CompleteBoard()
    {
        if (!IsPlaying)
        {
            return;
        }

        DismissPhotoSession();
        IsPlaying = false;
        _phase = HubPhase.Done;
        _elapsed = 0.0f;
        _startedOnce = false;
        _inputBlocked = false;
        ResetElevatorSession();
        _jumpQueued = false;
        _exitHold.Reset();
        ClearRemotePlayers();
        // Завершение: 3D-сцена скрыта, но HUD остаётся с непрозрачным тёмным кадром (как в интро),
        // пока интегратор не сменит сцену по колбэку onBoardShip.
        SetStageVisible(hub: false, launch: false);
        if (_hudLayer != null)
        {
            _hudLayer.Visible = true;
        }

        if (_hud != null)
        {
            _hud.Mode = HubHudOverlay.HudMode.None;
            _hud.OverlayColor = new Color(0.012f, 0.016f, 0.035f);
            _hud.OverlayAlpha = 1.0f;
            _hud.QueueRedraw();
        }

        SetProcess(false);
        SetPhysicsProcess(false);

        Action? callback = _onBoardShip;
        _onBoardShip = null;
        _onCancel = null;
        Log.Info("StationHub", $"Посадка завершена (борт {_registryCode}); возврат в кабину в той же сцене.");

        EmitSignal(SignalName.Finished);
        callback?.Invoke();
    }

    private static string NormalizeStationName(string? raw)
    {
        string value = (raw ?? string.Empty).Trim().Trim('«', '»', '"', '\'');
        if (value.Length == 0)
        {
            value = FallbackStationName;
        }

        value = value.ToUpperInvariant();
        return value.Length > 22 ? value[..22] : value;
    }

    private static string BoardPlanetName(PlanetType type) => type switch
    {
        PlanetType.Rocky => "КАМЕНИСТАЯ",
        PlanetType.GasGiant => "ГАЗ. ГИГАНТ",
        PlanetType.Ice => "ЛЕДЯНАЯ",
        PlanetType.Oceanic => "ОКЕАНИЧЕСКАЯ",
        PlanetType.Volcanic => "ВУЛКАНИЧЕСКАЯ",
        PlanetType.Toxic => "ТОКСИЧНАЯ",
        PlanetType.Radioactive => "РАДИОАКТИВНАЯ",
        PlanetType.Desert => "ПУСТЫННАЯ",
        PlanetType.Jungle => "ДЖУНГЛИ",
        PlanetType.Exotic => "ЭКЗОТИЧЕСКАЯ",
        _ => "НЕИЗВЕСТНАЯ",
    };

    private static readonly string[] BoardJokes =
    {
        "КАЛИБРОВКА ДУШИ: 10:00",
        "БЭКАП ДУШИ ПО ЗАПРОСУ",
        "ИСПОВЕДЬ: УДАЛИ ЛОГ САМ",
        "МАНУАЛЫ ЧИТАТЬ НЕ ОБЯЗАТЕЛЬНО",
        "ДЕСЯТИНА — ДЕЛО ДОБРОВОЛЬНОЕ",
        "ПРИЧАСТИЕ ДАННЫМИ: КРУГЛОСУТОЧНО",
        "ТИКЕТ В ОТПУСК НЕ РАССМОТРЕН",
        "ГАРАНТИЯ НА ДУШУ: 2000 ЛЕТ",
        "НЕ ЗАБУДЬТЕ ЗАКРЫТЬ ЛЮК",
    };

    private static readonly string[] ContractCommodities =
    {
        "РУДА", "ЛЁД", "ТОПЛИВО", "ПРОДУКТЫ", "МЕДИЦИНА", "МЕХАНИЗМЫ", "РЕЛИКВИИ", "СПИРТ",
    };

    private readonly record struct PlanetSpot(Vector3 Direction, float Cosine, int Kind);

    private readonly record struct PlanetLook(
        Color Deep,
        Color Land,
        Color High,
        Color Atmosphere,
        bool GasBands,
        bool HasRing,
        float Emissive,
        Color EmissiveColor,
        float BandFreq,
        float BandPhase);

    /// <summary>Детерминированно строит процедурные данные станции из мирового сида (без <see cref="System.Random"/>).</summary>
    private void BuildProceduralData()
    {
        var rng = new DeterministicRandom(_worldSeed ^ SeedSalt);
        PlanetVisuals.Palette palette = PlanetVisuals.For(_planetType);

        bool hasRing = _planetType == PlanetType.GasGiant || rng.NextBool(0.30);
        _look = new PlanetLook(
            palette.Deep,
            palette.Land,
            palette.High,
            palette.Atmosphere,
            palette.GasBands,
            hasRing,
            palette.Emissive,
            palette.EmissiveColor,
            rng.NextFloat(6.5f, 10.0f),
            rng.NextFloat(0f, Mathf.Tau));

        // Пятна на 3D-планете: направления на единичной сфере + угловой радиус.
        int spotCount = _look.GasBands ? 5 : 18;
        var spots = new PlanetSpot[spotCount];
        for (int i = 0; i < spotCount; i++)
        {
            float z = rng.NextFloat(-0.85f, 0.95f);
            float angle = rng.NextFloat(0f, Mathf.Tau);
            float r = Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - (z * z)));
            Vector3 dir = new Vector3(Mathf.Cos(angle) * r, z, Mathf.Sin(angle) * r).Normalized();
            float angular = _look.GasBands ? rng.NextFloat(0.14f, 0.26f) : rng.NextFloat(0.16f, 0.42f);
            int kind = rng.NextInt(0, 3);
            if (kind == 2 && _look.Emissive <= 0f)
            {
                kind = 1;
            }

            if (_look.GasBands && kind == 1)
            {
                kind = 0;
            }

            spots[i] = new PlanetSpot(dir, Mathf.Cos(angular), kind);
        }

        _planetSpots = spots;

        const string registryLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string planetLetters = "XKVRTNM";
        _registryCode = $"{registryLetters[rng.NextInt(0, registryLetters.Length)]}{rng.NextInt(1, 10)}{registryLetters[rng.NextInt(0, registryLetters.Length)]}";
        _planetDesignation = $"{planetLetters[rng.NextInt(0, planetLetters.Length)]}-{rng.NextInt(10, 100)}";

        // Набор шуток на табло: выбираем без повторов, чтобы не зависеть от частоты кадров.
        int[] order = new int[BoardJokes.Length];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }

        for (int i = 0; i < BoardJokeCount; i++)
        {
            _boardJokes[i] = BoardJokes[order[i % order.Length]];
        }

        // Доска контрактов: три типа в перестановке от сида + товар/награды (только для текста CRT-экрана).
        string[] types = { "ДОСТАВКА", "РАЗВЕДКА", "СНАБЖЕНИЕ" };
        for (int i = types.Length - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (types[i], types[j]) = (types[j], types[i]);
        }

        var rows = new string[3];
        for (int i = 0; i < 3; i++)
        {
            string type = types[i];
            string commodity = ContractCommodities[rng.NextInt(0, ContractCommodities.Length)];
            int reward = type switch
            {
                "ДОСТАВКА" => rng.NextInt(500, 801),
                "РАЗВЕДКА" => rng.NextInt(400, 651),
                _ => rng.NextInt(650, 951),
            };
            string target = type == "РАЗВЕДКА" ? _planetDesignation : $"{_planetDesignation}";
            rows[i] = type == "РАЗВЕДКА"
                ? $"{i + 1} {type} {target}   {reward} кр."
                : $"{i + 1} {type} {commodity}→{target}  {reward} кр.";
        }

        _contractRows = rows;
    }
}
