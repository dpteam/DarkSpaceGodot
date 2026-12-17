namespace DarkSpace.Core.MathCore;

/// <summary>
/// Каталог именованных коэффициентов для орбит, атмосфер, облаков, ландшафта, звука и UI.
/// </summary>
/// <remarks>
/// Значения фиксированы в сборке; каталог используется генераторами как «естественные» пропорции.
/// Диапазоны <see cref="MathCoefficientDefinition.Min"/>/<see cref="MathCoefficientDefinition.Max"/>
/// защищают генерацию от выбросов после масштабирования по сиду.
/// </remarks>
public static class MathCoefficientCatalog
{
    /// <summary>Версия набора коэффициентов.</summary>
    public const int CatalogVersion = 1;

    private static readonly MathCoefficientDefinition[] Definitions =
    {
        new(
            "phi-over-pi",
            "Золотое сечение к пи",
            MathCoefficients.PhiOverPi,
            0.0,
            2.0,
            MathCoefficientDomain.Normalization,
            MathConstantTag.Geometry | MathConstantTag.Generation,
            "φ / π",
            "Общая нормировка формы и фаз."),
        new(
            "pi-over-e",
            "Пи к основанию логарифма",
            MathCoefficients.PiOverE,
            0.0,
            4.0,
            MathCoefficientDomain.Normalization,
            MathConstantTag.Transcendental | MathConstantTag.Generation,
            "π / e",
            "Смешивание периодических и экспоненциальных компонент."),
        new(
            "feigenbaum-alpha-over-phi",
            "Фейгенбаум к золотому сечению",
            MathCoefficients.FeigenbaumAlphaOverPhi,
            0.0,
            5.0,
            MathCoefficientDomain.Normalization,
            MathConstantTag.Chaos | MathConstantTag.Growth,
            "α / φ",
            "Масштаб турбулентности и облачных вихрей."),
        new(
            "apery-over-pi",
            "Апери к пи",
            MathCoefficients.AperyOverPi,
            0.0,
            1.0,
            MathCoefficientDomain.Normalization,
            MathConstantTag.NumberTheory | MathConstantTag.Generation,
            "ζ(3) / π",
            "Малая нормировка для плотности и вероятностей."),
        new(
            "gelfond-over-e",
            "Гельфонд к основанию логарифма",
            MathCoefficients.GelfondOverE,
            0.0,
            100.0,
            MathCoefficientDomain.Normalization,
            MathConstantTag.Transcendental | MathConstantTag.Generation,
            "e^π / e",
            "Крупный масштаб для астрономических расстояний."),
        new(
            "golden-angle-radians",
            "Золотой угол",
            MathCoefficients.GoldenAngleRadians,
            0.0,
            2.0 * MathConstants.Pi,
            MathCoefficientDomain.Orbit,
            MathConstantTag.Geometry | MathConstantTag.Generation,
            "2π · (1 − 1/φ)",
            "Радиальные и спиральные узоры без самопересечений."),
        new(
            "golden-angle-turns",
            "Золотой угол в оборотах",
            MathCoefficients.GoldenAngleTurns,
            0.0,
            1.0,
            MathCoefficientDomain.Orbit,
            MathConstantTag.Geometry | MathConstantTag.Generation,
            "1 − 1/φ",
            "Фаза орбит и лепестков в долях круга."),
        new(
            "sqrt2-half",
            "Половина корня из двух",
            MathCoefficients.Sqrt2Half,
            0.0,
            1.0,
            MathCoefficientDomain.Normalization,
            MathConstantTag.Geometry | MathConstantTag.Generation,
            "√2 / 2",
            "Нормировка диагоналей и изотропных шагов."),
        new(
            "log10-two",
            "Десятичный логарифм двух",
            MathCoefficients.Log10Two,
            0.0,
            1.0,
            MathCoefficientDomain.Audio,
            MathConstantTag.Audio | MathConstantTag.Transcendental,
            "ln 2 / ln 10",
            "Перевод октав в десятичный масштаб."),
        new(
            "phi-squared",
            "Квадрат золотого сечения",
            MathCoefficients.PhiSquared,
            1.0,
            5.0,
            MathCoefficientDomain.Normalization,
            MathConstantTag.Geometry | MathConstantTag.Growth,
            "φ² = φ + 1",
            "Вложенные пропорции интерфейса и архитектуры."),
        new(
            "plastic-squared",
            "Квадрат пластического числа",
            MathCoefficients.PlasticSquared,
            1.0,
            2.0,
            MathCoefficientDomain.Normalization,
            MathConstantTag.Geometry | MathConstantTag.Growth,
            "ρ²",
            "Рост объёмных структур и кристаллов."),
        new(
            "orbit-radius-step",
            "Радиальный шаг орбит",
            MathCoefficients.OrbitRadiusStep,
            1.0,
            2.0,
            MathCoefficientDomain.Orbit,
            MathConstantTag.Generation | MathConstantTag.Geometry,
            "√φ",
            "Несоизмеримый шаг радиусов планетных орбит."),
        new(
            "orbit-phase-turns",
            "Фазовый шаг орбит",
            MathCoefficients.OrbitPhaseTurns,
            0.0,
            1.0,
            MathCoefficientDomain.Orbit,
            MathConstantTag.Generation | MathConstantTag.Geometry,
            "1 − 1/φ",
            "Начальные фазы орбит и колец."),
        new(
            "atmosphere-scale-falloff",
            "Спад атмосферы",
            MathCoefficients.AtmosphereScaleFalloff,
            0.0,
            1.0,
            MathCoefficientDomain.Atmosphere,
            MathConstantTag.Generation | MathConstantTag.Transcendental,
            "1 / e",
            "Экспоненциальный спад плотности с высотой."),
        new(
            "cloud-band-ratio",
            "Отношение облачных полос",
            MathCoefficients.CloudBandRatio,
            0.0,
            1.0,
            MathCoefficientDomain.Cloud,
            MathConstantTag.Generation | MathConstantTag.Geometry,
            "φ / 2",
            "Ширина чередующихся облачных полос."),
        new(
            "cloud-octave-ratio",
            "Октава облачных деталей",
            MathCoefficients.CloudOctaveRatio,
            0.0,
            1.0,
            MathCoefficientDomain.Cloud,
            MathConstantTag.Generation | MathConstantTag.Geometry,
            "1 / √2",
            "Затухание мелких деталей облачного шума."),
        new(
            "terrain-ridge-ratio",
            "Отношение гребней рельефа",
            MathCoefficients.TerrainRidgeRatio,
            0.0,
            1.0,
            MathCoefficientDomain.Terrain,
            MathConstantTag.Generation | MathConstantTag.Geometry,
            "1 / φ",
            "Высота вторичных гребней относительно основных."),
        new(
            "terrain-detail-ratio",
            "Отношение деталей ландшафта",
            MathCoefficients.TerrainDetailRatio,
            0.0,
            1.0,
            MathCoefficientDomain.Terrain,
            MathConstantTag.Generation | MathConstantTag.Transcendental,
            "ln 2",
            "Затухание октав ландшафтного шума."),
        new(
            "audio-octave-ratio",
            "Отношение октавы",
            MathCoefficients.AudioOctaveRatio,
            1.0,
            4.0,
            MathCoefficientDomain.Audio,
            MathConstantTag.Audio,
            "2",
            "Удвоение частоты между октавами."),
        new(
            "audio-semitone-ratio",
            "Отношение полутона",
            MathCoefficients.AudioSemitoneRatio,
            1.0,
            2.0,
            MathCoefficientDomain.Audio,
            MathConstantTag.Audio,
            "2^(1/12)",
            "Шаг равномерно темперированного строя."),
        new(
            "audio-fifth-ratio",
            "Отношение квинты",
            MathCoefficients.AudioFifthRatio,
            1.0,
            2.0,
            MathCoefficientDomain.Audio,
            MathConstantTag.Audio,
            "2^(7/12)",
            "Гармонический интервал для аккордов и сигналов."),
        new(
            "ui-spacing-ratio",
            "Шаг интерфейса",
            MathCoefficients.UiSpacingRatio,
            1.0,
            4.0,
            MathCoefficientDomain.Ui,
            MathConstantTag.Ui | MathConstantTag.Geometry,
            "φ",
            "Отступы и размеры панелей."),
        new(
            "ui-type-scale",
            "Шкала типографики",
            MathCoefficients.UiTypeScale,
            1.0,
            2.0,
            MathCoefficientDomain.Ui,
            MathConstantTag.Ui,
            "2^(1/4)",
            "Ряд размеров шрифта в HUD."),
        new(
            "ui-line-height",
            "Высота строки",
            MathCoefficients.UiLineHeight,
            1.0,
            2.0,
            MathCoefficientDomain.Ui,
            MathConstantTag.Ui,
            "3 / 2",
            "Межстрочный интервал текста."),
    };

    /// <summary>Все коэффициенты каталога в порядке объявления.</summary>
    public static IReadOnlyList<MathCoefficientDefinition> All => Definitions;

    /// <summary>Число коэффициентов в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Возвращает коэффициент по идентификатору без учёта регистра.</summary>
    /// <param name="id">Идентификатор коэффициента.</param>
    /// <returns>Описание коэффициента.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если коэффициент не найден.</exception>
    public static MathCoefficientDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (TryGet(id, out MathCoefficientDefinition? definition) && definition is not null)
        {
            return definition;
        }

        throw new KeyNotFoundException($"Коэффициент «{id}» отсутствует в каталоге.");
    }

    /// <summary>Пытается найти коэффициент по идентификатору без исключения.</summary>
    /// <param name="id">Идентификатор коэффициента (может быть <see langword="null"/>).</param>
    /// <param name="definition">Найденное описание или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если коэффициент найден.</returns>
    public static bool TryGet(string? id, out MathCoefficientDefinition? definition)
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

    /// <summary>Возвращает коэффициенты указанной области применения.</summary>
    /// <param name="domain">Область применения.</param>
    /// <returns>Список коэффициентов в порядке каталога.</returns>
    public static IReadOnlyList<MathCoefficientDefinition> ByDomain(MathCoefficientDomain domain)
    {
        var result = new List<MathCoefficientDefinition>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Domain == domain)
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