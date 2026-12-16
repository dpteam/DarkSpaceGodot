using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>
/// Неизменяемый профиль корабля для атмосферного входа и опасностей поверхности.
/// </summary>
/// <remarks>
/// <para>
/// Содержит массу, аэродинамические и тепловые характеристики, пороги абляции/урона и допуски
/// к радиации, токсичности и давлению. Все пороги и скорости урона — данные, а не магические числа;
/// значения по умолчанию (<see cref="Default"/>) подобраны так, чтобы штатный вход на землеподобную
/// планету проходил с умеренной абляцией, а нагрев вулканического мира без охлаждения уничтожал корабль.
/// </para>
/// <para>Единицы: СИ (кг, м², м/с², К, Вт, Вт/м², Зв/ч, кПа). Чистые данные без состояния.</para>
/// </remarks>
public sealed record ShipAtmosphereProfile
{
    /// <summary>Масса корабля для расчёта сопротивления, кг.</summary>
    public double HullMassKg { get; init; } = 25_000.0;

    /// <summary>Характерная площадь для аэродинамического сопротивления, м².</summary>
    public double DragAreaM2 { get; init; } = 10.0;

    /// <summary>Коэффициент лобового сопротивления.</summary>
    public double DragCoefficient { get; init; } = 0.8;

    /// <summary>Площадь теплообмена обшивки, м².</summary>
    public double HullAreaM2 { get; init; } = 120.0;

    /// <summary>Коэффициент поглощения лучистого/конвективного тепла обшивкой (0..1).</summary>
    public double Absorptivity { get; init; } = 0.7;

    /// <summary>Теплоёмкость корпуса, Дж/К.</summary>
    public double ThermalCapacityJPerK { get; init; } = 1_000_000.0;

    /// <summary>Максимальная допустимая температура обшивки, К.</summary>
    public double MaxHullTemperatureK { get; init; } = 900.0;

    /// <summary>Минимальная допустимая рабочая температура обшивки, К.</summary>
    public double MinHullTemperatureK { get; init; } = 150.0;

    /// <summary>Начальная температура обшивки, К.</summary>
    public double InitialHullTemperatureK { get; init; } = 293.15;

    /// <summary>Мощность активного охлаждения, Вт.</summary>
    public double ActiveCoolingPowerW { get; init; } = 5_000_000.0;

    /// <summary>Мощность активного обогрева, Вт.</summary>
    public double ActiveHeatingPowerW { get; init; } = 1_000_000.0;

    /// <summary>Множитель теплообмена при включённой теплоизоляции (0..1].</summary>
    public double ThermalInsulationFactor { get; init; } = 0.3;

    /// <summary>Порог начала абляции теплозащитного покрытия, Вт/м².</summary>
    public double AblationThresholdWPerM2 { get; init; } = 60_000.0;

    /// <summary>Порог повреждения корпуса тепловым потоком входа, Вт/м².</summary>
    public double MaxHeatFluxWPerM2 { get; init; } = 300_000.0;

    /// <summary>Энергия, поглощаемая при испарении единицы аблятора, Дж/кг.</summary>
    public double AblationEnergyJPerKg { get; init; } = 25_000_000.0;

    /// <summary>Начальная масса аблятора, кг.</summary>
    public double AblatorMassKg { get; init; } = 80.0;

    /// <summary>Доля теплового потока входа, доходящая до корпуса (0..1).</summary>
    public double EntryHeatCoupling { get; init; } = 0.25;

    /// <summary>Скорость урона корпуса при превышении порогового теплового потока входа, 1/с.</summary>
    public double HullDamageRatePerSec { get; init; } = 0.06;

    /// <summary>Скорость урона корпуса при перегреве, 1/с.</summary>
    public double HullOverheatDamageRatePerSec { get; init; } = 0.06;

    /// <summary>Скорость урона корпуса при переохлаждении, 1/с.</summary>
    public double HullColdDamageRatePerSec { get; init; } = 0.03;

    /// <summary>Множитель теплового потока входа при усиленном щите (0..1].</summary>
    public double ReinforcedHeatShieldFactor { get; init; } = 0.55;

    /// <summary>Допустимая мощность дозы радиации, Зв/ч.</summary>
    public double RadiationToleranceSvPerHour { get; init; } = 1.0;

    /// <summary>Множитель дозы при включённой радиационной защите (0..1].</summary>
    public double RadiationShieldFactor { get; init; } = 0.02;

    /// <summary>Скорость радиационного урона при превышении допуска, 1/с.</summary>
    public double RadiationDamageRatePerSec { get; init; } = 0.03;

    /// <summary>Допустимый индекс токсичности.</summary>
    public double ToxicityTolerance { get; init; } = 0.3;

    /// <summary>Множитель токсичности при включённом фильтре (0..1].</summary>
    public double ToxicFilterFactor { get; init; } = 0.03;

    /// <summary>Скорость токсического урона при превышении допуска, 1/с.</summary>
    public double ToxicityDamageRatePerSec { get; init; } = 0.04;

    /// <summary>Максимальное допустимое внешнее давление, кПа.</summary>
    public double MaxPressureKPa { get; init; } = 1200.0;

    /// <summary>Скорость урона при превышении допустимого давления, 1/с.</summary>
    public double CrushDamageRatePerSec { get; init; } = 0.05;

    /// <summary>Эффективная плотность корабля для нейтральной плавучести в газовой атмосфере, кг/м³.</summary>
    public double BuoyantDensityKgM3 { get; init; } = 1.5;

    /// <summary>Эталонная скорость входа для оценки риска нагрева, км/с.</summary>
    public double ReferenceEntrySpeedKmPerSec { get; init; } = 3.0;

    /// <summary>Профиль корабля по умолчанию.</summary>
    public static ShipAtmosphereProfile Default { get; } = new();

    /// <summary>
    /// Возвращает копию профиля с клампированными в допустимые диапазоны числовыми полями.
    /// </summary>
    public ShipAtmosphereProfile Clamped()
    {
        double maxTemp = Math.Clamp(Safe(MaxHullTemperatureK, 900.0), 200.0, 10_000.0);
        double minTemp = Math.Clamp(Safe(MinHullTemperatureK, 150.0), 2.0, maxTemp - 1.0);
        double initialTemp = Math.Clamp(Safe(InitialHullTemperatureK, 293.15), 2.0, 10_000.0);
        double maxFlux = Math.Clamp(Safe(MaxHeatFluxWPerM2, 300_000.0), 1.0, 1.0e12);
        double ablationThreshold = Math.Clamp(Safe(AblationThresholdWPerM2, 60_000.0), 0.0, maxFlux);
        return this with
        {
            HullMassKg = Math.Clamp(Safe(HullMassKg, 25_000.0), 1.0, 1.0e12),
            DragAreaM2 = Math.Clamp(Safe(DragAreaM2, 10.0), 1.0e-6, 1.0e8),
            DragCoefficient = Math.Clamp(Safe(DragCoefficient, 0.8), 0.0, 10.0),
            HullAreaM2 = Math.Clamp(Safe(HullAreaM2, 120.0), 1.0e-6, 1.0e8),
            Absorptivity = Math.Clamp(Safe(Absorptivity, 0.7), 0.0, 1.0),
            ThermalCapacityJPerK = Math.Clamp(Safe(ThermalCapacityJPerK, 1_000_000.0), 1.0, 1.0e15),
            MaxHullTemperatureK = maxTemp,
            MinHullTemperatureK = minTemp,
            InitialHullTemperatureK = initialTemp,
            ActiveCoolingPowerW = Math.Clamp(Safe(ActiveCoolingPowerW, 5_000_000.0), 0.0, 1.0e12),
            ActiveHeatingPowerW = Math.Clamp(Safe(ActiveHeatingPowerW, 1_000_000.0), 0.0, 1.0e12),
            ThermalInsulationFactor = Math.Clamp(Safe(ThermalInsulationFactor, 0.3), 0.0, 1.0),
            AblationThresholdWPerM2 = ablationThreshold,
            MaxHeatFluxWPerM2 = maxFlux,
            AblationEnergyJPerKg = Math.Clamp(Safe(AblationEnergyJPerKg, 25_000_000.0), 1.0, 1.0e12),
            AblatorMassKg = Math.Clamp(Safe(AblatorMassKg, 80.0), 0.0, 1.0e9),
            EntryHeatCoupling = Math.Clamp(Safe(EntryHeatCoupling, 0.25), 0.0, 1.0),
            HullDamageRatePerSec = Math.Clamp(Safe(HullDamageRatePerSec, 0.06), 0.0, 100.0),
            HullOverheatDamageRatePerSec = Math.Clamp(Safe(HullOverheatDamageRatePerSec, 0.06), 0.0, 100.0),
            HullColdDamageRatePerSec = Math.Clamp(Safe(HullColdDamageRatePerSec, 0.03), 0.0, 100.0),
            ReinforcedHeatShieldFactor = Math.Clamp(Safe(ReinforcedHeatShieldFactor, 0.55), 0.0, 1.0),
            RadiationToleranceSvPerHour = Math.Clamp(Safe(RadiationToleranceSvPerHour, 1.0), 1.0e-9, 1.0e6),
            RadiationShieldFactor = Math.Clamp(Safe(RadiationShieldFactor, 0.02), 0.0, 1.0),
            RadiationDamageRatePerSec = Math.Clamp(Safe(RadiationDamageRatePerSec, 0.03), 0.0, 100.0),
            ToxicityTolerance = Math.Clamp(Safe(ToxicityTolerance, 0.3), 1.0e-9, 100.0),
            ToxicFilterFactor = Math.Clamp(Safe(ToxicFilterFactor, 0.03), 0.0, 1.0),
            ToxicityDamageRatePerSec = Math.Clamp(Safe(ToxicityDamageRatePerSec, 0.04), 0.0, 100.0),
            MaxPressureKPa = Math.Clamp(Safe(MaxPressureKPa, 1200.0), 0.01, 1.0e9),
            CrushDamageRatePerSec = Math.Clamp(Safe(CrushDamageRatePerSec, 0.05), 0.0, 100.0),
            BuoyantDensityKgM3 = Math.Clamp(Safe(BuoyantDensityKgM3, 1.5), 1.0e-9, 1.0e6),
            ReferenceEntrySpeedKmPerSec = Math.Clamp(Safe(ReferenceEntrySpeedKmPerSec, 3.0), 0.0, 1000.0),
        };
    }

    private static double Safe(double value, double fallback) => double.IsFinite(value) ? value : fallback;
}
