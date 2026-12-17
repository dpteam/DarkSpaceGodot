namespace DarkSpace.Core.MathCore;

/// <summary>
/// Пропорции и безопасные отношения для процедурной генерации.
/// </summary>
/// <remarks>
/// Методы используют только базовые операции IEEE 754 и <see cref="MathRanges"/>; результаты
/// воспроизводимы на всех платформах при одинаковых входных данных. Для выбора веток генерации
/// по сиду используйте <see cref="MathSeedMixer"/>, а не эти отношения.
/// </remarks>
public static class MathRatio
{
    /// <summary>Возвращает большую часть золотого деления: total / φ.</summary>
    /// <param name="total">Целое.</param>
    /// <returns>Большая часть (≈ 0.618·total).</returns>
    public static double GoldenMajor(double total)
    {
        if (!double.IsFinite(total))
        {
            return 0.0;
        }

        return total / MathConstants.Phi;
    }

    /// <summary>Возвращает меньшую часть золотого деления: total − total/φ.</summary>
    /// <param name="total">Целое.</param>
    /// <returns>Меньшая часть (≈ 0.382·total).</returns>
    public static double GoldenMinor(double total)
    {
        if (!double.IsFinite(total))
        {
            return 0.0;
        }

        return total - GoldenMajor(total);
    }

    /// <summary>Делит одно значение на другое с безопасным значением при нуле/нефинитном входе.</summary>
    /// <param name="numerator">Числитель.</param>
    /// <param name="denominator">Знаменатель.</param>
    /// <param name="fallback">Значение при ошибке.</param>
    /// <returns>Частное или <paramref name="fallback"/>.</returns>
    public static double SafeRatio(double numerator, double denominator, double fallback = 0.0)
        => MathRanges.SafeDivide(numerator, denominator, fallback);

    /// <summary>Нормирует значение в [0; 1] по диапазону.</summary>
    /// <param name="value">Значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    /// <param name="fallback">Значение при вырожденном диапазоне.</param>
    /// <returns>Доля 0..1.</returns>
    public static double Normalize01(double value, double min, double max, double fallback = 0.0)
        => MathRanges.InverseLerp(value, min, max, fallback);

    /// <summary>Переводит долю [0; 1] в значение диапазона.</summary>
    /// <param name="t">Доля 0..1.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    /// <returns>Значение в диапазоне.</returns>
    public static double Denormalize(double t, double min, double max)
        => MathRanges.Lerp(min, max, MathRanges.Clamp01(t));

    /// <summary>Масштабирует значение и ограничивает результат диапазоном.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="factor">Множитель.</param>
    /// <param name="min">Нижняя граница результата.</param>
    /// <param name="max">Верхняя граница результата.</param>
    /// <returns>Ограниченное произведение.</returns>
    public static double ScaleClamped(double value, double factor, double min, double max)
        => MathRanges.ClampFinite(value * factor, min, max, MathRanges.ClampFinite(value, min, max, min));

    /// <summary>Берёт долю от целого с ограничением результата.</summary>
    /// <param name="total">Целое.</param>
    /// <param name="fraction">Доля (может быть больше 1).</param>
    /// <param name="min">Нижняя граница результата.</param>
    /// <param name="max">Верхняя граница результата.</param>
    /// <returns>Ограниченная доля.</returns>
    public static double FractionClamped(double total, double fraction, double min, double max)
        => MathRanges.ClampFinite(total * fraction, min, max, min);

    /// <summary>Детерминированно смешивает два значения с заданной долей.</summary>
    /// <param name="a">Первое значение.</param>
    /// <param name="b">Второе значение.</param>
    /// <param name="t">Доля 0..1 (клампится).</param>
    /// <returns>Смешанное значение.</returns>
    public static double Blend(double a, double b, double t)
    {
        if (!double.IsFinite(a) || !double.IsFinite(b))
        {
            return 0.0;
        }

        return MathRanges.Lerp(a, b, MathRanges.Clamp01(t));
    }
}