namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Текстурный слот пресета: имя uniform'а и обязательность.
/// </summary>
/// <param name="Name">Имя uniform'а (<see cref="ShaderPresetUniforms"/>), например <c>base_texture</c>.</param>
/// <param name="Required">
/// <see langword="true"/>, если без текстуры пресет рисовать нельзя (обычно <c>base_texture</c>).
/// </param>
/// <param name="Description">Пояснение для редактора/подсказки.</param>
public sealed record ShaderTextureSlot(string Name, bool Required, string Description)
{
    /// <summary>Проверяет, что имя слота — известный текстурный uniform.</summary>
    /// <returns><see langword="true"/>, если имя допустимо.</returns>
    public bool IsKnownName() => ShaderPresetUniforms.TextureNames.Contains(Name);
}