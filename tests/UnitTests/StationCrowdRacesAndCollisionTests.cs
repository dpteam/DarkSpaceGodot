using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Population;
using DarkSpace.Core.Station.Crowd;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Issue #3 (комментарий 17): на станции должны быть разные расы, роботы — меньшинство,
/// а у жителей — мягкие коллизии с игроком и мебелью, не блокирующие проход.
/// </summary>
public sealed class StationCrowdRacesAndCollisionTests
{
    private const ulong Seed = 0x4F4459414C555441UL; // "ODYALUTA" — сид хаба по умолчанию
    private const float Epsilon = 0.002f;

    [Fact]
    public void DefaultPlan_HasDiverseRaces_AndRobotsAreMinority()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        var counts = new Dictionary<RaceArchetype, int>();
        var bodies = new HashSet<StationCrowdBody>();
        foreach (StationCrowdResident resident in plan.Residents)
        {
            counts.TryGetValue(resident.Race, out int count);
            counts[resident.Race] = count + 1;
            bodies.Add(resident.Body);
            Assert.Equal(StationCrowdRaceCatalog.BodyOf(resident.Race), resident.Body);
            Assert.InRange(resident.HeightScale, 0.90f, 1.12f);
            Assert.InRange(resident.WidthScale, 0.70f, 1.10f);
        }

        Assert.True(counts.Count >= 5, $"Слишком мало рас в толпе: {counts.Count}.");
        Assert.True(bodies.Count >= 4, "Должны встречаться все четыре силуэта (люди, ксеносы, машины, энергия).");
        Assert.True(counts.TryGetValue(RaceArchetype.Human, out int humans) && humans > plan.Density / 3,
            "Люди должны оставаться самой заметной группой.");
        Assert.True(counts.TryGetValue(RaceArchetype.Synthetic, out int synthetics));
        Assert.InRange(synthetics, 1, plan.Density / 5);
        Assert.True(humans > synthetics * 3, "Роботов не должно быть столько же, сколько людей.");
    }

    [Fact]
    public void PopulationPlan_SharesAreCopied_AndEveryResidentUsesAKnownRace()
    {
        PopulationPlan population = PopulationRules.BuildPlan(PopulationTestKit.Station());
        StationCrowdPlan plan = StationCrowdPlan.BuildForPopulation(population, Seed);

        Assert.Equal(population.SlotCount, plan.PopulationSlotCount);
        Assert.Equal(population.Races.Count, plan.RaceShares.Count);
        var known = new HashSet<RaceArchetype>();
        for (int i = 0; i < population.Races.Count; i++)
        {
            Assert.Equal(population.Races[i].Archetype, plan.RaceShares[i].Race);
            Assert.Equal(population.Races[i].SharePermille, plan.RaceShares[i].SharePermille);
            known.Add(population.Races[i].Archetype);
        }

        Assert.All(plan.Residents, resident => Assert.Contains(resident.Race, known));
        Assert.All(plan.Residents, resident => Assert.InRange(resident.PopulationSlot, 0, population.SlotCount - 1));

        int synthetics = 0;
        foreach (StationCrowdResident resident in plan.Residents)
        {
            if (resident.Race == RaceArchetype.Synthetic)
            {
                synthetics++;
            }
        }

        Assert.True(plan.RaceShares.Count >= 2, "Станция должна быть многорасовой.");
        Assert.True(synthetics < plan.Density / 2, "Синтетики не должны быть большинством.");
    }

    [Fact]
    public void RaceAssignment_IsDeterministic_AndDifferentSeedsChangeIt()
    {
        StationCrowdPlan first = StationCrowdPlan.Build(Seed);
        StationCrowdPlan second = StationCrowdPlan.Build(Seed);
        StationCrowdPlan other = StationCrowdPlan.Build(Seed + 1);

        for (int i = 0; i < first.Residents.Count; i++)
        {
            Assert.Equal(first.Residents[i].Race, second.Residents[i].Race);
            Assert.Equal(first.Residents[i].Body, second.Residents[i].Body);
            Assert.Equal(first.Residents[i].HeightScale, second.Residents[i].HeightScale, 5);
            Assert.Equal(first.Residents[i].WidthScale, second.Residents[i].WidthScale, 5);
        }

        bool changed = false;
        int races = 0;
        for (int i = 0; i < first.Residents.Count; i++)
        {
            if (first.Residents[i].Race != other.Residents[i].Race)
            {
                changed = true;
                races++;
            }
        }

        Assert.True(changed, "Другой мир должен менять расовый состав хотя бы части толпы.");
        Assert.True(races > 10, "Смена мира должна заметно перетасовывать расы, а не один слот.");
    }

    [Fact]
    public void RaceCatalog_HasUniquePalettesAndAllFourSilhouettes()
    {
        var outfitColors = new HashSet<uint>();
        var bodyFamilies = new HashSet<StationCrowdBody>();
        foreach (StationCrowdRaceProfile profile in StationCrowdRaceCatalog.Profiles)
        {
            outfitColors.Add(profile.OutfitRgb);
            bodyFamilies.Add(profile.Body);
            Assert.False(string.IsNullOrWhiteSpace(profile.Label));
            Assert.True(profile.MaxHeightScale >= profile.MinHeightScale);
            Assert.InRange(profile.WidthScale, 0.70f, 1.10f);
            Assert.True((profile.SkinRgb & 0xFF0000u) <= 0xFF0000u);
        }

        Assert.Equal(8, StationCrowdRaceCatalog.Profiles.Count);
        Assert.Equal(8, outfitColors.Count);
        Assert.Equal(4, bodyFamilies.Count);
        Assert.True(StationCrowdRaceCatalog.SyntheticPermille(StationCrowdRaceCatalog.DefaultShares) <= 100);

        int totalShare = 0;
        foreach (StationCrowdRaceShare share in StationCrowdRaceCatalog.DefaultShares)
        {
            Assert.True(share.SharePermille > 0);
            totalShare += share.SharePermille;
        }

        Assert.Equal(1000, totalShare);
    }

    [Fact]
    public void Avoidance_PushesResidentOutOfPlayerCapsule_AndStaysInRoom()
    {
        StationCrowdRoom room = StationCrowdCatalog.Rooms[StationCrowdCatalog.IndexOfRoom("concourse")];
        StationCrowdAvoidance.ResolveResident(
            room,
            StationCrowdCatalog.Obstacles,
            x: 0.0f,
            z: 0.0f,
            fallbackYaw: 0.0f,
            playerX: 0.0f,
            playerZ: 0.0f,
            playerActive: true,
            out float x,
            out float z,
            out bool pushed);

        Assert.True(pushed);
        Assert.True(Distance(x, z, 0.0f, 0.0f) >= StationCrowdAvoidance.PlayerSeparation - Epsilon);
        Assert.True(room.Contains(x, z));
        Assert.False(float.IsNaN(x) || float.IsNaN(z));
    }

    [Fact]
    public void Avoidance_PushesResidentOutOfFurnitureCircle()
    {
        StationCrowdRoom room = StationCrowdCatalog.Rooms[StationCrowdCatalog.IndexOfRoom("bar")];
        StationCrowdKeepout table = StationCrowdCatalog.Obstacles[0];
        StationCrowdAvoidance.ResolveResident(
            room,
            StationCrowdCatalog.Obstacles,
            x: table.X,
            z: table.Z,
            fallbackYaw: 1.0f,
            playerX: 0.0f,
            playerZ: 0.0f,
            playerActive: false,
            out float x,
            out float z,
            out bool pushed);

        Assert.True(pushed);
        float distance = Distance(x, z, table.X, table.Z);
        Assert.True(distance >= table.Radius + StationCrowdAvoidance.NpcRadius - Epsilon,
            $"Житель остался в столе: {distance:F2} м.");
        Assert.True(room.Contains(x, z));
    }

    [Fact]
    public void Avoidance_IsBoundedAndDeterministic()
    {
        StationCrowdRoom room = StationCrowdCatalog.Rooms[StationCrowdCatalog.IndexOfRoom("concourse")];
        for (int i = 0; i < 40; i++)
        {
            float fx = ((i * 37) % 41) / 40.0f;
            float fz = ((i * 23) % 41) / 40.0f;
            float startX = room.MinX + 0.5f + (fx * (room.MaxX - room.MinX - 1.0f));
            float startZ = room.MinZ + 0.5f + (fz * (room.MaxZ - room.MinZ - 1.0f));
            Assert.True(room.Contains(startX, startZ));
            StationCrowdAvoidance.ResolveResident(
                room,
                StationCrowdCatalog.Obstacles,
                startX,
                startZ,
                0.4f,
                playerX: startX + 0.01f,
                playerZ: startZ - 0.02f,
                playerActive: true,
                out float firstX,
                out float firstZ,
                out _);
            StationCrowdAvoidance.ResolveResident(
                room,
                StationCrowdCatalog.Obstacles,
                startX,
                startZ,
                0.4f,
                playerX: startX + 0.01f,
                playerZ: startZ - 0.02f,
                playerActive: true,
                out float secondX,
                out float secondZ,
                out _);

            Assert.Equal(firstX, secondX, 5);
            Assert.Equal(firstZ, secondZ, 5);
            Assert.True(Distance(startX, startZ, firstX, firstZ) <= StationCrowdAvoidance.MaxResolveOffset + Epsilon);
            Assert.True(room.Contains(firstX, firstZ));
            Assert.False(float.IsNaN(firstX) || float.IsNaN(firstZ));
        }
    }

    [Fact]
    public void PlayerSpeedScale_IsSoftAndBounded()
    {
        Assert.Equal(StationCrowdAvoidance.MinPlayerSpeedScale, StationCrowdAvoidance.PlayerSpeedScale(0.0f), 3);
        Assert.Equal(1.0f, StationCrowdAvoidance.PlayerSpeedScale(StationCrowdAvoidance.SoftContactDistance), 3);
        Assert.Equal(1.0f, StationCrowdAvoidance.PlayerSpeedScale(4.0f), 3);
        Assert.Equal(1.0f, StationCrowdAvoidance.PlayerSpeedScale(float.NaN), 3);
        float middle = StationCrowdAvoidance.PlayerSpeedScale(
            (StationCrowdAvoidance.PlayerSeparation + StationCrowdAvoidance.SoftContactDistance) * 0.5f);
        Assert.InRange(middle, StationCrowdAvoidance.MinPlayerSpeedScale + 0.1f, 0.95f);
        Assert.True(StationCrowdAvoidance.MinPlayerSpeedScale > 0.5f, "Игрок не должен останавливаться в толпе.");
    }

    [Fact]
    public void PlayerPushback_IsCapped_AndZeroWhenClear()
    {
        (float nx, float nz) = StationCrowdAvoidance.PlayerPushback(0.0f, 0.0f, 5.0f, 5.0f);
        Assert.Equal(0.0f, nx, 5);
        Assert.Equal(0.0f, nz, 5);

        (float x, float z) = StationCrowdAvoidance.PlayerPushback(0.0f, 0.0f, 0.01f, 0.0f);
        float length = MathF.Sqrt((x * x) + (z * z));
        Assert.InRange(length, 0.0f, 0.0201f);
        Assert.True(x < 0.0f, "Игрок отталкивается от жителя в противоположную сторону.");
    }

    [Fact]
    public void Runtime_PushedResidents_NeverOverlapPlayerCapsule()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        StationCrowdResident? walker = null;
        for (int i = 0; i < plan.Residents.Count; i++)
        {
            if (plan.Residents[i].Behaviour == StationCrowdBehaviour.Walking
                && plan.Residents[i].RoomIndex == StationCrowdCatalog.IndexOfRoom("concourse"))
            {
                walker = plan.Residents[i];
                break;
            }
        }

        Assert.NotNull(walker);
        walker!.Evaluate(0.0f, out float px, out float pz, out _, out _, out _);
        var runtime = new StationCrowdRuntime(plan);
        StationCrowdFrame frame = runtime.Evaluate(0.0f, px, 0.0f, pz, "concourse");
        Assert.True(frame.PushedCount > 0, "Житель рядом с игроком должен быть мягко отодвинут.");

        AssertCapsuleClear(frame.Full, px, pz);
        AssertCapsuleClear(frame.Simplified, px, pz);
        AssertCapsuleClear(frame.Billboard, px, pz);
    }

    [Fact]
    public void Runtime_WalkingResidents_AvoidFurnitureOverTime()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        IReadOnlyList<StationCrowdKeepout> obstacles = StationCrowdCatalog.Obstacles;
        Assert.NotEmpty(obstacles);
        int checkedPositions = 0;
        foreach (StationCrowdResident resident in plan.Residents)
        {
            if (resident.Behaviour != StationCrowdBehaviour.Walking)
            {
                continue;
            }

            StationCrowdRoom room = StationCrowdCatalog.Rooms[resident.RoomIndex];
            for (float time = 0.0f; time <= 18.0f; time += 2.75f)
            {
                resident.Evaluate(time, out float x, out float z, out float yaw, out _, out _);
                StationCrowdAvoidance.ResolveResident(
                    room,
                    obstacles,
                    x,
                    z,
                    yaw,
                    playerX: 0.0f,
                    playerZ: 0.0f,
                    playerActive: false,
                    out float rx,
                    out float rz,
                    out _);

                foreach (StationCrowdKeepout obstacle in obstacles)
                {
                    float distance = Distance(rx, rz, obstacle.X, obstacle.Z);
                    Assert.True(distance >= obstacle.Radius + StationCrowdAvoidance.NpcRadius - 0.03f,
                        $"Житель слота {resident.Slot} прошёл сквозь мебель: {distance:F2} м.");
                }

                Assert.True(room.Contains(rx, rz));
                checkedPositions++;
            }
        }

        Assert.True(checkedPositions > 50, "Недостаточно проверенных позиций ходящих жителей.");
    }

    private static void AssertCapsuleClear(
        IReadOnlyList<StationCrowdInstance> instances,
        float playerX,
        float playerZ)
    {
        foreach (StationCrowdInstance instance in instances)
        {
            float distance = Distance(instance.X, instance.Z, playerX, playerZ);
            Assert.True(distance >= StationCrowdAvoidance.PlayerSeparation - 0.02f,
                $"Житель слота {instance.Slot} внутри капсулы игрока: {distance:F2} м.");
        }
    }

    private static float Distance(float ax, float az, float bx, float bz)
    {
        float dx = ax - bx;
        float dz = az - bz;
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }
}