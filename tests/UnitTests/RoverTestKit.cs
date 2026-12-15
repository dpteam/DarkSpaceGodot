using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Rover;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class RoverTestKit
{
    public const ulong SiteSeed = 0x51A7UL;
    public const ulong PlanetSeed = 0xBADC0FFEEUL;
    public const double Tick = RoverConfig.RecommendedTickSeconds;

    public static PlanetData CreatePlanet(PlanetType type, ulong seed = PlanetSeed)
    {
        double gravity = Math.Round(ScaleModelV2.PlanetSurfaceGravityG(type), 2);
        return new PlanetData(
            $"Test {type}",
            type,
            gravity,
            "test atmosphere",
            15.0,
            false,
            false,
            false,
            Array.Empty<string>(),
            "test planet",
            seed);
    }

    public static RoverContext CreateContext(
        PlanetType type,
        ulong planetSeed = PlanetSeed,
        ulong siteSeed = SiteSeed,
        double latitudeDeg = 0.0,
        double longitudeDeg = 0.0)
    {
        PlanetData planet = CreatePlanet(type, planetSeed);
        double lat = latitudeDeg * (Math.PI / 180.0);
        double lon = longitudeDeg * (Math.PI / 180.0);
        double cosLat = Math.Cos(lat);
        Vector3D direction = new(cosLat * Math.Cos(lon), cosLat * Math.Sin(lon), Math.Sin(lat));
        double elevationKm = type == PlanetType.GasGiant ? 0.0 : PlanetTerrain.ElevationKm(planet, direction);
        var site = new LandingSite(
            latitudeDeg,
            longitudeDeg,
            0.0,
            direction,
            elevationKm,
            siteSeed,
            LandingSiteKind.OpenGround);
        return new RoverContext(planet, site);
    }

    public static RoverStepResult StepMany(
        RoverState state,
        RoverInput input,
        RoverContext context,
        int ticks,
        double dt = Tick,
        RoverConfig? config = null)
    {
        RoverStepResult last = RoverStepResult.Invalid("Тик не выполнялся.");
        for (int i = 0; i < ticks; i++)
        {
            last = RoverSystem.Step(state, input, dt, context, config);
        }

        return last;
    }

    public static void Close(double expected, double actual, double tolerance = 1e-6)
    {
        Assert.True(
            Math.Abs(expected - actual) <= tolerance,
            $"Ожидалось {expected}, получено {actual} (допуск {tolerance}).");
    }

    public static int CargoCount(RoverState state, int itemId) => state.Cargo.CountOf(itemId);

    public static int PersonalCount(InventorySystem inventory, int itemId) => inventory.Personal.Container.CountOf(itemId);
}
