using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Банк слов и шаблонов одного типа мысли.</summary>
internal readonly struct MarkovWordBank
{
    public MarkovWordBank(string[] subjects, string[] verbs, string[] objects, string[] templates, string[] fallbacks)
    {
        Subjects = subjects;
        Verbs = verbs;
        Objects = objects;
        Templates = templates;
        Fallbacks = fallbacks;
    }

    public string[] Subjects { get; }

    public string[] Verbs { get; }

    public string[] Objects { get; }

    public string[] Templates { get; }

    public string[] Fallbacks { get; }
}

/// <summary>
/// Процедурная лексика корпусов: слова, шаблоны фраз, стилевые частицы, диалектные маркеры,
/// сленг и безопасные запасные фразы для каждого типа мысли.
/// </summary>
/// <remarks>
/// Это данные, а не генератор: выбор конкретных слов/шаблонов выполняет вызывающий код
/// через <see cref="DeterministicRandom"/>. Никаких файлов, локалей и текущей культуры.
/// </remarks>
public static class MarkovLexicon
{
    private const int MaxEventTagLength = 32;

    private static readonly string[] SlangWords =
    {
        "братан",
        "железо",
        "труба",
        "валить",
        "забить",
        "норм",
        "жесть",
        "кисло",
        "шумно",
        "пусто",
    };

    private static readonly string[] DialectPrefixes =
    {
        "У нас говорят:",
        "В наших краях:",
        "По-нашему:",
        "На куполе:",
        "В нижнем городе:",
        "На орбите:",
    };

    private static readonly string[] DialectSuffixes =
    {
        "так у нас заведено",
        "как говаривал старик",
        "у нас так",
        "по старой памяти",
        "с давних пор",
        "и не спорь",
    };

    private static readonly string[] StylePlainPrefixes = { string.Empty, string.Empty, string.Empty };
    private static readonly string[] StyleTersePrefixes = { string.Empty, string.Empty, string.Empty };
    private static readonly string[] StyleFormalPrefixes = { "По существу:", "Согласно записи:", "К сведению:" };
    private static readonly string[] StylePoeticPrefixes = { string.Empty, "Тихо:", "Помню:" };
    private static readonly string[] StyleSlangyPrefixes = { string.Empty, "Слушай:", "Короче:" };
    private static readonly string[] StyleArchaicPrefixes = { "Истинно:", "Внемли:", "Да будет:" };
    private static readonly string[] StyleTechnicalPrefixes = { "Показания:", "Диагностика:", "Отчёт:" };
    private static readonly string[] StylePropheticPrefixes = { "Сказано:", "Знамение:", "Так было:" };
    private static readonly string[] StyleChildishPrefixes = { string.Empty, "А вот:", "Мам, смотри:" };
    private static readonly string[] StyleMilitaryPrefixes = { "Сводка:", "Внимание:", "Приказ:" };

    /// <summary>Возвращает число шаблонов у типа мысли (0, если банк не задан).</summary>
    /// <param name="kind">Тип мысли.</param>
    public static int TemplateCount(MarkovThoughtKind kind) => Bank(kind).Templates.Length;

    /// <summary>Проверяет, что для типа мысли есть непустой банк слов и шаблонов.</summary>
    /// <param name="kind">Тип мысли.</param>
    public static bool HasBank(MarkovThoughtKind kind)
    {
        MarkovWordBank bank = Bank(kind);
        return bank.Subjects.Length > 0
            && bank.Verbs.Length > 0
            && bank.Objects.Length > 0
            && bank.Templates.Length > 0;
    }

    /// <summary>Возвращает безопасную запасную фразу для типа мысли.</summary>
    /// <param name="kind">Тип мысли.</param>
    /// <param name="index">Индекс варианта (по модулю числа вариантов).</param>
    public static string Fallback(MarkovThoughtKind kind, int index)
    {
        string[] fallbacks = Bank(kind).Fallbacks;
        if (fallbacks.Length == 0)
        {
            return "Тишина.";
        }

        int safeIndex = index % fallbacks.Length;
        if (safeIndex < 0)
        {
            safeIndex += fallbacks.Length;
        }

        return fallbacks[safeIndex];
    }

    /// <summary>Возвращает сленговое слово по индексу (для мутаций корпуса).</summary>
    /// <param name="index">Индекс (по модулю числа слов).</param>
    public static string SlangWord(int index) => SlangWords[Mod(index, SlangWords.Length)];

    /// <summary>Число доступных сленговых слов.</summary>
    public static int SlangWordCount => SlangWords.Length;

    /// <summary>
    /// Строит фразу из банка слов с учётом стиля корпуса и диалекта культуры.
    /// </summary>
    /// <param name="kind">Тип мысли.</param>
    /// <param name="style">Стиль корпуса.</param>
    /// <param name="cultureIndex">Индекс культуры/диалекта (0+).</param>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static string BuildPhrase(
        MarkovThoughtKind kind,
        MarkovCorpusStyle style,
        int cultureIndex,
        DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        MarkovWordBank bank = Bank(kind);
        string template = bank.Templates[random.NextInt(bank.Templates.Length)];
        string text = template
            .Replace("{s}", bank.Subjects[random.NextInt(bank.Subjects.Length)], StringComparison.Ordinal)
            .Replace("{v}", bank.Verbs[random.NextInt(bank.Verbs.Length)], StringComparison.Ordinal)
            .Replace("{o}", bank.Objects[random.NextInt(bank.Objects.Length)], StringComparison.Ordinal);

        text = ApplyStyle(text, style, random);
        if (random.NextInt(1000) < 340)
        {
            text = AddDialect(text, cultureIndex, random);
        }

        return MarkovText.Finish(text);
    }

    /// <summary>Добавляет стилевые частицы/ритм к фразе.</summary>
    /// <param name="text">Фраза.</param>
    /// <param name="style">Стиль корпуса.</param>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static string ApplyStyle(string text, MarkovCorpusStyle style, DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        string normalized = MarkovText.Normalize(text);
        switch (style)
        {
            case MarkovCorpusStyle.Terse:
                return ShortenWords(normalized, 7);
            case MarkovCorpusStyle.Formal:
                return Prefix(normalized, StyleFormalPrefixes, random);
            case MarkovCorpusStyle.Poetic:
                return Suffix(Prefix(normalized, StylePoeticPrefixes, random), "…и тишина", random);
            case MarkovCorpusStyle.Slangy:
                return Suffix(normalized, SlangWords[random.NextInt(SlangWords.Length)], random);
            case MarkovCorpusStyle.Archaic:
                return Suffix(Prefix(normalized, StyleArchaicPrefixes, random), "истинно так", random);
            case MarkovCorpusStyle.Technical:
                return Suffix(Prefix(normalized, StyleTechnicalPrefixes, random), "по показаниям", random);
            case MarkovCorpusStyle.Prophetic:
                return Prefix(normalized, StylePropheticPrefixes, random);
            case MarkovCorpusStyle.Childish:
                return Suffix(Prefix(normalized, StyleChildishPrefixes, random), "вот!", random);
            case MarkovCorpusStyle.Military:
                return Suffix(Prefix(normalized, StyleMilitaryPrefixes, random), "ясно?", random);
            default:
                return Prefix(normalized, StylePlainPrefixes, random);
        }
    }

    /// <summary>Добавляет диалектный маркер культуры (префикс или суффикс).</summary>
    /// <param name="text">Фраза.</param>
    /// <param name="cultureIndex">Индекс культуры/диалекта.</param>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static string AddDialect(string text, int cultureIndex, DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        string normalized = MarkovText.Normalize(text);
        if (Mod(cultureIndex, 2) == 0)
        {
            string prefix = DialectPrefixes[Mod(cultureIndex / 2, DialectPrefixes.Length)];
            return prefix + " " + LowerFirst(normalized);
        }

        string suffix = DialectSuffixes[Mod(cultureIndex / 2, DialectSuffixes.Length)];
        return normalized + ", " + suffix;
    }

    /// <summary>
    /// Мутирует фразу: сленг, диалект, усечение или вставка события.
    /// </summary>
    /// <param name="text">Исходная фраза.</param>
    /// <param name="style">Стиль корпуса.</param>
    /// <param name="cultureIndex">Индекс культуры.</param>
    /// <param name="eventTag">Тег события (может быть пустым/опасным — очищается).</param>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static string Mutate(
        string text,
        MarkovCorpusStyle style,
        int cultureIndex,
        string? eventTag,
        DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        string normalized = MarkovText.Normalize(text);
        if (normalized.Length == 0)
        {
            return MarkovText.Finish(Fallback(MarkovThoughtKind.Everyday, 0));
        }

        string tag = SanitizeTag(eventTag);
        int mode = random.NextInt(4);
        switch (mode)
        {
            case 0:
                return MarkovText.Finish(ReplaceLastWord(normalized, SlangWord(random.NextInt(SlangWords.Length))));
            case 1:
                return MarkovText.Finish(AddDialect(normalized, cultureIndex + random.NextInt(3), random));
            case 2:
                return MarkovText.Finish(ShortenWords(normalized, 4 + random.NextInt(4)));
            default:
                if (tag.Length == 0)
                {
                    return MarkovText.Finish(ApplyStyle(normalized, style, random));
                }

                string core = LowerFirst(StripEnd(normalized));
                return MarkovText.Finish($"После {tag}: {core}");
        }
    }

    /// <summary>Строит фразу о событии (новость, война, религия) из банка типа мысли.</summary>
    /// <param name="kind">Тип мысли.</param>
    /// <param name="style">Стиль корпуса.</param>
    /// <param name="cultureIndex">Индекс культуры.</param>
    /// <param name="eventTag">Тег события.</param>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static string BuildEventPhrase(
        MarkovThoughtKind kind,
        MarkovCorpusStyle style,
        int cultureIndex,
        string? eventTag,
        DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        string tag = SanitizeTag(eventTag);
        string core = LowerFirst(StripEnd(BuildPhrase(kind, style, cultureIndex, random)));
        if (tag.Length == 0)
        {
            return MarkovText.Finish(core);
        }

        string[] connectors = { "Про событие", "После события", "Из-за события", "С событием связано" };
        string connector = connectors[random.NextInt(connectors.Length)].Replace(
            "событие",
            tag,
            StringComparison.Ordinal);
        return MarkovText.Finish($"{connector}: {core}");
    }

    /// <summary>Отображает тему разговора в тип мысли для реплики.</summary>
    /// <param name="topic">Тема разговора.</param>
    public static MarkovThoughtKind ThoughtKindFor(ConversationTopic topic) => topic switch
    {
        ConversationTopic.Work => MarkovThoughtKind.Work,
        ConversationTopic.Trade => MarkovThoughtKind.Trade,
        ConversationTopic.News => MarkovThoughtKind.News,
        ConversationTopic.Rumor => MarkovThoughtKind.Rumor,
        ConversationTopic.Faith => MarkovThoughtKind.Faith,
        ConversationTopic.War => MarkovThoughtKind.War,
        ConversationTopic.Politics => MarkovThoughtKind.Propaganda,
        ConversationTopic.Family => MarkovThoughtKind.Love,
        ConversationTopic.Love => MarkovThoughtKind.Love,
        ConversationTopic.Gossip => MarkovThoughtKind.Gossip,
        ConversationTopic.Philosophy => MarkovThoughtKind.Philosophy,
        ConversationTopic.Weather => MarkovThoughtKind.Everyday,
        ConversationTopic.Ship => MarkovThoughtKind.Work,
        ConversationTopic.Fear => MarkovThoughtKind.Fear,
        ConversationTopic.Recruitment => MarkovThoughtKind.Propaganda,
        _ => MarkovThoughtKind.Everyday,
    };

    /// <summary>Очищает тег события: только буквы, цифры, пробел и дефис; до 32 символов.</summary>
    /// <param name="tag">Исходный тег (может быть <see langword="null"/>).</param>
    public static string SanitizeTag(string? tag)
    {
        string normalized = MarkovText.Normalize(tag);
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(MaxEventTagLength);
        for (int i = 0; i < normalized.Length && builder.Length < MaxEventTagLength; i++)
        {
            char c = normalized[i];
            if (char.IsLetterOrDigit(c) || c == ' ' || c == '-')
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Trim();
    }

    private static string Prefix(string text, string[] prefixes, DeterministicRandom random)
    {
        if (prefixes.Length == 0 || random.NextInt(1000) >= 560)
        {
            return text;
        }

        string prefix = prefixes[random.NextInt(prefixes.Length)];
        return prefix.Length == 0 ? text : prefix + " " + LowerFirst(text);
    }

    private static string Suffix(string text, string suffix, DeterministicRandom random)
    {
        if (suffix.Length == 0 || random.NextInt(1000) >= 620)
        {
            return text;
        }

        return StripEnd(text) + ", " + suffix;
    }

    private static string ReplaceLastWord(string text, string replacement)
    {
        string stripped = StripEnd(text);
        int space = stripped.LastIndexOf(' ');
        if (space < 0)
        {
            return replacement;
        }

        return stripped[..space] + " " + replacement;
    }

    private static string ShortenWords(string text, int maxWords)
    {
        string normalized = MarkovText.Normalize(text);
        string[] tokens = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length <= maxWords)
        {
            return normalized;
        }

        return string.Join(' ', tokens, 0, maxWords);
    }

    private static string StripEnd(string text)
    {
        string normalized = MarkovText.Normalize(text);
        return normalized.TrimEnd('.', '!', '?', '…', ',', ';', ':');
    }

    private static string LowerFirst(string text)
    {
        string normalized = MarkovText.Normalize(text);
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        return char.ToLowerInvariant(normalized[0]) + normalized[1..];
    }

    private static int Mod(int value, int length)
    {
        int result = value % length;
        return result < 0 ? result + length : result;
    }

    private static MarkovWordBank Bank(MarkovThoughtKind kind) => kind switch
    {
        MarkovThoughtKind.Work => new MarkovWordBank(
            new[] { "реактор", "гидравлика", "стыковка", "панель", "кабель", "насос", "шлюз", "кран" },
            new[] { "держится", "течёт", "гудит", "просит замены", "не держит", "сдали", "ждёт" },
            new[] { "до обеда", "в третьем отсеке", "по регламенту", "под нагрузкой", "на семи процентах", "всю ночь" },
            new[] { "{s} {v} {o}", "Надо, чтобы {s} {v} {o}", "{s} {v} {o} — и никаких чудес" },
            new[] { "Реактор держится до обеда.", "Гидравлика течёт в третьем отсеке." }),
        MarkovThoughtKind.Faith => new MarkovWordBank(
            new[] { "Архитектор", "храм", "молитва", "реликвия", "свет", "обряд", "паломник", "алтарь" },
            new[] { "ждёт", "зовёт", "учит", "смотрит", "прощает", "требует", "не терпит" },
            new[] { "в тишине", "по уставу", "в каждом узле", "сквозь пустоту", "до зари", "без спешки" },
            new[] { "{s} {v} {o}", "Говорят, {s} {v} {o}", "{s} {v} {o}, так учили" },
            new[] { "Архитектор ждёт в тишине.", "Обряд идёт по уставу." }),
        MarkovThoughtKind.Rumor => new MarkovWordBank(
            new[] { "слух", "сосед", "механик", "носильщик", "капитан", "бармен", "патруль", "станция" },
            new[] { "говорит", "шепчет", "клянётся", "видел", "слышал", "уверяет", "молчит" },
            new[] { "по секрету", "у шлюза", "третьи сутки", "что-то странное", "про груз", "про войну" },
            new[] { "{s} {v} {o}", "Мне сказали: {s} {v} {o}", "Не болтай, но {s} {v} {o}" },
            new[] { "Сосед шепчет про груз у шлюза.", "Механик клянётся, что видел странное." }),
        MarkovThoughtKind.News => new MarkovWordBank(
            new[] { "сводка", "Галнет", "вестник", "эфир", "караван", "флот", "рынок", "сектор" },
            new[] { "передаёт", "сообщает", "молчит", "повторяет", "подтвердил", "опроверг", "шумит" },
            new[] { "о блокаде", "про новые тарифы", "с утра", "по всем каналам", "без подробностей", "второй день" },
            new[] { "{s} {v} {o}", "Слышал: {s} {v} {o}", "{s} {v} {o}, проверь сам" },
            new[] { "Сводка сообщает о блокаде.", "Галнет молчит второй день." }),
        MarkovThoughtKind.Fear => new MarkovWordBank(
            new[] { "тень", "шум", "датчик", "вентиляция", "тьма", "сирена", "дверь", "вакуум" },
            new[] { "скребёт", "мигает", "скрипит", "шевелится", "зовёт", "не отвечает", "дышит" },
            new[] { "за стеной", "в темноте", "вторую ночь", "на нижней палубе", "без причины", "рядом" },
            new[] { "{s} {v} {o}", "Не ходи туда: {s} {v} {o}", "Мне кажется, {s} {v} {o}" },
            new[] { "Шум скребёт за стеной.", "Сирена не отвечает вторую ночь." }),
        MarkovThoughtKind.Joy => new MarkovWordBank(
            new[] { "праздник", "музыка", "смена", "ужин", "весть", "друг", "погода", "рынок" },
            new[] { "радует", "звучит", "кончилась", "удался", "пришла", "смеётся", "гудит" },
            new[] { "сегодня", "до утра", "на весь купол", "как никогда", "не зря", "впервые за месяц" },
            new[] { "{s} {v} {o}", "{s} {v} {o}, и это хорошо", "Наконец-то {s} {v} {o}" },
            new[] { "Музыка звучит до утра.", "Смена кончилась, и это хорошо." }),
        MarkovThoughtKind.Aggression => new MarkovWordBank(
            new[] { "кулак", "обида", "долг", "сволочь", "кредит", "клинок", "ярость", "счёт" },
            new[] { "требует", "ждёт", "не прощает", "горит", "зудит", "напомнит", "решит" },
            new[] { "по-своему", "сегодня", "в тёмном переулке", "без слов", "до крови", "рано или поздно" },
            new[] { "{s} {v} {o}", "{s} {v} {o} — запомни это", "Я не забуду: {s} {v} {o}" },
            new[] { "Обида ждёт в тёмном переулке.", "Долг не прощает без слов." }),
        MarkovThoughtKind.Trade => new MarkovWordBank(
            new[] { "цена", "товар", "караван", "склад", "тариф", "сделка", "пошлина", "посредник" },
            new[] { "растёт", "ждёт", "уходит", "не сходится", "проверен", "молчит", "меняет" },
            new[] { "к вечеру", "на границе", "в трюме", "без наценки", "по старой памяти", "в кредит" },
            new[] { "{s} {v} {o}", "Если {s} {v} {o}, беру", "{s} {v} {o}, но торг уместен" },
            new[] { "Цена растёт к вечеру.", "Караван уходит в кредит." }),
        MarkovThoughtKind.War => new MarkovWordBank(
            new[] { "фронт", "патруль", "кордон", "эскадра", "рейд", "приказ", "граница", "флот" },
            new[] { "двинулся", "держится", "сгорел", "пропал", "ждёт", "не отступит", "молчит" },
            new[] { "к утру", "на третьей линии", "без потерь", "в секторе", "по плану", "до последнего" },
            new[] { "{s} {v} {o}", "Сводка: {s} {v} {o}", "{s} {v} {o}, так что держись" },
            new[] { "Фронт двинулся к утру.", "Патруль держится на третьей линии." }),
        MarkovThoughtKind.Love => new MarkovWordBank(
            new[] { "письмо", "взгляд", "память", "голос", "сердце", "встреча", "имя", "обещание" },
            new[] { "греет", "ждёт", "звучит", "не отпускает", "вернётся", "помнит", "боится" },
            new[] { "до утра", "через годы", "в тишине", "на той станции", "без ответа", "вопреки всему" },
            new[] { "{s} {v} {o}", "{s} {v} {o}, и я молчу", "Никому не скажу: {s} {v} {o}" },
            new[] { "Письмо греет через годы.", "Голос звучит в тишине." }),
        MarkovThoughtKind.Philosophy => new MarkovWordBank(
            new[] { "пустота", "смысл", "звезда", "память", "машина", "человек", "время", "свет" },
            new[] { "не имеет", "ищет", "помнит", "повторяет", "меняет", "стоит", "молчит" },
            new[] { "края", "вопросов", "себя", "форму", "опоры", "предела", "в тишине" },
            new[] { "{s} {v} {o}", "Думаю: {s} {v} {o}", "Если {s} {v} {o}, то что тогда мы" },
            new[] { "Пустота не имеет края.", "Память ищет форму в тишине." }),
        MarkovThoughtKind.Gossip => new MarkovWordBank(
            new[] { "соседка", "капитан", "механик", "бармен", "семья", "офицер", "курьер", "комендант" },
            new[] { "сбежал", "женился", "продал", "скрывает", "вернулся", "солгал", "плачет" },
            new[] { "ночью", "с чужим грузом", "в третий раз", "по секрету", "из-за долга", "в чужом отсеке" },
            new[] { "{s} {v} {o}", "Только между нами: {s} {v} {o}", "{s} {v} {o}, все уже знают" },
            new[] { "Капитан вернулся с чужим грузом.", "Соседка скрывает долг." }),
        MarkovThoughtKind.Dream => new MarkovWordBank(
            new[] { "сон", "город", "голос", "дверь", "корабль", "ребёнок", "море", "звезда" },
            new[] { "зовёт", "тает", "кружится", "молчит", "оборачивается", "падает", "ждёт" },
            new[] { "на краю", "без дна", "в белом свете", "медленно", "в чужом сне", "до утра" },
            new[] { "{s} {v} {o}", "Приснилось: {s} {v} {o}", "{s} {v} {o}, и я просыпаюсь" },
            new[] { "Город тает в белом свете.", "Дверь молчит в чужом сне." }),
        MarkovThoughtKind.Drunk => new MarkovWordBank(
            new[] { "стакан", "голова", "песня", "бармен", "стол", "друг", "пол", "бутылка" },
            new[] { "кружится", "плывёт", "не кончается", "зовёт", "шатается", "молчит", "кончился" },
            new[] { "третий час", "в дым", "под столом", "с утра", "как в тумане", "без тоста" },
            new[] { "{s} {v} {o}", "Честно: {s} {v} {o}", "{s} {v} {o}, наливай" },
            new[] { "Голова кружится третий час.", "Стакан кончился, наливай." }),
        MarkovThoughtKind.Propaganda => new MarkovWordBank(
            new[] { "власть", "закон", "флот", "народ", "порядок", "враг", "долг", "граница" },
            new[] { "требует", "защитит", "ждёт", "наблюдает", "не дремлет", "зовёт", "победит" },
            new[] { "каждого", "по праву", "в срок", "без страха", "ради будущего", "по приказу" },
            new[] { "{s} {v} {o}", "Помни: {s} {v} {o}", "{s} {v} {o} — так будет" },
            new[] { "Флот защитит каждого.", "Порядок требует в срок." }),
        MarkovThoughtKind.Children => new MarkovWordBank(
            new[] { "мама", "игрушка", "двор", "сказка", "кот", "шлюз", "друг", "свет" },
            new[] { "запретила", "потерялся", "ждёт", "смеётся", "боится", "вернётся", "спрятался" },
            new[] { "до ужина", "за дверью", "в темноте", "на весь день", "под кроватью", "без спроса" },
            new[] { "{s} {v} {o}", "А {s} {v} {o}!", "Мне сказали, {s} {v} {o}" },
            new[] { "Кот спрятался под кроватью.", "Мама запретила выходить без спроса." }),
        MarkovThoughtKind.Tribal => new MarkovWordBank(
            new[] { "племя", "огонь", "охота", "вождь", "предок", "тотем", "пустошь", "старейшина" },
            new[] { "зовёт", "накормит", "ждёт", "запрещает", "помнит", "ведёт", "не прощает" },
            new[] { "до зари", "у большого камня", "в холодной ночи", "по обычаю", "ради детей", "без крови" },
            new[] { "{s} {v} {o}", "Так говорят: {s} {v} {o}", "{s} {v} {o}, и мы идём" },
            new[] { "Огонь зовёт до зари.", "Вождь ведёт по обычаю." }),
        MarkovThoughtKind.Machine => new MarkovWordBank(
            new[] { "процессор", "контур", "протокол", "датчик", "узел", "алгоритм", "канал", "сервопривод" },
            new[] { "перегрелся", "ждёт", "не отвечает", "пересчитал", "шумит", "требует", "отчитался" },
            new[] { "в цикле", "на пределе", "без допуска", "по схеме", "в третьем секторе", "с задержкой" },
            new[] { "{s} {v} {o}", "Диагностика: {s} {v} {o}", "{s} {v} {o}, вероятность высока" },
            new[] { "Процессор перегрелся в цикле.", "Контур не отвечает на пределе." }),
        MarkovThoughtKind.Grief => new MarkovWordBank(
            new[] { "имя", "память", "список", "тишина", "фотография", "друг", "звонок", "место" },
            new[] { "осталось", "не вернётся", "болит", "молчит", "ждёт", "стерлось", "снится" },
            new[] { "на стене", "в архиве", "до сих пор", "каждый вечер", "без ответа", "в пустой каюте" },
            new[] { "{s} {v} {o}", "Я помню: {s} {v} {o}", "{s} {v} {o}, и это всё, что есть" },
            new[] { "Имя осталось на стене.", "Память болит каждый вечер." }),
        _ => new MarkovWordBank(
            new[] { "смена", "очередь", "паёк", "койка", "душевая", "палуба", "сосед", "фильтр" },
            new[] { "тянется", "кончился", "шумит", "ждёт", "пахнет", "не закрывается" },
            new[] { "с утра", "до конца смены", "как всегда", "вторые сутки", "без конца", "по расписанию" },
            new[] { "{s} {v} {o}", "Опять {s} {v} {o}", "{s} {v} {o}, и так каждый день" },
            new[] { "Смена тянется с утра.", "Очередь шумит как всегда." }),
    };
}