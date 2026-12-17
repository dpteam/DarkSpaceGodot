using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Один токен фонемной строки: фонема, ударение и коэффициент долготы.</summary>
public readonly struct PhonemeToken
{
    /// <summary>Создаёт токен.</summary>
    /// <param name="phoneme">Фонема (не <see langword="null"/>).</param>
    /// <param name="lengthFactor">Коэффициент длительности (1 — базовая).</param>
    /// <param name="stress">Ударение: 0 — нет, 1 — основное, 2 — побочное.</param>
    public PhonemeToken(Phoneme phoneme, float lengthFactor = 1f, int stress = 0)
    {
        Phoneme = phoneme ?? throw new ArgumentNullException(nameof(phoneme));
        LengthFactor = float.IsFinite(lengthFactor) && lengthFactor > 0f ? lengthFactor : 1f;
        Stress = stress is 1 or 2 ? stress : 0;
    }

    /// <summary>Фонема токена.</summary>
    public Phoneme Phoneme { get; }

    /// <summary>Коэффициент длительности (1 — базовая).</summary>
    public float LengthFactor { get; }

    /// <summary>Ударение: 0 — нет, 1 — основное, 2 — побочное.</summary>
    public int Stress { get; }

    /// <summary>Пауза.</summary>
    public bool IsPause => Phoneme.IsPause;

    /// <summary>Возвращает копию с другим ударением.</summary>
    /// <param name="stress">Новое ударение 0/1/2.</param>
    public PhonemeToken WithStress(int stress) => new(Phoneme, LengthFactor, stress);

    /// <summary>Возвращает копию с другим коэффициентом длительности.</summary>
    /// <param name="lengthFactor">Новый коэффициент.</param>
    public PhonemeToken WithLength(float lengthFactor) => new(Phoneme, lengthFactor, Stress);
}

/// <summary>Результат разбора фонемной строки.</summary>
public sealed class PhonemeParseResult
{
    /// <summary>Создаёт результат разбора.</summary>
    /// <param name="tokens">Токены в порядке произнесения.</param>
    /// <param name="errors">Ошибки (неизвестные коды) в строгом режиме.</param>
    public PhonemeParseResult(IReadOnlyList<PhonemeToken> tokens, IReadOnlyList<string> errors)
    {
        Tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        Errors = errors ?? throw new ArgumentNullException(nameof(errors));
    }

    /// <summary>Токены в порядке произнесения.</summary>
    public IReadOnlyList<PhonemeToken> Tokens { get; }

    /// <summary>Ошибки разбора (неизвестные коды в строгом режиме).</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Разбор без ошибок.</summary>
    public bool Success => Errors.Count == 0;

    /// <summary>Строка не содержит ни одной фонемы.</summary>
    public bool IsEmpty => Tokens.Count == 0;
}

/// <summary>
/// Парсер фонемных строк: пробелы, ударения (<c>ˈ</c>, <c>ˌ</c>, цифры), долгота (<c>ː</c>, <c>:</c>),
/// палатализация (<c>ʲ</c>, апостроф) и паузы (<c>, . ! ? | ||</c>).
/// </summary>
/// <remarks>
/// Неизвестный код в нестрогом режиме пропускается, чтобы процедурный текст не ломал озвучку;
/// в строгом режиме он попадает в <see cref="PhonemeParseResult.Errors"/>. Разбор полностью
/// детерминирован и не зависит от культуры.
/// </remarks>
public static class PhonemeString
{
    private const char PrimaryStress = 'ˈ';
    private const char SecondaryStress = 'ˌ';
    private const char CombiningAcute = '\u0301';
    private const char LengthMark = 'ː';
    private const char SoftMark = 'ʲ';

    /// <summary>Разбирает фонемную строку.</summary>
    /// <param name="text">Строка фонем (например, <c>h ɛ ˈl oʊ</c>).</param>
    /// <param name="strict">Записывать ли неизвестные коды в ошибки.</param>
    /// <returns>Результат разбора; для <see langword="null"/> — пустой успешный результат.</returns>
    public static PhonemeParseResult Parse(string? text, bool strict = false)
    {
        var tokens = new List<PhonemeToken>();
        var errors = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            return new PhonemeParseResult(tokens, errors);
        }

        int pendingStress = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if (char.IsWhiteSpace(c))
            {
                // В фонемной строке пробел — разделитель символов, а не пауза:
                // паузы задаются явно через «_», «,», «.» или «|».
                continue;
            }

            if (c == PrimaryStress)
            {
                pendingStress = 1;
                continue;
            }

            if (c == SecondaryStress)
            {
                pendingStress = 2;
                continue;
            }

            if (c == CombiningAcute)
            {
                StressLast(tokens, 1);
                continue;
            }

            if (c is '1' or '2' or '0')
            {
                pendingStress = c - '0';
                continue;
            }

            if (c is LengthMark or ':')
            {
                LengthenLast(tokens);
                continue;
            }

            if (c is '\'' or SoftMark)
            {
                SoftenLast(tokens);
                continue;
            }

            if (c is '|')
            {
                bool doubled = i + 1 < text.Length && text[i + 1] == '|';
                if (doubled)
                {
                    i++;
                }

                AddPause(tokens, doubled
                    ? new PhonemeToken(PhonemeSet.LongPause, 2f)
                    : new PhonemeToken(PhonemeSet.LongPause));
                continue;
            }

            if (c is '.' or '!' or '?')
            {
                AddPause(tokens, PhonemeSet.SentencePause);
                continue;
            }

            if (c is ',' or ';')
            {
                AddPause(tokens, PhonemeSet.ShortPause);
                continue;
            }

            if (c is '-' or '—' or '/')
            {
                AddPause(tokens, PhonemeSet.WordGap);
                continue;
            }

            if (TryMatch(text, i, out Phoneme? phoneme, out int consumed))
            {
                int stress = phoneme!.IsVowel ? pendingStress : 0;
                tokens.Add(new PhonemeToken(phoneme, 1f, stress));
                if (phoneme.IsVowel)
                {
                    pendingStress = 0;
                }

                i += consumed - 1;
                continue;
            }

            if (strict)
            {
                errors.Add($"Неизвестный код «{c}» в позиции {i}.");
            }
        }

        if (pendingStress != 0)
        {
            StressLast(tokens, pendingStress);
        }

        return new PhonemeParseResult(tokens, errors);
    }

    /// <summary>Сериализует токены обратно в компактную фонемную строку.</summary>
    /// <param name="tokens">Токены.</param>
    public static string Format(IReadOnlyList<PhonemeToken>? tokens)
    {
        if (tokens is null || tokens.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (PhonemeToken token in tokens)
        {
            string code = token.Phoneme.Code;
            if (token.Phoneme.IsPause)
            {
                if (code == PhonemeSet.WordGap.Code)
                {
                    AppendSeparator(builder, ' ');
                }
                else if (code == PhonemeSet.ShortPause.Code)
                {
                    AppendSeparator(builder, ',');
                }
                else if (code == PhonemeSet.SentencePause.Code)
                {
                    AppendSeparator(builder, '.');
                }
                else
                {
                    AppendSeparator(builder, '|');
                }

                continue;
            }

            if (builder.Length > 0 && builder[^1] != ' ' && builder[^1] != ',' && builder[^1] != '.'
                && builder[^1] != '|')
            {
                builder.Append(' ');
            }

            if (token.Stress == 1)
            {
                builder.Append(PrimaryStress);
            }
            else if (token.Stress == 2)
            {
                builder.Append(SecondaryStress);
            }

            builder.Append(code);
            if (token.LengthFactor > 1.5f)
            {
                builder.Append(LengthMark);
            }
        }

        return builder.ToString().TrimEnd();
    }

    private static void AppendSeparator(StringBuilder builder, char separator)
    {
        if (builder.Length == 0)
        {
            return;
        }

        char last = builder[^1];
        if (separator == ' ')
        {
            if (last != ' ' && last != ',' && last != '.' && last != '|')
            {
                builder.Append(' ');
            }

            return;
        }

        if (last is ' ' or ',' or '.' or '|')
        {
            builder[^1] = separator;
        }
        else
        {
            builder.Append(separator);
        }
    }

    private static bool TryMatch(string text, int index, out Phoneme? phoneme, out int consumed)
    {
        for (int length = 3; length >= 1; length--)
        {
            if (index + length > text.Length)
            {
                continue;
            }

            string candidate = text.Substring(index, length);
            if (PhonemeSet.TryGet(candidate, out phoneme))
            {
                consumed = length;
                return true;
            }
        }

        phoneme = null;
        consumed = 0;
        return false;
    }

    private static void AddPause(List<PhonemeToken> tokens, Phoneme pause)
        => AddPause(tokens, new PhonemeToken(pause));

    private static void AddPause(List<PhonemeToken> tokens, PhonemeToken pause)
    {
        if (tokens.Count > 0 && tokens[^1].IsPause)
        {
            PhonemeToken last = tokens[^1];
            if (last.Phoneme.IsPause && last.Phoneme.BaseDurationSeconds <= pause.Phoneme.BaseDurationSeconds)
            {
                tokens[^1] = pause;
            }

            return;
        }

        tokens.Add(pause);
    }

    private static void StressLast(List<PhonemeToken> tokens, int stress)
    {
        for (int i = tokens.Count - 1; i >= 0; i--)
        {
            if (!tokens[i].Phoneme.IsVowel)
            {
                continue;
            }

            tokens[i] = tokens[i].WithStress(stress);
            return;
        }

        if (tokens.Count > 0)
        {
            tokens[^1] = tokens[^1].WithStress(stress);
        }
    }

    private static void LengthenLast(List<PhonemeToken> tokens)
    {
        if (tokens.Count == 0 || tokens[^1].Phoneme.IsPause)
        {
            return;
        }

        tokens[^1] = tokens[^1].WithLength(tokens[^1].LengthFactor * 2f);
    }

    private static void SoftenLast(List<PhonemeToken> tokens)
    {
        if (tokens.Count == 0)
        {
            return;
        }

        Phoneme last = tokens[^1].Phoneme;
        if (last.IsPause || last.IsVowel || last.Soft)
        {
            return;
        }

        Phoneme soft = last.WithSoft();
        if (PhonemeSet.TryGet(soft.Code, out Phoneme registered))
        {
            soft = registered;
        }

        tokens[^1] = new PhonemeToken(soft, tokens[^1].LengthFactor, tokens[^1].Stress);
    }
}