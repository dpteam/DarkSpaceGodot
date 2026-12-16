using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты вкладки «ВИД» настроек и фона меню: кнопка «Другая планета» удалена вместе
/// с логикой reroll, а переключатели вращения/звёзд/PS1/полноэкранного режима остались.
/// </summary>
public sealed class MenuVideoSettingsTests
{
    [Fact]
    public void VideoTabScene_HasNoRerollButtonButKeepsToggles()
    {
        string repoRoot = FindRepoRoot();
        string scene = File.ReadAllText(Path.Combine(repoRoot, "src", "UI", "Menus", "SettingsPanel.tscn"));

        Assert.DoesNotContain("RerollButton", scene, StringComparison.Ordinal);
        Assert.DoesNotContain("Другая планета", scene, StringComparison.Ordinal);

        Assert.Contains("SpinToggle", scene, StringComparison.Ordinal);
        Assert.Contains("StarsToggle", scene, StringComparison.Ordinal);
        Assert.Contains("Ps1Toggle", scene, StringComparison.Ordinal);
        Assert.Contains("FullscreenToggle", scene, StringComparison.Ordinal);
        Assert.Contains("VideoHint", scene, StringComparison.Ordinal);
    }

    [Fact]
    public void MenuCode_HasNoRerollLogicAndUsesComposition()
    {
        string repoRoot = FindRepoRoot();
        string menus = Path.Combine(repoRoot, "src", "UI", "Menus");
        string settingsSource = File.ReadAllText(Path.Combine(menus, "SettingsPanel.cs"));
        string menuSource = File.ReadAllText(Path.Combine(menus, "MainMenu.cs"));
        string cosmosSource = File.ReadAllText(Path.Combine(menus, "MenuCosmosView.cs"));

        foreach (string forbidden in new[] { "RerollRequested", "OnReroll", "_rerollButton", "RerollAmbience" })
        {
            Assert.DoesNotContain(forbidden, settingsSource, StringComparison.Ordinal);
            Assert.DoesNotContain(forbidden, menuSource, StringComparison.Ordinal);
            Assert.DoesNotContain(forbidden, cosmosSource, StringComparison.Ordinal);
        }

        Assert.Contains("CreateBackdropShade", cosmosSource, StringComparison.Ordinal);
        Assert.Contains("MenuPlanetComposition", cosmosSource, StringComparison.Ordinal);
        Assert.Contains("SetSpinEnabled", cosmosSource, StringComparison.Ordinal);
        Assert.Contains("SetStarsEnabled", cosmosSource, StringComparison.Ordinal);
        Assert.Contains("SetPaused", cosmosSource, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "UI", "Menus")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория с src/UI/Menus.");
    }
}
