using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Seamless;

/// <summary>Кеплерово движение якоря (орбита вокруг родителя или абсолютная орбита в системе).</summary>
/// <param name="Orbit">Элементы орбиты и фаза.</param>
/// <param name="RelativeToParent">
/// <see langword="true"/> — позиция/скорость орбиты прибавляются к родителю (луна вокруг планеты,
/// станция вокруг планеты); <see langword="false"/> — орбита задаёт абсолютную системную позицию.
/// </param>
public sealed record AnchorKeplerMotion(OrbitData Orbit, bool RelativeToParent);

/// <summary>Публичное описание узла графа якорей.</summary>
/// <param name="Id">Идентификатор якоря.</param>
/// <param name="Kind">Тип якоря.</param>
/// <param name="ParentId">Родительский якорь или <see langword="null"/> у корня.</param>
/// <param name="LocalTransform">Локальный трансформ относительно родителя.</param>
/// <param name="ChildCount">Число непосредственных дочерних якорей.</param>
/// <param name="HasKeplerMotion">Назначено ли кеплерово движение.</param>
/// <param name="HasExternalState">Задано ли постоянное внешнее состояние.</param>
public readonly record struct WorldAnchorInfo(
    WorldAnchorId Id,
    AnchorKind Kind,
    WorldAnchorId? ParentId,
    WorldTransform LocalTransform,
    int ChildCount,
    bool HasKeplerMotion,
    bool HasExternalState);

/// <summary>
/// Иерархический граф якорей бесшовного мира: parent/child, локальные трансформы, dock/undock,
/// вход/выход из интерьера, прогулка по поверхности и разрешение в системные координаты.
/// </summary>
/// <remarks>
/// <para>
/// Граф полностью детерминирован: порядок обхода и списки якорей сортируются по
/// <see cref="WorldAnchorId"/>, никаких <see cref="DateTime"/>, <see cref="Random"/> и
/// <see cref="Guid"/> не используется. Все координаты — <see cref="double"/> в а.е.
/// </para>
/// <para>
/// Разрешение позиции идёт по цепочке предков от корня к якорю. Для узла возможны три источника
/// движения (в порядке приоритета): переданное снаружи состояние из <c>externalStates</c>,
/// постоянное состояние <see cref="SetExternalState"/>, кеплерово движение <see cref="SetKeplerMotion"/>.
/// Внешнее состояние задаёт абсолютный системный трансформ и скорость узла; дочерние якоря
/// наследуют его. Кеплерово движение с <see cref="AnchorKeplerMotion.RelativeToParent"/> добавляет
/// орбитальное смещение и скорость к разрешённому состоянию родителя.
/// </para>
/// </remarks>
public sealed class WorldAnchorGraph
{
    private const int MaxHierarchyDepth = 256;

    private sealed class AnchorNode
    {
        public AnchorNode(WorldAnchorId id, AnchorKind kind)
        {
            Id = id;
            Kind = kind;
        }

        public WorldAnchorId Id { get; }

        public AnchorKind Kind { get; set; }

        public WorldAnchorId? Parent { get; set; }

        public WorldTransform Local { get; set; } = WorldTransform.Identity;

        public SortedSet<WorldAnchorId> Children { get; } = new();

        public AnchorKeplerMotion? KeplerMotion { get; set; }

        public AnchorSystemState? ExternalState { get; set; }
    }

    private readonly Dictionary<WorldAnchorId, AnchorNode> _nodes = new();

    /// <summary>Создаёт граф с корневым системным якорем.</summary>
    /// <param name="systemRootId">Идентификатор корня; по умолчанию <see cref="WorldAnchorId.SystemRoot"/>.</param>
    public WorldAnchorGraph(WorldAnchorId? systemRootId = null)
    {
        WorldAnchorId rootId = systemRootId ?? WorldAnchorId.SystemRoot;
        if (rootId.IsNone)
        {
            throw new ArgumentException("Корневой якорь не может быть пустым.", nameof(systemRootId));
        }

        SystemRootId = rootId;
        _nodes.Add(rootId, new AnchorNode(rootId, AnchorKind.System));
    }

    /// <summary>Идентификатор корневого системного якоря.</summary>
    public WorldAnchorId SystemRootId { get; }

    /// <summary>Общее число якорей, включая корень.</summary>
    public int AnchorCount => _nodes.Count;

    /// <summary>Все идентификаторы якорей в детерминированном порядке возрастания.</summary>
    public IReadOnlyList<WorldAnchorId> AnchorIds
    {
        get
        {
            var ids = new List<WorldAnchorId>(_nodes.Keys);
            ids.Sort();
            return ids;
        }
    }

    /// <summary>Есть ли якорь с указанным идентификатором.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    public bool Contains(WorldAnchorId id) => _nodes.ContainsKey(id);

    /// <summary>Возвращает публичное описание якоря.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    /// <exception cref="KeyNotFoundException">Если якорь не найден.</exception>
    public WorldAnchorInfo GetAnchor(WorldAnchorId id) => ToInfo(RequireNode(id));

    /// <summary>Пытается получить публичное описание якоря.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    /// <param name="info">Описание якоря при успехе.</param>
    public bool TryGetAnchor(WorldAnchorId id, out WorldAnchorInfo info)
    {
        if (_nodes.TryGetValue(id, out AnchorNode? node))
        {
            info = ToInfo(node);
            return true;
        }

        info = default;
        return false;
    }

    /// <summary>Идентификатор родителя якоря или <see langword="null"/> для корня.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    /// <exception cref="KeyNotFoundException">Если якорь не найден.</exception>
    public WorldAnchorId? ParentOf(WorldAnchorId id) => RequireNode(id).Parent;

    /// <summary>Непосредственные дочерние якоря в порядке возрастания идентификаторов.</summary>
    /// <param name="id">Идентификатор родителя.</param>
    /// <exception cref="KeyNotFoundException">Если якорь не найден.</exception>
    public IReadOnlyList<WorldAnchorId> ChildrenOf(WorldAnchorId id)
    {
        AnchorNode node = RequireNode(id);
        return new List<WorldAnchorId>(node.Children);
    }

    /// <summary>Является ли <paramref name="ancestorId"/> предком <paramref name="descendantId"/> (включая равенство).</summary>
    /// <param name="ancestorId">Предполагаемый предок.</param>
    /// <param name="descendantId">Предполагаемый потомок.</param>
    /// <exception cref="KeyNotFoundException">Если один из якорей не найден.</exception>
    public bool IsAncestorOf(WorldAnchorId ancestorId, WorldAnchorId descendantId)
    {
        RequireNode(ancestorId);
        AnchorNode? current = RequireNode(descendantId);
        while (current is not null)
        {
            if (current.Id == ancestorId)
            {
                return true;
            }

            current = current.Parent is WorldAnchorId parentId ? RequireNode(parentId) : null;
        }

        return false;
    }

    /// <summary>Добавляет новый якорь в иерархию.</summary>
    /// <param name="id">Новый уникальный идентификатор (не <see cref="WorldAnchorId.None"/>).</param>
    /// <param name="kind">Тип якоря (не <see cref="AnchorKind.System"/>).</param>
    /// <param name="parentId">Родитель; <see langword="null"/> означает корневой системный якорь.</param>
    /// <param name="localTransform">Локальный трансформ относительно родителя.</param>
    /// <exception cref="ArgumentException">Некорректный идентификатор, дубликат или неконечный трансформ.</exception>
    /// <exception cref="KeyNotFoundException">Родитель не найден.</exception>
    /// <exception cref="InvalidOperationException">Недопустимый тип родителя или попытка добавить System.</exception>
    public void AddAnchor(
        WorldAnchorId id,
        AnchorKind kind,
        WorldAnchorId? parentId,
        WorldTransform localTransform)
    {
        if (id.IsNone)
        {
            throw new ArgumentException("Идентификатор якоря не может быть пустым.", nameof(id));
        }

        if (_nodes.ContainsKey(id))
        {
            throw new ArgumentException($"Якорь {id} уже существует.", nameof(id));
        }

        if (kind == AnchorKind.System)
        {
            throw new InvalidOperationException("Системный якорь может быть только корнем графа.");
        }

        if (!Enum.IsDefined(typeof(AnchorKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип якоря.");
        }

        WorldAnchorId actualParent = parentId ?? SystemRootId;
        AnchorNode parent = RequireNode(actualParent);
        if (!IsParentKindAllowed(kind, parent.Kind))
        {
            throw new InvalidOperationException(
                $"Якорь типа {kind} нельзя прикрепить к родителю типа {parent.Kind} ({actualParent}).");
        }

        WorldTransform local = localTransform.Validated();
        var node = new AnchorNode(id, kind)
        {
            Parent = actualParent,
            Local = local,
        };
        _nodes.Add(id, node);
        parent.Children.Add(id);
    }

    /// <summary>Удаляет якорь (и при необходимости всё поддерево).</summary>
    /// <param name="id">Идентификатор удаляемого якоря.</param>
    /// <param name="cascade">Удалять ли дочерние якоря рекурсивно (иначе при наличии детей бросается исключение).</param>
    /// <returns>Количество удалённых якорей.</returns>
    /// <exception cref="KeyNotFoundException">Якорь не найден.</exception>
    /// <exception cref="InvalidOperationException">Попытка удалить корень или якорь с детьми без <paramref name="cascade"/>.</exception>
    public int RemoveAnchor(WorldAnchorId id, bool cascade = false)
    {
        AnchorNode node = RequireNode(id);
        if (id == SystemRootId || node.Parent is null)
        {
            throw new InvalidOperationException("Нельзя удалить корневой системный якорь.");
        }

        if (node.Children.Count > 0 && !cascade)
        {
            throw new InvalidOperationException($"У якоря {id} есть дочерние якоря; используйте cascade = true.");
        }

        var toRemove = new List<WorldAnchorId>();
        CollectSubtree(id, toRemove);
        foreach (WorldAnchorId removeId in toRemove)
        {
            AnchorNode removed = _nodes[removeId];
            if (removed.Parent is WorldAnchorId parentId && _nodes.TryGetValue(parentId, out AnchorNode? parent))
            {
                parent.Children.Remove(removeId);
            }

            _nodes.Remove(removeId);
        }

        return toRemove.Count;
    }

    /// <summary>Перепривязывает якорь к новому родителю с явным локальным трансформом.</summary>
    /// <param name="id">Перепривязываемый якорь (не корень).</param>
    /// <param name="newParentId">Новый родитель.</param>
    /// <param name="newLocalTransform">Новый локальный трансформ относительно родителя.</param>
    /// <exception cref="KeyNotFoundException">Якорь или новый родитель не найдены.</exception>
    /// <exception cref="InvalidOperationException">Цикл, недопустимый тип родителя или попытка перепривязать корень.</exception>
    public void Reparent(WorldAnchorId id, WorldAnchorId newParentId, WorldTransform newLocalTransform)
    {
        AnchorNode node = RequireNode(id);
        ValidateReparent(node, newParentId, node.Kind);
        ApplyReparent(node, newParentId, newLocalTransform.Validated());
    }

    /// <summary>
    /// Перепривязывает якорь, сохраняя его системный трансформ в момент <paramref name="timeSeconds"/>.
    /// </summary>
    /// <param name="id">Перепривязываемый якорь.</param>
    /// <param name="newParentId">Новый родитель.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="externalStates">Внешние состояния якорей (позиции/скорости) на этот момент или <see langword="null"/>.</param>
    /// <returns>Новый локальный трансформ якоря относительно родителя.</returns>
    public WorldTransform ReparentPreservingSystemPosition(
        WorldAnchorId id,
        WorldAnchorId newParentId,
        double timeSeconds,
        IReadOnlyDictionary<WorldAnchorId, AnchorSystemState>? externalStates = null)
    {
        AnchorNode node = RequireNode(id);
        ValidateReparent(node, newParentId, node.Kind);
        WorldTransform systemTransform = ResolveSystemTransform(id, timeSeconds, externalStates);
        WorldTransform parentTransform = ResolveSystemTransform(newParentId, timeSeconds, externalStates);
        WorldTransform local = parentTransform.Inverse() * systemTransform;
        ApplyReparent(node, newParentId, local.Validated());
        return local;
    }

    /// <summary>Меняет локальный трансформ якоря относительно текущего родителя.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    /// <param name="localTransform">Новый локальный трансформ.</param>
    public void SetLocalTransform(WorldAnchorId id, WorldTransform localTransform)
        => RequireNode(id).Local = localTransform.Validated();

    /// <summary>
    /// Пристыковывает корабль к станции с явным локальным трансформом дока (якорь становится
    /// <see cref="AnchorKind.DockedShip"/> под станцией).
    /// </summary>
    /// <param name="shipId">Корабль в типе <see cref="AnchorKind.Ship"/>.</param>
    /// <param name="stationId">Станция в типе <see cref="AnchorKind.Station"/>.</param>
    /// <param name="dockLocalTransform">Локальный трансформ корабля относительно станции.</param>
    /// <returns>Локальный трансформ дока.</returns>
    public WorldTransform DockShip(WorldAnchorId shipId, WorldAnchorId stationId, WorldTransform dockLocalTransform)
    {
        AnchorNode ship = RequireNode(shipId);
        AnchorNode station = RequireNode(stationId);
        if (ship.Kind != AnchorKind.Ship)
        {
            throw new InvalidOperationException($"Пристыковать можно только якорь типа Ship (сейчас {ship.Kind}).");
        }

        if (station.Kind != AnchorKind.Station)
        {
            throw new InvalidOperationException($"Причал должен быть станцией (сейчас {station.Kind}).");
        }

        ValidateReparent(ship, stationId, AnchorKind.DockedShip);
        WorldTransform local = dockLocalTransform.Validated();
        ApplyReparent(ship, stationId, local);
        ship.Kind = AnchorKind.DockedShip;
        return local;
    }

    /// <summary>
    /// Пристыковывает корабль к станции, сохраняя его системный трансформ (локальный док
    /// вычисляется из текущих позиций/ориентаций).
    /// </summary>
    /// <param name="shipId">Корабль в типе <see cref="AnchorKind.Ship"/>.</param>
    /// <param name="stationId">Станция в типе <see cref="AnchorKind.Station"/>.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="externalStates">Внешние состояния якорей или <see langword="null"/>.</param>
    /// <returns>Вычисленный локальный трансформ дока.</returns>
    public WorldTransform DockShipPreservingPosition(
        WorldAnchorId shipId,
        WorldAnchorId stationId,
        double timeSeconds,
        IReadOnlyDictionary<WorldAnchorId, AnchorSystemState>? externalStates = null)
    {
        AnchorNode ship = RequireNode(shipId);
        AnchorNode station = RequireNode(stationId);
        if (ship.Kind != AnchorKind.Ship)
        {
            throw new InvalidOperationException($"Пристыковать можно только якорь типа Ship (сейчас {ship.Kind}).");
        }

        if (station.Kind != AnchorKind.Station)
        {
            throw new InvalidOperationException($"Причал должен быть станцией (сейчас {station.Kind}).");
        }

        ValidateReparent(ship, stationId, AnchorKind.DockedShip);
        WorldTransform shipSystem = ResolveSystemTransform(shipId, timeSeconds, externalStates);
        WorldTransform stationSystem = ResolveSystemTransform(stationId, timeSeconds, externalStates);
        WorldTransform local = (stationSystem.Inverse() * shipSystem).Validated();
        ApplyReparent(ship, stationId, local);
        ship.Kind = AnchorKind.DockedShip;
        return local;
    }

    /// <summary>
    /// Отстыковывает корабль от станции: якорь снова становится <see cref="AnchorKind.Ship"/>
    /// в корневой системе с заданным системным локальным трансформом.
    /// </summary>
    /// <param name="shipId">Пристыкованный корабль <see cref="AnchorKind.DockedShip"/>.</param>
    /// <param name="localTransformInSystem">Трансформ относительно корневого системного якоря.</param>
    public void UndockShip(WorldAnchorId shipId, WorldTransform localTransformInSystem)
    {
        AnchorNode ship = RequireNode(shipId);
        if (ship.Kind != AnchorKind.DockedShip)
        {
            throw new InvalidOperationException($"Отстыковать можно только DockedShip (сейчас {ship.Kind}).");
        }

        ValidateReparent(ship, SystemRootId, AnchorKind.Ship);
        ApplyReparent(ship, SystemRootId, localTransformInSystem.Validated());
        ship.Kind = AnchorKind.Ship;
    }

    /// <summary>
    /// Отстыковывает корабль, сохраняя его системный трансформ относительно корня.
    /// </summary>
    /// <param name="shipId">Пристыкованный корабль.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="externalStates">Внешние состояния якорей или <see langword="null"/>.</param>
    /// <returns>Новый локальный трансформ относительно корневого системного якоря.</returns>
    public WorldTransform UndockShipPreservingPosition(
        WorldAnchorId shipId,
        double timeSeconds,
        IReadOnlyDictionary<WorldAnchorId, AnchorSystemState>? externalStates = null)
    {
        AnchorNode ship = RequireNode(shipId);
        if (ship.Kind != AnchorKind.DockedShip)
        {
            throw new InvalidOperationException($"Отстыковать можно только DockedShip (сейчас {ship.Kind}).");
        }

        ValidateReparent(ship, SystemRootId, AnchorKind.Ship);
        WorldTransform shipSystem = ResolveSystemTransform(shipId, timeSeconds, externalStates);
        WorldTransform rootSystem = ResolveSystemTransform(SystemRootId, timeSeconds, externalStates);
        WorldTransform local = rootSystem.Inverse() * shipSystem;
        ApplyReparent(ship, SystemRootId, local.Validated());
        ship.Kind = AnchorKind.Ship;
        return local;
    }

    /// <summary>
    /// Входит в интерьер корабля/станции: создаёт или перепривязывает якорь помещения
    /// (<see cref="AnchorKind.InteriorRoom"/>) под кораблём, пристыкованным кораблём или станцией.
    /// </summary>
    /// <param name="roomId">Идентификатор помещения.</param>
    /// <param name="shipId">Корабль, пристыкованный корабль или станция.</param>
    /// <param name="roomLocalTransform">Локальный трансформ помещения (метры/км переводятся в а.е. заранее).</param>
    public void EnterInterior(WorldAnchorId roomId, WorldAnchorId shipId, WorldTransform roomLocalTransform)
    {
        AnchorNode host = RequireNode(shipId);
        if (host.Kind != AnchorKind.Ship && host.Kind != AnchorKind.DockedShip && host.Kind != AnchorKind.Station)
        {
            throw new InvalidOperationException(
                $"Интерьер можно привязать только к Ship/DockedShip/Station (сейчас {host.Kind}).");
        }

        WorldTransform local = roomLocalTransform.Validated();
        if (_nodes.TryGetValue(roomId, out AnchorNode? room))
        {
            if (room.Kind != AnchorKind.InteriorRoom)
            {
                throw new InvalidOperationException($"Якорь {roomId} уже существует с типом {room.Kind}.");
            }

            ValidateReparent(room, shipId, AnchorKind.InteriorRoom);
            ApplyReparent(room, shipId, local);
            return;
        }

        AddAnchor(roomId, AnchorKind.InteriorRoom, shipId, local);
    }

    /// <summary>Выходит из пустого помещения интерьера и удаляет его якорь.</summary>
    /// <param name="roomId">Идентификатор помещения.</param>
    /// <exception cref="InvalidOperationException">В помещении ещё есть дочерние якоря (игрок/предметы).</exception>
    public void ExitInterior(WorldAnchorId roomId)
    {
        AnchorNode room = RequireNode(roomId);
        if (room.Kind != AnchorKind.InteriorRoom)
        {
            throw new InvalidOperationException($"Якорь {roomId} не является помещением интерьера.");
        }

        if (room.Children.Count > 0)
        {
            throw new InvalidOperationException($"Помещение {roomId} не пусто; сначала выведите дочерние якоря.");
        }

        RemoveAnchor(roomId);
    }

    /// <summary>
    /// Выходит из интерьера: перепривязывает игрока к новому родителю и при необходимости удаляет
    /// опустевший якорь помещения.
    /// </summary>
    /// <param name="roomId">Идентификатор помещения.</param>
    /// <param name="playerId">Игрок, находящийся в помещении.</param>
    /// <param name="newParentId">Новый родитель игрока (например, корабль или станция).</param>
    /// <param name="newLocalTransform">Новый локальный трансформ игрока.</param>
    /// <param name="removeRoomIfEmpty">Удалять ли помещение, если после выхода оно пусто.</param>
    public void ExitInterior(
        WorldAnchorId roomId,
        WorldAnchorId playerId,
        WorldAnchorId newParentId,
        WorldTransform newLocalTransform,
        bool removeRoomIfEmpty = true)
    {
        AnchorNode room = RequireNode(roomId);
        if (room.Kind != AnchorKind.InteriorRoom)
        {
            throw new InvalidOperationException($"Якорь {roomId} не является помещением интерьера.");
        }

        Reparent(playerId, newParentId, newLocalTransform);
        if (removeRoomIfEmpty && room.Children.Count == 0)
        {
            RemoveAnchor(roomId);
        }
    }

    /// <summary>Помещает игрока на поверхность планеты или луны (перепривязка игрока к телу).</summary>
    /// <param name="playerId">Игрок <see cref="AnchorKind.Player"/>.</param>
    /// <param name="bodyId">Планета или луна.</param>
    /// <param name="surfaceLocalTransform">Локальный трансформ на поверхности (обычно метры от центра/площадки).</param>
    public void WalkOnSurface(WorldAnchorId playerId, WorldAnchorId bodyId, WorldTransform surfaceLocalTransform)
    {
        AnchorNode player = RequireNode(playerId);
        AnchorNode body = RequireNode(bodyId);
        if (player.Kind != AnchorKind.Player)
        {
            throw new InvalidOperationException($"На поверхность можно поместить только Player (сейчас {player.Kind}).");
        }

        if (body.Kind != AnchorKind.Planet && body.Kind != AnchorKind.Moon)
        {
            throw new InvalidOperationException($"Поверхность должна быть Planet или Moon (сейчас {body.Kind}).");
        }

        ValidateReparent(player, bodyId, AnchorKind.Player);
        ApplyReparent(player, bodyId, surfaceLocalTransform.Validated());
    }

    /// <summary>Назначает якорю кеплерово движение по орбите.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    /// <param name="orbit">Элементы орбиты.</param>
    /// <param name="relativeToParent">Прибавлять ли орбиту к родителю (иначе орбита абсолютная).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="orbit"/> равен <see langword="null"/>.</exception>
    public void SetKeplerMotion(WorldAnchorId id, OrbitData orbit, bool relativeToParent = true)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        RequireNode(id).KeplerMotion = new AnchorKeplerMotion(orbit, relativeToParent);
    }

    /// <summary>Снимает с якоря кеплерово движение.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    public void ClearKeplerMotion(WorldAnchorId id) => RequireNode(id).KeplerMotion = null;

    /// <summary>Задаёт постоянное внешнее системное состояние якоря (позиция/скорость/ориентация).</summary>
    /// <param name="id">Идентификатор якоря.</param>
    /// <param name="state">Системное состояние.</param>
    public void SetExternalState(WorldAnchorId id, AnchorSystemState state)
        => RequireNode(id).ExternalState = state.Validated();

    /// <summary>Снимает постоянное внешнее состояние якоря.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    public void ClearExternalState(WorldAnchorId id) => RequireNode(id).ExternalState = null;

    /// <summary>Разрешает системный трансформ якоря на момент времени.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    /// <param name="timeSeconds">Модельное время, с (должно быть конечным).</param>
    /// <param name="externalStates">Внешние состояния якорей на этот момент (приоритетнее внутренних).</param>
    /// <returns>Трансформ в инерциальной системе координат системы.</returns>
    public WorldTransform ResolveSystemTransform(
        WorldAnchorId id,
        double timeSeconds,
        IReadOnlyDictionary<WorldAnchorId, AnchorSystemState>? externalStates = null)
        => ResolveSystemState(id, timeSeconds, externalStates).ToTransform();

    /// <summary>Разрешает системное состояние (позиция, скорость, ориентация) якоря на момент времени.</summary>
    /// <param name="id">Идентификатор якоря.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="externalStates">Внешние состояния якорей на этот момент или <see langword="null"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время неконечно.</exception>
    /// <exception cref="ArgumentException">Если внешнее состояние содержит неконечные компоненты.</exception>
    public AnchorSystemState ResolveSystemState(
        WorldAnchorId id,
        double timeSeconds,
        IReadOnlyDictionary<WorldAnchorId, AnchorSystemState>? externalStates = null)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        AnchorNode target = RequireNode(id);
        var chain = new List<AnchorNode>();
        AnchorNode? current = target;
        while (current is not null)
        {
            chain.Add(current);
            if (chain.Count > MaxHierarchyDepth)
            {
                throw new InvalidOperationException("Превышена максимальная глубина иерархии якорей.");
            }

            current = current.Parent is WorldAnchorId parentId ? RequireNode(parentId) : null;
        }

        chain.Reverse();

        AnchorSystemState state = AnchorSystemState.Zero;
        bool hasParentState = false;
        for (int i = 0; i < chain.Count; i++)
        {
            AnchorNode node = chain[i];
            AnchorSystemState? external = TryGetExternalState(node, externalStates);
            if (external is AnchorSystemState ext)
            {
                state = ext.Validated();
                hasParentState = true;
                continue;
            }

            if (node.KeplerMotion is { } kepler)
            {
                Vector3D orbitPosition = OrbitalMechanics.PositionAt(kepler.Orbit, timeSeconds);
                Vector3D orbitVelocity = OrbitalMechanics.VelocityAt(kepler.Orbit, timeSeconds);
                if (kepler.RelativeToParent && hasParentState)
                {
                    state = new AnchorSystemState(
                        state.PositionAu + orbitPosition,
                        state.VelocityAuPerSec + orbitVelocity,
                        (state.Orientation * node.Local.Orientation.Normalized()).Normalized());
                }
                else
                {
                    Quaternion parentOrientation = hasParentState ? state.Orientation : Quaternion.Identity;
                    state = new AnchorSystemState(
                        orbitPosition,
                        orbitVelocity,
                        (parentOrientation * node.Local.Orientation.Normalized()).Normalized());
                }

                hasParentState = true;
                continue;
            }

            WorldTransform local = node.Local.Validated();
            if (!hasParentState)
            {
                state = new AnchorSystemState(local.PositionAu, Vector3D.Zero, local.Orientation);
            }
            else
            {
                Quaternion parentOrientation = state.Orientation.Normalized();
                Vector3D rotatedOffset = parentOrientation.Rotate(local.PositionAu);
                state = new AnchorSystemState(
                    state.PositionAu + rotatedOffset,
                    state.VelocityAuPerSec,
                    (parentOrientation * local.Orientation).Normalized());
            }

            hasParentState = true;
        }

        return state;
    }

    /// <summary>
    /// Разрешает локальный трансформ якоря относительно другого якоря (предка или любого другого)
    /// на момент времени: <c>inverse(ancestor) * target</c>.
    /// </summary>
    /// <param name="id">Целевой якорь.</param>
    /// <param name="relativeToId">Якорь, относительно которого нужен трансформ.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="externalStates">Внешние состояния якорей или <see langword="null"/>.</param>
    public WorldTransform ResolveLocalTransform(
        WorldAnchorId id,
        WorldAnchorId relativeToId,
        double timeSeconds,
        IReadOnlyDictionary<WorldAnchorId, AnchorSystemState>? externalStates = null)
    {
        WorldTransform target = ResolveSystemTransform(id, timeSeconds, externalStates);
        if (id == relativeToId)
        {
            return WorldTransform.Identity;
        }

        WorldTransform reference = ResolveSystemTransform(relativeToId, timeSeconds, externalStates);
        return (reference.Inverse() * target).Validated();
    }

    private static bool IsParentKindAllowed(AnchorKind child, AnchorKind parent)
    {
        if (parent == AnchorKind.System)
        {
            return child is AnchorKind.Star
                or AnchorKind.Planet
                or AnchorKind.Station
                or AnchorKind.Ship
                or AnchorKind.Curiosity
                or AnchorKind.Exotic;
        }

        return child switch
        {
            AnchorKind.Star => false,
            AnchorKind.Planet => parent == AnchorKind.Star,
            AnchorKind.Moon => parent == AnchorKind.Planet,
            AnchorKind.Station => parent is AnchorKind.Planet or AnchorKind.Moon or AnchorKind.Star or AnchorKind.Exotic,
            AnchorKind.Ship => parent is AnchorKind.Station or AnchorKind.Planet or AnchorKind.Moon
                or AnchorKind.Star or AnchorKind.Exotic or AnchorKind.Curiosity,
            AnchorKind.DockedShip => parent == AnchorKind.Station,
            AnchorKind.InteriorRoom => parent is AnchorKind.Ship or AnchorKind.DockedShip or AnchorKind.Station,
            AnchorKind.Player => parent is AnchorKind.Ship or AnchorKind.DockedShip or AnchorKind.InteriorRoom
                or AnchorKind.Station or AnchorKind.Planet or AnchorKind.Moon or AnchorKind.Exotic or AnchorKind.Curiosity,
            AnchorKind.Curiosity => parent is AnchorKind.System or AnchorKind.Star or AnchorKind.Planet
                or AnchorKind.Moon or AnchorKind.Station or AnchorKind.Exotic or AnchorKind.Curiosity,
            AnchorKind.Exotic => parent is AnchorKind.System or AnchorKind.Star or AnchorKind.Planet
                or AnchorKind.Moon or AnchorKind.Station or AnchorKind.Ship or AnchorKind.Curiosity or AnchorKind.Exotic,
            _ => false,
        };
    }

    private AnchorNode RequireNode(WorldAnchorId id)
    {
        if (!_nodes.TryGetValue(id, out AnchorNode? node))
        {
            throw new KeyNotFoundException($"Якорь {id} не найден.");
        }

        return node;
    }

    private AnchorSystemState? TryGetExternalState(
        AnchorNode node,
        IReadOnlyDictionary<WorldAnchorId, AnchorSystemState>? externalStates)
    {
        if (externalStates is not null && externalStates.TryGetValue(node.Id, out AnchorSystemState provided))
        {
            return provided;
        }

        return node.ExternalState;
    }

    private static WorldAnchorInfo ToInfo(AnchorNode node)
        => new(
            node.Id,
            node.Kind,
            node.Parent,
            node.Local,
            node.Children.Count,
            node.KeplerMotion is not null,
            node.ExternalState is not null);

    private void CollectSubtree(WorldAnchorId id, List<WorldAnchorId> result)
    {
        result.Add(id);
        AnchorNode node = _nodes[id];
        foreach (WorldAnchorId child in node.Children)
        {
            CollectSubtree(child, result);
        }
    }

    private void ValidateReparent(AnchorNode node, WorldAnchorId newParentId, AnchorKind prospectiveKind)
    {
        if (node.Id == SystemRootId || node.Parent is null)
        {
            throw new InvalidOperationException("Нельзя перепривязать корневой системный якорь.");
        }

        if (newParentId.IsNone)
        {
            throw new ArgumentException("Новый родитель не может быть пустым.", nameof(newParentId));
        }

        if (newParentId == node.Id)
        {
            throw new InvalidOperationException($"Якорь {node.Id} нельзя привязать к самому себе.");
        }

        AnchorNode newParent = RequireNode(newParentId);
        AnchorNode? cursor = newParent;
        while (cursor is not null)
        {
            if (cursor.Id == node.Id)
            {
                throw new InvalidOperationException(
                    $"Перепривязка {node.Id} к {newParentId} создаёт цикл в иерархии якорей.");
            }

            cursor = cursor.Parent is WorldAnchorId parentId ? _nodes[parentId] : null;
        }

        if (!IsParentKindAllowed(prospectiveKind, newParent.Kind))
        {
            throw new InvalidOperationException(
                $"Якорь типа {prospectiveKind} нельзя прикрепить к родителю типа {newParent.Kind} ({newParentId}).");
        }
    }

    private void ApplyReparent(AnchorNode node, WorldAnchorId newParentId, WorldTransform local)
    {
        if (node.Parent is WorldAnchorId oldParentId && _nodes.TryGetValue(oldParentId, out AnchorNode? oldParent))
        {
            oldParent.Children.Remove(node.Id);
        }

        AnchorNode newParent = _nodes[newParentId];
        node.Parent = newParentId;
        node.Local = local;
        newParent.Children.Add(node.Id);
    }
}
