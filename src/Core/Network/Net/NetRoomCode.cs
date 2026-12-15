using System;
using System.Text;

namespace DarkSpace.Core.Network.Net;

/// <summary>
/// Нормализация кода комнаты с поддержкой раскладки клавиатуры (ЙЦУКЕН → QWERTY).
/// </summary>
/// <remarks>
/// <para>
/// Игрок может вводить код комнаты, не переключив раскладку: латинские буквы на русской
/// раскладке превращаются в кириллицу (например, <c>FECXJ7</c> → <c>АУСЧО7</c>). Раньше
/// такой код доходил до мастера «как есть» и получал <c>room_not_found</c>. Нормализатор
/// переводит буквы ЙЦУКЕН в физические клавиши QWERTY, убирает разделители/пробелы и
/// приводит результат к верхнему регистру.
/// </para>
/// <para>
/// Алфавит кода — тот же, что у мастера: <c>ABCDEFGHJKLMNPQRSTUVWXYZ23456789</c>
/// (без I, O, 0, 1). В отличие от серверного строгого нормализатора, этот метод не бросает
/// ошибку на лишних символах: он оставляет только допустимые символы алфавита, чтобы UI мог
/// показать понятную ошибку длины/формата.
/// </para>
/// </remarks>
public static class NetRoomCode
{
    /// <summary>Алфавит кодов комнат (32 символа без I, O, 0, 1).</summary>
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>Длина кода комнаты.</summary>
    public const int Length = 6;

    /// <summary>
    /// Нормализует код комнаты: раскладка ЙЦУКЕН → QWERTY, верхний регистр, только символы
    /// <see cref="Alphabet"/>.
    /// </summary>
    /// <param name="raw">Сырой код из поля ввода или URL.</param>
    /// <returns>Нормализованная строка (может быть пустой или короче 6 символов).</returns>
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Length);
        foreach (char ch in raw)
        {
            char mapped = MapChar(ch);
            if (mapped == '\0')
            {
                continue;
            }

            char upper = char.ToUpperInvariant(mapped);
            if (Alphabet.IndexOf(upper) >= 0)
            {
                builder.Append(upper);
            }
        }

        return builder.ToString();
    }

    /// <summary>Проверяет, что строка является полным корректным кодом комнаты (6 символов алфавита).</summary>
    /// <param name="code">Код после <see cref="Normalize"/>.</param>
    /// <returns><see langword="true"/> для кода длины 6 из допустимых символов.</returns>
    public static bool IsValid(string? code)
        => !string.IsNullOrEmpty(code) && code.Length == Length && AllAlphabet(code);

    private static bool AllAlphabet(string code)
    {
        for (int i = 0; i < code.Length; i++)
        {
            if (Alphabet.IndexOf(code[i]) < 0)
            {
                return false;
            }
        }

        return true;
    }

    private static char MapChar(char ch)
    {
        // Разделители и пробелы (в т.ч. неразрывный пробел) отбрасываются.
        if (char.IsWhiteSpace(ch) || ch is '-' or '_' or '.' or ',')
        {
            return '\0';
        }

        // Буквы русского диапазона: физическая раскладка ЙЦУКЕН → QWERTY.
        char upper = char.ToUpperInvariant(ch);
        if (upper is >= 'А' and <= 'Я' or 'Ё')
        {
            return MapRussianLayout(upper);
        }

        // Латиница и цифры: оставляем только буквы/цифры (остальное отбрасываем).
        return char.IsLetterOrDigit(ch) ? ch : '\0';
    }

    private static char MapRussianLayout(char upper) => upper switch
    {
        'Й' => 'Q',
        'Ц' => 'W',
        'У' => 'E',
        'К' => 'R',
        'Е' => 'T',
        'Н' => 'Y',
        'Г' => 'U',
        'Ш' => 'I',
        'Щ' => 'O',
        'З' => 'P',
        'Х' => '[',
        'Ъ' => ']',
        'Ф' => 'A',
        'Ы' => 'S',
        'В' => 'D',
        'А' => 'F',
        'П' => 'G',
        'Р' => 'H',
        'О' => 'J',
        'Л' => 'K',
        'Д' => 'L',
        'Ж' => ';',
        'Э' => '\'',
        'Я' => 'Z',
        'Ч' => 'X',
        'С' => 'C',
        'М' => 'V',
        'И' => 'B',
        'Т' => 'N',
        'Ь' => 'M',
        'Б' => ',',
        'Ю' => '.',
        'Ё' => '`',
        _ => '\0',
    };
}
