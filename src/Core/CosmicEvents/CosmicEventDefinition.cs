using System;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Неизменяемое описание типа случайного космического события: где бывает, как часто, как долго,
/// насколько масштабно, что видно и какие последствия оставляет.
/// </summary>
/// <remarks>
/// <para>
/// Описания создаются только каталогом <see cref="CosmicEventCatalog"/> и проверяются методом
/// <see cref="Validate"/>. Все числовые поля — детерминированные подсказки для планировщика,
/// наблюдаемости и будущей интеграции; они не входят в <c>SimulationSnapshot</c>, не меняют
/// digest/golden и не влияют на экономику до отдельной фазы интеграции.
/// </para>
/// <para>
/// Длительности задаются в игровых секундах. Частота определяется <see cref="Weight"/> и
/// редкостью: планировщик выбирает тип взвешенно, поэтому больший вес встречается чаще.
/// </para>
/// </remarks>
public sealed record CosmicEventDefinition
{
    /// <summary>Минимальная допустимая длительность события, игровые секунды.</summary>
    public const long MinAllowedDurationSeconds = 30L;

    /// <summary>Максимальная допустимая длительность события, игровые секунды (365 суток).</summary>
    public const long MaxAllowedDurationSeconds = 31_536_000L;

    /// <summary>Стабильный машиночитаемый идентификатор (например, <c>black-hole-merger</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Конкретный тип события.</summary>
    public required CosmicEventKind Kind { get; init; }

    /// <summary>Название на русском для HUD, журнала и новостей.</summary>
    public required string Title { get; init; }

    /// <summary>Категория события.</summary>
    public required CosmicEventCategory Category { get; init; }

    /// <summary>Редкость.</summary>
    public required CosmicEventRarity Rarity { get; init; }

    /// <summary>Базовый вес во взвешенном выборе, 1..100.</summary>
    public required int Weight { get; init; }

    /// <summary>Минимальная длительность, игровые секунды.</summary>
    public required long MinDurationSeconds { get; init; }

    /// <summary>Максимальная длительность, игровые секунды.</summary>
    public required long MaxDurationSeconds { get; init; }

    /// <summary>Доля длительности до пика, 0.05..0.95.</summary>
    public double PeakFraction { get; init; } = 0.35;

    /// <summary>Минимальная энергия/масштаб события, 0..1.</summary>
    public double MinEnergy { get; init; } = 0.2;

    /// <summary>Максимальная энергия/масштаб события, 0..1.</summary>
    public double MaxEnergy { get; init; } = 0.8;

    /// <summary>Пространственный масштаб события.</summary>
    public CosmicEventScale Scale { get; init; } = CosmicEventScale.System;

    /// <summary>Самый глубокий уровень адреса, к которому привязано событие.</summary>
    public CosmicEventAddressLevel AddressLevel { get; init; } = CosmicEventAddressLevel.System;

    /// <summary>Каналы наблюдаемости.</summary>
    public CosmicEventObservability Observability { get; init; } = CosmicEventObservability.All;

    /// <summary>Виды последствий.</summary>
    public CosmicEventConsequenceKind Consequences { get; init; } = CosmicEventConsequenceKind.DangerZone;

    /// <summary>Какие данные мира нужны событию.</summary>
    public CosmicEventDataRequirement RequiredData { get; init; } = CosmicEventDataRequirement.None;

    /// <summary>Причина события.</summary>
    public CosmicEventCause Cause { get; init; } = CosmicEventCause.Natural;

    /// <summary>Уровень опасности 0..5.</summary>
    public int DangerLevel { get; init; }

    /// <summary>Короткий код сканера/HUD.</summary>
    public required string ScannerCode { get; init; }

    /// <summary>Строка сканера: что видит пилот.</summary>
    public required string ScannerLine { get; init; }

    /// <summary>Строка журнала: что произошло и где.</summary>
    public required string JournalText { get; init; }

    /// <summary>Подсказка игроку: что делать или чего избегать.</summary>
    public required string HintText { get; init; }

    /// <summary>Проверяет инварианты описания; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentException">Если строки пусты или нарушена логика флагов.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числовые поля вне диапазона.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > 64)
        {
            throw new ArgumentException("Идентификатор события не может быть пустым или длиннее 64 символов.", nameof(Id));
        }

        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(ScannerCode))
        {
            throw new ArgumentException("Название и код сканера события обязательны.", nameof(Title));
        }

        if (string.IsNullOrWhiteSpace(ScannerLine)
            || string.IsNullOrWhiteSpace(JournalText)
            || string.IsNullOrWhiteSpace(HintText))
        {
            throw new ArgumentException("Тексты сканера, журнала и подсказки обязательны.", nameof(ScannerLine));
        }

        if (!Enum.IsDefined(typeof(CosmicEventKind), Kind)
            || !Enum.IsDefined(typeof(CosmicEventCategory), Category)
            || !Enum.IsDefined(typeof(CosmicEventRarity), Rarity)
            || !Enum.IsDefined(typeof(CosmicEventScale), Scale)
            || !Enum.IsDefined(typeof(CosmicEventAddressLevel), AddressLevel)
            || !Enum.IsDefined(typeof(CosmicEventCause), Cause))
        {
            throw new ArgumentException("Неизвестное значение enum в описании события.", nameof(Kind));
        }

        if (Weight is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(Weight), Weight, "Вес события должен быть 1..100.");
        }

        if (MinDurationSeconds < MinAllowedDurationSeconds
            || MaxDurationSeconds > MaxAllowedDurationSeconds
            || MaxDurationSeconds < MinDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MinDurationSeconds),
                MinDurationSeconds,
                $"Длительность должна быть {MinAllowedDurationSeconds}.."
                + $"{MaxAllowedDurationSeconds} с и max ≥ min.");
        }

        if (!double.IsFinite(PeakFraction) || PeakFraction is < 0.05 or > 0.95)
        {
            throw new ArgumentOutOfRangeException(nameof(PeakFraction), PeakFraction, "Доля до пика должна быть 0.05..0.95.");
        }

        if (!double.IsFinite(MinEnergy) || !double.IsFinite(MaxEnergy)
            || MinEnergy < 0.0 || MaxEnergy > 1.0 || MaxEnergy < MinEnergy)
        {
            throw new ArgumentOutOfRangeException(nameof(MinEnergy), MinEnergy, "Энергия должна быть 0..1 и max ≥ min.");
        }

        if (Observability == CosmicEventObservability.None)
        {
            throw new ArgumentException("Событие должно иметь хотя бы один канал наблюдаемости.", nameof(Observability));
        }

        if (Consequences == CosmicEventConsequenceKind.None)
        {
            throw new ArgumentException("У события должны быть последствия (пусть и минимальные).", nameof(Consequences));
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }
    }
}
