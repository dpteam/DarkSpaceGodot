using System;
using System.Collections.Generic;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога хоррорных рас: полнота, лор, агрессия, отношения и реакции.</summary>
public sealed class HorrorCatalogTests
{
    [Fact]
    public void Catalog_HasExpectedCount_AndUniqueSlugIds()
    {
        Assert.Equal(10, HorrorCatalog.Count);
        Assert.Equal(HorrorCatalog.All.Count, HorrorCatalog.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (HorrorRaceDefinition race in HorrorCatalog.All)
        {
            Assert.True(ids.Add(race.Id), $"Дубликат расы: {race.Id}");
            AssertSlug(race.Id);
            AssertSlug(race.TrophyId);
        }
    }

    [Fact]
    public void Catalog_Validate_ReportsNoErrors()
    {
        Assert.True(HorrorCatalog.Validate(out string? error), error);
        Assert.Null(error);
    }

    [Fact]
    public void Catalog_ContainsRequiredArchetypes()
    {
        Assert.Contains("Шёпот", HorrorCatalog.GetById(HorrorCatalog.WhisperKinId).Name);
        Assert.Contains("сбоку", HorrorCatalog.GetById(HorrorCatalog.SideLurkerId).Name);
        Assert.Contains("Подмен", HorrorCatalog.GetById(HorrorCatalog.SkinWearerId).Name);
        Assert.Contains("стая", HorrorCatalog.GetById(HorrorCatalog.NeedleSwarmId).Name);
        Assert.Contains("Червь", HorrorCatalog.GetById(HorrorCatalog.GutWormId).Name);
        Assert.Contains("хор", HorrorCatalog.GetById(HorrorCatalog.RedChoirId).Name);
        Assert.Contains("пустоты", HorrorCatalog.GetById(HorrorCatalog.VoidChildrenId).Name);
        Assert.Contains("Ржав", HorrorCatalog.GetById(HorrorCatalog.RustSaintId).Name);
        Assert.Contains("Счётчик", HorrorCatalog.GetById(HorrorCatalog.TallyManId).Name);
        Assert.Contains("фонар", HorrorCatalog.GetById(HorrorCatalog.LanternEaterId).Name);
    }

    [Fact]
    public void Catalog_AllRacesAreAggressiveCruelAndHostileToEveryone()
    {
        foreach (HorrorRaceDefinition race in HorrorCatalog.All)
        {
            Assert.InRange(race.Aggression, 80, 100);
            Assert.InRange(race.Cruelty, 70, 100);
            Assert.InRange(race.Dread, 40, 100);
            Assert.True(race.HostilityToAllScore <= -500, $"Раса {race.Id} недостаточно враждебна.");
            Assert.False(race.CanAlly);
        }
    }

    [Fact]
    public void Catalog_AllRacesAreHostileToSectantsToo()
    {
        foreach (HorrorRaceDefinition race in HorrorCatalog.All)
        {
            Assert.True(
                race.HostilityToSectantsScore <= -500,
                $"Раса {race.Id} не должна дружить с Сектантами.");
        }
    }

    [Fact]
    public void Catalog_AllRacesHaveWarningsForEveryStage()
    {
        foreach (HorrorRaceDefinition race in HorrorCatalog.All)
        {
            Assert.Equal(HorrorRaceDefinition.WarningCount, race.Warnings.Count);
            foreach (string warning in race.Warnings)
            {
                Assert.False(string.IsNullOrWhiteSpace(warning));
            }
        }
    }

    [Fact]
    public void Catalog_AllRacesCoverAllStimuli()
    {
        foreach (HorrorRaceDefinition race in HorrorCatalog.All)
        {
            Assert.Equal(Enum.GetValues<HorrorStimulus>().Length, race.Reactions.Count);
            foreach (HorrorStimulus stimulus in Enum.GetValues<HorrorStimulus>())
            {
                bool found = false;
                foreach (HorrorReactionEntry entry in race.Reactions)
                {
                    if (entry.Stimulus == stimulus)
                    {
                        found = true;
                        Assert.InRange(entry.StrengthPermille, 0, 1000);
                        Assert.False(string.IsNullOrWhiteSpace(entry.Note));
                        break;
                    }
                }

                Assert.True(found, $"Раса {race.Id} не описывает реакцию на {stimulus}.");
            }
        }
    }

    [Fact]
    public void Catalog_SensesAndLoreAreDistinctAndFilled()
    {
        var appearances = new HashSet<string>(StringComparer.Ordinal);
        var sounds = new HashSet<string>(StringComparer.Ordinal);
        var smells = new HashSet<string>(StringComparer.Ordinal);
        var tracks = new HashSet<string>(StringComparer.Ordinal);

        foreach (HorrorRaceDefinition race in HorrorCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(race.Epithet));
            Assert.False(string.IsNullOrWhiteSpace(race.Appearance));
            Assert.False(string.IsNullOrWhiteSpace(race.Behavior));
            Assert.False(string.IsNullOrWhiteSpace(race.Sounds));
            Assert.False(string.IsNullOrWhiteSpace(race.Smell));
            Assert.False(string.IsNullOrWhiteSpace(race.Tracks));
            Assert.False(string.IsNullOrWhiteSpace(race.Lore));
            Assert.True(appearances.Add(race.Appearance));
            Assert.True(sounds.Add(race.Sounds));
            Assert.True(smells.Add(race.Smell));
            Assert.True(tracks.Add(race.Tracks));
            Assert.True(race.Weaknesses.Count >= 2);
            Assert.True(race.Fears.Count >= 1);
        }
    }

    [Fact]
    public void Catalog_HierarchyAndTraitsAreConsistent()
    {
        HorrorRaceDefinition whisper = HorrorCatalog.GetById(HorrorCatalog.WhisperKinId);
        Assert.True(whisper.AlphaLed);
        Assert.False(string.IsNullOrWhiteSpace(whisper.AlphaTitle));
        Assert.True(whisper.HasTrait(HorrorTraits.Whispers));
        Assert.True(whisper.HasTrait(HorrorTraits.CopiesVoices));
        Assert.True(whisper.PackMax > whisper.PackMin);

        HorrorRaceDefinition lurker = HorrorCatalog.GetById(HorrorCatalog.SideLurkerId);
        Assert.True(lurker.HasTrait(HorrorTraits.NeverLookInEyes));
        Assert.True(lurker.HasTrait(HorrorTraits.Asymmetric));
        Assert.False(lurker.AlphaLed);

        HorrorRaceDefinition swarm = HorrorCatalog.GetById(HorrorCatalog.NeedleSwarmId);
        Assert.True(swarm.HasTrait(HorrorTraits.Swarm));
        Assert.True(swarm.PackMax >= 10);

        Assert.Equal(HorrorThreat.Apocalyptic, HorrorCatalog.GetById(HorrorCatalog.VoidChildrenId).Threat);
    }

    [Fact]
    public void Catalog_RaceHelpers_ClampAndRejectUnknownValues()
    {
        HorrorRaceDefinition race = HorrorCatalog.GetById(HorrorCatalog.SideLurkerId);
        Assert.Same(race, HorrorCatalog.FindById(HorrorCatalog.SideLurkerId));
        Assert.Null(HorrorCatalog.FindById("no_such_race"));
        Assert.Throws<ArgumentNullException>(() => HorrorCatalog.FindById(null!));
        Assert.Throws<ArgumentNullException>(() => HorrorCatalog.GetById(null!));
        Assert.Throws<KeyNotFoundException>(() => HorrorCatalog.GetById("no_such_race"));
        Assert.Equal(race.Warnings[0], race.WarningFor((HorrorEncounterStage)(-5)));
        Assert.Equal(race.Warnings[4], race.WarningFor((HorrorEncounterStage)99));
        Assert.False(race.SupportsSite((HorrorSiteKind)99));
        Assert.False(race.SupportsBiome((HorrorBiome)99));
        Assert.Equal(HorrorReaction.Neutral, race.ReactionFor((HorrorStimulus)99));
        Assert.Equal(0, race.ReactionStrengthPermille((HorrorStimulus)99));
        Assert.False(race.HasTrait(HorrorTraits.VoidBorn));
    }

    private static void AssertSlug(string value)
    {
        Assert.False(string.IsNullOrEmpty(value));
        foreach (char c in value)
        {
            bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
            Assert.True(ok, $"Идентификатор должен быть ASCII-слагом: {value}");
        }
    }
}