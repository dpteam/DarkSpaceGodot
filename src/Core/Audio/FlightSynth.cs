using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Синтез звуков полёта (база для следующей фазы): гул кабины 8 с и якорь тяги двигателя 4 с
/// (32000 Гц, стерео, бесшовные лупы).
/// </summary>
public static class FlightSynth
{
    /// <summary>Частота дискретизации полётных лупов, Гц.</summary>
    public const int SampleRate = 32000;

    /// <summary>Длительность лупа гула кабины, с.</summary>
    public const float CockpitHumSeconds = 8.0f;

    /// <summary>Целевой RMS гула кабины, dBFS.</summary>
    public const float CockpitHumRmsDb = -34f;

    /// <summary>Длительность лупа двигателя, с.</summary>
    public const float EngineLoopSeconds = 4.0f;

    private const double TwoPi = Math.PI * 2.0;

    /// <summary>Рендерит бесшовный луп гула кабины (8 с, 32000 Гц, стерео, RMS −34 dBFS).</summary>
    /// <returns>Стерео-буфер 8 с.</returns>
    public static PcmBuffer CockpitHumLoop()
    {
        int fs = SampleRate;
        int n = (int)MathF.Round(CockpitHumSeconds * fs);
        float loop = CockpitHumSeconds;
        ulong seed = AudioSeeds.FlightRoot;
        var mix = PcmBuffer.Silence(fs, 2, n);
        int fade = (int)(0.8 * fs);

        // 1. Электросеть: 55/110/165/220 Гц парами с расстройкой на целое число циклов (0.125–0.25 Гц биений).
        {
            var layer = new PcmBuffer(fs, 1, new float[n]);
            (double F, double RmsDb, double BeatCycles)[] tones =
            {
                (55.0, -30.0, 1.0),
                (110.0, -34.0, 2.0),
                (165.0, -38.0, 2.0),
                (220.0, -42.0, 1.0),
            };
            foreach ((double f, double rmsDb, double beat) in tones)
            {
                double baseCycles = Math.Round(f * loop);
                double amp = Math.Pow(10.0, rmsDb / 20.0) * Math.Sqrt(2.0) * 0.5;
                double stepA = TwoPi * (baseCycles - (beat * 0.5)) / n;
                double stepB = TwoPi * (baseCycles + (beat * 0.5)) / n;
                for (int i = 0; i < n; i++)
                {
                    layer.Left[i] += (float)((Math.Sin(stepA * i) + Math.Sin(stepB * i)) * amp);
                }
            }

            PcmOps.AddBuffer(mix, layer);
        }

        // 2. Вентиляция: pink → LP 320 Гц Q0.7, AM 1 цикл ±1.5 дБ, ширина 0.3.
        {
            var layer = PcmBuffer.Silence(fs, 2, n + fade);
            var common = new NoiseGenerator(seed + 11UL, fs);
            var ownL = new NoiseGenerator(seed + 12UL, fs);
            var ownR = new NoiseGenerator(seed + 13UL, fs);
            var fl = new Svf();
            var fr = new Svf();
            double g = Svf.G(fs, 320.0);
            const double k = 1.0 / 0.7;
            for (int i = 0; i < n + fade; i++)
            {
                double am = 1.0 + (0.19 * Math.Sin(TwoPi * i / n));
                float c = common.NextPink();
                float pinkL = (c * 0.9f) + (ownL.NextPink() * 0.3f);
                float pinkR = (c * 0.9f) + (ownR.NextPink() * 0.3f);
                fl.Process(pinkL, g, k, out float ll, out _, out _);
                fr.Process(pinkR, g, k, out float lr, out _, out _);
                layer.Left[i] = ll * (float)am;
                layer.Right[i] = lr * (float)am;
            }

            PcmBuffer looped = LoopTools.MakeSeamless(layer, n, fade);
            PcmOps.NormalizeRms(looped, -36f);
            PcmOps.AddBuffer(mix, looped);
        }

        // 3. Корпус: brown → LP 60 Гц (моно).
        {
            var layer = new PcmBuffer(fs, 1, new float[n + fade]);
            var brown = new NoiseGenerator(seed + 21UL, fs);
            var lp = new Svf();
            double g = Svf.G(fs, 60.0);
            const double k = 1.0 / 0.8;
            for (int i = 0; i < n + fade; i++)
            {
                lp.Process(brown.NextBrown(), g, k, out float l, out _, out _);
                layer.Left[i] = l;
            }

            PcmBuffer raw = new(fs, 1, layer.Left);
            PcmBuffer looped = LoopTools.MakeSeamless(raw, n, fade);
            PcmOps.NormalizeRms(looped, -38f);
            PcmOps.AddBuffer(mix, looped);
        }

        // 4. Реле/тики: пуассоновский поток 0.4/с (≈ 3 события), 2–5 мс BP 1.8 кГц Q2.
        {
            var layer = PcmBuffer.Silence(fs, 2, n);
            var rng = new DeterministicRandom(seed + 31UL);
            int events = (int)Math.Round(0.4 * CockpitHumSeconds);
            for (int e = 0; e < events; e++)
            {
                int length = (int)(rng.NextDouble(0.002, 0.005) * fs);
                int start = rng.NextInt(0, n);
                float pan = (float)rng.NextDouble(-0.3, 0.3);
                var tick = new PcmBuffer(fs, 1, new float[length]);
                var noise = new NoiseGenerator(seed + 40UL + (ulong)e, fs);
                var bp = new Svf();
                double g = Svf.G(fs, 1800.0);
                const double k = 1.0 / 2.0;
                for (int i = 0; i < length; i++)
                {
                    bp.Process(noise.NextWhite(), g, k, out _, out float b, out _);
                    float env = Envelopes.Hann(i / (float)Math.Max(1, length - 1));
                    tick.Left[i] = b * env;
                }

                PcmOps.NormalizePeak(tick, -46f);
                PcmOps.MixMonoIntoPan(layer, tick, 1f, pan, start, wrap: true);
            }

            PcmOps.AddBuffer(mix, layer);
        }

        PcmOps.RemoveDcByMean(mix);
        // Мягкий предохранитель поджимает редкие пики шумовых слоёв (крест-фактор), чтобы уложиться в RMS −34 / пик ≤ −24.
        float limit = mix.Rms() * 2.3f;
        PcmOps.SoftLimitInPlace(mix, limit);
        PcmOps.NormalizeRmsWithPeakLimit(mix, CockpitHumRmsDb, -24f);
        return mix;
    }

    /// <summary>Рендерит бесшовный якорь тяги двигателя (4 с, 32000 Гц, стерео).</summary>
    /// <param name="thrust01">Уровень тяги 0..1 (якоря каталога: 0.25 / 0.6 / 1.0).</param>
    /// <returns>Стерео-буфер 4 с; RMS −30…−16 dBFS, пик ≤ −6 dBFS.</returns>
    public static PcmBuffer EngineThrustLoop(float thrust01)
    {
        float t = float.IsFinite(thrust01) ? Math.Clamp(thrust01, 0.05f, 1f) : 1f;
        int fs = SampleRate;
        int n = (int)MathF.Round(EngineLoopSeconds * fs);
        double loop = EngineLoopSeconds;
        ulong seed = AudioSeeds.FlightRoot + 1000UL;
        var mix = PcmBuffer.Silence(fs, 2, n);
        int fade = (int)(0.4 * fs);

        float lpCut = 92f + ((160f - 92f) * Math.Clamp((t - 0.25f) / 0.75f, 0f, 1f));
        float bodyFreq = 42f + (34f * t);
        float driveFreq = 38f + (42f * t);
        float airFreq = 140f + (520f * t);
        float airGain = 0.07f + ((0.26f - 0.07f) * Math.Clamp((t - 0.25f) / 0.75f, 0f, 1f));
        float driveGain = 0.07f + ((0.12f - 0.07f) * Math.Clamp((t - 0.25f) / 0.75f, 0f, 1f));

        // 1. Гул корпуса: brown → SVF LP (92/124/160 Гц), Q0.8, кроссфейд 0.4 с.
        {
            var layer = PcmBuffer.Silence(fs, 2, n + fade);
            var common = new NoiseGenerator(seed + 11UL, fs);
            var ownL = new NoiseGenerator(seed + 12UL, fs);
            var ownR = new NoiseGenerator(seed + 13UL, fs);
            var fl = new Svf();
            var fr = new Svf();
            double g = Svf.G(fs, lpCut);
            const double k = 1.0 / 0.8;
            for (int i = 0; i < n + fade; i++)
            {
                double flutter = 0.85 + (0.15 * Math.Sin(TwoPi * 8.0 * i / n));
                float brownCommon = common.NextBrown();
                float bl = (brownCommon * 0.9f) + (ownL.NextBrown() * 0.3f);
                float br = (brownCommon * 0.9f) + (ownR.NextBrown() * 0.3f);
                fl.Process(bl, g, k, out float ll, out _, out _);
                fr.Process(br, g, k, out float lr, out _, out _);
                layer.Left[i] = ll * (float)flutter;
                layer.Right[i] = lr * (float)flutter;
            }

            PcmBuffer looped = LoopTools.MakeSeamless(layer, n, fade);
            PcmOps.NormalizeRms(looped, 0f);
            PcmOps.AddBuffer(mix, looped);
        }

        // 2. Тело (тон привода): sine f = 42 + 34·t, целые циклы за 4 с.
        {
            var layer = new PcmBuffer(fs, 1, new float[n]);
            double cycles = Math.Max(1.0, Math.Round(bodyFreq * loop));
            for (int i = 0; i < n; i++)
            {
                layer.Left[i] = (float)Math.Sin(TwoPi * cycles * i / n);
            }

            PcmOps.NormalizeRms(layer, (float)PcmOps.ToDb(0.16f));
            PcmOps.AddBuffer(mix, layer);
        }

        // 3. Драйв: saw (PolyBLEP) f = 38 + 42·t → SVF LP(2.4·f, Q1.6) + tanh(2x).
        {
            double cycles = Math.Max(1.0, Math.Round(driveFreq * loop));
            double dt = cycles / n;
            var smoothed = new PcmBuffer(fs, 1, new float[n]);
            var filter = new Svf();
            double g = Svf.G(fs, 2.4 * driveFreq);
            double k = 1.0 / 1.6;
            for (int pass = 0; pass < 2; pass++)
            {
                double phase = 0.0;
                for (int i = 0; i < n; i++)
                {
                    float saw = Oscillators.Saw(phase, dt);
                    phase += dt;
                    if (phase >= 1.0)
                    {
                        phase -= 1.0;
                    }

                    filter.Process(saw, g, k, out float lp, out _, out _);
                    if (pass == 1)
                    {
                        smoothed.Left[i] = Waveshaper.Saturate(lp, 2f);
                    }
                }

                // Прогрев оставляет фильтр в установившемся периодическом состоянии — шов без щелчка.
            }

            PcmOps.NormalizeRms(smoothed, (float)PcmOps.ToDb(driveGain));
            PcmOps.AddBuffer(mix, smoothed);
        }

        // 4. «Воздух кабины»: pink → BP(fc = 140 + 520·t, Q1.1), кроссфейд 0.4 с.
        {
            var layer = PcmBuffer.Silence(fs, 2, n + fade);
            var nl = new NoiseGenerator(seed + 21UL, fs);
            var nr = new NoiseGenerator(seed + 22UL, fs);
            var fl = new Svf();
            var fr = new Svf();
            double g = Svf.G(fs, airFreq);
            double k = 1.0 / 1.1;
            for (int i = 0; i < n + fade; i++)
            {
                double flutter = 0.85 + (0.15 * Math.Sin(TwoPi * 8.0 * i / n));
                fl.Process(nl.NextPink(), g, k, out _, out float bl, out _);
                fr.Process(nr.NextPink(), g, k, out _, out float br, out _);
                layer.Left[i] = bl * (float)flutter;
                layer.Right[i] = br * (float)flutter;
            }

            PcmBuffer looped = LoopTools.MakeSeamless(layer, n, fade);
            PcmOps.NormalizeRms(looped, (float)PcmOps.ToDb(airGain));
            PcmOps.AddBuffer(mix, looped);
        }

        PcmOps.RemoveDcByMean(mix);
        PcmOps.SaturateInPlace(mix, 1.2f);
        float targetRms = t <= 0.6f
            ? -30f + ((-23f - (-30f)) * Math.Clamp((t - 0.25f) / 0.35f, 0f, 1f))
            : -23f + ((-16f - (-23f)) * Math.Clamp((t - 0.6f) / 0.4f, 0f, 1f));
        PcmOps.NormalizeRmsWithPeakLimit(mix, targetRms, -6f);
        return mix;
    }
}
