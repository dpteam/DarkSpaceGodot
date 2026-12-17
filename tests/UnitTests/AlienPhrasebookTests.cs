using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Language;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты книги фраз и словаря Phase 1: детерминизм, покрытие категорий и лексикона,
/// произношение, грамматические частицы и пригодность alien-текста для письменности.
/// </summary>
public sealed class AlienPhrasebookTests
{
    [Fact]
    public void Generate_SameLanguage_IsDeterministic()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook first = AlienPhrasebook.Generate(language);
        AlienPhrasebook second = AlienPhrasebook.Generate(language);
        Assert.Equal(language.Seed, first.LanguageSeed);
        Assert.Equal(first.Entries.Count, second.Entries.Count);
        Assert.Equal(first.Dictionary.Count, second.Dictionary.Count);
        Assert.Equal(first.Signature(), second.Signature());
    }

    [Fact]
    public void Generate_DifferentLanguages_Differ()
    {
        AlienLanguage first = AlienLanguageTestKit.SampleLanguage();
        AlienLanguage second = AlienLanguage.GenerateForRace(
            AlienLanguageTestKit.WorldSeed,
            RaceArchetype.Insectoid,
            1);
        AlienPhrasebook firstBook = AlienPhrasebook.Generate(first);
        AlienPhrasebook secondBook = AlienPhrasebook.Generate(second);
        Assert.NotEqual(firstBook.Signature(), secondBook.Signature());
    }

    [Fact]
    public void Phrasebook_CoversCommonCategoriesAndPhrases()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        Assert.True(book.Entries.Count >= 20, $"Ожидалось минимум 20 фраз, найдено {book.Entries.Count}.");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var categories = new HashSet<AlienPhraseCategory>();
        foreach (AlienPhrasebookEntry entry in book.Entries)
        {
            Assert.True(keys.Add(entry.Key), $"Повторный ключ фразы: {entry.Key}");
            categories.Add(entry.Category);
            Assert.False(string.IsNullOrWhiteSpace(entry.Russian));
            Assert.False(string.IsNullOrWhiteSpace(entry.Literal));
            Assert.False(string.IsNullOrWhiteSpace(entry.Alien));
            Assert.False(string.IsNullOrWhiteSpace(entry.Phonemes));
            Assert.NotEmpty(entry.Words);
            Assert.True(entry.ContentWordCount >= 1, $"Фраза без знаменательных слов: {entry.Key}");
            string joined = string.Join(' ', System.Linq.Enumerable.Select(entry.Words, word => word.Form));
            Assert.Equal(entry.Alien, joined);
        }

        foreach (AlienPhraseCategory category in Enum.GetValues<AlienPhraseCategory>())
        {
            Assert.Contains(category, categories);
            Assert.NotEmpty(book.ForCategory(category));
            Assert.All(book.ForCategory(category), entry => Assert.Equal(category, entry.Category));
        }
    }

    [Fact]
    public void Phrasebook_EveryWordMatchesDictionaryAndPhonology()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        foreach (AlienPhrasebookEntry entry in book.Entries)
        {
            foreach (AlienPhrasebookWord word in entry.Words)
            {
                Assert.True(language.Phonology.IsValidWord(word.Form), $"Слово «{word.Form}» невалидно.");
                if (word.IsParticle)
                {
                    Assert.StartsWith("particle.", word.Meaning, StringComparison.Ordinal);
                    continue;
                }

                AlienDictionaryEntry? article = book.DictionaryWord(word.Meaning);
                Assert.NotNull(article);
                Assert.Equal(word.Form, article!.Form);
                Assert.Equal(word.RussianGloss, article.RussianGloss);
            }
        }
    }

    [Fact]
    public void Phrasebook_PhonemesMatchVoiceProfileForEveryEntry()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        foreach (AlienPhrasebookEntry entry in book.Entries)
        {
            string spoken = entry.IsQuestion ? entry.Alien + "?" : entry.Alien;
            AlienSpeakableUtterance utterance = language.Voice.Speak(spoken);
            Assert.Equal(utterance.Text, entry.Phonemes);
            Assert.NotEmpty(utterance.Tokens);
            Assert.Equal(entry.IsQuestion, utterance.Question);
            Assert.True(utterance.EstimatedDurationMs > 0);
        }
    }

    [Fact]
    public void Phrasebook_AlienTextTranscribesWithoutPunctuation()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        foreach (AlienPhrasebookEntry entry in book.Entries)
        {
            Assert.DoesNotContain('.', entry.Alien);
            Assert.DoesNotContain('?', entry.Alien);
            Assert.DoesNotContain('!', entry.Alien);
            AlienTranscription transcription = language.Script.Transcribe(entry.Alien);
            Assert.True(transcription.GlyphCount > 0, $"Фраза {entry.Key} не транскрибируется.");
            Assert.True(transcription.WordCount >= 1);
        }
    }

    [Fact]
    public void Phrasebook_QuestionEntriesHonorGrammarStrategy()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        bool usesParticle = language.Grammar.Question is AlienQuestionStrategy.Particle
            or AlienQuestionStrategy.ParticleAndInversion;
        int questionEntries = 0;
        foreach (AlienPhrasebookEntry entry in book.Entries)
        {
            if (!entry.IsQuestion)
            {
                continue;
            }

            questionEntries++;
            bool hasParticle = false;
            foreach (AlienPhrasebookWord word in entry.Words)
            {
                if (word.Meaning == "particle.question")
                {
                    hasParticle = true;
                    Assert.Equal(language.Grammar.QuestionParticle, word.Form);
                }
            }

            Assert.Equal(usesParticle, hasParticle);
            Assert.Equal("(вопрос)", entry.Literal[^"(вопрос)".Length..]);
        }

        Assert.True(questionEntries >= 5);
    }

    [Fact]
    public void Phrasebook_NegationAndFutureHonorGrammar()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        foreach (string key in new[] { "ui.no", "ui.stop", "danger.no_fear" })
        {
            AlienPhrasebookEntry entry = book.Require(key);
            Assert.Contains(entry.Words, word => word.Meaning == "particle.negation"
                && word.Form == language.Grammar.NegationParticle);
        }

        AlienPhrasebookEntry death = book.Require("danger.death");
        bool futureParticleExpected = language.Grammar.Tense == AlienTenseStrategy.Particle;
        bool hasFuture = false;
        foreach (AlienPhrasebookWord word in death.Words)
        {
            if (word.Meaning == "particle.future")
            {
                hasFuture = true;
                Assert.Equal(language.Grammar.FutureParticle, word.Form);
            }
        }

        Assert.Equal(futureParticleExpected, hasFuture);
        Assert.EndsWith("(будущее)", death.Literal, StringComparison.Ordinal);
    }

    [Fact]
    public void Phrasebook_TradePriceHonorsAdjectiveOrder()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        AlienPhrasebookEntry price = book.Require("trade.price");
        string good = language.Lexicon.Word("good");
        string priceWord = language.Lexicon.Word("price");
        int goodIndex = IndexOfWord(price, good);
        int priceIndex = IndexOfWord(price, priceWord);
        Assert.True(goodIndex >= 0 && priceIndex >= 0);
        if (language.Grammar.AdjectiveOrder == AlienAdjectiveOrder.After)
        {
            Assert.True(priceIndex < goodIndex, "При порядке After существительное должно идти перед прилагательным.");
        }
        else
        {
            Assert.True(goodIndex < priceIndex, "При порядке Before прилагательное должно идти перед существительным.");
        }
    }

    [Fact]
    public void Dictionary_CoversAllLexiconRootsWithPronunciation()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        Assert.Equal(language.Lexicon.Roots.Count, book.Dictionary.Count);
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            AlienDictionaryEntry? article = book.DictionaryWord(root.Meaning);
            Assert.NotNull(article);
            Assert.Equal(root.Form, article!.Form);
            Assert.Equal(root.RussianGloss, article.RussianGloss);
            Assert.Equal(root.Class, article.Class);
            Assert.Equal(language.Voice.SpeakableText(root.Form), article.Phonemes);
            AlienDictionaryEntry? byForm = book.DictionaryByForm(root.Form);
            Assert.NotNull(byForm);
            Assert.Equal(root.Meaning, byForm!.Meaning);
        }
    }

    [Fact]
    public void Phrasebook_LookupAndValidation()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        book.Validate();
        Assert.NotNull(book.Find("ui.hello"));
        Assert.Equal("ui.hello", book.Require("ui.hello").Key);
        Assert.Null(book.Find("missing"));
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(() => book.Require("missing"));
        Assert.Equal(AlienErrorCode.InvalidParameter, error.Code);

        Assert.Null(book.DictionaryWord("missing"));
        Assert.Null(book.DictionaryByForm("zzzz"));
        Assert.Throws<ArgumentNullException>(() => AlienPhrasebook.Generate(null!));
    }

    [Fact]
    public void Phrasebook_AllArchetypesProduceSpeakableTranscribableEntries()
    {
        foreach (RaceArchetype archetype in Enum.GetValues<RaceArchetype>())
        {
            AlienLanguage language = AlienLanguage.GenerateForRace(AlienLanguageTestKit.WorldSeed, archetype, 1);
            AlienPhrasebook book = AlienPhrasebook.Generate(language);
            Assert.True(book.Entries.Count >= 20);
            foreach (AlienPhrasebookEntry entry in book.Entries)
            {
                Assert.False(string.IsNullOrWhiteSpace(entry.Phonemes));
                AlienTranscription transcription = language.Script.Transcribe(entry.Alien);
                Assert.True(transcription.GlyphCount > 0);
            }
        }
    }

    private static int IndexOfWord(AlienPhrasebookEntry entry, string form)
    {
        for (int index = 0; index < entry.Words.Count; index++)
        {
            if (string.Equals(entry.Words[index].Form, form, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }
}
