using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты станции V2: кеплерова орбита вокруг планеты-хозяина, скорости, локальный фрейм.</summary>
public sealed class StationOrbitV2Tests
{
    private static StarSystemModel StationModel(SpectralClass star = SpectralClass.G, ulong seed = 777UL, int planets = 2)
    {
        StarSystemModel model = V2TestKit.Model(star, planets, hasStation: true, seed: seed);
        Assert.NotNull(model.Station);
        return model;
    }

    [Fact]
    public void Station_OrbitIsKeplerAroundHost_AndTiltedToHostOrbit()
    {
        StarSystemModel model = StationModel();
        StationData station = model.Station!;
        SystemBody host = model.Body(station.HostBodyIndex);
        double hill = ScaleModelV2.HillRadius(host.Orbit.SemiMajorAxis, host.Planet.Type, model.System.Star);

        Assert.InRange(station.OrbitRadius, 1.25 * host.Radius - 1e-15, 0.5 * hill + 1e-15);
        V2TestKit.Close(station.HostMu, host.Mu, 1e-18);
        Assert.InRange(Math.Abs(station.Inclination - host.Orbit.Inclination), 0.0, 0.15 + 1e-9);

        // T = 2π√(a³/μ_host); v = √(μ_host/a).
        double expectedPeriod = 2.0 * Math.PI * Math.Sqrt(Math.Pow(station.OrbitRadius, 3) / host.Mu);
        V2TestKit.Relative(expectedPeriod, station.PeriodSeconds, 1e-12);
        Vector3D relativePosition = model.StationPosition(0.0) - model.BodyPosition(station.HostBodyIndex, 0.0);
        Vector3D relativeVelocity = model.StationVelocity(0.0) - model.BodyVelocity(station.HostBodyIndex, 0.0);
        V2TestKit.Relative(station.OrbitRadius, relativePosition.Length, 1e-11);
        V2TestKit.Relative(Math.Sqrt(host.Mu / station.OrbitRadius), relativeVelocity.Length, 1e-10);

        // Вектор скорости перпендикулярен радиус-вектору (круговая орбита).
        V2TestKit.Close(0.0, Vector3D.Dot(relativePosition, relativeVelocity), 1e-12);
        // Плоскость орбиты наклонена: z-компонента относительного радиуса ненулевая при Ω, i ≠ 0.
        double expectedZ = station.OrbitRadius * Math.Sin(station.Inclination)
            * Math.Sin(station.OrbitPhase);
        // Внимание: при ω=0 z = z_pf·cos i? Проверяем через полный поворот Rz(Ω)Rx(i)Rz(0).
        var orbit = new OrbitData(0, station.OrbitRadius, 0.0, station.Inclination, station.LongitudeOfAscendingNode,
            0.0, station.OrbitPhase, station.PeriodSeconds, station.Seed);
        Vector3D expectedRelative = OrbitalMechanics.PositionAt(orbit, 0.0);
        V2TestKit.Close(expectedRelative.X, relativePosition.X, 1e-12);
        V2TestKit.Close(expectedRelative.Y, relativePosition.Y, 1e-12);
        V2TestKit.Close(expectedRelative.Z, relativePosition.Z, 1e-12);
        Assert.True(Math.Abs(station.Inclination) > 1e-4 || Math.Abs(expectedZ) < 1.0);
    }

    [Fact]
    public void Station_ReturnsToSamePositionAfterPeriod_AndHostMovesAlongOrbit()
    {
        StarSystemModel model = StationModel();
        StationData station = model.Station!;
        Vector3D hostStart = model.BodyPosition(station.HostBodyIndex, 0.0);
        Vector3D hostVelocity = model.BodyVelocity(station.HostBodyIndex, 0.0);
        double halfPeriod = station.PeriodSeconds * 0.5;

        Vector3D stationStart = model.StationPosition(0.0);
        Vector3D stationHalf = model.StationPosition(halfPeriod);
        Vector3D stationPeriod = model.StationPosition(station.PeriodSeconds);
        Vector3D relStart = stationStart - hostStart;
        Vector3D relPeriod = stationPeriod - model.BodyPosition(station.HostBodyIndex, station.PeriodSeconds);

        // Относительно хозяина станция возвращается в ту же точку орбиты через период;
        // в мировой системе позиция отличается — хозяин сам движется по орбите вокруг звезды.
        V2TestKit.Close(relStart.X, relPeriod.X, 1e-10);
        V2TestKit.Close(relStart.Y, relPeriod.Y, 1e-10);
        V2TestKit.Close(relStart.Z, relPeriod.Z, 1e-10);
        Assert.True((hostStart - model.BodyPosition(station.HostBodyIndex, station.PeriodSeconds)).Length > 1e-4,
            "Планета-хозяин за период станции (десятки секунд) заметно смещается по своей орбите.");

        // За полпериода станция на противоположной стороне орбиты относительно хозяина.
        Vector3D relayHalf = stationHalf - model.BodyPosition(station.HostBodyIndex, halfPeriod);
        V2TestKit.Relative(2.0 * station.OrbitRadius, (relStart - relayHalf).Length, 1e-10);

        // Хозяин движется по своей орбите (не прибит к началу координат).
        V2TestKit.Relative(Astro.VisVivaSpeed(model.Mu, hostStart.Length, model.Body(station.HostBodyIndex).Orbit.SemiMajorAxis),
            hostVelocity.Length, 1e-10);
    }

    [Fact]
    public void Station_SpeedAndPeriod_AreNotKinematicConstants()
    {
        // Две разные системы/сиды дают разные орбитальные радиусы/скорости из μ_host и сида.
        var radii = new HashSet<double>();
        var speeds = new HashSet<double>();
        for (ulong seed = 700; seed < 712; seed++)
        {
            StarSystemModel model = StationModel(SpectralClass.G, seed: seed);
            StationData station = model.Station!;
            radii.Add(Math.Round(station.OrbitRadius, 10));
            speeds.Add(Math.Round((model.StationVelocity(0.0) - model.BodyVelocity(0, 0.0)).Length, 10));
            double keplerPeriod = 2.0 * Math.PI * Math.Sqrt(Math.Pow(station.OrbitRadius, 3) / station.HostMu);
            V2TestKit.Relative(keplerPeriod, station.PeriodSeconds, 1e-12);
            Assert.InRange(station.PeriodSeconds, 20.0, 185.0);
            Assert.InRange(station.OrbitRadius, 1.25 * model.Body(0).Radius - 1e-15, 0.5 * model.HillRadius(0) + 1e-15);
        }

        Assert.True(radii.Count > 1, "Орбита станции должна зависеть от типа планеты/сида, а не быть фиксированной.");
        Assert.True(speeds.Count > 1);
    }

    [Fact]
    public void LocalFrame_ContainsStation_ForEveryStationHost()
    {
        StarSystemModel model = StationModel();
        StationData station = model.Station!;
        double frameRadius = model.LocalFrameRadius(station.HostBodyIndex);
        Assert.True(frameRadius > station.OrbitRadius);
        V2TestKit.Close(
            Math.Max(2.5 * station.OrbitRadius, 8.0 * model.Body(station.HostBodyIndex).Radius),
            frameRadius,
            1e-15);
        Vector3D stationPosition = model.StationPosition(0.0);
        Assert.Equal(station.HostBodyIndex, model.LocalFrameBodyAt(stationPosition, 0.0));
    }

    [Fact]
    public void Station_DataIsDeterministic()
    {
        StarSystemModel a = StationModel(seed: 4242UL);
        StarSystemModel b = StationModel(seed: 4242UL);
        Assert.Equal(a.Station, b.Station);
        Assert.Equal(a.StationPosition(12.345), b.StationPosition(12.345));
        Assert.Equal(a.StationVelocity(12.345), b.StationVelocity(12.345));
    }
}
