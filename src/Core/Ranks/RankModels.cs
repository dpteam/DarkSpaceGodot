using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Ranks;

/// <summary>Игровое событие модуля рангов для передачи в <see cref="RankService.RecordEvent(RankEvent)"/>.</summary>
public readonly record struct RankEvent
{
    /// <summary>Создаёт событие рангов.</summary>
    /// <param name="kind">Событие.</param>
    /// <param name="amount">Приращение счётчика (по умолчанию 1).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RankEvent(RankEventKind kind, long amount = 1, long gameSecond = 0)
    {
        Kind = kind;
        Amount = amount;
        GameSecond = gameSecond;
    }

    /// <summary>Событие.</summary>
    public RankEventKind Kind { get; init; }

    /// <summary>Приращение счётчика.</summary>
    public long Amount { get; init; }

    /// <summary>Игровая секунда события.</summary>
    public long GameSecond { get; init; }
}

/// <summary>Одно повышение степени знака, полученное при оценке событий.</summary>
public sealed class RankPromotion
{
    internal RankPromotion(
        string badgeId,
        string badgeName,
        RankBadgeCategory category,
        int previousDegree,
        int newDegree,
        int maxDegree,
        int pointsAwarded,
        long threshold,
        long gameSecond,
        bool unlockedTitle,
        string titleId,
        string title,
        ulong flourishSeed,
        int accentIndex)
    {
        BadgeId = badgeId;
        BadgeName = badgeName;
        Category = category;
        PreviousDegree = previousDegree;
        NewDegree = newDegree;
        MaxDegree = maxDegree;
        PointsAwarded = pointsAwarded;
        Threshold = threshold;
        GameSecond = gameSecond;
        UnlockedTitle = unlockedTitle;
        TitleId = titleId;
        Title = title;
        FlourishSeed = flourishSeed;
        AccentIndex = accentIndex;
    }

    /// <summary>Идентификатор знака.</summary>
    public string BadgeId { get; }

    /// <summary>Название знака.</summary>
    public string BadgeName { get; }

    /// <summary>Раздел каталога.</summary>
    public RankBadgeCategory Category { get; }

    /// <summary>Степень до повышения.</summary>
    public int PreviousDegree { get; }

    /// <summary>Новая степень.</summary>
    public int NewDegree { get; }

    /// <summary>Максимальная степень знака.</summary>
    public int MaxDegree { get; }

    /// <summary>Начисленные баллы отличия.</summary>
    public int PointsAwarded { get; }

    /// <summary>Порог счётчика, который был достигнут.</summary>
    public long Threshold { get; }

    /// <summary>Игровая секунда повышения.</summary>
    public long GameSecond { get; }

    /// <summary>Открылся ли вместе со степенью титул знака.</summary>
    public bool UnlockedTitle { get; }

    /// <summary>Идентификатор открытого титула или пустая строка.</summary>
    public string TitleId { get; }

    /// <summary>Название открытого титула или пустая строка.</summary>
    public string Title { get; }

    /// <summary>Детерминированный сид косметического «сияния» повышения.</summary>
    public ulong FlourishSeed { get; }

    /// <summary>Детерминированный индекс акцентной палитры (0…3).</summary>
    public int AccentIndex { get; }

    /// <summary>Знак достиг максимальной степени.</summary>
    public bool IsComplete => NewDegree >= MaxDegree;
}

/// <summary>Результат обработки события или переоценки знаков.</summary>
public sealed class RankEvaluationResult
{
    private static readonly RankPromotion[] NoPromotions = Array.Empty<RankPromotion>();
    private static readonly RankRewardInfo[] NoRewards = Array.Empty<RankRewardInfo>();

    internal RankEvaluationResult(
        IReadOnlyList<RankPromotion> promotions,
        IReadOnlyList<RankRewardInfo> rewardsUnlocked,
        int previousPoints,
        int totalPoints,
        RankTierInfo previousRank,
        RankTierInfo rank,
        bool suppressedBySandbox,
        long gameSecond,
        long eventCounter)
    {
        Promotions = promotions;
        RewardsUnlocked = rewardsUnlocked;
        PreviousPoints = previousPoints;
        TotalPoints = totalPoints;
        PreviousRank = previousRank;
        Rank = rank;
        SuppressedBySandbox = suppressedBySandbox;
        GameSecond = gameSecond;
        EventCounter = eventCounter;
    }

    /// <summary>Повышения степеней в детерминированном порядке.</summary>
    public IReadOnlyList<RankPromotion> Promotions { get; }

    /// <summary>Косметические награды, открытые этим результатом.</summary>
    public IReadOnlyList<RankRewardInfo> RewardsUnlocked { get; }

    /// <summary>Баллы отличия до обработки.</summary>
    public int PreviousPoints { get; }

    /// <summary>Баллы отличия после обработки.</summary>
    public int TotalPoints { get; }

    /// <summary>Ранг до обработки.</summary>
    public RankTierInfo PreviousRank { get; }

    /// <summary>Ранг после обработки.</summary>
    public RankTierInfo Rank { get; }

    /// <summary>Ранг повысился.</summary>
    public bool RankUp => Rank.Rank > PreviousRank.Rank;

    /// <summary>Были ли повышения степеней.</summary>
    public bool Changed => Promotions.Count > 0;

    /// <summary>Событие подавлено изоляцией песочницы.</summary>
    public bool SuppressedBySandbox { get; }

    /// <summary>Игровая секунда обработки.</summary>
    public long GameSecond { get; }

    /// <summary>Счётчик события после обработки (0 для переоценки и песочницы).</summary>
    public long EventCounter { get; }

    internal static RankEvaluationResult CreateNoChange(
        int points,
        RankTierInfo rank,
        long gameSecond,
        long eventCounter,
        bool suppressedBySandbox)
        => new(
            NoPromotions,
            NoRewards,
            points,
            points,
            rank,
            rank,
            suppressedBySandbox,
            gameSecond,
            eventCounter);
}

/// <summary>Подробный прогресс одного знака отличия для профиля, паузы и UI.</summary>
public sealed class RankBadgeProgress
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

    /// <summary>Событие критерия.</summary>
    public RankEventKind EventKind { get; init; }

    /// <summary>Текущая степень (0 — не получен).</summary>
    public int Degree { get; init; }

    /// <summary>Максимальная степень.</summary>
    public int MaxDegree { get; init; }

    /// <summary>Особый знак с одной степенью.</summary>
    public bool IsExceptional { get; init; }

    /// <summary>Знак достиг максимальной степени.</summary>
    public bool IsComplete { get; init; }

    /// <summary>Баллы, уже начисленные за степени знака.</summary>
    public int Points { get; init; }

    /// <summary>Баллы за следующую степень (0 на максимуме).</summary>
    public int NextPoints { get; init; }

    /// <summary>Текущий накопленный счётчик события.</summary>
    public long Counter { get; init; }

    /// <summary>Порог текущей степени (0 для нулевой степени).</summary>
    public long CurrentThreshold { get; init; }

    /// <summary>Порог следующей степени (равен текущему на максимуме).</summary>
    public long NextThreshold { get; init; }

    /// <summary>Доля прогресса до следующей степени 0…1 (1 на максимуме).</summary>
    public double Ratio { get; init; }

    /// <summary>Идентификатор пререквизита или пустая строка.</summary>
    public string PrerequisiteBadgeId { get; init; } = string.Empty;

    /// <summary>Название пререквизита или пустая строка.</summary>
    public string PrerequisiteName { get; init; } = string.Empty;

    /// <summary>Требуемая степень пререквизита.</summary>
    public int PrerequisiteMinDegree { get; init; }

    /// <summary>Текущая степень пререквизита.</summary>
    public int PrerequisiteCurrentDegree { get; init; }

    /// <summary>Пререквизит выполнен (или его нет).</summary>
    public bool PrerequisiteMet { get; init; }

    /// <summary>Знак заблокирован невыполненным пререквизитом.</summary>
    public bool IsLocked { get; init; }

    /// <summary>Название титула знака.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Идентификатор титула знака.</summary>
    public string TitleId { get; init; } = string.Empty;

    /// <summary>Титул знака открыт.</summary>
    public bool TitleUnlocked { get; init; }

    /// <summary>Текст косметической награды.</summary>
    public string RewardText { get; init; } = string.Empty;

    /// <summary>Связанное достижение как данные или пустая строка.</summary>
    public string LinkedAchievementId { get; init; } = string.Empty;

    /// <summary>Детерминированный индекс акцентной палитры (0…3).</summary>
    public int AccentIndex { get; init; }
}
