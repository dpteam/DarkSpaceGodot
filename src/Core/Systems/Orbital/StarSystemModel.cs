using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Полная модель звёздной системы V2: звезда, планеты и станция с физически согласованными
/// размерами, μ, орбитами и скоростями (AU, игровые секунды, κ-масштабирование).
/// </summary>
/// <remarks>
/// <para>
/// Модель детерминирована (строится из сида системы) и не зависит от Godot, поэтому используется
/// и симуляцией (ядро), и слоем представления (карта, полёт) без дублирования логики.
/// </para>
/// <para>
/// Планеты движутся по аналитическому Кеплеру вокруг звезды (<c>μ = Mu</c>), станция — по
/// аналитическому Кеплеру вокруг планеты-хозяина (<c>μ = μ_host</c>, плоскость наклонена к орбите
/// планеты). Это задача двух тел (patched conics): взаимные возмущения планет не моделируются.
/// </para>
/// </remarks>
public sealed class StarSystemModel
{
    private readonly List<SystemBody> _bodies;
    private readonly OrbitData? _stationOrbit;

    /// <summary>Модель создаётся из готовых данных системы (стандартный профиль орбит V2).</summary>
    /// <param name="system">Данные звёздной системы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public StarSystemModel(StarSystemData system)
        : this(system, realisticOrbits: false)
    {
    }

    /// <summary>
    /// Модель создаётся из готовых данных системы с явным выбором профиля орбит.
    /// </summary>
    /// <param name="system">Данные звёздной системы.</param>
    /// <param name="realisticOrbits">
    /// <see langword="true"/> — опциональный реалистичный профиль (<see cref="OrbitRealismGenerator"/>,
    /// больше e/i на той же архитектуре V2); <see langword="false"/> — стандартный V2, как раньше.
    /// </param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public StarSystemModel(StarSystemData system, bool realisticOrbits)
    {
        ArgumentNullException.ThrowIfNull(system);
        System = system;
        UsesRealisticOrbits = realisticOrbits;
        Mu = ScaleModelV2.StarMu(system.Star);
        StarRadius = ScaleModelV2.StarRadius(system.Star);
        StarMassSolar = ScaleModelV2.StarMassSolar(system.Star);

        IReadOnlyList<OrbitData> orbits = realisticOrbits
            ? OrbitRealismGenerator.GenerateOrbits(system, Mu)
            : OrbitGeneratorV2.GenerateOrbits(system, Mu);
        _bodies = new List<SystemBody>(system.PlanetCount);
        for (int i = 0; i < system.PlanetCount; i++)
        {
            OrbitData orbit = orbits[i];
            PlanetData planet = PlanetGenerator.GeneratePlanet(system, i);
            double radius = ScaleModelV2.PlanetRadiusAu(planet.Type);
            double planetMu = ScaleModelV2.PlanetMu(planet.Type);
            double massSolar = ScaleModelV2.PlanetMassSolar(planet.Type);
            _bodies.Add(new SystemBody(i, orbit, planet, radius, planetMu, massSolar));
        }

        // Станция (если есть) обращается вокруг первой планеты по кеплеровой орбите.
        if (_bodies.Count > 0)
        {
            Station = StationGenerator.GenerateStation(system, _bodies[0], Mu);
            if (Station is { } station)
            {
                _stationOrbit = new OrbitData(
                    station.HostBodyIndex,
                    station.OrbitRadius,
                    0.0,
                    station.Inclination,
                    station.LongitudeOfAscendingNode,
                    0.0,
                    station.OrbitPhase,
                    station.PeriodSeconds,
                    station.Seed);
            }
        }

        Market = new StationMarket(system.Economy, system.Seed);
    }

    /// <summary>Данные системы.</summary>
    public StarSystemData System { get; }

    /// <summary>Использован ли опциональный реалистичный профиль орбит вместо стандартного V2.</summary>
    public bool UsesRealisticOrbits { get; }

    /// <summary>Гравитационный параметр звезды μ★, AU³/с². Единый для орбит планет и гравитации корабля.</summary>
    public double Mu { get; }

    /// <summary>Масса звезды в массах Солнца.</summary>
    public double StarMassSolar { get; }

    /// <summary>Радиус звезды в AU (G ≈ 0.0046505 AU).</summary>
    public double StarRadius { get; }

    /// <summary>Космическая станция системы (или <see langword="null"/>, если станции нет).</summary>
    public StationData? Station { get; }

    /// <summary>Рынок станции (цены и запасы зависят от экономики системы).</summary>
    public StationMarket Market { get; }

    /// <summary>Есть ли в системе станция.</summary>
    public bool HasStation => Station is not null;

    /// <summary>Планеты системы вместе с орбитами.</summary>
    public IReadOnlyList<SystemBody> Bodies => _bodies;

    /// <summary>Количество планет в системе.</summary>
    public int BodyCount => _bodies.Count;

    /// <summary>Создаёт модель системы по галактике и индексу системы (стандартный профиль орбит V2).</summary>
    /// <param name="galaxy">Галактика.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    public static StarSystemModel Create(GalaxyData galaxy, int systemIndex)
    {
        ArgumentNullException.ThrowIfNull(galaxy);
        return new StarSystemModel(StarSystemGenerator.GenerateSystem(galaxy, systemIndex));
    }

    /// <summary>
    /// Создаёт модель системы по галактике и индексу с явным выбором профиля орбит.
    /// </summary>
    /// <param name="galaxy">Галактика.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="realisticOrbits"><see langword="true"/> — опциональный реалистичный профиль e/i.</param>
    public static StarSystemModel Create(GalaxyData galaxy, int systemIndex, bool realisticOrbits)
    {
        ArgumentNullException.ThrowIfNull(galaxy);
        return new StarSystemModel(StarSystemGenerator.GenerateSystem(galaxy, systemIndex), realisticOrbits);
    }

    /// <summary>Возвращает тело по индексу.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public SystemBody Body(int index)
    {
        if (index < 0 || index >= _bodies.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Нет тела с индексом {index}.");
        }

        return _bodies[index];
    }

    /// <summary>Положение планеты в заданный момент времени (инерциальная система, AU).</summary>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="timeSeconds">Время, с.</param>
    public Vector3D BodyPosition(int bodyIndex, double timeSeconds)
        => OrbitalMechanics.PositionAt(Body(bodyIndex).Orbit, timeSeconds);

    /// <summary>Скорость планеты в заданный момент времени (инерциальная система, AU/с).</summary>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="timeSeconds">Время, с.</param>
    public Vector3D BodyVelocity(int bodyIndex, double timeSeconds)
        => OrbitalMechanics.VelocityAt(Body(bodyIndex).Orbit, timeSeconds);

    /// <summary>Положение и скорость планеты за один вызов решателя Кеплера.</summary>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="timeSeconds">Время, с.</param>
    public (Vector3D Position, Vector3D Velocity) BodyState(int bodyIndex, double timeSeconds)
        => OrbitalMechanics.StateAt(Body(bodyIndex).Orbit, timeSeconds);

    /// <summary>Расстояние от точки до планеты в заданный момент времени.</summary>
    public double DistanceToBody(int bodyIndex, Vector3D position, double timeSeconds)
        => (BodyPosition(bodyIndex, timeSeconds) - position).Length;

    /// <summary>Расстояние от точки до звезды (в начале координат).</summary>
    public static double StarDistance(Vector3D position) => position.Length;

    /// <summary>Круговая орбитальная скорость на радиусе r вокруг этой звезды: v = √(μ/r).</summary>
    public double CircularSpeed(double radius) => Astro.CircularSpeed(Mu, radius);

    /// <summary>Скорость убегания на радиусе r: v_esc = √(2μ/r).</summary>
    public double EscapeSpeed(double radius) => Astro.EscapeSpeed(Mu, radius);

    /// <summary>Радиус планеты по индексу, AU.</summary>
    public double BodyRadius(int bodyIndex) => Body(bodyIndex).Radius;

    /// <summary>Гравитационный параметр планеты μ_p, AU³/с².</summary>
    public double BodyMu(int bodyIndex) => Body(bodyIndex).Mu;

    /// <summary>Масса планеты в массах Солнца.</summary>
    public double BodyMassSolar(int bodyIndex) => Body(bodyIndex).MassSolar;

    /// <summary>Плотность планеты, кг/м³ (по типу).</summary>
    public double BodyDensityKgM3(int bodyIndex) => ScaleModelV2.PlanetDensityKgM3(Body(bodyIndex).Planet.Type);

    /// <summary>Поверхностная гравитация планеты g = μ_p/R², AU/с².</summary>
    public double BodySurfaceGravity(int bodyIndex)
    {
        double radius = BodyRadius(bodyIndex);
        return BodyMu(bodyIndex) / (radius * radius);
    }

    /// <summary>Поверхностная гравитация планеты в земных g (g/g⊕).</summary>
    public double BodySurfaceGravityG(int bodyIndex) => BodySurfaceGravity(bodyIndex) / ScaleModelV2.StandardGravity;

    /// <summary>Скорость убегания с поверхности планеты √(2μ_p/R), AU/с.</summary>
    public double BodyEscapeSpeed(int bodyIndex)
    {
        double radius = BodyRadius(bodyIndex);
        return Math.Sqrt(2.0 * BodyMu(bodyIndex) / radius);
    }

    /// <summary>Радиус сферы Хилла планеты на её большой полуоси, AU.</summary>
    public double HillRadius(int bodyIndex)
    {
        SystemBody body = Body(bodyIndex);
        return ScaleModelV2.HillRadius(body.Orbit.SemiMajorAxis, body.Planet.Type, System.Star);
    }

    /// <summary>Контактный радиус твёрдой сферы планеты (R + HullClearance), AU.</summary>
    public double ContactRadius(int bodyIndex) => Body(bodyIndex).Radius + ScaleModelV2.HullClearanceAu;

    /// <summary>Радиус коридора посадки (40·R), AU: в нём DockCommand запускает снижение.</summary>
    public double LandingApproachRadius(int bodyIndex) => ScaleModelV2.LandingApproachFactor * Body(bodyIndex).Radius;

    /// <summary>Радиус стыковки с планетой: поверхность плюс клиренс корпуса (R + HullClearance), AU.</summary>
    public double DockRadius(int bodyIndex) => ContactRadius(bodyIndex);

    /// <summary>Радиус станции, AU (2 км).</summary>
    public double StationRadius => ScaleModelV2.StationRadiusAu;

    /// <summary>Положение станции в заданный момент времени (инерциальная система, AU).</summary>
    /// <param name="timeSeconds">Время, сек.</param>
    /// <returns>Позиция станции или <see cref="Vector3D.Zero"/>, если станции нет.</returns>
    public Vector3D StationPosition(double timeSeconds)
    {
        if (Station is not { } station || _stationOrbit is null)
        {
            return Vector3D.Zero;
        }

        return BodyPosition(station.HostBodyIndex, timeSeconds)
            + OrbitalMechanics.PositionAt(_stationOrbit, timeSeconds);
    }

    /// <summary>Скорость станции в заданный момент времени (инерциальная система, AU/с).</summary>
    /// <param name="timeSeconds">Время, сек.</param>
    /// <returns>Скорость станции или <see cref="Vector3D.Zero"/>, если станции нет.</returns>
    public Vector3D StationVelocity(double timeSeconds)
    {
        if (Station is not { } station || _stationOrbit is null)
        {
            return Vector3D.Zero;
        }

        return BodyVelocity(station.HostBodyIndex, timeSeconds)
            + OrbitalMechanics.VelocityAt(_stationOrbit, timeSeconds);
    }

    /// <summary>Радиус стыковки со станцией: радиус станции плюс зазор (2.25 км), AU.</summary>
    public double StationDockRadius => ScaleModelV2.StationDockRadiusAu;

    /// <summary>Радиус зоны guided capture станции (0.05 AU), AU.</summary>
    public double StationCaptureRadius => ScaleModelV2.StationCaptureRadius;

    /// <summary>Расстояние от точки до станции в заданный момент времени.</summary>
    public double DistanceToStation(Vector3D position, double timeSeconds)
        => (StationPosition(timeSeconds) - position).Length;

    /// <summary>
    /// Радиус локальной системы отсчёта планеты (AU) для <c>EliteAligned</c>:
    /// <c>max(2.5·a_станции, 8·R_планеты)</c> для планеты-хозяина станции, иначе <c>8·R_планеты</c>.
    /// </summary>
    /// <param name="bodyIndex">Индекс планеты.</param>
    public double LocalFrameRadius(int bodyIndex)
    {
        double planetRadius = Body(bodyIndex).Radius;
        if (Station is { } station && station.HostBodyIndex == bodyIndex)
        {
            return ScaleModelV2.LocalFrameRadius(planetRadius, station.OrbitRadius);
        }

        return ScaleModelV2.LocalFrameRadius(planetRadius, 0.0);
    }

    /// <summary>
    /// Возвращает индекс ближайшей планеты, в локальную зону которой попадает точка, либо -1.
    /// Зона планеты — шар радиуса <see cref="LocalFrameRadius"/> вокруг её текущей позиции.
    /// </summary>
    /// <param name="position">Позиция корабля.</param>
    /// <param name="timeSeconds">Модельное время.</param>
    public int LocalFrameBodyAt(Vector3D position, double timeSeconds)
    {
        int best = -1;
        double bestDistance = double.MaxValue;

        for (int i = 0; i < _bodies.Count; i++)
        {
            double distance = DistanceToBody(i, position, timeSeconds);
            if (distance <= LocalFrameRadius(i) && distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    /// <summary>
    /// Рекомендуемый предел скорости вблизи тел системы (AU/с): звезда, планеты и станция.
    /// Кривая торможения: <c>min(maxSpeed, √(v_floor² + 2·a·max(0, clearance)))</c>, где
    /// <c>a = ApproachDecel = 0.0045 AU/с²</c>; <c>v_floor = SurfaceFloorFactor·R</c> для звезды и
    /// планет (0.05·R, 1/с) и <c>StationDockSpeedAu</c> для станции. <c>clearance</c> — зазор от
    /// поверхности тела. При зазоре ≥ v²/(2a) (0.04444 AU для maxSpeed = 0.02) предел равен maxSpeed.
    /// Это assist против проскакивания цели; столкновения проверяются отдельно и всегда.
    /// </summary>
    /// <param name="position">Позиция корабля.</param>
    /// <param name="timeSeconds">Модельное время.</param>
    /// <param name="maxSpeed">Предел скорости в открытом космосе.</param>
    public double SpeedLimitAt(Vector3D position, double timeSeconds, double maxSpeed)
    {
        double limit = ApproachLimit(
            position.Length - StarRadius,
            ScaleModelV2.SurfaceFloorFactor * StarRadius,
            maxSpeed);

        for (int i = 0; i < _bodies.Count; i++)
        {
            double clearance = DistanceToBody(i, position, timeSeconds) - _bodies[i].Radius;
            limit = Math.Min(limit, ApproachLimit(
                clearance,
                ScaleModelV2.SurfaceFloorFactor * _bodies[i].Radius,
                maxSpeed));
        }

        if (Station is not null)
        {
            double clearance = DistanceToStation(position, timeSeconds) - ScaleModelV2.StationRadiusAu;
            limit = Math.Min(limit, ApproachLimit(clearance, ScaleModelV2.StationDockSpeedAu, maxSpeed));
        }

        return Math.Min(limit, maxSpeed);
    }

    /// <summary>
    /// Разрешённая скорость суперкруиза (AU/с) в точке: <c>min(V_sc_max, √(MaxSpeed² + 2·a_sc·max(0, c − c_norm)))</c>,
    /// где c — минимальный зазор до поверхности любого тела, <c>c_norm = MaxSpeed²/(2·ApproachDecel) = 0.04444 AU</c>.
    /// При c ≤ c_norm возвращает MaxSpeed (в этой зоне суперкруиз автоматически сбрасывается).
    /// </summary>
    /// <param name="position">Позиция корабля.</param>
    /// <param name="timeSeconds">Модельное время.</param>
    public double SupercruiseSpeedLimitAt(Vector3D position, double timeSeconds)
    {
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        double cNorm = ScaleModelV2.BrakingEnvelopeFor(maxSpeed);
        double normalLimit = SpeedLimitAt(position, timeSeconds, maxSpeed);
        if (normalLimit < maxSpeed)
        {
            // Внутри тормозного конверта обычного полёта — суперкруиз не быстрее MaxSpeed.
            return maxSpeed;
        }

        double minClearance = position.Length - StarRadius;
        for (int i = 0; i < _bodies.Count; i++)
        {
            double clearance = DistanceToBody(i, position, timeSeconds) - _bodies[i].Radius;
            if (clearance < minClearance)
            {
                minClearance = clearance;
            }
        }

        if (Station is not null)
        {
            double clearance = DistanceToStation(position, timeSeconds) - ScaleModelV2.StationRadiusAu;
            if (clearance < minClearance)
            {
                minClearance = clearance;
            }
        }

        double excess = Math.Max(0.0, minClearance - cNorm);
        double allowed = Math.Sqrt((maxSpeed * maxSpeed) + (2.0 * ScaleModelV2.SupercruiseAcceleration * excess));
        return Math.Min(ScaleModelV2.SupercruiseMaxSpeed, allowed);
    }

    private static double ApproachLimit(double clearance, double floorSpeed, double maxSpeed)
    {
        double square = (floorSpeed * floorSpeed) + (2.0 * ScaleModelV2.ApproachDecel * Math.Max(0.0, clearance));
        return Math.Min(maxSpeed, Math.Sqrt(square));
    }

    /// <summary>
    /// Возвращает индекс ближайшей планеты к точке, либо -1, если планет нет.
    /// </summary>
    public int NearestBody(Vector3D position, double timeSeconds)
    {
        int best = -1;
        double bestDistance = double.MaxValue;

        for (int i = 0; i < _bodies.Count; i++)
        {
            double d = DistanceToBody(i, position, timeSeconds);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }

        return best;
    }
}
