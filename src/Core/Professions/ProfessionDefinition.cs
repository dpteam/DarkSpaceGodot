using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Professions;

/// <summary>Стартовый уровень навыка профессии.</summary>
/// <param name="Skill">Навык.</param>
/// <param name="Level">Стартовый уровень 1..10.</param>
public sealed record ProfessionSkill(ProfessionSkillKind Skill, int Level);

/// <summary>Перк профессии, открывающийся на определённом уровне.</summary>
/// <param name="Id">Стабильный идентификатор перка.</param>
/// <param name="DisplayName">Русское название.</param>
/// <param name="Description">Что даёт перк.</param>
/// <param name="RequiredLevel">Минимальный уровень профессии 1..20.</param>
public sealed record ProfessionPerk(string Id, string DisplayName, string Description, int RequiredLevel);

/// <summary>Стартовый предмет профессии.</summary>
/// <param name="ItemId">Идентификатор предмета инвентаря.</param>
/// <param name="Count">Количество (больше нуля).</param>
public sealed record ProfessionItem(int ItemId, int Count);

/// <summary>Скидка профессии в магазине.</summary>
/// <param name="Category">Категория товара.</param>
/// <param name="Percent">Скидка 0..50 процентов.</param>
public sealed record ProfessionDiscount(ProfessionDiscountCategory Category, int Percent);

/// <summary>Уникальное взаимодействие профессии с подсистемой мира.</summary>
/// <param name="Kind">Тип взаимодействия.</param>
/// <param name="DisplayName">Короткое название.</param>
/// <param name="Description">Что именно делает профессия.</param>
public sealed record ProfessionAbility(ProfessionAbilityKind Kind, string DisplayName, string Description);

/// <summary>Прикладной талант профессии.</summary>
/// <param name="Aptitude">Талант.</param>
/// <param name="Value01">Сила 0..1.</param>
public sealed record ProfessionAptitudeScore(ProfessionAptitude Aptitude, double Value01);

/// <summary>
/// Неизменяемое описание профессии: навыки, перки, снаряжение, рецепты, скидки и уникальные
/// взаимодействия.
/// </summary>
/// <remarks>
/// Все строковые идентификаторы стабильны и попадают в сейв/контракты. Значения
/// <see cref="AptitudeScore"/> и <see cref="ExperienceMultiplier"/> нормализуются в
/// <see cref="ProfessionCatalog"/>, поэтому потребитель может доверять диапазонам.
/// </remarks>
public sealed record ProfessionDefinition
{
    /// <summary>Профессия.</summary>
    public ProfessionKind Kind { get; init; }

    /// <summary>Стабильный строковый идентификатор (латиница, kebab-case).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Русское название профессии.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Короткое описание стиля игры.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Девиз с юмором, показывается на экране выбора.</summary>
    public string Motto { get; init; } = string.Empty;

    /// <summary>Стартовые навыки и их уровни.</summary>
    public IReadOnlyList<ProfessionSkill> Skills { get; init; } = Array.Empty<ProfessionSkill>();

    /// <summary>Перки профессии.</summary>
    public IReadOnlyList<ProfessionPerk> Perks { get; init; } = Array.Empty<ProfessionPerk>();

    /// <summary>Стартовое оборудование.</summary>
    public IReadOnlyList<ProfessionItem> StartingEquipment { get; init; } = Array.Empty<ProfessionItem>();

    /// <summary>Стартовые рецепты (идентификаторы рецептов кукинг-каталога).</summary>
    public IReadOnlyList<string> StartingRecipes { get; init; } = Array.Empty<string>();

    /// <summary>Скидки профессии.</summary>
    public IReadOnlyList<ProfessionDiscount> Discounts { get; init; } = Array.Empty<ProfessionDiscount>();

    /// <summary>Уникальные взаимодействия.</summary>
    public IReadOnlyList<ProfessionAbility> Abilities { get; init; } = Array.Empty<ProfessionAbility>();

    /// <summary>Таланты 0..1 для смежных подсистем.</summary>
    public IReadOnlyList<ProfessionAptitudeScore> AptitudeScore { get; init; } = Array.Empty<ProfessionAptitudeScore>();

    /// <summary>Множитель получаемого опыта (0.75..1.35).</summary>
    public double ExperienceMultiplier { get; init; } = 1.0;

    /// <summary>Стартовый уровень профессии (обычно 1).</summary>
    public int StartingLevel { get; init; } = 1;

    /// <summary>Возвращает силу таланта 0..1 (0 — таланта нет).</summary>
    /// <param name="aptitude">Талант.</param>
    public double GetAptitude01(ProfessionAptitude aptitude)
    {
        for (int i = 0; i < AptitudeScore.Count; i++)
        {
            if (AptitudeScore[i].Aptitude == aptitude)
            {
                return AptitudeScore[i].Value01;
            }
        }

        return 0.0;
    }

    /// <summary>Возвращает стартовый уровень навыка (0 — навык не входит в профессию).</summary>
    /// <param name="skill">Навык.</param>
    public int GetStartingSkillLevel(ProfessionSkillKind skill)
    {
        for (int i = 0; i < Skills.Count; i++)
        {
            if (Skills[i].Skill == skill)
            {
                return Skills[i].Level;
            }
        }

        return 0;
    }

    /// <summary>Возвращает скидку в процентах для категории (0 — скидки нет).</summary>
    /// <param name="category">Категория товара.</param>
    public int GetDiscountPercent(ProfessionDiscountCategory category)
    {
        for (int i = 0; i < Discounts.Count; i++)
        {
            if (Discounts[i].Category == category)
            {
                return Discounts[i].Percent;
            }
        }

        return 0;
    }

    /// <summary>Проверяет наличие уникального взаимодействия.</summary>
    /// <param name="kind">Тип взаимодействия.</param>
    public bool HasAbility(ProfessionAbilityKind kind)
    {
        for (int i = 0; i < Abilities.Count; i++)
        {
            if (Abilities[i].Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Проверяет, входит ли рецепт в стартовый набор.</summary>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    public bool HasStartingRecipe(string? recipeId)
    {
        if (string.IsNullOrEmpty(recipeId))
        {
            return false;
        }

        for (int i = 0; i < StartingRecipes.Count; i++)
        {
            if (string.Equals(StartingRecipes[i], recipeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}