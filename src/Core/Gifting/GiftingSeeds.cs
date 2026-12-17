using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Gifting;

/// <summary>Домены независимых stateless-потоков модуля подарков.</summary>
public enum GiftingDomain : ulong
{
    /// <summary>Оценка подарка, реакции, дневник и СМИ.</summary>
    Offer = 1,

    /// <summary>Ответные дары: вид, редкость, имя, история, доставка.</summary>
    Reciprocity = 2,

    /// <summary>Идентификаторы записей и очередей.</summary>
    Identity = 3,
}

/// <summary>
/// Иерархические stateless-сиды модуля «Подарки и ответные дары» (SplitMix64).
/// </summary>
/// <remarks>
/// <para>
/// Тег <c>"tribal-gifts"</c> не пересекается с legacy-генераторами и другими модулями Phase 0,
/// поэтому новые сиды не сдвигают существующие миры и golden-снимки. Все решения выводятся из
/// <c>(worldSeed, domain, key, purpose, index)</c> и не зависят от порядка вызовов, системных
/// часов, строковых хешей .NET и культуры.
/// </para>
/// <para>
/// При изменении каталогов или формул требуется увеличить <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>: старые последовательности перестанут совпадать.
/// </para>
/// </remarks>
public static class GiftingSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталогов подарков (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил оценки и ответных даров (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: базовый хеш оценки подарка.</summary>
    public const ulong PurposeOfferEvaluate = 1;

    /// <summary>Назначение: детерминированное дрожание оценки.</summary>
    public const ulong PurposeOfferJitter = 2;

    /// <summary>Назначение: выбор реплики реакции.</summary>
    public const ulong PurposeReactionLine = 3;

    /// <summary>Назначение: выбор записи дневника.</summary>
    public const ulong PurposeDiaryLine = 4;

    /// <summary>Назначение: выбор заголовка СМИ.</summary>
    public const ulong PurposeMediaHeadline = 5;

    /// <summary>Назначение: сид для Markov-реплик и повествования.</summary>
    public const ulong PurposeNarrativeSeed = 6;

    /// <summary>Назначение: бросок ответного дара (удача/редкость).</summary>
    public const ulong PurposeReciprocalRoll = 10;

    /// <summary>Назначение: взвешенный выбор вида ответного дара.</summary>
    public const ulong PurposeReciprocalKind = 11;

    /// <summary>Назначение: выбор редкости ответного дара.</summary>
    public const ulong PurposeReciprocalRarity = 12;

    /// <summary>Назначение: генерация имени ответного дара.</summary>
    public const ulong PurposeReciprocalName = 13;

    /// <summary>Назначение: генерация описания ответного дара.</summary>
    public const ulong PurposeReciprocalDescription = 14;

    /// <summary>Назначение: генерация истории коллекционного дара.</summary>
    public const ulong PurposeReciprocalStory = 15;

    /// <summary>Назначение: выбор свойства коллекционного дара.</summary>
    public const ulong PurposeReciprocalProperty = 16;

    /// <summary>Назначение: количество ответного дара.</summary>
    public const ulong PurposeReciprocalQuantity = 17;

    /// <summary>Назначение: способ вручения ответного дара.</summary>
    public const ulong PurposeReciprocalDelivery = 18;

    /// <summary>Назначение: качество ответного дара.</summary>
    public const ulong PurposeReciprocalQuality = 19;

    /// <summary>Назначение: текст полезной нагрузки (рецепт, карта, слух, схема).</summary>
    public const ulong PurposeReciprocalPayload = 20;

    /// <summary>Назначение: стабильный идентификатор ответного дара.</summary>
    public const ulong PurposeReciprocalIdentity = 21;

    /// <summary>Назначение: выбор ответного ресурса-товара.</summary>
    public const ulong PurposeReciprocalGoodsPick = 22;

    /// <summary>Возвращает корневой сид модуля из мирового сида, версии контента и версии правил.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("tribal-gifts"),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает идентификатор получателя и номер слота в 64-битный ключ.</summary>
    /// <param name="recipientId">Идентификатор поселения или NPC.</param>
    /// <param name="slot">Номер слота/броска.</param>
    public static ulong PackRecipient(ulong recipientId, int slot)
        => (recipientId & 0xFFFFFFFFFFFFFFUL) ^ ((ulong)(uint)slot << 56);

    /// <summary>
    /// Вычисляет независимый сид решения по корню, домену, ключу, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен модуля.</param>
    /// <param name="key">Упакованный ключ получателя или произвольное число.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер броска/слота (отрицательный трактуется как беззнаковый).</param>
    public static ulong For(ulong root, GiftingDomain domain, ulong key, ulong purpose, int index)
    {
        ulong hash = Mix(root ^ Mix((ulong)domain + GoldenGamma));
        hash = Mix(hash ^ Mix(key + GoldenGamma));
        hash = Mix(hash ^ Mix(purpose + GoldenGamma));
        hash = Mix(hash ^ Mix((ulong)(uint)index + GoldenGamma));
        return hash;
    }

    /// <summary>Возвращает вероятность 0..9999 (базисные пункты) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int BasisPoints(ulong hash) => (int)(hash % 10000UL);

    /// <summary>Возвращает значение 0..999 (промилле) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
