using System;
using System.Linq;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты камеры, сглаживания, истории просмотра, лестницы уровней, крошек и фона карты.</summary>
public sealed class MapUxCameraHistoryTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Camera_ZoomSteps_ClampAndReachAllLevels()
    {
        var camera = new MapUxCamera();
        Assert.Equal(UniverseMapLevel.Galaxy, camera.Level);

        Assert.False(camera.Zoom(0));
        Assert.True(camera.Zoom(100));
        Assert.Equal(UniverseMapFrame.MinVisibleRadiusLy, camera.VisibleRadiusLy, 12);
        Assert.Equal(UniverseMapLevel.System, camera.Level);

        Assert.True(camera.Zoom(-100));
        Assert.Equal(UniverseMapConfig.UniverseRadiusLy, camera.VisibleRadiusLy, 9);
        Assert.Equal(UniverseMapLevel.Universe, camera.Level);
        Assert.False(camera.Zoom(-1));

        Assert.True(camera.SetVisibleRadius(80.0));
        Assert.Equal(UniverseMapLevel.LocalStars, camera.Level);
        Assert.True(camera.SetVisibleRadius(80.001));
        Assert.Equal(UniverseMapLevel.Galaxy, camera.Level);
        Assert.True(camera.ZoomToLevel(UniverseMapLevel.Clusters));
        Assert.Equal(UniverseMapLevel.Clusters, camera.Level);

        var second = new MapUxCamera();
        second.ZoomToLevel(UniverseMapLevel.Clusters);
        Assert.Equal(camera.VisibleRadiusLy, second.VisibleRadiusLy, 9);
    }

    [Fact]
    public void Camera_Pan_ClampsToLimitsAndResets()
    {
        var camera = new MapUxCamera();
        Assert.True(camera.PanBy(500.0, -500.0));
        Assert.Equal(MapUxCamera.DefaultMaxPanPixels, camera.PanXPixels, 9);
        Assert.Equal(-MapUxCamera.DefaultMaxPanPixels, camera.PanYPixels, 9);

        Assert.False(camera.PanBy(100.0, -100.0));
        Assert.False(camera.PanBy(double.NaN, 10.0));
        Assert.True(camera.SetPan(40.0, -15.0));
        Assert.Equal(40.0, camera.PanXPixels, 9);
        Assert.Equal(-15.0, camera.PanYPixels, 9);

        Assert.True(camera.ResetPan());
        Assert.Equal(0.0, camera.PanXPixels, 9);
        Assert.Equal(0.0, camera.PanYPixels, 9);
        Assert.False(camera.ResetPan());

        var custom = new MapUxCamera(maxPanPixels: 100.0);
        custom.SetPan(1000.0, double.NaN);
        Assert.Equal(100.0, custom.PanXPixels, 9);
        Assert.Equal(0.0, custom.PanYPixels, 9);
        Assert.Equal(0.0, MapUxCamera.ClampPan(-500.0, 0.0), 9);
    }

    [Fact]
    public void Camera_Rotate_NormalizesYawAndClampsPitch()
    {
        var camera = new MapUxCamera();
        camera.RotateBy(400.0, 500.0);
        Assert.Equal(75.0, camera.YawDegrees, 9);
        Assert.Equal(MapUxCamera.PitchLimitDegrees, camera.PitchDegrees, 9);

        camera.RotateBy(-800.0, -1000.0);
        Assert.Equal(355.0, camera.YawDegrees, 9);
        Assert.Equal(-MapUxCamera.PitchLimitDegrees, camera.PitchDegrees, 9);

        camera.RotateBy(double.NaN, double.NaN);
        Assert.Equal(355.0, camera.YawDegrees, 9);
    }

    [Fact]
    public void SmoothStep_Approach_ConvergesAndHandlesEdges()
    {
        double first = MapUxSmoothStep.Approach(0.0, 100.0, 0.016, 10.0);
        Assert.InRange(first, 0.001, 99.999);
        Assert.Equal(0.0, MapUxSmoothStep.Approach(0.0, 100.0, 0.0, 10.0), 9);
        Assert.Equal(100.0, MapUxSmoothStep.Approach(double.NaN, 100.0, 0.016, 10.0), 9);
        Assert.Equal(5.0, MapUxSmoothStep.Approach(5.0, double.NaN, 0.016, 10.0), 9);
        Assert.Equal(
            MapUxSmoothStep.Approach(0.0, 10.0, 5.0, 2.0),
            MapUxSmoothStep.Approach(0.0, 10.0, MapUxSmoothStep.MaxDeltaSeconds, 2.0),
            9);
        Assert.Equal(MapUxSmoothStep.MaxDeltaSeconds, MapUxSmoothStep.NormalizeDelta(5.0), 9);
        Assert.Equal(0.0, MapUxSmoothStep.NormalizeDelta(double.NaN), 9);

        double value = 0.0;
        for (int i = 0; i < 400; i++)
        {
            value = MapUxSmoothStep.Approach(value, 100.0, 0.016, 10.0);
        }

        Assert.Equal(100.0, value, 9);
    }

    [Fact]
    public void SmoothStep_ApproachLog_ConvergesGeometrically()
    {
        double first = MapUxSmoothStep.ApproachLog(1000.0, 100.0, 0.016, 14.0);
        Assert.InRange(first, 100.001, 999.999);
        Assert.Equal(1000.0, MapUxSmoothStep.ApproachLog(1000.0, 100.0, 0.0, 14.0), 9);
        Assert.Equal(100.0, MapUxSmoothStep.ApproachLog(0.0, 100.0, 0.016, 14.0), 9);
        Assert.Equal(1000.0, MapUxSmoothStep.ApproachLog(1000.0, 0.0, 0.016, 14.0), 9);

        double value = 1000.0;
        for (int i = 0; i < 400; i++)
        {
            value = MapUxSmoothStep.ApproachLog(value, 100.0, 0.016, 14.0);
        }

        Assert.Equal(100.0, value, 9);
    }

    [Fact]
    public void History_RecordBackForward_TruncatesForwardBranch()
    {
        var history = new MapUxHistory();
        Assert.False(history.CanGoBack);
        Assert.False(history.CanGoForward);
        Assert.Null(history.Current);
        Assert.False(history.Back(out _));

        MapUxViewState State(string selected) => new(
            UniverseMapLevel.Galaxy, 1500.0, 0.0, 0.0, "u/c0/g0/x0/s0", selected);

        Assert.True(history.Record(State("a")));
        Assert.False(history.Record(State("a")));
        Assert.True(history.Record(State("b")));
        Assert.True(history.Record(State("c")));
        Assert.Equal(3, history.Count);

        Assert.True(history.Back(out MapUxViewState back));
        Assert.Equal("b", back.SelectedId);
        Assert.True(history.CanGoForward);
        Assert.True(history.Back(out back));
        Assert.Equal("a", back.SelectedId);
        Assert.False(history.Back(out _));

        Assert.True(history.Record(State("d")));
        Assert.False(history.CanGoForward);
        Assert.Equal(2, history.Count);
        Assert.Equal("d", history.Current!.Value.SelectedId);
        Assert.False(history.Forward(out _));
        Assert.True(history.Back(out _));
        Assert.True(history.Forward(out MapUxViewState forward));
        Assert.Equal("d", forward.SelectedId);
    }

    [Fact]
    public void History_Capacity_DropsOldestEntries()
    {
        var history = new MapUxHistory();
        for (int i = 0; i < MapUxHistory.MaxEntries + 8; i++)
        {
            history.Record(new MapUxViewState(UniverseMapLevel.Galaxy, 1000.0 + i, 0.0, 0.0, "u", null));
        }

        Assert.Equal(MapUxHistory.MaxEntries, history.Count);
        Assert.Equal(MapUxHistory.MaxEntries - 1, history.Index);
        var snapshot = history.Snapshot();
        Assert.Equal(1000.0 + 8, snapshot[0].VisibleRadiusLy, 9);
        Assert.Equal(1000.0 + MapUxHistory.MaxEntries + 7, snapshot[^1].VisibleRadiusLy, 9);

        int steps = 0;
        while (history.Back(out _))
        {
            steps++;
        }

        Assert.Equal(MapUxHistory.MaxEntries - 1, steps);

        history.Reset();
        Assert.Equal(0, history.Count);
        Assert.Null(history.Current);
    }

    [Fact]
    public void Levels_Ladder_HotkeysAdjacentAndProgress()
    {
        Assert.Equal(6, MapUxLevels.Ladder.Count);
        Assert.True(MapUxLevels.TryGetByHotkey(1, out MapUxLevelInfo universe));
        Assert.Equal(UniverseMapLevel.Universe, universe.Level);
        Assert.True(MapUxLevels.TryGetByHotkey(6, out MapUxLevelInfo system));
        Assert.Equal(UniverseMapLevel.System, system.Level);
        Assert.False(MapUxLevels.TryGetByHotkey(0, out _));
        Assert.False(MapUxLevels.TryGetByHotkey(7, out _));

        Assert.Equal(4, MapUxLevels.HotkeyFor(UniverseMapLevel.Galaxy));
        Assert.Equal("4/6 · галактики", MapUxLevels.ProgressLabel(UniverseMapLevel.Galaxy));
        Assert.Equal(UniverseMapLevel.LocalStars, MapUxLevels.Adjacent(UniverseMapLevel.Galaxy, 1));
        Assert.Equal(UniverseMapLevel.LocalGroup, MapUxLevels.Adjacent(UniverseMapLevel.Galaxy, -1));
        Assert.Null(MapUxLevels.Adjacent(UniverseMapLevel.Universe, -1));
        Assert.Null(MapUxLevels.Adjacent(UniverseMapLevel.System, 1));
        Assert.Null(MapUxLevels.Adjacent(UniverseMapLevel.Galaxy, 0));
    }

    [Fact]
    public void Breadcrumbs_WalkFromRootToNode()
    {
        var map = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(0, 0)!;
        var crumbs = MapUxLevels.Breadcrumbs(map, system);
        Assert.True(crumbs.Count >= 4);
        Assert.Equal(UniverseNodeId.RootId, crumbs[0].Id);
        Assert.Equal(UniverseMapLevel.Universe, crumbs[0].Level);
        Assert.Equal(system.Id, crumbs[^1].Id);
        Assert.True(crumbs[^1].IsCurrent);
        Assert.False(crumbs[0].IsCurrent);
        Assert.Equal("Вселенная", crumbs[0].Name);
        Assert.Equal(system.Name, crumbs[^1].Name);

        string formatted = MapUxLevels.FormatBreadcrumbs(crumbs);
        Assert.Contains(" / ", formatted, StringComparison.Ordinal);
        Assert.StartsWith("Вселенная / ", formatted, StringComparison.Ordinal);
        Assert.EndsWith(system.Name, formatted, StringComparison.Ordinal);
        Assert.Equal(string.Empty, MapUxLevels.FormatBreadcrumbs(Array.Empty<MapUxBreadcrumb>()));
    }

    [Fact]
    public void Backdrop_IsDeterministicAndBounded()
    {
        MapUxBackdrop.MapUxBackdropField first = MapUxBackdrop.Generate(Seed, 60, 4);
        MapUxBackdrop.MapUxBackdropField second = MapUxBackdrop.Generate(Seed, 60, 4);
        Assert.Equal(60, first.Stars.Count);
        Assert.Equal(4, first.Blobs.Count);
        for (int i = 0; i < first.Stars.Count; i++)
        {
            Assert.Equal(first.Stars[i], second.Stars[i]);
            MapUxBackdrop.MapUxBackdropStar star = first.Stars[i];
            Assert.InRange(star.X, 0.0, 1.0);
            Assert.InRange(star.Y, 0.0, 1.0);
            Assert.InRange(star.Size, 0.6, 2.2);
            Assert.InRange(star.Brightness, 0.25, 1.0);
            Assert.InRange(star.DepthLayer, 0, 2);
        }

        for (int i = 0; i < first.Blobs.Count; i++)
        {
            Assert.Equal(first.Blobs[i], second.Blobs[i]);
            MapUxBackdrop.MapUxBackdropBlob blob = first.Blobs[i];
            Assert.InRange(blob.X, 0.0, 1.0);
            Assert.InRange(blob.Y, 0.0, 1.0);
            Assert.InRange(blob.Radius, 0.12, 0.38);
            Assert.InRange(blob.Hue, 0, 3);
            Assert.InRange(blob.Alpha, 0.03, 0.08);
        }

        MapUxBackdrop.MapUxBackdropField otherSeed = MapUxBackdrop.Generate(Seed + 1, 60, 4);
        Assert.NotEqual(first.Stars[0], otherSeed.Stars[0]);
        MapUxBackdrop.MapUxBackdropField clamped = MapUxBackdrop.Generate(Seed, 9999, 999);
        Assert.Equal(512, clamped.Stars.Count);
        Assert.Equal(12, clamped.Blobs.Count);
        Assert.Empty(MapUxBackdrop.Generate(Seed, 0, 0).Stars);
    }

    [Fact]
    public void MapUxSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = System.IO.Path.Combine(root!, "src", "Core", "MapUx");
        string[] files = System.IO.Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "HashCode.Combine",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };

        foreach (string file in files)
        {
            string text = System.IO.File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }

        Assert.Contains(files, file => file.EndsWith("MapUxCamera.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("MapUxFilters.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("MapUxRoute.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("MapUxCard.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("MapUxLabels.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("MapUxHotkeys.cs", StringComparison.Ordinal));
    }

    private static string? FindRepoRoot()
    {
        System.IO.DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
