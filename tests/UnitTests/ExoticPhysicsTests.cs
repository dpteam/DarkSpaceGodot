using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Exotic;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Инварианты физики экзотических объектов: метрика Шварцшильда, гравитация и приливы,
/// радиация/доза, диск, атмосфера газового гиганта, активные звёзды и уровни опасности.
/// </summary>
public sealed class ExoticPhysicsTests
{
    private static readonly ExoticObjectDefinition Dormant = ExoticCatalog.Get(ExoticCatalog.BlackHoleDormantId);
    private static readonly ExoticObjectDefinition StellarBlackHole = ExoticCatalog.Get(ExoticCatalog.BlackHoleStellarId);
    private static readonly ExoticObjectDefinition SupermassiveBlackHole = ExoticCatalog.Get(ExoticCatalog.BlackHoleSupermassiveId);
    private static readonly ExoticObjectDefinition Pulsar = ExoticCatalog.Get(ExoticCatalog.PulsarCrabId);
    private static readonly ExoticObjectDefinition Magnetar = ExoticCatalog.Get(ExoticCatalog.MagnetarId);
    private static readonly ExoticObjectDefinition Jupiter = ExoticCatalog.Get(ExoticCatalog.GasGiantJupiterId);
    private static readonly ExoticObjectDefinition HotGiant = ExoticCatalog.Get(ExoticCatalog.GasGiantHotId);
    private static readonly ExoticObjectDefinition Sun = ExoticCatalog.Get(ExoticCatalog.StarGId);

    // ---------- Чёрная дыра: радиусы ----------

    [Fact]
    public void Schwarzschild_PhotonSphere_Isco_Shadow_KnownMasses()
    {
        double rsOne = ExoticPhysics.SchwarzschildRadiusKm(1.0);
        Assert.InRange(rsOne, 2.9530, 2.9536);
        V2TestKit.Close(rsOne, 2.0 * ExoticPhysics.GravitationalConstantSi * ExoticPhysics.SolarMassKg
            / (ExoticPhysics.SpeedOfLightMps * ExoticPhysics.SpeedOfLightMps) / 1000.0, 1e-15);

        double rsTen = ExoticPhysics.SchwarzschildRadiusKm(10.0);
        Assert.InRange(rsTen, 29.532, 29.535);
        V2TestKit.Relative(10.0 * rsOne, rsTen, 1e-15);

        V2TestKit.Close(1.5 * rsTen, ExoticPhysics.PhotonSphereRadiusKm(10.0), 1e-12, "r_ph = 1.5 r_s");
        V2TestKit.Close(3.0 * rsTen, ExoticPhysics.IscoRadiusKm(10.0), 1e-12, "r_isco = 3 r_s = 6GM/c²");
        V2TestKit.Close(0.5 * Math.Sqrt(27.0) * rsTen, ExoticPhysics.ShadowRadiusKm(10.0), 1e-12, "тень (3√3/2)r_s");

        double rsSupermassive = ExoticPhysics.SchwarzschildRadiusKm(4.3e6);
        V2TestKit.Relative(rsOne * 4.3e6, rsSupermassive, 1e-14);
        V2TestKit.Relative(3.0 * rsSupermassive, ExoticPhysics.IscoRadiusAu(SupermassiveBlackHole) * ScaleModelV2.AuKm, 1e-13);

        V2TestKit.Close(ExoticPhysics.SchwarzschildRadiusAu(10.0), StellarBlackHole.RadiusAu, 1e-18);
        V2TestKit.Close(1.5 * StellarBlackHole.RadiusAu, ExoticPhysics.PhotonSphereRadiusAu(StellarBlackHole), 1e-18);
        V2TestKit.Close(3.0 * StellarBlackHole.RadiusAu, ExoticPhysics.IscoRadiusAu(StellarBlackHole), 1e-18);
        Assert.True(ExoticPhysics.ShadowRadiusAu(StellarBlackHole) < ExoticPhysics.IscoRadiusAu(StellarBlackHole));
        Assert.True(ExoticPhysics.ShadowRadiusAu(StellarBlackHole) > ExoticPhysics.PhotonSphereRadiusAu(StellarBlackHole));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Schwarzschild_RejectsInvalidMass(double mass)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.SchwarzschildRadiusKm(mass));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.SchwarzschildRadiusAu(mass));
    }

    // ---------- Гравитация и приливы ----------

    [Fact]
    public void Gravity_FollowsInverseSquare_AndScalesWithMass()
    {
        double mu = Dormant.MassSolar * ScaleModelV2.MuSun;
        Vector3D atOne = new(1.0, 0.0, 0.0);
        Vector3D g1 = ExoticPhysics.GravityAt(Dormant, atOne);
        V2TestKit.Close(-mu, g1.X, 1e-18);
        V2TestKit.Close(0.0, g1.Y, 0.0);
        V2TestKit.Close(0.0, g1.Z, 0.0);
        V2TestKit.Close(mu, ExoticPhysics.GravityMagnitudeAt(Dormant, atOne), 1e-18);

        double gAtTwo = ExoticPhysics.GravityMagnitudeAt(Dormant, new Vector3D(2.0, 0.0, 0.0));
        V2TestKit.Close(0.25, gAtTwo / mu, 1e-15, "обратный квадрат");
        double gDiagonal = ExoticPhysics.GravityMagnitudeAt(Dormant, new Vector3D(1.0, 1.0, 1.0));
        V2TestKit.Close(mu / (Math.Sqrt(3.0) * Math.Sqrt(3.0)), gDiagonal, 1e-18);
        V2TestKit.Close(0.4, ExoticPhysics.GravityMagnitudeAt(StellarBlackHole, new Vector3D(1.0, 0.0, 0.0))
            / ExoticPhysics.GravityMagnitudeAt(Dormant, new Vector3D(1.0, 0.0, 0.0)), 1e-12, "масса 10 против 25");
        V2TestKit.Close(2.5, ExoticPhysics.GravityMagnitudeAt(Dormant, new Vector3D(1.0, 0.0, 0.0))
            / ExoticPhysics.GravityMagnitudeAt(StellarBlackHole, new Vector3D(1.0, 0.0, 0.0)), 1e-12);
        Assert.Equal(Vector3D.Zero, ExoticPhysics.GravityAt(Dormant, Vector3D.Zero));
    }

    [Fact]
    public void TidalTensor_IsTracelessInverseCube_AndMatchesVectorApply()
    {
        double mu = Dormant.MassSolar * ScaleModelV2.MuSun;
        for (double radius = 0.05; radius <= 5.0; radius *= 2.0)
        {
            Vector3D position = new(radius, 0.0, 0.0);
            ExoticTidalTensor tensor = ExoticPhysics.TidalTensorAt(Dormant, position);
            double expectedStretch = 2.0 * mu / (radius * radius * radius);
            double expectedCompression = -mu / (radius * radius * radius);
            V2TestKit.Relative(expectedStretch, tensor.XX, 1e-13);
            V2TestKit.Relative(expectedCompression, tensor.YY, 1e-13);
            V2TestKit.Relative(expectedCompression, tensor.ZZ, 1e-13);
            V2TestKit.Close(0.0, tensor.XY, 0.0);
            V2TestKit.Close(0.0, tensor.XZ, 0.0);
            V2TestKit.Close(0.0, tensor.YZ, 0.0);
            V2TestKit.Close(0.0, tensor.Trace, 1e-18);
            V2TestKit.Relative(expectedStretch, ExoticPhysics.TidalStretchAt(Dormant, position), 1e-13);
            V2TestKit.Relative(expectedStretch, tensor.RadialStretch(new Vector3D(1.0, 0.0, 0.0)), 1e-13);

            Vector3D offset = new(1e-6, 2e-6, -3e-6);
            Vector3D expected = tensor.Apply(offset);
            Vector3D actual = ExoticPhysics.TidalAccelerationAt(Dormant, position, offset);
            V2TestKit.Close(expected.X, actual.X, 1e-18);
            V2TestKit.Close(expected.Y, actual.Y, 1e-18);
            V2TestKit.Close(expected.Z, actual.Z, 1e-18);
        }

        ExoticTidalTensor atOne = ExoticPhysics.TidalTensorAt(Dormant, new Vector3D(1.0, 0.0, 0.0));
        ExoticTidalTensor atTwo = ExoticPhysics.TidalTensorAt(Dormant, new Vector3D(2.0, 0.0, 0.0));
        V2TestKit.Close(8.0, atOne.XX / atTwo.XX, 1e-15, "приливной тензор ∝ 1/r³");
        V2TestKit.Close(2.5, ExoticPhysics.TidalStretchAt(Dormant, new Vector3D(1.0, 0.0, 0.0))
            / ExoticPhysics.TidalStretchAt(StellarBlackHole, new Vector3D(1.0, 0.0, 0.0)), 1e-12);

        ExoticTidalTensor diagonal = ExoticPhysics.TidalTensorAt(Dormant, new Vector3D(1.0, 1.0, 1.0));
        V2TestKit.Close(0.0, diagonal.Trace, 1e-18);
        double radialStretch = diagonal.RadialStretch(new Vector3D(1.0, 1.0, 1.0).Normalized());
        V2TestKit.Relative(ExoticPhysics.TidalStretchAt(Dormant, new Vector3D(1.0, 1.0, 1.0)), radialStretch, 1e-13);
    }

    [Fact]
    public void TidalStretch_IsMonotonicDecreasing_AndShipAccelerationScalesWithLength()
    {
        double previous = double.PositiveInfinity;
        foreach (double radius in new[] { 0.01, 0.02, 0.05, 0.1, 0.5, 1.0, 10.0 })
        {
            double tidal = ExoticPhysics.TidalStretchAt(Dormant, new Vector3D(0.0, radius, 0.0));
            Assert.True(tidal < previous, $"Прилив должен убывать с радиусом: r={radius}");
            previous = tidal;
        }

        Vector3D position = new(0.2, 0.0, 0.0);
        double shortShip = ExoticPhysics.TidalAccelerationAcrossShip(Dormant, position, 0.01 / ScaleModelV2.AuKm);
        double longShip = ExoticPhysics.TidalAccelerationAcrossShip(Dormant, position, 0.08 / ScaleModelV2.AuKm);
        V2TestKit.Close(8.0, longShip / shortShip, 1e-14);
        V2TestKit.Close(
            ExoticPhysics.DefaultShipLengthAu * ExoticPhysics.TidalStretchAt(Dormant, position),
            ExoticPhysics.TidalAccelerationAcrossShip(Dormant, position),
            1e-18);
    }

    [Fact]
    public void Bounds_And_SpaghettificationRadius_MatchDefinition()
    {
        double g = ScaleModelV2.StandardGravity;
        double spag = ExoticPhysics.SpaghettificationRadiusAu(StellarBlackHole);
        Assert.True(spag > ExoticPhysics.HorizonRadiusAu(StellarBlackHole));
        double tidalAtSpag = ExoticPhysics.TidalAccelerationAcrossShip(StellarBlackHole, new Vector3D(spag, 0.0, 0.0));
        V2TestKit.Relative(ExoticPhysics.SpaghettificationTidalAccelerationG * g, tidalAtSpag, 1e-12);
        V2TestKit.Close(2.0, ExoticPhysics.SpaghettificationRadiusAu(StellarBlackHole, 8.0 * ExoticPhysics.DefaultShipLengthAu)
            / spag, 1e-13, "радиус спагеттификации ∝ L^(1/3)");

        V2TestKit.Close(ExoticPhysics.IscoRadiusAu(StellarBlackHole),
            ExoticPhysics.MinimumStableOrbitAu(StellarBlackHole), 1e-18);
        V2TestKit.Close(2.0 * Sun.RadiusAu, ExoticPhysics.MinimumStableOrbitAu(Sun), 1e-18);
        V2TestKit.Close(2.0 * Pulsar.RadiusAu, ExoticPhysics.MinimumStableOrbitAu(Pulsar), 1e-18);
        V2TestKit.Close(ExoticPhysics.AtmosphereTopRadiusAu(Jupiter), ExoticPhysics.MinimumStableOrbitAu(Jupiter), 1e-18);

        V2TestKit.Close(0.0, ExoticPhysics.AtmosphereTopRadiusAu(Sun), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.AtmosphereTopRadiusAu(StellarBlackHole), 0.0);
        double danger = ExoticPhysics.DangerRadiusAu(StellarBlackHole);
        Assert.True(danger >= ExoticPhysics.RadiationDangerRadiusAu(StellarBlackHole));
        Assert.True(danger >= spag);
        Assert.True(danger >= ExoticPhysics.SurfaceRadiusAu(StellarBlackHole));
        Assert.True(ExoticPhysics.DangerRadiusAu(Jupiter) >= ExoticPhysics.AtmosphereTopRadiusAu(Jupiter));
        Assert.True(ExoticPhysics.DangerRadiusAu(Sun) > Sun.RadiusAu);

        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.SpaghettificationRadiusAu(StellarBlackHole, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.SpaghettificationRadiusAu(StellarBlackHole, double.NaN));
    }

    // ---------- Радиация, доза, вспышки, ветер ----------

    [Fact]
    public void RadiationAndDose_FollowInverseSquare_AndExactFluxFormula()
    {
        double luminosity = ExoticPhysics.SolarLuminosityW;
        double atOneAu = luminosity / (4.0 * Math.PI * ExoticPhysics.AuMeters * ExoticPhysics.AuMeters);
        Assert.InRange(atOneAu, 1360.0, 1362.0);

        Vector3D one = new(1.0, 0.0, 0.0);
        Vector3D two = new(2.0, 0.0, 0.0);
        Vector3D half = new(0.5, 0.0, 0.0);
        double fluxOne = ExoticPhysics.RadiationFluxAt(Sun, one);
        V2TestKit.Relative(atOneAu, fluxOne, 1e-14);
        V2TestKit.Close(0.25, ExoticPhysics.RadiationFluxAt(Sun, two) / fluxOne, 1e-15);
        V2TestKit.Close(4.0, ExoticPhysics.RadiationFluxAt(Sun, half) / fluxOne, 1e-15);

        double doseOne = ExoticPhysics.DoseRateAt(Sun, one, 0.0);
        V2TestKit.Close(fluxOne * ExoticPhysics.DoseRateSvPerGameSecondPerFlux, doseOne, 1e-18);
        V2TestKit.Close(4.0, ExoticPhysics.DoseRateAt(Sun, half, 0.0) / doseOne, 1e-15);
        V2TestKit.Relative(doseOne, ExoticPhysics.DoseRateAt(Sun, new Vector3D(-1.0, 0.0, 0.0), 0.0), 1e-15, "изотропность");

        V2TestKit.Close(0.0, ExoticPhysics.RadiationFluxAt(Dormant, one), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.DoseRateAt(Dormant, one, 0.0), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.RadiationFluxAt(Pulsar, new Vector3D(1.0, 0.0, 0.0), 0.0)
            - ExoticPhysics.RadiationFluxAt(Pulsar, new Vector3D(1.0, 0.0, 0.0)), 0.0, "вне луча поток не модулируется");
    }

    [Fact]
    public void ActiveStar_Flare_PeaksPeriodically_AndRaisesFluxAndHazardFlag()
    {
        double interval = Sun.Parameters.FlareIntervalGameSeconds;
        double duration = Sun.Parameters.FlareDurationGameSeconds;
        double peakTime = ((0.5 * duration / interval) - Sun.Parameters.FlarePhase) * interval;
        while (peakTime < 0.0)
        {
            peakTime += interval;
        }

        V2TestKit.Close(1.0, ExoticPhysics.FlareIntensityAt(Sun, peakTime), 1e-12, "пик вспышки");
        V2TestKit.Close(0.0, ExoticPhysics.FlareIntensityAt(Sun, 0.0), 1e-12, "вне окна вспышки");
        V2TestKit.Close(
            ExoticPhysics.FlareIntensityAt(Sun, peakTime),
            ExoticPhysics.FlareIntensityAt(Sun, peakTime + interval),
            1e-12,
            "вспышки периодичны");
        V2TestKit.Close(0.0, ExoticPhysics.FlareIntensityAt(StellarBlackHole, peakTime), 0.0);

        Vector3D oneAu = new(1.0, 0.0, 0.0);
        double baseFlux = ExoticPhysics.RadiationFluxAt(Sun, oneAu);
        double flareFlux = ExoticPhysics.RadiationFluxAt(Sun, oneAu, peakTime);
        V2TestKit.Relative(baseFlux * Sun.Parameters.FlareMultiplier, flareFlux, 1e-13);
        Assert.True(ExoticPhysics.FlareIntensityAt(Sun, peakTime) >= ExoticPhysics.FlareHazardIntensity01);
        Assert.True((ExoticPhysics.HazardFlagsAt(Sun, oneAu, peakTime) & ExoticHazardFlags.Flare) != 0);
        Assert.True((ExoticPhysics.HazardFlagsAt(Sun, oneAu, 0.0) & ExoticHazardFlags.Flare) == 0);

        double flareDose = ExoticPhysics.DoseRateAt(Sun, oneAu, peakTime);
        V2TestKit.Relative(baseFlux * Sun.Parameters.FlareMultiplier * ExoticPhysics.DoseRateSvPerGameSecondPerFlux,
            flareDose, 1e-13);
        Assert.True(flareDose > ExoticPhysics.RadiationLowDoseRate);
    }

    [Fact]
    public void StellarWind_FollowsInverseSquare_AndDependsOnSpeed()
    {
        Vector3D one = new(1.0, 0.0, 0.0);
        Vector3D half = new(0.5, 0.0, 0.0);
        double densityOne = ExoticPhysics.StellarWindDensityAt(Sun, one);
        V2TestKit.Close(Sun.Parameters.StellarWindDensity1AuKgM3, densityOne, 1e-30);
        V2TestKit.Close(4.0, ExoticPhysics.StellarWindDensityAt(Sun, half) / densityOne, 1e-15);
        double speed = Sun.Parameters.StellarWindSpeedKmPerSec * 1000.0;
        V2TestKit.Relative(densityOne * speed * speed, ExoticPhysics.StellarWindPressureAt(Sun, one), 1e-13);
        V2TestKit.Close(0.0, ExoticPhysics.StellarWindDensityAt(Jupiter, one), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.StellarWindPressureAt(Pulsar, one), 0.0);

        ExoticObjectDefinition hotStar = ExoticCatalog.Get(ExoticCatalog.StarOId);
        ExoticObjectDefinition coolStar = ExoticCatalog.Get(ExoticCatalog.StarMId);
        Assert.True(ExoticPhysics.StellarWindPressureAt(hotStar, one)
            > ExoticPhysics.StellarWindPressureAt(coolStar, one));
    }

    // ---------- Аккреционный диск ----------

    [Fact]
    public void AccretionDisk_TemperatureProfile_MatchesThinDiskAndPeaksAt49Over36Isco()
    {
        double inner = ExoticPhysics.DiskInnerRadiusAu(StellarBlackHole);
        double outer = ExoticPhysics.DiskOuterRadiusAu(StellarBlackHole);
        V2TestKit.Close(ExoticPhysics.IscoRadiusAu(StellarBlackHole), inner, 1e-18);
        V2TestKit.Close(20.0 * ExoticPhysics.HorizonRadiusAu(StellarBlackHole), outer, 1e-18);
        Assert.True(outer > inner);

        double peakRadius = 49.0 / 36.0 * inner;
        double peak = ExoticPhysics.AccretionDiskPeakTemperature(StellarBlackHole);
        Assert.True(peak > 1.0e6, $"Температура диска звёздной ЧД должна быть рентгеновской: {peak}");
        V2TestKit.Relative(peak, ExoticPhysics.AccretionDiskTemperature(StellarBlackHole, peakRadius), 1e-10);
        V2TestKit.Close(0.0, ExoticPhysics.AccretionDiskTemperature(StellarBlackHole, inner), 1e-12, "нулевой момент на ISCO");

        double atTwoInner = ExoticPhysics.AccretionDiskTemperature(StellarBlackHole, 2.0 * inner);
        double atOuter = ExoticPhysics.AccretionDiskTemperature(StellarBlackHole, outer);
        Assert.True(atTwoInner < peak && atTwoInner > atOuter && atOuter > 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.AccretionDiskTemperature(StellarBlackHole, inner * 0.5), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.AccretionDiskTemperature(StellarBlackHole, outer * 1.01), 0.0);

        double expectedLuminosity = 0.10 * (1.0e-8 * ExoticPhysics.SolarMassKg / ExoticPhysics.SecondsPerGameSecond)
            * ExoticPhysics.SpeedOfLightMps * ExoticPhysics.SpeedOfLightMps / ExoticPhysics.SolarLuminosityW;
        V2TestKit.Relative(expectedLuminosity, ExoticPhysics.DiskLuminositySolar(StellarBlackHole), 1e-12);
        V2TestKit.Relative(expectedLuminosity * ExoticPhysics.SolarLuminosityW,
            ExoticPhysics.LuminosityWatts(StellarBlackHole), 1e-12);

        V2TestKit.Relative(1.0, ExoticPhysics.AccretionDiskIntensity(StellarBlackHole, peakRadius), 1e-10);
        Assert.True(ExoticPhysics.AccretionDiskIntensity(StellarBlackHole, 2.0 * inner) < 1.0);
        V2TestKit.Close(0.0, ExoticPhysics.AccretionDiskIntensity(StellarBlackHole, outer * 2.0), 0.0);

        V2TestKit.Close(0.0, ExoticPhysics.DiskInnerRadiusAu(Sun), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.DiskOuterRadiusAu(Jupiter), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.AccretionDiskPeakTemperature(Dormant), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.AccretionDiskPeakTemperature(Superstar()), 0.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.AccretionDiskTemperature(StellarBlackHole, -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.AccretionDiskTemperature(StellarBlackHole, double.NaN));
    }

    [Fact]
    public void AccretionDisk_Supermassive_ColderThanStellar_AndInDiskPlaneSample()
    {
        double stellarPeak = ExoticPhysics.AccretionDiskPeakTemperature(StellarBlackHole);
        double superPeak = ExoticPhysics.AccretionDiskPeakTemperature(SupermassiveBlackHole);
        Assert.InRange(superPeak, 5_000.0, 40_000.0);
        Assert.True(superPeak < stellarPeak);

        double inner = ExoticPhysics.DiskInnerRadiusAu(SupermassiveBlackHole);
        double outer = ExoticPhysics.DiskOuterRadiusAu(SupermassiveBlackHole);
        Vector3D inPlane = new(1.5 * inner, 0.0, 0.0);
        Vector3D aboveDisk = new(1.5 * inner, 0.0, 0.2 * inner);
        Assert.True(ExoticPhysics.IsInAccretionDisk(SupermassiveBlackHole, inPlane));
        Assert.False(ExoticPhysics.IsInAccretionDisk(SupermassiveBlackHole, aboveDisk));
        Assert.False(ExoticPhysics.IsInAccretionDisk(SupermassiveBlackHole, new Vector3D(outer * 1.2, 0.0, 0.0)));

        ExoticColor innerColor = ExoticPhysics.AccretionDiskColor(StellarBlackHole, 1.5 * ExoticPhysics.DiskInnerRadiusAu(StellarBlackHole));
        ExoticColor outerColor = ExoticPhysics.AccretionDiskColor(StellarBlackHole, ExoticPhysics.DiskOuterRadiusAu(StellarBlackHole));
        Assert.True(outerColor.R > innerColor.R, "Более холодный внешний диск краснее внутреннего.");
        Assert.True(innerColor.B >= outerColor.B);

        ExoticSample sample = ExoticPhysics.SampleAt(SupermassiveBlackHole, inPlane, 0.0);
        Assert.True(sample.DiskTemperatureKelvin > 0.0);
        V2TestKit.Close(ExoticPhysics.AccretionDiskPeakTemperature(SupermassiveBlackHole),
            sample.DiskPeakTemperatureKelvin, 1e-12);
        Assert.NotEqual(ExoticColor.Black, sample.DiskColor);
        ExoticSample above = ExoticPhysics.SampleAt(SupermassiveBlackHole, aboveDisk, 0.0);
        V2TestKit.Close(0.0, above.DiskTemperatureKelvin, 0.0);
        Assert.Equal(ExoticColor.Black, above.DiskColor);
    }

    [Fact]
    public void BlackbodyColor_DependsOnTemperature()
    {
        ExoticColor cold = ExoticPhysics.BlackbodyColor(2000.0);
        ExoticColor mid = ExoticPhysics.BlackbodyColor(6500.0);
        ExoticColor hot = ExoticPhysics.BlackbodyColor(30_000.0);
        Assert.Equal(255, cold.R);
        Assert.True(cold.G < mid.G);
        Assert.True(cold.B <= 40);
        Assert.True(mid.R > 240 && mid.G > 240 && mid.B > 240);
        Assert.True(hot.B > mid.B);
        Assert.True(hot.R < mid.R);
        Assert.True(cold.G > 0);
        Assert.Equal(ExoticColor.Black, ExoticPhysics.BlackbodyColor(0.0));
        Assert.Equal(ExoticColor.Black, ExoticPhysics.BlackbodyColor(-10.0));
        Assert.Equal(ExoticColor.Black, ExoticPhysics.BlackbodyColor(double.NaN));
        Assert.Equal("#FF0000", new ExoticColor(255, 0, 0).ToHex());
    }

    // ---------- Газовый гигант ----------

    [Fact]
    public void GasGiant_AtmosphereDensityPressureAndEntryHeating()
    {
        double radius = Jupiter.RadiusAu;
        Vector3D surface = new(radius, 0.0, 0.0);
        V2TestKit.Close(Jupiter.Parameters.AtmosphereSurfaceDensityKgM3,
            ExoticPhysics.AtmosphereDensityAt(Jupiter, surface), 1e-18);
        double topRadius = ExoticPhysics.AtmosphereTopRadiusAu(Jupiter);
        V2TestKit.Close(radius * 1.05, topRadius, 1e-18);

        Vector3D aboveSurface = new(radius * 1.01, 0.0, 0.0);
        Vector3D halfTop = new(radius * 1.025, 0.0, 0.0);
        double densitySurface = ExoticPhysics.AtmosphereDensityAt(Jupiter, surface);
        double densityAbove = ExoticPhysics.AtmosphereDensityAt(Jupiter, aboveSurface);
        double densityHalfTop = ExoticPhysics.AtmosphereDensityAt(Jupiter, halfTop);
        Assert.True(densitySurface > densityAbove && densityAbove > densityHalfTop && densityHalfTop > 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.AtmosphereDensityAt(Jupiter, new Vector3D(topRadius * 1.01, 0.0, 0.0)), 0.0);
        V2TestKit.Close(Jupiter.Parameters.AtmosphereSurfaceDensityKgM3,
            ExoticPhysics.AtmosphereDensityAt(Jupiter, new Vector3D(radius * 0.999, 0.0, 0.0))
                * Math.Exp(-ScaleModelV2.AuKm * radius * 0.001 / Jupiter.Parameters.AtmosphereScaleHeightKm),
            1e-12);

        double gravityAu = ExoticPhysics.GravityMagnitudeAt(Jupiter, surface);
        double gravityMs2 = gravityAu * ExoticPhysics.AuMeters
            / (ExoticPhysics.SecondsPerGameSecond * ExoticPhysics.SecondsPerGameSecond);
        double expectedPressure = densitySurface * gravityMs2 * Jupiter.Parameters.AtmosphereScaleHeightKm * 1000.0;
        V2TestKit.Relative(expectedPressure, ExoticPhysics.AtmospherePressureAt(Jupiter, surface), 1e-12);
        Assert.InRange(expectedPressure, 5.0e4, 2.0e5);
        Assert.True(ExoticPhysics.AtmospherePressureAt(Jupiter, aboveSurface)
            < ExoticPhysics.AtmospherePressureAt(Jupiter, surface));

        double heatSlow = ExoticPhysics.EntryHeatingWPerM2(Jupiter, surface, 2000.0);
        double heatFast = ExoticPhysics.EntryHeatingWPerM2(Jupiter, surface, 4000.0);
        V2TestKit.Close(8.0, heatFast / heatSlow, 1e-13, "q ∝ v³");
        double heatDoubleNose = ExoticPhysics.EntryHeatingWPerM2(Jupiter, surface, 2000.0, 4.0);
        V2TestKit.Close(0.5, heatDoubleNose / heatSlow, 1e-13, "q ∝ 1/√R_n");
        double heatDense = ExoticPhysics.EntryHeatingFromDensity(densitySurface * 4.0, 2000.0);
        V2TestKit.Close(2.0, heatDense / heatSlow, 1e-13, "q ∝ √ρ");
        V2TestKit.Close(0.0, ExoticPhysics.EntryHeatingFromDensity(0.0, 2000.0), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.EntryHeatingFromDensity(0.1, 0.0), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.EntryHeatingWPerM2(Jupiter, new Vector3D(topRadius * 2.0, 0.0, 0.0), 4000.0), 0.0);

        V2TestKit.Close(0.0, ExoticPhysics.AtmosphereDensityAt(Sun, surface), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.AtmospherePressureAt(Sun, surface), 0.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.EntryHeatingFromDensity(-1.0, 100.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.EntryHeatingFromDensity(0.1, 100.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.EntryHeatingFromDensity(0.1, -1.0));

        Assert.True(ExoticPhysics.AtmosphereDensityAt(HotGiant, new Vector3D(HotGiant.RadiusAu, 0.0, 0.0)) > 0.0);
    }

    // ---------- Опасности ----------

    [Fact]
    public void Hazard_BlackHole_Zones_HorizonSpaghettificationAndFarSpace()
    {
        double horizon = ExoticPhysics.HorizonRadiusAu(Dormant);
        Vector3D insideHorizon = new(horizon * 0.5, 0.0, 0.0);
        Assert.Equal(ExoticHazardLevel.Lethal, ExoticPhysics.HazardLevelAt(Dormant, insideHorizon));
        ExoticHazardFlags insideFlags = ExoticPhysics.HazardFlagsAt(Dormant, insideHorizon);
        Assert.True((insideFlags & ExoticHazardFlags.Horizon) != 0);
        ExoticSample insideSample = ExoticPhysics.SampleAt(Dormant, insideHorizon, 0.0);
        Assert.True(insideSample.InsideHorizon);
        Assert.Equal(ExoticHazardLevel.Lethal, insideSample.HazardLevel);
        Assert.True(insideSample.AltitudeAu < 0.0);

        double spag = ExoticPhysics.SpaghettificationRadiusAu(Dormant);
        Vector3D spagPoint = new(spag * 0.9, 0.0, 0.0);
        Assert.Equal(ExoticHazardLevel.Critical, ExoticPhysics.HazardLevelAt(Dormant, spagPoint));
        Assert.True((ExoticPhysics.HazardFlagsAt(Dormant, spagPoint) & ExoticHazardFlags.Spaghettification) != 0);
        Assert.True((ExoticPhysics.HazardFlagsAt(Dormant, spagPoint) & ExoticHazardFlags.Horizon) == 0);

        Vector3D outsideSpag = new(spag * 2.0, 0.0, 0.0);
        Assert.Equal(ExoticHazardLevel.High, ExoticPhysics.HazardLevelAt(Dormant, outsideSpag));
        Assert.True((ExoticPhysics.HazardFlagsAt(Dormant, outsideSpag) & ExoticHazardFlags.Spaghettification) == 0);

        Vector3D farAway = new(1.0, 0.0, 0.0);
        Assert.Equal(ExoticHazardLevel.None, ExoticPhysics.HazardLevelAt(Dormant, farAway));
        Assert.Equal(ExoticHazardFlags.None, ExoticPhysics.HazardFlagsAt(Dormant, farAway));
        ExoticSample farSample = ExoticPhysics.SampleAt(Dormant, farAway, 0.0);
        Assert.False(farSample.InsideHorizon);
        Assert.Equal(ExoticHazardLevel.None, farSample.HazardLevel);
        Assert.True(farSample.GravityMagnitudeAuS2 > 0.0);
    }

    [Fact]
    public void Hazard_Radiation_LevelsIncreaseMonotonicallyTowardStar()
    {
        ExoticHazardLevel previous = ExoticHazardLevel.None;
        double[] radii = { 10.0, 1.0, 0.2, 0.05, 0.02, 0.005 };
        foreach (double radius in radii)
        {
            ExoticHazardLevel level = ExoticPhysics.HazardLevelAt(Sun, new Vector3D(radius, 0.0, 0.0), 0.0);
            Assert.True(level >= previous, $"Уровень должен расти при приближении: r={radius}");
            previous = level;
        }

        Assert.Equal(ExoticHazardLevel.None, ExoticPhysics.HazardLevelAt(Sun, new Vector3D(10.0, 0.0, 0.0), 0.0));
        Assert.Equal(ExoticHazardLevel.Low, ExoticPhysics.HazardLevelAt(Sun, new Vector3D(1.0, 0.0, 0.0), 0.0));
        Assert.Equal(ExoticHazardLevel.Moderate, ExoticPhysics.HazardLevelAt(Sun, new Vector3D(0.2, 0.0, 0.0), 0.0));
        Assert.Equal(ExoticHazardLevel.High, ExoticPhysics.HazardLevelAt(Sun, new Vector3D(0.05, 0.0, 0.0), 0.0));
        Assert.Equal(ExoticHazardLevel.Critical, ExoticPhysics.HazardLevelAt(Sun, new Vector3D(0.02, 0.0, 0.0), 0.0));
        Assert.Equal(ExoticHazardLevel.Lethal, ExoticPhysics.HazardLevelAt(Sun, new Vector3D(0.005, 0.0, 0.0), 0.0));

        Vector3D oneAu = new(1.0, 0.0, 0.0);
        Assert.True((ExoticPhysics.HazardFlagsAt(Sun, oneAu, 0.0) & ExoticHazardFlags.Radiation) != 0);
        Assert.True((ExoticPhysics.HazardFlagsAt(Sun, oneAu, 0.0) & ExoticHazardFlags.Thermal) == 0);

        Vector3D starSurface = new(Sun.RadiusAu * 1.001, 0.0, 0.0);
        Vector3D insideStar = new(Sun.RadiusAu * 0.9, 0.0, 0.0);
        Assert.Equal(ExoticHazardLevel.Lethal, ExoticPhysics.HazardLevelAt(Sun, insideStar, 0.0));
        Assert.True((ExoticPhysics.HazardFlagsAt(Sun, insideStar, 0.0) & ExoticHazardFlags.Thermal) != 0);
        Assert.True((ExoticPhysics.HazardFlagsAt(Sun, starSurface, 0.0) & ExoticHazardFlags.Thermal) == 0);
        Assert.True(ExoticPhysics.HazardLevelAt(Sun, starSurface, 0.0) >= ExoticHazardLevel.Critical);
    }

    [Fact]
    public void Hazard_GasGiant_AtmosphereCompressionZones()
    {
        double radius = Jupiter.RadiusAu;
        double top = ExoticPhysics.AtmosphereTopRadiusAu(Jupiter);
        Assert.Equal(ExoticHazardLevel.None, ExoticPhysics.HazardLevelAt(Jupiter, new Vector3D(radius * 10.0, 0.0, 0.0)));
        Assert.False(ExoticPhysics.IsInsideAtmosphere(Jupiter, new Vector3D(top * 1.01, 0.0, 0.0)));

        Vector3D upper = new(radius * 1.04, 0.0, 0.0);
        Assert.True(ExoticPhysics.IsInsideAtmosphere(Jupiter, upper));
        ExoticHazardFlags upperFlags = ExoticPhysics.HazardFlagsAt(Jupiter, upper);
        Assert.True((upperFlags & ExoticHazardFlags.Atmosphere) != 0);
        Assert.True((upperFlags & ExoticHazardFlags.Horizon) == 0);
        Assert.True((upperFlags & ExoticHazardFlags.Spaghettification) == 0);
        Assert.Equal(ExoticHazardLevel.Low, ExoticPhysics.HazardLevelAt(Jupiter, upper));

        Vector3D surface = new(radius, 0.0, 0.0);
        Assert.Equal(ExoticHazardLevel.High, ExoticPhysics.HazardLevelAt(Jupiter, surface));
        ExoticSample surfaceSample = ExoticPhysics.SampleAt(Jupiter, surface, 0.0);
        Assert.True(surfaceSample.InsideAtmosphere);
        Assert.True(surfaceSample.AtmosphereDensityKgM3 > 0.0);
        Assert.True(surfaceSample.AtmospherePressurePascal > 0.0);
        Assert.True((surfaceSample.HazardFlags & ExoticHazardFlags.Atmosphere) != 0);
        Assert.True(surfaceSample.GravityG > 2.0 && surfaceSample.GravityG < 3.0);

        Vector3D deep = new(radius * 0.8, 0.0, 0.0);
        Assert.Equal(ExoticHazardLevel.Lethal, ExoticPhysics.HazardLevelAt(Jupiter, deep));
        ExoticSample deepSample = ExoticPhysics.SampleAt(Jupiter, deep, 0.0);
        Assert.True(deepSample.AtmospherePressurePascal >= ExoticPhysics.AtmosphereLethalPressurePascal);
        Assert.True(deepSample.AltitudeAu < 0.0);
        Assert.Equal(ExoticHazardLevel.Lethal, ExoticPhysics.HazardLevelAt(Jupiter, Vector3D.Zero));
        Assert.True(ExoticPhysics.SampleAt(Jupiter, Vector3D.Zero, 0.0).InsideAtmosphere);
    }

    [Fact]
    public void Hazard_CompactObjects_SurfaceLethal_AndMagneticField()
    {
        double radius = Pulsar.RadiusAu;
        Vector3D surface = new(radius, 0.0, 0.0);
        ExoticHazardLevel surfaceLevel = ExoticPhysics.HazardLevelAt(Pulsar, surface, 0.0);
        Assert.Equal(ExoticHazardLevel.Lethal, surfaceLevel);
        Assert.True((ExoticPhysics.HazardFlagsAt(Pulsar, surface, 0.0) & ExoticHazardFlags.Thermal) != 0);

        Vector3D far = new(10.0, 0.0, 0.0);
        Assert.Equal(ExoticHazardLevel.None, ExoticPhysics.HazardLevelAt(Pulsar, far, 0.0));
        Assert.Equal(ExoticHazardFlags.None, ExoticPhysics.HazardFlagsAt(Pulsar, far, 0.0));

        double magnetarRadius = Magnetar.RadiusAu;
        Vector3D magnetarSurface = new(magnetarRadius, 0.0, 0.0);
        double magneticSurface = ExoticPhysics.MagneticFieldAt(Magnetar, magnetarSurface);
        V2TestKit.Close(Magnetar.Parameters.MagneticFieldTesla, magneticSurface, 1e-6);
        V2TestKit.Close(0.125, ExoticPhysics.MagneticFieldAt(Magnetar, new Vector3D(magnetarRadius * 2.0, 0.0, 0.0)) / magneticSurface, 1e-12);
        V2TestKit.Close(1.0 / 1000.0, ExoticPhysics.MagneticFieldAt(Magnetar, new Vector3D(magnetarRadius * 10.0, 0.0, 0.0)) / magneticSurface, 1e-12);
        V2TestKit.Close(0.0, ExoticPhysics.MagneticFieldAt(Sun, surface), 0.0);

        Assert.Equal(ExoticHazardLevel.Lethal, ExoticPhysics.HazardLevelAt(Magnetar, magnetarSurface, 0.0));
        Assert.True((ExoticPhysics.HazardFlagsAt(Magnetar, magnetarSurface, 0.0) & ExoticHazardFlags.Magnetic) != 0);
        double magneticDanger = ExoticPhysics.MagneticDangerRadiusAu(Magnetar);
        Assert.True(magneticDanger > Magnetar.RadiusAu);
        V2TestKit.Relative(ExoticPhysics.MagneticHighTesla,
            ExoticPhysics.MagneticFieldAt(Magnetar, new Vector3D(magneticDanger, 0.0, 0.0)), 1e-12);
        Assert.Equal(0.0, ExoticPhysics.MagneticDangerRadiusAu(Sun));
    }

    // ---------- SampleAt, детерминизм, валидация ----------

    [Fact]
    public void SampleAt_CombinesFieldsAndIsDeterministic()
    {
        Vector3D point = new(0.3, -0.4, 0.25);
        const double time = 17.25;
        ExoticObjectDefinition[] definitions =
        {
            StellarBlackHole,
            Pulsar,
            Magnetar,
            Jupiter,
            Sun,
        };
        foreach (ExoticObjectDefinition definition in definitions)
        {
            ExoticSample first = ExoticPhysics.SampleAt(definition, point, time);
            ExoticSample second = ExoticPhysics.SampleAt(definition, point, time);
            Assert.Equal(first, second);
            Assert.Equal(definition.Id, first.DefinitionId);
            Assert.Equal(definition.Kind, first.Kind);
            V2TestKit.Close(point.Length, first.DistanceAu, 1e-15);
            V2TestKit.Relative(ExoticPhysics.GravityMagnitudeAt(definition, point), first.GravityMagnitudeAuS2, 1e-15);
            V2TestKit.Relative(first.GravityMagnitudeAuS2 / ScaleModelV2.StandardGravity, first.GravityG, 1e-14);
            V2TestKit.Relative(ExoticPhysics.TidalAccelerationAcrossShip(definition, point), first.TidalAccelerationAuS2, 1e-14);
            V2TestKit.Relative(ExoticPhysics.RadiationFluxAt(definition, point, time), first.RadiationFluxWPerM2, 1e-14);
            V2TestKit.Relative(first.RadiationFluxWPerM2 * ExoticPhysics.DoseRateSvPerGameSecondPerFlux,
                first.DoseRateSvPerGameSecond, 1e-14);
            Assert.Equal(ExoticPhysics.PulsePhase(definition, time), first.PulsePhase);
            Assert.Equal(ExoticPhysics.HazardLevelAt(definition, point, time), first.HazardLevel);
            Assert.Equal(ExoticPhysics.HazardFlagsAt(definition, point, time), first.HazardFlags);
            Assert.True(double.IsFinite(first.GravityMagnitudeAuS2));
            Assert.True(double.IsFinite(first.RadiationFluxWPerM2));
            Assert.True(double.IsFinite(first.AtmospherePressurePascal));
        }

        ExoticSample diskSample = ExoticPhysics.SampleAt(
            SupermassiveBlackHole,
            new Vector3D(ExoticPhysics.DiskInnerRadiusAu(SupermassiveBlackHole) * 2.0, 0.0, 0.0),
            12.5);
        Assert.Equal(diskSample, ExoticPhysics.SampleAt(
            SupermassiveBlackHole,
            new Vector3D(ExoticPhysics.DiskInnerRadiusAu(SupermassiveBlackHole) * 2.0, 0.0, 0.0),
            12.5));
        Assert.True(diskSample.DiskTemperatureKelvin > 0.0);

        ExoticSample giantSample = ExoticPhysics.SampleAt(Jupiter, new Vector3D(Jupiter.RadiusAu, 0.0, 0.0), 4.0);
        Assert.True(giantSample.InsideAtmosphere);
        Assert.True(giantSample.AtmosphereDensityKgM3 > 0.0);
        Assert.True(giantSample.StellarWindDensityKgM3 == 0.0);

        ExoticSample pulsarSample = ExoticPhysics.SampleAt(Pulsar, new Vector3D(0.02, 0.0, 0.0), 0.0);
        Assert.InRange(pulsarSample.BeamVisibility, 0.0, 1.0);
        Assert.InRange(pulsarSample.PulsePhase, 0.0, 0.999999999999);
    }

    [Fact]
    public void SampleAt_Instance_SubtractsOrbitalPositionAndPreservesTimeOffset()
    {
        double period = 2.0 * Math.PI * Math.Sqrt(1.0 / ScaleModelV2.MuSun);
        var orbit = new OrbitData(0, 1.0, 0.1, 0.05, 0.2, 0.3, 0.4, period, 123UL);
        var instance = new ExoticObjectInstance
        {
            Id = 7,
            Seed = 99,
            DefinitionId = ExoticCatalog.PulsarCrabId,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Orbit = orbit,
            TimeOffsetSeconds = 3.5,
        };
        const double time = 55.0;
        Vector3D center = instance.PositionAt(time);
        V2TestKit.Close(OrbitalMechanics.PositionAt(orbit, time).X, center.X, 1e-15);
        V2TestKit.Close(OrbitalMechanics.VelocityAt(orbit, time).Length, instance.VelocityAt(time).Length, 1e-15);
        Vector3D offset = new(0.01, -0.02, 0.005);
        ExoticSample viaInstance = ExoticPhysics.SampleAt(instance, center + offset, time);
        ExoticSample direct = ExoticPhysics.SampleAt(
            ExoticCatalog.Get(ExoticCatalog.PulsarCrabId),
            offset,
            time + instance.TimeOffsetSeconds);
        Assert.Equal(direct.DefinitionId, viaInstance.DefinitionId);
        Assert.Equal(direct.Kind, viaInstance.Kind);
        Assert.Equal(direct.HazardLevel, viaInstance.HazardLevel);
        Assert.Equal(direct.HazardFlags, viaInstance.HazardFlags);
        V2TestKit.Close(direct.RelativePositionAu.X, viaInstance.RelativePositionAu.X, 1e-12);
        V2TestKit.Close(direct.RelativePositionAu.Y, viaInstance.RelativePositionAu.Y, 1e-12);
        V2TestKit.Close(direct.RelativePositionAu.Z, viaInstance.RelativePositionAu.Z, 1e-12);
        V2TestKit.Close(direct.DistanceAu, viaInstance.DistanceAu, 1e-12);
        V2TestKit.Relative(direct.RadiationFluxWPerM2, viaInstance.RadiationFluxWPerM2, 1e-12);
        V2TestKit.Close(direct.PulsePhase, viaInstance.PulsePhase, 1e-14);
        V2TestKit.Close(direct.PulsePhase, instance.SampleAt(center + offset, time).PulsePhase, 1e-14);
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        ArgumentNullException.ThrowIfNull(StellarBlackHole);
        Assert.Throws<ArgumentNullException>(() => ExoticPhysics.GravityAt(null!, Vector3D.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.GravityAt(Dormant, new Vector3D(double.NaN, 0.0, 0.0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.TidalTensorAt(Dormant, new Vector3D(0.0, double.PositiveInfinity, 0.0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.RadiationFluxAt(Sun, new Vector3D(1.0, 0.0, 0.0), double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.FlareIntensityAt(Sun, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.HazardLevelAt(Dormant, new Vector3D(1.0, 0.0, 0.0), double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.SampleAt(StellarBlackHole, new Vector3D(0.0, 0.0, double.NaN), 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExoticPhysics.SampleAt(StellarBlackHole, new Vector3D(1.0, 0.0, 0.0), double.NaN));
        Assert.Throws<ArgumentNullException>(() => ExoticPhysics.SampleAt((ExoticObjectDefinition)null!, Vector3D.Zero, 0.0));

        var invalidDefinition = new ExoticObjectDefinition { Id = "bad", MassSolar = 0.0, RadiusAu = 1.0 };
        Assert.Throws<ArgumentException>(() => ExoticPhysics.GravityAt(invalidDefinition, new Vector3D(1.0, 0.0, 0.0)));
        var invalidRadius = new ExoticObjectDefinition { Id = "bad2", MassSolar = 1.0, RadiusAu = -1.0 };
        Assert.Throws<ArgumentException>(() => ExoticPhysics.SurfaceRadiusAu(invalidRadius));
    }

    private static ExoticObjectDefinition Superstar()
    {
        // Объект-звезда без диска: проверяем, что аккреционные методы возвращают 0 для не-ЧД.
        return Sun;
    }
}
