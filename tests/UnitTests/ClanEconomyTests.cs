using System;
using DarkSpace.Core.Clans;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты казны, журнала, общих целей, улучшений, склада, резервов и баз клана.</summary>
public sealed class ClanEconomyTests
{
    [Fact]
    public void Treasury_DepositsWithdrawalsExpensesAndJournal()
    {
        ClanSystem system = new(101UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "TREA", "Казна", ClanJoinPolicy.Open, 1000);
        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 1001, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 3, "Мастер", 1002, ClanRole.Master);
        ClanTestKit.AddMember(system, clan.Id, 4, "Боец", 1003, ClanRole.Fighter);

        ClanResult deposit = system.DepositCredits(4, clan.Id, 1000, 1100, "  взнос  ");
        Assert.True(deposit.Success, deposit.Message);
        Assert.Equal(1000L, clan.Treasury.Credits);
        Assert.Equal(1000L, clan.FindMember(4)!.ContributedCredits);
        Assert.Equal(10L, clan.FindMember(4)!.ContributionPoints);
        Assert.Equal(10L, clan.Points);
        ClanTreasuryEntry first = Assert.Single(clan.Treasury.Journal);
        Assert.Equal(1L, first.EntryId);
        Assert.Equal(1100L, first.Tick);
        Assert.Equal(4, first.ActorPlayerId);
        Assert.Equal(ClanTransactionKind.DepositCredits, first.Kind);
        Assert.Equal(1000L, first.CreditsDelta);
        Assert.Equal(-1, first.ItemId);
        Assert.Equal(0L, first.ResourceDelta);
        Assert.Equal("взнос", first.Note);

        Assert.True(system.DepositResource(4, clan.Id, 28, 30, 1101, "руда").Success);
        Assert.Equal(30L, clan.Treasury.GetResourceAmount(28));
        Assert.Equal(30L, clan.FindMember(4)!.ContributedItems);
        Assert.Equal(40L, clan.FindMember(4)!.ContributionPoints);
        Assert.Equal(40L, clan.Points);
        ClanTreasuryEntry resourceEntry = clan.Treasury.Journal[1];
        Assert.Equal(ClanTransactionKind.DepositResource, resourceEntry.Kind);
        Assert.Equal(0L, resourceEntry.CreditsDelta);
        Assert.Equal(28, resourceEntry.ItemId);
        Assert.Equal(30L, resourceEntry.ResourceDelta);

        Assert.Equal(ClanErrorCode.InvalidAmount, system.DepositCredits(4, clan.Id, 0, 1102).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.DepositCredits(4, clan.Id, -5, 1102).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.DepositCredits(4, clan.Id, ClanRules.MaxTreasuryCredits + 1, 1102).Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.DepositCredits(4, clan.Id, 10, 1102, new string('n', 161)).Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.DepositResource(4, clan.Id, -1, 1, 1102).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.DepositResource(4, clan.Id, 28, 0, 1102).Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.WithdrawCredits(2, clan.Id, 1, 1102, new string('n', 161)).Code);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.WithdrawCredits(4, clan.Id, 100, 1110).Code);
        Assert.Equal(ClanErrorCode.PermissionDenied, system.WithdrawCredits(3, clan.Id, 100, 1110).Code);
        ClanResult withdraw = system.WithdrawCredits(2, clan.Id, 400, 1110, "закупка");
        Assert.True(withdraw.Success, withdraw.Message);
        Assert.Equal(600L, clan.Treasury.Credits);
        ClanTreasuryEntry withdrawEntry = clan.Treasury.Journal[^1];
        Assert.Equal(ClanTransactionKind.WithdrawCredits, withdrawEntry.Kind);
        Assert.Equal(-400L, withdrawEntry.CreditsDelta);
        Assert.Equal("закупка", withdrawEntry.Note);

        Assert.Equal(ClanErrorCode.InsufficientTreasury, system.WithdrawCredits(2, clan.Id, 1000, 1111).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.WithdrawCredits(2, clan.Id, 0, 1111).Code);

        ClanResult expense = system.SpendCredits(2, clan.Id, 100, 1112, "штраф");
        Assert.True(expense.Success, expense.Message);
        Assert.Equal(500L, clan.Treasury.Credits);
        Assert.Equal(ClanTransactionKind.Expense, clan.Treasury.Journal[^1].Kind);
        Assert.Equal(-100L, clan.Treasury.Journal[^1].CreditsDelta);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.WithdrawResource(3, clan.Id, 28, 5, 1120).Code);
        ClanResult withdrawResource = system.WithdrawResource(2, clan.Id, 28, 10, 1120, "в ремонт");
        Assert.True(withdrawResource.Success, withdrawResource.Message);
        Assert.Equal(20L, clan.Treasury.GetResourceAmount(28));
        Assert.Equal(ClanTransactionKind.WithdrawResource, clan.Treasury.Journal[^1].Kind);
        Assert.Equal(-10L, clan.Treasury.Journal[^1].ResourceDelta);
        Assert.Equal(ClanErrorCode.InsufficientResources, system.WithdrawResource(2, clan.Id, 28, 999, 1121).Code);
        Assert.Equal(ClanErrorCode.InsufficientResources, system.WithdrawResource(2, clan.Id, 999, 1, 1121).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.WithdrawResource(2, clan.Id, 28, 0, 1121).Code);
    }

    [Fact]
    public void Treasury_EnforcesLimitsAndJournalCap()
    {
        ClanSystem system = new(102UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "LIMT", "Лимит казны", ClanJoinPolicy.Open, 100);
        Assert.True(system.DepositCredits(1, clan.Id, ClanRules.MaxTreasuryCredits, 101).Success);
        Assert.Equal(ClanRules.MaxTreasuryCredits, clan.Treasury.Credits);
        Assert.Equal(ClanErrorCode.TreasuryLimitExceeded, system.DepositCredits(1, clan.Id, 1, 102).Code);

        Assert.True(system.DepositResource(1, clan.Id, 27, ClanRules.MaxResourceAmount, 103).Success);
        Assert.Equal(ClanRules.MaxResourceAmount, clan.Treasury.GetResourceAmount(27));
        Assert.Equal(ClanErrorCode.TreasuryResourceLimitExceeded, system.DepositResource(1, clan.Id, 27, 1, 104).Code);

        ClanSystem capSystem = new(103UL);
        ClanState capClan = ClanTestKit.CreateClan(capSystem, 1, "JRNL", "Журнал", ClanJoinPolicy.Open, 100);
        for (int i = 0; i < 205; i++)
        {
            Assert.True(capSystem.DepositCredits(1, capClan.Id, 1, 100 + i).Success);
        }

        Assert.Equal(ClanRules.MaxTreasuryJournalEntries, capClan.Treasury.Journal.Count);
        Assert.Equal(6L, capClan.Treasury.Journal[0].EntryId);
        Assert.Equal(205L, capClan.Treasury.Journal[^1].EntryId);
        Assert.Equal(206L, capClan.Treasury.NextEntryId);
        Assert.Equal(205L, capClan.Treasury.Credits);
        Assert.Equal(0L, capClan.Points);
    }

    [Fact]
    public void Goals_CreditsResourceAndDiscovery_CompleteAndReward()
    {
        ClanSystem system = new(201UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "GOAL", "Цели", ClanJoinPolicy.Open, 1000);
        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 1001, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 3, "Мастер", 1002, ClanRole.Master);
        ClanTestKit.AddMember(system, clan.Id, 4, "Боец", 1003, ClanRole.Fighter);
        ClanTestKit.AddMember(system, clan.Id, 5, "Послушник", 1004, ClanRole.Novice);

        Assert.True(system.DepositCredits(1, clan.Id, 5000, 1100).Success);
        Assert.True(system.DepositToStorage(4, clan.Id, 28, 50, 0.5, 1101).Success);
        Assert.True(system.RegisterBase(3, clan.Id, "Главный док", ClanBaseKind.Station, "station-1", "Одиалют", 4, 10.0, 1102).Success);
        Assert.True(system.ReserveFromStorage(3, clan.Id, 28, 15, "base-1", "ремонт", 1103).Success);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.CreateGoal(4, clan.Id, "Ремонт дока", null, ClanGoalKind.Credits, 1000, -1, 200, 100, 1110).Code);
        Assert.Equal(ClanErrorCode.InvalidGoal, system.CreateGoal(3, clan.Id, "A", null, ClanGoalKind.Credits, 1000, -1, 0, 0, 1110).Code);
        Assert.Equal(ClanErrorCode.InvalidGoal, system.CreateGoal(3, clan.Id, "Цель", null, ClanGoalKind.Credits, 0, -1, 0, 0, 1110).Code);
        Assert.Equal(ClanErrorCode.InvalidGoal, system.CreateGoal(3, clan.Id, "Цель", null, ClanGoalKind.Resource, 10, -1, 0, 0, 1110).Code);
        Assert.Equal(ClanErrorCode.InvalidGoal, system.CreateGoal(3, clan.Id, "Цель", null, ClanGoalKind.Credits, 10, -1, -1, 0, 1110).Code);
        Assert.Equal(ClanErrorCode.InvalidGoal, system.CreateGoal(3, clan.Id, "Цель", null, (ClanGoalKind)99, 10, -1, 0, 0, 1110).Code);

        ClanResult<ClanGoal> creditsGoal = system.CreateGoal(
            3,
            clan.Id,
            "  Ремонт дока  ",
            "  Собрать на новый шлюз  ",
            ClanGoalKind.Credits,
            1000,
            77,
            200,
            100,
            1110);
        Assert.True(creditsGoal.Success, creditsGoal.Message);
        ClanGoal goal = creditsGoal.Value!;
        Assert.Equal(1L, goal.Id);
        Assert.Equal("Ремонт дока", goal.Title);
        Assert.Equal("Собрать на новый шлюз", goal.Description);
        Assert.Equal(-1, goal.ItemId);
        Assert.Equal(1000L, goal.TargetAmount);
        Assert.Equal(1000L, goal.RemainingAmount);
        Assert.False(goal.IsCompleted);
        Assert.Equal(1110L, goal.CreatedAtTick);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.ContributeToGoal(4, clan.Id, goal.Id, 100, 1120).Code);
        Assert.Equal(ClanErrorCode.GoalAmountExceedsRemaining, system.ContributeToGoal(2, clan.Id, goal.Id, 1001, 1120).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.ContributeToGoal(2, clan.Id, goal.Id, 0, 1120).Code);
        ClanResult<ClanGoal> part = system.ContributeToGoal(2, clan.Id, goal.Id, 400, 1120, "взнос");
        Assert.True(part.Success, part.Message);
        Assert.Equal(400L, goal.CurrentAmount);
        Assert.Equal(600L, goal.RemainingAmount);
        Assert.Equal(4600L, clan.Treasury.Credits);
        Assert.Equal(ClanTransactionKind.GoalContribution, clan.Treasury.Journal[^1].Kind);
        Assert.Equal(-400L, clan.Treasury.Journal[^1].CreditsDelta);

        Assert.Equal(ClanErrorCode.GoalAmountExceedsRemaining, system.ContributeToGoal(2, clan.Id, goal.Id, 700, 1121).Code);
        ClanResult<ClanGoal> done = system.ContributeToGoal(2, clan.Id, goal.Id, 600, 1122);
        Assert.True(done.Success, done.Message);
        Assert.True(goal.IsCompleted);
        Assert.Equal(1000L, goal.CurrentAmount);
        Assert.Equal(0L, goal.RemainingAmount);
        Assert.Equal(1122L, goal.CompletedAtTick);
        Assert.Equal(4200L, clan.Treasury.Credits);
        Assert.Equal(1, clan.GoalsCompleted);
        Assert.Equal(150L, clan.Points);
        Assert.Equal(ClanTransactionKind.GoalReward, clan.Treasury.Journal[^1].Kind);
        Assert.Equal(200L, clan.Treasury.Journal[^1].CreditsDelta);
        Assert.Equal(ClanErrorCode.GoalAlreadyCompleted, system.ContributeToGoal(2, clan.Id, goal.Id, 1, 1123).Code);

        ClanResult<ClanGoal> resourceGoalResult = system.CreateGoal(
            3,
            clan.Id,
            "Запас руды",
            null,
            ClanGoalKind.Resource,
            30,
            28,
            0,
            50,
            1130);
        Assert.True(resourceGoalResult.Success, resourceGoalResult.Message);
        ClanGoal resourceGoal = resourceGoalResult.Value!;
        Assert.Equal(28, resourceGoal.ItemId);
        Assert.Equal(ClanErrorCode.PermissionDenied, system.ContributeToGoal(4, clan.Id, resourceGoal.Id, 5, 1131).Code);
        Assert.True(system.ContributeToGoal(3, clan.Id, resourceGoal.Id, 20, 1132).Success);
        Assert.Equal(20L, resourceGoal.CurrentAmount);
        Assert.Equal(30, clan.Storage.FindStack(28)!.Count);
        Assert.Equal(15, clan.Storage.FindStack(28)!.ReservedCount);
        Assert.Equal(ClanTransactionKind.GoalContribution, clan.Treasury.Journal[^1].Kind);
        Assert.Equal(-20L, clan.Treasury.Journal[^1].ResourceDelta);
        Assert.Equal(ClanErrorCode.GoalAmountExceedsRemaining, system.ContributeToGoal(3, clan.Id, resourceGoal.Id, 11, 1133).Code);
        Assert.True(system.ContributeToGoal(2, clan.Id, resourceGoal.Id, 10, 1134).Success);
        Assert.True(resourceGoal.IsCompleted);
        Assert.Equal(20, clan.Storage.FindStack(28)!.Count);
        Assert.Equal(15, clan.Storage.FindStack(28)!.ReservedCount);
        Assert.Equal(2, clan.GoalsCompleted);
        Assert.Equal(200L, clan.Points);

        ClanResult<ClanGoal> blockedGoalResult = system.CreateGoal(
            3,
            clan.Id,
            "Резервный запас",
            null,
            ClanGoalKind.Resource,
            10,
            28,
            0,
            0,
            1140);
        Assert.True(blockedGoalResult.Success, blockedGoalResult.Message);
        Assert.Equal(ClanErrorCode.StorageReserved, system.ContributeToGoal(3, clan.Id, blockedGoalResult.Value!.Id, 6, 1141).Code);
        Assert.Equal(20, clan.Storage.FindStack(28)!.Count);

        ClanResult<ClanGoal> discoveryGoalResult = system.CreateGoal(
            3,
            clan.Id,
            "Карта аномалий",
            "Открытия экипажа",
            ClanGoalKind.Discovery,
            100,
            -1,
            0,
            25,
            1150);
        Assert.True(discoveryGoalResult.Success, discoveryGoalResult.Message);
        ClanGoal discoveryGoal = discoveryGoalResult.Value!;
        long member5Before = clan.FindMember(5)!.ContributionPoints;
        long treasuryBefore = clan.Treasury.Credits;
        Assert.True(system.ContributeToGoal(5, clan.Id, discoveryGoal.Id, 60, 1151).Success);
        Assert.Equal(60L, discoveryGoal.CurrentAmount);
        Assert.Equal(member5Before + 60L, clan.FindMember(5)!.ContributionPoints);
        Assert.Equal(200L, clan.Points);
        Assert.True(system.ContributeToGoal(4, clan.Id, discoveryGoal.Id, 40, 1152).Success);
        Assert.True(discoveryGoal.IsCompleted);
        Assert.Equal(3, clan.GoalsCompleted);
        Assert.Equal(225L, clan.Points);
        Assert.Equal(treasuryBefore, clan.Treasury.Credits);
        Assert.Equal(ClanErrorCode.GoalNotFound, system.ContributeToGoal(2, clan.Id, 999, 1, 1153).Code);
    }

    [Fact]
    public void Goals_LimitCancelAndCancelledDoNotComplete()
    {
        ClanSystem system = new(202UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "GLIM", "Лимит целей", ClanJoinPolicy.Open, 100);
        for (int i = 0; i < ClanRules.MaxActiveGoals; i++)
        {
            Assert.True(system.CreateGoal(1, clan.Id, "Цель " + i, null, ClanGoalKind.Discovery, 10, -1, 0, 0, 100 + i).Success);
        }

        Assert.Equal(ClanErrorCode.GoalLimitReached, system.CreateGoal(1, clan.Id, "Лишняя", null, ClanGoalKind.Discovery, 10, -1, 0, 0, 200).Code);
        ClanResult<ClanGoal> completed = system.ContributeToGoal(1, clan.Id, 1, 10, 201);
        Assert.True(completed.Success, completed.Message);
        Assert.Equal(ClanErrorCode.GoalAlreadyCompleted, system.CancelGoal(1, clan.Id, 1, 202).Code);
        Assert.Equal(ClanErrorCode.NotMember, system.CancelGoal(2, clan.Id, 2, 202).Code);
        Assert.Equal(ClanErrorCode.GoalNotFound, system.CancelGoal(1, clan.Id, 999, 202).Code);

        Assert.True(system.CancelGoal(1, clan.Id, 2, 203).Success);
        Assert.Null(clan.FindGoal(2));
        ClanResult<ClanGoal> replacement = system.CreateGoal(1, clan.Id, "Замена", null, ClanGoalKind.Credits, 50, -1, 0, 0, 204);
        Assert.True(replacement.Success, replacement.Message);
        Assert.Equal(ClanRules.MaxActiveGoals - 1, CountActiveGoals(clan));

        long pointsBefore = clan.Points;
        Assert.Equal(ClanErrorCode.InsufficientTreasury, system.ContributeToGoal(1, clan.Id, replacement.Value!.Id, 10, 205).Code);
        Assert.Equal(0L, replacement.Value.CurrentAmount);
        Assert.Equal(0L, clan.Treasury.Credits);
        Assert.Equal(pointsBefore, clan.Points);
    }

    [Fact]
    public void Upgrades_PurchaseEffectsCostsAndLimits()
    {
        ClanSystem system = new(301UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "UPGR", "Улучшения", ClanJoinPolicy.Open, 1000);
        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 1001, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 3, "Мастер", 1002, ClanRole.Master);
        ClanTestKit.AddMember(system, clan.Id, 4, "Боец", 1003, ClanRole.Fighter);

        Assert.True(system.DepositCredits(1, clan.Id, 50000, 1100).Success);
        Assert.True(system.DepositResource(1, clan.Id, 28, 100, 1101).Success);
        Assert.True(system.DepositResource(1, clan.Id, 33, 100, 1102).Success);
        Assert.True(system.DepositResource(1, clan.Id, 30, 100, 1103).Success);
        Assert.True(system.DepositResource(1, clan.Id, 31, 100, 1104).Success);
        Assert.True(system.DepositResource(1, clan.Id, 32, 100, 1105).Success);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.PurchaseUpgrade(4, clan.Id, ClanUpgradeCatalog.HallId, 1110).Code);
        Assert.Equal(ClanErrorCode.UnknownUpgrade, system.PurchaseUpgrade(2, clan.Id, "nope", 1110).Code);
        Assert.Equal(ClanErrorCode.UnknownUpgrade, system.PurchaseUpgrade(2, clan.Id, null, 1110).Code);

        ClanResult hall1 = system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.HallId, 1110);
        Assert.True(hall1.Success, hall1.Message);
        Assert.Equal(49000L, clan.Treasury.Credits);
        Assert.Equal(1, clan.GetUpgradeLevel(ClanUpgradeCatalog.HallId));
        Assert.Equal(20, clan.MemberLimit);
        Assert.Equal(ClanTransactionKind.UpgradePurchase, clan.Treasury.Journal[^1].Kind);
        Assert.Equal(-1000L, clan.Treasury.Journal[^1].CreditsDelta);

        Assert.True(system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.VaultId, 1111).Success);
        Assert.Equal(18, clan.StorageCapacitySlots);
        Assert.True(system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.CraneId, 1112).Success);
        Assert.Equal(400.0, clan.StorageMaxWeightKg);
        Assert.True(system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.TradeCharterId, 1113).Success);
        Assert.Equal(3.0, clan.MarketDiscountPercent);
        Assert.True(system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.ChronicleId, 1114).Success);
        Assert.Equal(10.0, clan.ClanPointsBonusPercent);

        string[] upgradeOrder = { "hall", "vault", "crane", "trade-charter", "chronicle" };
        Assert.Equal(upgradeOrder.Length, clan.Upgrades.Count);
        for (int i = 0; i < upgradeOrder.Length; i++)
        {
            Assert.Equal(upgradeOrder[i], clan.Upgrades[i].UpgradeId);
        }

        long pointsBefore = clan.Points;
        Assert.True(system.DepositCredits(1, clan.Id, 1000, 1115).Success);
        Assert.Equal(pointsBefore + 11L, clan.Points);

        long creditsBefore = clan.Treasury.Credits;
        ClanResult hall2 = system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.HallId, 1120);
        Assert.True(hall2.Success, hall2.Message);
        Assert.Equal(2, clan.GetUpgradeLevel(ClanUpgradeCatalog.HallId));
        Assert.Equal(24, clan.MemberLimit);
        Assert.Equal(creditsBefore - 2500L, clan.Treasury.Credits);
        Assert.Equal(90L, clan.Treasury.GetResourceAmount(28));

        Assert.True(system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.HallId, 1121).Success);
        Assert.Equal(28, clan.MemberLimit);
        Assert.Equal(ClanRules.MaxMemberLimit, clan.MemberLimit);
        Assert.Equal(ClanErrorCode.UpgradeAlreadyMax, system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.HallId, 1122).Code);

        Assert.True(system.WithdrawResource(2, clan.Id, 33, 95, 1123).Success);
        long beforeFailed = clan.Treasury.Credits;
        Assert.Equal(ClanErrorCode.InsufficientResources, system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.VaultId, 1124).Code);
        Assert.Equal(beforeFailed, clan.Treasury.Credits);
        Assert.Equal(5L, clan.Treasury.GetResourceAmount(33));
        Assert.Equal(1, clan.GetUpgradeLevel(ClanUpgradeCatalog.VaultId));
        Assert.True(system.DepositResource(1, clan.Id, 33, 5, 1125).Success);
        Assert.True(system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.VaultId, 1126).Success);
        Assert.Equal(24, clan.StorageCapacitySlots);
        Assert.Equal(2, clan.GetUpgradeLevel(ClanUpgradeCatalog.VaultId));
    }

    [Fact]
    public void Upgrades_RejectInsufficientCreditsAtomically()
    {
        ClanSystem system = new(302UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "UPOR", "Бедный клан", ClanJoinPolicy.Application, 100);
        Assert.True(system.DepositCredits(1, clan.Id, 500, 101).Success);
        Assert.Equal(ClanErrorCode.InsufficientTreasury, system.PurchaseUpgrade(1, clan.Id, ClanUpgradeCatalog.HallId, 102).Code);
        Assert.Equal(500L, clan.Treasury.Credits);
        Assert.Equal(0, clan.GetUpgradeLevel(ClanUpgradeCatalog.HallId));
        Assert.Single(clan.Treasury.Journal);
        Assert.Equal(ClanRules.BaseMemberLimit, clan.MemberLimit);
    }

    [Fact]
    public void Storage_DepositWithdrawReserveBaseAndCapacity()
    {
        ClanSystem system = new(401UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "STOR", "Склад", ClanJoinPolicy.Open, 100);
        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 101, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 3, "Мастер", 102, ClanRole.Master);
        ClanTestKit.AddMember(system, clan.Id, 4, "Боец", 103, ClanRole.Fighter);

        Assert.True(system.DepositToStorage(4, clan.Id, 28, 10, 2.0, 110).Success);
        Assert.True(system.DepositToStorage(4, clan.Id, 28, 5, 2.0, 111).Success);
        ClanStorageStack iron = clan.Storage.FindStack(28)!;
        Assert.Equal(15, iron.Count);
        Assert.Equal(2.0, iron.UnitWeightKg);
        Assert.Equal(30.0, clan.StorageUsedWeightKg);
        Assert.Equal(ClanErrorCode.StorageStackMismatch, system.DepositToStorage(4, clan.Id, 28, 1, 3.0, 112).Code);
        Assert.Equal(ClanErrorCode.StorageWeightInvalid, system.DepositToStorage(4, clan.Id, 29, 1, -1.0, 112).Code);
        Assert.Equal(ClanErrorCode.StorageWeightInvalid, system.DepositToStorage(4, clan.Id, 29, 1, double.NaN, 112).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.DepositToStorage(4, clan.Id, 29, 0, 1.0, 112).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.DepositToStorage(4, clan.Id, -1, 1, 1.0, 112).Code);

        for (int item = 40; item <= 50; item++)
        {
            Assert.True(system.DepositToStorage(4, clan.Id, item, 1, 0.0, 120 + item).Success);
        }

        Assert.Equal(ClanRules.BaseStorageSlots, clan.StorageUsedSlots);
        Assert.Equal(ClanErrorCode.StorageFull, system.DepositToStorage(4, clan.Id, 51, 1, 0.0, 200).Code);

        Assert.True(system.DepositCredits(1, clan.Id, 1000, 201).Success);
        Assert.True(system.PurchaseUpgrade(1, clan.Id, ClanUpgradeCatalog.VaultId, 202).Success);
        Assert.Equal(18, clan.StorageCapacitySlots);
        Assert.True(system.DepositToStorage(4, clan.Id, 51, 1, 0.0, 203).Success);
        Assert.Equal(13, clan.StorageUsedSlots);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.WithdrawFromStorage(4, clan.Id, 28, 5, 210).Code);
        ClanResult withdraw = system.WithdrawFromStorage(3, clan.Id, 28, 5, 210);
        Assert.True(withdraw.Success, withdraw.Message);
        Assert.Equal(10, clan.Storage.FindStack(28)!.Count);
        Assert.Equal(ClanErrorCode.StorageNotEnough, system.WithdrawFromStorage(3, clan.Id, 28, 100, 211).Code);
        Assert.Equal(ClanErrorCode.StorageNotEnough, system.WithdrawFromStorage(3, clan.Id, 999, 1, 211).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.WithdrawFromStorage(3, clan.Id, 28, 0, 211).Code);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.RegisterBase(4, clan.Id, "Док", ClanBaseKind.Station, "station-1", "Одиалют", 4, 10.0, 220).Code);
        Assert.Equal(ClanErrorCode.BaseInvalid, system.RegisterBase(3, clan.Id, "A", ClanBaseKind.Station, "station-1", "Одиалют", 4, 10.0, 220).Code);
        Assert.Equal(ClanErrorCode.BaseInvalid, system.RegisterBase(3, clan.Id, "Док", (ClanBaseKind)99, "station-1", "Одиалют", 4, 10.0, 220).Code);
        Assert.Equal(ClanErrorCode.BaseInvalid, system.RegisterBase(3, clan.Id, "Док", ClanBaseKind.Station, " ", "Одиалют", 4, 10.0, 220).Code);
        Assert.Equal(ClanErrorCode.BaseInvalid, system.RegisterBase(3, clan.Id, "Док", ClanBaseKind.Station, "station-1", "Одиалют", -1, 10.0, 220).Code);
        Assert.Equal(ClanErrorCode.BaseInvalid, system.RegisterBase(3, clan.Id, "Док", ClanBaseKind.Station, "station-1", "Одиалют", 4, double.NaN, 220).Code);

        ClanResult<ClanBaseRef> baseResult = system.RegisterBase(3, clan.Id, " Главный док ", ClanBaseKind.Station, "station-1", "Одиалют", 4, 25.5, 220);
        Assert.True(baseResult.Success, baseResult.Message);
        Assert.Equal("base-1", baseResult.Value!.BaseId);
        Assert.Equal("Главный док", baseResult.Value.Name);
        Assert.Equal("base-2", system.RegisterBase(3, clan.Id, "Склад-2", ClanBaseKind.Outpost, "station-2", "Тихий Штурман", 2, 5.0, 221).Value!.BaseId);
        Assert.Equal(ClanErrorCode.BaseAlreadyRegistered, system.RegisterBase(3, clan.Id, "Дубликат", ClanBaseKind.Station, "station-1", null, 0, 0.0, 222).Code);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.ReserveFromStorage(4, clan.Id, 28, 3, "base-1", null, 230).Code);
        Assert.Equal(ClanErrorCode.BaseNotFound, system.ReserveFromStorage(3, clan.Id, 28, 3, "base-99", null, 230).Code);
        Assert.Equal(ClanErrorCode.InvalidAmount, system.ReserveFromStorage(3, clan.Id, 28, 0, "base-1", null, 230).Code);
        ClanResult<ClanReserve> reserveResult = system.ReserveFromStorage(3, clan.Id, 28, 3, "base-1", " ремонт ", 230);
        Assert.True(reserveResult.Success, reserveResult.Message);
        Assert.Equal(1L, reserveResult.Value!.ReserveId);
        Assert.Equal("ремонт", reserveResult.Value.Note);
        Assert.Equal(3, clan.Storage.FindStack(28)!.ReservedCount);
        Assert.Equal(7, clan.Storage.FindStack(28)!.AvailableCount);

        Assert.Equal(ClanErrorCode.StorageReserved, system.WithdrawFromStorage(3, clan.Id, 28, 8, 231).Code);
        Assert.True(system.WithdrawFromStorage(3, clan.Id, 28, 7, 232).Success);
        Assert.Equal(3, clan.Storage.FindStack(28)!.Count);
        Assert.Equal(3, clan.Storage.FindStack(28)!.ReservedCount);
        Assert.Equal(ClanErrorCode.StorageReserved, system.WithdrawFromStorage(3, clan.Id, 28, 1, 233).Code);

        Assert.Equal(ClanErrorCode.BaseInUse, system.UnregisterBase(3, clan.Id, "base-1", 234).Code);
        Assert.Equal(ClanErrorCode.PermissionDenied, system.ReleaseReserve(4, clan.Id, 1, 235).Code);
        Assert.Equal(ClanErrorCode.ReserveNotFound, system.ReleaseReserve(3, clan.Id, 99, 235).Code);
        Assert.True(system.ReleaseReserve(3, clan.Id, 1, 236).Success);
        Assert.Equal(0, clan.Storage.FindStack(28)!.ReservedCount);
        Assert.True(system.WithdrawFromStorage(3, clan.Id, 28, 3, 237).Success);
        Assert.Null(clan.Storage.FindStack(28));
        Assert.Equal(ClanErrorCode.PermissionDenied, system.UnregisterBase(4, clan.Id, "base-1", 238).Code);
        Assert.True(system.UnregisterBase(3, clan.Id, "base-1", 239).Success);
        Assert.Equal(ClanErrorCode.BaseNotFound, system.UnregisterBase(3, clan.Id, "base-1", 240).Code);
    }

    [Fact]
    public void Storage_WeightLimitAndCraneUpgrade()
    {
        ClanSystem system = new(402UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "WGT1", "Вес", ClanJoinPolicy.Open, 100);
        Assert.True(system.DepositCredits(1, clan.Id, 1000, 101).Success);
        Assert.True(system.DepositToStorage(1, clan.Id, 27, 300, 1.0, 102).Success);
        Assert.Equal(300.0, clan.StorageUsedWeightKg);
        Assert.Equal(ClanErrorCode.StorageWeightExceeded, system.DepositToStorage(1, clan.Id, 28, 1, 0.5, 103).Code);
        Assert.True(system.PurchaseUpgrade(1, clan.Id, ClanUpgradeCatalog.CraneId, 104).Success);
        Assert.Equal(400.0, clan.StorageMaxWeightKg);
        Assert.True(system.DepositToStorage(1, clan.Id, 28, 1, 0.5, 105).Success);
        Assert.Equal(300.5, clan.StorageUsedWeightKg);
    }

    [Fact]
    public void Storage_ReserveAndBaseLimits()
    {
        ClanSystem system = new(403UL);
        ClanState clan = ClanTestKit.CreateClan(system, 1, "LIMB", "Лимиты баз", ClanJoinPolicy.Open, 100);
        Assert.True(system.DepositToStorage(1, clan.Id, 28, 300, 0.0, 101).Success);

        for (int i = 0; i < ClanRules.MaxBases; i++)
        {
            ClanResult<ClanBaseRef> baseResult = system.RegisterBase(
                1,
                clan.Id,
                "База " + i,
                ClanBaseKind.Outpost,
                "container-" + i,
                "Система",
                1,
                1.0,
                110 + i);
            Assert.True(baseResult.Success, baseResult.Message);
            Assert.Equal("base-" + (i + 1), baseResult.Value!.BaseId);
        }

        Assert.Equal(ClanErrorCode.BaseLimitReached, system.RegisterBase(1, clan.Id, "Лишняя", ClanBaseKind.Outpost, "container-x", null, 0, 0.0, 120).Code);
        Assert.True(system.UnregisterBase(1, clan.Id, "base-1", 121).Success);
        Assert.True(system.RegisterBase(1, clan.Id, "Девятая", ClanBaseKind.Ship, "container-x", null, 0, 0.0, 122).Success);

        for (int i = 0; i < ClanRules.MaxReserves; i++)
        {
            ClanResult<ClanReserve> reserve = system.ReserveFromStorage(1, clan.Id, 28, 1, "base-2", null, 200 + i);
            Assert.True(reserve.Success, reserve.Message);
            Assert.Equal(i + 1L, reserve.Value!.ReserveId);
        }

        Assert.Equal(ClanErrorCode.ReserveLimitReached, system.ReserveFromStorage(1, clan.Id, 28, 1, "base-2", null, 300).Code);
        Assert.Equal(ClanRules.MaxReserves, clan.Storage.FindStack(28)!.ReservedCount);
        Assert.True(system.ReleaseReserve(1, clan.Id, 1, 301).Success);
        Assert.True(system.ReserveFromStorage(1, clan.Id, 28, 1, "base-2", null, 302).Success);
    }

    private static int CountActiveGoals(ClanState clan)
    {
        int active = 0;
        for (int i = 0; i < clan.Goals.Count; i++)
        {
            if (!clan.Goals[i].IsCompleted)
            {
                active++;
            }
        }

        return active;
    }
}
