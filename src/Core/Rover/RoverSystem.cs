using System;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Rover;

/// <summary>
/// Детерминированное ядро ровера Phase 0: движение по рельефу, батарея, груз, апгрейды,
/// износ/ремонт и добыча буром. Не интегрировано в снимок мира, UI и сеть.
/// </summary>
/// <remarks>
/// <para>
/// Модель кинематическая (без дорогой физики твёрдых тел): фиксированный тик обновляет скорость,
/// курс, локальные координаты в км сайта, высоту и наклон по <see cref="PlanetTerrain"/>.
/// Сцепление и торможение ограничены силой трения <c>μ·g</c>, поэтому гравитация планеты влияет
/// на разгон, торможение и спуск; уклон ограничивает скорость и может привести к опрокидыванию.
/// </para>
/// <para>
/// Случайность отсутствует: бур использует детерминированные таблицы
/// <see cref="BiomeResourceTable"/>, а смешивание сидов — только через <see cref="SeedHelper"/>.
/// </para>
/// </remarks>
public static partial class RoverSystem
{
    private const double WeightEpsilon = 1e-9;
    private const double SpeedEpsilonMps = 1e-6;
    private const double ProgressEpsilon = 1e-9;
    private const double DegreesToRadians = Math.PI / 180.0;
    private const double RadiansToDegrees = 180.0 / Math.PI;
    private const string DrillNodeTag = "rover-drill-node";

    /// <summary>Создаёт начальное состояние ровера с заданной конфигурацией.</summary>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static RoverState CreateState(RoverConfig? config = null) => new(config);

    /// <summary>
    /// Вычисляет физический предел уклона, который ровер способен взять по сцеплению (без грав. зависимости).
    /// </summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="upgrades">Установленные апгрейды.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static double GetMaxClimbableSlopeDeg(
        PlanetType planetType,
        RoverUpgrade upgrades = RoverUpgrade.None,
        RoverConfig? config = null)
    {
        RoverConfig cfg = config ?? RoverConfig.Default;
        bool tires = (upgrades & RoverUpgrade.Tires) == RoverUpgrade.Tires;
        double friction = RoverSurfaces.Friction(planetType) * (tires ? cfg.TireGripMultiplier : 1.0);
        return Math.Atan(cfg.BaseGrip * friction) * RadiansToDegrees;
    }

    /// <summary>Вычисляет ограничение максимальной скорости вперёд на склоне, км/ч.</summary>
    /// <param name="slopeDeg">Модуль уклона, градусы.</param>
    /// <param name="upgrades">Установленные апгрейды.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static double GetSlopeSpeedLimitKmH(
        double slopeDeg,
        RoverUpgrade upgrades = RoverUpgrade.None,
        RoverConfig? config = null)
    {
        RoverConfig cfg = config ?? RoverConfig.Default;
        double slope = double.IsFinite(slopeDeg) ? Math.Max(0.0, slopeDeg) : 0.0;
        bool tires = (upgrades & RoverUpgrade.Tires) == RoverUpgrade.Tires;
        double factor = ComputeSlopeSpeedFactor(cfg, slope, tires);
        return cfg.MaxForwardSpeedKmH * factor;
    }

    /// <summary>Снимает замер рельефа в текущей позиции ровера (без изменения состояния).</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="context">Контекст планеты и площадки.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static RoverTerrainSample SampleTerrain(
        RoverState state,
        RoverContext context,
        RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        RoverConfig cfg = config ?? RoverConfig.Default;
        return RoverTerrain.Sample(
            context.Planet,
            context.Site,
            state.X,
            state.Z,
            state.HeadingDeg,
            cfg.GradientStepKm);
    }

    /// <summary>
    /// Выполняет один фиксированный тик движения, расхода батареи, износа и добычи буром.
    /// </summary>
    /// <param name="state">Изменяемое состояние ровера.</param>
    /// <param name="input">Вход управления на тик.</param>
    /// <param name="dt">Шаг времени, секунды (0 &lt; dt ≤ <see cref="RoverConfig.MaxStepSeconds"/>).</param>
    /// <param name="context">Контекст планеты и посадочной площадки.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Итог тика; для газового гиганта — недействительный результат без мутации состояния.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="dt"/> вне допустимого диапазона или конфигурация некорректна.</exception>
    public static RoverStepResult Step(
        RoverState state,
        RoverInput input,
        double dt,
        RoverContext context,
        RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (!double.IsFinite(dt) || dt <= 0.0 || dt > cfg.MaxStepSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(dt),
                dt,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Шаг времени должен быть конечным и в диапазоне (0; {cfg.MaxStepSeconds}] с."));
        }

        if (!context.IsLandable)
        {
            const string gasGiantMessage = "Газовые гиганты не сажаются: ровер остаётся на орбите.";
            return RoverStepResult.Invalid(gasGiantMessage);
        }

        RoverInput effective = input.Clamped();
        ClampState(state, cfg);

        RoverTerrainSample sample = RoverTerrain.Sample(
            context.Planet,
            context.Site,
            state.X,
            state.Z,
            state.HeadingDeg,
            cfg.GradientStepKm);
        state.Y = sample.HeightKm;
        state.PitchDeg = sample.PitchDeg;
        state.RollDeg = sample.RollDeg;

        double gravityG = context.GravityG;
        double gMps2 = gravityG * cfg.StandardGravityMps2;
        bool hasTires = state.HasUpgrade(RoverUpgrade.Tires);
        double surfaceFriction = RoverSurfaces.Friction(context.Planet.Type);
        double roughness = RoverSurfaces.Roughness(context.Planet.Type) * (hasTires ? cfg.TireRoughnessFactor : 1.0);
        double tireGrip = hasTires ? cfg.TireGripMultiplier : 1.0;
        double tractionLimit = cfg.BaseGrip * surfaceFriction * tireGrip * gMps2;
        double maxClimbDeg = Math.Atan(cfg.BaseGrip * surfaceFriction * tireGrip) * RadiansToDegrees;
        double maxForwardMps = cfg.MaxForwardSpeedKmH / 3.6;
        double maxReverseMps = cfg.MaxReverseSpeedKmH / 3.6;
        double slopeFactor = ComputeSlopeSpeedFactor(cfg, sample.SlopeDeg, hasTires);
        double forwardLimitMps = maxForwardMps * slopeFactor;
        double reverseLimitMps = maxReverseMps * slopeFactor;

        bool wrecked = state.HullPercent <= 0.0 || state.Condition == RoverCondition.Wrecked;
        bool rolledOver = state.Condition == RoverCondition.RolledOver;
        bool rolloverTriggered = false;
        bool boundaryReached = false;
        string message = string.Empty;

        double oldSpeedMs = state.SpeedKmH / 3.6;
        double newSpeedMs = oldSpeedMs;
        double distanceKm = 0.0;
        double driveAccelForRegen = 0.0;

        if (!wrecked && !rolledOver)
        {
            double cargoRatio = state.Cargo.MaxWeightKg > 0.0
                ? Math.Clamp(state.Cargo.WeightKg / state.Cargo.MaxWeightKg, 0.0, 1.0)
                : 0.0;
            double engineAccel = cfg.EngineAccelerationMps2 * (1.0 - (cfg.CargoAccelerationPenalty * cargoRatio));
            double driveAccel = 0.0;
            bool powered = state.BatteryCharge > 0.0;

            if (powered)
            {
                double throttle = effective.Throttle;
                // Выше предела сцепления колёса буксуют: тяга в гору/с горы на таком склоне не тянет.
                if (throttle > 0.0 && sample.PitchDeg > maxClimbDeg)
                {
                    throttle = 0.0;
                }
                else if (throttle < 0.0 && sample.PitchDeg < -maxClimbDeg)
                {
                    throttle = 0.0;
                }

                driveAccel = Math.Clamp(throttle * engineAccel, -tractionLimit, tractionLimit);
            }

            driveAccelForRegen = driveAccel;
            double gravityAlong = -gMps2 * Math.Sin(state.PitchDeg * DegreesToRadians);
            double external = driveAccel + gravityAlong;
            double rollingDecel = cfg.RollingResistanceFactor * gMps2;
            double brakeDecel = effective.Brake * tractionLimit * cfg.BrakeFactor;
            double newV;

            if (Math.Abs(oldSpeedMs) <= SpeedEpsilonMps)
            {
                double hold = brakeDecel + rollingDecel;
                if (Math.Abs(external) <= hold)
                {
                    newV = 0.0;
                }
                else
                {
                    newV = (external - (Math.Sign(external) * hold)) * dt;
                }
            }
            else
            {
                double sign = Math.Sign(oldSpeedMs);
                double resist = brakeDecel + rollingDecel;
                double along = external * sign;
                double newMagnitude = Math.Abs(oldSpeedMs) + ((along - resist) * dt);
                if (newMagnitude > 0.0)
                {
                    newV = sign * newMagnitude;
                }
                else
                {
                    double reversePush = external * -sign;
                    double hold = brakeDecel + rollingDecel;
                    newV = Math.Abs(reversePush) > hold
                        ? (reversePush - (Math.Sign(reversePush) * hold)) * dt
                        : 0.0;
                }
            }

            if (newV > forwardLimitMps)
            {
                newV = forwardLimitMps;
            }

            if (newV < -reverseLimitMps)
            {
                newV = -reverseLimitMps;
            }

            if (Math.Abs(newV) < 0.002 && Math.Abs(effective.Throttle) < SpeedEpsilonMps)
            {
                newV = 0.0;
            }

            if (Math.Abs(newV) < 1e-9)
            {
                newV = 0.0;
            }

            newSpeedMs = newV;

            if (Math.Abs(newV) > 0.05)
            {
                double speedFraction = maxForwardMps > 0.0 ? Math.Min(1.0, Math.Abs(newV) / maxForwardMps) : 0.0;
                double steerEfficiency = Math.Clamp(
                    surfaceFriction * (hasTires ? cfg.TireSteerFactor : 1.0),
                    0.4,
                    1.0);
                double turn = cfg.MaxSteerRateDegPerSecond
                    * effective.Steer
                    * (1.0 - (cfg.SteerSpeedFalloff * speedFraction))
                    * steerEfficiency
                    * Math.Sign(newV);
                state.HeadingDeg = NormalizeDegrees(state.HeadingDeg + (turn * dt));
            }

            distanceKm = newV * dt / 1000.0;
            if (distanceKm != 0.0)
            {
                double headingRad = state.HeadingDeg * DegreesToRadians;
                double forwardX = Math.Sin(headingRad);
                double forwardZ = -Math.Cos(headingRad);
                double nextX = state.X + (forwardX * distanceKm);
                double nextZ = state.Z + (forwardZ * distanceKm);
                double radius = Math.Sqrt((nextX * nextX) + (nextZ * nextZ));
                if (radius > cfg.SiteRadiusKm)
                {
                    double scale = cfg.SiteRadiusKm / radius;
                    nextX *= scale;
                    nextZ *= scale;
                    double radialX = nextX / cfg.SiteRadiusKm;
                    double radialZ = nextZ / cfg.SiteRadiusKm;
                    double outwardSpeed = (forwardX * newV * radialX) + (forwardZ * newV * radialZ);
                    if (outwardSpeed > 0.0)
                    {
                        newSpeedMs = 0.0;
                    }

                    boundaryReached = true;
                    message = "Достигнута граница участка: дальше только назад к кораблю.";
                }

                state.X = nextX;
                state.Z = nextZ;
            }

            sample = RoverTerrain.Sample(
                context.Planet,
                context.Site,
                state.X,
                state.Z,
                state.HeadingDeg,
                cfg.GradientStepKm);
            state.Y = sample.HeightKm;
            state.PitchDeg = sample.PitchDeg;
            state.RollDeg = sample.RollDeg;
            slopeFactor = ComputeSlopeSpeedFactor(cfg, sample.SlopeDeg, hasTires);

            double rolloverThreshold = cfg.RolloverSlopeDeg + (hasTires ? cfg.TireRolloverBonusDeg : 0.0);
            double rolloverSpeedMs = cfg.RolloverMinSpeedKmH / 3.6;
            if (sample.SlopeDeg > rolloverThreshold && Math.Abs(newSpeedMs) > rolloverSpeedMs)
            {
                rolledOver = true;
                rolloverTriggered = true;
                state.Condition = RoverCondition.RolledOver;
                state.SpeedKmH = 0.0;
                newSpeedMs = 0.0;
                state.HullPercent = Math.Max(0.0, state.HullPercent - cfg.RolloverHullDamagePercent);
                message = "Ровер опрокинулся на крутом склоне.";
            }

            if (!rolloverTriggered && distanceKm != 0.0)
            {
                double wear = Math.Abs(distanceKm) * cfg.HullWearPercentPerKm * roughness;
                state.HullPercent = Math.Max(0.0, state.HullPercent - wear);
                if (state.HullPercent <= 0.0)
                {
                    state.Condition = RoverCondition.Wrecked;
                    state.SpeedKmH = 0.0;
                    newSpeedMs = 0.0;
                    wrecked = true;
                    message = "Корпус ровера разрушен: нужен ремонт.";
                }
            }
        }
        else
        {
            state.SpeedKmH = 0.0;
            newSpeedMs = 0.0;
            if (wrecked)
            {
                state.Condition = RoverCondition.Wrecked;
            }
        }

        state.SpeedKmH = wrecked || rolledOver ? 0.0 : newSpeedMs * 3.6;
        if (Math.Abs(state.SpeedKmH) < 1e-7)
        {
            state.SpeedKmH = 0.0;
        }

        double batteryUsed = 0.0;
        double batteryRegen = 0.0;
        if (!wrecked && !rolledOver)
        {
            DrainBattery(state, cfg.IdleBatteryPerSecond * dt, ref batteryUsed);

            double speedFraction = maxForwardMps > 0.0
                ? Math.Clamp(Math.Abs(newSpeedMs) / maxForwardMps, 0.0, 1.0)
                : 0.0;
            if (state.BatteryCharge > 0.0 && Math.Abs(effective.Throttle) > SpeedEpsilonMps)
            {
                double driveDrain = cfg.DriveBatteryPerSecond
                    * Math.Abs(effective.Throttle)
                    * (0.3 + (0.7 * speedFraction))
                    * roughness
                    * dt;
                DrainBattery(state, driveDrain, ref batteryUsed);
            }

            DrainBattery(state, cfg.SpeedBatteryPerSecond * speedFraction * speedFraction * dt, ref batteryUsed);

            bool lights = effective.Headlights && state.BatteryCharge > 0.0;
            if (lights)
            {
                double lightPower = state.HasUpgrade(RoverUpgrade.Headlights)
                    ? cfg.UpgradeHeadlightPowerPerSecond
                    : cfg.BaseHeadlightPowerPerSecond;
                DrainBattery(state, lightPower * dt, ref batteryUsed);
            }

            state.HeadlightsOn = lights;

            double sinPitch = Math.Sin(state.PitchDeg * DegreesToRadians);
            double descendingSin = Math.Max(0.0, -Math.Sign(newSpeedMs) * sinPitch);
            bool regenAllowed = effective.Brake > 0.0 || driveAccelForRegen <= 0.0;
            if (descendingSin > 0.0 && regenAllowed && state.BatteryCharge < state.BatteryCapacity)
            {
                double regen = cfg.RegenPerSecond * descendingSin * speedFraction * gravityG * dt;
                double room = state.BatteryCapacity - state.BatteryCharge;
                double applied = Math.Min(Math.Max(0.0, regen), room);
                state.BatteryCharge += applied;
                batteryRegen += applied;
            }
        }
        else
        {
            state.HeadlightsOn = false;
        }

        RoverResult drillResult = TickDrill(state, cfg, context, effective, dt, ref batteryUsed);
        if (state.BatteryCharge <= 0.0)
        {
            state.HeadlightsOn = false;
        }

        bool stuckNow = false;
        if (!wrecked && !rolledOver)
        {
            if (state.HullPercent <= 0.0)
            {
                state.Condition = RoverCondition.Wrecked;
                state.SpeedKmH = 0.0;
                wrecked = true;
            }
            else if (state.BatteryCharge <= 0.0)
            {
                state.Condition = RoverCondition.Unpowered;
            }
            else if (state.Condition == RoverCondition.Unpowered)
            {
                state.Condition = RoverCondition.Normal;
            }

            if (!wrecked && state.Condition != RoverCondition.Unpowered)
            {
                if (Math.Abs(effective.Throttle) > 0.2
                    && Math.Abs(state.SpeedKmH) < cfg.StuckSpeedThresholdKmH)
                {
                    state.StuckTimerSeconds += dt;
                    if (state.StuckTimerSeconds >= cfg.StuckSeconds)
                    {
                        state.Condition = RoverCondition.Stuck;
                        if (string.IsNullOrEmpty(message))
                        {
                            message = "Ровер застрял: колёса буксуют, попробуйте сдать назад или вызвать эвакуацию.";
                        }
                    }
                }
                else
                {
                    state.StuckTimerSeconds = 0.0;
                    if (state.Condition == RoverCondition.Stuck
                        && Math.Abs(state.SpeedKmH) > cfg.StuckSpeedThresholdKmH)
                    {
                        state.Condition = RoverCondition.Normal;
                    }
                }

                if (state.Condition == RoverCondition.Stuck)
                {
                    stuckNow = true;
                }
            }
            else
            {
                state.StuckTimerSeconds = 0.0;
            }
        }
        else
        {
            state.StuckTimerSeconds = 0.0;
        }

        if (wrecked || rolledOver)
        {
            state.SpeedKmH = 0.0;
        }

        double finalSlopeFactor = ComputeSlopeSpeedFactor(cfg, sample.SlopeDeg, hasTires);
        double slopeSpeedLimitKmH = cfg.MaxForwardSpeedKmH * finalSlopeFactor;
        double lightRange = state.HeadlightsOn
            ? (state.HasUpgrade(RoverUpgrade.Headlights)
                ? cfg.UpgradeHeadlightRangeMeters
                : cfg.BaseHeadlightRangeMeters)
            : 0.0;
        bool atShip = state.DistanceFromShipKm <= cfg.ShipReturnRadiusKm;

        return new RoverStepResult(
            true,
            state.Condition,
            state.SpeedKmH,
            state.BatteryCharge,
            batteryUsed,
            batteryRegen,
            Math.Abs(distanceKm),
            sample.SlopeDeg,
            state.PitchDeg,
            state.RollDeg,
            state.Y,
            slopeSpeedLimitKmH,
            state.HeadlightsOn,
            lightRange,
            boundaryReached,
            atShip,
            rolloverTriggered,
            stuckNow,
            drillResult,
            message);
    }

    /// <summary>Устанавливает апгрейд на ровер (идемпотентно отклоняет повтор).</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="upgrade">Один устанавливаемый апгрейд (один флаг).</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static RoverResult ApplyUpgrade(
        RoverState state,
        RoverUpgrade upgrade,
        RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (upgrade == RoverUpgrade.None || (upgrade & ~RoverUpgrade.All) != RoverUpgrade.None || !IsSingleFlag(upgrade))
        {
            return RoverResult.Fail(
                RoverErrorCode.UnknownUpgrade,
                string.Create(CultureInfo.InvariantCulture, $"Неизвестный или некорректный апгрейд: {upgrade}."));
        }

        if (state.HasUpgrade(upgrade))
        {
            return RoverResult.Fail(
                RoverErrorCode.AlreadyInstalled,
                string.Create(CultureInfo.InvariantCulture, $"Апгрейд {upgrade} уже установлен."));
        }

        switch (upgrade)
        {
            case RoverUpgrade.CargoRack:
            {
                int newSlots = state.Cargo.CapacitySlots + cfg.CargoRackExtraSlots;
                double newWeight = state.Cargo.MaxWeightKg + cfg.CargoRackExtraWeightKg;
                var expanded = new ItemContainer(StorageKind.Rover, newSlots, newWeight);
                for (int i = 0; i < state.Cargo.CapacitySlots; i++)
                {
                    // Слоты и стаки сохраняются один в один: багажник только добавляет место.
                    expanded.LoadSlot(i, state.Cargo.GetSlot(i));
                }

                state.Cargo = expanded;
                state.Upgrades |= upgrade;
                return RoverResult.Ok(message: "Багажник установлен: грузовой отсек увеличен.");
            }

            case RoverUpgrade.Battery:
            {
                double newCapacity = state.BatteryCapacity * cfg.BatteryUpgradeMultiplier;
                state.BatteryCapacity = newCapacity;
                state.BatteryCharge = Math.Min(state.BatteryCharge, newCapacity);
                state.Upgrades |= upgrade;
                return RoverResult.Ok(message: "Батарея усилена: ёмкость увеличена на 50 %.");
            }

            case RoverUpgrade.Drill:
            {
                state.ToolEnergyMax = cfg.DrillToolMaxEnergy;
                state.ToolEnergy = state.ToolEnergyMax;
                state.DrillDurabilityPercent = RoverState.MaxDurabilityPercent;
                state.DrillProgressSeconds = 0.0;
                state.Upgrades |= upgrade;
                return RoverResult.Ok(message: "Буровая навеска установлена.");
            }

            default:
            {
                state.Upgrades |= upgrade;
                string message = upgrade switch
                {
                    RoverUpgrade.Tires => "Шины повышенной проходимости установлены.",
                    RoverUpgrade.Headlights => "Улучшенные фары установлены.",
                    _ => "Апгрейд установлен.",
                };
                return RoverResult.Ok(message: message);
            }
        }
    }

    /// <summary>Ремонтирует корпус и буровую навеску ремкомплектами.</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="repairKits">Доступное число ремкомплектов (каждый восстанавливает <see cref="RoverConfig.RepairPercentPerKit"/> %).</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static RoverResult Repair(RoverState state, int repairKits, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        bool drillInstalled = state.HasUpgrade(RoverUpgrade.Drill);
        bool hullFull = state.HullPercent >= RoverState.MaxDurabilityPercent;
        bool drillFull = !drillInstalled || state.DrillDurabilityPercent >= RoverState.MaxDurabilityPercent;
        if (hullFull && drillFull)
        {
            return RoverResult.Fail(RoverErrorCode.AlreadyAtMaximum, "Ровер уже полностью исправен.");
        }

        if (repairKits <= 0)
        {
            return RoverResult.Fail(RoverErrorCode.NoRepairKits, "Нет ремкомплектов для ремонта ровера.");
        }

        int usedKits = 0;
        double beforeHull = state.HullPercent;
        for (int i = 0; i < repairKits; i++)
        {
            bool changed = false;
            if (state.HullPercent < RoverState.MaxDurabilityPercent)
            {
                state.HullPercent = Math.Min(RoverState.MaxDurabilityPercent, state.HullPercent + cfg.RepairPercentPerKit);
                changed = true;
            }

            if (drillInstalled && state.DrillDurabilityPercent < RoverState.MaxDurabilityPercent)
            {
                state.DrillDurabilityPercent = Math.Min(
                    RoverState.MaxDurabilityPercent,
                    state.DrillDurabilityPercent + cfg.RepairPercentPerKit);
                changed = true;
            }

            if (!changed)
            {
                break;
            }

            usedKits++;
        }

        if (state.Condition == RoverCondition.Wrecked && state.HullPercent > 0.0)
        {
            state.Condition = state.BatteryCharge > 0.0 ? RoverCondition.Normal : RoverCondition.Unpowered;
            state.StuckTimerSeconds = 0.0;
        }

        double restored = state.HullPercent - beforeHull;
        string message = string.Create(
            CultureInfo.InvariantCulture,
            $"Ремонт выполнен: использовано ремкомплектов {usedKits}.");
        return RoverResult.Ok(amount: usedKits, delta: restored, message: message);
    }

    /// <summary>Снимает ровер с опрокидывания/застревания без телепорта и ремонта.</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static RoverResult Recover(RoverState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (state.HullPercent <= 0.0 || state.Condition == RoverCondition.Wrecked)
        {
            return RoverResult.Fail(RoverErrorCode.Wrecked, "Ровер разрушен: сначала нужен ремонт корпуса.");
        }

        state.Condition = state.BatteryCharge > 0.0 ? RoverCondition.Normal : RoverCondition.Unpowered;
        state.SpeedKmH = 0.0;
        state.StuckTimerSeconds = 0.0;
        state.DrillProgressSeconds = 0.0;
        return RoverResult.Ok(message: "Ровер восстановлен на колёсах.");
    }

    /// <summary>Добавляет заряд в основную батарею (без буфера инструмента).</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="units">Добавляемые единицы заряда (конечное положительное число).</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static RoverResult AddBatteryCharge(RoverState state, double units, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (!double.IsFinite(units) || units <= 0.0)
        {
            return RoverResult.Fail(RoverErrorCode.InvalidParameter, "Заряд должен быть конечным положительным числом.");
        }

        double room = Math.Max(0.0, state.BatteryCapacity - state.BatteryCharge);
        if (room <= 0.0)
        {
            return RoverResult.Fail(RoverErrorCode.AlreadyAtMaximum, "Батарея уже заряжена полностью.");
        }

        double added = Math.Min(units, room);
        state.BatteryCharge += added;
        if (state.Condition == RoverCondition.Unpowered && state.BatteryCharge > 0.0)
        {
            state.Condition = RoverCondition.Normal;
        }

        return RoverResult.Ok(delta: added, message: "Батарея ровера заряжена.");
    }

    /// <summary>Полностью заряжает батарею и буфер инструмента (у корабля/станции).</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static RoverResult FullRecharge(RoverState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        double batteryAdded = Math.Max(0.0, state.BatteryCapacity - state.BatteryCharge);
        double toolAdded = 0.0;
        if (state.HasUpgrade(RoverUpgrade.Drill))
        {
            toolAdded = Math.Max(0.0, state.ToolEnergyMax - state.ToolEnergy);
        }

        if (batteryAdded <= 0.0 && toolAdded <= 0.0)
        {
            return RoverResult.Fail(RoverErrorCode.AlreadyAtMaximum, "Батарея и инструмент уже заряжены полностью.");
        }

        state.BatteryCharge = state.BatteryCapacity;
        if (state.HasUpgrade(RoverUpgrade.Drill))
        {
            state.ToolEnergy = state.ToolEnergyMax;
        }

        if (state.Condition == RoverCondition.Unpowered)
        {
            state.Condition = RoverCondition.Normal;
        }

        return RoverResult.Ok(delta: batteryAdded + toolAdded, message: "Ровер полностью заряжен.");
    }

    /// <summary>Возвращает ровер к кораблю (в точку сайта) без изменения груза и апгрейдов.</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static RoverResult ReturnToShip(RoverState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (state.HullPercent <= 0.0 || state.Condition == RoverCondition.Wrecked)
        {
            return RoverResult.Fail(RoverErrorCode.Wrecked, "Разрушенный ровер нужно сначала отремонтировать.");
        }

        state.X = 0.0;
        state.Z = 0.0;
        state.Y = 0.0;
        state.HeadingDeg = 0.0;
        state.SpeedKmH = 0.0;
        state.PitchDeg = 0.0;
        state.RollDeg = 0.0;
        state.DrillProgressSeconds = 0.0;
        state.StuckTimerSeconds = 0.0;
        state.Condition = state.BatteryCharge > 0.0 ? RoverCondition.Normal : RoverCondition.Unpowered;
        return RoverResult.Ok(message: "Ровер возвращён к кораблю.");
    }

    /// <summary>Проверяет, находится ли ровер в зоне возврата к кораблю.</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static bool IsAtShip(RoverState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        return state.DistanceFromShipKm <= cfg.ShipReturnRadiusKm;
    }

    /// <summary>
    /// Выводит детерминированный номер узла ресурсов из сида сайта, типа планеты и позиции.
    /// </summary>
    /// <param name="siteSeed">Сид посадочной площадки.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="xKm">Локальная координата X, км.</param>
    /// <param name="zKm">Локальная координата Z, км.</param>
    /// <param name="nodeCellSizeKm">Размер ячейки сетки, км; ≤ 0 — значение по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Для нечисловых координат или размера ячейки.</exception>
    public static int DeriveNodeIndex(
        ulong siteSeed,
        PlanetType planetType,
        double xKm,
        double zKm,
        double nodeCellSizeKm = RoverConfig.DefaultNodeCellSizeKm)
    {
        if (!double.IsFinite(xKm) || !double.IsFinite(zKm))
        {
            throw new ArgumentOutOfRangeException(nameof(xKm), "Координаты должны быть конечными.");
        }

        double cell = double.IsFinite(nodeCellSizeKm) && nodeCellSizeKm > 0.0
            ? nodeCellSizeKm
            : RoverConfig.DefaultNodeCellSizeKm;
        long cellX = (long)Math.Floor(xKm / cell);
        long cellZ = (long)Math.Floor(zKm / cell);
        ulong hash = SeedHelper.Combine(
            siteSeed,
            SeedHelper.FromString(DrillNodeTag),
            (ulong)(uint)(int)planetType,
            unchecked((ulong)cellX),
            unchecked((ulong)cellZ));
        return (int)(hash & 0x7FFF_FFFFUL);
    }

    /// <summary>
    /// Детерминированно бросает ресурс, который бур добудет в точке (x, z) за указанный цикл.
    /// </summary>
    /// <param name="planetType">Тип планеты (биом определяет таблицу ресурсов).</param>
    /// <param name="siteSeed">Сид посадочной площадки.</param>
    /// <param name="xKm">Локальная координата X, км.</param>
    /// <param name="zKm">Локальная координата Z, км.</param>
    /// <param name="toolTier">Тир буровой навески.</param>
    /// <param name="cycleIndex">Номер цикла в текущей точке (≥ 0).</param>
    /// <param name="nodeCellSizeKm">Размер ячейки сетки, км; ≤ 0 — значение по умолчанию.</param>
    /// <returns>Бросок ресурса или <see langword="null"/> для газового гиганта/пустой таблицы.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="cycleIndex"/> отрицателен или координаты нечисловые.</exception>
    public static BiomeResourceRoll? RollDrillResource(
        PlanetType planetType,
        ulong siteSeed,
        double xKm,
        double zKm,
        ToolTier toolTier,
        int cycleIndex = 0,
        double nodeCellSizeKm = RoverConfig.DefaultNodeCellSizeKm)
    {
        if (cycleIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cycleIndex), cycleIndex, "Номер цикла не может быть отрицательным.");
        }

        int baseIndex = DeriveNodeIndex(siteSeed, planetType, xKm, zKm, nodeCellSizeKm);
        int nodeIndex = (int)(((uint)baseIndex + (uint)cycleIndex) & 0x7FFF_FFFFU);
        return BiomeResourceTable.RollNode(planetType, siteSeed, nodeIndex, toolTier);
    }

    /// <summary>Атомарно переносит предметы из произвольного контейнера в грузовой отсек ровера.</summary>
    /// <param name="source">Исходный контейнер.</param>
    /// <param name="sourceSlot">Индекс слота источника.</param>
    /// <param name="count">Количество.</param>
    /// <param name="rover">Состояние ровера-получателя.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="source"/> или <paramref name="rover"/> равны <see langword="null"/>.</exception>
    public static InventoryResult TransferCargo(
        ItemContainer source,
        int sourceSlot,
        int count,
        RoverState rover)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rover);
        return TransferBetween(source, sourceSlot, count, rover.Cargo);
    }

    /// <summary>Атомарно загружает предметы из личного инвентаря или трюма корабля в ровер.</summary>
    /// <param name="inventory">Система инвентаря Phase 0.</param>
    /// <param name="fromKind">Источник: <see cref="StorageKind.Personal"/> или <see cref="StorageKind.ShipHold"/>.</param>
    /// <param name="fromSlot">Индекс слота источника.</param>
    /// <param name="count">Количество.</param>
    /// <param name="rover">Состояние ровера-получателя.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="inventory"/> или <paramref name="rover"/> равны <see langword="null"/>.</exception>
    public static InventoryResult LoadFromInventory(
        InventorySystem inventory,
        StorageKind fromKind,
        int fromSlot,
        int count,
        RoverState rover)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(rover);
        if (fromKind is not (StorageKind.Personal or StorageKind.ShipHold))
        {
            return InventoryResult.Fail(
                fromKind == StorageKind.Rover ? InventoryErrorCode.SameContainer : InventoryErrorCode.InvalidParameter,
                fromKind == StorageKind.Rover
                    ? InventoryMessages.SameContainer
                    : "Загрузить в ровер можно только из личного инвентаря или трюма корабля.");
        }

        ItemContainer source = inventory.GetContainer(fromKind);
        InventoryResult result = TransferBetween(source, fromSlot, count, rover.Cargo);
        if (result.Success && fromKind == StorageKind.Personal)
        {
            inventory.Personal.RefreshQuickSlots();
        }

        return result;
    }

    /// <summary>Атомарно выгружает предметы из ровера в личный инвентарь или трюм корабля.</summary>
    /// <param name="inventory">Система инвентаря Phase 0.</param>
    /// <param name="roverSlot">Индекс слота грузового отсека ровера.</param>
    /// <param name="count">Количество.</param>
    /// <param name="toKind">Получатель: <see cref="StorageKind.Personal"/> или <see cref="StorageKind.ShipHold"/>.</param>
    /// <param name="rover">Состояние ровера-источника.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="inventory"/> или <paramref name="rover"/> равны <see langword="null"/>.</exception>
    public static InventoryResult UnloadToInventory(
        InventorySystem inventory,
        int roverSlot,
        int count,
        StorageKind toKind,
        RoverState rover)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(rover);
        if (toKind is not (StorageKind.Personal or StorageKind.ShipHold))
        {
            return InventoryResult.Fail(
                toKind == StorageKind.Rover ? InventoryErrorCode.SameContainer : InventoryErrorCode.InvalidParameter,
                toKind == StorageKind.Rover
                    ? InventoryMessages.SameContainer
                    : "Выгрузить из ровера можно только в личный инвентарь или трюм корабля.");
        }

        ItemContainer target = inventory.GetContainer(toKind);
        InventoryResult result = TransferBetween(rover.Cargo, roverSlot, count, target);
        if (result.Success && toKind == StorageKind.Personal)
        {
            inventory.Personal.RefreshQuickSlots();
        }

        return result;
    }

    /// <summary>Добавляет предметы напрямую в грузовой отсек ровера (с проверкой слотов и веса).</summary>
    /// <param name="rover">Состояние ровера.</param>
    /// <param name="itemId">Идентификатор предмета.</param>
    /// <param name="count">Количество.</param>
    /// <param name="durabilityPercent">Износ; −1 — по умолчанию.</param>
    /// <param name="energy">Энергия инструмента; −1 — максимум.</param>
    /// <param name="giftId">Идентификатор подарочной коробки (0 для обычных).</param>
    /// <param name="extraWeightKg">Дополнительный вес подарочной коробки, кг.</param>
    public static InventoryResult AddCargo(
        RoverState rover,
        int itemId,
        int count,
        int durabilityPercent = -1,
        int energy = -1,
        int giftId = 0,
        double extraWeightKg = 0.0)
    {
        ArgumentNullException.ThrowIfNull(rover);
        return rover.Cargo.TryAdd(itemId, count, durabilityPercent, energy, giftId, extraWeightKg);
    }

    private static double ComputeSlopeSpeedFactor(RoverConfig cfg, double slopeDeg, bool hasTires)
    {
        double penalty = cfg.SlopeSpeedPenaltyPerDeg * (hasTires ? cfg.TireSlopePenaltyFactor : 1.0);
        double factor = 1.0 - (penalty * Math.Max(0.0, slopeDeg));
        return Math.Clamp(factor, cfg.MinSlopeSpeedFactor, 1.0);
    }

    private static void ClampState(RoverState state, RoverConfig cfg)
    {
        if (!double.IsFinite(state.X))
        {
            state.X = 0.0;
        }

        if (!double.IsFinite(state.Z))
        {
            state.Z = 0.0;
        }

        if (!double.IsFinite(state.Y))
        {
            state.Y = 0.0;
        }

        if (!double.IsFinite(state.HeadingDeg))
        {
            state.HeadingDeg = 0.0;
        }
        else
        {
            state.HeadingDeg = NormalizeDegrees(state.HeadingDeg);
        }

        if (!double.IsFinite(state.SpeedKmH))
        {
            state.SpeedKmH = 0.0;
        }

        if (!double.IsFinite(state.BatteryCapacity) || state.BatteryCapacity <= 0.0)
        {
            state.BatteryCapacity = cfg.GetBatteryCapacity(state.Upgrades);
        }

        if (!double.IsFinite(state.BatteryCharge))
        {
            state.BatteryCharge = 0.0;
        }

        state.BatteryCharge = Math.Clamp(state.BatteryCharge, 0.0, state.BatteryCapacity);
        if (!double.IsFinite(state.HullPercent))
        {
            state.HullPercent = 0.0;
        }

        state.HullPercent = Math.Clamp(state.HullPercent, 0.0, RoverState.MaxDurabilityPercent);
        if (!double.IsFinite(state.DrillDurabilityPercent))
        {
            state.DrillDurabilityPercent = 0.0;
        }

        state.DrillDurabilityPercent = Math.Clamp(state.DrillDurabilityPercent, 0.0, RoverState.MaxDurabilityPercent);
        if (!state.HasUpgrade(RoverUpgrade.Drill))
        {
            state.ToolEnergyMax = 0.0;
            state.ToolEnergy = 0.0;
            state.DrillProgressSeconds = 0.0;
        }
        else
        {
            if (!double.IsFinite(state.ToolEnergyMax) || state.ToolEnergyMax <= 0.0)
            {
                state.ToolEnergyMax = cfg.DrillToolMaxEnergy;
            }

            state.ToolEnergy = double.IsFinite(state.ToolEnergy)
                ? Math.Clamp(state.ToolEnergy, 0.0, state.ToolEnergyMax)
                : 0.0;
            if (!double.IsFinite(state.DrillProgressSeconds))
            {
                state.DrillProgressSeconds = 0.0;
            }

            state.DrillProgressSeconds = Math.Clamp(state.DrillProgressSeconds, 0.0, cfg.DrillCycleSeconds);
        }

        if (!double.IsFinite(state.StuckTimerSeconds) || state.StuckTimerSeconds < 0.0)
        {
            state.StuckTimerSeconds = 0.0;
        }

        if (state.DrillCycleCount < 0)
        {
            state.DrillCycleCount = 0;
        }

        if (!Enum.IsDefined(state.Condition))
        {
            state.Condition = RoverCondition.Normal;
        }

        state.Upgrades &= RoverUpgrade.All;
    }

    private static double NormalizeDegrees(double degrees)
    {
        double value = degrees % 360.0;
        if (value < 0.0)
        {
            value += 360.0;
        }

        if (value >= 360.0)
        {
            value = 0.0;
        }

        return value;
    }

    private static void DrainBattery(RoverState state, double amount, ref double batteryUsed)
    {
        if (amount <= 0.0 || state.BatteryCharge <= 0.0)
        {
            return;
        }

        double actual = Math.Min(state.BatteryCharge, amount);
        state.BatteryCharge -= actual;
        if (state.BatteryCharge < 0.0)
        {
            state.BatteryCharge = 0.0;
        }

        batteryUsed += actual;
    }

    private static RoverResult TickDrill(
        RoverState state,
        RoverConfig cfg,
        RoverContext context,
        RoverInput input,
        double dt,
        ref double batteryUsed)
    {
        double progress01 = cfg.DrillCycleSeconds > 0.0
            ? Math.Clamp(state.DrillProgressSeconds / cfg.DrillCycleSeconds, 0.0, 1.0)
            : 0.0;
        if (!input.Drill)
        {
            return RoverResult.Ok(progress01: progress01);
        }

        if (state.Condition == RoverCondition.RolledOver)
        {
            return RoverResult.Fail(RoverErrorCode.RolledOver, "Ровер опрокинут: бур заблокирован.", progress01);
        }

        if (state.HullPercent <= 0.0 || state.Condition == RoverCondition.Wrecked)
        {
            return RoverResult.Fail(RoverErrorCode.Wrecked, "Корпус разрушен: бур не работает.", progress01);
        }

        if (!state.HasUpgrade(RoverUpgrade.Drill))
        {
            return RoverResult.Fail(RoverErrorCode.NoDrill, "Буровая навеска не установлена.", progress01);
        }

        if (state.DrillDurabilityPercent <= 0.0)
        {
            return RoverResult.Fail(RoverErrorCode.DrillBroken, "Буровая навеска изношена: нужен ремонт.", progress01);
        }

        if (Math.Abs(state.SpeedKmH) > cfg.DrillMaxSpeedKmH)
        {
            return RoverResult.Fail(RoverErrorCode.TooFast, "Бур работает только на стоянке.", progress01);
        }

        if (state.BatteryCharge <= 0.0)
        {
            return RoverResult.Fail(RoverErrorCode.NoBattery, "Батарея разряжена: бур не работает.", progress01);
        }

        if (state.ToolEnergy <= 0.0)
        {
            return RoverResult.Fail(RoverErrorCode.ToolDepleted, "Буфер энергии инструмента пуст: нужно зарядить ровер.", progress01);
        }

        BiomeResourceRoll? roll = RollDrillResource(
            context.Planet.Type,
            context.Site.Seed,
            state.X,
            state.Z,
            cfg.DrillTier,
            state.DrillCycleCount,
            cfg.NodeCellSizeKm);
        if (roll is null)
        {
            return RoverResult.Fail(RoverErrorCode.NotLandable, "На этой планете бур не находит ресурсов.", progress01);
        }

        if (!roll.TierSufficient)
        {
            return RoverResult.Fail(
                RoverErrorCode.TierTooLow,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Для ресурса требуется инструмент не ниже {roll.RequiredTier}, установлен {cfg.DrillTier}."),
                progress01);
        }

        RoverErrorCode fitError = CheckCargoFit(state.Cargo, roll.ItemId, roll.Amount);
        if (fitError != RoverErrorCode.None)
        {
            string fitMessage = fitError == RoverErrorCode.TooHeavy
                ? "Превышен лимит веса грузового отсека ровера."
                : "Нет свободного слота в грузовом отсеке ровера.";
            return RoverResult.Fail(fitError, fitMessage, progress01);
        }

        double batteryCost = cfg.DrillBatteryPerSecond * dt;
        double toolCost = cfg.DrillToolEnergyPerSecond * dt;
        if (state.BatteryCharge + 1e-12 < batteryCost)
        {
            return RoverResult.Fail(RoverErrorCode.NoBattery, "Батарее не хватает заряда на цикл бура.", progress01);
        }

        if (state.ToolEnergy + 1e-12 < toolCost)
        {
            return RoverResult.Fail(
                RoverErrorCode.ToolDepleted,
                "Буферу энергии инструмента не хватает заряда на цикл бура.",
                progress01);
        }

        double usedBattery = Math.Min(state.BatteryCharge, batteryCost);
        state.BatteryCharge = Math.Max(0.0, state.BatteryCharge - usedBattery);
        batteryUsed += usedBattery;
        state.ToolEnergy = Math.Max(0.0, state.ToolEnergy - toolCost);

        double progress = state.DrillProgressSeconds + dt;
        if (progress + ProgressEpsilon < cfg.DrillCycleSeconds)
        {
            state.DrillProgressSeconds = progress;
            return RoverResult.Ok(progress01: Math.Clamp(progress / cfg.DrillCycleSeconds, 0.0, 1.0));
        }

        InventoryResult added = state.Cargo.TryAdd(roll.ItemId, roll.Amount, -1, -1);
        if (!added.Success)
        {
            RoverErrorCode code = added.Code == InventoryErrorCode.TooHeavy
                ? RoverErrorCode.TooHeavy
                : RoverErrorCode.CargoFull;
            return RoverResult.Fail(code, added.Message, progress01: progress01);
        }

        progress -= cfg.DrillCycleSeconds;
        if (progress < 0.0)
        {
            progress = 0.0;
        }

        state.DrillProgressSeconds = progress;
        state.DrillCycleCount = state.DrillCycleCount < int.MaxValue ? state.DrillCycleCount + 1 : state.DrillCycleCount;
        state.DrillDurabilityPercent = Math.Max(0.0, state.DrillDurabilityPercent - cfg.DrillWearPerCycle);
        double completedProgress01 = Math.Clamp(progress / cfg.DrillCycleSeconds, 0.0, 1.0);
        return RoverResult.Ok(
            itemId: roll.ItemId,
            amount: roll.Amount,
            progress01: completedProgress01,
            cycleCompleted: true);
    }

    private static RoverErrorCode CheckCargoFit(ItemContainer cargo, int itemId, int count)
    {
        if (!ItemDefs.TryGet(itemId, out ItemDef? def) || def is null)
        {
            return RoverErrorCode.InvalidParameter;
        }

        double addedWeight = count * def.WeightKg;
        if (cargo.WeightKg + addedWeight > cargo.MaxWeightKg + WeightEpsilon)
        {
            return RoverErrorCode.TooHeavy;
        }

        int durability = 100;
        int energy = def.MaxEnergy;
        if (def.MaxEnergy == 0)
        {
            energy = 0;
        }

        int stackMax = Math.Max(1, def.StackMax);
        int remaining = count;
        int freeSlots = 0;
        for (int i = 0; i < cargo.CapacitySlots; i++)
        {
            ItemStack? stack = cargo.GetSlot(i);
            if (stack is null)
            {
                freeSlots++;
                continue;
            }

            if (remaining > 0
                && stack.ItemId == itemId
                && stack.DurabilityPercent == durability
                && stack.Energy == energy
                && stack.GiftId == 0
                && stack.ExtraWeightKg == 0.0)
            {
                int room = stackMax - stack.Count;
                if (room > 0)
                {
                    remaining -= Math.Min(remaining, room);
                }
            }
        }

        if (remaining > 0)
        {
            int neededSlots = (remaining + stackMax - 1) / stackMax;
            if (freeSlots < neededSlots)
            {
                return RoverErrorCode.CargoFull;
            }
        }

        return RoverErrorCode.None;
    }

    private static InventoryResult TransferBetween(
        ItemContainer source,
        int sourceSlot,
        int count,
        ItemContainer target)
    {
        if (ReferenceEquals(source, target))
        {
            return InventoryResult.Fail(InventoryErrorCode.SameContainer, InventoryMessages.SameContainer);
        }

        if ((uint)sourceSlot >= (uint)source.CapacitySlots)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        if (count <= 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, InventoryMessages.InvalidCount);
        }

        ItemStack? stack = source.GetSlot(sourceSlot);
        if (stack is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (count > stack.Count)
        {
            return InventoryResult.Fail(InventoryErrorCode.NotEnoughItems, InventoryMessages.NotEnoughItems);
        }

        if (!ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.UnknownItem, InventoryMessages.UnknownItem(stack.ItemId));
        }

        if ((def.Kind == InventoryItemKind.GiftBox || stack.ExtraWeightKg > 0.0) && count != stack.Count)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, "Подарочную коробку можно переносить только целиком.");
        }

        ItemStack?[] targetSnapshot = target.CloneSlots();
        InventoryResult addResult = target.TryAdd(
            stack.ItemId,
            count,
            stack.DurabilityPercent,
            stack.Energy,
            stack.GiftId,
            stack.ExtraWeightKg);
        if (!addResult.Success)
        {
            target.RestoreSlots(targetSnapshot);
            return addResult;
        }

        InventoryResult removeResult = source.Remove(sourceSlot, count);
        if (!removeResult.Success)
        {
            target.RestoreSlots(targetSnapshot);
            return removeResult;
        }

        return InventoryResult.Ok(stack.ItemId, count, stack.GiftId);
    }

    private static bool IsSingleFlag(RoverUpgrade upgrade)
    {
        int value = (int)upgrade;
        return value > 0 && (value & (value - 1)) == 0;
    }
}
