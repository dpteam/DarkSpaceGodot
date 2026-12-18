using System;

namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Числовой (float) слот пресета с диапазоном и значением по умолчанию.
/// </summary>
/// <param name="Name">Имя uniform'а, например <c>amplitude</c>.</param>
/// <param name="Min">Нижняя граница (включительно).</param>
/// <param name="Max">Верхняя граница (включительно).</param>
/// <param name="Default">Значение по умолчанию, обязано лежать в [Min; Max].</param>
/// <param name="Description">Пояснение для редактора/подсказки.</param>
public sealed record ShaderFloatSlot(string Name, float Min, float Max, float Default, string Description)
{
    /// <summary>Проверяет, что имя слота — известный float-uniform.</summary>
    /// <returns><see langword="true"/>, если имя допустимо.</returns>
    public bool IsKnownName() => ShaderPresetUniforms.FloatNames.Contains(Name);

    /// <summary>
    /// Проверяет границы: конечные числа, <c>Min &lt;= Max</c>, значение по умолчанию внутри диапазона
    /// и глобальные пределы проекта (тайлинг, амплитуда, волны).
    /// </summary>
    /// <returns><see langword="true"/>, если слот корректен.</returns>
    public bool IsInRange()
    {
        if (!float.IsFinite(Min) || !float.IsFinite(Max) || !float.IsFinite(Default))
        {
            return false;
        }

        if (Min > Max || Default < Min || Default > Max)
        {
            return false;
        }

        return RespectsGlobalLimits(Min, Max);
    }

    /// <summary>Зажимает значение в [Min; Max], подменяя нечисловой ввод значением по умолчанию.</summary>
    /// <param name="value">Значение из UI/JSON.</param>
    /// <returns>Безопасное значение слота.</returns>
    public float Clamp(float value)
    {
        if (!float.IsFinite(value))
        {
            return float.IsFinite(Default) ? Default : Min;
        }

        float min = Math.Min(Min, Max);
        float max = Math.Max(Min, Max);
        return Math.Clamp(value, min, max);
    }

    /// <summary>
    /// Возвращает слот с исправленными границами: порядок Min/Max, глобальные пределы и
    /// значение по умолчанию внутри диапазона.
    /// </summary>
    /// <returns>Нормализованный слот.</returns>
    public ShaderFloatSlot Normalized()
    {
        float min = float.IsFinite(Min) ? Min : 0f;
        float max = float.IsFinite(Max) ? Max : min;
        if (min > max)
        {
            (min, max) = (max, min);
        }

        (min, max) = ApplyGlobalLimits(min, max);
        float fallback = float.IsFinite(Default) ? Default : min;
        return this with { Min = min, Max = max, Default = Math.Clamp(fallback, min, max) };
    }

    private bool RespectsGlobalLimits(float min, float max)
    {
        if (ShaderPresetUniforms.TilingNames.Contains(Name))
        {
            return min >= ShaderPresetLimits.TilingMin && max <= ShaderPresetLimits.TilingMax;
        }

        return Name switch
        {
            ShaderPresetUniforms.Amplitude =>
                min >= ShaderPresetLimits.AmplitudeMin && max <= ShaderPresetLimits.AmplitudeMax,
            ShaderPresetUniforms.Ripples =>
                min >= ShaderPresetLimits.RipplesMin && max <= ShaderPresetLimits.RipplesMax,
            ShaderPresetUniforms.Frequency =>
                min >= ShaderPresetLimits.FrequencyMin && max <= ShaderPresetLimits.FrequencyMax,
            _ => true,
        };
    }

    private (float Min, float Max) ApplyGlobalLimits(float min, float max)
    {
        if (ShaderPresetUniforms.TilingNames.Contains(Name))
        {
            return (Math.Max(min, ShaderPresetLimits.TilingMin), Math.Min(max, ShaderPresetLimits.TilingMax));
        }

        return Name switch
        {
            ShaderPresetUniforms.Amplitude =>
                (Math.Max(min, ShaderPresetLimits.AmplitudeMin), Math.Min(max, ShaderPresetLimits.AmplitudeMax)),
            ShaderPresetUniforms.Ripples =>
                (Math.Max(min, ShaderPresetLimits.RipplesMin), Math.Min(max, ShaderPresetLimits.RipplesMax)),
            ShaderPresetUniforms.Frequency =>
                (Math.Max(min, ShaderPresetLimits.FrequencyMin), Math.Min(max, ShaderPresetLimits.FrequencyMax)),
            _ => (min, max),
        };
    }
}