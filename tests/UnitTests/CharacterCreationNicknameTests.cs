using System;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Professions;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CharacterCreationNicknameTests
{
    [Theory]
    [InlineData("  Иван  ", "Иван")]
    [InlineData("DartPower", "DartPower")]
    [InlineData("  Dart   Power  ", "Dart Power")]
    public void Normalize_TrimsAndCollapsesWhitespace(string raw, string expected)
    {
        NicknameNormalization result = NicknameRules.Normalize(raw);
        Assert.Equal(expected, result.Normalized);
        Assert.False(result.UsedDefault);
        Assert.False(result.HadForbiddenCharacters);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t  ")]
    public void Normalize_EmptyInputFallsBackToDefault(string? raw)
    {
        NicknameNormalization result = NicknameRules.Normalize(raw);
        Assert.True(result.UsedDefault);
        Assert.Equal(NicknameRules.DefaultNickname, result.Normalized);
        Assert.Contains(NicknameRules.DefaultNickname, result.Message);
    }

    [Theory]
    [InlineData("Dart<Power>", "DartPower")]
    [InlineData("Иван|Петров", "ИванПетров")]
    [InlineData("bad/name\\x", "badnamex")]
    public void Normalize_RemovesForbiddenCharactersAndMarksThem(string raw, string expected)
    {
        NicknameNormalization result = NicknameRules.Normalize(raw);
        Assert.Equal(expected, result.Normalized);
        Assert.True(result.HadForbiddenCharacters);
        Assert.False(result.UsedDefault);
    }

    [Fact]
    public void Normalize_TruncatesToMaxLengthAndAllowsPunctuation()
    {
        string longName = new string('А', NicknameRules.MaxLength + 8);
        NicknameNormalization truncated = NicknameRules.Normalize(longName);
        Assert.Equal(NicknameRules.MaxLength, truncated.Normalized.Length);
        Assert.True(truncated.WasTruncated);

        NicknameNormalization allowed = NicknameRules.Normalize("Пилот_7-А.О'Нил");
        Assert.Equal("Пилот_7-А.О'Нил", allowed.Normalized);
        Assert.False(allowed.HadForbiddenCharacters);
        Assert.False(allowed.WasTruncated);
    }

    [Theory]
    [InlineData("DartPower")]
    [InlineData("dartpower")]
    [InlineData("  DARTPOWER  ")]
    public void Suggestion_DartPowerVariantsOfferMechanicAndCook(string raw)
    {
        NicknameSuggestion? suggestion = NicknameRules.SuggestionFor(raw);
        Assert.NotNull(suggestion);
        Assert.Equal(2, suggestion!.Professions.Count);
        Assert.Contains(ProfessionKind.Mechanic, suggestion.Professions);
        Assert.Contains(ProfessionKind.Cook, suggestion.Professions);
        Assert.True(NicknameRules.IsSpecialNickname(raw));
    }

    [Theory]
    [InlineData("Dart Power")]
    [InlineData("DartPowerX")]
    [InlineData("Пилот")]
    public void Suggestion_RejectsOtherNicknames(string raw)
    {
        Assert.Null(NicknameRules.SuggestionFor(raw));
        Assert.False(NicknameRules.IsSpecialNickname(raw));
    }

    [Fact]
    public void Suggestion_IsNeverAutoSelectedAndBonusOnlyForSuggestedProfessions()
    {
        var setup = NewGameSetup.CreateDefault();
        setup.SetNickname("  dartpower ");
        Assert.Equal(ProfessionKind.Pilot, setup.Profession);
        Assert.False(setup.AcceptNicknameBonus);
        Assert.False(setup.CanAcceptNicknameBonus);
        Assert.Empty(setup.BonusEquipment);

        Assert.False(setup.SetNicknameBonus(true));
        Assert.False(setup.AcceptNicknameBonus);

        Assert.True(setup.SelectProfession(ProfessionKind.Mechanic));
        Assert.True(setup.CanAcceptNicknameBonus);
        Assert.True(setup.SelectProfession(ProfessionKind.Cook));
        Assert.True(setup.CanAcceptNicknameBonus);
        Assert.True(setup.SetNicknameBonus(true));
        Assert.NotEmpty(setup.BonusEquipment);

        // Смена профессии на непредложенную снимает бонус.
        Assert.True(setup.SelectProfession(ProfessionKind.Pilot));
        Assert.False(setup.AcceptNicknameBonus);
        Assert.Empty(setup.BonusEquipment);
    }

    [Fact]
    public void Suggestion_ForbiddenCharactersPreventSpecialNicknameAndBonusMatchesCore()
    {
        Assert.Equal("DartPower", NicknameRules.Normalize("Dart<Power>").Normalized);
        Assert.Null(NicknameRules.SuggestionFor("Dart<Power>"));

        var setup = NewGameSetup.CreateDefault();
        setup.SetNickname("DartPower");
        setup.SelectProfession(ProfessionKind.Cook);
        setup.SetNicknameBonus(true);
        Assert.Contains(setup.BonusEquipment, item => item.ItemId == ItemDefs.SaltId);
        Assert.Equal(NicknameEasterEgg.BonusEquipmentFor(ProfessionKind.Cook).Count, setup.BonusEquipment.Count);
    }
}
