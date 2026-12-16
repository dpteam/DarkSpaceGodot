using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Exotic;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Инварианты пульсаров/магнетаров/кварковых звёзд: фаза вращения, лучи, импульсы, поле.</summary>
public sealed class ExoticPulsarTests
{
    private static readonly ExoticObjectDefinition Pulsar = ExoticCatalog.Get(ExoticCatalog.PulsarCrabId);
    private static readonly ExoticObjectDefinition Magnetar = ExoticCatalog.Get(ExoticCatalog.MagnetarId);
    private static readonly ExoticObjectDefinition QuarkStar = ExoticCatalog.Get(ExoticCatalog.QuarkStarId);
    private static readonly ExoticObjectDefinition Sun = ExoticCatalog.Get(ExoticCatalog.StarGId);

    private static ExoticObjectDefinition TestPulsar(double period = 2.0, double phase = 0.0)
    {
        return new ExoticObjectDefinition
        {
            Id = "test-pulsar",
            Name = "Тестовый пульсар",
            Kind = ExoticObjectKind.Pulsar,
            MassSolar = 1.4,
            RadiusAu = 12.0 / ScaleModelV2.AuKm,
            Parameters = new ExoticParameters
            {
                LuminositySolar = 1.0,
                TemperatureKelvin = 1.0e6,
                SpinPeriodGameSeconds = period,
                SpinPhaseAtEpoch = phase,
                MagneticAxisTiltRadians = Math.PI / 2.0,
                BeamHalfAngleRadians = 0.1,
                BeamLuminosityFactor = 9.0,
                MagneticFieldTesla = 1.0e8,
            },
        };
    }

    [Fact]
    public void PulsePhase_IsDeterministicPeriodic_AndAdvancesWithTime()
    {
        ExoticObjectDefinition pulsar = TestPulsar(2.0, 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.PulsePhase(pulsar, 0.0), 1e-15);
        V2TestKit.Close(0.25, ExoticPhysics.PulsePhase(pulsar, 0.5), 1e-15);
        V2TestKit.Close(0.5, ExoticPhysics.PulsePhase(pulsar, 1.0), 1e-15);
        V2TestKit.Close(0.75, ExoticPhysics.PulsePhase(pulsar, -0.5), 1e-15, "отрицательное время заворачивается");
        V2TestKit.Close(0.0, ExoticPhysics.PulsePhase(pulsar, 2.0), 1e-15);
        V2TestKit.Close(0.125, ExoticPhysics.PulsePhase(pulsar, 22.25), 1e-13, "фаза периодична по T=2");

        double previous = -1.0;
        for (int i = 0; i < 20; i++)
        {
            double t = i * 0.37;
            double phase = ExoticPhysics.PulsePhase(Pulsar, t);
            Assert.InRange(phase, 0.0, 0.999999999999);
            V2TestKit.Close(phase, ExoticPhysics.PulsePhase(Pulsar, t + Pulsar.Parameters.SpinPeriodGameSeconds), 1e-10);
            Assert.Equal(phase, ExoticPhysics.PulsePhase(Pulsar, t));
            if (previous >= 0.0)
            {
                Assert.True(phase != previous || t == 0.0);
            }

            previous = phase;
        }

        V2TestKit.Close(Pulsar.Parameters.SpinPhaseAtEpoch, ExoticPhysics.PulsePhase(Pulsar, 0.0), 1e-15);
        V2TestKit.Close(0.0, ExoticPhysics.PulsePhase(Sun, 123.0), 0.0, "невращающаяся звезда имеет фазу 0");
    }

    [Fact]
    public void BeamAxis_RotatesWithPhase_InclinedFromSpinAxis()
    {
        ExoticObjectDefinition pulsar = TestPulsar(2.0, 0.0);
        Vector3D axis0 = ExoticPhysics.BeamAxis(pulsar, 0.0);
        V2TestKit.Close(1.0, axis0.X, 1e-12);
        V2TestKit.Close(0.0, axis0.Y, 1e-12);
        V2TestKit.Close(0.0, axis0.Z, 1e-12);
        V2TestKit.Close(1.0, axis0.Length, 1e-12);

        Vector3D axisQuarter = ExoticPhysics.BeamAxis(pulsar, 0.5);
        V2TestKit.Close(0.0, axisQuarter.X, 1e-12);
        V2TestKit.Close(1.0, axisQuarter.Y, 1e-12);

        Vector3D axisHalf = ExoticPhysics.BeamAxis(pulsar, 1.0);
        V2TestKit.Close(-1.0, axisHalf.X, 1e-12);
        V2TestKit.Close(-axis0.X, ExoticPhysics.BeamAxis(pulsar, 0.0, opposite: true).X, 1e-12);
        V2TestKit.Close(-axis0.Y, ExoticPhysics.BeamAxis(pulsar, 0.0, opposite: true).Y, 1e-12);
        V2TestKit.Close(-axis0.Z, ExoticPhysics.BeamAxis(pulsar, 0.0, opposite: true).Z, 1e-12);

        foreach (ExoticObjectDefinition compact in new[] { Pulsar, Magnetar, QuarkStar })
        {
            foreach (double t in new[] { 0.0, 0.13, 1.7, 42.0 })
            {
                Vector3D axis = ExoticPhysics.BeamAxis(compact, t);
                V2TestKit.Close(1.0, axis.Length, 1e-12, "магнитная ось единичной длины");
                Assert.Equal(axis.X, ExoticPhysics.BeamAxis(compact, t).X);
                Assert.Equal(axis.Y, ExoticPhysics.BeamAxis(compact, t).Y);
                Assert.Equal(axis.Z, ExoticPhysics.BeamAxis(compact, t).Z);
            }
        }
    }

    [Fact]
    public void BeamVisibility_IsPeriodicAndPassesObserverPeriodically()
    {
        ExoticObjectDefinition pulsar = TestPulsar(2.0, 0.0);
        Vector3D x = new(1.0, 0.0, 0.0);
        Vector3D y = new(0.0, 1.0, 0.0);

        V2TestKit.Close(1.0, ExoticPhysics.BeamVisibility(pulsar, x, 0.0), 1e-12, "ось смотрит на наблюдателя");
        V2TestKit.Close(0.0, ExoticPhysics.BeamVisibility(pulsar, x, 0.5), 1e-12, "луч ушёл от наблюдателя");
        V2TestKit.Close(1.0, ExoticPhysics.BeamVisibility(pulsar, x, 1.0), 1e-12, "противоположный полюс");
        V2TestKit.Close(0.0, ExoticPhysics.BeamVisibility(pulsar, y, 0.0), 1e-12);
        V2TestKit.Close(1.0, ExoticPhysics.BeamVisibility(pulsar, y, 0.5), 1e-12, "поворот на четверть периода");
        V2TestKit.Close(0.0, ExoticPhysics.BeamVisibility(pulsar, new Vector3D(0.0, 0.0, 1.0), 0.0), 1e-12);
        V2TestKit.Close(0.0, ExoticPhysics.BeamVisibility(pulsar, Vector3D.Zero, 0.0), 0.0);

        double tPeriod = 2.0;
        foreach (double t in new[] { 0.0, 0.17, 0.5, 0.83, 1.0, 1.37 })
        {
            double value = ExoticPhysics.BeamVisibility(pulsar, x, t);
            Assert.InRange(value, 0.0, 1.0);
            V2TestKit.Close(value, ExoticPhysics.BeamVisibility(pulsar, x, t + tPeriod), 1e-12);
            V2TestKit.Close(value, ExoticPhysics.BeamVisibilityAt(pulsar, x * 3.0, t), 1e-12, "видимость не зависит от расстояния");
        }

        // Между импульсами (фаза четверти периода) видимость ровно ноль.
        Assert.Equal(0.0, ExoticPhysics.BeamVisibility(pulsar, x, 0.5));
        // Внутри конуса на половине угла видимость между 0 и 1.
        double tilt = 0.05;
        Vector3D inside = new(Math.Cos(tilt), Math.Sin(tilt), 0.0);
        double partial = ExoticPhysics.BeamVisibility(pulsar, inside, 0.0);
        Assert.InRange(partial, 0.001, 0.999);

        V2TestKit.Close(0.0, ExoticPhysics.BeamVisibility(Sun, x, 0.0), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.BeamVisibility(PulsarCrabNoBeam(), x, 0.0), 0.0);
    }

    [Fact]
    public void CatalogPulsar_EmitsPulsesPeriodically_AndDeterministically()
    {
        Vector3D observer = new(0.6, 0.7, 0.39051248379533276);
        double period = Pulsar.Parameters.SpinPeriodGameSeconds;
        const int samples = 4000;
        double[] firstRun = new double[samples];
        double[] secondRun = new double[samples];
        double max = 0.0;
        int visibleSamples = 0;
        for (int i = 0; i < samples; i++)
        {
            double t = i * (4.0 * period / samples);
            firstRun[i] = ExoticPhysics.BeamVisibility(Pulsar, observer, t);
            secondRun[i] = ExoticPhysics.BeamVisibility(Pulsar, observer, t);
            max = Math.Max(max, firstRun[i]);
            if (firstRun[i] > 0.0)
            {
                visibleSamples++;
            }

            V2TestKit.Close(firstRun[i], ExoticPhysics.BeamVisibility(Pulsar, observer, t + period), 1e-10,
                "периодичность с периодом вращения");
        }

        Assert.Equal(firstRun, secondRun);
        Assert.True(max > 0.9, $"Луч должен достигать наблюдателя за оборот: max={max}");
        Assert.InRange(visibleSamples, 1, samples - 1);
        Assert.True(visibleSamples < samples / 2, "Луч виден только часть периода.");

        // Второй оборот полностью повторяет первый (два независимых прогона).
        for (int i = 0; i < 200; i++)
        {
            double t = i * (period / 200.0);
            V2TestKit.Close(
                ExoticPhysics.BeamVisibility(Pulsar, observer, t),
                ExoticPhysics.BeamVisibility(Pulsar, observer, t + period),
                1e-10);
        }
    }

    [Fact]
    public void PulsarBeam_ModulatesFluxAndDose_InverseSquarePreserved()
    {
        ExoticObjectDefinition pulsar = TestPulsar(2.0, 0.0);
        Vector3D alignedOne = new(1.0, 0.0, 0.0);
        Vector3D alignedTwo = new(2.0, 0.0, 0.0);
        Vector3D perpendicular = new(0.0, 1.0, 0.0);

        double baseFlux = ExoticPhysics.RadiationFluxAt(pulsar, alignedOne, 0.5);
        double alignedFlux = ExoticPhysics.RadiationFluxAt(pulsar, alignedOne, 0.0);
        double perpendicularFlux = ExoticPhysics.RadiationFluxAt(pulsar, perpendicular, 0.0);
        V2TestKit.Relative(baseFlux * (1.0 + pulsar.Parameters.BeamLuminosityFactor), alignedFlux, 1e-12);
        V2TestKit.Relative(ExoticPhysics.RadiationFluxAt(pulsar, alignedOne), perpendicularFlux, 1e-12);
        V2TestKit.Close(0.25, ExoticPhysics.RadiationFluxAt(pulsar, alignedTwo, 0.0) / alignedFlux, 1e-12);
        V2TestKit.Close(0.25, ExoticPhysics.DoseRateAt(pulsar, alignedTwo, 0.0)
            / ExoticPhysics.DoseRateAt(pulsar, alignedOne, 0.0), 1e-12);

        Vector3D direction = ExoticPhysics.BeamAxis(Pulsar, 0.0);
        Vector3D farAlongBeam = direction * 0.01;
        V2TestKit.Close(1.0, ExoticPhysics.BeamVisibilityAt(Pulsar, farAlongBeam, 0.0), 1e-12);
        double stereoFlux = ExoticPhysics.RadiationFluxAt(Pulsar, farAlongBeam, 0.0);
        double stereoBase = ExoticPhysics.RadiationFluxAt(Pulsar, farAlongBeam);
        V2TestKit.Relative(stereoBase * (1.0 + Pulsar.Parameters.BeamLuminosityFactor), stereoFlux, 1e-12);
    }

    [Fact]
    public void MagneticField_IsDipole_InverseCube()
    {
        double radius = Magnetar.RadiusAu;
        Vector3D surface = new(radius, 0.0, 0.0);
        double atSurface = ExoticPhysics.MagneticFieldAt(Magnetar, surface);
        V2TestKit.Close(Magnetar.Parameters.MagneticFieldTesla, atSurface, 1e-4);
        V2TestKit.Close(0.125, ExoticPhysics.MagneticFieldAt(Magnetar, new Vector3D(radius * 2.0, 0.0, 0.0)) / atSurface, 1e-12);
        V2TestKit.Close(1.0 / 1000.0, ExoticPhysics.MagneticFieldAt(Magnetar, new Vector3D(radius * 10.0, 0.0, 0.0)) / atSurface, 1e-12);

        double pulsarField = ExoticPhysics.MagneticFieldAt(Pulsar, new Vector3D(Pulsar.RadiusAu, 0.0, 0.0));
        V2TestKit.Close(Pulsar.Parameters.MagneticFieldTesla, pulsarField, 1e-5);
        Assert.True(atSurface > pulsarField * 100.0);
        V2TestKit.Close(0.0, ExoticPhysics.MagneticFieldAt(Sun, surface), 0.0);
        V2TestKit.Close(0.0, ExoticPhysics.MagneticFieldAt(Magnetar, Vector3D.Zero), 0.0);
    }

    [Fact]
    public void QuarkStar_IsDeterministicAndHazardousNearSurface()
    {
        Vector3D surface = new(QuarkStar.RadiusAu, 0.0, 0.0);
        ExoticSample first = ExoticPhysics.SampleAt(QuarkStar, surface, 7.25);
        ExoticSample second = ExoticPhysics.SampleAt(QuarkStar, surface, 7.25);
        Assert.Equal(first, second);
        Assert.Equal(ExoticObjectKind.QuarkStar, first.Kind);
        Assert.Equal(ExoticHazardLevel.Lethal, first.HazardLevel);
        double period = QuarkStar.Parameters.SpinPeriodGameSeconds;
        V2TestKit.Close(first.PulsePhase, ExoticPhysics.PulsePhase(QuarkStar, 7.25 + period), 1e-12);
        Assert.InRange(first.BeamVisibility, 0.0, 1.0);
        Vector3D axis = ExoticPhysics.BeamAxis(QuarkStar, 7.25);
        V2TestKit.Close(1.0, ExoticPhysics.BeamVisibility(QuarkStar, axis, 7.25), 1e-12);

        ExoticObjectDefinition silentMagnetar = Magnetar with
        {
            Parameters = Magnetar.Parameters with { BeamHalfAngleRadians = 0.0 },
        };
        V2TestKit.Close(0.0, ExoticPhysics.BeamVisibility(silentMagnetar, axis, 0.0), 0.0, "без конуса лучей нет");
    }

    private static ExoticObjectDefinition PulsarCrabNoBeam()
    {
        return Pulsar with
        {
            Parameters = Pulsar.Parameters with { BeamHalfAngleRadians = 0.0 },
        };
    }
}
