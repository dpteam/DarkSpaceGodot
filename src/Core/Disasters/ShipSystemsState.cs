using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Disasters;

/// <summary>
/// Детерминированное состояние корабля для подсистемы бедствий «Течи» Phase 0:
/// отсеки, реактор/тепло, гравитация, активные бедствия, кулдауны и статус корабля.
/// </summary>
/// <remarks>
/// Изменяется только через <see cref="DisasterSystem.Step"/>, <see cref="DisasterSystem.Trigger"/>
/// и <see cref="DisasterDirector.TrySpawn"/>; свойства доступны только на чтение.
/// Для сериализации используйте <see cref="DisasterSystem.CaptureSave"/> /
/// <see cref="DisasterSystem.ToJson"/>.
/// </remarks>
public sealed class ShipSystemsState
{
    internal const int DisasterKindCount = 6;

    private readonly CompartmentState[] _compartments;
    private readonly ReadOnlyCollection<CompartmentState> _compartmentView;
    private readonly List<DisasterInstance> _active;
    private readonly ReadOnlyCollection<DisasterInstance> _activeView;
    private readonly double[] _cooldownUntilSecond;

    internal ShipSystemsState(DisasterConfig config)
    {
        Config = (config ?? new DisasterConfig()).Normalize();
        _compartments = new CompartmentState[ShipLayout.CompartmentCount];
        for (int i = 0; i < _compartments.Length; i++)
        {
            _compartments[i] = new CompartmentState((ShipCompartmentKind)i, Config.TemperatureAmbient);
        }

        _compartmentView = Array.AsReadOnly(_compartments);
        _active = new List<DisasterInstance>();
        _activeView = new ReadOnlyCollection<DisasterInstance>(_active);
        _cooldownUntilSecond = new double[DisasterKindCount];

        Tick = 0;
        ElapsedSeconds = 0.0;
        NextInstanceId = 1;
        SpawnCount = 0;
        ResolvedCount = 0;
        EvacuationsOrdered = 0;
        Status = ShipStatus.Operational;
        NextSpawnAllowedSecond = 0.0;
        LastSpawnedKind = null;
        ReactorHeat = Config.InitialReactorHeat;
        ReactorPower = 100.0;
        ReactorScrammed = false;
        GravityLevel = 100.0;
        GravityRestartRemainingSeconds = 0.0;
        HeatDumpCooldownRemaining = 0.0;
        LastDosimetryReading = 0.0;
        LastDosimetryTick = -1;
    }

    /// <summary>Нормализованные настройки подсистемы.</summary>
    public DisasterConfig Config { get; }

    /// <summary>Номер следующего шага симуляции.</summary>
    public long Tick { get; internal set; }

    /// <summary>Суммарное игровое время, секунды.</summary>
    public double ElapsedSeconds { get; internal set; }

    /// <summary>Следующий идентификатор экземпляра бедствия.</summary>
    public long NextInstanceId { get; internal set; }

    /// <summary>Сколько бедствий было запущено (включая цепочки и распространение).</summary>
    public long SpawnCount { get; internal set; }

    /// <summary>Сколько бедствий было завершено/устранено.</summary>
    public long ResolvedCount { get; internal set; }

    /// <summary>Сколько раз отдавался приказ об эвакуации.</summary>
    public int EvacuationsOrdered { get; internal set; }

    /// <summary>Текущий общий статус корабля.</summary>
    public ShipStatus Status { get; internal set; }

    /// <summary>Секунда, с которой директору разрешён следующий штатный запуск.</summary>
    public double NextSpawnAllowedSecond { get; internal set; }

    /// <summary>Тип последнего запущенного бедствия (для диагностики/сейва).</summary>
    public DisasterKind? LastSpawnedKind { get; internal set; }

    /// <summary>Тепло реактора 0..100.</summary>
    public double ReactorHeat { get; internal set; }

    /// <summary>Мощность реактора 0..100 (0 — нет энергии).</summary>
    public double ReactorPower { get; internal set; }

    /// <summary>Реактор заглушен.</summary>
    public bool ReactorScrammed { get; internal set; }

    /// <summary>Уровень гравитации 0..100 (100 — норма).</summary>
    public double GravityLevel { get; internal set; }

    /// <summary>Остаток перезапуска гравитационного контура, секунды.</summary>
    public double GravityRestartRemainingSeconds { get; internal set; }

    /// <summary>Остаток кулдауна аварийного сброса тепла, секунды.</summary>
    public double HeatDumpCooldownRemaining { get; internal set; }

    /// <summary>Последнее показание дозиметрии (максимальная радиация по борту).</summary>
    public double LastDosimetryReading { get; internal set; }

    /// <summary>Тик последней дозиметрии (−1 — ещё не проводилась).</summary>
    public long LastDosimetryTick { get; internal set; }

    /// <summary>Отсеки корабля в стабильном порядке.</summary>
    public IReadOnlyList<CompartmentState> Compartments => _compartmentView;

    /// <summary>Активные и телеграфируемые бедствия в порядке запуска.</summary>
    public IReadOnlyList<DisasterInstance> ActiveDisasters => _activeView;

    /// <summary>Средняя целостность корпуса по всем отсекам, 0..100.</summary>
    public double OverallHullIntegrity
    {
        get
        {
            double sum = 0.0;
            for (int i = 0; i < _compartments.Length; i++)
            {
                sum += _compartments[i].Integrity;
            }

            return sum / _compartments.Length;
        }
    }

    /// <summary>Отдан приказ об эвакуации (статус <see cref="ShipStatus.Evacuated"/>).</summary>
    public bool IsEvacuated => Status == ShipStatus.Evacuated;

    /// <summary>Возвращает состояние отсека по типу.</summary>
    /// <param name="kind">Отсек.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если отсек не определён.</exception>
    public CompartmentState GetCompartment(ShipCompartmentKind kind)
    {
        if (!ShipLayout.IsValid(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный отсек корабля.");
        }

        return _compartments[(int)kind];
    }

    /// <summary>Момент (в секундах), до которого действует кулдаун типа бедствия.</summary>
    /// <param name="kind">Тип бедствия.</param>
    public double CooldownUntilSecond(DisasterKind kind)
    {
        int index = (int)kind;
        return index >= 0 && index < _cooldownUntilSecond.Length ? _cooldownUntilSecond[index] : 0.0;
    }

    /// <summary>Создаёт глубокую копию состояния (для тестов, предпросмотра и отката).</summary>
    public ShipSystemsState Clone()
    {
        var copy = new ShipSystemsState(Config)
        {
            Tick = Tick,
            ElapsedSeconds = ElapsedSeconds,
            NextInstanceId = NextInstanceId,
            SpawnCount = SpawnCount,
            ResolvedCount = ResolvedCount,
            EvacuationsOrdered = EvacuationsOrdered,
            Status = Status,
            NextSpawnAllowedSecond = NextSpawnAllowedSecond,
            LastSpawnedKind = LastSpawnedKind,
            ReactorHeat = ReactorHeat,
            ReactorPower = ReactorPower,
            ReactorScrammed = ReactorScrammed,
            GravityLevel = GravityLevel,
            GravityRestartRemainingSeconds = GravityRestartRemainingSeconds,
            HeatDumpCooldownRemaining = HeatDumpCooldownRemaining,
            LastDosimetryReading = LastDosimetryReading,
            LastDosimetryTick = LastDosimetryTick,
        };

        for (int i = 0; i < _compartments.Length; i++)
        {
            CompartmentState source = _compartments[i];
            CompartmentState target = copy._compartments[i];
            target.Integrity = source.Integrity;
            target.Pressure = source.Pressure;
            target.Oxygen = source.Oxygen;
            target.Temperature = source.Temperature;
            target.Radiation = source.Radiation;
            target.Fire = source.Fire;
            target.Sealed = source.Sealed;
            target.ShieldingRemainingSeconds = source.ShieldingRemainingSeconds;
        }

        for (int i = 0; i < _active.Count; i++)
        {
            copy._active.Add(_active[i].Clone());
        }

        Array.Copy(_cooldownUntilSecond, copy._cooldownUntilSecond, _cooldownUntilSecond.Length);
        return copy;
    }

    internal CompartmentState[] CompartmentArray => _compartments;

    internal List<DisasterInstance> ActiveList => _active;

    internal double[] CooldownUntilArray => _cooldownUntilSecond;

    internal void SetCooldownUntilSecond(DisasterKind kind, double value)
    {
        int index = (int)kind;
        if (index >= 0 && index < _cooldownUntilSecond.Length)
        {
            _cooldownUntilSecond[index] = value;
        }
    }
}
