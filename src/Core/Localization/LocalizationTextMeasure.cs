using System;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Детерминированная оценка ширины строки в пикселях без Godot-шрифта.
/// </summary>
/// <remarks>
/// Ширина каждого Unicode-скаляра задана в тысячных долях em (milli-em) по классам
/// символов: узкие (<c>i l . ,</c>), пробел, цифры, широкие (<c>M W Ж Ш</c>) и обычные.
/// Комбинирующие диакритические знаки и управляющие символы имеют нулевую ширину.
/// Это консервативная модель для проверки вёрстки 640×480 в ядре и unit-тестах;
/// UI-слой может использовать её для предварительной раскладки до отрисовки.
/// </remarks>
public static class LocalizationTextMeasure
{
    /// <summary>Минимально допустимый кегль.</summary>
    public const int MinFontSize = 1;

    /// <summary>Максимально допустимый кегль.</summary>
    public const int MaxFontSize = 128;

    private const int MilliEmSpace = 520;
    private const int MilliEmDigit = 560;
    private const int MilliEmNarrow = 330;
    private const int MilliEmDefault = 600;
    private const int MilliEmWide = 900;
    private const int MilliEmBracket = 380;
    private const int MilliEmHyphen = 380;
    private const int MilliEmSlash = 420;
    private const int MilliEmGuillemet = 500;
    private const int MilliEmNumberSign = 720;
    private const int MilliEmEnDash = 560;
    private const int MilliEmEmDash = 900;
    private const int MilliEmEllipsis = 780;
    private const int MilliEmCyrillic = 620;
    private const int MilliEmCyrillicWide = 860;

    /// <summary>Возвращает ширину строки в milli-em (целое число, детерминировано).</summary>
    /// <param name="text">Строка.</param>
    /// <returns>Суммарная ширина в тысячных долях em.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> равен <see langword="null"/>.</exception>
    public static int MeasureWidthMilliEm(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int total = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            total += GetRuneMilliEm(rune);
        }

        return total;
    }

    /// <summary>Возвращает ширину строки в пикселях для заданного кегля.</summary>
    /// <param name="text">Строка.</param>
    /// <param name="fontSize">Кегль в пикселях (1–128).</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fontSize"/> вне диапазона.</exception>
    public static float MeasureWidth(string text, int fontSize)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (fontSize < MinFontSize || fontSize > MaxFontSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fontSize),
                fontSize,
                $"Font size must be between {MinFontSize} and {MaxFontSize}.");
        }

        return MilliEmToPixels(MeasureWidthMilliEm(text), fontSize);
    }

    /// <summary>Возвращает ширину одного Unicode-скаляра в milli-em.</summary>
    /// <param name="rune">Символ.</param>
    public static int GetRuneMilliEm(Rune rune)
    {
        int value = rune.Value;
        if (Rune.IsControl(rune))
        {
            return 0;
        }

        UnicodeCategory category = Rune.GetUnicodeCategory(rune);
        if (category is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.EnclosingMark
            or UnicodeCategory.Format)
        {
            return 0;
        }

        if (value == 0x00A0 || value == ' ')
        {
            return MilliEmSpace;
        }

        if (value >= '0' && value <= '9')
        {
            return MilliEmDigit;
        }

        switch (value)
        {
            case 'i':
            case 'l':
            case 'I':
            case 'j':
            case '!':
            case ',':
            case '.':
            case ':':
            case ';':
            case '\'':
            case '|':
                return MilliEmNarrow;
            case 'm':
            case 'w':
            case 'M':
            case 'W':
            case '@':
            case '%':
                return MilliEmWide;
            case '(':
            case ')':
            case '[':
            case ']':
                return MilliEmBracket;
            case '-':
                return MilliEmHyphen;
            case '/':
                return MilliEmSlash;
            case '«':
            case '»':
                return MilliEmGuillemet;
            case '№':
                return MilliEmNumberSign;
            case '–':
                return MilliEmEnDash;
            case '—':
                return MilliEmEmDash;
            case '…':
                return MilliEmEllipsis;
        }

        if (value >= 0x0400 && value <= 0x04FF)
        {
            return IsWideCyrillic(value) ? MilliEmCyrillicWide : MilliEmCyrillic;
        }

        return MilliEmDefault;
    }

    /// <summary>Переводит ширину из milli-em в пиксели для кегля.</summary>
    /// <param name="milliEm">Ширина в тысячных долях em.</param>
    /// <param name="fontSize">Кегль в пикселях.</param>
    public static float MilliEmToPixels(int milliEm, int fontSize) => milliEm * fontSize / 1000f;

    private static bool IsWideCyrillic(int value)
        => value is 'Ж' or 'Ш' or 'Щ' or 'Ю' or 'ж' or 'ш' or 'щ' or 'ю' or 'М' or 'Ф' or 'м' or 'ф';
}
