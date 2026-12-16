using System;

namespace DarkSpace.Core.Disasters;

/// <summary>Отсек корабля в модели бедствий «Течи».</summary>
public enum ShipCompartmentKind
{
    /// <summary>Мостик.</summary>
    Bridge = 0,

    /// <summary>Реакторный отсек.</summary>
    Reactor = 1,

    /// <summary>Двигательный отсек.</summary>
    Engine = 2,

    /// <summary>Шлюзовой отсек.</summary>
    Airlock = 3,

    /// <summary>Жилой кубрик.</summary>
    Quarters = 4,

    /// <summary>Грузовой трюм.</summary>
    Hold = 5,
}

/// <summary>Битовая маска допустимых отсеков корабля.</summary>
[Flags]
public enum ShipCompartmentMask
{
    /// <summary>Ни одного отсека.</summary>
    None = 0,

    /// <summary>Мостик.</summary>
    Bridge = 1 << 0,

    /// <summary>Реакторный отсек.</summary>
    Reactor = 1 << 1,

    /// <summary>Двигательный отсек.</summary>
    Engine = 1 << 2,

    /// <summary>Шлюзовой отсек.</summary>
    Airlock = 1 << 3,

    /// <summary>Жилой кубрик.</summary>
    Quarters = 1 << 4,

    /// <summary>Грузовой трюм.</summary>
    Hold = 1 << 5,

    /// <summary>Все отсеки корабля.</summary>
    All = Bridge | Reactor | Engine | Airlock | Quarters | Hold,
}

/// <summary>Тип бедствия «Течи».</summary>
public enum DisasterKind
{
    /// <summary>Перегрев реактора («Красная зона»).</summary>
    ReactorOverheat = 0,

    /// <summary>Разгерметизация/пробоина корпуса с потерей давления и кислорода.</summary>
    HullBreach = 1,

    /// <summary>Отказ гравитационного контура.</summary>
    GravityFailure = 2,

    /// <summary>Пожар в отсеке.</summary>
    Fire = 3,

    /// <summary>Метеоритный обстрел и пробоины.</summary>
    MeteorBarrage = 4,

    /// <summary>Радиационная вспышка.</summary>
    RadiationFlash = 5,
}

/// <summary>Категория бедствия (для ленты/журнала/UI).</summary>
public enum DisasterCategory
{
    /// <summary>Тепловая/энергетическая авария.</summary>
    Thermal = 0,

    /// <summary>Разгерметизация и давление.</summary>
    Pressure = 1,

    /// <summary>Гравитационная авария.</summary>
    Gravity = 2,

    /// <summary>Пожар.</summary>
    Fire = 3,

    /// <summary>Удар/метеоритный обстрел.</summary>
    Impact = 4,

    /// <summary>Радиация.</summary>
    Radiation = 5,
}

/// <summary>Тяжесть бедствия; масштабирует скорость и урон.</summary>
public enum DisasterSeverity
{
    /// <summary>Незначительное (масштаб 0.6).</summary>
    Minor = 0,

    /// <summary>Умеренное (масштаб 1.0).</summary>
    Moderate = 1,

    /// <summary>Серьёзное (масштаб 1.5).</summary>
    Severe = 2,

    /// <summary>Критическое (масштаб 2.2).</summary>
    Critical = 3,
}

/// <summary>Редкость бедствия в детерминированном выборе директора.</summary>
public enum DisasterRarity
{
    /// <summary>Частое.</summary>
    Common = 0,

    /// <summary>Нечастое.</summary>
    Uncommon = 1,

    /// <summary>Редкое.</summary>
    Rare = 2,
}

/// <summary>Фаза жизни активного экземпляра бедствия.</summary>
public enum DisasterPhase
{
    /// <summary>Телеграф: предупреждение до начала активной фазы.</summary>
    Telegraphing = 0,

    /// <summary>Активная фаза: бедствие воздействует на корабль.</summary>
    Active = 1,
}

/// <summary>Источник запуска бедствия.</summary>
public enum DisasterSource
{
    /// <summary>Директор бедствий (штатный розыгрыш).</summary>
    Director = 0,

    /// <summary>Цепочка от другого бедствия.</summary>
    Chain = 1,

    /// <summary>Распространение (например, пожар перекинулся на соседний отсек).</summary>
    Spread = 2,

    /// <summary>Скрипт/тест/ручной запуск.</summary>
    Script = 3,
}

/// <summary>Уровень тревоги.</summary>
public enum DisasterAlarmLevel
{
    /// <summary>Норма — тревоги нет.</summary>
    Normal = 0,

    /// <summary>Внимание.</summary>
    Caution = 1,

    /// <summary>Предупреждение.</summary>
    Warning = 2,

    /// <summary>Критическая тревога.</summary>
    Critical = 3,
}

/// <summary>Метрика тревоги/эскалации (все метрики «чем больше, тем хуже», 0..100).</summary>
public enum DisasterAlarmMetric
{
    /// <summary>Температура отсека, °C.</summary>
    Temperature = 0,

    /// <summary>Потеря давления отсека (100 − давление).</summary>
    PressureLoss = 1,

    /// <summary>Потеря кислорода отсека (100 − O2).</summary>
    OxygenLoss = 2,

    /// <summary>Радиация отсека.</summary>
    Radiation = 3,

    /// <summary>Интенсивность пожара в отсеке.</summary>
    Fire = 4,

    /// <summary>Потеря общей прочности корпуса (100 − средняя целостность).</summary>
    HullLoss = 5,

    /// <summary>Тепло реактора.</summary>
    ReactorHeat = 6,

    /// <summary>Потеря гравитации (100 − уровень гравитации).</summary>
    GravityLoss = 7,

    /// <summary>Потеря мощности реактора (100 − мощность).</summary>
    PowerLoss = 8,
}

/// <summary>Вид события шага бедствий.</summary>
public enum DisasterEventKind
{
    /// <summary>Телеграф бедствия.</summary>
    Telegraph = 0,

    /// <summary>Начало активной фазы.</summary>
    Started = 1,

    /// <summary>Эскалация (переход порога предупреждения/критического).</summary>
    Escalated = 2,

    /// <summary>Распространение на соседний отсек.</summary>
    Spread = 3,

    /// <summary>Сработала цепочка бедствий.</summary>
    ChainTriggered = 4,

    /// <summary>Команда экипажа принята.</summary>
    ActionApplied = 5,

    /// <summary>Команда экипажа отклонена.</summary>
    ActionRejected = 6,

    /// <summary>Бедствие локализовано (промежуточный этап).</summary>
    Contained = 7,

    /// <summary>Бедствие завершено/устранено.</summary>
    Resolved = 8,

    /// <summary>Реактор заглушен экипажем.</summary>
    ReactorScrammed = 9,

    /// <summary>Реактор запущен экипажем.</summary>
    ReactorRestarted = 10,

    /// <summary>Автоматическая защита реактора (fail-forward).</summary>
    ReactorAutoScram = 11,

    /// <summary>Сброс тепла выполнен.</summary>
    HeatDumped = 12,

    /// <summary>Запущен перезапуск гравитационного контура.</summary>
    GravityRestartStarted = 13,

    /// <summary>Гравитация восстановлена.</summary>
    GravityRestored = 14,

    /// <summary>Дозиметрия выполнена.</summary>
    DosimetryCompleted = 15,

    /// <summary>Удар метеорита по отсеку.</summary>
    MeteorImpact = 16,

    /// <summary>Отсек достиг критического состояния/разрушен.</summary>
    CompartmentCritical = 17,

    /// <summary>Изменился общий статус корабля.</summary>
    ShipStatusChanged = 18,

    /// <summary>Отдан приказ об эвакуации (fail-forward).</summary>
    EvacuationOrdered = 19,
}

/// <summary>Команда/действие экипажа.</summary>
public enum DisasterActionKind
{
    /// <summary>Перекрыть клапан/переборку отсека.</summary>
    SealCompartment = 0,

    /// <summary>Аварийно сбросить тепло реактора.</summary>
    DumpHeat = 1,

    /// <summary>Заглушить реактор.</summary>
    ScramReactor = 2,

    /// <summary>Запустить реактор после глушения.</summary>
    RestartReactor = 3,

    /// <summary>Тушить пожар в отсеке.</summary>
    Extinguish = 4,

    /// <summary>Включить аварийную подачу кислорода/герметизацию.</summary>
    EmergencyOxygen = 5,

    /// <summary>Заварить пробоину.</summary>
    WeldBreach = 6,

    /// <summary>Починить/восстановить целостность отсека.</summary>
    RepairCompartment = 7,

    /// <summary>Дозиметрия (замер радиации и временное экранирование).</summary>
    Dosimetry = 8,

    /// <summary>Перезапустить гравитационный контур.</summary>
    RestartGravity = 9,
}

/// <summary>Причина отказа команды экипажа.</summary>
public enum DisasterActionFailReason
{
    /// <summary>Команда принята.</summary>
    None = 0,

    /// <summary>Неизвестное действие.</summary>
    UnknownAction = 1,

    /// <summary>Неизвестный отсек.</summary>
    InvalidCompartment = 2,

    /// <summary>Отсек разрушен.</summary>
    CompartmentDestroyed = 3,

    /// <summary>Нет энергии (реактор заглушен или разрушен).</summary>
    NoPower = 4,

    /// <summary>Клапан контура охлаждения перекрыт (реакторный отсек загерметизирован).</summary>
    ValveClosed = 5,

    /// <summary>Отсек/клапан уже перекрыты.</summary>
    AlreadySealed = 6,

    /// <summary>В отсеке нет пожара.</summary>
    NoFire = 7,

    /// <summary>В отсеке нет активной пробоины.</summary>
    NoBreach = 8,

    /// <summary>Реактор уже заглушен.</summary>
    AlreadyScrammed = 9,

    /// <summary>Реактор не заглушен.</summary>
    ReactorNotScrammed = 10,

    /// <summary>Реактор слишком горяч для запуска.</summary>
    ReactorTooHot = 11,

    /// <summary>Действие на кулдауне.</summary>
    Cooldown = 12,

    /// <summary>Перезапуск уже выполняется.</summary>
    AlreadyInProgress = 13,

    /// <summary>Действие сейчас не требуется.</summary>
    NotNeeded = 14,

    /// <summary>Нет подходящего активного бедствия.</summary>
    NoDisaster = 15,
}

/// <summary>Общий статус корабля (fail-forward: эвакуация — не жёсткая смерть).</summary>
public enum ShipStatus
{
    /// <summary>Норма.</summary>
    Operational = 0,

    /// <summary>Повреждён.</summary>
    Damaged = 1,

    /// <summary>Критическое состояние.</summary>
    Critical = 2,

    /// <summary>Отдан приказ об эвакуации (новые бедствия не запускаются, ремонт возможен).</summary>
    Evacuated = 3,
}
