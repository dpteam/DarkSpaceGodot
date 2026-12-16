using System;
using System.Collections.Generic;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты каталога модулей, палитр, эмблем и предустановок редактора кораблей.</summary>
public sealed class ShipyardCatalogTests
{
    [Fact]
    public void Catalog_ModulesHaveUniqueIds_AndPassValidation()
    {
        Assert.True(ShipyardCatalog.CatalogVersion >= 1);
        Assert.InRange(ShipyardCatalog.Hulls.Count, 2, 4);
        Assert.True(ShipyardCatalog.Cabins.Count >= 3);
        Assert.True(ShipyardCatalog.Engines.Count >= 3);
        Assert.True(ShipyardCatalog.Wings.Count >= 4);
        Assert.True(ShipyardCatalog.Utilities.Count >= 7);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (ShipModule module in ShipyardCatalog.AllModules)
        {
            Assert.True(ids.Add(module.Id), $"Повторяется Id модуля: {module.Id}");
            Assert.False(string.IsNullOrWhiteSpace(module.Name));
            Assert.True(module.DryMass > 0.0);
            Assert.True(module.Cost >= 0.0);
            Assert.True(double.IsFinite(module.DryMass));
            Assert.True(double.IsFinite(module.Cost));
            module.Validate();
            Assert.Same(module, ShipyardCatalog.FindModule(module.Id));
        }

        Assert.Equal(
            ShipyardCatalog.Hulls.Count
                + ShipyardCatalog.Cabins.Count
                + ShipyardCatalog.Engines.Count
                + ShipyardCatalog.Wings.Count
                + ShipyardCatalog.Utilities.Count,
            ShipyardCatalog.AllModules.Count);
    }

    [Fact]
    public void Catalog_ContainsEveryUtilityKind_AndAllCompatibilityTargetsExist()
    {
        var kinds = new HashSet<UtilityKind>();
        foreach (UtilityModule utility in ShipyardCatalog.Utilities)
        {
            kinds.Add(utility.Kind);
            utility.Validate();
            if (utility.Kind == UtilityKind.Weapon)
            {
                Assert.NotNull(utility.Weapon);
                utility.Weapon!.Validate();
            }
            else
            {
                Assert.Null(utility.Weapon);
            }
        }

        foreach (UtilityKind kind in Enum.GetValues<UtilityKind>())
        {
            Assert.Contains(kind, kinds);
        }

        foreach (ShipModule module in ShipyardCatalog.AllModules)
        {
            if (module is HullModule hull)
            {
                Assert.Equal(ShipModuleCategory.Hull, hull.Category);
                Assert.Empty(hull.CompatibleHullIds);
                Assert.NotEqual(UtilityKindMask.None, hull.AllowedUtilityKinds);
                continue;
            }

            if (module is UtilityModule)
            {
                Assert.Empty(module.CompatibleHullIds);
            }
            else
            {
                Assert.NotEmpty(module.CompatibleHullIds);
            }

            foreach (string hullId in module.CompatibleHullIds)
            {
                Assert.NotNull(ShipyardCatalog.FindHull(hullId));
            }
        }

        foreach (HullModule hull in ShipyardCatalog.Hulls)
        {
            HullModule? found = ShipyardCatalog.FindHull(hull.Id);
            Assert.Same(hull, found);
            Assert.Equal(hull.Id, found!.Id);
            Assert.NotEmpty(hull.AllowedUtilityKinds.ToString());
        }
    }

    [Fact]
    public void Catalog_PalettesAndEmblems_AreUniqueAndAssetFree()
    {
        Assert.True(ShipyardCatalog.Palettes.Count >= 3);
        Assert.True(ShipyardCatalog.Emblems.Count >= 3);

        var paletteIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (PaintPalette palette in ShipyardCatalog.Palettes)
        {
            palette.Validate();
            Assert.True(paletteIds.Add(palette.Id));
            Assert.InRange(palette.Colors.Count, 3, ShipyardRules.MaxPaletteColors);
            foreach (uint color in palette.Colors)
            {
                Assert.InRange(color, 0u, 0xFFFFFFu);
            }

            Assert.Same(palette, ShipyardCatalog.FindPalette(palette.Id));
        }

        var emblemIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (EmblemGlyph emblem in ShipyardCatalog.Emblems)
        {
            emblem.Validate();
            Assert.True(emblemIds.Add(emblem.Id));
            Assert.False(string.IsNullOrWhiteSpace(emblem.Glyph));
            Assert.Same(emblem, ShipyardCatalog.FindEmblem(emblem.Id));
        }

        Assert.NotNull(ShipyardCatalog.FindPalette(ShipyardCatalog.DefaultPaletteId));
        Assert.NotNull(ShipyardCatalog.FindEmblem(ShipyardCatalog.DefaultEmblemId));
        Assert.Null(ShipyardCatalog.FindModule("no-such-module"));
        Assert.Null(ShipyardCatalog.FindModule(null));
        Assert.Null(ShipyardCatalog.FindPalette("no-such-palette"));
        Assert.Null(ShipyardCatalog.FindEmblem("no-such-emblem"));
    }

    [Fact]
    public void Catalog_PresetsHaveUniqueIds_AndAllValid()
    {
        Assert.True(ShipyardPresets.All.Count >= 4);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (ShipPresetDefinition preset in ShipyardPresets.All)
        {
            Assert.True(ids.Add(preset.Id), $"Повторяется Id предустановки: {preset.Id}");
            Assert.Same(preset, ShipyardPresets.Find(preset.Id));
            ShipBuild build = ShipyardSystem.CreatePreset(preset.Id);
            ShipyardValidationResult validation = ShipyardSystem.Validate(build);
            string reason = validation.Errors.Count > 0 ? validation.Errors[0].Message : string.Empty;
            Assert.True(validation.IsValid, $"{preset.Id}: {reason}");
            Assert.NotNull(ShipyardSystem.Evaluate(build).Stats);
        }

        Assert.True(ShipyardSystem.TryCreatePreset(ShipyardPresets.ReferenceId, out ShipBuild? presetBuild));
        Assert.NotNull(presetBuild);
        Assert.False(ShipyardSystem.TryCreatePreset("no-such-preset", out _));
        Assert.False(ShipyardSystem.TryCreatePreset(null, out _));
        Assert.Throws<ArgumentException>(() => ShipyardSystem.CreatePreset("no-such-preset"));
        Assert.Throws<ArgumentException>(() => ShipyardSystem.CreatePreset(""));
    }

    [Fact]
    public void Catalog_DefaultBuild_UsesDefaultModules_AndMatchesReferencePreset()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.Equal(ShipyardCatalog.DefaultHullId, build.HullId);
        Assert.Equal(ShipyardCatalog.DefaultCabinId, build.CabinId);
        Assert.Equal(ShipyardCatalog.DefaultEngineId, build.EngineId);
        Assert.Equal(ShipyardCatalog.DefaultWingsId, build.WingsId);
        Assert.Empty(build.UtilityModuleIds);
        Assert.Equal(ShipyardCatalog.DefaultPaletteId, build.Paint.PaletteId);
        Assert.Equal(ShipyardCatalog.DefaultEmblemId, build.Paint.EmblemId);
        Assert.Equal(100.0, build.HullConditionPercent);

        ShipBuild preset = ShipyardSystem.CreatePreset(ShipyardPresets.ReferenceId);
        Assert.Equal(ShipyardSystem.ToJson(build), ShipyardSystem.ToJson(preset));
        Assert.Equal(ShipyardSystem.ComputeStats(build), ShipyardSystem.ComputeStats(preset));
        Assert.Same(ShipyardCatalog.AllModules, ShipyardCatalog.AllModules);
        Assert.Equal(ShipyardSystem.CreateDefault().HullId, ShipyardSystem.CreateDefault().HullId);
    }
}
