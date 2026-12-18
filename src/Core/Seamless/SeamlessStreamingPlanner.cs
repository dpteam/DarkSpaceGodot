using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Seamless;

/// <summary>Описание объекта/чанка, участвующего в стриминге и генерации.</summary>
/// <param name="AnchorId">Якорь объекта в <see cref="WorldAnchorGraph"/>.</param>
/// <param name="LodClass">Класс LOD.</param>
/// <param name="RadiusAu">Характерный радиус для углового размера, а.е. (конечный, &gt; 0).</param>
/// <param name="Importance">Важность объекта [0,1] для приоритета генерации.</param>
/// <param name="Visible">Видим ли объект в текущем кадре (влияет на приоритет).</param>
/// <param name="ChunkCount">Сколько чанков требует генерация (≥ 1).</param>
/// <param name="Triangles">Сколько треугольников требует генерация (≥ 0).</param>
/// <param name="MemoryBytes">Сколько памяти требует генерация (≥ 0).</param>
public sealed record SeamlessStreamTarget(
    WorldAnchorId AnchorId,
    SeamlessLodClass LodClass,
    double RadiusAu,
    double Importance = 0.5,
    bool Visible = true,
    int ChunkCount = 1,
    int Triangles = 1_000,
    long MemoryBytes = 65_536);

/// <summary>Обновление render-состояния резидентного объекта на текущем кадре.</summary>
/// <param name="AnchorId">Якорь объекта.</param>
/// <param name="LodClass">Класс LOD.</param>
/// <param name="LodBand">Активная полоса LOD.</param>
/// <param name="Detail">Непрерывная детализация [0,1].</param>
/// <param name="BandBlend">Прогресс внутри полосы [0,1] для кроссфейда.</param>
/// <param name="Priority">Приоритет объекта в текущем кадре.</param>
/// <param name="Visible">Видим ли объект в текущем кадре.</param>
/// <param name="SystemTransform">Системный трансформ объекта.</param>
public readonly record struct SeamlessStreamingUpdate(
    WorldAnchorId AnchorId,
    SeamlessLodClass LodClass,
    int LodBand,
    double Detail,
    double BandBlend,
    double Priority,
    bool Visible,
    WorldTransform SystemTransform);

/// <summary>Резидентная запись кеша сгенерированного контента.</summary>
/// <param name="AnchorId">Якорь объекта.</param>
/// <param name="LodClass">Класс LOD.</param>
/// <param name="LodBand">Полоса LOD, под которую сгенерирован контент.</param>
/// <param name="Detail">Детализация на момент генерации/обновления.</param>
/// <param name="ChunkCount">Число чанков.</param>
/// <param name="Triangles">Число треугольников.</param>
/// <param name="MemoryBytes">Объём памяти, байт.</param>
/// <param name="Priority">Последний приоритет.</param>
/// <param name="FrameGenerated">Кадр генерации.</param>
/// <param name="LastUsedFrame">Последний кадр, когда запись была нужна.</param>
public sealed record SeamlessResidentEntry(
    WorldAnchorId AnchorId,
    SeamlessLodClass LodClass,
    int LodBand,
    double Detail,
    int ChunkCount,
    int Triangles,
    long MemoryBytes,
    double Priority,
    int FrameGenerated,
    int LastUsedFrame);

/// <summary>План кадра стриминга: что сгенерировать, обновить и выгрузить.</summary>
/// <param name="FrameIndex">Номер кадра (начинается с 1).</param>
/// <param name="CameraAnchor">Якорь камеры.</param>
/// <param name="TimeSeconds">Модельное время кадра, с.</param>
/// <param name="Budget">Применённый (нормализованный) бюджет.</param>
/// <param name="ToGenerate">Задачи, начатые в этом кадре (в порядке приоритета).</param>
/// <param name="ToUpdate">Резидентные объекты для обновления render-состояния.</param>
/// <param name="ToUnload">Выгружаемые/вытесняемые записи кеша.</param>
/// <param name="CancelledAnchors">Якоря, чьи ожидающие задачи отменены (по смене LOD/выгрузке).</param>
/// <param name="Pending">Оставшиеся в очереди задачи (в порядке приоритета).</param>
/// <param name="UsedObjects">Сколько объектов начато в этом кадре.</param>
/// <param name="UsedChunks">Сколько чанков занято в этом кадре.</param>
/// <param name="UsedTriangles">Сколько треугольников занято в этом кадре.</param>
/// <param name="UsedMemoryBytes">Сколько байт занято в этом кадре.</param>
/// <param name="CacheHits">Попадания в кеш за этот кадр.</param>
/// <param name="CacheMisses">Промахи кеша (новые задачи) за этот кадр.</param>
public sealed record SeamlessFramePlan(
    int FrameIndex,
    WorldAnchorId CameraAnchor,
    double TimeSeconds,
    SeamlessStreamingBudget Budget,
    IReadOnlyList<SeamlessGenerationTask> ToGenerate,
    IReadOnlyList<SeamlessStreamingUpdate> ToUpdate,
    IReadOnlyList<SeamlessResidentEntry> ToUnload,
    IReadOnlyList<WorldAnchorId> CancelledAnchors,
    IReadOnlyList<SeamlessGenerationTask> Pending,
    int UsedObjects,
    int UsedChunks,
    int UsedTriangles,
    long UsedMemoryBytes,
    int CacheHits,
    int CacheMisses);

/// <summary>
/// Планировщик бесшовного стриминга: LOD от камеры, детерминированная очередь генерации,
/// кеш резидентов, отмена/вытеснение и API <see cref="PlanFrame"/>.
/// </summary>
/// <remarks>
/// <para>
/// Каждый вызов <see cref="PlanFrame"/> детерминирован: цели перебираются по возрастанию якоря,
/// приоритет считается как
/// <c>visibilityFactor · (0.65 · Detail + 0.35 · Importance)</c>, где
/// <c>visibilityFactor = 1</c> для видимой цели и <c>0.25</c> для невидимой.
/// Задачи, не влезшие в бюджет кадра, остаются в <see cref="SeamlessGenerationQueue"/>.
/// </para>
/// <para>
/// Запись кеша вытесняется при смене полосы/класса LOD, выходе за дистанцию/угловой порог
/// или превышении суммарных лимитов кеша (сначала самые давно не используемые и низкоприоритетные).
/// </para>
/// </remarks>
public sealed class SeamlessStreamingPlanner
{
    private const double VisibilityWeightWhenCulled = 0.25;
    private const double DetailPriorityWeight = 0.65;
    private const double ImportancePriorityWeight = 0.35;

    private readonly WorldAnchorGraph _graph;
    private readonly SeamlessLodPolicy _lodPolicy;
    private readonly SortedDictionary<WorldAnchorId, SeamlessStreamTarget> _targets = new();
    private readonly Dictionary<WorldAnchorId, SeamlessResidentEntry> _resident = new();
    private readonly SeamlessGenerationQueue _queue = new();
    private int _frameIndex;
    private int _cacheHits;
    private int _cacheMisses;
    private int _totalEvictions;
    private int _totalCancelledTasks;

    /// <summary>Создаёт планировщик поверх графа якорей и политики LOD.</summary>
    /// <param name="graph">Граф якорей.</param>
    /// <param name="lodPolicy">Политика LOD; по умолчанию <see cref="SeamlessLodPolicy.Default"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="graph"/> равен <see langword="null"/>.</exception>
    public SeamlessStreamingPlanner(WorldAnchorGraph graph, SeamlessLodPolicy? lodPolicy = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        _graph = graph;
        _lodPolicy = lodPolicy ?? SeamlessLodPolicy.Default;
    }

    /// <summary>Граф якорей, с которым работает планировщик.</summary>
    public WorldAnchorGraph Graph => _graph;

    /// <summary>Политика LOD планировщика.</summary>
    public SeamlessLodPolicy LodPolicy => _lodPolicy;

    /// <summary>Внутренняя очередь генерации.</summary>
    public SeamlessGenerationQueue Queue => _queue;

    /// <summary>Число резидентных записей кеша.</summary>
    public int ResidentCount => _resident.Count;

    /// <summary>Число ожидающих задач очереди.</summary>
    public int PendingCount => _queue.Count;

    /// <summary>Накопленные попадания в кеш.</summary>
    public int CacheHits => _cacheHits;

    /// <summary>Накопленные промахи кеша.</summary>
    public int CacheMisses => _cacheMisses;

    /// <summary>Всего вытеснений резидентных записей.</summary>
    public int TotalEvictions => _totalEvictions;

    /// <summary>Всего отменённых ожидающих задач.</summary>
    public int TotalCancelledTasks => _totalCancelledTasks;

    /// <summary>Текущий номер кадра (последний выполненный <see cref="PlanFrame"/>).</summary>
    public int FrameIndex => _frameIndex;

    /// <summary>Снимок резидентных записей в детерминированном порядке якорей.</summary>
    public IReadOnlyList<SeamlessResidentEntry> ResidentEntries
    {
        get
        {
            var list = new List<SeamlessResidentEntry>(_resident.Values);
            list.Sort((a, b) => a.AnchorId.CompareTo(b.AnchorId));
            return list;
        }
    }

    /// <summary>Регистрирует или заменяет цель стриминга (якорь должен существовать в графе).</summary>
    /// <param name="target">Описание цели.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Якорь цели не найден в графе.</exception>
    public void RegisterTarget(SeamlessStreamTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        ValidateTarget(target);
        if (!_graph.Contains(target.AnchorId))
        {
            throw new KeyNotFoundException($"Якорь цели {target.AnchorId} не найден в графе.");
        }

        _targets[target.AnchorId] = target with { Importance = Math.Clamp(target.Importance, 0.0, 1.0) };
    }

    /// <summary>Удаляет цель стриминга, отменяет её ожидающие задачи и вытесняет резидентную запись.</summary>
    /// <param name="anchorId">Идентификатор якоря.</param>
    /// <returns><see langword="true"/>, если цель была зарегистрирована.</returns>
    public bool RemoveTarget(WorldAnchorId anchorId)
    {
        if (!_targets.Remove(anchorId))
        {
            return false;
        }

        int canceled = _queue.Cancel(anchorId);
        _totalCancelledTasks += canceled;
        if (_resident.Remove(anchorId))
        {
            _totalEvictions++;
        }

        return true;
    }

    /// <summary>Пытается получить зарегистрированную цель.</summary>
    /// <param name="anchorId">Идентификатор якоря.</param>
    /// <param name="target">Цель при наличии.</param>
    public bool TryGetTarget(WorldAnchorId anchorId, out SeamlessStreamTarget? target)
        => _targets.TryGetValue(anchorId, out target);

    /// <summary>
    /// Планирует кадр стриминга: оценивает LOD от камеры, синхронизирует очередь/кеш,
    /// выбирает задачи в пределах бюджета и возвращает что генерировать, обновлять и выгружать.
    /// </summary>
    /// <param name="cameraAnchor">Якорь камеры в графе.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="budget">Бюджет кадра.</param>
    /// <returns>Детерминированный план кадра.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="budget"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Якорь камеры не найден в графе.</exception>
    public SeamlessFramePlan PlanFrame(
        WorldAnchorId cameraAnchor,
        double timeSeconds,
        SeamlessStreamingBudget budget)
    {
        ArgumentNullException.ThrowIfNull(budget);
        if (cameraAnchor.IsNone)
        {
            throw new ArgumentException("Якорь камеры не может быть пустым.", nameof(cameraAnchor));
        }

        SeamlessStreamingBudget clamped = budget.Clamped();
        WorldTransform cameraTransform = _graph.ResolveSystemTransform(cameraAnchor, timeSeconds);
        int frame = _frameIndex + 1;
        _frameIndex = frame;

        var desired = new Dictionary<WorldAnchorId, DesiredState>();
        var unload = new List<SeamlessResidentEntry>();
        var cancelled = new List<WorldAnchorId>();
        int frameHits = 0;
        int frameMisses = 0;

        foreach (KeyValuePair<WorldAnchorId, SeamlessStreamTarget> pair in _targets)
        {
            SeamlessStreamTarget target = pair.Value;
            WorldTransform systemTransform = _graph.ResolveSystemTransform(target.AnchorId, timeSeconds);
            double distance = (systemTransform.PositionAu - cameraTransform.PositionAu).Length;
            SeamlessLodDecision decision = _lodPolicy.Evaluate(
                target.LodClass,
                distance,
                target.RadiusAu,
                clamped.LodDetailScale);
            double importance = Math.Clamp(target.Importance, 0.0, 1.0);
            double visibilityFactor = target.Visible ? 1.0 : VisibilityWeightWhenCulled;
            double priority = visibilityFactor
                * ((DetailPriorityWeight * decision.Detail) + (ImportancePriorityWeight * importance));
            bool active = decision.Visible && decision.Detail > 0.0;
            WorldAnchorId anchorId = target.AnchorId;

            if (!active)
            {
                if (_resident.Remove(anchorId, out SeamlessResidentEntry? removedResident))
                {
                    unload.Add(removedResident);
                    _totalEvictions++;
                }

                int removedPending = _queue.Cancel(anchorId);
                if (removedPending > 0)
                {
                    cancelled.Add(anchorId);
                    _totalCancelledTasks += removedPending;
                }

                continue;
            }

            var state = new DesiredState(
                target,
                decision,
                priority,
                systemTransform,
                target.Visible && decision.Visible);
            desired[anchorId] = state;

            if (_resident.TryGetValue(anchorId, out SeamlessResidentEntry? resident))
            {
                if (resident.LodClass == target.LodClass && resident.LodBand == decision.BandIndex)
                {
                    frameHits++;
                    _resident[anchorId] = resident with
                    {
                        Detail = decision.Detail,
                        Priority = priority,
                        LastUsedFrame = frame,
                    };
                    int stalePending = _queue.Cancel(anchorId);
                    if (stalePending > 0)
                    {
                        cancelled.Add(anchorId);
                        _totalCancelledTasks += stalePending;
                    }
                }
                else
                {
                    _resident.Remove(anchorId);
                    unload.Add(resident);
                    _totalEvictions++;
                    int removedPending = _queue.Cancel(anchorId);
                    if (removedPending > 0)
                    {
                        cancelled.Add(anchorId);
                        _totalCancelledTasks += removedPending;
                    }

                    _queue.Enqueue(CreateTask(state, frame));
                    frameMisses++;
                }
            }
            else if (_queue.TryGetPending(anchorId, out SeamlessGenerationTask pending))
            {
                if (pending.LodClass == target.LodClass && pending.LodBand == decision.BandIndex)
                {
                    _queue.Enqueue(pending with { Priority = priority, Detail = decision.Detail });
                }
                else
                {
                    int removedPending = _queue.Cancel(anchorId);
                    if (removedPending > 0)
                    {
                        cancelled.Add(anchorId);
                        _totalCancelledTasks += removedPending;
                    }

                    _queue.Enqueue(CreateTask(state, frame));
                    frameMisses++;
                }
            }
            else
            {
                _queue.Enqueue(CreateTask(state, frame));
                frameMisses++;
            }
        }

        SeamlessGenerationBatch batch = _queue.Drain(clamped, frame);
        var toGenerate = new List<SeamlessGenerationTask>(batch.Started);
        for (int i = 0; i < batch.Started.Count; i++)
        {
            SeamlessGenerationTask task = batch.Started[i];
            _resident[task.AnchorId] = new SeamlessResidentEntry(
                task.AnchorId,
                task.LodClass,
                task.LodBand,
                task.Detail,
                task.ChunkCount,
                task.Triangles,
                task.MemoryBytes,
                task.Priority,
                frame,
                frame);
        }

        TrimCacheToLimits(clamped, unload);

        var updates = new List<SeamlessStreamingUpdate>();
        foreach (KeyValuePair<WorldAnchorId, DesiredState> pair in desired)
        {
            DesiredState state = pair.Value;
            if (_resident.TryGetValue(pair.Key, out SeamlessResidentEntry? resident)
                && resident.LodClass == state.Target.LodClass
                && resident.LodBand == state.Decision.BandIndex)
            {
                updates.Add(new SeamlessStreamingUpdate(
                    pair.Key,
                    state.Target.LodClass,
                    state.Decision.BandIndex,
                    state.Decision.Detail,
                    state.Decision.BandBlend,
                    state.Priority,
                    state.Visible,
                    state.SystemTransform));
            }
        }

        updates.Sort(CompareUpdates);
        cancelled.Sort();
        unload.Sort(CompareUnload);
        DeduplicateUnload(unload);

        _cacheHits += frameHits;
        _cacheMisses += frameMisses;

        return new SeamlessFramePlan(
            frame,
            cameraAnchor,
            timeSeconds,
            clamped,
            toGenerate,
            updates,
            unload,
            cancelled,
            batch.RemainingTasks,
            batch.UsedObjects,
            batch.UsedChunks,
            batch.UsedTriangles,
            batch.UsedMemoryBytes,
            frameHits,
            frameMisses);
    }

    /// <summary>
    /// Порядок записей выгрузки: якорь, затем давность использования, полоса и кадр генерации.
    /// Ключ полностью определяет порядок, поэтому сортировка не зависит от устойчивости <see cref="List{T}.Sort()"/>.
    /// </summary>
    private static int CompareUnload(SeamlessResidentEntry a, SeamlessResidentEntry b)
    {
        int anchor = a.AnchorId.CompareTo(b.AnchorId);
        if (anchor != 0)
        {
            return anchor;
        }

        int used = a.LastUsedFrame.CompareTo(b.LastUsedFrame);
        if (used != 0)
        {
            return used;
        }

        int band = a.LodBand.CompareTo(b.LodBand);
        return band != 0 ? band : a.FrameGenerated.CompareTo(b.FrameGenerated);
    }

    /// <summary>
    /// Убирает повторные записи одного якоря: смена полосы LOD добавляет старую запись в выгрузку,
    /// а кеш в том же кадре может вытеснить и только что сгенерированную — потребитель, освобождающий
    /// ресурсы по идентификатору якоря, не должен освободить один и тот же якорь дважды.
    /// </summary>
    private static void DeduplicateUnload(List<SeamlessResidentEntry> unload)
    {
        int write = 0;
        for (int read = 0; read < unload.Count; read++)
        {
            if (write > 0 && unload[write - 1].AnchorId == unload[read].AnchorId)
            {
                // Оставляем более позднюю (актуальную) запись вытеснения.
                unload[write - 1] = unload[read];
                continue;
            }

            unload[write] = unload[read];
            write++;
        }

        if (write < unload.Count)
        {
            unload.RemoveRange(write, unload.Count - write);
        }
    }

    private void TrimCacheToLimits(SeamlessStreamingBudget budget, List<SeamlessResidentEntry> unload)
    {
        if (_resident.Count == 0)
        {
            return;
        }

        int count = 0;
        long chunks = 0;
        long triangles = 0;
        long memory = 0;
        foreach (SeamlessResidentEntry entry in _resident.Values)
        {
            count++;
            chunks += entry.ChunkCount;
            triangles += entry.Triangles;
            memory += entry.MemoryBytes;
        }

        if (!IsOverCacheLimits(budget, count, chunks, triangles, memory))
        {
            return;
        }

        // Порядок вытеснения не зависит от остальных записей, поэтому однократная сортировка
        // кандидатов даёт ту же последовательность жертв, что и повторный поиск минимума на
        // каждой итерации, но без O(n²) пересчёта сумм и повторного сканирования кеша.
        var candidates = new List<SeamlessResidentEntry>(_resident.Values);
        candidates.Sort(CompareEvictionOrder);

        for (int i = 0; i < candidates.Count; i++)
        {
            SeamlessResidentEntry victim = candidates[i];
            if (!_resident.Remove(victim.AnchorId))
            {
                continue;
            }

            unload.Add(victim);
            _totalEvictions++;
            count--;
            chunks -= victim.ChunkCount;
            triangles -= victim.Triangles;
            memory -= victim.MemoryBytes;

            if (!IsOverCacheLimits(budget, count, chunks, triangles, memory))
            {
                return;
            }
        }
    }

    private static bool IsOverCacheLimits(SeamlessStreamingBudget budget, int count, long chunks, long triangles, long memory)
        => count > budget.MaxCachedObjects
            || chunks > budget.MaxCachedChunks
            || triangles > budget.MaxCachedTriangles
            || memory > budget.MaxCachedMemoryBytes;

    /// <summary>
    /// Порядок вытеснения: сначала давно не использованные, затем низкоприоритетные,
    /// затем меньший якорь (детерминированный тай-брейк).
    /// </summary>
    private static int CompareEvictionOrder(SeamlessResidentEntry a, SeamlessResidentEntry b)
    {
        if (a.LastUsedFrame != b.LastUsedFrame)
        {
            return a.LastUsedFrame.CompareTo(b.LastUsedFrame);
        }

        int priority = a.Priority.CompareTo(b.Priority);
        if (priority != 0)
        {
            return priority;
        }

        return a.AnchorId.CompareTo(b.AnchorId);
    }

    private static SeamlessGenerationTask CreateTask(DesiredState state, int frame)
        => new(
            state.Target.AnchorId,
            state.Target.LodClass,
            state.Decision.BandIndex,
            state.Decision.Detail,
            state.Priority,
            state.Target.ChunkCount,
            state.Target.Triangles,
            state.Target.MemoryBytes,
            frame);

    private static int CompareUpdates(SeamlessStreamingUpdate a, SeamlessStreamingUpdate b)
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

        return a.LodBand.CompareTo(b.LodBand);
    }

    private static void ValidateTarget(SeamlessStreamTarget target)
    {
        if (target.AnchorId.IsNone)
        {
            throw new ArgumentException("Цель стриминга должна иметь непустой якорь.", nameof(target));
        }

        if (!Enum.IsDefined(typeof(SeamlessLodClass), target.LodClass))
        {
            throw new ArgumentOutOfRangeException(nameof(target), target.LodClass, "Неизвестный класс LOD.");
        }

        if (!double.IsFinite(target.RadiusAu) || target.RadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(target), target.RadiusAu, "Радиус цели должен быть конечным и положительным.");
        }

        if (!double.IsFinite(target.Importance))
        {
            throw new ArgumentOutOfRangeException(nameof(target), target.Importance, "Важность цели должна быть конечной.");
        }

        if (target.ChunkCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(target), target.ChunkCount, "Число чанков цели должно быть положительным.");
        }

        if (target.Triangles < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(target), target.Triangles, "Число треугольников цели не может быть отрицательным.");
        }

        if (target.MemoryBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(target), target.MemoryBytes, "Память цели не может быть отрицательной.");
        }
    }

    private readonly record struct DesiredState(
        SeamlessStreamTarget Target,
        SeamlessLodDecision Decision,
        double Priority,
        WorldTransform SystemTransform,
        bool Visible);
}
