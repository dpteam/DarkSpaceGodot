using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.StationGen;

namespace DarkSpace.Core.Station.Nav;

/// <summary>Вид шага станционного маршрута.</summary>
public enum StationNavStepKind
{
    /// <summary>Пеший переход по коридору/двери/пандусу.</summary>
    Walk = 0,

    /// <summary>Вертикальный переход: лифт, подъёмник или лестница.</summary>
    Lift = 1,

    /// <summary>Прибытие в целевую комнату.</summary>
    Arrive = 2,
}

/// <summary>Тип результата поиска по станции.</summary>
public enum StationNavHitKind
{
    /// <summary>Совпадение по названию/коду комнаты.</summary>
    Room = 0,

    /// <summary>Совпадение по службе комнаты.</summary>
    Service = 1,

    /// <summary>Совпадение по NPC в комнате.</summary>
    Npc = 2,

    /// <summary>Сам лифт/лестница (вертикальная связь).</summary>
    Lift = 3,
}

/// <summary>
/// Вертикальная связь станции (лифт, грузовой подъёмник, лестница или служебный лифт) между
/// двумя реальными комнатами соседних палуб. Одна связь — один вызов кабины.
/// </summary>
/// <param name="Index">Порядковый номер связи в плане станции.</param>
/// <param name="LiftId">Стабильный идентификатор вызова (<c>lift:12</c>).</param>
/// <param name="Label">Подпись связи из плана (например, «Лифт A-03–B-05»).</param>
/// <param name="Kind">Тип вертикальной связи.</param>
/// <param name="RoomAId">Комната на первой палубе.</param>
/// <param name="RoomBId">Комната на второй палубе.</param>
/// <param name="DeckA">Индекс первой палубы.</param>
/// <param name="DeckB">Индекс второй палубы.</param>
/// <param name="IsSecret">Истина для тайной/служебной связи.</param>
public sealed record StationLiftSpec(
    int Index,
    string LiftId,
    string Label,
    StationConnectionKind Kind,
    int RoomAId,
    int RoomBId,
    int DeckA,
    int DeckB,
    bool IsSecret)
{
    /// <summary>Младшая палуба, которую обслуживает связь.</summary>
    public int MinDeck => Math.Min(DeckA, DeckB);

    /// <summary>Старшая палуба, которую обслуживает связь.</summary>
    public int MaxDeck => Math.Max(DeckA, DeckB);

    /// <summary>Обслуживает ли связь указанную палубу.</summary>
    /// <param name="deckIndex">Индекс палубы.</param>
    public bool ServesDeck(int deckIndex) => deckIndex == DeckA || deckIndex == DeckB;

    /// <summary>Вторая комната связи относительно указанной (или -1, если комната не принадлежит связи).</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    public int OtherRoom(int roomId) => roomId == RoomAId ? RoomBId : roomId == RoomBId ? RoomAId : -1;

    /// <summary>Палуба на другом конце связи (или -1).</summary>
    /// <param name="deckIndex">Текущая палуба.</param>
    public int OtherDeck(int deckIndex) => deckIndex == DeckA ? DeckB : deckIndex == DeckB ? DeckA : -1;
}

/// <summary>Один шаг станционного маршрута: пеший переход или вызов/поездка на лифте.</summary>
/// <param name="Kind">Вид шага.</param>
/// <param name="RoomId">Комната, в которой оканчивается шаг.</param>
/// <param name="DeckIndex">Палуба комнаты шага.</param>
/// <param name="LiftIndex">Индекс связи для вертикального шага (иначе -1).</param>
/// <param name="Title">Короткий заголовок шага для HUD.</param>
/// <param name="Detail">Подробность для карты/HUD (код комнаты, палуба, направление).</param>
public sealed record StationNavStep(
    StationNavStepKind Kind,
    int RoomId,
    int DeckIndex,
    int LiftIndex,
    string Title,
    string Detail);

/// <summary>
/// Маршрут по станции между двумя комнатами: комнаты по порядку, шаги, смена палуб и
/// оценка длины. Строится только по графу реальных связей плана — никаких телепортов.
/// </summary>
public sealed class StationRoutePlan
{
    /// <summary>Начальная комната (или -1 для пустого маршрута).</summary>
    public int FromRoomId { get; init; } = -1;

    /// <summary>Целевая комната (или -1 для пустого маршрута).</summary>
    public int ToRoomId { get; init; } = -1;

    /// <summary>Истина, если маршрут найден.</summary>
    public bool Found { get; init; }

    /// <summary>Идентификаторы комнат от начальной до целевой включительно.</summary>
    public IReadOnlyList<int> RoomIds { get; init; } = Array.Empty<int>();

    /// <summary>Шаги маршрута в порядке прохода.</summary>
    public IReadOnlyList<StationNavStep> Steps { get; init; } = Array.Empty<StationNavStep>();

    /// <summary>Идентификаторы связей-лифтов, которые нужно вызвать по пути.</summary>
    public IReadOnlyList<int> LiftIndexes { get; init; } = Array.Empty<int>();

    /// <summary>Число смен палуб (0 — маршрут в пределах одной палубы).</summary>
    public int DeckChanges { get; init; }

    /// <summary>Есть ли в маршруте вертикальный переход.</summary>
    public bool UsesLift => DeckChanges > 0;

    /// <summary>Оценка длины маршрута в метрах (по центрам комнат и высоте палуб).</summary>
    public float Meters { get; init; }

    /// <summary>Готовая строка для HUD: «3 перехода · 2 палубы · 48 м».</summary>
    public string Summary
    {
        get
        {
            if (!Found)
            {
                return "маршрут не найден";
            }

            string lifts = DeckChanges > 0 ? $"{DeckChanges} см. палуб" : "1 палуба";
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{Math.Max(0, RoomIds.Count - 1)} переходов · {lifts} · {Meters:0} м");
        }
    }
}

/// <summary>Результат поиска комнаты/службы/NPC/лифта по станции.</summary>
/// <param name="RoomId">Комната результата (или -1 для связи без комнаты).</param>
/// <param name="Code">Код комнаты (например, <c>B-04</c>).</param>
/// <param name="Title">Название результата для списка.</param>
/// <param name="Subtitle">Строка палубы/службы.</param>
/// <param name="Kind">Тип совпадения.</param>
/// <param name="LiftIndex">Индекс связи для результата-лифта (иначе -1).</param>
/// <param name="DeckIndex">Палуба результата.</param>
/// <param name="Score">Оценка релевантности (меньше — лучше), только для детерминированной сортировки.</param>
public sealed record StationSearchHit(
    int RoomId,
    string Code,
    string Title,
    string Subtitle,
    StationNavHitKind Kind,
    int LiftIndex,
    int DeckIndex,
    int Score);

/// <summary>
/// Навигатор по станции: маршруты по реальному графу комнат и связей, поиск службы/NPC/комнаты,
/// вызов лифта, подсказка следующего шага и проверка отсутствия тупиков.
/// </summary>
/// <remarks>
/// <para>
/// Ядро без движка и без времени: результат зависит только от <see cref="MegaStationPlan"/> и
/// состояния исследования. Порядок комнат/связей — порядок плана, поэтому два вызова дают
/// одинаковый маршрут и одинаковый список поиска (никаких словарей по хешу в результате).
/// </para>
/// <para>
/// Навигатор не двигает игрока: он отдаёт данные карте станции (маршрут, шаги, лифт) и HUD
/// (следующий шаг, waypoint). Физический лифт/кабина — часть бесшовного интерьера, а не отдельная
/// сцена; вызовы и поездки описываются детерминированно в <see cref="StationLiftDirector"/>.
/// </para>
/// </remarks>
public sealed class StationNavigator
{
    /// <summary>Метров на ячейку сетки плана (совпадает с бесшовной привязкой станции).</summary>
    public const float CellSizeMeters = (float)MegaStationSeamlessBinding.CellSizeMeters;

    /// <summary>Высота одной палубы, метры (совпадает с бесшовной привязкой станции).</summary>
    public const float DeckHeightMeters = (float)MegaStationSeamlessBinding.DeckHeightMeters;

    private readonly MegaStationPlan _plan;
    private readonly MegaStationState? _state;
    private readonly bool _includeSecrets;
    private readonly List<StationLiftSpec> _lifts = new();
    private readonly List<int>[] _adjacency;
    private readonly bool[] _reachable;

    private StationNavigator(MegaStationPlan plan, MegaStationState? state, bool includeSecrets)
    {
        _plan = plan;
        _state = state;
        _includeSecrets = includeSecrets;
        _adjacency = new List<int>[plan.Rooms.Count];
        for (int i = 0; i < _adjacency.Length; i++)
        {
            _adjacency[i] = new List<int>(4);
        }

        for (int i = 0; i < plan.Connections.Count; i++)
        {
            StationConnection connection = plan.Connections[i];
            if (!IsConnectionUsable(connection) || !IsRoomUsable(connection.RoomAId) || !IsRoomUsable(connection.RoomBId))
            {
                continue;
            }

            AddEdge(connection.RoomAId, connection.RoomBId);
            if (connection.IsVertical)
            {
                StationRoom from = plan.Rooms[connection.RoomAId];
                StationRoom to = plan.Rooms[connection.RoomBId];
                _lifts.Add(new StationLiftSpec(
                    _lifts.Count,
                    "lift:" + connection.Id.ToString(CultureInfo.InvariantCulture),
                    string.IsNullOrEmpty(connection.Label) ? "Лифт" : connection.Label,
                    connection.Kind,
                    connection.RoomAId,
                    connection.RoomBId,
                    from.DeckIndex,
                    to.DeckIndex,
                    connection.IsSecret));
            }
        }

        _reachable = ComputeReachable(plan.EntryRoomId);
    }

    /// <summary>Исходный мега-план станции.</summary>
    public MegaStationPlan Plan => _plan;

    /// <summary>
    /// Создаёт навигатор по плану станции.
    /// </summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="state">Состояние исследования (для доступа к известным скрытым комнатам) или <see langword="null"/>.</param>
    /// <param name="includeSecrets">Учитывать тайные связи и скрытые комнаты как обычные.</param>
    /// <returns>Готовый навигатор.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static StationNavigator Create(MegaStationPlan plan, MegaStationState? state = null, bool includeSecrets = false)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return new StationNavigator(plan, state, includeSecrets);
    }

    /// <summary>Все вертикальные связи станции в порядке плана.</summary>
    public IReadOnlyList<StationLiftSpec> Lifts => _lifts;

    /// <summary>Истина, если комната известна игроку и доступна как цель навигации.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    public bool IsRoomVisible(int roomId)
    {
        if (!IsRoomUsable(roomId))
        {
            return false;
        }

        StationRoom room = _plan.Rooms[roomId];
        if (!room.IsSecret)
        {
            return true;
        }

        return _includeSecrets || _state?.IsRoomKnown(roomId) == true;
    }

    /// <summary>
    /// Строит маршрут между комнатами по реальным связям плана (BFS, кратчайший по числу переходов).
    /// </summary>
    /// <param name="fromRoomId">Начальная комната.</param>
    /// <param name="toRoomId">Целевая комната.</param>
    /// <returns>Маршрут (пустой и <see cref="StationRoutePlan.Found"/> = false, если пути нет).</returns>
    public StationRoutePlan PlanRoute(int fromRoomId, int toRoomId)
    {
        var empty = new StationRoutePlan { FromRoomId = fromRoomId, ToRoomId = toRoomId };
        if (!IsRoomUsable(fromRoomId) || !IsRoomUsable(toRoomId) || !IsRoomVisible(toRoomId))
        {
            return empty;
        }

        List<int> roomIds = _plan.ComputeRoute(fromRoomId, toRoomId, allowSecrets: _includeSecrets);
        if (roomIds.Count == 0)
        {
            return empty;
        }

        var steps = new List<StationNavStep>(roomIds.Count);
        var liftIndexes = new List<int>(2);
        int deckChanges = 0;
        float meters = 0f;
        for (int i = 0; i < roomIds.Count; i++)
        {
            StationRoom room = _plan.Rooms[roomIds[i]];
            if (i == 0)
            {
                steps.Add(new StationNavStep(
                    StationNavStepKind.Walk,
                    room.Id,
                    room.DeckIndex,
                    -1,
                    "Старт",
                    $"{room.Code} · {_plan.Decks[room.DeckIndex].Name}"));
                continue;
            }

            StationRoom previous = _plan.Rooms[roomIds[i - 1]];
            meters += PlanarMeters(previous, room);
            int liftIndex = FindLiftIndex(previous.Id, room.Id);
            if (previous.DeckIndex != room.DeckIndex)
            {
                deckChanges++;
                meters += DeckHeightMeters;
                if (liftIndex >= 0)
                {
                    liftIndexes.Add(liftIndex);
                    StationLiftSpec lift = _lifts[liftIndex];
                    steps.Add(new StationNavStep(
                        StationNavStepKind.Lift,
                        room.Id,
                        room.DeckIndex,
                        liftIndex,
                        lift.Kind == StationConnectionKind.Stairwell ? "Лестница" : "Лифт",
                        $"{lift.Label} · палуба {_plan.Decks[previous.DeckIndex].Code} → {_plan.Decks[room.DeckIndex].Code}"));
                    continue;
                }
            }

            bool last = i == roomIds.Count - 1;
            steps.Add(new StationNavStep(
                last ? StationNavStepKind.Arrive : StationNavStepKind.Walk,
                room.Id,
                room.DeckIndex,
                -1,
                last ? "Прибытие" : "Пешком",
                $"{room.Code} · {room.Name} · палуба {_plan.Decks[room.DeckIndex].Code}"));
        }

        return new StationRoutePlan
        {
            FromRoomId = fromRoomId,
            ToRoomId = toRoomId,
            Found = true,
            RoomIds = roomIds,
            Steps = steps,
            LiftIndexes = liftIndexes,
            DeckChanges = deckChanges,
            Meters = meters,
        };
    }

    /// <summary>Возвращает следующий шаг маршрута из текущей комнаты (или <see langword="null"/>).</summary>
    /// <param name="plan">Маршрут.</param>
    /// <param name="currentRoomId">Комната, в которой сейчас игрок.</param>
    public StationNavStep? NextStep(StationRoutePlan plan, int currentRoomId)
    {
        ArgumentNullException.ThrowIfNull(plan);
        for (int i = 0; i < plan.Steps.Count; i++)
        {
            if (plan.Steps[i].RoomId == currentRoomId)
            {
                return i + 1 < plan.Steps.Count ? plan.Steps[i + 1] : null;
            }
        }

        return plan.Steps.Count > 0 ? plan.Steps[0] : null;
    }

    /// <summary>
    /// Строка подсказки HUD для следующего шага: направление, цель и расстояние.
    /// </summary>
    /// <param name="plan">Маршрут.</param>
    /// <param name="currentRoomId">Комната, в которой сейчас игрок.</param>
    /// <param name="targetLabel">Подпись цели (например, «БАР») или пустая строка.</param>
    public string HintLine(StationRoutePlan plan, int currentRoomId, string? targetLabel)
    {
        string label = string.IsNullOrWhiteSpace(targetLabel)
            ? _plan.FindRoom(plan.ToRoomId)?.Name ?? "цель"
            : targetLabel!;
        if (!plan.Found)
        {
            return "Маршрут к «" + label + "» не найден";
        }

        StationNavStep? next = NextStep(plan, currentRoomId);
        if (next is null)
        {
            return "ВЫ НА МЕСТЕ · " + label.ToUpperInvariant();
        }

        StationRoom? current = _plan.FindRoom(currentRoomId);
        StationRoom? target = _plan.FindRoom(next.RoomId);
        string direction = current is not null && target is not null
            ? DirectionArrow(target.CenterX - current.CenterX, target.CenterY - current.CenterY)
            : "•";
        string action = next.Kind == StationNavStepKind.Lift
            ? "вызов лифта"
            : "следующий шаг";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{direction} {label.ToUpperInvariant()} · {action}: {next.Detail} · {plan.Meters:0} м");
    }

    /// <summary>
    /// Ищет ближайшую по числу переходов комнату со службой (для кнопки «маршрут к службе»).
    /// </summary>
    /// <param name="service">Служба.</param>
    /// <param name="fromRoomId">Начальная комната.</param>
    /// <returns>Результат поиска или <see langword="null"/>, если службы на станции нет.</returns>
    public StationSearchHit? FindService(StationServiceKind service, int fromRoomId)
    {
        int bestRoomId = -1;
        int bestHops = int.MaxValue;
        for (int i = 0; i < _plan.Rooms.Count; i++)
        {
            StationRoom room = _plan.Rooms[i];
            if (!IsRoomVisible(room.Id) || !room.HasService(service))
            {
                continue;
            }

            int hops = HopDistance(fromRoomId, room.Id);
            if (hops < 0)
            {
                continue;
            }

            if (hops < bestHops)
            {
                bestHops = hops;
                bestRoomId = room.Id;
            }
        }

        if (bestRoomId < 0)
        {
            return null;
        }

        StationRoom best = _plan.Rooms[bestRoomId];
        return new StationSearchHit(
            best.Id,
            best.Code,
            best.Name,
            ServiceLine(best),
            StationNavHitKind.Service,
            -1,
            best.DeckIndex,
            bestHops);
    }

    /// <summary>
    /// Ищет комнаты, службы, NPC и связи по строке. Порядок результатов детерминирован:
    /// точный код, код с начала строки, название с начала, вхождение, служба, NPC, лифт; при равенстве — Id.
    /// </summary>
    /// <param name="query">Строка поиска (регистр не важен; пустая строка — пустой результат).</param>
    /// <param name="limit">Максимум результатов.</param>
    public IReadOnlyList<StationSearchHit> Search(string? query, int limit = 6)
    {
        var hits = new List<StationSearchHit>();
        string needle = Normalize(query);
        if (needle.Length == 0 || limit <= 0)
        {
            return hits;
        }

        for (int i = 0; i < _plan.Rooms.Count; i++)
        {
            StationRoom room = _plan.Rooms[i];
            if (!IsRoomVisible(room.Id))
            {
                continue;
            }

            int score = ScoreRoom(room, needle);
            if (score >= 0)
            {
                hits.Add(new StationSearchHit(
                    room.Id,
                    room.Code,
                    room.Name,
                    ServiceLine(room),
                    StationNavHitKind.Room,
                    -1,
                    room.DeckIndex,
                    score));
            }

            if (room.Service.HasValue && ServiceMatches(room.Service.Value, needle))
            {
                hits.Add(new StationSearchHit(
                    room.Id,
                    room.Code,
                    "СЛУЖБА · " + room.Name,
                    ServiceLine(room),
                    StationNavHitKind.Service,
                    -1,
                    room.DeckIndex,
                    20 + (int)room.Service.Value));
            }

            for (int s = 0; s < room.Slots.Count; s++)
            {
                StationSlot slot = room.Slots[s];
                if (slot.Kind != SlotKind.Npc || !Contains(Normalize(slot.Label), needle))
                {
                    continue;
                }

                hits.Add(new StationSearchHit(
                    room.Id,
                    room.Code,
                    "NPC · " + slot.Label,
                    ServiceLine(room),
                    StationNavHitKind.Npc,
                    -1,
                    room.DeckIndex,
                    30));
                break;
            }
        }

        for (int i = 0; i < _lifts.Count; i++)
        {
            StationLiftSpec lift = _lifts[i];
            if (lift.IsSecret && !_includeSecrets)
            {
                continue;
            }

            string label = Normalize(lift.Label);
            if (!Contains(label, needle))
            {
                continue;
            }

            StationRoom a = _plan.Rooms[lift.RoomAId];
            hits.Add(new StationSearchHit(
                lift.RoomAId,
                a.Code,
                "ЛИФТ · " + lift.Label,
                $"палубы {_plan.Decks[lift.MinDeck].Code}–{_plan.Decks[lift.MaxDeck].Code}",
                StationNavHitKind.Lift,
                lift.Index,
                lift.DeckA,
                40));
        }

        hits.Sort(CompareHits);
        if (hits.Count > limit)
        {
            hits.RemoveRange(limit, hits.Count - limit);
        }

        return hits;
    }

    /// <summary>
    /// Проверяет навигационную целостность: комнаты без связей, недостижимые комнаты, палубы
    /// без вертикального сообщения. Пустой список — по станции можно пройти везде.
    /// </summary>
    /// <returns>Список проблем на русском (для тестов, лога и карты).</returns>
    public List<string> FindNavigationIssues()
    {
        var issues = new List<string>();
        for (int i = 0; i < _plan.Rooms.Count; i++)
        {
            StationRoom room = _plan.Rooms[i];
            if (room.IsSecret && !_includeSecrets)
            {
                continue;
            }

            if (_adjacency[room.Id].Count == 0)
            {
                issues.Add($"{room.Code}: комната без связей (тупик)");
            }
            else if (!_reachable[room.Id])
            {
                issues.Add($"{room.Code}: комната недостижима из дока");
            }
        }

        for (int d = 0; d < _plan.Decks.Count; d++)
        {
            StationDeck deck = _plan.Decks[d];
            if (deck.IsSecret || deck.Index == _plan.Rooms[_plan.EntryRoomId].DeckIndex)
            {
                continue;
            }

            bool hasVertical = false;
            for (int i = 0; i < _lifts.Count && !hasVertical; i++)
            {
                hasVertical = _lifts[i].ServesDeck(d);
            }

            if (!hasVertical && deck.RoomIds.Count > 0)
            {
                issues.Add($"{deck.Code}: палуба без лифта/лестницы");
            }
        }

        return issues;
    }

    /// <summary>Стрелка направления по смещению в сетке плана.</summary>
    /// <param name="dx">Смещение по X.</param>
    /// <param name="dy">Смещение по Y.</param>
    public static string DirectionArrow(int dx, int dy)
    {
        if (Math.Abs(dx) < 2 && Math.Abs(dy) < 2)
        {
            return "•";
        }

        if (Math.Abs(dx) >= Math.Abs(dy))
        {
            return dx >= 0 ? "→" : "←";
        }

        return dy >= 0 ? "↓" : "↑";
    }

    private static int CompareHits(StationSearchHit a, StationSearchHit b)
    {
        int byScore = a.Score.CompareTo(b.Score);
        if (byScore != 0)
        {
            return byScore;
        }

        int byDeck = a.DeckIndex.CompareTo(b.DeckIndex);
        if (byDeck != 0)
        {
            return byDeck;
        }

        return a.RoomId.CompareTo(b.RoomId);
    }

    private int ScoreRoom(StationRoom room, string needle)
    {
        string code = Normalize(room.Code);
        if (code == needle)
        {
            return 0;
        }

        if (code.StartsWith(needle, StringComparison.Ordinal))
        {
            return 1;
        }

        string name = Normalize(room.Name);
        if (name.StartsWith(needle, StringComparison.Ordinal))
        {
            return 2;
        }

        if (Contains(name, needle))
        {
            return 3;
        }

        if (Contains(Normalize(room.SignText), needle) || Contains(Normalize(room.TypeId), needle))
        {
            return 4;
        }

        if (ServiceMatches(room.Service, needle))
        {
            return 5;
        }

        return -1;
    }

    private static bool ServiceMatches(StationServiceKind? service, string needle)
    {
        if (!service.HasValue)
        {
            return false;
        }

        return Contains(Normalize(ServiceName(service.Value)), needle);
    }

    private static string ServiceName(StationServiceKind service) => service switch
    {
        StationServiceKind.Dock => "док причал",
        StationServiceKind.Market => "рынок торговля",
        StationServiceKind.Contracts => "контракты клерк",
        StationServiceKind.Food => "бар еда буфет",
        StationServiceKind.Shipyard => "верфь ремонт",
        StationServiceKind.Refuel => "топливо заправка",
        StationServiceKind.Medical => "медблок аптека медицина",
        StationServiceKind.SaveNetwork => "связь сохранение",
        StationServiceKind.InfoNpc => "информация инфо npc",
        StationServiceKind.Evacuation => "эвакуация",
        StationServiceKind.Chapel => "храм",
        StationServiceKind.Lodging => "жильё кубрик",
        StationServiceKind.Arcade => "аркада",
        StationServiceKind.Karaoke => "караоке",
        StationServiceKind.Hydroponics => "гидропоника сады",
        StationServiceKind.Observatory => "обсерватория",
        StationServiceKind.Engineering => "инженерия",
        StationServiceKind.Reactor => "реактор",
        StationServiceKind.Cargo => "груз склад",
        StationServiceKind.Security => "охрана",
        StationServiceKind.Armory => "арсенал",
        StationServiceKind.Administration => "администрация админ",
        StationServiceKind.Garage => "гараж",
        StationServiceKind.Smuggling => "контрабанда",
        StationServiceKind.Quarantine => "карантин",
        StationServiceKind.Research => "наука лаборатория",
        StationServiceKind.BountyBoard => "розыск награды",
        StationServiceKind.Storage => "склад",
        StationServiceKind.ShipMarket => "корабли рынок",
        _ => service.ToString(),
    };

    private string ServiceLine(StationRoom room)
    {
        string deck = "палуба " + _plan.Decks[room.DeckIndex].Code;
        string service = room.Service.HasValue ? " · " + ServiceName(room.Service.Value).Split(' ')[0] : string.Empty;
        return deck + service;
    }

    private int FindLiftIndex(int roomAId, int roomBId)
    {
        for (int i = 0; i < _lifts.Count; i++)
        {
            StationLiftSpec lift = _lifts[i];
            if ((lift.RoomAId == roomAId && lift.RoomBId == roomBId)
                || (lift.RoomAId == roomBId && lift.RoomBId == roomAId))
            {
                return lift.Index;
            }
        }

        return -1;
    }

    private static float PlanarMeters(StationRoom a, StationRoom b)
    {
        float dx = (a.CenterX - b.CenterX) * CellSizeMeters;
        float dz = (a.CenterY - b.CenterY) * CellSizeMeters;
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }

    private int HopDistance(int fromRoomId, int toRoomId)
    {
        if (!IsRoomUsable(fromRoomId) || !IsRoomUsable(toRoomId))
        {
            return -1;
        }

        if (fromRoomId == toRoomId)
        {
            return 0;
        }

        var distance = new int[_plan.Rooms.Count];
        for (int i = 0; i < distance.Length; i++)
        {
            distance[i] = -1;
        }

        distance[fromRoomId] = 0;
        var queue = new Queue<int>();
        queue.Enqueue(fromRoomId);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            List<int> neighbours = _adjacency[current];
            for (int i = 0; i < neighbours.Count; i++)
            {
                int next = neighbours[i];
                if (distance[next] >= 0)
                {
                    continue;
                }

                distance[next] = distance[current] + 1;
                if (next == toRoomId)
                {
                    return distance[next];
                }

                queue.Enqueue(next);
            }
        }

        return -1;
    }

    private bool[] ComputeReachable(int fromRoomId)
    {
        var reachable = new bool[_plan.Rooms.Count];
        if (!IsRoomUsable(fromRoomId))
        {
            return reachable;
        }

        var queue = new Queue<int>();
        reachable[fromRoomId] = true;
        queue.Enqueue(fromRoomId);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            List<int> neighbours = _adjacency[current];
            for (int i = 0; i < neighbours.Count; i++)
            {
                if (reachable[neighbours[i]])
                {
                    continue;
                }

                reachable[neighbours[i]] = true;
                queue.Enqueue(neighbours[i]);
            }
        }

        return reachable;
    }

    private void AddEdge(int a, int b)
    {
        if (!_adjacency[a].Contains(b))
        {
            _adjacency[a].Add(b);
        }

        if (!_adjacency[b].Contains(a))
        {
            _adjacency[b].Add(a);
        }
    }

    private bool IsRoomUsable(int roomId)
        => roomId >= 0 && roomId < _plan.Rooms.Count && _plan.Rooms[roomId].Id == roomId;

    private bool IsConnectionUsable(StationConnection connection)
    {
        if (connection.IsSecret && !_includeSecrets)
        {
            return false;
        }

        return true;
    }

    private static string Normalize(string? text)
        => string.IsNullOrWhiteSpace(text) ? string.Empty : text!.Trim().ToLowerInvariant();

    private static bool Contains(string haystack, string needle)
        => needle.Length > 0 && haystack.Contains(needle, StringComparison.Ordinal);
}