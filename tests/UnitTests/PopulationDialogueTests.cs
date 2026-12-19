using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DarkSpace.Core.Population;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Диалоги, торговля и сохранение отношений жителей населения (Phase 2):
/// детерминизм, лимиты панели 640×480, реакции на розыск/репутацию, обмен и JSON-стор.
/// </summary>
public sealed class PopulationDialogueTests
{
    private static readonly PopulationSiteRequest Request = PopulationTestKit.Station();

    [Fact]
    public void Dialogue_IsDeterministicForSamePlanAndContext()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(Request);
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 5);
        var context = new PopulationPlayerContext { PlayerName = "Тест", Standing = 120, WantedLevel = 0 };
        string first = Fingerprint(PopulationDialogueBuilder.Build(plan, member, context));
        string second = Fingerprint(PopulationDialogueBuilder.Build(plan, member, context));
        Assert.Equal(first, second);
        Assert.Equal(
            Fingerprint(PopulationDialogueBuilder.Build(plan, member, context)),
            Fingerprint(PopulationDialogueBuilder.Build(PopulationRules.BuildPlan(Request), PopulationMemberGenerator.Generate(plan, 5), context)));
    }

    [Fact]
    public void Dialogue_RespectsPanelLimitsAndEveryRootHasExit()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(Request);
        var context = new PopulationPlayerContext { PlayerName = "Пилот", TranslatorAvailable = true };
        for (int slot = 0; slot < 40; slot++)
        {
            PopulationDialogueTree tree = PopulationDialogueBuilder.Build(plan, PopulationMemberGenerator.Generate(plan, slot), context);
            Assert.True(tree.Nodes.Count >= 3, $"Слот {slot}: слишком короткое дерево.");
            Assert.NotNull(tree.FindNode(tree.RootNodeId));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            bool rootExit = false;
            foreach (PopulationDialogueNode node in tree.Nodes)
            {
                Assert.True(ids.Add(node.Id), $"Слот {slot}: дублирующийся узел {node.Id}.");
                Assert.InRange(node.Lines.Count, 1, PopulationDialogueBuilder.MaxNodeLines);
                Assert.InRange(node.Choices.Count, 1, PopulationDialogueBuilder.MaxChoices);
                foreach (string line in node.Lines)
                {
                    Assert.False(string.IsNullOrWhiteSpace(line));
                    Assert.True(line.Length <= PopulationDialogueBuilder.MaxLineLength, $"Слот {slot}/{node.Id}: {line.Length} > 74.");
                    Assert.DoesNotContain("{player}", line, StringComparison.Ordinal);
                }

                var choiceIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (PopulationDialogueChoice choice in node.Choices)
                {
                    Assert.True(choiceIds.Add(choice.Id), $"Слот {slot}/{node.Id}: дубль {choice.Id}.");
                    Assert.False(string.IsNullOrWhiteSpace(choice.Text));
                    Assert.True(choice.Text.Length <= PopulationDialogueBuilder.MaxChoiceTextLength, $"Слот {slot}/{node.Id}: подпись {choice.Text.Length} > 42.");
                    if (choice.NextNodeId is not null)
                    {
                        Assert.NotNull(tree.FindNode(choice.NextNodeId));
                        Assert.NotEqual(node.Id, choice.NextNodeId);
                    }

                    if (node.Id == tree.RootNodeId && choice.Action == PopulationDialogueAction.Close)
                    {
                        rootExit = true;
                    }
                }
            }

            Assert.True(rootExit, $"Слот {slot}: из корня нет прямого выхода.");
        }
    }

    [Fact]
    public void Dialogue_ReactsToReputationAndWantedLevel()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(Request);
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 2);
        PopulationDialogueTree neutral = PopulationDialogueBuilder.Build(plan, member, new PopulationPlayerContext
        {
            PlayerName = "Пилот",
            Standing = 0,
            TranslatorAvailable = true,
        });
        PopulationDialogueTree wanted = PopulationDialogueBuilder.Build(plan, member, new PopulationPlayerContext
        {
            PlayerName = "Пилот",
            Standing = 0,
            WantedLevel = 4,
            TranslatorAvailable = true,
        });
        Assert.True(wanted.Reaction.Score < neutral.Reaction.Score);
        Assert.Contains(
            wanted.Reaction.Reasons,
            reason => reason.Contains("розыск", StringComparison.OrdinalIgnoreCase));

        PopulationDialogueTree trusted = PopulationDialogueBuilder.Build(plan, member, new PopulationPlayerContext
        {
            PlayerName = "Пилот",
            Standing = 900,
            TranslatorAvailable = true,
        });
        Assert.True(trusted.Reaction.Score > neutral.Reaction.Score);
        Assert.NotEqual(neutral.Reaction.ReactionLine, wanted.Reaction.ReactionLine);
    }

    [Fact]
    public void Dialogue_TraderHasTradeNodePricesAndBarter()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(Request);
        NpcPopulationMember trader = RequireCivilTrader(plan);
        var context = new PopulationPlayerContext { PlayerName = "Пилот", Standing = 200, TranslatorAvailable = true };
        PopulationDialogueTree tree = PopulationDialogueBuilder.Build(plan, trader, context);
        Assert.False(tree.Trade.RefusesTrade);
        Assert.NotEmpty(tree.Trade.Items);
        Assert.NotNull(tree.Trade.Barter);
        foreach (PopulationTradeItem item in tree.Trade.Items)
        {
            Assert.InRange(item.BuyPrice, PopulationTradeRules.MinPrice, PopulationTradeRules.MaxPrice);
            Assert.True(item.SellPrice <= item.BuyPrice);
            Assert.InRange(item.Stock, 1, 6);
        }

        PopulationDialogueNode root = tree.Root;
        Assert.Contains(root.Choices, choice => choice.Id == "pop.trade" || choice.Id == "pop.rumors");
        PopulationDialogueNode? trade = tree.FindNode("trade");
        Assert.NotNull(trade);
        Assert.Contains(trade!.Choices, choice => choice.Id == "pop.barter");
        PopulationDialogueNode? barter = tree.FindNode("barter");
        Assert.NotNull(barter);
        Assert.Contains(barter!.Choices, choice => choice.Action == PopulationDialogueAction.Barter);
        Assert.Contains(trade.Lines, line => line.Contains("купить", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Dialogue_RefusesTradeAtWantedThreeOrWeapon()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(Request);
        NpcPopulationMember trader = RequireCivilTrader(plan);
        PopulationDialogueTree wanted = PopulationDialogueBuilder.Build(plan, trader, new PopulationPlayerContext
        {
            PlayerName = "Пилот",
            WantedLevel = 3,
            TranslatorAvailable = true,
        });
        Assert.True(wanted.Reaction.RefusesService);
        Assert.True(wanted.Trade.RefusesTrade);
        Assert.Empty(wanted.Trade.Items);
        Assert.NotNull(wanted.FindNode("refuse"));

        PopulationDialogueTree armed = PopulationDialogueBuilder.Build(plan, trader, new PopulationPlayerContext
        {
            PlayerName = "Пилот",
            WeaponDrawn = true,
            TranslatorAvailable = true,
        });
        Assert.True(armed.Reaction.RefusesService);
        Assert.True(armed.Trade.RefusesTrade);
    }

    [Fact]
    public void Trade_MultiplierChangesPricesDeterministically()
    {
        Assert.Equal(80, PopulationTradeRules.ApplyMultiplier(100, 800));
        Assert.Equal(125, PopulationTradeRules.ApplyMultiplier(100, 1250));
        Assert.Equal(100, PopulationTradeRules.ApplyMultiplier(100, 1000));
        Assert.True(PopulationTradeRules.ApplyMultiplier(10, 800) >= PopulationTradeRules.MinPrice);
        Assert.True(PopulationTradeRules.ApplyMultiplier(999, 1250) <= PopulationTradeRules.MaxPrice);

        PopulationPlan plan = PopulationRules.BuildPlan(Request);
        NpcPopulationMember trader = RequireTrader(plan);
        PopulationTradeQuote cheap = PopulationTradeRules.Quote(
            plan,
            trader,
            PopulationReactionRules.Resolve(plan, trader, new PopulationPlayerContext
            {
                PlayerName = "Пилот",
                Standing = 900,
                TranslatorAvailable = true,
            }));
        PopulationTradeQuote expensive = PopulationTradeRules.Quote(
            plan,
            trader,
            PopulationReactionRules.Resolve(plan, trader, new PopulationPlayerContext
            {
                PlayerName = "Пилот",
                Standing = -900,
                TranslatorAvailable = true,
            }));
        Assert.True(cheap.PriceMultiplierPermille <= expensive.PriceMultiplierPermille);
        Assert.True(cheap.Items[0].BuyPrice <= expensive.Items[0].BuyPrice);
    }

    [Fact]
    public void Barter_IsDeterministicAndDoesNotUseMoney()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(Request);
        NpcPopulationMember trader = RequireTrader(plan);
        PopulationBarterOffer first = PopulationTradeRules.BuildBarter(plan, trader);
        PopulationBarterOffer second = PopulationTradeRules.BuildBarter(plan, trader);
        Assert.Equal(first.GiveItem, second.GiveItem);
        Assert.Equal(first.GiveQuantity, second.GiveQuantity);
        Assert.Equal(first.GetItem, second.GetItem);
        Assert.Equal(first.GetQuantity, second.GetQuantity);
        Assert.NotEqual(first.GiveItem, first.GetItem);
        Assert.InRange(first.GiveQuantity, 1, 3);
        Assert.InRange(first.GetQuantity, 1, 3);
        Assert.Contains("без кредитов", first.Note, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void State_AdjustMemberStanding_DoesNotIncrementTalks()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(Request);
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 4);
        var state = new PopulationState { WorldSeed = plan.Request.WorldSeed };
        state.MeetMember(plan, member, 100, 0);
        Assert.Equal(1, state.FindMember(plan.SiteKey, member.Slot)!.Talks);
        int standing = state.AdjustMemberStanding(plan, member, 25, 110);
        Assert.Equal(state.FindMember(plan.SiteKey, member.Slot)!.Standing, standing);
        Assert.Equal(1, state.FindMember(plan.SiteKey, member.Slot)!.Talks);
        Assert.Equal(110, state.FindMember(plan.SiteKey, member.Slot)!.LastTalkSecond);
        state.AdjustMemberStanding(plan, member, 5000, 120);
        state.AdjustMemberStanding(plan, member, 5000, 130);
        Assert.Equal(1000, state.FindMember(plan.SiteKey, member.Slot)!.Standing);
    }

    [Fact]
    public void StateStore_SaveLoad_PersistsRelationsAndWorldSeed()
    {
        string path = Path.Combine(Path.GetTempPath(), "darkspace-population-test-" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json");
        try
        {
            PopulationPlan plan = PopulationRules.BuildPlan(Request);
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 6);
            var store = new PopulationStateStore(path);
            store.Load(plan.Request.WorldSeed);
            store.Current.MeetMember(plan, member, 10, 0);
            store.Current.AdjustMemberStanding(plan, member, 20, 12);
            store.MarkDirty();
            Assert.True(store.SaveNow());
            Assert.False(store.Dirty);

            var restored = new PopulationStateStore(path);
            restored.Load(plan.Request.WorldSeed);
            PopulationMemberMemoryEntry? entry = restored.Current.FindMember(plan.SiteKey, member.Slot);
            Assert.NotNull(entry);
            Assert.Equal(member.MemberId, entry!.MemberId);
            Assert.Equal(1, entry.Talks);
            Assert.Equal(member.PlayerStanding + 20, entry.Standing);
            Assert.Equal(plan.Request.WorldSeed, restored.Current.WorldSeed);
            Assert.False(restored.Dirty);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            string temp = path + ".tmp";
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    [Fact]
    public void StateStore_OtherWorldSeed_ResetsState()
    {
        string path = Path.Combine(Path.GetTempPath(), "darkspace-population-test-world-" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json");
        try
        {
            PopulationPlan plan = PopulationRules.BuildPlan(Request);
            var store = new PopulationStateStore(path);
            store.Load(plan.Request.WorldSeed);
            store.Current.MeetMember(plan, PopulationMemberGenerator.Generate(plan, 1), 1, 0);
            Assert.True(store.SaveNow());

            var other = new PopulationStateStore(path);
            other.Load(plan.Request.WorldSeed + 1UL);
            Assert.Empty(other.Current.Members);
            Assert.Equal(plan.Request.WorldSeed + 1UL, other.Current.WorldSeed);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static NpcPopulationMember RequireCivilTrader(PopulationPlan plan)
    {
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            if (!PopulationTradeRules.IsTrader(member))
            {
                continue;
            }

            if (member.Archetype is DarkSpace.Core.Npc.NpcArchetype.Smuggler or DarkSpace.Core.Npc.NpcArchetype.Pirate)
            {
                continue;
            }

            return member;
        }

        throw new InvalidOperationException("В тестовом плане нет законопослушного торговца.");
    }

    private static NpcPopulationMember RequireTrader(PopulationPlan plan)
    {
        for (int slot = 0; slot < plan.SlotCount; slot++)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot);
            if (PopulationTradeRules.IsTrader(member))
            {
                return member;
            }
        }

        throw new InvalidOperationException("В тестовом плане нет торговца.");
    }

    private static string Fingerprint(PopulationDialogueTree tree)
    {
        var builder = new StringBuilder(512);
        builder.Append(tree.Member.Slot).Append(':').Append(tree.Reaction.Attitude).Append(':')
            .Append(tree.Reaction.Score).Append(':').Append(tree.Trade.PriceMultiplierPermille).Append('|');
        foreach (PopulationDialogueNode node in tree.Nodes)
        {
            builder.Append(node.Id).Append('{');
            foreach (string line in node.Lines)
            {
                builder.Append(line).Append('~');
            }

            foreach (PopulationDialogueChoice choice in node.Choices)
            {
                builder.Append(choice.Id).Append('/').Append(choice.Text).Append('/')
                    .Append(choice.NextNodeId ?? "-").Append('/').Append(choice.Action).Append(';');
            }

            builder.Append('}');
        }

        return builder.ToString();
    }
}