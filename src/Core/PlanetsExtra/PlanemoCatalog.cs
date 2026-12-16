using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Каталог архетипов планет-сирот и таблиц их наград.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — статические readonly-данные: он не зависит от сида и одинаков для клиента и сервера.
/// Все записи упорядочены, поиск по id — точное сравнение <see cref="StringComparison.Ordinal"/>.
/// </para>
/// <para>
/// Веса редкости: обычная — 60, редкая — 25, легендарная — 8. Награды делятся на две таблицы:
/// <see cref="PayloadRewards"/> (50 % случаев, полезный лут) и <see cref="EmptyRewards"/>
/// (50 % случаев, пустышка с дополнительной опасностью).
/// </para>
/// </remarks>
public static class PlanemoCatalog
{
    /// <summary>Вес обычной редкости при взвешенном выборе.</summary>
    public const int CommonWeight = 60;

    /// <summary>Вес редкой редкости при взвешенном выборе.</summary>
    public const int RareWeight = 25;

    /// <summary>Вес легендарной редкости при взвешенном выборе.</summary>
    public const int LegendaryWeight = 8;

    private static readonly PlanemoDefinition[] PlanemoDefinitions =
    [
        new PlanemoDefinition
        {
            Id = "ice_wanderer",
            DisplayName = "Ледяной странник",
            Rarity = PlanemoRarity.Common,
            Biome = PlanetType.Ice,
            Atmosphere = PlanemoAtmosphereKind.Thin,
            Hazards = PlanemoHazard.ExtremeCold | PlanemoHazard.Cryovolcanism,
            MinRadiusKm = 2_800.0,
            MaxRadiusKm = 9_200.0,
            MinTemperatureKelvin = 22.0,
            MaxTemperatureKelvin = 78.0,
            MinGravityG = 0.18,
            MaxGravityG = 0.95,
            HasResidualHeat = false,
            IsLandable = true,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["Странник {0}", "{0} Ледяной", "Планемо {0}"],
            Descriptions =
            [
                "Свободный ледяной мир без звезды: свет только от далёких солнц и собственных трещин.",
                "Кора планеты звенит на морозе, как посуда в пустом буфете.",
                "Лёд здесь старше большинства звёзд в округе и помнит чужие орбиты.",
            ],
        },
        new PlanemoDefinition
        {
            Id = "subsurface_ocean",
            DisplayName = "Океан под коркой",
            Rarity = PlanemoRarity.Rare,
            Biome = PlanetType.Oceanic,
            Atmosphere = PlanemoAtmosphereKind.SubsurfaceOcean,
            Hazards = PlanemoHazard.ExtremeCold | PlanemoHazard.Geothermal,
            MinRadiusKm = 5_200.0,
            MaxRadiusKm = 11_400.0,
            MinTemperatureKelvin = 61.0,
            MaxTemperatureKelvin = 184.0,
            MinGravityG = 0.35,
            MaxGravityG = 1.35,
            HasResidualHeat = true,
            IsLandable = true,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["{0} Подкорковый", "Океан {0}", "Странник {0}"],
            Descriptions =
            [
                "Под ледяным панцирем плещется океан, подогретый распадом ядра, а не солнцем.",
                "Бурение вскрывает тёплую воду и запах серы — а с ним и чужую жизнь.",
                "Толщина корки меняется от метра до километра: карта здесь устаревает за смену.",
            ],
        },
        new PlanemoDefinition
        {
            Id = "lava_remnant",
            DisplayName = "Лавовый остаток",
            Rarity = PlanemoRarity.Rare,
            Biome = PlanetType.Volcanic,
            Atmosphere = PlanemoAtmosphereKind.Lava,
            Hazards = PlanemoHazard.Geothermal | PlanemoHazard.UnstableCrust | PlanemoHazard.ExtremeCold,
            MinRadiusKm = 2_400.0,
            MaxRadiusKm = 8_100.0,
            MinTemperatureKelvin = 720.0,
            MaxTemperatureKelvin = 1_640.0,
            MinGravityG = 0.14,
            MaxGravityG = 1.1,
            HasResidualHeat = true,
            IsLandable = true,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["{0} Пылающий", "Остаток {0}", "Планемо {0}"],
            Descriptions =
            [
                "Тепло распада ещё не ушло: кора светится в инфракрасном и дышит серой.",
                "Поверхность держится на честном слове и на лавовых пробках.",
                "Ночью планета теплее, чем днём: днём её остужает пустота.",
            ],
        },
        new PlanemoDefinition
        {
            Id = "toxic_shroud",
            DisplayName = "Ядовитая вуаль",
            Rarity = PlanemoRarity.Rare,
            Biome = PlanetType.Toxic,
            Atmosphere = PlanemoAtmosphereKind.Toxic,
            Hazards = PlanemoHazard.ToxicAtmosphere | PlanemoHazard.Radiation,
            MinRadiusKm = 4_100.0,
            MaxRadiusKm = 9_300.0,
            MinTemperatureKelvin = 204.0,
            MaxTemperatureKelvin = 412.0,
            MinGravityG = 0.3,
            MaxGravityG = 1.2,
            HasResidualHeat = true,
            IsLandable = true,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["{0} Вуаль", "Странник {0}", "Планемо {0}"],
            Descriptions =
            [
                "Атмосфера — не воздух, а химическая лаборатория с постоянной утечкой.",
                "Фильтры скафандра здесь расходуются вдвое быстрее, чем на любой станции.",
                "На ветру оседают кислотные капли, а по ночам — кристаллы солей.",
            ],
        },
        new PlanemoDefinition
        {
            Id = "dead_core",
            DisplayName = "Мёртвое ядро",
            Rarity = PlanemoRarity.Common,
            Biome = PlanetType.Rocky,
            Atmosphere = PlanemoAtmosphereKind.None,
            Hazards = PlanemoHazard.ExtremeCold | PlanemoHazard.CrateredSurface,
            MinRadiusKm = 1_150.0,
            MaxRadiusKm = 4_600.0,
            MinTemperatureKelvin = 8.0,
            MaxTemperatureKelvin = 44.0,
            MinGravityG = 0.04,
            MaxGravityG = 0.36,
            HasResidualHeat = false,
            IsLandable = true,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["Ядро {0}", "{0} Мёртвый", "Осколок {0}"],
            Descriptions =
            [
                "Остывший каменный шар: ни атмосферы, ни тепла, ни причин оставаться дольше часа.",
                "Кратеры здесь моложе самой планеты — след чужой катастрофы.",
                "Гравитация такая, что шаг превращается в полёт, а падение — в долгий полёт.",
            ],
        },
        new PlanemoDefinition
        {
            Id = "crystal_exotic",
            DisplayName = "Кристаллический дрейф",
            Rarity = PlanemoRarity.Legendary,
            Biome = PlanetType.Exotic,
            Atmosphere = PlanemoAtmosphereKind.Thin,
            Hazards = PlanemoHazard.Radiation | PlanemoHazard.UnstableCrust,
            MinRadiusKm = 2_100.0,
            MaxRadiusKm = 7_400.0,
            MinTemperatureKelvin = 88.0,
            MaxTemperatureKelvin = 302.0,
            MinGravityG = 0.12,
            MaxGravityG = 0.88,
            HasResidualHeat = true,
            IsLandable = true,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["Кристалл {0}", "{0} Поющий", "Планемо {0}"],
            Descriptions =
            [
                "Кора сложена из кристаллов, которые ловят свет далёких звёзд и возвращают его эхом.",
                "Сканеры сходят с ума: планета излучает на частотах, которых не должно быть.",
                "Каждый шаг отзывается звоном в обшивке корабля на орбите.",
            ],
        },
        new PlanemoDefinition
        {
            Id = "subbrown_dwarf",
            DisplayName = "Субкоричневый карлик",
            Rarity = PlanemoRarity.Rare,
            Biome = PlanetType.GasGiant,
            Atmosphere = PlanemoAtmosphereKind.HydrogenHelium,
            Hazards = PlanemoHazard.Radiation | PlanemoHazard.DebrisField,
            MinRadiusKm = 39_000.0,
            MaxRadiusKm = 79_000.0,
            MinTemperatureKelvin = 410.0,
            MaxTemperatureKelvin = 1_180.0,
            MinGravityG = 2.4,
            MaxGravityG = 9.5,
            HasResidualHeat = true,
            IsLandable = false,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["Карлик {0}", "{0} Тлеющий", "Планемо {0}"],
            Descriptions =
            [
                "Не звезда и не планета: шар водорода, который так и не набрал массы.",
                "Собственное тепло ещё держит облака в движении, но света здесь нет.",
                "В верхних слоях летают ледяные обломки — остатки разорванных лун.",
            ],
        },
        new PlanemoDefinition
        {
            Id = "steam_ghost",
            DisplayName = "Паровой призрак",
            Rarity = PlanemoRarity.Common,
            Biome = PlanetType.Desert,
            Atmosphere = PlanemoAtmosphereKind.Steam,
            Hazards = PlanemoHazard.Geothermal | PlanemoHazard.UnstableCrust,
            MinRadiusKm = 4_000.0,
            MaxRadiusKm = 8_800.0,
            MinTemperatureKelvin = 318.0,
            MaxTemperatureKelvin = 528.0,
            MinGravityG = 0.28,
            MaxGravityG = 1.15,
            HasResidualHeat = true,
            IsLandable = true,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["Призрак {0}", "{0} Паровой", "Планемо {0}"],
            Descriptions =
            [
                "Гейзеры поднимают пар в пустоту, и он оседает инеем на камнях.",
                "Кора в трещинах, из трещин идёт тепло: планета ещё не решила, что она мёртвая.",
                "Скафандр покрывается изнутри конденсатом — единственная вода на сотни AU.",
            ],
        },
        new PlanemoDefinition
        {
            Id = "radioactive_cinder",
            DisplayName = "Радиоактивный шлак",
            Rarity = PlanemoRarity.Rare,
            Biome = PlanetType.Radioactive,
            Atmosphere = PlanemoAtmosphereKind.None,
            Hazards = PlanemoHazard.Radiation | PlanemoHazard.CrateredSurface | PlanemoHazard.UnstableCrust,
            MinRadiusKm = 1_900.0,
            MaxRadiusKm = 6_200.0,
            MinTemperatureKelvin = 31.0,
            MaxTemperatureKelvin = 121.0,
            MinGravityG = 0.08,
            MaxGravityG = 0.55,
            HasResidualHeat = true,
            IsLandable = true,
            AllowsOutskirts = true,
            AllowsInterstellar = true,
            NamePatterns = ["Шлак {0}", "{0} Звенящий", "Планемо {0}"],
            Descriptions =
            [
                "Изотопы в коре шумят в счётчике ровно, как метроном.",
                "Кто-то уже бурил здесь: вокруг скважин лежат обугленные обломки.",
                "Планета светится изнутри голубым — красиво ровно настолько, насколько опасно.",
            ],
        },
    ];

    private static readonly PlanemoRewardDefinition[] PayloadDefinitions =
    [
        new PlanemoRewardDefinition
        {
            Id = "rich_ore_veins",
            Kind = PlanemoRewardKind.Minerals,
            Weight = 30,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 40,
            MaxQuantity = 130,
            LootItemId = ItemDefs.RareEarthMetalsId,
            TextPatterns =
            [
                "Жилы редкоземов выходят на поверхность {0}: бурить можно с орбиты, но лучше руками.",
                "На {0} вскрыты рудные карманы — концентрация втрое выше любой шахты сектора.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "frozen_gas_pockets",
            Kind = PlanemoRewardKind.Minerals,
            Weight = 22,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 60,
            MaxQuantity = 190,
            LootItemId = ItemDefs.MethaneId,
            TextPatterns =
            [
                "Под коркой {0} заперты газовые линзы: топливо и сырьё в одном месте.",
                "Метановые карманы {0} держат давление — не сверлить без подготовки.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "architect_cache",
            Kind = PlanemoRewardKind.Artifacts,
            Weight = 6,
            MinRarity = PlanemoRarity.Rare,
            MinQuantity = 1,
            MaxQuantity = 4,
            LootItemId = 0,
            TextPatterns =
            [
                "В разломе {0} найден схрон Архитектора: техника цела, инструкции — нет.",
                "Артефакты {0} отзываются на свет фонаря и на сквернословие экипажа.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "derelict_salvage",
            Kind = PlanemoRewardKind.Salvage,
            Weight = 20,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 30,
            MaxQuantity = 95,
            LootItemId = ItemDefs.IronOreId,
            TextPatterns =
            [
                "На {0} лежит разбитый корабль: обшивка цела, экипажа нет.",
                "Обломки {0} ещё держат вакуум в одном отсеке — и скверный запах во всех остальных.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "science_bonus",
            Kind = PlanemoRewardKind.ScienceData,
            Weight = 18,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 1,
            MaxQuantity = 3,
            LootItemId = 0,
            TextPatterns =
            [
                "Данные {0} стоят трёх экспедиций: телеметрия без единой ошибки.",
                "С {0} снят полный профиль коры и атмосферы — лаборатории будут в очередь.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "fuel_depot",
            Kind = PlanemoRewardKind.FuelDepot,
            Weight = 10,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 110,
            MaxQuantity = 420,
            LootItemId = ItemDefs.MethaneId,
            TextPatterns =
            [
                "На {0} уцелел топливный склад: шланги сгнили, цистерны — нет.",
                "Запас топлива {0} помечен чужой маркировкой и не задаёт вопросов.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "contract_lead",
            Kind = PlanemoRewardKind.ContractLead,
            Weight = 8,
            MinRarity = PlanemoRarity.Rare,
            MinQuantity = 1,
            MaxQuantity = 1,
            LootItemId = 0,
            TextPatterns =
            [
                "В журнале {0} остался невыполненный заказ: получатель ещё жив, по крайней мере на бумаге.",
                "Координаты {0} уже были в чьём-то контракте — и этот кто-то не вернулся.",
            ],
        },
    ];

    private static readonly PlanemoRewardDefinition[] EmptyDefinitions =
    [
        new PlanemoRewardDefinition
        {
            Id = "sterile_husk",
            Kind = PlanemoRewardKind.None,
            Weight = 40,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 0,
            MaxQuantity = 0,
            LootItemId = 0,
            TextPatterns =
            [
                "{0} пуста: ни руд, ни обломков, ни следов. Только пыль и счётчик на нуле.",
                "Сканер {0} подтверждает: порода стерильна, находок нет.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "unstable_crust_trap",
            Kind = PlanemoRewardKind.None,
            Weight = 24,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 0,
            MaxQuantity = 0,
            LootItemId = 0,
            AddedHazards = PlanemoHazard.UnstableCrust | PlanemoHazard.CrateredSurface,
            TextPatterns =
            [
                "Кора {0} не держит вес: первая же вылазка проваливается в пустоту.",
                "{0} выглядит твёрдой ровно до того момента, когда по ней идут.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "radiation_belt",
            Kind = PlanemoRewardKind.None,
            Weight = 20,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 0,
            MaxQuantity = 0,
            LootItemId = 0,
            AddedHazards = PlanemoHazard.Radiation,
            TextPatterns =
            [
                "Радиационный фон {0} растёт к полюсам: без антирада вылазка стоит здоровья.",
                "На {0} нет лута, зато есть фон, от которого щиплет зубы.",
            ],
        },
        new PlanemoRewardDefinition
        {
            Id = "dead_beacon",
            Kind = PlanemoRewardKind.None,
            Weight = 16,
            MinRarity = PlanemoRarity.Common,
            MinQuantity = 0,
            MaxQuantity = 0,
            LootItemId = 0,
            AddedHazards = PlanemoHazard.DebrisField,
            TextPatterns =
            [
                "На {0} мигает мёртвый маяк: сигнал есть, передатчика нет.",
                "Обломки {0} повторяют один и тот же вызов — и ни одного ответа.",
            ],
        },
    ];

    /// <summary>Все архетипы планет-сирот в порядке каталога.</summary>
    public static IReadOnlyList<PlanemoDefinition> Planemos => PlanemoDefinitions;

    /// <summary>Таблица полезных наград (50 % случаев).</summary>
    public static IReadOnlyList<PlanemoRewardDefinition> PayloadRewards => PayloadDefinitions;

    /// <summary>Таблица пустышек и ловушек (50 % случаев).</summary>
    public static IReadOnlyList<PlanemoRewardDefinition> EmptyRewards => EmptyDefinitions;

    /// <summary>Возвращает вес редкости для взвешенного выбора.</summary>
    /// <param name="rarity">Редкость.</param>
    public static int WeightOf(PlanemoRarity rarity) => rarity switch
    {
        PlanemoRarity.Common => CommonWeight,
        PlanemoRarity.Rare => RareWeight,
        PlanemoRarity.Legendary => LegendaryWeight,
        _ => CommonWeight,
    };

    /// <summary>Ищет архетип по идентификатору.</summary>
    /// <param name="id">Идентификатор из <see cref="PlanemoDefinition.Id"/>.</param>
    /// <returns>Архетип или <see langword="null"/>.</returns>
    public static PlanemoDefinition? FindPlanemo(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < PlanemoDefinitions.Length; i++)
        {
            if (string.Equals(PlanemoDefinitions[i].Id, id, StringComparison.Ordinal))
            {
                return PlanemoDefinitions[i];
            }
        }

        return null;
    }

    /// <summary>Ищет запись награды (включая пустышки) по идентификатору.</summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <returns>Запись каталога или <see langword="null"/>.</returns>
    public static PlanemoRewardDefinition? FindReward(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < PayloadDefinitions.Length; i++)
        {
            if (string.Equals(PayloadDefinitions[i].Id, id, StringComparison.Ordinal))
            {
                return PayloadDefinitions[i];
            }
        }

        for (int i = 0; i < EmptyDefinitions.Length; i++)
        {
            if (string.Equals(EmptyDefinitions[i].Id, id, StringComparison.Ordinal))
            {
                return EmptyDefinitions[i];
            }
        }

        return null;
    }
}