using System;
using System.Collections.Generic;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты контрмер и наград: эффективность по реакции расы, детерминированный лут, кодекс.</summary>
public sealed class HorrorRewardTests
{
    [Fact]
    public void Countermeasures_ValidateAndCoverAllKinds()
    {
        Assert.True(HorrorCountermeasureCatalog.Validate(out string? error), error);
        Assert.Equal(Enum.GetValues<HorrorCountermeasureKind>().Length, HorrorCountermeasureCatalog.Count);

        var kinds = new HashSet<HorrorCountermeasureKind>();
        foreach (HorrorCountermeasureDefinition definition in HorrorCountermeasureCatalog.All)
        {
            kinds.Add(definition.Kind);
            Assert.InRange(definition.BaseEffectivenessPermille, 0, 1000);
            Assert.InRange(definition.RiskPermille, 0, 1000);
        }

        Assert.Equal(Enum.GetValues<HorrorCountermeasureKind>().Length, kinds.Count);
    }

    [Fact]
    public void Countermeasures_LightHurtsVoidChildrenButFeedsLanternEater()
    {
        HorrorRaceDefinition voidChild = HorrorCatalog.GetById(HorrorCatalog.VoidChildrenId);
        HorrorRaceDefinition lantern = HorrorCatalog.GetById(HorrorCatalog.LanternEaterId);

        int againstVoid = HorrorCountermeasureCatalog.EffectivenessAgainst(voidChild, HorrorCountermeasureKind.Light);
        int againstLantern = HorrorCountermeasureCatalog.EffectivenessAgainst(lantern, HorrorCountermeasureKind.Light);

        Assert.True(againstVoid > 500, $"Свет обязан помогать против Детей пустоты, получено {againstVoid}.");
        Assert.True(againstLantern < 200, $"Свет не должен помогать против Пожирателя фонарей, получено {againstLantern}.");
    }

    [Fact]
    public void Countermeasures_FireAndWeaponWorkAgainstSwarms()
    {
        HorrorRaceDefinition swarm = HorrorCatalog.GetById(HorrorCatalog.NeedleSwarmId);
        HorrorRaceDefinition lurker = HorrorCatalog.GetById(HorrorCatalog.SideLurkerId);

        int fire = HorrorCountermeasureCatalog.EffectivenessAgainst(swarm, HorrorCountermeasureKind.Fire);
        int weaponSwarm = HorrorCountermeasureCatalog.EffectivenessAgainst(swarm, HorrorCountermeasureKind.Weapon);
        int weaponLurker = HorrorCountermeasureCatalog.EffectivenessAgainst(lurker, HorrorCountermeasureKind.Weapon);

        Assert.True(fire > 700);
        Assert.True(weaponSwarm > weaponLurker);
        Assert.True(weaponLurker < 400);
    }

    [Fact]
    public void Countermeasures_TranslatorAndRitualDependOnTraits()
    {
        HorrorRaceDefinition whisper = HorrorCatalog.GetById(HorrorCatalog.WhisperKinId);
        HorrorRaceDefinition lurker = HorrorCatalog.GetById(HorrorCatalog.SideLurkerId);
        HorrorRaceDefinition choir = HorrorCatalog.GetById(HorrorCatalog.RedChoirId);

        int translatorWhisper = HorrorCountermeasureCatalog.EffectivenessAgainst(whisper, HorrorCountermeasureKind.Translator);
        int translatorLurker = HorrorCountermeasureCatalog.EffectivenessAgainst(lurker, HorrorCountermeasureKind.Translator);
        int ritualChoir = HorrorCountermeasureCatalog.EffectivenessAgainst(choir, HorrorCountermeasureKind.Ritual);
        int ritualLurker = HorrorCountermeasureCatalog.EffectivenessAgainst(lurker, HorrorCountermeasureKind.Ritual);

        Assert.True(translatorWhisper > 700);
        Assert.True(translatorLurker <= 200);
        Assert.True(ritualChoir > 700);
        Assert.True(ritualLurker < 300);
    }

    [Fact]
    public void Countermeasures_BestAgainstReturnsCatalogEntry()
    {
        foreach (HorrorRaceDefinition race in HorrorCatalog.All)
        {
            HorrorCountermeasureDefinition best = HorrorCountermeasureCatalog.BestAgainst(race);
            Assert.Contains(best, HorrorCountermeasureCatalog.All);
            int bestValue = HorrorCountermeasureCatalog.EffectivenessAgainst(race, best.Kind);
            foreach (HorrorCountermeasureDefinition candidate in HorrorCountermeasureCatalog.All)
            {
                Assert.True(
                    HorrorCountermeasureCatalog.EffectivenessAgainst(race, candidate.Kind) <= bestValue,
                    $"Лучшая контрмера для {race.Id} выбрана неверно.");
            }
        }
    }

    [Fact]
    public void Rewards_ValidateAndLookup()
    {
        Assert.True(HorrorRewardCatalog.Validate(out string? error), error);
        Assert.True(HorrorRewardCatalog.Count >= 4);
        HorrorRewardDefinition trophy = HorrorRewardCatalog.GetById("trophy_carved_eye");
        Assert.Equal(HorrorRewardKind.Trophy, trophy.Kind);
        Assert.Same(trophy, HorrorRewardCatalog.FindById("trophy_carved_eye"));
        Assert.Null(HorrorRewardCatalog.FindById("no_such_reward"));
        Assert.Throws<ArgumentNullException>(() => HorrorRewardCatalog.FindById(null!));
        Assert.Throws<KeyNotFoundException>(() => HorrorRewardCatalog.GetById("no_such_reward"));
    }

    [Fact]
    public void Rewards_RollIsDeterministicAndAlwaysIncludesLore()
    {
        IReadOnlyList<HorrorReward> first = HorrorRewardCatalog.Roll(777UL, HorrorCatalog.RedChoirId, 3);
        IReadOnlyList<HorrorReward> second = HorrorRewardCatalog.Roll(777UL, HorrorCatalog.RedChoirId, 3);
        Assert.Equal(3, first.Count);
        Assert.Equal(first.Count, second.Count);

        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].Id, second[i].Id);
        }

        Assert.Equal(HorrorRewardKind.Lore, first[0].Kind);
        Assert.Equal("lore_" + HorrorCatalog.RedChoirId, first[0].Id);
        foreach (HorrorReward reward in first)
        {
            Assert.False(string.IsNullOrWhiteSpace(reward.Id));
            Assert.False(string.IsNullOrWhiteSpace(reward.Name));
        }
    }

    [Fact]
    public void Rewards_VerdictControlsAmountAndClampsValue()
    {
        Assert.Single(HorrorRewardCatalog.ForVerdict(1UL, HorrorCatalog.GutWormId, HorrorEncounterVerdict.Escaped));
        Assert.Equal(2, HorrorRewardCatalog.ForVerdict(1UL, HorrorCatalog.GutWormId, HorrorEncounterVerdict.Rescued).Count);
        Assert.Equal(3, HorrorRewardCatalog.ForVerdict(1UL, HorrorCatalog.GutWormId, HorrorEncounterVerdict.Fought).Count);

        Assert.Equal(10000, new HorrorReward(HorrorRewardKind.Credits, "x", "X", 99999, "t").Value);
        Assert.Equal(0, new HorrorReward(HorrorRewardKind.Credits, "x", "X", -5, "t").Value);

        Assert.Throws<ArgumentNullException>(() => HorrorRewardCatalog.Roll(1UL, null!));
        Assert.Throws<KeyNotFoundException>(() => HorrorRewardCatalog.Roll(1UL, "no_such_race"));
    }

    [Fact]
    public void Director_AwardRewardsRecordsLoreOnce()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(71UL, out HorrorDirector director);
        IReadOnlyList<HorrorReward> rewards = director.AwardRewards(encounter, HorrorEncounterVerdict.Fought);
        Assert.Equal(3, rewards.Count);
        Assert.Single(director.KnownLore);
        Assert.Equal("lore_" + encounter.RaceId, director.KnownLore[0]);

        director.AwardRewards(encounter, HorrorEncounterVerdict.Fought);
        Assert.Single(director.KnownLore);
    }
}