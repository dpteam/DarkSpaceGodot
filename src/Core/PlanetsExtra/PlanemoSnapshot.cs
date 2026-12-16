using DarkSpace.Core.Data;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Неизменяемый снимок планеты-сироты для отображения, сети и будущего сейва.
/// </summary>
/// <remarks>
/// Оборачивает <see cref="PlanemoInstance"/> и добавляет рантайм-состояние: открытие, заявку
/// и время первого обнаружения. Данные снимка совпадают с экземпляром, поэтому позиция и проверка
/// сканера делегируются экземпляру.
/// </remarks>
public sealed record PlanemoSnapshot
{
    /// <summary>Сгенерированные данные планеты-сироты.</summary>
    public PlanemoInstance Planemo { get; init; } = new();

    /// <summary>Признак того, что объект уже открыт/просканирован.</summary>
    public bool Discovered { get; init; }

    /// <summary>Признак того, что объект уже посещён или заявлен (база/контракт).</summary>
    public bool Claimed { get; init; }

    /// <summary>Игровая секунда первого обнаружения (0 — ещё не обнаружен).</summary>
    public long FirstSeenGameSecond { get; init; }

    /// <summary>Стабильный идентификатор экземпляра.</summary>
    public ulong Id => Planemo.Id;

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed => Planemo.Seed;

    /// <summary>Идентификатор архетипа из каталога.</summary>
    public string TypeId => Planemo.TypeId;

    /// <summary>Имя объекта.</summary>
    public string Name => Planemo.Name;

    /// <summary>Итог 50/50-броска.</summary>
    public PlanemoOutcome Outcome => Planemo.Outcome;

    /// <summary>Восстанавливает экземпляр из снимка (без рантайм-флагов).</summary>
    public PlanemoInstance ToInstance() => Planemo;

    /// <summary>Возвращает копию снимка с обновлённым флагом открытия.</summary>
    /// <param name="discovered">Новое значение флага.</param>
    /// <param name="gameSecond">Игровая секунда открытия (если &gt; 0 и объект ещё не был открыт).</param>
    public PlanemoSnapshot WithDiscovered(bool discovered, long gameSecond = 0)
    {
        long firstSeen = FirstSeenGameSecond;
        if (discovered && firstSeen <= 0 && gameSecond > 0)
        {
            firstSeen = gameSecond;
        }

        return this with { Discovered = discovered, FirstSeenGameSecond = firstSeen };
    }

    /// <summary>Возвращает копию снимка с обновлённым флагом посещения/заявки.</summary>
    /// <param name="claimed">Новое значение флага.</param>
    public PlanemoSnapshot WithClaimed(bool claimed) => this with { Claimed = claimed };

    /// <summary>Позиция объекта в заданный момент времени, AU.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D PositionAt(double timeSeconds) => Planemo.PositionAt(timeSeconds);

    /// <summary>Расстояние от точки наблюдения до объекта в заданный момент.</summary>
    /// <param name="position">Точка наблюдения, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public double DistanceTo(Vector3D position, double timeSeconds) => Planemo.DistanceTo(position, timeSeconds);

    /// <summary>Проверяет попадание объекта в сферу сканера.</summary>
    /// <param name="position">Позиция сканера, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="scannerRadiusAu">Радиус сканера, AU.</param>
    public bool IsWithinScannerRadius(Vector3D position, double timeSeconds, double scannerRadiusAu)
        => Planemo.IsWithinScannerRadius(position, timeSeconds, scannerRadiusAu);
}