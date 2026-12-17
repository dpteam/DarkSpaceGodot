using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Labs;

/// <summary>Формулы физики ускорителя (СИ/ГэВ) для правил и проверок инвариантов.</summary>
public static class AcceleratorPhysics
{
    /// <summary>Кулоновская постоянная, Н·м²/Кл².</summary>
    public const double CoulombConstant = 8.9875517923e9;

    /// <summary>Элементарный заряд, Кл.</summary>
    public const double ElementaryChargeCoulombs = 1.602176634e-19;

    /// <summary>Скорость света, м/с.</summary>
    public const double SpeedOfLightMetersPerSecond = 299_792_458.0;

    /// <summary>
    /// Сила кулоновского взаимодействия двух точечных зарядов (знак: &gt; 0 — отталкивание, &lt; 0 — притяжение).
    /// </summary>
    /// <param name="chargeA">Заряд первого тела, Кл.</param>
    /// <param name="chargeB">Заряд второго тела, Кл.</param>
    /// <param name="distanceMeters">Расстояние между зарядами, м (&gt; 0).</param>
    /// <returns>Сила, Н.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если расстояние не положительное.</exception>
    public static double CoulombForce(double chargeA, double chargeB, double distanceMeters)
    {
        if (distanceMeters <= 0.0 || double.IsNaN(distanceMeters))
        {
            throw new ArgumentOutOfRangeException(nameof(distanceMeters), "Расстояние должно быть положительным.");
        }

        return CoulombConstant * chargeA * chargeB / (distanceMeters * distanceMeters);
    }

    /// <summary>Импульс частицы в ГэВ/c через энергию и массу: p = sqrt(E² − m²).</summary>
    /// <param name="energyGeV">Полная энергия, ГэВ.</param>
    /// <param name="massGeV">Масса покоя, ГэВ/c².</param>
    /// <returns>Импульс, ГэВ/c (0, если энергия меньше массы).</returns>
    public static double MomentumGeV(double energyGeV, double massGeV)
    {
        double squared = (energyGeV * energyGeV) - (massGeV * massGeV);
        return squared <= 0.0 ? 0.0 : Math.Sqrt(squared);
    }

    /// <summary>Лоренц-фактор γ = E / m.</summary>
    /// <param name="energyGeV">Полная энергия, ГэВ.</param>
    /// <param name="massGeV">Масса покоя, ГэВ/c².</param>
    public static double RelativisticGamma(double energyGeV, double massGeV)
        => massGeV <= 0.0 ? 0.0 : energyGeV / massGeV;

    /// <summary>
    /// Магнитная жёсткость ведущего поля: B = p[ГэВ/c] / (0.299792458 · R[м]).
    /// </summary>
    /// <param name="momentumGeV">Импульс, ГэВ/c.</param>
    /// <param name="radiusMeters">Радиус кольца, м (&gt; 0).</param>
    /// <returns>Индукция магнитного поля, Тл.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус не положительный.</exception>
    public static double MagneticFieldTesla(double momentumGeV, double radiusMeters)
    {
        if (radiusMeters <= 0.0 || double.IsNaN(radiusMeters))
        {
            throw new ArgumentOutOfRangeException(nameof(radiusMeters), "Радиус должен быть положительным.");
        }

        const double GeVPerCToTeslaMeter = 0.299792458;
        return momentumGeV / (GeVPerCToTeslaMeter * radiusMeters);
    }
}

/// <summary>Вид частицы для эксперимента на ускорителе.</summary>
public sealed class AcceleratorSpecies
{
    /// <summary>Строковый идентификатор.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Название для UI.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Заряд в единицах элементарного заряда.</summary>
    public int ChargeNumber { get; init; } = 1;

    /// <summary>Масса покоя, ГэВ/c².</summary>
    public double MassGeV { get; init; }
}

/// <summary>
/// Мини-лаборатория «Ускоритель частиц»: ВЧ-разгон, кулоновское расталкивание пучка,
/// квадрупольная фокусировка, столкновение и открытие.
/// </summary>
/// <remarks>
/// <para>
/// Модель кадра (dt = 1/30 с): энергия E растёт от ВЧ-напряжения V_rf и теряет часть на излучение
/// ∝ (E/E_target)³; поперечный разброс σ получает кулоновский вклад ∝ I·q² / (b + f²),
/// нагрев от перефокусировки ∝ max(0, f − f_over)², затухание ∝ f·σ и детерминированный
/// гауссов шум из <see cref="DeterministicRandom"/>.
/// </para>
/// <para>
/// Успех: столкновение при |E − E_target|/E_target ≤ допуска и σ ≤ предела разброса.
/// Частичный результат — при близких к допуску условиях; провал — потеря пучка о стенку,
/// превышение потолка энергии или грубая ошибка столкновения.
/// </para>
/// </remarks>
public sealed class ParticleAcceleratorLab : LabSession
{
    private const double SpreadCoupling = 0.02;
    private const double FocusBalance = 0.10;
    private const double SpreadDamping = 0.8;
    private const double SpreadNoise = 0.02;
    private const double OverFocusOnset = 0.8;
    private const double OverFocusCoeff = 20.0;
    private const double EnergyCeilingFactor = 1.35;
    private const double PartialFactor = 2.2;
    private const double PartialSpreadFactor = 1.6;
    private const double FailFactor = 5.0;
    private const double FailSpreadFactor = 3.0;
    private const double StartEnergyFraction = 0.15;
    private const double StartSpread = 0.08;
    private const double StartFocus = 0.65;
    private const double TargetMinGeV = 2.5;
    private const double TargetSpanGeV = 5.0;
    private const double RingRadiusMinMeters = 25.0;
    private const double RingRadiusSpanMeters = 35.0;
    private const double BeamCurrentMin = 0.9;
    private const double BeamCurrentSpan = 0.5;

    private static readonly AcceleratorSpecies[] SpeciesList =
    {
        new AcceleratorSpecies { Id = "proton", Title = "Протоны", ChargeNumber = 1, MassGeV = 0.938272 },
        new AcceleratorSpecies { Id = "antiproton", Title = "Антипротоны", ChargeNumber = 1, MassGeV = 0.938272 },
        new AcceleratorSpecies { Id = "electron", Title = "Электроны", ChargeNumber = 1, MassGeV = 0.000511 },
    };

    private readonly DeterministicRandom _simRng;
    private readonly AcceleratorSpecies _species;
    private readonly double _radiationCoeff;
    private double _energyGeV;
    private double _spread;
    private double _rfGain;
    private double _focus;

    /// <summary>Создаёт сессию ускорителя; параметры эксперимента выводятся из сида, сложности и варианта.</summary>
    /// <param name="config">Конфигурация сессии.</param>
    public ParticleAcceleratorLab(LabSessionConfig config)
        : base(config)
    {
        var setup = new DeterministicRandom(
            LabSeeds.Derive(config.Seed, "lab-particle_accelerator-setup", unchecked((ulong)config.Difficulty), unchecked((ulong)config.Variant)));
        _species = SpeciesList[setup.NextInt(SpeciesList.Length)];
        TargetEnergyGeV = Round(TargetMinGeV + (TargetSpanGeV * setup.NextDouble()), 2);
        RingRadiusMeters = Round(RingRadiusMinMeters + (RingRadiusSpanMeters * setup.NextDouble()), 1);
        double difficultyCurrent = 1.0 + (0.2 * (Difficulty - 1));
        BeamCurrent = Round((BeamCurrentMin + (BeamCurrentSpan * setup.NextDouble())) * difficultyCurrent, 3);
        EnergyToleranceRelative = Difficulty switch
        {
            1 => 0.07,
            2 => 0.05,
            _ => 0.035,
        };
        CollisionSpreadLimit = Difficulty switch
        {
            1 => 0.22,
            2 => 0.19,
            _ => 0.16,
        };
        _radiationCoeff = 0.35 + (0.05 * (Difficulty - 1));
        _simRng = new DeterministicRandom(
            LabSeeds.Derive(config.Seed, "lab-particle_accelerator-sim", unchecked((ulong)config.Difficulty), unchecked((ulong)config.Variant)));
        _energyGeV = TargetEnergyGeV * StartEnergyFraction;
        _spread = StartSpread;
        _focus = StartFocus;
        _rfGain = 0.0;
    }

    /// <summary>Максимальное ВЧ-напряжение (прирост энергии), ГэВ/с.</summary>
    public const double MaxRfGain = 1.4;

    /// <summary>Шаг изменения ВЧ-напряжения за нажатие, ГэВ/с.</summary>
    public const double RfGainStep = 0.2;

    /// <summary>Шаг изменения силы фокусировки за нажатие.</summary>
    public const double FocusStep = 0.05;

    /// <summary>Предел поперечного разброса, при превышении которого пучок теряется о стенку.</summary>
    public const double SpreadLossLimit = 0.38;

    /// <summary>Частица пучка.</summary>
    public AcceleratorSpecies Species => _species;

    /// <summary>Целевая энергия столкновения, ГэВ.</summary>
    public double TargetEnergyGeV { get; }

    /// <summary>Радиус кольца, м.</summary>
    public double RingRadiusMeters { get; }

    /// <summary>Ток пучка (безразмерный коэффициент кулоновского расталкивания).</summary>
    public double BeamCurrent { get; }

    /// <summary>Относительный допуск по энергии для успешного столкновения.</summary>
    public double EnergyToleranceRelative { get; }

    /// <summary>Предел поперечного разброса для успешного столкновения.</summary>
    public double CollisionSpreadLimit { get; }

    /// <summary>Потолок энергии (выше него — срыв пучка), ГэВ.</summary>
    public double EnergyCeilingGeV => TargetEnergyGeV * EnergyCeilingFactor;

    /// <summary>Текущая энергия пучка, ГэВ.</summary>
    public double EnergyGeV => _energyGeV;

    /// <summary>Текущий поперечный разброс пучка.</summary>
    public double BeamSpread => _spread;

    /// <summary>Текущее ВЧ-напряжение (прирост энергии), ГэВ/с.</summary>
    public double RfGainGeVPerSecond => _rfGain;

    /// <summary>Текущая сила квадрупольной фокусировки (0..1).</summary>
    public double FocusStrength => _focus;

    /// <summary>Относительная ошибка энергии |E − E_target| / E_target.</summary>
    public double EnergyErrorRelative => Math.Abs(_energyGeV - TargetEnergyGeV) / TargetEnergyGeV;

    /// <summary>Текущее ведущее магнитное поле, Тл (из импульса и радиуса кольца).</summary>
    public double MagneticFieldTesla
    {
        get
        {
            double momentum = AcceleratorPhysics.MomentumGeV(_energyGeV, _species.MassGeV);
            return AcceleratorPhysics.MagneticFieldTesla(momentum, RingRadiusMeters);
        }
    }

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
                $"E {_energyGeV:F2}/{TargetEnergyGeV:F2} ГэВ · разброс {_spread:F3}/{CollisionSpreadLimit:F2} · ВЧ {_rfGain:F1} · фокус {_focus:F2}");
        }
    }

    /// <inheritdoc />
    protected override bool OnAction(LabAction action)
    {
        switch (action.Kind)
        {
            case LabActionKind.Up:
                return SetRfGain(_rfGain + RfGainStep);
            case LabActionKind.Down:
                return SetRfGain(_rfGain - RfGainStep);
            case LabActionKind.Right:
                return SetFocus(_focus + FocusStep);
            case LabActionKind.Left:
                return SetFocus(_focus - FocusStep);
            case LabActionKind.Primary:
                FireCollision();
                return true;
            case LabActionKind.Secondary:
                return SetRfGain(0.0);
            default:
                return false;
        }
    }

    /// <inheritdoc />
    protected override void OnStepFrame()
    {
        const double dt = LabConstants.FixedDeltaSeconds;
        double ratio = _energyGeV / TargetEnergyGeV;
        double radiationLoss = _radiationCoeff * ratio * ratio * ratio;
        _energyGeV = Math.Max(0.0, _energyGeV + ((_rfGain - radiationLoss) * dt));

        double noise = _simRng.NextGaussian(0.0, 1.0) * SpreadNoise * Math.Sqrt(dt);
        double chargeSquared = _species.ChargeNumber * _species.ChargeNumber;
        double coulombSpread = SpreadCoupling * BeamCurrent * chargeSquared / (FocusBalance + (_focus * _focus));
        double overFocusExcess = Math.Max(0.0, _focus - OverFocusOnset);
        double overFocus = OverFocusCoeff * overFocusExcess * overFocusExcess;
        double damping = SpreadDamping * _focus * _spread;
        _spread = Math.Max(0.0, _spread + ((coulombSpread + overFocus - damping) * dt) + noise);

        if (_spread > SpreadLossLimit)
        {
            int score = (int)Math.Round(120.0 * Clamp01(ratio), MidpointRounding.AwayFromZero);
            Finish(
                LabOutcome.Fail,
                score,
                string.Create(CultureInfo.InvariantCulture, $"Пучок потерян о стенку камеры: разброс {_spread:F3} > {SpreadLossLimit:F2}."));
            return;
        }

        if (_energyGeV > EnergyCeilingGeV)
        {
            Finish(
                LabOutcome.Fail,
                80,
                string.Create(CultureInfo.InvariantCulture, $"Срыв пучка: энергия {_energyGeV:F2} ГэВ превысила потолок {EnergyCeilingGeV:F2} ГэВ."));
        }
    }

    /// <inheritdoc />
    protected override void OnTimeout()
    {
        double tolerance = EnergyToleranceRelative;
        double error = EnergyErrorRelative;
        if (error <= tolerance * PartialFactor && _spread <= CollisionSpreadLimit * PartialSpreadFactor)
        {
            double closeness = ComputeCloseness(error, tolerance * PartialFactor, _spread, CollisionSpreadLimit * PartialSpreadFactor);
            int score = 200 + (int)Math.Round(200.0 * closeness, MidpointRounding.AwayFromZero);
            Finish(
                LabOutcome.Partial,
                score,
                string.Create(CultureInfo.InvariantCulture, $"Время вышло: пучок был близок к цели (E {_energyGeV:F2} ГэВ, разброс {_spread:F3}), но столкновение не запущено."));
            return;
        }

        double failCloseness = ComputeCloseness(error, tolerance * FailFactor, _spread, CollisionSpreadLimit * FailSpreadFactor);
        int failScore = (int)Math.Round(100.0 * failCloseness, MidpointRounding.AwayFromZero);
        Finish(
            LabOutcome.Fail,
            failScore,
            string.Create(CultureInfo.InvariantCulture, $"Время вышло: пучок не доведён до цели (E {_energyGeV:F2} ГэВ, разброс {_spread:F3})."));
    }

    /// <summary>Запускает столкновение и завершает сессию с оценкой точности энергии и фокусировки.</summary>
    private void FireCollision()
    {
        double tolerance = EnergyToleranceRelative;
        double error = EnergyErrorRelative;
        double spreadLimit = CollisionSpreadLimit;

        if (error <= tolerance && _spread <= spreadLimit)
        {
            double quality = (0.6 * Clamp01(1.0 - (error / tolerance))) + (0.4 * Clamp01(1.0 - (_spread / spreadLimit)));
            int score = 700 + (int)Math.Round(300.0 * quality, MidpointRounding.AwayFromZero);
            string discoveryId = PickDiscoveryId();
            AddDiscovery(discoveryId);
            Finish(
                LabOutcome.Success,
                score,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Столкновение {Species.Title}: E {_energyGeV:F2} ГэВ (цель {TargetEnergyGeV:F2}), разброс {_spread:F3}; открытие: {LabDiscoveryCatalog.Title(discoveryId)}."));
            return;
        }

        if (error <= tolerance * PartialFactor && _spread <= spreadLimit * PartialSpreadFactor)
        {
            double closeness = ComputeCloseness(error, tolerance * PartialFactor, _spread, spreadLimit * PartialSpreadFactor);
            int score = 250 + (int)Math.Round(300.0 * closeness, MidpointRounding.AwayFromZero);
            Finish(
                LabOutcome.Partial,
                score,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Столкновение вышло частичным: E {_energyGeV:F2} ГэВ (цель {TargetEnergyGeV:F2}), разброс {_spread:F3}."));
            return;
        }

        double failCloseness = ComputeCloseness(error, tolerance * FailFactor, _spread, spreadLimit * FailSpreadFactor);
        int failScore = (int)Math.Round(150.0 * failCloseness, MidpointRounding.AwayFromZero);
        Finish(
            LabOutcome.Fail,
            failScore,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Столкновение сорвано: E {_energyGeV:F2} ГэВ (цель {TargetEnergyGeV:F2}), разброс {_spread:F3}."));
    }

    private string PickDiscoveryId()
    {
        IReadOnlyList<LabDiscovery> entries = LabDiscoveryCatalog.ForKind(Kind);
        if (entries.Count == 0)
        {
            return string.Empty;
        }

        ulong hash = LabSeeds.Derive(Seed, "lab-acc-discovery", unchecked((ulong)Difficulty), unchecked((ulong)Variant));
        int index = (int)(hash % (ulong)entries.Count);
        return entries[index].Id;
    }

    private static double ComputeCloseness(double error, double errorScale, double spread, double spreadScale)
    {
        double energyCloseness = errorScale <= 0.0 ? 0.0 : Clamp01(1.0 - (error / errorScale));
        double spreadCloseness = spreadScale <= 0.0 ? 0.0 : Clamp01(1.0 - (spread / spreadScale));
        return 0.5 * (energyCloseness + spreadCloseness);
    }

    private bool SetRfGain(double value)
    {
        double next = Round(Math.Clamp(value, 0.0, MaxRfGain), 3);
        if (Math.Abs(next - _rfGain) < 1e-9)
        {
            return false;
        }

        _rfGain = next;
        return true;
    }

    private bool SetFocus(double value)
    {
        double next = Round(Math.Clamp(value, 0.0, 1.0), 3);
        if (Math.Abs(next - _focus) < 1e-9)
        {
            return false;
        }

        _focus = next;
        return true;
    }
}
