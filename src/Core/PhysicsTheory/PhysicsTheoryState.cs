using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Автономное состояние научного модуля «Струнная физика» Phase 0.</summary>
/// <remarks>
/// <para>
/// Состояние объединяет прогресс теорий, записи лабораторий и активную сессию мини-игры.
/// Оно не подключено к <c>WorldSimulation</c>, экономике, снимку мира или сети: все награды
/// и штрафы возвращаются вызывающей стороне как данные.
/// </para>
/// <para>
/// Активная сессия хранит только данные (фаза, качество, номер попытки). Завершение
/// лаборатории детерминировано: одинаковые входные данные дают одинаковый результат.
/// </para>
/// </remarks>
public sealed class PhysicsTheoryState
{
    private readonly List<TheoryLabRecord> _labs = new();
    private readonly ReadOnlyCollection<TheoryLabRecord> _labsView;
    private TheoryLabSession? _active;

    /// <summary>Создаёт пустое состояние с пустым прогрессом.</summary>
    public PhysicsTheoryState()
        : this(new TheoryProgress())
    {
    }

    /// <summary>Создаёт состояние из готового прогресса.</summary>
    /// <param name="progress">Прогресс теорий и узлов.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="progress"/> равен <see langword="null"/>.</exception>
    public PhysicsTheoryState(TheoryProgress progress)
        : this(progress, null, null)
    {
    }

    private PhysicsTheoryState(
        TheoryProgress progress,
        IEnumerable<TheoryLabRecord>? labs,
        TheoryLabSession? active)
    {
        Progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _labsView = new ReadOnlyCollection<TheoryLabRecord>(_labs);
        if (labs is not null)
        {
            foreach (TheoryLabRecord record in labs)
            {
                ArgumentNullException.ThrowIfNull(record);
                _labs.Add(record);
            }

            _labs.Sort(static (left, right) => string.CompareOrdinal(left.LabId, right.LabId));
        }

        _active = active;
    }

    /// <summary>Прогресс теорий и разблокированных узлов.</summary>
    public TheoryProgress Progress { get; }

    /// <summary>Записи прохождения лабораторий в порядке идентификаторов.</summary>
    public IReadOnlyList<TheoryLabRecord> Labs => _labsView;

    /// <summary>Активная сессия мини-игры или <see langword="null"/>.</summary>
    public TheoryLabSession? ActiveLab => _active;

    /// <summary>Запускает лабораторию, если нет другой активной сессии.</summary>
    /// <param name="labId">Идентификатор активности.</param>
    /// <param name="gameSeconds">Текущее игровое время для отметки старта.</param>
    /// <param name="attemptIndex">Номер попытки для детерминированной аварии.</param>
    /// <returns><see langword="true"/>, если сессия начата.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="labId"/> равен <see langword="null"/>.</exception>
    public bool StartLab(string labId, double gameSeconds, int attemptIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(labId);
        if (_active is not null)
        {
            return false;
        }

        if (!TheoryLabCatalog.TryGet(labId, out TheoryLabActivity? activity) || activity is null)
        {
            return false;
        }

        _active = new TheoryLabSession(
            activity.Id,
            0,
            0.0,
            Math.Max(0, attemptIndex),
            0.0,
            TheoryCost.Sanitize(gameSeconds));
        return true;
    }

    /// <summary>Задаёт качество текущего прохождения с клампом [0; 1].</summary>
    /// <param name="performance">Качество прохождения.</param>
    /// <returns><see langword="true"/>, если активная сессия существует.</returns>
    public bool SetPerformance(double performance)
    {
        if (_active is null)
        {
            return false;
        }

        _active = _active with { Performance = TheoryLabScoring.ClampPerformance(performance) };
        return true;
    }

    /// <summary>Продвигает активную сессию по игровому времени и фазам.</summary>
    /// <param name="deltaGameSeconds">Прибавка игрового времени; неположительная игнорируется.</param>
    /// <returns><see langword="true"/>, если сессия обновлена.</returns>
    public bool AdvanceActiveLab(double deltaGameSeconds)
    {
        if (_active is null)
        {
            return false;
        }

        double delta = TheoryCost.Sanitize(deltaGameSeconds);
        if (delta <= 0.0)
        {
            return false;
        }

        TheoryLabActivity activity = TheoryLabCatalog.Get(_active.LabId);
        int phases = Math.Max(1, activity.PhaseCount);
        double perPhase = activity.DurationGameSeconds > 0.0
            ? activity.DurationGameSeconds / phases
            : 0.0;
        double elapsed = _active.ElapsedGameSeconds + delta;
        int phase = perPhase > 0.0
            ? Math.Min(phases - 1, (int)(elapsed / perPhase))
            : phases - 1;
        _active = _active with { ElapsedGameSeconds = elapsed, PhaseIndex = phase };
        return true;
    }

    /// <summary>Завершает активную лабораторию, начисляет понимание и пишет запись.</summary>
    /// <returns>Результат прохождения или <see langword="null"/>, если активной сессии нет.</returns>
    public TheoryLabOutcome? CompleteLab()
    {
        if (_active is null)
        {
            return null;
        }

        TheoryLabSession session = _active;
        _active = null;
        TheoryLabActivity activity = TheoryLabCatalog.Get(session.LabId);
        TheoryLabOutcome outcome = TheoryLabScoring.Evaluate(activity, session.Performance, session.AttemptIndex);
        TheoryLabScoring.ApplyUnderstanding(activity, outcome, Progress);
        Record(activity.Id, outcome);
        return outcome;
    }

    /// <summary>Отменяет активную лабораторию без записи результата.</summary>
    /// <returns><see langword="true"/>, если сессия была отменена.</returns>
    public bool CancelLab()
    {
        if (_active is null)
        {
            return false;
        }

        _active = null;
        return true;
    }

    /// <summary>Возвращает запись лаборатории или <see langword="null"/>.</summary>
    /// <param name="labId">Идентификатор активности.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="labId"/> равен <see langword="null"/>.</exception>
    public TheoryLabRecord? GetLabRecord(string labId)
    {
        ArgumentNullException.ThrowIfNull(labId);
        foreach (TheoryLabRecord record in _labs)
        {
            if (string.Equals(record.LabId, labId, StringComparison.Ordinal))
            {
                return record;
            }
        }

        return null;
    }

    /// <summary>Возвращает лучшую оценку лаборатории или 0, если попыток не было.</summary>
    /// <param name="labId">Идентификатор активности.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="labId"/> равен <see langword="null"/>.</exception>
    public int BestGrade(string labId) => GetLabRecord(labId)?.BestGrade ?? 0;

    /// <summary>Восстанавливает состояние из сохранения без дополнительной валидации идентификаторов.</summary>
    /// <param name="progress">Готовый прогресс.</param>
    /// <param name="labs">Записи лабораторий.</param>
    /// <param name="active">Активная сессия или <see langword="null"/>.</param>
    /// <returns>Новое состояние.</returns>
    internal static PhysicsTheoryState Restore(
        TheoryProgress progress,
        IEnumerable<TheoryLabRecord> labs,
        TheoryLabSession? active)
        => new(progress, labs, active);

    private void Record(string labId, TheoryLabOutcome outcome)
    {
        int index = -1;
        for (int i = 0; i < _labs.Count; i++)
        {
            if (string.Equals(_labs[i].LabId, labId, StringComparison.Ordinal))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            _labs.Add(new TheoryLabRecord(
                labId,
                outcome.Grade,
                1,
                outcome.Performance,
                outcome.Success));
        }
        else
        {
            TheoryLabRecord previous = _labs[index];
            _labs[index] = new TheoryLabRecord(
                labId,
                Math.Max(previous.BestGrade, outcome.Grade),
                previous.Attempts + 1,
                Math.Max(previous.BestPerformance, outcome.Performance),
                outcome.Success);
        }

        _labs.Sort(static (left, right) => string.CompareOrdinal(left.LabId, right.LabId));
    }
}