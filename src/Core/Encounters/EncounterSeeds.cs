using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Encounters;

/// <summary>Домены независимых stateless-потоков встреч.</summary>
public enum EncounterDomain : ulong
{
    /// <summary>Расписание слотов: шанс появления, взвешенный выбор типа.</summary>
    Schedule = 1,

    /// <summary>Производные сид и идентификатор экземпляра.</summary>
    Placement = 2,

    /// <summary>Детерминированный бросок исхода выбора.</summary>
    Outcome = 3,

    /// <summary>Вариации текста/шуток (задел на следующие фазы).</summary>
    Flavor = 4,
}

/// <summary>
/// Иерархические stateless-сиды и хеши модуля «Сигналы бедствия и встречи».
/// </summary>
/// <remarks>
/// <para>
/// Корневой сид выводится из <c>(worldSeed, contentVersion, rulesetVersion)</c>, ключ системы —
/// из <c>(galaxyIndex, systemIndex)</c>, а решения — из домена, назначения и номера слота/броска.
/// Строковые хеши .NET, системный ГПСЧ и часы реального времени не используются.
/// </para>
/// <para>
/// Формула зафиксирована; изменение состава каталога или правил требует увеличения
/// <see cref="ContentVersion"/> или <see cref="RulesetVersion"/>.
/// </para>
/// </remarks>
public static class EncounterSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталога встреч (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Текущая версия правил/формул порождения (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: бросок шанса появления встречи в слоте.</summary>
    public const ulong PurposeSpawnRoll = 1;

    /// <summary>Назначение: бросок появления дополнительной встречи в слоте.</summary>
    public const ulong PurposeExtraSpawn = 2;

    /// <summary>Назначение: взвешенный выбор типа встречи (база для нескольких кандидатов).</summary>
    public const ulong PurposeTypePick = 3;

    /// <summary>Назначение: производный сид экземпляра (размещение, радиус, сигнатура).</summary>
    public const ulong PurposeInstanceSeed = 4;

    /// <summary>Назначение: стабильный идентификатор экземпляра.</summary>
    public const ulong PurposeIdentity = 5;

    /// <summary>Назначение: бросок выбора варианта исхода в выбранном действии.</summary>
    public const ulong PurposeOutcomeRoll = 10;

    /// <summary>
    /// Возвращает корневой сид модуля встреч из мирового сида и версий контента/правил.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="contentVersion">Версия контента (значения &lt; 1 приводятся к 1).</param>
    /// <param name="rulesetVersion">Версия правил (значения &lt; 1 приводятся к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion = ContentVersion, int rulesetVersion = RulesetVersion)
    {
        ulong safeContent = contentVersion < 1 ? 1UL : (ulong)(uint)contentVersion;
        ulong safeRules = rulesetVersion < 1 ? 1UL : (ulong)(uint)rulesetVersion;
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("encounters"),
            safeContent,
            safeRules);
    }

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    public static ulong PackSystem(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>
    /// Вычисляет независимый сид решения по корню, домену, ключу системы, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид (<see cref="Root"/>) или сид экземпляра.</param>
    /// <param name="domain">Домен потока.</param>
    /// <param name="key">Ключ системы (<see cref="PackSystem"/>) или идентификатор экземпляра.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер слота/броска (отрицательные значения приводятся к 0).</param>
    public static ulong For(ulong root, EncounterDomain domain, ulong key, ulong purpose, long index)
    {
        ulong safeIndex = index < 0 ? 0UL : (ulong)index;
        ulong h = Mix(root ^ Mix((ulong)domain + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(purpose + GoldenGamma));
        h = Mix(h ^ Mix(safeIndex + GoldenGamma));
        return h;
    }

    /// <summary>Возвращает вероятность 0..9999 (базисные пункты) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int BasisPoints(ulong hash) => (int)(hash % 10000UL);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
