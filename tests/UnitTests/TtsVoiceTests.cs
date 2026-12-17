using System;
using System.Linq;
using DarkSpace.Core.Audio.Tts;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class TtsVoiceTests
{
    [Fact]
    public void NeutralProfile_Defaults()
    {
        VoiceProfile profile = VoiceProfile.CreateNeutral();
        Assert.Equal("neutral", profile.Id);
        Assert.Equal(VoiceProfile.CurrentSchemaVersion, profile.SchemaVersion);
        Assert.Equal(132f, profile.BasePitchHz);
        Assert.Equal(1f, profile.Speed);
        Assert.Equal(0.5f, profile.Mouth);
        Assert.Equal(0.5f, profile.Throat);
        Assert.Equal(0f, profile.GainDb);
    }

    [Fact]
    public void Normalize_ClampsAndRepairsNaN()
    {
        var profile = new VoiceProfile
        {
            Id = "  ",
            Name = "",
            BasePitchHz = float.NaN,
            Speed = 99f,
            Mouth = -5f,
            Throat = float.PositiveInfinity,
            PitchSemitones = -100f,
            GainDb = float.NegativeInfinity,
            VibratoRateHz = 0f,
            PauseScale = 0f,
        };
        profile.Normalize();
        Assert.Equal("neutral", profile.Id);
        Assert.Equal("neutral", profile.Name);
        Assert.Equal(132f, profile.BasePitchHz);
        Assert.Equal(2.5f, profile.Speed);
        Assert.Equal(0f, profile.Mouth);
        Assert.Equal(0.5f, profile.Throat);
        Assert.Equal(-24f, profile.PitchSemitones);
        Assert.Equal(0f, profile.GainDb);
        Assert.Equal(2f, profile.VibratoRateHz);
        Assert.Equal(0.2f, profile.PauseScale);
    }

    [Fact]
    public void Clone_IsIndependent()
    {
        VoiceProfile original = VoicePresetCatalog.Find("ship_ai")!;
        VoiceProfile clone = original.Clone();
        clone.Mouth = 0.1f;
        clone.Name = "copy";
        Assert.NotEqual(original.Mouth, clone.Mouth);
        Assert.NotEqual(original.Name, clone.Name);
        Assert.Equal(original.BasePitchHz, clone.BasePitchHz);

        VoiceProfile fromCatalog = VoicePresetCatalog.All[0];
        fromCatalog.Mouth = 0.01f;
        Assert.NotEqual(fromCatalog.Mouth, VoicePresetCatalog.All[0].Mouth);
    }

    [Fact]
    public void Json_RoundTrip()
    {
        VoiceProfile original = VoicePresetCatalog.Find("alien_deep")!;
        string json = original.ToJson();
        Assert.True(VoiceProfile.TryFromJson(json, out VoiceProfile? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(original.Id, parsed!.Id);
        Assert.Equal(original.Name, parsed.Name);
        Assert.Equal(original.BasePitchHz, parsed.BasePitchHz, 3);
        Assert.Equal(original.Speed, parsed.Speed, 3);
        Assert.Equal(original.Growl, parsed.Growl, 3);
        Assert.Equal(original.GainDb, parsed.GainDb, 3);
        Assert.Equal(VoiceProfile.CurrentSchemaVersion, parsed.SchemaVersion);
    }

    [Fact]
    public void Json_RejectsBadSchema()
    {
        Assert.False(VoiceProfile.TryFromJson("{\"schemaVersion\":2,\"id\":\"x\"}", out VoiceProfile? profile));
        Assert.Null(profile);
        Assert.False(VoiceProfile.TryFromJson("{\"schemaVersion\":0}", out _));
    }

    [Fact]
    public void Json_RejectsMalformedAndEmpty()
    {
        Assert.False(VoiceProfile.TryFromJson(null, out _));
        Assert.False(VoiceProfile.TryFromJson("   ", out _));
        Assert.False(VoiceProfile.TryFromJson("{oops", out _));
        Assert.False(VoiceProfile.TryFromJson("null", out _));
        Assert.False(VoiceProfile.TryFromJson("[1,2,3]", out _));
    }

    [Fact]
    public void Json_NormalizesOutOfRangeValues()
    {
        string json = "{\"schemaVersion\":1,\"id\":\"x\",\"basePitchHz\":900,\"speed\":20,\"mouth\":-2}";
        Assert.True(VoiceProfile.TryFromJson(json, out VoiceProfile? parsed));
        Assert.Equal(500f, parsed!.BasePitchHz);
        Assert.Equal(2.5f, parsed.Speed);
        Assert.Equal(0f, parsed.Mouth);
    }

    [Fact]
    public void Presets_AreValidAndUnique()
    {
        var presets = VoicePresetCatalog.All;
        Assert.True(presets.Count >= 6);
        Assert.Equal(presets.Count, presets.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
        foreach (VoiceProfile profile in presets)
        {
            Assert.False(string.IsNullOrWhiteSpace(profile.Id));
            Assert.InRange(profile.BasePitchHz, 60f, 500f);
            Assert.InRange(profile.Speed, 0.4f, 2.5f);
            Assert.InRange(profile.GainDb, -24f, 6f);
        }
    }

    [Fact]
    public void Presets_FindIsCaseInsensitive()
    {
        VoiceProfile? profile = VoicePresetCatalog.Find("SHIP_AI");
        Assert.NotNull(profile);
        Assert.Equal("ship_ai", profile!.Id);
        Assert.Null(VoicePresetCatalog.Find("nope"));
        Assert.Null(VoicePresetCatalog.Find(null));
    }

    [Fact]
    public void ProceduralVoice_IsDeterministic()
    {
        VoiceProfile a = VoicePresetCatalog.CreateProcedural(0x1234_5678_9ABC_DEF0UL);
        VoiceProfile b = VoicePresetCatalog.CreateProcedural(0x1234_5678_9ABC_DEF0UL);
        Assert.Equal(a.Id, b.Id);
        Assert.Equal(a.ToJson(), b.ToJson());
        Assert.Equal("race_voice", VoicePresetCatalog.CreateProcedural(42UL, "race_voice").Id);
    }

    [Fact]
    public void ProceduralVoice_DifferentSeedsDiffer()
    {
        VoiceProfile a = VoicePresetCatalog.CreateProcedural(1UL);
        VoiceProfile b = VoicePresetCatalog.CreateProcedural(2UL);
        Assert.NotEqual(a.ToJson(), b.ToJson());
        Assert.NotEqual(a.Id, b.Id);
    }

    [Fact]
    public void WhisperPreset_IsBreathy()
    {
        VoiceProfile whisper = VoicePresetCatalog.Find("whisper")!;
        Assert.True(whisper.Breathiness >= 0.75f);
    }

    [Fact]
    public void SpeechRequest_Factories()
    {
        SpeechRequest text = SpeechRequest.FromText("hello", VoicePresetCatalog.Neutral, 7UL);
        Assert.Equal("hello", text.Text);
        Assert.Equal(SpeechLanguage.Auto, text.Language);
        Assert.Equal(7UL, text.Seed);
        Assert.NotNull(text.Profile);

        SpeechRequest phonemes = SpeechRequest.FromPhonemes("h ɛ l oʊ", null, 9UL);
        Assert.Equal(SpeechLanguage.PhonemeCodes, phonemes.Language);
        Assert.Equal("h ɛ l oʊ", phonemes.Phonemes);
        Assert.Null(phonemes.Profile);

        Assert.Equal(string.Empty, SpeechRequest.FromText(null).Text);
        Assert.Equal(string.Empty, SpeechRequest.FromPhonemes(null).Phonemes);
    }
}