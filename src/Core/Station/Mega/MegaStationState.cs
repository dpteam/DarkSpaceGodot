using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Station.Mega;

/// <summary>
/// Состояние исследования мега-станции: известные/посещённые комнаты, раскрытые/открытые тайны,
/// собранные награды и услышанные слухи. Не изменяет план станции.
/// </summary>
public sealed class MegaStationState
{
    /// <summary>Текущая версия схемы JSON состояния.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс станции.</summary>
    public int StationIndex { get; init; }

    /// <summary>Производный сид станции.</summary>
    public ulong StationSeed { get; init; }

    /// <summary>Известные игроку комнаты (отображаются на карте).</summary>
    public List<int> KnownRoomIds { get; } = new();

    /// <summary>Посещённые комнаты.</summary>
    public List<int> VisitedRoomIds { get; } = new();

    /// <summary>Раскрытые тайны (игрок узнал о них).</summary>
    public List<int> DiscoveredSecretIds { get; } = new();

    /// <summary>Открытые тайны (доступ к комнате/содержимому получен).</summary>
    public List<int> OpenedSecretIds { get; } = new();

    /// <summary>Тайны, награда которых собрана.</summary>
    public List<int> CollectedRewardIds { get; } = new();

    /// <summary>Тайны, слух о которых услышан.</summary>
    public List<int> HeardRumorSecretIds { get; } = new();

    /// <summary>Создаёт начальное состояние для плана: вход посещён, соседи входа известны.</summary>
    /// <param name="plan">План станции.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static MegaStationState Create(MegaStationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var state = new MegaStationState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = plan.WorldSeed,
            GalaxyIndex = plan.GalaxyIndex,
            SystemIndex = plan.SystemIndex,
            StationIndex = plan.StationIndex,
            StationSeed = plan.StationSeed,
        };
        state.MarkRoomVisited(plan.EntryRoomId);
        for (int i = 0; i < plan.Connections.Count; i++)
        {
            StationConnection c = plan.Connections[i];
            if (c.IsSecret)
            {
                continue;
            }

            if (c.RoomAId == plan.EntryRoomId)
            {
                state.DiscoverRoom(c.RoomBId);
            }
            else if (c.RoomBId == plan.EntryRoomId)
            {
                state.DiscoverRoom(c.RoomAId);
            }
        }

        return state;
    }

    /// <summary>Отмечает комнату известной (без посещения).</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="roomId"/> отрицателен.</exception>
    public void DiscoverRoom(int roomId)
    {
        if (roomId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(roomId), roomId, "Идентификатор комнаты не может быть отрицательным.");
        }

        if (!KnownRoomIds.Contains(roomId))
        {
            KnownRoomIds.Add(roomId);
        }
    }

    /// <summary>Отмечает комнату посещённой и известной.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="roomId"/> отрицателен.</exception>
    public void MarkRoomVisited(int roomId)
    {
        DiscoverRoom(roomId);
        if (!VisitedRoomIds.Contains(roomId))
        {
            VisitedRoomIds.Add(roomId);
        }
    }

    /// <summary>Отмечает тайну раскрытой (игрок узнал о ней).</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="secretId"/> отрицателен.</exception>
    public void DiscoverSecret(int secretId)
    {
        if (secretId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(secretId), secretId, "Идентификатор тайны не может быть отрицательным.");
        }

        if (!DiscoveredSecretIds.Contains(secretId))
        {
            DiscoveredSecretIds.Add(secretId);
        }
    }

    /// <summary>Отмечает тайну открытой (доступ получен); также раскрывает её.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="secretId"/> отрицателен.</exception>
    public void OpenSecret(int secretId)
    {
        DiscoverSecret(secretId);
        if (!OpenedSecretIds.Contains(secretId))
        {
            OpenedSecretIds.Add(secretId);
        }
    }

    /// <summary>Отмечает награду тайны собранной; также открывает тайну.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="secretId"/> отрицателен.</exception>
    public void CollectReward(int secretId)
    {
        OpenSecret(secretId);
        if (!CollectedRewardIds.Contains(secretId))
        {
            CollectedRewardIds.Add(secretId);
        }
    }

    /// <summary>Отмечает, что игрок услышал слух о тайне.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="secretId"/> отрицателен.</exception>
    public void HearRumor(int secretId)
    {
        if (secretId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(secretId), secretId, "Идентификатор тайны не может быть отрицательным.");
        }

        if (!HeardRumorSecretIds.Contains(secretId))
        {
            HeardRumorSecretIds.Add(secretId);
        }
    }

    /// <summary>Проверяет, известна ли комната.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    public bool IsRoomKnown(int roomId) => KnownRoomIds.Contains(roomId);

    /// <summary>Проверяет, посещена ли комната.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    public bool IsRoomVisited(int roomId) => VisitedRoomIds.Contains(roomId);

    /// <summary>Проверяет, раскрыта ли тайна.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    public bool IsSecretDiscovered(int secretId) => DiscoveredSecretIds.Contains(secretId);

    /// <summary>Проверяет, открыта ли тайна.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    public bool IsSecretOpened(int secretId) => OpenedSecretIds.Contains(secretId);

    /// <summary>Проверяет, собрана ли награда тайны.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    public bool IsRewardCollected(int secretId) => CollectedRewardIds.Contains(secretId);

    /// <summary>Проверяет, услышан ли слух о тайне.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    public bool IsRumorHeard(int secretId) => HeardRumorSecretIds.Contains(secretId);
}

/// <summary>
/// Сериализуемое состояние исследования мега-станции (JSON schema 1) с клампами и защитой от
/// повреждённых данных.
/// </summary>
/// <remarks>
/// <see cref="FromJson"/> отклоняет пустой/битый JSON, чужую версию схемы, <c>null</c>-списки/записи
/// и отрицательные идентификаторы (<see cref="InvalidDataException"/>). <see cref="ToState"/> дополнительно
/// прижимает данные к плану: неизвестные идентификаторы комнат/тайн отбрасываются, дубликаты удаляются,
/// списки сортируются по возрастанию (детерминированно).
/// </remarks>
public sealed class MegaStationStateSaveState
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс станции.</summary>
    public int StationIndex { get; set; }

    /// <summary>Производный сид станции.</summary>
    public ulong StationSeed { get; set; }

    /// <summary>Известные комнаты.</summary>
    public List<int>? KnownRoomIds { get; set; }

    /// <summary>Посещённые комнаты.</summary>
    public List<int>? VisitedRoomIds { get; set; }

    /// <summary>Раскрытые тайны.</summary>
    public List<int>? DiscoveredSecretIds { get; set; }

    /// <summary>Открытые тайны.</summary>
    public List<int>? OpenedSecretIds { get; set; }

    /// <summary>Собранные награды.</summary>
    public List<int>? CollectedRewardIds { get; set; }

    /// <summary>Услышанные слухи.</summary>
    public List<int>? HeardRumorSecretIds { get; set; }

    /// <summary>Создаёт DTO состояния из рантайм-состояния.</summary>
    /// <param name="state">Состояние исследования.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static MegaStationStateSaveState FromState(MegaStationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new MegaStationStateSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = state.WorldSeed,
            GalaxyIndex = state.GalaxyIndex,
            SystemIndex = state.SystemIndex,
            StationIndex = state.StationIndex,
            StationSeed = state.StationSeed,
            KnownRoomIds = Normalize(state.KnownRoomIds),
            VisitedRoomIds = Normalize(state.VisitedRoomIds),
            DiscoveredSecretIds = Normalize(state.DiscoveredSecretIds),
            OpenedSecretIds = Normalize(state.OpenedSecretIds),
            CollectedRewardIds = Normalize(state.CollectedRewardIds),
            HeardRumorSecretIds = Normalize(state.HeardRumorSecretIds),
        };
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку (инвариантная культура).</summary>
    public string ToJson() => JsonConvert.SerializeObject(this, JsonSettings);

    /// <summary>Десериализует состояние из JSON с проверкой схемы и структуры.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Восстановленный DTO состояния.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Пустой/битый JSON, неверная схема, null-списки/записи или отрицательные id.</exception>
    public static MegaStationStateSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON состояния мега-станции.");
        }

        MegaStationStateSaveState? state;
        try
        {
            state = JsonConvert.DeserializeObject<MegaStationStateSaveState>(json, JsonSettings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON состояния мега-станции повреждён.", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("JSON состояния мега-станции не содержит данных.");
        }

        if (state.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы состояния мега-станции: {state.SchemaVersion}.");
        }

        if (state.KnownRoomIds is null || state.VisitedRoomIds is null || state.DiscoveredSecretIds is null
            || state.OpenedSecretIds is null || state.CollectedRewardIds is null || state.HeardRumorSecretIds is null)
        {
            throw new InvalidDataException("Состояние мега-станции не содержит одного из обязательных списков.");
        }

        ValidateList(state.KnownRoomIds, "известных комнат");
        ValidateList(state.VisitedRoomIds, "посещённых комнат");
        ValidateList(state.DiscoveredSecretIds, "раскрытых тайн");
        ValidateList(state.OpenedSecretIds, "открытых тайн");
        ValidateList(state.CollectedRewardIds, "собранных наград");
        ValidateList(state.HeardRumorSecretIds, "услышанных слухов");
        return state;
    }

    /// <summary>
    /// Восстанавливает рантайм-состояние, прижимая идентификаторы к плану: неизвестные комнаты/тайны
    /// отбрасываются, дубликаты удаляются, списки сортируются. Отрицательные id также отбрасываются.
    /// </summary>
    /// <param name="plan">План станции, относительно которого проверяются идентификаторы.</param>
    /// <returns>Очищенное состояние исследования.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public MegaStationState ToState(MegaStationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var state = new MegaStationState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = WorldSeed,
            GalaxyIndex = GalaxyIndex,
            SystemIndex = SystemIndex,
            StationIndex = StationIndex,
            StationSeed = StationSeed,
        };
        ClampInto(KnownRoomIds, plan.Rooms.Count, state.KnownRoomIds);
        ClampInto(VisitedRoomIds, plan.Rooms.Count, state.VisitedRoomIds);
        ClampInto(DiscoveredSecretIds, plan.Secrets.Count, state.DiscoveredSecretIds);
        ClampInto(OpenedSecretIds, plan.Secrets.Count, state.OpenedSecretIds);
        ClampInto(CollectedRewardIds, plan.Secrets.Count, state.CollectedRewardIds);
        ClampInto(HeardRumorSecretIds, plan.Secrets.Count, state.HeardRumorSecretIds);
        return state;
    }

    private static List<int> Normalize(List<int> values)
    {
        var result = new List<int>(values);
        result.Sort();
        for (int i = result.Count - 1; i > 0; i--)
        {
            if (result[i] == result[i - 1])
            {
                result.RemoveAt(i);
            }
        }

        return result;
    }

    private static void ValidateList(List<int> list, string title)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] < 0)
            {
                throw new InvalidDataException($"Отрицательный идентификатор в списке {title}: {list[i]}.");
            }
        }
    }

    private static void ClampInto(List<int>? source, int count, List<int> target)
    {
        if (source is null)
        {
            return;
        }

        var seen = new HashSet<int>();
        for (int i = 0; i < source.Count; i++)
        {
            int id = source[i];
            if (id < 0 || id >= count || !seen.Add(id))
            {
                continue;
            }

            target.Add(id);
        }

        target.Sort();
    }
}
