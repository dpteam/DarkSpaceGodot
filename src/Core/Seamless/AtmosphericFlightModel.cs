using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Настоящий полёт в атмосфере одной сцены: управляемый спуск от коридора входа до касания,
/// посадка в выбранной точке, уход на второй круг и взлёт обратно — без смены сцен, шторок и
/// телепортов. Детерминированная чистая модель (без движка и реального времени).
/// </summary>
/// <remarks>
/// <para>
/// <b>Физика.</b> Второй закон Ньютона в планетоцентрических координатах:
/// <c>a = g + тяга·F + аэродинамическое торможение + подъёмная сила + порывы</c>.
/// Гравитация — сферическая от <see cref="AtmosphereProfile.SurfaceGravityMps2"/>
/// (<c>μ = g₀·R²</c>, один источник истины с профилем планеты). Нагрузки входа (плотность,
/// скоростной напор, тепловой поток, торможение, турбулентность, плазма) берутся из
/// <see cref="AtmosphericEntryModel"/>, тепло/абляция/целостность — из
/// <see cref="PlanetHazardModel"/>. Высота над рельефом — через
/// <see cref="PlanetTerrain.ElevationKm"/>, поэтому «касание» — реальный грунт, а не опорная сфера.
/// </para>
/// <para>
/// <b>Детерминизм.</b> Интегратор — полушаговый Эйлер с фиксированным шагом
/// <see cref="FixedStepSeconds"/>; турбулентность — гладкий value-noise от производного сида
/// <see cref="AtmosphericFlightSetup.Seed"/> и номера шага (SplitMix64, без ГПСЧ, без времени
/// реального мира). Два прогона с одними входами дают побитово одинаковое состояние.
/// </para>
/// <para>
/// <b>Бесшовность.</b> Модель живёт в планетоцентрических километрах той же системы, что и
/// симуляция, и отдаёт <see cref="AtmosphericFlightState"/> с непрерывными высотой, скоростью,
/// углами, нагревом и координатами площадки; фаза — только подсказка. Ни одна фаза (вход, заход,
/// выравнивание, касание, второй круг, взлёт) не телепортирует состояние — это проверяют тесты
/// непрерывности. Дальность земли/LOD — из <see cref="SeamlessTerrainLodPolicy"/> по высоте.
/// </para>
/// <para>
/// <b>Границы Phase 1B.</b> Расход топлива, повреждения от столкновения с рельефом на скорости
/// (кроме разрушения корпуса), стыковка с наземными объектами и по-чанковый стриминг меша — Phase 1C.
/// </para>
/// </remarks>
public sealed class AtmosphericFlightModel
{
    /// <summary>Фиксированный шаг интегрирования, с (120 Гц).</summary>
    public const double FixedStepSeconds = 1.0 / 120.0;

    /// <summary>Максимум подшагов за одно <see cref="Advance"/> (защита от «спирали смерти»).</summary>
    public const int MaxSubStepsPerAdvance = 12;

    /// <summary>Высота, ниже которой считается, что корабль стоит на грунте, км.</summary>
    public const double GroundClearanceKm = 0.0005;

    /// <summary>Скорость, ниже которой корабль на грунте считается стоящим, м/с.</summary>
    public const double LandedSpeedMps = 0.6;

    /// <summary>Скорость набора высоты, которую держит ассистент второго круга, м/с.</summary>
    public const double GoAroundClimbRateMps = 35.0;

    /// <summary>Тяга, которую держит ассистент второго круга [0, 1].</summary>
    public const double GoAroundThrottleFloor = 0.92;

    /// <summary>
    /// Наклон носа при ассистенте второго круга, градусы (вверх). Большой угол — потому что подъёмная
    /// сила в модели вспомогательная: набор высоты обеспечивает вектор тяги, как у ракетоплана.
    /// </summary>
    public const double GoAroundPitchDegrees = 70.0;

    /// <summary>Тангаж, с которого ручка тангажа начинает терять власть (fly-by-wire), градусы.</summary>
    public const double PitchSoftLimitDegrees = 65.0;

    /// <summary>Тангаж, за которым ручка тангажа почти не вращает корабль, градусы.</summary>
    public const double PitchHardLimitDegrees = 88.0;

    private const double DegreesToRadians = Math.PI / 180.0;
    private const double RadiansToDegrees = 180.0 / Math.PI;
    private static readonly SeamlessTerrainLodPolicy DefaultTerrainLod = SeamlessTerrainLodPolicy.Default;

    private readonly AtmosphericFlightSetup _setup;
    private readonly PlanetData _planet;
    private readonly double _planetRadiusKm;
    private readonly AtmosphereProfile _atmosphere;
    private readonly ShipAtmosphereProfile _ship;
    private readonly double _muSi;
    private readonly double _thrustAccelMps2;
    private readonly double _surfaceGravityMps2;
    private readonly SeamlessTerrainLodPolicy _terrainLod;
    private readonly Vector3D _siteUp;
    private readonly Vector3D _siteEast;
    private readonly Vector3D _siteNorth;
    private readonly Vector3D _sitePositionKm;

    private Vector3D _positionKm;
    private Vector3D _velocityMps;
    private Quaternion _orientation;
    private PlanetHazardState _hazard;
    private double _time;
    private long _steps;
    private bool _onGround;
    private bool _destroyed;
    private bool _goAround;
    private double _goAroundTargetKm;
    private double _touchdownSpeedMps;
    private double _buffetUp;
    private double _buffetRight;
    private double _accumulator;
    private double _lastThrottle;
    private double _lastAirbrake;

    /// <summary>
    /// Создаёт сессию полёта в атмосфере и ставит корабль на стартовую высоту по направлению площадки.
    /// </summary>
    /// <param name="setup">Планета, площадка, стартовое состояние и тюнинг.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="setup"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус планеты или стартовые параметры некорректны.</exception>
    public AtmosphericFlightModel(AtmosphericFlightSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        _setup = setup;
        _planet = setup.Planet ?? throw new ArgumentNullException(nameof(setup), "Планета обязательна для атмосферного полёта.");
        _planetRadiusKm = setup.ResolvedPlanetRadiusKm();
        if (!double.IsFinite(_planetRadiusKm) || _planetRadiusKm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(setup), _planetRadiusKm, "Радиус планеты должен быть положительным и конечным.");
        }

        if (!double.IsFinite(setup.StartAltitudeKm) || setup.StartAltitudeKm < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(setup), setup.StartAltitudeKm, "Стартовая высота должна быть неотрицательной.");
        }

        _atmosphere = setup.ResolvedAtmosphere();
        _ship = setup.ResolvedShip();
        _surfaceGravityMps2 = _atmosphere.SurfaceGravityMps2;
        double radiusM = _planetRadiusKm * 1000.0;
        _muSi = _surfaceGravityMps2 * radiusM * radiusM;
        _thrustAccelMps2 = setup.ResolvedMaxThrustAccelMps2();
        _terrainLod = DefaultTerrainLod;

        _siteUp = NormalizeOr(setup.Site.Direction, new Vector3D(0.0, 0.0, 1.0));
        _siteEast = HorizontalBasisEast(_siteUp);
        _siteNorth = NormalizeOr(Vector3D.Cross(_siteUp, _siteEast), new Vector3D(0.0, 1.0, 0.0));
        _sitePositionKm = _siteUp * (_planetRadiusKm + Math.Max(0.0, setup.Site.ElevationKm));

        double elevation = Math.Max(0.0, PlanetTerrain.ElevationKm(_planet, _siteUp));
        _positionKm = _siteUp * (_planetRadiusKm + elevation + setup.StartAltitudeKm);

        double headingDeg = double.IsFinite(setup.StartHeadingDeg) ? setup.StartHeadingDeg : setup.Site.HeadingDeg;
        Vector3D headingDir = HeadingDirection(_siteUp, headingDeg);
        double horizontal = Math.Max(0.0, Finite(setup.StartHorizontalSpeedMps));
        double vertical = Math.Max(0.0, Finite(setup.StartVerticalSpeedMps));
        _velocityMps = (headingDir * horizontal) - (_siteUp * vertical);
        _orientation = OrientationFromVelocity(_velocityMps, _siteUp, headingDir);
        _hazard = PlanetHazardState.Initial(_ship);
        _touchdownSpeedMps = 0.0;
    }

    /// <summary>Параметры сессии.</summary>
    public AtmosphericFlightSetup Setup => _setup;

    /// <summary>Профиль атмосферы, по которому считаются нагрузки.</summary>
    public AtmosphereProfile Atmosphere => _atmosphere;

    /// <summary>Профиль корабля (масса, парусность, теплозащита).</summary>
    public ShipAtmosphereProfile Ship => _ship;

    /// <summary>Радиус опорной сферы планеты, км.</summary>
    public double PlanetRadiusKm => _planetRadiusKm;

    /// <summary>Время полёта от начала сессии, с.</summary>
    public double TimeSeconds => _time;

    /// <summary>Число выполненных фиксированных шагов.</summary>
    public long Steps => _steps;

    /// <summary>Сессия закончена (посадка выполнена или корпус разрушен).</summary>
    public bool IsFinished => _destroyed || (_onGround && HorizontalSpeedMps < LandedSpeedMps && VerticalSpeedMps < LandedSpeedMps);

    /// <summary>Активен уход на второй круг.</summary>
    public bool IsGoAround => _goAround;

    /// <summary>Текущее состояние полёта для представления/HUD/тестов.</summary>
    public AtmosphericFlightState State
    {
        get
        {
            Vector3D up = NormalizeOr(_positionKm, _siteUp);
            double radiusKm = _positionKm.Length;
            double terrainKm = SafeElevationKm(up);
            double surfaceRadiusKm = _planetRadiusKm + terrainKm;
            double altitudeKm = radiusKm - surfaceRadiusKm;
            double speedMps = _velocityMps.Length;
            double verticalDownMps = -Vector3D.Dot(_velocityMps, up);
            double horizontalMps = Math.Sqrt(Math.Max(0.0, (speedMps * speedMps) - (verticalDownMps * verticalDownMps)));
            double gammaDeg = speedMps > 1e-6
                ? Math.Asin(Math.Clamp(verticalDownMps / speedMps, -1.0, 1.0)) * RadiansToDegrees
                : 0.0;

            Vector3D forward = _orientation.Rotate(ShipAxes.Forward);
            Vector3D shipUp = _orientation.Rotate(ShipAxes.Up);
            Vector3D right = _orientation.Rotate(ShipAxes.Right);
            double pitchDeg = Math.Asin(Math.Clamp(Vector3D.Dot(forward, up), -1.0, 1.0)) * RadiansToDegrees;
            double bankDeg = Math.Atan2(-Vector3D.Dot(up, right), Vector3D.Dot(up, shipUp)) * RadiansToDegrees;
            double headingDeg = HeadingDegrees(forward, up);

            AtmosphericEntrySample entry = AtmosphericEntryModel.Sample(
                _atmosphere,
                _ship,
                altitudeKm,
                speedMps / 1000.0,
                gammaDeg);
            SeamlessTerrainLodSample lod = EvaluateTerrainLod(altitudeKm);
            AtmosphericFlightPhase phase = ComputePhase(altitudeKm, verticalDownMps, horizontalMps, speedMps);

            Vector3D offset = _positionKm - _sitePositionKm;
            return new AtmosphericFlightState
            {
                TimeSeconds = _time,
                Steps = _steps,
                Phase = phase,
                PositionKm = _positionKm,
                Direction = up,
                Forward = forward,
                ShipUp = shipUp,
                AltitudeKm = altitudeKm,
                TerrainElevationKm = terrainKm,
                SurfaceRadiusKm = surfaceRadiusKm,
                CenterRadiusKm = radiusKm,
                LatitudeDeg = Math.Asin(Math.Clamp(up.Z, -1.0, 1.0)) * RadiansToDegrees,
                LongitudeDeg = Math.Atan2(up.Y, up.X) * RadiansToDegrees,
                EastKm = Vector3D.Dot(offset, _siteEast),
                NorthKm = Vector3D.Dot(offset, _siteNorth),
                DistanceToSiteKm = Math.Sqrt(
                    Square(Vector3D.Dot(offset, _siteEast)) + Square(Vector3D.Dot(offset, _siteNorth))),
                SpeedKmPerSec = speedMps / 1000.0,
                SpeedMps = speedMps,
                VerticalSpeedMps = verticalDownMps,
                HorizontalSpeedMps = horizontalMps,
                FlightPathAngleDeg = gammaDeg,
                PitchDeg = pitchDeg,
                BankDeg = bankDeg,
                HeadingDeg = headingDeg,
                DensityKgM3 = entry.DensityKgM3,
                PressureKPa = entry.PressureKPa,
                TemperatureK = entry.TemperatureK,
                Layer = entry.Layer,
                InAtmosphere = entry.InAtmosphere,
                DynamicPressureKPa = entry.DynamicPressureKPa,
                HeatFluxWPerM2 = entry.HeatFluxWPerM2,
                DecelerationMps2 = entry.DecelerationMps2,
                GForce = GForceFor(entry),
                Turbulence01 = entry.Turbulence01,
                PlasmaGlow01 = entry.PlasmaGlow01,
                HullTemperatureK = _hazard.HullTemperatureK,
                HullIntegrity01 = _hazard.HullIntegrity01,
                AblatorMassKg = _hazard.AblatorMassKg,
                IsOverheated = entry.IsOverheating,
                IsDestroyed = _destroyed,
                OnGround = _onGround,
                IsGoAround = _goAround,
                GoAroundTargetKm = _goAroundTargetKm,
                Throttle01 = _lastThrottle,
                Airbrake01 = _lastAirbrake,
                BuffetUp = _buffetUp,
                BuffetRight = _buffetRight,
                TouchdownSpeedMps = _touchdownSpeedMps,
                TerrainVisibleRadiusKm = lod.Visible ? lod.DistanceKm : 0.0,
                TerrainLodBand = lod.BandIndex,
                TerrainLodBandCount = lod.BandCount,
                TerrainDetail01 = lod.Detail,
                TerrainChunkCount = lod.ChunkCount,
            };
        }
    }

    /// <summary>
    /// Продвигает полёт на <paramref name="deltaSeconds"/> фиксированными шагами
    /// (остаток переносится на следующий вызов, поэтому шаг интегрирования не зависит от FPS).
    /// </summary>
    /// <param name="controls">Органы управления; значения клампятся.</param>
    /// <param name="deltaSeconds">Шаг кадра, с (неконечный/отрицательный игнорируется).</param>
    /// <returns>Число выполненных фиксированных шагов.</returns>
    public int Advance(AtmosphericFlightControls controls, double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return 0;
        }

        _accumulator += deltaSeconds;
        int steps = 0;
        while (_accumulator >= FixedStepSeconds && steps < MaxSubStepsPerAdvance)
        {
            Step(controls);
            _accumulator -= FixedStepSeconds;
            steps++;
        }

        if (_accumulator > FixedStepSeconds * MaxSubStepsPerAdvance)
        {
            // Хитч длиннее бюджета: теряем задолженность, но не летим телепортом.
            _accumulator %= FixedStepSeconds;
        }

        return steps;
    }

    /// <summary>Один фиксированный шаг интегрирования (детерминированный).</summary>
    /// <param name="controls">Органы управления.</param>
    public void Step(AtmosphericFlightControls controls)
    {
        AtmosphericFlightControls c = controls.Clamped();
        _lastThrottle = c.Throttle;
        _lastAirbrake = c.Airbrake;
        if (_destroyed)
        {
            _time += FixedStepSeconds;
            _steps++;
            return;
        }

        Vector3D up = NormalizeOr(_positionKm, _siteUp);
        double radiusKm = _positionKm.Length;
        double terrainKm = SafeElevationKm(up);
        double altitudeKm = radiusKm - (_planetRadiusKm + terrainKm);

        // 1. Ориентация: ввод + ассистенты (выравнивание крыльев, второй круг).
        UpdateAttitude(c, up, altitudeKm);

        // 2. Параметры потока и нагрузки входа на текущем шаге.
        double speedMps = _velocityMps.Length;
        double verticalDownMps = -Vector3D.Dot(_velocityMps, up);
        double gammaDeg = speedMps > 1e-6
            ? Math.Asin(Math.Clamp(verticalDownMps / speedMps, -1.0, 1.0)) * RadiansToDegrees
            : 0.0;
        AtmosphericEntrySample entry = AtmosphericEntryModel.Sample(
            _atmosphere,
            _ship,
            altitudeKm,
            speedMps / 1000.0,
            gammaDeg);

        Vector3D forward = _orientation.Rotate(ShipAxes.Forward);
        Vector3D shipUp = _orientation.Rotate(ShipAxes.Up);
        Vector3D right = _orientation.Rotate(ShipAxes.Right);

        // 3. Силы.
        double gravity = _muSi / Square(radiusKm * 1000.0);
        Vector3D accel = up * -gravity;
        double throttle = _goAround ? Math.Max(c.Throttle, GoAroundThrottleFloor) : c.Throttle;
        accel += forward * (_thrustAccelMps2 * throttle);

        if (speedMps > 1e-6)
        {
            // Аэродинамическое торможение: величина из единой модели входа, направление — против потока.
            double drag = entry.DecelerationMps2 * (1.0 + (_setup.AirbrakeDragFactor * c.Airbrake));
            accel += (_velocityMps * (-drag / speedMps));
        }

        if (_setup.LiftCoefficient > 0.0 && _atmosphere.HasAtmosphere && entry.DynamicPressureKPa > 0.0)
        {
            // Подъёмная сила вдоль «верха» корабля — позволяет выйти из пикирования и планировать.
            double liftAccel = entry.DynamicPressureKPa * 1000.0 * _setup.LiftAreaM2 * _setup.LiftCoefficient
                / Math.Max(1.0, _ship.HullMassKg);
            double liftCap = _setup.MaxLiftAccelG * 9.80665;
            accel += shipUp * Math.Clamp(liftAccel, 0.0, liftCap);
        }

        // 4. Порывы: гладкий детерминированный шум от производного сида, амплитуда — из турбулентности.
        double turbulence = entry.Turbulence01;
        if (turbulence > 1e-6 && _setup.TurbulenceAccelMps2 > 0.0)
        {
            double n1 = SmoothNoise(_setup.Seed ^ 0xA24BAED4963EE407UL, _time, 0.7);
            double n2 = SmoothNoise(_setup.Seed ^ 0x9FB21C651E98DF25UL, _time, 0.9);
            double n3 = SmoothNoise(_setup.Seed ^ 0xC13FA9A902A6328FUL, _time, 1.3);
            _buffetRight = n1 * turbulence;
            _buffetUp = n2 * turbulence;
            accel += (right * (_buffetRight * _setup.TurbulenceAccelMps2))
                + (shipUp * (_buffetUp * _setup.TurbulenceAccelMps2))
                + (forward * (n3 * turbulence * _setup.TurbulenceAccelMps2 * 0.35));
        }
        else
        {
            _buffetRight = 0.0;
            _buffetUp = 0.0;
        }

        // 5. Полушаговый Эйлер: скорость, затем позиция (км).
        _velocityMps += accel * FixedStepSeconds;
        _positionKm += _velocityMps * (FixedStepSeconds / 1000.0);

                ResolveGroundContact(up);

        // 6. Тепло/абляция/целостность — та же модель, что и у остального входа в атмосферу.
        Vector3D upAfter = NormalizeOr(_positionKm, up);
        double altitudeAfter = _positionKm.Length - (_planetRadiusKm + SafeElevationKm(upAfter));
        double speedAfter = _velocityMps.Length;
        double gammaAfter = speedAfter > 1e-6
            ? Math.Asin(Math.Clamp(-Vector3D.Dot(_velocityMps, upAfter) / speedAfter, -1.0, 1.0)) * RadiansToDegrees
            : 0.0;
        AtmosphericEntrySample entryAfter = AtmosphericEntryModel.Sample(
            _atmosphere,
            _ship,
            altitudeAfter,
            speedAfter / 1000.0,
            gammaAfter);
        PlanetHazardStep thermal = PlanetHazardModel.StepWithEntry(
            _atmosphere,
            _ship,
            _hazard,
            FixedStepSeconds,
            Math.Max(0.0, altitudeAfter),
            EnvironmentalControls.None,
            entryAfter);
        _hazard = thermal.State;
        if (_hazard.IsDestroyed || _hazard.HullIntegrity01 <= 0.0)
        {
            _destroyed = true;
        }


        // Второй круг завершается сам, как только набрана целевая высота.
        if (_goAround && altitudeAfter >= _goAroundTargetKm && !_destroyed)
        {
            _goAround = false;
        }

        _time += FixedStepSeconds;
        _steps++;
    }

    /// <summary>
    /// Включает уход на второй круг: ассистент держит тангаж вверх и тягу, пока не набрана
    /// <paramref name="targetAltitudeKm"/>; игрок может продолжить полёт сразу после.
    /// </summary>
    /// <param name="targetAltitudeKm">Целевая высота над рельефом, км (≤ 0 — из настроек сессии).</param>
    /// <returns><see langword="true"/>, если манёвр принят.</returns>
    public bool RequestGoAround(double targetAltitudeKm = 0.0)
    {
        if (_destroyed)
        {
            return false;
        }

        double currentAltitude = _positionKm.Length - (_planetRadiusKm + SafeElevationKm(NormalizeOr(_positionKm, _siteUp)));
        double target = double.IsFinite(targetAltitudeKm) && targetAltitudeKm > 0.0
            ? targetAltitudeKm
            : _setup.GoAroundAltitudeKm;
        _goAroundTargetKm = Math.Max(target, currentAltitude + 0.25);
        _goAround = true;
        return true;
    }

    /// <summary>Отменяет уход на второй круг (игрок берёт управление на себя).</summary>
    public void CancelGoAround() => _goAround = false;

    /// <summary>Горизонтальная скорость, км/с (для HUD/тестов).</summary>
    public double HorizontalSpeedMps
    {
        get
        {
            Vector3D up = NormalizeOr(_positionKm, _siteUp);
            double vertical = Vector3D.Dot(_velocityMps, up);
            double total = _velocityMps.Length;
            return Math.Sqrt(Math.Max(0.0, (total * total) - (vertical * vertical)));
        }
    }

    /// <summary>Вертикальная скорость (положительная — снижение), м/с.</summary>
    public double VerticalSpeedMps
    {
        get
        {
            Vector3D up = NormalizeOr(_positionKm, _siteUp);
            return -Vector3D.Dot(_velocityMps, up);
        }
    }

    private void UpdateAttitude(AtmosphericFlightControls c, Vector3D up, double altitudeKm)
    {
        Vector3D right = _orientation.Rotate(ShipAxes.Right);
        Vector3D shipUp = _orientation.Rotate(ShipAxes.Up);
        Vector3D forward = _orientation.Rotate(ShipAxes.Forward);

        double pitchRate = c.Pitch * _setup.MaxPitchRateDegPerSec * DegreesToRadians;
        double yawRate = c.Yaw * _setup.MaxYawRateDegPerSec * DegreesToRadians;
        double rollRate = c.Roll * _setup.MaxRollRateDegPerSec * DegreesToRadians;

        // Fly-by-wire ограничитель тангажа: у самой вертикали (и ниже) ручка теряет власть, поэтому
        // зажатый тангаж не переворачивает корабль «на спину» через 90°. Вывести нос обратно можно
        // с полной скоростью — ограничитель мешает только уходить дальше за предел.
        double pitchNow = Math.Asin(Math.Clamp(Vector3D.Dot(forward, up), -1.0, 1.0)) * RadiansToDegrees;
        if (Math.Abs(pitchNow) > PitchSoftLimitDegrees)
        {
            double excess = Math.Clamp(
                (Math.Abs(pitchNow) - PitchSoftLimitDegrees) / (PitchHardLimitDegrees - PitchSoftLimitDegrees),
                0.0,
                1.0);
            bool pushingFurther = Math.Abs(c.Pitch) > 1e-6 && Math.Sign(c.Pitch) == Math.Sign(pitchNow);
            double authority = pushingFurther ? Math.Clamp(1.0 - excess, 0.12, 1.0) : 1.0;
            pitchRate *= authority;
        }

        // Знаки — по контракту RotateCommand симуляции: +тангаж — нос вверх, +рыскание — влево,
        // +крен — крен вправо. Оси: тангаж вокруг «право», рыскание вокруг «верх» корабля, крен вокруг
        // носа; в базисе (Right +X, Up +Z, Forward −Y) это даёт минус у тангажа и крена.
        Vector3D omega = (right * -pitchRate) + (shipUp * yawRate) + (forward * -rollRate);

        // Выравнивание крыльев в горизонт, когда игрок не даёт крен: атмосферный полёт иначе
        // превращается в «падение с кувырком».
        if (_setup.LevelAssistPerSec > 0.0 && Math.Abs(c.Roll) < 0.05 && altitudeKm < _setup.EntryTopAltitudeKm)
        {
            Vector3D level = up - (forward * Vector3D.Dot(up, forward));
            Vector3D current = shipUp - (forward * Vector3D.Dot(shipUp, forward));
            if (level.Length > 1e-6 && current.Length > 1e-6)
            {
                Vector3D levelDir = level.Normalized();
                Vector3D currentDir = current.Normalized();
                double angle = Math.Atan2(
                    Vector3D.Dot(Vector3D.Cross(currentDir, levelDir), forward),
                    Vector3D.Dot(currentDir, levelDir));
                double assist = Math.Clamp(angle * _setup.LevelAssistPerSec, -60.0 * DegreesToRadians, 60.0 * DegreesToRadians);
                omega += forward * assist;
            }
        }

        // Ассистент второго круга: нос вверх и тяга, пока не набрана целевая высота.
        if (_goAround)
        {
            double targetPitch = GoAroundPitchDegrees * DegreesToRadians;
            double pitchError = targetPitch - (pitchNow * DegreesToRadians);
            // Нос вверх — вращение вокруг «минус право», поэтому знак ошибки инвертируется.
            omega += right * Math.Clamp(-pitchError * 1.2, -30.0 * DegreesToRadians, 30.0 * DegreesToRadians);
            if (VerticalSpeedMps < GoAroundClimbRateMps)
            {
                omega += right * (-6.0 * DegreesToRadians);
            }
        }

        _orientation = _orientation.Integrate(omega, FixedStepSeconds).Normalized();
    }

    private void ResolveGroundContact(Vector3D upBefore)
    {
        Vector3D up = NormalizeOr(_positionKm, upBefore);
        double surfaceRadiusKm = _planetRadiusKm + SafeElevationKm(up);
        double altitudeKm = _positionKm.Length - surfaceRadiusKm;
        double radialSpeed = Vector3D.Dot(_velocityMps, up);

        // Касание — только когда грунт действительно под корпусом: ниже поверхности или в пределах
        // зазора при движении вниз. Набор высоты (положительная радиальная скорость) сразу снимает
        // контакт, иначе трение о грунт не дало бы взлететь.
        bool contact = altitudeKm <= 1e-9
            || (altitudeKm <= GroundClearanceKm && radialSpeed <= 0.0);
        if (!contact)
        {
            _onGround = false;
            return;
        }

        if (!_onGround)
        {
            _touchdownSpeedMps = Math.Max(0.0, -radialSpeed);
            if (_touchdownSpeedMps > _setup.MaxTouchdownSpeedMps)
            {
                _destroyed = true;
                _hazard = _hazard with { IsDestroyed = true, HullIntegrity01 = 0.0 };
            }
        }

        _positionKm = up * surfaceRadiusKm;
        if (radialSpeed < 0.0)
        {
            _velocityMps -= up * radialSpeed;
        }

        // Трение о грунт гасит только горизонтальную (касательную) скорость: вертикальная остаётся
        // свободной, поэтому тяга может поднять корабль на взлёте.
        Vector3D radial = up * Vector3D.Dot(_velocityMps, up);
        Vector3D tangential = _velocityMps - radial;
        double damp = Math.Exp(-_setup.GroundFrictionPerSec * FixedStepSeconds);
        _velocityMps = (tangential * damp) + radial;
        _onGround = true;
    }

    private AtmosphericFlightPhase ComputePhase(double altitudeKm, double verticalDownMps, double horizontalMps, double speedMps)
    {
        if (_destroyed)
        {
            return AtmosphericFlightPhase.Crashed;
        }

        if (_onGround)
        {
            bool standing = horizontalMps < LandedSpeedMps && Math.Abs(verticalDownMps) < LandedSpeedMps;
            return standing ? AtmosphericFlightPhase.Landed : AtmosphericFlightPhase.Touchdown;
        }

        if (_goAround)
        {
            return AtmosphericFlightPhase.GoAround;
        }

        if (_atmosphere.HasAtmosphere && altitudeKm > _atmosphere.TopAltitudeKm)
        {
            return AtmosphericFlightPhase.Orbital;
        }

        bool climbing = verticalDownMps < -1.0;
        if (altitudeKm > _setup.EntryTopAltitudeKm)
        {
            return climbing ? AtmosphericFlightPhase.Ascent : AtmosphericFlightPhase.Entry;
        }

        if (climbing)
        {
            return AtmosphericFlightPhase.Ascent;
        }

        if (altitudeKm > _setup.ApproachAltitudeKm)
        {
            return AtmosphericFlightPhase.Descent;
        }

        if (altitudeKm > _setup.FlareAltitudeKm)
        {
            return AtmosphericFlightPhase.Approach;
        }

        return AtmosphericFlightPhase.Flare;
    }

    private SeamlessTerrainLodSample EvaluateTerrainLod(double altitudeKm)
    {
        double viewKm = Math.Max(1.0, Math.Max(0.0, altitudeKm) * Math.Max(1.0, _setup.TerrainViewFactor));
        double scale = double.IsFinite(_setup.TerrainLodDistanceScale) && _setup.TerrainLodDistanceScale > 0.0
            ? _setup.TerrainLodDistanceScale
            : 1.0;
        double limit = _terrainLod.MaxDistanceKm * scale;
        // Ровно на границе политики земля уже не видна, поэтому держим запас в 0.1 %.
        return _terrainLod.Evaluate(Math.Min(viewKm, limit * 0.999), scale);
    }

    private double SafeElevationKm(Vector3D up)
    {
        double elevation = PlanetTerrain.ElevationKm(_planet, up);
        return double.IsFinite(elevation) ? elevation : 0.0;
    }

    private double GForceFor(in AtmosphericEntrySample entry)
    {
        double thrust = _thrustAccelMps2 * _lastThrottle;
        return Math.Sqrt(Square(entry.DecelerationMps2) + Square(thrust)) / 9.80665;
    }

    private static double HeadingDegrees(Vector3D forward, Vector3D up)
    {
        Vector3D east = HorizontalBasisEast(up);
        Vector3D north = NormalizeOr(Vector3D.Cross(up, east), new Vector3D(0.0, 1.0, 0.0));
        double azimuth = Math.Atan2(Vector3D.Dot(forward, east), Vector3D.Dot(forward, north)) * RadiansToDegrees;
        azimuth %= 360.0;
        return azimuth < 0.0 ? azimuth + 360.0 : azimuth;
    }

    private static Vector3D HeadingDirection(Vector3D up, double headingDeg)
    {
        Vector3D east = HorizontalBasisEast(up);
        Vector3D north = NormalizeOr(Vector3D.Cross(up, east), new Vector3D(0.0, 1.0, 0.0));
        double angle = Finite(headingDeg) * DegreesToRadians;
        return ((north * Math.Cos(angle)) + (east * Math.Sin(angle))).Normalized();
    }

    private static Vector3D HorizontalBasisEast(Vector3D up)
    {
        Vector3D east = Vector3D.Cross(new Vector3D(0.0, 0.0, 1.0), up);
        return east.Length > 1e-6 ? east.Normalized() : new Vector3D(1.0, 0.0, 0.0);
    }

    private static Quaternion OrientationFromVelocity(Vector3D velocity, Vector3D up, Vector3D fallbackForward)
    {
        Vector3D forward = velocity.Length > 1e-6 ? velocity.Normalized() : fallbackForward;
        return LookRotation(forward, up);
    }

    /// <summary>
    /// Строит ориентацию: локальный Forward → <paramref name="forward"/>, локальный Up → <paramref name="up"/>
    /// (ортонормируется). Базис корабля — Right (+X), Up (+Z), Forward (−Y).
    /// </summary>
    private static Quaternion LookRotation(Vector3D forward, Vector3D up)
    {
        Vector3D f = forward.Length > 1e-12 ? forward.Normalized() : ShipAxes.Forward;
        Vector3D u = up - (f * Vector3D.Dot(up, f));
        if (u.Length <= 1e-12)
        {
            Vector3D fallback = Math.Abs(f.Z) < 0.9 ? new Vector3D(0.0, 0.0, 1.0) : new Vector3D(1.0, 0.0, 0.0);
            u = fallback - (f * Vector3D.Dot(fallback, f));
        }

        u = u.Normalized();
        Vector3D r = Vector3D.Cross(u, f);

        double m00 = r.X, m01 = -f.X, m02 = u.X;
        double m10 = r.Y, m11 = -f.Y, m12 = u.Y;
        double m20 = r.Z, m21 = -f.Z, m22 = u.Z;

        double trace = m00 + m11 + m22;
        Quaternion q;
        if (trace > 0.0)
        {
            double s = Math.Sqrt(trace + 1.0) * 2.0;
            q = new Quaternion(0.25 * s, (m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s);
        }
        else if (m00 > m11 && m00 > m22)
        {
            double s = Math.Sqrt(1.0 + m00 - m11 - m22) * 2.0;
            q = new Quaternion((m21 - m12) / s, 0.25 * s, (m01 + m10) / s, (m02 + m20) / s);
        }
        else if (m11 > m22)
        {
            double s = Math.Sqrt(1.0 + m11 - m00 - m22) * 2.0;
            q = new Quaternion((m02 - m20) / s, (m01 + m10) / s, 0.25 * s, (m12 + m21) / s);
        }
        else
        {
            double s = Math.Sqrt(1.0 + m22 - m00 - m11) * 2.0;
            q = new Quaternion((m10 - m01) / s, (m02 + m20) / s, (m12 + m21) / s, 0.25 * s);
        }

        return q.Normalized();
    }

    private static Vector3D NormalizeOr(Vector3D value, Vector3D fallback)
    {
        double length = value.Length;
        return length > 1e-12 && double.IsFinite(length) ? value * (1.0 / length) : fallback;
    }

    private static double Finite(double value) => double.IsFinite(value) ? value : 0.0;

    private static double Square(double value) => value * value;

    /// <summary>Гладкий value-noise [−1, 1] от производного сида: без ГПСЧ, без времени реального мира.</summary>
    private static double SmoothNoise(ulong seed, double timeSeconds, double frequencyHz)
    {
        double t = Math.Max(0.0, Finite(timeSeconds)) * Math.Max(1e-3, frequencyHz);
        double floor = Math.Floor(t);
        double fraction = t - floor;
        long index = (long)floor;
        double a = Hash01(seed, index);
        double b = Hash01(seed, index + 1);
        double s = fraction * fraction * (3.0 - (2.0 * fraction));
        return ((a + ((b - a) * s)) * 2.0) - 1.0;
    }

    /// <summary>SplitMix64-хеш ячейки шума в [0, 1).</summary>
    private static double Hash01(ulong seed, long index)
    {
        ulong z = seed + ((ulong)index * 0x9E3779B97F4A7C15UL);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 11) * (1.0 / 9007199254740992.0);
    }
}
