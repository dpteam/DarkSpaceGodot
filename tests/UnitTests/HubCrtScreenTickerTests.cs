using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессия бегущей строки CRT-экранов хаба: доска контрактов рисовала шутку табло рейсов
/// по умолчанию, потому что <c>ConfigureContracts</c> задавал <c>_footer</c>, а тикер
/// (<c>DrawTypedFooter</c>) читает <c>_jokes</c>.
/// </summary>
public class HubCrtScreenTickerTests
{
    [Fact]
    public void ContractsBoardTickerUsesItsOwnFooter()
    {
        string source = ReadSource("src", "Gameplay", "Station", "HubCrtScreen.cs");
        string contracts = ExtractMethod(source, "public void ConfigureContracts");

        // Доска контрактов обязана наполнять тикер своими строками, а не оставлять дефолт табло.
        Assert.Contains("_jokes = new[] { _footer };", contracts, StringComparison.Ordinal);
        Assert.Contains("_rows =", contracts, StringComparison.Ordinal);

        // Тикер действительно рисуется из _jokes (иначе присваивание выше бессмысленно).
        string typedFooter = ExtractMethod(source, "private void DrawTypedFooter");
        Assert.Contains("_jokes[jokeIndex]", typedFooter, StringComparison.Ordinal);
    }

    [Fact]
    public void ContractsBoardHighlightsOnlyVisibleRows()
    {
        // Подсветка шла по всем строкам списка, а рисуются максимум три: при длинном списке
        // курсор на пару секунд исчезал с доски.
        string source = ReadSource("src", "Gameplay", "Station", "HubCrtScreen.cs");
        string contracts = ExtractMethod(source, "private void DrawContracts");
        Assert.Contains("int visibleRows = Math.Min(3, _rows.Length);", contracts, StringComparison.Ordinal);
        Assert.Contains("% visibleRows", contracts, StringComparison.Ordinal);
    }

    [Fact]
    public void HubWiresContractRowsIntoTheContractsBoard()
    {
        string world = ReadSource("src", "Gameplay", "Station", "StationHubView.World.cs");
        Assert.Contains("_crtContracts?.ConfigureContracts(_contractRows);", world, StringComparison.Ordinal);
    }

    private static string ExtractMethod(string source, string signature)
    {
        int start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"В исходнике нет метода «{signature}».");
        int end = source.IndexOf("\n    }", start, StringComparison.Ordinal);
        Assert.True(end > start, $"Не найден конец метода «{signature}».");
        return source[start..end];
    }

    private static string ReadSource(params string[] parts)
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        var path = Path.Combine(root!, Path.Combine(parts));
        Assert.True(File.Exists(path), $"Не найден файл {path}.");
        return File.ReadAllText(path);
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}