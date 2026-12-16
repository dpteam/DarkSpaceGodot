using System;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Конкретное событие в небе: окно времени, направление, высота, яркость, скорость и тексты.
/// </summary>
/// <remarks>
/// Экземпляр неизменяем и полностью выводится из <c>(worldSeed, система, планета, слот времени)</c>.
/// Ничего не хранит в снимке мира: это производный презентационный слой.
/// </remarks>
public sealed record SkyEventInstance
{
    /// <summary>Стабильный детерминированный идентификатор (слот + тип + сид).</summary>
    public required ulong Id { get; init; }

    /// <summary>Идентификатор типа из каталога.</summary>
    public required string TypeId { get; init; }

    /// <summary>Тип события.</summary>
    public required SkyEventKind Kind { get; init; }

    /// <summary>Категория.</summary>
    public required SkyEventCategory Category { get; init; }

    /// <summary>Редкость.</summary>
    public required SkyEventRarity Rarity { get; init; }

    /// <summary>Тип последствий.</summary>
    public required SkyConsequenceKind Consequence { get; init; }

    /// <summary>Уровень опасности 0..3.</summary>
    public required int DangerLevel { get; init; }

    /// <summary>Начало окна события, игровые секунды.</summary>
    public required double StartSeconds { get; init; }

    /// <summary>Конец окна события, игровые секунды.</summary>
    public required double EndSeconds { get; init; }

    /// <summary>Азимут в локальном кадре площадки, градусы (0 — по носу корабля, 90 — справа).</summary>
    public required double AzimuthDeg { get; init; }

    /// <summary>Высота над горизонтом, градусы.</summary>
    public required double AltitudeDeg { get; init; }

    /// <summary>Яркость 0..1.</summary>
    public required float Brightness { get; init; }

    /// <summary>Угловая скорость перемещения по небу, градусы в секунду.</summary>
    public required double AngularSpeedDegPerSec { get; init; }

    /// <summary>Характерный угловой размер, градусы.</summary>
    public required double AngularSizeDeg { get; init; }

    /// <summary>Производный сид экземпляра (для деталей представления).</summary>
    public required ulong Seed { get; init; }

    /// <summary>Название на русском.</summary>
    public required string Title { get; init; }

    /// <summary>Короткий код сканера.</summary>
    public required string ScannerCode { get; init; }

    /// <summary>Строка сканера.</summary>
    public required string ScannerLine { get; init; }

    /// <summary>Строка журнала наблюдений.</summary>
    public required string JournalText { get; init; }

    /// <summary>Подсказка действия.</summary>
    public required string HintText { get; init; }

    /// <summary>Роль корабля для рукотворных событий.</summary>
    public SkyEventShipRole? ShipRole { get; init; }

    /// <summary>Длительность окна, секунды.</summary>
    public double DurationSeconds => EndSeconds - StartSeconds;

    /// <summary>Активно ли событие в заданный момент.</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public bool IsActiveAt(double timeSeconds)
        => double.IsFinite(timeSeconds) && timeSeconds >= StartSeconds && timeSeconds < EndSeconds;

    /// <summary>Прогресс события 0..1 в заданный момент (вне окна — 0 или 1).</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public double Progress01(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds) || timeSeconds <= StartSeconds)
        {
            return 0.0;
        }

        double duration = DurationSeconds;
        if (duration <= 0.0)
        {
            return 1.0;
        }

        double progress = (timeSeconds - StartSeconds) / duration;
        return progress >= 1.0 ? 1.0 : progress;
    }

    /// <summary>
    /// Текущая интенсивность 0..1 по плавной огибающей (вспышка в начале и конце окна гаснет).
    /// </summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public double IntensityAt(double timeSeconds)
    {
        if (!IsActiveAt(timeSeconds))
        {
            return 0.0;
        }

        double p = Progress01(timeSeconds);
        double rise = SmoothStep(0.0, 0.14, p);
        double fall = SmoothStep(0.0, 0.20, 1.0 - p);
        return Math.Clamp(rise * fall, 0.0, 1.0);
    }

    /// <summary>Текущий азимут с учётом движения по небу, градусы 0..360.</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public double AzimuthAt(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds) || AngularSpeedDegPerSec == 0.0)
        {
            return AzimuthDeg;
        }

        double offset = AngularSpeedDegPerSec * (timeSeconds - StartSeconds);
        double value = (AzimuthDeg + offset) % 360.0;
        return value < 0.0 ? value + 360.0 : value;
    }

    /// <summary>Сколько секунд осталось до конца окна (0, если событие закончилось).</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public double RemainingSeconds(double timeSeconds)
        => double.IsFinite(timeSeconds) ? Math.Max(0.0, EndSeconds - timeSeconds) : 0.0;

    /// <summary>Создаёт снимок события для HUD/сканера на заданный момент.</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public SkyEventSnapshot ToSnapshot(double timeSeconds) => new()
    {
        Id = Id,
        TypeId = TypeId,
        Kind = Kind,
        Category = Category,
        Rarity = Rarity,
        Consequence = Consequence,
        DangerLevel = DangerLevel,
        StartSeconds = StartSeconds,
        EndSeconds = EndSeconds,
        Progress01 = Progress01(timeSeconds),
        Intensity01 = IntensityAt(timeSeconds),
        RemainingSeconds = RemainingSeconds(timeSeconds),
        AzimuthDeg = AzimuthAt(timeSeconds),
        AltitudeDeg = AltitudeDeg,
        Brightness01 = Brightness,
        AngularSpeedDegPerSec = AngularSpeedDegPerSec,
        AngularSizeDeg = AngularSizeDeg,
        Title = Title,
        ScannerCode = ScannerCode,
        ScannerLine = ScannerLine,
        HintText = HintText,
        JournalText = JournalText,
        ShipRole = ShipRole,
        IsActive = IsActiveAt(timeSeconds),
    };

    private static double SmoothStep(double edge0, double edge1, double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }

        double t = Math.Clamp((value - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - (2.0 * t));
    }
}

/// <summary>Плоская проекция события для HUD, сканера и журнала (без ссылок на изменяемое состояние).</summary>
public sealed record SkyEventSnapshot
{
    /// <summary>Стабильный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Идентификатор типа из каталога.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Тип события.</summary>
    public SkyEventKind Kind { get; init; }

    /// <summary>Категория.</summary>
    public SkyEventCategory Category { get; init; }

    /// <summary>Редкость.</summary>
    public SkyEventRarity Rarity { get; init; }

    /// <summary>Тип последствий.</summary>
    public SkyConsequenceKind Consequence { get; init; }

    /// <summary>Уровень опасности 0..3.</summary>
    public int DangerLevel { get; init; }

    /// <summary>Начало окна, игровые секунды.</summary>
    public double StartSeconds { get; init; }

    /// <summary>Конец окна, игровые секунды.</summary>
    public double EndSeconds { get; init; }

    /// <summary>Прогресс 0..1 на момент снимка.</summary>
    public double Progress01 { get; init; }

    /// <summary>Интенсивность 0..1 на момент снимка.</summary>
    public double Intensity01 { get; init; }

    /// <summary>Остаток окна, секунды.</summary>
    public double RemainingSeconds { get; init; }

    /// <summary>Текущий азимут, градусы.</summary>
    public double AzimuthDeg { get; init; }

    /// <summary>Высота над горизонтом, градусы.</summary>
    public double AltitudeDeg { get; init; }

    /// <summary>Яркость 0..1.</summary>
    public double Brightness01 { get; init; }

    /// <summary>Угловая скорость, градусы в секунду.</summary>
    public double AngularSpeedDegPerSec { get; init; }

    /// <summary>Угловой размер, градусы.</summary>
    public double AngularSizeDeg { get; init; }

    /// <summary>Название.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Короткий код сканера.</summary>
    public string ScannerCode { get; init; } = string.Empty;

    /// <summary>Строка сканера.</summary>
    public string ScannerLine { get; init; } = string.Empty;

    /// <summary>Подсказка действия.</summary>
    public string HintText { get; init; } = string.Empty;

    /// <summary>Строка журнала наблюдений.</summary>
    public string JournalText { get; init; } = string.Empty;

    /// <summary>Роль корабля.</summary>
    public SkyEventShipRole? ShipRole { get; init; }

    /// <summary>Активно ли событие на момент снимка.</summary>
    public bool IsActive { get; init; }
}