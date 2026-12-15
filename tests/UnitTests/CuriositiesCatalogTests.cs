using System;
using System.Collections.Generic;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога диковинок космоса: полнота, уникальность, диапазоны и тексты.</summary>
public sealed class CuriositiesCatalogTests
{
    [Fact]
    public void Catalog_HasMinimumCounts_AndUniqueIds()
    {
        Assert.True(CuriosityCatalog.SpaceObjects.Count >= 14);
        Assert.True(CuriosityCatalog.PlanetAnomalies.Count >= 8);
        Assert.Equal(
            CuriosityCatalog.SpaceObjects.Count + CuriosityCatalog.PlanetAnomalies.Count,
            CuriosityCatalog.TotalCount);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (SpaceCuriosityDefinition definition in CuriosityCatalog.SpaceObjects)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Id));
            Assert.True(ids.Add(definition.Id), $"Дубликат id космического объекта: {definition.Id}");
        }

        foreach (PlanetCuriosityDefinition definition in CuriosityCatalog.PlanetAnomalies)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Id));
            Assert.True(ids.Add(definition.Id), $"Дубликат id аномальной планеты: {definition.Id}");
        }
    }

    [Fact]
    public void Catalog_Ids_AreLowerCaseAsciiSlugs()
    {
        foreach (SpaceCuriosityDefinition definition in CuriosityCatalog.SpaceObjects)
        {
            AssertSlug(definition.Id);
        }

        foreach (PlanetCuriosityDefinition definition in CuriosityCatalog.PlanetAnomalies)
        {
            AssertSlug(definition.Id);
        }
    }

    [Fact]
    public void Catalog_SpaceDefinitions_HaveValidTextsAndPatterns()
    {
        foreach (SpaceCuriosityDefinition definition in CuriosityCatalog.SpaceObjects)
        {
            Assert.True(Enum.IsDefined(typeof(CuriosityRarity), definition.Rarity));
            Assert.True(Enum.IsDefined(typeof(CuriosityDanger), definition.Danger));
            Assert.True(Enum.IsDefined(typeof(CuriosityRewardKind), definition.RewardKind));
            Assert.True(definition.NamePatterns.Count >= 1);
            Assert.True(definition.Descriptions.Count >= 1);
            Assert.True(definition.RewardTexts.Count >= 1);

            foreach (string pattern in definition.NamePatterns)
            {
                Assert.False(string.IsNullOrWhiteSpace(pattern));
                Assert.Contains("{0}", pattern, StringComparison.Ordinal);
                Assert.InRange(pattern.Length, 4, 80);
            }

            foreach (string description in definition.Descriptions)
            {
                Assert.True(description.Trim().Length >= 30, $"Короткое описание: {definition.Id}");
                Assert.InRange(description.Length, 30, 400);
                Assert.DoesNotContain("{0}", description, StringComparison.Ordinal);
            }

            foreach (string reward in definition.RewardTexts)
            {
                Assert.True(reward.Trim().Length >= 20, $"Короткая награда: {definition.Id}");
                Assert.InRange(reward.Length, 20, 400);
            }
        }
    }

    [Fact]
    public void Catalog_PlanetDefinitions_HaveValidTextsAndPatterns()
    {
        var modifierCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (PlanetCuriosityDefinition definition in CuriosityCatalog.PlanetAnomalies)
        {
            Assert.True(Enum.IsDefined(typeof(CuriosityRarity), definition.Rarity));
            Assert.True(Enum.IsDefined(typeof(CuriosityDanger), definition.Danger));
            Assert.True(Enum.IsDefined(typeof(CuriosityRewardKind), definition.RewardKind));
            Assert.False(string.IsNullOrWhiteSpace(definition.ModifierCode));
            AssertSlug(definition.ModifierCode);
            Assert.True(modifierCodes.Add(definition.ModifierCode), $"Дубликат кода модификатора: {definition.ModifierCode}");
            Assert.True(definition.CompatiblePlanetTypes.Count >= 1);
            Assert.True(definition.NamePatterns.Count >= 1);
            Assert.True(definition.Descriptions.Count >= 1);
            Assert.True(definition.RewardTexts.Count >= 1);

            var seenTypes = new HashSet<PlanetType>();
            foreach (PlanetType planetType in definition.CompatiblePlanetTypes)
            {
                Assert.True(Enum.IsDefined(typeof(PlanetType), planetType));
                Assert.True(seenTypes.Add(planetType), $"Дубликат типа планеты в {definition.Id}");
            }

            foreach (string pattern in definition.NamePatterns)
            {
                Assert.False(string.IsNullOrWhiteSpace(pattern));
                Assert.Contains("{0}", pattern, StringComparison.Ordinal);
                Assert.InRange(pattern.Length, 6, 100);
            }

            foreach (string description in definition.Descriptions)
            {
                Assert.True(description.Trim().Length >= 30, $"Короткое описание: {definition.Id}");
                Assert.InRange(description.Length, 30, 400);
                Assert.DoesNotContain("{0}", description, StringComparison.Ordinal);
            }

            foreach (string reward in definition.RewardTexts)
            {
                Assert.True(reward.Trim().Length >= 20, $"Короткая награда: {definition.Id}");
                Assert.InRange(reward.Length, 20, 400);
            }
        }
    }

    [Fact]
    public void Catalog_SpaceRanges_AreFiniteAndReasonable()
    {
        foreach (SpaceCuriosityDefinition definition in CuriosityCatalog.SpaceObjects)
        {
            Assert.True(double.IsFinite(definition.MinRadiusAu));
            Assert.True(double.IsFinite(definition.MaxRadiusAu));
            Assert.True(definition.MinRadiusAu > 0.0);
            Assert.True(definition.MinRadiusAu < definition.MaxRadiusAu);
            Assert.True(definition.MaxRadiusAu <= 0.5);

            Assert.True(double.IsFinite(definition.MinOrbitAu));
            Assert.True(double.IsFinite(definition.MaxOrbitAu));
            Assert.True(definition.MinOrbitAu >= 0.1);
            Assert.True(definition.MinOrbitAu < definition.MaxOrbitAu);
            Assert.True(definition.MaxOrbitAu <= CuriosityGenerator.MaxGeneratedOrbitAu);

            Assert.True(definition.MinEccentricity >= 0.0);
            Assert.True(definition.MinEccentricity < definition.MaxEccentricity);
            Assert.True(definition.MaxEccentricity < 0.8);
        }
    }

    [Fact]
    public void Catalog_ContainsAllRaritiesAndEveryPlanetTypeIsCovered()
    {
        var spaceRarities = new HashSet<CuriosityRarity>();
        foreach (SpaceCuriosityDefinition definition in CuriosityCatalog.SpaceObjects)
        {
            spaceRarities.Add(definition.Rarity);
        }

        Assert.Contains(CuriosityRarity.Common, spaceRarities);
        Assert.Contains(CuriosityRarity.Rare, spaceRarities);
        Assert.Contains(CuriosityRarity.Legendary, spaceRarities);

        var planetRarities = new HashSet<CuriosityRarity>();
        var coveredTypes = new HashSet<PlanetType>();
        foreach (PlanetCuriosityDefinition definition in CuriosityCatalog.PlanetAnomalies)
        {
            planetRarities.Add(definition.Rarity);
            foreach (PlanetType type in definition.CompatiblePlanetTypes)
            {
                coveredTypes.Add(type);
            }
        }

        Assert.Contains(CuriosityRarity.Common, planetRarities);
        Assert.Contains(CuriosityRarity.Rare, planetRarities);
        Assert.Contains(CuriosityRarity.Legendary, planetRarities);

        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            Assert.True(coveredTypes.Contains(type), $"Тип планеты не покрыт каталогом: {type}");
        }
    }

    [Fact]
    public void Catalog_Lookups_ReturnDefinitionsAndNullForUnknown()
    {
        Assert.Equal(CuriosityCatalog.SpaceObjects.Count, CuriosityCatalog.SpaceById.Count);
        Assert.Equal(CuriosityCatalog.PlanetAnomalies.Count, CuriosityCatalog.PlanetById.Count);

        foreach (SpaceCuriosityDefinition definition in CuriosityCatalog.SpaceObjects)
        {
            SpaceCuriosityDefinition? found = CuriosityCatalog.FindSpace(definition.Id);
            Assert.Same(definition, found);
            Assert.True(CuriosityCatalog.SpaceById.ContainsKey(definition.Id));
        }

        foreach (PlanetCuriosityDefinition definition in CuriosityCatalog.PlanetAnomalies)
        {
            PlanetCuriosityDefinition? found = CuriosityCatalog.FindPlanet(definition.Id);
            Assert.Same(definition, found);
            Assert.True(CuriosityCatalog.PlanetById.ContainsKey(definition.Id));
        }

        Assert.Null(CuriosityCatalog.FindSpace("no_such_space_type"));
        Assert.Null(CuriosityCatalog.FindPlanet("no_such_planet_type"));
        Assert.Throws<ArgumentNullException>(() => CuriosityCatalog.FindSpace(null!));
        Assert.Throws<ArgumentNullException>(() => CuriosityCatalog.FindPlanet(null!));
    }

    [Fact]
    public void Catalog_WeightOf_ReturnsExpectedWeightsAndThrowsOnUnknown()
    {
        Assert.Equal(60, CuriosityCatalog.WeightOf(CuriosityRarity.Common));
        Assert.Equal(25, CuriosityCatalog.WeightOf(CuriosityRarity.Rare));
        Assert.Equal(8, CuriosityCatalog.WeightOf(CuriosityRarity.Legendary));
        Assert.Equal(CuriosityCatalog.CommonWeight, CuriosityCatalog.WeightOf(CuriosityRarity.Common));
        Assert.Equal(CuriosityCatalog.RareWeight, CuriosityCatalog.WeightOf(CuriosityRarity.Rare));
        Assert.Equal(CuriosityCatalog.LegendaryWeight, CuriosityCatalog.WeightOf(CuriosityRarity.Legendary));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityCatalog.WeightOf((CuriosityRarity)999));
    }

    private static void AssertSlug(string id)
    {
        Assert.InRange(id.Length, 3, 48);
        foreach (char c in id)
        {
            Assert.True(
                (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-',
                $"Недопустимый символ в id: {id}");
        }
    }
}
