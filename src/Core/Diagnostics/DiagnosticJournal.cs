using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diagnostics;

/// <summary>
/// Параметры выборки записей журнала: категория, минимальный уровень, поиск и лимит.
/// </summary>
/// <remarks>
/// Поиск нечувствителен к регистру и проверяет сообщение, координаты, контекст и исключение.
/// <see cref="Limit"/> = 0 означает «без ограничения».
/// </remarks>
public sealed class DiagnosticQuery
{
    /// <summary>Категория или <see langword="null"/> для всех категорий.</summary>
    public DiagnosticCategory? Category { get; init; }

    /// <summary>Минимальный уровень (включительно) или <see langword="null"/> для всех.</summary>
    public DiagnosticLevel? MinLevel { get; init; }

    /// <summary>Подстрока поиска или <see langword="null"/>/пустая строка.</summary>
    public string? Search { get; init; }

    /// <summary>Максимум записей (0 — без ограничения).</summary>
    public int Limit { get; init; }
}

/// <summary>
/// Кольцевой буфер диагностических записей с фильтрами и счётчиками.
/// </summary>
/// <remarks>
/// <para>
/// Журнал не зависит от Godot и системных часов: время приходит через делегат
/// <c>clock</c> или явный параметр <c>timeSeconds</c>, поэтому тесты детерминированы.
/// Все операции потокобезопасны: лог может писаться из фоновых задач аудио/сети.
/// </para>
/// <para>
/// При переполнении самая старая запись вытесняется, <see cref="DroppedCount"/> растёт.
/// Записи очищаются от приватного на входе через <see cref="DiagnosticMasking"/>.
/// </para>
/// </remarks>
public sealed class DiagnosticJournal
{
    /// <summary>Ёмкость по умолчанию.</summary>
    public const int DefaultCapacity = 600;

    /// <summary>Минимальная допустимая ёмкость.</summary>
    public const int MinCapacity = 32;

    /// <summary>Максимальная допустимая ёмкость.</summary>
    public const int MaxCapacity = 4096;

    private readonly object _gate = new();
    private readonly DiagnosticEntry?[] _buffer;
    private readonly Func<double> _clock;
    private int _start;
    private int _count;
    private long _nextSequence = 1;
    private long _dropped;
    private long _totalAppended;

    /// <summary>Создаёт журнал заданной ёмкости.</summary>
    /// <param name="capacity">Ёмкость кольца; зажимается в [<see cref="MinCapacity"/>, <see cref="MaxCapacity"/>].</param>
    /// <param name="clock">Источник игрового времени/uptime в секундах; по умолчанию ноль.</param>
    public DiagnosticJournal(int capacity = DefaultCapacity, Func<double>? clock = null)
    {
        Capacity = Math.Clamp(capacity, MinCapacity, MaxCapacity);
        _buffer = new DiagnosticEntry?[Capacity];
        _clock = clock ?? (static () => 0.0);
    }

    /// <summary>Фактическая ёмкость кольцевого буфера.</summary>
    public int Capacity { get; }

    /// <summary>Сколько записей сейчас хранится.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    /// <summary>Сколько старых записей вытеснено переполнением с последней очистки.</summary>
    public long DroppedCount
    {
        get
        {
            lock (_gate)
            {
                return _dropped;
            }
        }
    }

    /// <summary>Сколько записей добавлено с последней очистки (включая вытесненные).</summary>
    public long TotalAppended
    {
        get
        {
            lock (_gate)
            {
                return _totalAppended;
            }
        }
    }

    /// <summary>
    /// Координаты, подставляемые в записи без явных координат. Полёт обновляет их при смене
    /// системы/док/посадки; меню оставляет пустыми.
    /// </summary>
    public DiagnosticCoordinates CurrentCoordinates { get; set; } = DiagnosticCoordinates.Empty;

    /// <summary>
    /// Добавляет запись, назначая номер и время. Сообщение и контекст очищаются от приватного.
    /// </summary>
    /// <param name="category">Категория.</param>
    /// <param name="level">Уровень важности.</param>
    /// <param name="message">Сообщение; пустое заменяется на «(пусто)».</param>
    /// <param name="coordinates">Координаты или <see langword="null"/> для текущих.</param>
    /// <param name="context">Дополнительные поля key=value.</param>
    /// <param name="exception">Текст исключения/стека для ошибок.</param>
    /// <param name="timeSeconds">Явное время в секундах; <see langword="null"/> — взять из часов журнала.</param>
    /// <returns>Добавленная запись с назначенными номером и временем.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> равен <see langword="null"/>.</exception>
    public DiagnosticEntry Append(
        DiagnosticCategory category,
        DiagnosticLevel level,
        string message,
        DiagnosticCoordinates? coordinates = null,
        IEnumerable<KeyValuePair<string, string>>? context = null,
        string? exception = null,
        double? timeSeconds = null)
    {
        ArgumentNullException.ThrowIfNull(message);

        double time = NormalizeTime(timeSeconds ?? SafeClock());
        DiagnosticEntry entry = Normalize(new DiagnosticEntry
        {
            TimeSeconds = time,
            Category = category,
            Level = level,
            Message = message,
            Coordinates = coordinates ?? CurrentCoordinates ?? DiagnosticCoordinates.Empty,
            Context = context is null
                ? Array.Empty<KeyValuePair<string, string>>()
                : new List<KeyValuePair<string, string>>(context),
            Exception = exception,
        });

        lock (_gate)
        {
            entry = entry with { Sequence = _nextSequence++ };
            PushLocked(entry);
            _totalAppended++;
            return entry;
        }
    }

    /// <summary>
    /// Возвращает копию записей от старых к новым (для экспорта и тестов).
    /// </summary>
    public IReadOnlyList<DiagnosticEntry> Snapshot()
    {
        lock (_gate)
        {
            var result = new List<DiagnosticEntry>(_count);
            for (int i = 0; i < _count; i++)
            {
                DiagnosticEntry? entry = _buffer[(_start + i) % Capacity];
                if (entry is not null)
                {
                    result.Add(entry);
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Выбирает записи от новых к старым с учётом фильтров.
    /// </summary>
    /// <param name="query">Фильтры; <see langword="null"/> — все записи.</param>
    /// <returns>Новый список, не связанный с буфером.</returns>
    public IReadOnlyList<DiagnosticEntry> Query(DiagnosticQuery? query = null)
    {
        DiagnosticQuery filter = query ?? new DiagnosticQuery();
        int limit = filter.Limit <= 0 ? int.MaxValue : filter.Limit;
        string search = filter.Search?.Trim() ?? string.Empty;

        lock (_gate)
        {
            var result = new List<DiagnosticEntry>(Math.Min(_count, limit == int.MaxValue ? _count : limit));
            for (int i = _count - 1; i >= 0; i--)
            {
                DiagnosticEntry? entry = _buffer[(_start + i) % Capacity];
                if (entry is null || !Matches(entry, filter, search))
                {
                    continue;
                }

                result.Add(entry);
                if (result.Count >= limit)
                {
                    break;
                }
            }

            return result;
        }
    }

    /// <summary>Сколько записей указанного уровня хранится сейчас.</summary>
    /// <param name="level">Уровень.</param>
    public int CountOf(DiagnosticLevel level)
    {
        lock (_gate)
        {
            int count = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_buffer[(_start + i) % Capacity]?.Level == level)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Сколько записей указанной категории хранится сейчас.</summary>
    /// <param name="category">Категория.</param>
    public int CountOf(DiagnosticCategory category)
    {
        lock (_gate)
        {
            int count = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_buffer[(_start + i) % Capacity]?.Category == category)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Очищает кольцо и счётчики; номера записей продолжают расти.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            Array.Clear(_buffer);
            _start = 0;
            _count = 0;
            _dropped = 0;
            _totalAppended = 0;
        }
    }

    /// <summary>
    /// Восстанавливает журнал из сохранённых записей (импорт JSON): кольцо заменяется,
    /// лишние старые записи отбрасываются, счётчик вытеснения сохраняется.
    /// </summary>
    /// <param name="entries">Записи от старых к новым.</param>
    /// <param name="droppedCount">Сколько записей было вытеснено в сохранённом состоянии.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entries"/> равен <see langword="null"/>.</exception>
    public void Restore(IEnumerable<DiagnosticEntry> entries, long droppedCount = 0)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var normalized = new List<DiagnosticEntry>();
        foreach (DiagnosticEntry entry in entries)
        {
            normalized.Add(Normalize(entry));
        }

        lock (_gate)
        {
            Array.Clear(_buffer);
            _start = 0;
            _count = 0;
            _dropped = Math.Max(0, droppedCount);
            _totalAppended = 0;
            long maxSequence = 0;
            int first = Math.Max(0, normalized.Count - Capacity);
            _dropped += first;
            for (int i = first; i < normalized.Count; i++)
            {
                DiagnosticEntry entry = normalized[i];
                if (entry.Sequence <= 0)
                {
                    entry = entry with { Sequence = ++maxSequence };
                }
                else
                {
                    maxSequence = Math.Max(maxSequence, entry.Sequence);
                }

                PushLocked(entry);
                _totalAppended++;
            }

            _nextSequence = Math.Max(_nextSequence, maxSequence + 1);
        }
    }

    private void PushLocked(DiagnosticEntry entry)
    {
        if (_count < Capacity)
        {
            _buffer[(_start + _count) % Capacity] = entry;
            _count++;
            return;
        }

        _buffer[_start] = entry;
        _start = (_start + 1) % Capacity;
        _dropped++;
    }

    private static bool Matches(DiagnosticEntry entry, DiagnosticQuery filter, string search)
    {
        if (filter.Category is { } category && entry.Category != category)
        {
            return false;
        }

        if (filter.MinLevel is { } minLevel && entry.Level < minLevel)
        {
            return false;
        }

        if (search.Length == 0)
        {
            return true;
        }

        if (entry.Message.Contains(search, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (entry.Coordinates.ToDisplayText().Contains(search, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (entry.Exception is not null
            && entry.Exception.Contains(search, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        for (int i = 0; i < entry.Context.Count; i++)
        {
            KeyValuePair<string, string> pair = entry.Context[i];
            if (pair.Key.Contains(search, StringComparison.OrdinalIgnoreCase)
                || pair.Value.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private DiagnosticEntry Normalize(DiagnosticEntry entry)
    {
        string message = DiagnosticMasking.Mask(entry.Message);
        if (message.Length == 0)
        {
            message = "(пусто)";
        }

        DiagnosticCoordinates coordinates = entry.Coordinates ?? DiagnosticCoordinates.Empty;
        var maskedCoordinates = new DiagnosticCoordinates(
            DiagnosticMasking.Mask(coordinates.Galaxy, 64),
            DiagnosticMasking.Mask(coordinates.Sector, 64),
            DiagnosticMasking.Mask(coordinates.System, 96),
            DiagnosticMasking.Mask(coordinates.Planet, 96));

        return entry with
        {
            TimeSeconds = NormalizeTime(entry.TimeSeconds),
            Message = message,
            Coordinates = maskedCoordinates.IsEmpty ? DiagnosticCoordinates.Empty : maskedCoordinates,
            Context = DiagnosticMasking.MaskContext(entry.Context),
            Exception = entry.Exception is null ? null : DiagnosticMasking.Mask(entry.Exception, 800),
        };
    }

    private double SafeClock()
    {
        try
        {
            return _clock();
        }
        catch (Exception)
        {
            return 0.0;
        }
    }

    private static double NormalizeTime(double value)
    {
        if (!double.IsFinite(value) || value < 0.0)
        {
            return 0.0;
        }

        return value;
    }
}