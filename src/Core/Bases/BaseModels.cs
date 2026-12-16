using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Bases;

/// <summary>Результат операции с базой: успех/отказ, код причины и русский текст.</summary>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (<see cref="BaseErrorCode.None"/> при успехе).</param>
/// <param name="Message">Текст причины отказа (пустой при успехе).</param>
/// <param name="SlotIndex">Затронутый слот или −1.</param>
/// <param name="ItemId">Затронутый предмет или −1.</param>
/// <param name="Count">Затронутое количество.</param>
public sealed record BaseResult(
    bool Success,
    BaseErrorCode Code,
    string Message,
    int SlotIndex = -1,
    int ItemId = -1,
    int Count = 0)
{
    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="slotIndex">Затронутый слот или −1.</param>
    /// <param name="itemId">Затронутый предмет или −1.</param>
    /// <param name="count">Затронутое количество.</param>
    public static BaseResult Ok(int slotIndex = -1, int itemId = -1, int count = 0)
        => new(true, BaseErrorCode.None, string.Empty, slotIndex, itemId, count);

    /// <summary>Создаёт отказ с кодом и русским текстом причины.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Текст причины.</param>
    public static BaseResult Fail(BaseErrorCode code, string message)
        => new(false, code, message);
}

/// <summary>Русские тексты сообщений и отказов модуля баз.</summary>
public static class BaseMessages
{
    /// <summary>Русское название типа площадки в предложном падеже.</summary>
    /// <param name="kind">Тип площадки.</param>
    public static string SiteKindName(BaseSiteKind kind) => kind switch
    {
        BaseSiteKind.Orbital => "орбита",
        BaseSiteKind.Asteroid => "астероид",
        BaseSiteKind.Lagrange => "точка Лагранжа",
        BaseSiteKind.Planetary => "планета",
        BaseSiteKind.Star => "звезда",
        _ => "неизвестная площадка",
    };

    /// <summary>Имя базы по умолчанию (детерминированное от ключа площадки).</summary>
    /// <param name="site">Площадка.</param>
    public static string DefaultBaseName(BaseSite site)
        => string.Create(CultureInfo.InvariantCulture, $"База {site.SiteKey & 0xFFFFFFu:X6}");

    /// <summary>Отказ «на площадке нельзя строить».</summary>
    public static string SiteNotAllowed(string reason)
        => string.IsNullOrWhiteSpace(reason) ? "На этой площадке строить базу нельзя." : reason;

    /// <summary>Отказ «неизвестный модуль».</summary>
    public static string UnknownModule(BaseModuleType type, int tier)
        => $"Неизвестный модуль: {type} тира {tier}.";

    /// <summary>Отказ «модуль несовместим с площадкой».</summary>
    public static string ModuleIncompatible(BaseModuleDefinition definition, BaseSiteKind kind)
        => $"Модуль «{definition.Name}» нельзя построить на площадке ({SiteKindName(kind)}).";

    /// <summary>Отказ «достигнут лимит модулей типа».</summary>
    public static string ModuleLimitReached(BaseModuleType type, int max)
        => string.Create(CultureInfo.InvariantCulture, $"Достигнут лимит модулей типа {type}: не больше {max} на базе.");

    /// <summary>Отказ «очередь строительства заполнена».</summary>
    public static string QueueFull(int max)
        => string.Create(CultureInfo.InvariantCulture, $"Очередь строительства заполнена (максимум {max}).");

    /// <summary>Отказ «не хватает ресурсов».</summary>
    public static string InsufficientResources(BaseModuleDefinition definition, string detail)
        => $"Не хватает ресурсов для «{definition.Name}»: {detail}.";

    /// <summary>Отказ «слот занят».</summary>
    public static string SlotOccupied(int slotIndex)
        => string.Create(CultureInfo.InvariantCulture, $"Слот {slotIndex} уже занят модулем.");

    /// <summary>Отказ «слот вне диапазона».</summary>
    public static string SlotOutOfRange(int slotIndex, int slotCount)
        => string.Create(CultureInfo.InvariantCulture, $"Слот {slotIndex} вне диапазона (0..{slotCount - 1}).");

    /// <summary>Отказ «слот пуст».</summary>
    public static string SlotEmpty(int slotIndex)
        => string.Create(CultureInfo.InvariantCulture, $"Слот {slotIndex} пуст.");

    /// <summary>Отказ «слот занят стройкой или апгрейдом».</summary>
    public static string ModuleBusy(int slotIndex)
        => string.Create(CultureInfo.InvariantCulture, $"Слот {slotIndex} занят строительством или апгрейдом.");

    /// <summary>Отказ «модуль ещё строится».</summary>
    public static string ModuleUnderConstruction(int slotIndex)
        => string.Create(CultureInfo.InvariantCulture, $"Модуль в слоте {slotIndex} ещё строится.");

    /// <summary>Отказ «достигнут максимальный тир».</summary>
    public static string MaxTierReached(BaseModuleDefinition definition)
        => $"Модуль «{definition.Name}» уже максимального тира.";

    /// <summary>Отказ «модуль не повреждён».</summary>
    public static string NotDamaged(int slotIndex)
        => string.Create(CultureInfo.InvariantCulture, $"Модуль в слоте {slotIndex} не повреждён.");

    /// <summary>Отказ «нет работающего ангара».</summary>
    public const string HangarUnavailable = "Нужен построенный ангар с питанием.";

    /// <summary>Отказ «нет работающего фабрикатора».</summary>
    public const string FabricatorUnavailable = "Нужен построенный фабрикатор с питанием.";

    /// <summary>Отказ «неизвестный рецепт».</summary>
    public static string UnknownRecipe(string recipeId)
        => $"Неизвестный рецепт: «{recipeId}».";

    /// <summary>Отказ «не хватает ингредиентов».</summary>
    public static string MissingIngredients(string name, string detail)
        => $"Не хватает ресурсов для «{name}»: {detail}.";

    /// <summary>Отказ «результат не помещается на склад».</summary>
    public static string CraftOutputNoRoom(string name, string detail)
        => $"Не хватает места на складе для «{name}»: {detail}";

    /// <summary>Отказ «склад переполнен».</summary>
    public static string StorageFull(string detail)
        => $"Склад базы переполнен: {detail}";

    /// <summary>Отказ «база уже есть».</summary>
    public static string BaseExists(ulong siteKey)
        => string.Create(CultureInfo.InvariantCulture, $"База на площадке {siteKey} уже зарегистрирована.");

    /// <summary>Отказ «база не найдена».</summary>
    public static string BaseNotFound(ulong siteKey)
        => string.Create(CultureInfo.InvariantCulture, $"База на площадке {siteKey} не найдена.");

    /// <summary>Отказ «некорректный параметр».</summary>
    public const string InvalidParameter = "Некорректный параметр операции.";

    /// <summary>Отказ «некорректное количество».</summary>
    public const string InvalidCount = "Некорректное количество.";

    /// <summary>Отказ «неизвестный предмет».</summary>
    public static string UnknownItem(int itemId)
        => string.Create(CultureInfo.InvariantCulture, $"Неизвестный предмет id={itemId}.");

    /// <summary>Отказ «недостаточно предметов».</summary>
    public const string NotEnoughItems = "В источнике недостаточно предметов.";

    /// <summary>Отказ «показатель уже на максимуме».</summary>
    public static string AlreadyAtMaximum(string what) => $"{what}: уже на максимуме.";

    /// <summary>Отказ «бак ангара полон».</summary>
    public const string FuelTankFull = "Бак ангара уже полон.";

    /// <summary>Отказ «бак корабля полон».</summary>
    public const string ShipTankFull = "Бак корабля уже полон.";

    /// <summary>Отказ «в ангаре нет топлива».</summary>
    public const string NoFuelInHangar = "В ангаре нет топлива.";

    /// <summary>Отказ «некорректное число тиков».</summary>
    public const string InvalidTicks = "Число тиков должно быть положительным.";

    /// <summary>Отказ «некорректный урон».</summary>
    public const string InvalidDamage = "Урон должен быть конечным положительным числом.";

    /// <summary>Отказ «нет целей для урона».</summary>
    public const string NoDamageTargets = "На базе нет построенных модулей, по которым можно ударить.";

    /// <summary>Отказ «некорректный идентификатор участника».</summary>
    public const string InvalidContributor = "Идентификатор участника должен быть неотрицательным.";
}

/// <summary>Вклад одного участника в совместную стройку базы (без сети).</summary>
public sealed class BaseContributor
{
    /// <summary>Абстрактный идентификатор участника (например, индекс игрока).</summary>
    public int ContributorId { get; internal set; }

    /// <summary>Суммарно внесено предметов на склад базы.</summary>
    public int ItemsContributed { get; internal set; }

    /// <summary>Суммарная зачётная стоимость внесённого (по базовой стоимости предметов).</summary>
    public double ValueCredited { get; internal set; }
}

/// <summary>Модуль, установленный в слоте базы.</summary>
public sealed class BaseModuleState
{
    /// <summary>Индекс слота на участке.</summary>
    public int SlotIndex { get; internal set; }

    /// <summary>Тип модуля.</summary>
    public BaseModuleType Type { get; internal set; }

    /// <summary>Текущий тир 1..3.</summary>
    public int Tier { get; internal set; }

    /// <summary>Состояние модуля.</summary>
    public BaseModuleStatus Status { get; internal set; }

    /// <summary>Включён ли модуль (выключенный не потребляет и не производит).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Текущая прочность 0..MaxDurability.</summary>
    public double Durability { get; internal set; }

    /// <summary>Накопленный прогресс постройки в тиках.</summary>
    public int BuildProgressTicks { get; internal set; }

    /// <summary>Требуемое время постройки в тиках (с учётом площадки).</summary>
    public int BuildTicksRequired { get; internal set; }

    /// <summary>Целевой тир апгрейда (0 — апгрейд не идёт).</summary>
    public int UpgradeTier { get; internal set; }

    /// <summary>Накопленный прогресс апгрейда в тиках.</summary>
    public int UpgradeProgressTicks { get; internal set; }

    /// <summary>Требуемое время апгрейда в тиках (0 — апгрейд не идёт).</summary>
    public int UpgradeTicksRequired { get; internal set; }

    /// <summary>Счётчик рабочих тиков текущего цикла добычи/производства/топлива.</summary>
    public int WorkTicks { get; internal set; }

    /// <summary>Число завершённых рабочих циклов (для производных сидов добычи).</summary>
    public int CycleCount { get; internal set; }

    /// <summary>Есть ли сейчас питание (пересчитывается энергобалансом).</summary>
    public bool Powered { get; internal set; }

    /// <summary>Определение текущего типа и тира.</summary>
    public BaseModuleDefinition Definition => BaseCatalog.Get(Type, Tier);

    /// <summary>Идёт ли постройка модуля.</summary>
    public bool IsUnderConstruction => Status == BaseModuleStatus.UnderConstruction;

    /// <summary>Разрушен ли модуль.</summary>
    public bool IsDestroyed => Status == BaseModuleStatus.Destroyed;

    /// <summary>Работает ли модуль прямо сейчас (построен, включён и получает питание).</summary>
    public bool IsActive => Status == BaseModuleStatus.Operational && Enabled && Powered;
}

/// <summary>Задание в очереди строительства/апгрейда базы.</summary>
public sealed class BaseWorkOrder
{
    /// <summary>Вид задания.</summary>
    public BaseWorkOrderKind Kind { get; internal set; }

    /// <summary>Индекс слота.</summary>
    public int SlotIndex { get; internal set; }

    /// <summary>Тип модуля.</summary>
    public BaseModuleType Type { get; internal set; }

    /// <summary>Целевой тир (для постройки — тир модуля, для апгрейда — новый тир).</summary>
    public int TargetTier { get; internal set; }

    /// <summary>Накопленный прогресс в тиках.</summary>
    public int ProgressTicks { get; internal set; }

    /// <summary>Требуемое время в тиках.</summary>
    public int RequiredTicks { get; internal set; }
}

/// <summary>Состояние базы: площадка, модули, склад, очередь, экипаж и вклад участников.</summary>
public sealed class BaseState
{
    private readonly BaseModuleState?[] _modules;
    private readonly List<BaseWorkOrder> _buildQueue = new();
    private readonly List<BaseContributor> _contributors = new();

    internal BaseState(BaseSite site, string name, int initialPopulation)
    {
        Site = site;
        Name = name;
        _modules = new BaseModuleState?[site.SlotCount];
        Stockpile = new ItemContainer(StorageKind.ShipHold, BaseSystem.DefaultStockpileSlots, BaseSystem.DefaultStockpileWeightKg);
        Population = Math.Clamp(initialPopulation, 0, BaseSystem.MaxPopulation);
        Morale = BaseSystem.InitialMorale;
    }

    /// <summary>Площадка базы.</summary>
    public BaseSite Site { get; }

    /// <summary>Название базы.</summary>
    public string Name { get; internal set; }

    /// <summary>Склад базы (контейнер предметов инвентаря).</summary>
    public ItemContainer Stockpile { get; internal set; }

    /// <summary>Модули по слотам участка; пустой слот — <see langword="null"/>.</summary>
    public IReadOnlyList<BaseModuleState?> Modules => _modules;

    /// <summary>Очередь строительства/апгрейда (первый элемент выполняется первым).</summary>
    public IReadOnlyList<BaseWorkOrder> BuildQueue => _buildQueue;

    /// <summary>Вклады участников совместной стройки, отсортированные по идентификатору.</summary>
    public IReadOnlyList<BaseContributor> Contributors => _contributors;

    /// <summary>Прошедшее число тиков симуляции базы.</summary>
    public int TickCount { get; internal set; }

    /// <summary>Текущее население/экипаж базы.</summary>
    public int Population { get; internal set; }

    /// <summary>Мораль/настроение экипажа 0..100.</summary>
    public double Morale { get; internal set; }

    /// <summary>Запас топлива в баках ангаров, ед.</summary>
    public double Fuel { get; internal set; }

    /// <summary>Текущий заряд щита базы, ед.</summary>
    public double ShieldCharge { get; internal set; }

    /// <summary>Накопленный прогресс роста населения в тиках.</summary>
    public int GrowthProgressTicks { get; internal set; }

    /// <summary>Таймер цикла питания экипажа в тиках.</summary>
    public int RationTimerTicks { get; internal set; }

    internal BaseModuleState?[] ModuleArray => _modules;

    internal List<BaseWorkOrder> QueueList => _buildQueue;

    internal List<BaseContributor> ContributorList => _contributors;

    /// <summary>Возвращает модуль в слоте или <see langword="null"/> (без исключения для неверного индекса).</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    public BaseModuleState? GetModule(int slotIndex)
    {
        if ((uint)slotIndex >= (uint)_modules.Length)
        {
            return null;
        }

        return _modules[slotIndex];
    }

    /// <summary>Считает модули указанного типа.</summary>
    /// <param name="type">Тип модуля.</param>
    /// <param name="includeDestroyed">Учитывать ли разрушенные модули.</param>
    /// <param name="includeUnderConstruction">Учитывать ли строящиеся модули.</param>
    public int CountModules(BaseModuleType type, bool includeDestroyed = false, bool includeUnderConstruction = true)
    {
        int count = 0;
        for (int i = 0; i < _modules.Length; i++)
        {
            BaseModuleState? module = _modules[i];
            if (module is null || module.Type != type)
            {
                continue;
            }

            if (!includeDestroyed && module.Status == BaseModuleStatus.Destroyed)
            {
                continue;
            }

            if (!includeUnderConstruction && module.Status == BaseModuleStatus.UnderConstruction)
            {
                continue;
            }

            count++;
        }

        return count;
    }
}

/// <summary>Отчёт энергобаланса базы за пересчёт.</summary>
/// <param name="Generated">Выработано энергии (с КПД площадки).</param>
/// <param name="Demand">Суммарная потребность включённых потребителей.</param>
/// <param name="Consumed">Фактически распределено энергии.</param>
/// <param name="Surplus">Свободный остаток энергии (≥ 0).</param>
/// <param name="Deficit">Дефицит энергии (≥ 0).</param>
/// <param name="UnpoweredSlots">Слоты потребителей, оставшихся без питания (по возрастанию).</param>
public sealed record BasePowerReport(
    double Generated,
    double Demand,
    double Consumed,
    double Surplus,
    double Deficit,
    IReadOnlyList<int> UnpoweredSlots);

/// <summary>Изменение количества предмета на складе за операцию/тик.</summary>
/// <param name="ItemId">Идентификатор предмета.</param>
/// <param name="Count">Количество.</param>
public sealed record BaseItemFlow(int ItemId, int Count);

/// <summary>Итог выполнения тиков базы.</summary>
/// <param name="Valid">Выполнен ли тик (false при некорректных аргументах).</param>
/// <param name="Message">Русское сообщение (пусто при успехе).</param>
/// <param name="TicksProcessed">Сколько тиков обработано.</param>
/// <param name="TickNumber">Номер последнего обработанного тика.</param>
/// <param name="Power">Итоговый энергобаланс.</param>
/// <param name="Mined">Добытые ресурсы (агрегировано, по возрастанию id).</param>
/// <param name="Produced">Произведённые ресурсы (агрегировано, по возрастанию id).</param>
/// <param name="Consumed">Израсходованные ресурсы склада (агрегировано, по возрастанию id).</param>
/// <param name="CompletedSlots">Слоты, где завершилась постройка или апгрейд.</param>
/// <param name="ConstructionsCompleted">Число завершённых построек.</param>
/// <param name="UpgradesCompleted">Число завершённых апгрейдов.</param>
/// <param name="OverflowItemsLost">Сколько единиц продукции не поместилось на склад.</param>
/// <param name="RationShortages">Число циклов с нехваткой еды/воды.</param>
/// <param name="Population">Население после тиков.</param>
/// <param name="Morale">Мораль после тиков.</param>
/// <param name="MaxCrew">Вместимость экипажа после тиков.</param>
/// <param name="Comfort">Комфорт базы после тиков.</param>
public sealed record BaseTickResult(
    bool Valid,
    string Message,
    int TicksProcessed,
    int TickNumber,
    BasePowerReport Power,
    IReadOnlyList<BaseItemFlow> Mined,
    IReadOnlyList<BaseItemFlow> Produced,
    IReadOnlyList<BaseItemFlow> Consumed,
    IReadOnlyList<int> CompletedSlots,
    int ConstructionsCompleted,
    int UpgradesCompleted,
    int OverflowItemsLost,
    int RationShortages,
    int Population,
    double Morale,
    int MaxCrew,
    double Comfort)
{
    /// <summary>Создаёт недействительный результат тика с сообщением.</summary>
    /// <param name="message">Русское сообщение.</param>
    public static BaseTickResult Invalid(string message) => new(
        false,
        message,
        0,
        0,
        new BasePowerReport(0, 0, 0, 0, 0, Array.Empty<int>()),
        Array.Empty<BaseItemFlow>(),
        Array.Empty<BaseItemFlow>(),
        Array.Empty<BaseItemFlow>(),
        Array.Empty<int>(),
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0);
}

/// <summary>Итог урона по базе.</summary>
/// <param name="Valid">Был ли урон применён (false при некорректных данных/отсутствии целей).</param>
/// <param name="Message">Русское сообщение (пусто при успехе).</param>
/// <param name="IncomingDamage">Входящий урон.</param>
/// <param name="AbsorbedByDefense">Урон, срезанный защитным рейтингом.</param>
/// <param name="AbsorbedByShield">Урон, поглощённый щитом.</param>
/// <param name="AppliedToModules">Урон, дошедший до модулей.</param>
/// <param name="ModulesDestroyed">Сколько модулей разрушено этим ударом.</param>
/// <param name="DamagedSlots">Слоты повреждённых модулей.</param>
public sealed record BaseDamageResult(
    bool Valid,
    string Message,
    double IncomingDamage,
    double AbsorbedByDefense,
    double AbsorbedByShield,
    double AppliedToModules,
    int ModulesDestroyed,
    IReadOnlyList<int> DamagedSlots);

/// <summary>Итог заправки корабля из ангара базы.</summary>
/// <param name="Success">Успешна ли заправка.</param>
/// <param name="Message">Русское сообщение (пусто при успехе).</param>
/// <param name="FuelAdded">Сколько топлива передано кораблю.</param>
/// <param name="ShipFuel">Топливо корабля после заправки.</param>
/// <param name="BaseFuelRemaining">Остаток топлива в ангаре.</param>
/// <param name="BaseFuelCapacity">Ёмкость бака ангара.</param>
public sealed record BaseRefuelResult(
    bool Success,
    string Message,
    double FuelAdded,
    double ShipFuel,
    double BaseFuelRemaining,
    double BaseFuelCapacity);

/// <summary>Сводка по причалу/ангару базы.</summary>
/// <param name="HasDock">Есть ли работающий ангар с питанием.</param>
/// <param name="DockCapacity">Суммарная вместимость доков.</param>
/// <param name="ShipRepairPerTick">Суммарный ремонт корпуса корабля за тик.</param>
/// <param name="FuelCapacity">Ёмкость топливных баков.</param>
/// <param name="FuelStored">Текущий запас топлива.</param>
/// <param name="FuelPerCycle">Выработка топлива из льда за цикл (суммарно).</param>
public sealed record BaseDockInfo(
    bool HasDock,
    int DockCapacity,
    double ShipRepairPerTick,
    double FuelCapacity,
    double FuelStored,
    double FuelPerCycle);

/// <summary>Сводка состояния и характеристик базы.</summary>
/// <param name="ModuleCount">Всего модулей (включая строящиеся и разрушенные).</param>
/// <param name="OperationalModules">Работоспособных модулей.</param>
/// <param name="ActiveModules">Работающих прямо сейчас (с питанием).</param>
/// <param name="UnpoweredModules">Включённых потребителей без питания.</param>
/// <param name="UnderConstructionModules">Строящихся модулей.</param>
/// <param name="DestroyedModules">Разрушенных модулей.</param>
/// <param name="MaxCrew">Вместимость экипажа (по активным жилым блокам).</param>
/// <param name="Population">Население.</param>
/// <param name="Comfort">Комфорт базы 0..100.</param>
/// <param name="Morale">Мораль 0..100.</param>
/// <param name="PowerGenerated">Выработка энергии.</param>
/// <param name="PowerDemand">Потребность в энергии.</param>
/// <param name="PowerDeficit">Дефицит энергии.</param>
/// <param name="DefenseRating">Защитный рейтинг (с бонусом площадки).</param>
/// <param name="ShieldCapacity">Ёмкость щита.</param>
/// <param name="ShieldCharge">Текущий заряд щита.</param>
/// <param name="SensorRangeKm">Максимальная дальность сенсора, км.</param>
/// <param name="StorageSlots">Слотов склада.</param>
/// <param name="StorageWeightKg">Лимит веса склада, кг.</param>
/// <param name="FuelCapacity">Ёмкость топливных баков.</param>
/// <param name="FuelStored">Запас топлива.</param>
/// <param name="HasPoweredFabricator">Есть ли работающий фабрикатор.</param>
/// <param name="HasPoweredHangar">Есть ли работающий ангар.</param>
/// <param name="HasPoweredDrill">Есть ли работающая буровая.</param>
public sealed record BaseStatsSummary(
    int ModuleCount,
    int OperationalModules,
    int ActiveModules,
    int UnpoweredModules,
    int UnderConstructionModules,
    int DestroyedModules,
    int MaxCrew,
    int Population,
    double Comfort,
    double Morale,
    double PowerGenerated,
    double PowerDemand,
    double PowerDeficit,
    double DefenseRating,
    double ShieldCapacity,
    double ShieldCharge,
    double SensorRangeKm,
    int StorageSlots,
    double StorageWeightKg,
    double FuelCapacity,
    double FuelStored,
    bool HasPoweredFabricator,
    bool HasPoweredHangar,
    bool HasPoweredDrill);
