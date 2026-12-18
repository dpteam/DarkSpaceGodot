using System;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Политика видимости HUD хаба станции: модалки прячут карточки и подсказки, а карточка станции
/// не висит на экране вечно. Плюс расчёт пиксельной ширины переноса для 3D-вывесок мега-хаба.
/// </summary>
public class HubHudChromeTests
{
    private const ulong BaseWorld = 0x4F4459414C555441UL; // "ODYALUTA"

    [Fact]
    public void AmbientChrome_HiddenWhileAnyModalIsOpen()
    {
        Assert.True(HubHudChromePolicy.AmbientChromeVisible(hubRoam: true, modalOpen: false));
        Assert.False(HubHudChromePolicy.AmbientChromeVisible(hubRoam: true, modalOpen: true));
        Assert.False(HubHudChromePolicy.AmbientChromeVisible(hubRoam: false, modalOpen: false));
        Assert.False(HubHudChromePolicy.AmbientChromeVisible(hubRoam: false, modalOpen: true));
    }

    [Fact]
    public void StationCard_FullThenCompactThenHidden()
    {
        Assert.Equal(HubStationCardLevel.Full, HubHudChromePolicy.ResolveStationCard(true, 0.0));
        Assert.Equal(HubStationCardLevel.Full, HubHudChromePolicy.ResolveStationCard(
            true,
            HubHudChromePolicy.StationCardCompactAfterSeconds - 0.01));
        Assert.Equal(HubStationCardLevel.Compact, HubHudChromePolicy.ResolveStationCard(
            true,
            HubHudChromePolicy.StationCardCompactAfterSeconds));
        Assert.Equal(HubStationCardLevel.Compact, HubHudChromePolicy.ResolveStationCard(
            true,
            HubHudChromePolicy.StationCardHideAfterSeconds - 0.01));
        Assert.Equal(HubStationCardLevel.Hidden, HubHudChromePolicy.ResolveStationCard(
            true,
            HubHudChromePolicy.StationCardHideAfterSeconds));
    }

    [Fact]
    public void StationCard_HiddenUnderModalEvenWhenPlayerJustActed()
    {
        Assert.Equal(HubStationCardLevel.Hidden, HubHudChromePolicy.ResolveStationCard(false, 0.0));
        Assert.Equal(HubStationCardLevel.Hidden, HubHudChromePolicy.ResolveStationCard(false, double.NaN));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-5.0)]
    public void NormalizeIdleSeconds_TreatsInvalidInputAsNoIdle(double value)
    {
        Assert.Equal(0.0, HubHudChromePolicy.NormalizeIdleSeconds(value));
        Assert.Equal(HubStationCardLevel.Full, HubHudChromePolicy.ResolveStationCard(true, value));
    }

    [Fact]
    public void NormalizeIdleSeconds_ClampsToDay()
    {
        Assert.Equal(
            HubHudChromePolicy.MaxIdleSeconds,
            HubHudChromePolicy.NormalizeIdleSeconds(HubHudChromePolicy.MaxIdleSeconds * 10.0));
    }

    [Fact]
    public void IdleTracker_AccumulatesAndActivityResets()
    {
        var tracker = new HubChromeIdleTracker();
        tracker.Tick(5.0);
        tracker.Tick(7.0);
        Assert.Equal(12.0, tracker.IdleSeconds);

        tracker.NotifyActivity();
        Assert.Equal(0.0, tracker.IdleSeconds);

        tracker.Tick(-3.0);
        tracker.Tick(double.NaN);
        Assert.Equal(0.0, tracker.IdleSeconds);

        tracker.Tick(HubHudChromePolicy.MaxIdleSeconds * 4.0);
        Assert.Equal(HubHudChromePolicy.MaxIdleSeconds, tracker.IdleSeconds);
    }

    [Fact]
    public void SignMetrics_ConvertsMetersToPixelWrapWidth()
    {
        // Табличка шириной 2 м при 0.0034 м/пиксель — это 588 пикселей текста, а не 2 пикселя.
        float width = HubSignMetrics.WrapWidthPixels(2.0f, 0.0034f, 30);
        Assert.InRange(width, 588.0f, 588.3f);
        Assert.True(width > 30.0f);
    }

    [Fact]
    public void SignMetrics_ClampsTinyAndInvalidValues()
    {
        Assert.Equal(
            30.0f * HubSignMetrics.MinWrapCharacters,
            HubSignMetrics.WrapWidthPixels(0.01f, 0.0034f, 30));
        Assert.Equal(0.0f, HubSignMetrics.WrapWidthPixels(0.0f, 0.0034f, 30));
        Assert.Equal(0.0f, HubSignMetrics.WrapWidthPixels(-1.0f, 0.0034f, 30));
        Assert.Equal(0.0f, HubSignMetrics.WrapWidthPixels(float.NaN, 0.0034f, 30));
        Assert.Equal(0.0f, HubSignMetrics.WrapWidthPixels(2.0f, 0.0f, 30));
        Assert.Equal(0.0f, HubSignMetrics.WrapWidthPixels(2.0f, float.PositiveInfinity, 30));
        Assert.Equal(0.0f, HubSignMetrics.WrapWidthPixels(2.0f, 0.0034f, 0));
    }

    [Fact]
    public void SignMetrics_HubRoomSignsWrapAsReadableLinesNotOneLetterColumns()
    {
        MegaStationPlan plan = MegaStationGenerator.Generate(new MegaStationRequest
        {
            WorldSeed = BaseWorld,
            GalaxyIndex = 0,
            SystemIndex = 7,
            StationIndex = StationMegaIntegration.StartingStationIndex,
            Tier = MegaStationTier.Grand,
        });
        MegaHubLayout layout = MegaHubLayoutBuilder.Build(plan, new MegaHubLayoutOptions());

        const float pixelSize = 0.0034f;
        const int fontSize = 30;
        // Средняя ширина заглавной кириллической литеры при кегле 30 — около 0.55 кегля.
        const float averageCharWidth = fontSize * 0.55f;

        Assert.NotEmpty(layout.Pockets);
        foreach (MegaHubPocketSpec pocket in layout.Pockets)
        {
            float worldWidth = Math.Max(1.4f, (pocket.SharedSide is MegaHubPocketSide.North or MegaHubPocketSide.South
                ? pocket.Rect.Width
                : pocket.Rect.Depth) - 0.45f);
            float wrapWidth = HubSignMetrics.WrapWidthPixels(worldWidth, pixelSize, fontSize);

            // Регресс: раньше в Label3D.Width уходили метры, и в строку помещалось меньше одного символа.
            Assert.True(wrapWidth > worldWidth);
            Assert.True(wrapWidth / averageCharWidth >= 6.0f, $"{pocket.Code}: слишком узкая строка вывески");
        }
    }
}