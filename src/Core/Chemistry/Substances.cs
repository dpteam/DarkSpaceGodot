using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Chemistry;

/// <summary>Описание химической субстанции (элемента, изотопа, соединения или смеси).</summary>
/// <param name="Id">Уникальный идентификатор (например, «H2O», «Fe», «U-235»).</param>
/// <param name="Name">Русское название.</param>
/// <param name="Kind">Вид субстанции.</param>
/// <param name="Formula">Формула/обозначение.</param>
/// <param name="MolarMassGPerMol">Молярная масса, г/моль.</param>
/// <param name="PhaseAtStp">Агрегатное состояние при н.у.</param>
/// <param name="MeltingPointK">Температура плавления, К.</param>
/// <param name="BoilingPointK">Температура кипения (или сублимации), К.</param>
/// <param name="DensityKgPerM3">Плотность, кг/м³.</param>
/// <param name="SpecificHeatJPerKgK">Удельная теплоёмкость, Дж/(кг·К).</param>
/// <param name="LatentHeatFusionKJPerMol">Удельная теплота плавления, кДж/моль.</param>
/// <param name="LatentHeatVaporizationKJPerMol">Удельная теплота парообразования, кДж/моль.</param>
/// <param name="IsRadioactive">Радиоактивна ли субстанция.</param>
/// <param name="ElementSymbol">Символ элемента-основы (если применимо).</param>
/// <param name="MassNumber">Массовое число для изотопа.</param>
/// <param name="AtomicNumber">Зарядовое число для элемента/изотопа.</param>
public sealed record Substance(
    string Id,
    string Name,
    SubstanceKind Kind,
    string Formula,
    double MolarMassGPerMol,
    MaterialPhase PhaseAtStp,
    double MeltingPointK,
    double BoilingPointK,
    double DensityKgPerM3,
    double SpecificHeatJPerKgK,
    double LatentHeatFusionKJPerMol,
    double LatentHeatVaporizationKJPerMol,
    bool IsRadioactive = false,
    string? ElementSymbol = null,
    int? MassNumber = null,
    int? AtomicNumber = null)
{
    /// <summary>Сублимирует ли вещество при нагреве (температура кипения не выше температуры плавления).</summary>
    public bool IsSubliming => BoilingPointK <= MeltingPointK;

    /// <summary>Масса порции, кг.</summary>
    /// <param name="amountMol">Количество вещества, моль.</param>
    public double MassKg(double amountMol)
    {
        if (!double.IsFinite(amountMol) || amountMol <= 0.0)
        {
            return 0.0;
        }

        return amountMol * MolarMassGPerMol / 1000.0;
    }

    /// <summary>Определяет равновесное агрегатное состояние при заданной температуре.</summary>
    /// <param name="temperatureK">Температура, К.</param>
    public MaterialPhase PhaseAt(double temperatureK)
    {
        double t = double.IsFinite(temperatureK) ? temperatureK : 298.15;
        if (IsSubliming)
        {
            return t < BoilingPointK ? MaterialPhase.Solid : MaterialPhase.Gas;
        }

        if (t < MeltingPointK)
        {
            return MaterialPhase.Solid;
        }

        return t < BoilingPointK ? MaterialPhase.Liquid : MaterialPhase.Gas;
    }
}

/// <summary>Состояние порции вещества: идентификатор, количество, фаза и температура.</summary>
/// <param name="SubstanceId">Идентификатор субстанции из <see cref="SubstanceCatalog"/>.</param>
/// <param name="AmountMol">Количество вещества, моль (≥ 0).</param>
/// <param name="Phase">Текущее агрегатное состояние.</param>
/// <param name="TemperatureK">Температура, К.</param>
public sealed record MaterialState(
    string SubstanceId,
    double AmountMol,
    MaterialPhase Phase,
    double TemperatureK)
{
    /// <summary>Масса порции, кг (0 для неизвестной субстанции).</summary>
    public double MassKg
    {
        get
        {
            if (!SubstanceCatalog.TryGet(SubstanceId, out Substance? substance) || substance is null)
            {
                return 0.0;
            }

            return substance.MassKg(AmountMol);
        }
    }

    /// <summary>Приводит числовые поля к безопасным значениям, не меняя идентификатор и фазу.</summary>
    public MaterialState Clamped()
    {
        double amount = double.IsFinite(AmountMol) ? Math.Clamp(AmountMol, 0.0, ChemicalLimits.MaxAmountMol) : 0.0;
        double temperature = double.IsFinite(TemperatureK)
            ? Math.Clamp(TemperatureK, ChemicalLimits.MinTemperatureK, ChemicalLimits.MaxTemperatureK)
            : ChemicalLimits.StandardTemperatureK;
        string id = SubstanceId ?? string.Empty;
        return new MaterialState(id, amount, Phase, temperature);
    }
}

/// <summary>
/// Детерминированный каталог субстанций: все элементы и изотопы периодической таблицы,
/// молекулярные простые вещества и набор соединений/смесей для химического движка.
/// </summary>
public static class SubstanceCatalog
{
    private static readonly Dictionary<string, Substance> ById = new(StringComparer.Ordinal);
    private static readonly List<Substance> Ordered = new();

    static SubstanceCatalog()
    {
        foreach (ElementData element in PeriodicTable.All)
        {
            MaterialPhase phase = ToPhase(element.StateAtStp);
            double cp = DefaultSpecificHeat(element);
            Add(new Substance(
                element.Symbol,
                element.RussianName,
                SubstanceKind.Element,
                element.Symbol,
                element.AtomicMass,
                phase,
                element.MeltingPointK,
                element.BoilingPointK,
                element.DensityKgPerM3,
                cp,
                10.0,
                40.0,
                element.IsRadioactive,
                element.Symbol,
                null,
                element.AtomicNumber));

            for (int i = 0; i < element.Isotopes.Count; i++)
            {
                IsotopeData isotope = element.Isotopes[i];
                Add(new Substance(
                    isotope.Id,
                    string.Create(CultureInfo.InvariantCulture, $"{element.RussianName}-{isotope.MassNumber}"),
                    SubstanceKind.Isotope,
                    isotope.Id,
                    isotope.MassNumber,
                    phase,
                    element.MeltingPointK,
                    element.BoilingPointK,
                    element.DensityKgPerM3,
                    cp,
                    10.0,
                    40.0,
                    isotope.IsRadioactive,
                    element.Symbol,
                    isotope.MassNumber,
                    element.AtomicNumber));
            }
        }

        Add(new Substance("H2", "Водород (газ)", SubstanceKind.Element, "H2", 2.016, MaterialPhase.Gas,
            13.99, 20.271, 0.08988, 14300.0, 0.117, 0.904, false, "H", 2, 1));
        Add(new Substance("O2", "Кислород (газ)", SubstanceKind.Element, "O2", 31.998, MaterialPhase.Gas,
            54.36, 90.188, 1.429, 918.0, 0.444, 6.82, false, "O", 32, 8));
        Add(new Substance("N2", "Азот (газ)", SubstanceKind.Element, "N2", 28.014, MaterialPhase.Gas,
            63.15, 77.355, 1.251, 1040.0, 0.72, 5.56, false, "N", 28, 7));
        Add(new Substance("Cl2", "Хлор (газ)", SubstanceKind.Element, "Cl2", 70.90, MaterialPhase.Gas,
            171.6, 239.11, 3.2, 480.0, 6.41, 20.41, false, "Cl", 70, 17));

        // Вода и распространённые соединения.
        AddCompound("H2O", "Вода", "H2O", 18.015, MaterialPhase.Liquid, 273.15, 373.15, 997.0, 4184.0, 6.01, 40.657);
        AddCompound("H2O2", "Пероксид водорода", "H2O2", 34.0147, MaterialPhase.Liquid, 272.74, 423.35, 1450.0, 2600.0, 12.0, 51.6);
        AddCompound("CO2", "Углекислый газ", "CO2", 44.01, MaterialPhase.Gas, 216.59, 194.7, 1.977, 844.0, 9.02, 15.326);
        AddCompound("CO", "Угарный газ", "CO", 28.01, MaterialPhase.Gas, 68.15, 81.65, 1.145, 1040.0, 0.84, 6.04);
        AddCompound("CH4", "Метан", "CH4", 16.04, MaterialPhase.Gas, 90.7, 111.65, 0.657, 2220.0, 0.94, 8.19);
        AddCompound("NH3", "Аммиак", "NH3", 17.031, MaterialPhase.Gas, 195.4, 239.8, 0.73, 2170.0, 5.65, 23.35);
        AddCompound("N2O", "Оксид азота(I)", "N2O", 44.013, MaterialPhase.Gas, 182.3, 184.7, 1.977, 880.0, 6.54, 16.53);
        AddCompound("SO2", "Диоксид серы", "SO2", 64.066, MaterialPhase.Gas, 197.7, 263.1, 2.628, 640.0, 7.4, 25.0);
        AddCompound("SO3", "Триоксид серы", "SO3", 80.06, MaterialPhase.Solid, 289.8, 318.0, 1490.0, 700.0, 8.6, 40.0);
        AddCompound("H2SO4", "Серная кислота", "H2SO4", 98.079, MaterialPhase.Liquid, 283.46, 610.15, 1830.0, 1380.0, 10.7, 51.0);
        AddCompound("HCl", "Соляная кислота", "HCl(aq)", 36.46, MaterialPhase.Liquid, 220.0, 383.0, 1180.0, 3000.0, 6.0, 30.0);
        AddCompound("NaOH", "Гидроксид натрия", "NaOH", 39.997, MaterialPhase.Solid, 591.0, 1661.0, 2130.0, 1500.0, 6.6, 175.0);
        AddCompound("KOH", "Гидроксид калия", "KOH", 56.106, MaterialPhase.Solid, 633.0, 1596.0, 2044.0, 1400.0, 7.5, 135.0);
        AddCompound("LiOH", "Гидроксид лития", "LiOH", 23.948, MaterialPhase.Solid, 735.0, 1198.0, 1460.0, 1500.0, 21.0, 145.0);
        AddCompound("NaCl", "Хлорид натрия", "NaCl", 58.44, MaterialPhase.Solid, 1074.0, 1738.0, 2165.0, 864.0, 28.8, 170.0);
        AddCompound("KCl", "Хлорид калия", "KCl", 74.55, MaterialPhase.Solid, 1043.0, 1690.0, 1984.0, 730.0, 26.0, 170.0);
        AddCompound("ZnCl2", "Хлорид цинка", "ZnCl2", 136.286, MaterialPhase.Solid, 563.0, 1003.0, 2907.0, 550.0, 10.0, 115.0);
        AddCompound("FeCl2", "Хлорид железа(II)", "FeCl2", 126.751, MaterialPhase.Solid, 950.0, 1291.0, 3870.0, 570.0, 43.0, 120.0);
        AddCompound("FeCl3", "Хлорид железа(III)", "FeCl3", 162.20, MaterialPhase.Solid, 579.0, 588.0, 2900.0, 600.0, 43.0, 80.0);
        AddCompound("MgCl2", "Хлорид магния", "MgCl2", 95.211, MaterialPhase.Solid, 987.0, 1685.0, 2320.0, 750.0, 43.0, 140.0);
        AddCompound("AlCl3", "Хлорид алюминия", "AlCl3", 133.34, MaterialPhase.Solid, 465.0, 453.0, 2480.0, 700.0, 35.0, 120.0);
        AddCompound("Na2O", "Оксид натрия", "Na2O", 61.979, MaterialPhase.Solid, 1405.0, 2223.0, 2270.0, 800.0, 30.0, 140.0);
        AddCompound("Na2O2", "Пероксид натрия", "Na2O2", 77.978, MaterialPhase.Solid, 948.0, 1290.0, 2670.0, 900.0, 30.0, 140.0);
        AddCompound("MgO", "Оксид магния", "MgO", 40.304, MaterialPhase.Solid, 3125.0, 3873.0, 3580.0, 924.0, 77.0, 330.0);
        AddCompound("CaO", "Оксид кальция", "CaO", 56.077, MaterialPhase.Solid, 2886.0, 3123.0, 3340.0, 750.0, 80.0, 300.0);
        AddCompound("Ca(OH)2", "Гидроксид кальция", "Ca(OH)2", 74.093, MaterialPhase.Solid, 816.0, 2850.0, 2210.0, 1200.0, 20.0, 160.0);
        AddCompound("CaCO3", "Карбонат кальция", "CaCO3", 100.086, MaterialPhase.Solid, 1170.0, 1620.0, 2710.0, 830.0, 30.0, 180.0);
        AddCompound("Al2O3", "Оксид алюминия", "Al2O3", 101.96, MaterialPhase.Solid, 2345.0, 3250.0, 3950.0, 880.0, 109.0, 300.0);
        AddCompound("Fe2O3", "Оксид железа(III)", "Fe2O3", 159.687, MaterialPhase.Solid, 1838.0, 3273.0, 5240.0, 650.0, 40.0, 200.0);
        AddCompound("CuO", "Оксид меди(II)", "CuO", 79.545, MaterialPhase.Solid, 1599.0, 2273.0, 6310.0, 530.0, 20.0, 180.0);
        AddCompound("Fe(OH)3", "Гидроксид железа(III) (ржавчина)", "Fe(OH)3", 106.867, MaterialPhase.Solid, 700.0, 1300.0, 3700.0, 900.0, 20.0, 120.0);
        AddCompound("H2CO3", "Угольная кислота", "H2CO3", 62.03, MaterialPhase.Liquid, 273.0, 373.0, 1000.0, 4000.0, 6.0, 40.0);
        AddCompound("H2SO3", "Сернистая кислота", "H2SO3", 82.08, MaterialPhase.Liquid, 200.0, 400.0, 1400.0, 2500.0, 8.0, 40.0);
        AddCompound("Na2SO4", "Сульфат натрия", "Na2SO4", 142.04, MaterialPhase.Solid, 1157.0, 1700.0, 2664.0, 920.0, 24.0, 180.0);
        AddCompound("NH4NO3", "Нитрат аммония", "NH4NO3", 80.043, MaterialPhase.Solid, 442.8, 483.0, 1725.0, 1700.0, 16.0, 60.0);
        AddCompound("NaN3", "Азид натрия", "NaN3", 65.01, MaterialPhase.Solid, 548.0, 573.0, 1846.0, 1000.0, 20.0, 60.0);
        AddCompound("TNT", "Тротил (упрощённо)", "C7H5N3O6", 227.13, MaterialPhase.Solid, 354.5, 513.0, 1654.0, 1300.0, 20.0, 120.0);
        AddCompound("C6H12O6", "Глюкоза", "C6H12O6", 180.156, MaterialPhase.Solid, 419.0, 1100.0, 1540.0, 1250.0, 30.0, 150.0);
        AddCompound("V2O5", "Оксид ванадия(V)", "V2O5", 181.88, MaterialPhase.Solid, 943.0, 1750.0, 3357.0, 700.0, 60.0, 200.0);
        AddCompound("MnO2", "Диоксид марганца", "MnO2", 86.937, MaterialPhase.Solid, 808.0, 1000.0, 5030.0, 700.0, 40.0, 150.0);
        AddCompound("KClO3", "Хлорат калия (бертолетова соль)", "KClO3", 122.55, MaterialPhase.Solid, 629.0, 673.0, 2320.0, 900.0, 20.0, 100.0);
        AddCompound("Smoke", "Дым (аэрозоль)", "Smoke", 29.0, MaterialPhase.Gas, 50.0, 100.0, 0.5, 1000.0, 1.0, 5.0);
    }

    /// <summary>Все субстанции в детерминированном порядке регистрации.</summary>
    public static IReadOnlyList<Substance> All => Ordered;

    /// <summary>Число субстанций в каталоге.</summary>
    public static int Count => Ordered.Count;

    /// <summary>Возвращает субстанцию по id или бросает <see cref="KeyNotFoundException"/>.</summary>
    /// <param name="id">Идентификатор субстанции.</param>
    public static Substance Get(string id)
    {
        if (id is not null && ById.TryGetValue(id, out Substance? substance))
        {
            return substance;
        }

        throw new KeyNotFoundException($"Неизвестная субстанция: '{id}'.");
    }

    /// <summary>Пытается получить субстанцию по id.</summary>
    /// <param name="id">Идентификатор субстанции.</param>
    /// <param name="substance">Найденная субстанция или <see langword="null"/>.</param>
    public static bool TryGet(string? id, out Substance? substance)
    {
        substance = null;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        if (ById.TryGetValue(id, out Substance? found))
        {
            substance = found;
            return true;
        }

        return false;
    }

    /// <summary>Есть ли субстанция с данным id.</summary>
    /// <param name="id">Идентификатор субстанции.</param>
    public static bool Contains(string? id) => TryGet(id, out _);

    private static MaterialPhase ToPhase(ElementStateAtStp state) => state switch
    {
        ElementStateAtStp.Liquid => MaterialPhase.Liquid,
        ElementStateAtStp.Gas => MaterialPhase.Gas,
        _ => MaterialPhase.Solid,
    };

    private static double DefaultSpecificHeat(ElementData element)
    {
        if (element.StateAtStp == ElementStateAtStp.Gas)
        {
            return 1000.0;
        }

        return element.Category switch
        {
            ElementCategory.TransitionMetal => 450.0,
            ElementCategory.PostTransitionMetal => 400.0,
            ElementCategory.AlkaliMetal => 900.0,
            ElementCategory.AlkalineEarthMetal => 800.0,
            ElementCategory.Metalloid => 750.0,
            _ => 800.0,
        };
    }

    private static void AddCompound(
        string id,
        string name,
        string formula,
        double molarMass,
        MaterialPhase phase,
        double meltingK,
        double boilingK,
        double density,
        double specificHeat,
        double fusion,
        double vaporization)
    {
        Add(new Substance(
            id,
            name,
            SubstanceKind.Compound,
            formula,
            molarMass,
            phase,
            meltingK,
            boilingK,
            density,
            specificHeat,
            fusion,
            vaporization,
            false,
            null,
            null,
            null));
    }

    private static void Add(Substance substance)
    {
        if (ById.ContainsKey(substance.Id))
        {
            throw new InvalidOperationException($"Дублирующийся идентификатор субстанции: {substance.Id}.");
        }

        ById.Add(substance.Id, substance);
        Ordered.Add(substance);
    }
}
