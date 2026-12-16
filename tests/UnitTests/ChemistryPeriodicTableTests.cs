using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Chemistry;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class ChemistryPeriodicTableTests
{
    [Fact]
    public void Table_ContainsAll118Elements_InOrderWithValidFields()
    {
        Assert.Equal(118, PeriodicTable.ElementCount);
        Assert.Equal(118, PeriodicTable.All.Count);
        var symbols = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int z = 1; z <= 118; z++)
        {
            ElementData? element = PeriodicTable.GetByAtomicNumber(z);
            Assert.NotNull(element);
            Assert.Equal(z, element!.AtomicNumber);
            Assert.True(symbols.Add(element.Symbol), $"Дублирующийся символ: {element.Symbol}");
            Assert.True(names.Add(element.RussianName), $"Дублирующееся имя: {element.RussianName}");
            Assert.False(string.IsNullOrWhiteSpace(element.Symbol));
            Assert.False(string.IsNullOrWhiteSpace(element.RussianName));
            Assert.True(element.AtomicMass > 0);
            Assert.InRange(element.Group, 1, 18);
            Assert.InRange(element.Period, 1, 7);
            Assert.True(element.DensityKgPerM3 > 0);
            Assert.True(element.MeltingPointK > 0);
            Assert.True(element.BoilingPointK > 0);
            Assert.NotEmpty(element.Isotopes);
            Assert.NotNull(element.MostAbundantIsotope);
            Assert.Contains("(", element.DisplayName);
        }

        Assert.Null(PeriodicTable.GetByAtomicNumber(0));
        Assert.Null(PeriodicTable.GetByAtomicNumber(119));
        Assert.False(PeriodicTable.TryGetByAtomicNumber(-1, out _));
        Assert.True(PeriodicTable.TryGetByAtomicNumber(26, out ElementData? iron));
        Assert.Equal("Fe", iron!.Symbol);
    }

    [Theory]
    [InlineData(1, "H", "Водород", 1, 1)]
    [InlineData(2, "He", "Гелий", 18, 1)]
    [InlineData(3, "Li", "Литий", 1, 2)]
    [InlineData(6, "C", "Углерод", 14, 2)]
    [InlineData(8, "O", "Кислород", 16, 2)]
    [InlineData(10, "Ne", "Неон", 18, 2)]
    [InlineData(11, "Na", "Натрий", 1, 3)]
    [InlineData(17, "Cl", "Хлор", 17, 3)]
    [InlineData(18, "Ar", "Аргон", 18, 3)]
    [InlineData(26, "Fe", "Железо", 8, 4)]
    [InlineData(29, "Cu", "Медь", 11, 4)]
    [InlineData(36, "Kr", "Криптон", 18, 4)]
    [InlineData(47, "Ag", "Серебро", 11, 5)]
    [InlineData(53, "I", "Иод", 17, 5)]
    [InlineData(57, "La", "Лантан", 3, 6)]
    [InlineData(71, "Lu", "Лютеций", 3, 6)]
    [InlineData(79, "Au", "Золото", 11, 6)]
    [InlineData(82, "Pb", "Свинец", 14, 6)]
    [InlineData(86, "Rn", "Радон", 18, 6)]
    [InlineData(89, "Ac", "Актиний", 3, 7)]
    [InlineData(92, "U", "Уран", 3, 7)]
    [InlineData(94, "Pu", "Плутоний", 3, 7)]
    [InlineData(118, "Og", "Оганесон", 18, 7)]
    public void KnownElements_HaveExpectedSymbolNameGroupAndPeriod(
        int z, string symbol, string name, int group, int period)
    {
        ElementData? element = PeriodicTable.GetByAtomicNumber(z);
        Assert.NotNull(element);
        Assert.Equal(symbol, element!.Symbol);
        Assert.Equal(name, element.RussianName);
        Assert.Equal(group, element.Group);
        Assert.Equal(period, element.Period);
        Assert.NotNull(PeriodicTable.FindBySymbol(symbol));
        Assert.NotNull(PeriodicTable.FindByName(name));
    }

    [Fact]
    public void PhysicalData_MatchesReferenceMilestones()
    {
        ElementData iron = PeriodicTable.GetByAtomicNumber(26)!;
        Assert.InRange(iron.AtomicMass, 55.8, 55.9);
        Assert.Equal(ElementCategory.TransitionMetal, iron.Category);
        Assert.Equal(ElementStateAtStp.Solid, iron.StateAtStp);
        Assert.InRange(iron.DensityKgPerM3, 7800, 7950);
        Assert.InRange(iron.MeltingPointK, 1800, 1820);
        Assert.InRange(iron.BoilingPointK, 3100, 3160);

        ElementData mercury = PeriodicTable.FindBySymbol("Hg")!;
        Assert.Equal(ElementStateAtStp.Liquid, mercury.StateAtStp);
        ElementData bromine = PeriodicTable.FindBySymbol("Br")!;
        Assert.Equal(ElementStateAtStp.Liquid, bromine.StateAtStp);
        ElementData oxygen = PeriodicTable.FindBySymbol("O")!;
        Assert.Equal(ElementStateAtStp.Gas, oxygen.StateAtStp);
        Assert.Equal(ElementCategory.ReactiveNonmetal, oxygen.Category);
        Assert.Equal(ElementCategory.NobleGas, PeriodicTable.FindBySymbol("He")!.Category);
        Assert.Equal(ElementCategory.AlkaliMetal, PeriodicTable.FindBySymbol("Na")!.Category);
        Assert.Equal(ElementCategory.AlkalineEarthMetal, PeriodicTable.FindBySymbol("Ca")!.Category);
        Assert.Equal(ElementCategory.Halogen, PeriodicTable.FindBySymbol("F")!.Category);
        Assert.Equal(ElementCategory.Metalloid, PeriodicTable.FindBySymbol("Si")!.Category);
        Assert.Equal(ElementCategory.Lanthanide, PeriodicTable.FindBySymbol("Ce")!.Category);
        Assert.Equal(ElementCategory.Actinide, PeriodicTable.FindBySymbol("Th")!.Category);
        Assert.Equal(ElementCategory.PostTransitionMetal, PeriodicTable.FindBySymbol("Al")!.Category);
    }

    [Fact]
    public void RadioactivityFlags_MatchKnownElements()
    {
        foreach (string symbol in new[] { "Tc", "Pm", "Po", "At", "Rn", "Fr", "Ra", "Ac", "Th", "Pa", "U", "Np", "Pu", "Am", "Cm", "Bi" })
        {
            Assert.True(PeriodicTable.FindBySymbol(symbol)!.IsRadioactive, $"{symbol} должен быть радиоактивным.");
        }

        foreach (string symbol in new[] { "H", "He", "C", "N", "O", "Fe", "Au", "Pb", "K", "Rb", "In" })
        {
            Assert.False(PeriodicTable.FindBySymbol(symbol)!.IsRadioactive, $"{symbol} имеет стабильные изотопы.");
        }

        ElementData uranium = PeriodicTable.FindBySymbol("U")!;
        Assert.Equal(3, uranium.Isotopes.Count);
        Assert.True(uranium.Isotopes.All(i => i.IsRadioactive && i.HalfLifeSeconds > 0 && i.DecayMode == DecayMode.Alpha));
        Assert.All(uranium.Isotopes, i => Assert.False(string.IsNullOrWhiteSpace(i.DecayProduct)));
    }

    [Fact]
    public void NaturalIsotopes_HaveValidAbundancesAndStableFlags()
    {
        foreach (ElementData element in PeriodicTable.All)
        {
            double sum = 0.0;
            foreach (IsotopeData isotope in element.Isotopes)
            {
                Assert.StartsWith(element.Symbol + "-", isotope.Id);
                Assert.True(isotope.MassNumber >= element.AtomicNumber);
                Assert.InRange(isotope.Abundance01, 0.0, 1.0);
                Assert.Equal(isotope.Id, $"{element.Symbol}-{isotope.MassNumber}");
                if (isotope.IsStable)
                {
                    Assert.True(double.IsPositiveInfinity(isotope.HalfLifeSeconds));
                    Assert.Equal(DecayMode.None, isotope.DecayMode);
                    Assert.Equal(0.0, isotope.DecayEnergyMeV);
                    Assert.Equal(string.Empty, isotope.DecayProduct);
                    Assert.Equal(0.0, isotope.HalfLifeYears);
                }
                else
                {
                    Assert.True(double.IsFinite(isotope.HalfLifeSeconds) && isotope.HalfLifeSeconds > 0.0);
                    Assert.NotEqual(DecayMode.None, isotope.DecayMode);
                    Assert.True(isotope.DecayEnergyMeV >= 0.0);
                    Assert.True(isotope.HalfLifeYears > 0.0);
                }

                sum += isotope.Abundance01;
            }

            if (sum > 0.0)
            {
                Assert.InRange(sum, 0.99, 1.01);
            }
            else
            {
                Assert.True(element.IsRadioactive);
            }

            Assert.Equal(element.IsRadioactive, element.Isotopes.All(i => i.IsRadioactive));
            Assert.Equal(element.Isotopes.Count(i => i.Abundance01 > 0.0), element.NaturalIsotopes.Count);
        }
    }

    [Theory]
    [InlineData("U-235", DecayMode.Alpha, 7.04e8)]
    [InlineData("U-238", DecayMode.Alpha, 4.468e9)]
    [InlineData("Pu-239", DecayMode.Alpha, 24110.0)]
    [InlineData("Ra-226", DecayMode.Alpha, 1600.0)]
    [InlineData("Co-60", DecayMode.BetaMinus, 5.2714)]
    [InlineData("Cs-137", DecayMode.BetaMinus, 30.17)]
    [InlineData("I-131", DecayMode.BetaMinus, 8.0207 / 365.0)]
    [InlineData("H-3", DecayMode.BetaMinus, 12.32)]
    [InlineData("C-14", DecayMode.BetaMinus, 5730.0)]
    [InlineData("Am-241", DecayMode.Alpha, 432.2)]
    [InlineData("Sr-90", DecayMode.BetaMinus, 28.79)]
    [InlineData("Tc-99", DecayMode.BetaMinus, 2.111e5)]
    [InlineData("Rb-87", DecayMode.BetaMinus, 4.923e10)]
    [InlineData("Bi-209", DecayMode.Alpha, 2.01e19)]
    public void KnownRadioactiveIsotopes_HaveExpectedDecayAndHalfLife(
        string isotopeId, DecayMode expectedMode, double expectedYears)
    {
        Assert.True(PeriodicTable.TryFindIsotope(isotopeId, out ElementData? element, out IsotopeData? isotope));
        Assert.NotNull(element);
        Assert.NotNull(isotope);
        Assert.False(isotope!.IsStable);
        Assert.True(isotope.IsRadioactive);
        Assert.Equal(expectedMode, isotope.DecayMode);
        Assert.Equal(expectedYears, isotope.HalfLifeYears, 2);
        Assert.True(isotope.DecayEnergyMeV > 0.0);
        Assert.False(string.IsNullOrWhiteSpace(isotope.DecayProduct));
    }

    [Fact]
    public void StableIsotopes_HaveExpectedAbundanceAndId()
    {
        Assert.True(PeriodicTable.TryFindIsotope("Fe-56", out _, out IsotopeData? iron56));
        Assert.True(iron56!.IsStable);
        Assert.InRange(iron56.Abundance01, 0.91, 0.92);
        Assert.Equal("Fe-56", iron56.Id);

        Assert.True(PeriodicTable.TryFindIsotope("O-16", out _, out IsotopeData? oxygen16));
        Assert.True(oxygen16!.IsStable);
        Assert.InRange(oxygen16.Abundance01, 0.99, 1.0);

        Assert.True(PeriodicTable.TryFindIsotope("H-2", out _, out IsotopeData? deuterium));
        Assert.True(deuterium!.IsStable);

        Assert.True(PeriodicTable.TryFindIsotope("h-3", out _, out IsotopeData? tritium));
        Assert.Equal("H-3", tritium!.Id);
        Assert.Equal(DecayMode.BetaMinus, tritium.DecayMode);
        Assert.Equal("He-3", tritium.DecayProduct);
    }

    [Fact]
    public void LookupAndSearch_AreCaseInsensitiveDeterministicAndClamped()
    {
        Assert.Equal("Fe", PeriodicTable.FindBySymbol("fe")!.Symbol);
        Assert.Equal("Fe", PeriodicTable.FindBySymbol("  FE ")!.Symbol);
        Assert.Equal("Fe", PeriodicTable.FindByName(" железо ")!.Symbol);
        Assert.Null(PeriodicTable.FindBySymbol(null));
        Assert.Null(PeriodicTable.FindBySymbol(""));
        Assert.Null(PeriodicTable.FindBySymbol("Xx"));
        Assert.Null(PeriodicTable.FindByName("Несуществующий"));
        Assert.False(PeriodicTable.TryFindBySymbol("Q", out _));
        Assert.False(PeriodicTable.TryFindByName("Q", out _));

        IReadOnlyList<ElementData> byNumber = PeriodicTable.Search("26");
        Assert.Contains(byNumber, e => e.AtomicNumber == 26);
        Assert.Equal(byNumber.OrderBy(e => e.AtomicNumber).Select(e => e.AtomicNumber), byNumber.Select(e => e.AtomicNumber));

        IReadOnlyList<ElementData> bySymbol = PeriodicTable.Search("fe");
        Assert.Contains(bySymbol, e => e.Symbol == "Fe");

        IReadOnlyList<ElementData> byName = PeriodicTable.Search("желез");
        Assert.Contains(byName, e => e.RussianName == "Железо");

        Assert.Empty(PeriodicTable.Search(null));
        Assert.Empty(PeriodicTable.Search("   "));
        Assert.Empty(PeriodicTable.Search("999"));
        Assert.Equal(PeriodicTable.Search("кислород").Select(e => e.AtomicNumber), PeriodicTable.Search("кислород").Select(e => e.AtomicNumber));
    }

    [Fact]
    public void IsotopeLookup_RejectsMalformedIds()
    {
        Assert.False(PeriodicTable.TryFindIsotope(null, out _, out _));
        Assert.False(PeriodicTable.TryFindIsotope("", out _, out _));
        Assert.False(PeriodicTable.TryFindIsotope("U", out _, out _));
        Assert.False(PeriodicTable.TryFindIsotope("U-", out _, out _));
        Assert.False(PeriodicTable.TryFindIsotope("Xx-12", out _, out _));
        Assert.False(PeriodicTable.TryFindIsotope("U-999", out _, out _));
        Assert.False(PeriodicTable.TryFindIsotope("U-abc", out _, out _));
        Assert.True(PeriodicTable.TryFindIsotope("U-238", out _, out _));
    }
}
