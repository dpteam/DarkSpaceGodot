using DarkSpace.Core.Interaction;
using DarkSpace.Core.Npc;
using DarkSpace.Core.PlanetsExtra;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты жестов: каталог, культурная матрица, контекст, ответы и последствия.</summary>
public sealed class NpcInteractionGestureTests
{
    private static GestureContext Context(
        GestureCulture culture = GestureCulture.Frontier,
        GestureSituation situation = GestureSituation.Casual,
        int witnesses = 0,
        int crowd = 0,
        int standing = 0,
        int wanted = 0,
        bool armed = false,
        bool isPublic = true,
        long second = 100L)
        => new()
        {
            PlayerName = "Иван",
            Culture = culture,
            Situation = situation,
            Source = GestureSource.EmotionWheel,
            IsPublic = isPublic,
            Witnesses = witnesses,
            CrowdSize = crowd,
            PlayerStanding = standing,
            WantedLevel = wanted,
            PlayerArmed = armed,
            Second = second,
            WorldSeed = NpcInteractionTestKit.WorldSeed,
        };

    [Fact]
    public void Catalog_HasTwelveGestures()
    {
        Assert.Equal(12, NpcGestureCatalog.All.Count);
        for (int i = 0; i < NpcGestureCatalog.All.Count; i++)
        {
            Assert.Equal((NpcGestureKind)i, NpcGestureCatalog.All[i].Kind);
            Assert.False(string.IsNullOrWhiteSpace(NpcGestureCatalog.All[i].Title));
        }
    }

    [Fact]
    public void Culture_IsDeterministicAndMappedFromSettlement()
    {
        GestureCulture first = NpcGestureInterpreter.CultureForRace(7);
        GestureCulture second = NpcGestureInterpreter.CultureForRace(7 + 5);
        Assert.Equal(first, second);
        Assert.Equal(GestureCulture.Martial, NpcGestureInterpreter.CultureFor(SettlementCulture.Caste));
        Assert.Equal(GestureCulture.Devout, NpcGestureInterpreter.CultureFor(SettlementCulture.Theocracy));
        Assert.Equal(GestureCulture.Mercantile, NpcGestureInterpreter.CultureFor(SettlementCulture.Guild));
    }

    [Fact]
    public void Matrix_ThumbsUpIsFriendlyOrInsult()
    {
        GestureInterpretation frontier = NpcGestureInterpreter.Interpret(
            NpcGestureKind.ThumbsUp,
            GestureCulture.Frontier,
            Context());
        GestureInterpretation devout = NpcGestureInterpreter.Interpret(
            NpcGestureKind.ThumbsUp,
            GestureCulture.Devout,
            Context());
        Assert.Equal(GestureMeaning.Friendly, frontier.Meaning);
        Assert.Equal(GestureMeaning.Insult, devout.Meaning);
        Assert.True(devout.IsInsult);
    }

    [Fact]
    public void Matrix_DanceIsInsultOrSacred()
    {
        GestureInterpretation devout = NpcGestureInterpreter.Interpret(
            NpcGestureKind.Dance,
            GestureCulture.Devout,
            Context());
        GestureInterpretation nomadic = NpcGestureInterpreter.Interpret(
            NpcGestureKind.Dance,
            GestureCulture.Nomadic,
            Context());
        Assert.Equal(GestureMeaning.Insult, devout.Meaning);
        Assert.Equal(GestureMeaning.Sacred, nomadic.Meaning);
    }

    [Fact]
    public void Context_FuneralTurnsWaveIntoDisrespect()
    {
        GestureInterpretation result = NpcGestureInterpreter.Interpret(
            NpcGestureKind.Wave,
            GestureCulture.Frontier,
            Context(situation: GestureSituation.Funeral, witnesses: 2));
        Assert.Equal(GestureMeaning.Disrespect, result.Meaning);
        Assert.True(result.IsInsult);
        Assert.True(result.RespectDelta < 0);
    }

    [Fact]
    public void Context_TempleAndCombatOverrideMeaning()
    {
        GestureInterpretation temple = NpcGestureInterpreter.Interpret(
            NpcGestureKind.Dance,
            GestureCulture.Nomadic,
            Context(situation: GestureSituation.Temple));
        GestureInterpretation combat = NpcGestureInterpreter.Interpret(
            NpcGestureKind.Bow,
            GestureCulture.Martial,
            Context(situation: GestureSituation.Combat));
        Assert.Equal(GestureMeaning.Insult, temple.Meaning);
        Assert.Equal(GestureMeaning.Insult, combat.Meaning);
    }

    [Fact]
    public void Evaluate_WaveIsGreetedWithWave()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcInteractionResult result = NpcGestureInterpreter.Evaluate(
            profile,
            NpcGestureKind.Wave,
            Context());
        Assert.Equal(NpcReactionKind.Greeting, result.ResponseKind);
        Assert.Equal(NpcGestureKind.Wave, result.ResponseGesture);
        Assert.True(result.Effect.TrustDelta > 0);
    }

    [Fact]
    public void Evaluate_ThumbsUpInsultInDevoutCultureHasConsequences()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile(aggression: 80, discipline: 70);
        NpcInteractionResult result = NpcGestureInterpreter.Evaluate(
            profile,
            NpcGestureKind.ThumbsUp,
            Context(culture: GestureCulture.Devout, witnesses: 3, crowd: 9));
        Assert.Equal(NpcReactionKind.Hostile, result.ResponseKind);
        Assert.True(result.Effect.RespectDelta < 0);
        Assert.True(result.Effect.AlertDelta > 0);
        Assert.True(result.Effect.WantedDelta >= 1);
        Assert.True(result.Crowd.GuardsCalled);
        Assert.Equal(NpcGestureKind.Threaten, result.ResponseGesture);
    }

    [Fact]
    public void Evaluate_CrossAndGiftProduceExpectedResponses()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcInteractionResult cross = NpcGestureInterpreter.Evaluate(
            profile,
            NpcGestureKind.Cross,
            Context(situation: GestureSituation.Temple));
        NpcInteractionResult gift = NpcGestureInterpreter.Evaluate(
            profile,
            NpcGestureKind.GiveItem,
            Context(situation: GestureSituation.Trade));
        Assert.Equal(NpcGestureKind.Cross, cross.ResponseGesture);
        Assert.Equal(NpcReactionKind.Awed, cross.ResponseKind);
        Assert.Equal(NpcGestureKind.GiveItem, gift.ResponseGesture);
        Assert.Equal(NpcReactionKind.Businesslike, gift.ResponseKind);
    }

    [Fact]
    public void Evaluate_IsDeterministic()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile(humor: 66);
        NpcInteractionResult first = NpcGestureInterpreter.Evaluate(
            profile,
            NpcGestureKind.ThumbsUp,
            Context(culture: GestureCulture.Devout, witnesses: 1, second: 55));
        NpcInteractionResult second = NpcGestureInterpreter.Evaluate(
            profile,
            NpcGestureKind.ThumbsUp,
            Context(culture: GestureCulture.Devout, witnesses: 1, second: 55));
        Assert.Equal(first.DecisionHash, second.DecisionHash);
        Assert.Equal(first.ResponseKind, second.ResponseKind);
        Assert.Equal(first.ResponseGesture, second.ResponseGesture);
        Assert.Equal(first.Lines[0].Text, second.Lines[0].Text);
    }
}