using DarkSpace.Core.Utils;

namespace DarkSpace.Core.ALife;

/// <summary>Домены независимых потоков/решений A-Life.</summary>
public enum ALifeDomain : ulong
{
    /// <summary>Рынок станции: спрос, запас, шум цены.</summary>
    Market = 1,

    /// <summary>Фракции: казна, стабильность, отношения, цели.</summary>
    Faction = 2,

    /// <summary>Колода/броски событий станции.</summary>
    EventDeck = 3,

    /// <summary>Абстрактный трафик (Phase 2).</summary>
    Traffic = 4,

    /// <summary>Новости и идентификаторы новостей.</summary>
    News = 5,

    /// <summary>Динамические миссии (Phase 2).</summary>
    Missions = 6,

    /// <summary>Директор темпа (Phase 2).</summary>
    Director = 7,

    /// <summary>Офлайн-catch-up (Phase 1).</summary>
    CatchUp = 8,

    /// <summary>Социальные скаляры клетки: безопасность, счастье, процветание.</summary>
    Social = 9,

    /// <summary>Влияние сделок игрока.</summary>
    Trade = 10,

    /// <summary>Жизнь станционного хаба Phase 1: настроение, табло, слухи, «Пока вас не было».</summary>
    StationLife = 11,

    /// <summary>Звёздные войны Phase 3a: объявления, сражения, фронты, блокады, союзы.</summary>
    War = 12,

    /// <summary>Потоки беженцев Phase 3a.</summary>
    Refugee = 13,
}

/// <summary>
/// Stateless-хеши и иерархические сиды A-Life (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Решение полностью определяется кортежем <c>(root, domain, key, epoch, purpose, index)</c>
/// и не зависит от порядка обхода клеток, глобального RNG или строковых хешей .NET.
/// Формула зафиксирована тест-векторами; изменение требует <c>RulesetVersion++</c>.
/// </remarks>
public static class ALifeSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Назначение: детерминированный шум спроса товара за шаг.</summary>
    public const ulong PurposeDemandNoise = 1;

    /// <summary>Назначение: бросок флагов событий станции (фестиваль/забастовка).</summary>
    public const ulong PurposeEventFlags = 2;

    /// <summary>Назначение: детерминированный идентификатор новости.</summary>
    public const ulong PurposeNewsId = 3;

    /// <summary>Назначение: базовые социальные скаляры клетки (индекс поля — index).</summary>
    public const ulong PurposeSocialBaseline = 4;

    /// <summary>Назначение: базовые значения фракции (индекс поля — index).</summary>
    public const ulong PurposeFactionBaseline = 10;

    /// <summary>Назначение: доход/казна фракции.</summary>
    public const ulong PurposeFactionTreasury = 11;

    /// <summary>Назначение: дрейф отношений пары фракций.</summary>
    public const ulong PurposeFactionRelationDrift = 12;

    /// <summary>Назначение: базовые отношения пары фракций.</summary>
    public const ulong PurposeFactionRelationBaseline = 13;

    /// <summary>Назначение: дрейф агрессии фракции.</summary>
    public const ulong PurposeFactionAggression = 14;

    /// <summary>Назначение: выбор цели фракции.</summary>
    public const ulong PurposeFactionGoal = 15;

    /// <summary>Назначение: идентификатор объявленной войны.</summary>
    public const ulong PurposeWarId = 30;

    /// <summary>Назначение: бросок объявления войны.</summary>
    public const ulong PurposeWarDeclareRoll = 31;

    /// <summary>Назначение: шум сражения.</summary>
    public const ulong PurposeWarBattleNoise = 32;

    /// <summary>Назначение: шум силы стороны в сражении.</summary>
    public const ulong PurposeWarPower = 33;

    /// <summary>Назначение: выбор фронтовой системы.</summary>
    public const ulong PurposeWarFront = 34;

    /// <summary>Назначение: бросок заключения союза.</summary>
    public const ulong PurposeWarAllianceRoll = 35;

    /// <summary>Назначение: идентификатор новости войны/дипломатии.</summary>
    public const ulong PurposeWarNews = 36;

    /// <summary>Назначение: идентификатор потока беженцев.</summary>
    public const ulong PurposeRefugeeFlowId = 37;

    /// <summary>Назначение: выбор системы-убежища для беженцев.</summary>
    public const ulong PurposeRefugeeTarget = 38;

    /// <summary>Назначение: идентификатор военного заказа.</summary>
    public const ulong PurposeMilitaryOrderId = 39;

    /// <summary>Корневой сид A-Life из мирового сида, версии контента и версии правил.</summary>
    public static ulong Root(ulong worldSeed, int contentVersion, int rulesetVersion)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("alife"),
            (ulong)(uint)contentVersion,
            (ulong)(uint)rulesetVersion);

    /// <summary>Вычисляет независимый сид решения без аллокаций.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен A-Life.</param>
    /// <param name="key">Ключ сущности (например, <see cref="SystemKey.Pack"/> или индекс фракции).</param>
    /// <param name="epoch">Номер эпохи/шага (неотрицательный).</param>
    /// <param name="purpose">Числовой код назначения решения.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, ALifeDomain domain, ulong key, long epoch, ulong purpose, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)domain + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix(purpose + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>Приводит хеш к вероятности 0..999 permille.</summary>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Приводит хеш к целому в диапазоне [<paramref name="minInclusive"/>; <paramref name="maxExclusive"/>).</summary>
    /// <remarks>Пустой диапазон (<paramref name="maxExclusive"/> ≤ <paramref name="minInclusive"/>) возвращает нижнюю границу.</remarks>
    public static int Range(ulong hash, int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            return minInclusive;
        }

        ulong range = (ulong)(maxExclusive - minInclusive);
        return minInclusive + (int)(hash % range);
    }

    /// <summary>Симметричный шум в диапазоне [−<paramref name="amplitude"/>; +<paramref name="amplitude"/>].</summary>
    public static int Signed(ulong hash, int amplitude)
        => amplitude <= 0 ? 0 : Range(hash, -amplitude, amplitude + 1);
}
