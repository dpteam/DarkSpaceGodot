using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты детерминированного генератора витрины верфи и формул цены.</summary>
public sealed class ShipMarketGeneratorTests
{
    private static readonly ulong WorldSeed = 0x4F4459414C555441UL;

    [Fact]
    public void Generate_SameKey_ProducesIdenticalCatalog()
    {
        ShipMarketKey key = ShipMarketKey.ForStation(WorldSeed, 3, "Станция «Тихий Причал»", 0);
        ShipMarketCatalog first = ShipMarketGenerator.Generate(key);
        ShipMarketCatalog second = ShipMarketGenerator.Generate(ShipMarketKey.ForStation(WorldSeed, 3, "Станция «Тихий Причал»", 0));

        Assert.Equal(first.Count, second.Count);
        Assert.InRange(first.Count, ShipMarketGenerator.MinOfferCount, ShipMarketGenerator.MaxOfferCount);
        for (int i = 0; i < first.Count; i++)
        {
            ShipOffer a = first.Offers[i];
            ShipOffer b = second.Offers[i];
            Assert.Equal(a.ShipId, b.ShipId);
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.RegistryCode, b.RegistryCode);
            Assert.Equal(a.HullId, b.HullId);
            Assert.Equal(a.CabinId, b.CabinId);
            Assert.Equal(a.EngineId, b.EngineId);
            Assert.Equal(a.WingsId, b.WingsId);
            Assert.Equal(a.UtilityIds, b.UtilityIds);
            Assert.Equal(a.Paint, b.Paint);
            Assert.Equal(a.ConditionPercent, b.ConditionPercent);
            Assert.Equal(a.Rarity, b.Rarity);
            Assert.Equal(a.PriceCredits, b.PriceCredits);
            Assert.Equal(a.Stats, b.Stats);
        }
    }

    [Fact]
    public void Generate_DifferentKeys_ProduceDifferentCatalogs()
    {
        ShipMarketCatalog a = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 1, 111UL, 0));
        ShipMarketCatalog b = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 1, 111UL, 1));
        ShipMarketCatalog c = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 2, 111UL, 0));
        ShipMarketCatalog d = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed + 1UL, 1, 111UL, 0));

        Assert.NotEqual(Describe(a), Describe(b));
        Assert.NotEqual(Describe(a), Describe(c));
        Assert.NotEqual(Describe(a), Describe(d));
    }

    [Fact]
    public void Generate_AllOffers_AreValidCompatibleShipsUsingCatalog()
    {
        var hullsSeen = new HashSet<string>(StringComparer.Ordinal);
        var raritiesSeen = new HashSet<ShipOfferRarity>();
        for (ulong station = 1; station <= 12; station++)
        {
            ShipMarketCatalog catalog = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, (int)station % 5, station * 7919UL, (int)(station % 3)));
            Assert.InRange(catalog.Count, ShipMarketGenerator.MinOfferCount, ShipMarketGenerator.MaxOfferCount);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < catalog.Count; i++)
            {
                ShipOffer offer = catalog.Offers[i];
                Assert.True(ids.Add(offer.ShipId), "Идентификаторы предложений должны быть уникальны.");
                hullsSeen.Add(offer.HullId);
                raritiesSeen.Add(offer.Rarity);
                Assert.Equal(i, offer.OfferIndex);
                Assert.True(ShipyardCatalog.FindHull(offer.HullId) is not null);
                Assert.False(string.IsNullOrWhiteSpace(offer.Name));
                Assert.True(offer.Name.Length <= ShipyardRules.MaxNameLength);
                Assert.StartsWith("ДС-", offer.RegistryCode, StringComparison.Ordinal);
                Assert.InRange(offer.ConditionPercent, 0.0, 100.0);
                Assert.True(offer.PriceCredits > 0.0);
                Assert.Equal(0.0, Math.Abs(offer.PriceCredits % ShipMarketPricing.PriceStep), 6);
                Assert.Equal(offer.Condition, ShipMarketNames.ConditionFor(offer.ConditionPercent));

                ShipBuild build = offer.ToBuild();
                ShipyardEvaluation evaluation = ShipyardSystem.Evaluate(build);
                Assert.True(
                    evaluation.Validation.IsValid,
                    evaluation.Validation.IsValid ? string.Empty : $"Невалидный оффер {offer.ShipId}: {evaluation.Validation.Errors[0].Message}");
                Assert.NotNull(evaluation.Stats);
                Assert.Equal(offer.Stats, evaluation.Stats!);
                Assert.Equal(offer.ConditionPercent, build.HullConditionPercent);
                Assert.Equal(offer.Paint, build.Paint);

                HullModule hull = ShipyardCatalog.FindHull(offer.HullId)!;
                Assert.Equal(hull.ShipClass, offer.ShipClass);
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindCabin(offer.CabinId)!, hull));
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindEngine(offer.EngineId)!, hull));
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindWings(offer.WingsId)!, hull));
                Assert.InRange(offer.UtilityIds.Count, 0, hull.UtilitySlots);
                for (int u = 0; u < offer.UtilityIds.Count; u++)
                {
                    UtilityModule utility = ShipyardCatalog.FindUtility(offer.UtilityIds[u])!;
                    Assert.NotNull(utility);
                    Assert.True(ShipyardCatalog.IsCompatibleWithHull(utility, hull));
                }

                Assert.NotNull(ShipyardCatalog.FindPalette(offer.Paint.PaletteId));
                Assert.NotNull(ShipyardCatalog.FindEmblem(offer.Paint.EmblemId));
                PaintPalette palette = ShipyardCatalog.FindPalette(offer.Paint.PaletteId)!;
                Assert.InRange(offer.Paint.PrimaryColorIndex, 0, palette.Colors.Count - 1);
                Assert.InRange(offer.Paint.SecondaryColorIndex, 0, palette.Colors.Count - 1);
                Assert.InRange(offer.Paint.AccentColorIndex, 0, palette.Colors.Count - 1);
                Assert.False(string.IsNullOrWhiteSpace(offer.Pitch));
            }
        }

        Assert.True(hullsSeen.Count >= 3, "За 12 станций должны встречаться разные корпуса.");
        Assert.True(raritiesSeen.Count >= 3, "За 12 станций должны встречаться разные редкости.");
    }

    [Fact]
    public void GenerateOffer_DoesNotDependOnCatalogOrder()
    {
        ShipMarketKey key = ShipMarketKey.Create(WorldSeed, 4, 4242UL, 2);
        ShipMarketCatalog catalog = ShipMarketGenerator.Generate(key);
        for (int i = 0; i < catalog.Count; i++)
        {
            ShipOffer direct = ShipMarketGenerator.GenerateOffer(key, i);
            ShipOffer listed = catalog.Offers[i];
            Assert.Equal(listed.ShipId, direct.ShipId);
            Assert.Equal(listed.PriceCredits, direct.PriceCredits);
            Assert.Equal(listed.UtilityIds, direct.UtilityIds);
            Assert.Equal(ShipyardSystem.ToJson(listed.ToBuild()), ShipyardSystem.ToJson(direct.ToBuild()));
        }
    }

    [Fact]
    public void GenerateOffer_OutOfRangeIndex_Throws()
    {
        ShipMarketKey key = ShipMarketKey.Create(WorldSeed, 0, 1UL, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ShipMarketGenerator.GenerateOffer(key, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShipMarketGenerator.GenerateOffer(key, ShipMarketGenerator.MaxOfferCount + 1));
        Assert.NotNull(ShipMarketGenerator.GenerateOffer(key, ShipMarketGenerator.MaxOfferCount));
    }

    [Fact]
    public void Key_ForStation_IgnoresWhitespaceAndClampsNegativeIndices()
    {
        ShipMarketKey a = ShipMarketKey.ForStation(WorldSeed, -3, "  Станция А  ", -2);
        ShipMarketKey b = ShipMarketKey.ForStation(WorldSeed, 0, "Станция А", 0);
        Assert.Equal(b, a);
        Assert.NotEqual(a.OfferSeed(0), a.OfferSeed(1));
    }

    [Fact]
    public void OfferPrice_MatchesPricingFormula()
    {
        ShipMarketKey key = ShipMarketKey.Create(WorldSeed, 2, 9001UL, 1);
        ShipMarketCatalog catalog = ShipMarketGenerator.Generate(key);
        foreach (ShipOffer offer in catalog.Offers)
        {
            double expected = ShipMarketPricing.ComputeOfferPrice(
                offer.Stats,
                offer.ConditionPercent,
                offer.Rarity,
                ShipMarketPricing.MarketFactor(key, offer.OfferIndex));
            Assert.Equal(expected, offer.PriceCredits, 9);
            double raw = offer.Stats.TotalCost
                * ShipMarketPricing.ConditionFactor(offer.ConditionPercent)
                * ShipMarketPricing.RarityFactor(offer.Rarity)
                * ShipMarketPricing.MarketFactor(key, offer.OfferIndex);
            Assert.InRange(offer.PriceCredits, Math.Max(0.0, raw - 5.0), raw + 5.0);
            Assert.Equal(
                ShipMarketPricing.ComputeRepairPrice(offer.Stats, offer.ConditionPercent),
                offer.RepairPriceCredits,
                precision: 9);
        }
    }

    [Fact]
    public void Pricing_Factors_AreBoundedAndMonotonic()
    {
        Assert.Equal(0.55, ShipMarketPricing.ConditionFactor(0.0), 9);
        Assert.Equal(0.55, ShipMarketPricing.ConditionFactor(-50.0), 9);
        Assert.Equal(0.55, ShipMarketPricing.ConditionFactor(double.NaN), 9);
        Assert.Equal(1.0, ShipMarketPricing.ConditionFactor(100.0), 9);
        Assert.Equal(1.0, ShipMarketPricing.ConditionFactor(500.0), 9);
        Assert.True(ShipMarketPricing.ConditionFactor(40.0) < ShipMarketPricing.ConditionFactor(80.0));
        Assert.True(ShipMarketPricing.RarityFactor(ShipOfferRarity.Common) < ShipMarketPricing.RarityFactor(ShipOfferRarity.Uncommon));
        Assert.True(ShipMarketPricing.RarityFactor(ShipOfferRarity.Uncommon) < ShipMarketPricing.RarityFactor(ShipOfferRarity.Rare));
        Assert.True(ShipMarketPricing.RarityFactor(ShipOfferRarity.Rare) < ShipMarketPricing.RarityFactor(ShipOfferRarity.Exotic));

        ShipMarketKey key = ShipMarketKey.Create(WorldSeed, 0, 77UL, 0);
        for (int i = 0; i < ShipMarketGenerator.MaxOfferCount; i++)
        {
            double factor = ShipMarketPricing.MarketFactor(key, i);
            Assert.InRange(factor, ShipMarketPricing.MinMarketFactor, ShipMarketPricing.MaxMarketFactor);
            Assert.Equal(factor, ShipMarketPricing.MarketFactor(key, i), 12);
        }

        Assert.Equal(0.0, ShipMarketPricing.ComputeSaleValue(-10.0), 9);
        Assert.Equal(0.0, ShipMarketPricing.ComputeSaleValue(double.NaN), 9);
        Assert.Equal(550.0, ShipMarketPricing.ComputeSaleValue(1000.0), 9);
        Assert.Equal(0.0, ShipMarketPricing.ComputeSaleValue(10.0), 9);
        Assert.True(ShipMarketPricing.ComputeSaleValue(6480.0) <= 6480.0);
    }

    [Fact]
    public void Names_Labels_AreRussianAndDefined()
    {
        Assert.Equal("хлам", ShipMarketNames.ConditionName(ShipOfferCondition.Wreck));
        Assert.Equal("уставший", ShipMarketNames.ConditionName(ShipOfferCondition.Worn));
        Assert.Equal("рабочий", ShipMarketNames.ConditionName(ShipOfferCondition.Used));
        Assert.Equal("восстановленный", ShipMarketNames.ConditionName(ShipOfferCondition.Rebuilt));
        Assert.Equal("с иглы", ShipMarketNames.ConditionName(ShipOfferCondition.Pristine));
        Assert.Equal("обычный", ShipMarketNames.RarityName(ShipOfferRarity.Common));
        Assert.Equal("экзотический", ShipMarketNames.RarityName(ShipOfferRarity.Exotic));
        Assert.Equal("разведчик", ShipMarketNames.ClassName(ShipType.Scout));
        Assert.Equal("торговец", ShipMarketNames.ClassName(ShipType.Trader));
        Assert.Equal("фрегат", ShipMarketNames.ClassName(ShipType.Frigate));
        Assert.Equal("крейсер", ShipMarketNames.ClassName(ShipType.Cruiser));

        Assert.Equal(ShipOfferCondition.Wreck, ShipMarketNames.ConditionFor(double.NaN));
        Assert.Equal(ShipOfferCondition.Wreck, ShipMarketNames.ConditionFor(39.9));
        Assert.Equal(ShipOfferCondition.Worn, ShipMarketNames.ConditionFor(40.0));
        Assert.Equal(ShipOfferCondition.Used, ShipMarketNames.ConditionFor(60.0));
        Assert.Equal(ShipOfferCondition.Rebuilt, ShipMarketNames.ConditionFor(80.0));
        Assert.Equal(ShipOfferCondition.Pristine, ShipMarketNames.ConditionFor(95.0));
        Assert.Equal(ShipOfferCondition.Pristine, ShipMarketNames.ConditionFor(120.0));
    }

    [Fact]
    public void Catalog_Counts_StayWithinFourToSix_AcrossManySeeds()
    {
        var counts = new HashSet<int>();
        for (ulong seed = 0; seed < 40; seed++)
        {
            ShipMarketCatalog catalog = ShipMarketGenerator.Generate(ShipMarketKey.Create(seed, (int)seed % 7, seed * 31UL + 5UL, 0));
            Assert.InRange(catalog.Count, 4, 6);
            counts.Add(catalog.Count);
            Assert.NotNull(catalog.At(0));
            Assert.Null(catalog.At(-1));
            Assert.Null(catalog.At(catalog.Count));
            Assert.Null(catalog.Find(99));
            Assert.Equal(catalog.Offers[0], catalog.Find(0));
            Assert.Equal(0, ShipMarketCatalog.Empty(catalog.Key).Count);
        }

        Assert.True(counts.Count >= 2, "Число предложений должно варьироваться в диапазоне 4–6.");
    }

    [Fact]
    public void Offer_MessagesAndNumbers_AreCultureInvariant()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            ShipMarketKey key = ShipMarketKey.ForStation(WorldSeed, 1, "Станция", 0);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string ru = CatalogJson(ShipMarketGenerator.Generate(key));
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            string en = CatalogJson(ShipMarketGenerator.Generate(key));
            Assert.Equal(ru, en);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void ShipMarketSources_DoNotUseForbiddenApis()
    {
        string root = FindRepositoryRoot();
        string directory = Path.Combine(root, "src", "Core", "ShipMarket");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "System.Random",
            "DateTime",
            "Guid",
            "NewGuid",
            "Random.Shared",
            "new Random",
            "Environment.TickCount",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            for (int i = 0; i < forbidden.Length; i++)
            {
                Assert.DoesNotContain(forbidden[i], text, StringComparison.Ordinal);
            }

            Assert.True(text.EndsWith("\n", StringComparison.Ordinal), $"Файл без завершающего перевода строки: {file}");
        }
    }

    private static string CatalogJson(ShipMarketCatalog catalog)
    {
        var lines = new List<string> { catalog.Count.ToString(CultureInfo.InvariantCulture) };
        foreach (ShipOffer offer in catalog.Offers)
        {
            lines.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{offer.ShipId}|{offer.Name}|{offer.PriceCredits:R}|{offer.ConditionPercent:R}|{offer.Stats.DeltaV:R}|{offer.Stats.LoadedMass:R}"));
        }

        return string.Join("\n", lines);
    }

    private static string Describe(ShipMarketCatalog catalog) => CatalogJson(catalog);

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(directory); depth++)
        {
            if (Directory.Exists(Path.Combine(directory, "src", "Core", "ShipMarket")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория с src/Core/ShipMarket.");
    }
}
