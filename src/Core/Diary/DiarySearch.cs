using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Diary;

/// <summary>Группировка результатов поиска дневника.</summary>
public enum DiaryGroupBy
{
    /// <summary>Без групп.</summary>
    None = 0,

    /// <summary>По главам заметок.</summary>
    Chapter = 1,

    /// <summary>По игровым дням.</summary>
    Day = 2,

    /// <summary>По месту события.</summary>
    Place = 3,

    /// <summary>По важности.</summary>
    Importance = 4,

    /// <summary>Ручные/автозаписи.</summary>
    Kind = 5,

    /// <summary>По тону.</summary>
    Tone = 6,

    /// <summary>По первому тегу.</summary>
    Tag = 7,
}

/// <summary>Параметры полнотекстового поиска, фильтрации, сортировки и группировки дневника.</summary>
public sealed class DiarySearchRequest
{
    /// <summary>
    /// Полнотекстовый запрос: слова и фразы в кавычках. Все термы должны встретиться
    /// (AND), регистр не важен; поиск идёт по заголовку, тексту, главе, тегам, участникам,
    /// источнику и месту.
    /// </summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Вид записи или <see langword="null"/>.</summary>
    public DiaryEntryKind? Kind { get; init; }

    /// <summary>Тип события мира или <see langword="null"/>.</summary>
    public DiaryEventKind? EventKind { get; init; }

    /// <summary>Минимальная важность или <see langword="null"/>.</summary>
    public DiaryImportance? MinImportance { get; init; }

    /// <summary>Тон записи или <see langword="null"/>.</summary>
    public DiaryTone? Tone { get; init; }

    /// <summary>Цвет ручной заметки или <see langword="null"/>.</summary>
    public DiaryNoteColor? Color { get; init; }

    /// <summary>Тег (без учёта регистра) или <see langword="null"/>.</summary>
    public string? Tag { get; init; }

    /// <summary>Глава записи или <see langword="null"/>.</summary>
    public string? Chapter { get; init; }

    /// <summary>Участник или <see langword="null"/>.</summary>
    public string? Participant { get; init; }

    /// <summary>Закреплённость (<see langword="true"/>/<see langword="false"/>) или <see langword="null"/>.</summary>
    public bool? Pinned { get; init; }

    /// <summary>Индекс системы или <see langword="null"/>.</summary>
    public int? SystemIndex { get; init; }

    /// <summary>Индекс планеты или <see langword="null"/>.</summary>
    public int? PlanetIndex { get; init; }

    /// <summary>Нижняя граница игровой секунды (включительно) или <see langword="null"/>.</summary>
    public long? FromSecond { get; init; }

    /// <summary>Верхняя граница игровой секунды (включительно) или <see langword="null"/>.</summary>
    public long? ToSecond { get; init; }

    /// <summary>Порядок сортировки (он же tie-break при ранжировании по релевантности).</summary>
    public DiarySortOrder Sort { get; init; } = DiarySortOrder.NewestFirst;

    /// <summary>Группировка результата.</summary>
    public DiaryGroupBy GroupBy { get; init; } = DiaryGroupBy.None;

    /// <summary>Ранжировать по релевантности при непустом <see cref="Text"/>.</summary>
    public bool RankByRelevance { get; init; } = true;

    /// <summary>Максимум записей (0 — без ограничения).</summary>
    public int Limit { get; init; }
}

/// <summary>Найденная запись и её детерминированная оценка релевантности.</summary>
/// <param name="Entry">Запись дневника.</param>
/// <param name="Score">Оценка релевантности (0 у пустого запроса).</param>
public sealed record DiarySearchHit(DiaryEntry Entry, int Score);

/// <summary>Группа результатов поиска.</summary>
/// <param name="Key">Стабильный ключ группы.</param>
/// <param name="Title">Отображаемое название группы.</param>
/// <param name="Hits">Найденные записи группы в порядке результата.</param>
public sealed record DiarySearchGroup(string Key, string Title, IReadOnlyList<DiarySearchHit> Hits)
{
    /// <summary>Число записей в группе.</summary>
    public int Count => Hits.Count;
}

/// <summary>Результат полнотекстового поиска с группировкой.</summary>
/// <param name="Hits">Найденные записи (после лимита).</param>
/// <param name="Groups">Группы (пусто при <see cref="DiaryGroupBy.None"/>).</param>
/// <param name="TotalMatched">Сколько записей подошло до применения лимита.</param>
/// <param name="Terms">Разобранные термы запроса.</param>
public sealed record DiarySearchResult(
    IReadOnlyList<DiarySearchHit> Hits,
    IReadOnlyList<DiarySearchGroup> Groups,
    int TotalMatched,
    IReadOnlyList<string> Terms)
{
    /// <summary>Число возвращённых записей.</summary>
    public int Returned => Hits.Count;

    /// <summary>Есть ли результаты.</summary>
    public bool HasResults => Hits.Count > 0;
}

/// <summary>
/// Полнотекстовый поиск, фильтры, сортировка и группировка записей дневника.
/// </summary>
/// <remarks>
/// <para>
/// Базовые фильтры выполняет <see cref="DiaryQuery"/> через <see cref="DiaryStore.Query"/>,
/// а движок добавляет многотермовый полнотекстовый поиск (AND по словам и фразам в кавычках),
/// детерминированную оценку релевантности и группировку. Все сравнения порядковые
/// (<see cref="StringComparison.OrdinalIgnoreCase"/> / <see cref="StringComparison.Ordinal"/>),
/// поэтому результат не зависит от культуры и системного времени.
/// </para>
/// <para>
/// Порядок групп — порядок первого появления записи в отсортированном результате; внутри
/// группы сохраняется тот же порядок. Лимит применяется к записям до построения групп,
/// чтобы счётчики групп совпадали с видимым списком.
/// </para>
/// </remarks>
public static class DiarySearchEngine
{
    /// <summary>Максимальное число термов запроса.</summary>
    public const int MaxTerms = 12;

    /// <summary>Ищет записи по запросу.</summary>
    /// <param name="store">Хранилище дневника.</param>
    /// <param name="request">Параметры поиска.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static DiarySearchResult Search(DiaryStore store, DiarySearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(request);

        IReadOnlyList<string> terms = ParseTerms(request.Text);
        var query = new DiaryQuery
        {
            Kind = request.Kind,
            EventKind = request.EventKind,
            MinImportance = request.MinImportance,
            Tone = request.Tone,
            Color = request.Color,
            Tag = request.Tag,
            Chapter = request.Chapter,
            Participant = request.Participant,
            Pinned = request.Pinned,
            SystemIndex = request.SystemIndex,
            PlanetIndex = request.PlanetIndex,
            FromSecond = request.FromSecond,
            ToSecond = request.ToSecond,
            Sort = request.Sort,
        };
        IReadOnlyList<DiaryEntry> candidates = store.Query(query);
        var scored = new List<DiarySearchHit>(Math.Min(candidates.Count, 64));
        for (int i = 0; i < candidates.Count; i++)
        {
            DiaryEntry entry = candidates[i];
            if (!MatchesTerms(entry, terms, out int score))
            {
                continue;
            }

            scored.Add(new DiarySearchHit(entry, score));
        }

        if (terms.Count > 0 && request.RankByRelevance && scored.Count > 1)
        {
            scored.Sort((left, right) =>
            {
                int byScore = right.Score.CompareTo(left.Score);
                return byScore != 0 ? byScore : CompareBySort(left.Entry, right.Entry, request.Sort);
            });
        }

        int totalMatched = scored.Count;
        if (request.Limit > 0 && scored.Count > request.Limit)
        {
            scored.RemoveRange(request.Limit, scored.Count - request.Limit);
        }

        DiarySearchHit[] hits = scored.Count == 0 ? Array.Empty<DiarySearchHit>() : scored.ToArray();
        IReadOnlyList<DiarySearchGroup> groups = BuildGroups(hits, request.GroupBy);
        return new DiarySearchResult(hits, groups, totalMatched, terms);
    }

    /// <summary>Разбирает строку запроса на термы (слова и фразы в кавычках).</summary>
    /// <param name="text">Строка запроса (может быть <see langword="null"/>).</param>
    public static IReadOnlyList<string> ParseTerms(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        var terms = new List<string>(4);
        var current = new StringBuilder(16);
        bool inQuotes = false;
        for (int i = 0; i < text.Length && terms.Count < MaxTerms; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (!inQuotes && char.IsWhiteSpace(c))
            {
                FlushTerm(terms, current);
                continue;
            }

            if (inQuotes)
            {
                if (char.IsControl(c))
                {
                    continue;
                }
            }
            else if (char.IsControl(c))
            {
                continue;
            }

            current.Append(c);
        }

        FlushTerm(terms, current);
        return terms.Count == 0 ? Array.Empty<string>() : terms.ToArray();
    }

    /// <summary>Проверяет, подходит ли запись под термы, и считает релевантность.</summary>
    /// <param name="entry">Запись.</param>
    /// <param name="terms">Термы запроса.</param>
    /// <param name="score">Оценка релевантности.</param>
    public static bool MatchesTerms(DiaryEntry entry, IReadOnlyList<string> terms, out int score)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(terms);
        score = 0;
        if (terms.Count == 0)
        {
            return true;
        }

        string searchText = entry.SearchText();
        for (int i = 0; i < terms.Count; i++)
        {
            string term = terms[i];
            if (term.Length == 0)
            {
                continue;
            }

            if (searchText.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }

            score += ScoreTerm(entry, term);
        }

        return true;
    }

    private static int ScoreTerm(DiaryEntry entry, string term)
    {
        int score = 1;
        if (entry.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            score += 6;
            if (string.Equals(entry.Title, term, StringComparison.OrdinalIgnoreCase))
            {
                score += 3;
            }
        }

        if (entry.Chapter.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            score += 4;
        }

        for (int i = 0; i < entry.Tags.Count; i++)
        {
            if (entry.Tags[i].IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                score += 4;
                break;
            }
        }

        if (entry.Text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            score += 2;
        }

        bool meta = entry.Place.FormatShort().IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
            || entry.SourceNote.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        if (!meta)
        {
            for (int i = 0; i < entry.Participants.Count; i++)
            {
                if (entry.Participants[i].IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    meta = true;
                    break;
                }
            }
        }

        if (meta)
        {
            score += 2;
        }

        return score;
    }

    private static void FlushTerm(List<string> terms, StringBuilder current)
    {
        if (current.Length == 0)
        {
            return;
        }

        terms.Add(current.ToString());
        current.Clear();
    }

    private static int CompareBySort(DiaryEntry left, DiaryEntry right, DiarySortOrder sort)
    {
        switch (sort)
        {
            case DiarySortOrder.OldestFirst:
            {
                int byTime = left.GameSecond.CompareTo(right.GameSecond);
                return byTime != 0 ? byTime : left.Id.CompareTo(right.Id);
            }

            case DiarySortOrder.ImportanceFirst:
            {
                int byImportance = right.Importance.CompareTo(left.Importance);
                if (byImportance != 0)
                {
                    return byImportance;
                }

                int byScore = right.ImportanceScore.CompareTo(left.ImportanceScore);
                if (byScore != 0)
                {
                    return byScore;
                }

                int byTime = right.GameSecond.CompareTo(left.GameSecond);
                return byTime != 0 ? byTime : right.Id.CompareTo(left.Id);
            }

            case DiarySortOrder.TitleFirst:
            {
                int byTitle = string.CompareOrdinal(left.Title, right.Title);
                if (byTitle != 0)
                {
                    return byTitle;
                }

                int byTime = right.GameSecond.CompareTo(left.GameSecond);
                return byTime != 0 ? byTime : right.Id.CompareTo(left.Id);
            }

            default:
            {
                int byTime = right.GameSecond.CompareTo(left.GameSecond);
                return byTime != 0 ? byTime : right.Id.CompareTo(left.Id);
            }
        }
    }

    private static IReadOnlyList<DiarySearchGroup> BuildGroups(IReadOnlyList<DiarySearchHit> hits, DiaryGroupBy groupBy)
    {
        if (groupBy == DiaryGroupBy.None || hits.Count == 0)
        {
            return Array.Empty<DiarySearchGroup>();
        }

        var order = new List<string>(Math.Min(hits.Count, 16));
        var titles = new Dictionary<string, string>(StringComparer.Ordinal);
        var buckets = new Dictionary<string, List<DiarySearchHit>>(StringComparer.Ordinal);
        for (int i = 0; i < hits.Count; i++)
        {
            DiarySearchHit hit = hits[i];
            GroupKey(hit.Entry, groupBy, out string key, out string title);
            if (!buckets.TryGetValue(key, out List<DiarySearchHit>? bucket))
            {
                bucket = new List<DiarySearchHit>();
                buckets[key] = bucket;
                titles[key] = title;
                order.Add(key);
            }

            bucket.Add(hit);
        }

        var groups = new List<DiarySearchGroup>(order.Count);
        for (int i = 0; i < order.Count; i++)
        {
            string key = order[i];
            groups.Add(new DiarySearchGroup(key, titles[key], buckets[key].ToArray()));
        }

        return groups.ToArray();
    }

    private static void GroupKey(DiaryEntry entry, DiaryGroupBy groupBy, out string key, out string title)
    {
        switch (groupBy)
        {
            case DiaryGroupBy.Chapter:
                key = "chapter:" + entry.Chapter;
                title = entry.Chapter.Length > 0 ? entry.Chapter : DiaryManualNotes.UntitledChapter;
                return;
            case DiaryGroupBy.Day:
            {
                long day = entry.GameSecond / DiaryText.SecondsPerDay;
                key = "day:" + day.ToString(CultureInfo.InvariantCulture);
                title = "День " + day.ToString(CultureInfo.InvariantCulture);
                return;
            }

            case DiaryGroupBy.Place:
                key = "place:" + entry.Place.CanonicalId;
                title = entry.Place.HasAnyLevel ? entry.Place.FormatShort() : "Вселенная";
                return;
            case DiaryGroupBy.Importance:
                key = "importance:" + ((int)entry.Importance).ToString(CultureInfo.InvariantCulture);
                title = DiaryTemplateLibrary.CapitalizeFirst(DiaryText.ImportanceLabel(entry.Importance));
                return;
            case DiaryGroupBy.Kind:
                key = "kind:" + ((int)entry.Kind).ToString(CultureInfo.InvariantCulture);
                title = entry.Kind == DiaryEntryKind.Manual ? "Ручные записи" : "Автозаписи";
                return;
            case DiaryGroupBy.Tone:
                key = "tone:" + ((int)entry.Tone).ToString(CultureInfo.InvariantCulture);
                title = DiaryText.ToneLabel(entry.Tone);
                return;
            case DiaryGroupBy.Tag:
            {
                string tag = entry.Tags.Count > 0 ? entry.Tags[0] : string.Empty;
                key = "tag:" + tag;
                title = tag.Length > 0 ? "#" + tag : "Без тегов";
                return;
            }

            default:
                key = "all";
                title = "Все записи";
                return;
        }
    }
}
