using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>Вид связи записи дневника с другими локальными системами.</summary>
public enum DiaryLinkKind
{
    /// <summary>Сообщение чата или диалог.</summary>
    Chat = 0,

    /// <summary>Публикация СМИ или новость.</summary>
    Media = 1,

    /// <summary>Достижение или значок.</summary>
    Achievement = 2,

    /// <summary>Скриншот.</summary>
    Screenshot = 3,

    /// <summary>Запись или клип.</summary>
    Recording = 4,
}

/// <summary>Ссылка записи дневника: вид и очищенное значение.</summary>
/// <param name="Kind">Вид связи.</param>
/// <param name="Value">Значение ссылки или идентификатор.</param>
public sealed record DiaryLinkRef(DiaryLinkKind Kind, string Value);

/// <summary>
/// Связи записей дневника с чатом, СМИ, достижениями, скриншотами и записями.
/// </summary>
/// <remarks>
/// Ссылки хранятся прямо в записи (поля <see cref="DiaryEntry.ChatRef"/>,
/// <see cref="DiaryEntry.MediaRef"/>, <see cref="DiaryEntry.AchievementId"/>,
/// <see cref="DiaryEntry.ScreenshotRef"/>, <see cref="DiaryEntry.RecordingRef"/>), поэтому
/// не требуют отдельного индекса и переживают JSON-сохранение. Все значения проходят
/// <see cref="DiarySafety"/>, а операции идут через <see cref="DiaryState.Update"/>.
/// </remarks>
public static class DiaryLinks
{
    /// <summary>Возвращает значение ссылки записи.</summary>
    /// <param name="entry">Запись.</param>
    /// <param name="kind">Вид ссылки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public static string GetLink(DiaryEntry entry, DiaryLinkKind kind)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return kind switch
        {
            DiaryLinkKind.Chat => entry.ChatRef,
            DiaryLinkKind.Media => entry.MediaRef,
            DiaryLinkKind.Achievement => entry.AchievementId,
            DiaryLinkKind.Screenshot => entry.ScreenshotRef,
            DiaryLinkKind.Recording => entry.RecordingRef,
            _ => string.Empty,
        };
    }

    /// <summary>Возвращает нормализованную копию записи с новой ссылкой (пустая строка очищает).</summary>
    /// <param name="entry">Запись.</param>
    /// <param name="kind">Вид ссылки.</param>
    /// <param name="value">Значение ссылки (может быть <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вид ссылки неизвестен.</exception>
    public static DiaryEntry WithLink(DiaryEntry entry, DiaryLinkKind kind, string? value)
    {
        ArgumentNullException.ThrowIfNull(entry);
        int limit = kind == DiaryLinkKind.Achievement ? DiaryEntry.MaxAchievementIdLength : DiaryEntry.MaxLinkLength;
        string cleaned = DiarySafety.Sanitize(value, limit);
        return kind switch
        {
            DiaryLinkKind.Chat => entry with { ChatRef = cleaned },
            DiaryLinkKind.Media => entry with { MediaRef = cleaned },
            DiaryLinkKind.Achievement => entry with { AchievementId = cleaned },
            DiaryLinkKind.Screenshot => entry with { ScreenshotRef = cleaned },
            DiaryLinkKind.Recording => entry with { RecordingRef = cleaned },
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид связи дневника."),
        };
    }

    /// <summary>Устанавливает или очищает ссылку записи в дневнике.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="kind">Вид ссылки.</param>
    /// <param name="value">Значение (пустая строка или <see langword="null"/> очищает).</param>
    /// <returns><see langword="true"/>, если запись найдена и обновлена.</returns>
    public static bool Link(DiaryState state, ulong id, DiaryLinkKind kind, string? value)
        => Link(state, id, kind, value, out _);

    /// <summary>Устанавливает или очищает ссылку записи и возвращает обновлённую запись.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="kind">Вид ссылки.</param>
    /// <param name="value">Значение (пустая строка или <see langword="null"/> очищает).</param>
    /// <param name="updated">Обновлённая запись или <see langword="null"/>.</param>
    public static bool Link(DiaryState state, ulong id, DiaryLinkKind kind, string? value, out DiaryEntry? updated)
    {
        ArgumentNullException.ThrowIfNull(state);
        updated = null;
        if (!Enum.IsDefined(typeof(DiaryLinkKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид связи дневника.");
        }

        bool ok = state.Update(id, entry => WithLink(entry, kind, value));
        if (ok)
        {
            updated = state.Store.Get(id);
        }

        return ok;
    }

    /// <summary>Возвращает все непустые ссылки записи в порядке объявления видов.</summary>
    /// <param name="entry">Запись.</param>
    public static IReadOnlyList<DiaryLinkRef> LinksOf(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var result = new List<DiaryLinkRef>(5);
        AddIfPresent(result, entry, DiaryLinkKind.Chat);
        AddIfPresent(result, entry, DiaryLinkKind.Media);
        AddIfPresent(result, entry, DiaryLinkKind.Achievement);
        AddIfPresent(result, entry, DiaryLinkKind.Screenshot);
        AddIfPresent(result, entry, DiaryLinkKind.Recording);
        return result.Count == 0 ? Array.Empty<DiaryLinkRef>() : result.ToArray();
    }

    /// <summary>Число непустых ссылок записи.</summary>
    /// <param name="entry">Запись.</param>
    public static int CountLinks(DiaryEntry entry) => LinksOf(entry).Count;

    /// <summary>Есть ли у записи хотя бы одна ссылка.</summary>
    /// <param name="entry">Запись.</param>
    public static bool HasAnyLink(DiaryEntry entry) => CountLinks(entry) > 0;

    /// <summary>Строка «вид: значение · ...» для карточки, экспорта и тестов.</summary>
    /// <param name="entry">Запись.</param>
    public static string Describe(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        IReadOnlyList<DiaryLinkRef> links = LinksOf(entry);
        if (links.Count == 0)
        {
            return string.Empty;
        }

        var parts = new string[links.Count];
        for (int i = 0; i < links.Count; i++)
        {
            parts[i] = DiaryText.LinkKindLabel(links[i].Kind) + ": " + links[i].Value;
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Находит записи, связанные с указанным значением.</summary>
    /// <param name="store">Хранилище дневника.</param>
    /// <param name="kind">Вид ссылки.</param>
    /// <param name="value">Значение (без учёта регистра).</param>
    /// <returns>Записи в порядке добавления (старые → новые).</returns>
    public static IReadOnlyList<DiaryEntry> FindLinked(DiaryStore store, DiaryLinkKind kind, string? value)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<DiaryEntry>();
        }

        string wanted = value.Trim();
        IReadOnlyList<DiaryEntry> entries = store.CaptureEntries();
        var result = new List<DiaryEntry>();
        for (int i = 0; i < entries.Count; i++)
        {
            if (string.Equals(GetLink(entries[i], kind), wanted, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(entries[i]);
            }
        }

        return result.Count == 0 ? Array.Empty<DiaryEntry>() : result.ToArray();
    }

    private static void AddIfPresent(List<DiaryLinkRef> list, DiaryEntry entry, DiaryLinkKind kind)
    {
        string value = GetLink(entry, kind);
        if (value.Length > 0)
        {
            list.Add(new DiaryLinkRef(kind, value));
        }
    }
}
