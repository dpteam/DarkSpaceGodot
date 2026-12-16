using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.StationGen;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON round-trip, клампов и валидации сохранения планировки станции.</summary>
public sealed class StationGenSaveStateTests
{
    [Fact]
    public void SaveState_JsonRoundTrip_PreservesLayoutExactly()
    {
        StationLayout layout = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 1, 9, 4);
        StationLayoutSaveState state = StationLayoutSaveState.FromLayout(layout);
        Assert.Equal(StationLayoutSaveState.CurrentSchemaVersion, state.SchemaVersion);

        string json = state.ToJson();
        Assert.False(string.IsNullOrWhiteSpace(json));
        Assert.DoesNotContain("\n", json, StringComparison.Ordinal);

        StationLayoutSaveState loaded = StationLayoutSaveState.FromJson(json);
        Assert.Equal(json, loaded.ToJson());

        StationLayout restored = loaded.ToLayout();
        StationLayoutValidationResult validation = StationLayoutValidator.Validate(restored);
        Assert.True(validation.IsValid, validation.ToString());
        Assert.Equal(json, StationLayoutSaveState.FromLayout(restored).ToJson());

        Assert.Equal(layout.WorldSeed, restored.WorldSeed);
        Assert.Equal(layout.GalaxyIndex, restored.GalaxyIndex);
        Assert.Equal(layout.SystemIndex, restored.SystemIndex);
        Assert.Equal(layout.StationIndex, restored.StationIndex);
        Assert.Equal(layout.StationSeed, restored.StationSeed);
        Assert.Equal(layout.StationTypeId, restored.StationTypeId);
        Assert.Equal(layout.Name, restored.Name);
        Assert.Equal(layout.RegistryCode, restored.RegistryCode);
        Assert.Equal(layout.Description, restored.Description);
        Assert.Equal(layout.SizeClass, restored.SizeClass);
        Assert.Equal(layout.Population, restored.Population);
        Assert.Equal(layout.Floors, restored.Floors);
        Assert.Equal(layout.Rooms.Count, restored.Rooms.Count);
        Assert.Equal(layout.Connections, restored.Connections);
        Assert.Equal(layout.Doors, restored.Doors);
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            RoomNode expected = layout.Rooms[i];
            RoomNode actual = restored.Rooms[i];
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Floor, actual.Floor);
            Assert.Equal(expected.TypeId, actual.TypeId);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Code, actual.Code);
            Assert.Equal(expected.SignText, actual.SignText);
            Assert.Equal(expected.X, actual.X);
            Assert.Equal(expected.Y, actual.Y);
            Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.Depth, actual.Depth);
            Assert.Equal(expected.Slots, actual.Slots);
            Assert.Equal(expected.Atmosphere, actual.Atmosphere);
        }
    }

    [Fact]
    public void SaveState_ToLayout_ClampsPopulation()
    {
        StationLayout layout = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 3, 0);
        StationLayoutSaveState tooHigh = StationLayoutSaveState.FromLayout(layout);
        tooHigh.Population = 9_999_999;
        StationLayout restoredHigh = StationLayoutSaveState.FromJson(tooHigh.ToJson()).ToLayout();
        Assert.Equal(StationGenConfig.MaxPopulationSupported, restoredHigh.Population);

        StationLayoutSaveState tooLow = StationLayoutSaveState.FromLayout(layout);
        tooLow.Population = -42;
        StationLayout restoredLow = StationLayoutSaveState.FromJson(tooLow.ToJson()).ToLayout();
        Assert.Equal(0, restoredLow.Population);

        StationLayoutSaveState boundary = StationLayoutSaveState.FromLayout(layout);
        boundary.Population = StationGenConfig.MaxPopulationSupported;
        Assert.Equal(StationGenConfig.MaxPopulationSupported, StationLayoutSaveState.FromJson(boundary.ToJson()).ToLayout().Population);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"SchemaVersion\":999,\"Floors\":[],\"Rooms\":[],\"Connections\":[],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":0,\"Floors\":[],\"Rooms\":[],\"Connections\":[],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":null,\"Rooms\":[],\"Connections\":[],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[],\"Rooms\":null,\"Connections\":[],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[],\"Rooms\":[],\"Connections\":null,\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[],\"Rooms\":[],\"Connections\":[],\"Doors\":null}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[null],\"Rooms\":[],\"Connections\":[],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[],\"Rooms\":[null],\"Connections\":[],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[],\"Rooms\":[{\"Id\":0,\"Slots\":null}],\"Connections\":[],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[],\"Rooms\":[{\"Id\":0,\"Slots\":[null]}],\"Connections\":[],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[],\"Rooms\":[],\"Connections\":[null],\"Doors\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Floors\":[],\"Rooms\":[],\"Connections\":[],\"Doors\":[null]}")]
    public void SaveState_FromJson_RejectsCorruptedData(string json)
    {
        Assert.Throws<InvalidDataException>(() => StationLayoutSaveState.FromJson(json));
    }

    [Fact]
    public void SaveState_FromJson_RejectsNullString()
    {
        Assert.Throws<ArgumentNullException>(() => StationLayoutSaveState.FromJson(null!));
    }

    [Fact]
    public void SaveState_ToLayout_RejectsStructuralCorruption()
    {
        StationLayout layout = StationLayoutGenerator.Generate(StationGenTestKit.DefaultWorldSeed, 0, 5, 1);
        string validJson = StationLayoutSaveState.FromLayout(layout).ToJson();

        // Неизвестный тип станции.
        StationLayoutSaveState unknownType = StationLayoutSaveState.FromJson(validJson);
        unknownType.StationTypeId = "unknown_station";
        Assert.Throws<InvalidDataException>(() => unknownType.ToLayout());

        // Неизвестная комната.
        StationLayoutSaveState unknownRoom = StationLayoutSaveState.FromJson(validJson);
        unknownRoom.Rooms![0].TypeId = "unknown_room";
        Assert.Throws<InvalidDataException>(() => unknownRoom.ToLayout());

        // Пересечение комнат на одном этаже.
        StationLayoutSaveState overlap = StationLayoutSaveState.FromJson(validJson);
        StationLayoutSaveState.RoomSaveState r0 = overlap.Rooms![0];
        StationLayoutSaveState.RoomSaveState r1 = overlap.Rooms[1];
        r1.Floor = r0.Floor;
        r1.X = r0.X;
        r1.Y = r0.Y;
        r1.Width = r0.Width;
        r1.Depth = r0.Depth;
        Assert.Throws<InvalidDataException>(() => overlap.ToLayout());

        // Удалённая связь нарушает связность и остовное дерево.
        StationLayoutSaveState missingConnection = StationLayoutSaveState.FromJson(validJson);
        missingConnection.Connections!.RemoveAt(0);
        for (int i = 0; i < missingConnection.Connections.Count; i++)
        {
            missingConnection.Connections[i].Id = i;
        }

        missingConnection.Doors!.RemoveAll(d => d.ConnectionId == 0);
        for (int i = 0; i < missingConnection.Doors.Count; i++)
        {
            missingConnection.Doors[i].Id = i;
            if (missingConnection.Doors[i].ConnectionId > 0)
            {
                missingConnection.Doors[i].ConnectionId--;
            }
        }

        Assert.Throws<InvalidDataException>(() => missingConnection.ToLayout());

        // Смещённая дверь.
        StationLayoutSaveState movedDoor = StationLayoutSaveState.FromJson(validJson);
        movedDoor.Doors![0].CellX += 999;
        Assert.Throws<InvalidDataException>(() => movedDoor.ToLayout());

        // Неверный enum.
        StationLayoutSaveState badEnum = StationLayoutSaveState.FromJson(validJson);
        badEnum.Rooms![0].Slots![0].Kind = (SlotKind)999;
        Assert.Throws<InvalidDataException>(() => badEnum.ToLayout());

        // Неверный класс размера.
        StationLayoutSaveState wrongSize = StationLayoutSaveState.FromJson(validJson);
        wrongSize.SizeClass = layout.SizeClass == StationSizeClass.Large
            ? StationSizeClass.Small
            : StationSizeClass.Large;
        Assert.Throws<InvalidDataException>(() => wrongSize.ToLayout());

        // Дубликат кода комнаты.
        StationLayoutSaveState duplicateCode = StationLayoutSaveState.FromJson(validJson);
        duplicateCode.Rooms![1].Code = duplicateCode.Rooms[0].Code;
        Assert.Throws<InvalidDataException>(() => duplicateCode.ToLayout());

        // Пустое название станции.
        StationLayoutSaveState emptyName = StationLayoutSaveState.FromJson(validJson);
        emptyName.Name = "   ";
        Assert.Throws<InvalidDataException>(() => emptyName.ToLayout());

        // Слот вне комнаты.
        StationLayoutSaveState outOfRoomSlot = StationLayoutSaveState.FromJson(validJson);
        outOfRoomSlot.Rooms![0].Slots![0].CellX = -10;
        Assert.Throws<InvalidDataException>(() => outOfRoomSlot.ToLayout());

        // Отсутствует обязательная комната dock.
        StationLayoutSaveState noDock = StationLayoutSaveState.FromJson(validJson);
        noDock.Rooms![0].TypeId = "maintenance_corridor";
        Assert.Throws<InvalidDataException>(() => noDock.ToLayout());

        // Удаление дома: список дверей пуст.
        StationLayoutSaveState noDoors = StationLayoutSaveState.FromJson(validJson);
        noDoors.Doors!.Clear();
        Assert.Throws<InvalidDataException>(() => noDoors.ToLayout());
    }

    [Fact]
    public void CoreStationGenSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string stationGenDir = Path.Combine(root!, "src", "Core", "StationGen");
        string[] files = Directory.GetFiles(stationGenDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTime.Today",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Environment.TickCount",
            "Stopwatch",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
