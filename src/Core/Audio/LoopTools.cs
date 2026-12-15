using System;

namespace DarkSpace.Core.Audio;

/// <summary>Инструменты для бесшовных лупов: равномощный кроссфейд хвоста в начало и свёртка хвостов.</summary>
public static class LoopTools
{
    /// <summary>
    /// Делает луп бесшовным равномощным кроссфейдом: входной буфер должен содержать
    /// <c>loopFrames + crossfadeFrames</c> кадров; хвост [loopFrames; loopFrames+crossfade)
    /// подмешивается в начало [0; crossfade).
    /// </summary>
    /// <param name="input">Исходный буфер длиной не меньше <paramref name="loopFrames"/> + <paramref name="crossfadeFrames"/>.</param>
    /// <param name="loopFrames">Длина результирующего лупа в кадрах.</param>
    /// <param name="crossfadeFrames">Длина кроссфейда в кадрах (0..loopFrames).</param>
    /// <returns>Новый буфер длиной <paramref name="loopFrames"/>.</returns>
    /// <exception cref="ArgumentException">Входной буфер короче требуемого.</exception>
    public static PcmBuffer MakeSeamless(PcmBuffer input, int loopFrames, int crossfadeFrames)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (loopFrames <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(loopFrames));
        }

        int x = Math.Clamp(crossfadeFrames, 0, loopFrames);
        if (input.Frames < loopFrames + x)
        {
            throw new ArgumentException("Входной буфер короче loopFrames + crossfadeFrames.", nameof(input));
        }

        PcmBuffer output = PcmBuffer.Silence(input.SampleRate, input.Channels, loopFrames);
        int limit = loopFrames - x;
        for (int i = 0; i < loopFrames; i++)
        {
            if (i < x)
            {
                // y[n] = x[n]·sin(π n / 2X) + x[N+n]·cos(π n / 2X)
                double angle = Math.PI * i / (2.0 * x);
                float fadeIn = (float)Math.Sin(angle);
                float fadeOut = (float)Math.Cos(angle);
                output.Left[i] = (input.Left[i] * fadeIn) + (input.Left[loopFrames + i] * fadeOut);
                if (output.IsStereo)
                {
                    output.Right[i] = (input.Right[i] * fadeIn) + (input.Right[loopFrames + i] * fadeOut);
                }
            }
            else
            {
                _ = limit;
                output.Left[i] = input.Left[i];
                if (output.IsStereo)
                {
                    output.Right[i] = input.Right[i];
                }
            }
        }

        return output;
    }

    /// <summary>
    /// Сворачивает хвост длинного рендера в начало лупа: <c>output[n] = input[n] + input[n + loopFrames] + …</c>.
    /// </summary>
    /// <param name="input">Буфер длиной не меньше <paramref name="loopFrames"/> (обычно луп + хвост реверба).</param>
    /// <param name="loopFrames">Длина лупа в кадрах.</param>
    /// <returns>Новый буфер длиной <paramref name="loopFrames"/> с вложенными хвостами.</returns>
    public static PcmBuffer FoldTail(PcmBuffer input, int loopFrames)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (loopFrames <= 0 || input.Frames < loopFrames)
        {
            throw new ArgumentOutOfRangeException(nameof(loopFrames));
        }

        PcmBuffer output = PcmBuffer.Silence(input.SampleRate, input.Channels, loopFrames);
        for (int i = 0; i < input.Frames; i++)
        {
            int index = i % loopFrames;
            output.Left[index] += input.Left[i];
            if (output.IsStereo)
            {
                output.Right[index] += input.Right[i];
            }
        }

        return output;
    }

    /// <summary>Максимальный скачок на стыке лупа (последний кадр → первый) по модулю.</summary>
    /// <param name="loop">Буфер лупа.</param>
    public static float SeamDiscontinuity(PcmBuffer loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        if (loop.Frames < 2)
        {
            return 0f;
        }

        int last = loop.Frames - 1;
        float d = MathF.Abs(loop.Left[0] - loop.Left[last]);
        if (loop.IsStereo)
        {
            d = MathF.Max(d, MathF.Abs(loop.Right[0] - loop.Right[last]));
        }

        return d;
    }
}
