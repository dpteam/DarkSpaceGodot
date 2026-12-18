using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Исходники панели инопланетных СМИ: автономность, все устройства ввода, отсутствие сцен и
/// запрещённых API, изоляция от golden-снимков.
/// </summary>
public sealed class MediaReaderUiTests
{
    private static readonly string[] Forbidden =
    {
        "DateTime",
        "DateTimeOffset",
        "System.Random",
        "new Random(",
        "Random.Shared",
        "Guid",
        "GetHashCode",
        "Godot",
        "Console.WriteLine",
        "Thread.Sleep",
        "Stopwatch",
        "Environment.TickCount",
        "CultureInfo.CurrentCulture",
        "CultureInfo.CurrentUICulture",
    };

    [Fact]
    public void CoreReaderSources_DoNotUseForbiddenApis()
    {
        string directory = Path.Combine(MediaReaderTestKit.RequireRepoRoot(), "src", "Core", "Media", "Reader");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.True(files.Length >= 10, $"Файлов view-model: {files.Length}");
        foreach (string file in files)
        {
            string code = MediaReaderTestKit.StripComments(File.ReadAllText(file));
            foreach (string token in Forbidden)
            {
                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CoreReaderSources_ExistAndKeepGoldenIsolation()
    {
        string directory = Path.Combine(MediaReaderTestKit.RequireRepoRoot(), "src", "Core", "Media", "Reader");
        string[] expected =
        {
            "MediaReaderAlienText.cs",
            "MediaReaderBadge.cs",
            "MediaReaderDetail.cs",
            "MediaReaderDemo.cs",
            "MediaReaderEnums.cs",
            "MediaReaderFilter.cs",
            "MediaReaderModel.cs",
            "MediaReaderPreferences.cs",
            "MediaReaderRow.cs",
            "MediaReaderSaveState.cs",
            "MediaReadAlongScript.cs",
        };
        foreach (string file in expected)
        {
            Assert.True(File.Exists(Path.Combine(directory, file)), $"Нет файла {file}");
        }

        string[] goldenTokens =
        {
            "WorldSimulation",
            "SimulationSnapshot",
            "SnapshotDigest",
            "SaveGame",
            "GalaxyGenerator",
            "StarSystemGenerator",
            "PlanetGenerator",
            "Newtonsoft.Json",
        };
        foreach (string file in Directory.GetFiles(directory, "*.cs"))
        {
            string code = MediaReaderTestKit.StripComments(File.ReadAllText(file));
            foreach (string token in goldenTokens)
            {
                if (token == "Newtonsoft.Json" && file.EndsWith("MediaReaderPreferences.cs", StringComparison.Ordinal))
                {
                    continue;
                }

                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Panel_IsStandaloneDrawnAndSupportsAllInputDevices()
    {
        string root = MediaReaderTestKit.RequireRepoRoot();
        string panelPath = Path.Combine(root, "src", "UI", "Gameplay", "Media", "AlienMediaPanel.cs");
        Assert.True(File.Exists(panelPath), "Не найден src/UI/Gameplay/Media/AlienMediaPanel.cs.");
        Assert.False(File.Exists(Path.ChangeExtension(panelPath, ".tscn")), "Панель не должна иметь отдельную сцену.");
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(panelPath)!, "*.tscn"));

        string panel = File.ReadAllText(panelPath);
        string[] required =
        {
            "class AlienMediaPanel : Control",
            "DesignWidth = 640f",
            "DesignHeight = 480f",
            "override void _Draw()",
            "public void Configure(MediaState state",
            "public void Open()",
            "public void Close()",
            "public void HandleKey(Key code)",
            "MediaReaderModel",
            "MediaReaderDemo",
            "MediaReaderTab",
            "MediaReaderTitleMode",
            "MediaReadAlongSession",
            "ToggleReadAlong(",
            "ToggleBookmark(",
            "ToggleSubscription(",
            "CycleSubscriptionPriority(",
            "CycleTopic(",
            "CycleSort(",
            "BeginSearch(",
            "PointerGestureTracker",
            "InputEventKey",
            "InputEventMouseButton",
            "InputEventMouseMotion",
            "InputEventJoypadButton",
            "InputEventJoypadMotion",
            "InputEventScreenTouch",
            "InputEventScreenDrag",
            "MouseButton.WheelUp",
            "MouseButton.WheelDown",
            "MouseButton.Right",
            "DrawString(",
            "DrawRect(",
            "DrawLine(",
            "DrawMultilineString(",
            "RunUiFormat.FitSingleLine",
        };
        foreach (string token in required)
        {
            Assert.Contains(token, panel, StringComparison.Ordinal);
        }

        string code = MediaReaderTestKit.StripComments(panel);
        string[] forbidden =
        {
            "res://",
            "PackedScene",
            "GD.Load",
            "GD.Print",
            "Console.WriteLine",
            "System.Random",
            "new Random(",
            "DateTime",
            "Guid",
            "GetHashCode",
            "Load<",
            "GetTree().ChangeScene",
            "SceneTree",
            "Thread.Sleep",
            "CultureInfo.CurrentCulture",
        };
        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, code, StringComparison.Ordinal);
        }

        // Панель автономна: единственное упоминание вне её собственного файла — адаптер
        // терминала инопланетных СМИ (AlienMediaHost), который включает её в хаб/компьютер.
        var references = new List<string>();
        string sourceRoot = Path.Combine(root, "src");
        foreach (string file in Directory.GetFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(panelPath), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (File.ReadAllText(file).Contains("AlienMediaPanel", StringComparison.Ordinal))
            {
                references.Add(Path.GetFullPath(file));
            }
        }

        string expectedAdapter = Path.GetFullPath(Path.Combine(root, "src", "UI", "Gameplay", "Media", "AlienMediaHost.cs"));
        Assert.Single(references);
        Assert.Equal(expectedAdapter, references[0], ignoreCase: true);
    }

    [Fact]
    public void Demo_FeedsPanelModelWithoutTouchingScenes()
    {
        var state = MediaReaderDemo.CreateState();
        var model = new MediaReaderModel(state);
        Assert.Equal(16, model.OutletCount);
        Assert.NotEmpty(model.Rows);
        Assert.NotNull(model.Detail);
        Assert.NotEmpty(model.Detail!.ReadAlong.Segments);

        model.SetTab(MediaReaderTab.Outlets);
        Assert.Equal(16, model.OutletRows.Count);
        Assert.Contains(model.OutletRows, row => row.IsSubscribed);

        model.SetTab(MediaReaderTab.Feed);
        model.CycleTitleMode();
        Assert.Equal(MediaReaderTitleMode.Alien, model.TitleMode);
        Assert.NotEqual(model.Detail!.Article.Title, model.Detail!.Title);
    }

    [Fact]
    public void ReaderFeature_DoesNotAddScenesOrLoadingScreens()
    {
        string root = MediaReaderTestKit.RequireRepoRoot();
        string gameplay = Path.Combine(root, "src", "UI", "Gameplay");
        Assert.Empty(Directory.GetFiles(gameplay, "*.tscn", SearchOption.AllDirectories));
        string reader = Path.Combine(root, "src", "Core", "Media", "Reader");
        foreach (string file in Directory.GetFiles(reader, "*.cs"))
        {
            string code = MediaReaderTestKit.StripComments(File.ReadAllText(file));
            Assert.DoesNotContain("ChangeScene", code, StringComparison.Ordinal);
            Assert.DoesNotContain("Teleport", code, StringComparison.Ordinal);
            Assert.DoesNotContain("LoadingScreen", code, StringComparison.Ordinal);
        }
    }
}
