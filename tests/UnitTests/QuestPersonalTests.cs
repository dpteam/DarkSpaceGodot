using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Quests;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты личных поручений NPC/жителей и их привязки к чертам, профессии, культуре, вере и отношениям.</summary>
public sealed class QuestPersonalTests
{
    [Fact]
    public void Generate_IsDeterministic()
    {
        QuestOffer a = PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest());
        QuestOffer b = PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest());
        Assert.Equal(a.OfferId, b.OfferId);
        Assert.Equal(a.Definition.Id, b.Definition.Id);
        Assert.Equal(a.Theme, b.Theme);
        Assert.Equal(a.Definition.Title, b.Definition.Title);
        Assert.Equal(a.RequestLine, b.RequestLine);
        Assert.Equal(a.Definition.Rewards.Credits, b.Definition.Rewards.Credits);
        Assert.Equal(a.Definition.Objectives.Count, b.Definition.Objectives.Count);
    }

    [Fact]
    public void Generate_DifferentNpcSeedOrSlot_ChangesOfferId()
    {
        PersonalQuestRequest baseReq = QuestTestKit.PersonalRequest();
        QuestOffer baseline = PersonalQuestGenerator.Generate(baseReq);
        PersonalQuestRequest otherNpc = QuestTestKit.PersonalRequest();
        otherNpc.NpcSeed = 0x9999UL;
        otherNpc.NpcId = 0xDEADUL;
        QuestOffer other = PersonalQuestGenerator.Generate(otherNpc);
        Assert.NotEqual(baseline.OfferId, other.OfferId);
        QuestOffer otherSlot = PersonalQuestGenerator.Generate(baseReq, 3);
        Assert.NotEqual(baseline.OfferId, otherSlot.OfferId);
    }

    [Fact]
    public void Generate_InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(), -1));
        Assert.Throws<ArgumentNullException>(() => PersonalQuestGenerator.Generate(null!));
    }

    [Fact]
    public void Generate_HasMandatoryReturnObjectiveAndNpcBinding()
    {
        QuestOffer offer = PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest());
        QuestDefinition definition = offer.Definition;
        Assert.Equal(QuestType.PersonalNpc, definition.Type);
        Assert.Equal(QuestKind.Personal, definition.Kind);
        Assert.True(definition.ReturnToNpc);
        Assert.Equal(0xA1B2C3D4UL, offer.IssuerNpcId);
        Assert.Equal("Тея", offer.IssuerNpcName);
        Assert.Equal("весперы", offer.IssuerRaceName);
        Assert.Equal("Станция Тихий Док", offer.LocationName);
        Assert.Contains(definition.Objectives, o => o.Kind == QuestObjectiveKind.Return && o.Id == "return-npc");
        Assert.True(definition.FindObjective("primary") is not null);
        Assert.NotNull(offer.Theme);
        Assert.Contains("personal", definition.Tags);
        Assert.False(string.IsNullOrWhiteSpace(offer.RequestLine));
        Assert.False(string.IsNullOrWhiteSpace(offer.AcceptLine));
        Assert.False(string.IsNullOrWhiteSpace(offer.DeclineLine));
        Assert.False(string.IsNullOrWhiteSpace(offer.ReturnLine));
        Assert.False(string.IsNullOrWhiteSpace(offer.ThankLine));
        Assert.DoesNotContain("{player}", offer.RequestLine);
        Assert.DoesNotContain("{npc}", offer.RequestLine);
    }

    [Fact]
    public void Generate_RewardsIncludeRelationGiftReputationAndHooks()
    {
        QuestOffer offer = PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest());
        QuestReward reward = offer.Definition.Rewards;
        Assert.True(reward.Credits > 0);
        Assert.True(reward.RelationDelta > 0);
        Assert.False(string.IsNullOrEmpty(reward.GiftId));
        Assert.NotEmpty(reward.Items);
        Assert.Contains(reward.Reputation, r => r.Faction == FactionId.FreeTradersGuild && r.Amount > 0);
        Assert.False(string.IsNullOrWhiteSpace(offer.Hooks.MarkovTag));
        Assert.False(string.IsNullOrWhiteSpace(offer.Hooks.DiaryEntry));
        Assert.False(string.IsNullOrWhiteSpace(offer.Hooks.MediaHeadline));
        Assert.False(string.IsNullOrWhiteSpace(offer.Hooks.TtsText));
        Assert.True(offer.Definition.DeadlineSeconds > 0);
        Assert.False(offer.Definition.Penalty.IsEmpty);
    }

    [Fact]
    public void Generate_RequirementsMatchNpcCultureFaithRaceFaction()
    {
        QuestOffer offer = PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
            culture: QuestCulture.Devout,
            faith: QuestFaith.Ancestors,
            raceIndex: 7,
            raceName: "урсары"));
        QuestRequirement req = offer.Definition.Requirements;
        Assert.Equal(QuestCulture.Devout, req.Culture);
        Assert.Equal(QuestFaith.Ancestors, req.Faith);
        Assert.Equal(7, req.RaceIndex);
        Assert.Equal(FactionId.FreeTradersGuild, req.Faction);
        Assert.Equal(QuestCulture.Devout, offer.Definition.Culture);
        Assert.Equal(QuestFaith.Ancestors, offer.Definition.Faith);
        Assert.Equal(7, offer.Definition.RaceIndex);
        QuestGenerationRequest gen = new()
        {
            WorldSeed = QuestTestKit.WorldSeed,
            SiteSeed = 0x3003UL,
            NpcSeed = 0x3003UL,
            SiteKind = QuestLocationKind.Station,
            Faction = FactionId.FreeTradersGuild,
            Culture = QuestCulture.Devout,
            Faith = QuestFaith.Ancestors,
            RaceIndex = 7,
            Level = 1,
            Reputation = 50,
        };
        Assert.True(req.IsSatisfiedBy(gen.ToContext(0)));
    }

    [Fact]
    public void Generate_ThemeOverride_ProducesCompleteBundleForEveryTheme()
    {
        foreach (PersonalQuestTheme theme in Enum.GetValues<PersonalQuestTheme>())
        {
            QuestOffer offer = PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                theme: theme,
                relationship: 400,
                mood: NpcMood.Calm));
            Assert.Equal(theme, offer.Theme);
            Assert.Equal(theme, offer.Definition.Theme);
            Assert.True(offer.Definition.Objectives.Count >= 2, theme.ToString());
            Assert.Contains(offer.Definition.Objectives, o => o.Id == "return-npc");
            Assert.False(string.IsNullOrEmpty(offer.Definition.Title), theme.ToString());
            Assert.False(string.IsNullOrEmpty(offer.Definition.Summary), theme.ToString());
            Assert.False(string.IsNullOrEmpty(offer.RequestLine), theme.ToString());
            Assert.False(string.IsNullOrEmpty(offer.ThankLine), theme.ToString());
            Assert.True(offer.Definition.Rewards.Credits > 0, theme.ToString());
            Assert.True(offer.Definition.Rewards.RelationDelta > 0, theme.ToString());
            Assert.Contains(theme.ToString().ToLowerInvariant(), offer.Definition.Tags);
            Assert.DoesNotContain("{", offer.RequestLine);
            if (theme == PersonalQuestTheme.Romance)
            {
                Assert.Equal("romance-keepsake", offer.Definition.Rewards.GiftId);
            }
        }
    }

    [Fact]
    public void Generate_LowRelationship_NeverProducesRomance()
    {
        for (int slot = 0; slot < 40; slot++)
        {
            PersonalQuestRequest request = QuestTestKit.PersonalRequest(relationship: 100, slot: slot);
            QuestOffer offer = PersonalQuestGenerator.Generate(request);
            Assert.NotEqual(PersonalQuestTheme.Romance, offer.Theme);
        }
    }

    [Fact]
    public void Generate_HighRelationship_ProducesRomanceOrRareOpportunities()
    {
        bool sawRomance = false;
        bool sawRare = false;
        for (int slot = 0; slot < 40; slot++)
        {
            PersonalQuestRequest request = QuestTestKit.PersonalRequest(relationship: 800, slot: slot);
            QuestOffer offer = PersonalQuestGenerator.Generate(request);
            sawRomance |= offer.Theme == PersonalQuestTheme.Romance;
            sawRare |= offer.IsRare || offer.Definition.IsRare;
        }

        Assert.True(sawRomance, "При высоком доверии должно встречаться романтическое поручение.");
        Assert.True(sawRare, "При высоком доверии должны встречаться редкие поручения.");
    }

    [Fact]
    public void Generate_MoodAffectsThemeChoice()
    {
        Assert.Contains(Enumerable.Range(0, 25).Select(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                mood: NpcMood.Grieving,
                moodIntensity: 80,
                archetype: NpcArchetype.Dockworker,
                slot: slot)).Theme), theme => theme is PersonalQuestTheme.MissingPerson or PersonalQuestTheme.Family);

        Assert.Contains(Enumerable.Range(0, 25).Select(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                mood: NpcMood.Afraid,
                moodIntensity: 80,
                slot: slot)).Theme), theme => theme == PersonalQuestTheme.Rescue);

        Assert.Contains(Enumerable.Range(0, 25).Select(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                mood: NpcMood.Angry,
                moodIntensity: 80,
                slot: slot)).Theme), theme => theme == PersonalQuestTheme.Grudge);

        Assert.Contains(Enumerable.Range(0, 25).Select(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                mood: NpcMood.Hopeful,
                moodIntensity: 80,
                slot: slot)).Theme), theme => theme == PersonalQuestTheme.Dream);
    }

    [Fact]
    public void Generate_ArchetypeAndTraitsBiasThemes()
    {
        bool priestFaith = Enumerable.Range(0, 20).Any(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                archetype: NpcArchetype.Priest,
                piety: 90,
                culture: QuestCulture.Devout,
                faith: QuestFaith.Architect,
                slot: slot)).Theme == PersonalQuestTheme.Faith);
        Assert.True(priestFaith);

        bool barkeepRecipe = Enumerable.Range(0, 20).Any(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                archetype: NpcArchetype.Barkeep,
                slot: slot)).Theme == PersonalQuestTheme.Recipe);
        Assert.True(barkeepRecipe);

        bool engineerRepair = Enumerable.Range(0, 20).Any(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                archetype: NpcArchetype.Engineer,
                slot: slot)).Theme == PersonalQuestTheme.Repair);
        Assert.True(engineerRepair);

        bool medicRescue = Enumerable.Range(0, 20).Any(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                archetype: NpcArchetype.Medic,
                slot: slot)).Theme is PersonalQuestTheme.Rescue or PersonalQuestTheme.MissingPerson);
        Assert.True(medicRescue);

        bool traderDebt = Enumerable.Range(0, 20).Any(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                archetype: NpcArchetype.Trader,
                greed: 80,
                slot: slot)).Theme is PersonalQuestTheme.Debt or PersonalQuestTheme.Gift);
        Assert.True(traderDebt);
    }

    [Fact]
    public void Generate_CultureAndFaithBiasThemes()
    {
        bool nomadicHomesick = Enumerable.Range(0, 25).Any(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                culture: QuestCulture.Nomadic,
                slot: slot)).Theme == PersonalQuestTheme.Homesick);
        Assert.True(nomadicHomesick);

        bool devoutFaith = Enumerable.Range(0, 25).Any(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                culture: QuestCulture.Devout,
                faith: QuestFaith.Architect,
                slot: slot)).Theme == PersonalQuestTheme.Faith);
        Assert.True(devoutFaith);

        bool martialGrudge = Enumerable.Range(0, 25).Any(slot =>
            PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(
                culture: QuestCulture.Martial,
                aggression: 85,
                slot: slot)).Theme is PersonalQuestTheme.Grudge or PersonalQuestTheme.Rivalry);
        Assert.True(martialGrudge);
    }

    [Fact]
    public void Generate_CreditsAndRelationScaleWithLevelAndRelationship()
    {
        QuestOffer low = PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(theme: PersonalQuestTheme.Gift, relationship: 100, slot: 2));
        PersonalQuestRequest highReq = QuestTestKit.PersonalRequest(theme: PersonalQuestTheme.Gift, relationship: 700, slot: 2);
        highReq.Level = 5;
        QuestOffer high = PersonalQuestGenerator.Generate(highReq);
        Assert.True(high.Definition.Rewards.Credits > low.Definition.Rewards.Credits);
        Assert.True(high.Definition.Rewards.RelationDelta > low.Definition.Rewards.RelationDelta);
    }

    [Fact]
    public void FromProfile_MapsNpcFieldsAndDerivesCultureFaithAndSite()
    {
        NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = QuestTestKit.WorldSeed,
            Faction = FactionId.GreatArchitectCult,
            NpcSeed = 0x777UL,
            Archetype = NpcArchetype.Priest,
            Settlement = SettlementKind.Town,
            RaceIndex = 2,
            RaceName = "орты",
        });
        PersonalQuestRequest request = PersonalQuestRequest.FromProfile(
            QuestTestKit.WorldSeed,
            profile,
            level: 3,
            reputation: 120,
            relationship: 450,
            slot: 1,
            simTime: 33.0,
            locationName: "Город Светлый");
        Assert.Equal(profile.Seed, request.NpcSeed);
        Assert.Equal(profile.NpcId, request.NpcId);
        Assert.Equal(profile.Name, request.NpcName);
        Assert.Equal(NpcArchetype.Priest, request.Archetype);
        Assert.Equal(SettlementKind.Town, request.Settlement);
        Assert.Equal(FactionId.GreatArchitectCult, request.Faction);
        Assert.Equal(2, request.RaceIndex);
        Assert.Equal("орты", request.RaceName);
        Assert.Equal(QuestCulture.Devout, request.Culture);
        Assert.Equal(QuestFaith.Architect, request.Faith);
        Assert.Equal(QuestLocationKind.City, request.SiteKind);
        Assert.Equal("Город Светлый", request.LocationName);
        Assert.Equal(33.0, request.SimTime);
        Assert.Equal(profile.Mood, request.Mood);
        Assert.Equal(profile.Traits.Get(NpcTrait.Piety), request.Traits.Get(NpcTrait.Piety));
        QuestOffer offer = PersonalQuestGenerator.Generate(request);
        Assert.Equal(profile.NpcId, offer.IssuerNpcId);
        Assert.Equal(profile.Name, offer.IssuerNpcName);
    }

    [Fact]
    public void CultureAndFaithDerivation_IsDeterministicForAllArchetypes()
    {
        foreach (NpcArchetype archetype in Enum.GetValues<NpcArchetype>())
        {
            NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
            {
                WorldSeed = QuestTestKit.WorldSeed,
                Faction = FactionId.FreeTradersGuild,
                NpcSeed = 100UL + (ulong)archetype,
                Archetype = archetype,
            });
            Assert.Equal(PersonalQuestGenerator.CultureFor(profile), PersonalQuestGenerator.CultureFor(profile));
            Assert.True(Enum.IsDefined(typeof(QuestCulture), PersonalQuestGenerator.CultureFor(profile)));
            Assert.True(Enum.IsDefined(typeof(QuestFaith), PersonalQuestGenerator.FaithFor(profile)));
            Assert.True(Enum.IsDefined(typeof(QuestLocationKind), PersonalQuestGenerator.SiteKindFor(profile.Settlement)));
        }
    }

    [Fact]
    public void GenerateFollowUp_ProducesRareNextStageWithHigherReward()
    {
        PersonalQuestRequest request = QuestTestKit.PersonalRequest(relationship: 500, slot: 2);
        QuestOffer first = PersonalQuestGenerator.Generate(request);
        QuestOffer follow = PersonalQuestGenerator.GenerateFollowUp(request, first.Theme ?? PersonalQuestTheme.Gift, 1);
        QuestOffer again = PersonalQuestGenerator.GenerateFollowUp(request, first.Theme ?? PersonalQuestTheme.Gift, 1);
        Assert.Equal(follow.OfferId, again.OfferId);
        Assert.NotEqual(first.OfferId, follow.OfferId);
        Assert.True(follow.IsRare);
        Assert.True(follow.Definition.IsRare);
        Assert.Contains("personal-chain", follow.Definition.Tags);
        Assert.Contains("stage-1", follow.Definition.Tags);
        Assert.True(follow.Definition.Rewards.Credits > first.Definition.Rewards.Credits);
        Assert.True(follow.Definition.Rewards.RelationDelta > first.Definition.Rewards.RelationDelta);
        Assert.True(follow.Definition.ReturnToNpc);
    }

    [Fact]
    public void PersonalRequest_Normalize_RepairsInvalidValues()
    {
        var request = new PersonalQuestRequest
        {
            NpcSeed = 0UL,
            NpcId = 0UL,
            NpcName = "",
            Archetype = (NpcArchetype)999,
            Settlement = (SettlementKind)999,
            Faction = (FactionId)999,
            Culture = (QuestCulture)999,
            Faith = (QuestFaith)999,
            RaceIndex = -9,
            SiteKind = (QuestLocationKind)999,
            Mood = (NpcMood)999,
            MoodIntensity = 999,
            Traits = null!,
            Level = -1,
            Reputation = 99999,
            Relationship = -50,
            Slot = -5,
            SimTime = double.NaN,
            ThemeOverride = (PersonalQuestTheme)999,
            CompletedIds = null!,
            Flags = null!,
        };
        request.Normalize();
        Assert.Equal(1UL, request.NpcId);
        Assert.Equal(1UL, request.NpcSeed);
        Assert.Equal("житель", request.NpcName);
        Assert.Equal(NpcArchetype.Dockworker, request.Archetype);
        Assert.Equal(SettlementKind.OrbitalStation, request.Settlement);
        Assert.Null(request.Faction);
        Assert.Equal(QuestCulture.Frontier, request.Culture);
        Assert.Equal(QuestFaith.Any, request.Faith);
        Assert.Equal(0, request.RaceIndex);
        Assert.Equal(QuestLocationKind.Station, request.SiteKind);
        Assert.Equal(NpcMood.Calm, request.Mood);
        Assert.Equal(100, request.MoodIntensity);
        Assert.NotNull(request.Traits);
        Assert.Equal(0, request.Level);
        Assert.Equal(1000, request.Reputation);
        Assert.Equal(0, request.Relationship);
        Assert.Equal(0, request.Slot);
        Assert.Equal(0.0, request.SimTime);
        Assert.Null(request.ThemeOverride);
        Assert.NotNull(request.CompletedIds);
        Assert.NotNull(request.Flags);
    }
}
