using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты объёмного режима карты мироздания: 2D/3D-переключение, перспектива, подсказки
/// глубины, пикинг с масштабом маркеров, экранный перебор узлов и сохранение режима.
/// </summary>
public sealed class UniverseMap3DTests
{
    private const ulong Seed = 0x51A7UL;
    private const double CenterX = 208.0;
    private const double CenterY = 240.0;
    private const double SizePixels = 372.0;
    private const double RadiusLy = 1500.0;

    [Fact]
    public void PlanarMode_ProjectsXRightYUp_AndIgnoresHeight()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        var nav = new UniverseMapNavigator(map, galaxy.Id, RadiusLy);
        Assert.True(nav.SetViewMode(UniverseMapViewMode.Planar2D));
        Assert.Equal(UniverseMapViewMode.Planar2D, nav.ViewMode);
        Assert.Equal(UniverseMapViewModes.PlanarYawDegrees, nav.ProjectionYawDegrees, 9);
        Assert.Equal(UniverseMapViewModes.PlanarPitchDegrees, nav.ProjectionPitchDegrees, 9);
        Assert.Equal(0.0, nav.PerspectiveDepthLy, 9);
        Assert.False(nav.IsPerspective3D);

        UniverseMapFrame frame = nav.CreateFrame(CenterX, CenterY, SizePixels);
        Assert.False(frame.IsPerspective);
        var origin = new Vector3D(10.0, -20.0, 5.0);
        double scale = frame.PixelsPerLightYear;

        (double lowX, double lowY, double lowDepth) = frame.Project(origin + new Vector3D(120.0, -45.0, 0.0), origin);
        (double highX, double highY, double highDepth) = frame.Project(origin + new Vector3D(120.0, -45.0, 900.0), origin);

        Assert.Equal(CenterX + (120.0 * scale), lowX, 6);
        Assert.Equal(CenterY + (45.0 * scale), lowY, 6);
        Assert.Equal(lowX, highX, 9);
        Assert.Equal(lowY, highY, 9);
        Assert.Equal(0.0, lowDepth, 9);
        Assert.Equal(900.0, highDepth, 9);
        Assert.Equal(1.0, frame.DepthFactor(900.0), 9);
    }

    [Fact]
    public void VolumetricMode_UsesPerspective_NearMarkersAreLargerAndBrighter()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        var nav = new UniverseMapNavigator(map, galaxy.Id, RadiusLy);
        Assert.Equal(UniverseMapViewMode.Volumetric3D, nav.ViewMode);

        UniverseMapFrame frame = nav.CreateFrame(CenterX, CenterY, SizePixels);
        Assert.True(frame.IsPerspective);
        Assert.True(frame.PerspectiveDepthLy > 0.0);

        double nearFactor = frame.DepthFactor(-RadiusLy * 0.5);
        double farFactor = frame.DepthFactor(RadiusLy * 0.5);
        Assert.Equal(1.0, frame.DepthFactor(0.0), 9);
        Assert.True(nearFactor > 1.0);
        Assert.True(farFactor < 1.0);
        Assert.True(nearFactor > farFactor);

        Vector3D origin = nav.FocusPosition;
        Vector3D forward = Forward(frame);
        UniverseNode star = map.GetChildren(galaxy).First();
        (_, _, double nearDepth) = frame.Project(origin - (forward * (RadiusLy * 0.4)), origin);
        (_, _, double farDepth) = frame.Project(origin + (forward * (RadiusLy * 0.4)), origin);
        Assert.True(nearDepth < 0.0);
        Assert.True(farDepth > 0.0);

        double nearRadius = UniverseMapMarkers.RadiusPixels(star, frame, nearDepth);
        double farRadius = UniverseMapMarkers.RadiusPixels(star, frame, farDepth);
        Assert.True(nearRadius > farRadius);

        double nearAlpha = UniverseMapDepthCue.AlphaScale(nearDepth, frame.VisibleRadiusLy);
        double farAlpha = UniverseMapDepthCue.AlphaScale(farDepth, frame.VisibleRadiusLy);
        Assert.True(nearAlpha > farAlpha);
        Assert.True(nearAlpha >= UniverseMapDepthCue.MinAlphaScale);
        Assert.True(farAlpha >= UniverseMapDepthCue.MinAlphaScale);

        double nearSize = UniverseMapDepthCue.SizeScale(nearDepth, frame.VisibleRadiusLy);
        double farSize = UniverseMapDepthCue.SizeScale(farDepth, frame.VisibleRadiusLy);
        Assert.True(nearSize > farSize);
        Assert.InRange(farSize, UniverseMapDepthCue.MinSizeScale, UniverseMapDepthCue.MaxSizeScale);
    }

    [Fact]
    public void Projection_IsDeterministic_AcrossInstancesAndRepeatedCalls()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(3)!;
        var first = new UniverseMapNavigator(map, galaxy.Id, RadiusLy);
        var second = new UniverseMapNavigator(map, galaxy.Id, RadiusLy);
        first.SetOrientation(123.5, -41.0);
        second.SetOrientation(123.5, -41.0);

        UniverseMapFrame frameA = first.CreateFrame(CenterX, CenterY, SizePixels);
        UniverseMapFrame frameB = second.CreateFrame(CenterX, CenterY, SizePixels);
        Vector3D origin = galaxy.PositionLy;
        IReadOnlyList<UniverseNode> visible = first.VisibleNodes();
        Assert.NotEmpty(visible);

        for (int i = 0; i < visible.Count; i++)
        {
            (double ax, double ay, double ad) = frameA.Project(visible[i].PositionLy, origin);
            (double bx, double by, double bd) = frameB.Project(visible[i].PositionLy, origin);
            Assert.Equal(ax, bx, 12);
            Assert.Equal(ay, by, 12);
            Assert.Equal(ad, bd, 12);
            Assert.Equal(ax, frameA.Project(visible[i].PositionLy, origin).X, 12);
        }
    }

    [Fact]
    public void ToggleViewMode_Keeps3DOrientation_AndRotationLeavesPlanar()
    {
        var map = new UniverseMap(Seed);
        var nav = new UniverseMapNavigator(map);
        nav.SetOrientation(77.0, 33.0);
        double yaw = nav.YawDegrees;
        double pitch = nav.PitchDegrees;

        Assert.True(nav.ToggleViewMode());
        Assert.Equal(UniverseMapViewMode.Planar2D, nav.ViewMode);
        Assert.Equal(yaw, nav.YawDegrees, 9);
        Assert.Equal(pitch, nav.PitchDegrees, 9);
        Assert.Equal(UniverseMapViewModes.PlanarYawDegrees, nav.ProjectionYawDegrees, 9);
        Assert.Equal(UniverseMapViewModes.PlanarPitchDegrees, nav.ProjectionPitchDegrees, 9);

        Assert.True(nav.ToggleViewMode());
        Assert.Equal(UniverseMapViewMode.Volumetric3D, nav.ViewMode);
        Assert.Equal(yaw, nav.ProjectionYawDegrees, 9);
        Assert.Equal(pitch, nav.ProjectionPitchDegrees, 9);

        Assert.True(nav.ToggleViewMode());
        nav.RotateBy(12.0, 0.0);
        Assert.Equal(UniverseMapViewMode.Volumetric3D, nav.ViewMode);
        Assert.Equal(yaw + 12.0, nav.YawDegrees, 9);

        Assert.False(nav.SetViewMode(UniverseMapViewMode.Volumetric3D));

        Assert.True(nav.SetViewMode(UniverseMapViewMode.Planar2D));
        Assert.True(nav.SetViewMode((UniverseMapViewMode)99)); // неизвестный режим — снова 3D
        Assert.Equal(UniverseMapViewMode.Volumetric3D, nav.ViewMode);
    }

    [Fact]
    public void DepthCue_IsClampedAndSafeForBrokenInput()
    {
        Assert.Equal(1.0, UniverseMapDepthCue.AlphaScale(0.0, RadiusLy), 9);
        Assert.Equal(1.0, UniverseMapDepthCue.SizeScale(0.0, RadiusLy), 9);
        Assert.Equal(UniverseMapDepthCue.MinAlphaScale, UniverseMapDepthCue.AlphaScale(RadiusLy * 4.0, RadiusLy), 9);
        Assert.Equal(UniverseMapDepthCue.MinSizeScale, UniverseMapDepthCue.SizeScale(RadiusLy * 4.0, RadiusLy), 9);
        Assert.Equal(UniverseMapDepthCue.MaxSizeScale, UniverseMapDepthCue.SizeScale(-RadiusLy * 4.0, RadiusLy), 9);
        Assert.Equal(0.0, UniverseMapDepthCue.Normalized(double.NaN, RadiusLy), 9);
        Assert.Equal(0.0, UniverseMapDepthCue.Normalized(100.0, 0.0), 9);
        Assert.Equal(1.0, UniverseMapDepthCue.AlphaScale(100.0, 0.0), 9);
    }

    [Fact]
    public void SelectNextOnScreen_WalksVisibleNodesInReadingOrder_AndWraps()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(2)!;
        var nav = new UniverseMapNavigator(map, galaxy.Id, RadiusLy);
        UniverseMapFrame frame = nav.CreateFrame(CenterX, CenterY, SizePixels);
        IReadOnlyList<UniverseNode> visible = nav.VisibleNodes();
        Assert.True(visible.Count > 3);

        var ordered = visible
            .Select(node =>
            {
                (double x, double y, double depth) = frame.Project(node.PositionLy, nav.FocusPosition);
                return (node.Id, x, y, depth);
            })
            .OrderBy(item => item.y)
            .ThenBy(item => item.x)
            .ThenBy(item => item.depth)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .Select(item => item.Id)
            .ToList();

        int start = ordered.IndexOf(nav.SelectedId!);
        Assert.True(start >= 0);

        var sequence = new List<string>();
        for (int step = 1; step <= visible.Count; step++)
        {
            Assert.True(nav.SelectNextOnScreen(1, frame));
            sequence.Add(nav.SelectedId!);
        }

        for (int step = 0; step < sequence.Count; step++)
        {
            Assert.Equal(ordered[(start + 1 + step) % ordered.Count], sequence[step]);
        }

        Assert.True(nav.SelectNextOnScreen(-1, frame));
        Assert.Equal(ordered[((start - 1) % ordered.Count + ordered.Count) % ordered.Count], nav.SelectedId);
        Assert.False(nav.SelectNextOnScreen(0, frame));
    }

    [Fact]
    public void ZoomAt_Planar_KeepsWorldAnchorExactly_And3DKeepsItSubPixel()
    {
        var map = new UniverseMap(Seed);
        UniverseNode home = map.GetSystem(0, 0)!;

        var planar = new UniverseMapNavigator(map, home.Id);
        planar.SetViewMode(UniverseMapViewMode.Planar2D);
        planar.PanBy(24.0, -12.0);
        UniverseMapFrame planarFrame = planar.CreateFrame(CenterX, CenterY, SizePixels);
        UniverseNode anchor = planar.VisibleNodes().First(node => node.Id != home.Id);
        (double ax, double ay, _) = planarFrame.Project(anchor.PositionLy, planar.ViewFocusPosition);
        Assert.True(planar.ZoomAt(1, ax, ay, CenterX, CenterY));
        UniverseMapFrame planarZoomed = planar.CreateFrame(CenterX, CenterY, SizePixels);
        (double px, double py, _) = planarZoomed.Project(anchor.PositionLy, planar.ViewFocusPosition);
        Assert.Equal(ax, px, 6);
        Assert.Equal(ay, py, 6);

        var volumetric = new UniverseMapNavigator(map, home.Id);
        volumetric.PanBy(24.0, -12.0);
        UniverseMapFrame frame = volumetric.CreateFrame(CenterX, CenterY, SizePixels);
        (double vx, double vy, _) = frame.Project(anchor.PositionLy, volumetric.ViewFocusPosition);
        Assert.True(volumetric.ZoomAt(1, vx, vy, CenterX, CenterY));
        UniverseMapFrame zoomed = volumetric.CreateFrame(CenterX, CenterY, SizePixels);
        (double mx, double my, _) = zoomed.Project(anchor.PositionLy, volumetric.ViewFocusPosition);
        Assert.True(Math.Abs(mx - vx) < 0.05, $"3D-якорь по X ушёл на {mx - vx:0.####} px");
        Assert.True(Math.Abs(my - vy) < 0.05, $"3D-якорь по Y ушёл на {my - vy:0.####} px");
    }

    [Fact]
    public void Preferences_RoundTripViewModeAndAngles_AndSanitizeInvalidValues()
    {
        var prefs = new MapUxPreferences
        {
            WorldSeed = Seed,
            ViewMode = UniverseMapViewMode.Planar2D,
            YawDegrees = 123.5,
            PitchDegrees = -33.0,
            VisibleRadiusLy = RadiusLy,
        };

        string json = prefs.ToJson();
        Assert.Contains("\"viewMode\"", json, StringComparison.Ordinal);
        Assert.Contains("\"yawDegrees\"", json, StringComparison.Ordinal);
        Assert.Contains("\"pitchDegrees\"", json, StringComparison.Ordinal);

        MapUxPreferences parsed = MapUxPreferences.FromJson(json);
        MapUxPreferences normalized = parsed.Normalize(null, out _);
        Assert.Equal(MapUxPreferences.CurrentSchemaVersion, normalized.SchemaVersion);
        Assert.Equal(UniverseMapViewMode.Planar2D, normalized.ViewMode);
        Assert.Equal(123.5, normalized.YawDegrees, 9);
        Assert.Equal(-33.0, normalized.PitchDegrees, 9);

        var broken = new MapUxPreferences
        {
            ViewMode = (UniverseMapViewMode)99,
            YawDegrees = double.NaN,
            PitchDegrees = 500.0,
        };
        MapUxPreferences safe = broken.Normalize(null, out _);
        Assert.Equal(UniverseMapViewMode.Volumetric3D, safe.ViewMode);
        Assert.Equal(UniverseMapNavigator.DefaultYawDegrees, safe.YawDegrees, 9);
        Assert.Equal(UniverseMapNavigator.PitchLimitDegrees, safe.PitchDegrees, 9);
        Assert.Equal(UniverseMapViewMode.Planar2D, UniverseMapViewModes.Toggle(UniverseMapViewMode.Volumetric3D));
        Assert.Equal(UniverseMapViewMode.Volumetric3D, UniverseMapViewModes.Toggle(UniverseMapViewMode.Planar2D));
        Assert.Equal("2D", UniverseMapViewModes.Label(UniverseMapViewMode.Planar2D));
        Assert.Equal("3D", UniverseMapViewModes.Label(UniverseMapViewMode.Volumetric3D));
    }

    private static Vector3D Forward(in UniverseMapFrame frame)
    {
        double yaw = frame.YawDegrees * Math.PI / 180.0;
        double pitch = frame.PitchDegrees * Math.PI / 180.0;
        return new Vector3D(
            Math.Cos(pitch) * Math.Cos(yaw),
            Math.Cos(pitch) * Math.Sin(yaw),
            Math.Sin(pitch));
    }
}