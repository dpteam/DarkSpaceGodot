using System;

namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Цветовой слот пресета (тинт/эмиссия) со значением по умолчанию.
/// </summary>
/// <remarks>
/// Компоненты хранятся в линейном 0…<see cref="ShaderPresetLimits.ColorMax"/>: эмиссия вправе
/// быть ярче единицы, чтобы пережить overbright без отдельного uniform'а.
/// </remarks>
/// <param name="Name">Имя uniform'а, например <c>base_color</c>.</param>
/// <param name="R">Красный компонент.</param>
/// <param name="G">Зелёный компонент.</param>
/// <param name="B">Синий компонент.</param>
/// <param name="A">Альфа.</param>
/// <param name="Description">Пояснение для редактора/подсказки.</param>
public sealed record ShaderColorSlot(string Name, float R, float G, float B, float A, string Description)
{
    /// <summary>
    /// Создаёт непрозрачный белый слот (тинт по умолчанию).
    /// </summary>
    /// <param name="name">Имя uniform'а.</param>
    /// <param name="description">Пояснение для редактора/подсказки.</param>
    /// <returns>Слот с цветом (1, 1, 1, 1).</returns>
    public static ShaderColorSlot White(string name, string description) => new(name, 1f, 1f, 1f, 1f, description);

    /// <summary>Проверяет, что имя слота — известный цветовой uniform.</summary>
    /// <returns><see langword="true"/>, если имя допустимо.</returns>
    public bool IsKnownName() => ShaderPresetUniforms.ColorNames.Contains(Name);

    /// <summary>Проверяет, что все компоненты конечны и лежат в 0…<see cref="ShaderPresetLimits.ColorMax"/>.</summary>
    /// <returns><see langword="true"/>, если цвет корректен.</returns>
    public bool IsInRange()
    {
        return float.IsFinite(R) && float.IsFinite(G) && float.IsFinite(B) && float.IsFinite(A)
            && InRange(R) && InRange(G) && InRange(B) && InRange(A);
    }

    /// <summary>Зажимает компоненты в допустимый диапазон (терпимый импорт).</summary>
    /// <returns>Новый слот с безопасными значениями.</returns>
    public ShaderColorSlot Clamped()
    {
        return this with
        {
            R = Clamp(R),
            G = Clamp(G),
            B = Clamp(B),
            A = Clamp(A),
        };
    }

    private static bool InRange(float value) => value >= 0f && value <= ShaderPresetLimits.ColorMax;

    private static float Clamp(float value)
    {
        return float.IsFinite(value) ? Math.Clamp(value, 0f, ShaderPresetLimits.ColorMax) : 0f;
    }
}