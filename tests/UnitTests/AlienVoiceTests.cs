using System;
using System.Collections.Generic;
using DarkSpace.Core.Language;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты голосовых профилей и фонемного контракта для будущего TTS.</summary>
public sealed class AlienVoiceTests
{
    [Fact]
    public void Generate_SameSeed_IsDeterministic()
    {
        AlienVoiceProfile first = AlienVoiceProfile.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienVoiceProfile second = AlienVoiceProfile.Generate(AlienLanguageTestKit.LanguageSeed);
        Assert.Equal(first.Character, second.Character);
        Assert.Equal(first.PitchHz, second.PitchHz);
        Assert.Equal(first.Speed, second.Speed);
        Assert.Equal(first.Mouth, second.Mouth);
        Assert.Equal(first.Throat, second.Throat);
        Assert.Equal(first.VibratoHz, second.VibratoHz);
        Assert.Equal(first.PauseMs, second.PauseMs);
    }

    [Fact]
    public void Generate_DifferentSeeds_Differ()
    {
        AlienVoiceProfile first = AlienVoiceProfile.Generate(1UL);
        AlienVoiceProfile second = AlienVoiceProfile.Generate(2UL);
        Assert.True(
            first.PitchHz != second.PitchHz
            || first.Speed != second.Speed
            || first.Character != second.Character
            || first.Mouth != second.Mouth);
    }

    [Fact]
    public void Generate_ParametersStayInRange()
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            AlienVoiceProfile voice = AlienVoiceProfile.Generate(seed);
            Assert.InRange(voice.PitchHz, AlienVoiceProfile.MinPitchHz, AlienVoiceProfile.MaxPitchHz);
            Assert.InRange(voice.PitchRangeSemitones, 2f, 12f);
            Assert.InRange(voice.Speed, 0.72f, 1.4f);
            Assert.InRange(voice.Mouth, 0f, 1f);
            Assert.InRange(voice.Throat, 0f, 1f);
            Assert.InRange(voice.VibratoHz, 3f, 8.5f);
            Assert.InRange(voice.VibratoDepth, 0f, 1f);
            Assert.InRange(voice.Breath, 0f, 1f);
            Assert.InRange(voice.Noise, 0f, 1f);
            Assert.InRange(voice.Intonation, 0f, 1f);
            Assert.InRange(voice.PauseMs, 90, 320);
            Assert.InRange(voice.ShortPauseMs, 25, 90);
            Assert.True(voice.SampleRate is 22050 or 44100);
            Assert.True(Enum.IsDefined(voice.Articulation));
        }
    }

    [Fact]
    public void Character_SetsExpectedParameters()
    {
        for (ulong seed = 1; seed <= 160; seed++)
        {
            AlienVoiceProfile voice = AlienVoiceProfile.Generate(seed);
            switch (voice.Character)
            {
                case AlienVoiceCharacter.Growl:
                    Assert.True(voice.Growl >= 0.6f);
                    break;
                case AlienVoiceCharacter.Whisper:
                    Assert.True(voice.Whisper >= 0.7f);
                    break;
                case AlienVoiceCharacter.Chant:
                    Assert.True(voice.Singing >= 0.65f);
                    break;
                case AlienVoiceCharacter.Warble:
                    Assert.True(voice.VibratoDepth >= 0.45f);
                    break;
                case AlienVoiceCharacter.Click:
                    Assert.True(voice.Speed >= 1f);
                    break;
                default:
                    break;
            }
        }
    }

    [Fact]
    public void SpeakableText_IsNonEmptyAndDeterministic()
    {
        AlienVoiceProfile voice = AlienVoiceProfile.Generate(AlienLanguageTestKit.LanguageSeed);
        string word = SampleWord(voice.Phonology);
        string first = voice.SpeakableText(word + " " + word);
        string second = voice.SpeakableText(word + " " + word);
        Assert.False(string.IsNullOrWhiteSpace(first));
        Assert.Equal(first, second);
        Assert.Contains("|", first, StringComparison.Ordinal);
    }

    [Fact]
    public void SpeakableText_TokensUseKnownPhonemeCodes()
    {
        AlienVoiceProfile voice = AlienVoiceProfile.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienSpeakableUtterance utterance = voice.Speak(SampleWord(voice.Phonology));
        Assert.NotEmpty(utterance.Tokens);
        foreach (AlienPhonemeToken token in utterance.Tokens)
        {
            if (token.Kind == AlienPhonemeKind.Pause)
            {
                Assert.True(token.Code is "|" or "||");
                continue;
            }

            string code = token.Code;
            if (token.Kind == AlienPhonemeKind.Vowel)
            {
                if (code.EndsWith(':'))
                {
                    code = code[..^1];
                }

                Assert.True(code.Length >= 3);
                code = code[..^1];
            }

            Assert.NotNull(AlienPhonemeCatalog.Find(code));
        }
    }

    [Fact]
    public void SpeakableText_EmptyAndUnknownInputThrow()
    {
        AlienVoiceProfile voice = AlienVoiceProfile.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienLanguageException empty = Assert.Throws<AlienLanguageException>(() => voice.SpeakableText("   "));
        Assert.Equal(AlienErrorCode.EmptyText, empty.Code);

        AlienLanguageException unknown = Assert.Throws<AlienLanguageException>(() => voice.SpeakableText("###"));
        Assert.Equal(AlienErrorCode.NotSpeakable, unknown.Code);
    }

    [Fact]
    public void Speak_QuestionHasQuestionIntonationAndLongPause()
    {
        AlienVoiceProfile voice = AlienVoiceProfile.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienSpeakableUtterance utterance = voice.Speak(SampleWord(voice.Phonology) + "?");
        Assert.True(utterance.Question);
        Assert.EndsWith("||", utterance.Text, StringComparison.Ordinal);
        Assert.Contains(utterance.Tokens, static token => token.Kind == AlienPhonemeKind.Pause);
    }

    [Fact]
    public void Speak_StressMarksAVowel()
    {
        for (ulong seed = 1; seed <= 64; seed++)
        {
            AlienVoiceProfile voice = AlienVoiceProfile.Generate(seed);
            if (voice.Phonology.Stress == AlienStressSystem.None)
            {
                continue;
            }

            AlienSpeakableUtterance utterance = voice.Speak(SampleWord(voice.Phonology));
            Assert.Contains(
                utterance.Tokens,
                static token => token.Kind == AlienPhonemeKind.Vowel && token.Stress == 1);
            return;
        }

        Assert.Fail("Не найдено ударение ни у одного профиля.");
    }

    [Fact]
    public void Speak_EstimatedDurationGrowsWithText()
    {
        AlienVoiceProfile voice = AlienVoiceProfile.Generate(AlienLanguageTestKit.LanguageSeed);
        string word = SampleWord(voice.Phonology);
        AlienSpeakableUtterance shortUtterance = voice.Speak(word);
        AlienSpeakableUtterance longUtterance = voice.Speak(word + " " + word + " " + word + " " + word);
        Assert.True(shortUtterance.EstimatedDurationMs > 0);
        Assert.True(longUtterance.EstimatedDurationMs > shortUtterance.EstimatedDurationMs);
    }

    [Fact]
    public void VoiceFromLanguage_NumericParametersMatchSeedProfile()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienVoiceProfile standalone = AlienVoiceProfile.Generate(language.Seed);
        Assert.Equal(standalone.Character, language.Voice.Character);
        Assert.Equal(standalone.PitchHz, language.Voice.PitchHz);
        Assert.Equal(standalone.Speed, language.Voice.Speed);
        Assert.Equal(standalone.Throat, language.Voice.Throat);
        Assert.Equal(standalone.VibratoDepth, language.Voice.VibratoDepth);
        Assert.Equal(standalone.Breath, language.Voice.Breath);
        Assert.Equal(standalone.PauseMs, language.Voice.PauseMs);
    }

    [Fact]
    public void VoiceFromLanguage_SpeaksEveryPhrase()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        foreach (AlienPhrase phrase in language.Phrases)
        {
            AlienSpeakableUtterance utterance = language.Voice.Speak(phrase.Alien);
            Assert.NotEmpty(utterance.Tokens);
            Assert.Equal(phrase.Phonemes, utterance.Text);
        }
    }

    [Fact]
    public void Voice_PhonologyMatchesLanguageInventory()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        Assert.Equal(language.Phonology.Signature(), language.Voice.Phonology.Signature());
        Assert.Equal(
            AlienLanguageCatalog.Profile(language.Archetype).Articulation,
            language.Voice.Articulation);
    }

    private static string SampleWord(AlienPhonology phonology)
    {
        string consonant = phonology.Consonants[0].Roman;
        string vowel = phonology.Vowels[0].Roman;
        return consonant + vowel + consonant;
    }
}