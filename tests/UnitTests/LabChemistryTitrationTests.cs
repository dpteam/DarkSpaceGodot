using System;
using DarkSpace.Core.Labs;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты лаборатории «Химия: титрование»: равновесный pH, детерминизм, победа/частичный/провал, перелив.</summary>
public sealed class LabChemistryTitrationTests
{
    private static ChemistryTitrationLab Create(ulong seed, int difficulty = 1, double timeLimit = 30.0, int variant = 0)
    {
        var config = new LabSessionConfig
        {
            Kind = LabKind.ChemistryTitration,
            Seed = seed,
            Difficulty = difficulty,
            TimeLimitSeconds = timeLimit,
            Variant = variant,
        };
        return Assert.IsType<ChemistryTitrationLab>(LabSessionFactory.Create(config));
    }

    private static void AddDrops(ChemistryTitrationLab lab, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Assert.True(lab.ApplyAction(LabAction.Secondary));
        }
    }

    private static int DropsFor(ChemistryTitrationLab lab, double volumeMl)
        => (int)Math.Round(volumeMl / ChemistryTitrationLab.DropVolumeMl, MidpointRounding.AwayFromZero);

    [Fact]
    public void StrongAcidPh_MatchesDefinition()
    {
        Assert.Equal(1.0, TitrationChemistry.StrongAcidPh(0.1), 10);
        Assert.Equal(2.0, TitrationChemistry.StrongAcidPh(0.01), 10);
        double ph = TitrationChemistry.ComputePh(
            0.1,
            ChemistryTitrationLab.AnalyteVolumeMl,
            TitrationChemistry.StrongAcidKa,
            ChemistryTitrationLab.TitrantConcentrationM,
            0.0);
        Assert.Equal(1.0, ph, 3);
    }

    [Fact]
    public void StrongAcidTitration_EquivalenceIsNeutralAndJumpIsSharp()
    {
        const double ca = 0.1;
        const double va = 25.0;
        const double cb = 0.1;
        double veq = TitrationChemistry.EquivalenceVolumeMl(ca, va, cb);
        Assert.Equal(25.0, veq, 10);

        double atEq = TitrationChemistry.ComputePh(ca, va, TitrationChemistry.StrongAcidKa, cb, veq);
        Assert.Equal(7.0, atEq, 4);

        double before = TitrationChemistry.ComputePh(ca, va, TitrationChemistry.StrongAcidKa, cb, veq - 0.1);
        double after = TitrationChemistry.ComputePh(ca, va, TitrationChemistry.StrongAcidKa, cb, veq + 0.1);
        Assert.True(before < 4.5, $"pH до эквивалентности слишком велик: {before}");
        Assert.True(after > 9.5, $"pH после эквивалентности слишком мал: {after}");
        Assert.True(after - before > 5.0);
    }

    [Fact]
    public void WeakAcid_HalfEquivalenceIsPKa_AndEquivalenceIsBasic()
    {
        const double ca = 0.1;
        const double va = 25.0;
        const double cb = 0.1;
        const double ka = 1.8e-5;
        double pKa = -Math.Log10(ka);
        double veq = TitrationChemistry.EquivalenceVolumeMl(ca, va, cb);

        double halfPh = TitrationChemistry.ComputePh(ca, va, ka, cb, veq * 0.5);
        Assert.InRange(halfPh, pKa - 0.05, pKa + 0.05);

        double eqPh = TitrationChemistry.ComputePh(ca, va, ka, cb, veq);
        Assert.True(eqPh > 7.5, $"pH в точке эквивалентности слабой кислоты должен быть > 7.5, получено {eqPh}");
    }

    [Fact]
    public void ComputePh_IsMonotonicInAddedBase()
    {
        double previous = -1.0;
        for (int i = 0; i <= 80; i++)
        {
            double volume = i * 0.5;
            double strong = TitrationChemistry.ComputePh(0.1, 25.0, TitrationChemistry.StrongAcidKa, 0.1, volume);
            double weak = TitrationChemistry.ComputePh(0.1, 25.0, 1.8e-5, 0.1, volume);
            Assert.True(strong >= previous - 1e-9, $"Немонотонный pH сильной кислоты при V={volume}");
            if (i > 0)
            {
                double weakPrev = TitrationChemistry.ComputePh(0.1, 25.0, 1.8e-5, 0.1, (i - 1) * 0.5);
                Assert.True(weak >= weakPrev - 1e-9, $"Немонотонный pH слабой кислоты при V={volume}");
            }

            previous = strong;
        }
    }

    [Fact]
    public void ComputePh_EdgeCasesAreSafe()
    {
        Assert.Equal(7.0, TitrationChemistry.ComputePh(0.0, 0.0, 0.0, 0.0, 0.0), 10);
        Assert.Equal(2.8752, TitrationChemistry.ComputePh(0.1, 25.0, 1.8e-5, 0.1, 0.0), 3);
        Assert.Equal(7.0, TitrationChemistry.ComputePh(double.NaN, 0.0, 0.0, 0.0, 0.0), 10);
        Assert.Equal(0.0, TitrationChemistry.EquivalenceVolumeMl(0.1, 25.0, 0.0), 10);
        Assert.Equal(0.0, TitrationChemistry.EquivalenceVolumeMl(0.0, 25.0, 0.1), 10);
        double basic = TitrationChemistry.ComputePh(0.0, 0.0, 0.0, 0.1, 25.0);
        Assert.InRange(basic, 12.5, 13.5);
    }

    [Fact]
    public void Setup_IsDeterministicAndValid()
    {
        ChemistryTitrationLab a = Create(55UL, difficulty: 2);
        ChemistryTitrationLab b = Create(55UL, difficulty: 2);
        Assert.Equal(a.Analyte.Id, b.Analyte.Id);
        Assert.Equal(a.AcidConcentrationM, b.AcidConcentrationM);
        Assert.Equal(a.EquivalenceVolumeMl, b.EquivalenceVolumeMl);
        Assert.InRange(a.AcidConcentrationM, 0.06, 0.20);
        Assert.InRange(a.EquivalenceVolumeMl, 15.0, 50.0);
        Assert.Equal(a.EquivalenceVolumeMl, a.AcidConcentrationM * ChemistryTitrationLab.AnalyteVolumeMl / ChemistryTitrationLab.TitrantConcentrationM, 3);
        Assert.Equal(0.02, a.ToleranceRelative, 10);
        Assert.InRange(a.InitialPh, 0.5, 7.0);
        Assert.Equal("бесцветный", a.IndicatorTitle);
        Assert.Equal(0.0, a.AddedVolumeMl, 10);

        bool anyDifferent = false;
        for (ulong seed = 1; seed <= 10 && !anyDifferent; seed++)
        {
            ChemistryTitrationLab other = Create(seed, difficulty: 2);
            anyDifferent = other.Analyte.Id != a.Analyte.Id || other.AcidConcentrationM != a.AcidConcentrationM;
        }

        Assert.True(anyDifferent);
        Assert.Equal(6, TitrationAnalyteCatalog.All.Count);
    }

    [Fact]
    public void Valve_FlowRateLevelsAndClamps()
    {
        ChemistryTitrationLab lab = Create(3UL, difficulty: 1);
        Assert.Equal(0, lab.ValveLevel);
        Assert.Equal(0.0, lab.ValveRateMlPerSecond, 10);
        Assert.False(lab.ApplyAction(LabAction.Down));

        Assert.True(lab.ApplyAction(LabAction.Up));
        Assert.True(lab.ApplyAction(LabAction.Up));
        Assert.Equal(2, lab.ValveLevel);
        Assert.Equal(0.5, lab.ValveRateMlPerSecond, 10);
        for (int i = 0; i < 30; i++)
        {
            lab.StepFrame();
        }

        Assert.Equal(0.5, lab.AddedVolumeMl, 9);

        Assert.True(lab.ApplyAction(LabAction.Up));
        Assert.True(lab.ApplyAction(LabAction.Up));
        Assert.Equal(lab.MaxValveLevel, lab.ValveLevel);
        Assert.Equal(4.0, lab.ValveRateMlPerSecond, 10);
        Assert.False(lab.ApplyAction(LabAction.Up));

        Assert.True(lab.ApplyAction(LabAction.Secondary));
        Assert.Equal(0.55, lab.AddedVolumeMl, 9);
        Assert.Equal(1, lab.DropCount);
        Assert.False(lab.ApplyAction(new LabAction((LabActionKind)500)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void DropsToEquivalence_ThenStop_IsSuccess(int difficulty)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            ChemistryTitrationLab lab = Create(seed, difficulty);
            AddDrops(lab, DropsFor(lab, lab.EquivalenceVolumeMl));
            Assert.True(Math.Abs(lab.AddedVolumeMl - lab.EquivalenceVolumeMl) / lab.EquivalenceVolumeMl <= lab.ToleranceRelative);
            double ph = lab.CurrentPh;
            Assert.True(lab.ApplyAction(LabAction.Primary));
            Assert.True(lab.IsFinished);
            Assert.Equal(LabOutcome.Success, lab.Outcome);
            Assert.InRange(lab.Score, 600, LabConstants.MaxScore);
            Assert.True(lab.Score >= 900, $"Ожидался счёт ≥ 900, получено {lab.Score} (pH {ph:F2}).");
            if (lab.Analyte.IsStrong)
            {
                Assert.InRange(ph, 6.5, 7.5);
            }
            else
            {
                Assert.True(ph > 7.5);
            }

            Assert.Single(lab.Discoveries);
            Assert.Equal("chem_" + lab.Analyte.Id, lab.Discoveries[0]);
            Assert.Contains(lab.Discoveries[0], new[] { "chem_hcl", "chem_hno3", "chem_acetic", "chem_formic", "chem_lactic", "chem_benzoic" });
        }
    }

    [Fact]
    public void ValveTitration_SucceedsWithinTolerance()
    {
        ChemistryTitrationLab lab = Create(8UL, difficulty: 1);
        for (int i = 0; i < 4; i++)
        {
            Assert.True(lab.ApplyAction(LabAction.Up)); // 4 мл/с
        }

        double target = lab.EquivalenceVolumeMl * 0.98;
        int guard = 0;
        while (lab.AddedVolumeMl < target && !lab.IsFinished && guard++ < lab.MaxFrames)
        {
            lab.StepFrame();
        }

        Assert.False(lab.IsFinished);
        for (int i = 0; i < 4; i++)
        {
            Assert.True(lab.ApplyAction(LabAction.Down));
        }

        Assert.Equal(0, lab.ValveLevel);
        int drops = DropsFor(lab, lab.EquivalenceVolumeMl - lab.AddedVolumeMl);
        AddDrops(lab, drops);
        Assert.True(Math.Abs(lab.AddedVolumeMl - lab.EquivalenceVolumeMl) / lab.EquivalenceVolumeMl <= lab.ToleranceRelative);
        Assert.True(lab.ApplyAction(LabAction.Primary));
        Assert.Equal(LabOutcome.Success, lab.Outcome);
    }

    [Fact]
    public void StopFarFromEquivalence_IsPartialAndFail()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            ChemistryTitrationLab partial = Create(seed, difficulty: 1);
            double partialTarget = partial.EquivalenceVolumeMl * (1.0 + (1.8 * partial.ToleranceRelative));
            AddDrops(partial, DropsFor(partial, partialTarget));
            partial.ApplyAction(LabAction.Primary);
            Assert.Equal(LabOutcome.Partial, partial.Outcome);
            Assert.InRange(partial.Score, 250, 500);
            Assert.Empty(partial.Discoveries);

            ChemistryTitrationLab fail = Create(seed, difficulty: 1);
            double failTarget = fail.EquivalenceVolumeMl * (1.0 + (4.0 * fail.ToleranceRelative));
            AddDrops(fail, DropsFor(fail, failTarget));
            fail.ApplyAction(LabAction.Primary);
            Assert.Equal(LabOutcome.Fail, fail.Outcome);
            Assert.InRange(fail.Score, 0, 100);
        }

        ChemistryTitrationLab empty = Create(31UL, difficulty: 1);
        Assert.True(empty.ApplyAction(LabAction.Primary));
        Assert.Equal(LabOutcome.Fail, empty.Outcome);
        Assert.Equal(0, empty.Score);
    }

    [Fact]
    public void BuretteOverflow_IsFailWithZeroScore()
    {
        ChemistryTitrationLab lab = Create(5UL, difficulty: 1);
        for (int i = 0; i < 4; i++)
        {
            lab.ApplyAction(LabAction.Up);
        }

        for (int i = 0; i < 1000 && !lab.IsFinished; i++)
        {
            lab.StepFrame();
        }

        Assert.True(lab.IsFinished);
        Assert.Equal(LabOutcome.Fail, lab.Outcome);
        Assert.Equal(0, lab.Score);
        Assert.Contains("переполнена", lab.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ChemistryTitrationLab.BuretteCapacityMl, lab.AddedVolumeMl, 9);
    }

    [Fact]
    public void Timeout_RespectsOutcomeRules()
    {
        ChemistryTitrationLab good = Create(14UL, difficulty: 2, timeLimit: 5.0);
        AddDrops(good, DropsFor(good, good.EquivalenceVolumeMl));
        for (int i = 0; i < good.MaxFrames; i++)
        {
            good.StepFrame();
        }

        Assert.True(good.IsFinished);
        Assert.Equal(LabOutcome.Partial, good.Outcome);
        Assert.InRange(good.Score, 300, 500);
        Assert.Empty(good.Discoveries);

        ChemistryTitrationLab idle = Create(14UL, difficulty: 2, timeLimit: 5.0);
        for (int i = 0; i < idle.MaxFrames; i++)
        {
            idle.StepFrame();
        }

        Assert.True(idle.IsFinished);
        Assert.Equal(LabOutcome.Fail, idle.Outcome);
        Assert.Equal(0, idle.Score);
        int frame = idle.Frame;
        idle.StepFrame();
        Assert.Equal(frame, idle.Frame);
    }

    [Fact]
    public void Indicator_TurnsPinkToMagentaWithExcessBase()
    {
        ChemistryTitrationLab lab = Create(29UL, difficulty: 1);
        Assert.Equal("бесцветный", lab.IndicatorTitle);
        double target = Math.Min(ChemistryTitrationLab.BuretteCapacityMl, lab.EquivalenceVolumeMl + 2.0);
        AddDrops(lab, DropsFor(lab, target));
        Assert.False(lab.IsFinished);
        Assert.True(lab.CurrentPh > 10.0, $"Ожидался щелочной избыток, pH={lab.CurrentPh}");
        Assert.Equal("малиновый", lab.IndicatorTitle);
        Assert.Contains("мл", lab.StatusText);
    }

    [Fact]
    public void Determinism_ValveAndDropsGiveIdenticalProgression()
    {
        ChemistryTitrationLab a = Create(41UL, difficulty: 3);
        ChemistryTitrationLab b = Create(41UL, difficulty: 3);
        a.ApplyAction(LabAction.Up);
        b.ApplyAction(LabAction.Up);
        for (int frame = 0; frame < 40; frame++)
        {
            if (frame % 10 == 0)
            {
                a.ApplyAction(LabAction.Secondary);
                b.ApplyAction(LabAction.Secondary);
            }

            a.StepFrame();
            b.StepFrame();
            Assert.Equal(a.AddedVolumeMl, b.AddedVolumeMl, 12);
            Assert.Equal(a.CurrentPh, b.CurrentPh, 12);
            Assert.Equal(a.StatusText, b.StatusText);
        }

        a.ApplyAction(LabAction.Primary);
        b.ApplyAction(LabAction.Primary);
        Assert.Equal(a.Outcome, b.Outcome);
        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.Summary, b.Summary);
    }
}
