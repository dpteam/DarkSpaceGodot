using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Sectants;

/// <summary>Назначения stateless-сидов модуля Сектантов.</summary>
public enum SectantSeedPurpose : ulong
{
    /// <summary>Бросок появления сигнала радара.</summary>
    RadarScan = 1,

    /// <summary>Выбор типа сигнала радара.</summary>
    RadarKind = 2,

    /// <summary>Выбор артефакта или инструмента.</summary>
    ArtifactPick = 3,

    /// <summary>Сила засады и радиопомех.</summary>
    AmbushRoll = 4,

    /// <summary>Штраф отношений за кражу артефакта.</summary>
    TheftPenalty = 5,

    /// <summary>Успех и размер пиратского налёта.</summary>
    RaidRoll = 6,

    /// <summary>Выбор пиратской активности.</summary>
    RaidPick = 7,

    /// <summary>Локальное название пряности.</summary>
    SpiceName = 8,

    /// <summary>Локальная цена пряности.</summary>
    SpicePrice = 9,

    /// <summary>Случайная составляющая награды знака отличия.</summary>
    BadgeRoll = 10,
}

/// <summary>
/// Иерархические stateless-сиды модуля Сектантов (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// Сиды выводятся из <c>(worldSeed, contentVersion, rulesetVersion)</c> и кортежа
/// <c>(purpose, key, epoch, index)</c>. Нет зависимости от системных часов, глобального ГПСЧ,
/// <c>Guid</c>, строковых хешей платформы или текущей культуры.
/// </remarks>
public static class SectantSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталога; входит в корневой сид.</summary>
    public const int ContentVersion = 1;

    /// <summary>Текущая версия правил; входит в корневой сид.</summary>
    public const int RulesetVersion = 1;

    /// <summary>Возвращает корневой сид модуля с текущими версиями контента и правил.</summary>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion, RulesetVersion);

    /// <summary>Возвращает корневой сид модуля из мирового сида и версий контента/правил.</summary>
    public static ulong Root(ulong worldSeed, int contentVersion, int rulesetVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        ulong safeRules = rulesetVersion <= 0 ? 1UL : (ulong)(uint)rulesetVersion;
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("sectants"),
            safeContent,
            safeRules);
    }

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    public static ulong PackSystem(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>Упаковывает ключ планеты в 64-битный ключ.</summary>
    public static ulong PackPlanet(int galaxyIndex, int systemIndex, int planetIndex)
        => ((ulong)(uint)galaxyIndex << 42)
            | ((ulong)(uint)systemIndex << 16)
            | (uint)(planetIndex & 0xFFFF);

    /// <summary>Вычисляет независимый сид по корню, назначению, ключу, эпохе и индексу.</summary>
    public static ulong For(ulong root, SectantSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Приводит хеш к вероятности 0..999 permille.</summary>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Приводит хеш к целому в диапазоне [<paramref name="minInclusive"/>; <paramref name="maxExclusive"/>).</summary>
    public static int Range(ulong hash, int minInclusive, int maxExclusive)
    {
        int min = minInclusive;
        int max = maxExclusive;
        if (max <= min)
        {
            return min;
        }

        ulong range = (ulong)(max - min);
        return min + (int)(hash % range);
    }

    /// <summary>Возвращает упакованный ключ из строкового идентификатора для локальных названий.</summary>
    public static ulong PackText(string text) => SeedHelper.FromString(text);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}