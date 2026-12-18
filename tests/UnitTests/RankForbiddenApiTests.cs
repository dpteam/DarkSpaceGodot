using System;
using System.IO;
using DarkSpace.Core.Ranks;
using DarkSpace.Core.Sectants;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Запрещённые API в ядре рангов, автономность UI-панели и совместимость с существующими знаками.</summary>
public sealed class RankForbiddenApiTests
{
    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "DarkSpace.sln")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    [Fact]
    public void CoreRankSources_DoNotUseForbiddenApisOrGodot()
    {
        string dir = Path.Combine(RepoRoot(), "src", "Core", "Ranks");
        string[] files = Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "RNGCryptoServiceProvider",
            "Godot",
            "Console.WriteLine",
            "GD.Print",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "DarkSpace.Core.Simulation",
            "C:\\Users\\",
            "E:\\_DPT",
            "http://",
            "https://",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CoreRankSources_UseDeterministicSeedsAndVersionedSchema()
    {
        string dir = Path.Combine(RepoRoot(), "src", "Core", "Ranks");
        string[] files = Directory.GetFiles(dir, "*.cs");
        string combined = string.Join("\n", Array.ConvertAll(files, File.ReadAllText));
        Assert.Contains("RankSeeds", combined, StringComparison.Ordinal);
        Assert.Contains("SeedHelper", combined, StringComparison.Ordinal);
        Assert.Contains("CurrentSchemaVersion = 1", combined, StringComparison.Ordinal);
        Assert.Contains("RankLimits.MaxCounter", combined, StringComparison.Ordinal);
        Assert.Contains("SandboxConfig", combined, StringComparison.Ordinal);
        Assert.Contains("SuppressedBySandbox", combined, StringComparison.Ordinal);
    }

    [Fact]
    public void RankBadgesPanel_IsStandaloneSelfDrawingAndUsesNoAssets()
    {
        string path = Path.Combine(RepoRoot(), "src", "UI", "Gameplay", "RankBadgesPanel.cs");
        Assert.True(File.Exists(path));
        string text = File.ReadAllText(path);
        Assert.Contains("namespace DarkSpace.UI.Gameplay;", text, StringComparison.Ordinal);
        Assert.Contains("public partial class RankBadgesPanel : Control, IUiHandTarget", text, StringComparison.Ordinal);
        Assert.Contains("public override void _Draw()", text, StringComparison.Ordinal);
        Assert.Contains("public override void _GuiInput(InputEvent @event)", text, StringComparison.Ordinal);
        Assert.Contains("public override void _Process(double delta)", text, StringComparison.Ordinal);
        Assert.Contains("public bool IsHandTarget(Vector2 localPosition)", text, StringComparison.Ordinal);
        Assert.Contains("DrawRect(", text, StringComparison.Ordinal);
        Assert.Contains("DrawString(", text, StringComparison.Ordinal);
        Assert.Contains("InputAction.UiConfirm", text, StringComparison.Ordinal);
        Assert.Contains("InputAction.UiTabPrev", text, StringComparison.Ordinal);
        Assert.Contains("InputAction.UiBack", text, StringComparison.Ordinal);
        Assert.Contains("MouseButton.Left", text, StringComparison.Ordinal);
        Assert.Contains("MouseButton.Right", text, StringComparison.Ordinal);
        Assert.Contains("640f, 480f", text, StringComparison.Ordinal);

        string[] forbiddenAssets =
        {
            "ResourceLoader",
            "PackedScene",
            "GD.Load",
            "res://",
            ".tscn",
            ".png",
            ".jpg",
            ".svg",
            ".wav",
            ".ogg",
            "FileAccess",
            "Console.WriteLine",
            "GD.Print",
            "System.Random",
            "new Random(",
            "DateTime.Now",
            "GetHashCode",
            "Guid",
            "C:\\Users\\",
            "E:\\_DPT",
            "http://",
            "https://",
        };
        foreach (string token in forbiddenAssets)
        {
            Assert.DoesNotContain(token, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RankBadgesPanel_IsWiredThroughHostIntoPauseFlightAndHub()
    {
        string root = RepoRoot();
        string hostPath = Path.Combine(root, "src", "UI", "Gameplay", "Ranks", "RankBadgesHost.cs");
        Assert.True(File.Exists(hostPath), "Нет хоста панели знаков отличия.");
        string host = File.ReadAllText(hostPath);
        Assert.Contains("public partial class RankBadgesHost : Control", host, StringComparison.Ordinal);
        Assert.Contains("new RankBadgesPanel", host, StringComparison.Ordinal);
        Assert.Contains("TitleRequested", host, StringComparison.Ordinal);
        Assert.Contains("SetActiveTitle", host, StringComparison.Ordinal);
        Assert.Contains("user://ranks.json", File.ReadAllText(Path.Combine(root, "src", "UI", "Gameplay", "Ranks", "Ranks.cs")), StringComparison.Ordinal);

        string pause = File.ReadAllText(Path.Combine(root, "src", "UI", "Gameplay", "PauseMenuPanel.cs"));
        Assert.Contains("RankBadgesHost", pause, StringComparison.Ordinal);
        Assert.Contains("Знаки и ранги", pause, StringComparison.Ordinal);
        Assert.Contains("OpenRanks", pause, StringComparison.Ordinal);
        Assert.Contains("PauseItem.Ranks", pause, StringComparison.Ordinal);

        string flightPath = Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.Ranks.cs");
        Assert.True(File.Exists(flightPath), "Полёт не передаёт события в знаки отличия.");
        string flight = File.ReadAllText(flightPath);
        Assert.Contains("TryHandleRanksHotkey", flight, StringComparison.Ordinal);
        Assert.Contains("RankEventMapper", flight, StringComparison.Ordinal);
        Assert.Contains("Key.J", flight, StringComparison.Ordinal);
        Assert.Contains("Ranks.ApplyEvent", flight, StringComparison.Ordinal);

        string hub = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Station", "StationHubView.cs"));
        Assert.Contains("RanksRequested", hub, StringComparison.Ordinal);

        // Смена начинается бесшовно в доковом хабе полётной сцены: пауза/знаки рангов хаба
        // обрабатываются SystemFlightView, а главное меню больше не хостит StationHubView.
        string docked = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.Station.cs"));
        Assert.Contains("OnDockedHubRanksRequested", docked, StringComparison.Ordinal);
        Assert.Contains("RanksRequested", docked, StringComparison.Ordinal);
        Assert.Contains("OpenRanks", docked, StringComparison.Ordinal);

        string menu = File.ReadAllText(Path.Combine(root, "src", "UI", "Menus", "MainMenu.cs"));
        Assert.DoesNotContain("StationHubView", menu, StringComparison.Ordinal);
        Assert.Contains("RequestSeamlessStart", menu, StringComparison.Ordinal);

        // Новых сцен нет: панель и хост собираются кодом, бесшовный мир не разделяется экранами.
        foreach (string scene in Directory.GetFiles(root, "*.tscn", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(scene);
            Assert.DoesNotContain("RankBadgesPanel", text, StringComparison.Ordinal);
            Assert.DoesNotContain("RankBadgesHost", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ExistingSectantBadgeContracts_RemainIntactAndSeparate()
    {
        Assert.True(BadgeCatalog.Validate(out string? error), error);
        Assert.Equal(15, BadgeCatalog.Count);
        Assert.Equal(11, BadgeCatalog.StandardCount);
        Assert.Equal(4, BadgeCatalog.ExceptionalCount);
        Assert.Equal(10, BadgeRanks.MaxRank);
        Assert.Equal("Высшее существо", BadgeRanks.HighestRankName);
        BadgeSystem existing = BadgeSystem.Create();
        Assert.Equal(10, existing.Award("badge_warlord").PointsAwarded);
        Assert.Equal("Высшее существо", BadgeRanks.ByRank(10).Name);

        foreach (RankBadgeDefinition definition in RankBadgeCatalog.All)
        {
            Assert.StartsWith("rank_", definition.Id, StringComparison.Ordinal);
            Assert.Null(BadgeCatalog.Find(definition.Id));
        }

        foreach (BadgeDefinition existingBadge in BadgeCatalog.All)
        {
            Assert.Null(RankBadgeCatalog.Find(existingBadge.Id));
        }

        Assert.NotEqual(15, RankBadgeCatalog.Count);
        Assert.True(RankBadgeCatalog.Count >= 24);
    }
}
