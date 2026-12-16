using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Items;

namespace DarkSpace.Core.Inventory;

/// <summary>
/// Детерминированный каталог предметов инвентаря и выживания.
/// </summary>
/// <remarks>
/// Идентификаторы 0–23 совместимы с базовым <see cref="ItemCatalog"/> и никогда не переиспользуются.
/// Новые ресурсы, инструменты, расходники и модули занимают id ≥ 24. Порядок массива соответствует
/// возрастанию <see cref="ItemDef.Id"/>; каталог не зависит от культуры и рантайма.
/// </remarks>
public static class ItemDefs
{
    /// <summary>Версия каталога предметов (для будущей миграции сейва).</summary>
    public const int CatalogVersion = 1;

    /// <summary>Мультитул «Архитектор-универсал» Mk-I (стартовый).</summary>
    public const int MultitoolMkIId = 24;

    /// <summary>Мультитул «Архитектор-универсал» Mk-II (с буром).</summary>
    public const int MultitoolMkIIId = 25;

    /// <summary>Мультитул «Архитектор-универсал» Mk-III (редкоземы, обсидиан).</summary>
    public const int MultitoolMkIIIId = 26;

    /// <summary>Камни (barren).</summary>
    public const int StoneId = 27;

    /// <summary>Железная руда.</summary>
    public const int IronOreId = 28;

    /// <summary>Никель.</summary>
    public const int NickelId = 29;

    /// <summary>Медь.</summary>
    public const int CopperId = 30;

    /// <summary>Редкоземельные металлы (редкий ресурс, нужен Mk-III).</summary>
    public const int RareEarthMetalsId = 31;

    /// <summary>Кремний/кварц.</summary>
    public const int QuartzId = 32;

    /// <summary>Дерево (Землеподобные).</summary>
    public const int WoodId = 33;

    /// <summary>Волокно (Землеподобные).</summary>
    public const int FiberId = 34;

    /// <summary>Растения.</summary>
    public const int PlantsId = 35;

    /// <summary>Растительная еда (съедобный ресурс).</summary>
    public const int PlantFoodId = 36;

    /// <summary>Вода (съедобный/технический ресурс).</summary>
    public const int WaterId = 37;

    /// <summary>Песок (дюны).</summary>
    public const int SandId = 38;

    /// <summary>Сырая нефть (редкий ресурс дюн, пахнет сероводородом).</summary>
    public const int CrudeOilId = 39;

    /// <summary>Лёд.</summary>
    public const int IceId = 40;

    /// <summary>Метан (лёд/клатраты, нужен бур).</summary>
    public const int MethaneId = 41;

    /// <summary>Сера (вулканические).</summary>
    public const int SulfurId = 42;

    /// <summary>Базальт.</summary>
    public const int BasaltId = 43;

    /// <summary>Обсидиан.</summary>
    public const int ObsidianId = 44;

    /// <summary>Кислотные реагенты (токсичные).</summary>
    public const int AcidReagentsId = 45;

    /// <summary>Уранит (радиоактивные).</summary>
    public const int UraniumId = 46;

    /// <summary>Кристаллы (экзотические).</summary>
    public const int CrystalsId = 47;

    /// <summary>Изотопы (радиоактивные/экзотические).</summary>
    public const int IsotopesId = 48;

    /// <summary>Соль (дюны).</summary>
    public const int SaltId = 49;

    /// <summary>Криосоли (лёд).</summary>
    public const int CryoSaltsId = 50;

    /// <summary>Биотоксины (токсичные).</summary>
    public const int BiotoxinsId = 51;

    /// <summary>Редкие газы (токсичные/экзотические).</summary>
    public const int RareGasesId = 52;

    /// <summary>Экзотические элементы (экзотические миры).</summary>
    public const int ExoticElementsId = 53;

    /// <summary>Кислородный картридж (+120 секунд O2).</summary>
    public const int OxygenCartridgeId = 54;

    /// <summary>Кислородный баллон малый (+600 секунд O2).</summary>
    public const int OxygenTankSmallId = 55;

    /// <summary>Батарея скафандра (+50 энергии).</summary>
    public const int SuitBatteryId = 56;

    /// <summary>Фильтр скафандра (снижает пыль/токсины).</summary>
    public const int FilterId = 57;

    /// <summary>Обогреватель скафандра.</summary>
    public const int HeaterId = 58;

    /// <summary>Охладитель скафандра.</summary>
    public const int CoolerId = 59;

    /// <summary>Антирад (снижает дозу радиации).</summary>
    public const int AntiRadId = 60;

    /// <summary>Стимулятор (небольшое лечение).</summary>
    public const int StimulantId = 61;

    /// <summary>«Конвертор воздуха» — модуль дыхания на пригодной атмосфере.</summary>
    public const int AirConverterId = 62;

    /// <summary>Подарочная коробка (вес упаковки; содержимое учитывается отдельно).</summary>
    public const int GiftBoxId = 63;

    /// <summary>Дозиметр скафандра (показывает мощность дозы и накопленную дозу).</summary>
    public const int DosimeterId = 64;

    /// <summary>Радиационная защита скафандра (снижает набор дозы).</summary>
    public const int RadiationShieldId = 65;

    private static readonly ToolMode[] NoToolModes = Array.Empty<ToolMode>();
    private static readonly ToolMode[] BasicToolModes = { ToolMode.Mining, ToolMode.Harvest, ToolMode.Scan };
    private static readonly ToolMode[] AdvancedToolModes = { ToolMode.Mining, ToolMode.Harvest, ToolMode.Scan, ToolMode.Drill };

    private static readonly ItemDef[] Entries = BuildEntries();

    /// <summary>Количество предметов в каталоге (включая базовые 0–23).</summary>
    public static int Count => Entries.Length;

    /// <summary>Полный список предметов в порядке возрастания id (только для чтения).</summary>
    public static IReadOnlyList<ItemDef> All => Entries;

    /// <summary>Возвращает предмет по идентификатору.</summary>
    /// <param name="id">Идентификатор предмета.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если предмета с таким id нет.</exception>
    public static ItemDef GetById(int id)
    {
        if ((uint)id >= (uint)Entries.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, $"Нет предмета с id={id}.");
        }

        return Entries[id];
    }

    /// <summary>Пытается получить предмет по идентификатору.</summary>
    /// <param name="id">Идентификатор предмета.</param>
    /// <param name="definition">Определение предмета или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если предмет существует.</returns>
    public static bool TryGet(int id, [NotNullWhen(true)] out ItemDef? definition)
    {
        if ((uint)id < (uint)Entries.Length)
        {
            definition = Entries[id];
            return true;
        }

        definition = null;
        return false;
    }

    private static ItemDef[] BuildEntries()
    {
        var defs = new List<ItemDef>(64);

        for (int id = 0; id < ItemCatalog.Count; id++)
        {
            defs.Add(BuildBase(ItemCatalog.GetById(id)));
        }

        defs.Add(new ItemDef(MultitoolMkIId, "Мультитул «Архитектор-универсал» Mk-I", InventoryItemKind.Multitool,
            ItemRarity.Common, 4.0, 1, 1200, ToolTier.MkI, BasicToolModes, null, true, 100,
            "Добыча (лазер), сбор, скан. Твёрдость 1.",
            "Универсальный. Как швейцарский нож, только умеет в геологию и не умеет открывать пиво."));
        defs.Add(new ItemDef(MultitoolMkIIId, "Мультитул «Архитектор-универсал» Mk-II", InventoryItemKind.Multitool,
            ItemRarity.Uncommon, 4.8, 1, 4200, ToolTier.MkII, AdvancedToolModes, null, true, 150,
            "То же + бур. Твёрдость 2.",
            "Теперь с буром. Проблема не в твёрдости породы, а в твёрдости ваших намерений."));
        defs.Add(new ItemDef(MultitoolMkIIIId, "Мультитул «Архитектор-универсал» Mk-III", InventoryItemKind.Multitool,
            ItemRarity.Rare, 5.5, 1, 12500, ToolTier.MkIII, AdvancedToolModes, null, true, 200,
            "Редкоземы, обсидиан, расширенный скан. Твёрдость 3.",
            "Берёт всё, кроме ответственности. Её, как известно, не добывают."));

        defs.Add(Resource(StoneId, "Камни", 0.6, 8, "Обычные камни. Основа основ: из них можно сделать всё, кроме смысла."));
        defs.Add(Resource(IronOreId, "Железная руда", 1.2, 18, "Ржавеет даже в вакууме — это талант."));
        defs.Add(Resource(NickelId, "Никель", 1.0, 22, "Металл с характером: блестит и не отвечает на вопросы."));
        defs.Add(Resource(CopperId, "Медь", 1.1, 20, "Проводит ток и слухи. Второе — лучше."));
        defs.Add(Resource(RareEarthMetalsId, "Редкоземельные металлы", 0.9, 95, "Редкие, дорогие и очень не любят Mk-I. Требуют Mk-III.", 50, null, ItemRarity.Rare));
        defs.Add(Resource(QuartzId, "Кремний и кварц", 0.8, 14, "Песок, который слишком много о себе думает."));
        defs.Add(Resource(WoodId, "Дерево", 0.8, 10, "Настоящая древесина. В космосе — почти роскошь."));
        defs.Add(Resource(FiberId, "Волокно", 0.3, 8, "Из него вяжут верёвки, ткань и оправдания."));
        defs.Add(Resource(PlantsId, "Растения", 0.4, 12, "Флора. Иногда ядовитая, иногда просто грустная."));
        defs.Add(Resource(PlantFoodId, "Растительная еда", 0.5, 15, "Съедобно. На вкус как отчёт о прибыли: сухо, но полезно.",
            50, new ConsumableEffect(ConsumableEffectKind.Heal, 8)));
        defs.Add(Resource(WaterId, "Вода", 0.6, 6, "Мокро. Внезапно — ценнее многих металлов.",
            20, new ConsumableEffect(ConsumableEffectKind.Heal, 4)));
        defs.Add(Resource(SandId, "Песок", 0.7, 5, "Дюны. Много. Везде. Он уже победил."));
        defs.Add(Resource(CrudeOilId, "Сырая нефть", 1.5, 70,
            "Пахнет тухлыми яйцами (H₂S), а местные называют это ароматом прибыли.", 20, null, ItemRarity.Rare));
        defs.Add(Resource(IceId, "Лёд", 1.0, 8, "Замёрзшая вода. План Б для любой пустыни."));
        defs.Add(Resource(MethaneId, "Метан", 0.8, 32, "Газ в клатратах. Требует бур Mk-II, иначе только нюхать.", 20, null, ItemRarity.Uncommon));
        defs.Add(Resource(SulfurId, "Сера", 0.9, 28, "Жёлтая, горячая, с характером вулкана."));
        defs.Add(Resource(BasaltId, "Базальт", 1.3, 11, "Порода, которая прошла огонь и не жалуется."));
        defs.Add(Resource(ObsidianId, "Обсидиан", 1.1, 55, "Острый, как несогласие на планёрке. Нужен Mk-III.", 30, null, ItemRarity.Rare));
        defs.Add(Resource(AcidReagentsId, "Кислотные реагенты", 0.8, 38, "Не трогать. Особенно языком.", 30, null, ItemRarity.Uncommon));
        defs.Add(Resource(UraniumId, "Уранит", 1.6, 85, "Светится от счастья. И от радиации. Это одно и то же.", 20, null, ItemRarity.Rare));
        defs.Add(Resource(CrystalsId, "Кристаллы", 0.6, 90, "Красиво. Дорого. Слегка неправильно.", 30, null, ItemRarity.Rare));
        defs.Add(Resource(IsotopesId, "Изотопы", 0.7, 80, "Нестабильные, как планы на отпуск.", 20, null, ItemRarity.Rare));
        defs.Add(Resource(SaltId, "Соль", 0.9, 9, "Дюны и слёзы. В основном дюны."));
        defs.Add(Resource(CryoSaltsId, "Криосоли", 0.9, 24, "Соль, которая прошла криотерапию."));
        defs.Add(Resource(BiotoxinsId, "Биотоксины", 0.7, 48, "Пахнет жизнью. Той самой, что хочет вас переварить.", 20, null, ItemRarity.Uncommon));
        defs.Add(Resource(RareGasesId, "Редкие газы", 0.5, 60, "Вдохните — и больше не придётся.", 20, null, ItemRarity.Rare));
        defs.Add(Resource(ExoticElementsId, "Экзотические элементы", 0.8, 120, "Таблица Менделеева смотрит на них и плачет.", 20, null, ItemRarity.Epic));

        defs.Add(Consumable(OxygenCartridgeId, "Кислородный картридж", 0.5, 10, 40,
            new ConsumableEffect(ConsumableEffectKind.Oxygen, 120), "Кислород +120 с.",
            "Маленький, но держит вас живым чуть дольше, чем дедлайн."));
        defs.Add(Consumable(OxygenTankSmallId, "Кислородный баллон (малый)", 2.5, 1, 160,
            new ConsumableEffect(ConsumableEffectKind.Oxygen, 600), "Кислород +600 с.",
            "Рекомендован всем, кто планирует дышать."));
        defs.Add(Consumable(SuitBatteryId, "Батарея скафандра", 0.7, 10, 60,
            new ConsumableEffect(ConsumableEffectKind.Energy, 50), "Энергия скафандра +50.",
            "Внутри — немного энергии. Снаружи — немного надежды."));
        defs.Add(new ItemDef(FilterId, "Фильтр скафандра", InventoryItemKind.SuitModule, ItemRarity.Common,
            0.8, 1, 140, ToolTier.None, NoToolModes, null, true, 0,
            "Снижает расход O2 в пыли и урон от токсинов.",
            "Задерживает пыль, токсины и часть вопросов к производителю."));
        defs.Add(new ItemDef(HeaterId, "Обогреватель скафандра", InventoryItemKind.SuitModule, ItemRarity.Uncommon,
            1.2, 1, 260, ToolTier.None, NoToolModes, null, true, 0,
            "Снижает расход энергии на обогрев на 50 %.",
            "Греет. Примерно так же, как обещания — успокаивает."));
        defs.Add(new ItemDef(CoolerId, "Охладитель скафандра", InventoryItemKind.SuitModule, ItemRarity.Uncommon,
            1.4, 1, 280, ToolTier.None, NoToolModes, null, true, 0,
            "Снижает расход энергии на охлаждение на 50 %.",
            "Создан для планет, где местная погода хочет вас зажарить."));
        defs.Add(Consumable(AntiRadId, "Антирад", 0.3, 10, 75,
            new ConsumableEffect(ConsumableEffectKind.AntiRadiation, 50), "Доза радиации −50.",
            "Таблетка от плохих решений. Плохие решения остаются."));
        defs.Add(Consumable(StimulantId, "Стимулятор «Бодрость»", 0.2, 10, 85,
            new ConsumableEffect(ConsumableEffectKind.Heal, 20), "Здоровье +20.",
            "Побочный эффект: уверенность, что вы успеете. Обычно не успеваете."));
        defs.Add(new ItemDef(AirConverterId, "Конвертор воздуха", InventoryItemKind.SuitModule, ItemRarity.Uncommon,
            1.5, 1, 1500, ToolTier.None, NoToolModes, null, true, 0,
            "Превращает пригодную атмосферу в кислород, пока есть энергия скафандра.",
            "На Землеподобных дышит за вас. На barren честно молчит и стоит."));
        defs.Add(new ItemDef(GiftBoxId, "Подарочная коробка", InventoryItemKind.GiftBox, ItemRarity.Common,
            0.2, 1, 30, ToolTier.None, NoToolModes, null, false, 0,
            "Хранит упакованные предметы и записку.",
            "Внутри может быть что угодно, кроме квестовых предметов и вашей совести."));
        defs.Add(new ItemDef(DosimeterId, "Дозиметр скафандра", InventoryItemKind.SuitModule, ItemRarity.Common,
            0.4, 1, 220, ToolTier.None, NoToolModes, null, true, 0,
            "Показывает мощность дозы (мкЗв/ч) и накопленную дозу.",
            "Щёлкает тем громче, чем ближе вы к тому, чтобы стать экспонатом."));
        defs.Add(new ItemDef(RadiationShieldId, "Радиационная защита скафандра", InventoryItemKind.SuitModule,
            ItemRarity.Uncommon, 1.8, 1, 640, ToolTier.None, NoToolModes, null, true, 0,
            "Снижает набор дозы радиации на 65 %.",
            "Свинец в правильной пропорции: тяжёлый, скучный, спасает."));

        ItemDef[] entries = defs.ToArray();
        Array.Sort(entries, static (left, right) => left.Id.CompareTo(right.Id));
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].Id != i)
            {
                throw new InvalidOperationException($"Каталог инвентаря нарушен: id={entries[i].Id} на позиции {i}.");
            }
        }

        return entries;
    }

    private static ItemDef BuildBase(Item item)
    {
        InventoryItemKind kind = item.Category switch
        {
            ItemCategory.Weapon => InventoryItemKind.Weapon,
            ItemCategory.Armor => InventoryItemKind.Armor,
            ItemCategory.ShipModule => InventoryItemKind.ShipModule,
            ItemCategory.Consumable => InventoryItemKind.Consumable,
            ItemCategory.QuestItem => InventoryItemKind.QuestItem,
            ItemCategory.Relic => InventoryItemKind.Relic,
            _ => InventoryItemKind.Resource,
        };

        int stackMax = kind switch
        {
            InventoryItemKind.Consumable => 10,
            InventoryItemKind.Resource => 50,
            _ => 1,
        };

        ToolTier tier = item.Id switch
        {
            0 => ToolTier.MkI,
            2 => ToolTier.MkI,
            1 => ToolTier.MkII,
            3 => ToolTier.MkIII,
            _ => ToolTier.None,
        };

        ConsumableEffect? consumable = item.Id switch
        {
            12 => new ConsumableEffect(ConsumableEffectKind.Heal, 40),
            14 => new ConsumableEffect(ConsumableEffectKind.Heal, 10),
            15 => new ConsumableEffect(ConsumableEffectKind.Energy, 30),
            _ => null,
        };

        bool giftable = kind != InventoryItemKind.QuestItem && kind != InventoryItemKind.GiftBox;
        return new ItemDef(item.Id, item.Name, kind, item.Rarity, item.Weight, stackMax, item.BaseValue,
            tier, NoToolModes, consumable, giftable, 0, item.Effect, item.Description);
    }

    private static ItemDef Resource(
        int id,
        string name,
        double weightKg,
        double baseValue,
        string description,
        int stackMax = 50,
        ConsumableEffect? consumable = null,
        ItemRarity rarity = ItemRarity.Common)
        => new(id, name, InventoryItemKind.Resource, rarity, weightKg, stackMax, baseValue,
            ToolTier.None, NoToolModes, consumable, true, 0,
            consumable is null ? "Ресурс для крафта, контрактов и продажи." : "Съедобный ресурс.",
            description);

    private static ItemDef Consumable(
        int id,
        string name,
        double weightKg,
        int stackMax,
        double baseValue,
        ConsumableEffect effect,
        string effectText,
        string description)
        => new(id, name, InventoryItemKind.Consumable, ItemRarity.Common, weightKg, stackMax, baseValue,
            ToolTier.None, NoToolModes, effect, true, 0, effectText, description);
}
