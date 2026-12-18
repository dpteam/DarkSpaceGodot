using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Seamless;

/// <summary>Полоса масштаба бесшовного мира (единицы рендера и размер ячейки floating origin).</summary>
public enum SeamlessScaleBand
{
    /// <summary>Орбитальная полоса: 1 единица рендера = 1 а.е., ячейка <see cref="SeamlessFloatingOrigin.OrbitCellSizeAu"/>.</summary>
    System = 0,

    /// <summary>Планетарная полоса: 1 единица рендера = 1 км, ячейка <see cref="SeamlessFloatingOrigin.PlanetCellSizeAu"/>.</summary>
    Planetary = 1,

    /// <summary>Локальная полоса (посадка/поверхность): 1 единица рендера = 1 км, ячейка <see cref="SeamlessFloatingOrigin.LandingCellSizeAu"/>.</summary>
    Local = 2,
}

/// <summary>Параметры создания <see cref="SeamlessFlightRig"/> (радиусы тел в а.е., наличие станции, качество).</summary>
public sealed record SeamlessFlightRigOptions
{
    /// <summary>Радиус звезды, а.е.</summary>
    public double StarRadiusAu { get; init; }

    /// <summary>Радиус станции, а.е. (0 — станции нет).</summary>
    public double StationRadiusAu { get; init; }

    /// <summary>Есть ли в системе станция.</summary>
    public bool HasStation { get; init; }

    /// <summary>Индекс планеты-хозяина станции (-1 — станция привязана к корню системы).</summary>
    public int StationHostBodyIndex { get; init; } = -1;

    /// <summary>Радиусы планет/лун по индексам модели, а.е.</summary>
    public IReadOnlyList<double> BodyRadiiAu { get; init; } = Array.Empty<double>();

    /// <summary>Характерный радиус корабля для LOD/стриминга, а.е.</summary>
    public double ShipRadiusAu { get; init; } = SeamlessUnits.MetersToAu(50.0);

    /// <summary>Привязка качества мира (если <see langword="null"/> — безопасный фолбэк для не-LowSpec).</summary>
    public SeamlessQualityBinding? Quality { get; init; }
}

/// <summary>Входные данные одного кадра полёта для <see cref="SeamlessFlightRig.Update"/>.</summary>
/// <param name="TimeSeconds">Модельное время, с.</param>
/// <param name="ShipPositionAu">Системная позиция корабля (фокус камеры), а.е.</param>
/// <param name="ShipVelocityAuPerSec">Системная скорость корабля, а.е./с.</param>
/// <param name="ShipOrientation">Ориентация корабля в системе.</param>
/// <param name="StarPositionAu">Системная позиция звезды, а.е.</param>
/// <param name="BodyPositionsAu">Системные позиции планет/лун по индексам модели, а.е.</param>
/// <param name="StationPositionAu">Системная позиция станции, а.е. (если станции нет — игнорируется).</param>
/// <param name="StationPresent">Передана ли валидная позиция станции.</param>
/// <param name="Docked">Пристыкован ли корабль к станции в этом кадре.</param>
/// <param name="Band">Полоса масштаба кадра.</param>
public readonly record struct SeamlessFlightFrameInput(
    double TimeSeconds,
    Vector3D ShipPositionAu,
    Vector3D ShipVelocityAuPerSec,
    Quaternion ShipOrientation,
    Vector3D StarPositionAu,
    IReadOnlyList<Vector3D>? BodyPositionsAu,
    Vector3D StationPositionAu,
    bool StationPresent,
    bool Docked,
    SeamlessScaleBand Band);

/// <summary>
/// Чистый адаптер Phase 0 ядра бесшовного мира к полёту звёздной системы.
/// </summary>
/// <remarks>
/// <para>
/// Владеет <see cref="WorldAnchorGraph"/> (якоря системы: звезда, планеты, станция, корабль;
/// док/отстыковка через <see cref="WorldAnchorGraph.DockShipPreservingPosition"/> и
/// <see cref="WorldAnchorGraph.UndockShipPreservingPosition"/>), <see cref="SeamlessFloatingOrigin"/>
/// (по одному на полосу масштаба), <see cref="SeamlessLodPolicy"/> и
/// <see cref="SeamlessStreamingPlanner"/>.
/// </para>
/// <para>
/// <b>Floating origin.</b> На каждом кадре начало координат текущей полосы перебазируется в центр
/// ячейки, содержащей корабль (<see cref="SeamlessFloatingOrigin.TryRebaseForCamera"/>).
/// <see cref="AbsoluteRenderAu"/> даёт позицию в системе отсчёта этого начала,
/// <see cref="FocusRelativeAu"/> — позицию относительно фокуса-корабля (её использует камера-в-фокусе
/// полёта). При перебазировании обе величины непрерывны: разности между объектами и фокусом
/// сохраняются в double без скачков.
/// </para>
/// <para>
/// Экземпляр не потокобезопасен и рассчитан на вызов из главного потока; в горячем цикле
/// <see cref="Update"/> не создаёт новых коллекций (кроме периодического
/// <see cref="SeamlessStreamingPlanner.PlanFrame"/> раз в <see cref="PlannerIntervalFrames"/> кадров).
/// </para>
/// </remarks>
public sealed class SeamlessFlightRig
{
    /// <summary>Индекс-база идентификаторов планетных якорей (<c>BodyAnchorBase + индекс тела</c>).</summary>
    public const ulong BodyAnchorBase = 100UL;

    /// <summary>Идентификатор якоря звезды.</summary>
    public static readonly WorldAnchorId StarAnchorId = new(2UL);

    /// <summary>Идентификатор якоря станции.</summary>
    public static readonly WorldAnchorId StationAnchorId = new(50UL);

    /// <summary>Идентификатор якоря корабля.</summary>
    public static readonly WorldAnchorId ShipAnchorId = new(40UL);

    /// <summary>Интервал вызова планировщика стриминга (кадров); смена полосы/дока планирует сразу.</summary>
    public const int PlannerIntervalFrames = 6;

    private const int BandCount = 3;

    private readonly WorldAnchorGraph _graph;
    private readonly SeamlessLodPolicy _lodPolicy = SeamlessLodPolicy.Default;
    private readonly SeamlessStreamingPlanner _planner;
    private readonly SeamlessQualityBinding _quality;
    private readonly SeamlessStreamingBudget _budget;
    private readonly SeamlessFloatingOrigin[] _origins = new SeamlessFloatingOrigin[BandCount];
    private readonly int _bodyCount;
    private readonly double[] _bodyRadiiAu;
    private readonly double[] _bodyDistancesAu;
    private readonly SeamlessLodDecision[] _bodyLod;
    private readonly bool[] _bodyVisible;
    private readonly double _starRadiusAu;
    private readonly double _stationRadiusAu;
    private readonly double _shipRadiusAu;
    private readonly double _objectCullDistanceAu;
    private readonly bool _hasStation;

    private int _framesSincePlan;
    private bool _firstPlanPending = true;
    private SeamlessScaleBand _lastPlannedBand = SeamlessScaleBand.System;
    private bool _lastPlannedDocked;
    private SeamlessLodDecision _starLod;
    private SeamlessLodDecision _stationLod;
    private SeamlessLodDecision _shipLod;
    private OriginShift _lastShift;
    private bool _rebasedThisFrame;

    /// <summary>Создаёт адаптер полёта с графом якорей, origin-полосами, LOD и планировщиком.</summary>
    /// <param name="options">Параметры системы и качества.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="options"/> равен <see langword="null"/>.</exception>
    public SeamlessFlightRig(SeamlessFlightRigOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _quality = options.Quality ?? SeamlessQualityBinding.Fallback(lowSpec: false);
        _budget = _quality.Budget;
        _hasStation = options.HasStation;
        _starRadiusAu = SanitizeRadius(options.StarRadiusAu);
        _stationRadiusAu = SanitizeRadius(options.StationRadiusAu);
        _shipRadiusAu = SanitizeRadius(options.ShipRadiusAu);
        IReadOnlyList<double> radii = options.BodyRadiiAu ?? Array.Empty<double>();
        _bodyCount = radii.Count;
        _bodyRadiiAu = new double[_bodyCount];
        _bodyDistancesAu = new double[_bodyCount];
        _bodyLod = new SeamlessLodDecision[_bodyCount];
        _bodyVisible = new bool[_bodyCount];
        for (int i = 0; i < _bodyCount; i++)
        {
            _bodyRadiiAu[i] = SanitizeRadius(radii[i]);
        }

        double planetLodDistance = _lodPolicy.ProfileFor(SeamlessLodClass.Planet).MaxDistanceAu;
        _objectCullDistanceAu = _quality.ObjectCullDistanceAu(planetLodDistance);

        _graph = new WorldAnchorGraph();
        _graph.AddAnchor(StarAnchorId, AnchorKind.Star, null, WorldTransform.Identity);
        for (int i = 0; i < _bodyCount; i++)
        {
            _graph.AddAnchor(BodyAnchorId(i), AnchorKind.Planet, StarAnchorId, WorldTransform.Identity);
        }

        if (_hasStation)
        {
            WorldAnchorId? host = options.StationHostBodyIndex >= 0 && options.StationHostBodyIndex < _bodyCount
                ? BodyAnchorId(options.StationHostBodyIndex)
                : null;
            _graph.AddAnchor(StationAnchorId, AnchorKind.Station, host, WorldTransform.Identity);
        }

        _graph.AddAnchor(ShipAnchorId, AnchorKind.Ship, null, WorldTransform.Identity);

        _origins[(int)SeamlessScaleBand.System] = new SeamlessFloatingOrigin(SeamlessFloatingOrigin.OrbitCellSizeAu);
        _origins[(int)SeamlessScaleBand.Planetary] = new SeamlessFloatingOrigin(SeamlessFloatingOrigin.PlanetCellSizeAu);
        _origins[(int)SeamlessScaleBand.Local] = new SeamlessFloatingOrigin(SeamlessFloatingOrigin.LandingCellSizeAu);

        double shipRadius = _shipRadiusAu;
        _planner = new SeamlessStreamingPlanner(_graph, _lodPolicy);
        _planner.RegisterTarget(new SeamlessStreamTarget(
            StarAnchorId,
            SeamlessLodClass.Star,
            _starRadiusAu,
            Importance: 0.35,
            Visible: true,
            ChunkCount: 1,
            Triangles: 2_000,
            MemoryBytes: 16L * 1024L));
        for (int i = 0; i < _bodyCount; i++)
        {
            _planner.RegisterTarget(new SeamlessStreamTarget(
                BodyAnchorId(i),
                SeamlessLodClass.Planet,
                _bodyRadiiAu[i],
                Importance: 0.6,
                Visible: true,
                ChunkCount: 1,
                Triangles: 4_000,
                MemoryBytes: 64L * 1024L));
        }

        if (_hasStation)
        {
            _planner.RegisterTarget(new SeamlessStreamTarget(
                StationAnchorId,
                SeamlessLodClass.Station,
                _stationRadiusAu,
                Importance: 0.8,
                Visible: true,
                ChunkCount: 1,
                Triangles: 2_000,
                MemoryBytes: 32L * 1024L));
        }

        _planner.RegisterTarget(new SeamlessStreamTarget(
            ShipAnchorId,
            SeamlessLodClass.Ship,
            shipRadius,
            Importance: 0.5,
            Visible: true,
            ChunkCount: 1,
            Triangles: 1_000,
            MemoryBytes: 16L * 1024L));
    }

    /// <summary>Граф якорей (для диагностики/тестов; изменять извне не следует).</summary>
    public WorldAnchorGraph Graph => _graph;

    /// <summary>Привязка качества мира, использованная адаптером.</summary>
    public SeamlessQualityBinding Quality => _quality;

    /// <summary>Планировщик стриминга (LOD + очередь + кеш резидентов).</summary>
    public SeamlessStreamingPlanner Planner => _planner;

    /// <summary>Есть ли в системе станция (и её якорь).</summary>
    public bool HasStation => _hasStation;

    /// <summary>Число планет/лун, известных адаптеру.</summary>
    public int BodyCount => _bodyCount;

    /// <summary>Был ли хотя бы один успешный кадр.</summary>
    public bool HasState { get; private set; }

    /// <summary>Был ли последний вызов <see cref="Update"/> пропущен из-за неконечных входных данных.</summary>
    public bool SkippedNonFinite { get; private set; }

    /// <summary>Полоса масштаба последнего успешного кадра.</summary>
    public SeamlessScaleBand CurrentBand { get; private set; }

    /// <summary>Единиц рендера на 1 а.е. в текущей полосе (System → 1, Planetary/Local → км в а.е.).</summary>
    public double UnitsPerAu { get; private set; } = 1.0;

    /// <summary>Размер ячейки floating origin текущей полосы, а.е.</summary>
    public double CurrentCellSizeAu { get; private set; } = SeamlessFloatingOrigin.OrbitCellSizeAu;

    /// <summary>Текущее начало координат (render-space ноль) в системе, а.е.</summary>
    public Vector3D OriginAu { get; private set; }

    /// <summary>Фокус (корабль) в render-space текущего начала, а.е.</summary>
    public Vector3D FocusRenderAu { get; private set; }

    /// <summary>Было ли перебазирование начала координат в последнем кадре.</summary>
    public bool RebasedThisFrame => _rebasedThisFrame;

    /// <summary>Сдвиг начала координат последнего кадра (нулевой, если перебазирования не было).</summary>
    public OriginShift LastShift => _lastShift;

    /// <summary>Сколько раз начало координат текущей полосы фактически менялось.</summary>
    public int RebaseCount => _origins[(int)CurrentBand].RebaseCount;

    /// <summary>Суммарное число перебазирований по всем полосам.</summary>
    public int TotalRebaseCount
    {
        get
        {
            int total = 0;
            for (int i = 0; i < BandCount; i++)
            {
                total += _origins[i].RebaseCount;
            }

            return total;
        }
    }

    /// <summary>Пристыкован ли корабль (якорь <see cref="AnchorKind.DockedShip"/> под станцией).</summary>
    public bool IsDocked => _graph.GetAnchor(ShipAnchorId).Kind == AnchorKind.DockedShip;

    /// <summary>Эффективная дистанция отсечения далёких объектов, а.е.</summary>
    public double ObjectCullDistanceAu => _objectCullDistanceAu;

    /// <summary>Решение LOD звезды в последнем кадре.</summary>
    public SeamlessLodDecision StarLod => _starLod;

    /// <summary>Решение LOD станции в последнем кадре.</summary>
    public SeamlessLodDecision StationLod => _stationLod;

    /// <summary>Решение LOD корабля в последнем кадре.</summary>
    public SeamlessLodDecision ShipLod => _shipLod;

    /// <summary>Видима ли станция по LOD и дистанции отсечения (в последнем кадре).</summary>
    public bool IsStationVisible => _hasStation && _stationLod.Visible && _stationLod.DistanceAu <= _objectCullDistanceAu;

    /// <summary>Последний план стриминга (обновляется раз в <see cref="PlannerIntervalFrames"/> кадров).</summary>
    public SeamlessFramePlan? LastPlan { get; private set; }

    /// <summary>Число резидентных записей планировщика.</summary>
    public int PlannerResidentCount => _planner.ResidentCount;

    /// <summary>Число ожидающих задач планировщика.</summary>
    public int PlannerPendingCount => _planner.PendingCount;

    /// <summary>Номер последнего спланированного кадра (0 — ещё не планировали).</summary>
    public int PlannerFrameIndex => _planner.FrameIndex;

    /// <summary>Возвращает идентификатор якоря планеты/луны по индексу модели.</summary>
    /// <param name="bodyIndex">Индекс тела.</param>
    public static WorldAnchorId BodyAnchorId(int bodyIndex)
    {
        if (bodyIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bodyIndex), bodyIndex, "Индекс тела не может быть отрицательным.");
        }

        return new WorldAnchorId(BodyAnchorBase + (ulong)bodyIndex);
    }

    /// <summary>Решение LOD планеты/луны по индексу модели.</summary>
    /// <param name="bodyIndex">Индекс тела.</param>
    public SeamlessLodDecision BodyLod(int bodyIndex) => _bodyLod[bodyIndex];

    /// <summary>Расстояние от корабля до планеты/луны в последнем кадре, а.е.</summary>
    /// <param name="bodyIndex">Индекс тела.</param>
    public double BodyDistanceAu(int bodyIndex) => _bodyDistancesAu[bodyIndex];

    /// <summary>Видима ли планета/луна по LOD и дистанции отсечения в последнем кадре.</summary>
    /// <param name="bodyIndex">Индекс тела.</param>
    public bool IsBodyVisible(int bodyIndex)
        => bodyIndex >= 0 && bodyIndex < _bodyCount && _bodyVisible[bodyIndex];

    /// <summary>Синхронизирует якоря, перебазирует origin, оценивает LOD и (по интервалу) планирует стриминг.</summary>
    /// <param name="input">Состояние кадра полёта.</param>
    /// <returns><see langword="true"/>, если кадр принят; <see langword="false"/> при неконечных данных (состояние сохранено).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Полоса масштаба <see cref="SeamlessScaleBand"/> вне диапазона.</exception>
    public bool Update(in SeamlessFlightFrameInput input)
    {
        if (!Enum.IsDefined(typeof(SeamlessScaleBand), input.Band))
        {
            // Значение полосы приходит из данных/сериализации: без проверки индекс _origins
            // выбросил бы IndexOutOfRangeException глубоко внутри кадра.
            throw new ArgumentOutOfRangeException(
                nameof(input),
                input.Band,
                "Неизвестная полоса масштаба бесшовного мира.");
        }

        if (!IsInputFinite(in input))
        {
            SkippedNonFinite = true;
            return false;
        }

        SkippedNonFinite = false;
        bool bandChanged = !HasState || input.Band != CurrentBand;
        bool dockedBefore = HasState && IsDocked;

        // 1. Внешние состояния якорей: звезда, планеты, станция (ориентации тел в полёте не заданы).
        var starState = new AnchorSystemState(input.StarPositionAu, Vector3D.Zero, Quaternion.Identity);
        _graph.SetExternalState(StarAnchorId, starState);
        int bodyCount = input.BodyPositionsAu?.Count ?? 0;
        for (int i = 0; i < _bodyCount && i < bodyCount; i++)
        {
            Vector3D position = input.BodyPositionsAu![i];
            _graph.SetExternalState(BodyAnchorId(i), new AnchorSystemState(position, Vector3D.Zero, Quaternion.Identity));
        }

        if (_hasStation && input.StationPresent)
        {
            _graph.SetExternalState(StationAnchorId, new AnchorSystemState(input.StationPositionAu, Vector3D.Zero, Quaternion.Identity));
        }

        // 2. Корабль: в доке — ребёнок станции (локальный трансформ из симуляции), иначе — свободный якорь в системе.
        var shipState = new AnchorSystemState(input.ShipPositionAu, input.ShipVelocityAuPerSec, input.ShipOrientation);
        if (input.Docked && _hasStation && input.StationPresent)
        {
            if (dockedBefore)
            {
                _graph.SetLocalTransform(ShipAnchorId, ComputeDockLocal(input));
            }
            else
            {
                _graph.SetExternalState(ShipAnchorId, shipState);
                _graph.DockShipPreservingPosition(ShipAnchorId, StationAnchorId, input.TimeSeconds);
                _graph.ClearExternalState(ShipAnchorId);
                _graph.SetLocalTransform(ShipAnchorId, ComputeDockLocal(input));
            }
        }
        else
        {
            if (dockedBefore)
            {
                _graph.UndockShipPreservingPosition(ShipAnchorId, input.TimeSeconds);
            }

            _graph.SetExternalState(ShipAnchorId, shipState);
        }

        // 3. Floating origin полосы: перебазирование в центр ячейки корабля без скачков.
        SeamlessScaleBand band = input.Band;
        SeamlessFloatingOrigin origin = _origins[(int)band];
        _rebasedThisFrame = origin.TryRebaseForCamera(input.ShipPositionAu, out OriginShift shift);
        _lastShift = shift;
        CurrentBand = band;
        CurrentCellSizeAu = origin.CellSizeAu;
        OriginAu = origin.OriginAu;
        UnitsPerAu = UnitsPerAuForBand(band);
        FocusRenderAu = origin.SystemToRender(input.ShipPositionAu);

        // 4. LOD: звезда, планеты, станция, корабль.
        double detailScale = _quality.LodDetailScale;
        _starLod = _lodPolicy.Evaluate(
            SeamlessLodClass.Star,
            (input.StarPositionAu - input.ShipPositionAu).Length,
            _starRadiusAu,
            detailScale);
        for (int i = 0; i < _bodyCount; i++)
        {
            Vector3D relative = (i < bodyCount ? input.BodyPositionsAu![i] : input.StarPositionAu) - input.ShipPositionAu;
            double distance = relative.Length;
            _bodyDistancesAu[i] = distance;
            SeamlessLodDecision decision = _lodPolicy.Evaluate(SeamlessLodClass.Planet, distance, _bodyRadiiAu[i], detailScale);
            _bodyLod[i] = decision;
            _bodyVisible[i] = decision.Visible && distance <= _objectCullDistanceAu;
        }

        if (_hasStation && input.StationPresent)
        {
            _stationLod = _lodPolicy.Evaluate(
                SeamlessLodClass.Station,
                (input.StationPositionAu - input.ShipPositionAu).Length,
                _stationRadiusAu,
                detailScale);
        }
        else
        {
            _stationLod = default;
        }

        _shipLod = _lodPolicy.Evaluate(SeamlessLodClass.Ship, 0.0, _shipRadiusAu, detailScale);

        // 5. Планировщик стриминга: раз в PlannerIntervalFrames кадров, при смене полосы или дока — сразу.
        bool dockedNow = IsDocked;
        bool planDue = _firstPlanPending
            || bandChanged
            || dockedNow != dockedBefore
            || dockedNow != _lastPlannedDocked
            || band != _lastPlannedBand
            || _framesSincePlan >= PlannerIntervalFrames;
        if (planDue)
        {
            LastPlan = _planner.PlanFrame(ShipAnchorId, input.TimeSeconds, _budget);
            _firstPlanPending = false;
            _framesSincePlan = 0;
            _lastPlannedBand = band;
            _lastPlannedDocked = dockedNow;
        }
        else
        {
            _framesSincePlan++;
        }

        HasState = true;
        return true;
    }

    /// <summary>Позиция в render-space текущего начала координат (<c>system − Origin</c>), а.е.</summary>
    /// <param name="systemPositionAu">Системная позиция, а.е.</param>
    public Vector3D AbsoluteRenderAu(Vector3D systemPositionAu) => _origins[(int)CurrentBand].SystemToRender(systemPositionAu);

    /// <summary>
    /// Позиция относительно фокуса-корабля (<c>system − focus</c>), а.е. — то, что использует
    /// камера-в-фокусе полёта; при перебазировании origin непрерывна (разности сохраняются в double).
    /// </summary>
    /// <param name="systemPositionAu">Системная позиция, а.е.</param>
    public Vector3D FocusRelativeAu(Vector3D systemPositionAu) => AbsoluteRenderAu(systemPositionAu) - FocusRenderAu;

    /// <summary>Единиц рендера на 1 а.е. для полосы масштаба (System → 1, Planetary/Local → км в а.е.).</summary>
    /// <param name="band">Полоса масштаба.</param>
    public static double UnitsPerAuForBand(SeamlessScaleBand band)
        => band == SeamlessScaleBand.System ? 1.0 : SeamlessUnits.AuKm;

    /// <summary>Размер ячейки floating origin для полосы масштаба, а.е.</summary>
    /// <param name="band">Полоса масштаба.</param>
    public static double CellSizeAuForBand(SeamlessScaleBand band) => band switch
    {
        SeamlessScaleBand.System => SeamlessFloatingOrigin.OrbitCellSizeAu,
        SeamlessScaleBand.Planetary => SeamlessFloatingOrigin.PlanetCellSizeAu,
        _ => SeamlessFloatingOrigin.LandingCellSizeAu,
    };

    private bool IsInputFinite(in SeamlessFlightFrameInput input)
    {
        if (!IsFinite(input.TimeSeconds)
            || !IsFinite(input.ShipPositionAu)
            || !IsFinite(input.ShipVelocityAuPerSec)
            || !IsFinite(input.StarPositionAu)
            || !IsFinite(input.StationPositionAu)
            || !IsFinite(input.ShipOrientation.W)
            || !IsFinite(input.ShipOrientation.X)
            || !IsFinite(input.ShipOrientation.Y)
            || !IsFinite(input.ShipOrientation.Z))
        {
            return false;
        }

        IReadOnlyList<Vector3D>? bodies = input.BodyPositionsAu;
        if (_bodyCount > 0 && (bodies is null || bodies.Count < _bodyCount))
        {
            return false;
        }

        if (bodies is null)
        {
            return true;
        }

        for (int i = 0; i < bodies.Count; i++)
        {
            if (!IsFinite(bodies[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsFinite(double value) => double.IsFinite(value);

    private static bool IsFinite(Vector3D value)
        => double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z);

    private static double SanitizeRadius(double radius)
        => double.IsFinite(radius) && radius > 0.0 ? radius : SeamlessUnits.MetersToAu(1.0);

    private static WorldTransform ComputeDockLocal(in SeamlessFlightFrameInput input)
    {
        var station = new WorldTransform(input.StationPositionAu, Quaternion.Identity);
        var ship = new WorldTransform(input.ShipPositionAu, input.ShipOrientation.Normalized());
        return (station.Inverse() * ship).Validated();
    }
}
