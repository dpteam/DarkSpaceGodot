using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Audio.Tts;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class VoiceChatterTests
{
    [Fact]
    public void Stream_SameSeed_ProducesSameSequence()
    {
        var a = new VoiceChatterStream(0x1234UL, cultureIndex: 3);
        var b = new VoiceChatterStream(0x1234UL, cultureIndex: 3);

        for (int i = 0; i < 16; i++)
        {
            VoiceChatterPhrase pa = a.NextPhrase();
            VoiceChatterPhrase pb = b.NextPhrase();
            Assert.Equal(pa.Text, pb.Text);
            Assert.Equal(pa.Kind, pb.Kind);
            Assert.Equal(pa.PauseAfterSeconds, pb.PauseAfterSeconds);
        }

        Assert.Equal(16, a.Count);
        Assert.Equal(16, b.Count);
    }

    [Fact]
    public void Stream_DifferentSeeds_Diverge()
    {
        var a = new VoiceChatterStream(1UL);
        var b = new VoiceChatterStream(2UL);
        var textsA = Enumerable.Range(0, 12).Select(_ => a.NextPhrase().Text).ToList();
        var textsB = Enumerable.Range(0, 12).Select(_ => b.NextPhrase().Text).ToList();
        Assert.NotEqual(textsA, textsB);
    }

    [Fact]
    public void Stream_ZeroSeed_EqualsRootSeed()
    {
        var zero = new VoiceChatterStream(0UL);
        var root = new VoiceChatterStream(TtsSeeds.Root);
        for (int i = 0; i < 8; i++)
        {
            Assert.Equal(root.NextPhrase(), zero.NextPhrase());
        }
    }

    [Fact]
    public void Stream_CyclesAllPhraseKinds()
    {
        var stream = new VoiceChatterStream(42UL);
        var kinds = new HashSet<VoiceChatterKind>();
        for (int i = 0; i < 12; i++)
        {
            kinds.Add(stream.NextPhrase().Kind);
        }

        Assert.Contains(VoiceChatterKind.Placeholder, kinds);
        Assert.Contains(VoiceChatterKind.Markov, kinds);
        Assert.Contains(VoiceChatterKind.GameWords, kinds);
    }

    [Fact]
    public void Stream_PhrasesAreSanitizedBoundedAndHaveNoTemplateArtifacts()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var stream = new VoiceChatterStream(seed, (int)(seed % 20));
            for (int i = 0; i < 20; i++)
            {
                VoiceChatterPhrase phrase = stream.NextPhrase();
                Assert.False(string.IsNullOrWhiteSpace(phrase.Text));
                Assert.True(phrase.Text.Length <= VoiceChatterStream.MaxPhraseLength, phrase.Text);
                Assert.Equal(TtsNoticePolicy.Sanitize(phrase.Text), phrase.Text);
                Assert.DoesNotContain('\n', phrase.Text);
                Assert.DoesNotContain('\r', phrase.Text);
                Assert.DoesNotContain('\t', phrase.Text);
                Assert.DoesNotContain("{s}", phrase.Text, StringComparison.Ordinal);
                Assert.DoesNotContain("{v}", phrase.Text, StringComparison.Ordinal);
                Assert.DoesNotContain("{o}", phrase.Text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Stream_PausesAreSmallFiniteAndRounded()
    {
        var stream = new VoiceChatterStream(777UL);
        for (int i = 0; i < 60; i++)
        {
            VoiceChatterPhrase phrase = stream.NextPhrase();
            Assert.True(double.IsFinite(phrase.PauseAfterSeconds));
            Assert.InRange(
                phrase.PauseAfterSeconds,
                VoiceChatterStream.MinPauseSeconds - 0.0005,
                VoiceChatterStream.MaxPauseSeconds + 0.0005);
            Assert.Equal(Math.Round(phrase.PauseAfterSeconds, 3), phrase.PauseAfterSeconds);
        }
    }

    [Fact]
    public void GameWordsPhrase_UsesWordsFromGamePool()
    {
        var stream = new VoiceChatterStream(0xCAFEUL);
        var pool = VoiceChatterStream.GameWordsPool
            .Select(w => w.ToLowerInvariant())
            .ToHashSet();
        int checkedPhrases = 0;
        for (int i = 0; i < 30; i++)
        {
            VoiceChatterPhrase phrase = stream.NextPhrase();
            if (phrase.Kind != VoiceChatterKind.GameWords)
            {
                continue;
            }

            string lower = phrase.Text.ToLowerInvariant();
            Assert.Contains(pool, word => lower.Contains(word, StringComparison.Ordinal));
            checkedPhrases++;
        }

        Assert.True(checkedPhrases >= 5);
    }

    [Fact]
    public void Pools_AreNonEmptyAndGameWordsUnique()
    {
        Assert.NotEmpty(VoiceChatterStream.PlaceholderTemplates);
        Assert.NotEmpty(VoiceChatterStream.GameWordsPool);
        Assert.Equal(
            VoiceChatterStream.GameWordsPool.Count,
            VoiceChatterStream.GameWordsPool.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void MarkovPhrases_AreProducedAndNotPlaceholdersEveryTime()
    {
        var stream = new VoiceChatterStream(0xBEEFUL, cultureIndex: 5);
        int markov = 0;
        for (int i = 0; i < 60; i++)
        {
            if (stream.NextPhrase().Kind == VoiceChatterKind.Markov)
            {
                markov++;
            }
        }

        Assert.True(markov >= 10);
    }

    [Fact]
    public void CultureIndex_IsClampedDeterministically()
    {
        var neg = new VoiceChatterStream(99UL, cultureIndex: -1);
        var pos = new VoiceChatterStream(99UL, cultureIndex: 15);
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(neg.NextPhrase(), pos.NextPhrase());
        }
    }
}
