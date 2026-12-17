using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Core.Gifting;

/// <summary>Сериализуемая запись ответного дара (очередь, коллекция).</summary>
public sealed class ReciprocalGiftSaveEntry
{
    /// <summary>Стабильный идентификатор дара.</summary>
    public ulong Id { get; set; }

    /// <summary>Идентификатор получателя.</summary>
    public ulong RecipientId { get; set; }

    /// <summary>Вид ответного дара.</summary>
    public ReciprocalGiftKind Kind { get; set; }

    /// <summary>Редкость.</summary>
    public ItemRarity Rarity { get; set; }

    /// <summary>Название.</summary>
    public string? Name { get; set; }

    /// <summary>Описание.</summary>
    public string? Description { get; set; }

    /// <summary>История коллекционного дара.</summary>
    public string? Story { get; set; }

    /// <summary>Свойство коллекционного дара (данные).</summary>
    public string? PropertyText { get; set; }

    /// <summary>Полезная нагрузка (рецепт, карта, слух, схема).</summary>
    public string? Payload { get; set; }

    /// <summary>Идентификатор предмета инвентаря или 0.</summary>
    public int ItemId { get; set; }

    /// <summary>Количество единиц.</summary>
    public int Quantity { get; set; }

    /// <summary>Качество 0…1000.</summary>
    public int QualityPermille { get; set; }

    /// <summary>Ценность, кредиты.</summary>
    public int ValueCredits { get; set; }

    /// <summary>Бонус к репутации, промилле.</summary>
    public int ReputationBonus { get; set; }

    /// <summary>Коллекционный ли дар.</summary>
    public bool IsCollectible { get; set; }

    /// <summary>Способ вручения.</summary>
    public ReciprocalGiftDelivery Delivery { get; set; }

    /// <summary>Игровая секунда создания.</summary>
    public long CreatedAtSecond { get; set; }

    /// <summary>Игровая секунда готовности к выдаче.</summary>
    public long ReadyAtSecond { get; set; }
}

/// <summary>Сериализуемая запись истории подарков получателя.</summary>
public sealed class GiftLedgerEventSaveEntry
{
    /// <summary>Игровая секунда события.</summary>
    public long Second { get; set; }

    /// <summary>Вид события.</summary>
    public GiftLedgerEventKind Kind { get; set; }

    /// <summary>Категория подарка (необязательно).</summary>
    public GiftCategory? Category { get; set; }

    /// <summary>Ценность, кредиты.</summary>
    public int ValueCredits { get; set; }

    /// <summary>Изменение репутации, промилле.</summary>
    public int ReputationDelta { get; set; }

    /// <summary>Текст события.</summary>
    public string? Text { get; set; }
}

/// <summary>Сериализуемая запись получателя в журнале подарков.</summary>
public sealed class GiftLedgerEntrySaveEntry
{
    /// <summary>Идентификатор получателя.</summary>
    public ulong RecipientId { get; set; }

    /// <summary>Имя получателя.</summary>
    public string? RecipientName { get; set; }

    /// <summary>Тип поселения.</summary>
    public SettlementKind Kind { get; set; }

    /// <summary>Технологический уровень.</summary>
    public SettlementTechLevel TechLevel { get; set; }

    /// <summary>Культура.</summary>
    public SettlementCulture Culture { get; set; }

    /// <summary>Экономика.</summary>
    public EconomyType Economy { get; set; }

    /// <summary>Биом.</summary>
    public PlanetType Biome { get; set; }

    /// <summary>Атмосфера.</summary>
    public GiftAtmosphere Atmosphere { get; set; }

    /// <summary>Религия.</summary>
    public GiftReligion Religion { get; set; }

    /// <summary>Базовое отношение.</summary>
    public SettlementDisposition Disposition { get; set; }

    /// <summary>Тип реакции.</summary>
    public SettlementReactionKind ReactionKind { get; set; }

    /// <summary>Руины.</summary>
    public bool IsRuin { get; set; }

    /// <summary>Орбитальная колония.</summary>
    public bool IsOrbital { get; set; }

    /// <summary>Название локальной соцсети.</summary>
    public string? SocialNetworkName { get; set; }

    /// <summary>Благодарность 0…1000.</summary>
    public int GratitudePermille { get; set; }

    /// <summary>Число принятых подарков.</summary>
    public int GiftsGiven { get; set; }

    /// <summary>Число оскорблений.</summary>
    public int OffenseCount { get; set; }

    /// <summary>Сколько ответных даров уже поставлено в очередь.</summary>
    public int ReciprocalsQueued { get; set; }

    /// <summary>Категория последнего вручённого подарка.</summary>
    public GiftCategory? LastGiftCategory { get; set; }

    /// <summary>Суммарная ценность принятых подарков.</summary>
    public int TotalOfferedValue { get; set; }

    /// <summary>Бюджет ответных даров, кредиты.</summary>
    public int ReciprocityBudgetCredits { get; set; }

    /// <summary>Последняя известная репутация.</summary>
    public int LastReputationPermille { get; set; }

    /// <summary>Последнее известное настроение.</summary>
    public int MoodPermille { get; set; }

    /// <summary>Щедрость 0…1000.</summary>
    public int GenerosityPermille { get; set; }

    /// <summary>Секунда первого подарка (−1 — не было).</summary>
    public long FirstGiftSecond { get; set; } = -1L;

    /// <summary>Секунда последнего подарка (−1 — не было).</summary>
    public long LastGiftSecond { get; set; } = -1L;

    /// <summary>Секунда последнего контакта.</summary>
    public long LastSeenSecond { get; set; }

    /// <summary>Секунда последнего визита (−1 — не было).</summary>
    public long LastVisitSecond { get; set; } = -1L;

    /// <summary>Секунда последней постановки в очередь (−1 — не было).</summary>
    public long LastQueuedSecond { get; set; } = -1L;

    /// <summary>Секунда последней выдачи (−1 — не было).</summary>
    public long LastReciprocalSecond { get; set; } = -1L;

    /// <summary>Очередь ответных даров.</summary>
    public List<ReciprocalGiftSaveEntry>? Pending { get; set; }

    /// <summary>История событий.</summary>
    public List<GiftLedgerEventSaveEntry>? History { get; set; }
}

/// <summary>Сериализуемые счётчики модуля подарков.</summary>
public sealed class GiftStatsSaveEntry
{
    /// <summary>Предложено подарков.</summary>
    public int GiftsOffered { get; set; }

    /// <summary>Принято подарков.</summary>
    public int GiftsAccepted { get; set; }

    /// <summary>Принято с восторгом.</summary>
    public int GiftsDelighted { get; set; }

    /// <summary>Принято с непониманием.</summary>
    public int GiftsAwkward { get; set; }

    /// <summary>Отклонено подарков.</summary>
    public int GiftsRefused { get; set; }

    /// <summary>Оскорблений.</summary>
    public int GiftsOffended { get; set; }

    /// <summary>Поставлено в очередь ответных даров.</summary>
    public int ReciprocalQueued { get; set; }

    /// <summary>Получено ответных даров.</summary>
    public int ReciprocalCollected { get; set; }

    /// <summary>Забыто получателей.</summary>
    public int MemoriesForgotten { get; set; }

    /// <summary>Сброшено памяти из-за отношений.</summary>
    public int RelationsWorsened { get; set; }

    /// <summary>Суммарное изменение репутации.</summary>
    public long ReputationEarned { get; set; }

    /// <summary>Суммарная ценность предложенных подарков.</summary>
    public long TotalGiftValueOffered { get; set; }

    /// <summary>Суммарная ценность полученных ответных даров.</summary>
    public long TotalReciprocalValueCollected { get; set; }
}

/// <summary>
/// Сохраняемое состояние модуля подарков (JSON schema 1, camelCase).
/// </summary>
/// <remarks>
/// <para>
/// Структурные повреждения (несовместимая версия схемы, отсутствие массивов
/// <c>recipients</c>/<c>collection</c>/<c>stats</c>, <c>null</c>-элементы, дублирующиеся
/// идентификаторы получателей или даров, неизвестные значения перечислений, пустой/битый JSON)
/// приводят к <see cref="InvalidDataException"/>; <see cref="TryFromJson"/> возвращает
/// <see langword="false"/> без исключения.
/// </para>
/// <para>
/// Числовые поля вне диапазонов и превышение лимитов записей/очереди/истории/коллекции
/// прижимаются/усекаются в <see cref="ToState"/> по правилам <see cref="ReciprocalGiftPolicy"/>.
/// </para>
/// </remarks>
public sealed class GiftSaveState
{
    /// <summary>Текущая версия схемы модуля.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид состояния.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Последняя обработанная игровая секунда.</summary>
    public long CurrentSecond { get; set; }

    /// <summary>Записи получателей (обязательны в JSON).</summary>
    public List<GiftLedgerEntrySaveEntry>? Recipients { get; set; }

    /// <summary>Коллекция полученных даров (обязательна в JSON).</summary>
    public List<ReciprocalGiftSaveEntry>? Collection { get; set; }

    /// <summary>Счётчики модуля (обязательны в JSON).</summary>
    public GiftStatsSaveEntry? Stats { get; set; }

    /// <summary>Создаёт сохраняемое состояние из рантайм-состояния.</summary>
    /// <param name="state">Рантайм-состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static GiftSaveState Capture(GiftState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var result = new GiftSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = state.WorldSeed,
            CurrentSecond = Math.Max(0L, state.CurrentSecond),
            Recipients = new List<GiftLedgerEntrySaveEntry>(),
            Collection = new List<ReciprocalGiftSaveEntry>(),
            Stats = new GiftStatsSaveEntry
            {
                GiftsOffered = state.Stats.GiftsOffered,
                GiftsAccepted = state.Stats.GiftsAccepted,
                GiftsDelighted = state.Stats.GiftsDelighted,
                GiftsAwkward = state.Stats.GiftsAwkward,
                GiftsRefused = state.Stats.GiftsRefused,
                GiftsOffended = state.Stats.GiftsOffended,
                ReciprocalQueued = state.Stats.ReciprocalQueued,
                ReciprocalCollected = state.Stats.ReciprocalCollected,
                MemoriesForgotten = state.Stats.MemoriesForgotten,
                RelationsWorsened = state.Stats.RelationsWorsened,
                ReputationEarned = state.Stats.ReputationEarned,
                TotalGiftValueOffered = state.Stats.TotalGiftValueOffered,
                TotalReciprocalValueCollected = state.Stats.TotalReciprocalValueCollected,
            },
        };

        if (state.Ledger is not null)
        {
            foreach (GiftLedgerEntry entry in state.Ledger.Entries)
            {
                result.Recipients.Add(ToSaveEntry(entry));
            }
        }

        if (state.Collection is not null)
        {
            for (int i = 0; i < state.Collection.Count; i++)
            {
                result.Collection.Add(ToSaveGift(state.Collection.Gifts[i]));
            }
        }

        return result;
    }

    /// <summary>Сериализует рантайм-состояние в JSON camelCase.</summary>
    /// <param name="state">Рантайм-состояние.</param>
    public static string ToJson(GiftState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Capture(state).ToJson();
    }

    /// <summary>Сериализует это состояние в JSON camelCase с проверкой структуры.</summary>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено.</exception>
    public string ToJson()
    {
        Validate();
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    public static GiftSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение подарков.");
        }

        GiftSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<GiftSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение подарков повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение подарков имеет неподдерживаемый формат.", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("Сохранение подарков не содержит состояния.");
        }

        state.Validate();
        return state;
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и валиден.</returns>
    public static bool TryFromJson(string? json, out GiftSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Проверяет структурную целостность состояния.</summary>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Несовместимая версия схемы сохранения подарков: {SchemaVersion}.");
        }

        if (Recipients == null || Collection == null || Stats == null)
        {
            throw new InvalidDataException(
                "Сохранение подарков должно содержать массивы recipients, collection и объект stats.");
        }

        var recipientIds = new HashSet<ulong>();
        for (int i = 0; i < Recipients.Count; i++)
        {
            GiftLedgerEntrySaveEntry? entry = Recipients[i];
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись получателя в сохранении подарков.");
            }

            ValidateRecipientEntry(entry);
            if (!recipientIds.Add(entry.RecipientId))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор получателя: {entry.RecipientId}.");
            }
        }

        var collectionIds = new HashSet<ulong>();
        for (int i = 0; i < Collection.Count; i++)
        {
            ReciprocalGiftSaveEntry? gift = Collection[i];
            if (gift == null)
            {
                throw new InvalidDataException("Пустая запись дара в коллекции подарков.");
            }

            ValidateGift(gift);
            if (!collectionIds.Add(gift.Id))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор дара в коллекции: {gift.Id}.");
            }
        }
    }

    /// <summary>Восстанавливает рантайм-состояние с клампами и лимитами политики.</summary>
    /// <param name="policy">Политика ответных даров; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено.</exception>
    public GiftState ToState(ReciprocalGiftPolicy? policy = null)
    {
        Validate();
        ReciprocalGiftPolicy effective = policy ?? ReciprocalGiftPolicy.Default;
        effective.Validate();
        var state = new GiftState
        {
            WorldSeed = WorldSeed,
            CurrentSecond = Math.Max(0L, CurrentSecond),
            Stats = new GiftStats
            {
                GiftsOffered = Stats!.GiftsOffered,
                GiftsAccepted = Stats.GiftsAccepted,
                GiftsDelighted = Stats.GiftsDelighted,
                GiftsAwkward = Stats.GiftsAwkward,
                GiftsRefused = Stats.GiftsRefused,
                GiftsOffended = Stats.GiftsOffended,
                ReciprocalQueued = Stats.ReciprocalQueued,
                ReciprocalCollected = Stats.ReciprocalCollected,
                MemoriesForgotten = Stats.MemoriesForgotten,
                RelationsWorsened = Stats.RelationsWorsened,
                ReputationEarned = Stats.ReputationEarned,
                TotalGiftValueOffered = Stats.TotalGiftValueOffered,
                TotalReciprocalValueCollected = Stats.TotalReciprocalValueCollected,
            },
        };

        for (int i = 0; i < Recipients!.Count; i++)
        {
            state.Ledger.Set(FromSaveEntry(Recipients[i]));
        }

        for (int i = 0; i < Collection!.Count; i++)
        {
            state.Collection.Add(FromSaveGift(Collection[i]), int.MaxValue);
        }

        state.Normalize(effective);
        return state;
    }

    private static void ValidateRecipientEntry(GiftLedgerEntrySaveEntry entry)
    {
        if (entry.RecipientId == 0UL)
        {
            throw new InvalidDataException("Идентификатор получателя в сохранении подарков равен нулю.");
        }

        RequireEnum(entry.Kind, nameof(entry.Kind));
        RequireEnum(entry.TechLevel, nameof(entry.TechLevel));
        RequireEnum(entry.Culture, nameof(entry.Culture));
        RequireEnum(entry.Economy, nameof(entry.Economy));
        RequireEnum(entry.Biome, nameof(entry.Biome));
        RequireEnum(entry.Atmosphere, nameof(entry.Atmosphere));
        RequireEnum(entry.Religion, nameof(entry.Religion));
        RequireEnum(entry.Disposition, nameof(entry.Disposition));
        RequireEnum(entry.ReactionKind, nameof(entry.ReactionKind));

        if (entry.Pending == null || entry.History == null)
        {
            throw new InvalidDataException("Запись получателя не содержит массивов pending или history.");
        }

        var pendingIds = new HashSet<ulong>();
        for (int i = 0; i < entry.Pending.Count; i++)
        {
            ReciprocalGiftSaveEntry? gift = entry.Pending[i];
            if (gift == null)
            {
                throw new InvalidDataException("Пустая запись дара в очереди получателя.");
            }

            ValidateGift(gift);
            if (!pendingIds.Add(gift.Id))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор дара в очереди: {gift.Id}.");
            }
        }

        for (int i = 0; i < entry.History.Count; i++)
        {
            GiftLedgerEventSaveEntry? item = entry.History[i];
            if (item == null)
            {
                throw new InvalidDataException("Пустая запись истории подарков получателя.");
            }

            RequireEnum(item.Kind, nameof(item.Kind));
            if (item.Category.HasValue)
            {
                RequireEnum(item.Category.Value, nameof(item.Category));
            }
        }

        if (entry.LastGiftCategory.HasValue)
        {
            RequireEnum(entry.LastGiftCategory.Value, nameof(entry.LastGiftCategory));
        }
    }

    private static void ValidateGift(ReciprocalGiftSaveEntry gift)
    {
        if (gift.Id == 0UL)
        {
            throw new InvalidDataException("Идентификатор дара в сохранении подарков равен нулю.");
        }

        RequireEnum(gift.Kind, nameof(gift.Kind));
        RequireEnum(gift.Rarity, nameof(gift.Rarity));
        RequireEnum(gift.Delivery, nameof(gift.Delivery));
    }

    private static void RequireEnum<T>(T value, string field)
        where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new InvalidDataException($"Недопустимое значение перечисления в поле {field}.");
        }
    }

    private static GiftLedgerEntrySaveEntry ToSaveEntry(GiftLedgerEntry entry)
    {
        var save = new GiftLedgerEntrySaveEntry
        {
            RecipientId = entry.RecipientId,
            RecipientName = entry.RecipientName,
            Kind = entry.Kind,
            TechLevel = entry.TechLevel,
            Culture = entry.Culture,
            Economy = entry.Economy,
            Biome = entry.Biome,
            Atmosphere = entry.Atmosphere,
            Religion = entry.Religion,
            Disposition = entry.Disposition,
            ReactionKind = entry.ReactionKind,
            IsRuin = entry.IsRuin,
            IsOrbital = entry.IsOrbital,
            SocialNetworkName = entry.SocialNetworkName,
            GratitudePermille = entry.GratitudePermille,
            GiftsGiven = entry.GiftsGiven,
            OffenseCount = entry.OffenseCount,
            ReciprocalsQueued = entry.ReciprocalsQueued,
            LastGiftCategory = entry.LastGiftCategory,
            TotalOfferedValue = entry.TotalOfferedValue,
            ReciprocityBudgetCredits = entry.ReciprocityBudgetCredits,
            LastReputationPermille = entry.LastReputationPermille,
            MoodPermille = entry.MoodPermille,
            GenerosityPermille = entry.GenerosityPermille,
            FirstGiftSecond = entry.FirstGiftSecond,
            LastGiftSecond = entry.LastGiftSecond,
            LastSeenSecond = entry.LastSeenSecond,
            LastVisitSecond = entry.LastVisitSecond,
            LastQueuedSecond = entry.LastQueuedSecond,
            LastReciprocalSecond = entry.LastReciprocalSecond,
            Pending = new List<ReciprocalGiftSaveEntry>(),
            History = new List<GiftLedgerEventSaveEntry>(),
        };
        if (entry.Pending is not null)
        {
            for (int i = 0; i < entry.Pending.Count; i++)
            {
                if (entry.Pending[i] is not null)
                {
                    save.Pending.Add(ToSaveGift(entry.Pending[i]));
                }
            }
        }

        if (entry.History is not null)
        {
            for (int i = 0; i < entry.History.Count; i++)
            {
                GiftLedgerEvent? item = entry.History[i];
                if (item is null)
                {
                    continue;
                }

                save.History.Add(new GiftLedgerEventSaveEntry
                {
                    Second = item.Second,
                    Kind = item.Kind,
                    Category = item.Category,
                    ValueCredits = item.ValueCredits,
                    ReputationDelta = item.ReputationDelta,
                    Text = item.Text,
                });
            }
        }

        return save;
    }

    private static GiftLedgerEntry FromSaveEntry(GiftLedgerEntrySaveEntry entry)
    {
        var result = new GiftLedgerEntry
        {
            RecipientId = entry.RecipientId,
            RecipientName = entry.RecipientName ?? string.Empty,
            Kind = entry.Kind,
            TechLevel = entry.TechLevel,
            Culture = entry.Culture,
            Economy = entry.Economy,
            Biome = entry.Biome,
            Atmosphere = entry.Atmosphere,
            Religion = entry.Religion,
            Disposition = entry.Disposition,
            ReactionKind = entry.ReactionKind,
            IsRuin = entry.IsRuin,
            IsOrbital = entry.IsOrbital,
            SocialNetworkName = entry.SocialNetworkName ?? string.Empty,
            GratitudePermille = entry.GratitudePermille,
            GiftsGiven = entry.GiftsGiven,
            OffenseCount = entry.OffenseCount,
            ReciprocalsQueued = entry.ReciprocalsQueued,
            LastGiftCategory = entry.LastGiftCategory,
            TotalOfferedValue = entry.TotalOfferedValue,
            ReciprocityBudgetCredits = entry.ReciprocityBudgetCredits,
            LastReputationPermille = entry.LastReputationPermille,
            MoodPermille = entry.MoodPermille,
            GenerosityPermille = entry.GenerosityPermille,
            FirstGiftSecond = entry.FirstGiftSecond,
            LastGiftSecond = entry.LastGiftSecond,
            LastSeenSecond = entry.LastSeenSecond,
            LastVisitSecond = entry.LastVisitSecond,
            LastQueuedSecond = entry.LastQueuedSecond,
            LastReciprocalSecond = entry.LastReciprocalSecond,
            Pending = new List<ReciprocalGift>(),
            History = new List<GiftLedgerEvent>(),
        };
        if (entry.Pending is not null)
        {
            for (int i = 0; i < entry.Pending.Count; i++)
            {
                if (entry.Pending[i] is not null)
                {
                    result.Pending.Add(FromSaveGift(entry.Pending[i]));
                }
            }
        }

        if (entry.History is not null)
        {
            for (int i = 0; i < entry.History.Count; i++)
            {
                GiftLedgerEventSaveEntry? item = entry.History[i];
                if (item is null)
                {
                    continue;
                }

                result.History.Add(new GiftLedgerEvent
                {
                    Second = item.Second,
                    Kind = item.Kind,
                    Category = item.Category,
                    ValueCredits = item.ValueCredits,
                    ReputationDelta = item.ReputationDelta,
                    Text = item.Text ?? string.Empty,
                });
            }
        }

        return result;
    }

    private static ReciprocalGiftSaveEntry ToSaveGift(ReciprocalGift gift)
    {
        return new ReciprocalGiftSaveEntry
        {
            Id = gift.Id,
            RecipientId = gift.RecipientId,
            Kind = gift.Kind,
            Rarity = gift.Rarity,
            Name = gift.Name,
            Description = gift.Description,
            Story = gift.Story,
            PropertyText = gift.PropertyText,
            Payload = gift.Payload,
            ItemId = gift.ItemId,
            Quantity = gift.Quantity,
            QualityPermille = gift.QualityPermille,
            ValueCredits = gift.ValueCredits,
            ReputationBonus = gift.ReputationBonus,
            IsCollectible = gift.IsCollectible,
            Delivery = gift.Delivery,
            CreatedAtSecond = gift.CreatedAtSecond,
            ReadyAtSecond = gift.ReadyAtSecond,
        };
    }

    private static ReciprocalGift FromSaveGift(ReciprocalGiftSaveEntry save)
    {
        return new ReciprocalGift
        {
            Id = save.Id,
            RecipientId = save.RecipientId,
            Kind = save.Kind,
            Rarity = save.Rarity,
            Name = save.Name ?? string.Empty,
            Description = save.Description ?? string.Empty,
            Story = save.Story ?? string.Empty,
            PropertyText = save.PropertyText ?? string.Empty,
            Payload = save.Payload ?? string.Empty,
            ItemId = save.ItemId,
            Quantity = save.Quantity,
            QualityPermille = save.QualityPermille,
            ValueCredits = save.ValueCredits,
            ReputationBonus = save.ReputationBonus,
            IsCollectible = save.IsCollectible,
            Delivery = save.Delivery,
            CreatedAtSecond = save.CreatedAtSecond,
            ReadyAtSecond = save.ReadyAtSecond,
        }.Clamped();
    }
}
