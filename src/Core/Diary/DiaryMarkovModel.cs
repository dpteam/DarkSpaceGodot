using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Детерминированная марковская цепь порядка 1–2 по последовательности типов событий.
/// </summary>
/// <remarks>
/// <para>
/// Цепь хранит ограниченную историю типов событий (<see cref="MaxHistory"/>) и оценивает
/// вероятность следующего типа по контексту последних одного-двух событий. Оценка используется
/// моделью интересности: редкий переход в привычном контексте считается необычным, частый —
/// скучным.
/// </para>
/// <para>
/// Сглаживание Лапласа не даёт нулевым вероятностям обнулить новизну: переход, которого ещё
/// не было, всё равно получает малую вероятность и высокую «неожиданность». История
/// восстанавливается из сохранения, поэтому после загрузки дневник «помнит» недавние события.
/// </para>
/// </remarks>
public sealed class DiaryMarkovModel
{
    /// <summary>Минимальный порядок цепи.</summary>
    public const int MinOrder = 1;

    /// <summary>Максимальный порядок цепи.</summary>
    public const int MaxOrder = 2;

    /// <summary>Порядок цепи по умолчанию.</summary>
    public const int DefaultOrder = 2;

    /// <summary>Максимальная длина истории событий.</summary>
    public const int MaxHistory = 64;

    private static readonly DiaryEventKind[] Kinds = Enum.GetValues<DiaryEventKind>();

    private readonly List<DiaryEventKind> _history = new(MaxHistory);

    /// <summary>Создаёт цепь заданного порядка.</summary>
    /// <param name="order">Порядок цепи (зажимается в <see cref="MinOrder"/>…<see cref="MaxOrder"/>).</param>
    public DiaryMarkovModel(int order = DefaultOrder)
    {
        Order = Math.Clamp(order, MinOrder, MaxOrder);
    }

    /// <summary>Порядок цепи (1 или 2).</summary>
    public int Order { get; }

    /// <summary>Сколько событий хранится в истории.</summary>
    public int Count => _history.Count;

    /// <summary>История типов событий (старые → новые).</summary>
    public IReadOnlyList<DiaryEventKind> History => _history;

    /// <summary>Последний наблюдённый тип или <see langword="null"/>.</summary>
    public DiaryEventKind? LastKind => _history.Count == 0 ? null : _history[^1];

    /// <summary>Добавляет тип события в историю; при переполнении вытесняется самое старое.</summary>
    /// <param name="kind">Тип события.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип неизвестен.</exception>
    public void Observe(DiaryEventKind kind)
    {
        if (!Enum.IsDefined(typeof(DiaryEventKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип события.");
        }

        _history.Add(kind);
        if (_history.Count > MaxHistory)
        {
            _history.RemoveAt(0);
        }
    }

    /// <summary>Восстанавливает историю (битые и лишние элементы отбрасываются).</summary>
    /// <param name="history">Типы событий старые → новые (может быть <see langword="null"/>).</param>
    public void Restore(IEnumerable<DiaryEventKind>? history)
    {
        _history.Clear();
        if (history == null)
        {
            return;
        }

        foreach (DiaryEventKind kind in history)
        {
            if (Enum.IsDefined(typeof(DiaryEventKind), kind))
            {
                _history.Add(kind);
            }

            if (_history.Count >= MaxHistory)
            {
                break;
            }
        }
    }

    /// <summary>Очищает историю.</summary>
    public void Clear() => _history.Clear();

    /// <summary>Сколько раз тип встречался в истории.</summary>
    /// <param name="kind">Тип события.</param>
    public int CountOf(DiaryEventKind kind)
    {
        int count = 0;
        for (int i = 0; i < _history.Count; i++)
        {
            if (_history[i] == kind)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Вероятность следующего типа при текущем контексте (сглаживание Лапласа).
    /// </summary>
    /// <param name="kind">Тип события.</param>
    /// <remarks>
    /// При пустой истории используется равномерное распределение 1/K. При непустой —
    /// доля переходов из последних <see cref="Order"/> событий с добавкой 1 к каждой из K
    /// возможностей.
    /// </remarks>
    public double TransitionProbability(DiaryEventKind kind)
    {
        int k = Kinds.Length;
        int context = Math.Min(Order, _history.Count);
        if (context == 0)
        {
            return 1.0 / k;
        }

        int matches = 0;
        int total = 0;
        for (int i = context; i < _history.Count; i++)
        {
            if (!ContextMatches(i, context))
            {
                continue;
            }

            if (_history[i] == kind)
            {
                matches++;
            }

            total++;
        }

        return (matches + 1.0) / (total + k);
    }

    /// <summary>Вероятность самого частого следующего типа при текущем контексте.</summary>
    public double MostLikelyProbability()
    {
        int k = Kinds.Length;
        int context = Math.Min(Order, _history.Count);
        if (context == 0)
        {
            return 1.0 / k;
        }

        double best = 0.0;
        for (int i = 0; i < Kinds.Length; i++)
        {
            double probability = TransitionProbability(Kinds[i]);
            if (probability > best)
            {
                best = probability;
            }
        }

        return best;
    }

    /// <summary>Самый частый следующий тип при текущем контексте.</summary>
    public DiaryEventKind MostLikelyNext()
    {
        DiaryEventKind best = Kinds.Length > 0 ? Kinds[0] : DiaryEventKind.Meeting;
        double bestProbability = -1.0;
        for (int i = 0; i < Kinds.Length; i++)
        {
            double probability = TransitionProbability(Kinds[i]);
            if (probability > bestProbability)
            {
                bestProbability = probability;
                best = Kinds[i];
            }
        }

        return best;
    }

    /// <summary>
    /// «Неожиданность» типа в битах: <c>−log2 P(kind)</c> при текущем контексте.
    /// </summary>
    /// <param name="kind">Тип события.</param>
    public double SurpriseBits(DiaryEventKind kind)
    {
        double probability = Math.Max(TransitionProbability(kind), 1e-9);
        return -Math.Log2(probability);
    }

    /// <summary>Верхняя граница «неожиданности» для нормализации в 0…1.</summary>
    public double MaxSurpriseBits => Math.Log2(_history.Count + Kinds.Length + 1.0);

    /// <summary>Новизна перехода 0…1: редкий переход даёт 1, привычный — около 0.</summary>
    /// <param name="kind">Тип события.</param>
    public double Novelty01(DiaryEventKind kind)
    {
        double max = MaxSurpriseBits;
        if (max <= 0.0)
        {
            return 0.0;
        }

        return Math.Clamp(SurpriseBits(kind) / max, 0.0, 1.0);
    }

    private bool ContextMatches(int index, int context)
    {
        // Сверяем контекст прямо перед index: последние context событий.
        for (int offset = 1; offset <= context; offset++)
        {
            int current = index - offset;
            int reference = _history.Count - offset;
            if (current < 0 || reference < 0 || _history[current] != _history[reference])
            {
                return false;
            }
        }

        return true;
    }
}