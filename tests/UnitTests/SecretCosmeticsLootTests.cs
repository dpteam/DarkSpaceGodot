using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Secrets.CosmeticsLoot;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты мирового лута секретных находок: детерминированная раскладка по типам мест,
/// таблицы редкости и фрагментов, подсказки без координат, дубликаты и защита от фарма,
/// JSON журнала, границы и запрещённые API.
/// </summary>
public sealed class SecretCosmeticsLootTests
{
    private const ulong Seed = 20261218UL;

    [Fact]
    public void Layout_IsDeterministicUniqueAndBounded()
    {
        IReadOnlyList<SecretCosmeticsLootSite> first = SecretCosmeticsLootCatalog.Layout(Seed);
        IReadOnlyList<SecretCosmeticsLootSite> second = SecretCosmeticsLootCatalog.Layout(Seed);

        Assert.Equal(SecretCosmeticsLootCatalog.SiteSpan, first.Count);
        Assert.Equal(first.Count, second.Count);
        var indexes = new HashSet<int>();
        var cells = new HashSet<(int, int)>();
        var kindsSeen = new HashSet<SecretCosmeticsLootSiteKind>();
        for (int i = 0; i < first.Count; i++)
        {
            SecretCosmeticsLootSite site = first[i];
            SecretCosmeticsLootSite copy = second[i];
            Assert.Equal(site.WorldSeed, copy.WorldSeed);
            Assert.Equal(site.SiteIndex, copy.SiteIndex);
            Assert.Equal(site.SystemIndex, copy.SystemIndex);
            Assert.Equal(site.BodyIndex, copy.BodyIndex);
            Assert.Equal(site.Kind, copy.Kind);
            Assert.Equal(site.ItemKey, copy.ItemKey);
            Assert.Equal(site.Rarity, copy.Rarity);
            Assert.Equal(site.FragmentIndex, copy.FragmentIndex);
            Assert.Equal(site.FragmentCount, copy.FragmentCount);
            Assert.Equal(site.SiteSeed, copy.SiteSeed);

            Assert.Equal(i, site.SiteIndex);
            Assert.Equal(i / SecretCosmeticsLootCatalog.BodySpan, site.SystemIndex);
            Assert.Equal(i % SecretCosmeticsLootCatalog.BodySpan, site.BodyIndex);
            Assert.InRange(site.SystemIndex, 0, SecretCosmeticsLootCatalog.SystemSpan - 1);
            Assert.InRange(site.BodyIndex, 0, SecretCosmeticsLootCatalog.BodySpan - 1);
            Assert.True(indexes.Add(site.SiteIndex), "индексы мест должны быть уникальны");
            Assert.True(cells.Add((site.SystemIndex, site.BodyIndex)), "ячейки мира должны быть уникальны");
            kindsSeen.Add(site.Kind);
        }

        Assert.Equal(SecretCosmeticsLootCatalog.SiteSpan, indexes.Count);
        Assert.Equal(SecretCosmeticsLootTables.AllKinds.Count, kindsSeen.Count);

        IReadOnlyList<SecretCosmeticsLootSite> other = SecretCosmeticsLootCatalog.Layout(Seed + 1UL);
        bool differs = false;
        for (int i = 0; i < first.Count; i++)
        {
            if (first[i].Kind != other[i].Kind
                || first[i].ItemKey != other[i].ItemKey
                || first[i].Rarity != other[i].Rarity)
            {
                differs = true;
                break;
            }
        }

        Assert.True(differs, "раскладка должна зависеть от мирового сида");

        // Раскладка соседнего мира не должна влиять на исходный мир (нет общего изменяемого состояния).
        IReadOnlyList<SecretCosmeticsLootSite> repeated = SecretCosmeticsLootCatalog.Layout(Seed);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i], repeated[i]);
        }
    }

    [Fact]
    public void Layout_PlacesEveryItemAsCompatibleFragments()
    {
        IReadOnlyList<SecretCosmeticsLootSite> sites = SecretCosmeticsLootCatalog.Layout(Seed);
        var byItem = new Dictionary<string, List<SecretCosmeticsLootSite>>(StringComparer.Ordinal);
        int fragmentSites = 0;
        foreach (SecretCosmeticsLootSite site in sites)
        {
            if (!site.HasItem)
            {
                Assert.False(site.IsFragment);
                Assert.Equal(0, site.FragmentCount);
                continue;
            }

            fragmentSites++;
            if (!byItem.TryGetValue(site.ItemKey, out List<SecretCosmeticsLootSite>? list))
            {
                list = new List<SecretCosmeticsLootSite>();
                byItem[site.ItemKey] = list;
            }

            list.Add(site);
        }

        Assert.Equal(SecretCosmeticsLootCatalog.TotalFragmentSites(), fragmentSites);
        Assert.Equal(SecretCosmeticsCatalog.Count, byItem.Count);

        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            Assert.True(byItem.ContainsKey(item.Key), $"предмет не разложен: {item.Key}");
            List<SecretCosmeticsLootSite> itemSites = byItem[item.Key];
            int required = SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
            Assert.Equal(required, itemSites.Count);

            var fragmentIndexes = new HashSet<int>();
            foreach (SecretCosmeticsLootSite site in itemSites)
            {
                Assert.Equal(item.Rarity, site.Rarity);
                Assert.Equal(required, site.FragmentCount);
                Assert.True(fragmentIndexes.Add(site.FragmentIndex), "номера фрагментов должны быть уникальны");
                Assert.Equal(site.FragmentIndex + 1, site.FragmentNumber);
                Assert.True(
                    SecretCosmeticsLootTables.IsSourceCompatible(item.Source, site.Kind),
                    $"{item.Key}: тип места {site.Kind} не подходит источнику {item.Source}");
                Assert.True(
                    SecretCosmeticsLootTables.AllowsRarity(site.Kind, item.Rarity),
                    $"{item.Key}: таблица редкости не допускает {item.Rarity} в {site.Kind}");
            }

            for (int i = 0; i < required; i++)
            {
                Assert.Contains(i, fragmentIndexes);
            }
        }
    }

    [Fact]
    public void LootTables_WeightsQuotasAndFragmentsAreBounded()
    {
        int poolTotal = 0;
        foreach (SecretCosmeticsLootSiteKind kind in SecretCosmeticsLootTables.AllKinds)
        {
            int sum = 0;
            int nonZero = 0;
            foreach (SecretCosmeticRarity rarity in SecretCosmeticsLootTables.AllRarities)
            {
                int weight = SecretCosmeticsLootTables.RarityWeight(kind, rarity);
                Assert.InRange(weight, 0, SecretCosmeticsLootTables.WeightSum);
                sum += weight;
                if (weight > 0)
                {
                    nonZero++;
                }
            }

            Assert.Equal(SecretCosmeticsLootTables.WeightSum, sum);
            Assert.True(nonZero >= 3, $"тип места {kind} должен покрывать минимум 3 редкости");
            Assert.True(SecretCosmeticsLootTables.KindQuota(kind) > 0);
            poolTotal += SecretCosmeticsLootTables.KindQuota(kind);
        }

        Assert.Equal(SecretCosmeticsLootCatalog.SiteSpan, poolTotal);
        Assert.Equal(0, SecretCosmeticsLootTables.RarityWeight(SecretCosmeticsLootSiteKind.PirateCache, SecretCosmeticRarity.Legendary));
        Assert.Equal(0, SecretCosmeticsLootTables.RarityWeight(SecretCosmeticsLootSiteKind.SettlementSecret, SecretCosmeticRarity.Legendary));
        Assert.Equal(0, SecretCosmeticsLootTables.RarityWeight((SecretCosmeticsLootSiteKind)99, SecretCosmeticRarity.Common));
        Assert.Equal(0, SecretCosmeticsLootTables.RarityWeight(SecretCosmeticsLootSiteKind.Ruins, (SecretCosmeticRarity)99));

        // Бросок переводится в редкость монотонно, крайние значения дают первую/последнюю допустимую.
        foreach (SecretCosmeticsLootSiteKind kind in SecretCosmeticsLootTables.AllKinds)
        {
            SecretCosmeticRarity first = SecretCosmeticsLootTables.RarityForRoll(kind, 0);
            SecretCosmeticRarity last = SecretCosmeticsLootTables.RarityForRoll(kind, SecretCosmeticsLootTables.WeightSum - 1);
            Assert.True(SecretCosmeticsLootTables.AllowsRarity(kind, first));
            Assert.True(SecretCosmeticsLootTables.AllowsRarity(kind, last));

            int previous = -1;
            for (int roll = 0; roll < SecretCosmeticsLootTables.WeightSum; roll += 17)
            {
                int rarityIndex = (int)SecretCosmeticsLootTables.RarityForRoll(kind, roll);
                Assert.True(rarityIndex >= previous, "редкость не должна уменьшаться с ростом броска");
                previous = rarityIndex;
            }
        }

        Assert.Equal(1, SecretCosmeticsLootTables.FragmentRequirement(SecretCosmeticRarity.Common));
        Assert.Equal(2, SecretCosmeticsLootTables.FragmentRequirement(SecretCosmeticRarity.Uncommon));
        Assert.Equal(3, SecretCosmeticsLootTables.FragmentRequirement(SecretCosmeticRarity.Rare));
        Assert.Equal(4, SecretCosmeticsLootTables.FragmentRequirement(SecretCosmeticRarity.Legendary));
        Assert.Equal(1, SecretCosmeticsLootTables.FragmentRequirement((SecretCosmeticRarity)99));

        SecretCosmeticsLootSiteKind[] pool = SecretCosmeticsLootTables.BuildKindPool();
        Assert.Equal(SecretCosmeticsLootCatalog.SiteSpan, pool.Length);
        foreach (SecretCosmeticsLootSiteKind kind in SecretCosmeticsLootTables.AllKinds)
        {
            int count = 0;
            foreach (SecretCosmeticsLootSiteKind entry in pool)
            {
                if (entry == kind)
                {
                    count++;
                }
            }

            Assert.Equal(SecretCosmeticsLootTables.KindQuota(kind), count);
        }
    }

    [Fact]
    public void SiteLookup_AnswersWhatIsHereAndRespectsBounds()
    {
        IReadOnlyList<SecretCosmeticsLootSite> sites = SecretCosmeticsLootCatalog.Layout(Seed);
        foreach (SecretCosmeticsLootSite site in sites)
        {
            SecretCosmeticsLootSite? exact = SecretCosmeticsLootCatalog.SiteAt(Seed, site.SystemIndex, site.BodyIndex);
            Assert.NotNull(exact);
            Assert.Equal(site, exact!.Value);
            Assert.Equal(site, SecretCosmeticsLootCatalog.SiteByIndex(Seed, site.SiteIndex)!.Value);

            SecretCosmeticItem? item = SecretCosmeticsLootCatalog.ItemAt(Seed, site.SystemIndex, site.BodyIndex);
            if (site.HasItem)
            {
                Assert.NotNull(item);
                Assert.Equal(site.ItemKey, item!.Key);
            }
            else
            {
                Assert.Null(item);
            }
        }

        Assert.Null(SecretCosmeticsLootCatalog.SiteAt(Seed, -1, 0));
        Assert.Null(SecretCosmeticsLootCatalog.SiteAt(Seed, SecretCosmeticsLootCatalog.SystemSpan, 0));
        Assert.Null(SecretCosmeticsLootCatalog.SiteAt(Seed, 0, -1));
        Assert.Null(SecretCosmeticsLootCatalog.SiteAt(Seed, 0, SecretCosmeticsLootCatalog.BodySpan));
        Assert.Null(SecretCosmeticsLootCatalog.SiteByIndex(Seed, -1));
        Assert.Null(SecretCosmeticsLootCatalog.SiteByIndex(Seed, SecretCosmeticsLootCatalog.SiteSpan));
        Assert.Null(SecretCosmeticsLootCatalog.PrimarySite(Seed, null));
        Assert.Null(SecretCosmeticsLootCatalog.PrimarySite(Seed, "secret_missing"));
        Assert.Empty(SecretCosmeticsLootCatalog.SitesOf(Seed, "secret_missing"));
        Assert.Equal(0, SecretCosmeticsLootCatalog.RequiredFragmentsOf(null));
        Assert.Equal(0, SecretCosmeticsLootCatalog.RequiredFragmentsOf("secret_missing"));

        // Каждый предмет имеет ровно столько мест, сколько требует его редкость.
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            IReadOnlyList<SecretCosmeticsLootSite> itemSites = SecretCosmeticsLootCatalog.SitesOf(Seed, item.Key);
            Assert.Equal(SecretCosmeticsLootTables.FragmentRequirement(item.Rarity), itemSites.Count);
            Assert.Equal(itemSites[0], SecretCosmeticsLootCatalog.PrimarySite(Seed, item.Key)!.Value);
            Assert.Equal(itemSites.Count, SecretCosmeticsLootCatalog.RequiredFragmentsOf(item.Key));
        }
    }

    [Fact]
    public void Hints_AreDeterministicAndDoNotRevealExactCoordinates()
    {
        SecretCosmeticItem item = SecretCosmeticsCatalog.Find("secret_helm_void_horn")!;
        string rumor = SecretCosmeticsLootHints.RumorFor(Seed, item.Key);
        Assert.Equal(rumor, SecretCosmeticsLootHints.RumorFor(Seed, item.Key));
        Assert.Contains("СЛУХ:", rumor, StringComparison.Ordinal);
        Assert.Contains(item.Rumor, rumor, StringComparison.Ordinal);
        Assert.Contains("СЕКТОР", rumor, StringComparison.Ordinal);
        Assert.DoesNotContain("тело", rumor, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("планета №", rumor, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(item.Key, rumor, StringComparison.Ordinal);
        Assert.Equal(SecretCosmeticsLootHints.NoRumor, SecretCosmeticsLootHints.RumorFor(Seed, null));
        Assert.Equal(SecretCosmeticsLootHints.NoRumor, SecretCosmeticsLootHints.RumorFor(Seed, "secret_missing"));

        SecretCosmeticsLootSite primary = SecretCosmeticsLootCatalog.PrimarySite(Seed, item.Key)!.Value;
        string siteHint = SecretCosmeticsLootHints.SiteHint(primary);
        Assert.Equal(siteHint, SecretCosmeticsLootHints.SiteHint(Seed, primary.SiteIndex));
        Assert.Contains(SecretCosmeticsLootTables.KindTitle(primary.Kind), siteHint, StringComparison.Ordinal);
        Assert.Contains(SecretCosmeticsLootTables.RarityTitle(item.Rarity), siteHint, StringComparison.Ordinal);
        Assert.Equal(SecretCosmeticsLootHints.NoRumor, SecretCosmeticsLootHints.SiteHint(Seed, -1));
        Assert.Equal(SecretCosmeticsLootHints.NoRumor, SecretCosmeticsLootHints.SiteHint(Seed, SecretCosmeticsLootCatalog.SiteSpan));

        string scan = SecretCosmeticsLootHints.ScanLine(Seed, primary.SystemIndex, primary.BodyIndex);
        Assert.Equal(scan, SecretCosmeticsLootHints.ScanLine(Seed, primary.SystemIndex, primary.BodyIndex));
        Assert.Contains("следы находки", scan, StringComparison.Ordinal);
        Assert.DoesNotContain(item.Title, scan, StringComparison.Ordinal);
        Assert.Equal("СКАН: вне зоны", SecretCosmeticsLootHints.ScanLine(Seed, -1, 0));

        SecretCosmeticsLootSite empty = FindEmptySite(Seed);
        Assert.Contains("пусто", SecretCosmeticsLootHints.ScanLine(Seed, empty.SystemIndex, empty.BodyIndex), StringComparison.Ordinal);

        Assert.Contains("фрагмент 1 /", SecretCosmeticsLootHints.SiteCard(primary), StringComparison.Ordinal);
        Assert.Equal("ОСКОЛОК 2 / 3", SecretCosmeticsLootHints.FragmentLine(2, 3));
        Assert.Equal("ОСКОЛОК 0 / 0", SecretCosmeticsLootHints.FragmentLine(5, 0));
    }

    [Fact]
    public void TryLoot_CollectsFragmentsThenAcquiresItem()
    {
        var cosmetics = new SecretCosmeticsState();
        var ledger = new SecretCosmeticsLootLedger();
        SecretCosmeticItem item = SecretCosmeticsCatalog.Find("secret_helm_void_horn")!;
        IReadOnlyList<SecretCosmeticsLootSite> sites = SecretCosmeticsLootCatalog.SitesOf(Seed, item.Key);
        Assert.Equal(4, sites.Count);

        for (int i = 0; i < sites.Count - 1; i++)
        {
            bool changed = ledger.TryLootAt(cosmetics, Seed, sites[i].SiteIndex, out SecretCosmeticsLootEvent fragment);
            Assert.True(changed);
            Assert.Equal(Seed, ledger.WorldSeed);
            Assert.Equal(SecretCosmeticsLootDiscoveryKind.Fragment, fragment.Kind);
            Assert.Equal(i + 1, fragment.FragmentNumber);
            Assert.Equal(4, fragment.FragmentRequired);
            Assert.Equal(item.Key, fragment.Item!.Key);
            Assert.Equal(i + 1, ledger.FragmentCount(item.Key));
            Assert.False(cosmetics.IsOwned(item.Key));
            Assert.Equal(0, cosmetics.Shards);
            Assert.Contains("ОСКОЛОК", SecretCosmeticsLootHints.ToastText(fragment), StringComparison.Ordinal);
        }

        bool acquiredChanged = ledger.TryLootAt(cosmetics, Seed, sites[3].SiteIndex, out SecretCosmeticsLootEvent acquired);
        Assert.True(acquiredChanged);
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.Acquired, acquired.Kind);
        Assert.Equal(4, acquired.FragmentNumber);
        Assert.Equal(4, acquired.FragmentRequired);
        Assert.Equal(0, acquired.ShardsAdded);
        Assert.True(cosmetics.IsOwned(item.Key));
        Assert.Equal(1, cosmetics.FoundCount);
        Assert.Equal(4, ledger.FragmentCount(item.Key));
        Assert.Contains("НАХОДКА", SecretCosmeticsLootHints.ToastText(acquired), StringComparison.Ordinal);

        Assert.False(ledger.TryLootAt(cosmetics, Seed, sites[0].SiteIndex, out SecretCosmeticsLootEvent again));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.AlreadyLooted, again.Kind);
        Assert.Equal(item.Key, again.Item!.Key);
        Assert.Equal(1, cosmetics.FoundCount);
        Assert.Equal(0, cosmetics.Shards);

        SecretCosmeticsLootProgress progress = SecretCosmeticsLootProgress.Compute(cosmetics, ledger, Seed);
        Assert.Equal(1, progress.ItemsFound);
        Assert.Equal(4, progress.FragmentsCollected);
        Assert.Equal(4, progress.SitesExplored);
        Assert.Equal(8, progress.ItemPercent);
    }

    [Fact]
    public void TryLoot_EmptySitesAreScannedOnceAndCountInProgress()
    {
        var cosmetics = new SecretCosmeticsState();
        var ledger = new SecretCosmeticsLootLedger();
        SecretCosmeticsLootSite empty = FindEmptySite(Seed);

        Assert.True(ledger.TryLootAt(cosmetics, Seed, empty.SiteIndex, out SecretCosmeticsLootEvent first));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.Nothing, first.Kind);
        Assert.Null(first.Item);
        Assert.True(ledger.IsVisited(empty.SiteIndex));
        Assert.Equal(1, ledger.VisitedCount);
        Assert.Equal(0, ledger.TotalFragments);
        Assert.Equal(string.Empty, SecretCosmeticsLootHints.ToastText(first));

        Assert.False(ledger.TryLootAt(cosmetics, Seed, empty.SiteIndex, out SecretCosmeticsLootEvent second));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.Nothing, second.Kind);
        Assert.Equal(1, ledger.VisitedCount);

        SecretCosmeticsLootProgress progress = SecretCosmeticsLootProgress.Compute(cosmetics, ledger, Seed);
        Assert.Equal(1, progress.SitesExplored);
        Assert.Equal(0, progress.ItemsFound);
        Assert.Equal(0, progress.FragmentsCollected);
    }

    [Fact]
    public void TryLoot_RejectsOtherWorldAndOutOfBounds()
    {
        var cosmetics = new SecretCosmeticsState();
        var ledger = new SecretCosmeticsLootLedger();
        SecretCosmeticItem item = SecretCosmeticsCatalog.Find("secret_patch_null")!;
        SecretCosmeticsLootSite site = SecretCosmeticsLootCatalog.SitesOf(Seed, item.Key)[0];

        Assert.True(ledger.TryLootAt(cosmetics, Seed, site.SiteIndex, out SecretCosmeticsLootEvent first));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.Acquired, first.Kind);
        Assert.True(cosmetics.IsOwned(item.Key));

        Assert.False(ledger.TryLootAt(cosmetics, Seed + 1UL, site.SiteIndex, out SecretCosmeticsLootEvent wrongWorld));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.WrongWorld, wrongWorld.Kind);

        Assert.False(ledger.TryLootAt(cosmetics, Seed, -1, out SecretCosmeticsLootEvent negative));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.OutOfBounds, negative.Kind);
        Assert.False(ledger.TryLootAt(cosmetics, Seed, SecretCosmeticsLootCatalog.SiteSpan, out SecretCosmeticsLootEvent tooLarge));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.OutOfBounds, tooLarge.Kind);
        Assert.False(ledger.TryLoot(cosmetics, Seed, -1, 0, out SecretCosmeticsLootEvent systemNegative));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.OutOfBounds, systemNegative.Kind);
        Assert.False(ledger.TryLoot(cosmetics, Seed, 0, -1, out SecretCosmeticsLootEvent bodyNegative));
        Assert.Equal(SecretCosmeticsLootDiscoveryKind.OutOfBounds, bodyNegative.Kind);
        Assert.False(ledger.TryLoot(cosmetics, Seed, SecretCosmeticsLootCatalog.SystemSpan, 0, out _));
        Assert.False(ledger.TryLoot(cosmetics, Seed, 0, SecretCosmeticsLootCatalog.BodySpan, out _));

        // Перепривязка к другому миру очищает журнал, а не смешивает миры.
        ledger.Rebind(Seed + 1UL);
        Assert.Equal(Seed + 1UL, ledger.WorldSeed);
        Assert.Equal(0, ledger.VisitedCount);
        Assert.Equal(0, ledger.TotalFragments);
        ledger.Rebind(Seed + 1UL);
        Assert.Equal(0, ledger.VisitedCount);
    }

    [Fact]
    public void TryLoot_DuplicateItemYieldsShardsAndNoSecondCopy()
    {
        var cosmetics = new SecretCosmeticsState();
        SecretCosmeticItem item = SecretCosmeticsCatalog.Find("secret_palette_void")!;
        Assert.Equal(SecretAcquireResult.Acquired, cosmetics.TryAcquire(item.Key));

        var ledger = new SecretCosmeticsLootLedger();
        IReadOnlyList<SecretCosmeticsLootSite> sites = SecretCosmeticsLootCatalog.SitesOf(Seed, item.Key);
        SecretCosmeticsLootEvent last = default;
        for (int i = 0; i < sites.Count; i++)
        {
            ledger.TryLootAt(cosmetics, Seed, sites[i].SiteIndex, out last);
        }

        Assert.Equal(SecretCosmeticsLootDiscoveryKind.Duplicate, last.Kind);
        Assert.Equal(item.ShardValue, last.ShardsAdded);
        Assert.Equal(1, cosmetics.FoundCount);
        Assert.Equal(item.ShardValue, cosmetics.Shards);
        Assert.Contains("ПОВТОР НАХОДКИ", SecretCosmeticsLootHints.ToastText(last), StringComparison.Ordinal);
        Assert.Contains("+" + item.ShardValue, SecretCosmeticsLootHints.ToastText(last), StringComparison.Ordinal);
    }

    [Fact]
    public void Ledger_JsonRoundTripsInTurkishCulture()
    {
        var cosmetics = new SecretCosmeticsState();
        var ledger = new SecretCosmeticsLootLedger();
        SecretCosmeticItem item = SecretCosmeticsCatalog.Find("secret_visor_moth")!;
        IReadOnlyList<SecretCosmeticsLootSite> sites = SecretCosmeticsLootCatalog.SitesOf(Seed, item.Key);
        ledger.TryLootAt(cosmetics, Seed, sites[0].SiteIndex, out _);
        ledger.TryLootAt(cosmetics, Seed, sites[1].SiteIndex, out _);

        CultureInfo previous = CultureInfo.CurrentCulture;
        string json;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            json = ledger.ToJson();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"worldSeed\": \"" + Seed.ToString(CultureInfo.InvariantCulture) + "\"", json, StringComparison.Ordinal);
        Assert.Contains("\"visited\"", json, StringComparison.Ordinal);
        Assert.Contains("\"fragments\"", json, StringComparison.Ordinal);
        Assert.Contains(item.Key, json, StringComparison.Ordinal);

        Assert.True(SecretCosmeticsLootLedger.TryFromJson(json, out SecretCosmeticsLootLedger parsed));
        Assert.Equal(ledger.WorldSeed, parsed.WorldSeed);
        Assert.Equal(ledger.VisitedCount, parsed.VisitedCount);
        Assert.Equal(ledger.TotalFragments, parsed.TotalFragments);
        Assert.Equal(ledger.FragmentCount(item.Key), parsed.FragmentCount(item.Key));
        Assert.Equal(ledger.VisitedSites, parsed.VisitedSites);
        Assert.Equal(ledger.ToJson(), parsed.ToJson());

        string profile = "{\n  \"schemaVersion\": 1,\n  \"secretCosmeticsLoot\": " + ledger.ToJson() + "\n}";
        SecretCosmeticsLootLedger fromProfile = SecretCosmeticsLootLedger.FromProfileJson(profile);
        Assert.Equal(ledger.WorldSeed, fromProfile.WorldSeed);
        Assert.Equal(ledger.TotalFragments, fromProfile.TotalFragments);
        Assert.Equal(0, SecretCosmeticsLootLedger.FromProfileJson("{\"schemaVersion\":1}").VisitedCount);
        Assert.Equal(0, SecretCosmeticsLootLedger.FromProfileJson("{ broken").VisitedCount);
        Assert.Equal(0, SecretCosmeticsLootLedger.FromProfileJson(null).VisitedCount);
    }

    [Fact]
    public void Ledger_RejectsBrokenJsonAndClampsNoisyData()
    {
        Assert.False(SecretCosmeticsLootLedger.TryFromJson(null, out SecretCosmeticsLootLedger empty));
        Assert.Equal(0, empty.VisitedCount);
        Assert.False(SecretCosmeticsLootLedger.TryFromJson("   ", out _));
        Assert.False(SecretCosmeticsLootLedger.TryFromJson("{ broken", out _));
        Assert.False(SecretCosmeticsLootLedger.TryFromJson("null", out _));
        Assert.False(SecretCosmeticsLootLedger.TryFromJson("{\"schemaVersion\":0}", out _));
        Assert.False(SecretCosmeticsLootLedger.TryFromJson("{\"schemaVersion\":99}", out _));

        const string noisy = """
        {
          "schemaVersion": "1",
          "worldSeed": 424242,
          "visited": [-5, 3, "7", 2.5, 999, 3],
          "fragments": {
            "secret_helm_void_horn": 999,
            "secret_patch_null": "0",
            "secret_broken_key": 4,
            "SECRET_PALETTE_TOXIC": 2
          },
          "unknownField": {"nested": [1, 2, 3]}
        }
        """;
        Assert.True(SecretCosmeticsLootLedger.TryFromJson(noisy, out SecretCosmeticsLootLedger ledger));
        Assert.Equal(424242UL, ledger.WorldSeed);
        Assert.Equal(2, ledger.VisitedCount);
        Assert.True(ledger.IsVisited(3));
        Assert.True(ledger.IsVisited(7));
        Assert.False(ledger.IsVisited(-5));
        Assert.False(ledger.IsVisited(999));
        Assert.Equal(4, ledger.FragmentCount("secret_helm_void_horn"));
        Assert.Equal(0, ledger.FragmentCount("secret_patch_null"));
        Assert.Equal(2, ledger.FragmentCount("secret_palette_toxic"));
        Assert.Equal(0, ledger.FragmentCount("secret_broken_key"));

        // Идемпотентность: повторная нормализация не меняет JSON.
        string before = ledger.ToJson();
        ledger.Normalize();
        Assert.Equal(before, ledger.ToJson());

        // Невалидный мировой сид не ломает разбор журнала.
        Assert.True(SecretCosmeticsLootLedger.TryFromJson(
            "{\"schemaVersion\":1,\"worldSeed\":{\"bad\":true},\"visited\":[],\"fragments\":{}}",
            out SecretCosmeticsLootLedger invalidSeed));
        Assert.Equal(0UL, invalidSeed.WorldSeed);
    }

    [Fact]
    public void Progress_ComputesTotalsPercentAndCompletion()
    {
        SecretCosmeticsLootProgress empty = SecretCosmeticsLootProgress.Compute(null, null, Seed);
        Assert.Equal(0, empty.ItemsFound);
        Assert.Equal(SecretCosmeticsCatalog.Count, empty.ItemsTotal);
        Assert.Equal(0, empty.FragmentsCollected);
        Assert.Equal(SecretCosmeticsLootCatalog.TotalFragmentSites(), empty.FragmentsTotal);
        Assert.Equal(0, empty.SitesExplored);
        Assert.Equal(SecretCosmeticsLootCatalog.SiteSpan, empty.SitesTotal);
        Assert.Equal(0, empty.ItemPercent);
        Assert.Equal(0, empty.FragmentPercent);
        Assert.Equal(0, empty.SitePercent);
        Assert.False(empty.IsComplete);
        Assert.Equal(SecretCosmeticsLootTables.AllKinds.Count, empty.ByKind.Count);
        Assert.Equal(SecretCosmeticsLootTables.AllRarities.Count, empty.ByRarity.Count);

        int sitesTotal = 0;
        foreach (SecretCosmeticsLootKindProgress kind in empty.ByKind)
        {
            sitesTotal += kind.SitesTotal;
            Assert.Equal(0, kind.SitesExplored);
        }

        Assert.Equal(SecretCosmeticsLootCatalog.SiteSpan, sitesTotal);
        int rarityTotal = 0;
        foreach (SecretCosmeticsLootRarityProgress rarity in empty.ByRarity)
        {
            rarityTotal += rarity.ItemsTotal;
        }

        Assert.Equal(SecretCosmeticsCatalog.Count, rarityTotal);
        Assert.Contains("НАХОДКИ 0 /", SecretCosmeticsLootHints.ProgressLine(empty), StringComparison.Ordinal);

        var cosmetics = new SecretCosmeticsState();
        var ledger = new SecretCosmeticsLootLedger();
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            cosmetics.TryAcquire(item.Key);
            foreach (SecretCosmeticsLootSite site in SecretCosmeticsLootCatalog.SitesOf(Seed, item.Key))
            {
                ledger.TryLootAt(cosmetics, Seed, site.SiteIndex, out _);
            }
        }

        SecretCosmeticsLootProgress complete = SecretCosmeticsLootProgress.Compute(cosmetics, ledger, Seed);
        Assert.Equal(SecretCosmeticsCatalog.Count, complete.ItemsFound);
        Assert.Equal(complete.FragmentsTotal, complete.FragmentsCollected);
        Assert.Equal(SecretCosmeticsLootCatalog.TotalFragmentSites(), complete.SitesExplored);
        Assert.Equal(100, complete.ItemPercent);
        Assert.Equal(100, complete.FragmentPercent);
        Assert.True(complete.IsComplete);
        Assert.All(complete.ByRarity, rarity => Assert.Equal(rarity.ItemsTotal, rarity.ItemsFound));
        int kindItems = 0;
        foreach (SecretCosmeticsLootKindProgress kind in complete.ByKind)
        {
            kindItems += kind.ItemsFound;
        }

        Assert.Equal(SecretCosmeticsCatalog.Count, kindItems);
        Assert.Contains("НАХОДКИ " + SecretCosmeticsCatalog.Count + " /", SecretCosmeticsLootHints.ProgressLine(complete), StringComparison.Ordinal);
    }

    [Fact]
    public void CoreLootSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = Path.Combine(root!, "src", "Core", "Secrets", "CosmeticsLoot");
        string[] files =
        {
            Path.Combine(dir, "SecretCosmeticsLootEnums.cs"),
            Path.Combine(dir, "SecretCosmeticsLootSite.cs"),
            Path.Combine(dir, "SecretCosmeticsLootTables.cs"),
            Path.Combine(dir, "SecretCosmeticsLootCatalog.cs"),
            Path.Combine(dir, "SecretCosmeticsLootLedger.cs"),
            Path.Combine(dir, "SecretCosmeticsLootProgress.cs"),
            Path.Combine(dir, "SecretCosmeticsLootHints.cs"),
        };

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };

        foreach (string file in files)
        {
            Assert.True(File.Exists(file), $"нет файла: {file}");
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static SecretCosmeticsLootSite FindEmptySite(ulong worldSeed)
    {
        foreach (SecretCosmeticsLootSite site in SecretCosmeticsLootCatalog.Layout(worldSeed))
        {
            if (!site.HasItem)
            {
                return site;
            }
        }

        throw new InvalidOperationException("В раскладке нет пустого места.");
    }

    private static string? FindRepoRoot()
    {
        string? directory = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && !string.IsNullOrEmpty(directory); i++)
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Path.GetDirectoryName(directory);
        }

        return null;
    }
}