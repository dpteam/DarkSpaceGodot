using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сериализации, валидации/клампов и детерминизма модуля.</summary>
public sealed class InventoryPersistenceTests
{
    [Fact]
    public void Persistence_RoundTrip_PreservesEverything_AndCamelCaseInvariant()
    {
        var system = new InventorySystem(
            personalSlots: 8,
            personalMaxWeightKg: 30,
            shipSlots: 6,
            shipMaxWeightKg: 100,
            roverSlots: 4,
            roverMaxWeightKg: 50);
        Assert.True(system.Personal.Add(ItemDefs.StoneId, 5).Success);
        Assert.True(system.Personal.Add(ItemDefs.WoodId, 3).Success);
        int stoneSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.StoneId);
        int woodSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.WoodId);
        InventoryResult wrap = system.WrapGift(new[] { stoneSlot, woodSlot }, "Сохранённый подарок", GiftWrapKind.NewYear);
        Assert.True(wrap.Success);
        Assert.True(system.Personal.Add(ItemDefs.MultitoolMkIId, 1, 88, 55).Success);
        Assert.True(system.Personal.Add(12, 2).Success);
        Assert.True(system.ShipHold.TryAdd(ItemDefs.IronOreId, 4).Success);
        Assert.True(system.Rover.TryAdd(ItemDefs.SandId, 2).Success);

        int toolSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIId);
        int medkitSlot = InventoryTestKit.FindSlot(system.Personal, 12);
        Assert.True(system.Personal.EquipQuickSlot(toolSlot, 0).Success);
        Assert.True(system.Personal.EquipQuickSlot(medkitSlot, 1).Success);
        Assert.True(system.Personal.SelectToolMode(ToolMode.Scan).Success);

        system.Survival.Health = 72.5;
        system.Survival.MaxOxygenSeconds = 720;
        system.Survival.OxygenSeconds = 333.25;
        system.Survival.MaxSuitEnergy = 120;
        system.Survival.SuitEnergy = 44.5;
        system.Survival.RadiationDose = 12.5;
        system.Survival.BodyTemperatureC = 35.5;
        system.Survival.EvacuationCount = 2;
        system.Survival.LastDeathCause = SurvivalDeathCause.Radiation;
        system.Survival.AirConverterActive = false;
        system.Survival.SuitSealed = true;

        CultureInfo original = CultureInfo.CurrentCulture;
        string json;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            json = system.ToJson();
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(json, system.ToJson());
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"catalogVersion\":1", json);
        Assert.Contains("\"quickSlots\"", json);
        Assert.Contains("\"activeToolSlot\"", json);
        Assert.Contains("\"gifts\"", json);
        Assert.Contains("\"survival\"", json);
        Assert.DoesNotContain("\"SchemaVersion\"", json);
        Assert.DoesNotContain("72,5", json);

        InventorySystem restored = InventorySystem.ReadJson(json);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(system.Personal.CapacitySlots, restored.Personal.CapacitySlots);
        InventoryTestKit.Close(system.Personal.MaxWeightKg, restored.Personal.MaxWeightKg, 1e-9);
        Assert.Equal(system.Personal.QuickSlots, restored.Personal.QuickSlots);
        Assert.Equal(system.Personal.ActiveToolSlot, restored.Personal.ActiveToolSlot);
        Assert.Equal(system.Personal.ActiveToolMode, restored.Personal.ActiveToolMode);
        Assert.Equal(0, restored.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, restored.Personal.Container.CountOf(ItemDefs.WoodId));
        Assert.Equal(1, restored.Personal.Container.CountOf(ItemDefs.GiftBoxId));
        Assert.Equal(4, restored.ShipHold.CountOf(ItemDefs.IronOreId));
        Assert.Equal(2, restored.Rover.CountOf(ItemDefs.SandId));
        Assert.Equal(1, restored.Gifts.Count);
        Assert.True(restored.Gifts.TryGet(wrap.GiftId, out GiftBoxData? gift));
        Assert.Equal("Сохранённый подарок", gift!.Note);
        Assert.Equal(GiftWrapKind.NewYear, gift.Wrap);
        Assert.Equal(2, gift.Contents.Count);

        int restoredToolSlot = InventoryTestKit.FindSlot(restored.Personal, ItemDefs.MultitoolMkIId);
        Assert.Equal(88, restored.Personal.Slots[restoredToolSlot]!.DurabilityPercent);
        Assert.Equal(55, restored.Personal.Slots[restoredToolSlot]!.Energy);
        Assert.Equal(2, restored.Personal.Container.CountOf(12));

        InventoryTestKit.Close(72.5, restored.Survival.Health, 1e-9);
        InventoryTestKit.Close(720, restored.Survival.MaxOxygenSeconds, 1e-9);
        InventoryTestKit.Close(333.25, restored.Survival.OxygenSeconds, 1e-9);
        InventoryTestKit.Close(120, restored.Survival.MaxSuitEnergy, 1e-9);
        InventoryTestKit.Close(44.5, restored.Survival.SuitEnergy, 1e-9);
        InventoryTestKit.Close(12.5, restored.Survival.RadiationDose, 1e-9);
        InventoryTestKit.Close(35.5, restored.Survival.BodyTemperatureC, 1e-9);
        Assert.Equal(2, restored.Survival.EvacuationCount);
        Assert.Equal(SurvivalDeathCause.Radiation, restored.Survival.LastDeathCause);
    }

    [Fact]
    public void Persistence_BrokenJsonAndSchema_AreRejected()
    {
        InventorySystem system = StarterKit.CreateNewGame();
        string json = system.ToJson();

        Assert.Throws<InvalidDataException>(() => InventorySystem.ReadJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => InventorySystem.ReadJson("not a json"));
        Assert.Throws<InvalidDataException>(() => InventorySystem.ReadJson("{"));
        Assert.Throws<InvalidDataException>(() => InventorySystem.ReadJson("null"));
        Assert.Throws<InvalidDataException>(() => InventorySystem.ReadJson("{}"));
        Assert.Throws<InvalidDataException>(() => InventorySystem.ReadJson("[]"));
        Assert.Throws<InvalidDataException>(() => InventorySaveState.FromJson("  "));
        Assert.Throws<InvalidDataException>(() => InventorySaveState.FromJson("broken"));

        Assert.False(InventorySystem.TryReadJson(null, out _));
        Assert.False(InventorySystem.TryReadJson(string.Empty, out _));
        Assert.False(InventorySystem.TryReadJson("not a json", out _));
        Assert.False(InventorySystem.TryReadJson("{}", out _));
        Assert.False(InventorySaveState.TryFromJson("not a json", out _));
        Assert.False(InventorySaveState.TryFromJson("", out _));
        Assert.True(InventorySaveState.TryFromJson(json, out InventorySaveState? parsed));
        Assert.NotNull(parsed);

        string wrongSchema = json.Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal);
        Assert.NotEqual(json, wrongSchema);
        Assert.Throws<InvalidDataException>(() => InventorySystem.ReadJson(wrongSchema));
        Assert.False(InventorySystem.TryReadJson(wrongSchema, out _));

        InventorySaveState state = system.CaptureSave();
        state.SchemaVersion = 99;
        Assert.Throws<InvalidDataException>(() => InventorySystem.FromSave(state));
        Assert.Throws<ArgumentNullException>(() => InventorySystem.FromSave(null!));
    }

    [Fact]
    public void Persistence_ClampsValuesAndDropsInvalidStacksAndGifts()
    {
        var save = new InventorySaveState
        {
            SchemaVersion = InventorySaveState.CurrentSchemaVersion,
            CatalogVersion = ItemDefs.CatalogVersion,
            Personal = new ContainerSaveData
            {
                CapacitySlots = 999,
                MaxWeightKg = 200,
                Slots = new List<StackSaveData?>
                {
                    new() { ItemId = ItemDefs.StoneId, Count = 9999, DurabilityPercent = 500, Energy = 123, GiftId = 7, ExtraWeightKg = 99 },
                    new() { ItemId = 99999, Count = 1 },
                    new() { ItemId = ItemDefs.IronOreId, Count = -5 },
                    new() { ItemId = ItemDefs.GiftBoxId, Count = 1, GiftId = 777 },
                    new() { ItemId = ItemDefs.MultitoolMkIIId, Count = 5, DurabilityPercent = -10, Energy = 9999 },
                    new() { ItemId = ItemDefs.GiftBoxId, Count = 2, GiftId = 5, ExtraWeightKg = 999 },
                },
            },
            ShipHold = new ContainerSaveData
            {
                CapacitySlots = 0,
                MaxWeightKg = -5,
                Slots = new List<StackSaveData?>
                {
                    new() { ItemId = ItemDefs.SandId, Count = 1 },
                },
            },
            Rover = null,
            QuickSlots = new[] { 4, 0, 99, -2 },
            ActiveToolSlot = 4,
            ActiveToolMode = (ToolMode)999,
            Gifts = new List<GiftBoxSaveData>
            {
                new()
                {
                    GiftId = 5,
                    Wrap = (GiftWrapKind)999,
                    Note = new string('я', InventoryMessages.MaxGiftNoteLength + 200),
                    Contents = new List<StackSaveData>
                    {
                        new() { ItemId = ItemDefs.StoneId, Count = 500 },
                        new() { ItemId = 12345, Count = 1 },
                        new() { ItemId = ItemDefs.WoodId, Count = 3 },
                    },
                },
                new()
                {
                    GiftId = 5,
                    Wrap = GiftWrapKind.Neutral,
                    Note = "duplicate",
                    Contents = new List<StackSaveData>(),
                },
                new()
                {
                    GiftId = 0,
                    Wrap = GiftWrapKind.Neutral,
                    Note = "invalid id",
                    Contents = new List<StackSaveData>(),
                },
            },
            NextGiftId = 0,
            Survival = new SurvivalSaveData
            {
                Health = 999,
                OxygenSeconds = -50,
                MaxOxygenSeconds = 0,
                SuitEnergy = 9999,
                MaxSuitEnergy = -10,
                RadiationDose = -5,
                BodyTemperatureC = 500,
                EvacuationCount = -5,
                LastDeathCause = (SurvivalDeathCause)999,
            },
        };

        InventorySystem restored = InventorySystem.FromSave(save);

        Assert.Equal(48, restored.Personal.CapacitySlots);
        Assert.Equal(1, restored.Gifts.Count);
        Assert.True(restored.Gifts.TryGet(5, out GiftBoxData? gift));
        Assert.Equal(GiftWrapKind.Neutral, gift!.Wrap);
        Assert.Equal(InventoryMessages.MaxGiftNoteLength, gift.Note.Length);
        Assert.Equal(2, gift.Contents.Count);
        Assert.Equal(50, gift.Contents[0].Count);
        Assert.Equal(ItemDefs.WoodId, gift.Contents[1].ItemId);
        Assert.Equal(3, gift.Contents[1].Count);
        Assert.True(restored.Gifts.NextGiftId >= 6);

        Assert.Equal(50, restored.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, restored.Personal.Container.CountOf(99999));
        Assert.Equal(0, restored.Personal.Container.CountOf(ItemDefs.IronOreId));
        Assert.Equal(1, restored.Personal.Container.CountOf(ItemDefs.MultitoolMkIIId));
        Assert.Equal(1, restored.Personal.Container.CountOf(ItemDefs.GiftBoxId));
        Assert.Equal(1, restored.Personal.Slots[4]!.Count);
        Assert.Equal(0, restored.Personal.Slots[4]!.DurabilityPercent);
        Assert.Equal(ItemDefs.GetById(ItemDefs.MultitoolMkIIId).MaxEnergy, restored.Personal.Slots[4]!.Energy);
        Assert.Equal(ItemDefs.StoneId, restored.Personal.Slots[0]!.ItemId);
        Assert.Equal(0, restored.Personal.Slots[0]!.GiftId);
        Assert.Equal(0, restored.Personal.Slots[0]!.Energy);
        Assert.Equal(0, restored.Personal.Slots[0]!.ExtraWeightKg);
        Assert.Null(restored.Personal.Slots[1]);
        Assert.Null(restored.Personal.Slots[2]);
        Assert.Null(restored.Personal.Slots[3]);
        Assert.Equal(5, restored.Personal.Slots[5]!.GiftId);
        InventoryTestKit.Close(gift.ContentsWeightKg, restored.Personal.Slots[5]!.ExtraWeightKg, 1e-6);
        Assert.True(restored.Personal.WeightKg <= restored.Personal.MaxWeightKg + 1e-9);

        Assert.Equal(4, restored.Personal.QuickSlots[0]);
        Assert.Equal(-1, restored.Personal.QuickSlots[1]);
        Assert.Equal(-1, restored.Personal.QuickSlots[2]);
        Assert.Equal(-1, restored.Personal.QuickSlots[3]);
        Assert.Equal(4, restored.Personal.ActiveToolSlot);
        Assert.Equal(ToolMode.Mining, restored.Personal.ActiveToolMode);

        Assert.Equal(InventorySystem.DefaultShipHoldSlots, restored.ShipHold.CapacitySlots);
        InventoryTestKit.Close(InventorySystem.DefaultShipHoldWeightKg, restored.ShipHold.MaxWeightKg, 1e-9);
        Assert.Equal(1, restored.ShipHold.CountOf(ItemDefs.SandId));
        Assert.Equal(InventorySystem.DefaultRoverSlots, restored.Rover.CapacitySlots);
        InventoryTestKit.Close(InventorySystem.DefaultRoverWeightKg, restored.Rover.MaxWeightKg, 1e-9);

        InventoryTestKit.Close(100, restored.Survival.Health, 1e-9);
        InventoryTestKit.Close(0, restored.Survival.OxygenSeconds, 1e-9);
        InventoryTestKit.Close(SurvivalState.DefaultMaxOxygenSeconds, restored.Survival.MaxOxygenSeconds, 1e-9);
        InventoryTestKit.Close(SurvivalState.DefaultMaxSuitEnergy, restored.Survival.SuitEnergy, 1e-9);
        InventoryTestKit.Close(SurvivalState.DefaultMaxSuitEnergy, restored.Survival.MaxSuitEnergy, 1e-9);
        InventoryTestKit.Close(0, restored.Survival.RadiationDose, 1e-9);
        InventoryTestKit.Close(80, restored.Survival.BodyTemperatureC, 1e-9);
        Assert.Equal(0, restored.Survival.EvacuationCount);
        Assert.Equal(SurvivalDeathCause.None, restored.Survival.LastDeathCause);
    }

    [Fact]
    public void Persistence_EnforcesWeightAndRejectsDuplicateGiftReferences()
    {
        var save = new InventorySaveState
        {
            SchemaVersion = InventorySaveState.CurrentSchemaVersion,
            CatalogVersion = ItemDefs.CatalogVersion,
            Personal = new ContainerSaveData
            {
                CapacitySlots = 10,
                MaxWeightKg = 10,
                Slots = new List<StackSaveData?>
                {
                    new() { ItemId = ItemDefs.StoneId, Count = 20 },
                    new() { ItemId = ItemDefs.WoodId, Count = 5 },
                    new() { ItemId = ItemDefs.IronOreId, Count = 5 },
                },
            },
            ShipHold = new ContainerSaveData
            {
                CapacitySlots = 2,
                MaxWeightKg = 100,
                Slots = new List<StackSaveData?>
                {
                    new() { ItemId = ItemDefs.GiftBoxId, Count = 1, GiftId = 3, ExtraWeightKg = 999 },
                    new() { ItemId = ItemDefs.GiftBoxId, Count = 1, GiftId = 3 },
                },
            },
            Rover = new ContainerSaveData
            {
                CapacitySlots = 2,
                MaxWeightKg = 100,
                Slots = new List<StackSaveData?>
                {
                    new() { ItemId = ItemDefs.SandId, Count = 1 },
                },
            },
            QuickSlots = new int[0],
            ActiveToolSlot = 0,
            ActiveToolMode = ToolMode.Scan,
            Gifts = new List<GiftBoxSaveData>
            {
                new()
                {
                    GiftId = 3,
                    Wrap = GiftWrapKind.Birthday,
                    Note = "dup test",
                    Contents = new List<StackSaveData> { new() { ItemId = ItemDefs.StoneId, Count = 1 } },
                },
            },
            NextGiftId = 4,
            Survival = new SurvivalSaveData(),
        };

        InventorySystem restored = InventorySystem.FromSave(save);
        Assert.Equal(0, restored.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(5, restored.Personal.Container.CountOf(ItemDefs.WoodId));
        Assert.Equal(5, restored.Personal.Container.CountOf(ItemDefs.IronOreId));
        InventoryTestKit.Close(10.0, restored.Personal.WeightKg, 1e-6);
        Assert.True(restored.Personal.WeightKg <= restored.Personal.MaxWeightKg + 1e-9);

        Assert.Equal(1, restored.ShipHold.CountOf(ItemDefs.GiftBoxId));
        Assert.Null(restored.ShipHold.Slots[1]);
        Assert.Equal(1, restored.Gifts.Count);
        Assert.Equal(ItemDefs.GiftBoxId, restored.ShipHold.Slots[0]!.ItemId);
        Assert.Equal(3, restored.ShipHold.Slots[0]!.GiftId);
        InventoryTestKit.Close(0.6, restored.ShipHold.Slots[0]!.ExtraWeightKg, 1e-6);
        Assert.Equal(-1, restored.Personal.ActiveToolSlot);
        Assert.Equal(ToolMode.None, restored.Personal.ActiveToolMode);
        Assert.Equal(1, restored.Rover.CountOf(ItemDefs.SandId));
        Assert.Equal(2, restored.Rover.CapacitySlots);
    }

    [Fact]
    public void Persistence_OverweightContainer_KeepsInvariant()
    {
        var save = new InventorySaveState
        {
            SchemaVersion = InventorySaveState.CurrentSchemaVersion,
            CatalogVersion = ItemDefs.CatalogVersion,
            Personal = new ContainerSaveData
            {
                CapacitySlots = 2,
                MaxWeightKg = 2.0,
                Slots = new List<StackSaveData?>
                {
                    new() { ItemId = ItemDefs.StoneId, Count = 10 },
                    new() { ItemId = ItemDefs.StoneId, Count = 2 },
                },
            },
            Survival = new SurvivalSaveData(),
        };

        InventorySystem restored = InventorySystem.FromSave(save);
        Assert.Equal(2, restored.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.True(restored.Personal.WeightKg <= restored.Personal.MaxWeightKg + 1e-9);
        Assert.Null(restored.Personal.Slots[0]);
        Assert.Equal(2, restored.Personal.Slots[1]!.Count);
    }

    [Fact]
    public void Determinism_TwoMixedScenarioRuns_ProduceIdenticalJsonAndResults()
    {
        string Run(ulong seed)
        {
            InventorySystem system = StarterKit.CreateNewGame();
            Assert.True(system.Personal.Add(ItemDefs.StoneId, 7).Success);
            Assert.True(system.Personal.Add(ItemDefs.IronOreId, 2).Success);
            Assert.True(system.Personal.Add(ItemDefs.FiberId, 6).Success);
            Assert.True(system.Personal.Add(ItemDefs.WoodId, 4).Success);
            Assert.True(system.Personal.Add(ItemDefs.PlantsId, 4).Success);
            Assert.True(system.Personal.Add(ItemDefs.AcidReagentsId, 2).Success);

            Assert.True(system.Craft(RecipeCatalog.GiftBox).Success);
            Assert.True(system.Craft(RecipeCatalog.Medkit).Success);

            int fiberSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.FiberId);
            int plantsSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.PlantsId);
            int woodSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.WoodId);
            Assert.True(system.WrapGift(new[] { fiberSlot, plantsSlot }, "детерминизм", GiftWrapKind.NewYear).Success);
            Assert.True(system.MoveToShip(woodSlot, 2).Success);
            Assert.Equal(InventoryErrorCode.InvalidCount, system.Personal.Add(ItemDefs.StoneId, 0).Code);

            int toolSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIId);
            Assert.True(system.Personal.EquipQuickSlot(toolSlot, 0).Success);
            Assert.True(system.Personal.SelectToolMode(ToolMode.Harvest).Success);

            for (int tick = 0; tick < 40; tick++)
            {
                PlanetType type = tick < 15 ? PlanetType.Desert : tick < 30 ? PlanetType.Ice : PlanetType.Oceanic;
                EnvironmentProfile env = EnvironmentTable.Resolve(type, seed, tick * 3.0);
                SurvivalTickResult result = system.TickSurvival(env, 3.0, seed);
                Assert.True(result.Valid);
            }

            system.Survival.OxygenSeconds = 0;
            system.Survival.Health = 1;
            EnvironmentProfile lethal = EnvironmentTable.Resolve(PlanetType.Rocky, seed, 500.0);
            SurvivalTickResult evac = system.TickSurvival(lethal, 1.0, seed);
            Assert.True(evac.Evacuated);
            return system.ToJson();
        }

        string first = Run(0x51A7UL);
        string second = Run(0x51A7UL);
        Assert.Equal(first, second);
        Assert.False(string.IsNullOrWhiteSpace(first));
        Assert.True(InventorySystem.TryReadJson(first, out InventorySystem? restored));
        Assert.Equal(first, restored!.ToJson());
    }
}
