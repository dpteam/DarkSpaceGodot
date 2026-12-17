using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>Токен фонемной строки для формантного TTS.</summary>
/// <param name="Code">Код фонемы (ARPAbet-подобный).</param>
/// <param name="Kind">Артикуляционный класс.</param>
/// <param name="Stress">Ударение: 0 — нет, 1 — основное.</param>
/// <param name="IsLong">Долгий ли гласный.</param>
/// <param name="PauseAfterMs">Пауза после токена в миллисекундах.</param>
/// <param name="Tone">Тон (H/L/R/F/D) или пусто.</param>
/// <param name="PitchSemitones">Сдвиг высоты тона в полутонах.</param>
public sealed record AlienPhonemeToken(
    string Code,
    AlienPhonemeKind Kind,
    int Stress,
    bool IsLong,
    int PauseAfterMs,
    string Tone,
    float PitchSemitones);

/// <summary>Готовая фраза для синтеза: токены, фонемная строка и оценка длительности.</summary>
/// <param name="Tokens">Последовательность фонем и пауз.</param>
/// <param name="Text">Фонемная строка (коды через пробел, паузы <c>|</c>/<c>||</c>).</param>
/// <param name="EstimatedDurationMs">Оценка длительности озвучки.</param>
/// <param name="Question">Вопросительная ли интонация.</param>
public sealed record AlienSpeakableUtterance(
    IReadOnlyList<AlienPhonemeToken> Tokens,
    string Text,
    int EstimatedDurationMs,
    bool Question);

/// <summary>
/// Голосовой профиль инопланетного языка для формантного TTS (без реализации синтеза).
/// </summary>
/// <remarks>
/// <para>
/// Параметры (высота, скорость, «рот», «горло», вибрато, шум, рычание, шёпот, пение, паузы,
/// интонация) выводятся детерминированно из сида. <see cref="Phonology"/> нужна для декодирования
/// романизированного текста в фонемы; для одного сида язык, шрифт и голос согласованы.
/// </para>
/// <para>
/// Контракт фонем для будущего <c>src/Core/Audio/Tts</c>: коды <c>AA, EH, IH, AO, UH, IY</c> (гласные)
/// и <c>P, B, T, D, K, G, M, N, NG, L, R, S, Z, F, V, HH, SH, CH, JH, Q</c> (согласные).
/// В строке гласный сопровождается цифрой ударения (<c>0</c>/<c>1</c>), долгота — двоеточием
/// (<c>AA1:</c>), паузы — <c>|</c> (короткая) и <c>||</c> (длинная).
/// </para>
/// </remarks>
/// <param name="Seed">Сид языка.</param>
/// <param name="Character">Характер голоса.</param>
/// <param name="Articulation">Тип артикуляции.</param>
/// <param name="PitchHz">Базовая частота голоса, Гц.</param>
/// <param name="PitchRangeSemitones">Диапазон интонации в полутонах.</param>
/// <param name="Speed">Скорость речи (1 — норма).</param>
/// <param name="Mouth">Параметр «рта» 0…1.</param>
/// <param name="Throat">Параметр «горла» 0…1.</param>
/// <param name="VibratoHz">Частота вибрато, Гц.</param>
/// <param name="VibratoDepth">Глубина вибрато 0…1.</param>
/// <param name="Breath">Дыхание 0…1.</param>
/// <param name="Noise">Шум/хрип 0…1.</param>
/// <param name="PauseMs">Длинная пауза, мс.</param>
/// <param name="ShortPauseMs">Короткая пауза между словами, мс.</param>
/// <param name="Intonation">Выразительность интонации 0…1.</param>
/// <param name="Growl">Рычание 0…1.</param>
/// <param name="Whisper">Шёпот 0…1.</param>
/// <param name="Singing">Пение 0…1.</param>
/// <param name="SampleRate">Рекомендуемая частота дискретизации, Гц.</param>
/// <param name="Phonology">Фонология языка для декодирования текста.</param>
public sealed record AlienVoiceProfile(
    ulong Seed,
    AlienVoiceCharacter Character,
    AlienVoiceArticulation Articulation,
    float PitchHz,
    float PitchRangeSemitones,
    float Speed,
    float Mouth,
    float Throat,
    float VibratoHz,
    float VibratoDepth,
    float Breath,
    float Noise,
    int PauseMs,
    int ShortPauseMs,
    float Intonation,
    float Growl,
    float Whisper,
    float Singing,
    int SampleRate,
    AlienPhonology Phonology)
{
    /// <summary>Минимальная базовая частота голоса, Гц.</summary>
    public const float MinPitchHz = 70f;

    /// <summary>Максимальная базовая частота голоса, Гц.</summary>
    public const float MaxPitchHz = 320f;

    /// <summary>Генерирует голосовой профиль по сиду.</summary>
    /// <param name="seed">Сид языка.</param>
    public static AlienVoiceProfile Generate(ulong seed)
    {
        RaceArchetype hint = AlienLanguageCatalog.PickArchetype(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoiceCharacterPick, 0UL, 0L, 0));
        return GenerateCore(seed, AlienPhonology.Generate(seed), hint);
    }

    /// <summary>Генерирует голосовой профиль по языку (артикуляция берётся из расы).</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentNullException">Если язык равен <see langword="null"/>.</exception>
    public static AlienVoiceProfile Generate(AlienLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        AlienVoiceProfile baseProfile = Generate(language.Seed);
        return baseProfile with
        {
            Phonology = language.Phonology,
            Articulation = AlienLanguageCatalog.Profile(language.Archetype).Articulation,
        };
    }

    /// <summary>Генерирует голосовой профиль по сиду и фонологии.</summary>
    /// <param name="seed">Сид языка.</param>
    /// <param name="phonology">Фонология языка.</param>
    /// <param name="archetype">Архетип расы (влияет на артикуляцию).</param>
    public static AlienVoiceProfile Generate(ulong seed, AlienPhonology phonology, RaceArchetype archetype)
    {
        ArgumentNullException.ThrowIfNull(phonology);
        return GenerateCore(seed, phonology, archetype);
    }

    /// <summary>Проверяет диапазоны параметров голоса.</summary>
    /// <exception cref="AlienLanguageException">Если параметры вне допустимых диапазонов.</exception>
    public void Validate()
    {
        if (PitchHz < MinPitchHz || PitchHz > MaxPitchHz)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Базовая частота {PitchHz} Гц вне диапазона {MinPitchHz}…{MaxPitchHz}.");
        }

        if (Speed < 0.5f || Speed > 2f || Mouth < 0f || Mouth > 1f || Throat < 0f || Throat > 1f)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Скорость или параметры тракта вне допустимых диапазонов.");
        }

        if (PauseMs < 20 || ShortPauseMs < 5 || SampleRate < 8000 || SampleRate > 96000)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Паузы или частота дискретизации вне допустимых диапазонов.");
        }

        Phonology.Validate();
    }

    /// <summary>Строит фонемную строку для романизированного alien-текста.</summary>
    /// <param name="alienText">Текст (слова через пробелы, допустима пунктуация).</param>
    /// <exception cref="AlienLanguageException">Если текст пуст или не декодируется.</exception>
    public string SpeakableText(string alienText) => Speak(alienText).Text;

    /// <summary>Строит полное описание озвучки для TTS.</summary>
    /// <param name="alienText">Текст (слова через пробелы, допустима пунктуация).</param>
    /// <exception cref="AlienLanguageException">Если текст пуст или не декодируется.</exception>
    public AlienSpeakableUtterance Speak(string alienText)
    {
        if (string.IsNullOrWhiteSpace(alienText))
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.EmptyText);
        }

        bool question = alienText.TrimEnd().EndsWith('?');
        var tokens = new List<AlienPhonemeToken>(alienText.Length * 2);
        var text = new StringBuilder(alienText.Length * 4);
        var words = alienText.Split(
            new[] { ' ', '\t', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        var lexicon = Phonology;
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

            int stressIndex = StressedSyllable(word);
            IReadOnlyList<AlienSyllable> syllables;
            try
            {
                syllables = lexicon.Syllabify(word);
            }
            catch (AlienLanguageException)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.NotSpeakable,
                    $"Слово «{word}» не декодируется голосом языка.");
            }

            for (int syllableIndex = 0; syllableIndex < syllables.Count; syllableIndex++)
            {
                AlienSyllable syllable = syllables[syllableIndex];
                bool stressed = syllableIndex == stressIndex;
                foreach (AlienPhoneme onset in syllable.Onset)
                {
                    AppendToken(tokens, text, onset, 0, false, 0, string.Empty, 0f);
                }

                string tone = ToneLabel(word, syllableIndex);
                float pitch = stressed ? 2f : 0f;
                if (syllableIndex == syllables.Count - 1)
                {
                    pitch += question ? 4f : -1.5f;
                }

                AppendToken(tokens, text, syllable.Nucleus, stressed ? 1 : 0, syllable.Nucleus.IsLong, 0, tone, pitch);
                foreach (AlienPhoneme coda in syllable.Coda)
                {
                    AppendToken(tokens, text, coda, 0, false, 0, string.Empty, 0f);
                }
            }

            int pause = trailing switch
            {
                '.' or '!' or '?' => PauseMs,
                ',' or ';' or ':' => ShortPauseMs,
                _ => wordIndex < words.Length - 1 ? ShortPauseMs : 0,
            };
            if (pause > 0)
            {
                AppendPause(tokens, text, pause, trailing is '.' or '!' or '?');
            }
        }

        if (tokens.Count == 0)
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.NotSpeakable);
        }

        int duration = 0;
        foreach (AlienPhonemeToken token in tokens)
        {
            if (token.Kind == AlienPhonemeKind.Pause)
            {
                duration += token.PauseAfterMs;
                continue;
            }

            duration += token.Kind == AlienPhonemeKind.Vowel
                ? (token.IsLong ? 190 : 120)
                : token.Kind == AlienPhonemeKind.Click ? 55 : 80;
            duration += token.PauseAfterMs;
        }

        duration = (int)MathF.Max(1f, duration / Speed);
        return new AlienSpeakableUtterance(tokens.AsReadOnly(), text.ToString().TrimEnd(), duration, question);
    }

    private static AlienVoiceProfile GenerateCore(
        ulong seed,
        AlienPhonology phonology,
        RaceArchetype articulationArchetype)
    {
        ArgumentNullException.ThrowIfNull(phonology);
        AlienArchetypeProfile profile = AlienLanguageCatalog.Profile(articulationArchetype);
        var random = new DeterministicRandom(SeedHelper.Combine(seed, "voice"));
        AlienVoiceCharacter character = profile.VoiceCharacters[random.NextInt(profile.VoiceCharacters.Count)];

        float pitch = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 0UL, 0L, 0),
            MinPitchHz,
            MaxPitchHz);
        float pitchRange = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 1UL, 0L, 0), 2f, 12f);
        float speed = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 2UL, 0L, 0), 0.72f, 1.4f);
        float mouth = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 3UL, 0L, 0), 0.2f, 0.95f);
        float throat = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 4UL, 0L, 0), 0.15f, 0.95f);
        float vibratoHz = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 5UL, 0L, 0), 3f, 8.5f);
        float vibratoDepth = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 6UL, 0L, 0), 0f, 0.45f);
        float breath = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 7UL, 0L, 0), 0f, 0.55f);
        float noise = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 8UL, 0L, 0), 0f, 0.55f);
        int pause = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 9UL, 0L, 0), 90, 321);
        int shortPause = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 10UL, 0L, 0), 25, 91);
        float intonation = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.VoicePick, 11UL, 0L, 0), 0.2f, 1f);
        int sampleRate = random.NextDouble() < 0.7 ? 22050 : 44100;

        float growl = 0f;
        float whisper = 0f;
        float singing = 0f;
        switch (character)
        {
            case AlienVoiceCharacter.Growl:
                growl = 0.65f;
                throat = MathF.Max(throat, 0.6f);
                break;
            case AlienVoiceCharacter.Whisper:
                whisper = 0.75f;
                breath = MathF.Max(breath, 0.55f);
                break;
            case AlienVoiceCharacter.Chant:
                singing = 0.7f;
                vibratoDepth = MathF.Max(vibratoDepth, 0.25f);
                break;
            case AlienVoiceCharacter.Buzz:
                noise = MathF.Max(noise, 0.5f);
                break;
            case AlienVoiceCharacter.Warble:
                vibratoDepth = MathF.Max(vibratoDepth, 0.5f);
                break;
            case AlienVoiceCharacter.Click:
                speed = MathF.Max(speed, 1.05f);
                shortPause = Math.Min(shortPause, 45);
                break;
            case AlienVoiceCharacter.Resonant:
                throat = MathF.Max(throat, 0.7f);
                mouth = MathF.Max(mouth, 0.5f);
                break;
            default:
                break;
        }

        var voice = new AlienVoiceProfile(
            seed,
            character,
            profile.Articulation,
            pitch,
            pitchRange,
            speed,
            mouth,
            throat,
            vibratoHz,
            vibratoDepth,
            breath,
            noise,
            pause,
            shortPause,
            intonation,
            growl,
            whisper,
            singing,
            sampleRate,
            phonology);
        voice.Validate();
        return voice;
    }

    private int StressedSyllable(string word)
    {
        IReadOnlyList<AlienSyllable> syllables;
        try
        {
            syllables = Phonology.Syllabify(word);
        }
        catch (AlienLanguageException)
        {
            return -1;
        }

        if (syllables.Count == 0 || Phonology.Stress == AlienStressSystem.None)
        {
            return -1;
        }

        int hash = AlienLanguageSeeds.Range(
            SeedHelper.Combine(Seed, SeedHelper.FromString(word)),
            0,
            syllables.Count);
        return Phonology.Stress switch
        {
            AlienStressSystem.Initial => 0,
            AlienStressSystem.Final => syllables.Count - 1,
            AlienStressSystem.Penultimate => Math.Max(0, syllables.Count - 2),
            AlienStressSystem.WeightBased => WeightedSyllable(syllables),
            AlienStressSystem.PitchAccent => hash,
            _ => hash,
        };
    }

    private static int WeightedSyllable(IReadOnlyList<AlienSyllable> syllables)
    {
        int best = 0;
        int bestWeight = -1;
        for (int i = 0; i < syllables.Count; i++)
        {
            int weight = (syllables[i].Coda.Count * 2) + (syllables[i].Nucleus.IsLong ? 3 : 0);
            if (weight > bestWeight)
            {
                best = i;
                bestWeight = weight;
            }
        }

        return best;
    }

    private string ToneLabel(string word, int syllableIndex)
    {
        if (Phonology.Tones == AlienToneSystem.None)
        {
            return string.Empty;
        }

        ulong hash = AlienLanguageSeeds.For(
            Seed,
            AlienSeedPurpose.UtterancePick,
            SeedHelper.FromString(word),
            syllableIndex,
            0);
        string[] labels = Phonology.Tones switch
        {
            AlienToneSystem.Register => new[] { "H", "L" },
            AlienToneSystem.Contour => new[] { "R", "F", "D" },
            AlienToneSystem.Chant => new[] { "H", "L", "R" },
            _ => new[] { "H" },
        };
        return labels[AlienLanguageSeeds.Range(hash, 0, labels.Length)];
    }

    private static void AppendToken(
        List<AlienPhonemeToken> tokens,
        StringBuilder text,
        AlienPhoneme phoneme,
        int stress,
        bool isLong,
        int pauseAfter,
        string tone,
        float pitch)
    {
        var code = new StringBuilder(phoneme.Code.Length + 2);
        code.Append(phoneme.Code);
        if (phoneme.IsVowel)
        {
            code.Append(stress);
        }

        if (isLong)
        {
            code.Append(':');
        }

        tokens.Add(new AlienPhonemeToken(
            code.ToString(),
            phoneme.Kind,
            stress,
            isLong,
            pauseAfter,
            tone,
            pitch));
        if (text.Length > 0)
        {
            text.Append(' ');
        }

        text.Append(code);
    }

    private static void AppendPause(
        List<AlienPhonemeToken> tokens,
        StringBuilder text,
        int pauseMs,
        bool sentence)
    {
        string marker = sentence ? "||" : "|";
        tokens.Add(new AlienPhonemeToken(marker, AlienPhonemeKind.Pause, 0, false, pauseMs, string.Empty, 0f));
        text.Append(' ');
        text.Append(marker);
    }
}