using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Language;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты языка: детерминизм, фонология, грамматика, лексикон, фразы и состояние.</summary>
public sealed class AlienLanguageTests
{
    [Fact]
    public void Generate_SameSeedAndArchetype_IsDeterministic()
    {
        AlienLanguage first = AlienLanguageTestKit.SampleLanguage();
        AlienLanguage second = AlienLanguageTestKit.SampleLanguage();
        Assert.Equal(first.Signature(), second.Signature());
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(first.RussianName, second.RussianName);
    }

    [Fact]
    public void Generate_DifferentSeeds_Differ()
    {
        AlienLanguage first = AlienLanguage.Generate(AlienLanguageTestKit.WorldSeed, 1UL);
        AlienLanguage second = AlienLanguage.Generate(AlienLanguageTestKit.WorldSeed, 2UL);
        Assert.NotEqual(first.Signature(), second.Signature());
        Assert.NotEqual(first.Seed, second.Seed);
    }

    [Fact]
    public void GenerateForRace_SameIndex_IsDeterministic()
    {
        AlienLanguage first = AlienLanguage.GenerateForRace(
            AlienLanguageTestKit.WorldSeed,
            RaceArchetype.Insectoid,
            3);
        AlienLanguage second = AlienLanguage.GenerateForRace(
            AlienLanguageTestKit.WorldSeed,
            RaceArchetype.Insectoid,
            3);
        Assert.Equal(first.Signature(), second.Signature());
        Assert.Equal(RaceArchetype.Insectoid, first.Archetype);
        Assert.Equal(3, first.RaceIndex);
    }

    [Fact]
    public void GenerateForRace_DifferentIndices_Differ()
    {
        AlienLanguage first = AlienLanguage.GenerateForRace(
            AlienLanguageTestKit.WorldSeed,
            RaceArchetype.Amphibious,
            0);
        AlienLanguage second = AlienLanguage.GenerateForRace(
            AlienLanguageTestKit.WorldSeed,
            RaceArchetype.Amphibious,
            1);
        Assert.NotEqual(first.Signature(), second.Signature());
    }

    [Fact]
    public void Generate_FromRaceData_IsDeterministic()
    {
        var race = new RaceData(
            RaceArchetype.Cyborg,
            "Тест",
            "Культура",
            new[] { "черта" },
            "мир",
            "описание",
            0x1234_5678UL);
        AlienLanguage first = AlienLanguage.Generate(AlienLanguageTestKit.WorldSeed, race);
        AlienLanguage second = AlienLanguage.Generate(AlienLanguageTestKit.WorldSeed, race);
        Assert.Equal(first.Signature(), second.Signature());
        Assert.Equal(RaceArchetype.Cyborg, first.Archetype);
    }

    [Fact]
    public void SeedFor_MatchesRaceSeedConvention()
    {
        ulong expected = SeedHelper.Combine(
            AlienLanguageTestKit.WorldSeed,
            "race",
            (ulong)(((int)RaceArchetype.Fungoid * AlienLanguageSeeds.RaceSeedStride) + 4));
        expected = SeedHelper.Combine(expected, SeedHelper.FromString("language"));
        Assert.Equal(expected, AlienLanguage.SeedFor(
            AlienLanguageTestKit.WorldSeed,
            RaceArchetype.Fungoid,
            4));
    }

    [Fact]
    public void Phonology_InventoriesAreNonEmptyAndUnique()
    {
        AlienPhonology phonology = AlienLanguageTestKit.SampleLanguage().Phonology;
        Assert.NotEmpty(phonology.Consonants);
        Assert.NotEmpty(phonology.Vowels);
        var codes = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienPhoneme phoneme in phonology.Consonants)
        {
            Assert.True(codes.Add(phoneme.Code));
            Assert.False(phoneme.IsVowel);
            Assert.NotNull(AlienPhonemeCatalog.Find(phoneme.Code));
        }

        foreach (AlienPhoneme phoneme in phonology.Vowels)
        {
            Assert.True(codes.Add(phoneme.Code));
            Assert.True(phoneme.IsVowel);
            Assert.NotNull(AlienPhonemeCatalog.Find(phoneme.Code));
        }
    }

    [Fact]
    public void Phonology_SyllableShapesAndClustersAreValid()
    {
        AlienPhonology phonology = AlienLanguageTestKit.SampleLanguage().Phonology;
        Assert.NotEmpty(phonology.SyllableShapes);
        foreach (string shape in phonology.SyllableShapes)
        {
            Assert.Contains('V', shape);
            foreach (char symbol in shape)
            {
                Assert.True(symbol is 'C' or 'V');
            }
        }

        foreach (string cluster in phonology.AllowedClusters)
        {
            Assert.Equal(2, cluster.Length);
            AlienPhoneme? first = phonology.FindByRoman(cluster[0]);
            AlienPhoneme? second = phonology.FindByRoman(cluster[1]);
            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.False(first!.IsVowel);
            Assert.False(second!.IsVowel);
        }
    }

    [Fact]
    public void Phonology_AllRootsAreValidWords()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            Assert.True(
                language.Phonology.IsValidWord(root.Form),
                $"Корень «{root.Form}» не прошёл проверку фонологии.");
        }
    }

    [Fact]
    public void Phonology_Syllabify_RoundTripsRoots()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            IReadOnlyList<AlienSyllable> syllables = language.Phonology.Syllabify(root.Form);
            Assert.NotEmpty(syllables);
            var builder = new System.Text.StringBuilder();
            foreach (AlienSyllable syllable in syllables)
            {
                builder.Append(syllable.Romanized);
            }

            Assert.Equal(root.Form, builder.ToString());
        }
    }

    [Fact]
    public void Phonology_ArchetypesProduceDifferentInventories()
    {
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (RaceArchetype archetype in Enum.GetValues<RaceArchetype>())
        {
            signatures.Add(AlienPhonology.Generate(AlienLanguageTestKit.LanguageSeed, archetype).Signature());
        }

        Assert.True(signatures.Count >= 2, "Все архетипы дали одинаковую фонологию.");
    }

    [Fact]
    public void Lexicon_RootsAreUniqueAndCoverCoreMeanings()
    {
        AlienLexicon lexicon = AlienLanguageTestKit.SampleLanguage().Lexicon;
        var forms = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienRoot root in lexicon.Roots)
        {
            Assert.True(forms.Add(root.Form));
            Assert.False(string.IsNullOrWhiteSpace(root.RussianGloss));
        }

        foreach (string meaning in new[] { "peace", "death", "price", "voice", "word", "ship", "god", "gate" })
        {
            Assert.NotNull(lexicon.Root(meaning));
        }
    }

    [Fact]
    public void Lexicon_Derivation_AppendsSuffixAndTranslates()
    {
        AlienLexicon lexicon = AlienLanguageTestKit.SampleLanguage().Lexicon;
        AlienRoot root = lexicon.Root("debt")!;
        foreach (AlienDerivationRule rule in lexicon.Rules)
        {
            string word = rule.Apply(root.Form);
            Assert.StartsWith(root.Form, word, StringComparison.Ordinal);
            Assert.True(word.Length > root.Form.Length);
            string russian = rule.Translate(root.RussianGloss);
            Assert.False(string.IsNullOrWhiteSpace(russian));
            Assert.DoesNotContain("{0}", russian, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Lexicon_NamesCoverEveryCategory()
    {
        AlienLexicon lexicon = AlienLanguageTestKit.SampleLanguage().Lexicon;
        foreach (AlienNameKind kind in Enum.GetValues<AlienNameKind>())
        {
            IReadOnlyList<AlienName> names = lexicon.NamesOf(kind);
            Assert.NotEmpty(names);
            foreach (AlienName name in names)
            {
                Assert.False(string.IsNullOrWhiteSpace(name.Alien));
                Assert.False(string.IsNullOrWhiteSpace(name.Russian));
                Assert.False(string.IsNullOrWhiteSpace(name.Literal));
            }
        }
    }

    [Fact]
    public void Grammar_MarkersMatchCaseSystem()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienGrammar grammar = language.Grammar;
        int expected = grammar.Cases switch
        {
            AlienCaseSystem.None => 0,
            AlienCaseSystem.NominativeAccusative => 2,
            AlienCaseSystem.ErgativeAbsolutive => 3,
            AlienCaseSystem.ActiveStative => 3,
            AlienCaseSystem.SuffixChain => 5,
            _ => 0,
        };
        Assert.Equal(expected, grammar.CaseMarkers.Count);
        foreach (string marker in grammar.CaseMarkers.Values)
        {
            Assert.True(language.Phonology.IsValidWord(marker), $"Маркер «{marker}» невалиден.");
        }
    }

    [Fact]
    public void Grammar_ParticlesAreNonEmpty()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        Assert.False(string.IsNullOrWhiteSpace(language.Grammar.DefiniteArticle));
        Assert.False(string.IsNullOrWhiteSpace(language.Grammar.IndefiniteArticle));
        Assert.False(string.IsNullOrWhiteSpace(language.Grammar.PluralParticle));
        Assert.False(string.IsNullOrWhiteSpace(language.Grammar.Copula));
        Assert.False(string.IsNullOrWhiteSpace(language.Grammar.QuestionParticle));
    }

    [Fact]
    public void Phrases_ContainFiveKindsWithTranslations()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        Assert.Equal(AlienLanguage.PhraseCount, language.Phrases.Count);
        var kinds = new HashSet<AlienPhraseKind>();
        foreach (AlienPhrase phrase in language.Phrases)
        {
            Assert.True(kinds.Add(phrase.Kind));
            Assert.False(string.IsNullOrWhiteSpace(phrase.Alien));
            Assert.False(string.IsNullOrWhiteSpace(phrase.Russian));
            Assert.False(string.IsNullOrWhiteSpace(phrase.Literal));
            Assert.False(string.IsNullOrWhiteSpace(phrase.Phonemes));
        }

        Assert.Equal(AlienLanguage.PhraseCount, kinds.Count);
    }

    [Fact]
    public void Phrases_QuestionContainsParticleWhenStrategyRequires()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        bool needsParticle = language.Grammar.Question is AlienQuestionStrategy.Particle
            or AlienQuestionStrategy.ParticleAndInversion;
        if (needsParticle)
        {
            Assert.Contains(language.Grammar.QuestionParticle, language.Phrase(AlienPhraseKind.Trade).Alien);
            Assert.Contains(language.Grammar.QuestionParticle, language.Phrase(AlienPhraseKind.Question).Alien);
        }
    }

    [Fact]
    public void Language_ScriptMatchesStandaloneSeedGeneration()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienScript standalone = AlienScript.Generate(language.Seed);
        Assert.Equal(standalone.Signature(), language.Script.Signature());
        Assert.Equal(language.Seed, language.Script.Seed);
    }

    [Fact]
    public void Language_VoiceNumericParametersMatchStandaloneSeedGeneration()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienVoiceProfile standalone = AlienVoiceProfile.Generate(language.Seed);
        Assert.Equal(standalone.Character, language.Voice.Character);
        Assert.Equal(standalone.PitchHz, language.Voice.PitchHz);
        Assert.Equal(standalone.Speed, language.Voice.Speed);
        Assert.Equal(standalone.Mouth, language.Voice.Mouth);
        Assert.Equal(standalone.Throat, language.Voice.Throat);
        Assert.Equal(standalone.SampleRate, language.Voice.SampleRate);
    }

    [Fact]
    public void Language_TranscribesPhraseIntoGlyphs()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienTranscription transcription = language.Transcribe(AlienPhraseKind.Greeting);
        Assert.True(transcription.GlyphCount > 0);
        Assert.Single(transcription.Rows);
        Assert.True(transcription.WordCount >= 2);
    }

    [Fact]
    public void State_CachesLanguagesWithoutRegeneration()
    {
        var state = new AlienLanguageState(AlienLanguageTestKit.WorldSeed);
        AlienLanguage first = state.ForRace(RaceArchetype.Human, 1);
        AlienLanguage second = state.ForRace(RaceArchetype.Human, 1);
        Assert.Same(first, second);
        Assert.Equal(1, state.Count);
        Assert.True(state.TryGet(first.Seed, out AlienLanguage? cached));
        Assert.Same(first, cached);

        AlienLanguage third = state.Get(first.Seed);
        Assert.Same(first, third);
        state.Clear();
        Assert.Equal(0, state.Count);
    }

    [Fact]
    public void State_ForRaceMatchesDirectGeneration()
    {
        var state = new AlienLanguageState(AlienLanguageTestKit.WorldSeed);
        AlienLanguage cached = state.ForRace(RaceArchetype.EnergyBeing, 2);
        AlienLanguage direct = AlienLanguage.GenerateForRace(
            AlienLanguageTestKit.WorldSeed,
            RaceArchetype.EnergyBeing,
            2);
        Assert.Equal(direct.Signature(), cached.Signature());
    }

    [Fact]
    public void Catalog_HasProfileForEveryArchetype()
    {
        Assert.Equal(8, AlienLanguageCatalog.Profiles.Count);
        foreach (RaceArchetype archetype in Enum.GetValues<RaceArchetype>())
        {
            AlienArchetypeProfile profile = AlienLanguageCatalog.Profile(archetype);
            Assert.Equal(archetype, profile.Archetype);
            Assert.True(profile.MinConsonants > 0);
            Assert.True(profile.MaxConsonants >= profile.MinConsonants);
            Assert.True(profile.MinVowels > 0);
            Assert.True(profile.MaxVowels >= profile.MinVowels);
            Assert.NotEmpty(profile.Tones);
            Assert.NotEmpty(profile.Stresses);
            Assert.NotEmpty(profile.Styles);
            Assert.NotEmpty(profile.VoiceCharacters);
        }
    }

    [Fact]
    public void Lexicon_DeriveReturnsWordAndRussian()
    {
        AlienLexicon lexicon = AlienLanguageTestKit.SampleLanguage().Lexicon;
        string word = lexicon.Derive("voice", AlienDerivationKind.Agent);
        Assert.StartsWith(lexicon.Word("voice"), word, StringComparison.Ordinal);
        string russian = lexicon.DeriveRussian("voice", AlienDerivationKind.Agent);
        Assert.Contains("голос", russian, StringComparison.Ordinal);
    }
}