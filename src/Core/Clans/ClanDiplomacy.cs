using System.Collections.Generic;

namespace DarkSpace.Core.Clans;

/// <summary>Клановая война как данные: стороны, срок, счёт, победитель и награда.</summary>
public sealed class ClanWar
{
    /// <summary>Глобальный идентификатор войны.</summary>
    public long Id { get; set; }

    /// <summary>Клан-атакующий (объявил войну).</summary>
    public long AttackerClanId { get; set; }

    /// <summary>Клан-защитник.</summary>
    public long DefenderClanId { get; set; }

    /// <summary>Тик объявления войны.</summary>
    public long StartedAtTick { get; set; }

    /// <summary>Тик автоматического завершения войны.</summary>
    public long EndsAtTick { get; set; }

    /// <summary>Статус войны.</summary>
    public ClanWarStatus Status { get; set; }

    /// <summary>Счёт атакующего клана.</summary>
    public long AttackerScore { get; set; }

    /// <summary>Счёт защищающегося клана.</summary>
    public long DefenderScore { get; set; }

    /// <summary>Идентификатор победителя или 0 при ничьей/отмене.</summary>
    public long WinnerClanId { get; set; }

    /// <summary>Награда победителю кредитами в казну.</summary>
    public long RewardCredits { get; set; }

    /// <summary>Награда победителю очками клана.</summary>
    public long RewardPoints { get; set; }

    /// <summary>Тик завершения/отмены войны.</summary>
    public long FinishedAtTick { get; set; }

    internal ClanWar Clone() => new()
    {
        Id = Id,
        AttackerClanId = AttackerClanId,
        DefenderClanId = DefenderClanId,
        StartedAtTick = StartedAtTick,
        EndsAtTick = EndsAtTick,
        Status = Status,
        AttackerScore = AttackerScore,
        DefenderScore = DefenderScore,
        WinnerClanId = WinnerClanId,
        RewardCredits = RewardCredits,
        RewardPoints = RewardPoints,
        FinishedAtTick = FinishedAtTick,
    };
}

/// <summary>Строка кланового рейтинга (очки, участники, войны, цели).</summary>
/// <param name="Rank">Место в рейтинге (с 1).</param>
/// <param name="ClanId">Идентификатор клана.</param>
/// <param name="Tag">Тег клана.</param>
/// <param name="Name">Название клана.</param>
/// <param name="Points">Очки клана.</param>
/// <param name="MemberCount">Число участников.</param>
/// <param name="MemberLimit">Лимит участников с учётом улучшений.</param>
/// <param name="WarsWon">Победы в войнах.</param>
/// <param name="GoalsCompleted">Завершённые цели.</param>
/// <param name="RenownRank">Ступень известности по очкам.</param>
public sealed record ClanRankingEntry(
    int Rank,
    long ClanId,
    string Tag,
    string Name,
    long Points,
    int MemberCount,
    int MemberLimit,
    int WarsWon,
    int GoalsCompleted,
    ClanRankTier RenownRank);

/// <summary>Краткая информация о приглашении игрока в конкретный клан.</summary>
/// <param name="ClanId">Идентификатор клана.</param>
/// <param name="ClanTag">Тег клана.</param>
/// <param name="ClanName">Название клана.</param>
/// <param name="Invite">Приглашение.</param>
public sealed record ClanInviteListing(long ClanId, string ClanTag, string ClanName, ClanInvite Invite);

/// <summary>Итог детерминированного тика кланового модуля.</summary>
public sealed class ClanTickResult
{
    /// <summary>Создаёт итог тика.</summary>
    /// <param name="gameTick">Тик, на котором выполнен шаг.</param>
    /// <param name="expiredInvites">Сколько приглашений истекло.</param>
    /// <param name="expiredApplications">Сколько заявок истекло.</param>
    /// <param name="startedMeetings">Сколько сходок перешло в активные.</param>
    /// <param name="expiredMeetings">Сколько сходок истекло.</param>
    /// <param name="finishedWars">Идентификаторы завершённых войн.</param>
    public ClanTickResult(
        long gameTick,
        int expiredInvites,
        int expiredApplications,
        int startedMeetings,
        int expiredMeetings,
        IReadOnlyList<long> finishedWars)
    {
        GameTick = gameTick;
        ExpiredInvites = expiredInvites;
        ExpiredApplications = expiredApplications;
        StartedMeetings = startedMeetings;
        ExpiredMeetings = expiredMeetings;
        FinishedWars = finishedWars;
    }

    /// <summary>Тик, на котором выполнен шаг.</summary>
    public long GameTick { get; }

    /// <summary>Сколько приглашений истекло.</summary>
    public int ExpiredInvites { get; }

    /// <summary>Сколько заявок истекло.</summary>
    public int ExpiredApplications { get; }

    /// <summary>Сколько сходок перешло в активные.</summary>
    public int StartedMeetings { get; }

    /// <summary>Сколько сходок истекло без завершения.</summary>
    public int ExpiredMeetings { get; }

    /// <summary>Идентификаторы автоматически завершённых войн.</summary>
    public IReadOnlyList<long> FinishedWars { get; }
}
