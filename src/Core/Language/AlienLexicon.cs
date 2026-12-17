using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>Корень лексикона: форма, значение и часть речи.</summary>
/// <param name="Form">Романизированная форма корня.</param>
/// <param name="Meaning">Стабильный ASCII-ключ значения (для кода и сохранения).</param>
/// <param name="RussianGloss">Русское значение для переводов и имён.</param>
/// <param name="Class">Часть речи корня.</param>
public sealed record AlienRoot(string Form, string Meaning, string RussianGloss, AlienWordClass Class);

/// <summary>Правило словообразования: суффикс и русский шаблон перевода.</summary>
/// <param name="Kind">Вид словообразования.</param>
/// <param name="Suffix">Романизированный суффикс.</param>
/// <param name="RussianTemplate">Русский шаблон с <c>{0}</c> вместо значения корня.</param>
public sealed record AlienDerivationRule(AlienDerivationKind Kind, string Suffix, string RussianTemplate)
{
    /// <summary>Применяет правило к форме корня.</summary>
    /// <param name="rootForm">Форма корня.</param>
    public string Apply(string rootForm)
    {
        ArgumentNullException.ThrowIfNull(rootForm);
        return rootForm + Suffix;
    }

    /// <summary>Строит русский перевод по значению корня.</summary>
    /// <param name="russianGloss">Русское значение корня.</param>
    public string Translate(string russianGloss)
    {
        ArgumentNullException.ThrowIfNull(russianGloss);
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, RussianTemplate, russianGloss);
    }
}

/// <summary>Сгенерированное имя: alien-форма, русский перевод и буквальный смысл.</summary>
/// <param name="Kind">Категория имени.</param>
/// <param name="Alien">Alien-форма (может содержать пробел между словами).</param>
/// <param name="Russian">Русское название/перевод.</param>
/// <param name="Literal">Буквальный смысл.</param>
public sealed record AlienName(AlienNameKind Kind, string Alien, string Russian, string Literal);

/// <summary>
/// Лексикон языка: корни, правила словообразования, базовые слова и наборы имён.
/// </summary>
/// <remarks>
/// Все формы строятся из инвентаря фонологии и проверяются <see cref="AlienPhonology.IsValidWord"/>.
/// Одинаковый сид даёт одинаковый лексикон; правила словообразования — чистые данные.
/// </remarks>
public sealed record AlienLexicon(
    IReadOnlyList<AlienRoot> Roots,
    IReadOnlyList<AlienDerivationRule> Rules,
    IReadOnlyList<AlienName> Names)
{
    /// <summary>Генерирует лексикон по сиду, фонологии и архетипу расы.</summary>
    /// <param name="seed">Сид языка.</param>
    /// <param name="phonology">Фонология языка.</param>
    /// <param name="archetype">Архетип расы.</param>
    public static AlienLexicon Generate(ulong seed, AlienPhonology phonology, RaceArchetype archetype)
    {
        ArgumentNullException.ThrowIfNull(phonology);
        AlienArchetypeProfile profile = AlienLanguageCatalog.Profile(archetype);
        var random = new DeterministicRandom(SeedHelper.Combine(seed, "lexicon"));

        IReadOnlyList<AlienRoot> roots = BuildRoots(phonology, profile, random);
        IReadOnlyList<AlienDerivationRule> rules = BuildRules(phonology, random);
        var lexicon = new AlienLexicon(roots, rules, Array.Empty<AlienName>());
        IReadOnlyList<AlienName> names = BuildNames(phonology, lexicon, random);
        lexicon = lexicon with { Names = names };
        lexicon.Validate();
        return lexicon;
    }

    /// <summary>Проверяет инварианты лексикона.</summary>
    /// <exception cref="AlienLanguageException">Если лексикон некорректен.</exception>
    public void Validate()
    {
        if (Roots.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Лексикон должен содержать хотя бы один корень.");
        }

        var forms = new HashSet<string>(StringComparer.Ordinal);
        var meanings = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienRoot root in Roots)
        {
            if (string.IsNullOrEmpty(root.Form) || !forms.Add(root.Form))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidWord,
                    $"Пустая или повторная форма корня: «{root.Form}».");
            }

            if (string.IsNullOrEmpty(root.Meaning) || !meanings.Add(root.Meaning))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    $"Пустое или повторное значение корня: «{root.Meaning}».");
            }
        }

        if (Rules.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Нужно хотя бы одно правило словообразования.");
        }
    }

    /// <summary>Находит корень по значению.</summary>
    /// <param name="meaning">Стабильный ключ значения.</param>
    /// <returns>Корень или <see langword="null"/>.</returns>
    public AlienRoot? Root(string meaning)
    {
        ArgumentNullException.ThrowIfNull(meaning);
        foreach (AlienRoot root in Roots)
        {
            if (string.Equals(root.Meaning, meaning, StringComparison.Ordinal))
            {
                return root;
            }
        }

        return null;
    }

    /// <summary>Возвращает форму слова по значению.</summary>
    /// <param name="meaning">Ключ значения.</param>
    /// <exception cref="AlienLanguageException">Если значения нет в лексиконе.</exception>
    public string Word(string meaning)
    {
        AlienRoot? root = Root(meaning);
        if (root == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidWord,
                $"В лексиконе нет значения «{meaning}».");
        }

        return root.Form;
    }

    /// <summary>Строит производное слово по правилу.</summary>
    /// <param name="meaning">Ключ значения корня.</param>
    /// <param name="kind">Вид словообразования.</param>
    public string Derive(string meaning, AlienDerivationKind kind)
    {
        string form = Word(meaning);
        AlienDerivationRule? rule = FindRule(kind);
        if (rule == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Нет правила словообразования: {kind}.");
        }

        return rule.Apply(form);
    }

    /// <summary>Возвращает русский перевод производного слова.</summary>
    /// <param name="meaning">Ключ значения корня.</param>
    /// <param name="kind">Вид словообразования.</param>
    public string DeriveRussian(string meaning, AlienDerivationKind kind)
    {
        AlienRoot? root = Root(meaning);
        if (root == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidWord,
                $"В лексиконе нет значения «{meaning}».");
        }

        AlienDerivationRule? rule = FindRule(kind);
        if (rule == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Нет правила словообразования: {kind}.");
        }

        return rule.Translate(root.RussianGloss);
    }

    /// <summary>Возвращает правило словообразования.</summary>
    /// <param name="kind">Вид словообразования.</param>
    public AlienDerivationRule? FindRule(AlienDerivationKind kind)
    {
        foreach (AlienDerivationRule rule in Rules)
        {
            if (rule.Kind == kind)
            {
                return rule;
            }
        }

        return null;
    }

    /// <summary>Возвращает имена заданной категории.</summary>
    /// <param name="kind">Категория имени.</param>
    public IReadOnlyList<AlienName> NamesOf(AlienNameKind kind)
    {
        var result = new List<AlienName>();
        foreach (AlienName name in Names)
        {
            if (name.Kind == kind)
            {
                result.Add(name);
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Возвращает имя категории по индексу (индекс берётся по модулю).</summary>
    /// <param name="kind">Категория имени.</param>
    /// <param name="index">Индекс в категории.</param>
    /// <exception cref="AlienLanguageException">Если имён категории нет.</exception>
    public AlienName Name(AlienNameKind kind, int index)
    {
        IReadOnlyList<AlienName> names = NamesOf(kind);
        if (names.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Нет имён категории {kind}.");
        }

        int safe = index < 0 ? 0 : index;
        return names[safe % names.Count];
    }

    private static IReadOnlyList<AlienRoot> BuildRoots(
        AlienPhonology phonology,
        AlienArchetypeProfile profile,
        DeterministicRandom random)
    {
        IReadOnlyList<MeaningSpec> specs = MeaningCatalog;
        var roots = new List<AlienRoot>(specs.Count);
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (MeaningSpec spec in specs)
        {
            string form = MakeRootForm(phonology, profile, random);
            int guard = 0;
            while ((!used.Add(form) || !phonology.IsValidWord(form)) && guard < 128)
            {
                guard++;
                form = MakeRootForm(phonology, profile, random);
            }

            if (!phonology.IsValidWord(form))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidWord,
                    $"Не удалось построить корректный корень для «{spec.Meaning}».");
            }

            roots.Add(new AlienRoot(form, spec.Meaning, spec.Russian, spec.Class));
        }

        return roots.AsReadOnly();
    }

    private static string MakeRootForm(
        AlienPhonology phonology,
        AlienArchetypeProfile profile,
        DeterministicRandom random)
    {
        int syllables = random.NextInt(profile.MinSyllables, profile.MaxSyllables + 1);
        var builder = new StringBuilder(syllables * 3);
        for (int index = 0; index < syllables; index++)
        {
            IReadOnlyList<string> shapes = FilterShapes(phonology);
            string shape = shapes[random.NextInt(shapes.Count)];
            int onset = 0;
            int coda = 0;
            bool vowelSeen = false;
            foreach (char symbol in shape)
            {
                if (symbol == 'C')
                {
                    if (vowelSeen)
                    {
                        coda++;
                    }
                    else
                    {
                        onset++;
                    }
                }
                else
                {
                    vowelSeen = true;
                }
            }

            AppendConsonants(builder, phonology, random, onset);
            builder.Append(phonology.Vowels[random.NextInt(phonology.Vowels.Count)].Roman);
            AppendConsonants(builder, phonology, random, coda);
        }

        return builder.ToString();
    }

    private static IReadOnlyList<string> FilterShapes(AlienPhonology phonology)
    {
        var shapes = new List<string>(phonology.SyllableShapes.Count);
        foreach (string shape in phonology.SyllableShapes)
        {
            if (shape.Length == 0 || shape[0] == 'V')
            {
                continue;
            }

            if (phonology.AllowedClusters.Count == 0
                && shape.Contains("CC", StringComparison.Ordinal))
            {
                continue;
            }

            shapes.Add(shape);
        }

        if (shapes.Count == 0)
        {
            shapes.Add("CV");
        }

        return shapes;
    }

    private static void AppendConsonants(
        StringBuilder builder,
        AlienPhonology phonology,
        DeterministicRandom random,
        int count)
    {
        if (count <= 0)
        {
            return;
        }

        if (count >= 2 && phonology.AllowedClusters.Count > 0)
        {
            string cluster = phonology.AllowedClusters[random.NextInt(phonology.AllowedClusters.Count)];
            builder.Append(cluster);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            AlienPhoneme consonant = phonology.Consonants[random.NextInt(phonology.Consonants.Count)];
            builder.Append(consonant.Roman);
        }
    }

    private static IReadOnlyList<AlienDerivationRule> BuildRules(
        AlienPhonology phonology,
        DeterministicRandom random)
    {
        var kinds = (AlienDerivationKind[])Enum.GetValues(typeof(AlienDerivationKind));
        var rules = new List<AlienDerivationRule>(kinds.Length);
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienDerivationKind kind in kinds)
        {
            string suffix = AlienGrammar.MakeWord(phonology, random, 1, 1);
            int guard = 0;
            while (!used.Add(suffix) && guard < 32)
            {
                guard++;
                suffix = AlienGrammar.MakeWord(phonology, random, 1, 1);
            }

            rules.Add(new AlienDerivationRule(kind, suffix, TemplateFor(kind)));
        }

        return rules.AsReadOnly();
    }

    private static IReadOnlyList<AlienName> BuildNames(
        AlienPhonology phonology,
        AlienLexicon lexicon,
        DeterministicRandom random)
    {
        var names = new List<AlienName>(64);
        string peopleSuffix = AlienGrammar.MakeWord(phonology, random, 1, 1);
        string speechSuffix = AlienGrammar.MakeWord(phonology, random, 1, 1);
        string personSuffix = AlienGrammar.MakeWord(phonology, random, 1, 1);
        string placeSuffix = AlienGrammar.MakeWord(phonology, random, 1, 1);
        string godSuffix = AlienGrammar.MakeWord(phonology, random, 1, 1);
        string toolSuffix = AlienGrammar.MakeWord(phonology, random, 1, 1);

        string[] raceRoots = { "voice", "blood", "word", "stone" };
        for (int i = 0; i < raceRoots.Length; i++)
        {
            AlienRoot root = RequireRoot(lexicon, raceRoots[i]);
            names.Add(new AlienName(
                AlienNameKind.Race,
                root.Form + peopleSuffix,
                "Народ " + root.RussianGloss,
                "народ " + root.RussianGloss));
        }

        string[] languageRoots = { "word", "voice", "song", "dream" };
        for (int i = 0; i < languageRoots.Length; i++)
        {
            AlienRoot root = RequireRoot(lexicon, languageRoots[i]);
            names.Add(new AlienName(
                AlienNameKind.Language,
                root.Form + speechSuffix,
                "Язык " + root.RussianGloss,
                "язык " + root.RussianGloss));
        }

        string[] personRoots = { "child", "name", "friend", "dream", "seed", "storm", "light", "ash" };
        for (int i = 0; i < personRoots.Length; i++)
        {
            AlienRoot root = RequireRoot(lexicon, personRoots[i]);
            names.Add(new AlienName(
                AlienNameKind.Person,
                root.Form + personSuffix,
                "Имя «" + root.RussianGloss + "»",
                "носитель " + root.RussianGloss));
        }

        string[] shipAdjectives = { "dark", "light", "iron", "last" };
        string[] shipNouns = { "ship", "star", "void", "storm" };
        for (int i = 0; i < shipNouns.Length; i++)
        {
            AlienRoot adjective = RequireRoot(lexicon, shipAdjectives[i % shipAdjectives.Length]);
            AlienRoot noun = RequireRoot(lexicon, shipNouns[i]);
            names.Add(new AlienName(
                AlienNameKind.Ship,
                adjective.Form + " " + noun.Form,
                "Корабль «" + adjective.RussianGloss + " " + noun.RussianGloss + "»",
                adjective.RussianGloss + " " + noun.RussianGloss));
        }

        string[] stationRoots = { "star", "gate", "sun", "void", "market", "iron" };
        for (int i = 0; i < stationRoots.Length; i++)
        {
            AlienRoot root = RequireRoot(lexicon, stationRoots[i]);
            names.Add(new AlienName(
                AlienNameKind.Station,
                root.Form + placeSuffix,
                "Станция «" + root.RussianGloss + "»",
                "место " + root.RussianGloss));
        }

        string[] settlementRoots = { "home", "stone", "water", "ash", "path", "seed" };
        for (int i = 0; i < settlementRoots.Length; i++)
        {
            AlienRoot root = RequireRoot(lexicon, settlementRoots[i]);
            names.Add(new AlienName(
                AlienNameKind.Settlement,
                root.Form + placeSuffix,
                "Поселение «" + root.RussianGloss + "»",
                "поселение " + root.RussianGloss));
        }

        string[] godRoots = { "god", "death", "time", "light", "void" };
        for (int i = 0; i < godRoots.Length; i++)
        {
            AlienRoot root = RequireRoot(lexicon, godRoots[i]);
            names.Add(new AlienName(
                AlienNameKind.God,
                root.Form + godSuffix,
                "Бог «" + root.RussianGloss + "»",
                "божество " + root.RussianGloss));
        }

        string[] itemRoots = { "tool", "iron", "light", "seed", "word", "star", "gate", "song" };
        for (int i = 0; i < itemRoots.Length; i++)
        {
            AlienRoot root = RequireRoot(lexicon, itemRoots[i]);
            names.Add(new AlienName(
                AlienNameKind.Item,
                root.Form + toolSuffix,
                "Предмет «" + root.RussianGloss + "»",
                "инструмент " + root.RussianGloss));
        }

        return names.AsReadOnly();
    }

    private static AlienRoot RequireRoot(AlienLexicon lexicon, string meaning)
    {
        AlienRoot? root = lexicon.Root(meaning);
        if (root == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidWord,
                $"В лексиконе нет обязательного корня «{meaning}».");
        }

        return root;
    }

    private static string TemplateFor(AlienDerivationKind kind) => kind switch
    {
        AlienDerivationKind.Agent => "{0}щик",
        AlienDerivationKind.Place => "место {0}",
        AlienDerivationKind.Tool => "инструмент {0}",
        AlienDerivationKind.Abstract => "{0}ность",
        AlienDerivationKind.Diminutive => "малый {0}",
        AlienDerivationKind.Augmentative => "великий {0}",
        AlienDerivationKind.Plural => "{0} (множественное)",
        AlienDerivationKind.Adjective => "{0}ный",
        AlienDerivationKind.Collective => "собрание {0}",
        AlienDerivationKind.Negative => "лишённый {0}",
        _ => "{0}",
    };

    /// <summary>Описание значения корня.</summary>
    private readonly record struct MeaningSpec(string Meaning, string Russian, AlienWordClass Class);

    private static readonly MeaningSpec[] MeaningCatalog =
    {
        new("sun", "солнце", AlienWordClass.Noun),
        new("sky", "небо", AlienWordClass.Noun),
        new("star", "звезда", AlienWordClass.Noun),
        new("void", "пустота", AlienWordClass.Noun),
        new("home", "дом", AlienWordClass.Noun),
        new("ship", "корабль", AlienWordClass.Noun),
        new("water", "вода", AlienWordClass.Noun),
        new("blood", "кровь", AlienWordClass.Noun),
        new("iron", "железо", AlienWordClass.Noun),
        new("stone", "камень", AlienWordClass.Noun),
        new("ash", "пепел", AlienWordClass.Noun),
        new("storm", "буря", AlienWordClass.Noun),
        new("light", "свет", AlienWordClass.Noun),
        new("dark", "тьма", AlienWordClass.Noun),
        new("seed", "семя", AlienWordClass.Noun),
        new("voice", "голос", AlienWordClass.Noun),
        new("word", "слово", AlienWordClass.Noun),
        new("song", "песня", AlienWordClass.Noun),
        new("dream", "сон", AlienWordClass.Noun),
        new("law", "закон", AlienWordClass.Noun),
        new("debt", "долг", AlienWordClass.Noun),
        new("machine", "машина", AlienWordClass.Noun),
        new("memory", "память", AlienWordClass.Noun),
        new("market", "рынок", AlienWordClass.Noun),
        new("gate", "врата", AlienWordClass.Noun),
        new("path", "путь", AlienWordClass.Noun),
        new("war", "война", AlienWordClass.Noun),
        new("peace", "мир", AlienWordClass.Noun),
        new("time", "время", AlienWordClass.Noun),
        new("god", "бог", AlienWordClass.Noun),
        new("child", "ребёнок", AlienWordClass.Noun),
        new("name", "имя", AlienWordClass.Noun),
        new("friend", "друг", AlienWordClass.Noun),
        new("enemy", "враг", AlienWordClass.Noun),
        new("food", "еда", AlienWordClass.Noun),
        new("price", "цена", AlienWordClass.Noun),
        new("tool", "инструмент", AlienWordClass.Noun),
        new("fear", "страх", AlienWordClass.Noun),
        new("trade", "торговля", AlienWordClass.Noun),
        new("death", "смерть", AlienWordClass.Noun),
        new("honor", "честь", AlienWordClass.Noun),
        new("good", "хороший", AlienWordClass.Adjective),
        new("last", "последний", AlienWordClass.Adjective),
        new("buy", "покупать", AlienWordClass.Verb),
        new("give", "давать", AlienWordClass.Verb),
        new("see", "видеть", AlienWordClass.Verb),
        new("go", "идти", AlienWordClass.Verb),
        new("you", "ты", AlienWordClass.Noun),
        new("i", "я", AlienWordClass.Noun),
        new("we", "мы", AlienWordClass.Noun),
        new("they", "они", AlienWordClass.Noun),
        new("where", "где", AlienWordClass.Adverb),
    };
}