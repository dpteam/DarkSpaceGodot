using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Labs;

/// <summary>
/// Равновесная химия водных растворов для титрования (идеальный раствор, активности не учитываются).
/// </summary>
public static class TitrationChemistry
{
    /// <summary>Ионное произведение воды при 25 °C, (моль/л)².</summary>
    public const double WaterIonProduct = 1.0e-14;

    /// <summary>Условная константа диссоциации для сильных кислот (ka → ∞).</summary>
    public const double StrongAcidKa = 1.0e6;

    private const double MinPh = -2.0;
    private const double MaxPh = 16.0;
    private const int BisectionIterations = 80;

    /// <summary>
    /// Вычисляет pH раствора после добавления сильного основания к одноосновной кислоте
    /// из уравнения электронейтральности: [H+] + C_b = K_w/[H+] + C_a·K_a/(K_a + [H+]).
    /// </summary>
    /// <param name="acidConcentrationM">Исходная концентрация кислоты, моль/л.</param>
    /// <param name="acidVolumeMl">Исходный объём кислоты, мл.</param>
    /// <param name="ka">Константа диссоциации кислоты (для сильной — <see cref="StrongAcidKa"/>).</param>
    /// <param name="baseConcentrationM">Концентрация титранта (сильного основания), моль/л.</param>
    /// <param name="baseVolumeMl">Добавленный объём титранта, мл.</param>
    /// <returns>pH раствора.</returns>
    public static double ComputePh(
        double acidConcentrationM,
        double acidVolumeMl,
        double ka,
        double baseConcentrationM,
        double baseVolumeMl)
    {
        double totalVolume = SanitizeVolume(acidVolumeMl) + SanitizeVolume(baseVolumeMl);
        if (totalVolume <= 0.0)
        {
            return 7.0;
        }

        double ca = Math.Max(0.0, Sanitize(acidConcentrationM)) * SanitizeVolume(acidVolumeMl) / totalVolume;
        double cb = Math.Max(0.0, Sanitize(baseConcentrationM)) * SanitizeVolume(baseVolumeMl) / totalVolume;
        double kaEffective = Math.Max(0.0, Sanitize(ka));
        double low = MinPh;
        double high = MaxPh;
        if (ChargeBalance(10.0 * Math.Pow(10.0, -low), ca, cb, kaEffective) <= 0.0)
        {
            return low;
        }

        if (ChargeBalance(10.0 * Math.Pow(10.0, -high), ca, cb, kaEffective) >= 0.0)
        {
            return high;
        }

        for (int i = 0; i < BisectionIterations; i++)
        {
            double mid = 0.5 * (low + high);
            double h = Math.Pow(10.0, -mid);
            double f = ChargeBalance(h, ca, cb, kaEffective);
            if (f > 0.0)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        return 0.5 * (low + high);
    }

    /// <summary>Эквивалентный объём титранта V_eq = C_a·V_a / C_b, мл.</summary>
    /// <param name="acidConcentrationM">Концентрация кислоты, моль/л.</param>
    /// <param name="acidVolumeMl">Объём кислоты, мл.</param>
    /// <param name="baseConcentrationM">Концентрация титранта, моль/л.</param>
    /// <returns>Эквивалентный объём, мл (0, если данных нет).</returns>
    public static double EquivalenceVolumeMl(double acidConcentrationM, double acidVolumeMl, double baseConcentrationM)
    {
        if (Sanitize(acidConcentrationM) <= 0.0 || Sanitize(acidVolumeMl) <= 0.0 || Sanitize(baseConcentrationM) <= 0.0)
        {
            return 0.0;
        }

        return acidConcentrationM * acidVolumeMl / baseConcentrationM;
    }

    /// <summary>pH сильной одноосновной кислоты без добавления основания: −lg C.</summary>
    /// <param name="concentrationM">Концентрация, моль/л.</param>
    public static double StrongAcidPh(double concentrationM)
    {
        double c = Math.Max(Sanitize(concentrationM), 1.0e-15);
        return -Math.Log10(c);
    }

    private static double ChargeBalance(double h, double ca, double cb, double ka)
    {
        double acidAnion = ka <= 0.0 ? 0.0 : ca * ka / (ka + h);
        return h + cb - (WaterIonProduct / h) - acidAnion;
    }

    private static double Sanitize(double value)
        => double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : value;

    private static double SanitizeVolume(double value) => Math.Max(0.0, Sanitize(value));
}

/// <summary>Описание аналита для титрования (одноосновная кислота).</summary>
public sealed class TitrationAnalyte
{
    /// <summary>Строковый идентификатор.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Химическая формула.</summary>
    public string Formula { get; init; } = string.Empty;

    /// <summary>Название для UI.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Константа диссоциации (для сильных кислот — <see cref="TitrationChemistry.StrongAcidKa"/>).</summary>
    public double Ka { get; init; }

    /// <summary>Сильная кислота (диссоциирует полностью).</summary>
    public bool IsStrong => Ka >= 1.0;

    /// <summary>Уравнение реакции нейтрализации.</summary>
    public string ReactionEquation { get; init; } = string.Empty;
}

/// <summary>Каталог аналитов для мини-лаборатории титрования.</summary>
public static class TitrationAnalyteCatalog
{
    private static readonly TitrationAnalyte[] Analytes =
    {
        new TitrationAnalyte
        {
            Id = "hcl",
            Formula = "HCl",
            Title = "Соляная кислота",
            Ka = TitrationChemistry.StrongAcidKa,
            ReactionEquation = "HCl + NaOH -> NaCl + H2O",
        },
        new TitrationAnalyte
        {
            Id = "hno3",
            Formula = "HNO3",
            Title = "Азотная кислота",
            Ka = TitrationChemistry.StrongAcidKa,
            ReactionEquation = "HNO3 + NaOH -> NaNO3 + H2O",
        },
        new TitrationAnalyte
        {
            Id = "acetic",
            Formula = "CH3COOH",
            Title = "Уксусная кислота",
            Ka = 1.8e-5,
            ReactionEquation = "CH3COOH + NaOH -> CH3COONa + H2O",
        },
        new TitrationAnalyte
        {
            Id = "formic",
            Formula = "HCOOH",
            Title = "Муравьиная кислота",
            Ka = 1.8e-4,
            ReactionEquation = "HCOOH + NaOH -> HCOONa + H2O",
        },
        new TitrationAnalyte
        {
            Id = "lactic",
            Formula = "C3H6O3",
            Title = "Молочная кислота",
            Ka = 1.4e-4,
            ReactionEquation = "C3H6O3 + NaOH -> NaC3H5O3 + H2O",
        },
        new TitrationAnalyte
        {
            Id = "benzoic",
            Formula = "C7H6O2",
            Title = "Бензойная кислота",
            Ka = 6.3e-5,
            ReactionEquation = "C7H6O2 + NaOH -> NaC7H5O2 + H2O",
        },
    };

    /// <summary>Все аналиты каталога.</summary>
    public static IReadOnlyList<TitrationAnalyte> All => Analytes;
}

/// <summary>
/// Мини-лаборатория «Химия: титрование»: подача титранта краном/каплями, равновесный pH,
/// индикатор и остановка у эквивалентного объёма.
/// </summary>
/// <remarks>
/// <para>
/// pH считается из уравнения электронейтральности методом деления пополам (см.
/// <see cref="TitrationChemistry.ComputePh"/>), поэтому детерминирован и проверяем законами химии.
/// Игрок управляет краном (5 ступеней расхода: 0; 0.15; 0.5; 1.5; 4.0 мл/с) и каплей 0.05 мл;
/// «Стоп» завершает титрование. Успех — относительная ошибка объёма ≤ допуска и ручная остановка;
/// перелив бюретки — провал.
/// </para>
/// </remarks>
public sealed class ChemistryTitrationLab : LabSession
{
    /// <summary>Исходный объём аналита, мл.</summary>
    public const double AnalyteVolumeMl = 25.0;

    /// <summary>Концентрация титранта (NaOH), моль/л.</summary>
    public const double TitrantConcentrationM = 0.1;

    /// <summary>Ёмкость бюретки, мл.</summary>
    public const double BuretteCapacityMl = 60.0;

    /// <summary>Объём одной капли, мл.</summary>
    public const double DropVolumeMl = 0.05;

    /// <summary>Нижняя граница pH «бледно-розового» индикатора (фенолфталеин).</summary>
    public const double IndicatorPinkPh = 8.2;

    /// <summary>Верхняя граница pH «бледно-розового» индикатора.</summary>
    public const double IndicatorMagentaPh = 10.0;

    private const double AcidConcentrationMinM = 0.06;
    private const double AcidConcentrationSpanM = 0.14;
    private const double AcidConcentrationStepM = 0.005;
    private const double PartialFactor = 3.0;

    private static readonly double[] ValveRates = { 0.0, 0.15, 0.5, 1.5, 4.0 };

    private readonly double _basePhCacheHint;
    private double _volumeMl;
    private int _valveLevel;
    private int _dropCount;

    /// <summary>Создаёт сессию титрования; аналит и неизвестная концентрация выводятся из сида.</summary>
    /// <param name="config">Конфигурация сессии.</param>
    public ChemistryTitrationLab(LabSessionConfig config)
        : base(config)
    {
        var setup = new DeterministicRandom(
            LabSeeds.Derive(config.Seed, "lab-chemistry_titration-setup", unchecked((ulong)config.Difficulty), unchecked((ulong)config.Variant)));
        Analyte = TitrationAnalyteCatalog.All[setup.NextInt(TitrationAnalyteCatalog.All.Count)];
        double rawConcentration = AcidConcentrationMinM + (AcidConcentrationSpanM * setup.NextDouble());
        double stepped = Math.Round(rawConcentration / AcidConcentrationStepM, MidpointRounding.AwayFromZero) * AcidConcentrationStepM;
        AcidConcentrationM = Math.Clamp(Round(stepped, 4), AcidConcentrationMinM, AcidConcentrationMinM + AcidConcentrationSpanM);
        EquivalenceVolumeMl = Round(
            TitrationChemistry.EquivalenceVolumeMl(AcidConcentrationM, AnalyteVolumeMl, TitrantConcentrationM),
            4);
        ToleranceRelative = Difficulty switch
        {
            1 => 0.03,
            2 => 0.02,
            _ => 0.012,
        };
        _basePhCacheHint = TitrationChemistry.ComputePh(
            AcidConcentrationM,
            AnalyteVolumeMl,
            Analyte.Ka,
            TitrantConcentrationM,
            0.0);
        _volumeMl = 0.0;
    }

    /// <summary>Доступные расходы крана по ступеням (мл/с).</summary>
    public static IReadOnlyList<double> ValveRatesMlPerSecond => ValveRates;

    /// <summary>Аналит (известен игроку).</summary>
    public TitrationAnalyte Analyte { get; }

    /// <summary>Истинная исходная концентрация аналита, моль/л (параметр эксперимента; UI скрывает до финала).</summary>
    public double AcidConcentrationM { get; }

    /// <summary>Истинный эквивалентный объём титранта, мл (параметр эксперимента; UI скрывает до финала).</summary>
    public double EquivalenceVolumeMl { get; }

    /// <summary>Относительный допуск ошибки объёма для успеха.</summary>
    public double ToleranceRelative { get; }

    /// <summary>Добавленный объём титранта, мл.</summary>
    public double AddedVolumeMl => _volumeMl;

    /// <summary>Текущий pH раствора.</summary>
    public double CurrentPh => TitrationChemistry.ComputePh(
        AcidConcentrationM,
        AnalyteVolumeMl,
        Analyte.Ka,
        TitrantConcentrationM,
        _volumeMl);

    /// <summary>Текущая ступень крана (0 — закрыт, 4 — максимум).</summary>
    public int ValveLevel => _valveLevel;

    /// <summary>Максимальная ступень крана.</summary>
    public int MaxValveLevel => ValveRates.Length - 1;

    /// <summary>Текущий расход титранта, мл/с.</summary>
    public double ValveRateMlPerSecond => ValveRates[Math.Clamp(_valveLevel, 0, ValveRates.Length - 1)];

    /// <summary>Число добавленных капель.</summary>
    public int DropCount => _dropCount;

    /// <summary>Окраска индикатора: «бесцветный», «бледно-розовый» или «малиновый».</summary>
    public string IndicatorTitle
    {
        get
        {
            double ph = CurrentPh;
            if (ph < IndicatorPinkPh)
            {
                return "бесцветный";
            }

            return ph <= IndicatorMagentaPh ? "бледно-розовый" : "малиновый";
        }
    }

    /// <summary>Заполнение бюретки (0..1).</summary>
    public double BuretteFillFraction => Clamp01(_volumeMl / BuretteCapacityMl);

    /// <summary>Начальный pH до добавления титранта (кэш для UI/подсказки).</summary>
    public double InitialPh => _basePhCacheHint;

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
                $"pH {CurrentPh:F2} · {Analyte.Formula}: {_volumeMl:F2} мл · кран {_valveLevel}/{MaxValveLevel} ({ValveRateMlPerSecond:F2} мл/с) · {IndicatorTitle}");
        }
    }

    /// <inheritdoc />
    protected override bool OnAction(LabAction action)
    {
        switch (action.Kind)
        {
            case LabActionKind.Up:
                if (_valveLevel >= MaxValveLevel)
                {
                    return false;
                }

                _valveLevel++;
                return true;
            case LabActionKind.Down:
                if (_valveLevel <= 0)
                {
                    return false;
                }

                _valveLevel--;
                return true;
            case LabActionKind.Primary:
                Evaluate(timedOut: false);
                return true;
            case LabActionKind.Secondary:
                return AddDrop();
            default:
                return false;
        }
    }

    /// <inheritdoc />
    protected override void OnStepFrame()
    {
        const double dt = LabConstants.FixedDeltaSeconds;
        double rate = ValveRateMlPerSecond;
        if (rate <= 0.0)
        {
            return;
        }

        _volumeMl += rate * dt;
        if (_volumeMl > BuretteCapacityMl)
        {
            _volumeMl = BuretteCapacityMl;
            Finish(
                LabOutcome.Fail,
                0,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Бюретка переполнена: добавлено {_volumeMl:F2} мл при ёмкости {BuretteCapacityMl:F0} мл."));
        }
    }

    /// <inheritdoc />
    protected override void OnTimeout() => Evaluate(timedOut: true);

    private bool AddDrop()
    {
        if (_volumeMl + DropVolumeMl > BuretteCapacityMl)
        {
            _volumeMl = BuretteCapacityMl;
            _dropCount++;
            Finish(
                LabOutcome.Fail,
                0,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Бюретка переполнена каплей: {_volumeMl:F2} мл при ёмкости {BuretteCapacityMl:F0} мл."));
            return true;
        }

        _volumeMl += DropVolumeMl;
        _dropCount++;
        return true;
    }

    private void Evaluate(bool timedOut)
    {
        double tolerance = ToleranceRelative;
        double error = Math.Abs(_volumeMl - EquivalenceVolumeMl) / EquivalenceVolumeMl;
        double ph = CurrentPh;

        if (!timedOut && error <= tolerance)
        {
            double quality = Clamp01(1.0 - (error / tolerance));
            int score = 600 + (int)Math.Round(400.0 * quality, MidpointRounding.AwayFromZero);
            string discoveryId = "chem_" + Analyte.Id;
            AddDiscovery(discoveryId);
            Finish(
                LabOutcome.Success,
                score,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Точное титрование {Analyte.Formula}: {_volumeMl:F2} мл (Vэкв {EquivalenceVolumeMl:F2} мл, ошибка {error * 100.0:F2}%), pH {ph:F2}, индикатор {IndicatorTitle}."));
            return;
        }

        if (error <= tolerance && timedOut)
        {
            double quality = Clamp01(1.0 - (error / tolerance));
            int score = 300 + (int)Math.Round(200.0 * quality, MidpointRounding.AwayFromZero);
            Finish(
                LabOutcome.Partial,
                score,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Время вышло: {_volumeMl:F2} мл в допуске (Vэкв {EquivalenceVolumeMl:F2} мл), но титрование не остановлено вручную."));
            return;
        }

        if (error <= tolerance * PartialFactor)
        {
            double quality = Clamp01(1.0 - (error / (tolerance * PartialFactor)));
            int score = timedOut
                ? 200 + (int)Math.Round(200.0 * quality, MidpointRounding.AwayFromZero)
                : 250 + (int)Math.Round(250.0 * quality, MidpointRounding.AwayFromZero);
            Finish(
                LabOutcome.Partial,
                score,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{(timedOut ? "Время вышло" : "Титрование остановлено")}: {_volumeMl:F2} мл, Vэкв {EquivalenceVolumeMl:F2} мл, ошибка {error * 100.0:F2}%, pH {ph:F2}."));
            return;
        }

        double failQuality = Clamp01(1.0 - error);
        int failScore = (int)Math.Round(100.0 * failQuality, MidpointRounding.AwayFromZero);
        Finish(
            LabOutcome.Fail,
            failScore,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Точка эквивалентности пропущена: {_volumeMl:F2} мл при Vэкв {EquivalenceVolumeMl:F2} мл (ошибка {error * 100.0:F2}%), pH {ph:F2}."));
    }
}
