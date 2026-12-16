using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Chemistry;

/// <summary>Единицы и переводы радиационных величин.</summary>
public static class RadiationUnits
{
    /// <summary>Микрозивертов в одном зиверте.</summary>
    public const double MicroSvPerSv = 1_000_000.0;

    /// <summary>Миллизивертов в одном зиверте.</summary>
    public const double MilliSvPerSv = 1_000.0;

    /// <summary>Мощность фоновой дозы при уровне радиации места 1.0, Зв/ч.</summary>
    public const double Level1DoseRateSvPerHour = 1.0;

    /// <summary>Переводит безразмерный уровень радиации места 0..1 в мощность дозы, Зв/ч.</summary>
    /// <param name="radiationLevel01">Уровень радиации 0..1.</param>
    public static double DoseRateFromLevel01(double radiationLevel01)
    {
        if (!double.IsFinite(radiationLevel01) || radiationLevel01 <= 0.0)
        {
            return 0.0;
        }

        return Math.Clamp(radiationLevel01, 0.0, 1.0) * Level1DoseRateSvPerHour;
    }

    /// <summary>Переводит мощность дозы, Зв/ч, в микрозиверты в час.</summary>
    /// <param name="svPerHour">Мощность дозы, Зв/ч.</param>
    public static double ToMicroSvPerHour(double svPerHour)
        => double.IsFinite(svPerHour) && svPerHour > 0.0 ? svPerHour * MicroSvPerSv : 0.0;
}

/// <summary>Детерминированные формулы радиоактивного распада.</summary>
public static class DecayModel
{
    /// <summary>Натуральный логарифм двух.</summary>
    public const double Ln2 = 0.6931471805599453;

    /// <summary>Оставшаяся доля активности <c>2^(−t/T½) = exp(−ln2·t/T½)</c>.</summary>
    /// <param name="halfLifeSeconds">Период полураспада, с (бесконечный/некорректный — без распада).</param>
    /// <param name="elapsedSeconds">Прошедшее время, с (нечисловое/≤ 0 — 0).</param>
    public static double RemainingFraction(double halfLifeSeconds, double elapsedSeconds)
    {
        if (!double.IsFinite(halfLifeSeconds) || halfLifeSeconds <= 0.0)
        {
            return 1.0;
        }

        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0.0)
        {
            return 1.0;
        }

        double exponent = -Ln2 * (elapsedSeconds / halfLifeSeconds);
        if (exponent < -700.0)
        {
            return 0.0;
        }

        double fraction = Math.Exp(exponent);
        return double.IsFinite(fraction) ? Math.Clamp(fraction, 0.0, 1.0) : 0.0;
    }

    /// <summary>Активность после времени t: <c>A(t) = A0·2^(−t/T½)</c>, Бк.</summary>
    /// <param name="initialActivityBq">Начальная активность, Бк.</param>
    /// <param name="halfLifeSeconds">Период полураспада, с.</param>
    /// <param name="elapsedSeconds">Прошедшее время, с.</param>
    public static double ActivityAfter(double initialActivityBq, double halfLifeSeconds, double elapsedSeconds)
    {
        if (!double.IsFinite(initialActivityBq) || initialActivityBq <= 0.0)
        {
            return 0.0;
        }

        return initialActivityBq * RemainingFraction(halfLifeSeconds, elapsedSeconds);
    }
}

/// <summary>Справочные данные радионуклида для расчёта внешней дозы и удельной активности.</summary>
/// <param name="IsotopeId">Идентификатор изотопа (например, «Co-60»).</param>
/// <param name="DecayKind">Виды излучения при распаде.</param>
/// <param name="ExternalKind">Доминирующий вид внешнего излучения.</param>
/// <param name="GammaDoseConstantSvM2PerHourPerBq">Керма-постоянная/дозовая постоянная, Зв·м²/(ч·Бк).</param>
/// <param name="SpecificActivityBqPerKg">Удельная активность, Бк/кг.</param>
/// <param name="HalfLifeSeconds">Период полураспада, с.</param>
public sealed record RadionuclideData(
    string IsotopeId,
    RadiationKind DecayKind,
    RadiationKind ExternalKind,
    double GammaDoseConstantSvM2PerHourPerBq,
    double SpecificActivityBqPerKg,
    double HalfLifeSeconds);

/// <summary>Каталог значимых радионуклидов с расчётом удельной активности из периодической таблицы.</summary>
public static class RadionuclideCatalog
{
    private const double Avogadro = 6.02214076e23;
    private static readonly Dictionary<string, RadionuclideData> ById = Build();

    /// <summary>Все курируемые радионуклиды в детерминированном порядке.</summary>
    public static IReadOnlyList<RadionuclideData> All
    {
        get
        {
            var list = new List<RadionuclideData>(ById.Values);
            list.Sort((a, b) => string.CompareOrdinal(a.IsotopeId, b.IsotopeId));
            return list;
        }
    }

    /// <summary>Получает радионуклид по идентификатору изотопа (без учёта регистра id приводится к каноническому виду).</summary>
    /// <param name="isotopeId">Идентификатор изотопа, например «Cs-137».</param>
    /// <param name="data">Данные радионуклида или <see langword="null"/>.</param>
    public static bool TryGet(string? isotopeId, out RadionuclideData? data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(isotopeId))
        {
            return false;
        }

        string key = CanonicalId(isotopeId);
        if (ById.TryGetValue(key, out RadionuclideData? found))
        {
            data = found;
            return true;
        }

        return false;
    }

    /// <summary>Возвращает радионуклид по id; для известного радиоактивного изотопа вне каталога строит оценку.</summary>
    /// <param name="isotopeId">Идентификатор изотопа.</param>
    /// <exception cref="ArgumentException">Изотоп не найден или стабилен.</exception>
    public static RadionuclideData Resolve(string isotopeId)
    {
        if (TryGet(isotopeId, out RadionuclideData? data) && data is not null)
        {
            return data;
        }

        if (!PeriodicTable.TryFindIsotope(isotopeId, out ElementData? element, out IsotopeData? isotope)
            || element is null
            || isotope is null)
        {
            throw new ArgumentException($"Неизвестный изотоп: '{isotopeId}'.", nameof(isotopeId));
        }

        if (isotope.IsStable)
        {
            throw new ArgumentException($"Изотоп '{isotope.Id}' стабилен и не является радионуклидом.", nameof(isotopeId));
        }

        RadiationKind decayKind = isotope.DecayMode switch
        {
            DecayMode.Alpha => RadiationKind.Alpha,
            DecayMode.BetaMinus => RadiationKind.Beta,
            DecayMode.BetaPlus => RadiationKind.Beta,
            DecayMode.ElectronCapture => RadiationKind.Gamma,
            DecayMode.Gamma => RadiationKind.Gamma,
            DecayMode.SpontaneousFission => RadiationKind.Neutron | RadiationKind.Gamma,
            _ => RadiationKind.Gamma,
        };
        RadiationKind externalKind = decayKind == RadiationKind.Gamma
            ? RadiationKind.Gamma
            : decayKind == RadiationKind.Alpha
                ? RadiationKind.Alpha
                : decayKind == RadiationKind.Beta
                    ? RadiationKind.Beta
                    : RadiationKind.Gamma;
        double specific = SpecificActivityBqPerKg(isotope);
        return new RadionuclideData(isotope.Id, decayKind, externalKind, 0.0, specific, isotope.HalfLifeSeconds);
    }

    /// <summary>Удельная активность изотопа <c>a = ln2·N_A·1000/(M·T½)</c>, Бк/кг.</summary>
    /// <param name="isotope">Данные изотопа.</param>
    public static double SpecificActivityBqPerKg(IsotopeData isotope)
    {
        ArgumentNullException.ThrowIfNull(isotope);
        if (isotope.IsStable || !double.IsFinite(isotope.HalfLifeSeconds) || isotope.HalfLifeSeconds <= 0.0 || isotope.MassNumber <= 0)
        {
            return 0.0;
        }

        double atomsPerKg = (1000.0 / isotope.MassNumber) * Avogadro;
        double lambda = DecayModel.Ln2 / isotope.HalfLifeSeconds;
        double activity = atomsPerKg * lambda;
        return double.IsFinite(activity) && activity > 0.0 ? activity : 0.0;
    }

    /// <summary>Удельная активность по идентификатору изотопа, Бк/кг (0 для стабильного/неизвестного).</summary>
    /// <param name="isotopeId">Идентификатор изотопа.</param>
    public static double SpecificActivityBqPerKg(string? isotopeId)
    {
        return PeriodicTable.TryFindIsotope(isotopeId, out _, out IsotopeData? isotope) && isotope is not null
            ? SpecificActivityBqPerKg(isotope)
            : 0.0;
    }

    private static string CanonicalId(string id)
    {
        string trimmed = id.Trim();
        if (PeriodicTable.TryFindIsotope(trimmed, out _, out IsotopeData? isotope) && isotope is not null)
        {
            return isotope.Id;
        }

        return trimmed;
    }

    private static Dictionary<string, RadionuclideData> Build()
    {
        var map = new Dictionary<string, RadionuclideData>(StringComparer.Ordinal);
        Add(map, "H-3", RadiationKind.Beta, RadiationKind.Beta, 0.0);
        Add(map, "C-14", RadiationKind.Beta, RadiationKind.Beta, 0.0);
        Add(map, "N-16", RadiationKind.Beta | RadiationKind.Gamma, RadiationKind.Gamma, 4.0e-13);
        Add(map, "Na-24", RadiationKind.Beta | RadiationKind.Gamma, RadiationKind.Gamma, 2.0e-13);
        Add(map, "P-32", RadiationKind.Beta, RadiationKind.Beta, 0.0);
        Add(map, "Co-60", RadiationKind.Beta | RadiationKind.Gamma, RadiationKind.Gamma, 3.5e-13);
        Add(map, "Cu-64", RadiationKind.Beta | RadiationKind.Gamma, RadiationKind.Gamma, 5.0e-14);
        Add(map, "Sr-90", RadiationKind.Beta, RadiationKind.Beta, 0.0);
        Add(map, "Y-90", RadiationKind.Beta, RadiationKind.Beta, 0.0);
        Add(map, "Tc-99", RadiationKind.Beta, RadiationKind.Beta, 0.0);
        Add(map, "I-131", RadiationKind.Beta | RadiationKind.Gamma, RadiationKind.Gamma, 5.9e-14);
        Add(map, "Cs-137", RadiationKind.Beta | RadiationKind.Gamma, RadiationKind.Gamma, 8.0e-14);
        Add(map, "Pb-210", RadiationKind.Beta, RadiationKind.Beta, 0.0);
        Add(map, "Po-210", RadiationKind.Alpha, RadiationKind.Alpha, 0.0);
        Add(map, "Rn-222", RadiationKind.Alpha, RadiationKind.Alpha, 0.0);
        Add(map, "Ra-226", RadiationKind.Alpha | RadiationKind.Gamma, RadiationKind.Gamma, 1.95e-13);
        Add(map, "U-235", RadiationKind.Alpha | RadiationKind.Gamma, RadiationKind.Gamma, 1.0e-15);
        Add(map, "U-238", RadiationKind.Alpha | RadiationKind.Gamma, RadiationKind.Gamma, 1.0e-15);
        Add(map, "Pu-239", RadiationKind.Alpha, RadiationKind.Alpha, 0.0);
        Add(map, "Am-241", RadiationKind.Alpha | RadiationKind.Gamma, RadiationKind.Gamma, 1.0e-15);
        Add(map, "Au-198", RadiationKind.Beta | RadiationKind.Gamma, RadiationKind.Gamma, 2.0e-13);
        return map;
    }

    private static void Add(
        Dictionary<string, RadionuclideData> map,
        string isotopeId,
        RadiationKind decayKind,
        RadiationKind externalKind,
        double gammaConstant)
    {
        if (!PeriodicTable.TryFindIsotope(isotopeId, out _, out IsotopeData? isotope) || isotope is null)
        {
            throw new InvalidOperationException($"Радионуклид '{isotopeId}' отсутствует в периодической таблице.");
        }

        if (isotope.IsStable)
        {
            throw new InvalidOperationException($"Радионуклид '{isotopeId}' отмечен как стабильный.");
        }

        map.Add(
            isotope.Id,
            new RadionuclideData(
                isotope.Id,
                decayKind,
                externalKind,
                gammaConstant,
                SpecificActivityBqPerKg(isotope),
                isotope.HalfLifeSeconds));
    }
}

/// <summary>Слой экранирования: среда и толщина.</summary>
/// <param name="Medium">Материал/среда.</param>
/// <param name="ThicknessMeters">Толщина, м (нечисловое/≤ 0 — без ослабления).</param>
public sealed record ShieldingLayer(MediumKind Medium, double ThicknessMeters);

/// <summary>Модель ослабления излучения средами (массовые слои половинного ослабления).</summary>
public static class RadiationShielding
{
    /// <summary>Плотность среды/материала, кг/м³.</summary>
    /// <param name="medium">Среда.</param>
    public static double DensityKgPerM3(MediumKind medium) => medium switch
    {
        MediumKind.Vacuum => 0.0,
        MediumKind.Air => 1.225,
        MediumKind.Water => 1000.0,
        MediumKind.Regolith => 1600.0,
        MediumKind.Metal => 7800.0,
        MediumKind.Lead => 11340.0,
        MediumKind.Spacesuit => 1200.0,
        _ => 0.0,
    };

    /// <summary>Массовая толщина слоя, кг/м².</summary>
    /// <param name="medium">Среда.</param>
    /// <param name="thicknessMeters">Толщина, м.</param>
    public static double ArealDensityKgPerM2(MediumKind medium, double thicknessMeters)
    {
        if (!double.IsFinite(thicknessMeters) || thicknessMeters <= 0.0)
        {
            return 0.0;
        }

        double density = DensityKgPerM3(medium);
        return density > 0.0 ? density * thicknessMeters : 0.0;
    }

    /// <summary>Слой половинного ослабления для одного вида излучения и среды, кг/м².</summary>
    /// <param name="kind">Один вид излучения (без комбинаций).</param>
    /// <param name="medium">Среда.</param>
    public static double HalfValueLayerKgPerM2(RadiationKind kind, MediumKind medium)
    {
        if (medium == MediumKind.Vacuum)
        {
            return double.PositiveInfinity;
        }

        return kind switch
        {
            RadiationKind.Alpha => medium switch
            {
                MediumKind.Air => 0.02,
                MediumKind.Water => 0.005,
                MediumKind.Regolith => 0.006,
                MediumKind.Metal => 0.005,
                MediumKind.Lead => 0.004,
                MediumKind.Spacesuit => 0.003,
                _ => 0.02,
            },
            RadiationKind.Beta => medium switch
            {
                MediumKind.Air => 2.5,
                MediumKind.Water => 1.5,
                MediumKind.Regolith => 1.2,
                MediumKind.Metal => 0.8,
                MediumKind.Lead => 0.6,
                MediumKind.Spacesuit => 0.7,
                _ => 2.5,
            },
            RadiationKind.Gamma => medium switch
            {
                MediumKind.Air => 150.0,
                MediumKind.Water => 100.0,
                MediumKind.Regolith => 70.0,
                MediumKind.Metal => 90.0,
                MediumKind.Lead => 80.0,
                MediumKind.Spacesuit => 120.0,
                _ => 150.0,
            },
            RadiationKind.Neutron => medium switch
            {
                MediumKind.Air => 250.0,
                MediumKind.Water => 60.0,
                MediumKind.Regolith => 80.0,
                MediumKind.Metal => 150.0,
                MediumKind.Lead => 180.0,
                MediumKind.Spacesuit => 90.0,
                _ => 250.0,
            },
            _ => double.PositiveInfinity,
        };
    }

    /// <summary>
    /// Коэффициент пропускания <c>exp(−ln2·d_масс/HVL)</c> для вида излучения и слоя.
    /// Для битовой маски усредняется по присутствующим видам; вакуум/нулевая толщина — 1.
    /// </summary>
    /// <param name="kind">Вид(ы) излучения.</param>
    /// <param name="medium">Среда.</param>
    /// <param name="thicknessMeters">Толщина, м.</param>
    public static double AttenuationFactor(RadiationKind kind, MediumKind medium, double thicknessMeters)
    {
        if (kind == RadiationKind.None || medium == MediumKind.Vacuum || !double.IsFinite(thicknessMeters) || thicknessMeters <= 0.0)
        {
            return 1.0;
        }

        double areal = ArealDensityKgPerM2(medium, thicknessMeters);
        if (areal <= 0.0)
        {
            return 1.0;
        }

        int bits = 0;
        double sum = 0.0;
        ReadOnlySpan<RadiationKind> singles = stackalloc RadiationKind[]
        {
            RadiationKind.Alpha,
            RadiationKind.Beta,
            RadiationKind.Gamma,
            RadiationKind.Neutron,
        };
        for (int i = 0; i < singles.Length; i++)
        {
            RadiationKind single = singles[i];
            if ((kind & single) == 0)
            {
                continue;
            }

            bits++;
            sum += SingleAttenuation(single, medium, areal);
        }

        if (bits == 0)
        {
            return 1.0;
        }

        double factor = sum / bits;
        return double.IsFinite(factor) ? Math.Clamp(factor, 0.0, 1.0) : 0.0;
    }

    /// <summary>Суммарное пропускание набора слоёв экранирования для указанного вида излучения.</summary>
    /// <param name="kind">Вид(ы) излучения.</param>
    /// <param name="layers">Слои экранирования (null/пусто — без ослабления).</param>
    public static double Transmit(RadiationKind kind, IReadOnlyList<ShieldingLayer>? layers)
    {
        if (kind == RadiationKind.None || layers is null || layers.Count == 0)
        {
            return 1.0;
        }

        double result = 1.0;
        for (int i = 0; i < layers.Count; i++)
        {
            ShieldingLayer layer = layers[i];
            if (layer is null)
            {
                continue;
            }

            result *= AttenuationFactor(kind, layer.Medium, layer.ThicknessMeters);
            if (result <= 0.0)
            {
                return 0.0;
            }
        }

        return double.IsFinite(result) ? Math.Clamp(result, 0.0, 1.0) : 0.0;
    }

    private static double SingleAttenuation(RadiationKind single, MediumKind medium, double arealKgPerM2)
    {
        double hvl = HalfValueLayerKgPerM2(single, medium);
        if (!double.IsFinite(hvl) || hvl <= 0.0)
        {
            return 1.0;
        }

        double exponent = -DecayModel.Ln2 * (arealKgPerM2 / hvl);
        if (exponent < -700.0)
        {
            return 0.0;
        }

        double factor = Math.Exp(exponent);
        return double.IsFinite(factor) ? Math.Clamp(factor, 0.0, 1.0) : 0.0;
    }
}

/// <summary>Точечный изотропный источник ионизирующего излучения.</summary>
/// <param name="Id">Идентификатор источника.</param>
/// <param name="Kind">Вид(ы) излучения, формирующие внешнюю дозу.</param>
/// <param name="ActivityBq">Активность, Бк.</param>
/// <param name="DoseRateAtOneMeterSvPerHour">Мощность дозы на расстоянии 1 м без защиты, Зв/ч.</param>
/// <param name="IsotopeOrMaterialId">Изотоп или материал-источник (может быть <see langword="null"/>).</param>
/// <param name="ObjectId">Идентификатор объекта-носителя (может быть <see langword="null"/>).</param>
/// <param name="HalfLifeSeconds">Период полураспада для распада источника; +∞ — без распада.</param>
public sealed record RadiationSource(
    string Id,
    RadiationKind Kind,
    double ActivityBq,
    double DoseRateAtOneMeterSvPerHour,
    string? IsotopeOrMaterialId = null,
    string? ObjectId = null,
    double HalfLifeSeconds = double.PositiveInfinity)
{
    /// <summary>Минимальная расчётная дистанция, м (защита от деления на ноль).</summary>
    public const double MinDistanceMeters = 0.05;

    /// <summary>Создаёт источник из радионуклида с активностью в беккерелях.</summary>
    /// <param name="isotopeId">Идентификатор изотопа (например, «Co-60»).</param>
    /// <param name="activityBq">Активность, Бк.</param>
    /// <param name="id">Идентификатор источника (null — сгенерировать из изотопа).</param>
    /// <param name="objectId">Идентификатор объекта-носителя.</param>
    public static RadiationSource FromIsotope(string isotopeId, double activityBq, string? id = null, string? objectId = null)
    {
        RadionuclideData data = RadionuclideCatalog.Resolve(isotopeId);
        double activity = double.IsFinite(activityBq) && activityBq > 0.0 ? activityBq : 0.0;
        double doseAtOneMeter = activity * data.GammaDoseConstantSvM2PerHourPerBq;
        if (!double.IsFinite(doseAtOneMeter) || doseAtOneMeter < 0.0)
        {
            doseAtOneMeter = 0.0;
        }

        return new RadiationSource(
            id ?? string.Create(CultureInfo.InvariantCulture, $"isotope:{data.IsotopeId}"),
            data.ExternalKind,
            activity,
            doseAtOneMeter,
            data.IsotopeId,
            objectId,
            data.HalfLifeSeconds);
    }

    /// <summary>Создаёт источник от материала/объекта с явной активностью и мощностью дозы на 1 м.</summary>
    /// <param name="materialId">Идентификатор материала/изотопа.</param>
    /// <param name="activityBq">Активность, Бк.</param>
    /// <param name="kind">Вид излучения.</param>
    /// <param name="doseRateAtOneMeterSvPerHour">Мощность дозы на 1 м, Зв/ч.</param>
    /// <param name="id">Идентификатор источника.</param>
    /// <param name="objectId">Идентификатор объекта.</param>
    public static RadiationSource FromMaterial(
        string materialId,
        double activityBq,
        RadiationKind kind,
        double doseRateAtOneMeterSvPerHour,
        string? id = null,
        string? objectId = null)
    {
        double dose = double.IsFinite(doseRateAtOneMeterSvPerHour) && doseRateAtOneMeterSvPerHour > 0.0
            ? doseRateAtOneMeterSvPerHour
            : 0.0;
        double activity = double.IsFinite(activityBq) && activityBq > 0.0 ? activityBq : 0.0;
        return new RadiationSource(
            id ?? $"material:{materialId}",
            kind,
            activity,
            dose,
            materialId,
            objectId,
            double.PositiveInfinity);
    }

    /// <summary>
    /// Мощность дозы на расстоянии с законом обратных квадратов и ослаблением слоями.
    /// </summary>
    /// <param name="distanceMeters">Расстояние от источника, м (нечисловое/≤ 0 прижимается к 0.05 м).</param>
    /// <param name="shielding">Слои экранирования или <see langword="null"/>.</param>
    public double DoseRateAtDistanceSvPerHour(double distanceMeters, IReadOnlyList<ShieldingLayer>? shielding = null)
    {
        if (!double.IsFinite(DoseRateAtOneMeterSvPerHour) || DoseRateAtOneMeterSvPerHour <= 0.0)
        {
            return 0.0;
        }

        double distance = double.IsFinite(distanceMeters) && distanceMeters > MinDistanceMeters
            ? distanceMeters
            : MinDistanceMeters;
        if (distance > 1.0e12)
        {
            distance = 1.0e12;
        }

        double geometric = DoseRateAtOneMeterSvPerHour / (distance * distance);
        double transmission = RadiationShielding.Transmit(Kind, shielding);
        double result = geometric * transmission;
        return double.IsFinite(result) && result > 0.0 ? result : 0.0;
    }

    /// <summary>Возвращает источник, распавшийся за указанное время (активность и доза масштабируются).</summary>
    /// <param name="elapsedSeconds">Прошедшее время, с.</param>
    public RadiationSource AfterTime(double elapsedSeconds)
    {
        double fraction = DecayModel.RemainingFraction(HalfLifeSeconds, elapsedSeconds);
        return this with
        {
            ActivityBq = ActivityBq * fraction,
            DoseRateAtOneMeterSvPerHour = DoseRateAtOneMeterSvPerHour * fraction,
        };
    }
}

/// <summary>Источник, размещённый в пространстве (метры, локальные координаты).</summary>
/// <param name="Source">Источник.</param>
/// <param name="PositionMeters">Положение источника.</param>
public sealed record PlacedRadiationSource(RadiationSource Source, Vector3D PositionMeters);

/// <summary>
/// Поле радиации: фоновый уровень места (от планеты/грунта) и точечные источники.
/// </summary>
public sealed class RadiationField
{
    /// <summary>Фоновая мощность дозы места, Зв/ч.</summary>
    public double BackgroundDoseRateSvPerHour { get; }

    /// <summary>Вид фонового излучения (по умолчанию гамма).</summary>
    public RadiationKind BackgroundKind { get; }

    /// <summary>Размещённые точечные источники.</summary>
    public IReadOnlyList<PlacedRadiationSource> Sources { get; }

    /// <summary>Создаёт поле радиации с фоновым уровнем и источниками.</summary>
    /// <param name="backgroundDoseRateSvPerHour">Фоновая мощность дозы, Зв/ч (клампится ≥ 0).</param>
    /// <param name="backgroundKind">Вид фонового излучения.</param>
    /// <param name="sources">Точечные источники (null — пусто).</param>
    public RadiationField(
        double backgroundDoseRateSvPerHour,
        RadiationKind backgroundKind = RadiationKind.Gamma,
        IEnumerable<PlacedRadiationSource>? sources = null)
    {
        BackgroundDoseRateSvPerHour = double.IsFinite(backgroundDoseRateSvPerHour) && backgroundDoseRateSvPerHour > 0.0
            ? backgroundDoseRateSvPerHour
            : 0.0;
        BackgroundKind = backgroundKind;
        var list = new List<PlacedRadiationSource>();
        if (sources is not null)
        {
            foreach (PlacedRadiationSource item in sources)
            {
                if (item?.Source is not null)
                {
                    list.Add(item);
                }
            }
        }

        Sources = list.AsReadOnly();
    }

    /// <summary>Пустое поле без фона и источников.</summary>
    public static RadiationField Empty { get; } = new(0.0);

    /// <summary>Создаёт поле по безразмерному уровню радиации места 0..1 (как в EnvironmentProfile).</summary>
    /// <param name="radiationLevel01">Уровень радиации места 0..1.</param>
    /// <param name="backgroundKind">Вид фонового излучения.</param>
    /// <param name="sources">Точечные источники.</param>
    public static RadiationField FromPlaceLevel(
        double radiationLevel01,
        RadiationKind backgroundKind = RadiationKind.Gamma,
        IEnumerable<PlacedRadiationSource>? sources = null)
        => new(RadiationUnits.DoseRateFromLevel01(radiationLevel01), backgroundKind, sources);

    /// <summary>Мощность дозы в точке с учётом фона и всех источников (без ослабления слоями).</summary>
    /// <param name="positionMeters">Точка наблюдения, м.</param>
    public double DoseRateAt(Vector3D positionMeters) => DoseRateAt(positionMeters, null);

    /// <summary>Мощность дозы в точке с учётом фона и всех источников и слоёв защиты, Зв/ч.</summary>
    /// <param name="positionMeters">Точка наблюдения, м.</param>
    /// <param name="shielding">Слои экранирования (применяются и к фону, и к источникам).</param>
    public double DoseRateAt(Vector3D positionMeters, IReadOnlyList<ShieldingLayer>? shielding)
    {
        if (!double.IsFinite(positionMeters.X) || !double.IsFinite(positionMeters.Y) || !double.IsFinite(positionMeters.Z))
        {
            positionMeters = Vector3D.Zero;
        }

        double total = BackgroundDoseRateSvPerHour * RadiationShielding.Transmit(BackgroundKind, shielding);
        for (int i = 0; i < Sources.Count; i++)
        {
            PlacedRadiationSource placed = Sources[i];
            Vector3D delta = positionMeters - placed.PositionMeters;
            double distance = delta.Length;
            total += placed.Source.DoseRateAtDistanceSvPerHour(distance, shielding);
        }

        return double.IsFinite(total) && total > 0.0 ? total : 0.0;
    }
}

/// <summary>Состояние облучения: накопленная доза, заражённость и последняя мощность дозы.</summary>
public sealed class RadiationExposureState
{
    /// <summary>Максимальная учитываемая накопленная доза, Зв.</summary>
    public const double MaxAccumulatedDoseSv = 1000.0;

    /// <summary>Максимальная учитываемая заражённость, Бк.</summary>
    public const double MaxContaminationBq = 1.0e15;

    /// <summary>Накопленная эффективная доза, Зв.</summary>
    public double AccumulatedDoseSv { get; set; }

    /// <summary>Заражённость (суммарная активность на скафандре/коже), Бк.</summary>
    public double ContaminationBq { get; set; }

    /// <summary>Последняя измеренная мощность дозы, Зв/ч.</summary>
    public double LastDoseRateSvPerHour { get; set; }

    /// <summary>Клампит поля в безопасные диапазоны (NaN/∞ → 0).</summary>
    public void Clamp()
    {
        AccumulatedDoseSv = Sanitize(AccumulatedDoseSv, MaxAccumulatedDoseSv);
        ContaminationBq = Sanitize(ContaminationBq, MaxContaminationBq);
        LastDoseRateSvPerHour = Sanitize(LastDoseRateSvPerHour, double.MaxValue);
    }

    private static double Sanitize(double value, double max)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            return 0.0;
        }

        return Math.Min(value, max);
    }
}

/// <summary>Эффекты острого облучения как данные для геймплея/UI.</summary>
/// <param name="Stage">Стадия лучевой болезни.</param>
/// <param name="AccumulatedDoseSv">Накопленная доза, Зв.</param>
/// <param name="MortalityRisk01">Оценка риска летальности 0..1.</param>
/// <param name="OnsetHours">Типичное время начала симптомов, ч.</param>
/// <param name="HealthDamagePerDay">Ориентировочный урон здоровью в сутки.</param>
/// <param name="IsLethal">Летальная стадия без терапии.</param>
/// <param name="Summary">Краткое русское описание.</param>
public sealed record RadiationEffects(
    RadiationSicknessStage Stage,
    double AccumulatedDoseSv,
    double MortalityRisk01,
    double OnsetHours,
    double HealthDamagePerDay,
    bool IsLethal,
    string Summary);

/// <summary>Результат тика облучения.</summary>
/// <param name="DoseAddedSv">Добавленная доза, Зв.</param>
/// <param name="NewAccumulatedDoseSv">Новая накопленная доза, Зв.</param>
/// <param name="ContaminationAddedBq">Добавленная заражённость, Бк.</param>
/// <param name="Stage">Стадия острой лучевой болезни.</param>
/// <param name="IsLethal">Достигнута летальная доза.</param>
public sealed record RadiationTickResult(
    double DoseAddedSv,
    double NewAccumulatedDoseSv,
    double ContaminationAddedBq,
    RadiationSicknessStage Stage,
    bool IsLethal);

/// <summary>Пороговая модель дозы, заражённости и острой лучевой болезни (упрощённо, как данные).</summary>
public static class RadiationDoseModel
{
    /// <summary>Порог продромальных эффектов, Зв.</summary>
    public const double ProdromalThresholdSv = 0.1;

    /// <summary>Порог лёгкой лучевой болезни, Зв.</summary>
    public const double MildThresholdSv = 1.0;

    /// <summary>Порог средней лучевой болезни, Зв.</summary>
    public const double ModerateThresholdSv = 2.0;

    /// <summary>Порог тяжёлой лучевой болезни, Зв.</summary>
    public const double SevereThresholdSv = 4.0;

    /// <summary>Порог крайне тяжёлой лучевой болезни, Зв.</summary>
    public const double VerySevereThresholdSv = 6.0;

    /// <summary>Летальная доза без терапии, Зв.</summary>
    public const double LethalThresholdSv = 8.0;

    /// <summary>Дозовый коэффициент альфа-заражения, Зв/ч на Бк.</summary>
    public const double AlphaContaminationFactor = 2.0e-6;

    /// <summary>Дозовый коэффициент бета-заражения, Зв/ч на Бк.</summary>
    public const double BetaContaminationFactor = 3.0e-8;

    /// <summary>Дозовый коэффициент гамма-заражения, Зв/ч на Бк.</summary>
    public const double GammaContaminationFactor = 1.0e-8;

    /// <summary>Дозовый коэффициент нейтронного заражения, Зв/ч на Бк.</summary>
    public const double NeutronContaminationFactor = 1.0e-8;

    /// <summary>Классифицирует острую дозу по стадиям лучевой болезни.</summary>
    /// <param name="doseSv">Доза, Зв.</param>
    public static RadiationSicknessStage ClassifyAcuteDose(double doseSv)
    {
        double dose = double.IsFinite(doseSv) && doseSv > 0.0 ? doseSv : 0.0;
        if (dose >= LethalThresholdSv)
        {
            return RadiationSicknessStage.Lethal;
        }

        if (dose >= VerySevereThresholdSv)
        {
            return RadiationSicknessStage.VerySevere;
        }

        if (dose >= SevereThresholdSv)
        {
            return RadiationSicknessStage.Severe;
        }

        if (dose >= ModerateThresholdSv)
        {
            return RadiationSicknessStage.Moderate;
        }

        if (dose >= MildThresholdSv)
        {
            return RadiationSicknessStage.Mild;
        }

        return dose >= ProdromalThresholdSv
            ? RadiationSicknessStage.Prodromal
            : RadiationSicknessStage.None;
    }

    /// <summary>Возвращает табличные эффекты для накопленной дозы.</summary>
    /// <param name="doseSv">Доза, Зв.</param>
    public static RadiationEffects EvaluateEffects(double doseSv)
    {
        double dose = double.IsFinite(doseSv) && doseSv > 0.0 ? doseSv : 0.0;
        RadiationSicknessStage stage = ClassifyAcuteDose(dose);
        double mortality = Math.Clamp((dose - ModerateThresholdSv) / (LethalThresholdSv - ModerateThresholdSv), 0.0, 1.0);
        return stage switch
        {
            RadiationSicknessStage.None => new RadiationEffects(
                stage, dose, 0.0, 0.0, 0.0, false, "Доза в пределах естественного фона и безопасных норм."),
            RadiationSicknessStage.Prodromal => new RadiationEffects(
                stage, dose, 0.0, 2.0, 0.5, false, "Лёгкое недомогание и изменения крови; прогноз благоприятный."),
            RadiationSicknessStage.Mild => new RadiationEffects(
                stage, dose, mortality, 4.0, 2.0, false, "Лёгкая лучевая болезнь: слабость, тошнота, снижение лейкоцитов."),
            RadiationSicknessStage.Moderate => new RadiationEffects(
                stage, dose, mortality, 2.0, 8.0, false, "Средняя лучевая болезнь: требуется лечение и покой."),
            RadiationSicknessStage.Severe => new RadiationEffects(
                stage, dose, mortality, 0.5, 20.0, false, "Тяжёлая лучевая болезнь: высокий риск осложнений."),
            RadiationSicknessStage.VerySevere => new RadiationEffects(
                stage, dose, mortality, 0.2, 50.0, false, "Крайне тяжёлая лучевая болезнь: без терапии прогноз плохой."),
            _ => new RadiationEffects(
                stage, dose, 1.0, 0.1, 100.0, true, "Летальная доза: без немедленной помощи исход неблагоприятный."),
        };
    }

    /// <summary>Мощность дозы от поверхностной заражённости данным видом излучения, Зв/ч.</summary>
    /// <param name="contaminationBq">Заражённость, Бк.</param>
    /// <param name="kind">Вид излучения (битовая маска).</param>
    public static double ContaminationDoseRateSvPerHour(double contaminationBq, RadiationKind kind)
    {
        if (!double.IsFinite(contaminationBq) || contaminationBq <= 0.0 || kind == RadiationKind.None)
        {
            return 0.0;
        }

        double factor = 0.0;
        if ((kind & RadiationKind.Alpha) != 0)
        {
            factor += AlphaContaminationFactor;
        }

        if ((kind & RadiationKind.Beta) != 0)
        {
            factor += BetaContaminationFactor;
        }

        if ((kind & RadiationKind.Gamma) != 0)
        {
            factor += GammaContaminationFactor;
        }

        if ((kind & RadiationKind.Neutron) != 0)
        {
            factor += NeutronContaminationFactor;
        }

        double rate = contaminationBq * factor;
        return double.IsFinite(rate) && rate > 0.0 ? rate : 0.0;
    }

    /// <summary>Суммарная мощность дозы: внешнее облучение плюс доза от заражённости, Зв/ч.</summary>
    /// <param name="externalDoseRateSvPerHour">Внешняя мощность дозы, Зв/ч.</param>
    /// <param name="state">Состояние облучения (заражённость).</param>
    /// <param name="contaminationKind">Вид излучения загрязнения.</param>
    public static double GetEffectiveDoseRateSvPerHour(
        double externalDoseRateSvPerHour,
        RadiationExposureState state,
        RadiationKind contaminationKind = RadiationKind.Alpha)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Clamp();
        double external = double.IsFinite(externalDoseRateSvPerHour) && externalDoseRateSvPerHour > 0.0
            ? externalDoseRateSvPerHour
            : 0.0;
        double total = external + ContaminationDoseRateSvPerHour(state.ContaminationBq, contaminationKind);
        return double.IsFinite(total) && total > 0.0 ? total : 0.0;
    }

    /// <summary>Накапливает дозу и заражённость за шаг времени (детерминированно, с клампами).</summary>
    /// <param name="state">Состояние облучения (изменяется на месте).</param>
    /// <param name="doseRateSvPerHour">Мощность дозы, Зв/ч.</param>
    /// <param name="dtSeconds">Шаг времени, с.</param>
    /// <param name="contaminationRateBqPerSec">Скорость набора заражённости, Бк/с.</param>
    public static RadiationTickResult Tick(
        RadiationExposureState state,
        double doseRateSvPerHour,
        double dtSeconds,
        double contaminationRateBqPerSec = 0.0)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Clamp();
        if (!double.IsFinite(dtSeconds) || dtSeconds <= 0.0)
        {
            return new RadiationTickResult(
                0.0,
                state.AccumulatedDoseSv,
                0.0,
                ClassifyAcuteDose(state.AccumulatedDoseSv),
                state.AccumulatedDoseSv >= LethalThresholdSv);
        }

        double rate = double.IsFinite(doseRateSvPerHour) && doseRateSvPerHour > 0.0 ? doseRateSvPerHour : 0.0;
        double contamRate = double.IsFinite(contaminationRateBqPerSec) && contaminationRateBqPerSec > 0.0
            ? contaminationRateBqPerSec
            : 0.0;
        const double secondsPerHour = 3600.0;
        double doseAdded = rate * dtSeconds / secondsPerHour;
        if (!double.IsFinite(doseAdded) || doseAdded < 0.0)
        {
            doseAdded = 0.0;
        }

        double newDose = Math.Clamp(state.AccumulatedDoseSv + doseAdded, 0.0, RadiationExposureState.MaxAccumulatedDoseSv);
        double actualAdded = newDose - state.AccumulatedDoseSv;
        double contamAdded = contamRate * dtSeconds;
        if (!double.IsFinite(contamAdded) || contamAdded < 0.0)
        {
            contamAdded = 0.0;
        }

        double newContam = Math.Clamp(state.ContaminationBq + contamAdded, 0.0, RadiationExposureState.MaxContaminationBq);
        double actualContam = newContam - state.ContaminationBq;
        state.AccumulatedDoseSv = newDose;
        state.ContaminationBq = newContam;
        state.LastDoseRateSvPerHour = rate;
        RadiationSicknessStage stage = ClassifyAcuteDose(newDose);
        return new RadiationTickResult(
            actualAdded,
            newDose,
            actualContam,
            stage,
            newDose >= LethalThresholdSv);
    }

    /// <summary>Снимает часть заражённости (дезактивация); возвращает удалённое количество, Бк.</summary>
    /// <param name="state">Состояние облучения.</param>
    /// <param name="amountBq">Сколько Бк снять.</param>
    public static double Decontaminate(RadiationExposureState state, double amountBq)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Clamp();
        if (!double.IsFinite(amountBq) || amountBq <= 0.0)
        {
            return 0.0;
        }

        double removed = Math.Min(state.ContaminationBq, amountBq);
        state.ContaminationBq = Math.Max(0.0, state.ContaminationBq - removed);
        return removed;
    }
}

/// <summary>Показания дозиметра (данные для будущего HUD/прибора).</summary>
/// <param name="ExternalDoseRateSvPerHour">Внешняя мощность дозы, Зв/ч.</param>
/// <param name="ContaminationDoseRateSvPerHour">Мощность дозы от заражённости, Зв/ч.</param>
/// <param name="TotalDoseRateSvPerHour">Суммарная мощность дозы, Зв/ч.</param>
/// <param name="DoseRateMicroSvPerHour">Мощность дозы, мкЗв/ч.</param>
/// <param name="AccumulatedDoseSv">Накопленная доза, Зв.</param>
/// <param name="AccumulatedDoseMilliSv">Накопленная доза, мЗв.</param>
/// <param name="ContaminationBq">Заражённость, Бк.</param>
/// <param name="Stage">Стадия лучевой болезни.</param>
/// <param name="IsAlarm">Срабатывает ли порог тревоги.</param>
/// <param name="Effects">Табличные эффекты дозы.</param>
public sealed record DosimeterReading(
    double ExternalDoseRateSvPerHour,
    double ContaminationDoseRateSvPerHour,
    double TotalDoseRateSvPerHour,
    double DoseRateMicroSvPerHour,
    double AccumulatedDoseSv,
    double AccumulatedDoseMilliSv,
    double ContaminationBq,
    RadiationSicknessStage Stage,
    bool IsAlarm,
    RadiationEffects Effects);

/// <summary>Модель дозиметра: мощность дозы (мкЗв/ч), суммарная доза (мЗв), заражённость (Бк).</summary>
public static class DosimeterModel
{
    /// <summary>Порог звуковой/визуальной тревоги по мощности дозы, мкЗв/ч.</summary>
    public const double AlarmThresholdMicroSvPerHour = 100.0;

    /// <summary>Снимает показания дозиметра без изменения накопленной дозы.</summary>
    /// <param name="state">Состояние облучения.</param>
    /// <param name="field">Поле радиации.</param>
    /// <param name="positionMeters">Положение дозиметра, м.</param>
    /// <param name="shielding">Слои защиты (null — без защиты).</param>
    /// <param name="contaminationKind">Вид излучения заражённости.</param>
    public static DosimeterReading Read(
        RadiationExposureState state,
        RadiationField field,
        Vector3D positionMeters,
        IReadOnlyList<ShieldingLayer>? shielding = null,
        RadiationKind contaminationKind = RadiationKind.Alpha)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(field);
        state.Clamp();
        double external = field.DoseRateAt(positionMeters, shielding);
        double contaminationRate = RadiationDoseModel.ContaminationDoseRateSvPerHour(state.ContaminationBq, contaminationKind);
        double total = external + contaminationRate;
        if (!double.IsFinite(total) || total < 0.0)
        {
            total = 0.0;
        }

        double microSvPerHour = RadiationUnits.ToMicroSvPerHour(total);
        RadiationSicknessStage stage = RadiationDoseModel.ClassifyAcuteDose(state.AccumulatedDoseSv);
        bool alarm = microSvPerHour >= AlarmThresholdMicroSvPerHour || state.AccumulatedDoseSv >= RadiationDoseModel.MildThresholdSv;
        return new DosimeterReading(
            external,
            contaminationRate,
            total,
            microSvPerHour,
            state.AccumulatedDoseSv,
            state.AccumulatedDoseSv * RadiationUnits.MilliSvPerSv,
            state.ContaminationBq,
            stage,
            alarm,
            RadiationDoseModel.EvaluateEffects(state.AccumulatedDoseSv));
    }

    /// <summary>Выполняет тик дозиметра: измеряет поле, накапливает дозу и возвращает показания.</summary>
    /// <param name="state">Состояние облучения (изменяется на месте).</param>
    /// <param name="field">Поле радиации.</param>
    /// <param name="positionMeters">Положение дозиметра, м.</param>
    /// <param name="shielding">Слои защиты.</param>
    /// <param name="contaminationKind">Вид излучения заражённости.</param>
    /// <param name="dtSeconds">Шаг времени, с.</param>
    /// <param name="contaminationRateBqPerSec">Скорость набора заражённости, Бк/с.</param>
    public static DosimeterReading Tick(
        RadiationExposureState state,
        RadiationField field,
        Vector3D positionMeters,
        IReadOnlyList<ShieldingLayer>? shielding,
        RadiationKind contaminationKind,
        double dtSeconds,
        double contaminationRateBqPerSec = 0.0)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(field);
        state.Clamp();
        double external = field.DoseRateAt(positionMeters, shielding);
        double contaminationRate = RadiationDoseModel.ContaminationDoseRateSvPerHour(state.ContaminationBq, contaminationKind);
        double totalRate = external + contaminationRate;
        if (!double.IsFinite(totalRate) || totalRate < 0.0)
        {
            totalRate = 0.0;
        }

        RadiationDoseModel.Tick(state, totalRate, dtSeconds, contaminationRateBqPerSec);
        return Read(state, field, positionMeters, shielding, contaminationKind);
    }
}
