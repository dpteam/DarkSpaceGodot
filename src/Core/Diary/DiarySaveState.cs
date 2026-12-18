using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace DarkSpace.Core.Diary;

/// <summary>Сохраняемое представление места записи.</summary>
public sealed class DiaryPlaceData
{
    /// <summary>Индекс галактики или −1.</summary>
    public int GalaxyIndex { get; set; } = -1;

    /// <summary>Индекс сектора или −1.</summary>
    public int SectorIndex { get; set; } = -1;

    /// <summary>Индекс системы или −1.</summary>
    public int SystemIndex { get; set; } = -1;

    /// <summary>Индекс планеты или −1.</summary>
    public int PlanetIndex { get; set; } = -1;

    /// <summary>Индекс тела или −1.</summary>
    public int BodyIndex { get; set; } = -1;

    /// <summary>Имя галактики.</summary>
    public string GalaxyName { get; set; } = string.Empty;

    /// <summary>Имя сектора.</summary>
    public string SectorName { get; set; } = string.Empty;

    /// <summary>Имя системы.</summary>
    public string SystemName { get; set; } = string.Empty;

    /// <summary>Имя планеты.</summary>
    public string PlanetName { get; set; } = string.Empty;

    /// <summary>Имя тела.</summary>
    public string BodyName { get; set; } = string.Empty;

    /// <summary>Создаёт DTO из места.</summary>
    /// <param name="place">Место.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="place"/> равен <see langword="null"/>.</exception>
    public static DiaryPlaceData FromPlace(DiaryPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        return new DiaryPlaceData
        {
            GalaxyIndex = place.GalaxyIndex,
            SectorIndex = place.SectorIndex,
            SystemIndex = place.SystemIndex,
            PlanetIndex = place.PlanetIndex,
            BodyIndex = place.BodyIndex,
            GalaxyName = place.GalaxyName,
            SectorName = place.SectorName,
            SystemName = place.SystemName,
            PlanetName = place.PlanetName,
            BodyName = place.BodyName,
        };
    }

    /// <summary>Пытается восстановить место, отклоняя битые индексы и иерархию.</summary>
    /// <param name="place">Восстановленное место или <see langword="null"/>.</param>
    public bool TryToPlace(out DiaryPlace? place)
    {
        place = null;
        try
        {
            place = new DiaryPlace(
                GalaxyIndex,
                SectorIndex,
                SystemIndex,
                PlanetIndex,
                BodyIndex,
                GalaxyName,
                SectorName,
                SystemName,
                PlanetName,
                BodyName);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}

/// <summary>Сохраняемое представление записи дневника.</summary>
public sealed class DiaryEntryData
{
    /// <summary>Идентификатор.</summary>
    public ulong Id { get; set; }

    /// <summary>Вид записи.</summary>
    public DiaryEntryKind Kind { get; set; }

    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Текст.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Теги.</summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>Закрепление.</summary>
    public bool IsPinned { get; set; }

    /// <summary>Цветовая метка ручной заметки.</summary>
    public DiaryNoteColor Color { get; set; }

    /// <summary>Глава/раздел заметки.</summary>
    public string Chapter { get; set; } = string.Empty;

    /// <summary>Важность.</summary>
    public DiaryImportance Importance { get; set; }

    /// <summary>Оценка важности 0…100.</summary>
    public int ImportanceScore { get; set; }

    /// <summary>Тон.</summary>
    public DiaryTone Tone { get; set; }

    /// <summary>Настроение.</summary>
    public DiaryMood Mood { get; set; }

    /// <summary>Игровая секунда.</summary>
    public long GameSecond { get; set; }

    /// <summary>Место.</summary>
    public DiaryPlaceData? Place { get; set; }

    /// <summary>Участники.</summary>
    public List<string> Participants { get; set; } = new();

    /// <summary>Источник.</summary>
    public DiaryEventSource Source { get; set; }

    /// <summary>Идентификатор события мира.</summary>
    public ulong SourceEventId { get; set; }

    /// <summary>Тип события или <see langword="null"/>.</summary>
    public DiaryEventKind? EventKind { get; set; }

    /// <summary>Примечание источника.</summary>
    public string SourceNote { get; set; } = string.Empty;

    /// <summary>Ссылка на скриншот.</summary>
    public string ScreenshotRef { get; set; } = string.Empty;

    /// <summary>Ссылка на запись.</summary>
    public string RecordingRef { get; set; } = string.Empty;

    /// <summary>Ссылка на чат.</summary>
    public string ChatRef { get; set; } = string.Empty;

    /// <summary>Ссылка на СМИ.</summary>
    public string MediaRef { get; set; } = string.Empty;

    /// <summary>Идентификатор связанного достижения.</summary>
    public string AchievementId { get; set; } = string.Empty;

    /// <summary>Интересность 0…1.</summary>
    public double Interest01 { get; set; }

    /// <summary>Отпечаток события.</summary>
    public ulong Fingerprint { get; set; }

    /// <summary>Сид записи.</summary>
    public ulong Seed { get; set; }

    /// <summary>Создаёт DTO из записи.</summary>
    /// <param name="entry">Запись.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public static DiaryEntryData FromEntry(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new DiaryEntryData
        {
            Id = entry.Id,
            Kind = entry.Kind,
            Title = entry.Title,
            Text = entry.Text,
            Tags = new List<string>(entry.Tags),
            IsPinned = entry.IsPinned,
            Color = entry.Color,
            Chapter = entry.Chapter,
            Importance = entry.Importance,
            ImportanceScore = entry.ImportanceScore,
            Tone = entry.Tone,
            Mood = entry.Mood,
            GameSecond = entry.GameSecond,
            Place = DiaryPlaceData.FromPlace(entry.Place ?? DiaryPlace.Empty),
            Participants = new List<string>(entry.Participants),
            Source = entry.Source,
            SourceEventId = entry.SourceEventId,
            EventKind = entry.EventKind,
            SourceNote = entry.SourceNote,
            ScreenshotRef = entry.ScreenshotRef,
            RecordingRef = entry.RecordingRef,
            ChatRef = entry.ChatRef,
            MediaRef = entry.MediaRef,
            AchievementId = entry.AchievementId,
            Interest01 = entry.Interest01,
            Fingerprint = entry.Fingerprint,
            Seed = entry.Seed,
        };
    }

    /// <summary>Пытается восстановить запись, отклоняя битые данные.</summary>
    /// <param name="entry">Восстановленная запись или <see langword="null"/>.</param>
    public bool TryToEntry(out DiaryEntry? entry)
    {
        entry = null;
        if (Place == null || !Place.TryToPlace(out DiaryPlace? place) || place == null)
        {
            return false;
        }

        if (EventKind.HasValue && !Enum.IsDefined(typeof(DiaryEventKind), EventKind.Value))
        {
            return false;
        }

        try
        {
            var restored = new DiaryEntry
            {
                Id = Id,
                Kind = Kind,
                Title = Title ?? string.Empty,
                Text = Text ?? string.Empty,
                Tags = Tags == null ? Array.Empty<string>() : Tags.ToArray(),
                IsPinned = IsPinned,
                Color = Enum.IsDefined(typeof(DiaryNoteColor), Color) ? Color : DiaryNoteColor.Default,
                Chapter = Chapter ?? string.Empty,
                Importance = Importance,
                ImportanceScore = Math.Clamp(ImportanceScore, 0, 100),
                Tone = Tone,
                Mood = Mood,
                GameSecond = Math.Max(0L, GameSecond),
                Place = place,
                Participants = Participants == null ? Array.Empty<string>() : Participants.ToArray(),
                Source = Source,
                SourceEventId = SourceEventId,
                EventKind = EventKind,
                SourceNote = SourceNote ?? string.Empty,
                ScreenshotRef = ScreenshotRef ?? string.Empty,
                RecordingRef = RecordingRef ?? string.Empty,
                ChatRef = ChatRef ?? string.Empty,
                MediaRef = MediaRef ?? string.Empty,
                AchievementId = AchievementId ?? string.Empty,
                Interest01 = double.IsFinite(Interest01) ? Math.Clamp(Interest01, 0.0, 1.0) : 0.0,
                Fingerprint = Fingerprint,
                Seed = Seed,
            };
            DiaryEntry normalized = restored.Normalized();
            normalized.Validate();
            entry = normalized;
            return true;
        }
        catch (ArgumentException)
        {
            entry = null;
            return false;
        }
    }
}

/// <summary>Сохраняемый кулдаун типа события.</summary>
public sealed class DiaryCooldownData
{
    /// <summary>Тип события.</summary>
    public DiaryEventKind Kind { get; set; }

    /// <summary>Игровая секунда последней записи.</summary>
    public long LastSecond { get; set; }
}

/// <summary>Сохраняемый недавний отпечаток события.</summary>
public sealed class DiaryFingerprintData
{
    /// <summary>Отпечаток.</summary>
    public ulong Fingerprint { get; set; }

    /// <summary>Игровая секунда.</summary>
    public long Second { get; set; }
}

/// <summary>
/// Сохраняемое состояние дневника (schema 1): настройки, записи, история событий и антиспам.
/// </summary>
/// <remarks>
/// <para>
/// Состояние не входит в <c>SimulationSnapshot</c> и не меняет golden-снимки: это локальная
/// летопись игрока, которую можно потерять без последствий для физики и экономики. JSON
/// использует camelCase, культуру <see cref="CultureInfo.InvariantCulture"/> и не пишет имена
/// типов .NET.
/// </para>
/// <para>
/// <see cref="Clamped"/> — единственное место исправления данных: он зажимает числа, отбрасывает
/// битые записи и дубли, усекает историю и пересчитывает следующий идентификатор.
/// </para>
/// </remarks>
public sealed class DiarySaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
        ContractResolver = new CamelCasePropertyNamesContractResolver(),
    };

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога тонов и шаблонов.</summary>
    public int ContentVersion { get; set; } = DiarySeeds.ContentVersion;

    /// <summary>Версия правил оценки и автозаписи.</summary>
    public int RulesetVersion { get; set; } = DiarySeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Тон дневника.</summary>
    public DiaryTone Tone { get; set; } = DiaryTone.DryLog;

    /// <summary>Болтливость.</summary>
    public DiaryVerbosity Verbosity { get; set; } = DiaryVerbosity.Normal;

    /// <summary>Ёмкость хранилища.</summary>
    public int Capacity { get; set; } = DiaryStore.DefaultCapacity;

    /// <summary>Следующий идентификатор записи.</summary>
    public ulong NextEntryId { get; set; } = 1UL;

    /// <summary>Сколько записей добавлено за всё время.</summary>
    public long AddedTotal { get; set; }

    /// <summary>Сколько записей вытеснено ротацией.</summary>
    public long DroppedTotal { get; set; }

    /// <summary>Максимум автозаписей за час (0 — без лимита).</summary>
    public int MaxEntriesPerHour { get; set; } = 6;

    /// <summary>Окно дедупа, секунды.</summary>
    public long DedupWindowSeconds { get; set; } = 21_600L;

    /// <summary>Записи (старые → новые).</summary>
    public List<DiaryEntryData> Entries { get; set; } = new();

    /// <summary>История типов событий для марковской цепи.</summary>
    public List<DiaryEventKind> RecentKinds { get; set; } = new();

    /// <summary>Кулдауны типов событий.</summary>
    public List<DiaryCooldownData> Cooldowns { get; set; } = new();

    /// <summary>Недавние отпечатки событий.</summary>
    public List<DiaryFingerprintData> RecentFingerprints { get; set; } = new();

    /// <summary>Игровые секунды автозаписей для скользящего лимита.</summary>
    public List<long> WriteSeconds { get; set; } = new();

    /// <summary>Создаёт снимок из хранилища, цепи, писателя и тона.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="store">Хранилище.</param>
    /// <param name="model">Марковская цепь.</param>
    /// <param name="writer">Писатель автозаписей.</param>
    /// <param name="tone">Тон.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static DiarySaveState Create(
        ulong worldSeed,
        DiaryStore store,
        DiaryMarkovModel model,
        DiaryAutoWriter writer,
        DiaryTone tone)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(writer);

        var state = new DiarySaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            ContentVersion = DiarySeeds.ContentVersion,
            RulesetVersion = DiarySeeds.RulesetVersion,
            WorldSeed = worldSeed,
            Tone = tone,
            Verbosity = writer.Config.Verbosity,
            Capacity = store.Capacity,
            NextEntryId = store.NextId,
            AddedTotal = store.AddedTotal,
            DroppedTotal = store.DroppedTotal,
            MaxEntriesPerHour = writer.Config.MaxEntriesPerHour,
            DedupWindowSeconds = writer.Config.DedupWindowSeconds,
        };

        IReadOnlyList<DiaryEntry> entries = store.CaptureEntries();
        for (int i = 0; i < entries.Count; i++)
        {
            state.Entries.Add(DiaryEntryData.FromEntry(entries[i]));
        }

        IReadOnlyList<DiaryEventKind> history = model.History;
        for (int i = 0; i < history.Count; i++)
        {
            state.RecentKinds.Add(history[i]);
        }

        IReadOnlyList<DiaryCooldown> cooldowns = writer.CaptureCooldowns();
        for (int i = 0; i < cooldowns.Count; i++)
        {
            state.Cooldowns.Add(new DiaryCooldownData
            {
                Kind = cooldowns[i].Kind,
                LastSecond = cooldowns[i].LastSecond,
            });
        }

        IReadOnlyList<DiaryRecentFingerprint> fingerprints = writer.CaptureRecentFingerprints();
        for (int i = 0; i < fingerprints.Count; i++)
        {
            state.RecentFingerprints.Add(new DiaryFingerprintData
            {
                Fingerprint = fingerprints[i].Fingerprint,
                Second = fingerprints[i].Second,
            });
        }

        IReadOnlyList<long> writeSeconds = writer.CaptureWriteSeconds();
        for (int i = 0; i < writeSeconds.Count; i++)
        {
            state.WriteSeconds.Add(writeSeconds[i]);
        }

        return state;
    }

    /// <summary>Возвращает исправленную копию состояния (клампы, отброшенные записи и дубли).</summary>
    public DiarySaveState Clamped()
    {
        int capacity = Math.Clamp(Capacity, DiaryStore.MinCapacity, DiaryStore.MaxCapacity);
        var result = new DiarySaveState
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion),
            ContentVersion = Math.Max(0, ContentVersion),
            RulesetVersion = Math.Max(0, RulesetVersion),
            WorldSeed = WorldSeed,
            Tone = Enum.IsDefined(typeof(DiaryTone), Tone) ? Tone : DiaryTone.DryLog,
            Verbosity = Enum.IsDefined(typeof(DiaryVerbosity), Verbosity) ? Verbosity : DiaryVerbosity.Normal,
            Capacity = capacity,
            AddedTotal = Math.Max(0L, AddedTotal),
            DroppedTotal = Math.Max(0L, DroppedTotal),
            MaxEntriesPerHour = Math.Clamp(MaxEntriesPerHour, 0, 240),
            DedupWindowSeconds = Math.Clamp(DedupWindowSeconds, 0L, 90L * 86_400L),
        };

        var seenIds = new HashSet<ulong>();
        var entries = new List<DiaryEntry>(Math.Min(capacity, 64));
        IReadOnlyList<DiaryEntryData> source = Entries ?? (IReadOnlyList<DiaryEntryData>)Array.Empty<DiaryEntryData>();
        ulong maxId = 0UL;
        for (int i = 0; i < source.Count; i++)
        {
            DiaryEntryData? data = source[i];
            if (data == null || !data.TryToEntry(out DiaryEntry? entry) || entry == null || entry.Id == 0UL || !seenIds.Add(entry.Id))
            {
                continue;
            }

            entries.Add(entry);
            if (entry.Id > maxId)
            {
                maxId = entry.Id;
            }
        }

        TrimEntries(entries, capacity);
        for (int i = 0; i < entries.Count; i++)
        {
            result.Entries.Add(DiaryEntryData.FromEntry(entries[i]));
        }

        result.NextEntryId = Math.Max(Math.Max(1UL, NextEntryId), maxId == ulong.MaxValue ? 1UL : maxId + 1UL);

        IReadOnlyList<DiaryEventKind> kinds = RecentKinds ?? (IReadOnlyList<DiaryEventKind>)Array.Empty<DiaryEventKind>();
        for (int i = 0; i < kinds.Count && result.RecentKinds.Count < DiaryMarkovModel.MaxHistory; i++)
        {
            if (Enum.IsDefined(typeof(DiaryEventKind), kinds[i]))
            {
                result.RecentKinds.Add(kinds[i]);
            }
        }

        var seenKinds = new HashSet<DiaryEventKind>();
        IReadOnlyList<DiaryCooldownData> cooldowns = Cooldowns ?? (IReadOnlyList<DiaryCooldownData>)Array.Empty<DiaryCooldownData>();
        for (int i = 0; i < cooldowns.Count; i++)
        {
            DiaryCooldownData? data = cooldowns[i];
            if (data == null || !Enum.IsDefined(typeof(DiaryEventKind), data.Kind) || !seenKinds.Add(data.Kind))
            {
                continue;
            }

            result.Cooldowns.Add(new DiaryCooldownData
            {
                Kind = data.Kind,
                LastSecond = Math.Max(0L, data.LastSecond),
            });
        }

        var seenFingerprints = new HashSet<ulong>();
        int fingerprintLimit = 128;
        IReadOnlyList<DiaryFingerprintData> fingerprints = RecentFingerprints
            ?? (IReadOnlyList<DiaryFingerprintData>)Array.Empty<DiaryFingerprintData>();
        for (int i = 0; i < fingerprints.Count && result.RecentFingerprints.Count < fingerprintLimit; i++)
        {
            DiaryFingerprintData? data = fingerprints[i];
            if (data == null || data.Fingerprint == 0UL || !seenFingerprints.Add(data.Fingerprint))
            {
                continue;
            }

            result.RecentFingerprints.Add(new DiaryFingerprintData
            {
                Fingerprint = data.Fingerprint,
                Second = Math.Max(0L, data.Second),
            });
        }

        IReadOnlyList<long> writeSeconds = WriteSeconds ?? (IReadOnlyList<long>)Array.Empty<long>();
        for (int i = 0; i < writeSeconds.Count && result.WriteSeconds.Count < 64; i++)
        {
            result.WriteSeconds.Add(Math.Max(0L, writeSeconds[i]));
        }

        return result;
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(DiarySaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки без исправлений.</summary>
    /// <param name="json">JSON.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст или повреждён.</exception>
    public static DiarySaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние дневника.");
        }

        try
        {
            DiarySaveState? state = JsonConvert.DeserializeObject<DiarySaveState>(json, JsonSettings);
            if (state == null)
            {
                throw new InvalidDataException("Состояние дневника не содержит данных.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние дневника повреждено.", ex);
        }
    }

    /// <summary>
    /// Пытается загрузить состояние: пустой/битый JSON даёт пустое состояние и статус,
    /// а частично испорченные поля — <see cref="DiaryLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON (может быть <see langword="null"/>).</param>
    /// <param name="state">Загруженное состояние; никогда не <see langword="null"/>.</param>
    public static DiaryLoadStatus TryLoad(string? json, out DiarySaveState state)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            state = new DiarySaveState();
            return DiaryLoadStatus.Empty;
        }

        DiarySaveState loaded;
        try
        {
            loaded = FromJson(json);
        }
        catch (InvalidDataException)
        {
            state = new DiarySaveState();
            return DiaryLoadStatus.Corrupt;
        }

        DiarySaveState clamped = loaded.Clamped();
        state = clamped;
        return string.Equals(ToJson(loaded), ToJson(clamped), StringComparison.Ordinal)
            ? DiaryLoadStatus.Ok
            : DiaryLoadStatus.Repaired;
    }

    private static void TrimEntries(List<DiaryEntry> entries, int capacity)
    {
        while (entries.Count > capacity)
        {
            int victim = 0;
            for (int i = 1; i < entries.Count; i++)
            {
                if (IsMoreExpendable(entries[i], entries[victim]))
                {
                    victim = i;
                }
            }

            entries.RemoveAt(victim);
        }
    }

    private static bool IsMoreExpendable(DiaryEntry candidate, DiaryEntry current)
    {
        if (candidate.IsPinned != current.IsPinned)
        {
            return !candidate.IsPinned;
        }

        if (candidate.GameSecond != current.GameSecond)
        {
            return candidate.GameSecond < current.GameSecond;
        }

        return candidate.Id < current.Id;
    }
}