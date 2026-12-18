using Godot;

namespace DarkSpace.UI.Rendering;

/// <summary>
/// Пресеты Add/Add DS/Color/Invisible/Translucent в духе Serious Engine.
/// </summary>
/// <remarks>
/// <para>
/// Семейство отвечает за «светящееся» и «невидимое»: аддитивные блики и лазеры,
/// плоский цвет маркеров, служебные узлы без отрисовки и полупрозрачные слои.
/// Все материалы — <see cref="ShaderMaterial"/> с PS1-шейдерами из
/// <c>res://assets/shaders/materials/</c>, чтобы одинаково вести себя в
/// Compatibility/ANGLE на LowSpec и на обычном рендере.
/// </para>
/// <para>
/// Методы не зависят от состояния сцены и не используют случайность: материалы
/// детерминированы и могут собираться при стриминге бесшовного мира.
/// </para>
/// </remarks>
public static partial class MaterialPresets
{
    /// <summary>Создаёт аддитивный материал (Add): свечение поверх сцены без записи глубины.</summary>
    /// <param name="texture">Основная текстура; <c>null</c> — белая заглушка движка.</param>
    /// <param name="color">Тинт и альфа слоя.</param>
    /// <param name="doubleSided">Рисовать обе стороны (задняя грань отсекается по FRONT_FACING).</param>
    /// <param name="fullBright">Выводить цвет через эмиссию, без расчёта света.</param>
    /// <param name="overbright">Множитель переяркости, зажимается в 1…2.</param>
    /// <returns>Готовый материал пресета Add.</returns>
    public static ShaderMaterial Add(
        Texture2D? texture,
        Color color,
        bool doubleSided = false,
        bool fullBright = true,
        float overbright = 1.0f)
    {
        ShaderMaterial material = LoadShaderMaterial("add");
        ApplyAddColorLayer(material, texture, color);
        SetDoubleSided(material, doubleSided);
        SetFullBright(material, fullBright);
        SetOverbright(material, overbright);
        return material;
    }

    /// <summary>Создаёт двусторонний аддитивный материал (Add DS).</summary>
    /// <param name="texture">Основная текстура; <c>null</c> — белая заглушка движка.</param>
    /// <param name="color">Тинт и альфа слоя.</param>
    /// <param name="fullBright">Выводить цвет через эмиссию, без расчёта света.</param>
    /// <param name="overbright">Множитель переяркости, зажимается в 1…2.</param>
    /// <returns>Готовый материал пресета Add DS.</returns>
    public static ShaderMaterial AddDoubleSided(
        Texture2D? texture,
        Color color,
        bool fullBright = true,
        float overbright = 1.0f)
    {
        ShaderMaterial material = LoadShaderMaterial("add_ds");
        ApplyAddColorLayer(material, texture, color);
        SetDoubleSided(material, true);
        SetFullBright(material, fullBright);
        SetOverbright(material, overbright);
        return material;
    }

    /// <summary>Создаёт плоский незатенённый материал (Color) без текстуры.</summary>
    /// <param name="color">Цвет заливки; альфа &lt; 1 даёт мягкое затухание.</param>
    /// <param name="doubleSided">Рисовать обе стороны (задняя грань отсекается по FRONT_FACING).</param>
    /// <returns>Готовый материал пресета Color.</returns>
    public static ShaderMaterial Color(Color color, bool doubleSided = false)
    {
        ShaderMaterial material = LoadShaderMaterial("color");
        material.SetShaderParameter(BaseColorParam, color);
        SetDoubleSided(material, doubleSided);
        return material;
    }

    /// <summary>
    /// Создаёт невидимый материал (Invisible): узел живёт в сцене, но не рисуется
    /// и не пишет глубину — коллайдеры-якоря, триггеры и служебные точки.
    /// </summary>
    /// <returns>Готовый материал пресета Invisible.</returns>
    public static ShaderMaterial Invisible()
    {
        return LoadShaderMaterial("invisible");
    }

    /// <summary>Создаёт полупрозрачный материал (Translucent) с альфа-смешиванием.</summary>
    /// <param name="texture">Основная текстура; <c>null</c> — белая заглушка движка.</param>
    /// <param name="color">Тинт и альфа слоя.</param>
    /// <param name="doubleSided">Приближение двусторонности через FRONT_FACING, без второго прохода.</param>
    /// <param name="fullBright">Выводить цвет через эмиссию, без расчёта света.</param>
    /// <param name="overbright">Множитель переяркости, зажимается в 1…2.</param>
    /// <returns>Готовый материал пресета Translucent.</returns>
    public static ShaderMaterial Translucent(
        Texture2D? texture,
        Color color,
        bool doubleSided = false,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        ShaderMaterial material = LoadShaderMaterial("translucent");
        ApplyAddColorLayer(material, texture, color);
        SetDoubleSided(material, doubleSided);
        SetFullBright(material, fullBright);
        SetOverbright(material, overbright);
        return material;
    }

    /// <summary>
    /// Общая часть Add/Add DS/Translucent: текстура и тинт основного слоя.
    /// Имя с префиксом семейства, чтобы не пересекаться с helper'ами других partial-файлов.
    /// </summary>
    private static void ApplyAddColorLayer(ShaderMaterial material, Texture2D? texture, Color color)
    {
        if (texture is not null)
        {
            material.SetShaderParameter(BaseTextureParam, texture);
        }

        material.SetShaderParameter(BaseColorParam, color);
    }
}