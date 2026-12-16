using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Seamless;

/// <summary>Класс LOD/стриминга объекта бесшовного мира.</summary>
public enum SeamlessLodClass
{
    /// <summary>Звезда системы.</summary>
    Star = 0,

    /// <summary>Планета.</summary>
    Planet = 1,

    /// <summary>Луна/спутник.</summary>
    Moon = 2,

    /// <summary>Станция (орбитальная/планетная).</summary>
    Station = 3,

    /// <summary>Корабль (внешняя модель).</summary>
    Ship = 4,

    /// <summary>Интерьер корабля/станции (масштаб метров).</summary>
    Interior = 5,

    /// <summary>Поверхность/терраин (посадочная полоса, масштаб км).</summary>
    Surface = 6,

    /// <summary>Экзотический объект/аномалия.</summary>
    Exotic = 7,
}

/// <summary>
/// Непрерывный профиль LOD одного класса: пороги по расстоянию (а.е.) и угловому размеру (рад).
/// </summary>
/// <remarks>
/// <see cref="DistanceThresholdsAu"/> задаёт границы полос <c>0..N</c> (всего <see cref="BandCount"/>
/// полос); последняя граница — <see cref="MaxDistanceAu"/>. <see cref="MinAngularSizeRad"/> отсекает
/// слишком мелкие объекты, <see cref="FullAngularSizeRad"/> задаёт угловой размер полной детализации.
/// </remarks>
public sealed class SeamlessLodProfile
{
    private readonly double[] _distanceThresholdsAu;

    /// <summary>Создаёт профиль LOD класса.</summary>
    /// <param name="lodClass">Класс LOD.</param>
    /// <param name="distanceThresholdsAu">Возрастающие пороги расстояния в а.е. (не менее одного).</param>
    /// <param name="maxDistanceAu">Максимальная дистанция видимости/стриминга в а.е.</param>
    /// <param name="minAngularSizeRad">Минимальный угловой размер в радианах (ниже — отсечение).</param>
    /// <param name="fullAngularSizeRad">Угловой размер полной угловой детализации в радианах.</param>
    /// <param name="distanceWeight">Вес дистанционной детализации.</param>
    /// <param name="angularWeight">Вес угловой детализации.</param>
    public SeamlessLodProfile(
        SeamlessLodClass lodClass,
        IReadOnlyList<double> distanceThresholdsAu,
        double maxDistanceAu,
        double minAngularSizeRad,
        double fullAngularSizeRad,
        double distanceWeight = 0.6,
        double angularWeight = 0.4)
    {
        if (!Enum.IsDefined(typeof(SeamlessLodClass), lodClass))
        {
            throw new ArgumentOutOfRangeException(nameof(lodClass), lodClass, "Неизвестный класс LOD.");
        }

        ArgumentNullException.ThrowIfNull(distanceThresholdsAu);
        if (distanceThresholdsAu.Count == 0)
        {
            throw new ArgumentException("Нужен хотя бы один порог расстояния.", nameof(distanceThresholdsAu));
        }

        _distanceThresholdsAu = new double[distanceThresholdsAu.Count];
        double previous = 0.0;
        for (int i = 0; i < distanceThresholdsAu.Count; i++)
        {
            double threshold = distanceThresholdsAu[i];
            if (!double.IsFinite(threshold) || threshold <= previous)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(distanceThresholdsAu),
                    threshold,
                    "Пороги расстояния должны быть конечными и строго возрастать.");
            }

            _distanceThresholdsAu[i] = threshold;
            previous = threshold;
        }

        if (!double.IsFinite(maxDistanceAu) || maxDistanceAu <= previous)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxDistanceAu),
                maxDistanceAu,
                "Максимальная дистанция должна быть конечной и больше последнего порога.");
        }

        if (!double.IsFinite(minAngularSizeRad) || minAngularSizeRad < 0.0 || minAngularSizeRad > Math.PI)
        {
            throw new ArgumentOutOfRangeException(nameof(minAngularSizeRad), minAngularSizeRad, "Некорректный минимальный угол.");
        }

        if (!double.IsFinite(fullAngularSizeRad) || fullAngularSizeRad <= minAngularSizeRad || fullAngularSizeRad > Math.PI)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fullAngularSizeRad),
                fullAngularSizeRad,
                "Полный угол должен быть больше минимального и не больше π.");
        }

        if (!double.IsFinite(distanceWeight) || distanceWeight < 0.0 || !double.IsFinite(angularWeight) || angularWeight < 0.0
            || distanceWeight + angularWeight <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceWeight), "Веса детализации должны быть неотрицательны и в сумме больше нуля.");
        }

        Class = lodClass;
        DistanceThresholdsAu = Array.AsReadOnly(_distanceThresholdsAu);
        MaxDistanceAu = maxDistanceAu;
        MinAngularSizeRad = minAngularSizeRad;
        FullAngularSizeRad = fullAngularSizeRad;
        DistanceWeight = distanceWeight;
        AngularWeight = angularWeight;
    }

    /// <summary>Класс LOD.</summary>
    public SeamlessLodClass Class { get; }

    /// <summary>Пороги расстояния (а.е.), строго возрастающие.</summary>
    public IReadOnlyList<double> DistanceThresholdsAu { get; }

    /// <summary>Максимальная дистанция, а.е.</summary>
    public double MaxDistanceAu { get; }

    /// <summary>Минимальный угловой размер, рад.</summary>
    public double MinAngularSizeRad { get; }

    /// <summary>Угловой размер полной детализации, рад.</summary>
    public double FullAngularSizeRad { get; }

    /// <summary>Вес дистанционной детализации.</summary>
    public double DistanceWeight { get; }

    /// <summary>Вес угловой детализации.</summary>
    public double AngularWeight { get; }

    /// <summary>Число полос LOD (<c>порогов + 1</c>).</summary>
    public int BandCount => _distanceThresholdsAu.Length + 1;

    /// <summary>Возвращает копию профиля с масштабированными по расстоянию порогами и максимумом.</summary>
    /// <param name="distanceScale">Множитель дистанций (конечный, положительный).</param>
    public SeamlessLodProfile WithDistanceScale(double distanceScale)
    {
        if (!double.IsFinite(distanceScale) || distanceScale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceScale), distanceScale, "Масштаб дистанций должен быть положительным.");
        }

        if (distanceScale == 1.0)
        {
            return this;
        }

        var scaled = new double[_distanceThresholdsAu.Length];
        for (int i = 0; i < scaled.Length; i++)
        {
            scaled[i] = _distanceThresholdsAu[i] * distanceScale;
        }

        return new SeamlessLodProfile(
            Class,
            scaled,
            MaxDistanceAu * distanceScale,
            MinAngularSizeRad,
            FullAngularSizeRad,
            DistanceWeight,
            AngularWeight);
    }
}

/// <summary>Результат непрерывной оценки LOD для объекта.</summary>
/// <param name="Class">Класс LOD.</param>
/// <param name="DistanceAu">Расстояние до объекта, а.е.</param>
/// <param name="AngularSizeRad">Угловой размер объекта, рад.</param>
/// <param name="DistanceDetail">Непрерывная дистанционная детализация [0,1].</param>
/// <param name="AngularDetail">Непрерывная угловая детализация [0,1].</param>
/// <param name="Detail">Итоговая непрерывная детализация [0,1].</param>
/// <param name="BandIndex">Индекс дискретной полосы LOD (0 — самая детальная).</param>
/// <param name="BandCount">Общее число полос класса.</param>
/// <param name="BandBlend">Непрерывный прогресс внутри полосы [0,1] (для кроссфейда).</param>
/// <param name="Visible">Нужно ли отображать/стримить объект.</param>
public readonly record struct SeamlessLodDecision(
    SeamlessLodClass Class,
    double DistanceAu,
    double AngularSizeRad,
    double DistanceDetail,
    double AngularDetail,
    double Detail,
    int BandIndex,
    int BandCount,
    double BandBlend,
    bool Visible);

/// <summary>
/// Политика LOD: непрерывные детализация и полосы по расстоянию и угловому размеру для каждого класса.
/// </summary>
/// <remarks>
/// <see cref="Evaluate"/> непрерывна по расстоянию и радиусу: <see cref="SeamlessLodDecision.Detail"/>
/// не имеет скачков на границах полос, монотонно убывает с ростом расстояния и растёт с угловым
/// размером. <see cref="SeamlessLodDecision.BandIndex"/> — дискретный индекс полосы для выбора mesh/чанка,
/// <see cref="SeamlessLodDecision.BandBlend"/> — непрерывный прогресс внутри полосы для плавного перехода.
/// </remarks>
public sealed class SeamlessLodPolicy
{
    private static readonly SeamlessLodPolicy DefaultValue = BuildDefault();

    private readonly Dictionary<SeamlessLodClass, SeamlessLodProfile> _profiles;

    /// <summary>Создаёт политику LOD из набора профилей классов.</summary>
    /// <param name="profiles">Профили классов (без дублей).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profiles"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Пустой список или дубликат класса.</exception>
    public SeamlessLodPolicy(IReadOnlyList<SeamlessLodProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        if (profiles.Count == 0)
        {
            throw new ArgumentException("Нужен хотя бы один профиль LOD.", nameof(profiles));
        }

        _profiles = new Dictionary<SeamlessLodClass, SeamlessLodProfile>();
        for (int i = 0; i < profiles.Count; i++)
        {
            SeamlessLodProfile profile = profiles[i] ?? throw new ArgumentException("Профиль LOD не может быть null.", nameof(profiles));
            if (!_profiles.TryAdd(profile.Class, profile))
            {
                throw new ArgumentException($"Дубликат профиля LOD для класса {profile.Class}.", nameof(profiles));
            }
        }
    }

    /// <summary>Политика LOD по умолчанию (все 8 классов, реалистичные пороги AU/км/м).</summary>
    public static SeamlessLodPolicy Default => DefaultValue;

    /// <summary>Возвращает профиль класса.</summary>
    /// <param name="lodClass">Класс LOD.</param>
    /// <exception cref="KeyNotFoundException">Профиль класса отсутствует.</exception>
    public SeamlessLodProfile ProfileFor(SeamlessLodClass lodClass)
    {
        if (!_profiles.TryGetValue(lodClass, out SeamlessLodProfile? profile))
        {
            throw new KeyNotFoundException($"Профиль LOD для класса {lodClass} не задан.");
        }

        return profile;
    }

    /// <summary>Возвращает политику с масштабированными дистанциями всех классов (например, из качеств профиля).</summary>
    /// <param name="distanceScale">Множитель дистанций (конечный, положительный).</param>
    public SeamlessLodPolicy WithDistanceScale(double distanceScale)
    {
        if (!double.IsFinite(distanceScale) || distanceScale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceScale), distanceScale, "Масштаб дистанций должен быть положительным.");
        }

        if (distanceScale == 1.0)
        {
            return this;
        }

        var scaled = new List<SeamlessLodProfile>(_profiles.Count);
        foreach (SeamlessLodClass lodClass in Enum.GetValues<SeamlessLodClass>())
        {
            if (_profiles.TryGetValue(lodClass, out SeamlessLodProfile? profile))
            {
                scaled.Add(profile.WithDistanceScale(distanceScale));
            }
        }

        return new SeamlessLodPolicy(scaled);
    }

    /// <summary>Оценивает LOD объекта класса <paramref name="lodClass"/>.</summary>
    /// <param name="lodClass">Класс LOD объекта.</param>
    /// <param name="distanceAu">Расстояние от камеры до объекта, а.е. (конечное, ≥ 0).</param>
    /// <param name="radiusAu">Характерный радиус объекта, а.е. (конечный, ≥ 0).</param>
    /// <param name="detailScale">Множитель дистанций (масштаб качества/детализации, по умолчанию 1).</param>
    /// <exception cref="ArgumentOutOfRangeException">Некорректные расстояние, радиус или масштаб.</exception>
    public SeamlessLodDecision Evaluate(
        SeamlessLodClass lodClass,
        double distanceAu,
        double radiusAu,
        double detailScale = 1.0)
    {
        if (!double.IsFinite(distanceAu) || distanceAu < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceAu), distanceAu, "Расстояние должно быть конечным и неотрицательным.");
        }

        if (!double.IsFinite(radiusAu) || radiusAu < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(radiusAu), radiusAu, "Радиус должен быть конечным и неотрицательным.");
        }

        if (!double.IsFinite(detailScale) || detailScale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(detailScale), detailScale, "Множитель детализации должен быть положительным.");
        }

        SeamlessLodProfile profile = ProfileFor(lodClass);
        double maxDistance = profile.MaxDistanceAu * detailScale;
        int bandCount = profile.BandCount;

        double angular;
        if (radiusAu <= 0.0)
        {
            angular = 0.0;
        }
        else if (distanceAu <= 0.0)
        {
            angular = Math.PI;
        }
        else
        {
            angular = 2.0 * Math.Atan2(radiusAu, distanceAu);
        }

        double distanceDetail;
        int bandIndex;
        double bandBlend;
        if (distanceAu >= maxDistance)
        {
            distanceDetail = 0.0;
            bandIndex = bandCount - 1;
            bandBlend = 1.0;
        }
        else
        {
            int thresholds = profile.DistanceThresholdsAu.Count;
            int segment = thresholds;
            for (int i = 0; i < thresholds; i++)
            {
                if (distanceAu < profile.DistanceThresholdsAu[i] * detailScale)
                {
                    segment = i;
                    break;
                }
            }

            double lower = segment == 0 ? 0.0 : profile.DistanceThresholdsAu[segment - 1] * detailScale;
            double upper = segment == thresholds ? maxDistance : profile.DistanceThresholdsAu[segment] * detailScale;
            double span = upper - lower;
            double progress = span > 0.0 ? (distanceAu - lower) / span : 1.0;
            progress = Math.Clamp(progress, 0.0, 1.0);
            double coordinate = segment + progress;
            bandIndex = Math.Clamp(segment, 0, bandCount - 1);
            bandBlend = progress;
            distanceDetail = Math.Clamp(1.0 - (coordinate / bandCount), 0.0, 1.0);
        }

        double angularT = (angular - profile.MinAngularSizeRad) / (profile.FullAngularSizeRad - profile.MinAngularSizeRad);
        double angularDetail = SmoothStep01(angularT);
        double weightSum = profile.DistanceWeight + profile.AngularWeight;
        double distanceExponent = profile.DistanceWeight / weightSum;
        double angularExponent = profile.AngularWeight / weightSum;
        // Взвешенное произведение: детализация непрерывно стремится к нулю и на границе
        // максимальной дистанции, и на границе минимального углового размера.
        double detail = Math.Clamp(
            Math.Pow(distanceDetail, distanceExponent) * Math.Pow(angularDetail, angularExponent),
            0.0,
            1.0);

        bool angularVisible = profile.MinAngularSizeRad > 0.0
            ? angular >= profile.MinAngularSizeRad
            : angular > 0.0;
        bool visible = distanceAu <= maxDistance && angularVisible && detail > 0.0;

        return new SeamlessLodDecision(
            lodClass,
            distanceAu,
            angular,
            distanceDetail,
            angularDetail,
            detail,
            bandIndex,
            bandCount,
            bandBlend,
            visible);
    }

    private static double SmoothStep01(double value)
    {
        double t = Math.Clamp(value, 0.0, 1.0);
        return t * t * (3.0 - (2.0 * t));
    }

    private static SeamlessLodPolicy BuildDefault()
    {
        double Km(double value) => SeamlessUnits.KilometersToAu(value);
        double Meters(double value) => SeamlessUnits.MetersToAu(value);

        var profiles = new List<SeamlessLodProfile>
        {
            new(
                SeamlessLodClass.Star,
                new[] { 0.01, 0.1, 1.0, 10.0, 50.0 },
                100.0,
                1.0e-12,
                0.01,
                0.7,
                0.3),
            new(
                SeamlessLodClass.Planet,
                new[] { 0.00005, 0.0005, 0.005, 0.05, 0.5, 5.0 },
                100.0,
                1.0e-8,
                0.05,
                0.6,
                0.4),
            new(
                SeamlessLodClass.Moon,
                new[] { 0.00002, 0.0002, 0.002, 0.02, 0.2, 2.0 },
                60.0,
                1.0e-8,
                0.05,
                0.6,
                0.4),
            new(
                SeamlessLodClass.Station,
                new[] { Km(0.05), Km(0.5), Km(5.0), Km(50.0), Km(500.0), Km(5000.0) },
                0.05,
                1.0e-9,
                0.02,
                0.6,
                0.4),
            new(
                SeamlessLodClass.Ship,
                new[] { Km(0.02), Km(0.1), Km(0.5), Km(2.0), Km(10.0), Km(100.0) },
                Km(5000.0),
                1.0e-8,
                0.02,
                0.6,
                0.4),
            new(
                SeamlessLodClass.Interior,
                new[] { Meters(0.5), Meters(1.5), Meters(4.0), Meters(12.0), Meters(40.0), Meters(120.0) },
                Meters(220.0),
                0.0,
                0.5,
                0.5,
                0.5),
            new(
                SeamlessLodClass.Surface,
                new[] { Km(0.02), Km(0.1), Km(0.5), Km(2.0), Km(10.0), Km(50.0), Km(200.0) },
                Km(2000.0),
                0.0,
                0.2,
                0.5,
                0.5),
            new(
                SeamlessLodClass.Exotic,
                new[] { 0.00008, 0.0008, 0.008, 0.08, 0.8, 8.0 },
                100.0,
                1.0e-8,
                0.05,
                0.6,
                0.4),
        };

        return new SeamlessLodPolicy(profiles);
    }
}
