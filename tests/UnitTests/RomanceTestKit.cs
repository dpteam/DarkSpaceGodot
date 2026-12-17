using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Romance;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие профили, отношения и контексты для тестов романтики.</summary>
internal static class RomanceTestKit
{
    public const ulong WorldSeed = 0x5A17C0DEUL;
    public const ulong OwnerId = 11UL;
    public const ulong TargetId = 42UL;

    public static RomanceProfile Profile(
        string name = "Лира",
        ulong seed = 77UL,
        RomanceFaithKind faith = RomanceFaithKind.Secular,
        RomanceCultureKind culture = RomanceCultureKind.Station,
        RomanceProfessionKind profession = RomanceProfessionKind.Pilot,
        NpcArchetype archetype = NpcArchetype.Courier,
        int raceIndex = 0,
        int reputation = 0,
        int reservedness = 40,
        int jealousy = 40,
        int pace = 50,
        RomanceGiftKind gift = RomanceGiftKind.Flowers,
        RomanceVenueKind venue = RomanceVenueKind.Bar,
        RomanceActivityKind activity = RomanceActivityKind.Conversation,
        NpcTraits? traits = null)
    {
        var profile = new RomanceProfile
        {
            ProfileId = seed,
            Seed = seed,
            TargetKind = RomanceTargetKind.Npc,
            Name = name,
            RaceName = raceIndex == 0 ? "Люди" : "Чужие",
            RaceIndex = raceIndex,
            Faith = faith,
            Culture = culture,
            Profession = profession,
            Archetype = archetype,
            Faction = FactionId.FreeTradersGuild,
            Traits = traits?.Clone() ?? new NpcTraits(),
            Reputation = reputation,
            Reservedness = reservedness,
            JealousyTendency = jealousy,
            RomanticPace = pace,
            PreferredGift = gift,
            PreferredVenue = venue,
            PreferredActivity = activity,
            PrefersExclusive = true,
            Tagline = "верит в тихие разговоры",
        };
        profile.Normalize();
        return profile;
    }

    public static RomanceRelationship Relationship(
        RomanceStage stage = RomanceStage.Couple,
        int affection = -1,
        int attraction = -1,
        int trust = -1,
        int respect = -1,
        int jealousy = 0,
        int grievance = 0,
        int passion = -1,
        int attachment = -1,
        bool married = false,
        bool betrothed = false,
        bool broken = false,
        bool widowed = false,
        int dates = -1,
        int compatibility = 600,
        ulong seed = 4242UL,
        long lastTick = 1000L)
    {
        int defaultAffection;
        int defaultAttraction;
        int defaultTrust;
        int defaultRespect;
        int defaultPassion;
        int defaultAttachment;
        int defaultDates;
        switch (stage)
        {
            case RomanceStage.Stranger:
                defaultAffection = 0;
                defaultAttraction = 0;
                defaultTrust = 0;
                defaultRespect = 0;
                defaultPassion = 0;
                defaultAttachment = 0;
                defaultDates = 0;
                break;
            case RomanceStage.Acquaintance:
                defaultAffection = 100;
                defaultAttraction = 80;
                defaultTrust = 100;
                defaultRespect = 60;
                defaultPassion = 30;
                defaultAttachment = 50;
                defaultDates = 0;
                break;
            case RomanceStage.Flirting:
                defaultAffection = 260;
                defaultAttraction = 240;
                defaultTrust = 160;
                defaultRespect = 120;
                defaultPassion = 90;
                defaultAttachment = 100;
                defaultDates = 0;
                break;
            case RomanceStage.Dating:
                defaultAffection = 460;
                defaultAttraction = 400;
                defaultTrust = 320;
                defaultRespect = 240;
                defaultPassion = 220;
                defaultAttachment = 220;
                defaultDates = 1;
                break;
            case RomanceStage.Estranged:
                defaultAffection = 250;
                defaultAttraction = 200;
                defaultTrust = 120;
                defaultRespect = 100;
                defaultPassion = 80;
                defaultAttachment = 180;
                defaultDates = 1;
                if (grievance < 0)
                {
                    grievance = 800;
                }

                broken = true;
                break;
            default:
                defaultAffection = 700;
                defaultAttraction = 550;
                defaultTrust = 620;
                defaultRespect = 450;
                defaultPassion = 480;
                defaultAttachment = 500;
                defaultDates = 3;
                break;
        }

        var relationship = new RomanceRelationship(
            OwnerId,
            TargetId,
            RomanceTargetKind.Npc,
            "Лира",
            seed)
        {
            Stats = new RomanceStats(new[]
            {
                affection >= 0 ? affection : defaultAffection,
                attraction >= 0 ? attraction : defaultAttraction,
                trust >= 0 ? trust : defaultTrust,
                respect >= 0 ? respect : defaultRespect,
                jealousy,
                grievance,
                passion >= 0 ? passion : defaultPassion,
                attachment >= 0 ? attachment : defaultAttachment,
            }),
            CompatibilityScore = compatibility,
            CompatibilitySummary = "тестовая совместимость",
            CreatedSecond = 100L,
            LastActionSecond = 500L,
            LastTickSecond = lastTick,
            DateCount = dates >= 0 ? dates : defaultDates,
            InteractionCount = 0,
            IsMarried = married,
            IsBetrothed = betrothed,
            IsWidowed = widowed,
            IsBrokenUp = broken,
        };
        relationship.Normalize();
        return relationship;
    }

    public static RomanceInventoryItem Item(
        RomanceGiftKind kind = RomanceGiftKind.Flowers,
        int value = 50,
        int quality = 60,
        string id = "gift-1")
    {
        var item = new RomanceInventoryItem(id, kind, value, quality)
        {
            IsFlower = kind == RomanceGiftKind.Flowers,
            IsFood = kind is RomanceGiftKind.Sweets or RomanceGiftKind.Drink
                or RomanceGiftKind.Provision,
            IsArtifact = kind == RomanceGiftKind.Artifact,
        };
        item.Normalize();
        return item;
    }

    public static RomanceNpcContext Context(
        RomanceProfile? profile = null,
        NpcMood mood = NpcMood.Calm,
        int relation = 0,
        int reputation = 0,
        int wanted = 0,
        int raceRelation = 0,
        bool sharedFaith = false,
        bool temple = false,
        bool funeral = false,
        int witnesses = 0,
        int crowd = 0,
        bool camera = false,
        bool hasSecret = false,
        bool secretKnown = false,
        DarkSpace.Core.MarkovReasoning.MarkovThoughtKind? thought = null,
        DarkSpace.Core.MarkovReasoning.MarkovTone? tone = null,
        int moodIntensity = 50)
        => new()
        {
            Profile = profile ?? Profile(),
            Mood = mood,
            MoodIntensity = moodIntensity,
            RelationToListener = relation,
            PlayerReputation = reputation,
            WantedLevel = wanted,
            RaceRelation = raceRelation,
            SharedFaith = sharedFaith,
            IsTemple = temple,
            IsFuneral = funeral,
            Witnesses = witnesses,
            CrowdSize = crowd,
            HasCamera = camera,
            HasSecret = hasSecret,
            SecretKnown = secretKnown,
            LastThought = thought,
            LastTone = tone,
            PlayerName = "Иван",
        };

    public static RomanceCoopState CoopState(ulong ownerId = 11UL, string ownerName = "Анна")
        => new()
        {
            OwnerId = ownerId,
            OwnerName = ownerName,
            CurrentSecond = 100L,
        };
}
