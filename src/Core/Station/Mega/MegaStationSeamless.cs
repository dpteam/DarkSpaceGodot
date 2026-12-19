using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Роль якоря мега-станции в иерархии бесшовного мира.</summary>
public enum MegaStationSeamlessRole
{
    /// <summary>Внешний якорь станции в космосе (<see cref="AnchorKind.Station"/>).</summary>
    Station = 0,

    /// <summary>Корневой якорь интерьера станции (палубы/комнаты/лифты внутри станции).</summary>
    InteriorRoot = 1,

    /// <summary>Якорь палубы (вертикальный уровень в метрах от пола главной палубы).</summary>
    Deck = 2,

    /// <summary>Якорь комнаты (центр прямоугольника комнаты в метрах).</summary>
    Room = 3,

    /// <summary>Якорь чанка стриминга (центр группы комнат одной палубы).</summary>
    Chunk = 4,

    /// <summary>Якорь док-порта (совпадает с комнатой входа/дока).</summary>
    Dock = 5,
}

/// <summary>Описание якоря мега-станции для регистрации в <see cref="WorldAnchorGraph"/>.</summary>
/// <param name="AnchorId">Детерминированный идентификатор якоря.</param>
/// <param name="StableKey">Стабильный ASCII-ключ (для сети/отладки/повторного вывода).</param>
/// <param name="Kind">Тип якоря в графе бесшовного мира.</param>
/// <param name="Role">Роль якоря в иерархии станции.</param>
/// <param name="DeckIndex">Индекс палубы или -1.</param>
/// <param name="RoomId">Идентификатор комнаты или -1.</param>
/// <param name="LocalTransform">Локальный трансформ относительно родителя (метры переведены в а.е.).</param>
/// <param name="LodClass">Класс LOD/стриминга.</param>
/// <param name="RadiusAu">Характерный радиус для LOD/стриминга, а.е.</param>
public sealed record MegaStationSeamlessAnchor(
    WorldAnchorId AnchorId,
    string StableKey,
    AnchorKind Kind,
    MegaStationSeamlessRole Role,
    int DeckIndex,
    int RoomId,
    WorldTransform LocalTransform,
    SeamlessLodClass LodClass,
    double RadiusAu);

/// <summary>Непрерывный переход между комнатами (дверь/коридор/лифт/лестница/тайный проход) в терминах якорей.</summary>
/// <param name="ConnectionId">Идентификатор связи <see cref="StationConnection.Id"/>.</param>
/// <param name="RoomAAnchorId">Якорь первой комнаты.</param>
/// <param name="RoomBAnchorId">Якорь второй комнаты.</param>
/// <param name="RoomAId">Идентификатор первой комнаты.</param>
/// <param name="RoomBId">Идентификатор второй комнаты.</param>
/// <param name="Kind">Тип прохода.</param>
/// <param name="IsVertical">Истина для вертикального перехода (лифт/подъёмник/лестница).</param>
/// <param name="IsSecret">Истина для тайного прохода.</param>
public sealed record MegaStationSeamlessLink(
    int ConnectionId,
    WorldAnchorId RoomAAnchorId,
    WorldAnchorId RoomBAnchorId,
    int RoomAId,
    int RoomBId,
    StationConnectionKind Kind,
    bool IsVertical,
    bool IsSecret);

/// <summary>
/// Бесшовная привязка мега-станции: детерминированные якоря станции/палуб/комнат/чанков/дока,
/// локальные трансформы в метрах (переведённые в а.е.), цели стриминга и бюджеты
/// <see cref="SeamlessStreamingPlanner"/> / <see cref="SeamlessStreamingBudget"/>.
/// </summary>
/// <remarks>
/// <para>
/// Станция — реальный объект бесшовного мира: внешний якорь <see cref="AnchorKind.Station"/> вешается
/// на системный/планетарный якорь (или на якорь орбиты), а интерьер (палубы, комнаты, чанки, док-порт)
/// живёт как <see cref="AnchorKind.InteriorRoom"/> под станцией — без отдельных сцен, загрузочных экранов
/// и телепортов. Переходы между комнатами/этажами описаны <see cref="Links"/> (двери, лифты, лестницы,
/// тайные проходы) и непрерывными локальными трансформами.
/// </para>
/// <para>
/// Масштаб: 1 ячейка плана = <see cref="CellSizeMeters"/> (2 м) и высота палубы
/// <see cref="DeckHeightMeters"/> (8 м) по умолчанию; если план задаёт
/// <see cref="MegaStationPlan.CellSizeMeters"/> / <see cref="MegaStationPlan.DeckHeightMeters"/>, используется его
/// масштаб. Локальный ноль станции — центр описанного прямоугольника всех палуб на уровне пола главной палубы.
/// Оси: X — восток, Y — вверх, Z — юг. Метры хранятся в double и переводятся в а.е. через
/// <see cref="SeamlessUnits.MetersToAu"/>; для прогулки по станции совместимо с
/// <see cref="SeamlessFloatingOrigin.InteriorCellSizeAu"/>.
/// </para>
/// <para>
/// Стриминг: чанки <see cref="MegaStationStreamChunk"/> становятся целями
/// <see cref="SeamlessStreamTarget"/> класса <see cref="SeamlessLodClass.Interior"/> (внешний корпус —
/// <see cref="SeamlessLodClass.Station"/>), а бюджеты LowSpec/Balanced/High отображаются в
/// <see cref="SeamlessStreamingBudget"/>. Якоря и цели детерминированы от сида станции и кодов комнат,
/// поэтому хост и клиенты выводят одинаковую иерархию без передачи float-координат.
/// </para>
/// </remarks>
public sealed class MegaStationSeamlessBinding
{
    /// <summary>Размер одной ячейки плана в метрах (значение по умолчанию; план может задать своё).</summary>
    public const double CellSizeMeters = MegaStationScale.DefaultCellSizeMeters;

    /// <summary>Высота одной палубы в метрах по умолчанию (план может задать своё значение).</summary>
    public const double DeckHeightMeters = MegaStationScale.DefaultDeckHeightMeters;

    /// <summary>Минимальный радиус чанка в метрах.</summary>
    public const double MinChunkRadiusMeters = 4.0;

    private readonly MegaStationPlan _plan;
    private readonly double _cellSizeMeters;
    private readonly double _deckHeightMeters;
    private readonly double _halfFootprintX;
    private readonly double _halfFootprintZ;
    private readonly WorldAnchorId[] _deckAnchorIds;
    private readonly WorldAnchorId[] _roomAnchorIds;
    private readonly WorldAnchorId[] _chunkAnchorIds;
    private readonly WorldTransform[] _roomLocalTransforms;
    private readonly WorldTransform[] _chunkLocalTransforms;
    private readonly double[] _chunkRadiiAu;
    private readonly int[] _roomToChunk;
    private readonly MegaStationStreamingPlan _streaming;
    private readonly IReadOnlyList<SeamlessStreamTarget> _chunkTargets;

    private MegaStationSeamlessBinding(MegaStationPlan plan)
    {
        _plan = plan;
        _streaming = plan.Streaming;
        _cellSizeMeters = NormalizeScale(plan.CellSizeMeters, CellSizeMeters);
        _deckHeightMeters = NormalizeScale(plan.DeckHeightMeters, DeckHeightMeters);
        double maxGridWidth = 0.0;
        double maxGridDepth = 0.0;
        for (int d = 0; d < plan.Decks.Count; d++)
        {
            maxGridWidth = Math.Max(maxGridWidth, plan.Decks[d].GridWidth);
            maxGridDepth = Math.Max(maxGridDepth, plan.Decks[d].GridDepth);
        }

        _halfFootprintX = maxGridWidth * _cellSizeMeters * 0.5;
        _halfFootprintZ = maxGridDepth * _cellSizeMeters * 0.5;

        StationAnchorId = MakeAnchorId("station");
        InteriorRootAnchorId = MakeAnchorId("interior");
        DockAnchorId = MakeAnchorId($"dock:{plan.Rooms[plan.EntryRoomId].Code}");

        _deckAnchorIds = new WorldAnchorId[plan.Decks.Count];
        var deckAnchors = new List<MegaStationSeamlessAnchor>(plan.Decks.Count);
        for (int d = 0; d < plan.Decks.Count; d++)
        {
            StationDeck deck = plan.Decks[d];
            WorldAnchorId id = MakeAnchorId($"deck:{deck.Code}");
            _deckAnchorIds[d] = id;
            WorldTransform local = WorldTransform.FromMeters(new Vector3D(0.0, deck.Index * _deckHeightMeters, 0.0));
            deckAnchors.Add(new MegaStationSeamlessAnchor(
                id,
                StableKey($"deck:{deck.Code}"),
                AnchorKind.InteriorRoom,
                MegaStationSeamlessRole.Deck,
                deck.Index,
                -1,
                local,
                SeamlessLodClass.Interior,
                Math.Max(SeamlessUnits.MetersToAu(_deckHeightMeters * 0.5), 1.0e-12)));
        }

        _roomAnchorIds = new WorldAnchorId[plan.Rooms.Count];
        _roomLocalTransforms = new WorldTransform[plan.Rooms.Count];
        var roomAnchors = new List<MegaStationSeamlessAnchor>(plan.Rooms.Count);
        double maxExtentMeters = 20.0;
        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            WorldAnchorId id = MakeAnchorId($"room:{room.Code}");
            _roomAnchorIds[room.Id] = id;
            WorldTransform local = WorldTransform.FromMeters(RoomCenterMeters(room));
            _roomLocalTransforms[room.Id] = local;
            double radiusMeters = RoomRadiusMeters(room);
            roomAnchors.Add(new MegaStationSeamlessAnchor(
                id,
                StableKey($"room:{room.Code}"),
                AnchorKind.InteriorRoom,
                MegaStationSeamlessRole.Room,
                room.DeckIndex,
                room.Id,
                local,
                SeamlessLodClass.Interior,
                SeamlessUnits.MetersToAu(radiusMeters)));

            double minX = (room.X * _cellSizeMeters) - _halfFootprintX;
            double maxX = ((room.X + room.Width) * _cellSizeMeters) - _halfFootprintX;
            double minZ = (room.Y * _cellSizeMeters) - _halfFootprintZ;
            double maxZ = ((room.Y + room.Depth) * _cellSizeMeters) - _halfFootprintZ;
            double y = room.DeckIndex * _deckHeightMeters;
            double extent = Math.Sqrt(
                (Math.Max(Math.Abs(minX), Math.Abs(maxX)) * Math.Max(Math.Abs(minX), Math.Abs(maxX)))
                + (Math.Max(Math.Abs(minZ), Math.Abs(maxZ)) * Math.Max(Math.Abs(minZ), Math.Abs(maxZ)))
                + ((y + (_deckHeightMeters * 0.5)) * (y + (_deckHeightMeters * 0.5))));
            maxExtentMeters = Math.Max(maxExtentMeters, extent);
        }

        StationExteriorRadiusAu = SeamlessUnits.MetersToAu(maxExtentMeters);

        var dockRoom = plan.Rooms[plan.EntryRoomId];
        var dockAnchor = new MegaStationSeamlessAnchor(
            DockAnchorId,
            StableKey($"dock:{dockRoom.Code}"),
            AnchorKind.InteriorRoom,
            MegaStationSeamlessRole.Dock,
            dockRoom.DeckIndex,
            dockRoom.Id,
            _roomLocalTransforms[dockRoom.Id],
            SeamlessLodClass.Interior,
            SeamlessUnits.MetersToAu(RoomRadiusMeters(dockRoom) + 2.0));

        _chunkAnchorIds = new WorldAnchorId[_streaming.Chunks.Count];
        _chunkLocalTransforms = new WorldTransform[_streaming.Chunks.Count];
        _chunkRadiiAu = new double[_streaming.Chunks.Count];
        _roomToChunk = new int[plan.Rooms.Count];
        for (int i = 0; i < _roomToChunk.Length; i++)
        {
            _roomToChunk[i] = -1;
        }

        var chunkAnchors = new List<MegaStationSeamlessAnchor>(_streaming.Chunks.Count);
        var chunkTargets = new List<SeamlessStreamTarget>(_streaming.Chunks.Count);
        for (int c = 0; c < _streaming.Chunks.Count; c++)
        {
            MegaStationStreamChunk chunk = _streaming.Chunks[c];
            WorldAnchorId id = MakeAnchorId(string.Create(CultureInfo.InvariantCulture, $"chunk:{chunk.Index:00}"));
            _chunkAnchorIds[c] = id;
            ComputeChunkGeometry(chunk, out WorldTransform local, out double radiusMeters);
            _chunkLocalTransforms[c] = local;
            double radiusAu = SeamlessUnits.MetersToAu(Math.Max(MinChunkRadiusMeters, radiusMeters));
            _chunkRadiiAu[c] = radiusAu;
            for (int r = 0; r < chunk.RoomIds.Count; r++)
            {
                int roomId = chunk.RoomIds[r];
                if (roomId >= 0 && roomId < _roomToChunk.Length)
                {
                    _roomToChunk[roomId] = c;
                }
            }

            chunkAnchors.Add(new MegaStationSeamlessAnchor(
                id,
                StableKey(string.Create(CultureInfo.InvariantCulture, $"chunk:{chunk.Index:00}")),
                AnchorKind.InteriorRoom,
                MegaStationSeamlessRole.Chunk,
                chunk.DeckIndex,
                -1,
                local,
                SeamlessLodClass.Interior,
                radiusAu));

            double importance = c == 0
                ? 1.0
                : chunk.LodLevel == 0 ? 0.9 : chunk.LodLevel == 1 ? 0.65 : chunk.ContainsSecretRoom ? 0.35 : 0.45;
            int roomCount = Math.Max(1, chunk.RoomIds.Count);
            long memoryBytes = 32_768L + (roomCount * 65_536L);
            int triangles = Math.Max(64, chunk.EstimatedMeshUnits);
            chunkTargets.Add(new SeamlessStreamTarget(
                AnchorId: id,
                LodClass: SeamlessLodClass.Interior,
                RadiusAu: radiusAu,
                Importance: importance,
                Visible: true,
                ChunkCount: roomCount,
                Triangles: triangles,
                MemoryBytes: memoryBytes));
        }

        _chunkTargets = chunkTargets;

        var anchors = new List<MegaStationSeamlessAnchor>(2 + plan.Decks.Count + plan.Rooms.Count + _streaming.Chunks.Count + 1)
        {
            new MegaStationSeamlessAnchor(
                StationAnchorId,
                StableKey("station"),
                AnchorKind.Station,
                MegaStationSeamlessRole.Station,
                -1,
                -1,
                WorldTransform.Identity,
                SeamlessLodClass.Station,
                StationExteriorRadiusAu),
            new MegaStationSeamlessAnchor(
                InteriorRootAnchorId,
                StableKey("interior"),
                AnchorKind.InteriorRoom,
                MegaStationSeamlessRole.InteriorRoot,
                -1,
                -1,
                WorldTransform.Identity,
                SeamlessLodClass.Interior,
                StationExteriorRadiusAu),
            dockAnchor,
        };
        anchors.AddRange(deckAnchors);
        anchors.AddRange(roomAnchors);
        anchors.AddRange(chunkAnchors);
        Anchors = anchors;
        DeckAnchors = deckAnchors;
        RoomAnchors = roomAnchors;
        ChunkAnchors = chunkAnchors;

        var links = new List<MegaStationSeamlessLink>(plan.Connections.Count);
        for (int i = 0; i < plan.Connections.Count; i++)
        {
            StationConnection connection = plan.Connections[i];
            links.Add(new MegaStationSeamlessLink(
                connection.Id,
                _roomAnchorIds[connection.RoomAId],
                _roomAnchorIds[connection.RoomBId],
                connection.RoomAId,
                connection.RoomBId,
                connection.Kind,
                connection.IsVertical,
                connection.IsSecret));
        }

        Links = links;
    }

    /// <summary>Создаёт бесшовную привязку для мега-плана станции.</summary>
    /// <param name="plan">План мега-станции.</param>
    /// <returns>Детерминированная привязка якорей, целей и бюджетов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static MegaStationSeamlessBinding Create(MegaStationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return new MegaStationSeamlessBinding(plan);
    }

    /// <summary>Исходный план станции.</summary>
    public MegaStationPlan Plan => _plan;

    /// <summary>Внешний якорь станции (<see cref="AnchorKind.Station"/>).</summary>
    public WorldAnchorId StationAnchorId { get; }

    /// <summary>Корневой якорь интерьера станции (палубы/комнаты/лифты).</summary>
    public WorldAnchorId InteriorRootAnchorId { get; }

    /// <summary>Якорь док-порта (комната входа/дока).</summary>
    public WorldAnchorId DockAnchorId { get; }

    /// <summary>Радиус внешнего корпуса станции для LOD, а.е.</summary>
    public double StationExteriorRadiusAu { get; }

    /// <summary>Все якоря станции в детерминированном порядке (станция, интерьер, док, палубы, комнаты, чанки).</summary>
    public IReadOnlyList<MegaStationSeamlessAnchor> Anchors { get; }

    /// <summary>Якоря палуб.</summary>
    public IReadOnlyList<MegaStationSeamlessAnchor> DeckAnchors { get; }

    /// <summary>Якоря комнат в порядке <see cref="MegaStationPlan.Rooms"/>.</summary>
    public IReadOnlyList<MegaStationSeamlessAnchor> RoomAnchors { get; }

    /// <summary>Якоря чанков стриминга в порядке <see cref="MegaStationStreamingPlan.Chunks"/>.</summary>
    public IReadOnlyList<MegaStationSeamlessAnchor> ChunkAnchors { get; }

    /// <summary>Непрерывные переходы между комнатами (двери/коридоры/лифты/лестницы/тайные проходы).</summary>
    public IReadOnlyList<MegaStationSeamlessLink> Links { get; }

    /// <summary>Цели стриминга для всех чанков (класс LOD <see cref="SeamlessLodClass.Interior"/>).</summary>
    public IReadOnlyList<SeamlessStreamTarget> ChunkTargets => _chunkTargets;

    /// <summary>Возвращает якорь палубы по индексу.</summary>
    /// <param name="deckIndex">Индекс палубы.</param>
    /// <exception cref="ArgumentOutOfRangeException">Индекс вне диапазона.</exception>
    public WorldAnchorId DeckAnchorId(int deckIndex)
    {
        if (deckIndex < 0 || deckIndex >= _deckAnchorIds.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(deckIndex), deckIndex, "Индекс палубы вне диапазона.");
        }

        return _deckAnchorIds[deckIndex];
    }

    /// <summary>Возвращает якорь комнаты по идентификатору.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    /// <exception cref="ArgumentOutOfRangeException">Идентификатор вне диапазона.</exception>
    public WorldAnchorId RoomAnchorId(int roomId)
    {
        if (roomId < 0 || roomId >= _roomAnchorIds.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(roomId), roomId, "Идентификатор комнаты вне диапазона.");
        }

        return _roomAnchorIds[roomId];
    }

    /// <summary>Возвращает якорь чанка по индексу.</summary>
    /// <param name="chunkIndex">Индекс чанка.</param>
    /// <exception cref="ArgumentOutOfRangeException">Индекс вне диапазона.</exception>
    public WorldAnchorId ChunkAnchorId(int chunkIndex)
    {
        if (chunkIndex < 0 || chunkIndex >= _chunkAnchorIds.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkIndex), chunkIndex, "Индекс чанка вне диапазона.");
        }

        return _chunkAnchorIds[chunkIndex];
    }

    /// <summary>Возвращает индекс чанка, содержащего комнату, или -1.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    public int ChunkIndexForRoom(int roomId)
        => roomId >= 0 && roomId < _roomToChunk.Length ? _roomToChunk[roomId] : -1;

    /// <summary>Локальный трансформ комнаты относительно якоря станции (метры, переведённые в а.е.).</summary>
    /// <param name="room">Комната плана.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="room"/> равен <see langword="null"/>.</exception>
    public WorldTransform RoomLocalTransform(StationRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);
        return WorldTransform.FromMeters(RoomCenterMeters(room));
    }

    /// <summary>Локальный трансформ комнаты по идентификатору.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    /// <exception cref="ArgumentOutOfRangeException">Идентификатор вне диапазона.</exception>
    public WorldTransform RoomLocalTransform(int roomId)
    {
        if (roomId < 0 || roomId >= _roomLocalTransforms.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(roomId), roomId, "Идентификатор комнаты вне диапазона.");
        }

        return _roomLocalTransforms[roomId];
    }

    /// <summary>Локальный трансформ палубы относительно якоря станции.</summary>
    /// <param name="deck">Палуба плана.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="deck"/> равен <see langword="null"/>.</exception>
    public WorldTransform DeckLocalTransform(StationDeck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return WorldTransform.FromMeters(new Vector3D(0.0, deck.Index * _deckHeightMeters, 0.0));
    }

    /// <summary>Локальный трансформ чанка (центр группы комнат) относительно якоря станции.</summary>
    /// <param name="chunkIndex">Индекс чанка.</param>
    /// <exception cref="ArgumentOutOfRangeException">Индекс вне диапазона.</exception>
    public WorldTransform ChunkLocalTransform(int chunkIndex)
    {
        if (chunkIndex < 0 || chunkIndex >= _chunkLocalTransforms.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkIndex), chunkIndex, "Индекс чанка вне диапазона.");
        }

        return _chunkLocalTransforms[chunkIndex];
    }

    /// <summary>Радиус чанка для LOD/стриминга, а.е.</summary>
    /// <param name="chunkIndex">Индекс чанка.</param>
    /// <exception cref="ArgumentOutOfRangeException">Индекс вне диапазона.</exception>
    public double ChunkRadiusAu(int chunkIndex)
    {
        if (chunkIndex < 0 || chunkIndex >= _chunkRadiiAu.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkIndex), chunkIndex, "Индекс чанка вне диапазона.");
        }

        return _chunkRadiiAu[chunkIndex];
    }

    /// <summary>Радиус комнаты для LOD, а.е.</summary>
    /// <param name="room">Комната плана.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="room"/> равен <see langword="null"/>.</exception>
    public double RoomRadiusAu(StationRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);
        return SeamlessUnits.MetersToAu(RoomRadiusMeters(room));
    }

    /// <summary>Создаёт цель стриминга для внешнего корпуса станции (<see cref="SeamlessLodClass.Station"/>).</summary>
    public SeamlessStreamTarget CreateExteriorTarget()
        => new(
            AnchorId: StationAnchorId,
            LodClass: SeamlessLodClass.Station,
            RadiusAu: StationExteriorRadiusAu,
            Importance: 0.9,
            Visible: true,
            ChunkCount: 1,
            Triangles: 1024,
            MemoryBytes: 262_144);

    /// <summary>Создаёт копию списка целей стриминга всех чанков.</summary>
    public IReadOnlyList<SeamlessStreamTarget> CreateChunkTargets()
    {
        var copy = new List<SeamlessStreamTarget>(_chunkTargets.Count);
        copy.AddRange(_chunkTargets);
        return copy;
    }

    /// <summary>Возвращает бюджет стриминга бесшовного мира для профиля качества станции.</summary>
    /// <param name="quality">Профиль качества станции.</param>
    /// <returns>Бюджет, прижатый к допустимым пределам <see cref="SeamlessStreamingBudget"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Неизвестный профиль качества.</exception>
    public static SeamlessStreamingBudget CreateBudget(StationQualityProfile quality)
    {
        SeamlessStreamingBudget budget = quality switch
        {
            StationQualityProfile.LowSpec => new SeamlessStreamingBudget
            {
                MaxObjectsPerFrame = 2,
                MaxChunksPerFrame = 8,
                MaxTrianglesPerFrame = 4_000,
                MaxMemoryBytesPerFrame = 2L * 1024L * 1024L,
                MaxCachedObjects = 2,
                MaxCachedChunks = 8,
                MaxCachedTriangles = 64_000,
                MaxCachedMemoryBytes = 32L * 1024L * 1024L,
                GenerationSpeedMultiplier = 0.5,
                LodDetailScale = 0.5,
            },
            StationQualityProfile.High => new SeamlessStreamingBudget
            {
                MaxObjectsPerFrame = 8,
                MaxChunksPerFrame = 40,
                MaxTrianglesPerFrame = 64_000,
                MaxMemoryBytesPerFrame = 16L * 1024L * 1024L,
                MaxCachedObjects = 10,
                MaxCachedChunks = 40,
                MaxCachedTriangles = 1_024_000,
                MaxCachedMemoryBytes = 512L * 1024L * 1024L,
                GenerationSpeedMultiplier = 1.5,
                LodDetailScale = 1.5,
            },
            StationQualityProfile.Balanced => new SeamlessStreamingBudget
            {
                MaxObjectsPerFrame = 4,
                MaxChunksPerFrame = 18,
                MaxTrianglesPerFrame = 16_000,
                MaxMemoryBytesPerFrame = 8L * 1024L * 1024L,
                MaxCachedObjects = 5,
                MaxCachedChunks = 18,
                MaxCachedTriangles = 256_000,
                MaxCachedMemoryBytes = 128L * 1024L * 1024L,
                GenerationSpeedMultiplier = 1.0,
                LodDetailScale = 1.0,
            },
            _ => throw new ArgumentOutOfRangeException(nameof(quality), quality, "Неизвестный профиль качества станции."),
        };
        return budget.Clamped();
    }

    /// <summary>Преобразует профиль качества станции в уровень качества бесшовного мира.</summary>
    /// <param name="quality">Профиль качества станции.</param>
    /// <exception cref="ArgumentOutOfRangeException">Неизвестный профиль качества.</exception>
    public static SeamlessQualityLevel ToSeamlessQualityLevel(StationQualityProfile quality) => quality switch
    {
        StationQualityProfile.LowSpec => SeamlessQualityLevel.LowSpec,
        StationQualityProfile.Balanced => SeamlessQualityLevel.Medium,
        StationQualityProfile.High => SeamlessQualityLevel.High,
        _ => throw new ArgumentOutOfRangeException(nameof(quality), quality, "Неизвестный профиль качества станции."),
    };

    /// <summary>
    /// Регистрирует якоря станции, док-порта, палуб, комнат и чанков в <see cref="WorldAnchorGraph"/>.
    /// </summary>
    /// <param name="graph">Граф якорей бесшовного мира.</param>
    /// <param name="parentAnchorId">Родитель станции (планета/орбита/системный корень); <see langword="null"/> — корень системы.</param>
    /// <param name="stationLocalTransform">Локальный трансформ станции относительно родителя; <see langword="null"/> — единичный.</param>
    /// <returns>Сколько якорей было добавлено (уже существующие обновляют локальный трансформ).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="graph"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Родитель не найден в графе.</exception>
    public int RegisterAnchors(
        WorldAnchorGraph graph,
        WorldAnchorId? parentAnchorId = null,
        WorldTransform? stationLocalTransform = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        int added = 0;
        WorldAnchorId parent = parentAnchorId ?? graph.SystemRootId;
        if (graph.Contains(StationAnchorId))
        {
            if (stationLocalTransform is { } existingLocal)
            {
                graph.SetLocalTransform(StationAnchorId, existingLocal);
            }
        }
        else
        {
            graph.AddAnchor(StationAnchorId, AnchorKind.Station, parent, (stationLocalTransform ?? WorldTransform.Identity).Validated());
            added++;
        }

        for (int i = 0; i < Anchors.Count; i++)
        {
            MegaStationSeamlessAnchor anchor = Anchors[i];
            if (anchor.Role == MegaStationSeamlessRole.Station)
            {
                continue;
            }

            if (graph.Contains(anchor.AnchorId))
            {
                graph.SetLocalTransform(anchor.AnchorId, anchor.LocalTransform);
            }
            else
            {
                graph.AddAnchor(anchor.AnchorId, AnchorKind.InteriorRoom, StationAnchorId, anchor.LocalTransform);
                added++;
            }
        }

        return added;
    }

    /// <summary>Регистрирует цели стриминга станции (внешний корпус и/или чанки) в планировщике.</summary>
    /// <param name="planner">Планировщик бесшовного стриминга (якоря должны быть уже зарегистрированы).</param>
    /// <param name="includeExterior">Добавлять ли цель внешнего корпуса станции.</param>
    /// <returns>Сколько целей зарегистрировано.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planner"/> равен <see langword="null"/>.</exception>
    public int RegisterStreamTargets(SeamlessStreamingPlanner planner, bool includeExterior = true)
    {
        ArgumentNullException.ThrowIfNull(planner);
        int registered = 0;
        if (includeExterior)
        {
            planner.RegisterTarget(CreateExteriorTarget());
            registered++;
        }

        for (int i = 0; i < _chunkTargets.Count; i++)
        {
            planner.RegisterTarget(_chunkTargets[i]);
            registered++;
        }

        return registered;
    }

    private string StableKey(string suffix)
        => string.Create(CultureInfo.InvariantCulture, $"megastation:{_plan.StationSeed:x16}:{suffix}");

    private WorldAnchorId MakeAnchorId(string suffix)
        => WorldAnchorId.FromStableKey(StableKey(suffix));

    private Vector3D RoomCenterMeters(StationRoom room)
        => new(
            (room.CenterX * _cellSizeMeters) - _halfFootprintX,
            room.DeckIndex * _deckHeightMeters,
            (room.CenterY * _cellSizeMeters) - _halfFootprintZ);

    private double RoomRadiusMeters(StationRoom room)
    {
        double halfWidth = room.Width * _cellSizeMeters * 0.5;
        double halfDepth = room.Depth * _cellSizeMeters * 0.5;
        double halfHeight = _deckHeightMeters * 0.5;
        return Math.Sqrt((halfWidth * halfWidth) + (halfDepth * halfDepth) + (halfHeight * halfHeight));
    }

    private static double NormalizeScale(double value, double fallback)
        => double.IsFinite(value) && value > 0.0 ? value : fallback;

    private void ComputeChunkGeometry(MegaStationStreamChunk chunk, out WorldTransform local, out double radiusMeters)
    {
        if (chunk.RoomIds.Count == 0)
        {
            local = WorldTransform.Identity;
            radiusMeters = MinChunkRadiusMeters;
            return;
        }

        double sumX = 0.0;
        double sumZ = 0.0;
        double deckY = chunk.DeckIndex * _deckHeightMeters;
        for (int i = 0; i < chunk.RoomIds.Count; i++)
        {
            StationRoom room = _plan.Rooms[chunk.RoomIds[i]];
            Vector3D center = RoomCenterMeters(room);
            sumX += center.X;
            sumZ += center.Z;
        }

        double centroidX = sumX / chunk.RoomIds.Count;
        double centroidZ = sumZ / chunk.RoomIds.Count;
        double maxDistance = 0.0;
        for (int i = 0; i < chunk.RoomIds.Count; i++)
        {
            StationRoom room = _plan.Rooms[chunk.RoomIds[i]];
            double minX = (room.X * _cellSizeMeters) - _halfFootprintX;
            double maxX = ((room.X + room.Width) * _cellSizeMeters) - _halfFootprintX;
            double minZ = (room.Y * _cellSizeMeters) - _halfFootprintZ;
            double maxZ = ((room.Y + room.Depth) * _cellSizeMeters) - _halfFootprintZ;
            double farX = Math.Max(Math.Abs(maxX - centroidX), Math.Abs(minX - centroidX));
            double farZ = Math.Max(Math.Abs(maxZ - centroidZ), Math.Abs(minZ - centroidZ));
            double distance = Math.Sqrt((farX * farX) + (farZ * farZ) + (_deckHeightMeters * 0.5 * _deckHeightMeters * 0.5));
            maxDistance = Math.Max(maxDistance, distance);
        }

        local = WorldTransform.FromMeters(new Vector3D(centroidX, deckY, centroidZ));
        radiusMeters = Math.Max(MinChunkRadiusMeters, maxDistance);
    }
}
