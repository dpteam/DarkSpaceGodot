using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>
/// Транслитератор русского текста в фонемы для процедурной инопланетной озвучки.
/// </summary>
/// <remarks>
/// Правила простые и детерминированные: мягкие гласные (е/ё/ю/я) палатализуют предыдущий
/// согласный, «ь» смягчает предыдущий, «ъ» разделяет (перед мягкой гласной появляется j).
/// Ударение берётся из комбинированного акута (U+0301), знака «+» перед гласной или ставится
/// на первый гласный слова. Это не академическая транскрипция, а стабильный вход для синтезатора:
/// имена и реплики на русском всегда звучат одинаково при одном и том же тексте.
/// </remarks>
public static class RussianTransliterator
{
    /// <summary>Преобразует русский текст в токены фонем.</summary>
    /// <param name="text">Текст; латиница и цифры игнорируются.</param>
    /// <returns>Токены с паузами на пробелах и знаках препинания.</returns>
    public static IReadOnlyList<PhonemeToken> ToTokens(string? text)
    {
        var tokens = new List<PhonemeToken>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return tokens;
        }

        int wordStart = 0;
        var vowels = new List<int>();
        bool softenSeparator = false;
        bool pendingStress = false;

        foreach (char raw in text)
        {
            char c = char.ToLowerInvariant(raw);

            if (c == '\u0301')
            {
                StressLastVowel(tokens, wordStart, vowels);
                continue;
            }

            if (c == '+')
            {
                pendingStress = true;
                continue;
            }

            if ((c is >= 'а' and <= 'я') || c == 'ё')
            {
                if (c is 'ь' or 'ъ')
                {
                    if (c == 'ь')
                    {
                        SoftenLast(tokens, wordStart);
                        softenSeparator = true;
                    }
                    else
                    {
                        softenSeparator = true;
                    }

                    continue;
                }

                if (IsVowelLetter(c))
                {
                    bool soft = c is 'е' or 'ё' or 'ю' or 'я' or 'и';
                    string vowelCode = c switch
                    {
                        'а' or 'я' => "a",
                        'о' or 'ё' => "o",
                        'у' or 'ю' => "u",
                        'ы' => "ɨ",
                        'э' => "ɛ",
                        'е' => "ɛ",
                        'и' => "i",
                        _ => "ə",
                    };

                    if (soft && !softenSeparator && tokens.Count > wordStart)
                    {
                        int lastIndex = tokens.Count - 1;
                        if (!tokens[lastIndex].Phoneme.IsPause
                            && tokens[lastIndex].Phoneme.Kind != PhonemeKind.Vowel)
                        {
                            SoftenAt(tokens, lastIndex);
                        }
                        else if (c != 'и')
                        {
                            AddGlide(tokens);
                        }
                    }
                    else if (soft && (c != 'и' || softenSeparator))
                    {
                        AddGlide(tokens);
                    }

                    int stress = c == 'ё' || pendingStress ? 1 : 0;
                    pendingStress = false;
                    vowels.Add(tokens.Count);
                    tokens.Add(new PhonemeToken(PhonemeSet.Get(vowelCode), 1f, stress));
                    softenSeparator = false;
                    continue;
                }

                string? code = c switch
                {
                    'б' => "b",
                    'в' => "v",
                    'г' => "ɡ",
                    'д' => "d",
                    'ж' => "ʐ",
                    'з' => "z",
                    'й' => "j",
                    'к' => "k",
                    'л' => "l",
                    'м' => "m",
                    'н' => "n",
                    'п' => "p",
                    'р' => "r",
                    'с' => "s",
                    'т' => "t",
                    'ф' => "f",
                    'х' => "x",
                    'ц' => "ts",
                    'ч' => "tɕ",
                    'ш' => "ʂ",
                    'щ' => "ɕ",
                    _ => null,
                };

                if (code is not null)
                {
                    float length = c == 'щ' ? 2f : 1f;
                    tokens.Add(new PhonemeToken(PhonemeSet.Get(code), length, 0));
                    softenSeparator = false;
                }

                continue;
            }

            FinalizeWord(tokens, wordStart, vowels);
            vowels.Clear();
            softenSeparator = false;
            pendingStress = false;

            switch (c)
            {
                case '.':
                case '!':
                case '?':
                    AddPause(tokens, PhonemeSet.SentencePause);
                    break;
                case ',':
                case ';':
                case ':':
                    AddPause(tokens, PhonemeSet.ShortPause);
                    break;
                case '-':
                case '—':
                case '/':
                    AddPause(tokens, PhonemeSet.WordGap);
                    break;
                default:
                    if (char.IsWhiteSpace(c))
                    {
                        AddPause(tokens, PhonemeSet.WordGap);
                    }

                    break;
            }

            wordStart = tokens.Count;
        }

        FinalizeWord(tokens, wordStart, vowels);
        if (tokens.Count > 0 && tokens[^1].Phoneme.Code == PhonemeSet.WordGap.Code)
        {
            tokens.RemoveAt(tokens.Count - 1);
        }

        return tokens;
    }

    /// <summary>Преобразует русский текст в компактную фонемную строку.</summary>
    /// <param name="text">Текст.</param>
    public static string ToPhonemeString(string? text) => PhonemeString.Format(ToTokens(text));

    private static void AddGlide(List<PhonemeToken> tokens)
        => tokens.Add(new PhonemeToken(PhonemeSet.Get("j")));

    private static bool IsVowelLetter(char c)
        => c is 'а' or 'е' or 'ё' or 'и' or 'о' or 'у' or 'ы' or 'э' or 'ю' or 'я';

    private static void AddPause(List<PhonemeToken> tokens, Phoneme pause)
    {
        if (tokens.Count > 0 && tokens[^1].IsPause)
        {
            if (tokens[^1].Phoneme.BaseDurationSeconds <= pause.BaseDurationSeconds)
            {
                tokens[^1] = new PhonemeToken(pause);
            }

            return;
        }

        tokens.Add(new PhonemeToken(pause));
    }

    private static void SoftenLast(List<PhonemeToken> tokens, int wordStart)
    {
        if (tokens.Count > wordStart)
        {
            SoftenAt(tokens, tokens.Count - 1);
        }
    }

    private static void SoftenAt(List<PhonemeToken> tokens, int index)
    {
        Phoneme last = tokens[index].Phoneme;
        if (last.IsPause || last.IsVowel || last.Soft)
        {
            return;
        }

        Phoneme soft = last.WithSoft();
        if (PhonemeSet.TryGet(soft.Code, out Phoneme registered))
        {
            soft = registered;
        }

        tokens[index] = new PhonemeToken(soft, tokens[index].LengthFactor, tokens[index].Stress);
    }

    private static void StressLastVowel(List<PhonemeToken> tokens, int wordStart, List<int> vowels)
    {
        for (int i = vowels.Count - 1; i >= 0; i--)
        {
            int index = vowels[i];
            if (index >= wordStart)
            {
                tokens[index] = tokens[index].WithStress(1);
                return;
            }
        }
    }

    private static void FinalizeWord(List<PhonemeToken> tokens, int wordStart, List<int> vowels)
    {
        if (vowels.Count == 0)
        {
            return;
        }

        foreach (int index in vowels)
        {
            if (index < tokens.Count && tokens[index].Stress != 0)
            {
                return;
            }
        }

        int first = vowels[0];
        if (first < tokens.Count)
        {
            tokens[first] = tokens[first].WithStress(1);
        }
    }
}