using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Atmosphere;

/// <summary>
/// Мгновенные нагрузки атмосферного входа/снижения: среда, скоростной напор, нагрев, сопротивление,
/// турбулентность, абляция и урон корпусу.
/// </summary>
/// <param name="AltitudeKm">Высота над опорным уровнем, км.</param>
/// <param name="DensityKgM3">Плотность газа, кг/м³.</param>
/// <param name="PressureKPa">Статическое давление газа, кПа.</param>
/// <param name="TemperatureK">Температура газа, К.</param>
/// <param name="Layer">Атмосферный слой высоты.</param>
/// <param name="InAtmosphere">Истина, если высота ниже границы атмосферы/кармана.</param>
/// <param name="RelativeSpeedKmPerSec">Относительная скорость, км/с.</param>
/// <param name="FlightPathAngleDeg">Угол траектории: +90° — отвесно вниз, 0° — горизонтально, −90° — вверх.</param>
/// <param name="AngleFactor">Безразмерный множитель сжатия потока по углу входа (0.15..1).</param>
/// <param name="DynamicPressureKPa">Скоростной напор ½ρv², кПа.</param>
/// <param name="HeatFluxWPerM2">Эффективный тепловой поток входа, Вт/м².</param>
/// <param name="DecelerationMps2">Аэродинамическое торможение, м/с².</param>
/// <param name="GForce">Перегрузка от торможения в единицах g.</param>
/// <param name="Turbulence01">Интенсивность турбулентности [0, 1].</param>
/// <param name="PlasmaGlow01">Яркость плазменной засветки/ионизации [0, 1].</param>
/// <param name="AblationRateKgPerS">Скорость испарения аблятора, кг/с.</param>
/// <param name="HullDamagePerSec">Скорость повреждения корпуса от сверхпорогового нагрева, 1/с.</param>
/// <param name="IsAblating">Идёт ли абляция щита.</param>
/// <param name="IsOverheating">Превышен ли порог повреждения корпуса тепловым потоком.</param>
public readonly record struct AtmosphericEntrySample(
    double AltitudeKm,
    double DensityKgM3,
    double PressureKPa,
    double TemperatureK,
    AtmosphereLayerKind Layer,
    bool InAtmosphere,
    double RelativeSpeedKmPerSec,
    double FlightPathAngleDeg,
    double AngleFactor,
    double DynamicPressureKPa,
    double HeatFluxWPerM2,
    double DecelerationMps2,
    double GForce,
    double Turbulence01,
    double PlasmaGlow01,
    double AblationRateKgPerS,
    double HullDamagePerSec,
    bool IsAblating,
    bool IsOverheating);

/// <summary>
/// Детерминированная модель непрерывного входа в атмосферу и снижения.
/// </summary>
/// <remarks>
/// <para>
/// Тепловой поток пропорционален плотности, кубу скорости и множителю угла входа:
/// <c>q = k · ρ · v³ · f(γ)</c>, где <c>f(γ) = 0.15 + 0.85·(1 + sin γ)/2</c> — гладкий множитель
/// сжатия потока (0.15 при подъёме вверх, 0.575 на горизонтали, 1.0 при отвесном входе). Скоростной
/// напор <c>½ρv²</c>, торможение <c>½ρv²·C_d·A/m</c>. Абляция и урон включаются гладкими порогами
/// <see cref="ShipAtmosphereProfile.AblationThresholdWPerM2"/> и <see cref="ShipAtmosphereProfile.MaxHeatFluxWPerM2"/>,
/// поэтому на границах нет скачков.
/// </para>
/// <para>
/// Для безвоздушных миров (нулевая плотность) тепловой поток, напор, абляция и урон входа равны нулю.
/// Само сэмплирование статично (<see cref="Sample(AtmosphereProfile, double, double, double)"/>), а шаг по
/// времени <c>dt</c> выполняется методами <see cref="Step(AtmosphereProfile, ShipAtmosphereProfile, in PlanetHazardState, double, double, double, double, EnvironmentalControls)"/>
/// и <see cref="PlanetHazardModel.StepWithEntry"/> (либо неявно в <see cref="LandingTrajectory"/>).
/// Все методы чистые, культура-инвариантные и не зависят от времени/ГПСЧ.
/// </para>
/// </remarks>
public static class AtmosphericEntryModel
{
    /// <summary>Минимальный множитель угла входа (движение вверх, γ = −90°).</summary>
    public const double AngleFloor = 0.15;

    /// <summary>Опорный тепловой поток для нормировки плазменной засветки, Вт/м².</summary>
    public const double PlasmaReferenceFluxWPerM2 = 250_000.0;

    /// <summary>Опорный скоростной напор для нормировки турбулентности, кПа.</summary>
    public const double TurbulenceReferenceKPa = 15.0;

    /// <summary>
    /// Гладкий множитель сжатия потока по углу траектории (монотонно растёт от 0.15 до 1.0 на [−90°, +90°]).
    /// </summary>
    /// <param name="flightPathAngleDeg">Угол траектории в градусах (+90 — вниз, 0 — горизонталь, −90 — вверх).</param>
    public static double AngleFactor(double flightPathAngleDeg)
    {
        double angle = double.IsFinite(flightPathAngleDeg) ? Math.Clamp(flightPathAngleDeg, -90.0, 90.0) : 0.0;
        double sine = Math.Sin(angle * (Math.PI / 180.0));
        return AngleFloor + ((1.0 - AngleFloor) * 0.5 * (1.0 + sine));
    }

    /// <summary>
    /// Сэмплирует нагрузки входа для профиля атмосферы и корабля по умолчанию.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> равен <see langword="null"/>.</exception>
    public static AtmosphericEntrySample Sample(
        AtmosphereProfile atmosphere,
        double altitudeKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg)
        => Sample(atmosphere, ShipAtmosphereProfile.Default, altitudeKm, relativeSpeedKmPerSec, flightPathAngleDeg);

    /// <summary>Сэмплирует нагрузки входа для профиля планеты по умолчанию (без учёта конкретных данных планеты).</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="altitudeKm">Высота, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    public static AtmosphericEntrySample Sample(
        PlanetType planetType,
        double altitudeKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg)
        => Sample(AtmosphereProfile.DefaultFor(planetType), ShipAtmosphereProfile.Default, altitudeKm, relativeSpeedKmPerSec, flightPathAngleDeg);

    /// <summary>Сэмплирует нагрузки входа по данным планеты (профиль строится из температуры/гравитации/атмосферы).</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="altitudeKm">Высота, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static AtmosphericEntrySample Sample(
        PlanetData planet,
        double altitudeKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg)
        => Sample(AtmosphereProfile.FromPlanet(planet), ShipAtmosphereProfile.Default, altitudeKm, relativeSpeedKmPerSec, flightPathAngleDeg);

    /// <summary>Сэмплирует нагрузки входа по данным планеты и профилю корабля.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="altitudeKm">Высота, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static AtmosphericEntrySample Sample(
        PlanetData planet,
        ShipAtmosphereProfile ship,
        double altitudeKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg)
    {
        ArgumentNullException.ThrowIfNull(planet);
        ArgumentNullException.ThrowIfNull(ship);
        return Sample(AtmosphereProfile.FromPlanet(planet), ship, altitudeKm, relativeSpeedKmPerSec, flightPathAngleDeg);
    }

    /// <summary>
    /// Сэмплирует нагрузки входа с учётом характеристик корабля: сопротивления, абляции и урона.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    /// <returns>Непрерывный срез нагрузок; при нулевой плотности нагрева и урона нет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static AtmosphericEntrySample Sample(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        double altitudeKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg)
    {
        ArgumentNullException.ThrowIfNull(atmosphere);
        ArgumentNullException.ThrowIfNull(ship);

        double altitude = double.IsFinite(altitudeKm) ? altitudeKm : 0.0;
        double speedKm = double.IsFinite(relativeSpeedKmPerSec) ? Math.Max(0.0, relativeSpeedKmPerSec) : 0.0;
        double angle = double.IsFinite(flightPathAngleDeg) ? Math.Clamp(flightPathAngleDeg, -90.0, 90.0) : 0.0;
        double angleFactor = AngleFactor(angle);

        AtmosphereSample air = AtmosphereModel.Sample(atmosphere, altitude);
        double density = air.DensityKgM3;
        double speedMps = speedKm * 1000.0;
        double speedSquared = speedMps * speedMps;
        double dynamicPressurePa = 0.5 * density * speedSquared;
        double heatFlux = atmosphere.HasAtmosphere
            ? atmosphere.EntryHeatCoefficient * density * speedSquared * speedMps * angleFactor
            : 0.0;
        if (!double.IsFinite(heatFlux) || heatFlux < 0.0)
        {
            heatFlux = 0.0;
        }

        double dragArea = ship.DragAreaM2 > 0.0 ? ship.DragAreaM2 : 1.0;
        double mass = ship.HullMassKg > 0.0 ? ship.HullMassKg : 1.0;
        double dragCoefficient = ship.DragCoefficient >= 0.0 ? ship.DragCoefficient : 0.0;
        double deceleration = 0.5 * density * speedSquared * dragCoefficient * dragArea / mass;
        if (!double.IsFinite(deceleration) || deceleration < 0.0)
        {
            deceleration = 0.0;
        }

        double dynamicPressureKPa = dynamicPressurePa / 1000.0;
        double turbulenceSource = dynamicPressureKPa / TurbulenceReferenceKPa;
        double turbulence = ComputeTurbulence(atmosphere, turbulenceSource);
        double plasma = heatFlux > 0.0
            ? Math.Clamp(1.0 - Math.Exp(-heatFlux / PlasmaReferenceFluxWPerM2), 0.0, 1.0)
            : 0.0;

        double ablationThreshold = Math.Max(0.0, ship.AblationThresholdWPerM2);
        double ablationExcess = AtmosphereMath.SmoothExcess(heatFlux, ablationThreshold, ablationThreshold * 0.1);
        double ablationRate = ablationExcess > 0.0 && ship.AblationEnergyJPerKg > 0.0
            ? ablationExcess * ship.HullAreaM2 / ship.AblationEnergyJPerKg
            : 0.0;
        if (!double.IsFinite(ablationRate) || ablationRate < 0.0)
        {
            ablationRate = 0.0;
        }

        double maxFlux = Math.Max(0.0, ship.MaxHeatFluxWPerM2);
        double damageExcess = AtmosphereMath.SmoothExcess(heatFlux, maxFlux, maxFlux * 0.1);
        double damageRate = maxFlux > 0.0 && damageExcess > 0.0
            ? ship.HullDamageRatePerSec * damageExcess / maxFlux
            : 0.0;
        if (!double.IsFinite(damageRate) || damageRate < 0.0)
        {
            damageRate = 0.0;
        }

        return new AtmosphericEntrySample(
            altitude,
            density,
            air.PressureKPa,
            air.TemperatureK,
            air.Layer,
            air.InAtmosphere,
            speedKm,
            angle,
            angleFactor,
            dynamicPressureKPa,
            heatFlux,
            deceleration,
            deceleration / AtmosphereMath.StandardGravityMps2,
            turbulence,
            plasma,
            ablationRate,
            damageRate,
            ablationRate > 0.0,
            damageRate > 0.0);
    }

    /// <summary>
    /// Сэмплирует нагрузки входа по расстоянию от центра планеты и радиусу тела (высота = R_центра − R_тела).
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="centerDistanceKm">Расстояние от центра планеты, км.</param>
    /// <param name="bodyRadiusKm">Радиус опорной сферы планеты, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static AtmosphericEntrySample SampleAtRadius(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        double centerDistanceKm,
        double bodyRadiusKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg)
    {
        double altitude = double.IsFinite(centerDistanceKm) && double.IsFinite(bodyRadiusKm) && bodyRadiusKm > 0.0
            ? centerDistanceKm - bodyRadiusKm
            : 0.0;
        return Sample(atmosphere, ship, altitude, relativeSpeedKmPerSec, flightPathAngleDeg);
    }

    /// <summary>
    /// Сэмплирует нагрузки входа по расстоянию от центра и радиусу тела с профилем корабля по умолчанию.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы.</param>
    /// <param name="centerDistanceKm">Расстояние от центра планеты, км.</param>
    /// <param name="bodyRadiusKm">Радиус опорной сферы планеты, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> равен <see langword="null"/>.</exception>
    public static AtmosphericEntrySample SampleAtRadius(
        AtmosphereProfile atmosphere,
        double centerDistanceKm,
        double bodyRadiusKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg)
        => SampleAtRadius(atmosphere, ShipAtmosphereProfile.Default, centerDistanceKm, bodyRadiusKm, relativeSpeedKmPerSec, flightPathAngleDeg);

    /// <summary>
    /// Выполняет один шаг по времени <paramref name="dtSeconds"/> для входа в атмосферу: сэмплирует нагрузки
    /// при заданных высоте/скорости/угле и интегрирует нагрев корпуса, абляцию и урон.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="state">Текущее состояние корпуса.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    /// <param name="dtSeconds">Шаг времени, с.</param>
    /// <param name="controls">Активные системы подготовки/защиты.</param>
    /// <returns>Новое состояние корпуса и экспозиция шага.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static PlanetHazardStep Step(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        in PlanetHazardState state,
        double altitudeKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg,
        double dtSeconds,
        EnvironmentalControls controls = default)
    {
        AtmosphericEntrySample loads = Sample(atmosphere, ship, altitudeKm, relativeSpeedKmPerSec, flightPathAngleDeg);
        return PlanetHazardModel.StepWithEntry(atmosphere, ship, state, dtSeconds, altitudeKm, controls, loads);
    }

    /// <summary>
    /// Выполняет один шаг по времени для входа по данным планеты (профиль строится из планеты).
    /// </summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="state">Текущее состояние корпуса.</param>
    /// <param name="altitudeKm">Высота, км.</param>
    /// <param name="relativeSpeedKmPerSec">Относительная скорость, км/с.</param>
    /// <param name="flightPathAngleDeg">Угол траектории, градусы.</param>
    /// <param name="dtSeconds">Шаг времени, с.</param>
    /// <param name="controls">Активные системы подготовки/защиты.</param>
    /// <returns>Новое состояние корпуса и экспозиция шага.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static PlanetHazardStep Step(
        PlanetData planet,
        ShipAtmosphereProfile ship,
        in PlanetHazardState state,
        double altitudeKm,
        double relativeSpeedKmPerSec,
        double flightPathAngleDeg,
        double dtSeconds,
        EnvironmentalControls controls = default)
    {
        ArgumentNullException.ThrowIfNull(planet);
        return Step(
            AtmosphereProfile.FromPlanet(planet),
            ship,
            state,
            altitudeKm,
            relativeSpeedKmPerSec,
            flightPathAngleDeg,
            dtSeconds,
            controls);
    }

    private static double ComputeTurbulence(AtmosphereProfile atmosphere, double source)
    {
        double factor = double.IsFinite(atmosphere.TurbulenceFactor)
            ? Math.Clamp(atmosphere.TurbulenceFactor, 0.0, 1.0)
            : 0.0;
        if (factor <= 0.0 || source <= 0.0 || !double.IsFinite(source))
        {
            return 0.0;
        }

        double saturation = 1.0 - Math.Exp(-source);
        return Math.Clamp(factor * saturation, 0.0, 1.0);
    }
}
