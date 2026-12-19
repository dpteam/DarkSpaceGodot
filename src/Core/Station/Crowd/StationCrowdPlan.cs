using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Population;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Детерминированный план процедурной толпы станционного хаба.
/// </summary>
/// <remarks>
/// План строится только из мирового сида и плотности. Одинаковый сид даёт одинаковый набор жителей
/// (комнаты, маршруты, палитры, фазы), другой сид — другой набор. План не влияет на симуляцию,
/// снимок мира и golden-тесты: это данные представления.
/// </remarks>
public sealed class StationCrowdPlan
{
    /// <summary>Тег подсистемы для производного сида.</summary>
    public const string SeedTag = "station-crowd-v1";

    private readonly StationCrowdResident[] _residents;

    private StationCrowdPlan(
        ulong worldSeed,
        StationCrowdResident[] residents,
        int populationSlotCount,
        IReadOnlyList<StationCrowdRaceShare> raceShares)
    {
        WorldSeed = worldSeed;
        _residents = residents;
        PopulationSlotCount = populationSlotCount;
        RaceShares = raceShares;
    }

    /// <summary>Мировой сид, из которого построен план.</summary>
    public ulong WorldSeed { get; }

    /// <summary>
    /// Число слотов в связанном <c>PopulationPlan</c> станции (0 — связь не задана).
    /// </summary>
    public int PopulationSlotCount { get; }

    /// <summary>
    /// Доли рас, по которым распределены жители (промилле, сумма 1000).
    /// Для станции с <c>PopulationPlan</c> совпадают с планом населения.
    /// </summary>
    public IReadOnlyList<StationCrowdRaceShare> RaceShares { get; }

    /// <summary>Число жителей в плане (плотность).</summary>
    public int Density => _residents.Length;

    /// <summary>Жители плана (порядок стабилен по слоту).</summary>
    public IReadOnlyList<StationCrowdResident> Residents => _residents;

    /// <summary>Строит план толпы от мирового сида (доли рас по умолчанию).</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="density">Желаемая плотность; зажимается в [0; <see cref="StationCrowdCatalog.MaxResidents"/>].</param>
    /// <returns>Детерминированный план.</returns>
    public static StationCrowdPlan Build(ulong worldSeed, int density = StationCrowdCatalog.MaxResidents)
        => BuildWithPopulation(worldSeed, density, 0);

    /// <summary>
    /// Строит план толпы, связанный с числом слотов плана населения станции.
    /// Доли рас берутся по умолчанию (см. <see cref="StationCrowdRaceCatalog.DefaultShares"/>).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="density">Желаемая плотность; зажимается в [0; <see cref="StationCrowdCatalog.MaxResidents"/>].</param>
    /// <param name="populationSlotCount">Число слотов в плане населения (≤ 0 — без связи).</param>
    /// <returns>Детерминированный план.</returns>
    public static StationCrowdPlan BuildWithPopulation(ulong worldSeed, int density, int populationSlotCount)
        => BuildInternal(worldSeed, density, Math.Max(0, populationSlotCount), null);

    /// <summary>
    /// Строит план толпы по <see cref="PopulationPlan"/> станции: слоты, расы и внешность
    /// жителей согласованы с панелью населения (роботы остаются меньшинством, ксеносы видны).
    /// </summary>
    /// <param name="population">План населения станции.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="density">Желаемая плотность; зажимается в [0; <see cref="StationCrowdCatalog.MaxResidents"/>].</param>
    /// <returns>Детерминированный план.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="population"/> равен <see langword="null"/>.</exception>
    public static StationCrowdPlan BuildForPopulation(
        PopulationPlan population,
        ulong worldSeed,
        int density = StationCrowdCatalog.MaxResidents)
    {
        ArgumentNullException.ThrowIfNull(population);
        return BuildInternal(worldSeed, density, Math.Max(0, population.SlotCount), population);
    }

    private static StationCrowdPlan BuildInternal(
        ulong worldSeed,
        int density,
        int populationSlots,
        PopulationPlan? population)
    {
        int count = Math.Clamp(density, 0, StationCrowdCatalog.MaxResidents);
        IReadOnlyList<StationCrowdRaceShare> raceShares = population is null
            ? StationCrowdRaceCatalog.DefaultShares
            : SharesFromPopulation(population);
        if (count == 0)
        {
            return new StationCrowdPlan(worldSeed, Array.Empty<StationCrowdResident>(), populationSlots, raceShares);
        }

        IReadOnlyList<StationCrowdRoom> rooms = StationCrowdCatalog.Rooms;
        int totalWeight = 0;
        for (int i = 0; i < rooms.Count; i++)
        {
            totalWeight += Math.Max(0, rooms[i].Weight);
        }

        if (totalWeight <= 0)
        {
            return new StationCrowdPlan(worldSeed, Array.Empty<StationCrowdResident>(), populationSlots, raceShares);
        }

        var residents = new StationCrowdResident[count];
        var usedStandSpots = new List<(float X, float Z)>[rooms.Count];
        ulong raceSeedSalt = SeedHelper.FromString(SeedTag + "-race");
        for (int slot = 0; slot < count; slot++)
        {
            // Взвешенное «стратифицированное» распределение: каждая комната получает свою долю
            // без случайных колебаний, даже при малой плотности.
            double target = ((slot + 0.5) / count) * totalWeight;
            int roomIndex = PickRoom(rooms, target);
            StationCrowdRoom room = rooms[roomIndex];
            var rng = new DeterministicRandom(SeedHelper.Combine(worldSeed, SeedTag, (ulong)slot));
            var raceRng = new DeterministicRandom(SeedHelper.Combine(worldSeed, raceSeedSalt, (ulong)slot));
            RaceArchetype race = PickRace(raceShares, raceRng);
            StationCrowdRaceProfile raceProfile = StationCrowdRaceCatalog.Profile(race);
            float heightScale = raceRng.NextFloat(raceProfile.MinHeightScale, raceProfile.MaxHeightScale);
            bool walking = rng.NextFloat() < WalkProbability(roomIndex);
            int palette = rng.NextInt(StationCrowdCatalog.PaletteCount);
            int populationSlot = populationSlots > 0 ? slot % populationSlots : -1;
            float scale = rng.NextFloat(0.93f, 1.07f);
            float stepPhase = rng.NextFloat(0.0f, MathF.PI * 2.0f);

            if (walking)
            {
                StationCrowdLane lane = PickLane(roomIndex, rng);
                float length = lane.Length;
                float lateralLimit = MathF.Min(0.35f, MathF.Max(0.0f, (room.MaxX - room.MinX - 0.6f) * 0.25f));
                float lateral = rng.NextFloat(-lateralLimit, lateralLimit);
                float speed = rng.NextFloat(0.55f, 1.05f);
                float phaseDistance = rng.NextFloat(0.0f, MathF.Max(0.01f, length * 2.0f));
                residents[slot] = new StationCrowdResident(
                    slot,
                    roomIndex,
                    StationCrowdBehaviour.Walking,
                    palette,
                    scale,
                    stepPhase,
                    lane.Ax,
                    lane.Az,
                    lane.Bx,
                    lane.Bz,
                    speed,
                    lateral,
                    phaseDistance,
                    lane.Ax,
                    lane.Az,
                    MathF.Atan2(lane.Bx - lane.Ax, lane.Bz - lane.Az),
                    room.MinX,
                    room.MaxX,
                    room.MinZ,
                    room.MaxZ,
                    populationSlot,
                    race,
                    raceProfile.Body,
                    heightScale,
                    raceProfile.WidthScale);
            }
            else
            {
                List<(float X, float Z)> used = usedStandSpots[roomIndex] ??= new List<(float X, float Z)>();
                (float standX, float standZ, float standYaw) = PickStandSpot(room, rng, used);
                used.Add((standX, standZ));
                residents[slot] = new StationCrowdResident(
                    slot,
                    roomIndex,
                    StationCrowdBehaviour.Standing,
                    palette,
                    scale,
                    stepPhase,
                    standX,
                    standZ,
                    standX,
                    standZ,
                    0.0f,
                    0.0f,
                    0.0f,
                    standX,
                    standZ,
                    standYaw,
                    room.MinX,
                    room.MaxX,
                    room.MinZ,
                    room.MaxZ,
                    populationSlot,
                    race,
                    raceProfile.Body,
                    heightScale,
                    raceProfile.WidthScale);
            }
        }

        return new StationCrowdPlan(worldSeed, residents, populationSlots, raceShares);
    }

    private static IReadOnlyList<StationCrowdRaceShare> SharesFromPopulation(PopulationPlan population)
    {
        var shares = new List<StationCrowdRaceShare>(population.Races.Count);
        for (int i = 0; i < population.Races.Count; i++)
        {
            PopulationRaceShare race = population.Races[i];
            if (race.SharePermille > 0)
            {
                shares.Add(new StationCrowdRaceShare(race.Archetype, race.SharePermille));
            }
        }

        return shares.Count > 0 ? shares : StationCrowdRaceCatalog.DefaultShares;
    }

    private static RaceArchetype PickRace(IReadOnlyList<StationCrowdRaceShare> shares, DeterministicRandom rng)
    {
        if (shares.Count == 0)
        {
            return RaceArchetype.Human;
        }

        int total = 0;
        for (int i = 0; i < shares.Count; i++)
        {
            total += Math.Max(0, shares[i].SharePermille);
        }

        if (total <= 0)
        {
            return shares[0].Race;
        }

        int roll = rng.NextInt(total);
        int cumulative = 0;
        for (int i = 0; i < shares.Count; i++)
        {
            cumulative += Math.Max(0, shares[i].SharePermille);
            if (roll < cumulative)
            {
                return shares[i].Race;
            }
        }

        return shares[shares.Count - 1].Race;
    }

    private static int PickRoom(IReadOnlyList<StationCrowdRoom> rooms, double target)
    {
        double cumulative = 0.0;
        int last = 0;
        for (int i = 0; i < rooms.Count; i++)
        {
            int weight = Math.Max(0, rooms[i].Weight);
            if (weight == 0)
            {
                continue;
            }

            last = i;
            cumulative += weight;
            if (target < cumulative)
            {
                return i;
            }
        }

        return last;
    }

    private static StationCrowdLane PickLane(int roomIndex, DeterministicRandom rng)
    {
        IReadOnlyList<StationCrowdLane> lanes = StationCrowdCatalog.Lanes;
        int total = 0;
        for (int i = 0; i < lanes.Count; i++)
        {
            if (lanes[i].RoomIndex == roomIndex)
            {
                total++;
            }
        }

        if (total == 0)
        {
            StationCrowdRoom room = StationCrowdCatalog.Rooms[roomIndex];
            return new StationCrowdLane(roomIndex, room.MinX, room.MinZ, room.MaxX, room.MinZ);
        }

        int pick = rng.NextInt(total);
        for (int i = 0; i < lanes.Count; i++)
        {
            if (lanes[i].RoomIndex != roomIndex)
            {
                continue;
            }

            if (pick == 0)
            {
                return lanes[i];
            }

            pick--;
        }

        return lanes[0];
    }

    private const float StandSpacing = 0.8f;

    private static (float X, float Z, float Yaw) PickStandSpot(
        StationCrowdRoom room,
        DeterministicRandom rng,
        List<(float X, float Z)> used)
    {
        IReadOnlyList<StationCrowdSpot> spots = StationCrowdCatalog.Spots;
        var roomSpots = new List<StationCrowdSpot>();
        for (int i = 0; i < spots.Count; i++)
        {
            if (spots[i].RoomIndex == room.Index)
            {
                roomSpots.Add(spots[i]);
            }
        }

        if (roomSpots.Count > 0)
        {
            int start = rng.NextInt(roomSpots.Count);
            for (int k = 0; k < roomSpots.Count; k++)
            {
                StationCrowdSpot chosen = roomSpots[(start + k) % roomSpots.Count];
                // Небольшой детерминированный разброс, чтобы очередь не выглядела строем.
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    float x = chosen.X + rng.NextFloat(-0.22f, 0.22f);
                    float z = chosen.Z + rng.NextFloat(-0.22f, 0.22f);
                    (x, z) = room.Clamp(x, z, 0.35f);
                    if (!StationCrowdCatalog.IsKeepout(x, z) && IsStandSpotFree(used, x, z))
                    {
                        float yaw = chosen.YawRadians + rng.NextFloat(-0.3f, 0.3f);
                        return (x, z, yaw);
                    }
                }
            }
        }

        // Все точки интереса заняты существующими NPC/интерактивами или другими жителями —
        // ищем свободную точку детерминированной сеткой, чтобы толпа не слипалась в одну модель.
        for (float z = room.MinZ + 0.45f; z <= room.MaxZ - 0.45f; z += StandSpacing)
        {
            for (float x = room.MinX + 0.45f; x <= room.MaxX - 0.45f; x += StandSpacing)
            {
                if (!StationCrowdCatalog.IsKeepout(x, z) && IsStandSpotFree(used, x, z))
                {
                    float yaw = rng.NextFloat(-MathF.PI, MathF.PI);
                    return (x, z, yaw);
                }
            }
        }

        return ((room.MinX + room.MaxX) * 0.5f, (room.MinZ + room.MaxZ) * 0.5f, 0.0f);
    }

    private static bool IsStandSpotFree(List<(float X, float Z)> used, float x, float z)
    {
        for (int i = 0; i < used.Count; i++)
        {
            float dx = used[i].X - x;
            float dz = used[i].Z - z;
            if ((dx * dx) + (dz * dz) < StandSpacing * StandSpacing)
            {
                return false;
            }
        }

        return true;
    }

    private static float WalkProbability(int roomIndex) => roomIndex switch
    {
        0 => 0.62f,  // зал ожидания: больше всего прохожих
        1 or 3 or 5 or 7 or 9 => 0.90f, // коридоры — транзит
        4 => 0.25f,  // храм: в основном стоят у скамей
        6 => 0.35f,  // буфет: сидят/стоят у стойки
        8 => 0.55f,  // шлюз: очередь и пассажиры
        10 => 0.40f, // кубрик
        _ => 0.30f,  // канцелярия
    };
}