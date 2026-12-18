using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rewards;

/// <summary>Прогресс платиновой ачивки «Архитектор — получить все основные ачивки».</summary>
/// <param name="Title">Название платиновой ачивки.</param>
/// <param name="IsUnlocked">Получена ли платина.</param>
/// <param name="RequiredCount">Сколько основных ачивок требуется.</param>
/// <param name="UnlockedRequiredCount">Сколько из них открыто.</param>
/// <param name="MissingIds">Недостающие основные id в порядке каталога.</param>
/// <param name="OptionalIgnoredCount">Сколько ачивок вне основных разделов исключено из требования.</param>
public sealed record PlatinumProgress(
    string Title,
    bool IsUnlocked,
    int RequiredCount,
    int UnlockedRequiredCount,
    IReadOnlyList<string> MissingIds,
    int OptionalIgnoredCount);

/// <summary>
/// Правило платиновой ачивки «Архитектор — получить все основные ачивки»: требуется открыть
/// все достижения категории <see cref="AchievementCategory.Main"/> и НЕ требуется открывать
/// рофлы, хардкор, побочные ветки или необязательные записи Аттракторов.
/// </summary>
public static class PlatinumCompletion
{
    /// <summary>Стабильный id платиновой ачивки.</summary>
    public const string PlatinumAchievementId = "architect_platinum";

    /// <summary>Название платиновой ачивки.</summary>
    public const string PlatinumTitle = "Архитектор — получить все основные ачивки";

    /// <summary>Описание платиновой ачивки.</summary>
    public const string PlatinumDescription = "Все основные достижения открыты. Рофлы, хардкор и побочные ветки — личное дело энтузиастов, для платины они не нужны.";

    /// <summary>Описание-определение платиновой ачивки (не входит в основной каталог).</summary>
    public static AchievementDefinition PlatinumDefinition { get; } = new(
        PlatinumAchievementId,
        PlatinumTitle,
        PlatinumDescription,
        AchievementTier.Legendary,
        "✦",
        AchievementCategory.Main,
        false,
        new[] { new AchievementClause(AchievementScope.Lifetime, AchievementMetric.MissionsCompleted, AchievementComparison.AtLeast, 1) },
        new AchievementReward(RewardKind.Title, "title_architect_platinum", "Архитектор", "Титул для обладателя платиновой ачивки «Архитектор»."),
        "Получить все основные ачивки (рофлы и хардкор необязательны)",
        false);

    /// <summary>Учитывается ли достижение в платине: только необязательные основные записи.</summary>
    /// <param name="definition">Определение достижения.</param>
    /// <returns><see langword="true"/>, если достижение обязательно для платины.</returns>
    public static bool IsRequired(AchievementDefinition? definition)
        => definition is not null && definition.CountsTowardPlatinum;

    /// <summary>Собирает основные определения, участвующие в платине.</summary>
    /// <param name="extraDefinitions">Дополнительные определения (например, необязательные Аттракторы); не-основные отбрасываются.</param>
    /// <returns>Список обязательных определений.</returns>
    public static IReadOnlyList<AchievementDefinition> RequiredDefinitions(IEnumerable<AchievementDefinition>? extraDefinitions = null)
    {
        var result = new List<AchievementDefinition>();
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            if (IsRequired(definition))
            {
                result.Add(definition);
            }
        }

        if (extraDefinitions is not null)
        {
            foreach (AchievementDefinition? definition in extraDefinitions)
            {
                if (definition is not null && IsRequired(definition))
                {
                    result.Add(definition);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Оценивает платиновую ачивку: все основные открыты → платина получена; необязательные
    /// (Аттракторы) не требуются и не мешают.
    /// </summary>
    /// <param name="unlockedIds">Открытые id достижений.</param>
    /// <param name="extraDefinitions">Дополнительные определения; записи с <c>IsOptional=true</c> игнорируются как требования.</param>
    /// <returns>Прогресс платины.</returns>
    public static PlatinumProgress Evaluate(
        IEnumerable<string>? unlockedIds,
        IEnumerable<AchievementDefinition>? extraDefinitions = null)
    {
        var unlocked = new HashSet<string>(StringComparer.Ordinal);
        string? unlockedPlatinumId = null;
        if (unlockedIds is not null)
        {
            foreach (string? id in unlockedIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    unlocked.Add(id.Trim());
                    if (string.Equals(id.Trim(), PlatinumAchievementId, StringComparison.Ordinal))
                    {
                        unlockedPlatinumId = id.Trim();
                    }
                }
            }
        }

        IReadOnlyList<AchievementDefinition> required = RequiredDefinitions(extraDefinitions);
        var missing = new List<string>();
        int unlockedRequired = 0;
        for (int i = 0; i < required.Count; i++)
        {
            if (unlocked.Contains(required[i].Id))
            {
                unlockedRequired++;
            }
            else
            {
                missing.Add(required[i].Id);
            }
        }

        int optionalIgnored = 0;
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            if (!definition.CountsTowardPlatinum)
            {
                optionalIgnored++;
            }
        }

        foreach (AchievementDefinition? definition in extraDefinitions ?? Array.Empty<AchievementDefinition>())
        {
            if (definition is not null && !definition.CountsTowardPlatinum)
            {
                optionalIgnored++;
            }
        }

        // Правило «Архитектор»: платина считается полученной, когда открыты все основные
        // достижения. Рофлы, хардкор и побочные ветки не требуются и не мешают.
        bool unlockedPlatinum = missing.Count == 0;
        _ = unlockedPlatinumId;

        return new PlatinumProgress(
            PlatinumTitle,
            unlockedPlatinum,
            required.Count,
            unlockedRequired,
            missing,
            optionalIgnored);
    }

    /// <summary>
    /// Проверяет, заработана ли платина: все основные ачивки открыты; запись id платины
    /// добавляется вызывающей стороной через <see cref="WithPlatinumIfComplete"/>.
    /// </summary>
    /// <param name="unlockedIds">Открытые id.</param>
    /// <param name="extraDefinitions">Дополнительные определения.</param>
    public static bool IsComplete(
        IEnumerable<string>? unlockedIds,
        IEnumerable<AchievementDefinition>? extraDefinitions = null)
        => Evaluate(unlockedIds, extraDefinitions).MissingIds.Count == 0;

    /// <summary>
    /// Возвращает набор открытых id, дополненный платиновым id, если все основные ачивки открыты.
    /// Рофлы, хардкор и побочные ветки не требуются.
    /// </summary>
    /// <param name="unlockedIds">Открытые id.</param>
    /// <param name="extraDefinitions">Дополнительные определения.</param>
    public static IReadOnlyList<string> WithPlatinumIfComplete(
        IEnumerable<string>? unlockedIds,
        IEnumerable<AchievementDefinition>? extraDefinitions = null)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (unlockedIds is not null)
        {
            foreach (string? id in unlockedIds)
            {
                if (!string.IsNullOrWhiteSpace(id) && seen.Add(id.Trim()))
                {
                    result.Add(id.Trim());
                }
            }
        }

        if (IsComplete(result, extraDefinitions) && seen.Add(PlatinumAchievementId))
        {
            result.Add(PlatinumAchievementId);
        }

        return result;
    }
}
