using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class TtsPhonemeTests
{
    private static string Codes(IEnumerable<PhonemeToken> tokens)
        => string.Join(" ", tokens.Select(t => t.Phoneme.Code));

    private static string WordCodes(IEnumerable<PhonemeToken> tokens)
        => string.Join(" ", tokens.Where(t => !t.IsPause).Select(t => t.Phoneme.Code));

    [Fact]
    public void PhonemeSet_ContainsEnglishAndRussianVowels()
    {
        Assert.True(PhonemeSet.TryGet("i", out Phoneme i));
        Assert.True(PhonemeSet.TryGet("æ", out Phoneme ae));
        Assert.True(PhonemeSet.TryGet("ɨ", out Phoneme yery));
        Assert.Equal(PhonemeKind.Vowel, i.Kind);
        Assert.Equal(PhonemeKind.Vowel, ae.Kind);
        Assert.Equal(PhonemeKind.Vowel, yery.Kind);
        Assert.True(i.F2 > i.F1);
    }

    [Fact]
    public void PhonemeSet_AliasesResolve()
    {
        Assert.Same(PhonemeSet.Get("ʃ"), PhonemeSet.Get("sh"));
        Assert.Same(PhonemeSet.Get("tʃ"), PhonemeSet.Get("ch"));
        Assert.Same(PhonemeSet.Get("ɪ"), PhonemeSet.Get("I"));
        Assert.Same(PhonemeSet.Get("ɡ"), PhonemeSet.Get("g"));
        Assert.Equal("ts", PhonemeSet.Get("c").Code);
    }

    [Fact]
    public void PhonemeSet_SoftVariantsAreBrighterAndMarked()
    {
        Phoneme hard = PhonemeSet.Get("p");
        Phoneme soft = PhonemeSet.Get("pʲ");
        Assert.True(soft.Soft);
        Assert.True(soft.F2 > hard.F2);
        Assert.EndsWith("ʲ", soft.Code, StringComparison.Ordinal);
        Assert.Same(soft, PhonemeSet.Get("p'"));
    }

    [Fact]
    public void PhonemeSet_AllDefinitionsHaveValidRanges()
    {
        Assert.True(PhonemeSet.Count >= 50);
        foreach (Phoneme p in PhonemeSet.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Code));
            Assert.True(p.BaseDurationSeconds > 0f);
            Assert.True(p.Amplitude >= 0f && p.Amplitude <= 1f);
            if (!p.IsPause)
            {
                Assert.True(p.F1 > 0f);
                Assert.True(p.F2 > p.F1);
                Assert.True(p.F3 > p.F2);
                Assert.True(p.F4 >= p.F3);
            }
        }

        Assert.True(PhonemeSet.WordGap.IsPause);
        Assert.True(PhonemeSet.LongPause.IsPause);
        Assert.Equal(0f, PhonemeSet.WordGap.Amplitude);
        Assert.True(PhonemeSet.LongPause.BaseDurationSeconds > PhonemeSet.WordGap.BaseDurationSeconds);
    }

    [Fact]
    public void Parser_ParsesSimplePhonemes()
    {
        PhonemeParseResult result = PhonemeString.Parse("h ɛ l oʊ");
        Assert.True(result.Success);
        Assert.Equal("h ɛ l oʊ", Codes(result.Tokens));
    }

    [Fact]
    public void Parser_StressAndLengthMarks()
    {
        PhonemeParseResult result = PhonemeString.Parse("aˈaː");
        Assert.Equal(2, result.Tokens.Count);
        Assert.Equal(0, result.Tokens[0].Stress);
        Assert.Equal(1, result.Tokens[1].Stress);
        Assert.Equal(2f, result.Tokens[1].LengthFactor);
    }

    [Fact]
    public void Parser_PalatalizationApostrophe()
    {
        PhonemeParseResult result = PhonemeString.Parse("m'a");
        Assert.Equal("mʲ a", Codes(result.Tokens));
        Assert.True(result.Tokens[0].Phoneme.Soft);
    }

    [Fact]
    public void Parser_ExplicitWordGapAndPunctuation()
    {
        PhonemeParseResult gaps = PhonemeString.Parse("a _ b");
        Assert.Equal(3, gaps.Tokens.Count);
        Assert.True(gaps.Tokens[1].IsPause);

        PhonemeParseResult punctuation = PhonemeString.Parse("a, b. d");
        Assert.Equal(2, punctuation.Tokens.Count(t => t.IsPause));
        Assert.Equal("a b d", WordCodes(punctuation.Tokens));
        Assert.Contains(punctuation.Tokens, t => t.Phoneme.Code == ".");
        Assert.Contains(punctuation.Tokens, t => t.Phoneme.Code == ",");

        PhonemeParseResult longPause = PhonemeString.Parse("a || b");
        Assert.Equal(PhonemeSet.LongPause.Code, longPause.Tokens[1].Phoneme.Code);
        Assert.Equal(2f, longPause.Tokens[1].LengthFactor);
    }

    [Fact]
    public void Parser_UnknownReportsErrorOnlyInStrictMode()
    {
        PhonemeParseResult strict = PhonemeString.Parse("a ☃ b", strict: true);
        Assert.False(strict.Success);
        Assert.NotEmpty(strict.Errors);
        Assert.Equal("a b", Codes(strict.Tokens));

        PhonemeParseResult lenient = PhonemeString.Parse("a ☃ b");
        Assert.True(lenient.Success);
        Assert.Equal("a b", Codes(lenient.Tokens));
    }

    [Fact]
    public void Parser_EmptyAndNullAreEmpty()
    {
        Assert.True(PhonemeString.Parse(null).IsEmpty);
        Assert.True(PhonemeString.Parse(string.Empty).IsEmpty);
        Assert.True(PhonemeString.Parse("   ").IsEmpty);
    }

    [Fact]
    public void English_Digraphs()
    {
        Assert.StartsWith("ʃ", WordCodes(EnglishTextToPhonemes.ToTokens("ship")), StringComparison.Ordinal);
        Assert.StartsWith("tʃ", WordCodes(EnglishTextToPhonemes.ToTokens("chop")), StringComparison.Ordinal);
        Assert.StartsWith("θ", WordCodes(EnglishTextToPhonemes.ToTokens("thing")), StringComparison.Ordinal);
        Assert.StartsWith("f", WordCodes(EnglishTextToPhonemes.ToTokens("phone")), StringComparison.Ordinal);
        Assert.Equal("n aɪ t", WordCodes(EnglishTextToPhonemes.ToTokens("knight")));
    }

    [Fact]
    public void English_SilentFinalE()
    {
        Assert.Equal("m eɪ k", WordCodes(EnglishTextToPhonemes.ToTokens("make")));
        Assert.Equal("f oʊ n", WordCodes(EnglishTextToPhonemes.ToTokens("phone")));
    }

    [Fact]
    public void English_ExceptionWords()
    {
        Assert.Equal("ð ə", WordCodes(EnglishTextToPhonemes.ToTokens("the")));
        Assert.Equal("w ʌ n", WordCodes(EnglishTextToPhonemes.ToTokens("one")));
        Assert.Equal("j u", WordCodes(EnglishTextToPhonemes.ToTokens("you")));
        Assert.Equal("s ɛ d", WordCodes(EnglishTextToPhonemes.ToTokens("said")));
    }

    [Fact]
    public void English_WordsGetBoundariesAndStress()
    {
        IReadOnlyList<PhonemeToken> tokens = EnglishTextToPhonemes.ToTokens("dark space");
        Assert.Equal("d ɑ r k s p eɪ s", WordCodes(tokens));
        Assert.Contains(tokens, t => t.IsPause);
        Assert.Equal(2, tokens.Count(t => t.Stress == 1));
        Assert.Contains(tokens, t => t.Phoneme.Code == "eɪ");
    }

    [Fact]
    public void English_PunctuationAddsPauses()
    {
        IReadOnlyList<PhonemeToken> tokens = EnglishTextToPhonemes.ToTokens("hello. dark");
        Assert.Contains(tokens, t => t.Phoneme.Code == ".");
        Assert.DoesNotContain(tokens, t => t.Phoneme.Code == "_");
        Assert.Empty(EnglishTextToPhonemes.ToTokens(null));
        Assert.Empty(EnglishTextToPhonemes.ToTokens("   "));
    }

    [Fact]
    public void Russian_BasicWord()
    {
        IReadOnlyList<PhonemeToken> tokens = RussianTransliterator.ToTokens("привет");
        Assert.Equal("p rʲ i vʲ ɛ t", WordCodes(tokens));
        Assert.Equal(1, tokens.First(t => t.Phoneme.IsVowel).Stress);

        IReadOnlyList<PhonemeToken> punctuation = RussianTransliterator.ToTokens("привет, мир!");
        Assert.Contains(punctuation, t => t.Phoneme.Code == ",");
        Assert.Contains(punctuation, t => t.Phoneme.Code == ".");
        Assert.Equal(2, punctuation.Count(t => t.Stress == 1));
        Assert.Empty(RussianTransliterator.ToTokens(null));
    }

    [Fact]
    public void Russian_SoftSignPalatalizes()
    {
        Assert.Equal("s o lʲ", WordCodes(RussianTransliterator.ToTokens("соль")));
    }

    [Fact]
    public void Russian_SoftVowelAfterConsonantDoesNotAddJ()
    {
        Assert.Equal("mʲ a s o", WordCodes(RussianTransliterator.ToTokens("мясо")));
    }

    [Fact]
    public void Russian_SoftVowelAtWordStartAddsJ()
    {
        Assert.Equal("j a m a", WordCodes(RussianTransliterator.ToTokens("яма")));
    }

    [Fact]
    public void Russian_SchAndChe()
    {
        IReadOnlyList<PhonemeToken> schuka = RussianTransliterator.ToTokens("щука");
        Assert.Equal("ɕ u k a", WordCodes(schuka));
        Assert.Equal(2f, schuka.First(t => t.Phoneme.Code == "ɕ").LengthFactor);
        Assert.Equal("tɕ a s", WordCodes(RussianTransliterator.ToTokens("час")));
    }
}