using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты слоёв панели карты (порядок Esc), зуму с якорем под указателем, клампа панорамы
/// и парного Push/Pop контекстов ввода при повторных открытиях.
/// </summary>
public sealed class MapUxInputLayerTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void OverlayStack_Back_ClosesOneLayerPerPress_ThenClosesPanel()
    {
        var overlays = new MapUxOverlayStack();
        Assert.True(overlays.IsMap);

        // Esc на карте — единственный шаг, который закрывает саму панель.
        MapUxBackResult close = overlays.Back();
        Assert.True(close.ClosePanel);
        Assert.Equal(MapUxOverlay.Map, close.Closed);
        Assert.Equal(MapUxOverlay.Map, overlays.Current);

        overlays.Open(MapUxOverlay.Search);
        Assert.True(overlays.SearchOpen);
        Assert.Equal(MapUxOverlay.Search, overlays.Back().Closed);
        Assert.True(overlays.IsMap);

        overlays.Open(MapUxOverlay.Layers);
        MapUxBackResult layers = overlays.Back();
        Assert.Equal(MapUxOverlay.Layers, layers.Closed);
        Assert.Equal(MapUxOverlay.Map, layers.Now);
        Assert.False(layers.ClosePanel);
        Assert.True(overlays.IsMap);

        overlays.Open(MapUxOverlay.Help);
        Assert.Equal(MapUxOverlay.Help, overlays.Back().Closed);
        Assert.True(overlays.IsMap);
    }

    [Fact]
    public void OverlayStack_Open_IsMutuallyExclusiveAndIdempotent()
    {
        var overlays = new MapUxOverlayStack();
        Assert.True(overlays.Open(MapUxOverlay.Layers));
        Assert.False(overlays.Open(MapUxOverlay.Layers));
        Assert.True(overlays.LayersOpen);

        // Открытие поиска заменяет слои, а не добавляет второй слой.
        Assert.True(overlays.Open(MapUxOverlay.Search));
        Assert.True(overlays.SearchOpen);
        Assert.False(overlays.LayersOpen);
        Assert.False(overlays.HelpOpen);

        Assert.True(overlays.Close());
        Assert.False(overlays.Close());
        Assert.True(overlays.IsMap);

        overlays.Open(MapUxOverlay.Help);
        overlays.Reset();
        Assert.True(overlays.IsMap);
    }

    [Fact]
    public void OverlayStack_SurvivesManyOpenCloseCycles()
    {
        var overlays = new MapUxOverlayStack();
        for (int cycle = 0; cycle < 8; cycle++)
        {
            overlays.Open(MapUxOverlay.Layers);
            Assert.False(overlays.Back().ClosePanel);

            overlays.Open(MapUxOverlay.Search);
            Assert.False(overlays.Back().ClosePanel);

            overlays.Open(MapUxOverlay.Help);
            Assert.False(overlays.Back().ClosePanel);

            // После серии режимов карта снова «чистая» и готова закрыться одним Esc.
            Assert.True(overlays.IsMap);
            Assert.True(overlays.Back().ClosePanel);
        }
    }

    [Fact]
    public void ContextStack_UniverseMapOverSystemMap_KeepsOneModalLayer()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.Flight);

        for (int cycle = 0; cycle < 6; cycle++)
        {
            // Карта системы поднимает FlightModal…
            Assert.True(resolver.Push(InputContext.FlightModal));
            // …карта мироздания поверх неё уже не добавляет второй слой и не снимает чужой.
            Assert.False(resolver.Push(InputContext.FlightModal));
            Assert.Equal(InputContext.FlightModal, resolver.Top);
            Assert.Equal(2, resolver.Count);

            Assert.True(resolver.Pop(InputContext.FlightModal));
            Assert.Equal(InputContext.Flight, resolver.Top);
            Assert.Equal(1, resolver.Count);
        }

        Assert.Equal(InputContext.Flight, resolver.Top);
        Assert.Equal(1, resolver.Count);
    }

    [Fact]
    public void ContextStack_UniverseMapFromFlight_PushesAndPopsItsOwnLayer()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.Flight);

        for (int cycle = 0; cycle < 5; cycle++)
        {
            Assert.True(resolver.Push(InputContext.FlightModal));
            Assert.Equal(PointerMode.Visible, ContextResolver.MouseModeFor(resolver.Top));
            Assert.True(resolver.Pop(InputContext.FlightModal));
            Assert.Equal(InputContext.Flight, resolver.Top);
            Assert.Equal(PointerMode.Captured, ContextResolver.MouseModeFor(resolver.Top));
        }

        // Чужой Pop (панель закрылась дважды) предупреждается, но стек не портится.
        Assert.False(resolver.Pop(InputContext.FlightModal));
        Assert.Equal(1, resolver.Count);
    }

    [Fact]
    public void ZoomAt_KeepsNodeUnderCursor_AndDoesNotLoseSelection()
    {
        var map = new UniverseMap(Seed);
        UniverseNode home = map.GetSystem(0, 0)!;
        var nav = new UniverseMapNavigator(map, home.Id);
        nav.Select(home.Id);

        const double centerX = 208.0;
        const double centerY = 240.0;

        // Якорь — центр карты: точка под ним остаётся на месте при любом шаге.
        UniverseMapFrame frame = nav.CreateFrame(centerX, centerY, 372.0);
        UniverseNode focusNode = nav.ViewFocus;
        (double beforeX, double beforeY, _) = frame.Project(focusNode.PositionLy, nav.ViewFocusPosition);
        Assert.True(nav.ZoomAt(1, centerX, centerY, centerX, centerY));
        frame = nav.CreateFrame(centerX, centerY, 372.0);
        (double afterX, double afterY, _) = frame.Project(focusNode.PositionLy, nav.ViewFocusPosition);
        Assert.Equal(beforeX, afterX, 6);
        Assert.Equal(beforeY, afterY, 6);
        Assert.Equal(home.Id, nav.SelectedId);

        // Якорь — курсор: смещённая точка мира остаётся под курсором.
        nav.PanBy(24.0, -12.0);
        frame = nav.CreateFrame(centerX, centerY, 372.0);
        UniverseNode anchor = FirstVisibleExcept(nav, focusNode.Id);
        (double anchorX, double anchorY, _) = frame.Project(anchor.PositionLy, nav.ViewFocusPosition);
        Assert.True(nav.ZoomAt(1, anchorX, anchorY, centerX, centerY));
        UniverseMapFrame zoomed = nav.CreateFrame(centerX, centerY, 372.0);
        (double movedX, double movedY, _) = zoomed.Project(anchor.PositionLy, nav.ViewFocusPosition);
        // В объёмном режиме перспектива меняет масштаб по глубине, поэтому якорь держится
        // с точностью до сотых пикселя, а не до 1e-5: это незаметно и не «уводит» узел.
        // Точная линейная инвариантность 2D проверяется в UniverseMap3DTests.
        Assert.Equal(anchorX, movedX, 2);
        Assert.Equal(anchorY, movedY, 2);
    }

    [Fact]
    public void ZoomAt_StopsAtLimitsAndIgnoresZeroSteps()
    {
        var map = new UniverseMap(Seed);
        var nav = new UniverseMapNavigator(map, map.GetSystem(0, 0)!.Id);

        Assert.False(nav.ZoomAt(0, 200.0, 200.0, 208.0, 240.0));
        Assert.True(nav.ZoomAt(100, 200.0, 200.0, 208.0, 240.0));
        Assert.Equal(UniverseMapFrame.MinVisibleRadiusLy, nav.VisibleRadiusLy, 12);
        Assert.False(nav.ZoomAt(100, 200.0, 200.0, 208.0, 240.0));

        Assert.True(nav.ZoomAt(-100, 200.0, 200.0, 208.0, 240.0));
        Assert.Equal(UniverseMapConfig.UniverseRadiusLy, nav.VisibleRadiusLy, 9);
        Assert.InRange(nav.PanXPixels, -UniverseMapNavigator.DefaultMaxPanPixels, UniverseMapNavigator.DefaultMaxPanPixels);
        Assert.InRange(nav.PanYPixels, -UniverseMapNavigator.DefaultMaxPanPixels, UniverseMapNavigator.DefaultMaxPanPixels);
    }

    [Fact]
    public void Pan_ZoomAndLevelJumps_ClampAndKeepSelection()
    {
        var map = new UniverseMap(Seed);
        UniverseNode home = map.GetSystem(0, 0)!;
        var nav = new UniverseMapNavigator(map, home.Id);
        nav.Select(home.Id);

        nav.PanBy(10_000.0, -10_000.0);
        Assert.Equal(UniverseMapNavigator.DefaultMaxPanPixels, nav.PanXPixels, 9);
        Assert.Equal(-UniverseMapNavigator.DefaultMaxPanPixels, nav.PanYPixels, 9);

        // Зум возвращает панораму в допустимый диапазон и не теряет выбранный узел.
        nav.Zoom(-6);
        Assert.InRange(nav.PanXPixels, -UniverseMapNavigator.DefaultMaxPanPixels, UniverseMapNavigator.DefaultMaxPanPixels);
        Assert.Equal(home.Id, nav.SelectedId);

        // Прыжок по уровням 1–6: выбор сохраняется, радиус — типовой для уровня.
        for (int hotkey = 1; hotkey <= 6; hotkey++)
        {
            Assert.True(MapUxLevels.TryGetByHotkey(hotkey, out MapUxLevelInfo info));
            Assert.True(nav.ZoomToLevel(info.Level));
            Assert.Equal(info.Level, nav.Level);
            Assert.Equal(home.Id, nav.SelectedId);
            Assert.False(nav.ZoomToLevel(info.Level));
        }

        double panBefore = nav.PanXPixels;
        nav.PanBy(double.NaN, 1.0);
        Assert.Equal(panBefore, nav.PanXPixels, 9);
        Assert.Equal(0.0, UniverseMapNavigator.ClampPan(double.NaN), 9);
    }

    [Fact]
    public void ZoomAt_MatchesCameraModel_WhenAnchoredAtCenter()
    {
        var camera = new MapUxCamera();
        Assert.True(camera.SetVisibleRadius(1_000.0));
        Assert.True(camera.PanBy(40.0, -20.0));
        Assert.True(camera.Zoom(2));

        var map = new UniverseMap(Seed);
        var nav = new UniverseMapNavigator(map, map.GetSystem(0, 0)!.Id);
        Assert.True(nav.SetVisibleRadius(1_000.0));
        nav.PanBy(40.0, -20.0);
        Assert.True(nav.Zoom(2));

        Assert.Equal(camera.VisibleRadiusLy, nav.VisibleRadiusLy, 6);
        Assert.Equal(camera.PanXPixels, nav.PanXPixels, 6);
        Assert.Equal(camera.PanYPixels, nav.PanYPixels, 6);
        Assert.Equal(MapUxCamera.DefaultMaxPanPixels, UniverseMapNavigator.DefaultMaxPanPixels, 9);
    }

    [Fact]
    public void ClickSlack_IsWiderThanHoverSlack_AndPicksNearestNode()
    {
        Assert.True(UniverseMapHitTest.ClickSlackPixels > UniverseMapHitTest.HitSlackPixels);

        var points = new List<UniverseMapScreenPoint>
        {
            new("u/c0", 100.0, 100.0, 2.0, 0.0),
            new("u/c1", 130.0, 100.0, 2.0, 0.0),
        };

        // Точка в 6 px от маркера: наведение не попадает, клик — да.
        Assert.Equal(-1, UniverseMapHitTest.Pick(points, 106.0, 100.0));
        Assert.Equal(0, UniverseMapHitTest.Pick(points, 106.0, 100.0, UniverseMapHitTest.ClickSlackPixels));
        Assert.Equal(1, UniverseMapHitTest.Pick(points, 120.0, 100.0, UniverseMapHitTest.ClickSlackPixels));
        Assert.Equal(-1, UniverseMapHitTest.Pick(points, 160.0, 100.0, UniverseMapHitTest.ClickSlackPixels));
    }

    [Fact]
    public void NavigatorSelectAt_WithClickSlack_SelectsNearbyNode()
    {
        var map = new UniverseMap(Seed);
        UniverseNode home = map.GetSystem(0, 0)!;
        var nav = new UniverseMapNavigator(map, home.Id);
        nav.Select(home.Id);

        const double centerX = 208.0;
        const double centerY = 240.0;
        UniverseMapFrame frame = nav.CreateFrame(centerX, centerY, 372.0);
        UniverseNode target = FirstVisibleExcept(nav, home.Id);
        (double x, double y, _) = frame.Project(target.PositionLy, nav.ViewFocusPosition);
        string? expected = nav.HitTestAt(x + 5.0, y + 4.0, frame, UniverseMapHitTest.ClickSlackPixels);
        Assert.False(string.IsNullOrEmpty(expected));

        // Клик «мимо» маркера на 5–7 px всё равно выбирает ближайший узел.
        nav.Select(null);
        Assert.True(nav.SelectAt(x + 5.0, y + 4.0, frame, UniverseMapHitTest.ClickSlackPixels));
        Assert.Equal(expected, nav.SelectedId);
        Assert.False(nav.SelectAt(centerX + 360.0, centerY + 360.0, frame, UniverseMapHitTest.ClickSlackPixels));
    }

    private static UniverseNode FirstVisibleExcept(UniverseMapNavigator nav, string excludedId)
    {
        IReadOnlyList<UniverseNode> visible = nav.VisibleNodes();
        for (int i = 0; i < visible.Count; i++)
        {
            if (!string.Equals(visible[i].Id, excludedId, StringComparison.Ordinal))
            {
                return visible[i];
            }
        }

        throw new InvalidOperationException("В выборке карты нет второго узла.");
    }
}