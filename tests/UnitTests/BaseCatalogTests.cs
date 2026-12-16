using System;
using System.Collections.Generic;
using DarkSpace.Core.Bases;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class BaseCatalogTests
{
    [Fact]
    public void Catalog_HasTenTypesThreeTiersEach()
    {
        Assert.Equal(10, BaseCatalog.AllTypes.Count);
        Assert.Equal(30, BaseCatalog.All.Count);
        Assert.Equal(3, BaseCatalog.MaxTier);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (BaseModuleType type in BaseCatalog.AllTypes)
        {
            for (int tier = 1; tier <= 3; tier++)
            {
                BaseModuleDefinition definition = BaseCatalog.Get(type, tier);
                Assert.Equal(type, definition.Type);
                Assert.Equal(tier, definition.Tier);
                Assert.True(ids.Add(definition.Id), $"Дублирующийся id модуля: {definition.Id}");
                Assert.False(string.IsNullOrWhiteSpace(definition.Name));
                Assert.False(string.IsNullOrWhiteSpace(definition.Description));
                Assert.True(definition.BuildTicks > 0);
                Assert.True(definition.MaxDurability > 0);
                Assert.True(definition.MaxPerBase > 0);
                Assert.NotEqual(BaseSiteKindFlags.None, definition.AllowedKinds);
                Assert.NotEmpty(definition.Cost);
            }
        }

        Assert.Equal(30, ids.Count);
    }

    [Fact]
    public void EveryCost_ReferencesValidInventoryItems()
    {
        foreach (BaseModuleDefinition definition in BaseCatalog.All)
        {
            foreach (BaseResourceCost cost in definition.Cost)
            {
                Assert.True(ItemDefs.TryGet(cost.ItemId, out ItemDef? item), $"Неизвестный предмет id={cost.ItemId} в {definition.Id}");
                Assert.NotNull(item);
                Assert.True(cost.Count > 0, $"Нулевая стоимость в {definition.Id}");
                Assert.True(cost.Count <= item!.StackMax * 2, $"Слишком большая стоимость {item.Id} в {definition.Id}");
            }
        }
    }

    [Fact]
    public void ModuleStats_GrowWithTier()
    {
        foreach (BaseModuleType type in BaseCatalog.AllTypes)
        {
            BaseModuleDefinition tier1 = BaseCatalog.Get(type, 1);
            BaseModuleDefinition tier2 = BaseCatalog.Get(type, 2);
            BaseModuleDefinition tier3 = BaseCatalog.Get(type, 3);
            Assert.True(tier2.MaxDurability > tier1.MaxDurability);
            Assert.True(tier3.MaxDurability > tier2.MaxDurability);
            Assert.True(tier2.BuildTicks > tier1.BuildTicks);
            Assert.True(tier3.BuildTicks > tier2.BuildTicks);
            Assert.False(tier1.Cost.Count == tier2.Cost.Count && tier1.Cost.Count == tier3.Cost.Count
                && tier1.Cost[0].Count == tier2.Cost[0].Count && tier2.Cost[0].Count == tier3.Cost[0].Count);
        }

        Assert.True(BaseCatalog.Get(BaseModuleType.Generator, 1).PowerOutput > 0);
        Assert.Equal(0, BaseCatalog.Get(BaseModuleType.Generator, 1).PowerConsumption);
        Assert.True(BaseCatalog.Get(BaseModuleType.Generator, 3).PowerOutput > BaseCatalog.Get(BaseModuleType.Generator, 1).PowerOutput);

        Assert.True(BaseCatalog.Get(BaseModuleType.Storage, 3).StorageSlots > BaseCatalog.Get(BaseModuleType.Storage, 1).StorageSlots);
        Assert.True(BaseCatalog.Get(BaseModuleType.Storage, 3).StorageWeightKg > BaseCatalog.Get(BaseModuleType.Storage, 1).StorageWeightKg);
        Assert.True(BaseCatalog.Get(BaseModuleType.Habitat, 3).CrewCapacity > BaseCatalog.Get(BaseModuleType.Habitat, 1).CrewCapacity);
        Assert.True(BaseCatalog.Get(BaseModuleType.Habitat, 3).Comfort > BaseCatalog.Get(BaseModuleType.Habitat, 1).Comfort);
        Assert.True(BaseCatalog.Get(BaseModuleType.Drill, 3).MiningUnitsPerCycle > BaseCatalog.Get(BaseModuleType.Drill, 1).MiningUnitsPerCycle);
        Assert.True(BaseCatalog.Get(BaseModuleType.Defense, 3).DefenseRating > BaseCatalog.Get(BaseModuleType.Defense, 1).DefenseRating);
        Assert.True(BaseCatalog.Get(BaseModuleType.Defense, 3).ShieldCapacity > BaseCatalog.Get(BaseModuleType.Defense, 1).ShieldCapacity);
        Assert.True(BaseCatalog.Get(BaseModuleType.Sensor, 3).SensorRangeKm > BaseCatalog.Get(BaseModuleType.Sensor, 1).SensorRangeKm);
        Assert.True(BaseCatalog.Get(BaseModuleType.Hangar, 3).FuelCapacity > BaseCatalog.Get(BaseModuleType.Hangar, 1).FuelCapacity);
        Assert.True(BaseCatalog.Get(BaseModuleType.Hangar, 3).FuelPerCycle > BaseCatalog.Get(BaseModuleType.Hangar, 1).FuelPerCycle);
        Assert.True(BaseCatalog.Get(BaseModuleType.Greenhouse, 3).ProductionUnitsPerCycle > BaseCatalog.Get(BaseModuleType.Greenhouse, 1).ProductionUnitsPerCycle);
        Assert.Equal(ItemDefs.PlantFoodId, BaseCatalog.Get(BaseModuleType.Greenhouse, 1).ProductionItemId);

        BaseModuleType[] consumers =
        {
            BaseModuleType.Fabricator,
            BaseModuleType.Hangar,
            BaseModuleType.Habitat,
            BaseModuleType.Drill,
            BaseModuleType.Defense,
            BaseModuleType.Sensor,
            BaseModuleType.Medbay,
            BaseModuleType.Greenhouse,
        };
        foreach (BaseModuleType type in consumers)
        {
            Assert.True(BaseCatalog.Get(type, 1).PowerConsumption > 0, $"{type} должен потреблять энергию");
        }

        Assert.Equal(0, BaseCatalog.Get(BaseModuleType.Storage, 1).PowerConsumption);
    }

    [Fact]
    public void Compatibility_RestrictsDrillAndGreenhouse()
    {
        foreach (BaseModuleType type in BaseCatalog.AllTypes)
        {
            Assert.False(BaseCatalog.IsCompatible(type, BaseSiteKind.Star));
        }

        BaseModuleType[] universal =
        {
            BaseModuleType.Generator,
            BaseModuleType.Storage,
            BaseModuleType.Fabricator,
            BaseModuleType.Hangar,
            BaseModuleType.Habitat,
            BaseModuleType.Defense,
            BaseModuleType.Sensor,
            BaseModuleType.Medbay,
        };
        foreach (BaseModuleType type in universal)
        {
            Assert.True(BaseCatalog.IsCompatible(type, BaseSiteKind.Orbital));
            Assert.True(BaseCatalog.IsCompatible(type, BaseSiteKind.Asteroid));
            Assert.True(BaseCatalog.IsCompatible(type, BaseSiteKind.Lagrange));
            Assert.True(BaseCatalog.IsCompatible(type, BaseSiteKind.Planetary));
        }

        Assert.True(BaseCatalog.IsCompatible(BaseModuleType.Drill, BaseSiteKind.Asteroid));
        Assert.True(BaseCatalog.IsCompatible(BaseModuleType.Drill, BaseSiteKind.Planetary));
        Assert.False(BaseCatalog.IsCompatible(BaseModuleType.Drill, BaseSiteKind.Orbital));
        Assert.False(BaseCatalog.IsCompatible(BaseModuleType.Drill, BaseSiteKind.Lagrange));
        Assert.False(BaseCatalog.IsCompatible(BaseModuleType.Drill, BaseSiteKind.Star));

        Assert.True(BaseCatalog.IsCompatible(BaseModuleType.Greenhouse, BaseSiteKind.Planetary));
        Assert.False(BaseCatalog.IsCompatible(BaseModuleType.Greenhouse, BaseSiteKind.Orbital));
        Assert.False(BaseCatalog.IsCompatible(BaseModuleType.Greenhouse, BaseSiteKind.Asteroid));
        Assert.False(BaseCatalog.IsCompatible(BaseModuleType.Greenhouse, BaseSiteKind.Lagrange));
        Assert.False(BaseCatalog.IsCompatible(BaseModuleType.Greenhouse, BaseSiteKind.Star));

        Assert.False(BaseCatalog.IsCompatible((BaseModuleType)999, BaseSiteKind.Orbital));
        Assert.Equal(BaseSiteKindFlags.None, BaseCatalog.KindToFlags(BaseSiteKind.Star));
    }

    [Fact]
    public void PowerPriority_OrdersLifeSupportAboveIndustry()
    {
        int habitat = BaseCatalog.GetPowerPriority(BaseModuleType.Habitat);
        int defense = BaseCatalog.GetPowerPriority(BaseModuleType.Defense);
        int medbay = BaseCatalog.GetPowerPriority(BaseModuleType.Medbay);
        int sensor = BaseCatalog.GetPowerPriority(BaseModuleType.Sensor);
        int greenhouse = BaseCatalog.GetPowerPriority(BaseModuleType.Greenhouse);
        int hangar = BaseCatalog.GetPowerPriority(BaseModuleType.Hangar);
        int fabricator = BaseCatalog.GetPowerPriority(BaseModuleType.Fabricator);
        int drill = BaseCatalog.GetPowerPriority(BaseModuleType.Drill);
        int storage = BaseCatalog.GetPowerPriority(BaseModuleType.Storage);
        int generator = BaseCatalog.GetPowerPriority(BaseModuleType.Generator);

        Assert.True(habitat > defense);
        Assert.True(defense > medbay);
        Assert.True(medbay > sensor);
        Assert.True(sensor > greenhouse);
        Assert.True(greenhouse > hangar);
        Assert.True(hangar > fabricator);
        Assert.True(fabricator > drill);
        Assert.True(drill > storage);
        Assert.True(storage > generator);
    }

    [Fact]
    public void GetAndTryGet_ValidateTypeAndTier()
    {
        Assert.False(BaseCatalog.TryGet(BaseModuleType.Generator, 0, out BaseModuleDefinition? zero));
        Assert.Null(zero);
        Assert.False(BaseCatalog.TryGet(BaseModuleType.Generator, 4, out BaseModuleDefinition? four));
        Assert.Null(four);
        Assert.False(BaseCatalog.TryGet((BaseModuleType)99, 1, out BaseModuleDefinition? unknown));
        Assert.Null(unknown);
        Assert.True(BaseCatalog.TryGet(BaseModuleType.Habitat, 2, out BaseModuleDefinition? habitat));
        Assert.NotNull(habitat);
        Assert.Equal("habitat-mk2", habitat!.Id);

        Assert.Throws<ArgumentOutOfRangeException>(() => BaseCatalog.Get(BaseModuleType.Generator, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseCatalog.Get(BaseModuleType.Generator, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseCatalog.Get((BaseModuleType)99, 1));
    }

    [Fact]
    public void RefiningCatalog_IsValid()
    {
        Assert.Equal(4, BaseRefiningCatalog.All.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (BaseRefineRecipe recipe in BaseRefiningCatalog.All)
        {
            Assert.True(ids.Add(recipe.Id));
            Assert.False(string.IsNullOrWhiteSpace(recipe.Name));
            Assert.NotEmpty(recipe.Inputs);
            Assert.NotEmpty(recipe.Outputs);
            foreach (RecipeIngredient input in recipe.Inputs)
            {
                Assert.True(ItemDefs.TryGet(input.ItemId, out _));
                Assert.True(input.Count > 0);
            }

            foreach (RecipeIngredient output in recipe.Outputs)
            {
                Assert.True(ItemDefs.TryGet(output.ItemId, out _));
                Assert.True(output.Count > 0);
            }
        }

        Assert.True(BaseRefiningCatalog.TryGet(BaseRefiningCatalog.Silica, out BaseRefineRecipe? silica));
        Assert.NotNull(silica);
        Assert.False(BaseRefiningCatalog.TryGet("unknown", out _));
        Assert.False(BaseRefiningCatalog.TryGet(null, out _));
    }
}
