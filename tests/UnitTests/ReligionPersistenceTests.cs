using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON, нормализации битых данных, лимитов и детерминизма состояния религий.</summary>
public sealed class ReligionPersistenceTests
{
    [Fact]
    public void StateFactory_CreatesBaseWorld_Deterministically()
    {
        ReligionState first = ReligionStateFactory.Create(ReligionTestKit.WorldSeed);
        ReligionState second = ReligionStateFactory.Create(ReligionTestKit.WorldSeed);
        Assert.Equal(6, first.Religions.Count);
        Assert.Equal(6, first.Organizations.Count);
        Assert.Equal(12, first.FaithProfiles.Count);
        Assert.Equal(15, first.Relations.Count);
        Assert.Equal(ReligionTestKit.WorldSeed, first.WorldSeed);
        Assert.Equal(0L, first.EpochDay);
        Assert.Equal(ReligionSeeds.ContentVersion, first.ContentVersion);
        Assert.Equal(first.CaptureSnapshot(), second.CaptureSnapshot());
        Assert.Equal(ReligionSaveState.ToJson(ReligionSaveState.FromState(first)), ReligionSaveState.ToJson(ReligionSaveState.FromState(second)));

        ReligionState other = ReligionStateFactory.Create(999UL);
        Assert.NotEqual(first.CaptureSnapshot().Digest, other.CaptureSnapshot().Digest);
        Assert.Equal(6, other.Religions.Count);
    }

    [Fact]
    public void SaveState_RoundTrip_PreservesSnapshotAndFields()
    {
        ReligionState state = ReligionStateFactory.Create(ReligionTestKit.WorldSeed);
        ReligionSaveState save = ReligionSaveState.FromState(state);
        string json = ReligionSaveState.ToJson(save);
        ReligionSaveState restored = ReligionSaveState.FromJson(json);
        ReligionState rehydrated = restored.ToState();

        Assert.Equal(state.CaptureSnapshot(), rehydrated.CaptureSnapshot());
        Assert.Equal(state.WorldSeed, rehydrated.WorldSeed);
        Assert.Equal(state.Religions.Count, rehydrated.Religions.Count);
        Assert.Equal(state.Organizations.Count, rehydrated.Organizations.Count);
        Assert.Equal(state.FaithProfiles.Count, rehydrated.FaithProfiles.Count);
        Assert.Equal(state.Relations.Count, rehydrated.Relations.Count);
        for (int i = 0; i < state.Religions.Count; i++)
        {
            Assert.Equal(state.Religions[i].Name, rehydrated.Religions[i].Name);
            Assert.Equal(state.Religions[i].Archetype, rehydrated.Religions[i].Archetype);
            Assert.Equal(state.Religions[i].Deities.Count, rehydrated.Religions[i].Deities.Count);
            Assert.Equal(state.Religions[i].Symbol.PrimaryColor, rehydrated.Religions[i].Symbol.PrimaryColor);
            Assert.Equal(state.Religions[i].Rituals.Count, rehydrated.Religions[i].Rituals.Count);
            Assert.Equal(state.Religions[i].Holidays.Count, rehydrated.Religions[i].Holidays.Count);
        }

        for (int i = 0; i < state.Organizations.Count; i++)
        {
            Assert.Equal(state.Organizations[i].Name, rehydrated.Organizations[i].Name);
            Assert.Equal(state.Organizations[i].Economy.TreasuryCredits, rehydrated.Organizations[i].Economy.TreasuryCredits);
            Assert.Equal(state.Organizations[i].TotalClergy, rehydrated.Organizations[i].TotalClergy);
            Assert.Equal(state.Organizations[i].Sanctity, rehydrated.Organizations[i].Sanctity);
            Assert.Equal(state.Organizations[i].WantedPolicy, rehydrated.Organizations[i].WantedPolicy);
        }

        for (int i = 0; i < state.FaithProfiles.Count; i++)
        {
            Assert.Equal(state.FaithProfiles[i].ProfileId, rehydrated.FaithProfiles[i].ProfileId);
            Assert.Equal(state.FaithProfiles[i].Devotion, rehydrated.FaithProfiles[i].Devotion);
            Assert.Equal(state.FaithProfiles[i].Heresy, rehydrated.FaithProfiles[i].Heresy);
        }
    }

    [Fact]
    public void SaveState_PreservesSchismFlag()
    {
        ReligionState state = ReligionStateFactory.Create(ReligionTestKit.WorldSeed);
        ulong firstId = state.Relations.Entries[0].FirstId;
        ulong secondId = state.Relations.Entries[0].SecondId;
        Assert.True(state.Relations.MarkSchism(firstId, secondId, 42L).Success);

        ReligionSaveState save = ReligionSaveState.FromState(state);
        ReligionState restored = ReligionSaveState.FromJson(ReligionSaveState.ToJson(save)).ToState();
        ReligionRelationEntry? entry = restored.Relations.Get(firstId, secondId);
        Assert.NotNull(entry);
        Assert.True(entry!.IsSchism);
        Assert.Equal(ReligionRelationKind.Anathema, entry.Kind);
        Assert.True(entry.Score <= -700);
    }

    [Fact]
    public void FromJson_RejectsWrongSchemaAndContentVersions()
    {
        InvalidDataException schemaError = Assert.Throws<InvalidDataException>(() =>
            ReligionSaveState.FromJson("{\"schemaVersion\":2,\"contentVersion\":1}"));
        Assert.Contains("схем", schemaError.Message, StringComparison.Ordinal);

        InvalidDataException contentError = Assert.Throws<InvalidDataException>(() =>
            ReligionSaveState.FromJson("{\"schemaVersion\":1,\"contentVersion\":99}"));
        Assert.Contains("контент", contentError.Message, StringComparison.Ordinal);

        Assert.False(ReligionSaveState.TryFromJson("{\"schemaVersion\":2,\"contentVersion\":1}", out ReligionSaveState? bad));
        Assert.Null(bad);
    }

    [Fact]
    public void FromJson_HandlesEmptyGarbageAndNull()
    {
        Assert.Throws<ArgumentNullException>(() => ReligionSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => ReligionSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => ReligionSaveState.FromJson("{not json"));
        Assert.Throws<InvalidDataException>(() => ReligionSaveState.FromJson("42"));
        Assert.False(ReligionSaveState.TryFromJson(null, out ReligionSaveState? nullState));
        Assert.Null(nullState);
        Assert.False(ReligionSaveState.TryFromJson("", out ReligionSaveState? emptyState));
        Assert.Null(emptyState);
        Assert.False(ReligionSaveState.TryFromJson("{bad", out ReligionSaveState? brokenState));
        Assert.Null(brokenState);
        Assert.Throws<ArgumentNullException>(() => ReligionSaveState.ToJson(null!));
    }

    [Fact]
    public void FromJson_FixesNullCollections()
    {
        ReligionSaveState state = ReligionSaveState.FromJson(
            "{\"schemaVersion\":1,\"contentVersion\":1,\"worldSeed\":7,\"epochDay\":0,\"religions\":null,\"organizations\":null,\"relations\":null,\"faithProfiles\":null}");
        Assert.Empty(state.Religions);
        Assert.Empty(state.Organizations);
        Assert.Empty(state.Relations);
        Assert.Empty(state.FaithProfiles);
        Assert.Equal(7UL, state.WorldSeed);
    }

    [Fact]
    public void Normalize_DropsDuplicates_ClampsValues_AndEnforcesLimits()
    {
        var save = new ReligionSaveState { WorldSeed = 5UL, EpochDay = -10L };
        save.Religions.Add(BrokenReligion(1UL, 99999));
        save.Religions.Add(BrokenReligion(1UL, 10));
        for (int i = 2; i < ReligionSaveState.MaxReligions + 4; i++)
        {
            save.Religions.Add(BrokenReligion((ulong)i, 100));
        }

        Assert.Equal(ReligionSaveState.MaxReligions + 4, save.Religions.Count);

        var org = new ReligionOrg { OrgId = 4UL, CitySeed = 1UL };
        save.Organizations.Add(org);
        save.Organizations.Add(org);
        save.Organizations.Add(new ReligionOrg { OrgId = 5UL, Politics = null!, Economy = null!, Followers = -4 });

        var profile = new FaithProfile { ProfileId = 6UL };
        save.FaithProfiles.Add(profile);
        save.FaithProfiles.Add(profile);
        save.FaithProfiles.Add(new FaithProfile { ProfileId = 7UL, Devotion = 5000 });

        save.Relations.Add(new ReligionRelationEntry(9UL, 3UL, 400, ReligionRelationKind.Cold, "x", 1L));
        save.Relations.Add(new ReligionRelationEntry(3UL, 9UL, 400, ReligionRelationKind.Cold, "дубль", 1L));
        save.Relations.Add(new ReligionRelationEntry(1UL, 1UL, 0, ReligionRelationKind.Neutral, "self", 1L));

        save.Normalize();

        Assert.Equal(0L, save.EpochDay);
        Assert.Equal(ReligionSaveState.CurrentSchemaVersion, save.SchemaVersion);
        Assert.Equal(ReligionSeeds.ContentVersion, save.ContentVersion);
        Assert.Equal(ReligionSaveState.MaxReligions, save.Religions.Count);
        ReligionDef first = save.Religions[0];
        Assert.Equal(1UL, first.Id);
        Assert.InRange(first.Purity, 0, 1000);
        Assert.Equal(2, save.Organizations.Count);
        Assert.NotNull(save.Organizations[1].Politics);
        Assert.NotNull(save.Organizations[1].Economy);
        Assert.Equal(0, save.Organizations[1].Followers);
        Assert.Equal(2, save.FaithProfiles.Count);
        Assert.Equal(1000, save.FaithProfiles[1].Devotion);
        Assert.Single(save.Relations);
        Assert.Equal(3UL, save.Relations[0].FirstId);
        Assert.Equal(9UL, save.Relations[0].SecondId);
        Assert.Equal(ReligionRelationKind.Friendly, save.Relations[0].Kind);
    }

    [Fact]
    public void ReligionCodec_RoundTripsSingleReligion_AndRejectsWrongCount()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Polytheism, religionSeed: 77UL);
        string json = ReligionCodec.ToJson(religion);
        ReligionDef restored = ReligionCodec.FromJson(json);
        Assert.Equal(json, ReligionCodec.ToJson(restored));
        Assert.Equal(religion.Name, restored.Name);
        Assert.Equal(religion.Deities.Count, restored.Deities.Count);
        Assert.True(ReligionCodec.TryFromJson(json, out ReligionDef? parsed));
        Assert.NotNull(parsed);
        Assert.False(ReligionCodec.TryFromJson("{bad", out ReligionDef? broken));
        Assert.Null(broken);
        Assert.Throws<ArgumentNullException>(() => ReligionCodec.ToJson(null!));

        string empty = ReligionSaveState.ToJson(new ReligionSaveState());
        Assert.Throws<InvalidDataException>(() => ReligionCodec.FromJson(empty));

        var two = new ReligionSaveState();
        two.Religions.Add(religion.Clone());
        two.Religions.Add(ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 78UL));
        Assert.Throws<InvalidDataException>(() => ReligionCodec.FromJson(ReligionSaveState.ToJson(two)));
    }

    [Fact]
    public void OrgCodec_RoundTripsSingleOrganization()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        ReligionOrg org = ReligionTestKit.SampleOrg(religion);
        string json = ReligionOrgCodec.ToJson(org);
        ReligionOrg restored = ReligionOrgCodec.FromJson(json);
        Assert.Equal(org.OrgId, restored.OrgId);
        Assert.Equal(org.Name, restored.Name);
        Assert.Equal(org.Kind, restored.Kind);
        Assert.Equal(org.Followers, restored.Followers);
        Assert.Equal(org.TotalClergy, restored.TotalClergy);
        Assert.Equal(org.Economy.TreasuryCredits, restored.Economy.TreasuryCredits);
        Assert.Equal(org.Sanctity, restored.Sanctity);
        Assert.Equal(org.WantedPolicy, restored.WantedPolicy);
        Assert.Equal(org.RaceViews.Count, restored.RaceViews.Count);
        Assert.Equal(org.Scandals.Count, restored.Scandals.Count);
        Assert.Throws<ArgumentNullException>(() => ReligionOrgCodec.ToJson(null!));
    }

    [Fact]
    public void State_RejectsDuplicateIdentifiers()
    {
        ReligionState state = ReligionStateFactory.Create(ReligionTestKit.WorldSeed);
        ReligionResult<ReligionDef> duplicateReligion = state.AddReligion(state.Religions[0]);
        Assert.False(duplicateReligion.Success);
        Assert.Equal(ReligionErrorCode.InvalidParameter, duplicateReligion.Code);
        Assert.False(string.IsNullOrWhiteSpace(duplicateReligion.Message));
        Assert.Null(duplicateReligion.Value);

        ReligionResult<ReligionOrg> duplicateOrg = state.RegisterOrganization(state.Organizations[0]);
        Assert.Equal(ReligionErrorCode.InvalidParameter, duplicateOrg.Code);

        ReligionResult<FaithProfile> duplicateFaith = state.AttachFaith(state.FaithProfiles[0]);
        Assert.Equal(ReligionErrorCode.InvalidParameter, duplicateFaith.Code);

        Assert.Throws<ArgumentNullException>(() => state.AddReligion(null!));
        Assert.Throws<ArgumentNullException>(() => state.RegisterOrganization(null!));
        Assert.Throws<ArgumentNullException>(() => state.AttachFaith(null!));
    }

    [Fact]
    public void State_AdvanceDays_ClampsAtZero_AndFindersWork()
    {
        ReligionState state = ReligionStateFactory.Create(ReligionTestKit.WorldSeed);
        state.AdvanceDays(5);
        Assert.Equal(5L, state.EpochDay);
        state.AdvanceDays(7);
        Assert.Equal(12L, state.EpochDay);
        state.AdvanceDays(-100);
        Assert.Equal(0L, state.EpochDay);
        state.AdvanceDays(-1);
        Assert.Equal(0L, state.EpochDay);

        ReligionDef religion = state.Religions[0];
        Assert.Same(religion, state.FindReligion(religion.Id));
        Assert.Null(state.FindReligion(religion.Id + 1000UL));
        Assert.Same(state.Organizations[0], state.FindOrganization(state.Organizations[0].OrgId));
        Assert.Null(state.FindOrganization(0UL));
        Assert.Same(state.FaithProfiles[0], state.FindFaith(state.FaithProfiles[0].ProfileId));
        Assert.Null(state.FindFaith(0UL));
    }

    [Fact]
    public void State_Clone_IsDeep()
    {
        ReligionState state = ReligionStateFactory.Create(ReligionTestKit.WorldSeed);
        ReligionState clone = state.Clone();
        clone.Religions[0].Name = "Изменённая вера";
        clone.Organizations[0].Economy.TreasuryCredits += 1000;
        clone.FaithProfiles[0].Devotion = 1;
        clone.Relations.Set(clone.Relations.Entries[0].FirstId, clone.Relations.Entries[0].SecondId, 123, "копия", 1L);

        Assert.NotEqual("Изменённая вера", state.Religions[0].Name);
        Assert.NotEqual(clone.Organizations[0].Economy.TreasuryCredits, state.Organizations[0].Economy.TreasuryCredits);
        Assert.NotEqual(1, state.FaithProfiles[0].Devotion);
        Assert.NotEqual(123, state.Relations.Entries[0].Score);
    }

    [Fact]
    public void ContentVersion_AndRoot_BehaveAsDocumented()
    {
        Assert.Equal(1, ReligionSeeds.ContentVersion);
        Assert.Equal(ReligionSeeds.Root(5UL), ReligionSeeds.Root(5UL, 0));
        Assert.Equal(ReligionSeeds.Root(5UL, 1), ReligionSeeds.Root(5UL));
        Assert.NotEqual(ReligionSeeds.Root(5UL, 1), ReligionSeeds.Root(5UL, 2));
        Assert.NotEqual(ReligionSeeds.Root(5UL), ReligionSeeds.Root(6UL));
        Assert.True(ReligionSeeds.Root(0UL) != 0UL);
    }

    [Fact]
    public void Seeds_RangePermilleSelectAndPack_AreDeterministic()
    {
        ulong root = ReligionSeeds.Root(ReligionTestKit.WorldSeed);
        Assert.InRange(ReligionSeeds.Permille(ulong.MaxValue), 0, 999);
        Assert.Equal(5, ReligionSeeds.Range(0UL, 5, 5));
        for (ulong hash = 0; hash < 50; hash++)
        {
            Assert.InRange(ReligionSeeds.Range(hash, 10, 20), 10, 19);
        }

        int[] first = ReligionSeeds.Select(root, ReligionSeedPurpose.DeityPick, 777UL, 8, 4);
        int[] second = ReligionSeeds.Select(root, ReligionSeedPurpose.DeityPick, 777UL, 8, 4);
        Assert.Equal(4, first.Length);
        Assert.Equal(first, second);
        var seen = new HashSet<int>();
        foreach (int index in first)
        {
            Assert.InRange(index, 0, 7);
            Assert.True(seen.Add(index));
        }

        Assert.Empty(ReligionSeeds.Select(root, ReligionSeedPurpose.DeityPick, 777UL, 0, 3));
        Assert.Equal(5, ReligionSeeds.Select(root, ReligionSeedPurpose.DeityPick, 777UL, 5, 100).Length);
        Assert.Equal(ReligionSeeds.PackPair(3UL, 9UL), ReligionSeeds.PackPair(9UL, 3UL));
        Assert.Equal(ReligionSeeds.Mix(42UL), ReligionSeeds.Mix(42UL));
        Assert.NotEqual(ReligionSeeds.Mix(42UL), ReligionSeeds.Mix(43UL));
    }

    [Fact]
    public void Messages_CoverErrorCodes()
    {
        foreach (ReligionErrorCode code in Enum.GetValues<ReligionErrorCode>())
        {
            string message = ReligionMessages.For(code);
            if (code == ReligionErrorCode.None)
            {
                Assert.Equal(string.Empty, message);
            }
            else
            {
                Assert.False(string.IsNullOrWhiteSpace(message));
                ReligionResult result = ReligionMessages.Fail(code);
                Assert.False(result.Success);
                Assert.Equal(code, result.Code);
                Assert.Equal(message, result.Message);
            }
        }

        ReligionResult custom = ReligionMessages.Fail(ReligionErrorCode.InvalidParameter, "своё");
        Assert.Equal("своё", custom.Message);
    }

    private static ReligionDef BrokenReligion(ulong id, int purity)
        => new()
        {
            Id = id,
            Seed = id,
            Name = "вера-" + id,
            Archetype = (ReligionArchetype)999,
            Purity = purity,
            TithePermille = -100,
        };
}
