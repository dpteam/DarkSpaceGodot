using System;
using System.Collections.Generic;
using DarkSpace.Core.MarkovReasoning;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты модели слышимости: дистанция, вакуум, стены, шлем, толпа и HRTF-параметры.</summary>
public sealed class MarkovProximityAudioTests
{
    private static ProximityVoiceSource Source(
        ulong id,
        float x = 0f,
        float z = 3f,
        SpeechVolume volume = SpeechVolume.Normal,
        int importance = 500,
        bool radio = false,
        int understanding = 1000)
        => new()
        {
            SpeakerId = id,
            Position = new AudioPoint(x, 0.0, z),
            Volume = volume,
            Importance = importance,
            Radio = radio,
            LanguageUnderstanding = understanding,
        };

    [Fact]
    public void Clarity_ResolvesByAudibilityAndFilter()
    {
        Assert.Equal(AudioClarity.Silent, ProximityAudioModel.ResolveClarity(0, 16000f));
        Assert.Equal(AudioClarity.Unintelligible, ProximityAudioModel.ResolveClarity(200, 16000f));
        Assert.Equal(AudioClarity.Muffled, ProximityAudioModel.ResolveClarity(400, 16000f));
        Assert.Equal(AudioClarity.Dull, ProximityAudioModel.ResolveClarity(600, 16000f));
        Assert.Equal(AudioClarity.Clear, ProximityAudioModel.ResolveClarity(900, 16000f));
        Assert.Equal(AudioClarity.Muffled, ProximityAudioModel.ResolveClarity(900, 1000f));
        Assert.Equal(AudioClarity.Silent, ProximityAudioModel.ResolveClarity(900, 100f));
    }

    [Fact]
    public void DistanceAndVolume_ChangeGainAndAudibility()
    {
        var context = new ProximityAudioContext { AmbientNoiseDb = 20, MaxVoices = 4 };
        ProximityVoiceResult near = ProximityAudioModel.EvaluateVoice(Source(1UL, z: 2f), context);
        ProximityVoiceResult far = ProximityAudioModel.EvaluateVoice(Source(2UL, z: 10f), context);
        ProximityVoiceResult shout = ProximityAudioModel.EvaluateVoice(
            Source(3UL, z: 10f, volume: SpeechVolume.Shout),
            context);
        ProximityVoiceResult whisper = ProximityAudioModel.EvaluateVoice(
            Source(4UL, z: 10f, volume: SpeechVolume.Whisper),
            context);
        Assert.True(near.Gain > far.Gain);
        Assert.True(near.AudibilityPermille > far.AudibilityPermille);
        Assert.True(shout.Gain > far.Gain);
        Assert.True(whisper.Gain < far.Gain);
        Assert.True(shout.AudibilityPermille > whisper.AudibilityPermille);
    }

    [Fact]
    public void Vacuum_SuppressesAirborneButNotRadio()
    {
        var context = new ProximityAudioContext { InVacuum = true, AmbientNoiseDb = 30 };
        ProximityVoiceResult airborne = ProximityAudioModel.EvaluateVoice(Source(1UL), context);
        ProximityVoiceResult radio = ProximityAudioModel.EvaluateVoice(Source(2UL, radio: true), context);
        Assert.False(airborne.Audible);
        Assert.Equal(AudioClarity.Silent, airborne.Clarity);
        Assert.True(airborne.LowPassHz <= 300f);
        Assert.True(radio.Audible);
        Assert.True(radio.ViaRadio);
        Assert.True(radio.Gain > airborne.Gain);
        Assert.True(radio.LowPassHz > airborne.LowPassHz);
    }

    [Fact]
    public void WallsAndHelmet_ReduceGainAndCutoff()
    {
        ProximityVoiceSource source = Source(1UL, z: 6f);
        ProximityVoiceResult open = ProximityAudioModel.EvaluateVoice(source, new ProximityAudioContext());
        ProximityVoiceResult walls = ProximityAudioModel.EvaluateVoice(
            source,
            new ProximityAudioContext { WallCount = 2, Occlusion = 0.5f });
        ProximityVoiceResult helmet = ProximityAudioModel.EvaluateVoice(
            source,
            new ProximityAudioContext { HelmetOn = true });
        Assert.True(walls.Gain < open.Gain);
        Assert.True(walls.LowPassHz < open.LowPassHz);
        Assert.True(helmet.Gain < open.Gain);
        Assert.True(helmet.LowPassHz < open.LowPassHz);
        Assert.True(walls.Occlusion > 0f);
    }

    [Fact]
    public void Crowd_LowersAudibility()
    {
        var quiet = new ProximityAudioContext { AmbientNoiseDb = 20, CrowdCount = 0 };
        var crowded = new ProximityAudioContext { AmbientNoiseDb = 20, CrowdCount = 80 };
        ProximityVoiceSource source = Source(1UL, z: 3f);
        ProximityVoiceResult open = ProximityAudioModel.EvaluateVoice(source, quiet);
        ProximityVoiceResult masked = ProximityAudioModel.EvaluateVoice(source, crowded);
        Assert.True(masked.AudibilityPermille < open.AudibilityPermille);
        Assert.True(masked.Priority <= open.Priority);
    }

    [Fact]
    public void Hrtf_ComputesBearingAndElevation()
    {
        var context = new ProximityAudioContext { ListenerPosition = AudioPoint.Origin, ListenerYawRad = 0f };
        ProximityVoiceResult east = ProximityAudioModel.EvaluateVoice(Source(1UL, x: 10f, z: 0f), context);
        Assert.InRange(east.AzimuthRad, 1.5f, 1.6f);
        Assert.InRange(east.ElevationRad, -0.01f, 0.01f);

        var above = new ProximityVoiceSource
        {
            SpeakerId = 2UL,
            Position = new AudioPoint(0.0, 5.0, 0.0),
            Importance = 500,
        };
        ProximityVoiceResult overhead = ProximityAudioModel.EvaluateVoice(above, context);
        Assert.InRange(overhead.ElevationRad, 1.5f, 1.6f);
    }

    [Fact]
    public void Plan_OrdersByPriorityAndLimitsVoices()
    {
        var context = new ProximityAudioContext { AmbientNoiseDb = 20, MaxVoices = 1 };
        var sources = new List<ProximityVoiceSource>
        {
            Source(1UL, z: 3f, importance: 100),
            Source(2UL, z: 3f, importance: 900),
            Source(3UL, z: 3f, importance: 500),
            Source(4UL, z: 5000f, importance: 500),
        };
        ProximityAudioPlan plan = ProximityAudioModel.Evaluate(sources, context);
        ProximityVoiceResult voice = Assert.Single(plan.Voices);
        Assert.Equal(2UL, voice.SpeakerId);
        Assert.Equal(2, plan.SuppressedCount);
        Assert.DoesNotContain(plan.Voices, result => result.SpeakerId == 4UL);
    }
}