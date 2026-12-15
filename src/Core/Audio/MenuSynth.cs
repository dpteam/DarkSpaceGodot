using System;
using System.Runtime.CompilerServices;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Синтез эмбиента главного меню: 48-секундный бесшовный evolving-пэд/дрон/шиммер
/// (44100 Гц, стерео, целевой RMS −24 dBFS, пик ≤ −12 dBFS).
/// </summary>
/// <remarks>
/// Все тональные и LFO-слои замкнуты целым числом циклов за луп, шумовые слои склеены
/// равномощным кроссфейдом 2 с, редкие FM-пинги и «радио-вздохи» разложены по кругу.
/// Тяжёлый рендер (≈ 2 млн кадров) рассчитан на фоновый поток, не на главный.
/// </remarks>
public static class MenuSynth
{
    /// <summary>Частота дискретизации, Гц.</summary>
    public const int SampleRate = 44100;

    /// <summary>Длительность лупа, с.</summary>
    public const float DurationSeconds = 48f;

    /// <summary>Целевой RMS готового лупа, dBFS.</summary>
    public const float TargetRmsDb = -24f;

    /// <summary>Потолок пика готового лупа, dBFS.</summary>
    public const float PeakCeilingDb = -12f;

    private const double TwoPi = Math.PI * 2.0;
    private const int ControlBlock = 64;

    private static readonly float[] PadFrequencies = { 73.42f, 110.00f, 146.83f, 174.61f, 329.63f };
    private static readonly float[] PadRmsDb = { -20f, -23f, -24f, -26f, -32f };
    private static readonly int[] PadLfoCycles = { 1, 2, 3, 2, 3 };
    private static readonly float[] PadLfoPhases = { 0f, 1.7f, 3.1f, 4.4f, 5.3f };
    private static readonly float[] ShimmerFrequencies = { 587.33f, 880.00f, 1174.66f, 1396.9f, 1760.0f, 2349.3f };
    private static readonly float[] PingFrequencies = { 587.33f, 880.00f, 1174.66f, 1396.9f, 1760.0f };

    /// <summary>
    /// Рендерит луп эмбиента меню.
    /// </summary>
    /// <param name="seed">Сид (сид мира/планеты); 0 — корневой сид меню.</param>
    /// <param name="durationSeconds">
    /// Длительность лупа, с (по умолчанию 48; короткое значение, например 8 с, используется для
    /// быстрого превью-лупа, пока полный луп считается в фоне).
    /// </param>
    /// <returns>Стерео-буфер длиной <paramref name="durationSeconds"/>, бесшовный, RMS ≈ −24 dBFS, пик ≤ −12 dBFS.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static PcmBuffer MenuAmbience(ulong seed = 0, float durationSeconds = DurationSeconds)
    {
        int fs = SampleRate;
        double loop = float.IsFinite(durationSeconds) ? Math.Clamp((double)durationSeconds, 4.0, 120.0) : DurationSeconds;
        int n = (int)Math.Round(loop * fs);
        ulong derived = AudioSeeds.Menu(seed);
        var mix = PcmBuffer.Silence(fs, 2, n);

        // 1. Саб-дрон D1 (моно, центр).
        var sub = new PcmBuffer(fs, 1, new float[n]);
        double subCycles = Math.Round(36.71 * loop);
        for (int i = 0; i < n; i++)
        {
            double phase = subCycles * i / n;
            double am = 0.55 + (0.45 * FastMath.SinCycles(i / (double)n));
            sub.Left[i] = FastMath.SinCycles(phase) * (float)am;
        }

        AddRmsLayer(mix, sub, -27f, seedOffset: 1);

        // 2. Дрон-пэд: 5 нот, каждая — 2 расстроенные пилы + синус октавой ниже через SVF LP.
        for (int note = 0; note < PadFrequencies.Length; note++)
        {
            PcmBuffer layer = RenderPadNote(
                fs,
                n,
                loop,
                PadFrequencies[note],
                PadRmsDb[note],
                PadLfoCycles[note],
                PadLfoPhases[note],
                derived + (ulong)(note * 7919 + 17));
            PcmOps.NormalizeRms(layer, PadRmsDb[note]);
            PcmOps.AddBuffer(mix, layer, 1f);
        }

        // 3. Шумовая дымка: pink → BP(520 ± 180 Гц, Q 1.2), AM 2 цикла, стерео-декорреляция.
        {
            int fade = Math.Min(2 * fs, n / 3);
            var noiseLayer = PcmBuffer.Silence(fs, 2, n + fade);
            var noiseL = new NoiseGenerator(derived + 101UL, fs);
            var noiseR = new NoiseGenerator(derived + 202UL, fs);
            var filterL = new Svf();
            var filterR = new Svf();
            const double k = 1.0 / 1.2;
            const double amPhase = 0.7 / TwoPi;
            double a1 = 0.0, a2 = 0.0, a3 = 0.0;
            for (int i = 0; i < n + fade; i++)
            {
                if ((i % 256) == 0)
                {
                    double fc = 520.0 + (180.0 * FastMath.SinCycles(i / ((double)fs * loop)));
                    double g = Svf.G(fs, fc);
                    Svf.Prepare(g, k, out a1, out a2, out a3);
                }

                float am = 1f + (0.22f * FastMath.SinCycles((2.0 * i / ((double)fs * loop)) + amPhase));
                filterL.ProcessPrecomputed(noiseL.NextPink(), a1, a2, a3, k, out _, out float bl, out _);
                filterR.ProcessPrecomputed(noiseR.NextPink(), a1, a2, a3, k, out _, out float br, out _);
                noiseLayer.Left[i] = bl * am;
                noiseLayer.Right[i] = br * am;
            }

            PcmBuffer looped = LoopTools.MakeSeamless(noiseLayer, n, fade);
            PcmOps.NormalizeRms(looped, -34f);
            PcmOps.AddBuffer(mix, looped, 1f);
        }

        // 4. Шиммер: 6 синус-партиалов с AM (целые циклы) и панорамой.
        {
            var shimmer = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(derived + 303UL);
            for (int p = 0; p < ShimmerFrequencies.Length; p++)
            {
                double cycles = Math.Max(1.0, Math.Round(ShimmerFrequencies[p] * loop));
                int amCycles = 3 + (p % 5); // 3..7 циклов
                double amPhase = rng.NextDouble();
                float pan = -0.7f + (1.4f * (p / (float)(ShimmerFrequencies.Length - 1)));
                double panAngle = (pan + 1.0) * Math.PI * 0.25;
                float panL = (float)Math.Cos(panAngle);
                float panR = (float)Math.Sin(panAngle);
                float amp = 1f / (1f + (0.35f * p));
                double carrierPhase = 0.0;
                double carrierStep = cycles / n;
                for (int i = 0; i < n; i++)
                {
                    double am = 0.5 + (0.5 * FastMath.SinCycles((amCycles * (double)i / n) + amPhase));
                    float sample = FastMath.SinCycles(carrierPhase) * (float)(am * amp);
                    carrierPhase += carrierStep;
                    if (carrierPhase >= 1.0)
                    {
                        carrierPhase -= 1.0;
                    }

                    shimmer.Left[i] += sample * panL;
                    shimmer.Right[i] += sample * panR;
                }
            }

            PcmOps.NormalizeRms(shimmer, -32f);
            PcmOps.AddBuffer(mix, shimmer, 1f);
        }

        // 5. Редкие FM-пинги (≈ 12 за луп), разложены по кругу с переносом хвостов.
        {
            var pings = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(derived + 404UL);
            int count = Math.Max(2, (int)MathF.Round(12f * (float)(loop / DurationSeconds)));
            for (int e = 0; e < count; e++)
            {
                float carrier = PingFrequencies[rng.NextInt(PingFrequencies.Length)];
                double cents = rng.NextDouble(-5.0, 5.0);
                double freq = carrier * Math.Pow(2.0, cents / 1200.0);
                double tau = rng.NextDouble(0.9, 1.4);
                float pan = (float)rng.NextDouble(-0.6, 0.6);
                int start = (int)(((e + rng.NextDouble()) / count) * n);
                int length = Math.Min(n, (int)(4.0 * fs));
                var ping = new PcmBuffer(fs, 1, new float[length]);
                double carrierPhase = 0.0;
                double modPhase = 0.0;
                double carrierStep = freq / fs;
                double modStep = 3.0 * freq / fs;
                double index = 1.5;
                double indexDecay = Math.Exp(-1.0 / (0.15 * fs));
                double envelope = 1.0;
                double envelopeDecay = Math.Exp(-1.0 / (tau * fs));
                for (int i = 0; i < length; i++)
                {
                    float modSin = FastMath.SinCycles(modPhase);
                    float body = FastMath.SinCycles(carrierPhase + ((index / TwoPi) * modSin));
                    ping.Left[i] = body * (float)envelope;
                    carrierPhase += carrierStep;
                    modPhase += modStep;
                    if (modPhase >= 1.0)
                    {
                        modPhase -= 1.0;
                    }

                    if (carrierPhase >= 1.0)
                    {
                        carrierPhase -= 1.0;
                    }

                    index *= indexDecay;
                    envelope *= envelopeDecay;
                }

                PcmOps.MixMonoIntoPan(pings, ping, 1f, pan, start, wrap: true);
            }

            PcmOps.NormalizePeak(pings, -24f);
            PcmOps.AddBuffer(mix, pings, 1f);
        }

        // 6. Далёкие «радио-вздохи»: 3 коротких нисходящих вистлера.
        {
            var sighs = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(derived + 505UL);
            int sighCount = Math.Max(1, (int)MathF.Round(3f * (float)(loop / DurationSeconds)));
            for (int e = 0; e < sighCount; e++)
            {
                float pan = (float)rng.NextDouble(-0.6, 0.6);
                int start = (int)(((e + 0.35 + rng.NextDouble()) / sighCount) * n) % n;
                int length = (int)(0.25f * fs);
                var sigh = new PcmBuffer(fs, 1, new float[length]);
                double fmax = rng.NextDouble(1800.0, 2600.0);
                double tau = rng.NextDouble(0.05, 0.09);
                double phase = 0.0;
                var hp = new OnePole();
                float aHp = OnePole.Coefficient(fs, 500f);
                for (int i = 0; i < length; i++)
                {
                    double t = i / (double)fs;
                    double freq = fmax * Math.Pow(tau / (t + tau), 2.0);
                    phase += TwoPi * freq / fs;
                    float env = Envelopes.Hann((float)(t / 0.25)) * (float)Math.Sqrt(tau / (t + tau));
                    float raw = (float)(Math.Sin(phase) * env);
                    sigh.Left[i] = hp.HighPass(raw, aHp);
                }

                PcmOps.MixMonoIntoPan(sighs, sigh, 1f, pan, start, wrap: true);
            }

            PcmOps.NormalizePeak(sighs, -40f);
            PcmOps.AddBuffer(mix, sighs, 1f);
        }

        PcmOps.RemoveDcByMean(mix);
        PcmOps.NormalizeRmsWithPeakLimit(mix, TargetRmsDb, PeakCeilingDb);
        return mix;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static PcmBuffer RenderPadNote(
        int fs,
        int n,
        double loop,
        float frequency,
        float targetRmsDb,
        int lfoCycles,
        float lfoPhase,
        ulong seed)
    {
        _ = targetRmsDb;
        _ = seed;
        var layer = new PcmBuffer(fs, 1, new float[n]);
        double baseCycles = frequency * loop;
        double cents = 6.0 / 1200.0;
        double cyclesUp = Math.Max(1.0, Math.Round(baseCycles * Math.Pow(2.0, cents)));
        double cyclesDown = Math.Max(1.0, Math.Round(baseCycles * Math.Pow(2.0, -cents)));
        double subCycles = Math.Max(1.0, Math.Round(baseCycles * 0.5));
        double dtUp = cyclesUp / n;
        double dtDown = cyclesDown / n;

        // Прогрев фильтра на «предыстории» периодического сигнала: к началу записи SVF уже
        // в установившемся состоянии, поэтому шов лупа не даёт щелчка.
        const int Warmup = 2048;
        double pUp = -((cyclesUp * Warmup) / n) % 1.0;
        if (pUp < 0.0)
        {
            pUp += 1.0;
        }

        double pDown = -((cyclesDown * Warmup) / n) % 1.0;
        if (pDown < 0.0)
        {
            pDown += 1.0;
        }

        double subPhase = -(subCycles * Warmup / n) % 1.0;
        if (subPhase < 0.0)
        {
            subPhase += 1.0;
        }

        double subStep = subCycles / n;
        double lfoPhase01 = lfoPhase / TwoPi;
        double amPhase01 = lfoPhase01 + (1.2 / TwoPi);
        var filter = new Svf();
        const double k = 1.0 / 1.3;
        double a1 = 0.0, a2 = 0.0, a3 = 0.0;

        for (int s = -Warmup; s < n; s++)
        {
            if (((s + Warmup) % ControlBlock) == 0)
            {
                double lfo = 0.5 + (0.5 * FastMath.SinCycles((lfoCycles * (double)s / n) + lfoPhase01));
                double fc = 380.0 + (220.0 * lfo);
                Svf.Prepare(Svf.G(fs, fc), k, out a1, out a2, out a3);
            }

            float s1 = Oscillators.Saw(pUp, dtUp);
            float s2 = Oscillators.Saw(pDown, dtDown);
            pUp += dtUp;
            if (pUp >= 1.0)
            {
                pUp -= 1.0;
            }

            pDown += dtDown;
            if (pDown >= 1.0)
            {
                pDown -= 1.0;
            }

            float sub = 0.5f * FastMath.SinCycles(subPhase);
            subPhase += subStep;
            if (subPhase >= 1.0)
            {
                subPhase -= 1.0;
            }

            float raw = ((s1 + s2) * 0.5f) + (sub * 0.6f);
            filter.ProcessPrecomputed(raw, a1, a2, a3, k, out float lp, out _, out _);
            if (s >= 0)
            {
                double am = 1.0 + (0.30 * FastMath.SinCycles((lfoCycles * (double)s / n) + amPhase01));
                layer.Left[s] = (float)(lp * am);
            }
        }

        return layer;
    }

    private static void AddRmsLayer(PcmBuffer mix, PcmBuffer layer, float rmsDb, ulong seedOffset)
    {
        _ = seedOffset;
        PcmOps.NormalizeRms(layer, rmsDb);
        PcmOps.AddBuffer(mix, layer, 1f);
    }
}
