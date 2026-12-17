using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Professions;

/// <summary>Контекст начисления опыта: сложность и режим игры.</summary>
/// <param name="Difficulty">Сложность мира.</param>
/// <param name="Mode">Обычная игра или песочница.</param>
public readonly record struct ProfessionContext(GameDifficulty Difficulty, ProfessionGameMode Mode)
{
    /// <summary>Эталонный контекст: обычная сложность, обычная игра.</summary>
    public static ProfessionContext Default => new(GameDifficulty.Normal, ProfessionGameMode.Story);
}

/// <summary>Результат начисления опыта профессии.</summary>
/// <param name="Accepted">Опыт принят (даже если множитель дал ноль).</param>
/// <param name="Added">Фактически добавленный опыт.</param>
/// <param name="OldLevel">Уровень до начисления.</param>
/// <param name="NewLevel">Уровень после начисления.</param>
/// <param name="Experience">Накопленный опыт после начисления.</param>
/// <param name="UnlockedPerks">Перки, открывшиеся в этом начислении.</param>
/// <param name="LevelCapReached">Достигнут предельный уровень.</param>
public sealed record ProfessionExperienceResult(
    bool Accepted,
    long Added,
    int OldLevel,
    int NewLevel,
    long Experience,
    IReadOnlyList<string> UnlockedPerks,
    bool LevelCapReached);

/// <summary>
/// Детерминированная кривая опыта, уровней и множителей профессии.
/// </summary>
/// <remarks>
/// Формулы целочисленные и не зависят от культуры/рантайма. Уровень растёт линейно по опыту:
/// до следующего уровня нужно <c>100 + 50·(уровень−1)</c> опыта. Навык растёт на один уровень
/// за каждые 80 очков опыта навыка и ограничен <see cref="ProfessionCatalog.MaxSkillLevel"/>.
/// </remarks>
public static class ProfessionProgression
{
    /// <summary>Опыт навыка на один уровень.</summary>
    public const int SkillExperiencePerLevel = 80;

    /// <summary>Базовый опыт перехода с 1-го на 2-й уровень.</summary>
    public const int BaseExperienceToNextLevel = 100;

    /// <summary>Прирост опыта перехода за каждый следующий уровень.</summary>
    public const int ExperienceStepPerLevel = 50;

    /// <summary>Сколько опыта нужно, чтобы перейти с уровня на следующий.</summary>
    /// <param name="level">Текущий уровень 1..20.</param>
    public static long ExperienceToNextLevel(int level)
    {
        int safeLevel = Math.Clamp(level, 1, ProfessionCatalog.MaxLevel);
        return BaseExperienceToNextLevel + ((long)ExperienceStepPerLevel * (safeLevel - 1));
    }

    /// <summary>Суммарный опыт, необходимый для достижения уровня.</summary>
    /// <param name="level">Целевой уровень 1..20.</param>
    public static long TotalExperienceForLevel(int level)
    {
        int safeLevel = Math.Clamp(level, 1, ProfessionCatalog.MaxLevel);
        long total = 0;
        for (int current = 1; current < safeLevel; current++)
        {
            total += ExperienceToNextLevel(current);
        }

        return total;
    }

    /// <summary>Вычисляет уровень по накопленному опыту.</summary>
    /// <param name="experience">Накопленный опыт (отрицательный считается нулём).</param>
    public static int LevelFromExperience(long experience)
    {
        if (experience <= 0)
        {
            return 1;
        }

        int level = 1;
        long remaining = experience;
        while (level < ProfessionCatalog.MaxLevel)
        {
            long required = ExperienceToNextLevel(level);
            if (remaining < required)
            {
                break;
            }

            remaining -= required;
            level++;
        }

        return level;
    }

    /// <summary>Вычисляет уровень навыка по опыту навыка.</summary>
    /// <param name="startingLevel">Стартовый уровень навыка 0..10.</param>
    /// <param name="experience">Опыт навыка (отрицательный считается нулём).</param>
    public static int SkillLevelFromExperience(int startingLevel, long experience)
    {
        int safeStart = Math.Clamp(startingLevel, 0, ProfessionCatalog.MaxSkillLevel);
        long safeExperience = Math.Max(0, experience);
        long gained = safeExperience / SkillExperiencePerLevel;
        long level = safeStart + gained;
        return (int)Math.Clamp(level, 0, ProfessionCatalog.MaxSkillLevel);
    }

    /// <summary>Множитель опыта от сложности игры.</summary>
    /// <param name="difficulty">Сложность.</param>
    public static double DifficultyMultiplier(GameDifficulty difficulty) => difficulty switch
    {
        GameDifficulty.Casual => 0.8,
        GameDifficulty.Normal => 1.0,
        GameDifficulty.Hard => 1.25,
        GameDifficulty.Nightmare => 1.5,
        _ => 1.0,
    };

    /// <summary>Разрешена ли прогрессия в данном режиме.</summary>
    /// <param name="mode">Режим игры.</param>
    public static bool IsProgressionEnabled(ProfessionGameMode mode) => mode != ProfessionGameMode.Sandbox;

    /// <summary>Множитель опыта по контексту и профессии.</summary>
    /// <param name="definition">Профессия.</param>
    /// <param name="context">Сложность и режим.</param>
    /// <remarks>В песочнице прогрессия отключена, поэтому множитель равен нулю.</remarks>
    public static double ExperienceMultiplier(ProfessionDefinition definition, ProfessionContext context)
    {
        if (!IsProgressionEnabled(context.Mode))
        {
            return 0.0;
        }

        double profession = double.IsFinite(definition.ExperienceMultiplier)
            ? Math.Clamp(definition.ExperienceMultiplier, 0.75, 1.35)
            : 1.0;
        return profession * DifficultyMultiplier(context.Difficulty);
    }

    /// <summary>Пересчитывает опыт с учётом множителя и округления вниз.</summary>
    /// <param name="rawAmount">Сырой опыт (больше нуля).</param>
    /// <param name="multiplier">Множитель 0..10.</param>
    public static long ScaleExperience(long rawAmount, double multiplier)
    {
        if (rawAmount <= 0)
        {
            return 0;
        }

        if (!double.IsFinite(multiplier) || multiplier <= 0.0)
        {
            return 0;
        }

        double scaled = rawAmount * Math.Min(multiplier, 10.0);
        if (scaled >= long.MaxValue)
        {
            return long.MaxValue;
        }

        return (long)Math.Floor(scaled);
    }

    /// <summary>Бонус к качеству готовки от профессии и уровня навыка (0..0.25).</summary>
    /// <param name="definition">Профессия.</param>
    /// <param name="skillLevel">Уровень кулинарии 0..10.</param>
    public static double CookingQualityBonus01(ProfessionDefinition definition, int skillLevel)
    {
        double aptitude = definition.GetAptitude01(ProfessionAptitude.Cooking);
        double skill = Math.Clamp(skillLevel, 0, ProfessionCatalog.MaxSkillLevel) / (double)ProfessionCatalog.MaxSkillLevel;
        return Math.Clamp((aptitude * 0.15) + (skill * 0.10), 0.0, 0.25);
    }

    /// <summary>Бонус к взлому «Архи-16» от профессии и уровня компьютеров (0..0.35).</summary>
    /// <param name="definition">Профессия.</param>
    /// <param name="skillLevel">Уровень компьютеров 0..10.</param>
    public static double ComputerBonus01(ProfessionDefinition definition, int skillLevel)
    {
        double aptitude = Math.Max(
            definition.GetAptitude01(ProfessionAptitude.Computers),
            definition.GetAptitude01(ProfessionAptitude.Hacking));
        double skill = Math.Clamp(skillLevel, 0, ProfessionCatalog.MaxSkillLevel) / (double)ProfessionCatalog.MaxSkillLevel;
        return Math.Clamp((aptitude * 0.20) + (skill * 0.15), 0.0, 0.35);
    }

    /// <summary>Множитель цены покупки с учётом скидки профессии (0.5..1.0).</summary>
    /// <param name="definition">Профессия.</param>
    /// <param name="category">Категория товара.</param>
    public static double PurchasePriceMultiplier(ProfessionDefinition definition, ProfessionDiscountCategory category)
    {
        int discount = definition.GetDiscountPercent(category);
        int safeDiscount = Math.Clamp(discount, 0, ProfessionCatalog.MaxDiscountPercent);
        return 1.0 - (safeDiscount / 100.0);
    }
}