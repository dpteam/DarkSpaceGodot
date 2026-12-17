using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Quests;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие детерминированные фикстуры тестов модуля заданий.</summary>
internal static class QuestTestKit
{
    public const ulong WorldSeed = 0x51A7UL;

    public static QuestGenerationRequest Request(
        ulong siteSeed = 0x1001UL,
        ulong npcSeed = 0x2002UL,
        QuestLocationKind siteKind = QuestLocationKind.Station,
        FactionId? faction = FactionId.FreeTradersGuild,
        QuestCulture culture = QuestCulture.Frontier,
        QuestFaith faith = QuestFaith.Reason,
        int raceIndex = 0,
        int level = 1,
        int reputation = 0,
        int relationship = 250,
        QuestSeason season = QuestSeason.Spring)
    {
        return new QuestGenerationRequest
        {
            WorldSeed = WorldSeed,
            SiteSeed = siteSeed,
            NpcSeed = npcSeed,
            LocationId = "site-1",
            LocationName = "Станция Тихий Док",
            SiteKind = siteKind,
            NpcName = "Мира",
            Archetype = NpcArchetype.Dockworker,
            Faction = faction,
            Culture = culture,
            Faith = faith,
            RaceIndex = raceIndex,
            RaceName = "весперы",
            Level = level,
            Reputation = reputation,
            Relationship = relationship,
            Mood = NpcMood.Calm,
            Traits = new NpcTraits(new[] { 40, 60, 45, 50, 55, 60, 65, 50, 30, 55 }),
            SimTime = 100.0,
            Season = season,
        };
    }

    public static QuestContext Context(QuestGenerationRequest? request = null)
    {
        QuestGenerationRequest value = request ?? Request();
        return value.ToContext(0);
    }

    public static QuestOffer Offer(string definitionId, string offerId = "test-offer", int slot = 0)
    {
        QuestDefinition? source = QuestCatalog.Get(definitionId);
        if (source is null)
        {
            throw new InvalidOperationException("Нет определения " + definitionId);
        }

        var offer = new QuestOffer
        {
            OfferId = offerId,
            Slot = slot,
            Definition = source.Clone(),
            IssuerNpcId = 0x2002UL,
            IssuerNpcName = "Мира",
            IssuerArchetype = NpcArchetype.Dockworker,
            IssuerRaceName = "весперы",
            LocationName = "Станция Тихий Док",
            GeneratedAtSimTime = 100.0,
            RequestLine = source.IntroLine,
            AcceptLine = source.AcceptLine,
            DeclineLine = source.DeclineLine,
            ReturnLine = source.ReturnLine,
            ThankLine = source.ThankLine,
            Hooks = source.Hooks.Clone(),
        };
        offer.Normalize();
        return offer;
    }

    public static PersonalQuestRequest PersonalRequest(
        NpcArchetype archetype = NpcArchetype.Dockworker,
        int relationship = 250,
        int piety = 50,
        int loyalty = 50,
        int greed = 50,
        int curiosity = 50,
        int aggression = 50,
        int ambition = 50,
        QuestCulture culture = QuestCulture.Frontier,
        QuestFaith faith = QuestFaith.Reason,
        NpcMood mood = NpcMood.Calm,
        int moodIntensity = 40,
        int raceIndex = 0,
        string raceName = "весперы",
        PersonalQuestTheme? theme = null,
        int slot = 0)
    {
        var traits = new int[NpcTraits.Count];
        for (int i = 0; i < traits.Length; i++)
        {
            traits[i] = 50;
        }

        traits[(int)NpcTrait.Piety] = piety;
        traits[(int)NpcTrait.Loyalty] = loyalty;
        traits[(int)NpcTrait.Greed] = greed;
        traits[(int)NpcTrait.Curiosity] = curiosity;
        traits[(int)NpcTrait.Aggression] = aggression;
        traits[(int)NpcTrait.Ambition] = ambition;
        return new PersonalQuestRequest
        {
            WorldSeed = WorldSeed,
            NpcSeed = 0x3003UL,
            NpcId = 0xA1B2C3D4UL,
            NpcName = "Тея",
            Archetype = archetype,
            Settlement = SettlementKind.OrbitalStation,
            Faction = FactionId.FreeTradersGuild,
            Culture = culture,
            Faith = faith,
            RaceIndex = raceIndex,
            RaceName = raceName,
            LocationId = "station-dock-3",
            LocationName = "Станция Тихий Док",
            SiteKind = QuestLocationKind.Station,
            Mood = mood,
            MoodIntensity = moodIntensity,
            Traits = new NpcTraits(traits),
            Level = 1,
            Reputation = 50,
            Relationship = relationship,
            Slot = slot,
            SimTime = 200.0,
            ThemeOverride = theme,
        };
    }

    public static SandboxConfig Sandbox(bool anyMission = false)
    {
        var rules = new SandboxRules
        {
            Features = SandboxFeature.FreeCredits | (anyMission ? SandboxFeature.AnyMission : SandboxFeature.None),
            MaxCreditsPerGrant = 1000.0,
            MaxGrantQuantity = 100,
            MaxSpawnCount = 4,
            MaxTimeScale = 4.0,
        };
        return SandboxConfig.CreateEnabled(WorldSeed, rules, "тест песочницы");
    }
}
