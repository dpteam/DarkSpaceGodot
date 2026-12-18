using System;
using System.Collections.Generic;
using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты звуковых профилей: каталог и параметры, переключение (без секретного в цикле),
/// секретный код, буквенный TTS-профиль вместо тонов, сохранение/миграция в <c>settings.json</c>
/// и детерминизм синтеза без внешних ассетов.
/// </summary>
public sealed class SoundProfileTests
{
    private static readonly SoundProfile Classic = SoundProfileCatalog.Get(SoundProfileId.Classic);
    private static readonly SoundProfile Retro = SoundProfileCatalog.Get(SoundProfileId.Retro);
    private static readonly SoundProfile EightBit = SoundProfileCatalog.Get(SoundProfileId.EightBit);
    private static readonly SoundProfile Quiet = SoundProfileCatalog.Get(SoundProfileId.Quiet);
    private static readonly SoundProfile Secret = SoundProfileCatalog.Get(SoundProfileId.SecretTts);

    [Fact]
    public void Catalog_HasExpectedProfiles_WithUniqueKeysAndSingleSecret()
    {
        IReadOnlyList<SoundProfile> all = SoundProfileCatalog.All;
        Assert.Equal(5, all.Count);
        Assert.Equal(Enum.GetValues<SoundProfileId>().Length, all.Count);

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int secrets = 0;
        for (int i = 0; i < all.Count; i++)
        {
            SoundProfile profile = all[i];
            Assert.Equal((SoundProfileId)i, profile.Id);
            Assert.Same(profile, SoundProfileCatalog.Get(profile.Id));
            Assert.True(keys.Add(profile.Key), $"дубликат ключа: {profile.Key}");
            Assert.True(titles.Add(profile.Title), $"дубликат названия: {profile.Title}");
            Assert.False(string.IsNullOrWhiteSpace(profile.Hint));
            if (profile.Secret)
            {
                secrets++;
                Assert.True(profile.LetterVoice, "секретный профиль должен озвучивать буквы");
            }
            else
            {
                Assert.False(profile.LetterVoice);
            }
        }

        Assert.Equal(1, secrets);
        Assert.Equal(SoundProfileCatalog.DefaultKey, SoundProfileCatalog.Default.Key);
        Assert.Equal(SoundProfileCatalog.SecretKey, SoundProfileCatalog.Secret.Key);
        Assert.True(SoundProfileCatalog.Secret.Secret);
        Assert.Equal(SoundProfileId.Classic, SoundProfileCatalog.Default.Id);
        Assert.Equal(SoundProfileId.SecretTts, SoundProfileCatalog.Secret.Id);
    }

    [Fact]
    public void Selectable_SkipsSecret_AndNextCyclesNonSecretProfiles()
    {
        IReadOnlyList<SoundProfile> selectable = SoundProfileCatalog.Selectable;
        Assert.Equal(4, selectable.Count);
        Assert.DoesNotContain(selectable, p => p.Secret);

        Assert.Equal(SoundProfileId.Retro, SoundProfileCatalog.Next(SoundProfileId.Classic));
        Assert.Equal(SoundProfileId.EightBit, SoundProfileCatalog.Next(SoundProfileId.Retro));
        Assert.Equal(SoundProfileId.Quiet, SoundProfileCatalog.Next(SoundProfileId.EightBit));
        Assert.Equal(SoundProfileId.Classic, SoundProfileCatalog.Next(SoundProfileId.Quiet));

        // Секретный профиль всегда выходит на «Классику», а не зацикливается внутри себя.
        Assert.Equal(SoundProfileId.Classic, SoundProfileCatalog.Next(SoundProfileId.SecretTts));
        Assert.Equal(SoundProfileId.Classic, SoundProfileCatalog.Next((SoundProfileId)99));
        Assert.Equal(SoundProfileId.Classic, SoundProfileCatalog.Get((SoundProfileId)99).Id);
    }

    [Theory]
    [InlineData(null, SoundProfileId.Classic)]
    [InlineData("", SoundProfileId.Classic)]
    [InlineData("  ", SoundProfileId.Classic)]
    [InlineData("classic", SoundProfileId.Classic)]
    [InlineData("CLASSIC", SoundProfileId.Classic)]
    [InlineData("retro", SoundProfileId.Retro)]
    [InlineData("8bit", SoundProfileId.EightBit)]
    [InlineData("8-BIT", SoundProfileId.EightBit)]
    [InlineData("eightBit", SoundProfileId.EightBit)]
    [InlineData("quiet", SoundProfileId.Quiet)]
    [InlineData("night", SoundProfileId.Quiet)]
    [InlineData("secretTts", SoundProfileId.SecretTts)]
    [InlineData("SECRET-TTS", SoundProfileId.SecretTts)]
    [InlineData("tts", SoundProfileId.SecretTts)]
    [InlineData("nonsense", SoundProfileId.Classic)]
    public void FromKey_IsTolerantAndFallsBackToClassic(string? key, SoundProfileId expected)
    {
        Assert.Equal(expected, SoundProfileCatalog.FromKey(key).Id);
        Assert.Equal(expected, SoundProfileCatalog.ParseId(key));
    }

    [Fact]
    public void CanonicalKeys_RoundTripCaseInsensitively()
    {
        foreach (SoundProfile profile in SoundProfileCatalog.All)
        {
            string canonical = SoundProfileCatalog.Canonicalize(profile.Key);
            Assert.Equal(profile.Key, canonical);
            Assert.Equal(canonical, canonical.Trim());
            Assert.Equal(profile.Id, SoundProfileCatalog.ParseId(canonical));
            Assert.Equal(profile.Id, SoundProfileCatalog.ParseId(canonical.ToUpperInvariant()));
            Assert.Equal(profile.Secret, SoundProfileCatalog.IsSecretKey(canonical));
        }

        // Ключи обычных профилей — нижний регистр; секретный читаемый camelCase.
        foreach (SoundProfile profile in SoundProfileCatalog.Selectable)
        {
            Assert.Equal(profile.Key, profile.Key.ToLowerInvariant());
        }

        Assert.Equal("8bit", SoundProfileCatalog.Canonicalize("8-BIT"));
        Assert.Equal("quiet", SoundProfileCatalog.Canonicalize("  Night "));
        Assert.Equal(SoundProfileCatalog.SecretKey, SoundProfileCatalog.Canonicalize("tts"));
    }

    [Fact]
    public void ProfileParameters_AreInSafeRange()
    {
        foreach (SoundProfile profile in SoundProfileCatalog.All)
        {
            Assert.True(float.IsFinite(profile.PitchRatio));
            Assert.InRange(profile.PitchRatio, SoundProfileShaper.MinPitchRatio, SoundProfileShaper.MaxPitchRatio);
            Assert.True(float.IsFinite(profile.LowPassHz));
            Assert.InRange(profile.LowPassHz, 0f, UiSynth.SampleRate * 0.45f - 1f);
            Assert.True(float.IsFinite(profile.HighPassHz));
            Assert.InRange(profile.HighPassHz, 0f, 2000f);
            if (profile.LowPassHz > 0f && profile.HighPassHz > 0f)
            {
                Assert.True(profile.HighPassHz < profile.LowPassHz, $"{profile.Key}: ФВЧ выше ФНЧ");
            }

            Assert.True(float.IsFinite(profile.Drive));
            Assert.InRange(profile.Drive, 1f, 4f);
            Assert.InRange(profile.BitDepth, 4, 16);
            Assert.InRange(profile.BitHold, 1, 8);
            Assert.True(float.IsFinite(profile.GainDb));
            Assert.InRange(profile.GainDb, -24f, 0f);
        }

        Assert.True(Classic.IsIdentity, "классика не должна менять PCM");
        Assert.False(Retro.IsIdentity);
        Assert.False(EightBit.IsIdentity);
        Assert.False(Quiet.IsIdentity);
        Assert.False(Secret.IsIdentity);
        Assert.True(Quiet.GainDb < Classic.GainDb);
    }

    [Fact]
    public void Settings_RoundTrip_KeepsProfileAndCloneIsIndependent()
    {
        var settings = new GameSettings { SoundProfile = SoundProfileCatalog.SecretKey };
        string json = settings.ToJson();
        Assert.Contains("\"soundProfile\": \"secretTts\"", json);

        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
        Assert.Equal(SoundProfileCatalog.SecretKey, parsed.SoundProfile);
        Assert.Equal(SoundProfileId.SecretTts, SoundProfileCatalog.ParseId(parsed.SoundProfile));

        GameSettings clone = settings.Clone();
        Assert.Equal(SoundProfileCatalog.SecretKey, clone.SoundProfile);
        clone.SoundProfile = SoundProfileCatalog.Get(SoundProfileId.Retro).Key;
        Assert.Equal(SoundProfileCatalog.SecretKey, settings.SoundProfile);

        // Секретный профиль выключается обычным значением и так же сохраняется.
        var off = new GameSettings { SoundProfile = SoundProfileCatalog.Get(SoundProfileId.Classic).Key };
        Assert.True(GameSettings.TryFromJson(off.ToJson(), out GameSettings offParsed));
        Assert.Equal(SoundProfileCatalog.DefaultKey, offParsed.SoundProfile);
    }

    [Fact]
    public void Settings_LegacyJsonWithoutProfile_DefaultsToClassic()
    {
        const string legacy = "{\"masterVolume\": 0.5, \"muted\": true}";
        Assert.True(GameSettings.TryFromJson(legacy, out GameSettings parsed));
        Assert.Equal(SoundProfileCatalog.DefaultKey, parsed.SoundProfile);
        Assert.Equal(SoundProfileId.Classic, SoundProfileCatalog.ParseId(parsed.SoundProfile));
    }

    [Theory]
    [InlineData("{\"soundProfile\": \"nonsense\"}")]
    [InlineData("{\"soundProfile\": 42}")]
    [InlineData("{\"soundProfile\": null}")]
    [InlineData("{\"soundProfile\": \"  \"}")]
    public void Settings_UnknownProfile_MigratesToClassic(string json)
    {
        // Строка/число/пустое значение в поле профиля не должны ломать загрузку настроек.
        GameSettings.TryFromJson(json, out GameSettings parsed);
        Assert.Equal(SoundProfileCatalog.DefaultKey, parsed.SoundProfile);
    }

    [Fact]
    public void Settings_Normalize_CanonicalizesProfileKey()
    {
        var settings = new GameSettings { SoundProfile = " 8-BIT " };
        settings.Normalize();
        Assert.Equal(SoundProfileCatalog.Get(SoundProfileId.EightBit).Key, settings.SoundProfile);

        settings.SoundProfile = string.Empty;
        settings.Normalize();
        Assert.Equal(SoundProfileCatalog.DefaultKey, settings.SoundProfile);
    }

    [Fact]
    public void SecretCode_MatchesCyrillicAndLatinSpelling()
    {
        var cyrillic = new SoundProfileSecretCode();
        bool matched = false;
        foreach (char c in SoundProfileSecretCode.CyrillicCode)
        {
            matched = cyrillic.Feed(c);
        }

        Assert.True(matched);
        Assert.Equal(0, cyrillic.Length);

        var latin = new SoundProfileSecretCode();
        matched = false;
        foreach (char c in SoundProfileSecretCode.LatinCode.ToUpperInvariant())
        {
            matched = latin.Feed(c);
        }

        Assert.True(matched);
        Assert.Equal(0, latin.Length);
    }

    [Fact]
    public void SecretCode_MistypeAndNonLettersResetSequence()
    {
        var code = new SoundProfileSecretCode();
        Assert.False(code.Feed('а'));
        Assert.False(code.Feed('з'));
        Assert.False(code.Feed('б'));
        Assert.False(code.Feed('у'));
        Assert.False(code.Feed('к'));
        Assert.False(code.Feed('я')); // опечатка — код не сработал
        Assert.False(code.Feed(' ')); // пробел сбрасывает набор
        Assert.Equal(0, code.Length);

        bool matched = false;
        foreach (char c in SoundProfileSecretCode.CyrillicCode)
        {
            matched = code.Feed(c);
        }

        Assert.True(matched);

        Assert.Equal('\0', SoundProfileSecretCode.Normalize('5'));
        Assert.Equal('а', SoundProfileSecretCode.Normalize('A'));
        Assert.Equal('з', SoundProfileSecretCode.Normalize('z'));
        code.Reset();
        Assert.Equal(0, code.Length);
    }

    [Fact]
    public void SecretProfile_SynthesizesLettersInsteadOfTones()
    {
        string letters = SoundProfileSynth.LetterPhonemesFor(UiCue.Click);
        Assert.False(string.IsNullOrWhiteSpace(letters));
        Assert.Contains("k", letters, StringComparison.Ordinal);
        Assert.Contains("ə", letters, StringComparison.Ordinal);
        Assert.NotEqual(letters, SoundProfileSynth.LetterPhonemesFor(UiCue.Hover), StringComparer.Ordinal);

        PcmBuffer tones = SoundProfileSynth.RenderUi(Classic, UiCue.Click);
        PcmBuffer spoken = SoundProfileSynth.RenderUi(Secret, UiCue.Click);

        Assert.Equal(UiSynth.SampleRate, spoken.SampleRate);
        Assert.Equal(1, spoken.Channels);
        Assert.True(spoken.Rms() > 1e-4f, "буквенный звук не должен быть тишиной");

        // Буквы — короткая «речь»: заметно длиннее 60 мс клика и не совпадает с тоном побайтно.
        Assert.True(spoken.Frames > tones.Frames * 2, $"буквы слишком короткие: {spoken.Frames} кадров");
        Assert.NotEqual(PcmEncoder.Encode16Le(tones), PcmEncoder.Encode16Le(spoken));
        Assert.True(spoken.Peak() <= 1f);
        Assert.All(spoken.Left, sample => Assert.True(float.IsFinite(sample)));
    }

    [Fact]
    public void LetterSpelling_CoversEveryLatinLetter_AndRespectsLimit()
    {
        for (char letter = 'a'; letter <= 'z'; letter++)
        {
            string phonemes = SoundLetterVoice.SpellPhonemes(letter.ToString(), 1);
            Assert.False(string.IsNullOrWhiteSpace(phonemes), $"нет слога для «{letter}»");
            Assert.DoesNotContain("g", phonemes, StringComparison.Ordinal); // код «ɡ», а не латинская g
        }

        string limited = SoundLetterVoice.SpellPhonemes("DockingComplete", 2);
        Assert.DoesNotContain("_c", limited, StringComparison.Ordinal);
        Assert.Equal(string.Empty, SoundLetterVoice.SpellPhonemes("", 3));
        Assert.Equal(string.Empty, SoundLetterVoice.SpellPhonemes("123-_", 3));
        Assert.True(SoundLetterVoice.IsVowel('A'));
        Assert.False(SoundLetterVoice.IsVowel('k'));
    }

    [Fact]
    public void LetterVoice_IsDeterministicAndDiffersPerCue()
    {
        ulong seed = AudioSeeds.Ui("letters_test", 0);
        Assert.Equal(
            PcmEncoder.Encode16Le(SoundLetterVoice.Speak("Click", seed, 2)),
            PcmEncoder.Encode16Le(SoundLetterVoice.Speak("Click", seed, 2)));

        Assert.NotEqual(
            PcmEncoder.Encode16Le(SoundLetterVoice.Speak("Click", seed, 2)),
            PcmEncoder.Encode16Le(SoundLetterVoice.Speak("Hover", seed, 1)));

        for (int variant = 0; variant < UiSynth.TypeVariantCount; variant++)
        {
            PcmBuffer buffer = SoundProfileSynth.RenderUi(Secret, UiCue.Type, variant);
            Assert.True(buffer.Rms() > 1e-4f);
        }
    }

    [Fact]
    public void TonalProfiles_ChangeTimbreButKeepSignalHealthy()
    {
        PcmBuffer classic = SoundProfileSynth.RenderUi(Classic, UiCue.Confirm);
        PcmBuffer retro = SoundProfileSynth.RenderUi(Retro, UiCue.Confirm);
        PcmBuffer eightBit = SoundProfileSynth.RenderUi(EightBit, UiCue.Confirm);
        PcmBuffer quiet = SoundProfileSynth.RenderUi(Quiet, UiCue.Confirm);

        Assert.Equal(PcmEncoder.Encode16Le(AudioBank.RenderUi(UiCue.Confirm)), PcmEncoder.Encode16Le(classic));
        Assert.NotEqual(PcmEncoder.Encode16Le(classic), PcmEncoder.Encode16Le(retro));
        Assert.NotEqual(PcmEncoder.Encode16Le(classic), PcmEncoder.Encode16Le(eightBit));

        Assert.True(quiet.Peak() < classic.Peak(), "«Тихий» должен быть тише классики");
        Assert.True(quiet.Rms() > 1e-4f, "«Тихий» не должен замолкать полностью");
        Assert.True(retro.Peak() > 0f);
        Assert.True(eightBit.Peak() > 0f);

        foreach (PcmBuffer buffer in new[] { retro, eightBit, quiet })
        {
            Assert.Equal(UiSynth.SampleRate, buffer.SampleRate);
            Assert.True(buffer.Peak() <= 1f, "профиль не должен клипповать");
            Assert.All(buffer.Left, sample => Assert.True(float.IsFinite(sample)));
        }
    }

    [Fact]
    public void Shaper_DoesNotMutateSource_AndIdentityReturnsSameInstance()
    {
        PcmBuffer source = AudioBank.RenderUi(UiCue.Error);
        float[] before = (float[])source.Left.Clone();

        PcmBuffer shaped = SoundProfileShaper.Apply(source, EightBit);
        Assert.NotSame(source, shaped);
        Assert.Equal(before, source.Left);
        Assert.NotEqual(before, shaped.Left);

        Assert.Same(source, SoundProfileShaper.Apply(source, Classic));
    }

    [Fact]
    public void Resample_ChangesLengthDeterministically()
    {
        PcmBuffer source = AudioBank.RenderUi(UiCue.DockingComplete);
        PcmBuffer faster = SoundProfileShaper.Resample(source, 2f);
        PcmBuffer slower = SoundProfileShaper.Resample(source, 0.5f);
        Assert.Equal(Math.Max(1, (int)MathF.Round(source.Frames / 2f)), faster.Frames);
        Assert.Equal(Math.Max(1, (int)MathF.Round(source.Frames / 0.5f)), slower.Frames);
        Assert.Equal(faster.Frames, SoundProfileShaper.Resample(source, 2f).Frames);
        Assert.Equal(PcmEncoder.Encode16Le(faster), PcmEncoder.Encode16Le(SoundProfileShaper.Resample(source, 2f)));
        Assert.Same(source, SoundProfileShaper.Resample(source, 1f));
    }

    [Fact]
    public void EveryShortCueStaysHealthyUnderEveryProfile()
    {
        foreach (SoundProfile profile in SoundProfileCatalog.All)
        {
            foreach (UiCue cue in Enum.GetValues<UiCue>())
            {
                PcmBuffer buffer = SoundProfileSynth.RenderUi(profile, cue);
                Assert.Equal(UiSynth.SampleRate, buffer.SampleRate);
                Assert.True(buffer.Frames > 200, $"{profile.Key}/{cue}: слишком короткий буфер");
                Assert.True(buffer.Rms() > 1e-5f, $"{profile.Key}/{cue}: тишина");
                Assert.True(buffer.Peak() <= 1f, $"{profile.Key}/{cue}: клиппинг");
                Assert.All(buffer.Left, sample => Assert.True(float.IsFinite(sample), $"{profile.Key}/{cue}: NaN"));
            }
        }
    }

    [Fact]
    public void VoiceHubAndSfx_UseProfileAndStayDeterministic()
    {
        foreach (SoundProfile profile in SoundProfileCatalog.All)
        {
            PcmBuffer human = SoundProfileSynth.RenderVoiceBlip(profile, VoiceBlipKind.Human);
            PcmBuffer step = SoundProfileSynth.RenderHub(profile, HubCue.StepTile, 1);
            PcmBuffer plasma = SoundProfileSynth.RenderSpaceEvent(profile, SfxCue.PlasmaCrackle, 2);

            Assert.True(human.Rms() > 1e-5f, $"{profile.Key}: голосовой блип пуст");
            Assert.True(step.Rms() > 1e-5f, $"{profile.Key}: шаг пуст");
            Assert.True(plasma.Rms() > 1e-5f, $"{profile.Key}: событие пусто");
            Assert.Equal(
                PcmEncoder.Encode16Le(step),
                PcmEncoder.Encode16Le(SoundProfileSynth.RenderHub(profile, HubCue.StepTile, 1)));
        }

        Assert.NotEqual(
            PcmEncoder.Encode16Le(SoundProfileSynth.RenderVoiceBlip(Classic, VoiceBlipKind.Human)),
            PcmEncoder.Encode16Le(SoundProfileSynth.RenderVoiceBlip(Secret, VoiceBlipKind.Human)));
    }
}