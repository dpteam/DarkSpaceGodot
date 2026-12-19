namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Рантайм толпы по всей станции: стриминг по комнате, LOD дальних ярусов и бюджеты
/// плотности поверх <see cref="StationCrowdRoamPlan"/>.
/// </summary>
/// <remarks>
/// <para>
/// Один экземпляр на станцию. <see cref="Evaluate"/> не хранит времени и не накапливает
/// состояние: кадр зависит только от плана, бюджета, времени и позиции игрока. Это позволяет
/// тестировать стриминг/LOD/бюджеты без Godot.
/// </para>
/// <para>
/// Видимость: текущая зона и её соседи по реальным проёмам (плюс лимит
/// <see cref="StationCrowdBudget.MaxVisibleAreas"/>). Жители дальних ярусов никогда не рисуются
/// полной моделью: они переходят на упрощённую модель/билборд и отсекаются по дистанции.
/// </para>
/// </remarks>
public sealed class StationCrowdRoamRuntime
{
    private readonly List<StationCrowdInstance> _full = new();
    private readonly List<StationCrowdInstance> _simplified = new();
    private readonly List<StationCrowdInstance> _billboard = new();
    private readonly List<Candidate> _candidates = new();

    private static readonly StationCrowdKeepout[] NoObstacles = Array.Empty<StationCrowdKeepout>();

    private readonly struct Candidate
    {
        public Candidate(
            int index,
            double distance,
            int slot,
            int areaIndex,
            int level,
            float x,
            float y,
            float z,
            float yaw,
            float walkBlend,
            float stepPhase)
        {
            Index = index;
            Distance = distance;
            Slot = slot;
            AreaIndex = areaIndex;
            Level = level;
            X = x;
            Y = y;
            Z = z;
            Yaw = yaw;
            WalkBlend = walkBlend;
            StepPhase = stepPhase;
        }

        public int Index { get; }

        public double Distance { get; }

        public int Slot { get; }

        public int AreaIndex { get; }

        public int Level { get; }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public float Yaw { get; }

        public float WalkBlend { get; }

        public float StepPhase { get; }
    }

    /// <summary>Создаёт рантайм для плана по всей станции.</summary>
    /// <param name="plan">План толпы по схеме станции.</param>
    /// <param name="budget">Бюджет отрисовки; по умолчанию <see cref="StationCrowdBudget.Normal"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public StationCrowdRoamRuntime(StationCrowdRoamPlan plan, StationCrowdBudget? budget = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Plan = plan;
        Budget = budget ?? StationCrowdBudget.Normal;
    }

    /// <summary>План толпы по всей станции.</summary>
    public StationCrowdRoamPlan Plan { get; }

    /// <summary>Бюджет отрисовки.</summary>
    public StationCrowdBudget Budget { get; }

    /// <summary>
    /// Строит кадр толпы для позиции игрока.
    /// </summary>
    /// <param name="timeSeconds">Время прогулки по станции, секунды.</param>
    /// <param name="cameraX">X игрока.</param>
    /// <param name="cameraY">Высота пола игрока.</param>
    /// <param name="cameraZ">Z игрока.</param>
    /// <param name="currentRoomId">Текущая зона (AreaId/ZoneId); <see langword="null"/> — обзор всех зон.</param>
    /// <param name="lowSpec">Применить LowSpec-бюджет и билборды для дальних ярусов.</param>
    /// <param name="viewerLevel">Ярус игрока; -1 — определить по текущей зоне.</param>
    /// <returns>Кадр с инстансами и статистикой (валиден до следующего вызова).</returns>
    public StationCrowdFrame Evaluate(
        float timeSeconds,
        float cameraX,
        float cameraY,
        float cameraZ,
        string? currentRoomId,
        bool lowSpec = false,
        int viewerLevel = -1)
    {
        StationCrowdBudget budget = lowSpec ? StationCrowdBudget.LowSpec : Budget;
        IReadOnlyList<StationCrowdRoamArea> areas = Plan.Areas;
        int areaCount = areas.Count;
        var visible = new bool[areaCount];
        int currentIndex = currentRoomId is null ? -1 : Plan.FindAreaIndex(currentRoomId);
        int visibleCount = 0;
        if (currentRoomId is null)
        {
            for (int i = 0; i < areaCount; i++)
            {
                visible[i] = true;
            }

            visibleCount = areaCount;
        }
        else if (currentIndex >= 0)
        {
            visible[currentIndex] = true;
            visibleCount = 1;
            IReadOnlyList<int> neighbours = Plan.NeighboursOf(currentIndex);
            for (int i = 0; i < neighbours.Count; i++)
            {
                if (!visible[neighbours[i]])
                {
                    visible[neighbours[i]] = true;
                    visibleCount++;
                }
            }
        }

        int level = viewerLevel >= 0
            ? viewerLevel
            : currentIndex >= 0 ? areas[currentIndex].Level : 0;

        if (currentRoomId is not null && visibleCount > budget.MaxVisibleAreas)
        {
            visibleCount = LimitVisibleAreas(visible, areaCount, currentIndex, cameraX, cameraZ, budget.MaxVisibleAreas);
        }

        var visibleLevels = new bool[Math.Max(1, Plan.LevelCount)];
        for (int i = 0; i < areaCount; i++)
        {
            if (visible[i] && areas[i].Level >= 0 && areas[i].Level < visibleLevels.Length)
            {
                visibleLevels[areas[i].Level] = true;
            }
        }

        int visibleDeckCount = 0;
        for (int i = 0; i < visibleLevels.Length; i++)
        {
            if (visibleLevels[i])
            {
                visibleDeckCount++;
            }
        }

        _full.Clear();
        _simplified.Clear();
        _billboard.Clear();
        _candidates.Clear();

        IReadOnlyList<StationCrowdRoamer> residents = Plan.Residents;
        int culledByRoom = 0;
        int pushedCount = 0;
        for (int i = 0; i < residents.Count; i++)
        {
            StationCrowdRoamer resident = residents[i];
            resident.Evaluate(
                timeSeconds,
                out float x,
                out float y,
                out float z,
                out float yaw,
                out float walkBlend,
                out float stepPhase,
                out int areaIndex,
                out int residentLevel);
            if (areaIndex < 0 || areaIndex >= areaCount || !visible[areaIndex])
            {
                culledByRoom++;
                continue;
            }

            StationCrowdRoamArea area = areas[areaIndex];
            bool onViewerLevel = residentLevel == level && MathF.Abs(y - cameraY) <= 1.6f;
            IReadOnlyList<StationCrowdKeepout> obstacles = area.IsLegacy
                ? StationCrowdCatalog.Obstacles
                : NoObstacles;
            StationCrowdAvoidance.ResolveResident(
                area.MinX,
                area.MaxX,
                area.MinZ,
                area.MaxZ,
                obstacles,
                x,
                z,
                yaw,
                cameraX,
                cameraZ,
                playerActive: onViewerLevel,
                out float resolvedX,
                out float resolvedZ,
                out bool pushed);
            if (pushed)
            {
                pushedCount++;
            }

            float dx = resolvedX - cameraX;
            float dy = y - cameraY;
            float dz = resolvedZ - cameraZ;
            double distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            _candidates.Add(new Candidate(
                i,
                distance,
                resident.Slot,
                areaIndex,
                residentLevel,
                resolvedX,
                y,
                resolvedZ,
                yaw,
                walkBlend,
                stepPhase));
        }

        _candidates.Sort(CompareCandidates);

        int culledByBudget = 0;
        int culledByDeck = 0;
        int maxFull = Math.Max(0, budget.MaxFull);
        int maxSimplified = Math.Max(0, budget.MaxSimplified);
        int maxBillboard = Math.Max(0, budget.MaxBillboard);
        var perArea = new int[areaCount];
        for (int i = 0; i < _candidates.Count; i++)
        {
            Candidate candidate = _candidates[i];
            if (candidate.AreaIndex < 0 || candidate.AreaIndex >= perArea.Length)
            {
                culledByBudget++;
                continue;
            }

            if (perArea[candidate.AreaIndex] >= budget.MaxPerArea)
            {
                // Плотность на экране: в одной зоне одновременно видно не больше MaxPerArea.
                culledByBudget++;
                continue;
            }

            StationCrowdRoamer resident = residents[candidate.Index];
            float distance = (float)candidate.Distance;
            bool offLevel = candidate.Level != level || MathF.Abs(candidate.Y - cameraY) > 0.5f;
            if (offLevel)
            {
                // Дальние палубы никогда не рисуются полной моделью: только упрощённая или билборд.
                if (distance > budget.BillboardDistance)
                {
                    culledByDeck++;
                    continue;
                }

                if (!lowSpec && distance <= budget.SimplifiedDistance && _simplified.Count < maxSimplified)
                {
                    _simplified.Add(BuildInstance(resident, candidate));
                    perArea[candidate.AreaIndex]++;
                }
                else if (_billboard.Count < maxBillboard)
                {
                    _billboard.Add(BuildInstance(resident, candidate));
                    perArea[candidate.AreaIndex]++;
                }
                else
                {
                    culledByBudget++;
                }

                continue;
            }

            StationCrowdInstance instance = BuildInstance(resident, candidate);
            if (distance <= budget.FullDistance && _full.Count < maxFull)
            {
                _full.Add(instance);
                perArea[candidate.AreaIndex]++;
            }
            else if (distance <= budget.SimplifiedDistance && _simplified.Count < maxSimplified)
            {
                _simplified.Add(instance);
                perArea[candidate.AreaIndex]++;
            }
            else if (distance <= budget.BillboardDistance && _billboard.Count < maxBillboard)
            {
                _billboard.Add(instance);
                perArea[candidate.AreaIndex]++;
            }
            else
            {
                culledByBudget++;
            }
        }

        return new StationCrowdFrame(
            _full,
            _simplified,
            _billboard,
            residents.Count,
            culledByRoom,
            culledByBudget,
            culledByDeck,
            pushedCount,
            visibleCount,
            visibleDeckCount,
            lowSpec,
            budget);
    }

    private int LimitVisibleAreas(
        bool[] visible,
        int areaCount,
        int currentIndex,
        float cameraX,
        float cameraZ,
        int limit)
    {
        if (limit <= 0)
        {
            if (currentIndex >= 0)
            {
                visible[currentIndex] = false;
            }

            return 0;
        }

        var order = new List<int>(areaCount);
        for (int i = 0; i < areaCount; i++)
        {
            if (visible[i] && i != currentIndex)
            {
                order.Add(i);
            }
        }

        order.Sort((a, b) =>
        {
            float da = AreaDistanceSquared(a, cameraX, cameraZ);
            float db = AreaDistanceSquared(b, cameraX, cameraZ);
            int byDistance = da.CompareTo(db);
            return byDistance != 0 ? byDistance : a.CompareTo(b);
        });

        int keep = limit - (currentIndex >= 0 ? 1 : 0);
        for (int i = 0; i < areaCount; i++)
        {
            visible[i] = i == currentIndex;
        }

        for (int i = 0; i < order.Count && i < keep; i++)
        {
            visible[order[i]] = true;
        }

        return Math.Max(0, keep) + (currentIndex >= 0 ? 1 : 0);
    }

    private float AreaDistanceSquared(int areaIndex, float cameraX, float cameraZ)
    {
        StationCrowdRoamArea area = Plan.Areas[areaIndex];
        float cx = (area.MinX + area.MaxX) * 0.5f;
        float cz = (area.MinZ + area.MaxZ) * 0.5f;
        float dx = cx - cameraX;
        float dz = cz - cameraZ;
        return (dx * dx) + (dz * dz);
    }

    private static StationCrowdInstance BuildInstance(StationCrowdRoamer resident, Candidate candidate)
    {
        return new StationCrowdInstance(
            resident.Slot,
            candidate.AreaIndex,
            resident.PaletteIndex,
            candidate.X,
            candidate.Y,
            candidate.Z,
            candidate.Yaw,
            candidate.WalkBlend,
            candidate.StepPhase,
            resident.Scale,
            resident.Race,
            resident.Body,
            resident.HeightScale,
            resident.WidthScale);
    }

    private static int CompareCandidates(Candidate a, Candidate b)
    {
        int byDistance = a.Distance.CompareTo(b.Distance);
        return byDistance != 0 ? byDistance : a.Slot.CompareTo(b.Slot);
    }
}