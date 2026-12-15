using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Контейнер PCM-буфера (float, −1..1): моно или стерео, частота дискретизации и число кадров.
/// </summary>
/// <remarks>
/// Для моно-буфера <see cref="Right"/> возвращает ту же ссылку, что и <see cref="Left"/>;
/// циклы обработки обязаны проверять <see cref="IsStereo"/>, чтобы не обрабатывать канал дважды.
/// Класс не потокобезопасен; каждый бейк-джоб создаёт собственный буфер.
/// </remarks>
public sealed class PcmBuffer
{
    private readonly float[] _left;
    private readonly float[] _right;

    /// <summary>Частота дискретизации, Гц.</summary>
    public int SampleRate { get; }

    /// <summary>Число каналов: 1 (моно) или 2 (стерео).</summary>
    public int Channels { get; }

    /// <summary>Число кадров (сэмплов на канал).</summary>
    public int Frames { get; }

    /// <summary>Левый канал (для моно — единственный канал).</summary>
    public float[] Left => _left;

    /// <summary>Правый канал; для моно совпадает с <see cref="Left"/>.</summary>
    public float[] Right => _right;

    /// <summary>Признак стерео-буфера.</summary>
    public bool IsStereo => Channels == 2;

    /// <summary>Создаёт буфер из готовых массивов каналов.</summary>
    /// <param name="sampleRate">Частота дискретизации, Гц (&gt; 0).</param>
    /// <param name="channels">1 или 2.</param>
    /// <param name="left">Левый (или единственный) канал.</param>
    /// <param name="right">Правый канал; обязателен для стерео и должен совпадать по длине с <paramref name="left"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Недопустимая частота или число каналов.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Для стерео не передан или не совпадает по длине правый канал.</exception>
    public PcmBuffer(int sampleRate, int channels, float[] left, float[]? right = null)
    {
        if (sampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "Частота дискретизации должна быть положительной.");
        }

        if (channels != 1 && channels != 2)
        {
            throw new ArgumentOutOfRangeException(nameof(channels), "Поддерживаются только 1 или 2 канала.");
        }

        ArgumentNullException.ThrowIfNull(left);
        if (channels == 2 && (right == null || right.Length != left.Length))
        {
            throw new ArgumentException("Для стерео-буфера нужен правый канал той же длины.", nameof(right));
        }

        SampleRate = sampleRate;
        Channels = channels;
        Frames = left.Length;
        _left = left;
        _right = channels == 2 ? right! : left;
    }

    /// <summary>Создаёт тишину заданного формата.</summary>
    /// <param name="sampleRate">Частота дискретизации, Гц.</param>
    /// <param name="channels">Число каналов (1 или 2).</param>
    /// <param name="frames">Число кадров.</param>
    /// <returns>Новый буфер, заполненный нулями.</returns>
    public static PcmBuffer Silence(int sampleRate, int channels, int frames)
    {
        if (frames < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frames));
        }

        float[] left = new float[frames];
        float[]? right = channels == 2 ? new float[frames] : null;
        return new PcmBuffer(sampleRate, channels, left, right);
    }

    /// <summary>Максимальное абсолютное значение сэмпла по всем каналам.</summary>
    public float Peak()
    {
        float peak = 0f;
        for (int i = 0; i < Frames; i++)
        {
            float a = MathF.Abs(_left[i]);
            if (a > peak)
            {
                peak = a;
            }
        }

        if (IsStereo)
        {
            for (int i = 0; i < Frames; i++)
            {
                float a = MathF.Abs(_right[i]);
                if (a > peak)
                {
                    peak = a;
                }
            }
        }

        return peak;
    }

    /// <summary>Среднеквадратичное значение по всем каналам (энергия обоих каналов усредняется).</summary>
    public float Rms()
    {
        if (Frames == 0)
        {
            return 0f;
        }

        double sum = 0.0;
        for (int i = 0; i < Frames; i++)
        {
            double l = _left[i];
            sum += l * l;
        }

        if (IsStereo)
        {
            for (int i = 0; i < Frames; i++)
            {
                double r = _right[i];
                sum += r * r;
            }
        }

        int samples = Frames * (IsStereo ? 2 : 1);
        return (float)Math.Sqrt(sum / samples);
    }

    /// <summary>RMS указанного канала (0 — левый/моно, 1 — правый).</summary>
    /// <param name="channel">Индекс канала.</param>
    public float ChannelRms(int channel)
    {
        if (channel < 0 || channel >= Channels)
        {
            throw new ArgumentOutOfRangeException(nameof(channel));
        }

        if (Frames == 0)
        {
            return 0f;
        }

        float[] data = channel == 0 ? _left : _right;
        double sum = 0.0;
        for (int i = 0; i < Frames; i++)
        {
            double v = data[i];
            sum += v * v;
        }

        return (float)Math.Sqrt(sum / Frames);
    }

    /// <summary>RMS участка [startFrame; startFrame + countFrames).</summary>
    /// <param name="startFrame">Первый кадр.</param>
    /// <param name="countFrames">Число кадров.</param>
    public float WindowRms(int startFrame, int countFrames)
    {
        if (countFrames <= 0 || Frames == 0)
        {
            return 0f;
        }

        int start = Math.Clamp(startFrame, 0, Frames);
        int end = Math.Clamp(startFrame + countFrames, start, Frames);
        int count = end - start;
        if (count == 0)
        {
            return 0f;
        }

        double sum = 0.0;
        for (int i = start; i < end; i++)
        {
            double l = _left[i];
            sum += l * l;
        }

        if (IsStereo)
        {
            for (int i = start; i < end; i++)
            {
                double r = _right[i];
                sum += r * r;
            }
        }

        return (float)Math.Sqrt(sum / (count * (IsStereo ? 2 : 1)));
    }

    /// <summary>Максимальное по модулю постоянное смещение среди каналов.</summary>
    public float DcOffset()
    {
        if (Frames == 0)
        {
            return 0f;
        }

        double sumL = 0.0;
        for (int i = 0; i < Frames; i++)
        {
            sumL += _left[i];
        }

        double max = Math.Abs(sumL / Frames);
        if (IsStereo)
        {
            double sumR = 0.0;
            for (int i = 0; i < Frames; i++)
            {
                sumR += _right[i];
            }

            max = Math.Max(max, Math.Abs(sumR / Frames));
        }

        return (float)max;
    }

    /// <summary>Максимальный скачок между соседними кадрами (по модулю, по обоим каналам).</summary>
    public float MaxStep()
    {
        float max = 0f;
        for (int i = 1; i < Frames; i++)
        {
            float d = MathF.Abs(_left[i] - _left[i - 1]);
            if (d > max)
            {
                max = d;
            }

            if (IsStereo)
            {
                float dr = MathF.Abs(_right[i] - _right[i - 1]);
                if (dr > max)
                {
                    max = dr;
                }
            }
        }

        return max;
    }

    /// <summary>Глубокая копия буфера.</summary>
    public PcmBuffer Clone()
    {
        float[] left = (float[])_left.Clone();
        float[]? right = IsStereo ? (float[])_right.Clone() : null;
        return new PcmBuffer(SampleRate, Channels, left, right);
    }
}
