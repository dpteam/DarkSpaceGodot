using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Кодирование float PCM (−1..1) в signed 16-bit little-endian и обратно.
/// </summary>
/// <remarks>
/// Детерминированно: NaN трактуется как тишина, значения клампятся в [−1; 1] до умножения
/// на 32767, округление — банковское (как у <see cref="MathF.Round(float)"/>), поэтому
/// одинаковый входной буфер всегда даёт одинаковый <see cref="byte"/>[].
/// </remarks>
public static class PcmEncoder
{
    /// <summary>Максимальная амплитуда 16-битного signed PCM.</summary>
    public const float FullScale16 = 32767f;

    /// <summary>Квантует один float-сэмпл в signed 16-bit.</summary>
    /// <param name="sample">Значение в диапазоне −1..1 (выход за диапазон клампится).</param>
    public static short Quantize16(float sample)
    {
        if (float.IsNaN(sample))
        {
            return 0;
        }

        float clamped = sample > 1f ? 1f : sample < -1f ? -1f : sample;
        int value = (int)MathF.Round(clamped * FullScale16);
        if (value > short.MaxValue)
        {
            value = short.MaxValue;
        }
        else if (value < short.MinValue)
        {
            value = short.MinValue;
        }

        return (short)value;
    }

    /// <summary>Кодирует буфер в чередующийся 16-bit little-endian PCM.</summary>
    /// <param name="buffer">Исходный буфер (моно или стерео).</param>
    /// <returns>Массив байт длиной <c>Frames * Channels * 2</c>.</returns>
    public static byte[] Encode16Le(PcmBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        int channels = buffer.Channels;
        byte[] data = new byte[checked(buffer.Frames * channels * 2)];
        int offset = 0;
        for (int i = 0; i < buffer.Frames; i++)
        {
            short l = Quantize16(buffer.Left[i]);
            data[offset++] = (byte)(l & 0xFF);
            data[offset++] = (byte)((l >> 8) & 0xFF);
            if (channels == 2)
            {
                short r = Quantize16(buffer.Right[i]);
                data[offset++] = (byte)(r & 0xFF);
                data[offset++] = (byte)((r >> 8) & 0xFF);
            }
        }

        return data;
    }

    /// <summary>Декодирует 16-bit little-endian PCM обратно в float-сэмплы (для тестов и анализа).</summary>
    /// <param name="data">Массив байт PCM.</param>
    /// <param name="channels">Число каналов (1 или 2).</param>
    /// <param name="frames">Число декодированных кадров.</param>
    /// <returns>Чередующийся массив float в диапазоне −1..1.</returns>
    public static float[] Decode16Le(byte[] data, int channels, out int frames)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (channels != 1 && channels != 2)
        {
            throw new ArgumentOutOfRangeException(nameof(channels));
        }

        int bytesPerFrame = channels * 2;
        frames = data.Length / bytesPerFrame;
        float[] result = new float[frames * channels];
        int offset = 0;
        for (int i = 0; i < result.Length; i++)
        {
            short value = (short)(data[offset] | (data[offset + 1] << 8));
            offset += 2;
            result[i] = value / FullScale16;
        }

        return result;
    }
}
