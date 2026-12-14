using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Числовые якоря и инварианты реалистичной шкалы V2 (1 SU = 1 AU, κ = 52 596).</summary>
public sealed class ScaleModelV2Tests
{
    [Fact]
    public void FundamentalConstants_MatchRealSolarSystem()
    {
        V2TestKit.Close(149_597_870.7, ScaleModelV2.AuKm, 1e-9, "1 AU в км");
        V2TestKit.Close(52_596.0, ScaleModelV2.SecondsPerGameSecond, 1e-12, "κ = 365.25·86400/600");
        V2TestKit.Close(365.25 * 86400.0 / 600.0, ScaleModelV2.SecondsPerGameSecond, 1e-9);

        // μ☉ = 4π² AU³ / (600 с)² = 1.0966227112321509e-4.
        V2TestKit.Close(1.0966227112321509e-4, ScaleModelV2.MuSun, 1e-18, "μ☉");
        V2TestKit.Close(600.0, Astro.OrbitalPeriod(ScaleModelV2.MuSun, 1.0), 1e-9, "T⊕(1 AU) = 600 с");
        V2TestKit.Close(4.0 * Math.PI * Math.PI / ScaleModelV2.MuSun, Math.Pow(600.0, 2), 1e-6);

        // Радиусы в AU точно соответствуют реальным км.
        V2TestKit.Close(695_700.0 / ScaleModelV2.AuKm, ScaleModelV2.SolarRadiusAu, 1e-18);
        V2TestKit.Close(6_371.0 / ScaleModelV2.AuKm, ScaleModelV2.EarthRadiusAu, 1e-18);
        V2TestKit.Close(71_492.0 / ScaleModelV2.AuKm, ScaleModelV2.JupiterRadiusAu, 1e-18);
        V2TestKit.Close(4.258750455597227e-5, ScaleModelV2.PlanetRadiusAu(PlanetType.Oceanic), 1e-16);
        V2TestKit.Close(4.7789450254521576e-4, ScaleModelV2.PlanetRadiusAu(PlanetType.GasGiant), 1e-15);
    }

    [Fact]
    public void StandardGravity_IsEarthSurfaceGravityInAuPerGameSecondSquared()
    {
        V2TestKit.Close(0.181601312229709, ScaleModelV2.StandardGravity, 1e-12, "g⊕ = μ⊕/R⊕²");
        V2TestKit.Close(0.181601312229709, GForce.StandardGravity, 1e-15);
        V2TestKit.Close(9.820621227, ScaleModelV2.PhysicalMetersPerSecondSquared(ScaleModelV2.StandardGravity), 1e-6);

        // Землеподобная планета типа Oceanic: g ≈ 1.00008 g⊕ (плотность 5514 кг/м³).
        V2TestKit.Close(1.0, ScaleModelV2.PlanetSurfaceGravityG(PlanetType.Oceanic), 1e-3);
        V2TestKit.Relative(11.186, ScaleModelV2.PhysicalKmPerSecond(ScaleModelV2.PlanetEscapeSpeed(PlanetType.Oceanic)), 1e-4);
    }

    [Fact]
    public void StarTable_RadiiMassesAndMuArePhysical()
    {
        V2TestKit.Close(4.650467260962158e-3, ScaleModelV2.StarRadius(SpectralClass.G), 1e-15);
        V2TestKit.Close(0.0465046726, ScaleModelV2.StarRadius(SpectralClass.O), 1e-9);
        V2TestKit.Close(0.0016276635, ScaleModelV2.StarRadius(SpectralClass.M), 1e-9);
        V2TestKit.Close(12.0 / ScaleModelV2.AuKm, ScaleModelV2.StarRadius(SpectralClass.NeutronStar), 1e-18);
        V2TestKit.Close(150.0 / ScaleModelV2.AuKm, ScaleModelV2.StarRadius(SpectralClass.BlackHole), 1e-18);
        V2TestKit.Close(10.0 * ScaleModelV2.MuSun, ScaleModelV2.StarMu(SpectralClass.BlackHole), 1e-18);
        V2TestKit.Close(1.4 * ScaleModelV2.MuSun, ScaleModelV2.StarMu(SpectralClass.NeutronStar), 1e-18);

        foreach (SpectralClass star in Enum.GetValues<SpectralClass>())
        {
            double radius = ScaleModelV2.StarRadius(star);
            double mu = ScaleModelV2.StarMu(star);
            Assert.True(radius > 0.0 && double.IsFinite(radius));
            Assert.True(mu > 0.0 && double.IsFinite(mu));
            V2TestKit.Close(mu / (radius * radius), ScaleModelV2.StarSurfaceGravity(star), 1e-9);

            // G-звезда: g★ = 27.92 g⊕, v_esc = 617.7 км/с.
            if (star == SpectralClass.G)
            {
                V2TestKit.Close(27.92, ScaleModelV2.StarSurfaceGravity(star) / ScaleModelV2.StandardGravity, 0.01);
                double escapeKmS = ScaleModelV2.PhysicalKmPerSecond(Math.Sqrt(2.0 * mu / radius));
                V2TestKit.Close(617.7, escapeKmS, 0.2);
            }
        }

        // G-звезда на 1 AU: v = 29.79 км/с, T = 600 с.
        double circular = Astro.CircularSpeed(ScaleModelV2.MuSun, 1.0);
        V2TestKit.Close(29.79, ScaleModelV2.PhysicalKmPerSecond(circular), 0.01);
        V2TestKit.Close(0.010471975511966, circular, 1e-12);
    }

    [Fact]
    public void PlanetTable_RadiiDensitiesMassesGravityAndEscape()
    {
        V2TestKit.Close(3.2939452710657573e-10, ScaleModelV2.PlanetMu(PlanetType.Oceanic), 1e-20);
        V2TestKit.Close(5514.0, ScaleModelV2.PlanetDensityKgM3(PlanetType.Oceanic), 1e-12);
        V2TestKit.Close(1240.0, ScaleModelV2.PlanetDensityKgM3(PlanetType.GasGiant), 1e-12);
        V2TestKit.Close(317.76, ScaleModelV2.PlanetMassSolar(PlanetType.GasGiant) / 3.0034896e-6, 0.05);
        V2TestKit.Close(0.458, ScaleModelV2.PlanetSurfaceGravity(PlanetType.GasGiant), 0.001);
        V2TestKit.Close(2.523, ScaleModelV2.PlanetSurfaceGravityG(PlanetType.GasGiant), 0.01);
        V2TestKit.Close(59.53, ScaleModelV2.PhysicalKmPerSecond(ScaleModelV2.PlanetEscapeSpeed(PlanetType.GasGiant)), 0.1);

        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            (double radiusKm, double density) = ScaleModelV2.Planet(type);
            double radiusAu = ScaleModelV2.PlanetRadiusAu(type);
            double massKg = density * (4.0 / 3.0) * Math.PI * Math.Pow(radiusKm * 1000.0, 3);
            V2TestKit.Relative(massKg / ScaleModelV2.SolarMassKg, ScaleModelV2.PlanetMassSolar(type), 1e-12);
            double mu = ScaleModelV2.PlanetMu(type);
            V2TestKit.Close(mu / (radiusAu * radiusAu), ScaleModelV2.PlanetSurfaceGravity(type), 1e-15);
            V2TestKit.Close(
                Math.Sqrt(2.0 * mu / radiusAu),
                ScaleModelV2.PlanetEscapeSpeed(type),
                1e-15);
            Assert.True(ScaleModelV2.PlanetSurfaceGravityG(type) > 0.3);
            Assert.True(radiusAu > 0.0);

            // Гравитация планеты в AU/с² согласована с физической (κ²).
            double physicalG = ScaleModelV2.PhysicalMetersPerSecondSquared(ScaleModelV2.PlanetSurfaceGravity(type));
            Assert.InRange(physicalG, 3.5, 28.0);
        }

        // Реальные пропорции: R⊕/1 AU = 4.26e-5; R_J/(5.2 AU) = 9.19e-5.
        V2TestKit.Close(4.25875e-5, ScaleModelV2.EarthRadiusAu, 1e-9);
        V2TestKit.Close(9.19e-5, ScaleModelV2.JupiterRadiusAu / 5.2, 1e-6);
        V2TestKit.Close(0.0046505, ScaleModelV2.SolarRadiusAu, 1e-7);
    }

    [Fact]
    public void HillRadius_AndStationOrbit_MatchAnchors()
    {
        V2TestKit.Close(0.010004129, ScaleModelV2.HillRadius(1.0, PlanetType.Oceanic, SpectralClass.G), 1e-6);
        V2TestKit.Close(0.35496, ScaleModelV2.HillRadius(5.2, PlanetType.GasGiant, SpectralClass.G), 1e-4);

        // Земля (a=1 AU): T_target=120 с → a_st = 0.004934 AU (0.493 R_Hill).
        double hostMu = ScaleModelV2.PlanetMu(PlanetType.Oceanic);
        double hostRadius = ScaleModelV2.PlanetRadiusAu(PlanetType.Oceanic);
        double hill = ScaleModelV2.HillRadius(1.0, PlanetType.Oceanic, SpectralClass.G);
        double a = ScaleModelV2.StationOrbitRadius(120.0, hostMu, hostRadius, hill);
        V2TestKit.Close(0.004934, a, 1e-5);
        V2TestKit.Close(120.0, Astro.OrbitalPeriod(hostMu, a), 0.02);
        Assert.True(a >= 1.25 * hostRadius && a <= 0.5 * hill + 1e-15);

        // Кламп снизу/сверху.
        V2TestKit.Close(1.25 * hostRadius, ScaleModelV2.StationOrbitRadius(0.01, hostMu, hostRadius, hill), 1e-15);
        V2TestKit.Close(0.5 * hill, ScaleModelV2.StationOrbitRadius(150.0, hostMu, hostRadius, hill), 1e-15);

        // Газовый гигант на 5.2 AU: a_st = 0.03366 AU (T=120).
        double giantMu = ScaleModelV2.PlanetMu(PlanetType.GasGiant);
        double giantRadius = ScaleModelV2.PlanetRadiusAu(PlanetType.GasGiant);
        double giantHill = ScaleModelV2.HillRadius(5.2, PlanetType.GasGiant, SpectralClass.G);
        double giantA = ScaleModelV2.StationOrbitRadius(120.0, giantMu, giantRadius, giantHill);
        V2TestKit.Close(0.03366, giantA, 1e-4);
        V2TestKit.Close(120.0, Astro.OrbitalPeriod(giantMu, giantA), 0.02);
    }

    [Fact]
    public void LocalFrameAndBrakingEnvelope_AreConsistent()
    {
        double earth = ScaleModelV2.EarthRadiusAu;
        double stationOrbit = 0.004934;
        V2TestKit.Close(2.5 * stationOrbit, ScaleModelV2.LocalFrameRadius(earth, stationOrbit), 1e-12);
        V2TestKit.Close(8.0 * earth, ScaleModelV2.LocalFrameRadius(earth, 0.0), 1e-18);
        V2TestKit.Close(0.04444444444444445, ScaleModelV2.BrakingEnvelopeFor(0.02), 1e-15);
        V2TestKit.Close(0.04444444444444445, ScaleModelV2.BrakingEnvelopeClearance, 1e-15);
        V2TestKit.Close(2.0 / ScaleModelV2.AuKm, ScaleModelV2.StationRadiusAu, 1e-18);
        V2TestKit.Close(2.25 / ScaleModelV2.AuKm, ScaleModelV2.StationDockRadiusAu, 1e-18);
        V2TestKit.Close(0.05 * ScaleModelV2.SecondsPerGameSecond / ScaleModelV2.AuKm, ScaleModelV2.StationDockSpeedAu, 1e-18);
    }

    [Fact]
    public void SystemScaleFacade_ForwardsToV2()
    {
        Assert.Equal(ScaleModelV2.StarRadius(SpectralClass.G), SystemScale.StarRadius(SpectralClass.G));
        Assert.Equal(ScaleModelV2.PlanetRadiusAu(PlanetType.Rocky), SystemScale.PlanetRadius(PlanetType.Rocky));
        Assert.Equal(ScaleModelV2.StarMu(SpectralClass.G), SystemScale.GravitationalParameter(SpectralClass.G));
        Assert.Equal(ScaleModelV2.StationRadiusAu, SystemScale.StationRadius);
        Assert.Equal(ScaleModelV2.HullClearanceAu, SystemScale.DockingMargin);
        Assert.Equal(ScaleModelV2.GravitySoftening, SystemScale.GravitySoftening);
        V2TestKit.Close(0.45, SystemScale.InnerOrbit, 1e-12);
    }
}
