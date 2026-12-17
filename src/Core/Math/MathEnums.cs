namespace DarkSpace.Core.MathCore;

/// <summary>
/// Теги математических констант: для поиска по каталогу и для группировки в интерфейсе/головоломках.
/// </summary>
[Flags]
public enum MathConstantTag
{
    /// <summary>Тег не задан.</summary>
    None = 0,

    /// <summary>Геометрия, пропорции, углы.</summary>
    Geometry = 1 << 0,

    /// <summary>Трансцендентные числа и логарифмы.</summary>
    Transcendental = 1 << 1,

    /// <summary>Рост, последовательности, динамические системы.</summary>
    Growth = 1 << 2,

    /// <summary>Хаос и бифуркации (постоянные Фейгенбаума).</summary>
    Chaos = 1 << 3,

    /// <summary>Теория чисел и специальные функции (ζ(3), Catalan).</summary>
    NumberTheory = 1 << 4,

    /// <summary>Физические постоянные.</summary>
    Physics = 1 << 5,

    /// <summary>Астрономические единицы и масштабы.</summary>
    Astronomy = 1 << 6,

    /// <summary>Звук, музыкальные интервалы, фазы.</summary>
    Audio = 1 << 7,

    /// <summary>Процедурная генерация мира.</summary>
    Generation = 1 << 8,

    /// <summary>Пропорции интерфейса.</summary>
    Ui = 1 << 9,

    /// <summary>Материал головоломок и шифров.</summary>
    Puzzle = 1 << 10,

    /// <summary>Все теги (для фильтра «без фильтра»).</summary>
    All = Geometry | Transcendental | Growth | Chaos | NumberTheory | Physics | Astronomy | Audio | Generation | Ui | Puzzle,
}

/// <summary>Область применения именованного коэффициента.</summary>
public enum MathCoefficientDomain
{
    /// <summary>Нормировки и общие множители.</summary>
    Normalization = 0,

    /// <summary>Орбиты и радиальные шаги.</summary>
    Orbit = 1,

    /// <summary>Атмосферы и высотные профили.</summary>
    Atmosphere = 2,

    /// <summary>Облачные полосы и слои.</summary>
    Cloud = 3,

    /// <summary>Ландшафт и рельеф.</summary>
    Terrain = 4,

    /// <summary>Звук, музыкальные интервалы, фазы.</summary>
    Audio = 5,

    /// <summary>Пропорции интерфейса.</summary>
    Ui = 6,
}

/// <summary>Тип головоломки на математические константы.</summary>
public enum MathPuzzleKind
{
    /// <summary>Назвать точное значение константы.</summary>
    ConstantValue = 0,

    /// <summary>Найти пропорцию или отношение.</summary>
    Proportion = 1,

    /// <summary>Бифуркация/каскад Фейгенбаума.</summary>
    Bifurcation = 2,

    /// <summary>Резонансная частота «ключа Архитектора».</summary>
    ResonanceFrequency = 3,

    /// <summary>Вычислить производное выражение.</summary>
    Expression = 4,
}