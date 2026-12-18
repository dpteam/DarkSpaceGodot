using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>
/// Разворачивает числа в слова перед фонетизацией процедурного TTS.
/// </summary>
/// <remarks>
/// Транслитераторы русского и английского текста работают только с буквами, поэтому цифры
/// раньше молча пропускались (например, «1000 кредитов» звучало как «кредитов»). Здесь числа
/// заменяются детерминированными словами выбранного языка; исходный текст субтитров не меняется.
/// Поддержаны целые числа до триллионов включительно, ведущие нули (читаются по цифрам),
/// разделители разрядов («1 234 567» в RU, «1,234,567» в EN) и простые десятичные дроби через
/// точку/запятую. Числа вне таблицы разрядов (≥ 10^15) читаются по одной цифре, а не пропадают.
/// Минус перед числом произносится словом («минус»/«minus»), дефис между словами остаётся паузой.
/// Никаких часов, Random или культуры ОС: только явные таблицы слов.
/// </remarks>
public static class TtsNumberText
{
    private static readonly string[] RussianUnitsMasculine =
    {
        "ноль", "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять",
    };

    private static readonly string[] RussianUnitsFeminine =
    {
        "ноль", "одна", "две", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять",
    };

    private static readonly string[] RussianTeens =
    {
        "десять", "одиннадцать", "двенадцать", "тринадцать", "четырнадцать", "пятнадцать",
        "шестнадцать", "семнадцать", "восемнадцать", "девятнадцать",
    };

    private static readonly string[] RussianTens =
    {
        string.Empty, string.Empty, "двадцать", "тридцать", "сорок", "пятьдесят",
        "шестьдесят", "семьдесят", "восемьдесят", "девяносто",
    };

    private static readonly string[] RussianHundreds =
    {
        string.Empty, "сто", "двести", "триста", "четыреста", "пятьсот", "шестьсот",
        "семьсот", "восемьсот", "девятьсот",
    };

    private static readonly RussianScale[] RussianScales =
    {
        new(string.Empty, string.Empty, string.Empty),
        new("тысяча", "тысячи", "тысяч"),
        new("миллион", "миллиона", "миллионов"),
        new("миллиард", "миллиарда", "миллиардов"),
        new("триллион", "триллиона", "триллионов"),
    };

    private static readonly string[] EnglishUnits =
    {
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
        "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen",
        "seventeen", "eighteen", "nineteen",
    };

    private static readonly string[] EnglishTens =
    {
        string.Empty, string.Empty, "twenty", "thirty", "forty", "fifty", "sixty",
        "seventy", "eighty", "ninety",
    };

    private static readonly string[] EnglishScales =
    {
        string.Empty, "thousand", "million", "billion", "trillion",
    };

/// <summary>Длина старшей группы разрядов в отформатированном числе («1 234» → 1).</summary>
    private const int MaxLeadGroupDigits = 3;

    /// <summary>
    /// Максимум цифр, которые покрывают таблицы разрядов (5 групп по 3: единицы…триллионы).
    /// Числа длиннее читаются по цифрам, иначе старшие группы терялись бы молча.
    /// </summary>
    private const int MaxScaledDigits = 15;

    /// <summary>
    /// Максимальное число, раскладываемое по разрядам: 5 групп по 3 цифры (до триллионов).
    /// Большие значения читаются по одной цифре, чтобы не терять разряды молча.
    /// </summary>
    private const long MaxRankedValue = 999_999_999_999_999L;

    /// <summary>Заменяет цифровые последовательности словами выбранного языка.</summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="language">Язык фразы; <see cref="SpeechLanguage.PhonemeCodes"/> не обрабатывается.</param>
    /// <returns>Текст с числами в словах; если цифр нет — исходный текст.</returns>
    public static string Expand(string? text, SpeechLanguage language)
    {
        if (string.IsNullOrEmpty(text) || language == SpeechLanguage.PhonemeCodes)
        {
            return text ?? string.Empty;
        }

        bool hasDigit = false;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsAsciiDigit(text[i]))
            {
                hasDigit = true;
                break;
            }
        }

        if (!hasDigit)
        {
            return text;
        }

        bool russian = language == SpeechLanguage.Russian;
        var output = new StringBuilder(text.Length + 24);
        int index = 0;
        while (index < text.Length)
        {
            char current = text[index];

            // Минус перед числом произносим словом. Дефис между словами и диапазон «10-20»
            // (минус после цифры) остаются разделителем, иначе «10-20» звучало бы как вычитание.
            if (IsMinusSign(current)
                && index + 1 < text.Length
                && char.IsAsciiDigit(text[index + 1])
                && (index == 0 || !char.IsAsciiDigit(text[index - 1])))
            {
                if (output.Length > 0 && !char.IsWhiteSpace(output[^1]))
                {
                    output.Append(' ');
                }

                output.Append(russian ? "минус " : "minus ");
                index++;
                continue;
            }

            if (!char.IsAsciiDigit(current))
            {
                output.Append(current);
                index++;
                continue;
            }

            int start = index;
            while (index < text.Length && char.IsAsciiDigit(text[index]))
            {
                index++;
            }

            // Разделители разрядов отформатированного числа («1 234 567» в RU, «1,234,567» в EN)
            // склеиваются в одно целое: иначе TTS читает «1 234,5» как «один … двести тридцать
            // четыре точка пять», теряя порядок величины.
            string integerText = text[start..index];
            if (integerText.Length <= MaxLeadGroupDigits)
            {
                StringBuilder merged = new StringBuilder(integerText, text.Length - start);
                while (TryReadDigitGroup(text, index, russian, out int groupEnd))
                {
                    merged.Append(text, index + 1, 3);
                    index = groupEnd;
                }

                integerText = merged.ToString();
            }

            output.Append(SpellInteger(integerText, russian));

            // Простая дробь: «3.5» / «3,5» читается как «три точка пять» / «three point five».
            if (index + 1 < text.Length && IsDecimalSeparator(text[index], russian)
                && char.IsAsciiDigit(text[index + 1]))
            {
                int fractionStart = index + 1;
                index = fractionStart;
                while (index < text.Length && char.IsAsciiDigit(text[index]))
                {
                    index++;
                }

                string fraction = text[fractionStart..index];
                output.Append(russian ? " точка " : " point ");
                output.Append(SpellDigits(fraction, russian));
            }
        }

        return output.ToString();
    }

    /// <summary>Читает целое число словами.</summary>
    /// <param name="digits">Строка цифр (без знака).</param>
    /// <param name="russian"><see langword="true"/> — русские слова, иначе английские.</param>
    /// <returns>Число словами.</returns>
    public static string SpellInteger(string digits, bool russian)
    {
        if (string.IsNullOrEmpty(digits))
        {
            return russian ? RussianUnitsMasculine[0] : EnglishUnits[0];
        }

        // Ведущие нули (коды, идентификаторы, «007») читаются по одной цифре.
        if (digits.Length > 1 && digits[0] == '0')
        {
            return SpellDigits(digits, russian);
        }

if (digits.Length > MaxScaledDigits)
        {
            return SpellDigits(digits, russian);
        }

        if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out long value)
            || value < 0
            || value > MaxRankedValue)
        {
            return SpellDigits(digits, russian);
        }

        return russian ? SpellRussian(value) : SpellEnglish(value);
    }

/// <summary>Символ минуса: ASCII дефис-минус или типографский минус U+2212.</summary>
    private static bool IsMinusSign(char c) => c is '-' or '\u2212';

    /// <summary>
    /// Проверяет, что в позиции <paramref name="index"/> стоит разделитель разрядов
    /// и ровно три цифры после него (за ними уже не цифра).
    /// </summary>
    private static bool TryReadDigitGroup(string text, int index, bool russian, out int groupEnd)
    {
        groupEnd = index;
        if (index + 4 > text.Length || !IsGroupSeparator(text[index], russian))
        {
            return false;
        }

        if (!char.IsAsciiDigit(text[index + 1])
            || !char.IsAsciiDigit(text[index + 2])
            || !char.IsAsciiDigit(text[index + 3]))
        {
            return false;
        }

        int after = index + 4;
        if (after < text.Length && char.IsAsciiDigit(text[after]))
        {
            return false;
        }

        groupEnd = after;
        return true;
    }

    /// <summary>Разделитель разрядов языка: RU — пробелы (в том числе неразрывный), EN — запятая.</summary>
    private static bool IsGroupSeparator(char c, bool russian)
        => russian
            ? c is ' ' or '\u00A0' or '\u2009' or '\u202F'
            : c == ',';

    /// <summary>Разделитель дробной части языка: RU — запятая или точка, EN — точка или запятая.</summary>
    private static bool IsDecimalSeparator(char c, bool russian)
        => russian ? c is ',' or '.' : c is '.' or ',';

    /// <summary>Читает строку цифр по одной (для дробной части и ведущих нулей).</summary>
    /// <param name="digits">Строка цифр.</param>
    /// <param name="russian"><see langword="true"/> — русские слова.</param>
    /// <returns>Цифры словами через пробел.</returns>
    public static string SpellDigits(string digits, bool russian)
    {
        if (string.IsNullOrEmpty(digits))
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (char c in digits)
        {
            if (!char.IsAsciiDigit(c))
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            int digit = c - '0';
            builder.Append(russian ? RussianUnitsMasculine[digit] : EnglishUnits[digit]);
        }

        return builder.ToString();
    }

    private static string SpellRussian(long value)
    {
        if (value == 0)
        {
            return RussianUnitsMasculine[0];
        }

        var groups = new List<string>(5);
        int scale = 0;
        while (value > 0 && scale < RussianScales.Length)
        {
            int group = (int)(value % 1000);
            if (group != 0)
            {
                string words = SpellRussianGroup(group, scale == 1);
                RussianScale scaleWords = RussianScales[scale];
                string scaleWord = RussianPlural(group, scaleWords.One, scaleWords.Few, scaleWords.Many);
                groups.Add(scaleWord.Length > 0 ? words + " " + scaleWord : words);
            }

            value /= 1000;
            scale++;
        }

        groups.Reverse();
        return string.Join(' ', groups);
    }

    private static string SpellRussianGroup(int value, bool feminine)
    {
        var parts = new List<string>(3);
        int hundreds = value / 100;
        if (hundreds > 0)
        {
            parts.Add(RussianHundreds[hundreds]);
        }

        int remainder = value % 100;
        if (remainder >= 10 && remainder <= 19)
        {
            parts.Add(RussianTeens[remainder - 10]);
            return string.Join(' ', parts);
        }

        int tens = remainder / 10;
        if (tens > 0)
        {
            parts.Add(RussianTens[tens]);
        }

        int units = remainder % 10;
        if (units > 0)
        {
            parts.Add((feminine ? RussianUnitsFeminine : RussianUnitsMasculine)[units]);
        }

        return string.Join(' ', parts);
    }

    private static string SpellEnglish(long value)
    {
        if (value == 0)
        {
            return EnglishUnits[0];
        }

        var groups = new List<string>(5);
        int scale = 0;
        while (value > 0 && scale < EnglishScales.Length)
        {
            int group = (int)(value % 1000);
            if (group != 0)
            {
                string words = SpellEnglishGroup(group);
                string scaleWord = EnglishScales[scale];
                if (scaleWord.Length > 0)
                {
                    words += " " + scaleWord;
                }

                groups.Add(words);
            }

            value /= 1000;
            scale++;
        }

        groups.Reverse();
        return string.Join(' ', groups);
    }

    private static string SpellEnglishGroup(int value)
    {
        var parts = new List<string>(3);
        int hundreds = value / 100;
        if (hundreds > 0)
        {
            parts.Add(EnglishUnits[hundreds] + " hundred");
        }

        int remainder = value % 100;
        if (remainder >= 20)
        {
            int tens = remainder / 10;
            int units = remainder % 10;
            parts.Add(units == 0 ? EnglishTens[tens] : EnglishTens[tens] + " " + EnglishUnits[units]);
        }
        else if (remainder > 0)
        {
            parts.Add(EnglishUnits[remainder]);
        }

        return string.Join(' ', parts);
    }

    private static string RussianPlural(int value, string one, string few, string many)
    {
        if (one.Length == 0 && few.Length == 0 && many.Length == 0)
        {
            return string.Empty;
        }

        int mod100 = value % 100;
        if (mod100 >= 11 && mod100 <= 14)
        {
            return many;
        }

        return (value % 10) switch
        {
            1 => one,
            2 or 3 or 4 => few,
            _ => many,
        };
    }

    private readonly record struct RussianScale(string One, string Few, string Many);
}