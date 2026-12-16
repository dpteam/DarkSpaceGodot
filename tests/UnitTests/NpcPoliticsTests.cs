using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты политики NPC: компас, взгляды на фракции, реакции и детерминированные реплики.</summary>
public sealed class NpcPoliticsTests
{
    private static NpcProfile Profile(NpcArchetype archetype = NpcArchetype.Dockworker, FactionId faction = FactionId.FreeTradersGuild, ulong seed = 10UL)
        => NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = 4242UL,
            Faction = faction,
            NpcSeed = seed,
            Archetype = archetype,
        });

    private static NpcTraits FlatTraits(int value = 50)
    {
        var values = new int[NpcTraits.Count];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = value;
        }

        return new NpcTraits(values);
    }

    [Fact]
    public void Compass_MapsTraitsAndIdeologyToAxes()
    {
        NpcPoliticalCompass keeper = NpcPoliticsModel.BuildCompass(FlatTraits(), NpcIdeology.KeeperOrthodox);
        Assert.Equal(70, keeper.Authority);
        Assert.Equal(60, keeper.Tradition);
        Assert.Equal(40, keeper.Piety);
        Assert.Equal(0, keeper.Expansion);

        NpcPoliticalCompass anarchist = NpcPoliticsModel.BuildCompass(FlatTraits(), NpcIdeology.FreeClanAnarchist);
        Assert.Equal(-90, anarchist.Authority);
        Assert.Equal(-30, anarchist.Tradition);
        Assert.Equal(-20, anarchist.Piety);
        Assert.Equal(10, anarchist.Expansion);

        // Экстремальные черты клампятся в −100…+100.
        var high = new NpcTraits();
        high[NpcTrait.Discipline] = 100;
        high[NpcTrait.Ambition] = 100;
        high[NpcTrait.Aggression] = 100;
        high[NpcTrait.Piety] = 100;
        NpcPoliticalCompass imperial = NpcPoliticsModel.BuildCompass(high, NpcIdeology.ImperialExpansionist);
        Assert.Equal(100, imperial.Authority);
        Assert.Equal(100, imperial.Expansion);
        Assert.Equal(40, imperial.Piety); // 100 − 50 + смещение идеологии (−10)
        Assert.InRange(imperial.Tradition, -100, 100);
        Assert.Contains("порядок", imperial.Describe(), StringComparison.Ordinal);
        Assert.Equal("порядок", NpcPoliticalCompass.DescribeAxis(50, "порядок", "свобода"));
        Assert.Equal("свобода", NpcPoliticalCompass.DescribeAxis(-50, "порядок", "свобода"));
        Assert.Equal("центр", NpcPoliticalCompass.DescribeAxis(10, "порядок", "свобода"));

        var compass = new NpcPoliticalCompass(999, -999, 0, 150);
        compass.Normalize();
        Assert.Equal(100, compass.Authority);
        Assert.Equal(-100, compass.Tradition);
        Assert.Equal(0, compass.Piety);
        Assert.Equal(100, compass.Expansion);
        NpcPoliticalCompass copy = compass.Clone();
        copy.Authority = 5;
        Assert.Equal(100, compass.Authority);

        Assert.Throws<ArgumentNullException>(() => NpcPoliticsModel.BuildCompass(null!, NpcIdeology.KeeperOrthodox));
    }

    [Fact]
    public void Stance_ThresholdsAndRoundTrip()
    {
        Assert.Equal(PoliticalStanceKind.Allied, NpcPoliticsModel.StanceFromScore(600, 0));
        Assert.Equal(PoliticalStanceKind.Trade, NpcPoliticsModel.StanceFromScore(599, 0));
        Assert.Equal(PoliticalStanceKind.Trade, NpcPoliticsModel.StanceFromScore(200, 0));
        Assert.Equal(PoliticalStanceKind.Neutral, NpcPoliticsModel.StanceFromScore(199, 0));
        Assert.Equal(PoliticalStanceKind.Neutral, NpcPoliticsModel.StanceFromScore(-199, 0));
        Assert.Equal(PoliticalStanceKind.Cold, NpcPoliticsModel.StanceFromScore(-200, 0));
        Assert.Equal(PoliticalStanceKind.Cold, NpcPoliticsModel.StanceFromScore(-599, 0));
        Assert.Equal(PoliticalStanceKind.Hostile, NpcPoliticsModel.StanceFromScore(-600, 0));
        Assert.Equal(PoliticalStanceKind.Hostile, NpcPoliticsModel.StanceFromScore(-1000, 0));
        Assert.Equal(PoliticalStanceKind.Fear, NpcPoliticsModel.StanceFromScore(0, 600));
        Assert.Equal(PoliticalStanceKind.Fear, NpcPoliticsModel.StanceFromScore(-300, 900));
        Assert.Equal(PoliticalStanceKind.Neutral, NpcPoliticsModel.StanceFromScore(0, 599));
        Assert.Equal(PoliticalStanceKind.Allied, NpcPoliticsModel.StanceFromScore(700, 900));

        foreach (PoliticalStanceKind stance in Enum.GetValues<PoliticalStanceKind>())
        {
            int score = NpcPoliticsModel.ScoreFromStance(stance);
            Assert.False(string.IsNullOrWhiteSpace(NpcPoliticsModel.DescribeStance(stance)));
            Assert.False(string.IsNullOrWhiteSpace(NpcPoliticsModel.StanceTone(stance).ToString()));
            if (stance != PoliticalStanceKind.Fear)
            {
                Assert.Equal(stance, NpcPoliticsModel.StanceFromScore(score, 0));
            }
        }

        Assert.Equal(800, NpcPoliticsModel.ScoreFromStance(PoliticalStanceKind.Allied));
        Assert.Equal(0, NpcPoliticsModel.ScoreFromStance(PoliticalStanceKind.Neutral));
    }

    [Fact]
    public void Opinions_CoverAllFactionsAndMatchIdeology()
    {
        ulong root = NpcSeeds.Root(4242UL);
        List<NpcPoliticalView> views = NpcPoliticsModel.BuildOpinions(
            NpcIdeology.KeeperOrthodox,
            FactionId.OrderOfKeepers,
            FlatTraits(),
            root,
            99UL);
        Assert.Equal(6, views.Count);
        Assert.Equal(Enumerable.Range(0, 6).Select(i => (FactionId)i).ToArray(), views.Select(v => v.Faction).ToArray());
        Assert.All(views, view =>
        {
            Assert.True(Enum.IsDefined(view.Faction));
            Assert.True(Enum.IsDefined(view.Stance));
            Assert.InRange(view.Intensity, 50, 1000);
            Assert.False(string.IsNullOrWhiteSpace(view.Reason));
        });

        Assert.Equal(PoliticalStanceKind.Allied, views[0].Stance);
        Assert.Equal(1000, views[0].Intensity);
        Assert.Equal(PoliticalStanceKind.Cold, views[1].Stance);
        Assert.Equal(PoliticalStanceKind.Hostile, views[5].Stance);
        Assert.Equal(PoliticalStanceKind.Neutral, views[4].Stance);
        Assert.Contains(views, v => v.Stance is PoliticalStanceKind.Neutral or PoliticalStanceKind.Trade);

        // Детерминизм: тот же вход — те же взгляды.
        List<NpcPoliticalView> again = NpcPoliticsModel.BuildOpinions(
            NpcIdeology.KeeperOrthodox,
            FactionId.OrderOfKeepers,
            FlatTraits(),
            root,
            99UL);
        for (int i = 0; i < views.Count; i++)
        {
            Assert.Equal(views[i].Faction, again[i].Faction);
            Assert.Equal(views[i].Stance, again[i].Stance);
            Assert.Equal(views[i].Intensity, again[i].Intensity);
            Assert.Equal(views[i].Reason, again[i].Reason);
        }

        // Страх перебивает нейтралитет у осторожного ксенофоба по отношению к пиратам.
        var timid = FlatTraits();
        timid[NpcTrait.Caution] = 95;
        timid[NpcTrait.Xenophobia] = 90;
        List<NpcPoliticalView> timidViews = NpcPoliticsModel.BuildOpinions(
            NpcIdeology.SecularPragmatist,
            FactionId.FreeTradersGuild,
            timid,
            root,
            5UL);
        Assert.Contains(timidViews, v => v.Stance == PoliticalStanceKind.Fear);
        PoliticalStanceKind homeStance = timidViews.Single(v => v.Faction == FactionId.FreeTradersGuild).Stance;
        Assert.True(homeStance is PoliticalStanceKind.Trade or PoliticalStanceKind.Allied, $"Домашняя стойка: {homeStance}.");

        Assert.Throws<ArgumentNullException>(() => NpcPoliticsModel.BuildOpinions(
            NpcIdeology.KeeperOrthodox,
            FactionId.OrderOfKeepers,
            null!,
            root,
            1UL));
    }

    [Fact]
    public void GeneratedProfiles_HaveIdeologyFromFactionAndAlliedHomeOpinion()
    {
        foreach (FactionId faction in Enum.GetValues<FactionId>())
        {
            NpcProfile profile = Profile(faction: faction, seed: 31UL);
            IReadOnlyList<NpcIdeology> expected = NpcCatalog.GetIdeologiesForFaction(faction);
            Assert.NotEmpty(expected);
            Assert.Contains(profile.Ideology, expected);

            NpcPoliticalView? home = profile.FindOpinion(faction);
            Assert.NotNull(home);
            Assert.Equal(PoliticalStanceKind.Allied, home!.Stance);
            Assert.Equal(6, profile.Opinions.Count);
            Assert.False(string.IsNullOrWhiteSpace(profile.Compass.Describe()));

            NpcProfile same = Profile(faction: faction, seed: 31UL);
            Assert.Equal(
                profile.Opinions.Select(v => $"{v.Faction}:{v.Stance}:{v.Intensity}:{v.Reason}"),
                same.Opinions.Select(v => $"{v.Faction}:{v.Stance}:{v.Intensity}:{v.Reason}"));
        }

        // Светская идеология не привязана к фракции и доступна как запасной вариант.
        Assert.Null(NpcCatalog.GetIdeology(NpcIdeology.SecularPragmatist).Affinity);
        foreach (NpcIdeology ideology in Enum.GetValues<NpcIdeology>())
        {
            NpcIdeologyDefinition def = NpcCatalog.GetIdeology(ideology);
            Assert.Equal(6, def.FactionStances.Count);
            Assert.False(string.IsNullOrWhiteSpace(def.Creed));
            Assert.False(string.IsNullOrWhiteSpace(def.Name));
            Assert.All(def.FactionStances, score => Assert.InRange(score, -1000, 1000));
        }
    }

    [Fact]
    public void Reactions_RespondToStandingWantedWeaponsAndEvents()
    {
        NpcProfile dockworker = Profile(NpcArchetype.Dockworker);
        NpcProfile trader = Profile(NpcArchetype.Trader);
        dockworker.Traits = FlatTraits();
        trader.Traits = FlatTraits();

        NpcReaction neutral = NpcReactionRules.Resolve(dockworker, new NpcSituation());
        Assert.Equal(NpcReactionKind.Greeting, neutral.Kind);
        Assert.Equal(50, neutral.Intensity);
        Assert.Equal(NpcReactionRules.ToneFor(neutral.Kind, dockworker.Mood), neutral.Tone);

        NpcReaction business = NpcReactionRules.Resolve(trader, new NpcSituation());
        Assert.Equal(NpcReactionKind.Businesslike, business.Kind);

        // Высокая репутация и хорошее отношение рас → Friendly.
        NpcReaction warm = NpcReactionRules.Resolve(dockworker, new NpcSituation
        {
            PlayerStanding = 1000,
            RaceRelation = 1000,
        });
        Assert.Equal(NpcReactionKind.Friendly, warm.Kind);
        Assert.True(warm.Intensity >= 100);

        // Розыск: трусливый боится, агрессивный готов драться.
        NpcProfile timid = Profile(NpcArchetype.Dockworker);
        timid.Traits = FlatTraits();
        timid.Traits[NpcTrait.Aggression] = 20;
        Assert.Equal(NpcReactionKind.Fearful, NpcReactionRules.Resolve(timid, new NpcSituation { PlayerWantedLevel = 3 }).Kind);

        NpcProfile tough = Profile(NpcArchetype.Mercenary);
        tough.Traits = FlatTraits();
        tough.Traits[NpcTrait.Aggression] = 80;
        NpcReaction hostileWanted = NpcReactionRules.Resolve(tough, new NpcSituation { PlayerWantedLevel = 3 });
        Assert.Equal(NpcReactionKind.Hostile, hostileWanted.Kind);
        Assert.Equal(900, hostileWanted.Intensity);

        // Оружие в руках.
        Assert.Equal(
            NpcReactionKind.Fearful,
            NpcReactionRules.Resolve(timid, new NpcSituation { WeaponDrawn = true }).Kind);
        Assert.Equal(
            NpcReactionKind.Hostile,
            NpcReactionRules.Resolve(tough, new NpcSituation { WeaponDrawn = true }).Kind);

        // События.
        Assert.Equal(NpcReactionKind.Grieving, NpcReactionRules.Resolve(dockworker, new NpcSituation { Event = NpcEventKind.Disaster }).Kind);
        Assert.Equal(NpcReactionKind.Friendly, NpcReactionRules.Resolve(dockworker, new NpcSituation { Event = NpcEventKind.Festival }).Kind);
        Assert.Equal(NpcReactionKind.Wary, NpcReactionRules.Resolve(dockworker, new NpcSituation { Event = NpcEventKind.Blockade }).Kind);
        Assert.Equal(NpcReactionKind.Suspicious, NpcReactionRules.Resolve(dockworker, new NpcSituation { Event = NpcEventKind.Crime }).Kind);
        Assert.Equal(NpcReactionKind.Friendly, NpcReactionRules.Resolve(dockworker, new NpcSituation { Event = NpcEventKind.PlayerHelped }).Kind);
        Assert.Equal(NpcReactionKind.Suspicious, NpcReactionRules.Resolve(dockworker, new NpcSituation { Event = NpcEventKind.PlayerCheated }).Kind);
        Assert.Equal(NpcReactionKind.Friendly, NpcReactionRules.Resolve(dockworker, new NpcSituation { Event = NpcEventKind.PlayerFactionHero }).Kind);
        dockworker.Traits[NpcTrait.Loyalty] = 70;
        Assert.Equal(NpcReactionKind.Awed, NpcReactionRules.Resolve(dockworker, new NpcSituation { Event = NpcEventKind.PlayerFactionHero }).Kind);
        dockworker.Traits[NpcTrait.Loyalty] = 50;

        // Характер меняет реакцию на обман и блокаду.
        NpcProfile toughTrader = Profile(NpcArchetype.Trader);
        toughTrader.Traits = FlatTraits();
        toughTrader.Traits[NpcTrait.Aggression] = 75;
        Assert.Equal(NpcReactionKind.Hostile, NpcReactionRules.Resolve(toughTrader, new NpcSituation { Event = NpcEventKind.PlayerCheated }).Kind);

        NpcProfile undisciplined = Profile(NpcArchetype.Dockworker);
        undisciplined.Traits = FlatTraits();
        undisciplined.Traits[NpcTrait.Discipline] = 20;
        Assert.Equal(NpcReactionKind.Suspicious, NpcReactionRules.Resolve(undisciplined, new NpcSituation { Event = NpcEventKind.Blockade }).Kind);

        NpcProfile disloyal = Profile(NpcArchetype.Dockworker);
        disloyal.Traits = FlatTraits();
        disloyal.Traits[NpcTrait.Loyalty] = 20;
        Assert.Equal(NpcReactionKind.Friendly, NpcReactionRules.Resolve(disloyal, new NpcSituation { Event = NpcEventKind.PlayerFactionHero }).Kind);

        // Неприязнь: ксенофоб с плохой репутацией враждебен; трусливый — боится.
        NpcProfile xenophobe = Profile(NpcArchetype.Dockworker);
        xenophobe.Traits = FlatTraits();
        xenophobe.Traits[NpcTrait.Xenophobia] = 90;
        xenophobe.Mood = NpcMood.Calm;
        NpcReaction hostile = NpcReactionRules.Resolve(xenophobe, new NpcSituation { PlayerStanding = -1000, RaceRelation = -1000 });
        Assert.Equal(NpcReactionKind.Hostile, hostile.Kind);
        xenophobe.Mood = NpcMood.Afraid;
        Assert.Equal(NpcReactionKind.Fearful, NpcReactionRules.Resolve(xenophobe, new NpcSituation { PlayerStanding = -1000, RaceRelation = -1000 }).Kind);

        NpcReaction first = NpcReactionRules.Resolve(tough, new NpcSituation { PlayerStanding = 400, Event = NpcEventKind.PlayerHelped });
        NpcReaction second = NpcReactionRules.Resolve(tough, new NpcSituation { PlayerStanding = 400, Event = NpcEventKind.PlayerHelped });
        Assert.Equal(first.Kind, second.Kind);
        Assert.Equal(first.Intensity, second.Intensity);
        Assert.Equal(first.Tone, second.Tone);
        Assert.Equal(first.Reason, second.Reason);

        Assert.Throws<ArgumentNullException>(() => NpcReactionRules.Resolve(null!, new NpcSituation()));
        Assert.Throws<ArgumentNullException>(() => NpcReactionRules.Resolve(dockworker, null!));
    }

    [Fact]
    public void Dialogue_SelectsLinesByContextAndIsDeterministic()
    {
        NpcProfile priest = Profile(NpcArchetype.Priest, FactionId.GreatArchitectCult, 55UL);
        NpcProfile same = Profile(NpcArchetype.Priest, FactionId.GreatArchitectCult, 55UL);
        priest.Traits[NpcTrait.Aggression] = 80;
        same.Traits[NpcTrait.Aggression] = 80;

        var hostileContext = new NpcDialogueContext
        {
            PlayerName = "Иван",
            PlayerStanding = -1000,
            RaceRelation = -1000,
            PlayerWantedLevel = 5,
            WeaponDrawn = true,
            MaxLines = 4,
        };
        IReadOnlyList<NpcDialogueLine> lines = NpcDialogueSelector.Select(priest, hostileContext);
        IReadOnlyList<NpcDialogueLine> repeated = NpcDialogueSelector.Select(same, hostileContext);
        Assert.Equal(4, lines.Count);
        Assert.Equal(lines.Select(l => l.Text), repeated.Select(l => l.Text));
        Assert.Equal(lines.Select(l => l.Tone), repeated.Select(l => l.Tone));
        Assert.Equal(NpcDialogueTone.Aggressive, lines[1].Tone);
        Assert.All(lines, l => Assert.DoesNotContain("{", l.Text, StringComparison.Ordinal));

        var helpfulContext = new NpcDialogueContext
        {
            PlayerName = "Мария",
            PlayerStanding = 900,
            Event = NpcEventKind.PlayerHelped,
            MaxLines = 3,
        };
        IReadOnlyList<NpcDialogueLine> helpful = NpcDialogueSelector.Select(priest, helpfulContext);
        Assert.Equal(3, helpful.Count);
        Assert.Equal(NpcDialogueTone.Warm, helpful[1].Tone);
        Assert.Contains("Мария", helpful[1].Text, StringComparison.Ordinal);

        // Событийная реплика в 4-м слоте для праздника.
        IReadOnlyList<NpcDialogueLine> festival = NpcDialogueSelector.Select(
            priest,
            new NpcDialogueContext { PlayerName = "Иван", Event = NpcEventKind.Festival, MaxLines = 4 });
        Assert.Equal(4, festival.Count);
        Assert.Equal(3, festival[3].Slot);
        Assert.True(festival[3].Text.Length > 0);

        // Слот 2 содержит мнение о фракции с максимальной интенсивностью.
        NpcPoliticalView strongest = priest.Opinions.OrderByDescending(v => v.Intensity).First();
        Assert.Contains(NpcText.FactionName(strongest.Faction), lines[2].Text, StringComparison.Ordinal);

        Assert.Throws<ArgumentNullException>(() => NpcDialogueSelector.Select(null!, hostileContext));
        Assert.Throws<ArgumentNullException>(() => NpcDialogueSelector.Select(priest, null!));
    }
}
