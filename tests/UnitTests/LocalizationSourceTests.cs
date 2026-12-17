using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Localization;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Проверки исходников ядра локализации: детерминизм, отсутствие Godot/случайности/системной культуры.
/// </summary>
public sealed class LocalizationSourceTests
{
    [Fact]
    public void LocalizationSources_HaveNoForbiddenApisOrGodotTypes()
    {
        string root = FindRepositoryRoot();
        string directory = Path.Combine(root, "src", "Core", "Localization");
        string[] files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.True(files.Length >= 25, $"Expected at least 25 localization core files, found {files.Length}.");
        string[] forbidden =
        {
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "System.Guid",
            "GetHashCode",
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime.Today",
            "using Godot",
            "Console.WriteLine",
            "GD.Print",
            "CurrentCulture",
            "Environment.TickCount",
            "Stopwatch",
            "Thread.Sleep",
            "TODO: [TECH]",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.False(
                    text.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(file)} contains forbidden token <{token}>.");
            }
        }
    }

    [Fact]
    public void LocalizationModule_IsNotReferencedByExistingGameplayCode()
    {
        string root = FindRepositoryRoot();
        string src = Path.Combine(root, "src");
        var offenders = new List<string>();
        foreach (string file in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            string normalized = file.Replace('\\', '/');
            if (normalized.Contains("/Core/Localization/", StringComparison.Ordinal))
            {
                continue;
            }

            // Автономная панель-превью Phase 1 не подключена к меню/игре и использует только Core/Localization.
            if (normalized.EndsWith("/src/UI/Menus/LocalizationPreviewPanel.cs", StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            if (text.Contains("DarkSpace.Core.Localization", StringComparison.Ordinal))
            {
                offenders.Add(normalized);
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void LocalizationTypes_UseExpectedNamespace()
    {
        const string expected = "DarkSpace.Core.Localization";
        Assert.Equal(expected, typeof(GameLanguage).Namespace);
        Assert.Equal(expected, typeof(PluralCategory).Namespace);
        Assert.Equal(expected, typeof(LocalizationLanguages).Namespace);
        Assert.Equal(expected, typeof(PluralRules).Namespace);
        Assert.Equal(expected, typeof(LocalizationCatalog).Namespace);
        Assert.Equal(expected, typeof(LocalizationService).Namespace);
        Assert.Equal(expected, typeof(LocalizationFormatter).Namespace);
        Assert.Equal(expected, typeof(LocalizationGlyphs).Namespace);
        Assert.Equal(expected, typeof(FontGlyphCoverage).Namespace);
        Assert.Equal(expected, typeof(LocalizationTextFitter).Namespace);
        Assert.Equal(expected, typeof(LocalizationJson).Namespace);
        Assert.Equal(expected, typeof(SampleLocalizationCatalog).Namespace);
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Repository root (DarkSpace.sln) was not found.");
    }
}
