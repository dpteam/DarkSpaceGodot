using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Chemistry;

/// <summary>Стехиометрический член реакции (субстанция и коэффициент).</summary>
/// <param name="SubstanceId">Идентификатор субстанции.</param>
/// <param name="Coefficient">Стехиометрический коэффициент (&gt; 0), моль на моль превращения.</param>
public sealed record ReactionTerm(string SubstanceId, double Coefficient);

/// <summary>Условия протекания реакции в ячейке.</summary>
/// <param name="MinTemperatureK">Минимальная температура начала реакции (энергия активации порога), К; 0 — без порога.</param>
/// <param name="MaxTemperatureK">Максимальная температура, выше которой правило не идёт, К.</param>
/// <param name="MinPressureKPa">Минимальное давление в ячейке, кПа.</param>
/// <param name="CatalystId">Требуемый катализатор (присутствует в ячейке и не расходуется) или <see langword="null"/>.</param>
/// <param name="ActivationEnergyKJPerMol">Энергия активации, кДж/моль (усиливает скорость выше порога).</param>
/// <param name="MinRadiationSvPerHour">Минимальная мощность дозы внешнего излучения, Зв/ч.</param>
/// <param name="RequiresLight">Требуется ли освещённость ячейки ≥ 0.1.</param>
/// <param name="BaseRatePerSecond">Базовая константа скорости при температуре порога, 1/с.</param>
public sealed record ReactionConditions(
    double MinTemperatureK = 0.0,
    double MaxTemperatureK = double.PositiveInfinity,
    double MinPressureKPa = 0.0,
    string? CatalystId = null,
    double ActivationEnergyKJPerMol = 0.0,
    double MinRadiationSvPerHour = 0.0,
    bool RequiresLight = false,
    double BaseRatePerSecond = 1.0);

/// <summary>Правило химической реакции: реагенты → продукты при заданных условиях.</summary>
/// <param name="Id">Стабильный идентификатор правила.</param>
/// <param name="DisplayName">Русское описание реакции.</param>
/// <param name="Reactants">Реагенты (расходуются).</param>
/// <param name="Products">Продукты (образуются).</param>
/// <param name="Conditions">Условия и скорость.</param>
/// <param name="HeatReleaseKJPerMol">Тепловой эффект на 1 моль превращения по стехиометрии, кДж (&gt; 0 — экзотермическая, &lt; 0 — эндотермическая).</param>
/// <param name="IsExplosive">Помечена ли реакция как взрывная (для подсказок/статистики).</param>
public sealed record ReactionRule(
    string Id,
    string DisplayName,
    IReadOnlyList<ReactionTerm> Reactants,
    IReadOnlyList<ReactionTerm> Products,
    ReactionConditions Conditions,
    double HeatReleaseKJPerMol,
    bool IsExplosive = false)
{
    /// <summary>Экзотермическая ли реакция.</summary>
    public bool IsExothermic => HeatReleaseKJPerMol > 0.0;
}

/// <summary>
/// Фиксированный каталог химических реакций (горение, окисление, кислота+металл, щелочной металл+вода,
/// коррозия, разложение, взрывы, нейтрализация, фотосинтез/дыхание, синтез соединений).
/// Порядок правил является частью детерминизма движка и не должен меняться произвольно.
/// </summary>
public static class ReactionCatalog
{
    private static readonly ReactionRule[] Rules = Build();
    private static readonly Dictionary<string, ReactionRule> ById = BuildIndex();

    /// <summary>Все правила в фиксированном порядке применения.</summary>
    public static IReadOnlyList<ReactionRule> All => Rules;

    /// <summary>Число правил в каталоге.</summary>
    public static int Count => Rules.Length;

    /// <summary>Возвращает правило по id или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор правила.</param>
    public static ReactionRule? Get(string? id)
        => id is not null && ById.TryGetValue(id, out ReactionRule? rule) ? rule : null;

    /// <summary>Пытается получить правило по id.</summary>
    /// <param name="id">Идентификатор правила.</param>
    /// <param name="rule">Найденное правило или <see langword="null"/>.</param>
    public static bool TryGet(string? id, out ReactionRule? rule)
    {
        rule = null;
        if (id is not null && ById.TryGetValue(id, out ReactionRule? found))
        {
            rule = found;
            return true;
        }

        return false;
    }

    private static ReactionTerm T(string id, double coefficient) => new(id, coefficient);

    private static ReactionRule R(
        string id,
        string name,
        ReactionTerm[] reactants,
        ReactionTerm[] products,
        ReactionConditions conditions,
        double heatKJ,
        bool explosive = false)
        => new(id, name, Array.AsReadOnly(reactants), Array.AsReadOnly(products), conditions, heatKJ, explosive);

    private static ReactionRule[] Build()
    {
        var rules = new[]
        {
            R("water-formation", "Синтез воды: 2 H2 + O2 → 2 H2O",
                new[] { T("H2", 2), T("O2", 1) },
                new[] { T("H2O", 2) },
                new ReactionConditions(MinTemperatureK: 700.0, BaseRatePerSecond: 6.0, ActivationEnergyKJPerMol: 48.0),
                572.0),
            R("methane-combustion", "Горение метана: CH4 + 2 O2 → CO2 + 2 H2O",
                new[] { T("CH4", 1), T("O2", 2) },
                new[] { T("CO2", 1), T("H2O", 2) },
                new ReactionConditions(MinTemperatureK: 800.0, BaseRatePerSecond: 5.0, ActivationEnergyKJPerMol: 50.0),
                890.0),
            R("carbon-combustion", "Горение углерода: C + O2 → CO2",
                new[] { T("C", 1), T("O2", 1) },
                new[] { T("CO2", 1) },
                new ReactionConditions(MinTemperatureK: 900.0, BaseRatePerSecond: 3.0, ActivationEnergyKJPerMol: 60.0),
                394.0),
            R("magnesium-combustion", "Горение магния: 2 Mg + O2 → 2 MgO",
                new[] { T("Mg", 2), T("O2", 1) },
                new[] { T("MgO", 2) },
                new ReactionConditions(MinTemperatureK: 900.0, BaseRatePerSecond: 8.0, ActivationEnergyKJPerMol: 40.0),
                1204.0),
            R("sulfur-combustion", "Горение серы: S + O2 → SO2",
                new[] { T("S", 1), T("O2", 1) },
                new[] { T("SO2", 1) },
                new ReactionConditions(MinTemperatureK: 520.0, BaseRatePerSecond: 3.0, ActivationEnergyKJPerMol: 30.0),
                297.0),
            R("sodium-oxidation", "Окисление натрия: 4 Na + O2 → 2 Na2O",
                new[] { T("Na", 4), T("O2", 1) },
                new[] { T("Na2O", 2) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 0.2, ActivationEnergyKJPerMol: 10.0),
                416.0),
            R("copper-oxidation", "Окисление меди: 2 Cu + O2 → 2 CuO",
                new[] { T("Cu", 2), T("O2", 1) },
                new[] { T("CuO", 2) },
                new ReactionConditions(MinTemperatureK: 700.0, BaseRatePerSecond: 1.5, ActivationEnergyKJPerMol: 50.0),
                310.0),
            R("aluminum-oxidation", "Окисление алюминия: 4 Al + 3 O2 → 2 Al2O3",
                new[] { T("Al", 4), T("O2", 3) },
                new[] { T("Al2O3", 2) },
                new ReactionConditions(MinTemperatureK: 500.0, BaseRatePerSecond: 1.5, ActivationEnergyKJPerMol: 40.0),
                1676.0),
            R("iron-corrosion", "Коррозия железа: 4 Fe + 3 O2 + 6 H2O → 4 Fe(OH)3",
                new[] { T("Fe", 4), T("O2", 3), T("H2O", 6) },
                new[] { T("Fe(OH)3", 4) },
                new ReactionConditions(MinTemperatureK: 273.0, MaxTemperatureK: 400.0, BaseRatePerSecond: 0.005, ActivationEnergyKJPerMol: 20.0),
                50.0),
            R("acid-zinc", "Цинк и соляная кислота: Zn + 2 HCl → ZnCl2 + H2",
                new[] { T("Zn", 1), T("HCl", 2) },
                new[] { T("ZnCl2", 1), T("H2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 4.0, ActivationEnergyKJPerMol: 15.0),
                153.0),
            R("acid-iron", "Железо и соляная кислота: Fe + 2 HCl → FeCl2 + H2",
                new[] { T("Fe", 1), T("HCl", 2) },
                new[] { T("FeCl2", 1), T("H2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 2.5, ActivationEnergyKJPerMol: 20.0),
                87.0),
            R("acid-magnesium", "Магний и соляная кислота: Mg + 2 HCl → MgCl2 + H2",
                new[] { T("Mg", 1), T("HCl", 2) },
                new[] { T("MgCl2", 1), T("H2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 6.0, ActivationEnergyKJPerMol: 10.0),
                462.0),
            R("acid-aluminum", "Алюминий и соляная кислота: 2 Al + 6 HCl → 2 AlCl3 + 3 H2",
                new[] { T("Al", 2), T("HCl", 6) },
                new[] { T("AlCl3", 2), T("H2", 3) },
                new ReactionConditions(MinTemperatureK: 270.0, BaseRatePerSecond: 3.0, ActivationEnergyKJPerMol: 25.0),
                1050.0),
            R("sodium-water", "Натрий и вода: 2 Na + 2 H2O → 2 NaOH + H2",
                new[] { T("Na", 2), T("H2O", 2) },
                new[] { T("NaOH", 2), T("H2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 8.0, ActivationEnergyKJPerMol: 10.0),
                368.0),
            R("potassium-water", "Калий и вода: 2 K + 2 H2O → 2 KOH + H2",
                new[] { T("K", 2), T("H2O", 2) },
                new[] { T("KOH", 2), T("H2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 12.0, ActivationEnergyKJPerMol: 8.0),
                393.0),
            R("lithium-water", "Литий и вода: 2 Li + 2 H2O → 2 LiOH + H2",
                new[] { T("Li", 2), T("H2O", 2) },
                new[] { T("LiOH", 2), T("H2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 6.0, ActivationEnergyKJPerMol: 12.0),
                444.0),
            R("neutralization-hcl-naoh", "Нейтрализация: HCl + NaOH → NaCl + H2O",
                new[] { T("HCl", 1), T("NaOH", 1) },
                new[] { T("NaCl", 1), T("H2O", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 20.0, ActivationEnergyKJPerMol: 5.0),
                57.0),
            R("neutralization-h2so4-naoh", "Нейтрализация серной кислоты: H2SO4 + 2 NaOH → Na2SO4 + 2 H2O",
                new[] { T("H2SO4", 1), T("NaOH", 2) },
                new[] { T("Na2SO4", 1), T("H2O", 2) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 20.0, ActivationEnergyKJPerMol: 5.0),
                114.0),
            R("lime-slaking", "Гашение извести: CaO + H2O → Ca(OH)2",
                new[] { T("CaO", 1), T("H2O", 1) },
                new[] { T("Ca(OH)2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 5.0, ActivationEnergyKJPerMol: 10.0),
                65.0),
            R("sodium-oxide-water", "Оксид натрия и вода: Na2O + H2O → 2 NaOH",
                new[] { T("Na2O", 1), T("H2O", 1) },
                new[] { T("NaOH", 2) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 10.0, ActivationEnergyKJPerMol: 5.0),
                100.0),
            R("so2-water", "Сернистый газ и вода: SO2 + H2O → H2SO3",
                new[] { T("SO2", 1), T("H2O", 1) },
                new[] { T("H2SO3", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 4.0, ActivationEnergyKJPerMol: 5.0),
                30.0),
            R("so3-water", "Триоксид серы и вода: SO3 + H2O → H2SO4",
                new[] { T("SO3", 1), T("H2O", 1) },
                new[] { T("H2SO4", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, BaseRatePerSecond: 6.0, ActivationEnergyKJPerMol: 5.0),
                130.0),
            R("co2-water", "Растворение углекислого газа: CO2 + H2O → H2CO3",
                new[] { T("CO2", 1), T("H2O", 1) },
                new[] { T("H2CO3", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, MaxTemperatureK: 360.0, BaseRatePerSecond: 0.2, ActivationEnergyKJPerMol: 5.0),
                20.0),
            R("so2-oxidation", "Каталитическое окисление SO2: 2 SO2 + O2 → 2 SO3",
                new[] { T("SO2", 2), T("O2", 1) },
                new[] { T("SO3", 2) },
                new ReactionConditions(MinTemperatureK: 650.0, CatalystId: "V2O5", BaseRatePerSecond: 0.8, ActivationEnergyKJPerMol: 80.0),
                198.0),
            R("haber-bosch", "Синтез аммиака: N2 + 3 H2 → 2 NH3",
                new[] { T("N2", 1), T("H2", 3) },
                new[] { T("NH3", 2) },
                new ReactionConditions(MinTemperatureK: 650.0, MaxTemperatureK: 800.0, MinPressureKPa: 15000.0, CatalystId: "Fe", BaseRatePerSecond: 0.6, ActivationEnergyKJPerMol: 100.0),
                92.0),
            R("methane-synthesis", "Синтез метана: CO2 + 4 H2 → CH4 + 2 H2O",
                new[] { T("CO2", 1), T("H2", 4) },
                new[] { T("CH4", 1), T("H2O", 2) },
                new ReactionConditions(MinTemperatureK: 600.0, CatalystId: "Ni", BaseRatePerSecond: 0.5, ActivationEnergyKJPerMol: 80.0),
                165.0),
            R("water-radiolysis", "Радиолиз воды: 2 H2O → 2 H2 + O2",
                new[] { T("H2O", 2) },
                new[] { T("H2", 2), T("O2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, MinRadiationSvPerHour: 0.5, BaseRatePerSecond: 0.002),
                -572.0),
            R("water-decomposition", "Термическое разложение воды: 2 H2O → 2 H2 + O2",
                new[] { T("H2O", 2) },
                new[] { T("H2", 2), T("O2", 1) },
                new ReactionConditions(MinTemperatureK: 2200.0, BaseRatePerSecond: 0.3, ActivationEnergyKJPerMol: 250.0),
                -572.0),
            R("h2o2-decomposition", "Разложение пероксида: 2 H2O2 → 2 H2O + O2",
                new[] { T("H2O2", 2) },
                new[] { T("H2O", 2), T("O2", 1) },
                new ReactionConditions(MinTemperatureK: 250.0, CatalystId: "MnO2", BaseRatePerSecond: 3.0, ActivationEnergyKJPerMol: 30.0),
                196.0),
            R("caco3-decomposition", "Разложение карбоната кальция: CaCO3 → CaO + CO2",
                new[] { T("CaCO3", 1) },
                new[] { T("CaO", 1), T("CO2", 1) },
                new ReactionConditions(MinTemperatureK: 1170.0, BaseRatePerSecond: 0.3, ActivationEnergyKJPerMol: 180.0),
                -178.0),
            R("kclo3-decomposition", "Разложение бертолетовой соли: 2 KClO3 → 2 KCl + 3 O2",
                new[] { T("KClO3", 2) },
                new[] { T("KCl", 2), T("O2", 3) },
                new ReactionConditions(MinTemperatureK: 650.0, CatalystId: "MnO2", BaseRatePerSecond: 2.0, ActivationEnergyKJPerMol: 100.0),
                -78.0),
            R("ammonium-nitrate-decomposition", "Разложение нитрата аммония: NH4NO3 → N2O + 2 H2O",
                new[] { T("NH4NO3", 1) },
                new[] { T("N2O", 1), T("H2O", 2) },
                new ReactionConditions(MinTemperatureK: 440.0, BaseRatePerSecond: 8.0, ActivationEnergyKJPerMol: 80.0),
                36.0,
                true),
            R("sodium-azide-decomposition", "Разложение азида натрия: 2 NaN3 → 2 Na + 3 N2",
                new[] { T("NaN3", 2) },
                new[] { T("Na", 2), T("N2", 3) },
                new ReactionConditions(MinTemperatureK: 550.0, BaseRatePerSecond: 60.0, ActivationEnergyKJPerMol: 100.0),
                43.0,
                true),
            R("tnt-explosion", "Взрыв тротила: 2 TNT → 3 N2 + 5 H2O + 7 CO + 6 C + Smoke",
                new[] { T("TNT", 2) },
                new[] { T("N2", 3), T("H2O", 5), T("CO", 7), T("C", 6), T("Smoke", 1) },
                new ReactionConditions(MinTemperatureK: 460.0, BaseRatePerSecond: 200.0, ActivationEnergyKJPerMol: 60.0),
                1900.0,
                true),
            R("photosynthesis", "Фотосинтез: 6 CO2 + 6 H2O → C6H12O6 + 6 O2",
                new[] { T("CO2", 6), T("H2O", 6) },
                new[] { T("C6H12O6", 1), T("O2", 6) },
                new ReactionConditions(MinTemperatureK: 273.0, MaxTemperatureK: 330.0, BaseRatePerSecond: 0.0001, RequiresLight: true),
                -2800.0),
            R("respiration", "Дыхание: C6H12O6 + 6 O2 → 6 CO2 + 6 H2O",
                new[] { T("C6H12O6", 1), T("O2", 6) },
                new[] { T("CO2", 6), T("H2O", 6) },
                new ReactionConditions(MinTemperatureK: 280.0, MaxTemperatureK: 350.0, BaseRatePerSecond: 0.001, ActivationEnergyKJPerMol: 20.0),
                2800.0),
            R("hydrogen-chlorine", "Синтез HCl: H2 + Cl2 → 2 HCl",
                new[] { T("H2", 1), T("Cl2", 1) },
                new[] { T("HCl", 2) },
                new ReactionConditions(MinTemperatureK: 400.0, BaseRatePerSecond: 5.0, ActivationEnergyKJPerMol: 30.0),
                184.0),
            R("sodium-chlorine", "Синтез NaCl: 2 Na + Cl2 → 2 NaCl",
                new[] { T("Na", 2), T("Cl2", 1) },
                new[] { T("NaCl", 2) },
                new ReactionConditions(MinTemperatureK: 400.0, BaseRatePerSecond: 8.0, ActivationEnergyKJPerMol: 30.0),
                822.0),
        };

        Validate(rules);
        return rules;
    }

    private static void Validate(ReactionRule[] rules)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (ReactionRule rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Id) || !seen.Add(rule.Id))
            {
                throw new InvalidOperationException($"Некорректный или дублирующийся id реакции: '{rule.Id}'.");
            }

            if (rule.Reactants.Count == 0 || rule.Products.Count == 0)
            {
                throw new InvalidOperationException($"Реакция '{rule.Id}' должна иметь реагенты и продукты.");
            }

            if (!double.IsFinite(rule.HeatReleaseKJPerMol))
            {
                throw new InvalidOperationException($"Некорректный тепловой эффект реакции '{rule.Id}'.");
            }

            ValidateTerms(rule.Id, rule.Reactants, "реагент");
            ValidateTerms(rule.Id, rule.Products, "продукт");
            if (rule.Conditions.CatalystId is not null && !SubstanceCatalog.Contains(rule.Conditions.CatalystId))
            {
                throw new InvalidOperationException($"Неизвестный катализатор '{rule.Conditions.CatalystId}' в реакции '{rule.Id}'.");
            }

            if (rule.Conditions.BaseRatePerSecond <= 0.0 || !double.IsFinite(rule.Conditions.BaseRatePerSecond))
            {
                throw new InvalidOperationException($"Некорректная скорость реакции '{rule.Id}'.");
            }
        }
    }

    private static void ValidateTerms(string ruleId, IReadOnlyList<ReactionTerm> terms, string role)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (ReactionTerm term in terms)
        {
            if (!SubstanceCatalog.Contains(term.SubstanceId))
            {
                throw new InvalidOperationException($"Неизвестный {role} '{term.SubstanceId}' в реакции '{ruleId}'.");
            }

            if (!double.IsFinite(term.Coefficient) || term.Coefficient <= 0.0)
            {
                throw new InvalidOperationException($"Некорректный коэффициент {role}а в реакции '{ruleId}'.");
            }

            if (!seen.Add(term.SubstanceId))
            {
                throw new InvalidOperationException($"Дублирующийся {role} '{term.SubstanceId}' в реакции '{ruleId}'.");
            }
        }
    }

    private static Dictionary<string, ReactionRule> BuildIndex()
    {
        var index = new Dictionary<string, ReactionRule>(StringComparer.Ordinal);
        foreach (ReactionRule rule in Rules)
        {
            index.Add(rule.Id, rule);
        }

        return index;
    }
}
