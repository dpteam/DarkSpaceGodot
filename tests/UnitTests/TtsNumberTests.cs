using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class TtsNumberTests
{
    [Theory]
    [InlineData("0", "ноль")]
    [InlineData("7", "семь")]
    [InlineData("19", "девятнадцать")]
    [InlineData("21", "двадцать один")]
    [InlineData("100", "сто")]
    [InlineData("101", "сто один")]
    [InlineData("1000", "одна тысяча")]
    [InlineData("2000", "две тысячи")]
    [InlineData("5000", "пять тысяч")]
    [InlineData("1000000", "один миллион")]
    [InlineData("2000000", "два миллиона")]
    [InlineData("5000000", "пять миллионов")]
    [InlineData("1234567", "один миллион двести тридцать четыре тысячи пятьсот шестьдесят семь")]
    [InlineData("007", "ноль ноль семь")]
    public void RussianInteger_IsSpelledInWords(string digits, string expected)
    {
        Assert.Equal(expected, TtsNumberText.SpellInteger(digits, russian: true));
    }

    [Theory]
    [InlineData("0", "zero")]
    [InlineData("21", "twenty one")]
    [InlineData("100", "one hundred")]
    [InlineData("101", "one hundred one")]
    [InlineData("1000", "one thousand")]
    [InlineData("2000", "two thousand")]
    [InlineData("1234567", "one million two hundred thirty four thousand five hundred sixty seven")]
    [InlineData("007", "zero zero seven")]
    public void EnglishInteger_IsSpelledInWords(string digits, string expected)
    {
        Assert.Equal(expected, TtsNumberText.SpellInteger(digits, russian: false));
    }

    [Fact]
    public void Expand_ReplacesIntegersAndSimpleDecimals()
    {
        Assert.Equal(
            "Топливо: сто двадцать три",
            TtsNumberText.Expand("Топливо: 123", SpeechLanguage.Russian));
        Assert.Equal(
            "Курс три точка пять",
            TtsNumberText.Expand("Курс 3.5", SpeechLanguage.Russian));
        Assert.Equal(
            "Курс три точка пять",
            TtsNumberText.Expand("Курс 3,5", SpeechLanguage.Russian));
        Assert.Equal(
            "wire three point five",
            TtsNumberText.Expand("wire 3.5", SpeechLanguage.English));
    }

    [Fact]
    public void Expand_DoesNotChangeTextWithoutDigits()
    {
        Assert.Equal("Топливо на исходе.", TtsNumberText.Expand("Топливо на исходе.", SpeechLanguage.Russian));
        Assert.Equal(string.Empty, TtsNumberText.Expand(null, SpeechLanguage.Auto));
    }

    [Fact]
    public void Render_RussianPhraseWithDigitsHasPhonemes()
    {
        SpeechResult result = SpeechSynth.Render(SpeechRequest.FromText("1000 кредитов"));
        Assert.Equal(SpeechLanguage.Russian, result.Language);
        Assert.True(result.PhonemeCount > 0);
        Assert.True(result.DurationSeconds > 0.2);
        Assert.True(result.Audio.Rms() > 0.001f);
    }

    [Fact]
    public void Render_DigitsOnlyIsDetectedAsRussianAndVoiced()
    {
        SpeechResult result = SpeechSynth.Render(SpeechRequest.FromText("42"));
        Assert.Equal(SpeechLanguage.Russian, result.Language);
        Assert.True(result.PhonemeCount > 0);
        Assert.True(result.Frames > 0);
    }

    [Fact]
    public void Render_ExplicitEnglishDigitsUseEnglishWords()
    {
        SpeechResult result = SpeechSynth.Render(new SpeechRequest
        {
            Text = "42",
            Language = SpeechLanguage.English,
        });
        Assert.Equal(SpeechLanguage.English, result.Language);
        Assert.True(result.PhonemeCount > 0);
    }
}