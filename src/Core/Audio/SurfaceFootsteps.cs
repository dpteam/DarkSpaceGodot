using System;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Процедурный синтез шагов по разным поверхностям планеты (камень, песок, лёд, трава, металл,
/// вода, лава, кислота) и дыхания скафандра. Внешних сэмплов нет: 22050 Гц, моно, детерминированно
/// от типа грунта и номера варианта (<see cref="AudioSeeds.Ui"/>), поэтому на любом запуске
/// получается одинаковый буфер.
/// </summary>
/// <remarks>
/// Буферы короткие (0.06–0.22 с) и бейкаются лениво один раз на (грунт, вариант) в представлении.
/// Громкость задаёт вызывающий (HUD/шаги), а шина «Эффекты» применяет пользовательские настройки.
/// </remarks>
public static class SurfaceFootstepSynth
{
    /// <summary>Частота дискретизации шагов/дыхания, Гц.</summary>
    public const int SampleRate = 22050;

    /// <summary>Число вариантов тембра для каждого типа грунта.</summary>
    public const int VariantCount = 4;

    /// <summary>Число вариантов вдоха/выдоха скафандра.</summary>
    public const int BreathVariantCount = 2;

    private const double TwoPi = Math.PI * 2.0;

    /// <summary>Рендерит звук шага по грунту (моно, 22050 Гц, нормализованный пик).</summary>
    /// <param name="kind">Тип грунта под ногой.</param>
    /// <param name="variant">Вариант тембра (приводится по модулю <see cref="VariantCount"/>).</param>
    public static PcmBuffer RenderStep(SurfaceGroundKind kind, int variant = 0)
    {
        int v = NormalizeVariant(variant);
        return kind switch
        {
            SurfaceGroundKind.Metal => RenderMetal(v),
            SurfaceGroundKind.Ice => RenderIce(v),
            SurfaceGroundKind.Sand => RenderSand(v),
            SurfaceGroundKind.Grass => RenderGrass(v),
            SurfaceGroundKind.Water => RenderWater(v),
            SurfaceGroundKind.Lava => RenderLava(v),
            SurfaceGroundKind.Acid => RenderAcid(v),
            _ => RenderStone(v),
        };
    }

    /// <summary>Рендерит короткий вдох/выдох уставшего скафандра (моно, 22050 Гц).</summary>
    /// <param name="variant">Вариант тембра (приводится по модулю <see cref="BreathVariantCount"/>).</param>
    /// <param name="intensity">Тяжесть дыхания 0..1: чем больше, тем ярче и короче вдох.</param>
    public static PcmBuffer RenderBreath(int variant = 0, float intensity = 0.6f)
    {
        int v = variant % BreathVariantCount;
        if (v < 0)
        {
            v += BreathVariantCount;
        }

        float heavy = float.IsFinite(intensity) ? Math.Clamp(intensity, 0f, 1f) : 0.6f;
        float duration = 0.52f - (0.10f * heavy);
        PcmBuffer buf = Allocate(duration);
        var noise = new NoiseGenerator(SeedFor("surface_breath", (ulong)v), SampleRate);
        var band = default(Svf);
        double center = 620.0 + (v * 90.0) + (heavy * 260.0);
        double g = Svf.G(SampleRate, center);
        double k = 1.0 / 1.4;
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / duration;
            float env = Envelopes.Adsrr(t, duration, 0.055f, 0.11f, 0.55f, 0.16f);
            band.Process(noise.NextPink(), g, k, out _, out float bp, out _);
            // Грудной тон (низкий формант) делает вдох «человеческим», а не шипением.
            phase += (118.0 + (20.0 * v)) / SampleRate;
            float voice = Oscillators.Sine(phase) * 0.16f * env;
            buf.Left[i] = (bp * env * (0.55f + (0.45f * heavy))) + voice;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -20f);
        return buf;
    }

    private static int NormalizeVariant(int variant)
    {
        int v = variant % VariantCount;
        return v < 0 ? v + VariantCount : v;
    }

    private static ulong SeedFor(string cue, ulong variant)
        => AudioSeeds.Ui(cue, variant);

    private static ulong KindSeed(string cue, SurfaceGroundKind kind, int variant)
        => SeedHelper.Combine(AudioSeeds.Ui(cue), "surface.ground", (ulong)((int)kind * VariantCount + variant));

    private static PcmBuffer Allocate(float seconds)
        => PcmBuffer.Silence(SampleRate, 1, Math.Max(1, (int)MathF.Round(seconds * SampleRate)));

    private static PcmBuffer RenderStone(int variant)
    {
        PcmBuffer buf = Allocate(0.095f);
        var noise = new NoiseGenerator(KindSeed("surface_step_stone", SurfaceGroundKind.Stone, variant), SampleRate);
        var rng = new DeterministicRandom(KindSeed("surface_step_grit", SurfaceGroundKind.Stone, variant));
        var band = default(Svf);
        double g = Svf.G(SampleRate, 900.0 + (180.0 * variant));
        double phase = 0.0;
        float f0 = 108f + (9f * variant);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.0025f);
            phase += f0 / SampleRate;
            float thud = MathF.Sin((float)(TwoPi * phase)) * attack * Envelopes.ExpDecay(t, 0.018f) * 0.85f;
            band.Process(noise.NextWhite(), g, 1.0 / 1.8, out _, out float bp, out _);
            float click = bp * attack * Envelopes.ExpDecay(t, 0.0055f) * 0.30f;
            float grit = (rng.NextFloat() - 0.5f) * 0.04f * Envelopes.ExpDecay(t, 0.004f);
            buf.Left[i] = thud + click + grit;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -16f);
        return buf;
    }

    private static PcmBuffer RenderSand(int variant)
    {
        PcmBuffer buf = Allocate(0.14f);
        var noise = new NoiseGenerator(KindSeed("surface_step_sand", SurfaceGroundKind.Sand, variant), SampleRate);
        var low = new OnePole();
        float lp = OnePole.Coefficient(SampleRate, 620f + (60f * variant));
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            phase += (62.0 + variant) / SampleRate;
            float soft = low.LowPass(noise.NextBrown(), lp);
            float body = soft * Envelopes.ExpDecay(t, 0.045f) * 0.7f;
            float thud = Oscillators.Sine(phase) * Envelopes.ExpDecay(t, 0.020f) * 0.18f;
            buf.Left[i] = body + thud;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -21f);
        return buf;
    }

    private static PcmBuffer RenderIce(int variant)
    {
        PcmBuffer buf = Allocate(0.09f);
        var noise = new NoiseGenerator(KindSeed("surface_step_ice", SurfaceGroundKind.Ice, variant), SampleRate);
        var band = default(Svf);
        double g = Svf.G(SampleRate, 2400.0 + (260.0 * variant));
        double phase = 0.0;
        double shimmer = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.0018f);
            band.Process(noise.NextWhite(), g, 1.0 / 2.6, out _, out float bp, out _);
            float crack = bp * attack * Envelopes.ExpDecay(t, 0.010f) * 0.55f;
            phase += (168.0 + (11.0 * variant)) / SampleRate;
            float thud = Oscillators.Sine(phase) * attack * Envelopes.ExpDecay(t, 0.012f) * 0.45f;
            shimmer += (1500.0 + (140.0 * variant)) / SampleRate;
            float ring = Oscillators.Sine(shimmer) * Envelopes.ExpDecay(t, 0.028f) * 0.10f;
            buf.Left[i] = crack + thud + ring;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -17f);
        return buf;
    }

    private static PcmBuffer RenderGrass(int variant)
    {
        PcmBuffer buf = Allocate(0.13f);
        var noise = new NoiseGenerator(KindSeed("surface_step_grass", SurfaceGroundKind.Grass, variant), SampleRate);
        var band = default(Svf);
        double g = Svf.G(SampleRate, 1300.0 + (170.0 * variant));
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.008f);
            band.Process(noise.NextPink(), g, 1.0 / 1.2, out _, out float bp, out _);
            float rustle = bp * attack * Envelopes.ExpDecay(t, 0.038f);
            float flap = MathF.Sin((float)(TwoPi * 7.0 * t)) * 0.10f * Envelopes.ExpDecay(t, 0.030f);
            buf.Left[i] = (rustle * 0.85f) + (flap * 0.25f);
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -22f);
        return buf;
    }

    private static PcmBuffer RenderMetal(int variant)
    {
        PcmBuffer buf = Allocate(0.17f);
        var noise = new NoiseGenerator(KindSeed("surface_step_metal", SurfaceGroundKind.Metal, variant), SampleRate);
        var band = default(Svf);
        double g = Svf.G(SampleRate, 3100.0 + (220.0 * variant));
        double phaseA = 0.0;
        double phaseB = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.0015f);
            phaseA += (612.0 + (30.0 * variant)) / SampleRate;
            phaseB += (941.0 + (44.0 * variant)) / SampleRate;
            float ringA = Oscillators.Sine(phaseA) * attack * Envelopes.ExpDecay(t, 0.048f) * 0.46f;
            float ringB = Oscillators.Sine(phaseB) * attack * Envelopes.ExpDecay(t, 0.030f) * 0.26f;
            band.Process(noise.NextWhite(), g, 1.0 / 2.0, out _, out float bp, out _);
            float tick = bp * attack * Envelopes.ExpDecay(t, 0.0045f) * 0.34f;
            buf.Left[i] = ringA + ringB + tick;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -15f);
        return buf;
    }

    private static PcmBuffer RenderWater(int variant)
    {
        PcmBuffer buf = Allocate(0.20f);
        var noise = new NoiseGenerator(KindSeed("surface_step_water", SurfaceGroundKind.Water, variant), SampleRate);
        var band = default(Svf);
        double g = Svf.G(SampleRate, 1500.0 + (240.0 * variant));
        double bubble = 0.0;
        double bubbleFreq = 420.0 + (40.0 * variant);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.004f);
            band.Process(noise.NextWhite(), g, 1.0 / 1.6, out _, out float bp, out _);
            float splash = bp * attack * Envelopes.ExpDecay(t, 0.042f) * 0.85f;
            // Пузырёк: короткий восходящий тон после удара.
            float bt = MathF.Max(0f, t - 0.02f);
            bubble += (double)Envelopes.ExpGlide((float)bubbleFreq, (float)(bubbleFreq * 1.7), MathF.Min(1f, bt / 0.14f)) / SampleRate;
            float pop = Oscillators.Sine(bubble) * Envelopes.ExpDecay(bt, 0.030f) * 0.22f;
            buf.Left[i] = splash + pop;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -18f);
        return buf;
    }

    private static PcmBuffer RenderLava(int variant)
    {
        PcmBuffer buf = Allocate(0.17f);
        var noise = new NoiseGenerator(KindSeed("surface_step_lava", SurfaceGroundKind.Lava, variant), SampleRate);
        var rng = new DeterministicRandom(KindSeed("surface_step_lava_pop", SurfaceGroundKind.Lava, variant));
        var low = new OnePole();
        float lp = OnePole.Coefficient(SampleRate, 380f);
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.003f);
            phase += (68.0 + (4.0 * variant)) / SampleRate;
            float crust = Oscillators.Sine(phase) * attack * Envelopes.ExpDecay(t, 0.035f) * 0.55f;
            float crunch = low.LowPass(noise.NextBrown(), lp) * attack * Envelopes.ExpDecay(t, 0.026f) * 0.6f;
            // Редкие раскалённые щелчки: детерминированные пороги PRNG.
            float pop = 0f;
            float chance = rng.NextFloat();
            if (chance > 0.9965f)
            {
                pop = (rng.NextFloat() - 0.5f) * 0.5f;
            }

            buf.Left[i] = crust + crunch + pop;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -15f);
        return buf;
    }

    private static PcmBuffer RenderAcid(int variant)
    {
        PcmBuffer buf = Allocate(0.22f);
        var noise = new NoiseGenerator(KindSeed("surface_step_acid", SurfaceGroundKind.Acid, variant), SampleRate);
        var high = new OnePole();
        float hp = OnePole.Coefficient(SampleRate, 1800f);
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.006f);
            float sizzle = high.HighPass(noise.NextWhite(), hp) * attack * Envelopes.ExpDecay(t, 0.075f) * 0.62f;
            phase += (300.0 + (16.0 * variant)) / SampleRate;
            float gurgle = (Oscillators.Sine(phase) + (0.4f * Oscillators.Sine(phase * 1.7))) * Envelopes.ExpDecay(t, 0.055f) * 0.20f;
            buf.Left[i] = sizzle + gurgle;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -19f);
        return buf;
    }
}