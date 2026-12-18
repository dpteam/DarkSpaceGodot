using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Применяет параметры <see cref="SoundProfile"/> к готовому PCM-буферу рецепта: ресемплинг
/// (высота/длительность), ФНЧ/ФВЧ, мягкое насыщение, бит-крушер и усиление профиля.
/// </summary>
/// <remarks>
/// <para>
/// Функция чистая и детерминированная: одинаковый вход и профиль дают побайтно одинаковый
/// результат, внешние ассеты не используются. Исходный буфер не меняется — при изменении
/// возвращается копия; для «Классики» (<see cref="SoundProfile.IsIdentity"/>) возвращается
/// тот же экземпляр без копирования.
/// </para>
/// <para>
/// Порядок обработки фиксирован: высота → ФНЧ → ФВЧ → насыщение → квантование → усиление →
/// мягкий лимитер. Так «8-бит» сначала сужает диапазон, а потом квантует, и артефакты
/// остаются предсказуемыми.
/// </para>
/// </remarks>
public static class SoundProfileShaper
{
    /// <summary>Минимальное отношение высоты профиля.</summary>
    public const float MinPitchRatio = 0.5f;

    /// <summary>Максимальное отношение высоты профиля.</summary>
    public const float MaxPitchRatio = 2f;

    /// <summary>Потолок мягкого лимитера после усиления профиля (линейный).</summary>
    private const float OutputCeiling = 0.98f;

    /// <summary>Применяет тембр профиля к буферу.</summary>
    /// <param name="source">Исходный PCM-буфер (не изменяется).</param>
    /// <param name="profile">Профиль звука.</param>
    /// <returns>Новый буфер либо <paramref name="source"/> для «Классики».</returns>
    public static PcmBuffer Apply(PcmBuffer source, SoundProfile profile)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.IsIdentity)
        {
            return source;
        }

        PcmBuffer buffer = source.Clone();
        float ratio = float.IsFinite(profile.PitchRatio)
            ? Math.Clamp(profile.PitchRatio, MinPitchRatio, MaxPitchRatio)
            : 1f;
        if (MathF.Abs(ratio - 1f) > 1e-4f)
        {
            buffer = Resample(buffer, ratio);
        }

        int sampleRate = buffer.SampleRate;
        if (IsAudibleCutoff(profile.LowPassHz, sampleRate))
        {
            PcmOps.LowPassInPlace(buffer, profile.LowPassHz);
        }

        if (IsAudibleCutoff(profile.HighPassHz, sampleRate))
        {
            PcmOps.HighPassInPlace(buffer, profile.HighPassHz);
        }

        if (float.IsFinite(profile.Drive) && profile.Drive > 1.0001f)
        {
            PcmOps.SaturateInPlace(buffer, profile.Drive);
        }

        if (profile.BitDepth is > 0 and < 16 || profile.BitHold > 1)
        {
            PcmOps.BitCrushInPlace(
                buffer,
                Math.Clamp(profile.BitDepth <= 0 ? 16 : profile.BitDepth, 2, 16),
                Math.Clamp(profile.BitHold <= 0 ? 1 : profile.BitHold, 1, 16));
        }

        if (float.IsFinite(profile.GainDb) && MathF.Abs(profile.GainDb) > 1e-4f)
        {
            PcmOps.ApplyGain(buffer, PcmOps.FromDb(Math.Clamp(profile.GainDb, -36f, 12f)));
        }

        PcmOps.SoftLimitInPlace(buffer, OutputCeiling);
        return buffer;
    }

    /// <summary>
    /// Детерминированный ресемплинг с линейной интерполяцией: <paramref name="ratio"/> &gt; 1 —
    /// короче и выше, &lt; 1 — длиннее и ниже.
    /// </summary>
    /// <param name="source">Исходный буфер.</param>
    /// <param name="ratio">Отношение скорости (клампится в [0.5; 2]).</param>
    /// <returns>Новый буфер другой длины либо <paramref name="source"/> при ratio ≈ 1.</returns>
    public static PcmBuffer Resample(PcmBuffer source, float ratio)
    {
        ArgumentNullException.ThrowIfNull(source);
        float safeRatio = float.IsFinite(ratio) ? Math.Clamp(ratio, MinPitchRatio, MaxPitchRatio) : 1f;
        if (MathF.Abs(safeRatio - 1f) <= 1e-4f || source.Frames == 0)
        {
            return source;
        }

        int frames = Math.Max(1, (int)MathF.Round(source.Frames / safeRatio));
        PcmBuffer output = PcmBuffer.Silence(source.SampleRate, source.Channels, frames);
        ResampleChannel(source.Left, output.Left, safeRatio);
        if (source.IsStereo)
        {
            ResampleChannel(source.Right, output.Right, safeRatio);
        }

        return output;
    }

    private static void ResampleChannel(float[] input, float[] output, float ratio)
    {
        int sourceFrames = input.Length;
        int lastIndex = sourceFrames - 1;
        for (int i = 0; i < output.Length; i++)
        {
            double position = i * (double)ratio;
            int index = (int)position;
            if (index > lastIndex)
            {
                index = lastIndex;
            }

            int next = Math.Min(index + 1, lastIndex);
            float fraction = (float)(position - index);
            float value = (input[index] * (1f - fraction)) + (input[next] * fraction);
            output[i] = float.IsFinite(value) ? value : 0f;
        }
    }

    private static bool IsAudibleCutoff(float cutoffHz, int sampleRate)
    {
        return float.IsFinite(cutoffHz)
            && cutoffHz > 0f
            && sampleRate > 0
            && cutoffHz < sampleRate * 0.45f;
    }
}