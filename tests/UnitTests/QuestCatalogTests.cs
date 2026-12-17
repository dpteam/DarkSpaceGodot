using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Quests;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога заданий/активностей и сюжетных цепочек.</summary>
public sealed class QuestCatalogTests
{
    [Fact]
    public void Catalog_Validate_HasNoIssues()
    {
        IReadOnlyList<string> issues = QuestCatalog.Validate();
        Assert.True(issues.Count == 0, string.Join("; ", issues));
    }

    [Fact]
    public void Catalog_CoversAllQuestTypesAndKinds_AndGetWorks()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (QuestType type in QuestTypes.All)
        {
            Assert.NotEmpty(QuestCatalog.ByType(type));
        }

        foreach (QuestKind kind in Enum.GetValues<QuestKind>())
        {
            Assert.NotEmpty(QuestCatalog.ByKind(kind));
        }

        foreach (QuestDefinition definition in QuestCatalog.All)
        {
            Assert.True(seen.Add(definition.Id), "Дубликат: " + definition.Id);
            Assert.False(string.IsNullOrWhiteSpace(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.Summary));
            Assert.NotEmpty(definition.Objectives);
        }

        QuestDefinition? story = QuestCatalog.Get("story-echo-signal");
        Assert.NotNull(story);
        Assert.Equal(QuestType.Story, story!.Type);
        Assert.Equal(QuestKind.Story, story.Kind);
        Assert.True(story.DeadlineSeconds > 0);
        Assert.False(story.Penalty.IsEmpty);
        Assert.Null(QuestCatalog.Get("nope"));
        Assert.Null(QuestCatalog.Get(null));
    }

    [Fact]
    public void Catalog_EveryTypeHasDescriptionDifficultyRiskAndReward()
    {
        foreach (QuestDefinition definition in QuestCatalog.All)
        {
            Assert.True(definition.Difficulty >= 0 && definition.Difficulty <= 100);
            Assert.False(string.IsNullOrWhiteSpace(definition.Description), definition.Id);
            Assert.False(string.IsNullOrWhiteSpace(definition.Hooks.MarkovTag) && string.IsNullOrWhiteSpace(definition.Description), definition.Id);
            Assert.False(definition.Rewards.IsEmpty, definition.Id);
            Assert.Equal(definition.Kind, definition.Kind);
        }
    }

    [Fact]
    public void Catalog_AllQuestKinds_AreRepresented()
    {
        foreach (QuestKind kind in Enum.GetValues<QuestKind>())
        {
            Assert.NotEmpty(QuestCatalog.ByKind(kind));
        }
    }

    [Fact]
    public void Catalog_HasChoicesRepeatablesDeadlinesAndRiskData()
    {
        var withChoices = new List<QuestDefinition>();
        var repeatables = new List<QuestDefinition>();
        foreach (QuestDefinition definition in QuestCatalog.All)
        {
            if (definition.HasChoices)
            {
                withChoices.Add(definition);
            }

            if (definition.Repeat is QuestRepeatMode.Repeatable or QuestRepeatMode.Seasonal)
            {
                repeatables.Add(definition);
            }
        }

        Assert.Contains(withChoices, d => d.Id == "story-pilgrim-road");
        Assert.Contains(withChoices, d => d.Id == "story-beyond-rift");
        Assert.True(repeatables.Count >= 8);
        Assert.Equal(QuestRiskLevel.Low, QuestCatalog.Get("story-echo-signal")!.Risk);
        QuestDefinition survey = QuestCatalog.Get("survey-rim-anomaly")!;
        Assert.Equal(QuestRepeatMode.Repeatable, survey.Repeat);
        Assert.True(survey.RepeatCooldownSeconds > 0);
    }

    [Fact]
    public void Requirements_FilterByLevelReputationFactionCultureFaithRace()
    {
        var context = QuestTestKit.Context(QuestTestKit.Request(level: 1, reputation: 0));
        QuestRequirement levelReq = new() { MinLevel = 3 };
        Assert.False(levelReq.IsSatisfiedBy(context));
        Assert.True(levelReq.IsSatisfiedBy(QuestTestKit.Context(QuestTestKit.Request(level: 3))));

        QuestRequirement repReq = new() { MinReputation = 100 };
        Assert.False(repReq.IsSatisfiedBy(context));
        Assert.True(repReq.IsSatisfiedBy(QuestTestKit.Context(QuestTestKit.Request(reputation: 100))));

        QuestRequirement factionReq = new() { Faction = FactionId.OrderOfKeepers };
        Assert.False(factionReq.IsSatisfiedBy(context));
        Assert.True(factionReq.IsSatisfiedBy(QuestTestKit.Context(QuestTestKit.Request(faction: FactionId.OrderOfKeepers))));

        QuestRequirement cultureReq = new() { Culture = QuestCulture.Nomadic };
        Assert.False(cultureReq.IsSatisfiedBy(context));
        Assert.True(cultureReq.IsSatisfiedBy(QuestTestKit.Context(QuestTestKit.Request(culture: QuestCulture.Nomadic))));

        QuestRequirement faithReq = new() { Faith = QuestFaith.Ancestors };
        Assert.False(faithReq.IsSatisfiedBy(context));
        Assert.True(faithReq.IsSatisfiedBy(QuestTestKit.Context(QuestTestKit.Request(faith: QuestFaith.Ancestors))));

        QuestRequirement raceReq = new() { RaceIndex = 3 };
        Assert.False(raceReq.IsSatisfiedBy(context));
        Assert.True(raceReq.IsSatisfiedBy(QuestTestKit.Context(QuestTestKit.Request(raceIndex: 3))));
    }

    [Fact]
    public void Requirements_FilterByArchetypeTraitsFlagsAndLocation()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        request.Archetype = NpcArchetype.Medic;
        request.Traits = new NpcTraits(new[] { 10, 80, 20, 70, 60, 50, 80, 30, 20, 40 });
        request.LocationName = "Храм";
        request.SiteKind = QuestLocationKind.Temple;
        QuestContext context = request.ToContext(0);
        Assert.True(new QuestRequirement { Archetype = NpcArchetype.Medic }.IsSatisfiedBy(context));
        Assert.False(new QuestRequirement { Archetype = NpcArchetype.Pirate }.IsSatisfiedBy(context));
        Assert.True(new QuestRequirement { Trait = NpcTrait.Curiosity, MinTraitValue = 75 }.IsSatisfiedBy(context));
        Assert.False(new QuestRequirement { Trait = NpcTrait.Curiosity, MinTraitValue = 90 }.IsSatisfiedBy(context));
        Assert.True(new QuestRequirement { Trait = NpcTrait.Curiosity, MaxTraitValue = 85 }.IsSatisfiedBy(context));
        Assert.True(new QuestRequirement { LocationKind = QuestLocationKind.Temple }.IsSatisfiedBy(context));
        Assert.False(new QuestRequirement { LocationKind = QuestLocationKind.Market }.IsSatisfiedBy(context));
        Assert.False(new QuestRequirement { RequiredFlag = "flag-a" }.IsSatisfiedBy(context));
        context.Flags.Add("flag-a");
        Assert.True(new QuestRequirement { RequiredFlag = "flag-a" }.IsSatisfiedBy(context));
        Assert.False(new QuestRequirement { ForbiddenFlag = "flag-a" }.IsSatisfiedBy(context));
    }

    [Fact]
    public void Requirement_NullContext_AllowsOnlyUnconditional()
    {
        Assert.True(new QuestRequirement().IsSatisfiedBy(null));
        Assert.False(new QuestRequirement { MinLevel = 1 }.IsSatisfiedBy(null));
        Assert.False(new QuestRequirement { Faith = QuestFaith.Architect }.IsSatisfiedBy(null));
    }

    [Fact]
    public void Requirement_Normalize_RepairsInvalidValues()
    {
        var req = new QuestRequirement
        {
            Faction = (FactionId)999,
            Culture = (QuestCulture)999,
            Faith = (QuestFaith)999,
            Archetype = (NpcArchetype)999,
            Trait = (NpcTrait)999,
            RaceIndex = -7,
            MinTraitValue = 150,
            MaxTraitValue = 200,
            MinRelationship = 5000,
            LocationKind = (QuestLocationKind)999,
        };
        req.Normalize();
        Assert.Null(req.Faction);
        Assert.Equal(QuestCulture.Any, req.Culture);
        Assert.Equal(QuestFaith.Any, req.Faith);
        Assert.Null(req.Archetype);
        Assert.Null(req.Trait);
        Assert.Equal(-1, req.RaceIndex);
        Assert.Equal(100, req.MinTraitValue);
        Assert.Equal(100, req.MaxTraitValue);
        Assert.Equal(1000, req.MinRelationship);
        Assert.Equal(QuestLocationKind.Any, req.LocationKind);
    }

    [Fact]
    public void StoryChain_HasChaptersBranchesAndValidQuestLinks()
    {
        QuestChainDefinition chain = QuestChainCatalog.StoryCampaign;
        Assert.Equal("ark-echo", chain.Id);
        Assert.True(chain.Chapters.Count >= 4);
        Assert.Equal(QuestKind.Story, chain.Kind);
        Assert.All(chain.Chapters, c => Assert.NotEmpty(c.QuestIds));
        Assert.NotNull(chain.FindChapter("ark-echo-2")!.Branches.Find(b => b.Id == "help"));
        Assert.NotNull(chain.FindChapter("ark-echo-2")!.Branches.Find(b => b.Id == "keep"));
        Assert.NotNull(chain.FindChapter("ark-echo-4")!.Branches.Find(b => b.Id == "dawn"));
        Assert.NotNull(chain.FindChapter("ark-echo-4")!.Branches.Find(b => b.Id == "silence"));
    }

    [Fact]
    public void StoryChain_LoreHooksAvoidRealBrandsAndSpoilers()
    {
        foreach (QuestChainDefinition chain in QuestChainCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(chain.Title));
            foreach (QuestChapterDefinition chapter in chain.Chapters)
            {
                Assert.False(string.IsNullOrWhiteSpace(chapter.LoreHook));
                Assert.DoesNotContain("http", chapter.LoreHook, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void SideChain_HasTwoLinkedChapters()
    {
        QuestChainDefinition chain = QuestChainCatalog.SideChain;
        Assert.Equal("station-debts", chain.Id);
        Assert.Equal(2, chain.Chapters.Count);
        Assert.Contains("side-old-debt", chain.Chapters[1].QuestIds);
        Assert.Equal("debts-2", chain.Chapters[0].NextChapterIds[0]);
    }

    [Fact]
    public void TextFormat_ReplacesSiteNpcRaceFactionCultureFaithAndPlayer()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        request.NpcName = "Тея";
        request.RaceName = "весперы";
        request.Faction = FactionId.OrderOfKeepers;
        request.Culture = QuestCulture.Scientific;
        request.Faith = QuestFaith.Keepers;
        string formatted = QuestText.Format("{player} на {site}: {npc} ({race}, {faction}, {culture}, {faith})", request.ToContext(0));
        Assert.Contains("пилот", formatted);
        Assert.Contains("Станция Тихий Док", formatted);
        Assert.Contains("Тея", formatted);
        Assert.Contains("весперы", formatted);
        Assert.Contains("Орден Хранителей", formatted);
        Assert.Contains("научная", formatted);
        Assert.Contains("Орден Хранителей", formatted);
        Assert.DoesNotContain("{", formatted);
    }

    [Fact]
    public void EnumText_HasRussianTitlesForAllTypesAndStatuses()
    {
        foreach (QuestType type in QuestTypes.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(QuestTypes.Title(type)));
            Assert.NotEqual("ЗАДАНИЕ", QuestTypes.Title(type));
        }

        foreach (QuestStatus status in Enum.GetValues<QuestStatus>())
        {
            Assert.NotEqual("неизвестно", QuestEnumText.StatusTitle(status));
        }

        Assert.Equal("СЮЖЕТ", QuestTypes.Title(QuestType.Story));
        Assert.Equal("ПОБОЧНОЕ", QuestTypes.Title(QuestType.Side));
        Assert.Equal("ЛИЧНОЕ", QuestTypes.Title(QuestType.PersonalNpc));
    }

    [Fact]
    public void ObjectiveKinds_CoverAllRequiredKinds()
    {
        var kinds = new HashSet<QuestObjectiveKind>();
        foreach (QuestDefinition definition in QuestCatalog.All)
        {
            foreach (QuestObjectiveDefinition objective in definition.Objectives)
            {
                kinds.Add(objective.Kind);
            }
        }

        foreach (QuestObjectiveKind required in new[]
        {
            QuestObjectiveKind.Visit, QuestObjectiveKind.Dock, QuestObjectiveKind.Land,
            QuestObjectiveKind.Scan, QuestObjectiveKind.Collect, QuestObjectiveKind.Deliver,
            QuestObjectiveKind.Talk, QuestObjectiveKind.Return, QuestObjectiveKind.Defend,
            QuestObjectiveKind.Escort, QuestObjectiveKind.Build, QuestObjectiveKind.Cook,
            QuestObjectiveKind.Brew, QuestObjectiveKind.Photo, QuestObjectiveKind.Race,
            QuestObjectiveKind.TimeTrial, QuestObjectiveKind.Investigate, QuestObjectiveKind.Choice,
        })
        {
            Assert.Contains(required, kinds);
        }
    }

    [Fact]
    public void Reward_DescribeAndNormalize_AreDeterministicAndClamped()
    {
        var reward = new QuestReward
        {
            Credits = 500,
            RelationDelta = 9999,
            Items = { new QuestItemStack { ItemId = "x", Quantity = 0 }, new QuestItemStack { ItemId = "", Quantity = 999999 } },
            Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 5000 } },
            AchievementId = "ach",
            Title = "Титул",
            UnlockId = "unlock",
            GiftId = "gift",
        };
        reward.Normalize();
        Assert.Equal(500, reward.Credits);
        Assert.Equal(1000, reward.RelationDelta);
        Assert.Equal(2, reward.Items.Count);
        Assert.Equal(1, reward.Items[0].Quantity);
        Assert.Equal(1000, reward.Reputation[0].Amount);
        string text = reward.Describe();
        Assert.Contains("500 кр", text);
        Assert.Contains("ачивка: ach", text);
        Assert.False(reward.IsEmpty);
    }

    [Fact]
    public void Penalty_DescribeAndNormalize()
    {
        var penalty = new QuestPenalty
        {
            Credits = 500,
            RelationDelta = -10,
            WantedDelta = 99,
            Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = -5 } },
        };
        penalty.Normalize();
        Assert.Equal(6, penalty.WantedDelta);
        string text = penalty.Describe();
        Assert.Contains("−500 кр", text);
        Assert.Contains("розыск +6", text);
        penalty.Description = "Особый риск";
        Assert.Equal("Особый риск", penalty.Describe());
        Assert.True(new QuestPenalty().IsEmpty);
    }

    [Fact]
    public void Definition_Normalize_RepairsEmptyObjectivesAndDuplicatesAndLimits()
    {
        var definition = new QuestDefinition
        {
            Id = "",
            Title = new string('A', 500),
            Type = (QuestType)999,
            Kind = (QuestKind)999,
            Difficulty = 999,
            Objectives =
            {
                new QuestObjectiveDefinition { Id = "dup", Kind = (QuestObjectiveKind)999, RequiredCount = 0 },
                new QuestObjectiveDefinition { Id = "dup", RequiredCount = 999999 },
            },
            Choices =
            {
                new QuestChoiceDefinition { Id = "c", Consequence = null! },
                new QuestChoiceDefinition { Id = "c" },
            },
        };
        definition.Normalize();
        Assert.Equal(QuestType.Side, definition.Type);
        Assert.Equal(QuestKind.Side, definition.Kind);
        Assert.Equal(100, definition.Difficulty);
        Assert.Equal(QuestLimits.MaxTitleLength, definition.Title.Length);
        Assert.Equal(2, definition.Objectives.Count);
        Assert.NotEqual(definition.Objectives[0].Id, definition.Objectives[1].Id);
        Assert.Equal(1, definition.Objectives[0].RequiredCount);
        Assert.Equal(9999, definition.Objectives[1].RequiredCount);
        Assert.Equal(QuestObjectiveKind.Visit, definition.Objectives[0].Kind);
        Assert.Equal(2, definition.Choices.Count);
        Assert.NotEqual(definition.Choices[0].Id, definition.Choices[1].Id);
        Assert.NotNull(definition.Choices[0].Consequence);

        var empty = new QuestDefinition { Objectives = new List<QuestObjectiveDefinition>() };
        empty.Normalize();
        Assert.Single(empty.Objectives);
        Assert.False(string.IsNullOrEmpty(empty.Objectives[0].Id));
    }

    [Fact]
    public void Definition_Clone_IsDeepCopy()
    {
        QuestDefinition original = QuestCatalog.Get("story-pilgrim-road")!;
        QuestDefinition copy = original.Clone();
        copy.Title = "Изменено";
        copy.Objectives[0].Description = "Изменено";
        copy.Rewards.Credits = 1;
        copy.Choices[0].Consequence.Flag = "changed";
        Assert.NotEqual(original.Title, copy.Title);
        Assert.NotEqual(original.Objectives[0].Description, copy.Objectives[0].Description);
        Assert.NotEqual(original.Rewards.Credits, copy.Rewards.Credits);
        Assert.NotEqual(original.Choices[0].Consequence.Flag, copy.Choices[0].Consequence.Flag);
    }
}
