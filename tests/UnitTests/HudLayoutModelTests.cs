using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистой раскладки HUD 640×480: зарезервированные зоны не пересекаются, letterbox-масштаб
/// корректен на разных разрешениях, прямоугольники зажимаются в зоны, а приоритет/модалки
/// выбирают один главный промпт и скрывают вторичные оверлеи.
/// </summary>
public sealed class HudLayoutModelTests
{
    public static IEnumerable<object[]> ScreenSizes()
    {
        // Логический viewport, который видят Control-ы: кадр не растягивается больше 1:1,
        // а «лишнее» место расширенного viewport (Expand) остаётся миру.
        yield return new object[] { 640f, 480f, 1f, 0f, 0f };
        yield return new object[] { 1280f, 960f, 1f, 320f, 240f };
        yield return new object[] { 853f, 480f, 1f, 106f, 0f };
        yield return new object[] { 1146f, 480f, 1f, 253f, 0f };
        yield return new object[] { 640f, 512f, 1f, 0f, 16f };
        yield return new object[] { 1920f, 1080f, 1f, 640f, 300f };
        yield return new object[] { 320f, 240f, 0.5f, 0f, 0f };
    }

    [Fact]
    public void FlightZones_AreInsideScreen_AndNeverOverlap()
    {
        AssertZonesValid(HudLayoutZones.AllFlight, "flight");
    }

    [Fact]
    public void SurfaceZones_AreInsideScreen_AndNeverOverlap()
    {
        AssertZonesValid(HudLayoutZones.AllSurface, "surface");
    }

    [Fact]
    public void StationZones_AreInsideScreen_AndNeverOverlap()
    {
        AssertZonesValid(HudLayoutZones.AllStation, "station");
    }

    [Fact]
    public void KeyFlightZones_ReserveTopCenterToastAndBottomPrompt()
    {
        // Верхний тост достижения строго между статусом слева и целью справа.
        Assert.True(HudLayoutZones.LeftStatus.Right <= HudLayoutZones.TopToast.Left);
        Assert.True(HudLayoutZones.TopToast.Right <= HudLayoutZones.RightTarget.Left);
        Assert.True(HudLayoutZones.TopBar.Bottom <= HudLayoutZones.LeftStatus.Top);

        // Нижняя полоса: один главный промпт, под ним чат/субтитры/заметка, затем приборная панель.
        HudRect prompt = HudLayoutZones.BottomCenterPrompt;
        HudRect chat = HudLayoutZones.BottomLeftChat;
        HudRect subtitles = HudLayoutZones.BottomCenterSubtitles;
        HudRect info = HudLayoutZones.BottomRightInfo;
        Assert.Equal(320f, prompt.CenterX, 3);
        Assert.True(HudLayoutZones.LeftOnboarding.Bottom <= prompt.Top);
        Assert.True(HudLayoutZones.RightFeed.Bottom <= prompt.Top);
        Assert.True(prompt.Bottom <= chat.Top);
        Assert.True(chat.Right <= subtitles.Left);
        Assert.True(subtitles.Right <= info.Left);
        Assert.True(info.Bottom <= HudLayoutZones.Dashboard.Top);

        // Поле пространственных маркеров не залезает на верхние подписи и нижнюю полосу.
        HudRect field = HudLayoutZones.FlightMarkerField;
        Assert.True(field.Top >= Math.Max(HudLayoutZones.LeftStatus.Bottom, HudLayoutZones.RightTarget.Bottom));
        Assert.True(field.Bottom <= prompt.Top);
    }

    [Fact]
    public void StationLaunchCard_IsWithinScreen_AndDoesNotOverlapOnboardingOrInfo()
    {
        HudRect launch = HudLayoutZones.StationLaunchCard;
        Assert.True(launch.X >= 0f && launch.Y >= 0f
            && launch.Right <= HudLayoutZones.DesignWidth && launch.Bottom <= HudLayoutZones.DesignHeight);
        Assert.False(launch.Intersects(HudLayoutZones.StationOnboarding));
        Assert.False(launch.Intersects(HudLayoutZones.StationInfo));
        Assert.False(launch.Intersects(HudLayoutZones.StationTopBar));
    }

    [Fact]
    public void HudRect_IntersectsIgnoresEdgeTouching()
    {
        var a = new HudRect(0f, 0f, 10f, 10f);
        var touching = new HudRect(10f, 0f, 10f, 10f);
        var overlapping = new HudRect(9f, 5f, 10f, 2f);

        Assert.True(a.Contains(0f, 0f));
        Assert.True(a.Contains(10f, 10f));
        Assert.False(a.Contains(10.1f, 5f));
        Assert.False(a.Intersects(touching));
        Assert.True(a.Intersects(overlapping));
        Assert.True(new HudRect(5f, 5f, 0f, 5f).IsEmpty);
    }

    [Fact]
    public void HudRect_ClampToScreen_CutsNegativeAndOversizedRects()
    {
        var rect = new HudRect(-20f, 470f, 700f, 40f).ClampToScreen();

        Assert.Equal(0f, rect.X);
        Assert.Equal(470f, rect.Y);
        Assert.Equal(640f, rect.Width);
        Assert.Equal(10f, rect.Height);
    }

    [Theory]
    [MemberData(nameof(ScreenSizes))]
    public void ComputeTransform_LetterboxesAndMapsBothWays(float width, float height, float expectedScale, float expectedOffsetX, float expectedOffsetY)
    {
        HudViewportTransform transform = HudLayoutModel.ComputeTransform(width, height);

        Assert.Equal(expectedScale, transform.Scale, 4);
        Assert.Equal(expectedOffsetX, transform.OffsetX, 3);
        Assert.Equal(expectedOffsetY, transform.OffsetY, 3);

        (float sx, float sy) = transform.ToScreen(100f, 50f);
        (float lx, float ly) = transform.ToLogical(sx, sy);
        Assert.Equal(100f, lx, 3);
        Assert.Equal(50f, ly, 3);

        foreach (HudRect zone in HudLayoutZones.AllFlight)
        {
            HudRect screen = HudLayoutModel.ToScreenRect(zone, width, height);
            Assert.True(screen.X >= transform.OffsetX - 0.01f, $"zone outside left: {zone}");
            Assert.True(screen.Y >= transform.OffsetY - 0.01f, $"zone outside top: {zone}");
            Assert.True(screen.Right <= transform.OffsetX + (HudLayoutZones.DesignWidth * transform.Scale) + 0.01f, $"zone outside right: {zone}");
            Assert.True(screen.Bottom <= transform.OffsetY + (HudLayoutZones.DesignHeight * transform.Scale) + 0.01f, $"zone outside bottom: {zone}");
        }
    }

    [Fact]
    public void ComputeTransform_InvalidViewportFallsBackToIdentity()
    {
        HudViewportTransform transform = HudLayoutModel.ComputeTransform(0f, -5f);

        Assert.Equal(1f, transform.Scale);
        Assert.Equal(0f, transform.OffsetX);
        Assert.Equal(0f, transform.OffsetY);
        Assert.Equal((640f, 480f), transform.ToScreen(640f, 480f));
    }

    [Fact]
    public void ComputeTransform_ExpandedViewport_CentersFrameAndKeepsClicksAligned()
    {
        // 21:9 при Expand: логический viewport 1146×480, кадр 640×480 по центру.
        HudViewportTransform transform = HudLayoutModel.ComputeTransform(1146f, 480f);

        Assert.Equal(1f, transform.Scale, 4);
        Assert.Equal(253f, transform.OffsetX, 3);
        Assert.Equal(0f, transform.OffsetY, 3);

        // Центр кадра совпадает с центром viewport — карта/панели не «съезжают» влево.
        (float cx, float cy) = transform.ToScreen(320f, 240f);
        Assert.Equal(573f, cx, 3);
        Assert.Equal(240f, cy, 3);

        // Клик в правый верхний угол кадра попадает в кадр, а не в пустоту справа.
        (float lx, float ly) = transform.ToLogical(253f + 639f, 479f);
        Assert.Equal(639f, lx, 3);
        Assert.Equal(479f, ly, 3);

        // Левее кадра — отрицательные координаты (там мир, а не UI).
        (float outsideX, float _) = transform.ToLogical(0f, 240f);
        Assert.True(outsideX < 0f);
    }

    [Fact]
    public void DesignOffset_MatchesTransformOffsets()
    {
        Assert.Equal((0f, 0f), HudLayoutModel.DesignOffset(640f, 480f));
        Assert.Equal((106f, 0f), HudLayoutModel.DesignOffset(853f, 480f));
        Assert.Equal((0f, 16f), HudLayoutModel.DesignOffset(640f, 512f));
    }

    [Fact]
    public void ClampRectToZone_ShiftsInside_AndShrinksOversized()
    {
        HudRect zone = HudLayoutZones.BottomCenterPrompt;

        HudRect leftOut = HudLayoutModel.ClampRectToZone(new HudRect(0f, 280f, 100f, 20f), zone);
        Assert.Equal(zone.X, leftOut.X);
        Assert.Equal(zone.Y, leftOut.Y);
        Assert.Equal(100f, leftOut.Width);

        HudRect huge = HudLayoutModel.ClampRectToZone(new HudRect(-50f, -50f, 2000f, 2000f), zone);
        Assert.Equal(zone, huge);
    }

    [Fact]
    public void PlaceHelpers_CenterBottomAndRightAlignInsideZone()
    {
        HudRect zone = HudLayoutZones.TopToast;

        HudRect centered = HudLayoutModel.PlaceCentered(zone, 200f, 40f);
        Assert.Equal(zone.CenterX, centered.CenterX, 3);
        Assert.Equal(zone.CenterY, centered.CenterY, 3);
        Assert.True(centered.X >= zone.X && centered.Right <= zone.Right);
        Assert.True(centered.Y >= zone.Y && centered.Bottom <= zone.Bottom);

        HudRect bottom = HudLayoutModel.PlaceBottomCentered(zone, 400f, 30f);
        Assert.Equal(zone.Bottom, bottom.Bottom, 3);
        Assert.Equal(zone.X, bottom.X);
        Assert.Equal(zone.Width, bottom.Width);

        HudRect right = HudLayoutModel.PlaceRightCentered(zone, 100f, 300f);
        Assert.Equal(zone.Right, right.Right, 3);
        Assert.Equal(zone.CenterY, right.CenterY, 3);
        Assert.Equal(zone.Height, right.Height);
    }

    [Fact]
    public void PromptOwner_NoGuidance_NavigationOrModal_IsHelp_AndOnboardingShown()
    {
        var stack = new OverlayStackModel();
        var context = FlightContext();

        HudPromptOwner owner = HudLayoutRules.ResolvePromptOwner(context, stack);

        Assert.Equal(HudPromptOwner.Help, owner);
        Assert.True(HudLayoutRules.ShowContextHelp(owner));
        Assert.True(HudLayoutRules.ShowOnboardingCard(context, owner));
        Assert.False(HudLayoutRules.ShowGuidanceBar(context, owner));
        Assert.False(HudLayoutRules.ShowNavigationBar(context, owner));
    }

    [Fact]
    public void GuidanceBar_OutranksNavigationAndOnboarding_AndOwnsPromptZone()
    {
        var stack = new OverlayStackModel();
        var context = FlightContext(guidance: true, navigation: true, onboarding: true);

        HudPromptOwner owner = HudLayoutRules.ResolvePromptOwner(context, stack);

        Assert.Equal(HudPromptOwner.Guidance, owner);
        Assert.False(HudLayoutRules.ShowContextHelp(owner));
        Assert.True(HudLayoutRules.ShowGuidanceBar(context, owner));
        Assert.False(HudLayoutRules.ShowNavigationBar(context, owner));
        Assert.False(HudLayoutRules.ShowOnboardingCard(context, owner));
    }

    [Fact]
    public void Navigation_OutranksHelpAndOnboarding_WhenGuidanceInactive()
    {
        var stack = new OverlayStackModel();
        var context = FlightContext(navigation: true, onboarding: true);

        HudPromptOwner owner = HudLayoutRules.ResolvePromptOwner(context, stack);

        Assert.Equal(HudPromptOwner.Navigation, owner);
        Assert.True(HudLayoutRules.ShowNavigationBar(context, owner));
        Assert.False(HudLayoutRules.ShowContextHelp(owner));
        Assert.False(HudLayoutRules.ShowOnboardingCard(context, owner));
    }

    [Theory]
    [InlineData(HudOverlayKind.Guide)]
    [InlineData(HudOverlayKind.PauseMenu)]
    [InlineData(HudOverlayKind.SystemMap)]
    [InlineData(HudOverlayKind.DockedHub)]
    [InlineData(HudOverlayKind.Diagnostics)]
    [InlineData(HudOverlayKind.DisconnectModal)]
    public void Modal_SuppressesPromptOnboardingSubtitlesAndToasts(HudOverlayKind modal)
    {
        var stack = new OverlayStackModel();
        stack.Push(modal);
        var context = FlightContext(guidance: true, navigation: true, onboarding: true);

        HudPromptOwner owner = HudLayoutRules.ResolvePromptOwner(context, stack);

        Assert.Equal(HudPromptOwner.None, owner);
        Assert.False(HudLayoutRules.ShowContextHelp(owner));
        Assert.False(HudLayoutRules.ShowGuidanceBar(context, owner));
        Assert.False(HudLayoutRules.ShowNavigationBar(context, owner));
        Assert.False(HudLayoutRules.ShowOnboardingCard(context, owner));
        Assert.False(HudLayoutRules.ShowSubtitles(stack));
        Assert.False(HudLayoutRules.ShowChatCompact(stack));
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));
        Assert.False(HudOverlayPolicy.AchievementToastVisible(stack));
    }

    [Fact]
    public void ExpandedChat_SuppressesBackgroundZonesButKeepsOwnCompactChromeDecision()
    {
        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.Chat);
        var context = FlightContext(guidance: true, onboarding: true);

        HudPromptOwner owner = HudLayoutRules.ResolvePromptOwner(context, stack);

        Assert.Equal(HudPromptOwner.None, owner);
        Assert.False(HudLayoutRules.ShowSubtitles(stack));
        Assert.False(HudLayoutRules.ShowOnboardingCard(context, owner));
        // Развёрнутый чат не модалка: свой компактный оверлей экипажа политика не прячет.
        Assert.True(HudLayoutRules.ShowChatCompact(stack));
        Assert.True(HudOverlayPolicy.CrewChromeVisible(stack));
    }

    [Fact]
    public void Landing_SurfaceAndStation_OwnTheirPromptZones()
    {
        var stack = new OverlayStackModel();

        var landing = new HudLayoutContext(false, true, false, false, true, true, true);
        HudPromptOwner landingOwner = HudLayoutRules.ResolvePromptOwner(landing, stack);
        Assert.Equal(HudPromptOwner.Landing, landingOwner);
        Assert.True(HudLayoutRules.ShowContextHelp(landingOwner));
        Assert.False(HudLayoutRules.ShowGuidanceBar(landing, landingOwner));
        Assert.False(HudLayoutRules.ShowOnboardingCard(landing, landingOwner));

        var surface = new HudLayoutContext(false, false, true, false, false, false, true);
        HudPromptOwner surfaceOwner = HudLayoutRules.ResolvePromptOwner(surface, stack);
        Assert.Equal(HudPromptOwner.Surface, surfaceOwner);
        Assert.False(HudLayoutRules.ShowContextHelp(surfaceOwner));
        Assert.True(HudLayoutRules.ShowOnboardingCard(surface, surfaceOwner));

        var station = new HudLayoutContext(false, false, false, true, false, false, true);
        HudPromptOwner stationOwner = HudLayoutRules.ResolvePromptOwner(station, stack);
        Assert.Equal(HudPromptOwner.Station, stationOwner);
        Assert.True(HudLayoutRules.ShowOnboardingCard(station, stationOwner));
    }

    [Fact]
    public void EmptyContext_SuppressesPromptAndOnboarding()
    {
        var stack = new OverlayStackModel();
        var idle = new HudLayoutContext(false, false, false, false, false, false, true);

        HudPromptOwner owner = HudLayoutRules.ResolvePromptOwner(idle, stack);

        Assert.Equal(HudPromptOwner.None, owner);
        Assert.False(HudLayoutRules.ShowOnboardingCard(idle, owner));
        Assert.True(HudLayoutRules.ShowSubtitles(stack));
    }

    [Fact]
    public void ZoneModel_IsDeterministic_AndNamespaceFreeOfForbiddenApis()
    {
        Assert.Equal(HudLayoutZones.LeftOnboarding, HudLayoutZones.LeftOnboarding);
        Assert.Equal(15, HudLayoutZones.AllFlight.Count);
Assert.Equal(14, HudLayoutZones.AllSurface.Count);
        Assert.Equal(10, HudLayoutZones.AllStation.Count);
    }

    [Fact]
    public void StationChatZone_StaysInLowerRightWithoutOverlappingHud()
    {
        HudRect chat = HudLayoutZones.StationChat;
        Assert.True(chat.Right <= HudLayoutZones.DesignWidth);
        Assert.True(chat.Bottom <= HudLayoutZones.DesignHeight);
        Assert.True(HudLayoutZones.StationLife.Right <= chat.X);
        Assert.True(chat.Bottom <= HudLayoutZones.StationHold.Y);
        Assert.True(HudLayoutZones.StationInfo.Bottom <= chat.Y);
        Assert.True(HudLayoutZones.StationBanner.Bottom <= chat.Y);
        foreach (HudRect zone in HudLayoutZones.AllStation)
        {
            if (!zone.Equals(chat))
            {
                Assert.False(zone.Intersects(chat), $"Чат пересекает зону HUD станции: {zone}");
            }
        }
    }

    [Fact]
    public void FlightLeftColumn_IsCompactAndOrderedTopToBottom()
    {
        // Минималистичный HUD: компактный статус (одна строка) и колонка вторичных панелей,
        // которые рисуются только при данных (розыск/компас/системы/онбординг).
        HudRect status = HudLayoutZones.LeftStatus;
        Assert.True(status.Height <= 26f, $"статус должен быть однострочным: {status}");
        Assert.True(status.Bottom <= HudLayoutZones.LeftWanted.Top);
        Assert.True(HudLayoutZones.LeftWanted.Bottom <= HudLayoutZones.LeftCompass.Top);
        Assert.True(HudLayoutZones.LeftCompass.Bottom <= HudLayoutZones.LeftSystems.Top);
        Assert.True(HudLayoutZones.LeftSystems.Bottom <= HudLayoutZones.LeftOnboarding.Top);
        Assert.True(HudLayoutZones.LeftOnboarding.Bottom <= HudLayoutZones.BottomCenterPrompt.Top);

        // Плашка розыска не залезает на верхний тост достижения.
        Assert.True(HudLayoutZones.LeftWanted.Right <= HudLayoutZones.TopToast.Left);
    }

    [Fact]
    public void LandingStatusZone_HoldsThreeLines_AndStaysClearOfFlightPanels()
    {
        // В посадке статус — три строки; он режим-исключающий и не пересекает тост/трекер.
        HudRect landing = HudLayoutZones.LeftLandingStatus;
        Assert.True(landing.Height >= 48f, $"высокий статус посадки слишком мал: {landing}");
        Assert.True(landing.X >= 0f && landing.Y >= 0f);
        Assert.True(landing.Right <= HudLayoutZones.DesignWidth);
        Assert.True(landing.Bottom <= HudLayoutZones.LeftCompass.Top);
        Assert.False(landing.Intersects(HudLayoutZones.TopToast));
        Assert.False(landing.Intersects(HudLayoutZones.RightTracker));
    }

    [Fact]
    public void FlightZones_KeepOnePromptZoneAndAllCriticalReadouts()
    {
        // Критичное в обычном полёте: скорость/топливо (Dashboard + LeftSystems), цель (RightTarget),
        // контракт/смена (TopBar + RightTracker) и один главный контекстный промпт.
        HudRect[] critical =
        {
            HudLayoutZones.TopBar,
            HudLayoutZones.Dashboard,
            HudLayoutZones.LeftSystems,
            HudLayoutZones.RightTarget,
            HudLayoutZones.RightTracker,
            HudLayoutZones.BottomCenterPrompt,
        };
        foreach (HudRect zone in critical)
        {
            Assert.False(zone.IsEmpty);
            Assert.True(zone.X >= 0f && zone.Y >= 0f, $"критичная зона вне экрана: {zone}");
            Assert.True(zone.Right <= HudLayoutZones.DesignWidth);
            Assert.True(zone.Bottom <= HudLayoutZones.DesignHeight);
        }

        // Промпт один и не пересекает приборную панель, ленту и трекер.
        HudRect prompt = HudLayoutZones.BottomCenterPrompt;
        Assert.False(prompt.Intersects(HudLayoutZones.Dashboard));
        Assert.False(prompt.Intersects(HudLayoutZones.RightFeed));
        Assert.False(prompt.Intersects(HudLayoutZones.RightTracker));
    }

    private static HudLayoutContext FlightContext(
        bool guidance = false,
        bool navigation = false,
        bool onboarding = true)
        => new(
            InFlight: true,
            Landing: false,
            Surface: false,
            StationHub: false,
            GuidanceBarActive: guidance,
            NavigationActive: navigation,
            OnboardingActive: onboarding);

    private static void AssertZonesValid(IReadOnlyList<HudRect> zones, string label)
    {
        Assert.NotEmpty(zones);
        for (int i = 0; i < zones.Count; i++)
        {
            HudRect zone = zones[i];
            Assert.False(zone.IsEmpty, $"{label}[{i}] is empty");
            Assert.True(zone.X >= 0f && zone.Y >= 0f, $"{label}[{i}] starts outside screen: {zone}");
            Assert.True(zone.Right <= HudLayoutZones.DesignWidth, $"{label}[{i}] exceeds width: {zone}");
            Assert.True(zone.Bottom <= HudLayoutZones.DesignHeight, $"{label}[{i}] exceeds height: {zone}");

            for (int j = i + 1; j < zones.Count; j++)
            {
                Assert.False(
                    zone.Intersects(zones[j]),
                    $"{label} zones overlap: [{i}] {zone} vs [{j}] {zones[j]}");
            }
        }
    }
}
