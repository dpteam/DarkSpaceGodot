using SysMath = System.Math;

namespace DarkSpace.Core.MathCore;

/// <summary>
/// Описание именованного коэффициента: значение, допустимый диапазон и область применения.
/// </summary>
/// <param name="Id">Стабильный идентификатор (kebab-case).</param>
/// <param name="Name">Русское название.</param>
/// <param name="Value">Вычисленное эталонное значение.</param>
/// <param name="Min">Минимальное допустимое значение после домножения/смещения.</param>
/// <param name="Max">Максимальное допустимое значение после домножения/смещения.</param>
/// <param name="Domain">Область применения.</param>
/// <param name="Tags">Теги каталога констант.</param>
/// <param name="Formula">Формула или происхождение коэффициента.</param>
/// <param name="Usage">Краткое назначение в генерации/звуке/интерфейсе.</param>
public sealed record MathCoefficientDefinition(
    string Id,
    string Name,
    double Value,
    double Min,
    double Max,
    MathCoefficientDomain Domain,
    MathConstantTag Tags,
    string Formula,
    string Usage)
{
    /// <summary>Эталонное значение, ограниченное допустимым диапазоном.</summary>
    public double ClampedValue => MathRanges.Clamp(Value, Min, Max);

    /// <summary>Проверяет, попадает ли значение в допустимый диапазон.</summary>
    /// <param name="value">Проверяемое значение.</param>
    /// <returns><see langword="true"/>, если значение конечное и лежит в [Min; Max].</returns>
    public bool Contains(double value)
    {
        if (!double.IsFinite(value))
        {
            return false;
        }

        double lower = SysMath.Min(Min, Max);
        double upper = SysMath.Max(Min, Max);
        return value >= lower && value <= upper;
    }
}