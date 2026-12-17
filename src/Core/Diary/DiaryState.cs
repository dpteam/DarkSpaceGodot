using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Фасад дневника игрока: хранилище, марковская цепь, интересность, рассказчик и сохранение.
/// </summary>
/// <remarks>
/// <para>
/// Phase 0 даёт автономное ядро без UI, сети и снимка мира: игровые системы вызывают
/// <see cref="RecordEvent"/> для автозаписей и <see cref="AddManual"/> для заметок игрока,
/// а панель дневника (следующая фаза) читает <see cref="Store"/> и <see cref="Query"/>.
/// </para>
/// <para>
/// Тон и «болтливость» — настройки дневника; они сохраняются в JSON schema 1 вместе с записями,
/// историей событий, кулдаунами и лимитом автозаписей. Всё детерминировано от мирового сида и
/// игрового времени события.
/// </para>
/// </remarks>
public sealed class DiaryState
{
    /// <summary>Создаёт пустой дневник.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="config">Настройки автозаписи (необязательно).</param>
    /// <param name="capacity">Ёмкость хранилища.</param>
    public DiaryState(ulong worldSeed, DiaryAutoWriterConfig? config = null, int capacity = DiaryStore.DefaultCapacity)
    {
        WorldSeed = worldSeed;
        Store = new DiaryStore(capacity);
        Markov = new DiaryMarkovModel();
        Interest = new DiaryInterestingnessModel();
        Writer = new DiaryAutoWriter(config);
        Narrator = new DiaryNarrator();
    }

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Хранилище записей.</summary>
    public DiaryStore Store { get; private set; }

    /// <summary>Марковская цепь истории событий.</summary>
    public DiaryMarkovModel Markov { get; }

    /// <summary>Модель интересности.</summary>
    public DiaryInterestingnessModel Interest { get; }

    /// <summary>Писатель автозаписей.</summary>
    public DiaryAutoWriter Writer { get; }

    /// <summary>Рассказчик.</summary>
    public DiaryNarrator Narrator { get; }

    /// <summary>Тон дневника.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если тон неизвестен.</exception>
    public DiaryTone Tone
    {
        get => _tone;
        set
        {
            if (!Enum.IsDefined(typeof(DiaryTone), value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Неизвестный тон дневника.");
            }

            _tone = value;
        }
    }

    /// <summary>Болтливость дневника (прокси к настройкам автозаписи).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если значение неизвестно.</exception>
    public DiaryVerbosity Verbosity
    {
        get => Writer.Config.Verbosity;
        set
        {
            if (!Enum.IsDefined(typeof(DiaryVerbosity), value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Неизвестная болтливость дневника.");
            }

            Writer.Config.Verbosity = value;
        }
    }

    private DiaryTone _tone = DiaryTone.DryLog;

    /// <summary>Создаёт пустой дневник с явными настройками.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Настройки автозаписи (необязательно).</param>
    /// <param name="capacity">Ёмкость хранилища.</param>
    public static DiaryState CreateEmpty(
        ulong worldSeed,
        DiaryAutoWriterConfig? config = null,
        int capacity = DiaryStore.DefaultCapacity)
        => new(worldSeed, config, capacity);

    /// <summary>Добавляет ручную заметку игрока.</summary>
    /// <param name="title">Заголовок.</param>
    /// <param name="text">Текст (может быть <see langword="null"/>).</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="importance">Важность.</param>
    /// <param name="mood">Настроение.</param>
    /// <param name="place">Место (может быть <see langword="null"/> — вселенная).</param>
    /// <param name="tags">Теги (необязательно).</param>
    /// <param name="participants">Участники (необязательно).</param>
    /// <param name="screenshotRef">Ссылка на скриншот (необязательно).</param>
    /// <param name="recordingRef">Ссылка на запись (необязательно).</param>
    /// <param name="color">Цветовая метка заметки.</param>
    /// <param name="chapter">Глава/раздел заметки (необязательно).</param>
    /// <param name="pinned">Закрепить ли заметку сразу.</param>
    /// <param name="chatRef">Ссылка на чат (необязательно).</param>
    /// <param name="mediaRef">Ссылка на СМИ (необязательно).</param>
    /// <param name="achievementId">Связанное достижение (необязательно).</param>
    /// <exception cref="ArgumentException">Если заметка не проходит проверку.</exception>
    public DiaryEntry AddManual(
        string title,
        string? text,
        long gameSecond,
        DiaryImportance importance = DiaryImportance.Minor,
        DiaryMood mood = DiaryMood.Neutral,
        DiaryPlace? place = null,
        IEnumerable<string>? tags = null,
        IEnumerable<string>? participants = null,
        string? screenshotRef = null,
        string? recordingRef = null,
        DiaryNoteColor color = DiaryNoteColor.Default,
        string? chapter = null,
        bool pinned = false,
        string? chatRef = null,
        string? mediaRef = null,
        string? achievementId = null)
    {
        ulong id = Store.ReserveId();
        DiaryEntry entry = DiaryEntry.CreateManual(
            id,
            title,
            text,
            gameSecond,
            importance,
            Tone,
            mood,
            place,
            tags,
            participants,
            screenshotRef,
            recordingRef,
            DiarySeeds.For(
                DiarySeeds.Root(WorldSeed),
                DiarySeedPurpose.EntrySeed,
                id,
                gameSecond,
                0),
            color,
            chapter,
            pinned,
            chatRef,
            mediaRef,
            achievementId);
        return Store.Add(entry);
    }

    /// <summary>Изменяет запись (например, заголовок, текст, теги или закрепление).</summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="transform">Преобразование записи.</param>
    public bool Update(ulong id, Func<DiaryEntry, DiaryEntry> transform)
        => Store.Update(id, transform, out _);

    /// <summary>Закрепляет или открепляет запись.</summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="pinned">Новое состояние.</param>
    public bool SetPinned(ulong id, bool pinned) => Store.SetPinned(id, pinned);

    /// <summary>Удаляет запись.</summary>
    /// <param name="id">Идентификатор записи.</param>
    public bool Remove(ulong id) => Store.Remove(id);

    /// <summary>Меняет ёмкость хранилища.</summary>
    /// <param name="capacity">Новая ёмкость.</param>
    public void SetCapacity(int capacity) => Store.SetCapacity(capacity);

    /// <summary>Выбирает записи по условиям.</summary>
    /// <param name="query">Условия выборки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="query"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<DiaryEntry> Query(DiaryQuery query) => Store.Query(query);

    /// <summary>Возвращает статистику дневника.</summary>
    public DiaryStatistics Statistics() => Store.Statistics();

    /// <summary>Ищет записи с полнотекстовым поиском, фильтрами, сортировкой и группировкой.</summary>
    /// <param name="request">Параметры поиска.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public DiarySearchResult Search(DiarySearchRequest request) => DiarySearchEngine.Search(Store, request);

    /// <summary>Собирает детерминированную сводку смены для экспорта.</summary>
    /// <param name="options">Параметры экспорта (необязательно).</param>
    public string ExportSummary(DiaryExportOptions? options = null) => DiaryExport.BuildSummary(this, options);

    /// <summary>
    /// Обрабатывает событие мира: автозапись, дедуп, кулдаун, лимит и оценка интересности.
    /// </summary>
    /// <param name="evt">Событие мира.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="evt"/> равен <see langword="null"/>.</exception>
    public DiaryWriteResult RecordEvent(DiaryEvent evt)
        => Writer.TryWrite(evt, Store, Markov, Interest, Narrator, Tone, WorldSeed);

    /// <summary>Сериализует дневник в JSON schema 1.</summary>
    public string ToJson()
        => DiarySaveState.ToJson(DiarySaveState.Create(WorldSeed, Store, Markov, Writer, Tone));

    /// <summary>
    /// Загружает дневник из JSON; битые данные дают пустой дневник и статус, а исправленные —
    /// <see cref="DiaryLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON (может быть <see langword="null"/>).</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="state">Загруженный дневник; никогда не <see langword="null"/>.</param>
    /// <param name="config">Внешние настройки (включённость, переопределения кулдаунов).
    /// Лимиты и болтливость берутся из сохранения.</param>
    public static DiaryLoadStatus TryLoad(
        string? json,
        ulong worldSeed,
        out DiaryState state,
        DiaryAutoWriterConfig? config = null)
    {
        DiaryLoadStatus status = DiarySaveState.TryLoad(json, out DiarySaveState data);
        var restored = new DiaryAutoWriterConfig
        {
            Enabled = config?.Enabled ?? true,
            Verbosity = data.Verbosity,
            MaxEntriesPerHour = data.MaxEntriesPerHour,
            DedupWindowSeconds = data.DedupWindowSeconds,
            MaxRememberedFingerprints = config?.MaxRememberedFingerprints ?? 128,
            CooldownOverrides = config?.CooldownOverrides,
        };
        state = new DiaryState(worldSeed, restored, data.Capacity)
        {
            Tone = data.Tone,
        };

        var entries = new List<DiaryEntry>(data.Entries.Count);
        for (int i = 0; i < data.Entries.Count; i++)
        {
            DiaryEntryData? entryData = data.Entries[i];
            if (entryData != null && entryData.TryToEntry(out DiaryEntry? entry) && entry != null)
            {
                entries.Add(entry);
            }
        }

        state.Store = DiaryStore.Restore(
            entries,
            data.Capacity,
            data.NextEntryId,
            data.AddedTotal,
            data.DroppedTotal);
        state.Markov.Restore(data.RecentKinds);

        var cooldowns = new List<DiaryCooldown>(data.Cooldowns.Count);
        for (int i = 0; i < data.Cooldowns.Count; i++)
        {
            DiaryCooldownData? cooldown = data.Cooldowns[i];
            if (cooldown != null)
            {
                cooldowns.Add(new DiaryCooldown(cooldown.Kind, cooldown.LastSecond));
            }
        }

        state.Writer.RestoreCooldowns(cooldowns);

        var fingerprints = new List<DiaryRecentFingerprint>(data.RecentFingerprints.Count);
        for (int i = 0; i < data.RecentFingerprints.Count; i++)
        {
            DiaryFingerprintData? fingerprint = data.RecentFingerprints[i];
            if (fingerprint != null)
            {
                fingerprints.Add(new DiaryRecentFingerprint(fingerprint.Fingerprint, fingerprint.Second));
            }
        }

        state.Writer.RestoreRecentFingerprints(fingerprints);
        state.Writer.RestoreWriteSeconds(data.WriteSeconds);
        return status;
    }
}