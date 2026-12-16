using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Точка на поверхности планеты, разрешённая по направлению от центра и рельефу.</summary>
/// <param name="Direction">Единичное направление от центра планеты к точке.</param>
/// <param name="LatitudeDeg">Широта, градусы (−90…90).</param>
/// <param name="LongitudeDeg">Долгота, градусы (−180…180).</param>
/// <param name="TerrainElevationKm">Высота рельефа над опорной сферой R, км.</param>
/// <param name="SurfaceRadiusKm">Радиус поверхности R + рельеф, км.</param>
public readonly record struct SurfacePoint(
    Vector3D Direction,
    double LatitudeDeg,
    double LongitudeDeg,
    double TerrainElevationKm,
    double SurfaceRadiusKm)
{
    /// <summary>Позиция точки на поверхности относительно центра планеты, км.</summary>
    public Vector3D PositionKm => Direction * SurfaceRadiusKm;
}

/// <summary>
/// Геометрия поверхности для бесшовного снижения: непрерывная высота над рельефом
/// (<see cref="PlanetTerrain"/>) и координаты точки на поверхности.
/// </summary>
/// <remarks>Чистые детерминированные функции от сида планеты и направления; существующие файлы не изменяются.</remarks>
public static class SurfaceGeometry
{
    /// <summary>
    /// Разрешает точку на рельефе по направлению от центра планеты (широта/долгота + высота рельефа).
    /// </summary>
    /// <param name="planet">Данные планеты (используется сид для рельефа).</param>
    /// <param name="bodyRadiusKm">Радиус опорной сферы планеты R, км.</param>
    /// <param name="direction">Направление от центра (нормализуется; нулевое → (0,0,1)).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="bodyRadiusKm"/> не положителен или не конечен.</exception>
    public static SurfacePoint Resolve(PlanetData planet, double bodyRadiusKm, Vector3D direction)
    {
        ArgumentNullException.ThrowIfNull(planet);
        RequireRadius(bodyRadiusKm);
        Vector3D dir = NormalizeDirection(direction);
        double latitude = Math.Asin(Math.Clamp(dir.Z, -1.0, 1.0)) * (180.0 / Math.PI);
        double longitude = Math.Atan2(dir.Y, dir.X) * (180.0 / Math.PI);
        double elevation = PlanetTerrain.ElevationKm(planet, dir);
        return new SurfacePoint(dir, latitude, longitude, elevation, bodyRadiusKm + elevation);
    }

    /// <summary>
    /// Возвращает точку на высоте <paramref name="altitudeKm"/> над рельефом в заданном направлении:
    /// радиус от центра = R + рельеф + высота.
    /// </summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="bodyRadiusKm">Радиус опорной сферы R, км.</param>
    /// <param name="direction">Направление от центра.</param>
    /// <param name="altitudeKm">Высота над рельефом, км (отрицательная прижимается к 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="bodyRadiusKm"/> не положителен или не конечен.</exception>
    public static Vector3D PositionAboveTerrainKm(
        PlanetData planet,
        double bodyRadiusKm,
        Vector3D direction,
        double altitudeKm)
    {
        SurfacePoint surface = Resolve(planet, bodyRadiusKm, direction);
        double altitude = double.IsFinite(altitudeKm) ? Math.Max(0.0, altitudeKm) : 0.0;
        return surface.Direction * (surface.SurfaceRadiusKm + altitude);
    }

    /// <summary>
    /// Вычисляет непрерывную высоту над рельефом по расстоянию от центра планеты и направлению.
    /// </summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="bodyRadiusKm">Радиус опорной сферы R, км.</param>
    /// <param name="direction">Направление от центра.</param>
    /// <param name="centerDistanceKm">Расстояние от центра планеты, км.</param>
    /// <returns>Высота над рельефом, км (может быть отрицательной ниже поверхности).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="bodyRadiusKm"/> не положителен или не конечен.</exception>
    public static double AltitudeAboveTerrainKm(
        PlanetData planet,
        double bodyRadiusKm,
        Vector3D direction,
        double centerDistanceKm)
    {
        SurfacePoint surface = Resolve(planet, bodyRadiusKm, direction);
        double distance = double.IsFinite(centerDistanceKm) ? centerDistanceKm : surface.SurfaceRadiusKm;
        return distance - surface.SurfaceRadiusKm;
    }

    /// <summary>Единичное направление по широте и долготе (градусы).</summary>
    /// <param name="latitudeDeg">Широта, градусы.</param>
    /// <param name="longitudeDeg">Долгота, градусы.</param>
    public static Vector3D DirectionFromLatLon(double latitudeDeg, double longitudeDeg)
    {
        double lat = latitudeDeg * (Math.PI / 180.0);
        double lon = longitudeDeg * (Math.PI / 180.0);
        double cosLat = Math.Cos(lat);
        return new Vector3D(cosLat * Math.Cos(lon), cosLat * Math.Sin(lon), Math.Sin(lat));
    }

    private static Vector3D NormalizeDirection(Vector3D direction)
    {
        double length = direction.Length;
        return length > 1e-9 && double.IsFinite(length)
            ? direction * (1.0 / length)
            : new Vector3D(0.0, 0.0, 1.0);
    }

    private static void RequireRadius(double bodyRadiusKm)
    {
        if (!double.IsFinite(bodyRadiusKm) || bodyRadiusKm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(bodyRadiusKm), bodyRadiusKm, "Радиус планеты должен быть положительным и конечным.");
        }
    }
}

/// <summary>Параметры построения бесшовной траектории снижения.</summary>
public sealed record LandingTrajectoryOptions
{
    /// <summary>Начальная высота над рельефом, км (≥ 0).</summary>
    public double StartAltitudeKm { get; init; } = 100.0;

    /// <summary>Полная длительность снижения до касания, с (&gt; 0).</summary>
    public double DurationSeconds { get; init; } = 90.0;

    /// <summary>Доля длительности, за которую направление доворачивается от стартового к площадке [0, 1].</summary>
    public double ApproachFraction { get; init; } = 0.25;

    /// <summary>Стартовое направление от центра; нулевой вектор — совпадает с направлением площадки.</summary>
    public Vector3D StartDirection { get; init; } = Vector3D.Zero;

    /// <summary>Активные системы подготовки/защиты корабля во время снижения.</summary>
    public EnvironmentalControls Controls { get; init; } = EnvironmentalControls.None;

    /// <summary>Длительность ухода на второй круг по умолчанию, с.</summary>
    public double GoAroundClimbDurationSeconds { get; init; } = 16.0;
}

/// <summary>Непрерывное состояние бесшовного снижения/взлёта в произвольный момент времени.</summary>
public sealed record SeamlessLandingState
{
    /// <summary>Время от начала траектории, с (клампится в [0, длительность]).</summary>
    public double TimeSeconds { get; init; }

    /// <summary>Фаза-подсказка для UI (числовые поля состояния непрерывны независимо от фазы).</summary>
    public SeamlessFlightPhase Phase { get; init; }

    /// <summary>Является ли траектория уходом на второй круг.</summary>
    public bool IsGoAround { get; init; }

    /// <summary>Высота над рельефом, км (0 на площадке).</summary>
    public double AltitudeKm { get; init; }

    /// <summary>Расстояние от центра планеты, км (R + рельеф + высота).</summary>
    public double CenterRadiusKm { get; init; }

    /// <summary>Высота рельефа в текущем направлении над опорной сферой R, км.</summary>
    public double TerrainElevationKm { get; init; }

    /// <summary>Радиус поверхности (R + рельеф) в текущем направлении, км.</summary>
    public double SurfaceRadiusKm { get; init; }

    /// <summary>Единичное направление от центра планеты к кораблю/точке поверхности.</summary>
    public Vector3D Direction { get; init; }

    /// <summary>Широта подспутниковой/поверхностной точки, градусы.</summary>
    public double LatitudeDeg { get; init; }

    /// <summary>Долгота подспутниковой/поверхностной точки, градусы.</summary>
    public double LongitudeDeg { get; init; }

    /// <summary>Полная относительная скорость, км/с.</summary>
    public double SpeedKmPerSec { get; init; }

    /// <summary>Вертикальная скорость снижения (положительная вниз), км/с.</summary>
    public double VerticalSpeedKmPerSec { get; init; }

    /// <summary>Горизонтальная (боковая) скорость, км/с.</summary>
    public double HorizontalSpeedKmPerSec { get; init; }

    /// <summary>Угол траектории, градусы (+90 — отвесно вниз, −90 — вверх).</summary>
    public double FlightPathAngleDeg { get; init; }

    /// <summary>Плотность атмосферы на этой высоте, кг/м³.</summary>
    public double DensityKgM3 { get; init; }

    /// <summary>Давление атмосферы, кПа.</summary>
    public double PressureKPa { get; init; }

    /// <summary>Температура атмосферы, К.</summary>
    public double TemperatureK { get; init; }

    /// <summary>Атмосферный слой высоты.</summary>
    public AtmosphereLayerKind Layer { get; init; }

    /// <summary>Находится ли корабль ниже границы атмосферы.</summary>
    public bool InAtmosphere { get; init; }

    /// <summary>Скоростной напор, кПа.</summary>
    public double DynamicPressureKPa { get; init; }

    /// <summary>Тепловой поток входа, Вт/м².</summary>
    public double HeatFluxWPerM2 { get; init; }

    /// <summary>Аэродинамическое торможение, м/с².</summary>
    public double DecelerationMps2 { get; init; }

    /// <summary>Перегрузка от торможения, g.</summary>
    public double GForce { get; init; }

    /// <summary>Турбулентность [0, 1].</summary>
    public double Turbulence01 { get; init; }

    /// <summary>Плазменная засветка [0, 1].</summary>
    public double PlasmaGlow01 { get; init; }

    /// <summary>Температура обшивки, К.</summary>
    public double HullTemperatureK { get; init; }

    /// <summary>Целостность корпуса [0, 1].</summary>
    public double HullIntegrity01 { get; init; }

    /// <summary>Остаток аблятора, кг.</summary>
    public double AblatorMassKg { get; init; }

    /// <summary>Корабль разрушен.</summary>
    public bool IsDestroyed { get; init; }

    /// <summary>Позиция относительно центра планеты, км.</summary>
    public Vector3D PositionKm => Direction * CenterRadiusKm;
}

/// <summary>
/// Детерминированная бесшовная траектория снижения от орбитальной/атмосферной высоты до площадки
/// с возможностью сэмплирования в любой момент и ухода на второй круг.
/// </summary>
/// <remarks>
/// <para>
/// Высота задаётся гладкой функцией (smoothstep для снижения, кубический Эрмит для ухода на второй круг),
/// направление непрерывно доворачивается к направлению площадки; высота над рельефом вычисляется через
/// <see cref="SurfaceGeometry"/> и <see cref="PlanetTerrain"/>. Тепловое состояние корпуса интегрируется
/// детерминированной сеткой с шагом <see cref="ThermalStepSeconds"/> через
/// <see cref="AtmosphericEntryModel"/> и <see cref="PlanetHazardModel"/> и линейно интерполируется.
/// </para>
/// <para>
/// В отличие от дискретных фаз <c>Descent/Landed</c>, состояние в любой момент содержит непрерывные
/// высоту, скорость, угол, плотность, нагрев, перегрузку, турбулентность, температуру/целостность корпуса
/// и координаты точки на поверхности; <see cref="SeamlessLandingState.Phase"/> — лишь подсказка для UI.
/// </para>
/// </remarks>
public sealed class LandingTrajectory
{
    /// <summary>Шаг внутренней сетки теплового интегрирования, с.</summary>
    public const double ThermalStepSeconds = 1.0 / 60.0;

    /// <summary>Высота (над рельефом), ниже которой фаза-подсказка становится <see cref="SeamlessFlightPhase.Touchdown"/>, км.</summary>
    public const double TouchdownAltitudeKm = 0.1;

    /// <summary>Высота (над рельефом), ниже которой фаза-подсказка становится <see cref="SeamlessFlightPhase.Approach"/>, км.</summary>
    public const double ApproachAltitudeKm = 1.5;

    /// <summary>Высота начала снижения для безвоздушных миров (фаза-подсказка), км.</summary>
    public const double AirlessDescentStartKm = 50.0;

    private readonly PlanetData _planet;
    private readonly double _planetRadiusKm;
    private readonly AtmosphereProfile _atmosphere;
    private readonly ShipAtmosphereProfile _ship;
    private readonly EnvironmentalControls _controls;
    private readonly Vector3D _startDirection;
    private readonly Vector3D _siteDirection;
    private readonly double _directionDuration;
    private readonly double _altitudeReferenceDuration;
    private readonly double _altitudeReferenceH0;
    private readonly double _duration;
    private readonly bool _isGoAround;
    private readonly double _abortTime;
    private readonly double _climbDuration;
    private readonly double _targetAltitudeKm;
    private readonly double[] _thermalTimes;
    private readonly double[] _hullTemperatures;
    private readonly double[] _hullIntegrities;
    private readonly double[] _ablatorMasses;
    private readonly bool[] _destroyedFlags;

    /// <summary>
    /// Создаёт траекторию снижения к площадке.
    /// </summary>
    /// <param name="planet">Данные планеты (сид рельефа, тип).</param>
    /// <param name="planetRadiusKm">Радиус опорной сферы R, км (&gt; 0).</param>
    /// <param name="site">Посадочная площадка (направление/координаты).</param>
    /// <param name="atmosphere">Профиль атмосферы; <see langword="null"/> — строится из планеты.</param>
    /// <param name="options">Параметры траектории; <see langword="null"/> — по умолчанию.</param>
    /// <param name="ship">Профиль корабля; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус, высота, длительность или доля сближения некорректны.</exception>
    public LandingTrajectory(
        PlanetData planet,
        double planetRadiusKm,
        LandingSite site,
        AtmosphereProfile? atmosphere = null,
        LandingTrajectoryOptions? options = null,
        ShipAtmosphereProfile? ship = null)
    {
        ArgumentNullException.ThrowIfNull(planet);
        if (!double.IsFinite(planetRadiusKm) || planetRadiusKm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(planetRadiusKm), planetRadiusKm, "Радиус планеты должен быть положительным и конечным.");
        }

        LandingTrajectoryOptions settings = NormalizeOptions(options ?? new LandingTrajectoryOptions());
        _planet = planet;
        _planetRadiusKm = planetRadiusKm;
        _atmosphere = (atmosphere ?? AtmosphereProfile.FromPlanet(planet)).Clamped();
        _ship = (ship ?? ShipAtmosphereProfile.Default).Clamped();
        _controls = settings.Controls;
        _siteDirection = NormalizeDirection(site.Direction);
        _startDirection = settings.StartDirection.Length > 1e-9
            ? NormalizeDirection(settings.StartDirection)
            : _siteDirection;
        _altitudeReferenceH0 = settings.StartAltitudeKm;
        _altitudeReferenceDuration = settings.DurationSeconds;
        _duration = settings.DurationSeconds;
        _directionDuration = settings.DurationSeconds * settings.ApproachFraction;
        _isGoAround = false;
        _abortTime = 0.0;
        _climbDuration = 0.0;
        _targetAltitudeKm = 0.0;

        BuildThermalTimeline(out _thermalTimes, out _hullTemperatures, out _hullIntegrities, out _ablatorMasses, out _destroyedFlags);
    }

    private LandingTrajectory(LandingTrajectory source, double abortTimeSeconds, double climbDurationSeconds, double targetAltitudeKm)
    {
        if (!double.IsFinite(abortTimeSeconds) || abortTimeSeconds < 0.0 || abortTimeSeconds >= source._duration)
        {
            throw new ArgumentOutOfRangeException(nameof(abortTimeSeconds), abortTimeSeconds, "Момент ухода на второй круг должен быть в [0, длительность снижения).");
        }

        if (!double.IsFinite(climbDurationSeconds) || climbDurationSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(climbDurationSeconds), climbDurationSeconds, "Длительность набора высоты должна быть положительной и конечной.");
        }

        if (!double.IsFinite(targetAltitudeKm) || targetAltitudeKm < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetAltitudeKm), targetAltitudeKm, "Целевая высота ухода на второй круг должна быть неотрицательной и конечной.");
        }

        _planet = source._planet;
        _planetRadiusKm = source._planetRadiusKm;
        _atmosphere = source._atmosphere;
        _ship = source._ship;
        _controls = source._controls;
        _startDirection = source._startDirection;
        _siteDirection = source._siteDirection;
        _directionDuration = source._directionDuration;
        _altitudeReferenceDuration = source._altitudeReferenceDuration;
        _altitudeReferenceH0 = source._altitudeReferenceH0;
        _isGoAround = true;
        _abortTime = abortTimeSeconds;
        _climbDuration = climbDurationSeconds;
        _targetAltitudeKm = targetAltitudeKm;
        _duration = abortTimeSeconds + climbDurationSeconds;

        BuildThermalTimeline(out _thermalTimes, out _hullTemperatures, out _hullIntegrities, out _ablatorMasses, out _destroyedFlags);
    }

    /// <summary>Профиль атмосферы, используемый траекторией.</summary>
    public AtmosphereProfile Atmosphere => _atmosphere;

    /// <summary>Профиль корабля, используемый траекторией.</summary>
    public ShipAtmosphereProfile Ship => _ship;

    /// <summary>Радиус опорной сферы планеты, км.</summary>
    public double PlanetRadiusKm => _planetRadiusKm;

    /// <summary>Полная длительность траектории (касание или завершение ухода на второй круг), с.</summary>
    public double DurationSeconds => _duration;

    /// <summary>Является ли траектория уходом на второй круг.</summary>
    public bool IsGoAround => _isGoAround;

    /// <summary>Момент прерывания входа (для ухода на второй круг), с.</summary>
    public double AbortTimeSeconds => _abortTime;

    /// <summary>Создаёт траекторию для планеты с радиусом R по умолчанию из <see cref="ScaleModelV2"/>.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="site">Посадочная площадка.</param>
    /// <param name="atmosphere">Профиль атмосферы или <see langword="null"/>.</param>
    /// <param name="options">Параметры траектории или <see langword="null"/>.</param>
    /// <param name="ship">Профиль корабля или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static LandingTrajectory ForPlanet(
        PlanetData planet,
        LandingSite site,
        AtmosphereProfile? atmosphere = null,
        LandingTrajectoryOptions? options = null,
        ShipAtmosphereProfile? ship = null)
    {
        ArgumentNullException.ThrowIfNull(planet);
        double radiusKm = ScaleModelV2.Planet(planet.Type).RadiusKm;
        return new LandingTrajectory(planet, radiusKm, site, atmosphere, options, ship);
    }

    /// <summary>
    /// Сэмплирует непрерывное состояние траектории в момент <paramref name="timeSeconds"/>
    /// (время клампится в [0, <see cref="DurationSeconds"/>]).
    /// </summary>
    /// <param name="timeSeconds">Время от начала, с.</param>
    /// <returns>Полное состояние снижения с высотой над рельефом, нагрузками, теплом и координатами.</returns>
    public SeamlessLandingState Sample(double timeSeconds)
    {
        double clamped = double.IsFinite(timeSeconds) ? Math.Clamp(timeSeconds, 0.0, _duration) : 0.0;
        Kinematics kin = ComputeKinematics(clamped);
        AtmosphericEntrySample entry = AtmosphericEntryModel.Sample(
            _atmosphere,
            _ship,
            kin.ReferenceAltitudeKm,
            kin.SpeedKmPerSec,
            kin.FlightPathAngleDeg);
        ThermalSample thermal = SampleThermal(clamped);
        return new SeamlessLandingState
        {
            TimeSeconds = clamped,
            Phase = PhaseAt(clamped, kin),
            IsGoAround = _isGoAround,
            AltitudeKm = kin.AltitudeAboveTerrainKm,
            CenterRadiusKm = kin.CenterRadiusKm,
            TerrainElevationKm = kin.TerrainElevationKm,
            SurfaceRadiusKm = kin.SurfaceRadiusKm,
            Direction = kin.Direction,
            LatitudeDeg = kin.LatitudeDeg,
            LongitudeDeg = kin.LongitudeDeg,
            SpeedKmPerSec = kin.SpeedKmPerSec,
            VerticalSpeedKmPerSec = kin.VerticalSpeedDownKmPerSec,
            HorizontalSpeedKmPerSec = kin.HorizontalSpeedKmPerSec,
            FlightPathAngleDeg = kin.FlightPathAngleDeg,
            DensityKgM3 = entry.DensityKgM3,
            PressureKPa = entry.PressureKPa,
            TemperatureK = entry.TemperatureK,
            Layer = entry.Layer,
            InAtmosphere = entry.InAtmosphere,
            DynamicPressureKPa = entry.DynamicPressureKPa,
            HeatFluxWPerM2 = entry.HeatFluxWPerM2,
            DecelerationMps2 = entry.DecelerationMps2,
            GForce = entry.GForce,
            Turbulence01 = entry.Turbulence01,
            PlasmaGlow01 = entry.PlasmaGlow01,
            HullTemperatureK = thermal.HullTemperatureK,
            HullIntegrity01 = thermal.HullIntegrity01,
            AblatorMassKg = thermal.AblatorMassKg,
            IsDestroyed = thermal.IsDestroyed,
        };
    }

    /// <summary>
    /// Строит новый уход на второй круг: до <paramref name="abortTimeSeconds"/> траектория совпадает
    /// с текущей, затем плавно (C¹ по высоте) набирает <paramref name="targetAltitudeKm"/>.
    /// </summary>
    /// <param name="abortTimeSeconds">Момент прерывания входа, с (в [0, DurationSeconds)).</param>
    /// <param name="climbDurationSeconds">Длительность набора высоты, с (&gt; 0).</param>
    /// <param name="targetAltitudeKm">Целевая высота над рельефом, км (≥ 0).</param>
    /// <returns>Новая траектория ухода на второй круг.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры вне допустимых пределов или траектория уже является уходом.</exception>
    public LandingTrajectory CreateGoAround(
        double abortTimeSeconds,
        double climbDurationSeconds = 16.0,
        double targetAltitudeKm = 110.0)
    {
        if (_isGoAround)
        {
            throw new InvalidOperationException("Уход на второй круг уже сформирован для этой траектории.");
        }

        return new LandingTrajectory(this, abortTimeSeconds, climbDurationSeconds, targetAltitudeKm);
    }

    private void BuildThermalTimeline(
        out double[] times,
        out double[] temperatures,
        out double[] integrities,
        out double[] ablators,
        out bool[] destroyed)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(_duration / ThermalStepSeconds));
        times = new double[steps + 1];
        temperatures = new double[steps + 1];
        integrities = new double[steps + 1];
        ablators = new double[steps + 1];
        destroyed = new bool[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            times[i] = Math.Min(i * ThermalStepSeconds, _duration);
        }

        times[steps] = _duration;
        PlanetHazardState state = PlanetHazardState.Initial(_ship);
        temperatures[0] = state.HullTemperatureK;
        integrities[0] = state.HullIntegrity01;
        ablators[0] = state.AblatorMassKg;
        destroyed[0] = state.IsDestroyed;
        for (int i = 0; i < steps; i++)
        {
            double dt = times[i + 1] - times[i];
            if (dt <= 0.0)
            {
                temperatures[i + 1] = state.HullTemperatureK;
                integrities[i + 1] = state.HullIntegrity01;
                ablators[i + 1] = state.AblatorMassKg;
                destroyed[i + 1] = state.IsDestroyed;
                continue;
            }

            Kinematics kin = ComputeKinematics(times[i]);
            AtmosphericEntrySample entry = AtmosphericEntryModel.Sample(
                _atmosphere,
                _ship,
                kin.ReferenceAltitudeKm,
                kin.SpeedKmPerSec,
                kin.FlightPathAngleDeg);
            PlanetHazardStep step = PlanetHazardModel.StepWithEntry(
                _atmosphere,
                _ship,
                state,
                dt,
                kin.ReferenceAltitudeKm,
                _controls,
                entry);
            state = step.State;
            temperatures[i + 1] = state.HullTemperatureK;
            integrities[i + 1] = state.HullIntegrity01;
            ablators[i + 1] = state.AblatorMassKg;
            destroyed[i + 1] = state.IsDestroyed;
        }
    }

    private ThermalSample SampleThermal(double timeSeconds)
    {
        int count = _thermalTimes.Length;
        if (count == 0 || timeSeconds <= 0.0)
        {
            return new ThermalSample(_hullTemperatures[0], _hullIntegrities[0], _ablatorMasses[0], _destroyedFlags[0]);
        }

        if (timeSeconds >= _duration)
        {
            int last = count - 1;
            return new ThermalSample(_hullTemperatures[last], _hullIntegrities[last], _ablatorMasses[last], _destroyedFlags[last]);
        }

        int low = 0;
        int high = count - 1;
        while (high - low > 1)
        {
            int mid = (low + high) / 2;
            if (_thermalTimes[mid] <= timeSeconds)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        double span = _thermalTimes[high] - _thermalTimes[low];
        double frac = span > 0.0 ? Math.Clamp((timeSeconds - _thermalTimes[low]) / span, 0.0, 1.0) : 0.0;
        double temperature = AtmosphereMath.Lerp(_hullTemperatures[low], _hullTemperatures[high], frac);
        double integrity = AtmosphereMath.Lerp(_hullIntegrities[low], _hullIntegrities[high], frac);
        double ablator = AtmosphereMath.Lerp(_ablatorMasses[low], _ablatorMasses[high], frac);
        bool destroyed = _destroyedFlags[low] || (_destroyedFlags[high] && frac >= 1.0) || integrity <= 1e-12;
        return new ThermalSample(temperature, integrity, ablator, destroyed);
    }

    private Kinematics ComputeKinematics(double t)
    {
        DirectionAt(t, out Vector3D direction, out Vector3D directionDerivative);
        AltitudeAt(t, out double altitudeAboveTerrain, out double altitudeDerivative);

        SurfacePoint surface = SurfaceGeometry.Resolve(_planet, _planetRadiusKm, direction);
        double centerRadius = surface.SurfaceRadiusKm + altitudeAboveTerrain;
        double verticalDown = -altitudeDerivative;
        double lateral = directionDerivative.Length * centerRadius;
        double speed = Math.Sqrt((verticalDown * verticalDown) + (lateral * lateral));
        double angle = speed > 1e-12
            ? Math.Atan2(verticalDown, lateral) * (180.0 / Math.PI)
            : 0.0;
        double referenceAltitude = altitudeAboveTerrain + (_atmosphere.HasSolidSurface ? surface.TerrainElevationKm : 0.0);
        return new Kinematics(
            direction,
            surface.LatitudeDeg,
            surface.LongitudeDeg,
            surface.TerrainElevationKm,
            surface.SurfaceRadiusKm,
            altitudeAboveTerrain,
            referenceAltitude,
            centerRadius,
            speed,
            verticalDown,
            lateral,
            angle);
    }

    private void DirectionAt(double t, out Vector3D direction, out Vector3D derivative)
    {
        Vector3D difference = _siteDirection - _startDirection;
        if (_directionDuration <= 1e-12 || difference.Length <= 1e-12)
        {
            direction = _siteDirection;
            derivative = Vector3D.Zero;
            return;
        }

        double clamped = Math.Max(0.0, t);
        double u = Math.Clamp(clamped / _directionDuration, 0.0, 1.0);
        double s = AtmosphereMath.SmoothStep01(u);
        double dsdt = clamped >= _directionDuration
            ? 0.0
            : AtmosphereMath.SmoothStep01Derivative(u) / _directionDuration;
        Vector3D blended = (_startDirection * (1.0 - s)) + (_siteDirection * s);
        double length = blended.Length;
        if (length <= 1e-9)
        {
            direction = _siteDirection;
            derivative = Vector3D.Zero;
            return;
        }

        direction = blended * (1.0 / length);
        double projection = Vector3D.Dot(direction, difference);
        derivative = (difference - (direction * projection)) * (dsdt / length);
    }

    private void AltitudeAt(double t, out double altitude, out double derivative)
    {
        double clamped = Math.Max(0.0, t);
        if (!_isGoAround || clamped <= _abortTime)
        {
            double s = Math.Clamp(clamped / _altitudeReferenceDuration, 0.0, 1.0);
            altitude = _altitudeReferenceH0 * (1.0 - AtmosphereMath.SmoothStep01(s));
            derivative = -_altitudeReferenceH0 * AtmosphereMath.SmoothStep01Derivative(s) / _altitudeReferenceDuration;
            if (clamped >= _altitudeReferenceDuration)
            {
                derivative = 0.0;
            }

            return;
        }

        double abortS = Math.Clamp(_abortTime / _altitudeReferenceDuration, 0.0, 1.0);
        double abortAltitude = _altitudeReferenceH0 * (1.0 - AtmosphereMath.SmoothStep01(abortS));
        double abortDerivative = -_altitudeReferenceH0 * AtmosphereMath.SmoothStep01Derivative(abortS) / _altitudeReferenceDuration;
        double u = Math.Clamp((clamped - _abortTime) / _climbDuration, 0.0, 1.0);
        double m0 = abortDerivative * _climbDuration;
        altitude = AtmosphereMath.Hermite(abortAltitude, m0, _targetAltitudeKm, 0.0, u);
        derivative = AtmosphereMath.HermiteDerivative(abortAltitude, m0, _targetAltitudeKm, 0.0, u) / _climbDuration;
        if (clamped >= _duration)
        {
            derivative = 0.0;
        }
    }

    private SeamlessFlightPhase PhaseAt(double t, Kinematics kin)
    {
        if (_isGoAround)
        {
            if (t < _abortTime)
            {
                return LandingPhaseAt(t, kin);
            }

            if (t >= _duration - 1e-9)
            {
                return kin.ReferenceAltitudeKm > _atmosphere.TopAltitudeKm
                    ? SeamlessFlightPhase.Orbital
                    : SeamlessFlightPhase.GoAround;
            }

            return SeamlessFlightPhase.GoAround;
        }

        return LandingPhaseAt(t, kin);
    }

    private SeamlessFlightPhase LandingPhaseAt(double t, Kinematics kin)
    {
        if (t >= _duration - 1e-9 && kin.AltitudeAboveTerrainKm <= 1e-9)
        {
            return SeamlessFlightPhase.Landed;
        }

        if (kin.AltitudeAboveTerrainKm <= TouchdownAltitudeKm)
        {
            return SeamlessFlightPhase.Touchdown;
        }

        if (kin.AltitudeAboveTerrainKm <= ApproachAltitudeKm)
        {
            return SeamlessFlightPhase.Approach;
        }

        if (_atmosphere.HasAtmosphere)
        {
            if (kin.ReferenceAltitudeKm > _atmosphere.TopAltitudeKm)
            {
                return SeamlessFlightPhase.Orbital;
            }

            if (kin.ReferenceAltitudeKm <= _atmosphere.TroposphereTopKm)
            {
                return SeamlessFlightPhase.Descent;
            }

            return SeamlessFlightPhase.Entry;
        }

        return kin.AltitudeAboveTerrainKm > AirlessDescentStartKm
            ? SeamlessFlightPhase.Orbital
            : SeamlessFlightPhase.Descent;
    }

    private static LandingTrajectoryOptions NormalizeOptions(LandingTrajectoryOptions options)
    {
        double altitude = double.IsFinite(options.StartAltitudeKm) ? Math.Max(0.0, options.StartAltitudeKm) : 0.0;
        double duration = double.IsFinite(options.DurationSeconds) ? options.DurationSeconds : 90.0;
        if (duration <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), duration, "Длительность траектории должна быть положительной.");
        }

        double fraction = double.IsFinite(options.ApproachFraction) ? Math.Clamp(options.ApproachFraction, 0.0, 1.0) : 0.25;
        double climb = double.IsFinite(options.GoAroundClimbDurationSeconds) && options.GoAroundClimbDurationSeconds > 0.0
            ? options.GoAroundClimbDurationSeconds
            : 16.0;
        return options with
        {
            StartAltitudeKm = altitude,
            DurationSeconds = duration,
            ApproachFraction = fraction,
            GoAroundClimbDurationSeconds = climb,
        };
    }

    private static Vector3D NormalizeDirection(Vector3D direction)
    {
        double length = direction.Length;
        return length > 1e-9 && double.IsFinite(length)
            ? direction * (1.0 / length)
            : new Vector3D(0.0, 0.0, 1.0);
    }

    private readonly record struct ThermalSample(
        double HullTemperatureK,
        double HullIntegrity01,
        double AblatorMassKg,
        bool IsDestroyed);

    private readonly record struct Kinematics(
        Vector3D Direction,
        double LatitudeDeg,
        double LongitudeDeg,
        double TerrainElevationKm,
        double SurfaceRadiusKm,
        double AltitudeAboveTerrainKm,
        double ReferenceAltitudeKm,
        double CenterRadiusKm,
        double SpeedKmPerSec,
        double VerticalSpeedDownKmPerSec,
        double HorizontalSpeedKmPerSec,
        double FlightPathAngleDeg);
}
