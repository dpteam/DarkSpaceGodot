using DarkSpace.Core.Lighting;

namespace DarkSpace.Core.Visuals;

/// <summary>
/// Одна звёздная оболочка неба: слой глубины с собственной частотой решётки направлений,
/// плотностью, размером/яркостью точек и средней цветовой температурой.
/// </summary>
/// <remarks>
/// <para>
/// Значения — «сырьё» для юниформ <c>space_sky.gdshader</c> (векторы <c>star_layer_*</c>);
/// правил симуляции здесь нет. <see cref="Density"/> — вероятность звезды в ячейке решётки при
/// опорной плотности <see cref="StarfieldPlan.ReferenceDensity"/>; шейдер умножает её на
/// <c>star_density</c>, поэтому пользовательская настройка «плотность звёзд» работает как раньше.
/// </para>
/// <para>
/// Оболочки упорядочены от ближней (крупные яркие звёзды, сильнее параллакс) к дальней
/// (мелкие тусклые, почти без смещения): это даёт ощущение глубины вместо плоского «поля точек».
/// </para>
/// </remarks>
/// <param name="Density">Вероятность звезды в ячейке решётки при опорной плотности.</param>
/// <param name="CellCount">Частота решётки направлений (ячеек на единичный вектор).</param>
/// <param name="SizeScale">Множитель радиуса точки звезды.</param>
/// <param name="Brightness">Множитель яркости слоя.</param>
/// <param name="TemperatureK">Средняя цветовая температура слоя, К.</param>
/// <param name="ParallaxWeight">Вес параллакса (0..1): насколько слой смещается против движения.</param>
public readonly record struct StarfieldLayer(
    float Density,
    float CellCount,
    float SizeScale,
    float Brightness,
    double TemperatureK,
    float ParallaxWeight)
{
    /// <summary>Есть ли у слоя звёзды (нулевая плотность — слой, отключённый на LowSpec).</summary>
    public bool HasStars => Density > 0.0f && CellCount > 0.0f;

    /// <summary>
    /// Диапазон температур звёзд слоя, К: <c>0.55·T</c> (красные M-карлики) …
    /// <c>2.20·T</c> (голубые B-звёзды). Формула зеркалится в <c>space_sky.gdshader</c>.
    /// </summary>
    public (double MinK, double MaxK) TemperatureRange =>
        (StarfieldPlan.TemperatureLowFactor * TemperatureK, StarfieldPlan.TemperatureHighFactor * TemperatureK);

    /// <summary>Цвет слоя — чёрное тело средней температуры (линейный RGB).</summary>
    public LightingRgb Color => LightingRgb.FromBlackbodyKelvin(TemperatureK);
}
