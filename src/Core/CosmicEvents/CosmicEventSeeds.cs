using DarkSpace.Core.Utils;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Иерархические stateless-сиды случайных космических событий (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, contentVersion, rulesetVersion, ключ региона, номер бакета,
/// назначение, индекс)</c> и не зависят от порядка вызовов, глобального ГПСЧ, часов реального
/// времени, глобальных идентификаторов, строковых хешей .NET и текущей культуры. Домен «cosmicevents» отдельный,
/// поэтому генерация событий не сдвигает существующие миры и golden-снимки.
/// </para>
/// <para>
/// Изменение формул или каталога типов требует увеличения <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>: расписания событий перестанут совпадать.
/// </para>
/// </remarks>
public static class CosmicEventSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталога космических событий (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил/формул планировщика (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Метка домена в корневом сиде.</summary>
    public const string DomainTag = "cosmicevents";

    /// <summary>Назначение: бросок «в этом бакете есть глобальное событие».</summary>
    public const ulong PurposeGlobalSpawn = 1;

    /// <summary>Назначение: бросок «рядом с игроком есть событие».</summary>
    public const ulong PurposeLocalSpawn = 2;

    /// <summary>Назначение: взвешенный выбор типа события.</summary>
    public const ulong PurposePick = 3;

    /// <summary>Назначение: генерация адреса события.</summary>
    public const ulong PurposeAddress = 4;

    /// <summary>Назначение: стабильный идентификатор экземпляра.</summary>
    public const ulong PurposeIdentity = 5;

    /// <summary>Назначение: сид экземпляра (время, длительность, энергия).</summary>
    public const ulong PurposeInstance = 6;

    /// <summary>Назначение: детерминированные последствия и лут.</summary>
    public const ulong PurposeConsequence = 7;

    /// <summary>Возвращает корневой сид событий из мирового сида и версий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(DomainTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>
    /// Вычисляет независимый сид решения по корню, ключу региона, номеру бакета, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="regionKey">Ключ региона/узла (например, <see cref="PackAddress"/>).</param>
    /// <param name="bucketIndex">Номер временного бакета (может быть отрицательным — трактуется как беззнаковый).</param>
    /// <param name="purpose">Числовой код назначения.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, ulong regionKey, long bucketIndex, ulong purpose, int index)
    {
        ulong h = Mix(root ^ Mix(regionKey + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)bucketIndex) + GoldenGamma));
        h = Mix(h ^ Mix(purpose + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Упаковывает иерархические индексы адреса в 64-битный ключ региона.</summary>
    /// <param name="address">Адрес события.</param>
    public static ulong PackAddress(CosmicEventAddress address)
    {
        System.ArgumentNullException.ThrowIfNull(address);
        unchecked
        {
            ulong key = (ulong)(uint)(address.ClusterIndex + 2) & 0x1FUL;
            key |= ((ulong)(uint)(address.GroupIndex + 2) & 0x1FUL) << 5;
            key |= ((ulong)(uint)(address.GalaxyIndex + 2) & 0x1FFUL) << 10;
            key |= ((ulong)(uint)(address.SectorIndex + 2) & 0x1FFUL) << 19;
            key |= ((ulong)(uint)(address.SystemIndex + 2) & 0xFFFUL) << 28;
            key |= ((ulong)(uint)(address.BodyIndex + 2) & 0x7FUL) << 40;
            return Mix(key + GoldenGamma);
        }
    }

    /// <summary>Возвращает вероятность 0..999 (промилле) из хеша.</summary>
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
