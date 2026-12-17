using System;
using System.IO;
using System.Linq;
using DarkSpace.Core.Interaction;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты чата с NPC: парсер RU/EN, реакции, толпа, вера, розыск, детерминизм.</summary>
public sealed class NpcInteractionChatTests
{
    [Theory]
    [InlineData("Привет, как дела?", NpcChatIntent.Greeting)]
    [InlineData("Помогите, пожалуйста, найти док.", NpcChatIntent.Help)]
    [InlineData("Почём этот товар?", NpcChatIntent.Trade)]
    [InlineData("Я тебя убью, если не ответишь.", NpcChatIntent.Threat)]
    [InlineData("Ты идиот и тупой.", NpcChatIntent.Insult)]
    [InlineData("Расскажи анекдот, шучу.", NpcChatIntent.Joke)]
    [InlineData("Прости, я был неправ.", NpcChatIntent.Apology)]
    [InlineData("Меня зовут Иван, я капитан.", NpcChatIntent.Introduce)]
    [InlineData("Как пройти к рынку?", NpcChatIntent.AskDirections)]
    [InlineData("Что нового в системе?", NpcChatIntent.News)]
    [InlineData("Какие ходят слухи?", NpcChatIntent.Rumors)]
    [InlineData("Следуй за мной.", NpcChatIntent.Command)]
    [InlineData("Hello, friend!", NpcChatIntent.Greeting)]
    [InlineData("I want to buy a ship.", NpcChatIntent.Trade)]
    [InlineData("I'm sorry for that.", NpcChatIntent.Apology)]
    public void Parser_RecognizesRussianAndEnglishIntents(string text, NpcChatIntent expected)
    {
        NpcChatParseResult result = NpcChatParser.Parse(text);
        Assert.Equal(expected, result.Intent);
        Assert.True(result.Confidence > 0);
    }

    [Fact]
    public void Parser_TracksPoliteness()
    {
        NpcChatParseResult polite = NpcChatParser.Parse("Пожалуйста, помогите, спасибо.");
        NpcChatParseResult rude = NpcChatParser.Parse("Ты идиот.");
        Assert.True(polite.Politeness >= 400);
        Assert.True(rude.Politeness <= -250);
    }

    [Fact]
    public void Parser_DetectsCapsAsShout()
    {
        NpcChatParseResult result = NpcChatParser.Parse("ПОМОГИТЕ МНЕ СЕЙЧАС");
        Assert.True(result.IsShout);
        Assert.Equal(NpcChatIntent.Help, result.Intent);
    }

    [Fact]
    public void Parser_DetectsEmojiAndSlang()
    {
        NpcChatParseResult emoji = NpcChatParser.Parse("Привет :)");
        NpcChatParseResult slang = NpcChatParser.Parse("Чувак, это жесть");
        Assert.True(emoji.HasEmoji);
        Assert.True(slang.IsSlang);
    }

    [Fact]
    public void Parser_DetectsMixedLanguage()
    {
        NpcChatParseResult result = NpcChatParser.Parse("Hello, привет");
        Assert.Equal(ChatLanguage.Mixed, result.Language);
    }

    [Fact]
    public void Parser_HandlesEmptyAndQuestions()
    {
        NpcChatParseResult empty = NpcChatParser.Parse("   ");
        NpcChatParseResult unknown = NpcChatParser.Parse(null);
        NpcChatParseResult question = NpcChatParser.Parse("Что ты знаешь?");
        Assert.Equal(NpcChatIntent.Unknown, empty.Intent);
        Assert.Equal(string.Empty, empty.Text);
        Assert.Equal(NpcChatIntent.Unknown, unknown.Intent);
        Assert.Equal(NpcChatIntent.Question, question.Intent);
        Assert.True(question.IsQuestion);
    }

    [Fact]
    public void Parser_IsDeterministic()
    {
        NpcChatParseResult first = NpcChatParser.Parse("Здравствуйте, помогите с дорогой");
        NpcChatParseResult second = NpcChatParser.Parse("Здравствуйте, помогите с дорогой");
        Assert.Equal(first.Intent, second.Intent);
        Assert.Equal(first.Politeness, second.Politeness);
        Assert.Equal(first.Confidence, second.Confidence);
    }

    [Fact]
    public void Evaluate_GreetingFriendlyAtHighStanding()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcInteractionResult result = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Greeting,
            NpcInteractionTestKit.Context(standing: 1500));
        Assert.Equal(NpcReactionKind.Friendly, result.ResponseKind);
        Assert.True(result.Effect.TrustDelta > 0);
        Assert.True(result.Accepted);
    }

    [Fact]
    public void Evaluate_ThreatAngersAggressiveAndCallsGuards()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile(aggression: 85);
        NpcInteractionResult result = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Threat,
            NpcInteractionTestKit.Context(witnesses: 3, crowd: 8));
        Assert.Equal(NpcReactionKind.Hostile, result.ResponseKind);
        Assert.True(result.Effect.CallsGuards);
        Assert.True(result.Effect.WantedDelta >= 1);
        Assert.True(result.Crowd.Panic);
        Assert.True(result.Effect.AlertDelta > 0);
    }

    [Fact]
    public void Evaluate_ThreatScaresCowardly()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile(aggression: 20, caution: 80);
        NpcInteractionResult result = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Threat,
            NpcInteractionTestKit.Context());
        Assert.Equal(NpcReactionKind.Fearful, result.ResponseKind);
        Assert.True(result.Effect.FearDelta >= 200);
    }

    [Fact]
    public void Evaluate_InsultIsMockedOrHatedByHumor()
    {
        NpcProfile humorous = NpcInteractionTestKit.Profile(aggression: 30, humor: 80);
        NpcProfile aggressive = NpcInteractionTestKit.Profile(aggression: 80, humor: 20);
        NpcInteractionResult mocking = NpcChatInteraction.Evaluate(
            humorous,
            NpcChatIntent.Insult,
            NpcInteractionTestKit.Context());
        NpcInteractionResult hostile = NpcChatInteraction.Evaluate(
            aggressive,
            NpcChatIntent.Insult,
            NpcInteractionTestKit.Context(witnesses: 1));
        Assert.Equal(NpcReactionKind.Mocking, mocking.ResponseKind);
        Assert.Equal(NpcReactionKind.Hostile, hostile.ResponseKind);
    }

    [Fact]
    public void Evaluate_JokeDependsOnHumor()
    {
        NpcProfile funny = NpcInteractionTestKit.Profile(humor: 70);
        NpcProfile dry = NpcInteractionTestKit.Profile(humor: 20);
        NpcInteractionResult good = NpcChatInteraction.Evaluate(
            funny,
            NpcChatIntent.Joke,
            NpcInteractionTestKit.Context());
        NpcInteractionResult bad = NpcChatInteraction.Evaluate(
            dry,
            NpcChatIntent.Joke,
            NpcInteractionTestKit.Context());
        Assert.Equal(NpcReactionKind.Friendly, good.ResponseKind);
        Assert.Equal(NpcReactionKind.Mocking, bad.ResponseKind);
    }

    [Fact]
    public void Evaluate_TradeGivesDiscountFromGreed()
    {
        NpcProfile trader = NpcInteractionTestKit.Profile(archetype: NpcArchetype.Trader, greed: 90);
        NpcInteractionResult result = NpcChatInteraction.Evaluate(
            trader,
            NpcChatIntent.Trade,
            NpcInteractionTestKit.Context(trust: 200, standing: 300));
        Assert.True(result.Effect.TradeDiscountPermille > 0);
        Assert.True(result.Effect.TradeDiscountPermille <= 500);
    }

    [Fact]
    public void Evaluate_OfferNeedsTrust()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcInteractionResult trusted = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Offer,
            NpcInteractionTestKit.Context(trust: 300));
        NpcInteractionResult stranger = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Offer,
            NpcInteractionTestKit.Context(trust: 0));
        Assert.True(trusted.Effect.OffersMission);
        Assert.False(stranger.Effect.OffersMission);
    }

    [Fact]
    public void Evaluate_RumorsNeedTrust()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcInteractionResult trusted = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Rumors,
            NpcInteractionTestKit.Context(trust: 100));
        NpcInteractionResult stranger = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Rumors,
            NpcInteractionTestKit.Context(trust: -400, standing: -400));
        Assert.False(string.IsNullOrWhiteSpace(trusted.Effect.Rumor));
        Assert.True(stranger.Effect.Rumor.Length == 0);
    }

    [Fact]
    public void Evaluate_WantedPlayerCannotGetHelp()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcInteractionResult result = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Help,
            NpcInteractionTestKit.Context(wanted: 4));
        Assert.Equal(NpcReactionKind.Wary, result.ResponseKind);
        Assert.True(result.Effect.EndsConversation);
    }

    [Fact]
    public void Evaluate_AlienRaceNeedsTranslator()
    {
        NpcProfile alien = NpcInteractionTestKit.Profile(raceIndex: 1);
        NpcInteractionResult without = NpcChatInteraction.Evaluate(
            alien,
            NpcChatIntent.Greeting,
            NpcInteractionTestKit.Context());
        NpcInteractionResult with = NpcChatInteraction.Evaluate(
            alien,
            NpcChatIntent.Greeting,
            NpcInteractionTestKit.Context(translator: true));
        Assert.False(without.IsUnderstood);
        Assert.True(without.Links.TranslatorRequired);
        Assert.True(with.IsUnderstood);
        Assert.Equal("x-race-1", with.Links.LanguageTag);
        Assert.False(with.Links.TranslatorRequired);
    }

    [Fact]
    public void Evaluate_ContextPenaltiesForTempleAndFuneral()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile();
        NpcInteractionResult temple = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Insult,
            NpcInteractionTestKit.Context(temple: true, witnesses: 2));
        NpcInteractionResult funeral = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Joke,
            NpcInteractionTestKit.Context(funeral: true));
        Assert.True(temple.Effect.RespectDelta < -200);
        Assert.True(funeral.Effect.RespectDelta < 0);
    }

    [Fact]
    public void Evaluate_ArmedAndSharedFaithModifiers()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile(piety: 70);
        NpcInteractionResult armed = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Greeting,
            NpcInteractionTestKit.Context(armed: true));
        NpcInteractionResult faithful = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Compliment,
            NpcInteractionTestKit.Context(sharedFaith: true));
        Assert.True(armed.Effect.FearDelta > 0);
        Assert.True(faithful.Effect.RespectDelta > 0);
    }

    [Fact]
    public void Evaluate_IsDeterministic()
    {
        NpcProfile profile = NpcInteractionTestKit.Profile(humor: 66);
        NpcInteractionResult first = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Joke,
            NpcInteractionTestKit.Context(witnesses: 1, trust: 100));
        NpcInteractionResult second = NpcChatInteraction.Evaluate(
            profile,
            NpcChatIntent.Joke,
            NpcInteractionTestKit.Context(witnesses: 1, trust: 100));
        Assert.Equal(first.DecisionHash, second.DecisionHash);
        Assert.Equal(first.ResponseKind, second.ResponseKind);
        Assert.Equal(
            first.Lines.Select(line => line.Text),
            second.Lines.Select(line => line.Text));
    }

    [Fact]
    public void CoreInteractionSources_DoNotUseForbiddenApis()
    {
        string? root = Phase2TestKit.FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "Interaction");
        Assert.True(Directory.Exists(directory), "Нет папки src/Core/Interaction.");
        string[] files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now", "DateTime.UtcNow", "DateTimeOffset.Now", "DateTimeOffset.UtcNow",
            "System.Random", "new Random(", "Random.Shared", "Guid.NewGuid", "GetHashCode",
            "using Godot",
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