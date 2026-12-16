using System;
using DarkSpace.Core.Clans;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты участников: вступление, приглашения, заявки, роли, права, лидерство и исключение.</summary>
public sealed class ClanMembershipTests
{
    [Fact]
    public void OpenClan_JoinAndDuplicateProtection()
    {
        ClanSystem system = new(1UL);
        ClanState clan = ClanTestKit.CreateClan(system, leaderId: 1, tag: "OPEN", policy: ClanJoinPolicy.Open);

        ClanResult<ClanMember> joined = system.JoinOpenClan(2, "  Боец  ", clan.Id, 1100);
        Assert.True(joined.Success, joined.Message);
        Assert.Equal(ClanRole.Novice, joined.Value!.Role);
        Assert.Equal("Боец", joined.Value.DisplayName);
        Assert.Equal(1100L, joined.Value.JoinedAtTick);
        Assert.Equal(1100L, joined.Value.LastSeenTick);
        Assert.True(joined.Value.IsOnline);
        Assert.Equal(2, clan.MemberCount);

        Assert.Equal(ClanErrorCode.AlreadyInClan, system.JoinOpenClan(2, "Боец", clan.Id, 1101).Code);

        ClanState other = ClanTestKit.CreateClan(system, leaderId: 3, tag: "OTHER", policy: ClanJoinPolicy.Open, tick: 1102);
        Assert.Equal(ClanErrorCode.AlreadyInClan, system.JoinOpenClan(2, "Боец", other.Id, 1103).Code);
        Assert.Equal(ClanErrorCode.PlayerNameInvalid, system.JoinOpenClan(4, " ", clan.Id, 1104).Code);
    }

    [Fact]
    public void JoinOpenClan_RejectsApplicationInviteOnlyAndClosedPolicies()
    {
        ClanSystem system = new(2UL);
        ClanState application = ClanTestKit.CreateClan(system, 1, "APP1", "Заявочный", ClanJoinPolicy.Application);
        Assert.Equal(ClanErrorCode.JoinPolicyNotOpen, system.JoinOpenClan(10, "Игрок", application.Id, 1100).Code);

        ClanState inviteOnly = ClanTestKit.CreateClan(system, 2, "INV1", "Закрытый приглашениями", ClanJoinPolicy.InviteOnly, 1101);
        Assert.Equal(ClanErrorCode.JoinPolicyNotOpen, system.JoinOpenClan(10, "Игрок", inviteOnly.Id, 1102).Code);

        ClanState closed = ClanTestKit.CreateClan(system, 3, "CLOS", "Закрытый", ClanJoinPolicy.Closed, 1103);
        Assert.Equal(ClanErrorCode.JoinPolicyClosed, system.JoinOpenClan(10, "Игрок", closed.Id, 1104).Code);
        Assert.Equal(ClanErrorCode.JoinPolicyClosed, system.ApplyToClan(10, "Игрок", closed.Id, null, 1105).Code);
    }

    [Fact]
    public void Invites_IssueAcceptDeclineRevokeDuplicateAndExpire()
    {
        ClanSystem system = new(3UL);
        ClanState clan = ClanTestKit.CreateClan(system, leaderId: 1, tag: "INVT", policy: ClanJoinPolicy.InviteOnly, tick: 100);

        ClanResult<ClanInvite> invite = system.InvitePlayer(1, clan.Id, 2, "Приглашённый", 110, durationTicks: 100);
        Assert.True(invite.Success, invite.Message);
        Assert.Equal(1, invite.Value!.InviteId);
        Assert.Equal(2, invite.Value.PlayerId);
        Assert.Equal("Приглашённый", invite.Value.DisplayName);
        Assert.Equal(110L, invite.Value.IssuedAtTick);
        Assert.Equal(210L, invite.Value.ExpiresAtTick);
        Assert.Single(system.GetPendingInvitesForPlayer(2));
        Assert.Equal("INVT", system.GetPendingInvitesForPlayer(2)[0].ClanTag);

        ClanResult<ClanInvite> duplicate = system.InvitePlayer(1, clan.Id, 2, "Приглашённый", 120);
        Assert.False(duplicate.Success);
        Assert.Equal(ClanErrorCode.InviteAlreadyExists, duplicate.Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.InvitePlayer(1, clan.Id, 3, "Третий", 120, 0).Code);
        Assert.Equal(ClanErrorCode.PlayerNameInvalid, system.InvitePlayer(1, clan.Id, 3, new string('x', 33), 120).Code);
        Assert.Equal(ClanErrorCode.AlreadyInClan, system.InvitePlayer(1, clan.Id, 1, "Лидер", 120).Code);

        ClanResult<ClanMember> accepted = system.AcceptInvite(2, null, clan.Id, 150);
        Assert.True(accepted.Success, accepted.Message);
        Assert.Equal("Приглашённый", accepted.Value!.DisplayName);
        Assert.Equal(ClanRole.Novice, accepted.Value.Role);
        Assert.Equal(150L, accepted.Value.JoinedAtTick);
        Assert.Empty(clan.Invites);
        Assert.Equal(ClanErrorCode.InviteNotFound, system.AcceptInvite(2, "Имя", clan.Id, 151).Code);

        Assert.True(system.InvitePlayer(1, clan.Id, 3, "Третий", 200, 50).Success);
        Assert.True(system.DeclineInvite(3, clan.Id, 210).Success);
        Assert.Equal(ClanErrorCode.InviteNotFound, system.DeclineInvite(3, clan.Id, 211).Code);

        Assert.True(system.InvitePlayer(1, clan.Id, 4, "Четвёртый", 220, 50).Success);
        Assert.Equal(ClanErrorCode.PermissionDenied, system.RevokeInvite(2, clan.Id, 4, 230).Code);
        Assert.True(system.RevokeInvite(1, clan.Id, 4, 230).Success);
        Assert.Equal(ClanErrorCode.InviteNotFound, system.RevokeInvite(1, clan.Id, 4, 231).Code);

        Assert.True(system.InvitePlayer(1, clan.Id, 5, "Пятый", 300, 10).Success);
        Assert.Equal(ClanErrorCode.InviteExpired, system.AcceptInvite(5, "Пятый", clan.Id, 310).Code);
        ClanTickResult tick = system.Tick(310);
        Assert.Equal(1, tick.ExpiredInvites);
        Assert.Empty(clan.Invites);
        Assert.Equal(ClanErrorCode.InviteNotFound, system.AcceptInvite(5, "Пятый", clan.Id, 311).Code);
        Assert.Empty(system.GetPendingInvitesForPlayer(5));
    }

    [Fact]
    public void Invite_ExpiredInviteCanBeReissued_AndNameFallbackUsed()
    {
        ClanSystem system = new(31UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "REIN", "Переприглашение", ClanJoinPolicy.InviteOnly, 100);
        Assert.True(system.InvitePlayer(1, clan.Id, 2, null, 100, 5).Success);
        Assert.Equal("Игрок 2", clan.FindInvite(2)!.DisplayName);
        Assert.Equal(ClanErrorCode.InviteExpired, system.AcceptInvite(2, "Игрок 2", clan.Id, 105).Code);

        Assert.True(system.InvitePlayer(1, clan.Id, 2, "Новое имя", 106, 50).Success);
        Assert.Equal(2, clan.FindInvite(2)!.InviteId);
        ClanResult<ClanMember> accepted = system.AcceptInvite(2, "  ", clan.Id, 110);
        Assert.True(accepted.Success, accepted.Message);
        Assert.Equal("Новое имя", accepted.Value!.DisplayName);
    }

    [Fact]
    public void Applications_SubmitReviewRejectCancelAndExpire()
    {
        ClanSystem system = new(4UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "APPL", "Заявки", ClanJoinPolicy.Application, 100);
        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 110, ClanRole.Officer);
        Assert.True(system.SetJoinPolicy(1, clan.Id, ClanJoinPolicy.Application, 111).Success);
        ClanMember officer = clan.FindMember(2)!;

        Assert.Equal(ClanErrorCode.JoinPolicyNotApplication, system.ApplyToClan(4, "Четвёртый", ClanTestKit.CreateClan(system, 99, "OPN2", "Открытый", ClanJoinPolicy.Open, 112).Id, null, 113).Code);
        Assert.Equal(ClanErrorCode.PlayerNameInvalid, system.ApplyToClan(4, " ", clan.Id, null, 114).Code);
        Assert.Equal(ClanErrorCode.ApplicationMessageTooLong, system.ApplyToClan(4, "Четвёртый", clan.Id, new string('а', 161), 114).Code);

        ClanResult<ClanApplication> application = system.ApplyToClan(4, "Четвёртый", clan.Id, "  Хочу в рейд  ", 120, 100);
        Assert.True(application.Success, application.Message);
        Assert.Equal(1, application.Value!.ApplicationId);
        Assert.Equal("Хочу в рейд", application.Value.Message);
        Assert.Equal(120L, application.Value.SubmittedAtTick);
        Assert.Equal(220L, application.Value.ExpiresAtTick);
        Assert.Equal(ClanErrorCode.ApplicationAlreadyExists, system.ApplyToClan(4, "Четвёртый", clan.Id, null, 121).Code);
        Assert.Equal(ClanErrorCode.AlreadyInClan, system.ApplyToClan(1, "Лидер", clan.Id, null, 121).Code);

        Assert.Equal(ClanErrorCode.NotMember, system.ReviewApplication(4, clan.Id, 1, true, 122).Code);
        Assert.Equal(ClanErrorCode.ApplicationNotFound, system.ReviewApplication(officer.PlayerId, clan.Id, 99, true, 122).Code);
        Assert.True(system.ReviewApplication(officer.PlayerId, clan.Id, 1, true, 130).Success);
        Assert.NotNull(clan.FindMember(4));
        Assert.Equal(ClanRole.Novice, clan.FindMember(4)!.Role);
        Assert.Null(clan.FindApplication(1));
        Assert.Equal(ClanErrorCode.ApplicationNotFound, system.ReviewApplication(officer.PlayerId, clan.Id, 1, false, 131).Code);

        Assert.True(system.ApplyToClan(5, "Пятый", clan.Id, null, 140).Success);
        Assert.True(system.ReviewApplication(officer.PlayerId, clan.Id, 2, false, 141).Success);
        Assert.Null(clan.FindMember(5));
        Assert.Null(clan.FindApplication(2));

        Assert.True(system.ApplyToClan(6, "Шестой", clan.Id, null, 150).Success);
        Assert.Equal(ClanErrorCode.ApplicationNotFound, system.CancelApplication(5, clan.Id, 3, 151).Code);
        Assert.True(system.CancelApplication(6, clan.Id, 3, 151).Success);
        Assert.Null(clan.FindApplication(3));

        Assert.True(system.ApplyToClan(7, "Седьмой", clan.Id, null, 160, 10).Success);
        Assert.Equal(ClanErrorCode.ApplicationExpired, system.ReviewApplication(officer.PlayerId, clan.Id, 4, true, 170).Code);
        Assert.Equal(1, system.Tick(170).ExpiredApplications);
        Assert.Empty(clan.Applications);
        Assert.Null(clan.FindMember(7));
    }

    [Fact]
    public void Applications_FullClanKeepsApplicationUntilCapacity()
    {
        ClanSystem system = new(41UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "FULL", "Полный", ClanJoinPolicy.Application, 100);
        for (int player = 2; player <= 16; player++)
        {
            ClanTestKit.AddMember(system, clan.Id, player, "Участник", 100 + player);
        }

        Assert.True(system.SetJoinPolicy(1, clan.Id, ClanJoinPolicy.Application, 200).Success);
        Assert.True(system.ApplyToClan(50, "Новый", clan.Id, null, 201).Success);
        Assert.Equal(ClanErrorCode.ClanFull, system.ReviewApplication(1, clan.Id, 1, true, 202).Code);
        Assert.NotNull(clan.FindApplication(1));
        Assert.Null(clan.FindMember(50));
    }

    [Fact]
    public void Invites_RespectFullClanAndPendingLimits()
    {
        ClanSystem system = new(5UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "LIM1", "Лимиты", ClanJoinPolicy.Open, 100);
        ClanState inviteClan = ClanTestKit.CreateClan(system, 100, "LIM2", "Приглашения", ClanJoinPolicy.InviteOnly, 101);

        Assert.True(system.InvitePlayer(100, inviteClan.Id, 101, "Ожидающий", 110, 1000).Success);
        for (int target = 102; target <= 130; target++)
        {
            Assert.True(system.InvitePlayer(100, inviteClan.Id, target, "Игрок", 110, 1000).Success);
        }

        Assert.Equal(30, inviteClan.Invites.Count);
        Assert.Equal(ClanErrorCode.InviteLimitReached, system.InvitePlayer(100, inviteClan.Id, 131, "Лишний", 111, 1000).Code);

        for (int player = 2; player <= 15; player++)
        {
            ClanTestKit.AddMember(system, clan.Id, player, "Участник", 112);
        }

        Assert.Equal(15, clan.MemberCount);
        Assert.True(system.InvitePlayer(1, clan.Id, 20, "Двадцатый", 113, 1000).Success);
        ClanTestKit.AddMember(system, clan.Id, 16, "Последний", 114);
        Assert.Equal(16, clan.MemberCount);
        Assert.Equal(ClanErrorCode.ClanFull, system.AcceptInvite(20, "Двадцатый", clan.Id, 115).Code);
        Assert.Equal(ClanErrorCode.ClanFull, system.InvitePlayer(1, clan.Id, 21, "Двадцать первый", 115).Code);
    }

    [Fact]
    public void JoinByCode_RotateAndExpire()
    {
        ClanSystem system = new(6UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "CODE", "Кодовый", ClanJoinPolicy.Application, 100);
        string firstCode = clan.JoinCode;

        Assert.Equal(ClanErrorCode.InvalidJoinCode, system.JoinByCode(2, "Второй", "BAD", 110).Code);
        string wrong = firstCode == "AAAAAA" ? "BBBBBB" : "AAAAAA";
        Assert.Equal(ClanErrorCode.InvalidJoinCode, system.JoinByCode(2, "Второй", wrong, 110).Code);
        Assert.Equal(ClanErrorCode.PlayerNameInvalid, system.JoinByCode(2, " ", firstCode, 110).Code);

        ClanResult<ClanMember> joined = system.JoinByCode(2, "Второй", "  " + firstCode.ToLowerInvariant() + " ", 111);
        Assert.True(joined.Success, joined.Message);
        Assert.Equal(ClanRole.Novice, joined.Value!.Role);
        Assert.Equal(ClanErrorCode.AlreadyInClan, system.JoinByCode(2, "Второй", firstCode, 112).Code);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.RotateJoinCode(2, clan.Id, 120).Code);
        ClanTestKit.AddMember(system, clan.Id, 3, "Офицер", 120, ClanRole.Officer);
        Assert.Equal(ClanErrorCode.PermissionDenied, system.RotateJoinCode(2, clan.Id, 120).Code);

        Assert.Equal(ClanErrorCode.InvalidParameter, system.RotateJoinCode(3, clan.Id, 120, 120).Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.RotateJoinCode(3, clan.Id, 120, 50).Code);

        ClanResult<string> rotated = system.RotateJoinCode(3, clan.Id, 120, 200);
        Assert.True(rotated.Success, rotated.Message);
        Assert.True(ClanJoinCodes.IsValidCode(rotated.Value));
        Assert.NotEqual(firstCode, rotated.Value);
        Assert.Equal(rotated.Value, clan.JoinCode);
        Assert.Null(system.FindClanByJoinCode(firstCode));

        Assert.Equal(ClanErrorCode.JoinCodeExpired, system.JoinByCode(4, "Четвёртый", rotated.Value, 200).Code);
        Assert.Equal(ClanErrorCode.JoinCodeExpired, system.JoinByCode(4, "Четвёртый", rotated.Value, 250).Code);
    }

    [Fact]
    public void JoinByCode_ClosedClanRejected()
    {
        ClanSystem system = new(61UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "CLCD", "Закрытый код", ClanJoinPolicy.Closed, 100);
        Assert.Equal(ClanErrorCode.JoinPolicyClosed, system.JoinByCode(2, "Второй", clan.JoinCode, 110).Code);
        Assert.True(system.InvitePlayer(1, clan.Id, 2, "Второй", 111).Success);
        Assert.Equal(ClanErrorCode.JoinPolicyClosed, system.AcceptInvite(2, "Второй", clan.Id, 112).Code);
    }

    [Fact]
    public void Roles_PermissionMatrixAndAssignmentRestrictions()
    {
        ClanSystem system = new(7UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "ROLE", "Роли", ClanJoinPolicy.Open, 100);
        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 101, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 3, "Мастер", 102, ClanRole.Master);
        ClanTestKit.AddMember(system, clan.Id, 4, "Боец", 103, ClanRole.Fighter);
        ClanTestKit.AddMember(system, clan.Id, 5, "Послушник", 104, ClanRole.Novice);

        Assert.Equal(ClanRole.Leader, clan.FindMember(1)!.Role);
        Assert.Equal(ClanRole.Officer, clan.FindMember(2)!.Role);
        Assert.Equal(ClanRole.Master, clan.FindMember(3)!.Role);
        Assert.Equal(ClanRole.Fighter, clan.FindMember(4)!.Role);
        Assert.Equal(ClanRole.Novice, clan.FindMember(5)!.Role);
        Assert.Equal("Лидер", ClanRoleRules.GetTitle(ClanRole.Leader));
        Assert.Equal("Офицер", ClanRoleRules.GetTitle(ClanRole.Officer));
        Assert.Equal("Мастер", ClanRoleRules.GetTitle(ClanRole.Master));
        Assert.Equal("Боец", ClanRoleRules.GetTitle(ClanRole.Fighter));
        Assert.Equal("Послушник", ClanRoleRules.GetTitle(ClanRole.Novice));

        Assert.True(ClanRoleRules.HasPermission(ClanRole.Officer, ClanPermission.WithdrawTreasury));
        Assert.False(ClanRoleRules.HasPermission(ClanRole.Master, ClanPermission.WithdrawTreasury));
        Assert.True(ClanRoleRules.HasPermission(ClanRole.Master, ClanPermission.ManageStorage));
        Assert.True(ClanRoleRules.HasPermission(ClanRole.Master, ClanPermission.ManageGoals));
        Assert.False(ClanRoleRules.HasPermission(ClanRole.Fighter, ClanPermission.ManageStorage));
        Assert.True(ClanRoleRules.HasPermission(ClanRole.Fighter, ClanPermission.Deposit));
        Assert.True(ClanRoleRules.HasPermission(ClanRole.Novice, ClanPermission.Chat));
        Assert.False(ClanRoleRules.HasPermission(ClanRole.Novice, ClanPermission.SetRoles));
        Assert.True(clan.HasPermission(1, ClanPermission.SetRoles));
        Assert.False(clan.HasPermission(2, ClanPermission.SetRoles));
        Assert.False(clan.HasPermission(99, ClanPermission.Chat));
        Assert.Equal(ClanPermission.None, ClanRoleRules.GetPermissions((ClanRole)99));

        Assert.Equal(ClanErrorCode.PermissionDenied, system.SetMemberRole(2, clan.Id, 5, ClanRole.Fighter, 110).Code);
        Assert.Equal(ClanErrorCode.RoleInvalid, system.SetMemberRole(1, clan.Id, 5, (ClanRole)99, 110).Code);
        Assert.Equal(ClanErrorCode.TargetNotMember, system.SetMemberRole(1, clan.Id, 99, ClanRole.Fighter, 110).Code);
        Assert.Equal(ClanErrorCode.CannotChangeLeaderRole, system.SetMemberRole(1, clan.Id, 1, ClanRole.Fighter, 110).Code);
        Assert.Equal(ClanErrorCode.CannotAssignLeaderRole, system.SetMemberRole(1, clan.Id, 5, ClanRole.Leader, 110).Code);

        Assert.True(system.SetMemberRole(1, clan.Id, 5, ClanRole.Fighter, 111).Success);
        Assert.Equal(ClanRole.Fighter, clan.FindMember(5)!.Role);
    }

    [Fact]
    public void LeaveAndKick_ProtectLeaderSelfAndRank()
    {
        ClanSystem system = new(8UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "KICK", "Кик", ClanJoinPolicy.Open, 100);
        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 101, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 3, "Офицер-2", 102, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 4, "Мастер", 103, ClanRole.Master);
        ClanTestKit.AddMember(system, clan.Id, 5, "Боец", 104, ClanRole.Fighter);
        ClanTestKit.AddMember(system, clan.Id, 6, "Послушник", 105, ClanRole.Novice);

        Assert.Equal(ClanErrorCode.CannotLeaveAsLeader, system.LeaveClan(1, clan.Id, 110).Code);
        Assert.True(system.LeaveClan(6, clan.Id, 110).Success);
        Assert.Null(clan.FindMember(6));
        Assert.Equal(ClanErrorCode.NotMember, system.LeaveClan(6, clan.Id, 111).Code);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.KickMember(5, clan.Id, 6, 112).Code);
        Assert.Equal(ClanErrorCode.CannotKickLeader, system.KickMember(2, clan.Id, 1, 112).Code);
        Assert.Equal(ClanErrorCode.CannotKickLeader, system.KickMember(1, clan.Id, 1, 112).Code);
        Assert.Equal(ClanErrorCode.CannotKickSelf, system.KickMember(2, clan.Id, 2, 112).Code);
        Assert.Equal(ClanErrorCode.InsufficientRank, system.KickMember(2, clan.Id, 3, 112).Code);
        Assert.Equal(ClanErrorCode.TargetNotMember, system.KickMember(2, clan.Id, 99, 112).Code);

        Assert.True(system.KickMember(2, clan.Id, 4, 113).Success);
        Assert.Null(clan.FindMember(4));
        Assert.True(system.KickMember(2, clan.Id, 5, 114).Success);
        Assert.Null(clan.FindMember(5));
        Assert.True(system.KickMember(1, clan.Id, 2, 115).Success);
        Assert.Null(clan.FindMember(2));
        Assert.Equal(2, clan.MemberCount);
    }

    [Fact]
    public void TransferLeadership_OldLeaderBecomesOfficer_AndCanLeave()
    {
        ClanSystem system = new(9UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "LEAD", "Передача", ClanJoinPolicy.Open, 100);
        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 101, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 3, "Боец", 102, ClanRole.Fighter);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.TransferLeadership(2, clan.Id, 3, 110).Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.TransferLeadership(1, clan.Id, 1, 110).Code);
        Assert.Equal(ClanErrorCode.TargetNotMember, system.TransferLeadership(1, clan.Id, 99, 110).Code);

        Assert.True(system.TransferLeadership(1, clan.Id, 3, 111).Success);
        Assert.Equal(ClanRole.Officer, clan.FindMember(1)!.Role);
        Assert.Equal(ClanRole.Leader, clan.FindMember(3)!.Role);
        Assert.Same(clan.FindMember(3), clan.Leader);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.SetMemberRole(1, clan.Id, 2, ClanRole.Master, 112).Code);
        Assert.Equal(ClanErrorCode.PermissionDenied, system.DisbandClan(1, clan.Id, 112).Code);
        Assert.True(system.SetMemberRole(3, clan.Id, 1, ClanRole.Master, 112).Success);
        Assert.True(system.LeaveClan(1, clan.Id, 113).Success);
        Assert.Null(clan.FindMember(1));
        Assert.Equal(ClanErrorCode.CannotLeaveAsLeader, system.LeaveClan(3, clan.Id, 114).Code);
        Assert.True(system.DisbandClan(3, clan.Id, 115).Success);
    }

    [Fact]
    public void MemberPresence_UpdatesOnlineAndLastSeen()
    {
        ClanSystem system = new(10UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "ONLN", "Онлайн", ClanJoinPolicy.Open, 100);
        ClanTestKit.AddMember(system, clan.Id, 2, "Второй", 110);
        ClanMember member = clan.FindMember(2)!;

        Assert.True(system.SetMemberOnline(2, clan.Id, false, 200).Success);
        Assert.False(member.IsOnline);
        Assert.Equal(200L, member.LastSeenTick);
        Assert.True(system.SetMemberOnline(2, clan.Id, true, 150).Success);
        Assert.True(member.IsOnline);
        Assert.Equal(200L, member.LastSeenTick);
        Assert.Equal(ClanErrorCode.NotMember, system.SetMemberOnline(3, clan.Id, true, 210).Code);
        Assert.Equal(ClanErrorCode.UnknownClan, system.SetMemberOnline(2, 999, true, 210).Code);
    }
}
