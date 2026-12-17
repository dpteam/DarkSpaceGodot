using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Core.Gifting;

/// <summary>Реплика получателя в ответ на подарок (данные для UI, Markov и озвучки).</summary>
/// <param name="SpeakerRole">Роль говорящего (например, «вождь», «клерк»).</param>
/// <param name="Tone">Тон реплики.</param>
/// <param name="Text">Готовый текст без незаполненных плейсхолдеров.</param>
public sealed record GiftReactionLine(string SpeakerRole, DialogueTone Tone, string Text);

/// <summary>Предложение подарка получателю: кто, что и когда дарит.</summary>
public sealed record GiftOffer
{
    /// <summary>Получатель подарка.</summary>
    public GiftRecipient Recipient { get; init; } = new();

    /// <summary>Предмет-подарок.</summary>
    public GiftItem Gift { get; init; } = new();

    /// <summary>Игровое время предложения, с.</summary>
    public long GameSecond { get; init; }

    /// <summary>Вручается ли подарок лично (иначе — оставлен у входа).</summary>
    public bool InPerson { get; init; } = true;

    /// <summary>Создаёт предложение подарка с проверкой ссылок.</summary>
    /// <param name="recipient">Получатель подарка.</param>
    /// <param name="gift">Предмет-подарок.</param>
    /// <param name="gameSecond">Игровое время, с.</param>
    /// <param name="inPerson">Вручается ли подарок лично.</param>
    /// <exception cref="ArgumentNullException">Если получатель или подарок равны <see langword="null"/>.</exception>
    public static GiftOffer Create(
        GiftRecipient recipient,
        GiftItem gift,
        long gameSecond,
        bool inPerson = true)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(gift);
        return new GiftOffer
        {
            Recipient = recipient,
            Gift = gift,
            GameSecond = gameSecond,
            InPerson = inPerson,
        };
    }
}

/// <summary>
/// Результат оценки подарка: итог, причина, уместность, изменения репутации/благодарности,
/// реакция, запись дневника и заголовок СМИ как данные.
/// </summary>
public sealed class GiftEvaluation
{
    /// <summary>Итог вручения.</summary>
    public GiftOutcome Outcome { get; init; }

    /// <summary>Причина отказа или оскорбления; для принятых даров — <see cref="GiftRefusalReason.None"/>.</summary>
    public GiftRefusalReason Reason { get; init; }

    /// <summary>Уместность подарка 0…1000 промилле.</summary>
    public int AppropriatenessPermille { get; init; }

    /// <summary>Эффективная ценность подарка, кредиты.</summary>
    public int EffectiveValueCredits { get; init; }

    /// <summary>Изменение репутации у получателя (−1000…+1000).</summary>
    public int ReputationDelta { get; init; }

    /// <summary>Прирост благодарности получателя (0…1000).</summary>
    public int GratitudeDelta { get; init; }

    /// <summary>Сколько добавлено в бюджет ответных даров, кредиты.</summary>
    public int ReciprocityBudgetAdded { get; init; }

    /// <summary>Запомнил ли получатель подарок.</summary>
    public bool Remembered { get; init; }

    /// <summary>Поставлен ли ответный дар в очередь по итогу этого подарка.</summary>
    public bool ReciprocalQueued { get; init; }

    /// <summary>Реплика получателя.</summary>
    public GiftReactionLine Reaction { get; init; } = new("житель", DialogueTone.Wary, string.Empty);

    /// <summary>Готовая запись для дневника (данные, без записи в дневник).</summary>
    public string DiaryEntry { get; init; } = string.Empty;

    /// <summary>Готовый заголовок локального СМИ (данные, без публикации).</summary>
    public string MediaHeadline { get; init; } = string.Empty;

    /// <summary>Детерминированный хеш решения.</summary>
    public ulong DecisionHash { get; init; }

    /// <summary>Сид для Markov-реплик и процедурных описаний.</summary>
    public ulong NarrativeSeed { get; init; }

    /// <summary>Имя получателя.</summary>
    public string RecipientName { get; init; } = string.Empty;

    /// <summary>Название подарка.</summary>
    public string GiftName { get; init; } = string.Empty;

    /// <summary>Короткое машинное описание результата для журнала.</summary>
    public string Summary { get; init; } = string.Empty;
}

/// <summary>Ответный дар, полученный при визите, с фактическим способом вручения.</summary>
public sealed class CollectedGift
{
    /// <summary>Сам ответный дар.</summary>
    public ReciprocalGift Gift { get; init; } = new();

    /// <summary>Способ вручения при этом визите.</summary>
    public ReciprocalGiftDelivery Delivery { get; init; }

    /// <summary>Игровая секунда получения.</summary>
    public long CollectedAtSecond { get; init; }

    /// <summary>Бонус к репутации за полученный дар (−1000…+1000).</summary>
    public int ReputationDelta { get; init; }
}

/// <summary>Результат выдачи накопленных ответных даров при визите.</summary>
public sealed class GiftCollectResult
{
    /// <summary>Идентификатор получателя.</summary>
    public ulong RecipientId { get; init; }

    /// <summary>Игровая секунда визита.</summary>
    public long GameSecond { get; init; }

    /// <summary>Выданные дары в порядке очереди.</summary>
    public IReadOnlyList<CollectedGift> Gifts { get; init; } = [];

    /// <summary>Короткое описание выдачи.</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Число выданных даров.</summary>
    public int Count => Gifts.Count;

    /// <summary>Был ли выдан хотя бы один дар.</summary>
    public bool Any => Gifts.Count > 0;

    /// <summary>Суммарная ценность выданных даров, кредиты.</summary>
    public int TotalValueCredits
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Gifts.Count; i++)
            {
                total += Gifts[i].Gift.ValueCredits;
            }

            return total;
        }
    }
}

/// <summary>Итог тика/обновления состояния подарков (забывание, кулдауны, очередь).</summary>
public sealed class GiftTickResult
{
    /// <summary>Игровая секунда тика.</summary>
    public long GameSecond { get; init; }

    /// <summary>Сколько получателей забыто из-за долгого отсутствия.</summary>
    public int ForgottenRecipients { get; init; }

    /// <summary>Сколько получателей сбросили память из-за ухудшения отношений.</summary>
    public int RelationsWorsened { get; init; }

    /// <summary>Сколько поставленных в очередь даров было отброшено при забывании.</summary>
    public int DroppedGifts { get; init; }

    /// <summary>Сколько новых ответных даров поставлено в очередь по накопленному бюджету.</summary>
    public int QueuedGifts { get; init; }

    /// <summary>Сколько даров готово к выдаче на момент тика.</summary>
    public int ReadyGifts { get; init; }

    /// <summary>Сколько записей получателей удалено из-за лимита.</summary>
    public int PrunedEntries { get; init; }

    /// <summary>Были ли изменения состояния.</summary>
    public bool Changed
        => ForgottenRecipients > 0 || RelationsWorsened > 0 || DroppedGifts > 0
        || QueuedGifts > 0 || PrunedEntries > 0;

    /// <summary>Короткое машинное описание тика.</summary>
    public string Summary { get; init; } = string.Empty;

    internal static string BuildSummary(
        long gameSecond,
        int forgotten,
        int worsened,
        int dropped,
        int queued,
        int ready,
        int pruned)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"t={gameSecond}: забыто {forgotten}, сброшено {worsened}, отброшено {dropped}, в очередь {queued}, готово {ready}, удалено {pruned}");
}
