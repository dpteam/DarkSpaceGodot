using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Chemistry;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class ChemistryReactionTests
{
    private static ChemicalState SingleCell(double temperatureK = 298.15, double volumeLiters = 1000.0)
        => ChemicalState.Create(1, 1, temperatureK, volumeLiters);

    [Fact]
    public void SubstanceCatalog_ContainsElementsIsotopesAndCompounds()
    {
        Assert.True(SubstanceCatalog.Count > 300);
        Assert.True(SubstanceCatalog.TryGet("H2O", out Substance? water));
        Assert.Equal(SubstanceKind.Compound, water!.Kind);
        Assert.Equal(18.015, water.MolarMassGPerMol, 3);
        Assert.Equal(MaterialPhase.Liquid, water.PhaseAtStp);
        Assert.Equal(MaterialPhase.Solid, water.PhaseAt(250.0));
        Assert.Equal(MaterialPhase.Liquid, water.PhaseAt(300.0));
        Assert.Equal(MaterialPhase.Gas, water.PhaseAt(400.0));
        Assert.True(water.IsSubliming == false);

        Substance co2 = SubstanceCatalog.Get("CO2");
        Assert.True(co2.IsSubliming);
        Assert.Equal(MaterialPhase.Solid, co2.PhaseAt(150.0));
        Assert.Equal(MaterialPhase.Gas, co2.PhaseAt(250.0));

        Substance fe = SubstanceCatalog.Get("Fe");
        Assert.Equal(SubstanceKind.Element, fe.Kind);
        Assert.Equal(26, fe.AtomicNumber);

        Substance u235 = SubstanceCatalog.Get("U-235");
        Assert.Equal(SubstanceKind.Isotope, u235.Kind);
        Assert.Equal(235, u235.MassNumber);
        Assert.True(u235.IsRadioactive);

        Substance hydrogenGas = SubstanceCatalog.Get("H2");
        Assert.Equal(SubstanceKind.Element, hydrogenGas.Kind);
        Assert.Equal(MaterialPhase.Gas, hydrogenGas.PhaseAtStp);
        Assert.Equal(0.0, water.MassKg(-1.0));
        Assert.Equal(0.0, water.MassKg(double.NaN));

        Assert.False(SubstanceCatalog.TryGet("NoSuchSubstance", out _));
        Assert.False(SubstanceCatalog.Contains(null));
        Assert.Throws<KeyNotFoundException>(() => SubstanceCatalog.Get("NoSuchSubstance"));
    }

    [Fact]
    public void AddRemoveSubstance_RespectsLimitsMergingAndBounds()
    {
        ChemicalState state = SingleCell();
        Assert.True(ChemicalSimulation.AddSubstance(state, 0, 0, "H2O", 1.0));
        Assert.True(ChemicalSimulation.AddSubstance(state, 0, 0, "H2O", 0.5));
        Assert.Equal(1, state.CellAt(0, 0).Contents.Count(c => c.SubstanceId == "H2O"));
        Assert.Equal(1.5, state.TotalAmountMol("H2O"), 6);

        Assert.False(ChemicalSimulation.AddSubstance(state, 1, 0, "H2O", 1.0));
        Assert.False(ChemicalSimulation.AddSubstance(state, 0, 0, "Unknown", 1.0));
        Assert.False(ChemicalSimulation.AddSubstance(state, 0, 0, "H2O", 0.0));
        Assert.False(ChemicalSimulation.AddSubstance(state, 0, 0, "H2O", double.NaN));
        Assert.False(ChemicalSimulation.AddSubstance(state, 0, 0, null, 1.0));
        Assert.Throws<ArgumentNullException>(() => ChemicalSimulation.AddSubstance(null!, 0, 0, "H2O", 1.0));

        Assert.Equal(0.5, ChemicalSimulation.RemoveSubstance(state, 0, 0, "H2O", 0.5), 6);
        Assert.Equal(1.0, state.TotalAmountMol("H2O"), 6);
        Assert.Equal(0.0, ChemicalSimulation.RemoveSubstance(state, 0, 0, "H2O", -1.0));
        Assert.Equal(0.0, ChemicalSimulation.RemoveSubstance(state, 0, 0, "Unknown", 1.0));
        Assert.Equal(1.0, ChemicalSimulation.RemoveSubstance(state, 0, 0, "H2O", 100.0), 6);
        Assert.Empty(state.CellAt(0, 0).Contents);

        ChemicalState fill = SingleCell();
        int added = 0;
        foreach (Substance substance in SubstanceCatalog.All)
        {
            if (ChemicalSimulation.AddSubstance(fill, 0, 0, substance.Id, 0.001))
            {
                added++;
            }

            if (added >= ChemicalLimits.MaxSpeciesPerCell)
            {
                break;
            }
        }

        Assert.Equal(ChemicalLimits.MaxSpeciesPerCell, added);
        Assert.Equal(ChemicalLimits.MaxSpeciesPerCell, fill.CellAt(0, 0).Contents.Count);
        Substance extra = SubstanceCatalog.All.Last();
        if (!fill.CellAt(0, 0).Contents.Any(c => c.SubstanceId == extra.Id))
        {
            Assert.False(ChemicalSimulation.AddSubstance(fill, 0, 0, extra.Id, 0.001));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => state.CellAt(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.CellAt(0, 1));
    }

    [Fact]
    public void ChemicalGrid_EnforcesComplexityLimitsAndClampsEnvironment()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ChemicalState.Create(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChemicalState.Create(33, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChemicalState.Create(1, 33));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChemicalState.Create(17, 16));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChemicalState.Create(32, 9));
        ChemicalState max = ChemicalState.Create(16, 16, double.NaN, -5.0);
        Assert.Equal(256, max.Cells.Count);
        Assert.Equal(ChemicalLimits.StandardTemperatureK, max.Cells[0].TemperatureK);
        Assert.Equal(ChemicalLimits.DefaultVolumeLiters, max.Cells[0].VolumeLiters);

        ChemicalState state = ChemicalState.Create(2, 2, 20000.0, 1.0);
        Assert.Equal(ChemicalLimits.MaxTemperatureK, state.CellAt(0, 0).TemperatureK);
        state.SetCellEnvironment(0, 0, -100.0, -1.0, 5.0, -3.0);
        ChemicalCell cell = state.CellAt(0, 0);
        Assert.Equal(ChemicalLimits.MinTemperatureK, cell.TemperatureK);
        Assert.Equal(ChemicalLimits.DefaultVolumeLiters, cell.VolumeLiters);
        Assert.Equal(1.0, cell.LightLevel01);
        Assert.Equal(0.0, cell.RadiationLevelSvPerHour);
        state.SetCellEnvironment(0, 0, -100.0, 1.0e9, 5.0, -3.0);
        Assert.Equal(ChemicalLimits.MaxVolumeLiters, cell.VolumeLiters);
    }

    [Fact]
    public void Combustion_MethaneProducesCarbonDioxideAndWaterWithHeat()
    {
        ChemStateFactory.Create(out ChemicalState state, 1000.0, 5000.0, ("CH4", 1.0), ("O2", 2.0), ("N2", 30.0));
        ChemicalStepResult result = ChemicalSimulation.Step(state, 1.0);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(result.HeatReleasedKJ > 0);
        Assert.True(state.TotalAmountMol("CO2") > 0.1);
        Assert.True(state.TotalAmountMol("H2O") > 0.1);
        Assert.True(state.TotalAmountMol("CH4") < 0.01);
        Assert.True(result.MaxTemperatureK > 1000.0);
        Assert.True(result.MaxTemperatureK < 2200.0);
        Assert.Contains(ReactionCatalog.All, r => r.Id == "methane-combustion");
    }

    [Fact]
    public void Combustion_RequiresIgnitionTemperature()
    {
        ChemStateFactory.Create(out ChemicalState cold, 298.15, 1000.0, ("CH4", 1.0), ("O2", 2.0));
        ChemicalStepResult coldResult = ChemicalSimulation.Step(cold, 1.0);
        Assert.Equal(0, coldResult.ReactionsApplied);
        Assert.Equal(1.0, cold.TotalAmountMol("CH4"), 6);
        Assert.Equal(0.0, cold.TotalAmountMol("CO2"), 6);

        ChemStateFactory.Create(out ChemicalState carbonCold, 500.0, 1000.0, ("C", 1.0), ("O2", 1.0));
        ChemicalSimulation.Step(carbonCold, 1.0);
        Assert.Equal(0.0, carbonCold.TotalAmountMol("CO2"), 6);

        ChemStateFactory.Create(out ChemicalState carbonHot, 1200.0, 1000.0, ("C", 1.0), ("O2", 1.0));
        ChemicalStepResult hotResult = ChemicalSimulation.Step(carbonHot, 1.0);
        Assert.True(hotResult.ReactionsApplied > 0);
        Assert.True(carbonHot.TotalAmountMol("CO2") > 0.1);
    }

    [Fact]
    public void SulfurAndMagnesiumCombustion_ProduceOxides()
    {
        ChemStateFactory.Create(out ChemicalState sulfur, 600.0, 1000.0, ("S", 1.0), ("O2", 1.0));
        ChemicalSimulation.Step(sulfur, 0.5);
        Assert.True(sulfur.TotalAmountMol("SO2") > 0.1);

        ChemStateFactory.Create(out ChemicalState magnesium, 950.0, 1000.0, ("Mg", 2.0), ("O2", 1.0));
        ChemicalSimulation.Step(magnesium, 0.5);
        Assert.True(magnesium.TotalAmountMol("MgO") > 0.5);
    }

    [Theory]
    [InlineData("acid-zinc", "Zn", "ZnCl2")]
    [InlineData("acid-iron", "Fe", "FeCl2")]
    [InlineData("acid-magnesium", "Mg", "MgCl2")]
    public void AcidPlusMetal_ProducesSaltAndHydrogen(string ruleId, string metal, string salt)
    {
        Assert.NotNull(ReactionCatalog.Get(ruleId));
        ChemStateFactory.Create(out ChemicalState state, 300.0, 1000.0, (metal, 1.0), ("HCl", 2.0));
        ChemicalStepResult result = ChemicalSimulation.Step(state, 5.0);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(state.TotalAmountMol(salt) > 0.5);
        Assert.True(state.TotalAmountMol("H2") > 0.5);
        Assert.True(state.TotalAmountMol(metal) < 0.05);
    }

    [Fact]
    public void AcidAluminum_StoichiometryThreeHydrogen()
    {
        ChemStateFactory.Create(out ChemicalState state, 320.0, 1000.0, ("Al", 2.0), ("HCl", 6.0));
        ChemicalSimulation.Step(state, 5.0);
        Assert.True(state.TotalAmountMol("AlCl3") > 1.5);
        Assert.True(state.TotalAmountMol("H2") > 2.0);
    }

    [Theory]
    [InlineData("Na", "NaOH")]
    [InlineData("K", "KOH")]
    [InlineData("Li", "LiOH")]
    public void AlkaliMetalPlusWater_ProducesHydroxideHydrogenAndHeat(string metal, string hydroxide)
    {
        ChemStateFactory.Create(out ChemicalState state, 298.15, 1000.0, (metal, 2.0), ("H2O", 2.0));
        double beforeT = state.CellAt(0, 0).TemperatureK;
        ChemicalStepResult result = ChemicalSimulation.Step(state, 3.0);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(result.HeatReleasedKJ > 0);
        Assert.True(state.TotalAmountMol(hydroxide) > 1.0);
        Assert.True(state.TotalAmountMol("H2") > 0.5);
        Assert.True(state.CellAt(0, 0).TemperatureK > beforeT);
    }

    [Fact]
    public void Neutralization_ProducesSaltWaterAndHeat()
    {
        ChemStateFactory.Create(out ChemicalState hcl, 298.15, 1000.0, ("HCl", 1.0), ("NaOH", 1.0));
        double before = hcl.CellAt(0, 0).TemperatureK;
        ChemicalStepResult result = ChemicalSimulation.Step(hcl, 1.0);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(result.HeatReleasedKJ > 0);
        Assert.True(hcl.TotalAmountMol("NaCl") > 0.9);
        Assert.True(hcl.TotalAmountMol("H2O") > 0.9);
        Assert.True(hcl.TotalAmountMol("HCl") < 0.05);
        Assert.True(hcl.CellAt(0, 0).TemperatureK > before);

        ChemStateFactory.Create(out ChemicalState sulfuric, 298.15, 1000.0, ("H2SO4", 1.0), ("NaOH", 2.0));
        ChemicalSimulation.Step(sulfuric, 1.0);
        Assert.True(sulfuric.TotalAmountMol("Na2SO4") > 0.9);
        Assert.True(sulfuric.TotalAmountMol("H2O") > 1.8);
    }

    [Fact]
    public void Decomposition_HydrogenPeroxideUsesCatalystWithoutConsumingIt()
    {
        ChemStateFactory.Create(out ChemicalState state, 298.15, 1000.0, ("H2O2", 2.0), ("MnO2", 0.1));
        ChemicalStepResult result = ChemicalSimulation.Step(state, 2.0);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(state.TotalAmountMol("O2") > 0.5);
        Assert.True(state.TotalAmountMol("H2O") > 0.5);
        Assert.Equal(0.1, state.TotalAmountMol("MnO2"), 6);

        ChemStateFactory.Create(out ChemicalState noCatalyst, 298.15, 1000.0, ("H2O2", 2.0));
        ChemicalSimulation.Step(noCatalyst, 2.0);
        Assert.Equal(0.0, noCatalyst.TotalAmountMol("O2"), 6);
        Assert.Equal(2.0, noCatalyst.TotalAmountMol("H2O2"), 6);
    }

    [Fact]
    public void Decomposition_CarbonateAndWaterAreEndothermic()
    {
        ChemStateFactory.Create(out ChemicalState carbonate, 1300.0, 1000.0, ("CaCO3", 1.0));
        ChemicalStepResult result = ChemicalSimulation.Step(carbonate, 1.0);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(result.HeatReleasedKJ < 0);
        Assert.True(carbonate.TotalAmountMol("CaO") > 0.05);
        Assert.True(carbonate.TotalAmountMol("CO2") > 0.05);

        ChemStateFactory.Create(out ChemicalState water, 2300.0, 1000.0, ("H2O", 1.0));
        ChemicalStepResult waterResult = ChemicalSimulation.Step(water, 0.5);
        Assert.True(waterResult.ReactionsApplied > 0);
        Assert.True(waterResult.HeatReleasedKJ < 0);
        Assert.True(water.TotalAmountMol("H2") > 0.0);
        Assert.True(water.TotalAmountMol("O2") > 0.0);
    }

    [Fact]
    public void PotassiumChlorateDecomposition_ProducesOxygenWithCatalyst()
    {
        ChemStateFactory.Create(out ChemicalState state, 700.0, 1000.0, ("KClO3", 2.0), ("MnO2", 0.1));
        ChemicalStepResult result = ChemicalSimulation.Step(state, 2.0);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(state.TotalAmountMol("O2") > 0.5);
        Assert.True(state.TotalAmountMol("KCl") > 0.5);
    }

    [Fact]
    public void Explosions_TntAndSodiumAzideProducePressureSpikes()
    {
        ReactionRule? tnt = ReactionCatalog.Get("tnt-explosion");
        ReactionRule? azide = ReactionCatalog.Get("sodium-azide-decomposition");
        Assert.NotNull(tnt);
        Assert.True(tnt!.IsExplosive);
        Assert.NotNull(azide);
        Assert.True(azide!.IsExplosive);

        ChemStateFactory.Create(out ChemicalState tntState, 500.0, ChemicalLimits.DefaultVolumeLiters, ("TNT", 2.0));
        ChemicalStepResult tntResult = ChemicalSimulation.Step(tntState, 0.5);
        Assert.True(tntResult.Explosions > 0);
        Assert.True(tntResult.MaxPressureKPa > ChemicalLimits.ExplosionPressureThresholdKPa);
        Assert.True(tntResult.MaxTemperatureK > 1000.0);
        Assert.True(tntState.TotalAmountMol("N2") > 0.5);
        Assert.True(tntState.TotalAmountMol("Smoke") > 0.1);
        Assert.True(tntState.TotalAmountMol("CO") > 1.0);
        Assert.True(tntState.TotalAmountMol("TNT") < 0.1);

        ChemStateFactory.Create(out ChemicalState azideState, 600.0, ChemicalLimits.DefaultVolumeLiters, ("NaN3", 2.0));
        ChemicalStepResult azideResult = ChemicalSimulation.Step(azideState, 0.5);
        Assert.True(azideResult.Explosions > 0);
        Assert.True(azideResult.MaxPressureKPa > ChemicalLimits.ExplosionPressureThresholdKPa);
        Assert.True(azideState.TotalAmountMol("N2") > 1.0);
        Assert.True(azideState.TotalAmountMol("Na") > 0.5);
    }

    [Fact]
    public void AmmoniumNitrateDecomposition_ProducesGasAndHeat()
    {
        ChemStateFactory.Create(out ChemicalState state, 460.0, 1000.0, ("NH4NO3", 1.0));
        ChemicalStepResult result = ChemicalSimulation.Step(state, 0.5);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(state.TotalAmountMol("N2O") > 0.1);
        Assert.True(state.TotalAmountMol("H2O") > 0.1);
    }

    [Fact]
    public void Photosynthesis_RequiresLightAndProducesGlucoseAndOxygen()
    {
        ChemicalState dark = SingleCell(298.15, 1000.0);
        ChemicalSimulation.AddSubstance(dark, 0, 0, "CO2", 6.0);
        ChemicalSimulation.AddSubstance(dark, 0, 0, "H2O", 6.0);
        ChemicalSimulation.Step(dark, 16.0);
        Assert.Equal(0.0, dark.TotalAmountMol("C6H12O6"), 6);
        Assert.Equal(0.0, dark.TotalAmountMol("O2"), 6);
        Assert.True(ReactionCatalog.Get("photosynthesis")!.Conditions.RequiresLight);

        ChemicalState light = SingleCell(298.15, 1000.0);
        light.SetCellEnvironment(0, 0, 298.15, lightLevel01: 0.8);
        ChemicalSimulation.AddSubstance(light, 0, 0, "CO2", 6.0);
        ChemicalSimulation.AddSubstance(light, 0, 0, "H2O", 6.0);
        ChemicalStepResult lightResult = ChemicalSimulation.Step(light, 16.0);
        Assert.True(lightResult.ReactionsApplied > 0);
        Assert.True(light.TotalAmountMol("C6H12O6") > 0.0);
        Assert.True(light.TotalAmountMol("O2") > 0.0);
        Assert.True(ReactionCatalog.Get("photosynthesis")!.HeatReleaseKJPerMol < 0.0);
    }

    [Fact]
    public void Respiration_ConsumesGlucoseAndOxygen()
    {
        ChemStateFactory.Create(out ChemicalState state, 310.0, 1000.0, ("C6H12O6", 0.1), ("O2", 0.6));
        ChemicalStepResult result = ChemicalSimulation.Step(state, 16.0);
        Assert.True(result.ReactionsApplied > 0);
        Assert.True(state.TotalAmountMol("C6H12O6") < 0.099);
        Assert.True(state.TotalAmountMol("CO2") + state.TotalAmountMol("H2CO3") > 0.0);
        Assert.True(result.HeatReleasedKJ > 0);
    }

    [Fact]
    public void ReactionConditions_CatalystPressureAndRadiationAreEnforced()
    {
        // Синтез аммиака: без катализатора не идёт.
        ChemStateFactory.Create(out ChemicalState withoutCatalyst, 700.0, 0.2, ("N2", 1.0), ("H2", 3.0));
        ChemicalSimulation.Step(withoutCatalyst, 0.5);
        Assert.Equal(0.0, withoutCatalyst.TotalAmountMol("NH3"), 6);

        // С катализатором, но при низком давлении — не идёт.
        ChemStateFactory.Create(out ChemicalState lowPressure, 700.0, 24.465, ("N2", 1.0), ("H2", 3.0), ("Fe", 0.1));
        ChemicalSimulation.Step(lowPressure, 0.5);
        Assert.Equal(0.0, lowPressure.TotalAmountMol("NH3"), 6);

        // Высокое давление + катализатор: аммиак образуется.
        ChemStateFactory.Create(out ChemicalState haber, 700.0, 0.2, ("N2", 1.0), ("H2", 3.0), ("Fe", 0.1));
        Assert.True(ChemicalSimulation.GetPressureKPa(haber.CellAt(0, 0)) > 15000.0);
        ChemicalStepResult haberResult = ChemicalSimulation.Step(haber, 0.5);
        Assert.True(haberResult.ReactionsApplied > 0);
        Assert.True(haber.TotalAmountMol("NH3") > 0.1);
        Assert.Equal(0.1, haber.TotalAmountMol("Fe"), 6);

        // Окисление SO2 требует V2O5.
        ChemStateFactory.Create(out ChemicalState so2NoCat, 700.0, 1000.0, ("SO2", 2.0), ("O2", 1.0));
        ChemicalSimulation.Step(so2NoCat, 0.5);
        Assert.Equal(0.0, so2NoCat.TotalAmountMol("SO3"), 6);
        ChemStateFactory.Create(out ChemicalState so2Cat, 700.0, 1000.0, ("SO2", 2.0), ("O2", 1.0), ("V2O5", 0.1));
        ChemicalSimulation.Step(so2Cat, 0.5);
        Assert.True(so2Cat.TotalAmountMol("SO3") > 0.05);

        // Радиолиз воды идёт только при достаточной мощности дозы.
        ChemicalState noRadiation = SingleCell(298.15, 1000.0);
        ChemicalSimulation.AddSubstance(noRadiation, 0, 0, "H2O", 2.0);
        ChemicalSimulation.Step(noRadiation, 2.0);
        Assert.Equal(0.0, noRadiation.TotalAmountMol("O2"), 6);

        ChemicalState radiation = SingleCell(298.15, 1000.0);
        radiation.SetCellEnvironment(0, 0, 298.15, radiationLevelSvPerHour: 1.0);
        ChemicalSimulation.AddSubstance(radiation, 0, 0, "H2O", 2.0);
        ChemicalStepResult radResult = ChemicalSimulation.Step(radiation, 2.0);
        Assert.True(radResult.ReactionsApplied > 0);
        Assert.True(radiation.TotalAmountMol("H2") > 0.0);
        Assert.True(radiation.TotalAmountMol("O2") > 0.0);
        Assert.Contains(ReactionCatalog.All, r => r.Id == "water-radiolysis" && r.Conditions.MinRadiationSvPerHour > 0.0);
    }

    [Fact]
    public void Synthesis_So3So2WaterAndSimpleCompounds()
    {
        ChemStateFactory.Create(out ChemicalState so3, 350.0, 1000.0, ("SO3", 1.0), ("H2O", 1.0));
        ChemicalSimulation.Step(so3, 2.0);
        Assert.True(so3.TotalAmountMol("H2SO4") > 0.5);

        ChemStateFactory.Create(out ChemicalState so2Water, 300.0, 1000.0, ("SO2", 1.0), ("H2O", 1.0));
        ChemicalSimulation.Step(so2Water, 2.0);
        Assert.True(so2Water.TotalAmountMol("H2SO3") > 0.5);

        ChemStateFactory.Create(out ChemicalState lime, 300.0, 1000.0, ("CaO", 1.0), ("H2O", 1.0));
        ChemicalStepResult limeResult = ChemicalSimulation.Step(lime, 2.0);
        Assert.True(lime.TotalAmountMol("Ca(OH)2") > 0.5);
        Assert.True(limeResult.HeatReleasedKJ > 0);

        ChemStateFactory.Create(out ChemicalState carbonic, 300.0, 1000.0, ("CO2", 1.0), ("H2O", 1.0));
        ChemicalSimulation.Step(carbonic, 2.0);
        Assert.True(carbonic.TotalAmountMol("H2CO3") > 0.05);

        ChemStateFactory.Create(out ChemicalState sodiumOxide, 300.0, 1000.0, ("Na2O", 1.0), ("H2O", 1.0));
        ChemicalSimulation.Step(sodiumOxide, 2.0);
        Assert.True(sodiumOxide.TotalAmountMol("NaOH") > 1.0);

        ChemStateFactory.Create(out ChemicalState chlorine, 450.0, 1000.0, ("H2", 1.0), ("Cl2", 1.0));
        ChemicalSimulation.Step(chlorine, 1.0);
        Assert.True(chlorine.TotalAmountMol("HCl") > 0.5);

        ChemStateFactory.Create(out ChemicalState salt, 450.0, 1000.0, ("Na", 2.0), ("Cl2", 1.0));
        ChemicalSimulation.Step(salt, 1.0);
        Assert.True(salt.TotalAmountMol("NaCl") > 1.0);
    }

    [Fact]
    public void Corrosion_ProceedsSlowlyAtModerateTemperatureAndStopsWhenHot()
    {
        ChemStateFactory.Create(out ChemicalState rust, 320.0, 1000.0, ("Fe", 4.0), ("O2", 3.0), ("H2O", 6.0));
        ChemicalStepResult result = ChemicalSimulation.Step(rust, 16.0);
        Assert.True(result.ReactionsApplied > 0);
        double product = rust.TotalAmountMol("Fe(OH)3");
        Assert.True(product > 0.0);
        Assert.True(product < 4.0);

        ChemStateFactory.Create(out ChemicalState hot, 600.0, 1000.0, ("Fe", 4.0), ("O2", 3.0), ("H2O", 6.0));
        ChemicalSimulation.Step(hot, 2.0);
        Assert.Equal(0.0, hot.TotalAmountMol("Fe(OH)3"), 6);
    }

    [Fact]
    public void PhaseTransitions_MeltingBoilingCondensationAndSublimation()
    {
        ChemicalState water = SingleCell(250.0, 100.0);
        Assert.True(ChemicalSimulation.AddSubstance(water, 0, 0, "H2O", 1.0));
        Assert.Equal(MaterialPhase.Solid, water.CellAt(0, 0).Contents[0].Phase);

        water.SetCellEnvironment(0, 0, 300.0);
        ChemicalStepResult melt = ChemicalSimulation.Step(water, 0.01);
        Assert.True(melt.PhaseChanges > 0);
        Assert.Equal(MaterialPhase.Liquid, water.CellAt(0, 0).Contents[0].Phase);
        Assert.InRange(water.CellAt(0, 0).TemperatureK, 273.15, 273.16);

        water.SetCellEnvironment(0, 0, 400.0);
        ChemicalStepResult boil = ChemicalSimulation.Step(water, 0.01);
        Assert.True(boil.PhaseChanges > 0);
        Assert.Equal(MaterialPhase.Gas, water.CellAt(0, 0).Contents[0].Phase);
        Assert.InRange(water.CellAt(0, 0).TemperatureK, 373.15, 373.16);

        water.SetCellEnvironment(0, 0, 350.0);
        ChemicalStepResult condense = ChemicalSimulation.Step(water, 0.01);
        Assert.True(condense.PhaseChanges > 0);
        Assert.Equal(MaterialPhase.Liquid, water.CellAt(0, 0).Contents[0].Phase);
        Assert.InRange(water.CellAt(0, 0).TemperatureK, 373.15, 373.16);

        ChemicalState co2 = SingleCell(150.0, 100.0);
        Assert.True(ChemicalSimulation.AddSubstance(co2, 0, 0, "CO2", 1.0));
        Assert.Equal(MaterialPhase.Solid, co2.CellAt(0, 0).Contents[0].Phase);
        co2.SetCellEnvironment(0, 0, 250.0);
        ChemicalStepResult sublimate = ChemicalSimulation.Step(co2, 0.01);
        Assert.True(sublimate.PhaseChanges > 0);
        Assert.Equal(MaterialPhase.Gas, co2.CellAt(0, 0).Contents[0].Phase);
    }

    [Fact]
    public void HeatConduction_SpreadsEnergyDeterministicallyAndConservesEnergy()
    {
        ChemicalState state = ChemicalState.Create(2, 1, 300.0, 100.0);
        state.SetCellEnvironment(0, 0, 500.0);
        Assert.True(ChemicalSimulation.AddSubstance(state, 0, 0, "H2O", 1.0));
        double capLeft = ChemicalSimulation.GetHeatCapacityJPerK(state.CellAt(0, 0));
        double capRight = ChemicalSimulation.GetHeatCapacityJPerK(state.CellAt(1, 0));
        double energyBefore = capLeft * state.CellAt(0, 0).TemperatureK + capRight * state.CellAt(1, 0).TemperatureK;

        ChemicalStepResult result = ChemicalSimulation.Step(state, 0.25);
        Assert.Equal(0, result.ReactionsApplied);
        Assert.True(state.CellAt(0, 0).TemperatureK < 500.0);
        Assert.True(state.CellAt(1, 0).TemperatureK > 300.0);
        double energyAfter = capLeft * state.CellAt(0, 0).TemperatureK + capRight * state.CellAt(1, 0).TemperatureK;
        Assert.InRange(Math.Abs(energyAfter - energyBefore), 0.0, 1.0e-6);

        ChemicalState left = ChemicalState.Create(2, 1, 300.0, 100.0);
        ChemicalState right = ChemicalState.Create(2, 1, 300.0, 100.0);
        left.SetCellEnvironment(0, 0, 500.0);
        right.SetCellEnvironment(0, 0, 500.0);
        ChemicalSimulation.AddSubstance(left, 0, 0, "H2O", 1.0);
        ChemicalSimulation.AddSubstance(right, 0, 0, "H2O", 1.0);
        ChemicalSimulation.Step(left, 1.0);
        ChemicalSimulation.Step(right, 1.0);
        Assert.Equal(ChemistryJson.StateToJson(left), ChemistryJson.StateToJson(right));
    }

    [Fact]
    public void GasAndSmoke_RiseUpwardConservingTotalAmount()
    {
        ChemicalState state = ChemicalState.Create(1, 3, 298.15, 100.0);
        Assert.True(ChemicalSimulation.AddSubstance(state, 0, 2, "Smoke", 1.0));
        double totalBefore = state.TotalAmountMol("Smoke");
        ChemicalSimulation.Step(state, 0.25);
        Assert.True(state.CellAt(0, 1).Contents.Sum(c => c.SubstanceId == "Smoke" ? c.AmountMol : 0.0) > 0.0);
        Assert.True(state.CellAt(0, 2).Contents.Sum(c => c.SubstanceId == "Smoke" ? c.AmountMol : 0.0) < 1.0);
        Assert.Equal(totalBefore, state.TotalAmountMol("Smoke"), 6);

        ChemicalSimulation.Step(state, 2.0);
        Assert.True(state.CellAt(0, 0).Contents.Sum(c => c.SubstanceId == "Smoke" ? c.AmountMol : 0.0) > 0.0);
        Assert.Equal(totalBefore, state.TotalAmountMol("Smoke"), 4);
    }

    [Fact]
    public void Step_DeterministicSameResultsAndOrderIndependentOfCellInstance()
    {
        ChemicalState a = ChemicalState.Create(2, 1, 298.15, 1000.0);
        ChemicalState b = ChemicalState.Create(2, 1, 298.15, 1000.0);
        foreach (ChemicalState s in new[] { a, b })
        {
            ChemicalSimulation.AddSubstance(s, 0, 0, "Zn", 1.0);
            ChemicalSimulation.AddSubstance(s, 0, 0, "HCl", 2.0);
            ChemicalSimulation.AddSubstance(s, 1, 0, "Na", 2.0);
            ChemicalSimulation.AddSubstance(s, 1, 0, "H2O", 2.0);
        }

        ChemicalStepResult ra = ChemicalSimulation.Step(a, 2.0);
        ChemicalStepResult rb = ChemicalSimulation.Step(b, 2.0);
        Assert.Equal(ra, rb);
        Assert.Equal(ChemistryJson.StateToJson(a), ChemistryJson.StateToJson(b));
        Assert.Contains(a.CellAt(0, 0).Contents, c => c.SubstanceId == "ZnCl2");
        Assert.Contains(a.CellAt(0, 0).Contents, c => c.SubstanceId == "H2");
        Assert.Contains(a.CellAt(1, 0).Contents, c => c.SubstanceId == "NaOH");
    }

    [Fact]
    public void Step_HandlesInvalidDtAndHugeDtWithComplexityLimit()
    {
        ChemicalState state = SingleCell(298.15, 1000.0);
        ChemicalSimulation.AddSubstance(state, 0, 0, "H2O", 1.0);
        string before = ChemistryJson.StateToJson(state);

        ChemicalStepResult zero = ChemicalSimulation.Step(state, 0.0);
        Assert.Equal(0, zero.Substeps);
        Assert.Equal(0.0, zero.IntegratedSeconds);
        ChemicalStepResult negative = ChemicalSimulation.Step(state, -5.0);
        Assert.Equal(0, negative.Substeps);
        ChemicalStepResult nan = ChemicalSimulation.Step(state, double.NaN);
        Assert.Equal(0, nan.Substeps);
        Assert.Equal(before, ChemistryJson.StateToJson(state));

        ChemicalStepResult huge = ChemicalSimulation.Step(state, 1000.0);
        Assert.True(huge.ComplexityLimited);
        Assert.Equal(ChemicalLimits.MaxSubstepsPerStep * ChemicalLimits.MaxSubstepSeconds, huge.IntegratedSeconds, 6);
        Assert.Equal(ChemicalLimits.MaxSubstepsPerStep, huge.Substeps);

        Assert.Throws<ArgumentNullException>(() => ChemicalSimulation.Step(null!, 1.0));
        Assert.Equal(0.0, ChemicalSimulation.GetPressureKPa(new ChemicalCell()));
        Assert.Equal(ChemicalLimits.EmptyCellHeatCapacityJPerK, ChemicalSimulation.GetHeatCapacityJPerK(new ChemicalCell()));
    }

    [Fact]
    public void Catalog_HasFixedOrderUniqueIdsAndValidStoichiometry()
    {
        Assert.True(ReactionCatalog.Count >= 30);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (ReactionRule rule in ReactionCatalog.All)
        {
            Assert.True(ids.Add(rule.Id));
            Assert.Equal(rule, ReactionCatalog.Get(rule.Id));
            Assert.True(ReactionCatalog.TryGet(rule.Id, out _));
            Assert.NotEmpty(rule.Reactants);
            Assert.NotEmpty(rule.Products);
            Assert.True(rule.Conditions.BaseRatePerSecond > 0.0);
            Assert.All(rule.Reactants, t => Assert.True(SubstanceCatalog.Contains(t.SubstanceId)));
            Assert.All(rule.Products, t => Assert.True(SubstanceCatalog.Contains(t.SubstanceId)));
        }

        Assert.Null(ReactionCatalog.Get("nope"));
        Assert.False(ReactionCatalog.TryGet(null, out _));
        Assert.True(ReactionCatalog.Get("water-formation")!.IsExothermic);
        Assert.False(ReactionCatalog.Get("water-decomposition")!.IsExothermic);
    }

    private static class ChemStateFactory
    {
        public static void Create(
            out ChemicalState state,
            double temperatureK,
            double volumeLiters,
            params (string SubstanceId, double AmountMol)[] items)
        {
            state = ChemicalState.Create(1, 1, temperatureK, volumeLiters);
            foreach ((string id, double amount) in items)
            {
                bool ok = ChemicalSimulation.AddSubstance(state, 0, 0, id, amount);
                Assert.True(ok, $"Не удалось добавить {id}");
            }
        }
    }
}
