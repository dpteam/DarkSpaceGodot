using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Population;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class PopulationMemberTests
{
    [Fact]
    public void Generate_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => PopulationMemberGenerator.Generate(null!, 0));
        Assert.Throws<ArgumentNullException>(() => PopulationReactionRules.Resolve(null!, null!, null!));
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 0);
        Assert.Throws<ArgumentNullException>(() => PopulationReactionRules.Resolve(plan, null!, new PopulationPlayerContext()));
        Assert.Throws<ArgumentNullException>(() => PopulationReactionRules.Resolve(plan, member, null!));
    }

    [Fact]
    public void Generate_IsDeterministicForSameSlot_AndUniqueAcrossSlots()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember first = PopulationMemberGenerator.Generate(plan, 7);
        NpcPopulationMember second = PopulationMemberGenerator.Generate(plan, 7);
        Assert.Equal(PopulationTestKit.MemberFingerprint(first), PopulationTestKit.MemberFingerprint(second));

        var ids = new HashSet<ulong>();
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            Assert.True(ids.Add(member.MemberId), $"Повтор MemberId на слоте {slot}");
            Assert.Equal(slot, member.Slot);
        }
    }

    [Fact]
    public void Generate_ClampsOutOfRangeSlots()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        Assert.Equal(
            PopulationTestKit.MemberFingerprint(PopulationMemberGenerator.Generate(plan, 0)),
            PopulationTestKit.MemberFingerprint(PopulationMemberGenerator.Generate(plan, -50)));
        Assert.Equal(
            PopulationTestKit.MemberFingerprint(PopulationMemberGenerator.Generate(plan, plan.SlotCount - 1)),
            PopulationTestKit.MemberFingerprint(PopulationMemberGenerator.Generate(plan, 99999)));
    }

    [Fact]
    public void Members_FollowPlanRacesDistrictSlotsAndShowMultipleRaces()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var seenRaces = new HashSet<RaceArchetype>();
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            Assert.NotNull(plan.FindRace(member.RaceArchetype));
            PopulationDistrict expectedDistrict = PopulationMemberGenerator.ResolveDistrict(plan, slot);
            Assert.Equal(expectedDistrict.Id, member.DistrictId);
            Assert.Equal(expectedDistrict.Key, member.DistrictKey);
            Assert.Equal(expectedDistrict.Floor, member.Floor);
            Assert.Equal(member.RaceArchetype, member.Appearance.Race);
            seenRaces.Add(member.RaceArchetype);
        }

        Assert.True(seenRaces.Count >= 3, $"Рас: {seenRaces.Count}");
        foreach (PopulationRaceShare race in plan.Races)
        {
            Assert.Contains(race.Archetype, seenRaces);
        }
    }

    [Fact]
    public void Appearance_IsValidPs1DescriptorWithPaletteColorsAndAccessories()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            PopulationAppearance a = member.Appearance;
            Assert.InRange(a.HeightCm, 135, 230);
            Assert.InRange(a.HeadShape, 0, 2);
            Assert.InRange(a.Eyes, 0, 3);
            Assert.NotEqual(0u, a.SkinRgb);
            Assert.NotEqual(0u, a.EyeRgb);
            Assert.NotEqual(0u, a.OutfitRgb);
            Assert.NotEqual(0u, a.AccentRgb);
            Assert.True(Enum.IsDefined(a.Build));
            Assert.True(Enum.IsDefined(a.Surface));
            Assert.True(Enum.IsDefined(a.Ears));
            Assert.True(Enum.IsDefined(a.HeadOrnament));
            Assert.True(Enum.IsDefined(a.Mask));
            Assert.True(Enum.IsDefined(a.Outfit));
            Assert.InRange(a.Accessories.Count, 2, 3);
            Assert.Equal(a.HasHorns, a.HeadOrnament == PopulationHeadOrnament.Horns);
            Assert.Equal(a.HasScales, a.Surface == PopulationSurfaceKind.Scaly);
            Assert.Equal(a.HasFeathers, a.Surface == PopulationSurfaceKind.Feathers);
            Assert.Equal(a.HasUniform, a.Outfit is PopulationOutfitKind.Uniform or PopulationOutfitKind.Armor or PopulationOutfitKind.Hardsuit);
        }
    }

    [Fact]
    public void Appearance_MasksRespectHostileAtmosphereAndSyntheticRaces()
    {
        PopulationPlan toxic = PopulationRules.BuildPlan(PopulationTestKit.Station(
            atmosphere: PopulationAtmosphere.Toxic,
            biome: PlanetType.Toxic));
        for (int slot = 0; slot < toxic.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(toxic, slot);
            if (member.RaceArchetype is RaceArchetype.Synthetic or RaceArchetype.EnergyBeing)
            {
                Assert.Equal(PopulationMaskKind.None, member.Appearance.Mask);
            }
            else
            {
                Assert.NotEqual(PopulationMaskKind.None, member.Appearance.Mask);
            }
        }

        PopulationPlan breathable = PopulationRules.BuildPlan(PopulationTestKit.Station(atmosphere: PopulationAtmosphere.Breathable, biome: PlanetType.Rocky));
        bool anyWithoutMask = false;
        for (int slot = 0; slot < breathable.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(breathable, slot);
            anyWithoutMask |= member.Appearance.Mask == PopulationMaskKind.None;
        }

        Assert.True(anyWithoutMask);
    }

    [Fact]
    public void NamesProfilesAndCallsigns_AreLinkedToRaceAndNpcGenerator()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        for (int slot = 0; slot < plan.SlotCount; slot += 3)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            Assert.False(string.IsNullOrWhiteSpace(member.Name));
            Assert.False(string.IsNullOrWhiteSpace(member.NativeName));
            Assert.False(string.IsNullOrWhiteSpace(member.Callsign));
            Assert.Contains("-", member.Callsign, StringComparison.Ordinal);
            Assert.Equal(member.Archetype, member.Profile.Archetype);
            Assert.Equal(plan.FactionId, member.FactionId);
            Assert.Equal(member.Profile.Faction, member.FactionId);
            Assert.NotEmpty(member.Beliefs);
            Assert.NotEmpty(member.FactionOpinions);
            PopulationRaceShare race = plan.FindRace(member.RaceArchetype)!;
            Assert.Contains(member.NativeName, race.PersonNames);
            if (member.RaceArchetype is RaceArchetype.Human or RaceArchetype.Cyborg or RaceArchetype.Synthetic)
            {
                Assert.Equal(member.Profile.Name, member.Name);
            }
            else
            {
                Assert.Equal(member.NativeName, member.Name);
            }
        }
    }

    [Fact]
    public void VoiceAndLanguage_AreDeterministicAndConsistentWithRace()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var seenCharacters = new HashSet<PopulationVoiceCharacter>();
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            PopulationVoiceProfile v = member.Voice;
            Assert.NotEqual(0UL, v.TtsSeed);
            Assert.InRange(v.PitchHz, 70f, 320f);
            Assert.InRange(v.Speed, 0.72f, 1.4f);
            Assert.InRange(v.PacePercent, 72, 140);
            Assert.InRange(v.Growl, 0f, 1f);
            Assert.InRange(v.Whisper, 0f, 1f);
            Assert.InRange(v.Breath, 0f, 1f);
            Assert.False(string.IsNullOrWhiteSpace(v.Description));
            Assert.True(Enum.IsDefined(v.Pace));
            seenCharacters.Add(v.Character);
            PopulationRaceShare race = plan.FindRace(member.RaceArchetype)!;
            Assert.Equal(race.LanguageSeed, member.LanguageSeed);
            Assert.Equal(race.LanguageTag, member.LanguageTag);
            Assert.Equal(race.LanguageName, member.LanguageName);
            Assert.Equal(race.LanguageId, member.LanguageId);
            Assert.False(string.IsNullOrWhiteSpace(member.SpeechGrammarNote));
            if (member.RaceArchetype == RaceArchetype.Human)
            {
                Assert.True(member.SpeaksCommon);
                Assert.False(member.TranslatorRequired);
            }

            if (member.TranslatorRequired)
            {
                Assert.False(member.SpeaksCommon);
            }
        }

        Assert.NotEmpty(seenCharacters);
    }

    [Fact]
    public void TranslatorRequired_AppearsInLowTradeXenoSite()
    {
        var request = new PopulationSiteRequest
        {
            WorldSeed = 777UL,
            SiteId = "settlement:xeno",
            SiteName = "Дальний купол",
            SiteKind = PopulationSiteKind.Settlement,
            StationType = PopulationStationType.None,
            FactionId = FactionId.GreatArchitectCult,
            CultureId = 4,
            ReligionId = 1,
            TechLevel = 5,
            Biome = PlanetType.Oceanic,
            Atmosphere = PopulationAtmosphere.Subsurface,
            Wealth = 40,
            Trade = 15,
            Migration = 10,
        };
        PopulationPlan plan = PopulationRules.BuildPlan(request);
        bool found = false;
        for (int slot = 0; slot < plan.SlotCount && !found; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            if (member.RaceArchetype != RaceArchetype.Human && member.TranslatorRequired)
            {
                found = true;
                PopulationReaction withoutTranslator = PopulationReactionRules.Resolve(
                    plan,
                    member,
                    new PopulationPlayerContext { TranslatorAvailable = false });
                PopulationReaction withTranslator = PopulationReactionRules.Resolve(
                    plan,
                    member,
                    new PopulationPlayerContext { TranslatorAvailable = true });
                Assert.True(withoutTranslator.TranslatorRequired);
                Assert.False(withTranslator.TranslatorRequired);
                Assert.Contains("переводчик", withoutTranslator.ReactionLine, StringComparison.OrdinalIgnoreCase);
                Assert.True(withTranslator.Score >= withoutTranslator.Score);
            }
        }

        Assert.True(found, "Не найден NPC, требующий переводчика, в закрытом ксено-поселении.");
    }

    [Fact]
    public void MarkovContext_AndSchedule_AreFilledWithAnchors()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        for (int slot = 0; slot < plan.SlotCount; slot += 4)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            Assert.NotEqual(0UL, member.MarkovCorpusKey);
            Assert.NotEmpty(member.PreferredThoughts);
            Assert.True(Enum.IsDefined(member.MarkovStyle));
            Assert.True(Enum.IsDefined(member.MarkovTone));
            Assert.Equal(3, member.Schedule.Count);
            Assert.StartsWith(plan.SiteKey, member.AnchorKey, StringComparison.Ordinal);
            Assert.False(member.WorldAnchor.IsNone);
            Assert.False(string.IsNullOrWhiteSpace(member.HomeAnchorKey));
            Assert.False(string.IsNullOrWhiteSpace(member.WorkAnchorKey));
            bool workOrHomeFound = false;
            foreach (PopulationScheduleEntry entry in member.Schedule)
            {
                Assert.InRange(entry.HourStart, 0, 23);
                Assert.InRange(entry.HourEnd, 0, 24);
                Assert.False(string.IsNullOrWhiteSpace(entry.Activity));
                Assert.False(string.IsNullOrWhiteSpace(entry.PlaceName));
                Assert.False(string.IsNullOrWhiteSpace(entry.AnchorKey));
                Assert.True(Enum.IsDefined(entry.AnchorKind));
                workOrHomeFound |= entry.AnchorKey == member.AnchorKey || entry.AnchorKey == member.HomeAnchorKey;
            }

            Assert.True(workOrHomeFound);
        }
    }

    [Fact]
    public void RelationsAndRaceOpinions_AreSafeAndConsistent()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            Assert.InRange(member.PlayerStanding, -600, 600);
            Assert.Equal(PopulationMemberGenerator.AttitudeFromScore(member.PlayerStanding), member.PlayerAttitude);
            Assert.Equal(plan.Races.Count, member.RaceOpinions.Count);
            foreach (PopulationRaceOpinion opinion in member.RaceOpinions)
            {
                Assert.InRange(opinion.Score, -350, 600);
                Assert.Equal(PopulationMemberGenerator.AttitudeFromScore(opinion.Score), opinion.Attitude);
                Assert.False(string.IsNullOrWhiteSpace(opinion.Reason));
                AssertSafe(opinion.Reason);
            }
        }
    }

    [Fact]
    public void ServicesTradeGoodsQuestsTopicsAndRumors_MatchRoleAndContainNoRawPlaceholders()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        bool traderFound = false;
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            PopulationRoleProfile role = PopulationCatalog.Role(member.Archetype);
            Assert.NotEmpty(member.Services);
            Assert.Contains(role.Service, member.Services);
            Assert.NotEmpty(member.Topics);
            Assert.NotEmpty(member.Rumors);
            Assert.InRange(member.Lines.Count, 3, 4);
            Assert.False(string.IsNullOrWhiteSpace(member.Greeting));
            Assert.False(string.IsNullOrWhiteSpace(member.Farewell));
            Assert.False(string.IsNullOrWhiteSpace(member.ServiceNote));
            AssertRawTextClean(member.Greeting);
            AssertRawTextClean(member.Farewell);
            AssertRawTextClean(member.ServiceNote);
            foreach (string line in member.Lines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line));
                AssertRawTextClean(line);
            }

            foreach (string rumor in member.Rumors)
            {
                Assert.False(string.IsNullOrWhiteSpace(rumor));
                AssertSafe(rumor);
            }

            if (member.Archetype == NpcArchetype.Trader)
            {
                traderFound = true;
                Assert.Contains(PopulationServiceKind.Trade, member.Services);
                Assert.NotEmpty(member.TradeGoods);
                Assert.NotEmpty(member.QuestHooks);
            }

            if (member.TradeGoods.Count == 0)
            {
                Assert.False(member.Archetype is NpcArchetype.Trader or NpcArchetype.Smuggler or NpcArchetype.Barkeep);
            }
        }

        Assert.True(traderFound);
    }

    [Fact]
    public void NotableAndRareMembers_AppearWithProperTitles()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        int notableCount = 0;
        bool smugglerNotable = false;
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            if (member.NotableKind == PopulationNotableKind.None)
            {
                Assert.False(member.IsNotable);
                continue;
            }

            notableCount++;
            Assert.True(member.IsNotable);
            Assert.Equal(PopulationCatalog.NotableTitle(member.NotableKind), member.RoleTitle);
            Assert.Contains(member.NotableKind, plan.NotableKinds);
            smugglerNotable |= member.NotableKind == PopulationNotableKind.Smuggler;
        }

        Assert.True(notableCount >= 4, $"Notable={notableCount}");
        Assert.True(smugglerNotable);

        bool rareFound = false;
        for (ulong seed = 1; seed <= 40 && !rareFound; seed++)
        {
            PopulationPlan rarePlan = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: seed, siteId: "station:rare:" + seed));
            if (rarePlan.VisitorGroupsOf(PopulationPresence.Rare).Count == 0)
            {
                continue;
            }

            for (int slot = 0; slot < rarePlan.SlotCount; slot++)
            {
                NpcPopulationMember member = PopulationMemberGenerator.Generate(rarePlan, slot);
                if (member.NotableKind == PopulationNotableKind.RareVisitor)
                {
                    rareFound = true;
                    Assert.True(member.IsRare);
                    break;
                }
            }
        }

        Assert.True(rareFound);
    }

    [Fact]
    public void HostileGroupMembers_UseOutlawArchetypesWithoutRacialHate()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station(
            faction: FactionId.RustRaiders,
            stationType: PopulationStationType.Frontier,
            trade: 40,
            migration: 30));
        bool outlawFound = false;
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            if (member.Archetype is NpcArchetype.Pirate or NpcArchetype.Smuggler)
            {
                outlawFound = true;
                Assert.True(member.IsHostile);
                Assert.Contains("криминал", member.ServiceNote, StringComparison.OrdinalIgnoreCase);
                AssertSafe(member.ServiceNote);
            }
        }

        Assert.True(outlawFound);
    }

    [Fact]
    public void ReactionRules_WantedLevelAndWeaponRefusePublicServices()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember? trader = FindFirst(plan, NpcArchetype.Trader);
        NpcPopulationMember? guard = FindFirst(plan, NpcArchetype.Guard);
        NpcPopulationMember? priest = FindFirst(plan, NpcArchetype.Priest);
        Assert.NotNull(trader);
        Assert.NotNull(guard);
        Assert.NotNull(priest);

        PopulationReaction wantedTrader = PopulationReactionRules.Resolve(
            plan,
            trader!,
            new PopulationPlayerContext { WantedLevel = 3, TranslatorAvailable = true });
        Assert.True(wantedTrader.RefusesService);
        Assert.True((int)wantedTrader.Attitude >= (int)PopulationAttitude.Cold);
        Assert.Contains("розыск", wantedTrader.ReactionLine, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(wantedTrader.Reasons);

        PopulationReaction wantedGuard = PopulationReactionRules.Resolve(
            plan,
            guard!,
            new PopulationPlayerContext { WantedLevel = 3, TranslatorAvailable = true });
        Assert.Equal(PopulationAttitude.Hostile, wantedGuard.Attitude);
        Assert.True(wantedGuard.RefusesService);

        PopulationReaction weapon = PopulationReactionRules.Resolve(
            plan,
            trader!,
            new PopulationPlayerContext { WeaponDrawn = true, TranslatorAvailable = true });
        Assert.True(weapon.RefusesService);
        Assert.Contains("оружие", weapon.ReactionLine, StringComparison.OrdinalIgnoreCase);

        PopulationReaction clean = PopulationReactionRules.Resolve(
            plan,
            trader!,
            new PopulationPlayerContext { TranslatorAvailable = true });
        Assert.False(clean.RefusesService);
        Assert.True(clean.Score > weapon.Score);
    }

    [Fact]
    public void ReactionRules_StandingAndFaithImproveAttitudeAndPrice()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 3);
        PopulationReaction warm = PopulationReactionRules.Resolve(
            plan,
            member,
            new PopulationPlayerContext { PlayerName = "Тест", Standing = 500, SameFaith = true, TranslatorAvailable = true });
        PopulationReaction cold = PopulationReactionRules.Resolve(
            plan,
            member,
            new PopulationPlayerContext { PlayerName = "Тест", Standing = -500, TranslatorAvailable = true });
        Assert.True(warm.Score > cold.Score);
        Assert.True(warm.PriceMultiplierPermille <= cold.PriceMultiplierPermille);
        Assert.InRange(warm.PriceMultiplierPermille, 800, 1250);
        Assert.InRange(cold.PriceMultiplierPermille, 800, 1250);
        Assert.Contains("Тест", warm.ReactionLine, StringComparison.Ordinal);
        PopulationReaction same = PopulationReactionRules.Resolve(
            plan,
            member,
            new PopulationPlayerContext { Standing = -500, TranslatorAvailable = true });
        Assert.True(warm.Score > same.Score);
        Assert.Equal(
            PopulationTestKit.MemberFingerprint(member),
            PopulationTestKit.MemberFingerprint(PopulationMemberGenerator.Generate(plan, 3)));
    }

    [Fact]
    public void ReactionRules_AreDeterministicAndUseSafeWording()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 5);
        var context = new PopulationPlayerContext
        {
            PlayerName = "Пилот",
            Standing = 120,
            WantedLevel = 1,
            RaceRelation = 40,
            SameFaith = true,
            TranslatorAvailable = true,
        };
        PopulationReaction a = PopulationReactionRules.Resolve(plan, member, context);
        PopulationReaction b = PopulationReactionRules.Resolve(plan, member, context);
        Assert.Equal(a.Attitude, b.Attitude);
        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.PriceMultiplierPermille, b.PriceMultiplierPermille);
        Assert.Equal(a.ReactionLine, b.ReactionLine);
        Assert.Equal(a.RefusesService, b.RefusesService);
        AssertSafe(a.ReactionLine);
        Assert.All(a.Reasons, AssertSafe);
    }

    [Fact]
    public void Member_ShortLine_ContainsRaceNameAndRole()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 1);
        Assert.Contains(member.RaceLabel, member.ShortLine, StringComparison.Ordinal);
        Assert.Contains(member.Name, member.ShortLine, StringComparison.Ordinal);
        Assert.Contains(member.RoleTitle, member.ShortLine, StringComparison.Ordinal);
        Assert.Equal("xeno-", member.LanguageTag[..5]);
    }

    private static NpcPopulationMember? FindFirst(PopulationPlan plan, NpcArchetype archetype)
    {
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            if (member.Archetype == archetype)
            {
                return member;
            }
        }

        return null;
    }

    private static void AssertRawTextClean(string text)
    {
        Assert.DoesNotContain("{player}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{faction}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{settlement}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{district}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{name}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{deity}", text, StringComparison.Ordinal);
    }

    private static void AssertSafe(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        foreach (string banned in PopulationTestKit.BannedStereotypeFragments)
        {
            Assert.DoesNotContain(banned, text, StringComparison.OrdinalIgnoreCase);
        }
    }
}
