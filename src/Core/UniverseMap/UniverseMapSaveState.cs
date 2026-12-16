using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.UniverseMap;

/// <summary>Отчёт нормализации сохранения карты мироздания.</summary>
/// <param name="DroppedNodeIds">Сколько некорректных/неизвестных идентификаторов узлов отброшено.</param>
/// <param name="DuplicateNodeIds">Сколько дубликатов идентификаторов удалено.</param>
/// <param name="SchemaVersionClamped">Была ли версия схемы прижата к поддерживаемой.</param>
/// <param name="CapabilityReset">Были ли характеристики корабля сброшены на пресет по умолчанию.</param>
/// <param name="LastRouteDropped">Был ли отброшен некорректный последний маршрут.</param>
/// <param name="VisibleRadiusClamped">Был ли прижат видимый радиус карты.</param>
public sealed record UniverseMapSaveReport(
    int DroppedNodeIds,
    int DuplicateNodeIds,
    bool SchemaVersionClamped,
    bool CapabilityReset,
    bool LastRouteDropped,
    bool VisibleRadiusClamped);

/// <summary>Сохранённый участок последнего маршрута (DTO для JSON-сейва).</summary>
public sealed class UniverseRouteLegSaveData
{
    /// <summary>Начальный узел участка.</summary>
    public string FromId { get; set; } = string.Empty;

    /// <summary>Конечный узел участка.</summary>
    public string ToId { get; set; } = string.Empty;

    /// <summary>Тип участка.</summary>
    public UniverseRouteLegKind Kind { get; set; }

    /// <summary>Дистанция участка, св. лет.</summary>
    public double DistanceLy { get; set; }

    /// <summary>Число прыжков.</summary>
    public int Jumps { get; set; }

    /// <summary>Время участка, игровые секунды.</summary>
    public double EtaSeconds { get; set; }
}

/// <summary>Сохранённый последний маршрут (DTO для JSON-сейва).</summary>
public sealed class UniverseRouteSaveData
{
    /// <summary>Начальный узел маршрута.</summary>
    public string FromId { get; set; } = string.Empty;

    /// <summary>Конечный узел маршрута.</summary>
    public string ToId { get; set; } = string.Empty;

    /// <summary>Масштаб маршрута.</summary>
    public UniverseRouteScope Scope { get; set; }

    /// <summary>Требуемая технология.</summary>
    public JumpTech RequiredTech { get; set; }

    /// <summary>Суммарная дистанция, св. лет.</summary>
    public double DistanceLy { get; set; }

    /// <summary>Суммарное число прыжков.</summary>
    public int JumpCount { get; set; }

    /// <summary>Суммарный расход топлива.</summary>
    public double FuelCost { get; set; }

    /// <summary>Суммарное время, игровые секунды.</summary>
    public double EtaSeconds { get; set; }

    /// <summary>Суммарный риск.</summary>
    public double Risk { get; set; }

    /// <summary>Участки маршрута в порядке прохождения.</summary>
    public List<UniverseRouteLegSaveData> Legs { get; set; } = new();

    /// <summary>Создаёт DTO из рассчитанного маршрута.</summary>
    /// <param name="route">Рассчитанный маршрут.</param>
    /// <returns>DTO для сохранения.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="route"/> равен <see langword="null"/>.</exception>
    public static UniverseRouteSaveData FromRoute(UniverseRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        var data = new UniverseRouteSaveData
        {
            FromId = route.FromId,
            ToId = route.ToId,
            Scope = route.Scope,
            RequiredTech = route.RequiredTech,
            DistanceLy = route.DistanceLy,
            JumpCount = route.JumpCount,
            FuelCost = route.FuelCost,
            EtaSeconds = route.EtaSeconds,
            Risk = route.Risk,
        };
        for (int i = 0; i < route.Legs.Count; i++)
        {
            UniverseRouteLeg leg = route.Legs[i];
            data.Legs.Add(new UniverseRouteLegSaveData
            {
                FromId = leg.FromId,
                ToId = leg.ToId,
                Kind = leg.Kind,
                DistanceLy = leg.DistanceLy,
                Jumps = leg.Jumps,
                EtaSeconds = leg.EtaSeconds,
            });
        }

        return data;
    }
}

/// <summary>
/// Сохраняемое состояние карты мироздания Phase 0: текущий узел, открытые узлы, характеристики
/// корабля, последний маршрут и видимый радиус карты.
/// </summary>
/// <remarks>
/// <para>
/// Формат — camelCase JSON с инвариантной культурой и версией схемы. В <c>SaveGame</c> и снимок
/// симуляции Phase 0 не подключается. <see cref="FromJson"/> отвергает пустые/повреждённые данные
/// и схемы новее поддерживаемой; <see cref="Normalize"/> безопасно чинит всё остальное: отбрасывает
/// неизвестные и повторяющиеся идентификаторы, прижимает версию/радиус, сбрасывает битые
/// характеристики и маршрут.
/// </para>
/// </remarks>
public sealed class UniverseMapSaveState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное количество сохраняемых открытых узлов.</summary>
    public const int MaxDiscoveredNodes = 4096;

    /// <summary>Максимальная длина идентификатора узла.</summary>
    public const int MaxNodeIdLength = 128;

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид карты.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущий узел игрока (или <see langword="null"/>).</summary>
    public string? CurrentNodeId { get; set; }

    /// <summary>Открытые узлы карты в порядке открытия.</summary>
    public List<string> DiscoveredNodeIds { get; set; } = new();

    /// <summary>Характеристики корабля на момент сохранения.</summary>
    public TravelCapability? Capability { get; set; }

    /// <summary>Последний рассчитанный маршрут (или <see langword="null"/>).</summary>
    public UniverseRouteSaveData? LastRoute { get; set; }

    /// <summary>Видимый радиус карты на момент сохранения, св. лет.</summary>
    public double VisibleRadiusLy { get; set; } = UniverseMapLod.RadiusForLevel(UniverseMapLevel.Galaxy);

    /// <summary>Создаёт состояние из текущих данных карты.</summary>
    /// <param name="map">Карта мироздания.</param>
    /// <param name="capability">Характеристики корабля.</param>
    /// <param name="currentNodeId">Текущий узел; <see langword="null"/> — корень.</param>
    /// <param name="lastRoute">Последний маршрут; <see langword="null"/> — нет.</param>
    /// <param name="discoveredNodeIds">Открытые узлы; <see langword="null"/> — пустой список.</param>
    /// <returns>Состояние для сериализации.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/> или <paramref name="capability"/> равны <see langword="null"/>.</exception>
    public static UniverseMapSaveState Capture(
        UniverseMap map,
        TravelCapability capability,
        string? currentNodeId = null,
        UniverseRoute? lastRoute = null,
        IEnumerable<string>? discoveredNodeIds = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(capability);

        var state = new UniverseMapSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = map.WorldSeed,
            CurrentNodeId = currentNodeId ?? map.Root.Id,
            Capability = capability.Normalized(),
            LastRoute = lastRoute is null ? null : UniverseRouteSaveData.FromRoute(lastRoute),
        };
        if (discoveredNodeIds is not null)
        {
            foreach (string id in discoveredNodeIds)
            {
                state.DiscoveredNodeIds.Add(id);
            }
        }

        return state;
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку.</summary>
    /// <param name="state">Состояние карты.</param>
    /// <returns>JSON camelCase с инвариантной культурой.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(UniverseMapSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        UniverseMapSaveState normalized = state.Normalize(null, out _);
        return JsonConvert.SerializeObject(normalized, UniverseMapJson.Settings);
    }

    /// <summary>Десериализует состояние из JSON-строки без нормализации содержимого.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Состояние как оно записано (может требовать <see cref="Normalize"/>).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, даёт null или версия схемы новее текущей.</exception>
    public static UniverseMapSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение карты мироздания.");
        }

        UniverseMapSaveState? state;
        try
        {
            state = JsonConvert.DeserializeObject<UniverseMapSaveState>(json, UniverseMapJson.Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение карты мироздания повреждено.", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("Сохранение карты мироздания не содержит состояния.");
        }

        if (state.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Версия схемы карты мироздания {state.SchemaVersion} новее поддерживаемой {CurrentSchemaVersion}.");
        }

        return state;
    }

    /// <summary>
    /// Возвращает нормализованную копию состояния и отчёт об изменениях.
    /// </summary>
    /// <param name="map">
    /// Карта для проверки существования узлов; <see langword="null"/> — проверяется только синтаксис.
    /// </param>
    /// <param name="report">Отчёт о том, что было исправлено.</param>
    /// <returns>Безопасная копия состояния.</returns>
    public UniverseMapSaveState Normalize(UniverseMap? map, out UniverseMapSaveReport report)
    {
        int dropped = 0;
        int duplicates = 0;
        bool schemaClamped = SchemaVersion != CurrentSchemaVersion;
        int schema = SchemaVersion;
        if (schema < 1)
        {
            schema = 1;
        }
        else if (schema > CurrentSchemaVersion)
        {
            schema = CurrentSchemaVersion;
        }

        string? currentNode = SanitizeId(CurrentNodeId);
        if (currentNode is null)
        {
            if (!string.IsNullOrWhiteSpace(CurrentNodeId))
            {
                dropped++;
            }
        }
        else if (!IsKnownNode(currentNode, map))
        {
            currentNode = null;
            dropped++;
        }

        var discovered = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (DiscoveredNodeIds is not null)
        {
            for (int i = 0; i < DiscoveredNodeIds.Count; i++)
            {
                string? id = SanitizeId(DiscoveredNodeIds[i]);
                if (id is null)
                {
                    dropped++;
                    continue;
                }

                if (!seen.Add(id))
                {
                    duplicates++;
                    continue;
                }

                if (!IsKnownNode(id, map))
                {
                    dropped++;
                    seen.Remove(id);
                    continue;
                }

                if (discovered.Count >= MaxDiscoveredNodes)
                {
                    dropped++;
                    continue;
                }

                discovered.Add(id);
            }
        }

        bool capabilityReset = false;
        TravelCapability capability;
        try
        {
            capability = Capability is null ? TravelCapabilityCatalog.Starter : Capability.Normalized();
            if (Capability is null)
            {
                capabilityReset = true;
            }
        }
        catch (ArgumentOutOfRangeException)
        {
            capability = TravelCapabilityCatalog.Starter;
            capabilityReset = true;
        }

        bool routeDropped = false;
        UniverseRouteSaveData? sourceRoute = LastRoute;
        UniverseRouteSaveData? route = sourceRoute;
        if (sourceRoute is not null)
        {
            string? from = SanitizeId(sourceRoute.FromId);
            string? to = SanitizeId(sourceRoute.ToId);
            bool enumsValid = Enum.IsDefined(typeof(UniverseRouteScope), sourceRoute.Scope)
                && Enum.IsDefined(typeof(JumpTech), sourceRoute.RequiredTech);
            if (from is null || to is null || !enumsValid
                || !IsKnownNode(from, map) || !IsKnownNode(to, map))
            {
                route = null;
                routeDropped = true;
            }
            else
            {
                route = new UniverseRouteSaveData
                {
                    FromId = from,
                    ToId = to,
                    Scope = sourceRoute.Scope,
                    RequiredTech = sourceRoute.RequiredTech,
                    DistanceLy = ClampNonNegative(sourceRoute.DistanceLy),
                    JumpCount = sourceRoute.JumpCount < 0 ? 0 : sourceRoute.JumpCount,
                    FuelCost = ClampNonNegative(sourceRoute.FuelCost),
                    EtaSeconds = ClampNonNegative(sourceRoute.EtaSeconds),
                    Risk = Clamp01(sourceRoute.Risk),
                };
                if (sourceRoute.Legs is { Count: > 0 })
                {
                    for (int i = 0; i < sourceRoute.Legs.Count; i++)
                    {
                        UniverseRouteLegSaveData leg = sourceRoute.Legs[i];
                        string? legFrom = SanitizeId(leg.FromId);
                        string? legTo = SanitizeId(leg.ToId);
                        if (legFrom is null || legTo is null || !Enum.IsDefined(typeof(UniverseRouteLegKind), leg.Kind))
                        {
                            continue;
                        }

                        route.Legs.Add(new UniverseRouteLegSaveData
                        {
                            FromId = legFrom,
                            ToId = legTo,
                            Kind = leg.Kind,
                            DistanceLy = ClampNonNegative(leg.DistanceLy),
                            Jumps = leg.Jumps < 0 ? 0 : leg.Jumps,
                            EtaSeconds = ClampNonNegative(leg.EtaSeconds),
                        });
                    }
                }
            }
        }

        double radius = UniverseMapLod.SanitizeRadius(VisibleRadiusLy);
        bool radiusClamped = Math.Abs(radius - VisibleRadiusLy) > 1e-9;

        report = new UniverseMapSaveReport(
            dropped,
            duplicates,
            schemaClamped,
            capabilityReset,
            routeDropped,
            radiusClamped);

        return new UniverseMapSaveState
        {
            SchemaVersion = schema,
            WorldSeed = WorldSeed,
            CurrentNodeId = currentNode,
            DiscoveredNodeIds = discovered,
            Capability = capability,
            LastRoute = route,
            VisibleRadiusLy = radius,
        };
    }

    private static bool IsKnownNode(string id, UniverseMap? map)
        => map is null ? UniverseNodeId.TryParse(id, out _) : map.GetNode(id) is not null;

    private static string? SanitizeId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string trimmed = id.Trim();
        if (trimmed.Length > MaxNodeIdLength)
        {
            return null;
        }

        return UniverseNodeId.TryParse(trimmed, out _) ? trimmed : null;
    }

    private static double ClampNonNegative(double value) => double.IsNaN(value) || value < 0.0 ? 0.0 : value;

    private static double Clamp01(double value)
    {
        if (double.IsNaN(value) || value < 0.0)
        {
            return 0.0;
        }

        return value > 1.0 ? 1.0 : value;
    }
}
