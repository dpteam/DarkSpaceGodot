using DarkSpace.Core.Input;
using Godot;

namespace DarkSpace.UI.Input;

/// <summary>
/// Единый перевод движения мыши в дельту обзора для всех игровых камер
/// (полёт, поверхность, хаб, интерьер корабля, фоторежим).
/// </summary>
/// <remarks>
/// Оборачивает чистый <see cref="PointerLook"/>: берёт <c>screen_relative</c> (не зависит от
/// content scale/stretch) и только при его отсутствии откатывается на <c>relative</c>.
/// Так чувствительность обзора одинакова при 1:1, 2× и «растянутом» окне.
/// </remarks>
public static class MouseLookMotion
{
    /// <summary>Возвращает дельту обзора из события движения мыши.</summary>
    /// <param name="motion">Событие движения мыши (не <see langword="null"/>).</param>
    /// <returns>Смещение в пикселях экрана; нулевое для пустого/некорректного события.</returns>
    public static Vector2 Delta(InputEventMouseMotion motion)
    {
        ArgumentNullException.ThrowIfNull(motion);
        PointerDelta delta = PointerLook.Resolve(
            motion.Relative.X,
            motion.Relative.Y,
            motion.ScreenRelative.X,
            motion.ScreenRelative.Y);
        return new Vector2(delta.X, delta.Y);
    }
}