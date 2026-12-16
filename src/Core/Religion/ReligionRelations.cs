using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Religion;

/// <summary>Отношение одной религии к другой (симметричная запись пары).</summary>
public sealed class ReligionRelationEntry
{
    /// <summary>Идентификатор первой религии (меньший в паре).</summary>
    public ulong FirstId { get; set; }

    /// <summary>Идентификатор второй религии (больший в паре).</summary>
    public ulong SecondId { get; set; }

    /// <summary>Стойка отношения.</summary>
    public ReligionRelationKind Kind { get; set; } = ReligionRelationKind.Neutral;

    /// <summary>Счёт отношения −1000…+1000.</summary>
    public int Score { get; set; }

    /// <summary>Признак раскола: отношения испорчены схизмой.</summary>
    public bool IsSchism { get; set; }

    /// <summary>Короткое обоснование отношения.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>День, когда отношение установлено или изменено.</summary>
    public long SinceDay { get; set; }

    /// <summary>Создаёт пустое отношение.</summary>
    public ReligionRelationEntry()
    {
    }

    /// <summary>Создаёт отношение с явными параметрами.</summary>
    /// <param name="firstId">Первая религия.</param>
    /// <param name="secondId">Вторая религия.</param>
    /// <param name="score">Счёт отношения.</param>
    /// <param name="kind">Стойка отношения.</param>
    /// <param name="reason">Обоснование.</param>
    /// <param name="sinceDay">День установления.</param>
    public ReligionRelationEntry(
        ulong firstId,
        ulong secondId,
        int score,
        ReligionRelationKind kind,
        string reason,
        long sinceDay)
    {
        FirstId = firstId;
        SecondId = secondId;
        Score = score;
        Kind = kind;
        Reason = reason;
        SinceDay = sinceDay;
    }

    /// <summary>Копия отношения.</summary>
    public ReligionRelationEntry Clone() => new()
    {
        FirstId = FirstId,
        SecondId = SecondId,
        Kind = Kind,
        Score = Score,
        IsSchism = IsSchism,
        Reason = Reason,
        SinceDay = SinceDay,
    };

    /// <summary>Нормализует отношение: порядок пары, перечисление, счёт и строки.</summary>
    public void Normalize()
    {
        if (FirstId > SecondId)
        {
            (FirstId, SecondId) = (SecondId, FirstId);
        }

        if (FirstId == SecondId)
        {
            SecondId = 0UL;
        }

        if (!Enum.IsDefined(Kind))
        {
            Kind = ReligionRelationKind.Neutral;
        }

        Score = Math.Clamp(Score, -1000, 1000);
        Kind = ReligionRelationsRules.KindFromScore(Score);
        Reason = ReligionTextRules.Limit(Reason, 96, string.Empty);
    }
}

/// <summary>Правила вывода отношений между религиями.</summary>
public static class ReligionRelationsRules
{
    /// <summary>Переводит счёт отношения в стойку.</summary>
    /// <param name="score">Счёт −1000…+1000.</param>
    public static ReligionRelationKind KindFromScore(int score) => score switch
    {
        >= 600 => ReligionRelationKind.Allied,
        >= 300 => ReligionRelationKind.Friendly,
        >= -99 => ReligionRelationKind.Neutral,
        >= -299 => ReligionRelationKind.Cold,
        >= -599 => ReligionRelationKind.Hostile,
        _ => ReligionRelationKind.Anathema,
    };

    /// <summary>
    /// Базовая симметричная стойка двух архетипов до поправок мира и истории.
    /// </summary>
    /// <param name="first">Первый архетип.</param>
    /// <param name="second">Второй архетип.</param>
    public static int BaseScore(ReligionArchetype first, ReligionArchetype second)
    {
        if (first == second)
        {
            return first switch
            {
                ReligionArchetype.Monotheism => -300,
                ReligionArchetype.Polytheism => 350,
                ReligionArchetype.Animism => 400,
                ReligionArchetype.AncestorCult => 400,
                ReligionArchetype.ArchitectCult => 450,
                ReligionArchetype.MachineCult => 400,
                ReligionArchetype.VoidCult => 350,
                ReligionArchetype.ScientificAtheism => 350,
                ReligionArchetype.Syncretism => 450,
                ReligionArchetype.MysteryCult => 400,
                ReligionArchetype.HeroCult => 400,
                _ => 400,
            };
        }

        ReligionArchetype low = (int)first < (int)second ? first : second;
        ReligionArchetype high = (int)first < (int)second ? second : first;
        return (low, high) switch
        {
            (ReligionArchetype.Monotheism, ReligionArchetype.Polytheism) => -250,
            (ReligionArchetype.Monotheism, ReligionArchetype.Animism) => -150,
            (ReligionArchetype.Monotheism, ReligionArchetype.AncestorCult) => -100,
            (ReligionArchetype.Monotheism, ReligionArchetype.ArchitectCult) => -400,
            (ReligionArchetype.Monotheism, ReligionArchetype.MachineCult) => -200,
            (ReligionArchetype.Monotheism, ReligionArchetype.VoidCult) => -500,
            (ReligionArchetype.Monotheism, ReligionArchetype.ScientificAtheism) => -450,
            (ReligionArchetype.Monotheism, ReligionArchetype.Syncretism) => -150,
            (ReligionArchetype.Monotheism, ReligionArchetype.MysteryCult) => -250,
            (ReligionArchetype.Monotheism, ReligionArchetype.HeroCult) => -200,
            (ReligionArchetype.Monotheism, ReligionArchetype.PilgrimWay) => -100,

            (ReligionArchetype.Polytheism, ReligionArchetype.Animism) => 150,
            (ReligionArchetype.Polytheism, ReligionArchetype.AncestorCult) => 200,
            (ReligionArchetype.Polytheism, ReligionArchetype.ArchitectCult) => 100,
            (ReligionArchetype.Polytheism, ReligionArchetype.MachineCult) => -100,
            (ReligionArchetype.Polytheism, ReligionArchetype.VoidCult) => -150,
            (ReligionArchetype.Polytheism, ReligionArchetype.ScientificAtheism) => -200,
            (ReligionArchetype.Polytheism, ReligionArchetype.Syncretism) => 300,
            (ReligionArchetype.Polytheism, ReligionArchetype.MysteryCult) => 100,
            (ReligionArchetype.Polytheism, ReligionArchetype.HeroCult) => 250,
            (ReligionArchetype.Polytheism, ReligionArchetype.PilgrimWay) => 200,

            (ReligionArchetype.Animism, ReligionArchetype.AncestorCult) => 250,
            (ReligionArchetype.Animism, ReligionArchetype.ArchitectCult) => 0,
            (ReligionArchetype.Animism, ReligionArchetype.MachineCult) => -100,
            (ReligionArchetype.Animism, ReligionArchetype.VoidCult) => 0,
            (ReligionArchetype.Animism, ReligionArchetype.ScientificAtheism) => -100,
            (ReligionArchetype.Animism, ReligionArchetype.Syncretism) => 200,
            (ReligionArchetype.Animism, ReligionArchetype.MysteryCult) => 100,
            (ReligionArchetype.Animism, ReligionArchetype.HeroCult) => 0,
            (ReligionArchetype.Animism, ReligionArchetype.PilgrimWay) => 200,

            (ReligionArchetype.AncestorCult, ReligionArchetype.ArchitectCult) => -100,
            (ReligionArchetype.AncestorCult, ReligionArchetype.MachineCult) => -50,
            (ReligionArchetype.AncestorCult, ReligionArchetype.VoidCult) => -200,
            (ReligionArchetype.AncestorCult, ReligionArchetype.ScientificAtheism) => -250,
            (ReligionArchetype.AncestorCult, ReligionArchetype.Syncretism) => 100,
            (ReligionArchetype.AncestorCult, ReligionArchetype.MysteryCult) => 0,
            (ReligionArchetype.AncestorCult, ReligionArchetype.HeroCult) => 300,
            (ReligionArchetype.AncestorCult, ReligionArchetype.PilgrimWay) => 100,

            (ReligionArchetype.ArchitectCult, ReligionArchetype.MachineCult) => 500,
            (ReligionArchetype.ArchitectCult, ReligionArchetype.VoidCult) => -400,
            (ReligionArchetype.ArchitectCult, ReligionArchetype.ScientificAtheism) => -350,
            (ReligionArchetype.ArchitectCult, ReligionArchetype.Syncretism) => 0,
            (ReligionArchetype.ArchitectCult, ReligionArchetype.MysteryCult) => 100,
            (ReligionArchetype.ArchitectCult, ReligionArchetype.HeroCult) => 150,
            (ReligionArchetype.ArchitectCult, ReligionArchetype.PilgrimWay) => 300,

            (ReligionArchetype.MachineCult, ReligionArchetype.VoidCult) => -200,
            (ReligionArchetype.MachineCult, ReligionArchetype.ScientificAtheism) => 250,
            (ReligionArchetype.MachineCult, ReligionArchetype.Syncretism) => 50,
            (ReligionArchetype.MachineCult, ReligionArchetype.MysteryCult) => 0,
            (ReligionArchetype.MachineCult, ReligionArchetype.HeroCult) => 100,
            (ReligionArchetype.MachineCult, ReligionArchetype.PilgrimWay) => 0,

            (ReligionArchetype.VoidCult, ReligionArchetype.ScientificAtheism) => -150,
            (ReligionArchetype.VoidCult, ReligionArchetype.Syncretism) => 100,
            (ReligionArchetype.VoidCult, ReligionArchetype.MysteryCult) => 350,
            (ReligionArchetype.VoidCult, ReligionArchetype.HeroCult) => -50,
            (ReligionArchetype.VoidCult, ReligionArchetype.PilgrimWay) => 0,

            (ReligionArchetype.ScientificAtheism, ReligionArchetype.Syncretism) => -100,
            (ReligionArchetype.ScientificAtheism, ReligionArchetype.MysteryCult) => -300,
            (ReligionArchetype.ScientificAtheism, ReligionArchetype.HeroCult) => -200,
            (ReligionArchetype.ScientificAtheism, ReligionArchetype.PilgrimWay) => -100,

            (ReligionArchetype.Syncretism, ReligionArchetype.MysteryCult) => 150,
            (ReligionArchetype.Syncretism, ReligionArchetype.HeroCult) => 100,
            (ReligionArchetype.Syncretism, ReligionArchetype.PilgrimWay) => 250,

            (ReligionArchetype.MysteryCult, ReligionArchetype.HeroCult) => 0,
            (ReligionArchetype.MysteryCult, ReligionArchetype.PilgrimWay) => 100,

            (ReligionArchetype.HeroCult, ReligionArchetype.PilgrimWay) => 200,
            _ => 0,
        };
    }

    /// <summary>Возвращает общее обоснование стойки.</summary>
    /// <param name="kind">Стойка отношения.</param>
    public static string ReasonFor(ReligionRelationKind kind) => kind switch
    {
        ReligionRelationKind.Allied => "общий обряд и обмен паломниками",
        ReligionRelationKind.Friendly => "мирное соседство и общая десятина",
        ReligionRelationKind.Neutral => "нейтралитет и редкие контакты",
        ReligionRelationKind.Cold => "спор о догматах",
        ReligionRelationKind.Hostile => "взаимные проклятия и закрытые храмы",
        ReligionRelationKind.Anathema => "анафема и охота на сторонников",
        _ => "неопределённое отношение",
    };

    /// <summary>Проверяет, склонны ли архетипы к расколу между собой.</summary>
    /// <param name="first">Первый архетип.</param>
    /// <param name="second">Второй архетип.</param>
    public static bool IsSchismProne(ReligionArchetype first, ReligionArchetype second)
        => first == second && first is ReligionArchetype.Monotheism or ReligionArchetype.ArchitectCult
            or ReligionArchetype.MachineCult or ReligionArchetype.ScientificAtheism;
}

/// <summary>Матрица отношений между религиями мира.</summary>
/// <remarks>
/// Пары хранятся в каноническом порядке (меньший идентификатор первым), поэтому
/// <c>Get(a, b)</c> и <c>Get(b, a)</c> возвращают одну запись. Порядок выдачи
/// детерминирован: сортировка по паре идентификаторов.
/// </remarks>
public sealed class ReligionRelations
{
    /// <summary>Максимальное число записей матрицы.</summary>
    public const int MaxEntries = 4096;

    private readonly List<ReligionRelationEntry> _entries = new();

    /// <summary>Записи матрицы в детерминированном порядке.</summary>
    public IReadOnlyList<ReligionRelationEntry> Entries => _entries;

    /// <summary>Число записей матрицы.</summary>
    public int Count => _entries.Count;

    /// <summary>Строит матрицу базовых отношений для набора религий.</summary>
    /// <param name="religions">Религии мира.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religions"/> равен <see langword="null"/>.</exception>
    public static ReligionRelations Build(IEnumerable<ReligionDef> religions)
    {
        ArgumentNullException.ThrowIfNull(religions);
        var list = new List<ReligionDef>();
        foreach (ReligionDef religion in religions)
        {
            if (religion is not null)
            {
                list.Add(religion);
            }
        }

        var relations = new ReligionRelations();
        for (int i = 0; i < list.Count; i++)
        {
            for (int j = i + 1; j < list.Count && relations.Count < MaxEntries; j++)
            {
                ReligionDef first = list[i];
                ReligionDef second = list[j];
                if (first.Id == second.Id)
                {
                    continue;
                }

                int score = BaseScoreWithHistory(first, second);
                ReligionRelationKind kind = ReligionRelationsRules.KindFromScore(score);
                relations.Set(first.Id, second.Id, score, ReligionRelationsRules.ReasonFor(kind), 0L);
            }
        }

        relations.SortEntries();
        return relations;
    }

    /// <summary>Возвращает отношение пары религий или <see langword="null"/>.</summary>
    /// <param name="firstId">Первая религия.</param>
    /// <param name="secondId">Вторая религия.</param>
    public ReligionRelationEntry? Get(ulong firstId, ulong secondId)
    {
        if (firstId == secondId)
        {
            return null;
        }

        ulong low = Math.Min(firstId, secondId);
        ulong high = Math.Max(firstId, secondId);
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].FirstId == low && _entries[i].SecondId == high)
            {
                return _entries[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает стойку пары религий (нейтралитет, если пары нет).</summary>
    /// <param name="firstId">Первая религия.</param>
    /// <param name="secondId">Вторая религия.</param>
    public ReligionRelationKind GetKind(ulong firstId, ulong secondId)
        => Get(firstId, secondId)?.Kind ?? ReligionRelationKind.Neutral;

    /// <summary>Устанавливает счёт и обоснование отношения пары.</summary>
    /// <param name="firstId">Первая религия.</param>
    /// <param name="secondId">Вторая религия.</param>
    /// <param name="score">Новый счёт −1000…+1000.</param>
    /// <param name="reason">Обоснование.</param>
    /// <param name="sinceDay">День изменения.</param>
    /// <returns>Результат операции; попытка связать религию с самой собой отклоняется.</returns>
    public ReligionResult Set(ulong firstId, ulong secondId, int score, string reason, long sinceDay)
    {
        if (firstId == 0UL || secondId == 0UL || firstId == secondId)
        {
            return ReligionMessages.Fail(ReligionErrorCode.InvalidRelation);
        }

        ulong low = Math.Min(firstId, secondId);
        ulong high = Math.Max(firstId, secondId);
        ReligionRelationEntry? existing = Get(low, high);
        int clamped = Math.Clamp(score, -1000, 1000);
        ReligionRelationKind kind = ReligionRelationsRules.KindFromScore(clamped);
        if (existing is null)
        {
            if (_entries.Count >= MaxEntries)
            {
                return ReligionMessages.Fail(ReligionErrorCode.InvalidRelation);
            }

            _entries.Add(new ReligionRelationEntry(low, high, clamped, kind, reason, sinceDay));
        }
        else
        {
            existing.Score = clamped;
            existing.Kind = kind;
            existing.Reason = reason;
            existing.SinceDay = sinceDay;
        }

        SortEntries();
        return ReligionResult.Ok();
    }

    /// <summary>Сдвигает счёт отношения на величину.</summary>
    /// <param name="firstId">Первая религия.</param>
    /// <param name="secondId">Вторая религия.</param>
    /// <param name="delta">Приращение счёта.</param>
    /// <param name="reason">Обоснование изменения.</param>
    /// <param name="sinceDay">День изменения.</param>
    public ReligionResult Adjust(ulong firstId, ulong secondId, int delta, string reason, long sinceDay)
    {
        ReligionRelationEntry? existing = Get(firstId, secondId);
        if (existing is null)
        {
            return ReligionMessages.Fail(ReligionErrorCode.InvalidRelation);
        }

        return Set(firstId, secondId, existing.Score + delta, reason, sinceDay);
    }

    /// <summary>Помечает пару как раскол и опускает счёт до анафемы.</summary>
    /// <param name="firstId">Первая религия.</param>
    /// <param name="secondId">Вторая религия.</param>
    /// <param name="day">День раскола.</param>
    /// <returns>Результат операции; отсутствие пары или совпадение идентификаторов отклоняется.</returns>
    public ReligionResult MarkSchism(ulong firstId, ulong secondId, long day)
    {
        ReligionRelationEntry? existing = Get(firstId, secondId);
        if (existing is null)
        {
            return ReligionMessages.Fail(ReligionErrorCode.InvalidRelation);
        }

        ReligionResult set = Set(firstId, secondId, Math.Min(existing.Score, -700), "схизма и взаимная анафема", day);
        if (!set.Success)
        {
            return set;
        }

        ReligionRelationEntry? marked = Get(firstId, secondId);
        if (marked is not null)
        {
            marked.IsSchism = true;
        }

        return ReligionResult.Ok();
    }

    /// <summary>Создаёт глубокую копию матрицы.</summary>
    public ReligionRelations Clone()
    {
        var copy = new ReligionRelations();
        for (int i = 0; i < _entries.Count; i++)
        {
            copy._entries.Add(_entries[i].Clone());
        }

        copy.SortEntries();
        return copy;
    }

    /// <summary>Нормализует матрицу: пары, дубликаты, клампы и лимит размера.</summary>
    public void Normalize()
    {
        var accepted = new List<ReligionRelationEntry>(_entries.Count);
        var seen = new HashSet<(ulong, ulong)>();
        for (int i = 0; i < _entries.Count; i++)
        {
            ReligionRelationEntry? entry = _entries[i];
            if (entry is null)
            {
                continue;
            }

            entry.Normalize();
            if (entry.FirstId == 0UL || entry.SecondId == 0UL || entry.FirstId == entry.SecondId)
            {
                continue;
            }

            if (seen.Add((entry.FirstId, entry.SecondId)) && accepted.Count < MaxEntries)
            {
                accepted.Add(entry);
            }
        }

        _entries.Clear();
        _entries.AddRange(accepted);
        SortEntries();
    }

    private static int BaseScoreWithHistory(ReligionDef first, ReligionDef second)
        => ReligionRelationsRules.BaseScore(first.Archetype, second.Archetype);

    private void SortEntries()
        => _entries.Sort(static (left, right) => left.FirstId != right.FirstId
            ? left.FirstId.CompareTo(right.FirstId)
            : left.SecondId.CompareTo(right.SecondId));
}
