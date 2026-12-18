using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Rover.Planets;

/// <summary>
/// Итог одного фиксированного тика ровера на планете: базовый тик Phase 0 плюс биомные
/// эффекты (опасности среды, пыль, бурение).
/// </summary>
/// <param name="Valid">Был ли тик применён (ложно, если ровер не выгружен или планета не сажается).</param>
/// <param name="Base">Базовый результат <see cref="RoverSystem.Step"/>.</param>
/// <param name="HazardIntensity">Интенсивность волны опасностей 0.45..1.0 (детерминированная).</param>
/// <param name="ActiveHazards">Активные опасности биома после тика.</param>
/// <param name="HazardHullDamage">Урон корпусу от опасностей за тик, проценты.</param>
/// <param name="HazardBatteryDrain">Расход батареи от опасностей за тик, единицы.</param>
/// <param name="DustGained">Прирост запылённости 0..1 за тик.</param>
/// <param name="DustLoad01">Запылённость после тика 0..1.</param>
/// <param name="BurrowGainedMeters">Прирост глубины бурения за тик, метры.</param>
/// <param name="BurrowDepthMeters">Глубина бурения в точке после тика, метры.</param>
/// <param name="BurrowLimitReached">Достигнут ли предел бурения в текущей точке.</param>
/// <param name="Message">Текст события/отказа (пустой, если всё штатно).</param>
/// <remarks>
/// Поля опасностей уже применены к состоянию ровера; <see cref="Base"/> — снимок базового тика
/// Phase 0 до урона среды, поэтому итоговое состояние и заряд нужно читать из
/// <see cref="RoverPlanetState.Rover"/>, а не из <see cref="Base"/>.
/// </remarks>
public sealed record RoverPlanetStepResult(
    bool Valid,
    RoverStepResult Base,
    double HazardIntensity,
    RoverBiomeHazard ActiveHazards,
    double HazardHullDamage,
    double HazardBatteryDrain,
    double DustGained,
    double DustLoad01,
    double BurrowGainedMeters,
    double BurrowDepthMeters,
    bool BurrowLimitReached,
    string Message)
{
    /// <summary>Создаёт недействительный результат: состояние ровера не менялось.</summary>
    /// <param name="message">Причина отказа.</param>
    public static RoverPlanetStepResult Invalid(string message)
        => new(
            false,
            RoverStepResult.Invalid(message),
            0.0,
            RoverBiomeHazard.None,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            false,
            message);
}

/// <summary>
/// Детерминированные правила ровера на всех сажаемых биомах: выгрузка/возврат, биомные
/// множители сцепления/руля/скорости/батареи/груза, бурение, пыль и опасности среды.
/// </summary>
/// <remarks>
/// <para>
/// Слой над <see cref="RoverSystem"/>: базовые правила Phase 0 не меняются, а получают
/// производную конфигурацию <see cref="RoverConfig"/> из <see cref="RoverPlanetProfile"/>,
/// накопленную пыль и навески. Все формулы — чистая арифметика и <see cref="SeedHelper"/>;
/// генераторов случайных чисел, системного времени и хеш-кодов объектов нет.
/// </para>
/// <para>
/// Бесшовный мир: выгрузка и возврат — управляемые состояния у якоря площадки в общей сцене,
/// без загрузочных экранов, подмены сцен и телепортов между планетами. Возврат разрешён только
/// в зоне корабля; ровер остаётся тем же объектом мира.
/// </para>
/// </remarks>
public static class RoverPlanetRules
{
    /// <summary>Прирост пыли на километр пробега при <see cref="RoverPlanetProfile.DustFactor"/> = 1.</summary>
    public const double DustPerKm = 0.06;

    /// <summary>Прирост пыли за завершённый цикл бурения при <see cref="RoverPlanetProfile.DustFactor"/> = 1.</summary>
    public const double DustPerDrillCycle = 0.01;

    /// <summary>Прирост пыли в секунду от пылевых/пепельных опасностей при интенсивности 1.</summary>
    public const double HazardDustPerSecond = 0.004;

    /// <summary>Длительность «порыва» волны опасностей, секунды.</summary>
    public const double HazardBucketSeconds = 10.0;

    /// <summary>Минимальная интенсивность волны опасностей.</summary>
    public const double MinHazardIntensity = 0.45;

    /// <summary>Максимальная интенсивность волны опасностей.</summary>
    public const double MaxHazardIntensity = 1.0;

    /// <summary>Порог, с которого волна опасностей считается порывом (для HUD).</summary>
    public const double HazardGustThreshold = 0.75;

    /// <summary>Доля урона от опасности, если установлена соответствующая навеска.</summary>
    public const double MitigatedHazardFactor = 0.35;

    /// <summary>Множитель накопления пыли при установленном пылевом фильтре.</summary>
    public const double DustFilterDustMultiplier = 0.4;

    /// <summary>Максимальная потеря сцепления от полной запылённости (доля).</summary>
    public const double DustGripPenalty = 0.2;

    /// <summary>Максимальная прибавка расхода батареи от полной запылённости (доля).</summary>
    public const double DustDrainPenalty = 0.15;

    /// <summary>Максимальная потеря скорости от полной запылённости (доля).</summary>
    public const double DustSpeedPenalty = 0.1;

    /// <summary>Глубина бурения за цикл при <see cref="RoverPlanetProfile.BurrowFactor"/> = 1, метры.</summary>
    public const double BurrowPerCycleMeters = 0.12;

    /// <summary>Множитель скорости бурения с навеской <see cref="RoverPlanetKit.DeepAuger"/>.</summary>
    public const double DeepAugerRateMultiplier = 2.0;

    /// <summary>Множитель предельной глубины бурения с навеской <see cref="RoverPlanetKit.DeepAuger"/>.</summary>
    public const double DeepAugerDepthMultiplier = 1.6;

    /// <summary>Множитель расхода батареи от опасностей при апгрейде <see cref="RoverUpgrade.Battery"/>.</summary>
    public const double BatteryUpgradeHazardFactor = 0.85;

    /// <summary>Нижняя граница итогового сцепления.</summary>
    public const double MinEffectiveGrip = 0.2;

    /// <summary>Верхняя граница итогового сцепления.</summary>
    public const double MaxEffectiveGrip = 1.0;

    /// <summary>Минимальная итоговая скорость вперёд, км/ч.</summary>
    public const double MinEffectiveForwardSpeedKmH = 4.0;

    /// <summary>Максимальная итоговая скорость вперёд, км/ч.</summary>
    public const double MaxEffectiveForwardSpeedKmH = 72.0;

    /// <summary>Минимальная итоговая скорость назад, км/ч.</summary>
    public const double MinEffectiveReverseSpeedKmH = 2.0;

    /// <summary>Максимальная итоговая скорость назад, км/ч.</summary>
    public const double MaxEffectiveReverseSpeedKmH = 24.0;

    /// <summary>Минимальная итоговая скорость поворота, °/с.</summary>
    public const double MinEffectiveSteerDegPerSecond = 20.0;

    /// <summary>Максимальная итоговая скорость поворота, °/с.</summary>
    public const double MaxEffectiveSteerDegPerSecond = 120.0;

    /// <summary>Минимальный итоговый порог опрокидывания, градусы.</summary>
    public const double MinEffectiveRolloverDeg = 18.0;

    /// <summary>Максимальный итоговый порог опрокидывания, градусы.</summary>
    public const double MaxEffectiveRolloverDeg = 55.0;

    private const string HazardTag = "rover-biome-hazard";
    private const double Epsilon = 1e-9;
    private const double MaxCargoWeightRestore = 2000.0;
    private const double MinCargoWeightRestore = 20.0;
    private const int MaxCargoSlotsRestore = 64;

    /// <summary>
    /// Выгружает ровер на поверхность: фиксирует планету и сид площадки, ставит навески,
    /// расширяет грузовой отсек по профилю биома и сбрасывает пыль/бурение.
    /// </summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="context">Контекст планеты и посадочной площадки.</param>
    /// <param name="kits">Навески, устанавливаемые при выгрузке (необязательно).</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Результат операции с кодом причины.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public static RoverResult Deploy(
        RoverPlanetState state,
        RoverContext context,
        RoverPlanetKit kits = RoverPlanetKit.None,
        RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if ((kits & ~RoverPlanetKit.All) != 0)
        {
            return RoverResult.Fail(
                RoverErrorCode.UnknownUpgrade,
                string.Create(CultureInfo.InvariantCulture, $"Неизвестный набор навесок: {kits}."));
        }

        if (!context.IsLandable || !RoverPlanetCatalog.TryGet(context.Planet.Type, out RoverPlanetProfile? profile)
            || profile is null)
        {
            return RoverResult.Fail(
                RoverErrorCode.NotLandable,
                "Газовые гиганты не сажаются: выгрузить ровер некуда.");
        }

        if (state.Deployed)
        {
            return RoverResult.Fail(
                RoverErrorCode.AlreadyDeployed,
                "Ровер уже выгружен: сначала верните его к кораблю.");
        }

        if (state.Rover.HullPercent <= 0.0 || state.Rover.Condition == RoverCondition.Wrecked)
        {
            return RoverResult.Fail(
                RoverErrorCode.Wrecked,
                "Разрушенный ровер нельзя выгрузить: сначала отремонтируйте корпус.");
        }

        state.PlanetType = context.Planet.Type;
        state.SiteSeed = context.Site.Seed;
        state.Kits |= kits;
        state.DustLoad01 = 0.0;
        state.BurrowDepthMeters = 0.0;
        state.BurrowCycles = 0;
        state.ElapsedSeconds = 0.0;
        ApplyCargoProfile(state, profile, cfg);
        RoverSystem.ReturnToShip(state.Rover, cfg);
        state.Deployed = true;

        string message = string.Create(
            CultureInfo.InvariantCulture,
            $"Ровер выгружен: {profile.DisplayName}, гравитация {context.GravityG:0.00} g.");
        return RoverResult.Ok(message: message);
    }

    /// <summary>
    /// Возвращает ровер к кораблю: требует зону возврата на той же планете, снимает пыль и
    /// обнуляет текущую точку бурения. Груз и апгрейды сохраняются.
    /// </summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="context">Контекст планеты и посадочной площадки.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Результат; <c>Amount</c> — число циклов бурения, <c>Delta</c> — экспозиция опасностям, с.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public static RoverResult Return(
        RoverPlanetState state,
        RoverContext context,
        RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (!state.Deployed)
        {
            return RoverResult.Fail(RoverErrorCode.NotDeployed, "Ровер и так у корабля: возвращать нечего.");
        }

        if (!context.IsLandable || !RoverPlanetCatalog.TryGet(context.Planet.Type, out _))
        {
            return RoverResult.Fail(RoverErrorCode.NotLandable, "Газовые гиганты не сажаются.");
        }

        if (context.Planet.Type != state.PlanetType)
        {
            return RoverResult.Fail(
                RoverErrorCode.WrongPlanet,
                "Ровер находится на другой планете: возврат возможен только на его площадке.");
        }

        if (state.Rover.HullPercent <= 0.0 || state.Rover.Condition == RoverCondition.Wrecked)
        {
            return RoverResult.Fail(
                RoverErrorCode.Wrecked,
                "Разрушенный ровер нужно сначала отремонтировать, потом возвращать.");
        }

        if (!RoverSystem.IsAtShip(state.Rover, cfg))
        {
            return RoverResult.Fail(
                RoverErrorCode.NotAtShip,
                "Ровер не в зоне возврата: подъедьте к кораблю, прежде чем подниматься на борт.");
        }

        int cycles = state.BurrowCycles;
        double exposure = state.HazardExposureSeconds;
        RoverSystem.ReturnToShip(state.Rover, cfg);
        state.Deployed = false;
        state.DustLoad01 = 0.0;
        state.BurrowDepthMeters = 0.0;
        state.BurrowCycles = 0;
        state.ElapsedSeconds = 0.0;
        return RoverResult.Ok(
            amount: cycles,
            delta: exposure,
            message: "Ровер возвращён к кораблю: пыль очищена, бурение свёрнуто.");
    }

    /// <summary>
    /// Выполняет один фиксированный тик на планете: биомная конфигурация, базовое движение,
    /// опасности среды, пыль и бурение.
    /// </summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="input">Вход управления на тик.</param>
    /// <param name="dt">Шаг времени, секунды (0 &lt; dt ≤ <see cref="RoverConfig.MaxStepSeconds"/>).</param>
    /// <param name="context">Контекст планеты и посадочной площадки.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Итог тика; для невыгруженного ровера или газового гиганта — недействительный результат.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="dt"/> вне диапазона или конфигурация некорректна.</exception>
    public static RoverPlanetStepResult Step(
        RoverPlanetState state,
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

        if (!state.Deployed)
        {
            return RoverPlanetStepResult.Invalid("Ровер не выгружен: сначала выгрузите его у корабля.");
        }

        if (!context.IsLandable || !RoverPlanetCatalog.TryGet(context.Planet.Type, out RoverPlanetProfile? profile)
            || profile is null)
        {
            return RoverPlanetStepResult.Invalid("Газовые гиганты не сажаются: ровер остаётся на орбите.");
        }

        if (context.Planet.Type != state.PlanetType)
        {
            return RoverPlanetStepResult.Invalid("Ровер выгружен на другой планете: тик невозможен.");
        }

        RoverConfig effectiveConfig = GetEffectiveConfig(state, cfg);
        RoverInput effective = input.Clamped();
        string note = string.Empty;
        bool burrowLimitReached = IsBurrowLimitReached(state);
        if (effective.Drill && burrowLimitReached)
        {
            effective = effective with { Drill = false };
            note = "Грунт выработан: бур дальше не идёт, переедьте на новую точку.";
        }

        RoverStepResult baseResult = RoverSystem.Step(state.Rover, effective, dt, context, effectiveConfig);
        if (!baseResult.Valid)
        {
            return RoverPlanetStepResult.Invalid(baseResult.Message);
        }

        double intensity = GetHazardIntensity(state.SiteSeed, state.ElapsedSeconds);
        int channelCount = 0;
        double mitigationSum = 0.0;
        foreach (RoverBiomeHazard channel in HazardChannels)
        {
            if ((profile.Hazards & channel) == channel)
            {
                mitigationSum += GetHazardMitigation(state.Kits, channel);
                channelCount++;
            }
        }

        double averageMitigation = channelCount > 0 ? mitigationSum / channelCount : 1.0;
        double hullRate = profile.HazardHullPerSecond * averageMitigation * intensity;
        double batteryUpgrade = state.Rover.HasUpgrade(RoverUpgrade.Battery) ? BatteryUpgradeHazardFactor : 1.0;
        double batteryRate = profile.HazardBatteryPerSecond * averageMitigation * intensity * batteryUpgrade;

        double hazardHullDamage = 0.0;
        double hazardBatteryDrain = 0.0;
        bool wrecked = state.Rover.Condition == RoverCondition.Wrecked || state.Rover.HullPercent <= 0.0;

        if (!wrecked && hullRate > 0.0)
        {
            hazardHullDamage = Math.Min(state.Rover.HullPercent, hullRate * dt);
            state.Rover.HullPercent = Math.Max(0.0, state.Rover.HullPercent - hazardHullDamage);
            if (state.Rover.HullPercent <= 0.0)
            {
                state.Rover.Condition = RoverCondition.Wrecked;
                state.Rover.SpeedKmH = 0.0;
                state.Rover.HeadlightsOn = false;
                wrecked = true;
                note = CombineMessage(note, "Корпус не выдержал среды: нужен ремонт.");
            }
        }

        if (!wrecked && batteryRate > 0.0 && state.Rover.BatteryCharge > 0.0)
        {
            hazardBatteryDrain = Math.Min(state.Rover.BatteryCharge, batteryRate * dt);
            state.Rover.BatteryCharge = Math.Max(0.0, state.Rover.BatteryCharge - hazardBatteryDrain);
            if (state.Rover.BatteryCharge <= 0.0)
            {
                state.Rover.HeadlightsOn = false;
                if (state.Rover.Condition is RoverCondition.Normal or RoverCondition.Stuck)
                {
                    state.Rover.Condition = RoverCondition.Unpowered;
                }
            }
        }

        if (channelCount > 0)
        {
            state.HazardExposureSeconds += dt;
        }

        bool hasFilter = (state.Kits & RoverPlanetKit.DustFilter) != 0;
        double dustMitigation = hasFilter ? DustFilterDustMultiplier : 1.0;
        double dustGain = baseResult.DistanceKm * DustPerKm * profile.DustFactor * dustMitigation;
        if (baseResult.Drill.CycleCompleted)
        {
            dustGain += DustPerDrillCycle * profile.DustFactor * dustMitigation;
        }

        if (channelCount > 0
            && (profile.Hazards & (RoverBiomeHazard.Dust | RoverBiomeHazard.Ash)) != 0)
        {
            dustGain += HazardDustPerSecond * intensity * dt * dustMitigation;
        }

        double dustBefore = state.DustLoad01;
        state.DustLoad01 = Math.Clamp(dustBefore + Math.Max(0.0, dustGain), 0.0, RoverPlanetState.MaxDustLoad01);
        double dustGained = state.DustLoad01 - dustBefore;

        double burrowGained = 0.0;
        if (baseResult.Drill.CycleCompleted
            && baseResult.Drill.Success
            && profile.BurrowFactor > 0.0
            && !burrowLimitReached)
        {
            bool auger = (state.Kits & RoverPlanetKit.DeepAuger) != 0;
            double perCycle = BurrowPerCycleMeters
                * profile.BurrowFactor
                * (auger ? DeepAugerRateMultiplier : 1.0);
            double limit = GetBurrowLimitMeters(state);
            double next = Math.Min(limit, state.BurrowDepthMeters + perCycle);
            burrowGained = Math.Max(0.0, next - state.BurrowDepthMeters);
            state.BurrowDepthMeters = next;
            if (state.BurrowCycles < RoverPlanetState.MaxBurrowCycles)
            {
                state.BurrowCycles++;
            }
        }

        state.ElapsedSeconds += dt;
        bool limitNow = IsBurrowLimitReached(state);
        string message = CombineMessage(baseResult.Message, note);
        return new RoverPlanetStepResult(
            true,
            baseResult,
            intensity,
            profile.Hazards,
            hazardHullDamage,
            hazardBatteryDrain,
            dustGained,
            state.DustLoad01,
            burrowGained,
            state.BurrowDepthMeters,
            limitNow,
            message);
    }

    /// <summary>Устанавливает биомную навеску (идемпотентно отклоняет повтор и неизвестные флаги).</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="kit">Одна устанавливаемая навеска (один флаг).</param>
    /// <returns>Результат операции с кодом причины.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RoverResult InstallKit(RoverPlanetState state, RoverPlanetKit kit)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (kit == RoverPlanetKit.None || (kit & ~RoverPlanetKit.All) != 0 || !IsSingleFlag(kit))
        {
            return RoverResult.Fail(
                RoverErrorCode.UnknownUpgrade,
                string.Create(CultureInfo.InvariantCulture, $"Неизвестная или некорректная навеска: {kit}."));
        }

        if ((state.Kits & kit) == kit)
        {
            return RoverResult.Fail(
                RoverErrorCode.AlreadyInstalled,
                string.Create(CultureInfo.InvariantCulture, $"Навеска {kit} уже установлена."));
        }

        state.Kits |= kit;
        string message = kit switch
        {
            RoverPlanetKit.DustFilter => "Пылевой фильтр установлен.",
            RoverPlanetKit.ThermalShell => "Термокожух установлен.",
            RoverPlanetKit.RadiationLiner => "Радиационная облицовка установлена.",
            RoverPlanetKit.AcidCoating => "Кислотостойкое покрытие установлено.",
            RoverPlanetKit.DeepAuger => "Усиленный бур установлен.",
            _ => "Навеска установлена.",
        };
        return RoverResult.Ok(message: message);
    }

    /// <summary>Сбрасывает пыль у корабля (в зоне возврата).</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Результат операции с кодом причины.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RoverResult ClearDust(RoverPlanetState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (!RoverSystem.IsAtShip(state.Rover, cfg))
        {
            return RoverResult.Fail(
                RoverErrorCode.NotAtShip,
                "Счистить пыль можно только у корабля на площадке.");
        }

        if (state.DustLoad01 <= 0.0)
        {
            return RoverResult.Fail(RoverErrorCode.AlreadyAtMaximum, "Ровер и так чистый.");
        }

        state.DustLoad01 = 0.0;
        return RoverResult.Ok(delta: 0.0, message: "Пыль счищена: сцепление восстановлено.");
    }

    /// <summary>
    /// Вычисляет производную конфигурацию ровера для биома с учётом пыли и навесок.
    /// Все значения зажаты в документированные физические границы.
    /// </summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Базовая конфигурация; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RoverConfig GetEffectiveConfig(RoverPlanetState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetEffectiveConfig(state.Profile, state.DustLoad01, config);
    }

    /// <summary>
    /// Вычисляет производную конфигурацию для профиля биома и заданной запылённости.
    /// </summary>
    /// <param name="profile">Профиль биома.</param>
    /// <param name="dustLoad01">Запылённость 0..1 (вне диапазона зажимается).</param>
    /// <param name="config">Базовая конфигурация; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static RoverConfig GetEffectiveConfig(
        RoverPlanetProfile profile,
        double dustLoad01,
        RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        double dust = double.IsFinite(dustLoad01) ? Math.Clamp(dustLoad01, 0.0, 1.0) : 0.0;
        double dustGrip = 1.0 - (DustGripPenalty * dust);
        double dustDrain = 1.0 + (DustDrainPenalty * dust);
        double dustSpeed = 1.0 - (DustSpeedPenalty * dust);
        double drain = profile.BatteryDrainMultiplier * dustDrain;

        return cfg with
        {
            BaseGrip = Math.Clamp(
                cfg.BaseGrip * profile.GripMultiplier * dustGrip,
                MinEffectiveGrip,
                MaxEffectiveGrip),
            MaxForwardSpeedKmH = Math.Clamp(
                cfg.MaxForwardSpeedKmH * profile.SpeedMultiplier * dustSpeed,
                MinEffectiveForwardSpeedKmH,
                MaxEffectiveForwardSpeedKmH),
            MaxReverseSpeedKmH = Math.Clamp(
                cfg.MaxReverseSpeedKmH * profile.SpeedMultiplier * dustSpeed,
                MinEffectiveReverseSpeedKmH,
                MaxEffectiveReverseSpeedKmH),
            MaxSteerRateDegPerSecond = Math.Clamp(
                cfg.MaxSteerRateDegPerSecond * profile.HandlingMultiplier,
                MinEffectiveSteerDegPerSecond,
                MaxEffectiveSteerDegPerSecond),
            IdleBatteryPerSecond = cfg.IdleBatteryPerSecond * drain,
            DriveBatteryPerSecond = cfg.DriveBatteryPerSecond * drain,
            SpeedBatteryPerSecond = cfg.SpeedBatteryPerSecond * drain,
            DrillBatteryPerSecond = cfg.DrillBatteryPerSecond * drain,
            BaseHeadlightPowerPerSecond = cfg.BaseHeadlightPowerPerSecond * drain,
            UpgradeHeadlightPowerPerSecond = cfg.UpgradeHeadlightPowerPerSecond * drain,
            RegenPerSecond = cfg.RegenPerSecond * profile.RegenMultiplier,
            RolloverSlopeDeg = Math.Clamp(
                cfg.RolloverSlopeDeg * profile.RolloverSlopeMultiplier,
                MinEffectiveRolloverDeg,
                MaxEffectiveRolloverDeg),
        };
    }

    /// <summary>Максимальный уклон, который ровер возьмёт на текущем биоме (по сцеплению), градусы.</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Базовая конфигурация; <see langword="null"/> — значения по умолчанию.</param>
    public static double GetMaxClimbableSlopeDeg(RoverPlanetState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig effective = GetEffectiveConfig(state, config);
        return RoverSystem.GetMaxClimbableSlopeDeg(state.PlanetType, state.Rover.Upgrades, effective);
    }

    /// <summary>Максимальная скорость вперёд на текущем биоме с учётом запылённости, км/ч.</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Базовая конфигурация; <see langword="null"/> — значения по умолчанию.</param>
    public static double GetMaxForwardSpeedKmH(RoverPlanetState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetEffectiveConfig(state, config).MaxForwardSpeedKmH;
    }

    /// <summary>Детерминированная интенсивность волны опасностей 0.45..1.0 от сида площадки и времени.</summary>
    /// <param name="siteSeed">Сид посадочной площадки.</param>
    /// <param name="elapsedSeconds">Внутреннее время состояния, секунды (≤ 0/NaN — 0).</param>
    public static double GetHazardIntensity(ulong siteSeed, double elapsedSeconds)
    {
        double time = double.IsFinite(elapsedSeconds) && elapsedSeconds > 0.0 ? elapsedSeconds : 0.0;
        ulong bucket = (ulong)Math.Floor(time / HazardBucketSeconds);
        ulong hash = SeedHelper.Combine(siteSeed, HazardTag, bucket);
        double unit = (hash % 1000UL) / 999.0;
        return MinHazardIntensity + ((MaxHazardIntensity - MinHazardIntensity) * unit);
    }

    /// <summary>Доля урона/расхода от опасности после учёта навесок (0.35 или 1.0).</summary>
    /// <param name="kits">Установленные навески.</param>
    /// <param name="channel">Канал опасности (один флаг).</param>
    public static double GetHazardMitigation(RoverPlanetKit kits, RoverBiomeHazard channel)
    {
        bool covered = channel switch
        {
            RoverBiomeHazard.Dust or RoverBiomeHazard.Ash or RoverBiomeHazard.Silt
                => (kits & (RoverPlanetKit.DustFilter | RoverPlanetKit.AcidCoating)) != 0,
            RoverBiomeHazard.Heat or RoverBiomeHazard.Cold
                => (kits & RoverPlanetKit.ThermalShell) != 0,
            RoverBiomeHazard.Spore or RoverBiomeHazard.Acid or RoverBiomeHazard.Toxic
                => (kits & RoverPlanetKit.AcidCoating) != 0,
            RoverBiomeHazard.Radiation or RoverBiomeHazard.Anomaly
                => (kits & RoverPlanetKit.RadiationLiner) != 0,
            _ => false,
        };
        return covered ? MitigatedHazardFactor : 1.0;
    }

    /// <summary>Предельная глубина бурения в одной точке с учётом усиленного бура, метры.</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    public static double GetBurrowLimitMeters(RoverPlanetState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverPlanetProfile profile = state.Profile;
        bool auger = (state.Kits & RoverPlanetKit.DeepAuger) != 0;
        return profile.BurrowMaxDepthMeters * (auger ? DeepAugerDepthMultiplier : 1.0);
    }

    /// <summary>Достигнут ли предел бурения в текущей точке (бур дальше не идёт).</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    public static bool IsBurrowLimitReached(RoverPlanetState state)
        => state.BurrowDepthMeters + Epsilon >= GetBurrowLimitMeters(state);

    /// <summary>Идёт ли сейчас «порыв» опасностей (интенсивность выше <see cref="HazardGustThreshold"/>).</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    public static bool IsHazardGust(RoverPlanetState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetHazardIntensity(state.SiteSeed, state.ElapsedSeconds) >= HazardGustThreshold;
    }

    /// <summary>Все известные каналы опасностей (для перебора без Enum.GetValues).</summary>
    public static IReadOnlyList<RoverBiomeHazard> HazardChannels { get; } = new[]
    {
        RoverBiomeHazard.Dust,
        RoverBiomeHazard.Heat,
        RoverBiomeHazard.Cold,
        RoverBiomeHazard.Silt,
        RoverBiomeHazard.Spore,
        RoverBiomeHazard.Ash,
        RoverBiomeHazard.Acid,
        RoverBiomeHazard.Toxic,
        RoverBiomeHazard.Radiation,
        RoverBiomeHazard.Anomaly,
    };

    private static void ApplyCargoProfile(RoverPlanetState state, RoverPlanetProfile profile, RoverConfig cfg)
    {
        ItemContainer cargo = state.Rover.Cargo;
        int currentSlots = cargo.CapacitySlots;
        double currentWeight = cargo.MaxWeightKg;
        double targetWeight = cfg.GetCargoMaxWeightKg(state.Rover.Upgrades) * profile.CargoWeightMultiplier;
        if (!double.IsFinite(targetWeight) || targetWeight <= 0.0)
        {
            targetWeight = currentWeight;
        }

        // Отсек только расширяется: молча терять груз из-за «тесного» биома запрещено.
        int slots = Math.Clamp(
            Math.Max(currentSlots, currentSlots + profile.CargoSlotBonus),
            1,
            MaxCargoSlotsRestore);
        double weight = Math.Max(
            currentWeight,
            Math.Clamp(targetWeight, MinCargoWeightRestore, MaxCargoWeightRestore));
        if (slots == currentSlots && Math.Abs(weight - currentWeight) <= Epsilon)
        {
            return;
        }

        var expanded = new ItemContainer(StorageKind.Rover, slots, weight);
        for (int i = 0; i < currentSlots; i++)
        {
            expanded.LoadSlot(i, cargo.GetSlot(i));
        }

        state.Rover.Cargo = expanded;
    }

    private static string CombineMessage(string first, string second)
    {
        if (string.IsNullOrEmpty(first))
        {
            return second;
        }

        return string.IsNullOrEmpty(second) ? first : first + " " + second;
    }

    private static bool IsSingleFlag(RoverPlanetKit kit)
    {
        int value = (int)kit;
        return value > 0 && (value & (value - 1)) == 0;
    }
}