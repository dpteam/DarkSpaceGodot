using DarkSpace.Core.Quests;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессионные тесты граничных случаев заданий: переполнение прогресса цели, штрафы мягкой
/// просрочки, форматирование огромных сроков и повторная награда за цепочку.
/// </summary>
public sealed class QuestRobustnessTests
{
    private static QuestOffer CustomOffer(string offerId, QuestDefinition definition)
        => new() { OfferId = offerId, Definition = definition };

    private static QuestDefinition CollectDefinition(string id, int required)
        => new()
        {
            Id = id,
            Title = "Проба: собрать образцы",
            Objectives =
            {
                new QuestObjectiveDefinition
                {
                    Id = "collect",
                    Kind = QuestObjectiveKind.Collect,
                    Description = "Собрать образцы",
                    TargetId = "sample",
                    RequiredCount = required,
                },
            },
            Rewards = new QuestReward { Credits = 100 },
        };

    [Fact]
    public void Advance_HugeAmount_CompletesObjectiveInsteadOfRegressingProgress()
    {
        var service = new QuestService(QuestTestKit.WorldSeed);
        Assert.True(service.Offer(CustomOffer("big-advance", CollectDefinition("probe-big-advance", 5)), 10.0).Success);
        Assert.True(service.Accept("big-advance", 10.0).Success);

        Assert.True(service.Advance("big-advance", "collect", 2, 11.0).Success);
        QuestObjectiveProgress progress = service.Log.Find("big-advance")!.FindProgress("collect")!;
        Assert.Equal(2, progress.Current);

        QuestResult huge = service.Advance("big-advance", "collect", int.MaxValue, 12.0);
        Assert.True(huge.Success, huge.Code + ": " + huge.Message);

        progress = service.Log.Find("big-advance")!.FindProgress("collect")!;
        Assert.Equal(5, progress.Current);
        Assert.True(progress.Completed);
        Assert.Equal(QuestStatus.ReadyToReturn, service.Log.Find("big-advance")!.Status);
    }

    [Fact]
    public void Tick_SoftExpiry_AppliesAllPenaltyFields()
    {
        var service = new QuestService(QuestTestKit.WorldSeed);
        QuestDefinition definition = CollectDefinition("probe-soft-expiry", 1);
        definition.DeadlineSeconds = 60.0;
        definition.FailOnTimeout = false;
        definition.Penalty = new QuestPenalty
        {
            Credits = 50,
            WantedDelta = 4,
            RelationDelta = -3,
            Reputation = { new QuestReputationDelta { Amount = -5 } },
        };

        Assert.True(service.Offer(CustomOffer("soft-expiry", definition), 100.0).Success);
        Assert.True(service.Accept("soft-expiry", 100.0).Success);

        QuestResult expired = Assert.Single(service.Tick(500.0));
        Assert.Equal("expired", expired.Code);
        Assert.Equal(QuestStatus.Expired, service.Log.Find("soft-expiry")!.Status);

        QuestRewardApplication reward = Assert.IsType<QuestRewardApplication>(expired.Reward);
        Assert.Equal(-50, reward.Credits);
        Assert.Equal(-3, reward.RelationDelta);
        Assert.Equal(4, reward.WantedDelta);
        Assert.Single(reward.Reputation);
    }

    [Fact]
    public void Tick_FailOnTimeoutAndSoftExpiry_ApplySamePenaltyFields()
    {
        int failedWanted;
        int expiredWanted;

        var failed = new QuestService(QuestTestKit.WorldSeed);
        QuestDefinition failDefinition = CollectDefinition("probe-hard-expiry", 1);
        failDefinition.DeadlineSeconds = 60.0;
        failDefinition.FailOnTimeout = true;
        failDefinition.Penalty = new QuestPenalty { Credits = 50, WantedDelta = 4 };
        Assert.True(failed.Offer(CustomOffer("hard-expiry", failDefinition), 100.0).Success);
        Assert.True(failed.Accept("hard-expiry", 100.0).Success);
        failedWanted = failed.Tick(500.0)[0].Reward!.WantedDelta;

        var soft = new QuestService(QuestTestKit.WorldSeed);
        QuestDefinition softDefinition = CollectDefinition("probe-hard-expiry", 1);
        softDefinition.DeadlineSeconds = 60.0;
        softDefinition.FailOnTimeout = false;
        softDefinition.Penalty = new QuestPenalty { Credits = 50, WantedDelta = 4 };
        Assert.True(soft.Offer(CustomOffer("soft-expiry-2", softDefinition), 100.0).Success);
        Assert.True(soft.Accept("soft-expiry-2", 100.0).Success);
        expiredWanted = soft.Tick(500.0)[0].Reward!.WantedDelta;

        Assert.Equal(failedWanted, expiredWanted);
    }

    [Fact]
    public void Format_HugeSeconds_KeepsHoursInsteadOfCollapsingToZero()
    {
        Assert.Equal("2777777:46:40", QuestDeadline.Format(10_000_000_000.0));
        // FormatSpan округляет минуты вверх, поэтому 10 000 000 000 с ≈ 2 777 777 ч 47 мин.
        Assert.Equal("2777777 ч 47 мин", QuestDeadline.FormatSpan(10_000_000_000.0));
    }

    [Fact]
    public void Complete_ReplayedFinalChapter_DoesNotGrantChainCompletionRewardTwice()
    {
        var service = new QuestService(QuestTestKit.WorldSeed);
        Assert.True(service.StartChain("ark-echo").Success);

        RunChapter(service, "story-echo-signal", "story-1", 100.0, choiceId: null);
        RunChapter(service, "story-pilgrim-road", "story-2", 200.0, "help");
        RunChapter(service, "story-dark-rift", "story-3", 300.0, "seal");

        QuestDefinition finalDefinition = QuestCatalog.Get("story-beyond-rift")!;
        QuestChainDefinition chainDefinition = QuestChainCatalog.Get("ark-echo")!;
        int questCredits = finalDefinition.Rewards.Credits;
        int chainCredits = chainDefinition.CompletionReward.Credits;
        Assert.True(chainCredits > 0);

        // Финальная глава закрывает цепочку: награда задания + единая награда цепочки.
        Assert.Equal(questCredits + chainCredits, RunChapter(service, "story-beyond-rift", "story-4", 400.0, "dawn").Credits);
        QuestChainState chain = service.Log.FindChain("ark-echo")!;
        Assert.True(chain.Completed);

        // Долгая сессия: журнал переполняется и вытесняет старые закрытые записи,
        // поэтому «уникальное» финальное задание снова попадает в выдачу.
        int guard = 0;
        while (service.Log.Find("story-4") is not null && guard < 400)
        {
            string dummyId = "flush-" + guard;
            service.Offer(CustomOffer(dummyId, CollectDefinition("probe-flush", 1)), 500.0 + guard);
            service.Decline(dummyId, 500.0 + guard);
            guard++;
        }

        Assert.Null(service.Log.Find("story-4"));

        // Повторное прохождение не должно начислять награду за цепочку второй раз.
        Assert.Equal(questCredits, RunChapter(service, "story-beyond-rift", "story-5", 600.0, "dawn").Credits);
    }

    /// <summary>Проходит одну главу цепочки и возвращает применённые данные награды.</summary>
    private static QuestRewardApplication RunChapter(QuestService service, string definitionId, string offerId, double time, string? choiceId)
    {
        QuestOffer offer = QuestTestKit.Offer(definitionId, offerId);
        QuestResult offered = service.Offer(offer, time);
        Assert.True(offered.Success, offered.Code + ": " + offered.Message);
        Assert.True(service.Accept(offerId, time).Success);

        QuestEntry entry = service.Log.Find(offerId)!;
        for (int i = 0; i < entry.Definition.Objectives.Count; i++)
        {
            QuestObjectiveDefinition objective = entry.Definition.Objectives[i];
            if (objective.Optional || objective.Kind == QuestObjectiveKind.Choice)
            {
                continue;
            }

            Assert.True(service.Advance(offerId, objective.Id, objective.RequiredCount, time + 1.0).Success);
        }

        QuestResult completed = service.Complete(offerId, time + 2.0, choiceId);
        Assert.True(completed.Success, completed.Code + ": " + completed.Message);
        return completed.Reward!;
    }
}