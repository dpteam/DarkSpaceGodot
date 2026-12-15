using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Синтез коротких UI-звуков (22050 Гц, моно): hover, click, confirm, back, denied, error,
/// type, panel open/close, toggle, slider, map ping, target lock и сигналы кабины.
/// </summary>
/// <remarks>
/// Рецепты из <c>docs/audio-soundscape.md</c> §3.1. Все функции чистые и детерминированные:
/// одинаковый <see cref="UiCue"/> и вариант дают побайтно одинаковый PCM.
/// </remarks>
public static class UiSynth
{
    /// <summary>Частота дискретизации UI-звуков, Гц.</summary>
    public const int SampleRate = 22050;

    private const double TwoPi = Math.PI * 2.0;

    /// <summary>Рендерит UI-кью.</summary>
    /// <param name="cue">Идентификатор кью.</param>
    /// <param name="variant">Вариант (для <see cref="UiCue.Type"/> — 0..3; для остальных игнорируется).</param>
    /// <returns>Моно-буфер с нормализованным пиком согласно каталогу.</returns>
    public static PcmBuffer Render(UiCue cue, int variant = 0) => cue switch
    {
        UiCue.Hover => RenderHover(),
        UiCue.Click => RenderClick(),
        UiCue.Confirm => RenderConfirm(),
        UiCue.Back => RenderBack(),
        UiCue.Denied => RenderDenied(),
        UiCue.Error => RenderError(),
        UiCue.Type => RenderType(variant),
        UiCue.PanelOpen => RenderPanelOpen(),
        UiCue.PanelClose => RenderPanelClose(),
        UiCue.ToggleOn => RenderToggle(on: true),
        UiCue.ToggleOff => RenderToggle(on: false),
        UiCue.Slider => RenderSlider(),
        UiCue.MapPing => RenderMapPing(),
        UiCue.TargetLock => RenderTargetLock(),
        UiCue.FuelWarning => RenderFuelWarning(),
        UiCue.ScannerContact => RenderScannerContact(),
        UiCue.DockingComplete => RenderDockingComplete(),
        _ => RenderClick(),
    };

    /// <summary>Число вариантов для <see cref="UiCue.Type"/>.</summary>
    public const int TypeVariantCount = 4;

    /// <summary>Число вариантов процедурного «голосового» блипа для каждого <see cref="VoiceBlipKind"/>.</summary>
    public const int VoiceVariantCount = 4;

    /// <summary>
    /// Рендерит короткий «голосовой» блип NPC (22050 Гц, моно, пик −21 dBFS): тембр зависит от
    /// <see cref="VoiceBlipKind"/>, вариант 0..3 слегка меняет высоту/рисунок. Функция чистая и
    /// детерминированная: одинаковые аргументы дают побайтно одинаковый PCM.
    /// </summary>
    /// <param name="kind">Тембр (вид NPC).</param>
    /// <param name="variant">Вариант 0..3 (приводится по модулю).</param>
    /// <returns>Моно-буфер блипа длительностью 30–55 мс.</returns>
    public static PcmBuffer RenderVoiceBlip(VoiceBlipKind kind, int variant = 0)
    {
        int v = ((variant % VoiceVariantCount) + VoiceVariantCount) % VoiceVariantCount;
        PcmBuffer buffer = kind switch
        {
            VoiceBlipKind.Cyborg => RenderVoiceCyborg(v),
            VoiceBlipKind.Reptilian => RenderVoiceReptilian(v),
            VoiceBlipKind.Insectoid => RenderVoiceInsectoid(v),
            VoiceBlipKind.EnergyBeing => RenderVoiceEnergy(v),
            _ => RenderVoiceHuman(v),
        };
        PcmOps.NormalizePeak(buffer, -21f);
        return buffer;
    }

    private static PcmBuffer RenderVoiceHuman(int v)
    {
        float[] freqs = { 520f, 610f, 700f, 470f };
        PcmBuffer buf = Allocate(0.042f);
        float freq = freqs[v];
        double phase = 0.0;
        double dt = freq / (double)SampleRate;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelopes.Adsrr(t, 0.042f, 0.002f, 0.012f, 0.35f, 0.015f);
            phase += dt;
            float raw = (Oscillators.Triangle(phase) * 0.85f) + (0.2f * Oscillators.Sine(phase * 2.0));
            buf.Left[i] = raw * env;
        }

        return buf;
    }

    private static PcmBuffer RenderVoiceCyborg(int v)
    {
        float[] freqs = { 330f, 370f, 415f, 300f };
        PcmBuffer buf = Allocate(0.040f);
        float freq = freqs[v];
        double phase = 0.0;
        double dt = freq / (double)SampleRate;
        var crush = new BitCrusher(6, 2);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelopes.Adsrr(t, 0.040f, 0.001f, 0.010f, 0.45f, 0.014f);
            phase += dt;
            float raw = Oscillators.Square(phase, dt) * 0.8f;
            buf.Left[i] = crush.Process(raw * env);
        }

        return buf;
    }

    private static PcmBuffer RenderVoiceReptilian(int v)
    {
        float[] centers = { 2600f, 3200f, 3800f, 2200f };
        PcmBuffer buf = Allocate(0.050f);
        var noise = new NoiseGenerator(AudioSeeds.Ui("voice_reptilian", (ulong)v), SampleRate);
        Svf band = default;
        double g = Svf.G(SampleRate, centers[v]);
        double k = 1.0 / 2.2;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.003f);
            float env = attack * Envelopes.ExpDecay(t, 0.018f);
            band.Process(noise.NextWhite(), g, k, out _, out float bp, out _);
            buf.Left[i] = bp * env;
        }

        return buf;
    }

    private static PcmBuffer RenderVoiceInsectoid(int v)
    {
        float[] freqs = { 1850f, 2100f, 2350f, 1650f };
        PcmBuffer buf = Allocate(0.036f);
        float first = freqs[v];
        float second = first * 1.18f;
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float local;
            float freq;
            if (t < 0.014f)
            {
                local = t;
                freq = first;
            }
            else if (t >= 0.018f && t < 0.032f)
            {
                local = t - 0.018f;
                freq = second;
            }
            else
            {
                continue;
            }

            phase += freq / SampleRate;
            float env = Envelopes.Adsrr(local, 0.014f, 0.001f, 0.004f, 0.3f, 0.006f);
            buf.Left[i] = ((float)Math.Sin(TwoPi * phase) * 0.8f) * env;
        }

        return buf;
    }

    private static PcmBuffer RenderVoiceEnergy(int v)
    {
        float[] carriers = { 880f, 1040f, 1175f, 784f };
        PcmBuffer buf = Allocate(0.055f);
        double carrier = carriers[v];
        double modRate = 38.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelopes.Adsrr(t, 0.055f, 0.004f, 0.016f, 0.45f, 0.020f);
            double vibrato = 0.5 + (0.5 * Math.Sin(TwoPi * modRate * t));
            double carrierPhase = carrier * t + (0.6 * Math.Sin(TwoPi * modRate * t));
            double modPhase = carrier * 2.0 * t;
            float raw = Oscillators.Fm(carrierPhase, modPhase, 0.4 + (0.5 * vibrato));
            buf.Left[i] = raw * env;
        }

        return buf;
    }

    private static PcmBuffer Allocate(float seconds)
    {
        return PcmBuffer.Silence(SampleRate, 1, Math.Max(1, (int)MathF.Round(seconds * SampleRate)));
    }

    private static PcmBuffer RenderHover()
    {
        PcmBuffer buf = Allocate(0.035f);
        var noise = new NoiseGenerator(AudioSeeds.Ui("hover"), SampleRate);
        Svf band = default;
        double g = Svf.G(SampleRate, 3200.0);
        double k = 1.0 / 3.0;
        var lowPass = new OnePole();
        float aLp = OnePole.Coefficient(SampleRate, 8000f);
        var crush = new BitCrusher(8, 2);
        float n = buf.Frames;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float attack = MathF.Min(1f, t / 0.0015f);
            float s = (float)Math.Sin(TwoPi * 1900.0 * t) * attack * Envelopes.ExpDecay(t, 0.008f);
            s += 0.3f * (float)Math.Sin(TwoPi * 2850.0 * t) * attack * Envelopes.ExpDecay(t, 0.005f);
            band.Process(noise.NextWhite(), g, k, out _, out float bp, out _);
            float f = crush.Process(bp * Envelopes.ExpDecay(t, 0.004f) * 0.25f);
            f = lowPass.LowPass(f, aLp);
            buf.Left[i] = s + f;
            _ = n;
        }

        PcmOps.NormalizePeak(buf, -20f);
        return buf;
    }

    private static PcmBuffer RenderClick()
    {
        PcmBuffer buf = Allocate(0.06f);
        var noise = new NoiseGenerator(AudioSeeds.Ui("click"), SampleRate);
        var hpState = new OnePole();
        float aHp = OnePole.Coefficient(SampleRate, 4000f);
        var crush = new BitCrusher(9, 2);
        double phase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = MathF.Min(1f, t / 0.025f);
            float f = Envelopes.ExpGlide(620f, 560f, u);
            phase += f / SampleRate;
            float env = MathF.Min(1f, t / 0.001f) * Envelopes.ExpDecay(t, 0.02f);
            float s = Oscillators.Triangle(phase) * env;
            s += 0.3f * (float)Math.Sin(TwoPi * 1240.0 * t) * Envelopes.ExpDecay(t, 0.012f);
            float white = noise.NextWhite();
            float hp = hpState.HighPass(white, aHp);
            s += crush.Process(hp * Envelopes.ExpDecay(t, 0.003f) * 0.35f);
            buf.Left[i] = s;
        }

        PcmOps.NormalizePeak(buf, -12f);
        return buf;
    }

    private static PcmBuffer RenderConfirm()
    {
        PcmBuffer dry = PcmBuffer.Silence(SampleRate, 1, (int)MathF.Round(0.14f * SampleRate));
        var filter = new Svf();
        double g = Svf.G(SampleRate, 3200.0);
        double k = 1.0 / 0.9;
        double phase = 0.0;
        for (int i = 0; i < dry.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float start;
            float duration;
            float freq;
            if (t < 0.05f)
            {
                start = 0f;
                duration = 0.05f;
                freq = 523.25f;
            }
            else if (t >= 0.055f)
            {
                start = 0.055f;
                duration = 0.085f;
                freq = 783.99f;
            }
            else
            {
                continue;
            }

            float local = t - start;
            float env = Envelopes.Adsrr(local, duration, 0.002f, 0.030f, 0.4f, 0.040f);
            phase += freq / SampleRate;
            double dt = freq / (double)SampleRate;
            float sq = Oscillators.Square(phase, dt);
            float raw = (sq + (0.2f * Oscillators.Sine(phase * 2.0))) * env;
            filter.Process(raw, g, k, out float lp, out _, out _);
            dry.Left[i] = lp;
        }

        dry = ApplyReverb(dry, 0.25f, 0.8f, 0.25f);
        ApplyTailFade(dry, 0.004f);
        PcmOps.NormalizePeak(dry, -10f);
        return dry;
    }

    private static PcmBuffer RenderBack()
    {
        PcmBuffer buf = Allocate(0.12f);
        var filter = new Svf();
        double g = Svf.G(SampleRate, 2400.0);
        double k = 1.0 / 0.8;
        double phase = 0.0;
        var noise = new NoiseGenerator(AudioSeeds.Ui("back"), SampleRate);
        Svf band = default;
        double gB = Svf.G(SampleRate, 1200.0);
        double kB = 1.0 / 2.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = MathF.Min(1f, t / 0.09f);
            float freq = Envelopes.ExpGlide(587f, 392f, u);
            phase += freq / SampleRate;
            float env = Envelopes.Adsrr(t, 0.12f, 0.002f, 0.025f, 0.3f, 0.050f);
            float raw = Oscillators.Triangle(phase) * env;
            filter.Process(raw, g, k, out float lp, out _, out _);
            band.Process(noise.NextWhite(), gB, kB, out _, out float bp, out _);
            float n = bp * 0.25f * Envelopes.ExpDecay(t, 0.01f) * MathF.Min(1f, t / 0.0015f);
            buf.Left[i] = lp + n;
        }

        ApplyTailFade(buf, 0.004f);
        PcmOps.NormalizePeak(buf, -13f);
        return buf;
    }

    private static PcmBuffer RenderDenied()
    {
        PcmBuffer buf = Allocate(0.22f);
        int pulseFrames = (int)MathF.Round(0.07f * SampleRate);
        int[] starts = { 0, (int)MathF.Round(0.10f * SampleRate) };
        foreach (int start in starts)
        {
            var sub = PcmBuffer.Silence(SampleRate, 1, pulseFrames);
            var filter = new Svf();
            double g = Svf.G(SampleRate, 700.0);
            double k = 1.0 / 1.2;
            double phaseA = 0.0;
            double phaseB = 0.0;
            for (int i = 0; i < pulseFrames; i++)
            {
                float local = i / (float)SampleRate;
                float semis = Envelopes.ExpGlide(1f, 0.98282f, local / 0.07f); // −30 центов к концу
                float fa = 110f * semis;
                float fb = 116.54f * semis;
                phaseA += fa / SampleRate;
                phaseB += fb / SampleRate;
                float raw = (Oscillators.Saw(phaseA, fa / (double)SampleRate)
                    + Oscillators.Saw(phaseB, fb / (double)SampleRate)) * 0.5f;
                float env = Envelopes.Adsrr(local, 0.07f, 0.003f, 0.040f, 0.5f, 0.030f);
                filter.Process(raw * env, g, k, out float lp, out _, out _);
                sub.Left[i] = lp;
            }

            PcmOps.MixInto(buf, sub, 1f, start);
        }

        PcmOps.BitCrushInPlace(buf, 8, 2);
        PcmOps.NormalizePeak(buf, -10f);
        return buf;
    }

    private static PcmBuffer RenderError()
    {
        PcmBuffer buf = Allocate(0.32f);
        int pulseFrames = (int)MathF.Round(0.07f * SampleRate);
        int[] starts =
        {
            0,
            (int)MathF.Round(0.11f * SampleRate),
            (int)MathF.Round(0.22f * SampleRate),
        };
        int pulseIndex = 0;
        foreach (int start in starts)
        {
            var sub = PcmBuffer.Silence(SampleRate, 1, pulseFrames);
            var filter = new Svf();
            double g = Svf.G(SampleRate, 1500.0);
            double k = 1.0 / 1.3;
            var noise = new NoiseGenerator(AudioSeeds.Ui("error", (ulong)pulseIndex++), SampleRate);
            var hp = new OnePole();
            float aHp = OnePole.Coefficient(SampleRate, 3000f);
            double phase = 0.0;
            for (int i = 0; i < pulseFrames; i++)
            {
                float local = i / (float)SampleRate;
                float u = local / 0.07f;
                float freq = Envelopes.ExpGlide(240f, 180f, u);
                phase += freq / SampleRate;
                float env = Envelopes.Adsrr(local, 0.07f, 0.003f, 0.040f, 0.5f, 0.030f);
                float raw = Oscillators.Square(phase, freq / (double)SampleRate) * env;
                filter.Process(raw, g, k, out float lp, out _, out _);
                float n = hp.HighPass(noise.NextWhite(), aHp) * 0.3f * Envelopes.ExpDecay(local, 0.01f);
                sub.Left[i] = lp + n;
            }

            PcmOps.MixInto(buf, sub, 1f, start);
        }

        PcmOps.BitCrushInPlace(buf, 8, 2);
        PcmOps.NormalizePeak(buf, -8f);
        return buf;
    }

    private static PcmBuffer RenderType(int variant)
    {
        int v = ((variant % TypeVariantCount) + TypeVariantCount) % TypeVariantCount;
        float[] tones = { 1050f, 1250f, 1480f, 1700f };
        float[] centers = { 2200f, 2800f, 3400f, 4000f };
        PcmBuffer buf = Allocate(0.028f);
        var noise = new NoiseGenerator(AudioSeeds.Ui("type", (ulong)v), SampleRate);
        Svf band = default;
        double g = Svf.G(SampleRate, centers[v]);
        double k = 1.0 / 2.5;
        var crush = new BitCrusher(8, 2);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            band.Process(noise.NextWhite(), g, k, out _, out float bp, out _);
            float env = Envelopes.ExpDecay(t, 0.006f);
            float s = (bp * env) + (0.5f * (float)Math.Sin(TwoPi * tones[v] * t) * env);
            buf.Left[i] = crush.Process(s);
        }

        PcmOps.NormalizePeak(buf, -22f);
        return buf;
    }

    private static PcmBuffer RenderPanelOpen()
    {
        PcmBuffer buf = Allocate(0.18f);
        var noise = new NoiseGenerator(AudioSeeds.Ui("panel_open"), SampleRate);
        Svf band = default;
        double k = 1.0 / 2.5;
        var lp = new OnePole();
        float aLp = OnePole.Coefficient(SampleRate, 9000f);
        double tonePhase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = MathF.Min(1f, t / 0.14f);
            float fc = Envelopes.ExpGlide(800f, 2600f, u);
            double g = Svf.G(SampleRate, fc);
            band.Process(noise.NextWhite(), g, k, out _, out float bp, out _);
            float s = bp * Envelopes.Hann(t / 0.14f);
            float toneFreq = Envelopes.ExpGlide(330f, 660f, u);
            tonePhase += toneFreq / SampleRate;
            s += (float)Math.Sin(TwoPi * tonePhase) * 0.25f * Envelopes.ExpDecay(t, 0.06f) * MathF.Min(1f, t / 0.004f);
            s += (float)Math.Sin(TwoPi * 70.0 * t) * 0.3f * Envelopes.ExpDecay(t, 0.05f);
            buf.Left[i] = lp.LowPass(s, aLp);
        }

        ApplyTailFade(buf, 0.004f);
        PcmOps.NormalizePeak(buf, -15f);
        return buf;
    }

    private static PcmBuffer RenderPanelClose()
    {
        PcmBuffer buf = Allocate(0.16f);
        var noise = new NoiseGenerator(AudioSeeds.Ui("panel_close"), SampleRate);
        var clickNoise = new NoiseGenerator(AudioSeeds.Ui("panel_close_click"), SampleRate);
        Svf band = default;
        double k = 1.0 / 2.2;
        var hp = new OnePole();
        float aHp = OnePole.Coefficient(SampleRate, 4000f);
        double triPhase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = MathF.Min(1f, t / 0.13f);
            float fc = Envelopes.ExpGlide(2600f, 600f, u);
            double g = Svf.G(SampleRate, fc);
            band.Process(noise.NextWhite(), g, k, out _, out float bp, out _);
            float s = bp * Envelopes.Hann(t / 0.13f) * 0.8f;
            float triFreq = Envelopes.ExpGlide(660f, 330f, u);
            triPhase += triFreq / SampleRate;
            s += Oscillators.Triangle(triPhase) * 0.3f * Envelopes.ExpDecay(t, 0.05f) * MathF.Min(1f, t / 0.003f);
            s += hp.HighPass(clickNoise.NextWhite(), aHp) * 0.3f * Envelopes.ExpDecay(t, 0.003f);
            buf.Left[i] = s;
        }

        ApplyTailFade(buf, 0.004f);
        PcmOps.NormalizePeak(buf, -16f);
        return buf;
    }

    private static PcmBuffer RenderToggle(bool on)
    {
        PcmBuffer buf = Allocate(0.075f);
        var filter = new Svf();
        double g = Svf.G(SampleRate, 4000.0);
        double k = 1.0 / 0.9;
        double phase = 0.0;
        float first = on ? 660f : 990f;
        float second = on ? 990f : 660f;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float local;
            float freq;
            if (t < 0.03f)
            {
                local = t;
                freq = first;
            }
            else
            {
                local = t - 0.03f;
                freq = second;
            }

            float env = Envelopes.Adsrr(local, t < 0.03f ? 0.03f : 0.045f, 0.002f, 0.02f, 0.6f, 0.015f);
            phase += freq / SampleRate;
            float raw = (Oscillators.Square(phase, freq / (double)SampleRate) * 0.8f
                + (0.2f * Oscillators.Sine(phase * 2.0))) * env;
            filter.Process(raw, g, k, out float lp, out _, out _);
            buf.Left[i] = lp;
        }

        ApplyTailFade(buf, 0.003f);
        PcmOps.NormalizePeak(buf, on ? -15f : -16f);
        return buf;
    }

    private static PcmBuffer RenderSlider()
    {
        PcmBuffer buf = Allocate(0.03f);
        var noise = new NoiseGenerator(AudioSeeds.Ui("slider"), SampleRate);
        Svf band = default;
        double g = Svf.G(SampleRate, 3000.0);
        double k = 1.0 / 2.0;
        var crush = new BitCrusher(9, 2);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelopes.ExpDecay(t, 0.006f);
            band.Process(noise.NextWhite(), g, k, out _, out float bp, out _);
            float s = (float)Math.Sin(TwoPi * 1500.0 * t) * env;
            s += bp * 0.3f * Envelopes.ExpDecay(t, 0.004f);
            buf.Left[i] = crush.Process(s);
        }

        PcmOps.NormalizePeak(buf, -20f);
        return buf;
    }

    private static PcmBuffer RenderMapPing()
    {
        PcmBuffer buf = Allocate(0.90f);
        const float carrier = 1175f;
        var delay = new FeedbackDelay(SampleRate, 0.19f, 0.38f, 0.45f, 3000f);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            double carrierPhase = carrier * t;
            double modPhase = carrier * 2.0 * t;
            double index = 1.2 * Math.Exp(-t / 0.03);
            float s = Oscillators.Fm(carrierPhase, modPhase, index) * Envelopes.ExpDecay(t, 0.16f);
            s += 0.25f * (float)Math.Sin(TwoPi * 2350.0 * t) * Envelopes.ExpDecay(t, 0.06f);
            s += 0.10f * (float)Math.Sin(TwoPi * 3525.0 * t) * Envelopes.ExpDecay(t, 0.03f);
            s += delay.Process(s);
            buf.Left[i] = s;
        }

        buf = ApplyReverb(buf, 0.2f, 0.8f, 0.3f);
        ApplyTailFade(buf, 0.03f);
        PcmOps.NormalizePeak(buf, -14f);
        return buf;
    }

    private static PcmBuffer RenderTargetLock()
    {
        PcmBuffer buf = Allocate(0.18f);
        var filter = new Svf();
        double g = Svf.G(SampleRate, 2800.0);
        double k = 1.0 / 1.2;
        int firstEnd = (int)MathF.Round(0.045f * SampleRate);
        int secondStart = (int)MathF.Round(0.075f * SampleRate);
        int secondEnd = secondStart + firstEnd;
        double phaseA = 0.0;
        double phaseB = 0.0;
        double sweepPhase = 0.0;
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float raw = 0f;
            if (i < firstEnd)
            {
                float local = i / (float)SampleRate;
                float freq = 1046.5f;
                phaseA += freq / SampleRate;
                raw = Oscillators.Square(phaseA, freq / (double)SampleRate)
                    * Envelopes.Adsrr(local, 0.045f, 0.001f, 0.01f, 0.7f, 0.008f);
            }
            else if (i >= secondStart && i < secondEnd)
            {
                float local = (i - secondStart) / (float)SampleRate;
                float freq = 1046.5f * 1.06f;
                phaseB += freq / SampleRate;
                raw = Oscillators.Square(phaseB, freq / (double)SampleRate)
                    * Envelopes.Adsrr(local, 0.045f, 0.001f, 0.01f, 0.7f, 0.008f);
            }

            filter.Process(raw, g, k, out float lp, out _, out _);
            float s = lp;
            if (t >= 0.13f && t < 0.18f)
            {
                float local = t - 0.13f;
                float u = local / 0.05f;
                float freq = Envelopes.ExpGlide(1568f, 1760f, u);
                sweepPhase += freq / SampleRate;
                s += (float)Math.Sin(TwoPi * sweepPhase) * 0.5f * Envelopes.Hann(u) * 0.8f;
            }

            buf.Left[i] = s;
        }

        ApplyTailFade(buf, 0.004f);
        PcmOps.NormalizePeak(buf, -11f);
        return buf;
    }

    private static PcmBuffer RenderFuelWarning()
    {
        // Нисходящая малая терция с паузой, чтобы не путать с коротким восходящим захватом цели.
        const float NoteSeconds = 0.10f;
        const float SecondStart = 0.15f;
        const double FirstHz = 523.25;
        const double SecondHz = 440.0;
        PcmBuffer buf = Allocate(SecondStart + NoteSeconds);
        var crusher = new BitCrusher(bits: 8, hold: 2);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float local = t < SecondStart ? t : t - SecondStart;
            double phase = local * (t < SecondStart ? FirstHz : SecondHz);
            float envelope = Envelopes.Adsrr(local, NoteSeconds, 0.006f, 0.025f, 0.6f, 0.035f);
            buf.Left[i] = crusher.Process(Oscillators.Triangle(phase)) * envelope;
        }

        ApplyTailFade(buf, 0.005f);
        PcmOps.NormalizePeak(buf, -15f);
        return buf;
    }

    private static PcmBuffer RenderScannerContact()
    {
        // Короткая атака FM-колокольчика оставляет место для остальных сигналов.
        const float CarrierHz = 1568f;
        const float Duration = 0.09f;
        PcmBuffer buf = Allocate(Duration);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            double phase = CarrierHz * t;
            double index = 0.8 * Envelopes.ExpDecay(t, 0.009f);
            float envelope = Envelopes.Smooth01(t / 0.002f) * Envelopes.ExpDecay(t, 0.023f);
            buf.Left[i] = Oscillators.Fm(phase, phase * 1.5, index) * envelope;
        }

        ApplyTailFade(buf, 0.012f);
        PcmOps.NormalizePeak(buf, -21f);
        return buf;
    }

    private static PcmBuffer RenderDockingComplete()
    {
        // Замок глухо ударяет по корпусу, затем бортовой терминал отвечает чистой квинтой.
        const float ChimeStart = 0.15f;
        const float ChimeSeconds = 0.22f;
        const double ChimeHz = 392.0;
        const double HullHz = 105.0;
        PcmBuffer buf = Allocate(ChimeStart + ChimeSeconds);
        var noise = new NoiseGenerator(AudioSeeds.Ui("dock_latch"), SampleRate);
        Svf latch = default;
        double g = Svf.G(SampleRate, 1800.0);
        for (int i = 0; i < buf.Frames; i++)
        {
            float t = i / (float)SampleRate;
            latch.Process(noise.NextWhite(), g, 0.5, out _, out float click, out _);
            float impact = Oscillators.Sine(HullHz * t) * Envelopes.ExpDecay(t, 0.039f)
                + click * Envelopes.ExpDecay(t, 0.014f);
            float local = t - ChimeStart;
            double phase = ChimeHz * local;
            float chime = Oscillators.Triangle(phase) + Oscillators.Sine(phase * 1.5);
            float envelope = Envelopes.Adsrr(local, ChimeSeconds, 0.006f, 0.04f, 0.4f, 0.10f);
            buf.Left[i] = impact * Envelopes.Smooth01(t / 0.001f) + chime * 0.32f * envelope;
        }

        ApplyTailFade(buf, 0.01f);
        PcmOps.NormalizePeak(buf, -12f);
        return buf;
    }

    private static PcmBuffer ApplyReverb(PcmBuffer source, float wetMix, float feedback, float dampRatio)
    {
        PcmBuffer output = source.Clone();
        var reverb = new SchroederReverb(SampleRate, feedback, 0, 3000f);
        _ = dampRatio;
        for (int i = 0; i < source.Frames; i++)
        {
            float wet = reverb.Process(source.Left[i]);
            output.Left[i] = source.Left[i] + (wet * wetMix);
        }

        return output;
    }

    private static void ApplyTailFade(PcmBuffer buffer, float fadeSeconds)
    {
        int fadeFrames = Math.Min(buffer.Frames, (int)MathF.Round(fadeSeconds * buffer.SampleRate));
        for (int i = 0; i < fadeFrames; i++)
        {
            int index = buffer.Frames - fadeFrames + i;
            float u = i / (float)Math.Max(1, fadeFrames - 1);
            float gain = 1f - Envelopes.Smooth01(u);
            buffer.Left[index] *= gain;
            if (buffer.IsStereo)
            {
                buffer.Right[index] *= gain;
            }
        }
    }
}
