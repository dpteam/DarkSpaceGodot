using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Описание достижения: идентификатор, тексты, тир, глиф, условие и косметическая награда.
/// </summary>
/// <param name="Id">Стабильный идентификатор достижения.</param>
/// <param name="Title">Название достижения.</param>
/// <param name="Description">Описание в лоре Dark Space.</param>
/// <param name="Tier">Тир достижения.</param>
/// <param name="Glyph">Символьный глиф-иконка без внешних ассетов.</param>
/// <param name="Category">Раздел каталога.</param>
/// <param name="IsSecret">Секретная запись: до разблокировки UI может скрывать название и описание.</param>
/// <param name="Clauses">Условия достижения (выполняются все одновременно).</param>
/// <param name="Reward">Косметическая награда за достижение.</param>
/// <param name="Criterion">Краткий текст условия для UI.</param>
/// <param name="IsOptional">Необязательное достижение (не учитывается в платиновой ачивке «Архитектор»).</param>
public sealed record AchievementDefinition(
    string Id,
    string Title,
    string Description,
    AchievementTier Tier,
    string Glyph,
    AchievementCategory Category,
    bool IsSecret,
    IReadOnlyList<AchievementClause> Clauses,
    AchievementReward Reward,
    string Criterion,
    bool IsOptional = false)
{
    /// <summary>Учитывается ли достижение в платиновой ачивке «Архитектор».</summary>
    /// <remarks>
    /// Для платины нужны только основные достижения (<see cref="AchievementCategory.Main"/>).
    /// Необязательные записи, рофлы, хардкор и побочные ветки не требуются.
    /// </remarks>
    public bool CountsTowardPlatinum => !IsOptional && Category == AchievementCategory.Main;

    /// <summary>
    /// Проверяет корректность структуры достижения (тексты, дубликаты условий, пороги).
    /// </summary>
    /// <param name="errors">Список найденных ошибок (пустой, если достижение корректно).</param>
    /// <returns><see langword="true"/>, если достижение полностью валидно.</returns>
    public bool Validate(List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        int before = errors.Count;
        if (string.IsNullOrWhiteSpace(Id))
        {
            errors.Add("Пустой идентификатор достижения.");
        }

        if (string.IsNullOrWhiteSpace(Title))
        {
            errors.Add($"Достижение {Id}: пустое название.");
        }

        if (string.IsNullOrWhiteSpace(Description))
        {
            errors.Add($"Достижение {Id}: пустое описание.");
        }

        if (string.IsNullOrWhiteSpace(Glyph))
        {
            errors.Add($"Достижение {Id}: пустой глиф.");
        }

        if (string.IsNullOrWhiteSpace(Criterion))
        {
            errors.Add($"Достижение {Id}: пустой критерий.");
        }

        if (!Enum.IsDefined(Tier))
        {
            errors.Add($"Достижение {Id}: неизвестный тир {Tier}.");
        }

        if (!Enum.IsDefined(Category))
        {
            errors.Add($"Достижение {Id}: неизвестная категория {Category}.");
        }

        if (Reward is null)
        {
            errors.Add($"Достижение {Id}: нет награды.");
        }
        else
        {
            if (!Enum.IsDefined(Reward.Kind))
            {
                errors.Add($"Достижение {Id}: неизвестный вид награды {Reward.Kind}.");
            }

            if (string.IsNullOrWhiteSpace(Reward.Id))
            {
                errors.Add($"Достижение {Id}: пустой идентификатор награды.");
            }

            if (string.IsNullOrWhiteSpace(Reward.Title))
            {
                errors.Add($"Достижение {Id}: пустое название награды.");
            }

            if (string.IsNullOrWhiteSpace(Reward.Description))
            {
                errors.Add($"Достижение {Id}: пустое описание награды.");
            }
        }

        if (Clauses is null || Clauses.Count == 0)
        {
            errors.Add($"Достижение {Id}: нет ни одного условия.");
            return errors.Count == before;
        }

        bool hasProgressClause = false;
        var seen = new HashSet<(AchievementScope, AchievementMetric)>();
        for (int i = 0; i < Clauses.Count; i++)
        {
            AchievementClause? clause = Clauses[i];
            if (clause is null)
            {
                errors.Add($"Достижение {Id}: условие #{i} равно null.");
                continue;
            }

            if (!clause.IsValid(out string error))
            {
                errors.Add($"Достижение {Id}: {error}");
            }

            if (clause.Comparison == AchievementComparison.AtLeast)
            {
                hasProgressClause = true;
            }

            if (!seen.Add((clause.Scope, clause.Metric)))
            {
                errors.Add($"Достижение {Id}: повтор условия {clause.Scope}/{clause.Metric}.");
            }
        }

        if (!hasProgressClause)
        {
            errors.Add($"Достижение {Id}: нет ни одного условия AtLeast для прогресса.");
        }

        return errors.Count == before;
    }
}
