using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Rover;

/// <summary>
/// Настраиваемые параметры кинематической модели ровера Phase 0.
/// </summary>
/// <remarks>
/// Все формулы детерминированы: используются только арифметика и элементарные функции
/// (<see cref="Math.Sqrt"/>, <see cref="Math.Sin"/>, <see cref="Math.Atan"/> и т.п.) без
/// генераторов случайных чисел и системного времени. Единицы: км для локальных координат сайта,
/// км/ч для скорости в наблюдаемых полях, м/с² для ускорений, «ед.» для заряда батареи.
/// </remarks>
public sealed record RoverConfig
{
    /// <summary>Экземпляр параметров по умолчанию.</summary>
    public static RoverConfig Default { get; } = new();

    /// <summary>Рекомендуемый шаг фиксированного тика, секунды (60 Гц).</summary>
    public const double RecommendedTickSeconds = 1.0 / 60.0;

    /// <summary>Размер ячейки сетки узлов для детерминированного бура, км (50 м).</summary>
    public const double DefaultNodeCellSizeKm = 0.05;

    /// <summary>Шаг конечных разностей для уклона рельефа, км (10 м).</summary>
    public const double DefaultGradientStepKm = 0.01;

    /// <summary>Радиус плоского диска посадочной площадки, км (30 м).</summary>
    public const double PadFlatRadiusKm = 0.03;

    /// <summary>Радиус плавного перехода от площадки к рельефу, км (80 м).</summary>
    public const double PadBlendRadiusKm = 0.08;

    /// <summary>Допустимый шаг времени по умолчанию, секунды.</summary>
    public double DefaultTickSeconds { get; init; } = RecommendedTickSeconds;

    /// <summary>Максимально допустимый шаг интегрирования, секунды.</summary>
    public double MaxStepSeconds { get; init; } = 0.25;

    /// <summary>Базовая вместимость грузового отсека, слотов (совместима с Phase 0 инвентаря).</summary>
    public int BaseCargoSlots { get; init; } = InventorySystem.DefaultRoverSlots;

    /// <summary>Базовый лимит веса грузового отсека, кг (совместим с Phase 0 инвентаря).</summary>
    public double BaseCargoMaxWeightKg { get; init; } = InventorySystem.DefaultRoverWeightKg;

    /// <summary>Прибавка слотов от багажника.</summary>
    public int CargoRackExtraSlots { get; init; } = 8;

    /// <summary>Прибавка лимита веса от багажника, кг.</summary>
    public double CargoRackExtraWeightKg { get; init; } = 40.0;

    /// <summary>Базовая ёмкость батареи, ед.</summary>
    public double BaseBatteryCapacity { get; init; } = 100.0;

    /// <summary>Множитель ёмкости батареи при установленном апгрейде батареи.</summary>
    public double BatteryUpgradeMultiplier { get; init; } = 1.5;

    /// <summary>Стандартная гравитация, м/с².</summary>
    public double StandardGravityMps2 { get; init; } = 9.80665;

    /// <summary>Максимальное ускорение от двигателя (до ограничения сцеплением), м/с².</summary>
    public double EngineAccelerationMps2 { get; init; } = 4.5;

    /// <summary>Базовый коэффициент сцепления шин с поверхностью.</summary>
    public double BaseGrip { get; init; } = 0.55;

    /// <summary>Множитель тормозного усилия относительно предела сцепления.</summary>
    public double BrakeFactor { get; init; } = 1.4;

    /// <summary>Коэффициент сопротивления качению (доля от g).</summary>
    public double RollingResistanceFactor { get; init; } = 0.03;

    /// <summary>Максимальная скорость вперёд, км/ч.</summary>
    public double MaxForwardSpeedKmH { get; init; } = 36.0;

    /// <summary>Максимальная скорость назад, км/ч.</summary>
    public double MaxReverseSpeedKmH { get; init; } = 12.0;

    /// <summary>Максимальная скорость поворота на малой скорости, °/с.</summary>
    public double MaxSteerRateDegPerSecond { get; init; } = 75.0;

    /// <summary>Доля падения скорости поворота на максимальной скорости (0..1).</summary>
    public double SteerSpeedFalloff { get; init; } = 0.45;

    /// <summary>Множитель эффективности руля на покрытии с шинами повышенной проходимости.</summary>
    public double TireSteerFactor { get; init; } = 1.15;

    /// <summary>Снижение предельной скорости на склоне: доля за градус уклона.</summary>
    public double SlopeSpeedPenaltyPerDeg { get; init; } = 0.025;

    /// <summary>Минимальная доля предельной скорости на очень крутом склоне.</summary>
    public double MinSlopeSpeedFactor { get; init; } = 0.35;

    /// <summary>Прибавка сцепления от шин повышенной проходимости (множитель).</summary>
    public double TireGripMultiplier { get; init; } = 1.25;

    /// <summary>Множитель износа корпуса на пересечённой местности при установленных шинах.</summary>
    public double TireRoughnessFactor { get; init; } = 0.8;

    /// <summary>Множитель штрафа скорости на склоне при установленных шинах (меньше 1 — лучше).</summary>
    public double TireSlopePenaltyFactor { get; init; } = 0.75;

    /// <summary>Прибавка к порогу опрокидывания от шин повышенной проходимости, градусы.</summary>
    public double TireRolloverBonusDeg { get; init; } = 6.0;

    /// <summary>Базовый порог опрокидывания по уклону, градусы.</summary>
    public double RolloverSlopeDeg { get; init; } = 34.0;

    /// <summary>Минимальная скорость, при которой крутой склон приводит к опрокидыванию, км/ч.</summary>
    public double RolloverMinSpeedKmH { get; init; } = 4.0;

    /// <summary>Урон корпусу при опрокидывании, проценты.</summary>
    public double RolloverHullDamagePercent { get; init; } = 15.0;

    /// <summary>Износ корпуса на километр пробега по эталонной поверхности, проценты.</summary>
    public double HullWearPercentPerKm { get; init; } = 0.05;

    /// <summary>Базовый расход электроники в простое, ед./с.</summary>
    public double IdleBatteryPerSecond { get; init; } = 0.02;

    /// <summary>Расход батареи на тягу при полном газе, ед./с.</summary>
    public double DriveBatteryPerSecond { get; init; } = 1.2;

    /// <summary>Расход батареи на движение (квадратично от доли скорости), ед./с.</summary>
    public double SpeedBatteryPerSecond { get; init; } = 0.8;

    /// <summary>Максимальная мощность рекуперации на спуске (при 1g и полном синусе уклона), ед./с.</summary>
    public double RegenPerSecond { get; init; } = 6.0;

    /// <summary>Радиус света базовых фар, м.</summary>
    public double BaseHeadlightRangeMeters { get; init; } = 30.0;

    /// <summary>Радиус света улучшенных фар, м.</summary>
    public double UpgradeHeadlightRangeMeters { get; init; } = 65.0;

    /// <summary>Расход базовых фар, ед./с.</summary>
    public double BaseHeadlightPowerPerSecond { get; init; } = 0.5;

    /// <summary>Расход улучшенных фар, ед./с.</summary>
    public double UpgradeHeadlightPowerPerSecond { get; init; } = 0.3;

    /// <summary>Штраф к ускорению при полном грузе (доля 0..1).</summary>
    public double CargoAccelerationPenalty { get; init; } = 0.25;

    /// <summary>Длительность одного цикла добычи буром, секунды.</summary>
    public double DrillCycleSeconds { get; init; } = 1.0;

    /// <summary>Расход батареи буром, ед./с.</summary>
    public double DrillBatteryPerSecond { get; init; } = 1.5;

    /// <summary>Расход буфера энергии инструмента (бура), ед./с.</summary>
    public double DrillToolEnergyPerSecond { get; init; } = 4.0;

    /// <summary>Износ буровой навески за завершённый цикл, проценты.</summary>
    public double DrillWearPerCycle { get; init; } = 1.0;

    /// <summary>Максимальная скорость ровера при работе буром, км/ч.</summary>
    public double DrillMaxSpeedKmH { get; init; } = 0.5;

    /// <summary>Ёмкость буфера энергии буровой навески, ед.</summary>
    public double DrillToolMaxEnergy { get; init; } = 100.0;

    /// <summary>Тир буровой навески для детерминированного броска ресурса.</summary>
    public ToolTier DrillTier { get; init; } = ToolTier.MkII;

    /// <summary>Восстановление прочности корпуса и бура одним ремкомплектом, проценты.</summary>
    public double RepairPercentPerKit { get; init; } = 25.0;

    /// <summary>Радиус участка вокруг корабля/сайта, км.</summary>
    public double SiteRadiusKm { get; init; } = 2.0;

    /// <summary>Радиус зоны возврата к кораблю, км (50 м).</summary>
    public double ShipReturnRadiusKm { get; init; } = 0.05;

    /// <summary>Порог скорости «стоит на месте» для застревания, км/ч.</summary>
    public double StuckSpeedThresholdKmH { get; init; } = 0.2;

    /// <summary>Время непрерывного буксования до состояния «застрял», секунды.</summary>
    public double StuckSeconds { get; init; } = 2.0;

    /// <summary>Размер ячейки сетки узлов для бура, км.</summary>
    public double NodeCellSizeKm { get; init; } = DefaultNodeCellSizeKm;

    /// <summary>Шаг конечных разностей для уклона рельефа, км.</summary>
    public double GradientStepKm { get; init; } = DefaultGradientStepKm;

    /// <summary>
    /// Проверяет корректность параметров конфигурации.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Если критичный параметр не положителен или не конечен.</exception>
    public void Validate()
    {
        RequirePositive(DefaultTickSeconds, nameof(DefaultTickSeconds));
        RequirePositive(MaxStepSeconds, nameof(MaxStepSeconds));
        RequirePositive(BaseCargoMaxWeightKg, nameof(BaseCargoMaxWeightKg));
        RequirePositive(BaseBatteryCapacity, nameof(BaseBatteryCapacity));
        RequirePositive(StandardGravityMps2, nameof(StandardGravityMps2));
        RequirePositive(EngineAccelerationMps2, nameof(EngineAccelerationMps2));
        RequirePositive(BaseGrip, nameof(BaseGrip));
        RequirePositive(MaxForwardSpeedKmH, nameof(MaxForwardSpeedKmH));
        RequirePositive(MaxReverseSpeedKmH, nameof(MaxReverseSpeedKmH));
        RequirePositive(DrillCycleSeconds, nameof(DrillCycleSeconds));
        RequirePositive(SiteRadiusKm, nameof(SiteRadiusKm));
        RequirePositive(ShipReturnRadiusKm, nameof(ShipReturnRadiusKm));
        RequirePositive(NodeCellSizeKm, nameof(NodeCellSizeKm));
        RequirePositive(GradientStepKm, nameof(GradientStepKm));
        if (BaseCargoSlots <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(BaseCargoSlots), BaseCargoSlots, "Нужно хотя бы один слот.");
        }

        if (CargoRackExtraSlots < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(CargoRackExtraSlots), CargoRackExtraSlots, "Прибавка слотов не может быть отрицательной.");
        }

        if (RolloverMinSpeedKmH < 0 || RolloverHullDamagePercent < 0 || DrillWearPerCycle < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(RolloverMinSpeedKmH), "Параметры износа и опрокидывания не могут быть отрицательными.");
        }
    }

    /// <summary>Вычисляет ёмкость батареи с учётом апгрейда.</summary>
    /// <param name="upgrades">Установленные апгрейды.</param>
    public double GetBatteryCapacity(RoverUpgrade upgrades)
    {
        bool battery = (upgrades & RoverUpgrade.Battery) == RoverUpgrade.Battery;
        return BaseBatteryCapacity * (battery ? BatteryUpgradeMultiplier : 1.0);
    }

    /// <summary>Вычисляет число слотов грузового отсека с учётом багажника.</summary>
    /// <param name="upgrades">Установленные апгрейды.</param>
    public int GetCargoSlots(RoverUpgrade upgrades)
    {
        bool rack = (upgrades & RoverUpgrade.CargoRack) == RoverUpgrade.CargoRack;
        return BaseCargoSlots + (rack ? CargoRackExtraSlots : 0);
    }

    /// <summary>Вычисляет лимит веса грузового отсека с учётом багажника.</summary>
    /// <param name="upgrades">Установленные апгрейды.</param>
    public double GetCargoMaxWeightKg(RoverUpgrade upgrades)
    {
        bool rack = (upgrades & RoverUpgrade.CargoRack) == RoverUpgrade.CargoRack;
        return BaseCargoMaxWeightKg + (rack ? CargoRackExtraWeightKg : 0.0);
    }

    private static void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Параметр должен быть конечным и положительным.");
        }
    }
}

/// <summary>Детерминированная таблица свойств поверхности по типу планеты.</summary>
public static class RoverSurfaces
{
    /// <summary>Коэффициент сцепления поверхности (1 — твёрдый камень, меньше — хуже).</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static double Friction(PlanetType planetType) => planetType switch
    {
        PlanetType.Rocky => 1.0,
        PlanetType.Desert => 0.8,
        PlanetType.Oceanic => 0.9,
        PlanetType.Jungle => 0.8,
        PlanetType.Ice => 0.5,
        PlanetType.Volcanic => 0.9,
        PlanetType.Toxic => 0.8,
        PlanetType.Radioactive => 0.95,
        PlanetType.Exotic => 0.9,
        PlanetType.GasGiant => 0.0,
        _ => 0.85,
    };

    /// <summary>Коэффициент шероховатости/износа поверхности (1 — эталон).</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static double Roughness(PlanetType planetType) => planetType switch
    {
        PlanetType.Rocky => 1.0,
        PlanetType.Desert => 1.15,
        PlanetType.Oceanic => 1.0,
        PlanetType.Jungle => 1.2,
        PlanetType.Ice => 1.1,
        PlanetType.Volcanic => 1.1,
        PlanetType.Toxic => 1.05,
        PlanetType.Radioactive => 1.0,
        PlanetType.Exotic => 1.0,
        PlanetType.GasGiant => 1.0,
        _ => 1.0,
    };
}
