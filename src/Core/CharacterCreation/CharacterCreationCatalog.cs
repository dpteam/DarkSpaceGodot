using System;
using System.Collections.Generic;
using DarkSpace.Core.Cooking;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Professions;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>Карточка профессии для экрана создания персонажа.</summary>
/// <remarks>
/// Название, описание, девиз, перки, рецепты, снаряжение и умения берутся из
/// <see cref="ProfessionCatalog"/> и смежных каталогов; здесь хранятся только
/// презентационные данные экрана создания (глиф, акцент, рекомендации, сложность освоения).
/// </remarks>
/// <param name="Kind">Профессия из каталога профессий.</param>
/// <param name="Id">Стабильный идентификатор профессии.</param>
/// <param name="DisplayName">Русское название.</param>
/// <param name="Role">Короткая роль в одну строку.</param>
/// <param name="Description">Короткое описание стиля игры.</param>
/// <param name="Motto">Девиз с юмором.</param>
/// <param name="Glyph">Двухбуквенный процедурный глиф для карточки.</param>
/// <param name="AccentHex">Акцентный цвет карточки <c>#RRGGBB</c>.</param>
/// <param name="Mastery">Сложность освоения.</param>
/// <param name="MasteryLabel">Русская подпись сложности освоения.</param>
/// <param name="StartingPerks">Стартовые перки (открытые на стартовом уровне).</param>
/// <param name="AllPerks">Все перки с уровнями открытия.</param>
/// <param name="StartingRecipes">Русские названия стартовых рецептов.</param>
/// <param name="StartingKit">Стартовое оборудование с названиями и количеством.</param>
/// <param name="Abilities">Уникальные взаимодействия профессии.</param>
/// <param name="Recommendations">Кому подойдёт профессия.</param>
/// <param name="Skills">Стартовые навыки с уровнями.</param>
public sealed record ProfessionCreationInfo(
    ProfessionKind Kind,
    string Id,
    string DisplayName,
    string Role,
    string Description,
    string Motto,
    string Glyph,
    string AccentHex,
    ProfessionMastery Mastery,
    string MasteryLabel,
    IReadOnlyList<string> StartingPerks,
    IReadOnlyList<string> AllPerks,
    IReadOnlyList<string> StartingRecipes,
    IReadOnlyList<string> StartingKit,
    IReadOnlyList<string> Abilities,
    IReadOnlyList<string> Recommendations,
    IReadOnlyList<string> Skills);

/// <summary>
/// Каталог профессий для экрана создания персонажа: 13 профессий в порядке
/// <see cref="ProfessionCatalog.All"/> без дублирования данных ядра профессий.
/// </summary>
public static class CharacterCreationCatalog
{
    private sealed record CreationMeta(
        string Glyph,
        string AccentHex,
        ProfessionMastery Mastery,
        string Role,
        string[] Recommendations);

    private static readonly Dictionary<ProfessionKind, CreationMeta> Meta = new()
    {
        [ProfessionKind.Cook] = new("ПВ", "#FFB347", ProfessionMastery.Easy, "Кухня, запасы и выживание",
            [
                "Любите готовить и кормить команду.",
                "Хотите превращать сомнительные находки в съедобный ужин.",
                "Готовы рискнуть отравлением ради шедевра.",
            ]),
        [ProfessionKind.Mechanic] = new("МХ", "#26E3FF", ProfessionMastery.Medium, "Ремонт, взлом и «Архи-16»",
            [
                "Любите разбираться в технике и бортовых компьютерах.",
                "Хотите чинить дешевле и быстрее остальных.",
                "Не боитесь импровизировать там, где нет запчастей.",
            ]),
        [ProfessionKind.Pilot] = new("ПЛ", "#4DA6FF", ProfessionMastery.Easy, "Полёт, навигация и посадка",
            [
                "Хотите уверенно летать и садиться на любые планеты.",
                "Любите исследовать системы и прокладывать курс.",
                "Предпочитаете решать проблемы манёвром, а не гаечным ключом.",
            ]),
        [ProfessionKind.Scientist] = new("УЧ", "#9B8CFF", ProfessionMastery.Medium, "Исследования и приборы",
            [
                "Интересно разбирать образцы и аномалии.",
                "Любите технологии и работу с компьютерами.",
                "Готовы исследовать то, что лучше не трогать.",
            ]),
        [ProfessionKind.Medic] = new("МД", "#5CFF8F", ProfessionMastery.Easy, "Лечение и полевые операции",
            [
                "Хотите выживать там, где другим нужна аптечка.",
                "Любите поддерживать команду и лечить отравления.",
                "Цените запас медикаментов и спокойные решения.",
            ]),
        [ProfessionKind.Guard] = new("СХ", "#FF6B5C", ProfessionMastery.Easy, "Бой, охрана и дисциплина",
            [
                "Хотите, чтобы конфликты решались быстро и громко.",
                "Любите держать оборону и порядок.",
                "Предпочитаете прямой бой и надёжную броню.",
            ]),
        [ProfessionKind.Trader] = new("ТР", "#FFD166", ProfessionMastery.Medium, "Цены, контракты и сделки",
            [
                "Любите торговаться и находить выгодные сделки.",
                "Хотите покупать дешевле и продавать дороже.",
                "Видите прибыль там, где другие видят хлам.",
            ]),
        [ProfessionKind.Engineer] = new("ИН", "#FFA94D", ProfessionMastery.Medium, "Корабли, станции и энергия",
            [
                "Интересно строить и улучшать корабли и станции.",
                "Любите энергосистемы и большие железки.",
                "Хотите тратить меньше ресурсов на проекты.",
            ]),
        [ProfessionKind.Xenobiologist] = new("КБ", "#7CF2C3", ProfessionMastery.Hard, "Чужая флора и фауна",
            [
                "Хотите изучать чужие организмы и редкие образцы.",
                "Любите рискованные находки на новых планетах.",
                "Готовы к тому, что находка может изучать вас в ответ.",
            ]),
        [ProfessionKind.Preacher] = new("СВ", "#E0C3FC", ProfessionMastery.Hard, "Вера, утешение и убеждение",
            [
                "Хотите договариваться там, где не помогает оружие.",
                "Любите работать со странными людьми и сектантами.",
                "Предпочитаете убеждение и поддержку экипажа.",
            ]),
        [ProfessionKind.Smuggler] = new("КГ", "#B388FF", ProfessionMastery.Medium, "Скрытность и серый груз",
            [
                "Любите скрытные перевозки и обход таможни.",
                "Хотите торговать с чёрным рынком.",
                "Предпочитаете скорость и хитрость прямой силе.",
            ]),
        [ProfessionKind.Miner] = new("РК", "#C9A227", ProfessionMastery.Easy, "Руда, порода и инструменты",
            [
                "Хотите добывать руду и реже ломать инструмент.",
                "Любите долгие вылазки на поверхность планет.",
                "Не боитесь пыли, камня и упрямой породы.",
            ]),
        [ProfessionKind.Scavenger] = new("МС", "#8D99AE", ProfessionMastery.Easy, "Разбор обломков и находки",
            [
                "Хотите находить ценное в обломках и брошенных кораблях.",
                "Любите обыскивать трюмы и разбирать хлам.",
                "Предпочитаете выживать находчивостью и лёгким шагом.",
            ]),
    };

    private static readonly ProfessionCreationInfo[] Entries = Build();

    /// <summary>Все 13 профессий в фиксированном порядке каталога профессий.</summary>
    public static IReadOnlyList<ProfessionCreationInfo> All => Entries;

    /// <summary>Количество профессий на экране создания.</summary>
    public static int Count => Entries.Length;

    /// <summary>Возвращает карточку профессии по перечислению.</summary>
    /// <param name="kind">Профессия.</param>
    /// <exception cref="ArgumentOutOfRangeException">Профессия отсутствует в каталоге.</exception>
    public static ProfessionCreationInfo Get(ProfessionKind kind)
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Kind == kind)
            {
                return Entries[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Профессия отсутствует в каталоге создания.");
    }

    /// <summary>Ищет карточку по стабильному идентификатору профессии.</summary>
    /// <param name="id">Идентификатор вида <c>mechanic</c>.</param>
    /// <returns>Карточка или <see langword="null"/>.</returns>
    public static ProfessionCreationInfo? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Entries.Length; i++)
        {
            if (string.Equals(Entries[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Entries[i];
            }
        }

        return null;
    }

    /// <summary>Русская подпись сложности освоения профессии.</summary>
    /// <param name="mastery">Сложность освоения.</param>
    public static string MasteryTitle(ProfessionMastery mastery) => mastery switch
    {
        ProfessionMastery.Easy => "Простая",
        ProfessionMastery.Medium => "Средняя",
        ProfessionMastery.Hard => "Сложная",
        _ => "Неизвестно",
    };

    /// <summary>Русское название навыка профессии для карточки.</summary>
    /// <param name="skill">Навык.</param>
    public static string SkillTitle(ProfessionSkillKind skill) => skill switch
    {
        ProfessionSkillKind.Cooking => "Кулинария",
        ProfessionSkillKind.Mechanics => "Механика",
        ProfessionSkillKind.Piloting => "Пилотирование",
        ProfessionSkillKind.Science => "Наука",
        ProfessionSkillKind.Medicine => "Медицина",
        ProfessionSkillKind.Combat => "Бой",
        ProfessionSkillKind.Trade => "Торговля",
        ProfessionSkillKind.Engineering => "Инженерия",
        ProfessionSkillKind.Xenobiology => "Ксенобиология",
        ProfessionSkillKind.Theology => "Теология",
        ProfessionSkillKind.Stealth => "Скрытность",
        ProfessionSkillKind.Mining => "Добыча",
        ProfessionSkillKind.Survival => "Выживание",
        ProfessionSkillKind.Computers => "Компьютеры",
        _ => skill.ToString(),
    };

    /// <summary>
    /// Проверяет целостность каталога создания и возвращает список проблем (пустой — всё хорошо).
    /// Метод не бросает исключений.
    /// </summary>
    public static IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (Entries.Length != ProfessionCatalog.Count)
        {
            issues.Add($"Карточек профессий {Entries.Length}, а в каталоге профессий {ProfessionCatalog.Count}.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var glyphs = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<ProfessionKind>();
        for (int i = 0; i < Entries.Length; i++)
        {
            ProfessionCreationInfo info = Entries[i];
            if (!ProfessionCatalog.Contains(info.Kind))
            {
                issues.Add($"Профессия {info.Kind} отсутствует в каталоге профессий.");
            }

            if (!ids.Add(info.Id))
            {
                issues.Add($"Повторяющийся id карточки: {info.Id}.");
            }

            if (!kinds.Add(info.Kind))
            {
                issues.Add($"Повторяющаяся карточка профессии: {info.Kind}.");
            }

            if (string.IsNullOrWhiteSpace(info.Glyph) || info.Glyph.Length > 2)
            {
                issues.Add($"Некорректный глиф профессии {info.Id}.");
            }
            else if (!glyphs.Add(info.Glyph))
            {
                issues.Add($"Повторяющийся глиф профессии: {info.Glyph}.");
            }

            if (!IsHexColor(info.AccentHex))
            {
                issues.Add($"Некорректный акцентный цвет профессии {info.Id}: {info.AccentHex}.");
            }

            if (!Enum.IsDefined(info.Mastery))
            {
                issues.Add($"Неизвестная сложность освоения профессии {info.Id}.");
            }

            if (info.StartingPerks.Count == 0)
            {
                issues.Add($"У профессии {info.Id} нет стартовых перков.");
            }

            if (info.StartingRecipes.Count == 0)
            {
                issues.Add($"У профессии {info.Id} нет стартовых рецептов.");
            }

            for (int r = 0; r < info.StartingRecipes.Count; r++)
            {
                if (string.Equals(info.StartingRecipes[r], ProfessionCatalog.Get(info.Kind).StartingRecipes[r], StringComparison.Ordinal))
                {
                    issues.Add($"Рецепт {ProfessionCatalog.Get(info.Kind).StartingRecipes[r]} профессии {info.Id} не найден в кукинг-каталоге.");
                }
            }

            if (info.StartingKit.Count == 0)
            {
                issues.Add($"У профессии {info.Id} нет стартового набора.");
            }

            if (info.Abilities.Count == 0)
            {
                issues.Add($"У профессии {info.Id} нет уникальных взаимодействий.");
            }

            if (info.Recommendations.Count < 2)
            {
                issues.Add($"У профессии {info.Id} слишком мало рекомендаций.");
            }

            if (info.Skills.Count == 0)
            {
                issues.Add($"У профессии {info.Id} нет стартовых навыков.");
            }
        }

        foreach (ProfessionDefinition definition in ProfessionCatalog.All)
        {
            if (!kinds.Contains(definition.Kind))
            {
                issues.Add($"Для профессии {definition.Id} нет карточки создания.");
            }
        }

        return issues;
    }

    private static ProfessionCreationInfo[] Build()
    {
        IReadOnlyList<ProfessionDefinition> definitions = ProfessionCatalog.All;
        var entries = new ProfessionCreationInfo[definitions.Count];
        for (int i = 0; i < definitions.Count; i++)
        {
            ProfessionDefinition definition = definitions[i];
            if (!Meta.TryGetValue(definition.Kind, out CreationMeta? meta))
            {
                meta = new CreationMeta("??", "#FFFFFF", ProfessionMastery.Medium, definition.DisplayName,
                    ["Описание готовится."]);
            }

            var startingPerks = new List<string>();
            var allPerks = new List<string>();
            for (int p = 0; p < definition.Perks.Count; p++)
            {
                ProfessionPerk perk = definition.Perks[p];
                allPerks.Add($"{perk.DisplayName} (ур. {perk.RequiredLevel})");
                if (perk.RequiredLevel <= definition.StartingLevel)
                {
                    startingPerks.Add(perk.DisplayName);
                }
            }

            var recipes = new List<string>();
            for (int r = 0; r < definition.StartingRecipes.Count; r++)
            {
                string recipeId = definition.StartingRecipes[r];
                recipes.Add(CookingRecipeCatalog.Find(recipeId)?.DisplayName ?? recipeId);
            }

            var kit = new List<string>();
            for (int k = 0; k < definition.StartingEquipment.Count; k++)
            {
                ProfessionItem item = definition.StartingEquipment[k];
                string itemName = ItemDefs.TryGet(item.ItemId, out ItemDef? itemDef)
                    ? itemDef.Name
                    : $"Предмет #{item.ItemId}";
                kit.Add($"{itemName} ×{item.Count}");
            }

            var abilities = new List<string>();
            for (int a = 0; a < definition.Abilities.Count; a++)
            {
                abilities.Add(definition.Abilities[a].DisplayName);
            }

            var skills = new List<string>();
            for (int s = 0; s < definition.Skills.Count; s++)
            {
                ProfessionSkill skill = definition.Skills[s];
                skills.Add($"{SkillTitle(skill.Skill)} {skill.Level}");
            }

            entries[i] = new ProfessionCreationInfo(
                definition.Kind,
                definition.Id,
                definition.DisplayName,
                meta.Role,
                definition.Description,
                definition.Motto,
                meta.Glyph,
                meta.AccentHex,
                meta.Mastery,
                MasteryTitle(meta.Mastery),
                startingPerks,
                allPerks,
                recipes,
                kit,
                abilities,
                meta.Recommendations,
                skills);
        }

        return entries;
    }

    private static bool IsHexColor(string? value)
    {
        if (value is null || value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        for (int i = 1; i < value.Length; i++)
        {
            char ch = value[i];
            bool hex = (ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'F') || (ch >= 'a' && ch <= 'f');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }
}
