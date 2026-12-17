using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>Имена падежных ролей (стабильные ASCII-ключи для сохранения и UI).</summary>
public static class AlienCaseRoles
{
    /// <summary>Агенс/подлежащее переходного глагола.</summary>
    public const string Agent = "agent";

    /// <summary>Пациенс/прямое дополнение.</summary>
    public const string Patient = "patient";

    /// <summary>Тема высказывания.</summary>
    public const string Topic = "topic";

    /// <summary>Принадлежность.</summary>
    public const string Genitive = "genitive";

    /// <summary>Место.</summary>
    public const string Locative = "locative";

    /// <summary>Инструмент.</summary>
    public const string Instrument = "instrument";

    /// <summary>Все роли в фиксированном порядке.</summary>
    public static IReadOnlyList<string> All { get; } = new[]
    {
        Agent, Patient, Topic, Genitive, Locative, Instrument,
    };
}

/// <summary>
/// Грамматика инопланетного языка как данные: порядок слов, падежи, артикли, частицы,
/// вопрос/отрицание/время и порядок прилагательных.
/// </summary>
/// <remarks>
/// Грамматика генерируется детерминированно из сида языка и архетипа расы.
/// Все маркеры и частицы — романизированные формы, допустимые фонологией языка.
/// </remarks>
public sealed record AlienGrammar(
    AlienWordOrder WordOrder,
    AlienCaseSystem Cases,
    AlienQuestionStrategy Question,
    AlienNegationStrategy Negation,
    AlienTenseStrategy Tense,
    IReadOnlyDictionary<string, string> CaseMarkers,
    string DefiniteArticle,
    string IndefiniteArticle,
    string PluralParticle,
    string QuestionParticle,
    string NegationParticle,
    string PastParticle,
    string FutureParticle,
    string Copula,
    bool HasClassifiers,
    int NounClasses,
    AlienAdjectiveOrder AdjectiveOrder)
{
    /// <summary>Генерирует грамматику по сиду и архетипу расы.</summary>
    /// <param name="seed">Сид языка.</param>
    /// <param name="phonology">Фонология языка (источник допустимых форм).</param>
    /// <param name="archetype">Архетип расы (влияет на порядок слов и падежи).</param>
    public static AlienGrammar Generate(ulong seed, AlienPhonology phonology, RaceArchetype archetype)
    {
        ArgumentNullException.ThrowIfNull(phonology);
        AlienArchetypeProfile profile = AlienLanguageCatalog.Profile(archetype);
        var random = new DeterministicRandom(SeedHelper.Combine(seed, "grammar"));

        AlienWordOrder wordOrder = profile.WordOrders[random.NextInt(profile.WordOrders.Count)];
        AlienCaseSystem cases = profile.CaseSystems[random.NextInt(profile.CaseSystems.Count)];
        AlienQuestionStrategy question = (AlienQuestionStrategy)random.NextInt(0, 5);
        AlienNegationStrategy negation = (AlienNegationStrategy)random.NextInt(0, 4);
        AlienTenseStrategy tense = (AlienTenseStrategy)random.NextInt(0, 4);
        AlienAdjectiveOrder adjectiveOrder = profile.AdjectiveOrders[random.NextInt(profile.AdjectiveOrders.Count)];

        IReadOnlyDictionary<string, string> markers = BuildCaseMarkers(cases, phonology, random);
        string definite = MakeWord(phonology, random, 1, 2);
        string indefinite = MakeWord(phonology, random, 1, 2);
        string plural = MakeWord(phonology, random, 1, 1);
        string questionParticle = MakeWord(phonology, random, 1, 1);
        string negationParticle = MakeWord(phonology, random, 1, 1);
        string past = MakeWord(phonology, random, 1, 1);
        string future = MakeWord(phonology, random, 1, 1);
        string copula = MakeWord(phonology, random, 1, 2);
        bool classifiers = random.NextDouble() < 0.25;
        int nounClasses = classifiers ? random.NextInt(2, 7) : 0;

        return new AlienGrammar(
            wordOrder,
            cases,
            question,
            negation,
            tense,
            markers,
            definite,
            indefinite,
            plural,
            questionParticle,
            negationParticle,
            past,
            future,
            copula,
            classifiers,
            nounClasses,
            adjectiveOrder);
    }

    /// <summary>Проверяет инварианты грамматики.</summary>
    /// <exception cref="AlienLanguageException">Если грамматика некорректна.</exception>
    public void Validate()
    {
        if (CaseMarkers == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Словарь падежных маркеров не должен быть null.");
        }

        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in CaseMarkers)
        {
            if (string.IsNullOrEmpty(pair.Key) || string.IsNullOrEmpty(pair.Value))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    "Падежный маркер не должен быть пустым.");
            }

            if (!values.Add(pair.Value))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    $"Повторный падежный маркер: {pair.Value}.");
            }
        }

        if (string.IsNullOrEmpty(Copula) || string.IsNullOrEmpty(QuestionParticle))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Копула и вопросительная частица должны быть непустыми.");
        }
    }

    /// <summary>Возвращает падежный маркер для роли или пустую строку.</summary>
    /// <param name="role">Роль из <see cref="AlienCaseRoles"/>.</param>
    public string Marker(string role)
    {
        ArgumentNullException.ThrowIfNull(role);
        return CaseMarkers.TryGetValue(role, out string? marker) ? marker : string.Empty;
    }

    private static IReadOnlyDictionary<string, string> BuildCaseMarkers(
        AlienCaseSystem cases,
        AlienPhonology phonology,
        DeterministicRandom random)
    {
        string[] roles = cases switch
        {
            AlienCaseSystem.None => Array.Empty<string>(),
            AlienCaseSystem.NominativeAccusative => new[] { AlienCaseRoles.Agent, AlienCaseRoles.Patient },
            AlienCaseSystem.ErgativeAbsolutive => new[]
            {
                AlienCaseRoles.Agent, AlienCaseRoles.Patient, AlienCaseRoles.Genitive,
            },
            AlienCaseSystem.ActiveStative => new[]
            {
                AlienCaseRoles.Agent, AlienCaseRoles.Patient, AlienCaseRoles.Topic,
            },
            AlienCaseSystem.SuffixChain => new[]
            {
                AlienCaseRoles.Agent, AlienCaseRoles.Patient, AlienCaseRoles.Genitive,
                AlienCaseRoles.Locative, AlienCaseRoles.Instrument,
            },
            _ => throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Неизвестная падежная система: {cases}."),
        };

        var result = new Dictionary<string, string>(roles.Length, StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (string role in roles)
        {
            string marker = MakeWord(phonology, random, 1, 1);
            int guard = 0;
            while (!used.Add(marker) && guard < 32)
            {
                guard++;
                marker = MakeWord(phonology, random, 1, 1);
            }

            result[role] = marker;
        }

        return result;
    }

    /// <summary>Создаёт короткое слово (частицу/маркер) из инвентаря фонологии.</summary>
    /// <param name="phonology">Фонология.</param>
    /// <param name="random">Детерминированный генератор.</param>
    /// <param name="minSyllables">Минимум слогов.</param>
    /// <param name="maxSyllables">Максимум слогов.</param>
    internal static string MakeWord(
        AlienPhonology phonology,
        DeterministicRandom random,
        int minSyllables,
        int maxSyllables)
    {
        int syllables = random.NextInt(minSyllables, maxSyllables + 1);
        bool allowCoda = false;
        foreach (string shape in phonology.SyllableShapes)
        {
            if (string.Equals(shape, "CVC", StringComparison.Ordinal))
            {
                allowCoda = true;
                break;
            }
        }

        var builder = new System.Text.StringBuilder();
        for (int i = 0; i < syllables; i++)
        {
            AlienPhoneme consonant = phonology.Consonants[random.NextInt(phonology.Consonants.Count)];
            AlienPhoneme vowel = phonology.Vowels[random.NextInt(phonology.Vowels.Count)];
            builder.Append(consonant.Roman);
            builder.Append(vowel.Roman);
            if (allowCoda && random.NextDouble() < 0.35)
            {
                AlienPhoneme coda = phonology.Consonants[random.NextInt(phonology.Consonants.Count)];
                builder.Append(coda.Roman);
            }
        }

        return builder.ToString();
    }
}