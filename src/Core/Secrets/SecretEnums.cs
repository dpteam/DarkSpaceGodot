namespace DarkSpace.Core.Secrets;

/// <summary>
/// Вид секретной системы: закрытый мир, о котором нет открытых карт и записей реестра.
/// </summary>
public enum SecretSystemKind
{
    /// <summary>«Солнечная система»: Солнце, Земля, Луна, планеты и пояс астероидов.</summary>
    SolarSystem = 0,

    /// <summary>Система Архитектора «Рай»: храмы, сады, стражи и покой.</summary>
    ArchitectParadise = 1,

    /// <summary>«Голос в центре галактики»: одноразовый разговор у ядра.</summary>
    GalacticCoreVoice = 2,

    /// <summary>«Кузня Архитектора»: закрытая мастерская и инструменты.</summary>
    ArchitectForge = 3,

    /// <summary>«Хранилище семян»: склад генетических архивов погибших миров.</summary>
    SeedVault = 4,

    /// <summary>«Флот-призрак»: дрейфующие корабли без экипажа и без объяснений.</summary>
    GhostFleet = 5,
}

/// <summary>
/// Условия входа в секретную систему (флаги). Все выставленные условия должны выполниться
/// одновременно, кроме читерского флага: он открывает вход целиком, если это разрешено правилом.
/// </summary>
[Flags]
public enum SecretAccessGateKind
{
    /// <summary>Условий нет: система открыта всякому, кто её нашёл.</summary>
    None = 0,

    /// <summary>Нужны слухи: минимум <see cref="SecretAccessRule.RequiredRumors"/> услышанных подсказок.</summary>
    Rumors = 1,

    /// <summary>Нужны координаты: без точного адреса вход не открывается.</summary>
    Coordinates = 2,

    /// <summary>Нужен завершённый квест <see cref="SecretAccessRule.RequiredQuestId"/>.</summary>
    Quest = 4,

    /// <summary>Нужен предмет <see cref="SecretAccessRule.RequiredItemId"/> в трюме.</summary>
    Item = 8,

    /// <summary>Нужен ранг не ниже <see cref="SecretAccessRule.RequiredRank"/>.</summary>
    Rank = 16,

    /// <summary>Вход открывается читерским/отладочным флагом (песочница).</summary>
    CheatFlag = 32,
}

/// <summary>
/// Причина отказа во входе в секретную систему. Значение <see cref="None"/> означает успех.
/// </summary>
public enum SecretAccessRefusal
{
    /// <summary>Отказа нет: вход разрешён.</summary>
    None = 0,

    /// <summary>Некорректный запрос: нет определения или состояния.</summary>
    InvalidRequest = 1,

    /// <summary>Секрет с таким идентификатором неизвестен каталогу.</summary>
    UnknownSecret = 2,

    /// <summary>Система исчезла: вход закрыт навсегда.</summary>
    SystemVanished = 3,

    /// <summary>Система уже израсходована: одноразовый вход закрыт.</summary>
    AlreadyConsumed = 4,

    /// <summary>Кулдаун повторного входа ещё не истёк.</summary>
    CooldownActive = 5,

    /// <summary>Нет координат: адрес системы неизвестен.</summary>
    CoordinatesUnknown = 6,

    /// <summary>Недостаточно слухов для входа.</summary>
    RumorsInsufficient = 7,

    /// <summary>Квест входа не завершён.</summary>
    QuestIncomplete = 8,

    /// <summary>Нет нужного предмета.</summary>
    ItemMissing = 9,

    /// <summary>Ранг ниже требуемого.</summary>
    RankTooLow = 10,

    /// <summary>Читерский флаг запрещён правилом системы.</summary>
    CheatNotAllowed = 11,
}

/// <summary>
/// Каналы, от которых секретная система скрыта (флаги). <see cref="All"/> — система невидима
/// ни на карте, ни сканером, ни в навигационных таблицах, ни в реестре открытий.
/// </summary>
[Flags]
public enum SecretConcealment
{
    /// <summary>Ничего не скрыто.</summary>
    None = 0,

    /// <summary>Скрыта на карте мироздания.</summary>
    Map = 1,

    /// <summary>Не даёт отметки на сканере и в дальнем обзоре.</summary>
    Scanner = 2,

    /// <summary>Отсутствует в навигационных таблицах и автопрокладке.</summary>
    Charts = 4,

    /// <summary>Не попадает в реестр открытий и статистику.</summary>
    Registry = 8,

    /// <summary>Скрыта от всех каналов.</summary>
    All = Map | Scanner | Charts | Registry,
}

/// <summary>
/// Доступность секретной системы после событий: открыта, израсходована, изменена или исчезла.
/// </summary>
public enum SecretAvailability
{
    /// <summary>Доступна в обычном виде.</summary>
    Available = 0,

    /// <summary>Одноразовое событие проведено: повторный вход закрыт.</summary>
    Consumed = 1,

    /// <summary>Система изменена: тела разрушены или терраформированы.</summary>
    Altered = 2,

    /// <summary>Система исчезла: вход закрыт навсегда.</summary>
    Vanished = 3,
}

/// <summary>
/// Вид тела внутри секретной системы: от звезды и планеты до храма, сада и стража.
/// </summary>
public enum SecretBodyKind
{
    /// <summary>Звезда системы.</summary>
    Star = 0,

    /// <summary>Планета.</summary>
    Planet = 1,

    /// <summary>Луна или спутник.</summary>
    Moon = 2,

    /// <summary>Карликовая планета.</summary>
    DwarfPlanet = 3,

    /// <summary>Пояс астероидов или обломков.</summary>
    AsteroidBelt = 4,

    /// <summary>Газовый гигант.</summary>
    GasGiant = 5,

    /// <summary>Храм или святилище.</summary>
    Temple = 6,

    /// <summary>Сад, оранжерея или парк.</summary>
    Garden = 7,

    /// <summary>Врата или проход, ведущий внутрь.</summary>
    Gate = 8,

    /// <summary>Страж: испытание входа и охрана покоя.</summary>
    Guardian = 9,

    /// <summary>Архив, мастерская или хранилище знаний.</summary>
    Archive = 10,
}

/// <summary>
/// Правила защиты тела (флаги): можно ли разрушать и терраформировать и чем это оборачивается.
/// </summary>
[Flags]
public enum SecretBodyProtection
{
    /// <summary>Особой защиты нет.</summary>
    None = 0,

    /// <summary>Разрушение запрещено: попытка отклоняется.</summary>
    CannotDestroy = 1,

    /// <summary>Терраформинг запрещён: попытка отклоняется.</summary>
    CannotTerraform = 2,

    /// <summary>Разрушение разрешено, но влечёт последствия.</summary>
    DestructionConsequence = 4,

    /// <summary>Терраформинг разрешён, но влечёт последствия.</summary>
    TerraformConsequence = 8,

    /// <summary>Тело священно: любое вмешательство оскорбляет верующих.</summary>
    Sacred = 16,
}

/// <summary>
/// Вид последствия разрушения, терраформинга или осквернения секретной системы (флаги).
/// </summary>
[Flags]
public enum SecretConsequenceKind
{
    /// <summary>Последствий нет.</summary>
    None = 0,

    /// <summary>Падение репутации у рас и фракций.</summary>
    ReputationLoss = 1,

    /// <summary>Гнев религиозных организаций и Храма.</summary>
    ReligionOutrage = 2,

    /// <summary>Рост розыска.</summary>
    Wanted = 4,

    /// <summary>Враждебность рас: от холодности до войны.</summary>
    RaceHostility = 8,

    /// <summary>Разблокировка достижения (в том числе мрачного).</summary>
    Achievement = 16,

    /// <summary>Потеря лута и награды.</summary>
    LossOfLoot = 32,

    /// <summary>Система разрушена: тела уничтожены.</summary>
    SystemDestroyed = 64,

    /// <summary>Система терраформирована: облик тел изменён.</summary>
    SystemTerraformed = 128,

    /// <summary>Открывается фрагмент лора.</summary>
    Lore = 256,

    /// <summary>Ответная акция: блокада, охота, война.</summary>
    FactionWar = 512,
}

/// <summary>
/// Вид уникальной награды за секретную систему.
/// </summary>
public enum SecretRewardKind
{
    /// <summary>Кредиты.</summary>
    Credits = 0,

    /// <summary>Артефакт из каталога лута.</summary>
    Artifact = 1,

    /// <summary>Инструмент из каталога лута.</summary>
    Tool = 2,

    /// <summary>Реликвия из каталога лута.</summary>
    Relic = 3,

    /// <summary>Фрагмент лора.</summary>
    Lore = 4,

    /// <summary>Достижение (идентификатор для модуля наград).</summary>
    Achievement = 5,

    /// <summary>Координаты другой секретной системы.</summary>
    Coordinates = 6,

    /// <summary>Изменение репутации.</summary>
    Reputation = 7,

    /// <summary>Разблокировка доступа или сервиса.</summary>
    Unlock = 8,
}

/// <summary>
/// Вид уникального лута секретной системы.
/// </summary>
public enum SecretLootKind
{
    /// <summary>Артефакт: уникальная находка, часто единственная в мире.</summary>
    Artifact = 0,

    /// <summary>Ресурс: редкое сырьё, которое можно добывать повторно.</summary>
    Resource = 1,

    /// <summary>Инструмент: меняет поверхность, атмосферу или корабль.</summary>
    Tool = 2,

    /// <summary>Реликвия: предмет культа, ценный для верующих.</summary>
    Relic = 3,

    /// <summary>Данные: записи, карты и фрагменты архивов.</summary>
    Data = 4,
}

/// <summary>
/// Вид особого события секретной системы.
/// </summary>
public enum SecretEventKind
{
    /// <summary>Разговор в центре галактики.</summary>
    GalacticCoreConversation = 0,

    /// <summary>Откровение Архитектора.</summary>
    ArchitectRevelation = 1,

    /// <summary>Испытание стражей входа.</summary>
    GuardianTrial = 2,

    /// <summary>Суд Храма над пришедшим.</summary>
    TempleJudgement = 3,

    /// <summary>Цветение сада: сезонное чудо.</summary>
    GardenBloom = 4,

    /// <summary>Затмение над колыбелью человечества.</summary>
    EclipseVigil = 5,

    /// <summary>Возвращение домой: узнавание родного мира.</summary>
    Homecoming = 6,

    /// <summary>Передача: сигнал, послание или предупреждение.</summary>
    Transmission = 7,
}

/// <summary>
/// Связь секретной системы с существующими подсистемами мира (Храм, «Тихий груз», сектанты,
/// переводчики, закон, религия, Архитектор).
/// </summary>
public enum SecretTieKind
{
    /// <summary>Храм и религиозные организации.</summary>
    Temple = 0,

    /// <summary>«Тихий груз» и связанные обряды.</summary>
    QuietCargo = 1,

    /// <summary>Сектанты у центра галактики.</summary>
    Sectants = 2,

    /// <summary>Переводчики и работа с чужими языками.</summary>
    Translators = 3,

    /// <summary>Религия как система веры и репутации.</summary>
    Religion = 4,

    /// <summary>Закон, розыск и наказание.</summary>
    Law = 5,

    /// <summary>Архитектор как фигура лора.</summary>
    Architect = 6,
}

/// <summary>
/// Статус загрузки состояния секретных систем из JSON.
/// </summary>
public enum SecretSystemStateLoadStatus
{
    /// <summary>Загружено без исправлений.</summary>
    Ok = 0,

    /// <summary>Загружено с клампами и отброшенными записями.</summary>
    Repaired = 1,

    /// <summary>Данных не было — создано пустое состояние.</summary>
    Empty = 2,

    /// <summary>JSON повреждён.</summary>
    Corrupt = 3,
}
