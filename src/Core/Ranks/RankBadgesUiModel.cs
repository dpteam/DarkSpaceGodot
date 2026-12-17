using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Ranks;

/// <summary>Карточка знака для панели «Знаки отличия и ранги» (чистые данные без движка).</summary>
public sealed class RankBadgeCardUi
{
    /// <summary>Идентификатор знака.</summary>
    public string BadgeId { get; init; } = string.Empty;

    /// <summary>Название знака.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Описание знака.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Символьный глиф.</summary>
    public string Glyph { get; init; } = string.Empty;

    /// <summary>Раздел каталога.</summary>
    public RankBadgeCategory Category { get; init; }

    /// <summary>Название раздела для вкладки/карточки.</summary>
    public string CategoryTitle { get; init; } = string.Empty;

    /// <summary>Текущая степень.</summary>
    public int Degree { get; init; }

    /// <summary>Максимальная степень.</summary>
    public int MaxDegree { get; init; }

    /// <summary>Особый знак с одной степенью.</summary>
    public bool IsExceptional { get; init; }

    /// <summary>Знак достиг максимальной степени.</summary>
    public bool IsComplete { get; init; }

    /// <summary>Знак заблокирован невыполненным пререквизитом.</summary>
    public bool IsLocked { get; init; }

    /// <summary>Доля прогресса до следующей степени 0…1.</summary>
    public double Ratio { get; init; }

    /// <summary>Доля прогресса в промилле 0…1000 для полосы UI.</summary>
    public int ProgressPermille { get; init; }

    /// <summary>Короткая строка прогресса: «2 / 5 · 5 / 15» или «5 / 5 · максимум».</summary>
    public string ProgressText { get; init; } = string.Empty;

    /// <summary>Строка критерия: событие и счётчик/порог.</summary>
    public string CriteriaText { get; init; } = string.Empty;

    /// <summary>Строка пререквизита или «Без пререквизитов».</summary>
    public string PrerequisiteText { get; init; } = string.Empty;

    /// <summary>Текущий счётчик события.</summary>
    public long Counter { get; init; }

    /// <summary>Порог следующей степени (текущей на максимуме).</summary>
    public long NextThreshold { get; init; }

    /// <summary>Баллы, начисленные за степени знака.</summary>
    public int Points { get; init; }

    /// <summary>Баллы за следующую степень (0 на максимуме).</summary>
    public int NextPoints { get; init; }

    /// <summary>Текст косметической награды.</summary>
    public string RewardText { get; init; } = string.Empty;

    /// <summary>Название титула знака.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Идентификатор титула знака.</summary>
    public string TitleId { get; init; } = string.Empty;

    /// <summary>Титул знака открыт.</summary>
    public bool TitleUnlocked { get; init; }

    /// <summary>Индекс акцентной палитры 0…3.</summary>
    public int AccentIndex { get; init; }

    /// <summary>Связанное достижение как данные или пустая строка.</summary>
    public string LinkedAchievementId { get; init; } = string.Empty;
}

/// <summary>Снимок экрана «Знаки отличия и ранги» для PS1-панели (без зависимости от движка).</summary>
public sealed class RankBadgesUiModel
{
    /// <summary>Мировой сид сервиса.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Суммарные баллы отличия.</summary>
    public int TotalPoints { get; init; }

    /// <summary>Номер текущего ранга (1…10).</summary>
    public int RankNumber { get; init; }

    /// <summary>Максимальный ранг (10).</summary>
    public int MaxRank { get; init; }

    /// <summary>Название текущего ранга.</summary>
    public string RankTitle { get; init; } = string.Empty;

    /// <summary>Текст косметической награды текущего ранга.</summary>
    public string RankRewardText { get; init; } = string.Empty;

    /// <summary>Идентификатор активного титула или пустая строка.</summary>
    public string ActiveTitleId { get; init; } = string.Empty;

    /// <summary>Название активного титула или пустая строка.</summary>
    public string ActiveTitle { get; init; } = string.Empty;

    /// <summary>Прогресс помечен как изолированный песочницей.</summary>
    public bool SandboxIsolated { get; init; }

    /// <summary>Строка прогресса до следующего ранга.</summary>
    public string RankProgressText { get; init; } = string.Empty;

    /// <summary>Сколько баллов осталось до следующего ранга (0 на максимуме).</summary>
    public int PointsToNextRank { get; init; }

    /// <summary>Доля прогресса до следующего ранга 0…1.</summary>
    public double RankProgressRatio { get; init; }

    /// <summary>Доля прогресса до следующего ранга в промилле 0…1000.</summary>
    public int RankProgressPermille { get; init; }

    /// <summary>Карточки всех знаков в порядке каталога.</summary>
    public IReadOnlyList<RankBadgeCardUi> Cards { get; init; } = Array.Empty<RankBadgeCardUi>();

    /// <summary>Строит снимок экрана по текущему состоянию сервиса.</summary>
    /// <param name="service">Сервис знаков и рангов.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="service"/> равен <see langword="null"/>.</exception>
    public static RankBadgesUiModel From(RankService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        int totalPoints = service.TotalPoints;
        RankTierInfo rank = service.Rank;
        int pointsToNext = 0;
        double rankRatio = 1.0;
        string rankProgressText;
        if (rank.Rank >= RankTiers.MaxRank)
        {
            rankProgressText = string.Create(
                CultureInfo.InvariantCulture,
                $"{totalPoints} баллов · максимальный ранг");
        }
        else
        {
            RankTierInfo next = RankTiers.ByRank(rank.Rank + 1);
            pointsToNext = Math.Max(0, next.MinPoints - totalPoints);
            int span = Math.Max(1, next.MinPoints - rank.MinPoints);
            rankRatio = Math.Clamp((totalPoints - rank.MinPoints) / (double)span, 0.0, 1.0);
            rankProgressText = string.Create(
                CultureInfo.InvariantCulture,
                $"{totalPoints} / {next.MinPoints} баллов до ранга {next.Rank} «{next.Name}»");
        }

        var cards = new List<RankBadgeCardUi>(RankBadgeCatalog.Count);
        for (int i = 0; i < RankBadgeCatalog.Count; i++)
        {
            RankBadgeDefinition definition = RankBadgeCatalog.All[i];
            RankBadgeProgress progress = service.GetProgress(definition.Id);
            cards.Add(BuildCard(definition, progress));
        }

        return new RankBadgesUiModel
        {
            WorldSeed = service.WorldSeed,
            TotalPoints = totalPoints,
            RankNumber = rank.Rank,
            MaxRank = RankTiers.MaxRank,
            RankTitle = rank.Name,
            RankRewardText = rank.RewardText,
            ActiveTitleId = service.ActiveTitleId,
            ActiveTitle = service.ActiveTitle?.Title ?? string.Empty,
            SandboxIsolated = service.IsSandboxIsolated,
            RankProgressText = rankProgressText,
            PointsToNextRank = pointsToNext,
            RankProgressRatio = rankRatio,
            RankProgressPermille = (int)Math.Round(rankRatio * 1000.0, MidpointRounding.AwayFromZero),
            Cards = cards,
        };
    }

    private static RankBadgeCardUi BuildCard(RankBadgeDefinition definition, RankBadgeProgress progress)
    {
        string progressText = progress.IsComplete
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{progress.Degree} / {progress.MaxDegree} · максимум")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{progress.Degree} / {progress.MaxDegree} · {progress.Counter} / {progress.NextThreshold}");
        string criteriaText = progress.IsComplete
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{RankText.EventTitle(definition.EventKind)}: {progress.Counter} (порог {progress.CurrentThreshold})")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{RankText.EventTitle(definition.EventKind)}: {progress.Counter} / {progress.NextThreshold}");
        string prerequisiteText = string.IsNullOrEmpty(definition.PrerequisiteBadgeId)
            ? "Без пререквизитов"
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Нужен знак «{progress.PrerequisiteName}» {progress.PrerequisiteMinDegree}-й степени (сейчас {progress.PrerequisiteCurrentDegree})");
        return new RankBadgeCardUi
        {
            BadgeId = definition.Id,
            Name = definition.Name,
            Description = definition.Description,
            Glyph = definition.Glyph,
            Category = definition.Category,
            CategoryTitle = RankText.CategoryTitle(definition.Category),
            Degree = progress.Degree,
            MaxDegree = progress.MaxDegree,
            IsExceptional = progress.IsExceptional,
            IsComplete = progress.IsComplete,
            IsLocked = progress.IsLocked,
            Ratio = progress.Ratio,
            ProgressPermille = (int)Math.Round(Math.Clamp(progress.Ratio, 0.0, 1.0) * 1000.0, MidpointRounding.AwayFromZero),
            ProgressText = progressText,
            CriteriaText = criteriaText,
            PrerequisiteText = prerequisiteText,
            Counter = progress.Counter,
            NextThreshold = progress.NextThreshold,
            Points = progress.Points,
            NextPoints = progress.NextPoints,
            RewardText = definition.RewardText,
            Title = progress.Title,
            TitleId = progress.TitleId,
            TitleUnlocked = progress.TitleUnlocked,
            AccentIndex = progress.AccentIndex,
            LinkedAchievementId = progress.LinkedAchievementId,
        };
    }
}
