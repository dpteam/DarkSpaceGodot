using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Сохраняемое состояние наблюдений за небом: журнал увиденных событий и счётчики.
/// </summary>
/// <remarks>
/// <para>
/// Сериализуется в JSON инвариантной культуры. Хранит только целочисленные/строковые/enum-поля;
/// производные свойства не сохраняются. Сами события не хранятся: они полностью выводятся из
/// <c>(worldSeed, система, планета, время)</c>, а состояние нужно лишь для журнала и счётчиков.
/// </para>
/// <para>
/// Состояние не входит в <c>SimulationSnapshot</c> и не меняет digest/golden: это отдельный
/// презентационный слой, который можно потерять без последствий для мира.
/// </para>
/// </remarks>
public sealed class SkyEventState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число записей журнала наблюдений.</summary>
    public const int MaxJournalEntries = 64;

    /// <summary>Максимальная длина текстового поля записи.</summary>
    public const int MaxTextLength = 160;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога событий неба.</summary>
    public int ContentVersion { get; set; } = SkyEventSeeds.ContentVersion;

    /// <summary>Версия правил планировщика.</summary>
    public int RulesetVersion { get; set; } = SkyEventSeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс планеты (−1, если наблюдений с поверхности ещё не было).</summary>
    public int BodyIndex { get; set; } = -1;

    /// <summary>Сид планеты, для которой ведётся журнал.</summary>
    public ulong PlanetSeed { get; set; }

    /// <summary>Сколько событий наблюдалось всего.</summary>
    public long ObservedCount { get; set; }

    /// <summary>Игровая секунда последнего наблюдения.</summary>
    public double LastObservedSecond { get; set; }

    /// <summary>Идентификатор типа последнего наблюдённого события.</summary>
    public string LastObservedTypeId { get; set; } = string.Empty;

    /// <summary>Журнал наблюдений (старые → новые, не более <see cref="MaxJournalEntries"/>).</summary>
    public List<JournalEntryData> Journal { get; set; } = new();

    /// <summary>Создаёт пустое состояние для контекста планеты.</summary>
    /// <param name="context">Контекст планеты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public static SkyEventState Create(SkyEventPlanetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new SkyEventState
        {
            WorldSeed = context.WorldSeed,
            GalaxyIndex = context.GalaxyIndex,
            SystemIndex = context.SystemIndex,
            BodyIndex = context.BodyIndex,
            PlanetSeed = context.PlanetSeed,
        };
    }

    /// <summary>
    /// Записывает наблюдённое событие в журнал и счётчики (повторный вызов для того же события
    /// ничего не меняет).
    /// </summary>
    /// <param name="instance">Событие неба.</param>
    /// <returns><see langword="true"/>, если событие добавлено впервые.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public bool Record(SkyEventInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        Journal ??= new List<JournalEntryData>();
        for (int i = 0; i < Journal.Count; i++)
        {
            if (Journal[i].EventId == instance.Id && Journal[i].EventId != 0UL)
            {
                return false;
            }
        }

        Journal.Add(new JournalEntryData
        {
            EventId = instance.Id,
            TypeId = Trim(instance.TypeId),
            Title = Trim(instance.Title),
            Second = instance.StartSeconds,
            AzimuthDeg = instance.AzimuthDeg,
            AltitudeDeg = instance.AltitudeDeg,
            DangerLevel = Math.Clamp(instance.DangerLevel, 0, 3),
        });
        while (Journal.Count > MaxJournalEntries)
        {
            Journal.RemoveAt(0);
        }

        ObservedCount = Math.Max(0L, ObservedCount) + 1L;
        LastObservedSecond = instance.StartSeconds;
        LastObservedTypeId = Trim(instance.TypeId);
        return true;
    }

    /// <summary>Очищает журнал и счётчики, сохраняя привязку к планете.</summary>
    public void ClearJournal()
    {
        Journal ??= new List<JournalEntryData>();
        Journal.Clear();
        ObservedCount = 0L;
        LastObservedSecond = 0.0;
        LastObservedTypeId = string.Empty;
    }

    /// <summary>Возвращает исправленную копию состояния (клампы, отброшенные записи).</summary>
    public SkyEventState Clamped()
    {
        var result = new SkyEventState
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion),
            ContentVersion = Math.Max(0, ContentVersion),
            RulesetVersion = Math.Max(0, RulesetVersion),
            WorldSeed = WorldSeed,
            GalaxyIndex = Math.Clamp(GalaxyIndex, 0, 255),
            SystemIndex = Math.Max(0, SystemIndex),
            BodyIndex = BodyIndex < -1 ? -1 : BodyIndex,
            PlanetSeed = PlanetSeed,
            ObservedCount = Math.Max(0L, ObservedCount),
            LastObservedSecond = double.IsFinite(LastObservedSecond) ? Math.Max(0.0, LastObservedSecond) : 0.0,
            LastObservedTypeId = Trim(LastObservedTypeId),
        };

        var seen = new HashSet<ulong>();
        var repaired = new List<JournalEntryData>(Math.Min(Journal?.Count ?? 0, MaxJournalEntries));
        IReadOnlyList<JournalEntryData> source = Journal ?? (IReadOnlyList<JournalEntryData>)Array.Empty<JournalEntryData>();
        for (int i = 0; i < source.Count; i++)
        {
            JournalEntryData? entry = source[i];
            if (entry is null || string.IsNullOrWhiteSpace(entry.TypeId) || !double.IsFinite(entry.Second))
            {
                continue;
            }

            if (entry.EventId != 0UL && !seen.Add(entry.EventId))
            {
                continue;
            }

            repaired.Add(new JournalEntryData
            {
                EventId = entry.EventId,
                TypeId = Trim(entry.TypeId),
                Title = Trim(entry.Title),
                Second = Math.Max(0.0, entry.Second),
                AzimuthDeg = NormalizeAzimuth(entry.AzimuthDeg),
                AltitudeDeg = double.IsFinite(entry.AltitudeDeg) ? Math.Clamp(entry.AltitudeDeg, 0.0, 90.0) : 0.0,
                DangerLevel = Math.Clamp(entry.DangerLevel, 0, 3),
            });
        }

        while (repaired.Count > MaxJournalEntries)
        {
            repaired.RemoveAt(0);
        }

        result.Journal = repaired;
        return result;
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку.</summary>
    /// <param name="state">Состояние наблюдений.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SkyEventState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки без исправлений.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static SkyEventState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние событий неба.");
        }

        try
        {
            SkyEventState? state = JsonConvert.DeserializeObject<SkyEventState>(json, JsonSettings);
            if (state is null)
            {
                throw new InvalidDataException("Состояние событий неба не содержит данных.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние событий неба повреждено.", ex);
        }
    }

    /// <summary>
    /// Пытается загрузить состояние: пустой/битый JSON даёт пустое состояние и типизированный
    /// статус, а частично испорченные поля — <see cref="SkyEventStateLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="state">Загруженное (возможно, исправленное) состояние; никогда не <see langword="null"/>.</param>
    public static SkyEventStateLoadStatus TryLoad(string? json, out SkyEventState state)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            state = new SkyEventState();
            return SkyEventStateLoadStatus.Empty;
        }

        SkyEventState loaded;
        try
        {
            loaded = FromJson(json);
        }
        catch (InvalidDataException)
        {
            state = new SkyEventState();
            return SkyEventStateLoadStatus.Corrupt;
        }

        SkyEventState clamped = loaded.Clamped();
        state = clamped;
        return string.Equals(ToJson(loaded), ToJson(clamped), StringComparison.Ordinal)
            ? SkyEventStateLoadStatus.Ok
            : SkyEventStateLoadStatus.Repaired;
    }

    private static string Trim(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= MaxTextLength ? trimmed : trimmed.Substring(0, MaxTextLength);
    }

    private static double NormalizeAzimuth(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        double normalized = value % 360.0;
        return normalized < 0.0 ? normalized + 360.0 : normalized;
    }

    /// <summary>Запись журнала наблюдений.</summary>
    public sealed class JournalEntryData
    {
        /// <summary>Идентификатор события.</summary>
        public ulong EventId { get; set; }

        /// <summary>Идентификатор типа события.</summary>
        public string TypeId { get; set; } = string.Empty;

        /// <summary>Название события.</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>Игровая секунда начала события.</summary>
        public double Second { get; set; }

        /// <summary>Азимут, градусы.</summary>
        public double AzimuthDeg { get; set; }

        /// <summary>Высота над горизонтом, градусы.</summary>
        public double AltitudeDeg { get; set; }

        /// <summary>Уровень опасности 0..3.</summary>
        public int DangerLevel { get; set; }
    }
}