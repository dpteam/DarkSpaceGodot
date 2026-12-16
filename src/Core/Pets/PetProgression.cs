using System;

namespace DarkSpace.Core.Pets;

/// <summary>Прокачка, уровни и масштабирование характеристик питомца.</summary>
/// <remarks>
/// Опыт детерминированно переводится в уровень: порог уровня <c>L</c> равен
/// <c>50 · (L − 1) · L</c> (уровень 2 — 100, уровень 3 — 300, …, уровень 10 — 4500).
/// Уровень хранится производным от опыта, чтобы сохранение не могло разойтись.
/// </remarks>
public static class PetProgression
{
    /// <summary>Максимальный уровень питомца.</summary>
    public const int MaxLevel = 10;

    /// <summary>Максимальный суммарный опыт (порог <see cref="MaxLevel"/>).</summary>
    public static int MaxExperience => ExperienceForLevel(MaxLevel);

    /// <summary>Суммарный опыт, необходимый для достижения уровня.</summary>
    /// <param name="level">Уровень (клампится в 1…<see cref="MaxLevel"/>).</param>
    public static int ExperienceForLevel(int level)
    {
        int safeLevel = Math.Clamp(level, 1, MaxLevel);
        return 50 * (safeLevel - 1) * safeLevel;
    }

    /// <summary>Определяет уровень по суммарному опыту.</summary>
    /// <param name="experience">Суммарный опыт (отрицательный считается нулём).</param>
    public static int LevelForExperience(int experience)
    {
        int safeExperience = Math.Max(0, experience);
        int level = 1;
        for (int candidate = 2; candidate <= MaxLevel; candidate++)
        {
            if (safeExperience >= ExperienceForLevel(candidate))
            {
                level = candidate;
            }
            else
            {
                break;
            }
        }

        return level;
    }

    /// <summary>Множитель силы (урон, лечение, щит) от уровня: <c>1 + 0.12·(L−1)</c>.</summary>
    /// <param name="level">Уровень (клампится в 1…<see cref="MaxLevel"/>).</param>
    public static double PowerScale(int level)
    {
        int safeLevel = Math.Clamp(level, 1, MaxLevel);
        return 1.0 + (0.12 * (safeLevel - 1));
    }

    /// <summary>Множитель максимального здоровья от уровня: <c>1 + 0.10·(L−1)</c>.</summary>
    /// <param name="level">Уровень (клампится в 1…<see cref="MaxLevel"/>).</param>
    public static double MaxHealthScale(int level)
    {
        int safeLevel = Math.Clamp(level, 1, MaxLevel);
        return 1.0 + (0.10 * (safeLevel - 1));
    }

    /// <summary>Максимальное здоровье вида на заданном уровне.</summary>
    /// <param name="definition">Описание вида.</param>
    /// <param name="level">Уровень.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static double MaxHealth(PetDefinition definition, int level)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Stats.MaxHealth * MaxHealthScale(level);
    }

    /// <summary>Доступна ли эволюция для вида на заданном уровне.</summary>
    /// <param name="definition">Текущее описание вида.</param>
    /// <param name="level">Текущий уровень.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static bool CanEvolve(PetDefinition definition, int level)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.EvolutionKey is not null
            && PetCatalog.Find(definition.EvolutionKey) is not null
            && level >= definition.EvolutionLevel;
    }
}
