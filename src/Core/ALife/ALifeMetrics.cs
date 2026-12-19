namespace DarkSpace.Core.ALife;

/// <summary>Операционные счётчики A-Life (не входят в сохраняемое состояние и digest).</summary>
public sealed class ALifeMetrics
{
    /// <summary>Число вызовов Advance/AdvanceTo/AdvanceRealTime.</summary>
    public long AdvanceCalls { get; internal set; }

    /// <summary>Суммарное число выполненных клетко-шагов экономики.</summary>
    public long CellSteps { get; internal set; }

    /// <summary>Суммарное число обработанных пар «клетка-товар» за шаги экономики.</summary>
    public long CommoditySteps { get; internal set; }

    /// <summary>Суммарное число шагов фракций.</summary>
    public long FactionSteps { get; internal set; }

    /// <summary>Суммарное число социальных обновлений клеток (раз в EconDay клетки).</summary>
    public long SocialUpdates { get; internal set; }

    /// <summary>Суммарное число бросков колоды событий (фестиваль/забастовка).</summary>
    public long EventRolls { get; internal set; }

    /// <summary>Сколько новостей создано.</summary>
    public long NewsGenerated { get; internal set; }

    /// <summary>Сколько сделок игрока применено через RecordTrade.</summary>
    public long TradeApplications { get; internal set; }

    /// <summary>Число вызовов WakeSystem.</summary>
    public long WakeCalls { get; internal set; }

    /// <summary>Число клетко-шагов в последнем вызове Advance.</summary>
    public long LastAdvanceCellSteps { get; internal set; }

    /// <summary>Суммарное число шагов слоя войн.</summary>
    public long WarSteps { get; internal set; }

    /// <summary>Сколько войн объявлено.</summary>
    public long WarsDeclared { get; internal set; }

    /// <summary>Сколько войн завершено.</summary>
    public long WarsEnded { get; internal set; }

    /// <summary>Сколько сражений просчитано.</summary>
    public long Battles { get; internal set; }

    /// <summary>Сколько условных беженцев перемещено.</summary>
    public long RefugeesMoved { get; internal set; }

    /// <summary>Сколько блокад включено.</summary>
    public long BlockadesStarted { get; internal set; }

    /// <summary>Сбрасывает счётчики (для повторных замеров в тестах/бенчмарке).</summary>
    public void Reset()
    {
        AdvanceCalls = 0;
        CellSteps = 0;
        CommoditySteps = 0;
        FactionSteps = 0;
        SocialUpdates = 0;
        EventRolls = 0;
        NewsGenerated = 0;
        TradeApplications = 0;
        WakeCalls = 0;
        LastAdvanceCellSteps = 0;
        WarSteps = 0;
        WarsDeclared = 0;
        WarsEnded = 0;
        Battles = 0;
        RefugeesMoved = 0;
        BlockadesStarted = 0;
    }
}

/// <summary>Результат одного вызова продвижения мира A-Life.</summary>
/// <param name="Enabled">Был ли слой включён.</param>
/// <param name="FromSecond">Время до вызова, целые игровые секунды.</param>
/// <param name="ToSecond">Время после вызова, целые игровые секунды.</param>
/// <param name="Clamped">Был ли запрошенный горизонт обрезан лимитом <see cref="ALifeConfig.MaxAdvanceSecondsPerCall"/>.</param>
/// <param name="CellSteps">Сколько клетко-шагов выполнено.</param>
/// <param name="CellsAdvanced">Сколько клеток продвинулось хотя бы на один шаг.</param>
/// <param name="NewsCreated">Сколько новостей создано за вызов.</param>
/// <param name="BudgetExhausted">Был ли исчерпан детерминированный лимит <see cref="ALifeConfig.MaxCellStepsPerAdvance"/>.</param>
public readonly record struct ALifeAdvanceResult(
    bool Enabled,
    long FromSecond,
    long ToSecond,
    bool Clamped,
    int CellSteps,
    int CellsAdvanced,
    int NewsCreated,
    bool BudgetExhausted)
{
    /// <summary>Результат no-op для выключенного A-Life.</summary>
    public static ALifeAdvanceResult Disabled(long second) => new(false, second, second, false, 0, 0, 0, false);

    /// <summary>Результат no-op для включённого A-Life (нечего продвигать).</summary>
    public static ALifeAdvanceResult NoOp(long second) => new(true, second, second, false, 0, 0, 0, false);
}
