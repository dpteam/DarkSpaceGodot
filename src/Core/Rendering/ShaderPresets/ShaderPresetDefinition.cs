using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Чистое (без Godot) описание пресета материала: слоты, флаги и правила отрисовки.
/// </summary>
/// <remarks>
/// <para>
/// Определение — это данные, а не материал. Godot-слой (<c>MaterialPresets</c>) читает его и
/// собирает <c>StandardMaterial3D</c> либо <c>ShaderMaterial</c>; ядро остаётся тестируемым без
/// запуска движка.
/// </para>
/// <para>
/// Списки слотов считаются неизменяемыми: каталог отдаёт массивы, а не коллекции, которые кто-то
/// может менять на ходу.
/// </para>
/// </remarks>
/// <param name="Id">Идентификатор пресета.</param>
/// <param name="Key">Стабильный ключ для JSON/UI (camelCase), например <c>baseTransparent</c>.</param>
/// <param name="DisplayName">Название на русском для редактора и HUD.</param>
/// <param name="Description">Короткое описание семантики (что рисует и как смешивается).</param>
/// <param name="Backend">Чем рисовать: встроенный материал, наш шейдер или ничего.</param>
/// <param name="ShaderFile">
/// Имя файла шейдера без пути и расширения (<c>lava_displace</c>) для <see cref="ShaderPresetBackend.Shader"/>;
/// <see langword="null"/> для остальных.
/// </param>
/// <param name="AlphaMode">Режим прозрачности.</param>
/// <param name="Cull">Отсечение граней.</param>
/// <param name="DepthWrite">Писать ли глубину (прозрачные и аддитивные слои — нет).</param>
/// <param name="DoubleSided">Рисовать обе стороны (рантайм-флаг <c>double_sided</c>).</param>
/// <param name="FullBright">Не считать свет (unshaded, <c>full_bright</c>).</param>
/// <param name="Overbright">Множитель переяркости, 1…2.</param>
/// <param name="TextureSlots">Текстурные слоты пресета.</param>
/// <param name="ColorSlots">Цветовые слоты с дефолтными значениями.</param>
/// <param name="FloatSlots">Числовые слоты с диапазонами.</param>
public sealed record ShaderPresetDefinition(
    ShaderPresetId Id,
    string Key,
    string DisplayName,
    string Description,
    ShaderPresetBackend Backend,
    string? ShaderFile,
    ShaderAlphaMode AlphaMode,
    ShaderCullMode Cull,
    bool DepthWrite,
    bool DoubleSided,
    bool FullBright,
    float Overbright,
    IReadOnlyList<ShaderTextureSlot> TextureSlots,
    IReadOnlyList<ShaderColorSlot> ColorSlots,
    IReadOnlyList<ShaderFloatSlot> FloatSlots)
{
    /// <summary>Рисуется ли пресет вообще.</summary>
    public bool IsRenderable => Backend != ShaderPresetBackend.None && AlphaMode != ShaderAlphaMode.None;

    /// <summary>Собирается ли пресет на нашем шейдере.</summary>
    public bool UsesShader => Backend == ShaderPresetBackend.Shader;

    /// <summary>Ищет текстурный слот по имени uniform'а.</summary>
    /// <param name="name">Имя uniform'а, например <c>base_texture</c>.</param>
    /// <returns>Слот или <see langword="null"/>.</returns>
    public ShaderTextureSlot? FindTextureSlot(string? name)
    {
        string? normalized = NormalizeName(name);
        if (normalized is null)
        {
            return null;
        }

        foreach (ShaderTextureSlot slot in TextureSlots)
        {
            if (string.Equals(slot.Name, normalized, StringComparison.Ordinal))
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>Ищет цветовой слот по имени uniform'а.</summary>
    /// <param name="name">Имя uniform'а, например <c>base_color</c>.</param>
    /// <returns>Слот или <see langword="null"/>.</returns>
    public ShaderColorSlot? FindColorSlot(string? name)
    {
        string? normalized = NormalizeName(name);
        if (normalized is null)
        {
            return null;
        }

        foreach (ShaderColorSlot slot in ColorSlots)
        {
            if (string.Equals(slot.Name, normalized, StringComparison.Ordinal))
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>Ищет числовой слот по имени uniform'а.</summary>
    /// <param name="name">Имя uniform'а, например <c>amplitude</c>.</param>
    /// <returns>Слот или <see langword="null"/>.</returns>
    public ShaderFloatSlot? FindFloatSlot(string? name)
    {
        string? normalized = NormalizeName(name);
        if (normalized is null)
        {
            return null;
        }

        foreach (ShaderFloatSlot slot in FloatSlots)
        {
            if (string.Equals(slot.Name, normalized, StringComparison.Ordinal))
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>Перечисляет обязательные текстуры пресета.</summary>
    /// <returns>Имена обязательных слотов.</returns>
    public IReadOnlyList<string> RequiredTextureNames()
    {
        var names = new List<string>(TextureSlots.Count);
        foreach (ShaderTextureSlot slot in TextureSlots)
        {
            if (slot.Required)
            {
                names.Add(slot.Name);
            }
        }

        return names;
    }

    private static string? NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return name.Trim();
    }
}