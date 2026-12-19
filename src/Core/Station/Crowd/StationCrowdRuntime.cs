namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Кадр толпы: готовые инстансы по уровням детализации и статистика отсечения.
/// </summary>
/// <remarks>
/// Списки — это представление, действительное до следующего вызова
/// <see cref="StationCrowdRuntime.Evaluate"/>: рантайм переиспользует буферы, чтобы не мусорить
/// в GC на каждом кадре. Если нужен снимок надолго — скопируйте списки.
/// </remarks>
public sealed class StationCrowdFrame
{
    internal StationCrowdFrame(
        IReadOnlyList<StationCrowdInstance> full,
        IReadOnlyList<StationCrowdInstance> simplified,
        IReadOnlyList<StationCrowdInstance> billboard,
        int residentCount,
        int culledByRoom,
        int culledByBudget,
        int visibleRoomCount,
        bool lowSpec,
        StationCrowdBudget budget)
    {
        Full = full;
        Simplified = simplified;
        Billboard = billboard;
        ResidentCount = residentCount;
        CulledByRoom = culledByRoom;
        CulledByBudget = culledByBudget;
        VisibleRoomCount = visibleRoomCount;
        LowSpec = lowSpec;
        Budget = budget;
    }

    /// <summary>Инстансы полной модели (анимированные конечности).</summary>
    public IReadOnlyList<StationCrowdInstance> Full { get; }

    /// <summary>Инстансы упрощённой модели.</summary>
    public IReadOnlyList<StationCrowdInstance> Simplified { get; }

    /// <summary>Инстансы-билборды.</summary>
    public IReadOnlyList<StationCrowdInstance> Billboard { get; }

    /// <summary>Всего жителей в плане.</summary>
    public int ResidentCount { get; }

    /// <summary>Сколько жителей отсечено по комнатам (другая комната).</summary>
    public int CulledByRoom { get; }

    /// <summary>Сколько видимых жителей отсечено по дистанции/бюджету.</summary>
    public int CulledByBudget { get; }

    /// <summary>Сколько комнат считается видимыми в этом кадре.</summary>
    public int VisibleRoomCount { get; }

    /// <summary>Применён ли LowSpec-бюджет.</summary>
    public bool LowSpec { get; }

    /// <summary>Применённый бюджет.</summary>
    public StationCrowdBudget Budget { get; }

    /// <summary>Сколько инстансов реально рисуется.</summary>
    public int DrawnCount => Full.Count + Simplified.Count + Billboard.Count;
}

/// <summary>
/// Рантайм толпы: детерминированно раскладывает жителей по LOD и комнатам для текущей камеры.
/// </summary>
/// <remarks>
/// <para>
/// Один экземпляр на хаб. <see cref="Evaluate"/> не хранит времени и не накапливает состояние:
/// результат зависит только от плана, бюджета, времени и позиции игрока/камеры. Это позволяет
/// тестировать LOD и room-culling без Godot.
/// </para>
/// <para>
/// Room-culling: видны только текущая комната и смежные (см. <see cref="StationCrowdCatalog"/>).
/// Если <c>currentRoomId</c> равен <see langword="null"/>, видны все комнаты (отладочный обзор).
/// Пустая/неизвестная строка — не видно ни одной.
/// </para>
/// </remarks>
public sealed class StationCrowdRuntime
{
    private readonly List<StationCrowdInstance> _full = new();
    private readonly List<StationCrowdInstance> _simplified = new();
    private readonly List<StationCrowdInstance> _billboard = new();
    private readonly List<Candidate> _candidates = new();

    private readonly struct Candidate
    {
        public Candidate(int index, double distance, int slot)
        {
            Index = index;
            Distance = distance;
            Slot = slot;
        }

        public int Index { get; }

        public double Distance { get; }

        public int Slot { get; }
    }

    /// <summary>Создаёт рантайм для плана толпы.</summary>
    /// <param name="plan">План толпы.</param>
    /// <param name="budget">Бюджет отрисовки; по умолчанию <see cref="StationCrowdBudget.Normal"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public StationCrowdRuntime(StationCrowdPlan plan, StationCrowdBudget? budget = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Plan = plan;
        Budget = budget ?? StationCrowdBudget.Normal;
    }

    /// <summary>План толпы.</summary>
    public StationCrowdPlan Plan { get; }

    /// <summary>Обычный бюджет.</summary>
    public StationCrowdBudget Budget { get; }

    /// <summary>
    /// Строит кадр толпы для камеры/игрока.
    /// </summary>
    /// <param name="timeSeconds">Время прогулки, секунды.</param>
    /// <param name="cameraX">X игрока/камеры.</param>
    /// <param name="cameraY">Y игрока/камеры.</param>
    /// <param name="cameraZ">Z игрока/камеры.</param>
    /// <param name="currentRoomId">Текущая комната; <see langword="null"/> — все комнаты (обзор).</param>
    /// <param name="lowSpec">Применить LowSpec-бюджет вместо обычного.</param>
    /// <returns>Кадр с инстансами и статистикой (валиден до следующего вызова).</returns>
    public StationCrowdFrame Evaluate(
        float timeSeconds,
        float cameraX,
        float cameraY,
        float cameraZ,
        string? currentRoomId,
        bool lowSpec = false)
    {
        StationCrowdBudget budget = lowSpec ? StationCrowdBudget.LowSpec : Budget;
        IReadOnlyList<StationCrowdRoom> rooms = StationCrowdCatalog.Rooms;
        int visibleRoomCount = 0;
        for (int i = 0; i < rooms.Count; i++)
        {
            if (StationCrowdCatalog.IsRoomVisible(currentRoomId, rooms[i].Index))
            {
                visibleRoomCount++;
            }
        }

        _full.Clear();
        _simplified.Clear();
        _billboard.Clear();
        _candidates.Clear();

        IReadOnlyList<StationCrowdResident> residents = Plan.Residents;
        int culledByRoom = 0;
        for (int i = 0; i < residents.Count; i++)
        {
            StationCrowdResident resident = residents[i];
            if (!StationCrowdCatalog.IsRoomVisible(currentRoomId, resident.RoomIndex))
            {
                culledByRoom++;
                continue;
            }

            resident.Evaluate(timeSeconds, out float x, out float z, out _, out _, out _);
            float dx = x - cameraX;
            float dy = -cameraY;
            float dz = z - cameraZ;
            double distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            _candidates.Add(new Candidate(i, distance, resident.Slot));
        }

        _candidates.Sort(CompareCandidates);

        int culledByBudget = 0;
        int maxFull = Math.Max(0, budget.MaxFull);
        int maxSimplified = Math.Max(0, budget.MaxSimplified);
        int maxBillboard = Math.Max(0, budget.MaxBillboard);
        for (int i = 0; i < _candidates.Count; i++)
        {
            Candidate candidate = _candidates[i];
            StationCrowdResident resident = residents[candidate.Index];
            float distance = (float)candidate.Distance;
            StationCrowdInstance instance = BuildInstance(resident, timeSeconds);
            if (distance <= budget.FullDistance && _full.Count < maxFull)
            {
                _full.Add(instance);
            }
            else if (distance <= budget.SimplifiedDistance && _simplified.Count < maxSimplified)
            {
                _simplified.Add(instance);
            }
            else if (distance <= budget.BillboardDistance && _billboard.Count < maxBillboard)
            {
                _billboard.Add(instance);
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
            visibleRoomCount,
            lowSpec,
            budget);
    }

    private static StationCrowdInstance BuildInstance(StationCrowdResident resident, float timeSeconds)
    {
        resident.Evaluate(
            timeSeconds,
            out float x,
            out float z,
            out float yaw,
            out float walkBlend,
            out float stepPhase);
        return new StationCrowdInstance(
            resident.Slot,
            resident.RoomIndex,
            resident.PaletteIndex,
            x,
            0.0f,
            z,
            yaw,
            walkBlend,
            stepPhase,
            resident.Scale);
    }

    private static int CompareCandidates(Candidate a, Candidate b)
    {
        int byDistance = a.Distance.CompareTo(b.Distance);
        return byDistance != 0 ? byDistance : a.Slot.CompareTo(b.Slot);
    }
}