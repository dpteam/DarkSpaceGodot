using System;
using System.Linq;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class AudioDspTests
{
    private const int Fs = 22050;

    [Fact]
    public void Oscillators_SineTriangleSawSquare_AreBoundedAndDeterministic()
    {
        for (int i = 0; i < 4096; i++)
        {
            double phase = (i * 0.0137) % 1.0;
            float sine = Oscillators.Sine(phase);
            float tri = Oscillators.Triangle(phase);
            float saw = Oscillators.Saw(phase, 0.01);
            float sq = Oscillators.Square(phase, 0.01);
            Assert.InRange(sine, -1.0001f, 1.0001f);
            Assert.InRange(tri, -1.0001f, 1.0001f);
            Assert.InRange(saw, -1.25f, 1.25f);
            Assert.InRange(sq, -1.25f, 1.25f);
            Assert.Equal(sine, Oscillators.Sine(phase));
            Assert.Equal(saw, Oscillators.Saw(phase, 0.01));
            Assert.True(float.IsFinite(tri));
        }
    }

    [Fact]
    public void PolyBlepSaw_HasSmoothEdge_ComparedToNaiveSaw()
    {
        const double freq = 440.0;
        double dt = freq / Fs;
        double phase = 0.0;
        float maxStep = 0f;
        float naiveMaxStep = 0f;
        double sum = 0.0;
        int n = Fs;
        float previous = 0f;
        float naivePrevious = 0f;
        for (int i = 0; i < n; i++)
        {
            float saw = Oscillators.Saw(phase, dt);
            float naive = (float)((2.0 * phase) - 1.0);
            if (i > 0)
            {
                maxStep = MathF.Max(maxStep, MathF.Abs(saw - previous));
                naiveMaxStep = MathF.Max(naiveMaxStep, MathF.Abs(naive - naivePrevious));
            }

            previous = saw;
            naivePrevious = naive;
            phase += dt;
            if (phase >= 1.0)
            {
                phase -= 1.0;
            }

            sum += saw;
        }

        Assert.True(naiveMaxStep > 1.5f, $"naive saw step {naiveMaxStep}");
        Assert.True(maxStep < naiveMaxStep, $"polyblep saw step {maxStep} vs naive {naiveMaxStep}");
        Assert.InRange(sum / n, -0.1, 0.1);

        double dtProbe = 0.02;
        Assert.Equal(-1.0, Oscillators.PolyBlep(0.0, dtProbe), 6);
        Assert.Equal(0.0, Oscillators.PolyBlep(0.5, dtProbe), 6);
        Assert.Equal(0.25, Oscillators.PolyBlep(1.0 - (dtProbe * 0.5), dtProbe), 6);
        Assert.Equal(0.0, Oscillators.PolyBlep(0.3, 0.0), 6);
    }

    [Fact]
    public void Sine_HasExpectedFrequency()
    {
        const double freq = 1000.0;
        int n = Fs;
        int zeroCrossings = 0;
        float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float s = Oscillators.Sine(freq * i / Fs);
            if (i > 0 && prev <= 0f && s > 0f)
            {
                zeroCrossings++;
            }

            prev = s;
        }

        Assert.InRange(zeroCrossings, 998, 1002);
    }

    [Fact]
    public void Square_DutyCycleControlsPositiveFraction()
    {
        double dt = 100.0 / Fs;
        double phase = 0.0;
        int positive = 0;
        const int n = 22050;
        for (int i = 0; i < n; i++)
        {
            if (Oscillators.Square(phase, dt, 0.25) > 0f)
            {
                positive++;
            }

            phase += dt;
            if (phase >= 1.0)
            {
                phase -= 1.0;
            }
        }

        double fraction = positive / (double)n;
        Assert.InRange(fraction, 0.22, 0.28);
    }

    [Fact]
    public void NoiseGenerators_AreDeterministicAndBounded()
    {
        var a = new NoiseGenerator(12345UL, 44100);
        var b = new NoiseGenerator(12345UL, 44100);
        var c = new NoiseGenerator(54321UL, 44100);
        double whiteSum = 0.0;
        double diffWhiteBrown = 0.0;
        float prevBrownA = 0f;
        bool anyDifferent = false;
        for (int i = 0; i < 4000; i++)
        {
            float wa = a.NextWhite();
            float wb = b.NextWhite();
            float wc = c.NextWhite();
            Assert.Equal(wa, wb);
            if (wa != wc)
            {
                anyDifferent = true;
            }

            Assert.InRange(wa, -1f, 1f);
            whiteSum += wa;
            float pinkA = a.NextPink();
            float pinkB = b.NextPink();
            Assert.Equal(pinkA, pinkB);
            Assert.True(float.IsFinite(pinkA));
            float brownA = a.NextBrown();
            float brownB = b.NextBrown();
            Assert.Equal(brownA, brownB);
            if (i > 0)
            {
                diffWhiteBrown += MathF.Abs(brownA - prevBrownA);
            }

            prevBrownA = brownA;
        }

        Assert.True(anyDifferent);
        Assert.InRange(whiteSum / 4000, -0.08, 0.08);
        Assert.True(diffWhiteBrown / 4000 < 0.15, $"brown should be smooth, avg step {diffWhiteBrown / 4000}");
    }

    [Fact]
    public void Envelopes_AndWindows_HaveExpectedShape()
    {
        Assert.Equal(0f, Envelopes.Smooth01(0f));
        Assert.Equal(1f, Envelopes.Smooth01(1f));
        Assert.Equal(0.5f, Envelopes.Smooth01(0.5f), 5);
        Assert.Equal(0f, Envelopes.Hann(0f));
        Assert.Equal(1f, Envelopes.Hann(0.5f), 5);
        Assert.Equal(0f, Envelopes.Hann(1f));
        Assert.Equal(1f, Envelopes.ExpDecay(0f, 0.1f));
        Assert.Equal((double)MathF.Exp(-2f), Envelopes.ExpDecay(0.2f, 0.1f), 5);
        Assert.Equal(1000f, Envelopes.ExpGlide(1000f, 2000f, 0f));
        Assert.Equal(2000.0, Envelopes.ExpGlide(1000f, 2000f, 1f), 2);
        Assert.Equal(1414.21, Envelopes.ExpGlide(1000f, 2000f, 0.5f), 1);

        Assert.Equal(0f, Envelopes.Adsrr(-0.01f, 0.1f, 0.01f, 0.05f, 0.5f, 0.02f));
        Assert.Equal(0f, Envelopes.Adsrr(0.1001f, 0.1f, 0.01f, 0.05f, 0.5f, 0.02f));
        Assert.True(Envelopes.Adsrr(0.005f, 0.1f, 0.01f, 0.05f, 0.5f, 0.02f) > 0f);
        Assert.True(Envelopes.Adsrr(0.099f, 0.1f, 0.01f, 0.05f, 0.5f, 0.02f) < 0.05f);
    }

    [Fact]
    public void Svf_LowPassHighPassBandPass_BehaveAsFilters()
    {
        // НЧ (100 Гц) и ВЧ (4000 Гц) на частоте среза 800 Гц.
        float lpLow = RmsThroughSvf(100f, 800f, 1.0, SvfMode.LowPass, Fs);
        float lpHigh = RmsThroughSvf(4000f, 800f, 1.0, SvfMode.LowPass, Fs);
        float hpLow = RmsThroughSvf(100f, 800f, 1.0, SvfMode.HighPass, Fs);
        float hpHigh = RmsThroughSvf(4000f, 800f, 1.0, SvfMode.HighPass, Fs);
        float bpAt = RmsThroughSvf(800f, 800f, 4.0, SvfMode.BandPass, Fs);
        float bpFar = RmsThroughSvf(100f, 800f, 4.0, SvfMode.BandPass, Fs);

        Assert.True(lpLow > lpHigh * 4f, $"LP: {lpLow} vs {lpHigh}");
        Assert.True(hpHigh > hpLow * 4f, $"HP: {hpHigh} vs {hpLow}");
        Assert.True(bpAt > bpFar * 4f, $"BP: {bpAt} vs {bpFar}");
    }

    [Fact]
    public void Svf_IsStableUnderModulatedCutoff()
    {
        var filter = new Svf();
        var rng = new DeterministicRandom(99UL);
        float previous = 0f;
        for (int i = 0; i < 20000; i++)
        {
            double fc = 40.0 + (3000.0 * (0.5 + (0.5 * Math.Sin(i * 0.01))));
            double g = Svf.G(Fs, fc);
            float x = (float)((rng.NextDouble() * 2.0) - 1.0);
            filter.Process(x, g, 1.0 / 5.0, out float lp, out float bp, out float hp);
            Assert.True(float.IsFinite(lp) && float.IsFinite(bp) && float.IsFinite(hp));
            Assert.True(MathF.Abs(lp - previous) < 4f);
            previous = lp;
            Assert.InRange(lp, -8f, 8f);
        }
    }

    [Fact]
    public void OnePole_AndDcBlocker_HaveExpectedBehavior()
    {
        float a = OnePole.Coefficient(Fs, 500f);
        var lp = new OnePole();
        float lowOut = SteadyAmplitude(100f, 500f, out _);
        float highOut = SteadyAmplitude(5000f, 500f, out _);
        Assert.True(lowOut > highOut * 5f, $"one-pole LP: {lowOut} vs {highOut}");
        _ = a;
        _ = lp;

        var dc = new DcBlocker();
        dc.Init(Fs, 20f);
        float last = 0f;
        for (int i = 0; i < Fs; i++)
        {
            last = dc.Process(0.5f);
        }

        Assert.True(MathF.Abs(last) < 0.02f, $"DC blocker residual {last}");

        float SteadyAmplitude(float freq, float cutoff, out float ignored)
        {
            var filter = new OnePole();
            float coeff = OnePole.Coefficient(Fs, cutoff);
            float peak = 0f;
            for (int i = 0; i < Fs / 2; i++)
            {
                float y = filter.LowPass((float)Math.Sin(2.0 * Math.PI * freq * i / Fs), coeff);
                if (i > Fs / 4)
                {
                    peak = MathF.Max(peak, MathF.Abs(y));
                }
            }

            ignored = peak;
            return peak;
        }
    }

    [Fact]
    public void Effects_BitCrusherSaturateSoftLimitDelayReverb_Work()
    {
        // Биткрашер: уровни кратны шагу и удерживаются.
        var crusher = new BitCrusher(4, 2);
        float first = crusher.Process(0.33f);
        float second = crusher.Process(0.99f);
        Assert.Equal(first, second);
        float step = 1f / 7f;
        float quantized = MathF.Round(first / step) * step;
        Assert.Equal(quantized, first, 4);

        Assert.Equal(0f, Waveshaper.Saturate(0f, 3f));
        Assert.InRange(Waveshaper.Saturate(10f, 3f), 0.99f, 1.01f);
        Assert.InRange(Waveshaper.Saturate(-10f, 3f), -1.01f, -0.99f);

        var buffer = PcmBuffer.Silence(Fs, 1, 1000);
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] = i == 10 ? 5f : 0f;
        }

        PcmOps.SoftLimitInPlace(buffer, 0.5f);
        Assert.True(buffer.Peak() <= 0.5001f);
        Assert.True(buffer.Left[10] > 0.49f);

        // Дилей: импульс появляется на задержке.
        var delay = new FeedbackDelay(Fs, 0.1f, 0f, 1f);
        int delaySamples = (int)(0.1f * Fs);
        float atDelay = 0f;
        for (int i = 0; i <= delaySamples + 2; i++)
        {
            float wet = delay.Process(i == 0 ? 1f : 0f);
            if (i == delaySamples)
            {
                atDelay = wet;
            }
        }

        Assert.True(atDelay > 0.2f, $"delay impulse {atDelay}");

        // Реверб: после импульса хвост затухает и остаётся конечным.
        var reverb = new SchroederReverb(Fs, 0.82f);
        float early = 0f;
        float late = 0f;
        for (int i = 0; i < Fs; i++)
        {
            float wet = reverb.Process(i == 0 ? 1f : 0f);
            Assert.True(float.IsFinite(wet));
            float abs = MathF.Abs(wet);
            if (i > 500 && i < 3000)
            {
                early = MathF.Max(early, abs);
            }

            if (i > Fs - 2000)
            {
                late = MathF.Max(late, abs);
            }
        }

        Assert.True(early > 1e-3f, "reverb should produce a tail");
        Assert.True(late < early, "reverb tail should decay");
    }

    [Fact]
    public void PcmEncoder_RoundTripsClampsAndWritesWavHeader()
    {
        Assert.Equal(0, PcmEncoder.Quantize16(float.NaN));
        Assert.Equal(32767, PcmEncoder.Quantize16(2f));
        Assert.Equal(-32767, PcmEncoder.Quantize16(-2f));
        Assert.Equal(0, PcmEncoder.Quantize16(0f));

        var buffer = PcmBuffer.Silence(8000, 2, 4);
        buffer.Left[0] = 1.5f;
        buffer.Right[0] = -1.5f;
        buffer.Left[1] = 0.5f;
        buffer.Right[1] = -0.5f;
        buffer.Left[2] = 0f;
        buffer.Right[2] = 0.25f;
        buffer.Left[3] = -0.25f;
        buffer.Right[3] = 0f;

        byte[] pcm = PcmEncoder.Encode16Le(buffer);
        Assert.Equal(16, pcm.Length);
        // little-endian: 32767 = 0xFF 0x7F, -32767 = 0x01 0x80
        Assert.Equal(0xFF, pcm[0]);
        Assert.Equal(0x7F, pcm[1]);
        Assert.Equal(0x01, pcm[2]);
        Assert.Equal(0x80, pcm[3]);

        float[] decoded = PcmEncoder.Decode16Le(pcm, 2, out int frames);
        Assert.Equal(4, frames);
        Assert.Equal(8, decoded.Length);
        Assert.InRange(decoded[0], 0.999f, 1.001f);
        Assert.InRange(decoded[1], -1.001f, -0.999f);
        Assert.InRange(decoded[2], 0.499f, 0.501f);
        Assert.InRange(decoded[3], -0.501f, -0.499f);

        byte[] wav = PcmWavWriter.ToWavBytes(buffer);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal("data", System.Text.Encoding.ASCII.GetString(wav, 36, 4));
        Assert.Equal(44 + 16, wav.Length);
        Assert.Equal(16, BitConverter.ToInt32(wav, 40));
    }

    [Fact]
    public void LoopTools_CrossfadeFoldAndSeamDetection()
    {
        int n = 1000;
        int x = 100;
        // Периодический сигнал + «лишний» хвост, не совпадающий с началом.
        var input = PcmBuffer.Silence(1000, 1, n + x);
        for (int i = 0; i < n + x; i++)
        {
            input.Left[i] = MathF.Sin(2f * MathF.PI * 5f * i / n);
        }

        PcmBuffer loop = LoopTools.MakeSeamless(input, n, x);
        Assert.Equal(n, loop.Frames);
        float seam = LoopTools.SeamDiscontinuity(loop);
        Assert.True(seam < 0.05f, $"seam {seam}");
        float interiorStep = MathF.Abs(loop.Left[n / 2] - loop.Left[(n / 2) - 1]);
        Assert.True(seam < interiorStep * 2f + 0.02f);
        Assert.Throws<ArgumentException>(() => LoopTools.MakeSeamless(input, n, x + 1));

        // Свёртка хвоста: импульс в хвосте попадает в начало.
        var longBuf = PcmBuffer.Silence(1000, 2, n + 50);
        longBuf.Left[n + 10] = 0.5f;
        longBuf.Right[n + 10] = -0.25f;
        PcmBuffer folded = LoopTools.FoldTail(longBuf, n);
        Assert.Equal(n, folded.Frames);
        Assert.Equal(0.5f, folded.Left[10]);
        Assert.Equal(-0.25f, folded.Right[10]);
    }

    [Fact]
    public void PcmOps_NormalizeDcMixPanAndCrossfade()
    {
        var buffer = PcmBuffer.Silence(8000, 2, 1000);
        for (int i = 0; i < buffer.Frames; i++)
        {
            buffer.Left[i] = 0.2f + (0.1f * MathF.Sin(i * 0.1f));
            buffer.Right[i] = -0.3f;
        }

        PcmOps.RemoveDcByMean(buffer);
        Assert.True(buffer.DcOffset() < 1e-4f);

        PcmOps.NormalizePeak(buffer, -6f);
        Assert.InRange(PcmOps.ToDb(buffer.Peak()), -6.05, -5.95);

        PcmOps.NormalizeRms(buffer, -20f);
        Assert.InRange(PcmOps.ToDb(buffer.Rms()), -20.05, -19.95);

        var loud = PcmBuffer.Silence(8000, 1, 10);
        loud.Left[0] = 0.8f;
        loud.Left[1] = -0.01f;
        PcmOps.NormalizeRmsWithPeakLimit(loud, -10f, -1f);
        Assert.True(loud.Peak() <= 0.892f);

        // Равномощная панорама: центр даёт равные каналы, край — один канал.
        MixUtil.Pan(1f, 0f, out float l, out float r);
        Assert.Equal(0.7071f, l, 3);
        Assert.Equal(l, r, 5);
        MixUtil.Pan(1f, -1f, out float leftOnly, out float rightNone);
        Assert.Equal(1f, leftOnly, 3);
        Assert.Equal(0f, rightNone, 3);

        var mono = PcmBuffer.Silence(8000, 1, 100);
        mono.Left[50] = 1f;
        var stereo = PcmBuffer.Silence(8000, 2, 100);
        PcmOps.MixMonoIntoPan(stereo, mono, 1f, -1f, 10, wrap: false);
        Assert.True(stereo.Left[60] > 0.9f);
        Assert.Equal(0f, stereo.Right[60]);

        var a = PcmBuffer.Silence(8000, 1, 10);
        var b = PcmBuffer.Silence(8000, 1, 10);
        Array.Fill(a.Left, 1f);
        Array.Fill(b.Left, 3f);
        PcmBuffer mid = PcmOps.Crossfade(a, b, 0.25f);
        Assert.All(mid.Left, sample => Assert.Equal(1.5f, sample, 4));
    }

    private enum SvfMode
    {
        LowPass,
        BandPass,
        HighPass,
    }

    private static float RmsThroughSvf(float freq, float cutoff, double q, SvfMode mode, int sampleRate)
    {
        var filter = new Svf();
        double g = Svf.G(sampleRate, cutoff);
        double k = 1.0 / q;
        double sum = 0.0;
        int settle = sampleRate / 4;
        int measure = sampleRate / 2;
        for (int i = 0; i < settle + measure; i++)
        {
            float x = (float)Math.Sin(2.0 * Math.PI * freq * i / sampleRate);
            filter.Process(x, g, k, out float lp, out float bp, out float hp);
            if (i >= settle)
            {
                float y = mode == SvfMode.LowPass ? lp : mode == SvfMode.BandPass ? bp : hp;
                sum += y * y;
            }
        }

        return (float)Math.Sqrt(sum / measure);
    }
}
