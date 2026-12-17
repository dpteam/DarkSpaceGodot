namespace DarkSpace.Core.MathCore;

/// <summary>
/// Каталог математических констант Dark Space с поиском по идентификатору, имени и тегу.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — обычные данные в сборке, без чтения файлов во время игры. Версия каталога
/// (<see cref="CatalogVersion"/>) входит в сохраняемое состояние и в производные сиды: при
/// изменении набора констант старые головоломки/коэффициенты нужно мигрировать.
/// </para>
/// <para>
/// Все значения сравниваются с абсолютным допуском из <see cref="MathConstantDefinition.Tolerance"/>.
/// Идентификаторы сравниваются без учёта регистра, но канонический вид — нижний kebab-case.
/// </para>
/// </remarks>
public static class MathConstantCatalog
{
    /// <summary>Версия набора констант.</summary>
    public const int CatalogVersion = 1;

    private static readonly MathConstantDefinition[] Definitions =
    {
        new(
            "pi",
            "π",
            "Число пи",
            MathConstants.Pi,
            1.0e-15,
            MathConstantTag.Geometry | MathConstantTag.Transcendental | MathConstantTag.Generation
                | MathConstantTag.Audio | MathConstantTag.Puzzle,
            "Отношение длины окружности к её диаметру; предел периметров вписанных многоугольников.",
            new[] { "пи", "число пи", "3.14", "circle", "окружность" }),
        new(
            "e",
            "e",
            "Основание натурального логарифма",
            MathConstants.E,
            1.0e-15,
            MathConstantTag.Transcendental | MathConstantTag.Growth | MathConstantTag.Generation,
            "Предел (1 + 1/n)^n; сумма обратных факториалов; база экспоненциального роста.",
            new[] { "эйлер", "euler", "экспонента", "2.718" }),
        new(
            "phi",
            "φ",
            "Золотое сечение",
            MathConstants.Phi,
            1.0e-15,
            MathConstantTag.Geometry | MathConstantTag.Growth | MathConstantTag.Generation
                | MathConstantTag.Puzzle,
            "Положительный корень x² = x + 1; предел отношения соседних чисел Фибоначчи.",
            new[] { "золотое сечение", "golden ratio", "фи", "1.618" }),
        new(
            "supergolden",
            "ψ",
            "Сверхзолотое сечение",
            MathConstants.SuperGolden,
            1.0e-15,
            MathConstantTag.Geometry | MathConstantTag.Growth | MathConstantTag.Generation,
            "Действительный корень x³ = x² + 1; используется для несоизмеримых радиальных шагов.",
            new[] { "сверхзолотое", "supergolden", "psi", "1.465" }),
        new(
            "plastic",
            "ρ",
            "Пластическое число",
            MathConstants.Plastic,
            1.0e-15,
            MathConstantTag.Geometry | MathConstantTag.Growth | MathConstantTag.Puzzle,
            "Действительный корень x³ = x + 1; минимальное число Падована, предел отношений последовательности.",
            new[] { "пластическое", "plastic", "padovan", "1.324" }),
        new(
            "feigenbaum-delta",
            "δ",
            "Первая постоянная Фейгенбаума",
            MathConstants.FeigenbaumDelta,
            1.0e-15,
            MathConstantTag.Chaos | MathConstantTag.Growth | MathConstantTag.Puzzle,
            "Предел отношения длин соседних интервалов бифуркаций логистического отображения.",
            new[] { "фейгенбаум", "feigenbaum", "дельта", "4.669" }),
        new(
            "feigenbaum-alpha",
            "α",
            "Вторая постоянная Фейгенбаума",
            MathConstants.FeigenbaumAlpha,
            1.0e-15,
            MathConstantTag.Chaos | MathConstantTag.Growth,
            "Масштабный коэффициент ветвления каскада удвоения периода.",
            new[] { "фейгенбаум альфа", "feigenbaum alpha", "2.502" }),
        new(
            "feigenbaum-point",
            "r∞",
            "Точка накопления бифуркаций",
            MathConstants.FeigenbaumPoint,
            1.0e-15,
            MathConstantTag.Chaos | MathConstantTag.Puzzle,
            "Параметр логистического отображения, после которого начинается хаотический режим.",
            new[] { "точка фейгенбаума", "feigenbaum point", "3.5699" }),
        new(
            "apery",
            "ζ(3)",
            "Постоянная Апери",
            MathConstants.Apery,
            1.0e-15,
            MathConstantTag.NumberTheory | MathConstantTag.Transcendental,
            "Значение дзета-функции Римана в точке 3; иррациональность доказана Апери.",
            new[] { "апери", "apery", "дзета", "zeta", "1.202" }),
        new(
            "gelfond",
            "e^π",
            "Постоянная Гельфонда",
            MathConstants.Gelfond,
            1.0e-13,
            MathConstantTag.Transcendental | MathConstantTag.NumberTheory,
            "e в степени π; пример трансцендентного числа по теореме Гельфонда — Шнайдера.",
            new[] { "гельфонд", "gelfond", "e pi", "23.14" }),
        new(
            "sqrt2",
            "√2",
            "Квадратный корень из двух",
            MathConstants.Sqrt2,
            1.0e-15,
            MathConstantTag.Geometry | MathConstantTag.NumberTheory | MathConstantTag.Generation,
            "Диагональ единичного квадрата; первое доказанное иррациональное число.",
            new[] { "корень из двух", "sqrt 2", "1.414" }),
        new(
            "sqrt3",
            "√3",
            "Квадратный корень из трёх",
            MathConstants.Sqrt3,
            1.0e-15,
            MathConstantTag.Geometry | MathConstantTag.NumberTheory | MathConstantTag.Generation,
            "Диагональ единичного куба; высота равностороннего треугольника со стороной 2.",
            new[] { "корень из трёх", "sqrt 3", "1.732" }),
        new(
            "sqrt5",
            "√5",
            "Квадратный корень из пяти",
            MathConstants.Sqrt5,
            1.0e-15,
            MathConstantTag.Geometry | MathConstantTag.NumberTheory | MathConstantTag.Growth
                | MathConstantTag.Puzzle,
            "Входит в формулу золотого сечения φ = (1 + √5)/2; диагональ прямоугольника 1×2.",
            new[] { "корень из пяти", "sqrt 5", "2.236" }),
        new(
            "ln2",
            "ln 2",
            "Натуральный логарифм двух",
            MathConstants.Ln2,
            1.0e-15,
            MathConstantTag.Transcendental | MathConstantTag.NumberTheory | MathConstantTag.Audio,
            "Площадь под гиперболой на [1;2]; основание двоичного логарифма и октавы.",
            new[] { "логарифм двух", "ln 2", "0.693" }),
        new(
            "ln10",
            "ln 10",
            "Натуральный логарифм десяти",
            MathConstants.Ln10,
            1.0e-15,
            MathConstantTag.Transcendental | MathConstantTag.NumberTheory,
            "Связывает натуральный и десятичный логарифмы; ln10 = ln2 + ln5.",
            new[] { "логарифм десяти", "ln 10", "2.302" }),
        new(
            "catalan",
            "G",
            "Постоянная Каталана",
            MathConstants.Catalan,
            1.0e-15,
            MathConstantTag.NumberTheory | MathConstantTag.Transcendental,
            "Сумма знакочередующегося ряда обратных нечётных квадратов.",
            new[] { "каталан", "catalan", "0.9159" }),
        new(
            "speed-of-light",
            "c",
            "Скорость света",
            MathConstants.SpeedOfLightMetersPerSecond,
            0.0,
            MathConstantTag.Physics | MathConstantTag.Astronomy,
            "Точное значение СИ: 299 792 458 м/с; предел распространения информации.",
            new[] { "скорость света", "speed of light", "c", "299792458" }),
        new(
            "gravitational-constant",
            "G",
            "Гравитационная постоянная",
            MathConstants.GravitationalConstant,
            1.0e-20,
            MathConstantTag.Physics | MathConstantTag.Astronomy,
            "CODATA 2018: 6.67430·10⁻¹¹ м³·кг⁻¹·с⁻²; связывает массу и гравитационное поле.",
            new[] { "гравитационная постоянная", "gravity", "6.674" }),
        new(
            "astronomical-unit",
            "а.е.",
            "Астрономическая единица",
            MathConstants.AstronomicalUnitMeters,
            0.0,
            MathConstantTag.Astronomy | MathConstantTag.Generation,
            "Точное определение IAU 2012: 149 597 870 700 м; средняя дистанция Земля — Солнце.",
            new[] { "астрономическая единица", "au", "ае", "149597870700" }),
        new(
            "parsec",
            "пк",
            "Парсек",
            MathConstants.ParsecMeters,
            1.0e6,
            MathConstantTag.Astronomy,
            "Расстояние, с которого астрономическая единица видна под углом одной угловой секунды.",
            new[] { "парсек", "parsec", "pc" }),
        new(
            "light-year",
            "св. год",
            "Световой год",
            MathConstants.LightYearMeters,
            1.0e6,
            MathConstantTag.Astronomy,
            "Расстояние, которое свет проходит за юлианский год; c·365.25·86400 с.",
            new[] { "световой год", "light year", "ly" }),
        new(
            "solar-mass",
            "M☉",
            "Масса Солнца",
            MathConstants.SolarMassKilograms,
            1.0e24,
            MathConstantTag.Astronomy | MathConstantTag.Physics,
            "Номинальная масса Солнца IAU: 1.98847·10³⁰ кг; единица массы звёзд и систем.",
            new[] { "масса солнца", "solar mass", "msun" }),
    };

    /// <summary>Все константы каталога в порядке объявления.</summary>
    public static IReadOnlyList<MathConstantDefinition> All => Definitions;

    /// <summary>Число констант в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Возвращает константу по идентификатору без учёта регистра.</summary>
    /// <param name="id">Идентификатор константы.</param>
    /// <returns>Описание константы.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если константа не найдена.</exception>
    public static MathConstantDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (TryGet(id, out MathConstantDefinition? definition) && definition is not null)
        {
            return definition;
        }

        throw new KeyNotFoundException($"Константа «{id}» отсутствует в каталоге.");
    }

    /// <summary>Пытается найти константу по идентификатору без исключения.</summary>
    /// <param name="id">Идентификатор константы (может быть <see langword="null"/>).</param>
    /// <param name="definition">Найденное описание или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если константа найдена.</returns>
    public static bool TryGet(string? id, out MathConstantDefinition? definition)
    {
        definition = null;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        string trimmed = id.Trim();
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (string.Equals(Definitions[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                definition = Definitions[i];
                return true;
            }
        }

        return false;
    }

    /// <summary>Ищет константы по подстроке имени, символа, идентификатора или псевдонима.</summary>
    /// <param name="query">Поисковый запрос; пустая строка даёт пустой результат.</param>
    /// <returns>Список подходящих констант в порядке каталога.</returns>
    public static IReadOnlyList<MathConstantDefinition> Find(string query)
    {
        var result = new List<MathConstantDefinition>();
        if (string.IsNullOrWhiteSpace(query))
        {
            return result;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Matches(query))
            {
                result.Add(Definitions[i]);
            }
        }

        return result;
    }

    /// <summary>Ищет константы по имени (псевдоним <see cref="Find"/> для читаемости вызовов).</summary>
    /// <param name="query">Поисковый запрос.</param>
    /// <returns>Список подходящих констант.</returns>
    public static IReadOnlyList<MathConstantDefinition> FindByName(string query) => Find(query);

    /// <summary>Возвращает все константы с указанным тегом.</summary>
    /// <param name="tag">Тег; <see cref="MathConstantTag.None"/> даёт пустой список.</param>
    /// <returns>Список констант в порядке каталога.</returns>
    public static IReadOnlyList<MathConstantDefinition> FindByTag(MathConstantTag tag)
    {
        var result = new List<MathConstantDefinition>();
        if (tag == MathConstantTag.None)
        {
            return result;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].HasTag(tag))
            {
                result.Add(Definitions[i]);
            }
        }

        return result;
    }

    /// <summary>Проверяет, что каталог не содержит дубликатов идентификаторов.</summary>
    /// <returns><see langword="true"/>, если все идентификаторы уникальны.</returns>
    public static bool HasUniqueIds()
    {
        for (int i = 0; i < Definitions.Length; i++)
        {
            for (int j = i + 1; j < Definitions.Length; j++)
            {
                if (string.Equals(Definitions[i].Id, Definitions[j].Id, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        return true;
    }
}