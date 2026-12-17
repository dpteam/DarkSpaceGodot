using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Onboarding;

/// <summary>Крупный этап игры, для которого советуется следующий шаг.</summary>
public enum OnboardingStage
{
    /// <summary>Главное меню (новая игра / продолжить).</summary>
    MainMenu = 0,

    /// <summary>Свободный хаб станции: клерк, контракт, рынок, топливо, верфь, шлюз.</summary>
    StationHub = 1,

    /// <summary>Полёт, док, посадка/взлёт, интерьер корабля.</summary>
    Flight = 2,

    /// <summary>Прогулка по поверхности планеты (вылазка).</summary>
    Surface = 3,
}

/// <summary>Куда указывает следующий шаг (для маркера/подсветки на стороне представления).</summary>
public enum StepTargetKind
{
    /// <summary>Без пространственной цели.</summary>
    None = 0,

    /// <summary>Станция в системе.</summary>
    Station = 1,

    /// <summary>Тело системы (индекс в <see cref="OnboardingStep.TargetBodyIndex"/>).</summary>
    Body = 2,

    /// <summary>Интерактивная точка хаба (id в <see cref="OnboardingStep.TargetId"/>).</summary>
    HubInteractable = 3,
}

/// <summary>Стабильные идентификаторы шагов онбординга (используются в JSON и тестах).</summary>
public static class OnboardingStepIds
{
    /// <summary>Меню: продолжить сохранение.</summary>
    public const string MenuContinue = "menu.continue";

    /// <summary>Меню: начать новую игру.</summary>
    public const string MenuNewGame = "menu.new_game";

    /// <summary>Станция: заправиться.</summary>
    public const string StationRefuel = "station.refuel";

    /// <summary>Станция: идти к шлюзу и сесть на корабль.</summary>
    public const string StationGoToShip = "station.go_to_ship";

    /// <summary>Станция: взять контракт на доске/терминале.</summary>
    public const string StationTakeContract = "station.take_contract";

    /// <summary>Станция: доска пуста — поговорить с клерком.</summary>
    public const string StationTalkToClerk = "station.talk_to_clerk";

    /// <summary>Станция: продать груз на рынке.</summary>
    public const string StationSellCargo = "station.sell_cargo";

    /// <summary>Станция: заглянуть на верфь.</summary>
    public const string StationShipyard = "station.shipyard";

    /// <summary>Полёт: корабль разрушен — пауза/итоги.</summary>
    public const string FlightDestroyed = "flight.destroyed";

    /// <summary>Полёт: идёт снижение (можно отменить).</summary>
    public const string FlightLandingDescent = "flight.landing_descent";

    /// <summary>Полёт: идёт снижение, отмена уже недоступна.</summary>
    public const string FlightLandingLocked = "flight.landing_locked";

    /// <summary>Полёт: идёт взлёт.</summary>
    public const string FlightLandingTakeoff = "flight.landing_takeoff";

    /// <summary>Полёт: корабль на поверхности — выйти или взлететь.</summary>
    public const string FlightLanded = "flight.landed";

    /// <summary>Полёт: корабль в доке, выйти на станцию.</summary>
    public const string FlightDocked = "flight.docked";

    /// <summary>Полёт: корабль в доке, контракт готов к сдаче.</summary>
    public const string FlightReportDocked = "flight.report_docked";

    /// <summary>Полёт: «Каскадёр» заряжается.</summary>
    public const string FlightCascadeCharging = "flight.cascade_charging";

    /// <summary>Полёт: «Каскадёр» в транзите.</summary>
    public const string FlightCascadeTransit = "flight.cascade_transit";

    /// <summary>Полёт: автопилот ведёт к цели.</summary>
    public const string FlightAutoNav = "flight.autonav";

    /// <summary>Полёт: цель не выбрана.</summary>
    public const string FlightSelectTarget = "flight.select_target";

    /// <summary>Полёт: станция рядом — стыковаться.</summary>
    public const string FlightDock = "flight.dock";

    /// <summary>Полёт: станция в зоне авто-доводки.</summary>
    public const string FlightDockAssist = "flight.dock_assist";

    /// <summary>Полёт: лететь к станции.</summary>
    public const string FlightApproachStation = "flight.approach_station";

    /// <summary>Полёт: сдать готовый контракт на станции.</summary>
    public const string FlightReportMission = "flight.report_mission";

    /// <summary>Полёт: цель — газовый гигант, нужна другая цель.</summary>
    public const string FlightGasGiant = "flight.gas_giant";

    /// <summary>Полёт: планета в коридоре посадки — садиться.</summary>
    public const string FlightLand = "flight.land";

    /// <summary>Полёт: мало топлива для посадки и взлёта.</summary>
    public const string FlightRefuelForLanding = "flight.refuel_for_landing";

    /// <summary>Полёт: лететь к планете.</summary>
    public const string FlightApproachPlanet = "flight.approach_planet";

    /// <summary>Поверхность: опасная среда — возвращаться к кораблю.</summary>
    public const string SurfaceHazard = "surface.hazard";

    /// <summary>Поверхность: игрок у корабля — сесть в корабль.</summary>
    public const string SurfaceAtShip = "surface.at_ship";

    /// <summary>Поверхность: все находки собраны — вернуться к кораблю.</summary>
    public const string SurfaceAllFound = "surface.all_found";

    /// <summary>Поверхность: исследовать участок и собрать находки.</summary>
    public const string SurfaceExplore = "surface.explore";
}

/// <summary>
/// Снимок ситуации игрока для выбора следующего шага. Заполняется представлением из снимка мира,
/// состояния хаба/поверхности и профиля; ядро не знает о движке и сценах.
/// </summary>
public sealed record OnboardingSituation
{
    /// <summary>Текущий крупный этап.</summary>
    public OnboardingStage Stage { get; init; } = OnboardingStage.MainMenu;

    /// <summary>Устройство ввода для глифов подсказок.</summary>
    public InputDeviceKind Device { get; init; } = InputDeviceKind.KeyboardMouse;

    /// <summary>Использовать ASCII-глифы для PlayStation.</summary>
    public bool AsciiOnly { get; init; }

    // --- Главное меню ---

    /// <summary>Есть ли сохранение для пункта «Продолжить».</summary>
    public bool HasSave { get; init; }

    // --- Станция ---

    /// <summary>У игрока уже есть активный контракт.</summary>
    public bool HasActiveMission { get; init; }

    /// <summary>Контракт уже выбран в предрейсовом хабе.</summary>
    public bool HasPendingOffer { get; init; }

    /// <summary>На доске есть предложения контрактов.</summary>
    public bool HasOffers { get; init; } = true;

    /// <summary>Топлива мало — стоит заправиться до вылета.</summary>
    public bool LowFuel { get; init; }

    /// <summary>В трюме есть товар на продажу.</summary>
    public bool HasCargoToSell { get; init; }

    /// <summary>На верфи есть доступное предложение (корабль/улучшение).</summary>
    public bool ShipyardAvailable { get; init; }

    /// <summary>Id интерактивной точки, рядом с которой сейчас игрок (или пусто).</summary>
    public string CurrentInteractableId { get; init; } = string.Empty;

    // --- Полёт / док / посадка ---

    /// <summary>Корабль разрушен.</summary>
    public bool Destroyed { get; init; }

    /// <summary>Корабль пристыкован к станции.</summary>
    public bool DockedStation { get; init; }

    /// <summary>Название станции для текстов.</summary>
    public string StationName { get; init; } = string.Empty;

    /// <summary>В системе есть станция.</summary>
    public bool HasStation { get; init; }

    /// <summary>Дистанция до станции, а.е.</summary>
    public double StationDistanceAu { get; init; }

    /// <summary>Радиус зоны захвата/стыковки, а.е.</summary>
    public double StationCaptureRadiusAu { get; init; } = 0.05;

    /// <summary>Радиус расширенной авто-доводки, а.е. (0 — недоступна).</summary>
    public double StationDockAssistRadiusAu { get; init; }

    /// <summary>Доступна ли автонавигация (ClassicElite).</summary>
    public bool CanAutoNav { get; init; } = true;

    /// <summary>Доступен ли суперкруиз (ClassicElite).</summary>
    public bool CanSupercruise { get; init; } = true;

    /// <summary>Автонавигация активна.</summary>
    public bool AutoNavActive { get; init; }

    /// <summary>Включён суперкруиз.</summary>
    public bool Supercruise { get; init; }

    /// <summary>Фаза «Каскадёра».</summary>
    public CascadeDrivePhase CascadePhase { get; init; }

    /// <summary>Цель выбрана.</summary>
    public bool HasTarget { get; init; }

    /// <summary>Выбранная цель — станция.</summary>
    public bool TargetIsStation { get; init; }

    /// <summary>Индекс выбранного тела системы (<c>-1</c> для станции/отсутствия цели).</summary>
    public int TargetBodyIndex { get; init; } = -1;

    /// <summary>Имя выбранной цели.</summary>
    public string TargetName { get; init; } = string.Empty;

    /// <summary>Тип выбранной планеты.</summary>
    public PlanetType TargetPlanetType { get; init; } = PlanetType.Rocky;

    /// <summary>Дистанция до выбранной цели, а.е.</summary>
    public double TargetDistanceAu { get; init; }

    /// <summary>Радиус коридора посадки выбранной планеты, а.е.</summary>
    public double TargetApproachRadiusAu { get; init; }

    /// <summary>Хватает ли топлива на посадку и взлёт.</summary>
    public bool LandingFuelEnough { get; init; } = true;

    /// <summary>Контракт готов к сдаче — вести к станции.</summary>
    public bool MissionReadyToReport { get; init; }

    /// <summary>Фаза посадки/взлёта.</summary>
    public LandingPhase LandingPhase { get; init; }

    /// <summary>Можно ли ещё отменить заход на посадку.</summary>
    public bool LandingCancellable { get; init; } = true;

    /// <summary>Индекс тела посадки (<c>-1</c>, если не на поверхности).</summary>
    public int LandingBodyIndex { get; init; } = -1;

    // --- Поверхность ---

    /// <summary>Сколько находок уже собрано.</summary>
    public int SurfaceCollected { get; init; }

    /// <summary>Сколько всего находок на участке.</summary>
    public int SurfaceTotal { get; init; }

    /// <summary>Игрок рядом с кораблём/люком.</summary>
    public bool SurfaceNearShip { get; init; }

    /// <summary>Среда представляет немедленную опасность.</summary>
    public bool SurfaceHazardUrgent { get; init; }
}

/// <summary>Готовая рекомендация «что делать дальше» для карточки онбординга.</summary>
public sealed record OnboardingStep
{
    /// <summary>Стабильный id шага (<see cref="OnboardingStepIds"/>).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Короткий заголовок шага.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Короткая подсказка действия с глифами под устройство.</summary>
    public string ActionHint { get; init; } = string.Empty;

    /// <summary>Пояснение «зачем/почему» простым языком.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>Приоритет: больше — важнее.</summary>
    public int Priority { get; init; }

    /// <summary>Тип цели для маркера/подсветки.</summary>
    public StepTargetKind TargetKind { get; init; }

    /// <summary>Id интерактивной точки хаба (для <see cref="StepTargetKind.HubInteractable"/>).</summary>
    public string TargetId { get; init; } = string.Empty;

    /// <summary>Индекс тела системы (для <see cref="StepTargetKind.Body"/>).</summary>
    public int TargetBodyIndex { get; init; } = -1;

    /// <summary>Id статьи путеводителя или пустая строка.</summary>
    public string GuideArticleId { get; init; } = string.Empty;
}

/// <summary>
/// Чистый советник следующего шага: по ситуации игрока выбирает одно понятное действие
/// для меню, станции, полёта/дока/посадки и поверхности. Детерминирован.
/// </summary>
public static class NextStepAdvisor
{
    /// <summary>Подбирает следующий шаг под ситуацию.</summary>
    /// <param name="situation">Ситуация игрока.</param>
    /// <returns>Шаг или <see langword="null"/>, если подсказывать нечего.</returns>
    public static OnboardingStep? Advise(OnboardingSituation situation)
    {
        ArgumentNullException.ThrowIfNull(situation);
        InputDeviceKind device = situation.Device;
        bool ascii = situation.AsciiOnly;
        return situation.Stage switch
        {
            OnboardingStage.MainMenu => AdviseMainMenu(situation, device, ascii),
            OnboardingStage.StationHub => AdviseStation(situation, device, ascii),
            OnboardingStage.Surface => AdviseSurface(situation, device, ascii),
            OnboardingStage.Flight => AdviseFlight(situation, device, ascii),
            _ => null,
        };
    }

    private static OnboardingStep AdviseMainMenu(OnboardingSituation situation, InputDeviceKind device, bool ascii)
    {
        if (situation.HasSave)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.MenuContinue,
                Title = "Продолжить сохранённый рейс",
                ActionHint = F("{confirm} — Продолжить", device, ascii),
                Detail = "Сохранение уже есть: вы вернётесь на станцию с прежним прогрессом.",
                Priority = 100,
                GuideArticleId = "seven-priorities",
            };
        }

        return new OnboardingStep
        {
            Id = OnboardingStepIds.MenuNewGame,
            Title = "Начать новый рейс",
            ActionHint = F("{confirm} — Новая игра", device, ascii),
            Detail = "Сначала вы окажетесь на станции: возьмите контракт и садитесь на корабль.",
            Priority = 100,
            GuideArticleId = "seven-priorities",
        };
    }

    private static OnboardingStep AdviseStation(OnboardingSituation situation, InputDeviceKind device, bool ascii)
    {
        if (situation.LowFuel)
        {
            bool atKiosk = IsNearTarget(situation, "refuel_kiosk");
            return new OnboardingStep
            {
                Id = OnboardingStepIds.StationRefuel,
                Title = atKiosk ? "Заправьтесь" : "Топлива мало — заправьтесь",
                ActionHint = atKiosk
                    ? F("{interact} — терминал заправки", device, ascii)
                    : F("кубрик → {interact} — терминал заправки", device, ascii),
                Detail = "Топливо нужно, чтобы сесть на планету и взлететь обратно.",
                Priority = 95,
                TargetKind = StepTargetKind.HubInteractable,
                TargetId = "refuel_kiosk",
                GuideArticleId = "market-cargo-refuel",
            };
        }

        if (situation.HasActiveMission || situation.HasPendingOffer)
        {
            bool atGate = IsNearTarget(situation, "boarding_gate");
            return new OnboardingStep
            {
                Id = OnboardingStepIds.StationGoToShip,
                Title = atGate
                    ? "Сядьте на корабль"
                    : "Идите к шлюзу «Шлюз 3» и садитесь на корабль",
                ActionHint = atGate
                    ? F("{interact} — сесть на корабль", device, ascii)
                    : F("шлюз 3 → {interact} — сесть на корабль", device, ascii),
                Detail = "Контракт уже у вас. Корабль «Утренняя Звезда» ждёт в шлюзе.",
                Priority = 90,
                TargetKind = StepTargetKind.HubInteractable,
                TargetId = "boarding_gate",
                GuideArticleId = "station-free-roam",
            };
        }

        if (situation.HasOffers)
        {
            bool atTerminal = IsNearTarget(situation, "mission_terminal");
            return new OnboardingStep
            {
                Id = OnboardingStepIds.StationTakeContract,
                Title = atTerminal ? "Откройте доску контрактов" : "Возьмите контракт на доске",
                ActionHint = atTerminal
                    ? F("{interact} — открыть доску контрактов", device, ascii)
                    : F("канцелярия → {interact} — открыть доску контрактов", device, ascii),
                Detail = "За выполненный контракт платят кредиты. Цель и срок указаны на доске.",
                Priority = 90,
                TargetKind = StepTargetKind.HubInteractable,
                TargetId = "mission_terminal",
                GuideArticleId = "mission-board-l",
            };
        }

        if (situation.HasCargoToSell)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.StationSellCargo,
                Title = "Продайте груз на рынке",
                ActionHint = F("док → {market} — открыть рынок", device, ascii),
                Detail = F("В доке откройте рынок и продайте товар: {sell} — продать.", device, ascii),
                Priority = 60,
                GuideArticleId = "market-cargo-refuel",
            };
        }

        if (situation.ShipyardAvailable)
        {
            bool atShipyard = IsNearTarget(situation, "shipyard_terminal");
            return new OnboardingStep
            {
                Id = OnboardingStepIds.StationShipyard,
                Title = atShipyard ? "Откройте верфь" : "Загляните на верфь",
                ActionHint = atShipyard
                    ? F("{interact} — открыть верфь", device, ascii)
                    : F("кубрик → {interact} — терминал верфи", device, ascii),
                Detail = "На верфи можно сменить корабль или купить улучшение.",
                Priority = 55,
                TargetKind = atShipyard ? StepTargetKind.HubInteractable : StepTargetKind.None,
                TargetId = atShipyard ? "shipyard_terminal" : string.Empty,
            };
        }

        bool atClerk = IsNearTarget(situation, "npc:clerk");
        return new OnboardingStep
        {
            Id = OnboardingStepIds.StationTalkToClerk,
            Title = atClerk ? "Поговорите с клерком" : "Доска пуста — поговорите с клерком",
            ActionHint = atClerk
                ? F("{interact} — беседовать", device, ascii)
                : F("канцелярия → {interact} — беседовать с клерком", device, ascii),
            Detail = "Клерк подскажет, где взять работу, если на доске пока ничего нет.",
            Priority = 85,
            TargetKind = StepTargetKind.HubInteractable,
            TargetId = "npc:clerk",
            GuideArticleId = "station-free-roam",
        };
    }

    private static bool IsNearTarget(OnboardingSituation situation, string targetId) =>
        targetId.Length > 0
        && !string.IsNullOrWhiteSpace(situation.CurrentInteractableId)
        && string.Equals(situation.CurrentInteractableId.Trim(), targetId, StringComparison.Ordinal);

    private static OnboardingStep? AdviseFlight(OnboardingSituation situation, InputDeviceKind device, bool ascii)
    {
        if (situation.Destroyed)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightDestroyed,
                Title = "Корабль разрушен",
                ActionHint = F("{pause} — пауза", device, ascii),
                Detail = "Смена окончена. Откройте паузу, чтобы начать новый рейс или выйти в меню.",
                Priority = 1000,
            };
        }

        if (situation.LandingPhase == LandingPhase.Descent)
        {
            if (situation.LandingCancellable)
            {
                return new OnboardingStep
                {
                    Id = OnboardingStepIds.FlightLandingDescent,
                    Title = "Идёт посадка — заход ещё можно отменить",
                    ActionHint = F("{land} — отменить заход", device, ascii),
                    Detail = "Передумали садиться? Нажмите до входа в атмосферу — топливо вернётся.",
                    Priority = 300,
                    TargetKind = situation.LandingBodyIndex >= 0 ? StepTargetKind.Body : StepTargetKind.None,
                    TargetBodyIndex = situation.LandingBodyIndex,
                };
            }

            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightLandingLocked,
                Title = "Корабль входит в атмосферу",
                ActionHint = "Подождите — отмена уже недоступна",
                Detail = "Автопосадка сама доведёт корабль до площадки.",
                Priority = 300,
                TargetKind = situation.LandingBodyIndex >= 0 ? StepTargetKind.Body : StepTargetKind.None,
                TargetBodyIndex = situation.LandingBodyIndex,
            };
        }

        if (situation.LandingPhase == LandingPhase.Takeoff)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightLandingTakeoff,
                Title = "Корабль взлетает",
                ActionHint = "Подождите — управление вернётся на орбите",
                Detail = "Взлёт занимает пару секунд.",
                Priority = 300,
                TargetKind = situation.LandingBodyIndex >= 0 ? StepTargetKind.Body : StepTargetKind.None,
                TargetBodyIndex = situation.LandingBodyIndex,
            };
        }

        if (situation.LandingPhase == LandingPhase.Landed)
        {
            string exit = F("{interact} — выйти из корабля", device, ascii);
            string takeOff = F("{land} — взлёт", device, ascii);
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightLanded,
                Title = "Вы на поверхности планеты",
                ActionHint = exit + " · " + takeOff,
                Detail = "Выйдите, чтобы собрать находки, или взлетайте обратно на орбиту.",
                Priority = 260,
                TargetKind = situation.LandingBodyIndex >= 0 ? StepTargetKind.Body : StepTargetKind.None,
                TargetBodyIndex = situation.LandingBodyIndex,
            };
        }

        if (situation.DockedStation)
        {
            if (situation.MissionReadyToReport)
            {
                return new OnboardingStep
                {
                    Id = OnboardingStepIds.FlightReportDocked,
                    Title = "Сдайте контракт на станции",
                    ActionHint = F("{interact} — выйти на станцию → терминал контрактов → {confirm} — сдать", device, ascii),
                    Detail = "Награда зачислится сразу после сдачи контракта.",
                    Priority = 220,
                    GuideArticleId = "station-free-roam",
                };
            }

            string station = situation.StationName.Trim();
            string title = station.Length > 0 ? "Вы на станции «" + station + "»" : "Вы на станции";
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightDocked,
                Title = title,
                ActionHint = F("{interact} — выйти на станцию · {thrust_forward} — отход", device, ascii),
                Detail = "На станции: контракты, рынок, заправка и сдача контракта.",
                Priority = 180,
                GuideArticleId = "station-free-roam",
            };
        }

        if (situation.CascadePhase == CascadeDrivePhase.Charging)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightCascadeCharging,
                Title = "«Каскадёр» заряжается",
                ActionHint = F("{cascade} — отменить", device, ascii),
                Detail = "После зарядки корабль прыгнет к выбранной цели.",
                Priority = 240,
            };
        }

        if (situation.CascadePhase is CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightCascadeTransit,
                Title = "«Каскадёр» летит к цели",
                ActionHint = "Отмена недоступна — ждите",
                Detail = "Корабль прибудет к цели через несколько секунд.",
                Priority = 240,
            };
        }

        bool guideToStation = situation.MissionReadyToReport && situation.HasStation;
        bool stationTarget = guideToStation || (situation.HasTarget && situation.TargetIsStation && situation.HasStation);
        if (stationTarget)
        {
            return AdviseStationFlight(situation, device, ascii, guideToStation);
        }

        if (!situation.HasTarget)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightSelectTarget,
                Title = "Выберите, куда лететь",
                ActionHint = F("{target_next} — следующая цель · {map} — карта", device, ascii),
                Detail = "Цель — планета или станция. На карте системы удобнее выбрать станцию.",
                Priority = 100,
                GuideArticleId = "flight-controls",
            };
        }

        if (situation.AutoNavActive)
        {
            string name = situation.TargetIsStation ? situation.StationName.Trim() : situation.TargetName.Trim();
            string title = name.Length > 0 ? "Автопилот ведёт к «" + name + "»" : "Автопилот ведёт к цели";
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightAutoNav,
                Title = title,
                ActionHint = F("{autonav} — отменить автопилот · {target_next} — другая цель", device, ascii),
                Detail = "Можно не трогать штурвал: автопилот сам доведёт корабль к цели.",
                Priority = 150,
                TargetKind = situation.TargetIsStation ? StepTargetKind.Station : StepTargetKind.Body,
                TargetBodyIndex = situation.TargetIsStation ? -1 : situation.TargetBodyIndex,
            };
        }

        return AdvisePlanetFlight(situation, device, ascii);
    }

    private static OnboardingStep AdviseStationFlight(
        OnboardingSituation situation,
        InputDeviceKind device,
        bool ascii,
        bool missionReport)
    {
        string name = situation.StationName.Trim();
        if (name.Length == 0)
        {
            name = situation.TargetIsStation && situation.TargetName.Trim().Length > 0
                ? situation.TargetName.Trim()
                : "станция";
        }

        string prefix = missionReport ? "Сдайте контракт: " : string.Empty;
        DockAssistSignal dock = MovementAssistRules.EvaluateDockAssist(
            situation.StationDistanceAu,
            situation.StationCaptureRadiusAu,
            situation.StationDockAssistRadiusAu);
        if (!double.IsFinite(situation.StationDistanceAu) || situation.StationDistanceAu < 0.0)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightApproachStation,
                Title = prefix + "летите к станции «" + name + "»",
                ActionHint = ApproachAction(situation, device, ascii),
                Detail = "Держите станцию на маркере и тормозите при сближении.",
                Priority = missionReport ? 170 : 110,
                TargetKind = StepTargetKind.Station,
            };
        }

        if (dock.Proximity == ApproachProximity.InRange)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightDock,
                Title = prefix + "станция «" + name + "» рядом — стыкуйтесь",
                ActionHint = F("{dock} — стыковка", device, ascii),
                Detail = "Корабль сам войдёт в док станции.",
                Priority = missionReport ? 220 : 160,
                TargetKind = StepTargetKind.Station,
                GuideArticleId = "station-free-roam",
            };
        }

        if (dock.Proximity == ApproachProximity.Assisted)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightDockAssist,
                Title = prefix + "станция «" + name + "» в зоне доводки",
                ActionHint = F("{dock} — авто-доводка к станции", device, ascii),
                Detail = "Автопилот сам подведёт корабль к доку — можно не целиться вручную.",
                Priority = missionReport ? 210 : 150,
                TargetKind = StepTargetKind.Station,
                GuideArticleId = "station-free-roam",
            };
        }

        return new OnboardingStep
        {
            Id = missionReport ? OnboardingStepIds.FlightReportMission : OnboardingStepIds.FlightApproachStation,
            Title = prefix + "летите к станции «" + name + "»",
            ActionHint = ApproachAction(situation, device, ascii),
            Detail = missionReport
                ? "Контракт выполнен — вернитесь на станцию и сдайте его у терминала контрактов."
                : "Держите станцию на маркере и тормозите при сближении.",
            Priority = missionReport ? 170 : 110,
            TargetKind = StepTargetKind.Station,
            GuideArticleId = "flight-controls",
        };
    }

    private static OnboardingStep AdvisePlanetFlight(OnboardingSituation situation, InputDeviceKind device, bool ascii)
    {
        string planetName = situation.TargetName.Trim();
        if (planetName.Length == 0)
        {
            planetName = "планета";
        }

        LandingAssistSignal landing = MovementAssistRules.EvaluateLandingAssist(
            situation.TargetDistanceAu,
            situation.TargetApproachRadiusAu,
            situation.LandingFuelEnough,
            situation.TargetPlanetType == PlanetType.GasGiant);
        if (landing.HintId == "land.gas_giant")
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightGasGiant,
                Title = "Газовый гигант «" + planetName + "» — сесть нельзя",
                ActionHint = F("{target_next} — выбрать другую цель", device, ascii),
                Detail = "Выберите планету с твёрдой поверхностью.",
                Priority = 130,
                TargetKind = StepTargetKind.Body,
                TargetBodyIndex = situation.TargetBodyIndex,
                GuideArticleId = "flight-controls",
            };
        }

        if (landing.CanLand)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightLand,
                Title = "Планета «" + planetName + "» в зоне посадки",
                ActionHint = F("{land} — посадка", device, ascii),
                Detail = "Автопосадка сама посадит корабль на площадку.",
                Priority = 160,
                TargetKind = StepTargetKind.Body,
                TargetBodyIndex = situation.TargetBodyIndex,
                GuideArticleId = "flight-controls",
            };
        }

        if (landing.NeedsFuel)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.FlightRefuelForLanding,
                Title = "Мало топлива для посадки и взлёта",
                ActionHint = "Стыкуйтесь со станцией и заправьтесь, затем возвращайтесь",
                Detail = "На посадку и взлёт нужно топливо — иначе корабль не сможет улететь.",
                Priority = 170,
                TargetKind = StepTargetKind.Body,
                TargetBodyIndex = situation.TargetBodyIndex,
                GuideArticleId = "fuel-delta-v-v2",
            };
        }

        return new OnboardingStep
        {
            Id = OnboardingStepIds.FlightApproachPlanet,
            Title = "Летите к планете «" + planetName + "»",
            ActionHint = ApproachAction(situation, device, ascii),
            Detail = "Подлетите ближе: когда планета окажется в зоне посадки, появится подсказка нажать посадку.",
            Priority = 110,
            TargetKind = StepTargetKind.Body,
            TargetBodyIndex = situation.TargetBodyIndex,
            GuideArticleId = "flight-controls",
        };
    }

    private static OnboardingStep AdviseSurface(OnboardingSituation situation, InputDeviceKind device, bool ascii)
    {
        if (situation.SurfaceHazardUrgent)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.SurfaceHazard,
                Title = "Опасная среда — возвращайтесь к кораблю",
                ActionHint = F("{sprint} — бег · {interact} у люка — сесть в корабль", device, ascii),
                Detail = "Здоровье и запас кислорода тратятся: добегите до корабля по метке локатора.",
                Priority = 300,
                GuideArticleId = "seven-priorities",
            };
        }

        if (situation.SurfaceNearShip)
        {
            bool allFound = situation.SurfaceTotal > 0 && situation.SurfaceCollected >= situation.SurfaceTotal;
            return new OnboardingStep
            {
                Id = OnboardingStepIds.SurfaceAtShip,
                Title = allFound ? "Все находки собраны — можно улетать" : "Вы у корабля",
                ActionHint = F("{interact} — сесть в корабль", device, ascii),
                Detail = "В кокпите нажмите «Посадка/Взлёт», чтобы вернуться на орбиту.",
                Priority = 220,
                GuideArticleId = "flight-controls",
            };
        }

        if (situation.SurfaceTotal > 0 && situation.SurfaceCollected >= situation.SurfaceTotal)
        {
            return new OnboardingStep
            {
                Id = OnboardingStepIds.SurfaceAllFound,
                Title = "Все находки собраны",
                ActionHint = "Вернитесь к кораблю — голубая метка на локаторе справа",
                Detail = "У люка нажмите взаимодействие — сядете в корабль и сможете взлететь.",
                Priority = 190,
                GuideArticleId = "flight-controls",
            };
        }

        return new OnboardingStep
        {
            Id = OnboardingStepIds.SurfaceExplore,
            Title = "Исследуйте планету",
            ActionHint = F("{interact} — осмотреть/собрать · {sprint} — бег · {jump} — прыжок", device, ascii),
            Detail = "Собирайте находки и возвращайтесь к кораблю до конца смены.",
            Priority = 120,
            GuideArticleId = "flight-controls",
        };
    }

    private static string ApproachAction(OnboardingSituation situation, InputDeviceKind device, bool ascii)
    {
        if (situation.Supercruise && situation.CanSupercruise)
        {
            string cruise = F("{supercruise} — выключить быстрый полёт", device, ascii);
            return situation.CanAutoNav
                ? cruise + " · " + F("{autonav} — автопилот", device, ascii)
                : cruise;
        }

        if (situation.CanAutoNav)
        {
            return F("{autonav} — автопилот · {target_next} — другая цель", device, ascii);
        }

        return F("{thrust_forward} — тяга вперёд · {thrust_back} — тормозить", device, ascii);
    }

    private static string F(string template, InputDeviceKind device, bool ascii) =>
        PromptFormatter.Format(template, device, ascii);
}
