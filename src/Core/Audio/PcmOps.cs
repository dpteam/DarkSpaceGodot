using System;

namespace DarkSpace.Core.Audio;

/// <summary>Преобразования PCM-буферов: усиление, нормализация, DC, микширование, склейка.</summary>
public static class PcmOps
{
    /// <summary>Линейная амплитуда → dBFS (для нуля возвращает −200).</summary>
    /// <param name="linear">Линейная амплитуда.</param>
    public static double ToDb(double linear) => linear <= 1e-10 ? -200.0 : 20.0 * Math.Log10(linear);

    /// <summary>dBFS → линейная амплитуда.</summary>
    /// <param name="db">Уровень в dBFS.</param>
    public static float FromDb(double db) => (float)Math.Pow(10.0, db / 20.0);

    /// <summary>Умножает буфер на линейный коэффициент (на месте).</summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="gain">Коэффициент.</param>
    public static void ApplyGain(PcmBuffer buffer, float gain)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] *= gain;
        }

        if (buffer.IsStereo)
        {
            for (int i = 0; i < buffer.Frames; i++)
            {
                buffer.Right[i] *= gain;
            }
        }
    }

    /// <summary>Нормализует пик буфера к заданному уровню dBFS (на месте).</summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="peakDb">Целевой пик, dBFS.</param>
    public static void NormalizePeak(PcmBuffer buffer, float peakDb)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        float peak = buffer.Peak();
        if (peak <= 1e-9f)
        {
            return;
        }

        ApplyGain(buffer, FromDb(peakDb) / peak);
    }

    /// <summary>Нормализует RMS буфера к заданному уровню dBFS (на месте).</summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="rmsDb">Целевой RMS, dBFS.</param>
    public static void NormalizeRms(PcmBuffer buffer, float rmsDb)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        float rms = buffer.Rms();
        if (rms <= 1e-9f)
        {
            return;
        }

        ApplyGain(buffer, FromDb(rmsDb) / rms);
    }

    /// <summary>Нормализует RMS, но не позволяет пику превысить <paramref name="peakCeilingDb"/>.</summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="rmsDb">Желаемый RMS, dBFS.</param>
    /// <param name="peakCeilingDb">Потолок пика, dBFS.</param>
    public static void NormalizeRmsWithPeakLimit(PcmBuffer buffer, float rmsDb, float peakCeilingDb)
    {
        NormalizeRms(buffer, rmsDb);
        float ceiling = FromDb(peakCeilingDb);
        float peak = buffer.Peak();
        if (peak > ceiling && peak > 1e-9f)
        {
            ApplyGain(buffer, ceiling / peak);
        }
    }

    /// <summary>Вычитает постоянное смещение по каждому каналу (на месте; шов лупа не рвётся).</summary>
    /// <param name="buffer">Буфер.</param>
    public static void RemoveDcByMean(PcmBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.Frames == 0)
        {
            return;
        }

        double meanL = 0.0;
        for (int i = 0; i < buffer.Frames; i++)
        {
            meanL += buffer.Left[i];
        }

        float offsetL = (float)(meanL / buffer.Frames);
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] -= offsetL;
        }

        if (buffer.IsStereo)
        {
            double meanR = 0.0;
            for (int i = 0; i < buffer.Frames; i++)
            {
                meanR += buffer.Right[i];
            }

            float offsetR = (float)(meanR / buffer.Frames);
            for (int i = 0; i < buffer.Frames; i++)
            {
                buffer.Right[i] -= offsetR;
            }
        }
    }

    /// <summary>Пропускает буфер через DC-блокер 20 Гц (на месте).</summary>
    /// <param name="buffer">Буфер.</param>
    public static void RemoveDc(PcmBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var left = new DcBlocker();
        left.Init(buffer.SampleRate, 20f);
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] = left.Process(buffer.Left[i]);
        }

        if (buffer.IsStereo)
        {
            var right = new DcBlocker();
            right.Init(buffer.SampleRate, 20f);
            for (int i = 0; i < buffer.Frames; i++)
            {
                buffer.Right[i] = right.Process(buffer.Right[i]);
            }
        }
    }

    /// <summary>Пропускает буфер через однополюсный ФНЧ (на месте).</summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="cutoffHz">Частота среза, Гц.</param>
    public static void LowPassInPlace(PcmBuffer buffer, float cutoffHz)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        float a = OnePole.Coefficient(buffer.SampleRate, cutoffHz);
        var left = new OnePole();
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] = left.LowPass(buffer.Left[i], a);
        }

        if (buffer.IsStereo)
        {
            var right = new OnePole();
            for (int i = 0; i < buffer.Frames; i++)
            {
                buffer.Right[i] = right.LowPass(buffer.Right[i], a);
            }
        }
    }

    /// <summary>Пропускает буфер через однополюсный ФВЧ (на месте).</summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="cutoffHz">Частота среза, Гц.</param>
    public static void HighPassInPlace(PcmBuffer buffer, float cutoffHz)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        float a = OnePole.Coefficient(buffer.SampleRate, cutoffHz);
        var left = new OnePole();
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] = left.HighPass(buffer.Left[i], a);
        }

        if (buffer.IsStereo)
        {
            var right = new OnePole();
            for (int i = 0; i < buffer.Frames; i++)
            {
                buffer.Right[i] = right.HighPass(buffer.Right[i], a);
            }
        }
    }

    /// <summary>Применяет tanh-насыщение к буферу (на месте).</summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="drive">Степень насыщения.</param>
    public static void SaturateInPlace(PcmBuffer buffer, float drive)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] = Waveshaper.Saturate(buffer.Left[i], drive);
        }

        if (buffer.IsStereo)
        {
            for (int i = 0; i < buffer.Frames; i++)
            {
                buffer.Right[i] = Waveshaper.Saturate(buffer.Right[i], drive);
            }
        }
    }

    /// <summary>
    /// Мягкий предохранитель: <c>y = L·tanh(x/L)</c>, сжимает только пики выше уровня L,
    /// почти не трогая остальной сигнал (используется для контроля крест-фактора лупов).
    /// </summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="ceiling">Порог/потолок мягкого ограничения (линейный, &gt; 0).</param>
    public static void SoftLimitInPlace(PcmBuffer buffer, float ceiling)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (ceiling <= 1e-6f)
        {
            return;
        }

        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] = ceiling * MathF.Tanh(buffer.Left[i] / ceiling);
        }

        if (buffer.IsStereo)
        {
            for (int i = 0; i < buffer.Frames; i++)
            {
                buffer.Right[i] = ceiling * MathF.Tanh(buffer.Right[i] / ceiling);
            }
        }
    }

    /// <summary>Биткраш всего буфера (на месте): квантование + sample-and-hold.</summary>
    /// <param name="buffer">Буфер.</param>
    /// <param name="bits">Разрядность.</param>
    /// <param name="hold">Удержание в сэмплах.</param>
    public static void BitCrushInPlace(PcmBuffer buffer, int bits, int hold)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var leftCrusher = new BitCrusher(bits, hold);
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] = leftCrusher.Process(buffer.Left[i]);
        }

        if (buffer.IsStereo)
        {
            var rightCrusher = new BitCrusher(bits, hold);
            for (int i = 0; i < buffer.Frames; i++)
            {
                buffer.Right[i] = rightCrusher.Process(buffer.Right[i]);
            }
        }
    }

    /// <summary>Добавляет <paramref name="source"/> в <paramref name="destination"/> с усилением и циклическим переносом.</summary>
    /// <param name="destination">Целевой буфер.</param>
    /// <param name="source">Источник (моно или стерео).</param>
    /// <param name="gain">Линейное усиление.</param>
    /// <param name="startFrame">Стартовый кадр (отрицательный или выходящий за конец переносится по модулю).</param>
    /// <param name="wrap">Если true — индексы заворачиваются по длине назначения (для лупов).</param>
    public static void MixInto(PcmBuffer destination, PcmBuffer source, float gain = 1f, int startFrame = 0, bool wrap = false)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(source);
        int n = destination.Frames;
        if (n == 0)
        {
            return;
        }

        bool sourceStereo = source.IsStereo;
        bool destinationStereo = destination.IsStereo;
        for (int i = 0; i < source.Frames; i++)
        {
            int index = startFrame + i;
            if (wrap)
            {
                index %= n;
                if (index < 0)
                {
                    index += n;
                }
            }
            else if (index < 0 || index >= n)
            {
                continue;
            }

            float sl = source.Left[i] * gain;
            float sr = sourceStereo ? source.Right[i] * gain : sl;
            destination.Left[index] += sl;
            if (destinationStereo)
            {
                destination.Right[index] += sr;
            }
        }
    }

    /// <summary>Добавляет моно-источник в стерео-назначение с панорамой и циклическим переносом.</summary>
    /// <param name="destination">Стерео-буфер.</param>
    /// <param name="source">Моно-источник.</param>
    /// <param name="gain">Усиление.</param>
    /// <param name="pan">Панорама [−1; 1].</param>
    /// <param name="startFrame">Стартовый кадр.</param>
    /// <param name="wrap">Заворачивать ли индексы по длине лупа.</param>
    public static void MixMonoIntoPan(PcmBuffer destination, PcmBuffer source, float gain, float pan, int startFrame = 0, bool wrap = false)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(source);
        if (!destination.IsStereo)
        {
            MixInto(destination, source, gain, startFrame, wrap);
            return;
        }

        double angle = (Math.Clamp(pan, -1f, 1f) + 1.0) * Math.PI * 0.25;
        float panL = (float)Math.Cos(angle) * gain;
        float panR = (float)Math.Sin(angle) * gain;
        int n = destination.Frames;
        if (n == 0)
        {
            return;
        }

        for (int i = 0; i < source.Frames; i++)
        {
            int index = startFrame + i;
            if (wrap)
            {
                index %= n;
                if (index < 0)
                {
                    index += n;
                }
            }
            else if (index < 0 || index >= n)
            {
                continue;
            }

            float sample = source.Left[i];
            destination.Left[index] += sample * panL;
            destination.Right[index] += sample * panR;
        }
    }

    /// <summary>Добавляет содержимое <paramref name="source"/> в <paramref name="destination"/> (оба одного формата).</summary>
    /// <param name="destination">Целевой буфер.</param>
    /// <param name="source">Источник (той же длины и канальности либо моно в стерео).</param>
    /// <param name="gain">Линейное усиление.</param>
    public static void AddBuffer(PcmBuffer destination, PcmBuffer source, float gain = 1f)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(source);
        int frames = Math.Min(destination.Frames, source.Frames);
        bool srcStereo = source.IsStereo;
        bool dstStereo = destination.IsStereo;
        for (int i = 0; i < frames; i++)
        {
            float sl = source.Left[i] * gain;
            float sr = srcStereo ? source.Right[i] * gain : sl;
            destination.Left[i] += sl;
            if (dstStereo)
            {
                destination.Right[i] += sr;
            }
        }
    }

    /// <summary>Линейный кроссфейд между двумя буферами одинакового формата.</summary>
    /// <param name="a">Первый буфер.</param>
    /// <param name="b">Второй буфер.</param>
    /// <param name="mix">0 — только <paramref name="a"/>, 1 — только <paramref name="b"/>.</param>
    public static PcmBuffer Crossfade(PcmBuffer a, PcmBuffer b, float mix)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.SampleRate != b.SampleRate || a.Channels != b.Channels || a.Frames != b.Frames)
        {
            throw new ArgumentException("Кроссфейд требует буферы одинакового формата и длины.");
        }

        PcmBuffer result = a.Clone();
        float m = Math.Clamp(mix, 0f, 1f);
        for (int i = 0; i < result.Frames; i++)
        {
            result.Left[i] = (a.Left[i] * (1f - m)) + (b.Left[i] * m);
        }

        if (result.IsStereo)
        {
            for (int i = 0; i < result.Frames; i++)
            {
                result.Right[i] = (a.Right[i] * (1f - m)) + (b.Right[i] * m);
            }
        }

        return result;
    }
}
