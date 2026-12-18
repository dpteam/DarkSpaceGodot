using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Input;
using DarkSpace.Core.Quests;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты интеграционного слоя заданий: адаптер диалога, журнал (открытие/закрытие),
/// принятие/отказ/отслеживание, возврат к NPC и применение наград в банк интентов.
/// </summary>
public sealed class QuestWiringTests
{
    private static QuestOffer BuildOffer(
        string offerId = "wire-offer",
        int credits = 120,
        int reputation = 25,
        int relation = 15,
        double deadlineSeconds = 0.0,
        int penaltyCredits = 0)
    {
        var definition = new QuestDefinition
        {
            Id = "wire-test-definition",
            Title = "Проверка связи",
            Summary = "Тестовое поручение для сквозной проводки.",
            Type = QuestType.PersonalNpc,
            Kind = QuestKind.Personal,
            ReturnToNpc = true,
            DeadlineSeconds = deadlineSeconds,
            FailOnTimeout = true,
            Objectives = new List<QuestObjectiveDefinition>
            {
                new()
                {
                    Id = "wire-objective",
                    Kind = QuestObjectiveKind.Visit,
                    Description = "Навестить заказчика",
                    TargetId = "wire-site",
                    RequiredCount = 1,
                },
            },
            Rewards = new QuestReward
            {
                Credits = credits,
                RelationDelta = relation,
                Reputation = new List<QuestReputationDelta>
                {
                    new() { Faction = FactionId.FreeTradersGuild, Amount = reputation },
                },
            },
            Penalty = new QuestPenalty { Credits = penaltyCredits },
        };
        var offer = new QuestOffer
        {
            OfferId = offerId,
            IssuerNpcId = 0x3003UL,
            IssuerNpcName = "Тея",
            LocationName = "Станция Тихий Док",
            RequestLine = "Помоги с одним делом.",
            AcceptLine = "Спасибо, жду отчёта.",
            DeclineLine = "Как хочешь.",
            ReturnLine = "Ты вернулся.",
            ThankLine = "Держи, что обещала.",
            Definition = definition,
        };
        offer.Normalize();
        return offer;
    }

    [Fact]
    public void Adapter_OffersAcceptsAndDeclines_ThroughService()
    {
        var service = new QuestService(QuestTestKit.WorldSeed);
        var adapter = new QuestDialogAdapter(service);
        QuestOffer first = BuildOffer("adapter-1");
        QuestOffer second = BuildOffer("adapter-2");

        QuestResult offered = adapter.Offer(first, 100.0);
        Assert.True(offered.Success, offered.Code);
        Assert.Single(service.Log.Entries);

        QuestResult again = adapter.Offer(first, 101.0);
        Assert.True(again.Success);
        Assert.Equal("already-offered", again.Code);

        QuestResult accepted = adapter.Accept(first, 102.0);
        Assert.True(accepted.Success, accepted.Code);
        Assert.Equal("accepted", accepted.Code);
        Assert.Equal(QuestStatus.Active, accepted.Entry!.Status);

        QuestResult declined = adapter.Decline(second, 103.0);
        Assert.True(declined.Success, declined.Code);
        Assert.Equal("declined", declined.Code);
        Assert.Equal(QuestStatus.Declined, declined.Entry!.Status);
        Assert.Equal(2, service.Log.Entries.Count);
    }

    [Fact]
    public void Journal_OpenClose_IsIdempotentAndRaisesEvents()
    {
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed);
        int opened = 0;
        int closed = 0;
        runtime.JournalOpened += () => opened++;
        runtime.JournalClosed += () => closed++;

        Assert.False(runtime.IsJournalOpen);
        runtime.OpenJournal("Проверка");
        Assert.True(runtime.IsJournalOpen);
        Assert.Equal("Проверка", runtime.LastNotice);
        runtime.OpenJournal();
        Assert.Equal(1, opened);

        Assert.False(runtime.ToggleJournal());
        Assert.False(runtime.IsJournalOpen);
        Assert.Equal(1, closed);
        runtime.CloseJournal();
        Assert.Equal(1, closed);
    }

    [Fact]
    public void AcceptOffer_ThroughRuntime_AddsEntryAndPublishesResult()
    {
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed);
        runtime.AdvanceTime(100.0);
        var results = new List<QuestResult>();
        runtime.ResultApplied += results.Add;
        QuestOffer offer = BuildOffer();

        QuestResult offered = runtime.Offer(offer);
        Assert.True(offered.Success, offered.Code);
        Assert.NotNull(runtime.PendingOffer);
        Assert.Single(runtime.Log.Entries);

        QuestResult accepted = runtime.AcceptOffer(offer);
        Assert.True(accepted.Success, accepted.Code);
        Assert.Equal("accepted", accepted.Code);
        Assert.Equal(QuestStatus.Active, runtime.Log.Entries[0].Status);
        Assert.Null(runtime.PendingOffer);
        Assert.Equal(2, results.Count);
        Assert.Contains("Проверка связи", runtime.LastNotice);
    }

    [Fact]
    public void DeclineOffer_ThroughRuntime_MarksDeclinedAndClearsPending()
    {
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed);
        runtime.AdvanceTime(50.0);
        QuestOffer offer = BuildOffer("decline-1");
        Assert.True(runtime.Offer(offer).Success);

        QuestResult declined = runtime.DeclineOffer(offer);
        Assert.True(declined.Success, declined.Code);
        Assert.Equal("declined", declined.Code);
        Assert.Equal(QuestStatus.Declined, runtime.Log.Entries[0].Status);
        Assert.Null(runtime.PendingOffer);
    }

    [Fact]
    public void Track_ThroughRuntime_TogglesFlags()
    {
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed);
        runtime.AdvanceTime(10.0);
        QuestOffer offer = BuildOffer("track-1");
        Assert.True(runtime.AcceptOffer(offer).Success);
        QuestEntry entry = runtime.Log.Entries[0];
        Assert.False(entry.Tracked);

        Assert.True(runtime.Track(entry.InstanceId).Success);
        Assert.True(entry.Tracked);
        Assert.NotNull(runtime.TrackedWaypoint());

        Assert.True(runtime.Track(entry.InstanceId, false).Success);
        Assert.False(entry.Tracked);
        Assert.Null(runtime.TrackedWaypoint());
    }

    [Fact]
    public void ReturnToNpc_AppliesCreditsReputationAndRelationToBank()
    {
        var bank = new QuestRewardBank();
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed, sandbox: null, rewardSink: bank);
        runtime.AdvanceTime(100.0);
        QuestOffer offer = BuildOffer(credits: 250, reputation: 30, relation: 12);
        Assert.True(runtime.AcceptOffer(offer).Success);
        string instanceId = runtime.Log.Entries[0].InstanceId;

        QuestResult advanced = runtime.AdvanceKind(instanceId, QuestObjectiveKind.Visit, 1, "wire-site");
        Assert.True(advanced.Success, advanced.Code);
        Assert.Equal(QuestStatus.ReadyToReturn, runtime.Log.Entries[0].Status);

        QuestResult returned = runtime.ReturnToNpc(instanceId);
        Assert.True(returned.Success, returned.Code);
        Assert.Equal("returned", returned.Code);
        Assert.Equal(QuestStatus.Completed, runtime.Log.Entries[0].Status);
        Assert.Equal(250, bank.Credits);
        Assert.Equal(12, bank.RelationDelta);
        Assert.Single(bank.Reputation);
        Assert.Equal(30, bank.Reputation[0].Amount);
        Assert.Equal(250, bank.TakeCredits());
        Assert.Equal(0, bank.Credits);
    }

    [Fact]
    public void AdvanceTime_ExpiresQuest_AndBanksPenalty()
    {
        var bank = new QuestRewardBank();
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed, sandbox: null, rewardSink: bank);
        runtime.AdvanceTime(100.0);
        QuestOffer offer = BuildOffer("expire-1", credits: 0, reputation: 0, relation: 0, deadlineSeconds: 10.0, penaltyCredits: 40);
        Assert.True(runtime.AcceptOffer(offer).Success);
        Assert.Equal(110.0, runtime.Log.Entries[0].DeadlineSimTime);

        List<QuestResult> expired = runtime.AdvanceTime(130.0);
        Assert.Single(expired);
        Assert.Equal("expired", expired[0].Code);
        Assert.Equal(QuestStatus.Failed, runtime.Log.Entries[0].Status);
        Assert.Equal(-40, bank.Credits);
        Assert.Equal(-40, bank.TakeCredits());
    }

    [Fact]
    public void RewardBank_MergesItemsAndUniques()
    {
        var bank = new QuestRewardBank();
        var first = new QuestRewardApplication
        {
            Credits = 10,
            Items = new List<QuestItemStack> { new() { ItemId = "wire-part", Quantity = 2 } },
            Flags = new List<string> { "wire-flag" },
            UnlockId = "wire-unlock",
            MediaHeadline = "Заголовок",
            DiaryEntry = "Запись",
        };
        var second = new QuestRewardApplication
        {
            Credits = 5,
            Items = new List<QuestItemStack> { new() { ItemId = "wire-part", Quantity = 3 } },
            Flags = new List<string> { "wire-flag" },
            WantedDelta = 1,
        };

        bank.Apply(first);
        bank.Apply(second);
        Assert.Equal(15, bank.Credits);
        Assert.Single(bank.Items);
        Assert.Equal(5, bank.Items[0].Quantity);
        Assert.Single(bank.Flags);
        Assert.Single(bank.Unlocks);
        Assert.Single(bank.Headlines);
        Assert.Single(bank.DiaryEntries);
        Assert.Equal(1, bank.WantedDelta);
        Assert.Contains("+15 кр", bank.BuildSummary());

        bank.Clear();
        Assert.True(bank.IsEmpty);
        Assert.Equal(string.Empty, bank.BuildSummary());
    }

    [Fact]
    public void DemoDialogOffer_FlowsThroughRuntime()
    {
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed);
        runtime.AdvanceTime(200.0);
        QuestOffer offer = QuestDialogAdapter.CreateDemoOffer(QuestTestKit.WorldSeed, 200.0);
        Assert.True(runtime.Offer(offer).Success);
        QuestResult accepted = runtime.AcceptOffer(offer);
        Assert.True(accepted.Success, accepted.Code);
        Assert.Single(runtime.Log.Entries);
        Assert.Equal(QuestStatus.Active, runtime.Log.Entries[0].Status);
    }

    [Fact]
    public void QuestJournalAction_IsBoundAndAllowedInFlightAndStation()
    {
        Assert.Equal("quest_journal", InputAction.QuestJournal.ToActionName());
        Assert.Contains(
            BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.QuestJournal),
            binding => binding.Code == (int)KeyId.F3);
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.QuestJournal));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.QuestJournal));
        Assert.Equal("[F3]", PromptFormatter.Prompt(InputAction.QuestJournal, InputDeviceKind.KeyboardMouse));
        Assert.Equal("журнал заданий", PromptFormatter.ActionName(InputAction.QuestJournal));
    }

    [Fact]
    public void BuildJournalSummary_CountsActiveTrackedOffered()
    {
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed);
        runtime.AdvanceTime(5.0);
        Assert.True(runtime.Offer(BuildOffer("summary-offer")).Success);
        Assert.True(runtime.AcceptOffer(BuildOffer("summary-offer")).Success);
        QuestEntry entry = runtime.Log.Entries[0];
        Assert.True(runtime.Track(entry.InstanceId, true).Success);

        string summary = runtime.BuildJournalSummary();
        Assert.Contains("АКТИВНЫХ 1", summary);
        Assert.Contains("ОТСЛЕЖИВАЕТСЯ 1", summary);
    }
}