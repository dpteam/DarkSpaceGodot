using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Clans;

public sealed partial class ClanSystem
{
    /// <summary>Публикует сообщение в истории кланового чата (любой участник).</summary>
    /// <param name="actorPlayerId">Игрок-участник.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="text">Текст сообщения (до 240 символов).</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult<ClanChatEntry> PostChatMessage(int actorPlayerId, long clanId, string? text, long gameTick)
    {
        ClanResult? error = CheckMember(clanId, actorPlayerId, out ClanState clan, out ClanMember actor);
        if (error is not null)
        {
            return ClanResult<ClanChatEntry>.Fail(error.Code, error.Message);
        }

        string normalized = text?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return ClanResult<ClanChatEntry>.Fail(ClanErrorCode.ChatEmpty, ClanMessages.For(ClanErrorCode.ChatEmpty));
        }

        if (normalized.Length > ClanRules.MaxChatMessageLength)
        {
            return ClanResult<ClanChatEntry>.Fail(ClanErrorCode.ChatTooLong, ClanMessages.For(ClanErrorCode.ChatTooLong));
        }

        for (int i = 0; i < normalized.Length; i++)
        {
            char c = normalized[i];
            if (char.IsControl(c) && c != '\n' && c != '\t')
            {
                return ClanResult<ClanChatEntry>.Fail(
                    ClanErrorCode.InvalidParameter,
                    "Сообщение чата содержит недопустимые управляющие символы.");
            }
        }

        long now = ClanRules.ClampTick(gameTick);
        var entry = new ClanChatEntry
        {
            Id = Math.Max(1L, clan.NextChatId),
            AuthorPlayerId = actorPlayerId,
            AuthorName = actor.DisplayName,
            Tick = now,
            Text = normalized,
            IsSystem = false,
        };

        clan.NextChatId = ClanRules.SafeAdd(clan.NextChatId, 1L);
        clan.Chat.Add(entry);
        if (clan.Chat.Count > ClanRules.MaxChatMessages)
        {
            clan.Chat.RemoveRange(0, clan.Chat.Count - ClanRules.MaxChatMessages);
        }

        TouchTick(now);
        return ClanResult<ClanChatEntry>.Ok(entry);
    }

    /// <summary>Объявляет клановую сходку (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="title">Название сходки (2–64 символа).</param>
    /// <param name="description">Описание (до 240 символов).</param>
    /// <param name="location">Место проведения (до 64 символов).</param>
    /// <param name="scheduledAtTick">Тик начала (не раньше текущего).</param>
    /// <param name="durationTicks">Длительность в тиках (больше 0).</param>
    /// <param name="rewardCredits">Награда кредитами в казну при завершении.</param>
    /// <param name="rewardPoints">Награда очками клана при завершении.</param>
    /// <param name="gameTick">Текущий игровой тик.</param>
    public ClanResult<ClanMeeting> AnnounceMeeting(
        int actorPlayerId,
        long clanId,
        string title,
        string? description,
        string? location,
        long scheduledAtTick,
        long durationTicks,
        long rewardCredits,
        long rewardPoints,
        long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageMeetings, out ClanState clan, out _);
        if (error is not null)
        {
            return ClanResult<ClanMeeting>.Fail(error.Code, error.Message);
        }

        if (!ClanRules.TryNormalizeText(title, 2, 64, out string normalizedTitle))
        {
            return ClanResult<ClanMeeting>.Fail(
                ClanErrorCode.MeetingInvalid,
                "Название сходки должно содержать от 2 до 64 символов.");
        }

        if (!TryNormalizeNote(description, 240, out string normalizedDescription)
            || !TryNormalizeNote(location, 64, out string normalizedLocation))
        {
            return ClanResult<ClanMeeting>.Fail(
                ClanErrorCode.MeetingInvalid,
                "Описание или место сходки слишком длинные.");
        }

        long now = ClanRules.ClampTick(gameTick);
        long scheduled = ClanRules.ClampTick(scheduledAtTick);
        if (scheduled < now)
        {
            return ClanResult<ClanMeeting>.Fail(
                ClanErrorCode.MeetingInvalid,
                "Нельзя назначить сходку на прошедший тик.");
        }

        if (durationTicks <= 0L || scheduled == long.MaxValue)
        {
            return ClanResult<ClanMeeting>.Fail(
                ClanErrorCode.MeetingInvalid,
                "Длительность сходки должна быть положительной.");
        }

        long ends = ClanRules.SafeAdd(scheduled, durationTicks);
        if (ends <= scheduled)
        {
            return ClanResult<ClanMeeting>.Fail(
                ClanErrorCode.MeetingInvalid,
                "Слишком большая длительность сходки.");
        }

        if (rewardCredits < 0L || rewardCredits > ClanRules.MaxTreasuryCredits
            || rewardPoints < 0L || rewardPoints > ClanRules.MaxClanPoints)
        {
            return ClanResult<ClanMeeting>.Fail(
                ClanErrorCode.MeetingInvalid,
                "Награда за сходку вне допустимых границ.");
        }

        int active = 0;
        for (int i = 0; i < clan.Meetings.Count; i++)
        {
            ClanMeetingStatus status = clan.Meetings[i].Status;
            if (status == ClanMeetingStatus.Scheduled || status == ClanMeetingStatus.Active)
            {
                active++;
            }
        }

        if (active >= ClanRules.MaxActiveMeetings)
        {
            return ClanResult<ClanMeeting>.Fail(
                ClanErrorCode.MeetingLimitReached,
                ClanMessages.For(ClanErrorCode.MeetingLimitReached));
        }

        var meeting = new ClanMeeting
        {
            Id = Math.Max(1L, clan.NextMeetingId),
            Title = normalizedTitle,
            Description = normalizedDescription,
            Location = normalizedLocation,
            ScheduledAtTick = scheduled,
            EndsAtTick = ends,
            Status = scheduled <= now ? ClanMeetingStatus.Active : ClanMeetingStatus.Scheduled,
            Score = 0L,
            RewardCredits = rewardCredits,
            RewardPoints = rewardPoints,
            CreatedByPlayerId = actorPlayerId,
            CreatedAtTick = now,
            FinishedAtTick = 0L,
        };

        clan.NextMeetingId = ClanRules.SafeAdd(clan.NextMeetingId, 1L);
        clan.Meetings.Add(meeting);
        TouchTick(now);
        return ClanResult<ClanMeeting>.Ok(meeting);
    }

    /// <summary>Завершает сходку с записью счёта и выплатой объявленной награды (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="meetingId">Идентификатор сходки.</param>
    /// <param name="score">Итоговый счёт (неотрицательный).</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult CompleteMeeting(int actorPlayerId, long clanId, long meetingId, long score, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageMeetings, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        ClanMeeting? meeting = clan.FindMeeting(meetingId);
        if (meeting is null)
        {
            return ClanMessages.Fail(ClanErrorCode.MeetingNotFound);
        }

        if (meeting.Status != ClanMeetingStatus.Scheduled && meeting.Status != ClanMeetingStatus.Active)
        {
            return ClanMessages.Fail(ClanErrorCode.MeetingNotActive);
        }

        if (score < 0L || score > ClanRules.MaxScore)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount, "Счёт сходки вне допустимого диапазона.");
        }

        long now = ClanRules.ClampTick(gameTick);
        meeting.Status = ClanMeetingStatus.Completed;
        meeting.Score = score;
        meeting.FinishedAtTick = now;
        clan.MeetingsCompleted = Math.Max(0, clan.MeetingsCompleted) + 1;

        if (meeting.RewardCredits > 0L)
        {
            long space = ClanRules.MaxTreasuryCredits - clan.Treasury.Credits;
            long actualReward = Math.Min(space, meeting.RewardCredits);
            if (actualReward > 0L)
            {
                clan.Treasury.Credits += actualReward;
                AddJournal(
                    clan,
                    now,
                    0,
                    ClanTransactionKind.MeetingReward,
                    actualReward,
                    -1,
                    0L,
                    string.Create(CultureInfo.InvariantCulture, $"Сходка #{meeting.Id}: {meeting.Title}"));
            }
        }

        if (meeting.RewardPoints > 0L)
        {
            AddClanPoints(clan, meeting.RewardPoints);
        }

        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Отменяет незавершённую сходку (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="meetingId">Идентификатор сходки.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult CancelMeeting(int actorPlayerId, long clanId, long meetingId, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageMeetings, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        ClanMeeting? meeting = clan.FindMeeting(meetingId);
        if (meeting is null)
        {
            return ClanMessages.Fail(ClanErrorCode.MeetingNotFound);
        }

        if (meeting.Status != ClanMeetingStatus.Scheduled && meeting.Status != ClanMeetingStatus.Active)
        {
            return ClanMessages.Fail(ClanErrorCode.MeetingNotActive);
        }

        long now = ClanRules.ClampTick(gameTick);
        meeting.Status = ClanMeetingStatus.Cancelled;
        meeting.FinishedAtTick = now;
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Объявляет войну другому клану (только лидер атакующего клана).</summary>
    /// <param name="actorPlayerId">Игрок-лидер атакующего клана.</param>
    /// <param name="attackerClanId">Клан-атакующий.</param>
    /// <param name="defenderClanId">Клан-защитник.</param>
    /// <param name="durationTicks">Длительность войны в тиках (больше 0).</param>
    /// <param name="rewardCredits">Награда победителю кредитами в казну.</param>
    /// <param name="rewardPoints">Награда победителю очками клана.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult<ClanWar> DeclareWar(
        int actorPlayerId,
        long attackerClanId,
        long defenderClanId,
        long durationTicks,
        long rewardCredits,
        long rewardPoints,
        long gameTick)
    {
        ClanResult? error = CheckPermission(
            attackerClanId,
            actorPlayerId,
            ClanPermission.ManageDiplomacy,
            out _,
            out _);
        if (error is not null)
        {
            return ClanResult<ClanWar>.Fail(error.Code, error.Message);
        }

        if (attackerClanId == defenderClanId)
        {
            return ClanResult<ClanWar>.Fail(ClanErrorCode.WarSelf, ClanMessages.For(ClanErrorCode.WarSelf));
        }

        if (_registry.FindById(defenderClanId) is null)
        {
            return ClanResult<ClanWar>.Fail(
                ClanErrorCode.UnknownClan,
                "Клан-защитник не найден.");
        }

        if (durationTicks <= 0L)
        {
            return ClanResult<ClanWar>.Fail(ClanErrorCode.WarInvalid, "Длительность войны должна быть положительной.");
        }

        if (rewardCredits < 0L || rewardCredits > ClanRules.MaxTreasuryCredits
            || rewardPoints < 0L || rewardPoints > ClanRules.MaxClanPoints)
        {
            return ClanResult<ClanWar>.Fail(ClanErrorCode.WarInvalid, "Награда за войну вне допустимых границ.");
        }

        for (int i = 0; i < _registry.Wars.Count; i++)
        {
            ClanWar existing = _registry.Wars[i];
            if (existing.Status != ClanWarStatus.Active)
            {
                continue;
            }

            bool samePair = (existing.AttackerClanId == attackerClanId && existing.DefenderClanId == defenderClanId)
                || (existing.AttackerClanId == defenderClanId && existing.DefenderClanId == attackerClanId);
            if (samePair)
            {
                return ClanResult<ClanWar>.Fail(
                    ClanErrorCode.WarAlreadyActive,
                    ClanMessages.For(ClanErrorCode.WarAlreadyActive));
            }
        }

        long now = ClanRules.ClampTick(gameTick);
        if (now == long.MaxValue)
        {
            return ClanResult<ClanWar>.Fail(ClanErrorCode.WarInvalid, "Некорректный тик начала войны.");
        }

        long ends = ClanRules.SafeAdd(now, durationTicks);
        if (ends <= now)
        {
            return ClanResult<ClanWar>.Fail(ClanErrorCode.WarInvalid, "Слишком большая длительность войны.");
        }

        var war = new ClanWar
        {
            Id = Math.Max(1L, _registry.NextWarId),
            AttackerClanId = attackerClanId,
            DefenderClanId = defenderClanId,
            StartedAtTick = now,
            EndsAtTick = ends,
            Status = ClanWarStatus.Active,
            AttackerScore = 0L,
            DefenderScore = 0L,
            WinnerClanId = 0L,
            RewardCredits = rewardCredits,
            RewardPoints = rewardPoints,
            FinishedAtTick = 0L,
        };

        _registry.AddWar(war);
        TouchTick(now);
        return ClanResult<ClanWar>.Ok(war);
    }

    /// <summary>Начисляет очки одной из сторон войны; игрок должен быть участником клана-стороны.</summary>
    /// <param name="actorPlayerId">Игрок-участник войны.</param>
    /// <param name="warId">Идентификатор войны.</param>
    /// <param name="score">Очки (больше 0).</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult RecordWarScore(int actorPlayerId, long warId, long score, long gameTick)
    {
        ClanWar? war = _registry.FindWar(warId);
        if (war is null)
        {
            return ClanMessages.Fail(ClanErrorCode.WarNotFound);
        }

        if (war.Status != ClanWarStatus.Active)
        {
            return ClanMessages.Fail(ClanErrorCode.WarNotActive);
        }

        if (score <= 0L || score > ClanRules.MaxScore)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount, "Очки войны должны быть положительными и в пределах лимита.");
        }

        ClanState? attacker = _registry.FindById(war.AttackerClanId);
        ClanState? defender = _registry.FindById(war.DefenderClanId);
        ClanMember? attackerMember = attacker?.FindMember(actorPlayerId);
        ClanMember? defenderMember = defender?.FindMember(actorPlayerId);

        if (attackerMember is null && defenderMember is null)
        {
            return ClanMessages.Fail(ClanErrorCode.WarNotParticipant);
        }

        if (attackerMember is not null)
        {
            if (war.AttackerScore > ClanRules.MaxScore - score)
            {
                return ClanMessages.Fail(ClanErrorCode.InvalidAmount, "Счёт атакующего клана превысит лимит.");
            }

            war.AttackerScore += score;
            AddMemberPoints(attackerMember, score);
        }
        else if (defenderMember is not null)
        {
            if (war.DefenderScore > ClanRules.MaxScore - score)
            {
                return ClanMessages.Fail(ClanErrorCode.InvalidAmount, "Счёт защищающегося клана превысит лимит.");
            }

            war.DefenderScore += score;
            AddMemberPoints(defenderMember, score);
        }

        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Завершает активную войну досрочно (только лидер одного из участвующих кланов).</summary>
    /// <param name="actorPlayerId">Игрок-лидер атакующего или защищающегося клана.</param>
    /// <param name="warId">Идентификатор войны.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult EndWar(int actorPlayerId, long warId, long gameTick)
    {
        ClanWar? war = _registry.FindWar(warId);
        if (war is null)
        {
            return ClanMessages.Fail(ClanErrorCode.WarNotFound);
        }

        if (war.Status != ClanWarStatus.Active)
        {
            return ClanMessages.Fail(ClanErrorCode.WarNotActive);
        }

        bool allowed = false;
        ClanState? attacker = _registry.FindById(war.AttackerClanId);
        ClanState? defender = _registry.FindById(war.DefenderClanId);
        if (attacker is not null && attacker.HasPermission(actorPlayerId, ClanPermission.ManageDiplomacy))
        {
            allowed = true;
        }
        else if (defender is not null && defender.HasPermission(actorPlayerId, ClanPermission.ManageDiplomacy))
        {
            allowed = true;
        }

        if (!allowed)
        {
            return ClanMessages.Fail(
                ClanErrorCode.PermissionDenied,
                "Завершить войну может только лидер одного из участвующих кланов.");
        }

        long now = ClanRules.ClampTick(gameTick);
        FinishWar(war, now);
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>
    /// Детерминированный тик: истечение приглашений/заявок, перевод сходок в активные/истёкшие,
    /// автоматическое завершение войн по сроку с подсчётом победителя и наград.
    /// </summary>
    /// <param name="gameTick">Игровой тик (раньше текущего не откатывает время).</param>
    public ClanTickResult Tick(long gameTick)
    {
        long target = Math.Max(CurrentTick, ClanRules.ClampTick(gameTick));
        CurrentTick = target;
        _registry.LastTick = target;

        int expiredInvites = 0;
        int expiredApplications = 0;
        int startedMeetings = 0;
        int expiredMeetings = 0;

        for (int c = 0; c < _registry.Clans.Count; c++)
        {
            ClanState clan = _registry.Clans[c];
            for (int i = clan.Invites.Count - 1; i >= 0; i--)
            {
                if (target >= clan.Invites[i].ExpiresAtTick)
                {
                    clan.Invites.RemoveAt(i);
                    expiredInvites++;
                }
            }

            for (int i = clan.Applications.Count - 1; i >= 0; i--)
            {
                if (target >= clan.Applications[i].ExpiresAtTick)
                {
                    clan.Applications.RemoveAt(i);
                    expiredApplications++;
                }
            }

            for (int i = 0; i < clan.Meetings.Count; i++)
            {
                ClanMeeting meeting = clan.Meetings[i];
                if (meeting.Status == ClanMeetingStatus.Scheduled && target >= meeting.ScheduledAtTick)
                {
                    meeting.Status = ClanMeetingStatus.Active;
                    startedMeetings++;
                }

                if (meeting.Status == ClanMeetingStatus.Active && target >= meeting.EndsAtTick)
                {
                    meeting.Status = ClanMeetingStatus.Expired;
                    meeting.FinishedAtTick = target;
                    expiredMeetings++;
                }
            }
        }

        var finishedWars = new List<long>();
        for (int i = 0; i < _registry.Wars.Count; i++)
        {
            ClanWar war = _registry.Wars[i];
            if (war.Status == ClanWarStatus.Active && target >= war.EndsAtTick)
            {
                FinishWar(war, target);
                finishedWars.Add(war.Id);
            }
        }

        return new ClanTickResult(
            target,
            expiredInvites,
            expiredApplications,
            startedMeetings,
            expiredMeetings,
            finishedWars);
    }

    /// <summary>Возвращает клановый рейтинг: очки, победы, цели, дата создания, id.</summary>
    /// <param name="limit">Сколько верхних строк вернуть (≤ 0 — все).</param>
    public IReadOnlyList<ClanRankingEntry> GetRankings(int limit = 0)
    {
        var sorted = new List<ClanState>(_registry.Clans);
        sorted.Sort(static (left, right) =>
        {
            int byPoints = right.Points.CompareTo(left.Points);
            if (byPoints != 0)
            {
                return byPoints;
            }

            int byWars = right.WarsWon.CompareTo(left.WarsWon);
            if (byWars != 0)
            {
                return byWars;
            }

            int byGoals = right.GoalsCompleted.CompareTo(left.GoalsCompleted);
            if (byGoals != 0)
            {
                return byGoals;
            }

            int byCreated = left.CreatedAtTick.CompareTo(right.CreatedAtTick);
            if (byCreated != 0)
            {
                return byCreated;
            }

            return left.Id.CompareTo(right.Id);
        });

        int count = sorted.Count;
        if (limit > 0 && limit < count)
        {
            count = limit;
        }

        var result = new List<ClanRankingEntry>(count);
        for (int i = 0; i < count; i++)
        {
            ClanState clan = sorted[i];
            result.Add(new ClanRankingEntry(
                i + 1,
                clan.Id,
                clan.Tag,
                clan.Name,
                clan.Points,
                clan.MemberCount,
                clan.MemberLimit,
                clan.WarsWon,
                clan.GoalsCompleted,
                clan.Rank));
        }

        return result;
    }

    private static void AddMemberPoints(ClanMember member, long points)
    {
        if (points <= 0L)
        {
            return;
        }

        member.ContributionPoints = Math.Min(
            ClanRules.MaxClanPoints,
            ClanRules.SafeAdd(member.ContributionPoints, points));
    }

    private void FinishWar(ClanWar war, long tick)
    {
        if (war.Status != ClanWarStatus.Active)
        {
            return;
        }

        war.Status = ClanWarStatus.Finished;
        war.FinishedAtTick = ClanRules.ClampTick(tick);
        if (war.AttackerScore > war.DefenderScore)
        {
            war.WinnerClanId = war.AttackerClanId;
        }
        else if (war.DefenderScore > war.AttackerScore)
        {
            war.WinnerClanId = war.DefenderClanId;
        }
        else
        {
            war.WinnerClanId = 0L;
        }

        if (war.WinnerClanId == 0L)
        {
            return;
        }

        ClanState? winner = _registry.FindById(war.WinnerClanId);
        if (winner is null)
        {
            return;
        }

        winner.WarsWon = Math.Max(0, winner.WarsWon) + 1;
        if (war.RewardCredits > 0L)
        {
            long space = ClanRules.MaxTreasuryCredits - winner.Treasury.Credits;
            long actualReward = Math.Min(space, war.RewardCredits);
            if (actualReward > 0L)
            {
                winner.Treasury.Credits += actualReward;
                AddJournal(
                    winner,
                    war.FinishedAtTick,
                    0,
                    ClanTransactionKind.WarReward,
                    actualReward,
                    -1,
                    0L,
                    string.Create(CultureInfo.InvariantCulture, $"Победа в войне #{war.Id}"));
            }
        }

        if (war.RewardPoints > 0L)
        {
            AddClanPoints(winner, war.RewardPoints);
        }
    }
}
