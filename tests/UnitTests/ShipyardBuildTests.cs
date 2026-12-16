using System;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты сборки, замены/снятия модулей, совместимости, слотов и отказов.</summary>
public sealed class ShipyardBuildTests
{
    [Fact]
    public void DefaultBuild_IsValid_AndHasNoWarnings()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        ShipyardValidationResult validation = ShipyardSystem.Validate(build);
        Assert.True(validation.IsValid);
        Assert.Empty(validation.Errors);
        Assert.Empty(validation.Warnings);
        Assert.False(validation.HasWarnings);

        ShipyardEvaluation evaluation = ShipyardSystem.Evaluate(build);
        Assert.True(evaluation.Validation.IsValid);
        Assert.NotNull(evaluation.Stats);
        Assert.Equal(50.0, evaluation.Stats!.DryMass);
        Assert.Equal(9000.0, evaluation.Stats.TotalCost);
    }

    [Fact]
    public void SetCoreModules_Replace_AndRejectWrongCategoryOrUnknown()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        string before = ShipyardSystem.ToJson(build);

        ShipyardOperationResult wrong = ShipyardSystem.SetCabin(build, ShipyardCatalog.DefaultEngineId);
        Assert.False(wrong.Accepted);
        Assert.Equal(ShipyardIssueCode.WrongModuleCategory, wrong.Code);
        Assert.Contains("не является", wrong.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        ShipyardOperationResult unknown = ShipyardSystem.SetWings(build, "no-such-wings");
        Assert.False(unknown.Accepted);
        Assert.Equal(ShipyardIssueCode.UnknownModule, unknown.Code);
        Assert.Contains("Неизвестный", unknown.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        ShipyardOperationResult missing = ShipyardSystem.SetEngine(build, "  ");
        Assert.False(missing.Accepted);
        Assert.Equal(ShipyardIssueCode.MissingModule, missing.Code);
        Assert.Contains("Не выбран", missing.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        ShipyardOperationResult cabin = ShipyardSystem.SetCabin(build, ShipyardCatalog.ArmoredCabinId);
        Assert.True(cabin.Accepted);
        Assert.Equal(ShipyardIssueCode.None, cabin.Code);
        Assert.Equal(ShipyardCatalog.ArmoredCabinId, build.CabinId);
        ShipDerivedStats armored = ShipyardSystem.ComputeStats(build);
        Assert.Equal(55.0, armored.DryMass);
        Assert.Equal(10200.0, armored.TotalCost);
        Assert.Equal(200.0, armored.MaxHull);
        Assert.Equal(0.20, armored.ArmorMitigation, 12);

        ShipyardOperationResult back = ShipyardSystem.SetCabin(build, ShipyardCatalog.DefaultCabinId);
        Assert.True(back.Accepted);
        Assert.Equal(50.0, ShipyardSystem.ComputeStats(build).DryMass);
    }

    [Fact]
    public void IncompatibleModules_AreRejected_AndBuildStaysUnchanged()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        string before = ShipyardSystem.ToJson(build);

        ShipyardOperationResult heavy = ShipyardSystem.SetEngine(build, ShipyardCatalog.HeavyEngineId);
        Assert.False(heavy.Accepted);
        Assert.Equal(ShipyardIssueCode.IncompatibleWithHull, heavy.Code);
        Assert.Contains("несовместим", heavy.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        ShipyardOperationResult hull = ShipyardSystem.SetHull(build, ShipyardCatalog.CruiserHullId);
        Assert.False(hull.Accepted);
        Assert.Equal(ShipyardIssueCode.IncompatibleWithHull, hull.Code);
        Assert.Contains("несовместим", hull.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        // Панорамная кабина не подходит крейсеру.
        ShipBuild frigate = ShipyardSystem.CreatePreset(ShipyardPresets.FrigateId);
        Assert.True(ShipyardSystem.SetCabin(frigate, ShipyardCatalog.PanoramicCabinId).Accepted);
        ShipyardOperationResult toCruiser = ShipyardSystem.SetHull(frigate, ShipyardCatalog.CruiserHullId);
        Assert.False(toCruiser.Accepted);
        Assert.Equal(ShipyardIssueCode.IncompatibleWithHull, toCruiser.Code);
        Assert.Contains("несовместима", toCruiser.Message);

        // Без панорамной кабины фрегат пересаживается на крейсер.
        Assert.True(ShipyardSystem.SetCabin(frigate, ShipyardCatalog.ArmoredCabinId).Accepted);
        ShipyardOperationResult cruiser = ShipyardSystem.SetHull(frigate, ShipyardCatalog.CruiserHullId);
        Assert.True(cruiser.Accepted);
        Assert.Equal(ShipyardCatalog.CruiserHullId, frigate.HullId);
        Assert.True(ShipyardSystem.Validate(frigate).IsValid);
    }

    [Fact]
    public void SetEngine_ToLight_AllowsShuttleToScoutTransition()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        ShipyardOperationResult engine = ShipyardSystem.SetEngine(build, ShipyardCatalog.LightEngineId);
        Assert.True(engine.Accepted);
        ShipyardOperationResult hull = ShipyardSystem.SetHull(build, ShipyardCatalog.ScoutHullId);
        Assert.True(hull.Accepted);
        Assert.Equal(ShipyardCatalog.ScoutHullId, build.HullId);
        ShipDerivedStats stats = ShipyardSystem.ComputeStats(build);
        Assert.Equal(29.0, stats.DryMass);
        Assert.Equal(4800.0, stats.TotalCost);
        Assert.Equal(18, stats.CargoCapacity);
        Assert.Equal(30.0, stats.FuelMass);
        Assert.Equal(0.026 * 1.15, stats.MaxSpeed, 12);
        Assert.Equal(2, stats.UtilitySlots);
    }

    [Fact]
    public void InstallReplaceRemoveUtility_WorksWithSlotsAndStats()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.CargoPodId).Accepted);
        Assert.Equal(1, build.UtilityCount);
        Assert.Equal(65, ShipyardSystem.ComputeStats(build).CargoCapacity);

        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.FuelTankId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.ScannerId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.TugClampId).Accepted);
        Assert.Equal(4, build.UtilityCount);
        Assert.Equal(ShipyardCatalog.CargoPodId, build.UtilityModuleIds[0]);
        Assert.Equal(ShipyardCatalog.TugClampId, build.UtilityModuleIds[3]);

        string before = ShipyardSystem.ToJson(build);
        ShipyardOperationResult fifth = ShipyardSystem.InstallUtility(build, ShipyardCatalog.ShieldEmitterId);
        Assert.False(fifth.Accepted);
        Assert.Equal(ShipyardIssueCode.UtilitySlotLimitExceeded, fifth.Code);
        Assert.Contains("Слотов", fifth.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        ShipyardOperationResult replace = ShipyardSystem.ReplaceUtility(build, 0, ShipyardCatalog.ShieldEmitterId);
        Assert.True(replace.Accepted);
        Assert.Equal(ShipyardCatalog.ShieldEmitterId, build.UtilityModuleIds[0]);
        Assert.Equal(4, build.UtilityCount);
        ShipDerivedStats afterReplace = ShipyardSystem.ComputeStats(build);
        Assert.Equal(50, afterReplace.CargoCapacity);
        Assert.Equal(95.0, afterReplace.ShieldCapacityPerArc, 12);
        Assert.True(afterReplace.HasTug);
        Assert.False(afterReplace.HasDrill);

        ShipyardOperationResult remove = ShipyardSystem.RemoveUtility(build, 3);
        Assert.True(remove.Accepted);
        Assert.Equal(3, build.UtilityCount);
        Assert.False(ShipyardSystem.ComputeStats(build).HasTug);

        ShipyardOperationResult badIndex = ShipyardSystem.RemoveUtility(build, 9);
        Assert.False(badIndex.Accepted);
        Assert.Equal(ShipyardIssueCode.InvalidUtilityIndex, badIndex.Code);
        Assert.Contains("Нет навесного модуля", badIndex.Message);

        ShipyardOperationResult badReplace = ShipyardSystem.ReplaceUtility(build, -1, ShipyardCatalog.CargoPodId);
        Assert.False(badReplace.Accepted);
        Assert.Equal(ShipyardIssueCode.InvalidUtilityIndex, badReplace.Code);

        ShipyardOperationResult wrongCategory = ShipyardSystem.InstallUtility(build, ShipyardCatalog.DefaultCabinId);
        Assert.False(wrongCategory.Accepted);
        Assert.Equal(ShipyardIssueCode.WrongModuleCategory, wrongCategory.Code);
        Assert.Contains("не является навесным", wrongCategory.Message);

        ShipyardOperationResult unknown = ShipyardSystem.InstallUtility(build, "no-such-util");
        Assert.False(unknown.Accepted);
        Assert.Equal(ShipyardIssueCode.UnknownModule, unknown.Code);
        Assert.Contains("Неизвестный", unknown.Message);

        ShipyardOperationResult missing = ShipyardSystem.InstallUtility(build, null);
        Assert.False(missing.Accepted);
        Assert.Equal(ShipyardIssueCode.MissingModule, missing.Code);
        Assert.Contains("Не выбран", missing.Message);
    }

    [Fact]
    public void UtilityKindNotAllowed_OnHull_IsRejectedWithRussianReason()
    {
        ShipBuild shuttle = ShipyardSystem.CreateDefault();
        ShipyardOperationResult weaponOnShuttle = ShipyardSystem.InstallUtility(shuttle, ShipyardCatalog.PulseLaserId);
        Assert.False(weaponOnShuttle.Accepted);
        Assert.Equal(ShipyardIssueCode.UtilityNotAllowed, weaponOnShuttle.Code);
        Assert.Contains("не разрешён", weaponOnShuttle.Message);
        Assert.Empty(shuttle.UtilityModuleIds);

        ShipBuild scout = ShipyardSystem.CreatePreset(ShipyardPresets.CourierId);
        Assert.True(ShipyardSystem.RemoveUtility(scout, 0).Accepted);
        ShipyardOperationResult drillOnScout = ShipyardSystem.InstallUtility(scout, ShipyardCatalog.DrillRigId);
        Assert.False(drillOnScout.Accepted);
        Assert.Equal(ShipyardIssueCode.UtilityNotAllowed, drillOnScout.Code);
        Assert.Contains("не разрешён", drillOnScout.Message);

        ShipyardOperationResult tugOnScout = ShipyardSystem.InstallUtility(scout, ShipyardCatalog.TugClampId);
        Assert.False(tugOnScout.Accepted);
        Assert.Equal(ShipyardIssueCode.UtilityNotAllowed, tugOnScout.Code);
    }

    [Fact]
    public void Budgets_MassAndCost_AreEnforcedSeparately()
    {
        ShipBuild scout = ShipyardSystem.CreatePreset(ShipyardPresets.CourierId);
        Assert.True(ShipyardSystem.ReplaceUtility(scout, 0, ShipyardCatalog.ShieldEmitterId).Accepted);
        ShipDerivedStats valid = ShipyardSystem.ComputeStats(scout);
        Assert.Equal(39.0, valid.DryMass);
        Assert.True(ShipyardSystem.Validate(scout).IsValid);

        string beforeMass = ShipyardSystem.ToJson(scout);
        ShipyardOperationResult overMass = ShipyardSystem.ReplaceUtility(scout, 1, ShipyardCatalog.ShieldEmitterId);
        Assert.False(overMass.Accepted);
        Assert.Equal(ShipyardIssueCode.DryMassBudgetExceeded, overMass.Code);
        Assert.Contains("Перевес", overMass.Message);
        Assert.Equal(beforeMass, ShipyardSystem.ToJson(scout));

        ShipBuild trader = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.InstallUtility(trader, ShipyardCatalog.ScannerId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(trader, ShipyardCatalog.ShieldEmitterId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(trader, ShipyardCatalog.TugClampId).Accepted);
        string beforeCost = ShipyardSystem.ToJson(trader);
        ShipyardOperationResult overCost = ShipyardSystem.InstallUtility(trader, ShipyardCatalog.DrillRigId);
        Assert.False(overCost.Accepted);
        Assert.Equal(ShipyardIssueCode.CostBudgetExceeded, overCost.Code);
        Assert.Contains("Стоимость", overCost.Message);
        Assert.Contains("бюджет", overCost.Message);
        Assert.Equal(beforeCost, ShipyardSystem.ToJson(trader));
        ShipDerivedStats stats = ShipyardSystem.ComputeStats(trader);
        Assert.Equal(3, stats.UsedUtilitySlots);
        Assert.Equal(63.0, stats.DryMass);
    }

    [Fact]
    public void Paint_ValidatesPaletteIndicesAndEmblem_Transactionally()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        string before = ShipyardSystem.ToJson(build);

        ShipyardOperationResult badPalette = ShipyardSystem.SetPaint(build, "no-palette", 0, 1, 2, ShipyardCatalog.DefaultEmblemId);
        Assert.False(badPalette.Accepted);
        Assert.Equal(ShipyardIssueCode.UnknownPalette, badPalette.Code);
        Assert.Contains("Неизвестная палитра", badPalette.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        ShipyardOperationResult badIndex = ShipyardSystem.SetPaint(build, ShipyardCatalog.RustPaletteId, 0, 99, 2, ShipyardCatalog.DefaultEmblemId);
        Assert.False(badIndex.Accepted);
        Assert.Equal(ShipyardIssueCode.PaletteIndexOutOfRange, badIndex.Code);
        Assert.Contains("вне диапазона", badIndex.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        ShipyardOperationResult badEmblem = ShipyardSystem.SetPaint(build, ShipyardCatalog.RustPaletteId, 0, 1, 2, "no-emblem");
        Assert.False(badEmblem.Accepted);
        Assert.Equal(ShipyardIssueCode.UnknownEmblem, badEmblem.Code);
        Assert.Contains("Неизвестная эмблема", badEmblem.Message);
        Assert.Equal(before, ShipyardSystem.ToJson(build));

        ShipyardOperationResult ok = ShipyardSystem.SetPaint(build, ShipyardCatalog.RustPaletteId, 0, 1, 3, ShipyardCatalog.SyndicateEmblemId);
        Assert.True(ok.Accepted);
        Assert.Equal(ShipyardCatalog.RustPaletteId, build.Paint.PaletteId);
        Assert.Equal(3, build.Paint.AccentColorIndex);
        Assert.Equal(ShipyardCatalog.SyndicateEmblemId, build.Paint.EmblemId);
        Assert.True(ShipyardSystem.Validate(build).IsValid);
    }

    [Fact]
    public void ConditionAndName_NormalizeAndValidate()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();

        ShipyardOperationResult half = ShipyardSystem.SetCondition(build, 50.0);
        Assert.True(half.Accepted);
        Assert.Equal(50.0, build.HullConditionPercent);
        ShipDerivedStats stats = ShipyardSystem.ComputeStats(build);
        Assert.Equal(1575.0, stats.RepairCost);
        Assert.Equal(1575.0, stats.RepairCostForCondition(50.0));

        Assert.True(ShipyardSystem.SetCondition(build, -20.0).Accepted);
        Assert.Equal(0.0, build.HullConditionPercent);
        Assert.Equal(3150.0, ShipyardSystem.ComputeStats(build).RepairCost);

        Assert.True(ShipyardSystem.SetCondition(build, 250.0).Accepted);
        Assert.Equal(100.0, build.HullConditionPercent);
        Assert.Equal(0.0, ShipyardSystem.ComputeStats(build).RepairCost);

        ShipyardOperationResult nan = ShipyardSystem.SetCondition(build, double.NaN);
        Assert.False(nan.Accepted);
        Assert.Equal(ShipyardIssueCode.InvalidArgument, nan.Code);
        Assert.Contains("конечным числом", nan.Message);

        ShipyardOperationResult rename = ShipyardSystem.Rename(build, "  Пыльный змей  ");
        Assert.True(rename.Accepted);
        Assert.Equal("Пыльный змей", build.Name);

        ShipyardOperationResult emptyName = ShipyardSystem.Rename(build, "   ");
        Assert.False(emptyName.Accepted);
        Assert.Equal(ShipyardIssueCode.InvalidArgument, emptyName.Code);
        Assert.Contains("не может быть пустым", emptyName.Message);

        ShipyardOperationResult longName = ShipyardSystem.Rename(build, new string('Я', 40));
        Assert.False(longName.Accepted);
        Assert.Contains("длиннее", longName.Message);
        Assert.Equal("Пыльный змей", build.Name);
    }

    [Fact]
    public void InvalidBuilds_ProduceErrors_WithRussianReasons()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        build.HullId = "no-such-hull";
        ShipyardValidationResult hull = ShipyardSystem.Validate(build);
        Assert.False(hull.IsValid);
        Assert.Equal(ShipyardIssueCode.UnknownModule, hull.Errors[0].Code);
        Assert.Contains("Неизвестный", hull.Errors[0].Message);
        Assert.Null(ShipyardSystem.Evaluate(build).Stats);
        Assert.Throws<InvalidOperationException>(() => ShipyardSystem.ComputeStats(build));

        ShipBuild missing = new();
        ShipyardValidationResult missingResult = ShipyardSystem.Validate(missing);
        Assert.False(missingResult.IsValid);
        Assert.Equal(ShipyardIssueCode.MissingModule, missingResult.Errors[0].Code);
        Assert.Contains("Не выбран корпус", missingResult.Errors[0].Message);

        ShipBuild wrong = ShipyardSystem.CreateDefault();
        wrong.HullId = ShipyardCatalog.DefaultCabinId;
        ShipyardValidationResult wrongResult = ShipyardSystem.Validate(wrong);
        Assert.False(wrongResult.IsValid);
        Assert.Equal(ShipyardIssueCode.WrongModuleCategory, wrongResult.Errors[0].Code);
        Assert.Contains("не является корпусом", wrongResult.Errors[0].Message);

        ShipBuild badPaint = ShipyardSystem.CreateDefault();
        badPaint.Paint = new PaintScheme
        {
            PaletteId = "nope",
            PrimaryColorIndex = 0,
            SecondaryColorIndex = 1,
            AccentColorIndex = 2,
            EmblemId = "nope",
        };
        ShipyardValidationResult paintResult = ShipyardSystem.Validate(badPaint);
        Assert.False(paintResult.IsValid);
        Assert.Contains(paintResult.Errors, e => e.Code == ShipyardIssueCode.UnknownPalette);
        Assert.Contains(paintResult.Errors, e => e.Code == ShipyardIssueCode.UnknownEmblem);

        ShipBuild badCondition = ShipyardSystem.CreateDefault();
        badCondition.HullConditionPercent = 150.0;
        ShipyardValidationResult conditionResult = ShipyardSystem.Validate(badCondition);
        Assert.False(conditionResult.IsValid);
        Assert.Equal(ShipyardIssueCode.InvalidCondition, conditionResult.Errors[0].Code);
        Assert.Contains("0..100", conditionResult.Errors[0].Message);

    }
}
