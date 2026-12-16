using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Npc.Relations;

/// <summary>
/// Сохраняемое состояние модуля отношений рас Phase 0 (DTO для будущего сейва/сети).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой; перечисления — строками.
/// При загрузке <see cref="Normalize"/> чинит null-коллекции, клампит индексы и значения,
/// убирает дубликаты мест/отношений/отношений игрока и восстанавливает симметрию.
/// </remarks>
public sealed class RaceRelationsSaveState
{
    /// <summary>Текущая версия схемы сохранения отношений рас.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Расы.</summary>
    public List<RaceSeat> Seats { get; set; } = new();

    /// <summary>Симметричные межрасовые отношения.</summary>
    public List<RaceRelationEntry> Relations { get; set; } = new();

    /// <summary>Отношения игрока с расами.</summary>
    public List<RaceStanding> Standings { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние модуля отношений рас.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(RaceRelationsSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON состояния отношений рас.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static RaceRelationsSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение отношений рас.");
        }

        try
        {
            RaceRelationsSaveState? state = JsonSerializer.Deserialize<RaceRelationsSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение отношений рас не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы отношений рас: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение отношений рас повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение отношений рас имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать и нормализовать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и версия схемы совместима.</returns>
    public static bool TryFromJson(string? json, out RaceRelationsSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentNullException)
        {
            return false;
        }
    }

    /// <summary>Создаёт глубокую нормализованную копию состояния.</summary>
    public RaceRelationsSaveState Clone()
    {
        var copy = new RaceRelationsSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = WorldSeed,
        };

        if (Seats is not null)
        {
            for (int i = 0; i < Seats.Count; i++)
            {
                if (Seats[i] is not null)
                {
                    copy.Seats.Add(Seats[i].Clone());
                }
            }
        }

        if (Relations is not null)
        {
            for (int i = 0; i < Relations.Count; i++)
            {
                if (Relations[i] is not null)
                {
                    copy.Relations.Add(Relations[i].Clone());
                }
            }
        }

        if (Standings is not null)
        {
            for (int i = 0; i < Standings.Count; i++)
            {
                if (Standings[i] is not null)
                {
                    copy.Standings.Add(Standings[i].Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует состояние: места, симметричные отношения, отношения игрока.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Seats ??= new List<RaceSeat>();
        Relations ??= new List<RaceRelationEntry>();
        Standings ??= new List<RaceStanding>();

        var seatIndexes = new HashSet<int>();
        var seats = new List<RaceSeat>();
        for (int i = 0; i < Seats.Count; i++)
        {
            RaceSeat? seat = Seats[i];
            if (seat is null)
            {
                continue;
            }

            seat.Normalize();
            if (seatIndexes.Add(seat.Index) && seats.Count < RaceRelationRules.MaxRaces)
            {
                seats.Add(seat);
            }
        }

        seats.Sort(static (left, right) => left.Index.CompareTo(right.Index));

        var pairKeys = new HashSet<ulong>();
        var relations = new List<RaceRelationEntry>();
        for (int i = 0; i < Relations.Count; i++)
        {
            RaceRelationEntry? entry = Relations[i];
            if (entry is null)
            {
                continue;
            }

            entry.Normalize();
            if (entry.FirstIndex == entry.SecondIndex)
            {
                continue;
            }

            if (!seatIndexes.Contains(entry.FirstIndex) || !seatIndexes.Contains(entry.SecondIndex))
            {
                continue;
            }

            ulong key = ((ulong)(uint)entry.FirstIndex << 32) | (uint)entry.SecondIndex;
            if (pairKeys.Add(key))
            {
                relations.Add(entry);
            }
        }

        relations.Sort(static (left, right) =>
        {
            int byFirst = left.FirstIndex.CompareTo(right.FirstIndex);
            return byFirst != 0 ? byFirst : left.SecondIndex.CompareTo(right.SecondIndex);
        });

        var standingIndexes = new HashSet<int>();
        var standings = new List<RaceStanding>();
        for (int i = 0; i < Standings.Count; i++)
        {
            RaceStanding? standing = Standings[i];
            if (standing is null)
            {
                continue;
            }

            standing.Normalize();
            if (!seatIndexes.Contains(standing.RaceIndex))
            {
                continue;
            }

            if (standingIndexes.Add(standing.RaceIndex))
            {
                standings.Add(standing);
            }
        }

        // Каждой расе положено отношение игрока; отсутствующее создаётся нейтральным.
        for (int i = 0; i < seats.Count; i++)
        {
            int index = seats[i].Index;
            if (standingIndexes.Add(index))
            {
                standings.Add(new RaceStanding { RaceIndex = index });
            }
        }

        standings.Sort(static (left, right) => left.RaceIndex.CompareTo(right.RaceIndex));
        Seats = seats;
        Relations = relations;
        Standings = standings;
    }
}
