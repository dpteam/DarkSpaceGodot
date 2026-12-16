using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Encounters;

/// <summary>
/// Детерминированный директор сигналов бедствия и встреч Phase 0.
/// </summary>
/// <remarks>
/// <para>
/// Автономный модуль без интеграции в <c>WorldSimulation</c>, снимок, сеть и UI: только данные
/// и чистые правила. Директор привязан к системе <c>(galaxyIndex, systemIndex)</c>, разыгрывает
/// появление встреч по слотам расписания, учитывает редкость типов, кулдауны, лимит активных
/// и минимальный интервал между появлениями, а также разрешает выбор игрока при сближении
/// или сканировании.
/// </para>
/// <para>
/// Детерминизм обеспечивается сидами <see cref="EncounterSeeds"/> от
/// <c>(worldSeed, galaxyIndex, systemIndex, tick)</c> и версий контента/правил; время берётся
/// из внутренних часов (<see cref="AdvanceTo"/>/<see cref="AdvanceSeconds"/>) или из
/// инъецированного <see cref="Func{TResult}"/>. Системные часы и генераторы случайности не используются.
/// </para>
/// </remarks>
public sealed class EncounterDirector
{
    private const int MaxHistory = 16;

    private readonly EncounterDirectorConfig _config;
    private readonly ulong _worldSeed;
    private readonly ulong _root;
    private readonly int _galaxyIndex;
    private readonly int _systemIndex;
    private readonly ulong _key;
    private readonly StarSystemData _system;
    private readonly Func<long>? _clock;
    private readonly List<EncounterInstance> _active;
    private readonly Dictionary<string, long> _lastResolved;
    private readonly List<EncounterOutcome> _history;

    private StarSystemModel? _systemModel;
    private long _nowSeconds;
    private long _lastProcessedSlot;
    private long _nextSpawnAllowedSecond;
    private int _spawnCount;
    private long _outcomeCount;

    private EncounterDirector(EncounterDirectorOptions options, EncounterSaveState? restored = null)
    {
        _config = (options.Config ?? new EncounterDirectorConfig()).Normalize();
        _worldSeed = options.WorldSeed;
        _galaxyIndex = options.GalaxyIndex;
        _systemIndex = options.SystemIndex;
        _system = EncounterGenerator.ResolveSystem(_worldSeed, _galaxyIndex, _systemIndex);
        _root = EncounterSeeds.Root(_worldSeed, _config.ContentVersion, _config.RulesetVersion);
        _key = EncounterSeeds.PackSystem(_galaxyIndex, _systemIndex);
        _clock = options.Clock;
        _active = new List<EncounterInstance>();
        _lastResolved = new Dictionary<string, long>(StringComparer.Ordinal);
        _history = new List<EncounterOutcome>();

        if (restored is null)
        {
            _nowSeconds = options.StartTickSeconds < 0 ? 0 : options.StartTickSeconds;
            _lastProcessedSlot = -1;
            _nextSpawnAllowedSecond = 0;
            return;
        }

        _nowSeconds = restored.ClockSeconds;
        _lastProcessedSlot = restored.LastProcessedSlot;
        _nextSpawnAllowedSecond = restored.NextSpawnAllowedSecond;
        _spawnCount = restored.SpawnCount;
        _outcomeCount = restored.OutcomeCount;

        for (int i = 0; i < restored.Cooldowns.Count; i++)
        {
            EncounterSaveState.CooldownData cooldown = restored.Cooldowns[i];
            _lastResolved[cooldown.TypeId] = cooldown.LastResolvedSecond;
        }

        for (int i = 0; i < restored.ActiveEncounters.Count; i++)
        {
            _active.Add(Rehydrate(restored.ActiveEncounters[i]));
        }
    }

    /// <summary>Нормализованные настройки директора.</summary>
    public EncounterDirectorConfig Config => _config;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex => _galaxyIndex;

    /// <summary>Индекс системы внутри галактики.</summary>
    public int SystemIndex => _systemIndex;

    /// <summary>Корневой сид встреч (см. <see cref="EncounterSeeds.Root"/>).</summary>
    public ulong EncounterSeed => _root;

    /// <summary>Текущая игровая секунда (из инъецированных часов или внутренних часов).</summary>
    public long NowSeconds => ResolveNow();

    /// <summary>Сколько встреч было порождено за всё время.</summary>
    public int SpawnCount => _spawnCount;

    /// <summary>Сколько исходов было разрешено за всё время.</summary>
    public long OutcomeCount => _outcomeCount;

    /// <summary>Последний обработанный слот расписания; −1, если слоты ещё не обрабатывались.</summary>
    public long LastProcessedSlot => _lastProcessedSlot;

    /// <summary>Секунда, с которой разрешено следующее появление.</summary>
    public long NextSpawnAllowedSecond => _nextSpawnAllowedSecond;

    /// <summary>Активные (неразрешённые) экземпляры встреч в порядке появления.</summary>
    public IReadOnlyList<EncounterInstance> ActiveEncounters
        => new ReadOnlyCollection<EncounterInstance>(new List<EncounterInstance>(_active));

    /// <summary>Последние исходы (до 16) для диагностики/журнала; в сейв не входят.</summary>
    public IReadOnlyList<EncounterOutcome> GetHistory()
        => new ReadOnlyCollection<EncounterOutcome>(new List<EncounterOutcome>(_history));

    /// <summary>Создаёт директор встреч для системы с параметрами по умолчанию/заданной конфигурацией.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="startTickSeconds">Старковый тик в секундах (отрицательный приводится к 0).</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние часы (текущая игровая секунда).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы галактики/системы вне допустимого диапазона.</exception>
    public static EncounterDirector Create(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        long startTickSeconds = 0,
        EncounterDirectorConfig? config = null,
        Func<long>? clock = null)
        => Configure(new EncounterDirectorOptions
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            StartTickSeconds = startTickSeconds,
            Config = config,
            Clock = clock,
        });

    /// <summary>Создаёт директор встреч из набора параметров <see cref="EncounterDirectorOptions"/>.</summary>
    /// <param name="options">Параметры создания.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="options"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы галактики/системы вне допустимого диапазона.</exception>
    public static EncounterDirector Configure(EncounterDirectorOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new EncounterDirector(options);
    }

    /// <summary>Продвигает внутренние часы директора вперёд до <paramref name="targetSecond"/>.</summary>
    /// <param name="targetSecond">Целевая игровая секунда; меньшие/отрицательные значения игнорируются.</param>
    /// <returns>Сколько секунд добавлено.</returns>
    public long AdvanceTo(long targetSecond)
    {
        if (targetSecond <= _nowSeconds)
        {
            return 0;
        }

        long delta = targetSecond - _nowSeconds;
        _nowSeconds = targetSecond;
        return delta;
    }

    /// <summary>Продвигает внутренние часы на целое число секунд из дробного значения.</summary>
    /// <param name="seconds">Секунды; NaN, бесконечность, отрицательные и &lt; 1 значения игнорируются.</param>
    /// <returns>Сколько целых секунд добавлено.</returns>
    public long AdvanceSeconds(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0.0)
        {
            return 0;
        }

        double floored = Math.Floor(seconds + 1e-9);
        if (floored < 1.0)
        {
            return 0;
        }

        long whole = floored >= long.MaxValue ? long.MaxValue : (long)floored;
        if (_nowSeconds > long.MaxValue - whole)
        {
            long delta = long.MaxValue - _nowSeconds;
            _nowSeconds = long.MaxValue;
            return delta;
        }

        _nowSeconds += whole;
        return whole;
    }

    /// <summary>
    /// Пытается породить встречу в текущем слоте расписания.
    /// </summary>
    /// <param name="instance">Порождённый экземпляр или <see langword="null"/>, если встреча не появилась.</param>
    /// <returns><see langword="true"/>, если встреча добавлена в активные.</returns>
    /// <remarks>
    /// Детерминировано: при одинаковых сиде, времени, конфиге и последовательности вызовов
    /// результат совпадает. Возвращает <see langword="false"/> при достигнутом лимите активных,
    /// минимальном интервале, уже обработанном слоте или отсутствии подходящего кандидата
    /// (шанс не сработал, тип на кулдауне или уже активен). Слот отмечается обработанным,
    /// даже если встреча не появилась.
    /// </remarks>
    public bool TrySpawn(out EncounterInstance? instance)
    {
        instance = null;
        long now = ResolveNow();
        if (_active.Count >= _config.MaxActiveEncounters)
        {
            return false;
        }

        if (now < _nextSpawnAllowedSecond)
        {
            return false;
        }

        long slot = now / _config.SpawnSlotSeconds;
        if (slot <= _lastProcessedSlot)
        {
            return false;
        }

        _lastProcessedSlot = slot;
        IReadOnlyList<EncounterInstance> candidates = EncounterGenerator.GenerateAtCore(
            _system,
            _root,
            _key,
            _galaxyIndex,
            _systemIndex,
            now,
            _config);
        for (int i = 0; i < candidates.Count; i++)
        {
            EncounterInstance candidate = candidates[i];
            if (EncounterCatalog.FindById(candidate.TypeId) is null)
            {
                continue;
            }

            if (IsTypeOnCooldown(candidate.TypeId, now))
            {
                continue;
            }

            if (HasActiveType(candidate.TypeId))
            {
                continue;
            }

            if (HasActiveId(candidate.Id))
            {
                continue;
            }

            _active.Add(candidate);
            _spawnCount++;
            _nextSpawnAllowedSecond = AddClamped(now, _config.MinSpawnGapSeconds);
            instance = candidate;
            return true;
        }

        return false;
    }

    /// <summary>Проверяет, можно ли выбрать указанный вариант для активной встречи из позиции игрока.</summary>
    /// <param name="instance">Экземпляр встречи.</param>
    /// <param name="choiceIndex">Индекс варианта выбора.</param>
    /// <param name="playerPositionAu">Позиция игрока в AU.</param>
    /// <returns><see langword="true"/>, если встреча активна, не истекла и игрок в допустимом радиусе.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция не конечна или индекс выбора вне диапазона.</exception>
    public bool CanInteract(EncounterInstance instance, int choiceIndex, Vector3D playerPositionAu)
    {
        ArgumentNullException.ThrowIfNull(instance);
        RequireFinitePosition(playerPositionAu, nameof(playerPositionAu));
        int activeIndex = FindActiveIndex(instance);
        if (activeIndex < 0)
        {
            return false;
        }

        EncounterInstance active = _active[activeIndex];
        if (choiceIndex < 0 || choiceIndex >= active.Choices.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(choiceIndex),
                choiceIndex,
                "Недопустимый индекс варианта выбора.");
        }

        long now = ResolveNow();
        if (now > active.ExpiresAtSecond)
        {
            return false;
        }

        EncounterChoice choice = active.Choices[choiceIndex];
        double distance = DistanceToCore(active, playerPositionAu, now);
        return distance <= RequiredRadius(active, choice);
    }

    /// <summary>
    /// Разрешает активную встречу выбранным вариантом и возвращает безопасные последствия-данные.
    /// </summary>
    /// <param name="instance">Экземпляр, выданный <see cref="TrySpawn"/>.</param>
    /// <param name="choiceIndex">Индекс варианта выбора.</param>
    /// <param name="playerPositionAu">Позиция игрока в AU для проверки дальности.</param>
    /// <returns>Итог разрешения встречи.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция не конечна или индекс выбора вне диапазона.</exception>
    /// <exception cref="InvalidOperationException">
    /// Если встреча не активна, уже разрешена, время жизни истекло или игрок слишком далеко
    /// (для <see cref="EncounterChoiceKind.Scan"/> и <see cref="EncounterChoiceKind.Retreat"/> —
    /// радиус сигнала, для остальных — радиус взаимодействия).
    /// </exception>
    public EncounterOutcome ResolveChoice(
        EncounterInstance instance,
        int choiceIndex,
        Vector3D playerPositionAu)
    {
        ArgumentNullException.ThrowIfNull(instance);
        RequireFinitePosition(playerPositionAu, nameof(playerPositionAu));
        int activeIndex = FindActiveIndex(instance);
        if (activeIndex < 0)
        {
            throw new InvalidOperationException("Встреча не активна или уже разрешена.");
        }

        EncounterInstance active = _active[activeIndex];
        if (choiceIndex < 0 || choiceIndex >= active.Choices.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(choiceIndex),
                choiceIndex,
                "Недопустимый индекс варианта выбора.");
        }

        long now = ResolveNow();
        if (now > active.ExpiresAtSecond)
        {
            throw new InvalidOperationException("Время жизни встречи истекло; используйте ResolveTimeout.");
        }

        EncounterChoice choice = active.Choices[choiceIndex];
        double distance = DistanceToCore(active, playerPositionAu, now);
        double required = RequiredRadius(active, choice);
        if (distance > required)
        {
            throw new InvalidOperationException(
                "Игрок слишком далеко для выбранного действия; сначала сблизьтесь или просканируйте.");
        }

        return Complete(activeIndex, active, choiceIndex, timedOut: false, now);
    }

    /// <summary>
    /// Разрешает встречу с истёкшим временем жизни пассивным вариантом (таймаут, fail-forward).
    /// </summary>
    /// <param name="instance">Экземпляр, выданный <see cref="TrySpawn"/>.</param>
    /// <returns>Итог разрешения встречи.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Если встреча не активна, уже разрешена или время жизни ещё не истекло.
    /// </exception>
    public EncounterOutcome ResolveTimeout(EncounterInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        int activeIndex = FindActiveIndex(instance);
        if (activeIndex < 0)
        {
            throw new InvalidOperationException("Встреча не активна или уже разрешена.");
        }

        EncounterInstance active = _active[activeIndex];
        long now = ResolveNow();
        if (now <= active.ExpiresAtSecond)
        {
            throw new InvalidOperationException("Время жизни встречи ещё не истекло.");
        }

        return Complete(activeIndex, active, active.TimeoutChoiceIndex, timedOut: true, now);
    }

    /// <summary>Разрешает все активные встречи с истёкшим временем жизни пассивным вариантом.</summary>
    /// <returns>Исходы разрешённых встреч в порядке появления (может быть пустой список).</returns>
    public IReadOnlyList<EncounterOutcome> ResolveExpired()
    {
        long now = ResolveNow();
        var expired = new List<EncounterInstance>();
        for (int i = 0; i < _active.Count; i++)
        {
            if (now > _active[i].ExpiresAtSecond)
            {
                expired.Add(_active[i]);
            }
        }

        var outcomes = new List<EncounterOutcome>(expired.Count);
        for (int i = 0; i < expired.Count; i++)
        {
            int activeIndex = FindActiveIndex(expired[i]);
            if (activeIndex < 0)
            {
                continue;
            }

            EncounterInstance active = _active[activeIndex];
            outcomes.Add(Complete(activeIndex, active, active.TimeoutChoiceIndex, timedOut: true, now));
        }

        return outcomes.AsReadOnly();
    }

    /// <summary>Возвращает расстояние от позиции игрока до встречи в текущий момент времени.</summary>
    /// <param name="instance">Экземпляр встречи.</param>
    /// <param name="playerPositionAu">Позиция игрока в AU.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция не конечна.</exception>
    /// <exception cref="InvalidOperationException">Если встреча принадлежит другой системе или привязке.</exception>
    public double DistanceTo(EncounterInstance instance, Vector3D playerPositionAu)
    {
        ArgumentNullException.ThrowIfNull(instance);
        RequireFinitePosition(playerPositionAu, nameof(playerPositionAu));
        EnsureSameSystem(instance);
        return DistanceToCore(instance, playerPositionAu, ResolveNow());
    }

    /// <summary>Возвращает уровень детализации (LOD) встречи относительно позиции игрока в текущий момент.</summary>
    /// <param name="instance">Экземпляр встречи.</param>
    /// <param name="playerPositionAu">Позиция игрока в AU.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция не конечна.</exception>
    public EncounterLod GetLod(EncounterInstance instance, Vector3D playerPositionAu)
    {
        ArgumentNullException.ThrowIfNull(instance);
        RequireFinitePosition(playerPositionAu, nameof(playerPositionAu));
        EnsureSameSystem(instance);
        double distance = DistanceToCore(instance, playerPositionAu, ResolveNow());
        return instance.ComputeLod(distance);
    }

    /// <summary>Создаёт снимок встречи относительно позиции игрока в текущий момент времени.</summary>
    /// <param name="instance">Экземпляр встречи.</param>
    /// <param name="playerPositionAu">Позиция игрока в AU.</param>
    /// <returns>Неизменяемый снимок с позицией, курсом, расстоянием, LOD и флагом истечения.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция не конечна.</exception>
    public EncounterSnapshot Snapshot(EncounterInstance instance, Vector3D playerPositionAu)
    {
        ArgumentNullException.ThrowIfNull(instance);
        RequireFinitePosition(playerPositionAu, nameof(playerPositionAu));
        EnsureSameSystem(instance);
        return CreateSnapshot(instance, playerPositionAu, ResolveNow());
    }

    /// <summary>
    /// Возвращает снимки активных неистёкших встреч, попадающих в радиус обнаружения.
    /// </summary>
    /// <param name="playerPositionAu">Позиция игрока в AU.</param>
    /// <param name="scannerRadiusAu">
    /// Радиус сканера в AU; 0 — использовать радиус сигнала каждой встречи.
    /// </param>
    /// <returns>Снимки видимых встреч в порядке появления.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция или радиус не конечны/отрицательны.</exception>
    public IReadOnlyList<EncounterSnapshot> QueryVisible(Vector3D playerPositionAu, double scannerRadiusAu = 0.0)
    {
        RequireFinitePosition(playerPositionAu, nameof(playerPositionAu));
        if (!double.IsFinite(scannerRadiusAu) || scannerRadiusAu < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(scannerRadiusAu),
                scannerRadiusAu,
                "Радиус сканера должен быть неотрицательным и конечным.");
        }

        long now = ResolveNow();
        var result = new List<EncounterSnapshot>();
        for (int i = 0; i < _active.Count; i++)
        {
            EncounterInstance active = _active[i];
            if (now > active.ExpiresAtSecond)
            {
                continue;
            }

            double distance = DistanceToCore(active, playerPositionAu, now);
            double radius = scannerRadiusAu > 0.0 ? scannerRadiusAu : active.SignalRadiusAu;
            if (distance <= radius)
            {
                result.Add(CreateSnapshot(active, playerPositionAu, now));
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Снимает data-only снимок состояния директора для сохранения/round-trip.</summary>
    public EncounterSaveState CaptureSave()
    {
        var cooldowns = new List<EncounterSaveState.CooldownData>();
        IReadOnlyList<EncounterDefinition> all = EncounterCatalog.All;
        for (int i = 0; i < all.Count; i++)
        {
            string typeId = all[i].Id;
            if (_lastResolved.TryGetValue(typeId, out long lastResolved))
            {
                cooldowns.Add(new EncounterSaveState.CooldownData
                {
                    TypeId = typeId,
                    LastResolvedSecond = lastResolved,
                });
            }
        }

        var active = new List<EncounterSaveState.ActiveEncounterData>(_active.Count);
        for (int i = 0; i < _active.Count; i++)
        {
            active.Add(ToActiveData(_active[i]));
        }

        return new EncounterSaveState
        {
            SchemaVersion = EncounterSaveState.CurrentSchemaVersion,
            ContentVersion = _config.ContentVersion,
            RulesetVersion = _config.RulesetVersion,
            WorldSeed = _worldSeed,
            GalaxyIndex = _galaxyIndex,
            SystemIndex = _systemIndex,
            ClockSeconds = ResolveNow(),
            LastProcessedSlot = _lastProcessedSlot,
            NextSpawnAllowedSecond = _nextSpawnAllowedSecond,
            SpawnCount = _spawnCount,
            OutcomeCount = _outcomeCount,
            Cooldowns = cooldowns,
            ActiveEncounters = active,
        };
    }

    /// <summary>Сериализует состояние директора в детерминированную JSON-строку.</summary>
    public string WriteState() => EncounterSaveState.ToJson(CaptureSave());

    /// <summary>Восстанавливает директор из JSON-строки (round-trip для будущего сейва).</summary>
    /// <param name="json">JSON, полученный из <see cref="WriteState"/>.</param>
    /// <param name="config">Ожидаемые настройки (версии должны совпасть); <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние часы для продолжения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или несовместим.</exception>
    public static EncounterDirector ReadState(
        string json,
        EncounterDirectorConfig? config = null,
        Func<long>? clock = null)
        => Restore(EncounterSaveState.FromJson(json), config, clock);

    /// <summary>Восстанавливает директор из DTO состояния с полной валидацией.</summary>
    /// <param name="state">Сохранённое состояние.</param>
    /// <param name="config">Ожидаемые настройки (версии должны совпасть); <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние часы для продолжения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние повреждено или несовместимо.</exception>
    public static EncounterDirector Restore(
        EncounterSaveState state,
        EncounterDirectorConfig? config = null,
        Func<long>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        EncounterDirectorConfig effective = (config ?? new EncounterDirectorConfig()).Normalize();
        ValidateState(state, effective);
        return new EncounterDirector(
            new EncounterDirectorOptions
            {
                WorldSeed = state.WorldSeed,
                GalaxyIndex = state.GalaxyIndex,
                SystemIndex = state.SystemIndex,
                StartTickSeconds = state.ClockSeconds,
                Config = effective,
                Clock = clock,
            },
            state);
    }

    private static double RequiredRadius(EncounterInstance active, EncounterChoice choice)
        => choice.Kind is EncounterChoiceKind.Scan or EncounterChoiceKind.Retreat
            ? active.SignalRadiusAu
            : active.InteractionRadiusAu;

    private static long AddClamped(long value, long delta)
    {
        if (delta <= 0)
        {
            return value;
        }

        return value > long.MaxValue - delta ? long.MaxValue : value + delta;
    }

    private static void RequireFinitePosition(Vector3D position, string parameterName)
    {
        if (!EncounterInstance.IsFiniteVector(position))
        {
            throw new ArgumentOutOfRangeException(parameterName, position, "Позиция должна быть конечной.");
        }
    }

    private long ResolveNow()
    {
        if (_clock is null)
        {
            return _nowSeconds;
        }

        long raw = _clock();
        return raw < 0 ? 0 : raw;
    }

    private bool IsTypeOnCooldown(string typeId, long now)
    {
        if (!_lastResolved.TryGetValue(typeId, out long lastResolved))
        {
            return false;
        }

        EncounterDefinition definition = EncounterCatalog.GetById(typeId);
        long until = AddClamped(lastResolved, definition.CooldownSeconds);
        return now < until;
    }

    private bool HasActiveType(string typeId)
    {
        for (int i = 0; i < _active.Count; i++)
        {
            if (string.Equals(_active[i].TypeId, typeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasActiveId(ulong id)
    {
        for (int i = 0; i < _active.Count; i++)
        {
            if (_active[i].Id == id)
            {
                return true;
            }
        }

        return false;
    }

    private int FindActiveIndex(EncounterInstance instance)
    {
        for (int i = 0; i < _active.Count; i++)
        {
            EncounterInstance active = _active[i];
            if (active.Id == instance.Id && string.Equals(active.TypeId, instance.TypeId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private EncounterOutcome Complete(
        int activeIndex,
        EncounterInstance active,
        int choiceIndex,
        bool timedOut,
        long now)
    {
        EncounterDefinition definition = EncounterCatalog.GetById(active.TypeId);
        EncounterChoiceDef choice = definition.Choices[choiceIndex];
        EncounterOutcomeDef outcomeDef = PickOutcome(active, choiceIndex, choice);
        string code = string.Concat(active.TypeId, ".", choice.Id, ".", outcomeDef.Id);
        var outcome = new EncounterOutcome(
            active.Id,
            active.TypeId,
            choiceIndex,
            choice.Id,
            choice.Kind,
            choice.Text,
            timedOut,
            outcomeDef.Id,
            active.SpawnedAtSecond,
            now,
            outcomeDef.Effects,
            outcomeDef.SummaryText,
            outcomeDef.JokeText,
            outcomeDef.DiscoveryCode,
            code);
        _active.RemoveAt(activeIndex);
        _outcomeCount++;
        _lastResolved[active.TypeId] = now;
        _history.Add(outcome);
        if (_history.Count > MaxHistory)
        {
            _history.RemoveAt(0);
        }

        return outcome;
    }

    private static EncounterOutcomeDef PickOutcome(
        EncounterInstance instance,
        int choiceIndex,
        EncounterChoiceDef choice)
    {
        ulong rollHash = EncounterSeeds.For(
            instance.Seed,
            EncounterDomain.Outcome,
            instance.Id,
            EncounterSeeds.PurposeOutcomeRoll,
            choiceIndex);
        long totalWeight = 0;
        for (int i = 0; i < choice.Outcomes.Count; i++)
        {
            totalWeight += choice.Outcomes[i].Weight;
        }

        long roll = (long)(rollHash % (ulong)totalWeight);
        for (int i = 0; i < choice.Outcomes.Count; i++)
        {
            roll -= choice.Outcomes[i].Weight;
            if (roll < 0)
            {
                return choice.Outcomes[i];
            }
        }

        return choice.Outcomes[choice.Outcomes.Count - 1];
    }

    private StarSystemModel GetSystemModel() => _systemModel ??= new StarSystemModel(_system);

    private Vector3D ResolvePosition(EncounterInstance instance, long now)
    {
        switch (instance.Anchor)
        {
            case EncounterAnchor.StarOrbit:
            case EncounterAnchor.FixedPoint:
                return instance.PositionAt(now);

            case EncounterAnchor.PlanetBody:
                return instance.PositionAt(now, ResolveHostBodyPosition(instance.HostBodyIndex, now));

            default:
                throw new InvalidOperationException("Неизвестная привязка встречи.");
        }
    }

    private Vector3D ResolveHostBodyPosition(int hostBodyIndex, long now)
    {
        StarSystemModel model = GetSystemModel();
        if (hostBodyIndex < 0 || hostBodyIndex >= model.BodyCount)
        {
            throw new InvalidOperationException("Индекс планеты-хозяина вне диапазона системы.");
        }

        return model.BodyPosition(hostBodyIndex, now);
    }

    private double DistanceToCore(EncounterInstance instance, Vector3D playerPositionAu, long now)
        => (ResolvePosition(instance, now) - playerPositionAu).Length;

    private EncounterSnapshot CreateSnapshot(EncounterInstance instance, Vector3D playerPositionAu, long now)
    {
        if (instance.Anchor == EncounterAnchor.PlanetBody)
        {
            Vector3D hostPosition = ResolveHostBodyPosition(instance.HostBodyIndex, now);
            return instance.ToSnapshot(playerPositionAu, now, now, hostPosition);
        }

        return instance.ToSnapshot(playerPositionAu, now, now);
    }

    private void EnsureSameSystem(EncounterInstance instance)
    {
        if (instance.GalaxyIndex != _galaxyIndex || instance.SystemIndex != _systemIndex)
        {
            throw new InvalidOperationException("Встреча принадлежит другой системе.");
        }
    }

    private EncounterInstance Rehydrate(EncounterSaveState.ActiveEncounterData data)
    {
        EncounterDefinition definition = EncounterCatalog.GetById(data.TypeId);
        OrbitData? orbit = null;
        if (data.Orbit is { } fields)
        {
            orbit = new OrbitData(
                fields.BodyIndex,
                fields.SemiMajorAxis,
                fields.Eccentricity,
                fields.Inclination,
                fields.LongitudeOfAscendingNode,
                fields.ArgumentOfPeriapsis,
                fields.MeanAnomalyAtEpoch,
                fields.PeriodSeconds,
                fields.Seed);
        }

        return new EncounterInstance
        {
            Id = data.Id,
            Seed = data.Seed,
            TypeId = definition.Id,
            Title = definition.Title,
            Kind = definition.Kind,
            Rarity = definition.Rarity,
            Faction = definition.Faction,
            Anchor = data.Anchor,
            GalaxyIndex = _galaxyIndex,
            SystemIndex = _systemIndex,
            HostBodyIndex = data.HostBodyIndex,
            Orbit = orbit,
            FixedPositionAu = new Vector3D(data.FixedPositionX, data.FixedPositionY, data.FixedPositionZ),
            LocalOffsetAu = new Vector3D(data.LocalOffsetX, data.LocalOffsetY, data.LocalOffsetZ),
            FixedHeading = new Vector3D(data.FixedHeadingX, data.FixedHeadingY, data.FixedHeadingZ),
            RadiusAu = data.RadiusAu,
            SignalRadiusAu = data.SignalRadiusAu,
            InteractionRadiusAu = data.InteractionRadiusAu,
            Signature = data.Signature,
            TelegraphText = definition.TelegraphText,
            SpawnedAtSecond = data.SpawnedAtSecond,
            ExpiresAtSecond = data.ExpiresAtSecond,
            TimeoutChoiceIndex = definition.TimeoutChoiceIndex,
            Choices = EncounterGenerator.BuildChoices(definition),
        };
    }

    private static EncounterSaveState.ActiveEncounterData ToActiveData(EncounterInstance instance)
    {
        EncounterSaveState.OrbitFields? orbit = null;
        if (instance.Orbit is { } value)
        {
            orbit = new EncounterSaveState.OrbitFields
            {
                BodyIndex = value.BodyIndex,
                SemiMajorAxis = value.SemiMajorAxis,
                Eccentricity = value.Eccentricity,
                Inclination = value.Inclination,
                LongitudeOfAscendingNode = value.LongitudeOfAscendingNode,
                ArgumentOfPeriapsis = value.ArgumentOfPeriapsis,
                MeanAnomalyAtEpoch = value.MeanAnomalyAtEpoch,
                PeriodSeconds = value.PeriodSeconds,
                Seed = value.Seed,
            };
        }

        return new EncounterSaveState.ActiveEncounterData
        {
            Id = instance.Id,
            Seed = instance.Seed,
            TypeId = instance.TypeId,
            Anchor = instance.Anchor,
            HostBodyIndex = instance.HostBodyIndex,
            Orbit = orbit,
            FixedPositionX = instance.FixedPositionAu.X,
            FixedPositionY = instance.FixedPositionAu.Y,
            FixedPositionZ = instance.FixedPositionAu.Z,
            LocalOffsetX = instance.LocalOffsetAu.X,
            LocalOffsetY = instance.LocalOffsetAu.Y,
            LocalOffsetZ = instance.LocalOffsetAu.Z,
            FixedHeadingX = instance.FixedHeading.X,
            FixedHeadingY = instance.FixedHeading.Y,
            FixedHeadingZ = instance.FixedHeading.Z,
            RadiusAu = instance.RadiusAu,
            SignalRadiusAu = instance.SignalRadiusAu,
            InteractionRadiusAu = instance.InteractionRadiusAu,
            Signature = instance.Signature,
            SpawnedAtSecond = instance.SpawnedAtSecond,
            ExpiresAtSecond = instance.ExpiresAtSecond,
        };
    }

    private static void ValidateState(EncounterSaveState state, EncounterDirectorConfig config)
    {
        if (state.SchemaVersion != EncounterSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы сохранения встреч: {state.SchemaVersion}.");
        }

        if (state.ContentVersion != config.ContentVersion || state.RulesetVersion != config.RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил сохранения встреч не совпадают с конфигурацией.");
        }

        if (state.GalaxyIndex < 0 || state.GalaxyIndex >= 256 || state.SystemIndex < 0)
        {
            throw new InvalidDataException("Сохранение встреч содержит недопустимые индексы галактики/системы.");
        }

        if (state.ClockSeconds < 0 || state.LastProcessedSlot < -1 || state.NextSpawnAllowedSecond < 0
            || state.SpawnCount < 0 || state.OutcomeCount < 0)
        {
            throw new InvalidDataException("Сохранение встреч содержит отрицательные счётчики или время.");
        }

        StarSystemData system;
        try
        {
            system = EncounterGenerator.ResolveSystem(state.WorldSeed, state.GalaxyIndex, state.SystemIndex);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new InvalidDataException("Индекс системы в сохранении встреч вне диапазона галактики.", ex);
        }

        long currentSlot = state.ClockSeconds / config.SpawnSlotSeconds;
        if (state.LastProcessedSlot > currentSlot)
        {
            throw new InvalidDataException("Обработанный слот в сохранении встреч опережает часы.");
        }

        if (state.SpawnCount > 0 && state.LastProcessedSlot < 0)
        {
            throw new InvalidDataException("При наличии порождённых встреч должен быть обработан хотя бы один слот.");
        }

        List<EncounterSaveState.CooldownData>? cooldowns = state.Cooldowns;
        List<EncounterSaveState.ActiveEncounterData>? activeEncounters = state.ActiveEncounters;
        if (cooldowns is null || activeEncounters is null)
        {
            throw new InvalidDataException("Сохранение встреч не содержит обязательных списков.");
        }

        var cooldownByType = new Dictionary<string, long>(StringComparer.Ordinal);
        for (int i = 0; i < cooldowns.Count; i++)
        {
            EncounterSaveState.CooldownData? cooldown = cooldowns[i];
            if (cooldown is null || EncounterCatalog.FindById(cooldown.TypeId ?? string.Empty) is null)
            {
                throw new InvalidDataException("Кулдаун ссылается на неизвестный тип встречи.");
            }

            if (cooldown.LastResolvedSecond < 0 || cooldown.LastResolvedSecond > state.ClockSeconds)
            {
                throw new InvalidDataException("Кулдаун содержит некорректное время разрешения.");
            }

            if (!cooldownByType.TryAdd(cooldown.TypeId!, cooldown.LastResolvedSecond))
            {
                throw new InvalidDataException("Повторяющийся кулдаун типа встречи.");
            }
        }

        if (cooldownByType.Count > state.OutcomeCount)
        {
            throw new InvalidDataException("Число кулдаунов превышает число разрешённых исходов.");
        }

        if (activeEncounters.Count > config.MaxActiveEncounters || activeEncounters.Count > state.SpawnCount)
        {
            throw new InvalidDataException("Число активных встреч превышает допустимый лимит.");
        }

        var activeIds = new HashSet<ulong>();
        var activeTypes = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < activeEncounters.Count; i++)
        {
            EncounterSaveState.ActiveEncounterData? data = activeEncounters[i];
            if (data is null)
            {
                throw new InvalidDataException("Активная встреча не может быть null.");
            }

            EncounterDefinition? definition = EncounterCatalog.FindById(data.TypeId ?? string.Empty);
            if (definition is null)
            {
                throw new InvalidDataException("Активная встреча ссылается на неизвестный тип.");
            }

            if (data.Anchor != definition.Anchor)
            {
                throw new InvalidDataException("Привязка активной встречи не соответствует типу.");
            }

            if (data.Id == 0UL)
            {
                throw new InvalidDataException("Активная встреча содержит нулевой идентификатор.");
            }

            if (!activeIds.Add(data.Id) || !activeTypes.Add(definition.Id))
            {
                throw new InvalidDataException("Повторяющийся идентификатор или тип активной встречи.");
            }

            Vector3D fixedPosition = new Vector3D(data.FixedPositionX, data.FixedPositionY, data.FixedPositionZ);
            Vector3D localOffset = new Vector3D(data.LocalOffsetX, data.LocalOffsetY, data.LocalOffsetZ);
            Vector3D fixedHeading = new Vector3D(data.FixedHeadingX, data.FixedHeadingY, data.FixedHeadingZ);
            if (!EncounterInstance.IsFiniteVector(fixedPosition)
                || !EncounterInstance.IsFiniteVector(localOffset)
                || !EncounterInstance.IsFiniteVector(fixedHeading)
                || fixedHeading.Length <= 0.0)
            {
                throw new InvalidDataException("Активная встреча содержит некорректные координаты или курс.");
            }

            switch (data.Anchor)
            {
                case EncounterAnchor.StarOrbit:
                    if (data.HostBodyIndex != -1 || data.Orbit is null)
                    {
                        throw new InvalidDataException("Орбитальная встреча должна содержать орбиту и не иметь тела.");
                    }

                    ValidateOrbit(data.Orbit);
                    break;

                case EncounterAnchor.FixedPoint:
                    if (data.HostBodyIndex != -1 || data.Orbit is not null)
                    {
                        throw new InvalidDataException("Статичная встреча не должна содержать орбиту или тело.");
                    }

                    break;

                case EncounterAnchor.PlanetBody:
                    if (data.HostBodyIndex < 0 || data.HostBodyIndex >= system.PlanetCount || data.Orbit is not null)
                    {
                        throw new InvalidDataException("Встреча на планете содержит некорректный индекс тела или орбиту.");
                    }

                    break;

                default:
                    throw new InvalidDataException("Активная встреча содержит неизвестную привязку.");
            }

            if (!double.IsFinite(data.RadiusAu) || data.RadiusAu <= 0.0
                || !double.IsFinite(data.SignalRadiusAu) || data.SignalRadiusAu <= 0.0
                || !double.IsFinite(data.InteractionRadiusAu) || data.InteractionRadiusAu <= 0.0
                || data.InteractionRadiusAu > data.SignalRadiusAu)
            {
                throw new InvalidDataException("Активная встреча содержит некорректные радиусы.");
            }

            if (data.Signature is < 0 or > 100)
            {
                throw new InvalidDataException("Активная встреча содержит сигнатуру вне 0..100.");
            }

            if (data.SpawnedAtSecond < 0 || data.SpawnedAtSecond > state.ClockSeconds)
            {
                throw new InvalidDataException("Активная встреча содержит некорректное время появления.");
            }

            if (data.ExpiresAtSecond != AddClamped(data.SpawnedAtSecond, definition.LifetimeSeconds))
            {
                throw new InvalidDataException("Активная встреча содержит некорректное время истечения.");
            }
        }
    }

    private static void ValidateOrbit(EncounterSaveState.OrbitFields orbit)
    {
        if (!double.IsFinite(orbit.SemiMajorAxis) || orbit.SemiMajorAxis <= 0.0
            || !double.IsFinite(orbit.Eccentricity) || orbit.Eccentricity < 0.0 || orbit.Eccentricity >= 1.0
            || !double.IsFinite(orbit.Inclination)
            || !double.IsFinite(orbit.LongitudeOfAscendingNode)
            || !double.IsFinite(orbit.ArgumentOfPeriapsis)
            || !double.IsFinite(orbit.MeanAnomalyAtEpoch)
            || !double.IsFinite(orbit.PeriodSeconds) || orbit.PeriodSeconds <= 0.0)
        {
            throw new InvalidDataException("Орбита активной встречи содержит некорректные элементы.");
        }

        try
        {
            var candidate = new OrbitData(
                orbit.BodyIndex,
                orbit.SemiMajorAxis,
                orbit.Eccentricity,
                orbit.Inclination,
                orbit.LongitudeOfAscendingNode,
                orbit.ArgumentOfPeriapsis,
                orbit.MeanAnomalyAtEpoch,
                orbit.PeriodSeconds,
                orbit.Seed);
            OrbitalMechanics.PositionAt(candidate, 0.0);
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
        {
            throw new InvalidDataException("Орбита активной встречи не проходит проверку орбитальной механики.", ex);
        }
    }
}
