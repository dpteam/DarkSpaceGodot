using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Labs;

/// <summary>Орбитальная и транзитная математика для астрометрии (дни, а.е., массы/радиусы Солнца).</summary>
public static class AstrometryMath
{
    /// <summary>Дней в юлианском году.</summary>
    public const double DaysPerJulianYear = 365.25;

    /// <summary>Радиус Солнца в астрономических единицах.</summary>
    public const double SolarRadiusAu = 0.00465047;

    /// <summary>Радиусов Земли в одном радиусе Солнца.</summary>
    public const double EarthRadiiPerSolarRadius = 109.1;

    /// <summary>Доля длительности транзита, приходящаяся на вход/выход (по умолчанию).</summary>
    public const double DefaultIngressFraction = 0.12;

    /// <summary>
    /// Период кеплеровской орбиты по третьему закону Кеплера: P = 365.25·sqrt(a³ / M), дней.
    /// </summary>
    /// <param name="semiMajorAxisAu">Большая полуось, а.е.</param>
    /// <param name="starMassSolar">Масса звезды, масс Солнца.</param>
    /// <returns>Период, дней (0 при неположительных аргументах).</returns>
    public static double KeplerPeriodDays(double semiMajorAxisAu, double starMassSolar)
    {
        if (semiMajorAxisAu <= 0.0 || starMassSolar <= 0.0)
        {
            return 0.0;
        }

        return DaysPerJulianYear * Math.Sqrt((semiMajorAxisAu * semiMajorAxisAu * semiMajorAxisAu) / starMassSolar);
    }

    /// <summary>
    /// Длительность центрального транзита: T ≈ (P/π)·(R★/a)·sqrt(1 − b²), дней.
    /// </summary>
    /// <param name="periodDays">Орбитальный период, дней.</param>
    /// <param name="semiMajorAxisAu">Большая полуось, а.е.</param>
    /// <param name="starRadiusSolar">Радиус звезды, радиусов Солнца.</param>
    /// <param name="impactParameter">Прицельный параметр b (0 — центральный транзит).</param>
    /// <returns>Длительность транзита, дней.</returns>
    public static double TransitDurationDays(double periodDays, double semiMajorAxisAu, double starRadiusSolar, double impactParameter)
    {
        if (periodDays <= 0.0 || semiMajorAxisAu <= 0.0 || starRadiusSolar <= 0.0)
        {
            return 0.0;
        }

        double radiusRatio = starRadiusSolar * SolarRadiusAu / semiMajorAxisAu;
        double b = Math.Clamp(Math.Abs(impactParameter), 0.0, 1.0);
        return (periodDays / Math.PI) * radiusRatio * Math.Sqrt(1.0 - (b * b));
    }

    /// <summary>Глубина транзита (Rp/R★)².</summary>
    /// <param name="planetRadius">Радиус планеты (в тех же единицах, что и радиус звезды).</param>
    /// <param name="starRadius">Радиус звезды.</param>
    public static double TransitDepth(double planetRadius, double starRadius)
        => starRadius <= 0.0 ? 0.0 : (planetRadius / starRadius) * (planetRadius / starRadius);

    /// <summary>
    /// Нормированный поток звезды в момент времени с трапецеидальным профилем транзита:
    /// центр k-го транзита в epoch + k·P, плоское дно и линейные вход/выход.
    /// </summary>
    /// <param name="timeDays">Время, дней.</param>
    /// <param name="periodDays">Период, дней.</param>
    /// <param name="depth">Глубина транзита (доля потока).</param>
    /// <param name="durationDays">Полная длительность транзита, дней.</param>
    /// <param name="epochDays">Момент центра первого транзита, дней.</param>
    /// <param name="ingressFraction">Доля длительности на вход/выход (0..0.5).</param>
    /// <returns>Поток (1.0 вне транзита).</returns>
    public static double TransitFlux(
        double timeDays,
        double periodDays,
        double depth,
        double durationDays,
        double epochDays,
        double ingressFraction = DefaultIngressFraction)
    {
        if (periodDays <= 0.0 || durationDays <= 0.0 || depth <= 0.0)
        {
            return 1.0;
        }

        double half = durationDays * 0.5;
        double ingress = Math.Clamp(ingressFraction, 0.0, 0.5) * durationDays;
        double offset = (timeDays - epochDays) / periodDays;
        double k = Math.Floor(offset + 0.5);
        double center = epochDays + (k * periodDays);
        double distance = Math.Abs(timeDays - center);
        if (distance >= half)
        {
            return 1.0;
        }

        double dip;
        if (ingress <= 0.0 || distance <= half - ingress)
        {
            dip = depth;
        }
        else
        {
            dip = depth * Math.Clamp((half - distance) / ingress, 0.0, 1.0);
        }

        return 1.0 - Math.Clamp(dip, 0.0, 1.0);
    }

    /// <summary>Радиус планеты в радиусах Земли по отношению радиусов и радиусу звезды в радиусах Солнца.</summary>
    /// <param name="radiusRatio">Rp/R★.</param>
    /// <param name="starRadiusSolar">Радиус звезды, радиусов Солнца.</param>
    public static double PlanetRadiusEarth(double radiusRatio, double starRadiusSolar)
        => radiusRatio * starRadiusSolar * EarthRadiiPerSolarRadius;
}

/// <summary>Одно измерение кривой блеска (момент времени в днях и нормированный поток).</summary>
/// <param name="TimeDays">Время наблюдения, дней.</param>
/// <param name="Flux">Измеренный поток (с шумом).</param>
public readonly record struct LabFluxSample(double TimeDays, double Flux);

/// <summary>
/// Мини-лаборатория «Телескоп: астрометрия»: наблюдение кривой блеска с транзитами экзопланеты,
/// подбор орбитального периода и глубины транзита.
/// </summary>
/// <remarks>
/// <para>
/// Параметры системы выводятся из сида: масса звезды, большая полуось, радиус звезды, прицельный
/// параметр, отношение радиусов и эпоха. Период считается по третьему закону Кеплера, длительность
/// транзита — по R★/a и b, глубина — (Rp/R★)². Наблюдения идут с шагом 0.0025 суток за кадр
/// (умножается на темп времени 1×/4×/10×), шум отображения — детерминированный гауссов из
/// <see cref="LabNoise"/>.
/// </para>
/// <para>
/// Игрок настраивает оценки периода (шаг 0.02 сут) и глубины (шаг 0.00025) и подтверждает
/// измерение. Успех — обе ошибки в допуске; частичный результат — в пределах трёх допусков или
/// истёкшее время при точных оценках; иначе провал.
/// </para>
/// </remarks>
public sealed class TelescopeAstrometryLab : LabSession
{
    /// <summary>Шаг изменения оценки периода за нажатие, суток.</summary>
    public const double PeriodStepDays = 0.02;

    /// <summary>Шаг изменения оценки глубины за нажатие.</summary>
    public const double DepthStep = 0.00025;

    /// <summary>Минимальная оценка периода, суток.</summary>
    public const double MinPeriodDays = 0.5;

    /// <summary>Максимальная оценка периода, суток.</summary>
    public const double MaxPeriodDays = 6.0;

    /// <summary>Минимальная оценка глубины.</summary>
    public const double MinDepth = 0.001;

    /// <summary>Максимальная оценка глубины.</summary>
    public const double MaxDepth = 0.05;

    /// <summary>Базовый шаг времени наблюдения за кадр (при темпе 1×), суток.</summary>
    public const double BaseDaysPerFrame = 0.0025;

    /// <summary>Максимальное число хранимых измерений кривой блеска.</summary>
    public const int MaxSamples = 4096;

    private const double StarMassMinSolar = 0.8;
    private const double StarMassSpanSolar = 0.5;
    private const double SemiMajorAxisMinAu = 0.028;
    private const double SemiMajorAxisSpanAu = 0.020;
    private const double StarRadiusMinSolar = 0.85;
    private const double StarRadiusSpanSolar = 0.30;
    private const double ImpactMax = 0.55;
    private const double RadiusRatioMin = 0.055;
    private const double RadiusRatioSpan = 0.075;
    private const double EpochMinDays = 0.6;
    private const double EpochSpanDays = 1.2;
    private const double NoiseBase = 0.0003;
    private const double NoisePerDifficulty = 0.0001;
    private const double PartialFactor = 3.0;
    private const double FailFactor = 6.0;
    private const double HotJupiterEarthRadii = 11.0;
    private const double WarmNeptuneEarthRadii = 6.5;

    private static readonly double[] WarpOptions = { 1.0, 4.0, 10.0 };

    private readonly List<LabFluxSample> _samples = new();
    private readonly double _noiseSigma;
    private double _simTimeDays;
    private int _warpIndex;
    private double _periodEstimateDays;
    private double _depthEstimate;

    /// <summary>Создаёт сессию астрометрии; параметры системы и начальные оценки выводятся из сида.</summary>
    /// <param name="config">Конфигурация сессии.</param>
    public TelescopeAstrometryLab(LabSessionConfig config)
        : base(config)
    {
        var setup = new DeterministicRandom(
            LabSeeds.Derive(config.Seed, "lab-telescope_astrometry-setup", unchecked((ulong)config.Difficulty), unchecked((ulong)config.Variant)));
        StarMassSolar = Round(StarMassMinSolar + (StarMassSpanSolar * setup.NextDouble()), 3);
        SemiMajorAxisAu = Round(SemiMajorAxisMinAu + (SemiMajorAxisSpanAu * setup.NextDouble()), 4);
        StarRadiusSolar = Round(StarRadiusMinSolar + (StarRadiusSpanSolar * setup.NextDouble()), 3);
        ImpactParameter = Round(ImpactMax * setup.NextDouble(), 3);
        RadiusRatio = Round(RadiusRatioMin + (RadiusRatioSpan * setup.NextDouble()), 4);
        EpochDays = Round(EpochMinDays + (EpochSpanDays * setup.NextDouble()), 3);

        TruePeriodDays = Round(AstrometryMath.KeplerPeriodDays(SemiMajorAxisAu, StarMassSolar), 4);
        TrueTransitDurationDays = Round(
            AstrometryMath.TransitDurationDays(TruePeriodDays, SemiMajorAxisAu, StarRadiusSolar, ImpactParameter),
            4);
        TrueTransitDepth = Round(RadiusRatio * RadiusRatio, 5);
        PlanetRadiusEarth = Round(AstrometryMath.PlanetRadiusEarth(RadiusRatio, StarRadiusSolar), 2);

        PeriodToleranceRelative = Difficulty switch
        {
            1 => 0.025,
            2 => 0.018,
            _ => 0.012,
        };
        DepthToleranceRelative = Difficulty switch
        {
            1 => 0.10,
            2 => 0.08,
            _ => 0.065,
        };
        _noiseSigma = NoiseBase + (NoisePerDifficulty * (Difficulty - 1));

        var init = new DeterministicRandom(
            LabSeeds.Derive(config.Seed, "lab-telescope_astrometry-init", unchecked((ulong)config.Difficulty), unchecked((ulong)config.Variant)));
        _periodEstimateDays = Round(0.8 + (2.4 * init.NextDouble()), 2);
        _depthEstimate = Round(0.004 + (0.012 * init.NextDouble()), 4);
        _simTimeDays = 0.0;
        _samples.Add(new LabFluxSample(0.0, Round(ObservedFluxAt(0.0), 6)));
    }

    /// <summary>Доступные темпы времени наблюдения.</summary>
    public static IReadOnlyList<double> WarpOptionsList => WarpOptions;

    /// <summary>Масса звезды, масс Солнца (параметр эксперимента).</summary>
    public double StarMassSolar { get; }

    /// <summary>Большая полуось орбиты, а.е. (параметр эксперимента).</summary>
    public double SemiMajorAxisAu { get; }

    /// <summary>Радиус звезды, радиусов Солнца (параметр эксперимента).</summary>
    public double StarRadiusSolar { get; }

    /// <summary>Прицельный параметр транзита b (параметр эксперимента).</summary>
    public double ImpactParameter { get; }

    /// <summary>Отношение радиусов Rp/R★ (параметр эксперимента).</summary>
    public double RadiusRatio { get; }

    /// <summary>Истинный орбитальный период, суток (параметр эксперимента).</summary>
    public double TruePeriodDays { get; }

    /// <summary>Истинная глубина транзита (параметр эксперимента).</summary>
    public double TrueTransitDepth { get; }

    /// <summary>Истинная длительность транзита, суток (параметр эксперимента).</summary>
    public double TrueTransitDurationDays { get; }

    /// <summary>Эпоха (центр первого транзита), суток от начала наблюдений (параметр эксперимента).</summary>
    public double EpochDays { get; }

    /// <summary>Радиус планеты в радиусах Земли (параметр эксперимента).</summary>
    public double PlanetRadiusEarth { get; }

    /// <summary>Относительный допуск ошибки периода для успеха.</summary>
    public double PeriodToleranceRelative { get; }

    /// <summary>Относительный допуск ошибки глубины для успеха.</summary>
    public double DepthToleranceRelative { get; }

    /// <summary>Среднеквадратичное отклонение шума измерения потока.</summary>
    public double NoiseSigma => _noiseSigma;

    /// <summary>Смоделированное время наблюдений, суток.</summary>
    public double SimTimeDays => _simTimeDays;

    /// <summary>Текущий множитель темпа времени.</summary>
    public double Warp => WarpOptions[_warpIndex];

    /// <summary>Индекс темпа времени в <see cref="WarpOptionsList"/>.</summary>
    public int WarpIndex => _warpIndex;

    /// <summary>Текущая оценка периода, суток.</summary>
    public double PeriodEstimateDays => _periodEstimateDays;

    /// <summary>Текущая оценка глубины транзита (доля потока).</summary>
    public double DepthEstimate => _depthEstimate;

    /// <summary>Накопленные измерения кривой блеска.</summary>
    public IReadOnlyList<LabFluxSample> Samples => _samples;

    /// <summary>Идентификатор открытия по классу планеты (super_earth / warm_neptune / hot_jupiter).</summary>
    public string PlanetClassId
    {
        get
        {
            if (PlanetRadiusEarth >= HotJupiterEarthRadii)
            {
                return "astro_hot_jupiter";
            }

            return PlanetRadiusEarth >= WarmNeptuneEarthRadii ? "astro_warm_neptune" : "astro_super_earth";
        }
    }

    /// <summary>Название класса планеты для UI.</summary>
    public string PlanetClassTitle => PlanetClassId switch
    {
        "astro_hot_jupiter" => "Горячий юпитер",
        "astro_warm_neptune" => "Тёплый нептун",
        _ => "Сверхземля",
    };

    /// <summary>Модельный (без шума) поток в текущий момент наблюдений.</summary>
    public double TrueFlux => TrueFluxAt(_simTimeDays);

    /// <summary>Измеренный (с шумом) поток в текущий момент наблюдений.</summary>
    public double CurrentFlux => ObservedFluxAt(_simTimeDays);

    /// <inheritdoc />
    public override string StatusText
    {
        get
        {
            if (IsFinished)
            {
                return Summary;
            }

            return string.Create(
                CultureInfo.InvariantCulture,
                $"t {_simTimeDays:F2} сут · P {_periodEstimateDays:F2} сут · глубина {_depthEstimate * 100.0:F2}% · темп x{Warp:F0}");
        }
    }

    /// <summary>Модельный поток звезды в произвольный момент времени (дней).</summary>
    /// <param name="timeDays">Время, дней.</param>
    public double TrueFluxAt(double timeDays)
        => AstrometryMath.TransitFlux(timeDays, TruePeriodDays, TrueTransitDepth, TrueTransitDurationDays, EpochDays);

    /// <inheritdoc />
    protected override bool OnAction(LabAction action)
    {
        switch (action.Kind)
        {
            case LabActionKind.Up:
                return SetPeriodEstimate(_periodEstimateDays + PeriodStepDays);
            case LabActionKind.Down:
                return SetPeriodEstimate(_periodEstimateDays - PeriodStepDays);
            case LabActionKind.Right:
                return SetDepthEstimate(_depthEstimate + DepthStep);
            case LabActionKind.Left:
                return SetDepthEstimate(_depthEstimate - DepthStep);
            case LabActionKind.Primary:
                Evaluate(timedOut: false);
                return true;
            case LabActionKind.Secondary:
                _warpIndex = (_warpIndex + 1) % WarpOptions.Length;
                return true;
            default:
                return false;
        }
    }

    /// <inheritdoc />
    protected override void OnStepFrame()
    {
        _simTimeDays = Round(_simTimeDays + (BaseDaysPerFrame * Warp), 6);
        if (_samples.Count < MaxSamples)
        {
            _samples.Add(new LabFluxSample(_simTimeDays, Round(ObservedFluxAt(_simTimeDays), 6)));
        }
    }

    /// <inheritdoc />
    protected override void OnTimeout() => Evaluate(timedOut: true);

    private double ObservedFluxAt(double timeDays)
    {
        double noise = LabNoise.Gaussian(Seed, "astro-flux", Frame) * _noiseSigma;
        double flux = TrueFluxAt(timeDays) + noise;
        return Math.Clamp(flux, 0.0, 2.0);
    }

    private bool SetPeriodEstimate(double value)
    {
        double next = Round(Math.Clamp(value, MinPeriodDays, MaxPeriodDays), 4);
        if (Math.Abs(next - _periodEstimateDays) < 1e-9)
        {
            return false;
        }

        _periodEstimateDays = next;
        return true;
    }

    private bool SetDepthEstimate(double value)
    {
        double next = Round(Math.Clamp(value, MinDepth, MaxDepth), 6);
        if (Math.Abs(next - _depthEstimate) < 1e-12)
        {
            return false;
        }

        _depthEstimate = next;
        return true;
    }

    private void Evaluate(bool timedOut)
    {
        double periodError = Math.Abs(_periodEstimateDays - TruePeriodDays) / TruePeriodDays;
        double depthError = Math.Abs(_depthEstimate - TrueTransitDepth) / TrueTransitDepth;
        double periodTolerance = PeriodToleranceRelative;
        double depthTolerance = DepthToleranceRelative;

        if (periodError <= periodTolerance && depthError <= depthTolerance)
        {
            double periodQuality = Clamp01(1.0 - (periodError / periodTolerance));
            double depthQuality = Clamp01(1.0 - (depthError / depthTolerance));
            if (!timedOut)
            {
                int score = 600 + (int)Math.Round((200.0 * periodQuality) + (200.0 * depthQuality), MidpointRounding.AwayFromZero);
                string discoveryId = PlanetClassId;
                AddDiscovery(discoveryId);
                Finish(
                    LabOutcome.Success,
                    score,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Транзит подтверждён: P = {TruePeriodDays:F3} сут (оценка {_periodEstimateDays:F2}), глубина {TrueTransitDepth * 100.0:F2}% (оценка {_depthEstimate * 100.0:F2}%); {PlanetClassTitle}, Rp = {PlanetRadiusEarth:F1} рад. Земли."));
                return;
            }

            int partialScore = 280 + (int)Math.Round((140.0 * periodQuality) + (140.0 * depthQuality), MidpointRounding.AwayFromZero);
            Finish(
                LabOutcome.Partial,
                partialScore,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Время вышло: оценки P = {_periodEstimateDays:F2} сут и глубина {_depthEstimate * 100.0:F2}% в допуске, но измерение не подтверждено."));
            return;
        }

        if (periodError <= periodTolerance * PartialFactor && depthError <= depthTolerance * PartialFactor)
        {
            double periodCloseness = Clamp01(1.0 - (periodError / (periodTolerance * PartialFactor)));
            double depthCloseness = Clamp01(1.0 - (depthError / (depthTolerance * PartialFactor)));
            int score = 250 + (int)Math.Round((125.0 * periodCloseness) + (125.0 * depthCloseness), MidpointRounding.AwayFromZero);
            Finish(
                LabOutcome.Partial,
                score,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Измерение неточное: P = {_periodEstimateDays:F2} сут (истинный {TruePeriodDays:F2}), глубина {_depthEstimate * 100.0:F2}% (истинная {TrueTransitDepth * 100.0:F2}%)."));
            return;
        }

        double failPeriod = Clamp01(1.0 - (periodError / (periodTolerance * FailFactor)));
        double failDepth = Clamp01(1.0 - (depthError / (depthTolerance * FailFactor)));
        int failScore = (int)Math.Round(150.0 * 0.5 * (failPeriod + failDepth), MidpointRounding.AwayFromZero);
        Finish(
            LabOutcome.Fail,
            failScore,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Измерение грубо ошибочно: P = {_periodEstimateDays:F2} сут (истинный {TruePeriodDays:F2}), глубина {_depthEstimate * 100.0:F2}% (истинная {TrueTransitDepth * 100.0:F2}%)."));
    }
}
