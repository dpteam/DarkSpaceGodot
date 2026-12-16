using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Disasters;

/// <summary>
/// Внешний контекст детерминированного шага бедствий: мировой сид, смена и нагрузка двигателя.
/// Задаётся снаружи (интегратором), система сама мир не опрашивает.
/// </summary>
public readonly record struct DisasterContext
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Номер смены/забега (отрицательные приводятся к 0).</summary>
    public int RunIndex { get; init; }

    /// <summary>Нагрузка двигателя 0..1 (влияет на нагрев реактора).</summary>
    public double EngineLoad { get; init; }

    /// <summary>Создаёт нормализованный контекст.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="runIndex">Номер смены (отрицательные приводятся к 0).</param>
    /// <param name="engineLoad">Нагрузка двигателя (клампится в 0..1, нечисловые — 0).</param>
    public static DisasterContext Create(ulong worldSeed, int runIndex = 0, double engineLoad = 0.0)
        => new()
        {
            WorldSeed = worldSeed,
            RunIndex = runIndex < 0 ? 0 : runIndex,
            EngineLoad = double.IsFinite(engineLoad) ? Math.Clamp(engineLoad, 0.0, 1.0) : 0.0,
        };

    /// <summary>Возвращает нормализованную копию контекста.</summary>
    public DisasterContext Normalize()
        => this with
        {
            RunIndex = RunIndex < 0 ? 0 : RunIndex,
            EngineLoad = double.IsFinite(EngineLoad) ? Math.Clamp(EngineLoad, 0.0, 1.0) : 0.0,
        };
}

/// <summary>Команда экипажа на шаг симуляции.</summary>
/// <param name="Action">Действие экипажа.</param>
/// <param name="Compartment">Целевой отсек (для действий над системами может быть любым допустимым).</param>
public sealed record CrewCommand(
    DisasterActionKind Action,
    ShipCompartmentKind Compartment = ShipCompartmentKind.Bridge)
{
    /// <summary>Перекрыть клапан/переборку отсека.</summary>
    /// <param name="compartment">Отсек.</param>
    public static CrewCommand Seal(ShipCompartmentKind compartment)
        => new(DisasterActionKind.SealCompartment, compartment);

    /// <summary>Аварийно сбросить тепло реактора.</summary>
    public static CrewCommand DumpHeat()
        => new(DisasterActionKind.DumpHeat, ShipCompartmentKind.Reactor);

    /// <summary>Заглушить реактор.</summary>
    public static CrewCommand Scram()
        => new(DisasterActionKind.ScramReactor, ShipCompartmentKind.Reactor);

    /// <summary>Запустить реактор после глушения.</summary>
    public static CrewCommand RestartReactor()
        => new(DisasterActionKind.RestartReactor, ShipCompartmentKind.Reactor);

    /// <summary>Тушить пожар в отсеке.</summary>
    /// <param name="compartment">Отсек.</param>
    public static CrewCommand Extinguish(ShipCompartmentKind compartment)
        => new(DisasterActionKind.Extinguish, compartment);

    /// <summary>Включить аварийную подачу кислорода в отсек.</summary>
    /// <param name="compartment">Отсек.</param>
    public static CrewCommand EmergencyOxygen(ShipCompartmentKind compartment)
        => new(DisasterActionKind.EmergencyOxygen, compartment);

    /// <summary>Заварить пробоину в отсеке.</summary>
    /// <param name="compartment">Отсек.</param>
    public static CrewCommand WeldBreach(ShipCompartmentKind compartment)
        => new(DisasterActionKind.WeldBreach, compartment);

    /// <summary>Починить/восстановить целостность отсека.</summary>
    /// <param name="compartment">Отсек.</param>
    public static CrewCommand Repair(ShipCompartmentKind compartment)
        => new(DisasterActionKind.RepairCompartment, compartment);

    /// <summary>Провести дозиметрию и экранировать отсек.</summary>
    /// <param name="compartment">Отсек.</param>
    public static CrewCommand Dosimetry(ShipCompartmentKind compartment)
        => new(DisasterActionKind.Dosimetry, compartment);

    /// <summary>Перезапустить гравитационный контур.</summary>
    /// <param name="compartment">Отсек панели управления (по умолчанию мостик).</param>
    public static CrewCommand RestartGravity(ShipCompartmentKind compartment = ShipCompartmentKind.Bridge)
        => new(DisasterActionKind.RestartGravity, compartment);
}

/// <summary>Результат выполнения команды экипажа за шаг.</summary>
/// <param name="Action">Действие.</param>
/// <param name="Compartment">Целевой отсек.</param>
/// <param name="Accepted">Команда принята.</param>
/// <param name="Reason">Причина отказа (или <see cref="DisasterActionFailReason.None"/>).</param>
/// <param name="Code">Стабильный машинный код результата.</param>
/// <param name="Message">Текст для уведомления/журнала.</param>
public sealed record DisasterCommandResult(
    DisasterActionKind Action,
    ShipCompartmentKind Compartment,
    bool Accepted,
    DisasterActionFailReason Reason,
    string Code,
    string Message)
{
    /// <summary>Стабильный код причины отказа/успеха.</summary>
    /// <param name="reason">Причина.</param>
    public static string ReasonCode(DisasterActionFailReason reason) => reason switch
    {
        DisasterActionFailReason.None => "ok",
        DisasterActionFailReason.UnknownAction => "unknown-action",
        DisasterActionFailReason.InvalidCompartment => "invalid-compartment",
        DisasterActionFailReason.CompartmentDestroyed => "compartment-destroyed",
        DisasterActionFailReason.NoPower => "no-power",
        DisasterActionFailReason.ValveClosed => "valve-closed",
        DisasterActionFailReason.AlreadySealed => "already-sealed",
        DisasterActionFailReason.NoFire => "no-fire",
        DisasterActionFailReason.NoBreach => "no-breach",
        DisasterActionFailReason.AlreadyScrammed => "already-scrammed",
        DisasterActionFailReason.ReactorNotScrammed => "reactor-not-scrammed",
        DisasterActionFailReason.ReactorTooHot => "reactor-too-hot",
        DisasterActionFailReason.Cooldown => "cooldown",
        DisasterActionFailReason.AlreadyInProgress => "already-in-progress",
        DisasterActionFailReason.NotNeeded => "not-needed",
        DisasterActionFailReason.NoDisaster => "no-disaster",
        _ => "unknown",
    };
}

/// <summary>Событие шага бедствий (данные для ленты/журнала/сети).</summary>
/// <param name="Tick">Тик, на котором произошло событие.</param>
/// <param name="TimeSeconds">Игровая секунда начала шага.</param>
/// <param name="Kind">Вид события.</param>
/// <param name="InstanceId">Идентификатор экземпляра бедствия (0 — общее событие).</param>
/// <param name="DisasterKind">Тип бедствия, если применимо.</param>
/// <param name="Compartment">Отсек, если применимо.</param>
/// <param name="Code">Стабильный машинный код события.</param>
/// <param name="Message">Текст сообщения на русском.</param>
/// <param name="Value">Числовое значение (урон, прогресс, метрика).</param>
public sealed record DisasterEvent(
    long Tick,
    double TimeSeconds,
    DisasterEventKind Kind,
    long InstanceId,
    DisasterKind? DisasterKind,
    ShipCompartmentKind? Compartment,
    string Code,
    string Message,
    double Value);

/// <summary>Уведомление для ленты HUD/журнала (данные, без привязки к UI).</summary>
/// <param name="Tick">Тик события.</param>
/// <param name="TimeSeconds">Игровая секунда начала шага.</param>
/// <param name="Code">Стабильный машинный код.</param>
/// <param name="Text">Текст уведомления.</param>
/// <param name="Level">Уровень важности/тревоги.</param>
/// <param name="InstanceId">Идентификатор бедствия (0 — общее).</param>
/// <param name="Compartment">Отсек, если применимо.</param>
public sealed record DisasterNotification(
    long Tick,
    double TimeSeconds,
    string Code,
    string Text,
    DisasterAlarmLevel Level,
    long InstanceId,
    ShipCompartmentKind? Compartment);

/// <summary>Тревога по метрике корабля/отсека (данные для HUD).</summary>
/// <param name="Metric">Метрика (чем больше, тем хуже).</param>
/// <param name="Level">Уровень тревоги (не <see cref="DisasterAlarmLevel.Normal"/>).</param>
/// <param name="Compartment">Отсек или <see langword="null"/> для общекорабельной метрики.</param>
/// <param name="Value">Текущее значение метрики.</param>
/// <param name="Threshold">Порог, который сработал.</param>
/// <param name="Code">Стабильный машинный код тревоги.</param>
/// <param name="Message">Текст тревоги на русском.</param>
public sealed record DisasterAlarm(
    DisasterAlarmMetric Metric,
    DisasterAlarmLevel Level,
    ShipCompartmentKind? Compartment,
    double Value,
    double Threshold,
    string Code,
    string Message);

/// <summary>Результат одного детерминированного шага подсистемы бедствий.</summary>
public sealed class DisasterStepResult
{
    internal DisasterStepResult(
        long tick,
        double elapsedSeconds,
        ShipStatus status,
        List<DisasterCommandResult> commandResults,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications,
        IReadOnlyList<DisasterAlarm> alarms,
        int activeDisasterCount)
    {
        Tick = tick;
        ElapsedSeconds = elapsedSeconds;
        Status = status;
        CommandResults = new ReadOnlyCollection<DisasterCommandResult>(commandResults);
        Events = new ReadOnlyCollection<DisasterEvent>(events);
        Notifications = new ReadOnlyCollection<DisasterNotification>(notifications);
        Alarms = new ReadOnlyCollection<DisasterAlarm>(new List<DisasterAlarm>(alarms));
        ActiveDisasterCount = activeDisasterCount;
    }

    /// <summary>Обработанный тик (до увеличения счётчика состояния).</summary>
    public long Tick { get; }

    /// <summary>Игровое время после шага, секунды.</summary>
    public double ElapsedSeconds { get; }

    /// <summary>Статус корабля после шага.</summary>
    public ShipStatus Status { get; }

    /// <summary>Результаты команд экипажа в порядке поступления.</summary>
    public IReadOnlyList<DisasterCommandResult> CommandResults { get; }

    /// <summary>События шага в порядке возникновения.</summary>
    public IReadOnlyList<DisasterEvent> Events { get; }

    /// <summary>Уведомления шага в порядке возникновения.</summary>
    public IReadOnlyList<DisasterNotification> Notifications { get; }

    /// <summary>Текущие тревоги после шага.</summary>
    public IReadOnlyList<DisasterAlarm> Alarms { get; }

    /// <summary>Число активных/телеграфируемых бедствий после шага.</summary>
    public int ActiveDisasterCount { get; }

    /// <summary>Проверяет наличие события указанного вида (и, опционально, кода).</summary>
    /// <param name="kind">Вид события.</param>
    /// <param name="code">Ожидаемый код или <see langword="null"/> — любой.</param>
    public bool HasEvent(DisasterEventKind kind, string? code = null)
    {
        for (int i = 0; i < Events.Count; i++)
        {
            DisasterEvent item = Events[i];
            if (item.Kind == kind && (code is null || string.Equals(item.Code, code, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }
}
