using System;
using DarkSpace.Core.Audio.Tts;

namespace DarkSpace.Core.Audio;

/// <summary>
/// «Буквенный» голос секретного профиля: короткий звук произносится как буквы/слоги
/// процедурным TTS, без внешних ассетов и системного синтеза.
/// </summary>
/// <remarks>
/// <para>
/// Имя кью превращается в 1–4 буквы, каждая буква — в слог (согласная + шва, гласная — как есть),
/// слоги разделяются короткой паузой. Всё детерминировано: сид выводится из имени кью и варианта
/// тем же <see cref="AudioSeeds.Ui"/>, что и остальные UI-рецепты, а синтез идёт через
/// <see cref="SpeechSynth"/> (только <c>DeterministicRandom</c> внутри).
/// </para>
/// <para>
/// Голос — пресет <c>old_robot</c> (низкий робот), ускоренный: буквы читаются быстро и сухо,
/// чтобы короткие UI-сигналы не превращались в речь.
/// </para>
/// </remarks>
public static class SoundLetterVoice
{
    /// <summary>Максимум букв в одном звуке.</summary>
    public const int MaxLetters = 4;

    /// <summary>Пик готового буквенного буфера, dBFS.</summary>
    public const float LetterPeakDb = -10f;

    /// <summary>Идентификатор голоса буквенного профиля.</summary>
    public const string VoiceId = "old_robot";

    /// <summary>Множитель темпа поверх профиля голоса.</summary>
    public const float SpeedBoost = 1.55f;

    private static readonly char[] Vowels = { 'a', 'e', 'i', 'o', 'u' };

    /// <summary>Склонения/согласные для букв латиницы (коды каталога <c>PhonemeSet</c>).</summary>
    private static readonly string[] LetterSyllables =
    {
        "a", "b ə", "k ə", "d ə", "e", "f ə", "ɡ ə", "h ə", "i", "dʒ ə",
        "k ə", "l ə", "m ə", "n ə", "o", "p ə", "k ə", "r ə", "s ə", "t ə",
        "u", "v ə", "w ə", "k s ə", "j ə", "z ə",
    };

    /// <summary>
    /// Произносит до <paramref name="maxLetters"/> букв слова как фонемную строку.
    /// </summary>
    /// <param name="word">Слово (имя кью), регистр не важен; не-буквы пропускаются.</param>
    /// <param name="maxLetters">Максимум букв (клампится в [1; <see cref="MaxLetters"/>]).</param>
    /// <returns>Фонемная строка вида <c>k ə _l ə</c>; пустая, если букв нет.</returns>
    public static string SpellPhonemes(string? word, int maxLetters = 3)
    {
        if (string.IsNullOrWhiteSpace(word))
        {
            return string.Empty;
        }

        int limit = Math.Clamp(maxLetters, 1, MaxLetters);
        System.Text.StringBuilder builder = new(limit * 6);
        int used = 0;
        foreach (char raw in word)
        {
            if (used >= limit)
            {
                break;
            }

            char letter = char.ToLowerInvariant(raw);
            if (letter is < 'a' or > 'z')
            {
                continue;
            }

            if (used > 0)
            {
                builder.Append(" _");
            }

            builder.Append(LetterSyllables[letter - 'a']);
            used++;
        }

        return builder.ToString();
    }

    /// <summary>Синтезирует буквы слова в короткий PCM-буфер (22050 Гц, моно).</summary>
    /// <param name="word">Слово (имя кью).</param>
    /// <param name="seed">Сид микропросодии/шума.</param>
    /// <param name="maxLetters">Максимум букв (1..<see cref="MaxLetters"/>).</param>
    /// <returns>Нормализованный по пику буфер; пустой, если слово без букв.</returns>
    public static PcmBuffer Speak(string? word, ulong seed, int maxLetters = 3)
    {
        string phonemes = SpellPhonemes(word, maxLetters);
        if (phonemes.Length == 0)
        {
            return PcmBuffer.Silence(SpeechSynth.SampleRate, 1, 0);
        }

        VoiceProfile voice = VoicePresetCatalog.Find(VoiceId) ?? VoicePresetCatalog.Neutral;
        voice.Speed = Math.Clamp(voice.Speed * SpeedBoost, 0.4f, 2.5f);
        voice.Normalize();

        SpeechRequest request = SpeechRequest.FromPhonemes(phonemes, voice, seed);
        request.Intonation = IntonationMode.Flat;
        SpeechResult result = SpeechSynth.Render(request);
        PcmBuffer audio = result.Audio;
        if (audio.Frames == 0)
        {
            return audio;
        }

        PcmOps.NormalizePeak(audio, LetterPeakDb);
        PcmOps.SoftLimitInPlace(audio, 0.98f);
        return audio;
    }

    /// <summary>Является ли буква гласной (для тестов и диагностики).</summary>
    /// <param name="letter">Буква латиницы.</param>
    public static bool IsVowel(char letter) => Array.IndexOf(Vowels, char.ToLowerInvariant(letter)) >= 0;
}