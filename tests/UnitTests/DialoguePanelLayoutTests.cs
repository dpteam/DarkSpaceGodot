using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии раскладки панели диалога хаба: статус в шапке переносится по словам и не наезжает
/// на заголовок/край панели, имя/роль/описание/варианты/футер не переполняются, строки выбора
/// лежат в безопасной зоне 640×480. Всё проверяется на чистых функциях без запуска движка.
/// </summary>
public sealed class DialoguePanelLayoutTests
{
    /// <summary>Синтетическое измерение: 6 логических пикселей на символ (кириллица, шрифт 10–15).</summary>
    private static float Measure(string text) => text.Length * 6f;

    private static IReadOnlyList<string> SplitWords(string text)
        => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Panel_FitsInsideSafeAreaOf640x480()
    {
        HudRect panel = DialoguePanelLayout.Panel;

        Assert.True(DialoguePanelLayout.IsInsideSafeArea(panel));
        Assert.Equal(DialoguePanelLayout.PanelX, panel.X, 3);
        Assert.Equal(DialoguePanelLayout.PanelY, panel.Y, 3);
        Assert.True(panel.Right <= HudLayoutZones.DesignWidth - DialoguePanelLayout.SafeMargin);
        Assert.True(panel.Bottom <= HudLayoutZones.DesignHeight - DialoguePanelLayout.SafeMargin);
        // Нижний футер рисуется внутри панели: базовая линия не уходит за безопасную зону.
        Assert.True(panel.Bottom - 8f < HudLayoutZones.DesignHeight - DialoguePanelLayout.SafeMargin);
    }

    [Fact]
    public void Panel_OutsideSafeArea_IsReported()
    {
        Assert.False(DialoguePanelLayout.IsInsideSafeArea(new HudRect(0f, 0f, 640f, 480f)));
        Assert.False(DialoguePanelLayout.IsInsideSafeArea(new HudRect(18f, 208f, float.NaN, 258f)));
        Assert.False(DialoguePanelLayout.IsInsideSafeArea(new HudRect(620f, 208f, 40f, 258f)));
    }

    [Fact]
    public void StatusColumn_ReservesRoomAndNeverOverlapsHeaderText()
    {
        float[] widths = { 604f, 520f, 420f, 360f, 320f };
        foreach (float panelWidth in widths)
        {
            float status = DialoguePanelLayout.StatusWidth(panelWidth);
            float header = DialoguePanelLayout.HeaderTextWidth(panelWidth, hasStatus: true);

            Assert.True(status > 0f, $"нет места статусу при ширине {panelWidth}");
            Assert.True(header > 0f, $"нет места имени при ширине {panelWidth}");
            float occupied = DialoguePanelLayout.HeaderInsetX
                + header
                + DialoguePanelLayout.HeaderColumnGap
                + status
                + DialoguePanelLayout.HeaderInsetRight;
            Assert.True(
                occupied <= panelWidth + 0.01f,
                $"колонки шапки вылезли за панель {panelWidth}: {occupied}");
        }

        // Без статуса имя забирает всю доступную ширину шапки.
        Assert.True(
            DialoguePanelLayout.HeaderTextWidth(DialoguePanelLayout.PanelWidth, hasStatus: false)
            > DialoguePanelLayout.HeaderTextWidth(DialoguePanelLayout.PanelWidth, hasStatus: true));
        Assert.Equal(0f, DialoguePanelLayout.StatusWidth(float.NaN));
        Assert.Equal(0f, DialoguePanelLayout.StatusWidth(-10f));
    }

    [Fact]
    public void StatusLines_WrapByWordsInsideStatusColumn()
    {
        const string status = "Кредиты: 1000 · Топливо 50.0 / 50.0 · Печать души сделана";
        float width = DialoguePanelLayout.StatusWidth(DialoguePanelLayout.PanelWidth);
        IReadOnlyList<string> lines = DialoguePanelLayout.StatusLines(
            status,
            Measure,
            DialoguePanelLayout.PanelWidth);

        Assert.NotEmpty(lines);
        Assert.True(lines.Count <= DialoguePanelLayout.StatusMaxLines);
        Assert.Contains(lines, line => line.Length > 0);
        foreach (string line in lines)
        {
            Assert.True(Measure(line) <= width + 0.01f, $"статус шире колонки: «{line}»");
            Assert.Equal(line.Trim(), line);
            Assert.DoesNotContain("  ", line);
            string body = line.EndsWith(HudTextLayout.Ellipsis, StringComparison.Ordinal)
                ? line[..^HudTextLayout.Ellipsis.Length]
                : line;
            foreach (string word in SplitWords(body))
            {
                Assert.Contains(word, status);
            }
        }
    }

    [Fact]
    public void StatusLines_LongStatus_TruncatesByWordsWithEllipsis()
    {
        string status = "Кредиты: 1000 · Топливо 50.0 / 50.0 · Бэкап души сделан · Розыск: 2 · Печать души сделана · Очередь на причале";
        float width = DialoguePanelLayout.StatusWidth(DialoguePanelLayout.PanelWidth);
        IReadOnlyList<string> lines = DialoguePanelLayout.StatusLines(
            status,
            Measure,
            DialoguePanelLayout.PanelWidth);

        Assert.Equal(DialoguePanelLayout.StatusMaxLines, lines.Count);
        Assert.EndsWith(HudTextLayout.Ellipsis, lines[^1]);
        foreach (string line in lines)
        {
            Assert.True(Measure(line) <= width + 0.01f, $"статус шире колонки: «{line}»");
        }

        string body = lines[^1][..^HudTextLayout.Ellipsis.Length];
        foreach (string word in SplitWords(body))
        {
            // Слово не обрезано посередине: каждая словоформа есть в исходной строке целиком.
            Assert.Contains(word, status);
        }
    }

    [Fact]
    public void StatusLines_BlankOrNarrowBudget_IsEmpty()
    {
        Assert.Empty(DialoguePanelLayout.StatusLines(null, Measure, DialoguePanelLayout.PanelWidth));
        Assert.Empty(DialoguePanelLayout.StatusLines("   ", Measure, DialoguePanelLayout.PanelWidth));
        Assert.Empty(DialoguePanelLayout.StatusLines("Кредиты", Measure, 0f));
    }

    [Fact]
    public void BodyLines_RespectMaxLinesAndWidth()
    {
        string text = "Стойка «Приём грехов». Исповедь — в двух экземплярах, заверенная. "
            + "Я не сужу. Я провожу сверку и подшиваю дело в архив. Просроченный контракт? "
            + "Сходка без благословения? Здесь не судят. "
            + "Перечисли грехи: топливо на молитве, посадка на газовый гигант, "
            + "просроченная отчётность, сходка без благословения, сон в шлюзе, "
            + "неоплаченная десятина и чаевые, которые не возвращают.";
        IReadOnlyList<string> lines = DialoguePanelLayout.BodyLines(text, Measure);

        Assert.NotEmpty(lines);
        Assert.True(lines.Count <= DialoguePanelLayout.BodyMaxLines);
        foreach (string line in lines)
        {
            Assert.True(
                Measure(line) <= DialoguePanelLayout.BodyTextWidth + 0.01f,
                $"тело диалога шире панели: «{line}»");
        }

        Assert.EndsWith(HudTextLayout.Ellipsis, lines[^1]);
    }

    [Fact]
    public void FitHeaderLine_EllipsizesLongNameByWords()
    {
        const string name = "Отец Балансовый";
        Assert.Equal(
            name,
            DialoguePanelLayout.FitHeaderLine(
                name,
                Measure,
                DialoguePanelLayout.PanelWidth,
                hasStatus: true));

        const string longName = "Отец Балансовый Сверяющий Приходно-Расходную Книгу Грехов";
        string fitted = DialoguePanelLayout.FitHeaderLine(
            longName,
            Measure,
            DialoguePanelLayout.PanelWidth,
            hasStatus: true);

        Assert.EndsWith(HudTextLayout.Ellipsis, fitted);
        Assert.True(Measure(fitted) <= DialoguePanelLayout.HeaderTextWidth(
            DialoguePanelLayout.PanelWidth,
            hasStatus: true) + 0.01f);
        string body = fitted[..^HudTextLayout.Ellipsis.Length];
        foreach (string word in SplitWords(body))
        {
            Assert.Contains(word, longName);
        }
    }

    [Fact]
    public void FitChoiceAndFooter_EllipsizeByWordsAndStayInsidePanel()
    {
        const string choice = "▸ 2. Спросить про Архитектора и заодно про его отпуск в бухгалтерии, "
            + "командировочные, суточные и компенсацию за моральный ущерб от сверки";
        string fittedChoice = DialoguePanelLayout.FitChoice(choice, Measure);
        Assert.EndsWith(HudTextLayout.Ellipsis, fittedChoice);
        Assert.True(Measure(fittedChoice) <= DialoguePanelLayout.ChoiceTextWidth + 0.01f);

        const string footer = "W/S или ↑/↓ — выбор · Enter/Space/E — далее · 1–4 — пункт · Esc — закрыть";
        string fittedFooter = DialoguePanelLayout.FitFooter(footer, Measure);
        Assert.True(Measure(fittedFooter) <= DialoguePanelLayout.FooterTextWidth + 0.01f);
        Assert.True(fittedFooter.Length > 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ChoiceRows_StayInsidePanelAboveFooter(int visibleCount)
    {
        for (int i = 0; i < visibleCount; i++)
        {
            HudRect row = DialoguePanelLayout.ChoiceRow(i, visibleCount);
            Assert.True(row.Width > 0f);
            Assert.True(row.X >= DialoguePanelLayout.PanelX);
            Assert.True(row.Right <= DialoguePanelLayout.Panel.Right);
            Assert.True(row.Y >= DialoguePanelLayout.Panel.Y);
            Assert.True(row.Bottom <= DialoguePanelLayout.Panel.Bottom - DialoguePanelLayout.ChoiceBottomInset + 0.01f);
            if (i > 0)
            {
                HudRect previous = DialoguePanelLayout.ChoiceRow(i - 1, visibleCount);
                Assert.True(previous.Bottom <= row.Y + 0.01f, "строки выбора наезжают друг на друга");
            }
        }

        Assert.True(DialoguePanelLayout.ChoiceRow(visibleCount, visibleCount).IsEmpty);
        Assert.True(DialoguePanelLayout.ChoiceRow(-1, visibleCount).IsEmpty);
    }

    [Fact]
    public void WrapWordsMeasured_DropsWholeWordInsteadOfCuttingItForEllipsis()
    {
        // Последняя строка ровно по бюджету: добавление «…» не влезает. Старый код оставлял
        // строку без многоточия (или резал слово), новый отбрасывает целое слово и ставит «…».
        const string text = "ААААА БББББ ВВВВВ";
        float width = Measure("ААААА БББББ") + 4f;

        IReadOnlyList<string> lines = HudTextLayout.WrapWordsMeasured(text, Measure, width, 1);

        Assert.Single(lines);
        Assert.EndsWith(HudTextLayout.Ellipsis, lines[0]);
        Assert.True(Measure(lines[0]) <= width + 0.01f);
        string body = lines[0][..^HudTextLayout.Ellipsis.Length];
        foreach (string word in SplitWords(body))
        {
            Assert.Contains(word, text);
        }
    }

    [Fact]
    public void Layout_IsDeterministic()
    {
        const string status = "Кредиты: 1000 · Топливо 50.0 / 50.0 · Печать души сделана";
        IReadOnlyList<string> first = DialoguePanelLayout.StatusLines(status, Measure, DialoguePanelLayout.PanelWidth);
        IReadOnlyList<string> second = DialoguePanelLayout.StatusLines(status, Measure, DialoguePanelLayout.PanelWidth);

        Assert.Equal(first, second);
        Assert.Equal(
            DialoguePanelLayout.ChoiceRow(2, 4),
            DialoguePanelLayout.ChoiceRow(2, 4));
    }

    [Fact]
    public void Layout_NullMeasureThrows()
    {
        Assert.Throws<ArgumentNullException>(
            () => DialoguePanelLayout.StatusLines("текст", null!, DialoguePanelLayout.PanelWidth));
        Assert.Throws<ArgumentNullException>(
            () => DialoguePanelLayout.BodyLines("текст", null!));
        Assert.Throws<ArgumentNullException>(
            () => DialoguePanelLayout.FitHeaderLine("текст", null!, DialoguePanelLayout.PanelWidth, true));
        Assert.Throws<ArgumentNullException>(
            () => DialoguePanelLayout.FitChoice("текст", null!));
        Assert.Throws<ArgumentNullException>(
            () => DialoguePanelLayout.FitFooter("текст", null!));
    }

    [Fact]
    public void DialoguePanel_IsWiredToWordLayoutAndOverlayPolicy()
    {
        string root = FindRepoRoot();
        string panel = File.ReadAllText(Path.Combine(root, "src", "UI", "Gameplay", "Hub", "StationDialoguePanel.cs"));
        Assert.Contains("DialoguePanelLayout.StatusLines", panel, StringComparison.Ordinal);
        Assert.Contains("DialoguePanelLayout.BodyLines", panel, StringComparison.Ordinal);
        Assert.Contains("HudTextLayout.FitWordsMeasured", panel, StringComparison.Ordinal);
        Assert.Contains("DrawSetTransform", panel, StringComparison.Ordinal);
        Assert.Contains("ToDesignSpace", panel, StringComparison.Ordinal);
        // Старый однострочный «FitSingleLine» резал посреди слова — в диалоге его больше нет.
        Assert.DoesNotContain("StationHubUiTheme.FitSingleLine", panel, StringComparison.Ordinal);

        string hub = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Station", "StationHubView.cs"));
        Assert.Contains("_overlayStack.Push(HudOverlayKind.Dialogue)", hub, StringComparison.Ordinal);
        Assert.Contains("public bool IsDialogueOpen", hub, StringComparison.Ordinal);

        string controller = File.ReadAllText(Path.Combine(root, "src", "UI", "Gameplay", "Hub", "StationHubController.cs"));
        Assert.Contains("_hub.SetDialogueOpen(true)", controller, StringComparison.Ordinal);
        Assert.Contains("_hub.SetDialogueOpen(false)", controller, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}