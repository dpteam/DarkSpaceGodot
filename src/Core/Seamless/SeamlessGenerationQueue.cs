using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Seamless;

/// <summary>Задача детерминированной генерации объекта/чанка.</summary>
/// <param name="AnchorId">Якорь, для которого генерируется контент.</param>
/// <param name="LodClass">Класс LOD.</param>
/// <param name="LodBand">Целевая полоса LOD.</param>
/// <param name="Detail">Непрерывная детализация [0,1] на момент постановки задачи.</param>
/// <param name="Priority">Приоритет (больше — раньше).</param>
/// <param name="ChunkCount">Сколько чанков создаст задача.</param>
/// <param name="Triangles">Сколько треугольников создаст задача.</param>
/// <param name="MemoryBytes">Сколько байт памяти займёт задача.</param>
/// <param name="FrameEnqueued">Номер кадра, в котором задача поставлена в очередь.</param>
public readonly record struct SeamlessGenerationTask(
    WorldAnchorId AnchorId,
    SeamlessLodClass LodClass,
    int LodBand,
    double Detail,
    double Priority,
    int ChunkCount,
    int Triangles,
    long MemoryBytes,
    int FrameEnqueued);

/// <summary>Результат выборки задач генерации за один кадр.</summary>
/// <param name="Frame">Номер кадра.</param>
/// <param name="Started">Задачи, принятые к генерации в этом кадре (в порядке приоритета).</param>
/// <param name="UsedObjects">Сколько объектов начато.</param>
/// <param name="UsedChunks">Сколько чанков занято.</param>
/// <param name="UsedTriangles">Сколько треугольников занято.</param>
/// <param name="UsedMemoryBytes">Сколько байт занято.</param>
/// <param name="RemainingCount">Сколько задач осталось в очереди.</param>
public sealed record SeamlessGenerationBatch(
    int Frame,
    IReadOnlyList<SeamlessGenerationTask> Started,
    int UsedObjects,
    int UsedChunks,
    int UsedTriangles,
    long UsedMemoryBytes,
    int RemainingCount)
{
    /// <summary>
    /// Оставшиеся в очереди задачи в том же детерминированном порядке, что и <see cref="Started"/>.
    /// </summary>
    /// <remarks>
    /// Заполняется <see cref="SeamlessGenerationQueue.Drain"/> из уже отсортированной копии очереди,
    /// поэтому потребителю не нужно повторно копировать и сортировать очередь ради снимка
    /// <c>Pending</c> (на планировщике это второй полный <see cref="List{T}.Sort()"/> за кадр).
    /// </remarks>
    public IReadOnlyList<SeamlessGenerationTask> RemainingTasks { get; init; } = Array.Empty<SeamlessGenerationTask>();
}

/// <summary>
/// Детерминированная очередь генерации по приоритету с лимитами на кадр.
/// </summary>
/// <remarks>
/// <para>
/// Задачи упорядочены по убыванию <see cref="SeamlessGenerationTask.Priority"/>, при равенстве —
/// по возрастанию <see cref="SeamlessGenerationTask.AnchorId"/>, затем по полосе и классу LOD.
/// На один якорь в очереди хранится не более одной задачи (<see cref="Enqueue"/> заменяет старую).
/// </para>
/// <para>
/// <see cref="Drain"/> ограничивает выборку четырьмя бюджетами кадра (объекты, чанки, треугольники,
/// память), умноженными на <see cref="SeamlessStreamingBudget.GenerationSpeedMultiplier"/>;
/// задача, не влезающая в остаток бюджета, остаётся в очереди, а более компактные следующие
/// задачи могут быть выбраны в этом же кадре. Отмена — <see cref="Cancel"/>.
/// </para>
/// </remarks>
public sealed class SeamlessGenerationQueue
{
    private readonly List<SeamlessGenerationTask> _pending = new();

    // Индекс «якорь → позиция в _pending». Без него Enqueue/Cancel/Contains/TryGetPending
    // линейно сканируют очередь, а PlanFrame вызывает их для каждой цели каждый план
    // (O(цели × очередь)). Индекс поддерживается синхронно с _pending.
    private readonly Dictionary<WorldAnchorId, int> _index = new();

    /// <summary>Число ожидающих задач в очереди.</summary>
    public int Count => _pending.Count;

    /// <summary>Снимок ожидающих задач в детерминированном порядке приоритета.</summary>
    public IReadOnlyList<SeamlessGenerationTask> Pending
    {
        get
        {
            var copy = new List<SeamlessGenerationTask>(_pending);
            copy.Sort(CompareTasks);
            return copy;
        }
    }

    /// <summary>Ставит задачу в очередь (заменяя существующую задачу для того же якоря).</summary>
    /// <param name="task">Задача генерации.</param>
    /// <returns><see langword="true"/>, если задача новая; <see langword="false"/>, если заменена старая.</returns>
    /// <exception cref="ArgumentException">Некорректный якорь или числовые параметры.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Некорректный приоритет/детализация/стоимость.</exception>
    public bool Enqueue(SeamlessGenerationTask task)
    {
        ValidateTask(task);
        if (_index.TryGetValue(task.AnchorId, out int existingIndex))
        {
            _pending[existingIndex] = task;
            return false;
        }

        _index[task.AnchorId] = _pending.Count;
        _pending.Add(task);
        return true;
    }

    /// <summary>Отменяет все ожидающие задачи указанного якоря.</summary>
    /// <param name="anchorId">Идентификатор якоря.</param>
    /// <returns>Сколько задач отменено.</returns>
    public int Cancel(WorldAnchorId anchorId)
    {
        if (anchorId.IsNone || !_index.TryGetValue(anchorId, out int removedIndex))
        {
            return 0;
        }

        _pending.RemoveAt(removedIndex);
        _index.Remove(anchorId);
        for (int i = removedIndex; i < _pending.Count; i++)
        {
            _index[_pending[i].AnchorId] = i;
        }

        return 1;
    }

    /// <summary>Проверяет, есть ли ожидающая задача для якоря.</summary>
    /// <param name="anchorId">Идентификатор якоря.</param>
    public bool Contains(WorldAnchorId anchorId) => !anchorId.IsNone && _index.ContainsKey(anchorId);

    /// <summary>Пытается получить ожидающую задачу якоря.</summary>
    /// <param name="anchorId">Идентификатор якоря.</param>
    /// <param name="task">Найденная задача.</param>
    public bool TryGetPending(WorldAnchorId anchorId, out SeamlessGenerationTask task)
    {
        if (!anchorId.IsNone && _index.TryGetValue(anchorId, out int index))
        {
            task = _pending[index];
            return true;
        }

        task = default;
        return false;
    }

    /// <summary>Очищает очередь.</summary>
    public void Clear()
    {
        _pending.Clear();
        _index.Clear();
    }

    /// <summary>
    /// Выбирает задачи к генерации на кадр в пределах бюджета (с учётом множителя скорости).
    /// </summary>
    /// <param name="budget">Бюджет кадра.</param>
    /// <param name="frame">Номер кадра.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="budget"/> равен <see langword="null"/>.</exception>
    public SeamlessGenerationBatch Drain(SeamlessStreamingBudget budget, int frame)
    {
        ArgumentNullException.ThrowIfNull(budget);
        SeamlessStreamingBudget clamped = budget.Clamped();
        double speed = clamped.GenerationSpeedMultiplier;

        int effectiveObjects = EffectiveInt(clamped.MaxObjectsPerFrame, speed);
        int effectiveChunks = EffectiveInt(clamped.MaxChunksPerFrame, speed);
        int effectiveTriangles = EffectiveInt(clamped.MaxTrianglesPerFrame, speed);
        long effectiveMemory = EffectiveLong(clamped.MaxMemoryBytesPerFrame, speed);

        var sorted = new List<SeamlessGenerationTask>(_pending);
        sorted.Sort(CompareTasks);

        var started = new List<SeamlessGenerationTask>();
        var drained = new bool[_pending.Count];
        int usedChunks = 0;
        int usedTriangles = 0;
        long usedMemory = 0;

        for (int i = 0; i < sorted.Count; i++)
        {
            if (started.Count >= effectiveObjects)
            {
                break;
            }

            SeamlessGenerationTask task = sorted[i];
            if (task.ChunkCount > effectiveChunks - usedChunks)
            {
                continue;
            }

            if (task.Triangles > effectiveTriangles - usedTriangles)
            {
                continue;
            }

            if (task.MemoryBytes > effectiveMemory - usedMemory)
            {
                continue;
            }

            // Удаление по позиции из индекса, а не List.Remove(значение): не зависит от
            // равенства всех полей задачи и не сдвигает список на каждой взятой задаче.
            if (_index.TryGetValue(task.AnchorId, out int pendingIndex))
            {
                drained[pendingIndex] = true;
                started.Add(task);
                usedChunks += task.ChunkCount;
                usedTriangles += task.Triangles;
                usedMemory += task.MemoryBytes;
            }
        }

        if (started.Count > 0)
        {
            CompactLocked(drained);
        }

        // Оставшиеся задачи уже лежат в отсортированной копии — не сортируем очередь второй раз.
        var remaining = new List<SeamlessGenerationTask>(_pending.Count);
        for (int i = 0; i < sorted.Count; i++)
        {
            if (_index.ContainsKey(sorted[i].AnchorId))
            {
                remaining.Add(sorted[i]);
            }
        }

        return new SeamlessGenerationBatch(
            frame,
            started,
            started.Count,
            usedChunks,
            usedTriangles,
            usedMemory,
            _pending.Count)
        {
            RemainingTasks = remaining,
        };
    }

    private void CompactLocked(bool[] drained)
    {
        int write = 0;
        for (int read = 0; read < _pending.Count; read++)
        {
            if (drained[read])
            {
                continue;
            }

            if (write != read)
            {
                _pending[write] = _pending[read];
            }

            write++;
        }

        if (write < _pending.Count)
        {
            _pending.RemoveRange(write, _pending.Count - write);
        }

        RebuildIndexLocked();
    }

    private void RebuildIndexLocked()
    {
        _index.Clear();
        for (int i = 0; i < _pending.Count; i++)
        {
            _index[_pending[i].AnchorId] = i;
        }
    }

    private static void ValidateTask(SeamlessGenerationTask task)
    {
        if (task.AnchorId.IsNone)
        {
            throw new ArgumentException("Задача генерации должна ссылаться на непустой якорь.", nameof(task));
        }

        if (!Enum.IsDefined(typeof(SeamlessLodClass), task.LodClass))
        {
            throw new ArgumentOutOfRangeException(nameof(task), task.LodClass, "Неизвестный класс LOD.");
        }

        if (task.LodBand < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(task), task.LodBand, "Полоса LOD не может быть отрицательной.");
        }

        if (!double.IsFinite(task.Detail) || task.Detail < 0.0 || task.Detail > 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(task), task.Detail, "Детализация должна быть в диапазоне [0,1].");
        }

        if (!double.IsFinite(task.Priority))
        {
            throw new ArgumentOutOfRangeException(nameof(task), task.Priority, "Приоритет должен быть конечным.");
        }

        if (task.ChunkCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(task), task.ChunkCount, "Число чанков не может быть отрицательным.");
        }

        if (task.Triangles < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(task), task.Triangles, "Число треугольников не может быть отрицательным.");
        }

        if (task.MemoryBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(task), task.MemoryBytes, "Объём памяти не может быть отрицательным.");
        }
    }

    private static int CompareTasks(SeamlessGenerationTask a, SeamlessGenerationTask b)
    {
        int priority = b.Priority.CompareTo(a.Priority);
        if (priority != 0)
        {
            return priority;
        }

        int anchor = a.AnchorId.CompareTo(b.AnchorId);
        if (anchor != 0)
        {
            return anchor;
        }

        int band = a.LodBand.CompareTo(b.LodBand);
        if (band != 0)
        {
            return band;
        }

        return a.LodClass.CompareTo(b.LodClass);
    }

    private static int EffectiveInt(int limit, double speed)
    {
        if (limit <= 0 || speed <= 0.0)
        {
            return 0;
        }

        double scaled = limit * speed;
        if (scaled >= int.MaxValue)
        {
            return int.MaxValue;
        }

        return Math.Max(1, (int)Math.Floor(scaled));
    }

    private static long EffectiveLong(long limit, double speed)
    {
        if (limit <= 0 || speed <= 0.0)
        {
            return 0;
        }

        double scaled = limit * speed;
        if (scaled >= long.MaxValue)
        {
            return long.MaxValue;
        }

        return Math.Max(1L, (long)Math.Floor(scaled));
    }
}
