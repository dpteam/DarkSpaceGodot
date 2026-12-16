using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Требуемые меры защиты от атмосферы (флаги скафандра/дыхательной системы).</summary>
[Flags]
public enum AtmosphereProtection
{
    /// <summary>Защита не требуется (атмосфера пригодна для дыхания).</summary>
    None = 0,

    /// <summary>Фильтр частиц (пыль, пепел, фотохимическая дымка, металлосиликатные аэрозоли).</summary>
    ParticulateFilter = 1 << 0,

    /// <summary>Кислотостойкий/химический фильтр (кислоты, хлор, аммиак, SO2, HCl, HF).</summary>
    AcidFilter = 1 << 1,

    /// <summary>Антикоррозийная защита скафандра и корпуса.</summary>
    CorrosionProtection = 1 << 2,

    /// <summary>«Конвертор воздуха» (плотная, но непригодная для прямого дыхания атмосфера).</summary>
    AirConverter = 1 << 3,

    /// <summary>Полностью герметичный скафандр (вакуум, малое давление, смертельная химия).</summary>
    SealedSuit = 1 << 4,
}

/// <summary>Класс токсичности атмосферы.</summary>
public enum AtmosphereToxicityClass
{
    /// <summary>Безопасная атмосфера (или отсутствие токсических газов).</summary>
    Safe = 0,

    /// <summary>Раздражающая (пыль, слабая дымка, следы токсинов).</summary>
    Irritant = 1,

    /// <summary>Токсичная.</summary>
    Toxic = 2,

    /// <summary>Коррозивная (кислоты/хлор на фоне умеренной токсичности).</summary>
    Corrosive = 3,

    /// <summary>Смертельная (без герметичного скафандра/фильтров).</summary>
    Lethal = 4,
}

/// <summary>Класс пригодности атмосферы для жизни.</summary>
public enum AtmosphereHabitabilityClass
{
    /// <summary>Непригодна для известной жизни.</summary>
    Uninhabitable = 0,

    /// <summary>Условно пригодна (жёсткие условия, нужна адаптация).</summary>
    Marginal = 1,

    /// <summary>Пригодна для углеродной жизни (есть дыхание/фотосинтез).</summary>
    Habitable = 2,
}

/// <summary>Оценка токсичности, коррозионности, ожога дыхательных путей и требований к защите.</summary>
public sealed record AtmosphereToxicityAssessment
{
    /// <summary>Индекс токсичности (0..1; объединение вкладов газов и токсичных аэрозолей).</summary>
    public double ToxicityIndex01 { get; init; }

    /// <summary>Индекс коррозионности (0..1).</summary>
    public double Corrosivity01 { get; init; }

    /// <summary>Индекс ожога/раздражения дыхательных путей (0..1).</summary>
    public double RespiratoryBurn01 { get; init; }

    /// <summary>Индекс аэрозольной нагрузки (пыль, пепел, дымка, металлы; 0..1).</summary>
    public double ParticulateLoad01 { get; init; }

    /// <summary>Класс токсичности.</summary>
    public AtmosphereToxicityClass ToxicityClass { get; init; }

    /// <summary>Парциальное давление кислорода, кПа.</summary>
    public double OxygenPartialPressureKPa { get; init; }

    /// <summary>Парциальное давление углекислого газа, кПа.</summary>
    public double CarbonDioxidePartialPressureKPa { get; init; }

    /// <summary>Парциальное давление паров воды, кПа.</summary>
    public double WaterVaporPartialPressureKPa { get; init; }

    /// <summary>Пригодна ли атмосфера для прямого дыхания человека.</summary>
    public bool IsBreathable { get; init; }

    /// <summary>Можно ли в принципе использовать «Конвертор воздуха» в этой атмосфере (давление, O2, умеренная токсичность).</summary>
    public bool SupportsAirConverter { get; init; }

    /// <summary>Требуемые меры защиты (флаги).</summary>
    public AtmosphereProtection RequiredProtection { get; init; }

    /// <summary>Нужен ли фильтр (частиц или химический).</summary>
    public bool RequiresFilter => (RequiredProtection & (AtmosphereProtection.ParticulateFilter | AtmosphereProtection.AcidFilter)) != 0;

    /// <summary>Нужен ли фильтр частиц.</summary>
    public bool RequiresParticulateFilter => (RequiredProtection & AtmosphereProtection.ParticulateFilter) != 0;

    /// <summary>Нужен ли кислотостойкий/химический фильтр.</summary>
    public bool RequiresAcidFilter => (RequiredProtection & AtmosphereProtection.AcidFilter) != 0;

    /// <summary>Нужна ли антикоррозийная защита.</summary>
    public bool RequiresCorrosionProtection => (RequiredProtection & AtmosphereProtection.CorrosionProtection) != 0;

    /// <summary>Нужен ли «Конвертор воздуха».</summary>
    public bool RequiresAirConverter => (RequiredProtection & AtmosphereProtection.AirConverter) != 0;

    /// <summary>Нужен ли герметичный скафандр.</summary>
    public bool RequiresSealedSuit => (RequiredProtection & AtmosphereProtection.SealedSuit) != 0;
}

/// <summary>Оценка пригодности атмосферы для жизни и дыхания.</summary>
public sealed record AtmosphereHabitabilityAssessment
{
    /// <summary>Пригодна ли атмосфера для дыхания человека.</summary>
    public bool HumanBreathable { get; init; }

    /// <summary>Оценка пригодности для аэробной жизни (0..1).</summary>
    public double AerobicLifeScore01 { get; init; }

    /// <summary>Оценка пригодности для фотосинтеза (свет предполагается доступным; 0..1).</summary>
    public double PhotosynthesisScore01 { get; init; }

    /// <summary>Итоговая пригодность для известной (углеродной, водной) жизни (0..1).</summary>
    public double HabitabilityScore01 { get; init; }

    /// <summary>Класс пригодности.</summary>
    public AtmosphereHabitabilityClass Class { get; init; }
}

/// <summary>
/// Детерминированный вывод опасностей состава (токсичность, коррозия, ожог путей, фильтры/конвертер)
/// и пригодности для жизни/дыхания.
/// </summary>
/// <remarks>
/// <para>
/// Токсичность: для каждого вида с предельным парциальным давлением p_lim и весом w вклад равен
/// <c>w·(1 − exp(−0.5·(p_i/p_lim − 1)))</c> при p_i &gt; p_lim; вклады объединяются как
/// <c>1 − Π(1 − contrib)</c> и дополняются токсичностью токсичных облачных слоёв.
/// </para>
/// <para>
/// Дыхание человека: давление 50…350 кПа, парциальное давление O2 16…35 кПа, CO2 ≤ 1 кПа,
/// CO ≤ 0.02 кПа, CH4 ≤ 0.5 кПа, токсичность/ожог ≤ 0.05, коррозивность ≤ 0.02, аэрозоли ≤ 0.05.
/// «Конвертор воздуха» применим при давлении 40…350 кПа, O2 ≥ 8 кПа и умеренной токсичности.
/// Все вычисления детерминированы и не используют состояние и генераторы случайных чисел.
/// </para>
/// </remarks>
public static class AtmosphereHazards
{
    /// <summary>Нижняя граница давления для дыхания человека, кПа.</summary>
    public const double BreathableMinPressureKPa = 50.0;

    /// <summary>Верхняя граница давления для дыхания человека, кПа.</summary>
    public const double BreathableMaxPressureKPa = 350.0;

    /// <summary>Минимальное парциальное давление кислорода для дыхания, кПа.</summary>
    public const double BreathableMinOxygenKPa = 16.0;

    /// <summary>Максимальное парциальное давление кислорода для дыхания, кПа.</summary>
    public const double BreathableMaxOxygenKPa = 35.0;

    /// <summary>Максимальное парциальное давление CO2 для дыхания, кПа.</summary>
    public const double BreathableMaxCarbonDioxideKPa = 1.0;

    /// <summary>Минимальное давление, при котором применим «Конвертор воздуха», кПа.</summary>
    public const double AirConverterMinPressureKPa = 40.0;

    /// <summary>Максимальное давление, при котором применим «Конвертор воздуха», кПа.</summary>
    public const double AirConverterMaxPressureKPa = 350.0;

    /// <summary>Минимальное парциальное давление кислорода для применимости «Конвертора воздуха», кПа.</summary>
    public const double AirConverterMinOxygenKPa = 8.0;

    /// <summary>Порог токсичности для требования герметичного скафандра.</summary>
    public const double LethalToxicityThreshold = 0.8;

    /// <summary>Порог ожога дыхательных путей для требования герметичного скафандра.</summary>
    public const double LethalRespiratoryThreshold = 0.7;

    /// <summary>Порог аэрозольной нагрузки для фильтра частиц.</summary>
    public const double ParticulateFilterThreshold = 0.1;

    /// <summary>Порог коррозивности для химического фильтра и антикоррозийной защиты.</summary>
    public const double AcidFilterThreshold = 0.15;

    /// <summary>
    /// Выводит оценку токсичности; облачный профиль вычисляется автоматически.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <returns>Оценка токсичности и требований к защите.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    public static AtmosphereToxicityAssessment DeriveToxicity(AtmosphereColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return DeriveToxicity(column, AtmosphereCloudModel.Derive(column));
    }

    /// <summary>
    /// Выводит оценку токсичности из колонки и облачного профиля.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <param name="clouds">Облачный профиль.</param>
    /// <returns>Оценка токсичности и требований к защите.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static AtmosphereToxicityAssessment DeriveToxicity(AtmosphereColumn column, AtmosphereCloudProfile clouds)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(clouds);
        AtmosphereColumn c = column.Clamped();
        if (c.IsAirless)
        {
            return new AtmosphereToxicityAssessment
            {
                ToxicityClass = AtmosphereToxicityClass.Safe,
                IsBreathable = false,
                SupportsAirConverter = false,
                RequiredProtection = AtmosphereProtection.SealedSuit,
            };
        }

        AtmosphereComposition comp = c.Composition;
        double pressure = c.SurfacePressureKPa;
        double pressureAtm = c.PressureAtm;
        double effectivePressure = Math.Max(0.05, pressureAtm);
        double fO2 = comp.GetFraction(AtmosphereSpecies.O2);
        double fCO2 = comp.GetFraction(AtmosphereSpecies.CO2);
        double fH2O = comp.GetFraction(AtmosphereSpecies.H2O);
        double fCH4 = comp.GetFraction(AtmosphereSpecies.CH4);
        double fCO = comp.GetFraction(AtmosphereSpecies.CO);

        double survival = 1.0;
        double corrSum = 0.0;
        double respSum = 0.0;
        for (int i = 0; i < comp.Shares.Count; i++)
        {
            AtmosphereGasShare share = comp.Shares[i];
            AtmosphereSpeciesInfo info = AtmosphereSpeciesTable.Get(share.Species);
            if (!info.IsAerosol && info.ToxicityLimitKPa > 0.0 && info.ToxicityWeight > 0.0)
            {
                double partial = pressure * share.MoleFraction;
                double ratio = partial / info.ToxicityLimitKPa;
                if (ratio > 1.0 && double.IsFinite(ratio))
                {
                    double contribution = info.ToxicityWeight * (1.0 - Math.Exp(-0.5 * (ratio - 1.0)));
                    survival *= 1.0 - Clamp01(contribution);
                }
            }

            corrSum += share.MoleFraction * effectivePressure * info.CorrosivityWeight;
            respSum += share.MoleFraction * effectivePressure * info.RespiratoryBurnWeight;
        }

        double gasToxicity = Clamp01(1.0 - survival);
        double gasCorrosivity = Clamp01(1.0 - Math.Exp(-Math.Max(0.0, corrSum)));
        double gasRespiratory = Clamp01(1.0 - Math.Exp(-Math.Max(0.0, respSum)));

        double cloudToxicity = 0.0;
        double cloudCorrosivity = 0.0;
        double cloudRespiratory = 0.0;
        double cloudParticulate = 0.0;
        for (int i = 0; i < clouds.Layers.Count; i++)
        {
            AtmosphereCloudLayer layer = clouds.Layers[i];
            double opacity = Clamp01(layer.Opacity01);
            ResolveCloudHazard(layer.Kind, out double tox, out double corr, out double resp, out double part, out bool particulate);
            cloudToxicity = Math.Max(cloudToxicity, tox * opacity);
            cloudCorrosivity = Math.Max(cloudCorrosivity, corr * opacity);
            cloudRespiratory = Math.Max(cloudRespiratory, resp * opacity);
            if (particulate)
            {
                cloudParticulate = Math.Max(cloudParticulate, part * opacity);
            }
        }

        double toxicity = Clamp01(1.0 - ((1.0 - gasToxicity) * (1.0 - Clamp01(cloudToxicity))));
        double corrosivity = Clamp01(1.0 - ((1.0 - gasCorrosivity) * (1.0 - Clamp01(cloudCorrosivity))));
        double respiratory = Clamp01(1.0 - ((1.0 - gasRespiratory) * (1.0 - Clamp01(cloudRespiratory))));
        double particulateLoad = Clamp01(
            cloudParticulate
            + comp.GetFraction(AtmosphereSpecies.Dust)
            + comp.GetFraction(AtmosphereSpecies.Ash)
            + comp.GetFraction(AtmosphereSpecies.MetalVapor)
            + comp.GetFraction(AtmosphereSpecies.SilicateVapor));

        double oxygenPartial = pressure * fO2;
        double carbonDioxidePartial = pressure * fCO2;
        double waterPartial = pressure * fH2O;
        double carbonMonoxidePartial = pressure * fCO;
        double methanePartial = pressure * fCH4;

        bool breathable = c.HasAtmosphere
            && pressure >= BreathableMinPressureKPa
            && pressure <= BreathableMaxPressureKPa
            && oxygenPartial >= BreathableMinOxygenKPa
            && oxygenPartial <= BreathableMaxOxygenKPa
            && carbonDioxidePartial <= BreathableMaxCarbonDioxideKPa
            && carbonMonoxidePartial <= 0.02
            && methanePartial <= 0.5
            && toxicity <= 0.05
            && respiratory <= 0.05
            && corrosivity <= 0.02
            && particulateLoad <= 0.05;

        bool supportsAirConverter = c.HasAtmosphere
            && pressure >= AirConverterMinPressureKPa
            && pressure <= AirConverterMaxPressureKPa
            && oxygenPartial >= AirConverterMinOxygenKPa
            && toxicity <= 0.35
            && respiratory <= 0.35;

        AtmosphereProtection protection = AtmosphereProtection.None;
        if (!breathable)
        {
            if (!c.HasAtmosphere || pressure < AirConverterMinPressureKPa)
            {
                protection |= AtmosphereProtection.SealedSuit;
            }
            else
            {
                protection |= AtmosphereProtection.AirConverter;
            }

            if (particulateLoad >= ParticulateFilterThreshold)
            {
                protection |= AtmosphereProtection.ParticulateFilter;
            }

            if (corrosivity >= AcidFilterThreshold || respiratory >= 0.5)
            {
                protection |= AtmosphereProtection.AcidFilter | AtmosphereProtection.CorrosionProtection;
            }

            if (toxicity >= LethalToxicityThreshold || respiratory >= LethalRespiratoryThreshold)
            {
                protection |= AtmosphereProtection.SealedSuit;
            }
        }

        AtmosphereToxicityClass toxicityClass;
        if (breathable)
        {
            toxicityClass = AtmosphereToxicityClass.Safe;
        }
        else if (toxicity >= LethalToxicityThreshold || respiratory >= 0.75 || corrosivity >= 0.9)
        {
            toxicityClass = AtmosphereToxicityClass.Lethal;
        }
        else if (corrosivity >= 0.4)
        {
            toxicityClass = AtmosphereToxicityClass.Corrosive;
        }
        else if (toxicity >= 0.55 || respiratory >= 0.5)
        {
            toxicityClass = AtmosphereToxicityClass.Toxic;
        }
        else if (toxicity >= 0.08 || respiratory >= 0.08 || corrosivity >= 0.08 || particulateLoad >= ParticulateFilterThreshold)
        {
            toxicityClass = AtmosphereToxicityClass.Irritant;
        }
        else
        {
            toxicityClass = AtmosphereToxicityClass.Safe;
        }

        return new AtmosphereToxicityAssessment
        {
            ToxicityIndex01 = toxicity,
            Corrosivity01 = corrosivity,
            RespiratoryBurn01 = respiratory,
            ParticulateLoad01 = particulateLoad,
            ToxicityClass = toxicityClass,
            OxygenPartialPressureKPa = oxygenPartial,
            CarbonDioxidePartialPressureKPa = carbonDioxidePartial,
            WaterVaporPartialPressureKPa = waterPartial,
            IsBreathable = breathable,
            SupportsAirConverter = supportsAirConverter,
            RequiredProtection = protection,
        };
    }

    /// <summary>
    /// Выводит оценку пригодности для жизни и дыхания; токсичность вычисляется автоматически.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <returns>Оценка пригодности.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    public static AtmosphereHabitabilityAssessment DeriveHabitability(AtmosphereColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return DeriveHabitability(column, DeriveToxicity(column));
    }

    /// <summary>
    /// Выводит оценку пригодности для жизни и дыхания из колонки и оценки токсичности.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <param name="toxicity">Оценка токсичности.</param>
    /// <returns>Оценка пригодности.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static AtmosphereHabitabilityAssessment DeriveHabitability(
        AtmosphereColumn column,
        AtmosphereToxicityAssessment toxicity)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(toxicity);
        AtmosphereColumn c = column.Clamped();
        bool human = toxicity.IsBreathable;
        if (c.IsAirless)
        {
            return new AtmosphereHabitabilityAssessment
            {
                HumanBreathable = false,
                AerobicLifeScore01 = 0.0,
                PhotosynthesisScore01 = 0.0,
                HabitabilityScore01 = 0.0,
                Class = AtmosphereHabitabilityClass.Uninhabitable,
            };
        }

        AtmosphereComposition comp = c.Composition;
        double pressure = c.SurfacePressureKPa;
        double temperature = c.SurfaceTemperatureK;
        double fH2O = comp.GetFraction(AtmosphereSpecies.H2O);
        double fCO2 = comp.GetFraction(AtmosphereSpecies.CO2);

        double toxDamp = Clamp01(1.0 - toxicity.ToxicityIndex01);
        double respDamp = Clamp01(1.0 - toxicity.RespiratoryBurn01);
        double corrDamp = Clamp01(1.0 - (2.0 * toxicity.Corrosivity01));
        double partDamp = Clamp01(1.0 - (1.5 * toxicity.ParticulateLoad01));
        double co2Damp = Clamp01(1.0 - Math.Max(0.0, toxicity.CarbonDioxidePartialPressureKPa - 1.0) / 20.0);

        double waterFactor = 0.5 + (0.5 * Clamp01(fH2O / 0.002));
        double waterPhoto = fH2O >= 5.0e-5 ? 1.0 : 0.15;

        double pressureWindowAerobic = Window(pressure, 20.0, 40.0, 400.0, 800.0);
        double oxygenWindow = Window(toxicity.OxygenPartialPressureKPa, 8.0, 16.0, 28.0, 40.0);
        double temperatureWindowAerobic = Window(temperature, 250.0, 268.0, 310.0, 330.0);
        double aerobic = pressureWindowAerobic
            * oxygenWindow
            * co2Damp
            * toxDamp
            * respDamp
            * corrDamp
            * partDamp
            * temperatureWindowAerobic
            * waterFactor;

        double pressureWindowPhoto = Window(pressure, 10.0, 25.0, 500.0, 900.0);
        double temperatureWindowPhoto = Window(temperature, 245.0, 265.0, 320.0, 345.0);
        double co2Factor = fCO2 >= 1.0e-5 ? Clamp01(0.25 + (0.75 * Clamp01(fCO2 / 0.0004))) : 0.0;
        double photosynthesis = pressureWindowPhoto
            * temperatureWindowPhoto
            * co2Factor
            * toxDamp
            * respDamp
            * corrDamp
            * partDamp
            * waterPhoto;

        aerobic = Clamp01(aerobic);
        photosynthesis = Clamp01(photosynthesis);
        double score = Clamp01(Math.Max(human ? 1.0 : 0.0, Math.Max(aerobic, photosynthesis * 0.85)));
        AtmosphereHabitabilityClass habitabilityClass = score < 0.2
            ? AtmosphereHabitabilityClass.Uninhabitable
            : (score < 0.55 ? AtmosphereHabitabilityClass.Marginal : AtmosphereHabitabilityClass.Habitable);

        return new AtmosphereHabitabilityAssessment
        {
            HumanBreathable = human,
            AerobicLifeScore01 = aerobic,
            PhotosynthesisScore01 = photosynthesis,
            HabitabilityScore01 = score,
            Class = habitabilityClass,
        };
    }

    private static void ResolveCloudHazard(
        AtmosphereCloudType kind,
        out double toxicity,
        out double corrosivity,
        out double respiratory,
        out double particulate,
        out bool isParticulate)
    {
        toxicity = 0.0;
        corrosivity = 0.0;
        respiratory = 0.0;
        particulate = 0.0;
        isParticulate = false;
        switch (kind)
        {
            case AtmosphereCloudType.SulfuricAcid:
                toxicity = 0.25;
                corrosivity = 0.7;
                respiratory = 0.5;
                break;
            case AtmosphereCloudType.Dust:
                toxicity = 0.1;
                corrosivity = 0.02;
                respiratory = 0.25;
                particulate = 1.0;
                isParticulate = true;
                break;
            case AtmosphereCloudType.VolcanicAsh:
                toxicity = 0.35;
                corrosivity = 0.15;
                respiratory = 0.4;
                particulate = 1.0;
                isParticulate = true;
                break;
            case AtmosphereCloudType.PhotochemicalHaze:
                toxicity = 0.3;
                corrosivity = 0.15;
                respiratory = 0.35;
                particulate = 0.8;
                isParticulate = true;
                break;
            case AtmosphereCloudType.MetalSilicate:
                toxicity = 0.3;
                corrosivity = 0.2;
                respiratory = 0.5;
                particulate = 1.0;
                isParticulate = true;
                break;
        }
    }

    private static double Window(double value, double minEdge, double minFull, double maxFull, double maxEdge)
    {
        if (!double.IsFinite(value) || value <= minEdge || value >= maxEdge)
        {
            return 0.0;
        }

        if (value < minFull)
        {
            return SmoothStep((value - minEdge) / (minFull - minEdge));
        }

        if (value > maxFull)
        {
            return SmoothStep((maxEdge - value) / (maxEdge - maxFull));
        }

        return 1.0;
    }

    private static double SmoothStep(double x)
    {
        double t = Clamp01(x);
        return t * t * (3.0 - (2.0 * t));
    }

    private static double Clamp01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }
}
