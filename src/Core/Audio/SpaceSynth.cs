using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Синтез «тихого космоса»: 48-секундный бесшовный эмбиент (RMS −44 dBFS, пик ≤ −30 dBFS)
/// и редкие события в духе научной сонификации NASA (вистлер, хоровой всплеск, радио-треск).
/// </summary>
/// <remarks>
/// Это художественная процедурная сонификация по мотивам (дисперсионный вистлер, восходящие
/// чирпы хора, узкополосный треск), а не записи NASA и не их данные. Все рецепты детерминированы.
/// </remarks>
public static class SpaceSynth
{
    /// <summary>Частота дискретизации, Гц.</summary>
    public const int SampleRate = 44100;

    /// <summary>Длительность лупа, с.</summary>
    public const float DurationSeconds = 48f;

    /// <summary>Целевой RMS лупа, dBFS.</summary>
    public const float TargetRmsDb = -44f;

    /// <summary>Потолок пика лупа, dBFS.</summary>
    public const float PeakCeilingDb = -30.2f;

    /// <summary>Пик событий пула, dBFS.</summary>
    public const float EventPeakDb = -24f;

    private const double TwoPi = Math.PI * 2.0;

    /// <summary>Рендерит луп космического эмбиента.</summary>
    /// <param name="seed">Сид мира; 0 — корневой сид космоса.</param>
    /// <returns>Стерео-буфер 48 с, бесшовный, RMS ≈ −44 dBFS, пик ≤ −30 dBFS.</returns>
    public static PcmBuffer AmbienceLoop(ulong seed = 0)
    {
        int fs = SampleRate;
        int n = (int)MathF.Round(DurationSeconds * fs);
        double loop = DurationSeconds;
        ulong derived = AudioSeeds.Space(seed);
        var mix = PcmBuffer.Silence(fs, 2, n);
        int fade = 3 * fs;

        // 1. Плазменный wash: pink → BP 130 Гц Q0.8 → LP 420 Гц; каналы коррелированы ~0.85.
        {
            var layer = PcmBuffer.Silence(fs, 2, n + fade);
            var common = new NoiseGenerator(derived + 11UL, fs);
            var ownL = new NoiseGenerator(derived + 12UL, fs);
            var ownR = new NoiseGenerator(derived + 13UL, fs);
            var bpL = new Svf();
            var bpR = new Svf();
            var lpL = new OnePole();
            var lpR = new OnePole();
            double g = Svf.G(fs, 130.0);
            const double k = 1.0 / 0.8;
            float aLp = OnePole.Coefficient(fs, 420f);
            for (int i = 0; i < n + fade; i++)
            {
                double am = 1.0 + (0.25 * Math.Sin(TwoPi * 2.0 * i / n));
                float pinkCommon = common.NextPink();
                float pinkL = (pinkCommon * 0.92f) + (ownL.NextPink() * 0.39f);
                float pinkR = (pinkCommon * 0.92f) + (ownR.NextPink() * 0.39f);
                bpL.Process(pinkL, g, k, out _, out float bl, out _);
                bpR.Process(pinkR, g, k, out _, out float br, out _);
                layer.Left[i] = lpL.LowPass(bl, aLp) * (float)am;
                layer.Right[i] = lpR.LowPass(br, aLp) * (float)am;
            }

            PcmBuffer looped = LoopTools.MakeSeamless(layer, n, fade);
            PcmOps.NormalizeRms(looped, -50f);
            PcmOps.AddBuffer(mix, looped);
        }

        // 2. Гелиосферное шипение: white → BP 620 Гц Q2.5, AM 3 цикла.
        {
            var layer = PcmBuffer.Silence(fs, 2, n + fade);
            var nl = new NoiseGenerator(derived + 21UL, fs);
            var nr = new NoiseGenerator(derived + 22UL, fs);
            var fl = new Svf();
            var fr = new Svf();
            double g = Svf.G(fs, 620.0);
            const double k = 1.0 / 2.5;
            for (int i = 0; i < n + fade; i++)
            {
                double am = 0.75 + (0.25 * Math.Sin(TwoPi * 3.0 * i / n + 0.4));
                fl.Process(nl.NextWhite(), g, k, out _, out float bl, out _);
                fr.Process(nr.NextWhite(), g, k, out _, out float br, out _);
                layer.Left[i] = bl * (float)am;
                layer.Right[i] = br * (float)am;
            }

            PcmBuffer looped = LoopTools.MakeSeamless(layer, n, fade);
            PcmOps.NormalizeRms(looped, -54f);
            PcmOps.AddBuffer(mix, looped);
        }

        // 3. Саб-подложка: sine 32 Гц (целое число циклов), AM 1 цикл, глубина 0.15 вокруг 0.5.
        {
            double cycles = Math.Round(32.0 * loop);
            var layer = new PcmBuffer(fs, 1, new float[n]);
            for (int i = 0; i < n; i++)
            {
                double am = 0.5 + (0.15 * Math.Sin(TwoPi * i / n));
                layer.Left[i] = (float)(Math.Sin(TwoPi * cycles * i / n) * am);
            }

            PcmOps.NormalizeRms(layer, -48f);
            PcmOps.AddBuffer(mix, layer);
        }

        // 4. «Гелиосферный тон»: 4 события по 1.2 с с окном Ханна и лёгким дрейфом ±2%.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(derived + 31UL);
            int length = (int)(1.2 * fs);
            for (int e = 0; e < 4; e++)
            {
                double baseFreq = rng.NextDouble(280.0, 420.0);
                double drift = rng.NextDouble(-0.02, 0.02);
                double startPhase = rng.NextDouble() * TwoPi;
                float pan = (float)rng.NextDouble(-0.3, 0.3);
                int start = (int)(((e + rng.NextDouble(0.2, 0.8)) / 4.0) * n) % n;
                var tone = new PcmBuffer(fs, 1, new float[length]);
                for (int i = 0; i < length; i++)
                {
                    double t = i / (double)fs;
                    double u = i / (double)(length - 1);
                    double freq = baseFreq * (1.0 + (drift * u));
                    double phase = startPhase + (TwoPi * baseFreq * t) + (TwoPi * baseFreq * drift * t * u * 0.5);
                    tone.Left[i] = (float)(Math.Sin(phase) * Envelopes.Hann((float)u));
                    _ = freq;
                }

                PcmOps.MixMonoIntoPan(layer, tone, 1f, pan, start, wrap: true);
            }

            PcmOps.NormalizePeak(layer, -37f);
            PcmOps.AddBuffer(mix, layer);
        }

        PcmOps.RemoveDcByMean(mix);
        PcmOps.NormalizeRmsWithPeakLimit(mix, TargetRmsDb, PeakCeilingDb);
        return mix;
    }

    /// <summary>Рендерит событие «плазменный вистлер»: дисперсионный нисходящий тон f(t)=fmax·(τ/(t+τ))².</summary>
    /// <param name="variantSeed">Сид варианта (выбирает fmax, τ, длительность и панораму).</param>
    /// <returns>Стерео-буфер 0.5–0.8 с, пик −24 dBFS.</returns>
    public static PcmBuffer Whistler(ulong variantSeed)
    {
        int fs = SampleRate;
        var rng = new DeterministicRandom(variantSeed);
        float duration = (float)rng.NextDouble(0.5, 0.8);
        int n = (int)(duration * fs);
        double fmax = rng.NextDouble(1800.0, 3200.0);
        double tau = rng.NextDouble(0.12, 0.20);
        float pan = (float)rng.NextDouble(-0.6, 0.6);
        var mono = new PcmBuffer(fs, 1, new float[n]);
        var noise = new NoiseGenerator(variantSeed + 7UL, fs);
        var bp = new Svf();
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)fs;
            double freq = fmax * Math.Pow(tau / (t + tau), 2.0);
            phase += TwoPi * freq / fs;
            float envelope = MathF.Min(1f, (float)(t / 0.004)) * (float)Math.Sqrt(tau / (t + tau));
            bp.Process(noise.NextWhite(), Svf.G(fs, freq), 1.0 / 6.0, out _, out float hiss, out _);
            float s = ((float)Math.Sin(phase) + (hiss * 0.15f)) * envelope;
            mono.Left[i] = s;
        }

        PcmOps.HighPassInPlace(mono, 60f);
        PcmBuffer? wet = ApplyMonoReverb(mono, 0.15f, 0.8f);
        var output = PcmBuffer.Silence(fs, 2, n);
        PcmOps.MixMonoIntoPan(output, wet, 1f, pan);
        PcmOps.BitCrushInPlace(output, 10, 1);
        PcmOps.NormalizePeak(output, EventPeakDb);
        return output;
    }

    /// <summary>Рендерит событие «хоровой всплеск»: 3–7 восходящих чирпов + шумовая подложка + реверб.</summary>
    /// <param name="variantSeed">Сид варианта.</param>
    /// <returns>Стерео-буфер 0.6–1.4 с, пик −24 dBFS.</returns>
    public static PcmBuffer ChorusBurst(ulong variantSeed)
    {
        int fs = SampleRate;
        var rng = new DeterministicRandom(variantSeed);
        int count = rng.NextInt(3, 8);
        int totalFrames = (int)(1.4f * fs);
        var layer = PcmBuffer.Silence(fs, 2, totalFrames);
        int cursor = (int)(0.02 * fs);
        for (int c = 0; c < count; c++)
        {
            int length = (int)(rng.NextDouble(0.045, 0.110) * fs);
            double f0 = rng.NextDouble(450.0, 1300.0);
            double ratio = rng.NextDouble(1.3, 1.8);
            float pan = (float)rng.NextDouble(-0.7, 0.7);
            var chirp = new PcmBuffer(fs, 1, new float[length]);
            double phase = 0.0;
            for (int i = 0; i < length; i++)
            {
                float u = i / (float)Math.Max(1, length - 1);
                double freq = f0 * Math.Pow(ratio, Math.Pow(u, 0.9));
                phase += TwoPi * freq / fs;
                chirp.Left[i] = (float)(Math.Sin(phase) * Envelopes.Hann(u));
            }

            PcmOps.MixMonoIntoPan(layer, chirp, 1f, pan, cursor);
            cursor += (int)(rng.NextDouble(0.060, 0.160) * fs);
            if (cursor + length >= totalFrames)
            {
                break;
            }
        }

        PcmOps.NormalizePeak(layer, -6f);
        int used = Math.Min(totalFrames, cursor + (int)(0.25f * fs));
        var cropped = Crop(layer, used);

        var substrate = PcmBuffer.Silence(fs, 2, used);
        double fc = rng.NextDouble(700.0, 1800.0);
        double g = Svf.G(fs, fc);
        const double k = 1.0 / 1.5;
        var nl = new NoiseGenerator(variantSeed + 17UL, fs);
        var nr = new NoiseGenerator(variantSeed + 18UL, fs);
        var fl = new Svf();
        var fr = new Svf();
        for (int i = 0; i < used; i++)
        {
            float u = i / (float)Math.Max(1, used - 1);
            float env = Envelopes.Hann(u);
            fl.Process(nl.NextWhite(), g, k, out _, out float bl, out _);
            fr.Process(nr.NextWhite(), g, k, out _, out float br, out _);
            substrate.Left[i] = bl * env;
            substrate.Right[i] = br * env;
        }

        float layerRms = cropped.Rms();
        PcmOps.NormalizeRms(substrate, (float)PcmOps.ToDb(layerRms) - 10f);
        PcmOps.AddBuffer(cropped, substrate);
        PcmBuffer reverbed = ApplyStereoReverb(cropped, 0.2f, 0.8f);
        ApplySquaredTailFade(reverbed, 0.04f);
        PcmOps.NormalizePeak(reverbed, EventPeakDb);
        return reverbed;
    }

    /// <summary>Рендерит событие «радио-треск»: пуассоновский поток импульсов с λ(t)=λ0·hann(t/T).</summary>
    /// <param name="variantSeed">Сид варианта.</param>
    /// <returns>Стерео-буфер 0.25–0.8 с, пик −24 dBFS, Crush(8,2).</returns>
    public static PcmBuffer CrackleBurst(ulong variantSeed)
    {
        int fs = SampleRate;
        var rng = new DeterministicRandom(variantSeed);
        float duration = (float)rng.NextDouble(0.25, 0.8);
        int n = (int)(duration * fs);
        double lambda0 = rng.NextDouble(40.0, 120.0);
        var output = PcmBuffer.Silence(fs, 2, n);
        var inputL = new float[n];
        var inputR = new float[n];
        var rngL = new DeterministicRandom(variantSeed + 31UL);
        var rngR = new DeterministicRandom(variantSeed + 32UL);
        for (int i = 0; i < n; i++)
        {
            double hann = Envelopes.Hann(i / (float)Math.Max(1, n - 1));
            if (rng.NextDouble() < lambda0 * hann / fs)
            {
                int burst = 1 + rng.NextInt(2);
                float amp = (float)rng.NextDouble(0.4, 1.0) * (rng.NextBool() ? 1f : -1f);
                for (int j = 0; j < burst && i + j < n; j++)
                {
                    inputL[i + j] += amp * (float)((rngL.NextDouble() * 2.0) - 1.0);
                    inputR[i + j] += amp * (float)((rngR.NextDouble() * 2.0) - 1.0);
                }
            }
        }

        double fc = rng.NextDouble(1400.0, 3600.0);
        double g = Svf.G(fs, fc);
        const double k = 1.0 / 3.0;
        var fl = new Svf();
        var fr = new Svf();
        for (int i = 0; i < n; i++)
        {
            fl.Process(inputL[i], g, k, out _, out float bl, out _);
            fr.Process(inputR[i], g, k, out _, out float br, out _);
            output.Left[i] = bl;
            output.Right[i] = br;
        }

        // 1–2 «скрипа»: sine 2.2 кГц с глиссандо ±5%, 60 мс.
        int squeaks = 1 + rng.NextInt(2);
        for (int s = 0; s < squeaks; s++)
        {
            int length = (int)(0.060 * fs);
            int start = rng.NextInt(0, Math.Max(1, n - length));
            double baseFreq = 2200.0;
            double semis = rng.NextDouble(0.95, 1.05);
            float pan = (float)rng.NextDouble(-0.6, 0.6);
            var squeak = new PcmBuffer(fs, 1, new float[length]);
            double phase = 0.0;
            for (int i = 0; i < length; i++)
            {
                float u = i / (float)Math.Max(1, length - 1);
                double freq = Envelopes.ExpGlide((float)baseFreq, (float)(baseFreq * semis), u);
                phase += TwoPi * freq / fs;
                squeak.Left[i] = (float)(Math.Sin(phase) * Envelopes.Hann(u));
            }

            PcmOps.MixMonoIntoPan(output, squeak, 0.25f, pan, start);
        }

        PcmOps.BitCrushInPlace(output, 8, 2);
        PcmOps.NormalizePeak(output, EventPeakDb);
        return output;
    }

    private static PcmBuffer Crop(PcmBuffer source, int frames)
    {
        int n = Math.Clamp(frames, 1, source.Frames);
        float[] left = new float[n];
        float[] right = new float[n];
        Array.Copy(source.Left, left, n);
        Array.Copy(source.Right, right, n);
        return new PcmBuffer(source.SampleRate, 2, left, right);
    }

    private static PcmBuffer ApplyMonoReverb(PcmBuffer source, float wetMix, float feedback)
    {
        int fs = source.SampleRate;
        var reverb = new SchroederReverb(fs, feedback);
        var output = source.Clone();
        for (int i = 0; i < source.Frames; i++)
        {
            output.Left[i] = source.Left[i] + (reverb.Process(source.Left[i]) * wetMix);
        }

        return output;
    }

    private static PcmBuffer ApplyStereoReverb(PcmBuffer source, float wetMix, float feedback)
    {
        int fs = source.SampleRate;
        var revL = new SchroederReverb(fs, feedback, 0);
        var revR = new SchroederReverb(fs, feedback, 23);
        var output = source.Clone();
        for (int i = 0; i < source.Frames; i++)
        {
            output.Left[i] = source.Left[i] + (revL.Process(source.Left[i]) * wetMix);
            output.Right[i] = source.Right[i] + (revR.Process(source.Right[i]) * wetMix);
        }

        return output;
    }

    private static void ApplySquaredTailFade(PcmBuffer buffer, float fadeSeconds)
    {
        int fadeFrames = Math.Min(buffer.Frames, (int)MathF.Round(fadeSeconds * buffer.SampleRate));
        for (int i = 0; i < fadeFrames; i++)
        {
            int index = buffer.Frames - fadeFrames + i;
            float u = i / (float)Math.Max(1, fadeFrames - 1);
            float gain = 1f - Envelopes.Smooth01(u);
            gain *= gain;
            buffer.Left[index] *= gain;
            if (buffer.IsStereo)
            {
                buffer.Right[index] *= gain;
            }
        }
    }
}
