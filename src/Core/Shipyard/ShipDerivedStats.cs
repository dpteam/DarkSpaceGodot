using System;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Shipyard;

/// <summary>
/// Производные ТТХ сборки корабля, рассчитанные детерминированно из каталога модулей.
/// </summary>
/// <remarks>
/// <para>
/// Единицы совместимы с <see cref="ShipPhysicsProfile"/>: длина — AU, время — игровые секунды,
/// масса — условные единицы, тяга — масса·AU/с², скорость истечения — AU/с. Топливо и Δv считаются
/// по уравнению Циолковского через <see cref="Astro.RocketDeltaV"/>.
/// </para>
/// <para>
/// Боевые величины (щиты/энергия/тепло/захват) — из базового профиля корпуса
/// <see cref="DarkSpace.Core.Combat.ShipCombatCatalog"/> с добавками модулей; полный профиль
/// собирается методом <see cref="ShipyardSystem.ToCombatProfile"/>.
/// </para>
/// </remarks>
public sealed record ShipDerivedStats
{
    /// <summary>Сухая масса (корпус + кабина + двигатель + крылья + навеска).</summary>
    public required double DryMass { get; init; }

    /// <summary>Масса топлива при полном баке.</summary>
    public required double FuelMass { get; init; }

    /// <summary>Снаряжённая масса без груза: <see cref="DryMass"/> + <see cref="FuelMass"/>.</summary>
    public required double LoadedMass { get; init; }

    /// <summary>Вместимость трюма, единицы груза.</summary>
    public required int CargoCapacity { get; init; }

    /// <summary>Максимальная тяга, масса·AU/с².</summary>
    public required double Thrust { get; init; }

    /// <summary>Эффективная скорость истечения v_e, AU/с.</summary>
    public required double ExhaustVelocity { get; init; }

    /// <summary>Суммарный запас Δv при полном баке без груза, AU/с.</summary>
    public required double DeltaV { get; init; }

    /// <summary>Секундный расход массы mdot = F/v_e при полной тяге.</summary>
    public required double MassFlowRate { get; init; }

    /// <summary>Время непрерывной работы на полной тяге при полном баке, игровые секунды.</summary>
    public required double BurnTimeSeconds { get; init; }

    /// <summary>Стартовое ускорение a₀ = F/(m_сух + m_топл), AU/с².</summary>
    public required double InitialAcceleration { get; init; }

    /// <summary>Ускорение разгона в элитовской модели; равно <see cref="InitialAcceleration"/>.</summary>
    public required double SpeedAcceleration { get; init; }

    /// <summary>Предельная скорость в элитовской модели, AU/с.</summary>
    public required double MaxSpeed { get; init; }

    /// <summary>Максимальное угловое ускорение, рад/с².</summary>
    public required double AngularAcceleration { get; init; }

    /// <summary>Максимальная угловая скорость, рад/с.</summary>
    public required double MaxAngularRate { get; init; }

    /// <summary>Угловое демпфирование/стабилизация, 1/с.</summary>
    public required double AngularDamping { get; init; }

    /// <summary>Отзывчивость разворота, 1/с.</summary>
    public required double TurnResponsiveness { get; init; }

    /// <summary>Полномочие тангажа (0..1).</summary>
    public required double PitchAuthority { get; init; }

    /// <summary>Полномочие рыскания (0..1).</summary>
    public required double YawAuthority { get; init; }

    /// <summary>Полномочие крена (0..1).</summary>
    public required double RollAuthority { get; init; }

    /// <summary>Доля латеральной тяги от основной (0..1).</summary>
    public required double LateralThrustFactor { get; init; }

    /// <summary>Доля обратной тяги от основной (0..1).</summary>
    public required double ReverseThrustFactor { get; init; }

    /// <summary>Число слотов навесного оборудования у корпуса.</summary>
    public required int UtilitySlots { get; init; }

    /// <summary>Число занятых слотов навесного оборудования.</summary>
    public required int UsedUtilitySlots { get; init; }

    /// <summary>Суммарное смещение компоновки (нос — плюс, корма — минус).</summary>
    public required int LayoutBalance { get; init; }

    /// <summary>Итоговая стоимость сборки, кредиты.</summary>
    public required double TotalCost { get; init; }

    /// <summary>Стоимость ремонта текущего состояния корпуса, кредиты.</summary>
    public required double RepairCost { get; init; }

    /// <summary>Прочность корпуса, для которой посчитан <see cref="RepairCost"/>.</summary>
    public required double HullConditionPercent { get; init; }

    /// <summary>Максимальная прочность корпуса (боевой профиль).</summary>
    public required double MaxHull { get; init; }

    /// <summary>Снижение урона бронёй (0..0.9).</summary>
    public required double ArmorMitigation { get; init; }

    /// <summary>Число секторов щита (3 или 4).</summary>
    public required int ShieldArcCount { get; init; }

    /// <summary>Ёмкость щита одного сектора.</summary>
    public required double ShieldCapacityPerArc { get; init; }

    /// <summary>Регенерация одного повреждённого сектора, единиц/с.</summary>
    public required double ShieldRegenPerSecond { get; init; }

    /// <summary>Ёмкость капаситора WEP.</summary>
    public required double WepCapacity { get; init; }

    /// <summary>Базовое восстановление WEP при 1 пипсе, единиц/с.</summary>
    public required double WepRechargePerSecond { get; init; }

    /// <summary>Ёмкость капаситора SYS.</summary>
    public required double SysCapacity { get; init; }

    /// <summary>Базовое восстановление SYS при 1 пипсе, единиц/с.</summary>
    public required double SysRechargePerSecond { get; init; }

    /// <summary>Ёмкость капаситора ENG.</summary>
    public required double EngCapacity { get; init; }

    /// <summary>Базовое восстановление ENG при 1 пипсе, единиц/с.</summary>
    public required double EngRechargePerSecond { get; init; }

    /// <summary>Максимальный уровень тепла.</summary>
    public required double MaxHeat { get; init; }

    /// <summary>Порог перегрева.</summary>
    public required double OverheatThreshold { get; init; }

    /// <summary>Базовое охлаждение, единиц/с.</summary>
    public required double CoolingPerSecond { get; init; }

    /// <summary>Нагрев двигателя при множителе (0.5 + нагрузка), единиц/с.</summary>
    public required double EngineHeatPerSecond { get; init; }

    /// <summary>Расход ENG при полной нагрузке двигателя, единиц/с.</summary>
    public required double EngineDrainPerSecond { get; init; }

    /// <summary>Базовое уклонение (0..0.8).</summary>
    public required double BaseEvasion { get; init; }

    /// <summary>Скорость набора захвата цели, доля/с.</summary>
    public required double LockRatePerSecond { get; init; }

    /// <summary>Максимальная дальность захвата цели.</summary>
    public required double LockMaxRange { get; init; }

    /// <summary>Максимальный запас зарядов ECM.</summary>
    public required int EcmChargesMax { get; init; }

    /// <summary>Установлен ли буксирный захват.</summary>
    public required bool HasTug { get; init; }

    /// <summary>Установлена ли буровая навеска.</summary>
    public required bool HasDrill { get; init; }

    /// <summary>Масса корабля с топливом и грузом (отрицательный/нечисловой груз считается нулём).</summary>
    /// <param name="cargoMass">Масса груза в условных единицах массы.</param>
    public double MassWithCargo(double cargoMass) => LoadedMass + NormalizeCargo(cargoMass);

    /// <summary>Запас Δv с грузом при полном баке: v_e·ln((m_сух + m_гр + m_топл)/(m_сух + m_гр)).</summary>
    /// <param name="cargoMass">Масса груза в условных единицах массы.</param>
    public double DeltaVWithCargo(double cargoMass)
    {
        double dryWithCargo = DryMass + NormalizeCargo(cargoMass);
        return Astro.RocketDeltaV(ExhaustVelocity, dryWithCargo + FuelMass, dryWithCargo);
    }

    /// <summary>Стартовое ускорение с грузом: F/(m_сух + m_гр + m_топл).</summary>
    /// <param name="cargoMass">Масса груза в условных единицах массы.</param>
    public double InitialAccelerationWithCargo(double cargoMass)
    {
        double mass = LoadedMass + NormalizeCargo(cargoMass);
        return mass <= 0.0 ? 0.0 : Thrust / mass;
    }

    /// <summary>Стоимость ремонта до указанной прочности корпуса.</summary>
    /// <param name="conditionPercent">Целевая/текущая прочность 0..100.</param>
    /// <returns>Стоимость ремонта, округлённая вверх до целой кредитной единицы.</returns>
    public double RepairCostForCondition(double conditionPercent)
    {
        double condition = double.IsFinite(conditionPercent) ? Math.Clamp(conditionPercent, 0.0, 100.0) : 0.0;
        double missing = 1.0 - (condition / 100.0);
        if (missing <= 0.0 || TotalCost <= 0.0)
        {
            return 0.0;
        }

        return Math.Ceiling((TotalCost * missing * ShipyardRules.RepairCostFraction) - ShipyardRules.BudgetEpsilon);
    }

    /// <summary>Создаёт физический профиль <see cref="ShipPhysicsProfile"/> для интеграции/маппинга.</summary>
    public ShipPhysicsProfile ToPhysicsProfile() => new(
        DryMass: DryMass,
        FuelMass: FuelMass,
        Thrust: Thrust,
        ExhaustVelocity: ExhaustVelocity,
        AngularAcceleration: AngularAcceleration,
        MaxAngularRate: MaxAngularRate,
        AngularDamping: AngularDamping,
        LateralThrustFactor: LateralThrustFactor,
        ReverseThrustFactor: ReverseThrustFactor,
        MaxSpeed: MaxSpeed,
        SpeedAcceleration: SpeedAcceleration,
        TurnResponsiveness: TurnResponsiveness,
        PitchAuthority: PitchAuthority,
        YawAuthority: YawAuthority,
        RollAuthority: RollAuthority);

    private static double NormalizeCargo(double cargoMass)
        => double.IsFinite(cargoMass) && cargoMass > 0.0 ? cargoMass : 0.0;
}
