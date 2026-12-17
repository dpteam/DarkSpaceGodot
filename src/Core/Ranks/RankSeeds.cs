using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Ranks;

/// <summary>
/// Иерархические stateless-сиды модуля знаков отличия и рангов (SplitMix64).
/// </summary>
/// <remarks>
/// <para>
/// Тег <c>"rank-badges"</c> не пересекается с другими модулями, поэтому новые сиды не сдвигают
/// существующие миры, генераторы и golden-снимки. Все значения выводятся из
/// <c>(worldSeed, purpose, key, salt, index)</c> и не зависят от порядка вызовов, системных часов,
/// строковых хешей .NET и культуры.
/// </para>
/// <para>
/// Сиды влияют только на косметику (детерминированные «сияния» повышений и акценты карточек)
/// и не меняют правила выдачи знаков, баллы или ранги.
/// </para>
/// </remarks>
public static class RankSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Тег корневого сида модуля.</summary>
    public const string RootTag = "rank-badges";

    /// <summary>Версия контента каталога (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил рангов и степеней (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Возвращает корневой сид модуля из мирового сида, тега и версий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(RootTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Стабильный 64-битный ключ идентификатора знака.</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    public static ulong BadgeKey(string? badgeId) => SeedHelper.FromString(badgeId ?? string.Empty);

    /// <summary>Стабильный 64-битный ключ события.</summary>
    /// <param name="kind">Событие.</param>
    public static ulong EventKey(RankEventKind kind) => (ulong)(uint)kind;

    /// <summary>
    /// Вычисляет независимый сид по корню, назначению, ключу, соли и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="purpose">Назначение сида.</param>
    /// <param name="key">Ключ знака/события.</param>
    /// <param name="salt">Дополнительная соль (например, секунда или степень).</param>
    /// <param name="index">Номер варианта.</param>
    public static ulong For(ulong root, RankSeedPurpose purpose, ulong key, ulong salt, int index)
    {
        ulong hash = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        hash = Mix(hash ^ Mix(key + GoldenGamma));
        hash = Mix(hash ^ Mix(salt + GoldenGamma));
        hash = Mix(hash ^ Mix((ulong)(uint)index + GoldenGamma));
        return hash;
    }

    /// <summary>Детерминированный сид «сияния» повышения степени знака.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="badgeId">Идентификатор знака.</param>
    /// <param name="degree">Новая степень (1-based).</param>
    /// <param name="gameSecond">Игровая секунда события (отрицательная считается нулём).</param>
    public static ulong PromotionFlourish(ulong root, string badgeId, int degree, long gameSecond)
    {
        ulong safeSecond = gameSecond < 0 ? 0UL : (ulong)gameSecond;
        return For(root, RankSeedPurpose.PromotionFlourish, BadgeKey(badgeId), safeSecond, degree);
    }

    /// <summary>Детерминированный сид «сияния» повышения ранга.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="rank">Новый ранг (1…10).</param>
    /// <param name="gameSecond">Игровая секунда события (отрицательная считается нулём).</param>
    public static ulong RankFlourish(ulong root, int rank, long gameSecond)
    {
        ulong safeSecond = gameSecond < 0 ? 0UL : (ulong)gameSecond;
        return For(root, RankSeedPurpose.RankFlourish, (ulong)(uint)rank, safeSecond, 0);
    }

    /// <summary>Детерминированный индекс акцентной палитры карточки знака.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="badgeId">Идентификатор знака.</param>
    /// <returns>Индекс в диапазоне <c>0 .. AccentPaletteSize - 1</c>.</returns>
    public static int AccentIndex(ulong root, string badgeId)
        => (int)(For(root, RankSeedPurpose.Accent, BadgeKey(badgeId), 0UL, 0) % (ulong)RankLimits.AccentPaletteSize);

    /// <summary>Детерминированно выбирает вариант из <paramref name="count"/> по хешу.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="count">Число вариантов; неположительное значение даёт 0.</param>
    public static int Choice(ulong hash, int count)
        => count <= 0 ? 0 : (int)(hash % (ulong)count);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
