using System;

namespace DarkSpace.Core.Shipyard;

/// <summary>
/// Именованные константы и эталонные значения редактора кораблей Phase 0.
/// </summary>
/// <remarks>
/// Эталонные значения совпадают с <see cref="DarkSpace.Core.Systems.Physics.ShipPhysicsProfile.Default"/>:
/// сухая масса 50, топливо 50, тяга 0.45, v_e 0.54, MaxSpeed 0.02, ускорение разгона F/m₀ = 0.0045,
/// угловое ускорение 5, максимальная угловая скорость 1.8, демпфирование 3, отзывчивость разворота 14,
/// полномочия осей 1.0 / 0.35 / 0.9. Дефолтная сборка даёт эти характеристики без изменения физики
/// и golden-сценария: модуль автономен и в симуляцию не подключён.
/// </remarks>
public static class ShipyardRules
{
    /// <summary>Эталонная сухая масса, относительно которой считается штраф манёвренности.</summary>
    public const double ReferenceDryMass = 50.0;

    /// <summary>Эталонная масса топлива (полный бак дефолтной сборки).</summary>
    public const double ReferenceFuelMass = 50.0;

    /// <summary>Эталонная максимальная угловая скорость, рад/с.</summary>
    public const double ReferenceMaxAngularRate = 1.8;

    /// <summary>Эталонное максимальное угловое ускорение, рад/с².</summary>
    public const double ReferenceAngularAcceleration = 5.0;

    /// <summary>Эталонное угловое демпфирование, 1/с.</summary>
    public const double ReferenceAngularDamping = 3.0;

    /// <summary>Эталонная отзывчивость разворота, 1/с.</summary>
    public const double ReferenceTurnResponsiveness = 14.0;

    /// <summary>Эталонное ускорение разгона F/m₀, AU/с².</summary>
    public const double ReferenceSpeedAcceleration = 0.0045;

    /// <summary>Эталонное полномочие тангажа (0..1).</summary>
    public const double ReferencePitchAuthority = 1.0;

    /// <summary>Эталонное полномочие рыскания (0..1).</summary>
    public const double ReferenceYawAuthority = 0.35;

    /// <summary>Эталонное полномочие крена (0..1).</summary>
    public const double ReferenceRollAuthority = 0.9;

    /// <summary>Доля латеральной тяги от основной (0..1).</summary>
    public const double LateralThrustFactor = 1.0;

    /// <summary>Доля обратной тяги от основной (0..1).</summary>
    public const double ReverseThrustFactor = 1.0;

    /// <summary>Показатель степени штрафа манёвренности от сухой массы: (50 / m_сух)^0.5.</summary>
    public const double MassManeuverExponent = 0.5;

    /// <summary>Доля бюджета сухой массы, после которой выдаётся предупреждение о перевесе.</summary>
    public const double OverweightWarningFraction = 0.85;

    /// <summary>Минимальная рекомендуемая доля эталонного стартового ускорения.</summary>
    public const double MinRecommendedAccelerationFraction = 0.75;

    /// <summary>Минимальная рекомендуемая доля эталонной максимальной угловой скорости.</summary>
    public const double MinRecommendedManeuverFraction = 0.75;

    /// <summary>Порог перекоса компоновки (сумма смещений навесных модулей).</summary>
    public const int BalanceWarningThreshold = 3;

    /// <summary>Доля стоимости сборки, приходящаяся на полный ремонт с нуля.</summary>
    public const double RepairCostFraction = 0.35;

    /// <summary>Максимальная длина названия сборки.</summary>
    public const int MaxNameLength = 32;

    /// <summary>Максимальное число навесных модулей в сборке (защита от переполнения).</summary>
    public const int MaxUtilityModules = 16;

    /// <summary>Максимальное число цветов палитры.</summary>
    public const int MaxPaletteColors = 8;

    /// <summary>Допуск сравнения масс и стоимостей с бюджетом.</summary>
    public const double BudgetEpsilon = 1e-9;

    /// <summary>Максимальное бронирование корпуса (0..0.9), как в <c>ShipCombatProfile</c>.</summary>
    public const double MaxArmorMitigation = 0.9;

    /// <summary>Максимальное уклонение (0..0.8), как в боевой модели.</summary>
    public const double MaxEvasion = 0.8;

    /// <summary>Возвращает маску типа навесного оборудования.</summary>
    /// <param name="kind">Тип оборудования.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип неизвестен.</exception>
    public static UtilityKindMask MaskOf(UtilityKind kind) => kind switch
    {
        UtilityKind.Cargo => UtilityKindMask.Cargo,
        UtilityKind.FuelTank => UtilityKindMask.FuelTank,
        UtilityKind.Scanner => UtilityKindMask.Scanner,
        UtilityKind.Shield => UtilityKindMask.Shield,
        UtilityKind.Weapon => UtilityKindMask.Weapon,
        UtilityKind.Tug => UtilityKindMask.Tug,
        UtilityKind.Drill => UtilityKindMask.Drill,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип навесного оборудования."),
    };
}
