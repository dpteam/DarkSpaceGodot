using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Детерминированное «инопланетное» начертание текста для режима оригинала: кириллица
/// заменяется читаемыми латинскими графемами, выбранными по сиду статьи и языку издания.
/// </summary>
/// <remarks>
/// <para>
/// Это не перевод и не случайный шум: одна и та же строка с тем же сидом и языком всегда даёт
/// одинаковый результат, а разные издания видят один заголовок по-разному. Границы слов,
/// цифры и пунктуация сохраняются, поэтому строка остаётся пригодной для TTS и поиска.
/// </para>
/// <para>
/// Внешние ассеты, шрифты и глифы не используются: только ASCII-графемы, которые рисует
/// штатный шрифт Godot. Генератор не зависит от системных часов, ГПСЧ, строковых хешей
/// платформы и текущей культуры.
/// </para>
/// </remarks>
public static class MediaReaderAlienText
{
    /// <summary>Максимальная длина начертания, символы.</summary>
    public const int MaxRenderedLength = 160;

    private static readonly IReadOnlyDictionary<char, string[]> Variants = BuildVariants();

    /// <summary>Строит инопланетное начертание строки.</summary>
    /// <param name="text">Исходный текст (может быть <see langword="null"/>).</param>
    /// <param name="seed">Сид статьи или издания.</param>
    /// <param name="language">Язык издания, задающий фонетический оттенок.</param>
    /// <returns>Строка из ASCII-графем длиной не более <see cref="MaxRenderedLength"/>.</returns>
    public static string Render(string? text, ulong seed, MediaLanguage language)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length + 8);
        bool startOfWord = true;
        bool truncated = false;
        int position = 0;
        foreach (char symbol in text)
        {
            if (char.IsWhiteSpace(symbol))
            {
                if (builder.Length > 0 && builder[^1] != ' ')
                {
                    builder.Append(' ');
                }

                startOfWord = true;
                position++;
                continue;
            }

            // Заглавные кириллические буквы ищутся по строчному ключу: иначе первый символ
            // каждого слова оставался кириллическим и «инопланетное» начертание смешивало алфавиты.
            char key = char.ToLowerInvariant(symbol);
            if (Variants.TryGetValue(key, out string[]? variants))
            {
                ulong hash = MediaSeeds.Mix(
                    seed
                    ^ ((ulong)(uint)position * 0x9E37_79B9_7F4A_7C15UL)
                    ^ (ulong)key
                    ^ ((ulong)(uint)language << 48));
                string token = variants[MediaSeeds.Range(hash, 0, variants.Length)];
                builder.Append(startOfWord ? char.ToUpperInvariant(token[0]) + token[1..] : token);
                startOfWord = false;
            }
            else
            {
                builder.Append(symbol);
                startOfWord = symbol is '—' or '«' or '(' or ':' or '!' or '?' or '.';
            }

            position++;
            if (builder.Length >= MaxRenderedLength)
            {
                truncated = true;
                break;
            }
        }

        string rendered = builder.ToString().TrimEnd();
        if (truncated)
        {
            int keep = Math.Min(rendered.Length, MaxRenderedLength - 1);
            rendered = rendered[..keep].TrimEnd() + "…";
        }

        return rendered;
    }

    /// <summary>Подпись языка оригинала: «Код Синдиката».</summary>
    /// <param name="language">Язык.</param>
    public static string LanguageLabel(MediaLanguage language) => MediaText.LanguageLabel(language);

    private static IReadOnlyDictionary<char, string[]> BuildVariants()
    {
        return new Dictionary<char, string[]>
        {
            ['а'] = new[] { "a", "ae", "aa" },
            ['б'] = new[] { "b", "bh", "v" },
            ['в'] = new[] { "v", "w", "vv" },
            ['г'] = new[] { "g", "gh", "kh" },
            ['д'] = new[] { "d", "dh", "dd" },
            ['е'] = new[] { "e", "ye", "ei" },
            ['ё'] = new[] { "yo", "io" },
            ['ж'] = new[] { "zh", "jh" },
            ['з'] = new[] { "z", "zz", "dz" },
            ['и'] = new[] { "i", "y", "ii" },
            ['й'] = new[] { "y", "i'", "j" },
            ['к'] = new[] { "k", "q", "kh" },
            ['л'] = new[] { "l", "ll", "lh" },
            ['м'] = new[] { "m", "mm" },
            ['н'] = new[] { "n", "nn", "ng" },
            ['о'] = new[] { "o", "ao", "oo" },
            ['п'] = new[] { "p", "ph" },
            ['р'] = new[] { "r", "rr", "rh" },
            ['с'] = new[] { "s", "ss", "sh" },
            ['т'] = new[] { "t", "th", "tt" },
            ['у'] = new[] { "u", "ou", "uu" },
            ['ф'] = new[] { "f", "ph", "ff" },
            ['х'] = new[] { "kh", "h", "x" },
            ['ц'] = new[] { "ts", "c" },
            ['ч'] = new[] { "ch", "tc" },
            ['ш'] = new[] { "sh", "x", "ssh" },
            ['щ'] = new[] { "shch", "sht" },
            ['ъ'] = new[] { "'", "`" },
            ['ы'] = new[] { "y", "ei", "yy" },
            ['ь'] = new[] { "'", "j" },
            ['э'] = new[] { "e", "eh" },
            ['ю'] = new[] { "yu", "iu" },
            ['я'] = new[] { "ya", "ia" },
        };
    }
}
