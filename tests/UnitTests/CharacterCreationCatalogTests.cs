using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Cooking;
using DarkSpace.Core.Professions;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CharacterCreationCatalogTests
{
    public static IEnumerable<object[]> AllProfessions()
    {
        foreach (ProfessionKind kind in Enum.GetValues<ProfessionKind>())
        {
            yield return new object[] { kind };
        }
    }

    [Fact]
    public void Catalog_HasAll13ProfessionsInProfessionCatalogOrder()
    {
        Assert.Equal(13, CharacterCreationCatalog.Count);
        Assert.Equal(ProfessionCatalog.Count, CharacterCreationCatalog.Count);
        Assert.Equal(ProfessionCatalog.All.Select(d => d.Id), CharacterCreationCatalog.All.Select(c => c.Id));
        Assert.Equal(ProfessionCatalog.All.Select(d => d.Kind), CharacterCreationCatalog.All.Select(c => c.Kind));
    }

    [Fact]
    public void Catalog_ValidateReturnsNoIssues()
    {
        IReadOnlyList<string> issues = CharacterCreationCatalog.Validate();
        Assert.Empty(issues);
    }

    [Theory]
    [MemberData(nameof(AllProfessions))]
    public void Catalog_EachProfessionCardIsCompleteAndReusesCoreData(ProfessionKind kind)
    {
        ProfessionDefinition definition = ProfessionCatalog.Get(kind);
        ProfessionCreationInfo info = CharacterCreationCatalog.Get(kind);

        Assert.Equal(definition.Id, info.Id);
        Assert.Equal(definition.DisplayName, info.DisplayName);
        Assert.Equal(definition.Description, info.Description);
        Assert.Equal(definition.Motto, info.Motto);
        Assert.False(string.IsNullOrWhiteSpace(info.Role));
        Assert.False(string.IsNullOrWhiteSpace(info.Glyph));
        Assert.True(info.Glyph.Length <= 2);
        Assert.Equal(7, info.AccentHex.Length);
        Assert.Equal('#', info.AccentHex[0]);
        Assert.Equal(info.Mastery, Enum.Parse<ProfessionMastery>(info.Mastery.ToString()));
        Assert.False(string.IsNullOrWhiteSpace(info.MasteryLabel));

        Assert.NotEmpty(info.StartingPerks);
        Assert.All(info.StartingPerks, perk =>
            Assert.Contains(definition.Perks, p => p.DisplayName == perk && p.RequiredLevel <= definition.StartingLevel));
        Assert.Equal(definition.Perks.Count, info.AllPerks.Count);

        Assert.Equal(definition.StartingRecipes.Count, info.StartingRecipes.Count);
        for (int i = 0; i < definition.StartingRecipes.Count; i++)
        {
            CookingRecipe? recipe = CookingRecipeCatalog.Find(definition.StartingRecipes[i]);
            Assert.NotNull(recipe);
            Assert.Equal(recipe!.DisplayName, info.StartingRecipes[i]);
            Assert.NotEqual(definition.StartingRecipes[i], info.StartingRecipes[i]);
        }

        Assert.Equal(definition.StartingEquipment.Count, info.StartingKit.Count);
        Assert.All(info.StartingKit, line => Assert.Contains('×', line));
        Assert.Equal(definition.Abilities.Count, info.Abilities.Count);
        Assert.All(info.Abilities, ability => Assert.Contains(definition.Abilities, a => a.DisplayName == ability));
        Assert.True(info.Recommendations.Count >= 2);
        Assert.All(info.Recommendations, line => Assert.False(string.IsNullOrWhiteSpace(line)));
        Assert.Equal(definition.Skills.Count, info.Skills.Count);
        Assert.All(info.Skills, line => Assert.Contains(' ', line));

        // Особое предложение ника не должно зависеть от карточки каталога.
        Assert.NotEmpty(NicknameEasterEgg.BonusEquipmentFor(ProfessionKind.Mechanic));
    }

    [Fact]
    public void Catalog_FindIsCaseInsensitiveAndGetUnknownThrows()
    {
        Assert.Same(CharacterCreationCatalog.Get(ProfessionKind.Mechanic), CharacterCreationCatalog.Find("MECHANIC"));
        Assert.Null(CharacterCreationCatalog.Find("wizard"));
        Assert.Null(CharacterCreationCatalog.Find(null));
        Assert.Throws<ArgumentOutOfRangeException>(() => CharacterCreationCatalog.Get((ProfessionKind)999));
    }

    [Fact]
    public void ModeCatalog_DefaultAndCreativeMatchSandboxContracts()
    {
        Assert.Equal(2, NewGameModeCatalog.Count);
        Assert.Empty(NewGameModeCatalog.Validate());
        Assert.Equal(NewGameMode.Default, NewGameModeCatalog.Get(NewGameMode.Default).Mode);
        Assert.Equal(NewGameMode.Creative, NewGameModeCatalog.Get(NewGameMode.Creative).Mode);
        Assert.Equal(NewGameMode.Creative, NewGameModeCatalog.Find("creative")!.Mode);
        Assert.Null(NewGameModeCatalog.Find("hardcore"));

        NewGameModeInfo defaultMode = NewGameModeCatalog.Get(NewGameMode.Default);
        Assert.False(defaultMode.IsSandbox);
        Assert.True(defaultMode.CountsAchievements);
        Assert.Equal(string.Empty, defaultMode.SaveSlotPrefix);
        Assert.Equal(string.Empty, defaultMode.SaveNamespace);
        Assert.Equal(string.Empty, defaultMode.Warning);
        Assert.True(defaultMode.Consequences.Count >= 3);

        NewGameModeInfo creative = NewGameModeCatalog.Get(NewGameMode.Creative);
        Assert.True(creative.IsSandbox);
        Assert.False(creative.CountsAchievements);
        Assert.Equal(SandboxSaveSpace.SlotPrefix, creative.SaveSlotPrefix);
        Assert.Equal(SandboxSaveSpace.Namespace, creative.SaveNamespace);
        Assert.Contains(SandboxSaveSpace.SlotPrefix, creative.Description + string.Join(" ", creative.Consequences));
        Assert.False(string.IsNullOrWhiteSpace(creative.Warning));
        Assert.False(SandboxProgressIsolation.Sandbox.CountsAchievements);
    }

    [Fact]
    public void DifficultyCatalog_FivePlansDefaultNormalAndMappedToGameDifficulty()
    {
        Assert.Equal(5, DifficultyCatalog.Count);
        Assert.Empty(DifficultyCatalog.Validate());
        Assert.Equal(PlannedDifficulty.Normal, DifficultyCatalog.Default);
        Assert.False(DifficultyCatalog.IsImplemented);
        Assert.Equal(PlannedDifficulty.Hard, DifficultyCatalog.Find("hard")!.Difficulty);
        Assert.Null(DifficultyCatalog.Find("nightmare"));
        Assert.Equal("normal", DifficultyCatalog.Get(PlannedDifficulty.Normal).Id);
        Assert.Throws<ArgumentOutOfRangeException>(() => DifficultyCatalog.Get((PlannedDifficulty)99));

        var mapped = new HashSet<GameDifficulty>();
        foreach (PlannedDifficultyInfo info in DifficultyCatalog.All)
        {
            Assert.False(info.Implemented);
            Assert.NotNull(info.PlannedProfessionDifficulty);
            mapped.Add(info.PlannedProfessionDifficulty!.Value);
        }

        Assert.Equal(Enum.GetValues<GameDifficulty>().OrderBy(x => x), mapped.OrderBy(x => x));
        Assert.Contains("Normal", DifficultyCatalog.TeaserText);
    }

    [Theory]
    [InlineData(PlannedDifficulty.Story)]
    [InlineData(PlannedDifficulty.Easy)]
    [InlineData(PlannedDifficulty.Normal)]
    [InlineData(PlannedDifficulty.Hard)]
    [InlineData(PlannedDifficulty.Survival)]
    public void DifficultyCatalog_PlansAreMarkedAsNotImplemented(PlannedDifficulty difficulty)
    {
        PlannedDifficultyInfo info = DifficultyCatalog.Get(difficulty);
        Assert.False(info.Implemented);
        Assert.Equal("В ПЛАНАХ", info.StatusLabel);
        Assert.False(string.IsNullOrWhiteSpace(info.Title));
        Assert.False(string.IsNullOrWhiteSpace(info.Description));
        Assert.NotEmpty(info.PlannedEffects);
        Assert.Equal(7, info.AccentHex.Length);
    }
}
