using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Построитель детерминированного плана стриминга и бюджетов по мега-плану.</summary>
internal static class MegaStationStreamingBuilder
{
    public static MegaStationStreamingPlan Build(
        IReadOnlyList<StationRoom> rooms,
        IReadOnlyList<StationConnection> connections,
        IReadOnlyList<StationDeck> decks,
        int entryRoomId,
        StationQualityProfile quality)
    {
        int chunkSize = MegaStationStreamingPlan.ChunkSizeFor(quality);
        int activeRooms = MegaStationStreamingPlan.ActiveRoomsFor(quality);
        int activeDecks = MegaStationStreamingPlan.ActiveDecksFor(quality);
        int maxChunks = MegaStationStreamingPlan.LoadedChunksFor(quality);
        int lod0Limit = MegaStationStreamingPlan.Lod0LimitFor(quality);
        int meshBudget = MegaStationStreamingPlan.MeshUnitsBudgetFor(quality);
        int memoryBudgetKb = MegaStationStreamingPlan.MemoryBudgetKbFor(quality);

        int[] rank = BuildBfsRank(rooms.Count, connections, entryRoomId);

        var chunks = new List<MegaStationStreamChunk>();
        int chunkIndex = 0;
        for (int d = 0; d < decks.Count; d++)
        {
            StationDeck deck = decks[d];
            if (deck.RoomIds.Count == 0)
            {
                continue;
            }

            var ordered = new List<int>(deck.RoomIds.Count);
            for (int i = 0; i < deck.RoomIds.Count; i++)
            {
                ordered.Add(deck.RoomIds[i]);
            }

            ordered.Sort((a, b) =>
            {
                int rankCompare = rank[a].CompareTo(rank[b]);
                return rankCompare != 0 ? rankCompare : a.CompareTo(b);
            });

            for (int start = 0; start < ordered.Count; start += chunkSize)
            {
                int count = Math.Min(chunkSize, ordered.Count - start);
                var chunkRoomIds = new List<int>(count);
                int meshUnits = 0;
                bool containsSecret = false;
                for (int i = 0; i < count; i++)
                {
                    int roomId = ordered[start + i];
                    StationRoom room = rooms[roomId];
                    chunkRoomIds.Add(roomId);
                    if (room.IsSecret)
                    {
                        containsSecret = true;
                    }

                    MegaRoomDefinition def = room.Definition;
                    meshUnits += (def.SizeWeight * 80) + (room.Slots.Count * 10) + (room.IsSecret ? 40 : 0);
                }

                int lod = LodFor(deck.Index, start == 0 && d == 0);
                chunks.Add(new MegaStationStreamChunk(
                    chunkIndex,
                    deck.Index,
                    chunkRoomIds,
                    meshUnits,
                    lod,
                    containsSecret));
                chunkIndex++;
            }
        }

        int peakMeshUnits = 0;
        long loadedMemoryKb = 0L;
        for (int i = 0; i < chunks.Count; i++)
        {
            peakMeshUnits = Math.Max(peakMeshUnits, chunks[i].EstimatedMeshUnits);
        }

        // Оценка активного набора: первые N чанков в порядке загрузки (1 условная единица ≈ 128 байт).
        for (int i = 0; i < chunks.Count && i < maxChunks; i++)
        {
            loadedMemoryKb += MemoryKbFor(chunks[i]);
        }

        return new MegaStationStreamingPlan
        {
            Quality = quality,
            ActiveRoomBudget = activeRooms,
            ActiveDeckBudget = activeDecks,
            MaxLoadedChunks = maxChunks,
            ChunkSize = chunkSize,
            Lod0RoomLimit = lod0Limit,
            MeshUnitBudget = meshBudget,
            MemoryBudgetKb = memoryBudgetKb,
            EstimatedPeakChunkMeshUnits = peakMeshUnits,
            EstimatedLoadedMemoryKb = (int)Math.Min(int.MaxValue, loadedMemoryKb),
            Chunks = chunks,
        };
    }

    /// <summary>Оценка памяти чанка в килобайтах по условным единицам геометрии.</summary>
    private static int MemoryKbFor(MegaStationStreamChunk chunk)
        => (chunk.EstimatedMeshUnits + 7) / 8;

    private static int LodFor(int deckIndex, bool isEntryChunk)
    {
        if (isEntryChunk)
        {
            return 0;
        }

        if (deckIndex <= 1)
        {
            return 1;
        }

        if (deckIndex <= 3)
        {
            return 2;
        }

        return 3;
    }

    private static int[] BuildBfsRank(int roomCount, IReadOnlyList<StationConnection> connections, int entryRoomId)
    {
        var adjacency = new List<int>[roomCount];
        for (int i = 0; i < roomCount; i++)
        {
            adjacency[i] = new List<int>(4);
        }

        // Обычные связи идут первыми, тайные — в конце очереди: так публичные комнаты получают меньший ранг.
        for (int pass = 0; pass < 2; pass++)
        {
            bool secrets = pass == 1;
            for (int i = 0; i < connections.Count; i++)
            {
                StationConnection c = connections[i];
                if (c.IsSecret != secrets)
                {
                    continue;
                }

                adjacency[c.RoomAId].Add(c.RoomBId);
                adjacency[c.RoomBId].Add(c.RoomAId);
            }
        }

        var rank = new int[roomCount];
        for (int i = 0; i < roomCount; i++)
        {
            rank[i] = int.MaxValue;
        }

        var queue = new Queue<int>();
        if (entryRoomId >= 0 && entryRoomId < roomCount)
        {
            rank[entryRoomId] = 0;
            queue.Enqueue(entryRoomId);
        }

        int order = 1;
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            List<int> neighbours = adjacency[current];
            for (int i = 0; i < neighbours.Count; i++)
            {
                int next = neighbours[i];
                if (rank[next] != int.MaxValue)
                {
                    continue;
                }

                rank[next] = order++;
                queue.Enqueue(next);
            }
        }

        return rank;
    }
}
