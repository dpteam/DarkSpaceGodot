using System;
using System.Collections.Generic;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Bases;

/// <summary>Статья стоимости модуля в ресурсах инвентаря.</summary>
/// <param name="ItemId">Идентификатор предмета из <see cref="ItemDefs"/>.</param>
/// <param name="Count">Количество единиц (больше 0).</param>
public sealed record BaseResourceCost(int ItemId, int Count);

/// <summary>
/// Определение модуля базы конкретного типа и тира (1..3).
/// </summary>
/// <remarks>
/// Все числовые параметры детерминированы и заданы статически; стоимость ссылается на предметы
/// <see cref="ItemDefs"/>. Неиспользуемые для типа поля равны 0 (или пустой строке/списку).
/// </remarks>
public sealed record BaseModuleDefinition
{
    /// <summary>Стабильный строковый идентификатор определения (например, <c>generator-mk1</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Тип модуля.</summary>
    public required BaseModuleType Type { get; init; }

    /// <summary>Тир модуля 1..3.</summary>
    public required int Tier { get; init; }

    /// <summary>Русское название модуля.</summary>
    public required string Name { get; init; }

    /// <summary>Краткое описание назначения.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Базовое время постройки/апгрейда в тиках (до множителя площадки).</summary>
    public required int BuildTicks { get; init; }

    /// <summary>Максимальная прочность модуля.</summary>
    public required int MaxDurability { get; init; }

    /// <summary>Выработка энергии за тик (для генераторов).</summary>
    public double PowerOutput { get; init; }

    /// <summary>Потребление энергии за тик (для потребителей).</summary>
    public double PowerConsumption { get; init; }

    /// <summary>Дополнительные слоты склада базы (для складов).</summary>
    public int StorageSlots { get; init; }

    /// <summary>Дополнительный вес склада базы, кг (для складов).</summary>
    public double StorageWeightKg { get; init; }

    /// <summary>Вместимость экипажа (для жилых блоков).</summary>
    public int CrewCapacity { get; init; }

    /// <summary>Добавка к комфорту базы 0..100 (жильё, медотсек, оранжерея).</summary>
    public double Comfort { get; init; }

    /// <summary>Вклад в защитный рейтинг базы (для модулей защиты).</summary>
    public double DefenseRating { get; init; }

    /// <summary>Ёмкость щита базы (для модулей защиты).</summary>
    public double ShieldCapacity { get; init; }

    /// <summary>Дальность сенсора/связи, км (для сенсоров).</summary>
    public double SensorRangeKm { get; init; }

    /// <summary>Единиц добычи за цикл на единицу богатства (для буровых).</summary>
    public int MiningUnitsPerCycle { get; init; }

    /// <summary>Период цикла добычи в тиках.</summary>
    public int MiningPeriodTicks { get; init; }

    /// <summary>Идентификатор производимого предмета (для оранжереи), −1 — не производит.</summary>
    public int ProductionItemId { get; init; } = -1;

    /// <summary>Единиц продукции за цикл (для оранжереи).</summary>
    public int ProductionUnitsPerCycle { get; init; }

    /// <summary>Период производственного цикла в тиках.</summary>
    public int ProductionPeriodTicks { get; init; }

    /// <summary>Вместимость доков (кораблей) ангара.</summary>
    public int DockCapacity { get; init; }

    /// <summary>Ёмкость топливного бака ангара, ед.</summary>
    public double FuelCapacity { get; init; }

    /// <summary>Топливо, вырабатываемое из 1 льда за цикл ангара, ед.</summary>
    public double FuelPerCycle { get; init; }

    /// <summary>Ремонт корпуса корабля в доке за тик (данные для будущей интеграции).</summary>
    public double ShipRepairPerTick { get; init; }

    /// <summary>Максимум модулей этого типа на одной базе.</summary>
    public required int MaxPerBase { get; init; }

    /// <summary>Совместимые типы площадок.</summary>
    public required BaseSiteKindFlags AllowedKinds { get; init; }

    /// <summary>Стоимость постройки/апгрейда в ресурсах инвентаря.</summary>
    public required IReadOnlyList<BaseResourceCost> Cost { get; init; }
}

/// <summary>Каталог модулей баз: 10 типов × 3 тира, стоимость, мощности, лимиты и совместимость.</summary>
public static class BaseCatalog
{
    /// <summary>Максимальный тир модуля.</summary>
    public const int MaxTier = 3;

    /// <summary>Минимальный тир модуля.</summary>
    public const int MinTier = 1;

    /// <summary>Количество железа на один ремонт модуля.</summary>
    public const int RepairIronCost = 1;

    /// <summary>Доля максимальной прочности, восстанавливаемая за один ремонт.</summary>
    public const double RepairDurabilityFraction = 0.25;

    private static readonly BaseModuleType[] Types =
    {
        BaseModuleType.Generator,
        BaseModuleType.Storage,
        BaseModuleType.Fabricator,
        BaseModuleType.Hangar,
        BaseModuleType.Habitat,
        BaseModuleType.Drill,
        BaseModuleType.Defense,
        BaseModuleType.Sensor,
        BaseModuleType.Medbay,
        BaseModuleType.Greenhouse,
    };

    private static readonly BaseModuleDefinition[] Definitions = BuildDefinitions();

    /// <summary>Все определения модулей в порядке (тип, тир).</summary>
    public static IReadOnlyList<BaseModuleDefinition> All => Definitions;

    /// <summary>Все типы модулей в фиксированном порядке.</summary>
    public static IReadOnlyList<BaseModuleType> AllTypes => Types;

    /// <summary>Возвращает определение модуля по типу и тиру или бросает исключение.</summary>
    /// <param name="type">Тип модуля.</param>
    /// <param name="tier">Тир 1..3.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип или тир вне каталога.</exception>
    public static BaseModuleDefinition Get(BaseModuleType type, int tier)
    {
        if (TryGet(type, tier, out BaseModuleDefinition? definition) && definition is not null)
        {
            return definition;
        }

        throw new ArgumentOutOfRangeException(nameof(tier), tier, $"Нет модуля типа {type} тира {tier}.");
    }

    /// <summary>Пытается найти определение модуля по типу и тиру.</summary>
    /// <param name="type">Тип модуля.</param>
    /// <param name="tier">Тир 1..3.</param>
    /// <param name="definition">Найденное определение или <see langword="null"/>.</param>
    public static bool TryGet(BaseModuleType type, int tier, out BaseModuleDefinition? definition)
    {
        if (Enum.IsDefined(typeof(BaseModuleType), type) && tier >= MinTier && tier <= MaxTier)
        {
            int index = ((int)type * MaxTier) + (tier - MinTier);
            if ((uint)index < (uint)Definitions.Length && Definitions[index].Type == type && Definitions[index].Tier == tier)
            {
                definition = Definitions[index];
                return true;
            }
        }

        definition = null;
        return false;
    }

    /// <summary>Совместим ли модуль указанного типа с типом площадки.</summary>
    /// <param name="type">Тип модуля.</param>
    /// <param name="siteKind">Тип площадки.</param>
    public static bool IsCompatible(BaseModuleType type, BaseSiteKind siteKind)
    {
        if (!Enum.IsDefined(typeof(BaseModuleType), type))
        {
            return false;
        }

        BaseSiteKindFlags flags = KindToFlags(siteKind);
        if (flags == BaseSiteKindFlags.None)
        {
            return false;
        }

        return (GetAllowedKinds(type) & flags) == flags;
    }

    /// <summary>Совместимые типы площадок для типа модуля.</summary>
    /// <param name="type">Тип модуля.</param>
    public static BaseSiteKindFlags GetAllowedKinds(BaseModuleType type) => type switch
    {
        BaseModuleType.Generator => BaseSiteKindFlags.All,
        BaseModuleType.Storage => BaseSiteKindFlags.All,
        BaseModuleType.Fabricator => BaseSiteKindFlags.All,
        BaseModuleType.Hangar => BaseSiteKindFlags.All,
        BaseModuleType.Habitat => BaseSiteKindFlags.All,
        BaseModuleType.Drill => BaseSiteKindFlags.Asteroid | BaseSiteKindFlags.Planetary,
        BaseModuleType.Defense => BaseSiteKindFlags.All,
        BaseModuleType.Sensor => BaseSiteKindFlags.All,
        BaseModuleType.Medbay => BaseSiteKindFlags.All,
        BaseModuleType.Greenhouse => BaseSiteKindFlags.Planetary,
        _ => BaseSiteKindFlags.None,
    };

    /// <summary>Приоритет питания модуля (больше — важнее при дефиците энергии).</summary>
    /// <param name="type">Тип модуля.</param>
    public static int GetPowerPriority(BaseModuleType type) => type switch
    {
        BaseModuleType.Habitat => 100,
        BaseModuleType.Defense => 90,
        BaseModuleType.Medbay => 80,
        BaseModuleType.Sensor => 70,
        BaseModuleType.Greenhouse => 60,
        BaseModuleType.Hangar => 50,
        BaseModuleType.Fabricator => 40,
        BaseModuleType.Drill => 30,
        BaseModuleType.Storage => 20,
        BaseModuleType.Generator => 10,
        _ => 0,
    };

    /// <summary>Преобразует тип площадки в битовую маску (звезда — <see cref="BaseSiteKindFlags.None"/>).</summary>
    /// <param name="kind">Тип площадки.</param>
    public static BaseSiteKindFlags KindToFlags(BaseSiteKind kind) => kind switch
    {
        BaseSiteKind.Orbital => BaseSiteKindFlags.Orbital,
        BaseSiteKind.Asteroid => BaseSiteKindFlags.Asteroid,
        BaseSiteKind.Lagrange => BaseSiteKindFlags.Lagrange,
        BaseSiteKind.Planetary => BaseSiteKindFlags.Planetary,
        _ => BaseSiteKindFlags.None,
    };

    private static BaseModuleDefinition[] BuildDefinitions()
    {
        var list = new List<BaseModuleDefinition>(Types.Length * MaxTier);

        // Генераторы: 40 / 100 / 240 энергии.
        list.Add(new BaseModuleDefinition
        {
            Id = "generator-mk1", Type = BaseModuleType.Generator, Tier = 1, Name = "Генератор Mk-I",
            Description = "Базовый энергоблок: 40 ед. энергии за тик.",
            BuildTicks = 60, MaxDurability = 100, PowerOutput = 40, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 4), (ItemDefs.CopperId, 2), (ItemDefs.StoneId, 4)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "generator-mk2", Type = BaseModuleType.Generator, Tier = 2, Name = "Генератор Mk-II",
            Description = "Форсированный энергоблок: 100 ед. энергии за тик.",
            BuildTicks = 120, MaxDurability = 160, PowerOutput = 100, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 8), (ItemDefs.CopperId, 5), (ItemDefs.QuartzId, 3), (ItemDefs.NickelId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "generator-mk3", Type = BaseModuleType.Generator, Tier = 3, Name = "Реактор Mk-III",
            Description = "Реакторный контур: 240 ед. энергии за тик.",
            BuildTicks = 200, MaxDurability = 240, PowerOutput = 240, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 14), (ItemDefs.CopperId, 8), (ItemDefs.RareEarthMetalsId, 3), (ItemDefs.CrystalsId, 2)),
        });

        // Склады: +12/24/48 слотов и +200/600/1500 кг.
        list.Add(new BaseModuleDefinition
        {
            Id = "storage-mk1", Type = BaseModuleType.Storage, Tier = 1, Name = "Склад Mk-I",
            Description = "Расширяет склад базы на 12 слотов и 200 кг.",
            BuildTicks = 40, MaxDurability = 80, StorageSlots = 12, StorageWeightKg = 200, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 3), (ItemDefs.StoneId, 4), (ItemDefs.NickelId, 1)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "storage-mk2", Type = BaseModuleType.Storage, Tier = 2, Name = "Склад Mk-II",
            Description = "Расширяет склад базы на 24 слота и 600 кг.",
            BuildTicks = 80, MaxDurability = 120, StorageSlots = 24, StorageWeightKg = 600, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 6), (ItemDefs.NickelId, 3), (ItemDefs.QuartzId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "storage-mk3", Type = BaseModuleType.Storage, Tier = 3, Name = "Склад Mk-III",
            Description = "Расширяет склад базы на 48 слотов и 1500 кг.",
            BuildTicks = 140, MaxDurability = 180, StorageSlots = 48, StorageWeightKg = 1500, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 10), (ItemDefs.RareEarthMetalsId, 2), (ItemDefs.QuartzId, 4), (ItemDefs.CopperId, 4)),
        });

        // Фабрикаторы: 15 / 28 / 45 энергии, крафт и переработка.
        list.Add(new BaseModuleDefinition
        {
            Id = "fabricator-mk1", Type = BaseModuleType.Fabricator, Tier = 1, Name = "Фабрикатор Mk-I",
            Description = "Крафт по рецептам и переработка ресурсов. Потребляет 15 энергии.",
            BuildTicks = 80, MaxDurability = 90, PowerConsumption = 15, MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 5), (ItemDefs.CopperId, 3), (ItemDefs.QuartzId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "fabricator-mk2", Type = BaseModuleType.Fabricator, Tier = 2, Name = "Фабрикатор Mk-II",
            Description = "Улучшенный фабрикатор. Потребляет 28 энергии.",
            BuildTicks = 140, MaxDurability = 130, PowerConsumption = 28, MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 8), (ItemDefs.CopperId, 5), (ItemDefs.RareEarthMetalsId, 1), (ItemDefs.QuartzId, 3)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "fabricator-mk3", Type = BaseModuleType.Fabricator, Tier = 3, Name = "Фабрикатор Mk-III",
            Description = "Мастерская полного цикла. Потребляет 45 энергии.",
            BuildTicks = 220, MaxDurability = 180, PowerConsumption = 45, MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 12), (ItemDefs.RareEarthMetalsId, 3), (ItemDefs.CrystalsId, 2), (ItemDefs.CopperId, 8)),
        });

        // Ангары: док на 1/2/4 корабля, бак 100/250/600, топливо из льда.
        list.Add(new BaseModuleDefinition
        {
            Id = "hangar-mk1", Type = BaseModuleType.Hangar, Tier = 1, Name = "Ангар Mk-I",
            Description = "Причал на 1 корабль, ремонт и заправка. Бак 100 ед., 5 ед. топлива из льда за цикл.",
            BuildTicks = 100, MaxDurability = 140, PowerConsumption = 20, DockCapacity = 1, FuelCapacity = 100, FuelPerCycle = 5, ShipRepairPerTick = 2,
            MaxPerBase = 1, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 8), (ItemDefs.NickelId, 4), (ItemDefs.CopperId, 4), (ItemDefs.QuartzId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "hangar-mk2", Type = BaseModuleType.Hangar, Tier = 2, Name = "Ангар Mk-II",
            Description = "Причал на 2 корабля. Бак 250 ед., 10 ед. топлива из льда за цикл.",
            BuildTicks = 180, MaxDurability = 200, PowerConsumption = 35, DockCapacity = 2, FuelCapacity = 250, FuelPerCycle = 10, ShipRepairPerTick = 4,
            MaxPerBase = 1, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 12), (ItemDefs.NickelId, 6), (ItemDefs.RareEarthMetalsId, 2), (ItemDefs.CopperId, 6)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "hangar-mk3", Type = BaseModuleType.Hangar, Tier = 3, Name = "Ангар Mk-III",
            Description = "Причал на 4 корабля. Бак 600 ед., 20 ед. топлива из льда за цикл.",
            BuildTicks = 280, MaxDurability = 280, PowerConsumption = 55, DockCapacity = 4, FuelCapacity = 600, FuelPerCycle = 20, ShipRepairPerTick = 8,
            MaxPerBase = 1, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 18), (ItemDefs.NickelId, 10), (ItemDefs.RareEarthMetalsId, 4), (ItemDefs.CrystalsId, 3), (ItemDefs.CopperId, 10)),
        });

        // Жилые блоки: 4/10/24 места, комфорт 20/35/55.
        list.Add(new BaseModuleDefinition
        {
            Id = "habitat-mk1", Type = BaseModuleType.Habitat, Tier = 1, Name = "Жилой блок Mk-I",
            Description = "4 места экипажа, комфорт +20. Потребляет 12 энергии.",
            BuildTicks = 90, MaxDurability = 100, PowerConsumption = 12, CrewCapacity = 4, Comfort = 20, MaxPerBase = 3, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 4), (ItemDefs.NickelId, 2), (ItemDefs.FiberId, 2), (ItemDefs.PlantsId, 1)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "habitat-mk2", Type = BaseModuleType.Habitat, Tier = 2, Name = "Жилой блок Mk-II",
            Description = "10 мест экипажа, комфорт +35. Потребляет 24 энергии.",
            BuildTicks = 160, MaxDurability = 150, PowerConsumption = 24, CrewCapacity = 10, Comfort = 35, MaxPerBase = 3, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 8), (ItemDefs.NickelId, 4), (ItemDefs.FiberId, 4), (ItemDefs.QuartzId, 2), (ItemDefs.WaterId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "habitat-mk3", Type = BaseModuleType.Habitat, Tier = 3, Name = "Жилой блок Mk-III",
            Description = "24 места экипажа, комфорт +55. Потребляет 42 энергии.",
            BuildTicks = 260, MaxDurability = 220, PowerConsumption = 42, CrewCapacity = 24, Comfort = 55, MaxPerBase = 3, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 14), (ItemDefs.RareEarthMetalsId, 3), (ItemDefs.FiberId, 8), (ItemDefs.QuartzId, 4), (ItemDefs.WaterId, 4)),
        });

        // Буровые: только астероид/планета, добыча 1/2/3 единиц за цикл, 18/32/52 энергии.
        list.Add(new BaseModuleDefinition
        {
            Id = "drill-mk1", Type = BaseModuleType.Drill, Tier = 1, Name = "Буровая Mk-I",
            Description = "Добывает ресурсы из жил астероида/планеты. Потребляет 18 энергии.",
            BuildTicks = 70, MaxDurability = 120, PowerConsumption = 18, MiningUnitsPerCycle = 1, MiningPeriodTicks = 15,
            MaxPerBase = 3, AllowedKinds = BaseSiteKindFlags.Asteroid | BaseSiteKindFlags.Planetary,
            Cost = Costs((ItemDefs.IronOreId, 6), (ItemDefs.NickelId, 3), (ItemDefs.StoneId, 4)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "drill-mk2", Type = BaseModuleType.Drill, Tier = 2, Name = "Буровая Mk-II",
            Description = "Усиленная буровая: 2 единицы за цикл, 32 энергии.",
            BuildTicks = 130, MaxDurability = 170, PowerConsumption = 32, MiningUnitsPerCycle = 2, MiningPeriodTicks = 15,
            MaxPerBase = 3, AllowedKinds = BaseSiteKindFlags.Asteroid | BaseSiteKindFlags.Planetary,
            Cost = Costs((ItemDefs.IronOreId, 9), (ItemDefs.NickelId, 5), (ItemDefs.RareEarthMetalsId, 1), (ItemDefs.CopperId, 4)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "drill-mk3", Type = BaseModuleType.Drill, Tier = 3, Name = "Буровая Mk-III",
            Description = "Глубинная буровая: 3 единицы за цикл, 52 энергии.",
            BuildTicks = 210, MaxDurability = 230, PowerConsumption = 52, MiningUnitsPerCycle = 3, MiningPeriodTicks = 15,
            MaxPerBase = 3, AllowedKinds = BaseSiteKindFlags.Asteroid | BaseSiteKindFlags.Planetary,
            Cost = Costs((ItemDefs.IronOreId, 14), (ItemDefs.RareEarthMetalsId, 3), (ItemDefs.CrystalsId, 2), (ItemDefs.CopperId, 8)),
        });

        // Защита: рейтинг 10/25/50, щит 40/110/260, 15/26/40 энергии.
        list.Add(new BaseModuleDefinition
        {
            Id = "defense-mk1", Type = BaseModuleType.Defense, Tier = 1, Name = "Турель Mk-I",
            Description = "Защитный модуль: рейтинг 10, щит 40. Потребляет 15 энергии.",
            BuildTicks = 70, MaxDurability = 140, PowerConsumption = 15, DefenseRating = 10, ShieldCapacity = 40, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 6), (ItemDefs.NickelId, 3), (ItemDefs.CopperId, 3)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "defense-mk2", Type = BaseModuleType.Defense, Tier = 2, Name = "Турель Mk-II",
            Description = "Защитный модуль: рейтинг 25, щит 110. Потребляет 26 энергии.",
            BuildTicks = 130, MaxDurability = 200, PowerConsumption = 26, DefenseRating = 25, ShieldCapacity = 110, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 10), (ItemDefs.NickelId, 5), (ItemDefs.RareEarthMetalsId, 1), (ItemDefs.CopperId, 6)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "defense-mk3", Type = BaseModuleType.Defense, Tier = 3, Name = "Щитовой контур Mk-III",
            Description = "Защитный модуль: рейтинг 50, щит 260. Потребляет 40 энергии.",
            BuildTicks = 210, MaxDurability = 280, PowerConsumption = 40, DefenseRating = 50, ShieldCapacity = 260, MaxPerBase = 4, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 16), (ItemDefs.RareEarthMetalsId, 3), (ItemDefs.CrystalsId, 3), (ItemDefs.CopperId, 10)),
        });

        // Сенсоры: 200/600/1500 км, 8/15/25 энергии.
        list.Add(new BaseModuleDefinition
        {
            Id = "sensor-mk1", Type = BaseModuleType.Sensor, Tier = 1, Name = "Сенсор Mk-I",
            Description = "Дальность обнаружения и связи 200 км. Потребляет 8 энергии.",
            BuildTicks = 50, MaxDurability = 70, PowerConsumption = 8, SensorRangeKm = 200, MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 3), (ItemDefs.CopperId, 3), (ItemDefs.QuartzId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "sensor-mk2", Type = BaseModuleType.Sensor, Tier = 2, Name = "Сенсор Mk-II",
            Description = "Дальность обнаружения и связи 600 км. Потребляет 15 энергии.",
            BuildTicks = 100, MaxDurability = 110, PowerConsumption = 15, SensorRangeKm = 600, MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 5), (ItemDefs.CopperId, 5), (ItemDefs.QuartzId, 4), (ItemDefs.RareEarthMetalsId, 1)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "sensor-mk3", Type = BaseModuleType.Sensor, Tier = 3, Name = "Сенсор Mk-III",
            Description = "Дальность обнаружения и связи 1500 км. Потребляет 25 энергии.",
            BuildTicks = 170, MaxDurability = 150, PowerConsumption = 25, SensorRangeKm = 1500, MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 7), (ItemDefs.CopperId, 8), (ItemDefs.QuartzId, 6), (ItemDefs.RareEarthMetalsId, 2), (ItemDefs.CrystalsId, 2)),
        });

        // Медотсеки: комфорт 8/15/25, 12/22/36 энергии.
        list.Add(new BaseModuleDefinition
        {
            Id = "medbay-mk1", Type = BaseModuleType.Medbay, Tier = 1, Name = "Медотсек Mk-I",
            Description = "Поддерживает экипаж: комфорт +8. Потребляет 12 энергии.",
            BuildTicks = 80, MaxDurability = 90, PowerConsumption = 12, Comfort = 8, MaxPerBase = 1, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 4), (ItemDefs.PlantsId, 3), (ItemDefs.FiberId, 2), (ItemDefs.WaterId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "medbay-mk2", Type = BaseModuleType.Medbay, Tier = 2, Name = "Медотсек Mk-II",
            Description = "Поддерживает экипаж: комфорт +15. Потребляет 22 энергии.",
            BuildTicks = 140, MaxDurability = 130, PowerConsumption = 22, Comfort = 15, MaxPerBase = 1, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 7), (ItemDefs.PlantsId, 5), (ItemDefs.FiberId, 4), (ItemDefs.WaterId, 4), (ItemDefs.QuartzId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "medbay-mk3", Type = BaseModuleType.Medbay, Tier = 3, Name = "Медотсек Mk-III",
            Description = "Поддерживает экипаж: комфорт +25. Потребляет 36 энергии.",
            BuildTicks = 230, MaxDurability = 190, PowerConsumption = 36, Comfort = 25, MaxPerBase = 1, AllowedKinds = BaseSiteKindFlags.All,
            Cost = Costs((ItemDefs.IronOreId, 10), (ItemDefs.RareEarthMetalsId, 2), (ItemDefs.PlantsId, 8), (ItemDefs.FiberId, 6), (ItemDefs.WaterId, 6), (ItemDefs.CrystalsId, 2)),
        });

        // Оранжереи: только планета, 1/2/3 растительной еды за цикл, 14/24/38 энергии.
        list.Add(new BaseModuleDefinition
        {
            Id = "greenhouse-mk1", Type = BaseModuleType.Greenhouse, Tier = 1, Name = "Оранжерея Mk-I",
            Description = "Производит 1 растительную еду за цикл. Только планета. Потребляет 14 энергии.",
            BuildTicks = 80, MaxDurability = 80, PowerConsumption = 14, Comfort = 5,
            ProductionItemId = ItemDefs.PlantFoodId, ProductionUnitsPerCycle = 1, ProductionPeriodTicks = 20,
            MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.Planetary,
            Cost = Costs((ItemDefs.IronOreId, 4), (ItemDefs.FiberId, 4), (ItemDefs.PlantsId, 2), (ItemDefs.WaterId, 3)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "greenhouse-mk2", Type = BaseModuleType.Greenhouse, Tier = 2, Name = "Оранжерея Mk-II",
            Description = "Производит 2 растительной еды за цикл. Только планета. Потребляет 24 энергии.",
            BuildTicks = 140, MaxDurability = 120, PowerConsumption = 24, Comfort = 10,
            ProductionItemId = ItemDefs.PlantFoodId, ProductionUnitsPerCycle = 2, ProductionPeriodTicks = 20,
            MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.Planetary,
            Cost = Costs((ItemDefs.IronOreId, 6), (ItemDefs.FiberId, 6), (ItemDefs.PlantsId, 4), (ItemDefs.WaterId, 6), (ItemDefs.QuartzId, 2)),
        });
        list.Add(new BaseModuleDefinition
        {
            Id = "greenhouse-mk3", Type = BaseModuleType.Greenhouse, Tier = 3, Name = "Оранжерея Mk-III",
            Description = "Производит 3 растительной еды за цикл. Только планета. Потребляет 38 энергии.",
            BuildTicks = 220, MaxDurability = 170, PowerConsumption = 38, Comfort = 18,
            ProductionItemId = ItemDefs.PlantFoodId, ProductionUnitsPerCycle = 3, ProductionPeriodTicks = 20,
            MaxPerBase = 2, AllowedKinds = BaseSiteKindFlags.Planetary,
            Cost = Costs((ItemDefs.IronOreId, 9), (ItemDefs.FiberId, 10), (ItemDefs.PlantsId, 6), (ItemDefs.WaterId, 10), (ItemDefs.RareEarthMetalsId, 2)),
        });

        return list.ToArray();
    }

    private static BaseResourceCost[] Costs(params (int ItemId, int Count)[] items)
    {
        var costs = new BaseResourceCost[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            costs[i] = new BaseResourceCost(items[i].ItemId, items[i].Count);
        }

        return costs;
    }
}

/// <summary>Рецепт переработки ресурсов на фабрикаторе базы.</summary>
/// <param name="Id">Стабильный идентификатор рецепта.</param>
/// <param name="Name">Русское название переработки.</param>
/// <param name="Inputs">Входные ресурсы (из <see cref="ItemDefs"/>).</param>
/// <param name="Outputs">Выходные ресурсы (из <see cref="ItemDefs"/>).</param>
public sealed record BaseRefineRecipe(
    string Id,
    string Name,
    IReadOnlyList<RecipeIngredient> Inputs,
    IReadOnlyList<RecipeIngredient> Outputs);

/// <summary>Каталог детерминированных рецептов переработки фабрикатора базы.</summary>
public static class BaseRefiningCatalog
{
    /// <summary>Песок → кремний и кварц.</summary>
    public const string Silica = "refine-silica";

    /// <summary>Лёд → вода.</summary>
    public const string Water = "refine-water";

    /// <summary>Камни → железная руда.</summary>
    public const string Ore = "refine-ore";

    /// <summary>Железная руда + камень → никель.</summary>
    public const string Nickel = "refine-nickel";

    private static readonly BaseRefineRecipe[] Recipes =
    {
        new(Silica, "Кремний из песка",
            new[] { new RecipeIngredient(ItemDefs.SandId, 2) },
            new[] { new RecipeIngredient(ItemDefs.QuartzId, 1) }),
        new(Water, "Талая вода",
            new[] { new RecipeIngredient(ItemDefs.IceId, 2) },
            new[] { new RecipeIngredient(ItemDefs.WaterId, 2) }),
        new(Ore, "Дробление породы",
            new[] { new RecipeIngredient(ItemDefs.StoneId, 3) },
            new[] { new RecipeIngredient(ItemDefs.IronOreId, 1) }),
        new(Nickel, "Выплавка никеля",
            new[] { new RecipeIngredient(ItemDefs.IronOreId, 2), new RecipeIngredient(ItemDefs.StoneId, 1) },
            new[] { new RecipeIngredient(ItemDefs.NickelId, 1) }),
    };

    /// <summary>Все рецепты переработки в фиксированном порядке.</summary>
    public static IReadOnlyList<BaseRefineRecipe> All => Recipes;

    /// <summary>Ищет рецепт переработки по идентификатору.</summary>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    /// <param name="recipe">Найденный рецепт или <see langword="null"/>.</param>
    public static bool TryGet(string? recipeId, out BaseRefineRecipe? recipe)
    {
        if (!string.IsNullOrEmpty(recipeId))
        {
            for (int i = 0; i < Recipes.Length; i++)
            {
                if (string.Equals(Recipes[i].Id, recipeId, StringComparison.Ordinal))
                {
                    recipe = Recipes[i];
                    return true;
                }
            }
        }

        recipe = null;
        return false;
    }
}
