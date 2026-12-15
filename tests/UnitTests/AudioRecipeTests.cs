using System;
using System.Collections.Generic;
using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class AudioRecipeTests
{
    private static readonly Lazy<PcmBuffer> MenuAmbience = new(() => AudioBank.RenderMenuAmbience());
    private static readonly Lazy<PcmBuffer> SpaceLoop = new(() => AudioBank.RenderSpaceLoop());
    private static readonly Lazy<PcmBuffer> PortalAbsorb = new(() => AudioBank.RenderPortalAbsorb());
    private static readonly Lazy<PcmBuffer> PortalHold = new(() => AudioBank.RenderPortalHold());
    private static readonly Lazy<PcmBuffer> PortalImpact = new(() => AudioBank.RenderPortalImpact());
    private static readonly Lazy<PcmBuffer> PortalRelease = new(() => AudioBank.RenderPortalRelease());
    private static readonly Lazy<PcmBuffer> CockpitHum = new(() => AudioBank.RenderCockpitHum());

    private static readonly Dictionary<UiCue, float> UiExpectedPeakDb = new()
    {
        [UiCue.Hover] = -20f,
        [UiCue.Click] = -12f,
        [UiCue.Confirm] = -10f,
        [UiCue.Back] = -13f,
        [UiCue.Denied] = -10f,
        [UiCue.Error] = -8f,
        [UiCue.Type] = -22f,
        [UiCue.PanelOpen] = -15f,
        [UiCue.PanelClose] = -16f,
        [UiCue.ToggleOn] = -15f,
        [UiCue.ToggleOff] = -16f,
        [UiCue.Slider] = -20f,
        [UiCue.MapPing] = -14f,
        [UiCue.TargetLock] = -11f,
        [UiCue.FuelWarning] = -15f,
        [UiCue.ScannerContact] = -21f,
        [UiCue.DockingComplete] = -12f,
    };

    [Fact]
    public void AllUiCues_HaveCatalogPeakAndNoClippingOrDc()
    {
        foreach (UiCue cue in Enum.GetValues<UiCue>())
        {
            PcmBuffer buffer = AudioBank.RenderUi(cue);
            Assert.Equal(UiSynth.SampleRate, buffer.SampleRate);
            Assert.Equal(1, buffer.Channels);
            Assert.True(buffer.Frames > 400, $"{cue}: too short ({buffer.Frames})");
            double peakDb = PcmOps.ToDb(buffer.Peak());
            Assert.InRange(peakDb, UiExpectedPeakDb[cue] - 0.15, UiExpectedPeakDb[cue] + 0.15);
            Assert.True(peakDb <= -1.0, $"{cue}: peak {peakDb} above −1 dBFS");
            Assert.True(buffer.Rms() > 1e-4f, $"{cue}: silent");
            Assert.True(buffer.DcOffset() < 0.01f, $"{cue}: DC {buffer.DcOffset()}");
            for (int i = 0; i < buffer.Frames; i++)
            {
                Assert.True(float.IsFinite(buffer.Left[i]), $"{cue}: non-finite sample");
            }
        }
    }

    [Fact]
    public void UiCues_AreDeterministic_AndTypeVariantsDiffer()
    {
        byte[] first = PcmEncoder.Encode16Le(AudioBank.RenderUi(UiCue.Click));
        byte[] second = PcmEncoder.Encode16Le(AudioBank.RenderUi(UiCue.Click));
        Assert.Equal(first, second);

        byte[] hoverA = PcmEncoder.Encode16Le(AudioBank.RenderUi(UiCue.Hover));
        byte[] hoverB = PcmEncoder.Encode16Le(AudioBank.RenderUi(UiCue.Hover));
        Assert.Equal(hoverA, hoverB);

        PcmBuffer[] variants = AudioBank.RenderTypeVariants();
        Assert.Equal(4, variants.Length);
        var distinct = new HashSet<string>();
        foreach (PcmBuffer variant in variants)
        {
            Assert.Equal(UiSynth.SampleRate, variant.SampleRate);
            Assert.Equal(617, variant.Frames);
            distinct.Add(Convert.ToHexString(PcmEncoder.Encode16Le(variant)));
            Assert.InRange(PcmOps.ToDb(variant.Peak()), -22.2, -21.8);
        }

        Assert.Equal(4, distinct.Count);
        Assert.True(AudioBank.HasVariants(UiCue.Type));
        Assert.Equal(4, AudioBank.VariantCount(UiCue.Type));
        Assert.Equal(1, AudioBank.VariantCount(UiCue.Click));
    }

    [Fact]
    public void MenuAmbience_IsSeamlessStereoAtQuietTarget()
    {
        PcmBuffer buffer = MenuAmbience.Value;
        Assert.Equal(MenuSynth.SampleRate, buffer.SampleRate);
        Assert.Equal(2, buffer.Channels);
        Assert.Equal((int)(MenuSynth.DurationSeconds * MenuSynth.SampleRate), buffer.Frames);

        double rmsDb = PcmOps.ToDb(buffer.Rms());
        double peakDb = PcmOps.ToDb(buffer.Peak());
        Assert.InRange(rmsDb, -27.5, -23.5);
        Assert.True(peakDb <= -11.5, $"menu peak {peakDb} dBFS above −11.5");
        Assert.True(peakDb <= -1.0);
        Assert.True(buffer.DcOffset() < 0.002f, $"menu DC {buffer.DcOffset()}");
        AssertSeamlessLoop(buffer, maxSeam: 0.02f);

        // Стерео-ширина присутствует, но каналы коррелированы.
        Assert.NotEqual(buffer.Left[12345], buffer.Right[12345]);
        float leftRms = buffer.ChannelRms(0);
        float rightRms = buffer.ChannelRms(1);
        Assert.InRange(PcmOps.ToDb(leftRms / rightRms), -0.5, 0.5);
    }

    [Fact]
    public void AudioSeeds_AreDeterministicAndSeedDependent()
    {
        Assert.Equal(AudioSeeds.Menu(0), AudioSeeds.Menu(0));
        Assert.NotEqual(AudioSeeds.Menu(0), AudioSeeds.Menu(1));
        Assert.NotEqual(AudioSeeds.Space(0), AudioSeeds.Space(1));
        Assert.Equal(AudioSeeds.Ui("click", 0), AudioSeeds.Ui("click", 0));
        Assert.NotEqual(AudioSeeds.Ui("click", 0), AudioSeeds.Ui("click", 1));
        Assert.Equal(0x5549_0001UL, AudioSeeds.UiRoot);
    }

    [Fact]
    public void SpaceAmbience_IsQuietSeamlessAndLowPeak()
    {
        PcmBuffer buffer = SpaceLoop.Value;
        Assert.Equal(SpaceSynth.SampleRate, buffer.SampleRate);
        Assert.Equal(2, buffer.Channels);
        Assert.Equal((int)(SpaceSynth.DurationSeconds * SpaceSynth.SampleRate), buffer.Frames);

        double rmsDb = PcmOps.ToDb(buffer.Rms());
        double peakDb = PcmOps.ToDb(buffer.Peak());
        Assert.InRange(rmsDb, -46.8, -43.2);
        Assert.True(peakDb <= -30.0, $"space peak {peakDb} dBFS above −30");
        Assert.True(peakDb <= -1.0);
        Assert.True(buffer.DcOffset() < 0.002f, $"space DC {buffer.DcOffset()}");
        AssertSeamlessLoop(buffer, maxSeam: 0.01f);

        // Каналы почти моно: корреляция высокая.
        double sumLR = 0.0;
        double sumL2 = 0.0;
        double sumR2 = 0.0;
        for (int i = 0; i < buffer.Frames; i += 7)
        {
            double l = buffer.Left[i];
            double r = buffer.Right[i];
            sumLR += l * r;
            sumL2 += l * l;
            sumR2 += r * r;
        }

        double corr = sumLR / Math.Sqrt(sumL2 * sumR2);
        Assert.True(corr > 0.75, $"space stereo correlation {corr:F3} should be high");
    }

    [Fact]
    public void SpaceEvents_AreDeterministicVariedAndBelowClipping()
    {
        foreach (SfxCue cue in Enum.GetValues<SfxCue>())
        {
            var distinct = new HashSet<string>();
            for (int variant = 0; variant < 5; variant++)
            {
                PcmBuffer buffer = AudioBank.RenderSpaceEvent(cue, variant);
                Assert.Equal(2, buffer.Channels);
                Assert.Equal(SpaceSynth.SampleRate, buffer.SampleRate);
                double duration = buffer.Frames / (double)buffer.SampleRate;
                double minDuration = cue switch
                {
                    SfxCue.PlasmaWhistler => 0.5,
                    SfxCue.PlasmaChorus => 0.5,
                    _ => 0.2,
                };
                double maxDuration = cue switch
                {
                    SfxCue.PlasmaWhistler => 0.82,
                    SfxCue.PlasmaChorus => 1.5,
                    _ => 0.9,
                };
                Assert.InRange(duration, minDuration, maxDuration);
                double peakDb = PcmOps.ToDb(buffer.Peak());
                Assert.InRange(peakDb, -24.2, -23.8);
                Assert.True(peakDb <= -1.0);
                Assert.True(buffer.Rms() > 1e-4f, $"{cue}/{variant}: silent");
                Assert.True(buffer.DcOffset() < 0.01f);
                distinct.Add(Convert.ToHexString(PcmEncoder.Encode16Le(buffer)));
            }

            Assert.True(distinct.Count >= 3, $"{cue}: variants should differ ({distinct.Count}/5)");
        }

        PcmBuffer again = AudioBank.RenderSpaceEvent(SfxCue.PlasmaWhistler, 2);
        PcmBuffer first = AudioBank.RenderSpaceEvent(SfxCue.PlasmaWhistler, 2);
        Assert.Equal(PcmEncoder.Encode16Le(first), PcmEncoder.Encode16Le(again));
    }

    [Fact]
    public void PortalAbsorb_RisesToPeakWithoutTrailingFade()
    {
        PcmBuffer buffer = PortalAbsorb.Value;
        Assert.Equal(PortalSynth.SampleRate, buffer.SampleRate);
        Assert.Equal(2, buffer.Channels);
        Assert.Equal((int)MathF.Round(PortalSynth.DefaultAbsorbSeconds * PortalSynth.SampleRate), buffer.Frames);
        double peakDb = PcmOps.ToDb(buffer.Peak());
        Assert.InRange(peakDb, -6.2, -5.8);
        Assert.True(peakDb <= -1.0);

        int window = buffer.SampleRate / 50; // 20 мс
        float startRms = buffer.WindowRms(0, window);
        float endRms = buffer.WindowRms(buffer.Frames - window, window);
        Assert.True(endRms > startRms * 8f, $"absorb should rise: start {startRms}, end {endRms}");
        Assert.True(endRms > 0.05f, $"absorb end too quiet: {endRms}");
        Assert.True(buffer.DcOffset() < 0.02f, $"absorb DC {buffer.DcOffset()}");

        // Масштабирование длительности сохраняет пик и форму огибающей.
        PcmBuffer longer = PortalSynth.Absorb(0.7f);
        Assert.InRange(longer.Frames / (double)longer.SampleRate, 0.699, 0.701);
        Assert.InRange(PcmOps.ToDb(longer.Peak()), -6.2, -5.8);
        for (int i = 0; i < longer.Frames; i += 97)
        {
            Assert.True(float.IsFinite(longer.Left[i]) && float.IsFinite(longer.Right[i]));
        }
    }

    [Fact]
    public void PortalHoldLoop_IsSeamlessAtTransitionLevel()
    {
        PcmBuffer buffer = PortalHold.Value;
        Assert.Equal(PortalSynth.SampleRate, buffer.SampleRate);
        Assert.Equal(2, buffer.Channels);
        Assert.Equal((int)MathF.Round(PortalSynth.HoldLoopSeconds * PortalSynth.SampleRate), buffer.Frames);
        double rmsDb = PcmOps.ToDb(buffer.Rms());
        double peakDb = PcmOps.ToDb(buffer.Peak());
        Assert.InRange(rmsDb, -15.0, -13.0);
        Assert.True(peakDb <= -2.4, $"hold peak {peakDb} above −2.4");
        Assert.True(peakDb <= -1.0);
        Assert.True(buffer.DcOffset() < 0.002f, $"hold DC {buffer.DcOffset()}");
        AssertSeamlessLoop(buffer, maxSeam: 0.1f);
    }

    [Fact]
    public void PortalImpact_AndRelease_HaveBoomAndDecayingTail()
    {
        PcmBuffer impact = PortalImpact.Value;
        Assert.Equal(PortalSynth.SampleRate, impact.SampleRate);
        Assert.Equal(2, impact.Channels);
        Assert.InRange(PcmOps.ToDb(impact.Peak()), -4.8, -4.2);
        int tailWindow = impact.SampleRate / 20;
        Assert.True(impact.WindowRms(0, tailWindow) > impact.WindowRms(impact.Frames - tailWindow, tailWindow) * 4f);
        Assert.True(PcmOps.ToDb(impact.WindowRms(impact.Frames - tailWindow, tailWindow)) < -45.0);

        PcmBuffer release = PortalRelease.Value;
        int expectedFrames = (int)MathF.Round(
            (PortalSynth.DefaultReleaseSeconds + PortalSynth.ReleaseTailSeconds) * PortalSynth.SampleRate);
        Assert.Equal(expectedFrames, release.Frames);
        Assert.Equal(2, release.Channels);
        double peakDb = PcmOps.ToDb(release.Peak());
        Assert.InRange(peakDb, -5.2, -4.8);
        Assert.True(peakDb <= -1.0);
        float releaseStart = release.WindowRms(0, tailWindow);
        float releaseEnd = release.WindowRms(release.Frames - tailWindow, tailWindow);
        Assert.True(releaseStart > 0.02f, $"release start too quiet: {releaseStart}");
        Assert.True(PcmOps.ToDb(releaseEnd) < -60.0, $"release tail too loud: {PcmOps.ToDb(releaseEnd)} dBFS");
        Assert.True(release.DcOffset() < 0.01f, $"release DC {release.DcOffset()}");
        Assert.True(float.IsFinite(release.Left[release.Frames - 1]));
        Assert.True(MathF.Abs(release.Left[release.Frames - 1]) < 1e-4f);
    }

    [Fact]
    public void CockpitHum_AndEngineAnchors_MatchLevelsAndLoopSeams()
    {
        PcmBuffer hum = CockpitHum.Value;
        Assert.Equal(FlightSynth.SampleRate, hum.SampleRate);
        Assert.Equal(2, hum.Channels);
        Assert.Equal((int)(FlightSynth.CockpitHumSeconds * FlightSynth.SampleRate), hum.Frames);
        Assert.InRange(PcmOps.ToDb(hum.Rms()), -34.6, -33.4);
        Assert.True(PcmOps.ToDb(hum.Peak()) <= -24.0, $"cockpit peak {PcmOps.ToDb(hum.Peak())}");
        Assert.True(hum.DcOffset() < 0.002f);
        AssertSeamlessLoop(hum, maxSeam: 0.01f);

        float[] anchors = { 0.25f, 0.6f, 1.0f };
        float[] targetRms = { -30f, -23f, -16f };
        float previousRms = float.NegativeInfinity;
        foreach (float thrust in anchors)
        {
            PcmBuffer engine = AudioBank.RenderEngineThrust(thrust);
            Assert.Equal(FlightSynth.SampleRate, engine.SampleRate);
            Assert.Equal(2, engine.Channels);
            Assert.Equal((int)(FlightSynth.EngineLoopSeconds * FlightSynth.SampleRate), engine.Frames);
            double rmsDb = PcmOps.ToDb(engine.Rms());
            int index = Array.IndexOf(anchors, thrust);
            Assert.InRange(rmsDb, targetRms[index] - 0.6, targetRms[index] + 0.6);
            Assert.True(rmsDb > previousRms);
            previousRms = (float)rmsDb;
            Assert.True(PcmOps.ToDb(engine.Peak()) <= -6.0, $"engine peak {PcmOps.ToDb(engine.Peak())}");
            Assert.True(engine.DcOffset() < 0.005f);
            AssertSeamlessLoop(engine, maxSeam: 0.05f);
        }
    }

    private static void AssertSeamlessLoop(PcmBuffer buffer, float maxSeam)
    {
        float seam = LoopTools.SeamDiscontinuity(buffer);
        float maxStep = buffer.MaxStep();
        Assert.True(seam <= maxSeam, $"loop seam {seam} exceeds {maxSeam}");
        Assert.True(seam <= maxStep + 0.005f, $"loop seam {seam} larger than natural step {maxStep}");

        int window = Math.Min(buffer.Frames / 4, buffer.SampleRate / 20);
        float firstRms = buffer.WindowRms(0, window);
        float lastRms = buffer.WindowRms(buffer.Frames - window, window);
        double diffDb = Math.Abs(PcmOps.ToDb(firstRms / lastRms));
        Assert.InRange(diffDb, 0.0, 2.5);
    }
}
