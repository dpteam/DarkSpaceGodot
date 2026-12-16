using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты генерации NPC: детерминизм, характеры, биографии, реплики, JSON и запрещённые API.</summary>
public sealed class NpcProfileTests
{
    [Fact]
    public void Generate_IsDeterministicFromWorldFactionRaceAndSeed()
    {
        var request = new NpcGenerationRequest
        {
            WorldSeed = 12345UL,
            Faction = FactionId.FreeTradersGuild,
            NpcSeed = 777UL,
            RaceIndex = 3,
            RaceName = "Аркани",
        };

        NpcProfile first = NpcProfileGenerator.Generate(request);
        NpcProfile second = NpcProfileGenerator.Generate(request);
        Assert.Equal(NpcProfileCodec.ToJson(first), NpcProfileCodec.ToJson(second));
        Assert.Equal(first.NpcId, second.NpcId);
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(first.Callsign, second.Callsign);
        Assert.Equal(first.Bio, second.Bio);
        Assert.Equal(first.VoiceSeed, second.VoiceSeed);
        Assert.Equal("Аркани", first.RaceName);
        Assert.Equal(3, first.RaceIndex);
        Assert.True(first.NpcId != 0UL);
        Assert.True(first.VoiceSeed != 0UL);

        // Другой сид NPC / другой мир / другая фракция дают другой профиль.
        NpcProfile otherSeed = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 12345UL,
            Faction = FactionId.FreeTradersGuild,
            NpcSeed = 778UL,
            RaceIndex = 3,
            RaceName = "Аркани",
        });
        Assert.NotEqual(NpcProfileCodec.ToJson(first), NpcProfileCodec.ToJson(otherSeed));
        NpcProfile otherWorld = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 999UL,
            Faction = FactionId.FreeTradersGuild,
            NpcSeed = 777UL,
            RaceIndex = 3,
            RaceName = "Аркани",
        });
        Assert.NotEqual(NpcProfileCodec.ToJson(first), NpcProfileCodec.ToJson(otherWorld));

        // Пустое имя расы генерируется процедурно; отрицательный индекс клампится в 0.
        NpcProfile derivedRace = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 12345UL,
            Faction = FactionId.OrderOfKeepers,
            NpcSeed = 5UL,
            RaceIndex = -4,
        });
        Assert.Equal(0, derivedRace.RaceIndex);
        Assert.False(string.IsNullOrWhiteSpace(derivedRace.RaceName));
        Assert.Equal(
            NpcProfileGenerator.Generate(new NpcGenerationRequest
            {
                WorldSeed = 12345UL,
                Faction = FactionId.OrderOfKeepers,
                NpcSeed = 5UL,
                RaceIndex = -4,
            }).RaceName,
            derivedRace.RaceName);

        Assert.Throws<ArgumentNullException>(() => NpcProfileGenerator.Generate(null!));
    }

    [Fact]
    public void AllArchetypes_HaveFourLinesAndValidProfiles()
    {
        NpcArchetype[] archetypes = Enum.GetValues<NpcArchetype>();
        Assert.Equal(14, archetypes.Length);
        Assert.Equal(archetypes.Length, NpcCatalog.ArchetypeDefinitions.Count);
        Assert.Equal(Enum.GetValues<NpcIdeology>().Length, NpcCatalog.IdeologyDefinitions.Count);
        Assert.Equal(Enum.GetValues<SettlementKind>().Length, NpcCatalog.SettlementDefinitions.Count);
        Assert.Equal(6, Enum.GetValues<FactionId>().Length);

        int index = 0;
        foreach (NpcArchetype archetype in archetypes)
        {
            NpcArchetypeDefinition definition = NpcCatalog.GetArchetype(archetype);
            Assert.Equal(archetype, definition.Archetype);
            Assert.Equal(4, definition.Lines.Count);
            Assert.Equal(NpcTraits.Count, definition.TraitBias.Count);
            Assert.NotEmpty(definition.PreferredSettlements);
            Assert.All(definition.Lines, line => Assert.False(string.IsNullOrWhiteSpace(line)));
            Assert.All(definition.Lines, line => Assert.DoesNotContain("{faction2}", line, StringComparison.Ordinal));

            NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
            {
                WorldSeed = 555UL,
                Faction = FactionId.FreeTradersGuild,
                NpcSeed = (ulong)(1000 + index),
                Archetype = archetype,
                RaceIndex = index,
            });
            Assert.Equal(archetype, profile.Archetype);
            Assert.Equal(definition.Title, profile.Title);
            Assert.False(string.IsNullOrWhiteSpace(profile.Name));
            Assert.InRange(profile.Name.Length, 2, NpcNameGenerator.MaxNameLength);
            Assert.False(string.IsNullOrWhiteSpace(profile.Callsign));
            Assert.Contains("-", profile.Callsign, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(profile.Bio));
            Assert.Contains(profile.Name, profile.Bio, StringComparison.Ordinal);
            Assert.Equal(2, profile.Beliefs.Count);
            Assert.Equal(2, profile.Preferences.Count);
            Assert.Equal(2, profile.Dislikes.Count);
            Assert.Equal(6, profile.Opinions.Count);
            Assert.Equal(Enum.GetValues<FactionId>().Length, profile.Opinions.Select(o => o.Faction).Distinct().Count());
            Assert.InRange(profile.AgeYears, 18, 78);
            Assert.InRange(profile.MoodIntensity, 25, 74);
            Assert.True(Enum.IsDefined(profile.Ideology));
            Assert.True(Enum.IsDefined(profile.Settlement));
            Assert.True(Enum.IsDefined(profile.Mood));
            Assert.True(Enum.IsDefined(profile.Faction));
            Assert.All(profile.Traits.Values, value => Assert.InRange(value, 5, 95));
            Assert.All(profile.Opinions, view =>
            {
                Assert.True(Enum.IsDefined(view.Faction));
                Assert.True(Enum.IsDefined(view.Stance));
                Assert.InRange(view.Intensity, 50, 1000);
                Assert.False(string.IsNullOrWhiteSpace(view.Reason));
            });
            Assert.InRange(profile.Compass.Authority, -100, 100);
            Assert.InRange(profile.Compass.Tradition, -100, 100);
            Assert.InRange(profile.Compass.Piety, -100, 100);
            Assert.InRange(profile.Compass.Expansion, -100, 100);
            Assert.All(profile.Preferences.Concat(profile.Dislikes).Concat(profile.Beliefs),
                text => Assert.DoesNotContain("{", text, StringComparison.Ordinal));

            // Реплики: 2–4 строки, все слоты заполнены, плейсхолдеры подставлены.
            var context = new NpcDialogueContext { PlayerName = "Иван", MaxLines = 4 };
            IReadOnlyList<NpcDialogueLine> lines = NpcDialogueSelector.Select(profile, context);
            Assert.Equal(4, lines.Count);
            Assert.Equal(new[] { 0, 1, 2, 3 }, lines.Select(l => l.Slot).ToArray());
            Assert.All(lines, line =>
            {
                Assert.False(string.IsNullOrWhiteSpace(line.Text));
                Assert.DoesNotContain("{", line.Text, StringComparison.Ordinal);
                Assert.DoesNotContain("}", line.Text, StringComparison.Ordinal);
            });
            Assert.Equal(
                NpcDialogueSelector.Select(profile, context).Select(l => l.Text),
                lines.Select(l => l.Text));

            Assert.Equal(2, NpcDialogueSelector.Select(profile, new NpcDialogueContext { MaxLines = 2 }).Count);
            Assert.Equal(3, NpcDialogueSelector.Select(profile, new NpcDialogueContext { MaxLines = 3 }).Count);
            Assert.Equal(4, NpcDialogueSelector.Select(profile, new NpcDialogueContext { MaxLines = 99 }).Count);
            Assert.Equal(2, NpcDialogueSelector.Select(profile, new NpcDialogueContext { MaxLines = -5 }).Count);

            index++;
        }
    }

    [Fact]
    public void GenerateBatch_ProducesUniqueDeterministicProfiles()
    {
        var request = new NpcGenerationRequest
        {
            WorldSeed = 8080UL,
            Faction = FactionId.GreatArchitectCult,
            NpcSeed = 42UL,
            RaceIndex = 2,
        };
        List<NpcProfile> first = NpcProfileGenerator.GenerateBatch(request, 12);
        List<NpcProfile> second = NpcProfileGenerator.GenerateBatch(request, 12);
        Assert.Equal(12, first.Count);
        Assert.Equal(12, first.Select(p => p.NpcId).Distinct().Count());
        Assert.Equal(
            first.Select(p => NpcProfileCodec.ToJson(p)).ToArray(),
            second.Select(p => NpcProfileCodec.ToJson(p)).ToArray());
        Assert.All(first, p => Assert.Equal(FactionId.GreatArchitectCult, p.Faction));
        Assert.Contains(first, p => p.Ideology is NpcIdeology.ArchitectOrthodox or NpcIdeology.ArchitectReformist);

        Assert.Single(NpcProfileGenerator.GenerateBatch(request, 0));
        Assert.Equal(256, NpcProfileGenerator.GenerateBatch(request, 999).Count);
        Assert.Throws<ArgumentNullException>(() => NpcProfileGenerator.GenerateBatch(null!, 3));
    }

    [Fact]
    public void ArchetypeSelection_IsWeightedByFactionAndDeterministic()
    {
        var counts = new Dictionary<NpcArchetype, int>();
        var firstRun = new List<NpcArchetype>();
        var secondRun = new List<NpcArchetype>();
        for (int i = 0; i < 200; i++)
        {
            NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
            {
                WorldSeed = 31337UL,
                Faction = FactionId.RustRaiders,
                NpcSeed = (ulong)(i + 1),
            });
            firstRun.Add(profile.Archetype);
            counts[profile.Archetype] = counts.TryGetValue(profile.Archetype, out int count) ? count + 1 : 1;
        }

        for (int i = 0; i < 200; i++)
        {
            secondRun.Add(NpcProfileGenerator.Generate(new NpcGenerationRequest
            {
                WorldSeed = 31337UL,
                Faction = FactionId.RustRaiders,
                NpcSeed = (ulong)(i + 1),
            }).Archetype);
        }

        Assert.Equal(firstRun, secondRun);
        int pirateLike = counts.GetValueOrDefault(NpcArchetype.Pirate)
            + counts.GetValueOrDefault(NpcArchetype.Smuggler)
            + counts.GetValueOrDefault(NpcArchetype.Mercenary);
        Assert.True(pirateLike >= 60, $"Ожидалось ≥60 «пиратских» архетипов из 200, получено {pirateLike}.");
        Assert.Equal(0, counts.GetValueOrDefault(NpcArchetype.Guard));
        Assert.All(firstRun, a => Assert.NotEqual(NpcArchetype.Guard, a));

        // У Ордена Хранителей чаще встречается охрана/проповедники.
        int keepersGuard = 0;
        int keepersPirate = 0;
        for (int i = 0; i < 200; i++)
        {
            NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
            {
                WorldSeed = 31337UL,
                Faction = FactionId.OrderOfKeepers,
                NpcSeed = (ulong)(i + 1),
            });
            if (profile.Archetype == NpcArchetype.Guard)
            {
                keepersGuard++;
            }

            if (profile.Archetype == NpcArchetype.Pirate)
            {
                keepersPirate++;
            }
        }

        Assert.True(keepersGuard >= 25, $"Ожидалось ≥25 охранников у Ордена, получено {keepersGuard}.");
        Assert.True(keepersGuard > keepersPirate * 3);
    }

    [Fact]
    public void NameGenerator_IsDeterministicAndBounded()
    {
        for (int i = 0; i < 50; i++)
        {
            string name = NpcNameGenerator.GenerateName(9001UL, (ulong)i, FactionId.VoidSyndicate, SettlementKind.Megacity);
            Assert.Equal(name, NpcNameGenerator.GenerateName(9001UL, (ulong)i, FactionId.VoidSyndicate, SettlementKind.Megacity));
            Assert.InRange(name.Length, 2, NpcNameGenerator.MaxNameLength);
            Assert.False(string.IsNullOrWhiteSpace(name));
        }

        string callsign = NpcNameGenerator.GenerateCallsign(9001UL, 11UL, FactionId.EmpireOfDawn);
        Assert.Equal(callsign, NpcNameGenerator.GenerateCallsign(9001UL, 11UL, FactionId.EmpireOfDawn));
        Assert.Matches("^[А-Яа-яЁё]+-[0-9]{2}$", callsign);

        string race = NpcNameGenerator.GenerateRaceName(9001UL, 4);
        Assert.Equal(race, NpcNameGenerator.GenerateRaceName(9001UL, 4));
        Assert.EndsWith("и", race, StringComparison.Ordinal);
        Assert.InRange(race.Length, 3, NpcNameGenerator.MaxNameLength);
    }

    [Fact]
    public void Traits_ClampDerivedScoresAndRoundTrip()
    {
        var neutral = new NpcTraits();
        Assert.All(neutral.Values, value => Assert.Equal(50, value));
        Assert.Equal(NpcTrait.Aggression, neutral.Dominant);
        Assert.Equal(NpcTrait.Curiosity, neutral.Secondary);
        Assert.Equal(NpcTrait.Aggression, neutral.Weakest);
        Assert.Equal(50, neutral.Volatility);
        Assert.Equal(50, neutral.Sociability);
        Assert.Equal(50, neutral.Devotion);
        Assert.Equal(50, neutral.Pragmatism);
        Assert.Equal(50, neutral.Boldness);
        Assert.Equal("вспыльчивый, любопытный, жадный", neutral.Describe());

        neutral[NpcTrait.Humor] = 250;
        Assert.Equal(100, neutral.Get(NpcTrait.Humor));
        neutral[NpcTrait.Humor] = -50;
        Assert.Equal(0, neutral.Get(NpcTrait.Humor));
        neutral.Set(NpcTrait.Humor, 90);
        neutral.Set(NpcTrait.Piety, 10);
        Assert.Equal(NpcTrait.Humor, neutral.Dominant);
        Assert.Equal(NpcTrait.Aggression, neutral.Secondary);
        Assert.Equal(NpcTrait.Piety, neutral.Weakest);
        Assert.Equal(50, neutral.Volatility); // (50 + 50 + (100−50)) / 3
        Assert.Equal(60, neutral.Sociability); // (90 + 50 + 50 + 50) / 4
        Assert.Equal(36, neutral.Devotion); // (10 + 50 + 50) / 3
        Assert.Equal(63, neutral.Pragmatism); // (50 + 90 + 50) / 3
        Assert.True(neutral.Pragmatism > neutral.Devotion);
        Assert.Throws<ArgumentOutOfRangeException>(() => neutral.Get((NpcTrait)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => neutral.Set((NpcTrait)(-1), 10));

        var fromList = new NpcTraits(new[] { 10, 20, 30 });
        Assert.Equal(10, fromList.Get(NpcTrait.Aggression));
        Assert.Equal(20, fromList.Get(NpcTrait.Curiosity));
        Assert.Equal(30, fromList.Get(NpcTrait.Greed));
        Assert.Equal(50, fromList.Get(NpcTrait.Xenophobia));

        NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 21UL,
            Faction = FactionId.EmpireOfDawn,
            NpcSeed = 3UL,
        });
        profile.Traits = neutral.Clone();
        NpcProfile restored = NpcProfileCodec.FromJson(NpcProfileCodec.ToJson(profile));
        Assert.Equal(neutral.Values, restored.Traits.Values);
        Assert.Equal("амбициозный", NpcTraits.DescribeTrait(NpcTrait.Ambition));
    }

    [Fact]
    public void ProfileJson_RoundTripAndIndependence()
    {
        NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 123UL,
            Faction = FactionId.GreatArchitectCult,
            NpcSeed = 456UL,
            Archetype = NpcArchetype.Priest,
            Settlement = SettlementKind.Dome,
            RaceIndex = 6,
            RaceName = "Доминанты",
        });
        string json = NpcProfileCodec.ToJson(profile);
        NpcProfile restored = NpcProfileCodec.FromJson(json);
        Assert.Equal(json, NpcProfileCodec.ToJson(restored));
        Assert.Equal(profile.Name, restored.Name);
        Assert.Equal(profile.Callsign, restored.Callsign);
        Assert.Equal(profile.Title, restored.Title);
        Assert.Equal(profile.Archetype, restored.Archetype);
        Assert.Equal(profile.Faction, restored.Faction);
        Assert.Equal(profile.Ideology, restored.Ideology);
        Assert.Equal(profile.Mood, restored.Mood);
        Assert.Equal(profile.MoodIntensity, restored.MoodIntensity);
        Assert.Equal(profile.Bio, restored.Bio);
        Assert.Equal(profile.Beliefs, restored.Beliefs);
        Assert.Equal(profile.Preferences, restored.Preferences);
        Assert.Equal(profile.Dislikes, restored.Dislikes);
        Assert.Equal(profile.Compass.Authority, restored.Compass.Authority);
        Assert.Equal(profile.Compass.Tradition, restored.Compass.Tradition);
        Assert.Equal(profile.Compass.Piety, restored.Compass.Piety);
        Assert.Equal(profile.Compass.Expansion, restored.Compass.Expansion);
        Assert.Equal(profile.Opinions.Count, restored.Opinions.Count);
        for (int i = 0; i < profile.Opinions.Count; i++)
        {
            Assert.Equal(profile.Opinions[i].Faction, restored.Opinions[i].Faction);
            Assert.Equal(profile.Opinions[i].Stance, restored.Opinions[i].Stance);
            Assert.Equal(profile.Opinions[i].Intensity, restored.Opinions[i].Intensity);
            Assert.Equal(profile.Opinions[i].Reason, restored.Opinions[i].Reason);
        }

        // Копия независима от оригинала.
        profile.Beliefs.Clear();
        profile.Opinions.Clear();
        profile.Traits[NpcTrait.Humor] = 1;
        Assert.NotEmpty(restored.Beliefs);
        Assert.Equal(6, restored.Opinions.Count);
        Assert.NotEqual(1, restored.Traits.Get(NpcTrait.Humor));

        // Набор профилей: уникальность идентификаторов и лимит.
        var state = new NpcProfileSaveState();
        state.Profiles.Add(restored.Clone());
        state.Profiles.Add(restored.Clone());
        state.Profiles.Add(null!);
        state.Normalize();
        Assert.Single(state.Profiles);
        string stateJson = NpcProfileSaveState.ToJson(state);
        Assert.True(NpcProfileSaveState.TryFromJson(stateJson, out NpcProfileSaveState? parsed));
        Assert.NotNull(parsed);
        Assert.Single(parsed!.Profiles);
        Assert.Equal(stateJson, NpcProfileSaveState.ToJson(parsed));
        Assert.True(NpcProfileCodec.TryFromJson(json, out NpcProfile? single));
        Assert.NotNull(single);

        // JSON одного профиля не принимается как несколько профилей и наоборот.
        var empty = new NpcProfileSaveState();
        Assert.False(NpcProfileCodec.TryFromJson(NpcProfileSaveState.ToJson(empty), out NpcProfile? _));
        Assert.Throws<InvalidDataException>(() => NpcProfileCodec.FromJson(NpcProfileSaveState.ToJson(empty)));
        Assert.Throws<InvalidDataException>(() => NpcProfileCodec.FromJson(string.Empty));
    }

    [Fact]
    public void ProfileJson_NormalizesTamperedAndBrokenData()
    {
        NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 77UL,
            Faction = FactionId.EmpireOfDawn,
            NpcSeed = 9UL,
        });
        var state = new NpcProfileSaveState();
        state.Profiles.Add(profile);

        NpcProfile tampered = profile.Clone();
        tampered.NpcId = 999999UL;
        tampered.Seed = 999999UL;
        tampered.Archetype = (NpcArchetype)99;
        tampered.Faction = (FactionId)77;
        tampered.Settlement = (SettlementKind)88;
        tampered.Ideology = (NpcIdeology)66;
        tampered.Mood = (NpcMood)55;
        tampered.AgeYears = 9999;
        tampered.MoodIntensity = 5000;
        tampered.RaceIndex = -10;
        tampered.Name = new string('n', 200);
        tampered.Callsign = string.Empty;
        tampered.Title = null!;
        tampered.RaceName = "";
        tampered.Bio = new string('b', 1000);
        tampered.Traits = new NpcTraits { Values = new[] { 999, -50, 70 } };
        tampered.Compass.Authority = 999;
        tampered.Compass.Piety = -999;
        tampered.Beliefs = new List<string> { "1", "2", "3", "4", "1", "  ", null! };
        tampered.Preferences = null!;
        tampered.Dislikes = new List<string>();
        tampered.Opinions = new List<NpcPoliticalView>
        {
            new()
            {
                Faction = (FactionId)77,
                Stance = (PoliticalStanceKind)99,
                Intensity = 5000,
                Reason = new string('r', 200),
            },
        };
        tampered.Opinions.Add(tampered.Opinions[0].Clone());
        state.Profiles.Add(tampered);

        string json = NpcProfileSaveState.ToJson(state);
        NpcProfileSaveState normalized = NpcProfileSaveState.FromJson(json);
        Assert.Equal(2, normalized.Profiles.Count);

        NpcProfile fixedProfile = normalized.Profiles.Single(p => p.NpcId == tampered.NpcId);
        Assert.Equal(NpcArchetype.Dockworker, fixedProfile.Archetype);
        Assert.Equal(FactionId.FreeTradersGuild, fixedProfile.Faction);
        Assert.Equal(SettlementKind.OrbitalStation, fixedProfile.Settlement);
        Assert.Equal(NpcIdeology.SecularPragmatist, fixedProfile.Ideology);
        Assert.Equal(NpcMood.Calm, fixedProfile.Mood);
        Assert.Equal(400, fixedProfile.AgeYears);
        Assert.Equal(100, fixedProfile.MoodIntensity);
        Assert.Equal(0, fixedProfile.RaceIndex);
        Assert.Equal(48, fixedProfile.Name.Length);
        Assert.Equal("Борт", fixedProfile.Callsign);
        Assert.Equal("житель", fixedProfile.Title);
        Assert.Equal("неизвестная раса", fixedProfile.RaceName);
        Assert.Equal(400, fixedProfile.Bio.Length);
        Assert.Equal(100, fixedProfile.Traits.Get(NpcTrait.Aggression));
        Assert.Equal(0, fixedProfile.Traits.Get(NpcTrait.Curiosity));
        Assert.Equal(70, fixedProfile.Traits.Get(NpcTrait.Greed));
        Assert.Equal(50, fixedProfile.Traits.Get(NpcTrait.Piety));
        Assert.InRange(fixedProfile.Compass.Authority, -100, 100);
        Assert.Equal(100, fixedProfile.Compass.Authority);
        Assert.Equal(-100, fixedProfile.Compass.Piety);
        Assert.Equal(3, fixedProfile.Beliefs.Count);
        Assert.Equal(new[] { "1", "2", "3" }, fixedProfile.Beliefs.ToArray());
        Assert.Empty(fixedProfile.Preferences);
        Assert.Empty(fixedProfile.Dislikes);
        Assert.Single(fixedProfile.Opinions);
        NpcPoliticalView normalizedOpinion = fixedProfile.Opinions[0];
        Assert.Equal(FactionId.FreeTradersGuild, normalizedOpinion.Faction);
        Assert.Equal(PoliticalStanceKind.Neutral, normalizedOpinion.Stance);
        Assert.Equal(1000, normalizedOpinion.Intensity);
        Assert.Equal(96, normalizedOpinion.Reason.Length);

        // Пустой/отсутствующий массив traits заполняется нейтральными 50.
        string noTraits = json.Replace("\"traits\": {", "\"traits\": null, \"unusedTraits\": {", StringComparison.Ordinal);
        Assert.True(NpcProfileSaveState.TryFromJson(noTraits, out NpcProfileSaveState? withoutTraits));
        Assert.NotNull(withoutTraits);
        Assert.All(withoutTraits!.Profiles, p => Assert.All(p.Traits.Values, v => Assert.Equal(50, v)));
    }

    [Fact]
    public void ProfileJson_BrokenInputAndVersions()
    {
        Assert.Throws<ArgumentNullException>(() => NpcProfileCodec.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => NpcProfileSaveState.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => NpcProfileSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => NpcProfileSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => NpcProfileSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => NpcProfileSaveState.FromJson("{broken"));
        Assert.Throws<InvalidDataException>(() => NpcProfileSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => NpcProfileSaveState.FromJson("[]"));

        var state = new NpcProfileSaveState();
        state.Profiles.Add(NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 1UL,
            Faction = FactionId.VoidSyndicate,
            NpcSeed = 2UL,
        }));
        string valid = NpcProfileSaveState.ToJson(state);
        string wrongVersion = valid.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.NotEqual(valid, wrongVersion);
        Assert.Throws<InvalidDataException>(() => NpcProfileSaveState.FromJson(wrongVersion));

        Assert.False(NpcProfileSaveState.TryFromJson(null, out NpcProfileSaveState? _));
        Assert.False(NpcProfileSaveState.TryFromJson("{broken", out NpcProfileSaveState? _));
        Assert.False(NpcProfileSaveState.TryFromJson(wrongVersion, out NpcProfileSaveState? _));
        Assert.False(NpcProfileCodec.TryFromJson(null, out NpcProfile? _));
    }

    [Fact]
    public void NpcText_FormatsPlaceholdersAndNames()
    {
        NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 5UL,
            Faction = FactionId.GreatArchitectCult,
            NpcSeed = 6UL,
            Settlement = SettlementKind.Dome,
            Archetype = NpcArchetype.Priest,
        });
        profile.Traits[NpcTrait.Piety] = 80;
        string text = NpcText.Format("{player} идёт в {settlement} к {faction} ради {deity} ({name})", profile, "Иван");
        Assert.Contains("Иван", text, StringComparison.Ordinal);
        Assert.Contains("Купол", text, StringComparison.Ordinal);
        Assert.Contains("Приход Великого Архитектора", text, StringComparison.Ordinal);
        Assert.Contains("Великий Архитектор", text, StringComparison.Ordinal);
        Assert.Contains(profile.Name, text, StringComparison.Ordinal);
        Assert.DoesNotContain("{", text, StringComparison.Ordinal);
        Assert.Equal("пилот", NpcText.Format("{player}", profile, null));
        Assert.Equal("пилот", NpcText.Format("{player}", profile, "   "));
        Assert.Equal(string.Empty, NpcText.Format(string.Empty, profile));
        Assert.Contains("пустота", NpcText.Format("{deity}", profile.WithLowPietyForTest()), StringComparison.Ordinal);
        for (int i = 0; i < NpcCatalog.SettlementDefinitions.Count; i++)
        {
            Assert.False(string.IsNullOrWhiteSpace(NpcText.SettlementName((SettlementKind)i)));
        }

        foreach (FactionId faction in Enum.GetValues<FactionId>())
        {
            Assert.False(string.IsNullOrWhiteSpace(NpcText.FactionName(faction)));
        }
    }

    [Fact]
    public void CoreNpcSources_DoNotUseSystemClockRandomGuidOrStringHash()
    {
        string? root = Phase2TestKit.FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string npcDirectory = Path.Combine(root!, "src", "Core", "Npc");
        Assert.True(Directory.Exists(npcDirectory), "Не найдена папка src/Core/Npc.");
        string[] files = Directory.GetFiles(npcDirectory, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }
}

/// <summary>Тестовые расширения, не входящие в продакшн-API.</summary>
internal static class NpcTestExtensions
{
    /// <summary>Возвращает копию профиля с низкой набожностью для проверки плейсхолдера {deity}.</summary>
    internal static NpcProfile WithLowPietyForTest(this NpcProfile profile)
    {
        NpcProfile copy = profile.Clone();
        copy.Traits[NpcTrait.Piety] = 10;
        return copy;
    }
}
