using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using Newtonsoft.Json;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Сохраняемое представление адреса события (примитивы вместо вычисляемых свойств).
/// </summary>
public sealed class CosmicEventAddressData
{
    /// <summary>Индекс скопления или −1.</summary>
    public int ClusterIndex { get; set; } = -1;

    /// <summary>Индекс местной группы или −1.</summary>
    public int GroupIndex { get; set; } = -1;

    /// <summary>Индекс галактики или −1.</summary>
    public int GalaxyIndex { get; set; } = -1;

    /// <summary>Индекс сектора или −1.</summary>
    public int SectorIndex { get; set; } = -1;

    /// <summary>Индекс системы или −1.</summary>
    public int SystemIndex { get; set; } = -1;

    /// <summary>Индекс тела или −1.</summary>
    public int BodyIndex { get; set; } = -1;

    /// <summary>Координата X, световые годы.</summary>
    public double X { get; set; }

    /// <summary>Координата Y, световые годы.</summary>
    public double Y { get; set; }

    /// <summary>Координата Z, световые годы.</summary>
    public double Z { get; set; }

    /// <summary>Имя системы.</summary>
    public string SystemName { get; set; } = string.Empty;

    /// <summary>Имя тела.</summary>
    public string BodyName { get; set; } = string.Empty;

    /// <summary>Создаёт DTO из адреса.</summary>
    /// <param name="address">Адрес события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="address"/> равен <see langword="null"/>.</exception>
    public static CosmicEventAddressData FromAddress(CosmicEventAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return new CosmicEventAddressData
        {
            ClusterIndex = address.ClusterIndex,
            GroupIndex = address.GroupIndex,
            GalaxyIndex = address.GalaxyIndex,
            SectorIndex = address.SectorIndex,
            SystemIndex = address.SystemIndex,
            BodyIndex = address.BodyIndex,
            X = address.PositionLy.X,
            Y = address.PositionLy.Y,
            Z = address.PositionLy.Z,
            SystemName = address.SystemName,
            BodyName = address.BodyName,
        };
    }

    /// <summary>Пытается восстановить адрес, отклоняя некорректные индексы и координаты.</summary>
    /// <param name="address">Восстановленный адрес или <see langword="null"/>.</param>
    public bool TryToAddress(out CosmicEventAddress? address)
    {
        address = null;
        if (!double.IsFinite(X) || !double.IsFinite(Y) || !double.IsFinite(Z))
        {
            return false;
        }

        try
        {
            address = new CosmicEventAddress(
                ClusterIndex,
                GroupIndex,
                GalaxyIndex,
                SectorIndex,
                SystemIndex,
                BodyIndex,
                new Vector3D(X, Y, Z),
                SystemName,
                BodyName);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            address = null;
            return false;
        }
    }
}

/// <summary>
/// Сохраняемое представление региона локальных событий.
/// </summary>
public sealed class CosmicEventRegionData
{
    /// <summary>Центр региона.</summary>
    public CosmicEventAddressData? Center { get; set; }

    /// <summary>Радиус региона, световые годы.</summary>
    public double RadiusLy { get; set; } = 2_000.0;

    /// <summary>Создаёт DTO из региона.</summary>
    /// <param name="region">Регион.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="region"/> равен <see langword="null"/>.</exception>
    public static CosmicEventRegionData FromRegion(CosmicEventRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        return new CosmicEventRegionData
        {
            Center = CosmicEventAddressData.FromAddress(region.Center),
            RadiusLy = region.RadiusLy,
        };
    }

    /// <summary>Пытается восстановить регион.</summary>
    /// <param name="region">Восстановленный регион или <see langword="null"/>.</param>
    public bool TryToRegion(out CosmicEventRegion? region)
    {
        region = null;
        if (Center == null || !Center.TryToAddress(out CosmicEventAddress? address) || address == null)
        {
            return false;
        }

        try
        {
            region = new CosmicEventRegion(address, RadiusLy);
            return true;
        }
        catch (ArgumentException)
        {
            region = null;
            return false;
        }
    }
}

/// <summary>
/// Сохраняемая запись журнала космических событий.
/// </summary>
public sealed class CosmicEventLogEntryData
{
    /// <summary>Идентификатор события.</summary>
    public ulong EventId { get; set; }

    /// <summary>Идентификатор типа.</summary>
    public string TypeId { get; set; } = string.Empty;

    /// <summary>Название.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Адрес события.</summary>
    public CosmicEventAddressData? Address { get; set; }

    /// <summary>Начало события, игровые секунды.</summary>
    public long StartSecond { get; set; }

    /// <summary>Момент записи, игровые секунды.</summary>
    public long ObservedSecond { get; set; }

    /// <summary>Каналы наблюдения.</summary>
    public CosmicEventObservability Channels { get; set; }

    /// <summary>Уровень опасности 0..5.</summary>
    public int DangerLevel { get; set; }

    /// <summary>Текст записи.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Создаёт DTO из записи журнала.</summary>
    /// <param name="entry">Запись журнала.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public static CosmicEventLogEntryData FromEntry(CosmicEventLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new CosmicEventLogEntryData
        {
            EventId = entry.EventId,
            TypeId = entry.TypeId,
            Title = entry.Title,
            Address = CosmicEventAddressData.FromAddress(entry.Address),
            StartSecond = entry.StartSecond,
            ObservedSecond = entry.ObservedSecond,
            Channels = entry.Channels,
            DangerLevel = entry.DangerLevel,
            Text = entry.Text,
        };
    }

    /// <summary>Пытается восстановить запись журнала.</summary>
    /// <param name="entry">Восстановленная запись или <see langword="null"/>.</param>
    public bool TryToEntry(out CosmicEventLogEntry? entry)
    {
        entry = null;
        if (Address == null || !Address.TryToAddress(out CosmicEventAddress? address) || address == null)
        {
            return false;
        }

        try
        {
            var restored = new CosmicEventLogEntry(
                EventId,
                TypeId,
                Title,
                address,
                StartSecond,
                ObservedSecond,
                Channels,
                DangerLevel,
                Text);
            restored.Validate();
            entry = restored;
            return true;
        }
        catch (ArgumentException)
        {
            entry = null;
            return false;
        }
    }
}

/// <summary>
/// Сохраняемое состояние событий: версии, мировой сид, часы, регион/наблюдатель, журнал и счётчики.
/// </summary>
/// <remarks>
/// <para>
/// Само расписание не хранится: события полностью выводятся из <c>(worldSeed, время, регион)</c>
/// и каталога. Сохраняются только часы, привязка к региону/наблюдателю и журнал, поэтому JSON
/// остаётся компактным, а восстановление детерминированным.
/// </para>
/// <para>
/// Состояние не входит в <c>SimulationSnapshot</c> и не меняет digest/golden: это отдельный слой
/// A-Life, который можно потерять без последствий для физики и экономики.
/// </para>
/// </remarks>
public sealed class CosmicEventState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число записей журнала.</summary>
    public const int MaxLogEntries = CosmicEventLog.MaxEntries;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога.</summary>
    public int ContentVersion { get; set; } = CosmicEventSeeds.ContentVersion;

    /// <summary>Версия правил планировщика.</summary>
    public int RulesetVersion { get; set; } = CosmicEventSeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Игровые часы состояния, секунды.</summary>
    public long ClockSecond { get; set; }

    /// <summary>Регион локальных событий или <see langword="null"/>.</summary>
    public CosmicEventRegionData? Region { get; set; }

    /// <summary>Адрес наблюдателя или <see langword="null"/>.</summary>
    public CosmicEventAddressData? Observer { get; set; }

    /// <summary>Сколько событий было запланировано за всё время.</summary>
    public long PlannedTotal { get; set; }

    /// <summary>Сколько событий наблюдалось за всё время.</summary>
    public long ObservedTotal { get; set; }

    /// <summary>Журнал (старые → новые).</summary>
    public List<CosmicEventLogEntryData> Log { get; set; } = new();

    /// <summary>Создаёт состояние из текущих значений директора.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="clockSecond">Игровые часы.</param>
    /// <param name="region">Регион или <see langword="null"/>.</param>
    /// <param name="observer">Наблюдатель или <see langword="null"/>.</param>
    /// <param name="log">Журнал.</param>
    /// <param name="plannedTotal">Число запланированных событий.</param>
    /// <param name="observedTotal">Число наблюдённых событий.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="log"/> равен <see langword="null"/>.</exception>
    public static CosmicEventState Create(
        ulong worldSeed,
        long clockSecond,
        CosmicEventRegion? region,
        CosmicEventAddress? observer,
        CosmicEventLog log,
        long plannedTotal,
        long observedTotal)
    {
        ArgumentNullException.ThrowIfNull(log);
        var state = new CosmicEventState
        {
            WorldSeed = worldSeed,
            ClockSecond = Math.Max(0L, clockSecond),
            Region = region == null ? null : CosmicEventRegionData.FromRegion(region),
            Observer = observer == null ? null : CosmicEventAddressData.FromAddress(observer),
            PlannedTotal = Math.Max(0L, plannedTotal),
            ObservedTotal = Math.Max(0L, observedTotal),
        };

        CosmicEventLogEntry[] entries = log.CaptureEntries();
        for (int i = 0; i < entries.Length; i++)
        {
            state.Log.Add(CosmicEventLogEntryData.FromEntry(entries[i]));
        }

        return state;
    }

    /// <summary>Возвращает исправленную копию состояния (клампы, отброшенные записи).</summary>
    public CosmicEventState Clamped()
    {
        var result = new CosmicEventState
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion),
            ContentVersion = Math.Max(0, ContentVersion),
            RulesetVersion = Math.Max(0, RulesetVersion),
            WorldSeed = WorldSeed,
            ClockSecond = Math.Max(0L, ClockSecond),
            PlannedTotal = Math.Max(0L, PlannedTotal),
            ObservedTotal = Math.Max(0L, ObservedTotal),
        };

        if (Region != null && Region.TryToRegion(out CosmicEventRegion? region) && region != null)
        {
            result.Region = CosmicEventRegionData.FromRegion(region);
        }

        if (Observer != null && Observer.TryToAddress(out CosmicEventAddress? observer) && observer != null)
        {
            result.Observer = CosmicEventAddressData.FromAddress(observer);
        }

        var seen = new HashSet<ulong>();
        var repaired = new List<CosmicEventLogEntryData>(Math.Min(Log?.Count ?? 0, MaxLogEntries));
        IReadOnlyList<CosmicEventLogEntryData> source = Log
            ?? (IReadOnlyList<CosmicEventLogEntryData>)Array.Empty<CosmicEventLogEntryData>();
        for (int i = 0; i < source.Count; i++)
        {
            CosmicEventLogEntryData? data = source[i];
            if (data == null || !data.TryToEntry(out CosmicEventLogEntry? entry) || entry == null)
            {
                continue;
            }

            if (!seen.Add(entry.EventId))
            {
                continue;
            }

            repaired.Add(CosmicEventLogEntryData.FromEntry(entry));
        }

        while (repaired.Count > MaxLogEntries)
        {
            repaired.RemoveAt(0);
        }

        result.Log = repaired;
        return result;
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(CosmicEventState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки без исправлений.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static CosmicEventState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние космических событий.");
        }

        try
        {
            CosmicEventState? state = JsonConvert.DeserializeObject<CosmicEventState>(json, JsonSettings);
            if (state == null)
            {
                throw new InvalidDataException("Состояние космических событий не содержит данных.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние космических событий повреждено.", ex);
        }
    }

    /// <summary>
    /// Пытается загрузить состояние: пустой/битый JSON даёт пустое состояние и типизированный
    /// статус, а частично испорченные поля — <see cref="CosmicEventStateLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="state">Загруженное (возможно, исправленное) состояние; никогда не <see langword="null"/>.</param>
    public static CosmicEventStateLoadStatus TryLoad(string? json, out CosmicEventState state)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            state = new CosmicEventState();
            return CosmicEventStateLoadStatus.Empty;
        }

        CosmicEventState loaded;
        try
        {
            loaded = FromJson(json);
        }
        catch (InvalidDataException)
        {
            state = new CosmicEventState();
            return CosmicEventStateLoadStatus.Corrupt;
        }

        CosmicEventState clamped = loaded.Clamped();
        state = clamped;
        return string.Equals(ToJson(loaded), ToJson(clamped), StringComparison.Ordinal)
            ? CosmicEventStateLoadStatus.Ok
            : CosmicEventStateLoadStatus.Repaired;
    }
}
