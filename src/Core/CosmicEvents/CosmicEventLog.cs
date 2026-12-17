using System;
using System.Collections.Generic;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Запись журнала космических событий: событие, адрес, время, канал наблюдения и текст.
/// </summary>
/// <param name="EventId">Идентификатор события.</param>
/// <param name="TypeId">Идентификатор типа.</param>
/// <param name="Title">Название.</param>
/// <param name="Address">Адрес события.</param>
/// <param name="StartSecond">Начало события, игровые секунды.</param>
/// <param name="ObservedSecond">Момент наблюдения/записи, игровые секунды.</param>
/// <param name="Channels">Каналы, по которым событие стало известно.</param>
/// <param name="DangerLevel">Уровень опасности 0..5.</param>
/// <param name="Text">Текст записи.</param>
public sealed record CosmicEventLogEntry(
    ulong EventId,
    string TypeId,
    string Title,
    CosmicEventAddress Address,
    long StartSecond,
    long ObservedSecond,
    CosmicEventObservability Channels,
    int DangerLevel,
    string Text)
{
    /// <summary>Проверяет инварианты записи журнала.</summary>
    /// <exception cref="ArgumentException">Если обязательные строки/адрес пусты.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время или опасность вне диапазона.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(TypeId) || string.IsNullOrWhiteSpace(Title))
        {
            throw new ArgumentException("Тип и название записи журнала обязательны.", nameof(TypeId));
        }

        ArgumentNullException.ThrowIfNull(Address);
        if (StartSecond < 0 || ObservedSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(StartSecond), StartSecond, "Время записи журнала не может быть отрицательным.");
        }

        if (Channels == CosmicEventObservability.None)
        {
            throw new ArgumentException("Запись журнала должна иметь канал наблюдения.", nameof(Channels));
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }
    }
}

/// <summary>
/// Кольцевой журнал космических событий: хранит последние записи и отбрасывает дубликаты.
/// </summary>
/// <remarks>
/// Журнал — отдельный презентационный слой: он не входит в снимок мира, но сохраняется в
/// <see cref="CosmicEventState"/>, чтобы игрок видел историю после загрузки.
/// </remarks>
public sealed class CosmicEventLog
{
    /// <summary>Максимальное число записей журнала.</summary>
    public const int MaxEntries = 128;

    /// <summary>Максимальная длина текста записи, символы.</summary>
    public const int MaxTextLength = 240;

    private readonly List<CosmicEventLogEntry> _entries = new(MaxEntries);

    /// <summary>Число записей в журнале.</summary>
    public int Count => _entries.Count;

    /// <summary>Записи от старых к новым.</summary>
    public IReadOnlyList<CosmicEventLogEntry> Entries => _entries;

    /// <summary>
    /// Записывает наблюдение события; повторная запись того же события игнорируется.
    /// </summary>
    /// <param name="instance">Событие.</param>
    /// <param name="observation">Наблюдение.</param>
    /// <param name="observedSecond">Момент записи, игровые секунды.</param>
    /// <returns><see langword="true"/>, если запись добавлена впервые.</returns>
    /// <exception cref="ArgumentNullException">Если событие или наблюдение равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время записи отрицательно.</exception>
    public bool Record(CosmicEventInstance instance, CosmicEventObservation observation, long observedSecond)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(observation);
        if (observedSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(observedSecond), observedSecond, "Время записи не может быть отрицательным.");
        }

        var entry = new CosmicEventLogEntry(
            instance.Id,
            instance.TypeId,
            instance.Title,
            instance.Address,
            instance.StartSecond,
            observedSecond,
            observation.Channels,
            instance.DangerLevel,
            Trim(observation.JournalText));
        return Add(entry);
    }

    /// <summary>Добавляет готовую запись журнала (для восстановления/тестов).</summary>
    /// <param name="entry">Запись.</param>
    /// <returns><see langword="true"/>, если запись добавлена впервые.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public bool Add(CosmicEventLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        entry.Validate();
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].EventId == entry.EventId)
            {
                return false;
            }
        }

        _entries.Add(entry with { Text = Trim(entry.Text) });
        TrimOverflow();
        return true;
    }

    /// <summary>Есть ли в журнале событие с заданным идентификатором.</summary>
    /// <param name="eventId">Идентификатор события.</param>
    public bool Contains(ulong eventId)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].EventId == eventId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Очищает журнал.</summary>
    public void Clear() => _entries.Clear();

    /// <summary>Копия записей журнала.</summary>
    public CosmicEventLogEntry[] CaptureEntries() => _entries.ToArray();

    /// <summary>Восстанавливает журнал из записей (старые → новые, дубликаты отбрасываются).</summary>
    /// <param name="entries">Записи журнала.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entries"/> равен <see langword="null"/>.</exception>
    public void Restore(IEnumerable<CosmicEventLogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _entries.Clear();
        foreach (CosmicEventLogEntry entry in entries)
        {
            Add(entry);
        }
    }

    /// <summary>Строки журнала для UI/новостей.</summary>
    public IReadOnlyList<string> ToLines()
    {
        var lines = new string[_entries.Count];
        for (int i = 0; i < _entries.Count; i++)
        {
            lines[i] = CosmicEventText.LogLine(_entries[i]);
        }

        return lines;
    }

    private void TrimOverflow()
    {
        while (_entries.Count > MaxEntries)
        {
            _entries.RemoveAt(0);
        }
    }

    private static string Trim(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string trimmed = text.Trim();
        return trimmed.Length <= MaxTextLength ? trimmed : trimmed.Substring(0, MaxTextLength);
    }
}
