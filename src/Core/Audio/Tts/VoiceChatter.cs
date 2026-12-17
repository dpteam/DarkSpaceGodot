using System;
using System.Collections.Generic;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Источник фразы для тестового «болтания» голоса.</summary>
public enum VoiceChatterKind
{
    /// <summary>Текст-заполнитель: короткие проверочные/атмосферные фразы.</summary>
    Placeholder = 0,

    /// <summary>Фраза из лексики Маркова (NPC-мысли, слухи, страх, машина и т.п.).</summary>
    Markov = 1,

    /// <summary>Игровые слова/понятия из сессии, собранные в случайную фразу.</summary>
    GameWords = 2,
}

/// <summary>Одна реплика тестового голоса и пауза после неё.</summary>
/// <param name="Text">Текст для синтеза/системного TTS.</param>
/// <param name="Kind">Источник фразы.</param>
/// <param name="PauseAfterSeconds">Небольшая пауза после реплики, с.</param>
public readonly record struct VoiceChatterPhrase(string Text, VoiceChatterKind Kind, double PauseAfterSeconds);

/// <summary>
/// Детерминированный генератор «болтовни» для кнопки <c>ЗАБОЛТАЙ</c>: чередует
/// фразы-заполнители, фразы из лексики Маркова и случайные наборы игровых слов
/// с небольшими паузами между репликами. Не зависит от платформы и внешних часов.
/// </summary>
public sealed class VoiceChatterStream
{
    /// <summary>Максимальная длина реплики (символов), чтобы не переполнять субтитры/лог.</summary>
    public const int MaxPhraseLength = 72;

    /// <summary>Минимальная пауза после реплики, с.</summary>
    public const double MinPauseSeconds = 0.35;

    /// <summary>Максимальная пауза после реплики, с.</summary>
    public const double MaxPauseSeconds = 0.85;

    private const int KindCycleLength = 6;

    private static readonly string[] PlaceholderTemplatesBacking =
    {
        "Проверка связи. Архитектор-16 на связи.",
        "Раз, два, три. Слышно нормально?",
        "Это тест голоса. Я не настоящий.",
        "Топливо в норме. Настроение — не очень.",
        "Внимание. Где-то скрипнуло. Наверное, показалось.",
        "Сектанты не советуют слушать этот голос.",
        "Буфет закрыт. Но запах остался.",
        "Кажется, кто-то идёт по коридору. Проверь.",
        "Прыжок готов. Или почти готов.",
        "Сигнал слабый. Слова всё равно мои.",
        "Ты слышишь это? Я тоже слышу.",
        "Гипердвигатель остывает. Не трогай.",
        "В трюме что-то упало. Наверное, кирпич.",
        "Звёзды молчат. Продолжаем разговор.",
        "Станция большая. Не заблудись.",
        "Пахнет пряностью и неприятностями.",
        "Датчики показывают что-то странное.",
        "Кофе кончился. Паника отменяется.",
        "Второй пилот — это ты. Я просто голос.",
        "Проверка паузы. ... Вот так.",
        "Караоке после смены обязательно.",
        "Если ты это слышишь, динамик работает.",
        "Не смотри в иллюминатор. Там пустота. Или нет.",
        "Смена идёт. Держись подальше от шума.",
        "Я болтаю, чтобы ты не скучал.",
        "Связь держится на честном слове и скотче.",
    };

    private static readonly string[] GameWordsBacking =
    {
        "топливо", "прыжок", "суперкруиз", "гипердвигатель", "Каскадёр", "шлюз",
        "стыковка", "посадка", "взлёт", "орбита", "астероид", "станция", "контракт",
        "клерк", "рынок", "буфет", "караоке", "верфь", "медблок", "трюм", "пряность",
        "артефакт", "Сектанты", "Архитектор", "колобок", "розыск", "патруль", "дрон",
        "реактор", "скафандр", "кислород", "туманность", "чёрная дыра", "пульсар",
        "маяк", "сигнал", "координаты", "каюта", "обшивка", "люк", "вентиляция",
        "тень", "шёпот", "счётчик", "дверь", "коридор", "кирпич", "дюны", "оазис",
        "купол", "гипердерево", "споры", "дроид", "инвентарь", "награда", "достижение",
        "дневник", "диагностика", "перегрев", "радиация", "метеорит", "штурвал",
        "иллюминатор", "помехи", "тишина", "смена", "рейс", "груз", "причал",
    };

    private static readonly string[] GamePrefixes =
    {
        "Слышу:", "Датчик шепчет:", "Кто-то сказал:", "Вспомнилось:", "Внимание:",
        "Шёпот:", "В памяти всплыло:", "Протокол говорит:",
    };

    private static readonly string[] GameEndings = { ".", "…", "!" };

    private static readonly MarkovThoughtKind[] MarkovKinds =
    {
        MarkovThoughtKind.Everyday, MarkovThoughtKind.Work, MarkovThoughtKind.Faith,
        MarkovThoughtKind.Rumor, MarkovThoughtKind.News, MarkovThoughtKind.Fear,
        MarkovThoughtKind.Joy, MarkovThoughtKind.Aggression, MarkovThoughtKind.Trade,
        MarkovThoughtKind.War, MarkovThoughtKind.Love, MarkovThoughtKind.Philosophy,
        MarkovThoughtKind.Gossip, MarkovThoughtKind.Dream, MarkovThoughtKind.Drunk,
        MarkovThoughtKind.Propaganda, MarkovThoughtKind.Children, MarkovThoughtKind.Tribal,
        MarkovThoughtKind.Machine, MarkovThoughtKind.Grief,
    };

    private static readonly MarkovCorpusStyle[] MarkovStyles =
    {
        MarkovCorpusStyle.Terse, MarkovCorpusStyle.Plain, MarkovCorpusStyle.Formal,
        MarkovCorpusStyle.Poetic, MarkovCorpusStyle.Slangy, MarkovCorpusStyle.Archaic,
        MarkovCorpusStyle.Technical, MarkovCorpusStyle.Prophetic, MarkovCorpusStyle.Childish,
        MarkovCorpusStyle.Military,
    };

    private readonly DeterministicRandom _random;
    private readonly int _cultureIndex;
    private int _count;

    /// <summary>Создаёт поток реплик с детерминированным сидом.</summary>
    /// <param name="seed">Сид потока (0 заменяется на корневой сид TTS).</param>
    /// <param name="cultureIndex">Индекс культуры/диалекта для фраз Маркова (0..15).</param>
    public VoiceChatterStream(ulong seed, int cultureIndex = 0)
    {
        _random = new DeterministicRandom(seed == 0UL ? TtsSeeds.Root : seed);
        int clamped = cultureIndex % 16;
        _cultureIndex = clamped < 0 ? clamped + 16 : clamped;
    }

    /// <summary>Шаблоны фраз-заполнителей (для тестов и документации).</summary>
    public static IReadOnlyList<string> PlaceholderTemplates => Array.AsReadOnly(PlaceholderTemplatesBacking);

    /// <summary>Игровые слова, из которых собираются случайные фразы.</summary>
    public static IReadOnlyList<string> GameWordsPool => Array.AsReadOnly(GameWordsBacking);

    /// <summary>Сколько реплик уже сгенерировано потоком.</summary>
    public int Count => _count;

    /// <summary>Возвращает следующую реплику и паузу после неё.</summary>
    public VoiceChatterPhrase NextPhrase()
    {
        int index = _count++;
        VoiceChatterKind kind = (index % KindCycleLength) switch
        {
            0 or 3 => VoiceChatterKind.Placeholder,
            1 or 5 => VoiceChatterKind.Markov,
            _ => VoiceChatterKind.GameWords,
        };

        string text = kind switch
        {
            VoiceChatterKind.Placeholder => BuildPlaceholder(),
            VoiceChatterKind.Markov => BuildMarkov(),
            _ => BuildGameWords(),
        };

        text = TtsNoticePolicy.Sanitize(text);
        if (text.Length == 0)
        {
            text = PlaceholderTemplatesBacking[0];
        }

        text = TrimToLimit(text, MaxPhraseLength);
        double pause = MinPauseSeconds + (_random.NextDouble() * (MaxPauseSeconds - MinPauseSeconds));
        return new VoiceChatterPhrase(text, kind, Math.Round(pause, 3));
    }

    private string BuildPlaceholder()
        => PlaceholderTemplatesBacking[_random.NextInt(PlaceholderTemplatesBacking.Length)];

    private string BuildMarkov()
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            MarkovThoughtKind kind = MarkovKinds[_random.NextInt(MarkovKinds.Length)];
            MarkovCorpusStyle style = MarkovStyles[_random.NextInt(MarkovStyles.Length)];
            string phrase = MarkovLexicon.BuildPhrase(kind, style, _cultureIndex, _random);
            if (!string.IsNullOrWhiteSpace(phrase))
            {
                return phrase;
            }
        }

        return BuildPlaceholder();
    }

    private string BuildGameWords()
    {
        int count = 3 + _random.NextInt(4);
        var chosen = new string[count];
        string previous = string.Empty;
        for (int i = 0; i < count; i++)
        {
            string word = previous;
            for (int attempt = 0; attempt < 6 && string.Equals(word, previous, StringComparison.Ordinal); attempt++)
            {
                word = GameWordsBacking[_random.NextInt(GameWordsBacking.Length)];
            }

            chosen[i] = word;
            previous = word;
        }

        string joined = string.Join(_random.NextInt(100) < 30 ? ", " : " ", chosen);
        if (joined.Length > 0)
        {
            joined = char.ToUpperInvariant(joined[0]) + joined.Substring(1);
        }

        string prefix = _random.NextInt(100) < 45
            ? GamePrefixes[_random.NextInt(GamePrefixes.Length)] + " "
            : string.Empty;
        string ending = GameEndings[_random.NextInt(GameEndings.Length)];
        return prefix + joined + ending;
    }

    private static string TrimToLimit(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        int cut = maxLength - 1;
        while (cut > maxLength / 2 && !char.IsWhiteSpace(text[cut]))
        {
            cut--;
        }

        if (cut <= maxLength / 2)
        {
            cut = maxLength - 1;
        }

        string shortened = text.Substring(0, cut).TrimEnd(' ', ',', ';', ':', '-', '—');
        return shortened + "…";
    }
}
