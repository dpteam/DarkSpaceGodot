using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Синтез композита портального перехода (44100 Гц, стерео): absorb-райзер, hold-луп
/// с impact-ударом и release с хвостом 1.6 с.
/// </summary>
/// <remarks>Рецепты из <c>docs/audio-soundscape.md</c> §3.3. Все функции детерминированы.</remarks>
public static class PortalSynth
{
    /// <summary>Частота дискретизации портала, Гц.</summary>
    public const int SampleRate = 44100;

    /// <summary>Длительность absorb по умолчанию, с.</summary>
    public const float DefaultAbsorbSeconds = 0.35f;

    /// <summary>Длительность release по умолчанию, с.</summary>
    public const float DefaultReleaseSeconds = 0.35f;

    /// <summary>Длительность hold-лупа, с.</summary>
    public const float HoldLoopSeconds = 2.0f;

    /// <summary>Длительность реверб-хвоста release, с.</summary>
    public const float ReleaseTailSeconds = 1.6f;

    /// <summary>Пик absorb-стема, dBFS.</summary>
    public const float AbsorbPeakDb = -6f;

    /// <summary>Целевой RMS hold-лупа, dBFS.</summary>
    public const float HoldRmsDb = -14f;

    /// <summary>Потолок пика hold-лупа, dBFS.</summary>
    public const float HoldPeakCeilingDb = -2.5f;

    /// <summary>Пик impact, dBFS.</summary>
    public const float ImpactPeakDb = -4.5f;

    /// <summary>Пик release-стема, dBFS.</summary>
    public const float ReleasePeakDb = -5f;

    private const double TwoPi = Math.PI * 2.0;

    private static readonly float[] SparkCarriers = { 1568f, 2093f, 2637f, 3136f, 4186f };
    private static readonly float[] HoldSparkCarriers = { 2093f, 2637f, 3136f, 4180f, 5274f };
    private static readonly float[] ShimmerFrequencies = { 587.33f, 880.00f, 1174.66f, 1396.9f, 1760.0f, 2349.3f };
    private static readonly float[] ChorusFrom = { 587.33f, 880.00f, 1174.66f, 1396.9f };
    private static readonly float[] ChorusTo = { 293.66f, 440.00f, 587.33f, 698.46f };

    /// <summary>Рендерит стем A — поглощение (райзер + всасывание + саб + закрутка + искра + схлопывание).</summary>
    /// <param name="absorbSeconds">Длительность фазы поглощения, с (&gt; 0).</param>
    /// <returns>Стерео-буфер длиной <paramref name="absorbSeconds"/>, пик −6 dBFS, без затухания в конце.</returns>
    public static PcmBuffer Absorb(float absorbSeconds = DefaultAbsorbSeconds)
    {
        if (!float.IsFinite(absorbSeconds) || absorbSeconds <= 0f)
        {
            absorbSeconds = DefaultAbsorbSeconds;
        }

        int fs = SampleRate;
        int n = Math.Max(64, (int)MathF.Round(absorbSeconds * fs));
        float duration = n / (float)fs;
        var mix = PcmBuffer.Silence(fs, 2, n);
        ulong seed = AudioSeeds.PortalRoot;

        // 1. Райзер (reverse sweep): white+pink → BP, fc 180→4500 Гц, Q 1.5→9.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var nl = new NoiseGenerator(seed + 11UL, fs);
            var nr = new NoiseGenerator(seed + 12UL, fs);
            var fl = new Svf();
            var fr = new Svf();
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                double fc = 180.0 * Math.Pow(4500.0 / 180.0, Math.Pow(u, 1.4));
                double q = 1.5 + (7.5 * u);
                double g = Svf.G(fs, fc);
                double k = 1.0 / q;
                float env = (float)Math.Pow(u, 2.4);
                float srcL = (nl.NextWhite() * 0.5f) + nl.NextPink();
                float srcR = (nr.NextWhite() * 0.5f) + nr.NextPink();
                fl.Process(srcL, g, k, out _, out float bl, out _);
                fr.Process(srcR, g, k, out _, out float br, out _);
                layer.Left[i] = bl * env;
                layer.Right[i] = br * env;
            }

            PcmOps.NormalizePeak(layer, -8f);
            PcmOps.AddBuffer(mix, layer);
        }

        // 2. Всасывание (suction): brown → LP fc 90→1400 Гц, Q 0.9, env u^1.8.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var nl = new NoiseGenerator(seed + 21UL, fs);
            var nr = new NoiseGenerator(seed + 22UL, fs);
            var fl = new Svf();
            var fr = new Svf();
            const double k = 1.0 / 0.9;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                double fc = 90.0 * Math.Pow(1400.0 / 90.0, u);
                double g = Svf.G(fs, fc);
                float env = (float)Math.Pow(u, 1.8);
                fl.Process(nl.NextBrown(), g, k, out float ll, out _, out _);
                fr.Process(nr.NextBrown(), g, k, out float lr, out _, out _);
                layer.Left[i] = ll * env;
                layer.Right[i] = lr * env;
            }

            PcmOps.NormalizePeak(layer, -10f);
            PcmOps.AddBuffer(mix, layer);
        }

        // 3. Саб-подъём: sine 42·2^(0.9·a) Гц, env u².
        {
            var layer = new PcmBuffer(fs, 1, new float[n]);
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                float a = Envelopes.Smooth01(u);
                double freq = 42.0 * Math.Pow(2.0, 0.9 * a);
                phase += TwoPi * freq / fs;
                layer.Left[i] = (float)(Math.Sin(phase) * Math.Pow(u, 2.0));
            }

            PcmOps.NormalizePeak(layer, -8f);
            PcmOps.AddBuffer(mix, layer);
        }

        // 4. Закрутка (swirl): 4× saw с детюном, LP 2.2·f, вращающаяся панорама и AM.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            double[] detunes = { -9.0, -3.0, 3.0, 9.0 };
            double[] phases = new double[4];
            var filters = new Svf[4];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)fs;
                float u = i / (float)(n - 1);
                double vibrato = 0.15 * Math.Sin(TwoPi * ((3.0 * t) + (4.5 * t * t / duration)));
                double baseFreq = 55.0 * Math.Pow(2.0, (2.0 * Math.Pow(u, 1.5)) + vibrato);
                float am = (float)(1.0 - (0.35 * (0.5 + (0.5 * Math.Sin(TwoPi * ((4.0 * t) + (7.0 * t * t / duration)))))));
                float env = (float)Math.Pow(u, 2.6);
                double g = Svf.G(fs, 2.2 * baseFreq);
                for (int v = 0; v < 4; v++)
                {
                    double fv = baseFreq * Math.Pow(2.0, detunes[v] / 1200.0);
                    phases[v] += fv / fs;
                    float saw = Oscillators.Saw(phases[v], fv / fs);
                    filters[v].Process(saw, g, 1.0 / 2.5, out float lp, out _, out _);
                    float pan = (float)Math.Sin(TwoPi * u * (1.0 + (0.5 * v)) + (v * Math.PI * 0.5));
                    MixUtil.Pan(lp * env * am, pan, out float left, out float right);
                    layer.Left[i] += left * 0.5f;
                    layer.Right[i] += right * 0.5f;
                }
            }

            PcmOps.NormalizePeak(layer, -9f);
            PcmOps.AddBuffer(mix, layer);
        }

        // 5. Цифровая искра: пуассоновские FM-гранулы с интенсивностью 6 + 90·u³ гранул/с.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(seed + 51UL);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                double lambda = 6.0 + (90.0 * Math.Pow(u, 3.0));
                if (rng.NextDouble() < lambda / fs)
                {
                    float carrier = SparkCarriers[rng.NextInt(SparkCarriers.Length)] * (float)rng.NextDouble(0.94, 1.06);
                    double ratio = rng.NextBool() ? 2.0 : 3.0;
                    int length = (int)(rng.NextDouble(0.018, 0.040) * fs);
                    length = Math.Min(length, n - i);
                    float pan = (float)rng.NextDouble(-0.8, 0.8);
                    var grain = new PcmBuffer(fs, 1, new float[length]);
                    for (int j = 0; j < length; j++)
                    {
                        double gt = j / (double)fs;
                        double index = 1.5 * Math.Exp(-gt / 0.020);
                        double body = Math.Sin((TwoPi * carrier * gt) + (index * Math.Sin(TwoPi * ratio * carrier * gt)));
                        grain.Left[j] = (float)(body * Envelopes.Hann(j / (float)Math.Max(1, length - 1)) * Math.Pow(u, 3.0));
                    }

                    PcmOps.BitCrushInPlace(grain, 8, 2);
                    PcmOps.MixMonoIntoPan(layer, grain, 0.125f, pan, i);
                }
            }

            PcmOps.AddBuffer(mix, layer);
        }

        // 6. «Схлопывание»: white → HP 2 кГц на последних 40 мс, обрыв на пике.
        {
            int collapse = Math.Min(n, (int)(0.04f * fs));
            var layer = PcmBuffer.Silence(fs, 2, n);
            var nl = new NoiseGenerator(seed + 61UL, fs);
            var nr = new NoiseGenerator(seed + 62UL, fs);
            var hl = new OnePole();
            var hr = new OnePole();
            float a = OnePole.Coefficient(fs, 2000f);
            for (int i = 0; i < collapse; i++)
            {
                float ramp = i / (float)Math.Max(1, collapse - 1);
                int index = n - collapse + i;
                layer.Left[index] = hl.HighPass(nl.NextWhite(), a) * ramp;
                layer.Right[index] = hr.HighPass(nr.NextWhite(), a) * ramp;
            }

            PcmOps.NormalizePeak(layer, -12f);
            PcmOps.AddBuffer(mix, layer);
        }

        PcmOps.SaturateInPlace(mix, 1.2f);
        PcmOps.RemoveDc(mix);
        PcmOps.NormalizePeak(mix, AbsorbPeakDb);
        return mix;
    }

    /// <summary>Рендерит стем B (луп) — 2-секундный бесшовный hold-дрон с шиммером, воздухом и искрой.</summary>
    /// <returns>Стерео-буфер 2.0 с, бесшовный, RMS −14 dBFS.</returns>
    public static PcmBuffer HoldLoop()
    {
        int fs = SampleRate;
        int n = (int)MathF.Round(HoldLoopSeconds * fs);
        var mix = PcmBuffer.Silence(fs, 2, n);
        ulong seed = AudioSeeds.PortalRoot;

        // Саб-дрон: пары синусов с биениями 0.5 Гц (целое число циклов за 2 с) → LP 220 Гц → AM.
        {
            var layer = new PcmBuffer(fs, 1, new float[n]);
            (double F, double Weight)[] partials =
            {
                (36.5, 0.9), (37.0, 0.9), (73.5, 0.8), (74.0, 0.8), (110.0, 0.6),
                (146.5, 0.5), (147.5, 0.5), (147.0, 0.45),
            };
            double[] steps = new double[partials.Length];
            for (int p = 0; p < partials.Length; p++)
            {
                double cycles = Math.Max(1.0, Math.Round(partials[p].F * HoldLoopSeconds));
                steps[p] = TwoPi * cycles / n;
            }

            var filter = new Svf();
            double g = Svf.G(fs, 220.0);
            const double k = 1.0 / 1.0;
            // Короткий прогрев на «предыстории» периодического сигнала даёт установившееся состояние SVF на шве.
            const int Warmup = 4096;
            for (int s = -Warmup; s < n; s++)
            {
                double raw = 0.0;
                for (int p = 0; p < partials.Length; p++)
                {
                    raw += Math.Sin(steps[p] * s) * partials[p].Weight;
                }

                filter.Process((float)raw, g, k, out float lp, out _, out _);
                if (s >= 0)
                {
                    double amDb = 0.8 * Math.Sin(TwoPi * s / n);
                    layer.Left[s] = lp * (float)Math.Pow(10.0, amDb / 20.0);
                }
            }

            PcmOps.NormalizeRms(layer, -16f);
            PcmOps.AddBuffer(mix, layer);
        }

        // Хоровой шиммер: 6 синусов с вибрато (целые циклы) и AM (целые циклы).
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(seed + 71UL);
            for (int p = 0; p < ShimmerFrequencies.Length; p++)
            {
                double cycles = Math.Max(1.0, Math.Round(ShimmerFrequencies[p] * HoldLoopSeconds));
                int vibCycles = p % 2 == 0 ? 11 : 12; // 5.5 / 6.0 Гц за 2 с
                double vibHz = vibCycles / (double)HoldLoopSeconds;
                double beta = 0.0046 * ShimmerFrequencies[p] / vibHz;
                int amCycles = 1 + (p % 3);
                double phi = rng.NextDouble() * TwoPi;
                double phi2 = rng.NextDouble() * TwoPi;
                float pan = -0.8f + (1.6f * (p / (float)(ShimmerFrequencies.Length - 1)));
                double panAngle = (pan + 1.0) * Math.PI * 0.25;
                float panL = (float)Math.Cos(panAngle);
                float panR = (float)Math.Sin(panAngle);
                for (int i = 0; i < n; i++)
                {
                    double vibrato = beta * Math.Sin((TwoPi * vibCycles * i / n) + phi);
                    double am = 0.5 + (0.5 * Math.Sin((TwoPi * amCycles * i / n) + phi2));
                    float sample = (float)(Math.Sin((TwoPi * cycles * i / n) + vibrato) * am);
                    layer.Left[i] += sample * panL;
                    layer.Right[i] += sample * panR;
                }
            }

            PcmOps.NormalizeRms(layer, -28f);
            PcmOps.AddBuffer(mix, layer);
        }

        // Воздух: white → HP 3 кГц → LP 9 кГц, AM 1 цикл, кроссфейд 0.4 с.
        {
            int fade = (int)(0.4f * fs);
            var noiseLayer = PcmBuffer.Silence(fs, 2, n + fade);
            var nl = new NoiseGenerator(seed + 81UL, fs);
            var nr = new NoiseGenerator(seed + 82UL, fs);
            var hl = new OnePole();
            var hr = new OnePole();
            var ll = new OnePole();
            var lr = new OnePole();
            float aHp = OnePole.Coefficient(fs, 3000f);
            float aLp = OnePole.Coefficient(fs, 9000f);
            for (int i = 0; i < n + fade; i++)
            {
                double am = 0.8 + (0.2 * Math.Sin(TwoPi * i / n));
                float left = ll.LowPass(hl.HighPass(nl.NextWhite(), aHp), aLp);
                float right = lr.LowPass(hr.HighPass(nr.NextWhite(), aHp), aLp);
                noiseLayer.Left[i] = left * (float)am;
                noiseLayer.Right[i] = right * (float)am;
            }

            PcmBuffer looped = LoopTools.MakeSeamless(noiseLayer, n, fade);
            PcmOps.NormalizeRms(looped, -36f);
            PcmOps.AddBuffer(mix, looped);
        }

        // «Менгер-искра»: 16 шагов по 0.125 с, вероятность 0.55, пинг-понг панорама.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(seed + 91UL);
            const int steps = 16;
            int stepFrames = n / steps;
            for (int step = 0; step < steps; step++)
            {
                if (!rng.NextBool(0.55))
                {
                    continue;
                }

                float carrier = HoldSparkCarriers[rng.NextInt(HoldSparkCarriers.Length)];
                int length = (int)(rng.NextDouble(0.025, 0.045) * fs);
                float pan = (step % 2 == 0) ? 0.7f : -0.7f;
                int start = step * stepFrames + rng.NextInt(Math.Max(1, stepFrames - length));
                var grain = new PcmBuffer(fs, 1, new float[length]);
                for (int j = 0; j < length; j++)
                {
                    double gt = j / (double)fs;
                    double index = 1.2 * Math.Exp(-gt / 0.015);
                    double body = Math.Sin((TwoPi * carrier * gt) + (index * Math.Sin(TwoPi * 2.0 * carrier * gt)));
                    grain.Left[j] = (float)(body * Envelopes.Hann(j / (float)Math.Max(1, length - 1)));
                }

                PcmOps.BitCrushInPlace(grain, 8, 2);
                PcmOps.MixMonoIntoPan(layer, grain, 0.1f, pan, start, wrap: true);
            }

            PcmOps.AddBuffer(mix, layer);
        }

        PcmOps.RemoveDcByMean(mix);
        PcmOps.NormalizeRmsWithPeakLimit(mix, HoldRmsDb, HoldPeakCeilingDb);
        return mix;
    }

    /// <summary>Рендерит одноразовый impact: саб-бум 72→42 Гц + шумовой всплеск + реверб-хвост.</summary>
    /// <returns>Стерео-буфер 1.0 с, пик −4.5 dBFS.</returns>
    public static PcmBuffer Impact()
    {
        int fs = SampleRate;
        int n = (int)(1.0f * fs);
        var dry = PcmBuffer.Silence(fs, 2, n);
        ulong seed = AudioSeeds.PortalRoot;

        // Саб-бум: 72→42 Гц за 0.25 с, ED τ 0.18 с.
        {
            var boom = new PcmBuffer(fs, 1, new float[n]);
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)fs;
                float u = MathF.Min(1f, t / 0.25f);
                double freq = Envelopes.ExpGlide(72f, 42f, u);
                phase += TwoPi * freq / fs;
                float attack = MathF.Min(1f, t / 0.002f);
                boom.Left[i] = (float)(Math.Sin(phase) * Envelopes.ExpDecay(t, 0.18f) * attack);
            }

            PcmOps.NormalizePeak(boom, -4f);
            PcmOps.AddBuffer(dry, boom);
        }

        // Шумовой всплеск: white → BP fc 3000→400 Гц за 0.2 с, ED τ 0.07 с.
        {
            var burst = PcmBuffer.Silence(fs, 2, n);
            var nl = new NoiseGenerator(seed + 111UL, fs);
            var nr = new NoiseGenerator(seed + 112UL, fs);
            var fl = new Svf();
            var fr = new Svf();
            const double k = 1.0 / 1.2;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)fs;
                float u = MathF.Min(1f, t / 0.2f);
                double fc = Envelopes.ExpGlide(3000f, 400f, u);
                double g = Svf.G(fs, fc);
                float env = MathF.Min(1f, t / 0.002f) * Envelopes.ExpDecay(t, 0.07f);
                fl.Process(nl.NextWhite(), g, k, out _, out float bl, out _);
                fr.Process(nr.NextWhite(), g, k, out _, out float br, out _);
                burst.Left[i] = bl * env;
                burst.Right[i] = br * env;
            }

            PcmOps.NormalizePeak(burst, -10f);
            PcmOps.AddBuffer(dry, burst);
        }

        // Реверб-хвост.
        var output = dry.Clone();
        var revL = new SchroederReverb(fs, 0.86f, 0, 3200f);
        var revR = new SchroederReverb(fs, 0.86f, 23, 3200f);
        for (int i = 0; i < n; i++)
        {
            float wl = revL.Process(dry.Left[i]);
            float wr = revR.Process(dry.Right[i]);
            output.Left[i] = dry.Left[i] + (wl * 0.35f);
            output.Right[i] = dry.Right[i] + (wr * 0.35f);
        }

        ApplyTailFade(output, 0.35f, squared: true);
        PcmOps.NormalizePeak(output, ImpactPeakDb);
        return output;
    }

    /// <summary>Рендерит стем C — раскрытие: нисходящий wash, мягкий бум, хоровой спуск, искра, хвост.</summary>
    /// <param name="releaseSeconds">Длительность фазы раскрытия, с (по умолчанию 0.35).</param>
    /// <returns>Стерео-буфер длиной R + 1.6 с, пик −5 dBFS, к концу хвост затухает.</returns>
    public static PcmBuffer Release(float releaseSeconds = DefaultReleaseSeconds)
    {
        if (!float.IsFinite(releaseSeconds) || releaseSeconds <= 0f)
        {
            releaseSeconds = DefaultReleaseSeconds;
        }

        int fs = SampleRate;
        int releaseFrames = Math.Max(64, (int)MathF.Round(releaseSeconds * fs));
        int tailFrames = (int)MathF.Round(ReleaseTailSeconds * fs);
        int n = releaseFrames + tailFrames;
        float r = releaseSeconds;
        var mix = PcmBuffer.Silence(fs, 2, n);
        ulong seed = AudioSeeds.PortalRoot;

        // 1. Нисходящий wash: white+pink → BP fc 4800→240 Гц, Q 2.0→0.8, env = min(1,40u)·(1−u)^1.5.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var nl = new NoiseGenerator(seed + 201UL, fs);
            var nr = new NoiseGenerator(seed + 202UL, fs);
            var fl = new Svf();
            var fr = new Svf();
            for (int i = 0; i < releaseFrames; i++)
            {
                float t = i / (float)fs;
                float u = Math.Clamp(t / r, 0f, 1f);
                double fc = 4800.0 * Math.Pow(240.0 / 4800.0, Math.Pow(u, 0.8));
                double q = 2.0 - (1.2 * u);
                double g = Svf.G(fs, fc);
                double k = 1.0 / q;
                float env = MathF.Min(1f, 40f * u) * (float)Math.Pow(1.0 - u, 1.5);
                float srcL = (nl.NextWhite() * 0.6f) + nl.NextPink();
                float srcR = (nr.NextWhite() * 0.6f) + nr.NextPink();
                fl.Process(srcL, g, k, out _, out float bl, out _);
                fr.Process(srcR, g, k, out _, out float br, out _);
                layer.Left[i] = bl * env;
                layer.Right[i] = br * env;
            }

            PcmOps.NormalizePeak(layer, -9f);
            PcmOps.AddBuffer(mix, layer);
        }

        // 2. Мягкий бум: sine 60→34 Гц за 0.35 с + brown → LP 140 Гц, ED τ 0.45 с.
        {
            var layer = new PcmBuffer(fs, 1, new float[n]);
            double phase = 0.0;
            var lp = new Svf();
            var brown = new NoiseGenerator(seed + 211UL, fs);
            double g = Svf.G(fs, 140.0);
            const double k = 1.0 / 0.9;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)fs;
                float u = MathF.Min(1f, t / 0.35f);
                double freq = Envelopes.ExpGlide(60f, 34f, u);
                phase += TwoPi * freq / fs;
                lp.Process(brown.NextBrown(), g, k, out float lpOut, out _, out _);
                float env = Envelopes.ExpDecay(t, 0.45f) * MathF.Min(1f, t / 0.003f);
                layer.Left[i] = ((float)Math.Sin(phase) + (lpOut * 0.5f)) * env;
            }

            PcmOps.NormalizePeak(layer, -5f);
            PcmOps.AddBuffer(mix, layer);
        }

        // 3. Хоровой спуск: 4 голоса sine/tri с expGlide за R, вибрато 5.5 Гц ±6 центов, reverb wet 0.5.
        var reverbL = new SchroederReverb(fs, 0.84f, 0, 3000f);
        var reverbR = new SchroederReverb(fs, 0.84f, 23, 3000f);
        var reverbSend = PcmBuffer.Silence(fs, 2, n);
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            for (int v = 0; v < ChorusFrom.Length; v++)
            {
                double phase = 0.0;
                float pan = -0.5f + (v * (1.0f / 3.0f));
                double panAngle = (pan + 1.0) * Math.PI * 0.25;
                float panL = (float)Math.Cos(panAngle);
                float panR = (float)Math.Sin(panAngle);
                float envTau = MathF.Max(0.5f * r, 0.16f);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)fs;
                    float u = Math.Clamp(t / r, 0f, 1f);
                    double freq = Envelopes.ExpGlide(ChorusFrom[v], ChorusTo[v], u);
                    phase += TwoPi * freq / fs;
                    double vibBeta = 0.00346 * freq / 5.5;
                    double vib = vibBeta * Math.Sin(TwoPi * 5.5 * t);
                    double osc = (v % 2 == 0) ? Math.Sin(phase + vib) : Oscillators.Triangle((phase + vib) / TwoPi);
                    float env = MathF.Min(1f, t / 0.01f) * Envelopes.ExpDecay(t, envTau);
                    float sample = (float)(osc * env);
                    layer.Left[i] += sample * panL;
                    layer.Right[i] += sample * panR;
                }
            }

            PcmOps.NormalizePeak(layer, -16f);
            PcmOps.AddBuffer(reverbSend, layer);
        }

        // 4. Затухающая искра: λ(u) = 60·(1−u)^2.5, высоты carrier·2^(−0.5u), обрыв к u = 0.8.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(seed + 221UL);
            int sparkFrames = (int)(0.8f * releaseFrames);
            for (int i = 0; i < sparkFrames; i++)
            {
                float u = i / (float)sparkFrames;
                double lambda = 60.0 * Math.Pow(1.0 - u, 2.5);
                if (rng.NextDouble() >= lambda / fs)
                {
                    continue;
                }

                float carrier = SparkCarriers[rng.NextInt(SparkCarriers.Length)] * (float)Math.Pow(2.0, -0.5 * u);
                int length = (int)(rng.NextDouble(0.020, 0.045) * fs);
                length = Math.Min(length, n - i);
                float pan = (float)rng.NextDouble(-0.8, 0.8);
                var grain = new PcmBuffer(fs, 1, new float[length]);
                for (int j = 0; j < length; j++)
                {
                    double gt = j / (double)fs;
                    double index = 1.5 * Math.Exp(-gt / 0.020);
                    double body = Math.Sin((TwoPi * carrier * gt) + (index * Math.Sin(TwoPi * 2.0 * carrier * gt)));
                    grain.Left[j] = (float)(body * Envelopes.Hann(j / (float)Math.Max(1, length - 1)));
                }

                PcmOps.BitCrushInPlace(grain, 8, 2);
                PcmOps.MixMonoIntoPan(layer, grain, 0.08f, pan, i);
            }

            PcmOps.AddBuffer(mix, layer);
        }

        // 5. «Прибытие»: FM-колокол D5 + A5 на u = 0.55.
        {
            int start = (int)(0.55f * releaseFrames);
            int length = Math.Min(n - start, (int)(1.0f * fs));
            var layer = PcmBuffer.Silence(fs, 2, n);
            float[] bells = { 587.33f, 880.0f };
            for (int b = 0; b < bells.Length; b++)
            {
                var bell = new PcmBuffer(fs, 1, new float[length]);
                for (int j = 0; j < length; j++)
                {
                    double gt = j / (double)fs;
                    double carrier = bells[b];
                    double index = 1.0 * Math.Exp(-gt / 0.15);
                    double body = Math.Sin((TwoPi * carrier * gt) + (index * Math.Sin(TwoPi * 3.0 * carrier * gt)));
                    bell.Left[j] = (float)(body * Math.Exp(-gt / 0.8));
                }

                PcmOps.MixMonoIntoPan(layer, bell, 1f, b == 0 ? -0.3f : 0.3f, start);
            }

            PcmOps.NormalizePeak(layer, -18f);
            PcmOps.AddBuffer(reverbSend, layer);
        }

        // Хор и колокол «Прибытия» идут в общий реверб-посыл (один проход на оба слоя).
        PcmOps.AddBuffer(mix, reverbSend);
        AddReverbToMix(mix, reverbSend, reverbL, reverbR, 0.5f);

        // Финальное затухание хвоста (квадратичное, 0.7 с) и DC-блокировка.
        ApplyTailFade(mix, 0.7f, squared: true);
        PcmOps.RemoveDc(mix);
        PcmOps.NormalizePeak(mix, ReleasePeakDb);
        return mix;
    }

    private static void AddReverbToMix(PcmBuffer mix, PcmBuffer source, SchroederReverb left, SchroederReverb right, float wetMix)
    {
        for (int i = 0; i < mix.Frames && i < source.Frames; i++)
        {
            float wl = left.Process(source.Left[i]);
            float wr = right.Process(source.Right[i]);
            mix.Left[i] += wl * wetMix;
            mix.Right[i] += wr * wetMix;
        }
    }

    private static void ApplyTailFade(PcmBuffer buffer, float fadeSeconds, bool squared)
    {
        int fadeFrames = Math.Min(buffer.Frames, (int)MathF.Round(fadeSeconds * buffer.SampleRate));
        for (int i = 0; i < fadeFrames; i++)
        {
            int index = buffer.Frames - fadeFrames + i;
            float u = i / (float)Math.Max(1, fadeFrames - 1);
            float gain = 1f - Envelopes.Smooth01(u);
            if (squared)
            {
                gain *= gain;
            }

            buffer.Left[index] *= gain;
            if (buffer.IsStereo)
            {
                buffer.Right[index] *= gain;
            }
        }
    }
}
