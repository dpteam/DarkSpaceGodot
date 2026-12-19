using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Population;
using DarkSpace.Core.Station.Crowd;
using DarkSpace.Core.Station.Mega;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Issue #3.20: толпа распределена по всей станции (все палубы/комнаты/коридоры схемы
/// «как построено»), а не только по залу; на экране одновременно меньше жителей,
/// дальние палубы идут через LOD, а стриминг ограничен текущей комнатой.
/// </summary>
public sealed class StationCrowdRoamTests
{
    private const ulong BaseWorld = 0x51A7UL;
    private const float Epsilon = 0.01f;

    private static (MegaStationPlan Plan, HubAsBuiltScheme Scheme) BuildScheme(int index, MegaStationTier tier = MegaStationTier.Grand)
    {
        ulong world = BaseWorld + ((ulong)index * 7919UL);
        var plan = MegaStationGenerator.Generate(new MegaStationRequest
        {
            WorldSeed = world,
            GalaxyIndex = index % 4,
            SystemIndex = (index * 13) % 4096,
            StationIndex = index % 7,
            Tier = tier,
        });
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan);
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan, new MegaHubDistrictOptions
        {
            LowSpec = true,
            EnableUpperDeck = true,
            EnableThirdDeck = true,
        });
        return (plan, HubAsBuiltSchemeBuilder.Build(plan, pockets, district));
    }

    private static StationCrowdRoamPlan BuildPlan(int index, int density = StationCrowdCatalog.MaxResidents)
    {
        (_, HubAsBuiltScheme scheme) = BuildScheme(index);
        return StationCrowdRoamPlan.Build(scheme, BaseWorld + ((ulong)index * 7919UL), density);
    }

    [Fact]
    public void Plan_DistributesResidentsAcrossAllLevelsAndEveryArea()
    {
        (_, HubAsBuiltScheme scheme) = BuildScheme(401);
        StationCrowdRoamPlan plan = StationCrowdRoamPlan.Build(scheme, BaseWorld + (401UL * 7919UL));
        int expectedAreas = 0;
        for (int i = 0; i < scheme.Areas.Count; i++)
        {
            if (!scheme.Areas[i].IsSecret)
            {
                expectedAreas++;
            }
        }

        Assert.Equal(expectedAreas, plan.AreaCount);
        Assert.True(plan.AreaCount > StationCrowdCatalog.Rooms.Count,
            "Схема станции должна включать отсеки/район, а не только legacy-зал.");
        Assert.True(plan.LevelCount >= 2, "Толпа должна знать про верхние палубы/галерею.");

        int total = 0;
        for (int area = 0; area < plan.AreaCount; area++)
        {
            int residents = plan.ResidentsInArea(area);
            Assert.True(residents >= 1,
                $"Зона {plan.Areas[area].AreaId} пуста: жители должны ходить по всей станции.");
            total += residents;
        }

        Assert.Equal(plan.Density, total);
        for (int level = 0; level < plan.LevelCount; level++)
        {
            Assert.True(plan.ResidentsOnLevel(level) > 0,
                $"На ярусе {level} нет ни одного жителя.");
        }

        int sum = 0;
        for (int level = 0; level < plan.LevelCount; level++)
        {
            sum += plan.ResidentsOnLevel(level);
        }

        Assert.Equal(plan.Density, sum);
    }

    [Fact]
    public void Plan_IsDeterministicForSameSeed_AndDifferentSeedChangesRoutes()
    {
        StationCrowdRoamPlan first = BuildPlan(402);
        StationCrowdRoamPlan second = BuildPlan(402);
        StationCrowdRoamPlan other = BuildPlan(403);

        Assert.Equal(first.Density, second.Density);
        Assert.Equal(Fingerprint(first), Fingerprint(second));
        Assert.NotEqual(Fingerprint(first), Fingerprint(other));
    }

    [Fact]
    public void WalkingResidents_UseRoomsCorridorsAndVerticalLinks()
    {
        StationCrowdRoamPlan plan = BuildPlan(404);
        int walkers = 0;
        int crossArea = 0;
        int crossLevel = 0;
        int visitedAreas = 0;
        var areas = new HashSet<int>();
        for (int i = 0; i < plan.Residents.Count; i++)
        {
            StationCrowdRoamer resident = plan.Residents[i];
            if (resident.Behaviour != StationCrowdBehaviour.Walking)
            {
                continue;
            }

            walkers++;
            Assert.True(resident.Path.Count >= 2, "У ходящего жителя должен быть маршрут.");
            var pathAreas = new HashSet<int>();
            int minLevel = int.MaxValue;
            int maxLevel = int.MinValue;
            for (int p = 0; p < resident.Path.Count; p++)
            {
                StationCrowdPathPoint point = resident.Path[p];
                StationCrowdRoamArea area = plan.Areas[point.AreaIndex];
                pathAreas.Add(point.AreaIndex);
                areas.Add(point.AreaIndex);
                Assert.InRange(point.X, MinX(plan) - 0.35f, MaxX(plan) + 0.35f);
                Assert.InRange(point.Z, MinZ(plan) - 0.35f, MaxZ(plan) + 0.35f);
                Assert.InRange(point.Y, -Epsilon, MaxFloor(plan) + Epsilon);
                minLevel = Math.Min(minLevel, point.Level);
                maxLevel = Math.Max(maxLevel, point.Level);
            }

            if (pathAreas.Count > 1)
            {
                crossArea++;
            }

            if (maxLevel > minLevel)
            {
                crossLevel++;
            }
        }

        visitedAreas = areas.Count;
        Assert.True(walkers > plan.Density / 3, "Ходящих жителей должно быть заметное большинство.");
        Assert.True(crossArea > 0, "Часть жителей должна ходить между зонами, а не кружить в одной комнате.");
        Assert.True(crossLevel > 0, "Часть маршрутов должна подниматься/спускаться между ярусами (лифт/лестница).");
        Assert.True(visitedAreas > plan.AreaCount / 2, "Маршруты должны покрывать большую часть станции.");
    }

    [Fact]
    public void Evaluate_DensityOnScreenIsLowerThanPopulation_AndPerAreaCapHolds()
    {
        StationCrowdRoamPlan plan = BuildPlan(405);
        var runtime = new StationCrowdRoamRuntime(plan);
        StationCrowdFrame frame = runtime.Evaluate(6.0f, 0.0f, 0.0f, 0.0f, null);

        Assert.Equal(plan.Density, frame.ResidentCount);
        Assert.True(frame.DrawnCount < plan.Density,
            "На экране не должно быть одновременно всё население плана.");
        Assert.True(frame.DrawnCount <= frame.Budget.TotalLimit);
        Assert.Equal(plan.Density, frame.CulledByRoom + frame.CulledByBudget + frame.CulledByDeck + frame.DrawnCount);

        var perArea = new Dictionary<int, int>();
        CountPerArea(frame.Full, perArea);
        CountPerArea(frame.Simplified, perArea);
        CountPerArea(frame.Billboard, perArea);
        foreach (KeyValuePair<int, int> pair in perArea)
        {
            Assert.True(pair.Value <= frame.Budget.MaxPerArea,
                $"В зоне {pair.Key} видно {pair.Value} жителей при лимите {frame.Budget.MaxPerArea}.");
        }
    }

    [Fact]
    public void Evaluate_StreamsByRoom_AndLimitsVisibleAreas()
    {
        StationCrowdRoamPlan plan = BuildPlan(406);
        var runtime = new StationCrowdRoamRuntime(plan);
        string room = plan.Areas[0].ZoneId;
        StationCrowdFrame frame = runtime.Evaluate(7.0f, plan.Areas[0].MinX + 0.5f, plan.Areas[0].FloorY, plan.Areas[0].MinZ + 0.5f, room);
        Assert.InRange(frame.VisibleRoomCount, 1, frame.Budget.MaxVisibleAreas);
        Assert.True(frame.CulledByRoom > 0, "Жители других комнат должны отсекаться стримингом.");

        StationCrowdFrame all = runtime.Evaluate(7.0f, 0.0f, 0.0f, 0.0f, null);
        Assert.Equal(plan.AreaCount, all.VisibleRoomCount);
        Assert.Equal(0, all.CulledByRoom);

        StationCrowdFrame low = runtime.Evaluate(7.0f, 0.0f, 0.0f, 0.0f, room, lowSpec: true);
        Assert.True(low.VisibleRoomCount <= StationCrowdBudget.LowSpec.MaxVisibleAreas);
        Assert.True(low.DrawnCount <= low.Budget.TotalLimit);
    }

    [Fact]
    public void Evaluate_FarDecksUseLowerLod_AndNeverFullModels()
    {
        StationCrowdRoamPlan plan = BuildPlan(407);
        var runtime = new StationCrowdRoamRuntime(plan);
        (int ground, int upper) = FindNeighbourPairOnDifferentLevels(plan);
        StationCrowdRoamArea groundArea = plan.Areas[ground];
        StationCrowdRoamArea upperArea = plan.Areas[upper];
        Assert.NotEqual(groundArea.Level, upperArea.Level);
        Assert.True(upperArea.FloorY > groundArea.FloorY);

        StationCrowdFrame frame = runtime.Evaluate(
            8.0f,
            (groundArea.MinX + groundArea.MaxX) * 0.5f,
            groundArea.FloorY,
            (groundArea.MinZ + groundArea.MaxZ) * 0.5f,
            groundArea.ZoneId,
            lowSpec: false,
            viewerLevel: groundArea.Level);

        Assert.True(frame.VisibleDeckCount >= 2, "Соседняя палуба должна попадать в видимый набор.");
        foreach (StationCrowdInstance instance in frame.Full)
        {
            Assert.True(MathF.Abs(instance.Y - groundArea.FloorY) <= 0.55f,
                "Полная модель не должна рисоваться на другом ярусе.");
        }

        bool sawUpperLod = false;
        foreach (StationCrowdInstance instance in frame.Simplified)
        {
            if (instance.Y > groundArea.FloorY + 0.5f)
            {
                sawUpperLod = true;
            }
        }

        foreach (StationCrowdInstance instance in frame.Billboard)
        {
            if (instance.Y > groundArea.FloorY + 0.5f)
            {
                sawUpperLod = true;
            }
        }

        Assert.True(sawUpperLod, "Жители верхней палубы должны попадать в упрощённый LOD или билборд.");
        Assert.True(frame.CulledByDeck + frame.CulledByBudget + frame.DrawnCount + frame.CulledByRoom > 0);

        StationCrowdFrame low = runtime.Evaluate(
            8.0f,
            (groundArea.MinX + groundArea.MaxX) * 0.5f,
            groundArea.FloorY,
            (groundArea.MinZ + groundArea.MaxZ) * 0.5f,
            groundArea.ZoneId,
            lowSpec: true,
            viewerLevel: groundArea.Level);
        foreach (StationCrowdInstance instance in low.Simplified)
        {
            Assert.True(MathF.Abs(instance.Y - groundArea.FloorY) <= 0.6f,
                "В LowSpec дальняя палуба идёт только билбордом.");
        }
    }

    [Fact]
    public void Evaluate_ResidentsMove_AndNeverLeaveTheirZone()
    {
        StationCrowdRoamPlan plan = BuildPlan(408);
        int movedWalkers = 0;
        int walkers = 0;
        for (int i = 0; i < plan.Residents.Count; i++)
        {
            StationCrowdRoamer resident = plan.Residents[i];
            resident.Evaluate(0.0f, out float x0, out float y0, out float z0, out float yaw0, out _, out float phase0, out _, out _);
            Assert.False(float.IsNaN(x0) || float.IsNaN(y0) || float.IsNaN(z0) || float.IsNaN(yaw0) || float.IsNaN(phase0));
            for (float time = 0.0f; time <= 30.0f; time += 2.5f)
            {
                resident.Evaluate(time, out float x, out float y, out float z, out float yaw, out float walkBlend, out float phase, out int areaIndex, out int level);
                Assert.False(float.IsNaN(x) || float.IsNaN(z) || float.IsNaN(y) || float.IsNaN(yaw) || float.IsNaN(phase));
                Assert.InRange(areaIndex, 0, plan.AreaCount - 1);
                StationCrowdRoamArea area = plan.Areas[areaIndex];
                Assert.True(WithinScheme(plan, x, z, 0.35f),
                    $"Житель {resident.Slot} вышел за зоны станции: ({x:F2}; {z:F2}).");
                Assert.InRange(y, -Epsilon, MaxFloor(plan) + Epsilon);
                Assert.Equal(area.Level, level);
                if (resident.Behaviour == StationCrowdBehaviour.Walking)
                {
                    Assert.Equal(1.0f, walkBlend, 3);
                }
                else
                {
                    Assert.Equal(0.0f, walkBlend, 3);
                }
            }

            if (resident.Behaviour == StationCrowdBehaviour.Walking)
            {
                walkers++;
                resident.Evaluate(0.0f, out float ax, out _, out float az, out _, out _, out _, out _, out _);
                float maxDistance = 0.0f;
                for (float time = 2.5f; time <= 30.0f; time += 2.5f)
                {
                    resident.Evaluate(time, out float bx, out _, out float bz, out _, out _, out _, out _, out _);
                    maxDistance = MathF.Max(maxDistance, Distance(ax, az, bx, bz));
                }

                if (maxDistance > 0.5f)
                {
                    movedWalkers++;
                }
            }
        }

        Assert.True(walkers > 0);
        Assert.Equal(walkers, movedWalkers);
    }

    [Fact]
    public void Runtime_IsDeterministicForSameArguments()
    {
        StationCrowdRoamPlan plan = BuildPlan(409);
        var first = new StationCrowdRoamRuntime(plan).Evaluate(12.5f, 1.5f, 0.0f, 2.5f, "concourse");
        var second = new StationCrowdRoamRuntime(plan).Evaluate(12.5f, 1.5f, 0.0f, 2.5f, "concourse");
        Assert.Equal(first.Full.Count, second.Full.Count);
        Assert.Equal(first.Simplified.Count, second.Simplified.Count);
        Assert.Equal(first.Billboard.Count, second.Billboard.Count);
        for (int i = 0; i < first.Full.Count; i++)
        {
            Assert.Equal(first.Full[i], second.Full[i]);
        }

        Assert.Equal(first.CulledByRoom, second.CulledByRoom);
        Assert.Equal(first.CulledByBudget, second.CulledByBudget);
        Assert.Equal(first.CulledByDeck, second.CulledByDeck);
    }

    [Fact]
    public void BuildForPopulation_LinksSlotsAndKeepsRaceShares()
    {
        (_, HubAsBuiltScheme scheme) = BuildScheme(410);
        PopulationPlan population = PopulationRules.BuildPlan(PopulationTestKit.Station());
        StationCrowdRoamPlan plan = StationCrowdRoamPlan.BuildForPopulation(scheme, population, BaseWorld, 120);
        Assert.Equal(120, plan.Density);
        Assert.Equal(population.SlotCount, plan.PopulationSlotCount);
        for (int i = 0; i < plan.Residents.Count; i++)
        {
            Assert.InRange(plan.Residents[i].PopulationSlot, 0, population.SlotCount - 1);
        }

        Assert.Equal(population.Races.Count, plan.RaceShares.Count);
    }

    [Fact]
    public void Build_ZeroDensity_AndEmptyScheme_DoNotThrow()
    {
        (_, HubAsBuiltScheme scheme) = BuildScheme(411);
        StationCrowdRoamPlan empty = StationCrowdRoamPlan.Build(scheme, BaseWorld, 0);
        Assert.Equal(0, empty.Density);
        Assert.True(empty.AreaCount > 0);
        StationCrowdFrame frame = new StationCrowdRoamRuntime(empty).Evaluate(0.0f, 0.0f, 0.0f, 0.0f, null);
        Assert.Equal(0, frame.DrawnCount);
        Assert.Equal(0, frame.CulledByRoom + frame.CulledByBudget + frame.CulledByDeck);
    }

    private static (int Ground, int Upper) FindNeighbourPairOnDifferentLevels(StationCrowdRoamPlan plan)
    {
        for (int i = 0; i < plan.AreaCount; i++)
        {
            StationCrowdRoamArea area = plan.Areas[i];
            IReadOnlyList<int> neighbours = plan.NeighboursOf(i);
            for (int n = 0; n < neighbours.Count; n++)
            {
                StationCrowdRoamArea other = plan.Areas[neighbours[n]];
                if (other.FloorY > area.FloorY + 0.5f)
                {
                    return (i, neighbours[n]);
                }
            }
        }

        throw new InvalidOperationException("В схеме нет соседних зон на разных ярусах.");
    }

    private static float MaxFloor(StationCrowdRoamPlan plan)
    {
        float max = 0.0f;
        for (int i = 0; i < plan.AreaCount; i++)
        {
            max = MathF.Max(max, plan.Areas[i].FloorY);
        }

        return max;
    }

    private static float MinX(StationCrowdRoamPlan plan) => Edge(plan, (area) => area.MinX, float.MaxValue, MathF.Min);
    private static float MaxX(StationCrowdRoamPlan plan) => Edge(plan, (area) => area.MaxX, float.MinValue, MathF.Max);
    private static float MinZ(StationCrowdRoamPlan plan) => Edge(plan, (area) => area.MinZ, float.MaxValue, MathF.Min);
    private static float MaxZ(StationCrowdRoamPlan plan) => Edge(plan, (area) => area.MaxZ, float.MinValue, MathF.Max);

    private static float Edge(StationCrowdRoamPlan plan, Func<StationCrowdRoamArea, float> pick, float seed, Func<float, float, float> combine)
    {
        float value = seed;
        for (int i = 0; i < plan.AreaCount; i++)
        {
            value = combine(value, pick(plan.Areas[i]));
        }

        return value;
    }

    private static bool WithinScheme(StationCrowdRoamPlan plan, float x, float z, float tolerance)
    {
        for (int i = 0; i < plan.AreaCount; i++)
        {
            StationCrowdRoamArea area = plan.Areas[i];
            if (x >= area.MinX - tolerance && x <= area.MaxX + tolerance
                && z >= area.MinZ - tolerance && z <= area.MaxZ + tolerance)
            {
                return true;
            }
        }

        return false;
    }

    private static void CountPerArea(IReadOnlyList<StationCrowdInstance> instances, Dictionary<int, int> counts)
    {
        for (int i = 0; i < instances.Count; i++)
        {
            counts.TryGetValue(instances[i].RoomIndex, out int count);
            counts[instances[i].RoomIndex] = count + 1;
        }
    }

    private static string Fingerprint(StationCrowdRoamPlan plan)
    {
        var builder = new StringBuilder(8192);
        builder.Append(plan.Density).Append('|').Append(plan.AreaCount).Append('|').Append(plan.LevelCount).Append('\n');
        for (int i = 0; i < plan.Residents.Count; i++)
        {
            StationCrowdRoamer resident = plan.Residents[i];
            builder.Append(resident.Slot).Append('|').Append(resident.HomeAreaIndex).Append('|')
                .Append(resident.Behaviour).Append('|').Append(resident.Race).Append('|')
                .Append(resident.PaletteIndex).Append('|').Append(resident.Speed.ToString("F6")).Append('|')
                .Append(resident.PhaseDistance.ToString("F6")).Append('|')
                .Append(resident.StandX.ToString("F6")).Append('|').Append(resident.StandZ.ToString("F6")).Append('|');
            for (int p = 0; p < resident.Path.Count; p++)
            {
                StationCrowdPathPoint point = resident.Path[p];
                builder.Append(point.AreaIndex).Append(',').Append(point.X.ToString("F4")).Append(',')
                    .Append(point.Y.ToString("F4")).Append(',').Append(point.Z.ToString("F4")).Append(';');
            }

            builder.Append('\n');
        }

        return builder.ToString();
    }

    private static float Distance(float ax, float az, float bx, float bz)
    {
        float dx = ax - bx;
        float dz = az - bz;
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }
}