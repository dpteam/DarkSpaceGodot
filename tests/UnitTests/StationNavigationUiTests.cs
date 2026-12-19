using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Проводка станционной навигации: карта, HUD-подсказки, 3D-маркер и интеграция с хабом.
/// Тесты читают исходники, потому что UI-узлы Godot не инстанцируются без движка; поведение
/// ядра (маршруты, поиск, лифт) покрыто <see cref="StationNavigatorTests"/>.
/// </summary>
public class StationNavigationUiTests
{
    [Fact]
    public void MapPanel_OwnsNavigatorSearchAndLiftWiring()
    {
        string panel = ReadSource("src/UI/Gameplay/Hub/StationMegaMapPanel.cs");
        Assert.Contains("_navigator = StationNavigator.Create(plan, _state);", panel, StringComparison.Ordinal);
        Assert.Contains("_liftDirector = StationLiftDirector.Create(_navigator.Lifts);", panel, StringComparison.Ordinal);
        Assert.Contains("public StationNavigator? Navigator", panel, StringComparison.Ordinal);
        Assert.Contains("public StationLiftDirector? LiftDirector", panel, StringComparison.Ordinal);

        // Поиск службы/NPC/комнаты: методы, ввод строки и переход к результату.
        Assert.Contains("public void BeginSearch()", panel, StringComparison.Ordinal);
        Assert.Contains("public bool CommitSearchHit()", panel, StringComparison.Ordinal);
        Assert.Contains("private void HandleSearchKey(", panel, StringComparison.Ordinal);
        Assert.Contains("_searchActive", panel, StringComparison.Ordinal);
        Assert.Contains("_navigator.Search(_searchQuery, 5)", panel, StringComparison.Ordinal);

        // Вызов лифта, ведение и горячие клавиши карты.
        Assert.Contains("public bool CallRouteLift()", panel, StringComparison.Ordinal);
        Assert.Contains("public bool RequestNavigation()", panel, StringComparison.Ordinal);
        Assert.Contains("case Key.Slash:", panel, StringComparison.Ordinal);
        Assert.Contains("case Key.L:", panel, StringComparison.Ordinal);
        Assert.Contains("case Key.T:", panel, StringComparison.Ordinal);
        Assert.Contains("NavigationTargetSelected?.Invoke", panel, StringComparison.Ordinal);
        Assert.Contains("HubZoneNavigationSelected?.Invoke", panel, StringComparison.Ordinal);

        // Диспетчер лифта идёт по тем же кадрам карты (целые миллисекунды, без DateTime).
        Assert.Contains("AdvanceLifts(delta);", panel, StringComparison.Ordinal);
    }

    [Fact]
    public void MapPanel_OpenBuildsNavigationBeforeHubSchemeRefresh()
    {
        string panel = ReadSource("src/UI/Gameplay/Hub/StationMegaMapPanel.cs");
        int open = panel.IndexOf("public void Open(MegaStationPlan plan", StringComparison.Ordinal);
        int navigator = panel.IndexOf("StationNavigator.Create(plan, _state)", open, StringComparison.Ordinal);
        int refresh = panel.IndexOf("RefreshHubScheme();", open, StringComparison.Ordinal);
        Assert.True(open >= 0 && navigator > open, "Open обязан создавать навигатор станции.");
        Assert.True(navigator < refresh, "Навигатор создаётся до сборки схемы хаба.");
    }

    [Fact]
    public void Controller_WiresMapNavigationIntoThe3dHub()
    {
        string controller = ReadSource("src/UI/Gameplay/Hub/StationHubController.cs");
        Assert.Contains("_megaMap.NavigationTargetSelected += OnMapNavigationTarget;", controller, StringComparison.Ordinal);
        Assert.Contains("_megaMap.HubZoneNavigationSelected += OnMapHubZoneNavigation;", controller, StringComparison.Ordinal);
        Assert.Contains("_hub.SetNavigationTarget(roomId, label)", controller, StringComparison.Ordinal);
        Assert.Contains("_hub.SetNavigationTargetZone(zoneId, label)", controller, StringComparison.Ordinal);
        Assert.Contains("_megaMap.NavigationTargetSelected -= OnMapNavigationTarget;", controller, StringComparison.Ordinal);
        Assert.Contains("_megaMap.HubZoneNavigationSelected -= OnMapHubZoneNavigation;", controller, StringComparison.Ordinal);
    }

    [Fact]
    public void Hub_HasSeamlessBeaconHudHintAndReset()
    {
        string nav = ReadSource("src/Gameplay/Station/StationHubView.Nav.cs");
        Assert.Contains("StationHubWaypoints.Build(_hubScheme, from, to)", nav, StringComparison.Ordinal);
        Assert.Contains("StationHubWaypoints.Next(_navWaypoints", nav, StringComparison.Ordinal);
        Assert.Contains("NavBeacon", nav, StringComparison.Ordinal);
        Assert.Contains("public bool SetNavigationTarget(int roomId, string? label)", nav, StringComparison.Ordinal);
        Assert.Contains("public void ClearNavigationTarget()", nav, StringComparison.Ordinal);

        // Маркер — обычные узлы той же сцены: без смены сцены, загрузок и шторок.
        Assert.DoesNotContain("ChangeScene", nav, StringComparison.Ordinal);
        Assert.DoesNotContain("PackedScene", nav, StringComparison.Ordinal);
        Assert.DoesNotContain("Teleport", nav, StringComparison.Ordinal);

        string hub = ReadSource("src/Gameplay/Station/StationHubView.cs");
        Assert.Contains("UpdateNavigation(dt);", hub, StringComparison.Ordinal);
        Assert.Contains("_hud.NavHintText", hub, StringComparison.Ordinal);
        Assert.Contains("navKey.PhysicalKeycode == Key.T", hub, StringComparison.Ordinal);

        string overlay = ReadSource("src/Gameplay/Station/HubHudOverlay.cs");
        Assert.Contains("public string NavHintText", overlay, StringComparison.Ordinal);
        Assert.Contains("DrawNavHintBar(font);", overlay, StringComparison.Ordinal);
        Assert.Contains("HudLayoutZones.StationBottomHint", overlay, StringComparison.Ordinal);

        // Станция пересобирается — старое ведение сбрасывается вместе с геометрией.
        string mega = ReadSource("src/Gameplay/Station/StationHubView.Mega.cs");
        int clear = mega.IndexOf("private void ClearMegaHubAnnexes()", StringComparison.Ordinal);
        int reset = mega.IndexOf("ClearNavigationTarget();", clear, StringComparison.Ordinal);
        Assert.True(clear >= 0 && reset > clear, "ClearMegaHubAnnexes обязан сбрасывать ведение.");
    }

    [Fact]
    public void StationNavigationCore_IsDeterministicAndEngineFree()
    {
        string[] files =
        {
            "src/Core/Station/Nav/StationNavigator.cs",
            "src/Core/Station/Nav/StationLiftDirector.cs",
            "src/Core/Station/Nav/StationHubWaypoints.cs",
        };
        foreach (string file in files)
        {
            string source = ReadSource(file);
            Assert.DoesNotContain("System.Random", source, StringComparison.Ordinal);
            Assert.DoesNotContain("DateTime.Now", source, StringComparison.Ordinal);
            Assert.DoesNotContain("Guid.", source, StringComparison.Ordinal);
            Assert.DoesNotContain("GetHashCode", source, StringComparison.Ordinal);
            Assert.DoesNotContain("using Godot", source, StringComparison.Ordinal);
        }

        // HUD-строка ведения сидит в существующей зоне раскладки: новых зон/панелей не добавляем.
        string layout = ReadSource("src/Core/UI/HudLayoutModel.cs");
        Assert.Contains("StationBottomHint", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("StationNavHint", layout, StringComparison.Ordinal);
    }

    private static string ReadSource(string relativePath)
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Не найден файл: " + path);
        return File.ReadAllText(path);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Core", "Station", "Nav")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория от " + AppContext.BaseDirectory);
    }
}