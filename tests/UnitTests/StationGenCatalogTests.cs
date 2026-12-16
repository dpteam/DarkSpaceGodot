using System;
using System.Collections.Generic;
using DarkSpace.Core.StationGen;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированного каталога типов станций и комнат.</summary>
public sealed class StationGenCatalogTests
{
    [Fact]
    public void Catalog_HasMinimumRequiredStationAndRoomTypes()
    {
        Assert.True(StationCatalog.StationTypes.Count >= 8, $"Типов станций слишком мало: {StationCatalog.StationTypes.Count}");
        Assert.True(StationCatalog.RoomTypes.Count >= 18, $"Типов комнат слишком мало: {StationCatalog.RoomTypes.Count}");
        Assert.Equal(9, StationCatalog.StationTypes.Count);
        Assert.Equal(21, StationCatalog.RoomTypes.Count);
        Assert.Equal(StationCatalog.StationTypes.Count, StationCatalog.StationById.Count);
        Assert.Equal(StationCatalog.RoomTypes.Count, StationCatalog.RoomById.Count);
    }

    [Fact]
    public void StationTypes_AreWellFormedAndUnique()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var sizeClasses = new HashSet<StationSizeClass>();
        int weightSum = 0;
        foreach (StationTypeDefinition type in StationCatalog.StationTypes)
        {
            Assert.True(ids.Add(type.Id), $"Дубликат типа станции: {type.Id}");
            Assert.Matches("^[a-z][a-z0-9_]*$", type.Id);
            Assert.False(string.IsNullOrWhiteSpace(type.DisplayName));
            Assert.InRange(type.DisplayName.Length, 4, 80);
            Assert.True(type.SelectionWeight > 0);
            weightSum += type.SelectionWeight;
            sizeClasses.Add(type.SizeClass);

            Assert.InRange(type.MinRooms, StationGenConfig.MinRoomsSupported, StationGenConfig.MaxRoomsSupported);
            Assert.InRange(type.MaxRooms, type.MinRooms, StationGenConfig.MaxRoomsSupported);
            Assert.InRange(type.MinFloors, StationGenConfig.MinFloorsSupported, StationGenConfig.MaxFloorsSupported);
            Assert.InRange(type.MaxFloors, type.MinFloors, StationGenConfig.MaxFloorsSupported);
            Assert.True(type.PopulationMin > 0 && type.PopulationMax >= type.PopulationMin);
            Assert.True(type.PopulationMax <= StationGenConfig.MaxPopulationSupported);

            Assert.True(type.Risks.Count > 0, $"У типа {type.Id} нет рисков.");
            Assert.True(type.Services.Count > 0, $"У типа {type.Id} нет услуг.");
            Assert.True(type.NamePatterns.Count >= 2);
            Assert.True(type.Descriptions.Count >= 1);
            foreach (string pattern in type.NamePatterns)
            {
                Assert.Contains("{0}", pattern, StringComparison.Ordinal);
            }

            foreach (string description in type.Descriptions)
            {
                Assert.False(string.IsNullOrWhiteSpace(description));
                Assert.DoesNotContain("{", description, StringComparison.Ordinal);
            }

            AssertWellFormedPalette(type.Id, type.Palette);

            Assert.True(type.RequiredRoomTypes.Count >= 1, $"У типа {type.Id} нет обязательных комнат.");
            Assert.True(type.PreferredRooms.Count >= 5, $"У типа {type.Id} слишком мало предпочтительных комнат.");
            var preferredIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (StationRoomWeight weight in type.PreferredRooms)
            {
                RoomTypeDefinition? room = StationCatalog.FindRoomType(weight.RoomTypeId);
                Assert.NotNull(room);
                Assert.True(preferredIds.Add(weight.RoomTypeId), $"Дубликат комнаты {weight.RoomTypeId} у типа {type.Id}");
                Assert.True(weight.Weight > 0);
                Assert.True(
                    StationCatalog.IsRoomAllowedOnStation(room!, type.Id),
                    $"Комната {room!.Id} не разрешена для типа {type.Id}, но указана в предпочтительных.");
            }

            foreach (string requiredId in type.RequiredRoomTypes)
            {
                RoomTypeDefinition? room = StationCatalog.FindRoomType(requiredId);
                Assert.NotNull(room);
                Assert.True(
                    StationCatalog.IsRoomAllowedOnStation(room!, type.Id),
                    $"Обязательная комната {requiredId} запрещена для типа {type.Id}.");
            }

            // Обязательные комнаты типа должны входить в предпочтительные (иначе вес не задан).
            foreach (string requiredId in type.RequiredRoomTypes)
            {
                Assert.Contains(requiredId, preferredIds);
            }

            if (type.MinFloors == 1)
            {
                foreach (string requiredId in type.RequiredRoomTypes)
                {
                    Assert.NotEqual(RoomFloorRule.UpperOnly, StationCatalog.FindRoomType(requiredId)!.FloorRule);
                }
            }
        }

        Assert.Equal(3, sizeClasses.Count);
        Assert.Contains(StationSizeClass.Small, sizeClasses);
        Assert.Contains(StationSizeClass.Medium, sizeClasses);
        Assert.Contains(StationSizeClass.Large, sizeClasses);
        Assert.Equal(weightSum, StationCatalog.TotalStationSelectionWeight);
    }

    [Fact]
    public void RoomTypes_AreWellFormedAndUnique()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var categories = new HashSet<RoomCategory>();
        var requiredGlobal = new HashSet<string>(StationCatalog.GlobalRequiredRoomTypes, StringComparer.Ordinal);
        Assert.Equal(2, requiredGlobal.Count);
        Assert.Contains("dock", requiredGlobal);
        Assert.Contains("concourse", requiredGlobal);
        foreach (string globalRequired in requiredGlobal)
        {
            Assert.NotNull(StationCatalog.FindRoomType(globalRequired));
        }

        foreach (RoomTypeDefinition room in StationCatalog.RoomTypes)
        {
            Assert.True(ids.Add(room.Id), $"Дубликат типа комнаты: {room.Id}");
            Assert.Matches("^[a-z][a-z0-9_]*$", room.Id);
            Assert.False(string.IsNullOrWhiteSpace(room.DisplayName));
            categories.Add(room.Category);

            int expectedWeight = room.SizeClass switch
            {
                StationSizeClass.Small => 1,
                StationSizeClass.Medium => 2,
                StationSizeClass.Large => 3,
                _ => throw new InvalidOperationException("Неизвестный класс размера комнаты."),
            };
            Assert.Equal(expectedWeight, room.AreaWeight);
            Assert.True(room.MinAreaCells > 0);
            Assert.True(room.MaxAreaCells >= room.MinAreaCells);
            Assert.True(room.MaxPerStation >= 0);

            Assert.True(room.Slots.Count >= 2, $"У комнаты {room.Id} слишком мало слотов.");
            int requiredCount = 0;
            foreach (RoomSlotSpec slot in room.Slots)
            {
                Assert.False(string.IsNullOrWhiteSpace(slot.Label));
                Assert.True(Enum.IsDefined(typeof(SlotKind), slot.Kind));
                Assert.InRange(slot.ChanceBasisPoints, 0, 10000);
                if (slot.IsRequired)
                {
                    requiredCount++;
                    Assert.Equal(10000, slot.ChanceBasisPoints);
                }
            }

            Assert.True(requiredCount >= 1, $"У комнаты {room.Id} нет обязательных слотов.");

            Assert.False(string.IsNullOrWhiteSpace(room.Atmosphere.AmbientSoundId));
            Assert.False(string.IsNullOrWhiteSpace(room.Atmosphere.AmbientSoundLabel));
            Assert.False(string.IsNullOrWhiteSpace(room.Atmosphere.LightPresetId));
            Assert.Matches("^#[0-9A-F]{6}$", room.Atmosphere.LightColorHex);
            Assert.InRange(room.Atmosphere.LightLevelPercent, 0, 100);

            Assert.True(room.SignPatterns.Count >= 2);
            foreach (string pattern in room.SignPatterns)
            {
                Assert.Contains("{0}", pattern, StringComparison.Ordinal);
                Assert.DoesNotContain("{1}", pattern, StringComparison.Ordinal);
            }

            foreach (string stationTypeId in room.AllowedStationTypes)
            {
                Assert.NotNull(StationCatalog.FindStationType(stationTypeId));
            }
        }

        Assert.True(categories.Count >= 12, $"Слишком мало категорий комнат: {categories.Count}");
        bool hasGroundOnly = false;
        bool hasUpperOnly = false;
        bool hasAnyFloor = false;
        foreach (RoomTypeDefinition room in StationCatalog.RoomTypes)
        {
            hasGroundOnly |= room.FloorRule == RoomFloorRule.GroundOnly;
            hasUpperOnly |= room.FloorRule == RoomFloorRule.UpperOnly;
            hasAnyFloor |= room.FloorRule == RoomFloorRule.Any;
        }

        Assert.True(hasGroundOnly);
        Assert.True(hasUpperOnly);
        Assert.True(hasAnyFloor);

        // Каждая комната каталога должна быть достижима хотя бы у одного типа станции.
        foreach (RoomTypeDefinition room in StationCatalog.RoomTypes)
        {
            if (requiredGlobal.Contains(room.Id))
            {
                continue;
            }

            bool referenced = false;
            foreach (StationTypeDefinition type in StationCatalog.StationTypes)
            {
                foreach (StationRoomWeight preferred in type.PreferredRooms)
                {
                    if (string.Equals(preferred.RoomTypeId, room.Id, StringComparison.Ordinal))
                    {
                        referenced = true;
                        break;
                    }
                }

                if (referenced)
                {
                    break;
                }
            }

            Assert.True(referenced, $"Комната {room.Id} не встречается ни в одном типе станции.");
        }
    }

    [Fact]
    public void Catalog_LookupsAndNullArguments_BehaveAsExpected()
    {
        Assert.NotNull(StationCatalog.FindStationType("coriolis_trade"));
        Assert.NotNull(StationCatalog.FindRoomType("concourse"));
        Assert.Null(StationCatalog.FindStationType("missing_type"));
        Assert.Null(StationCatalog.FindRoomType("missing_room"));
        Assert.Throws<ArgumentNullException>(() => StationCatalog.FindStationType(null!));
        Assert.Throws<ArgumentNullException>(() => StationCatalog.FindRoomType(null!));
        Assert.Throws<ArgumentNullException>(() => StationCatalog.IsRoomAllowedOnStation(null!, "free_pirate"));
        Assert.Throws<ArgumentNullException>(() => StationCatalog.IsRoomAllowedOnStation(StationCatalog.RoomTypes[0], null!));

        RoomTypeDefinition armory = StationCatalog.FindRoomType("armory")!;
        Assert.False(StationCatalog.IsRoomAllowedOnStation(armory, "order_monastery"));
        Assert.True(StationCatalog.IsRoomAllowedOnStation(armory, "naval_police"));
        RoomTypeDefinition buffet = StationCatalog.FindRoomType("buffet_bar")!;
        Assert.True(StationCatalog.IsRoomAllowedOnStation(buffet, "order_monastery"));
    }

    [Fact]
    public void SaveState_FromLayout_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => StationLayoutSaveState.FromLayout(null!));
    }

    private static void AssertWellFormedPalette(string stationId, StationPalette palette)
    {
        Assert.Matches("^#[0-9A-F]{6}$", palette.PrimaryHex);
        Assert.Matches("^#[0-9A-F]{6}$", palette.SecondaryHex);
        Assert.Matches("^#[0-9A-F]{6}$", palette.AccentHex);
        Assert.Matches("^#[0-9A-F]{6}$", palette.LightingHex);
        Assert.True(palette.StyleTags.Count >= 3, $"У палитры {stationId} слишком мало тегов стиля.");
        foreach (string tag in palette.StyleTags)
        {
            Assert.False(string.IsNullOrWhiteSpace(tag));
            Assert.Matches("^[a-z][a-z0-9_]*$", tag);
        }
    }
}
