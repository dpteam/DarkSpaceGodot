using System;
using System.Collections.Generic;
using DarkSpace.Core.PlayerEditor;

namespace DarkSpace.Core.Secrets.CosmeticsLoot;

/// <summary>Прогресс по одному типу места: сколько мест обследовано и сколько предметов собрано.</summary>
/// <param name="Kind">Тип места.</param>
/// <param name="SitesTotal">Всего мест этого типа в мире (включая пустые).</param>
/// <param name="SitesExplored">Обследовано мест этого типа.</param>
/// <param name="ItemsTotal">Сколько предметов имеют первое место этого типа.</param>
/// <param name="ItemsFound">Сколько из них уже в коллекции.</param>
public sealed record SecretCosmeticsLootKindProgress(
    SecretCosmeticsLootSiteKind Kind,
    int SitesTotal,
    int SitesExplored,
    int ItemsTotal,
    int ItemsFound);

/// <summary>Прогресс по редкости: сколько предметов найдено из скольких.</summary>
/// <param name="Rarity">Редкость находок.</param>
/// <param name="ItemsTotal">Всего предметов этой редкости.</param>
/// <param name="ItemsFound">Сколько из них уже в коллекции.</param>
public sealed record SecretCosmeticsLootRarityProgress(
    SecretCosmeticRarity Rarity,
    int ItemsTotal,
    int ItemsFound);

/// <summary>
/// Снимок прогресса коллекции и исследования мира: находки, фрагменты, обследованные места и
/// разбивка по типам мест и редкостям.
/// </summary>
/// <param name="ItemsFound">Найдено предметов.</param>
/// <param name="ItemsTotal">Всего предметов в каталоге.</param>
/// <param name="FragmentsCollected">Собрано фрагментов.</param>
/// <param name="FragmentsTotal">Всего фрагментов по каталогу.</param>
/// <param name="SitesExplored">Обследовано мест.</param>
/// <param name="SitesTotal">Всего мест в мире (<see cref="SecretCosmeticsLootCatalog.SiteSpan"/>).</param>
/// <param name="ByKind">Разбивка по типам мест в порядке перечисления.</param>
/// <param name="ByRarity">Разбивка по редкостям в порядке возрастания.</param>
public sealed record SecretCosmeticsLootProgress(
    int ItemsFound,
    int ItemsTotal,
    int FragmentsCollected,
    int FragmentsTotal,
    int SitesExplored,
    int SitesTotal,
    IReadOnlyList<SecretCosmeticsLootKindProgress> ByKind,
    IReadOnlyList<SecretCosmeticsLootRarityProgress> ByRarity)
{
    /// <summary>Процент найденных предметов (0..100); 0 при пустом каталоге.</summary>
    public int ItemPercent => Percent(ItemsFound, ItemsTotal);

    /// <summary>Процент собранных фрагментов (0..100); 0 при пустом каталоге.</summary>
    public int FragmentPercent => Percent(FragmentsCollected, FragmentsTotal);

    /// <summary>Процент обследованных мест (0..100).</summary>
    public int SitePercent => Percent(SitesExplored, SitesTotal);

    /// <summary>Все ли предметы каталога найдены.</summary>
    public bool IsComplete => ItemsTotal > 0 && ItemsFound >= ItemsTotal;

    /// <summary>
    /// Считает прогресс по состоянию коллекции, журналу и мировому сиду. Метод не меняет аргументы;
    /// при <see langword="null"/> коллекция и журнал считаются пустыми.
    /// </summary>
    /// <param name="cosmetics">Коллекция находок (может быть <see langword="null"/>).</param>
    /// <param name="ledger">Журнал исследования мира (может быть <see langword="null"/>).</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Снимок прогресса.</returns>
    public static SecretCosmeticsLootProgress Compute(
        SecretCosmeticsState? cosmetics,
        SecretCosmeticsLootLedger? ledger,
        ulong worldSeed)
    {
        IReadOnlyList<SecretCosmeticsLootSite> sites = SecretCosmeticsLootCatalog.Layout(worldSeed);
        var kindTotals = new int[SecretCosmeticsLootTables.AllKinds.Count];
        var kindExplored = new int[SecretCosmeticsLootTables.AllKinds.Count];
        var kindItemsTotal = new int[SecretCosmeticsLootTables.AllKinds.Count];
        var kindItemsFound = new int[SecretCosmeticsLootTables.AllKinds.Count];
        var rarityTotals = new int[SecretCosmeticsLootTables.AllRarities.Count];
        var rarityFound = new int[SecretCosmeticsLootTables.AllRarities.Count];

        foreach (SecretCosmeticsLootSite site in sites)
        {
            int kindIndex = (int)site.Kind;
            if (kindIndex >= 0 && kindIndex < kindTotals.Length)
            {
                kindTotals[kindIndex]++;
                if (ledger is not null && ledger.IsVisited(site.SiteIndex))
                {
                    kindExplored[kindIndex]++;
                }
            }
        }

        int fragmentsCollected = 0;
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            int rarityIndex = (int)item.Rarity;
            bool found = cosmetics is not null && cosmetics.IsOwned(item.Key);
            if (rarityIndex >= 0 && rarityIndex < rarityTotals.Length)
            {
                rarityTotals[rarityIndex]++;
                if (found)
                {
                    rarityFound[rarityIndex]++;
                }
            }

            SecretCosmeticsLootSite? primary = SecretCosmeticsLootCatalog.PrimarySite(worldSeed, item.Key);
            if (primary.HasValue)
            {
                int kindIndex = (int)primary.Value.Kind;
                if (kindIndex >= 0 && kindIndex < kindItemsTotal.Length)
                {
                    kindItemsTotal[kindIndex]++;
                    if (found)
                    {
                        kindItemsFound[kindIndex]++;
                    }
                }
            }

            int required = SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
            fragmentsCollected += Math.Clamp(ledger?.FragmentCount(item.Key) ?? 0, 0, required);
        }

        var byKind = new List<SecretCosmeticsLootKindProgress>(kindTotals.Length);
        for (int i = 0; i < kindTotals.Length; i++)
        {
            byKind.Add(new SecretCosmeticsLootKindProgress(
                (SecretCosmeticsLootSiteKind)i,
                kindTotals[i],
                kindExplored[i],
                kindItemsTotal[i],
                kindItemsFound[i]));
        }

        var byRarity = new List<SecretCosmeticsLootRarityProgress>(rarityTotals.Length);
        for (int i = 0; i < rarityTotals.Length; i++)
        {
            byRarity.Add(new SecretCosmeticsLootRarityProgress(
                (SecretCosmeticRarity)i,
                rarityTotals[i],
                rarityFound[i]));
        }

        int itemsTotal = SecretCosmeticsCatalog.Count;
        int itemsFound = cosmetics?.FoundCount ?? 0;
        int fragmentsTotal = SecretCosmeticsLootCatalog.TotalFragmentSites();
        int sitesExplored = Math.Clamp(ledger?.VisitedCount ?? 0, 0, SecretCosmeticsLootCatalog.SiteSpan);

        return new SecretCosmeticsLootProgress(
            Math.Clamp(itemsFound, 0, itemsTotal),
            itemsTotal,
            Math.Clamp(fragmentsCollected, 0, fragmentsTotal),
            fragmentsTotal,
            sitesExplored,
            SecretCosmeticsLootCatalog.SiteSpan,
            byKind,
            byRarity);
    }

    private static int Percent(int value, int total)
        => total <= 0 ? 0 : Math.Clamp((int)((long)value * 100L / total), 0, 100);
}