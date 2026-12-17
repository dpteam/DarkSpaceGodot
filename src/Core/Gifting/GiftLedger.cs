using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Core.Gifting;

/// <summary>Короткая запись истории подарков и ответных даров одного получателя.</summary>
public sealed class GiftLedgerEvent
{
    /// <summary>Игровая секунда события.</summary>
    public long Second { get; set; }

    /// <summary>Вид события.</summary>
    public GiftLedgerEventKind Kind { get; set; }

    /// <summary>Категория подарка (для событий вручения; может быть <see langword="null"/>).</summary>
    public GiftCategory? Category { get; set; }

    /// <summary>Ценность подарка или ответного дара, кредиты.</summary>
    public int ValueCredits { get; set; }

    /// <summary>Изменение репутации, промилле.</summary>
    public int ReputationDelta { get; set; }

    /// <summary>Текст события для журнала/дневника.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Возвращает копию записи.</summary>
    public GiftLedgerEvent Clone() => new()
    {
        Second = Second,
        Kind = Kind,
        Category = Category,
        ValueCredits = ValueCredits,
        ReputationDelta = ReputationDelta,
        Text = Text,
    };

    /// <summary>Нормализует запись: клампы чисел и обрезка текста.</summary>
    public void Normalize()
    {
        Second = Math.Max(0L, Second);
        if (!Enum.IsDefined(Kind))
        {
            Kind = GiftLedgerEventKind.Offered;
        }

        if (Category.HasValue && !Enum.IsDefined(Category.Value))
        {
            Category = null;
        }

        ValueCredits = Math.Clamp(ValueCredits, 0, GiftItem.MaxBaseValueCredits);
        ReputationDelta = Math.Clamp(ReputationDelta, -1000, 1000);
        Text = GiftItem.NormalizeText(Text, 300);
    }
}

/// <summary>
/// Память одного получателя: благодарность, бюджет ответных даров, очередь даров,
/// история событий и последние параметры отношений.
/// </summary>
public sealed class GiftLedgerEntry
{
    /// <summary>Идентификатор получателя.</summary>
    public ulong RecipientId { get; set; }

    /// <summary>Имя получателя на момент последнего контакта.</summary>
    public string RecipientName { get; set; } = string.Empty;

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

    /// <summary>Базовое отношение местных.</summary>
    public SettlementDisposition Disposition { get; set; }

    /// <summary>Тип реакции местных.</summary>
    public SettlementReactionKind ReactionKind { get; set; }

    /// <summary>Руины ли это.</summary>
    public bool IsRuin { get; set; }

    /// <summary>Орбитальная ли колония.</summary>
    public bool IsOrbital { get; set; }

    /// <summary>Название локальной соцсети.</summary>
    public string SocialNetworkName { get; set; } = string.Empty;

    /// <summary>Накопленная благодарность 0…1000 промилле.</summary>
    public int GratitudePermille { get; set; }

    /// <summary>Число принятых (включая восторг и непонимание) подарков.</summary>
    public int GiftsGiven { get; set; }

    /// <summary>Число подарков, сочтённых оскорблением.</summary>
    public int OffenseCount { get; set; }

    /// <summary>Сколько ответных даров уже поставлено в очередь (номер следующего броска).</summary>
    public int ReciprocalsQueued { get; set; }

    /// <summary>Категория последнего вручённого подарка (для генератора ответного дара).</summary>
    public GiftCategory? LastGiftCategory { get; set; }

    /// <summary>Суммарная эффективная ценность принятых подарков, кредиты.</summary>
    public int TotalOfferedValue { get; set; }

    /// <summary>Накопленный бюджет ответных даров, кредиты.</summary>
    public int ReciprocityBudgetCredits { get; set; }

    /// <summary>Последняя известная репутация у получателя, промилле.</summary>
    public int LastReputationPermille { get; set; }

    /// <summary>Последнее известное настроение получателя, промилле.</summary>
    public int MoodPermille { get; set; }

    /// <summary>Щедрость получателя 0…1000.</summary>
    public int GenerosityPermille { get; set; } = 500;

    /// <summary>Игровая секунда первого подарка (−1 — ещё не было).</summary>
    public long FirstGiftSecond { get; set; } = -1L;

    /// <summary>Игровая секунда последнего подарка (−1 — ещё не было).</summary>
    public long LastGiftSecond { get; set; } = -1L;

    /// <summary>Игровая секунда последнего контакта/визита.</summary>
    public long LastSeenSecond { get; set; }

    /// <summary>Игровая секунда последнего визита с выдачей/проверкой даров.</summary>
    public long LastVisitSecond { get; set; } = -1L;

    /// <summary>Игровая секунда последней постановки ответного дара в очередь (−1 — не было).</summary>
    public long LastQueuedSecond { get; set; } = -1L;

    /// <summary>Игровая секунда последней выдачи ответного дара (−1 — не было).</summary>
    public long LastReciprocalSecond { get; set; } = -1L;

    /// <summary>Очередь ответных даров, ожидающих визита/возвращения.</summary>
    public List<ReciprocalGift> Pending { get; set; } = new();

    /// <summary>История событий (ограничена политикой).</summary>
    public List<GiftLedgerEvent> History { get; set; } = new();

    /// <summary>Восстанавливает контекст получателя из сохранённых полей.</summary>
    public GiftRecipient ToRecipient()
    {
        return new GiftRecipient
        {
            RecipientId = RecipientId,
            Name = RecipientName,
            Kind = Kind,
            TechLevel = TechLevel,
            Culture = Culture,
            Economy = Economy,
            Biome = Biome,
            Atmosphere = Atmosphere,
            Religion = Religion,
            Disposition = Disposition,
            ReactionKind = ReactionKind,
            IsRuin = IsRuin,
            IsOrbital = IsOrbital,
            SocialNetworkName = SocialNetworkName,
            ReputationPermille = LastReputationPermille,
            MoodPermille = MoodPermille,
            GenerosityPermille = GenerosityPermille,
        }.Clamped();
    }

    /// <summary>Обновляет сохранённые параметры получателя из актуального контекста.</summary>
    /// <param name="recipient">Актуальный получатель.</param>
    public void ApplyRecipient(GiftRecipient recipient)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        GiftRecipient clamped = recipient.Clamped();
        RecipientName = clamped.Name;
        Kind = clamped.Kind;
        TechLevel = clamped.TechLevel;
        Culture = clamped.Culture;
        Economy = clamped.Economy;
        Biome = clamped.Biome;
        Atmosphere = clamped.Atmosphere;
        Religion = clamped.Religion;
        Disposition = clamped.Disposition;
        ReactionKind = clamped.ReactionKind;
        IsRuin = clamped.IsRuin;
        IsOrbital = clamped.IsOrbital;
        SocialNetworkName = clamped.SocialNetworkName;
        MoodPermille = clamped.MoodPermille;
        GenerosityPermille = clamped.GenerosityPermille;
        LastReputationPermille = clamped.ReputationPermille;
    }

    /// <summary>Добавляет событие в историю с ограничением длины.</summary>
    /// <param name="ledgerEvent">Событие.</param>
    /// <param name="maxHistory">Максимум записей истории.</param>
    public void AddEvent(GiftLedgerEvent ledgerEvent, int maxHistory)
    {
        ArgumentNullException.ThrowIfNull(ledgerEvent);
        ledgerEvent.Normalize();
        History ??= new List<GiftLedgerEvent>();
        History.Add(ledgerEvent);
        int limit = Math.Max(0, maxHistory);
        while (History.Count > limit)
        {
            History.RemoveAt(0);
        }
    }

    /// <summary>Сбрасывает память о подарках и очередь, добавляя событие в историю.</summary>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="kind">Вид события (<see cref="GiftLedgerEventKind.Forgotten"/> или <see cref="GiftLedgerEventKind.RelationsWorsened"/>).</param>
    /// <param name="text">Текст события.</param>
    /// <param name="maxHistory">Максимум записей истории.</param>
    public void Forget(long second, GiftLedgerEventKind kind, string text, int maxHistory)
    {
        Pending ??= new List<ReciprocalGift>();
        Pending.Clear();
        GratitudePermille = 0;
        ReciprocityBudgetCredits = 0;
        OffenseCount = 0;
        GiftsGiven = 0;
        TotalOfferedValue = 0;
        AddEvent(new GiftLedgerEvent
        {
            Second = Math.Max(0L, second),
            Kind = kind,
            Text = text,
        }, maxHistory);
    }

    /// <summary>Нормализует запись: клампы, обрезка очереди и истории, нормализация даров.</summary>
    /// <param name="policy">Политика ответных даров.</param>
    public void Normalize(ReciprocalGiftPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        RecipientName = GiftItem.NormalizeText(RecipientName, 120);
        SocialNetworkName = GiftItem.NormalizeText(SocialNetworkName, 120);
        if (!Enum.IsDefined(Kind))
        {
            Kind = SettlementKind.Tribal;
        }

        if (!Enum.IsDefined(TechLevel))
        {
            TechLevel = SettlementTechLevel.Stone;
        }

        if (!Enum.IsDefined(Culture))
        {
            Culture = SettlementCulture.Clan;
        }

        if (!Enum.IsDefined(Economy))
        {
            Economy = EconomyType.Agricultural;
        }

        if (!Enum.IsDefined(Biome))
        {
            Biome = PlanetType.Rocky;
        }

        if (!Enum.IsDefined(Atmosphere))
        {
            Atmosphere = GiftAtmosphere.Thin;
        }

        if (!Enum.IsDefined(Religion))
        {
            Religion = GiftReligion.None;
        }

        if (!Enum.IsDefined(Disposition))
        {
            Disposition = SettlementDisposition.Wary;
        }

        if (!Enum.IsDefined(ReactionKind))
        {
            ReactionKind = SettlementReactionKind.Primitives;
        }

        GratitudePermille = Math.Clamp(GratitudePermille, 0, 1000);
        GiftsGiven = Math.Clamp(GiftsGiven, 0, 1_000_000);
        OffenseCount = Math.Clamp(OffenseCount, 0, 1_000_000);
        ReciprocalsQueued = Math.Clamp(ReciprocalsQueued, 0, 1_000_000);
        if (LastGiftCategory.HasValue && !Enum.IsDefined(LastGiftCategory.Value))
        {
            LastGiftCategory = null;
        }
        TotalOfferedValue = Math.Clamp(TotalOfferedValue, 0, 2_000_000_000);
        ReciprocityBudgetCredits = policy.ClampBudget(ReciprocityBudgetCredits);
        LastReputationPermille = Math.Clamp(LastReputationPermille, -1000, 1000);
        MoodPermille = Math.Clamp(MoodPermille, -1000, 1000);
        GenerosityPermille = Math.Clamp(GenerosityPermille, 0, 1000);
        FirstGiftSecond = NormalizeSecond(FirstGiftSecond);
        LastGiftSecond = NormalizeSecond(LastGiftSecond);
        LastSeenSecond = Math.Max(0L, LastSeenSecond);
        LastVisitSecond = NormalizeSecond(LastVisitSecond);
        LastQueuedSecond = NormalizeSecond(LastQueuedSecond);
        LastReciprocalSecond = NormalizeSecond(LastReciprocalSecond);

        Pending ??= new List<ReciprocalGift>();
        var pending = new List<ReciprocalGift>(Pending.Count);
        var pendingIds = new HashSet<ulong>();
        for (int i = 0; i < Pending.Count; i++)
        {
            if (pending.Count >= policy.MaxPendingPerRecipient)
            {
                break;
            }

            ReciprocalGift? gift = Pending[i];
            if (gift is null)
            {
                continue;
            }

            ReciprocalGift normalizedGift = gift.Clamped();
            if (normalizedGift.Id != 0UL && !pendingIds.Add(normalizedGift.Id))
            {
                continue;
            }

            pending.Add(normalizedGift);
        }

        Pending = pending;

        History ??= new List<GiftLedgerEvent>();
        var history = new List<GiftLedgerEvent>(History.Count);
        for (int i = 0; i < History.Count; i++)
        {
            GiftLedgerEvent? item = History[i];
            if (item is null)
            {
                continue;
            }

            item.Normalize();
            history.Add(item);
        }

        int maxHistory = Math.Max(0, policy.MaxHistoryPerRecipient);
        while (history.Count > maxHistory)
        {
            history.RemoveAt(0);
        }

        History = history;
    }

    /// <summary>Возвращает копию записи.</summary>
    public GiftLedgerEntry Clone()
    {
        var copy = new GiftLedgerEntry
        {
            RecipientId = RecipientId,
            RecipientName = RecipientName,
            Kind = Kind,
            TechLevel = TechLevel,
            Culture = Culture,
            Economy = Economy,
            Biome = Biome,
            Atmosphere = Atmosphere,
            Religion = Religion,
            Disposition = Disposition,
            ReactionKind = ReactionKind,
            IsRuin = IsRuin,
            IsOrbital = IsOrbital,
            SocialNetworkName = SocialNetworkName,
            GratitudePermille = GratitudePermille,
            GiftsGiven = GiftsGiven,
            OffenseCount = OffenseCount,
            ReciprocalsQueued = ReciprocalsQueued,
            LastGiftCategory = LastGiftCategory,
            TotalOfferedValue = TotalOfferedValue,
            ReciprocityBudgetCredits = ReciprocityBudgetCredits,
            LastReputationPermille = LastReputationPermille,
            MoodPermille = MoodPermille,
            GenerosityPermille = GenerosityPermille,
            FirstGiftSecond = FirstGiftSecond,
            LastGiftSecond = LastGiftSecond,
            LastSeenSecond = LastSeenSecond,
            LastVisitSecond = LastVisitSecond,
            LastQueuedSecond = LastQueuedSecond,
            LastReciprocalSecond = LastReciprocalSecond,
        };
        Pending ??= new List<ReciprocalGift>();
        for (int i = 0; i < Pending.Count; i++)
        {
            if (Pending[i] is not null)
            {
                copy.Pending.Add(Pending[i]);
            }
        }

        History ??= new List<GiftLedgerEvent>();
        for (int i = 0; i < History.Count; i++)
        {
            if (History[i] is not null)
            {
                copy.History.Add(History[i].Clone());
            }
        }

        return copy;
    }

    private static long NormalizeSecond(long value) => value < -1L ? -1L : value;
}

/// <summary>
/// Журнал подарков по получателям: хранит записи в порядке возрастания идентификатора,
/// применяет лимиты и детерминированную нормализацию.
/// </summary>
public sealed class GiftLedger
{
    private readonly SortedDictionary<ulong, GiftLedgerEntry> _entries = new();

    /// <summary>Число получателей в журнале.</summary>
    public int Count => _entries.Count;

    /// <summary>Записи в порядке возрастания идентификатора получателя.</summary>
    public IEnumerable<GiftLedgerEntry> Entries => _entries.Values;

    /// <summary>Пытается получить запись получателя.</summary>
    /// <param name="recipientId">Идентификатор получателя.</param>
    /// <param name="entry">Запись или <see langword="null"/>.</param>
    public bool TryGet(ulong recipientId, out GiftLedgerEntry? entry)
    {
        if (_entries.TryGetValue(recipientId, out GiftLedgerEntry? found))
        {
            entry = found;
            return true;
        }

        entry = null;
        return false;
    }

    /// <summary>Проверяет наличие записи получателя.</summary>
    /// <param name="recipientId">Идентификатор получателя.</param>
    public bool Contains(ulong recipientId) => _entries.ContainsKey(recipientId);

    /// <summary>Удаляет запись получателя.</summary>
    /// <param name="recipientId">Идентификатор получателя.</param>
    public bool Remove(ulong recipientId) => _entries.Remove(recipientId);

    /// <summary>Очищает журнал.</summary>
    public void Clear() => _entries.Clear();

    /// <summary>Возвращает существующую запись или создаёт новую с параметрами получателя.</summary>
    /// <param name="recipient">Получатель.</param>
    /// <param name="gameSecond">Игровая секунда первого контакта.</param>
    public GiftLedgerEntry GetOrCreate(GiftRecipient recipient, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        GiftRecipient clamped = recipient.Clamped();
        if (_entries.TryGetValue(clamped.RecipientId, out GiftLedgerEntry? existing))
        {
            existing.ApplyRecipient(clamped);
            return existing;
        }

        var entry = new GiftLedgerEntry
        {
            RecipientId = clamped.RecipientId,
            LastSeenSecond = Math.Max(0L, gameSecond),
        };
        entry.ApplyRecipient(clamped);
        _entries[clamped.RecipientId] = entry;
        return entry;
    }

    /// <summary>Добавляет или заменяет запись (для загрузки состояния и тестов).</summary>
    /// <param name="entry">Запись получателя.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если идентификатор получателя равен нулю.</exception>
    public void Set(GiftLedgerEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.RecipientId == 0UL)
        {
            throw new ArgumentOutOfRangeException(nameof(entry), "Идентификатор получателя не может быть нулевым.");
        }

        _entries[entry.RecipientId] = entry;
    }

    /// <summary>Нормализует все записи и применяет лимит получателей.</summary>
    /// <param name="policy">Политика ответных даров.</param>
    /// <returns>Сколько записей удалено из-за лимита.</returns>
    public int Normalize(ReciprocalGiftPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        var candidates = new List<GiftLedgerEntry>(_entries.Count);
        foreach (GiftLedgerEntry entry in _entries.Values)
        {
            entry.Normalize(policy);
            candidates.Add(entry);
        }

        int pruned = 0;
        int maxRecipients = Math.Max(0, policy.MaxRecipients);
        if (candidates.Count > maxRecipients)
        {
            candidates.Sort(static (left, right) =>
            {
                int bySeen = right.LastSeenSecond.CompareTo(left.LastSeenSecond);
                return bySeen != 0 ? bySeen : right.RecipientId.CompareTo(left.RecipientId);
            });
            pruned = candidates.Count - maxRecipients;
            candidates.RemoveRange(maxRecipients, pruned);
            candidates.Sort(static (left, right) => left.RecipientId.CompareTo(right.RecipientId));
            _entries.Clear();
            for (int i = 0; i < candidates.Count; i++)
            {
                _entries[candidates[i].RecipientId] = candidates[i];
            }
        }

        return pruned;
    }

    /// <summary>Возвращает копию журнала.</summary>
    public GiftLedger Clone()
    {
        var copy = new GiftLedger();
        foreach (GiftLedgerEntry entry in _entries.Values)
        {
            copy._entries[entry.RecipientId] = entry.Clone();
        }

        return copy;
    }
}

/// <summary>Коллекция полученных ответных даров с обменной ценностью как данные.</summary>
public sealed class GiftCollection
{
    private readonly List<ReciprocalGift> _gifts = new();

    /// <summary>Число даров в коллекции.</summary>
    public int Count => _gifts.Count;

    /// <summary>Дары в порядке получения.</summary>
    public IReadOnlyList<ReciprocalGift> Gifts => _gifts;

    /// <summary>Суммарная ценность коллекции, кредиты.</summary>
    public int TotalValueCredits
    {
        get
        {
            int total = 0;
            for (int i = 0; i < _gifts.Count; i++)
            {
                total += _gifts[i].ValueCredits;
            }

            return total;
        }
    }

    /// <summary>Обменная ценность коллекции (60 % суммарной), кредиты — данные для будущего обмена.</summary>
    public int TradeInValueCredits
    {
        get
        {
            long total = TotalValueCredits;
            return (int)Math.Min(int.MaxValue, total * 3L / 5L);
        }
    }

    /// <summary>Число коллекционных даров.</summary>
    public int CollectibleCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _gifts.Count; i++)
            {
                if (_gifts[i].IsCollectible)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число редких даров (Rare и выше).</summary>
    public int RareCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _gifts.Count; i++)
            {
                if (_gifts[i].IsRare)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Ищет дар по идентификатору.</summary>
    /// <param name="giftId">Идентификатор дара.</param>
    public ReciprocalGift? Find(ulong giftId)
    {
        for (int i = 0; i < _gifts.Count; i++)
        {
            if (_gifts[i].Id == giftId)
            {
                return _gifts[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет наличие дара в коллекции.</summary>
    /// <param name="giftId">Идентификатор дара.</param>
    public bool Contains(ulong giftId) => Find(giftId) is not null;

    /// <summary>
    /// Добавляет дар в коллекцию; дубликат по идентификатору пропускается, старые записи
    /// вытесняются при превышении лимита.
    /// </summary>
    /// <param name="gift">Дар.</param>
    /// <param name="maxEntries">Максимум записей коллекции.</param>
    /// <returns><see langword="true"/>, если дар добавлен.</returns>
    public bool Add(ReciprocalGift gift, int maxEntries)
    {
        ArgumentNullException.ThrowIfNull(gift);
        if (maxEntries <= 0)
        {
            return false;
        }

        ReciprocalGift normalized = gift.Clamped();
        if (normalized.Id != 0UL && Contains(normalized.Id))
        {
            return false;
        }

        _gifts.Add(normalized);
        while (_gifts.Count > maxEntries)
        {
            _gifts.RemoveAt(0);
        }

        return true;
    }

    /// <summary>Нормализует коллекцию: клампы, удаление дубликатов и лишних записей.</summary>
    /// <param name="maxEntries">Максимум записей коллекции.</param>
    public void Normalize(int maxEntries)
    {
        var normalized = new List<ReciprocalGift>(_gifts.Count);
        var seen = new HashSet<ulong>();
        for (int i = 0; i < _gifts.Count; i++)
        {
            ReciprocalGift? gift = _gifts[i];
            if (gift is null)
            {
                continue;
            }

            ReciprocalGift clamped = gift.Clamped();
            if (clamped.Id != 0UL && !seen.Add(clamped.Id))
            {
                continue;
            }

            normalized.Add(clamped);
        }

        int limit = Math.Max(0, maxEntries);
        while (normalized.Count > limit)
        {
            normalized.RemoveAt(0);
        }

        _gifts.Clear();
        _gifts.AddRange(normalized);
    }

    /// <summary>Очищает коллекцию.</summary>
    public void Clear() => _gifts.Clear();
}

/// <summary>Счётчики модуля подарков (данные для статистики, дневника и СМИ).</summary>
public sealed class GiftStats
{
    /// <summary>Сколько подарков было предложено (оценка без изменения состояния).</summary>
    public int GiftsOffered { get; set; }

    /// <summary>Сколько подарков принято.</summary>
    public int GiftsAccepted { get; set; }

    /// <summary>Сколько подарков принято с восторгом.</summary>
    public int GiftsDelighted { get; set; }

    /// <summary>Сколько подарков принято с непониманием.</summary>
    public int GiftsAwkward { get; set; }

    /// <summary>Сколько подарков отклонено.</summary>
    public int GiftsRefused { get; set; }

    /// <summary>Сколько подарков сочтено оскорблением.</summary>
    public int GiftsOffended { get; set; }

    /// <summary>Сколько ответных даров поставлено в очередь.</summary>
    public int ReciprocalQueued { get; set; }

    /// <summary>Сколько ответных даров получено.</summary>
    public int ReciprocalCollected { get; set; }

    /// <summary>Сколько получателей забыто из-за долгого отсутствия.</summary>
    public int MemoriesForgotten { get; set; }

    /// <summary>Сколько получателей сбросили память из-за ухудшения отношений.</summary>
    public int RelationsWorsened { get; set; }

    /// <summary>Суммарное изменение репутации от подарков и ответных даров, промилле.</summary>
    public long ReputationEarned { get; set; }

    /// <summary>Суммарная эффективная ценность предложенных подарков, кредиты.</summary>
    public long TotalGiftValueOffered { get; set; }

    /// <summary>Суммарная ценность полученных ответных даров, кредиты.</summary>
    public long TotalReciprocalValueCollected { get; set; }

    /// <summary>Возвращает копию счётчиков.</summary>
    public GiftStats Clone() => new()
    {
        GiftsOffered = GiftsOffered,
        GiftsAccepted = GiftsAccepted,
        GiftsDelighted = GiftsDelighted,
        GiftsAwkward = GiftsAwkward,
        GiftsRefused = GiftsRefused,
        GiftsOffended = GiftsOffended,
        ReciprocalQueued = ReciprocalQueued,
        ReciprocalCollected = ReciprocalCollected,
        MemoriesForgotten = MemoriesForgotten,
        RelationsWorsened = RelationsWorsened,
        ReputationEarned = ReputationEarned,
        TotalGiftValueOffered = TotalGiftValueOffered,
        TotalReciprocalValueCollected = TotalReciprocalValueCollected,
    };

    /// <summary>Нормализует счётчики в безопасные неотрицательные пределы.</summary>
    public void Normalize()
    {
        GiftsOffered = Math.Clamp(GiftsOffered, 0, 1_000_000_000);
        GiftsAccepted = Math.Clamp(GiftsAccepted, 0, 1_000_000_000);
        GiftsDelighted = Math.Clamp(GiftsDelighted, 0, 1_000_000_000);
        GiftsAwkward = Math.Clamp(GiftsAwkward, 0, 1_000_000_000);
        GiftsRefused = Math.Clamp(GiftsRefused, 0, 1_000_000_000);
        GiftsOffended = Math.Clamp(GiftsOffended, 0, 1_000_000_000);
        ReciprocalQueued = Math.Clamp(ReciprocalQueued, 0, 1_000_000_000);
        ReciprocalCollected = Math.Clamp(ReciprocalCollected, 0, 1_000_000_000);
        MemoriesForgotten = Math.Clamp(MemoriesForgotten, 0, 1_000_000_000);
        RelationsWorsened = Math.Clamp(RelationsWorsened, 0, 1_000_000_000);
        ReputationEarned = Math.Clamp(ReputationEarned, -1_000_000_000_000L, 1_000_000_000_000L);
        TotalGiftValueOffered = Math.Clamp(TotalGiftValueOffered, 0L, 1_000_000_000_000_000L);
        TotalReciprocalValueCollected = Math.Clamp(TotalReciprocalValueCollected, 0L, 1_000_000_000_000_000L);
    }
}
