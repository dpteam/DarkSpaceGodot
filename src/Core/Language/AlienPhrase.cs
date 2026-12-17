using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Language;

/// <summary>Фраза/реплика на инопланетном языке с русским переводом и фонемной строкой.</summary>
/// <param name="Kind">Вид фразы.</param>
/// <param name="Alien">Романизированный alien-текст.</param>
/// <param name="Russian">Русский перевод.</param>
/// <param name="Literal">Буквальный подстрочник.</param>
/// <param name="Phonemes">Фонемная строка для TTS (заполняется голосовым профилем).</param>
public sealed record AlienPhrase(
    AlienPhraseKind Kind,
    string Alien,
    string Russian,
    string Literal,
    string Phonemes)
{
    /// <summary>Создаёт фразу без фонемной строки.</summary>
    /// <param name="kind">Вид фразы.</param>
    /// <param name="alien">Alien-текст.</param>
    /// <param name="russian">Русский перевод.</param>
    /// <param name="literal">Буквальный подстрочник.</param>
    public static AlienPhrase Create(AlienPhraseKind kind, string alien, string russian, string literal)
        => new(kind, alien, russian, literal, string.Empty);
}

/// <summary>Генератор базовых фраз языка: приветствие, угроза, торговля, вопрос, благодарность.</summary>
/// <remarks>
/// Фразы — данные для будущих диалогов и субтитров; синтаксис упрощён (2–4 слова),
/// но использует реальные корни, частицы и порядок прилагательных из грамматики языка.
/// </remarks>
public static class AlienPhraseGenerator
{
    /// <summary>Генерирует набор из пяти фраз.</summary>
    /// <param name="lexicon">Лексикон языка.</param>
    /// <param name="grammar">Грамматика языка.</param>
    public static IReadOnlyList<AlienPhrase> Generate(
        AlienLexicon lexicon,
        AlienGrammar grammar)
    {
        ArgumentNullException.ThrowIfNull(lexicon);
        ArgumentNullException.ThrowIfNull(grammar);

        string peace = lexicon.Word("peace");
        string you = lexicon.Word("you");
        string death = lexicon.Word("death");
        string price = lexicon.Word("price");
        string good = lexicon.Word("good");
        string go = lexicon.Word("go");
        string where = lexicon.Word("where");
        string honor = lexicon.Word("honor");

        string question = UsesQuestionParticle(grammar.Question) ? grammar.QuestionParticle : string.Empty;
        string tenseParticle = grammar.Tense == AlienTenseStrategy.Particle ? grammar.FutureParticle : string.Empty;

        var phrases = new List<AlienPhrase>(5)
        {
            AlienPhrase.Create(
                AlienPhraseKind.Greeting,
                Join(peace, you),
                "Мир тебе.",
                "мир ты"),
            AlienPhrase.Create(
                AlienPhraseKind.Threat,
                Join(death, you, tenseParticle),
                "Смерть придёт к тебе.",
                "смерть ты (будущее)"),
            AlienPhrase.Create(
                AlienPhraseKind.Trade,
                grammar.AdjectiveOrder == AlienAdjectiveOrder.After
                    ? Join(price, good, question)
                    : Join(good, price, question),
                "Хорошая цена?",
                "цена хорошая (вопрос)"),
            AlienPhrase.Create(
                AlienPhraseKind.Question,
                Join(you, go, where, question),
                "Куда ты идёшь?",
                "ты идти где (вопрос)"),
            AlienPhrase.Create(
                AlienPhraseKind.Thanks,
                Join(honor, you),
                "Честь тебе.",
                "честь ты"),
        };

        foreach (AlienPhrase phrase in phrases)
        {
            if (string.IsNullOrWhiteSpace(phrase.Alien) || string.IsNullOrWhiteSpace(phrase.Russian))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidParameter,
                    "Фраза получилась пустой.");
            }
        }

        return phrases.AsReadOnly();
    }

    private static bool UsesQuestionParticle(AlienQuestionStrategy strategy)
        => strategy is AlienQuestionStrategy.Particle or AlienQuestionStrategy.ParticleAndInversion;

    private static string Join(params string[] words)
    {
        var parts = new List<string>(words.Length);
        foreach (string word in words)
        {
            if (!string.IsNullOrWhiteSpace(word))
            {
                parts.Add(word);
            }
        }

        return string.Join(' ', parts);
    }
}