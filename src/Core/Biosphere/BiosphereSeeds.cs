using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Biosphere;

/// <summary>Домены независимых stateless-потоков биосферы (флора, гиперземли, оазисы).</summary>
public enum BiosphereDomain : ulong
{
    /// <summary>Флора/леса/подлесок.</summary>
    Flora = 1,

    /// <summary>Гипердеревья.</summary>
    HyperTree = 2,

    /// <summary>Гигантская фауна.</summary>
    GiantFauna = 3,

    /// <summary>Оазисы на дюнных планетах.</summary>
    Oasis = 4,

    /// <summary>Состояние/сводка биосферы.</summary>
    State = 5,
}

/// <summary>
/// Иерархические stateless-сиды биосферы (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, planetSeed, domain, purpose, index)</c> и не зависят от порядка
/// вызовов, глобального RNG, системных часов, строковых хешей .NET и культуры. Тег <c>"biosphere"</c>
/// не пересекается с legacy-генераторами, поэтому модуль не сдвигает существующие миры и golden-снимки.
/// </para>
/// <para>
/// Изменение формулы или каталогов требует увеличить <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>.
/// </para>
/// </remarks>
public static class BiosphereSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Тег корневого сида модуля.</summary>
    public const string RootTag = "biosphere";

    /// <summary>Версия контента каталогов модуля (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил генерации модуля (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: климат и плотность флоры.</summary>
    public const ulong PurposeFloraClimate = 1;

    /// <summary>Назначение: патчи/поляны/тропы флоры.</summary>
    public const ulong PurposeFloraPatches = 2;

    /// <summary>Назначение: экземпляры деревьев и подлеска.</summary>
    public const ulong PurposeFloraTrees = 3;

    /// <summary>Назначение: сезонная палитра.</summary>
    public const ulong PurposeFloraSeason = 4;

    /// <summary>Назначение: размещение гипердеревьев.</summary>
    public const ulong PurposeHyperTreePlacement = 5;

    /// <summary>Назначение: параметры гипердерева (ярусы, пещеры, симбиоз).</summary>
    public const ulong PurposeHyperTreeInstance = 6;

    /// <summary>Назначение: выбор вида гипердерева.</summary>
    public const ulong PurposeHyperTreePick = 7;

    /// <summary>Назначение: размещение стад гигантской фауны.</summary>
    public const ulong PurposeFaunaPlacement = 8;

    /// <summary>Назначение: выбор вида гигантской фауны.</summary>
    public const ulong PurposeFaunaPick = 9;

    /// <summary>Назначение: параметры стада/особи гигантской фауны.</summary>
    public const ulong PurposeFaunaInstance = 10;

    /// <summary>Назначение: оценка/броски оазисов.</summary>
    public const ulong PurposeOasisRoll = 11;

    /// <summary>Назначение: размещение оазиса.</summary>
    public const ulong PurposeOasisPlacement = 12;

    /// <summary>Назначение: параметры оазиса (имя, ресурсы, события).</summary>
    public const ulong PurposeOasisInstance = 13;

    /// <summary>
    /// Возвращает корневой сид модуля из мирового сида, версии контента и версии правил.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(RootTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает сид планеты и тип планеты в ключ решения.</summary>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты (числовое значение).</param>
    public static ulong PackPlanet(ulong planetSeed, int planetType)
        => SeedHelper.Combine(planetSeed, (ulong)(uint)planetType);

    /// <summary>
    /// Вычисляет независимый сид решения по корню, домену, ключу, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен модуля.</param>
    /// <param name="key">Упакованный ключ планеты.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер слота/броска.</param>
    public static ulong For(ulong root, BiosphereDomain domain, ulong key, ulong purpose, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)domain + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(purpose + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>Возвращает вероятность 0..9999 (базисные пункты) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int BasisPoints(ulong hash) => (int)(hash % 10000UL);
}
