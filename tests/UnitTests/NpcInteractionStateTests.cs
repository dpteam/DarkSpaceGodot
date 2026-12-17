using System;
using System.IO;
using DarkSpace.Core.Interaction;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты состояния, истории и JSON сохранения взаимодействия.</summary>
public sealed class NpcInteractionStateTests
{
    private static NpcInteractionResult Result(NpcChatIntent intent, NpcChatContext context, NpcProfile? profile = null)
        => NpcChatInteraction.Evaluate(profile ?? NpcInteractionTestKit.Profile(), intent, context);

    [Fact]
    public void Apply_UpdatesTrustHistoryAndLastIntent()
    {
        var state = NpcInteractionState.Create(7UL);
        NpcInteractionResult result = Result(
            NpcChatIntent.Greeting,
            NpcInteractionTestKit.Context(standing: 1500));
        state.Apply(result, 123L);
        Assert.True(state.Trust > 0);
        Assert.Equal(1, state.Turns);
        Assert.Equal(NpcChatIntent.Greeting, state.LastIntent);
        Assert.Equal(NpcInteractionSource.Chat, state.LastSource);
        Assert.Single(state.History);
        Assert.Equal(123L, state.History[0].Second);
        Assert.Equal(result.DecisionHash, state.LastDecisionHash);
    }

    [Fact]
    public void Apply_ClampsRepeatedThreats()
    {
        var state = NpcInteractionState.Create(7UL);
        NpcChatContext context = NpcInteractionTestKit.Context(witnesses: 5, crowd: 10);
        for (int i = 0; i < 40; i++)
        {
            state.Apply(Result(NpcChatIntent.Threat, context), i);
        }

        Assert.Equal(-1000, state.Trust);
        Assert.Equal(1000, state.Alert);
        Assert.Equal(6, state.WantedLevel);
        Assert.Equal(NpcInteractionState.MaxHistoryEntries, state.History.Count);
    }

    [Fact]
    public void Apply_StoresTradeDiscount()
    {
        var state = NpcInteractionState.Create(7UL);
        NpcProfile trader = NpcInteractionTestKit.Profile(archetype: NpcArchetype.Trader, greed: 90);
        state.Apply(Result(
            NpcChatIntent.Trade,
            NpcInteractionTestKit.Context(trust: 300, standing: 300),
            trader), 10L);
        Assert.True(state.TradeDiscountPermille > 0);
        Assert.True(state.TradeDiscountPermille <= 500);
    }

    [Fact]
    public void Clone_IsIndependent()
    {
        var state = NpcInteractionState.Create(7UL);
        state.Apply(Result(NpcChatIntent.Greeting, NpcInteractionTestKit.Context()), 1L);
        NpcInteractionState copy = state.Clone();
        copy.Trust = -500;
        copy.History[0].Text = "изменено";
        Assert.NotEqual(copy.Trust, state.Trust);
        Assert.NotEqual(copy.History[0].Text, state.History[0].Text);
    }

    [Fact]
    public void SaveState_RoundTrips()
    {
        var state = NpcInteractionState.Create(42UL);
        state.Apply(Result(
            NpcChatIntent.Greeting,
            NpcInteractionTestKit.Context(standing: 1500)), 77L);
        var save = new NpcInteractionSaveState();
        save.States.Add(state);
        string json = NpcInteractionSaveState.ToJson(save);
        NpcInteractionSaveState restored = NpcInteractionSaveState.FromJson(json);
        Assert.Single(restored.States);
        Assert.Equal(42UL, restored.States[0].NpcId);
        Assert.Equal(state.Trust, restored.States[0].Trust);
        Assert.Equal(1, restored.States[0].Turns);
        Assert.Single(restored.States[0].History);
    }

    [Fact]
    public void SaveState_NormalizesBrokenData()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "states": [
            {
              "npcId": 5,
              "trust": 9999,
              "fear": -9999,
              "respect": 50,
              "alert": -20,
              "wantedLevel": 9,
              "tradeDiscountPermille": 900,
              "turns": -3,
              "lastIntent": "Greeting",
              "lastEmotion": "Cheerful",
              "lastSource": "Chat",
              "history": null
            },
            { "npcId": 5, "trust": 10, "history": [] },
            { "npcId": 0, "trust": 5, "history": [] }
          ]
        }
        """;
        NpcInteractionSaveState restored = NpcInteractionSaveState.FromJson(json);
        Assert.Single(restored.States);
        NpcInteractionState state = restored.States[0];
        Assert.Equal(5UL, state.NpcId);
        Assert.Equal(1000, state.Trust);
        Assert.Equal(-1000, state.Fear);
        Assert.Equal(0, state.Alert);
        Assert.Equal(6, state.WantedLevel);
        Assert.Equal(500, state.TradeDiscountPermille);
        Assert.Equal(0, state.Turns);
        Assert.Empty(state.History);
    }

    [Fact]
    public void TryFromJson_RejectsInvalidData()
    {
        Assert.False(NpcInteractionSaveState.TryFromJson(null, out _));
        Assert.False(NpcInteractionSaveState.TryFromJson("   ", out _));
        Assert.False(NpcInteractionSaveState.TryFromJson("{", out _));
        Assert.False(NpcInteractionSaveState.TryFromJson("{\"schemaVersion\":2,\"states\":[]}", out _));
    }

    [Fact]
    public void SaveState_LimitsAndSortsStates()
    {
        var save = new NpcInteractionSaveState();
        for (int i = 0; i < 300; i++)
        {
            save.States.Add(new NpcInteractionState { NpcId = (ulong)(i + 1) });
        }

        save.Normalize();
        Assert.Equal(NpcInteractionSaveState.MaxStates, save.States.Count);
        Assert.Equal(45UL, save.States[0].NpcId);
        Assert.Equal(300UL, save.States[^1].NpcId);
    }

    [Fact]
    public void Json_IsCamelCaseWithStringEnums()
    {
        var state = NpcInteractionState.Create(9UL);
        state.LastIntent = NpcChatIntent.Apology;
        var save = new NpcInteractionSaveState();
        save.States.Add(state);
        string json = NpcInteractionSaveState.ToJson(save);
        Assert.Contains("\"schemaVersion\"", json, StringComparison.Ordinal);
        Assert.Contains("\"lastIntent\": \"Apology\"", json, StringComparison.Ordinal);
    }
}