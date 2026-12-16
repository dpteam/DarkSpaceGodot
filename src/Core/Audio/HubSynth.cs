using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>Короткие процедурные звуки станционного хаба и караоке-автомата (шины Effects/UI).</summary>
public enum HubCue
{
    /// <summary>Тихий шаг по плитке станции (4 варианта тембра).</summary>
    StepTile,

    /// <summary>Приземление после прыжка/падения (более низкий «тук»).</summary>
    StepLand,

    /// <summary>Мягкое открытие дверного проёма (вход в комнату).</summary>
    DoorOpen,

    /// <summary>Мягкое закрытие дверного проёма (выход в коридор).</summary>
    DoorClose,

    /// <summary>Створки шлюза «ШЛЮЗ 3» разъезжаются.</summary>
    GateOpen,

    /// <summary>Створки шлюза «ШЛЮЗ 3» сходятся.</summary>
    GateClose,

    /// <summary>Метроном караоке / отсчёт доли.</summary>
    KaraokeTick,

    /// <summary>Старт песни (два восходящих бипа).</summary>
    KaraokeStart,

    /// <summary>Идеальное попадание в ритм-игре.</summary>
    KaraokeHitPerfect,

    /// <summary>Отличное попадание в ритм-игре.</summary>
    KaraokeHitGreat,

    /// <summary>Нормальное попадание в ритм-игре.</summary>
    KaraokeHitGood,

    /// <summary>Промах / нота ушла за окно.</summary>
    KaraokeMiss,

    /// <summary>Рубеж комбо — короткое арпеджио в честь серии.</summary>
    KaraokeCombo,

    /// <summary>Аплодисменты зала после номера.</summary>
    KaraokeApplause,
}

/// <summary>
/// Синтез коротких процедурных звуков хаба (22050 Гц, моно): шаги/приземление, двери/створки шлюза,
/// метроном и отклики караоке, аплодисменты. Все функции чистые и детерминированные;
/// пики и длительности закреплены тестами <c>HubSynthTests</c>.
/// </summary>
public static class HubSynth
{
    /// <summary>Частота дискретизации звуков хаба, Гц.</summary>
    public const int SampleRate = 22050;

    private const double TwoPi = Math.PI * 2.0;
    private const int StepVariantCount = 4;

    /// <summary>Число вариантов тембра для кью (1, если вариантов нет).</summary>
    /// <param name="cue">Звук.</param>
    /// <returns>Число вариантов.</returns>
    public static int VariantCount(HubCue cue) => cue == HubCue.StepTile ? StepVariantCount : 1;

    /// <summary>Рендерит звук хаба/караоке в моно-буфер 22050 Гц с нормализованным пиком.</summary>
    /// <param name="cue">Звук.</param>
    /// <param name="variant">Вариант (для <see cref="HubCue.StepTile"/> — 0..3, приводится по модулю).</param>
    /// <returns>Моно-буфер.</returns>
    public static PcmBuffer Render(HubCue cue, int variant = 0) => cue switch
    {
        HubCue.StepTile => RenderStepTile(NormalizeVariant(variant, StepVariantCount)),
        HubCue.StepLand => RenderStepLand(),
        HubCue.DoorOpen => RenderDoor(open: true),
        HubCue.DoorClose => RenderDoor(open: false),
        HubCue.GateOpen => RenderGate(open: true),
        HubCue.GateClose => RenderGate(open: false),
        HubCue.KaraokeTick => RenderKaraokeTick(),
        HubCue.KaraokeStart => RenderKaraokeStart(),
        HubCue.KaraokeHitPerfect => RenderKaraokeHitPerfect(),
        HubCue.KaraokeHitGreat => RenderKaraokeHitGreat(),
        HubCue.KaraokeHitGood => RenderKaraokeHitGood(),
        HubCue.KaraokeMiss => RenderKaraokeMiss(),
        HubCue.KaraokeCombo => RenderKaraokeCombo(),
        HubCue.KaraokeApplause => RenderApplause(),
        _ => RenderKaraokeTick(),
    };

    private static int NormalizeVariant(int variant, int count)
    {
        int v = variant % count;
        return v < 0 ? v + count : v;
    }

    private static PcmBuffer Allocate(float seconds)
        => PcmBuffer.Silence(SampleRate, 1, Math.Max(1, (int)MathF.Round(seconds * SampleRate)));

    private static PcmBuffer RenderStepTile(int variant)
    {
        // Приземлённый PS1-«тук»: низкий синус + короткий отфильтрованный щелчок подошвы.
        PcmBuffer buf = Allocate(0.085f);
        var rng = new DeterministicRandom(0x48554253_54455000UL + (ulong)variant);
        var noise = new NoiseGenerator(AudioSeeds.Ui("hub_step", (ulong)variant), SampleRate);
        var band = default(Svf);
        double cutoff = 820.0 + (variant * 190.0);
        double g = Svf.G(SampleRate, cutoff);
        double k = 1.0 / 1.8;
        float f0 = 116f + (variant * 11f);
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.0025f);
            float thud = MathF.Sin((float)(TwoPi * phase)) * attack * Envelopes.ExpDecay(t, 0.019f);
            phase += f0 / SampleRate;
            float n = noise.NextWhite();
            band.Process(n, g, k, out _, out float bp, out _);
            float click = bp * attack * Envelopes.ExpDecay(t, 0.005f) * 0.22f;
            float grit = (rng.NextFloat() - 0.5f) * 0.03f * Envelopes.ExpDecay(t, 0.004f);
            buf.Left[i] = (thud * 0.9f) + click + grit;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -18f);
        return buf;
    }

    private static PcmBuffer RenderStepLand()
    {
        PcmBuffer buf = Allocate(0.15f);
        var noise = new NoiseGenerator(AudioSeeds.Ui("hub_land"), SampleRate);
        var low = new OnePole();
        float lpA = OnePole.Coefficient(SampleRate, 420f);
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.003f);
            float f = Envelopes.ExpGlide(86f, 52f, MathF.Min(1f, t / 0.14f));
            phase += f / SampleRate;
            float thud = MathF.Sin((float)(TwoPi * phase)) * attack * Envelopes.ExpDecay(t, 0.046f);
            float thump = low.LowPass(noise.NextWhite(), lpA) * Envelopes.ExpDecay(t, 0.028f) * 0.5f;
            buf.Left[i] = thud + thump;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -12f);
        return buf;
    }

    private static PcmBuffer RenderDoor(bool open)
    {
        float duration = open ? 0.42f : 0.38f;
        PcmBuffer buf = Allocate(duration);
        var noise = new NoiseGenerator(AudioSeeds.Ui(open ? "hub_door_open" : "hub_door_close"), SampleRate);
        var band = default(Svf);
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / duration;
            float sweep = open ? Envelopes.ExpGlide(520f, 2300f, u) : Envelopes.ExpGlide(2100f, 420f, u);
            double g = Svf.G(SampleRate, sweep);
            double k = 1.0 / 2.2;
            band.Process(noise.NextWhite(), g, k, out _, out float bp, out _);
            float env = Envelopes.Adsrr(t, duration, open ? 0.035f : 0.015f, 0.11f, 0.62f, open ? 0.14f : 0.10f);
            float servoFreq = open ? 210f + (110f * u) : 320f - (120f * u);
            phase += servoFreq / SampleRate;
            float servo = Oscillators.Triangle(phase) * env * 0.22f;
            float air = bp * env * 0.85f;
            float clunk = 0f;
            if (!open && t > 0.24f)
            {
                float ct = t - 0.24f;
                clunk = MathF.Sin((float)(TwoPi * 96.0 * ct)) * Envelopes.ExpDecay(ct, 0.022f) * 0.55f;
            }

            buf.Left[i] = air + servo + clunk;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, open ? -15f : -14f);
        return buf;
    }

    private static PcmBuffer RenderGate(bool open)
    {
        float duration = open ? 0.62f : 0.55f;
        PcmBuffer buf = Allocate(duration);
        var noise = new NoiseGenerator(AudioSeeds.Ui(open ? "hub_gate_open" : "hub_gate_close"), SampleRate);
        var hiss = default(Svf);
        var rng = new DeterministicRandom(open ? 0x47415445_4F50454EUL : 0x47415445_434C4F53UL);
        double phase = 0.0;
        float clunkAt = open ? 0.0f : 0.36f;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / duration;
            float cutoff = open ? Envelopes.ExpGlide(1500f, 3600f, u) : Envelopes.ExpGlide(3200f, 1200f, u);
            double g = Svf.G(SampleRate, cutoff);
            double k = 1.0 / 1.6;
            hiss.Process(noise.NextWhite(), g, k, out _, out float bp, out _);
            float env = Envelopes.Adsrr(t, duration, 0.02f, 0.16f, 0.55f, 0.18f);
            float servoFreq = open ? 135f + (105f * u) : 240f - (120f * u);
            phase += servoFreq / SampleRate;
            float servo = (Oscillators.Saw(phase, servoFreq / SampleRate) * 0.16f) + (Oscillators.Sine(phase) * 0.14f);
            float air = bp * env * 0.7f;
            float rattle = (rng.NextFloat() - 0.5f) * 0.04f * env;
            float clunk = 0f;
            if (t >= clunkAt)
            {
                float ct = t - clunkAt;
                float body = MathF.Sin((float)(TwoPi * 74.0 * ct)) * Envelopes.ExpDecay(ct, 0.035f);
                float latch = bp * Envelopes.ExpDecay(ct, 0.012f) * 0.45f;
                clunk = (body * 0.8f) + latch;
            }

            buf.Left[i] = (servo * env) + air + rattle + clunk;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -12f);
        return buf;
    }

    private static PcmBuffer RenderKaraokeTick()
    {
        PcmBuffer buf = Allocate(0.05f);
        double p1 = 0.0;
        double p2 = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.001f);
            float env = attack * Envelopes.ExpDecay(t, 0.014f);
            p1 += 880.0 / SampleRate;
            p2 += 1760.0 / SampleRate;
            buf.Left[i] = ((Oscillators.Sine(p1) * 0.85f) + (Oscillators.Sine(p2) * 0.2f)) * env;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -18f);
        return buf;
    }

    private static PcmBuffer RenderKaraokeStart()
    {
        PcmBuffer buf = Allocate(0.20f);
        double p1 = 0.0;
        double p2 = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            bool second = t >= 0.075f;
            float lt = second ? t - 0.075f : t;
            float freq = second ? 990f : 660f;
            float dur = second ? 0.125f : 0.065f;
            float env = Envelopes.Adsrr(lt, dur, 0.004f, 0.04f, 0.6f, 0.018f);
            p1 += freq / SampleRate;
            p2 += freq * 2.0 / SampleRate;
            buf.Left[i] = ((Oscillators.Triangle(p1) * 0.8f) + (Oscillators.Sine(p2) * 0.2f)) * env;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -14f);
        return buf;
    }

    private static PcmBuffer RenderKaraokeHitPerfect()
    {
        PcmBuffer buf = Allocate(0.18f);
        double carrier = 1318.5 / SampleRate;
        double mod = 1975.5 / SampleRate;
        double harmonic = 2637.0 / SampleRate;
        double pc = 0.0;
        double pm = 0.0;
        double ph = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.002f);
            float env = attack * Envelopes.ExpDecay(t, 0.042f);
            pc += carrier;
            pm += mod;
            ph += harmonic;
            float bell = Oscillators.Fm(pc, pm, 1.15f * Envelopes.ExpDecay(t, 0.05f)) * 0.75f;
            float shimmer = Oscillators.Sine(ph) * Envelopes.ExpDecay(t, 0.025f) * 0.25f;
            buf.Left[i] = (bell + shimmer) * env;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -12f);
        return buf;
    }

    private static PcmBuffer RenderKaraokeHitGreat()
    {
        PcmBuffer buf = Allocate(0.14f);
        double p1 = 0.0;
        double p2 = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.002f);
            float env = attack * Envelopes.ExpDecay(t, 0.034f);
            p1 += 987.8 / SampleRate;
            p2 += 1975.6 / SampleRate;
            buf.Left[i] = ((Oscillators.Triangle(p1) * 0.82f) + (Oscillators.Sine(p2) * 0.18f)) * env;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -14f);
        return buf;
    }

    private static PcmBuffer RenderKaraokeHitGood()
    {
        PcmBuffer buf = Allocate(0.12f);
        double p1 = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.003f);
            float env = attack * Envelopes.ExpDecay(t, 0.028f);
            p1 += 740.0 / SampleRate;
            buf.Left[i] = Oscillators.Triangle(p1) * env;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -16f);
        return buf;
    }

    private static PcmBuffer RenderKaraokeMiss()
    {
        PcmBuffer buf = Allocate(0.16f);
        var low = new OnePole();
        float lpA = OnePole.Coefficient(SampleRate, 700f);
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / 0.16f;
            float freq = Envelopes.ExpGlide(190f, 118f, u);
            float env = Envelopes.Adsrr(t, 0.16f, 0.004f, 0.06f, 0.55f, 0.04f);
            phase += freq / SampleRate;
            float raw = (Oscillators.Square(phase, freq / SampleRate, 0.35f) * 0.6f)
                + (Oscillators.Sine(phase) * 0.4f);
            buf.Left[i] = low.LowPass(raw, lpA) * env;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -16f);
        return buf;
    }

    private static PcmBuffer RenderKaraokeCombo()
    {
        PcmBuffer buf = Allocate(0.30f);
        double[] freqs = { 784.0, 987.8, 1318.5 };
        for (int note = 0; note < freqs.Length; note++)
        {
            int start = (int)(note * 0.07f * SampleRate);
            double phase = 0.0;
            double phase2 = 0.0;
            for (int i = start; i < buf.Frames; i++)
            {
                float lt = (i - start) / (float)SampleRate;
                float env = Envelopes.Adsrr(lt, 0.15f, 0.003f, 0.045f, 0.55f, 0.03f);
                phase += freqs[note] / SampleRate;
                phase2 += freqs[note] * 2.0 / SampleRate;
                buf.Left[i] += ((Oscillators.Triangle(phase) * 0.8f) + (Oscillators.Sine(phase2) * 0.18f)) * env;
            }
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -12f);
        return buf;
    }

    private static PcmBuffer RenderApplause()
    {
        // Процедурные хлопки: детерминированный поток коротких шумовых всплесков с нарастанием и спадом.
        const float duration = 1.5f;
        PcmBuffer buf = Allocate(duration);
        var rng = new DeterministicRandom(0x4150504C_41555345UL); // "APPLAUSE"
        var noise = new NoiseGenerator(AudioSeeds.Ui("hub_applause"), SampleRate);
        var wash = new NoiseGenerator(AudioSeeds.Ui("hub_applause_wash"), SampleRate);
        var low = new OnePole();
        float lpA = OnePole.Coefficient(SampleRate, 900f);
        const int clapCount = 110;
        for (int c = 0; c < clapCount; c++)
        {
            float center = 0.12f + (rng.NextFloat() * 1.26f);
            float spread = 0.018f + (rng.NextFloat() * 0.03f);
            float amp = 0.35f + (rng.NextFloat() * 0.65f);
            float tone = 1100f + (rng.NextFloat() * 1700f);
            float phase = 0f;
            int start = (int)(center * SampleRate);
            int length = (int)((0.03f + (rng.NextFloat() * 0.03f)) * SampleRate);
            for (int j = 0; j < length && start + j < buf.Frames; j++)
            {
                float lt = j / (float)SampleRate;
                float env = MathF.Min(1f, lt / 0.002f) * Envelopes.ExpDecay(lt, spread * 0.35f);
                float n = noise.NextWhite();
                phase += tone / SampleRate;
                float body = (n * 0.55f) + (Oscillators.Sine(phase) * 0.12f);
                buf.Left[start + j] += body * env * amp;
            }
        }

        // Мягкая «дымка» зала + плавные края, чтобы не было щелчков.
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / duration;
            float crowdEnv = Envelopes.Smooth01(MathF.Min(1f, t / 0.18f)) * Envelopes.Smooth01(MathF.Min(1f, (duration - t) / 0.35f));
            float crowd = low.LowPass(wash.NextWhite(), lpA) * crowdEnv * 0.35f;
            float edge = Envelopes.EdgeFade(u, 0.06f);
            buf.Left[i] = (buf.Left[i] + crowd) * edge;
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, -12f);
        return buf;
    }
}
