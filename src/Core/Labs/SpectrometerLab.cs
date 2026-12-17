using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Labs;

/// <summary>Эталонный спектр химического элемента (длины волн эмиссионных линий, нм).</summary>
public sealed class SpectralElement
{
    /// <summary>Строковый идентификатор (латиницей, строчными).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Химический символ.</summary>
    public string Symbol { get; init; } = string.Empty;

    /// <summary>Название элемента.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Отсортированные длины волн эталонных линий, нм.</summary>
    public IReadOnlyList<double> LinesNm { get; init; } = Array.Empty<double>();
}

/// <summary>Каталог эталонных спектров и функции сравнения линий.</summary>
public static class SpectralCatalog
{
    /// <summary>Максимальное учитываемое расхождение линии при оценке остатка, нм.</summary>
    public const double MaxResidualNm = 50.0;

    private static readonly SpectralElement[] Elements =
    {
        new SpectralElement { Id = "hydrogen", Symbol = "H", Title = "Водород", LinesNm = new[] { 410.3, 434.0, 486.1, 656.3 } },
        new SpectralElement { Id = "helium", Symbol = "He", Title = "Гелий", LinesNm = new[] { 447.2, 471.3, 501.6, 587.6, 667.8 } },
        new SpectralElement { Id = "sodium", Symbol = "Na", Title = "Натрий", LinesNm = new[] { 466.5, 498.3, 568.8, 589.3, 615.4 } },
        new SpectralElement { Id = "neon", Symbol = "Ne", Title = "Неон", LinesNm = new[] { 540.1, 594.5, 614.3, 650.7, 703.2 } },
        new SpectralElement { Id = "mercury", Symbol = "Hg", Title = "Ртуть", LinesNm = new[] { 404.7, 435.8, 546.1, 577.1, 579.2 } },
        new SpectralElement { Id = "lithium", Symbol = "Li", Title = "Литий", LinesNm = new[] { 413.3, 460.3, 497.2, 610.4, 670.8 } },
        new SpectralElement { Id = "argon", Symbol = "Ar", Title = "Аргон", LinesNm = new[] { 415.9, 420.1, 696.5, 706.7, 738.4, 750.4 } },
        new SpectralElement { Id = "calcium", Symbol = "Ca", Title = "Кальций", LinesNm = new[] { 422.7, 430.3, 445.5, 527.0, 643.9, 714.8 } },
    };

    /// <summary>Все элементы каталога в фиксированном порядке.</summary>
    public static IReadOnlyList<SpectralElement> All => Elements;

    /// <summary>
    /// Среднее расстояние (нм) от каждой наблюдаемой линии до ближайшей эталонной линии элемента
    /// (каждое расстояние ограничено <see cref="MaxResidualNm"/>).
    /// </summary>
    /// <param name="candidate">Проверяемый элемент.</param>
    /// <param name="observedLinesNm">Наблюдаемые (исправленные) линии, нм.</param>
    /// <returns>Средний остаток, нм (0, если наблюдений нет).</returns>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static double MeanResidualNm(SpectralElement candidate, IReadOnlyList<double> observedLinesNm)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(observedLinesNm);
        if (observedLinesNm.Count == 0 || candidate.LinesNm.Count == 0)
        {
            return 0.0;
        }

        double total = 0.0;
        for (int i = 0; i < observedLinesNm.Count; i++)
        {
            double observed = observedLinesNm[i];
            double best = MaxResidualNm;
            for (int j = 0; j < candidate.LinesNm.Count; j++)
            {
                double distance = Math.Abs(observed - candidate.LinesNm[j]);
                if (distance < best)
                {
                    best = distance;
                }
            }

            total += best;
        }

        return total / observedLinesNm.Count;
    }

    /// <summary>Возвращает ближайшую к значению эталонную линию элемента (или <see cref="double.NaN"/> для пустого спектра).</summary>
    /// <param name="candidate">Элемент.</param>
    /// <param name="wavelengthNm">Длина волны, нм.</param>
    public static double NearestLineNm(SpectralElement candidate, double wavelengthNm)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        double best = double.NaN;
        double bestDistance = double.PositiveInfinity;
        for (int j = 0; j < candidate.LinesNm.Count; j++)
        {
            double distance = Math.Abs(wavelengthNm - candidate.LinesNm[j]);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate.LinesNm[j];
            }
        }

        return best;
    }
}

/// <summary>
/// Мини-лаборатория «Спектрометр»: калибровка по эталонной лампе, сравнение линий образца
/// с эталонными спектрами и определение элемента.
/// </summary>
/// <remarks>
/// <para>
/// У прибора есть детерминированный дрейф длин волн (±8 нм) и шум отсчёта (уменьшается сканами).
/// Игрок компенсирует дрейф калибровкой (шаг 0.25 нм), совмещая пик эталонной лампы с её
/// известной длиной волны, и выбирает элемент-кандидат. Шум отображения берётся из
/// <see cref="LabNoise"/> и не влияет на оценку.
/// </para>
/// <para>
/// Успех: верный элемент и ошибка калибровки ≤ допуска; частичный результат: верный элемент с
/// грубой калибровкой (≤ 2.5 допуска) или истёкшее время при хорошей калибровке; провал: неверный
/// элемент или грубая ошибка калибровки/таймаут.
/// </para>
/// </remarks>
public sealed class SpectrometerLab : LabSession
{
    /// <summary>Шаг изменения калибровки за нажатие, нм.</summary>
    public const double CalibrationStepNm = 0.25;

    /// <summary>Предел шкалы калибровки (±), нм.</summary>
    public const double CalibrationRangeNm = 12.0;

    /// <summary>Максимальное число сканов (снижают шум отображения).</summary>
    public const int MaxScans = 3;

    private const double BaseNoiseNm = 0.28;
    private const double NoisePerDifficultyNm = 0.12;
    private const double DriftRangeNm = 8.0;
    private const double MinDriftMagnitudeNm = 1.5;
    private const double LampWavelengthMinNm = 480.0;
    private const double LampWavelengthSpanNm = 190.0;
    private const double PartialFactor = 2.5;
    private const double FailResidualScaleNm = 15.0;
    private const double FailCalibrationScale = 6.0;

    private readonly int _targetIndex;
    private readonly double _driftNm;
    private readonly double _baseNoiseNm;
    private double _calibrationNm;
    private int _candidateIndex;
    private int _scanCount;

    /// <summary>Создаёт сессию спектрометра; элемент, дрейф и эталонная лампа выводятся из сида.</summary>
    /// <param name="config">Конфигурация сессии.</param>
    public SpectrometerLab(LabSessionConfig config)
        : base(config)
    {
        var setup = new DeterministicRandom(
            LabSeeds.Derive(config.Seed, "lab-spectrometer-setup", unchecked((ulong)config.Difficulty), unchecked((ulong)config.Variant)));
        _targetIndex = setup.NextInt(SpectralCatalog.All.Count);
        double drift = (setup.NextDouble() * 2.0 - 1.0) * DriftRangeNm;
        if (Math.Abs(drift) < MinDriftMagnitudeNm)
        {
            drift += drift >= 0.0 ? MinDriftMagnitudeNm : -MinDriftMagnitudeNm;
        }

        _driftNm = Round(drift, 2);
        LampTrueWavelengthNm = Round(LampWavelengthMinNm + (setup.NextDouble() * LampWavelengthSpanNm), 1);
        _candidateIndex = (_targetIndex + 1 + setup.NextInt(SpectralCatalog.All.Count - 1)) % SpectralCatalog.All.Count;
        CalibrationToleranceNm = Difficulty switch
        {
            1 => 2.0,
            2 => 1.5,
            _ => 1.0,
        };
        _baseNoiseNm = BaseNoiseNm + (NoisePerDifficultyNm * (Difficulty - 1));
        CalibrationNm = 0.0;
    }

    /// <summary>Истинный элемент образца (параметр эксперимента; UI не показывает его до завершения).</summary>
    public SpectralElement TargetElement => SpectralCatalog.All[_targetIndex];

    /// <summary>Текущий выбранный элемент-кандидат.</summary>
    public SpectralElement CandidateElement => SpectralCatalog.All[_candidateIndex];

    /// <summary>Индекс кандидата в каталоге.</summary>
    public int CandidateIndex => _candidateIndex;

    /// <summary>Число элементов-кандидатов.</summary>
    public int CandidateCount => SpectralCatalog.All.Count;

    /// <summary>Истинный дрейф прибора, нм (параметр эксперимента).</summary>
    public double DriftNm => _driftNm;

    /// <summary>Известная длина волны эталонной лампы, нм.</summary>
    public double LampTrueWavelengthNm { get; }

    /// <summary>Текущая внесённая калибровка, нм.</summary>
    public double CalibrationNm
    {
        get => _calibrationNm;
        private set => _calibrationNm = value;
    }

    /// <summary>Абсолютная ошибка калибровки |дрейф − калибровка|, нм.</summary>
    public double CalibrationErrorNm => Math.Abs(_driftNm - _calibrationNm);

    /// <summary>Допуск ошибки калибровки для успеха, нм.</summary>
    public double CalibrationToleranceNm { get; }

    /// <summary>Число выполненных сканов (0..3).</summary>
    public int ScanCount => _scanCount;

    /// <summary>Текущая амплитуда шума отображения, нм (падает с каждым сканом).</summary>
    public double NoiseAmplitudeNm => _baseNoiseNm / (1 + _scanCount);

    /// <summary>Наблюдаемые «сырые» линии образца (со сдвигом дрейфа и шумом), нм.</summary>
    public IReadOnlyList<double> ObservedRawLinesNm
    {
        get
        {
            IReadOnlyList<double> lines = TargetElement.LinesNm;
            var result = new double[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                double noise = LabNoise.Signed(Seed, "spec-line-" + i.ToString(CultureInfo.InvariantCulture), Frame) * NoiseAmplitudeNm;
                result[i] = lines[i] + _driftNm + noise;
            }

            return result;
        }
    }

    /// <summary>Исправленные калибровкой линии образца, нм.</summary>
    public IReadOnlyList<double> CorrectedLinesNm
    {
        get
        {
            IReadOnlyList<double> raw = ObservedRawLinesNm;
            var result = new double[raw.Count];
            for (int i = 0; i < raw.Count; i++)
            {
                result[i] = raw[i] - _calibrationNm;
            }

            return result;
        }
    }

    /// <summary>«Сырой» наблюдаемый пик эталонной лампы (со сдвигом дрейфа и шумом), нм.</summary>
    public double LampObservedRawNm
    {
        get
        {
            double noise = LabNoise.Signed(Seed, "spec-lamp", Frame) * NoiseAmplitudeNm;
            return LampTrueWavelengthNm + _driftNm + noise;
        }
    }

    /// <summary>Исправленный калибровкой пик эталонной лампы, нм.</summary>
    public double LampCorrectedNm => LampObservedRawNm - _calibrationNm;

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
                $"Калибровка {_calibrationNm:F2} нм · кандидат {CandidateElement.Symbol} ({CandidateElement.Title}) · сканов {_scanCount}/{MaxScans}");
        }
    }

    /// <inheritdoc />
    protected override bool OnAction(LabAction action)
    {
        switch (action.Kind)
        {
            case LabActionKind.Left:
                return SetCalibration(_calibrationNm - CalibrationStepNm);
            case LabActionKind.Right:
                return SetCalibration(_calibrationNm + CalibrationStepNm);
            case LabActionKind.Up:
                _candidateIndex = (_candidateIndex - 1 + CandidateCount) % CandidateCount;
                return true;
            case LabActionKind.Down:
                _candidateIndex = (_candidateIndex + 1) % CandidateCount;
                return true;
            case LabActionKind.Primary:
                Evaluate(confirmed: true);
                return true;
            case LabActionKind.Secondary:
                if (_scanCount >= MaxScans)
                {
                    return false;
                }

                _scanCount++;
                return true;
            default:
                return false;
        }
    }

    /// <inheritdoc />
    protected override void OnStepFrame()
    {
        // Спектрометр не имеет накопленной динамики: наблюдения шумят детерминированно по номеру кадра.
    }

    /// <inheritdoc />
    protected override void OnTimeout() => Evaluate(confirmed: false);

    private void Evaluate(bool confirmed)
    {
        double error = CalibrationErrorNm;
        double tolerance = CalibrationToleranceNm;
        bool rightElement = _candidateIndex == _targetIndex;

        if (confirmed && rightElement && error <= tolerance)
        {
            double quality = Clamp01(1.0 - (error / tolerance));
            int score = 600 + (int)Math.Round(400.0 * quality, MidpointRounding.AwayFromZero);
            string discoveryId = "spec_" + TargetElement.Id;
            AddDiscovery(discoveryId);
            Finish(
                LabOutcome.Success,
                score,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Элемент определён: {TargetElement.Title} ({TargetElement.Symbol}); дрейф {_driftNm:F2} нм, ошибка калибровки {error:F2} нм."));
            return;
        }

        if (error <= tolerance * PartialFactor && (!confirmed || rightElement))
        {
            double quality = Clamp01(1.0 - (error / (tolerance * PartialFactor)));
            if (confirmed)
            {
                int score = 250 + (int)Math.Round(250.0 * quality, MidpointRounding.AwayFromZero);
                Finish(
                    LabOutcome.Partial,
                    score,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Элемент {TargetElement.Symbol} угадан верно, но калибровка грубая: ошибка {error:F2} нм (допуск {tolerance:F2})."));
            }
            else
            {
                int score = 200 + (int)Math.Round(200.0 * quality, MidpointRounding.AwayFromZero);
                Finish(
                    LabOutcome.Partial,
                    score,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Время вышло: калибровка в допуске (ошибка {error:F2} нм), но элемент не подтверждён."));
            }

            return;
        }

        if (confirmed && !rightElement)
        {
            double residual = SpectralCatalog.MeanResidualNm(CandidateElement, TargetElement.LinesNm);
            double residualQuality = Clamp01(1.0 - (residual / FailResidualScaleNm));
            int score = (int)Math.Round(150.0 * residualQuality, MidpointRounding.AwayFromZero);
            Finish(
                LabOutcome.Fail,
                score,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Неверный элемент: выбран {CandidateElement.Symbol}, а линии соответствуют {TargetElement.Symbol} (средний остаток {residual:F1} нм)."));
            return;
        }

        double failQuality = Clamp01(1.0 - (error / (tolerance * FailCalibrationScale)));
        int failScore = (int)Math.Round(100.0 * failQuality, MidpointRounding.AwayFromZero);
        Finish(
            LabOutcome.Fail,
            failScore,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Калибровка далека от нормы: ошибка {error:F2} нм при допуске {tolerance:F2}; элемент {(confirmed ? TargetElement.Symbol : "не подтверждён")}."));
    }

    private bool SetCalibration(double value)
    {
        double next = Round(Math.Clamp(value, -CalibrationRangeNm, CalibrationRangeNm), 4);
        if (Math.Abs(next - _calibrationNm) < 1e-9)
        {
            return false;
        }

        _calibrationNm = next;
        return true;
    }
}
