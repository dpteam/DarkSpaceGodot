using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Romance;

/// <summary>Описание «сердечного» поручения.</summary>
public sealed class RomanceQuestDefinition
{
    /// <summary>Вид.</summary>
    public RomanceQuestKind Kind { get; init; }

    /// <summary>Название.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Минимальная стадия.</summary>
    public RomanceStage MinStage { get; init; }

    /// <summary>Сложность 0…100.</summary>
    public int Difficulty { get; init; }

    /// <summary>Нужная категория подарка, если есть.</summary>
    public RomanceGiftKind? RequiredGift { get; init; }

    /// <summary>Нужное место, если есть.</summary>
    public RomanceVenueKind? RequiredVenue { get; init; }

    /// <summary>Нужное занятие, если есть.</summary>
    public RomanceActivityKind? RequiredActivity { get; init; }

    /// <summary>Награда за выполнение.</summary>
    public RomanceStatDelta Reward { get; init; } = new();

    /// <summary>Текст награды.</summary>
    public string RewardText { get; init; } = string.Empty;
}

/// <summary>Каталог «сердечных» поручений.</summary>
public static class RomanceQuestCatalog
{
    private static readonly RomanceQuestDefinition[] Definitions =
    {
        new()
        {
            Kind = RomanceQuestKind.GiftHunt,
            Title = "Особый подарок",
            Description = "найти вещь, которая понравится именно этому человеку",
            MinStage = RomanceStage.Acquaintance,
            Difficulty = 40,
            Reward = new RomanceStatDelta { Affection = 45, Trust = 20, Attachment = 15 },
            RewardText = "подарок найден и принят с теплом",
        },
        new()
        {
            Kind = RomanceQuestKind.Dinner,
            Title = "Тихий ужин",
            Description = "организовать совместный ужин без лишних глаз",
            MinStage = RomanceStage.Flirting,
            Difficulty = 30,
            RequiredActivity = RomanceActivityKind.Meal,
            Reward = new RomanceStatDelta { Attachment = 30, Trust = 20, Affection = 11 },
            RewardText = "ужин прошёл спокойно и по-домашнему",
        },
        new()
        {
            Kind = RomanceQuestKind.Rescue,
            Title = "Не оставить одного",
            Description = "помочь в опасной ситуации, когда страшно и нужен кто-то рядом",
            MinStage = RomanceStage.Dating,
            Difficulty = 70,
            Reward = new RomanceStatDelta { Trust = 80, Respect = 60, Affection = 30 },
            RewardText = "помощь запомнилась надолго",
        },
        new()
        {
            Kind = RomanceQuestKind.Secret,
            Title = "Общий секрет",
            Description = "сохранить личное, не вынеся его на всеобщее обозрение",
            MinStage = RomanceStage.Dating,
            Difficulty = 50,
            Reward = new RomanceStatDelta { Trust = 70, Attachment = 20 },
            RewardText = "секрет остался между вами",
        },
        new()
        {
            Kind = RomanceQuestKind.Blessing,
            Title = "Благословение",
            Description = "получить разрешение или обряд по обычаям веры",
            MinStage = RomanceStage.Couple,
            Difficulty = 55,
            RequiredVenue = RomanceVenueKind.Temple,
            Reward = new RomanceStatDelta { Respect = 40, Trust = 40, Attachment = 25 },
            RewardText = "обряд совершён, слово дано",
        },
    };

    /// <summary>Все поручения.</summary>
    public static IReadOnlyList<RomanceQuestDefinition> All => Definitions;

    /// <summary>Возвращает описание поручения.</summary>
    /// <param name="kind">Вид.</param>
    public static RomanceQuestDefinition Get(RomanceQuestKind kind)
    {
        int index = (int)kind;
        return index >= 0 && index < Definitions.Length ? Definitions[index] : Definitions[0];
    }
}

/// <summary>Активное «сердечное» поручение.</summary>
public sealed class RomanceQuest
{
    /// <summary>Вид.</summary>
    public RomanceQuestKind Kind { get; set; }

    /// <summary>Название.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Описание.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Имя адресата.</summary>
    public string TargetName { get; set; } = string.Empty;

    /// <summary>Игровая секунда создания.</summary>
    public long CreatedSecond { get; set; }

    /// <summary>Сид поручения.</summary>
    public ulong Seed { get; set; }

    /// <summary>Сложность 0…100.</summary>
    public int Difficulty { get; set; }

    /// <summary>Прогресс 0…100.</summary>
    public int Progress { get; set; }

    /// <summary>Поручение выполнено.</summary>
    public bool IsComplete { get; set; }

    /// <summary>Копия поручения.</summary>
    public RomanceQuest Clone() => new()
    {
        Kind = Kind,
        Title = Title,
        Description = Description,
        TargetName = TargetName,
        CreatedSecond = CreatedSecond,
        Seed = Seed,
        Difficulty = Difficulty,
        Progress = Progress,
        IsComplete = IsComplete,
    };

    /// <summary>Нормализует поручение.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(Kind))
        {
            Kind = RomanceQuestKind.GiftHunt;
        }

        Title = RomanceJson.NormalizeText(Title, 64);
        Description = RomanceJson.NormalizeText(Description, RomanceJson.MaxLineLength);
        TargetName = RomanceJson.NormalizeText(TargetName, 48);
        if (TargetName.Length == 0)
        {
            TargetName = "Незнакомец";
        }

        CreatedSecond = Math.Max(0L, CreatedSecond);
        Difficulty = RomanceJson.Clamp(Difficulty, 0, 100);
        Progress = RomanceJson.Clamp(Progress, 0, 100);
        if (Progress >= 100)
        {
            IsComplete = true;
        }

        if (IsComplete)
        {
            Progress = 100;
        }
    }
}

/// <summary>Результат выполнения поручения.</summary>
public sealed class RomanceQuestResult
{
    /// <summary>Поручение выполнено.</summary>
    public bool Completed { get; set; }

    /// <summary>Применённые дельты.</summary>
    public RomanceStatDelta Deltas { get; set; } = new();

    /// <summary>Текст результата.</summary>
    public string Text { get; set; } = string.Empty;
}

/// <summary>Создание и выполнение «сердечных» поручений.</summary>
public static class RomanceQuestService
{
    /// <summary>Создаёт поручение по профилю, стадии и сиду.</summary>
    /// <param name="profile">Профиль адресата.</param>
    /// <param name="relationship">Отношения.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns>Новое поручение.</returns>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static RomanceQuest Create(RomanceProfile profile, RomanceRelationship relationship, long second)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(relationship);
        profile.Normalize();
        relationship.Normalize();
        ulong seed = RomanceSeeds.For(
            relationship.Seed == 0UL ? 1UL : relationship.Seed,
            RomanceSeedPurpose.Quest,
            RomanceSeeds.Pair(relationship.OwnerId, relationship.TargetId),
            second,
            (int)relationship.Stage);
        RomanceQuestKind kind = ChooseKind(profile, relationship, seed);
        RomanceQuestDefinition definition = RomanceQuestCatalog.Get(kind);
        var quest = new RomanceQuest
        {
            Kind = kind,
            Title = definition.Title,
            Description = definition.Description,
            TargetName = profile.Name,
            CreatedSecond = Math.Max(0L, second),
            Seed = seed,
            Difficulty = RomanceJson.Clamp(
                definition.Difficulty + (profile.Reservedness - 50) / 5,
                0,
                100),
        };
        quest.Normalize();
        return quest;
    }

    /// <summary>Добавляет прогресс поручению.</summary>
    /// <param name="quest">Поручение.</param>
    /// <param name="amount">Сколько добавить 0…100.</param>
    /// <returns>Истина, если поручение стало выполненным.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="quest"/> равен <see langword="null"/>.</exception>
    public static bool Advance(RomanceQuest quest, int amount)
    {
        ArgumentNullException.ThrowIfNull(quest);
        if (quest.IsComplete)
        {
            return true;
        }

        quest.Progress = RomanceJson.Clamp(quest.Progress + RomanceJson.Clamp(amount, 0, 100), 0, 100);
        if (quest.Progress >= 100)
        {
            quest.IsComplete = true;
        }

        return quest.IsComplete;
    }

    /// <summary>Завершает поручение и применяет награду.</summary>
    /// <param name="quest">Поручение.</param>
    /// <param name="relationship">Отношения.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns>Результат с дельтами.</returns>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static RomanceQuestResult Complete(
        RomanceQuest quest,
        RomanceRelationship relationship,
        long second)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(relationship);
        if (!quest.IsComplete)
        {
            return new RomanceQuestResult { Completed = false, Text = "поручение ещё не выполнено" };
        }

        RomanceQuestDefinition definition = RomanceQuestCatalog.Get(quest.Kind);
        RomanceStatDelta delta = definition.Reward.Clone();
        var result = new RomanceQuestResult
        {
            Completed = true,
            Deltas = relationship.Stats.Apply(delta),
            Text = definition.RewardText,
        };
        relationship.RefreshStage();
        relationship.AddHistory(
            RomanceSource.Action,
            null,
            second,
            $"поручение: {definition.Title}");
        return result;
    }

    private static RomanceQuestKind ChooseKind(RomanceProfile profile, RomanceRelationship relationship, ulong seed)
    {
        if (profile.Faith is RomanceFaithKind.ArchitectOrthodox or RomanceFaithKind.Keeper
            && relationship.Stage >= RomanceStage.Couple)
        {
            return RomanceQuestKind.Blessing;
        }

        if (relationship.Stage >= RomanceStage.Dating)
        {
            int roll = RomanceSeeds.Range(seed, 0, 100);
            if (profile.Faith == RomanceFaithKind.Sectant)
            {
                return roll < 55 ? RomanceQuestKind.Secret : RomanceQuestKind.Rescue;
            }

            return roll < 40 ? RomanceQuestKind.Rescue : roll < 75 ? RomanceQuestKind.Secret : RomanceQuestKind.Dinner;
        }

        return profile.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Greed) >= 60
            ? RomanceQuestKind.GiftHunt
            : RomanceQuestKind.Dinner;
    }
}
