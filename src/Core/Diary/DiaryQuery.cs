using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Параметры выборки записей дневника: тип, тег, важность, место, участник, поиск и сортировка.
/// </summary>
/// <remarks>
/// Поиск нечувствителен к регистру и проверяет заголовок, текст, теги, участников и место.
/// <see cref="Limit"/> = 0 означает «без ограничения». Место фильтруется по уровням:
/// если задан только <see cref="SystemIndex"/>, сравниваются галактика, сектор и система.
/// </remarks>
public sealed class DiaryQuery
{
    /// <summary>Вид записи (ручная/авто) или <see langword="null"/> для всех.</summary>
    public DiaryEntryKind? Kind { get; init; }

    /// <summary>Тег (без учёта регистра) или <see langword="null"/>.</summary>
    public string? Tag { get; init; }

    /// <summary>Тип события мира или <see langword="null"/>.</summary>
    public DiaryEventKind? EventKind { get; init; }

    /// <summary>Минимальная важность (включительно) или <see langword="null"/>.</summary>
    public DiaryImportance? MinImportance { get; init; }

    /// <summary>Только закреплённые записи.</summary>
    public bool PinnedOnly { get; init; }

    /// <summary>Только закреплённые (<see langword="true"/>) или только незакреплённые (<see langword="false"/>); <see langword="null"/> — все.</summary>
    public bool? Pinned { get; init; }

    /// <summary>Тон записи или <see langword="null"/>.</summary>
    public DiaryTone? Tone { get; init; }

    /// <summary>Цвет ручной заметки или <see langword="null"/>.</summary>
    public DiaryNoteColor? Color { get; init; }

    /// <summary>Глава записи (без учёта регистра и краевых пробелов) или <see langword="null"/>.</summary>
    public string? Chapter { get; init; }

    /// <summary>Индекс галактики или <see langword="null"/>. Требует <see cref="SystemIndex"/> для точного места.</summary>
    public int? GalaxyIndex { get; init; }

    /// <summary>Индекс сектора или <see langword="null"/>.</summary>
    public int? SectorIndex { get; init; }

    /// <summary>Индекс системы или <see langword="null"/>.</summary>
    public int? SystemIndex { get; init; }

    /// <summary>Индекс планеты или <see langword="null"/>.</summary>
    public int? PlanetIndex { get; init; }

    /// <summary>Участник (без учёта регистра) или <see langword="null"/>.</summary>
    public string? Participant { get; init; }

    /// <summary>Подстрока поиска или <see langword="null"/>/пустая строка.</summary>
    public string? Search { get; init; }

    /// <summary>Нижняя граница игровой секунды (включительно) или <see langword="null"/>.</summary>
    public long? FromSecond { get; init; }

    /// <summary>Верхняя граница игровой секунды (включительно) или <see langword="null"/>.</summary>
    public long? ToSecond { get; init; }

    /// <summary>Порядок сортировки.</summary>
    public DiarySortOrder Sort { get; init; } = DiarySortOrder.NewestFirst;

    /// <summary>Максимум записей (0 — без ограничения).</summary>
    public int Limit { get; init; }

    /// <summary>Проверяет, подходит ли запись под условия выборки (без учёта сортировки/лимита).</summary>
    /// <param name="entry">Запись дневника.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public bool Matches(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (Kind.HasValue && entry.Kind != Kind.Value)
        {
            return false;
        }

        if (EventKind.HasValue && entry.EventKind != EventKind.Value)
        {
            return false;
        }

        if (MinImportance.HasValue && entry.Importance < MinImportance.Value)
        {
            return false;
        }

        if (PinnedOnly && !entry.IsPinned)
        {
            return false;
        }

        if (Pinned.HasValue && entry.IsPinned != Pinned.Value)
        {
            return false;
        }

        if (Tone.HasValue && entry.Tone != Tone.Value)
        {
            return false;
        }

        if (Color.HasValue && entry.Color != Color.Value)
        {
            return false;
        }

        if (Chapter != null && !string.Equals(entry.Chapter, Chapter.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(Tag) && !entry.HasTag(Tag))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(Participant) && !entry.HasParticipant(Participant))
        {
            return false;
        }

        if (FromSecond.HasValue && entry.GameSecond < FromSecond.Value)
        {
            return false;
        }

        if (ToSecond.HasValue && entry.GameSecond > ToSecond.Value)
        {
            return false;
        }

        if (!MatchesPlace(entry.Place))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(Search))
        {
            string needle = Search.Trim();
            if (entry.SearchText().IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }
        }

        return true;
    }

    private bool MatchesPlace(DiaryPlace place)
    {
        if (GalaxyIndex.HasValue && place.GalaxyIndex != GalaxyIndex.Value)
        {
            return false;
        }

        if (SectorIndex.HasValue && place.SectorIndex != SectorIndex.Value)
        {
            return false;
        }

        if (SystemIndex.HasValue && place.SystemIndex != SystemIndex.Value)
        {
            return false;
        }

        if (PlanetIndex.HasValue && place.PlanetIndex != PlanetIndex.Value)
        {
            return false;
        }

        return true;
    }
}

/// <summary>Количество записей с тегом.</summary>
/// <param name="Tag">Тег.</param>
/// <param name="Count">Количество.</param>
public sealed record DiaryTagCount(string Tag, int Count);

/// <summary>Количество записей по типу события.</summary>
/// <param name="Kind">Тип события.</param>
/// <param name="Count">Количество.</param>
public sealed record DiaryKindCount(DiaryEventKind Kind, int Count);

/// <summary>
/// Статистика дневника: счётчики, крайние даты, теги и типы событий.
/// </summary>
/// <remarks>
/// Коллекции тегов и типов отсортированы детерминированно (по убыванию количества, затем по
/// имени/номеру типа), поэтому статистика годится для тестов и HUD без дополнительной сортировки.
/// </remarks>
public sealed record DiaryStatistics
{
    /// <summary>Всего записей.</summary>
    public int Total { get; init; }

    /// <summary>Ручных записей.</summary>
    public int Manual { get; init; }

    /// <summary>Автоматических записей.</summary>
    public int Auto { get; init; }

    /// <summary>Закреплённых записей.</summary>
    public int Pinned { get; init; }

    /// <summary>Записей уровня «крупное» и «историческое».</summary>
    public int MajorOrHistoric { get; init; }

    /// <summary>Сколько записей вытеснено ротацией за всё время.</summary>
    public long DroppedTotal { get; init; }

    /// <summary>Сколько записей добавлено за всё время (включая вытесненные).</summary>
    public long AddedTotal { get; init; }

    /// <summary>Игровая секунда самой старой записи (0, если записей нет).</summary>
    public long OldestSecond { get; init; }

    /// <summary>Игровая секунда самой новой записи (0, если записей нет).</summary>
    public long NewestSecond { get; init; }

    /// <summary>Число различных звёздных систем среди записей.</summary>
    public int DistinctSystems { get; init; }

    /// <summary>Теги по убыванию количества.</summary>
    public IReadOnlyList<DiaryTagCount> Tags { get; init; } = Array.Empty<DiaryTagCount>();

    /// <summary>Типы событий по убыванию количества.</summary>
    public IReadOnlyList<DiaryKindCount> EventKinds { get; init; } = Array.Empty<DiaryKindCount>();
}