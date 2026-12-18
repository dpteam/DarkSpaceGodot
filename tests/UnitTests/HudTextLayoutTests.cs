using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии вёрстки HUD 640×480: перенос/обрезка по словам, резерв ширины под соседнюю колонку,
/// высотный бюджет карточки станции и видимость компактного чата без сообщений.
/// </summary>
/// <remarks>
/// Проверяется чистая логика ядра, поэтому шрифт подменяется детерминированным измерением
/// «6 px на символ» — как средняя кириллическая литера fallback-шрифта.
/// </remarks>
public sealed class HudTextLayoutTests
{
    private const float FakeGlyphWidth = 6.0f;

    private static float Measure(string text) => text.Length * FakeGlyphWidth;

    [Fact]
    public void ReserveWidth_LeavesRoomForRightColumnAndGap()
    {
        Assert.Equal(640f - 12f - 12f - 200f - 8f, HudTextLayout.ReserveWidth(640f, 12f, 12f, 200f, 8f), 3);
        Assert.Equal(616f, HudTextLayout.ReserveWidth(640f, 12f, 12f, 0f, 8f), 3);
        Assert.Equal(0f, HudTextLayout.ReserveWidth(640f, 400f, 12f, 300f, 10f), 3);
        Assert.Equal(0f, HudTextLayout.ReserveWidth(float.NaN, 12f, 12f, 100f, 8f), 3);
        Assert.Equal(0f, HudTextLayout.ReserveWidth(-640f, 12f, 12f, 100f, 8f), 3);
    }

    [Fact]
    public void StationTitle_FittedInsideReservedWidth_DoesNotReachRoomTitle()
    {
        float total = HudLayoutZones.StationTopBar.Width;
        const float pad = 12f;
        const float gap = 10f;
        float roomWidth = Measure("ЗАЛ ОЖИДАНИЯ");
        float titleLimit = HudTextLayout.ReserveWidth(total, pad, pad, roomWidth, gap);

        string caption = HudTextLayout.FitWordsMeasured(
            "СТАНЦИЯ «Институт «Светлый»»",
            Measure,
            titleLimit);

        Assert.True(Measure(caption) <= titleLimit + 0.01f);
        Assert.True(pad + Measure(caption) + gap <= total - pad - roomWidth + 0.01f);

        // «ЗАЛ ОЖИДАНИЯ» уже справа: заголовок не доходит до него даже с запасом.
        Assert.Contains("СТАНЦИЯ", caption);
    }

    [Fact]
    public void FitWords_CutsBetweenWords_NotInsideThem()
    {
        string text = "СТАНЦИЯ «Институт «Светлый»»";
        string fitted = HudTextLayout.FitWords(text, 20);

        Assert.True(fitted.Length <= 20, $"строка вылезла за лимит: «{fitted}»");
        Assert.EndsWith(HudTextLayout.Ellipsis, fitted);
        string body = fitted[..^HudTextLayout.Ellipsis.Length];
        foreach (string word in body.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            // Последняя словоформа могла быть усечена только если она сама не влезала целиком.
            Assert.Contains(word, text);
        }

        Assert.Equal("СТАНЦИЯ", HudTextLayout.FitWords("СТАНЦИЯ", 20));
        Assert.Equal(string.Empty, HudTextLayout.FitWords("СТАНЦИЯ", 0));
        Assert.Equal(string.Empty, HudTextLayout.FitWords(null, 20));
    }

    [Fact]
    public void WrapWords_BalancesLinesAndEllipsizesLastLine()
    {
        string mood = "Настроение: тихая паника · Слух: у восточного причала снова видели тень Архитектора";
        IReadOnlyList<string> lines = HudTextLayout.WrapWords(mood, 24, 3);

        Assert.Equal(3, lines.Count);
        Assert.All(lines, line => Assert.True(line.Length <= 24, $"строка длиннее лимита: «{line}»"));
        Assert.All(lines, line => Assert.Equal(line.Trim(), line));
        Assert.EndsWith(HudTextLayout.Ellipsis, lines[^1]);
        Assert.DoesNotContain("  ", string.Join('|', lines));
    }

    [Fact]
    public void WrapWords_SplitsOverlongTokenInsteadOfOverflowing()
    {
        IReadOnlyList<string> lines = HudTextLayout.WrapWords("https://station.example/institut-svetlyy", 12, 4);

        Assert.NotEmpty(lines);
        Assert.All(lines, line => Assert.True(line.Length <= 12, $"токен вылез: «{line}»"));
    }

    [Theory]
    [InlineData("", 10, 2)]
    [InlineData("   ", 10, 2)]
    [InlineData("текст", 0, 2)]
    [InlineData("текст", 10, 0)]
    public void WrapWords_DegenerateInputReturnsNoLines(string text, int chars, int lines)
    {
        Assert.Empty(HudTextLayout.WrapWords(text, chars, lines));
    }

    [Fact]
    public void WrapWordsMeasured_KeepsEveryLineInsideWidth_AndIsDeterministic()
    {
        string text = "Стыковка выполнена: «Институт «Светлый»». M — рынок · L — контракты · "
            + "R — заправиться. Очередь на причале тянется.";
        IReadOnlyList<string> first = HudTextLayout.WrapWordsMeasured(text, Measure, 180f, 3);
        IReadOnlyList<string> second = HudTextLayout.WrapWordsMeasured(text, Measure, 180f, 3);

        Assert.NotEmpty(first);
        Assert.True(first.Count <= 3);
        Assert.All(first, line => Assert.True(
            Measure(line) <= 180f + 0.01f,
            $"ширина строки больше бюджета: «{line}»"));
        Assert.EndsWith(HudTextLayout.Ellipsis, first[^1]);
        Assert.Equal(first, second);
    }

    [Fact]
    public void WrapWordsMeasured_BreaksWordsThatCannotFit_AndTruncatesWithEllipsis()
    {
        IReadOnlyList<string> lines = HudTextLayout.WrapWordsMeasured(
            "Институт-Светлый-Причал-Ноль",
            Measure,
            60f,
            2);

        Assert.NotEmpty(lines);
        Assert.True(lines.Count <= 2);
        Assert.All(lines, line => Assert.True(Measure(line) <= 60f + 0.01f, $"строка шире: «{line}»"));
        Assert.EndsWith(HudTextLayout.Ellipsis, lines[^1]);
    }

    [Fact]
    public void WrapWordsMeasured_EmptyOrTinyWidthReturnsNoLines()
    {
        Assert.Empty(HudTextLayout.WrapWordsMeasured("текст", Measure, 0f, 2));
        Assert.Empty(HudTextLayout.WrapWordsMeasured("текст", Measure, 0.2f, 2));
        Assert.Empty(HudTextLayout.WrapWordsMeasured(null, Measure, 100f, 2));
        Assert.Empty(HudTextLayout.WrapWordsMeasured("текст", Measure, -10f, 2));
        Assert.Empty(HudTextLayout.WrapWordsMeasured("текст", Measure, 100f, 0));
    }

    [Fact]
    public void CharsForWidth_ClampsToReadableMinimum()
    {
        Assert.Equal(HudTextLayout.MinimumCharsPerLine, HudTextLayout.CharsForWidth(10f, 10));
        Assert.True(HudTextLayout.CharsForWidth(224f, 10) >= 30);
        Assert.Equal(0, HudTextLayout.CharsForWidth(0f, 10));
        Assert.Equal(0, HudTextLayout.CharsForWidth(float.NaN, 10));
    }

    [Fact]
    public void CardPlan_KeepsAllRowsWhenHeightAllowsWrapping()
    {
        IReadOnlyList<HubCardRowPlan> plan = HubCardLayout.Plan(FullCardRows(), 200f);

        Assert.Equal(7, plan.Count);
        Assert.Equal(2, Find(plan, HubCardRowKind.Title).Lines);
        Assert.Equal(2, Find(plan, HubCardRowKind.Objective).Lines);
        Assert.Equal(2, Find(plan, HubCardRowKind.Living).Lines);
        Assert.True(HubCardLayout.TotalHeight(plan) <= 200f);
    }

    [Fact]
    public void CardPlan_TrimsLowestPriorityRowsFirst()
    {
        IReadOnlyList<HubCardRowPlan> plan = HubCardLayout.Plan(FullCardRows(), 90f);

        Assert.True(HubCardLayout.TotalHeight(plan) <= 90f);
        Assert.Contains(plan, row => row.Kind == HubCardRowKind.Title);
        Assert.Contains(plan, row => row.Kind == HubCardRowKind.Objective);
        Assert.DoesNotContain(plan, row => row.Kind == HubCardRowKind.MapPrompt);
        Assert.DoesNotContain(plan, row => row.Kind == HubCardRowKind.Living);
    }

    [Fact]
    public void CardPlan_NeverDropsTableNameAndReducesItsLines()
    {
        var onlyTitle = new[]
        {
            new HubCardRowRequest(HubCardRowKind.Title, 2, 13f),
        };

        IReadOnlyList<HubCardRowPlan> plan = HubCardLayout.Plan(onlyTitle, 0f);

        HubCardRowPlan title = Assert.Single(plan);
        Assert.Equal(HubCardRowKind.Title, title.Kind);
        Assert.Equal(1, title.Lines);
    }

    [Fact]
    public void CardPlan_IgnoresEmptyRowsAndInvalidHeights()
    {
        var rows = new[]
        {
            new HubCardRowRequest(HubCardRowKind.Title, 0, 13f),
            new HubCardRowRequest(HubCardRowKind.Detail, 2, 0f),
            new HubCardRowRequest(HubCardRowKind.Living, 2, float.NaN),
            new HubCardRowRequest(HubCardRowKind.Status, 1, 13f),
        };

        IReadOnlyList<HubCardRowPlan> plan = HubCardLayout.Plan(rows, 100f);

        HubCardRowPlan status = Assert.Single(plan);
        Assert.Equal(HubCardRowKind.Status, status.Kind);
        Assert.Equal(13f, status.Height, 3);
        Assert.Equal(13f, HubCardLayout.TotalHeight(plan), 3);
    }

    [Fact]
    public void CardGeometry_GrowsIntoFreeRightColumnWithoutTouchingBannerOrChat()
    {
        HudRect info = HudLayoutZones.StationInfo;
        Assert.True(HudLayoutZones.StationCardMaxHeight > info.Height, "карточке нужен запас под перенос строк");
        Assert.True(info.Y + HudLayoutZones.StationCardMaxHeight <= HudLayoutZones.StationBanner.Y);
        Assert.True(info.Y + HudLayoutZones.StationCardMaxHeight <= HudLayoutZones.StationChat.Y);
        Assert.True(HudLayoutZones.StationCardBottomLimit <= HudLayoutZones.DesignHeight);
    }

    [Fact]
    public void CardPlan_FullRussianCardFitsAvailableHeightWithTwoLineRows()
    {
        float budget = HudLayoutZones.StationCardMaxHeight - 10f;
        IReadOnlyList<HubCardRowPlan> plan = HubCardLayout.Plan(FullCardRows(), budget);

        Assert.True(HubCardLayout.TotalHeight(plan) <= budget);
        Assert.Contains(plan, row => row.Kind == HubCardRowKind.Contract);
        Assert.Contains(plan, row => row.Kind == HubCardRowKind.Living);
    }

    [Fact]
    public void CompactChat_EmptyActiveChannelIsHidden_EvenWithUnreadElsewhere()
    {
        Assert.False(HubChatCompactPolicy.ShouldShowCompact(
            minimalHud: false,
            autoHideAmbient: true,
            ambientIdleSeconds: 6,
            activeMessageCount: 0,
            activeUnread: 0,
            secondsSinceLastMessage: 0.0));
    }

    [Fact]
    public void CompactChat_ShowsOnlyWithFreshOrUnreadActiveChannel()
    {
        Assert.True(HubChatCompactPolicy.ShouldShowCompact(false, true, 6, 3, 0, 1.0));
        Assert.False(HubChatCompactPolicy.ShouldShowCompact(false, true, 6, 3, 0, 6.0));
        Assert.True(HubChatCompactPolicy.ShouldShowCompact(false, true, 6, 3, 1, 3600.0));
        Assert.True(HubChatCompactPolicy.ShouldShowCompact(false, false, 6, 1, 0, 3600.0));
        Assert.False(HubChatCompactPolicy.ShouldShowCompact(true, true, 6, 3, 1, 0.0));
    }

    [Fact]
    public void CompactChat_NormalizesNegativeAndNonFiniteIdle()
    {
        Assert.True(HubChatCompactPolicy.ShouldShowCompact(false, true, 6, 1, 0, double.NaN));
        Assert.True(HubChatCompactPolicy.ShouldShowCompact(false, true, 6, 1, 0, -100.0));
        Assert.True(HubChatCompactPolicy.ShouldShowCompact(false, true, 6, 1, 0, double.PositiveInfinity));
    }

    private static HubCardRowRequest[] FullCardRows() => new[]
    {
        new HubCardRowRequest(HubCardRowKind.Title, 2, 13f),
        new HubCardRowRequest(HubCardRowKind.Detail, 2, 12f),
        new HubCardRowRequest(HubCardRowKind.MapPrompt, 1, 12f),
        new HubCardRowRequest(HubCardRowKind.Status, 1, 13f),
        new HubCardRowRequest(HubCardRowKind.Objective, 2, 13f),
        new HubCardRowRequest(HubCardRowKind.Contract, 2, 12f),
        new HubCardRowRequest(HubCardRowKind.Living, 2, 12f),
    };

    private static HubCardRowPlan Find(IReadOnlyList<HubCardRowPlan> plan, HubCardRowKind kind)
    {
        for (int i = 0; i < plan.Count; i++)
        {
            if (plan[i].Kind == kind)
            {
                return plan[i];
            }
        }

        throw new Xunit.Sdk.XunitException($"Строка {kind} отсутствует в плане карточки.");
    }
}