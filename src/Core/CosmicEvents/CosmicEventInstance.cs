using System;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Конкретное случайное космическое событие: тип, адрес, время начала/пика/конца, энергия,
/// наблюдаемость, последствия и тексты.
/// </summary>
/// <remarks>
/// Экземпляр — производная величина: он полностью выводится из <c>(worldSeed, адрес, бакет)</c>
/// и каталога, поэтому в сохранение попадают только часы и журнал, а расписание пересобирается.
/// Времена — целые игровые секунды; фазы и интенсивность вычисляются без обращения к часам
/// реального времени.
/// </remarks>
public sealed record CosmicEventInstance
{
    /// <summary>Стабильный идентификатор экземпляра.</summary>
    public required ulong Id { get; init; }

    /// <summary>Идентификатор типа из <see cref="CosmicEventCatalog"/>.</summary>
    public required string TypeId { get; init; }

    /// <summary>Тип события.</summary>
    public required CosmicEventKind Kind { get; init; }

    /// <summary>Категория.</summary>
    public required CosmicEventCategory Category { get; init; }

    /// <summary>Редкость.</summary>
    public required CosmicEventRarity Rarity { get; init; }

    /// <summary>Пространственный масштаб.</summary>
    public required CosmicEventScale Scale { get; init; }

    /// <summary>Причина.</summary>
    public required CosmicEventCause Cause { get; init; }

    /// <summary>Адрес события в иерархии мира.</summary>
    public required CosmicEventAddress Address { get; init; }

    /// <summary>Секунда начала, игровое время.</summary>
    public required long StartSecond { get; init; }

    /// <summary>Секунда пика, игровое время.</summary>
    public required long PeakSecond { get; init; }

    /// <summary>Секунда конца (не включается), игровое время.</summary>
    public required long EndSecond { get; init; }

    /// <summary>Энергия/масштаб события, 0..1.</summary>
    public required double EnergyMagnitude { get; init; }

    /// <summary>Наблюдаемость события.</summary>
    public required CosmicEventObservability Observability { get; init; }

    /// <summary>Контракты последствий.</summary>
    public required CosmicEventConsequenceKind Consequences { get; init; }

    /// <summary>Уровень опасности 0..5.</summary>
    public required int DangerLevel { get; init; }

    /// <summary>Сид экземпляра (для последствий и представления).</summary>
    public required ulong Seed { get; init; }

    /// <summary>Название события.</summary>
    public required string Title { get; init; }

    /// <summary>Короткий код сканера.</summary>
    public required string ScannerCode { get; init; }

    /// <summary>Строка сканера.</summary>
    public required string ScannerLine { get; init; }

    /// <summary>Строка журнала.</summary>
    public required string JournalText { get; init; }

    /// <summary>Подсказка игроку.</summary>
    public required string HintText { get; init; }

    /// <summary>Длительность события, игровые секунды.</summary>
    public long DurationSeconds => EndSecond - StartSecond;

    /// <summary>Активно ли событие в указанный момент (начало включительно, конец — нет).</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public bool IsActiveAt(long timeSecond) => timeSecond >= StartSecond && timeSecond < EndSecond;

    /// <summary>Закончилось ли событие к указанному моменту.</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public bool HasEndedAt(long timeSecond) => timeSecond >= EndSecond;

    /// <summary>Фаза события в указанный момент.</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public CosmicEventPhase PhaseAt(long timeSecond)
    {
        if (timeSecond < StartSecond)
        {
            return CosmicEventPhase.Awaiting;
        }

        if (timeSecond < PeakSecond)
        {
            return CosmicEventPhase.BuildUp;
        }

        long peakWindow = PeakWindowSeconds;
        if (timeSecond < PeakSecond + peakWindow)
        {
            return CosmicEventPhase.Peak;
        }

        return timeSecond < EndSecond ? CosmicEventPhase.Decay : CosmicEventPhase.Aftermath;
    }

    /// <summary>Интенсивность 0..1 в указанный момент: рост к пику, спад к концу.</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public double Intensity01(long timeSecond)
    {
        if (timeSecond < StartSecond || timeSecond >= EndSecond)
        {
            return 0.0;
        }

        if (PeakSecond <= StartSecond)
        {
            return 1.0;
        }

        if (timeSecond <= PeakSecond)
        {
            return (timeSecond - StartSecond) / (double)(PeakSecond - StartSecond);
        }

        long tail = EndSecond - PeakSecond;
        if (tail <= 0)
        {
            return 1.0;
        }

        double value = 1.0 - ((timeSecond - PeakSecond) / (double)tail);
        return Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>Сколько секунд осталось до конца события (0, если закончилось).</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public long RemainingSeconds(long timeSecond)
        => timeSecond >= EndSecond ? 0L : Math.Max(0L, EndSecond - timeSecond);

    /// <summary>Проверяет инварианты экземпляра; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentException">Если строки/адрес/время некорректны.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числовые поля вне диапазона.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(TypeId) || string.IsNullOrWhiteSpace(Title))
        {
            throw new ArgumentException("Тип и название события обязательны.", nameof(TypeId));
        }

        ArgumentNullException.ThrowIfNull(Address);
        if (StartSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(StartSecond), StartSecond, "Начало события не может быть отрицательным.");
        }

        if (PeakSecond < StartSecond || EndSecond <= PeakSecond)
        {
            throw new ArgumentOutOfRangeException(nameof(PeakSecond), PeakSecond, "Время пика/конца нарушает порядок start ≤ peak < end.");
        }

        if (!double.IsFinite(EnergyMagnitude) || EnergyMagnitude is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(EnergyMagnitude), EnergyMagnitude, "Энергия должна быть 0..1.");
        }

        if (Observability == CosmicEventObservability.None)
        {
            throw new ArgumentException("Событие должно иметь хотя бы один канал наблюдаемости.", nameof(Observability));
        }

        if (Consequences == CosmicEventConsequenceKind.None)
        {
            throw new ArgumentException("Событие должно иметь последствия.", nameof(Consequences));
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }
    }

    /// <summary>Ширина фазы пика, игровые секунды (не меньше 1).</summary>
    private long PeakWindowSeconds
        => Math.Max(1L, (EndSecond - PeakSecond) / 3L);
}
