using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Npc.Sleep;

/// <summary>Запись NPC в системе сна/пробуждения (сериализуемая в JSON schema 1).</summary>
public sealed class NpcSleepRecord
{
    /// <summary>Максимальная длина идентификатора NPC.</summary>
    public const int MaxIdLength = 64;

    /// <summary>Максимальная длина отображаемого имени.</summary>
    public const int MaxDisplayNameLength = 48;

    /// <summary>Максимальная длина последней реплики.</summary>
    public const int MaxLineLength = 240;

    /// <summary>Стабильный идентификатор NPC.</summary>
    public string NpcId { get; set; } = string.Empty;

    /// <summary>Отображаемое имя.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Роль в расписании сна.</summary>
    public SleepRole Role { get; set; } = SleepRole.Worker;

    /// <summary>Текущее/обычное место сна.</summary>
    public SleepLocationKind Location { get; set; } = SleepLocationKind.Quarters;

    /// <summary>Слот/номер койки/индекс в сцене (входит в сиды).</summary>
    public long Slot { get; set; }

    /// <summary>Текущее состояние.</summary>
    public NpcSleepStateKind State { get; set; } = NpcSleepStateKind.Awake;

    /// <summary>Энергия 0…1 (1 — бодр, 0 — вымотан).</summary>
    public float Energy01 { get; set; } = 0.75f;

    /// <summary>Недовольство 0…1 (после пробуждения медленно спадает).</summary>
    public float Grumpiness01 { get; set; }

    /// <summary>Игровая секунда начала текущего сна.</summary>
    public long SleepStartedAt { get; set; }

    /// <summary>Игровая секунда планового естественного пробуждения.</summary>
    public long PlannedWakeAt { get; set; }

    /// <summary>Последняя обработанная игровая секунда.</summary>
    public long LastUpdatedSecond { get; set; }

    /// <summary>Секунда последнего пробуждения (-1 — не будили).</summary>
    public long LastWokenAt { get; set; } = -1;

    /// <summary>Секунда окончания фазы «просыпается/разбужен» (для представления).</summary>
    public long WokenUntilSecond { get; set; }

    /// <summary>Секунда окончания кулдауна пробуждения.</summary>
    public long CooldownUntilSecond { get; set; }

    /// <summary>Секунда перехода из «возвращается ко сну» в сон.</summary>
    public long ReturningUntilSecond { get; set; }

    /// <summary>Секунда последней попытки пробуждения (-1 — не было).</summary>
    public long LastWakeSecond { get; set; } = -1;

    /// <summary>Всего успешных пробуждений (для достижений/статистики).</summary>
    public int WakeCount { get; set; }

    /// <summary>Пробуждений за текущие игровые сутки.</summary>
    public int WakesToday { get; set; }

    /// <summary>Номер суток, к которым относится <see cref="WakesToday"/>.</summary>
    public long WakeDayIndex { get; set; }

    /// <summary>Сколько раз NPC отказался просыпаться.</summary>
    public int RefusalCount { get; set; }

    /// <summary>Последний способ пробуждения.</summary>
    public WakeMethod LastMethod { get; set; } = WakeMethod.Interactive;

    /// <summary>Последняя реплика NPC.</summary>
    public string LastLine { get; set; } = string.Empty;

    /// <summary>Спит ли NPC прямо сейчас.</summary>
    public bool IsAsleep => State is NpcSleepStateKind.Sleeping or NpcSleepStateKind.ReturningToSleep;

    /// <summary>Полоса недовольства по текущему значению.</summary>
    public GrumpinessBand Band => NpcSleepSchedule.BandFor(Grumpiness01);

    /// <summary>Нормализует поля: клампы, конечные числа, enum-ы и строки.</summary>
    public void Normalize()
    {
        NpcId = TrimText(NpcId, MaxIdLength);
        DisplayName = TrimText(DisplayName, MaxDisplayNameLength);
        Role = NpcSleepSchedule.NormalizeRole(Role);
        Location = NpcSleepSchedule.NormalizeLocation(Location);
        Slot = ClampTimestamp(Slot);
        State = Enum.IsDefined(State) ? State : NpcSleepStateKind.Awake;
        Energy01 = Clamp01(Energy01);
        Grumpiness01 = Clamp01(Grumpiness01);
        SleepStartedAt = ClampTimestamp(SleepStartedAt);
        PlannedWakeAt = ClampTimestamp(PlannedWakeAt);
        LastUpdatedSecond = ClampTimestamp(LastUpdatedSecond);
        LastWokenAt = ClampOptionalSecond(LastWokenAt);
        WokenUntilSecond = ClampTimestamp(WokenUntilSecond);
        CooldownUntilSecond = ClampTimestamp(CooldownUntilSecond);
        ReturningUntilSecond = ClampTimestamp(ReturningUntilSecond);
        LastWakeSecond = ClampOptionalSecond(LastWakeSecond);
        WakeCount = Math.Clamp(WakeCount, 0, 1_000_000);
        WakesToday = Math.Clamp(WakesToday, 0, 1_000_000);
        WakeDayIndex = ClampTimestamp(WakeDayIndex);
        RefusalCount = Math.Clamp(RefusalCount, 0, 1_000_000);
        LastMethod = Enum.IsDefined(LastMethod) ? LastMethod : WakeMethod.Interactive;
        LastLine = TrimText(LastLine, MaxLineLength);
    }

    /// <summary>Создаёт нормализованную глубокую копию записи.</summary>
    public NpcSleepRecord Clone()
    {
        var copy = new NpcSleepRecord
        {
            NpcId = NpcId,
            DisplayName = DisplayName,
            Role = Role,
            Location = Location,
            Slot = Slot,
            State = State,
            Energy01 = Energy01,
            Grumpiness01 = Grumpiness01,
            SleepStartedAt = SleepStartedAt,
            PlannedWakeAt = PlannedWakeAt,
            LastUpdatedSecond = LastUpdatedSecond,
            LastWokenAt = LastWokenAt,
            WokenUntilSecond = WokenUntilSecond,
            CooldownUntilSecond = CooldownUntilSecond,
            ReturningUntilSecond = ReturningUntilSecond,
            LastWakeSecond = LastWakeSecond,
            WakeCount = WakeCount,
            WakesToday = WakesToday,
            WakeDayIndex = WakeDayIndex,
            RefusalCount = RefusalCount,
            LastMethod = LastMethod,
            LastLine = LastLine,
        };
        copy.Normalize();
        return copy;
    }

    internal static float Clamp01(float value) => float.IsFinite(value) ? Math.Clamp(value, 0.0f, 1.0f) : 0.0f;

    internal static long ClampTimestamp(long value) => Math.Clamp(value, -1_000_000_000_000L, 1_000_000_000_000L);

    internal static long ClampOptionalSecond(long value)
    {
        if (value < 0)
        {
            return -1;
        }

        return ClampTimestamp(value);
    }

    internal static string TrimText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}

/// <summary>Параметры регистрации NPC в симуляции сна.</summary>
public sealed class NpcSleepRegistration
{
    /// <summary>Идентификатор NPC.</summary>
    public string NpcId { get; init; } = string.Empty;

    /// <summary>Отображаемое имя.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Роль.</summary>
    public SleepRole Role { get; init; } = SleepRole.Worker;

    /// <summary>Место сна (по умолчанию — из профиля роли).</summary>
    public SleepLocationKind? Location { get; init; }

    /// <summary>Слот/номер койки (по умолчанию — порядковый номер регистрации).</summary>
    public long? Slot { get; init; }

    /// <summary>Начальная энергия 0…1 (по умолчанию 0.75).</summary>
    public float? InitialEnergy01 { get; init; }
}

/// <summary>
/// Детерминированная симуляция сна/усталости и пробуждений для набора NPC одной станции/города.
/// </summary>
/// <remarks>
/// <para>
/// Время передаётся только через <see cref="AdvanceTo"/> и <c>GameSecond</c> запросов; системные
/// часы не используются. Все броски выводятся из <c>(worldSeed, placeSeed, npcId, slot, gameSecond)</c>.
/// </para>
/// <para>
/// Состояния: <see cref="NpcSleepStateKind.Awake"/> → <see cref="NpcSleepStateKind.Sleeping"/>
/// по окну роли/усталости → <see cref="NpcSleepStateKind.Waking"/> → <see cref="NpcSleepStateKind.Woken"/>
/// или <see cref="NpcSleepStateKind.Grumpy"/> → <see cref="NpcSleepStateKind.Awake"/>; после просьбы
/// «дать поспать» — <see cref="NpcSleepStateKind.ReturningToSleep"/> → снова сон.
/// </para>
/// </remarks>
public sealed class NpcSleepSimulation
{
    /// <summary>Длительность фазы «просыпается», секунды.</summary>
    public const int WakingSeconds = 3;

    /// <summary>Сколько секунд NPC остаётся в состоянии Woken после фазы Waking, секунды.</summary>
    public const int WokenLingerSeconds = 20;

    /// <summary>Задержка перехода «возвращается ко сну» → сон, секунды.</summary>
    public const int ReturningDelaySeconds = 8;

    /// <summary>Минимальное время бодрствования после пробуждения, прежде чем расписание снова уложит спать, секунды.</summary>
    public const int AwakeGraceSeconds = 120;

    /// <summary>Скорость спада недовольства в час (0…1).</summary>
    public const float GrumpinessDecayPerHour = 0.22f;

    /// <summary>Максимум записей в одной симуляции.</summary>
    public const int MaxRecords = 256;

    private readonly List<NpcSleepRecord> _records = new();
    private readonly Dictionary<string, NpcSleepRecord> _byId = new(StringComparer.Ordinal);

    /// <summary>Создаёт симуляцию для станции/города.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="placeSeed">Сид станции/города.</param>
    /// <param name="placeName">Название места (для дневника/СМИ).</param>
    /// <param name="startGameSecond">Стартовая игровая секунда.</param>
    public NpcSleepSimulation(ulong worldSeed, ulong placeSeed, string? placeName = null, long startGameSecond = 0)
    {
        WorldSeed = worldSeed;
        Root = SleepSeeds.Root(worldSeed);
        PlaceSeed = placeSeed;
        PlaceName = NpcSleepRecord.TrimText(placeName, 64);
        GameSecond = NpcSleepRecord.ClampTimestamp(startGameSecond);
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Корневой сид модуля сна.</summary>
    public ulong Root { get; }

    /// <summary>Сид станции/города.</summary>
    public ulong PlaceSeed { get; }

    /// <summary>Название станции/города (может быть пустым).</summary>
    public string PlaceName { get; }

    /// <summary>Текущая игровая секунда.</summary>
    public long GameSecond { get; private set; }

    /// <summary>Записи NPC в порядке регистрации.</summary>
    public IReadOnlyList<NpcSleepRecord> Records => _records;

    /// <summary>Количество зарегистрированных NPC.</summary>
    public int Count => _records.Count;

    /// <summary>Регистрирует NPC; при повторном id возвращает существующую запись.</summary>
    /// <param name="registration">Параметры регистрации.</param>
    /// <returns>Запись NPC (нормализованная).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="registration"/> равен <see langword="null"/>.</exception>
    public NpcSleepRecord Register(NpcSleepRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        string id = NpcSleepRecord.TrimText(registration.NpcId, NpcSleepRecord.MaxIdLength);
        if (id.Length == 0)
        {
            throw new ArgumentException("Идентификатор NPC не может быть пустым.", nameof(registration));
        }

        if (_byId.TryGetValue(id, out NpcSleepRecord? existing))
        {
            return existing;
        }

        if (_records.Count >= MaxRecords)
        {
            throw new InvalidOperationException($"Достигнут лимит записей сна NPC ({MaxRecords}).");
        }

        SleepRole role = NpcSleepSchedule.NormalizeRole(registration.Role);
        SleepRoleProfile profile = NpcSleepSchedule.ProfileFor(role);
        var record = new NpcSleepRecord
        {
            NpcId = id,
            DisplayName = string.IsNullOrWhiteSpace(registration.DisplayName) ? id : NpcSleepRecord.TrimText(registration.DisplayName, NpcSleepRecord.MaxDisplayNameLength),
            Role = role,
            Location = NpcSleepSchedule.NormalizeLocation(registration.Location ?? profile.DefaultLocation),
            Slot = registration.Slot ?? _records.Count,
            State = NpcSleepStateKind.Awake,
            Energy01 = NpcSleepRecord.Clamp01(registration.InitialEnergy01 ?? 0.75f),
            LastUpdatedSecond = GameSecond,
            LastWokenAt = -1,
            LastWakeSecond = -1,
            WakeDayIndex = NpcSleepSchedule.DayIndex(GameSecond),
        };
        record.Normalize();
        _records.Add(record);
        _byId.Add(id, record);
        return record;
    }

    /// <summary>Удобная регистрация NPC по строковому id.</summary>
    /// <param name="npcId">Идентификатор.</param>
    /// <param name="displayName">Имя.</param>
    /// <param name="role">Роль.</param>
    /// <param name="slot">Слот (необязательно).</param>
    /// <param name="energy01">Начальная энергия (необязательно).</param>
    /// <param name="location">Место сна (необязательно).</param>
    public NpcSleepRecord Register(
        string npcId,
        string displayName,
        SleepRole role,
        long? slot = null,
        float? energy01 = null,
        SleepLocationKind? location = null)
        => Register(new NpcSleepRegistration
        {
            NpcId = npcId,
            DisplayName = displayName,
            Role = role,
            Slot = slot,
            InitialEnergy01 = energy01,
            Location = location,
        });

    /// <summary>Удаляет NPC из симуляции.</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    public bool Unregister(string npcId)
    {
        string id = NpcSleepRecord.TrimText(npcId, NpcSleepRecord.MaxIdLength);
        if (!_byId.TryGetValue(id, out NpcSleepRecord? record))
        {
            return false;
        }

        _byId.Remove(id);
        _records.Remove(record);
        return true;
    }

    /// <summary>Очищает всех NPC.</summary>
    public void Clear()
    {
        _records.Clear();
        _byId.Clear();
    }

    /// <summary>Пытается получить запись NPC по id.</summary>
    /// <param name="npcId">Идентификатор (нормализуется так же, как при регистрации).</param>
    /// <param name="record">Найденная запись или <see langword="null"/>.</param>
    public bool TryGet(string? npcId, out NpcSleepRecord? record)
    {
        record = null;
        if (string.IsNullOrWhiteSpace(npcId))
        {
            return false;
        }

        // Id обрезается тем же правилом, что и в Register/Unregister, иначе длинный id
        // «регистрируется», но перестаёт находиться (нельзя разбудить/найти NPC).
        string id = NpcSleepRecord.TrimText(npcId, NpcSleepRecord.MaxIdLength);
        return id.Length > 0 && _byId.TryGetValue(id, out record);
    }

    /// <summary>Проверяет наличие NPC по id.</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    public bool Contains(string? npcId) => TryGet(npcId, out _);

    /// <summary>Возвращает всех спящих NPC в порядке регистрации.</summary>
    public IReadOnlyList<NpcSleepRecord> GetSleepers()
    {
        var list = new List<NpcSleepRecord>();
        for (int i = 0; i < _records.Count; i++)
        {
            if (_records[i].IsAsleep)
            {
                list.Add(_records[i]);
            }
        }

        return list;
    }

    /// <summary>
    /// Продвигает симуляцию до игровой секунды (монотонно; назад не откатывает).
    /// </summary>
    /// <param name="gameSecond">Целевая игровая секунда.</param>
    public void AdvanceTo(long gameSecond)
    {
        long target = NpcSleepRecord.ClampTimestamp(gameSecond);
        if (target <= GameSecond)
        {
            return;
        }

        GameSecond = target;
        for (int i = 0; i < _records.Count; i++)
        {
            AdvanceRecord(_records[i], target);
        }
    }

    /// <summary>Принудительно укладывает NPC спать (для тестов/сцен/прямого хука).</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    /// <param name="durationSeconds">Плановая длительность сна, секунды (клампится 60…7 суток).</param>
    /// <returns><see langword="true"/>, если NPC найден.</returns>
    public bool ForceSleep(string npcId, long durationSeconds = 3600)
    {
        if (!TryGet(npcId, out NpcSleepRecord? record) || record is null)
        {
            return false;
        }

        long duration = Math.Clamp(durationSeconds, 60L, NpcSleepSchedule.DayLengthSeconds * 7L);
        record.State = NpcSleepStateKind.Sleeping;
        record.SleepStartedAt = GameSecond;
        record.PlannedWakeAt = GameSecond + duration;
        record.ReturningUntilSecond = 0;
        record.LastUpdatedSecond = GameSecond;
        record.LastLine = string.Empty;
        return true;
    }

    /// <summary>Будит NPC указанным способом, применяет последствия и цепочку соседей.</summary>
    /// <param name="request">Запрос на пробуждение.</param>
    /// <param name="thresholds">Пороги крика (необязательно).</param>
    /// <returns>Результат; для неизвестного NPC — <see cref="WakeOutcome.NotSleeping"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public WakeResult Wake(WakeRequest request, ShoutThresholds? thresholds = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.GameSecond > GameSecond)
        {
            AdvanceTo(request.GameSecond);
        }

        if (!TryGet(request.NpcId, out NpcSleepRecord? record) || record is null)
        {
            return new WakeResult
            {
                NpcId = NpcSleepRecord.TrimText(request.NpcId, NpcSleepRecord.MaxIdLength),
                Outcome = WakeOutcome.NotSleeping,
                Method = request.Method,
                GameSecond = GameSecond,
                MainLine = "Здесь таких нет.",
                ToastText = "NPC не найден.",
            };
        }

        WakeRequest normalized = request with { GameSecond = Math.Max(request.GameSecond, GameSecond) };
        return WakeInternal(record, normalized, thresholds, depth: 0);
    }

    /// <summary>Выполняет социальное действие (извинение/угощение/дать поспать).</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    /// <param name="action">Действие.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public SleepSocialResult Social(string npcId, SleepSocialAction action, long gameSecond)
    {
        if (gameSecond > GameSecond)
        {
            AdvanceTo(gameSecond);
        }

        if (!TryGet(npcId, out NpcSleepRecord? record) || record is null)
        {
            return new SleepSocialResult
            {
                NpcId = NpcSleepRecord.TrimText(npcId, NpcSleepRecord.MaxIdLength),
                Accepted = false,
                Action = action,
                GameSecond = GameSecond,
                Line = "Здесь таких нет.",
                ToastText = "NPC не найден.",
            };
        }

        long second = Math.Max(gameSecond, GameSecond);
        SleepSocialResult result = WakeService.EvaluateSocial(record, action, second, Root, PlaceSeed);
        WakeService.ApplySocial(record, result, Root, PlaceSeed);
        return result;
    }

    /// <summary>Создаёт снимок состояния для сохранения (JSON schema 1).</summary>
    public NpcSleepSaveState Snapshot()
    {
        var state = new NpcSleepSaveState { GameSecond = GameSecond };
        for (int i = 0; i < _records.Count; i++)
        {
            state.Records.Add(_records[i].Clone());
        }

        state.Normalize();
        return state;
    }

    /// <summary>Загружает состояние из снимка (заменяет текущие записи).</summary>
    /// <param name="state">Снимок; нормализуется.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public void Restore(NpcSleepSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Normalize();
        _records.Clear();
        _byId.Clear();
        GameSecond = state.GameSecond;
        for (int i = 0; i < state.Records.Count; i++)
        {
            NpcSleepRecord record = state.Records[i].Clone();
            if (_byId.TryAdd(record.NpcId, record))
            {
                _records.Add(record);
            }
        }
    }

    private WakeResult WakeInternal(NpcSleepRecord record, WakeRequest request, ShoutThresholds? thresholds, int depth)
    {
        WakeResult result = WakeService.Evaluate(record, request, Root, PlaceSeed, thresholds);
        WakeService.Apply(record, result);
        if (result.Outcome is not (WakeOutcome.Woken or WakeOutcome.GrumpyWoken))
        {
            return result;
        }

        bool loud = request.Method is WakeMethod.MicrophoneShout or WakeMethod.LoudNoise or WakeMethod.Siren or WakeMethod.Shove;
        if (!loud || depth >= 1)
        {
            return result;
        }

        var neighborIds = new List<string>();
        var neighborLines = new List<string>();
        bool guard = request.Method is WakeMethod.Siren or WakeMethod.Shove;
        bool pet = false;
        long second = request.GameSecond;
        for (int i = 0; i < _records.Count; i++)
        {
            NpcSleepRecord other = _records[i];
            if (ReferenceEquals(other, record) || !other.IsAsleep)
            {
                continue;
            }

            if (other.Location != record.Location)
            {
                continue;
            }

            var neighborRequest = new WakeRequest
            {
                NpcId = other.NpcId,
                Method = WakeMethod.NeighborChain,
                GameSecond = second,
                ActorId = record.NpcId,
            };
            WakeResult neighborResult = WakeService.Evaluate(other, neighborRequest, Root, PlaceSeed, thresholds);
            if (neighborResult.Outcome is not (WakeOutcome.Woken or WakeOutcome.GrumpyWoken))
            {
                continue;
            }

            WakeService.Apply(other, neighborResult);
            neighborIds.Add(other.NpcId);
            neighborLines.Add(NpcSleepContent.NeighborLine(
                other.Role,
                Root,
                SleepSeeds.NpcKey(other.NpcId),
                PlaceSeed,
                other.Slot,
                second));
            if (other.Role == SleepRole.Guard)
            {
                guard = true;
            }

            if (other.Role == SleepRole.Pet)
            {
                pet = true;
            }
        }

        if (neighborIds.Count == 0 && !guard && !pet)
        {
            return result;
        }

        return result with
        {
            NeighborsWoken = neighborIds,
            NeighborLines = neighborLines,
            GuardNotified = guard,
            PetReacted = pet,
            Achievement = neighborIds.Count > 0 ? NpcSleepContent.Achievements[3] : result.Achievement,
        };
    }

    private void AdvanceRecord(NpcSleepRecord record, long target)
    {
        long from = record.LastUpdatedSecond;
        if (target <= from)
        {
            return;
        }

        double dt = target - from;
        bool sleepingBefore = record.IsAsleep;
        record.Energy01 = NpcSleepSchedule.AdvanceEnergy(record.Energy01, dt, sleepingBefore);
        float decayPerHour = GrumpinessDecayPerHour * (sleepingBefore ? 0.25f : 1.0f);
        record.Grumpiness01 = NpcSleepRecord.Clamp01(record.Grumpiness01 - (float)(decayPerHour * dt / 3600.0));

        if (record.State == NpcSleepStateKind.Waking
            && record.LastWokenAt >= 0
            && target >= record.LastWokenAt + WakingSeconds)
        {
            record.State = record.Grumpiness01 >= WakeService.GrumpyThreshold01
                ? NpcSleepStateKind.Grumpy
                : NpcSleepStateKind.Woken;
        }

        if (record.State == NpcSleepStateKind.Woken
            && record.LastWokenAt >= 0
            && target >= record.LastWokenAt + WakingSeconds + WokenLingerSeconds)
        {
            record.State = NpcSleepStateKind.Awake;
        }

        if (record.State == NpcSleepStateKind.Grumpy && record.Grumpiness01 < WakeService.GrumpyThreshold01)
        {
            record.State = NpcSleepStateKind.Awake;
        }

        if (record.State == NpcSleepStateKind.ReturningToSleep && target >= record.ReturningUntilSecond)
        {
            record.State = NpcSleepStateKind.Sleeping;
            record.SleepStartedAt = record.ReturningUntilSecond;
            if (record.PlannedWakeAt <= target + 600)
            {
                record.PlannedWakeAt = target + 3600;
            }

            record.Grumpiness01 *= 0.5f;
        }

        if (record.State == NpcSleepStateKind.Sleeping && target >= record.PlannedWakeAt)
        {
            record.State = NpcSleepStateKind.Awake;
            record.LastWokenAt = -1;
            record.ReturningUntilSecond = 0;
        }

        if (record.State == NpcSleepStateKind.Awake)
        {
            bool inGrace = record.LastWokenAt >= 0 && target < record.LastWokenAt + AwakeGraceSeconds;
            if (!inGrace)
            {
                SleepScheduleVerdict verdict = NpcSleepSchedule.Evaluate(
                    record.Role,
                    target,
                    record.Energy01,
                    Root,
                    SleepSeeds.NpcKey(record.NpcId),
                    PlaceSeed,
                    record.Slot);
                if (verdict.ShouldSleep)
                {
                    record.State = NpcSleepStateKind.Sleeping;
                    record.SleepStartedAt = target;
                    record.Location = NpcSleepSchedule.ProfileFor(record.Role).DefaultLocation;
                    int duration = NpcSleepSchedule.SleepDurationSeconds(
                        record.Role,
                        Root,
                        SleepSeeds.NpcKey(record.NpcId),
                        PlaceSeed,
                        record.Slot,
                        verdict.DayIndex);
                    record.PlannedWakeAt = target + duration;
                    record.ReturningUntilSecond = 0;
                }
            }
        }

        if (record.LastWokenAt >= 0 && record.State is NpcSleepStateKind.Waking or NpcSleepStateKind.Woken or NpcSleepStateKind.Grumpy)
        {
            record.WokenUntilSecond = record.LastWokenAt + WakingSeconds + WokenLingerSeconds;
        }
        else if (record.State == NpcSleepStateKind.Awake)
        {
            record.WokenUntilSecond = 0;
        }

        record.LastUpdatedSecond = target;
    }
}
