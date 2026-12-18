using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Хранилище записей дневника: CRUD, поиск, фильтры, закрепление, ротация и статистика.
/// </summary>
/// <remarks>
/// <para>
/// Хранилище держит записи в порядке добавления (старые → новые), наружу отдаёт копии.
/// Ёмкость ограничена (<see cref="MinCapacity"/>…<see cref="MaxCapacity"/>): при переполнении
/// вытесняется самая старая незакреплённая запись; закреплённые вытесняются только если
/// незакреплённых уже нет. Все операции детерминированы и не зависят от системных часов —
/// игровое время приходит в самой записи.
/// </para>
/// <para>
/// Хранилище не знает о UI, сети и снимке мира. Сохранение выполняет
/// <see cref="DiarySaveState"/>, который забирает копию записей через
/// <see cref="CaptureEntries"/>.
/// </para>
/// </remarks>
public sealed class DiaryStore
{
    /// <summary>Ёмкость по умолчанию.</summary>
    public const int DefaultCapacity = 400;

    /// <summary>Минимальная ёмкость.</summary>
    public const int MinCapacity = 32;

    /// <summary>Максимальная ёмкость.</summary>
    public const int MaxCapacity = 2_000;

    private readonly List<DiaryEntry> _entries = new(64);
    private readonly HashSet<ulong> _ids = new();
    private ulong _nextId = 1;
    private long _addedTotal;
    private long _droppedTotal;

    /// <summary>Создаёт пустое хранилище заданной ёмкости.</summary>
    /// <param name="capacity">Ёмкость (зажимается в <see cref="MinCapacity"/>…<see cref="MaxCapacity"/>).</param>
    public DiaryStore(int capacity = DefaultCapacity)
    {
        Capacity = Math.Clamp(capacity, MinCapacity, MaxCapacity);
    }

    /// <summary>Текущая ёмкость хранилища.</summary>
    public int Capacity { get; private set; }

    /// <summary>Сколько записей хранится сейчас.</summary>
    public int Count => _entries.Count;

    /// <summary>Сколько записей закреплено.</summary>
    public int PinnedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].IsPinned)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Сколько записей добавлено за всё время (включая вытесненные).</summary>
    public long AddedTotal => _addedTotal;

    /// <summary>Сколько записей вытеснено ротацией за всё время.</summary>
    public long DroppedTotal => _droppedTotal;

    /// <summary>Следующий свободный идентификатор.</summary>
    public ulong NextId => _nextId;

    /// <summary>Меняет ёмкость и сразу усекает хранилище при необходимости.</summary>
    /// <param name="capacity">Новая ёмкость (зажимается в допустимый диапазон).</param>
    public void SetCapacity(int capacity)
    {
        Capacity = Math.Clamp(capacity, MinCapacity, MaxCapacity);
        Trim();
    }

    /// <summary>Резервирует идентификатор для новой записи.</summary>
    /// <returns>Уникальный идентификатор, который ещё не встречается в хранилище.</returns>
    public ulong ReserveId()
    {
        SeekFreeId();
        ulong id = _nextId;
        _nextId = _nextId == ulong.MaxValue ? 1UL : _nextId + 1UL;
        return id;
    }

    /// <summary>
    /// Добавляет запись: нормализует, проверяет, вставляет и при переполнении вытесняет старые.
    /// </summary>
    /// <param name="entry">Запись дневника.</param>
    /// <returns>Сохранённая нормализованная копия записи.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если идентификатор уже существует.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если запись не проходит проверку.</exception>
    public DiaryEntry Add(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        DiaryEntry normalized = Prepare(entry);
        if (!_ids.Add(normalized.Id))
        {
            throw new ArgumentException($"Запись с идентификатором {normalized.Id} уже существует.", nameof(entry));
        }

        _entries.Add(normalized);
        _addedTotal++;
        if (normalized.Id >= _nextId)
        {
            _nextId = normalized.Id == ulong.MaxValue ? ulong.MaxValue : normalized.Id + 1UL;
        }

        Trim();
        return normalized;
    }

    /// <summary>Пытается добавить запись, не выбрасывая исключений на некорректных данных.</summary>
    /// <param name="entry">Запись дневника (может быть <see langword="null"/>).</param>
    /// <param name="stored">Сохранённая копия или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если запись добавлена.</returns>
    public bool TryAdd(DiaryEntry? entry, out DiaryEntry? stored)
    {
        stored = null;
        if (entry == null || _ids.Contains(entry.Id))
        {
            return false;
        }

        try
        {
            stored = Add(entry);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Возвращает запись по идентификатору или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор записи.</param>
    public DiaryEntry? Get(ulong id)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Id == id)
            {
                return _entries[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Изменяет запись через функцию-преобразователь, сохраняя идентификатор.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="transform">Преобразование записи (например, <c>e =&gt; e with { Title = "…" }</c>).</param>
    /// <param name="result">Новая версия записи или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если запись найдена и обновлена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="transform"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если преобразование вернуло <see langword="null"/> или сменило идентификатор.</exception>
    public bool Update(ulong id, Func<DiaryEntry, DiaryEntry> transform, out DiaryEntry? result)
    {
        ArgumentNullException.ThrowIfNull(transform);
        result = null;
        int index = IndexOf(id);
        if (index < 0)
        {
            return false;
        }

        DiaryEntry current = _entries[index];
        DiaryEntry? changed = transform(current);
        if (changed == null)
        {
            throw new ArgumentException("Преобразование записи вернуло null.", nameof(transform));
        }

        if (changed.Id != id)
        {
            throw new ArgumentException("Преобразование не может менять идентификатор записи.", nameof(transform));
        }

        DiaryEntry normalized = Prepare(changed);
        _entries[index] = normalized;
        result = normalized;
        return true;
    }

    /// <summary>Закрепляет или открепляет запись.</summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="pinned">Новое состояние закрепления.</param>
    /// <returns><see langword="true"/>, если запись найдена.</returns>
    public bool SetPinned(ulong id, bool pinned)
    {
        int index = IndexOf(id);
        if (index < 0)
        {
            return false;
        }

        _entries[index] = _entries[index] with { IsPinned = pinned };
        return true;
    }

    /// <summary>Удаляет запись по идентификатору.</summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <returns><see langword="true"/>, если запись была удалена.</returns>
    public bool Remove(ulong id)
    {
        int index = IndexOf(id);
        if (index < 0)
        {
            return false;
        }

        _entries.RemoveAt(index);
        _ids.Remove(id);
        return true;
    }

    /// <summary>Удаляет все записи, подходящие под предикат.</summary>
    /// <param name="predicate">Условие удаления.</param>
    /// <returns>Сколько записей удалено.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="predicate"/> равен <see langword="null"/>.</exception>
    public int RemoveWhere(Func<DiaryEntry, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        int removed = 0;
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            if (predicate(_entries[i]))
            {
                _ids.Remove(_entries[i].Id);
                _entries.RemoveAt(i);
                removed++;
            }
        }

        return removed;
    }

    /// <summary>Очищает записи; счётчики добавления/вытеснения сохраняются как история.</summary>
    public void Clear()
    {
        _entries.Clear();
        _ids.Clear();
    }

    /// <summary>Возвращает копию всех записей в порядке добавления (старые → новые).</summary>
    public IReadOnlyList<DiaryEntry> CaptureEntries() => _entries.ToArray();

    /// <summary>Ищет записи по условиям и сортирует результат.</summary>
    /// <param name="query">Условия выборки (по умолчанию все записи, новые первыми).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="query"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<DiaryEntry> Query(DiaryQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var result = new List<DiaryEntry>(Math.Min(_entries.Count, 64));
        for (int i = 0; i < _entries.Count; i++)
        {
            if (query.Matches(_entries[i]))
            {
                result.Add(_entries[i]);
            }
        }

        Comparison<DiaryEntry>? comparison = query.Sort switch
        {
            DiarySortOrder.NewestFirst => CompareNewestFirst,
            DiarySortOrder.OldestFirst => CompareOldestFirst,
            DiarySortOrder.ImportanceFirst => CompareImportanceFirst,
            DiarySortOrder.TitleFirst => CompareTitleFirst,
            _ => null,
        };
        if (comparison != null)
        {
            result.Sort(comparison);
        }

        if (query.Limit > 0 && result.Count > query.Limit)
        {
            result.RemoveRange(query.Limit, result.Count - query.Limit);
        }

        return result.ToArray();
    }

    /// <summary>Ищет запись с указанным отпечатком события (для дедупа автозаписей).</summary>
    /// <param name="fingerprint">Отпечаток события.</param>
    public DiaryEntry? FindByFingerprint(ulong fingerprint)
    {
        if (fingerprint == 0UL)
        {
            return null;
        }

        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            if (_entries[i].Fingerprint == fingerprint)
            {
                return _entries[i];
            }
        }

        return null;
    }

    /// <summary>Есть ли в дневнике запись с таким отпечатком события.</summary>
    /// <param name="fingerprint">Отпечаток события.</param>
    public bool ContainsFingerprint(ulong fingerprint) => FindByFingerprint(fingerprint) != null;

    /// <summary>Собирает статистику по текущим записям.</summary>
    public DiaryStatistics Statistics()
    {
        int manual = 0;
        int auto = 0;
        int pinned = 0;
        int major = 0;
        long oldest = 0L;
        long newest = 0L;
        var tagCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var kindCounts = new Dictionary<DiaryEventKind, int>();
        var systems = new HashSet<ulong>();

        for (int i = 0; i < _entries.Count; i++)
        {
            DiaryEntry entry = _entries[i];
            if (entry.Kind == DiaryEntryKind.Manual)
            {
                manual++;
            }
            else
            {
                auto++;
            }

            if (entry.IsPinned)
            {
                pinned++;
            }

            if (entry.Importance >= DiaryImportance.Major)
            {
                major++;
            }

            if (i == 0 || entry.GameSecond < oldest)
            {
                oldest = entry.GameSecond;
            }

            if (i == 0 || entry.GameSecond > newest)
            {
                newest = entry.GameSecond;
            }

            if (entry.Place.HasSystem)
            {
                systems.Add(DiarySeeds.PackPlace(
                    entry.Place.GalaxyIndex,
                    entry.Place.SectorIndex,
                    entry.Place.SystemIndex,
                    -1,
                    -1));
            }

            for (int t = 0; t < entry.Tags.Count; t++)
            {
                tagCounts.TryGetValue(entry.Tags[t], out int tagCount);
                tagCounts[entry.Tags[t]] = tagCount + 1;
            }

            if (entry.EventKind.HasValue)
            {
                kindCounts.TryGetValue(entry.EventKind.Value, out int kindCount);
                kindCounts[entry.EventKind.Value] = kindCount + 1;
            }
        }

        var tags = new List<DiaryTagCount>(tagCounts.Count);
        foreach (KeyValuePair<string, int> pair in tagCounts)
        {
            tags.Add(new DiaryTagCount(pair.Key, pair.Value));
        }

        tags.Sort(static (left, right) =>
        {
            int byCount = right.Count.CompareTo(left.Count);
            return byCount != 0 ? byCount : string.CompareOrdinal(left.Tag, right.Tag);
        });

        var kinds = new List<DiaryKindCount>(kindCounts.Count);
        foreach (KeyValuePair<DiaryEventKind, int> pair in kindCounts)
        {
            kinds.Add(new DiaryKindCount(pair.Key, pair.Value));
        }

        kinds.Sort(static (left, right) =>
        {
            int byCount = right.Count.CompareTo(left.Count);
            return byCount != 0 ? byCount : left.Kind.CompareTo(right.Kind);
        });

        return new DiaryStatistics
        {
            Total = _entries.Count,
            Manual = manual,
            Auto = auto,
            Pinned = pinned,
            MajorOrHistoric = major,
            DroppedTotal = _droppedTotal,
            AddedTotal = _addedTotal,
            OldestSecond = _entries.Count == 0 ? 0L : oldest,
            NewestSecond = _entries.Count == 0 ? 0L : newest,
            DistinctSystems = systems.Count,
            Tags = tags.ToArray(),
            EventKinds = kinds.ToArray(),
        };
    }

    /// <summary>
    /// Восстанавливает хранилище из сохранённых записей, пропуская битые и дублирующиеся.
    /// </summary>
    /// <param name="entries">Записи в порядке сохранения (старые → новые).</param>
    /// <param name="capacity">Ёмкость.</param>
    /// <param name="nextId">Следующий идентификатор (0 — вычислить по максимуму).</param>
    /// <param name="addedTotal">Сохранённый счётчик добавлений.</param>
    /// <param name="droppedTotal">Сохранённый счётчик вытеснений.</param>
    public static DiaryStore Restore(
        IEnumerable<DiaryEntry>? entries,
        int capacity,
        ulong nextId,
        long addedTotal,
        long droppedTotal)
    {
        var store = new DiaryStore(capacity)
        {
            _addedTotal = Math.Max(0L, addedTotal),
            _droppedTotal = Math.Max(0L, droppedTotal),
        };
        ulong maxId = 0UL;
        if (entries != null)
        {
            foreach (DiaryEntry? entry in entries)
            {
                if (entry == null || entry.Id == 0UL || store._ids.Contains(entry.Id))
                {
                    continue;
                }

                if (!store.TryAdd(entry, out _))
                {
                    continue;
                }

                if (entry.Id > maxId)
                {
                    maxId = entry.Id;
                }
            }
        }

        ulong computed = maxId == ulong.MaxValue ? 1UL : maxId + 1UL;
        store._nextId = Math.Max(Math.Max(1UL, nextId), computed);
        store.SeekFreeId();

        // Счётчики — часть истории дневника: восстановление не должно их «накручивать».
        store._addedTotal = Math.Max(0L, addedTotal);
        store._droppedTotal = Math.Max(store._droppedTotal, Math.Max(0L, droppedTotal));
        return store;
    }

    private DiaryEntry Prepare(DiaryEntry entry)
    {
        DiaryEntry normalized = entry.Normalized();
        if (normalized.Seed == 0UL)
        {
            normalized = normalized with { Seed = DiarySeeds.Mix(normalized.Id * 0x9E3779B97F4A7C15UL) };
        }

        normalized.Validate();
        return normalized;
    }

    private int IndexOf(ulong id)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    // Переполнение ulong.MaxValue не должно давать 0 или уже занятый идентификатор.
    private void SeekFreeId()
    {
        if (_nextId == 0UL)
        {
            _nextId = 1UL;
        }

        while (_ids.Contains(_nextId))
        {
            _nextId = _nextId == ulong.MaxValue ? 1UL : _nextId + 1UL;
        }
    }

    private void Trim()
    {
        while (_entries.Count > Capacity)
        {
            int victim = -1;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (victim < 0 || IsMoreExpendable(_entries[i], _entries[victim]))
                {
                    victim = i;
                }
            }

            if (victim < 0)
            {
                break;
            }

            _ids.Remove(_entries[victim].Id);
            _entries.RemoveAt(victim);
            _droppedTotal++;
        }
    }

    // Незакреплённая запись вытесняется раньше закреплённой; при равенстве — та, что старше.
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

    private static int CompareNewestFirst(DiaryEntry left, DiaryEntry right)
    {
        int byTime = right.GameSecond.CompareTo(left.GameSecond);
        return byTime != 0 ? byTime : right.Id.CompareTo(left.Id);
    }

    private static int CompareOldestFirst(DiaryEntry left, DiaryEntry right)
    {
        int byTime = left.GameSecond.CompareTo(right.GameSecond);
        return byTime != 0 ? byTime : left.Id.CompareTo(right.Id);
    }

    private static int CompareImportanceFirst(DiaryEntry left, DiaryEntry right)
    {
        int byImportance = right.Importance.CompareTo(left.Importance);
        if (byImportance != 0)
        {
            return byImportance;
        }

        int byScore = right.ImportanceScore.CompareTo(left.ImportanceScore);
        return byScore != 0 ? byScore : CompareNewestFirst(left, right);
    }

    private static int CompareTitleFirst(DiaryEntry left, DiaryEntry right)
    {
        int byTitle = string.CompareOrdinal(left.Title, right.Title);
        return byTitle != 0 ? byTitle : CompareNewestFirst(left, right);
    }
}