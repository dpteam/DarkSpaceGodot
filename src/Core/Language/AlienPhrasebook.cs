using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Language;

/// <summary>Категория фразы книги фраз (для навигации и UI).</summary>
public enum AlienPhraseCategory
{
    /// <summary>Базовые ответы и команды интерфейса.</summary>
    Ui = 0,

    /// <summary>Приветствия, дружба, враг, пожелания.</summary>
    Social = 1,

    /// <summary>Торговля, цена, покупка.</summary>
    Trade = 2,

    /// <summary>Навигация, док, врата, корабль.</summary>
    Navigation = 3,

    /// <summary>Угрозы, опасность, приказ уйти.</summary>
    Danger = 4,

    /// <summary>Корабль, инструмент, тьма и свет.</summary>
    Ship = 5,

    /// <summary>Бог, время, память, долг.</summary>
    Lore = 6,
}

/// <summary>Слово внутри фразы книги фраз: форма, значение и признак частицы.</summary>
/// <param name="Form">Романизированная форма слова.</param>
/// <param name="Meaning">Стабильный ключ значения корня либо <c>particle.*</c> для частицы.</param>
/// <param name="RussianGloss">Русский глосс для подстрочника и частичного перевода.</param>
/// <param name="IsParticle">Является ли слово служебной частицей (не изучается как слово).</param>
public sealed record AlienPhrasebookWord(
    string Form,
    string Meaning,
    string RussianGloss,
    bool IsParticle)
{
    /// <summary>Возвращает стабильную подпись слова (invariant culture).</summary>
    public string Signature()
    {
        var builder = new StringBuilder(32);
        builder.Append(Form);
        builder.Append('|');
        builder.Append(Meaning);
        builder.Append('|');
        builder.Append(IsParticle ? '1' : '0');
        return builder.ToString();
    }
}

/// <summary>Словарная статья языка: корень, часть речи, перевод и произношение.</summary>
/// <param name="Meaning">Стабильный ASCII-ключ значения.</param>
/// <param name="Form">Романизированная форма корня.</param>
/// <param name="RussianGloss">Русский перевод.</param>
/// <param name="Class">Часть речи.</param>
/// <param name="Phonemes">Фонемная строка для TTS (произношение).</param>
public sealed record AlienDictionaryEntry(
    string Meaning,
    string Form,
    string RussianGloss,
    AlienWordClass Class,
    string Phonemes)
{
    /// <summary>Возвращает стабильную подпись словарной статьи.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(64);
        builder.Append(Meaning);
        builder.Append('|');
        builder.Append(Form);
        builder.Append('|');
        builder.Append((int)Class);
        builder.Append('|');
        builder.Append(Phonemes);
        return builder.ToString();
    }
}

/// <summary>Фраза книги фраз: alien-текст, русский перевод, подстрочник и произношение.</summary>
/// <param name="Key">Стабильный ASCII-ключ фразы (например, <c>trade.price</c>).</param>
/// <param name="Category">Категория фразы.</param>
/// <param name="Russian">Русский перевод (эталон).</param>
/// <param name="Literal">Буквальный подстрочник.</param>
/// <param name="Alien">Романизированный alien-текст без пунктуации (пригоден для транскрипции).</param>
/// <param name="Phonemes">Фонемная строка для TTS с учётом вопросительной интонации.</param>
/// <param name="Words">Слова фразы в порядке произношения.</param>
public sealed record AlienPhrasebookEntry(
    string Key,
    AlienPhraseCategory Category,
    string Russian,
    string Literal,
    string Alien,
    string Phonemes,
    IReadOnlyList<AlienPhrasebookWord> Words)
{
    /// <summary>Является ли фраза вопросом (русский перевод оканчивается на <c>?</c>).</summary>
    public bool IsQuestion => Russian.EndsWith('?');

    /// <summary>Число знаменательных слов фразы (без служебных частиц).</summary>
    public int ContentWordCount
    {
        get
        {
            int count = 0;
            foreach (AlienPhrasebookWord word in Words)
            {
                if (!word.IsParticle)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Возвращает стабильную подпись фразы для тестов детерминизма.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(160);
        builder.Append(Key);
        builder.Append('|');
        builder.Append((int)Category);
        builder.Append('|');
        builder.Append(Alien);
        builder.Append('|');
        builder.Append(Phonemes);
        builder.Append('|');
        foreach (AlienPhrasebookWord word in Words)
        {
            builder.Append(word.Signature());
            builder.Append(';');
        }

        return builder.ToString();
    }
}

/// <summary>
/// Книга фраз и словарь инопланетного языка: общие игровые/интерфейсные фразы с русским
/// переводом, подстрочником и произношением, а также словарные статьи всех корней лексикона.
/// </summary>
/// <remarks>
/// <para>
/// Генерируется детерминированно из <see cref="AlienLanguage"/>: формы берутся из лексикона,
/// частицы — из грамматики, произношение — из голосового профиля. Один и тот же язык всегда
/// даёт одинаковую книгу фраз; сид не используется для случайности, только для согласования
/// с языком.
/// </para>
/// <para>
/// Alien-текст фраз намеренно не содержит знаков препинания, чтобы его можно было напрямую
/// передавать в <see cref="AlienScript.Transcribe"/> и <see cref="AlienScriptLayout"/>.
/// Вопросительная интонация при этом сохранена в <see cref="AlienPhrasebookEntry.Phonemes"/>.
/// </para>
/// </remarks>
/// <param name="LanguageSeed">Сид языка, для которого построена книга фраз.</param>
/// <param name="Entries">Фразы в фиксированном порядке каталога.</param>
/// <param name="Dictionary">Словарные статьи корней лексикона в порядке лексикона.</param>
public sealed record AlienPhrasebook(
    ulong LanguageSeed,
    IReadOnlyList<AlienPhrasebookEntry> Entries,
    IReadOnlyList<AlienDictionaryEntry> Dictionary)
{
    /// <summary>Строит книгу фраз и словарь для языка.</summary>
    /// <param name="language">Язык (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="language"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если язык не проходит проверку или фраза некорректна.</exception>
    public static AlienPhrasebook Generate(AlienLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        language.Validate();

        var dictionary = new List<AlienDictionaryEntry>(language.Lexicon.Roots.Count);
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            dictionary.Add(new AlienDictionaryEntry(
                root.Meaning,
                root.Form,
                root.RussianGloss,
                root.Class,
                language.Voice.SpeakableText(root.Form)));
        }

        var entries = new List<AlienPhrasebookEntry>(PhraseSpecs.Length);
        foreach (PhraseSpec spec in PhraseSpecs)
        {
            entries.Add(BuildEntry(language, spec));
        }

        var phrasebook = new AlienPhrasebook(
            language.Seed,
            entries.AsReadOnly(),
            dictionary.AsReadOnly());
        phrasebook.Validate();
        return phrasebook;
    }

    /// <summary>Проверяет инварианты книги фраз и словаря.</summary>
    /// <exception cref="AlienLanguageException">Если данные книги фраз некорректны.</exception>
    public void Validate()
    {
        if (Entries.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Книга фраз должна содержать хотя бы одну фразу.");
        }

        if (Dictionary.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Словарь языка должен содержать хотя бы одну статью.");
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienPhrasebookEntry entry in Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Key) || !keys.Add(entry.Key))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    $"Пустой или повторный ключ фразы: «{entry.Key}».");
            }

            if (string.IsNullOrWhiteSpace(entry.Alien)
                || string.IsNullOrWhiteSpace(entry.Russian)
                || string.IsNullOrWhiteSpace(entry.Literal)
                || string.IsNullOrWhiteSpace(entry.Phonemes)
                || entry.Words.Count == 0)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    $"Фраза «{entry.Key}» содержит пустые поля.");
            }
        }

        var meanings = new HashSet<string>(StringComparer.Ordinal);
        var forms = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienDictionaryEntry entry in Dictionary)
        {
            if (string.IsNullOrWhiteSpace(entry.Meaning)
                || string.IsNullOrWhiteSpace(entry.Form)
                || string.IsNullOrWhiteSpace(entry.RussianGloss)
                || string.IsNullOrWhiteSpace(entry.Phonemes))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    $"Словарная статья «{entry.Meaning}» содержит пустые поля.");
            }

            if (!meanings.Add(entry.Meaning) || !forms.Add(entry.Form))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidWord,
                    $"Повторная словарная статья: «{entry.Meaning}» / «{entry.Form}».");
            }
        }
    }

    /// <summary>Ищет фразу по стабильному ключу.</summary>
    /// <param name="key">Ключ фразы.</param>
    /// <returns>Фраза или <see langword="null"/>.</returns>
    public AlienPhrasebookEntry? Find(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        foreach (AlienPhrasebookEntry entry in Entries)
        {
            if (string.Equals(entry.Key, key, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Возвращает фразу по ключу или бросает типизированную ошибку.</summary>
    /// <param name="key">Ключ фразы.</param>
    /// <exception cref="AlienLanguageException">Если фразы с таким ключом нет.</exception>
    public AlienPhrasebookEntry Require(string key)
    {
        AlienPhrasebookEntry? entry = Find(key);
        if (entry == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Фраза «{key}» отсутствует в книге фраз.");
        }

        return entry;
    }

    /// <summary>Возвращает фразы категории в порядке каталога.</summary>
    /// <param name="category">Категория.</param>
    public IReadOnlyList<AlienPhrasebookEntry> ForCategory(AlienPhraseCategory category)
    {
        var result = new List<AlienPhrasebookEntry>();
        foreach (AlienPhrasebookEntry entry in Entries)
        {
            if (entry.Category == category)
            {
                result.Add(entry);
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Ищет словарную статью по значению корня.</summary>
    /// <param name="meaning">Стабильный ключ значения.</param>
    /// <returns>Статья или <see langword="null"/>.</returns>
    public AlienDictionaryEntry? DictionaryWord(string meaning)
    {
        if (string.IsNullOrEmpty(meaning))
        {
            return null;
        }

        foreach (AlienDictionaryEntry entry in Dictionary)
        {
            if (string.Equals(entry.Meaning, meaning, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Ищет словарную статью по романизированной форме слова.</summary>
    /// <param name="form">Форма слова.</param>
    /// <returns>Статья или <see langword="null"/>.</returns>
    public AlienDictionaryEntry? DictionaryByForm(string form)
    {
        if (string.IsNullOrEmpty(form))
        {
            return null;
        }

        foreach (AlienDictionaryEntry entry in Dictionary)
        {
            if (string.Equals(entry.Form, form, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Возвращает стабильную подпись книги фраз и словаря.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(2048);
        builder.Append(LanguageSeed.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        foreach (AlienDictionaryEntry entry in Dictionary)
        {
            builder.Append(entry.Signature());
            builder.Append(';');
        }

        builder.Append('|');
        foreach (AlienPhrasebookEntry entry in Entries)
        {
            builder.Append(entry.Signature());
            builder.Append(';');
        }

        return builder.ToString();
    }

    private static AlienPhrasebookEntry BuildEntry(AlienLanguage language, PhraseSpec spec)
    {
        var words = new List<AlienPhrasebookWord>(spec.Atoms.Length);
        var atomGlosses = new List<string>(spec.Atoms.Length);
        var atomForms = new List<string>(spec.Atoms.Length);
        for (int index = 0; index < spec.Atoms.Length; index++)
        {
            Atom atom = spec.Atoms[index];
            string gloss = AtomGloss(language, atom);
            if (!string.IsNullOrEmpty(gloss))
            {
                atomGlosses.Add(gloss);
            }

            string? form = ResolveAtom(language, atom);
            if (string.IsNullOrEmpty(form))
            {
                continue;
            }

            words.Add(ResolveWord(language, atom, form));
            atomForms.Add(form);
        }

        if (spec.ApplyAdjectiveOrder
            && words.Count >= 2
            && language.Grammar.AdjectiveOrder == AlienAdjectiveOrder.After)
        {
            AlienPhrasebookWord modifier = words[0];
            words[0] = words[1];
            words[1] = modifier;
            string firstForm = atomForms[0];
            atomForms[0] = atomForms[1];
            atomForms[1] = firstForm;
            if (atomGlosses.Count >= 2)
            {
                string firstGloss = atomGlosses[0];
                atomGlosses[0] = atomGlosses[1];
                atomGlosses[1] = firstGloss;
            }
        }

        string literal = string.Join(' ', atomGlosses);

        if (words.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Фраза «{spec.Key}» получилась пустой.");
        }

        string alien = string.Join(' ', atomForms);
        if (string.IsNullOrWhiteSpace(alien))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.EmptyText,
                $"Фраза «{spec.Key}» получилась пустой.");
        }

        bool question = spec.Russian.EndsWith('?');
        string spoken = question ? alien + "?" : alien;
        string phonemes = language.Voice.Speak(spoken).Text;
        return new AlienPhrasebookEntry(
            spec.Key,
            spec.Category,
            spec.Russian,
            literal,
            alien,
            phonemes,
            words.AsReadOnly());
    }

    private static string AtomGloss(AlienLanguage language, Atom atom) => atom.Kind switch
    {
        AtomKind.Root => RequireRoot(language, atom.Meaning).RussianGloss,
        AtomKind.Question => "(вопрос)",
        AtomKind.Negation => "(отрицание)",
        AtomKind.Future => "(будущее)",
        _ => string.Empty,
    };

    private static AlienPhrasebookWord ResolveWord(AlienLanguage language, Atom atom, string form)
    {
        if (atom.Kind == AtomKind.Root)
        {
            AlienRoot root = RequireRoot(language, atom.Meaning);
            return new AlienPhrasebookWord(form, root.Meaning, root.RussianGloss, false);
        }

        return atom.Kind switch
        {
            AtomKind.Question => new AlienPhrasebookWord(form, "particle.question", "(вопрос)", true),
            AtomKind.Negation => new AlienPhrasebookWord(form, "particle.negation", "(отрицание)", true),
            AtomKind.Future => new AlienPhrasebookWord(form, "particle.future", "(будущее)", true),
            _ => throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Неизвестный вид слова фразы: {atom.Kind}."),
        };
    }

    private static string ResolveAtom(AlienLanguage language, Atom atom)
    {
        switch (atom.Kind)
        {
            case AtomKind.Root:
                return RequireRoot(language, atom.Meaning).Form;
            case AtomKind.Question:
                return UsesQuestionParticle(language.Grammar.Question)
                    ? language.Grammar.QuestionParticle
                    : string.Empty;
            case AtomKind.Negation:
                return language.Grammar.NegationParticle;
            case AtomKind.Future:
                return language.Grammar.Tense == AlienTenseStrategy.Particle
                    ? language.Grammar.FutureParticle
                    : string.Empty;
            default:
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    $"Неизвестный вид слова фразы: {atom.Kind}.");
        }
    }

    private static AlienRoot RequireRoot(AlienLanguage language, string meaning)
    {
        AlienRoot? root = language.Lexicon.Root(meaning);
        if (root == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidWord,
                $"В лексиконе нет значения «{meaning}» для книги фраз.");
        }

        return root;
    }

    private static bool UsesQuestionParticle(AlienQuestionStrategy strategy)
        => strategy is AlienQuestionStrategy.Particle or AlienQuestionStrategy.ParticleAndInversion;

    private enum AtomKind
    {
        Root,
        Question,
        Negation,
        Future,
    }

    private readonly record struct Atom(AtomKind Kind, string Meaning);

    private sealed record PhraseSpec(
        string Key,
        AlienPhraseCategory Category,
        string Russian,
        Atom[] Atoms,
        bool ApplyAdjectiveOrder = false);

    private static Atom Root(string meaning) => new(AtomKind.Root, meaning);

    private static Atom Question { get; } = new(AtomKind.Question, string.Empty);

    private static Atom Negation { get; } = new(AtomKind.Negation, string.Empty);

    private static Atom Future { get; } = new(AtomKind.Future, string.Empty);

    private static readonly PhraseSpec[] PhraseSpecs =
    {
        new("ui.yes", AlienPhraseCategory.Ui, "Хорошо.", new[] { Root("good") }),
        new("ui.no", AlienPhraseCategory.Ui, "Нет.", new[] { Negation, Root("good") }),
        new("ui.hello", AlienPhraseCategory.Ui, "Привет.", new[] { Root("peace"), Root("you") }),
        new("ui.thanks", AlienPhraseCategory.Ui, "Спасибо.", new[] { Root("honor"), Root("you") }),
        new("ui.goodbye", AlienPhraseCategory.Ui, "До свидания.", new[] { Root("go"), Root("peace") }),
        new("ui.help", AlienPhraseCategory.Ui, "Помоги!", new[] { Root("give"), Root("tool") }),
        new("ui.stop", AlienPhraseCategory.Ui, "Стой!", new[] { Negation, Root("go") }),
        new(
            "ui.where_market",
            AlienPhraseCategory.Ui,
            "Где рынок?",
            new[] { Root("market"), Root("where"), Question }),
        new(
            "ui.where_dock",
            AlienPhraseCategory.Ui,
            "Где док?",
            new[] { Root("ship"), Root("home"), Root("where"), Question }),
        new(
            "ui.name",
            AlienPhraseCategory.Ui,
            "Как тебя зовут?",
            new[] { Root("you"), Root("name"), Question }),
        new("social.friend", AlienPhraseCategory.Social, "Ты друг.", new[] { Root("you"), Root("friend") }),
        new("social.enemy", AlienPhraseCategory.Social, "Ты враг.", new[] { Root("you"), Root("enemy") }),
        new("social.peace", AlienPhraseCategory.Social, "Мир тебе.", new[] { Root("peace"), Root("you") }),
        new("social.light_path", AlienPhraseCategory.Social, "Светлого пути.", new[] { Root("light"), Root("path") }),
        new(
            "trade.price",
            AlienPhraseCategory.Trade,
            "Хорошая цена?",
            new[] { Root("good"), Root("price"), Question },
            ApplyAdjectiveOrder: true),
        new("trade.buy", AlienPhraseCategory.Trade, "Я покупаю.", new[] { Root("i"), Root("buy") }),
        new(
            "trade.ask_price",
            AlienPhraseCategory.Trade,
            "Какая цена?",
            new[] { Root("price"), Root("where"), Question }),
        new("trade.deal", AlienPhraseCategory.Trade, "Договорились.", new[] { Root("trade"), Root("good") }),
        new("trade.give_price", AlienPhraseCategory.Trade, "Назовите цену.", new[] { Root("give"), Root("price") }),
        new(
            "nav.go_home",
            AlienPhraseCategory.Navigation,
            "Идём домой.",
            new[] { Root("we"), Root("go"), Root("home") }),
        new(
            "nav.where_way",
            AlienPhraseCategory.Navigation,
            "Куда идти?",
            new[] { Root("path"), Root("where"), Question }),
        new(
            "nav.see_gate",
            AlienPhraseCategory.Navigation,
            "Мы видим врата?",
            new[] { Root("we"), Root("see"), Root("gate"), Question }),
        new(
            "nav.ship_ready",
            AlienPhraseCategory.Navigation,
            "Корабль готов?",
            new[] { Root("ship"), Root("good"), Question }),
        new(
            "danger.death",
            AlienPhraseCategory.Danger,
            "Смерть придёт к тебе.",
            new[] { Root("death"), Root("you"), Future }),
        new("danger.war", AlienPhraseCategory.Danger, "Война идёт.", new[] { Root("war"), Root("go") }),
        new("danger.leave", AlienPhraseCategory.Danger, "Уходи!", new[] { Root("go"), Root("you") }),
        new("danger.no_fear", AlienPhraseCategory.Danger, "Не бойся.", new[] { Negation, Root("fear") }),
        new("ship.give_tool", AlienPhraseCategory.Ship, "Дай инструмент.", new[] { Root("give"), Root("tool") }),
        new("ship.dark", AlienPhraseCategory.Ship, "Тьма близко.", new[] { Root("dark"), Root("go") }),
        new("ship.light_star", AlienPhraseCategory.Ship, "Свет звезды.", new[] { Root("light"), Root("star") }),
        new(
            "lore.god_see",
            AlienPhraseCategory.Lore,
            "Бог видит тебя.",
            new[] { Root("god"), Root("see"), Root("you") }),
        new("lore.time_go", AlienPhraseCategory.Lore, "Время идёт.", new[] { Root("time"), Root("go") }),
        new("lore.memory", AlienPhraseCategory.Lore, "Память хороша.", new[] { Root("memory"), Root("good") }),
        new("lore.debt", AlienPhraseCategory.Lore, "Долг — закон.", new[] { Root("debt"), Root("law") }),
    };
}
