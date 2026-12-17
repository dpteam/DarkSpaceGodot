using System;
using DarkSpace.Core.Romance;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты кооперативных приглашений, согласия, приватности и блокировок.</summary>
public sealed class RomanceCoopTests
{
    private const ulong Sender = 11UL;
    private const ulong Recipient = 22UL;

    [Fact]
    public void Privacy_NobodyRejectsEveryone()
    {
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Nobody };
        Assert.False(RomanceCoopSettings.Allows(settings.InvitePrivacy, RomanceSocialTie.Crew));
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        RomanceCoopResult result = RomanceCoopService.Invite(
            state,
            Recipient,
            "Боб",
            RomanceInviteKind.Courtship,
            settings,
            false,
            RomanceSocialTie.Crew,
            1000L);
        Assert.False(result.Success);
        Assert.Equal(RomanceCoopDenial.Privacy, result.Denial);
    }

    [Fact]
    public void Privacy_FriendsAllowsFriendsAndCrew()
    {
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Friends };
        Assert.True(RomanceCoopSettings.Allows(settings.InvitePrivacy, RomanceSocialTie.Friend));
        Assert.True(RomanceCoopSettings.Allows(settings.InvitePrivacy, RomanceSocialTie.Crew));
        Assert.False(RomanceCoopSettings.Allows(settings.InvitePrivacy, RomanceSocialTie.Acquaintance));
        Assert.False(RomanceCoopSettings.Allows(settings.InvitePrivacy, RomanceSocialTie.Stranger));
    }

    [Fact]
    public void Privacy_CrewOnlyAllowsCrew()
    {
        Assert.True(RomanceCoopSettings.Allows(RomancePrivacy.Crew, RomanceSocialTie.Crew));
        Assert.False(RomanceCoopSettings.Allows(RomancePrivacy.Crew, RomanceSocialTie.Friend));
    }

    [Fact]
    public void Invite_CreatesPendingDeterministicRecord()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Everyone };
        RomanceCoopResult first = RomanceCoopService.Invite(
            state, Recipient, "Боб", RomanceInviteKind.Courtship, settings, false, RomanceSocialTie.Friend, 1000L);
        Assert.True(first.Success);
        Assert.NotNull(first.Invite);
        Assert.Equal(RomanceInviteState.Pending, first.Invite!.State);
        Assert.True(first.Invite.ExpiresSecond > first.Invite.CreatedSecond);
        Assert.Equal(Sender, first.Invite.FromId);
        Assert.Equal(Recipient, first.Invite.ToId);
        Assert.False(string.IsNullOrWhiteSpace(first.Invite.Message));

        RomanceCoopState other = RomanceTestKit.CoopState(Sender);
        RomanceCoopResult second = RomanceCoopService.Invite(
            other, Recipient, "Боб", RomanceInviteKind.Courtship, settings, false, RomanceSocialTie.Friend, 1000L);
        Assert.Equal(first.Invite.InviteId, second.Invite!.InviteId);
        Assert.Equal(first.Invite.Seed, second.Invite.Seed);
    }

    [Fact]
    public void Invite_BlockedRecipientRejects()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        RomanceCoopResult result = RomanceCoopService.Invite(
            state,
            Recipient,
            "Боб",
            RomanceInviteKind.Gift,
            new RomanceCoopSettings(),
            true,
            RomanceSocialTie.Crew,
            1000L);
        Assert.Equal(RomanceCoopDenial.Blocked, result.Denial);
    }

    [Fact]
    public void Invite_CooldownBetweenAttempts()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Everyone };
        Assert.True(RomanceCoopService.Invite(
            state, Recipient, "Боб", RomanceInviteKind.Courtship, settings, false,
            RomanceSocialTie.Friend, 1000L).Success);
        RomanceCoopResult second = RomanceCoopService.Invite(
            state, Recipient, "Боб", RomanceInviteKind.Gift, settings, false,
            RomanceSocialTie.Friend, 1010L);
        Assert.Equal(RomanceCoopDenial.Cooldown, second.Denial);
    }

    [Fact]
    public void Accept_OnlyRecipientCanDecide()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Everyone };
        RomanceCoopResult invite = RomanceCoopService.Invite(
            state, Recipient, "Боб", RomanceInviteKind.Courtship, settings, false, RomanceSocialTie.Friend, 1000L);
        RomanceCoopResult wrong = RomanceCoopService.Accept(state, invite.Invite!.InviteId, Sender, 1100L);
        Assert.False(wrong.Success);
        Assert.Equal(RomanceCoopDenial.NotRecipient, wrong.Denial);
        RomanceCoopResult accepted = RomanceCoopService.Accept(state, invite.Invite.InviteId, Recipient, 1100L);
        Assert.True(accepted.Success);
        Assert.Equal(RomanceInviteState.Accepted, accepted.Invite!.State);
        Assert.NotNull(accepted.Pair);
        Assert.True(accepted.Pair!.IsActive);
        Assert.False(string.IsNullOrWhiteSpace(accepted.Pair.PairedTitle));
    }

    [Fact]
    public void Decline_DoesNotPenalizeOrCreatePair()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Everyone };
        RomanceCoopResult invite = RomanceCoopService.Invite(
            state, Recipient, "Боб", RomanceInviteKind.Date, settings, false, RomanceSocialTie.Friend, 1000L);
        RomanceCoopResult declined = RomanceCoopService.Decline(
            state, invite.Invite!.InviteId, Recipient, 1100L);
        Assert.True(declined.Success);
        Assert.Equal(RomanceInviteState.Declined, declined.Invite!.State);
        Assert.Empty(state.Pairs);
        Assert.Null(declined.Pair);
    }

    [Fact]
    public void DeclineWithBlock_BlocksSenderAndInvites()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Everyone };
        RomanceCoopResult invite = RomanceCoopService.Invite(
            state, Recipient, "Боб", RomanceInviteKind.Courtship, settings, false, RomanceSocialTie.Friend, 1000L);
        RomanceCoopResult blocked = RomanceCoopService.Decline(
            state, invite.Invite!.InviteId, Recipient, 1100L, block: true);
        Assert.True(blocked.Success);
        Assert.Equal(RomanceInviteState.Blocked, blocked.Invite!.State);
        RomancePeerSettings? peer = state.FindPeer(Sender);
        Assert.NotNull(peer);
        Assert.True(peer!.IsBlocked);
        Assert.True(RomanceCoopService.Unblock(state, Sender));
        Assert.False(state.FindPeer(Sender)!.IsBlocked);
    }

    [Fact]
    public void Accept_ExpiredInviteRejected()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Everyone };
        RomanceCoopResult invite = RomanceCoopService.Invite(
            state, Recipient, "Боб", RomanceInviteKind.Courtship, settings, false, RomanceSocialTie.Friend, 1000L);
        RomanceCoopResult expired = RomanceCoopService.Accept(
            state,
            invite.Invite!.InviteId,
            Recipient,
            1000L + RomanceCoopState.InviteLifetimeSeconds + 1L);
        Assert.False(expired.Success);
        Assert.Equal(RomanceCoopDenial.Expired, expired.Denial);
    }

    [Fact]
    public void AlreadyPaired_RejectsNewPairInvite()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        var settings = new RomanceCoopSettings { InvitePrivacy = RomancePrivacy.Everyone };
        RomanceCoopResult first = RomanceCoopService.Invite(
            state, Recipient, "Боб", RomanceInviteKind.Courtship, settings, false, RomanceSocialTie.Friend, 1000L);
        Assert.True(RomanceCoopService.Accept(state, first.Invite!.InviteId, Recipient, 1100L).Success);
        RomanceCoopResult second = RomanceCoopService.Invite(
            state,
            Recipient,
            "Боб",
            RomanceInviteKind.PairTitle,
            settings,
            false,
            RomanceSocialTie.Friend,
            2000L);
        Assert.Equal(RomanceCoopDenial.AlreadyPaired, second.Denial);
    }

    [Fact]
    public void PairTitle_IsDeterministicAndSafe()
    {
        string first = RomancePairTitles.Create(12345UL, "Анна", "Боб");
        string second = RomancePairTitles.Create(12345UL, "Анна", "Боб");
        string other = RomancePairTitles.Create(54321UL, "Анна", "Боб");
        Assert.Equal(first, second);
        Assert.False(string.IsNullOrWhiteSpace(first));
        Assert.True(first.Length <= 64);
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void SharedAchievements_AreDeduplicatedAndCapped()
    {
        var pair = new RomancePair { PairId = 1UL, PlayerA = Sender, PlayerB = Recipient };
        Assert.True(RomanceCoopService.AddSharedAchievement(pair, "Первый подарок"));
        Assert.False(RomanceCoopService.AddSharedAchievement(pair, "Первый подарок"));
        for (int i = 0; i < 12; i++)
        {
            RomanceCoopService.AddSharedAchievement(pair, "Достижение " + i);
        }

        Assert.True(pair.SharedAchievements.Count <= 8);
        RomanceCoopService.AddSharedGift(pair, "item-1");
        Assert.Equal(1, pair.SharedGiftCount);
    }

    [Fact]
    public void Breakup_OnlyParticipantCanEndPair()
    {
        var pair = new RomancePair
        {
            PairId = 77UL,
            PlayerA = Sender,
            PlayerB = Recipient,
            IsActive = true,
            FormedSecond = 1000L,
        };
        var state = new RomanceCoopState { OwnerId = Sender, OwnerName = "Анна" };
        state.Pairs.Add(pair);
        RomanceCoopResult intruder = RomanceCoopService.Breakup(state, 77UL, 999UL, 2000L);
        Assert.False(intruder.Success);
        RomanceCoopResult ended = RomanceCoopService.Breakup(state, 77UL, Sender, 2100L);
        Assert.True(ended.Success);
        Assert.False(pair.IsActive);
        Assert.Equal(2100L, pair.BrokenSecond);
    }

    [Fact]
    public void Snapshot_IsIndependentCopy()
    {
        RomanceCoopState state = RomanceTestKit.CoopState(Sender);
        var pair = new RomancePair
        {
            PairId = 5UL,
            PlayerA = Sender,
            PlayerB = Recipient,
            IsActive = true,
            PairedTitle = "Тихая звезда",
        };
        state.Pairs.Add(pair);
        RomanceCoopState snapshot = RomanceCoopService.Snapshot(state);
        snapshot.Pairs[0].SharedGiftCount = 9;
        snapshot.OwnerName = "Изменено";
        Assert.Equal(0, state.Pairs[0].SharedGiftCount);
        Assert.Equal("Анна", state.OwnerName);
    }

}
