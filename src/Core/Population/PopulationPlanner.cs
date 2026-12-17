using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Population;

/// <summary>Политика LOD и бюджеты стриминга населения (по умолчанию и LowSpec).</summary>
public sealed class PopulationLodPolicy
{
    /// <summary>Дистанция активного NPC, метры.</summary>
    public float ActiveDistance { get; init; } = 8f;

    /// <summary>Дистанция видимого NPC, метры.</summary>
    public float VisibleDistance { get; init; } = 26f;

    /// <summary>Дистанция фонового NPC, метры.</summary>
    public float BackgroundDistance { get; init; } = 72f;

    /// <summary>Дистанция полного отсечения, метры.</summary>
    public float CullDistance { get; init; } = 110f;

    /// <summary>Максимум активных NPC за кадр.</summary>
    public int MaxActive { get; init; } = 8;

    /// <summary>Максимум видимых NPC за кадр.</summary>
    public int MaxVisible { get; init; } = 20;

    /// <summary>Максимум фоновых NPC за кадр.</summary>
    public int MaxBackground { get; init; } = 40;

    /// <summary>Максимум резидентных NPC в кэше.</summary>
    public int MaxCached { get; init; } = 96;

    /// <summary>Политика по умолчанию.</summary>
    public static PopulationLodPolicy Default { get; } = new();

    /// <summary>Пресет слабых устройств/LowSpec: меньше радиусы, лимиты и кэш.</summary>
    public static PopulationLodPolicy LowSpec { get; } = new()
    {
        ActiveDistance = 5f,
        VisibleDistance = 16f,
        BackgroundDistance = 44f,
        CullDistance = 70f,
        MaxActive = 4,
        MaxVisible = 10,
        MaxBackground = 18,
        MaxCached = 48,
    };

    /// <summary>Возвращает True, если политика задаёт положительные бюджеты.</summary>
    public bool IsValid => MaxActive > 0 && MaxVisible > 0 && MaxBackground >= 0
        && MaxCached > 0 && ActiveDistance >= 0f && VisibleDistance >= ActiveDistance
        && BackgroundDistance >= VisibleDistance && CullDistance >= BackgroundDistance;
}

/// <summary>Запрос камеры/игрока на построение кадра стриминга населения.</summary>
public sealed class PopulationViewRequest
{
    /// <summary>Камера/игрок: X в локальных координатах места, метры.</summary>
    public float CameraX { get; init; }

    /// <summary>Камера/игрок: Y (высота/этаж), метры.</summary>
    public float CameraY { get; init; }

    /// <summary>Камера/игрок: Z, метры.</summary>
    public float CameraZ { get; init; }

    /// <summary>Рыскание камеры, радианы.</summary>
    public float CameraYawRadians { get; init; }

    /// <summary>Поле зрения камеры, градусы (по умолчанию 70).</summary>
    public float FieldOfViewDegrees { get; init; } = 70f;

    /// <summary>Текущий квартал игрока (−1 — не задан).</summary>
    public int CurrentDistrictId { get; init; } = -1;

    /// <summary>Текущий этаж/палуба игрока (−1 — не задан).</summary>
    public int CurrentFloor { get; init; } = -1;

    /// <summary>Игровой час 0…23 (для расписания/смен).</summary>
    public int GameHour { get; init; } = 12;

    /// <summary>Использовать ли бюджет LowSpec.</summary>
    public bool LowSpec { get; init; }
}

/// <summary>Ячейка населения: квартал/этаж с центром, радиусом и якорями.</summary>
public sealed class PopulationCell
{
    internal PopulationCell(
        int index,
        string key,
        PopulationPlan plan,
        PopulationDistrict district,
        int floor,
        float centerX,
        float centerY,
        float centerZ,
        float radiusMeters,
        IReadOnlyList<string> anchorKeys)
    {
        Index = index;
        Key = key;
        SiteKey = plan.SiteKey;
        SiteSeed = plan.Seed;
        DistrictId = district.Id;
        DistrictKey = district.Key;
        DistrictName = district.Name;
        DistrictKind = district.Kind;
        Floor = floor;
        SlotStart = district.SlotStart;
        SlotCount = district.SlotCount;
        CenterX = centerX;
        CenterY = centerY;
        CenterZ = centerZ;
        RadiusMeters = radiusMeters;
        AnchorKeys = anchorKeys;
    }

    /// <summary>Индекс ячейки в плане.</summary>
    public int Index { get; }

    /// <summary>Стабильный ключ ячейки.</summary>
    public string Key { get; }

    /// <summary>Ключ населённого места.</summary>
    public string SiteKey { get; }

    /// <summary>Сид населённого места.</summary>
    public ulong SiteSeed { get; }

    /// <summary>Идентификатор квартала.</summary>
    public int DistrictId { get; }

    /// <summary>Ключ квартала.</summary>
    public string DistrictKey { get; }

    /// <summary>Название квартала.</summary>
    public string DistrictName { get; }

    /// <summary>Тип квартала.</summary>
    public PopulationDistrictKind DistrictKind { get; }

    /// <summary>Этаж/палуба.</summary>
    public int Floor { get; }

    /// <summary>Индекс первого слота ячейки.</summary>
    public int SlotStart { get; }

    /// <summary>Число слотов ячейки.</summary>
    public int SlotCount { get; }

    /// <summary>Центр ячейки X, метры.</summary>
    public float CenterX { get; }

    /// <summary>Центр ячейки Y, метры.</summary>
    public float CenterY { get; }

    /// <summary>Центр ячейки Z, метры.</summary>
    public float CenterZ { get; }

    /// <summary>Радиус ячейки, метры.</summary>
    public float RadiusMeters { get; }

    /// <summary>Ключи якорей квартала/этажа.</summary>
    public IReadOnlyList<string> AnchorKeys { get; }
}

/// <summary>Размещённый участник в кадре стриминга: NPC, ячейка, позиция, LOD и якорь.</summary>
public sealed class PopulationPlacedMember
{
    internal PopulationPlacedMember(
        NpcPopulationMember member,
        PopulationCell cell,
        float x,
        float y,
        float z,
        float yawRadians,
        float distanceMeters,
        PopulationLod lod,
        bool inView,
        string anchorKey,
        WorldAnchorId worldAnchor)
    {
        Member = member;
        Cell = cell;
        Slot = member.Slot;
        X = x;
        Y = y;
        Z = z;
        YawRadians = yawRadians;
        DistanceMeters = distanceMeters;
        Lod = lod;
        InView = inView;
        AnchorKey = anchorKey;
        WorldAnchor = worldAnchor;
    }

    /// <summary>Сгенерированный/кэшированный участник.</summary>
    public NpcPopulationMember Member { get; }

    /// <summary>Ячейка/квартал размещения.</summary>
    public PopulationCell Cell { get; }

    /// <summary>Номер слота.</summary>
    public int Slot { get; }

    /// <summary>Локальная координата X, метры.</summary>
    public float X { get; }

    /// <summary>Локальная координата Y, метры.</summary>
    public float Y { get; }

    /// <summary>Локальная координата Z, метры.</summary>
    public float Z { get; }

    /// <summary>Поворот модели, радианы.</summary>
    public float YawRadians { get; }

    /// <summary>Дистанция до камеры, метры.</summary>
    public float DistanceMeters { get; }

    /// <summary>Уровень детализации.</summary>
    public PopulationLod Lod { get; }

    /// <summary>Попадает ли ячейка в поле зрения камеры.</summary>
    public bool InView { get; }

    /// <summary>Стабильный ключ якоря участника.</summary>
    public string AnchorKey { get; }

    /// <summary>Якорь в иерархии бесшовного мира.</summary>
    public WorldAnchorId WorldAnchor { get; }
}

/// <summary>Кадр стриминга населения: резидентные NPC по LOD, счётчики и кэш.</summary>
public sealed class PopulationFrame
{
    internal PopulationFrame(
        int frameIndex,
        IReadOnlyList<PopulationPlacedMember> active,
        IReadOnlyList<PopulationPlacedMember> visible,
        IReadOnlyList<PopulationPlacedMember> background,
        int culledSlots,
        int generatedCount,
        int cacheHits,
        int cacheMisses,
        int evictedCount,
        int cachedCount,
        int totalSlots,
        bool lowSpec)
    {
        FrameIndex = frameIndex;
        Active = active;
        Visible = visible;
        Background = background;
        CulledSlots = culledSlots;
        GeneratedCount = generatedCount;
        CacheHits = cacheHits;
        CacheMisses = cacheMisses;
        EvictedCount = evictedCount;
        CachedCount = cachedCount;
        TotalSlots = totalSlots;
        LowSpec = lowSpec;
    }

    /// <summary>Номер кадра планировщика (с 1).</summary>
    public int FrameIndex { get; }

    /// <summary>Активные NPC (полное взаимодействие).</summary>
    public IReadOnlyList<PopulationPlacedMember> Active { get; }

    /// <summary>Видимые NPC (полная внешность, без активных взаимодействий).</summary>
    public IReadOnlyList<PopulationPlacedMember> Visible { get; }

    /// <summary>Фоновые NPC (краткая массовка, не кэшируются).</summary>
    public IReadOnlyList<PopulationPlacedMember> Background { get; }

    /// <summary>Число отсечённых (нерезидентных) слотов.</summary>
    public int CulledSlots { get; }

    /// <summary>Сколько участников сгенерировано в этом кадре.</summary>
    public int GeneratedCount { get; }

    /// <summary>Сколько обращений попало в кэш.</summary>
    public int CacheHits { get; }

    /// <summary>Сколько обращений не нашло участника в кэше.</summary>
    public int CacheMisses { get; }

    /// <summary>Сколько участников вытеснено из кэша в этом кадре.</summary>
    public int EvictedCount { get; }

    /// <summary>Текущее число участников в кэше.</summary>
    public int CachedCount { get; }

    /// <summary>Всего слотов в месте.</summary>
    public int TotalSlots { get; }

    /// <summary>Применён ли LowSpec-бюджет.</summary>
    public bool LowSpec { get; }

    /// <summary>Суммарное число резидентных NPC в кадре.</summary>
    public int ResidentCount => Active.Count + Visible.Count + Background.Count;
}

/// <summary>
/// Планировщик стриминга населения: детерминированные ячейки/якоря, LOD по камере и бюджеты,
/// ограниченный кэш и воспроизведение участника по <c>(siteSeed, slot)</c> без хранения всех NPC.
/// </summary>
/// <remarks>
/// <para>
/// Не влияет на <c>WorldSimulation</c>, снимок мира и golden-тесты. Может использоваться как
/// поставщик данных для 3D-хаба, городов/поселений и бесшовного мира: <see cref="PopulationCell"/>
/// даёт якоря и координаты, а <see cref="PopulationPlacedMember.WorldAnchor"/> связан с
/// <see cref="WorldAnchorId"/>.
/// </para>
/// <para>
/// Кэшируются только активные и видимые NPC (не больше <see cref="PopulationLodPolicy.MaxCached"/>);
/// фоновые генерируются на кадр без сохранения. Один и тот же запрос на новом планировщике даёт
/// идентичный кадр; счётчики кэша зависят от последовательности вызовов.
/// </para>
/// </remarks>
public sealed class PopulationPlanner
{
    private readonly Dictionary<int, NpcPopulationMember> _cache = new();
    private readonly List<int> _cacheOrder = new();
    private int _frameIndex;
    private int _lastEvicted;

    /// <summary>Создаёт планировщик для плана населения.</summary>
    /// <param name="plan">План населения.</param>
    /// <param name="policy">Политика LOD/бюджетов; по умолчанию <see cref="PopulationLodPolicy.Default"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public PopulationPlanner(PopulationPlan plan, PopulationLodPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Plan = plan;
        Policy = policy ?? PopulationLodPolicy.Default;
        Cells = BuildCells(plan);
    }

    /// <summary>План населения.</summary>
    public PopulationPlan Plan { get; }

    /// <summary>Политика LOD/бюджетов.</summary>
    public PopulationLodPolicy Policy { get; }

    /// <summary>Ячейки (кварталы/этажи) места.</summary>
    public IReadOnlyList<PopulationCell> Cells { get; }

    /// <summary>Текущее число участников в кэше.</summary>
    public int CachedCount => _cache.Count;

    /// <summary>Сколько участников вытеснено из кэша за последний кадр.</summary>
    public int LastEvictedCount => _lastEvicted;

    /// <summary>Номер последнего кадра (0 — ещё не планировали).</summary>
    public int FrameIndex => _frameIndex;

    /// <summary>Очищает кэш и сбрасывает счётчик кадров.</summary>
    public void ClearCache()
    {
        _cache.Clear();
        _cacheOrder.Clear();
        _frameIndex = 0;
        _lastEvicted = 0;
    }

    /// <summary>Пытается получить участника из кэша без генерации.</summary>
    /// <param name="slot">Номер слота.</param>
    /// <param name="member">Найденный участник или <see langword="null"/>.</param>
    public bool TryGetCachedMember(int slot, out NpcPopulationMember? member)
        => _cache.TryGetValue(slot, out member);

    /// <summary>Находит ячейку по стабильному ключу.</summary>
    /// <param name="key">Ключ ячейки.</param>
    public PopulationCell? FindCell(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        for (int i = 0; i < Cells.Count; i++)
        {
            if (string.Equals(Cells[i].Key, key, StringComparison.Ordinal))
            {
                return Cells[i];
            }
        }

        return null;
    }

    /// <summary>Строит кадр стриминга населения для камеры/игрока.</summary>
    /// <param name="request">Параметры камеры, зоны, этажа и бюджета.</param>
    /// <returns>Кадр с активными, видимыми и фоновыми NPC и статистикой кэша.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public PopulationFrame EvaluateFrame(PopulationViewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _frameIndex++;
        PopulationLodPolicy effective = EffectivePolicy(Policy, request.LowSpec);
        var candidates = new List<Candidate>();
        int culledSlots = 0;
        float fovRadians = Math.Clamp(request.FieldOfViewDegrees, 20f, 160f) * (MathF.PI / 180f);
        float halfFovCos = MathF.Cos(fovRadians * 0.5f);
        float yaw = request.CameraYawRadians;

        for (int c = 0; c < Cells.Count; c++)
        {
            PopulationCell cell = Cells[c];
            float dx = cell.CenterX - request.CameraX;
            float dy = cell.CenterY - request.CameraY;
            float dz = cell.CenterZ - request.CameraZ;
            float distance = MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            float horizontal = MathF.Sqrt((dx * dx) + (dz * dz));
            bool inView = horizontal <= 0.001f
                || (((MathF.Sin(yaw) * dx) + (MathF.Cos(yaw) * dz)) / horizontal) >= halfFovCos;
            bool current = request.CurrentDistrictId == cell.DistrictId
                && (request.CurrentFloor < 0 || request.CurrentFloor == cell.Floor);

            PopulationLod cellLod;
            if (current)
            {
                cellLod = PopulationLod.Active;
            }
            else if (distance <= effective.ActiveDistance && inView)
            {
                cellLod = PopulationLod.Active;
            }
            else if (distance <= effective.VisibleDistance && (inView || distance <= effective.VisibleDistance * 0.45f))
            {
                cellLod = PopulationLod.Visible;
            }
            else if (distance <= effective.BackgroundDistance)
            {
                cellLod = PopulationLod.Background;
            }
            else
            {
                cellLod = PopulationLod.Culled;
            }

            for (int i = 0; i < cell.SlotCount; i++)
            {
                int slot = cell.SlotStart + i;
                if (slot < 0 || slot >= Plan.SlotCount)
                {
                    continue;
                }

                if (cellLod == PopulationLod.Culled)
                {
                    culledSlots++;
                    continue;
                }

                bool slotActive = cellLod == PopulationLod.Active;
                if (request.CurrentDistrictId == cell.DistrictId && cellLod == PopulationLod.Visible)
                {
                    slotActive = false;
                }

                PopulationLod desired = slotActive ? PopulationLod.Active : cellLod;
                double score = LodScore(desired, distance, inView, current, slot);
                candidates.Add(new Candidate(slot, cell, desired, distance, inView, score));
            }
        }

        candidates.Sort(CompareCandidates);
        int activeLimit = Math.Max(0, effective.MaxActive);
        int visibleLimit = Math.Max(0, effective.MaxVisible);
        int backgroundLimit = Math.Max(0, effective.MaxBackground);
        int cachedLimit = Math.Max(1, effective.MaxCached);

        var active = new List<PopulationPlacedMember>();
        var visible = new List<PopulationPlacedMember>();
        var background = new List<PopulationPlacedMember>();
        var residentCacheSlots = new HashSet<int>();
        var activeCandidates = new List<Candidate>();
        var visibleCandidates = new List<Candidate>();
        var backgroundCandidates = new List<Candidate>();
        for (int i = 0; i < candidates.Count; i++)
        {
            Candidate candidate = candidates[i];
            if (candidate.DesiredLod == PopulationLod.Active)
            {
                activeCandidates.Add(candidate);
            }
            else if (candidate.DesiredLod == PopulationLod.Visible)
            {
                visibleCandidates.Add(candidate);
            }
            else
            {
                backgroundCandidates.Add(candidate);
            }
        }

        // Активные: бюджет; если активных больше лимита, остальные понижаются до видимых в пределах бюджета.
        for (int i = 0; i < activeCandidates.Count; i++)
        {
            Candidate candidate = activeCandidates[i];
            if (active.Count < activeLimit)
            {
                NpcPopulationMember member = ResolveMember(candidate.Slot, cache: true, residentCacheSlots, cachedLimit, out bool hit);
                active.Add(Place(member, candidate, PopulationLod.Active, request, out _));
                _ = hit;
            }
            else if (visible.Count < visibleLimit)
            {
                visibleCandidates.Add(candidate);
            }
            else
            {
                backgroundCandidates.Add(candidate);
            }
        }

        visibleCandidates.Sort(CompareCandidates);
        int visibleTaken = 0;
        for (int i = 0; i < visibleCandidates.Count; i++)
        {
            if (visibleTaken >= visibleLimit)
            {
                break;
            }

            Candidate candidate = visibleCandidates[i];
            if (activeExists(active, candidate.Slot) || visibleExists(visible, candidate.Slot))
            {
                continue;
            }

            if (residentCacheSlots.Count >= cachedLimit)
            {
                break;
            }

            NpcPopulationMember member = ResolveMember(candidate.Slot, cache: true, residentCacheSlots, cachedLimit, out _);
            visible.Add(Place(member, candidate, PopulationLod.Visible, request, out _));
            visibleTaken++;
        }

        backgroundCandidates.Sort(CompareCandidates);
        int backgroundTaken = 0;
        for (int i = 0; i < backgroundCandidates.Count && backgroundTaken < backgroundLimit; i++)
        {
            Candidate candidate = backgroundCandidates[i];
            if (activeExists(active, candidate.Slot) || visibleExists(visible, candidate.Slot))
            {
                continue;
            }

            NpcPopulationMember member = ResolveMember(candidate.Slot, cache: false, residentCacheSlots, cachedLimit, out _);
            background.Add(Place(member, candidate, PopulationLod.Background, request, out _));
            backgroundTaken++;
        }

        // Вытесняем из кэша всё, что больше не активно/не видимо.
        int evicted = 0;
        for (int i = _cacheOrder.Count - 1; i >= 0; i--)
        {
            int slot = _cacheOrder[i];
            if (!residentCacheSlots.Contains(slot) || _cache.Count > cachedLimit)
            {
                _cache.Remove(slot);
                _cacheOrder.RemoveAt(i);
                evicted++;
            }
        }

        if (evicted > 0)
        {
            _cacheOrder.Sort();
        }

        _lastEvicted = evicted;
        int hits = _lastHits;
        int misses = _lastMisses;
        int generated = _lastGenerated;
        _lastHits = 0;
        _lastMisses = 0;
        _lastGenerated = 0;

        return new PopulationFrame(
            _frameIndex,
            active.AsReadOnly(),
            visible.AsReadOnly(),
            background.AsReadOnly(),
            culledSlots,
            generated,
            hits,
            misses,
            evicted,
            _cache.Count,
            Plan.SlotCount,
            request.LowSpec);
    }

    private int _lastHits;
    private int _lastMisses;
    private int _lastGenerated;

    private NpcPopulationMember ResolveMember(
        int slot,
        bool cache,
        HashSet<int> residentCacheSlots,
        int cachedLimit,
        out bool cacheHit)
    {
        cacheHit = false;
        if (cache && residentCacheSlots.Contains(slot) && _cache.TryGetValue(slot, out NpcPopulationMember? existing))
        {
            cacheHit = true;
            _lastHits++;
            return existing;
        }

        if (cache && _cache.TryGetValue(slot, out NpcPopulationMember? cached))
        {
            cacheHit = true;
            _lastHits++;
            residentCacheSlots.Add(slot);
            return cached;
        }

        if (cache)
        {
            _lastMisses++;
        }

        NpcPopulationMember member = PopulationMemberGenerator.Generate(Plan, slot);
        _lastGenerated++;
        if (cache && residentCacheSlots.Count < cachedLimit)
        {
            _cache[slot] = member;
            _cacheOrder.Add(slot);
            residentCacheSlots.Add(slot);
        }

        return member;
    }

    private PopulationPlacedMember Place(
        NpcPopulationMember member,
        Candidate candidate,
        PopulationLod lod,
        PopulationViewRequest request,
        out bool inView)
    {
        PopulationCell cell = candidate.Cell;
        ulong hash = PopulationSeeds.For(
            Plan.RootSeed,
            PopulationSeedPurpose.AnchorPlacement,
            Plan.Seed,
            member.Slot,
            cell.DistrictId);
        float angle = PopulationSeeds.Range(hash, 0f, MathF.PI * 2f);
        float radius = cell.RadiusMeters * (0.2f + (0.75f * PopulationSeeds.Unit(PopulationSeeds.Mix(hash))));
        float x = cell.CenterX + (MathF.Cos(angle) * radius);
        float z = cell.CenterZ + (MathF.Sin(angle) * radius);
        float y = cell.CenterY;
        float yaw = PopulationSeeds.Range(PopulationSeeds.Mix(hash), 0f, MathF.PI * 2f) - MathF.PI;
        float dx = x - request.CameraX;
        float dy = y - request.CameraY;
        float dz = z - request.CameraZ;
        float distance = MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        inView = candidate.InView;
        string anchorKey = member.AnchorKey;
        return new PopulationPlacedMember(
            member,
            cell,
            x,
            y,
            z,
            yaw,
            distance,
            lod,
            candidate.InView,
            anchorKey,
            WorldAnchorId.FromStableKey(anchorKey));
    }

    private static bool activeExists(List<PopulationPlacedMember> list, int slot)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Slot == slot)
            {
                return true;
            }
        }

        return false;
    }

    private static bool visibleExists(List<PopulationPlacedMember> list, int slot)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Slot == slot)
            {
                return true;
            }
        }

        return false;
    }

    private static double LodScore(PopulationLod lod, float distance, bool inView, bool current, int slot)
    {
        double baseScore = lod switch
        {
            PopulationLod.Active => 2_000_000d,
            PopulationLod.Visible => 1_000_000d,
            _ => 500_000d,
        };
        return baseScore
            + (current ? 300_000d : 0d)
            + (inView ? 80_000d : 0d)
            - (distance * 1000d)
            - (slot * 0.001d);
    }

    private static int CompareCandidates(Candidate a, Candidate b)
    {
        int score = b.Score.CompareTo(a.Score);
        return score != 0 ? score : a.Slot.CompareTo(b.Slot);
    }

    private static PopulationLodPolicy EffectivePolicy(PopulationLodPolicy policy, bool lowSpec)
    {
        if (!lowSpec)
        {
            return policy;
        }

        PopulationLodPolicy low = PopulationLodPolicy.LowSpec;
        return new PopulationLodPolicy
        {
            ActiveDistance = MathF.Min(policy.ActiveDistance, low.ActiveDistance),
            VisibleDistance = MathF.Min(policy.VisibleDistance, low.VisibleDistance),
            BackgroundDistance = MathF.Min(policy.BackgroundDistance, low.BackgroundDistance),
            CullDistance = MathF.Min(policy.CullDistance, low.CullDistance),
            MaxActive = Math.Min(policy.MaxActive, low.MaxActive),
            MaxVisible = Math.Min(policy.MaxVisible, low.MaxVisible),
            MaxBackground = Math.Min(policy.MaxBackground, low.MaxBackground),
            MaxCached = Math.Min(policy.MaxCached, low.MaxCached),
        };
    }

    private static IReadOnlyList<PopulationCell> BuildCells(PopulationPlan plan)
    {
        var cells = new List<PopulationCell>(plan.Districts.Count);
        for (int i = 0; i < plan.Districts.Count; i++)
        {
            PopulationDistrict district = plan.Districts[i];
            ulong hash = PopulationSeeds.For(
                plan.RootSeed,
                PopulationSeedPurpose.CellLayout,
                plan.Seed,
                district.Id,
                district.Floor);
            float centerX = PopulationSeeds.Range(PopulationSeeds.Mix(hash), -14f, 14f);
            float centerY = district.Floor * 3.2f;
            float centerZ = PopulationSeeds.Range(PopulationSeeds.For(plan.RootSeed, PopulationSeedPurpose.CellLayout, plan.Seed, district.Id, district.Floor + 1), -9f, 13f);
            float radius = 4.5f + (PopulationSeeds.Unit(PopulationSeeds.Mix(hash)) * 4.5f);
            string key = string.Create(
                CultureInfo.InvariantCulture,
                $"{district.Key}:f{district.Floor}");
            var anchors = new List<string>(3);
            PopulationAnchorKind primary = AnchorForKind(district.Kind);
            anchors.Add(PopulationMemberGenerator.AnchorKey(plan.SiteKey, district.Id, primary, 0));
            anchors.Add(PopulationMemberGenerator.AnchorKey(plan.SiteKey, district.Id, PopulationAnchorKind.Bench, 1));
            anchors.Add(PopulationMemberGenerator.AnchorKey(plan.SiteKey, district.Id, PopulationAnchorKind.Corridor, 2));
            cells.Add(new PopulationCell(
                i,
                key,
                plan,
                district,
                district.Floor,
                centerX,
                centerY,
                centerZ,
                radius,
                anchors.AsReadOnly()));
        }

        return cells.AsReadOnly();
    }

    private static PopulationAnchorKind AnchorForKind(PopulationDistrictKind kind) => kind switch
    {
        PopulationDistrictKind.Temple => PopulationAnchorKind.Shrine,
        PopulationDistrictKind.Market => PopulationAnchorKind.Stall,
        PopulationDistrictKind.Docking => PopulationAnchorKind.Dockside,
        PopulationDistrictKind.Industrial => PopulationAnchorKind.Workstation,
        PopulationDistrictKind.Residential => PopulationAnchorKind.Quarters,
        PopulationDistrictKind.TradeQuarter => PopulationAnchorKind.Counter,
        PopulationDistrictKind.Embassy => PopulationAnchorKind.Gate,
        PopulationDistrictKind.HarborQuarters => PopulationAnchorKind.Street,
        _ => PopulationAnchorKind.Gate,
    };

    private readonly struct Candidate
    {
        public Candidate(int slot, PopulationCell cell, PopulationLod desiredLod, float distance, bool inView, double score)
        {
            Slot = slot;
            Cell = cell;
            DesiredLod = desiredLod;
            Distance = distance;
            InView = inView;
            Score = score;
        }

        public int Slot { get; }

        public PopulationCell Cell { get; }

        public PopulationLod DesiredLod { get; }

        public float Distance { get; }

        public bool InView { get; }

        public double Score { get; }
    }
}
