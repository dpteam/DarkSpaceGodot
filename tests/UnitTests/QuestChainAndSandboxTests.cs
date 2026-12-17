using DarkSpace.Core.Factions;
using DarkSpace.Core.Quests;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сюжетных цепочек/ветвлений и интеграции с песочницей.</summary>
public sealed class QuestChainAndSandboxTests
{
    private static QuestService PrepareChapter(QuestService service, QuestGenerationRequest request, string chainId, double time, out QuestOffer offer)
    {
        QuestChainState state = service.Log.FindChain(chainId)!;
        QuestOffer? generated = QuestGenerator.GenerateStoryOffer(request, state, chainId);
        Assert.NotNull(generated);
        offer = generated!;
        Assert.True(service.Offer(offer, time).Success, "offer " + offer.OfferId);
        Assert.True(service.Accept(offer.OfferId, time).Success, "accept " + offer.OfferId);
        return service;
    }

    private static void FinishRequired(QuestService service, QuestEntry entry, double time)
    {
        for (int i = 0; i < entry.Definition.Objectives.Count; i++)
        {
            QuestObjectiveDefinition objective = entry.Definition.Objectives[i];
            if (objective.Optional || objective.Kind == QuestObjectiveKind.Choice)
            {
                continue;
            }

            QuestResult result = service.Advance(entry.InstanceId, objective.Id, objective.RequiredCount, time + i);
            Assert.True(result.Success, result.Code + ": " + result.Message);
        }
    }

    [Fact]
    public void StartChain_UnknownOrDuplicate_Fails()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        Assert.Equal("chain-not-found", service.StartChain("missing").Code);
        QuestResult started = service.StartChain("ark-echo");
        Assert.True(started.Success);
        Assert.Equal("chain-started", started.Code);
        Assert.Equal("story-echo-signal", started.NextQuestId);
        QuestChainState? state = service.Log.FindChain("ark-echo");
        Assert.NotNull(state);
        Assert.True(state!.Started);
        Assert.Single(state.CurrentChapterIds);
        Assert.Equal("ark-echo-1", state.CurrentChapterIds[0]);
        Assert.Equal("chain-started", service.StartChain("ark-echo").Code);
    }

    [Fact]
    public void StoryCampaign_LinearChapterAdvancesAndOpensNextQuest()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        QuestGenerationRequest request = QuestTestKit.Request();
        service.StartChain("ark-echo");
        PrepareChapter(service, request, "ark-echo", 100.0, out QuestOffer offer);
        Assert.Equal("story-echo-signal", offer.Definition.Id);
        QuestEntry entry = service.Log.Find(offer.OfferId)!;

        // Опциональная цель не блокирует сдачу; обязательная Investigate отсутствует в story-echo-signal,
        // но есть Scan и опциональная Investigate — пройдём обе для проверки прогресса.
        Assert.True(service.Advance(offer.OfferId, "scan-echo", 1, 110.0).Success);
        Assert.True(service.Advance(offer.OfferId, "investigate-log", 1, 111.0).Success);
        Assert.Equal(QuestStatus.ReadyToReturn, entry.Status);
        QuestResult done = service.Complete(offer.OfferId, 120.0);
        Assert.True(done.Success);
        Assert.Equal("story-pilgrim-road", done.NextQuestId);

        QuestChainState state = service.Log.FindChain("ark-echo")!;
        Assert.Contains("ark-echo-1", state.CompletedChapterIds);
        Assert.DoesNotContain("ark-echo-1", state.CurrentChapterIds);
        Assert.Contains("ark-echo-2", state.CurrentChapterIds);

        QuestOffer? next = QuestGenerator.GenerateStoryOffer(request, state, "ark-echo");
        Assert.NotNull(next);
        Assert.Equal("story-pilgrim-road", next!.Definition.Id);
    }

    [Fact]
    public void StoryCampaign_BranchChoicePersistsFlagsAndUnlocksChapter()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        QuestGenerationRequest request = QuestTestKit.Request();
        service.StartChain("ark-echo");
        PrepareChapter(service, request, "ark-echo", 100.0, out QuestOffer first);
        service.Advance(first.OfferId, "scan-echo", 1, 110.0);
        service.Complete(first.OfferId, 120.0);

        PrepareChapter(service, request, "ark-echo", 200.0, out QuestOffer second);
        Assert.Equal("story-pilgrim-road", second.Definition.Id);
        QuestEntry secondEntry = service.Log.Find(second.OfferId)!;
        FinishRequired(service, secondEntry, 210.0);
        QuestResult done = service.Complete(second.OfferId, 250.0, "help");
        Assert.True(done.Success);
        Assert.Contains("ark-helped", done.Reward!.Flags);
        Assert.Equal("story-dark-rift", done.NextQuestId);
        Assert.Contains("ark-echo-3", service.Log.FindChain("ark-echo")!.CurrentChapterIds);
        Assert.Contains(service.Log.FindChain("ark-echo")!.Flags, f => f == "ark-helped");
        Assert.Contains(service.Log.FindChain("ark-echo")!.Choices, c => c.ChoiceId == "help");
        Assert.Equal(15, done.Reward.RelationDelta);
        Assert.Equal(10, done.Reward.ReligionDelta);
    }

    [Fact]
    public void StoryCampaign_FullRunCompletesChainAndAppliesCompletionReward()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        QuestGenerationRequest request = QuestTestKit.Request();
        service.StartChain("ark-echo");

        PrepareChapter(service, request, "ark-echo", 100.0, out QuestOffer c1);
        service.Advance(c1.OfferId, "scan-echo", 1, 110.0);
        Assert.True(service.Complete(c1.OfferId, 120.0).Success);

        PrepareChapter(service, request, "ark-echo", 200.0, out QuestOffer c2);
        FinishRequired(service, service.Log.Find(c2.OfferId)!, 210.0);
        Assert.True(service.Complete(c2.OfferId, 220.0, "keep").Success);

        PrepareChapter(service, request, "ark-echo", 300.0, out QuestOffer c3);
        FinishRequired(service, service.Log.Find(c3.OfferId)!, 310.0);
        Assert.True(service.Complete(c3.OfferId, 320.0, "study").Success);

        PrepareChapter(service, request, "ark-echo", 400.0, out QuestOffer c4);
        Assert.Equal("story-beyond-rift", c4.Definition.Id);
        FinishRequired(service, service.Log.Find(c4.OfferId)!, 410.0);
        QuestResult finale = service.Complete(c4.OfferId, 420.0, "dawn");
        Assert.True(finale.Success);
        Assert.Contains("ark-dawn", finale.Reward!.Flags);
        Assert.Contains("story-ark-echo-dawn", new[] { finale.Reward.AchievementId });
        Assert.True(finale.Reward.Credits >= 1500 + 1200);
        Assert.False(string.IsNullOrEmpty(finale.Reward.Title));

        QuestChainState state = service.Log.FindChain("ark-echo")!;
        Assert.True(state.Completed);
        Assert.Empty(state.CurrentChapterIds);
        Assert.Equal(4, state.CompletedChapterIds.Count);
        Assert.Null(QuestGenerator.GenerateStoryOffer(request, state, "ark-echo"));
    }

    [Fact]
    public void ChooseChapterBranch_ExplicitSelectionAdvancesAndRecordsChoice()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        service.StartChain("ark-echo");
        Assert.Equal("chapter-not-current", service.ChooseChapterBranch("ark-echo", "ark-echo-2", "keep", 10.0).Code);

        // Доводим до главы 2.
        QuestGenerationRequest request = QuestTestKit.Request();
        PrepareChapter(service, request, "ark-echo", 100.0, out QuestOffer c1);
        service.Advance(c1.OfferId, "scan-echo", 1, 110.0);
        service.Complete(c1.OfferId, 120.0);

        Assert.Equal("chain-not-found", service.ChooseChapterBranch("nope", "ark-echo-2", "keep", 130.0).Code);
        Assert.Equal("chapter-not-found", service.ChooseChapterBranch("ark-echo", "nope", "keep", 130.0).Code);
        Assert.Equal("branch-not-found", service.ChooseChapterBranch("ark-echo", "ark-echo-2", "nope", 130.0).Code);
        QuestResult chosen = service.ChooseChapterBranch("ark-echo", "ark-echo-2", "keep", 140.0);
        Assert.True(chosen.Success);
        Assert.Equal("branch-selected", chosen.Code);
        Assert.Equal("keep", chosen.ChoiceId);
        Assert.Contains("ark-kept", chosen.Reward!.Flags);
        Assert.Equal(400, chosen.Reward.Credits);
        Assert.Contains("ark-echo-3", service.Log.FindChain("ark-echo")!.CurrentChapterIds);
        Assert.Contains(service.Log.FindChain("ark-echo")!.Choices, c => c.ChapterId == "ark-echo-2" && c.ChoiceId == "keep" && c.SimTime == 140.0);
        Assert.Equal("chapter-not-current", service.ChooseChapterBranch("ark-echo", "ark-echo-2", "keep", 141.0).Code);
    }

    [Fact]
    public void SideChain_CompletesAndGrantsCompletionReward()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        QuestGenerationRequest request = QuestTestKit.Request();
        service.StartChain("station-debts");
        PrepareChapter(service, request, "station-debts", 100.0, out QuestOffer first);
        QuestEntry e1 = service.Log.Find(first.OfferId)!;
        FinishRequired(service, e1, 110.0);
        QuestResult r1 = service.Complete(first.OfferId, 120.0);
        Assert.True(r1.Success);
        Assert.Equal("side-old-debt", r1.NextQuestId);

        PrepareChapter(service, request, "station-debts", 200.0, out QuestOffer second);
        Assert.Equal("side-old-debt", second.Definition.Id);
        FinishRequired(service, service.Log.Find(second.OfferId)!, 210.0);
        QuestResult r2 = service.Complete(second.OfferId, 220.0);
        Assert.True(r2.Success);
        Assert.Equal(300 + 250, r2.Reward!.Credits);
        Assert.Contains("Надёжный контрагент", new[] { r2.Reward.Title });
        Assert.True(service.Log.FindChain("station-debts")!.Completed);
    }

    [Fact]
    public void Sandbox_SuppressesRewardsAchievementsAndPenalties()
    {
        QuestService service = new(QuestTestKit.WorldSeed, QuestTestKit.Sandbox());
        Assert.True(service.IsSandboxIsolated);
        Assert.True(service.Log.SandboxIsolated);
        service.Offer(QuestTestKit.Offer("story-pilgrim-road", "sand"), 100.0);
        Assert.True(service.Accept("sand", 100.0).Success);
        QuestEntry entry = service.Log.Find("sand")!;
        service.Advance("sand", "collect-relic", 1, 110.0);
        service.Advance("sand", "deliver-relic", 1, 111.0);
        QuestResult done = service.Complete("sand", 120.0, "keep");
        Assert.True(done.Success);
        Assert.True(done.Reward!.SuppressedBySandbox);
        Assert.Equal(0, done.Reward.Credits);
        Assert.Empty(done.Reward.Items);
        Assert.Empty(done.Reward.Reputation);
        Assert.Equal(0, done.Reward.RelationDelta);
        Assert.Equal(0, done.Reward.ReligionDelta);
        Assert.Empty(done.Reward.AchievementId);
        Assert.Empty(done.Reward.Title);
        Assert.Empty(done.Reward.UnlockId);
        // Данные сессии/ветвления сохраняются.
        Assert.Contains("ark-kept", done.Reward.Flags);
        Assert.False(string.IsNullOrEmpty(done.Reward.MediaHeadline));
        Assert.Equal(QuestStatus.Completed, entry.Status);
        Assert.Equal(1, service.Log.TotalCompleted);

        service.Offer(QuestTestKit.Offer("side-lost-cargo", "fail-sand"), 200.0);
        service.Accept("fail-sand", 200.0);
        QuestResult failed = service.Fail("fail-sand", 250.0, "тест");
        Assert.True(failed.Reward!.SuppressedBySandbox);
        Assert.Equal(0, failed.Reward.Credits);
        Assert.Equal(0, failed.Reward.RelationDelta);
        Assert.Empty(failed.Reward.Reputation);
    }

    [Fact]
    public void Sandbox_StoryChainStillProgressesButCompletionRewardSuppressed()
    {
        QuestService service = new(QuestTestKit.WorldSeed, QuestTestKit.Sandbox());
        QuestGenerationRequest request = QuestTestKit.Request();
        service.StartChain("ark-echo");
        PrepareChapter(service, request, "ark-echo", 100.0, out QuestOffer c1);
        service.Advance(c1.OfferId, "scan-echo", 1, 110.0);
        Assert.True(service.Complete(c1.OfferId, 120.0).Success);
        Assert.Contains("ark-echo-2", service.Log.FindChain("ark-echo")!.CurrentChapterIds);

        PrepareChapter(service, request, "ark-echo", 200.0, out QuestOffer c2);
        FinishRequired(service, service.Log.Find(c2.OfferId)!, 210.0);
        QuestResult done = service.Complete(c2.OfferId, 220.0, "help");
        Assert.True(done.Success);
        Assert.True(done.Reward!.SuppressedBySandbox);
        Assert.Equal(0, done.Reward.Credits);
        Assert.Contains("ark-helped", done.Reward.Flags);
        Assert.Contains("ark-echo-3", service.Log.FindChain("ark-echo")!.CurrentChapterIds);
    }

    [Fact]
    public void Sandbox_NormalServiceStillAwardsRewards()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        Assert.False(service.IsSandboxIsolated);
        Assert.False(service.AnyMissionAllowed);
        QuestOffer offer = QuestTestKit.Offer("story-echo-signal", "normal");
        service.Offer(offer, 100.0);
        service.Accept("normal", 100.0);
        service.Advance("normal", "scan-echo", 1, 110.0);
        QuestResult done = service.Complete("normal", 120.0);
        Assert.True(done.Success);
        Assert.False(done.Reward!.SuppressedBySandbox);
        Assert.Equal(600, done.Reward.Credits);
    }

    [Fact]
    public void Tick_MultipleExpired_ReturnsDeterministicResultsInEntryOrder()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        Assert.True(service.Offer(QuestTestKit.Offer("side-lost-cargo", "a"), 10.0).Success);
        Assert.True(service.Offer(QuestTestKit.Offer("side-old-debt", "b"), 10.0).Success);
        Assert.True(service.Accept("a", 10.0).Success); // deadline 10+480
        Assert.True(service.Accept("b", 10.0).Success); // deadline 10+420
        List<QuestResult> results = service.Tick(1000.0);
        Assert.Equal(2, results.Count);
        Assert.Equal("a", results[0].Entry!.InstanceId);
        Assert.Equal("b", results[1].Entry!.InstanceId);
        Assert.All(results, r => Assert.Equal("expired", r.Code));
        Assert.Equal(2, service.Log.TotalFailed);
    }
}
