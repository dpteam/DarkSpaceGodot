using DarkSpace.Core.Utils;
using SysMath = System.Math;

namespace DarkSpace.Core.MathCore;

/// <summary>
/// Встроенный каталог головоломок на константы, пропорции и бифуркации.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — статические данные: без чтения файлов, системных часов и случайных чисел. Колода
/// головоломок строится детерминированно от <c>(worldSeed, streamSeed)</c> через
/// <see cref="MathSeedMixer"/> и <see cref="DeterministicRandom"/>, поэтому одинаковые аргументы
/// дают одинаковый порядок без повторов.
/// </para>
/// <para>
/// Ответы проверяются с абсолютным допуском из <see cref="MathPuzzleDefinition.Tolerance"/>.
/// Головоломки не обязательны для прохождения и не блокируют прогресс (лорный слой).
/// </para>
/// </remarks>
public static class MathPuzzleCatalog
{
    /// <summary>Версия набора головоломок.</summary>
    public const int CatalogVersion = 1;

    /// <summary>Максимальная сложность головоломки.</summary>
    public const int MaxDifficulty = 5;

    private const string DeckSalt = "math.puzzle.deck";

    private static readonly MathPuzzleDefinition[] Puzzles =
    {
        new(
            "phi-value",
            MathPuzzleKind.ConstantValue,
            "Золотое сечение",
            "Назовите положительное число φ, для которого φ² = φ + 1.",
            new[] { "Оно чуть больше 1.6.", "Это предел отношения соседних чисел Фибоначчи." },
            MathConstants.Phi,
            1.0e-6,
            string.Empty,
            1,
            new MathPuzzleReward(120, "artifact-phi-spiral", "phi"),
            MathConstantTag.Geometry | MathConstantTag.Puzzle,
            "phi"),
        new(
            "pi-value",
            MathPuzzleKind.ConstantValue,
            "Длина окружности",
            "Чему равно отношение длины окружности к её диаметру?",
            new[] { "Начните с 3.14.", "Это трансцендентное число." },
            MathConstants.Pi,
            1.0e-6,
            string.Empty,
            1,
            new MathPuzzleReward(80, "artifact-pi-ring", "pi"),
            MathConstantTag.Geometry | MathConstantTag.Puzzle,
            "pi"),
        new(
            "e-value",
            MathPuzzleKind.ConstantValue,
            "Экспоненциальный рост",
            "Назовите основание натурального логарифма e.",
            new[] { "Между 2 и 3.", "Сумма ряда 1/n! начинается с 2.718…" },
            MathConstants.E,
            1.0e-6,
            string.Empty,
            2,
            new MathPuzzleReward(90, "artifact-e-growth", "e"),
            MathConstantTag.Transcendental | MathConstantTag.Puzzle,
            "e"),
        new(
            "plastic-number",
            MathPuzzleKind.ConstantValue,
            "Пластическое число",
            "Назовите действительный корень уравнения x³ = x + 1.",
            new[] { "Чуть больше 1.3.", "Связано с последовательностью Падована." },
            MathConstants.Plastic,
            1.0e-6,
            string.Empty,
            3,
            new MathPuzzleReward(180, "artifact-plastic-lattice", "plastic"),
            MathConstantTag.Geometry | MathConstantTag.Puzzle,
            "plastic"),
        new(
            "supergolden-value",
            MathPuzzleKind.ConstantValue,
            "Сверхзолотое сечение",
            "Назовите действительный корень уравнения x³ = x² + 1.",
            new[] { "Чуть меньше 1.5.", "Название начинается со «сверх»." },
            MathConstants.SuperGolden,
            1.0e-6,
            string.Empty,
            3,
            new MathPuzzleReward(190, "artifact-supergolden-arc", "supergolden"),
            MathConstantTag.Geometry | MathConstantTag.Puzzle,
            "supergolden"),
        new(
            "apery-value",
            MathPuzzleKind.ConstantValue,
            "Дзета в тройке",
            "Чему равна постоянная Апери ζ(3)?",
            new[] { "Больше 1, но меньше 1.3.", "Сумма обратных кубов натуральных чисел." },
            MathConstants.Apery,
            1.0e-6,
            string.Empty,
            3,
            new MathPuzzleReward(200, "artifact-apery-cube", "apery"),
            MathConstantTag.NumberTheory | MathConstantTag.Puzzle,
            "apery"),
        new(
            "gelfond-value",
            MathPuzzleKind.ConstantValue,
            "Трансцендентная экспонента",
            "Вычислите e^π с точностью до четвёртого знака.",
            new[] { "Результат больше 20.", "Это постоянная Гельфонда." },
            MathConstants.Gelfond,
            1.0e-4,
            string.Empty,
            4,
            new MathPuzzleReward(260, "artifact-gelfond-seal", "gelfond"),
            MathConstantTag.Transcendental | MathConstantTag.Puzzle,
            "gelfond"),
        new(
            "feigenbaum-delta",
            MathPuzzleKind.Bifurcation,
            "Первая постоянная хаоса",
            "Назовите первую постоянную Фейгенбаума δ.",
            new[] { "Она больше 4.5.", "Предел отношения длин соседних интервалов бифуркаций." },
            MathConstants.FeigenbaumDelta,
            1.0e-5,
            string.Empty,
            4,
            new MathPuzzleReward(300, "artifact-feigenbaum-fork", "feigenbaum-delta"),
            MathConstantTag.Chaos | MathConstantTag.Puzzle,
            "feigenbaum-delta"),
        new(
            "feigenbaum-alpha",
            MathPuzzleKind.Bifurcation,
            "Масштаб ветвления",
            "Назовите вторую постоянную Фейгенбаума α.",
            new[] { "Она около 2.5.", "Описывает масштаб ветвления каскада." },
            MathConstants.FeigenbaumAlpha,
            1.0e-5,
            string.Empty,
            4,
            new MathPuzzleReward(280, "artifact-feigenbaum-scale", "feigenbaum-alpha"),
            MathConstantTag.Chaos | MathConstantTag.Puzzle,
            "feigenbaum-alpha"),
        new(
            "feigenbaum-point",
            MathPuzzleKind.Bifurcation,
            "Начало хаоса",
            "При каком параметре логистического отображения заканчивается каскад удвоений периода?",
            new[] { "Чуть больше 3.5.", "Это точка накопления бифуркаций r∞." },
            MathConstants.FeigenbaumPoint,
            1.0e-5,
            string.Empty,
            5,
            new MathPuzzleReward(350, "artifact-chaos-threshold", "feigenbaum-point"),
            MathConstantTag.Chaos | MathConstantTag.Puzzle,
            "feigenbaum-point"),
        new(
            "golden-angle",
            MathPuzzleKind.Proportion,
            "Угол лепестков",
            "Сколько градусов составляет золотой угол 360°·(1 − 1/φ)?",
            new[] { "Чуть больше 137°.", "Он отделяет соседние точки спирали Фогеля." },
            360.0 * (1.0 - (1.0 / MathConstants.Phi)),
            1.0e-3,
            "°",
            2,
            new MathPuzzleReward(150, "artifact-golden-angle", "phi"),
            MathConstantTag.Geometry | MathConstantTag.Puzzle,
            "phi"),
        new(
            "semitone-ratio",
            MathPuzzleKind.Proportion,
            "Полутон",
            "Во сколько раз повышается частота при переходе на один полутон равномерной темперации?",
            new[] { "Ответ чуть больше 1.", "Это корень двенадцатой степени из двух." },
            MathConstants.EqualTemperamentSemitone,
            1.0e-6,
            string.Empty,
            2,
            new MathPuzzleReward(140, "artifact-semitone-fork", "ln2"),
            MathConstantTag.Audio | MathConstantTag.Puzzle,
            "ln2"),
        new(
            "orbit-step",
            MathPuzzleKind.Expression,
            "Радиальный шаг",
            "Чему равен коэффициент √φ, задающий шаг радиусов орбит?",
            new[] { "Больше 1.2, но меньше 1.3.", "Квадратный корень из золотого сечения." },
            MathCoefficients.OrbitRadiusStep,
            1.0e-6,
            string.Empty,
            3,
            new MathPuzzleReward(170, "artifact-orbit-ladder", "phi"),
            MathConstantTag.Generation | MathConstantTag.Puzzle,
            "phi"),
        new(
            "resonance-phi",
            MathPuzzleKind.ResonanceFrequency,
            "Резонанс золотого ключа",
            "На какой частоте звучит ключ Архитектора, построенный как 440·(φ − 1) Гц?",
            new[] { "Частота около 272 Гц.", "Это чуть ниже до первой октавы." },
            440.0 * (MathConstants.Phi - 1.0),
            0.1,
            "Гц",
            2,
            new MathPuzzleReward(160, "artifact-resonance-phi", "phi"),
            MathConstantTag.Audio | MathConstantTag.Puzzle,
            "phi"),
    };

    /// <summary>Все головоломки каталога в порядке объявления.</summary>
    public static IReadOnlyList<MathPuzzleDefinition> All => Puzzles;

    /// <summary>Число головоломок в каталоге.</summary>
    public static int Count => Puzzles.Length;

    /// <summary>Возвращает головоломку по идентификатору без учёта регистра.</summary>
    /// <param name="id">Идентификатор головоломки.</param>
    /// <returns>Описание головоломки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если головоломка не найдена.</exception>
    public static MathPuzzleDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (TryGet(id, out MathPuzzleDefinition? puzzle) && puzzle is not null)
        {
            return puzzle;
        }

        throw new KeyNotFoundException($"Головоломка «{id}» отсутствует в каталоге.");
    }

    /// <summary>Пытается найти головоломку по идентификатору без исключения.</summary>
    /// <param name="id">Идентификатор головоломки (может быть <see langword="null"/>).</param>
    /// <param name="puzzle">Найденное описание или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если головоломка найдена.</returns>
    public static bool TryGet(string? id, out MathPuzzleDefinition? puzzle)
    {
        puzzle = null;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        string trimmed = id.Trim();
        for (int i = 0; i < Puzzles.Length; i++)
        {
            if (string.Equals(Puzzles[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                puzzle = Puzzles[i];
                return true;
            }
        }

        return false;
    }

    /// <summary>Строит детерминированную колоду головоломок от мирового сида.</summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="count">Число головоломок в колоде.</param>
    /// <param name="maxDifficulty">Максимальная сложность (1..5).</param>
    /// <returns>Уникальные головоломки в порядке колоды.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если count отрицателен или сложность вне 1..5.</exception>
    /// <exception cref="ArgumentException">Если в каталоге недостаточно подходящих головоломок.</exception>
    public static IReadOnlyList<MathPuzzleDefinition> Generate(
        ulong worldSeed,
        int count,
        int maxDifficulty = MaxDifficulty)
        => Generate(worldSeed, 0UL, count, maxDifficulty);

    /// <summary>Строит детерминированную колоду головоломок от мирового и локального сидов.</summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="streamSeed">Локальный сид (например, номер станции).</param>
    /// <param name="count">Число головоломок в колоде.</param>
    /// <param name="maxDifficulty">Максимальная сложность (1..5).</param>
    /// <returns>Уникальные головоломки в порядке колоды.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если count отрицателен или сложность вне 1..5.</exception>
    /// <exception cref="ArgumentException">Если в каталоге недостаточно подходящих головоломок.</exception>
    public static IReadOnlyList<MathPuzzleDefinition> Generate(
        ulong worldSeed,
        ulong streamSeed,
        int count,
        int maxDifficulty = MaxDifficulty)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Число головоломок не может быть отрицательным.");
        }

        if (maxDifficulty < 1 || maxDifficulty > MaxDifficulty)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxDifficulty),
                $"Сложность должна быть в диапазоне 1..{MaxDifficulty}.");
        }

        var eligible = new List<int>();
        for (int i = 0; i < Puzzles.Length; i++)
        {
            if (Puzzles[i].Difficulty <= maxDifficulty)
            {
                eligible.Add(i);
            }
        }

        if (count > eligible.Count)
        {
            throw new ArgumentException("В каталоге недостаточно головоломок указанной сложности.", nameof(count));
        }

        var random = new DeterministicRandom(MathSeedMixer.Mix(worldSeed, streamSeed, DeckSalt));
        var result = new MathPuzzleDefinition[count];
        for (int i = 0; i < count; i++)
        {
            int pick = random.NextInt(i, eligible.Count);
            (eligible[i], eligible[pick]) = (eligible[pick], eligible[i]);
            result[i] = Puzzles[eligible[i]];
        }

        return result;
    }

    /// <summary>Проверяет, что каталог не содержит дубликатов идентификаторов.</summary>
    /// <returns><see langword="true"/>, если все идентификаторы уникальны.</returns>
    public static bool HasUniqueIds()
    {
        for (int i = 0; i < Puzzles.Length; i++)
        {
            for (int j = i + 1; j < Puzzles.Length; j++)
            {
                if (string.Equals(Puzzles[i].Id, Puzzles[j].Id, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        return true;
    }
}