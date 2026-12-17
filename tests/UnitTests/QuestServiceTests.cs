using DarkSpace.Core.Factions;
using DarkSpace.Core.Quests;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сервиса заданий: принятие, прогресс, сдача, выборы, провал, повторы, waypoint.</summary>
public sealed class QuestServiceTests
{
    private static QuestService NewService() => new(QuestTestKit.WorldSeed);

    private static QuestResult AcceptOffer(QuestService service, string definitionId, string offerId = "test-offer", double time = 100.0)
    {
        Assert.True(service.Offer(QuestTestKit.Offer(definitionId, offerId), time).Success);
        return service.Accept(offerId, time);
    }

    private static void CompleteAllRequired(QuestService service, QuestEntry entry, double time, int step = 0)
    {
        for (int i = 0; i < entry.Definition.Objectives.Count; i++)
        {
            QuestObjectiveDefinition objective = entry.Definition.Objectives[i];
            if (objective.Optional)
            {
                continue;
            }

            if (objective.Kind == QuestObjectiveKind.Choice)
            {
                continue;
            }

            QuestResult result = service.Advance(entry.InstanceId, objective.Id, objective.RequiredCount, time + step);
            Assert.True(result.Success, result.Code + ": " + result.Message);
            step++;
        }
    }

    [Fact]
    public void Offer_AddsOfferedEntry_AndRejectsDuplicates()
    {
        QuestService service = NewService();
        QuestResult first = service.Offer(QuestTestKit.Offer("side-lost-cargo", "offer-1"), 50.0);
        Assert.True(first.Success);
        Assert.Equal("offered", first.Code);
        Assert.NotNull(first.Entry);
        Assert.Equal(QuestStatus.Offered, first.Entry!.Status);
        Assert.Equal(50.0, first.Entry.OfferedAtSimTime);
        Assert.Equal(0.0, first.Entry.DeadlineSimTime);
        Assert.Single(service.Log.Entries);

        QuestResult duplicate = service.Offer(QuestTestKit.Offer("side-old-debt", "offer-1"), 60.0);
        Assert.False(duplicate.Success);
        Assert.Equal("duplicate", duplicate.Code);
        Assert.False(service.Offer(null!, 60.0).Success);
    }

    [Fact]
    public void Accept_MovesOfferToActive_SetsDeadlineAndRejectsWrongStatus()
    {
        QuestService service = NewService();
        QuestDefinition def = QuestCatalog.Get("side-lost-cargo")!;
        QuestResult accepted = AcceptOffer(service, "side-lost-cargo", "offer-1", 100.0);
        Assert.True(accepted.Success);
        Assert.Equal("accepted", accepted.Code);
        Assert.Equal(QuestStatus.Active, accepted.Entry!.Status);
        Assert.Equal(100.0, accepted.Entry.AcceptedAtSimTime);
        Assert.Equal(100.0 + def.DeadlineSeconds, accepted.Entry.DeadlineSimTime);
        Assert.Equal(1, service.Log.ActiveCount);
        Assert.Null(service.Log.Find("nope"));
        Assert.Equal("not-found", service.Accept("missing", 10.0).Code);
        QuestResult twice = service.Accept("offer-1", 101.0);
        Assert.False(twice.Success);
        Assert.Equal("not-offer", twice.Code);
    }

    [Fact]
    public void Accept_ChecksRequirements_UnlessSandboxAnyMission()
    {
        QuestService service = NewService();
        // personal/ story? Используем определение с требованиями через ручное предложение.
        QuestOffer offer = QuestTestKit.Offer("faction-patrol-ledger", "req-offer");
        Assert.True(service.Offer(offer, 10.0).Success);
        QuestContext low = QuestTestKit.Context(QuestTestKit.Request(level: 1, reputation: 0, faction: FactionId.FreeTradersGuild));
        QuestResult denied = service.Accept("req-offer", 10.0, low);
        Assert.False(denied.Success);
        Assert.Equal("requirements", denied.Code);
        Assert.Equal(QuestStatus.Offered, service.Log.Find("req-offer")!.Status);

        QuestContext good = QuestTestKit.Context(QuestTestKit.Request(level: 1, reputation: 100, faction: FactionId.OrderOfKeepers));
        Assert.True(service.Accept("req-offer", 10.0, good).Success);

        QuestService sandboxService = new(QuestTestKit.WorldSeed, QuestTestKit.Sandbox(anyMission: true));
        sandboxService.Offer(offer, 10.0);
        Assert.True(sandboxService.Accept("req-offer", 10.0, low).Success);
    }

    [Fact]
    public void Accept_EnforcesMaxActive()
    {
        QuestService service = NewService();
        for (int i = 0; i < QuestLimits.MaxActive; i++)
        {
            QuestResult r = AcceptOffer(service, "side-lost-cargo", "active-" + i, 10.0 + i);
            Assert.True(r.Success, r.Message);
        }

        service.Offer(QuestTestKit.Offer("side-old-debt", "one-more"), 100.0);
        QuestResult over = service.Accept("one-more", 100.0);
        Assert.False(over.Success);
        Assert.Equal("max-active", over.Code);
    }

    [Fact]
    public void DeclineAndDefer_PersistStatusReplyProgressAndDeadline()
    {
        QuestService service = NewService();
        QuestOffer declinedOffer = QuestTestKit.Offer("side-lost-cargo", "declined-offer");
        declinedOffer.DeclineLine = "Не сейчас.";
        service.Offer(declinedOffer, 10.0);
        QuestResult result = service.Decline("declined-offer", 12.0);
        Assert.True(result.Success);
        Assert.Equal("declined", result.Code);
        Assert.Equal(QuestStatus.Declined, result.Entry!.Status);
        Assert.Equal("Не сейчас.", result.NpcReply);
        Assert.Equal("not-offer", service.Decline("declined-offer", 13.0).Code);
        Assert.Equal("not-found", service.Decline("absent", 13.0).Code);

        Assert.True(AcceptOffer(service, "side-lost-cargo", "off", 100.0).Success);
        double deadline = service.Log.Find("off")!.DeadlineSimTime;
        Assert.True(service.Advance("off", "find-container", 1, 110.0).Success);
        QuestResult deferred = service.Defer("off", 120.0);
        Assert.True(deferred.Success);
        Assert.Equal(QuestStatus.Deferred, deferred.Entry!.Status);
        Assert.Equal(QuestStatus.Deferred, service.Log.Find("off")!.Status);
        Assert.Equal(2, service.Log.Entries.Count);
        QuestResult resumed = service.Accept("off", 150.0);
        Assert.True(resumed.Success);
        Assert.Equal(QuestStatus.Active, resumed.Entry!.Status);
        Assert.Equal(deadline, resumed.Entry.DeadlineSimTime);
        Assert.Equal(1, resumed.Entry.FindProgress("find-container")!.Current);
    }

    [Fact]
    public void Advance_UpdatesProgress_AndMovesToReadyToReturn()
    {
        QuestService service = NewService();
        AcceptOffer(service, "side-lost-cargo", "off", 100.0);
        QuestResult part = service.Advance("off", "find-container", 1, 105.0);
        Assert.True(part.Success);
        Assert.Equal("objective-complete", part.Code);
        Assert.Equal(QuestStatus.Active, part.Entry!.Status);
        QuestResult done = service.Advance("off", "deliver-container", 1, 110.0);
        Assert.True(done.Success);
        Assert.Equal(QuestStatus.ReadyToReturn, done.Entry!.Status);
        Assert.True(done.Entry.AllRequiredComplete());

        QuestResult extra = service.Advance("off", "find-container", 1, 111.0);
        Assert.True(extra.Success);
        Assert.True(extra.Entry!.FindProgress("deliver-container")!.Completed);
        Assert.Equal(1, extra.Entry.FindProgress("find-container")!.Current);
    }

    [Fact]
    public void Advance_InvalidInputs_FailGracefully()
    {
        QuestService service = NewService();
        Assert.True(AcceptOffer(service, "side-lost-cargo", "off", 100.0).Success);
        Assert.Equal("not-found", service.Advance("missing", "find-container", 1, 101.0).Code);
        Assert.Equal("invalid-amount", service.Advance("off", "find-container", 0, 101.0).Code);
        Assert.Equal("invalid-amount", service.Advance("off", "find-container", -5, 101.0).Code);
        Assert.Equal("objective-not-found", service.Advance("off", "nope", 1, 101.0).Code);
        service.Offer(QuestTestKit.Offer("side-lost-cargo", "offered-only"), 12.0);
        Assert.Equal("not-active", service.Advance("offered-only", "find-container", 1, 101.0).Code);
    }

    [Fact]
    public void Advance_ByTargetIdAndAdvanceKind_Work()
    {
        QuestService service = NewService();
        AcceptOffer(service, "bounty-rust-pack", "bounty", 100.0);
        QuestResult first = service.AdvanceKind("bounty", QuestObjectiveKind.Investigate, 1, 101.0);
        Assert.True(first.Success);
        Assert.Equal("objective-complete", first.Code);
        QuestResult target = service.Advance("bounty", "", 2, 102.0, "rust-pack");
        Assert.True(target.Success);
        QuestResult final = service.AdvanceKind("bounty", QuestObjectiveKind.Bounty, 1, 103.0);
        Assert.True(final.Success);
        Assert.Equal(QuestStatus.ReadyToReturn, final.Entry!.Status);
        Assert.Equal("objective-not-found", service.AdvanceKind("bounty", QuestObjectiveKind.Bounty, 1, 104.0).Code);
    }

    [Fact]
    public void Complete_RequiresAllObjectivesAndActive()
    {
        QuestService service = NewService();
        Assert.True(AcceptOffer(service, "side-lost-cargo", "off", 100.0).Success);
        QuestResult early = service.Complete("off", 105.0);
        Assert.False(early.Success);
        Assert.Equal("objectives-incomplete", early.Code);
        CompleteAllRequired(service, service.Log.Find("off")!, 110.0);
        QuestResult done = service.Complete("off", 120.0);
        Assert.True(done.Success);
        Assert.Equal("completed", done.Code);
        Assert.Equal(QuestStatus.Completed, done.Entry!.Status);
        Assert.Equal(120.0, done.Entry.CompletedAtSimTime);
        Assert.NotNull(done.Reward);
        QuestDefinition def = QuestCatalog.Get("side-lost-cargo")!;
        Assert.Equal(def.Rewards.Credits, done.Reward!.Credits);
        Assert.Equal(def.Rewards.RelationDelta, done.Reward.RelationDelta);
        Assert.Equal(1, service.Log.TotalCompleted);
        Assert.Equal("not-active", service.Complete("off", 121.0).Code);
    }

    [Fact]
    public void Complete_UniqueCannotBeOfferedOrAcceptedAgain()
    {
        QuestService service = NewService();
        AcceptOffer(service, "side-lost-cargo", "off-1", 100.0);
        CompleteAllRequired(service, service.Log.Find("off-1")!, 110.0);
        Assert.True(service.Complete("off-1", 120.0).Success);

        QuestResult secondOffer = service.Offer(QuestTestKit.Offer("side-lost-cargo", "off-2"), 130.0);
        Assert.False(secondOffer.Success);
        Assert.Equal("already-completed", secondOffer.Code);
    }

    [Fact]
    public void Complete_ChoiceAppliesConsequenceAndBranch()
    {
        QuestService service = NewService();
        AcceptOffer(service, "story-pilgrim-road", "pilgrim", 100.0);
        CompleteAllRequired(service, service.Log.Find("pilgrim")!, 110.0);
        QuestResult result = service.Complete("pilgrim", 200.0, "keep");
        Assert.True(result.Success);

        QuestEntry entry = result.Entry!;
        Assert.Equal(QuestStatus.Completed, entry.Status);
        Assert.Equal("keep", entry.SelectedChoiceId);
        Assert.Equal("keep", entry.BranchId);
        Assert.Equal("story-dark-rift", result.NextQuestId);
        Assert.Contains("ark-kept", result.Reward!.Flags);
        Assert.Equal(850, result.Reward.Credits);
        Assert.Contains(result.Reward.Reputation, r => r.Faction == FactionId.GreatArchitectCult && r.Amount == -8);
        Assert.Contains(result.Reward.Reputation, r => r.Faction == FactionId.GreatArchitectCult && r.Amount == 6);
        Assert.False(string.IsNullOrEmpty(result.Reward.MediaHeadline));
        Assert.False(string.IsNullOrEmpty(result.Reward.DiaryEntry));
        Assert.Equal("Реликвия осталась у пилота.", entry.OutcomeSummary);
    }

    [Fact]
    public void Complete_InvalidChoice_FailsWithoutCompleting()
    {
        QuestService service = NewService();
        AcceptOffer(service, "story-pilgrim-road", "pilgrim", 100.0);
        CompleteAllRequired(service, service.Log.Find("pilgrim")!, 110.0);
        QuestResult bad = service.Complete("pilgrim", 200.0, "nonsense");
        Assert.False(bad.Success);
        Assert.Equal("invalid-choice", bad.Code);
        Assert.Equal(QuestStatus.ReadyToReturn, service.Log.Find("pilgrim")!.Status);
    }

    [Fact]
    public void Complete_ChoiceRequiredFlag_LocksUnavailableChoice()
    {
        QuestOffer offer = QuestTestKit.Offer("side-old-debt", "locked");
        offer.Definition.Choices = new List<QuestChoiceDefinition>
        {
            new()
            {
                Id = "secret",
                Label = "Секрет",
                RequiredFlag = "has-secret",
                Consequence = new QuestConsequence { Summary = "Секрет раскрыт." },
            },
        };
        offer.Definition.Normalize();
        QuestService service = NewService();
        service.Offer(offer, 10.0);
        service.Accept("locked", 11.0);
        CompleteAllRequired(service, service.Log.Find("locked")!, 20.0);
        QuestContext noFlag = QuestTestKit.Context();
        QuestResult locked = service.Complete("locked", 30.0, "secret", noFlag);
        Assert.False(locked.Success);
        Assert.Equal("choice-locked", locked.Code);
        QuestContext withFlag = QuestTestKit.Context();
        withFlag.Flags.Add("has-secret");
        QuestResult opened = service.Complete("locked", 31.0, "secret", withFlag);
        Assert.True(opened.Success);
    }

    [Fact]
    public void FailAndAbandon_ApplyPenaltiesAndRecordReasons()
    {
        QuestService service = NewService();
        AcceptOffer(service, "side-lost-cargo", "off", 100.0);
        QuestResult failed = service.Fail("off", 200.0, "Груз уничтожен");
        Assert.False(failed.Success);
        Assert.Equal("failed", failed.Code);
        Assert.Equal(QuestStatus.Failed, failed.Entry!.Status);
        Assert.Equal("Груз уничтожен", failed.Entry.FailureReason);
        Assert.Equal(-80, failed.Reward!.Credits);
        Assert.False(failed.Entry.Tracked);
        Assert.Equal(1, service.Log.TotalFailed);
        Assert.Equal("not-active", service.Fail("off", 201.0, "снова").Code);
        Assert.Equal("not-found", service.Fail("absent", 201.0, "нет").Code);

        service.Offer(QuestTestKit.Offer("side-lost-cargo", "offered"), 10.0);
        QuestResult declined = service.Abandon("offered", 11.0);
        Assert.True(declined.Success);
        Assert.Equal("declined", declined.Code);
        Assert.Equal(QuestStatus.Declined, declined.Entry!.Status);

        AcceptOffer(service, "side-lost-cargo", "active", 20.0);
        QuestResult abandoned = service.Abandon("active", 25.0);
        Assert.True(abandoned.Success);
        Assert.Equal("abandoned", abandoned.Code);
        Assert.Equal(QuestStatus.Abandoned, abandoned.Entry!.Status);
        Assert.True(abandoned.Reward!.RelationDelta < 0);
        Assert.Equal("not-active", service.Abandon("active", 26.0).Code);
        Assert.Equal("not-found", service.Abandon("nope", 26.0).Code);
    }

    [Fact]
    public void TrackAndFavorite_RespectLimitsAndActiveState()
    {
        QuestService service = NewService();
        for (int i = 0; i < QuestLimits.MaxTracked + 1; i++)
        {
            AcceptOffer(service, "side-lost-cargo", "t" + i, 10.0 + i);
        }

        for (int i = 0; i < QuestLimits.MaxTracked; i++)
        {
            QuestResult tracked = service.Track("t" + i);
            Assert.True(tracked.Success);
            Assert.True(tracked.Entry!.Tracked);
        }

        QuestResult over = service.Track("t" + QuestLimits.MaxTracked);
        Assert.False(over.Success);
        Assert.Equal("track-limit", over.Code);

        QuestResult untrack = service.Track("t0", false);
        Assert.True(untrack.Success);
        Assert.False(untrack.Entry!.Tracked);
        Assert.True(service.Track("t" + QuestLimits.MaxTracked, true).Success);

        QuestResult fav = service.Favorite("t0");
        Assert.True(fav.Success);
        Assert.True(fav.Entry!.Favorite);
        Assert.False(service.Favorite("t0").Entry!.Favorite);

        service.Offer(QuestTestKit.Offer("side-old-debt", "offered"), 50.0);
        Assert.Equal("not-active", service.Track("offered").Code);
        Assert.Equal("not-found", service.Track("missing").Code);
        Assert.Equal("not-found", service.Favorite("missing").Code);
    }

    [Fact]
    public void Tick_FailsExpiredQuestAndReturnsResult()
    {
        QuestService service = NewService();
        AcceptOffer(service, "side-lost-cargo", "off", 100.0);
        QuestEntry entry = service.Log.Find("off")!;
        double deadline = entry.DeadlineSimTime;
        Assert.Empty(service.Tick(deadline - 1.0));
        List<QuestResult> results = service.Tick(deadline + 1.0);
        Assert.Single(results);
        Assert.Equal("expired", results[0].Code);
        Assert.Equal(QuestStatus.Failed, entry.Status);
        Assert.Equal(-80, results[0].Reward!.Credits);
        Assert.Equal(1, service.Log.TotalFailed);
        Assert.Empty(service.Tick(deadline + 100.0));
    }

    [Fact]
    public void Tick_NonFailOnTimeout_MarksExpiredWithoutPenaltyFailureStatus()
    {
        QuestOffer offer = QuestTestKit.Offer("side-lost-cargo", "soft");
        offer.Definition.FailOnTimeout = false;
        QuestService service = NewService();
        service.Offer(offer, 10.0);
        service.Accept("soft", 10.0);
        QuestEntry entry = service.Log.Find("soft")!;
        List<QuestResult> results = service.Tick(entry.DeadlineSimTime + 1.0);
        Assert.Single(results);
        Assert.Equal("expired", results[0].Code);
        Assert.Equal(QuestStatus.Expired, entry.Status);
        Assert.Equal(-80, results[0].Reward!.Credits);
        Assert.Equal(1, service.Log.TotalFailed);
    }

    [Fact]
    public void Complete_Repeatable_CooldownBlocksOfferUntilElapsed()
    {
        QuestService service = NewService();
        AcceptOffer(service, "survey-rim-anomaly", "rep-1", 100.0);
        QuestEntry first = service.Log.Find("rep-1")!;
        service.Advance("rep-1", "scan-anomaly", 1, 105.0);
        QuestResult done = service.Complete("rep-1", 110.0);
        Assert.True(done.Success);
        double cooldown = first.RepeatAvailableAtSimTime;
        Assert.True(cooldown > 110.0);

        QuestResult again = service.Offer(QuestTestKit.Offer("survey-rim-anomaly", "rep-2"), 120.0);
        Assert.False(again.Success);
        Assert.Equal("cooldown", again.Code);

        QuestResult after = service.Offer(QuestTestKit.Offer("survey-rim-anomaly", "rep-3"), cooldown + 1.0);
        Assert.True(after.Success);
        Assert.True(service.Accept("rep-3", cooldown + 1.0).Success);
    }

    [Fact]
    public void ReturnToNpc_RequiresNpcAndCompletedObjectives_ReturnsThankReply()
    {
        QuestService service = NewService();
        QuestOffer offer = PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(slot: 1));
        Assert.True(service.Offer(offer, 100.0).Success);
        Assert.True(service.Accept(offer.OfferId, 100.0).Success);
        QuestEntry entry = service.Log.Find(offer.OfferId)!;

        QuestResult early = service.ReturnToNpc(offer.OfferId, 105.0);
        Assert.False(early.Success);
        Assert.Equal("objectives-incomplete", early.Code);

        CompleteAllRequired(service, entry, 110.0);
        Assert.Equal(QuestStatus.ReadyToReturn, entry.Status);
        QuestResult returned = service.ReturnToNpc(offer.OfferId, 200.0);
        Assert.True(returned.Success);
        Assert.Equal("returned", returned.Code);
        Assert.Equal(QuestStatus.Completed, entry.Status);
        Assert.Equal(offer.ThankLine, returned.NpcReply);
        Assert.True(returned.Reward!.RelationDelta > 0);
        Assert.False(string.IsNullOrEmpty(returned.Reward.GiftId));

        QuestOffer nonNpcOffer = QuestTestKit.Offer("side-lost-cargo", "nonpc");
        nonNpcOffer.IssuerNpcId = 0UL;
        nonNpcOffer.IssuerNpcName = string.Empty;
        nonNpcOffer.Definition.IssuerNpcId = 0UL;
        nonNpcOffer.Definition.IssuerNpcName = string.Empty;
        service.Offer(nonNpcOffer, 10.0);
        service.Accept("nonpc", 11.0);
        CompleteAllRequired(service, service.Log.Find("nonpc")!, 320.0);
        QuestResult noNpc = service.ReturnToNpc("nonpc", 330.0);
        Assert.False(noNpc.Success);
        Assert.Equal("no-npc", noNpc.Code);
    }

    [Fact]
    public void Waypoint_ReturnsCurrentObjectiveAndMarker_ForTrackedQuest()
    {
        QuestService service = NewService();
        AcceptOffer(service, "side-lost-cargo", "cargo", 100.0);
        QuestWaypoint? before = service.GetWaypoint("cargo");
        Assert.NotNull(before);
        Assert.Equal("find-container", before!.ObjectiveId);
        Assert.Equal("cargo-7", before.Marker.TargetId);
        Assert.False(before.Tracked);
        Assert.NotNull(before.Marker);
        Assert.False(string.IsNullOrEmpty(before.Marker.AnchorKey));

        Assert.True(service.Track("cargo", true).Success);
        List<QuestWaypoint> tracked = service.GetTrackedWaypoints();
        Assert.Single(tracked);
        Assert.Equal("cargo", tracked[0].InstanceId);
        Assert.True(tracked[0].Tracked);

        Assert.True(service.Advance("cargo", "find-container", 1, 110.0).Success);
        QuestWaypoint? after = service.GetWaypoint("cargo");
        Assert.Equal("deliver-container", after!.ObjectiveId);
        Assert.Null(service.GetWaypoint("missing"));
    }

    [Fact]
    public void Log_Query_FiltersByStatusKindTypeAndText()
    {
        QuestService service = NewService();
        AcceptOffer(service, "side-lost-cargo", "cargo", 100.0);
        service.Offer(QuestTestKit.Offer("survey-rim-anomaly", "survey"), 101.0);
        service.Offer(QuestTestKit.Offer("side-old-debt", "debt"), 102.0);
        Assert.Equal(3, service.Log.Query().Count);
        Assert.Equal(2, service.Log.Query(status: QuestStatus.Offered).Count);
        Assert.Single(service.Log.Query(kind: QuestKind.Activity));
        Assert.Equal(2, service.Log.Query(kind: QuestKind.Side).Count);
        Assert.Single(service.Log.Query(type: QuestType.Survey));
        Assert.Single(service.Log.Query(query: "груз"));
        Assert.Single(service.Log.Query(query: "ДОЛГ")); // регистронезависимый поиск по заголовку/описанию
        Assert.Empty(service.Log.Query(query: "нет-такого-текста"));
    }

    [Fact]
    public void Journal_Limits_PruneOldestClosedEntryAtMax()
    {
        QuestService service = NewService();
        for (int i = 0; i < QuestLimits.MaxEntries; i++)
        {
            QuestOffer offer = QuestTestKit.Offer("delivery-courier-loop", "entry-" + i);
            Assert.True(service.Offer(offer, 10.0 + i).Success, "offer " + i);
            Assert.True(service.Decline("entry-" + i, 11.0 + i).Success, "decline " + i);
        }

        Assert.Equal(QuestLimits.MaxEntries, service.Log.Entries.Count);
        Assert.True(service.Offer(QuestTestKit.Offer("delivery-courier-loop", "new-entry"), 5000.0).Success);
        Assert.Equal(QuestLimits.MaxEntries, service.Log.Entries.Count);
        Assert.Null(service.Log.Find("entry-0"));
        Assert.NotNull(service.Log.Find("new-entry"));
    }

    [Fact]
    public void Journal_FullOfOpenEntries_RejectsNewOffer()
    {
        QuestService service = NewService();
        // Все записи открытые: создаём MaxActive активных, затем остальные Offered (лимит записей больше).
        for (int i = 0; i < QuestLimits.MaxEntries; i++)
        {
            Assert.True(service.Offer(QuestTestKit.Offer("delivery-courier-loop", "open-" + i), 10.0).Success, "offer " + i);
        }

        QuestResult full = service.Offer(QuestTestKit.Offer("delivery-courier-loop", "overflow"), 999.0);
        Assert.False(full.Success);
        Assert.Equal("journal-full", full.Code);
    }
}
