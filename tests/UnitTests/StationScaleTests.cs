using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.StationGen;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты масштаба станций: десятки палуб, сотни комнат, широкие коридоры/атриумы,
/// высокие потолки, бюджеты стриминга LowSpec, связность и детерминизм.
/// </summary>
public sealed class StationScaleTests
{
    private const ulong WorldSeed = 0x51A7UL;

    private static MegaStationPlan Generate(
        int i,
        MegaStationTier? tier = null,
        string? stationType = null,
        MegaStationConfig? config = null)
        => MegaStationGenerator.Generate(new MegaStationRequest
        {
            WorldSeed = WorldSeed + ((ulong)i * 7919UL),
            GalaxyIndex = i % 4,
            SystemIndex = (i * 13) % MegaStationGenerator.MaxSystemIndexExclusive,
            StationIndex = i % 7,
            StationTypeId = stationType,
            Tier = tier,
            Config = config,
        });

    [Fact]
    public void Megastructure_HasManyDecksAndHundredsOfRooms()
    {
        for (int i = 0; i < 6; i++)
        {
            MegaStationPlan plan = Generate(i, MegaStationTier.Megastructure);
            Assert.Equal(MegaStationTier.Megastructure, plan.Tier);
            Assert.InRange(plan.Decks.Count, 16, MegaStationConfig.MaxDecksSupported);
            Assert.InRange(plan.Rooms.Count, 250, MegaStationConfig.MaxRoomsSupported);
            Assert.All(plan.Decks, deck => Assert.InRange(deck.RoomIds.Count, 1, MegaStationConfig.MaxRoomsPerDeck));
            Assert.True(MegaStationValidator.Validate(plan).IsValid);
        }
    }

    [Fact]
    public void TierScale_DeckCountsAndRoomCountsGrow()
    {
        var decks = new Dictionary<MegaStationTier, int>();
        var rooms = new Dictionary<MegaStationTier, int>();
        foreach (MegaStationTier tier in Enum.GetValues<MegaStationTier>())
        {
            MegaStationPlan plan = Generate(11, tier);
            decks[tier] = plan.Decks.Count;
            rooms[tier] = plan.Rooms.Count;
        }

        Assert.True(decks[MegaStationTier.Outpost] < decks[MegaStationTier.Standard]);
        Assert.True(decks[MegaStationTier.Standard] < decks[MegaStationTier.Grand]);
        Assert.True(decks[MegaStationTier.Grand] < decks[MegaStationTier.Megastructure]);
        Assert.True(rooms[MegaStationTier.Outpost] < rooms[MegaStationTier.Standard]);
        Assert.True(rooms[MegaStationTier.Standard] < rooms[MegaStationTier.Grand]);
        Assert.True(rooms[MegaStationTier.Grand] < rooms[MegaStationTier.Megastructure]);
        Assert.True(decks[MegaStationTier.Megastructure] >= 16);
        Assert.True(rooms[MegaStationTier.Megastructure] >= 250);
    }

    [Fact]
    public void Decks_ReserveSpaceForWideCorridorsAndAvenues()
    {
        for (int i = 0; i < 5; i++)
        {
            MegaStationPlan plan = Generate(i, MegaStationTier.Megastructure);
            foreach (StationDeck deck in plan.Decks)
            {
                if (deck.IsSecret || deck.RoomIds.Count < 4)
                {
                    continue;
                }

                int roomArea = 0;
                var deckRooms = new List<StationRoom>(deck.RoomIds.Count);
                foreach (int roomId in deck.RoomIds)
                {
                    StationRoom room = plan.Rooms[roomId];
                    roomArea += room.AreaCells;
                    deckRooms.Add(room);
                }

                int gridArea = deck.GridWidth * deck.GridDepth;
                Assert.True(
                    gridArea >= roomArea * 1.2,
                    $"Палуба {deck.Index}: сетка {gridArea} не оставляет места под коридоры (комнаты {roomArea}).");

                // Комнаты одного ряда разделены улицей минимум в 3 ячейки.
                for (int a = 0; a < deckRooms.Count; a++)
                {
                    for (int b = a + 1; b < deckRooms.Count; b++)
                    {
                        StationRoom first = deckRooms[a];
                        StationRoom second = deckRooms[b];
                        bool overlapY = first.Y < second.Y + second.Depth && second.Y < first.Y + first.Depth;
                        bool overlapX = first.X < second.X + second.Width && second.X < first.X + first.Width;
                        bool sameRow = first.Y == second.Y;
                        if (sameRow)
                        {
                            int gap = first.X < second.X
                                ? second.X - (first.X + first.Width)
                                : first.X - (second.X + second.Width);
                            Assert.True(gap >= MegaStationScale.MinCorridorWidthCells, $"Палуба {deck.Index}: узкий проход {gap} между {first.Code} и {second.Code}.");
                        }
                        else
                        {
                            Assert.False(overlapX && overlapY, $"Палуба {deck.Index}: комнаты пересекаются.");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void Rooms_HaveHighCeilingsAndGrandHalls()
    {
        for (int i = 0; i < 5; i++)
        {
            MegaStationPlan plan = Generate(i, MegaStationTier.Megastructure);
            Assert.Equal(MegaStationScale.DefaultCellSizeMeters, plan.CellSizeMeters, precision: 9);
            Assert.Equal(MegaStationScale.DefaultDeckHeightMeters, plan.DeckHeightMeters, precision: 9);
            Assert.True(plan.DeckHeightMeters >= 8.0);

            double largestCeiling = 0.0;
            int hallCount = 0;
            foreach (StationRoom room in plan.Rooms)
            {
                Assert.InRange(room.CeilingMeters, 2.6, plan.DeckHeightMeters);
                Assert.True(
                    room.CeilingMeters <= plan.DeckCeilingMeters(room.DeckIndex) + 0.0001,
                    $"Комната {room.Code}: потолок {room.CeilingMeters} выше палубного {plan.DeckCeilingMeters(room.DeckIndex)}.");
                largestCeiling = Math.Max(largestCeiling, room.CeilingMeters);
                if (MegaStationCatalog.IsGrandHall(room.Kind))
                {
                    hallCount++;
                    Assert.True(room.CeilingMeters >= 6.0, $"Зал {room.Code}: низкий потолок {room.CeilingMeters}.");
                    Assert.True(room.Width >= 20 && room.Depth >= 15, $"Зал {room.Code}: мал {room.Width}x{room.Depth}.");
                    Assert.True(plan.RoomWidthMeters(room) >= 40.0);
                }
            }

            Assert.True(largestCeiling >= 6.0);
            Assert.True(hallCount >= 6, $"Мегаструктура: мало крупных залов ({hallCount}).");
            foreach (StationDeck deck in plan.Decks)
            {
                double maxRoomCeiling = 0.0;
                foreach (int roomId in deck.RoomIds)
                {
                    maxRoomCeiling = Math.Max(maxRoomCeiling, plan.Rooms[roomId].CeilingMeters);
                }

                Assert.Equal(maxRoomCeiling, deck.CeilingMeters, precision: 9);
            }
        }
    }

    [Fact]
    public void Megastructure_RemainsConnectedAndHasElevators()
    {
        for (int i = 0; i < 4; i++)
        {
            MegaStationPlan plan = Generate(i, MegaStationTier.Megastructure);
            Assert.True(MegaStationValidator.Validate(plan).IsValid);
            foreach (StationRoom room in plan.Rooms)
            {
                if (!room.IsSecret)
                {
                    Assert.NotEmpty(plan.ComputeRoute(plan.EntryRoomId, room.Id));
                }
            }

            for (int d = 0; d + 1 < plan.Decks.Count; d++)
            {
                if (plan.Decks[d].IsSecret || plan.Decks[d + 1].IsSecret)
                {
                    continue;
                }

                Assert.Contains(
                    plan.Connections,
                    c => !c.IsSecret && c.IsVertical
                        && c.Kind == StationConnectionKind.Elevator
                        && Math.Min(c.DeckA, c.DeckB) == d
                        && Math.Max(c.DeckA, c.DeckB) == d + 1);
            }

            Assert.True(plan.LoopCount > 0);
        }
    }

    [Fact]
    public void ScalePlan_IsDeterministic()
    {
        string first = Fingerprint(Generate(23, MegaStationTier.Grand));
        string second = Fingerprint(Generate(23, MegaStationTier.Grand));
        Assert.Equal(first, second);
    }

    [Fact]
    public void LowSpec_StreamingBudgetsFitHugeStations()
    {
        var low = new MegaStationConfig { Quality = StationQualityProfile.LowSpec };
        for (int i = 0; i < 4; i++)
        {
            MegaStationPlan plan = Generate(i, MegaStationTier.Megastructure, config: low);
            MegaStationStreamingPlan streaming = plan.Streaming;
            Assert.Equal(StationQualityProfile.LowSpec, streaming.Quality);
            Assert.True(streaming.ChunkSize <= streaming.ActiveRoomBudget);
            Assert.True(streaming.MeshUnitBudget > 0);
            Assert.True(streaming.MemoryBudgetKb > 0);
            Assert.InRange(streaming.EstimatedPeakChunkMeshUnits, 1, streaming.MeshUnitBudget);
            Assert.InRange(streaming.EstimatedLoadedMemoryKb, 0, streaming.MemoryBudgetKb);
            Assert.True(streaming.Chunks.Count > plan.Decks.Count);

            var seen = new HashSet<int>();
            foreach (MegaStationStreamChunk chunk in streaming.Chunks)
            {
                Assert.InRange(chunk.RoomIds.Count, 1, streaming.ChunkSize);
                Assert.InRange(chunk.EstimatedMeshUnits, 1, streaming.MeshUnitBudget);
                foreach (int roomId in chunk.RoomIds)
                {
                    Assert.True(seen.Add(roomId));
                }
            }

            Assert.Equal(plan.Rooms.Count, seen.Count);
        }
    }

    [Fact]
    public void TierServices_GrowWithScale()
    {
        MegaStationPlan outpost = Generate(31, MegaStationTier.Outpost);
        MegaStationPlan megastructure = Generate(31, MegaStationTier.Megastructure);
        var outpostServices = new HashSet<StationServiceKind>();
        var megaServices = new HashSet<StationServiceKind>();
        foreach (StationRoom room in outpost.Rooms)
        {
            if (!room.IsSecret && room.Service.HasValue)
            {
                outpostServices.Add(room.Service.Value);
            }
        }

        foreach (StationRoom room in megastructure.Rooms)
        {
            if (!room.IsSecret && room.Service.HasValue)
            {
                megaServices.Add(room.Service.Value);
            }
        }

        Assert.True(megaServices.Count > outpostServices.Count);
        foreach (MegaRequiredRoom required in MegaStationCatalog.ExtraServiceRooms(
            MegaStationTier.Megastructure,
            megastructure.StationTypeId))
        {
            int count = 0;
            foreach (StationRoom room in megastructure.Rooms)
            {
                if (!room.IsSecret && room.Kind == required.Kind)
                {
                    count++;
                }
            }

            Assert.True(count >= required.Count, $"{required.Kind}: {count} < {required.Count}.");
        }
    }

    [Fact]
    public void StationGen_SupportsBiggerStations()
    {
        var config = new StationGenConfig
        {
            MinRooms = 48,
            MaxRooms = StationGenConfig.MaxRoomsSupported,
            MinFloors = 6,
            MaxFloors = StationGenConfig.MaxFloorsSupported,
        };
        for (int i = 0; i < 4; i++)
        {
            StationLayout layout = StationLayoutGenerator.Generate(WorldSeed, 0, 40 + i, i % 3, config);
            Assert.InRange(layout.Rooms.Count, 48, StationGenConfig.MaxRoomsSupported);
            Assert.InRange(layout.Floors.Count, 6, StationGenConfig.MaxFloorsSupported);
            Assert.True(StationLayoutValidator.Validate(layout).IsValid);
            var codes = new HashSet<string>(StringComparer.Ordinal);
            foreach (StationFloor floor in layout.Floors)
            {
                Assert.True(codes.Add(floor.Code));
                Assert.InRange(floor.GridWidth, StationLayoutValidator.MinGridDimension, StationLayoutValidator.MaxGridDimension);
                Assert.InRange(floor.GridDepth, StationLayoutValidator.MinGridDimension, StationLayoutValidator.MaxGridDimension);
            }
        }
    }

    private static string Fingerprint(MegaStationPlan plan)
    {
        var text = new StringBuilder(16 * 1024);
        text.Append(plan.StationSeed).Append('|').Append(plan.Tier).Append('|').Append(plan.Decks.Count)
            .Append('|').Append(plan.Rooms.Count).Append('|').Append(plan.Connections.Count).Append('\n');
        foreach (StationDeck deck in plan.Decks)
        {
            text.Append(deck.Code).Append(',').Append(deck.GridWidth).Append('x').Append(deck.GridDepth)
                .Append(',').Append(deck.CeilingMeters).Append('\n');
        }

        foreach (StationRoom room in plan.Rooms)
        {
            text.Append(room.Id).Append(':').Append(room.Kind).Append(',').Append(room.DeckIndex).Append(',')
                .Append(room.X).Append(',').Append(room.Y).Append(',').Append(room.Width).Append('x')
                .Append(room.Depth).Append(',').Append(room.CeilingMeters).Append('\n');
        }

        foreach (StationConnection connection in plan.Connections)
        {
            text.Append(connection.RoomAId).Append('-').Append(connection.RoomBId).Append(':')
                .Append(connection.Kind).Append(',').Append(connection.IsVertical).Append(',')
                .Append(connection.IsSecret).Append('\n');
        }

        return text.ToString();
    }
}