using System;
using DarkSpace.Core.Clans;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты чата, сходок, войн, тика, рейтингов и рангов кланов.</summary>
public sealed class ClanDiplomacyTests
{
    [Fact]
    public void Chat_PostValidatesTextAndTrimsHistory()
    {
        ClanSystem system = new(501UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "CHAT", "Чат", ClanJoinPolicy.Open, 100);
        ClanTestKit.AddMember(system, clan.Id, 2, "Летописец", 101);

        Assert.Equal(ClanErrorCode.NotMember, system.PostChatMessage(9, clan.Id, "Привет", 110).Code);
        Assert.Equal(ClanErrorCode.ChatEmpty, system.PostChatMessage(2, clan.Id, "   ", 110).Code);
        Assert.Equal(ClanErrorCode.ChatEmpty, system.PostChatMessage(2, clan.Id, null, 110).Code);
        Assert.Equal(ClanErrorCode.ChatTooLong, system.PostChatMessage(2, clan.Id, new string('а', 241), 110).Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.PostChatMessage(2, clan.Id, "строка\u0001с контролем", 110).Code);

        ClanResult<ClanChatEntry> posted = system.PostChatMessage(2, clan.Id, "  Держим курс!  ", 120);
        Assert.True(posted.Success, posted.Message);
        ClanChatEntry entry = posted.Value!;
        Assert.Equal(1L, entry.Id);
        Assert.Equal(2, entry.AuthorPlayerId);
        Assert.Equal("Летописец", entry.AuthorName);
        Assert.Equal(120L, entry.Tick);
        Assert.Equal("Держим курс!", entry.Text);
        Assert.False(entry.IsSystem);
        Assert.Single(clan.Chat);
        Assert.Equal(120L, system.CurrentTick);
        Assert.Equal(2L, clan.NextChatId);

        for (int i = 0; i < 104; i++)
        {
            ClanResult<ClanChatEntry> next = system.PostChatMessage(1, clan.Id, "Сообщение " + i, 130 + i);
            Assert.True(next.Success, next.Message);
        }

        Assert.Equal(ClanRules.MaxChatMessages, clan.Chat.Count);
        Assert.Equal(6L, clan.Chat[0].Id);
        Assert.Equal(105L, clan.Chat[^1].Id);
        Assert.Equal(106L, clan.NextChatId);
        Assert.Equal("Сообщение 103", clan.Chat[^1].Text);
    }

    [Fact]
    public void Meetings_AnnounceTickCompleteCancelExpireAndLimits()
    {
        ClanSystem system = new(601UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "MEET", "Сходки", ClanJoinPolicy.Open, 100);
        ClanTestKit.AddMember(system, clan.Id, 2, "Боец", 101, ClanRole.Fighter);
        ClanTestKit.AddMember(system, clan.Id, 3, "Офицер", 102, ClanRole.Officer);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.AnnounceMeeting(2, clan.Id, "Сходка", null, null, 200, 50, 0, 0, 110).Code);
        Assert.Equal(ClanErrorCode.MeetingInvalid, system.AnnounceMeeting(3, clan.Id, "A", null, null, 200, 50, 0, 0, 110).Code);
        Assert.Equal(ClanErrorCode.MeetingInvalid, system.AnnounceMeeting(3, clan.Id, "Сходка", null, null, 109, 50, 0, 0, 110).Code);
        Assert.Equal(ClanErrorCode.MeetingInvalid, system.AnnounceMeeting(3, clan.Id, "Сходка", null, null, 200, 0, 0, 0, 110).Code);
        Assert.Equal(ClanErrorCode.MeetingInvalid, system.AnnounceMeeting(3, clan.Id, "Сходка", null, null, 200, 50, -1, 0, 110).Code);
        Assert.Equal(ClanErrorCode.MeetingInvalid, system.AnnounceMeeting(3, clan.Id, "Сходка", new string('d', 241), null, 200, 50, 0, 0, 110).Code);

        ClanResult<ClanMeeting> announced = system.AnnounceMeeting(
            3,
            clan.Id,
            "  Большая сходка  ",
            "  Сбор у шлюза  ",
            "  Одиалют  ",
            200,
            50,
            300,
            100,
            110);
        Assert.True(announced.Success, announced.Message);
        ClanMeeting meeting = announced.Value!;
        Assert.Equal(1L, meeting.Id);
        Assert.Equal("Большая сходка", meeting.Title);
        Assert.Equal("Сбор у шлюза", meeting.Description);
        Assert.Equal("Одиалют", meeting.Location);
        Assert.Equal(200L, meeting.ScheduledAtTick);
        Assert.Equal(250L, meeting.EndsAtTick);
        Assert.Equal(ClanMeetingStatus.Scheduled, meeting.Status);
        Assert.Equal(0L, meeting.Score);
        Assert.Equal(300L, meeting.RewardCredits);
        Assert.Equal(100L, meeting.RewardPoints);
        Assert.Equal(3, meeting.CreatedByPlayerId);
        Assert.Equal(110L, meeting.CreatedAtTick);

        ClanTickResult before = system.Tick(199);
        Assert.Equal(199L, before.GameTick);
        Assert.Equal(0, before.StartedMeetings);
        Assert.Equal(ClanMeetingStatus.Scheduled, meeting.Status);

        ClanTickResult started = system.Tick(200);
        Assert.Equal(1, started.StartedMeetings);
        Assert.Equal(ClanMeetingStatus.Active, meeting.Status);
        Assert.Equal(0L, meeting.FinishedAtTick);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.CompleteMeeting(2, clan.Id, 1, 10, 205).Code);
        Assert.Equal(ClanErrorCode.MeetingNotFound, system.CompleteMeeting(3, clan.Id, 99, 10, 205).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.CompleteMeeting(3, clan.Id, 1, -1, 205).Code);
        ClanResult complete = system.CompleteMeeting(3, clan.Id, 1, 42, 210);
        Assert.True(complete.Success, complete.Message);
        Assert.Equal(ClanMeetingStatus.Completed, meeting.Status);
        Assert.Equal(42L, meeting.Score);
        Assert.Equal(210L, meeting.FinishedAtTick);
        Assert.Equal(300L, clan.Treasury.Credits);
        Assert.Equal(100L, clan.Points);
        Assert.Equal(1, clan.MeetingsCompleted);
        Assert.Equal(ClanTransactionKind.MeetingReward, clan.Treasury.Journal[^1].Kind);
        Assert.Equal(300L, clan.Treasury.Journal[^1].CreditsDelta);
        Assert.Equal(ClanErrorCode.MeetingNotActive, system.CompleteMeeting(3, clan.Id, 1, 44, 211).Code);
        Assert.Equal(ClanErrorCode.MeetingNotActive, system.CancelMeeting(3, clan.Id, 1, 211).Code);

        Assert.True(system.AnnounceMeeting(3, clan.Id, "Вечерняя", null, null, 300, 20, 0, 0, 220).Success);
        ClanMeeting expiring = clan.FindMeeting(2)!;
        ClanTickResult expired = system.Tick(320);
        Assert.Equal(320L, expired.GameTick);
        Assert.Equal(1, expired.ExpiredMeetings);
        Assert.Equal(ClanMeetingStatus.Expired, expiring.Status);
        Assert.Equal(320L, expiring.FinishedAtTick);
        Assert.Equal(ClanErrorCode.MeetingNotActive, system.CompleteMeeting(3, clan.Id, 2, 5, 321).Code);
        Assert.Equal(ClanErrorCode.MeetingNotActive, system.CancelMeeting(3, clan.Id, 2, 321).Code);

        ClanResult<ClanMeeting> nowMeeting = system.AnnounceMeeting(3, clan.Id, "Сейчас", null, null, 321, 100, 0, 0, 321);
        Assert.True(nowMeeting.Success, nowMeeting.Message);
        Assert.Equal(ClanMeetingStatus.Active, nowMeeting.Value!.Status);
        Assert.True(system.CancelMeeting(3, clan.Id, nowMeeting.Value.Id, 322).Success);
        Assert.Equal(ClanMeetingStatus.Cancelled, nowMeeting.Value.Status);
        Assert.Equal(322L, nowMeeting.Value.FinishedAtTick);
        Assert.Equal(ClanErrorCode.MeetingNotActive, system.CancelMeeting(3, clan.Id, nowMeeting.Value.Id, 323).Code);

        for (int i = 0; i < ClanRules.MaxActiveMeetings; i++)
        {
            Assert.True(system.AnnounceMeeting(3, clan.Id, "План " + i, null, null, 400, 10, 0, 0, 330 + i).Success);
        }

        Assert.Equal(ClanErrorCode.MeetingLimitReached, system.AnnounceMeeting(3, clan.Id, "Лишняя", null, null, 400, 10, 0, 0, 350).Code);
    }

    [Fact]
    public void Wars_DeclareScoreEndWinnerRewardAndDraw()
    {
        ClanSystem system = new(701UL);
        ClanState alpha = ClanTestKit.CreateClan(system, 1, "ALPH", "Альфа", ClanJoinPolicy.Open, 100);
        ClanState beta = ClanTestKit.CreateClan(system, 2, "BETA", "Бета", ClanJoinPolicy.Open, 100);
        ClanTestKit.AddMember(system, alpha.Id, 3, "Боец Альфы", 101, ClanRole.Fighter);
        ClanTestKit.AddMember(system, alpha.Id, 4, "Офицер Альфы", 102, ClanRole.Officer);
        ClanTestKit.AddMember(system, beta.Id, 5, "Боец Беты", 103, ClanRole.Fighter);
        ClanTestKit.AddMember(system, beta.Id, 6, "Офицер Беты", 104, ClanRole.Officer);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.DeclareWar(3, alpha.Id, beta.Id, 100, 500, 200, 1100).Code);
        Assert.Equal(ClanErrorCode.WarSelf, system.DeclareWar(1, alpha.Id, alpha.Id, 100, 500, 200, 1100).Code);
        Assert.Equal(ClanErrorCode.UnknownClan, system.DeclareWar(1, alpha.Id, 999, 100, 500, 200, 1100).Code);
        Assert.Equal(ClanErrorCode.WarInvalid, system.DeclareWar(1, alpha.Id, beta.Id, 0, 500, 200, 1100).Code);
        Assert.Equal(ClanErrorCode.WarInvalid, system.DeclareWar(1, alpha.Id, beta.Id, 100, -1, 200, 1100).Code);

        ClanResult<ClanWar> declared = system.DeclareWar(1, alpha.Id, beta.Id, 100, 500, 200, 1100);
        Assert.True(declared.Success, declared.Message);
        ClanWar war = declared.Value!;
        Assert.Equal(1L, war.Id);
        Assert.Equal(alpha.Id, war.AttackerClanId);
        Assert.Equal(beta.Id, war.DefenderClanId);
        Assert.Equal(1100L, war.StartedAtTick);
        Assert.Equal(1200L, war.EndsAtTick);
        Assert.Equal(ClanWarStatus.Active, war.Status);
        Assert.Equal(0L, war.AttackerScore);
        Assert.Equal(0L, war.DefenderScore);
        Assert.Equal(0L, war.WinnerClanId);
        Assert.Equal(500L, war.RewardCredits);
        Assert.Equal(200L, war.RewardPoints);

        Assert.Equal(ClanErrorCode.WarAlreadyActive, system.DeclareWar(1, alpha.Id, beta.Id, 100, 0, 0, 1101).Code);
        Assert.Equal(ClanErrorCode.WarAlreadyActive, system.DeclareWar(2, beta.Id, alpha.Id, 100, 0, 0, 1101).Code);
        Assert.Equal(ClanErrorCode.WarNotFound, system.RecordWarScore(3, 99, 10, 1102).Code);
        Assert.Equal(ClanErrorCode.WarNotParticipant, system.RecordWarScore(99, 1, 10, 1102).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.RecordWarScore(3, 1, 0, 1102).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.RecordWarScore(3, 1, -5, 1102).Code);

        Assert.True(system.RecordWarScore(3, 1, 100, 1103).Success);
        Assert.Equal(100L, war.AttackerScore);
        Assert.Equal(100L, alpha.FindMember(3)!.ContributionPoints);
        Assert.True(system.RecordWarScore(5, 1, 40, 1104).Success);
        Assert.Equal(40L, war.DefenderScore);
        Assert.Equal(40L, beta.FindMember(5)!.ContributionPoints);
        Assert.Equal(0L, alpha.Points);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.EndWar(3, 1, 1110).Code);
        Assert.Equal(ClanErrorCode.PermissionDenied, system.EndWar(4, 1, 1110).Code);
        ClanResult ended = system.EndWar(2, 1, 1110);
        Assert.True(ended.Success, ended.Message);
        Assert.Equal(ClanWarStatus.Finished, war.Status);
        Assert.Equal(alpha.Id, war.WinnerClanId);
        Assert.Equal(1110L, war.FinishedAtTick);
        Assert.Equal(500L, alpha.Treasury.Credits);
        Assert.Equal(200L, alpha.Points);
        Assert.Equal(1, alpha.WarsWon);
        Assert.Equal(0L, beta.Treasury.Credits);
        Assert.Equal(0, beta.WarsWon);
        Assert.Equal(ClanTransactionKind.WarReward, alpha.Treasury.Journal[^1].Kind);
        Assert.Equal(500L, alpha.Treasury.Journal[^1].CreditsDelta);
        Assert.Equal(ClanErrorCode.WarNotActive, system.EndWar(1, 1, 1111).Code);
        Assert.Equal(ClanErrorCode.WarNotActive, system.RecordWarScore(3, 1, 10, 1111).Code);

        ClanResult<ClanWar> second = system.DeclareWar(1, alpha.Id, beta.Id, 50, 100, 50, 1200);
        Assert.True(second.Success, second.Message);
        ClanWar draw = second.Value!;
        Assert.Equal(2L, draw.Id);
        Assert.True(system.RecordWarScore(3, 2, 10, 1210).Success);
        Assert.True(system.RecordWarScore(5, 2, 10, 1211).Success);
        Assert.True(system.EndWar(1, 2, 1220).Success);
        Assert.Equal(ClanWarStatus.Finished, draw.Status);
        Assert.Equal(0L, draw.WinnerClanId);
        Assert.Equal(500L, alpha.Treasury.Credits);
        Assert.Equal(200L, alpha.Points);
        Assert.Equal(1, alpha.WarsWon);
        Assert.Equal(0L, beta.Treasury.Credits);
    }

    [Fact]
    public void Wars_TickAutoFinishes_DisbandCancels_AndTickIsMonotonic()
    {
        ClanSystem system = new(702UL);
        ClanState alpha = ClanTestKit.CreateClan(system, 1, "AUTO", "Авто", ClanJoinPolicy.Open, 100);
        ClanState beta = ClanTestKit.CreateClan(system, 2, "AUT2", "Авто-2", ClanJoinPolicy.Open, 100);

        Assert.True(system.DeclareWar(1, alpha.Id, beta.Id, 100, 300, 100, 100).Success);
        Assert.True(system.RecordWarScore(1, 1, 50, 110).Success);
        Assert.True(system.RecordWarScore(2, 1, 20, 111).Success);
        ClanTickResult tick = system.Tick(200);
        Assert.Equal(200L, tick.GameTick);
        Assert.Single(tick.FinishedWars);
        Assert.Equal(1L, tick.FinishedWars[0]);
        ClanWar first = system.Wars[0];
        Assert.Equal(ClanWarStatus.Finished, first.Status);
        Assert.Equal(alpha.Id, first.WinnerClanId);
        Assert.Equal(200L, first.FinishedAtTick);
        Assert.Equal(300L, alpha.Treasury.Credits);
        Assert.Equal(100L, alpha.Points);
        Assert.Equal(1, alpha.WarsWon);

        Assert.True(system.DeclareWar(1, alpha.Id, beta.Id, 50, 0, 0, 210).Success);
        ClanTickResult drawTick = system.Tick(260);
        Assert.Single(drawTick.FinishedWars);
        Assert.Equal(0L, system.Wars[1].WinnerClanId);
        Assert.Equal(1, alpha.WarsWon);
        Assert.Equal(0, beta.WarsWon);

        Assert.True(system.DeclareWar(1, alpha.Id, beta.Id, 100, 0, 0, 270).Success);
        Assert.True(system.DisbandClan(1, alpha.Id, 280).Success);
        ClanWar cancelled = system.Wars[2];
        Assert.Equal(ClanWarStatus.Cancelled, cancelled.Status);
        Assert.Equal(0L, cancelled.WinnerClanId);
        Assert.Equal(280L, cancelled.FinishedAtTick);
        Assert.Empty(system.GetWarsForClan(alpha.Id, includeFinished: false));
        Assert.Equal(3, system.GetWarsForClan(alpha.Id, includeFinished: true).Count);
        Assert.Null(system.FindClanById(alpha.Id));

        ClanTickResult backwards = system.Tick(10);
        Assert.Equal(280L, backwards.GameTick);
        Assert.Equal(280L, system.CurrentTick);
        Assert.Empty(backwards.FinishedWars);
    }

    [Fact]
    public void Rankings_OrderByPointsWarsGoalsAndCreation_WithRenown()
    {
        ClanSystem system = new(801UL);
        ClanState charlie = ClanTestKit.CreateClan(system, 11, "RNC", "Чарли", ClanJoinPolicy.Application, 900);
        ClanState alpha = ClanTestKit.CreateClan(system, 12, "RNA", "Альфа", ClanJoinPolicy.Application, 1000);
        ClanState beta = ClanTestKit.CreateClan(system, 13, "RNB", "Бета", ClanJoinPolicy.Application, 1000);

        Assert.Equal(1, ClanRanks.Resolve(0).Level);
        Assert.Equal("Община", ClanRanks.Resolve(0).Title);
        Assert.Equal("Община", ClanRanks.Resolve(-5).Title);
        Assert.Equal("Община", ClanRanks.Resolve(499).Title);
        Assert.Equal("Братство", ClanRanks.Resolve(500).Title);
        Assert.Equal("Братство", ClanRanks.Resolve(1999).Title);
        Assert.Equal("Орден", ClanRanks.Resolve(2000).Title);
        Assert.Equal("Дом", ClanRanks.Resolve(6000).Title);
        Assert.Equal("Великий Приход", ClanRanks.Resolve(15000).Title);
        Assert.Equal("Великий Приход", ClanRanks.Resolve(999999).Title);
        Assert.Equal(5, ClanRanks.All.Count);

        var initial = system.GetRankings();
        Assert.Equal(3, initial.Count);
        Assert.Equal(charlie.Id, initial[0].ClanId);
        Assert.Equal(alpha.Id, initial[1].ClanId);
        Assert.Equal(beta.Id, initial[2].ClanId);
        Assert.Equal(1, initial[0].Rank);

        Assert.True(system.DepositResource(12, alpha.Id, 28, 500, 1010).Success);
        Assert.True(system.DepositResource(13, beta.Id, 28, 500, 1011).Success);
        Assert.Equal(500L, alpha.Points);
        Assert.Equal(500L, beta.Points);
        Assert.Equal("Братство", alpha.Rank.Title);
        Assert.Equal(2, alpha.Rank.Level);

        var afterPoints = system.GetRankings();
        Assert.Equal(alpha.Id, afterPoints[0].ClanId);
        Assert.Equal(beta.Id, afterPoints[1].ClanId);
        Assert.Equal(charlie.Id, afterPoints[2].ClanId);
        Assert.Equal(500L, afterPoints[0].Points);
        Assert.Equal(1, afterPoints[0].MemberCount);
        Assert.Equal(ClanRules.BaseMemberLimit, afterPoints[0].MemberLimit);
        Assert.Equal("Братство", afterPoints[0].RenownRank.Title);

        Assert.True(system.DeclareWar(13, beta.Id, charlie.Id, 100, 0, 0, 1020).Success);
        Assert.True(system.RecordWarScore(13, 1, 10, 1021).Success);
        Assert.True(system.EndWar(13, 1, 1022).Success);
        Assert.Equal(1, beta.WarsWon);
        Assert.Equal(500L, beta.Points);

        var afterBetaWar = system.GetRankings();
        Assert.Equal(beta.Id, afterBetaWar[0].ClanId);
        Assert.Equal(alpha.Id, afterBetaWar[1].ClanId);
        Assert.Equal(1, afterBetaWar[0].WarsWon);

        Assert.True(system.DeclareWar(12, alpha.Id, charlie.Id, 100, 0, 0, 1030).Success);
        Assert.True(system.RecordWarScore(12, 2, 5, 1031).Success);
        Assert.True(system.EndWar(12, 2, 1032).Success);
        Assert.Equal(1, alpha.WarsWon);

        var afterBothWars = system.GetRankings(limit: 2);
        Assert.Equal(2, afterBothWars.Count);
        Assert.Equal(alpha.Id, afterBothWars[0].ClanId);
        Assert.Equal(beta.Id, afterBothWars[1].ClanId);
        Assert.Equal(1, afterBothWars[0].Rank);
        Assert.Equal(2, afterBothWars[1].Rank);
        Assert.Equal("RNA", afterBothWars[0].Tag);
        Assert.Equal("Альфа", afterBothWars[0].Name);
    }
}
