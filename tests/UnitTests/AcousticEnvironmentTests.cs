using System;
using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class AcousticEnvironmentTests
{
    private const int Fs = 22050;

    [Fact]
    public void Environments_ExposePhysicalConstants_AndPropagationDelays()
    {
        Assert.Equal(0f, AcousticEnvironment.Vacuum.SpeedOfSoundMps);
        Assert.True(AcousticEnvironment.Vacuum.IsVacuum);
        Assert.Equal(0f, AcousticEnvironment.Vacuum.PropagationDelaySeconds(100f));
        Assert.False(AcousticEnvironment.Cockpit.IsVacuum);
        Assert.InRange(AcousticEnvironment.Cockpit.SpeedOfSoundMps, 340f, 346f);
        Assert.InRange(AcousticEnvironment.PlanetAtmosphere.PropagationDelaySeconds(343f), 0.99f, 1.01f);
        Assert.InRange(AcousticEnvironment.Underwater.SpeedOfSoundMps, 1470f, 1490f);
        Assert.InRange(AcousticEnvironment.Underwater.PropagationDelaySeconds(1480f), 0.99f, 1.01f);
        Assert.Equal(0f, AcousticEnvironment.PlanetAtmosphere.PropagationDelaySeconds(-5f));
        Assert.Equal(0f, AcousticEnvironment.PlanetAtmosphere.PropagationDelaySeconds(float.NaN));
    }

    [Fact]
    public void Vacuum_AirborneIsSilent_ButRadioOnboardAndHullAreAudible()
    {
        AcousticEnvironment vacuum = AcousticEnvironment.Vacuum;
        AcousticTransmission air = vacuum.Resolve(SoundRoute.Airborne);
        Assert.Equal(0f, air.Gain);
        Assert.False(air.IsAudible);

        AcousticTransmission radio = vacuum.Resolve(SoundRoute.Radio);
        AcousticTransmission onboard = vacuum.Resolve(SoundRoute.Onboard);
        foreach (AcousticTransmission direct in new[] { radio, onboard })
        {
            Assert.Equal(1f, direct.Gain);
            Assert.True(direct.IsAudible);
            Assert.True(direct.LowPassHz <= 0f, $"direct route must not be low-passed: {direct.LowPassHz}");
            Assert.True(direct.HighPassHz <= 0f);
            Assert.Equal(0f, direct.ReverbWet);
            Assert.Equal(0f, direct.ResonanceDb);
            Assert.Equal(0f, direct.SpeedOfSoundMps);
        }

        AcousticTransmission hull = vacuum.Resolve(SoundRoute.HullStructural);
        Assert.True(hull.IsAudible);
        Assert.InRange(hull.Gain, 0.2f, 0.7f);
        Assert.InRange(hull.LowPassHz, 200f, 600f);
        Assert.InRange(hull.HighPassHz, 20f, 60f);
        Assert.True(hull.ResonanceDb > 0f && hull.ResonanceDb <= 6f);
        Assert.InRange(hull.ResonanceHz, 100f, 400f);
        Assert.InRange(hull.ReverbWet, 0f, 0.15f);
        Assert.True(hull.LowPassHz < radio.LowPassHz || radio.LowPassHz <= 0f);
        Assert.True(hull.Gain < radio.Gain);
    }

    [Theory]
    [InlineData(AcousticSpace.Vacuum)]
    [InlineData(AcousticSpace.Cockpit)]
    [InlineData(AcousticSpace.StationInterior)]
    [InlineData(AcousticSpace.PlanetAtmosphere)]
    [InlineData(AcousticSpace.Underwater)]
    public void RadioAndOnboard_AreNeverMuffledByAnyEnvironment(AcousticSpace space)
    {
        AcousticEnvironment env = AcousticEnvironment.ForSpace(space);
        foreach (SoundRoute route in new[] { SoundRoute.Radio, SoundRoute.Onboard })
        {
            AcousticTransmission t = env.Resolve(route);
            Assert.Equal(1f, t.Gain);
            Assert.True(t.LowPassHz <= 0f, $"{space}/{route}: unexpected low-pass {t.LowPassHz}");
            Assert.True(t.HighPassHz <= 0f, $"{space}/{route}: unexpected high-pass {t.HighPassHz}");
            Assert.Equal(0f, t.ReverbWet);
            Assert.Equal(0f, t.ResonanceDb);
            Assert.Equal(0f, t.SpeedOfSoundMps);
            Assert.Equal(1f, env.Resolve(route).Gain);
        }
    }

    [Fact]
    public void NonVacuum_AirborneIsFullSpectrum_AndStationHasMostReverb()
    {
        foreach (AcousticSpace space in new[]
                 {
                     AcousticSpace.Cockpit, AcousticSpace.StationInterior, AcousticSpace.PlanetAtmosphere, AcousticSpace.Underwater,
                 })
        {
            AcousticEnvironment env = AcousticEnvironment.ForSpace(space);
            AcousticTransmission air = env.Resolve(SoundRoute.Airborne);
            Assert.True(air.IsAudible);
            Assert.True(air.Gain >= 0.8f, $"{space}: airborne gain {air.Gain}");
            Assert.True(air.SpeedOfSoundMps >= 340f);
            Assert.InRange(air.ReverbWet, 0f, 0.4f);
        }

        AcousticTransmission stationAir = AcousticEnvironment.StationInterior.Resolve(SoundRoute.Airborne);
        AcousticTransmission cockpitAir = AcousticEnvironment.Cockpit.Resolve(SoundRoute.Airborne);
        AcousticTransmission planetAir = AcousticEnvironment.PlanetAtmosphere.Resolve(SoundRoute.Airborne);
        Assert.Equal(1f, stationAir.Gain);
        Assert.Equal(0f, stationAir.LowPassHz);
        Assert.Equal(0f, stationAir.HighPassHz);
        Assert.True(stationAir.ReverbWet > cockpitAir.ReverbWet);
        Assert.True(cockpitAir.ReverbWet > planetAir.ReverbWet);
        Assert.True(planetAir.ReverbWet > 0f);

        AcousticTransmission underwaterAir = AcousticEnvironment.Underwater.Resolve(SoundRoute.Airborne);
        Assert.InRange(underwaterAir.LowPassHz, 300f, 1000f);
        Assert.InRange(underwaterAir.HighPassHz, 40f, 120f);
        Assert.InRange(underwaterAir.SpeedOfSoundMps, 1470f, 1490f);
        Assert.True(underwaterAir.ReverbWet > stationAir.ReverbWet);
    }

    [Fact]
    public void HullRoute_IsAlwaysLowPassed_AndMonotonicAcrossSpaces()
    {
        AcousticTransmission vacuumHull = AcousticEnvironment.Vacuum.Resolve(SoundRoute.HullStructural);
        AcousticTransmission stationHull = AcousticEnvironment.StationInterior.Resolve(SoundRoute.HullStructural);
        AcousticTransmission cockpitHull = AcousticEnvironment.Cockpit.Resolve(SoundRoute.HullStructural);
        AcousticTransmission planetHull = AcousticEnvironment.PlanetAtmosphere.Resolve(SoundRoute.HullStructural);
        AcousticTransmission underwaterHull = AcousticEnvironment.Underwater.Resolve(SoundRoute.HullStructural);
        AcousticTransmission[] hulls = { vacuumHull, stationHull, cockpitHull, planetHull, underwaterHull };
        foreach (AcousticTransmission hull in hulls)
        {
            Assert.True(hull.IsAudible);
            Assert.InRange(hull.LowPassHz, 200f, 600f);
            Assert.True(hull.Gain < 0.8f);
            Assert.True(hull.ResonanceDb > 0f);
        }

        Assert.True(vacuumHull.LowPassHz < stationHull.LowPassHz);
        Assert.True(stationHull.LowPassHz < cockpitHull.LowPassHz);
        Assert.True(cockpitHull.LowPassHz < planetHull.LowPassHz);
    }

    [Fact]
    public void ForState_MapsGameStatesToPhysicalSpaces()
    {
        Assert.Equal(AcousticSpace.Vacuum, AcousticEnvironment.ForState(AudioState.Flight).Space);
        Assert.Equal(AcousticSpace.Vacuum, AcousticEnvironment.ForState(AudioState.None).Space);
        Assert.Equal(AcousticSpace.StationInterior, AcousticEnvironment.ForState(AudioState.Docked).Space);
        Assert.Equal(AcousticSpace.PlanetAtmosphere, AcousticEnvironment.ForState(AudioState.Planet).Space);
        Assert.Equal(AcousticSpace.Underwater, AcousticEnvironment.ForState(AudioState.Underwater).Space);
        Assert.False(AcousticEnvironment.ForState(AudioState.Menu).IsVacuum);

        // Состояния без вакуума не глушат воздушные источники.
        foreach (AudioState state in new[] { AudioState.Menu, AudioState.Docked, AudioState.Planet, AudioState.Underwater })
        {
            Assert.True(AcousticEnvironment.ForState(state).Resolve(SoundRoute.Airborne).IsAudible, state.ToString());
        }

        Assert.False(AcousticEnvironment.ForState(AudioState.Flight).Resolve(SoundRoute.Airborne).IsAudible);
        Assert.True(AcousticEnvironment.ForState(AudioState.Flight).Resolve(SoundRoute.Radio).IsAudible);
        Assert.True(AcousticEnvironment.ForState(AudioState.Flight).Resolve(SoundRoute.Onboard).IsAudible);
        Assert.True(AcousticEnvironment.ForState(AudioState.Flight).Resolve(SoundRoute.HullStructural).IsAudible);
    }

    [Fact]
    public void Resolve_IsDeterministic_AndIndependentOfDistance()
    {
        AcousticEnvironment env = AcousticEnvironment.StationInterior;
        AcousticTransmission a = env.Resolve(SoundRoute.Airborne, 1f);
        AcousticTransmission b = env.Resolve(SoundRoute.Airborne, 500f);
        Assert.Equal(a.Gain, b.Gain);
        Assert.Equal(a.LowPassHz, b.LowPassHz);
        Assert.Equal(a.ReverbWet, b.ReverbWet);
        Assert.Equal(a.SpeedOfSoundMps, b.SpeedOfSoundMps);
        Assert.Same(AcousticEnvironment.StationInterior, AcousticEnvironment.ForSpace(AcousticSpace.StationInterior));
    }

    [Fact]
    public void Apply_DirectIsIdentity_AndSilentIsSilence()
    {
        PcmBuffer source = Tone(120f, 0.4f);
        PcmBuffer direct = AcousticEnvironment.Apply(source, AcousticTransmission.Direct);
        Assert.Equal(source.Frames, direct.Frames);
        Assert.Equal(1, direct.Channels);
        for (int i = 0; i < source.Frames; i++)
        {
            Assert.Equal(source.Left[i], direct.Left[i]);
        }

        AcousticTransmission hull = AcousticEnvironment.Vacuum.Resolve(SoundRoute.HullStructural);
        var silent = new AcousticTransmission { Gain = 0f };
        PcmBuffer hulled = AcousticEnvironment.Apply(source, hull);
        Assert.Equal(PcmEncoder.Encode16Le(hulled), PcmEncoder.Encode16Le(AcousticEnvironment.Apply(source, hull)));

        PcmBuffer muted = AcousticEnvironment.Apply(source, silent);
        Assert.Equal(0f, muted.Peak());
        Assert.Equal(source.Frames, muted.Frames);

        AcousticTransmission airInVacuum = AcousticEnvironment.Vacuum.Resolve(SoundRoute.Airborne);
        Assert.Equal(0f, AcousticEnvironment.Apply(source, airInVacuum).Peak());

        Assert.Throws<ArgumentNullException>(() => AcousticEnvironment.Apply(null!, AcousticTransmission.Direct));
    }

    [Fact]
    public void Apply_HullFilter_MufflesHighs_KeepsLowBody_AndStaysBounded()
    {
        AcousticTransmission hull = AcousticEnvironment.Vacuum.Resolve(SoundRoute.HullStructural);
        PcmBuffer low = Tone(120f, 0.3f);
        PcmBuffer high = Tone(5000f, 0.3f);

        PcmBuffer lowHull = AcousticEnvironment.Apply(low, hull);
        PcmBuffer highHull = AcousticEnvironment.Apply(high, hull);

        float lowRatio = lowHull.Rms() / low.Rms();
        float highRatio = highHull.Rms() / high.Rms();
        Assert.True(lowRatio > 0.25f, $"hull killed low body: ratio {lowRatio}");
        Assert.True(highRatio < lowRatio * 0.25f, $"hull should muffle highs: low {lowRatio}, high {highRatio}");
        Assert.True(highRatio < 0.15f, $"HF through hull too bright: {highRatio}");
        Assert.True(lowHull.Peak() <= low.Peak() * 1.2f);
        Assert.True(lowHull.DcOffset() < 0.01f);
        Assert.True(highHull.Peak() <= high.Peak() * 1.2f);
    }

    [Fact]
    public void Apply_UnderwaterAndStationReverb_BehaveAsExpected()
    {
        AcousticTransmission direct = AcousticTransmission.Direct;
        AcousticTransmission underwater = AcousticEnvironment.Underwater.Resolve(SoundRoute.Airborne);
        PcmBuffer rich = MixTone(800f, 5000f, 0.25f);
        PcmBuffer dry = AcousticEnvironment.Apply(rich, direct);
        PcmBuffer wet = AcousticEnvironment.Apply(rich, underwater);

        float ratio = wet.Rms() / dry.Rms();
        Assert.InRange(ratio, 0.25f, 1.4f);
        // Под водой ВЧ приглушаются сильнее НЧ.
        float hfDry = DifferenceRms(dry.Left);
        float hfWet = DifferenceRms(wet.Left);
        Assert.True(hfWet < hfDry * 0.6f, $"underwater HF not damped: {hfWet} vs {hfDry}");

        // Реверб станции даёт хвост после короткого импульса.
        var impulse = new float[Fs / 10];
        impulse[0] = 0.5f;
        var click = new PcmBuffer(Fs, 1, impulse);
        AcousticTransmission stationAir = AcousticEnvironment.StationInterior.Resolve(SoundRoute.Airborne);
        PcmBuffer reverberated = AcousticEnvironment.Apply(click, stationAir);
        double head = 0.0;
        double tail = 0.0;
        int half = impulse.Length / 2;
        for (int i = 0; i < half; i++)
        {
            head += reverberated.Left[i] * reverberated.Left[i];
        }

        for (int i = half; i < reverberated.Frames; i++)
        {
            tail += reverberated.Left[i] * reverberated.Left[i];
        }

        Assert.True(head > 0.01);
        Assert.True(tail > 1e-6, $"reverb tail missing: {tail}");
        Assert.True(tail < head, $"reverb should decay: head={head}, tail={tail}");
        for (int i = 0; i < reverberated.Frames; i++)
        {
            Assert.True(float.IsFinite(reverberated.Left[i]));
        }
    }

    [Fact]
    public void Apply_HandlesStereoEdgesAndNonFiniteSamples()
    {
        var stereo = new PcmBuffer(Fs, 2, new float[300], new float[300]);
        for (int i = 0; i < 300; i++)
        {
            stereo.Left[i] = i == 0 ? float.NaN : 0.3f * MathF.Sin(i * 0.08f);
            stereo.Right[i] = i == 0 ? float.PositiveInfinity : 0.3f * MathF.Sin((i * 0.08f) + 0.4f);
        }

        AcousticTransmission stationHull = AcousticEnvironment.StationInterior.Resolve(SoundRoute.HullStructural);
        PcmBuffer result = AcousticEnvironment.Apply(stereo, stationHull);
        Assert.Equal(2, result.Channels);
        Assert.Equal(300, result.Frames);
        for (int i = 0; i < 300; i++)
        {
            Assert.True(float.IsFinite(result.Left[i]));
            Assert.True(float.IsFinite(result.Right[i]));
            Assert.True(MathF.Abs(result.Left[i]) < 2f);
            Assert.True(MathF.Abs(result.Right[i]) < 2f);
        }

        var empty = PcmBuffer.Silence(Fs, 1, 0);
        PcmBuffer emptyResult = AcousticEnvironment.Apply(empty, AcousticEnvironment.Vacuum.Resolve(SoundRoute.HullStructural));
        Assert.Equal(0, emptyResult.Frames);
        Assert.Equal(1, emptyResult.Channels);

        var extreme = new AcousticTransmission
        {
            Gain = 1f,
            LowPassHz = float.NaN,
            HighPassHz = float.NegativeInfinity,
            ResonanceHz = float.NaN,
            ResonanceDb = float.NaN,
            ReverbWet = float.PositiveInfinity,
            ReverbFeedback = float.NaN,
            ReverbDampingHz = float.NaN,
        };

        PcmBuffer extremeResult = AcousticEnvironment.Apply(Tone(400f, 0.1f), extreme);
        for (int i = 0; i < extremeResult.Frames; i++)
        {
            Assert.True(float.IsFinite(extremeResult.Left[i]));
        }
    }

    private static PcmBuffer Tone(float hz, float seconds)
    {
        int frames = (int)MathF.Round(Fs * seconds);
        var data = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            data[i] = 0.5f * MathF.Sin(2f * MathF.PI * hz * i / Fs);
        }

        return new PcmBuffer(Fs, 1, data);
    }

    private static PcmBuffer MixTone(float lowHz, float highHz, float amp)
    {
        int frames = (int)MathF.Round(Fs * 0.25f);
        var data = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Fs;
            data[i] = amp * MathF.Sin(2f * MathF.PI * lowHz * t) + (amp * MathF.Sin(2f * MathF.PI * highHz * t));
        }

        return new PcmBuffer(Fs, 1, data);
    }

    private static float DifferenceRms(float[] channel)
    {
        double sum = 0.0;
        for (int i = 1; i < channel.Length; i++)
        {
            double d = channel[i] - channel[i - 1];
            sum += d * d;
        }

        return (float)Math.Sqrt(sum / Math.Max(1, channel.Length - 1));
    }
}
