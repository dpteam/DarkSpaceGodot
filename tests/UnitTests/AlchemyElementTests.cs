using System;
using System.Collections.Generic;
using DarkSpace.Core.Alchemy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога первоэлементов, таблицы сочетаний и сидов алхимии.</summary>
public sealed class AlchemyElementTests
{
    [Fact]
    public void Catalog_ContainsTwelveElements_AndEveryEnumValueIsMapped()
    {
        Assert.Equal(12, ElementCatalog.ElementCount);
        Assert.Equal(12, ElementCatalog.AllElements.Count);
        AlchemyElement[] values = Enum.GetValues<AlchemyElement>();
        Assert.Equal(12, values.Length);
        for (int i = 0; i < values.Length; i++)
        {
            ElementDef? definition = ElementCatalog.Find(values[i]);
            Assert.NotNull(definition);
            Assert.Equal(values[i], definition!.Element);
            Assert.Equal(i, (int)values[i]);
            Assert.Same(definition, ElementCatalog.Get(values[i]));
        }
    }

    [Fact]
    public void Catalog_IdsNamesAndSymbolsAreUnique()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        var symbols = new HashSet<string>(StringComparer.Ordinal);
        var colors = new HashSet<string>(StringComparer.Ordinal);
        foreach (ElementDef definition in ElementCatalog.AllElements)
        {
            Assert.True(ids.Add(definition.Id), $"Дублирующийся id: {definition.Id}.");
            Assert.True(names.Add(definition.DisplayName), $"Дублирующееся имя: {definition.DisplayName}.");
            Assert.True(symbols.Add(definition.Symbol), $"Дублирующийся символ: {definition.Symbol}.");
            Assert.True(colors.Add(definition.HexColor), $"Дублирующийся цвет: {definition.HexColor}.");
            Assert.Equal(definition.Id.ToLowerInvariant(), definition.Id);
        }

        Assert.Equal("fire", ElementCatalog.Get(AlchemyElement.Fire).Id);
        Assert.Equal("Огонь", ElementCatalog.Get(AlchemyElement.Fire).DisplayName);
        Assert.Equal("lightning", ElementCatalog.Get(AlchemyElement.Lightning).Id);
    }

    [Fact]
    public void Catalog_PropertiesAreInValidRanges()
    {
        foreach (ElementDef definition in ElementCatalog.AllElements)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.InRange(definition.TemperatureK, 0.0, 12_000.0);
            Assert.InRange(definition.DensityKgPerM3, 0.00001, 20_000.0);
            Assert.InRange(definition.Energy01, 0.0, 1.0);
            Assert.InRange(definition.Purity01, 0.0, 1.0);
            Assert.NotEqual(ElementTag.None, definition.Tags);
            Assert.Equal(7, definition.HexColor.Length);
            Assert.Equal('#', definition.HexColor[0]);
            Assert.True(((int)definition.Tags & ~AlchemyLimits.AllTagsMask) == 0);
        }
    }

    [Fact]
    public void Catalog_KnownElementCharacter_MatchesReferencePoints()
    {
        ElementDef air = ElementCatalog.Get(AlchemyElement.Air);
        ElementDef earth = ElementCatalog.Get(AlchemyElement.Earth);
        ElementDef fire = ElementCatalog.Get(AlchemyElement.Fire);
        ElementDef water = ElementCatalog.Get(AlchemyElement.Water);
        ElementDef metal = ElementCatalog.Get(AlchemyElement.Metal);
        ElementDef ice = ElementCatalog.Get(AlchemyElement.Ice);
        ElementDef light = ElementCatalog.Get(AlchemyElement.Light);
        ElementDef voidElement = ElementCatalog.Get(AlchemyElement.Void);

        Assert.True(fire.Energy01 > water.Energy01);
        Assert.True(light.Energy01 >= fire.Energy01);
        Assert.True(ice.TemperatureK < fire.TemperatureK);
        Assert.True(metal.DensityKgPerM3 > water.DensityKgPerM3);
        Assert.True(water.DensityKgPerM3 > air.DensityKgPerM3);
        Assert.True(voidElement.DensityKgPerM3 < air.DensityKgPerM3);
        Assert.True(earth.DensityKgPerM3 > air.DensityKgPerM3);
    }

    [Fact]
    public void Catalog_TagsDescribeElementNature()
    {
        Assert.True(ElementCatalog.Get(AlchemyElement.Fire).Tags.HasFlag(ElementTag.Volatile));
        Assert.True(ElementCatalog.Get(AlchemyElement.Fire).Tags.HasFlag(ElementTag.Radiant));
        Assert.True(ElementCatalog.Get(AlchemyElement.Metal).Tags.HasFlag(ElementTag.Conductive));
        Assert.True(ElementCatalog.Get(AlchemyElement.Wood).Tags.HasFlag(ElementTag.Animate));
        Assert.True(ElementCatalog.Get(AlchemyElement.Void).Tags.HasFlag(ElementTag.Chthonic));
        Assert.True(ElementCatalog.Get(AlchemyElement.Time).Tags.HasFlag(ElementTag.Temporal));
        Assert.True(ElementCatalog.Get(AlchemyElement.Light).Tags.HasFlag(ElementTag.Sacred));
        Assert.True(ElementCatalog.Get(AlchemyElement.Water).Tags.HasFlag(ElementTag.Stable));
    }

    [Fact]
    public void Catalog_FindByIdAndName_AreCaseInsensitiveAndTrimmed()
    {
        Assert.Same(ElementCatalog.Get(AlchemyElement.Fire), ElementCatalog.FindById("fire"));
        Assert.Same(ElementCatalog.Get(AlchemyElement.Fire), ElementCatalog.FindById("  FIRE "));
        Assert.Same(ElementCatalog.Get(AlchemyElement.Ice), ElementCatalog.FindByName("лёд"));
        Assert.Same(ElementCatalog.Get(AlchemyElement.Ice), ElementCatalog.FindByName(" Лёд "));
        Assert.Null(ElementCatalog.FindById(null));
        Assert.Null(ElementCatalog.FindById(""));
        Assert.Null(ElementCatalog.FindById("plasma"));
        Assert.Null(ElementCatalog.FindByName("Огонёк"));
        Assert.False(ElementCatalog.TryFind("plasma", out ElementDef? missing));
        Assert.Null(missing);
        Assert.True(ElementCatalog.TryFind("water", out ElementDef? water));
        Assert.Equal(AlchemyElement.Water, water!.Element);
    }

    [Fact]
    public void Catalog_UndefinedElement_ReturnsNullAndThrowsTypedError()
    {
        Assert.Null(ElementCatalog.Find((AlchemyElement)99));
        AlchemyException ex = Assert.Throws<AlchemyException>(() => ElementCatalog.Get((AlchemyElement)99));
        Assert.Equal(AlchemyErrorCode.UnknownElement, ex.Code);
        Assert.Null(ElementCatalog.GetCombination((AlchemyElement)99, AlchemyElement.Fire));
        Assert.Null(ElementCatalog.GetCombination(AlchemyElement.Fire, (AlchemyElement)(-1)));
    }

    [Fact]
    public void Combinations_CoverEveryUnorderedPairIncludingSameElements()
    {
        const int expected = 12 * 13 / 2;
        Assert.Equal(expected, ElementCatalog.AllCombinations.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (ElementCombination combination in ElementCatalog.AllCombinations)
        {
            Assert.True((int)combination.First <= (int)combination.Second);
            string key = $"{(int)combination.First}-{(int)combination.Second}";
            Assert.True(seen.Add(key), $"Дублирующаяся пара {key}.");
            Assert.NotNull(ElementCatalog.GetCombination(combination.First, combination.Second));
            Assert.Same(combination, ElementCatalog.GetCombination(combination.Second, combination.First));
            Assert.InRange(combination.Affinity01, 0.0, 1.0);
            Assert.False(string.IsNullOrWhiteSpace(combination.Note));
            Assert.NotNull(ElementCatalog.Find(combination.Result));
        }

        Assert.Equal(expected, seen.Count);
    }

    [Fact]
    public void Combinations_CuratedPairsMatchClassicAlchemy()
    {
        Assert.Equal(AlchemyElement.Lightning, ElementCatalog.GetCombination(AlchemyElement.Air, AlchemyElement.Fire)!.Result);
        Assert.Equal(AlchemyElement.Metal, ElementCatalog.GetCombination(AlchemyElement.Earth, AlchemyElement.Fire)!.Result);
        Assert.Equal(AlchemyElement.Wood, ElementCatalog.GetCombination(AlchemyElement.Earth, AlchemyElement.Water)!.Result);
        Assert.Equal(AlchemyElement.Time, ElementCatalog.GetCombination(AlchemyElement.Light, AlchemyElement.Void)!.Result);
        Assert.Equal(AlchemyElement.Light, ElementCatalog.GetCombination(AlchemyElement.Fire, AlchemyElement.Fire)!.Result);
        Assert.Equal(AlchemyElement.Air, ElementCatalog.GetCombination(AlchemyElement.Water, AlchemyElement.Lightning)!.Result);
        Assert.Equal(AlchemyElement.Light, ElementCatalog.GetCombination(AlchemyElement.Metal, AlchemyElement.Lightning)!.Result);
        Assert.Equal(AlchemyElement.Aether, ElementCatalog.GetCombination(AlchemyElement.Fire, AlchemyElement.Water)!.Result);
        Assert.True(ElementCatalog.GetCombination(AlchemyElement.Fire, AlchemyElement.Earth)!.IsExothermic);
        Assert.True(ElementCatalog.GetCombination(AlchemyElement.Fire, AlchemyElement.Fire)!.IsExothermic);
        Assert.False(ElementCatalog.GetCombination(AlchemyElement.Earth, AlchemyElement.Ice)!.IsExothermic);
    }

    [Fact]
    public void Combinations_TryGetByStringIds_HandlesCaseAndUnknown()
    {
        Assert.True(ElementCatalog.TryGetCombination("FIRE", "earth", out ElementCombination? first));
        Assert.True(ElementCatalog.TryGetCombination("earth", "fire", out ElementCombination? second));
        Assert.Same(first, second);
        Assert.Equal(AlchemyElement.Metal, first!.Result);
        Assert.False(ElementCatalog.TryGetCombination("fire", "nope", out ElementCombination? missing));
        Assert.Null(missing);
        Assert.False(ElementCatalog.TryGetCombination(null, "fire", out _));
        Assert.False(ElementCatalog.TryGetCombination("", "", out _));
    }

    [Fact]
    public void Combinations_AreStableAcrossCalls()
    {
        ElementCombination first = ElementCatalog.GetCombination(AlchemyElement.Void, AlchemyElement.Time)!;
        ElementCombination second = ElementCatalog.GetCombination(AlchemyElement.Void, AlchemyElement.Time)!;
        Assert.Same(first, second);
        Assert.Equal(first.Result, second.Result);
        Assert.Equal(first.Affinity01, second.Affinity01);
    }

    [Fact]
    public void Seeds_RootAndDerivedSeeds_AreDeterministicAndDistinct()
    {
        ulong rootA = AlchemySeeds.Root(AlchemyTestKit.WorldSeed);
        ulong rootB = AlchemySeeds.Root(AlchemyTestKit.WorldSeed);
        ulong rootOther = AlchemySeeds.Root(AlchemyTestKit.WorldSeed + 1UL);
        Assert.Equal(rootA, rootB);
        Assert.NotEqual(rootA, rootOther);
        Assert.Equal(1, AlchemySeeds.ContentVersion);
        Assert.Equal(1, AlchemySeeds.RulesetVersion);

        ulong a = AlchemySeeds.For(rootA, AlchemyDomain.Resource, 7, AlchemySeeds.PurposeResourceInstance, 0);
        ulong b = AlchemySeeds.For(rootA, AlchemyDomain.Resource, 7, AlchemySeeds.PurposeResourceInstance, 0);
        Assert.Equal(a, b);
        Assert.NotEqual(a, AlchemySeeds.For(rootA, AlchemyDomain.Naming, 7, AlchemySeeds.PurposeResourceInstance, 0));
        Assert.NotEqual(a, AlchemySeeds.For(rootA, AlchemyDomain.Resource, 8, AlchemySeeds.PurposeResourceInstance, 0));
        Assert.NotEqual(a, AlchemySeeds.For(rootA, AlchemyDomain.Resource, 7, AlchemySeeds.PurposeResourceIdentity, 0));
        Assert.NotEqual(a, AlchemySeeds.For(rootA, AlchemyDomain.Resource, 7, AlchemySeeds.PurposeResourceInstance, 1));
        Assert.InRange(AlchemySeeds.BasisPoints(a), 0, 9_999);
        Assert.Equal(AlchemySeeds.Mix(42UL), AlchemySeeds.Mix(42UL));
        Assert.NotEqual(AlchemySeeds.Mix(42UL), AlchemySeeds.Mix(43UL));
    }
}