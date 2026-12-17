using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Professions;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CharacterCreationStartTests
{
    [Fact]
    public void StartPlan_DefaultModeUsesDisabledSandboxAndStoryContext()
    {
        var setup = new NewGameSetup
        {
            Nickname = "Иван",
            Profession = ProfessionKind.Scientist,
            Mode = NewGameMode.Default,
        };

        NewGameStartPlan plan = CharacterCreationService.BuildStartPlan(setup, 0x12345678UL);
        Assert.Empty(CharacterCreationService.ValidateStartPlan(plan));
        Assert.Empty(plan.Sandbox.Validate());
        Assert.False(plan.IsCreative);
        Assert.False(plan.IsSandbox);
        Assert.Equal(SandboxMode.Off, plan.Sandbox.Mode);
        Assert.False(plan.Sandbox.Active);
        Assert.False(plan.Sandbox.SaveFlag.IsSandbox);
        Assert.True(plan.AchievementsEnabled);
        Assert.Equal(string.Empty, plan.SaveNamespace);
        Assert.Equal(string.Empty, plan.SaveSlotPrefix);
        Assert.Equal(ProfessionKind.Scientist, plan.ProfessionState.Profession);
        Assert.Equal(1, plan.ProfessionState.Level);
        Assert.Equal(ProfessionGameMode.Story, plan.ProfessionContext.Mode);
        Assert.Equal(GameDifficulty.Normal, plan.ProfessionContext.Difficulty);
        Assert.False(plan.DifficultyApplied);
        Assert.Equal("Иван", plan.PlayerName);
        Assert.Empty(plan.BonusEquipment);
    }

    [Fact]
    public void StartPlan_CreativeModeActivatesIsolatedSandbox()
    {
        var setup = new NewGameSetup
        {
            Nickname = "Песочник",
            Profession = ProfessionKind.Pilot,
            Mode = NewGameMode.Creative,
        };

        NewGameStartPlan plan = CharacterCreationService.BuildStartPlan(setup, 0xCAFEBABEUL);
        Assert.Empty(CharacterCreationService.ValidateStartPlan(plan));
        Assert.Empty(plan.Sandbox.Validate());
        Assert.True(plan.IsCreative);
        Assert.True(plan.IsSandbox);
        Assert.Equal(SandboxMode.On, plan.Sandbox.Mode);
        Assert.True(plan.Sandbox.Active);
        Assert.True(plan.Sandbox.SaveFlag.IsSandbox);
        Assert.Equal(SandboxSaveSpace.Namespace, plan.Sandbox.SaveFlag.Space);
        Assert.Equal(SandboxSaveSpace.Namespace, plan.SaveNamespace);
        Assert.Equal(SandboxSaveSpace.SlotPrefix, plan.SaveSlotPrefix);
        Assert.True(SandboxSaveSpace.IsSandboxSlot(plan.SaveSlotPrefix + "1" + SandboxSaveSpace.SlotExtension));
        Assert.Equal(0xCAFEBABEUL, plan.Sandbox.WorldSeed);
        Assert.Equal(SandboxSessionIds.Create(0xCAFEBABEUL, CharacterCreationService.DefaultActorId, 0), plan.Sandbox.SessionId);
        Assert.True(plan.Sandbox.Isolation.IsFullyIsolated);
        Assert.False(plan.AchievementsEnabled);
        Assert.Equal(ProfessionGameMode.Sandbox, plan.ProfessionContext.Mode);
        Assert.Equal(GameDifficulty.Normal, plan.ProfessionContext.Difficulty);
        Assert.Equal(CharacterCreationService.CreativeReason, plan.Sandbox.Reason);
    }

    [Fact]
    public void StartPlan_IsDeterministicAndCreativeBlocksProfessionExperience()
    {
        var creative = new NewGameSetup { Nickname = "Креатив", Profession = ProfessionKind.Cook, Mode = NewGameMode.Creative };
        NewGameStartPlan first = CharacterCreationService.BuildStartPlan(creative, 42UL);
        NewGameStartPlan second = CharacterCreationService.BuildStartPlan(creative, 42UL);
        Assert.Equal(first.Sandbox.SessionId, second.Sandbox.SessionId);
        Assert.NotEqual(first.Sandbox.SessionId, CharacterCreationService.BuildStartPlan(creative, 43UL).Sandbox.SessionId);

        Assert.True(first.ProfessionState.TryAddExperience(500, first.ProfessionContext, out ProfessionExperienceResult creativeGain));
        Assert.Equal(0, creativeGain.Added);
        Assert.Equal(0, first.ProfessionState.Experience);

        var normal = new NewGameSetup { Nickname = "Обычный", Profession = ProfessionKind.Cook, Mode = NewGameMode.Default };
        NewGameStartPlan normalPlan = CharacterCreationService.BuildStartPlan(normal, 42UL);
        Assert.True(normalPlan.ProfessionState.TryAddExperience(500, normalPlan.ProfessionContext, out ProfessionExperienceResult normalGain));
        Assert.True(normalGain.Added > 0);
        Assert.True(normalPlan.ProfessionState.Level > 1);
    }

    [Theory]
    [InlineData(PlannedDifficulty.Story)]
    [InlineData(PlannedDifficulty.Easy)]
    [InlineData(PlannedDifficulty.Normal)]
    [InlineData(PlannedDifficulty.Hard)]
    [InlineData(PlannedDifficulty.Survival)]
    public void StartPlan_PlannedDifficultyChoiceDoesNotChangeGameplayEffects(PlannedDifficulty difficulty)
    {
        var setup = new NewGameSetup
        {
            Nickname = "Тест",
            Profession = ProfessionKind.Medic,
            Mode = NewGameMode.Default,
            Difficulty = difficulty,
        };

        NewGameStartPlan plan = CharacterCreationService.BuildStartPlan(setup, 7UL);
        Assert.Equal(difficulty, plan.PlannedDifficulty);
        Assert.False(plan.DifficultyApplied);
        Assert.Equal(GameDifficulty.Normal, plan.ProfessionContext.Difficulty);
        Assert.Equal(1.0, ProfessionProgression.DifficultyMultiplier(plan.ProfessionContext.Difficulty));
        Assert.Empty(CharacterCreationService.ValidateStartPlan(plan));
    }

    [Fact]
    public void StartPlan_BonusRequiresAcceptedSuggestionAndMatchingProfession()
    {
        var setup = NewGameSetup.CreateDefault();
        setup.SetNickname("DartPower");
        setup.SelectProfession(ProfessionKind.Mechanic);
        Assert.Empty(CharacterCreationService.BuildStartPlan(setup, 1UL).BonusEquipment);

        setup.SetNicknameBonus(true);
        NewGameStartPlan accepted = CharacterCreationService.BuildStartPlan(setup, 1UL);
        Assert.NotEmpty(accepted.BonusEquipment);
        Assert.Contains(accepted.BonusEquipment, item => item.ItemId == ItemDefs.MultitoolMkIIId);
        Assert.Empty(CharacterCreationService.ValidateStartPlan(accepted));

        setup.SelectProfession(ProfessionKind.Pilot);
        Assert.False(setup.AcceptNicknameBonus);
        Assert.Empty(CharacterCreationService.BuildStartPlan(setup, 1UL).BonusEquipment);

        var cook = new NewGameSetup { Nickname = "dartpower", Profession = ProfessionKind.Cook };
        Assert.True(cook.SetNicknameBonus(true));
        Assert.Contains(CharacterCreationService.BuildStartPlan(cook, 1UL).BonusEquipment, item => item.ItemId == ItemDefs.SaltId);
    }

    [Fact]
    public void StartPlan_NormalizesCopyWithoutMutatingSourceAndRejectsNull()
    {
        var source = new NewGameSetup
        {
            Nickname = "  <Иван>  ",
            Profession = (ProfessionKind)999,
            Mode = (NewGameMode)77,
            Difficulty = (PlannedDifficulty)88,
            AcceptNicknameBonus = true,
        };

        NewGameStartPlan plan = CharacterCreationService.BuildStartPlan(source, 5UL);
        Assert.Equal("Иван", plan.PlayerName);
        Assert.Equal(ProfessionKind.Pilot, plan.Setup.Profession);
        Assert.Equal(NewGameMode.Default, plan.Setup.Mode);
        Assert.Equal(PlannedDifficulty.Normal, plan.Setup.Difficulty);
        Assert.False(plan.Setup.AcceptNicknameBonus);
        Assert.Empty(CharacterCreationService.ValidateStartPlan(plan));
        Assert.Equal("  <Иван>  ", source.Nickname);
        Assert.Equal((ProfessionKind)999, source.Profession);
        Assert.Throws<ArgumentNullException>(() => CharacterCreationService.BuildStartPlan(null!, 1UL));
    }

    [Fact]
    public void Setup_CloneCycleAndSummaryStayConsistent()
    {
        var setup = NewGameSetup.CreateDefault();
        NewGameSetup copy = setup.Clone();
        copy.SelectProfession(ProfessionKind.Trader);
        copy.CycleMode(1);
        copy.SelectDifficulty(PlannedDifficulty.Hard);
        copy.SetNickname("  Кот  ");
        Assert.Equal(ProfessionKind.Pilot, setup.Profession);
        Assert.Equal(NewGameMode.Default, setup.Mode);
        Assert.Equal(PlannedDifficulty.Normal, setup.Difficulty);

        copy.CycleProfession(-1);
        Assert.Equal(ProfessionKind.Guard, copy.Profession);
        copy.CycleProfession(1);
        Assert.Equal(ProfessionKind.Trader, copy.Profession);
        copy.SelectProfession((ProfessionKind)999);
        Assert.Equal(ProfessionKind.Trader, copy.Profession);

        NewGameSummary summary = copy.BuildSummary();
        Assert.Equal("Кот", summary.Nickname);
        Assert.Equal("Торговец", summary.ProfessionTitle);
        Assert.Equal("Креатив", summary.ModeTitle);
        Assert.Equal("Сложная", summary.DifficultyTitle);
        Assert.Equal("В ПЛАНАХ", summary.DifficultyStatus);
        Assert.True(summary.IsCreative);
        Assert.False(summary.DifficultyApplied);
        Assert.False(string.IsNullOrWhiteSpace(summary.CreativeWarning));
        Assert.Contains("Normal", DifficultyCatalog.TeaserText);
    }

    [Fact]
    public void CharacterCreationCore_DoesNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "CharacterCreation");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
