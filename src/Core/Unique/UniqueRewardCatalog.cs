using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Unique;

/// <summary>Стабильные виды наград-хуков срезов (только данные, без мутации мира).</summary>
public static class UniqueRewardKinds
{
    /// <summary>Очки исследований.</summary>
    public const string ResearchPoints = "research-points";

    /// <summary>Сэкономленное топливо (условные единицы бака).</summary>
    public const string Fuel = "fuel";

    /// <summary>Чертёж/карта/справочник, открываемый в мире.</summary>
    public const string Blueprint = "blueprint";

    /// <summary>Кредиты (только запись в отчёте, не перевод).</summary>
    public const string Credits = "credits";

    /// <summary>Достижение.</summary>
    public const string Achievement = "achievement";

    /// <summary>Репутация у фракции/станции.</summary>
    public const string Reputation = "reputation";

    private static readonly string[] Known =
    {
        ResearchPoints,
        Fuel,
        Blueprint,
        Credits,
        Achievement,
        Reputation,
    };

    /// <summary>Все известные виды наград.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(Known);

    /// <summary>Проверяет, известен ли вид награды (регистрозависимо).</summary>
    /// <param name="kind">Вид награды.</param>
    public static bool IsKnown(string? kind)
    {
        if (string.IsNullOrEmpty(kind))
        {
            return false;
        }

        foreach (string known in Known)
        {
            if (string.Equals(known, kind, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Награда-хук среза: что и сколько получает мир, если хост решит применить.</summary>
public sealed class UniqueRewardHook
{
    /// <summary>Вид награды (см. <see cref="UniqueRewardKinds"/>).</summary>
    public string Kind { get; set; } = UniqueRewardKinds.ResearchPoints;

    /// <summary>Идентификатор награды в kebab-case.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Количество/уровень (0..9999).</summary>
    public int Amount { get; set; }

    /// <summary>Короткое человекочитаемое описание.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Возвращает поверхностную копию награды.</summary>
    public UniqueRewardHook Clone() => new()
    {
        Kind = Kind,
        Id = Id,
        Amount = Amount,
        Description = Description,
    };
}

/// <summary>Общие правила наград срезов: очки исследований одинаковы для всех трёх механик.</summary>
public static class UniqueRewardRules
{
    /// <summary>Максимальное количество одной награды.</summary>
    public const int MaxRewardAmount = 9999;

    /// <summary>Максимальное число гуков наград в результате.</summary>
    public const int MaxRewards = 16;

    /// <summary>Строит гук очков исследований по итогу, сложности и счёту.</summary>
    /// <param name="outcome">Итог среза.</param>
    /// <param name="difficulty">Сложность (1..3).</param>
    /// <param name="score">Счёт (0..1000).</param>
    public static UniqueRewardHook ResearchPoints(UniqueMechanicOutcome outcome, int difficulty, int score)
    {
        int clampedDifficulty = Math.Clamp(difficulty, 1, 3);
        int clampedScore = Math.Clamp(score, 0, UniqueMechanicResult.MaxScore);
        int basePoints = outcome switch
        {
            UniqueMechanicOutcome.Success => 60,
            UniqueMechanicOutcome.Partial => 25,
            _ => 5,
        };
        int amount = (basePoints * clampedDifficulty) + (clampedScore / 20);
        return new UniqueRewardHook
        {
            Kind = UniqueRewardKinds.ResearchPoints,
            Id = "research_points",
            Amount = Math.Clamp(amount, 0, MaxRewardAmount),
            Description = "Очки исследований",
        };
    }

    /// <summary>Проверяет и нормализует список гуков: известные виды, валидные id, клампы, без дублей.</summary>
    /// <param name="rewards">Исходный список (может быть <see langword="null"/>).</param>
    /// <returns>Новый нормализованный список.</returns>
    public static List<UniqueRewardHook> Normalize(IEnumerable<UniqueRewardHook?>? rewards)
    {
        var result = new List<UniqueRewardHook>();
        if (rewards is null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (UniqueRewardHook? hook in rewards)
        {
            if (hook is null || result.Count >= MaxRewards || !UniqueRewardKinds.IsKnown(hook.Kind))
            {
                continue;
            }

            string id = (hook.Id ?? string.Empty).Trim();
            if (!IsValidId(id) || !seen.Add(id))
            {
                continue;
            }

            result.Add(new UniqueRewardHook
            {
                Kind = hook.Kind,
                Id = id,
                Amount = Math.Clamp(hook.Amount, 0, MaxRewardAmount),
                Description = UniqueFormat.Truncate(hook.Description, UniqueMechanicResult.MaxTextLength),
            });
        }

        return result;
    }

    private static bool IsValidId(string id)
    {
        if (id.Length == 0 || id.Length > UniqueMechanicResult.MaxIdLength)
        {
            return false;
        }

        foreach (char c in id)
        {
            bool allowed = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }
}
