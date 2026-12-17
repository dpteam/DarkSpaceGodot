using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты ядра Аттракторов: индексы −1…−256, сиды, генерация, каталог аномалий, слой и поиск.</summary>
public sealed class AttractorsCoreTests
{
    private const ulong Seed = 0x51A7UL;
    private const ulong OtherSeed = 0xC0FFEEUL;

    [Fact]
    public void Index_SignedArithmetic_IsSymmetricWithGalaxies()
    {
        Assert.Equal(256, AttractorIndex.Count);
        for (int i = 1; i <= 256; i++)
        {
            AttractorIndex index = AttractorIndex.FromOrdinal(i);
            Assert.Equal(i, index.Ordinal);
            Assert.Equal(-i, index.Signed);
            Assert.Equal(-i, -index.Ordinal);
            Assert.True(index.IsValid);
            Assert.Equal("attractor:" + index.Signed, index.Id);

            AttractorIndex fromSigned = AttractorIndex.FromSigned(-i);
            Assert.Equal(index, fromSigned);
            Assert.Equal(index.Signed, fromSigned.Signed);
        }
    }

    [Fact]
    public void Index_RejectsOutOfRangeValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorIndex.FromSigned(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorIndex.FromSigned(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorIndex.FromSigned(-257));
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorIndex.FromOrdinal(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorIndex.FromOrdinal(257));
        Assert.False(AttractorIndex.TryFromSigned(0, out _));
        Assert.False(AttractorIndex.TryFromSigned(-257, out _));
        Assert.False(AttractorIndex.TryFromSigned(5, out _));
    }

    [Fact]
    public void Index_TryParse_AcceptsSignedOrdinalAndId()
    {
        Assert.True(AttractorIndex.TryParse("-1", out AttractorIndex a));
        Assert.Equal(-1, a.Signed);
        Assert.True(AttractorIndex.TryParse("-256", out AttractorIndex b));
        Assert.Equal(-256, b.Signed);
        Assert.True(AttractorIndex.TryParse("37", out AttractorIndex c));
        Assert.Equal(-37, c.Signed);
        Assert.True(AttractorIndex.TryParse("attractor:-100", out AttractorIndex d));
        Assert.Equal(-100, d.Signed);
        Assert.True(AttractorIndex.TryParse("  ATTRACTOR:5 ", out AttractorIndex e));
        Assert.Equal(-5, e.Signed);
        Assert.False(AttractorIndex.TryParse("", out _));
        Assert.False(AttractorIndex.TryParse("abc", out _));
        Assert.False(AttractorIndex.TryParse("0", out _));
        Assert.False(AttractorIndex.TryParse("-257", out _));
        Assert.False(AttractorIndex.TryParse("257", out _));
    }

    [Fact]
    public void Seeds_AreIsolatedFromEachOtherAndFromGalaxies()
    {
        ulong root = AttractorSeeds.Root(Seed);
        Assert.Equal(root, AttractorSeeds.Root(Seed));
        Assert.NotEqual(root, AttractorSeeds.Root(OtherSeed));
        Assert.NotEqual(AttractorSeeds.Node(Seed, -1), AttractorSeeds.Node(Seed, -2));
        Assert.NotEqual(AttractorSeeds.Node(Seed, -37), AttractorSeeds.Node(OtherSeed, -37));
        Assert.NotEqual(AttractorSeeds.Node(Seed, -37), AttractorSeeds.Name(Seed, -37));
        Assert.NotEqual(AttractorSeeds.Node(Seed, -37), AttractorSeeds.Anomalies(Seed, -37));
        Assert.NotEqual(AttractorSeeds.Node(Seed, -37), AttractorSeeds.Layer(Seed));
        Assert.NotEqual(AttractorSeeds.Node(Seed, -37), SeedHelper.Combine(Seed, "galaxy", 37UL));
        Assert.NotEqual(AttractorSeeds.Node(Seed, -37), SeedHelper.Combine(Seed, "galaxy-anchor", 37UL));
        Assert.Equal(AttractorSeeds.Creative(Seed, -5, 3), AttractorSeeds.Creative(Seed, -5, 3));
        Assert.NotEqual(AttractorSeeds.Creative(Seed, -5, 3), AttractorSeeds.Creative(Seed, -5, 4));
        Assert.NotEqual(AttractorSeeds.Creative(Seed, -5, 3), AttractorSeeds.Creative(Seed, -6, 3));
    }

    [Fact]
    public void Generator_All256_CoversEverySignedIndexExactlyOnce()
    {
        AttractorNode[] nodes = AttractorGenerator.GenerateAll(Seed);
        Assert.Equal(256, nodes.Length);
        Assert.Equal(Enumerable.Range(1, 256).Select(i => -i).ToArray(), nodes.Select(n => n.SignedIndex).ToArray());
        Assert.Equal(256, nodes.Select(n => n.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(nodes, n => Assert.False(n.AppearsAsNormalGalaxy));
    }

    [Fact]
    public void Generator_IsDeterministic_ForSameWorldAndIndex()
    {
        AttractorNode first = AttractorGenerator.Generate(Seed, -123);
        AttractorNode second = AttractorGenerator.Generate(Seed, -123);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(first.Lore, second.Lore);
        Assert.Equal(first.Kind, second.Kind);
        Assert.Equal(first.DangerLevel, second.DangerLevel);
        Assert.Equal(first.Sector, second.Sector);
        Assert.Equal(first.X, second.X);
        Assert.Equal(first.Y, second.Y);
        Assert.Equal(first.Z, second.Z);
        Assert.Equal(first.Anomalies, second.Anomalies);
        Assert.Equal(first.ColorHex, second.ColorHex);
        Assert.Equal(first.AccentHex, second.AccentHex);
        Assert.Equal(first.Seed, second.Seed);
        Assert.Equal(first.InvertedTraits, second.InvertedTraits);
    }

    [Fact]
    public void Generator_DependsOnWorldSeed()
    {
        AttractorNode a = AttractorGenerator.Generate(Seed, -41);
        AttractorNode b = AttractorGenerator.Generate(OtherSeed, -41);
        Assert.NotEqual(a.Seed, b.Seed);
        bool differs = a.Name != b.Name || a.Kind != b.Kind || a.X != b.X || a.ColorHex != b.ColorHex
            || !a.Anomalies.SequenceEqual(b.Anomalies);
        Assert.True(differs);
        Assert.Equal(a.SignedIndex, b.SignedIndex);
        Assert.Equal(a.Id, b.Id);
    }

    [Fact]
    public void Generator_NodesHaveCompleteLoreNamePaletteTraits()
    {
        AttractorNode[] nodes = AttractorGenerator.GenerateAll(Seed);
        foreach (AttractorNode node in nodes)
        {
            Assert.False(string.IsNullOrWhiteSpace(node.Name));
            Assert.False(string.IsNullOrWhiteSpace(node.Lore));
            Assert.Contains(node.Name, node.Lore);
            Assert.Matches("^#[0-9A-F]{6}$", node.ColorHex);
            Assert.Matches("^#[0-9A-F]{6}$", node.AccentHex);
            Assert.InRange(node.DangerLevel, 1, 10);
            Assert.InRange(node.ArmCount, 2, 6);
            Assert.InRange(node.VortexStrength, 0.0, 1.0);
            Assert.InRange(node.RiftSeverity, 0.0, 1.0);
            Assert.Matches("^[A-P]-\\d{2}$", node.Sector);
            Assert.False(string.IsNullOrWhiteSpace(node.InvertedTraits));
            Assert.Contains("анти-спираль", node.InvertedTraits);
            Assert.InRange(node.RiskEstimate, 0.0, 1.0);
            Assert.Equal(AttractorGenerator.KindTitle(node.Kind), node.KindTitle);
        }
    }

    [Fact]
    public void Generator_DangerBands_MatchLevels()
    {
        foreach (AttractorNode node in AttractorGenerator.GenerateAll(Seed))
        {
            AttractorDangerBand expected = node.DangerLevel <= 2 ? AttractorDangerBand.Unstable
                : node.DangerLevel <= 4 ? AttractorDangerBand.Perilous
                : node.DangerLevel <= 6 ? AttractorDangerBand.Lethal
                : node.DangerLevel <= 8 ? AttractorDangerBand.Abyssal
                : AttractorDangerBand.Singular;
            Assert.Equal(expected, node.DangerBand);
            Assert.Equal(node.DangerLevel >= 7, node.DangerLevel >= 7 && node.DangerBand is AttractorDangerBand.Abyssal or AttractorDangerBand.Singular);
        }
    }

    [Fact]
    public void Generator_DepthGrowsDangerAndMinArchitectLevel()
    {
        AttractorNode shallow = AttractorGenerator.Generate(Seed, -1);
        AttractorNode deep = AttractorGenerator.Generate(Seed, -256);
        Assert.True(deep.DangerLevel >= shallow.DangerLevel);
        Assert.Equal(1, shallow.MinArchitectLevel);
        Assert.Equal(10, deep.MinArchitectLevel);
    }

    [Fact]
    public void Generator_Anomalies_AreValidDistinctAndDiverse()
    {
        AttractorNode[] nodes = AttractorGenerator.GenerateAll(Seed);
        var seen = new HashSet<AttractorAnomalyKind>();
        foreach (AttractorNode node in nodes)
        {
            Assert.InRange(node.Anomalies.Count, 2, 5);
            Assert.Equal(node.Anomalies.Count, node.Anomalies.Distinct().Count());
            foreach (AttractorAnomalyKind kind in node.Anomalies)
            {
                Assert.True(Enum.IsDefined(kind));
                seen.Add(kind);
            }
        }

        Assert.Equal(AttractorAnomalyCatalog.Count, seen.Count);
        Assert.Equal(14, AttractorAnomalyCatalog.Count);
    }

    [Fact]
    public void Generator_KindsAndPalettes_AreDiverse()
    {
        AttractorNode[] nodes = AttractorGenerator.GenerateAll(Seed);
        Assert.Equal(8, nodes.Select(n => n.Kind).Distinct().Count());
        Assert.True(nodes.Select(n => n.ColorHex).Distinct().Count() >= 64);
        Assert.True(nodes.Select(n => n.Name).Distinct().Count() >= 64);
    }

    [Fact]
    public void AttractorId_IsNotParsedAsUniverseNodeId()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -37);
        Assert.False(UniverseNodeId.TryParse(node.Id, out _));
        Assert.False(UniverseNodeId.TryParse(node.SignedIndex.ToString(), out _));
        Assert.Equal("attractor:-37", node.Id);
    }

    [Fact]
    public void AnomalyCatalog_HasValidRichDefinitions()
    {
        IReadOnlyList<AttractorAnomalyDefinition> all = AttractorAnomalyCatalog.All;
        Assert.Equal(14, all.Count);
        Assert.Equal(all.Count, all.Select(a => a.Id).Distinct().Count());
        Assert.Equal(all.Count, all.Select(a => a.Kind).Distinct().Count());
        var rarities = new HashSet<AttractorLootRarity>();
        foreach (AttractorAnomalyDefinition definition in all)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.False(string.IsNullOrWhiteSpace(definition.CreativeWarning));
            Assert.False(string.IsNullOrWhiteSpace(definition.SpeedrunTwist));
            Assert.InRange(definition.Risk, 0.0, 1.0);
            Assert.InRange(definition.GravityShear, 0.0, 1.0);
            Assert.InRange(definition.TimeDilation, 0.0, 1.0);
            Assert.InRange(definition.SensorNoise, 0.0, 1.0);
            Assert.True(definition.HullStressPerSecond >= 0);
            Assert.True(definition.FuelDrainPerSecond >= 0);
            Assert.True(definition.RewardCreditsMin > 0);
            Assert.True(definition.RewardCreditsMax >= definition.RewardCreditsMin);
            Assert.NotEmpty(definition.Loot);
            Assert.Equal(definition, AttractorAnomalyCatalog.Get(definition.Kind));
            Assert.Equal(definition, AttractorAnomalyCatalog.Find(definition.Id));
            rarities.Add(definition.Rarity);
            foreach (AttractorLootEntry loot in definition.Loot)
            {
                Assert.False(string.IsNullOrWhiteSpace(loot.ItemId));
                Assert.False(string.IsNullOrWhiteSpace(loot.Title));
                Assert.InRange(loot.Chance, 0.0, 1.0);
                Assert.True(loot.MinQuantity >= 1);
                Assert.True(loot.MaxQuantity >= loot.MinQuantity);
            }
        }

        Assert.True(rarities.Count >= 4);
        Assert.Null(AttractorAnomalyCatalog.Find("nope"));
        Assert.Null(AttractorAnomalyCatalog.Find(null));
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorAnomalyCatalog.Get((AttractorAnomalyKind)999));
    }

    [Fact]
    public void AnomalyCatalog_RollReward_IsDeterministicAndInRange()
    {
        AttractorAnomalyDefinition def = AttractorAnomalyCatalog.Get(AttractorAnomalyKind.StringStorm);
        int a = AttractorAnomalyCatalog.RollReward(123UL, def);
        int b = AttractorAnomalyCatalog.RollReward(123UL, def);
        Assert.Equal(a, b);
        Assert.InRange(a, def.RewardCreditsMin, def.RewardCreditsMax);
        for (ulong seed = 0; seed < 40; seed++)
        {
            int value = AttractorAnomalyCatalog.RollReward(seed * 7919UL, def);
            Assert.InRange(value, def.RewardCreditsMin, def.RewardCreditsMax);
        }

        Assert.Equal(def.RewardCreditsMin + "–" + def.RewardCreditsMax + " кр.", AttractorAnomalyCatalog.FormatRewardRange(def));
    }

    [Fact]
    public void AnomalyCatalog_Titles_MappedForAllEnums()
    {
        foreach (AttractorDangerBand band in Enum.GetValues<AttractorDangerBand>())
        {
            Assert.False(string.IsNullOrWhiteSpace(AttractorAnomalyCatalog.BandTitle(band)));
        }

        foreach (AttractorLootRarity rarity in Enum.GetValues<AttractorLootRarity>())
        {
            Assert.False(string.IsNullOrWhiteSpace(AttractorAnomalyCatalog.RarityTitle(rarity)));
        }
    }

    [Fact]
    public void Layer_Has256Nodes_WithNegativeIds()
    {
        var layer = new AttractorLayer(Seed);
        Assert.Equal(Seed, layer.WorldSeed);
        Assert.Equal(256, layer.Count);
        Assert.Equal(256, layer.Nodes.Count);
        Assert.Null(layer.FindBySigned(0));
        Assert.Null(layer.FindBySigned(-257));
        Assert.Null(layer.FindByOrdinal(0));
        Assert.Null(layer.FindByOrdinal(257));
        for (int i = 1; i <= 256; i++)
        {
            AttractorNode? byOrdinal = layer.FindByOrdinal(i);
            AttractorNode? bySigned = layer.FindBySigned(-i);
            Assert.NotNull(byOrdinal);
            Assert.NotNull(bySigned);
            Assert.Equal(byOrdinal, bySigned);
            Assert.Equal(-i, byOrdinal!.SignedIndex);
            Assert.StartsWith("attractor:-", byOrdinal.Id, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Layer_Neighbors_AreSymmetricDistinctInBounds_AndSorted()
    {
        var layer = new AttractorLayer(Seed);
        for (int i = -1; i >= -256; i--)
        {
            IReadOnlyList<int> neighbors = layer.Neighbors(i);
            Assert.NotEmpty(neighbors);
            Assert.Equal(neighbors.Distinct().Count(), neighbors.Count);
            Assert.Equal(neighbors.OrderBy(n => n).ToArray(), neighbors.ToArray());
            foreach (int neighbor in neighbors)
            {
                Assert.InRange(neighbor, -256, -1);
                Assert.NotEqual(i, neighbor);
                Assert.Contains(i, layer.Neighbors(neighbor));
                Assert.NotNull(layer.FindBySigned(neighbor));
            }
        }
    }

    [Fact]
    public void Layer_Search_BySignedOrdinalIdNameTypeAndAnomaly()
    {
        var layer = new AttractorLayer(Seed);
        AttractorSearchResult exact = Assert.Single(layer.Search("-37"));
        Assert.Equal(-37, exact.Node.SignedIndex);
        Assert.Equal(0, exact.Rank);
        Assert.Equal("индекс", exact.Reason);

        AttractorSearchResult ordinal = Assert.Single(layer.Search("37"));
        Assert.Equal(-37, ordinal.Node.SignedIndex);
        AttractorSearchResult byId = Assert.Single(layer.Search("attractor:-37"));
        Assert.Equal(-37, byId.Node.SignedIndex);
        AttractorSearchResult byIdRu = Assert.Single(layer.Search("аттрактор:-256"));
        Assert.Equal(-256, byIdRu.Node.SignedIndex);

        AttractorNode sample = layer.FindBySigned(-100)!;
        IReadOnlyList<AttractorSearchResult> byName = layer.Search(sample.Name);
        Assert.Equal(sample.SignedIndex, byName[0].Node.SignedIndex);
        Assert.Equal(0, byName[0].Rank);

        IReadOnlyList<AttractorSearchResult> byType = layer.Search("воронка", 20);
        Assert.NotEmpty(byType);
        Assert.All(byType, r => Assert.Equal(AttractorHyperclusterKind.Funnel, r.Node.Kind));

        IReadOnlyList<AttractorSearchResult> byAnomaly = layer.Search("колодец", 10);
        Assert.NotEmpty(byAnomaly);
        Assert.All(byAnomaly, r => Assert.Contains(AttractorAnomalyKind.GravityWell, r.Node.Anomalies));
    }

    [Fact]
    public void Layer_Search_EmptyInvalidAndLimit()
    {
        var layer = new AttractorLayer(Seed);
        Assert.Empty(layer.Search(null));
        Assert.Empty(layer.Search("   "));
        Assert.Empty(layer.Search("-999"));
        Assert.Empty(layer.Search("нетакого"));
        IReadOnlyList<AttractorSearchResult> limited = layer.Search("воронка", 2);
        Assert.True(limited.Count <= 2);
        IReadOnlyList<AttractorSearchResult> zeroClamped = layer.Search("воронка", 0);
        Assert.Single(zeroClamped);
    }

    [Fact]
    public void Layer_Filter_ByDangerKindAnomalyDepthAndQuery()
    {
        var layer = new AttractorLayer(Seed);
        IReadOnlyList<AttractorNode> deepDanger = layer.Filter(new AttractorLayerFilter(MinDanger: 8));
        Assert.NotEmpty(deepDanger);
        Assert.All(deepDanger, n => Assert.True(n.DangerLevel >= 8));
        Assert.Equal(deepDanger.Select(n => n.Index.Ordinal).OrderBy(v => v).ToArray(), deepDanger.Select(n => n.Index.Ordinal).ToArray());

        IReadOnlyList<AttractorNode> funnel = layer.Filter(new AttractorLayerFilter(Kind: AttractorHyperclusterKind.Funnel, MaxDanger: 5));
        Assert.NotEmpty(funnel);
        Assert.All(funnel, n => Assert.Equal(AttractorHyperclusterKind.Funnel, n.Kind));
        Assert.All(funnel, n => Assert.True(n.DangerLevel <= 5));

        IReadOnlyList<AttractorNode> anomaly = layer.Filter(new AttractorLayerFilter(Anomaly: AttractorAnomalyKind.EchoRift));
        Assert.NotEmpty(anomaly);
        Assert.All(anomaly, n => Assert.Contains(AttractorAnomalyKind.EchoRift, n.Anomalies));

        IReadOnlyList<AttractorNode> range = layer.Filter(new AttractorLayerFilter(MinOrdinal: 10, MaxOrdinal: 20));
        Assert.Equal(11, range.Count);
        Assert.Equal(-10, range[0].SignedIndex);
        Assert.Equal(-20, range[^1].SignedIndex);

        IReadOnlyList<AttractorNode> reversed = layer.Filter(new AttractorLayerFilter(MinOrdinal: 20, MaxOrdinal: 10));
        Assert.Equal(range.Select(n => n.SignedIndex), reversed.Select(n => n.SignedIndex));

        IReadOnlyList<AttractorNode> query = layer.Filter(new AttractorLayerFilter(Query: "-37"));
        Assert.Single(query);
        Assert.Equal(-37, query[0].SignedIndex);
        Assert.Empty(layer.Filter(new AttractorLayerFilter(MinDanger: 10, MaxDanger: 1)));
    }

    [Fact]
    public void Layer_Filter_QueryWithNoMatches_ReturnsEmpty()
    {
        var layer = new AttractorLayer(Seed);
        Assert.Empty(layer.Filter(new AttractorLayerFilter(Query: "совсем-нет-такого")));
    }

    [Fact]
    public void Generator_IsAtLeastAsDeep_ComparesSignedDepth()
    {
        Assert.True(AttractorGenerator.IsAtLeastAsDeep(-100, -100));
        Assert.True(AttractorGenerator.IsAtLeastAsDeep(-101, -100));
        Assert.False(AttractorGenerator.IsAtLeastAsDeep(-99, -100));
        Assert.True(AttractorGenerator.IsAtLeastAsDeep(-256, -256));
    }

    [Fact]
    public void AttractorSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = System.IO.Path.Combine(root!, "src", "Core", "Attractors");
        string[] files = System.IO.Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "HashCode.Combine",
            "Godot",
            "Console.WriteLine",
            "WorldSimulation",
        };

        foreach (string file in files)
        {
            string text = System.IO.File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }

        Assert.Contains(files, file => file.EndsWith("AttractorGenerator.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("AttractorSaveState.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("AttractorCard.cs", StringComparison.Ordinal));
    }

    private static string? FindRepoRoot()
    {
        System.IO.DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
