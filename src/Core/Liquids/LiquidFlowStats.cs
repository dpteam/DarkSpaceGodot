namespace DarkSpace.Core.Liquids;

/// <summary>
/// Итоги одного тика симуляции жидкости: сколько ячеек обработано, сколько объёма переехало,
/// что произошло с источниками/стоками и уложились ли мы в бюджет.
/// </summary>
/// <remarks>
/// <para>
/// Статистика нужна трём потребителям: тестам (инварианты и детерминизм), HUD/диагностике
/// (сколько работы у солвера) и представлению (границы изменённого региона для перестроения меша).
/// </para>
/// <para>
/// <see cref="BudgetExhausted"/> означает, что тик закончился раньше, чем кончилась работа:
/// остаток ячеек остался грязным и будет обработан следующим вызовом. Симуляция при этом
/// не блокируется и не «догоняет» мир одним кадром.
/// </para>
/// </remarks>
public readonly record struct LiquidFlowStats
{
    /// <summary>Создаёт статистику тика.</summary>
    /// <param name="tick">Номер завершённого тика.</param>
    /// <param name="visitedCells">Сколько ячеек солвер успел посетить.</param>
    /// <param name="movedUnits">Сколько единиц объёма переехало между ячейками.</param>
    /// <param name="sourcedUnits">Сколько единиц добавлено бесконечными источниками/океаном.</param>
    /// <param name="evaporatedUnits">Сколько единиц испарилось.</param>
    /// <param name="reactedUnits">Сколько единиц ушло в реакции жидкостей.</param>
    /// <param name="blocksFormed">Сколько твёрдых блоков образовалось.</param>
    /// <param name="budgetExhausted">Бюджет тика исчерпан, работа перенесена на следующий тик.</param>
    /// <param name="changedBounds">Границы изменённых ячеек за тик.</param>
    public LiquidFlowStats(
        long tick,
        int visitedCells,
        int movedUnits,
        int sourcedUnits,
        int evaporatedUnits,
        int reactedUnits,
        int blocksFormed,
        bool budgetExhausted,
        LiquidBounds changedBounds)
    {
        Tick = tick;
        VisitedCells = visitedCells;
        MovedUnits = movedUnits;
        SourcedUnits = sourcedUnits;
        EvaporatedUnits = evaporatedUnits;
        ReactedUnits = reactedUnits;
        BlocksFormed = blocksFormed;
        BudgetExhausted = budgetExhausted;
        ChangedBounds = changedBounds;
    }

    /// <summary>Номер завершённого тика (нумерация с нуля).</summary>
    public long Tick { get; }

    /// <summary>Сколько ячеек солвер успел посетить.</summary>
    public int VisitedCells { get; }

    /// <summary>Сколько единиц объёма переехало между ячейками.</summary>
    public int MovedUnits { get; }

    /// <summary>Сколько единиц добавлено источниками (океан, <c>Endless</c>).</summary>
    public int SourcedUnits { get; }

    /// <summary>Сколько единиц испарилось.</summary>
    public int EvaporatedUnits { get; }

    /// <summary>Сколько единиц израсходовано реакциями жидкостей.</summary>
    public int ReactedUnits { get; }

    /// <summary>Сколько твёрдых блоков образовалось.</summary>
    public int BlocksFormed { get; }

    /// <summary>Бюджет тика исчерпан: остаток работы перенесён на следующий тик.</summary>
    public bool BudgetExhausted { get; }

    /// <summary>Границы изменённых за тик ячеек (<see cref="LiquidBounds.Empty"/>, если изменений нет).</summary>
    public LiquidBounds ChangedBounds { get; }

    /// <summary>За тик что-то изменилось.</summary>
    public bool HasChanges => !ChangedBounds.IsEmpty;

    /// <summary>Пустая статистика для тика без работы.</summary>
    /// <param name="tick">Номер тика.</param>
    public static LiquidFlowStats Idle(long tick) => new(tick, 0, 0, 0, 0, 0, 0, false, LiquidBounds.Empty);
}