using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>
/// Простое правило-ориентированное преобразование английского текста в фонемы.
/// </summary>
/// <remarks>
/// Это не полноценный лингвистический движок: словарь исключений покрывает частые служебные слова,
/// диграфы и типовые окончания, остальное читается по буквам. Правила упорядочены от длинных
/// сочетаний к коротким, поэтому результат воспроизводим и не зависит от словаря ОС. Для имён
/// и незнакомых слов результат может быть приблизительным — это допустимо для бортового компьютера.
/// </remarks>
public static class EnglishTextToPhonemes
{
    private static readonly Dictionary<string, string[]> Exceptions = new(StringComparer.Ordinal)
    {
        ["a"] = new[] { "ə" },
        ["an"] = new[] { "æ", "n" },
        ["the"] = new[] { "ð", "ə" },
        ["of"] = new[] { "ʌ", "v" },
        ["to"] = new[] { "t", "u" },
        ["too"] = new[] { "t", "u" },
        ["two"] = new[] { "t", "u" },
        ["you"] = new[] { "j", "u" },
        ["your"] = new[] { "j", "ɔ", "r" },
        ["are"] = new[] { "ɑ", "r" },
        ["was"] = new[] { "w", "ʌ", "z" },
        ["were"] = new[] { "w", "ɜ", "r" },
        ["one"] = new[] { "w", "ʌ", "n" },
        ["once"] = new[] { "w", "ʌ", "n", "s" },
        ["said"] = new[] { "s", "ɛ", "d" },
        ["says"] = new[] { "s", "ɛ", "z" },
        ["they"] = new[] { "ð", "eɪ" },
        ["their"] = new[] { "ð", "ɛ", "r" },
        ["there"] = new[] { "ð", "ɛ", "r" },
        ["here"] = new[] { "h", "ɪ", "r" },
        ["where"] = new[] { "w", "ɛ", "r" },
        ["what"] = new[] { "w", "ʌ", "t" },
        ["who"] = new[] { "h", "u" },
        ["how"] = new[] { "h", "aʊ" },
        ["why"] = new[] { "w", "aɪ" },
        ["have"] = new[] { "h", "æ", "v" },
        ["has"] = new[] { "h", "æ", "z" },
        ["is"] = new[] { "ɪ", "z" },
        ["as"] = new[] { "æ", "z" },
        ["his"] = new[] { "h", "ɪ", "z" },
        ["this"] = new[] { "ð", "ɪ", "s" },
        ["these"] = new[] { "ð", "i", "z" },
        ["those"] = new[] { "ð", "oʊ", "z" },
        ["that"] = new[] { "ð", "æ", "t" },
        ["than"] = new[] { "ð", "æ", "n" },
        ["then"] = new[] { "ð", "ɛ", "n" },
        ["them"] = new[] { "ð", "ɛ", "m" },
        ["with"] = new[] { "w", "ɪ", "ð" },
        ["from"] = new[] { "f", "r", "ʌ", "m" },
        ["into"] = new[] { "ɪ", "n", "t", "u" },
        ["by"] = new[] { "b", "aɪ" },
        ["my"] = new[] { "m", "aɪ" },
        ["no"] = new[] { "n", "oʊ" },
        ["go"] = new[] { "ɡ", "oʊ" },
        ["so"] = new[] { "s", "oʊ" },
        ["do"] = new[] { "d", "u" },
        ["does"] = new[] { "d", "ʌ", "z" },
        ["done"] = new[] { "d", "ʌ", "n" },
        ["be"] = new[] { "b", "i" },
        ["he"] = new[] { "h", "i" },
        ["me"] = new[] { "m", "i" },
        ["we"] = new[] { "w", "i" },
        ["she"] = new[] { "ʃ", "i" },
        ["bread"] = new[] { "b", "r", "ɛ", "d" },
        ["head"] = new[] { "h", "ɛ", "d" },
        ["great"] = new[] { "ɡ", "r", "eɪ", "t" },
        ["break"] = new[] { "b", "r", "eɪ", "k" },
        ["heart"] = new[] { "h", "ɑ", "r", "t" },
        ["learn"] = new[] { "l", "ɜ", "r", "n" },
        ["word"] = new[] { "w", "ɜ", "r", "d" },
        ["work"] = new[] { "w", "ɜ", "r", "k" },
        ["world"] = new[] { "w", "ɜ", "r", "l", "d" },
        ["people"] = new[] { "p", "i", "p", "ə", "l" },
        ["because"] = new[] { "b", "ɪ", "k", "ʌ", "z" },
        ["hello"] = new[] { "h", "ɛ", "l", "oʊ" },
        ["computer"] = new[] { "k", "ə", "m", "p", "j", "u", "t", "ə", "r" },
        ["station"] = new[] { "s", "t", "eɪ", "ʃ", "ə", "n" },
        ["engine"] = new[] { "ɛ", "n", "dʒ", "ɪ", "n" },
        ["warning"] = new[] { "w", "ɔ", "r", "n", "ɪ", "ŋ" },
        ["space"] = new[] { "s", "p", "eɪ", "s" },
        ["dark"] = new[] { "d", "ɑ", "r", "k" },
        ["knight"] = new[] { "n", "aɪ", "t" },
        ["night"] = new[] { "n", "aɪ", "t" },
        ["light"] = new[] { "l", "aɪ", "t" },
        ["right"] = new[] { "r", "aɪ", "t" },
        ["through"] = new[] { "θ", "r", "u" },
        ["though"] = new[] { "ð", "oʊ" },
        ["thought"] = new[] { "θ", "ɔ", "t" },
        ["enough"] = new[] { "ɪ", "n", "ʌ", "f" },
        ["laugh"] = new[] { "l", "æ", "f" },
        ["answer"] = new[] { "æ", "n", "s", "ə", "r" },
        ["island"] = new[] { "aɪ", "l", "ə", "n", "d" },
        ["colonel"] = new[] { "k", "ɜ", "r", "n", "ə", "l" },
    };

    private static readonly Dictionary<char, string> SingleLetters = new()
    {
        ['a'] = "æ",
        ['b'] = "b",
        ['d'] = "d",
        ['e'] = "ɛ",
        ['f'] = "f",
        ['h'] = "h",
        ['i'] = "ɪ",
        ['j'] = "dʒ",
        ['k'] = "k",
        ['l'] = "l",
        ['m'] = "m",
        ['n'] = "n",
        ['o'] = "ɑ",
        ['p'] = "p",
        ['q'] = "k",
        ['r'] = "r",
        ['t'] = "t",
        ['u'] = "ʌ",
        ['v'] = "v",
        ['w'] = "w",
        ['x'] = "ks",
        ['z'] = "z",
    };

    /// <summary>Преобразует английский текст в токены фонем.</summary>
    /// <param name="text">Текст; регистр и пунктуация нормализуются.</param>
    /// <returns>Токены с паузами на пробелах и знаках препинания.</returns>
    public static IReadOnlyList<PhonemeToken> ToTokens(string? text)
    {
        var tokens = new List<PhonemeToken>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return tokens;
        }

        var word = new StringBuilder();
        foreach (char raw in text)
        {
            if (raw is >= 'A' and <= 'Z')
            {
                word.Append((char)(raw + 32));
                continue;
            }

            if (raw is >= 'a' and <= 'z')
            {
                word.Append(raw);
                continue;
            }

            if (raw is '\'' or '’')
            {
                continue;
            }

            FlushWord(word, tokens);
            switch (raw)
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
            }
        }

        FlushWord(word, tokens);
        if (tokens.Count > 0 && tokens[^1].Phoneme.Code == PhonemeSet.WordGap.Code)
        {
            tokens.RemoveAt(tokens.Count - 1);
        }

        return tokens;
    }

    /// <summary>Преобразует английский текст в компактную фонемную строку.</summary>
    /// <param name="text">Текст.</param>
    public static string ToPhonemeString(string? text) => PhonemeString.Format(ToTokens(text));

    private static void FlushWord(StringBuilder word, List<PhonemeToken> tokens)
    {
        if (word.Length == 0)
        {
            return;
        }

        string text = word.ToString();
        word.Clear();
        if (tokens.Count > 0 && !tokens[^1].IsPause)
        {
            AddPause(tokens, PhonemeSet.WordGap);
        }

        if (Exceptions.TryGetValue(text, out string[]? exception))
        {
            AddCodes(tokens, exception, StressIndex(exception, text));
            return;
        }

        List<string> codes = BuildCodes(text);
        AddCodes(tokens, codes, StressIndex(codes, text));
    }

    private static List<string> BuildCodes(string word)
    {
        var codes = new List<string>();
        for (int i = 0; i < word.Length; i++)
        {
            char c = word[i];
            char next = i + 1 < word.Length ? word[i + 1] : '\0';

            if (i == word.Length - 1 && c == 'e' && word.Length > 2 && IsConsonant(word[i - 1]))
            {
                LengthenLastVowel(codes);
                continue;
            }

            if (c == next && IsConsonant(c) && c is not 'c' and not 'g')
            {
                AddCode(codes, c);
                i++;
                continue;
            }

            if (Match(word, i, "tion"))
            {
                codes.Add("ʃ");
                codes.Add("ə");
                codes.Add("n");
                i += 3;
                continue;
            }

            if (Match(word, i, "sion"))
            {
                codes.Add("ʒ");
                codes.Add("ə");
                codes.Add("n");
                i += 3;
                continue;
            }

            if (Match(word, i, "ough"))
            {
                codes.Add("ɔ");
                i += 3;
                continue;
            }

            if (Match(word, i, "augh"))
            {
                codes.Add("ɔ");
                i += 3;
                continue;
            }

            if (Match(word, i, "eigh"))
            {
                codes.Add("eɪ");
                i += 3;
                continue;
            }

            if (Match(word, i, "igh"))
            {
                codes.Add("aɪ");
                i += 2;
                continue;
            }

            if (Match(word, i, "air") || Match(word, i, "ear") || Match(word, i, "eer"))
            {
                codes.Add("ɪ");
                codes.Add("r");
                i += 2;
                continue;
            }

            if (Match(word, i, "ar"))
            {
                codes.Add("ɑ");
                codes.Add("r");
                i++;
                continue;
            }

            if (Match(word, i, "or"))
            {
                codes.Add("ɔ");
                codes.Add("r");
                i++;
                continue;
            }

            if (Match(word, i, "er") || Match(word, i, "ir") || Match(word, i, "ur"))
            {
                codes.Add("ɜ");
                codes.Add("r");
                i++;
                continue;
            }

            if (Match(word, i, "sh"))
            {
                codes.Add("ʃ");
                i++;
                continue;
            }

            if (Match(word, i, "ch"))
            {
                codes.Add("tʃ");
                i++;
                continue;
            }

            if (Match(word, i, "th"))
            {
                codes.Add("θ");
                i++;
                continue;
            }

            if (Match(word, i, "ph"))
            {
                codes.Add("f");
                i++;
                continue;
            }

            if (Match(word, i, "wh"))
            {
                codes.Add("w");
                i++;
                continue;
            }

            if (Match(word, i, "ck"))
            {
                codes.Add("k");
                i++;
                continue;
            }

            if (Match(word, i, "ng"))
            {
                codes.Add("ŋ");
                i++;
                continue;
            }

            if (Match(word, i, "qu"))
            {
                codes.Add("k");
                codes.Add("w");
                i++;
                continue;
            }

            if (Match(word, i, "kn") && i == 0)
            {
                codes.Add("n");
                i++;
                continue;
            }

            if (Match(word, i, "wr") && i == 0)
            {
                codes.Add("r");
                i++;
                continue;
            }

            if (Match(word, i, "mb") && i == word.Length - 2)
            {
                codes.Add("m");
                i++;
                continue;
            }

            if (Match(word, i, "dg"))
            {
                codes.Add("dʒ");
                i++;
                continue;
            }

            if (Match(word, i, "ee"))
            {
                codes.Add("i");
                i++;
                continue;
            }

            if (Match(word, i, "ea"))
            {
                codes.Add("i");
                i++;
                continue;
            }

            if (Match(word, i, "oo"))
            {
                codes.Add("u");
                i++;
                continue;
            }

            if (Match(word, i, "ou"))
            {
                codes.Add("aʊ");
                i++;
                continue;
            }

            if (Match(word, i, "ow"))
            {
                codes.Add(i == word.Length - 2 ? "oʊ" : "aʊ");
                i++;
                continue;
            }

            if (Match(word, i, "oi") || Match(word, i, "oy"))
            {
                codes.Add("ɔɪ");
                i++;
                continue;
            }

            if (Match(word, i, "ai") || Match(word, i, "ay"))
            {
                codes.Add("eɪ");
                i++;
                continue;
            }

            if (Match(word, i, "ei") || Match(word, i, "ey"))
            {
                codes.Add("eɪ");
                i++;
                continue;
            }

            if (Match(word, i, "ie"))
            {
                codes.Add("i");
                i++;
                continue;
            }

            if (Match(word, i, "ue"))
            {
                codes.Add("u");
                i++;
                continue;
            }

            if (Match(word, i, "au") || Match(word, i, "aw"))
            {
                codes.Add("ɔ");
                i++;
                continue;
            }

            if (Match(word, i, "oa") || Match(word, i, "oe"))
            {
                codes.Add("oʊ");
                i++;
                continue;
            }

            if (Match(word, i, "ew") || Match(word, i, "eu") || Match(word, i, "ui"))
            {
                codes.Add("u");
                i++;
                continue;
            }

            if (Match(word, i, "gh"))
            {
                if (i == 0)
                {
                    codes.Add("ɡ");
                }

                i++;
                continue;
            }

            if (c == 'c')
            {
                codes.Add(next is 'e' or 'i' or 'y' ? "s" : "k");
                continue;
            }

            if (c == 'g')
            {
                codes.Add(next is 'e' or 'i' or 'y' ? "dʒ" : "ɡ");
                continue;
            }

            if (c == 's' && i > 0 && i < word.Length - 1 && IsVowel(word[i - 1]) && IsVowel(word[i + 1]))
            {
                codes.Add("z");
                continue;
            }

            if (c == 'y')
            {
                codes.Add(i == 0 ? "j" : "i");
                continue;
            }

            AddCode(codes, c);
        }

        return codes;
    }

    private static void AddCode(List<string> codes, char c)
    {
        if (c == 'x')
        {
            codes.Add("k");
            codes.Add("s");
            return;
        }

        if (SingleLetters.TryGetValue(c, out string? code))
        {
            codes.Add(code);
        }
    }

    private static int StressIndex(IReadOnlyList<string> codes, string word)
    {
        var vowels = new List<int>();
        for (int i = 0; i < codes.Count; i++)
        {
            if (PhonemeSet.TryGet(codes[i], out Phoneme phoneme) && phoneme.IsVowel)
            {
                vowels.Add(i);
            }
        }

        if (vowels.Count == 0)
        {
            return -1;
        }

        if (vowels.Count == 1)
        {
            return vowels[0];
        }

        bool suffixStressed = word.EndsWith("tion", StringComparison.Ordinal)
            || word.EndsWith("sion", StringComparison.Ordinal)
            || word.EndsWith("ity", StringComparison.Ordinal)
            || word.EndsWith("ic", StringComparison.Ordinal)
            || word.EndsWith("ical", StringComparison.Ordinal)
            || word.EndsWith("ial", StringComparison.Ordinal)
            || word.EndsWith("ious", StringComparison.Ordinal)
            || word.EndsWith("ify", StringComparison.Ordinal);

        if (suffixStressed)
        {
            return vowels[Math.Max(0, vowels.Count - 2)];
        }

        return vowels.Count >= 3 ? vowels[1] : vowels[0];
    }

    private static void AddCodes(List<PhonemeToken> tokens, IReadOnlyList<string> codes, int stressIndex)
    {
        for (int i = 0; i < codes.Count; i++)
        {
            if (!PhonemeSet.TryGet(codes[i], out Phoneme phoneme))
            {
                continue;
            }

            int stress = i == stressIndex ? 1 : 0;
            tokens.Add(new PhonemeToken(phoneme, 1f, stress));
        }
    }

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

    private static void LengthenLastVowel(List<string> codes)
    {
        for (int i = codes.Count - 1; i >= 0; i--)
        {
            string code = codes[i];
            if (!PhonemeSet.TryGet(code, out Phoneme phoneme) || !phoneme.IsVowel)
            {
                continue;
            }

            codes[i] = code switch
            {
                "æ" => "eɪ",
                "ɛ" => "i",
                "ɪ" => "aɪ",
                "ɑ" => "oʊ",
                "ʌ" => "u",
                "ɔ" => "oʊ",
                "ʊ" => "u",
                _ => code,
            };
            return;
        }
    }

    private static bool Match(string word, int index, string pattern)
        => index + pattern.Length <= word.Length
            && string.CompareOrdinal(word, index, pattern, 0, pattern.Length) == 0;

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u';

    private static bool IsConsonant(char c) => c >= 'a' && c <= 'z' && !IsVowel(c);
}