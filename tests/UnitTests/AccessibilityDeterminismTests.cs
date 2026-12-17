using System;
using System.IO;
using DarkSpace.Core.Accessibility;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class AccessibilityDeterminismTests
{
    [Fact]
    public void CoreSources_DoNotUseNonDeterministicApis()
    {
        string directory = Path.Combine(FindRepoRoot(), "src", "Core", "Accessibility");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "System.Random",
            "new Random(",
            "DateTime.",
            "DateTimeOffset",
            "Guid.",
            "GetHashCode",
            "Environment.TickCount",
            "Stopwatch",
        };

        foreach (string file in files)
        {
            string source = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, source, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CoreSources_DoNotDependOnGodot()
    {
        string directory = Path.Combine(FindRepoRoot(), "src", "Core", "Accessibility");
        foreach (string file in Directory.GetFiles(directory, "*.cs"))
        {
            foreach (string line in File.ReadAllLines(file))
            {
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("///", StringComparison.Ordinal)
                    || trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                Assert.DoesNotContain("using Godot", line, StringComparison.Ordinal);
                Assert.DoesNotContain("Godot.", line, StringComparison.Ordinal);
                Assert.DoesNotContain("Vector2", line, StringComparison.Ordinal);
                Assert.DoesNotContain("Vector3", line, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void PaletteProfileAndLayout_AreRepeatableWithoutHiddenState()
    {
        string firstJson = new AccessibilityProfile().ToJson();
        string secondJson = new AccessibilityProfile().ToJson();
        Assert.Equal(firstJson, secondJson);

        AccessibilityLayoutMetrics firstLayout = AccessibilityLayout.Compute(640f, 480f, 1.3f, SubtitleSize.Large);
        AccessibilityLayoutMetrics secondLayout = AccessibilityLayout.Compute(640f, 480f, 1.3f, SubtitleSize.Large);
        Assert.Equal(firstLayout, secondLayout);

        var profile = new AccessibilityProfile { ColorVision = ColorVisionMode.Deuteranopia };
        for (int i = 0; i < AccessibilityCatalog.PreviewSwatches.Count; i++)
        {
            RgbColor swatch = AccessibilityCatalog.PreviewSwatches[i];
            Assert.Equal(
                ColorVisionPalette.Apply(swatch, profile.ColorVision),
                ColorVisionPalette.Apply(swatch, profile.ColorVision));
        }

        Assert.True(AccessibilityProfile.TryFromJson(firstJson, out AccessibilityProfile parsed));
        Assert.Equal(firstJson, parsed.ToJson());
    }

    [Fact]
    public void AccessibilityPanelSource_IsStandaloneSelfDrawnAndNotWired()
    {
        string root = FindRepoRoot();
        string panelPath = Path.Combine(root, "src", "UI", "Menus", "AccessibilityPanel.cs");
        Assert.True(File.Exists(panelPath), "AccessibilityPanel.cs must exist");
        string panel = File.ReadAllText(panelPath);

        Assert.Contains("class AccessibilityPanel : Control", panel, StringComparison.Ordinal);
        Assert.Contains("IUiHandTarget", panel, StringComparison.Ordinal);
        Assert.Contains("AccessibilityProfile", panel, StringComparison.Ordinal);
        Assert.Contains("ColorVisionPalette.Apply", panel, StringComparison.Ordinal);
        Assert.Contains("AccessibilityLayout.Compute", panel, StringComparison.Ordinal);
        Assert.Contains("DrawRect", panel, StringComparison.Ordinal);
        Assert.Contains("IsActionPressed(\"ui_accept\")", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventMouse", panel, StringComparison.Ordinal);

        string[] forbiddenInPanel =
        {
            "SettingsStore",
            "SettingsPanel",
            ".tscn",
            "res://",
            "GD.Print",
            "System.Random",
            "PackedScene",
            "GetHashCode",
        };
        foreach (string line in panel.Split('\n'))
        {
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("///", StringComparison.Ordinal)
                || trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (string token in forbiddenInPanel)
            {
                Assert.DoesNotContain(token, line, StringComparison.Ordinal);
            }
        }

        // Панель не подключена к существующим меню и не имеет сцен-обёрток.
        string menusDirectory = Path.Combine(root, "src", "UI", "Menus");
        foreach (string file in Directory.GetFiles(menusDirectory, "*.cs"))
        {
            if (string.Equals(Path.GetFileName(file), "AccessibilityPanel.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Assert.DoesNotContain(
                "AccessibilityPanel",
                File.ReadAllText(file),
                StringComparison.Ordinal);
        }

        string[] scenes = Directory.GetFiles(root, "*AccessibilityPanel*.tscn", SearchOption.AllDirectories);
        Assert.Empty(scenes);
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
