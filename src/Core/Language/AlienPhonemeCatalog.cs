using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Language;

/// <summary>Фонема инопланетного языка: код для синтеза, транслитерация и артикуляционный класс.</summary>
/// <param name="Code">Стабильный код фонемы (ARPAbet-подобный, совместимый с будущим TTS).</param>
/// <param name="Roman">Однобуквенная транслитерация для письменного текста.</param>
/// <param name="Ipa">Символ МФА для документации и озвучки.</param>
/// <param name="Kind">Артикуляционный класс.</param>
/// <param name="IsVoiced">Звонкая ли фонема.</param>
/// <param name="IsLong">Долгий вариант гласного (для декодированных слов).</param>
public sealed record AlienPhoneme(
    string Code,
    string Roman,
    string Ipa,
    AlienPhonemeKind Kind,
    bool IsVoiced,
    bool IsLong = false)
{
    /// <summary>Является ли фонема гласным.</summary>
    public bool IsVowel => Kind == AlienPhonemeKind.Vowel;

    /// <summary>Возвращает долгий вариант гласного (для согласных — сам себя).</summary>
    public AlienPhoneme AsLong() => IsVowel && !IsLong ? this with { IsLong = true } : this;

    /// <summary>Возвращает краткий вариант фонемы.</summary>
    public AlienPhoneme AsShort() => IsLong ? this with { IsLong = false } : this;
}

/// <summary>
/// Мастер-каталог фонем: гласные и согласные с однобуквенной транслитерацией.
/// </summary>
/// <remarks>
/// Транслитерация намеренно однобуквенная и беспрефиксная, чтобы декодирование romanized-текста
/// было однозначным без словаря и без строковых хешей платформы. Долгота гласного на письме —
/// удвоение буквы (<c>aa</c>), при декодировании соседние одинаковые гласные сливаются в долгий.
/// </remarks>
public static class AlienPhonemeCatalog
{
    private static readonly AlienPhoneme[] VowelValue =
    {
        new("AA", "a", "ɑ", AlienPhonemeKind.Vowel, true),
        new("EH", "e", "ɛ", AlienPhonemeKind.Vowel, true),
        new("IH", "i", "ɪ", AlienPhonemeKind.Vowel, true),
        new("AO", "o", "ɔ", AlienPhonemeKind.Vowel, true),
        new("UH", "u", "ʊ", AlienPhonemeKind.Vowel, true),
        new("IY", "y", "i", AlienPhonemeKind.Vowel, true),
    };

    private static readonly AlienPhoneme[] ConsonantValue =
    {
        new("P", "p", "p", AlienPhonemeKind.Plosive, false),
        new("B", "b", "b", AlienPhonemeKind.Plosive, true),
        new("T", "t", "t", AlienPhonemeKind.Plosive, false),
        new("D", "d", "d", AlienPhonemeKind.Plosive, true),
        new("K", "k", "k", AlienPhonemeKind.Plosive, false),
        new("G", "g", "ɡ", AlienPhonemeKind.Plosive, true),
        new("M", "m", "m", AlienPhonemeKind.Nasal, true),
        new("N", "n", "n", AlienPhonemeKind.Nasal, true),
        new("NG", "w", "ŋ", AlienPhonemeKind.Nasal, true),
        new("L", "l", "l", AlienPhonemeKind.Liquid, true),
        new("R", "r", "ɾ", AlienPhonemeKind.Liquid, true),
        new("S", "s", "s", AlienPhonemeKind.Fricative, false),
        new("Z", "z", "z", AlienPhonemeKind.Fricative, true),
        new("F", "f", "f", AlienPhonemeKind.Fricative, false),
        new("V", "v", "v", AlienPhonemeKind.Fricative, true),
        new("HH", "h", "h", AlienPhonemeKind.Fricative, false),
        new("SH", "x", "ʃ", AlienPhonemeKind.Fricative, false),
        new("CH", "c", "tʃ", AlienPhonemeKind.Affricate, false),
        new("JH", "j", "dʒ", AlienPhonemeKind.Affricate, true),
        new("Q", "q", "ʘ", AlienPhonemeKind.Click, false),
    };

    private static readonly IReadOnlyList<AlienPhoneme> AllValue = BuildAll();
    private static readonly IReadOnlyList<AlienPhoneme> VowelsValue = Array.AsReadOnly(VowelValue);
    private static readonly IReadOnlyList<AlienPhoneme> ConsonantsValue = Array.AsReadOnly(ConsonantValue);
    private static readonly IReadOnlyDictionary<string, AlienPhoneme> ByCodeValue = BuildByCode();
    private static readonly IReadOnlyDictionary<char, AlienPhoneme> ByRomanValue = BuildByRoman();

    /// <summary>Все гласные мастера (6).</summary>
    public static IReadOnlyList<AlienPhoneme> Vowels => VowelsValue;

    /// <summary>Все согласные мастера (20).</summary>
    public static IReadOnlyList<AlienPhoneme> Consonants => ConsonantsValue;

    /// <summary>Все фонемы мастера.</summary>
    public static IReadOnlyList<AlienPhoneme> All => AllValue;

    /// <summary>Индекс фонем по коду (ordinal).</summary>
    public static IReadOnlyDictionary<string, AlienPhoneme> ByCode => ByCodeValue;

    /// <summary>Индекс фонем по однобуквенной транслитерации.</summary>
    public static IReadOnlyDictionary<char, AlienPhoneme> ByRoman => ByRomanValue;

    /// <summary>Возвращает фонему по коду.</summary>
    /// <param name="code">Код фонемы.</param>
    /// <returns>Фонема или <see langword="null"/>, если код неизвестен.</returns>
    public static AlienPhoneme? Find(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        return ByCodeValue.TryGetValue(code, out AlienPhoneme? phoneme) ? phoneme : null;
    }

    /// <summary>Возвращает фонему по транслитерации.</summary>
    /// <param name="roman">Однобуквенная транслитерация.</param>
    /// <returns>Фонема или <see langword="null"/>, если символ неизвестен.</returns>
    public static AlienPhoneme? FindByRoman(char roman)
        => ByRomanValue.TryGetValue(roman, out AlienPhoneme? phoneme) ? phoneme : null;

    private static IReadOnlyList<AlienPhoneme> BuildAll()
    {
        var all = new List<AlienPhoneme>(VowelValue.Length + ConsonantValue.Length);
        all.AddRange(VowelValue);
        all.AddRange(ConsonantValue);
        return all.AsReadOnly();
    }

    private static IReadOnlyDictionary<string, AlienPhoneme> BuildByCode()
    {
        var map = new Dictionary<string, AlienPhoneme>(StringComparer.Ordinal);
        foreach (AlienPhoneme phoneme in AllValue)
        {
            map[phoneme.Code] = phoneme;
        }

        return map;
    }

    private static IReadOnlyDictionary<char, AlienPhoneme> BuildByRoman()
    {
        var map = new Dictionary<char, AlienPhoneme>();
        foreach (AlienPhoneme phoneme in AllValue)
        {
            if (phoneme.Roman.Length == 1)
            {
                map[phoneme.Roman[0]] = phoneme;
            }
        }

        return map;
    }
}