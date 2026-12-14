using System;

namespace DarkSpace.Core.Systems.Physics;

/// <summary>
/// Физический профиль корабля: масса, тяга, скорость истечения и вращательная динамика.
/// </summary>
/// <remarks>
/// <para>
/// Поступательное движение — по законам Ньютона и уравнению Циолковского:
/// ускорение a = F/m (m = сухая масса + топливо), расход mdot = F/v_e,
/// полный запас Δv = v_e·ln(m₀/m_f).
/// </para>
/// <para>
/// Вращательное движение — угловая динамика: момент инерции задаётся через угловое ускорение
/// <see cref="AngularAcceleration"/> (рад/с², эффективно τ/I). Скорость вращения ограничена
/// <see cref="MaxAngularRate"/>. <see cref="AngularDamping"/> моделирует гироскопы/стабилизаторы
/// (реакционная система): при 0 вращение чисто ньютоновское (угловой момент сохраняется),
/// при &gt;0 угловая скорость выходит на заданную с откликом <see cref="TurnResponsiveness"/>.
/// </para>
/// <para>
/// Единицы V2 самосогласованы: длина — AU, время — игровые секунды (κ = 52 596), масса — условные
/// единицы (50 + 50), тяга — масса·AU/с², v_e — AU/с. Профиль по умолчанию:
/// <c>F = 0.45</c>, <c>v_e = 0.54</c>, <c>m₀ = 100</c>, <c>m_f = 50</c>;
/// <c>mdot = F/v_e = 0.8333 массы/с</c> (полный бак горит 60 с),
/// <c>Δv = v_e·ln 2 = 0.37429948 AU/с</c>,
/// <c>a₀ = F/m₀ = 0.0045 AU/с²</c> (= <see cref="SpeedAcceleration"/>), пустой корабль 0.009 AU/с²,
/// <c>MaxSpeed = 0.02 AU/с</c>. Полная тяга даёт 0.0045/0.1816 ≈ 0.0248 g (g₀ = 9.82 м/с²).
/// </para>
/// </remarks>
/// <param name="DryMass">Сухая масса (без топлива).</param>
/// <param name="FuelMass">Начальная масса топлива.</param>
/// <param name="Thrust">Максимальная тяга (сила).</param>
/// <param name="ExhaustVelocity">Эффективная скорость истечения v_e.</param>
/// <param name="AngularAcceleration">Максимальное угловое ускорение от органов управления (рад/с²).
/// Используется в чисто ньютоновском режиме (<see cref="AngularDamping"/> = 0); при включённых
/// стабилизаторах разворот управляется целевой угловой скоростью.</param>
/// <param name="MaxAngularRate">Максимальная скорость вращения (рад/с).</param>
/// <param name="AngularDamping">Коэффициент углового демпфирования (1/с): 0 — чистый Ньютон, &gt;0 — стабилизаторы.</param>
/// <param name="LateralThrustFactor">Доля тяги латеральных/вертикальных двигателей от основной (0..1).</param>
/// <param name="ReverseThrustFactor">Доля тяги обратного хода от основной (0..1).</param>
/// <param name="MaxSpeed">Максимальная скорость в элитовской модели полёта (AU/с).</param>
/// <param name="SpeedAcceleration">Ускорение изменения скорости в элитовской модели (AU/с²); в V2 равно F/m₀ = 0.0045 и совпадает с тормозным ускорением лимитера подлёта.</param>
/// <param name="TurnResponsiveness">Отзывчивость разворота в элитовской модели (1/с): скорость, с которой
/// угловая скорость выходит на заданную.</param>
/// <param name="PitchAuthority">Доля максимальной угловой скорости на тангаже (0..1).</param>
/// <param name="YawAuthority">Доля максимальной угловой скорости на рыскании (0..1). В Elite рыскание слабое.</param>
/// <param name="RollAuthority">Доля максимальной угловой скорости на крене (0..1).</param>
public readonly record struct ShipPhysicsProfile(
    double DryMass,
    double FuelMass,
    double Thrust,
    double ExhaustVelocity,
    double AngularAcceleration,
    double MaxAngularRate,
    double AngularDamping,
    double LateralThrustFactor,
    double ReverseThrustFactor,
    double MaxSpeed,
    double SpeedAcceleration,
    double TurnResponsiveness,
    double PitchAuthority = 1.0,
    double YawAuthority = 0.35,
    double RollAuthority = 0.9)
{
    /// <summary>
    /// Профиль корабля игрока V2: m₀ = 100, m_f = 50, F = 0.45, v_e = 0.54 AU/с, 60 с полной тяги,
    /// Δv = 0.37429948 AU/с, MaxSpeed = 0.02 AU/с, a₀ = F/m₀ = 0.0045 AU/с².
    /// </summary>
    public static ShipPhysicsProfile Default => new(
        DryMass: 50.0,
        FuelMass: 50.0,
        Thrust: 0.45,
        ExhaustVelocity: 0.54,
        AngularAcceleration: 5.0,
        MaxAngularRate: 1.8,
        AngularDamping: 3.0,
        LateralThrustFactor: 1.0,
        ReverseThrustFactor: 1.0,
        MaxSpeed: 0.02,
        SpeedAcceleration: 0.0045,
        TurnResponsiveness: 14.0,
        PitchAuthority: 1.0,
        YawAuthority: 0.35,
        RollAuthority: 0.9);

    /// <summary>
    /// Проверяет корректность профиля: все величины конечны, массы/тяга/скорости в допустимых диапазонах.
    /// </summary>
    /// <exception cref="ArgumentException">Если хотя бы один параметр недопустим.</exception>
    public void Validate()
    {
        RequireFinite(DryMass, nameof(DryMass));
        RequireFinite(FuelMass, nameof(FuelMass));
        RequireFinite(Thrust, nameof(Thrust));
        RequireFinite(ExhaustVelocity, nameof(ExhaustVelocity));
        RequireFinite(AngularAcceleration, nameof(AngularAcceleration));
        RequireFinite(MaxAngularRate, nameof(MaxAngularRate));
        RequireFinite(AngularDamping, nameof(AngularDamping));
        RequireFinite(LateralThrustFactor, nameof(LateralThrustFactor));
        RequireFinite(ReverseThrustFactor, nameof(ReverseThrustFactor));
        RequireFinite(MaxSpeed, nameof(MaxSpeed));
        RequireFinite(SpeedAcceleration, nameof(SpeedAcceleration));
        RequireFinite(TurnResponsiveness, nameof(TurnResponsiveness));
        RequireFinite(PitchAuthority, nameof(PitchAuthority));
        RequireFinite(YawAuthority, nameof(YawAuthority));
        RequireFinite(RollAuthority, nameof(RollAuthority));

        if (DryMass <= 0.0)
        {
            throw new ArgumentException("Сухая масса должна быть положительной.", nameof(DryMass));
        }

        if (FuelMass < 0.0)
        {
            throw new ArgumentException("Масса топлива не может быть отрицательной.", nameof(FuelMass));
        }

        if (Thrust < 0.0)
        {
            throw new ArgumentException("Тяга не может быть отрицательной.", nameof(Thrust));
        }

        if (ExhaustVelocity <= 0.0)
        {
            throw new ArgumentException("Скорость истечения должна быть положительной.", nameof(ExhaustVelocity));
        }

        if (AngularAcceleration < 0.0 || MaxAngularRate < 0.0 || AngularDamping < 0.0)
        {
            throw new ArgumentException("Вращательные параметры не могут быть отрицательными.", nameof(AngularAcceleration));
        }

        if (LateralThrustFactor is < 0.0 or > 1.0 || ReverseThrustFactor is < 0.0 or > 1.0)
        {
            throw new ArgumentException("Доли боковой/обратной тяги должны быть в диапазоне 0..1.", nameof(LateralThrustFactor));
        }

        if (MaxSpeed <= 0.0)
        {
            throw new ArgumentException("Максимальная скорость должна быть положительной.", nameof(MaxSpeed));
        }

        if (SpeedAcceleration < 0.0)
        {
            throw new ArgumentException("Ускорение разгона не может быть отрицательным.", nameof(SpeedAcceleration));
        }

        if (TurnResponsiveness <= 0.0)
        {
            throw new ArgumentException("Отзывчивость разворота должна быть положительной.", nameof(TurnResponsiveness));
        }

        if (PitchAuthority is < 0.0 or > 1.0 || YawAuthority is < 0.0 or > 1.0 || RollAuthority is < 0.0 or > 1.0)
        {
            throw new ArgumentException("Полномочия осей вращения должны быть в диапазоне 0..1.", nameof(PitchAuthority));
        }
    }

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentException($"Параметр {name} должен быть конечным числом.");
        }
    }

    /// <summary>Полная масса снаряжённого корабля.</summary>
    public double TotalMass => DryMass + FuelMass;

    /// <summary>Полный запас характеристической скорости (бюджет Δv).</summary>
    public double DeltaVBudget => Astro.RocketDeltaV(ExhaustVelocity, TotalMass, DryMass);

    /// <summary>
    /// Текущее ускорение при заданной тяге и остатке топлива (второй закон Ньютона).
    /// </summary>
    /// <param name="thrustMagnitude">Модуль тяги (0..Thrust·k; доля указывается через управление).</param>
    /// <param name="remainingFuelMass">Остаток массы топлива.</param>
    public double Acceleration(double thrustMagnitude, double remainingFuelMass)
    {
        double mass = DryMass + Math.Max(0.0, remainingFuelMass);
        return mass <= 0 ? 0.0 : Math.Max(0.0, thrustMagnitude) / mass;
    }

    /// <summary>Текущий секундный расход массы при заданной тяге.</summary>
    public double MassFlowRate(double thrustMagnitude)
        => Astro.MassFlowRate(thrustMagnitude, ExhaustVelocity);

    /// <summary>
    /// Остаток характеристической скорости при текущей массе топлива: v_e·ln((m_сух+m_топл)/m_сух).
    /// </summary>
    public double RemainingDeltaV(double remainingFuelMass)
    {
        double fuel = Math.Max(0.0, remainingFuelMass);
        if (fuel <= 0)
        {
            return 0.0;
        }

        return ExhaustVelocity * Math.Log((DryMass + fuel) / DryMass);
    }
}
