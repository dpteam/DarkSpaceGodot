using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Npc;

/// <summary>
/// Детерминированный генератор профилей NPC по <c>(worldSeed, faction/race, npcSeed)</c>.
/// </summary>
/// <remarks>
/// <para>
/// Один и тот же запрос всегда даёт идентичный профиль: имя, архетип, идеология, черты характера,
/// настроение, биография, убеждения, предпочтения, политический компас и взгляды на 6 фракций.
/// Генератор не использует системные часы, недетерминированный ГПСЧ, глобальные идентификаторы
/// или строковые хеши платформы; все решения — stateless-хеши <see cref="NpcSeeds"/>.
/// </para>
/// </remarks>
public static class NpcProfileGenerator
{
    /// <summary>Генерирует профиль NPC.</summary>
    /// <param name="request">Запрос генерации; отрицательный <see cref="NpcGenerationRequest.RaceIndex"/> клампится в 0.</param>
    /// <returns>Новый нормализованный профиль.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static NpcProfile Generate(NpcGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ulong root = NpcSeeds.Root(request.WorldSeed, NpcSeeds.ContentVersion);
        ulong seed = request.NpcSeed;
        int raceIndex = Math.Max(0, request.RaceIndex);

        NpcArchetype archetype = request.Archetype ?? PickArchetype(root, seed, request.Faction);
        NpcArchetypeDefinition archetypeDef = NpcCatalog.GetArchetype(archetype);
        NpcIdeology ideology = PickIdeology(root, seed, request.Faction);
        NpcIdeologyDefinition ideologyDef = NpcCatalog.GetIdeology(ideology);
        SettlementKind settlement = request.Settlement ?? PickSettlement(root, seed, archetypeDef);
        SettlementDefinition settlementDef = NpcCatalog.GetSettlement(settlement);
        string raceName = string.IsNullOrWhiteSpace(request.RaceName)
            ? NpcNameGenerator.GenerateRaceName(root, raceIndex)
            : request.RaceName.Trim();

        string name = NpcNameGenerator.GenerateName(root, seed, request.Faction, settlement);
        string callsign = NpcNameGenerator.GenerateCallsign(root, seed, request.Faction);
        NpcTraits traits = GenerateTraits(root, seed, archetypeDef, ideologyDef);

        var profile = new NpcProfile
        {
            NpcId = NonZero(NpcSeeds.For(root, NpcSeedPurpose.ProfileId, seed, 0L, 0)),
            Seed = seed,
            Name = name,
            Callsign = callsign,
            Title = archetypeDef.Title,
            Archetype = archetype,
            Faction = request.Faction,
            RaceIndex = raceIndex,
            RaceName = raceName,
            Settlement = settlement,
            Ideology = ideology,
            Traits = traits,
            Mood = PickMood(root, seed, archetypeDef, traits),
            MoodIntensity = 25 + NpcSeeds.Range(NpcSeeds.For(root, NpcSeedPurpose.MoodPick, seed, 0L, 1), 0, 50),
            AgeYears = PickAge(root, seed, archetype),
            Compass = NpcPoliticsModel.BuildCompass(traits, ideology),
            VoiceSeed = NonZero(NpcSeeds.For(root, NpcSeedPurpose.DetailPick, seed, 0L, 7)),
        };

        profile.Beliefs = BuildBeliefs(root, seed, profile);
        profile.Preferences = BuildPreferences(root, seed, profile);
        profile.Dislikes = BuildDislikes(root, seed, profile);
        profile.Opinions = NpcPoliticsModel.BuildOpinions(ideology, request.Faction, traits, root, seed);
        string firstBelief = profile.Beliefs.Count > 0 ? profile.Beliefs[0] : ideologyDef.Creed;
        profile.Bio = $"{name} («{callsign}») — {archetypeDef.Title}, поселение «{settlementDef.Title}». {firstBelief}";
        profile.Normalize();
        return profile;
    }

    /// <summary>Генерирует пакет из <paramref name="count"/> профилей с производными сидами (детерминированно).</summary>
    /// <param name="request">Базовый запрос (его <see cref="NpcGenerationRequest.NpcSeed"/> — корневой для пакета).</param>
    /// <param name="count">Число профилей (1…256).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static List<NpcProfile> GenerateBatch(NpcGenerationRequest request, int count)
    {
        ArgumentNullException.ThrowIfNull(request);
        int total = Math.Clamp(count, 1, 256);
        ulong root = NpcSeeds.Root(request.WorldSeed, NpcSeeds.ContentVersion);
        var result = new List<NpcProfile>(total);
        for (int i = 0; i < total; i++)
        {
            ulong derivedSeed = NonZero(NpcSeeds.For(
                root,
                NpcSeedPurpose.ProfileId,
                request.NpcSeed,
                i,
                1000));
            result.Add(Generate(new NpcGenerationRequest
            {
                WorldSeed = request.WorldSeed,
                Faction = request.Faction,
                NpcSeed = derivedSeed,
                Archetype = request.Archetype,
                Settlement = request.Settlement,
                RaceIndex = request.RaceIndex,
                RaceName = request.RaceName,
            }));
        }

        return result;
    }

    private static NpcArchetype PickArchetype(ulong root, ulong seed, FactionId faction)
    {
        IReadOnlyList<NpcArchetypeDefinition> defs = NpcCatalog.ArchetypeDefinitions;
        var weights = new int[defs.Count];
        int total = 0;
        for (int i = 0; i < defs.Count; i++)
        {
            int weight = 100 + FactionArchetypeBonus(faction, defs[i].Archetype);
            weights[i] = weight;
            total += weight;
        }

        int roll = NpcSeeds.Range(NpcSeeds.For(root, NpcSeedPurpose.ArchetypePick, seed, (long)faction, 0), 0, total);
        for (int i = 0; i < defs.Count; i++)
        {
            if (roll < weights[i])
            {
                return defs[i].Archetype;
            }

            roll -= weights[i];
        }

        return defs[0].Archetype;
    }

    private static int FactionArchetypeBonus(FactionId faction, NpcArchetype archetype)
    {
        return faction switch
        {
            FactionId.OrderOfKeepers => archetype switch
            {
                NpcArchetype.Guard => 250,
                NpcArchetype.Priest => 200,
                NpcArchetype.Scientist => 120,
                NpcArchetype.Pirate => -80,
                _ => 0,
            },
            FactionId.VoidSyndicate => archetype switch
            {
                NpcArchetype.Smuggler => 250,
                NpcArchetype.Trader => 200,
                NpcArchetype.Pirate => 80,
                NpcArchetype.Courier => 100,
                _ => 0,
            },
            FactionId.EmpireOfDawn => archetype switch
            {
                NpcArchetype.Guard => 250,
                NpcArchetype.Mercenary => 150,
                NpcArchetype.Courier => 100,
                NpcArchetype.Pirate => -100,
                _ => 0,
            },
            FactionId.GreatArchitectCult => archetype switch
            {
                NpcArchetype.Pilgrim => 250,
                NpcArchetype.Priest => 250,
                NpcArchetype.Colonist => 100,
                NpcArchetype.Smuggler => -80,
                _ => 0,
            },
            FactionId.FreeTradersGuild => archetype switch
            {
                NpcArchetype.Trader => 250,
                NpcArchetype.Courier => 200,
                NpcArchetype.Barkeep => 100,
                NpcArchetype.Smuggler => 80,
                _ => 0,
            },
            FactionId.RustRaiders => archetype switch
            {
                NpcArchetype.Pirate => 250,
                NpcArchetype.Smuggler => 180,
                NpcArchetype.Mercenary => 150,
                NpcArchetype.Guard => -100,
                _ => 0,
            },
            _ => 0,
        };
    }

    private static NpcIdeology PickIdeology(ulong root, ulong seed, FactionId faction)
    {
        IReadOnlyList<NpcIdeology> candidates = NpcCatalog.GetIdeologiesForFaction(faction);
        if (candidates.Count == 0)
        {
            var all = new List<NpcIdeology>(NpcCatalog.IdeologyDefinitions.Count);
            for (int i = 0; i < NpcCatalog.IdeologyDefinitions.Count; i++)
            {
                all.Add(NpcCatalog.IdeologyDefinitions[i].Ideology);
            }

            candidates = all;
        }

        int index = NpcSeeds.Range(
            NpcSeeds.For(root, NpcSeedPurpose.IdeologyPick, seed, (long)faction, 0),
            0,
            candidates.Count);
        return candidates[index];
    }

    private static SettlementKind PickSettlement(ulong root, ulong seed, NpcArchetypeDefinition archetypeDef)
    {
        IReadOnlyList<SettlementKind> options = archetypeDef.PreferredSettlements;
        int index = NpcSeeds.Range(
            NpcSeeds.For(root, NpcSeedPurpose.SettlementPick, seed, (long)archetypeDef.Archetype, 0),
            0,
            options.Count);
        return options[index];
    }

    private static NpcTraits GenerateTraits(
        ulong root,
        ulong seed,
        NpcArchetypeDefinition archetypeDef,
        NpcIdeologyDefinition ideologyDef)
    {
        var values = new int[NpcTraits.Count];
        for (int i = 0; i < NpcTraits.Count; i++)
        {
            var trait = (NpcTrait)i;
            ulong hash = NpcSeeds.For(root, NpcSeedPurpose.TraitVariance, seed, (long)archetypeDef.Archetype, i);
            int value = NpcTraits.NeutralValue + archetypeDef.TraitBias[i] + NpcSeeds.Range(hash, -18, 19);
            value += trait switch
            {
                NpcTrait.Piety => ideologyDef.PietyBias / 3,
                NpcTrait.Discipline => ideologyDef.AuthorityBias / 4,
                NpcTrait.Curiosity => -ideologyDef.TraditionBias / 4,
                NpcTrait.Aggression => ideologyDef.ExpansionBias / 5,
                NpcTrait.Xenophobia => -(ideologyDef.ExpansionBias / 6),
                _ => 0,
            };
            values[i] = Math.Clamp(value, 5, 95);
        }

        return new NpcTraits(values);
    }

    private static NpcMood PickMood(ulong root, ulong seed, NpcArchetypeDefinition archetypeDef, NpcTraits traits)
    {
        ulong hash = NpcSeeds.For(root, NpcSeedPurpose.MoodPick, seed, (long)archetypeDef.Archetype, 0);
        int roll = NpcSeeds.Permille(hash);
        if (traits.Get(NpcTrait.Humor) >= 70 && roll < 350)
        {
            return NpcMood.Cheerful;
        }

        if (traits.Volatility >= 70 && roll < 350)
        {
            return traits.Get(NpcTrait.Aggression) >= 65 ? NpcMood.Angry : NpcMood.Wary;
        }

        if (traits.Get(NpcTrait.Caution) >= 75 && roll < 250)
        {
            return NpcMood.Wary;
        }

        if (traits.Get(NpcTrait.Piety) >= 75 && roll < 250)
        {
            return NpcMood.Awed;
        }

        return archetypeDef.DefaultMood;
    }

    private static int PickAge(ulong root, ulong seed, NpcArchetype archetype)
    {
        ulong hash = NpcSeeds.For(root, NpcSeedPurpose.DetailPick, seed, (long)archetype, 0);
        int baseAge = 20 + NpcSeeds.Range(hash, 0, 42);
        int bonus = archetype switch
        {
            NpcArchetype.Priest => 10,
            NpcArchetype.Scientist => 6,
            NpcArchetype.Barkeep => 5,
            NpcArchetype.Dockworker => 3,
            NpcArchetype.Pirate => -3,
            NpcArchetype.Courier => -4,
            _ => 0,
        };
        return Math.Clamp(baseAge + bonus, 18, 78);
    }

    private static List<string> BuildBeliefs(ulong root, ulong seed, NpcProfile profile)
    {
        int count = NpcCatalog.Beliefs.Count;
        int first = NpcSeeds.Range(NpcSeeds.For(root, NpcSeedPurpose.BeliefPick, seed, 0L, 0), 0, count);
        int offset = 1 + NpcSeeds.Range(NpcSeeds.For(root, NpcSeedPurpose.BeliefPick, seed, 0L, 1), 0, count - 1);
        int second = (first + offset) % count;
        var result = new List<string>(2)
        {
            NpcText.Format(NpcCatalog.Beliefs[first], profile),
            NpcText.Format(NpcCatalog.Beliefs[second], profile),
        };
        return result;
    }

    private static List<string> BuildPreferences(ulong root, ulong seed, NpcProfile profile)
    {
        int count = NpcCatalog.Preferences.Count;
        int first = NpcSeeds.Range(NpcSeeds.For(root, NpcSeedPurpose.PreferencePick, seed, 0L, 0), 0, count);
        int second = NpcSeeds.Range(NpcSeeds.For(root, NpcSeedPurpose.PreferencePick, seed, 0L, 1), 0, count);
        if (second == first)
        {
            second = (second + 1) % count;
        }

        return new List<string>(2)
        {
            NpcText.Format(NpcCatalog.Preferences[first], profile),
            NpcText.Format(NpcCatalog.Preferences[second], profile),
        };
    }

    private static List<string> BuildDislikes(ulong root, ulong seed, NpcProfile profile)
    {
        int count = NpcCatalog.Dislikes.Count;
        int first = NpcSeeds.Range(NpcSeeds.For(root, NpcSeedPurpose.DislikePick, seed, 0L, 0), 0, count);
        int second = NpcSeeds.Range(NpcSeeds.For(root, NpcSeedPurpose.DislikePick, seed, 0L, 1), 0, count);
        if (second == first)
        {
            second = (second + 1) % count;
        }

        return new List<string>(2)
        {
            NpcText.Format(NpcCatalog.Dislikes[first], profile),
            NpcText.Format(NpcCatalog.Dislikes[second], profile),
        };
    }

    private static ulong NonZero(ulong value) => value == 0UL ? 1UL : value;
}
