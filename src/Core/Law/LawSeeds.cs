using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Law;

/// <summary>Назначения stateless-сидов модуля права и розыска.</summary>
public enum LawSeedPurpose : ulong
{
    /// <summary>Идентификатор доказательства/записи инцидента.</summary>
    EvidenceId = 1,

    /// <summary>Бросок вероятности при записи инцидента.</summary>
    IncidentChance = 2,

    /// <summary>Выбор категории свидетеля.</summary>
    WitnessPick = 3,

    /// <summary>Проверка сканирования патрулём.</summary>
    ScanChance = 4,

    /// <summary>Бросок успеха сброса розыска.</summary>
    ResetChance = 5,

    /// <summary>Размер штрафа/взятки (вариация вокруг базы).</summary>
    FineVariation = 6,

    /// <summary>Начальный транспондер.</summary>
    TransponderInit = 7,

    /// <summary>Случайный выбор детали реакции.</summary>
    ResponsePick = 8,
}

/// <summary>
/// Иерархические stateless-сиды модуля права и розыска (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Сиды выводятся из <c>(worldSeed, contentVersion, rulesetVersion)</c> и кортежа
/// <c>(purpose, key, epoch, index)</c>. Нет зависимости от порядка обхода, глобального ГПСЧ,
/// системных часов или строковых хешей платформы: любое решение воспроизводится по сиду
/// и переданной игровой секунде.
/// </remarks>
public static class LawSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталога права (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Текущая версия правил розыска (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Возвращает корневой сид модуля с текущими версиями контента и правил.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion, RulesetVersion);

    /// <summary>Возвращает корневой сид модуля из мирового сида и версий контента/правил.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    /// <param name="rulesetVersion">Версия правил (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion, int rulesetVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        ulong safeRules = rulesetVersion <= 0 ? 1UL : (ulong)(uint)rulesetVersion;
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("law"),
            safeContent,
            safeRules);
    }

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    public static ulong PackSystem(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (система, фракция, место).</param>
    /// <param name="epoch">Номер эпохи/игровой секунды.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, LawSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Приводит хеш к вероятности 0..999 permille.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Приводит хеш к целому в диапазоне [<paramref name="minInclusive"/>; <paramref name="maxExclusive"/>).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="minInclusive">Нижняя граница включительно.</param>
    /// <param name="maxExclusive">Верхняя граница исключительно.</param>
    public static int Range(ulong hash, int minInclusive, int maxExclusive)
    {
        ulong range = (ulong)(maxExclusive - minInclusive);
        return minInclusive + (int)(hash % range);
    }

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
