namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Условия алхимического опыта: температура, давление, катализатор, энергия и чистота реагентов.
/// </summary>
/// <remarks>
/// Значения клампятся в <see cref="Clamped"/>: NaN температуры/давления заменяется стандартным
/// значением, бесконечности прижимаются к границам <see cref="AlchemyLimits"/>. Катализатор
/// сравнивается по точному совпадению идентификатора без учёта регистра.
/// </remarks>
public sealed record AlchemyEnvironment
{
    /// <summary>Нейтральное окружение: 298.15 К, 101.325 кПа, энергия и чистота 0.5, без катализатора.</summary>
    public static AlchemyEnvironment Neutral { get; } = new();

    /// <summary>Температура, К.</summary>
    public double TemperatureK { get; init; } = AlchemyLimits.StandardTemperatureK;

    /// <summary>Давление, кПа.</summary>
    public double PressureKPa { get; init; } = AlchemyLimits.StandardPressureKPa;

    /// <summary>Доступная энергия опыта 0..1.</summary>
    public double Energy01 { get; init; } = 0.5;

    /// <summary>Чистота реагентов 0..1.</summary>
    public double Purity01 { get; init; } = 0.5;

    /// <summary>Идентификатор катализатора; <see langword="null"/> — катализатора нет.</summary>
    public string? CatalystId { get; init; }

    /// <summary>Возвращает копию окружения с приведёнными к допустимым диапазонам значениями.</summary>
    public AlchemyEnvironment Clamped()
        => this with
        {
            TemperatureK = AlchemyLimits.ClampTemperature(TemperatureK),
            PressureKPa = AlchemyLimits.ClampPressure(PressureKPa),
            Energy01 = AlchemyLimits.Clamp01(Energy01),
            Purity01 = AlchemyLimits.Clamp01(Purity01),
            CatalystId = NormalizeCatalyst(CatalystId),
        };

    /// <summary>Возвращает копию окружения с заданным катализатором.</summary>
    /// <param name="catalystId">Идентификатор катализатора; пустая строка означает отсутствие.</param>
    public AlchemyEnvironment WithCatalyst(string? catalystId)
        => this with { CatalystId = NormalizeCatalyst(catalystId) };

    /// <summary>Совпадает ли катализатор окружения с требуемым (без учёта регистра).</summary>
    /// <param name="requiredCatalystId">Требуемый катализатор; <see langword="null"/> — не требуется.</param>
    public bool MatchesCatalyst(string? requiredCatalystId)
    {
        string? required = NormalizeCatalyst(requiredCatalystId);
        if (required is null)
        {
            return true;
        }

        string? actual = NormalizeCatalyst(CatalystId);
        return actual is not null
            && string.Equals(actual, required, System.StringComparison.OrdinalIgnoreCase);
    }

    private static string? NormalizeCatalyst(string? catalystId)
        => string.IsNullOrWhiteSpace(catalystId) ? null : catalystId.Trim();
}