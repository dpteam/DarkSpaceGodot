using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Media;

/// <summary>Назначения stateless-сидов модуля инопланетных СМИ.</summary>
public enum MediaSeedPurpose : ulong
{
    /// <summary>Идентификатор издания.</summary>
    OutletId = 1,

    /// <summary>Выбор архетипа издания.</summary>
    OutletKind = 2,

    /// <summary>Название издания.</summary>
    OutletName = 3,

    /// <summary>Текстовый логотип.</summary>
    OutletLogo = 4,

    /// <summary>Девиз издания.</summary>
    OutletMotto = 5,

    /// <summary>Язык издания.</summary>
    OutletLanguage = 6,

    /// <summary>Репутация, доверие и сенсационность.</summary>
    OutletStats = 7,

    /// <summary>Частота выпусков и порог важности.</summary>
    OutletCadence = 8,

    /// <summary>Регион и аудитория издания.</summary>
    OutletRegion = 9,

    /// <summary>Идентификатор статьи.</summary>
    ArticleId = 10,

    /// <summary>Выбор варианта шаблона.</summary>
    ArticleVariant = 11,

    /// <summary>Статус достоверности статьи.</summary>
    ArticleVerification = 12,

    /// <summary>Задержка публикации.</summary>
    ArticleDelay = 13,

    /// <summary>Цитата, мнение и источник.</summary>
    ArticleVoice = 14,

    /// <summary>Числа и подробности статьи.</summary>
    ArticleNumbers = 15,

    /// <summary>Решение издания промолчать.</summary>
    ArticleSilence = 16,

    /// <summary>Выбор архетипа при генерации набора изданий.</summary>
    OutletSetPick = 17,

    /// <summary>Решение издания выпустить уточнение, слух или опровержение.</summary>
    ArticleCorrection = 18,

    /// <summary>Идентификатор статьи-опровержения или уточнения.</summary>
    CorrectionId = 19,

    /// <summary>Идентификатор и параметры розыскного бюллетеня.</summary>
    WantedNotice = 20,

    /// <summary>Награда и срок розыскного бюллетеня.</summary>
    WantedReward = 21,

    /// <summary>Идентификатор миссии, выведенной из новости.</summary>
    MissionLead = 22,

    /// <summary>Награда и тип миссии, выведенной из новости.</summary>
    MissionReward = 23,
}

/// <summary>
/// Иерархические stateless-сиды модуля инопланетных СМИ (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, contentVersion, rulesetVersion)</c> и кортежа
/// <c>(purpose, key, epoch, index)</c>. Издания и статьи полностью воспроизводятся по своим
/// ключам: нет зависимости от порядка вызовов, глобального ГПСЧ, системных часов,
/// глобальных идентификаторов, строковых хешей платформы и текущей культуры.
/// </para>
/// <para>
/// Домен <c>media</c> отдельный, поэтому генерация СМИ не сдвигает существующие миры,
/// расписания космических событий и golden-снимки.
/// </para>
/// </remarks>
public static class MediaSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталога изданий и шаблонов (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил генерации статей (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Метка домена в корневом сиде.</summary>
    public const string DomainTag = "media";

    /// <summary>Возвращает корневой сид СМИ из мирового сида и версий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(DomainTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (владелец, издание, событие).</param>
    /// <param name="epoch">Номер эпохи или игровая секунда.</param>
    /// <param name="index">Номер броска или слота.</param>
    public static ulong For(ulong root, MediaSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Смешивает произвольные значения в один детерминированный сид.</summary>
    /// <param name="value">Значение для перемешивания.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>Приводит хеш к вероятности 0..999 промилле.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Приводит хеш к целому в диапазоне [<paramref name="minInclusive"/>; <paramref name="maxExclusive"/>).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="minInclusive">Нижняя граница включительно.</param>
    /// <param name="maxExclusive">Верхняя граница исключительно.</param>
    public static int Range(ulong hash, int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            return minInclusive;
        }

        ulong range = (ulong)(maxExclusive - minInclusive);
        return minInclusive + (int)(hash % range);
    }

    /// <summary>Приводит хеш к long в диапазоне [<paramref name="minInclusive"/>; <paramref name="maxExclusive"/>).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="minInclusive">Нижняя граница включительно.</param>
    /// <param name="maxExclusive">Верхняя граница исключительно.</param>
    public static long RangeLong(ulong hash, long minInclusive, long maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            return minInclusive;
        }

        ulong range = unchecked((ulong)(maxExclusive - minInclusive));
        return minInclusive + (long)(hash % range);
    }

    /// <summary>Приводит хеш к числу с плавающей точкой в диапазоне [0; 1).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static double Ratio(ulong hash) => (hash >> 11) / 9_007_199_254_740_992.0;

    /// <summary>Упаковывает иерархические индексы адреса в 64-битный ключ региона.</summary>
    /// <param name="address">Адрес события или издания.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="address"/> равен <see langword="null"/>.</exception>
    public static ulong PackAddress(CosmicEventAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return CosmicEventSeeds.PackAddress(address);
    }

    /// <summary>Упаковывает ключ владельца и номер издания в один ключ сущности.</summary>
    /// <param name="ownerSeed">Сид расы, фракции, религии или города.</param>
    /// <param name="index">Номер издания у владельца (≥ 0).</param>
    public static ulong PackOwner(ulong ownerSeed, int index)
        => Mix(ownerSeed ^ Mix((ulong)(uint)index + GoldenGamma));
}