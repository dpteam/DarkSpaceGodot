using System;
using System.Collections.Generic;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Professions;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class ProfessionNicknameTests
{
    [Theory]
    [InlineData("DartPower")]
    [InlineData("dartpower")]
    [InlineData("DARTPOWER")]
    [InlineData("  DartPower  ")]
    public void Nickname_MatchesCaseAndOuterWhitespace(string nickname)
    {
        Assert.True(NicknameEasterEgg.IsMatch(nickname));
    }

    [Theory]
    [InlineData("Dart Power")]
    [InlineData("DartPowerX")]
    [InlineData("Dart-Power")]
    [InlineData("")]
    [InlineData(null)]
    public void Nickname_RejectsInternalSpacesAndOtherInput(string? nickname)
    {
        Assert.False(NicknameEasterEgg.IsMatch(nickname));
    }

    [Fact]
    public void Nickname_NormalizeTrimsOnlyOuterWhitespace()
    {
        Assert.Equal("DartPower", NicknameEasterEgg.Normalize("  DartPower "));
        Assert.Equal("Dart Power", NicknameEasterEgg.Normalize(" Dart Power "));
        Assert.Equal(string.Empty, NicknameEasterEgg.Normalize(null));
    }

    [Fact]
    public void Nickname_SuggestReturnsMechanicAndCookWithoutSelecting()
    {
        NicknameSuggestion? suggestion = NicknameEasterEgg.Suggest("dartpower");
        Assert.NotNull(suggestion);
        Assert.Equal(2, suggestion!.Professions.Count);
        Assert.Contains(ProfessionKind.Mechanic, suggestion.Professions);
        Assert.Contains(ProfessionKind.Cook, suggestion.Professions);
        Assert.NotEmpty(suggestion.Greeting);
        Assert.NotEmpty(suggestion.Lines);
        Assert.NotEmpty(suggestion.BonusEquipment);

        ProfessionState state = ProfessionState.CreateEmpty();
        Assert.Null(state.Profession);
    }

    [Fact]
    public void Nickname_SuggestReturnsNullForOrdinaryNickname()
    {
        Assert.Null(NicknameEasterEgg.Suggest("ОбычныйПилот"));
        Assert.Null(NicknameEasterEgg.Suggest(null));
    }

    [Fact]
    public void Nickname_BonusEquipmentDiffersPerProfession()
    {
        IReadOnlyList<ProfessionItem> mechanic = NicknameEasterEgg.BonusEquipmentFor(ProfessionKind.Mechanic);
        IReadOnlyList<ProfessionItem> cook = NicknameEasterEgg.BonusEquipmentFor(ProfessionKind.Cook);
        IReadOnlyList<ProfessionItem> pilot = NicknameEasterEgg.BonusEquipmentFor(ProfessionKind.Pilot);

        Assert.Contains(mechanic, item => item.ItemId == ItemDefs.MultitoolMkIIId);
        Assert.Contains(cook, item => item.ItemId == ItemDefs.SaltId);
        Assert.Empty(pilot);
    }
}