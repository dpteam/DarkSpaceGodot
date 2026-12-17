using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Diary;

/// <summary>Цветовая метка ручной заметки.</summary>
public enum DiaryNoteColor
{
    /// <summary>Цвет по умолчанию (без метки).</summary>
    Default = 0,

    /// <summary>Янтарный.</summary>
    Amber = 1,

    /// <summary>Голубой.</summary>
    Cyan = 2,

    /// <summary>Зелёный.</summary>
    Green = 3,

    /// <summary>Розовый.</summary>
    Rose = 4,

    /// <summary>Фиолетовый.</summary>
    Violet = 5,

    /// <summary>Оранжевый.</summary>
    Orange = 6,
}

/// <summary>Палитра и подписи цветов ручных заметок.</summary>
public static class DiaryNotePalette
{
    private static readonly DiaryNoteColor[] Colors =
    {
        DiaryNoteColor.Default,
        DiaryNoteColor.Amber,
        DiaryNoteColor.Cyan,
        DiaryNoteColor.Green,
        DiaryNoteColor.Rose,
        DiaryNoteColor.Violet,
        DiaryNoteColor.Orange,
    };

    /// <summary>Все цвета в порядке объявления.</summary>
    public static IReadOnlyList<DiaryNoteColor> All => Colors;

    /// <summary>HEX-цвет метки для UI (для <see cref="DiaryNoteColor.Default"/> — цвет по умолчанию).</summary>
    /// <param name="color">Цвет.</param>
    public static string Hex(DiaryNoteColor color) => color switch
    {
        DiaryNoteColor.Amber => "#F2D64B",
        DiaryNoteColor.Cyan => "#4FE3E3",
        DiaryNoteColor.Green => "#7DFF66",
        DiaryNoteColor.Rose => "#FF7FB5",
        DiaryNoteColor.Violet => "#B58CFF",
        DiaryNoteColor.Orange => "#FF9D4D",
        _ => "#D9E2F2",
    };

    /// <summary>Короткое название цвета для меню и тестов.</summary>
    /// <param name="color">Цвет.</param>
    public static string Label(DiaryNoteColor color) => color switch
    {
        DiaryNoteColor.Amber => "янтарный",
        DiaryNoteColor.Cyan => "голубой",
        DiaryNoteColor.Green => "зелёный",
        DiaryNoteColor.Rose => "розовый",
        DiaryNoteColor.Violet => "фиолетовый",
        DiaryNoteColor.Orange => "оранжевый",
        _ => "обычный",
    };

    /// <summary>Возвращает следующий цвет по кругу.</summary>
    /// <param name="color">Текущий цвет.</param>
    /// <param name="delta">Сдвиг (может быть отрицательным).</param>
    public static DiaryNoteColor Cycle(DiaryNoteColor color, int delta)
    {
        int index = 0;
        for (int i = 0; i < Colors.Length; i++)
        {
            if (Colors[i] == color)
            {
                index = i;
                break;
            }
        }

        int count = Colors.Length;
        index = ((index + delta) % count + count) % count;
        return Colors[index];
    }

    /// <summary>Пытается разобрать HEX-цвет в допустимый цвет палитры.</summary>
    /// <param name="hex">HEX вида <c>#RRGGBB</c>.</param>
    /// <param name="color">Найденный цвет или <see cref="DiaryNoteColor.Default"/>.</param>
    public static bool TryParseHex(string? hex, out DiaryNoteColor color)
    {
        color = DiaryNoteColor.Default;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        string wanted = hex.Trim();
        for (int i = 0; i < Colors.Length; i++)
        {
            if (string.Equals(Hex(Colors[i]), wanted, StringComparison.OrdinalIgnoreCase))
            {
                color = Colors[i];
                return true;
            }
        }

        return false;
    }

    /// <summary>Форматирует цвет как строку для отладки/экспорта.</summary>
    /// <param name="color">Цвет.</param>
    public static string Describe(DiaryNoteColor color)
        => Label(color) + " (" + Hex(color) + ")";
}

/// <summary>
/// Черновик ручной заметки: заголовок, текст, теги, закрепление, цвет, глава и ссылки.
/// </summary>
/// <remarks>
/// Неизменяемый снимок полей, который панель дневника редактирует локально, а
/// <see cref="DiaryManualNotes"/> применяет к <see cref="DiaryState"/> через штатные
/// <see cref="DiaryState.AddManual"/> и <see cref="DiaryState.Update"/>.
/// </remarks>
public sealed record DiaryNoteDraft
{
    /// <summary>Заголовок (обязателен, ≤ <see cref="DiaryEntry.MaxTitleLength"/>).</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Текст заметки (тело; ≤ <see cref="DiaryEntry.MaxTextLength"/>).</summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>Теги (нормализуются хранилищем).</summary>
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

    /// <summary>Закрепить заметку.</summary>
    public bool IsPinned { get; init; }

    /// <summary>Цветовая метка.</summary>
    public DiaryNoteColor Color { get; init; } = DiaryNoteColor.Default;

    /// <summary>Глава или раздел (пустая строка — без главы).</summary>
    public string Chapter { get; init; } = string.Empty;

    /// <summary>Важность заметки.</summary>
    public DiaryImportance Importance { get; init; } = DiaryImportance.Minor;

    /// <summary>Настроение заметки.</summary>
    public DiaryMood Mood { get; init; } = DiaryMood.Neutral;

    /// <summary>Место заметки (или <see langword="null"/> — вселенная).</summary>
    public DiaryPlace? Place { get; init; }

    /// <summary>Участники/имена, упомянутые в заметке.</summary>
    public IReadOnlyList<string> Participants { get; init; } = Array.Empty<string>();

    /// <summary>Игровая секунда создания (при редактировании время сохраняется).</summary>
    public long GameSecond { get; init; }

    /// <summary>Ссылка на скриншот (необязательно).</summary>
    public string ScreenshotRef { get; init; } = string.Empty;

    /// <summary>Ссылка на запись/клип (необязательно).</summary>
    public string RecordingRef { get; init; } = string.Empty;

    /// <summary>Ссылка на чат (необязательно).</summary>
    public string ChatRef { get; init; } = string.Empty;

    /// <summary>Ссылка на публикацию СМИ (необязательно).</summary>
    public string MediaRef { get; init; } = string.Empty;

    /// <summary>Идентификатор достижения (необязательно).</summary>
    public string AchievementId { get; init; } = string.Empty;

    /// <summary>Создаёт черновик по существующей записи.</summary>
    /// <param name="entry">Запись дневника.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public static DiaryNoteDraft FromEntry(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new DiaryNoteDraft
        {
            Title = entry.Title,
            Body = entry.Text,
            Tags = entry.Tags,
            IsPinned = entry.IsPinned,
            Color = entry.Color,
            Chapter = entry.Chapter,
            Importance = entry.Importance,
            Mood = entry.Mood,
            Place = entry.Place,
            Participants = entry.Participants,
            GameSecond = entry.GameSecond,
            ScreenshotRef = entry.ScreenshotRef,
            RecordingRef = entry.RecordingRef,
            ChatRef = entry.ChatRef,
            MediaRef = entry.MediaRef,
            AchievementId = entry.AchievementId,
        };
    }

    /// <summary>Возвращает очищенную копию черновика (лимиты и санитизация как у записи).</summary>
    public DiaryNoteDraft Normalized() => this with
    {
        Title = DiarySafety.Sanitize(Title, DiaryEntry.MaxTitleLength),
        Body = DiarySafety.Sanitize(Body, DiaryEntry.MaxTextLength),
        Tags = DiaryEntry.NormalizeList(Tags, DiaryEntry.MaxTags, DiaryEntry.MaxTagLength),
        Chapter = DiarySafety.Sanitize(Chapter, DiaryEntry.MaxChapterLength),
        Place = Place ?? DiaryPlace.Empty,
        Participants = DiaryEntry.NormalizeList(Participants, DiaryEntry.MaxParticipants, DiaryEntry.MaxParticipantLength),
        GameSecond = Math.Max(0L, GameSecond),
        ScreenshotRef = DiarySafety.Sanitize(ScreenshotRef, DiaryEntry.MaxLinkLength),
        RecordingRef = DiarySafety.Sanitize(RecordingRef, DiaryEntry.MaxLinkLength),
        ChatRef = DiarySafety.Sanitize(ChatRef, DiaryEntry.MaxLinkLength),
        MediaRef = DiarySafety.Sanitize(MediaRef, DiaryEntry.MaxLinkLength),
        AchievementId = DiarySafety.Sanitize(AchievementId, DiaryEntry.MaxAchievementIdLength),
    };

    /// <summary>Проверяет черновик и возвращает текст ошибки или пустую строку.</summary>
    /// <param name="error">Текст ошибки или пустая строка.</param>
    public bool IsValid(out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(Title))
        {
            error = "Заголовок заметки не может быть пустым.";
            return false;
        }

        if (!Enum.IsDefined(typeof(DiaryNoteColor), Color))
        {
            error = "Неизвестный цвет заметки.";
            return false;
        }

        if (!Enum.IsDefined(typeof(DiaryImportance), Importance))
        {
            error = "Неизвестная важность заметки.";
            return false;
        }

        if (!Enum.IsDefined(typeof(DiaryMood), Mood))
        {
            error = "Неизвестное настроение заметки.";
            return false;
        }

        return true;
    }

    /// <summary>Проверяет черновик, выбрасывая исключение при ошибке.</summary>
    /// <exception cref="ArgumentException">Если заголовок пуст или перечисление неизвестно.</exception>
    public void Validate()
    {
        if (!IsValid(out string error))
        {
            throw new ArgumentException(error);
        }
    }
}

/// <summary>Сведения о главе дневника для навигации и группировки.</summary>
/// <param name="Name">Название главы (пустая строка — «Без главы»).</param>
/// <param name="Title">Отображаемое название.</param>
/// <param name="Count">Число записей в главе.</param>
public sealed record DiaryChapterInfo(string Name, string Title, int Count);

/// <summary>
/// Операции с ручными заметками игрока поверх <see cref="DiaryState"/>:
/// создание, редактирование, закрепление, цвет, глава, удаление и список глав.
/// </summary>
/// <remarks>
/// Класс не дублирует хранилище и запись: он нормализует черновик и вызывает штатные
/// методы <see cref="DiaryState"/>, поэтому все лимиты, дедуп тегов, сиды и JSON-схема
/// остаются едиными. Время берётся только из игровых секунд, системные часы не используются.
/// </remarks>
public static class DiaryManualNotes
{
    /// <summary>Название раздела для записей без главы.</summary>
    public const string UntitledChapter = "Без главы";

    /// <summary>Создаёт ручную заметку из черновика.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="draft">Черновик заметки.</param>
    /// <returns>Сохранённая нормализованная запись.</returns>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если черновик некорректен.</exception>
    public static DiaryEntry Create(DiaryState state, DiaryNoteDraft draft)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(draft);
        DiaryNoteDraft normalized = draft.Normalized();
        normalized.Validate();
        return state.AddManual(
            normalized.Title,
            normalized.Body,
            normalized.GameSecond,
            normalized.Importance,
            normalized.Mood,
            normalized.Place,
            normalized.Tags,
            normalized.Participants,
            normalized.ScreenshotRef,
            normalized.RecordingRef,
            normalized.Color,
            normalized.Chapter,
            normalized.IsPinned,
            normalized.ChatRef,
            normalized.MediaRef,
            normalized.AchievementId);
    }

    /// <summary>Обновляет существующую запись из черновика, сохраняя идентификатор и время создания.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="draft">Новый черновик.</param>
    /// <param name="updated">Обновлённая запись или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если запись найдена и обновлена.</returns>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если черновик некорректен.</exception>
    public static bool Update(DiaryState state, ulong id, DiaryNoteDraft draft, out DiaryEntry? updated)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(draft);
        updated = null;
        DiaryEntry? existing = state.Store.Get(id);
        if (existing == null)
        {
            return false;
        }

        DiaryNoteDraft normalized = draft.Normalized();
        normalized.Validate();
        int importanceScore = normalized.Importance == existing.Importance
            ? existing.ImportanceScore
            : DiaryEntry.ImportanceToScore(normalized.Importance);
        bool ok = state.Update(id, entry => entry with
        {
            Title = normalized.Title,
            Text = normalized.Body,
            Tags = normalized.Tags,
            IsPinned = normalized.IsPinned,
            Color = normalized.Color,
            Chapter = normalized.Chapter,
            Importance = normalized.Importance,
            ImportanceScore = importanceScore,
            Mood = normalized.Mood,
            Place = normalized.Place ?? DiaryPlace.Empty,
            Participants = normalized.Participants,
            ScreenshotRef = normalized.ScreenshotRef,
            RecordingRef = normalized.RecordingRef,
            ChatRef = normalized.ChatRef,
            MediaRef = normalized.MediaRef,
            AchievementId = normalized.AchievementId,
        });
        if (ok)
        {
            updated = state.Store.Get(id);
        }

        return ok;
    }

    /// <summary>Возвращает черновик существующей записи или <see langword="null"/>.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="id">Идентификатор записи.</param>
    public static DiaryNoteDraft? GetDraft(DiaryState state, ulong id)
    {
        ArgumentNullException.ThrowIfNull(state);
        DiaryEntry? entry = state.Store.Get(id);
        return entry == null ? null : DiaryNoteDraft.FromEntry(entry);
    }

    /// <summary>Меняет цвет заметки.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="color">Новый цвет.</param>
    public static bool SetColor(DiaryState state, ulong id, DiaryNoteColor color)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!Enum.IsDefined(typeof(DiaryNoteColor), color))
        {
            throw new ArgumentOutOfRangeException(nameof(color), color, "Неизвестный цвет заметки.");
        }

        return state.Update(id, entry => entry with { Color = color });
    }

    /// <summary>Меняет главу заметки (пустая строка убирает главу).</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="chapter">Название главы.</param>
    public static bool SetChapter(DiaryState state, ulong id, string? chapter)
    {
        ArgumentNullException.ThrowIfNull(state);
        string cleaned = DiarySafety.Sanitize(chapter, DiaryEntry.MaxChapterLength);
        return state.Update(id, entry => entry with { Chapter = cleaned });
    }

    /// <summary>Закрепляет или открепляет запись.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="pinned">Новое состояние закрепления.</param>
    public static bool SetPinned(DiaryState state, ulong id, bool pinned)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.SetPinned(id, pinned);
    }

    /// <summary>Удаляет заметку по идентификатору.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="id">Идентификатор записи.</param>
    public static bool Delete(DiaryState state, ulong id)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Remove(id);
    }

    /// <summary>Список глав с количеством записей (по алфавиту, «Без главы» — последней).</summary>
    /// <param name="state">Дневник.</param>
    public static IReadOnlyList<DiaryChapterInfo> ListChapters(DiaryState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        IReadOnlyList<DiaryEntry> entries = state.Store.CaptureEntries();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var canonical = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < entries.Count; i++)
        {
            string key = entries[i].Chapter.Length == 0 ? string.Empty : entries[i].Chapter;
            counts.TryGetValue(key, out int count);
            counts[key] = count + 1;
            if (key.Length > 0 && !canonical.ContainsKey(key))
            {
                canonical[key] = key;
            }
        }

        var named = new List<DiaryChapterInfo>(counts.Count);
        int untitled = 0;
        foreach (KeyValuePair<string, int> pair in counts)
        {
            if (pair.Key.Length == 0)
            {
                untitled = pair.Value;
            }
            else
            {
                named.Add(new DiaryChapterInfo(canonical[pair.Key], canonical[pair.Key], pair.Value));
            }
        }

        named.Sort(static (left, right) =>
        {
            int byName = string.Compare(left.Title, right.Title, StringComparison.OrdinalIgnoreCase);
            return byName != 0 ? byName : string.CompareOrdinal(left.Title, right.Title);
        });
        if (untitled > 0)
        {
            named.Add(new DiaryChapterInfo(string.Empty, UntitledChapter, untitled));
        }

        return named.ToArray();
    }

    /// <summary>Форматирует счётчик заметок для подзаголовка панели.</summary>
    /// <param name="count">Число заметок.</param>
    public static string FormatCount(int count)
        => count.ToString(CultureInfo.InvariantCulture) + " замет.";
}
