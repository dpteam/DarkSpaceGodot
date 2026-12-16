using System;
using System.Collections.Generic;
using DarkSpace.Core.Alchemy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога правил и детерминированного движка алхимических опытов.</summary>
public sealed class AlchemyRuleTests
{
    [Fact]
    public void Rules_CatalogHasTwentyUniqueRules()
    {
        Assert.Equal(20, AlchemyRuleCatalog.All.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlchemyRule rule in AlchemyRuleCatalog.All)
        {
            Assert.True(ids.Add(rule.Id), $"Дублирующийся id правила: {rule.Id}.");
            Assert.False(string.IsNullOrWhiteSpace(rule.DisplayName));
        }
    }

    [Fact]
    public void Rules_EachUnorderedPairIsUsedAtMostOnce()
    {
        var pairs = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlchemyRule rule in AlchemyRuleCatalog.All)
        {
            int a = Math.Min((int)rule.First, (int)rule.Second);
            int b = Math.Max((int)rule.First, (int)rule.Second);
            Assert.True(pairs.Add($"{a}-{b}"), $"Дублирующаяся пара правила: {rule.Id}.");
            Assert.Same(rule, AlchemyRuleCatalog.FindForPair(rule.First, rule.Second));
            Assert.Same(rule, AlchemyRuleCatalog.FindForPair(rule.Second, rule.First));
        }
    }

    [Fact]
    public void Rules_FieldsAreValid()
    {
        foreach (AlchemyRule rule in AlchemyRuleCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(rule.Id));
            Assert.False(string.IsNullOrWhiteSpace(rule.DisplayName));
            Assert.NotNull(ElementCatalog.Find(rule.First));
            Assert.NotNull(ElementCatalog.Find(rule.Second));
            Assert.NotNull(ElementCatalog.Find(rule.Output));
            Assert.True(rule.MinTemperatureK >= AlchemyLimits.MinTemperatureK);
            if (rule.HasFiniteTemperatureRange)
            {
                Assert.True(rule.MaxTemperatureK > rule.MinTemperatureK);
                Assert.True(rule.MaxTemperatureK <= AlchemyLimits.MaxTemperatureK);
            }

            Assert.InRange(rule.MinPressureKPa, 0.0, AlchemyLimits.MaxPressureKPa);
            Assert.InRange(rule.BaseSuccessChance01, 0.0, 1.0);
            Assert.InRange(rule.Risk01, 0.0, 1.0);
            Assert.InRange(rule.ExplosionRisk01, 0.0, 1.0);
            Assert.InRange(rule.MinEnergy01, 0.0, 1.0);
            Assert.InRange(rule.MinPurity01, 0.0, 1.0);
            Assert.InRange(rule.QualityBonus, -0.2, 0.3);
            Assert.InRange(rule.RarityShift, -1, 2);
            Assert.True(rule.ExplosionRisk01 <= rule.Risk01);
            if (rule.Risk01 > 0.0)
            {
                Assert.NotEmpty(rule.SideEffectIds);
            }

            if (rule.CatalystId is not null)
            {
                Assert.False(string.IsNullOrWhiteSpace(rule.CatalystId));
                Assert.Equal(rule.CatalystId.Trim(), rule.CatalystId);
            }
        }
    }

    [Fact]
    public void Rules_AllSixSchoolsAreRepresented()
    {
        foreach (AlchemySchool school in Enum.GetValues<AlchemySchool>())
        {
            Assert.NotEmpty(AlchemyRuleCatalog.BySchool(school));
        }

        int total = 0;
        foreach (AlchemySchool school in Enum.GetValues<AlchemySchool>())
        {
            total += AlchemyRuleCatalog.BySchool(school).Count;
        }

        Assert.Equal(AlchemyRuleCatalog.All.Count, total);
    }

    [Fact]
    public void Rules_FindByIdAndSchool_HandleMissingAndNull()
    {
        AlchemyRule? rule = AlchemyRuleCatalog.FindById("earth-water-sprout");
        Assert.NotNull(rule);
        Assert.Equal(AlchemyElement.Wood, rule!.Output);
        Assert.Equal(AlchemySchool.Synthesis, rule.School);
        Assert.Null(AlchemyRuleCatalog.FindById("nope"));
        Assert.Null(AlchemyRuleCatalog.FindById(null));
        Assert.Null(AlchemyRuleCatalog.FindById(""));
        Assert.Null(AlchemyRuleCatalog.FindForPair(AlchemyElement.Wood, AlchemyElement.Ice));
        Assert.Null(AlchemyRuleCatalog.FindForPair((AlchemyElement)99, AlchemyElement.Fire));
    }

    [Fact]
    public void Engine_OptimalEnvironment_PassesConditionsForEveryRule()
    {
        foreach (AlchemyRule rule in AlchemyRuleCatalog.All)
        {
            AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule);
            Assert.Equal(AlchemyErrorCode.None, AlchemyEngine.CheckConditions(rule, environment));
        }
    }

    [Theory]
    [InlineData("air-fire-spark")]
    [InlineData("fire-void-glimpse")]
    [InlineData("time-metal-fossil")]
    [InlineData("fire-fire-star")]
    public void Engine_LowTemperature_IsRejected(string ruleId)
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById(ruleId)!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule) with
        {
            TemperatureK = rule.MinTemperatureK - 50.0,
        };
        AlchemyResult result = AlchemyEngine.Evaluate(rule, environment, 12345);
        Assert.False(result.IsSuccess);
        Assert.Equal(AlchemyErrorCode.TemperatureOutOfRange, result.ErrorCode);
        Assert.Equal(AlchemyOutcome.Failure, result.Outcome);
        Assert.Null(result.OutputElement);
        Assert.Equal(0, result.OutputQuantity);
        Assert.Empty(result.Consumed);
    }

    [Fact]
    public void Engine_TooHighTemperature_IsRejected()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("earth-water-sprout")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule) with
        {
            TemperatureK = rule.MaxTemperatureK + 50.0,
        };
        Assert.Equal(
            AlchemyErrorCode.TemperatureOutOfRange,
            AlchemyEngine.CheckConditions(rule, environment));
    }

    [Fact]
    public void Engine_LowPressure_WrongCatalyst_EnergyAndPurity_AreRejectedInOrder()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("air-fire-spark")!;
        AlchemyEnvironment good = AlchemyTestKit.OptimalEnvironment(rule);

        Assert.Equal(
            AlchemyErrorCode.PressureTooLow,
            AlchemyEngine.CheckConditions(rule, good with { PressureKPa = rule.MinPressureKPa - 10.0 }));
        Assert.Equal(
            AlchemyErrorCode.CatalystMismatch,
            AlchemyEngine.CheckConditions(rule, good with { CatalystId = null }));
        Assert.Equal(
            AlchemyErrorCode.CatalystMismatch,
            AlchemyEngine.CheckConditions(rule, good with { CatalystId = "wrong-focus" }));
        Assert.Equal(
            AlchemyErrorCode.NotEnoughEnergy,
            AlchemyEngine.CheckConditions(rule, good with { Energy01 = rule.MinEnergy01 - 0.05 }));
        Assert.Equal(
            AlchemyErrorCode.InsufficientPurity,
            AlchemyEngine.CheckConditions(rule, good with { Purity01 = rule.MinPurity01 - 0.05 }));
        Assert.Equal(AlchemyErrorCode.None, AlchemyEngine.CheckConditions(rule, good));
    }

    [Fact]
    public void Engine_ConditionOrderIsTemperatureFirst()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("air-fire-spark")!;
        var environment = new AlchemyEnvironment
        {
            TemperatureK = 10.0,
            PressureKPa = 1.0,
            Energy01 = 0.0,
            Purity01 = 0.0,
            CatalystId = null,
        };
        Assert.Equal(
            AlchemyErrorCode.TemperatureOutOfRange,
            AlchemyEngine.CheckConditions(rule, environment));
    }

    [Fact]
    public void Engine_SameSeedAlwaysGivesSameResult()
    {
        foreach (AlchemyRule rule in AlchemyRuleCatalog.All)
        {
            AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule);
            for (ulong seed = 0; seed < 16; seed++)
            {
                AlchemyResult first = AlchemyEngine.Evaluate(rule, environment, seed);
                AlchemyResult second = AlchemyEngine.Evaluate(rule, environment, seed);
                Assert.Equal(AlchemyTestKit.FormatResult(first), AlchemyTestKit.FormatResult(second));
            }
        }
    }

    [Fact]
    public void Engine_DifferentSeedsProduceVariedOutcomes()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("air-fire-spark")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule);
        var outcomes = new HashSet<AlchemyOutcome>();
        var rolls = new HashSet<int>();
        int successes = 0;
        for (ulong seed = 0; seed < 200; seed++)
        {
            AlchemyResult result = AlchemyEngine.Evaluate(rule, environment, seed);
            outcomes.Add(result.Outcome);
            rolls.Add(result.RollBasisPoints);
            if (result.IsSuccess)
            {
                successes++;
            }
        }

        Assert.True(outcomes.Count > 1, "Опыты должны давать разные исходы.");
        Assert.True(rolls.Count > 50, "Броски должны различаться.");
        Assert.True(successes > 100, "Оптимальное окружение должно чаще удаваться.");
    }

    [Fact]
    public void Engine_SuccessResultsCarryElementQualityAndQuantity()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("earth-water-sprout")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule);
        int successes = 0;
        for (ulong seed = 0; seed < 60; seed++)
        {
            AlchemyResult result = AlchemyEngine.Evaluate(rule, environment, seed);
            if (!result.IsSuccess)
            {
                continue;
            }

            successes++;
            Assert.Equal(AlchemyElement.Wood, result.OutputElement);
            Assert.Equal(AlchemyErrorCode.None, result.ErrorCode);
            Assert.InRange(result.OutputQuality01, 0.0, 1.0);
            Assert.Equal(1, result.OutputQuantity);
            Assert.Equal(0.0, result.ExplosionPressureKPa);
            if (result.Outcome == AlchemyOutcome.PartialSuccess)
            {
                Assert.NotEmpty(result.SideEffectIds);
            }
        }

        Assert.True(successes > 40, "Правило с шансом 0.85 должно чаще удаваться.");
    }

    [Fact]
    public void Engine_VolatileRuleCanExplodeWithPressureAndBlast()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("fire-fire-star")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule);
        int explosions = 0;
        for (ulong seed = 0; seed < 500; seed++)
        {
            AlchemyResult result = AlchemyEngine.Evaluate(rule, environment, seed);
            if (result.Outcome != AlchemyOutcome.Explosion)
            {
                continue;
            }

            explosions++;
            Assert.Equal(AlchemyErrorCode.Exploded, result.ErrorCode);
            Assert.False(result.IsSuccess);
            Assert.Equal(0, result.OutputQuantity);
            Assert.InRange(
                result.ExplosionPressureKPa,
                AlchemyLimits.ExplosionPressureBaseKPa,
                AlchemyLimits.MaxExplosionPressureKPa);
            Assert.Contains("blast", result.SideEffectIds);
        }

        Assert.True(explosions > 10, $"Ожидались взрывы правила с риском 0.12, получено {explosions}.");
    }

    [Fact]
    public void Engine_SafeRuleNeverExplodes()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("air-water-frost")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule);
        for (ulong seed = 0; seed < 300; seed++)
        {
            AlchemyResult result = AlchemyEngine.Evaluate(rule, environment, seed);
            Assert.NotEqual(AlchemyOutcome.Explosion, result.Outcome);
            Assert.Equal(0.0, result.ExplosionPressureKPa);
        }
    }

    [Fact]
    public void Engine_RiskyRuleProducesSideEffects()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("fire-fire-star")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(rule);
        int sideEffects = 0;
        for (ulong seed = 0; seed < 300; seed++)
        {
            AlchemyResult result = AlchemyEngine.Evaluate(rule, environment, seed);
            if (result.Outcome is AlchemyOutcome.PartialSuccess or AlchemyOutcome.SideEffect)
            {
                sideEffects++;
                Assert.NotEmpty(result.SideEffectIds);
            }
        }

        Assert.True(sideEffects > 10, $"Ожидались побочные эффекты правила с риском 0.30, получено {sideEffects}.");
    }

    [Fact]
    public void Engine_QualityDependsOnPurityAndEnergy()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("earth-fire-forge")!;
        AlchemyEnvironment rich = AlchemyTestKit.OptimalEnvironment(rule);
        AlchemyEnvironment poor = rich with { Energy01 = rule.MinEnergy01, Purity01 = rule.MinPurity01 };
        double richQuality = 0.0;
        double poorQuality = 0.0;
        int richCount = 0;
        int poorCount = 0;
        for (ulong seed = 0; seed < 120; seed++)
        {
            AlchemyResult richResult = AlchemyEngine.Evaluate(rule, rich, seed);
            if (richResult.IsSuccess)
            {
                richQuality += richResult.OutputQuality01;
                richCount++;
            }

            AlchemyResult poorResult = AlchemyEngine.Evaluate(rule, poor, seed);
            if (poorResult.IsSuccess)
            {
                poorQuality += poorResult.OutputQuality01;
                poorCount++;
            }
        }

        Assert.True(richCount > 0 && poorCount > 0);
        Assert.True(richQuality / richCount > poorQuality / poorCount, "Чистота и энергия должны повышать качество.");
    }

    [Fact]
    public void Engine_EnvironmentClampsNaNInfinityAndNormalizesCatalyst()
    {
        var environment = new AlchemyEnvironment
        {
            TemperatureK = double.NaN,
            PressureKPa = double.PositiveInfinity,
            Energy01 = 5.0,
            Purity01 = -3.0,
            CatalystId = "  prism-array  ",
        };
        AlchemyEnvironment clamped = environment.Clamped();
        Assert.Equal(AlchemyLimits.StandardTemperatureK, clamped.TemperatureK);
        Assert.Equal(AlchemyLimits.MaxPressureKPa, clamped.PressureKPa);
        Assert.Equal(1.0, clamped.Energy01);
        Assert.Equal(0.0, clamped.Purity01);
        Assert.Equal("prism-array", clamped.CatalystId);
        Assert.True(clamped.MatchesCatalyst("PRISM-ARRAY"));
        Assert.True(clamped.MatchesCatalyst(null));
        Assert.False(clamped.MatchesCatalyst("void-lens"));

        var negative = new AlchemyEnvironment { TemperatureK = -500.0, PressureKPa = -5.0 };
        AlchemyEnvironment negativeClamped = negative.Clamped();
        Assert.Equal(AlchemyLimits.MinTemperatureK, negativeClamped.TemperatureK);
        Assert.Equal(AlchemyLimits.MinPressureKPa, negativeClamped.PressureKPa);
    }

    [Fact]
    public void Engine_InvalidRuleData_ThrowsTypedError()
    {
        AlchemyRule blank = new() { Id = "", MinTemperatureK = 10.0, BaseSuccessChance01 = 0.5 };
        AlchemyException ex = Assert.Throws<AlchemyException>(() =>
            AlchemyEngine.Evaluate(blank, AlchemyEnvironment.Neutral, 0));
        Assert.Equal(AlchemyErrorCode.InvalidInput, ex.Code);

        AlchemyRule badChance = new()
        {
            Id = "bad",
            MinTemperatureK = 10.0,
            BaseSuccessChance01 = 1.5,
        };
        AlchemyException exChance = Assert.Throws<AlchemyException>(() =>
            AlchemyEngine.Evaluate(badChance, AlchemyEnvironment.Neutral, 0));
        Assert.Equal(AlchemyErrorCode.InvalidInput, exChance.Code);
    }

    [Fact]
    public void Engine_NullArgumentsThrowArgumentNull()
    {
        AlchemyRule rule = AlchemyRuleCatalog.All[0];
        Assert.Throws<ArgumentNullException>(() => AlchemyEngine.Evaluate(null!, AlchemyEnvironment.Neutral, 0));
        Assert.Throws<ArgumentNullException>(() => AlchemyEngine.Evaluate(rule, null!, 0));
        Assert.Throws<ArgumentNullException>(() => AlchemyEngine.CheckConditions(null!, AlchemyEnvironment.Neutral));
        Assert.Throws<ArgumentNullException>(() => AlchemyEngine.CheckConditions(rule, null!));
    }
}