namespace DarkSpace.Core.Exotic;

/// <summary>
/// Неизменяемое описание экзотического объекта из каталога.
/// </summary>
/// <remarks>
/// Определение не содержит состояния мира и позиции: оно задаёт массу, радиус, параметры,
/// визуальные подсказки, опасность и редкость. Позиция во времени задаётся отдельно
/// <see cref="ExoticObjectInstance"/>, а чистые расчёты — <see cref="ExoticPhysics"/>.
/// Для чёрной дыры <see cref="RadiusAu"/> равен радиусу горизонта Шварцшильда.
/// </remarks>
public sealed record ExoticObjectDefinition
{
    /// <summary>Стабильный ASCII-идентификатор типа для сейва и сети.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое имя объекта.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Краткое лорное/физическое описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Тип экзотического объекта.</summary>
    public ExoticObjectKind Kind { get; init; }

    /// <summary>Редкость объекта.</summary>
    public ExoticRarity Rarity { get; init; }

    /// <summary>Базовая опасность объекта (без учёта расстояния до корабля).</summary>
    public ExoticHazardLevel Danger { get; init; }

    /// <summary>Масса объекта в массах Солнца.</summary>
    public double MassSolar { get; init; }

    /// <summary>Радиус объекта в AU (для чёрной дыры — радиус Шварцшильда).</summary>
    public double RadiusAu { get; init; }

    /// <summary>Дополнительные параметры вращения, излучения, диска, ветра, вспышек и атмосферы.</summary>
    public ExoticParameters Parameters { get; init; } = new();

    /// <summary>Цветовые и визуальные подсказки-данные для будущего слоя представления.</summary>
    public ExoticVisualHints Visual { get; init; } = ExoticVisualHints.Default;

    /// <summary>Является ли объект компактным остатком (чёрная дыра, пульсар, магнетар, кварковая звезда).</summary>
    public bool IsCompactObject => Kind is ExoticObjectKind.BlackHole
        or ExoticObjectKind.Pulsar
        or ExoticObjectKind.Magnetar
        or ExoticObjectKind.QuarkStar;

    /// <summary>Вращается ли объект (задан положительный период вращения).</summary>
    public bool IsRotating => Parameters.SpinPeriodGameSeconds > 0.0;

    /// <summary>Есть ли у объекта протяжённая атмосфера (газовый гигант с заданной атмосферой).</summary>
    public bool HasAtmosphere => Kind == ExoticObjectKind.GasGiant
        && Parameters.AtmosphereTopRadiusFactor > 1.0
        && Parameters.AtmosphereScaleHeightKm > 0.0;
}
