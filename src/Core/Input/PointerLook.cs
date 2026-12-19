using System;

namespace DarkSpace.Core.Input;

/// <summary>
/// Смещение указателя для обзора камеры в пикселях (без зависимости от Godot).
/// </summary>
/// <param name="X">Смещение по горизонтали, px (положительное — вправо).</param>
/// <param name="Y">Смещение по вертикали, px (положительное — вниз).</param>
public readonly record struct PointerDelta(float X, float Y)
{
    /// <summary>Квадрат длины смещения (для сравнения с порогом без корня).</summary>
    public float LengthSquared => (X * X) + (Y * Y);
}

/// <summary>
/// Выбор «правильной» дельты мыши для обзора: <c>screen_relative</c> вместо <c>relative</c>.
/// </summary>
/// <remarks>
/// <para>
/// В Godot <c>InputEventMouseMotion.Relative</c> масштабируется на content scale (stretch mode),
/// поэтому чувствительность обзора зависела от размера окна: при целочисленном растяжении 2×
/// мышь двигала камеру вдвое медленнее, а округление до логических пикселей давало рваный шаг.
/// <c>screen_relative</c> — не масштабированные пиксели экрана; именно его документация движка
/// рекомендует для захваченной мыши (<c>Input.MouseMode.Captured</c>) независимо от stretch.
/// </para>
/// <para>
/// Синтетические события и старые платформы могут не заполнять <c>screen_relative</c>; тогда
/// используется <c>relative</c>, чтобы обзор не пропадал совсем. Не-конечные значения (NaN/∞)
/// отбрасываются: иначе один сбойный кадр отравил бы накопленную дельту.
/// </para>
/// </remarks>
public static class PointerLook
{
    /// <summary>Минимальное движение, которое считается реальным (px).</summary>
    public const float Epsilon = 1e-4f;

    /// <summary>
    /// Возвращает дельту обзора: приоритет у <paramref name="screenRelativeX"/>/<paramref name="screenRelativeY"/>,
    /// иначе — у <paramref name="relativeX"/>/<paramref name="relativeY"/>.
    /// </summary>
    /// <param name="relativeX">Масштабированное content scale смещение по X (<c>relative.x</c>).</param>
    /// <param name="relativeY">Масштабированное content scale смещение по Y (<c>relative.y</c>).</param>
    /// <param name="screenRelativeX">Немасштабированное смещение по X (<c>screen_relative.x</c>).</param>
    /// <param name="screenRelativeY">Немасштабированное смещение по Y (<c>screen_relative.y</c>).</param>
    /// <returns>Выбранная дельта; нулевая, если обе пары непригодны.</returns>
    public static PointerDelta Resolve(
        float relativeX,
        float relativeY,
        float screenRelativeX,
        float screenRelativeY)
    {
        if (HasMotion(screenRelativeX, screenRelativeY))
        {
            return new PointerDelta(screenRelativeX, screenRelativeY);
        }

        if (HasMotion(relativeX, relativeY))
        {
            return new PointerDelta(relativeX, relativeY);
        }

        return default;
    }

    private static bool HasMotion(float x, float y)
        => float.IsFinite(x)
            && float.IsFinite(y)
            && (Math.Abs(x) > Epsilon || Math.Abs(y) > Epsilon);
}