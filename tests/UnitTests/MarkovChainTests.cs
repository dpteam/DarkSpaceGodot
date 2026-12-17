using System;
using System.Collections.Generic;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты цепи Маркова: порядок, веса, старт/конец, сглаживание и лимиты.</summary>
public sealed class MarkovChainTests
{
    private static readonly string[] Sentences =
    {
        "Смена тянется с утра.",
        "Реактор гудит в третьем отсеке.",
        "Очередь шумит как всегда.",
        "Паёк кончился до конца смены.",
    };

    [Fact]
    public void Orders_OneToThree_HaveStartAndEndStates()
    {
        foreach (int order in new[] { 1, 2, 3 })
        {
            MarkovChain chain = MarkovChain.Build(Sentences, order);
            Assert.Equal(order, chain.Order);
            Assert.True(chain.StartWeight > 0, $"Порядок {order}: нет стартовых переходов.");
            Assert.True(chain.EndWeight > 0, $"Порядок {order}: нет конечных переходов.");
            Assert.NotNull(chain.StartNode);
            Assert.Equal(Sentences.Length, chain.SentenceCount);
        }

        Assert.Equal(MarkovChain.MinOrder, new MarkovChain(0).Order);
        Assert.Equal(MarkovChain.MaxOrder, new MarkovChain(99).Order);
    }

    [Fact]
    public void Generate_IsDeterministicForSameSeed()
    {
        MarkovChain chain = MarkovChain.Build(Sentences, 2);
        string first = chain.Generate(new DeterministicRandom(777UL));
        string second = chain.Generate(new DeterministicRandom(777UL));
        Assert.Equal(first, second);
        Assert.False(string.IsNullOrWhiteSpace(first));
    }

    [Fact]
    public void Generate_RespectsMaxTokens()
    {
        MarkovChain chain = MarkovChain.Build(Sentences, 2);
        var options = new MarkovChainOptions { MinTokens = 2, MaxTokens = 5 };
        for (int seed = 0; seed < 20; seed++)
        {
            string[] tokens = chain.GenerateTokens(new DeterministicRandom((ulong)seed + 1UL), options);
            Assert.True(tokens.Length <= 5, $"Слишком длинная цепь: {tokens.Length} при seed {seed}.");
        }
    }

    [Fact]
    public void Generate_StartsFromStartNodeEdges()
    {
        MarkovChain chain = MarkovChain.Build(Sentences, 3);
        Assert.NotNull(chain.StartNode);
        var startTokens = new HashSet<string>(StringComparer.Ordinal);
        foreach (MarkovChainEdge edge in chain.StartNode!.Edges)
        {
            startTokens.Add(edge.Token);
        }

        for (int seed = 0; seed < 10; seed++)
        {
            string[] tokens = chain.GenerateTokens(new DeterministicRandom((ulong)seed + 10UL));
            if (tokens.Length > 0)
            {
                Assert.Contains(tokens[0], startTokens);
            }
        }
    }

    [Fact]
    public void Generate_ReproducesSingleTrainedSentence()
    {
        MarkovChain chain = MarkovChain.Build(new[] { "реактор гудит в третьем отсеке" }, 3);
        var options = new MarkovChainOptions { MinTokens = 2, MaxTokens = 12 };
        string text = chain.Generate(new DeterministicRandom(42UL), options);
        Assert.Equal("Реактор гудит в третьем отсеке.", text);
    }

    [Fact]
    public void Smoothing_UsesOnlyKnownVocabulary()
    {
        MarkovChain chain = MarkovChain.Build(new[] { "смена тянется с утра" }, 2, smoothingWeight: 3);
        var vocabulary = new HashSet<string>(chain.Vocabulary, StringComparer.Ordinal);
        var options = new MarkovChainOptions { MinTokens = 2, MaxTokens = 10 };
        for (int seed = 0; seed < 15; seed++)
        {
            string[] tokens = chain.GenerateTokens(new DeterministicRandom((ulong)seed + 100UL), options);
            Assert.NotEmpty(tokens);
            foreach (string token in tokens)
            {
                Assert.Contains(token, vocabulary);
            }
        }
    }

    [Fact]
    public void AvoidImmediateRepeat_ProducesNoAdjacentDuplicates()
    {
        MarkovChain chain = MarkovChain.Build(
            new[] { "смена тянется с утра", "смена шумит как всегда", "паёк кончился до смены" },
            1);
        var options = new MarkovChainOptions { MinTokens = 2, MaxTokens = 12, AvoidImmediateRepeat = true };
        for (int seed = 0; seed < 20; seed++)
        {
            string[] tokens = chain.GenerateTokens(new DeterministicRandom((ulong)seed + 200UL), options);
            for (int i = 1; i < tokens.Length; i++)
            {
                Assert.NotEqual(tokens[i - 1], tokens[i]);
            }
        }
    }

    [Fact]
    public void EmptyChain_GeneratesEmptyText()
    {
        MarkovChain chain = MarkovChain.Build(Array.Empty<string>(), 2);
        Assert.Equal(0, chain.StartWeight);
        Assert.Equal(string.Empty, chain.Generate(new DeterministicRandom(1UL)));
    }

    [Fact]
    public void Backoff_AllowsGenerationWhenContextIsUnseen()
    {
        MarkovChain chain = MarkovChain.Build(Sentences, 3, smoothingWeight: 2);
        var options = new MarkovChainOptions { MinTokens = 2, MaxTokens = 8, AllowBackoff = true };
        string text = chain.Generate(new DeterministicRandom(321UL), options);
        Assert.False(string.IsNullOrWhiteSpace(text));
    }

    [Fact]
    public void Weights_GrowWhenSameSentenceIsTrainedTwice()
    {
        var chain = new MarkovChain(2);
        chain.Train("реактор гудит в отсеке");
        chain.Train("реактор гудит в отсеке");
        Assert.NotNull(chain.StartNode);
        MarkovChainEdge edge = chain.StartNode!.Edges[0];
        Assert.Equal("реактор", edge.Token);
        Assert.Equal(2000, edge.Weight);
    }

    [Fact]
    public void Train_IgnoresEmptyText()
    {
        var chain = new MarkovChain(2);
        chain.Train(null);
        chain.Train("   ");
        chain.Train("...");
        Assert.Equal(0, chain.SentenceCount);
        Assert.Empty(chain.Nodes);
    }

    [Fact]
    public void Vocabulary_IsUniqueAndExcludesSentinels()
    {
        MarkovChain chain = MarkovChain.Build(Sentences, 2);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string token in chain.Vocabulary)
        {
            Assert.True(seen.Add(token), $"Дубликат словаря: {token}");
            Assert.NotEqual(MarkovChain.StartToken, token);
            Assert.NotEqual(MarkovChain.EndToken, token);
        }

        var nodeKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (MarkovChainNode node in chain.Nodes)
        {
            Assert.True(nodeKeys.Add(node.Key), $"Дубликат состояния: {node.Key}");
            Assert.True(node.TotalWeight > 0);
        }
    }
}