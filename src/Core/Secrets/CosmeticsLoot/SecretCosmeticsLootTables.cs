using System;
using System.Collections.Generic;
using DarkSpace.Core.PlayerEditor;

namespace DarkSpace.Core.Secrets.CosmeticsLoot;

/// <summary>
/// Таблицы лута секретных находок: квоты типов мест, веса редкости по типу места, совместимость
/// источника предмета с типом места и число фрагментов по редкости.
/// </summary>
/// <remarks>
/// <para>
/// Все таблицы статические и не зависят от культуры, времени и рантайма: результат полностью
/// определяется аргументами. Веса заданы в базисных пунктах (сумма <see cref="WeightSum"/> = 10000)
/// и используются как для отсева типов мест при раскладке, так и для редкости пустых мест.
/// </para>
/// </remarks>
public static class SecretCosmeticsLootTables
{
    /// <summary>Сумма весов редкости для каждого типа места (базисные пункты).</summary>
    public const int WeightSum = 10_000;

    /// <summary>Минимальное число фрагментов у находки (обычная редкость).</summary>
    public const int MinFragmentCount = 1;

    /// <summary>Максимальное число фрагментов у находки (легендарная редкость).</summary>
    public const int MaxFragmentCount = 4;

    // Порядок строк совпадает с SecretCosmeticsLootSiteKind, столбцов — с SecretCosmeticRarity.
    private static readonly int[][] RarityWeights =
    {
        new[] { 4000, 3200, 2200, 600 },  // Ruins
        new[] { 2400, 3300, 2900, 1400 }, // DerelictShip
        new[] { 4600, 3200, 2200, 0 },    // PirateCache: легендарных тайников не бывает
        new[] { 1500, 2800, 3400, 2300 }, // PlanemoAnomaly
        new[] { 5600, 3000, 1400, 0 },    // SettlementSecret: легендарное в поселениях не прячут
    };

    // Квоты типов мест на мир: сумма равна SiteSpan (144), каждый тип гарантированно встречается.
    private static readonly int[] KindQuotas = { 34, 26, 28, 30, 26 };

    private static readonly SecretCosmeticsLootSiteKind[] RuinsKinds =
    {
        SecretCosmeticsLootSiteKind.Ruins,
        SecretCosmeticsLootSiteKind.SettlementSecret,
    };

    private static readonly SecretCosmeticsLootSiteKind[] AnomalyKinds =
    {
        SecretCosmeticsLootSiteKind.PlanemoAnomaly,
        SecretCosmeticsLootSiteKind.DerelictShip,
    };

    private static readonly SecretCosmeticsLootSiteKind[] PirateKinds =
    {
        SecretCosmeticsLootSiteKind.PirateCache,
        SecretCosmeticsLootSiteKind.DerelictShip,
    };

    private static readonly SecretCosmeticsLootSiteKind[] OrphanPlanetKinds =
    {
        SecretCosmeticsLootSiteKind.PlanemoAnomaly,
        SecretCosmeticsLootSiteKind.Ruins,
    };

    private static readonly SecretCosmeticsLootSiteKind[] EventSecretKinds =
    {
        SecretCosmeticsLootSiteKind.SettlementSecret,
        SecretCosmeticsLootSiteKind.PlanemoAnomaly,
    };

    private static readonly SecretCosmeticsLootSiteKind[] RewardKinds =
    {
        SecretCosmeticsLootSiteKind.SettlementSecret,
        SecretCosmeticsLootSiteKind.PirateCache,
    };

    /// <summary>Все типы мест в порядке интерфейса.</summary>
    public static IReadOnlyList<SecretCosmeticsLootSiteKind> AllKinds { get; } =
        Enum.GetValues<SecretCosmeticsLootSiteKind>();

    /// <summary>Все редкости по возрастанию.</summary>
    public static IReadOnlyList<SecretCosmeticRarity> AllRarities { get; } =
        Enum.GetValues<SecretCosmeticRarity>();

    /// <summary>
    /// Вес редкости для типа места в базисных пунктах. Ноль означает, что такая редкость в этом
    /// типе места не встречается.
    /// </summary>
    /// <param name="kind">Тип места.</param>
    /// <param name="rarity">Редкость находки.</param>
    /// <returns>Вес 0..<see cref="WeightSum"/>; 0 для неизвестных значений перечислений.</returns>
    public static int RarityWeight(SecretCosmeticsLootSiteKind kind, SecretCosmeticRarity rarity)
    {
        int kindIndex = (int)kind;
        int rarityIndex = (int)rarity;
        if (kindIndex < 0 || kindIndex >= RarityWeights.Length)
        {
            return 0;
        }

        int[] row = RarityWeights[kindIndex];
        return rarityIndex < 0 || rarityIndex >= row.Length ? 0 : row[rarityIndex];
    }

    /// <summary>Встречается ли редкость в местах указанного типа.</summary>
    /// <param name="kind">Тип места.</param>
    /// <param name="rarity">Редкость находки.</param>
    /// <returns><see langword="true"/>, если вес редкости больше нуля.</returns>
    public static bool AllowsRarity(SecretCosmeticsLootSiteKind kind, SecretCosmeticRarity rarity)
        => RarityWeight(kind, rarity) > 0;

    /// <summary>
    /// Детерминированно переводит бросок 0..<see cref="WeightSum"/>−1 в редкость по таблице типа места.
    /// </summary>
    /// <param name="kind">Тип места.</param>
    /// <param name="rollBps">Бросок в базисных пунктах (зажимается в 0..<see cref="WeightSum"/>−1).</param>
    /// <returns>Выпавшая редкость; для неизвестного типа места — <see cref="SecretCosmeticRarity.Common"/>.</returns>
    public static SecretCosmeticRarity RarityForRoll(SecretCosmeticsLootSiteKind kind, int rollBps)
    {
        int kindIndex = (int)kind;
        if (kindIndex < 0 || kindIndex >= RarityWeights.Length)
        {
            return SecretCosmeticRarity.Common;
        }

        int roll = Math.Clamp(rollBps, 0, WeightSum - 1);
        int[] row = RarityWeights[kindIndex];
        int cumulative = 0;
        SecretCosmeticRarity last = SecretCosmeticRarity.Common;
        for (int i = 0; i < row.Length; i++)
        {
            int weight = row[i];
            if (weight <= 0)
            {
                continue;
            }

            last = (SecretCosmeticRarity)i;
            cumulative += weight;
            if (roll < cumulative)
            {
                return last;
            }
        }

        return last;
    }

    /// <summary>
    /// Типы мест, совместимые с источником предмета (например, пиратский тайник — тайник или
    /// затонувший корабль).
    /// </summary>
    /// <param name="source">Источник находки из каталога косметики.</param>
    /// <returns>Непустой список типов мест; для неизвестного источника — все типы.</returns>
    public static IReadOnlyList<SecretCosmeticsLootSiteKind> AllowedKinds(SecretCosmeticSource source) => source switch
    {
        SecretCosmeticSource.Ruins => RuinsKinds,
        SecretCosmeticSource.Anomaly => AnomalyKinds,
        SecretCosmeticSource.PirateCache => PirateKinds,
        SecretCosmeticSource.OrphanPlanet => OrphanPlanetKinds,
        SecretCosmeticSource.EventSecret => EventSecretKinds,
        SecretCosmeticSource.Reward => RewardKinds,
        _ => AllKinds,
    };

    /// <summary>Совместим ли тип места с источником находки.</summary>
    /// <param name="source">Источник находки.</param>
    /// <param name="kind">Тип места.</param>
    /// <returns><see langword="true"/>, если тип места входит в список допустимых для источника.</returns>
    public static bool IsSourceCompatible(SecretCosmeticSource source, SecretCosmeticsLootSiteKind kind)
    {
        IReadOnlyList<SecretCosmeticsLootSiteKind> kinds = AllowedKinds(source);
        for (int i = 0; i < kinds.Count; i++)
        {
            if (kinds[i] == kind)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Сколько фрагментов нужно собрать, чтобы получить предмет указанной редкости.
    /// </summary>
    /// <param name="rarity">Редкость находки.</param>
    /// <returns>1 для обычной, 2 для необычной, 3 для редкой, 4 для легендарной.</returns>
    public static int FragmentRequirement(SecretCosmeticRarity rarity) => rarity switch
    {
        SecretCosmeticRarity.Common => 1,
        SecretCosmeticRarity.Uncommon => 2,
        SecretCosmeticRarity.Rare => 3,
        SecretCosmeticRarity.Legendary => MaxFragmentCount,
        _ => MinFragmentCount,
    };

    /// <summary>Сколько мест указанного типа приходится на один мир.</summary>
    /// <param name="kind">Тип места.</param>
    /// <returns>Квота 0..<see cref="SecretCosmeticsLootCatalog.SiteSpan"/>; 0 для неизвестного типа.</returns>
    public static int KindQuota(SecretCosmeticsLootSiteKind kind)
    {
        int index = (int)kind;
        return index < 0 || index >= KindQuotas.Length ? 0 : KindQuotas[index];
    }

    /// <summary>
    /// Строит не перемешанный пул типов мест на один мир (ровно <see cref="SecretCosmeticsLootCatalog.SiteSpan"/>
    /// элементов). Раскладка перемешивает копию этого пула детерминированно по мировому сиду.
    /// </summary>
    /// <returns>Новый массив типов мест с квотами <see cref="KindQuota"/>.</returns>
    public static SecretCosmeticsLootSiteKind[] BuildKindPool()
    {
        var pool = new SecretCosmeticsLootSiteKind[SecretCosmeticsLootCatalog.SiteSpan];
        int cursor = 0;
        for (int kindIndex = 0; kindIndex < KindQuotas.Length; kindIndex++)
        {
            var kind = (SecretCosmeticsLootSiteKind)kindIndex;
            for (int n = 0; n < KindQuotas[kindIndex]; n++)
            {
                pool[cursor++] = kind;
            }
        }

        return pool;
    }

    /// <summary>Русское название типа места для слухов, сканера и панели.</summary>
    /// <param name="kind">Тип места.</param>
    /// <returns>Название в именительном падеже.</returns>
    public static string KindTitle(SecretCosmeticsLootSiteKind kind) => kind switch
    {
        SecretCosmeticsLootSiteKind.Ruins => "руины",
        SecretCosmeticsLootSiteKind.DerelictShip => "затонувший корабль",
        SecretCosmeticsLootSiteKind.PirateCache => "пиратский тайник",
        SecretCosmeticsLootSiteKind.PlanemoAnomaly => "планемо-аномалия",
        SecretCosmeticsLootSiteKind.SettlementSecret => "секрет поселения",
        _ => "неизвестное место",
    };

    /// <summary>Название редкости из каталога секретной косметики.</summary>
    /// <param name="rarity">Редкость.</param>
    /// <returns>Русское название редкости.</returns>
    public static string RarityTitle(SecretCosmeticRarity rarity) => SecretCosmeticsCatalog.RarityTitle(rarity);
}
