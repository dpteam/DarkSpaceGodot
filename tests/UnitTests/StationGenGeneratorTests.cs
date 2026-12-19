using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.StationGen;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class StationGenTestKit
{
    public const ulong DefaultWorldSeed = 0x51A7UL;

    public static string Format(StationLayout layout)
        => StationLayoutSaveState.FromLayout(layout).ToJson();

    public static List<StationLayout> GenerateSamples(int count, ulong worldSeed = DefaultWorldSeed)
    {
        var result = new List<StationLayout>(count);
        int stationIndex = 0;
        while (result.Count < count)
        {
            int galaxyIndex = stationIndex % 2;
            int systemIndex = (stationIndex / 2) % 25;
            int withinSystem = (stationIndex / 50) % 8;
            result.Add(StationLayoutGenerator.Generate(worldSeed, galaxyIndex, systemIndex, withinSystem));
            stationIndex++;
        }

        return result;
    }

    public static StationLayout GenerateOfType(string stationTypeId, int maxAttempts = 600)
    {
        for (int i = 0; i < maxAttempts; i++)
        {
            int galaxyIndex = i % 2;
            int systemIndex = (i / 2) % 20;
            int stationIndex = (i / 40) % 8;
            StationLayout layout = StationLayoutGenerator.Generate(DefaultWorldSeed, galaxyIndex, systemIndex, stationIndex);
            if (string.Equals(layout.StationTypeId, stationTypeId, StringComparison.Ordinal))
            {
                return layout;
            }
        }

        throw new InvalidOperationException($"Не удалось найти станцию типа {stationTypeId} за {maxAttempts} попыток.");
    }

    public static bool IsAdjacent(RoomNode a, RoomNode b)
    {
        int overlapY = Math.Min(a.Y + a.Depth, b.Y + b.Depth) - Math.Max(a.Y, b.Y);
        int overlapX = Math.Min(a.X + a.Width, b.X + b.Width) - Math.Max(a.X, b.X);
        bool verticalWall = overlapY > 0 && (a.X + a.Width == b.X || b.X + b.Width == a.X);
        bool horizontalWall = overlapX > 0 && (a.Y + a.Depth == b.Y || b.Y + b.Depth == a.Y);
        return verticalWall || horizontalWall;
    }
}

/// <summary>Тесты генератора планировок станций: детерминизм, каталоги, связность, лимиты, валидатор.</summary>
public sealed class StationGenGeneratorTests
{
    [Fact]
    public void Generate_SameInputs_IsDeterministic()
    {
        StationLayout first = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 12, 3);
        StationLayout second = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 12, 3);
        Assert.Equal(first.StationSeed, second.StationSeed);
        Assert.Equal(StationGenTestKit.Format(first), StationGenTestKit.Format(second));

        StationLayout defaultConfig = StationLayoutGenerator.Generate(
            StationGenTestKit.DefaultWorldSeed,
            0,
            12,
            3,
            StationGenConfig.Default);
        Assert.Equal(StationGenTestKit.Format(first), StationGenTestKit.Format(defaultConfig));
    }

    [Fact]
    public void Generate_DifferentInputs_ProduceDifferentLayouts()
    {
        StationLayout baseline = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 12, 0);
        string baselineText = StationGenTestKit.Format(baseline);

        StationLayout otherWorld = StationLayoutGenerator.Generate(0x7777UL, 0, 12, 0);
        StationLayout otherGalaxy = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 1, 12, 0);
        StationLayout otherSystem = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 13, 0);
        StationLayout otherStation = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 12, 1);

        Assert.NotEqual(baseline.StationSeed, otherWorld.StationSeed);
        Assert.NotEqual(baseline.StationSeed, otherGalaxy.StationSeed);
        Assert.NotEqual(baseline.StationSeed, otherSystem.StationSeed);
        Assert.NotEqual(baseline.StationSeed, otherStation.StationSeed);
        Assert.NotEqual(baselineText, StationGenTestKit.Format(otherWorld));
        Assert.NotEqual(baselineText, StationGenTestKit.Format(otherGalaxy));
        Assert.NotEqual(baselineText, StationGenTestKit.Format(otherSystem));
        Assert.NotEqual(baselineText, StationGenTestKit.Format(otherStation));
    }

    [Fact]
    public void Generate_AllStationTypesAndRoomTypes_AreReachableAcrossSeeds()
    {
        var stationTypes = new HashSet<string>(StringComparer.Ordinal);
        var roomTypes = new HashSet<string>(StringComparer.Ordinal);
        var stationDefinitions = new Dictionary<string, StationTypeDefinition>(StringComparer.Ordinal);
        foreach (StationTypeDefinition definition in StationCatalog.StationTypes)
        {
            stationDefinitions[definition.Id] = definition;
        }

        List<StationLayout> samples = StationGenTestKit.GenerateSamples(700);
        foreach (StationLayout layout in samples)
        {
            stationTypes.Add(layout.StationTypeId);
            Assert.True(stationDefinitions.ContainsKey(layout.StationTypeId));
            foreach (RoomNode room in layout.Rooms)
            {
                roomTypes.Add(room.TypeId);
            }
        }

        Assert.Equal(StationCatalog.StationTypes.Count, stationTypes.Count);
        Assert.Equal(StationCatalog.RoomTypes.Count, roomTypes.Count);
    }

    [Fact]
    public void Generate_StationSizeGrowsWithTypeClass()
    {
        var roomsByClass = new Dictionary<StationSizeClass, List<int>>();
        foreach (StationSizeClass sizeClass in Enum.GetValues<StationSizeClass>())
        {
            roomsByClass[sizeClass] = new List<int>();
        }

        List<StationLayout> samples = StationGenTestKit.GenerateSamples(400);
        foreach (StationLayout layout in samples)
        {
            roomsByClass[layout.SizeClass].Add(layout.Rooms.Count);
        }

        foreach (StationSizeClass sizeClass in Enum.GetValues<StationSizeClass>())
        {
            Assert.NotEmpty(roomsByClass[sizeClass]);
        }

        double averageSmall = Average(roomsByClass[StationSizeClass.Small]);
        double averageMedium = Average(roomsByClass[StationSizeClass.Medium]);
        double averageLarge = Average(roomsByClass[StationSizeClass.Large]);
        Assert.True(averageMedium > averageSmall, $"Medium ({averageMedium:F1}) должно быть больше Small ({averageSmall:F1}).");
        Assert.True(averageLarge > averageMedium, $"Large ({averageLarge:F1}) должно быть больше Medium ({averageMedium:F1}).");

        int maxSmall = 0;
        int minLarge = int.MaxValue;
        foreach (StationTypeDefinition type in StationCatalog.StationTypes)
        {
            if (type.SizeClass == StationSizeClass.Small)
            {
                maxSmall = Math.Max(maxSmall, type.MaxRooms);
            }
            else if (type.SizeClass == StationSizeClass.Large)
            {
                minLarge = Math.Min(minLarge, type.MinRooms);
            }
        }

        Assert.True(maxSmall < minLarge, $"Максимум комнат Small ({maxSmall}) должен быть меньше минимума Large ({minLarge}).");
    }

    [Fact]
    public void Generate_LayoutsAreValidAcrossManySeeds()
    {
        int checkedCount = 0;
        for (int world = 0; world < 4; world++)
        {
            ulong worldSeed = StationGenTestKit.DefaultWorldSeed + (ulong)world * 0x9E3779B9UL;
            for (int galaxyIndex = 0; galaxyIndex < 2; galaxyIndex++)
            {
                for (int systemIndex = 0; systemIndex < 12; systemIndex++)
                {
                    for (int stationIndex = 0; stationIndex < 2; stationIndex++)
                    {
                        StationLayout layout = StationLayoutGenerator.Generate(
                            worldSeed,
                            galaxyIndex,
                            systemIndex,
                            stationIndex);
                        checkedCount++;
                        StationLayoutValidationResult validation = StationLayoutValidator.Validate(layout);
                        Assert.True(validation.IsValid, $"Сид {worldSeed:X}/{galaxyIndex}/{systemIndex}/{stationIndex}: {validation}");
                        Assert.InRange(layout.Rooms.Count, StationLayoutGenerator.MinStationRooms, StationLayoutGenerator.MaxStationRooms);
                        Assert.InRange(layout.Floors.Count, StationGenConfig.MinFloorsSupported, StationGenConfig.MaxFloorsSupported);
                        Assert.Equal(layout.Rooms.Count - 1, CountNonLoopConnections(layout));
                        Assert.Equal(layout.Connections.Count, layout.Doors.Count);
                        Assert.True(layout.Population >= 0 && layout.Population <= StationGenConfig.MaxPopulationSupported);
                    }
                }
            }
        }

        Assert.Equal(4 * 2 * 12 * 2, checkedCount);
    }

    [Fact]
    public void Generate_LayoutGeometryHasNoOverlapsAndIsFullyReachable()
    {
        List<StationLayout> samples = StationGenTestKit.GenerateSamples(120);
        foreach (StationLayout layout in samples)
        {
            Assert.NotNull(layout.FindRoom(0));
            Assert.Null(layout.FindRoom(-1));
            Assert.Null(layout.FindRoom(layout.Rooms.Count));

            foreach (StationFloor floor in layout.Floors)
            {
                Assert.InRange(floor.GridWidth, StationLayoutValidator.MinGridDimension, StationLayoutValidator.MaxGridDimension);
                Assert.InRange(floor.GridDepth, StationLayoutValidator.MinGridDimension, StationLayoutValidator.MaxGridDimension);
                int roomsOnFloor = 0;
                foreach (RoomNode room in layout.Rooms)
                {
                    if (room.Floor != floor.Index)
                    {
                        continue;
                    }

                    roomsOnFloor++;
                    Assert.True(room.Width > 0 && room.Depth > 0);
                    Assert.True(room.X >= 0 && room.Y >= 0);
                    Assert.True(room.X + room.Width <= floor.GridWidth);
                    Assert.True(room.Y + room.Depth <= floor.GridDepth);
                    Assert.True(room.ContainsCell(room.CenterX, room.CenterY));
                    Assert.False(room.ContainsCell(room.X - 1, room.Y));
                    Assert.False(room.ContainsCell(room.X + room.Width, room.Y));
                    Assert.False(room.ContainsCell(room.X, room.Y - 1));
                    Assert.False(room.ContainsCell(room.X, room.Y + room.Depth));
                    foreach (RoomSlot slot in room.Slots)
                    {
                        Assert.True(room.ContainsCell(slot.CellX, slot.CellY));
                    }
                }

                Assert.InRange(roomsOnFloor, 1, StationGenConfig.MaxRoomsPerFloor);
            }

            // Наложения прямоугольников на одной палубе.
            for (int i = 0; i < layout.Rooms.Count; i++)
            {
                for (int j = i + 1; j < layout.Rooms.Count; j++)
                {
                    RoomNode a = layout.Rooms[i];
                    RoomNode b = layout.Rooms[j];
                    if (a.Floor != b.Floor)
                    {
                        continue;
                    }

                    bool overlap = a.X < b.X + b.Width
                        && b.X < a.X + a.Width
                        && a.Y < b.Y + b.Depth
                        && b.Y < a.Y + a.Depth;
                    Assert.False(overlap, $"Комнаты {a.Id} и {b.Id} пересекаются.");
                }
            }

            // Достижимость всех комнат от дока и конкорса по связям.
            RoomNode dock = FindRoomType(layout, "dock");
            RoomNode concourse = FindRoomType(layout, "concourse");
            Assert.Equal(0, dock.Floor);
            Assert.Equal(0, concourse.Floor);
            Assert.Equal(layout.Rooms.Count, CountReachable(layout, dock.Id));
            Assert.Equal(layout.Rooms.Count, CountReachable(layout, concourse.Id));

            // Каждая дверь горизонтальной связи совпадает с общей стеной комнат, а вертикальной — внутри комнаты A.
            foreach (DoorDef door in layout.Doors)
            {
                RoomConnection connection = layout.Connections[door.ConnectionId];
                RoomNode roomA = layout.Rooms[door.RoomAId];
                RoomNode roomB = layout.Rooms[door.RoomBId];
                Assert.Equal(connection.RoomAId, door.RoomAId);
                Assert.Equal(connection.RoomBId, door.RoomBId);
                if (connection.IsVertical)
                {
                    Assert.Equal(EdgeSide.Internal, door.Side);
                    Assert.True(roomA.ContainsCell(door.CellX, door.CellY));
                    Assert.True(door.Kind == DoorKind.Elevator || door.Kind == DoorKind.CargoLift);
                }
                else
                {
                    Assert.NotEqual(EdgeSide.Internal, door.Side);
                    Assert.True(StationGenTestKit.IsAdjacent(roomA, roomB));
                    if (door.Side == EdgeSide.East)
                    {
                        Assert.Equal(roomA.X + roomA.Width, roomB.X);
                        Assert.Equal(roomB.X, door.CellX);
                    }
                    else if (door.Side == EdgeSide.West)
                    {
                        Assert.Equal(roomB.X + roomB.Width, roomA.X);
                        Assert.Equal(roomA.X, door.CellX);
                    }
                    else if (door.Side == EdgeSide.South)
                    {
                        Assert.Equal(roomA.Y + roomA.Depth, roomB.Y);
                        Assert.Equal(roomB.Y, door.CellY);
                    }
                    else
                    {
                        Assert.Equal(roomB.Y + roomB.Depth, roomA.Y);
                        Assert.Equal(roomA.Y, door.CellY);
                    }
                }
            }
        }
    }

    [Fact]
    public void Generate_ContentInvariants_HoldForSamples()
    {
        List<StationLayout> samples = StationGenTestKit.GenerateSamples(150);
        foreach (StationLayout layout in samples)
        {
            StationTypeDefinition? type = StationCatalog.FindStationType(layout.StationTypeId);
            Assert.NotNull(type);
            Assert.Equal(type!.SizeClass, layout.SizeClass);
            Assert.False(string.IsNullOrWhiteSpace(layout.Name));
            Assert.DoesNotContain("{", layout.Name, StringComparison.Ordinal);
            Assert.Matches("^[A-Z]-[0-9]{3}$", layout.RegistryCode);
            Assert.False(string.IsNullOrWhiteSpace(layout.Description));
            Assert.InRange(layout.Population, type.PopulationMin, type.PopulationMax);

            var floorCodes = new HashSet<string>(StringComparer.Ordinal);
            foreach (StationFloor floor in layout.Floors)
            {
                Assert.True(floorCodes.Add(floor.Code));
                Assert.False(string.IsNullOrWhiteSpace(floor.Name));
            }

            var roomCodes = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomNode room in layout.Rooms)
            {
                Assert.True(roomCodes.Add(room.Code));
                Assert.Matches("^[A-H]-[0-9]{2}$", room.Code);
                Assert.False(string.IsNullOrWhiteSpace(room.Name));
                Assert.False(string.IsNullOrWhiteSpace(room.SignText));
                Assert.Equal(room.Name, room.SignText);
                RoomTypeDefinition? def = StationCatalog.FindRoomType(room.TypeId);
                Assert.NotNull(def);
                Assert.True(StationCatalog.IsRoomAllowedOnStation(def!, layout.StationTypeId));
                Assert.Equal(def!.Atmosphere, room.Atmosphere);
                Assert.InRange(room.AreaCells, def.MinAreaCells, def.MaxAreaCells);
                if (def.FloorRule == RoomFloorRule.GroundOnly)
                {
                    Assert.Equal(0, room.Floor);
                }
                else if (def.FloorRule == RoomFloorRule.UpperOnly)
                {
                    Assert.True(room.Floor > 0);
                }

                var slotKinds = new Dictionary<SlotKind, int>();
                foreach (RoomSlot slot in room.Slots)
                {
                    slotKinds[slot.Kind] = slotKinds.TryGetValue(slot.Kind, out int count) ? count + 1 : 1;
                    Assert.False(string.IsNullOrWhiteSpace(slot.Label));
                    Assert.True(room.ContainsCell(slot.CellX, slot.CellY));
                    Assert.True(Enum.IsDefined(typeof(SlotKind), slot.Kind));
                }

                var requiredKinds = new Dictionary<SlotKind, int>();
                foreach (RoomSlotSpec spec in def.Slots)
                {
                    if (spec.IsRequired)
                    {
                        requiredKinds[spec.Kind] = requiredKinds.TryGetValue(spec.Kind, out int count) ? count + 1 : 1;
                    }
                }

                foreach (KeyValuePair<SlotKind, int> pair in requiredKinds)
                {
                    Assert.True(slotKinds.TryGetValue(pair.Key, out int actual) && actual >= pair.Value);
                }
            }

            Assert.Contains(layout.Rooms, r => r.TypeId == "dock");
            Assert.Contains(layout.Rooms, r => r.TypeId == "concourse");
            foreach (string requiredId in type.RequiredRoomTypes)
            {
                Assert.Contains(layout.Rooms, r => r.TypeId == requiredId);
            }

            foreach (RoomConnection connection in layout.Connections)
            {
                Assert.True(Enum.IsDefined(typeof(RoomConnectionKind), connection.Kind));
                Assert.True(layout.FindRoom(connection.RoomAId) != null);
                Assert.True(layout.FindRoom(connection.RoomBId) != null);
                if (connection.IsLoop)
                {
                    Assert.False(connection.IsVertical);
                }
            }
        }
    }

    [Fact]
    public void Generate_ConfigNarrowsRangesAndLoops()
    {
        var narrow = new StationGenConfig
        {
            MinRooms = 9,
            MaxRooms = 12,
            MinFloors = 1,
            MaxFloors = 2,
            LoopChanceBasisPoints = 0,
            MaxExtraLoops = 0,
        };
        for (int i = 0; i < 80; i++)
        {
            int galaxyIndex = i % 2;
            int systemIndex = i % 15;
            int stationIndex = i % 7;
            StationLayout layout = StationLayoutGenerator.Generate(
                StationGenTestKit.DefaultWorldSeed,
                galaxyIndex,
                systemIndex,
                stationIndex,
                narrow);
            Assert.InRange(layout.Rooms.Count, 9, 12);
            Assert.InRange(layout.Floors.Count, 1, 2);
            Assert.Equal(layout.Rooms.Count - 1, layout.Connections.Count);
            Assert.DoesNotContain(layout.Connections, c => c.IsLoop);
            Assert.True(StationLayoutValidator.Validate(layout).IsValid);
        }

        var narrowRoomsManyLoops = new StationGenConfig
        {
            MinRooms = StationGenConfig.MinRoomsSupported,
            MaxRooms = StationGenConfig.MaxRoomsSupported,
            MinFloors = 1,
            MaxFloors = 4,
            LoopChanceBasisPoints = 10000,
            MaxExtraLoops = 4,
        };
        int totalLoops = 0;
        for (int i = 0; i < 100; i++)
        {
            StationLayout layout = StationLayoutGenerator.Generate(
                StationGenTestKit.DefaultWorldSeed,
                i % 2,
                i % 17,
                i % 5,
                narrowRoomsManyLoops);
            Assert.True(StationLayoutValidator.Validate(layout).IsValid);
            Assert.True(layout.Connections.Count <= layout.Rooms.Count - 1 + 4);
            foreach (RoomConnection connection in layout.Connections)
            {
                if (connection.IsLoop)
                {
                    totalLoops++;
                }
            }
        }

        Assert.True(totalLoops > 0, "При шансе петель 100% и лимите 4 не появилось ни одной петли.");
    }

    [Fact]
    public void Config_ValidateAndClamped_BehaveAsExpected()
    {
        StationGenConfig.Default.Validate();
        StationGenConfig clamped = StationGenConfig.Default.Clamped();
        Assert.Equal(StationGenConfig.Default.MinRooms, clamped.MinRooms);
        Assert.Equal(StationGenConfig.Default.MaxRooms, clamped.MaxRooms);
        Assert.Equal(StationGenConfig.Default.MinFloors, clamped.MinFloors);
        Assert.Equal(StationGenConfig.Default.MaxFloors, clamped.MaxFloors);
        Assert.Equal(StationGenConfig.Default.LoopChanceBasisPoints, clamped.LoopChanceBasisPoints);
        Assert.Equal(StationGenConfig.Default.MaxExtraLoops, clamped.MaxExtraLoops);
        Assert.Equal(StationGenConfig.Default.LoopChanceBasisPoints, clamped.Clamped().LoopChanceBasisPoints);

        var wild = new StationGenConfig
        {
            MinRooms = -5,
            MaxRooms = 999,
            MinFloors = -3,
            MaxFloors = 99,
            LoopChanceBasisPoints = 50000,
            MaxExtraLoops = 500,
        };
        StationGenConfig wildClamped = wild.Clamped();
        Assert.Equal(StationGenConfig.MinRoomsSupported, wildClamped.MinRooms);
        Assert.Equal(StationGenConfig.MaxRoomsSupported, wildClamped.MaxRooms);
        Assert.Equal(StationGenConfig.MinFloorsSupported, wildClamped.MinFloors);
        Assert.Equal(StationGenConfig.MaxFloorsSupported, wildClamped.MaxFloors);
        Assert.Equal(10000, wildClamped.LoopChanceBasisPoints);
        Assert.Equal(StationGenConfig.MaxExtraLoopsSupported, wildClamped.MaxExtraLoops);
        Assert.Equal(wildClamped.MinRooms, wildClamped.Clamped().MinRooms);
        Assert.Equal(wildClamped.MaxExtraLoops, wildClamped.Clamped().MaxExtraLoops);

        StationGenConfig[] badConfigs =
        {
            new() { MinRooms = -1 },
            new() { MinRooms = StationGenConfig.MinRoomsSupported - 1 },
            new() { MaxRooms = StationGenConfig.MaxRoomsSupported + 1 },
            new() { MinRooms = 15, MaxRooms = 12 },
            new() { MinFloors = 0 },
            new() { MaxFloors = StationGenConfig.MaxFloorsSupported + 1 },
            new() { MinFloors = 3, MaxFloors = 2 },
            new() { LoopChanceBasisPoints = -1 },
            new() { LoopChanceBasisPoints = 10001 },
            new() { MaxExtraLoops = -1 },
            new() { MaxExtraLoops = StationGenConfig.MaxExtraLoopsSupported + 1 },
        };
        foreach (StationGenConfig config in badConfigs)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => config.Validate());
            Assert.Throws<ArgumentOutOfRangeException>(
                () => StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 0, 0, config));
        }
    }

    [Fact]
    public void Generate_InvalidIndices_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StationLayoutGenerator.Generate(1UL, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StationLayoutGenerator.Generate(1UL, GalaxyGenerator.MaxGalaxyCount, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StationLayoutGenerator.Generate(1UL, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StationLayoutGenerator.Generate(1UL, 0, StationLayoutGenerator.MaxSystemIndexExclusive));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StationLayoutGenerator.Generate(1UL, 0, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StationLayoutGenerator.Generate(1UL, 0, 0, StationLayoutGenerator.MaxStationIndexExclusive));
    }

    [Fact]
    public void Generate_IsCultureInvariant()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
            string ru = StationGenTestKit.Format(StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 7, 2));

            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            string en = StationGenTestKit.Format(StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 7, 2));

            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            CultureInfo.CurrentUICulture = new CultureInfo("de-DE");
            string de = StationGenTestKit.Format(StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 7, 2));

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            string invariant = StationGenTestKit.Format(StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 7, 2));

            Assert.Equal(ru, en);
            Assert.Equal(ru, de);
            Assert.Equal(ru, invariant);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void Generate_DoesNotAffectLegacyWorldGeneration()
    {
        ulong worldSeed = StationGenTestKit.DefaultWorldSeed;
        GalaxyData galaxyBefore = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        StarSystemData systemBefore = StarSystemGenerator.GenerateSystem(galaxyBefore, 0);
        PlanetData planetBefore = PlanetGenerator.GeneratePlanet(systemBefore, 0);

        for (int stationIndex = 0; stationIndex < 12; stationIndex++)
        {
            StationLayoutGenerator.Generate(worldSeed, 0, 0, stationIndex);
        }

        GalaxyData galaxyAfter = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        StarSystemData systemAfter = StarSystemGenerator.GenerateSystem(galaxyAfter, 0);
        PlanetData planetAfter = PlanetGenerator.GeneratePlanet(systemAfter, 0);

        Assert.Equal(galaxyBefore, galaxyAfter);
        Assert.Equal(systemBefore, systemAfter);
        Assert.Equal(planetBefore.Name, planetAfter.Name);
        Assert.Equal(planetBefore.Type, planetAfter.Type);
        Assert.Equal(planetBefore.Seed, planetAfter.Seed);
    }

    [Fact]
    public void StationGenSeeds_AreDeterministicAndSensitiveToInputs()
    {
        ulong root = StationGenSeeds.Root(0x51A7UL);
        Assert.Equal(0x836A580DA633684FUL, root);
        Assert.Equal(root, StationGenSeeds.Root(0x51A7UL));
        Assert.NotEqual(root, StationGenSeeds.Root(0x7777UL));

        ulong keyA = StationGenSeeds.PackLocation(0, 1);
        ulong keyB = StationGenSeeds.PackLocation(1, 0);
        Assert.Equal(1UL, keyA);
        Assert.Equal(1UL << 32, keyB);

        ulong layoutSeed = StationGenSeeds.For(root, StationGenDomain.Layout, keyA, StationGenSeeds.PurposeLayoutSeed, 0);
        Assert.Equal(0xCF938839303DA83CUL, layoutSeed);
        Assert.Equal(
            0x1239C267456DAC02UL,
            StationGenSeeds.For(root, StationGenDomain.Layout, keyA, StationGenSeeds.PurposeTypePick, 0));
        Assert.Equal(
            0x5F5169581032AE6FUL,
            StationGenSeeds.For(root, StationGenDomain.Interior, StationGenSeeds.PackLocation(1, 0), StationGenSeeds.PurposeSlots, 3));
        Assert.Equal(
            layoutSeed,
            StationGenSeeds.For(root, StationGenDomain.Layout, keyA, StationGenSeeds.PurposeLayoutSeed, 0));
        Assert.NotEqual(
            layoutSeed,
            StationGenSeeds.For(root, StationGenDomain.Interior, keyA, StationGenSeeds.PurposeLayoutSeed, 0));
        Assert.NotEqual(
            layoutSeed,
            StationGenSeeds.For(root, StationGenDomain.Layout, keyB, StationGenSeeds.PurposeLayoutSeed, 0));
        Assert.NotEqual(
            layoutSeed,
            StationGenSeeds.For(root, StationGenDomain.Layout, keyA, StationGenSeeds.PurposeTypePick, 0));
        Assert.NotEqual(
            layoutSeed,
            StationGenSeeds.For(root, StationGenDomain.Layout, keyA, StationGenSeeds.PurposeLayoutSeed, 1));

        foreach (ulong hash in new[] { 0UL, 1UL, ulong.MaxValue, layoutSeed })
        {
            Assert.InRange(StationGenSeeds.BasisPoints(hash), 0, 9999);
        }
    }

    [Fact]
    public void Validator_DetectsBrokenLayouts()
    {
        Assert.False(StationLayoutValidator.Validate(null).IsValid);
        StationLayout layout = StationGenTestKit.GenerateOfType("coriolis_trade");

        // Пересечение комнат.
        var rooms = new List<RoomNode>(layout.Rooms);
        RoomNode first = rooms[0];
        RoomNode second = rooms[1];
        rooms[1] = CloneRoom(
            second.Id,
            first.Floor,
            second.TypeId,
            second.Name,
            second.Code,
            second.SignText,
            first.X,
            first.Y,
            first.Width,
            first.Depth,
            second.Slots);
        StationLayout overlap = CloneLayout(layout, rooms: rooms);
        Assert.False(StationLayoutValidator.Validate(overlap).IsValid);

        // Разрыв связи (убираем связь без петли).
        int removeIndex = -1;
        for (int i = 0; i < layout.Connections.Count; i++)
        {
            if (!layout.Connections[i].IsLoop)
            {
                removeIndex = i;
                break;
            }
        }

        Assert.True(removeIndex >= 0);
        StationLayout broken = CloneLayout(
            layout,
            connections: TrimConnections(layout.Connections, removeIndex),
            doors: ReindexDoors(layout.Doors, removeIndex));
        Assert.False(StationLayoutValidator.Validate(broken).IsValid);

        // Неверный тип станции.
        StationLayout wrongType = CloneLayout(layout, stationTypeId: "unknown_station");
        Assert.False(StationLayoutValidator.Validate(wrongType).IsValid);

        // Неизвестный тип комнаты.
        var badRooms = new List<RoomNode>(layout.Rooms);
        int dockIndex = -1;
        for (int i = 0; i < badRooms.Count; i++)
        {
            if (badRooms[i].TypeId == "dock")
            {
                dockIndex = i;
                break;
            }
        }

        Assert.True(dockIndex >= 0);
        RoomNode dock = badRooms[dockIndex];
        badRooms[dockIndex] = CloneRoom(
            dock.Id,
            dock.Floor,
            "unknown_room",
            dock.Name,
            dock.Code,
            dock.SignText,
            dock.X,
            dock.Y,
            dock.Width,
            dock.Depth,
            dock.Slots);
        Assert.False(StationLayoutValidator.Validate(CloneLayout(layout, rooms: badRooms)).IsValid);
    }

    private static double Average(List<int> values)
    {
        int sum = 0;
        foreach (int value in values)
        {
            sum += value;
        }

        return sum / (double)values.Count;
    }

    private static int CountNonLoopConnections(StationLayout layout)
    {
        int count = 0;
        foreach (RoomConnection connection in layout.Connections)
        {
            if (!connection.IsLoop)
            {
                count++;
            }
        }

        return count;
    }

    private static RoomNode FindRoomType(StationLayout layout, string typeId)
    {
        foreach (RoomNode room in layout.Rooms)
        {
            if (room.TypeId == typeId)
            {
                return room;
            }
        }

        throw new InvalidOperationException($"Комната типа {typeId} не найдена.");
    }

    private static int CountReachable(StationLayout layout, int startRoomId)
    {
        var adjacency = new Dictionary<int, List<int>>();
        foreach (RoomConnection connection in layout.Connections)
        {
            if (!adjacency.TryGetValue(connection.RoomAId, out List<int>? listA))
            {
                listA = new List<int>();
                adjacency[connection.RoomAId] = listA;
            }

            listA.Add(connection.RoomBId);
            if (!adjacency.TryGetValue(connection.RoomBId, out List<int>? listB))
            {
                listB = new List<int>();
                adjacency[connection.RoomBId] = listB;
            }

            listB.Add(connection.RoomAId);
        }

        var visited = new HashSet<int> { startRoomId };
        var queue = new Queue<int>();
        queue.Enqueue(startRoomId);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            if (!adjacency.TryGetValue(current, out List<int>? neighbors))
            {
                continue;
            }

            foreach (int next in neighbors)
            {
                if (visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return visited.Count;
    }

    private static RoomNode CloneRoom(
        int id,
        int floor,
        string typeId,
        string name,
        string code,
        string signText,
        int x,
        int y,
        int width,
        int depth,
        IReadOnlyList<RoomSlot> slots)
        => new()
        {
            Id = id,
            Floor = floor,
            TypeId = typeId,
            Name = name,
            Code = code,
            SignText = signText,
            X = x,
            Y = y,
            Width = width,
            Depth = depth,
            Slots = slots,
        };

    private static StationLayout CloneLayout(
        StationLayout source,
        string? stationTypeId = null,
        IReadOnlyList<RoomNode>? rooms = null,
        IReadOnlyList<RoomConnection>? connections = null,
        IReadOnlyList<DoorDef>? doors = null)
        => new()
        {
            WorldSeed = source.WorldSeed,
            GalaxyIndex = source.GalaxyIndex,
            SystemIndex = source.SystemIndex,
            StationIndex = source.StationIndex,
            StationSeed = source.StationSeed,
            StationTypeId = stationTypeId ?? source.StationTypeId,
            Name = source.Name,
            RegistryCode = source.RegistryCode,
            Description = source.Description,
            SizeClass = source.SizeClass,
            Population = source.Population,
            Floors = source.Floors,
            Rooms = rooms ?? source.Rooms,
            Connections = connections ?? source.Connections,
            Doors = doors ?? source.Doors,
        };

    private static List<RoomConnection> TrimConnections(IReadOnlyList<RoomConnection> source, int removeIndex)
    {
        var result = new List<RoomConnection>();
        foreach (RoomConnection connection in source)
        {
            if (connection.Id == removeIndex)
            {
                continue;
            }

            result.Add(connection with { Id = result.Count });
        }

        return result;
    }

    private static List<DoorDef> ReindexDoors(IReadOnlyList<DoorDef> source, int removedConnectionId)
    {
        var result = new List<DoorDef>();
        foreach (DoorDef door in source)
        {
            if (door.ConnectionId == removedConnectionId)
            {
                continue;
            }

            int connectionId = door.ConnectionId > removedConnectionId ? door.ConnectionId - 1 : door.ConnectionId;
            result.Add(door with { Id = result.Count, ConnectionId = connectionId });
        }

        return result;
    }
}
