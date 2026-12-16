using System;
using System.Globalization;

namespace DarkSpace.Core.Clans;

public sealed partial class ClanSystem
{
    /// <summary>Вносит кредиты в клановую казну (любой участник).</summary>
    /// <param name="actorPlayerId">Игрок-участник.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="amount">Сумма взноса (больше 0).</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="note">Необязательный комментарий.</param>
    public ClanResult DepositCredits(
        int actorPlayerId,
        long clanId,
        long amount,
        long gameTick,
        string? note = null)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.Deposit, out ClanState clan, out ClanMember actor);
        if (error is not null)
        {
            return error;
        }

        if (amount <= 0L || amount > ClanRules.MaxTreasuryCredits)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount, "Сумма взноса должна быть положительной и в пределах лимита.");
        }

        if (clan.Treasury.Credits > ClanRules.MaxTreasuryCredits - amount)
        {
            return ClanMessages.Fail(ClanErrorCode.TreasuryLimitExceeded);
        }

        if (!TryNormalizeNote(note, ClanRules.MaxNoteLength, out string normalizedNote))
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidParameter, "Комментарий к операции слишком длинный.");
        }

        long now = ClanRules.ClampTick(gameTick);
        clan.Treasury.Credits += amount;
        actor.ContributedCredits = ClanRules.SafeAdd(actor.ContributedCredits, amount);
        long basePoints = amount / ClanRules.CreditsPerPoint;
        if (basePoints > 0L)
        {
            actor.ContributionPoints = Math.Min(
                ClanRules.MaxClanPoints,
                ClanRules.SafeAdd(actor.ContributionPoints, basePoints));
            AddClanPoints(clan, basePoints);
        }

        AddJournal(
            clan,
            now,
            actorPlayerId,
            ClanTransactionKind.DepositCredits,
            amount,
            -1,
            0L,
            normalizedNote);
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Снимает кредиты из казны (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="amount">Сумма снятия (больше 0).</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="note">Необязательный комментарий.</param>
    public ClanResult WithdrawCredits(
        int actorPlayerId,
        long clanId,
        long amount,
        long gameTick,
        string? note = null)
        => SpendTreasuryCredits(actorPlayerId, clanId, amount, ClanTransactionKind.WithdrawCredits, gameTick, note);

    /// <summary>Списывает кредиты казны как расход (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="amount">Сумма расхода (больше 0).</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="note">Назначение расхода.</param>
    public ClanResult SpendCredits(
        int actorPlayerId,
        long clanId,
        long amount,
        long gameTick,
        string? note = null)
        => SpendTreasuryCredits(actorPlayerId, clanId, amount, ClanTransactionKind.Expense, gameTick, note);

    private ClanResult SpendTreasuryCredits(
        int actorPlayerId,
        long clanId,
        long amount,
        ClanTransactionKind kind,
        long gameTick,
        string? note)
    {
        ClanResult? error = CheckPermission(
            clanId,
            actorPlayerId,
            ClanPermission.WithdrawTreasury,
            out ClanState clan,
            out _);
        if (error is not null)
        {
            return error;
        }

        if (amount <= 0L || amount > ClanRules.MaxTreasuryCredits)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount, "Сумма должна быть положительной и в пределах лимита.");
        }

        if (clan.Treasury.Credits < amount)
        {
            return ClanMessages.Fail(ClanErrorCode.InsufficientTreasury);
        }

        if (!TryNormalizeNote(note, ClanRules.MaxNoteLength, out string normalizedNote))
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidParameter, "Комментарий к операции слишком длинный.");
        }

        long now = ClanRules.ClampTick(gameTick);
        clan.Treasury.Credits -= amount;
        AddJournal(clan, now, actorPlayerId, kind, -amount, -1, 0L, normalizedNote);
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Вносит ресурсы в клановую казну (любой участник).</summary>
    /// <param name="actorPlayerId">Игрок-участник.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="itemId">Идентификатор ресурса (неотрицательный).</param>
    /// <param name="amount">Количество (больше 0).</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="note">Необязательный комментарий.</param>
    public ClanResult DepositResource(
        int actorPlayerId,
        long clanId,
        int itemId,
        long amount,
        long gameTick,
        string? note = null)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.Deposit, out ClanState clan, out ClanMember actor);
        if (error is not null)
        {
            return error;
        }

        if (itemId < 0)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidParameter, "Идентификатор ресурса должен быть неотрицательным.");
        }

        if (amount <= 0L || amount > ClanRules.MaxResourceAmount)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount, "Количество ресурса должно быть положительным и в пределах лимита.");
        }

        long current = clan.Treasury.GetResourceAmount(itemId);
        if (current > ClanRules.MaxResourceAmount - amount)
        {
            return ClanMessages.Fail(ClanErrorCode.TreasuryResourceLimitExceeded);
        }

        if (!TryNormalizeNote(note, ClanRules.MaxNoteLength, out string normalizedNote))
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidParameter, "Комментарий к операции слишком длинный.");
        }

        long now = ClanRules.ClampTick(gameTick);
        AddResourceStock(clan.Treasury, itemId, amount);
        actor.ContributedItems = ClanRules.SafeAdd(actor.ContributedItems, amount);
        actor.ContributionPoints = Math.Min(
            ClanRules.MaxClanPoints,
            ClanRules.SafeAdd(actor.ContributionPoints, amount));
        AddClanPoints(clan, amount);
        AddJournal(
            clan,
            now,
            actorPlayerId,
            ClanTransactionKind.DepositResource,
            0L,
            itemId,
            amount,
            normalizedNote);
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Снимает ресурсы из клановой казны (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="itemId">Идентификатор ресурса.</param>
    /// <param name="amount">Количество (больше 0).</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="note">Необязательный комментарий.</param>
    public ClanResult WithdrawResource(
        int actorPlayerId,
        long clanId,
        int itemId,
        long amount,
        long gameTick,
        string? note = null)
    {
        ClanResult? error = CheckPermission(
            clanId,
            actorPlayerId,
            ClanPermission.WithdrawTreasury,
            out ClanState clan,
            out _);
        if (error is not null)
        {
            return error;
        }

        if (itemId < 0 || amount <= 0L || amount > ClanRules.MaxResourceAmount)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount);
        }

        if (!TryNormalizeNote(note, ClanRules.MaxNoteLength, out string normalizedNote))
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidParameter, "Комментарий к операции слишком длинный.");
        }

        if (!TrySubtractResourceStock(clan.Treasury, itemId, amount))
        {
            return ClanMessages.Fail(ClanErrorCode.InsufficientResources);
        }

        long now = ClanRules.ClampTick(gameTick);
        AddJournal(
            clan,
            now,
            actorPlayerId,
            ClanTransactionKind.WithdrawResource,
            0L,
            itemId,
            -amount,
            normalizedNote);
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Создаёт общую цель/проект клана (мастер, офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="title">Название цели (2–64 символа).</param>
    /// <param name="description">Описание (до 240 символов).</param>
    /// <param name="kind">Вид цели.</param>
    /// <param name="targetAmount">Целевое количество (больше 0).</param>
    /// <param name="itemId">Ресурс для <see cref="ClanGoalKind.Resource"/> (иначе игнорируется).</param>
    /// <param name="rewardCredits">Награда кредитами в казну при завершении.</param>
    /// <param name="rewardPoints">Награда очками клана при завершении.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult<ClanGoal> CreateGoal(
        int actorPlayerId,
        long clanId,
        string title,
        string? description,
        ClanGoalKind kind,
        long targetAmount,
        int itemId,
        long rewardCredits,
        long rewardPoints,
        long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageGoals, out ClanState clan, out _);
        if (error is not null)
        {
            return ClanResult<ClanGoal>.Fail(error.Code, error.Message);
        }

        if (!ClanRules.TryNormalizeText(title, 2, 64, out string normalizedTitle))
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidGoal, "Название цели должно содержать от 2 до 64 символов.");
        }

        if (!TryNormalizeNote(description, 240, out string normalizedDescription))
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidGoal, "Описание цели слишком длинное.");
        }

        if (!Enum.IsDefined(kind))
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidGoal, "Неизвестный вид цели.");
        }

        if (targetAmount <= 0L || targetAmount > ClanRules.MaxTreasuryCredits)
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidGoal, "Целевое количество должно быть положительным.");
        }

        if (kind == ClanGoalKind.Resource && itemId < 0)
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidGoal, "Для цели-ресурса нужен неотрицательный itemId.");
        }

        if (rewardCredits < 0L || rewardCredits > ClanRules.MaxTreasuryCredits
            || rewardPoints < 0L || rewardPoints > ClanRules.MaxClanPoints)
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidGoal, "Награда за цель вне допустимых границ.");
        }

        int active = 0;
        for (int i = 0; i < clan.Goals.Count; i++)
        {
            if (!clan.Goals[i].IsCompleted)
            {
                active++;
            }
        }

        if (active >= ClanRules.MaxActiveGoals)
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.GoalLimitReached, ClanMessages.For(ClanErrorCode.GoalLimitReached));
        }

        long now = ClanRules.ClampTick(gameTick);
        var goal = new ClanGoal
        {
            Id = Math.Max(1L, clan.NextGoalId),
            Title = normalizedTitle,
            Description = normalizedDescription,
            Kind = kind,
            ItemId = kind == ClanGoalKind.Resource ? itemId : -1,
            TargetAmount = targetAmount,
            CurrentAmount = 0L,
            RewardCredits = rewardCredits,
            RewardPoints = rewardPoints,
            CreatedByPlayerId = actorPlayerId,
            CreatedAtTick = now,
            IsCompleted = false,
            CompletedAtTick = 0L,
        };

        clan.NextGoalId = ClanRules.SafeAdd(clan.NextGoalId, 1L);
        clan.Goals.Add(goal);
        TouchTick(now);
        return ClanResult<ClanGoal>.Ok(goal);
    }

    /// <summary>
    /// Вносит прогресс в общую цель. Кредитная цель списывает кредиты казны (офицер+),
    /// ресурсная — доступные предметы склада (мастер+), цель открытий принимает очки участника.
    /// При достижении цели автоматически начисляются награды.
    /// </summary>
    /// <param name="actorPlayerId">Игрок, участвующий во взносе.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="goalId">Идентификатор цели.</param>
    /// <param name="amount">Количество взноса (больше 0, не больше остатка).</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="note">Необязательный комментарий.</param>
    public ClanResult<ClanGoal> ContributeToGoal(
        int actorPlayerId,
        long clanId,
        long goalId,
        long amount,
        long gameTick,
        string? note = null)
    {
        ClanResult? error = CheckMember(clanId, actorPlayerId, out ClanState clan, out ClanMember actor);
        if (error is not null)
        {
            return ClanResult<ClanGoal>.Fail(error.Code, error.Message);
        }

        ClanGoal? goal = clan.FindGoal(goalId);
        if (goal is null)
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.GoalNotFound, ClanMessages.For(ClanErrorCode.GoalNotFound));
        }

        if (goal.IsCompleted)
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.GoalAlreadyCompleted, ClanMessages.For(ClanErrorCode.GoalAlreadyCompleted));
        }

        if (amount <= 0L)
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidAmount, "Взнос должен быть положительным.");
        }

        long remaining = goal.RemainingAmount;
        if (amount > remaining)
        {
            return ClanResult<ClanGoal>.Fail(
                ClanErrorCode.GoalAmountExceedsRemaining,
                ClanMessages.For(ClanErrorCode.GoalAmountExceedsRemaining));
        }

        if (!TryNormalizeNote(note, ClanRules.MaxNoteLength, out string normalizedNote))
        {
            return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidParameter, "Комментарий к взносу слишком длинный.");
        }

        long now = ClanRules.ClampTick(gameTick);
        long itemId = -1L;
        long resourceDelta = 0L;

        switch (goal.Kind)
        {
            case ClanGoalKind.Credits:
                if (!ClanRoleRules.HasPermission(actor.Role, ClanPermission.WithdrawTreasury))
                {
                    return ClanResult<ClanGoal>.Fail(
                        ClanErrorCode.PermissionDenied,
                        "Вносить кредиты казны в цель может только офицер или лидер.");
                }

                if (clan.Treasury.Credits < amount)
                {
                    return ClanResult<ClanGoal>.Fail(ClanErrorCode.InsufficientTreasury, ClanMessages.For(ClanErrorCode.InsufficientTreasury));
                }

                clan.Treasury.Credits -= amount;
                itemId = -1L;
                resourceDelta = 0L;
                actor.ContributionPoints = Math.Min(
                    ClanRules.MaxClanPoints,
                    ClanRules.SafeAdd(actor.ContributionPoints, amount / ClanRules.CreditsPerPoint));
                break;

            case ClanGoalKind.Resource:
                if (!ClanRoleRules.HasPermission(actor.Role, ClanPermission.ManageStorage))
                {
                    return ClanResult<ClanGoal>.Fail(
                        ClanErrorCode.PermissionDenied,
                        "Вносить ресурсы склада в цель может только мастер, офицер или лидер.");
                }

                ClanStorageStack? stack = clan.Storage.FindStack(goal.ItemId);
                if (stack is null || stack.AvailableCount < amount)
                {
                    if (stack is not null && stack.Count >= amount)
                    {
                        return ClanResult<ClanGoal>.Fail(ClanErrorCode.StorageReserved, ClanMessages.For(ClanErrorCode.StorageReserved));
                    }

                    return ClanResult<ClanGoal>.Fail(ClanErrorCode.InsufficientResources, "На складе недостаточно ресурсов для цели.");
                }

                stack.Count -= (int)amount;
                if (stack.Count <= 0)
                {
                    clan.Storage.Stacks.Remove(stack);
                }

                itemId = goal.ItemId;
                resourceDelta = -amount;
                actor.ContributedItems = ClanRules.SafeAdd(actor.ContributedItems, amount);
                actor.ContributionPoints = Math.Min(
                    ClanRules.MaxClanPoints,
                    ClanRules.SafeAdd(actor.ContributionPoints, amount));
                break;

            case ClanGoalKind.Discovery:
                actor.ContributionPoints = Math.Min(
                    ClanRules.MaxClanPoints,
                    ClanRules.SafeAdd(actor.ContributionPoints, amount));
                break;

            default:
                return ClanResult<ClanGoal>.Fail(ClanErrorCode.InvalidGoal, "Неизвестный вид цели.");
        }

        goal.CurrentAmount = Math.Min(goal.TargetAmount, ClanRules.SafeAdd(goal.CurrentAmount, amount));
        string journalNote = string.Create(
            CultureInfo.InvariantCulture,
            $"Цель #{goal.Id}: {goal.Title}");
        if (normalizedNote.Length > 0)
        {
            journalNote = journalNote + " — " + normalizedNote;
        }

        if (goal.Kind != ClanGoalKind.Discovery)
        {
            AddJournal(
                clan,
                now,
                actorPlayerId,
                ClanTransactionKind.GoalContribution,
                goal.Kind == ClanGoalKind.Credits ? -amount : 0L,
                (int)itemId,
                resourceDelta,
                journalNote);
        }

        if (goal.CurrentAmount >= goal.TargetAmount)
        {
            goal.CurrentAmount = goal.TargetAmount;
            goal.IsCompleted = true;
            goal.CompletedAtTick = now;
            clan.GoalsCompleted = Math.Max(0, clan.GoalsCompleted) + 1;

            if (goal.RewardCredits > 0L)
            {
                long space = ClanRules.MaxTreasuryCredits - clan.Treasury.Credits;
                long actualReward = Math.Min(space, goal.RewardCredits);
                if (actualReward > 0L)
                {
                    clan.Treasury.Credits += actualReward;
                    AddJournal(
                        clan,
                        now,
                        0,
                        ClanTransactionKind.GoalReward,
                        actualReward,
                        -1,
                        0L,
                        journalNote);
                }
            }

            if (goal.RewardPoints > 0L)
            {
                AddClanPoints(clan, goal.RewardPoints);
            }
        }

        TouchTick(now);
        return ClanResult<ClanGoal>.Ok(goal);
    }

    /// <summary>Отменяет незавершённую цель (мастер, офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="goalId">Идентификатор цели.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult CancelGoal(int actorPlayerId, long clanId, long goalId, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageGoals, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        ClanGoal? goal = clan.FindGoal(goalId);
        if (goal is null)
        {
            return ClanMessages.Fail(ClanErrorCode.GoalNotFound);
        }

        if (goal.IsCompleted)
        {
            return ClanMessages.Fail(ClanErrorCode.GoalAlreadyCompleted);
        }

        clan.Goals.Remove(goal);
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Покупает следующий уровень улучшения клана из каталога (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="upgradeId">Идентификатор улучшения.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult PurchaseUpgrade(int actorPlayerId, long clanId, string? upgradeId, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageUpgrades, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        ClanUpgradeDef? def = ClanUpgradeCatalog.Find(upgradeId?.Trim());
        if (def is null)
        {
            return ClanMessages.Fail(ClanErrorCode.UnknownUpgrade);
        }

        int currentLevel = clan.GetUpgradeLevel(def.Id);
        int nextLevel = currentLevel + 1;
        if (nextLevel > def.MaxLevel)
        {
            return ClanMessages.Fail(ClanErrorCode.UpgradeAlreadyMax);
        }

        ClanUpgradeCost cost = def.GetCost(nextLevel);
        if (clan.Treasury.Credits < cost.Credits)
        {
            return ClanMessages.Fail(ClanErrorCode.InsufficientTreasury);
        }

        if (cost.RequiresResource && clan.Treasury.GetResourceAmount(cost.ItemId) < cost.ResourceAmount)
        {
            return ClanMessages.Fail(
                ClanErrorCode.InsufficientResources,
                "Для покупки улучшения не хватает ресурсов в казне.");
        }

        long now = ClanRules.ClampTick(gameTick);
        clan.Treasury.Credits -= cost.Credits;
        if (cost.RequiresResource)
        {
            TrySubtractResourceStock(clan.Treasury, cost.ItemId, cost.ResourceAmount);
        }

        UpsertUpgrade(clan, def.Id, nextLevel);
        AddJournal(
            clan,
            now,
            actorPlayerId,
            ClanTransactionKind.UpgradePurchase,
            -cost.Credits,
            cost.RequiresResource ? cost.ItemId : -1,
            cost.RequiresResource ? -cost.ResourceAmount : 0L,
            string.Create(CultureInfo.InvariantCulture, $"Улучшение «{def.Name}» ур. {nextLevel}"));
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Кладёт предметы на общий склад (любой участник).</summary>
    /// <param name="actorPlayerId">Игрок-участник.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="itemId">Идентификатор предмета.</param>
    /// <param name="count">Количество (больше 0).</param>
    /// <param name="unitWeightKg">Вес одной единицы, кг (неотрицательный).</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult DepositToStorage(
        int actorPlayerId,
        long clanId,
        int itemId,
        int count,
        double unitWeightKg,
        long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.Deposit, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        if (itemId < 0 || count <= 0)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount);
        }

        if (!double.IsFinite(unitWeightKg) || unitWeightKg < 0.0 || unitWeightKg > 1_000_000.0)
        {
            return ClanMessages.Fail(ClanErrorCode.StorageWeightInvalid);
        }

        ClanStorageStack? existing = clan.Storage.FindStack(itemId);
        if (existing is not null && Math.Abs(existing.UnitWeightKg - unitWeightKg) > ClanRules.WeightEpsilon)
        {
            return ClanMessages.Fail(ClanErrorCode.StorageStackMismatch);
        }

        if (existing is null && clan.Storage.Stacks.Count >= clan.StorageCapacitySlots)
        {
            return ClanMessages.Fail(ClanErrorCode.StorageFull);
        }

        if (existing is not null && existing.Count > int.MaxValue - count)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount, "Слишком большое количество предметов.");
        }

        double projectedWeight = clan.StorageUsedWeightKg + (count * unitWeightKg);
        if (projectedWeight > clan.StorageMaxWeightKg + ClanRules.WeightEpsilon)
        {
            return ClanMessages.Fail(ClanErrorCode.StorageWeightExceeded);
        }

        if (existing is not null)
        {
            existing.Count += count;
        }
        else
        {
            clan.Storage.Stacks.Add(new ClanStorageStack
            {
                ItemId = itemId,
                Count = count,
                ReservedCount = 0,
                UnitWeightKg = unitWeightKg,
            });
        }

        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Выдаёт предметы с общего склада (мастер, офицер или лидер); резервы не выдаются.</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="itemId">Идентификатор предмета.</param>
    /// <param name="count">Количество (больше 0).</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult WithdrawFromStorage(int actorPlayerId, long clanId, int itemId, int count, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageStorage, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        if (itemId < 0 || count <= 0)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidAmount);
        }

        ClanStorageStack? stack = clan.Storage.FindStack(itemId);
        if (stack is null)
        {
            return ClanMessages.Fail(ClanErrorCode.StorageNotEnough);
        }

        if (stack.AvailableCount < count)
        {
            return stack.Count >= count
                ? ClanMessages.Fail(ClanErrorCode.StorageReserved)
                : ClanMessages.Fail(ClanErrorCode.StorageNotEnough);
        }

        stack.Count -= count;
        if (stack.Count <= 0)
        {
            clan.Storage.Stacks.Remove(stack);
        }

        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Резервирует часть предметов склада под базу (мастер, офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="itemId">Идентификатор предмета.</param>
    /// <param name="count">Количество (больше 0).</param>
    /// <param name="baseId">Идентификатор зарегистрированной базы.</param>
    /// <param name="note">Необязательный комментарий.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult<ClanReserve> ReserveFromStorage(
        int actorPlayerId,
        long clanId,
        int itemId,
        int count,
        string baseId,
        string? note,
        long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageStorage, out ClanState clan, out _);
        if (error is not null)
        {
            return ClanResult<ClanReserve>.Fail(error.Code, error.Message);
        }

        if (itemId < 0 || count <= 0)
        {
            return ClanResult<ClanReserve>.Fail(ClanErrorCode.InvalidAmount, "Количество резерва должно быть положительным.");
        }

        if (clan.FindBase(baseId) is null)
        {
            return ClanResult<ClanReserve>.Fail(ClanErrorCode.BaseNotFound, ClanMessages.For(ClanErrorCode.BaseNotFound));
        }

        if (clan.Storage.Reserves.Count >= ClanRules.MaxReserves)
        {
            return ClanResult<ClanReserve>.Fail(ClanErrorCode.ReserveLimitReached, ClanMessages.For(ClanErrorCode.ReserveLimitReached));
        }

        if (!TryNormalizeNote(note, ClanRules.MaxNoteLength, out string normalizedNote))
        {
            return ClanResult<ClanReserve>.Fail(ClanErrorCode.InvalidParameter, "Комментарий к резерву слишком длинный.");
        }

        ClanStorageStack? stack = clan.Storage.FindStack(itemId);
        if (stack is null || stack.AvailableCount < count)
        {
            return stack is not null && stack.Count >= count
                ? ClanResult<ClanReserve>.Fail(ClanErrorCode.StorageReserved, ClanMessages.For(ClanErrorCode.StorageReserved))
                : ClanResult<ClanReserve>.Fail(ClanErrorCode.StorageNotEnough, ClanMessages.For(ClanErrorCode.StorageNotEnough));
        }

        long now = ClanRules.ClampTick(gameTick);
        var reserve = new ClanReserve
        {
            ReserveId = Math.Max(1L, clan.Storage.NextReserveId),
            BaseId = baseId.Trim(),
            ItemId = itemId,
            Count = count,
            ReservedByPlayerId = actorPlayerId,
            CreatedAtTick = now,
            Note = normalizedNote,
        };

        clan.Storage.NextReserveId = ClanRules.SafeAdd(clan.Storage.NextReserveId, 1L);
        stack.ReservedCount += count;
        clan.Storage.Reserves.Add(reserve);
        TouchTick(now);
        return ClanResult<ClanReserve>.Ok(reserve);
    }

    /// <summary>Снимает резерв склада (мастер, офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="reserveId">Идентификатор резерва.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult ReleaseReserve(int actorPlayerId, long clanId, long reserveId, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageStorage, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        ClanReserve? reserve = clan.Storage.FindReserve(reserveId);
        if (reserve is null)
        {
            return ClanMessages.Fail(ClanErrorCode.ReserveNotFound);
        }

        ClanStorageStack? stack = clan.Storage.FindStack(reserve.ItemId);
        if (stack is not null)
        {
            stack.ReservedCount = Math.Max(0, stack.ReservedCount - reserve.Count);
        }

        clan.Storage.Reserves.Remove(reserve);
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Регистрирует ссылку на общую базу/контейнер клана (мастер, офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="name">Название базы (2–48 символов).</param>
    /// <param name="kind">Тип базы.</param>
    /// <param name="containerRef">Стабильная ссылка на внешний контейнер (1–80 символов).</param>
    /// <param name="systemName">Система/место расположения (до 48 символов).</param>
    /// <param name="reservedSlots">Заявленные слоты под нужды клана (0..10000).</param>
    /// <param name="reservedWeightKg">Заявленный резерв веса, кг (0..1 000 000).</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult<ClanBaseRef> RegisterBase(
        int actorPlayerId,
        long clanId,
        string name,
        ClanBaseKind kind,
        string containerRef,
        string? systemName,
        int reservedSlots,
        double reservedWeightKg,
        long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageBases, out ClanState clan, out _);
        if (error is not null)
        {
            return ClanResult<ClanBaseRef>.Fail(error.Code, error.Message);
        }

        if (!ClanRules.TryNormalizeText(name, 2, 48, out string normalizedName))
        {
            return ClanResult<ClanBaseRef>.Fail(ClanErrorCode.BaseInvalid, "Название базы должно содержать от 2 до 48 символов.");
        }

        if (!Enum.IsDefined(kind))
        {
            return ClanResult<ClanBaseRef>.Fail(ClanErrorCode.BaseInvalid, "Неизвестный тип базы.");
        }

        if (!ClanRules.TryNormalizeText(containerRef, 1, 80, out string normalizedRef))
        {
            return ClanResult<ClanBaseRef>.Fail(ClanErrorCode.BaseInvalid, "Ссылка на контейнер базы пустая или слишком длинная.");
        }

        if (!TryNormalizeNote(systemName, 48, out string normalizedSystem))
        {
            return ClanResult<ClanBaseRef>.Fail(ClanErrorCode.BaseInvalid, "Название системы слишком длинное.");
        }

        if (reservedSlots < 0 || reservedSlots > 10000
            || !double.IsFinite(reservedWeightKg) || reservedWeightKg < 0.0 || reservedWeightKg > 1_000_000.0)
        {
            return ClanResult<ClanBaseRef>.Fail(ClanErrorCode.BaseInvalid, "Резерв слотов или веса базы вне допустимых границ.");
        }

        for (int i = 0; i < clan.Bases.Count; i++)
        {
            if (string.Equals(clan.Bases[i].ContainerRef, normalizedRef, StringComparison.Ordinal))
            {
                return ClanResult<ClanBaseRef>.Fail(
                    ClanErrorCode.BaseAlreadyRegistered,
                    ClanMessages.For(ClanErrorCode.BaseAlreadyRegistered));
            }
        }

        if (clan.Bases.Count >= ClanRules.MaxBases)
        {
            return ClanResult<ClanBaseRef>.Fail(ClanErrorCode.BaseLimitReached, ClanMessages.For(ClanErrorCode.BaseLimitReached));
        }

        long now = ClanRules.ClampTick(gameTick);
        long number = Math.Max(1L, clan.NextBaseId);
        var baseRef = new ClanBaseRef
        {
            BaseId = string.Create(CultureInfo.InvariantCulture, $"base-{number}"),
            Name = normalizedName,
            Kind = kind,
            ContainerRef = normalizedRef,
            SystemName = normalizedSystem,
            ReservedSlots = reservedSlots,
            ReservedWeightKg = reservedWeightKg,
            ClaimedAtTick = now,
        };

        clan.NextBaseId = ClanRules.SafeAdd(clan.NextBaseId, 1L);
        clan.Bases.Add(baseRef);
        TouchTick(now);
        return ClanResult<ClanBaseRef>.Ok(baseRef);
    }

    /// <summary>Снимает ссылку на базу, если она не используется резервами (мастер, офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="baseId">Идентификатор базы.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult UnregisterBase(int actorPlayerId, long clanId, string baseId, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.ManageBases, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        ClanBaseRef? baseRef = clan.FindBase(baseId);
        if (baseRef is null)
        {
            return ClanMessages.Fail(ClanErrorCode.BaseNotFound);
        }

        for (int i = 0; i < clan.Storage.Reserves.Count; i++)
        {
            if (string.Equals(clan.Storage.Reserves[i].BaseId, baseRef.BaseId, StringComparison.Ordinal))
            {
                return ClanMessages.Fail(ClanErrorCode.BaseInUse);
            }
        }

        clan.Bases.Remove(baseRef);
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    private static void AddResourceStock(ClanTreasury treasury, int itemId, long amount)
    {
        for (int i = 0; i < treasury.Resources.Count; i++)
        {
            ClanResourceStock stock = treasury.Resources[i];
            if (stock.ItemId == itemId)
            {
                stock.Amount = Math.Min(ClanRules.MaxResourceAmount, ClanRules.SafeAdd(stock.Amount, amount));
                return;
            }

            if (stock.ItemId > itemId)
            {
                treasury.Resources.Insert(i, new ClanResourceStock { ItemId = itemId, Amount = amount });
                return;
            }
        }

        treasury.Resources.Add(new ClanResourceStock { ItemId = itemId, Amount = amount });
    }

    private static bool TrySubtractResourceStock(ClanTreasury treasury, int itemId, long amount)
    {
        for (int i = 0; i < treasury.Resources.Count; i++)
        {
            ClanResourceStock stock = treasury.Resources[i];
            if (stock.ItemId != itemId)
            {
                continue;
            }

            if (stock.Amount < amount)
            {
                return false;
            }

            stock.Amount -= amount;
            if (stock.Amount <= 0L)
            {
                treasury.Resources.RemoveAt(i);
            }

            return true;
        }

        return false;
    }

    private static void UpsertUpgrade(ClanState clan, string upgradeId, int level)
    {
        int catalogIndex = ClanUpgradeCatalog.IndexOf(upgradeId);
        for (int i = 0; i < clan.Upgrades.Count; i++)
        {
            if (string.Equals(clan.Upgrades[i].UpgradeId, upgradeId, StringComparison.Ordinal))
            {
                clan.Upgrades[i].Level = level;
                return;
            }
        }

        var state = new ClanUpgradeState { UpgradeId = upgradeId, Level = level };
        int insertAt = clan.Upgrades.Count;
        for (int i = 0; i < clan.Upgrades.Count; i++)
        {
            if (ClanUpgradeCatalog.IndexOf(clan.Upgrades[i].UpgradeId) > catalogIndex)
            {
                insertAt = i;
                break;
            }
        }

        clan.Upgrades.Insert(insertAt, state);
    }
}
