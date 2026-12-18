using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Проводка терминала инопланетных СМИ в хаб станции: подсказка и клавиша E у CRT «Галнет»,
/// модальное открытие/закрытие, живое состояние мира и изоляция golden/сцен.
/// </summary>
public sealed class MediaReaderHubWiringTests
{
    [Fact]
    public void Hub_RegistersMediaTerminalWithPromptAndCrt()
    {
        string root = MediaReaderTestKit.RequireRepoRoot();
        string world = Read(root, "src", "Gameplay", "Station", "StationHubView.World.cs");
        string interactable = Read(root, "src", "Gameplay", "Station", "HubInteractable.cs");
        string hub = Read(root, "src", "Gameplay", "Station", "StationHubView.cs");
        string crt = Read(root, "src", "Gameplay", "Station", "HubCrtScreen.cs");

        string[] worldRequired =
        {
            "media_terminal",
            "HubInteractableKind.MediaTerminal",
            "Терминал инопланетных СМИ",
            "MediaInteractPoint",
            "BuildMediaTerminal(",
            "_crtMedia.ConfigureMedia(",
            "public void SetMediaHeadlines(",
        };
        foreach (string token in worldRequired)
        {
            Assert.Contains(token, world, StringComparison.Ordinal);
        }

        Assert.Contains("MediaTerminal,", interactable, StringComparison.Ordinal);
        Assert.Contains("media_terminal", interactable, StringComparison.Ordinal);
        Assert.Contains("public event Action? MediaTerminalActivated;", hub, StringComparison.Ordinal);
        Assert.Contains("case HubInteractableKind.MediaTerminal:", hub, StringComparison.Ordinal);
        Assert.Contains("MediaTerminalActivated?.Invoke();", hub, StringComparison.Ordinal);
        Assert.Contains("Media,", crt, StringComparison.Ordinal);
        Assert.Contains("public void ConfigureMedia(", crt, StringComparison.Ordinal);

        // Подсказка игроку — обычный HubInteractable с клавишей E ([E] <Label>).
        Assert.Contains("Prompt => $\"[E] {Label}\"", interactable, StringComparison.Ordinal);
    }

    [Fact]
    public void Controller_OpensTerminalModallyAndBindsLiveState()
    {
        string root = MediaReaderTestKit.RequireRepoRoot();
        string controller = Read(root, "src", "UI", "Gameplay", "Hub", "StationHubController.cs");
        string[] required =
        {
            "_hub.MediaTerminalActivated += OpenMediaTerminal;",
            "_hub.MediaTerminalActivated -= OpenMediaTerminal;",
            "new MediaStationDesk(",
            "_mediaDesk = CreateMediaDesk();",
            "PublishNews(_livingStation.News)",
            "new AlienMediaHost",
            "AlienMediaHost",
            "Attach(_uiLayer, _mediaDesk)",
            "public void OpenMediaTerminal()",
            "public void CloseMediaTerminal()",
            "_hub.SetInputBlocked(true);",
            "Controls.Push(InputContext.StationModal);",
            "_mediaHost.Open()",
            "OnMediaTerminalClosed",
            "Controls.Pop(InputContext.StationModal);",
            "_hub.SetInputBlocked(false);",
            "SyncMediaClock(",
            "_mediaHost.Bind(_mediaDesk);",
            "_mediaHost.SyncClock(",
            "IsAnyHubModalOpen()",
        };
        foreach (string token in required)
        {
            Assert.Contains(token, controller, StringComparison.Ordinal);
        }

        // Панель — оверлей в общей сцене: без подмены сцены и загрузочных экранов (AGENT.md §3.2).
        string code = MediaReaderTestKit.StripComments(controller);
        Assert.DoesNotContain("ChangeScene", code, StringComparison.Ordinal);
        Assert.DoesNotContain("PackedScene", code, StringComparison.Ordinal);
        Assert.DoesNotContain("LoadingScreen", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Adapter_IsTheOnlyPanelReferenceAndPersistsPreferences()
    {
        string root = MediaReaderTestKit.RequireRepoRoot();
        string mediaDirectory = Path.Combine(root, "src", "UI", "Gameplay", "Media");
        string adapterPath = Path.Combine(mediaDirectory, "AlienMediaHost.cs");
        string storePath = Path.Combine(mediaDirectory, "AlienMediaPreferencesStore.cs");
        Assert.True(File.Exists(adapterPath), "Не найден src/UI/Gameplay/Media/AlienMediaHost.cs.");
        Assert.True(File.Exists(storePath), "Не найден src/UI/Gameplay/Media/AlienMediaPreferencesStore.cs.");

        var references = new List<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(Path.Combine(mediaDirectory, "AlienMediaPanel.cs")), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (File.ReadAllText(file).Contains("AlienMediaPanel", StringComparison.Ordinal))
            {
                references.Add(Path.GetFullPath(file));
            }
        }

        Assert.Single(references);
        Assert.Equal(Path.GetFullPath(adapterPath), references[0], ignoreCase: true);

        string adapter = File.ReadAllText(adapterPath);
        string[] adapterRequired =
        {
            "IMediaReaderPreferencesStore",
            "AlienMediaPreferencesStore",
            "LoadPreferences(_store)",
            "SavePreferences(_store)",
            "MediaReaderSession",
            "public bool Open()",
            "public bool Close()",
            "public void Bind(MediaStationDesk desk)",
            "public void SyncClock(long nowSecond)",
            "Closed?.Invoke();",
        };
        foreach (string token in adapterRequired)
        {
            Assert.Contains(token, adapter, StringComparison.Ordinal);
        }

        string store = File.ReadAllText(storePath);
        Assert.Contains("user://alien_media_reader.json", store, StringComparison.Ordinal);
        Assert.Contains("IMediaReaderPreferencesStore", store, StringComparison.Ordinal);
    }

    [Fact]
    public void WiredFeature_KeepsGoldenAndSceneIsolation()
    {
        string root = MediaReaderTestKit.RequireRepoRoot();
        string mediaDirectory = Path.Combine(root, "src", "UI", "Gameplay", "Media");
        Assert.Empty(Directory.GetFiles(mediaDirectory, "*.tscn"));

        string[] coreFiles =
        {
            Path.Combine(root, "src", "Core", "Media", "MediaStationDesk.cs"),
            Path.Combine(root, "src", "Core", "Media", "Reader", "MediaReaderSession.cs"),
            Path.Combine(root, "src", "Core", "Media", "Reader", "IMediaReaderPreferencesStore.cs"),
        };
        string[] goldenTokens =
        {
            "WorldSimulation",
            "SimulationSnapshot",
            "SnapshotDigest",
            "SaveGame",
            "Godot",
            "System.Random",
            "DateTime",
            "ChangeScene",
        };
        foreach (string file in coreFiles)
        {
            Assert.True(File.Exists(file), $"Нет файла {file}");
            string code = MediaReaderTestKit.StripComments(File.ReadAllText(file));
            foreach (string token in goldenTokens)
            {
                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }
    }

    private static string Read(string root, params string[] parts)
    {
        var path = new List<string> { root };
        path.AddRange(parts);
        return File.ReadAllText(Path.Combine(path.ToArray()));
    }
}