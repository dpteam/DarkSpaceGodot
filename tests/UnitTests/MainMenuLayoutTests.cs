using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты чистой раскладки главного меню: смысловые секции, двухколоночная сетка,
/// помещение всех пунктов над подсказками, отсутствие наезда на планету и заголовок,
/// а также динамическое уплотнение при большом числе пунктов.
/// </summary>
public sealed class MainMenuLayoutTests
{
    [Fact]
    public void DefaultCatalog_HasThreeSectionsAndContinueFirst()
    {
        IReadOnlyList<MainMenuItemSpec> items = MainMenuLayout.DefaultItems;

        Assert.Equal(11, items.Count);
        Assert.Equal(MainMenuItemId.Continue, items[0].Id);
        Assert.Equal(MainMenuSection.Game, items[0].Section);

        Assert.Equal(4, CountInSection(items, MainMenuSection.Game));
        Assert.Equal(4, CountInSection(items, MainMenuSection.World));
        Assert.Equal(3, CountInSection(items, MainMenuSection.System));

        Assert.Equal("ИГРА", MainMenuLayout.SectionTitle(MainMenuSection.Game));
        Assert.Equal("МИР И ТВОРЧЕСТВО", MainMenuLayout.SectionTitle(MainMenuSection.World));
        Assert.Equal("СИСТЕМА", MainMenuLayout.SectionTitle(MainMenuSection.System));
    }

    [Fact]
    public void DefaultLayout_FitsAndIsMoreSpaciousThanOldList()
    {
        MainMenuLayoutResult layout = MainMenuLayout.Compute();

        Assert.True(layout.Fits, $"Меню не помещается: низ {layout.MenuBounds.Bottom:0.#}");
        Assert.Equal(1f, layout.Scale);
        Assert.Equal(MainMenuLayout.BaseButtonHeight, layout.ButtonHeight);
        Assert.Equal(MainMenuLayout.BaseButtonFontSize, layout.ButtonFontSize);
        Assert.True(layout.ButtonHeight > 30f, "Кнопки должны быть крупнее прежних 30 px.");
        Assert.True(layout.ButtonFontSize >= 15, "Шрифт кнопок не должен уменьшаться при штатном списке.");
        Assert.True(layout.RowGap >= 6f, "Между строками нужен заметный зазор.");
        Assert.True(layout.ColumnGap >= 8f, "Между колонками нужен заметный зазор.");
        Assert.True(layout.MenuBounds.Bottom <= MainMenuLayout.StatusTop - MainMenuLayout.BottomGap);
        Assert.Equal(3, layout.Sections.Count);
        Assert.Equal(11, layout.Items.Count);
    }

    [Fact]
    public void DefaultLayout_PlacesEveryItemAndHeaderWithoutOverlaps()
    {
        MainMenuLayoutResult layout = MainMenuLayout.Compute();
        var rects = new List<MainMenuRect>(layout.Items.Count + layout.Sections.Count);

        foreach (MainMenuItemLayout item in layout.Items)
        {
            Assert.False(item.Rect.IsEmpty, $"{item.Id}: пустой прямоугольник.");
            rects.Add(item.Rect);
        }

        foreach (MainMenuSectionLayout section in layout.Sections)
        {
            Assert.False(section.HeaderRect.IsEmpty, $"{section.Section}: пустой заголовок.");
            rects.Add(section.HeaderRect);
            foreach (MainMenuItemLayout item in section.Items)
            {
                Assert.Equal(section.Section, item.Section);
            }
        }

        for (int i = 0; i < rects.Count; i++)
        {
            for (int j = i + 1; j < rects.Count; j++)
            {
                Assert.False(
                    rects[i].Intersects(rects[j]),
                    $"Пересечение прямоугольников #{i} и #{j}: {rects[i]} / {rects[j]}");
            }
        }
    }

    [Fact]
    public void DefaultLayout_StaysClearOfPlanetTitleAndStatusBar()
    {
        MainMenuLayoutResult layout = MainMenuLayout.Compute();
        ScreenDiscBounds disc = MenuPlanetComposition.ComputeDiscBounds(320, 240);
        float planetLeft = (float)(disc.MinX * MenuPlanetComposition.RenderWidth);
        var status = new MainMenuRect(
            0f,
            MainMenuLayout.StatusTop,
            MenuPlanetComposition.RenderWidth,
            MenuPlanetComposition.RenderHeight - MainMenuLayout.StatusTop);

        Assert.False(disc.IsEmpty);
        Assert.True(planetLeft > MainMenuLayout.ColumnRight, $"Лимб планеты слишком близко: {planetLeft:0.#}");

        foreach (MainMenuItemLayout item in layout.Items)
        {
            Assert.True(item.Rect.X >= MainMenuLayout.LeftMargin, $"{item.Id}: левее колонки.");
            Assert.True(item.Rect.Right <= planetLeft, $"{item.Id}: заезжает на планету ({item.Rect.Right} > {planetLeft}).");
            Assert.False(item.Rect.Intersects(layout.TitleRect), $"{item.Id}: пересекает заголовок.");
            Assert.False(item.Rect.Intersects(status), $"{item.Id}: пересекает строку подсказок.");
        }

        foreach (MainMenuSectionLayout section in layout.Sections)
        {
            Assert.True(section.HeaderRect.Right <= planetLeft, $"{section.Section}: заголовок заезжает на планету.");
            Assert.False(section.HeaderRect.Intersects(layout.TitleRect), $"{section.Section}: заголовок пересекает логотип.");
            Assert.False(section.HeaderRect.Intersects(status), $"{section.Section}: заголовок пересекает подсказки.");
            Assert.True(section.HeaderRect.Bottom <= section.Items[0].Rect.Y, $"{section.Section}: заголовок ниже первого пункта.");
        }
    }

    [Fact]
    public void Sections_AreOrderedGameWorldSystemAndItemsStayInside()
    {
        MainMenuLayoutResult layout = MainMenuLayout.Compute();

        Assert.Collection(
            layout.Sections,
            section =>
            {
                Assert.Equal(MainMenuSection.Game, section.Section);
                Assert.Equal(0, section.Order);
                Assert.Equal(4, section.Items.Count);
                Assert.Equal(MainMenuItemId.Continue, section.Items[0].Id);
                Assert.Equal(MainMenuItemId.NewGame, section.Items[1].Id);
                Assert.Equal(MainMenuItemId.Load, section.Items[2].Id);
                Assert.Equal(MainMenuItemId.Multiplayer, section.Items[3].Id);
            },
            section =>
            {
                Assert.Equal(MainMenuSection.World, section.Section);
                Assert.Equal(1, section.Order);
                Assert.Equal(4, section.Items.Count);
            },
            section =>
            {
                Assert.Equal(MainMenuSection.System, section.Section);
                Assert.Equal(2, section.Order);
                Assert.Equal(3, section.Items.Count);
                Assert.Equal(MainMenuItemId.Quit, section.Items[^1].Id);
            });

        for (int i = 1; i < layout.Sections.Count; i++)
        {
            Assert.True(
                layout.Sections[i].Bounds.Y > layout.Sections[i - 1].Bounds.Bottom,
                "Секции должны идти сверху вниз без пересечений.");
        }

        foreach (MainMenuSectionLayout section in layout.Sections)
        {
            foreach (MainMenuItemLayout item in section.Items)
            {
                Assert.True(item.Rect.Y >= section.Bounds.Y);
                Assert.True(item.Rect.Bottom <= section.Bounds.Bottom + 0.01f);
                Assert.True(item.Rect.X >= section.Bounds.X);
                Assert.True(item.Rect.Right <= section.Bounds.Right + 0.01f);
            }
        }
    }

    [Fact]
    public void WideItemsSpanBothColumnsAndPairsShareEqualWidth()
    {
        MainMenuLayoutResult layout = MainMenuLayout.Compute();
        float contentWidth = MainMenuLayout.ColumnRight - MainMenuLayout.LeftMargin;

        Assert.True(layout.TryGetItem(MainMenuItemId.Continue, out MainMenuItemLayout continueItem));
        Assert.True(layout.TryGetItem(MainMenuItemId.NewGame, out MainMenuItemLayout newGameItem));
        Assert.True(layout.TryGetItem(MainMenuItemId.Quit, out MainMenuItemLayout quitItem));
        Assert.True(continueItem.FullWidth);
        Assert.True(newGameItem.FullWidth);
        Assert.True(quitItem.FullWidth);
        Assert.Equal(contentWidth, continueItem.Rect.Width, 3);
        Assert.Equal(contentWidth, quitItem.Rect.Width, 3);

        Assert.True(layout.TryGetItem(MainMenuItemId.Load, out MainMenuItemLayout loadItem));
        Assert.True(layout.TryGetItem(MainMenuItemId.Multiplayer, out MainMenuItemLayout multiplayerItem));
        Assert.Equal(loadItem.Rect.Width, multiplayerItem.Rect.Width, 3);
        Assert.Equal(layout.ColumnWidth, loadItem.Rect.Width, 3);
        Assert.Equal(loadItem.Rect.Y, multiplayerItem.Rect.Y, 3);
        Assert.Equal(layout.ColumnGap, multiplayerItem.Rect.X - loadItem.Rect.Right, 3);
    }

    [Fact]
    public void Layout_IsDeterministicForSameRequest()
    {
        MainMenuLayoutResult first = MainMenuLayout.Compute();
        MainMenuLayoutResult second = MainMenuLayout.Compute();

        Assert.Equal(first.Scale, second.Scale, 6);
        Assert.Equal(first.ButtonHeight, second.ButtonHeight, 6);
        Assert.Equal(first.ButtonFontSize, second.ButtonFontSize);
        Assert.Equal(first.Sections.Count, second.Sections.Count);
        Assert.Equal(first.Items.Count, second.Items.Count);
        for (int i = 0; i < first.Items.Count; i++)
        {
            Assert.Equal(first.Items[i], second.Items[i]);
        }
    }

    [Fact]
    public void MoreItems_ShrinkLayoutButKeepReadableAndFitAboveHints()
    {
        var items = new List<MainMenuItemSpec>(MainMenuLayout.DefaultItems);
        for (int i = 0; i < 7; i++)
        {
            items.Add(new MainMenuItemSpec(
                (MainMenuItemId)(100 + i),
                MainMenuSection.World,
                $"Дополнительный пункт {i + 1}"));
        }

        MainMenuLayoutResult layout = MainMenuLayout.Compute(items);

        Assert.True(layout.Fits, $"Уплотнённое меню не помещается: низ {layout.MenuBounds.Bottom:0.#}");
        Assert.True(layout.Scale < 1f, "При большем числе пунктов масштаб должен уменьшаться.");
        Assert.InRange(layout.ButtonHeight, MainMenuLayout.MinButtonHeight, MainMenuLayout.BaseButtonHeight);
        Assert.InRange(layout.ButtonFontSize, MainMenuLayout.MinButtonFontSize, MainMenuLayout.BaseButtonFontSize);
        Assert.True(layout.ButtonHeight < MainMenuLayout.BaseButtonHeight);
        Assert.True(layout.MenuBounds.Bottom <= MainMenuLayout.StatusTop - MainMenuLayout.BottomGap);

        for (int i = 0; i < layout.Items.Count; i++)
        {
            Assert.False(layout.Items[i].Rect.IsEmpty);
            for (int j = i + 1; j < layout.Items.Count; j++)
            {
                Assert.False(
                    layout.Items[i].Rect.Intersects(layout.Items[j].Rect),
                    $"Пересечение {layout.Items[i].Id} и {layout.Items[j].Id} при уплотнении.");
            }
        }

        Assert.Equal(18, layout.Items.Count);
    }

    [Fact]
    public void EmptyList_ReturnsTitleWithoutItems()
    {
        MainMenuLayoutResult layout = MainMenuLayout.Compute(Array.Empty<MainMenuItemSpec>());

        Assert.True(layout.Fits);
        Assert.Empty(layout.Items);
        Assert.Empty(layout.Sections);
        Assert.False(layout.TitleRect.IsEmpty);
        Assert.Equal(0f, layout.MenuBounds.Height);
    }

    [Fact]
    public void SceneAndMenuCode_UseSharedLayoutForAllItems()
    {
        string repoRoot = FindRepoRoot();
        string menus = Path.Combine(repoRoot, "src", "UI", "Menus");
        string scene = File.ReadAllText(Path.Combine(menus, "MainMenu.tscn"));
        string code = File.ReadAllText(Path.Combine(menus, "MainMenu.cs"));

        foreach (string button in new[]
        {
            "ContinueButton", "NewGameButton", "LoadButton", "MultiplayerButton", "PlayerEditorButton",
            "AchievementsButton", "WeeklyButton", "WhatsNewButton", "SettingsButton", "GuideButton", "QuitButton",
        })
        {
            Assert.Contains($"name=\"{button}\"", scene, StringComparison.Ordinal);
        }

        Assert.Contains("MainMenuLayout.Compute()", code, StringComparison.Ordinal);
        Assert.Contains("MenuSectionHeader", code, StringComparison.Ordinal);
        Assert.DoesNotContain("VBoxContainer menuBox", code, StringComparison.Ordinal);
        Assert.DoesNotContain("menuBox.AddThemeConstantOverride", code, StringComparison.Ordinal);
    }

    private static int CountInSection(IReadOnlyList<MainMenuItemSpec> items, MainMenuSection section)
    {
        int count = 0;
        foreach (MainMenuItemSpec item in items)
        {
            if (item.Section == section)
            {
                count++;
            }
        }

        return count;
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

        throw new InvalidOperationException("Не удалось найти корень репозитория по src/UI/Menus.");
    }
}