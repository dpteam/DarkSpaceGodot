using System;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Interaction;
using DarkSpace.Core.Npc;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие профили и контексты для тестов взаимодействия с NPC.</summary>
internal static class NpcInteractionTestKit
{
    public const ulong WorldSeed = 0x1A2B3C4DUL;

    public static NpcProfile Profile(
        NpcArchetype archetype = NpcArchetype.Dockworker,
        NpcMood mood = NpcMood.Calm,
        int aggression = 50,
        int curiosity = 50,
        int greed = 50,
        int piety = 50,
        int discipline = 50,
        int humor = 50,
        int loyalty = 50,
        int caution = 50,
        int xenophobia = 50,
        int ambition = 50,
        int raceIndex = 0,
        ulong npcId = 7UL,
        ulong seed = 77UL)
        => new()
        {
            NpcId = npcId,
            Seed = seed,
            Name = "Тестовый NPC",
            Callsign = "Тест",
            Title = "житель",
            Archetype = archetype,
            Faction = FactionId.FreeTradersGuild,
            RaceIndex = raceIndex,
            RaceName = raceIndex > 0 ? "Чужие" : "Люди",
            Settlement = SettlementKind.OrbitalStation,
            Ideology = NpcIdeology.SecularPragmatist,
            Mood = mood,
            MoodIntensity = 50,
            AgeYears = 30,
            VoiceSeed = seed + 3UL,
            Traits = new NpcTraits(new[]
            {
                aggression, curiosity, greed, piety, discipline, humor, loyalty, caution, xenophobia, ambition,
            }),
        };

    public static NpcChatContext Context(
        int standing = 0,
        int trust = 0,
        int fear = 0,
        int wanted = 0,
        int witnesses = 0,
        int crowd = 0,
        bool armed = false,
        int comprehension = 1000,
        bool translator = false,
        bool temple = false,
        bool funeral = false,
        bool sharedFaith = false,
        bool camera = false,
        long second = 100L,
        ulong worldSeed = WorldSeed)
        => new()
        {
            PlayerName = "Иван",
            WorldSeed = worldSeed,
            Second = second,
            PlayerStanding = standing,
            PlayerTrust = trust,
            NpcFear = fear,
            PlayerWantedLevel = wanted,
            RaceRelation = 0,
            SharesFaith = sharedFaith,
            PlayerFaithStance = InteractionFaithStance.Observant,
            IsTemple = temple,
            IsFuneral = funeral,
            Witnesses = witnesses,
            CrowdSize = crowd,
            HasCamera = camera,
            PlayerArmed = armed,
            LanguageComprehensionPermille = comprehension,
            HasTranslator = translator,
            Area = DarkSpace.Core.Law.LawAreaKind.StationInterior,
        };
}