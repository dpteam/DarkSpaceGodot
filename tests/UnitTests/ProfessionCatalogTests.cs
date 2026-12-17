using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Cooking;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Professions;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class ProfessionCatalogTests
{
    [Fact]
    public void Catalog_IsValidAndHasAtLeastTwelveProfessions()
    {
        Assert.Empty(ProfessionCatalog.Validate());
        Assert.True(ProfessionCatalog.Count >= 12);
        Assert.Equal(ProfessionCatalog.Count, ProfessionCatalog.All.Count);
    }

    [Fact]
    public void Catalog_ContainsAllRoadmapProfessions()
    {
        ProfessionKind[] required =
        [
            ProfessionKind.Cook,
            ProfessionKind.Mechanic,
            ProfessionKind.Pilot,
            ProfessionKind.Scientist,
            ProfessionKind.Medic,
            ProfessionKind.Guard,
            ProfessionKind.Trader,
            ProfessionKind.Engineer,
            ProfessionKind.Xenobiologist,
            ProfessionKind.Preacher,
            ProfessionKind.Smuggler,
            ProfessionKind.Miner,
        ];

        foreach (ProfessionKind kind in required)
        {
            Assert.True(ProfessionCatalog.Contains(kind), $"Нет профессии {kind}.");
            Assert.False(string.IsNullOrWhiteSpace(ProfessionCatalog.Get(kind).DisplayName));
        }
    }

    [Fact]
    public void Catalog_FindIsCaseInsensitiveAndRejectsUnknown()
    {
        Assert.NotNull(ProfessionCatalog.Find("cook"));
        Assert.NotNull(ProfessionCatalog.Find("MECHANIC"));
        Assert.Null(ProfessionCatalog.Find("wizard"));
        Assert.Null(ProfessionCatalog.Find(""));
        Assert.Null(ProfessionCatalog.Find(null));
        Assert.False(ProfessionCatalog.Contains((ProfessionKind)999));
    }

    [Fact]
    public void Catalog_CookAndMechanicHaveSignatureAbilities()
    {
        ProfessionDefinition cook = ProfessionCatalog.Get(ProfessionKind.Cook);
        Assert.True(cook.HasAbility(ProfessionAbilityKind.CookingInsight));
        Assert.True(cook.HasAbility(ProfessionAbilityKind.IngredientSense));
        Assert.True(cook.GetAptitude01(ProfessionAptitude.Cooking) >= 0.9);

        ProfessionDefinition mechanic = ProfessionCatalog.Get(ProfessionKind.Mechanic);
        Assert.True(mechanic.HasAbility(ProfessionAbilityKind.ComputerOverride));
        Assert.True(mechanic.HasAbility(ProfessionAbilityKind.RepairBonus));
        Assert.True(mechanic.GetAptitude01(ProfessionAptitude.Computers) >= 0.5);
    }

    [Fact]
    public void Catalog_EveryProfessionHasCompleteContent()
    {
        var perkIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (ProfessionDefinition definition in ProfessionCatalog.All)
        {
            Assert.NotEmpty(definition.Skills);
            Assert.NotEmpty(definition.Perks);
            Assert.NotEmpty(definition.StartingEquipment);
            Assert.NotEmpty(definition.StartingRecipes);
            Assert.NotEmpty(definition.Discounts);
            Assert.NotEmpty(definition.Abilities);
            Assert.False(string.IsNullOrWhiteSpace(definition.Motto));

            foreach (ProfessionPerk perk in definition.Perks)
            {
                Assert.True(perkIds.Add(perk.Id), $"Повторяющийся перк {perk.Id}.");
            }

            foreach (ProfessionItem item in definition.StartingEquipment)
            {
                Assert.True(ItemDefs.TryGet(item.ItemId, out _), $"Неизвестный предмет {item.ItemId}.");
                Assert.True(item.Count > 0);
            }

            foreach (string recipeId in definition.StartingRecipes)
            {
                Assert.NotNull(CookingRecipeCatalog.Find(recipeId));
            }
        }
    }

    [Fact]
    public void Catalog_ValuesAreWithinDeclaredBounds()
    {
        foreach (ProfessionDefinition definition in ProfessionCatalog.All)
        {
            Assert.InRange(definition.StartingLevel, 1, ProfessionCatalog.MaxLevel);
            Assert.InRange(definition.ExperienceMultiplier, 0.75, 1.35);
            foreach (ProfessionSkill skill in definition.Skills)
            {
                Assert.InRange(skill.Level, 1, ProfessionCatalog.MaxSkillLevel);
            }

            foreach (ProfessionDiscount discount in definition.Discounts)
            {
                Assert.InRange(discount.Percent, 0, ProfessionCatalog.MaxDiscountPercent);
            }

            foreach (ProfessionAptitudeScore aptitude in definition.AptitudeScore)
            {
                Assert.InRange(aptitude.Value01, 0.0, 1.0);
            }
        }
    }

    [Fact]
    public void Catalog_GetThrowsForUnknownKind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProfessionCatalog.Get((ProfessionKind)999));
    }

    [Fact]
    public void Progression_ExperienceCurveAndLevelBoundaries()
    {
        Assert.Equal(100, ProfessionProgression.ExperienceToNextLevel(1));
        Assert.Equal(150, ProfessionProgression.ExperienceToNextLevel(2));
        Assert.Equal(250, ProfessionProgression.TotalExperienceForLevel(3));
        Assert.Equal(1, ProfessionProgression.LevelFromExperience(0));
        Assert.Equal(1, ProfessionProgression.LevelFromExperience(99));
        Assert.Equal(2, ProfessionProgression.LevelFromExperience(100));
        Assert.Equal(2, ProfessionProgression.LevelFromExperience(249));
        Assert.Equal(3, ProfessionProgression.LevelFromExperience(250));
    }

    [Fact]
    public void Progression_LevelCapsAtMaximum()
    {
        long cap = ProfessionProgression.TotalExperienceForLevel(ProfessionCatalog.MaxLevel);
        Assert.Equal(ProfessionCatalog.MaxLevel, ProfessionProgression.LevelFromExperience(cap));
        Assert.Equal(ProfessionCatalog.MaxLevel, ProfessionProgression.LevelFromExperience(cap * 2));
    }

    [Fact]
    public void Progression_SkillLevelBoundaries()
    {
        Assert.Equal(5, ProfessionProgression.SkillLevelFromExperience(5, 0));
        Assert.Equal(5, ProfessionProgression.SkillLevelFromExperience(5, 79));
        Assert.Equal(6, ProfessionProgression.SkillLevelFromExperience(5, 80));
        Assert.Equal(ProfessionCatalog.MaxSkillLevel, ProfessionProgression.SkillLevelFromExperience(5, 100_000));
        Assert.Equal(0, ProfessionProgression.SkillLevelFromExperience(-3, 0));
    }

    [Fact]
    public void Progression_MultipliersRespectDifficultyAndSandbox()
    {
        Assert.Equal(0.8, ProfessionProgression.DifficultyMultiplier(GameDifficulty.Casual));
        Assert.Equal(1.0, ProfessionProgression.DifficultyMultiplier(GameDifficulty.Normal));
        Assert.Equal(1.25, ProfessionProgression.DifficultyMultiplier(GameDifficulty.Hard));
        Assert.Equal(1.5, ProfessionProgression.DifficultyMultiplier(GameDifficulty.Nightmare));

        ProfessionDefinition cook = ProfessionCatalog.Get(ProfessionKind.Cook);
        double story = ProfessionProgression.ExperienceMultiplier(
            cook,
            new ProfessionContext(GameDifficulty.Normal, ProfessionGameMode.Story));
        double sandbox = ProfessionProgression.ExperienceMultiplier(
            cook,
            new ProfessionContext(GameDifficulty.Normal, ProfessionGameMode.Sandbox));
        Assert.Equal(1.1, story, 3);
        Assert.Equal(0.0, sandbox);
    }

    [Fact]
    public void Progression_ScaleExperienceHandlesEdges()
    {
        Assert.Equal(0, ProfessionProgression.ScaleExperience(0, 1.0));
        Assert.Equal(0, ProfessionProgression.ScaleExperience(-10, 1.0));
        Assert.Equal(0, ProfessionProgression.ScaleExperience(100, 0.0));
        Assert.Equal(50, ProfessionProgression.ScaleExperience(101, 0.5));
        Assert.Equal(1_010, ProfessionProgression.ScaleExperience(101, 100.0));
    }

    [Fact]
    public void Progression_BonusesAndDiscountsAreBounded()
    {
        ProfessionDefinition cook = ProfessionCatalog.Get(ProfessionKind.Cook);
        ProfessionDefinition mechanic = ProfessionCatalog.Get(ProfessionKind.Mechanic);
        ProfessionDefinition trader = ProfessionCatalog.Get(ProfessionKind.Trader);

        Assert.InRange(ProfessionProgression.CookingQualityBonus01(cook, 10), 0.0, 0.25);
        Assert.Equal(0.0, ProfessionProgression.CookingQualityBonus01(mechanic, 0));
        Assert.True(
            ProfessionProgression.ComputerBonus01(mechanic, 10)
            > ProfessionProgression.ComputerBonus01(cook, 10));
        Assert.Equal(0.85, ProfessionProgression.PurchasePriceMultiplier(cook, ProfessionDiscountCategory.Food), 3);
        Assert.Equal(0.75, ProfessionProgression.PurchasePriceMultiplier(trader, ProfessionDiscountCategory.Luxuries), 3);
    }

    [Fact]
    public void State_TryAddExperienceLevelsAndUnlocksPerks()
    {
        ProfessionState state = ProfessionState.Create(ProfessionKind.Cook);
        Assert.True(state.TryAddExperience(100, out ProfessionExperienceResult first));
        Assert.Equal(110, first.Added);
        Assert.Equal(2, state.Level);
        Assert.Equal(2, first.NewLevel);

        Assert.True(state.TryAddExperience(410, out ProfessionExperienceResult second));
        Assert.Equal(4, state.Level);
        Assert.Contains("perk-perfect-sear", second.UnlockedPerks);
        Assert.Contains("perk-perfect-sear", state.UnlockedPerks);
    }

    [Fact]
    public void State_TryAddExperienceSandboxAndInvalid()
    {
        ProfessionState state = ProfessionState.Create(ProfessionKind.Cook);
        var sandbox = new ProfessionContext(GameDifficulty.Normal, ProfessionGameMode.Sandbox);
        Assert.True(state.TryAddExperience(10_000, sandbox, out ProfessionExperienceResult result));
        Assert.Equal(0, result.Added);
        Assert.Equal(1, state.Level);
        Assert.False(state.TryAddExperience(0, out _));
        Assert.False(ProfessionState.CreateEmpty().TryAddExperience(10, out _));
    }

    [Fact]
    public void State_SkillExperienceLevelsAndRejectsForeignSkill()
    {
        ProfessionState state = ProfessionState.Create(ProfessionKind.Cook);
        Assert.Equal(5, state.GetSkillLevel(ProfessionSkillKind.Cooking));
        Assert.True(state.TryAddSkillExperience(
            ProfessionSkillKind.Cooking,
            80,
            ProfessionContext.Default,
            out int gained));
        Assert.Equal(1, gained);
        Assert.Equal(6, state.GetSkillLevel(ProfessionSkillKind.Cooking));
        Assert.False(state.TryAddSkillExperience(
            ProfessionSkillKind.Mechanics,
            80,
            ProfessionContext.Default,
            out _));
        Assert.Equal(0, state.GetSkillLevel(ProfessionSkillKind.Mechanics));
    }

    [Fact]
    public void State_SwitchProfessionResetsProgressButSameKeepsIt()
    {
        ProfessionState state = ProfessionState.Create(ProfessionKind.Cook);
        Assert.True(state.TryAddExperience(500, out _));
        Assert.True(state.SwitchProfession(ProfessionKind.Mechanic, 10, out ProfessionErrorCode error));
        Assert.Equal(ProfessionErrorCode.None, error);
        Assert.Equal(ProfessionKind.Mechanic, state.Profession);
        Assert.Equal(0, state.Experience);
        Assert.Equal(1, state.ProfessionChanges);

        Assert.True(state.TryAddExperience(300, out _));
        long before = state.Experience;
        Assert.True(state.SwitchProfession(ProfessionKind.Mechanic, 20, out _));
        Assert.Equal(before, state.Experience);
        Assert.Equal(1, state.ProfessionChanges);
    }

    [Fact]
    public void State_ResetRestoresAndCounts()
    {
        ProfessionState state = ProfessionState.Create(ProfessionKind.Cook);
        Assert.True(state.TryAddExperience(500, out _));
        Assert.True(state.Reset(ProfessionResetReason.Manual));
        Assert.Equal(0, state.Experience);
        Assert.Equal(1, state.Resets);
        Assert.Equal(1, state.Level);
        Assert.Equal(0, state.GetSkillExperience(ProfessionSkillKind.Cooking));
        Assert.False(ProfessionState.CreateEmpty().Reset(ProfessionResetReason.Manual));
    }

    [Fact]
    public void State_SaveStateSortsSkills()
    {
        ProfessionState state = ProfessionState.Create(ProfessionKind.Cook);
        ProfessionSaveState save = state.ToSaveState();
        Assert.NotNull(save.Skills);
        string[] order = save.Skills!.ConvertAll(item => item.Skill.ToString()).ToArray();
        Assert.Equal(order.OrderBy(value => value, StringComparer.Ordinal).ToArray(), order);
    }

    [Fact]
    public void State_FromSaveStateClampsAndRejectsBrokenData()
    {
        ProfessionState state = ProfessionState.FromSaveState(new ProfessionSaveState
        {
            SchemaVersion = ProfessionJson.CurrentSchemaVersion,
            Profession = ProfessionKind.Mechanic,
            Experience = -10,
            SelectedAtSecond = -5,
            Resets = -1,
            ProfessionChanges = 9_999_999,
            Skills =
            [
                new ProfessionSkillSave { Skill = ProfessionSkillKind.Computers, Experience = -100 },
            ],
        });

        Assert.Equal(0, state.Experience);
        Assert.Equal(0, state.SelectedAtSecond);
        Assert.Equal(0, state.Resets);
        Assert.Equal(1_000_000, state.ProfessionChanges);
        Assert.Equal(0, state.GetSkillExperience(ProfessionSkillKind.Computers));

        Assert.Throws<InvalidDataException>(() => ProfessionState.FromSaveState(new ProfessionSaveState
        {
            SchemaVersion = 0,
            Profession = ProfessionKind.Cook,
        }));
        Assert.Throws<InvalidDataException>(() => ProfessionState.FromSaveState(new ProfessionSaveState
        {
            SchemaVersion = ProfessionJson.CurrentSchemaVersion,
            Profession = ProfessionKind.Cook,
            Skills = [new ProfessionSkillSave { Skill = ProfessionSkillKind.Mechanics }],
        }));
        Assert.Throws<InvalidDataException>(() => ProfessionState.FromSaveState(new ProfessionSaveState
        {
            SchemaVersion = ProfessionJson.CurrentSchemaVersion,
            Profession = ProfessionKind.Cook,
            Skills =
            [
                new ProfessionSkillSave { Skill = ProfessionSkillKind.Cooking },
                new ProfessionSkillSave { Skill = ProfessionSkillKind.Cooking },
            ],
        }));
    }
}