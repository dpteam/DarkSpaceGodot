using System;
using System.Collections.Generic;
using DarkSpace.Core.Population;
using DarkSpace.Core.Station.Crowd;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты процедурной толпы станционного хаба: детерминизм от сида, бюджеты/инстансинг,
/// LOD по дистанции, room-culling и инварианты движения.
/// </summary>
public sealed class StationCrowdTests
{
    private const ulong Seed = 0x4F4459414C555441UL; // "ODYALUTA" — сид хаба по умолчанию
    private const float Epsilon = 0.001f;

    [Fact]
    public void Catalog_RoomsHaveUniqueIdsAndSymmetricNeighbours()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < StationCrowdCatalog.Rooms.Count; i++)
        {
            StationCrowdRoom room = StationCrowdCatalog.Rooms[i];
            Assert.True(ids.Add(room.Id), $"Дубликат комнаты {room.Id}");
            Assert.Equal(i, room.Index);
            Assert.True(room.MaxX > room.MinX);
            Assert.True(room.MaxZ > room.MinZ);
            Assert.True(room.Weight > 0);
            Assert.DoesNotContain(room.Id, room.Neighbours);
            foreach (string neighbour in room.Neighbours)
            {
                StationCrowdRoom? other = StationCrowdCatalog.FindRoom(neighbour);
                Assert.NotNull(other);
                Assert.Contains(room.Id, other!.Neighbours);
            }
        }

        Assert.Equal(StationCrowdCatalog.Rooms.Count, ids.Count);
        Assert.Equal(11, StationCrowdCatalog.Rooms.Count);
        Assert.Equal(200, SumWeights());
        Assert.Null(StationCrowdCatalog.FindRoom(null));
        Assert.Null(StationCrowdCatalog.FindRoom("missing"));
    }

    [Fact]
    public void Build_SameSeed_IsDeterministic_AndDifferentSeedChangesCrowd()
    {
        StationCrowdPlan first = StationCrowdPlan.Build(Seed);
        StationCrowdPlan second = StationCrowdPlan.Build(Seed);
        StationCrowdPlan other = StationCrowdPlan.Build(Seed + 1);
        Assert.Equal(StationCrowdCatalog.MaxResidents, first.Density);
        Assert.Equal(first.Residents.Count, second.Residents.Count);
        for (int i = 0; i < first.Residents.Count; i++)
        {
            Assert.Equal(Signature(first.Residents[i]), Signature(second.Residents[i]));
        }

        bool changed = false;
        for (int i = 0; i < first.Residents.Count; i++)
        {
            if (Signature(first.Residents[i]) != Signature(other.Residents[i]))
            {
                changed = true;
                break;
            }
        }

        Assert.True(changed, "Другой сид должен менять хотя бы одного жителя.");
    }

    [Fact]
    public void Build_ClampsDensity_AndSupportsEmptyPlan()
    {
        Assert.Equal(0, StationCrowdPlan.Build(Seed, -10).Density);
        Assert.Equal(0, StationCrowdPlan.Build(Seed, 0).Density);
        Assert.Equal(StationCrowdCatalog.MaxResidents, StationCrowdPlan.Build(Seed, 999).Density);
        Assert.Equal(42, StationCrowdPlan.Build(Seed, 42).Density);

        var runtime = new StationCrowdRuntime(StationCrowdPlan.Build(Seed, 0));
        StationCrowdFrame frame = runtime.Evaluate(0f, 0f, 0f, 0f, "concourse");
        Assert.Equal(0, frame.ResidentCount);
        Assert.Equal(0, frame.DrawnCount);
        Assert.Equal(0, frame.CulledByRoom);
    }

    [Fact]
    public void Build_DistributionUsesAllRoomsAndPalettes()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        var rooms = new HashSet<int>();
        var palettes = new HashSet<int>();
        foreach (StationCrowdResident resident in plan.Residents)
        {
            rooms.Add(resident.RoomIndex);
            palettes.Add(resident.PaletteIndex);
            Assert.InRange(resident.RoomIndex, 0, StationCrowdCatalog.Rooms.Count - 1);
            Assert.InRange(resident.PaletteIndex, 0, StationCrowdCatalog.PaletteCount - 1);
            Assert.InRange(resident.Scale, 0.93f, 1.07f);
        }

        Assert.Equal(StationCrowdCatalog.Rooms.Count, rooms.Count);
        Assert.Equal(StationCrowdCatalog.PaletteCount, palettes.Count);
    }

    [Fact]
    public void BuildWithPopulation_LinksEveryResidentToPopulationSlot()
    {
        PopulationPlan population = PopulationRules.BuildPlan(PopulationTestKit.Station());
        Assert.True(population.SlotCount > 0);
        StationCrowdPlan crowd = StationCrowdPlan.BuildWithPopulation(Seed, StationCrowdCatalog.MaxResidents, population.SlotCount);
        Assert.Equal(population.SlotCount, crowd.PopulationSlotCount);
        Assert.Equal(StationCrowdCatalog.MaxResidents, crowd.Density);
        foreach (StationCrowdResident resident in crowd.Residents)
        {
            Assert.InRange(resident.PopulationSlot, 0, population.SlotCount - 1);
            Assert.Equal(resident.Slot % population.SlotCount, resident.PopulationSlot);
        }

        StationCrowdPlan unbound = StationCrowdPlan.BuildWithPopulation(Seed, 20, -5);
        Assert.Equal(0, unbound.PopulationSlotCount);
        Assert.All(unbound.Residents, resident => Assert.Equal(-1, resident.PopulationSlot));
    }

    [Fact]
    public void Build_StandingResidentsStayOutsideKeepouts()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        foreach (StationCrowdResident resident in plan.Residents)
        {
            if (resident.Behaviour != StationCrowdBehaviour.Standing)
            {
                continue;
            }

            Assert.False(
                StationCrowdCatalog.IsKeepout(resident.StandX, resident.StandZ),
                $"Стоящий житель слота {resident.Slot} перекрывает существующий интерактив.");
        }
    }

    [Fact]
    public void Build_StandingResidents_AreSpacedApartWithinRoom()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        var standing = new List<StationCrowdResident>();
        foreach (StationCrowdResident resident in plan.Residents)
        {
            if (resident.Behaviour == StationCrowdBehaviour.Standing)
            {
                standing.Add(resident);
            }
        }

        Assert.True(standing.Count > 50);
        for (int i = 0; i < standing.Count; i++)
        {
            for (int j = i + 1; j < standing.Count; j++)
            {
                if (standing[i].RoomIndex != standing[j].RoomIndex)
                {
                    continue;
                }

                float distance = Distance(standing[i].StandX, standing[i].StandZ, standing[j].StandX, standing[j].StandZ);
                Assert.True(
                    distance >= 0.79f,
                    $"Стоящие жители {standing[i].Slot} и {standing[j].Slot} слиплись: {distance:F2} м.");
            }
        }
    }

    [Fact]
    public void Evaluate_NormalBudget_RespectsTierLimitsAndConservesResidents()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        var runtime = new StationCrowdRuntime(plan);
        StationCrowdFrame frame = runtime.Evaluate(3.0f, 0f, 0f, 0f, "concourse");
        StationCrowdBudget budget = StationCrowdBudget.Normal;
        Assert.False(frame.LowSpec);
        Assert.Same(budget, frame.Budget);
        Assert.True(frame.Full.Count <= budget.MaxFull);
        Assert.True(frame.Simplified.Count <= budget.MaxSimplified);
        Assert.True(frame.Billboard.Count <= budget.MaxBillboard);
        Assert.True(frame.DrawnCount <= plan.Density);
        Assert.Equal(plan.Density, frame.CulledByRoom + frame.CulledByBudget + frame.DrawnCount);
        Assert.True(frame.DrawnCount > 0);
    }

    [Fact]
    public void Evaluate_LowSpec_TightensTierLimitsAndDistances()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        var request = (time: 3.0f, x: 0f, y: 0f, z: 0f, room: (string?)"concourse");
        StationCrowdFrame normal = new StationCrowdRuntime(plan).Evaluate(request.time, request.x, request.y, request.z, request.room);
        StationCrowdFrame low = new StationCrowdRuntime(plan).Evaluate(request.time, request.x, request.y, request.z, request.room, lowSpec: true);
        Assert.True(low.LowSpec);
        Assert.Same(StationCrowdBudget.LowSpec, low.Budget);
        Assert.True(low.Full.Count <= low.Budget.MaxFull);
        Assert.True(low.Full.Count <= normal.Full.Count);
        Assert.True(low.DrawnCount <= normal.DrawnCount);
        Assert.True(low.Budget.FullDistance < normal.Budget.FullDistance);
        Assert.True(low.Budget.SimplifiedDistance < normal.Budget.SimplifiedDistance);
    }

    [Fact]
    public void Evaluate_NearResidentsUseFullLod_AndFarUseBillboard()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        var runtime = new StationCrowdRuntime(plan);
        StationCrowdFrame frame = runtime.Evaluate(5.0f, 0f, 0f, 0f, "concourse");
        Assert.True(frame.Full.Count > 0);
        float maxFullDistance = frame.Budget.FullDistance + Epsilon;
        foreach (StationCrowdInstance instance in frame.Full)
        {
            float distance = Distance(instance.X, instance.Z, 0f, 0f);
            Assert.True(distance <= maxFullDistance, $"Полная модель на дистанции {distance:F2} м.");
        }

        Assert.NotEmpty(frame.Simplified);
        foreach (StationCrowdInstance instance in frame.Simplified)
        {
            float distance = Distance(instance.X, instance.Z, 0f, 0f);
            Assert.True(distance <= frame.Budget.SimplifiedDistance + Epsilon, $"Упрощённая модель на {distance:F2} м.");
        }

        Assert.All(frame.Billboard, instance => Assert.True(
            Distance(instance.X, instance.Z, 0f, 0f) <= frame.Budget.BillboardDistance + Epsilon));
    }

    [Fact]
    public void Evaluate_RoomCulling_HidesOtherRooms_AndNullShowsAll()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        var runtime = new StationCrowdRuntime(plan);
        StationCrowdFrame concourse = runtime.Evaluate(4.0f, 0f, 0f, 0f, "concourse");
        Assert.Equal(5, concourse.VisibleRoomCount);
        Assert.True(concourse.CulledByRoom > 0);
        int chapel = StationCrowdCatalog.IndexOfRoom("chapel");
        foreach (StationCrowdInstance instance in concourse.Full)
        {
            Assert.True(StationCrowdCatalog.IsRoomVisible("concourse", instance.RoomIndex));
        }

        Assert.All(concourse.Simplified, instance => Assert.True(StationCrowdCatalog.IsRoomVisible("concourse", instance.RoomIndex)));
        Assert.All(concourse.Billboard, instance => Assert.True(StationCrowdCatalog.IsRoomVisible("concourse", instance.RoomIndex)));
        Assert.DoesNotContain(concourse.Full, instance => instance.RoomIndex == chapel);

        StationCrowdFrame all = runtime.Evaluate(4.0f, 0f, 0f, 0f, null);
        Assert.Equal(StationCrowdCatalog.Rooms.Count, all.VisibleRoomCount);
        Assert.Equal(0, all.CulledByRoom);
        Assert.Equal(plan.Density, all.DrawnCount + all.CulledByBudget);

        StationCrowdFrame unknown = runtime.Evaluate(4.0f, 0f, 0f, 0f, "missing_room");
        Assert.Equal(0, unknown.VisibleRoomCount);
        Assert.Equal(plan.Density, unknown.CulledByRoom);
        Assert.Equal(0, unknown.DrawnCount);
    }

    [Fact]
    public void Evaluate_IsDeterministicForSameArguments()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        StationCrowdFrame first = new StationCrowdRuntime(plan).Evaluate(9.5f, 1.5f, 0f, 2.5f, "bar");
        StationCrowdFrame second = new StationCrowdRuntime(plan).Evaluate(9.5f, 1.5f, 0f, 2.5f, "bar");
        Assert.Equal(first.Full.Count, second.Full.Count);
        Assert.Equal(first.Simplified.Count, second.Simplified.Count);
        Assert.Equal(first.Billboard.Count, second.Billboard.Count);
        for (int i = 0; i < first.Full.Count; i++)
        {
            Assert.Equal(first.Full[i], second.Full[i]);
        }

        for (int i = 0; i < first.Simplified.Count; i++)
        {
            Assert.Equal(first.Simplified[i], second.Simplified[i]);
        }
    }

    [Fact]
    public void WalkingResidents_Move_AndStayInsideRoomBounds()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        int moved = 0;
        foreach (StationCrowdResident resident in plan.Residents)
        {
            resident.Evaluate(0f, out float x0, out float z0, out float yaw0, out float blend, out _);
            resident.Evaluate(0.9f, out float x1, out float z1, out _, out _, out _);
            Assert.False(float.IsNaN(yaw0) || float.IsInfinity(yaw0) || float.IsNaN(x0) || float.IsNaN(z0));
            if (resident.Behaviour == StationCrowdBehaviour.Walking)
            {
                Assert.Equal(1.0f, blend, 3);
                if (Distance(x0, z0, x1, z1) > 0.05f)
                {
                    moved++;
                }

                for (float time = 0f; time <= 30f; time += 2.5f)
                {
                    resident.Evaluate(time, out float x, out float z, out _, out float walkBlend, out float phase);
                    Assert.Equal(1.0f, walkBlend, 3);
                    Assert.False(float.IsNaN(phase) || float.IsInfinity(phase));
                    StationCrowdRoom room = StationCrowdCatalog.Rooms[resident.RoomIndex];
                    Assert.InRange(x, room.MinX - Epsilon, room.MaxX + Epsilon);
                    Assert.InRange(z, room.MinZ - Epsilon, room.MaxZ + Epsilon);
                }
            }
        }

        Assert.True(moved > 0, "Ни один ходящий житель не сдвинулся за 0.9 с.");
    }

    [Fact]
    public void StandingResidents_DoNotMove()
    {
        StationCrowdPlan plan = StationCrowdPlan.Build(Seed);
        int standing = 0;
        foreach (StationCrowdResident resident in plan.Residents)
        {
            if (resident.Behaviour != StationCrowdBehaviour.Standing)
            {
                continue;
            }

            standing++;
            resident.Evaluate(0f, out float x0, out float z0, out float yaw0, out float blend, out _);
            resident.Evaluate(12.0f, out float x1, out float z1, out float yaw1, out _, out _);
            Assert.Equal(0.0f, blend, 3);
            Assert.Equal(x0, x1, 4);
            Assert.Equal(z0, z1, 4);
            Assert.Equal(yaw0, yaw1, 4);
        }

        Assert.True(standing > 0, "В плане нет стоящих жителей.");
    }

    [Fact]
    public void Budget_ValidatesArguments_AndPresetsAreOrdered()
    {
        Assert.Throws<ArgumentNullException>(() => new StationCrowdRuntime(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StationCrowdBudget(-1, 1, 1, 1f, 2f, 3f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StationCrowdBudget(1, -1, 1, 1f, 2f, 3f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StationCrowdBudget(1, 1, -1, 1f, 2f, 3f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StationCrowdBudget(1, 1, 1, 0f, 2f, 3f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StationCrowdBudget(1, 1, 1, 3f, 2f, 4f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StationCrowdBudget(1, 1, 1, 1f, 3f, 2f));

        Assert.Same(StationCrowdBudget.Normal, StationCrowdBudget.For(false));
        Assert.Same(StationCrowdBudget.LowSpec, StationCrowdBudget.For(true));
        Assert.True(StationCrowdBudget.LowSpec.MaxFull < StationCrowdBudget.Normal.MaxFull);
        Assert.True(StationCrowdBudget.LowSpec.MaxSimplified < StationCrowdBudget.Normal.MaxSimplified);
        Assert.True(StationCrowdBudget.LowSpec.MaxBillboard < StationCrowdBudget.Normal.MaxBillboard);
        Assert.True(StationCrowdBudget.LowSpec.MaxPerArea < StationCrowdBudget.Normal.MaxPerArea);
        Assert.True(StationCrowdBudget.LowSpec.MaxVisibleAreas < StationCrowdBudget.Normal.MaxVisibleAreas);
        Assert.True(StationCrowdBudget.Normal.TotalLimit < StationCrowdCatalog.MaxResidents,
            "Плотность на экране должна быть ниже населения плана: не 200 жителей сразу.");
        Assert.True(StationCrowdBudget.LowSpec.TotalLimit < StationCrowdBudget.Normal.TotalLimit);
        Assert.Throws<ArgumentOutOfRangeException>(() => new StationCrowdBudget(1, 1, 1, 1f, 2f, 3f, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StationCrowdBudget(1, 1, 1, 1f, 2f, 3f, 1, -1));
    }

    [Fact]
    public void Evaluate_ZeroDensityDoesNotThrow()
    {
        var runtime = new StationCrowdRuntime(StationCrowdPlan.Build(Seed, 0));
        StationCrowdFrame frame = runtime.Evaluate(0f, 0f, 0f, 0f, null, lowSpec: true);
        Assert.True(frame.LowSpec);
        Assert.Equal(0, frame.DrawnCount);
        Assert.Equal(0, frame.CulledByRoom + frame.CulledByBudget);
    }

    private static int SumWeights()
    {
        int sum = 0;
        foreach (StationCrowdRoom room in StationCrowdCatalog.Rooms)
        {
            sum += room.Weight;
        }

        return sum;
    }

    private static float Distance(float ax, float az, float bx, float bz)
    {
        float dx = ax - bx;
        float dz = az - bz;
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }

    private static string Signature(StationCrowdResident resident)
        => string.Join(
            "|",
            new object[]
            {
                resident.Slot,
                resident.RoomIndex,
                resident.Behaviour,
                resident.PaletteIndex,
                resident.Scale.ToString("F6"),
                resident.StepPhase.ToString("F6"),
                resident.Ax.ToString("F6"),
                resident.Az.ToString("F6"),
                resident.Bx.ToString("F6"),
                resident.Bz.ToString("F6"),
                resident.Speed.ToString("F6"),
                resident.LateralOffset.ToString("F6"),
                resident.PhaseDistance.ToString("F6"),
                resident.StandX.ToString("F6"),
                resident.StandZ.ToString("F6"),
                resident.StandYaw.ToString("F6"),
                resident.PopulationSlot,
                resident.Race,
                resident.Body,
                resident.HeightScale.ToString("F6"),
                resident.WidthScale.ToString("F6"),
            });
}