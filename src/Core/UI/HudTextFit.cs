using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Безопасная ширина для <c>CanvasItem.DrawString</c>: не даёт тексту «сложиться столбиком»,
/// когда расчётная ширина равна нулю или меньше одного символа.
/// </summary>
/// <remarks>
/// <para>
/// В Godot отрицательная ширина означает «без переноса», а вот нулевая или крошечная
/// положительная включает автоперенос по ширине: слово, которое не влезает, разбивается
/// по одной букве на строку. Именно так появлялись вертикальные подписи в HUD, когда ширина
/// считалась как «правый край минус отступы» и на узкой карточке уходила в ноль.
/// </para>
/// <para>
/// Вызывающий код передаёт сюда уже посчитанную ширину, а в <c>DrawString</c> — результат:
/// <see cref="NoWrap"/> для слишком узкого места (текст рисуется в одну строку) либо исходную
/// ширину. Правило чистое и проверяется unit-тестами.
/// </para>
/// </remarks>
public static class HudTextFit
{
    /// <summary>Значение ширины, отключающее автоперенос (как у <c>DrawString</c>).</summary>
    public const float NoWrap = -1f;

    /// <summary>Минимальная ширина одного символа по умолчанию, логические пиксели.</summary>
    public const float MinimumGlyphWidth = 1f;

    /// <summary>
    /// Приводит ширину переноса к безопасному значению.
    /// </summary>
    /// <param name="requestedWidth">Расчётная ширина (может быть нулевой, отрицательной или NaN).</param>
    /// <param name="fontSize">Размер шрифта: ширина меньше одного знака считается невалидной.</param>
    /// <returns>
    /// <see cref="NoWrap"/> для слишком узкой ширины, иначе <paramref name="requestedWidth"/>.
    /// </returns>
    public static float SafeWrapWidth(float requestedWidth, int fontSize)
    {
        float minimum = Math.Max(MinimumGlyphWidth, fontSize);
        if (!float.IsFinite(requestedWidth) || requestedWidth < minimum)
        {
            return NoWrap;
        }

        return requestedWidth;
    }
}