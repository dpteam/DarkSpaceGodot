using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Pets;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CombatPetAcquisitionTests
{
    [Fact]
    public void Roll_SameInputs_ProduceIdenticalOffer()
    {
        var request = new PetAcquisitionRequest(0xDEADBEEFUL, PetSourceKind.Egg, "planet:kepler-3", 42UL);
        PetAcquisitionOffer first = PetAcquisitionGenerator.Roll(request);
        PetAcquisitionOffer second = PetAcquisitionGenerator.Roll(request);
        Assert.Equal(first, second);
        Assert.Equal(first.WorldSeed, second.WorldSeed);
        Assert.Equal(first.InstanceSeed, second.InstanceSeed);
        Assert.Equal(first.DefinitionKey, second.DefinitionKey);
        Assert.Equal(first.PetName, second.PetName);
        Assert.Equal(first.Rarity, second.Rarity);
        Assert.Equal(first.PriceCredits, second.PriceCredits);
        Assert.Equal(first.FlavorText, second.FlavorText);
    }

    [Fact]
    public void Roll_ChangesWithWorldSeedSourceLocationAndSeed()
    {
        var baseline = PetAcquisitionGenerator.Roll(new PetAcquisitionRequest(1UL, PetSourceKind.Egg, "loc-a", 5UL));
        var otherWorld = PetAcquisitionGenerator.Roll(new PetAcquisitionRequest(2UL, PetSourceKind.Egg, "loc-a", 5UL));
        var otherSource = PetAcquisitionGenerator.Roll(new PetAcquisitionRequest(1UL, PetSourceKind.Rescue, "loc-a", 5UL));
        var otherLocation = PetAcquisitionGenerator.Roll(new PetAcquisitionRequest(1UL, PetSourceKind.Egg, "loc-b", 5UL));
        var otherSeed = PetAcquisitionGenerator.Roll(new PetAcquisitionRequest(1UL, PetSourceKind.Egg, "loc-a", 6UL));

        Assert.NotEqual(baseline.InstanceSeed, otherWorld.InstanceSeed);
        Assert.NotEqual(baseline.InstanceSeed, otherSource.InstanceSeed);
        Assert.NotEqual(baseline.InstanceSeed, otherLocation.InstanceSeed);
        Assert.NotEqual(baseline.InstanceSeed, otherSeed.InstanceSeed);
    }

    [Fact]
    public void Roll_InstanceSeedsAreNonZeroAndUniqueAcrossSeeds()
    {
        var seen = new HashSet<ulong>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            PetAcquisitionOffer offer = PetAcquisitionGenerator.Roll(
                new PetAcquisitionRequest(777UL, PetSourceKind.StrayFind, "station:farpoint", seed));
            Assert.NotEqual(0UL, offer.InstanceSeed);
            Assert.True(seen.Add(offer.InstanceSeed), $"повтор сида экземпляра на seed={seed}");
        }

        Assert.Equal(100, seen.Count);
    }

    [Fact]
    public void Roll_OnlyBaseDefinitions_WithMatchingRarity()
    {
        for (ulong seed = 0; seed < 60; seed++)
        {
            PetAcquisitionOffer offer = PetAcquisitionGenerator.Roll(
                new PetAcquisitionRequest(13UL, PetSourceKind.StationPurchase, "station:ring", seed));
            PetDefinition definition = PetCatalog.Get(offer.DefinitionKey);
            Assert.False(definition.IsEvolutionForm);
            Assert.Equal(definition.Rarity, offer.Rarity);
            Assert.Contains(offer.PetName, PetCatalog.PetNames);
            Assert.False(string.IsNullOrWhiteSpace(offer.FlavorText));
            Assert.Contains(offer.PetName, offer.FlavorText);
        }
    }

    [Fact]
    public void Roll_AllSources_ReachableAndValid()
    {
        foreach (PetSourceKind source in Enum.GetValues<PetSourceKind>())
        {
            PetSourceDefinition definition = PetCatalog.GetSource(source);
            definition.Validate();
            for (ulong seed = 0; seed < 25; seed++)
            {
                PetAcquisitionOffer offer = PetAcquisitionGenerator.Roll(
                    new PetAcquisitionRequest(99UL, source, "place-" + source, seed));
                Assert.Equal(source, offer.Source);
                Assert.True(PetCatalog.Find(offer.DefinitionKey) is not null);
                Assert.NotNull(PetCatalog.FindSource(offer.Source));
            }
        }
    }

    [Fact]
    public void Roll_MissionRewards_CoverAllRaritiesAndBaseDefinitions()
    {
        var rarities = new HashSet<PetRarity>();
        var definitions = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 0; seed < 1000; seed++)
        {
            PetAcquisitionOffer offer = PetAcquisitionGenerator.Roll(
                new PetAcquisitionRequest(0x5151UL, PetSourceKind.MissionReward, "contract-board", seed));
            rarities.Add(offer.Rarity);
            definitions.Add(offer.DefinitionKey);
        }

        foreach (PetRarity rarity in Enum.GetValues<PetRarity>())
        {
            Assert.Contains(rarity, rarities);
        }

        Assert.Equal(PetCatalog.BaseDefinitions.Count, definitions.Count);
    }

    [Fact]
    public void Roll_StationPurchase_PriceWithinRange_OtherSourcesFree()
    {
        for (ulong seed = 0; seed < 80; seed++)
        {
            PetAcquisitionOffer purchase = PetAcquisitionGenerator.Roll(
                new PetAcquisitionRequest(4242UL, PetSourceKind.StationPurchase, "station:market", seed));
            int basePrice = PetAcquisitionGenerator.BasePriceCredits(purchase.Rarity);
            int minPrice = ((basePrice * 850) + 500) / 1000;
            int maxPrice = ((basePrice * 1150) + 500) / 1000;
            Assert.InRange(purchase.PriceCredits, minPrice, maxPrice);
            Assert.True(purchase.PriceCredits > 0);

            foreach (PetSourceKind freeSource in new[]
            {
                PetSourceKind.Egg,
                PetSourceKind.StrayFind,
                PetSourceKind.MissionReward,
                PetSourceKind.Rescue,
            })
            {
                PetAcquisitionOffer free = PetAcquisitionGenerator.Roll(
                    new PetAcquisitionRequest(4242UL, freeSource, "place", seed));
                Assert.Equal(0, free.PriceCredits);
            }
        }

        Assert.True(PetAcquisitionGenerator.BasePriceCredits(PetRarity.Common) < PetAcquisitionGenerator.BasePriceCredits(PetRarity.Uncommon));
        Assert.True(PetAcquisitionGenerator.BasePriceCredits(PetRarity.Uncommon) < PetAcquisitionGenerator.BasePriceCredits(PetRarity.Rare));
        Assert.True(PetAcquisitionGenerator.BasePriceCredits(PetRarity.Rare) < PetAcquisitionGenerator.BasePriceCredits(PetRarity.Legendary));
    }

    [Fact]
    public void Roll_LocationKeyNormalization_AndUnknownSourceFallback()
    {
        PetAcquisitionOffer empty = PetAcquisitionGenerator.Roll(
            new PetAcquisitionRequest(1UL, PetSourceKind.Egg, null, 3UL));
        PetAcquisitionOffer blank = PetAcquisitionGenerator.Roll(
            new PetAcquisitionRequest(1UL, PetSourceKind.Egg, "   ", 3UL));
        Assert.Equal("unknown", empty.LocationKey);
        Assert.Equal(empty, blank);

        string longLocation = new string('x', 200);
        Assert.Equal(64, PetAcquisitionGenerator.NormalizeLocation(longLocation).Length);
        PetAcquisitionOffer longOffer = PetAcquisitionGenerator.Roll(
            new PetAcquisitionRequest(1UL, PetSourceKind.Egg, longLocation, 3UL));
        Assert.Equal(64, longOffer.LocationKey.Length);

        PetAcquisitionOffer invalidSource = PetAcquisitionGenerator.Roll(
            new PetAcquisitionRequest(1UL, (PetSourceKind)999, "loc", 3UL));
        Assert.Equal(PetSourceKind.Egg, invalidSource.Source);
        Assert.Throws<ArgumentNullException>(() => PetAcquisitionGenerator.Roll(null!));
    }

    [Fact]
    public void Acquire_AddsToCollection_SetsFirstActive_AndRejectsDuplicates()
    {
        var collection = new PetCollectionState();
        Assert.Equal(0, collection.Count);
        Assert.Null(collection.ActivePet);
        Assert.Null(collection.CreateActiveState());

        var offer = new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 101UL);
        Assert.Equal(PetAcquireOutcome.Acquired, collection.Acquire(offer));
        Assert.Equal(1, collection.Count);
        Assert.Equal(1, collection.ActiveCount);
        Assert.Equal(0, collection.KennelCount);
        Assert.Equal(101UL, collection.ActiveInstanceSeed);
        Assert.Equal("Кряк", collection.ActivePet!.Name);
        Assert.Equal(PetCatalog.DuckyDinoId, collection.ActivePet.DefinitionKey);

        Assert.Equal(PetAcquireOutcome.AlreadyOwned, collection.Acquire(offer));
        Assert.Equal(1, collection.Count);

        Assert.Equal(PetAcquireOutcome.Invalid, collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Ноль", 0UL)));
        Assert.Equal(PetAcquireOutcome.Unknown, collection.Acquire(new PetAcquisitionOffer("no-such-pet", "Призрак", 55UL)));
        Assert.Throws<ArgumentNullException>(() => collection.Acquire(null!));
        Assert.Equal(1, collection.Count);
    }

    [Fact]
    public void Acquire_RespectsRosterLimit_OneActiveAndEightKennel()
    {
        Assert.Equal(1, PetCollectionState.MaxActiveCount);
        Assert.Equal(8, PetCollectionState.MaxKennelCount);
        Assert.Equal(9, PetCollectionState.MaxRosterCount);

        var collection = new PetCollectionState();
        for (ulong seed = 1; seed <= PetCollectionState.MaxRosterCount; seed++)
        {
            PetAcquisitionOffer offer = PetAcquisitionGenerator.Roll(
                new PetAcquisitionRequest(5UL, PetSourceKind.Egg, "kennel", seed));
            Assert.Equal(PetAcquireOutcome.Acquired, collection.Acquire(offer));
        }

        Assert.True(collection.IsFull);
        Assert.Equal(9, collection.Count);
        Assert.Equal(1, collection.ActiveCount);
        Assert.Equal(8, collection.KennelCount);

        PetAcquisitionOffer extra = PetAcquisitionGenerator.Roll(
            new PetAcquisitionRequest(5UL, PetSourceKind.Egg, "kennel", 1000UL));
        Assert.Equal(PetAcquireOutcome.RosterFull, collection.Acquire(extra));
        Assert.Equal(9, collection.Count);
    }

    [Fact]
    public void Active_OnlyOne_AndSetActiveValidates()
    {
        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 1UL));
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DecoyCatId, "Тень", 2UL));
        Assert.Equal(1UL, collection.ActiveInstanceSeed);
        Assert.Equal(1, collection.ActiveCount);
        Assert.Equal(1, collection.KennelCount);

        Assert.False(collection.TrySetActive(1UL));
        Assert.True(collection.TrySetActive(2UL));
        Assert.Equal(2UL, collection.ActiveInstanceSeed);
        Assert.Equal(1, collection.ActiveCount);
        Assert.Equal(1, collection.KennelCount);
        Assert.Equal(2UL, collection.ActivePet!.InstanceSeed);
        Assert.False(collection.TrySetActive(999UL));
        Assert.False(collection.TrySetActive(0UL));

        Assert.True(collection.ClearActive());
        Assert.False(collection.ClearActive());
        Assert.Equal(0UL, collection.ActiveInstanceSeed);
        Assert.Null(collection.ActivePet);
        Assert.Null(collection.CreateActiveState());
        Assert.Equal(0, collection.ActiveCount);
        Assert.Equal(2, collection.KennelCount);

        Assert.True(collection.TrySetActive(1UL));
        PetState? activeState = collection.CreateActiveState(new Vector3D(3, 0, 4));
        Assert.NotNull(activeState);
        Assert.Equal(new Vector3D(3, 0, 4), activeState!.Position);
        Assert.Equal("Кряк", activeState.Name);
    }

    [Fact]
    public void Experience_LevelsUp_ByFormula_AndClampsAtMaxLevel()
    {
        Assert.Equal(0, PetProgression.ExperienceForLevel(1));
        Assert.Equal(100, PetProgression.ExperienceForLevel(2));
        Assert.Equal(300, PetProgression.ExperienceForLevel(3));
        Assert.Equal(1000, PetProgression.ExperienceForLevel(5));
        Assert.Equal(4500, PetProgression.ExperienceForLevel(10));
        Assert.Equal(4500, PetProgression.MaxExperience);
        Assert.Equal(1, PetProgression.LevelForExperience(-10));
        Assert.Equal(1, PetProgression.LevelForExperience(99));
        Assert.Equal(2, PetProgression.LevelForExperience(100));
        Assert.Equal(3, PetProgression.LevelForExperience(300));
        Assert.Equal(10, PetProgression.LevelForExperience(99999));
        Assert.Equal(1.0, PetProgression.PowerScale(1), 9);
        Assert.Equal(1.12, PetProgression.PowerScale(2), 9);
        Assert.Equal(1.10, PetProgression.MaxHealthScale(2), 9);
        Assert.Null(new PetCollectionState().AddExperience(1UL, 10));

        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 1UL));
        Assert.Equal(1, collection.Find(1UL)!.Level);

        PetExperienceResult? first = collection.AddExperience(1UL, 99);
        Assert.NotNull(first);
        Assert.Equal(1, first!.OldLevel);
        Assert.Equal(1, first.NewLevel);
        Assert.Equal(0, first.LevelsGained);
        Assert.False(first.CanEvolve);

        PetExperienceResult? second = collection.AddExperience(1UL, 1);
        Assert.Equal(2, second!.NewLevel);
        Assert.Equal(1, second.LevelsGained);
        Assert.False(second.CanEvolve);

        PetExperienceResult? noop = collection.AddExperience(1UL, -50);
        Assert.Equal(2, noop!.NewLevel);
        Assert.Equal(0, noop.LevelsGained);
        Assert.Equal(100, collection.Find(1UL)!.Experience);

        PetExperienceResult? maxed = collection.AddExperience(1UL, int.MaxValue);
        Assert.Equal(10, maxed!.NewLevel);
        Assert.Equal(PetProgression.MaxExperience, collection.Find(1UL)!.Experience);
        Assert.Equal(10, collection.Find(1UL)!.Level);
    }

    [Fact]
    public void Evolution_RequiresLevel_AndChangesDefinition()
    {
        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 1UL));
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DecoyCatId, "Тень", 2UL));

        Assert.Equal(PetEvolutionOutcome.NotEligible, collection.TryEvolve(1UL));
        Assert.Equal(PetEvolutionOutcome.NoEvolution, collection.TryEvolve(2UL));
        Assert.Equal(PetEvolutionOutcome.Unknown, collection.TryEvolve(999UL));

        collection.AddExperience(1UL, PetProgression.ExperienceForLevel(4));
        PetExperienceResult? atFour = collection.AddExperience(1UL, 0);
        Assert.False(atFour!.CanEvolve);
        Assert.Equal(PetEvolutionOutcome.NotEligible, collection.TryEvolve(1UL));

        collection.AddExperience(1UL, PetProgression.ExperienceForLevel(5) - PetProgression.ExperienceForLevel(4));
        Assert.Equal(5, collection.Find(1UL)!.Level);
        PetExperienceResult? atFive = collection.AddExperience(1UL, 0);
        Assert.True(atFive!.CanEvolve);

        Assert.Equal(PetEvolutionOutcome.Evolved, collection.TryEvolve(1UL));
        Assert.Equal(PetCatalog.DuckyRexId, collection.Find(1UL)!.DefinitionKey);
        Assert.Equal("Кряк", collection.Find(1UL)!.Name);
        Assert.Equal(5, collection.Find(1UL)!.Level);
        Assert.Equal(PetProgression.ExperienceForLevel(5), collection.Find(1UL)!.Experience);
        Assert.Equal(PetEvolutionOutcome.NoEvolution, collection.TryEvolve(1UL));
    }

    [Fact]
    public void CreateStateFor_UsesRecordNeedsAndLevel_SyncNeedsWritesBack()
    {
        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.SugarSlimeId, "Плюх", 50UL));
        OwnedPet pet = collection.Find(50UL)!;
        pet.Experience = PetProgression.ExperienceForLevel(3);
        pet.Affection = 80.0;
        pet.Hunger = 25.0;
        pet.Mood = 90.0;

        PetState? state = collection.CreateStateFor(50UL, new Vector3D(1, 2, 3));
        Assert.NotNull(state);
        Assert.Equal(3, state!.Level);
        Assert.Equal(PetProgression.MaxHealth(PetCatalog.Get(PetCatalog.SugarSlimeId), 3), state.Health, 9);
        Assert.Equal(80.0, state.Affection, 9);
        Assert.Equal(25.0, state.Hunger, 9);
        Assert.Equal(90.0, state.Mood, 9);
        Assert.Equal("Плюх", state.Name);
        Assert.Equal(new Vector3D(1, 2, 3), state.Position);

        state.Affection = 12.5;
        state.Hunger = 55.5;
        state.Mood = 33.25;
        Assert.True(collection.SyncNeeds(50UL, state));
        Assert.Equal(12.5, pet.Affection, 9);
        Assert.Equal(55.5, pet.Hunger, 9);
        Assert.Equal(33.25, pet.Mood, 9);
        Assert.False(collection.SyncNeeds(999UL, state));
        Assert.Null(collection.CreateStateFor(999UL));
        Assert.Throws<ArgumentNullException>(() => collection.SyncNeeds(50UL, null!));
    }

    [Fact]
    public void Release_RemovesPet_AndClearsActiveWhenNeeded()
    {
        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 1UL));
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DecoyCatId, "Тень", 2UL));
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.CargoCrabId, "Краб", 3UL));

        Assert.False(collection.TryRelease(999UL));
        Assert.True(collection.TryRelease(2UL));
        Assert.Equal(2, collection.Count);
        Assert.Equal(1UL, collection.ActiveInstanceSeed);

        Assert.True(collection.TryRelease(1UL));
        Assert.Equal(0UL, collection.ActiveInstanceSeed);
        Assert.Null(collection.ActivePet);
        Assert.Equal(1, collection.Count);
        Assert.Equal(1, collection.KennelCount);
        Assert.False(collection.IsFull);
        Assert.Equal("Краб", collection.Find(3UL)!.Name);
    }
}
