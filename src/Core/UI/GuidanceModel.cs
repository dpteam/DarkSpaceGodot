using System;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.UI;

/// <summary>
/// Тексты и заготовки режима «СДВГ» (отключаемое ведение за ручки: «куда идти / куда лететь»).
/// </summary>
/// <remarks>
/// Чистые строки без Godot и без текущей культуры. Здесь же лежит заготовка будущего сюжетного
/// предложения «Отключить ведение за ручки»: её можно показать в паузе, диалоге или письме,
/// не меняя модель ведения.
/// </remarks>
public static class GuidanceTexts
{
    /// <summary>Подпись переключателя режима в настройках.</summary>
    public const string ToggleLabel = "Режим СДВГ (подсказки)";

    /// <summary>Подсказка переключателя режима в настройках.</summary>
    public const string ToggleTooltip = "Вести за ручки: стрелки и подсказки «куда идти и куда лететь» в хабе и полёте.";

    /// <summary>Префикс нижней строки следующего шага.</summary>
    public const string StepPrefix = "Следующий шаг: ";

    /// <summary>Заголовок будущего сюжетного предложения отключить ведение.</summary>
    public const string StoryDisableOfferTitle = "Отключить ведение за ручки";

    /// <summary>Текст будущего сюжетного предложения отключить ведение.</summary>
    public const string StoryDisableOfferBody =
        "Вы уже сами находите дорогу. Отключить подсказки «куда идти и куда лететь»?";

    /// <summary>Вариант «оставить подсказки» в будущем сюжетном предложении.</summary>
    public const string StoryKeepOfferOption = "Оставить ведение за ручки";

    /// <summary>Вариант «отключить» в будущем сюжетном предложении.</summary>
    public const string StoryConfirmDisableOption = "Отключить";

    /// <summary>Строка состояния режима для меню/паузы/диагностики.</summary>
    /// <param name="enabled">Включён ли режим.</param>
    /// <returns>«Режим СДВГ: вкл» или «Режим СДВГ: выкл».</returns>
    public static string ModeLabel(bool enabled) => enabled ? "Режим СДВГ: вкл" : "Режим СДВГ: выкл";

    /// <summary>
    /// Готовая строка заготовки сюжетного предложения: заголовок и вопрос (или напоминание, что
    /// ведение уже выключено).
    /// </summary>
    /// <param name="enabled">Включён ли режим сейчас.</param>
    /// <returns>Текст для панели/письма.</returns>
    public static string StoryOfferLine(bool enabled) => enabled
        ? StoryDisableOfferTitle + ". " + StoryDisableOfferBody
        : "Ведение за ручки выключено — включить можно в Настройках → Вид.";

    /// <summary>Форматирует дистанцию в хабе в метрах (инвариантная культура).</summary>
    /// <param name="meters">Дистанция, метры.</param>
    /// <returns>«2.4 м», «12 м» или «—» для некорректных значений.</returns>
    public static string FormatMeters(double meters)
    {
        if (!double.IsFinite(meters) || meters < 0.0)
        {
            return "—";
        }

        return meters < 10.0
            ? meters.ToString("0.0", CultureInfo.InvariantCulture) + " м"
            : meters.ToString("0", CultureInfo.InvariantCulture) + " м";
    }
}

/// <summary>Режим, к которому относится состояние ведения.</summary>
public enum GuidancePhase
{
    /// <summary>Ведение выключено или скрыто (модалка, пауза, запуск).</summary>
    Disabled = 0,

    /// <summary>Свободная прогулка по хабу станции.</summary>
    Hub = 1,

    /// <summary>Полёт/док/посадка/поверхность.</summary>
    Flight = 2,
}

/// <summary>Следующий шаг ведения в хабе станции.</summary>
public enum HubGuidanceStep
{
    /// <summary>Ведение скрыто.</summary>
    Disabled = 0,

    /// <summary>Контракта нет — идите к терминалу/доске или клерку.</summary>
    TakeContract = 1,

    /// <summary>Контракт выбран/активен — идите к шлюзу и садитесь на корабль.</summary>
    GoToShip = 2,
}

/// <summary>Следующий шаг ведения в полёте/доке/посадке/на поверхности.</summary>
public enum FlightGuidanceStep
{
    /// <summary>Ведение скрыто.</summary>
    Disabled = 0,

    /// <summary>Цель не выбрана — подсказать T/карту.</summary>
    SelectTarget = 1,

    /// <summary>Корабль в доке станции — выйти на станцию или отойти.</summary>
    DockedAtStation = 2,

    /// <summary>Прогулка по поверхности планеты — вернуться к кораблю или исследовать.</summary>
    SurfaceWalk = 3,

    /// <summary>Корабль на поверхности в кокпите — выйти или взлететь.</summary>
    LandedOnSurface = 4,

    /// <summary>Идёт снижение/посадка.</summary>
    LandingDescent = 5,

    /// <summary>Идёт взлёт.</summary>
    LandingTakeoff = 6,

    /// <summary>«Каскадёр» заряжается — можно отменить.</summary>
    CascadeCharging = 7,

    /// <summary>«Каскадёр» в транзите — отмена недоступна.</summary>
    CascadeTransit = 8,

    /// <summary>Автонавигация ведёт корабль к цели.</summary>
    AutoNavEngaged = 9,

    /// <summary>Станция в зоне захвата — G стыковка.</summary>
    StationDock = 10,

    /// <summary>Станция в радиусе авто-доводки (ClassicElite) — G доводка.</summary>
    StationDockAssist = 11,

    /// <summary>Лететь к выбранной станции (или станции сдачи контракта).</summary>
    StationApproach = 12,

    /// <summary>Планета в коридоре посадки — F посадка.</summary>
    PlanetLand = 13,

    /// <summary>Лететь к выбранной планете.</summary>
    PlanetApproach = 14,

    /// <summary>Цель — газовый гигант, посадка невозможна.</summary>
    GasGiant = 15,

    /// <summary>Корабль разрушен — только пауза.</summary>
    Destroyed = 16,
}

/// <summary>Куда указывает маркер ведения в мире (для проекции в 2D-оверлее).</summary>
public enum GuidanceDestinationKind
{
    /// <summary>Без маркера в мире.</summary>
    None = 0,

    /// <summary>Станция в системе.</summary>
    Station = 1,

    /// <summary>Тело системы (планета/луна).</summary>
    Body = 2,
}

/// <summary>Готовое состояние ведения для отрисовки оверлеем и проверок в тестах.</summary>
public sealed record GuidanceState
{
    /// <summary>Активный режим (хаб/полёт) или <see cref="GuidancePhase.Disabled"/>.</summary>
    public GuidancePhase Phase { get; init; } = GuidancePhase.Disabled;

    /// <summary>Шаг хаба (если <see cref="Phase"/> = <see cref="GuidancePhase.Hub"/>).</summary>
    public HubGuidanceStep HubStep { get; init; } = HubGuidanceStep.Disabled;

    /// <summary>Шаг полёта (если <see cref="Phase"/> = <see cref="GuidancePhase.Flight"/>).</summary>
    public FlightGuidanceStep FlightStep { get; init; } = FlightGuidanceStep.Disabled;

    /// <summary>Короткий заголовок шага без префикса «Следующий шаг».</summary>
    public string StepTitle { get; init; } = string.Empty;

    /// <summary>Подсказка действия с глифами под устройство (например, «[N] — автопилот · [T] — цель»).</summary>
    public string ActionHint { get; init; } = string.Empty;

    /// <summary>Готовая нижняя строка «Следующий шаг: …» (пустая, если режим выключен).</summary>
    public string BarText { get; init; } = string.Empty;

    /// <summary>Подпись у маркера цели (имя и дистанция или пусто).</summary>
    public string MarkerLabel { get; init; } = string.Empty;

    /// <summary>Отформатированная дистанция до цели (или пусто).</summary>
    public string DistanceText { get; init; } = string.Empty;

    /// <summary>Куда указывает маркер полёта.</summary>
    public GuidanceDestinationKind DestinationKind { get; init; } = GuidanceDestinationKind.None;

    /// <summary>Индекс тела-цели для маркера (<c>-1</c>, если не тело).</summary>
    public int DestinationBodyIndex { get; init; } = -1;

    /// <summary>Стабильный id интерактивной точки хаба (например, <c>mission_terminal</c> или <c>boarding_gate</c>).</summary>
    public string DestinationId { get; init; } = string.Empty;

    /// <summary>Игрок уже в радиусе цели — нужно нажать клавишу взаимодействия.</summary>
    public bool HighlightInteractable { get; init; }

    /// <summary>Видимо ли ведение (не <see cref="GuidancePhase.Disabled"/>).</summary>
    public bool Visible => Phase != GuidancePhase.Disabled;
}

/// <summary>Входные данные для выбора шага ведения в хабе станции.</summary>
public sealed record HubGuidanceInput
{
    /// <summary>Включён ли режим в настройках.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Хаб открыт как оверлей поверх пристыкованного полёта.</summary>
    public bool DockedMode { get; init; }

    /// <summary>У игрока есть активный контракт.</summary>
    public bool HasActiveMission { get; init; }

    /// <summary>Контракт уже выбран/принят в предрейсовом хабе.</summary>
    public bool HasPendingOffer { get; init; }

    /// <summary>На доске есть предложения контрактов.</summary>
    public bool HasOffers { get; init; } = true;

    /// <summary>Открыта модальная панель (диалог, доска, буфет, аркада, караоке).</summary>
    public bool ModalOpen { get; init; }

    /// <summary>Идёт сцена старта корабля.</summary>
    public bool Launching { get; init; }

    /// <summary>Позиция игрока по X, метры.</summary>
    public double PlayerX { get; init; }

    /// <summary>Позиция игрока по Z, метры.</summary>
    public double PlayerZ { get; init; }

    /// <summary>Найдена ли целевая интерактивная точка.</summary>
    public bool HasTarget { get; init; } = true;

    /// <summary>Позиция цели по X, метры.</summary>
    public double TargetX { get; init; }

    /// <summary>Позиция цели по Z, метры.</summary>
    public double TargetZ { get; init; }

    /// <summary>Подпись цели (например, «Терминал контрактов»).</summary>
    public string TargetLabel { get; init; } = string.Empty;

    /// <summary>Игрок уже в радиусе взаимодействия с целью.</summary>
    public bool InRange { get; init; }

    /// <summary>Устройство ввода для глифов подсказок.</summary>
    public InputDeviceKind Device { get; init; } = InputDeviceKind.KeyboardMouse;

    /// <summary>Использовать ASCII-глифы для PlayStation (если шрифт без символов).</summary>
    public bool AsciiOnly { get; init; }
}

/// <summary>Входные данные для выбора шага ведения в полёте/доке/посадке/на поверхности.</summary>
public sealed record FlightGuidanceInput
{
    /// <summary>Включён ли режим в настройках.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Корабль разрушен.</summary>
    public bool Destroyed { get; init; }

    /// <summary>Корабль пристыкован к станции.</summary>
    public bool DockedStation { get; init; }

    /// <summary>Название станции для подсказок.</summary>
    public string StationName { get; init; } = string.Empty;

    /// <summary>В системе есть станция.</summary>
    public bool HasStation { get; init; }

    /// <summary>Дистанция до станции, а.е.</summary>
    public double StationDistanceAu { get; init; }

    /// <summary>Радиус зоны стыковки, а.е.</summary>
    public double StationCaptureRadiusAu { get; init; } = 0.05;

    /// <summary>Радиус авто-доводки (0 — недоступна, например в Frontier6DOF).</summary>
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

    /// <summary>Фаза посадки/взлёта.</summary>
    public LandingPhase LandingPhase { get; init; }

    /// <summary>Можно ли ещё отменить заход на посадку.</summary>
    public bool LandingCancellable { get; init; } = true;

    /// <summary>Индекс тела посадки (<c>-1</c>, если не на поверхности).</summary>
    public int LandingBodyIndex { get; init; } = -1;

    /// <summary>Игрок сейчас гуляет по поверхности вне кокпита.</summary>
    public bool SurfaceWalking { get; init; }

    /// <summary>Цель выбрана.</summary>
    public bool HasTarget { get; init; }

    /// <summary>Выбранная цель — станция.</summary>
    public bool TargetIsStation { get; init; }

    /// <summary>Индекс выбранного тела (<c>-1</c> для станции/отсутствия цели).</summary>
    public int TargetBodyIndex { get; init; } = -1;

    /// <summary>Имя выбранной цели (планета или станция).</summary>
    public string TargetName { get; init; } = string.Empty;

    /// <summary>Тип выбранной планеты.</summary>
    public PlanetType TargetPlanetType { get; init; } = PlanetType.Rocky;

    /// <summary>Дистанция до выбранной цели, а.е.</summary>
    public double TargetDistanceAu { get; init; }

    /// <summary>Радиус коридора посадки выбранной планеты, а.е.</summary>
    public double TargetApproachRadiusAu { get; init; }

    /// <summary>Хватает ли топлива на посадку и взлёт.</summary>
    public bool LandingFuelEnough { get; init; } = true;

    /// <summary>Контракт готов к сдаче — вести к станции, даже если цель другая.</summary>
    public bool MissionReadyToReport { get; init; }

    /// <summary>Устройство ввода для глифов подсказок.</summary>
    public InputDeviceKind Device { get; init; } = InputDeviceKind.KeyboardMouse;

    /// <summary>Использовать ASCII-глифы для PlayStation.</summary>
    public bool AsciiOnly { get; init; }
}

/// <summary>
/// Чистая логика режима «СДВГ» для хаба станции: какой следующий шаг, куда вести и что написать.
/// </summary>
public static class HubGuidance
{
    /// <summary>Стабильный id точки «шлюз/корабль».</summary>
    public const string BoardingGateId = "boarding_gate";

    /// <summary>Стабильный id терминала контрактов.</summary>
    public const string MissionTerminalId = "mission_terminal";

    /// <summary>Стабильный id клерка контрактов.</summary>
    public const string ClerkId = "npc:clerk";

    /// <summary>
    /// Выбирает целевую интерактивную точку хаба по состоянию контракта.
    /// </summary>
    /// <param name="goToShip">Есть активный контракт или принятая заявка.</param>
    /// <param name="hasOffers">На доске есть предложения.</param>
    /// <returns>Стабильный id интерактивной точки.</returns>
    public static string ResolveDestinationId(bool goToShip, bool hasOffers)
    {
        if (goToShip)
        {
            return BoardingGateId;
        }

        return hasOffers ? MissionTerminalId : ClerkId;
    }

    /// <summary>
    /// Вычисляет следующий шаг ведения в хабе. Детерминирована и не зависит от культуры.
    /// </summary>
    /// <param name="input">Состояние хаба, игрока и целевой точки.</param>
    /// <returns>Готовое состояние ведения (или <see cref="GuidancePhase.Disabled"/>).</returns>
    public static GuidanceState Evaluate(HubGuidanceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!input.Enabled || input.ModalOpen || input.Launching || !input.HasTarget)
        {
            return new GuidanceState();
        }

        bool goToShip = input.HasActiveMission || input.HasPendingOffer;
        string destinationId = ResolveDestinationId(goToShip, input.HasOffers);
        string key = PromptFormatter.Prompt(InputAction.UiInteract, input.Device, input.AsciiOnly);
        string label = string.IsNullOrWhiteSpace(input.TargetLabel)
            ? (goToShip ? "Сесть на корабль" : "Терминал контрактов")
            : input.TargetLabel.Trim();
        double distance = Math.Sqrt(
            Math.Pow(input.TargetX - input.PlayerX, 2.0) + Math.Pow(input.TargetZ - input.PlayerZ, 2.0));
        string distanceText = GuidanceTexts.FormatMeters(distance);
        string title;
        string bar;
        if (goToShip)
        {
            title = "Идите к шлюзу «Шлюз 3» — корабль";
            bar = input.InRange
                ? GuidanceTexts.StepPrefix + "нажмите " + key + " — " + label
                : GuidanceTexts.StepPrefix + "идите к шлюзу «Шлюз 3» · " + key + " " + label;
        }
        else
        {
            title = input.HasOffers ? "Возьмите контракт на доске" : "Доска пуста — поговорите с клерком";
            bar = input.InRange
                ? GuidanceTexts.StepPrefix + "нажмите " + key + " — " + label
                : GuidanceTexts.StepPrefix + (input.HasOffers ? "возьмите контракт" : "поговорите с клерком")
                    + " · " + key + " " + label;
        }

        return new GuidanceState
        {
            Phase = GuidancePhase.Hub,
            HubStep = goToShip ? HubGuidanceStep.GoToShip : HubGuidanceStep.TakeContract,
            StepTitle = title,
            ActionHint = key + " " + label,
            BarText = bar,
            MarkerLabel = input.InRange ? label : label + " · " + distanceText,
            DistanceText = distanceText,
            DestinationId = destinationId,
            HighlightInteractable = input.InRange,
        };
    }
}

/// <summary>
/// Чистая логика режима «СДВГ» для полёта, дока, посадки и поверхности: выбор шага, текста и цели.
/// </summary>
public static class FlightGuidance
{
    /// <summary>
    /// Вычисляет следующий шаг ведения в полёте. Детерминирована и не зависит от культуры.
    /// </summary>
    /// <param name="input">Состояние полёта, цели и профиля.</param>
    /// <returns>Готовое состояние ведения (или <see cref="GuidancePhase.Disabled"/>).</returns>
    public static GuidanceState Evaluate(FlightGuidanceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!input.Enabled)
        {
            return new GuidanceState();
        }

        if (input.Destroyed)
        {
            return FlightStep(
                input,
                FlightGuidanceStep.Destroyed,
                "Корабль разрушен",
                PromptFormatter.Format("{pause} — пауза", input.Device, input.AsciiOnly),
                GuidanceDestinationKind.None,
                -1);
        }

        if (input.SurfaceWalking)
        {
            return FlightStep(
                input,
                FlightGuidanceStep.SurfaceWalk,
                "Прогулка по поверхности",
                PromptFormatter.Format(
                    "исследуйте участок или вернитесь к кораблю · {interact} — сесть в корабль",
                    input.Device,
                    input.AsciiOnly),
                GuidanceDestinationKind.None,
                -1);
        }

        if (input.LandingPhase == LandingPhase.Descent)
        {
            string action = input.LandingCancellable
                ? PromptFormatter.Format("{land} — отменить заход", input.Device, input.AsciiOnly)
                : "Точка невозврата — посадка продолжается";
            return FlightStep(
                input,
                FlightGuidanceStep.LandingDescent,
                "Снижение к поверхности",
                action,
                input.LandingBodyIndex >= 0 ? GuidanceDestinationKind.Body : GuidanceDestinationKind.None,
                input.LandingBodyIndex);
        }

        if (input.LandingPhase == LandingPhase.Takeoff)
        {
            return FlightStep(
                input,
                FlightGuidanceStep.LandingTakeoff,
                "Взлёт с поверхности",
                "Подождите выхода на орбиту",
                input.LandingBodyIndex >= 0 ? GuidanceDestinationKind.Body : GuidanceDestinationKind.None,
                input.LandingBodyIndex);
        }

        if (input.LandingPhase == LandingPhase.Landed)
        {
            return FlightStep(
                input,
                FlightGuidanceStep.LandedOnSurface,
                "Вы на поверхности планеты",
                PromptFormatter.Format(
                    "{interact} — выйти на поверхность · {land} — взлёт",
                    input.Device,
                    input.AsciiOnly),
                input.LandingBodyIndex >= 0 ? GuidanceDestinationKind.Body : GuidanceDestinationKind.None,
                input.LandingBodyIndex);
        }

        if (input.DockedStation)
        {
            string station = input.StationName.Trim();
            string title = station.Length > 0 ? $"Вы на станции «{station}»" : "Вы на станции";
            return FlightStep(
                input,
                FlightGuidanceStep.DockedAtStation,
                title,
                PromptFormatter.Format(
                    "{interact} — выйти на станцию · {thrust_forward} — отход",
                    input.Device,
                    input.AsciiOnly),
                GuidanceDestinationKind.None,
                -1);
        }

        if (input.CascadePhase == CascadeDrivePhase.Charging)
        {
            GuidanceState state = FlightStep(
                input,
                FlightGuidanceStep.CascadeCharging,
                "«Каскадёр»: зарядка",
                PromptFormatter.Format("{cascade} — отменить", input.Device, input.AsciiOnly),
                GuidanceDestinationKind.None,
                -1);
            return AttachTargetMarker(state, input);
        }

        if (input.CascadePhase is CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3)
        {
            GuidanceState state = FlightStep(
                input,
                FlightGuidanceStep.CascadeTransit,
                "«Каскадёр»: транзит к цели",
                "Отмена недоступна — ждите",
                GuidanceDestinationKind.None,
                -1);
            return AttachTargetMarker(state, input);
        }

        bool guideStation = input.MissionReadyToReport && input.HasStation;
        bool stationTarget = guideStation || (input.HasTarget && input.TargetIsStation && input.HasStation);
        bool bodyTarget = !guideStation && input.HasTarget && !input.TargetIsStation;
        if (!stationTarget && !bodyTarget)
        {
            return FlightStep(
                input,
                FlightGuidanceStep.SelectTarget,
                "Выберите цель",
                PromptFormatter.Format(
                    "{target_next} — следующая цель · {map} — карта",
                    input.Device,
                    input.AsciiOnly),
                GuidanceDestinationKind.None,
                -1);
        }

        if (input.AutoNavActive)
        {
            string name = stationTarget ? input.StationName.Trim() : input.TargetName.Trim();
            string title = name.Length > 0 ? $"Автопилот ведёт к «{name}»" : "Автопилот ведёт к цели";
            GuidanceState state = FlightStep(
                input,
                FlightGuidanceStep.AutoNavEngaged,
                title,
                PromptFormatter.Format(
                    "{autonav} — отменить · {target_next} — цель",
                    input.Device,
                    input.AsciiOnly),
                GuidanceDestinationKind.None,
                -1);
            return stationTarget
                ? AttachStation(state, input)
                : AttachBody(state, input);
        }

        if (stationTarget)
        {
            string name = input.StationName.Trim();
            if (name.Length == 0)
            {
                name = input.HasTarget && input.TargetIsStation ? input.TargetName.Trim() : "станция";
            }

            string display = name.Length > 0 ? name : "станция";
            if (input.StationDistanceAu <= input.StationCaptureRadiusAu)
            {
                GuidanceState state = FlightStep(
                    input,
                    FlightGuidanceStep.StationDock,
                    $"Станция «{display}» рядом",
                    PromptFormatter.Format("{dock} — стыковка", input.Device, input.AsciiOnly),
                    GuidanceDestinationKind.Station,
                    -1);
                return WithStationMarker(state, input, display, highlight: true);
            }

            if (input.StationDockAssistRadiusAu > 0.0
                && input.StationDistanceAu <= input.StationDockAssistRadiusAu)
            {
                GuidanceState state = FlightStep(
                    input,
                    FlightGuidanceStep.StationDockAssist,
                    $"Станция «{display}» в зоне доводки",
                    PromptFormatter.Format("{dock} — авто-доводка", input.Device, input.AsciiOnly),
                    GuidanceDestinationKind.Station,
                    -1);
                return WithStationMarker(state, input, display, highlight: true);
            }

            GuidanceState approach = FlightStep(
                input,
                FlightGuidanceStep.StationApproach,
                $"Летите к станции «{display}»",
                ApproachAction(input),
                GuidanceDestinationKind.Station,
                -1);
            return WithStationMarker(approach, input, display, highlight: false);
        }

        string planetName = input.TargetName.Trim();
        if (planetName.Length == 0)
        {
            planetName = "планета";
        }

        if (input.TargetPlanetType == PlanetType.GasGiant)
        {
            GuidanceState state = FlightStep(
                input,
                FlightGuidanceStep.GasGiant,
                $"Газовый гигант «{planetName}»",
                PromptFormatter.Format(
                    "посадка невозможна · {target_next} — другая цель",
                    input.Device,
                    input.AsciiOnly),
                GuidanceDestinationKind.Body,
                input.TargetBodyIndex);
            return WithBodyMarker(state, input, planetName, highlight: false);
        }

        if (input.TargetDistanceAu <= input.TargetApproachRadiusAu)
        {
            string action = input.LandingFuelEnough
                ? PromptFormatter.Format("{land} — посадка", input.Device, input.AsciiOnly)
                : "Мало топлива на посадку и взлёт — заправьтесь на станции";
            GuidanceState state = FlightStep(
                input,
                FlightGuidanceStep.PlanetLand,
                $"Цель «{planetName}» в зоне посадки",
                action,
                GuidanceDestinationKind.Body,
                input.TargetBodyIndex);
            return WithBodyMarker(state, input, planetName, highlight: true);
        }

        GuidanceState planetApproach = FlightStep(
            input,
            FlightGuidanceStep.PlanetApproach,
            $"Летите к планете «{planetName}»",
            ApproachAction(input),
            GuidanceDestinationKind.Body,
            input.TargetBodyIndex);
        return WithBodyMarker(planetApproach, input, planetName, highlight: false);
    }

    private static string ApproachAction(FlightGuidanceInput input)
    {
        if (input.Supercruise && input.CanSupercruise)
        {
            string cruise = PromptFormatter.Format("{supercruise} — снять суперкруиз", input.Device, input.AsciiOnly);
            return input.CanAutoNav
                ? cruise + " · " + PromptFormatter.Format("{autonav} — автопилот", input.Device, input.AsciiOnly)
                : cruise;
        }

        if (input.CanAutoNav)
        {
            return PromptFormatter.Format(
                "{autonav} — автопилот · {target_next} — цель",
                input.Device,
                input.AsciiOnly);
        }

        return PromptFormatter.Format(
            "{thrust_forward}/{thrust_back} — тяга · смещение — стрелки/RS · {target_next} — цель",
            input.Device,
            input.AsciiOnly);
    }

    private static GuidanceState FlightStep(
        FlightGuidanceInput input,
        FlightGuidanceStep step,
        string title,
        string action,
        GuidanceDestinationKind destinationKind,
        int destinationBodyIndex)
    {
        string bar = GuidanceTexts.StepPrefix + title + (action.Length > 0 ? " · " + action : string.Empty);
        return new GuidanceState
        {
            Phase = GuidancePhase.Flight,
            FlightStep = step,
            StepTitle = title,
            ActionHint = action,
            BarText = bar,
            DestinationKind = destinationKind,
            DestinationBodyIndex = destinationBodyIndex,
        };
    }

    private static GuidanceState AttachTargetMarker(GuidanceState state, FlightGuidanceInput input)
    {
        if (!input.HasTarget)
        {
            return state;
        }

        if (input.TargetIsStation && input.HasStation)
        {
            string name = input.StationName.Trim();
            if (name.Length == 0)
            {
                name = input.TargetName.Trim();
            }

            if (name.Length == 0)
            {
                name = "станция";
            }

            return WithStationMarker(WithDestination(state, GuidanceDestinationKind.Station, -1), input, name, highlight: false);
        }

        if (input.TargetBodyIndex >= 0)
        {
            string name = input.TargetName.Trim();
            if (name.Length == 0)
            {
                name = "планета";
            }

            return WithBodyMarker(WithDestination(state, GuidanceDestinationKind.Body, input.TargetBodyIndex), input, name, highlight: false);
        }

        return state;
    }

    private static GuidanceState AttachStation(GuidanceState state, FlightGuidanceInput input)
    {
        string name = input.StationName.Trim();
        if (name.Length == 0)
        {
            name = input.TargetIsStation ? input.TargetName.Trim() : string.Empty;
        }

        if (name.Length == 0)
        {
            name = "станция";
        }

        return WithStationMarker(WithDestination(state, GuidanceDestinationKind.Station, -1), input, name, highlight: false);
    }

    private static GuidanceState AttachBody(GuidanceState state, FlightGuidanceInput input)
    {
        string name = input.TargetName.Trim();
        if (name.Length == 0)
        {
            name = "планета";
        }

        return WithBodyMarker(
            WithDestination(state, GuidanceDestinationKind.Body, input.TargetBodyIndex),
            input,
            name,
            highlight: false);
    }

    private static GuidanceState WithDestination(GuidanceState state, GuidanceDestinationKind kind, int bodyIndex) => state with
    {
        DestinationKind = kind,
        DestinationBodyIndex = bodyIndex,
    };

    private static GuidanceState WithStationMarker(GuidanceState state, FlightGuidanceInput input, string name, bool highlight)
    {
        string distance = CuriosityUiText.FormatDistanceAu(input.StationDistanceAu);
        return state with
        {
            DistanceText = distance,
            MarkerLabel = $"Станция «{name}» · {distance}",
            HighlightInteractable = highlight,
        };
    }

    private static GuidanceState WithBodyMarker(GuidanceState state, FlightGuidanceInput input, string name, bool highlight)
    {
        string distance = CuriosityUiText.FormatDistanceAu(input.TargetDistanceAu);
        return state with
        {
            DistanceText = distance,
            MarkerLabel = $"{name} · {distance}",
            HighlightInteractable = highlight,
        };
    }
}

/// <summary>Точка в системе координат камеры: X — вправо, Y — вверх, Z — вперёд (в глубину).</summary>
/// <param name="X">Смещение вправо.</param>
/// <param name="Y">Смещение вверх.</param>
/// <param name="Z">Глубина вперёд (&gt; 0 — перед камерой).</param>
public readonly record struct GuidanceVec3(double X, double Y, double Z);

/// <summary>Прямоугольник безопасной зоны в логических пикселях (640×480).</summary>
/// <param name="X">Левый край.</param>
/// <param name="Y">Верхний край.</param>
/// <param name="Width">Ширина.</param>
/// <param name="Height">Высота.</param>
public readonly record struct GuidanceRect(double X, double Y, double Width, double Height);

/// <summary>Рассчитанное положение маркера на экране (логические пиксели 640×480).</summary>
/// <param name="X">X маркера/стрелки.</param>
/// <param name="Y">Y маркера/стрелки.</param>
/// <param name="AngleRadians">Направление от центра экрана к цели (рад, экранные оси Y вниз).</param>
/// <param name="OnScreen">Цель впереди и внутри безопасной зоны.</param>
/// <param name="Behind">Цель за кормой (или за камерой).</param>
public readonly record struct GuidanceMarker(double X, double Y, double AngleRadians, bool OnScreen, bool Behind);

/// <summary>
/// Чистая проекция точки из координат камеры в маркер/стрелку у края экрана.
/// </summary>
/// <remarks>
/// Не зависит от Godot: вызывающий код переводит мировую точку в координаты камеры
/// (<c>X</c> вправо, <c>Y</c> вверх, <c>Z</c> вперёд). Безопасный прямоугольник должен
/// содержать центр экрана; если цель вне его или за камерой, маркер прижимается к его границе
/// по лучу из центра, а <see cref="GuidanceMarker.AngleRadians"/> задаёт поворот стрелки.
/// </remarks>
public static class GuidanceProjection
{
    private const double Epsilon = 1.0e-9;

    /// <summary>Проецирует точку камеры в маркер на экране.</summary>
    /// <param name="cameraLocal">Точка в координатах камеры (X вправо, Y вверх, Z вперёд).</param>
    /// <param name="fovYDegrees">Вертикальный FOV камеры, градусы.</param>
    /// <param name="viewportWidth">Ширина логического экрана.</param>
    /// <param name="viewportHeight">Высота логического экрана.</param>
    /// <param name="clampRect">Безопасная зона маркера (содержит центр экрана).</param>
    /// <returns>Позиция, угол и признаки «на экране»/«позади».</returns>
    public static GuidanceMarker Project(
        GuidanceVec3 cameraLocal,
        double fovYDegrees,
        double viewportWidth,
        double viewportHeight,
        GuidanceRect clampRect)
    {
        double width = double.IsFinite(viewportWidth) && viewportWidth > 1.0 ? viewportWidth : 640.0;
        double height = double.IsFinite(viewportHeight) && viewportHeight > 1.0 ? viewportHeight : 480.0;
        double cx = width * 0.5;
        double cy = height * 0.5;
        double fov = double.IsFinite(fovYDegrees) && fovYDegrees > 1.0 && fovYDegrees < 179.0 ? fovYDegrees : 78.0;
        double focal = (height * 0.5) / Math.Tan(fov * 0.5 * Math.PI / 180.0);

        double rectX = double.IsFinite(clampRect.X) ? clampRect.X : 0.0;
        double rectY = double.IsFinite(clampRect.Y) ? clampRect.Y : 0.0;
        double rectW = double.IsFinite(clampRect.Width) && clampRect.Width > 1.0 ? clampRect.Width : width;
        double rectH = double.IsFinite(clampRect.Height) && clampRect.Height > 1.0 ? clampRect.Height : height;
        double rectRight = rectX + rectW;
        double rectBottom = rectY + rectH;

        bool finite = double.IsFinite(cameraLocal.X) && double.IsFinite(cameraLocal.Y) && double.IsFinite(cameraLocal.Z);
        bool inFront = finite && cameraLocal.Z > Epsilon;
        double projectedX = cx;
        double projectedY = cy;
        if (inFront)
        {
            projectedX = cx + ((cameraLocal.X / cameraLocal.Z) * focal);
            projectedY = cy - ((cameraLocal.Y / cameraLocal.Z) * focal);
        }

        bool onScreen = inFront
            && projectedX >= rectX && projectedX <= rectRight
            && projectedY >= rectY && projectedY <= rectBottom;
        if (onScreen)
        {
            double onAngle = Math.Atan2(projectedY - cy, projectedX - cx);
            return new GuidanceMarker(projectedX, projectedY, onAngle, true, false);
        }

        double dx;
        double dy;
        if (inFront)
        {
            dx = projectedX - cx;
            dy = projectedY - cy;
        }
        else
        {
            dx = finite ? cameraLocal.X : 0.0;
            dy = finite ? -cameraLocal.Y : 1.0;
        }

        double length = Math.Sqrt((dx * dx) + (dy * dy));
        if (!double.IsFinite(length) || length <= Epsilon)
        {
            dx = 0.0;
            dy = 1.0;
            length = 1.0;
        }

        dx /= length;
        dy /= length;

        double tMax = double.PositiveInfinity;
        if (dx > Epsilon)
        {
            tMax = Math.Min(tMax, (rectRight - cx) / dx);
        }
        else if (dx < -Epsilon)
        {
            tMax = Math.Min(tMax, (rectX - cx) / dx);
        }

        if (dy > Epsilon)
        {
            tMax = Math.Min(tMax, (rectBottom - cy) / dy);
        }
        else if (dy < -Epsilon)
        {
            tMax = Math.Min(tMax, (rectY - cy) / dy);
        }

        if (!double.IsFinite(tMax) || tMax < 0.0)
        {
            tMax = 0.0;
        }

        double edgeX = Math.Clamp(cx + (dx * tMax), rectX, rectRight);
        double edgeY = Math.Clamp(cy + (dy * tMax), rectY, rectBottom);
        return new GuidanceMarker(edgeX, edgeY, Math.Atan2(dy, dx), false, !inFront);
    }
}
