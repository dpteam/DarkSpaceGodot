using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Chemistry;

/// <summary>Данные изотопа химического элемента.</summary>
/// <param name="Id">Канонический идентификатор вида «U-238».</param>
/// <param name="MassNumber">Массовое число A.</param>
/// <param name="Abundance01">Природная доля изотопа 0..1 (0 для искусственных/следовых).</param>
/// <param name="IsStable">Стабилен ли изотоп.</param>
/// <param name="HalfLifeSeconds">Период полураспада в секундах; +∞ для стабильного.</param>
/// <param name="DecayMode">Основной тип распада.</param>
/// <param name="DecayProduct">Краткое обозначение продукта распада (например, «Th-234») или пустая строка.</param>
/// <param name="DecayEnergyMeV">Энергия распада, МэВ (0 для стабильного).</param>
public sealed record IsotopeData(
    string Id,
    int MassNumber,
    double Abundance01,
    bool IsStable,
    double HalfLifeSeconds,
    DecayMode DecayMode,
    string DecayProduct,
    double DecayEnergyMeV)
{
    /// <summary>Радиоактивен ли изотоп (нестабилен).</summary>
    public bool IsRadioactive => !IsStable;

    /// <summary>Период полураспада в годах (0 для стабильного/некорректного).</summary>
    public double HalfLifeYears => IsStable || !double.IsFinite(HalfLifeSeconds) || HalfLifeSeconds <= 0.0
        ? 0.0
        : HalfLifeSeconds / 31557600.0;
}

/// <summary>Описание химического элемента периодической таблицы.</summary>
/// <param name="AtomicNumber">Зарядовое число Z (1..118).</param>
/// <param name="Symbol">Химический символ (латиница).</param>
/// <param name="RussianName">Русское название элемента.</param>
/// <param name="AtomicMass">Стандартная атомная масса, а.е.м. (для синтетических — массовое число).</param>
/// <param name="Group">Номер группы 1..18 (лантаноиды и актиноиды отнесены к группе 3).</param>
/// <param name="Period">Номер периода 1..7.</param>
/// <param name="Category">Категория элемента.</param>
/// <param name="StateAtStp">Агрегатное состояние простого вещества при нормальных условиях.</param>
/// <param name="DensityKgPerM3">Плотность при н.у., кг/м³ (для газов — при 0 °C/101.325 кПа).</param>
/// <param name="MeltingPointK">Температура плавления, К.</param>
/// <param name="BoilingPointK">Температура кипения, К.</param>
/// <param name="IsRadioactive">Нет ни одного стабильного изотопа.</param>
/// <param name="Isotopes">Природные и значимые изотопы (непустой список, детерминированный порядок).</param>
public sealed record ElementData(
    int AtomicNumber,
    string Symbol,
    string RussianName,
    double AtomicMass,
    int Group,
    int Period,
    ElementCategory Category,
    ElementStateAtStp StateAtStp,
    double DensityKgPerM3,
    double MeltingPointK,
    double BoilingPointK,
    bool IsRadioactive,
    IReadOnlyList<IsotopeData> Isotopes)
{
    /// <summary>Природные изотопы (с ненулевой природной долей).</summary>
    public IReadOnlyList<IsotopeData> NaturalIsotopes
    {
        get
        {
            var list = new List<IsotopeData>();
            for (int i = 0; i < Isotopes.Count; i++)
            {
                if (Isotopes[i].Abundance01 > 0.0)
                {
                    list.Add(Isotopes[i]);
                }
            }

            return list;
        }
    }

    /// <summary>Наиболее распространённый природный изотоп или <see langword="null"/> у чисто синтетических элементов.</summary>
    public IsotopeData? MostAbundantIsotope
    {
        get
        {
            IsotopeData? best = null;
            for (int i = 0; i < Isotopes.Count; i++)
            {
                IsotopeData isotope = Isotopes[i];
                if (best is null || isotope.Abundance01 > best.Abundance01)
                {
                    best = isotope;
                }
            }

            return best;
        }
    }

    /// <summary>Строка вида «Железо (Fe)».</summary>
    public string DisplayName => string.Create(CultureInfo.InvariantCulture, $"{RussianName} ({Symbol})");
}

/// <summary>
/// Детерминированная периодическая таблица всех 118 известных элементов с изотопами,
/// плотностью, температурами плавления/кипения и поиском.
/// </summary>
/// <remarks>
/// Данные статические, только для чтения; порядок элементов всегда по возрастанию Z.
/// Поиск выполняется культура-инвариантно (<see cref="StringComparison.OrdinalIgnoreCase"/>),
/// без обращений к системным часам, генераторам случайных чисел и хеш-кодам объектов.
/// </remarks>
public static class PeriodicTable
{
    /// <summary>Минимальный заряд ядра в таблице.</summary>
    public const int MinAtomicNumber = 1;

    /// <summary>Максимальный заряд ядра в таблице.</summary>
    public const int MaxAtomicNumber = 118;

    /// <summary>Число известных элементов в таблице.</summary>
    public const int ElementCount = 118;

    private static readonly ElementData[] Elements = Build();

    /// <summary>Все элементы в порядке возрастания атомного номера.</summary>
    public static IReadOnlyList<ElementData> All => Elements;

    /// <summary>Возвращает элемент по зарядовому числу или <see langword="null"/> вне диапазона.</summary>
    /// <param name="atomicNumber">Зарядовое число Z.</param>
    public static ElementData? GetByAtomicNumber(int atomicNumber)
        => atomicNumber >= MinAtomicNumber && atomicNumber <= MaxAtomicNumber ? Elements[atomicNumber - 1] : null;

    /// <summary>Пытается получить элемент по зарядовому числу.</summary>
    /// <param name="atomicNumber">Зарядовое число Z.</param>
    /// <param name="element">Найденный элемент или <see langword="null"/>.</param>
    public static bool TryGetByAtomicNumber(int atomicNumber, out ElementData? element)
    {
        element = GetByAtomicNumber(atomicNumber);
        return element is not null;
    }

    /// <summary>Находит элемент по химическому символу (без учёта регистра, с обрезкой пробелов).</summary>
    /// <param name="symbol">Химический символ, например «Fe».</param>
    public static ElementData? FindBySymbol(string? symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            return null;
        }

        string trimmed = symbol.Trim();
        for (int i = 0; i < Elements.Length; i++)
        {
            if (string.Equals(Elements[i].Symbol, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return Elements[i];
            }
        }

        return null;
    }

    /// <summary>Пытается найти элемент по химическому символу.</summary>
    /// <param name="symbol">Химический символ.</param>
    /// <param name="element">Найденный элемент или <see langword="null"/>.</param>
    public static bool TryFindBySymbol(string? symbol, out ElementData? element)
    {
        element = FindBySymbol(symbol);
        return element is not null;
    }

    /// <summary>Находит элемент по русскому названию (без учёта регистра, с обрезкой пробелов).</summary>
    /// <param name="russianName">Русское название, например «Железо».</param>
    public static ElementData? FindByName(string? russianName)
    {
        if (string.IsNullOrWhiteSpace(russianName))
        {
            return null;
        }

        string trimmed = russianName.Trim();
        for (int i = 0; i < Elements.Length; i++)
        {
            if (string.Equals(Elements[i].RussianName, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return Elements[i];
            }
        }

        return null;
    }

    /// <summary>Пытается найти элемент по русскому названию.</summary>
    /// <param name="russianName">Русское название.</param>
    /// <param name="element">Найденный элемент или <see langword="null"/>.</param>
    public static bool TryFindByName(string? russianName, out ElementData? element)
    {
        element = FindByName(russianName);
        return element is not null;
    }

    /// <summary>
    /// Детерминированный поиск по строке: точный Z, точный или префиксный символ, вхождение в русское
    /// название. Результаты идут в порядке возрастания Z и не содержат дублей.
    /// </summary>
    /// <param name="query">Строка запроса (может быть пустой).</param>
    public static IReadOnlyList<ElementData> Search(string? query)
    {
        var result = new List<ElementData>();
        if (string.IsNullOrWhiteSpace(query))
        {
            return result;
        }

        string trimmed = query.Trim();
        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int z)
            && z >= MinAtomicNumber
            && z <= MaxAtomicNumber)
        {
            result.Add(Elements[z - 1]);
        }

        for (int i = 0; i < Elements.Length; i++)
        {
            ElementData element = Elements[i];
            bool matches = element.Symbol.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase)
                || element.RussianName.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0;
            if (matches && !result.Contains(element))
            {
                result.Add(element);
            }
        }

        result.Sort((a, b) => a.AtomicNumber.CompareTo(b.AtomicNumber));
        return result;
    }

    /// <summary>Находит изотоп по каноническому id вида «U-235» (без учёта регистра).</summary>
    /// <param name="isotopeId">Идентификатор изотопа.</param>
    /// <param name="element">Элемент-владелец или <see langword="null"/>.</param>
    /// <param name="isotope">Найденный изотоп или <see langword="null"/>.</param>
    public static bool TryFindIsotope(string? isotopeId, out ElementData? element, out IsotopeData? isotope)
    {
        element = null;
        isotope = null;
        if (string.IsNullOrWhiteSpace(isotopeId))
        {
            return false;
        }

        string trimmed = isotopeId.Trim();
        int dash = trimmed.LastIndexOf('-');
        if (dash <= 0 || dash >= trimmed.Length - 1)
        {
            return false;
        }

        string symbol = trimmed.Substring(0, dash);
        string massPart = trimmed.Substring(dash + 1);
        if (!int.TryParse(massPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int massNumber))
        {
            return false;
        }

        ElementData? foundElement = FindBySymbol(symbol);
        if (foundElement is null)
        {
            return false;
        }

        for (int i = 0; i < foundElement.Isotopes.Count; i++)
        {
            if (foundElement.Isotopes[i].MassNumber == massNumber)
            {
                element = foundElement;
                isotope = foundElement.Isotopes[i];
                return true;
            }
        }

        return false;
    }

    /// <summary>Число периодов в таблице.</summary>
    /// <param name="atomicNumber">Зарядовое число Z.</param>
    public static int PeriodOf(int atomicNumber)
    {
        if (atomicNumber <= 2)
        {
            return 1;
        }

        if (atomicNumber <= 10)
        {
            return 2;
        }

        if (atomicNumber <= 18)
        {
            return 3;
        }

        if (atomicNumber <= 36)
        {
            return 4;
        }

        if (atomicNumber <= 54)
        {
            return 5;
        }

        if (atomicNumber <= 86)
        {
            return 6;
        }

        return 7;
    }

    /// <summary>Номер группы 1..18 (лантаноиды/актиноиды — группа 3).</summary>
    /// <param name="atomicNumber">Зарядовое число Z.</param>
    public static int GroupOf(int atomicNumber)
    {
        if (atomicNumber == 1)
        {
            return 1;
        }

        if (atomicNumber == 2)
        {
            return 18;
        }

        if (atomicNumber <= 4)
        {
            return atomicNumber - 2;
        }

        if (atomicNumber <= 10)
        {
            return atomicNumber + 8;
        }

        if (atomicNumber <= 12)
        {
            return atomicNumber - 10;
        }

        if (atomicNumber <= 18)
        {
            return atomicNumber;
        }

        if (atomicNumber <= 36)
        {
            return atomicNumber - 18;
        }

        if (atomicNumber <= 54)
        {
            return atomicNumber - 36;
        }

        if (atomicNumber <= 56)
        {
            return atomicNumber - 54;
        }

        if (atomicNumber <= 71)
        {
            return 3;
        }

        if (atomicNumber <= 86)
        {
            return atomicNumber - 68;
        }

        if (atomicNumber <= 88)
        {
            return atomicNumber - 86;
        }

        if (atomicNumber <= 103)
        {
            return 3;
        }

        return atomicNumber - 100;
    }

    private readonly record struct RawIsotope(
        int MassNumber,
        double Abundance01,
        double HalfLifeSeconds,
        DecayMode Mode,
        string Product,
        double EnergyMeV);

    private sealed record RawElement(
        string Symbol,
        string RussianName,
        double AtomicMass,
        ElementCategory Category,
        ElementStateAtStp StateAtStp,
        double DensityKgPerM3,
        double MeltingPointK,
        double BoilingPointK,
        RawIsotope[] Isotopes);

    private const double YearSeconds = 31557600.0;
    private const double DaySeconds = 86400.0;

    private static RawIsotope S(int massNumber, double abundance01)
        => new(massNumber, abundance01, double.PositiveInfinity, DecayMode.None, string.Empty, 0.0);

    private static RawIsotope R(
        int massNumber,
        double abundance01,
        double halfLifeSeconds,
        DecayMode mode,
        string product,
        double energyMeV)
        => new(massNumber, abundance01, halfLifeSeconds, mode, product, energyMeV);

    private static ElementData[] Build()
    {
        RawElement[] raw =
        {
            new("H", "Водород", 1.008, ElementCategory.ReactiveNonmetal, ElementStateAtStp.Gas, 0.08988, 13.99, 20.271,
                new[] { S(1, 0.999885), S(2, 0.000115), R(3, 0.0, 12.32 * YearSeconds, DecayMode.BetaMinus, "He-3", 0.0186) }),
            new("He", "Гелий", 4.002602, ElementCategory.NobleGas, ElementStateAtStp.Gas, 0.1785, 0.95, 4.222,
                new[] { S(3, 0.000134), S(4, 0.999866) }),
            new("Li", "Литий", 6.94, ElementCategory.AlkaliMetal, ElementStateAtStp.Solid, 534.0, 453.65, 1603.0,
                new[] { S(6, 0.0759), S(7, 0.9241) }),
            new("Be", "Бериллий", 9.0121831, ElementCategory.AlkalineEarthMetal, ElementStateAtStp.Solid, 1850.0, 1560.0, 2742.0,
                new[] { S(9, 1.0) }),
            new("B", "Бор", 10.81, ElementCategory.Metalloid, ElementStateAtStp.Solid, 2340.0, 2349.0, 4200.0,
                new[] { S(10, 0.199), S(11, 0.801) }),
            new("C", "Углерод", 12.011, ElementCategory.ReactiveNonmetal, ElementStateAtStp.Solid, 2260.0, 3823.0, 4098.0,
                new[] { S(12, 0.9893), S(13, 0.0107), R(14, 0.0, 5730.0 * YearSeconds, DecayMode.BetaMinus, "N-14", 0.156) }),
            new("N", "Азот", 14.007, ElementCategory.ReactiveNonmetal, ElementStateAtStp.Gas, 1.251, 63.15, 77.355,
                new[] { S(14, 0.99636), S(15, 0.00364), R(16, 0.0, 7.13, DecayMode.BetaMinus, "O-16", 10.419) }),
            new("O", "Кислород", 15.999, ElementCategory.ReactiveNonmetal, ElementStateAtStp.Gas, 1.429, 54.36, 90.188,
                new[] { S(16, 0.99757), S(17, 0.00038), S(18, 0.00205) }),
            new("F", "Фтор", 18.998403163, ElementCategory.Halogen, ElementStateAtStp.Gas, 1.696, 53.48, 85.03,
                new[] { S(19, 1.0) }),
            new("Ne", "Неон", 20.1797, ElementCategory.NobleGas, ElementStateAtStp.Gas, 0.9002, 24.56, 27.104,
                new[] { S(20, 0.9048), S(21, 0.0027), S(22, 0.0925) }),
            new("Na", "Натрий", 22.98976928, ElementCategory.AlkaliMetal, ElementStateAtStp.Solid, 968.0, 370.944, 1156.09,
                new[] { S(23, 1.0), R(24, 0.0, 14.997 * 3600.0, DecayMode.BetaMinus, "Mg-24", 5.515) }),
            new("Mg", "Магний", 24.305, ElementCategory.AlkalineEarthMetal, ElementStateAtStp.Solid, 1738.0, 923.0, 1363.0,
                new[] { S(24, 0.7899), S(25, 0.1000), S(26, 0.1101) }),
            new("Al", "Алюминий", 26.9815385, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 2700.0, 933.47, 2743.0,
                new[] { S(27, 1.0) }),
            new("Si", "Кремний", 28.085, ElementCategory.Metalloid, ElementStateAtStp.Solid, 2329.0, 1687.0, 3538.0,
                new[] { S(28, 0.92223), S(29, 0.04685), S(30, 0.03092) }),
            new("P", "Фосфор", 30.973761998, ElementCategory.ReactiveNonmetal, ElementStateAtStp.Solid, 1823.0, 317.3, 553.7,
                new[] { S(31, 1.0), R(32, 0.0, 14.268 * DaySeconds, DecayMode.BetaMinus, "S-32", 1.71) }),
            new("S", "Сера", 32.06, ElementCategory.ReactiveNonmetal, ElementStateAtStp.Solid, 2070.0, 388.36, 717.8,
                new[] { S(32, 0.9499), S(33, 0.0075), S(34, 0.0425), S(36, 0.0001) }),
            new("Cl", "Хлор", 35.45, ElementCategory.Halogen, ElementStateAtStp.Gas, 3.2, 171.6, 239.11,
                new[] { S(35, 0.7576), S(37, 0.2424) }),
            new("Ar", "Аргон", 39.948, ElementCategory.NobleGas, ElementStateAtStp.Gas, 1.784, 83.81, 87.302,
                new[] { S(36, 0.003336), S(38, 0.000629), S(40, 0.996035) }),
            new("K", "Калий", 39.0983, ElementCategory.AlkaliMetal, ElementStateAtStp.Solid, 862.0, 336.7, 1032.0,
                new[] { S(39, 0.932581), R(40, 0.000117, 1.248e9 * YearSeconds, DecayMode.BetaMinus, "Ca-40", 1.311), S(41, 0.067302) }),
            new("Ca", "Кальций", 40.078, ElementCategory.AlkalineEarthMetal, ElementStateAtStp.Solid, 1550.0, 1115.0, 1757.0,
                new[] { S(40, 0.96941), S(42, 0.00647), S(43, 0.00135), S(44, 0.02086), S(46, 0.00004), S(48, 0.00187) }),
            new("Sc", "Скандий", 44.955908, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 2989.0, 1814.0, 3109.0,
                new[] { S(45, 1.0) }),
            new("Ti", "Титан", 47.867, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 4507.0, 1941.0, 3560.0,
                new[] { S(46, 0.0825), S(47, 0.0744), S(48, 0.7372), S(49, 0.0541), S(50, 0.0518) }),
            new("V", "Ванадий", 50.9415, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 6110.0, 2183.0, 3680.0,
                new[] { R(50, 0.0025, 2.7e17 * YearSeconds, DecayMode.ElectronCapture, "Ti-50", 2.208), S(51, 0.9975) }),
            new("Cr", "Хром", 51.9961, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 7140.0, 2180.0, 2944.0,
                new[] { S(50, 0.04345), S(52, 0.83789), S(53, 0.09501), S(54, 0.02365) }),
            new("Mn", "Марганец", 54.938044, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 7470.0, 1519.0, 2334.0,
                new[] { S(55, 1.0) }),
            new("Fe", "Железо", 55.845, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 7874.0, 1811.0, 3134.0,
                new[] { S(54, 0.05845), S(56, 0.91754), S(57, 0.02119), S(58, 0.00282) }),
            new("Co", "Кобальт", 58.933194, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 8900.0, 1768.0, 3200.0,
                new[] { S(59, 1.0), R(60, 0.0, 5.2714 * YearSeconds, DecayMode.BetaMinus, "Ni-60", 2.824) }),
            new("Ni", "Никель", 58.6934, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 8908.0, 1728.0, 3003.0,
                new[] { S(58, 0.68077), S(60, 0.26223), S(61, 0.011399), S(62, 0.036346), S(64, 0.009255) }),
            new("Cu", "Медь", 63.546, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 8960.0, 1357.77, 2835.0,
                new[] { S(63, 0.6915), S(65, 0.3085), R(64, 0.0, 12.701 * 3600.0, DecayMode.BetaPlus, "Ni-64", 1.675) }),
            new("Zn", "Цинк", 65.38, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 7140.0, 692.68, 1180.0,
                new[] { S(64, 0.4917), S(66, 0.2773), S(67, 0.0404), S(68, 0.1845), S(70, 0.0061) }),
            new("Ga", "Галлий", 69.723, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 5910.0, 302.9146, 2673.0,
                new[] { S(69, 0.60108), S(71, 0.39892) }),
            new("Ge", "Германий", 72.630, ElementCategory.Metalloid, ElementStateAtStp.Solid, 5323.0, 1211.4, 3106.0,
                new[] { S(70, 0.2057), S(72, 0.2745), S(73, 0.0775), S(74, 0.3650), S(76, 0.0773) }),
            new("As", "Мышьяк", 74.921595, ElementCategory.Metalloid, ElementStateAtStp.Solid, 5727.0, 1090.0, 887.0,
                new[] { S(75, 1.0) }),
            new("Se", "Селен", 78.971, ElementCategory.ReactiveNonmetal, ElementStateAtStp.Solid, 4819.0, 494.0, 958.0,
                new[] { S(74, 0.0089), S(76, 0.0937), S(77, 0.0763), S(78, 0.2377), S(80, 0.4961), S(82, 0.0873) }),
            new("Br", "Бром", 79.904, ElementCategory.Halogen, ElementStateAtStp.Liquid, 3102.0, 265.8, 332.0,
                new[] { S(79, 0.5069), S(81, 0.4931) }),
            new("Kr", "Криптон", 83.798, ElementCategory.NobleGas, ElementStateAtStp.Gas, 3.749, 115.78, 119.93,
                new[] { S(78, 0.00355), S(80, 0.02286), S(82, 0.11593), S(83, 0.11500), S(84, 0.56987), S(86, 0.17279) }),
            new("Rb", "Рубидий", 85.4678, ElementCategory.AlkaliMetal, ElementStateAtStp.Solid, 1532.0, 312.45, 961.0,
                new[] { S(85, 0.7217), R(87, 0.2783, 4.923e10 * YearSeconds, DecayMode.BetaMinus, "Sr-87", 0.282) }),
            new("Sr", "Стронций", 87.62, ElementCategory.AlkalineEarthMetal, ElementStateAtStp.Solid, 2640.0, 1050.0, 1650.0,
                new[] { S(84, 0.0056), S(86, 0.0986), S(87, 0.0700), S(88, 0.8258), R(90, 0.0, 28.79 * YearSeconds, DecayMode.BetaMinus, "Y-90", 0.546) }),
            new("Y", "Иттрий", 88.90584, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 4472.0, 1799.0, 3203.0,
                new[] { S(89, 1.0), R(90, 0.0, 64.0 * 3600.0, DecayMode.BetaMinus, "Zr-90", 2.28) }),
            new("Zr", "Цирконий", 91.224, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 6511.0, 2128.0, 4671.0,
                new[] { S(90, 0.5145), S(91, 0.1122), S(92, 0.1715), S(94, 0.1738), S(96, 0.0280) }),
            new("Nb", "Ниобий", 92.90637, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 8570.0, 2750.0, 5017.0,
                new[] { S(93, 1.0) }),
            new("Mo", "Молибден", 95.95, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 10280.0, 2896.0, 4912.0,
                new[] { S(92, 0.1484), S(94, 0.0925), S(95, 0.1592), S(96, 0.1668), S(97, 0.0955), S(98, 0.2413), S(100, 0.0963) }),
            new("Tc", "Технеций", 98.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 11500.0, 2430.0, 4538.0,
                new[] { R(98, 0.0, 4.2e6 * YearSeconds, DecayMode.BetaMinus, "Ru-98", 1.796), R(99, 0.0, 2.111e5 * YearSeconds, DecayMode.BetaMinus, "Ru-99", 0.294) }),
            new("Ru", "Рутений", 101.07, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 12370.0, 2607.0, 4423.0,
                new[] { S(96, 0.0554), S(98, 0.0187), S(99, 0.1276), S(100, 0.1260), S(101, 0.1706), S(102, 0.3155), S(104, 0.1862) }),
            new("Rh", "Родий", 102.90550, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 12450.0, 2237.0, 3968.0,
                new[] { S(103, 1.0) }),
            new("Pd", "Палладий", 106.42, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 12023.0, 1828.05, 3236.0,
                new[] { S(102, 0.0102), S(104, 0.1114), S(105, 0.2233), S(106, 0.2733), S(108, 0.2646), S(110, 0.1172) }),
            new("Ag", "Серебро", 107.8682, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 10490.0, 1234.93, 2435.0,
                new[] { S(107, 0.51839), S(109, 0.48161) }),
            new("Cd", "Кадмий", 112.414, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 8650.0, 594.22, 1040.0,
                new[] { S(106, 0.0125), S(108, 0.0089), S(110, 0.1249), S(111, 0.1280), S(112, 0.2413), S(113, 0.1222), S(114, 0.2873), S(116, 0.0749) }),
            new("In", "Индий", 114.818, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 7310.0, 429.7485, 2345.0,
                new[] { S(113, 0.0429), R(115, 0.9571, 4.41e14 * YearSeconds, DecayMode.BetaMinus, "Sn-115", 0.497) }),
            new("Sn", "Олово", 118.710, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 7310.0, 505.08, 2875.0,
                new[] { S(112, 0.0097), S(114, 0.0066), S(115, 0.0034), S(116, 0.1454), S(117, 0.0768), S(118, 0.2422), S(119, 0.0859), S(120, 0.3258), S(122, 0.0463), S(124, 0.0579) }),
            new("Sb", "Сурьма", 121.760, ElementCategory.Metalloid, ElementStateAtStp.Solid, 6697.0, 903.78, 1908.0,
                new[] { S(121, 0.5721), S(123, 0.4279) }),
            new("Te", "Теллур", 127.60, ElementCategory.Metalloid, ElementStateAtStp.Solid, 6240.0, 722.66, 1261.0,
                new[] { S(120, 0.0009), S(122, 0.0255), S(123, 0.0089), S(124, 0.0474), S(125, 0.0707), S(126, 0.1884), S(128, 0.3174), S(130, 0.3408) }),
            new("I", "Иод", 126.90447, ElementCategory.Halogen, ElementStateAtStp.Solid, 4940.0, 386.85, 457.4,
                new[] { S(127, 1.0), R(131, 0.0, 8.0207 * DaySeconds, DecayMode.BetaMinus, "Xe-131", 0.606) }),
            new("Xe", "Ксенон", 131.293, ElementCategory.NobleGas, ElementStateAtStp.Gas, 5.894, 161.4, 165.051,
                new[] { S(124, 0.000952), S(126, 0.00089), S(128, 0.019102), S(129, 0.264006), S(130, 0.04071), S(131, 0.212324), S(132, 0.269086), S(134, 0.104357), S(136, 0.088573) }),
            new("Cs", "Цезий", 132.90545196, ElementCategory.AlkaliMetal, ElementStateAtStp.Solid, 1873.0, 301.7, 944.0,
                new[] { S(133, 1.0), R(137, 0.0, 30.17 * YearSeconds, DecayMode.BetaMinus, "Ba-137", 1.176) }),
            new("Ba", "Барий", 137.327, ElementCategory.AlkalineEarthMetal, ElementStateAtStp.Solid, 3510.0, 1000.0, 2118.0,
                new[] { S(130, 0.00106), S(132, 0.00101), S(134, 0.02417), S(135, 0.06592), S(136, 0.07854), S(137, 0.11232), S(138, 0.71698) }),
            new("La", "Лантан", 138.90547, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 6146.0, 1193.0, 3737.0,
                new[] { R(138, 0.00009, 1.02e11 * YearSeconds, DecayMode.ElectronCapture, "Ba-138", 1.737), S(139, 0.99911) }),
            new("Ce", "Церий", 140.116, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 6770.0, 1068.0, 3716.0,
                new[] { S(136, 0.00185), S(138, 0.00251), S(140, 0.88450), S(142, 0.11114) }),
            new("Pr", "Празеодим", 140.90766, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 6640.0, 1208.0, 3403.0,
                new[] { S(141, 1.0) }),
            new("Nd", "Неодим", 144.242, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 7010.0, 1297.0, 3347.0,
                new[] { S(142, 0.27152), S(143, 0.12174), S(144, 0.23798), S(145, 0.08293), S(146, 0.17189), S(148, 0.05756), S(150, 0.05638) }),
            new("Pm", "Прометий", 145.0, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 7264.0, 1315.0, 3273.0,
                new[] { R(145, 0.0, 17.7 * YearSeconds, DecayMode.ElectronCapture, "Nd-145", 0.163), R(147, 0.0, 2.6234 * YearSeconds, DecayMode.BetaMinus, "Sm-147", 0.224) }),
            new("Sm", "Самарий", 150.36, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 7352.0, 1345.0, 2067.0,
                new[] { S(144, 0.0307), R(147, 0.1499, 1.06e11 * YearSeconds, DecayMode.Alpha, "Nd-143", 2.311), S(148, 0.1124), S(149, 0.1382), S(150, 0.0738), S(152, 0.2674), S(154, 0.2276) }),
            new("Eu", "Европий", 151.964, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 5244.0, 1099.0, 1802.0,
                new[] { S(151, 0.4781), S(153, 0.5219) }),
            new("Gd", "Гадолиний", 157.25, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 7901.0, 1585.0, 3546.0,
                new[] { S(152, 0.0020), S(154, 0.0218), S(155, 0.1480), S(156, 0.2047), S(157, 0.1565), S(158, 0.2484), S(160, 0.2186) }),
            new("Tb", "Тербий", 158.92535, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 8219.0, 1629.0, 3503.0,
                new[] { S(159, 1.0) }),
            new("Dy", "Диспрозий", 162.500, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 8551.0, 1680.0, 2840.0,
                new[] { S(156, 0.00056), S(158, 0.00095), S(160, 0.02329), S(161, 0.18889), S(162, 0.25475), S(163, 0.24896), S(164, 0.2826) }),
            new("Ho", "Гольмий", 164.93033, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 8795.0, 1734.0, 2993.0,
                new[] { S(165, 1.0) }),
            new("Er", "Эрбий", 167.259, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 9066.0, 1802.0, 3141.0,
                new[] { S(162, 0.00139), S(164, 0.01601), S(166, 0.33503), S(167, 0.22869), S(168, 0.26978), S(170, 0.14910) }),
            new("Tm", "Тулий", 168.93422, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 9321.0, 1818.0, 2223.0,
                new[] { S(169, 1.0) }),
            new("Yb", "Иттербий", 173.045, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 6890.0, 1097.0, 1469.0,
                new[] { S(168, 0.00123), S(170, 0.02982), S(171, 0.1409), S(172, 0.2168), S(173, 0.16103), S(174, 0.32026), S(176, 0.12996) }),
            new("Lu", "Лютеций", 174.9668, ElementCategory.Lanthanide, ElementStateAtStp.Solid, 9841.0, 1925.0, 3675.0,
                new[] { S(175, 0.97401), R(176, 0.02599, 3.76e10 * YearSeconds, DecayMode.BetaMinus, "Hf-176", 1.193) }),
            new("Hf", "Гафний", 178.49, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 13310.0, 2506.0, 4876.0,
                new[] { S(174, 0.0016), S(176, 0.0526), S(177, 0.1860), S(178, 0.2728), S(179, 0.1362), S(180, 0.3508) }),
            new("Ta", "Тантал", 180.94788, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 16650.0, 3290.0, 5731.0,
                new[] { S(180, 0.00012), S(181, 0.99988) }),
            new("W", "Вольфрам", 183.84, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 19300.0, 3695.0, 6203.0,
                new[] { S(180, 0.0012), S(182, 0.2650), S(183, 0.1431), S(184, 0.3064), S(186, 0.2843) }),
            new("Re", "Рений", 186.207, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 21020.0, 3459.0, 5869.0,
                new[] { S(185, 0.3740), R(187, 0.6260, 4.12e10 * YearSeconds, DecayMode.BetaMinus, "Os-187", 0.0026) }),
            new("Os", "Осмий", 190.23, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 22590.0, 3306.0, 5285.0,
                new[] { S(184, 0.0002), S(186, 0.0159), S(187, 0.0196), S(188, 0.1324), S(189, 0.1615), S(190, 0.2626), S(192, 0.4078) }),
            new("Ir", "Иридий", 192.217, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 22560.0, 2719.0, 4403.0,
                new[] { S(191, 0.373), S(193, 0.627) }),
            new("Pt", "Платина", 195.084, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 21450.0, 2041.4, 4098.0,
                new[] { S(190, 0.00012), S(192, 0.00782), S(194, 0.32864), S(195, 0.33775), S(196, 0.25211), S(198, 0.07356) }),
            new("Au", "Золото", 196.966569, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 19300.0, 1337.33, 3243.0,
                new[] { S(197, 1.0), R(198, 0.0, 2.695 * DaySeconds, DecayMode.BetaMinus, "Hg-198", 1.372) }),
            new("Hg", "Ртуть", 200.592, ElementCategory.TransitionMetal, ElementStateAtStp.Liquid, 13534.0, 234.321, 629.88,
                new[] { S(196, 0.0015), S(198, 0.0997), S(199, 0.1687), S(200, 0.2310), S(201, 0.1318), S(202, 0.2986), S(204, 0.0687) }),
            new("Tl", "Таллий", 204.38, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 11850.0, 577.0, 1746.0,
                new[] { S(203, 0.2952), S(205, 0.7048) }),
            new("Pb", "Свинец", 207.2, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 11340.0, 600.61, 2022.0,
                new[] { S(204, 0.014), S(206, 0.241), S(207, 0.221), S(208, 0.524), R(210, 0.0, 22.3 * YearSeconds, DecayMode.BetaMinus, "Bi-210", 0.064) }),
            new("Bi", "Висмут", 208.98040, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 9780.0, 544.7, 1837.0,
                new[] { R(209, 1.0, 2.01e19 * YearSeconds, DecayMode.Alpha, "Tl-205", 3.137) }),
            new("Po", "Полоний", 209.0, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 9196.0, 527.0, 1235.0,
                new[] { R(209, 0.0, 125.0 * YearSeconds, DecayMode.Alpha, "Pb-205", 4.979), R(210, 0.0, 138.376 * DaySeconds, DecayMode.Alpha, "Pb-206", 5.304) }),
            new("At", "Астат", 210.0, ElementCategory.Halogen, ElementStateAtStp.Solid, 7000.0, 575.0, 610.0,
                new[] { R(210, 0.0, 8.1 * 3600.0, DecayMode.Alpha, "Bi-206", 5.631), R(211, 0.0, 7.21 * 3600.0, DecayMode.ElectronCapture, "Po-211", 0.786) }),
            new("Rn", "Радон", 222.0, ElementCategory.NobleGas, ElementStateAtStp.Gas, 9.73, 202.0, 211.5,
                new[] { R(222, 0.0, 3.8235 * DaySeconds, DecayMode.Alpha, "Po-218", 5.590) }),
            new("Fr", "Франций", 223.0, ElementCategory.AlkaliMetal, ElementStateAtStp.Solid, 1870.0, 300.0, 950.0,
                new[] { R(223, 0.0, 22.0 * 60.0, DecayMode.BetaMinus, "Ra-223", 1.149) }),
            new("Ra", "Радий", 226.0, ElementCategory.AlkalineEarthMetal, ElementStateAtStp.Solid, 5500.0, 973.0, 2010.0,
                new[] { R(226, 0.0, 1600.0 * YearSeconds, DecayMode.Alpha, "Rn-222", 4.871), R(228, 0.0, 5.75 * YearSeconds, DecayMode.BetaMinus, "Ac-228", 0.046) }),
            new("Ac", "Актиний", 227.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 10070.0, 1323.0, 3471.0,
                new[] { R(227, 0.0, 21.772 * YearSeconds, DecayMode.BetaMinus, "Th-227", 0.045) }),
            new("Th", "Торий", 232.0377, ElementCategory.Actinide, ElementStateAtStp.Solid, 11720.0, 2115.0, 5061.0,
                new[] { R(230, 0.0, 75380.0 * YearSeconds, DecayMode.Alpha, "Ra-226", 4.770), R(232, 1.0, 1.405e10 * YearSeconds, DecayMode.Alpha, "Ra-228", 4.083) }),
            new("Pa", "Протактиний", 231.03588, ElementCategory.Actinide, ElementStateAtStp.Solid, 15370.0, 1841.0, 4300.0,
                new[] { R(231, 1.0, 3.276e4 * YearSeconds, DecayMode.Alpha, "Ac-227", 5.149) }),
            new("U", "Уран", 238.02891, ElementCategory.Actinide, ElementStateAtStp.Solid, 19050.0, 1405.3, 4404.0,
                new[] { R(234, 0.000054, 2.455e5 * YearSeconds, DecayMode.Alpha, "Th-230", 4.859), R(235, 0.007204, 7.04e8 * YearSeconds, DecayMode.Alpha, "Th-231", 4.678), R(238, 0.992742, 4.468e9 * YearSeconds, DecayMode.Alpha, "Th-234", 4.270) }),
            new("Np", "Нептуний", 237.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 20450.0, 917.0, 4273.0,
                new[] { R(237, 0.0, 2.144e6 * YearSeconds, DecayMode.Alpha, "Pa-233", 4.959) }),
            new("Pu", "Плутоний", 244.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 19816.0, 912.5, 3501.0,
                new[] { R(238, 0.0, 87.7 * YearSeconds, DecayMode.Alpha, "U-234", 5.593), R(239, 0.0, 24110.0 * YearSeconds, DecayMode.Alpha, "U-235", 5.245), R(240, 0.0, 6561.0 * YearSeconds, DecayMode.Alpha, "U-236", 5.256), R(241, 0.0, 14.329 * YearSeconds, DecayMode.BetaMinus, "Am-241", 0.021) }),
            new("Am", "Америций", 243.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 13670.0, 1449.0, 2880.0,
                new[] { R(241, 0.0, 432.2 * YearSeconds, DecayMode.Alpha, "Np-237", 5.637) }),
            new("Cm", "Кюрий", 247.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 13510.0, 1613.0, 3383.0,
                new[] { R(244, 0.0, 18.1 * YearSeconds, DecayMode.Alpha, "Pu-240", 5.902), R(245, 0.0, 8500.0 * YearSeconds, DecayMode.Alpha, "Pu-241", 5.623) }),
            new("Bk", "Берклий", 247.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 14780.0, 1259.0, 2900.0,
                new[] { R(247, 0.0, 1380.0 * YearSeconds, DecayMode.Alpha, "Am-243", 5.889), R(249, 0.0, 330.0 * DaySeconds, DecayMode.BetaMinus, "Cf-249", 0.125) }),
            new("Cf", "Калифорний", 251.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 15100.0, 1173.0, 1743.0,
                new[] { R(251, 0.0, 898.0 * YearSeconds, DecayMode.Alpha, "Cm-247", 6.176), R(252, 0.0, 2.645 * YearSeconds, DecayMode.Alpha, "Cm-248", 6.217) }),
            new("Es", "Эйнштейний", 252.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 8840.0, 1133.0, 1269.0,
                new[] { R(252, 0.0, 471.7 * DaySeconds, DecayMode.Alpha, "Bk-248", 6.803), R(253, 0.0, 20.47 * DaySeconds, DecayMode.Alpha, "Bk-249", 6.739) }),
            new("Fm", "Фермий", 257.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 9700.0, 1800.0, 2900.0,
                new[] { R(257, 0.0, 100.5 * DaySeconds, DecayMode.Alpha, "Cf-253", 6.524) }),
            new("Md", "Менделевий", 258.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 10300.0, 1100.0, 2600.0,
                new[] { R(258, 0.0, 51.5 * DaySeconds, DecayMode.Alpha, "Es-254", 6.733) }),
            new("No", "Нобелий", 259.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 9900.0, 1100.0, 2900.0,
                new[] { R(259, 0.0, 58.0 * 60.0, DecayMode.Alpha, "Fm-255", 6.902) }),
            new("Lr", "Лоуренсий", 266.0, ElementCategory.Actinide, ElementStateAtStp.Solid, 15500.0, 1900.0, 3900.0,
                new[] { R(266, 0.0, 11.0 * 3600.0, DecayMode.Alpha, "Md-262", 8.78) }),
            new("Rf", "Резерфордий", 267.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 23200.0, 2400.0, 5800.0,
                new[] { R(267, 0.0, 1.3 * 3600.0, DecayMode.Alpha, "No-263", 8.20) }),
            new("Db", "Дубний", 268.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 29300.0, 2420.0, 6000.0,
                new[] { R(268, 0.0, 28.0 * 3600.0, DecayMode.SpontaneousFission, "fission", 0.0) }),
            new("Sg", "Сиборгий", 269.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 35000.0, 2500.0, 6200.0,
                new[] { R(269, 0.0, 14.0 * 60.0, DecayMode.Alpha, "Rf-265", 8.90) }),
            new("Bh", "Борий", 270.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 37100.0, 2600.0, 6300.0,
                new[] { R(270, 0.0, 60.0, DecayMode.Alpha, "Db-266", 9.00) }),
            new("Hs", "Хассий", 269.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 41000.0, 2700.0, 6400.0,
                new[] { R(269, 0.0, 16.0, DecayMode.Alpha, "Sg-265", 9.20) }),
            new("Mt", "Мейтнерий", 278.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 37400.0, 2800.0, 6500.0,
                new[] { R(278, 0.0, 4.0, DecayMode.Alpha, "Bh-274", 9.60) }),
            new("Ds", "Дармштадтий", 281.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 34800.0, 2900.0, 6600.0,
                new[] { R(281, 0.0, 14.0, DecayMode.SpontaneousFission, "fission", 0.0) }),
            new("Rg", "Рентгений", 282.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 28800.0, 3000.0, 6700.0,
                new[] { R(282, 0.0, 100.0, DecayMode.Alpha, "Mt-278", 9.60) }),
            new("Cn", "Коперниций", 285.0, ElementCategory.TransitionMetal, ElementStateAtStp.Solid, 23700.0, 283.0, 340.0,
                new[] { R(285, 0.0, 28.0, DecayMode.Alpha, "Ds-281", 9.60) }),
            new("Nh", "Нихоний", 286.0, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 16000.0, 700.0, 1400.0,
                new[] { R(286, 0.0, 20.0, DecayMode.Alpha, "Rg-282", 9.80) }),
            new("Fl", "Флеровий", 289.0, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 14000.0, 200.0, 380.0,
                new[] { R(289, 0.0, 1.9, DecayMode.Alpha, "Cn-285", 10.20) }),
            new("Mc", "Московий", 290.0, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 13500.0, 700.0, 1400.0,
                new[] { R(290, 0.0, 0.65, DecayMode.Alpha, "Nh-286", 10.40) }),
            new("Lv", "Ливерморий", 293.0, ElementCategory.PostTransitionMetal, ElementStateAtStp.Solid, 12900.0, 700.0, 1100.0,
                new[] { R(293, 0.0, 0.057, DecayMode.Alpha, "Mc-289", 10.60) }),
            new("Ts", "Теннессин", 294.0, ElementCategory.Halogen, ElementStateAtStp.Solid, 7200.0, 700.0, 900.0,
                new[] { R(294, 0.0, 0.051, DecayMode.Alpha, "Mc-290", 10.80) }),
            new("Og", "Оганесон", 294.0, ElementCategory.NobleGas, ElementStateAtStp.Solid, 5000.0, 325.0, 450.0,
                new[] { R(294, 0.0, 0.0007, DecayMode.Alpha, "Lv-290", 11.80) }),
        };

        if (raw.Length != ElementCount)
        {
            throw new InvalidOperationException("Периодическая таблица должна содержать 118 элементов.");
        }

        var result = new ElementData[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            RawElement item = raw[i];
            int z = i + 1;
            var isotopes = new IsotopeData[item.Isotopes.Length];
            bool hasStable = false;
            for (int j = 0; j < item.Isotopes.Length; j++)
            {
                RawIsotope iso = item.Isotopes[j];
                bool stable = iso.Mode == DecayMode.None;
                hasStable |= stable;
                isotopes[j] = new IsotopeData(
                    string.Create(CultureInfo.InvariantCulture, $"{item.Symbol}-{iso.MassNumber}"),
                    iso.MassNumber,
                    iso.Abundance01,
                    stable,
                    iso.HalfLifeSeconds,
                    iso.Mode,
                    iso.Product,
                    iso.EnergyMeV);
                if (!stable && (!double.IsFinite(iso.HalfLifeSeconds) || iso.HalfLifeSeconds <= 0.0))
                {
                    throw new InvalidOperationException("Некорректный период полураспада изотопа.");
                }
            }

            result[i] = new ElementData(
                z,
                item.Symbol,
                item.RussianName,
                item.AtomicMass,
                GroupOf(z),
                PeriodOf(z),
                item.Category,
                item.StateAtStp,
                item.DensityKgPerM3,
                item.MeltingPointK,
                item.BoilingPointK,
                !hasStable,
                Array.AsReadOnly(isotopes));
        }

        return result;
    }
}
