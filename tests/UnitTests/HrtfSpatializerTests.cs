using System;
using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class HrtfSpatializerTests
{
    private const int Fs = 44100;

    [Fact]
    public void Spatialize_IsDeterministic_AndDoesNotMutateInput()
    {
        var hrtf = new HrtfSpatializer();
        PcmBuffer mono = Mono(Fs, 0.2f, (440f, 0.4f), (1200f, 0.2f));
        float[] before = (float[])mono.Left.Clone();

        PcmBuffer a = hrtf.Spatialize(mono, 0.6f, 0.2f, 1.5f);
        PcmBuffer b = hrtf.Spatialize(mono, 0.6f, 0.2f, 1.5f);

        Assert.Equal(2, a.Channels);
        Assert.Equal(Fs, a.SampleRate);
        Assert.Equal(mono.Frames, a.Frames);
        Assert.Equal(PcmEncoder.Encode16Le(a), PcmEncoder.Encode16Le(b));
        Assert.Equal(before, mono.Left);
        Assert.NotEqual(a.Left[5000], a.Right[5000]);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(MathF.PI)]
    public void FrontAndRear_AreLeftRightSymmetric(float azimuth)
    {
        var hrtf = new HrtfSpatializer();
        PcmBuffer mono = Mono(Fs, 0.2f, (300f, 0.3f), (2500f, 0.2f), (6000f, 0.1f));
        PcmBuffer stereo = hrtf.Spatialize(mono, azimuth, 0f, 1f);

        for (int i = 0; i < stereo.Frames; i++)
        {
            Assert.Equal(stereo.Left[i], stereo.Right[i], 6);
        }

        Assert.Equal(stereo.ChannelRms(0), stereo.ChannelRms(1), 6);
    }

    [Fact]
    public void Itd_HasCorrectSign_ScalesWithAzimuthAndElevation()
    {
        HrtfSettings settings = HrtfSettings.Headphones;
        HrtfParams right = HrtfSpatializer.Compute(MathF.PI * 0.5f, 0f, 1f, 1f, settings, Fs);
        Assert.InRange(right.ItdLeftMs, 0.6f, 0.7f);
        Assert.InRange(right.ItdRightMs, 0f, 0.05f);
        Assert.InRange(right.ItdLeftMs - right.ItdRightMs, 0.6f, 0.7f);
        Assert.InRange(right.ShadowLeft, 0.99f, 1f);
        Assert.InRange(right.ShadowRight, 0f, 0.01f);

        HrtfParams left = HrtfSpatializer.Compute(-MathF.PI * 0.5f, 0f, 1f, 1f, settings, Fs);
        Assert.InRange(left.ItdRightMs, 0.6f, 0.7f);
        Assert.InRange(left.ItdLeftMs, 0f, 0.05f);
        Assert.True(left.ItdRightMs > left.ItdLeftMs);
        Assert.True(right.ItdLeftMs > right.ItdRightMs);

        HrtfParams front = HrtfSpatializer.Compute(0f, 0f, 1f, 1f, settings, Fs);
        Assert.Equal(front.ItdLeftMs, front.ItdRightMs, 5);
        Assert.Equal(0f, front.ShadowLeft, 5);
        Assert.Equal(0f, front.ShadowRight, 5);

        HrtfParams diagonal = HrtfSpatializer.Compute(MathF.PI * 0.25f, 0f, 1f, 1f, settings, Fs);
        float diagonalItd = diagonal.ItdLeftMs - diagonal.ItdRightMs;
        Assert.InRange(diagonalItd, 0.42f, 0.5f);
        Assert.True(diagonalItd < right.ItdLeftMs - right.ItdRightMs);

        HrtfParams top = HrtfSpatializer.Compute(MathF.PI * 0.5f, MathF.PI * 0.5f, 1f, 1f, settings, Fs);
        Assert.Equal(top.ItdLeftMs, top.ItdRightMs, 5);
        Assert.InRange(top.Lateral, -0.001f, 0.001f);

        HrtfParams half = HrtfSpatializer.Compute(MathF.PI * 0.5f, 0f, 1f, 1f, new HrtfSettings { Strength = 0.5f }, Fs);
        Assert.InRange(half.ItdLeftMs - half.ItdRightMs, 0.3f, 0.35f);
    }

    [Fact]
    public void Itd_SignalTest_RightSourceArrivesEarlierAtRightEar()
    {
        var hrtf = new HrtfSpatializer();
        PcmBuffer mono = Mono(Fs, 0.25f, (800f, 0.5f));
        PcmBuffer fromRight = hrtf.Spatialize(mono, MathF.PI * 0.5f, 0f, 1f);
        PcmBuffer fromLeft = hrtf.Spatialize(mono, -MathF.PI * 0.5f, 0f, 1f);

        int lagRight = EstimateLag(fromRight);
        int lagLeft = EstimateLag(fromLeft);

        // Отрицательный lag: правый канал опережает левый (источник справа).
        int minShift = (int)(0.0003 * Fs);
        int maxShift = (int)(0.0012 * Fs);
        Assert.InRange(lagRight, -maxShift, -minShift);
        Assert.InRange(lagLeft, minShift, maxShift);
        Assert.True(Math.Abs(lagRight + lagLeft) <= 2, $"asymmetry: {lagRight} vs {lagLeft}");
    }

    [Fact]
    public void Ild_HighFrequenciesAreShadowed_LowFrequenciesStayBalanced()
    {
        var hrtf = new HrtfSpatializer();
        PcmBuffer highs = Mono(Fs, 0.2f, (4000f, 0.1f), (5000f, 0.1f), (6000f, 0.1f));
        PcmBuffer stereoHigh = hrtf.Spatialize(highs, MathF.PI * 0.5f, 0f, 1f);
        float rightHf = DifferenceRms(stereoHigh.Right);
        float leftHf = DifferenceRms(stereoHigh.Left);
        Assert.True(rightHf > leftHf * 1.8f, $"HF ILD too small: R={rightHf}, L={leftHf}");

        PcmBuffer lows = Mono(Fs, 0.2f, (150f, 0.3f));
        PcmBuffer stereoLow = hrtf.Spatialize(lows, MathF.PI * 0.5f, 0f, 1f);
        float ratio = stereoLow.ChannelRms(1) / stereoLow.ChannelRms(0);
        Assert.InRange(ratio, 0.85f, 1.15f);

        // Зеркальность: источник слева затеняет правый ВЧ-канал.
        PcmBuffer mirrored = hrtf.Spatialize(highs, -MathF.PI * 0.5f, 0f, 1f);
        Assert.True(DifferenceRms(mirrored.Left) > DifferenceRms(mirrored.Right) * 1.8f);
    }

    [Fact]
    public void Elevation_ShiftsPinnaNotches_AndChangesSpectrum()
    {
        HrtfSettings settings = HrtfSettings.Headphones;
        HrtfParams below = HrtfSpatializer.Compute(0f, -MathF.PI * 0.5f, 1f, 1f, settings, Fs);
        HrtfParams level = HrtfSpatializer.Compute(0f, 0f, 1f, 1f, settings, Fs);
        HrtfParams above = HrtfSpatializer.Compute(0f, MathF.PI * 0.5f, 1f, 1f, settings, Fs);

        Assert.True(below.NotchHighHz < level.NotchHighHz);
        Assert.True(level.NotchHighHz < above.NotchHighHz);
        Assert.True(below.NotchLowHz < level.NotchLowHz);
        Assert.True(level.NotchLowHz < above.NotchLowHz);
        Assert.True(level.NotchHighDepthDb < 0f);
        Assert.True(level.NotchLowDepthDb < 0f);
        Assert.True(level.PinnaPeakGainDb > 0f);
        Assert.InRange(below.NotchHighHz, 2500f, Fs * 0.42f + 1f);
        Assert.InRange(above.NotchHighHz, 2500f, Fs * 0.42f + 1f);

        var hrtf = new HrtfSpatializer();
        PcmBuffer rich = Mono(Fs, 0.15f, (1000f, 0.15f), (3500f, 0.15f), (7500f, 0.15f));
        PcmBuffer up = hrtf.Spatialize(rich, 0f, MathF.PI * 0.5f, 1f);
        PcmBuffer down = hrtf.Spatialize(rich, 0f, -MathF.PI * 0.5f, 1f);
        double diff = 0.0;
        for (int i = 0; i < up.Frames; i++)
        {
            double d = up.Left[i] - down.Left[i];
            diff += d * d;
        }

        double diffRms = Math.Sqrt(diff / up.Frames);
        Assert.True(diffRms > up.Rms() * 0.05, $"elevation should color the spectrum: diff={diffRms}, rms={up.Rms()}");
        for (int i = 0; i < up.Frames; i += 13)
        {
            Assert.Equal(up.Left[i], up.Right[i], 6);
            Assert.Equal(down.Left[i], down.Right[i], 6);
        }
    }

    [Fact]
    public void Distance_AttenuatesNearFieldClamps_AndAirRollsOffHighs()
    {
        HrtfSettings settings = HrtfSettings.Headphones;
        HrtfParams near = HrtfSpatializer.Compute(0f, 0f, 0.01f, 1f, settings, Fs);
        HrtfParams refDist = HrtfSpatializer.Compute(0f, 0f, 1f, 1f, settings, Fs);
        HrtfParams d2 = HrtfSpatializer.Compute(0f, 0f, 2f, 1f, settings, Fs);
        HrtfParams d4 = HrtfSpatializer.Compute(0f, 0f, 4f, 1f, settings, Fs);
        HrtfParams nan = HrtfSpatializer.Compute(0f, 0f, float.NaN, 1f, settings, Fs);

        Assert.InRange(near.DistanceGain, 1.99f, 2.01f);
        Assert.Equal(1f, refDist.DistanceGain, 5);
        Assert.InRange(d2.DistanceGain, 0.49f, 0.51f);
        Assert.InRange(d4.DistanceGain, 0.24f, 0.26f);
        Assert.Equal(1f, nan.DistanceGain, 5);
        Assert.True(d4.DistanceGain < d2.DistanceGain && d2.DistanceGain < refDist.DistanceGain);
        Assert.Equal(0f, refDist.AirCutoffHz, 5);
        Assert.True(d2.AirCutoffHz > 0f);
        Assert.True(d4.AirCutoffHz < d2.AirCutoffHz);

        HrtfParams far = HrtfSpatializer.Compute(0f, 0f, 200f, 1f, settings, Fs);
        Assert.True(far.AirCutoffHz < d4.AirCutoffHz);
        Assert.InRange(far.DistanceGain, 0.004f, 0.006f);

        var hrtf = new HrtfSpatializer();
        PcmBuffer mono = Mono(Fs, 0.2f, (1000f, 0.3f));
        float rms1 = hrtf.Spatialize(mono, 0f, 0f, 1f).Rms();
        float rms2 = hrtf.Spatialize(mono, 0f, 0f, 2f).Rms();
        float rms4 = hrtf.Spatialize(mono, 0f, 0f, 4f).Rms();
        Assert.InRange(rms2 / rms1, 0.42f, 0.58f);
        Assert.InRange(rms4 / rms1, 0.2f, 0.32f);

        PcmBuffer highTone = Mono(Fs, 0.2f, (6000f, 0.3f));
        PcmBuffer lowTone = Mono(Fs, 0.2f, (150f, 0.3f));
        float nearRatio = hrtf.Spatialize(highTone, 0f, 0f, 1f).Rms() / hrtf.Spatialize(lowTone, 0f, 0f, 1f).Rms();
        float farRatio = hrtf.Spatialize(highTone, 0f, 0f, 200f).Rms() / hrtf.Spatialize(lowTone, 0f, 0f, 200f).Rms();
        Assert.True(farRatio < nearRatio * 0.5f, $"air absorption: near={nearRatio}, far={farRatio}");
    }

    [Fact]
    public void Motion_IsContinuous_AndProducesNoClicks()
    {
        var hrtf = new HrtfSpatializer();
        PcmBuffer mono = Mono(22050, 0.12f, (300f, 0.4f));
        PcmBuffer a = hrtf.Spatialize(mono, 0.0f, 0f, 1f);
        PcmBuffer b = hrtf.Spatialize(mono, 0.02f, 0f, 1f);
        PcmBuffer c = hrtf.Spatialize(mono, 0.05f, 0f, 1f);

        double diffSum = 0.0;
        double refSum = 0.0;
        for (int i = 0; i < a.Frames; i++)
        {
            double dl = a.Left[i] - b.Left[i];
            double dr = a.Right[i] - b.Right[i];
            diffSum += (dl * dl) + (dr * dr);
            refSum += (a.Left[i] * a.Left[i]) + (a.Right[i] * a.Right[i]);
        }

        double rel = Math.Sqrt(diffSum / Math.Max(refSum, 1e-12));
        Assert.True(rel < 0.12, $"source motion should be continuous: rel diff {rel}");

        double diffFar = 0.0;
        for (int i = 0; i < a.Frames; i++)
        {
            double dl = a.Left[i] - c.Left[i];
            double dr = a.Right[i] - c.Right[i];
            diffFar += (dl * dl) + (dr * dr);
        }

        Assert.True(diffFar > diffSum);

        float inputStep = mono.MaxStep();
        Assert.True(b.Left[0] == 0f && b.Right[0] == 0f);
        Assert.True(a.MaxStep() <= inputStep * 1.5f + 0.02f, $"click detected: max step {a.MaxStep()} vs {inputStep}");
        for (int i = 0; i < a.Frames; i++)
        {
            Assert.True(float.IsFinite(a.Left[i]) && float.IsFinite(a.Right[i]));
        }
    }

    [Fact]
    public void PeakEnergyAndDc_StayWithinLimits_AndNonFiniteInputIsSanitized()
    {
        var hrtf = new HrtfSpatializer();
        PcmBuffer mono = Mono(Fs, 0.25f, (500f, 0.8f));
        float inputPeak = mono.Peak();
        float inputRms = mono.Rms();

        PcmBuffer front = hrtf.Spatialize(mono, 0f, 0f, 1f);
        Assert.True(front.Peak() <= inputPeak * 1.01f + 1e-6f, $"peak grew: {front.Peak()} vs {inputPeak}");
        Assert.True(front.Peak() >= inputPeak * 0.5f);
        Assert.InRange(front.Rms() / inputRms, 0.7f, 1.3f);
        Assert.True(front.DcOffset() < 0.005f, $"DC {front.DcOffset()}");

        foreach (float azimuth in new[] { 0f, 0.7f, MathF.PI * 0.5f, 2.4f, MathF.PI, -1.2f })
        {
            PcmBuffer s = hrtf.Spatialize(mono, azimuth, 0.4f, 0.05f);
            Assert.True(s.Peak() <= 0.98f + 1e-5f, $"ceiling exceeded at az={azimuth}: {s.Peak()}");
            Assert.True(s.DcOffset() < 0.01f, $"DC at az={azimuth}: {s.DcOffset()}");
            Assert.True(s.Rms() > 1e-4f);
        }

        var dirty = new float[512];
        for (int i = 0; i < dirty.Length; i++)
        {
            dirty[i] = i % 7 == 0 ? float.NaN : i % 11 == 0 ? float.PositiveInfinity : (float)Math.Sin(i * 0.1);
        }

        dirty[3] = float.NegativeInfinity;
        var dirtyBuffer = new PcmBuffer(Fs, 1, dirty);
        PcmBuffer clean = hrtf.Spatialize(dirtyBuffer, 0.9f, 0.1f, 1.5f);
        for (int i = 0; i < clean.Frames; i++)
        {
            Assert.True(float.IsFinite(clean.Left[i]));
            Assert.True(float.IsFinite(clean.Right[i]));
        }

        Assert.True(clean.Peak() <= 0.98f + 1e-5f);
    }

    [Fact]
    public void AnyBufferLength_AndStereoInput_AreSupported()
    {
        var hrtf = new HrtfSpatializer();
        foreach (int length in new[] { 0, 1, 2, 17, 999 })
        {
            float[] data = new float[length];
            if (length > 0)
            {
                data[0] = 0.5f;
            }

            var mono = new PcmBuffer(22050, 1, data);
            PcmBuffer stereo = hrtf.Spatialize(mono, 1.1f, -0.3f, 2f);
            Assert.Equal(2, stereo.Channels);
            Assert.Equal(length, stereo.Frames);
            for (int i = 0; i < length; i++)
            {
                Assert.True(float.IsFinite(stereo.Left[i]) && float.IsFinite(stereo.Right[i]));
            }
        }

        var stereoInput = new PcmBuffer(Fs, 2, new float[2000], new float[2000]);
        for (int i = 0; i < 2000; i++)
        {
            stereoInput.Left[i] = 0.4f * MathF.Sin(i * 0.05f);
            stereoInput.Right[i] = 0.4f * MathF.Sin(i * 0.05f);
        }

        PcmBuffer fromStereo = hrtf.Spatialize(stereoInput, 0f, 0f, 1f);
        Assert.Equal(2, fromStereo.Channels);
        Assert.Equal(2000, fromStereo.Frames);
        Assert.True(fromStereo.Rms() > 0.05f);
    }

    [Fact]
    public void BypassAndPresets_BehavePredictably_AndSettingsAreNaNProof()
    {
        PcmBuffer mono = Mono(22050, 0.05f, (500f, 0.3f));
        var bypass = new HrtfSpatializer(HrtfSettings.Bypass);
        PcmBuffer bypassed = bypass.Spatialize(mono, 1.2f, 0.5f, 5f);
        for (int i = 0; i < mono.Frames; i++)
        {
            Assert.Equal(mono.Left[i], bypassed.Left[i]);
            Assert.Equal(mono.Left[i], bypassed.Right[i]);
        }

        var zero = new HrtfSpatializer(new HrtfSettings { Strength = 0f });
        PcmBuffer zeroed = zero.Spatialize(mono, 1.2f, 0.5f, 5f);
        Assert.Equal(PcmEncoder.Encode16Le(bypassed), PcmEncoder.Encode16Le(zeroed));

        var speakers = new HrtfSpatializer(HrtfSettings.Speakers);
        var lowSpec = new HrtfSpatializer(HrtfSettings.LowSpec);
        Assert.Equal(PcmEncoder.Encode16Le(speakers.Spatialize(mono, 0.8f, 0f, 1f)), PcmEncoder.Encode16Le(speakers.Spatialize(mono, 0.8f, 0f, 1f)));
        Assert.Equal(PcmEncoder.Encode16Le(lowSpec.Spatialize(mono, 0.8f, 0f, 1f)), PcmEncoder.Encode16Le(lowSpec.Spatialize(mono, 0.8f, 0f, 1f)));

        HrtfParams weird = HrtfSpatializer.Compute(
            float.NaN,
            float.NegativeInfinity,
            float.PositiveInfinity,
            -3f,
            new HrtfSettings
            {
                Strength = float.NaN,
                MaxItdMs = float.NaN,
                PinnaStrength = float.PositiveInfinity,
                AirAbsorptionScale = -5f,
                PeakCeiling = float.NaN,
            },
            Fs);
        Assert.True(float.IsFinite(weird.AzimuthRad));
        Assert.InRange(weird.ElevationRad, -MathF.PI * 0.5f, MathF.PI * 0.5f);
        Assert.True(float.IsFinite(weird.ItdLeftMs) && weird.ItdLeftMs >= 0f && weird.ItdLeftMs <= 1f);
        Assert.InRange(weird.DistanceGain, 0f, 4f);
        Assert.True(float.IsFinite(weird.ShadowLeft) && weird.ShadowLeft >= 0f && weird.ShadowLeft <= 1f);

        PcmBuffer extreme = new HrtfSpatializer().Spatialize(mono, float.NaN, float.NaN, float.NaN, float.NaN);
        for (int i = 0; i < extreme.Frames; i++)
        {
            Assert.True(float.IsFinite(extreme.Left[i]) && float.IsFinite(extreme.Right[i]));
        }
    }

    [Fact]
    public void SpatializeInto_ReusesArrays_AndValidatesArguments()
    {
        var hrtf = new HrtfSpatializer();
        PcmBuffer mono = Mono(Fs, 0.05f, (600f, 0.3f));
        float[] left = new float[mono.Frames];
        float[] right = new float[mono.Frames];
        hrtf.SpatializeInto(mono, 0.5f, 0f, 1.2f, left, right);
        PcmBuffer expected = hrtf.Spatialize(mono, 0.5f, 0f, 1.2f);
        Assert.Equal(expected.Left, left);
        Assert.Equal(expected.Right, right);

        Assert.Throws<ArgumentNullException>(() => hrtf.Spatialize(null!, 0f, 0f, 1f));
        Assert.Throws<ArgumentNullException>(() => hrtf.SpatializeInto(mono, 0f, 0f, 1f, null!, right));
        Assert.Throws<ArgumentException>(() => hrtf.SpatializeInto(mono, 0f, 0f, 1f, new float[2], right));
        Assert.Throws<ArgumentNullException>(() => hrtf.SpatializeInto(mono, 0f, 0f, 1f, left, null!));
    }

    private static PcmBuffer Mono(int sampleRate, float seconds, params (float Hz, float Amp)[] partials)
    {
        int frames = (int)MathF.Round(sampleRate * seconds);
        var data = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            double t = i / (double)sampleRate;
            double sum = 0.0;
            foreach ((float hz, float amp) in partials)
            {
                sum += amp * Math.Sin(2.0 * Math.PI * hz * t);
            }

            data[i] = (float)sum;
        }

        return new PcmBuffer(sampleRate, 1, data);
    }

    private static float DifferenceRms(float[] channel)
    {
        if (channel.Length < 2)
        {
            return 0f;
        }

        double sum = 0.0;
        for (int i = 1; i < channel.Length; i++)
        {
            double d = channel[i] - channel[i - 1];
            sum += d * d;
        }

        return (float)Math.Sqrt(sum / (channel.Length - 1));
    }

    private static int EstimateLag(PcmBuffer stereo)
    {
        const int MaxLag = 96;
        float[] l = stereo.Left;
        float[] r = stereo.Right;
        int frames = stereo.Frames;
        double best = double.NegativeInfinity;
        int bestLag = 0;
        for (int lag = -MaxLag; lag <= MaxLag; lag++)
        {
            int start = Math.Max(0, -lag);
            int end = Math.Min(frames, frames - lag);
            double sum = 0.0;
            for (int n = start; n < end; n++)
            {
                sum += l[n] * r[n + lag];
            }

            if (sum > best)
            {
                best = sum;
                bestLag = lag;
            }
        }

        return bestLag;
    }
}
