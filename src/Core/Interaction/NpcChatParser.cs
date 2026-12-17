using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Interaction;

/// <summary>Результат разбора текста игрока в чате NPC.</summary>
public sealed class NpcChatParseResult
{
    /// <summary>Нормализованный исходный текст.</summary>
    public string Text { get; }

    /// <summary>Распознанное намерение.</summary>
    public NpcChatIntent Intent { get; }

    /// <summary>Уверенность распознавания 0…1000.</summary>
    public int Confidence { get; }

    /// <summary>Вежливость −1000…+1000.</summary>
    public int Politeness { get; }

    /// <summary>Написан ли текст капсом (крик).</summary>
    public bool IsShout { get; }

    /// <summary>Есть ли эмодзи или смайлик.</summary>
    public bool HasEmoji { get; }

    /// <summary>Есть ли вопросительная форма.</summary>
    public bool IsQuestion { get; }

    /// <summary>Есть ли сленг.</summary>
    public bool IsSlang { get; }

    /// <summary>Язык текста.</summary>
    public ChatLanguage Language { get; }

    /// <summary>Сработавшие ключевые слова/шаблоны.</summary>
    public IReadOnlyList<string> Keywords { get; }

    internal NpcChatParseResult(
        string text,
        NpcChatIntent intent,
        int confidence,
        int politeness,
        bool isShout,
        bool hasEmoji,
        bool isQuestion,
        bool isSlang,
        ChatLanguage language,
        IReadOnlyList<string> keywords)
    {
        Text = text;
        Intent = intent;
        Confidence = InteractionJson.Clamp(confidence, 0, 1000);
        Politeness = InteractionJson.Clamp(politeness, -1000, 1000);
        IsShout = isShout;
        HasEmoji = hasEmoji;
        IsQuestion = isQuestion;
        IsSlang = isSlang;
        Language = Enum.IsDefined(language) ? language : ChatLanguage.Unknown;
        Keywords = keywords;
    }
}

/// <summary>
/// Детерминированный разбор текста игрока: намерение, вежливость, капс, эмодзи, сленг, язык.
/// </summary>
/// <remarks>
/// Парсер не зависит от культуры, часов и ГПСЧ: одинаковый текст всегда даёт одинаковый
/// <see cref="NpcChatParseResult"/>. Понимает русский и английский, короткие фразы и сленг;
/// неизвестный текст возвращает <see cref="NpcChatIntent.Unknown"/> без исключения.
/// </remarks>
public static class NpcChatParser
{
    private sealed class IntentRule
    {
        public NpcChatIntent Intent { get; }

        public int Weight { get; }

        public string[] Keywords { get; }

        public IntentRule(NpcChatIntent intent, int weight, params string[] keywords)
        {
            Intent = intent;
            Weight = weight;
            Keywords = keywords;
        }
    }

    private static readonly IntentRule[] Rules =
    {
        new(NpcChatIntent.Threat, 400,
            "убью", "убей", "пристрелю", "зарежу", "порву", "угрожаю", "расправ", "уничтожу",
            "kill", "murder", "shoot", "threat", "threaten", "destroy you", "i will kill"),
        new(NpcChatIntent.Insult, 380,
            "дурак", "идиот", "тупой", "мразь", "сволочь", "кретин", "придурок", "ублюдок",
            "idiot", "stupid", "bastard", "moron", "asshole", "fool"),
        new(NpcChatIntent.Command, 360,
            "стой", "стоять", "иди", "следуй", "атакуй", "замри", "пошёл", "ко мне",
            "stop", "follow", "attack", "wait", "come here", "stay"),
        new(NpcChatIntent.Apology, 350,
            "извини", "извините", "прости", "простите", "сорян", "прошу прощения", "виноват",
            "sorry", "apologize", "apologies", "my bad"),
        new(NpcChatIntent.Joke, 340,
            "шутка", "шучу", "анекдот", "смешно", "ха-ха", "хаха", "joke", "funny", "lol", "lmao", "haha"),
        new(NpcChatIntent.Flirt, 330,
            "красив", "красотка", "милая", "детка", "поцелуй", "свидание", "флирт",
            "flirt", "cute", "beautiful", "date", "kiss"),
        new(NpcChatIntent.Compliment, 320,
            "молодец", "отлично", "восхищаюсь", "уважаю", "хорошая работа", "спасибо", "благодарю",
            "great job", "nice", "impressive", "well done", "respect", "thanks", "thank you"),
        new(NpcChatIntent.Introduce, 310,
            "меня зовут", "моё имя", "мое имя", "я капитан", "я пилот", "представ",
            "my name is", "i am captain", "i'm captain", "call me"),
        new(NpcChatIntent.AskDirections, 300,
            "где находится", "как пройти", "как добраться", "дорога", "навигац", "куда идти",
            "where is", "how do i get", "directions", "how to reach"),
        new(NpcChatIntent.Rumors, 280,
            "слухи", "слух", "говорят", "сплетни", "что слышно",
            "rumor", "rumour", "gossip", "heard anything"),
        new(NpcChatIntent.News, 270,
            "новости", "что нового", "новенького", "news", "what's new", "whats new"),
        new(NpcChatIntent.Trade, 260,
            "купить", "продать", "цена", "почём", "почем", "скидка", "торгов",
            "trade", "buy", "sell", "price", "discount"),
        new(NpcChatIntent.Offer, 250,
            "предлагаю", "предложение", "сделка", "контракт", "offer", "proposal", "contract"),
        new(NpcChatIntent.Help, 240,
            "помоги", "помогите", "помощь", "подскажи", "выручи", "help", "assist", "can you help"),
        new(NpcChatIntent.Refusal, 230,
            "не буду", "отказываюсь", "нет спасибо", "не хочу", "refuse", "decline", "no thanks", "i won't"),
        new(NpcChatIntent.Greeting, 200,
            "привет", "здравствуй", "здорово", "добрый день", "доброе утро", "добрый вечер", "хай",
            "hi", "hello", "hey", "yo", "good morning", "good day", "greetings"),
        new(NpcChatIntent.Refusal, 120, "нет", "no"),
    };

    private static readonly string[] QuestionWords =
    {
        "как", "где", "что", "кто", "почему", "когда", "сколько", "куда", "зачем",
        "how", "what", "where", "who", "why", "when", "which",
    };

    private static readonly string[] PoliteWords =
    {
        "пожалуйста", "будьте добры", "прошу", "спасибо", "благодарю", "извините",
        "please", "kindly", "thank you", "thanks", "excuse me",
    };

    private static readonly string[] RudeWords =
    {
        "дурак", "идиот", "тупой", "мразь", "сволочь", "idiot", "stupid", "bastard", "asshole",
    };

    private static readonly string[] SlangWords =
    {
        "чувак", "бро", "йо", "хайп", "краш", "чилл", "жесть", "капец", "лол", "ору",
        "bruh", "dude", "yo", "nah", "yeah", "lol", "hype", "chill",
    };

    private static readonly string[] EmojiText =
    {
        ":)", ":-)", ";)", ":(", ":-(", ":D", ":P", "))", "xD", "^^",
    };

    /// <summary>Разбирает текст игрока; <see langword="null"/> и пустая строка безопасны.</summary>
    /// <param name="raw">Введённый текст.</param>
    /// <returns>Результат с намерением, вежливостью и признаками текста.</returns>
    public static NpcChatParseResult Parse(string? raw)
    {
        string text = CollapseSpaces(raw);
        if (text.Length == 0)
        {
            return new NpcChatParseResult(
                string.Empty,
                NpcChatIntent.Unknown,
                0,
                0,
                false,
                false,
                false,
                false,
                ChatLanguage.Unknown,
                Array.Empty<string>());
        }

        string lower = text.ToLowerInvariant();
        var matched = new List<string>();
        NpcChatIntent bestIntent = NpcChatIntent.Unknown;
        int bestScore = 0;
        for (int i = 0; i < Rules.Length; i++)
        {
            IntentRule rule = Rules[i];
            int score = 0;
            for (int k = 0; k < rule.Keywords.Length; k++)
            {
                string keyword = rule.Keywords[k];
                if (ContainsToken(lower, keyword))
                {
                    score += rule.Weight;
                    if (!matched.Contains(keyword))
                    {
                        matched.Add(keyword);
                    }
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestIntent = rule.Intent;
            }
        }

        bool isQuestion = IsQuestion(lower);
        if (bestIntent == NpcChatIntent.Unknown && isQuestion)
        {
            bestIntent = NpcChatIntent.Question;
            bestScore = 150;
        }

        int politeness = 0;
        for (int i = 0; i < PoliteWords.Length; i++)
        {
            if (ContainsToken(lower, PoliteWords[i]))
            {
                politeness += 200;
            }
        }

        for (int i = 0; i < RudeWords.Length; i++)
        {
            if (ContainsToken(lower, RudeWords[i]))
            {
                politeness -= 300;
            }
        }

        if (ContainsToken(lower, "вы") || ContainsToken(lower, "you"))
        {
            politeness += 30;
        }

        if (ContainsToken(lower, "ты"))
        {
            politeness -= 20;
        }

        bool isShout = IsShout(text);
        if (isShout)
        {
            politeness -= 150;
        }

        bool hasEmoji = HasEmoji(text);
        if (hasEmoji && politeness < 0)
        {
            politeness += 30;
        }

        int confidence = bestIntent == NpcChatIntent.Unknown ? 50 : InteractionJson.Clamp(200 + (bestScore / 2), 50, 1000);
        return new NpcChatParseResult(
            text,
            bestIntent,
            confidence,
            politeness,
            isShout,
            hasEmoji,
            isQuestion,
            IsSlang(lower),
            DetectLanguage(text),
            matched.AsReadOnly());
    }

    /// <summary>Проверяет, что текст содержит вопросительную форму.</summary>
    /// <param name="lowerText">Текст в нижнем регистре.</param>
    public static bool IsQuestion(string? lowerText)
    {
        if (string.IsNullOrWhiteSpace(lowerText))
        {
            return false;
        }

        if (lowerText.Contains('?', StringComparison.Ordinal))
        {
            return true;
        }

        for (int i = 0; i < QuestionWords.Length; i++)
        {
            if (ContainsToken(lowerText, QuestionWords[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Определяет язык текста по алфавитам.</summary>
    /// <param name="text">Текст.</param>
    public static ChatLanguage DetectLanguage(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return ChatLanguage.Unknown;
        }

        bool cyrillic = false;
        bool latin = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= 'А' && c <= 'я' || c == 'Ё' || c == 'ё')
            {
                cyrillic = true;
            }
            else if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))
            {
                latin = true;
            }
        }

        if (cyrillic && latin)
        {
            return ChatLanguage.Mixed;
        }

        if (cyrillic)
        {
            return ChatLanguage.Russian;
        }

        return latin ? ChatLanguage.English : ChatLanguage.Unknown;
    }

    /// <summary>Проверяет, написан ли текст преимущественно капсом.</summary>
    /// <param name="text">Текст.</param>
    public static bool IsShout(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        int letters = 0;
        int upper = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!char.IsLetter(c))
            {
                continue;
            }

            letters++;
            if (char.IsUpper(c))
            {
                upper++;
            }
        }

        return letters >= 4 && upper * 100 >= letters * 70;
    }

    /// <summary>Проверяет наличие эмодзи или текстового смайлика.</summary>
    /// <param name="text">Текст.</param>
    public static bool HasEmoji(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= 0x1F000 || (c >= 0x2600 && c <= 0x27BF))
            {
                return true;
            }
        }

        for (int i = 0; i < EmojiText.Length; i++)
        {
            if (text.Contains(EmojiText[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Проверяет, есть ли в тексте сленг.</summary>
    /// <param name="lowerText">Текст в нижнем регистре.</param>
    public static bool IsSlang(string? lowerText)
    {
        if (string.IsNullOrWhiteSpace(lowerText))
        {
            return false;
        }

        for (int i = 0; i < SlangWords.Length; i++)
        {
            if (ContainsToken(lowerText, SlangWords[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsToken(string text, string token)
    {
        if (token.Length == 0)
        {
            return false;
        }

        int start = 0;
        while (start <= text.Length - token.Length)
        {
            int index = text.IndexOf(token, start, StringComparison.Ordinal);
            if (index < 0)
            {
                return false;
            }

            int end = index + token.Length;
            bool leftOk = index == 0 || !IsWordChar(text[index - 1]) || !IsWordChar(token[0]);
            bool rightOk = end == text.Length || !IsWordChar(text[end]) || !IsWordChar(token[^1]);
            if (leftOk && rightOk)
            {
                return true;
            }

            start = index + 1;
        }

        return false;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static string CollapseSpaces(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(raw.Length);
        bool previousSpace = false;
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (char.IsWhiteSpace(c))
            {
                if (!previousSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                previousSpace = true;
                continue;
            }

            previousSpace = false;
            builder.Append(c);
        }

        return builder.ToString().Trim();
    }
}