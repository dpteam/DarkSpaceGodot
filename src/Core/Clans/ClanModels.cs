using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Clans;

/// <summary>Участник клана с ролью, временем вступления и вкладом.</summary>
public sealed class ClanMember
{
    /// <summary>Идентификатор игрока (положительный).</summary>
    public int PlayerId { get; set; }

    /// <summary>Отображаемое имя игрока.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Роль в клане.</summary>
    public ClanRole Role { get; set; } = ClanRole.Novice;

    /// <summary>Игровой тик вступления в клан.</summary>
    public long JoinedAtTick { get; set; }

    /// <summary>Игровой тик последнего обновления присутствия.</summary>
    public long LastSeenTick { get; set; }

    /// <summary>Находится ли участник в сети.</summary>
    public bool IsOnline { get; set; }

    /// <summary>Суммарно внесено кредитов в казну.</summary>
    public long ContributedCredits { get; set; }

    /// <summary>Суммарно внесено единиц ресурсов в казну/цели/склад.</summary>
    public long ContributedItems { get; set; }

    /// <summary>Очки личного вклада участника.</summary>
    public long ContributionPoints { get; set; }

    internal ClanMember Clone() => new()
    {
        PlayerId = PlayerId,
        DisplayName = DisplayName,
        Role = Role,
        JoinedAtTick = JoinedAtTick,
        LastSeenTick = LastSeenTick,
        IsOnline = IsOnline,
        ContributedCredits = ContributedCredits,
        ContributedItems = ContributedItems,
        ContributionPoints = ContributionPoints,
    };
}

/// <summary>Приглашение игрока в клан.</summary>
public sealed class ClanInvite
{
    /// <summary>Локальный идентификатор приглашения внутри клана.</summary>
    public long InviteId { get; set; }

    /// <summary>Идентификатор приглашённого игрока.</summary>
    public int PlayerId { get; set; }

    /// <summary>Имя приглашённого игрока на момент приглашения.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Идентификатор игрока, выдавшего приглашение.</summary>
    public int IssuedByPlayerId { get; set; }

    /// <summary>Тик выдачи приглашения.</summary>
    public long IssuedAtTick { get; set; }

    /// <summary>Тик истечения приглашения (включительно с этого тика недействительно).</summary>
    public long ExpiresAtTick { get; set; }

    internal ClanInvite Clone() => new()
    {
        InviteId = InviteId,
        PlayerId = PlayerId,
        DisplayName = DisplayName,
        IssuedByPlayerId = IssuedByPlayerId,
        IssuedAtTick = IssuedAtTick,
        ExpiresAtTick = ExpiresAtTick,
    };
}

/// <summary>Заявка игрока на вступление в клан.</summary>
public sealed class ClanApplication
{
    /// <summary>Локальный идентификатор заявки внутри клана.</summary>
    public long ApplicationId { get; set; }

    /// <summary>Идентификатор заявителя.</summary>
    public int PlayerId { get; set; }

    /// <summary>Имя заявителя.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Сопроводительное сообщение заявки.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Тик подачи заявки.</summary>
    public long SubmittedAtTick { get; set; }

    /// <summary>Тик истечения заявки.</summary>
    public long ExpiresAtTick { get; set; }

    internal ClanApplication Clone() => new()
    {
        ApplicationId = ApplicationId,
        PlayerId = PlayerId,
        DisplayName = DisplayName,
        Message = Message,
        SubmittedAtTick = SubmittedAtTick,
        ExpiresAtTick = ExpiresAtTick,
    };
}

/// <summary>Запас одного ресурса в казне или на складе.</summary>
public sealed class ClanResourceStock
{
    /// <summary>Идентификатор предмета/ресурса (неотрицательный).</summary>
    public int ItemId { get; set; }

    /// <summary>Количество единиц.</summary>
    public long Amount { get; set; }

    internal ClanResourceStock Clone() => new()
    {
        ItemId = ItemId,
        Amount = Amount,
    };
}

/// <summary>Запись журнала операций клановой казны.</summary>
public sealed class ClanTreasuryEntry
{
    /// <summary>Идентификатор записи журнала.</summary>
    public long EntryId { get; set; }

    /// <summary>Игровой тик операции.</summary>
    public long Tick { get; set; }

    /// <summary>Игрок, инициировавший операцию.</summary>
    public int ActorPlayerId { get; set; }

    /// <summary>Тип операции.</summary>
    public ClanTransactionKind Kind { get; set; }

    /// <summary>Изменение кредитов (может быть отрицательным).</summary>
    public long CreditsDelta { get; set; }

    /// <summary>Идентификатор ресурса или −1, если операция только по кредитам.</summary>
    public int ItemId { get; set; } = -1;

    /// <summary>Изменение количества ресурса (может быть отрицательным).</summary>
    public long ResourceDelta { get; set; }

    /// <summary>Комментарий к операции.</summary>
    public string Note { get; set; } = string.Empty;

    internal ClanTreasuryEntry Clone() => new()
    {
        EntryId = EntryId,
        Tick = Tick,
        ActorPlayerId = ActorPlayerId,
        Kind = Kind,
        CreditsDelta = CreditsDelta,
        ItemId = ItemId,
        ResourceDelta = ResourceDelta,
        Note = Note,
    };
}

/// <summary>Клановая казна: кредиты, ресурсы и журнал операций.</summary>
public sealed class ClanTreasury
{
    /// <summary>Кредиты в казне.</summary>
    public long Credits { get; set; }

    /// <summary>Ресурсы в казне, отсортированные по <see cref="ClanResourceStock.ItemId"/>.</summary>
    public List<ClanResourceStock> Resources { get; set; } = new();

    /// <summary>Журнал операций от старых к новым (хранятся последние записи).</summary>
    public List<ClanTreasuryEntry> Journal { get; set; } = new();

    /// <summary>Следующий идентификатор записи журнала.</summary>
    public long NextEntryId { get; set; } = 1;

    /// <summary>Возвращает количество ресурса в казне или 0.</summary>
    /// <param name="itemId">Идентификатор ресурса.</param>
    public long GetResourceAmount(int itemId)
    {
        for (int i = 0; i < Resources.Count; i++)
        {
            if (Resources[i].ItemId == itemId)
            {
                return Resources[i].Amount;
            }
        }

        return 0L;
    }

    internal ClanTreasury Clone()
    {
        var copy = new ClanTreasury
        {
            Credits = Credits,
            NextEntryId = NextEntryId,
        };

        for (int i = 0; i < Resources.Count; i++)
        {
            copy.Resources.Add(Resources[i].Clone());
        }

        for (int i = 0; i < Journal.Count; i++)
        {
            copy.Journal.Add(Journal[i].Clone());
        }

        return copy;
    }
}

/// <summary>Стак предметов на общем складе клана (совместим по смыслу с слотом контейнера инвентаря).</summary>
public sealed class ClanStorageStack
{
    /// <summary>Идентификатор предмета.</summary>
    public int ItemId { get; set; }

    /// <summary>Всего единиц на складе.</summary>
    public int Count { get; set; }

    /// <summary>Сколько единиц зарезервировано под базы/задачи.</summary>
    public int ReservedCount { get; set; }

    /// <summary>Вес одной единицы, кг (0 — вес не учитывается для этого стака).</summary>
    public double UnitWeightKg { get; set; }

    /// <summary>Доступное для выдачи количество (за вычетом резерва).</summary>
    [JsonIgnore]
    public int AvailableCount => Math.Max(0, Count - ReservedCount);

    internal ClanStorageStack Clone() => new()
    {
        ItemId = ItemId,
        Count = Count,
        ReservedCount = ReservedCount,
        UnitWeightKg = UnitWeightKg,
    };
}

/// <summary>Ссылка на общую базу/контейнер клана (совместима с идеей слота и веса <c>ItemContainer</c>).</summary>
public sealed class ClanBaseRef
{
    /// <summary>Идентификатор базы внутри клана (например, <c>base-1</c>).</summary>
    public string BaseId { get; set; } = string.Empty;

    /// <summary>Название базы.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Тип базы.</summary>
    public ClanBaseKind Kind { get; set; }

    /// <summary>Стабильная ссылка на внешний контейнер/объект (не является жёсткой зависимостью от инвентаря).</summary>
    public string ContainerRef { get; set; } = string.Empty;

    /// <summary>Система/станция/планета расположения.</summary>
    public string SystemName { get; set; } = string.Empty;

    /// <summary>Заявленное число слотов, выделенных под нужды клана.</summary>
    public int ReservedSlots { get; set; }

    /// <summary>Заявленный резерв веса, кг.</summary>
    public double ReservedWeightKg { get; set; }

    /// <summary>Тик регистрации базы.</summary>
    public long ClaimedAtTick { get; set; }

    internal ClanBaseRef Clone() => new()
    {
        BaseId = BaseId,
        Name = Name,
        Kind = Kind,
        ContainerRef = ContainerRef,
        SystemName = SystemName,
        ReservedSlots = ReservedSlots,
        ReservedWeightKg = ReservedWeightKg,
        ClaimedAtTick = ClaimedAtTick,
    };
}

/// <summary>Резерв части предметов на общем складе под базу или задачу.</summary>
public sealed class ClanReserve
{
    /// <summary>Идентификатор резерва.</summary>
    public long ReserveId { get; set; }

    /// <summary>Идентификатор базы, под которую создан резерв.</summary>
    public string BaseId { get; set; } = string.Empty;

    /// <summary>Идентификатор предмета.</summary>
    public int ItemId { get; set; }

    /// <summary>Зарезервированное количество.</summary>
    public int Count { get; set; }

    /// <summary>Игрок, создавший резерв.</summary>
    public int ReservedByPlayerId { get; set; }

    /// <summary>Тик создания резерва.</summary>
    public long CreatedAtTick { get; set; }

    /// <summary>Комментарий к резерву.</summary>
    public string Note { get; set; } = string.Empty;

    internal ClanReserve Clone() => new()
    {
        ReserveId = ReserveId,
        BaseId = BaseId,
        ItemId = ItemId,
        Count = Count,
        ReservedByPlayerId = ReservedByPlayerId,
        CreatedAtTick = CreatedAtTick,
        Note = Note,
    };
}

/// <summary>Общий склад клана: стаки, резервы и ссылки на базы.</summary>
public sealed class ClanStorage
{
    /// <summary>Стаки на складе.</summary>
    public List<ClanStorageStack> Stacks { get; set; } = new();

    /// <summary>Активные резервы.</summary>
    public List<ClanReserve> Reserves { get; set; } = new();

    /// <summary>Следующий идентификатор резерва.</summary>
    public long NextReserveId { get; set; } = 1;

    /// <summary>Возвращает стак по идентификатору предмета или <see langword="null"/>.</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    public ClanStorageStack? FindStack(int itemId)
    {
        for (int i = 0; i < Stacks.Count; i++)
        {
            if (Stacks[i].ItemId == itemId)
            {
                return Stacks[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает резерв по идентификатору или <see langword="null"/>.</summary>
    /// <param name="reserveId">Идентификатор резерва.</param>
    public ClanReserve? FindReserve(long reserveId)
    {
        for (int i = 0; i < Reserves.Count; i++)
        {
            if (Reserves[i].ReserveId == reserveId)
            {
                return Reserves[i];
            }
        }

        return null;
    }

    internal ClanStorage Clone()
    {
        var copy = new ClanStorage { NextReserveId = NextReserveId };
        for (int i = 0; i < Stacks.Count; i++)
        {
            copy.Stacks.Add(Stacks[i].Clone());
        }

        for (int i = 0; i < Reserves.Count; i++)
        {
            copy.Reserves.Add(Reserves[i].Clone());
        }

        return copy;
    }
}

/// <summary>Общая цель или проект клана (кредиты, ресурс или открытия).</summary>
public sealed class ClanGoal
{
    /// <summary>Идентификатор цели внутри клана.</summary>
    public long Id { get; set; }

    /// <summary>Название цели.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Описание цели.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Вид цели.</summary>
    public ClanGoalKind Kind { get; set; }

    /// <summary>Идентификатор ресурса для <see cref="ClanGoalKind.Resource"/> или −1.</summary>
    public int ItemId { get; set; } = -1;

    /// <summary>Целевое количество.</summary>
    public long TargetAmount { get; set; }

    /// <summary>Текущий прогресс.</summary>
    public long CurrentAmount { get; set; }

    /// <summary>Награда кредитами в казну при завершении.</summary>
    public long RewardCredits { get; set; }

    /// <summary>Награда очками клана при завершении.</summary>
    public long RewardPoints { get; set; }

    /// <summary>Игрок, создавший цель.</summary>
    public int CreatedByPlayerId { get; set; }

    /// <summary>Тик создания цели.</summary>
    public long CreatedAtTick { get; set; }

    /// <summary>Завершена ли цель.</summary>
    public bool IsCompleted { get; set; }

    /// <summary>Тик завершения цели (0, если ещё не завершена).</summary>
    public long CompletedAtTick { get; set; }

    /// <summary>Остаток до завершения цели.</summary>
    [JsonIgnore]
    public long RemainingAmount => Math.Max(0L, TargetAmount - CurrentAmount);

    internal ClanGoal Clone() => new()
    {
        Id = Id,
        Title = Title,
        Description = Description,
        Kind = Kind,
        ItemId = ItemId,
        TargetAmount = TargetAmount,
        CurrentAmount = CurrentAmount,
        RewardCredits = RewardCredits,
        RewardPoints = RewardPoints,
        CreatedByPlayerId = CreatedByPlayerId,
        CreatedAtTick = CreatedAtTick,
        IsCompleted = IsCompleted,
        CompletedAtTick = CompletedAtTick,
    };
}

/// <summary>Купленный уровень улучшения клана.</summary>
public sealed class ClanUpgradeState
{
    /// <summary>Идентификатор улучшения из каталога.</summary>
    public string UpgradeId { get; set; } = string.Empty;

    /// <summary>Текущий уровень (1..MaxLevel).</summary>
    public int Level { get; set; }

    internal ClanUpgradeState Clone() => new()
    {
        UpgradeId = UpgradeId,
        Level = Level,
    };
}

/// <summary>Клановая сходка: объявление, расписание, счёт и награда.</summary>
public sealed class ClanMeeting
{
    /// <summary>Идентификатор сходки внутри клана.</summary>
    public long Id { get; set; }

    /// <summary>Название сходки.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Описание сходки.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Место проведения (станция/система/борт).</summary>
    public string Location { get; set; } = string.Empty;

    /// <summary>Тик запланированного начала.</summary>
    public long ScheduledAtTick { get; set; }

    /// <summary>Тик запланированного окончания.</summary>
    public long EndsAtTick { get; set; }

    /// <summary>Статус сходки.</summary>
    public ClanMeetingStatus Status { get; set; }

    /// <summary>Итоговый счёт/результат сходки.</summary>
    public long Score { get; set; }

    /// <summary>Награда кредитами в казну при завершении.</summary>
    public long RewardCredits { get; set; }

    /// <summary>Награда очками клана при завершении.</summary>
    public long RewardPoints { get; set; }

    /// <summary>Игрок, объявивший сходку.</summary>
    public int CreatedByPlayerId { get; set; }

    /// <summary>Тик объявления сходки.</summary>
    public long CreatedAtTick { get; set; }

    /// <summary>Тик завершения/отмены/истечения.</summary>
    public long FinishedAtTick { get; set; }

    internal ClanMeeting Clone() => new()
    {
        Id = Id,
        Title = Title,
        Description = Description,
        Location = Location,
        ScheduledAtTick = ScheduledAtTick,
        EndsAtTick = EndsAtTick,
        Status = Status,
        Score = Score,
        RewardCredits = RewardCredits,
        RewardPoints = RewardPoints,
        CreatedByPlayerId = CreatedByPlayerId,
        CreatedAtTick = CreatedAtTick,
        FinishedAtTick = FinishedAtTick,
    };
}

/// <summary>Сообщение истории кланового чата.</summary>
public sealed class ClanChatEntry
{
    /// <summary>Идентификатор сообщения.</summary>
    public long Id { get; set; }

    /// <summary>Идентификатор автора.</summary>
    public int AuthorPlayerId { get; set; }

    /// <summary>Имя автора на момент отправки.</summary>
    public string AuthorName { get; set; } = string.Empty;

    /// <summary>Игровой тик отправки.</summary>
    public long Tick { get; set; }

    /// <summary>Текст сообщения.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Является ли запись системной (например, служебной).</summary>
    public bool IsSystem { get; set; }

    internal ClanChatEntry Clone() => new()
    {
        Id = Id,
        AuthorPlayerId = AuthorPlayerId,
        AuthorName = AuthorName,
        Tick = Tick,
        Text = Text,
        IsSystem = IsSystem,
    };
}
