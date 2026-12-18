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
    public void Expand_SpeaksMinusBeforeNegativeNumbers()
    {
        Assert.Equal("минус сорок два", TtsNumberText.Expand("-42", SpeechLanguage.Russian));
        Assert.Equal(
            "Температура: минус сорок два",
            TtsNumberText.Expand("Температура: -42", SpeechLanguage.Russian));
        Assert.Equal("minus three point five", TtsNumberText.Expand("-3.5", SpeechLanguage.English));
        Assert.Equal("минус семь", TtsNumberText.Expand("\u22127", SpeechLanguage.Russian));

        // Дефис внутри диапазона — разделитель, а не знак минус.
        Assert.Equal(
            "диапазон десять-двадцать",
            TtsNumberText.Expand("диапазон 10-20", SpeechLanguage.Russian));
    }

    [Theory]
    [InlineData("1000000000000000")]
    [InlineData("1000000000000001")]
    [InlineData("9223372036854775807")]
    public void IntegersAboveTrillions_AreReadDigitByDigit_InsteadOfSilence(string digits)
    {
        string russian = TtsNumberText.SpellInteger(digits, russian: true);
        string english = TtsNumberText.SpellInteger(digits, russian: false);
        Assert.False(string.IsNullOrWhiteSpace(russian));
        Assert.False(string.IsNullOrWhiteSpace(english));
        Assert.Equal(TtsNumberText.SpellDigits(digits, russian: true), russian);
        Assert.Equal(TtsNumberText.SpellDigits(digits, russian: false), english);
    }

    [Fact]
    public void Expand_LargeNumberKeepsEveryDigitAndTheRestOfThePhrase()
    {
        string expanded = TtsNumberText.Expand("Баланс: 1000000000000000 кредитов", SpeechLanguage.Russian);
        Assert.DoesNotContain("0", expanded);
        Assert.Contains("ноль", expanded);
        Assert.EndsWith("кредитов", expanded);
    }

    [Fact]
    public void IntegersAtTheRankedBoundary_StillUseTrillions()
    {
        string spoken = TtsNumberText.SpellInteger("999999999999999", russian: true);
        Assert.Contains("триллионов", spoken);
        Assert.Contains("девятьсот девяносто девять", spoken);
    }

    [Fact]
    public void Render_LargeNumberPhraseIsActuallyVoiced()
    {
        SpeechResult withNumber = SpeechSynth.Render(SpeechRequest.FromText("1000000000000000 кредитов"));
        SpeechResult withoutNumber = SpeechSynth.Render(SpeechRequest.FromText("кредитов"));
        Assert.True(
            withNumber.PhonemeCount > withoutNumber.PhonemeCount + 8,
            $"число не озвучено: {withNumber.PhonemeCount} против {withoutNumber.PhonemeCount} фонем");
        Assert.True(withNumber.Audio.Rms() > 0.001f);
    }

    [Fact]
    public void Render_NegativeNumberIsLongerThanPositive()
    {
        SpeechResult negative = SpeechSynth.Render(SpeechRequest.FromText("-42"));
        SpeechResult positive = SpeechSynth.Render(SpeechRequest.FromText("42"));
        Assert.True(negative.PhonemeCount > positive.PhonemeCount);
        Assert.True(negative.DurationSeconds > positive.DurationSeconds);
    }

    [Fact]
    public void Expand_DoesNotChangeTextWithoutDigits()
    {
        Assert.Equal("Топливо на исходе.", TtsNumberText.Expand("Топливо на исходе.", SpeechLanguage.Russian));
        Assert.Equal(string.Empty, TtsNumberText.Expand(null, SpeechLanguage.Auto));
    }

    [Theory]
    [InlineData("1000000000000000")]
    [InlineData("9007199254740993")]
    [InlineData("123456789012345678")]
    public void Integer_BeyondScaleTable_IsReadDigitByDigit(string digits)
    {
        // Регрессия: 10^15 не влезает в таблицу разрядов (единицы…триллионы), и раньше
        // старшие группы молча терялись — «1000000000000000» давало пустую строку.
        string russian = TtsNumberText.SpellInteger(digits, russian: true);
        string english = TtsNumberText.SpellInteger(digits, russian: false);
        Assert.Equal(TtsNumberText.SpellDigits(digits, russian: true), russian);
        Assert.Equal(TtsNumberText.SpellDigits(digits, russian: false), english);
        Assert.NotEmpty(russian);
    }

    [Fact]
    public void Expand_VeryLargeNumber_IsNotSwallowed()
    {
        string expanded = TtsNumberText.Expand("1000000000000000 кредитов", SpeechLanguage.Russian);
        Assert.StartsWith("один ноль ноль", expanded, StringComparison.Ordinal);
        Assert.EndsWith(" кредитов", expanded, StringComparison.Ordinal);
    }

    [Fact]
    public void Expand_MergesDigitGroups_Russian()
    {
        Assert.Equal(
            "одна тысяча двести тридцать четыре точка пять ноль",
            TtsNumberText.Expand("1 234,50", SpeechLanguage.Russian));
        Assert.Equal(
            "один миллион двести тридцать четыре тысячи пятьсот шестьдесят семь",
            TtsNumberText.Expand("1\u00A0234\u00A0567", SpeechLanguage.Russian));
    }

    [Fact]
    public void Expand_MergesDigitGroups_English()
    {
        Assert.Equal(
            "one thousand two hundred thirty four point five zero",
            TtsNumberText.Expand("1,234.50", SpeechLanguage.English));
        Assert.Equal("one million two hundred thirty four thousand five hundred sixty seven",
            TtsNumberText.Expand("1,234,567", SpeechLanguage.English));
    }

    [Fact]
    public void Expand_KeepsShortSeparatorsAsFractions()
    {
        // Запятая с двумя цифрами — дробь, а не разряды; иначе «1,5» читалось бы как «15».
        Assert.Equal("one point five", TtsNumberText.Expand("1,5", SpeechLanguage.English));
        Assert.Equal("three point five zero", TtsNumberText.Expand("3,50", SpeechLanguage.English));
        Assert.Equal("три точка пять", TtsNumberText.Expand("3,5", SpeechLanguage.Russian));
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