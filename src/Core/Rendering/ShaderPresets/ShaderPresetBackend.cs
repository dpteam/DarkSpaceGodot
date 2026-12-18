namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Чем рисовать пресет: встроенным материалом Godot или нашим шейдером.
/// </summary>
public enum ShaderPresetBackend
{
    /// <summary>
    /// Встроенный <c>StandardMaterial3D</c>/<c>BaseMaterial3D</c>: дешевле и достаточно для
    /// базовых/прозрачных/цветных пресетов на LowSpec.
    /// </summary>
    Standard = 0,

    /// <summary>
    /// <c>ShaderMaterial</c> с нашим PS1-шейдером из <c>res://assets/shaders/materials/</c>:
    /// нужен там, где есть слои, UV-тайлинг или вершинное смещение.
    /// </summary>
    Shader = 1,

    /// <summary>Материал не создаётся: объект не рисуется (Serious Invisible).</summary>
    None = 2,
}