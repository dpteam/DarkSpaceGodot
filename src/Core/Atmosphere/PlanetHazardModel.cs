using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Активные системы подготовки/защиты корабля при входе и на поверхности.</summary>
/// <param name="CoolingActive">Включено активное охлаждение корпуса.</param>
/// <param name="HeatingActive">Включён активный обогрев корпуса.</param>
/// <param name="ThermalInsulation">Включена теплоизоляция (снижает теплообмен с поверхностью).</param>
/// <param name="ReinforcedHeatShield">Включён усиленный теплозащитный щит входа.</param>
/// <param name="RadiationShielding">Включена радиационная защита.</param>
/// <param name="ToxicFilter">Включён фильтр токсичной атмосферы.</param>
public readonly record struct EnvironmentalControls(
    bool CoolingActive = false,
    bool HeatingActive = false,
    bool ThermalInsulation = false,
    bool ReinforcedHeatShield = false,
    bool RadiationShielding = false,
    bool ToxicFilter = false)
{
    /// <summary>Никакие системы подготовки не включены.</summary>
    public static EnvironmentalControls None => default;
}

/// <summary>Динамическое состояние корпуса корабля под воздействием атмосферы и поверхности.</summary>
/// <param name="HullTemperatureK">Текущая температура обшивки, К.</param>
/// <param name="HullIntegrity01">Целостность корпуса [0, 1] (0 — разрушен).</param>
/// <param name="AblatorMassKg">Остаток аблятора, кг.</param>
/// <param name="IsDestroyed">Корабль разрушен.</param>
/// <param name="ElapsedSeconds">Накопленное время экспозиции, с.</param>
public readonly record struct PlanetHazardState(
    double HullTemperatureK,
    double HullIntegrity01,
    double AblatorMassKg,
    bool IsDestroyed,
    double ElapsedSeconds)
{
    /// <summary>Начальное состояние корпуса для заданного профиля корабля.</summary>
    /// <param name="ship">Профиль корабля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="ship"/> равен <see langword="null"/>.</exception>
    public static PlanetHazardState Initial(ShipAtmosphereProfile ship)
    {
        ArgumentNullException.ThrowIfNull(ship);
        ShipAtmosphereProfile safe = ship.Clamped();
        return new PlanetHazardState(
            safe.InitialHullTemperatureK,
            1.0,
            safe.AblatorMassKg,
            false,
            0.0);
    }
}

/// <summary>Мгновенная экспозиция корпуса опасностями поверхности и атмосферы (без учёта входа).</summary>
/// <param name="AltitudeKm">Высота над опорным уровнем, км.</param>
/// <param name="SurfaceInfluence01">Доля влияния поверхности [0, 100].</param>
/// <param name="AmbientTemperatureK">Температура среды у поверхности, К.</param>
/// <param name="AmbientHeatFluxWPerM2">Результирующий тепловой поток от среды к обшивке (знаковый), Вт/м².</param>
/// <param name="RadiationDoseRateSvPerHour">Эффективная мощность дозы радиации с учётом защиты, Зв/ч.</param>
/// <param name="ToxicityLevel">Эффективный индекс токсичности с учётом фильтра.</param>
/// <param name="PressureKPa">Давление среды, кПа.</param>
/// <param name="PressureRatio">Отношение давления к допустимому.</param>
/// <param name="BuoyancyRatio">Отношение плотности среды к эффективной плотности корабля.</param>
/// <param name="PushOutAccelerationMps2">Выталкивающее ускорение в газовой атмосфере, м/с² (0 выше нейтральной плавучести).</param>
/// <param name="OverheatDamagePerSec">Урон от перегрева, 1/с.</param>
/// <param name="ColdDamagePerSec">Урон от переохлаждения, 1/с.</param>
/// <param name="RadiationDamagePerSec">Радиационный урон, 1/с.</param>
/// <param name="ToxicityDamagePerSec">Токсический урон, 1/с.</param>
/// <param name="CrushDamagePerSec">Урон от сжатия давлением, 1/с.</param>
/// <param name="TotalDamagePerSec">Суммарный урон от опасностей поверхности, 1/с.</param>
/// <param name="AmbientTemperatureRateKPerSec">Скорость изменения температуры корпуса от среды (без входа), К/с.</param>
/// <param name="IsOverheating">Температура корпуса выше максимальной допустимой.</param>
/// <param name="IsFreezing">Температура корпуса ниже минимальной рабочей.</param>
/// <param name="IsCrushed">Давление среды превышает допустимое.</param>
/// <param name="IsBeingPushedOut">Газовая атмосфера выталкивает корабль вверх.</param>
public readonly record struct PlanetHazardExposure(
    double AltitudeKm,
    double SurfaceInfluence01,
    double AmbientTemperatureK,
    double AmbientHeatFluxWPerM2,
    double RadiationDoseRateSvPerHour,
    double ToxicityLevel,
    double PressureKPa,
    double PressureRatio,
    double BuoyancyRatio,
    double PushOutAccelerationMps2,
    double OverheatDamagePerSec,
    double ColdDamagePerSec,
    double RadiationDamagePerSec,
    double ToxicityDamagePerSec,
    double CrushDamagePerSec,
    double TotalDamagePerSec,
    double AmbientTemperatureRateKPerSec,
    bool IsOverheating,
    bool IsFreezing,
    bool IsCrushed,
    bool IsBeingPushedOut);

/// <summary>Результат шага интегрирования опасностей вместе с итоговым состоянием и экспозицией.</summary>
/// <param name="State">Состояние корпуса после шага.</param>
/// <param name="Exposure">Экспозиция в конце шага.</param>
/// <param name="HullTemperatureRateKPerSec">Средняя скорость изменения температуры за шаг, К/с.</param>
/// <param name="HullDamagePerSec">Средняя скорость урона за шаг, 1/с.</param>
public readonly record struct PlanetHazardStep(
    PlanetHazardState State,
    PlanetHazardExposure Exposure,
    double HullTemperatureRateKPerSec,
    double HullDamagePerSec);

/// <summary>Пределы захода в атмосферу газового гиганта: сжатие давлением и нейтральная плавучесть.</summary>
/// <param name="AltitudeKm">Запрошенная высота, км.</param>
/// <param name="DensityKgM3">Плотность газа, кг/м³.</param>
/// <param name="PressureKPa">Давление, кПа.</param>
/// <param name="PressureRatio">Отношение давления к допустимому.</param>
/// <param name="BuoyancyRatio">Отношение плотности к эффективной плотности корабля.</param>
/// <param name="NeutralBuoyancyAltitudeKm">Высота нейтральной плавучести, км.</param>
/// <param name="CrushAltitudeKm">Высота достижения предельного давления, км.</param>
/// <param name="EffectiveLimitAltitudeKm">Плавный предел глубины: ниже нельзя (max из двух границ), км.</param>
/// <param name="DepthMarginKm">Запас до предела (положительный — выше предела), км.</param>
/// <param name="PushOutAccelerationMps2">Выталкивающее ускорение, м/с².</param>
/// <param name="IsCrushed">Давление превышает допустимое.</param>
/// <param name="IsBeingPushedOut">Плотность выше эффективной плотности корабля (выталкивание).</param>
public readonly record struct GasGiantEnvelope(
    double AltitudeKm,
    double DensityKgM3,
    double PressureKPa,
    double PressureRatio,
    double BuoyancyRatio,
    double NeutralBuoyancyAltitudeKm,
    double CrushAltitudeKm,
    double EffectiveLimitAltitudeKm,
    double DepthMarginKm,
    double PushOutAccelerationMps2,
    bool IsCrushed,
    bool IsBeingPushedOut);

/// <summary>
/// Модель опасностей поверхности и плотных слоёв атмосферы: нагрев/охлаждение корпуса, радиация,
/// токсичность, давление, сжатие и выталкивание газового гиганта.
/// </summary>
/// <remarks>
/// <para>
/// Тепловой баланс корпуса: <c>C·dT/dt = h·A·(T_пов − T) + F_пов·A·α + P_нагрев − P_охлаждение</c>,
/// где <c>h</c> — коэффициент теплообмена профиля с учётом доли влияния поверхности и теплоизоляции.
/// Урон от перегрева/переохлаждения, радиации, токсичности и давления включается гладкими порогами,
/// поэтому все величины непрерывны по высоте, времени и состоянию.
/// </para>
/// <para>
/// Для газового гиганта твёрдой поверхности нет: при углублении растут плотность и давление; корабль
/// выталкивается вверх, когда плотность газа превышает <see cref="ShipAtmosphereProfile.BuoyantDensityKgM3"/>,
/// и разрушается сжатием выше <see cref="ShipAtmosphereProfile.MaxPressureKPa"/>.
/// </para>
/// <para>Все методы детерминированы; интегрирование использует внутренний подшаг не более 0.25 с.</para>
/// </remarks>
public static class PlanetHazardModel
{
    /// <summary>Максимальный внутренний подшаг интегрирования, с.</summary>
    public const double MaxInternalStepSeconds = 0.25;

    /// <summary>Абсолютный минимум температуры при интегрировании, К.</summary>
    public const double MinimumSimulatedTemperatureK = 2.0;

    /// <summary>Абсолютный максимум температуры при интегрировании, К.</summary>
    public const double MaximumSimulatedTemperatureK = 10_000.0;

    /// <summary>
    /// Вычисляет экспозицию корпуса в заданной точке атмосферы без учёта теплового потока входа.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы/поверхности.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="hullTemperatureK">Текущая температура обшивки, К.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <param name="controls">Активные системы подготовки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static PlanetHazardExposure Evaluate(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        double hullTemperatureK,
        double altitudeKm,
        EnvironmentalControls controls = default)
    {
        ArgumentNullException.ThrowIfNull(atmosphere);
        ArgumentNullException.ThrowIfNull(ship);
        AtmosphereProfile profile = atmosphere.Clamped();
        ShipAtmosphereProfile vessel = ship.Clamped();

        double altitude = double.IsFinite(altitudeKm) ? altitudeKm : 0.0;
        double hullT = double.IsFinite(hullTemperatureK) ? hullTemperatureK : vessel.InitialHullTemperatureK;
        AtmosphereSample air = AtmosphereModel.Sample(profile, altitude);
        double influence = AtmosphereModel.SurfaceInfluence01(profile, altitude);
        double insulation = controls.ThermalInsulation ? vessel.ThermalInsulationFactor : 1.0;

        double transferWPerK = profile.SurfaceHeatTransferWPerM2K * influence * vessel.HullAreaM2 * insulation;
        double ambientFluxWPerM2 = profile.SurfaceHeatTransferWPerM2K * influence * insulation * (profile.SurfaceTemperatureK - hullT);
        double ambientW = transferWPerK * (profile.SurfaceTemperatureK - hullT);
        double externalW = profile.SurfaceHeatFluxWPerM2 * influence * vessel.HullAreaM2 * vessel.Absorptivity;

        // Термостатирование: охлаждение работает только выше комфортной температуры, обогрев — ниже неё.
        double setpoint = vessel.InitialHullTemperatureK;
        double coolingW = controls.CoolingActive && hullT > setpoint ? vessel.ActiveCoolingPowerW : 0.0;
        double heatingW = controls.HeatingActive && hullT < setpoint ? vessel.ActiveHeatingPowerW : 0.0;
        double netW = ambientW + externalW + heatingW - coolingW;
        double temperatureRate = vessel.ThermalCapacityJPerK > 0.0 ? netW / vessel.ThermalCapacityJPerK : 0.0;
        if (!double.IsFinite(temperatureRate))
        {
            temperatureRate = 0.0;
        }

        double overheatExcess = AtmosphereMath.SmoothExcess(
            hullT,
            vessel.MaxHullTemperatureK,
            vessel.MaxHullTemperatureK * 0.05);
        double overheatDamage = vessel.HullOverheatDamageRatePerSec * overheatExcess / vessel.MaxHullTemperatureK;

        double coldDeficit = vessel.MinHullTemperatureK - hullT;
        double coldExcess = AtmosphereMath.SmoothExcess(
            coldDeficit,
            0.0,
            vessel.MinHullTemperatureK * 0.05);
        double coldDamage = vessel.HullColdDamageRatePerSec * coldExcess / vessel.MinHullTemperatureK;

        double radiationDose = profile.SurfaceRadiationSvPerHour * influence
            * (controls.RadiationShielding ? vessel.RadiationShieldFactor : 1.0);
        double radiationExcess = AtmosphereMath.SmoothExcess(
            radiationDose,
            vessel.RadiationToleranceSvPerHour,
            vessel.RadiationToleranceSvPerHour * 0.1);
        double radiationDamage = vessel.RadiationDamageRatePerSec * radiationExcess / vessel.RadiationToleranceSvPerHour;

        double toxicity = profile.SurfaceToxicity * influence
            * (controls.ToxicFilter ? vessel.ToxicFilterFactor : 1.0);
        double toxicityExcess = AtmosphereMath.SmoothExcess(
            toxicity,
            vessel.ToxicityTolerance,
            vessel.ToxicityTolerance * 0.1);
        double toxicityDamage = vessel.ToxicityDamageRatePerSec * toxicityExcess / vessel.ToxicityTolerance;

        double pressure = air.PressureKPa;
        double pressureRatio = pressure / vessel.MaxPressureKPa;
        double crushExcess = AtmosphereMath.SmoothExcess(
            pressure,
            vessel.MaxPressureKPa,
            vessel.MaxPressureKPa * 0.1);
        double crushDamage = vessel.CrushDamageRatePerSec * crushExcess / vessel.MaxPressureKPa;

        double buoyancyRatio = vessel.BuoyantDensityKgM3 > 0.0
            ? air.DensityKgM3 / vessel.BuoyantDensityKgM3
            : 0.0;
        double pushOutAcceleration = 0.0;
        if (!profile.HasSolidSurface)
        {
            pushOutAcceleration = profile.SurfaceGravityMps2
                * AtmosphereMath.SmoothExcess(buoyancyRatio, 1.0, 0.02);
        }

        double totalDamage = overheatDamage + coldDamage + radiationDamage + toxicityDamage + crushDamage;
        if (!double.IsFinite(totalDamage) || totalDamage < 0.0)
        {
            totalDamage = 0.0;
        }

        return new PlanetHazardExposure(
            altitude,
            influence,
            profile.SurfaceTemperatureK,
            ambientFluxWPerM2,
            radiationDose,
            toxicity,
            pressure,
            pressureRatio,
            buoyancyRatio,
            pushOutAcceleration,
            overheatDamage,
            coldDamage,
            radiationDamage,
            toxicityDamage,
            crushDamage,
            totalDamage,
            temperatureRate,
            hullT > vessel.MaxHullTemperatureK,
            hullT < vessel.MinHullTemperatureK,
            pressure > vessel.MaxPressureKPa,
            pushOutAcceleration > 0.0);
    }

    /// <summary>
    /// Равновесная температура обшивки у поверхности при заданной подготовке (без учёта входа).
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы/поверхности.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="controls">Активные системы подготовки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static double EquilibriumHullTemperatureK(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        EnvironmentalControls controls = default)
    {
        ArgumentNullException.ThrowIfNull(atmosphere);
        ArgumentNullException.ThrowIfNull(ship);
        AtmosphereProfile profile = atmosphere.Clamped();
        ShipAtmosphereProfile vessel = ship.Clamped();
        double insulation = controls.ThermalInsulation ? vessel.ThermalInsulationFactor : 1.0;
        double transferWPerK = profile.SurfaceHeatTransferWPerM2K * vessel.HullAreaM2 * insulation;
        double externalW = profile.SurfaceHeatFluxWPerM2 * vessel.HullAreaM2 * vessel.Absorptivity;
        if (!(transferWPerK > 0.0) || !double.IsFinite(transferWPerK))
        {
            return Math.Clamp(profile.SurfaceTemperatureK, MinimumSimulatedTemperatureK, MaximumSimulatedTemperatureK);
        }

        double natural = profile.SurfaceTemperatureK + (externalW / transferWPerK);
        double setpoint = vessel.InitialHullTemperatureK;
        double equilibrium = natural;
        if (natural > setpoint && controls.CoolingActive)
        {
            double withCooling = profile.SurfaceTemperatureK + ((externalW - vessel.ActiveCoolingPowerW) / transferWPerK);
            equilibrium = Math.Max(setpoint, withCooling);
        }
        else if (natural < setpoint && controls.HeatingActive)
        {
            double withHeating = profile.SurfaceTemperatureK + ((externalW + vessel.ActiveHeatingPowerW) / transferWPerK);
            equilibrium = Math.Min(setpoint, withHeating);
        }

        if (!double.IsFinite(equilibrium))
        {
            equilibrium = profile.SurfaceTemperatureK;
        }

        return Math.Clamp(equilibrium, MinimumSimulatedTemperatureK, MaximumSimulatedTemperatureK);
    }

    /// <summary>
    /// Вычисляет пределы захода в атмосферу газового гиганта: нейтральную плавучесть, порог сжатия,
    /// эффективный предел глубины и выталкивающее ускорение.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы (для газового гиганта — без твёрдой поверхности).</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="altitudeKm">Текущая высота относительно опорного уровня, км.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static GasGiantEnvelope EvaluateGasGiant(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        double altitudeKm)
    {
        ArgumentNullException.ThrowIfNull(atmosphere);
        ArgumentNullException.ThrowIfNull(ship);
        AtmosphereProfile profile = atmosphere.Clamped();
        ShipAtmosphereProfile vessel = ship.Clamped();
        double altitude = double.IsFinite(altitudeKm) ? altitudeKm : 0.0;
        AtmosphereSample air = AtmosphereModel.Sample(profile, altitude);
        double g = profile.SurfaceGravityMps2;
        double pushOut = profile.HasSolidSurface
            ? 0.0
            : g * AtmosphereMath.SmoothExcess(
                vessel.BuoyantDensityKgM3 > 0.0 ? air.DensityKgM3 / vessel.BuoyantDensityKgM3 : 0.0,
                1.0,
                0.02);
        double neutral = FindBuoyancyAltitude(profile, vessel.BuoyantDensityKgM3);
        double crush = FindCrushAltitude(profile, vessel.MaxPressureKPa);
        double limit = Math.Max(neutral, crush);
        return new GasGiantEnvelope(
            altitude,
            air.DensityKgM3,
            air.PressureKPa,
            air.PressureKPa / vessel.MaxPressureKPa,
            vessel.BuoyantDensityKgM3 > 0.0 ? air.DensityKgM3 / vessel.BuoyantDensityKgM3 : 0.0,
            neutral,
            crush,
            limit,
            altitude - limit,
            pushOut,
            air.PressureKPa > vessel.MaxPressureKPa,
            pushOut > 0.0);
    }

    /// <summary>
    /// Один шаг интегрирования опасностей поверхности/атмосферы без теплового потока входа.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы/поверхности.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="state">Текущее состояние корпуса.</param>
    /// <param name="dtSeconds">Шаг времени, с (неположительный/неконечный — без изменений).</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <param name="controls">Активные системы подготовки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static PlanetHazardStep Step(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        in PlanetHazardState state,
        double dtSeconds,
        double altitudeKm,
        EnvironmentalControls controls = default)
        => StepCore(atmosphere, ship, state, dtSeconds, altitudeKm, controls, null);

    /// <summary>
    /// Один шаг интегрирования с одновременным учётом теплового потока, абляции и урона входа.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы/поверхности.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="state">Текущее состояние корпуса.</param>
    /// <param name="dtSeconds">Шаг времени, с.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <param name="controls">Активные системы подготовки.</param>
    /// <param name="entryLoads">Нагрузки входа, вычисленные <see cref="AtmosphericEntryModel.Sample(AtmosphereProfile, ShipAtmosphereProfile, double, double, double)"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static PlanetHazardStep StepWithEntry(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        in PlanetHazardState state,
        double dtSeconds,
        double altitudeKm,
        EnvironmentalControls controls,
        in AtmosphericEntrySample entryLoads)
        => StepCore(atmosphere, ship, state, dtSeconds, altitudeKm, controls, entryLoads);

    /// <summary>
    /// Интегрирует экспозицию у поверхности (высота 0) на заданном интервале времени.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы/поверхности.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="controls">Активные системы подготовки.</param>
    /// <param name="seconds">Длительность экспозиции, с (≥ 0).</param>
    /// <param name="dtSeconds">Шаг интегрирования, с (&gt; 0).</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <returns>Итоговое состояние корпуса.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если время отрицательно/неконечно или шаг не положителен/неконечен.</exception>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static PlanetHazardState RunExposure(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        EnvironmentalControls controls,
        double seconds,
        double dtSeconds,
        double altitudeKm = 0.0)
    {
        if (!double.IsFinite(seconds) || seconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Длительность экспозиции должна быть неотрицательной и конечной.");
        }

        if (!double.IsFinite(dtSeconds) || dtSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(dtSeconds), dtSeconds, "Шаг интегрирования должен быть положительным и конечным.");
        }

        PlanetHazardState state = PlanetHazardState.Initial(ship);
        double elapsed = 0.0;
        while (elapsed < seconds - 1e-12 && !state.IsDestroyed)
        {
            double step = Math.Min(dtSeconds, seconds - elapsed);
            PlanetHazardStep result = Step(atmosphere, ship, state, step, altitudeKm, controls);
            state = result.State;
            elapsed += step;
        }

        return state;
    }

    private static PlanetHazardStep StepCore(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        in PlanetHazardState state,
        double dtSeconds,
        double altitudeKm,
        EnvironmentalControls controls,
        AtmosphericEntrySample? entryLoads)
    {
        ArgumentNullException.ThrowIfNull(atmosphere);
        ArgumentNullException.ThrowIfNull(ship);
        ShipAtmosphereProfile vessel = ship.Clamped();
        if (!double.IsFinite(dtSeconds) || dtSeconds <= 0.0 || state.IsDestroyed)
        {
            PlanetHazardExposure unchanged = Evaluate(atmosphere, vessel, state.HullTemperatureK, altitudeKm, controls);
            return new PlanetHazardStep(state, unchanged, 0.0, 0.0);
        }

        double remaining = dtSeconds;
        int substeps = Math.Max(1, (int)Math.Ceiling(dtSeconds / MaxInternalStepSeconds));
        double subDt = dtSeconds / substeps;
        double startTemperature = double.IsFinite(state.HullTemperatureK) ? state.HullTemperatureK : vessel.InitialHullTemperatureK;
        double startIntegrity = double.IsFinite(state.HullIntegrity01) ? state.HullIntegrity01 : 0.0;
        double temperature = startTemperature;
        double integrity = Math.Clamp(startIntegrity, 0.0, 1.0);
        double ablator = double.IsFinite(state.AblatorMassKg) ? Math.Max(0.0, state.AblatorMassKg) : 0.0;
        double elapsed = double.IsFinite(state.ElapsedSeconds) ? Math.Max(0.0, state.ElapsedSeconds) : 0.0;
        bool destroyed = state.IsDestroyed;
        double totalElapsed = 0.0;

        double entryShield = 1.0;
        double entryHeatFlux = 0.0;
        double entryDamageRate = 0.0;
        double entryAblationRate = 0.0;
        if (entryLoads.HasValue)
        {
            AtmosphericEntrySample entry = entryLoads.Value;
            entryShield = controls.ReinforcedHeatShield ? vessel.ReinforcedHeatShieldFactor : 1.0;
            entryHeatFlux = Math.Max(0.0, entry.HeatFluxWPerM2) * entryShield;
            entryDamageRate = Math.Max(0.0, entry.HullDamagePerSec) * entryShield;
            entryAblationRate = Math.Max(0.0, entry.AblationRateKgPerS) * entryShield;
        }

        PlanetHazardExposure exposure = Evaluate(atmosphere, vessel, temperature, altitudeKm, controls);
        while (remaining > 1e-15 && !destroyed)
        {
            double step = Math.Min(subDt, remaining);
            exposure = Evaluate(atmosphere, vessel, temperature, altitudeKm, controls);
            double entryHeatW = entryHeatFlux * vessel.HullAreaM2 * vessel.Absorptivity * vessel.EntryHeatCoupling;
            double baseW = exposure.AmbientTemperatureRateKPerSec * vessel.ThermalCapacityJPerK;
            double temperatureRate = vessel.ThermalCapacityJPerK > 0.0
                ? (baseW + entryHeatW) / vessel.ThermalCapacityJPerK
                : 0.0;
            if (!double.IsFinite(temperatureRate))
            {
                temperatureRate = 0.0;
            }

            temperature = Math.Clamp(
                temperature + (temperatureRate * step),
                MinimumSimulatedTemperatureK,
                MaximumSimulatedTemperatureK);
            double damageRate = exposure.TotalDamagePerSec + entryDamageRate;
            integrity = Math.Max(0.0, integrity - (damageRate * step));
            if (entryAblationRate > 0.0 && ablator > 0.0)
            {
                ablator = Math.Max(0.0, ablator - (entryAblationRate * step));
            }

            if (integrity <= 1e-12)
            {
                integrity = 0.0;
                destroyed = true;
            }

            remaining -= step;
            totalElapsed += step;
        }

        elapsed += totalElapsed;
        exposure = Evaluate(atmosphere, vessel, temperature, altitudeKm, controls);
        var newState = new PlanetHazardState(temperature, integrity, ablator, destroyed, elapsed);
        double actualDt = totalElapsed > 0.0 ? totalElapsed : dtSeconds;
        double avgTempRate = (temperature - startTemperature) / actualDt;
        double avgDamageRate = (startIntegrity - integrity) / actualDt;
        return new PlanetHazardStep(newState, exposure, avgTempRate, avgDamageRate);
    }

    private static double FindBuoyancyAltitude(AtmosphereProfile profile, double targetDensityKgM3)
    {
        if (!profile.HasAtmosphere || profile.SurfaceDensityKgM3 <= 0.0)
        {
            return 0.0;
        }

        double low = -Math.Clamp(profile.MaxDepthKm, 0.0, AtmosphereProfile.MaxDepthLimitKm);
        double high = profile.TopAltitudeKm;
        double densityLow = AtmosphereModel.DensityAt(profile, low);
        double densityHigh = AtmosphereModel.DensityAt(profile, high);
        if (!(targetDensityKgM3 > 0.0) || densityLow < targetDensityKgM3)
        {
            return low;
        }

        if (densityHigh > targetDensityKgM3)
        {
            return high;
        }

        return BisectAltitude(
            a => AtmosphereModel.DensityAt(profile, a),
            targetDensityKgM3,
            low,
            high);
    }

    private static double FindCrushAltitude(AtmosphereProfile profile, double maxPressureKPa)
    {
        if (!profile.HasAtmosphere || profile.SurfacePressureKPa <= 0.0)
        {
            return 0.0;
        }

        double low = -Math.Clamp(profile.MaxDepthKm, 0.0, AtmosphereProfile.MaxDepthLimitKm);
        double high = profile.TopAltitudeKm;
        double pressureLow = AtmosphereModel.PressureAt(profile, low);
        double pressureHigh = AtmosphereModel.PressureAt(profile, high);
        if (!(maxPressureKPa > 0.0) || pressureLow < maxPressureKPa)
        {
            return low;
        }

        if (pressureHigh > maxPressureKPa)
        {
            return high;
        }

        return BisectAltitude(
            a => AtmosphereModel.PressureAt(profile, a),
            maxPressureKPa,
            low,
            high);
    }

    private static double BisectAltitude(Func<double, double> decreasing, double target, double low, double high)
    {
        for (int i = 0; i < 80; i++)
        {
            double mid = (low + high) * 0.5;
            if (decreasing(mid) > target)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        return (low + high) * 0.5;
    }
}
