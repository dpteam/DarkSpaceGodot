using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты чистого каталога «Что нового»: версия, ограничения строк,
/// отсутствие скрытых/сезонных деталей и стабильность текстового вывода.
/// </summary>
public sealed class WhatsNewCatalogTests
{
    [Fact]
    public void Catalog_HasEntriesWithinLengthLimits()
    {
        IReadOnlyList<WhatsNewEntry> entries = WhatsNewCatalog.Entries;

        Assert.NotEmpty(entries);
        Assert.True(entries.Count <= 10, $"слишком длинный список: {entries.Count}");
        var titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (WhatsNewEntry entry in entries)
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Title));
            Assert.False(string.IsNullOrWhiteSpace(entry.Summary));
            Assert.True(entry.Title.Length <= WhatsNewCatalog.MaxTitleLength, entry.Title);
            Assert.True(entry.Summary.Length <= WhatsNewCatalog.MaxSummaryLength, entry.Title);
            Assert.True(titles.Add(entry.Title), $"дубликат заголовка: {entry.Title}");
        }
    }

    [Fact]
    public void Catalog_CoversKeyVisibleFeatures_WithoutHiddenSpoilers()
    {
        string all = string.Join(" | ", WhatsNewCatalog.ToPlainLines(WhatsNewCatalog.DefaultVersion));
        Assert.Contains("пинг", all, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Сходка недели", all);
        Assert.Contains("Живая станция", all);
        Assert.Contains("Профили полёта", all);
        Assert.Contains("Портальные переходы", all);
        Assert.Contains("Колесо эмоций", all);

        string[] forbidden =
        {
            "пасхал",
            "1 апреля",
            "первое апреля",
            "праздник",
            "секрет",
            "easter",
            "april",
            "DateTime.Now",
        };
        foreach (string word in forbidden)
        {
            Assert.DoesNotContain(word, all, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Catalog_IncludesFixesEntry()
    {
        string all = string.Join(" | ", WhatsNewCatalog.ToPlainLines(WhatsNewCatalog.DefaultVersion));
        Assert.Contains("Меню и исправления", all);
        Assert.Contains("Пресеты звука", all);
        Assert.Contains("Скопировать диагностику", all);
        Assert.Contains("Продолжить", all);
    }

    [Fact]
    public void Catalog_DescriptionsStayCompactForSingleLine()
    {
        foreach (WhatsNewEntry entry in WhatsNewCatalog.Entries)
        {
            // На 640×480 при ширине панели ~584 px в одну строку помещается ~85 символов.
            Assert.True(entry.Summary.Length <= 78, $"{entry.Title}: {entry.Summary.Length} символов");
        }
    }

    [Fact]
    public void NormalizeVersion_CleansInputAndFallsBackToDefault()
    {
        Assert.Equal(WhatsNewCatalog.DefaultVersion, WhatsNewCatalog.NormalizeVersion(null));
        Assert.Equal(WhatsNewCatalog.DefaultVersion, WhatsNewCatalog.NormalizeVersion("   "));
        Assert.Equal(WhatsNewCatalog.DefaultVersion, WhatsNewCatalog.NormalizeVersion("\t\n"));
        Assert.Equal("0.2.1-Alpha2", WhatsNewCatalog.NormalizeVersion("  0.2.1-Alpha2  "));
        Assert.Equal("0.2.1 Alpha2", WhatsNewCatalog.NormalizeVersion("0.2.1\n Alpha2"));
        Assert.Equal("0.2.1 Alpha2", WhatsNewCatalog.NormalizeVersion("0.2.1\0 Alpha2"));

        string longVersion = new('9', WhatsNewCatalog.MaxVersionLength + 40);
        string normalized = WhatsNewCatalog.NormalizeVersion(longVersion);
        Assert.Equal(WhatsNewCatalog.MaxVersionLength, normalized.Length);
    }

    [Fact]
    public void VersionBadgeAndLabel_UseNormalizedVersion()
    {
        Assert.Equal("v0.2.1-Alpha2", WhatsNewCatalog.VersionBadge(null));
        Assert.Equal("v1.2.3", WhatsNewCatalog.VersionBadge(" 1.2.3 "));
        Assert.Equal("версия 0.2.1-Alpha2", WhatsNewCatalog.VersionLabel(""));
    }

    [Fact]
    public void ToPlainLines_HasHeaderAndOneLinePerEntry()
    {
        IReadOnlyList<string> lines = WhatsNewCatalog.ToPlainLines("9.9.9-test");

        Assert.Equal(WhatsNewCatalog.Entries.Count + 1, lines.Count);
        Assert.Contains("9.9.9-test", lines[0]);
        for (int i = 0; i < WhatsNewCatalog.Entries.Count; i++)
        {
            Assert.Contains(WhatsNewCatalog.Entries[i].Title, lines[i + 1]);
            Assert.Contains(WhatsNewCatalog.Entries[i].Summary, lines[i + 1]);
        }
    }
}
