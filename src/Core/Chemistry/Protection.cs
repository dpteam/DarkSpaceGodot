using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Chemistry;

/// <summary>Характеристики защиты от одного класса опасности среды.</summary>
/// <param name="Kind">Класс опасности.</param>
/// <param name="Resistance01">Базовое снижение опасности 0..1.</param>
/// <param name="Threshold">Порог начала опасности: °C для холода/жары, Зв/ч для радиации, индекс для токсичности.</param>
/// <param name="EnergyPerSecond">Расход энергии при активной защите, единиц/с.</param>
/// <param name="Penalty01">Штраф при активной защите 0..1 (например, к подвижности).</param>
/// <param name="Bonus01">Дополнительный бонус к снижению опасности 0..1.</param>
public sealed record HazardResistance(
    HazardKind Kind,
    double Resistance01,
    double Threshold,
    double EnergyPerSecond,
    double Penalty01 = 0.0,
    double Bonus01 = 0.0)
{
    /// <summary>Суммарное эффективное сопротивление с учётом бонуса, ограниченное 0..0.99.</summary>
    public double EffectiveResistance01
    {
        get
        {
            double baseValue = double.IsFinite(Resistance01) ? Math.Clamp(Resistance01, 0.0, 1.0) : 0.0;
            double bonus = double.IsFinite(Bonus01) ? Math.Clamp(Bonus01, 0.0, 1.0) : 0.0;
            return Math.Clamp(baseValue + bonus, 0.0, 0.99);
        }
    }
}

/// <summary>Результат применения защиты к заданному уровню опасности.</summary>
/// <param name="Kind">Класс опасности.</param>
/// <param name="IsActive">Активна ли защита (опасность выше порога и есть энергия).</param>
/// <param name="Threshold">Порог опасности.</param>
/// <param name="RawSeverity">Сырая опасность сверх порога (в единицах класса).</param>
/// <param name="ResidualSeverity">Остаточная опасность сверх порога после защиты.</param>
/// <param name="EffectiveLevel">Эффективный уровень среды (температура/мощность дозы/индекс).</param>
/// <param name="EffectiveResistance01">Применённое сопротивление 0..0.99.</param>
/// <param name="EnergyCostPerSecond">Расход энергии, единиц/с.</param>
/// <param name="Penalty01">Штраф при активной защите 0..1.</param>
/// <param name="Bonus01">Бонус при активной защите 0..1.</param>
public sealed record ProtectionEffect(
    HazardKind Kind,
    bool IsActive,
    double Threshold,
    double RawSeverity,
    double ResidualSeverity,
    double EffectiveLevel,
    double EffectiveResistance01,
    double EnergyCostPerSecond,
    double Penalty01,
    double Bonus01);

/// <summary>Профиль защиты скафандра или корабля: физические слои и активные системы по классам опасностей.</summary>
/// <param name="Id">Идентификатор профиля.</param>
/// <param name="DisplayName">Русское название.</param>
/// <param name="IsShip">Защита корабля (иначе — скафандра).</param>
/// <param name="ShieldingLayers">Физические слои экранирования радиации.</param>
/// <param name="Radiation">Активная защита от радиации.</param>
/// <param name="Cold">Активная защита от холода.</param>
/// <param name="Heat">Активная защита от жары.</param>
/// <param name="Toxicity">Активная защита от токсичности.</param>
public sealed record ProtectionProfile(
    string Id,
    string DisplayName,
    bool IsShip,
    IReadOnlyList<ShieldingLayer> ShieldingLayers,
    HazardResistance Radiation,
    HazardResistance Cold,
    HazardResistance Heat,
    HazardResistance Toxicity)
{
    /// <summary>Суммарное пропускание физических слоёв для указанного вида излучения.</summary>
    /// <param name="kind">Вид излучения.</param>
    public double RadiationTransmission(RadiationKind kind)
        => RadiationShielding.Transmit(kind, ShieldingLayers);

    /// <summary>Внешняя мощность дозы после физических слоёв профиля (без активной защиты), Зв/ч.</summary>
    /// <param name="externalDoseRateSvPerHour">Внешняя мощность дозы, Зв/ч.</param>
    /// <param name="kind">Вид излучения.</param>
    public double EffectiveDoseRate(double externalDoseRateSvPerHour, RadiationKind kind = RadiationKind.Gamma)
    {
        if (!double.IsFinite(externalDoseRateSvPerHour) || externalDoseRateSvPerHour <= 0.0)
        {
            return 0.0;
        }

        return externalDoseRateSvPerHour * RadiationTransmission(kind);
    }

    /// <summary>Применяет защиту к уровню опасности выбранного класса.</summary>
    /// <param name="kind">Класс опасности.</param>
    /// <param name="level">Уровень среды (температура °C, мощность дозы Зв/ч или токсичность 0..1).</param>
    /// <param name="energyAvailable">Есть ли энергия для активной защиты.</param>
    public ProtectionEffect Evaluate(HazardKind kind, double level, bool energyAvailable = true)
    {
        HazardResistance resistance = GetResistance(kind);
        double threshold = double.IsFinite(resistance.Threshold) ? resistance.Threshold : 0.0;
        double safeLevel = double.IsFinite(level) ? level : threshold;
        double raw = kind switch
        {
            HazardKind.Cold => Math.Max(0.0, threshold - safeLevel),
            HazardKind.Heat => Math.Max(0.0, safeLevel - threshold),
            HazardKind.Radiation => Math.Max(0.0, safeLevel - threshold),
            HazardKind.Toxicity => Math.Max(0.0, safeLevel - threshold),
            _ => 0.0,
        };
        double effectiveResistance = resistance.EffectiveResistance01;
        bool active = raw > 0.0 && energyAvailable && effectiveResistance > 0.0;
        double residual = active ? raw * (1.0 - effectiveResistance) : raw;
        double effectiveLevel;
        if (raw <= 0.0)
        {
            effectiveLevel = safeLevel;
        }
        else
        {
            effectiveLevel = kind == HazardKind.Cold ? threshold - residual : threshold + residual;
        }

        if (!double.IsFinite(effectiveLevel))
        {
            effectiveLevel = safeLevel;
        }

        double energy = active && double.IsFinite(resistance.EnergyPerSecond) && resistance.EnergyPerSecond > 0.0
            ? resistance.EnergyPerSecond
            : 0.0;
        double penalty = active && double.IsFinite(resistance.Penalty01)
            ? Math.Clamp(resistance.Penalty01, 0.0, 1.0)
            : 0.0;
        double bonus = active && double.IsFinite(resistance.Bonus01)
            ? Math.Clamp(resistance.Bonus01, 0.0, 1.0)
            : 0.0;
        return new ProtectionEffect(
            kind,
            active,
            threshold,
            raw,
            residual,
            effectiveLevel,
            effectiveResistance,
            energy,
            penalty,
            bonus);
    }

    /// <summary>Оценивает защиту от радиации с учётом физических слоёв профиля.</summary>
    /// <param name="externalDoseRateSvPerHour">Внешняя мощность дозы, Зв/ч.</param>
    /// <param name="kind">Вид излучения.</param>
    /// <param name="energyAvailable">Есть ли энергия для активной защиты.</param>
    public ProtectionEffect EvaluateRadiationDose(
        double externalDoseRateSvPerHour,
        RadiationKind kind = RadiationKind.Gamma,
        bool energyAvailable = true)
        => Evaluate(HazardKind.Radiation, EffectiveDoseRate(externalDoseRateSvPerHour, kind), energyAvailable);

    /// <summary>Оценивает защиту от холода по температуре, °C.</summary>
    /// <param name="temperatureC">Температура среды, °C.</param>
    /// <param name="energyAvailable">Есть ли энергия.</param>
    public ProtectionEffect EvaluateCold(double temperatureC, bool energyAvailable = true)
        => Evaluate(HazardKind.Cold, temperatureC, energyAvailable);

    /// <summary>Оценивает защиту от жары по температуре, °C.</summary>
    /// <param name="temperatureC">Температура среды, °C.</param>
    /// <param name="energyAvailable">Есть ли энергия.</param>
    public ProtectionEffect EvaluateHeat(double temperatureC, bool energyAvailable = true)
        => Evaluate(HazardKind.Heat, temperatureC, energyAvailable);

    /// <summary>Оценивает защиту от токсичности 0..1.</summary>
    /// <param name="toxicity01">Уровень токсичности 0..1.</param>
    /// <param name="energyAvailable">Есть ли энергия.</param>
    public ProtectionEffect EvaluateToxicity(double toxicity01, bool energyAvailable = true)
        => Evaluate(HazardKind.Toxicity, toxicity01, energyAvailable);

    /// <summary>Оценивает все четыре класса опасностей в фиксированном порядке.</summary>
    /// <param name="temperatureC">Температура среды, °C.</param>
    /// <param name="doseRateSvPerHour">Мощность дозы, Зв/ч (до физических слоёв).</param>
    /// <param name="toxicity01">Токсичность 0..1.</param>
    /// <param name="energyAvailable">Есть ли энергия.</param>
    /// <param name="kind">Вид излучения для физических слоёв.</param>
    public IReadOnlyList<ProtectionEffect> EvaluateAll(
        double temperatureC,
        double doseRateSvPerHour,
        double toxicity01,
        bool energyAvailable = true,
        RadiationKind kind = RadiationKind.Gamma)
    {
        var effects = new List<ProtectionEffect>(4)
        {
            EvaluateRadiationDose(doseRateSvPerHour, kind, energyAvailable),
            EvaluateCold(temperatureC, energyAvailable),
            EvaluateHeat(temperatureC, energyAvailable),
            EvaluateToxicity(toxicity01, energyAvailable),
        };
        return effects;
    }

    /// <summary>Суммарный расход энергии активными системами для заданной среды, единиц/с.</summary>
    /// <param name="temperatureC">Температура среды, °C.</param>
    /// <param name="doseRateSvPerHour">Мощность дозы, Зв/ч.</param>
    /// <param name="toxicity01">Токсичность 0..1.</param>
    /// <param name="energyAvailable">Есть ли энергия.</param>
    /// <param name="kind">Вид излучения.</param>
    public double TotalEnergyCostPerSecond(
        double temperatureC,
        double doseRateSvPerHour,
        double toxicity01,
        bool energyAvailable = true,
        RadiationKind kind = RadiationKind.Gamma)
    {
        IReadOnlyList<ProtectionEffect> effects = EvaluateAll(temperatureC, doseRateSvPerHour, toxicity01, energyAvailable, kind);
        double total = 0.0;
        for (int i = 0; i < effects.Count; i++)
        {
            total += effects[i].EnergyCostPerSecond;
        }

        return total;
    }

    private HazardResistance GetResistance(HazardKind kind) => kind switch
    {
        HazardKind.Radiation => Radiation,
        HazardKind.Cold => Cold,
        HazardKind.Heat => Heat,
        HazardKind.Toxicity => Toxicity,
        _ => Radiation,
    };
}

/// <summary>Каталог типовых профилей защиты скафандра и корабля.</summary>
public static class ProtectionCatalog
{
    private static readonly ProtectionProfile[] Profiles = Build();

    /// <summary>Все профили в фиксированном порядке.</summary>
    public static IReadOnlyList<ProtectionProfile> All => Profiles;

    /// <summary>Профиль по идентификатору (без учёта регистра) или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор профиля.</param>
    public static ProtectionProfile? Get(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string trimmed = id.Trim();
        for (int i = 0; i < Profiles.Length; i++)
        {
            if (string.Equals(Profiles[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return Profiles[i];
            }
        }

        return null;
    }

    /// <summary>Пытается получить профиль по идентификатору.</summary>
    /// <param name="id">Идентификатор профиля.</param>
    /// <param name="profile">Найденный профиль или <see langword="null"/>.</param>
    public static bool TryGet(string? id, out ProtectionProfile? profile)
    {
        profile = Get(id);
        return profile is not null;
    }

    private static ProtectionProfile[] Build()
    {
        ShieldingLayer suitThin = new(MediumKind.Spacesuit, 0.002);
        ShieldingLayer suitThick = new(MediumKind.Spacesuit, 0.004);
        ShieldingLayer suitLead = new(MediumKind.Lead, 0.001);
        ShieldingLayer hullThin = new(MediumKind.Metal, 0.02);
        ShieldingLayer hullThick = new(MediumKind.Metal, 0.05);
        ShieldingLayer hullLead = new(MediumKind.Lead, 0.01);

        return new[]
        {
            new ProtectionProfile(
                "suit-basic",
                "Базовый скафандр",
                false,
                new[] { suitThin },
                new HazardResistance(HazardKind.Radiation, 0.10, 1.0e-5, 0.05),
                new HazardResistance(HazardKind.Cold, 0.35, -10.0, 0.10),
                new HazardResistance(HazardKind.Heat, 0.25, 45.0, 0.12),
                new HazardResistance(HazardKind.Toxicity, 0.20, 0.10, 0.02)),
            new ProtectionProfile(
                "suit-cold",
                "Утеплённый скафандр",
                false,
                new[] { suitThick },
                new HazardResistance(HazardKind.Radiation, 0.20, 1.0e-5, 0.10),
                new HazardResistance(HazardKind.Cold, 0.80, -10.0, 0.25, 0.10),
                new HazardResistance(HazardKind.Heat, 0.20, 45.0, 0.15),
                new HazardResistance(HazardKind.Toxicity, 0.20, 0.10, 0.02)),
            new ProtectionProfile(
                "suit-heat",
                "Термозащитный скафандр",
                false,
                new[] { suitThick },
                new HazardResistance(HazardKind.Radiation, 0.20, 1.0e-5, 0.10),
                new HazardResistance(HazardKind.Cold, 0.30, -10.0, 0.15),
                new HazardResistance(HazardKind.Heat, 0.80, 45.0, 0.35, 0.10),
                new HazardResistance(HazardKind.Toxicity, 0.30, 0.10, 0.03)),
            new ProtectionProfile(
                "suit-radiation",
                "Противорадиационный скафандр",
                false,
                new[] { suitThin, suitLead },
                new HazardResistance(HazardKind.Radiation, 0.85, 1.0e-5, 0.40, 0.15),
                new HazardResistance(HazardKind.Cold, 0.35, -10.0, 0.12),
                new HazardResistance(HazardKind.Heat, 0.25, 45.0, 0.15),
                new HazardResistance(HazardKind.Toxicity, 0.25, 0.10, 0.02)),
            new ProtectionProfile(
                "ship-basic",
                "Базовый корабль",
                true,
                new[] { hullThin },
                new HazardResistance(HazardKind.Radiation, 0.30, 1.0e-4, 0.20),
                new HazardResistance(HazardKind.Cold, 0.40, -10.0, 0.50),
                new HazardResistance(HazardKind.Heat, 0.40, 45.0, 0.80),
                new HazardResistance(HazardKind.Toxicity, 0.30, 0.10, 0.10)),
            new ProtectionProfile(
                "ship-radiation",
                "Противорадиационная защита корабля",
                true,
                new[] { hullThick, hullLead },
                new HazardResistance(HazardKind.Radiation, 0.80, 1.0e-4, 1.00),
                new HazardResistance(HazardKind.Cold, 0.40, -10.0, 0.50),
                new HazardResistance(HazardKind.Heat, 0.40, 45.0, 0.80),
                new HazardResistance(HazardKind.Toxicity, 0.30, 0.10, 0.10)),
            new ProtectionProfile(
                "ship-thermal",
                "Термозащита корабля",
                true,
                new[] { hullThin },
                new HazardResistance(HazardKind.Radiation, 0.30, 1.0e-4, 0.20),
                new HazardResistance(HazardKind.Cold, 0.70, -10.0, 0.70, 0.05),
                new HazardResistance(HazardKind.Heat, 0.75, 45.0, 1.20, 0.05),
                new HazardResistance(HazardKind.Toxicity, 0.30, 0.10, 0.10)),
        };
    }
}

/// <summary>Оценка радиационного фона предмета по происхождению и материалу/изотопу.</summary>
/// <param name="PlaceRadiationLevel01">Уровень радиации места происхождения 0..1.</param>
/// <param name="MaterialId">Материал предмета (может быть <see langword="null"/>).</param>
/// <param name="IsotopeId">Изотоп в составе (может быть <see langword="null"/>).</param>
/// <param name="MassKg">Масса предмета, кг.</param>
/// <param name="DistanceMeters">Расстояние от предмета, м.</param>
/// <param name="ActivityBq">Оценённая активность, Бк.</param>
/// <param name="Kind">Преобладающий вид излучения.</param>
/// <param name="DoseRateAtOneMeterSvPerHour">Мощность дозы на 1 м, Зв/ч.</param>
/// <param name="DoseRateAtDistanceSvPerHour">Мощность дозы на рабочем расстоянии, Зв/ч.</param>
/// <param name="RequiresShielding">Нужна ли защита (доза выше рекомендуемого предела).</param>
/// <param name="RequiredResistance01">Требуемое снижение дозы 0..0.99.</param>
public sealed record ItemRadiationProfile(
    double PlaceRadiationLevel01,
    string? MaterialId,
    string? IsotopeId,
    double MassKg,
    double DistanceMeters,
    double ActivityBq,
    RadiationKind Kind,
    double DoseRateAtOneMeterSvPerHour,
    double DoseRateAtDistanceSvPerHour,
    bool RequiresShielding,
    double RequiredResistance01);

/// <summary>
/// Оценка фона предмета и требуемой защиты по происхождению (уровень радиации места, материал/изотоп, масса).
/// Только данные/API; генератор предметов и инвентарь не изменяются.
/// </summary>
public static class ItemRadiationEstimator
{
    /// <summary>Рекомендуемый предел мощности дозы от предмета на рабочем расстоянии, Зв/ч (10 мкЗв/ч).</summary>
    public const double RecommendedDoseRateLimitSvPerHour = 1.0e-5;

    /// <summary>Вклад фона места в дозу на 1 м на 1 кг при уровне радиации 1.0, Зв/ч.</summary>
    public const double PlaceDoseAtOneMeterPerKgAtLevel1 = 2.0e-6;

    /// <summary>Активность материала места на 1 кг при уровне радиации 1.0, Бк/кг.</summary>
    public const double PlaceActivityBqPerKgAtLevel1 = 1000.0;

    /// <summary>Коэффициент материала по склонности концентрировать природные радионуклиды.</summary>
    /// <param name="materialId">Идентификатор материала.</param>
    public static double MaterialActivityFactor(string? materialId)
    {
        string id = (materialId ?? string.Empty).Trim().ToLowerInvariant();
        return id switch
        {
            "radium" or "радий" => 1000.0,
            "uranium" or "uranite" or "pitchblende" or "уранит" or "уран" => 50.0,
            "exotic" or "crystal" or "crystals" or "экзотика" or "кристаллы" => 20.0,
            "granite" or "гранит" => 2.0,
            "glass" or "стекло" => 1.5,
            "regolith" or "soil" or "basalt" or "реголит" or "грунт" or "базальт" => 1.0,
            "steel" or "iron" or "lead" or "metal" or "сталь" or "железо" or "свинец" or "металл" => 0.05,
            _ => 1.0,
        };
    }

    /// <summary>Требуемое сопротивление защите, чтобы снизить мощность дозы до предела.</summary>
    /// <param name="doseRateSvPerHour">Мощность дозы, Зв/ч.</param>
    /// <param name="limitSvPerHour">Предел, Зв/ч (по умолчанию <see cref="RecommendedDoseRateLimitSvPerHour"/>).</param>
    public static double RequiredResistanceForDoseRate(
        double doseRateSvPerHour,
        double limitSvPerHour = RecommendedDoseRateLimitSvPerHour)
    {
        double limit = double.IsFinite(limitSvPerHour) && limitSvPerHour > 0.0
            ? limitSvPerHour
            : RecommendedDoseRateLimitSvPerHour;
        if (!double.IsFinite(doseRateSvPerHour) || doseRateSvPerHour <= limit)
        {
            return 0.0;
        }

        return Math.Clamp(1.0 - (limit / doseRateSvPerHour), 0.0, 0.99);
    }

    /// <summary>Оценивает радиационный фон предмета по происхождению и материалу/изотопу.</summary>
    /// <param name="placeRadiationLevel01">Уровень радиации места 0..1.</param>
    /// <param name="materialId">Материал предмета или <see langword="null"/>.</param>
    /// <param name="isotopeId">Изотоп предмета или <see langword="null"/>.</param>
    /// <param name="massKg">Масса предмета, кг.</param>
    /// <param name="distanceMeters">Рабочее расстояние, м (нечисловое/≤ 0 прижимается к 0.05 м).</param>
    public static ItemRadiationProfile Estimate(
        double placeRadiationLevel01,
        string? materialId,
        string? isotopeId,
        double massKg,
        double distanceMeters = 1.0)
    {
        double level = double.IsFinite(placeRadiationLevel01) ? Math.Clamp(placeRadiationLevel01, 0.0, 1.0) : 0.0;
        double mass = double.IsFinite(massKg) && massKg > 0.0 ? Math.Min(massKg, 100_000.0) : 0.0;
        double distance = double.IsFinite(distanceMeters) && distanceMeters > 0.05 ? distanceMeters : 0.05;
        if (distance > 1.0e9)
        {
            distance = 1.0e9;
        }

        double factor = MaterialActivityFactor(materialId);
        double activityFromPlace = level * mass * PlaceActivityBqPerKgAtLevel1 * factor;
        double doseFromPlace = level * mass * PlaceDoseAtOneMeterPerKgAtLevel1 * factor;

        double isotopeActivity = 0.0;
        double isotopeDose = 0.0;
        RadiationKind kind = RadiationKind.Gamma;
        if (!string.IsNullOrWhiteSpace(isotopeId) && RadionuclideCatalog.TryGet(isotopeId, out RadionuclideData? nuclide) && nuclide is not null)
        {
            isotopeActivity = nuclide.SpecificActivityBqPerKg * mass;
            isotopeDose = isotopeActivity * nuclide.GammaDoseConstantSvM2PerHourPerBq;
            kind = nuclide.ExternalKind;
        }

        double activity = SanitizeNonNegative(activityFromPlace + isotopeActivity);
        double doseAtOneMeter = SanitizeNonNegative(doseFromPlace + isotopeDose);
        double doseAtDistance = SanitizeNonNegative(doseAtOneMeter / (distance * distance));
        bool requires = doseAtDistance > RecommendedDoseRateLimitSvPerHour;
        double required = RequiredResistanceForDoseRate(doseAtDistance);
        return new ItemRadiationProfile(
            level,
            materialId,
            isotopeId,
            mass,
            distance,
            activity,
            kind,
            doseAtOneMeter,
            doseAtDistance,
            requires,
            required);
    }

    private static double SanitizeNonNegative(double value)
        => double.IsFinite(value) && value > 0.0 ? value : 0.0;
}
