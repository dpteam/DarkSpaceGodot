using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Quests;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированного генератора заданий и активностей.</summary>
public sealed class QuestGenerationTests
{
    [Fact]
    public void GenerateOffers_SameRequest_IsDeterministic()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        List<QuestOffer> first = QuestGenerator.GenerateOffers(request, 5);
        List<QuestOffer> second = QuestGenerator.GenerateOffers(QuestTestKit.Request(), 5);
        Assert.Equal(5, first.Count);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].OfferId, second[i].OfferId);
            Assert.Equal(first[i].Definition.Id, second[i].Definition.Id);
            Assert.Equal(first[i].Definition.Title, second[i].Definition.Title);
            Assert.Equal(first[i].Slot, second[i].Slot);
            Assert.Equal(first[i].Definition.Marker.LocalX, second[i].Definition.Marker.LocalX);
        }
    }

    [Fact]
    public void GenerateOffer_SlotIsIsolatedFromOtherSlotsAndCount()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        List<QuestOffer> three = QuestGenerator.GenerateOffers(request, 3);
        List<QuestOffer> seven = QuestGenerator.GenerateOffers(QuestTestKit.Request(), 7);
        for (int slot = 0; slot < 3; slot++)
        {
            QuestOffer? direct = QuestGenerator.GenerateOffer(QuestTestKit.Request(), slot);
            Assert.NotNull(direct);
            Assert.Equal(three[slot].OfferId, direct!.OfferId);
            Assert.Equal(three[slot].Definition.Id, direct.Definition.Id);
            Assert.Equal(seven[slot].OfferId, direct.OfferId);
        }
    }

    [Fact]
    public void GenerateOffer_DifferentSlots_ProduceDistinctOfferIds()
    {
        List<QuestOffer> offers = QuestGenerator.GenerateOffers(QuestTestKit.Request(), QuestGenerator.MaxOffers);
        var ids = new HashSet<string>(offers.Select(o => o.OfferId));
        Assert.Equal(offers.Count, ids.Count);
    }

    [Fact]
    public void GenerateOffer_ChangesWithSiteAndNpcSeeds()
    {
        List<QuestOffer> baseline = QuestGenerator.GenerateOffers(QuestTestKit.Request(siteSeed: 1), 4);
        List<QuestOffer> otherSite = QuestGenerator.GenerateOffers(QuestTestKit.Request(siteSeed: 2), 4);
        List<QuestOffer> otherNpc = QuestGenerator.GenerateOffers(QuestTestKit.Request(npcSeed: 55), 4);
        Assert.NotEqual(baseline[0].OfferId, otherSite[0].OfferId);
        Assert.NotEqual(baseline[0].OfferId, otherNpc[0].OfferId);
    }

    [Fact]
    public void GenerateOffer_ChangesWithContextConditions()
    {
        List<QuestOffer> baseline = QuestGenerator.GenerateOffers(QuestTestKit.Request(), 4);
        QuestGenerationRequest changed = QuestTestKit.Request(
            faction: FactionId.OrderOfKeepers,
            culture: QuestCulture.Scientific,
            faith: QuestFaith.Keepers,
            raceIndex: 4);
        List<QuestOffer> other = QuestGenerator.GenerateOffers(changed, 4);
        Assert.NotEqual(baseline[0].OfferId, other[0].OfferId);

        QuestOffer slot0 = QuestGenerator.GenerateOffer(QuestTestKit.Request(level: 1, reputation: 0), 0)!;
        QuestOffer level5 = QuestGenerator.GenerateOffer(QuestTestKit.Request(level: 5, reputation: 0), 0)!;
        QuestOffer rep500 = QuestGenerator.GenerateOffer(QuestTestKit.Request(level: 1, reputation: 500), 0)!;
        QuestOffer winter = QuestGenerator.GenerateOffer(QuestTestKit.Request(season: QuestSeason.Winter), 0)!;
        Assert.NotEqual(slot0.OfferId, level5.OfferId);
        Assert.NotEqual(slot0.OfferId, rep500.OfferId);
        Assert.NotEqual(slot0.OfferId, winter.OfferId);
    }

    [Fact]
    public void GenerateOffers_AllOffersSatisfyRequirementsAndAreNotPersonalOrStory()
    {
        QuestGenerationRequest request = QuestTestKit.Request(level: 2, reputation: 100, faction: FactionId.OrderOfKeepers);
        QuestContext context = request.ToContext(0);
        List<QuestOffer> offers = QuestGenerator.GenerateOffers(request, 8);
        Assert.NotEmpty(offers);
        foreach (QuestOffer offer in offers)
        {
            Assert.NotEqual(QuestType.Story, offer.Definition.Type);
            Assert.NotEqual(QuestType.PersonalNpc, offer.Definition.Type);
            Assert.True(offer.Definition.Requirements.IsSatisfiedBy(context), offer.Definition.Id);
            Assert.False(string.IsNullOrEmpty(offer.OfferId));
            Assert.StartsWith("q-", offer.OfferId);
            Assert.False(string.IsNullOrEmpty(offer.Definition.Title));
            Assert.NotEmpty(offer.Definition.Objectives);
        }
    }

    [Fact]
    public void GenerateOffer_RespectsLevelAndReputationGates()
    {
        // faction-rust-bounty требует MinLevel=2, MinReputation=100 — в каталоге; проверим, что контекст низкого
        // уровня/репутации не получает заданий с невыполненными требованиями во всех слотах.
        QuestGenerationRequest low = QuestTestKit.Request(level: 0, reputation: -500, faction: FactionId.RustRaiders, culture: QuestCulture.Martial, faith: QuestFaith.Void, raceIndex: 0);
        QuestContext context = low.ToContext(0);
        for (int slot = 0; slot < 16; slot++)
        {
            QuestOffer? offer = QuestGenerator.GenerateOffer(low, slot);
            if (offer is not null)
            {
                Assert.True(offer.Definition.Requirements.IsSatisfiedBy(context), offer.Definition.Id);
                Assert.DoesNotContain(offer.Definition.Id, new[] { "faction-rust-bounty", "faction-patrol-ledger", "faction-caravan-escort", "diplomacy-trade-talks" });
            }
        }
    }

    [Fact]
    public void GenerateOffer_SkipsCompletedUniqueDefinition()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        int uniqueSlot = -1;
        QuestOffer? target = null;
        for (int slot = 0; slot < 16; slot++)
        {
            QuestOffer? candidate = QuestGenerator.GenerateOffer(request, slot);
            if (candidate is not null && candidate.Definition.Repeat == QuestRepeatMode.Unique)
            {
                uniqueSlot = slot;
                target = candidate;
                break;
            }
        }

        Assert.NotNull(target);
        Assert.True(uniqueSlot >= 0);
        var completed = new QuestGenerationRequest
        {
            WorldSeed = request.WorldSeed,
            SiteSeed = request.SiteSeed,
            NpcSeed = request.NpcSeed,
            LocationId = request.LocationId,
            LocationName = request.LocationName,
            SiteKind = request.SiteKind,
            NpcName = request.NpcName,
            Archetype = request.Archetype,
            Faction = request.Faction,
            Culture = request.Culture,
            Faith = request.Faith,
            RaceIndex = request.RaceIndex,
            RaceName = request.RaceName,
            Level = request.Level,
            Reputation = request.Reputation,
            Relationship = request.Relationship,
            Mood = request.Mood,
            Traits = request.Traits,
            SimTime = request.SimTime,
            Season = request.Season,
            CompletedIds = { target!.Definition.Id },
        };
        QuestOffer? next = QuestGenerator.GenerateOffer(completed, uniqueSlot);
        Assert.NotNull(next);
        Assert.NotEqual(target.Definition.Id, next!.Definition.Id);
    }

    [Fact]
    public void GenerateOffer_InvalidArgumentsThrow_AndCountIsClamped()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QuestGenerator.GenerateOffer(QuestTestKit.Request(), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuestGenerator.GenerateActivity(QuestTestKit.Request(), -1));
        Assert.Throws<ArgumentNullException>(() => QuestGenerator.GenerateOffers(null!));
        Assert.Single(QuestGenerator.GenerateOffers(QuestTestKit.Request(), 0));
        Assert.Equal(QuestGenerator.MaxOffers, QuestGenerator.GenerateOffers(QuestTestKit.Request(), 999).Count);
    }

    [Fact]
    public void GenerateActivity_ReturnsRepeatableActivityOrSeasonalOffer()
    {
        QuestGenerationRequest request = QuestTestKit.Request(season: QuestSeason.Autumn);
        QuestOffer? offer = QuestGenerator.GenerateActivity(request);
        Assert.NotNull(offer);
        Assert.True(offer!.Definition.Kind is QuestKind.Activity or QuestKind.Seasonal);
        Assert.True(offer.Definition.Repeat is QuestRepeatMode.Repeatable or QuestRepeatMode.Seasonal);
        Assert.True(offer.Definition.RepeatCooldownSeconds >= 0);
        Assert.NotNull(QuestGenerator.GenerateActivity(request));
        Assert.Equal(offer.OfferId, QuestGenerator.GenerateActivity(QuestTestKit.Request(season: QuestSeason.Autumn))!.OfferId);
    }

    [Fact]
    public void GenerateActivity_AllSeasonsProduceDeterministicCandidates()
    {
        foreach (QuestSeason season in Enum.GetValues<QuestSeason>())
        {
            var kinds = new HashSet<QuestKind>();
            for (int slot = 0; slot < 20; slot++)
            {
                QuestOffer? offer = QuestGenerator.GenerateActivity(QuestTestKit.Request(season: season), slot);
                Assert.NotNull(offer);
                Assert.True(offer!.Definition.Requirements.IsSatisfiedBy(QuestTestKit.Request(season: season).ToContext(slot)));
                kinds.Add(offer.Definition.Kind);
            }

            Assert.Contains(QuestKind.Activity, kinds);
        }
    }

    [Fact]
    public void GenerateActivity_SeasonalTagsMatchSeason()
    {
        // Осенью доступен праздник урожая (тег autumn) и не доступны winter/summer-события.
        var seen = new HashSet<string>();
        for (int slot = 0; slot < 40; slot++)
        {
            QuestOffer? offer = QuestGenerator.GenerateActivity(QuestTestKit.Request(season: QuestSeason.Autumn), slot);
            if (offer is not null)
            {
                seen.Add(offer.Definition.Id);
                if (offer.Definition.Kind == QuestKind.Seasonal)
                {
                    Assert.Contains("autumn", offer.Definition.Tags);
                }
            }
        }

        Assert.Contains("seasonal-harvest-festival", seen);
    }

    [Fact]
    public void GenerateStoryOffer_FollowsChainChapters()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        QuestOffer? first = QuestGenerator.GenerateStoryOffer(request, null);
        Assert.NotNull(first);
        Assert.Equal("story-echo-signal", first!.Definition.Id);
        Assert.Equal(QuestKind.Story, first.Definition.Kind);

        var state = new QuestChainState { ChainId = "ark-echo", Started = true, CurrentChapterIds = { "ark-echo-2" } };
        QuestOffer? second = QuestGenerator.GenerateStoryOffer(request, state);
        Assert.NotNull(second);
        Assert.Equal("story-pilgrim-road", second!.Definition.Id);

        state.CurrentChapterIds.Clear();
        state.CurrentChapterIds.Add("ark-echo-4");
        QuestOffer? fourth = QuestGenerator.GenerateStoryOffer(request, state);
        Assert.NotNull(fourth);
        Assert.Equal("story-beyond-rift", fourth!.Definition.Id);
        Assert.Null(QuestGenerator.GenerateStoryOffer(request, state, "no-such-chain"));
    }

    [Fact]
    public void GenerateStoryOffer_SkipsCompletedQuest()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        request.CompletedIds.Add("story-echo-signal");
        Assert.Null(QuestGenerator.GenerateStoryOffer(request, null));
    }

    [Fact]
    public void GenerateOffer_MarkerHasDeterministicLocalAnchorAndStreamingRadius()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        bool checkedMarker = false;
        for (int slot = 0; slot < 16; slot++)
        {
            QuestOffer? offer = QuestGenerator.GenerateOffer(request, slot);
            if (offer?.Definition.Marker is { HasLocalPosition: true } marker)
            {
                checkedMarker = true;
                Assert.InRange(marker.LocalX, -900, 900);
                Assert.InRange(marker.LocalY, -40, 60);
                Assert.InRange(marker.LocalZ, -900, 900);
                Assert.True(marker.StreamRadiusMeters >= 0);
                QuestOffer? again = QuestGenerator.GenerateOffer(QuestTestKit.Request(), slot);
                Assert.Equal(marker.LocalX, again!.Definition.Marker.LocalX);
                Assert.Equal(marker.LocalZ, again.Definition.Marker.LocalZ);
            }
        }

        Assert.True(checkedMarker, "Ожидался хотя бы один маркер с локальным якорем.");
    }

    [Fact]
    public void GenerateOffer_TextPlaceholdersAreExpanded()
    {
        foreach (int slot in Enumerable.Range(0, 16))
        {
            QuestOffer? offer = QuestGenerator.GenerateOffer(QuestTestKit.Request(), slot);
            Assert.NotNull(offer);
            Assert.DoesNotContain("{site}", offer!.Definition.Summary);
            Assert.DoesNotContain("{npc}", offer.Definition.Summary);
            Assert.DoesNotContain("{race}", offer.Definition.Summary);
            Assert.DoesNotContain("{faction}", offer.Definition.Summary);
        }
    }

    [Fact]
    public void GenerationRequestAndOffer_Normalize_RepairInvalidValues()
    {
        var request = new QuestGenerationRequest
        {
            SiteKind = (QuestLocationKind)999,
            Archetype = (NpcArchetype)999,
            Faction = (FactionId)999,
            Culture = (QuestCulture)999,
            Faith = (QuestFaith)999,
            RaceIndex = -3,
            Level = 99999,
            Reputation = 99999,
            Relationship = -5,
            Mood = (NpcMood)999,
            Season = (QuestSeason)999,
            SimTime = double.NaN,
            CompletedIds = null!,
            Flags = null!,
        };
        request.Normalize();
        Assert.Equal(QuestLocationKind.Any, request.SiteKind);
        Assert.Null(request.Archetype);
        Assert.Null(request.Faction);
        Assert.Equal(QuestCulture.Any, request.Culture);
        Assert.Equal(QuestFaith.Any, request.Faith);
        Assert.Equal(0, request.RaceIndex);
        Assert.Equal(1000, request.Level);
        Assert.Equal(1000, request.Reputation);
        Assert.Equal(0, request.Relationship);
        Assert.Equal(NpcMood.Calm, request.Mood);
        Assert.Equal(QuestSeason.Spring, request.Season);
        Assert.Equal(0.0, request.SimTime);
        Assert.NotNull(request.CompletedIds);
        Assert.NotNull(request.Flags);

        var offer = new QuestOffer
        {
            OfferId = "",
            Slot = -3,
            Definition = null!,
            IssuerArchetype = (NpcArchetype)999,
            Theme = (PersonalQuestTheme)999,
            GeneratedAtSimTime = double.NaN,
            Hooks = null!,
        };
        offer.Normalize();
        Assert.False(string.IsNullOrEmpty(offer.OfferId));
        Assert.Equal(0, offer.Slot);
        Assert.NotNull(offer.Definition);
        Assert.Null(offer.IssuerArchetype);
        Assert.Null(offer.Theme);
        Assert.Equal(0.0, offer.GeneratedAtSimTime);
        Assert.NotNull(offer.Hooks);
    }
}
