using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Gifting;

/// <summary>
/// Сервис подарков и ответных даров: оценка/вручение подарка, выдача накопленных ответных
/// даров при визите, тик забывания/кулдаунов/очереди и обновление состояния.
/// </summary>
/// <remarks>
/// <para>
/// Сервис детерминирован: все решения зависят от мирового сида, получателя, подарка, игровой
/// секунды и журнала <see cref="State"/>. Системные часы, стандартный ГПСЧ и строковые хеши
/// .NET не используются. Время передаётся явно (<c>gameSecond</c>).
/// </para>
/// <para>
/// <see cref="Offer"/> — чистая оценка без изменения состояния (превью). <see cref="Give"/> —
/// вручение с применением изменений (репутация, благодарность, память, очередь ответного дара).
/// Метод <c>Collect</c> выдаёт готовые ответные дары при следующем визите/возвращении.
/// <see cref="Tick"/> и <see cref="Update"/> обрабатывают забывание, кулдауны и накопленный бюджет.
/// </para>
/// </remarks>
public sealed class GiftService
{
    private const int MinFreshnessForPerishable = 150;
    private const int MaxQueueIterationsPerTick = 32;

    private readonly ulong _worldSeed;
    private readonly ReciprocalGiftPolicy _policy;

    /// <summary>Создаёт сервис для мира и (необязательно) существующего состояния.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="state">Существующее состояние или <see langword="null"/> — создать пустое.</param>
    /// <param name="policy">Политика ответных даров или <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если политика некорректна.</exception>
    public GiftService(ulong worldSeed, GiftState? state = null, ReciprocalGiftPolicy? policy = null)
    {
        _worldSeed = worldSeed;
        _policy = policy ?? ReciprocalGiftPolicy.Default;
        _policy.Validate();
        State = state ?? GiftState.Create(worldSeed);
        State.WorldSeed = worldSeed;
        State.Normalize(_policy);
    }

    /// <summary>Мировой сид, с которым работает сервис.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Рантайм-состояние сервиса.</summary>
    public GiftState State { get; }

    /// <summary>Действующая политика ответных даров.</summary>
    public ReciprocalGiftPolicy Policy => _policy;

    /// <summary>
    /// Оценивает подарок без изменения состояния: итог, причина, уместность, реплика, дневник и СМИ.
    /// </summary>
    /// <param name="offer">Предложение подарка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="offer"/>, получатель или подарок равны <see langword="null"/>.</exception>
    public GiftEvaluation Offer(GiftOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(offer.Recipient);
        ArgumentNullException.ThrowIfNull(offer.Gift);
        GiftRecipient recipient = offer.Recipient.Clamped();
        GiftItem gift = offer.Gift.Clamped();
        long second = Math.Max(0L, offer.GameSecond);
        State.Ledger.TryGet(recipient.RecipientId, out GiftLedgerEntry? entry);
        EvaluationCore core = EvaluateCore(recipient, gift, second, entry);
        Narrative narrative = BuildNarrative(recipient, gift, core, second);
        return BuildEvaluation(recipient, gift, core, narrative, reciprocalQueued: false);
    }

    /// <summary>
    /// Вручает подарок: применяет итог к журналу, репутации, благодарности и очереди ответных даров.
    /// </summary>
    /// <param name="offer">Предложение подарка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="offer"/>, получатель или подарок равны <see langword="null"/>.</exception>
    public GiftEvaluation Give(GiftOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(offer.Recipient);
        ArgumentNullException.ThrowIfNull(offer.Gift);
        GiftRecipient recipient = offer.Recipient.Clamped();
        GiftItem gift = offer.Gift.Clamped();
        long second = Math.Max(0L, offer.GameSecond);

        State.Ledger.TryGet(recipient.RecipientId, out GiftLedgerEntry? existing);
        EvaluationCore core = EvaluateCore(recipient, gift, second, existing);
        Narrative narrative = BuildNarrative(recipient, gift, core, second);

        State.Stats.GiftsOffered++;
        State.Stats.TotalGiftValueOffered += gift.EffectiveValueCredits;
        State.Stats.ReputationEarned += core.ReputationDelta;

        bool shouldQueue = false;
        switch (core.Outcome)
        {
            case GiftOutcome.Delighted:
                State.Stats.GiftsDelighted++;
                ApplyAccepted(recipient, gift, second, core);
                shouldQueue = true;
                break;
            case GiftOutcome.Accepted:
                State.Stats.GiftsAccepted++;
                ApplyAccepted(recipient, gift, second, core);
                shouldQueue = true;
                break;
            case GiftOutcome.Awkward:
                State.Stats.GiftsAwkward++;
                ApplyAccepted(recipient, gift, second, core);
                break;
            case GiftOutcome.Offended:
                State.Stats.GiftsOffended++;
                ApplyOffended(recipient, gift, second, core);
                break;
            default:
                State.Stats.GiftsRefused++;
                break;
        }

        if (core.Outcome is GiftOutcome.Accepted or GiftOutcome.Delighted or GiftOutcome.Awkward
            or GiftOutcome.Offended)
        {
            if (State.Ledger.TryGet(recipient.RecipientId, out GiftLedgerEntry? entry) && entry is not null)
            {
                GiftLedgerEventKind kind = core.Outcome switch
                {
                    GiftOutcome.Delighted => GiftLedgerEventKind.Delighted,
                    GiftOutcome.Accepted => GiftLedgerEventKind.Accepted,
                    GiftOutcome.Awkward => GiftLedgerEventKind.Awkward,
                    _ => GiftLedgerEventKind.Offended,
                };
                entry.AddEvent(new GiftLedgerEvent
                {
                    Second = second,
                    Kind = kind,
                    Category = gift.Category,
                    ValueCredits = gift.EffectiveValueCredits,
                    ReputationDelta = core.ReputationDelta,
                    Text = narrative.Reaction.Text,
                }, _policy.MaxHistoryPerRecipient);
            }
        }

        bool reciprocalQueued = false;
        if (shouldQueue && State.Ledger.TryGet(recipient.RecipientId, out GiftLedgerEntry? ledgerEntry)
            && ledgerEntry is not null)
        {
            reciprocalQueued = TryQueueReciprocal(ledgerEntry, second);
        }

        return BuildEvaluation(recipient, gift, core, narrative, reciprocalQueued);
    }

    /// <summary>
    /// Выдаёт готовые ответные дары получателя при визите/возвращении.
    /// </summary>
    /// <param name="recipientId">Идентификатор получателя.</param>
    /// <param name="gameSecond">Игровая секунда визита.</param>
    /// <param name="preferredDelivery">Желаемый способ вручения или <see langword="null"/> — как определил генератор.</param>
    /// <returns>Результат выдачи; пустой, если запись не найдена или дары ещё не готовы.</returns>
    public GiftCollectResult Collect(
        ulong recipientId,
        long gameSecond,
        ReciprocalGiftDelivery? preferredDelivery = null)
    {
        long second = Math.Max(0L, gameSecond);
        if (!State.Ledger.TryGet(recipientId, out GiftLedgerEntry? entry) || entry is null)
        {
            return new GiftCollectResult
            {
                RecipientId = recipientId,
                GameSecond = second,
                Gifts = [],
                Summary = "Получатель не найден в журнале подарков.",
            };
        }

        State.CurrentSecond = Math.Max(State.CurrentSecond, second);
        entry.LastSeenSecond = second;
        entry.LastVisitSecond = second;

        var collected = new List<CollectedGift>();
        int totalValue = 0;
        if (entry.Pending is not null && entry.Pending.Count > 0)
        {
            var remaining = new List<ReciprocalGift>(entry.Pending.Count);
            for (int i = 0; i < entry.Pending.Count; i++)
            {
                ReciprocalGift? gift = entry.Pending[i];
                if (gift is null)
                {
                    continue;
                }

                if (gift.ReadyAtSecond > second)
                {
                    remaining.Add(gift);
                    continue;
                }

                ReciprocalGiftDelivery delivery = preferredDelivery ?? gift.Delivery;
                int repDelta = gift.ReputationBonus;
                entry.LastReputationPermille = Math.Clamp(
                    entry.LastReputationPermille + repDelta,
                    -1000,
                    1000);
                State.Stats.ReputationEarned += repDelta;
                State.Stats.ReciprocalCollected++;
                State.Stats.TotalReciprocalValueCollected += gift.ValueCredits;
                State.Collection.Add(gift, _policy.MaxCollectionEntries);
                totalValue += gift.ValueCredits;

                entry.AddEvent(new GiftLedgerEvent
                {
                    Second = second,
                    Kind = GiftLedgerEventKind.Collected,
                    ValueCredits = gift.ValueCredits,
                    ReputationDelta = repDelta,
                    Text = string.Create(
                        CultureInfo.InvariantCulture,
                        $"Получен ответный дар «{gift.Name}» ({DeliveryLabel(delivery)})."),
                }, _policy.MaxHistoryPerRecipient);

                collected.Add(new CollectedGift
                {
                    Gift = gift,
                    Delivery = delivery,
                    CollectedAtSecond = second,
                    ReputationDelta = repDelta,
                });
            }

            entry.Pending = remaining;
        }

        if (collected.Count > 0)
        {
            entry.LastReciprocalSecond = second;
        }

        string summary = collected.Count == 0
            ? string.Create(CultureInfo.InvariantCulture, $"t={second}: готовых ответных даров нет.")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"t={second}: получено даров {collected.Count} на {totalValue} кр.");
        return new GiftCollectResult
        {
            RecipientId = recipientId,
            GameSecond = second,
            Gifts = collected,
            Summary = summary,
        };
    }

    /// <summary>
    /// Выдаёт готовые ответные дары при визите с обновлением контекста получателя.
    /// </summary>
    /// <param name="recipient">Актуальный контекст получателя.</param>
    /// <param name="gameSecond">Игровая секунда визита.</param>
    /// <param name="preferredDelivery">Желаемый способ вручения или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="recipient"/> равен <see langword="null"/>.</exception>
    public GiftCollectResult Collect(
        GiftRecipient recipient,
        long gameSecond,
        ReciprocalGiftDelivery? preferredDelivery = null)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        if (State.Ledger.TryGet(recipient.RecipientId, out GiftLedgerEntry? entry) && entry is not null)
        {
            entry.ApplyRecipient(recipient);
        }

        return Collect(recipient.RecipientId, gameSecond, preferredDelivery);
    }

    /// <summary>
    /// Обрабатывает тик: забывание при долгом отсутствии/ухудшении отношений, кулдауны,
    /// накопленный бюджет и готовность очереди.
    /// </summary>
    /// <param name="gameSecond">Игровая секунда.</param>
    public GiftTickResult Tick(long gameSecond)
    {
        long second = Math.Max(0L, gameSecond);
        State.CurrentSecond = Math.Max(State.CurrentSecond, second);

        int forgotten = 0;
        int worsened = 0;
        int dropped = 0;
        int queued = 0;
        int ready = 0;

        var entries = new List<GiftLedgerEntry>();
        foreach (GiftLedgerEntry entry in State.Ledger.Entries)
        {
            entries.Add(entry);
        }

        for (int i = 0; i < entries.Count; i++)
        {
            GiftLedgerEntry entry = entries[i];
            bool hasMemory = (entry.Pending is not null && entry.Pending.Count > 0)
                             || entry.GratitudePermille > 0
                             || entry.ReciprocityBudgetCredits > 0
                             || entry.GiftsGiven > 0
                             || entry.OffenseCount > 0;
            if (hasMemory && _policy.ShouldForgetByReputation(entry.LastReputationPermille))
            {
                int pendingBefore = entry.Pending?.Count ?? 0;
                entry.Forget(
                    second,
                    GiftLedgerEventKind.RelationsWorsened,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Отношения с {GiftCatalog.ResolveRecipientName(entry.RecipientName)} ухудшились: память о дарах сброшена."),
                    _policy.MaxHistoryPerRecipient);
                dropped += pendingBefore;
                worsened++;
                State.Stats.RelationsWorsened++;
                continue;
            }

            if (hasMemory && _policy.ShouldForgetByAbsence(second, entry.LastSeenSecond))
            {
                int pendingBefore = entry.Pending?.Count ?? 0;
                entry.Forget(
                    second,
                    GiftLedgerEventKind.Forgotten,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{GiftCatalog.ResolveRecipientName(entry.RecipientName)} забыл(о) о подарках из-за долгого отсутствия."),
                    _policy.MaxHistoryPerRecipient);
                dropped += pendingBefore;
                forgotten++;
                State.Stats.MemoriesForgotten++;
                continue;
            }

            for (int iteration = 0; iteration < MaxQueueIterationsPerTick; iteration++)
            {
                if (!TryQueueReciprocal(entry, second))
                {
                    break;
                }

                queued++;
            }

            if (entry.Pending is not null)
            {
                for (int p = 0; p < entry.Pending.Count; p++)
                {
                    if (entry.Pending[p] is not null && entry.Pending[p].ReadyAtSecond <= second)
                    {
                        ready++;
                    }
                }
            }
        }

        int pruned = State.Normalize(_policy);
        return new GiftTickResult
        {
            GameSecond = second,
            ForgottenRecipients = forgotten,
            RelationsWorsened = worsened,
            DroppedGifts = dropped,
            QueuedGifts = queued,
            ReadyGifts = ready,
            PrunedEntries = pruned,
            Summary = GiftTickResult.BuildSummary(second, forgotten, worsened, dropped, queued, ready, pruned),
        };
    }

    /// <summary>
    /// Обновляет состояние: выполняет <see cref="Tick"/> и финальную нормализацию с лимитами политики.
    /// </summary>
    /// <param name="gameSecond">Игровая секунда.</param>
    public GiftTickResult Update(long gameSecond)
    {
        GiftTickResult tick = Tick(gameSecond);
        int extraPruned = State.Normalize(_policy);
        if (extraPruned == 0)
        {
            return tick;
        }

        int pruned = tick.PrunedEntries + extraPruned;
        return new GiftTickResult
        {
            GameSecond = tick.GameSecond,
            ForgottenRecipients = tick.ForgottenRecipients,
            RelationsWorsened = tick.RelationsWorsened,
            DroppedGifts = tick.DroppedGifts,
            QueuedGifts = tick.QueuedGifts,
            ReadyGifts = tick.ReadyGifts,
            PrunedEntries = pruned,
            Summary = GiftTickResult.BuildSummary(
                tick.GameSecond,
                tick.ForgottenRecipients,
                tick.RelationsWorsened,
                tick.DroppedGifts,
                tick.QueuedGifts,
                tick.ReadyGifts,
                pruned),
        };
    }

    private void ApplyAccepted(
        GiftRecipient recipient,
        GiftItem gift,
        long second,
        EvaluationCore core)
    {
        GiftLedgerEntry entry = State.Ledger.GetOrCreate(recipient, second);
        if (entry.FirstGiftSecond < 0L)
        {
            entry.FirstGiftSecond = second;
        }

        entry.GiftsGiven++;
        entry.TotalOfferedValue = (int)Math.Min(2_000_000_000L, (long)entry.TotalOfferedValue + gift.EffectiveValueCredits);
        entry.GratitudePermille = Math.Clamp(entry.GratitudePermille + core.GratitudeDelta, 0, 1000);
        entry.LastGiftCategory = gift.Category;
        entry.LastGiftSecond = second;
        entry.LastSeenSecond = second;
        entry.LastReputationPermille = Math.Clamp(
            recipient.ReputationPermille + core.ReputationDelta,
            -1000,
            1000);
        if (core.Outcome is GiftOutcome.Accepted or GiftOutcome.Delighted)
        {
            entry.ReciprocityBudgetCredits = _policy.ClampBudget(
                entry.ReciprocityBudgetCredits + core.ReciprocityBudgetAdded);
        }
    }

    private void ApplyOffended(
        GiftRecipient recipient,
        GiftItem gift,
        long second,
        EvaluationCore core)
    {
        GiftLedgerEntry entry = State.Ledger.GetOrCreate(recipient, second);
        if (entry.FirstGiftSecond < 0L)
        {
            entry.FirstGiftSecond = second;
        }

        entry.OffenseCount = Math.Min(1_000_000, entry.OffenseCount + 1);
        entry.LastGiftCategory = gift.Category;
        entry.LastGiftSecond = second;
        entry.LastSeenSecond = second;
        entry.GratitudePermille = Math.Max(0, entry.GratitudePermille - 150);
        entry.ReciprocityBudgetCredits = Math.Max(0, entry.ReciprocityBudgetCredits - 100);
        entry.LastReputationPermille = Math.Clamp(
            recipient.ReputationPermille + core.ReputationDelta,
            -1000,
            1000);

        if (_policy.ShouldForgetByReputation(entry.LastReputationPermille))
        {
            entry.Forget(
                second,
                GiftLedgerEventKind.RelationsWorsened,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Оскорбление от {GiftCatalog.ResolveRecipientName(recipient.Name)}: память о дарах сброшена."),
                _policy.MaxHistoryPerRecipient);
            State.Stats.RelationsWorsened++;
        }
    }

    private bool TryQueueReciprocal(GiftLedgerEntry entry, long second)
    {
        if (_policy.MaxPendingPerRecipient <= 0)
        {
            return false;
        }

        entry.Pending ??= new List<ReciprocalGift>();
        if (entry.Pending.Count >= _policy.MaxPendingPerRecipient)
        {
            return false;
        }

        GiftRecipient recipient = entry.ToRecipient();
        int cost = _policy.QueueCostFor(recipient.TechBand);
        if (entry.ReciprocityBudgetCredits < cost)
        {
            return false;
        }

        if (!_policy.CooldownElapsed(second, entry.LastQueuedSecond))
        {
            return false;
        }

        int generosity = Math.Clamp(
            (recipient.GenerosityPermille * 3 + entry.GratitudePermille) / 4,
            0,
            1000);
        int budgetBefore = _policy.ClampBudget(entry.ReciprocityBudgetCredits);
        int rollIndex = entry.ReciprocalsQueued;
        ReciprocalGift gift = ReciprocalGiftGenerator.Roll(
            _worldSeed,
            recipient,
            generosity,
            budgetBefore,
            rollIndex,
            second,
            entry.LastGiftCategory);
        gift = gift with
        {
            CreatedAtSecond = second,
            ReadyAtSecond = _policy.ReadyAt(second),
        };

        entry.ReciprocityBudgetCredits = Math.Max(0, entry.ReciprocityBudgetCredits - cost);
        entry.LastQueuedSecond = second;
        entry.ReciprocalsQueued++;
        entry.Pending.Add(gift);
        State.Stats.ReciprocalQueued++;
        entry.AddEvent(new GiftLedgerEvent
        {
            Second = second,
            Kind = GiftLedgerEventKind.Queued,
            ValueCredits = gift.ValueCredits,
            Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Ответный дар «{gift.Name}» готовится к следующему визиту."),
        }, _policy.MaxHistoryPerRecipient);
        return true;
    }

    private EvaluationCore EvaluateCore(
        GiftRecipient recipient,
        GiftItem gift,
        long second,
        GiftLedgerEntry? entry)
    {
        int effectiveValue = gift.EffectiveValueCredits;
        ulong root = GiftingSeeds.Root(_worldSeed);
        int slot = (int)(second & 0xFFL);
        ulong key = GiftingSeeds.PackRecipient(recipient.RecipientId, slot);
        int categoryIndex = ((int)gift.Category << 16) ^ (gift.ItemId & 0xFFFF);
        ulong hash = GiftingSeeds.For(root, GiftingDomain.Offer, key, GiftingSeeds.PurposeOfferEvaluate, categoryIndex);
        ulong jitterHash = GiftingSeeds.For(root, GiftingDomain.Offer, key, GiftingSeeds.PurposeOfferJitter, slot);
        int jitter = (int)(jitterHash % 51UL) - 25;

        if (recipient.IsRuin || recipient.Kind == SettlementKind.RuinedSettlement)
        {
            return RefusedCore(hash, effectiveValue, GiftRefusalReason.NoInhabitants);
        }

        if (gift.Quantity <= 0 || string.IsNullOrWhiteSpace(gift.Name))
        {
            return RefusedCore(hash, effectiveValue, GiftRefusalReason.InvalidGift);
        }

        if (gift.IsPerishable && gift.FreshnessPermille < MinFreshnessForPerishable)
        {
            return RefusedCore(hash, effectiveValue, GiftRefusalReason.Spoiled);
        }

        if (_policy.IsHostile(recipient.ReputationPermille))
        {
            return RefusedCore(hash, effectiveValue, GiftRefusalReason.Hostile);
        }

        if (_policy.IsLowReputation(recipient.ReputationPermille))
        {
            return RefusedCore(hash, effectiveValue, GiftRefusalReason.LowReputation);
        }

        GiftCategoryDefinition definition = GiftCatalog.GetCategory(gift.Category);
        GiftTechBand band = recipient.TechBand;
        int raw = definition.AppealFor(band);
        raw += (gift.QualityPermille - 500) / 4;
        if (gift.IsPerishable)
        {
            raw += (gift.FreshnessPermille - 500) / 4;
        }

        raw += ValueAppeal(band, effectiveValue);
        int rarityBonus = gift.Rarity switch
        {
            ItemRarity.Common => 0,
            ItemRarity.Uncommon => 25,
            ItemRarity.Rare => 55,
            ItemRarity.Epic => 95,
            ItemRarity.Legendary => 150,
            _ => 0,
        };
        if (band == GiftTechBand.Primitive)
        {
            rarityBonus /= 2;
        }

        raw += rarityBonus;
        raw += CultureAdjust(recipient.Culture, gift.Category);
        raw += ReligionAdjust(recipient.Religion, gift.Category);
        raw += BiomeAdjust(recipient.Biome, recipient.IsOrbital, gift.Category);
        raw += AtmosphereAdjust(recipient.Atmosphere, gift.Category);
        raw += Math.Clamp(recipient.ReputationPermille / 4, -150, 200);
        raw += Math.Clamp(recipient.MoodPermille / 5, -200, 200);
        raw += (recipient.GenerosityPermille - 500) / 10;
        if (entry is not null)
        {
            raw += entry.GratitudePermille / 10;
            raw -= 80 * Math.Min(2, entry.OffenseCount);
        }

        bool warlike = recipient.IsWarlike;
        bool charity = definition.IsCharity;
        if (warlike)
        {
            if (charity)
            {
                raw -= 380;
            }
            else if (gift.Category is GiftCategory.Weapons or GiftCategory.Tools
                     or GiftCategory.Jewelry or GiftCategory.Artifacts)
            {
                raw += 100;
            }
        }

        bool devoutTaboo = (recipient.Culture == SettlementCulture.Theocracy
                            || recipient.Religion == GiftReligion.Architect)
                           && gift.Category == GiftCategory.StrangeItems;
        if (devoutTaboo)
        {
            raw -= 280;
        }

        raw += jitter;
        int score = Math.Clamp(raw, 0, 1000);

        GiftOutcome outcome;
        GiftRefusalReason reason = GiftRefusalReason.None;
        if (raw < 200)
        {
            outcome = GiftOutcome.Offended;
            reason = warlike && charity
                ? GiftRefusalReason.WarlikeInsult
                : devoutTaboo ? GiftRefusalReason.Taboo : GiftRefusalReason.PoorFit;
        }
        else if (band == GiftTechBand.Primitive
                 && (gift.Category is GiftCategory.BooksKnowledge or GiftCategory.StrangeItems)
                 && raw < 620)
        {
            outcome = GiftOutcome.Awkward;
        }
        else if (raw < 380)
        {
            outcome = GiftOutcome.Refused;
            reason = warlike && charity
                ? GiftRefusalReason.WarlikeInsult
                : devoutTaboo ? GiftRefusalReason.Taboo : GiftRefusalReason.PoorFit;
        }
        else if (raw >= 720)
        {
            outcome = GiftOutcome.Delighted;
        }
        else
        {
            outcome = GiftOutcome.Accepted;
        }

        int reputationDelta;
        switch (outcome)
        {
            case GiftOutcome.Delighted:
                reputationDelta = 20 + (raw / 25);
                break;
            case GiftOutcome.Accepted:
                reputationDelta = 6 + (raw / 50);
                break;
            case GiftOutcome.Awkward:
                reputationDelta = 1 + (raw / 200);
                break;
            case GiftOutcome.Offended:
                reputationDelta = -(15 + Math.Min(55, (400 - Math.Clamp(raw, 0, 400)) / 7));
                if (warlike && charity)
                {
                    reputationDelta -= 10;
                }

                break;
            default:
                reputationDelta = 0;
                break;
        }

        if (outcome is GiftOutcome.Accepted or GiftOutcome.Delighted or GiftOutcome.Awkward)
        {
            int gifts = entry?.GiftsGiven ?? 0;
            int percent = Math.Max(30, 100 - (12 * Math.Min(6, gifts)));
            reputationDelta = reputationDelta * percent / 100;
            if (reputationDelta < 1)
            {
                reputationDelta = 1;
            }
        }

        reputationDelta = Math.Clamp(reputationDelta, -100, 100);

        int gratitudeDelta = outcome switch
        {
            GiftOutcome.Delighted => Math.Clamp(
                120 + (raw / 10) + (recipient.GenerosityPermille / 20),
                0,
                400),
            GiftOutcome.Accepted => Math.Clamp(
                60 + (raw / 20) + (recipient.GenerosityPermille / 25),
                0,
                300),
            GiftOutcome.Awkward => Math.Clamp(15 + (raw / 100), 0, 50),
            _ => 0,
        };

        int budgetAdded = outcome is GiftOutcome.Accepted or GiftOutcome.Delighted
            ? _policy.BudgetIncrement(effectiveValue, recipient.GenerosityPermille)
            : 0;
        bool remembered = outcome is GiftOutcome.Accepted or GiftOutcome.Delighted or GiftOutcome.Awkward;
        return new EvaluationCore(
            outcome,
            reason,
            score,
            effectiveValue,
            reputationDelta,
            gratitudeDelta,
            budgetAdded,
            remembered,
            hash);
    }

    private static EvaluationCore RefusedCore(ulong hash, int effectiveValue, GiftRefusalReason reason)
        => new(
            GiftOutcome.Refused,
            reason,
            0,
            effectiveValue,
            0,
            0,
            0,
            false,
            hash);

    private Narrative BuildNarrative(
        GiftRecipient recipient,
        GiftItem gift,
        EvaluationCore core,
        long second)
    {
        ulong root = GiftingSeeds.Root(_worldSeed);
        int slot = (int)(second & 0xFFL);
        ulong key = GiftingSeeds.PackRecipient(recipient.RecipientId, slot);
        int outcomeIndex = (int)core.Outcome;
        ulong reactionHash = GiftingSeeds.For(
            root,
            GiftingDomain.Offer,
            key,
            GiftingSeeds.PurposeReactionLine,
            outcomeIndex);
        GiftReactionLine reaction = GiftCatalog.BuildReaction(
            recipient.ReactionStyle,
            core.Outcome,
            recipient.Name,
            gift.Name,
            reactionHash);
        ulong diaryHash = GiftingSeeds.For(
            root,
            GiftingDomain.Offer,
            key,
            GiftingSeeds.PurposeDiaryLine,
            outcomeIndex);
        string diary = GiftCatalog.BuildDiaryEntry(core.Outcome, recipient.Name, gift.Name, diaryHash);
        ulong mediaHash = GiftingSeeds.For(
            root,
            GiftingDomain.Offer,
            key,
            GiftingSeeds.PurposeMediaHeadline,
            outcomeIndex);
        string media = GiftCatalog.BuildMediaHeadline(
            core.Outcome,
            recipient.Name,
            gift.Name,
            recipient.SocialNetworkName,
            mediaHash);
        ulong narrativeSeed = GiftingSeeds.For(
            root,
            GiftingDomain.Offer,
            key,
            GiftingSeeds.PurposeNarrativeSeed,
            outcomeIndex);
        return new Narrative(reaction, diary, media, narrativeSeed);
    }

    private GiftEvaluation BuildEvaluation(
        GiftRecipient recipient,
        GiftItem gift,
        EvaluationCore core,
        Narrative narrative,
        bool reciprocalQueued)
    {
        string summary = string.Create(
            CultureInfo.InvariantCulture,
            $"{core.Outcome} ({core.Reason}), уместность {core.AppropriatenessPermille}/1000, репутация {core.ReputationDelta:+0;-0;0}, ценность {core.EffectiveValueCredits} кр.");
        return new GiftEvaluation
        {
            Outcome = core.Outcome,
            Reason = core.Reason,
            AppropriatenessPermille = core.AppropriatenessPermille,
            EffectiveValueCredits = core.EffectiveValueCredits,
            ReputationDelta = core.ReputationDelta,
            GratitudeDelta = core.GratitudeDelta,
            ReciprocityBudgetAdded = core.ReciprocityBudgetAdded,
            Remembered = core.Remembered,
            ReciprocalQueued = reciprocalQueued,
            Reaction = narrative.Reaction,
            DiaryEntry = narrative.Diary,
            MediaHeadline = narrative.Media,
            DecisionHash = core.DecisionHash,
            NarrativeSeed = narrative.NarrativeSeed,
            RecipientName = recipient.Name,
            GiftName = gift.Name,
            Summary = summary,
        };
    }

    private static int ValueAppeal(GiftTechBand band, int effectiveValue)
    {
        int value = Math.Max(0, effectiveValue);
        return band switch
        {
            GiftTechBand.Primitive => value > 3000 ? -120 : value >= 50 ? 20 : 0,
            GiftTechBand.Developing => Math.Min(120, value * 120 / (value + 400)),
            GiftTechBand.Developed => Math.Min(180, value * 180 / (value + 600)),
            GiftTechBand.Transcendent => Math.Min(200, value * 200 / (value + 800)),
            _ => 0,
        };
    }

    private static int CultureAdjust(SettlementCulture culture, GiftCategory category)
    {
        return culture switch
        {
            SettlementCulture.Clan => category switch
            {
                GiftCategory.Food => 40,
                GiftCategory.Fruit => 40,
                GiftCategory.Weapons => 50,
                GiftCategory.Jewelry => 50,
                GiftCategory.Resources => 30,
                GiftCategory.BooksKnowledge => -30,
                GiftCategory.StrangeItems => -30,
                _ => 0,
            },
            SettlementCulture.Guild => category switch
            {
                GiftCategory.Tools => 80,
                GiftCategory.Jewelry => 60,
                GiftCategory.Resources => 60,
                GiftCategory.BooksKnowledge => 30,
                GiftCategory.Food or GiftCategory.Fruit => -20,
                _ => 0,
            },
            SettlementCulture.Theocracy => category switch
            {
                GiftCategory.Artifacts => 90,
                GiftCategory.BooksKnowledge => 80,
                GiftCategory.Jewelry => 70,
                GiftCategory.Food or GiftCategory.Water => 30,
                GiftCategory.Weapons => -70,
                GiftCategory.StrangeItems => -280,
                _ => 0,
            },
            SettlementCulture.Corporate => category switch
            {
                GiftCategory.Resources => 50,
                GiftCategory.Tools => 60,
                GiftCategory.BooksKnowledge => 50,
                GiftCategory.Artifacts => 80,
                GiftCategory.Toys => -30,
                _ => 0,
            },
            SettlementCulture.Collective => category switch
            {
                GiftCategory.Food or GiftCategory.Water => 50,
                GiftCategory.BooksKnowledge => 50,
                GiftCategory.Fabric => 30,
                GiftCategory.Jewelry => -40,
                GiftCategory.Resources => 20,
                _ => 0,
            },
            SettlementCulture.Caste => category switch
            {
                GiftCategory.Weapons => 60,
                GiftCategory.Tools => 50,
                GiftCategory.Jewelry => 60,
                GiftCategory.Artifacts => 30,
                GiftCategory.Food or GiftCategory.Water => -50,
                GiftCategory.Toys or GiftCategory.Fabric => -50,
                _ => 0,
            },
            SettlementCulture.Nomadic => category switch
            {
                GiftCategory.Food or GiftCategory.Water => 60,
                GiftCategory.Fruit => 50,
                GiftCategory.Fabric => 60,
                GiftCategory.Tools => 50,
                GiftCategory.Jewelry => 30,
                GiftCategory.Artifacts => 40,
                GiftCategory.BooksKnowledge => -40,
                GiftCategory.StrangeItems => 20,
                _ => 0,
            },
            _ => 0,
        };
    }

    private static int ReligionAdjust(GiftReligion religion, GiftCategory category)
    {
        return religion switch
        {
            GiftReligion.Ancestors => category switch
            {
                GiftCategory.Food or GiftCategory.Water => 20,
                GiftCategory.Fruit => 30,
                GiftCategory.Jewelry => 30,
                GiftCategory.Toys => 30,
                GiftCategory.StrangeItems => 50,
                GiftCategory.Artifacts => 20,
                GiftCategory.BooksKnowledge => -20,
                _ => 0,
            },
            GiftReligion.Architect => category switch
            {
                GiftCategory.BooksKnowledge => 70,
                GiftCategory.Artifacts => 70,
                GiftCategory.Tools => 50,
                GiftCategory.StrangeItems => 20,
                GiftCategory.Weapons => -60,
                GiftCategory.Toys => -20,
                _ => 0,
            },
            GiftReligion.Sun => category switch
            {
                GiftCategory.Fruit => 60,
                GiftCategory.Water => 50,
                GiftCategory.Jewelry => 40,
                GiftCategory.Food => 20,
                GiftCategory.StrangeItems => -50,
                GiftCategory.Weapons => -30,
                _ => 0,
            },
            GiftReligion.Void => category switch
            {
                GiftCategory.Artifacts => 60,
                GiftCategory.StrangeItems => 70,
                GiftCategory.Jewelry => 30,
                GiftCategory.Food or GiftCategory.Fruit or GiftCategory.Water => -40,
                _ => 0,
            },
            GiftReligion.Machine => category switch
            {
                GiftCategory.Tools => 60,
                GiftCategory.Resources => 50,
                GiftCategory.BooksKnowledge => 50,
                GiftCategory.Food or GiftCategory.Fruit or GiftCategory.Water or GiftCategory.Toys => -40,
                _ => 0,
            },
            _ => 0,
        };
    }

    private static int BiomeAdjust(PlanetType biome, bool isOrbital, GiftCategory category)
    {
        int adjust = category switch
        {
            GiftCategory.Water => biome switch
            {
                PlanetType.Desert => 140,
                PlanetType.Rocky => 120,
                PlanetType.Volcanic => 160,
                PlanetType.Ice => 90,
                PlanetType.Radioactive => 100,
                PlanetType.Toxic => 80,
                PlanetType.Exotic => 60,
                PlanetType.GasGiant => 80,
                PlanetType.Oceanic or PlanetType.Jungle => -80,
                _ => 0,
            },
            GiftCategory.Fruit => biome switch
            {
                PlanetType.Desert => 120,
                PlanetType.Rocky => 100,
                PlanetType.Ice => 120,
                PlanetType.Volcanic => 140,
                PlanetType.Toxic => 110,
                PlanetType.Radioactive => 130,
                PlanetType.Exotic => 80,
                PlanetType.GasGiant => 60,
                PlanetType.Oceanic or PlanetType.Jungle => -40,
                _ => 0,
            },
            GiftCategory.Food => biome switch
            {
                PlanetType.Desert => 100,
                PlanetType.Rocky => 90,
                PlanetType.Ice => 110,
                PlanetType.Volcanic => 120,
                PlanetType.Toxic => 100,
                PlanetType.Radioactive => 110,
                PlanetType.Exotic => 70,
                PlanetType.GasGiant => 60,
                PlanetType.Oceanic or PlanetType.Jungle => -20,
                _ => 0,
            },
            GiftCategory.Fabric => biome switch
            {
                PlanetType.Ice => 110,
                PlanetType.Volcanic => 80,
                PlanetType.Toxic => 60,
                PlanetType.Radioactive => 50,
                PlanetType.Desert => 60,
                PlanetType.Oceanic or PlanetType.Jungle => -30,
                _ => 0,
            },
            GiftCategory.StrangeItems => biome switch
            {
                PlanetType.Exotic => 120,
                PlanetType.Radioactive => -80,
                PlanetType.Toxic => -60,
                PlanetType.Volcanic => -80,
                PlanetType.Ice => -20,
                _ => 0,
            },
            GiftCategory.Artifacts => biome switch
            {
                PlanetType.Exotic => 80,
                PlanetType.Desert => 40,
                PlanetType.Jungle => 30,
                PlanetType.Ice => 20,
                _ => 0,
            },
            GiftCategory.Tools => biome switch
            {
                PlanetType.Ice or PlanetType.Toxic or PlanetType.Radioactive => 30,
                PlanetType.Volcanic => -10,
                _ => 0,
            },
            GiftCategory.Resources => biome switch
            {
                PlanetType.Rocky or PlanetType.Volcanic or PlanetType.Radioactive => 30,
                PlanetType.Desert or PlanetType.Ice or PlanetType.Toxic => 20,
                PlanetType.Oceanic or PlanetType.Jungle => -10,
                _ => 0,
            },
            _ => 0,
        };
        if (isOrbital && category is GiftCategory.Food or GiftCategory.Fruit or GiftCategory.Water)
        {
            adjust += 40;
        }

        return adjust;
    }

    private static int AtmosphereAdjust(GiftAtmosphere atmosphere, GiftCategory category)
    {
        bool nonBreathable = atmosphere != GiftAtmosphere.Breathable;
        if (category is GiftCategory.Food or GiftCategory.Fruit or GiftCategory.Water)
        {
            if (atmosphere == GiftAtmosphere.Breathable)
            {
                return -20;
            }

            return nonBreathable ? (atmosphere == GiftAtmosphere.Thin ? 50 : 40) : 0;
        }

        if (category == GiftCategory.Fabric)
        {
            return nonBreathable ? 30 : 0;
        }

        if (category == GiftCategory.Tools)
        {
            return nonBreathable ? 20 : 0;
        }

        return 0;
    }

    private static string DeliveryLabel(ReciprocalGiftDelivery delivery) => delivery switch
    {
        ReciprocalGiftDelivery.ToShip => "принесено к кораблю",
        ReciprocalGiftDelivery.AtEntrance => "оставлено у входа",
        ReciprocalGiftDelivery.InHands => "передано в руки",
        _ => "передано",
    };

    private sealed record EvaluationCore(
        GiftOutcome Outcome,
        GiftRefusalReason Reason,
        int AppropriatenessPermille,
        int EffectiveValueCredits,
        int ReputationDelta,
        int GratitudeDelta,
        int ReciprocityBudgetAdded,
        bool Remembered,
        ulong DecisionHash);

    private sealed record Narrative(
        GiftReactionLine Reaction,
        string Diary,
        string Media,
        ulong NarrativeSeed);
}
