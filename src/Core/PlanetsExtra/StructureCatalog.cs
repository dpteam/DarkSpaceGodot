using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Каталог процедурных структур и руин по типам и биомам.
/// </summary>
/// <remarks>
/// Каталог статический и не зависит от сида. Каждая запись привязана к биомам <see cref="PlanetType"/>,
/// поэтому генератор для конкретной планеты выбирает только совместимые типы: заледеневшие руины —
/// на <see cref="PlanetType.Ice"/>, сгоревшие — на <see cref="PlanetType.Volcanic"/>, заросшие — на
/// <see cref="PlanetType.Oceanic"/>/<see cref="PlanetType.Jungle"/> и т. д.
/// </remarks>
public static class StructureCatalog
{
    private static readonly PlanetType[] AllLandableBiomes =
    [
        PlanetType.Rocky,
        PlanetType.Desert,
        PlanetType.Ice,
        PlanetType.Volcanic,
        PlanetType.Toxic,
        PlanetType.Radioactive,
        PlanetType.Oceanic,
        PlanetType.Jungle,
        PlanetType.Exotic,
    ];

    private static readonly string[] ScrapLootTexts =
    [
        "В завалах {0} набралось металлолома на целый контейнер.",
        "Обшивка {0} режется легко: сплав дешёвый, зато его много.",
    ];

    private static readonly string[] MineralLootTexts =
    [
        "Порода в {0} выходит на поверхность готовыми жилами.",
        "В {0} видна нетронутая рудная жила — бери, сколько унесёшь.",
    ];

    private static readonly string[] ScienceLootTexts =
    [
        "Записи {0} целы: приборы писали до последнего.",
        "В {0} сохранился журнал наблюдений — данных на несколько отчётов.",
    ];

    private static readonly string[] ArtifactLootTexts =
    [
        "В {0} лежит предмет, который не должен существовать в этой эпохе.",
        "Из {0} удаётся извлечь реликвию: она тёплая и молчит.",
    ];

    private static readonly string[] SuppliesLootTexts =
    [
        "Склады {0} не разграблены: вода и пайки ещё годны.",
        "В {0} уцелели герметичные ящики со снабжением.",
    ];

    private static readonly string[] NoLootTexts =
    [
        "В {0} пусто: только пыль и сквозняк.",
    ];

    private static readonly StructureDefinition[] Definitions =
    [
        new StructureDefinition
        {
            Id = "abandoned_building",
            DisplayName = "Заброшенное здание",
            Kind = StructureKind.AbandonedBuilding,
            CompatibleBiomes =
            [
                PlanetType.Rocky, PlanetType.Desert, PlanetType.Ice, PlanetType.Toxic,
                PlanetType.Radioactive, PlanetType.Oceanic, PlanetType.Jungle,
            ],
            Conditions = [StructureCondition.Intact, StructureCondition.Damaged, StructureCondition.Ruined, StructureCondition.Collapsed],
            Hazards = StructureHazard.Collapse,
            LootKind = StructureLootKind.Scrap,
            MinFootprintMeters = 12.0,
            MaxFootprintMeters = 55.0,
            MinHeightMeters = 4.0,
            MaxHeightMeters = 18.0,
            MinResearchValue = 10,
            MaxResearchValue = 35,
            Weight = 28,
            NamePatterns = ["Здание {0}", "Дом {0}", "Блок {0}"],
            Descriptions =
            [
                "Типовой жилой блок: окна выбиты, двери заклинены, внутри ветер.",
                "Административное здание с обвалившейся крышей и пустыми шкафами.",
                "Складской ангар: стены держатся, ворота сорваны с петель.",
            ],
            Stories =
            [
                "Эвакуацию объявили за час до отбытия последнего транспорта.",
                "Люди ушли в спешке: на столах осталась посуда, в кассе — мелочь.",
            ],
        },
        new StructureDefinition
        {
            Id = "frozen_ruin",
            DisplayName = "Заледеневшая руина",
            Kind = StructureKind.FrozenRuin,
            CompatibleBiomes = [PlanetType.Ice],
            Conditions = [StructureCondition.Intact, StructureCondition.Damaged, StructureCondition.Ruined, StructureCondition.Buried],
            Hazards = StructureHazard.ExtremeCold | StructureHazard.Collapse,
            LootKind = StructureLootKind.ScienceData,
            MinFootprintMeters = 30.0,
            MaxFootprintMeters = 140.0,
            MinHeightMeters = 6.0,
            MaxHeightMeters = 40.0,
            MinResearchValue = 25,
            MaxResearchValue = 70,
            Weight = 18,
            NamePatterns = ["Руина {0}", "Заледеневший {0}", "Комплекс {0}"],
            Descriptions =
            [
                "Стены вросли в лёд: вход виден только по тёмному пятну намерзания.",
                "Купол руины покрыт инеем изнутри — там кто-то дышал совсем недавно.",
                "Арки из льда и бетона держат форму, но не вес.",
            ],
            Stories =
            [
                "Комплекс законсервировали, когда топливо кончилось раньше смены.",
                "Последняя запись в журнале: «мороз пришёл изнутри».",
            ],
        },
        new StructureDefinition
        {
            Id = "burnt_ruin",
            DisplayName = "Обугленная руина",
            Kind = StructureKind.BurntRuin,
            CompatibleBiomes = [PlanetType.Volcanic],
            Conditions = [StructureCondition.Ruined, StructureCondition.Collapsed, StructureCondition.Buried],
            Hazards = StructureHazard.ExtremeHeat | StructureHazard.Collapse,
            LootKind = StructureLootKind.Scrap,
            MinFootprintMeters = 25.0,
            MaxFootprintMeters = 110.0,
            MinHeightMeters = 5.0,
            MaxHeightMeters = 30.0,
            MinResearchValue = 15,
            MaxResearchValue = 50,
            Weight = 16,
            NamePatterns = ["Обугленный {0}", "Руина {0}", "Остов {0}"],
            Descriptions =
            [
                "Каркас оплавлен до чёрного стекла, металл обуглен и хрупок.",
                "Из-под пепла торчат балки: стены сложились внутрь.",
                "Всё, что не сгорело, запечатано вулканическим стеклом.",
            ],
            Stories =
            [
                "Извержение накрыло посёлок за одну ночь: спасать было некого и нечем.",
                "Кто-то пытался пробиться внутрь до самого конца — следы ведут к завалу.",
            ],
        },
        new StructureDefinition
        {
            Id = "overgrown_ruin",
            DisplayName = "Заросшая руина",
            Kind = StructureKind.OvergrownRuin,
            CompatibleBiomes = [PlanetType.Oceanic, PlanetType.Jungle],
            Conditions = [StructureCondition.Damaged, StructureCondition.Ruined, StructureCondition.Buried, StructureCondition.Intact],
            Hazards = StructureHazard.ToxicSpores | StructureHazard.Predators,
            LootKind = StructureLootKind.Artifacts,
            MinFootprintMeters = 30.0,
            MaxFootprintMeters = 130.0,
            MinHeightMeters = 8.0,
            MaxHeightMeters = 45.0,
            MinResearchValue = 20,
            MaxResearchValue = 65,
            Weight = 16,
            NamePatterns = ["Заросший {0}", "Руина {0}", "Святилище {0}"],
            Descriptions =
            [
                "Стены обвиты лианами, пол провалился в мох и корни.",
                "Колонны ушли в джунгли по плечи; внутри пахнет сыростью и цветами.",
                "Купол пробит деревом, и оно растёт прямо сквозь зал.",
            ],
            Stories =
            [
                "Город умирал медленно: сначала ушли корабли, потом — люди.",
                "Местные обходят руину стороной: говорят, она «ещё не до конца уснула».",
            ],
        },
        new StructureDefinition
        {
            Id = "mine_shaft",
            DisplayName = "Шахта",
            Kind = StructureKind.Mine,
            CompatibleBiomes =
            [
                PlanetType.Rocky, PlanetType.Desert, PlanetType.Volcanic, PlanetType.Radioactive, PlanetType.Ice,
            ],
            Conditions = [StructureCondition.Damaged, StructureCondition.Ruined, StructureCondition.Collapsed],
            Hazards = StructureHazard.Collapse | StructureHazard.UnstableGround,
            LootKind = StructureLootKind.Minerals,
            MinFootprintMeters = 12.0,
            MaxFootprintMeters = 60.0,
            MinHeightMeters = 3.0,
            MaxHeightMeters = 12.0,
            MinResearchValue = 5,
            MaxResearchValue = 30,
            Weight = 22,
            NamePatterns = ["Шахта {0}", "Ствол {0}", "Забой {0}"],
            Descriptions =
            [
                "Над стволом ещё стоит копёр, а клеть висит на одном тросе.",
                "Отвалы пустой породы указывают, где бурили в последний раз.",
                "Вход в штольню прикрыт ржавой плитой, из щели тянет холодом.",
            ],
            Stories =
            [
                "Шахтёры наткнулись на пустоту и ушли, не дождавшись оплаты.",
                "На доске смены всё ещё висят фамилии, а смена не кончилась.",
            ],
        },
        new StructureDefinition
        {
            Id = "impact_crater",
            DisplayName = "Ударный кратер",
            Kind = StructureKind.Crater,
            CompatibleBiomes = AllLandableBiomes,
            Conditions = [StructureCondition.Intact, StructureCondition.Damaged, StructureCondition.Buried],
            Hazards = StructureHazard.UnstableGround,
            LootKind = StructureLootKind.Minerals,
            MinFootprintMeters = 40.0,
            MaxFootprintMeters = 220.0,
            MinHeightMeters = 2.0,
            MaxHeightMeters = 25.0,
            MinResearchValue = 10,
            MaxResearchValue = 45,
            Weight = 18,
            NamePatterns = ["Кратер {0}", "Воронка {0}", "След {0}"],
            Descriptions =
            [
                "Свежий кратер с оплавленной кромкой: здесь что-то упало совсем недавно.",
                "Воронка засыпана обломками, но дно ещё тёплое.",
                "Вокруг кратера разбросаны куски породы, не похожие на местные.",
            ],
            Stories =
            [
                "Удар был один: никаких следов торможения или обломков корабля.",
                "Находки в кратере собирали дважды, и оба раза — не те, кто начинал.",
            ],
        },
        new StructureDefinition
        {
            Id = "wreck_field",
            DisplayName = "Поле обломков",
            Kind = StructureKind.Wreckage,
            CompatibleBiomes = AllLandableBiomes,
            Conditions = [StructureCondition.Damaged, StructureCondition.Ruined, StructureCondition.Buried],
            Hazards = StructureHazard.UnstableGround | StructureHazard.AutomatedDefense,
            LootKind = StructureLootKind.Scrap,
            MinFootprintMeters = 20.0,
            MaxFootprintMeters = 120.0,
            MinHeightMeters = 3.0,
            MaxHeightMeters = 16.0,
            MinResearchValue = 15,
            MaxResearchValue = 45,
            Weight = 18,
            NamePatterns = ["Обломки {0}", "Поле {0}", "Крушение {0}"],
            Descriptions =
            [
                "Корпус разорвало на входе в атмосферу: обломки легли веером.",
                "Среди обшивки торчит спасательная капсула с запертым люком.",
                "Двигательный отсек лежит отдельно, а системы защиты всё ещё работают.",
            ],
            Stories =
            [
                "Судя по маркировке, корабль не входил в атмосферу, а пытался из неё выйти.",
                "В капсуле остался груз без манифеста — и это уже чья-то тайна.",
            ],
        },
        new StructureDefinition
        {
            Id = "ancient_beacon",
            DisplayName = "Древний маяк",
            Kind = StructureKind.Beacon,
            CompatibleBiomes = [PlanetType.Rocky, PlanetType.Desert, PlanetType.Ice, PlanetType.Exotic],
            Conditions = [StructureCondition.Intact, StructureCondition.Damaged, StructureCondition.Buried],
            Hazards = StructureHazard.Radiation,
            LootKind = StructureLootKind.ScienceData,
            MinFootprintMeters = 4.0,
            MaxFootprintMeters = 18.0,
            MinHeightMeters = 8.0,
            MaxHeightMeters = 35.0,
            MinResearchValue = 30,
            MaxResearchValue = 80,
            Weight = 9,
            NamePatterns = ["Маяк {0}", "Ретранслятор {0}", "Столб {0}"],
            Descriptions =
            [
                "Столб уходит в небо, наверху мерно вспыхивает огонь без источника.",
                "Маяк сложен из материала, который не берёт ни резец, ни лазер.",
                "Он передаёт один и тот же короткий сигнал на неизвестной частоте.",
            ],
            Stories =
            [
                "Маяк старше любой известной карты сектора и всё ещё указывает на что-то.",
                "Те, кто пытался его разобрать, оставили только обугленные инструменты.",
            ],
        },
        new StructureDefinition
        {
            Id = "temple_ruin",
            DisplayName = "Храм",
            Kind = StructureKind.Temple,
            CompatibleBiomes = [PlanetType.Desert, PlanetType.Jungle, PlanetType.Oceanic, PlanetType.Exotic, PlanetType.Rocky],
            Conditions = [StructureCondition.Intact, StructureCondition.Damaged, StructureCondition.Ruined, StructureCondition.Buried],
            Hazards = StructureHazard.Predators | StructureHazard.Collapse,
            LootKind = StructureLootKind.Artifacts,
            MinFootprintMeters = 35.0,
            MaxFootprintMeters = 150.0,
            MinHeightMeters = 10.0,
            MaxHeightMeters = 55.0,
            MinResearchValue = 30,
            MaxResearchValue = 85,
            Weight = 10,
            NamePatterns = ["Храм {0}", "Святилище {0}", "Алтарь {0}"],
            Descriptions =
            [
                "Колоннада ведёт к пустому алтарю, на стенах — стёртые символы Архитектора.",
                "Купол храма треснул, но эхо внутри всё ещё повторяет шаги с задержкой.",
                "Вдоль стен стоят ниши с дарами, которым сотни лет.",
            ],
            Stories =
            [
                "Службы шли здесь ещё тогда, когда станции сектора были чертежами.",
                "Паломники оставили записи: «Архитектор молчит, но слышит».",
            ],
        },
        new StructureDefinition
        {
            Id = "research_laboratory",
            DisplayName = "Лаборатория",
            Kind = StructureKind.Laboratory,
            CompatibleBiomes = [PlanetType.Ice, PlanetType.Rocky, PlanetType.Toxic, PlanetType.Exotic, PlanetType.Radioactive],
            Conditions = [StructureCondition.Intact, StructureCondition.Damaged, StructureCondition.Ruined],
            Hazards = StructureHazard.Radiation | StructureHazard.ToxicSpores,
            LootKind = StructureLootKind.ScienceData,
            MinFootprintMeters = 18.0,
            MaxFootprintMeters = 70.0,
            MinHeightMeters = 5.0,
            MaxHeightMeters = 20.0,
            MinResearchValue = 35,
            MaxResearchValue = 90,
            Weight = 9,
            NamePatterns = ["Лаборатория {0}", "Модуль {0}", "Институт {0}"],
            Descriptions =
            [
                "Гермодвери заклинены, за ними — стеллажи с пробами и разбитые колбы.",
                "Модуль выкрашен в цвета научного отдела, но давно перекрашен ржавчиной.",
                "Снаружи — антенна и оплавленная корма челнока.",
            ],
            Stories =
            [
                "Персонал эвакуировали за сутки до того, как эксперимент вышел из-под контроля.",
                "В журнале последняя запись сделана дважды — в разные даты, одним и тем же почерком.",
            ],
        },
        new StructureDefinition
        {
            Id = "military_outpost",
            DisplayName = "Аванпост",
            Kind = StructureKind.Outpost,
            CompatibleBiomes =
            [
                PlanetType.Rocky, PlanetType.Desert, PlanetType.Ice, PlanetType.Toxic,
                PlanetType.Radioactive, PlanetType.Volcanic,
            ],
            Conditions = [StructureCondition.Intact, StructureCondition.Damaged, StructureCondition.Ruined],
            Hazards = StructureHazard.AutomatedDefense | StructureHazard.Collapse,
            LootKind = StructureLootKind.Supplies,
            MinFootprintMeters = 25.0,
            MaxFootprintMeters = 95.0,
            MinHeightMeters = 6.0,
            MaxHeightMeters = 24.0,
            MinResearchValue = 15,
            MaxResearchValue = 55,
            Weight = 11,
            NamePatterns = ["Аванпост {0}", "Блокпост {0}", "Застава {0}"],
            Descriptions =
            [
                "Бетонный бункер с заклинившей турелью и оплавленной дверью.",
                "Стены в эмблемах Империи Зари, внутри — пустые койки и запертый оружейный сейф.",
                "Над воротами мигает дежурный огонь: питание ещё есть.",
            ],
            Stories =
            [
                "Гарнизон сняли приказом, о котором никто не успел прочитать.",
                "Автоматика всё ещё считает периметр охраняемым объектом.",
            ],
        },
        new StructureDefinition
        {
            Id = "sealed_vault",
            DisplayName = "Запечатанное хранилище",
            Kind = StructureKind.Vault,
            CompatibleBiomes = [PlanetType.Rocky, PlanetType.Exotic, PlanetType.Radioactive, PlanetType.Ice],
            Conditions = [StructureCondition.Intact, StructureCondition.Buried, StructureCondition.Collapsed],
            Hazards = StructureHazard.AutomatedDefense | StructureHazard.Radiation | StructureHazard.Collapse,
            LootKind = StructureLootKind.Artifacts,
            MinFootprintMeters = 20.0,
            MaxFootprintMeters = 85.0,
            MinHeightMeters = 6.0,
            MaxHeightMeters = 28.0,
            MinResearchValue = 40,
            MaxResearchValue = 95,
            Weight = 6,
            NamePatterns = ["Хранилище {0}", "Схрон {0}", "Вольт {0}"],
            Descriptions =
            [
                "Круглая дверь хранилища заперта изнутри; снаружи — три уровня защиты.",
                "Ни швов, ни ручек: только паз под ключ, которого нет в каталогах.",
                "Стены хранилища поглощают свет фонаря и почти не греются.",
            ],
            Stories =
            [
                "Хранилище старше колонии: его нашли, а не построили.",
                "Внутри, судя по датчикам, что-то ещё работает от собственного питания.",
            ],
        },
    ];

    /// <summary>Все типы структур в порядке каталога.</summary>
    public static IReadOnlyList<StructureDefinition> Structures => Definitions;

    /// <summary>Ищет тип структуры по идентификатору.</summary>
    /// <param name="id">Идентификатор из <see cref="StructureDefinition.Id"/>.</param>
    /// <returns>Описание типа или <see langword="null"/>.</returns>
    public static StructureDefinition? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            if (string.Equals(Definitions[i].Id, id, StringComparison.Ordinal))
            {
                return Definitions[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет, совместим ли тип структуры с биомом планеты.</summary>
    /// <param name="definition">Описание типа.</param>
    /// <param name="biome">Тип планеты.</param>
    public static bool SupportsBiome(StructureDefinition definition, PlanetType biome)
    {
        for (int i = 0; i < definition.CompatibleBiomes.Count; i++)
        {
            if (definition.CompatibleBiomes[i] == biome)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает шаблоны текста лута для указанного вида лута.</summary>
    /// <param name="lootKind">Вид лута.</param>
    public static IReadOnlyList<string> GetLootTexts(StructureLootKind lootKind) => lootKind switch
    {
        StructureLootKind.Scrap => ScrapLootTexts,
        StructureLootKind.Minerals => MineralLootTexts,
        StructureLootKind.ScienceData => ScienceLootTexts,
        StructureLootKind.Artifacts => ArtifactLootTexts,
        StructureLootKind.Supplies => SuppliesLootTexts,
        _ => NoLootTexts,
    };
}