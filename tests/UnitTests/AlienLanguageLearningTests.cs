using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Language;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты модели переводчика и обучения Phase 1: монотонные переходы Unknown → Partial → Full,
/// открытие слов учеником, частичный перевод фраз и детерминизм.
/// </summary>
public sealed class AlienLanguageLearningTests
{
    [Fact]
    public void TranslatorCatalog_ProfilesAreCompleteAndMonotonic()
    {
        Assert.Equal(7, AlienTranslatorCatalog.Profiles.Count);
        int previousPartial = -1;
        int previousFull = -1;
        for (int index = 0; index < AlienTranslatorCatalog.Profiles.Count; index++)
        {
            AlienTranslatorTierProfile profile = AlienTranslatorCatalog.Profiles[index];
            Assert.Equal((AlienTranslatorTier)index, profile.Tier);
            Assert.False(string.IsNullOrWhiteSpace(profile.Roman));
            Assert.False(string.IsNullOrWhiteSpace(profile.RussianName));
            Assert.InRange(profile.PartialThresholdPermille, 0, 1000);
            Assert.InRange(profile.FullThresholdPermille, 0, 1000);
            Assert.True(profile.FullThresholdPermille <= profile.PartialThresholdPermille);
            Assert.True(profile.PartialThresholdPermille >= previousPartial);
            Assert.True(profile.FullThresholdPermille >= previousFull);
            previousPartial = profile.PartialThresholdPermille;
            previousFull = profile.FullThresholdPermille;
        }

        Assert.Equal(0, AlienTranslatorCatalog.Profile(AlienTranslatorTier.None).PartialThresholdPermille);
        Assert.Equal(1000, AlienTranslatorCatalog.Profile(AlienTranslatorTier.Artifact).PartialThresholdPermille);
        Assert.True(AlienTranslatorCatalog.Profile(AlienTranslatorTier.Artifact).IsArtifact);
        Assert.False(AlienTranslatorCatalog.Profile(AlienTranslatorTier.ClassV).IsArtifact);
        Assert.Contains("Переводчик III", AlienTranslatorCatalog.Describe(AlienTranslatorTier.ClassIII));
    }

    [Fact]
    public void TranslatorCatalog_UndefinedTierThrowsTypedError()
    {
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(
            () => AlienTranslatorCatalog.Profile((AlienTranslatorTier)99));
        Assert.Equal(AlienErrorCode.InvalidParameter, error.Code);
        Assert.False(AlienTranslatorCatalog.IsDefined((AlienTranslatorTier)(-1)));
    }

    [Fact]
    public void TranslatorCatalog_CycleAndParse()
    {
        Assert.Equal(AlienTranslatorTier.ClassI, AlienTranslatorCatalog.Cycle(AlienTranslatorTier.None, 1));
        Assert.Equal(AlienTranslatorTier.None, AlienTranslatorCatalog.Cycle(AlienTranslatorTier.Artifact, 1));
        Assert.Equal(AlienTranslatorTier.Artifact, AlienTranslatorCatalog.Cycle(AlienTranslatorTier.None, -1));
        Assert.True(AlienTranslatorCatalog.TryParse("classIII", out AlienTranslatorTier parsed));
        Assert.Equal(AlienTranslatorTier.ClassIII, parsed);
        Assert.True(AlienTranslatorCatalog.TryParse("Artifact", out parsed));
        Assert.Equal(AlienTranslatorTier.Artifact, parsed);
        Assert.False(AlienTranslatorCatalog.TryParse("99", out _));
        Assert.False(AlienTranslatorCatalog.TryParse("bogus", out _));
        Assert.False(AlienTranslatorCatalog.TryParse(null, out _));
        Assert.False(AlienTranslatorCatalog.TryParse(" ", out _));
    }

    [Fact]
    public void WordRating_IsDeterministicBoundedAndRespectsBasicDiscount()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            int first = AlienTranslatorCatalog.WordRatingPermille(language, root.Meaning);
            int second = AlienTranslatorCatalog.WordRatingPermille(language, root.Meaning);
            Assert.Equal(first, second);
            Assert.InRange(first, 0, 999);
        }

        // Базовая скидка применяется к рейтингу детерминированно (0..999 остаётся в диапазоне).
        ulong hash = AlienLanguageSeeds.For(
            language.Seed,
            AlienSeedPurpose.TranslatorPick,
            SeedHelper.FromString("price"),
            0L,
            0);
        int raw = AlienLanguageSeeds.Permille(hash);
        int expected = (raw * AlienTranslatorCatalog.BasicWordRatingPercent) / 100;
        Assert.Equal(expected, AlienTranslatorCatalog.WordRatingPermille(language, "price"));
        Assert.True(AlienTranslatorCatalog.IsBasicMeaning("price"));
        Assert.False(AlienTranslatorCatalog.IsBasicMeaning("void"));
    }

    [Fact]
    public void TranslatorLevel_MatchesThresholdsAndIsMonotonicAcrossTiers()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        var seen = new HashSet<AlienTranslationLevel>();
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            int rating = AlienTranslatorCatalog.WordRatingPermille(language, root.Meaning);
            AlienTranslationLevel previous = AlienTranslationLevel.Unknown;
            foreach (AlienTranslatorTier tier in Enum.GetValues<AlienTranslatorTier>())
            {
                AlienTranslatorTierProfile profile = AlienTranslatorCatalog.Profile(tier);
                AlienTranslationLevel expected;
                if (profile.FullThresholdPermille > 0 && rating < profile.FullThresholdPermille)
                {
                    expected = AlienTranslationLevel.Full;
                }
                else if (profile.PartialThresholdPermille > 0 && rating < profile.PartialThresholdPermille)
                {
                    expected = AlienTranslationLevel.Partial;
                }
                else
                {
                    expected = AlienTranslationLevel.Unknown;
                }

                AlienTranslationLevel actual = AlienTranslatorCatalog.TranslatorLevel(language, tier, root.Meaning);
                Assert.Equal(expected, actual);
                Assert.True(actual >= previous, $"Понижение уровня у слова {root.Meaning} на {tier}.");
                previous = actual;
                if (tier == AlienTranslatorTier.None)
                {
                    Assert.Equal(AlienTranslationLevel.Unknown, actual);
                }

                if (tier == AlienTranslatorTier.Artifact)
                {
                    Assert.Equal(AlienTranslationLevel.Full, actual);
                }

                seen.Add(actual);
            }
        }

        Assert.Contains(AlienTranslationLevel.Unknown, seen);
        Assert.Contains(AlienTranslationLevel.Partial, seen);
        Assert.Contains(AlienTranslationLevel.Full, seen);
    }

    [Fact]
    public void Learning_DiscoverWord_MovesThroughUnknownPartialFull()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        string word = language.Lexicon.Word("peace");
        var learning = new AlienLanguageLearning(language);
        Assert.Equal(AlienTranslationLevel.Unknown, learning.LearnerLevel("peace"));

        AlienWordDiscovery first = learning.DiscoverWord(language, "peace");
        Assert.True(first.IsNew);
        Assert.Equal(1, first.Discoveries);
        Assert.Equal(AlienTranslationLevel.Unknown, first.LevelBefore);
        Assert.Equal(AlienTranslationLevel.Partial, first.LevelAfter);
        Assert.Equal(word, first.Form);

        AlienWordDiscovery byForm = learning.DiscoverWord(language, word);
        Assert.False(byForm.IsNew);
        Assert.Equal(2, byForm.Discoveries);
        Assert.Equal(AlienTranslationLevel.Partial, byForm.LevelBefore);
        Assert.Equal(AlienTranslationLevel.Partial, byForm.LevelAfter);

        AlienWordDiscovery third = learning.DiscoverWord(language, "peace");
        Assert.Equal(3, third.Discoveries);
        Assert.Equal(AlienTranslationLevel.Partial, third.LevelBefore);
        Assert.Equal(AlienTranslationLevel.Full, third.LevelAfter);

        AlienWordDiscovery fourth = learning.DiscoverWord(language, "peace");
        Assert.Equal(4, fourth.Discoveries);
        Assert.Equal(AlienTranslationLevel.Full, fourth.LevelBefore);
        Assert.Equal(AlienTranslationLevel.Full, fourth.LevelAfter);
        Assert.Equal(AlienTranslationLevel.Full, learning.LearnerLevel("peace"));
        Assert.Equal(1, learning.LearnedWordCount);
        Assert.Equal(1, learning.MasteredWordCount);
    }

    [Fact]
    public void Learning_LearnerMakesWordsKnownWithoutTranslator()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        AlienPhrasebookEntry entry = book.Require("ui.hello");
        var learning = new AlienLanguageLearning(language, AlienTranslatorTier.None);

        AlienPhraseTranslation initial = learning.TranslatePhrase(language, entry);
        Assert.Equal(AlienTranslationLevel.Unknown, initial.Level);
        Assert.Equal(0, initial.CoveragePercent);
        Assert.Equal(entry.Alien, initial.DisplayRussian);
        Assert.Contains("недоступен", initial.Note, StringComparison.Ordinal);
        Assert.False(initial.IsInexact);
        Assert.False(initial.IsGuess);
        Assert.All(initial.Words, word => Assert.Equal(AlienTranslationLevel.Unknown, word.Level));

        learning.DiscoverWord(language, "peace");
        AlienPhraseTranslation half = learning.TranslatePhrase(language, entry);
        Assert.Equal(AlienTranslationLevel.Partial, half.Level);
        Assert.Equal(25, half.CoveragePercent);
        Assert.True(half.IsInexact);
        Assert.True(half.IsGuess);
        Assert.Contains("неточен", half.Note, StringComparison.Ordinal);
        Assert.Contains(language.Lexicon.Root("peace")!.RussianGloss, half.DisplayRussian, StringComparison.Ordinal);
        Assert.Contains("[" + language.Lexicon.Word("you") + "]", half.DisplayRussian, StringComparison.Ordinal);

        for (int i = 1; i < AlienLanguageLearning.DiscoveriesForFull; i++)
        {
            learning.DiscoverWord(language, "peace");
        }

        for (int i = 0; i < AlienLanguageLearning.DiscoveriesForFull; i++)
        {
            learning.DiscoverWord(language, "you");
        }

        AlienPhraseTranslation full = learning.TranslatePhrase(language, entry);
        Assert.Equal(AlienTranslationLevel.Full, full.Level);
        Assert.Equal(100, full.CoveragePercent);
        Assert.False(full.IsInexact);
        Assert.False(full.IsGuess);
        Assert.Equal(entry.Russian, full.DisplayRussian);
        Assert.Equal("перевод полный", full.Note);
    }

    [Fact]
    public void Learning_TierChangesWordAndPhraseTranslations()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        var learning = new AlienLanguageLearning(language, AlienTranslatorTier.None);
        AlienWordTranslation none = learning.TranslateWord(language, "price");
        Assert.Equal(AlienTranslationLevel.Unknown, none.Level);
        Assert.False(none.FromTranslator);
        Assert.Equal(0, none.ConfidencePercent);

        AlienPhrasebookEntry priceEntry = book.Require("trade.price");
        AlienPhraseTranslation unknownPhrase = learning.TranslatePhrase(language, priceEntry);
        Assert.Equal(AlienTranslationLevel.Unknown, unknownPhrase.Level);
        Assert.Equal(priceEntry.Alien, unknownPhrase.DisplayRussian);

        // Находим слово, которое Class I понимает частично, а Artifact — полностью.
        AlienRoot? partialRoot = null;
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            if (AlienTranslatorCatalog.TranslatorLevel(language, AlienTranslatorTier.ClassI, root.Meaning)
                == AlienTranslationLevel.Partial)
            {
                partialRoot = root;
                break;
            }
        }

        Assert.NotNull(partialRoot);
        learning.SetTranslatorTier(AlienTranslatorTier.ClassI);
        AlienWordTranslation partial = learning.TranslateWord(language, partialRoot!.Meaning);
        Assert.Equal(AlienTranslationLevel.Partial, partial.Level);
        Assert.True(partial.FromTranslator);
        Assert.Equal(50, partial.ConfidencePercent);

        // Повышение класса не понижает уровень ни для одного слова.
        AlienTranslationLevel[] previous = new AlienTranslationLevel[language.Lexicon.Roots.Count];
        for (int i = 0; i < previous.Length; i++)
        {
            previous[i] = learning.TranslateWord(language, language.Lexicon.Roots[i].Meaning).Level;
        }

        foreach (AlienTranslatorTier tier in new[]
                 {
                     AlienTranslatorTier.ClassII, AlienTranslatorTier.ClassIII, AlienTranslatorTier.ClassIV,
                     AlienTranslatorTier.ClassV, AlienTranslatorTier.Artifact,
                 })
        {
            learning.SetTranslatorTier(tier);
            for (int i = 0; i < previous.Length; i++)
            {
                AlienWordTranslation translation = learning.TranslateWord(language, language.Lexicon.Roots[i].Meaning);
                Assert.True(translation.Level >= previous[i], $"Понижение уровня слова {language.Lexicon.Roots[i].Meaning} на {tier}.");
                Assert.Equal(translation.Level != AlienTranslationLevel.Unknown, translation.FromTranslator);
                previous[i] = translation.Level;
            }
        }

        learning.SetTranslatorTier(AlienTranslatorTier.Artifact);
        AlienPhraseTranslation fullPhrase = learning.TranslatePhrase(language, priceEntry);
        Assert.Equal(AlienTranslationLevel.Full, fullPhrase.Level);
        Assert.Equal(100, fullPhrase.CoveragePercent);
        Assert.Equal(priceEntry.Russian, fullPhrase.DisplayRussian);
        Assert.All(fullPhrase.Words, word => Assert.Equal(AlienTranslationLevel.Full, word.Level));

        Assert.Equal(AlienTranslatorTier.None, learning.CycleTranslatorTier(1));
        Assert.Throws<AlienLanguageException>(() => learning.SetTranslatorTier((AlienTranslatorTier)42));
    }

    [Fact]
    public void Learning_DiscoverWordsFromText_FindsOnlyLexiconWordsAndIgnoresPunctuation()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        AlienPhrasebookEntry entry = book.Require("nav.go_home");
        var learning = new AlienLanguageLearning(language);
        IReadOnlyList<AlienWordDiscovery> first = learning.DiscoverWordsFromText(
            language,
            entry.Alien.ToUpperInvariant() + " ??? zzzz");
        Assert.Equal(3, first.Count);
        Assert.All(first, discovery => Assert.True(discovery.IsNew));
        Assert.Equal(3, learning.LearnedWordCount);

        IReadOnlyList<AlienWordDiscovery> second = learning.DiscoverWordsFromText(language, entry.Alien);
        Assert.Equal(3, second.Count);
        Assert.All(second, discovery => Assert.Equal(2, discovery.Discoveries));
        Assert.All(second, discovery => Assert.False(discovery.IsNew));

        Assert.Throws<AlienLanguageException>(() => learning.DiscoverWordsFromText(language, "   "));
        Assert.Throws<AlienLanguageException>(() => learning.DiscoverWord(language, "not-a-word"));
    }

    [Fact]
    public void Learning_DiscoverEntry_SkipsParticlesAndIncrementsContentWords()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        AlienPhrasebookEntry entry = book.Require("danger.death");
        var learning = new AlienLanguageLearning(language);
        IReadOnlyList<AlienWordDiscovery> discoveries = learning.DiscoverEntry(language, entry);
        Assert.Equal(entry.ContentWordCount, discoveries.Count);
        foreach (AlienWordDiscovery discovery in discoveries)
        {
            Assert.NotNull(language.Lexicon.Root(discovery.Meaning));
            Assert.False(discovery.Meaning.StartsWith("particle.", StringComparison.Ordinal));
        }

        Assert.Equal(entry.ContentWordCount, learning.LearnedWordCount);
    }

    [Fact]
    public void Learning_StateContainerCachesResetsAndValidatesLanguage()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        var state = new AlienLanguageLearningState(AlienLanguageTestKit.WorldSeed);
        AlienLanguageLearning first = state.GetOrCreate(language);
        AlienLanguageLearning second = state.GetOrCreate(language);
        Assert.Same(first, second);
        Assert.Equal(1, state.Count);
        Assert.True(state.TryGet(language.Seed, out AlienLanguageLearning? cached));
        Assert.Same(first, cached);

        AlienLanguageLearning withTier = state.GetOrCreate(language, AlienTranslatorTier.ClassIII);
        Assert.Same(first, withTier);
        Assert.Equal(AlienTranslatorTier.None, first.TranslatorTier);

        first.DiscoverWord(language, "peace");
        first.SetTranslatorTier(AlienTranslatorTier.ClassII);
        Assert.Equal(1, first.LearnedWordCount);
        Assert.NotNull(first.Discoveries);
        first.Reset();
        Assert.Equal(0, first.LearnedWordCount);
        Assert.Equal(AlienTranslatorTier.None, first.TranslatorTier);

        state.Clear();
        Assert.Equal(0, state.Count);
        Assert.False(state.TryGet(language.Seed, out _));

        AlienLanguage other = AlienLanguage.GenerateForRace(AlienLanguageTestKit.WorldSeed, RaceArchetype.Human, 2);
        Assert.Throws<AlienLanguageException>(() => first.DiscoverWord(other, "peace"));
        Assert.Throws<AlienLanguageException>(() => first.TranslateWord(other, "peace"));
        Assert.Throws<AlienLanguageException>(() => first.TranslatePhrase(other, AlienPhrasebook.Generate(other).Entries[0]));
        Assert.Throws<ArgumentNullException>(() => first.DiscoverWord(null!, "peace"));
    }

    [Fact]
    public void Learning_IdentityIsDeterministicPerLanguage()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        var first = new AlienLanguageLearning(language, AlienTranslatorTier.ClassIV);
        var second = new AlienLanguageLearning(language, AlienTranslatorTier.ClassIV);
        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        for (int round = 0; round < 3; round++)
        {
            foreach (AlienPhrasebookEntry entry in book.Entries)
            {
                first.DiscoverEntry(language, entry);
                second.DiscoverEntry(language, entry);
            }
        }

        AssertSameProgress(first, second, language, book);
    }

    private static void AssertSameProgress(
        AlienLanguageLearning first,
        AlienLanguageLearning second,
        AlienLanguage language,
        AlienPhrasebook book)
    {
        Assert.Equal(first.Discoveries.Count, second.Discoveries.Count);
        foreach (KeyValuePair<string, int> pair in first.Discoveries)
        {
            Assert.True(second.Discoveries.TryGetValue(pair.Key, out int other));
            Assert.Equal(pair.Value, other);
        }

        foreach (AlienPhrasebookEntry entry in book.Entries)
        {
            Assert.Equal(
                first.TranslatePhrase(language, entry).Signature(),
                second.TranslatePhrase(language, entry).Signature());
        }
    }
}
