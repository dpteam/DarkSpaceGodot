using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Language;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты JSON schema 1 для прогресса обучения и классов переводчиков: round-trip, защита от
/// битых данных, чужая версия схемы и проверка слов по лексикону языка.
/// </summary>
public sealed class AlienLanguageJsonTests
{
    [Fact]
    public void LearningSaveState_RoundTripsTierAndLearnedWords()
    {
        AlienLanguage first = AlienLanguageTestKit.SampleLanguage();
        AlienLanguage second = AlienLanguage.GenerateForRace(
            AlienLanguageTestKit.WorldSeed,
            RaceArchetype.Insectoid,
            1);
        var state = new AlienLanguageLearningState(AlienLanguageTestKit.WorldSeed);
        AlienLanguageLearning firstLearning = state.GetOrCreate(first);
        firstLearning.SetTranslatorTier(AlienTranslatorTier.ClassIII);
        firstLearning.DiscoverWord(first, "peace");
        firstLearning.DiscoverWord(first, "peace");
        firstLearning.DiscoverWord(first, "price");
        firstLearning.DiscoverWord(first, "price");
        firstLearning.DiscoverWord(first, "price");
        firstLearning.DiscoverWord(first, "you");

        AlienLanguageLearning secondLearning = state.GetOrCreate(second, AlienTranslatorTier.Artifact);
        secondLearning.DiscoverWord(second, "gate");

        string json = state.Capture().ToJson();
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"translatorTier\":\"ClassIII\"", json, StringComparison.Ordinal);
        Assert.Contains("\"translatorTier\":\"Artifact\"", json, StringComparison.Ordinal);
        Assert.Contains("\"discoveries\":3", json, StringComparison.Ordinal);

        AlienLearningSaveState parsed = AlienLearningSaveState.FromJson(json);
        Assert.True(AlienLearningSaveState.TryFromJson(json, out AlienLearningSaveState? tried));
        Assert.NotNull(tried);
        AlienLanguageLearningState restored = parsed.ToState();
        Assert.Equal(AlienLanguageTestKit.WorldSeed, restored.WorldSeed);
        Assert.Equal(2, restored.Count);

        Assert.True(restored.TryGet(first.Seed, out AlienLanguageLearning? restoredFirst));
        Assert.NotNull(restoredFirst);
        Assert.Equal(AlienTranslatorTier.ClassIII, restoredFirst!.TranslatorTier);
        Assert.Equal(3, restoredFirst.LearnedWordCount);
        Assert.Equal(1, restoredFirst.MasteredWordCount);
        Assert.Equal(AlienTranslationLevel.Full, restoredFirst.LearnerLevel("price"));
        Assert.Equal(AlienTranslationLevel.Partial, restoredFirst.LearnerLevel("peace"));
        Assert.Equal(AlienTranslationLevel.Partial, restoredFirst.LearnerLevel("you"));
        Assert.Equal(AlienTranslationLevel.Unknown, restoredFirst.LearnerLevel("gate"));

        Assert.True(restored.TryGet(second.Seed, out AlienLanguageLearning? restoredSecond));
        Assert.NotNull(restoredSecond);
        Assert.Equal(AlienTranslatorTier.Artifact, restoredSecond!.TranslatorTier);
        Assert.Equal(AlienTranslationLevel.Partial, restoredSecond.LearnerLevel("gate"));
        Assert.Equal(AlienTranslationLevel.Full, restoredSecond.EffectiveLevel(second, "gate"));

        // Повторный снимок восстановленного состояния даёт тот же JSON.
        Assert.Equal(json, restored.Capture().ToJson());
    }

    [Fact]
    public void LearningSaveState_EmptyState_RoundTrips()
    {
        var state = new AlienLanguageLearningState(123UL);
        string json = state.Capture().ToJson();
        AlienLearningSaveState parsed = AlienLearningSaveState.FromJson(json);
        AlienLanguageLearningState restored = parsed.ToState();
        Assert.Equal(123UL, restored.WorldSeed);
        Assert.Equal(0, restored.Count);
    }

    [Fact]
    public void LearningSaveState_WrongSchema_IsRejected()
    {
        var state = new AlienLanguageLearningState(1UL);
        string json = state.Capture().ToJson().Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal);
        Assert.False(AlienLearningSaveState.TryFromJson(json, out _));

        AlienLearningSaveState save = state.Capture();
        save.SchemaVersion = 99;
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(() => save.Validate());
        Assert.Equal(AlienErrorCode.InvalidSchema, error.Code);
    }

    [Fact]
    public void LearningSaveState_Garbage_IsRejectedWithoutThrowingFromTry()
    {
        Assert.False(AlienLearningSaveState.TryFromJson("{not json", out _));
        Assert.False(AlienLearningSaveState.TryFromJson(string.Empty, out _));
        Assert.False(AlienLearningSaveState.TryFromJson("null", out _));
        Assert.False(AlienLearningSaveState.TryFromJson(null, out _));
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(
            () => AlienLearningSaveState.FromJson("{broken"));
        Assert.Equal(AlienErrorCode.CorruptData, error.Code);
    }

    [Fact]
    public void LearningSaveState_RejectsDuplicateLanguageAndDuplicateWord()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        var state = new AlienLanguageLearningState(AlienLanguageTestKit.WorldSeed);
        AlienLanguageLearning learning = state.GetOrCreate(language);
        learning.DiscoverWord(language, "peace");
        AlienLearningSaveState save = state.Capture();

        save.Languages.Add(new AlienLearningSaveEntry
        {
            LanguageSeed = language.Seed,
            Archetype = language.Archetype.ToString(),
            RaceIndex = language.RaceIndex,
            TranslatorTier = AlienTranslatorTier.None.ToString(),
        });
        AlienLanguageException duplicateLanguage = Assert.Throws<AlienLanguageException>(() => save.Validate());
        Assert.Equal(AlienErrorCode.CorruptData, duplicateLanguage.Code);

        AlienLearningSaveState duplicateWord = state.Capture();
        duplicateWord.Languages[0].Words.Add(new AlienLearnedWordSave
        {
            Meaning = "peace",
            Discoveries = 2,
        });
        AlienLanguageException duplicateWordError = Assert.Throws<AlienLanguageException>(() => duplicateWord.Validate());
        Assert.Equal(AlienErrorCode.CorruptData, duplicateWordError.Code);
    }

    [Fact]
    public void LearningSaveState_RejectsBadTierArchetypeRaceAndDiscoveries()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        var state = new AlienLanguageLearningState(AlienLanguageTestKit.WorldSeed);
        AlienLanguageLearning learning = state.GetOrCreate(language);
        learning.DiscoverWord(language, "peace");

        AlienLearningSaveState badTier = state.Capture();
        badTier.Languages[0].TranslatorTier = "ClassIX";
        Assert.Equal(AlienErrorCode.CorruptData, Assert.Throws<AlienLanguageException>(() => badTier.Validate()).Code);

        AlienLearningSaveState badArchetype = state.Capture();
        badArchetype.Languages[0].Archetype = "Martian";
        Assert.Equal(AlienErrorCode.CorruptData, Assert.Throws<AlienLanguageException>(() => badArchetype.Validate()).Code);

        AlienLearningSaveState badRace = state.Capture();
        badRace.Languages[0].RaceIndex = -1;
        Assert.Equal(AlienErrorCode.CorruptData, Assert.Throws<AlienLanguageException>(() => badRace.Validate()).Code);

        AlienLearningSaveState zeroDiscoveries = state.Capture();
        zeroDiscoveries.Languages[0].Words[0].Discoveries = 0;
        Assert.Equal(AlienErrorCode.CorruptData, Assert.Throws<AlienLanguageException>(() => zeroDiscoveries.Validate()).Code);

        AlienLearningSaveState tooMany = state.Capture();
        tooMany.Languages[0].Words[0].Discoveries = AlienLanguageLearning.MaxDiscoveries + 1;
        Assert.Equal(AlienErrorCode.CorruptData, Assert.Throws<AlienLanguageException>(() => tooMany.Validate()).Code);

        AlienLearningSaveState emptyMeaning = state.Capture();
        emptyMeaning.Languages[0].Words[0].Meaning = " ";
        Assert.Equal(AlienErrorCode.CorruptData, Assert.Throws<AlienLanguageException>(() => emptyMeaning.Validate()).Code);

        AlienLearningSaveState missingWords = state.Capture();
        missingWords.Languages[0].Words = null!;
        Assert.Equal(AlienErrorCode.CorruptData, Assert.Throws<AlienLanguageException>(() => missingWords.Validate()).Code);
    }

    [Fact]
    public void LearningSaveState_UnknownWordMeaning_IsRejectedOnRestore()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        var state = new AlienLanguageLearningState(AlienLanguageTestKit.WorldSeed);
        AlienLanguageLearning learning = state.GetOrCreate(language);
        learning.DiscoverWord(language, "peace");
        AlienLearningSaveState save = state.Capture();
        save.Languages[0].Words[0].Meaning = "nonexistent_root";
        save.Validate();
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(() => save.ToState());
        Assert.Equal(AlienErrorCode.CorruptData, error.Code);
    }

    [Fact]
    public void LearningSaveState_RejectsMissingLanguagesArray()
    {
        AlienLearningSaveState save = new()
        {
            SchemaVersion = AlienLearningSaveState.CurrentSchemaVersion,
            Languages = null!,
        };
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(() => save.Validate());
        Assert.Equal(AlienErrorCode.CorruptData, error.Code);
    }
}
