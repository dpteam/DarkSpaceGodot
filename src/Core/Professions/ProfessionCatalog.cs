using System;
using System.Collections.Generic;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Professions;

/// <summary>
/// Детерминированный каталог профессий Phase 0 (13 профессий, фиксированный порядок).
/// </summary>
/// <remarks>
/// <para>
/// Каталог — чистые данные без движка, сети и системных часов. Ссылки на предметы инвентаря
/// берутся из <see cref="ItemDefs"/>, а рецепты — строковыми идентификаторами кукинг-каталога,
/// поэтому модуль профессий не зависит от реализации готовки.
/// </para>
/// <para>
/// При изменении состава/названий нужно повысить <see cref="ContentVersion"/>; тесты проверяют
/// уникальность идентификаторов, диапазоны уровней, скидок и талантов.
/// </para>
/// </remarks>
public static class ProfessionCatalog
{
    /// <summary>Версия каталога профессий для будущей миграции сейва.</summary>
    public const int ContentVersion = 1;

    /// <summary>Максимальный уровень профессии.</summary>
    public const int MaxLevel = 20;

    /// <summary>Максимальный уровень отдельного навыка.</summary>
    public const int MaxSkillLevel = 10;

    /// <summary>Максимальная скидка профессии, проценты.</summary>
    public const int MaxDiscountPercent = 50;

    private static readonly ProfessionDefinition[] Definitions = Build();

    /// <summary>Все профессии в фиксированном порядке.</summary>
    public static IReadOnlyList<ProfessionDefinition> All => Definitions;

    /// <summary>Количество профессий.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Ищет профессию по стабильному строковому идентификатору.</summary>
    /// <param name="id">Идентификатор вида <c>mechanic</c>.</param>
    /// <returns>Определение или <see langword="null"/>.</returns>
    public static ProfessionDefinition? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            if (string.Equals(Definitions[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Definitions[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает определение профессии по перечислению.</summary>
    /// <param name="kind">Профессия.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если профессия неизвестна каталогу.</exception>
    public static ProfessionDefinition Get(ProfessionKind kind)
    {
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Kind == kind)
            {
                return Definitions[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Профессия отсутствует в каталоге.");
    }

    /// <summary>Проверяет, что профессия есть в каталоге.</summary>
    /// <param name="kind">Профессия.</param>
    public static bool Contains(ProfessionKind kind)
    {
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Проверяет целостность каталога и возвращает список проблем (пустой — всё корректно).
    /// </summary>
    /// <remarks>Метод не бросает исключений и используется тестами и будущим редактором контента.</remarks>
    public static IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<ProfessionKind>();
        var perks = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < Definitions.Length; i++)
        {
            ProfessionDefinition definition = Definitions[i];
            if (!ids.Add(definition.Id))
            {
                issues.Add($"Повторяющийся id профессии: {definition.Id}.");
            }

            if (!kinds.Add(definition.Kind))
            {
                issues.Add($"Повторяющаяся профессия: {definition.Kind}.");
            }

            if (definition.Skills.Count == 0)
            {
                issues.Add($"У профессии {definition.Id} нет навыков.");
            }

            if (definition.Perks.Count == 0)
            {
                issues.Add($"У профессии {definition.Id} нет перков.");
            }

            if (definition.StartingEquipment.Count == 0)
            {
                issues.Add($"У профессии {definition.Id} нет стартового оборудования.");
            }

            if (definition.StartingRecipes.Count == 0)
            {
                issues.Add($"У профессии {definition.Id} нет стартовых рецептов.");
            }

            if (definition.Discounts.Count == 0)
            {
                issues.Add($"У профессии {definition.Id} нет скидок.");
            }

            if (definition.Abilities.Count == 0)
            {
                issues.Add($"У профессии {definition.Id} нет уникальных взаимодействий.");
            }

            foreach (ProfessionSkill skill in definition.Skills)
            {
                if (skill.Level < 1 || skill.Level > MaxSkillLevel)
                {
                    issues.Add($"Навык {skill.Skill} профессии {definition.Id} вне 1..{MaxSkillLevel}.");
                }
            }

            foreach (ProfessionPerk perk in definition.Perks)
            {
                if (!perks.Add(perk.Id))
                {
                    issues.Add($"Повторяющийся id перка: {perk.Id}.");
                }

                if (perk.RequiredLevel < 1 || perk.RequiredLevel > MaxLevel)
                {
                    issues.Add($"Перк {perk.Id} имеет уровень вне 1..{MaxLevel}.");
                }
            }

            foreach (ProfessionItem item in definition.StartingEquipment)
            {
                if (item.Count <= 0)
                {
                    issues.Add($"Предмет {item.ItemId} профессии {definition.Id} имеет неположительное количество.");
                }
            }

            foreach (ProfessionDiscount discount in definition.Discounts)
            {
                if (discount.Percent < 0 || discount.Percent > MaxDiscountPercent)
                {
                    issues.Add($"Скидка {discount.Category} профессии {definition.Id} вне 0..{MaxDiscountPercent}.");
                }
            }

            foreach (ProfessionAptitudeScore aptitude in definition.AptitudeScore)
            {
                if (!double.IsFinite(aptitude.Value01) || aptitude.Value01 < 0.0 || aptitude.Value01 > 1.0)
                {
                    issues.Add($"Талант {aptitude.Aptitude} профессии {definition.Id} вне 0..1.");
                }
            }

            if (!double.IsFinite(definition.ExperienceMultiplier)
                || definition.ExperienceMultiplier < 0.75
                || definition.ExperienceMultiplier > 1.35)
            {
                issues.Add($"Множитель опыта профессии {definition.Id} вне 0.75..1.35.");
            }

            if (definition.StartingLevel < 1 || definition.StartingLevel > MaxLevel)
            {
                issues.Add($"Стартовый уровень профессии {definition.Id} вне 1..{MaxLevel}.");
            }
        }

        return issues;
    }

    private static ProfessionDefinition[] Build()
    {
        return
        [
            Create(
                ProfessionKind.Cook,
                "cook",
                "Повар",
                "Готовит из чего угодно что-угодно. Иногда это даже съедобно.",
                "Если это не еда, значит, вы просто неправильно её приготовили.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Cooking, 5),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 3),
                    new ProfessionSkill(ProfessionSkillKind.Trade, 2),
                ],
                [
                    new ProfessionPerk("perk-taste-memory", "Память на вкус", "Различает свежесть и ядовитость по запаху.", 1),
                    new ProfessionPerk("perk-perfect-sear", "Идеальная корочка", "Шанс шедевра растёт на 10 %.", 4),
                    new ProfessionPerk("perk-soup-for-soul", "Суп для души", "Еда восстанавливает настроение всей команды.", 8),
                ],
                [
                    new ProfessionItem(ItemDefs.PlantFoodId, 4),
                    new ProfessionItem(ItemDefs.WaterId, 3),
                    new ProfessionItem(ItemDefs.SaltId, 2),
                    new ProfessionItem(ItemDefs.IceId, 1),
                ],
                ["recipe-field-stew", "recipe-charred-skewer"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Food, 15),
                    new ProfessionDiscount(ProfessionDiscountCategory.Luxuries, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.CookingInsight, "Кулинарное чутьё",
                        "Блюда получают бонус к качеству, а провал реже становится отравой."),
                    new ProfessionAbility(ProfessionAbilityKind.IngredientSense, "Нос на ингредиенты",
                        "Определяет свежесть и токсичность образца без лаборатории."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Cooking, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Science, 0.25),
                    new ProfessionAptitudeScore(ProfessionAptitude.Trade, 0.20),
                ],
                1.10),

            Create(
                ProfessionKind.Mechanic,
                "mechanic",
                "Механик",
                "Чинит всё, что имеет хотя бы два болта. Или один, если очень надо.",
                "Не работает? Значит, вы ещё не били по этому месту достаточно уверенно.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Mechanics, 5),
                    new ProfessionSkill(ProfessionSkillKind.Computers, 4),
                    new ProfessionSkill(ProfessionSkillKind.Engineering, 3),
                ],
                [
                    new ProfessionPerk("perk-archi16-whisperer", "Шёпот «Архи-16»", "Компьютер слушается с первого раза. Обычно.", 1),
                    new ProfessionPerk("perk-jury-rig", "На честном слове", "Временный ремонт держится вдвое дольше.", 3),
                    new ProfessionPerk("perk-bypass", "Обходной путь", "Взлом техники без лишнего шума.", 6),
                ],
                [
                    new ProfessionItem(ItemDefs.MultitoolMkIId, 1),
                    new ProfessionItem(ItemDefs.SuitBatteryId, 3),
                    new ProfessionItem(ItemDefs.FilterId, 1),
                ],
                ["recipe-emergency-paste"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Tools, 15),
                    new ProfessionDiscount(ProfessionDiscountCategory.Computers, 10),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.ComputerOverride, "Перепрошивка «Архи-16»",
                        "Быстрее разбирает i4004-подобные команды и обходит защиту бортового компьютера."),
                    new ProfessionAbility(ProfessionAbilityKind.RepairBonus, "Ремонт на коленке",
                        "Чинит технику дешевле и быстрее остальных профессий."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Repair, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Hacking, 0.85),
                    new ProfessionAptitudeScore(ProfessionAptitude.Computers, 0.80),
                    new ProfessionAptitudeScore(ProfessionAptitude.Engineering, 0.55),
                ],
                1.05),

            Create(
                ProfessionKind.Pilot,
                "pilot",
                "Пилот",
                "Кресло, штурвал и уверенность, что посадка — это тоже полёт, просто короче.",
                "Чёрный ящик пишут те, кто выжил. Я предпочитаю не давать им материала.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Piloting, 5),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 3),
                    new ProfessionSkill(ProfessionSkillKind.Combat, 2),
                ],
                [
                    new ProfessionPerk("perk-gravity-sense", "Чувство гравитации", "Манёвры в атмосфере точнее.", 1),
                    new ProfessionPerk("perk-soft-landing", "Мягкая посадка", "Посадка без повреждений корпуса.", 4),
                ],
                [
                    new ProfessionItem(ItemDefs.SuitBatteryId, 2),
                    new ProfessionItem(ItemDefs.OxygenTankSmallId, 1),
                ],
                ["recipe-protein-bar"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.ShipParts, 10),
                    new ProfessionDiscount(ProfessionDiscountCategory.Food, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.NavigationBonus, "Навигационное чутьё",
                        "Прокладывает курс с меньшим расходом топлива."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Piloting, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Combat, 0.30),
                    new ProfessionAptitudeScore(ProfessionAptitude.Science, 0.20),
                ],
                1.00),

            Create(
                ProfessionKind.Scientist,
                "scientist",
                "Учёный",
                "Сначала измеряет, потом трогает. Иногда наоборот, но это уже статья.",
                "Любопытство — это профессиональная деформация. И причина большинства шрамов.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Science, 5),
                    new ProfessionSkill(ProfessionSkillKind.Computers, 3),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 2),
                ],
                [
                    new ProfessionPerk("perk-hypothesis", "Рабочая гипотеза", "Анализ образцов быстрее.", 1),
                    new ProfessionPerk("perk-peer-review", "Рецензия", "Находит слабые места в чужих данных.", 4),
                ],
                [
                    new ProfessionItem(ItemDefs.MultitoolMkIIId, 1),
                    new ProfessionItem(ItemDefs.DosimeterId, 1),
                ],
                ["recipe-nutrient-gel"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Computers, 10),
                    new ProfessionDiscount(ProfessionDiscountCategory.Medicine, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.ResearchBonus, "Научный метод",
                        "Быстрее исследует технологии и распознаёт аномалии."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Science, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Computers, 0.45),
                    new ProfessionAptitudeScore(ProfessionAptitude.Xenobiology, 0.30),
                ],
                1.00),

            Create(
                ProfessionKind.Medic,
                "medic",
                "Медик",
                "Лечит то, что ещё можно спасти, и документирует то, что уже нет.",
                "Не навреди. Если не получается — хотя бы не навреди дважды.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Medicine, 5),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 3),
                    new ProfessionSkill(ProfessionSkillKind.Science, 2),
                ],
                [
                    new ProfessionPerk("perk-triage", "Триаж", "Точнее оценивает тяжесть состояния.", 1),
                    new ProfessionPerk("perk-steady-hands", "Твёрдые руки", "Меньше осложнений при лечении.", 4),
                ],
                [
                    new ProfessionItem(ItemDefs.AntiRadId, 2),
                    new ProfessionItem(ItemDefs.StimulantId, 3),
                    new ProfessionItem(ItemDefs.OxygenCartridgeId, 2),
                ],
                ["recipe-herbal-tea"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Medicine, 20),
                    new ProfessionDiscount(ProfessionDiscountCategory.Food, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.MedicalBonus, "Полевая аптечка",
                        "Лечение эффективнее, а отравление переносится легче."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Medicine, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Science, 0.50),
                    new ProfessionAptitudeScore(ProfessionAptitude.Survival, 0.35),
                ],
                1.00),

            Create(
                ProfessionKind.Guard,
                "guard",
                "Солдат/охранник",
                "Порядок, дисциплина и очень громкий аргумент в кобуре.",
                "Проблема не в том, что я стреляю. Проблема в том, что вы стоите на линии.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Combat, 5),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 3),
                    new ProfessionSkill(ProfessionSkillKind.Mechanics, 2),
                ],
                [
                    new ProfessionPerk("perk-cover-fire", "Огонь на подавление", "Контроль толпы и коридоров.", 1),
                    new ProfessionPerk("perk-armor-drill", "Броневая выучка", "Меньше урона от осколков.", 4),
                ],
                [
                    new ProfessionItem(0, 1),
                    new ProfessionItem(ItemDefs.StimulantId, 2),
                    new ProfessionItem(ItemDefs.FilterId, 1),
                ],
                ["recipe-ration-reheat"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Weapons, 15),
                    new ProfessionDiscount(ProfessionDiscountCategory.Medicine, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.CombatBonus, "Уставной порядок",
                        "Бой и охрана объекта эффективнее, а паника в команде ниже."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Combat, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Repair, 0.25),
                    new ProfessionAptitudeScore(ProfessionAptitude.Survival, 0.40),
                ],
                0.95),

            Create(
                ProfessionKind.Trader,
                "trader",
                "Торговец",
                "Покупает дёшево, продаёт дорого и никогда не рассказывает, где именно взял.",
                "Всё имеет цену. Вопрос только в том, кто её назначит.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Trade, 5),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 2),
                    new ProfessionSkill(ProfessionSkillKind.Stealth, 2),
                ],
                [
                    new ProfessionPerk("perk-bulk-discount", "Оптовая скидка", "Закупка партией дешевле.", 1),
                    new ProfessionPerk("perk-silver-tongue", "Серебряный язык", "Лучшие цены в диалогах.", 4),
                ],
                [
                    new ProfessionItem(ItemDefs.SaltId, 4),
                    new ProfessionItem(ItemDefs.WaterId, 3),
                    new ProfessionItem(ItemDefs.GiftBoxId, 1),
                ],
                ["recipe-sweet-bun"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Luxuries, 25),
                    new ProfessionDiscount(ProfessionDiscountCategory.Food, 10),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.TradeBonus, "Торговый нюх",
                        "Покупает дешевле, продаёт дороже и видит фальшивые контракты."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Trade, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Smuggling, 0.35),
                    new ProfessionAptitudeScore(ProfessionAptitude.Preaching, 0.25),
                ],
                0.95),

            Create(
                ProfessionKind.Engineer,
                "engineer",
                "Инженер",
                "Строит то, что потом чинит механик. Обычно с более умным лицом.",
                "Если схема непонятна — значит, это ещё не схема, а концепция.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Engineering, 5),
                    new ProfessionSkill(ProfessionSkillKind.Mechanics, 4),
                    new ProfessionSkill(ProfessionSkillKind.Computers, 2),
                ],
                [
                    new ProfessionPerk("perk-load-balance", "Баланс нагрузки", "Энергосистемы стабильнее.", 1),
                    new ProfessionPerk("perk-modular", "Модульный подход", "Модернизация без штрафов.", 5),
                ],
                [
                    new ProfessionItem(ItemDefs.MultitoolMkIIId, 1),
                    new ProfessionItem(ItemDefs.SuitBatteryId, 2),
                ],
                ["recipe-protein-bar"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.ShipParts, 15),
                    new ProfessionDiscount(ProfessionDiscountCategory.Tools, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.EngineeringBonus, "Инженерный расчёт",
                        "Строит и улучшает станции/корабли с меньшим расходом ресурсов."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Engineering, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Repair, 0.70),
                    new ProfessionAptitudeScore(ProfessionAptitude.Computers, 0.50),
                ],
                1.00),

            Create(
                ProfessionKind.Xenobiologist,
                "xenobiologist",
                "Ксенобиолог",
                "Изучает чужие организмы. Иногда они изучают его в ответ.",
                "Не всякую находку стоит пробовать на вкус. Но кто-то же должен.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Xenobiology, 5),
                    new ProfessionSkill(ProfessionSkillKind.Science, 4),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 2),
                ],
                [
                    new ProfessionPerk("perk-field-notes", "Полевые заметки", "Образцы дают больше данных.", 1),
                    new ProfessionPerk("perk-safe-sample", "Безопасный образец", "Меньше риска заражения.", 4),
                ],
                [
                    new ProfessionItem(ItemDefs.MultitoolMkIId, 1),
                    new ProfessionItem(ItemDefs.BiotoxinsId, 2),
                    new ProfessionItem(ItemDefs.DosimeterId, 1),
                ],
                ["recipe-alien-salad"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Medicine, 10),
                    new ProfessionDiscount(ProfessionDiscountCategory.Food, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.XenobiologyBonus, "Чужая биология",
                        "Распознаёт опасные организмы и получает больше редких образцов."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Xenobiology, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Science, 0.70),
                    new ProfessionAptitudeScore(ProfessionAptitude.Cooking, 0.25),
                ],
                1.00),

            Create(
                ProfessionKind.Preacher,
                "preacher",
                "Священник/проповедник",
                "Несёт слово туда, где не работает оружие. Иногда вместе с оружием.",
                "Вера двигает горы. Кредиты двигают горы быстрее, но менее красиво.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Theology, 5),
                    new ProfessionSkill(ProfessionSkillKind.Medicine, 2),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 2),
                ],
                [
                    new ProfessionPerk("perk-sermon", "Проповедь", "Убеждает NPC без драки.", 1),
                    new ProfessionPerk("perk-last-rites", "Последние обряды", "Снимает страх и панику.", 4),
                ],
                [
                    new ProfessionItem(ItemDefs.GiftBoxId, 2),
                    new ProfessionItem(ItemDefs.WaterId, 2),
                    new ProfessionItem(ItemDefs.StimulantId, 1),
                ],
                ["recipe-herbal-tea"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Luxuries, 10),
                    new ProfessionDiscount(ProfessionDiscountCategory.Medicine, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.PreachingBonus, "Слово утешения",
                        "Лучше договаривается с сектантами и успокаивает экипаж."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Preaching, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Medicine, 0.30),
                    new ProfessionAptitudeScore(ProfessionAptitude.Trade, 0.20),
                ],
                0.90),

            Create(
                ProfessionKind.Smuggler,
                "smuggler",
                "Контрабандист",
                "Перевозит груз без документов. Иногда без груза, но тоже без документов.",
                "Таможня — это просто ещё один клиент с плохим настроением.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Stealth, 5),
                    new ProfessionSkill(ProfessionSkillKind.Trade, 4),
                    new ProfessionSkill(ProfessionSkillKind.Piloting, 3),
                ],
                [
                    new ProfessionPerk("perk-false-bottom", "Двойное дно", "Тайники вместительнее.", 1),
                    new ProfessionPerk("perk-clean-manifest", "Чистый манифест", "Проверки реже находят груз.", 4),
                ],
                [
                    new ProfessionItem(2, 1),
                    new ProfessionItem(ItemDefs.SuitBatteryId, 2),
                    new ProfessionItem(ItemDefs.GiftBoxId, 1),
                ],
                ["recipe-ration-reheat"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Contraband, 30),
                    new ProfessionDiscount(ProfessionDiscountCategory.Weapons, 10),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.SmugglingBonus, "Серые схемы",
                        "Скрытнее перевозит запрещённый груз и торгуется с чёрным рынком."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Smuggling, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Trade, 0.60),
                    new ProfessionAptitudeScore(ProfessionAptitude.Piloting, 0.45),
                ],
                1.00),

            Create(
                ProfessionKind.Miner,
                "miner",
                "Рудокоп",
                "Добывает руду, камень и опыт. В основном камень.",
                "Земля — это просто очень большой склад. Плохо организованный.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Mining, 5),
                    new ProfessionSkill(ProfessionSkillKind.Mechanics, 3),
                    new ProfessionSkill(ProfessionSkillKind.Survival, 3),
                ],
                [
                    new ProfessionPerk("perk-vein-sense", "Чутьё на жилу", "Реже проходит мимо руды.", 1),
                    new ProfessionPerk("perk-hard-hat", "Каска и упрямство", "Меньше урона от обвалов.", 4),
                ],
                [
                    new ProfessionItem(ItemDefs.MultitoolMkIIId, 1),
                    new ProfessionItem(ItemDefs.HeaterId, 1),
                    new ProfessionItem(ItemDefs.SuitBatteryId, 2),
                ],
                ["recipe-charred-skewer"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Tools, 20),
                    new ProfessionDiscount(ProfessionDiscountCategory.ShipParts, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.MiningBonus, "Породный инстинкт",
                        "Добывает больше руды и реже ломает инструмент."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Mining, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Repair, 0.35),
                    new ProfessionAptitudeScore(ProfessionAptitude.Survival, 0.50),
                ],
                0.95),

            Create(
                ProfessionKind.Scavenger,
                "scavenger",
                "Мусорщик",
                "Разбирает обломки и находит ценное там, где другие видят только хлам.",
                "Однажды я нашёл в трюме смысл жизни. Продал за двести кредитов.",
                [
                    new ProfessionSkill(ProfessionSkillKind.Survival, 5),
                    new ProfessionSkill(ProfessionSkillKind.Mechanics, 3),
                    new ProfessionSkill(ProfessionSkillKind.Stealth, 2),
                ],
                [
                    new ProfessionPerk("perk-scrap-luck", "Мусорная удача", "Больше находок в обломках.", 1),
                    new ProfessionPerk("perk-light-step", "Лёгкий шаг", "Меньше шума при обыске.", 4),
                ],
                [
                    new ProfessionItem(ItemDefs.MultitoolMkIId, 1),
                    new ProfessionItem(ItemDefs.FilterId, 1),
                    new ProfessionItem(ItemDefs.StimulantId, 1),
                ],
                ["recipe-emergency-paste"],
                [
                    new ProfessionDiscount(ProfessionDiscountCategory.Tools, 10),
                    new ProfessionDiscount(ProfessionDiscountCategory.Luxuries, 5),
                ],
                [
                    new ProfessionAbility(ProfessionAbilityKind.ScavengeBonus, "Разбор без потерь",
                        "Чаще находит редкие детали и упаковку при разборе обломков."),
                ],
                [
                    new ProfessionAptitudeScore(ProfessionAptitude.Scavenging, 1.0),
                    new ProfessionAptitudeScore(ProfessionAptitude.Repair, 0.30),
                    new ProfessionAptitudeScore(ProfessionAptitude.Stealth, 0.40),
                ],
                1.00),
        ];
    }

    private static ProfessionDefinition Create(
        ProfessionKind kind,
        string id,
        string displayName,
        string description,
        string motto,
        IReadOnlyList<ProfessionSkill> skills,
        IReadOnlyList<ProfessionPerk> perks,
        IReadOnlyList<ProfessionItem> startingEquipment,
        IReadOnlyList<string> startingRecipes,
        IReadOnlyList<ProfessionDiscount> discounts,
        IReadOnlyList<ProfessionAbility> abilities,
        IReadOnlyList<ProfessionAptitudeScore> aptitudes,
        double experienceMultiplier)
    {
        return new ProfessionDefinition
        {
            Kind = kind,
            Id = id,
            DisplayName = displayName,
            Description = description,
            Motto = motto,
            Skills = skills,
            Perks = perks,
            StartingEquipment = startingEquipment,
            StartingRecipes = startingRecipes,
            Discounts = discounts,
            Abilities = abilities,
            AptitudeScore = aptitudes,
            ExperienceMultiplier = experienceMultiplier,
            StartingLevel = 1,
        };
    }
}