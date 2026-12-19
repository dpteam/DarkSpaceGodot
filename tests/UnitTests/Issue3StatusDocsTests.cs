using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Согласованность аудита <c>docs/issue-3-status.md</c> с кодом и правилами проекта: все 24 пункта
/// issue #3 (включая комментарии 16–24) разобраны, статусы сходятся со сводкой, а каждый упомянутый
/// путь репозитория существует.
/// </summary>
/// <remarks>
/// Движок не поднимается: тест читает только документ и файловую систему. Нужен, чтобы аудит не
/// «протух» — если модуль/тест/документ из таблицы переименуют или удалят, тест упадёт и заставит
/// обновить статус, а не оставить ложное «сделано».
/// </remarks>
public sealed class Issue3StatusDocsTests
{
    /// <summary>Путь к документу аудита issue #3 (через <c>/</c> от корня репозитория).</summary>
    private const string DocsPath = "docs/issue-3-status.md";

    /// <summary>Префикс reviewed golden-хеша снимка мира.</summary>
    private const string GoldenPrefix = "7dcd9848";

    /// <summary>Версия формата снимка, которая не должна меняться из-за UI/доков.</summary>
    private const string SnapshotFormat = "darkspace-snapshot-v9";

    /// <summary>Документ существует, непуст и содержит кириллицу в UTF-8.</summary>
    [Fact]
    public void DocExistsAndIsUtf8Russian()
    {
        string docs = ReadDocs();

        Assert.True(docs.Length > 2000, "Документ аудита подозрительно короткий.");
        Assert.Contains("issue #3", docs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Сделано", docs, StringComparison.Ordinal);
        Assert.Contains("Частично", docs, StringComparison.Ordinal);
        Assert.DoesNotContain("\uFFFD", docs, StringComparison.Ordinal);
    }

    /// <summary>В документе есть раздел на каждый из 24 пунктов issue #3.</summary>
    [Fact]
    public void DocCoversAllIssueItems()
    {
        string docs = ReadDocs();

        string[] requiredSections =
        {
            "## 1. Секретные косметические предметы",
            "## 2. 1/3 лицо игрока",
            "## 3. Звуки и эффекты ходьбы + красться",
            "## 4. Активности на планете",
            "## 5. Малые сроки контрактов",
            "## 6. Система ачивок",
            "## 7. Текстовый чат",
            "## 8. Боевые питомцы",
            "## 9. TTS не читает цифры",
            "## 10. Процедурный хаб и бесшовные проходы",
            "## 11. 1/3 лицо корабля",
            "## 12. Сброс креатива при загрузке сейва",
            "## 13. Konami-код",
            "## 14. Больше процедурной музыки + проигрыватель в меню",
            "## 15. Профили звуков + секретный TTS",
            "## 16. 3D-карта мироздания",
            "## 17. Разнообразие рас, меньше роботов и мягкие коллизии",
            "## 18. Позиция окна при выходе в меню",
            "## 19. Сломанный обзор мышью",
            "## 20. Много жителей, ходят только по хабу",
            "## 21. Мало ПК и терминалов",
            "## 22. Нельзя ходить в лифте",
            "## 23. Щели и разгерметизация лифта",
            "## 24. Boundary камеры",
        };

        foreach (string section in requiredSections)
        {
            Assert.Contains(section, docs, StringComparison.Ordinal);
        }
    }

    /// <summary>Комментарии 16–19 ссылаются на ветки/worktree и содержат «что осталось» и приоритет.</summary>
    [Fact]
    public void NewIssueCommentsDocumentWorktreesAndRemainingWork()
    {
        string docs = ReadDocs();
        string[] worktrees =
        {
            "issue-3d-universe-map",
            "issue-npc-races",
            "issue-window-position",
            "issue-mouse-look",
        };

        foreach (string worktree in worktrees)
        {
            Assert.Contains(worktree, docs, StringComparison.Ordinal);
        }

        foreach (int index in new[] { 16, 17, 18, 19 })
        {
            string section = ReadSection(docs, index);
            Assert.Contains("Что осталось", section, StringComparison.Ordinal);
            Assert.Contains("Приоритет", section, StringComparison.Ordinal);
            Assert.Contains("Бесшовный мир", section, StringComparison.Ordinal);
        }
    }

    /// <summary>Комментарии 20–24 ссылаются на ветки, содержат «что осталось», приоритет и бесшовный мир.</summary>
    [Fact]
    public void LatestIssueCommentsDocumentBranchesAndRemainingWork()
    {
        string docs = ReadDocs();
        string[] branches =
        {
            "zz/npc-races",
            "zz/hub-proc-full",
            "zz/currency-exchange",
            "zz/alien-media",
            "zz/scientific-labs",
            "zz/shipyard-ui",
            "zz/arcade-mp",
            "station-nav",
            "zz/stations-mega",
            "zz/seamless-architecture",
            "zz/transitions",
            "zz/view-sneak",
            "zz/mouse-touch-ux",
        };

        foreach (string branch in branches)
        {
            Assert.Contains(branch, docs, StringComparison.Ordinal);
        }

        foreach (int index in new[] { 20, 21, 22, 23, 24 })
        {
            string section = ReadSection(docs, index);
            Assert.Contains("Коммиты/ветки", section, StringComparison.Ordinal);
            Assert.Contains("Что осталось", section, StringComparison.Ordinal);
            Assert.Contains("Приоритет", section, StringComparison.Ordinal);
            Assert.Contains("Бесшовный мир", section, StringComparison.Ordinal);
        }
    }

    /// <summary>Сводная таблица содержит ровно 24 строки, и счётчики статусов совпадают с заголовками разделов.</summary>
    [Fact]
    public void SummaryMatchesSectionStatuses()
    {
        string docs = ReadDocs();

        var summary = new List<(int Index, string Status)>();
        foreach (string line in docs.Split('\n'))
        {
            Match row = Regex.Match(line, "^\\|\\s*(\\d{1,2})\\s*\\|[^|]*\\|([^|]*)\\|", RegexOptions.None);
            if (row.Success
                && int.TryParse(row.Groups[1].Value, out int index)
                && index is >= 1 and <= 24
                && summary.TrueForAll(entry => entry.Index != index))
            {
                summary.Add((index, NormalizeStatus(row.Groups[2].Value)));
            }
        }

        Assert.Equal(24, summary.Count);
        Assert.Equal(24, summary.ConvertAll(entry => entry.Index).Distinct().Count());

        int done = 0;
        int partial = 0;
        int notDone = 0;
        foreach ((int index, string status) in summary)
        {
            Assert.True(
                status is "Сделано" or "Частично" or "Не сделано",
                $"Пункт {index}: неизвестный статус «{status}».");

            int sectionStatus = ReadSectionStatus(docs, index);
            Assert.True(
                SectionMatchesStatus(sectionStatus, status),
                $"Пункт {index}: сводка «{status}», а в разделе «{StatusText(docs, index)}».");

            if (status == "Не сделано")
            {
                notDone++;
            }
            else if (status == "Частично")
            {
                partial++;
            }
            else
            {
                done++;
            }
        }

        Assert.Equal(7, done);
        Assert.Equal(16, partial);
        Assert.Equal(1, notDone);
        Assert.Contains("**7 сделано**, **16 частично**, **1 не сделано**", docs, StringComparison.Ordinal);
    }

    /// <summary>Каждый путь вида <c>src/…</c>, <c>tests/…</c>, <c>docs/…</c> в кавычках существует в репозитории.</summary>
    [Fact]
    public void ReferencedRepositoryPathsExist()
    {
        string docs = ReadDocs();
        string root = FindRepositoryRoot();
        var missing = new List<string>();

        foreach (Match match in Regex.Matches(docs, "`((?:src|tests|docs)/[^`\\s]*)`"))
        {
            string path = match.Groups[1].Value;
            if (path.Contains('*') || path.Contains('<') || path.Contains('…'))
            {
                continue;
            }

            string full = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full) && !Directory.Exists(full))
            {
                missing.Add(path);
            }
        }

        Assert.True(
            missing.Count == 0,
            "В docs/issue-3-status.md указаны несуществующие пути: " + string.Join(", ", missing));
    }

    /// <summary>Документ фиксирует golden-снимок и запреты (бесшовный мир, без новых сцен).</summary>
    [Fact]
    public void DocRecordsGoldenAndSeamlessConstraints()
    {
        string docs = ReadDocs();

        Assert.Contains(GoldenPrefix, docs, StringComparison.Ordinal);
        Assert.Contains(SnapshotFormat, docs, StringComparison.Ordinal);
        Assert.Contains("бесшовн", docs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("P1", docs, StringComparison.Ordinal);
        Assert.DoesNotContain("TODO", docs, StringComparison.Ordinal);
        Assert.DoesNotContain("TBD", docs, StringComparison.Ordinal);
    }

    /// <summary>Текст раздела от заголовка «## N. …» до следующего раздела.</summary>
    /// <param name="docs">Текст документа.</param>
    /// <param name="index">Номер пункта issue.</param>
    /// <returns>Тело раздела (без заголовка).</returns>
    private static string ReadSection(string docs, int index)
    {
        Match heading = Regex.Match(docs, "^## " + index + "\\. [^\n]*$", RegexOptions.Multiline);
        Assert.True(heading.Success, $"Нет заголовка «## {index}. …».");

        int start = heading.Index + heading.Length;
        Match next = Regex.Match(docs[start..], "^## \\d+\\. ", RegexOptions.Multiline);
        int end = next.Success ? start + next.Index : docs.Length;
        return docs[start..end];
    }

    /// <summary>Читает документ как UTF-8 и приводит переводы строк к <c>\n</c>.</summary>
    private static string ReadDocs()
    {
        string full = Path.Combine(FindRepositoryRoot(), DocsPath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Не найден {DocsPath}.");
        return File.ReadAllText(full, Encoding.UTF8).Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>Строка статуса раздела (<c>## N. … — Статус</c>) без разметки.</summary>
    /// <param name="docs">Текст документа.</param>
    /// <param name="index">Номер пункта issue.</param>
    /// <returns>Нормализованный статус или пустая строка.</returns>
    private static int ReadSectionStatus(string docs, int index)
    {
        string status = StatusText(docs, index);
        return status.StartsWith("Не сделано", StringComparison.Ordinal)
            ? 2
            : status.StartsWith("Частично", StringComparison.Ordinal)
                ? 1
                : status.StartsWith("Сделано", StringComparison.Ordinal)
                    ? 0
                    : -1;
    }

    /// <summary>Текст статуса из заголовка раздела.</summary>
    private static string StatusText(string docs, int index)
    {
        Match heading = Regex.Match(docs, "^## " + index + "\\. [^\n]*$", RegexOptions.Multiline);
        Assert.True(heading.Success, $"Нет заголовка «## {index}. …».");

        int dash = heading.Value.IndexOf('—', StringComparison.Ordinal);
        Assert.True(dash >= 0, $"В заголовке «{heading.Value}» нет статуса после «—».");
        return heading.Value[(dash + 1)..].Trim();
    }

    /// <summary>Совпадает ли статус раздела со статусом сводки с учётом пояснений в скобках.</summary>
    private static bool SectionMatchesStatus(int sectionStatus, string summaryStatus) => summaryStatus switch
    {
        "Не сделано" => sectionStatus == 2,
        "Частично" => sectionStatus == 1,
        "Сделано" => sectionStatus == 0,
        _ => false,
    };

    /// <summary>Убирает жирный шрифт и пояснения, оставляя только статус сводки.</summary>
    private static string NormalizeStatus(string cell)
    {
        string text = cell.Replace("*", string.Empty, StringComparison.Ordinal).Trim();
        int open = text.IndexOf('(', StringComparison.Ordinal);
        if (open >= 0)
        {
            text = text[..open].Trim();
        }

        return text;
    }

    /// <summary>Корень репозитория (по маркеру <c>DarkSpace.sln</c>).</summary>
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

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}