using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Romance;

/// <summary>Набор романтических шкал (0…1000) с производными оценками.</summary>
/// <remarks>
/// Класс — чистые данные: значения клампятся при <see cref="Normalize"/> и при записи.
/// Производные свойства — арифметика над шкалами, без ГПСЧ и культуры.
/// </remarks>
public sealed class RomanceStats
{
    /// <summary>Число шкал.</summary>
    public const int Count = 8;

    /// <summary>Максимальное значение шкалы.</summary>
    public const int MaxValue = 1000;

    private readonly int[] _values = new int[Count];

    /// <summary>Создаёт пустые шкалы (все 0).</summary>
    public RomanceStats()
    {
    }

    /// <summary>Создаёт шкалы из массива/списка (лишние отбрасываются, недостающие — 0).</summary>
    /// <param name="values">Значения в порядке <see cref="RomanceStat"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="values"/> равен <see langword="null"/>.</exception>
    public RomanceStats(IReadOnlyList<int> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = i < values.Count ? RomanceJson.Clamp(values[i], 0, MaxValue) : 0;
        }
    }

    /// <summary>Симпатия.</summary>
    public int Affection
    {
        get => _values[(int)RomanceStat.Affection];
        set => _values[(int)RomanceStat.Affection] = RomanceJson.Clamp(value, 0, MaxValue);
    }

    /// <summary>Влечение.</summary>
    public int Attraction
    {
        get => _values[(int)RomanceStat.Attraction];
        set => _values[(int)RomanceStat.Attraction] = RomanceJson.Clamp(value, 0, MaxValue);
    }

    /// <summary>Доверие.</summary>
    public int Trust
    {
        get => _values[(int)RomanceStat.Trust];
        set => _values[(int)RomanceStat.Trust] = RomanceJson.Clamp(value, 0, MaxValue);
    }

    /// <summary>Уважение.</summary>
    public int Respect
    {
        get => _values[(int)RomanceStat.Respect];
        set => _values[(int)RomanceStat.Respect] = RomanceJson.Clamp(value, 0, MaxValue);
    }

    /// <summary>Ревность.</summary>
    public int Jealousy
    {
        get => _values[(int)RomanceStat.Jealousy];
        set => _values[(int)RomanceStat.Jealousy] = RomanceJson.Clamp(value, 0, MaxValue);
    }

    /// <summary>Обида.</summary>
    public int Grievance
    {
        get => _values[(int)RomanceStat.Grievance];
        set => _values[(int)RomanceStat.Grievance] = RomanceJson.Clamp(value, 0, MaxValue);
    }

    /// <summary>Страсть.</summary>
    public int Passion
    {
        get => _values[(int)RomanceStat.Passion];
        set => _values[(int)RomanceStat.Passion] = RomanceJson.Clamp(value, 0, MaxValue);
    }

    /// <summary>Привязанность.</summary>
    public int Attachment
    {
        get => _values[(int)RomanceStat.Attachment];
        set => _values[(int)RomanceStat.Attachment] = RomanceJson.Clamp(value, 0, MaxValue);
    }

    /// <summary>Значения шкал (копия). Присвоение клампит диапазон и выравнивает длину.</summary>
    public int[] Values
    {
        get => (int[])_values.Clone();
        set
        {
            if (value is null)
            {
                Array.Clear(_values);
                return;
            }

            for (int i = 0; i < _values.Length; i++)
            {
                _values[i] = i < value.Length ? RomanceJson.Clamp(value[i], 0, MaxValue) : 0;
            }
        }
    }

    /// <summary>Среднее симпатии, доверия и привязанности — «тепло» отношений.</summary>
    public int Warmth => (Affection + Trust + Attachment) / 3;

    /// <summary>Среднее влечения и страсти — «искра» отношений.</summary>
    public int Spark => (Attraction + Passion) / 2;

    /// <summary>Напряжение: среднее ревности и обиды.</summary>
    public int Tension => (Jealousy + Grievance) / 2;

    /// <summary>Возвращает или задаёт значение шкалы.</summary>
    /// <param name="stat">Шкала.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если шкала неизвестна.</exception>
    public int this[RomanceStat stat]
    {
        get => Get(stat);
        set => Set(stat, value);
    }

    /// <summary>Возвращает значение шкалы.</summary>
    /// <param name="stat">Шкала.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если шкала неизвестна.</exception>
    public int Get(RomanceStat stat) => _values[Validate(stat)];

    /// <summary>Задаёт значение шкалы с клэмпом 0…1000.</summary>
    /// <param name="stat">Шкала.</param>
    /// <param name="value">Значение.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если шкала неизвестна.</exception>
    public void Set(RomanceStat stat, int value) => _values[Validate(stat)] = RomanceJson.Clamp(value, 0, MaxValue);

    /// <summary>Применяет дельты с клэмпом и возвращает фактическое изменение.</summary>
    /// <param name="delta">Дельты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="delta"/> равен <see langword="null"/>.</exception>
    public RomanceStatDelta Apply(RomanceStatDelta delta)
    {
        ArgumentNullException.ThrowIfNull(delta);
        var applied = new RomanceStatDelta();
        for (int i = 0; i < Count; i++)
        {
            var stat = (RomanceStat)i;
            int before = _values[i];
            int after = RomanceJson.Clamp(before + delta.Get(stat), 0, MaxValue);
            _values[i] = after;
            applied.Set(stat, after - before);
        }

        return applied;
    }

    /// <summary>Копия набора.</summary>
    public RomanceStats Clone() => new(_values);

    /// <summary>Приводит все шкалы к диапазону 0…1000.</summary>
    public void Normalize()
    {
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = RomanceJson.Clamp(_values[i], 0, MaxValue);
        }
    }

    /// <summary>Короткое описание состояния для журнала/UI.</summary>
    public string Describe()
        => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"симпатия {Affection}, влечение {Attraction}, доверие {Trust}, уважение {Respect}, ревность {Jealousy}, обида {Grievance}, страсть {Passion}, привязанность {Attachment}");

    private static int Validate(RomanceStat stat)
    {
        int index = (int)stat;
        if (index < 0 || index >= Count)
        {
            throw new ArgumentOutOfRangeException(nameof(stat), stat, "Неизвестная романтическая шкала.");
        }

        return index;
    }
}

/// <summary>Дельты романтических шкал (−1000…+1000 каждая).</summary>
public sealed class RomanceStatDelta
{
    /// <summary>Максимальная абсолютная дельта одной шкалы.</summary>
    public const int MaxDelta = 1000;

    private readonly int[] _values = new int[RomanceStats.Count];

    /// <summary>Создаёт нулевые дельты.</summary>
    public RomanceStatDelta()
    {
    }

    /// <summary>Создаёт дельты из массива/списка (лишние отбрасываются, недостающие — 0).</summary>
    /// <param name="values">Значения в порядке <see cref="RomanceStat"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="values"/> равен <see langword="null"/>.</exception>
    public RomanceStatDelta(IReadOnlyList<int> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = i < values.Count ? RomanceJson.Clamp(values[i], -MaxDelta, MaxDelta) : 0;
        }
    }

    /// <summary>Сдвиг симпатии.</summary>
    public int Affection
    {
        get => _values[(int)RomanceStat.Affection];
        set => _values[(int)RomanceStat.Affection] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Сдвиг влечения.</summary>
    public int Attraction
    {
        get => _values[(int)RomanceStat.Attraction];
        set => _values[(int)RomanceStat.Attraction] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Сдвиг доверия.</summary>
    public int Trust
    {
        get => _values[(int)RomanceStat.Trust];
        set => _values[(int)RomanceStat.Trust] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Сдвиг уважения.</summary>
    public int Respect
    {
        get => _values[(int)RomanceStat.Respect];
        set => _values[(int)RomanceStat.Respect] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Сдвиг ревности.</summary>
    public int Jealousy
    {
        get => _values[(int)RomanceStat.Jealousy];
        set => _values[(int)RomanceStat.Jealousy] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Сдвиг обиды.</summary>
    public int Grievance
    {
        get => _values[(int)RomanceStat.Grievance];
        set => _values[(int)RomanceStat.Grievance] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Сдвиг страсти.</summary>
    public int Passion
    {
        get => _values[(int)RomanceStat.Passion];
        set => _values[(int)RomanceStat.Passion] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Сдвиг привязанности.</summary>
    public int Attachment
    {
        get => _values[(int)RomanceStat.Attachment];
        set => _values[(int)RomanceStat.Attachment] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Истина, если все дельты нулевые.</summary>
    public bool IsEmpty
    {
        get
        {
            for (int i = 0; i < _values.Length; i++)
            {
                if (_values[i] != 0)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Возвращает или задаёт дельту шкалы.</summary>
    /// <param name="stat">Шкала.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если шкала неизвестна.</exception>
    public int this[RomanceStat stat]
    {
        get => Get(stat);
        set => Set(stat, value);
    }

    /// <summary>Возвращает дельту шкалы.</summary>
    /// <param name="stat">Шкала.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если шкала неизвестна.</exception>
    public int Get(RomanceStat stat)
    {
        int index = (int)stat;
        if (index < 0 || index >= RomanceStats.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(stat), stat, "Неизвестная романтическая шкала.");
        }

        return _values[index];
    }

    /// <summary>Задаёт дельту шкалы с клэмпом −1000…+1000.</summary>
    /// <param name="stat">Шкала.</param>
    /// <param name="value">Значение.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если шкала неизвестна.</exception>
    public void Set(RomanceStat stat, int value)
    {
        int index = (int)stat;
        if (index < 0 || index >= RomanceStats.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(stat), stat, "Неизвестная романтическая шкала.");
        }

        _values[index] = RomanceJson.Clamp(value, -MaxDelta, MaxDelta);
    }

    /// <summary>Добавляет дельты другого набора и клампит результат.</summary>
    /// <param name="other">Другой набор.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public void Merge(RomanceStatDelta other)
    {
        ArgumentNullException.ThrowIfNull(other);
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = RomanceJson.Clamp(_values[i] + other._values[i], -MaxDelta, MaxDelta);
        }
    }

    /// <summary>Умножает все дельты на permille/1000 (для частичного успеха).</summary>
    /// <param name="permille">Доля 0…1000.</param>
    public void Scale(int permille)
    {
        int safe = RomanceJson.Clamp(permille, 0, 1000);
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = (int)((long)_values[i] * safe / 1000L);
        }
    }

    /// <summary>Копия набора.</summary>
    public RomanceStatDelta Clone()
    {
        var copy = new RomanceStatDelta();
        Array.Copy(_values, copy._values, _values.Length);
        return copy;
    }

    /// <summary>Клампит все дельты.</summary>
    public void Normalize()
    {
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = RomanceJson.Clamp(_values[i], -MaxDelta, MaxDelta);
        }
    }
}

/// <summary>Запись истории романтического события.</summary>
public sealed class RomanceHistoryEntry
{
    /// <summary>Игровая секунда.</summary>
    public long Second { get; set; }

    /// <summary>Источник.</summary>
    public RomanceSource Source { get; set; }

    /// <summary>Действие или <see langword="null"/>.</summary>
    public RomanceActionKind? Action { get; set; }

    /// <summary>Стадия после события.</summary>
    public RomanceStage Stage { get; set; }

    /// <summary>Короткая заметка (без личного и откровенного).</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>Копия записи.</summary>
    public RomanceHistoryEntry Clone() => new()
    {
        Second = Second,
        Source = Source,
        Action = Action,
        Stage = Stage,
        Note = Note,
    };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        Second = Math.Max(0L, Second);
        if (!RomanceJson.IsDefined(Source))
        {
            Source = RomanceSource.Action;
        }

        if (Action.HasValue && !RomanceJson.IsDefined(Action.Value))
        {
            Action = null;
        }

        if (!RomanceJson.IsDefined(Stage))
        {
            Stage = RomanceStage.Acquaintance;
        }

        Note = RomanceJson.NormalizeText(Note, RomanceJson.MaxLineLength);
    }
}

/// <summary>Запись о подарке.</summary>
public sealed class RomanceGiftRecord
{
    /// <summary>Игровая секунда.</summary>
    public long Second { get; set; }

    /// <summary>Категория.</summary>
    public RomanceGiftKind Kind { get; set; }

    /// <summary>Идентификатор предмета.</summary>
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Вкус получателя.</summary>
    public RomanceGiftTaste Taste { get; set; }

    /// <summary>Ценность подарка.</summary>
    public int Value { get; set; }

    /// <summary>Копия записи.</summary>
    public RomanceGiftRecord Clone() => new()
    {
        Second = Second,
        Kind = Kind,
        ItemId = ItemId,
        Taste = Taste,
        Value = Value,
    };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        Second = Math.Max(0L, Second);
        if (!RomanceJson.IsDefined(Kind))
        {
            Kind = RomanceGiftKind.Souvenir;
        }

        if (!RomanceJson.IsDefined(Taste))
        {
            Taste = RomanceGiftTaste.Neutral;
        }

        ItemId = RomanceJson.NormalizeText(ItemId, RomanceJson.MaxNameLength);
        Value = RomanceJson.Clamp(Value, 0, 1000000);
    }
}

/// <summary>Запись о свидании.</summary>
public sealed class RomanceDateRecord
{
    /// <summary>Игровая секунда.</summary>
    public long Second { get; set; }

    /// <summary>Место.</summary>
    public RomanceVenueKind Venue { get; set; }

    /// <summary>Занятие.</summary>
    public RomanceActivityKind Activity { get; set; }

    /// <summary>Качество свидания 0…1000.</summary>
    public int Quality { get; set; }

    /// <summary>Исход.</summary>
    public RomanceOutcome Outcome { get; set; }

    /// <summary>Копия записи.</summary>
    public RomanceDateRecord Clone() => new()
    {
        Second = Second,
        Venue = Venue,
        Activity = Activity,
        Quality = Quality,
        Outcome = Outcome,
    };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        Second = Math.Max(0L, Second);
        if (!RomanceJson.IsDefined(Venue))
        {
            Venue = RomanceVenueKind.Bar;
        }

        if (!RomanceJson.IsDefined(Activity))
        {
            Activity = RomanceActivityKind.Conversation;
        }

        if (!RomanceJson.IsDefined(Outcome))
        {
            Outcome = RomanceOutcome.Partial;
        }

        Quality = RomanceJson.Clamp(Quality, 0, 1000);
    }
}
