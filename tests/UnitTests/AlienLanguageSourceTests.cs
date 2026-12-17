using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Language;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты изоляции языкового модуля: запрещённые API, отсутствие интеграции и пространства имён.</summary>
public sealed class AlienLanguageSourceTests
{
    [Fact]
    public void LanguageSources_HaveNoForbiddenApisOrGodotTypes()
    {
        string root = AlienLanguageTestKit.FindRepositoryRoot();
        string directory = Path.Combine(root, "src", "Core", "Language");
        string[] files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.True(files.Length >= 10, $"Ожидалось минимум 10 файлов модуля, найдено {files.Length}.");
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "using Godot",
            "Console.WriteLine",
            "GD.Print",
            "Environment.TickCount",
            "Stopwatch",
            "CultureInfo.CurrentCulture",
            "TODO: [TECH]",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.False(
                    text.Contains(token, StringComparison.OrdinalIgnoreCase),
                    $"{Path.GetFileName(file)} содержит запрещённый токен «{token}».");
            }
        }
    }

    [Fact]
    public void LanguageModule_IsNotReferencedOutsideItsFolder()
    {
        string root = AlienLanguageTestKit.FindRepositoryRoot();
        string src = Path.Combine(root, "src");
        var offenders = new List<string>();
        foreach (string file in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            string normalized = file.Replace('\\', '/');
            if (normalized.Contains("/Core/Language/", StringComparison.Ordinal))
            {
                continue;
            }

            // TTS Phase 1 — единственный разрешённый потребитель языкового модуля: сервис озвучки
            // превращает фонемы языка в процедурную речь. Все остальные файлы вне Core/Language
            // по-прежнему не должны ссылаться на языковые типы.
            if (normalized.EndsWith("/src/Gameplay/Audio/TtsService.cs", StringComparison.Ordinal))
            {
                continue;
            }

            // Phase 1 UI — автономная панель AlienLanguagePanel (не подключена к сценам): рисует
            // глифы, книгу фраз, словарь и голос из языкового ядра. Это единственный UI-потребитель.
            if (normalized.EndsWith("/src/UI/Gameplay/AlienLanguagePanel.cs", StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            if (text.Contains("DarkSpace.Core.Language", StringComparison.Ordinal)
                || text.Contains("AlienLanguage", StringComparison.Ordinal)
                || text.Contains("AlienScript", StringComparison.Ordinal))
            {
                offenders.Add(normalized);
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void LanguageTypes_UseExpectedNamespace()
    {
        const string expected = "DarkSpace.Core.Language";
        Assert.Equal(expected, typeof(AlienLanguage).Namespace);
        Assert.Equal(expected, typeof(AlienPhonology).Namespace);
        Assert.Equal(expected, typeof(AlienLexicon).Namespace);
        Assert.Equal(expected, typeof(AlienGrammar).Namespace);
        Assert.Equal(expected, typeof(AlienPhrase).Namespace);
        Assert.Equal(expected, typeof(AlienScript).Namespace);
        Assert.Equal(expected, typeof(AlienGlyph).Namespace);
        Assert.Equal(expected, typeof(AlienGlyphAtlas).Namespace);
        Assert.Equal(expected, typeof(AlienVoiceProfile).Namespace);
        Assert.Equal(expected, typeof(AlienLanguageState).Namespace);
        Assert.Equal(expected, typeof(AlienLanguageSaveState).Namespace);
        Assert.Equal(expected, typeof(AlienScriptSaveState).Namespace);
        Assert.Equal(expected, typeof(AlienLanguageException).Namespace);
    }

    [Fact]
    public void Phase0Document_ExistsAndDescribesContract()
    {
        string root = AlienLanguageTestKit.FindRepositoryRoot();
        string path = Path.Combine(root, "docs", "alien-language-phase0.md");
        Assert.True(File.Exists(path), "Не найден docs/alien-language-phase0.md.");
        string text = File.ReadAllText(path);
        Assert.Contains("Phase 0", text, StringComparison.Ordinal);
        Assert.Contains("TTS", text, StringComparison.Ordinal);
        Assert.Contains("schema 1", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Не входит", text, StringComparison.OrdinalIgnoreCase);
    }
}