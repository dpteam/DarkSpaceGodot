using DarkSpace.Core.Audio;
using DarkSpace.Core.Interaction;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты голоса/тона: нормализация, слух, вакуум/шлем/радио, HRTF, реакции.</summary>
public sealed class NpcInteractionVoiceTests
{
    private static NpcHearingContext Hearing(
        double distance = 2.0,
        double occlusion = 0.0,
        int walls = 0,
        bool vacuum = false,
        bool radio = false,
        bool speakerHelmet = false,
        bool listenerHelmet = false,
        double ambient = 0.0,
        int comprehension = 1000,
        double listener = 1.0)
        => new()
        {
            DistanceMeters = distance,
            Occlusion01 = occlusion,
            Walls = walls,
            IsVacuum = vacuum,
            Radio = radio,
            SpeakerHelmet = speakerHelmet,
            ListenerHelmet = listenerHelmet,
            AmbientNoise01 = ambient,
            LanguageComprehensionPermille = comprehension,
            ListenerHearing01 = listener,
            HrtfEnabled = true,
            AzimuthRad = 0f,
            ElevationRad = 0f,
        };

    [Fact]
    public void VoiceTone_NormalizesAndDetectsStyle()
    {
        var tone = new VoiceTone(2.0, -3.0, 9.0, VoiceStyle.Calm);
        Assert.Equal(1.0, tone.Volume01);
        Assert.Equal(-1.0, tone.Pitch);
        Assert.Equal(2.0, tone.Tempo);
        Assert.True(VoiceTone.Shout.IsShout);
        Assert.True(VoiceTone.Whisper.IsWhisper);
        Assert.True(new VoiceTone(0.95).IsShout);
        Assert.True(new VoiceTone(0.1).IsWhisper);
    }

    [Fact]
    public void Hearing_CalmNearbyIsAudible()
    {
        NpcHearingResult result = NpcHearingModel.Evaluate(VoiceTone.Calm, Hearing(distance: 1.0));
        Assert.True(result.Audible);
        Assert.True(result.Clarity01 > 0.2);
        Assert.Equal(SoundRoute.Airborne, result.Route);
        Assert.Equal(1.0, result.OcclusionGain01);
    }

    [Fact]
    public void Hearing_WhisperFailsFarButShoutCarries()
    {
        NpcHearingResult whisper = NpcHearingModel.Evaluate(VoiceTone.Whisper, Hearing(distance: 20.0));
        NpcHearingResult shout = NpcHearingModel.Evaluate(VoiceTone.Shout, Hearing(distance: 30.0));
        Assert.False(whisper.Audible);
        Assert.True(shout.Audible);
        Assert.True(shout.Clarity01 > whisper.Clarity01);
    }

    [Fact]
    public void Hearing_OcclusionAndWallsReduceClarity()
    {
        NpcHearingResult clear = NpcHearingModel.Evaluate(VoiceTone.Calm, Hearing(distance: 5.0));
        NpcHearingResult occluded = NpcHearingModel.Evaluate(
            VoiceTone.Calm,
            Hearing(distance: 5.0, occlusion: 0.8, walls: 2));
        Assert.True(occluded.Clarity01 < clear.Clarity01);
        Assert.True(occluded.OcclusionGain01 < clear.OcclusionGain01);
    }

    [Fact]
    public void Hearing_VacuumNeedsRadioOrHull()
    {
        NpcHearingResult silent = NpcHearingModel.Evaluate(VoiceTone.Calm, Hearing(vacuum: true));
        NpcHearingResult radio = NpcHearingModel.Evaluate(
            VoiceTone.Calm,
            Hearing(vacuum: true, radio: true));
        NpcHearingResult helmet = NpcHearingModel.Evaluate(
            VoiceTone.Calm,
            Hearing(vacuum: true, speakerHelmet: true));
        Assert.False(silent.Audible);
        Assert.True(radio.Audible);
        Assert.Equal(SoundRoute.Radio, radio.Route);
        Assert.True(helmet.Audible);
        Assert.Equal(SoundRoute.HullStructural, helmet.Route);
    }

    [Fact]
    public void Hearing_HrtfAndHelmetModifiersApply()
    {
        NpcHearingResult hrtf = NpcHearingModel.Evaluate(VoiceTone.Calm, Hearing(distance: 20.0));
        NpcHearingResult open = NpcHearingModel.Evaluate(VoiceTone.Calm, Hearing(distance: 2.0));
        NpcHearingResult helmet = NpcHearingModel.Evaluate(
            VoiceTone.Calm,
            Hearing(distance: 2.0, speakerHelmet: true, listenerHelmet: true));
        Assert.True(hrtf.HrtfDistanceGain01 < 1.0);
        Assert.True(hrtf.AirCutoffHz > 0.0);
        Assert.True(helmet.Clarity01 < open.Clarity01);
    }

    [Fact]
    public void Voice_ShoutAlertsAndCallsGuards()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile(aggression: 40);
        NpcHearingResult hearing = NpcHearingModel.Evaluate(VoiceTone.Shout, Hearing(distance: 2.0));
        NpcVoiceReactionResult result = NpcVoiceReaction.Evaluate(
            profile,
            VoiceTone.Shout,
            hearing,
            NpcInteractionTestKit.Context(witnesses: 3));
        Assert.True(result.Heard);
        Assert.True(result.AlertDelta > 0);
        Assert.True(result.GuardsCalled);
        Assert.NotNull(result.Chat);
        Assert.True(result.Chat!.Effect.WantedDelta > 0);
    }

    [Fact]
    public void Voice_WhisperGivesStealth()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcHearingResult hearing = NpcHearingModel.Evaluate(VoiceTone.Whisper, Hearing(distance: 1.0));
        NpcVoiceReactionResult result = NpcVoiceReaction.Evaluate(
            profile,
            VoiceTone.Whisper,
            hearing,
            NpcInteractionTestKit.Context());
        Assert.True(result.Heard);
        Assert.True(result.StealthPermille > 0);
        Assert.True(result.AlertDelta < 0);
    }

    [Fact]
    public void Voice_CalmLaughAndGrowlDiffer()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcHearingResult hearing = NpcHearingModel.Evaluate(VoiceTone.Calm, Hearing(distance: 2.0));
        NpcVoiceReactionResult calm = NpcVoiceReaction.Evaluate(
            profile,
            VoiceTone.Calm,
            hearing,
            NpcInteractionTestKit.Context());
        NpcVoiceReactionResult laugh = NpcVoiceReaction.Evaluate(
            profile,
            VoiceTone.Laugh,
            hearing,
            NpcInteractionTestKit.Context());
        NpcVoiceReactionResult growl = NpcVoiceReaction.Evaluate(
            profile,
            VoiceTone.Growl,
            hearing,
            NpcInteractionTestKit.Context());
        Assert.True(calm.TrustDelta > 0);
        Assert.True(laugh.TrustDelta > 0);
        Assert.True(growl.FearDelta > 0);
        Assert.True(growl.AlertDelta > 0);
    }

    [Fact]
    public void Voice_NotHeardReturnsNoChat()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcHearingResult hearing = NpcHearingModel.Evaluate(VoiceTone.Whisper, Hearing(distance: 50.0));
        NpcVoiceReactionResult result = NpcVoiceReaction.Evaluate(
            profile,
            VoiceTone.Whisper,
            hearing,
            NpcInteractionTestKit.Context());
        Assert.False(result.Heard);
        Assert.Null(result.Chat);
        Assert.Contains("не расслышал", result.Summary);
    }

    [Fact]
    public void Voice_IsDeterministic()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile(humor: 70);
        NpcHearingResult hearing = NpcHearingModel.Evaluate(VoiceTone.Laugh, Hearing(distance: 2.0));
        NpcVoiceReactionResult first = NpcVoiceReaction.Evaluate(
            profile,
            VoiceTone.Laugh,
            hearing,
            NpcInteractionTestKit.Context(second: 42));
        NpcVoiceReactionResult second = NpcVoiceReaction.Evaluate(
            profile,
            VoiceTone.Laugh,
            hearing,
            NpcInteractionTestKit.Context(second: 42));
        Assert.Equal(first.DecisionHash, second.DecisionHash);
        Assert.Equal(first.Chat!.DecisionHash, second.Chat!.DecisionHash);
        Assert.Equal(first.Summary, second.Summary);
    }
}