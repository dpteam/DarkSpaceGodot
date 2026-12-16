namespace DarkSpace.Core.Disasters;

/// <summary>
/// Активный (или телеграфируемый) экземпляр бедствия в состоянии корабля.
/// </summary>
public sealed class DisasterInstance
{
    internal DisasterInstance(
        long instanceId,
        DisasterKind kind,
        DisasterSeverity severity,
        ShipCompartmentKind compartment,
        DisasterSource source,
        DisasterPhase phase,
        long startedAtTick,
        double startedAtSecond,
        double telegraphRemainingSeconds,
        bool announced)
    {
        InstanceId = instanceId;
        Kind = kind;
        Severity = severity;
        Compartment = compartment;
        Source = source;
        Phase = phase;
        StartedAtTick = startedAtTick;
        StartedAtSecond = startedAtSecond;
        TelegraphRemainingSeconds = telegraphRemainingSeconds;
        Announced = announced;
    }

    /// <summary>Монотонный идентификатор экземпляра в смене.</summary>
    public long InstanceId { get; }

    /// <summary>Тип бедствия.</summary>
    public DisasterKind Kind { get; }

    /// <summary>Тяжесть.</summary>
    public DisasterSeverity Severity { get; internal set; }

    /// <summary>Основной отсек бедствия.</summary>
    public ShipCompartmentKind Compartment { get; }

    /// <summary>Источник запуска.</summary>
    public DisasterSource Source { get; }

    /// <summary>Текущая фаза.</summary>
    public DisasterPhase Phase { get; internal set; }

    /// <summary>Тик запуска/розыгрыша.</summary>
    public long StartedAtTick { get; }

    /// <summary>Игровая секунда запуска/розыгрыша.</summary>
    public double StartedAtSecond { get; }

    /// <summary>Остаток телеграфа, секунды.</summary>
    public double TelegraphRemainingSeconds { get; internal set; }

    /// <summary>Время в активной фазе, секунды.</summary>
    public double ElapsedSeconds { get; internal set; }

    /// <summary>Прогресс локализации 0..1 (например, заваривание пробоины).</summary>
    public double ContainmentProgress { get; internal set; }

    /// <summary>Достигнутая ступень эскалации 0..2 (0 — нет, 1 — предупреждение, 2 — критика).</summary>
    public int EscalationStage { get; internal set; }

    /// <summary>Сработала ли цепочка/событие экземпляра (пожар→перегрев, пробоина→O2).</summary>
    public bool ChainFired { get; internal set; }

    /// <summary>Остаток до следующего удара метеоритного обстрела, секунды.</summary>
    public double ImpactTimerSeconds { get; internal set; }

    /// <summary>Номер последнего удара метеоритного обстрела.</summary>
    public int ImpactIndex { get; internal set; }

    /// <summary>Было ли уже объявлено событие телеграфа.</summary>
    public bool Announced { get; internal set; }

    /// <summary>Определение бедствия из каталога.</summary>
    public DisasterDefinition Definition => DisasterCatalog.Get(Kind);

    /// <summary>Категория бедствия.</summary>
    public DisasterCategory Category => Definition.Category;

    /// <summary>Длительность активной фазы, секунды (0 — до устранения).</summary>
    public double DurationSeconds => Definition.DurationSeconds;

    /// <summary>Экземпляр находится в фазе телеграфа.</summary>
    public bool IsTelegraphing => Phase == DisasterPhase.Telegraphing;

    /// <summary>Экземпляр активен.</summary>
    public bool IsActive => Phase == DisasterPhase.Active;

    internal DisasterInstance Clone()
    {
        return new DisasterInstance(
            InstanceId,
            Kind,
            Severity,
            Compartment,
            Source,
            Phase,
            StartedAtTick,
            StartedAtSecond,
            TelegraphRemainingSeconds,
            Announced)
        {
            ElapsedSeconds = ElapsedSeconds,
            ContainmentProgress = ContainmentProgress,
            EscalationStage = EscalationStage,
            ChainFired = ChainFired,
            ImpactTimerSeconds = ImpactTimerSeconds,
            ImpactIndex = ImpactIndex,
        };
    }
}

/// <summary>Детерминированный результат выбора бедствия (тип, тяжесть, отсек).</summary>
/// <param name="Kind">Выбранный тип бедствия.</param>
/// <param name="Severity">Выбранная тяжесть.</param>
/// <param name="Compartment">Выбранный отсек.</param>
/// <param name="RollHash">Сид/хеш броска для диагностики и тест-векторов.</param>
public sealed record DisasterRoll(
    DisasterKind Kind,
    DisasterSeverity Severity,
    ShipCompartmentKind Compartment,
    ulong RollHash);
