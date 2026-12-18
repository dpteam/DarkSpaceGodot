using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Согласованность карты переноса <c>docs/xna-prototype-mapping.md</c>: каждый модуль XNA-прототипа описан,
/// решение взято из фиксированного словаря, а guard'ы детерминизма, безопасности и бесшовного мира не потеряны.
/// </summary>
/// <remarks>
/// Движок не поднимается: тест читает только документацию и проверяет существование путей из обратных кавычек,
/// чтобы карта не протухала после переименований в <c>src/</c> и <c>servers/</c>.
/// </remarks>
public sealed class XnaPrototypeMappingDocTests
{
    /// <summary>Путь к карте переноса относительно корня репозитория.</summary>
    private const string DocPath = "docs/xna-prototype-mapping.md";

    /// <summary>Модули XNA-прототипа, которые обязаны иметь собственный блок.</summary>
    private static readonly string[] LegacyModules =
    [
        "AchievementSystem",
        "EarnedAchievements",
        "CRC32",
        "UserString",
        "StringChecker",
        "Tutorial",
        "Slider",
        "ActivatableSlider",
        "NetPlayer",
        "MenuMode",
        "MenuType",
        "LiquidBuffer",
        "checkingLiquid",
        "JoinableSession",
        "ChatLine",
        "ControlDesc",
        "Pet",
        "Location",
        "Vector2i",
        "Mech",
        "NetMessageId",
        "SendDataId",
        "NetMode",
        "StorageDeviceManager",
        "ToStringExtensions",
        "Program",
        "crash log",
    ];

    /// <summary>Обязательные поля описания модуля.</summary>
    private static readonly string[] RequiredFields =
    [
        "| Что это |",
        "| Куда |",
        "| Решение |",
        "| Причина |",
        "| Риски |",
        "| Тесты |",
        "| Фаза |",
    ];

    private static readonly Regex Decision = new(
        @"^\| Решение \| \*\*(?<decision>[^*]+)\*\*",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex RepoPath = new(
        @"`(?<path>(?:src|servers|tests|tools|docs)/[^`]+)`",
        RegexOptions.Compiled);

    private static readonly HashSet<string> AllowedDecisions = new(StringComparer.Ordinal)
    {
        "Переносим",
        "Адаптируем",
        "Откладываем",
        "Отклоняем",
    };

    [Fact]
    public void DocExistsAndIsValidUtf8()
    {
        string doc = ReadDoc();

        Assert.Contains("Карта переноса модулей DarkSpaceXna", doc, StringComparison.Ordinal);
        Assert.Contains("Что уже есть и дублировать нельзя", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("\uFFFD", doc, StringComparison.Ordinal);
        Assert.Matches("[А-Яа-я]", doc);
        Assert.EndsWith("\n", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("\n\n\n", doc, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryLegacyModuleHasOwnSectionWithAllFields()
    {
        string doc = Normalize(ReadDoc());
        string[] sections = doc.Split("\n#### ", StringSplitOptions.None).Skip(1).ToArray();
        Assert.NotEmpty(sections);

        foreach (string module in LegacyModules)
        {
            string? section = sections.FirstOrDefault(
                value => value.Split('\n', 2)[0].Contains(module, StringComparison.Ordinal));
            Assert.True(section is not null, $"Нет блока для модуля {module}.");

            foreach (string field in RequiredFields)
            {
                Assert.Contains(field, section!, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void EveryDecisionUsesFixedVocabulary()
    {
        string doc = Normalize(ReadDoc());
        MatchCollection matches = Decision.Matches(doc);

        Assert.Equal(17, matches.Count);
        foreach (Match match in matches)
        {
            string decision = match.Groups["decision"].Value.Trim();
            Assert.Contains(decision, AllowedDecisions);
        }
    }

    [Fact]
    public void SummaryTableListsEveryModule()
    {
        string doc = Normalize(ReadDoc());

        Assert.Contains("| Модуль | Решение | Куда ложится | Фаза |", doc, StringComparison.Ordinal);
        foreach (string module in LegacyModules)
        {
            Assert.Contains("`" + module + "`", doc, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DocKeepsDeterminismAndSnapshotGuards()
    {
        string doc = ReadDoc();

        Assert.Contains("darkspace-snapshot-v9", doc, StringComparison.Ordinal);
        Assert.Contains(
            "7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee",
            doc,
            StringComparison.Ordinal);
        Assert.DoesNotContain("darkspace-snapshot-v10", doc, StringComparison.Ordinal);
        Assert.Contains("DeterministicRandom", doc, StringComparison.Ordinal);
        Assert.Contains("System.Random", doc, StringComparison.Ordinal);
        Assert.Contains("GetHashCode", doc, StringComparison.Ordinal);
        Assert.Contains("StringComparer.Ordinal", doc, StringComparison.Ordinal);
        Assert.Contains("SimTime", doc, StringComparison.Ordinal);
    }

    [Fact]
    public void DocKeepsSecurityAndSeamlessGuards()
    {
        string doc = ReadDoc();

        Assert.Contains("XNA", doc, StringComparison.Ordinal);
        Assert.Contains("Xbox", doc, StringComparison.Ordinal);
        Assert.Contains("только на сервере", doc, StringComparison.Ordinal);
        Assert.Contains("не тащим", doc, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("бесшовн", doc, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("LowSpec", doc, StringComparison.Ordinal);
        Assert.Contains("640×480", doc, StringComparison.Ordinal);
        Assert.Contains("ProtocolVersion", doc, StringComparison.Ordinal);
    }

    [Fact]
    public void ReferencedRepositoryPathsExist()
    {
        string doc = ReadDoc();
        string root = FindRepoRoot();
        var missing = new List<string>();

        foreach (Match match in RepoPath.Matches(doc))
        {
            string path = match.Groups["path"].Value.Trim();
            if (path.Contains('*') || path.Contains('<') || path.Contains('>'))
            {
                continue;
            }

            if (!path.EndsWith(".cs", StringComparison.Ordinal) && !path.EndsWith(".md", StringComparison.Ordinal))
            {
                continue;
            }

            string full = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
            {
                missing.Add(path);
            }
        }

        Assert.True(missing.Count == 0, "В карте есть несуществующие пути: " + string.Join(", ", missing));
    }

    [Fact]
    public void DocHasNoTabsOrTrailingWhitespace()
    {
        string doc = ReadDoc();
        Assert.DoesNotContain("\t", doc, StringComparison.Ordinal);

        string[] lines = doc.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            Assert.Equal(lines[i], lines[i].TrimEnd());
        }
    }

    /// <summary>Читает документ в строгом UTF-8 (битый файл должен падать, а не молча заменяться).</summary>
    private static string ReadDoc()
    {
        string full = Path.Combine(FindRepoRoot(), DocPath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Нет файла {DocPath}.");
        return new UTF8Encoding(false, true).GetString(File.ReadAllBytes(full));
    }

    private static string Normalize(string source)
    {
        return source.Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>Корень репозитория (по маркеру <c>DarkSpace.sln</c>).</summary>
    private static string FindRepoRoot()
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

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}