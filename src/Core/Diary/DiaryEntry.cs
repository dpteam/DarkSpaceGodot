using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Запись дневника: ручная заметка игрока или автозапись о событии мира.
/// </summary>
/// <remarks>
/// <para>
/// Запись неизменяема: редактирование выполняется через <c>with</c>-выражение и
/// <see cref="DiaryStore.Update"/>; хранилище при каждом добавлении и изменении вызывает
/// <see cref="Normalized"/> и <see cref="Validate"/>, поэтому в дневнике не бывает пустых
/// заголовков, дублей тегов и переполненных списков.
/// </para>
/// <para>
/// Запись не входит в снимок мира, не влияет на физику/экономику и не требует движка:
/// это локальная летопись игрока, которую можно потерять без последствий для симуляции.
/// </para>
/// </remarks>
public sealed record DiaryEntry
{
    /// <summary>Максимальная длина заголовка, символы.</summary>
    public const int MaxTitleLength = 120;

    /// <summary>Максимальная длина текста, символы.</summary>
    public const int MaxTextLength = 4_000;

    /// <summary>Максимальное число тегов.</summary>
    public const int MaxTags = 8;

    /// <summary>Максимальная длина тега, символы.</summary>
    public const int MaxTagLength = 24;

    /// <summary>Максимальное число участников.</summary>
    public const int MaxParticipants = 8;

    /// <summary>Максимальная длина имени участника, символы.</summary>
    public const int MaxParticipantLength = 48;

    /// <summary>Максимальная длина примечания к источнику, символы.</summary>
    public const int MaxSourceNoteLength = 160;

    /// <summary>Максимальная длина ссылки на скриншот или запись, символы.</summary>
    public const int MaxLinkLength = 160;

    /// <summary>Максимальная длина названия главы ручной заметки, символы.</summary>
    public const int MaxChapterLength = 40;

    /// <summary>Максимальная длина ссылки на достижение, символы.</summary>
    public const int MaxAchievementIdLength = 80;

    /// <summary>Идентификатор записи (уникален внутри дневника, начинается с 1).</summary>
    public required ulong Id { get; init; }

    /// <summary>Происхождение записи.</summary>
    public required DiaryEntryKind Kind { get; init; }

    /// <summary>Заголовок.</summary>
    public required string Title { get; init; }

    /// <summary>Текст записи (может быть пустым у ручной заметки-заголовка).</summary>
    public required string Text { get; init; }

    /// <summary>Теги для поиска и фильтров (без дублей, нижний регистр).</summary>
    public required IReadOnlyList<string> Tags { get; init; }

    /// <summary>Закреплена ли запись (закреплённые не вытесняются ротацией).</summary>
    public required bool IsPinned { get; init; }

    /// <summary>Цветовая метка ручной заметки (для авто — <see cref="DiaryNoteColor.Default"/>).</summary>
    public DiaryNoteColor Color { get; init; } = DiaryNoteColor.Default;

    /// <summary>Глава или раздел заметки (пустая строка — без главы).</summary>
    public string Chapter { get; init; } = string.Empty;

    /// <summary>Крупная шкала важности.</summary>
    public required DiaryImportance Importance { get; init; }

    /// <summary>Точная важность 0…100.</summary>
    public required int ImportanceScore { get; init; }

    /// <summary>Тон, которым запись написана.</summary>
    public required DiaryTone Tone { get; init; }

    /// <summary>Настроение записи.</summary>
    public required DiaryMood Mood { get; init; }

    /// <summary>Игровая секунда события или заметки.</summary>
    public required long GameSecond { get; init; }

    /// <summary>Место события.</summary>
    public required DiaryPlace Place { get; init; }

    /// <summary>Участники события (имена NPC, питомцев, кораблей).</summary>
    public required IReadOnlyList<string> Participants { get; init; }

    /// <summary>Источник события.</summary>
    public required DiaryEventSource Source { get; init; }

    /// <summary>Идентификатор события мира (0 — нет).</summary>
    public required ulong SourceEventId { get; init; }

    /// <summary>Тип события мира для автозаписей или <see langword="null"/> для ручных.</summary>
    public required DiaryEventKind? EventKind { get; init; }

    /// <summary>Примечание к источнику (например, «контракт #12», «СМИ: Вестник»).</summary>
    public required string SourceNote { get; init; }

    /// <summary>Ссылка на скриншот в локальном хранилище (пустая — нет).</summary>
    public required string ScreenshotRef { get; init; }

    /// <summary>Ссылка на запись или клип в локальном хранилище (пустая — нет).</summary>
    public required string RecordingRef { get; init; }

    /// <summary>Ссылка на сообщение чата или диалог (пустая — нет).</summary>
    public string ChatRef { get; init; } = string.Empty;

    /// <summary>Ссылка на публикацию СМИ или новость (пустая — нет).</summary>
    public string MediaRef { get; init; } = string.Empty;

    /// <summary>Идентификатор связанного достижения (пустая строка — нет).</summary>
    public string AchievementId { get; init; } = string.Empty;

    /// <summary>Оценка интересности 0…1 (для автозаписей; у ручных обычно 1).</summary>
    public required double Interest01 { get; init; }

    /// <summary>Отпечаток события для дедупа (0 — ручная запись).</summary>
    public required ulong Fingerprint { get; init; }

    /// <summary>Сид записи для последующих фаз (экспорт, скриншоты, озвучка).</summary>
    public required ulong Seed { get; init; }

    /// <summary>Создаёт ручную заметку с проверенными значениями по умолчанию.</summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="title">Заголовок.</param>
    /// <param name="text">Текст (может быть <see langword="null"/>).</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="importance">Важность.</param>
    /// <param name="tone">Тон.</param>
    /// <param name="mood">Настроение.</param>
    /// <param name="place">Место или <see langword="null"/> (вселенная).</param>
    /// <param name="tags">Теги (необязательно).</param>
    /// <param name="participants">Участники (необязательно).</param>
    /// <param name="screenshotRef">Ссылка на скриншот (необязательно).</param>
    /// <param name="recordingRef">Ссылка на запись (необязательно).</param>
    /// <param name="seed">Сид записи (0 — будет вычислен хранилищем).</param>
    /// <param name="color">Цветовая метка заметки.</param>
    /// <param name="chapter">Глава/раздел заметки (необязательно).</param>
    /// <param name="pinned">Закрепить ли заметку сразу.</param>
    /// <param name="chatRef">Ссылка на чат (необязательно).</param>
    /// <param name="mediaRef">Ссылка на СМИ (необязательно).</param>
    /// <param name="achievementId">Связанное достижение (необязательно).</param>
    public static DiaryEntry CreateManual(
        ulong id,
        string title,
        string? text,
        long gameSecond,
        DiaryImportance importance = DiaryImportance.Minor,
        DiaryTone tone = DiaryTone.DryLog,
        DiaryMood mood = DiaryMood.Neutral,
        DiaryPlace? place = null,
        IEnumerable<string>? tags = null,
        IEnumerable<string>? participants = null,
        string? screenshotRef = null,
        string? recordingRef = null,
        ulong seed = 0,
        DiaryNoteColor color = DiaryNoteColor.Default,
        string? chapter = null,
        bool pinned = false,
        string? chatRef = null,
        string? mediaRef = null,
        string? achievementId = null)
    {
        return new DiaryEntry
        {
            Id = id,
            Kind = DiaryEntryKind.Manual,
            Title = title ?? string.Empty,
            Text = text ?? string.Empty,
            Tags = NormalizeList(tags, MaxTags, MaxTagLength),
            IsPinned = pinned,
            Color = color,
            Chapter = chapter ?? string.Empty,
            Importance = importance,
            ImportanceScore = ImportanceToScore(importance),
            Tone = tone,
            Mood = mood,
            GameSecond = gameSecond,
            Place = place ?? DiaryPlace.Empty,
            Participants = NormalizeList(participants, MaxParticipants, MaxParticipantLength),
            Source = DiaryEventSource.Manual,
            SourceEventId = 0,
            EventKind = null,
            SourceNote = string.Empty,
            ScreenshotRef = screenshotRef ?? string.Empty,
            RecordingRef = recordingRef ?? string.Empty,
            ChatRef = chatRef ?? string.Empty,
            MediaRef = mediaRef ?? string.Empty,
            AchievementId = achievementId ?? string.Empty,
            Interest01 = 1.0,
            Fingerprint = 0UL,
            Seed = seed,
        };
    }

    /// <summary>Возвращает оценку важности 0…100 по крупной шкале.</summary>
    /// <param name="importance">Важность.</param>
    public static int ImportanceToScore(DiaryImportance importance) => importance switch
    {
        DiaryImportance.Trivial => 10,
        DiaryImportance.Minor => 30,
        DiaryImportance.Notable => 55,
        DiaryImportance.Major => 78,
        DiaryImportance.Historic => 95,
        _ => 30,
    };

    /// <summary>Возвращает крупную шкалу важности по оценке 0…100.</summary>
    /// <param name="score">Оценка важности.</param>
    public static DiaryImportance ScoreToImportance(int score) => score switch
    {
        >= 90 => DiaryImportance.Historic,
        >= 70 => DiaryImportance.Major,
        >= 45 => DiaryImportance.Notable,
        >= 20 => DiaryImportance.Minor,
        _ => DiaryImportance.Trivial,
    };

    /// <summary>Нормализует строку: убирает управляющие символы, схлопывает пробелы, режет длину.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    public static string NormalizeText(string? value, int maxLength)
        => DiarySafety.Sanitize(value, maxLength);

    /// <summary>Нормализует список строк: чистит, убирает пустые и дубли, ограничивает количество.</summary>
    /// <param name="values">Исходные значения (может быть <see langword="null"/>).</param>
    /// <param name="maxCount">Максимальное число элементов.</param>
    /// <param name="maxLength">Максимальная длина элемента.</param>
    public static IReadOnlyList<string> NormalizeList(IEnumerable<string>? values, int maxCount, int maxLength)
    {
        if (values == null)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>(Math.Min(maxCount, 4));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string? value in values)
        {
            if (result.Count >= maxCount)
            {
                break;
            }

            string cleaned = DiarySafety.Sanitize(value, maxLength);
            if (cleaned.Length == 0 || !seen.Add(cleaned))
            {
                continue;
            }

            result.Add(cleaned);
        }

        return result.Count == 0 ? Array.Empty<string>() : result.ToArray();
    }

    /// <summary>Возвращает нормализованную копию записи.</summary>
    /// <remarks>Теги приводятся к нижнему регистру: фильтры и поиск не зависят от набора.</remarks>
    public DiaryEntry Normalized()
    {
        IReadOnlyList<string> rawTags = NormalizeList(Tags, MaxTags, MaxTagLength);
        var tags = new string[rawTags.Count];
        for (int i = 0; i < rawTags.Count; i++)
        {
            tags[i] = rawTags[i].ToLowerInvariant();
        }

        return this with
        {
            Title = DiarySafety.Sanitize(Title, MaxTitleLength),
            Text = DiarySafety.Sanitize(Text, MaxTextLength),
            Tags = tags,
            Chapter = DiarySafety.Sanitize(Chapter, MaxChapterLength),
            Participants = NormalizeList(Participants, MaxParticipants, MaxParticipantLength),
            SourceNote = DiarySafety.Sanitize(SourceNote, MaxSourceNoteLength),
            ScreenshotRef = DiarySafety.Sanitize(ScreenshotRef, MaxLinkLength),
            RecordingRef = DiarySafety.Sanitize(RecordingRef, MaxLinkLength),
            ChatRef = DiarySafety.Sanitize(ChatRef, MaxLinkLength),
            MediaRef = DiarySafety.Sanitize(MediaRef, MaxLinkLength),
            AchievementId = DiarySafety.Sanitize(AchievementId, MaxAchievementIdLength),
            GameSecond = Math.Max(0L, GameSecond),
            ImportanceScore = Math.Clamp(ImportanceScore, 0, 100),
            Interest01 = double.IsFinite(Interest01) ? Math.Clamp(Interest01, 0.0, 1.0) : 0.0,
            Place = Place ?? DiaryPlace.Empty,
        };
    }

    /// <summary>Проверяет инварианты записи.</summary>
    /// <exception cref="ArgumentException">Если заголовок пуст или списки переполнены.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числа или перечисления вне диапазона.</exception>
    public void Validate()
    {
        if (Id == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Id), Id, "Идентификатор записи должен быть больше нуля.");
        }

        if (!Enum.IsDefined(typeof(DiaryEntryKind), Kind))
        {
            throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Неизвестный вид записи.");
        }

        if (!Enum.IsDefined(typeof(DiaryImportance), Importance)
            || !Enum.IsDefined(typeof(DiaryTone), Tone)
            || !Enum.IsDefined(typeof(DiaryMood), Mood)
            || !Enum.IsDefined(typeof(DiaryEventSource), Source))
        {
            throw new ArgumentOutOfRangeException(nameof(Importance), Importance, "Неизвестная важность, тон, настроение или источник.");
        }

        if (!Enum.IsDefined(typeof(DiaryNoteColor), Color))
        {
            throw new ArgumentOutOfRangeException(nameof(Color), Color, "Неизвестный цвет заметки.");
        }

        if (EventKind.HasValue && !Enum.IsDefined(typeof(DiaryEventKind), EventKind.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(EventKind), EventKind, "Неизвестный тип события.");
        }

        if (string.IsNullOrWhiteSpace(Title))
        {
            throw new ArgumentException("Заголовок записи не может быть пустым.", nameof(Title));
        }

        RequireText(Title, MaxTitleLength, nameof(Title), "Заголовок");
        RequireText(Text, MaxTextLength, nameof(Text), "Текст");
        RequireText(SourceNote, MaxSourceNoteLength, nameof(SourceNote), "Примечание источника");
        RequireText(Chapter, MaxChapterLength, nameof(Chapter), "Глава");
        RequireText(ScreenshotRef, MaxLinkLength, nameof(ScreenshotRef), "Ссылка на скриншот");
        RequireText(RecordingRef, MaxLinkLength, nameof(RecordingRef), "Ссылка на запись");
        RequireText(ChatRef, MaxLinkLength, nameof(ChatRef), "Ссылка на чат");
        RequireText(MediaRef, MaxLinkLength, nameof(MediaRef), "Ссылка на СМИ");
        RequireText(AchievementId, MaxAchievementIdLength, nameof(AchievementId), "Ссылка на достижение");

        if (Tags == null || Tags.Count > MaxTags)
        {
            throw new ArgumentException($"Число тегов не должно превышать {MaxTags}.", nameof(Tags));
        }

        for (int i = 0; i < Tags.Count; i++)
        {
            RequireText(Tags[i], MaxTagLength, nameof(Tags), "Тег");
        }

        if (Participants == null || Participants.Count > MaxParticipants)
        {
            throw new ArgumentException($"Число участников не должно превышать {MaxParticipants}.", nameof(Participants));
        }

        for (int i = 0; i < Participants.Count; i++)
        {
            RequireText(Participants[i], MaxParticipantLength, nameof(Participants), "Имя участника");
        }

        if (GameSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(GameSecond), GameSecond, "Игровая секунда не может быть отрицательной.");
        }

        if (ImportanceScore is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(ImportanceScore), ImportanceScore, "Оценка важности должна быть 0..100.");
        }

        if (!double.IsFinite(Interest01) || Interest01 is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(Interest01), Interest01, "Интересность должна быть 0..1.");
        }
    }

    /// <summary>Возвращает true, если запись содержит тег (без учёта регистра).</summary>
    /// <param name="tag">Тег.</param>
    public bool HasTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        string wanted = tag.Trim();
        for (int i = 0; i < Tags.Count; i++)
        {
            if (string.Equals(Tags[i], wanted, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает true, если запись содержит участника (без учёта регистра).</summary>
    /// <param name="participant">Имя участника.</param>
    public bool HasParticipant(string? participant)
    {
        if (string.IsNullOrWhiteSpace(participant))
        {
            return false;
        }

        string wanted = participant.Trim();
        for (int i = 0; i < Participants.Count; i++)
        {
            if (string.Equals(Participants[i], wanted, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Строка для поиска: заголовок, текст, теги, участники и место.</summary>
    public string SearchText()
    {
        var parts = new System.Text.StringBuilder(64 + Text.Length);
        parts.Append(Title).Append('\n');
        parts.Append(Text).Append('\n');
        parts.Append(Chapter).Append('\n');
        for (int i = 0; i < Tags.Count; i++)
        {
            parts.Append(Tags[i]).Append(' ');
        }

        if (SourceNote.Length > 0)
        {
            parts.Append(SourceNote).Append(' ');
        }

        for (int i = 0; i < Participants.Count; i++)
        {
            parts.Append(Participants[i]).Append(' ');
        }

        parts.Append(Place.FormatShort()).Append('\n');
        parts.Append(Place.FormatFull());
        return parts.ToString();
    }

    /// <summary>Возраст записи на указанный момент, секунды.</summary>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    public long AgeSeconds(long nowSecond) => nowSecond <= GameSecond ? 0L : nowSecond - GameSecond;

    private static void RequireText(string? value, int maxLength, string parameterName, string label)
    {
        if (value == null)
        {
            throw new ArgumentNullException(parameterName, label + " не может быть null.");
        }

        if (value.Length > maxLength)
        {
            throw new ArgumentException($"{label}: длина {value.Length} превышает {maxLength}.", parameterName);
        }
    }
}