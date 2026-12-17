using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>Слог слова: onset (согласные), nucleus (гласный), coda (согласные).</summary>
/// <param name="Onset">Согласные перед гласным.</param>
/// <param name="Nucleus">Гласный слога.</param>
/// <param name="Coda">Согласные после гласного.</param>
/// <param name="IsStressed">Ударный ли слог.</param>
public sealed record AlienSyllable(
    IReadOnlyList<AlienPhoneme> Onset,
    AlienPhoneme Nucleus,
    IReadOnlyList<AlienPhoneme> Coda,
    bool IsStressed)
{
    /// <summary>Слоговая форма в нотации C/V (например, <c>CVC</c>).</summary>
    public string Shape => new string('C', Onset.Count) + "V" + new string('C', Coda.Count);

    /// <summary>Романизированная запись слога.</summary>
    public string Romanized
    {
        get
        {
            var builder = new StringBuilder(Onset.Count + 2 + Coda.Count);
            foreach (AlienPhoneme phoneme in Onset)
            {
                builder.Append(phoneme.Roman);
            }

            builder.Append(Nucleus.Roman);
            if (Nucleus.IsLong)
            {
                builder.Append(Nucleus.Roman);
            }

            foreach (AlienPhoneme phoneme in Coda)
            {
                builder.Append(phoneme.Roman);
            }

            return builder.ToString();
        }
    }
}

/// <summary>
/// Фонология инопланетного языка: инвентарь, слоговые формы, кластеры, тон, ударение и долготы.
/// </summary>
/// <remarks>
/// Генерация детерминирована по сиду: одинаковый сид и архетип дают одинаковый инвентарь,
/// одинаковые кластеры и одинаковую просодию. Строки и хеши платформы не используются.
/// </remarks>
public sealed record AlienPhonology(
    IReadOnlyList<AlienPhoneme> Consonants,
    IReadOnlyList<AlienPhoneme> Vowels,
    IReadOnlyList<string> SyllableShapes,
    IReadOnlyList<string> AllowedClusters,
    AlienToneSystem Tones,
    AlienStressSystem Stress,
    bool HasVowelLength,
    int MinSyllables,
    int MaxSyllables,
    IReadOnlyDictionary<string, string> Romanization)
{
    /// <summary>Генерирует фонологию по сиду и архетипу расы.</summary>
    /// <param name="seed">Сид языка.</param>
    /// <param name="archetype">Архетип расы (влияет на инвентарь и просодию).</param>
    public static AlienPhonology Generate(ulong seed, RaceArchetype archetype = RaceArchetype.Human)
    {
        AlienArchetypeProfile profile = AlienLanguageCatalog.Profile(archetype);
        var random = new DeterministicRandom(SeedHelper.Combine(seed, "phonology"));

        IReadOnlyList<AlienPhoneme> consonants = PickConsonants(profile, random);
        IReadOnlyList<AlienPhoneme> vowels = PickVowels(profile, random);
        bool clustersAllowed = random.NextDouble() < profile.ClusterChance;
        IReadOnlyList<string> shapes = PickShapes(random, clustersAllowed);
        IReadOnlyList<string> clusters = clustersAllowed
            ? PickClusters(consonants, random)
            : Array.Empty<string>();
        AlienToneSystem tones = profile.Tones[random.NextInt(profile.Tones.Count)];
        AlienStressSystem stress = profile.Stresses[random.NextInt(profile.Stresses.Count)];
        bool vowelLength = random.NextDouble() < profile.VowelLengthChance;

        var romanization = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (AlienPhoneme phoneme in consonants)
        {
            romanization[phoneme.Code] = phoneme.Roman;
        }

        foreach (AlienPhoneme phoneme in vowels)
        {
            romanization[phoneme.Code] = phoneme.Roman;
        }

        var phonology = new AlienPhonology(
            consonants,
            vowels,
            shapes,
            clusters,
            tones,
            stress,
            vowelLength,
            profile.MinSyllables,
            profile.MaxSyllables,
            romanization);
        phonology.Validate();
        return phonology;
    }

    /// <summary>Проверяет инварианты фонологии.</summary>
    /// <exception cref="AlienLanguageException">Если фонология некорректна.</exception>
    public void Validate()
    {
        if (Consonants.Count == 0 || Vowels.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidPhonology,
                "Инвентарь согласных и гласных должен быть непустым.");
        }

        var consonantCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienPhoneme phoneme in Consonants)
        {
            if (phoneme.IsVowel || !consonantCodes.Add(phoneme.Code))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidPhonology,
                    $"Некорректный или повторный согласный: {phoneme.Code}.");
            }
        }

        var vowelCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienPhoneme phoneme in Vowels)
        {
            if (!phoneme.IsVowel || !vowelCodes.Add(phoneme.Code))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidPhonology,
                    $"Некорректный или повторный гласный: {phoneme.Code}.");
            }
        }

        foreach (string cluster in AllowedClusters)
        {
            if (cluster.Length != 2)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidPhonology,
                    $"Кластер должен состоять из двух согласных: «{cluster}».");
            }
        }

        if (SyllableShapes.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidPhonology,
                "Нужна хотя бы одна слоговая форма.");
        }

        foreach (string shape in SyllableShapes)
        {
            if (!IsShapeToken(shape) || !shape.Contains('V', StringComparison.Ordinal))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidPhonology,
                    $"Некорректная слоговая форма: «{shape}».");
            }
        }

        if (MinSyllables < 1 || MaxSyllables < MinSyllables || MaxSyllables > 6)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidPhonology,
                "Диапазон числа слогов должен быть в пределах 1…6.");
        }
    }

    /// <summary>Проверяет, что слово соответствует фонологии.</summary>
    /// <param name="word">Романизированное слово.</param>
    public bool IsValidWord(string? word)
    {
        if (string.IsNullOrEmpty(word))
        {
            return false;
        }

        if (!TryDecode(word, out IReadOnlyList<AlienPhoneme> phonemes))
        {
            return false;
        }

        IReadOnlyList<AlienSyllable> syllables = SplitSyllables(phonemes, out bool valid);
        if (!valid || syllables.Count == 0)
        {
            return false;
        }

        foreach (AlienSyllable syllable in syllables)
        {
            if (!SyllableShapes.Contains(syllable.Shape, StringComparer.Ordinal))
            {
                return false;
            }

            if (syllable.Onset.Count == 2
                && !AllowedClusters.Contains(syllable.Onset[0].Roman + syllable.Onset[1].Roman, StringComparer.Ordinal))
            {
                return false;
            }

            if (syllable.Coda.Count == 2
                && !AllowedClusters.Contains(syllable.Coda[0].Roman + syllable.Coda[1].Roman, StringComparer.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Декодирует романизированное слово в фонемы.</summary>
    /// <param name="word">Романизированный текст без пробелов.</param>
    /// <exception cref="AlienLanguageException">Если символ не входит в инвентарь языка.</exception>
    public IReadOnlyList<AlienPhoneme> Decode(string word)
    {
        if (!TryDecode(word, out IReadOnlyList<AlienPhoneme> phonemes))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.NotSpeakable,
                $"Слово «{word}» не декодируется фонологией языка.");
        }

        return phonemes;
    }

    /// <summary>Пытается декодировать романизированное слово без исключения.</summary>
    /// <param name="word">Романизированный текст без пробелов.</param>
    /// <param name="phonemes">Последовательность фонем или пустой список.</param>
    /// <returns><see langword="true"/>, если все символы входят в инвентарь.</returns>
    public bool TryDecode(string? word, out IReadOnlyList<AlienPhoneme> phonemes)
    {
        phonemes = Array.Empty<AlienPhoneme>();
        if (string.IsNullOrEmpty(word))
        {
            return false;
        }

        var result = new List<AlienPhoneme>(word.Length);
        int index = 0;
        while (index < word.Length)
        {
            char symbol = char.ToLowerInvariant(word[index]);
            AlienPhoneme? phoneme = FindByRoman(symbol);
            if (phoneme == null)
            {
                return false;
            }

            index++;
            if (HasVowelLength
                && phoneme.IsVowel
                && index < word.Length
                && char.ToLowerInvariant(word[index]) == symbol)
            {
                phoneme = phoneme.AsLong();
                index++;
            }

            result.Add(phoneme);
        }

        phonemes = result;
        return true;
    }

    /// <summary>Возвращает фонему инвентаря по однобуквенной транслитерации.</summary>
    /// <param name="symbol">Символ транслитерации.</param>
    public AlienPhoneme? FindByRoman(char symbol)
    {
        char lower = char.ToLowerInvariant(symbol);
        foreach (AlienPhoneme phoneme in Consonants)
        {
            if (phoneme.Roman.Length == 1 && phoneme.Roman[0] == lower)
            {
                return phoneme;
            }
        }

        foreach (AlienPhoneme phoneme in Vowels)
        {
            if (phoneme.Roman.Length == 1 && phoneme.Roman[0] == lower)
            {
                return phoneme;
            }
        }

        return null;
    }

    /// <summary>Разбивает слово на слоги с учётом допустимых форм.</summary>
    /// <param name="word">Романизированное слово.</param>
    /// <exception cref="AlienLanguageException">Если слово не декодируется.</exception>
    public IReadOnlyList<AlienSyllable> Syllabify(string word)
    {
        IReadOnlyList<AlienPhoneme> phonemes = Decode(word);
        IReadOnlyList<AlienSyllable> syllables = SplitSyllables(phonemes, out bool valid);
        if (!valid)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidSyllable,
                $"Слово «{word}» не разбивается на допустимые слоги.");
        }

        return syllables;
    }

    /// <summary>Романизирует последовательность фонем.</summary>
    /// <param name="phonemes">Фонемы.</param>
    public static string Romanize(IEnumerable<AlienPhoneme> phonemes)
    {
        ArgumentNullException.ThrowIfNull(phonemes);
        var builder = new StringBuilder();
        foreach (AlienPhoneme phoneme in phonemes)
        {
            builder.Append(phoneme.Roman);
            if (phoneme.IsLong)
            {
                builder.Append(phoneme.Roman);
            }
        }

        return builder.ToString();
    }

    /// <summary>Возвращает компактную подпись инвентаря (для сохранения и сравнения).</summary>
    public string Signature()
    {
        var builder = new StringBuilder();
        foreach (AlienPhoneme phoneme in Consonants)
        {
            builder.Append(phoneme.Code);
            builder.Append(',');
        }

        builder.Append('|');
        foreach (AlienPhoneme phoneme in Vowels)
        {
            builder.Append(phoneme.Code);
            builder.Append(',');
        }

        builder.Append('|');
        foreach (string shape in SyllableShapes)
        {
            builder.Append(shape);
            builder.Append(',');
        }

        builder.Append('|');
        builder.Append((int)Tones);
        builder.Append('|');
        builder.Append((int)Stress);
        builder.Append('|');
        builder.Append(HasVowelLength ? '1' : '0');
        return builder.ToString();
    }

    /// <summary>
    /// Делит фонемы на слоги: кластер между гласными распределяется по одной согласной
    /// в конце предыдущего и в начале следующего слога, одиночная согласная уходит в onset.
    /// </summary>
    private static IReadOnlyList<AlienSyllable> SplitSyllables(
        IReadOnlyList<AlienPhoneme> phonemes,
        out bool valid)
    {
        valid = false;
        var vowelPositions = new List<int>();
        for (int i = 0; i < phonemes.Count; i++)
        {
            if (phonemes[i].IsVowel)
            {
                vowelPositions.Add(i);
            }
        }

        if (vowelPositions.Count == 0)
        {
            return Array.Empty<AlienSyllable>();
        }

        var syllables = new List<AlienSyllable>(vowelPositions.Count);
        int previousVowel = -1;
        for (int v = 0; v < vowelPositions.Count; v++)
        {
            int vowel = vowelPositions[v];
            var onset = new List<AlienPhoneme>();
            if (previousVowel < 0)
            {
                for (int i = 0; i < vowel; i++)
                {
                    onset.Add(phonemes[i]);
                }
            }
            else
            {
                int gapStart = previousVowel + 1;
                int gapLength = vowel - gapStart;
                int codaLength = gapLength / 2;
                var coda = new List<AlienPhoneme>(codaLength);
                for (int i = gapStart; i < gapStart + codaLength; i++)
                {
                    coda.Add(phonemes[i]);
                }

                AlienSyllable last = syllables[syllables.Count - 1];
                syllables[syllables.Count - 1] = last with { Coda = coda };

                for (int i = gapStart + codaLength; i < vowel; i++)
                {
                    onset.Add(phonemes[i]);
                }
            }

            syllables.Add(new AlienSyllable(
                onset,
                phonemes[vowel],
                Array.Empty<AlienPhoneme>(),
                false));
            previousVowel = vowel;
        }

        int trailingStart = previousVowel + 1;
        if (trailingStart < phonemes.Count)
        {
            AlienSyllable last = syllables[syllables.Count - 1];
            var coda = new List<AlienPhoneme>(phonemes.Count - trailingStart);
            for (int i = trailingStart; i < phonemes.Count; i++)
            {
                coda.Add(phonemes[i]);
            }

            syllables[syllables.Count - 1] = last with { Coda = coda };
        }

        valid = true;
        return syllables;
    }

    private static bool IsShapeToken(string shape)
    {
        foreach (char symbol in shape)
        {
            if (symbol != 'C' && symbol != 'V')
            {
                return false;
            }
        }

        return shape.Length is > 0 and <= 5;
    }

    private static IReadOnlyList<AlienPhoneme> PickConsonants(
        AlienArchetypeProfile profile,
        DeterministicRandom random)
    {
        var candidates = new List<AlienPhoneme>(AlienPhonemeCatalog.Consonants.Count * 2);
        foreach (AlienPhoneme phoneme in AlienPhonemeCatalog.Consonants)
        {
            if (profile.AvoidedKinds.Contains(phoneme.Kind) && HasEnoughAlternatives(profile))
            {
                continue;
            }

            candidates.Add(phoneme);
            if (profile.PreferredKinds.Contains(phoneme.Kind))
            {
                candidates.Add(phoneme);
                candidates.Add(phoneme);
            }
        }

        int count = random.NextInt(profile.MinConsonants, profile.MaxConsonants + 1);
        count = Math.Min(count, CountDistinct(candidates));
        var result = new List<AlienPhoneme>(count);
        var used = new HashSet<string>(StringComparer.Ordinal);
        int guard = 0;
        while (result.Count < count && guard < candidates.Count * 32)
        {
            guard++;
            AlienPhoneme candidate = candidates[random.NextInt(candidates.Count)];
            if (used.Add(candidate.Code))
            {
                result.Add(candidate);
            }
        }

        result.Sort(static (left, right) => string.CompareOrdinal(left.Code, right.Code));
        return result.AsReadOnly();
    }

    private static bool HasEnoughAlternatives(AlienArchetypeProfile profile)
    {
        int available = 0;
        foreach (AlienPhoneme phoneme in AlienPhonemeCatalog.Consonants)
        {
            if (!profile.AvoidedKinds.Contains(phoneme.Kind))
            {
                available++;
            }
        }

        return available >= profile.MinConsonants + 2;
    }

    private static IReadOnlyList<AlienPhoneme> PickVowels(
        AlienArchetypeProfile profile,
        DeterministicRandom random)
    {
        int count = random.NextInt(profile.MinVowels, profile.MaxVowels + 1);
        count = Math.Min(count, AlienPhonemeCatalog.Vowels.Count);
        var result = new List<AlienPhoneme>(count);
        var used = new HashSet<string>(StringComparer.Ordinal);
        int guard = 0;
        while (result.Count < count && guard < AlienPhonemeCatalog.Vowels.Count * 32)
        {
            guard++;
            AlienPhoneme candidate = AlienPhonemeCatalog.Vowels[random.NextInt(AlienPhonemeCatalog.Vowels.Count)];
            if (used.Add(candidate.Code))
            {
                result.Add(candidate);
            }
        }

        result.Sort(static (left, right) => string.CompareOrdinal(left.Code, right.Code));
        return result.AsReadOnly();
    }

    private static IReadOnlyList<string> PickShapes(
        DeterministicRandom random,
        bool clustersAllowed)
    {
        var shapes = new List<string> { "CV" };
        if (random.NextDouble() < 0.8)
        {
            shapes.Add("CVC");
        }

        if (clustersAllowed && random.NextDouble() < 0.75)
        {
            shapes.Add("CCV");
        }

        if (random.NextDouble() < 0.3)
        {
            shapes.Add("VC");
        }

        if (clustersAllowed && random.NextDouble() < 0.5)
        {
            shapes.Add("CCVC");
        }

        if (clustersAllowed && random.NextDouble() < 0.3)
        {
            shapes.Add("CVCC");
        }

        return shapes.AsReadOnly();
    }

    private static IReadOnlyList<string> PickClusters(
        IReadOnlyList<AlienPhoneme> consonants,
        DeterministicRandom random)
    {
        var onsets = new List<AlienPhoneme>();
        var codas = new List<AlienPhoneme>();
        foreach (AlienPhoneme phoneme in consonants)
        {
            if (phoneme.Kind is AlienPhonemeKind.Liquid or AlienPhonemeKind.Nasal or AlienPhonemeKind.Approximant)
            {
                codas.Add(phoneme);
            }
            else if (phoneme.Kind is AlienPhonemeKind.Plosive or AlienPhonemeKind.Fricative
                     or AlienPhonemeKind.Affricate)
            {
                onsets.Add(phoneme);
            }
        }

        if (onsets.Count == 0 || codas.Count == 0)
        {
            return Array.Empty<string>();
        }

        int count = Math.Min(random.NextInt(1, 5), onsets.Count * codas.Count);
        var result = new List<string>(count);
        var used = new HashSet<string>(StringComparer.Ordinal);
        int guard = 0;
        while (result.Count < count && guard < 256)
        {
            guard++;
            string pair = onsets[random.NextInt(onsets.Count)].Roman
                          + codas[random.NextInt(codas.Count)].Roman;
            if (used.Add(pair))
            {
                result.Add(pair);
            }
        }

        result.Sort(StringComparer.Ordinal);
        return result.AsReadOnly();
    }

    private static int CountDistinct(IReadOnlyList<AlienPhoneme> items)
    {
        var codes = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienPhoneme item in items)
        {
            codes.Add(item.Code);
        }

        return codes.Count;
    }
}