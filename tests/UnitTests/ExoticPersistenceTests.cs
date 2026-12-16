using System;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Exotic;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты экземпляров на орбите, JSON round-trip и отбраковки повреждённых данных.</summary>
public sealed class ExoticPersistenceTests
{
    private static ExoticObjectInstance FixedInstance()
    {
        return new ExoticObjectInstance
        {
            Id = 42,
            Seed = 7,
            DefinitionId = ExoticCatalog.BlackHoleStellarId,
            GalaxyIndex = 1,
            SystemIndex = 2,
            LocalPositionAu = new Vector3D(1.5, -2.5, 3.5),
            TimeOffsetSeconds = 4.25,
        };
    }

    private static ExoticObjectInstance OrbitingInstance()
    {
        double period = Astro.OrbitalPeriod(ScaleModelV2.MuSun, 1.5);
        var orbit = new OrbitData(0, 1.5, 0.2, 0.05, 0.1, 0.2, 0.3, period, 999UL);
        return new ExoticObjectInstance
        {
            Id = ulong.MaxValue,
            Seed = 123,
            DefinitionId = ExoticCatalog.PulsarCrabId,
            GalaxyIndex = 0,
            SystemIndex = 0,
            LocalPositionAu = Vector3D.Zero,
            Orbit = orbit,
            TimeOffsetSeconds = -2.5,
        };
    }

    [Fact]
    public void FixedInstance_UsesLocalPosition_AndZeroVelocity()
    {
        ExoticObjectInstance instance = FixedInstance();
        Vector3D position = instance.PositionAt(123.0);
        Assert.Equal(new Vector3D(1.5, -2.5, 3.5), position);
        Assert.Equal(Vector3D.Zero, instance.VelocityAt(123.0));
        Assert.False(instance.HasOrbit);
        Assert.Equal(ExoticCatalog.Get(ExoticCatalog.BlackHoleStellarId), instance.Definition);

        ExoticSample viaInstance = instance.SampleAt(new Vector3D(2.5, -2.5, 3.5), 10.0);
        ExoticSample direct = ExoticPhysics.SampleAt(instance.Definition, new Vector3D(1.0, 0.0, 0.0), 14.25);
        Assert.Equal(direct, viaInstance);
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.PositionAt(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.VelocityAt(double.PositiveInfinity));
    }

    [Fact]
    public void OrbitingInstance_FollowsKepler_AndSamplesRelativeToMovingCenter()
    {
        ExoticObjectInstance instance = OrbitingInstance();
        Assert.True(instance.HasOrbit);
        OrbitData orbit = instance.Orbit!;
        foreach (double time in new[] { 0.0, 25.0, 300.0, -40.0 })
        {
            Vector3D expectedPosition = OrbitalMechanics.PositionAt(orbit, time);
            Vector3D expectedVelocity = OrbitalMechanics.VelocityAt(orbit, time);
            Vector3D actualPosition = instance.PositionAt(time);
            Vector3D actualVelocity = instance.VelocityAt(time);
            V2TestKit.Close(expectedPosition.X, actualPosition.X, 1e-15);
            V2TestKit.Close(expectedPosition.Y, actualPosition.Y, 1e-15);
            V2TestKit.Close(expectedPosition.Z, actualPosition.Z, 1e-15);
            V2TestKit.Close(expectedVelocity.Length, actualVelocity.Length, 1e-15);
        }

        const double sampleTime = 77.0;
        Vector3D center = instance.PositionAt(sampleTime);
        Vector3D offset = new(0.01, 0.02, -0.03);
        ExoticSample viaInstance = instance.SampleAt(center + offset, sampleTime);
        ExoticSample direct = ExoticPhysics.SampleAt(
            instance.Definition,
            offset,
            sampleTime + instance.TimeOffsetSeconds);
        Assert.Equal(direct.DefinitionId, viaInstance.DefinitionId);
        Assert.Equal(direct.Kind, viaInstance.Kind);
        Assert.Equal(direct.HazardLevel, viaInstance.HazardLevel);
        V2TestKit.Close(direct.RelativePositionAu.X, viaInstance.RelativePositionAu.X, 1e-12);
        V2TestKit.Close(direct.RelativePositionAu.Y, viaInstance.RelativePositionAu.Y, 1e-12);
        V2TestKit.Close(direct.RelativePositionAu.Z, viaInstance.RelativePositionAu.Z, 1e-12);
        V2TestKit.Relative(direct.RadiationFluxWPerM2, viaInstance.RadiationFluxWPerM2, 1e-12);
        V2TestKit.Close(direct.PulsePhase, viaInstance.PulsePhase, 1e-14);

        var missing = instance with { DefinitionId = "missing-object" };
        Assert.Throws<KeyNotFoundException>(() => _ = missing.Definition);
        Assert.Throws<KeyNotFoundException>(() => missing.SampleAt(Vector3D.Zero, 0.0));
    }

    [Fact]
    public void SaveState_JsonRoundTrip_PreservesInstancesAndOrbits()
    {
        ExoticObjectInstance fixedInstance = FixedInstance();
        ExoticObjectInstance orbiting = OrbitingInstance();
        ExoticSaveState state = ExoticSaveState.FromInstances(new[] { fixedInstance, orbiting });
        Assert.Equal(ExoticSaveState.CurrentSchemaVersion, state.SchemaVersion);
        string json = state.ToJson();
        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"definitionId\":\"bh-stellar\"", json);

        ExoticSaveState parsed = ExoticSaveState.FromJson(json);
        Assert.Equal(json, parsed.ToJson());
        var restored = parsed.ToInstances();
        Assert.Equal(2, restored.Count);

        ExoticObjectInstance first = restored[0];
        Assert.Equal(fixedInstance.Id, first.Id);
        Assert.Equal(fixedInstance.Seed, first.Seed);
        Assert.Equal(fixedInstance.DefinitionId, first.DefinitionId);
        Assert.Equal(fixedInstance.GalaxyIndex, first.GalaxyIndex);
        Assert.Equal(fixedInstance.SystemIndex, first.SystemIndex);
        Assert.Equal(fixedInstance.LocalPositionAu, first.LocalPositionAu);
        V2TestKit.Close(fixedInstance.TimeOffsetSeconds, first.TimeOffsetSeconds, 1e-15);
        Assert.Null(first.Orbit);

        ExoticObjectInstance second = restored[1];
        Assert.Equal(ulong.MaxValue, second.Id);
        Assert.Equal(orbiting.DefinitionId, second.DefinitionId);
        Assert.NotNull(second.Orbit);
        OrbitData sourceOrbit = orbiting.Orbit!;
        OrbitData restoredOrbit = second.Orbit!;
        Assert.Equal(sourceOrbit.BodyIndex, restoredOrbit.BodyIndex);
        V2TestKit.Close(sourceOrbit.SemiMajorAxis, restoredOrbit.SemiMajorAxis, 1e-15);
        V2TestKit.Close(sourceOrbit.Eccentricity, restoredOrbit.Eccentricity, 1e-15);
        V2TestKit.Close(sourceOrbit.Inclination, restoredOrbit.Inclination, 1e-15);
        V2TestKit.Close(sourceOrbit.LongitudeOfAscendingNode, restoredOrbit.LongitudeOfAscendingNode, 1e-15);
        V2TestKit.Close(sourceOrbit.ArgumentOfPeriapsis, restoredOrbit.ArgumentOfPeriapsis, 1e-15);
        V2TestKit.Close(sourceOrbit.MeanAnomalyAtEpoch, restoredOrbit.MeanAnomalyAtEpoch, 1e-15);
        V2TestKit.Close(sourceOrbit.PeriodSeconds, restoredOrbit.PeriodSeconds, 1e-12);
        Assert.Equal(sourceOrbit.Seed, restoredOrbit.Seed);
        V2TestKit.Close(orbiting.TimeOffsetSeconds, second.TimeOffsetSeconds, 1e-15);
        Vector3D before = orbiting.PositionAt(50.0);
        Vector3D after = second.PositionAt(50.0);
        V2TestKit.Close(before.X, after.X, 1e-15);
        V2TestKit.Close(before.Y, after.Y, 1e-15);
        V2TestKit.Close(before.Z, after.Z, 1e-15);

        Assert.True(ExoticSaveState.TryFromJson(json, out ExoticSaveState? tryParsed));
        Assert.NotNull(tryParsed);
        Assert.Equal(json, tryParsed!.ToJson());
        Assert.False(ExoticSaveState.TryFromJson("broken", out _));
        Assert.False(ExoticSaveState.TryFromJson(null, out _));
        Assert.False(ExoticSaveState.TryFromJson("   ", out _));
    }

    [Fact]
    public void SaveState_EmptyInstances_RoundTrip()
    {
        ExoticSaveState state = ExoticSaveState.FromInstances(Array.Empty<ExoticObjectInstance>());
        string json = state.ToJson();
        ExoticSaveState parsed = ExoticSaveState.FromJson(json);
        Assert.Empty(parsed.ToInstances());
        Assert.Equal(json, parsed.ToJson());
    }

    [Fact]
    public void SaveState_FromInstances_RejectsNullAndDuplicates()
    {
        Assert.Throws<ArgumentNullException>(() => ExoticSaveState.FromInstances(null!));
        var duplicate = new[] { FixedInstance(), FixedInstance() };
        Assert.Throws<InvalidDataException>(() => ExoticSaveState.FromInstances(duplicate));
        var badDefinition = new ExoticObjectInstance
        {
            Id = 1,
            DefinitionId = "unknown",
            LocalPositionAu = Vector3D.Zero,
        };
        Assert.Throws<InvalidDataException>(() => ExoticSaveState.FromInstances(new[] { badDefinition }));
    }

    [Fact]
    public void SaveState_Json_RejectsNullAndBrokenInput()
    {
        Assert.Throws<ArgumentNullException>(() => ExoticSaveState.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => ExoticSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => ExoticSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => ExoticSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => ExoticSaveState.FromJson("not-json"));
        Assert.Throws<InvalidDataException>(() => ExoticSaveState.FromJson("[]"));
        Assert.Throws<InvalidDataException>(() => ExoticSaveState.FromJson("{}"));
    }

    [Theory]
    [InlineData("{\"schemaVersion\":2,\"instances\":[]}")]
    [InlineData("{\"schemaVersion\":0,\"instances\":[]}")]
    [InlineData("{\"schemaVersion\":1}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":null}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[null]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":0,\"definitionId\":\"bh-stellar\",\"galaxyIndex\":0,\"systemIndex\":0}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"\",\"galaxyIndex\":0,\"systemIndex\":0}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"galaxyIndex\":0,\"systemIndex\":0}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"no-such\",\"galaxyIndex\":0,\"systemIndex\":0}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"bh-stellar\",\"galaxyIndex\":-1,\"systemIndex\":0}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"bh-stellar\",\"galaxyIndex\":0,\"systemIndex\":-1}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"bh-stellar\",\"galaxyIndex\":0,\"systemIndex\":0},{\"id\":1,\"definitionId\":\"star-g\",\"galaxyIndex\":0,\"systemIndex\":0}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"pulsar-crab\",\"galaxyIndex\":0,\"systemIndex\":0,\"orbit\":{\"bodyIndex\":0,\"semiMajorAxisAu\":1,\"eccentricity\":1,\"inclination\":0,\"longitudeOfAscendingNode\":0,\"argumentOfPeriapsis\":0,\"meanAnomalyAtEpoch\":0,\"periodSeconds\":600,\"seed\":1}}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"pulsar-crab\",\"galaxyIndex\":0,\"systemIndex\":0,\"orbit\":{\"bodyIndex\":0,\"semiMajorAxisAu\":1,\"eccentricity\":-0.1,\"inclination\":0,\"longitudeOfAscendingNode\":0,\"argumentOfPeriapsis\":0,\"meanAnomalyAtEpoch\":0,\"periodSeconds\":600,\"seed\":1}}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"pulsar-crab\",\"galaxyIndex\":0,\"systemIndex\":0,\"orbit\":{\"bodyIndex\":0,\"semiMajorAxisAu\":0,\"eccentricity\":0.1,\"inclination\":0,\"longitudeOfAscendingNode\":0,\"argumentOfPeriapsis\":0,\"meanAnomalyAtEpoch\":0,\"periodSeconds\":600,\"seed\":1}}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"pulsar-crab\",\"galaxyIndex\":0,\"systemIndex\":0,\"orbit\":{\"bodyIndex\":0,\"semiMajorAxisAu\":1,\"eccentricity\":0.1,\"inclination\":0,\"longitudeOfAscendingNode\":0,\"argumentOfPeriapsis\":0,\"meanAnomalyAtEpoch\":0,\"periodSeconds\":0,\"seed\":1}}]}")]
    [InlineData("{\"schemaVersion\":1,\"instances\":[{\"id\":1,\"definitionId\":\"pulsar-crab\",\"galaxyIndex\":0,\"systemIndex\":0,\"orbit\":{\"bodyIndex\":-2,\"semiMajorAxisAu\":1,\"eccentricity\":0.1,\"inclination\":0,\"longitudeOfAscendingNode\":0,\"argumentOfPeriapsis\":0,\"meanAnomalyAtEpoch\":0,\"periodSeconds\":600,\"seed\":1}}]}")]
    public void SaveState_FromJson_RejectsCorruptedOrInvalidData(string json)
    {
        Assert.Throws<InvalidDataException>(() => ExoticSaveState.FromJson(json));
        Assert.False(ExoticSaveState.TryFromJson(json, out _));
    }

    [Fact]
    public void SaveState_DirectValidate_RejectsBrokenState()
    {
        var state = new ExoticSaveState { SchemaVersion = 1, Instances = null };
        Assert.Throws<InvalidDataException>(() => state.Validate());
        Assert.Throws<InvalidDataException>(() => state.ToInstances());

        var wrongVersion = new ExoticSaveState { SchemaVersion = 99, Instances = new() };
        Assert.Throws<InvalidDataException>(() => wrongVersion.Validate());
    }
}
