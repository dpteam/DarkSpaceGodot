using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Audio.Tts;

namespace DarkSpace.Core.Language;

/// <summary>Готовая инопланетная фраза: романизированный текст, фонемная строка и сид.</summary>
/// <param name="AlienText">Романизированный текст для второй строки субтитра.</param>
/// <param name="Phonemes">Фонемная строка для <see cref="SpeechSynth"/>.</param>
/// <param name="Seed">Сид языка (для профиля и просодии).</param>
/// <param name="Question">Вопросительная ли интонация.</param>
public sealed record AlienTtsSpeechResult(string AlienText, string Phonemes, ulong Seed, bool Question);

/// <summary>
/// Инопланетный режим озвучки: детерминированно романизирует русский текст в слоги языка,
/// получает фонемы через <see cref="AlienVoiceProfile.Speak"/> и переводит их в строку,
/// понятную процедурному синтезатору.
/// </summary>
/// <remarks>
/// Перевод не является настоящим переводом: это фонетическая «озвучка» тем же ритмом, что и
/// русская фраза. Одинаковый текст и язык всегда дают одинаковые слоги и фонемы — без
/// случайности, времени и культуры. Сбой декодирования возвращает <see langword="false"/>,
/// и вызывающий код откатывается к русскому процедурному голосу.
/// </remarks>
public static class AlienTtsSpeech
{
    private const int MaxSyllablesPerWord = 4;
    private const int MaxPhonemes = 512;

    /// <summary>Строит инопланетную фразу по русскому тексту и языку расы.</summary>
    /// <param name="language">Язык (не <see langword="null"/>).</param>
    /// <param name="text">Русский текст.</param>
    /// <param name="result">Результат или <see langword="null"/> при сбое.</param>
    /// <returns><see langword="true"/>, если фразу удалось построить.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> равен <see langword="null"/>.</exception>
    public static bool TryBuild(AlienLanguage? language, string? text, out AlienTtsSpeechResult? result)
    {
        result = null;
        if (language is null || string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (language.Phonology.Consonants.Count == 0 || language.Phonology.Vowels.Count == 0)
        {
            return false;
        }

        string romanized = Romanize(language, text);
        if (romanized.Length == 0)
        {
            return false;
        }

        try
        {
            AlienSpeakableUtterance utterance = language.Voice.Speak(romanized);
            string phonemes = ToPhonemeString(utterance);
            if (phonemes.Length == 0)
            {
                return false;
            }

            result = new AlienTtsSpeechResult(romanized, phonemes, language.Seed, utterance.Question);
            return true;
        }
        catch (AlienLanguageException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Строит профиль процедурного синтеза из голосового профиля языка.</summary>
    /// <param name="voice">Голос языка (не <see langword="null"/>).</param>
    /// <returns>Нормализованный профиль для <see cref="SpeechSynth"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="voice"/> равен <see langword="null"/>.</exception>
    public static VoiceProfile ToVoiceProfile(AlienVoiceProfile voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        var profile = new VoiceProfile
        {
            Id = "alien_" + voice.Character,
            Name = "Инопланетный голос",
            BasePitchHz = voice.PitchHz,
            Speed = voice.Speed,
            Mouth = voice.Mouth,
            Throat = voice.Throat,
            Vibrato = voice.VibratoDepth,
            VibratoRateHz = voice.VibratoHz,
            Breathiness = voice.Whisper,
            Growl = voice.Growl,
            Roughness = voice.Noise,
            Nasality = 0.2f,
            PauseScale = Math.Clamp(voice.PauseMs / 180f, 0.4f, 2f),
            Sing = voice.Singing,
            GainDb = -1f,
        };
        profile.Normalize();
        return profile;
    }

    private static string Romanize(AlienLanguage language, string text)
    {
        var builder = new StringBuilder(text.Length + 8);
        string[] words = text.Split(
            new[] { ' ', '\t', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        int consonantCount = language.Phonology.Consonants.Count;
        int vowelCount = language.Phonology.Vowels.Count;
        for (int wordIndex = 0; wordIndex < words.Length; wordIndex++)
        {
            string word = words[wordIndex];
            char trailing = '\0';
            if (word.Length > 0)
            {
                char last = word[word.Length - 1];
                if (last is '.' or ',' or '?' or '!' or ';' or ':')
                {
                    trailing = last;
                    word = word[..^1];
                }
            }

            if (word.Length == 0)
            {
                continue;
            }

            int syllables = Math.Clamp((word.Length + 1) / 2, 1, MaxSyllablesPerWord);
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            int hash = 17;
            for (int i = 0; i < syllables; i++)
            {
                char source = word[Math.Min(word.Length - 1, i * 2)];
                hash = unchecked((hash * 31) + source + i * 7);
                AlienPhoneme consonant = language.Phonology.Consonants[PositiveMod(hash, consonantCount)];
                AlienPhoneme vowel = language.Phonology.Vowels[PositiveMod(hash / 3 + i, vowelCount)];
                builder.Append(consonant.Roman);
                builder.Append(vowel.Roman);
            }

            if (trailing != '\0')
            {
                builder.Append(trailing);
            }
        }

        return builder.ToString();
    }

    private static string ToPhonemeString(AlienSpeakableUtterance utterance)
    {
        var builder = new StringBuilder(utterance.Tokens.Count * 4);
        int emitted = 0;
        foreach (AlienPhonemeToken token in utterance.Tokens)
        {
            if (emitted >= MaxPhonemes)
            {
                break;
            }

            if (token.Kind == AlienPhonemeKind.Pause)
            {
                builder.Append(token.PauseAfterMs >= 240 ? " ||" : " |");
                continue;
            }

            AlienPhoneme? phoneme = AlienPhonemeCatalog.Find(StripStressAndLength(token.Code));
            string code = phoneme is null ? string.Empty : ToTtsCode(phoneme.Ipa);
            if (code.Length == 0)
            {
                continue;
            }

            if (token.Stress == 1)
            {
                builder.Append(" ˈ");
            }
            else
            {
                builder.Append(' ');
            }

            builder.Append(code);
            if (token.IsLong)
            {
                builder.Append(':');
            }

            emitted++;
        }

        return builder.ToString().Trim();
    }

    private static string ToTtsCode(string ipa) => ipa switch
    {
        "ʘ" => "ʔ",
        _ => ipa,
    };

    private static string StripStressAndLength(string code)
    {
        int end = code.Length;
        while (end > 0 && (code[end - 1] is ':' or '0' or '1' or '2'))
        {
            end--;
        }

        return end == code.Length ? code : code.Substring(0, end);
    }

    private static int PositiveMod(int value, int modulus)
    {
        int result = value % modulus;
        return result < 0 ? result + modulus : result;
    }
}
