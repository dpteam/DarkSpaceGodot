using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессия Issue #3, комментарий 19: HUD не должен перехватывать движение мыши, а обзор —
/// зависеть от content scale (stretch). Тесты читают исходники/сцену: Godot-узлы в unit-тестах
/// недоступны, но именно эти два места ломали обзор.
/// </summary>
public class FlightPointerInputTests
{
    [Fact]
    public void AtmosphericFlightHud_IsPointerTransparent()
    {
        string source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src",
            "UI",
            "Gameplay",
            "Landing",
            "AtmosphericFlightHud.cs"));

        Assert.Contains("MouseFilter = MouseFilterEnum.Ignore", source, StringComparison.Ordinal);
    }

    [Fact]
    public void FlightScene_HudControls_DoNotSwallowMouseMotion()
    {
        string scene = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src",
            "Gameplay",
            "Ship",
            "SystemFlightView.tscn"));
        string[] lines = scene.Split('\n');

        int controls = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (!line.StartsWith("[node", StringComparison.Ordinal)
                || !line.Contains("type=\"Control\"", StringComparison.Ordinal)
                || !line.Contains("parent=\"Hud\"", StringComparison.Ordinal))
            {
                continue;
            }

            controls++;
            bool ignoresPointer = false;
            for (int j = i + 1; j < Math.Min(lines.Length, i + 16); j++)
            {
                if (lines[j].StartsWith("[node", StringComparison.Ordinal))
                {
                    break;
                }

                if (lines[j].Contains("mouse_filter = 2", StringComparison.Ordinal))
                {
                    ignoresPointer = true;
                    break;
                }
            }

            Assert.True(ignoresPointer, $"HUD Control в SystemFlightView.tscn перехватывает мышь: {line.Trim()}");
        }

        Assert.True(controls >= 5, "Ожидались HUD-контролы полёта (Scanner/Map/Market/Computer/Guide).");
    }

    [Theory]
    [InlineData("src", "Gameplay", "Ship", "SystemFlightView.cs")]
    [InlineData("src", "Gameplay", "Ship", "SystemFlightView.Interior.cs")]
    [InlineData("src", "Gameplay", "Station", "StationHubView.cs")]
    [InlineData("src", "UI", "Gameplay", "PhotoModeOverlay.cs")]
    public void CameraLook_UsesScreenRelativeHelper(string first, string second, string third, string file)
    {
        string source = File.ReadAllText(Path.Combine(FindRepoRoot(), first, second, third, file));

        Assert.Contains("MouseLookMotion.Delta", source, StringComparison.Ordinal);
        Assert.DoesNotContain("motion.Relative", source, StringComparison.Ordinal);
    }

    [Fact]
    public void FlightView_ProcessesLookBeforeGui()
    {
        string root = FindRepoRoot();
        string flight = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.cs"));
        string input = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.Interior.cs"));

        Assert.Contains("TryHandleFlightPointerLook", flight, StringComparison.Ordinal);
        Assert.Contains("TryHandleFlightPointerLook(@event)", input, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Core"))
                && Directory.Exists(Path.Combine(directory.FullName, "src", "UI")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не удалось найти корень репозитория по src/Core и src/UI.");
    }
}