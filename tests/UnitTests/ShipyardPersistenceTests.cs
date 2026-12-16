using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты JSON-сохранения, клампов и нормализации редактора кораблей.</summary>
public sealed class ShipyardPersistenceTests
{
    [Fact]
    public void Json_RoundTrip_PreservesBuildPaintConditionAndStats()
    {
        ShipBuild original = ShipyardSystem.CreatePreset(ShipyardPresets.CruiserId);
        Assert.True(ShipyardSystem.SetPaint(
            original,
            ShipyardCatalog.RustPaletteId,
            1,
            2,
            0,
            ShipyardCatalog.ClansEmblemId).Accepted);
        Assert.True(ShipyardSystem.SetCondition(original, 42.5).Accepted);
        Assert.True(ShipyardSystem.Rename(original, "Око-7").Accepted);

        ShipyardSaveState save = ShipyardSystem.CaptureSave(original);
        Assert.Equal(ShipyardSaveState.CurrentSchemaVersion, save.SchemaVersion);
        Assert.Equal(ShipyardCatalog.CatalogVersion, save.CatalogVersion);
        Assert.Equal("Око-7", save.Name);
        Assert.Equal(ShipyardCatalog.CruiserHullId, save.HullId);
        Assert.NotNull(save.UtilityIds);
        Assert.Equal(5, save.UtilityIds!.Count);
        Assert.Equal(ShipyardCatalog.RustPaletteId, save.PaletteId);
        Assert.Equal(ShipyardCatalog.ClansEmblemId, save.EmblemId);
        Assert.Equal(42.5, save.HullConditionPercent);

        string json = ShipyardSystem.ToJson(original);
        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"catalogVersion\":1", json);
        Assert.Contains("\"hullId\":\"hull-cruiser\"", json);
        Assert.Contains("\"utilityIds\":", json);
        Assert.Contains("\"paletteId\":\"palette-rust\"", json);
        Assert.Contains("\"emblemId\":\"emblem-clans\"", json);
        Assert.Contains("\"hullConditionPercent\":42.5", json);
        Assert.DoesNotContain("\"HullId\"", json);

        ShipBuild restored = ShipyardSystem.ReadJson(json);
        Assert.Equal(json, ShipyardSystem.ToJson(restored));
        Assert.Equal(original.Name, restored.Name);
        Assert.Equal(original.HullId, restored.HullId);
        Assert.Equal(original.CabinId, restored.CabinId);
        Assert.Equal(original.EngineId, restored.EngineId);
        Assert.Equal(original.WingsId, restored.WingsId);
        Assert.Equal(original.UtilityModuleIds, restored.UtilityModuleIds);
        Assert.Equal(original.Paint, restored.Paint);
        Assert.Equal(original.HullConditionPercent, restored.HullConditionPercent);
        Assert.Equal(ShipyardSystem.ComputeStats(original), ShipyardSystem.ComputeStats(restored));

        Assert.True(ShipyardSystem.TryReadJson(json, out ShipBuild? maybe));
        Assert.NotNull(maybe);
        Assert.Equal(json, ShipyardSystem.ToJson(maybe!));
        Assert.True(ShipyardSystem.TryFromSave(save, out ShipBuild? fromSave));
        Assert.Equal(json, ShipyardSystem.ToJson(fromSave!));
    }

    [Fact]
    public void Json_IsCamelCaseAndCultureInvariant()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.SetCondition(build, 42.5).Accepted);

        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string invariantJson = ShipyardSystem.ToJson(build);

            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string russianJson = ShipyardSystem.ToJson(build);

            Assert.Equal(invariantJson, russianJson);
            Assert.Contains("\"hullConditionPercent\":42.5", russianJson);
            Assert.Contains("\"catalogVersion\":", russianJson);
            ShipyardValidationResult russianValidation = ShipyardSystem.Validate(build);
            Assert.True(russianValidation.IsValid);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Json_BrokenOrUnsupportedData_RejectsGracefully()
    {
        Assert.False(ShipyardSaveState.TryFromJson(null, out _));
        Assert.False(ShipyardSaveState.TryFromJson("", out _));
        Assert.False(ShipyardSaveState.TryFromJson("not json", out _));
        Assert.False(ShipyardSaveState.TryFromJson("null", out _));
        Assert.False(ShipyardSaveState.TryFromJson("[]", out _));
        Assert.Throws<InvalidDataException>(() => ShipyardSaveState.FromJson(""));
        Assert.Throws<InvalidDataException>(() => ShipyardSaveState.FromJson("not json"));
        Assert.Throws<InvalidDataException>(() => ShipyardSaveState.FromJson("null"));
        Assert.Throws<ArgumentNullException>(() => ShipyardSaveState.FromJson(null!));

        Assert.False(ShipyardSystem.TryReadJson(null, out _));
        Assert.False(ShipyardSystem.TryReadJson("", out _));
        Assert.False(ShipyardSystem.TryReadJson("{}", out _));
        Assert.False(ShipyardSystem.TryReadJson("{\"schemaVersion\":99}", out _));
        Assert.True(ShipyardSystem.TryReadJson("{\"schemaVersion\":1,\"hullId\":null}", out ShipBuild? minimal));
        Assert.NotNull(minimal);
        Assert.Equal(ShipyardCatalog.DefaultHullId, minimal!.HullId);
        Assert.True(ShipyardSystem.Validate(minimal).IsValid);
        Assert.Throws<InvalidDataException>(() => ShipyardSystem.ReadJson("not json"));
        Assert.Throws<InvalidDataException>(() => ShipyardSystem.ReadJson("{}"));
        Assert.Throws<InvalidDataException>(() => ShipyardSystem.ReadJson("{\"schemaVersion\":99}"));
        Assert.Throws<ArgumentNullException>(() => ShipyardSystem.FromSave(null!));
        Assert.Throws<ArgumentNullException>(() => ShipyardSystem.CaptureSave(null!));
        Assert.Throws<ArgumentNullException>(() => ShipyardSystem.ToJson(null!));
        Assert.False(ShipyardSystem.TryFromSave(null, out _));

        string valid = ShipyardSystem.ToJson(ShipyardSystem.CreateDefault());
        Assert.True(ShipyardSystem.TryReadJson(valid, out ShipBuild? restored));
        Assert.NotNull(restored);
        Assert.Equal(valid, ShipyardSystem.ToJson(restored!));
    }

    [Fact]
    public void FromSave_NormalizesUnknownModulesPaintAndCondition()
    {
        ShipyardSaveState save = ShipyardSystem.CaptureSave(ShipyardSystem.CreateDefault());
        save.HullId = "ghost-hull";
        save.CabinId = "ghost-cabin";
        save.EngineId = "ghost-engine";
        save.WingsId = "ghost-wings";
        save.UtilityIds = new List<string>
        {
            "ghost-util",
            ShipyardCatalog.CargoPodId,
            ShipyardCatalog.DefaultCabinId,
            ShipyardCatalog.ShieldEmitterId,
            ShipyardCatalog.ScannerId,
            ShipyardCatalog.TugClampId,
            ShipyardCatalog.DrillRigId,
        };
        save.PaletteId = "ghost-palette";
        save.PrimaryColorIndex = -5;
        save.SecondaryColorIndex = 99;
        save.AccentColorIndex = 2;
        save.EmblemId = "ghost-emblem";
        save.Name = "   ";
        save.HullConditionPercent = double.NaN;

        ShipBuild restored = ShipyardSystem.FromSave(save);
        ShipyardValidationResult validation = ShipyardSystem.Validate(restored);
        Assert.True(validation.IsValid, validation.Errors.Count > 0 ? validation.Errors[0].Message : "");
        Assert.Equal(ShipyardCatalog.DefaultHullId, restored.HullId);
        Assert.Equal(ShipyardCatalog.DefaultCabinId, restored.CabinId);
        Assert.Equal(ShipyardCatalog.DefaultEngineId, restored.EngineId);
        Assert.Equal(ShipyardCatalog.DefaultWingsId, restored.WingsId);
        Assert.Equal(ShipyardCatalog.DefaultPaletteId, restored.Paint.PaletteId);
        Assert.Equal(0, restored.Paint.PrimaryColorIndex);
        Assert.Equal(3, restored.Paint.SecondaryColorIndex);
        Assert.Equal(2, restored.Paint.AccentColorIndex);
        Assert.Equal(ShipyardCatalog.DefaultEmblemId, restored.Paint.EmblemId);
        Assert.Equal("Сборка", restored.Name);
        Assert.Equal(100.0, restored.HullConditionPercent);
        Assert.Equal(
            new[]
            {
                ShipyardCatalog.CargoPodId,
                ShipyardCatalog.ShieldEmitterId,
                ShipyardCatalog.ScannerId,
                ShipyardCatalog.TugClampId,
            },
            restored.UtilityModuleIds);

        // Крейсеру несовместимы «Змей» и «Панорама»: подставляются дефолтные совместимые модули.
        ShipyardSaveState cruiser = ShipyardSystem.CaptureSave(ShipyardSystem.CreatePreset(ShipyardPresets.CruiserId));
        cruiser.EngineId = ShipyardCatalog.DefaultEngineId;
        cruiser.CabinId = ShipyardCatalog.PanoramicCabinId;
        cruiser.WingsId = "broken-wings";
        cruiser.UtilityIds = new List<string> { ShipyardCatalog.PulseLaserId, "bad", ShipyardCatalog.PulseLaserId };
        cruiser.HullConditionPercent = 0.0;
        ShipBuild restoredCruiser = ShipyardSystem.FromSave(cruiser);
        Assert.True(ShipyardSystem.Validate(restoredCruiser).IsValid);
        Assert.Equal(ShipyardCatalog.CruiserHullId, restoredCruiser.HullId);
        Assert.Equal(ShipyardCatalog.HeavyEngineId, restoredCruiser.EngineId);
        Assert.Equal(ShipyardCatalog.DefaultCabinId, restoredCruiser.CabinId);
        Assert.Equal(ShipyardCatalog.DefaultWingsId, restoredCruiser.WingsId);
        Assert.Equal(
            new[] { ShipyardCatalog.PulseLaserId, ShipyardCatalog.PulseLaserId },
            restoredCruiser.UtilityModuleIds);
        Assert.Equal(0.0, restoredCruiser.HullConditionPercent);
    }

    [Fact]
    public void FromSave_ClampsNameLengthAndCondition_AndDropsOverBudgetUtilities()
    {
        ShipyardSaveState save = ShipyardSystem.CaptureSave(ShipyardSystem.CreateDefault());
        save.Name = "  " + new string('Ж', 60) + "  ";
        save.HullConditionPercent = 250.0;
        save.UtilityIds = new List<string>
        {
            ShipyardCatalog.CargoPodId,
            ShipyardCatalog.ShieldEmitterId,
            ShipyardCatalog.ScannerId,
            ShipyardCatalog.TugClampId,
            ShipyardCatalog.DrillRigId,
        };
        ShipBuild clamped = ShipyardSystem.FromSave(save);
        Assert.Equal(ShipyardRules.MaxNameLength, clamped.Name.Length);
        Assert.Equal(100.0, clamped.HullConditionPercent);
        Assert.True(ShipyardSystem.Validate(clamped).IsValid);

        ShipyardSaveState cold = ShipyardSystem.CaptureSave(ShipyardSystem.CreateDefault());
        cold.HullConditionPercent = -40.0;
        Assert.Equal(0.0, ShipyardSystem.FromSave(cold).HullConditionPercent);

        ShipyardSaveState heavy = ShipyardSystem.CaptureSave(ShipyardSystem.CreatePreset(ShipyardPresets.CourierId));
        heavy.UtilityIds = new List<string>
        {
            ShipyardCatalog.ShieldEmitterId,
            ShipyardCatalog.ShieldEmitterId,
            ShipyardCatalog.ShieldEmitterId,
            ShipyardCatalog.ShieldEmitterId,
        };
        ShipBuild trimmed = ShipyardSystem.FromSave(heavy);
        Assert.True(ShipyardSystem.Validate(trimmed).IsValid);
        Assert.True(trimmed.UtilityCount <= 2);
        Assert.Equal(ShipyardCatalog.ScoutHullId, trimmed.HullId);
    }
}
