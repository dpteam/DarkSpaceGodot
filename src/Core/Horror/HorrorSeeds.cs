using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Horror;

/// <summary>Домены независимых stateless-потоков хоррорного модуля.</summary>
public enum HorrorDomain : ulong
{
    /// <summary>Расписание: шанс появления, взвешенный выбор расы.</summary>
    Schedule = 1,

    /// <summary>Размещение: производный сид и идентификатор встречи.</summary>
    Placement = 2,

    /// <summary>Эскалация стадий и предупреждения.</summary>
    Escalation = 3,

    /// <summary>Плен, попытки побега и выкуп.</summary>
    Captivity = 4,

    /// <summary>Награды и лут.</summary>
    Reward = 5,

    /// <summary>Текст и вариации лора.</summary>
    Flavor = 6,
}

/// <summary>
/// Иерархические stateless-сиды и хеши модуля хоррорных рас.
/// </summary>
/// <remarks>
/// <para>
/// Корневой сид выводится из <c>(worldSeed, contentVersion, rulesetVersion)</c>, ключ места — из
/// <c>(bodyIndex, siteIndex)</c>, а решения — из домена, ключа места, назначения и номера слота/броска.
/// Системные часы, системный ГПСЧ и строковые хеши .NET не используются.
/// </para>
/// <para>
/// Формула зафиксирована; изменение состава каталога или правил требует увеличения
/// <see cref="ContentVersion"/> или <see cref="RulesetVersion"/>.
/// </para>
/// </remarks>
public static class HorrorSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталога хоррора (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Текущая версия правил/формул хоррора (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: бросок шанса появления хоррорной встречи в слоте.</summary>
    public const ulong PurposeSpawnRoll = 1;

    /// <summary>Назначение: взвешенный выбор расы.</summary>
    public const ulong PurposeRacePick = 2;

    /// <summary>Назначение: производный сид экземпляра.</summary>
    public const ulong PurposeInstanceSeed = 3;

    /// <summary>Назначение: стабильный идентификатор встречи.</summary>
    public const ulong PurposeIdentity = 4;

    /// <summary>Назначение: бросок эскалации/предупреждения.</summary>
    public const ulong PurposeStageRoll = 5;

    /// <summary>Назначение: бросок исхода действия в плену.</summary>
    public const ulong PurposeCaptivityRoll = 10;

    /// <summary>Назначение: бросок награды.</summary>
    public const ulong PurposeRewardRoll = 11;

    /// <summary>
    /// Возвращает корневой сид модуля хоррора из мирового сида и версий контента/правил.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="contentVersion">Версия контента (значения &lt; 1 приводятся к 1).</param>
    /// <param name="rulesetVersion">Версия правил (значения &lt; 1 приводятся к 1).</param>
    public static ulong Root(
        ulong worldSeed,
        int contentVersion = ContentVersion,
        int rulesetVersion = RulesetVersion)
    {
        ulong safeContent = contentVersion < 1 ? 1UL : (ulong)(uint)contentVersion;
        ulong safeRules = rulesetVersion < 1 ? 1UL : (ulong)(uint)rulesetVersion;
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("horror"),
            safeContent,
            safeRules);
    }

    /// <summary>Упаковывает индексы тела и места в 64-битный ключ.</summary>
    /// <param name="bodyIndex">Индекс тела/планеты (отрицательные значения приводятся к 0).</param>
    /// <param name="siteIndex">Индекс места внутри тела (отрицательные значения приводятся к 0).</param>
    public static ulong PackSite(int bodyIndex, int siteIndex)
    {
        uint safeBody = bodyIndex < 0 ? 0U : (uint)bodyIndex;
        uint safeSite = siteIndex < 0 ? 0U : (uint)siteIndex;
        return ((ulong)safeBody << 32) | safeSite;
    }

    /// <summary>
    /// Вычисляет независимый сид решения по корню, домену, ключу места, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид (<see cref="Root"/>) или сид экземпляра.</param>
    /// <param name="domain">Домен потока.</param>
    /// <param name="key">Ключ места (<see cref="PackSite"/>) или идентификатор встречи.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер слота/броска (отрицательные значения приводятся к 0).</param>
    public static ulong For(ulong root, HorrorDomain domain, ulong key, ulong purpose, long index)
    {
        ulong safeIndex = index < 0 ? 0UL : (ulong)index;
        ulong hash = Mix(root ^ Mix((ulong)domain + GoldenGamma));
        hash = Mix(hash ^ Mix(key + GoldenGamma));
        hash = Mix(hash ^ Mix(purpose + GoldenGamma));
        hash = Mix(hash ^ Mix(safeIndex + GoldenGamma));
        return hash;
    }

    /// <summary>Возвращает вероятность 0..9999 (базисные пункты) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int BasisPoints(ulong hash) => (int)(hash % 10000UL);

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