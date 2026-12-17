using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Diary;

/// <summary>Назначения stateless-сидов модуля дневника.</summary>
public enum DiarySeedPurpose : ulong
{
    /// <summary>Отпечаток события для дедупа.</summary>
    EventFingerprint = 1,

    /// <summary>Идентификатор автоматической записи.</summary>
    EntryId = 2,

    /// <summary>Выбор варианта шаблона рассказчика.</summary>
    NarratorVariant = 3,

    /// <summary>Выбор дополнительной шутки/вставки.</summary>
    NarratorFlavor = 4,

    /// <summary>Детерминированный шум оценки интересности.</summary>
    InterestJitter = 5,

    /// <summary>Сид записи для последующих фаз (экспорт, скриншоты).</summary>
    EntrySeed = 6,

    /// <summary>Выбор реплики голоса дневника (приветствие, подпись, шутка).</summary>
    VoiceVariant = 7,

    /// <summary>Выбор варианта сводки смены при экспорте.</summary>
    SummaryVariant = 8,

    /// <summary>Выбор обложки/заголовка ручной заметки по тону.</summary>
    ManualHeader = 9,
}

/// <summary>
/// Иерархические stateless-сиды модуля дневника (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, ContentVersion, RulesetVersion)</c> и кортежа
/// <c>(purpose, key, epoch, index)</c>. Запись, отпечаток события и выбор шутки полностью
/// воспроизводятся по своим ключам: нет зависимости от порядка вызовов, глобального ГПСЧ,
/// системных часов, глобальных идентификаторов, строковых хешей платформы и текущей культуры.
/// </para>
/// <para>
/// Домен <c>diary</c> отдельный, поэтому дневник не сдвигает существующие миры, расписания
/// событий, СМИ, достижения и golden-снимки.
/// </para>
/// </remarks>
public static class DiarySeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталога тонов и шаблонов (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил оценки интересности и автозаписи (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Метка домена в корневом сиде.</summary>
    public const string DomainTag = "diary";

    /// <summary>Возвращает корневой сид дневника из мирового сида и версий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(DomainTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Вычисляет независимый сид по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (событие, запись, место).</param>
    /// <param name="epoch">Номер эпохи или игровая секунда.</param>
    /// <param name="index">Номер броска или слота.</param>
    public static ulong For(ulong root, DiarySeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>
    /// Вычисляет сид по строковому ключу сущности (друг, планета, контракт, достижение и т.п.).
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="entityKey">Стабильный строковый ключ сущности.</param>
    /// <param name="epoch">Номер эпохи или игровая секунда.</param>
    /// <param name="index">Номер броска или слота.</param>
    public static ulong ForEntity(ulong root, DiarySeedPurpose purpose, string entityKey, long epoch, int index)
        => For(root, purpose, SeedHelper.FromString(entityKey ?? string.Empty), epoch, index);

    /// <summary>Смешивает произвольное значение (финализатор SplitMix64).</summary>
    /// <param name="value">Значение для перемешивания.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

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

    /// <summary>Приводит хеш к числу с плавающей точкой в диапазоне [0; 1).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static double Ratio(ulong hash) => (hash >> 11) / 9_007_199_254_740_992.0;

    /// <summary>Упаковывает иерархические индексы адреса в 64-битный ключ места.</summary>
    /// <param name="galaxyIndex">Индекс галактики или −1.</param>
    /// <param name="sectorIndex">Индекс сектора или −1.</param>
    /// <param name="systemIndex">Индекс системы или −1.</param>
    /// <param name="planetIndex">Индекс планеты или −1.</param>
    /// <param name="bodyIndex">Индекс тела или −1.</param>
    public static ulong PackPlace(
        int galaxyIndex,
        int sectorIndex,
        int systemIndex,
        int planetIndex,
        int bodyIndex)
        => Mix(
            (ulong)(uint)(galaxyIndex + 1)
            ^ Mix((ulong)(uint)(sectorIndex + 1) * 1_000_003UL)
            ^ Mix((ulong)(uint)(systemIndex + 1) * 1_000_033UL)
            ^ Mix((ulong)(uint)(planetIndex + 1) * 1_000_037UL)
            ^ Mix((ulong)(uint)(bodyIndex + 1) * 1_000_039UL));

    /// <summary>
    /// Преобразует адрес космического события в индексный ключ места дневника.
    /// </summary>
    /// <param name="address">Адрес события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="address"/> равен <see langword="null"/>.</exception>
    public static ulong PackAddress(CosmicEventAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return PackPlace(
            address.GalaxyIndex,
            address.SectorIndex,
            address.SystemIndex,
            address.BodyIndex,
            -1);
    }
}