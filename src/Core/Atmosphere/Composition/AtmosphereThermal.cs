using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Класс парникового эффекта по оценке ΔT.</summary>
public enum AtmosphereGreenhouseClass
{
    /// <summary>Пренебрежимый (ΔT &lt; 3 К).</summary>
    Negligible = 0,

    /// <summary>Слабый (ΔT &lt; 15 К).</summary>
    Weak = 1,

    /// <summary>Умеренный (ΔT &lt; 50 К).</summary>
    Moderate = 2,

    /// <summary>Сильный (ΔT &lt; 150 К).</summary>
    Strong = 3,

    /// <summary>Неуправляемый/экстремальный (ΔT ≥ 150 К), как на Венере.</summary>
    Runaway = 4,
}

/// <summary>Оценка парникового эффекта атмосферы (серая модель с инфракрасной оптической толщей).</summary>
public sealed record AtmosphereGreenhouseProfile
{
    /// <summary>Эффективная инфракрасная оптическая толща τ_IR.</summary>
    public double InfraredOpticalDepth { get; init; }

    /// <summary>Оценка парникового разогрева ΔT, К.</summary>
    public double GreenhouseDeltaTK { get; init; }

    /// <summary>Доля разогрева в температуре поверхности ΔT/T_surface (0..1).</summary>
    public double GreenhouseIndex01 { get; init; }

    /// <summary>Эффективная излучающая температура T_surface − ΔT, К.</summary>
    public double EffectiveRadiatingTemperatureK { get; init; }

    /// <summary>Температура поверхности, К.</summary>
    public double SurfaceTemperatureK { get; init; }

    /// <summary>Температура поверхности, °C.</summary>
    public double SurfaceTemperatureCelsius => SurfaceTemperatureK - 273.15;

    /// <summary>Класс парникового эффекта.</summary>
    public AtmosphereGreenhouseClass GreenhouseClass { get; init; }
}

/// <summary>Оценка экранирования радиации атмосферой.</summary>
public sealed record AtmosphereRadiationProfile
{
    /// <summary>Масса столба атмосферы p·1000/g, кг/м².</summary>
    public double ColumnMassKgM2 { get; init; }

    /// <summary>Индекс экранирования ионизирующей радиации 1 − exp(−m/5000), 0..1.</summary>
    public double ShieldingIndex01 { get; init; }

    /// <summary>Ослабление космических лучей 1 − exp(−m/9000), 0..1.</summary>
    public double CosmicRayAttenuation01 { get; init; }

    /// <summary>Поглощение ультрафиолета (озон, SO2, кислоты, хлор, облака), 0..1.</summary>
    public double UltravioletAbsorption01 { get; init; }

    /// <summary>Доля внешней ионизирующей радиации, доходящая до поверхности exp(−m/9000), 0..1.</summary>
    public double SurfaceRadiationTransmission01 { get; init; }
}

/// <summary>
/// Детерминированный вывод парникового эффекта и радиационного экранирования из состава колонки.
/// </summary>
/// <remarks>
/// <para>
/// Парниковый эффект (серая атмосфера): τ_IR = (p/101.325)^0.72·Σ xᵢ·gᵢ, где gᵢ — парниковый вес вида
/// (CO2 = 4, H2O = 150, CH4 = 8, SO2 = 20 …); ΔT = T_surface·(1 − (1 + τ_IR)^(−1/4)),
/// T_eff = T_surface − ΔT. Вклад водяного пара насыщается на эффективной доле
/// <see cref="WaterVaporGreenhouseCap"/> = 0.45 % (конденсация и облачная обратная связь ограничивают
/// рост колонки пара; иначе влажные миры давали бы нереалистично большой разогрев).
/// Калибровка: Земля ≈ 32 К, Венера ≈ 500 К, Марс ≈ 5 К, Титан ≈ 10 К. τ_IR ограничена сверху 200.
/// </para>
/// <para>
/// Радиация: масса столба m = p·1000/g; экранирование 1 − exp(−m/5000), ослабление космических лучей
/// 1 − exp(−m/9000), пропускание к поверхности exp(−m/9000); УФ-поглощение
/// 1 − exp(−((p/101.325)^0.72·Σ xᵢ·uᵢ + 0.35·OD_облаков)).
/// </para>
/// <para>Все вычисления детерминированы и не используют состояние и генераторы случайных чисел.</para>
/// </remarks>
public static class AtmosphereThermal
{
    /// <summary>Показатель степени давления в парниковой и ультрафиолетовой оптической толще.</summary>
    public const double PressureExponent = 0.72;

    /// <summary>Максимальная учитываемая инфракрасная оптическая толща.</summary>
    public const double MaxInfraredOpticalDepth = 200.0;

    /// <summary>Масштаб массы столба для экранирования ионизирующей радиации, кг/м².</summary>
    public const double RadiationShieldingScaleKgM2 = 5000.0;

    /// <summary>Масштаб массы столба для ослабления космических лучей, кг/м².</summary>
    public const double CosmicRayScaleKgM2 = 9000.0;

    /// <summary>Вклад оптической толщи облаков в поглощение ультрафиолета.</summary>
    public const double CloudUltravioletFactor = 0.35;

    /// <summary>Эффективная доля водяного пара, выше которой парниковый вклад H2O не растёт (насыщение).</summary>
    public const double WaterVaporGreenhouseCap = 0.0045;

    /// <summary>Строит оценку парникового эффекта из колонки.</summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <returns>Оценка парникового эффекта.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    public static AtmosphereGreenhouseProfile DeriveGreenhouse(AtmosphereColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        AtmosphereColumn c = column.Clamped();
        double temperature = c.SurfaceTemperatureK;
        if (c.IsAirless)
        {
            return new AtmosphereGreenhouseProfile
            {
                InfraredOpticalDepth = 0.0,
                GreenhouseDeltaTK = 0.0,
                GreenhouseIndex01 = 0.0,
                EffectiveRadiatingTemperatureK = temperature,
                SurfaceTemperatureK = temperature,
                GreenhouseClass = AtmosphereGreenhouseClass.Negligible,
            };
        }

        double weighted = 0.0;
        AtmosphereComposition comp = c.Composition;
        for (int i = 0; i < comp.Shares.Count; i++)
        {
            AtmosphereGasShare share = comp.Shares[i];
            AtmosphereSpeciesInfo info = AtmosphereSpeciesTable.Get(share.Species);
            double fraction = share.Species == AtmosphereSpecies.H2O
                ? Math.Min(share.MoleFraction, WaterVaporGreenhouseCap)
                : share.MoleFraction;
            weighted += fraction * info.GreenhouseWeight;
        }

        double pressureFactor = Math.Pow(Math.Max(0.0, c.PressureAtm), PressureExponent);
        double opticalDepth = Math.Clamp(pressureFactor * weighted, 0.0, MaxInfraredOpticalDepth);
        double index = 1.0 - Math.Pow(1.0 + opticalDepth, -0.25);
        double deltaT = Math.Max(0.0, temperature * index);
        double effective = Math.Max(3.0, temperature - deltaT);

        AtmosphereGreenhouseClass greenhouseClass = deltaT < 3.0
            ? AtmosphereGreenhouseClass.Negligible
            : (deltaT < 15.0
                ? AtmosphereGreenhouseClass.Weak
                : (deltaT < 50.0
                    ? AtmosphereGreenhouseClass.Moderate
                    : (deltaT < 150.0 ? AtmosphereGreenhouseClass.Strong : AtmosphereGreenhouseClass.Runaway)));

        return new AtmosphereGreenhouseProfile
        {
            InfraredOpticalDepth = opticalDepth,
            GreenhouseDeltaTK = deltaT,
            GreenhouseIndex01 = index,
            EffectiveRadiatingTemperatureK = effective,
            SurfaceTemperatureK = temperature,
            GreenhouseClass = greenhouseClass,
        };
    }

    /// <summary>Строит оценку радиационного экранирования; облачный профиль вычисляется автоматически.</summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <returns>Оценка радиационного экранирования.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    public static AtmosphereRadiationProfile DeriveRadiation(AtmosphereColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return DeriveRadiation(column, AtmosphereCloudModel.Derive(column));
    }

    /// <summary>Строит оценку радиационного экранирования из колонки и облачного профиля.</summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <param name="clouds">Облачный профиль.</param>
    /// <returns>Оценка радиационного экранирования.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static AtmosphereRadiationProfile DeriveRadiation(AtmosphereColumn column, AtmosphereCloudProfile clouds)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(clouds);
        AtmosphereColumn c = column.Clamped();
        if (c.IsAirless)
        {
            return new AtmosphereRadiationProfile
            {
                ColumnMassKgM2 = 0.0,
                ShieldingIndex01 = 0.0,
                CosmicRayAttenuation01 = 0.0,
                UltravioletAbsorption01 = 0.0,
                SurfaceRadiationTransmission01 = 1.0,
            };
        }

        double columnMass = c.SurfacePressureKPa * 1000.0 / c.SurfaceGravityMps2;
        double shielding = 1.0 - Math.Exp(-columnMass / RadiationShieldingScaleKgM2);
        double cosmicAttenuation = 1.0 - Math.Exp(-columnMass / CosmicRayScaleKgM2);
        double transmission = Math.Exp(-columnMass / CosmicRayScaleKgM2);

        double uvWeighted = 0.0;
        AtmosphereComposition comp = c.Composition;
        for (int i = 0; i < comp.Shares.Count; i++)
        {
            AtmosphereGasShare share = comp.Shares[i];
            AtmosphereSpeciesInfo info = AtmosphereSpeciesTable.Get(share.Species);
            uvWeighted += share.MoleFraction * info.UltravioletWeight;
        }

        double pressureFactor = Math.Pow(Math.Max(0.0, c.PressureAtm), PressureExponent);
        double uvOpticalDepth = (pressureFactor * uvWeighted) + (CloudUltravioletFactor * clouds.TotalOpticalDepth);
        double uvAbsorption = 1.0 - Math.Exp(-Math.Max(0.0, uvOpticalDepth));

        return new AtmosphereRadiationProfile
        {
            ColumnMassKgM2 = columnMass,
            ShieldingIndex01 = Math.Clamp(shielding, 0.0, 1.0),
            CosmicRayAttenuation01 = Math.Clamp(cosmicAttenuation, 0.0, 1.0),
            UltravioletAbsorption01 = Math.Clamp(uvAbsorption, 0.0, 1.0),
            SurfaceRadiationTransmission01 = Math.Clamp(transmission, 0.0, 1.0),
        };
    }
}
