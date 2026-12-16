using System;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты чистого форматирования подписей/дистанций/тостов диковинок космоса.</summary>
public sealed class CuriosityUiModelTests
{
    [Fact]
    public void EnumLabels_AreNonEmpty_AndDistinctPerValue()
    {
        foreach (CuriosityRarity rarity in Enum.GetValues<CuriosityRarity>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CuriosityUiText.RarityLabel(rarity)));
        }

        foreach (CuriosityDanger danger in Enum.GetValues<CuriosityDanger>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CuriosityUiText.DangerLabel(danger)));
        }

        foreach (CuriosityKind kind in Enum.GetValues<CuriosityKind>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CuriosityUiText.KindLabel(kind)));
        }

        foreach (CuriosityRewardKind reward in Enum.GetValues<CuriosityRewardKind>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CuriosityUiText.RewardKindLabel(reward)));
        }

        Assert.Equal("Обычная", CuriosityUiText.RarityLabel(CuriosityRarity.Common));
        Assert.Equal("Редкая", CuriosityUiText.RarityLabel(CuriosityRarity.Rare));
        Assert.Equal("Легендарная", CuriosityUiText.RarityLabel(CuriosityRarity.Legendary));
    }

    [Fact]
    public void TypeTitles_CoverWholeCatalog_AndFallbackForUnknown()
    {
        foreach (SpaceCuriosityDefinition definition in CuriosityCatalog.SpaceObjects)
        {
            string title = CuriosityUiText.TypeTitle(definition.Id);
            Assert.False(string.IsNullOrWhiteSpace(title));
            Assert.NotEqual(definition.Id, title);
        }

        foreach (PlanetCuriosityDefinition definition in CuriosityCatalog.PlanetAnomalies)
        {
            string title = CuriosityUiText.TypeTitle(definition.Id);
            Assert.False(string.IsNullOrWhiteSpace(title));
            Assert.NotEqual(definition.Id, title);
        }

        Assert.Equal("custom_id", CuriosityUiText.TypeTitle("custom_id"));
        Assert.Equal("Диковинка", CuriosityUiText.TypeTitle(string.Empty));
    }

    [Fact]
    public void FormatDistanceAu_UsesKmAndAuRules_AndInvalidMarker()
    {
        Assert.Equal("1.5 км", CuriosityUiText.FormatDistanceAu(1.0e-8));
        Assert.Equal("14960 км", CuriosityUiText.FormatDistanceAu(1.0e-4));
        Assert.Equal("1.000 а.е.", CuriosityUiText.FormatDistanceAu(1.0));
        Assert.Equal("15.00 а.е.", CuriosityUiText.FormatDistanceAu(15.0));
        Assert.Equal("—", CuriosityUiText.FormatDistanceAu(-1.0));
        Assert.Equal("—", CuriosityUiText.FormatDistanceAu(double.NaN));
        Assert.Equal("—", CuriosityUiText.FormatDistanceAu(double.PositiveInfinity));
    }

    [Fact]
    public void MarkerLabel_AndMapLines_ContainNameAndMetadata()
    {
        CuriosityInstance instance = CuriosityTestKit.FindAnySpaceInstance();
        string marker = CuriosityUiText.FormatMarkerLabel(instance.Name, 2.5);
        Assert.Contains(instance.Name, marker, StringComparison.Ordinal);
        Assert.Contains("2.500 а.е.", marker, StringComparison.Ordinal);
        Assert.Equal("2.500 а.е.", CuriosityUiText.FormatMarkerLabel(string.Empty, 2.5));

        string typeLine = CuriosityUiText.FormatTypeLine(instance);
        Assert.Contains(CuriosityUiText.TypeTitle(instance.TypeId), typeLine, StringComparison.Ordinal);
        Assert.Contains(CuriosityUiText.KindLabel(instance.Kind), typeLine, StringComparison.Ordinal);

        string rarityLine = CuriosityUiText.FormatRarityLine(instance);
        Assert.Contains(CuriosityUiText.RarityLabel(instance.Rarity), rarityLine, StringComparison.Ordinal);
        Assert.Contains(CuriosityUiText.DangerLabel(instance.Danger), rarityLine, StringComparison.Ordinal);
    }

    [Fact]
    public void ScanToast_DistinguishesDiscoveryAndRescan()
    {
        CuriosityInstance instance = CuriosityTestKit.FindAnySpaceInstance();
        var first = new CuriosityScanResult(instance.Id, true, 1, instance.RewardKind, instance.RewardText);
        var repeat = new CuriosityScanResult(instance.Id, false, 3, instance.RewardKind, instance.RewardText);

        string firstToast = CuriosityUiText.FormatScanToast(instance, first);
        Assert.Contains("ОТКРЫТО:", firstToast, StringComparison.Ordinal);
        Assert.Contains(instance.Name, firstToast, StringComparison.Ordinal);
        Assert.Contains(instance.RewardText, firstToast, StringComparison.Ordinal);

        string repeatToast = CuriosityUiText.FormatScanToast(instance, repeat);
        Assert.Contains("ПОВТОРНЫЙ СКАН:", repeatToast, StringComparison.Ordinal);
        Assert.Contains("×3", repeatToast, StringComparison.Ordinal);
        Assert.Contains(instance.RewardText, repeatToast, StringComparison.Ordinal);

        Assert.Equal("ОТКРЫТО: " + instance.Name, CuriosityUiText.FormatScanShortMessage(instance, first));
        Assert.Contains("×3", CuriosityUiText.FormatScanShortMessage(instance, repeat), StringComparison.Ordinal);
    }

    [Fact]
    public void MapFilterLabels_AndStatus_AreCovered()
    {
        foreach (CuriosityMapFilter filter in Enum.GetValues<CuriosityMapFilter>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CuriosityUiText.FormatMapFilterLabel(filter)));
        }

        Assert.Equal("все", CuriosityUiText.FormatMapFilterLabel(CuriosityMapFilter.All));
        Assert.Equal("открыто", CuriosityUiText.FormatStatusLabel(true));
        Assert.Equal("не открыто", CuriosityUiText.FormatStatusLabel(false));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => CuriosityUiText.FormatTypeLine(null!));
        Assert.Throws<ArgumentNullException>(() => CuriosityUiText.FormatRarityLine(null!));
        CuriosityInstance instance = CuriosityTestKit.FindAnySpaceInstance();
        Assert.Throws<ArgumentNullException>(() => CuriosityUiText.FormatScanToast(null!, new CuriosityScanResult(1, true, 1, CuriosityRewardKind.Joke, "x")));
        Assert.Throws<ArgumentNullException>(() => CuriosityUiText.FormatScanToast(instance, null!));
        Assert.Throws<ArgumentNullException>(() => CuriosityUiText.FormatScanShortMessage(null!, new CuriosityScanResult(1, true, 1, CuriosityRewardKind.Joke, "x")));
        Assert.Throws<ArgumentNullException>(() => CuriosityUiText.FormatScanShortMessage(instance, null!));
    }
}
