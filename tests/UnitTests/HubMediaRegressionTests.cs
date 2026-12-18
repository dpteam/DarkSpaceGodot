using System;
using System.Text;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии терминала СМИ хаба и панели чтения: многословный поиск, приоритет подписки,
/// доступность всех закладок и инопланетное начертание заглавных букв.
/// </summary>
public sealed class HubMediaRegressionTests
{
    [Fact]
    public void AppendSearch_KeepsWordsSeparatedBySpace()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);

        foreach (char symbol in "KX 7")
        {
            model.AppendSearch(symbol);
        }

        // До фикса SetSearchText обрезал края и пробел исчезал: запрос становился «KX7».
        Assert.Equal("KX 7", model.SearchText);

        model.BackspaceSearch();
        Assert.Equal("KX", model.SearchText);

        // Пробел посреди запроса сохраняется и после явной установки строки.
        model.SetSearchText("  свежая   тишина  ");
        Assert.Equal("свежая   тишина", model.SearchText);
        _ = tabloid;
    }

    [Fact]
    public void CycleSubscriptionPriority_DoesNotSubscribeOrReenableOutlet()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        MediaOutlet science = MediaTestKit.Outlet(MediaOutletKind.ScienceJournal, index: 1);
        var model = new MediaReaderModel(state);
        model.SetTab(MediaReaderTab.Outlets);

        int scienceRow = -1;
        for (int i = 0; i < model.OutletRows.Count; i++)
        {
            if (model.OutletRows[i].OutletId == science.Id)
            {
                scienceRow = i;
            }
        }

        Assert.True(scienceRow >= 0);
        model.SelectRow(scienceRow);
        Assert.False(state.Feed.IsSubscribed(science.Id));

        // Без подписки менять нечего: клавиша «приоритет» не должна молча подписывать издание.
        Assert.Equal(-1, model.CycleSubscriptionPriority(1));
        Assert.False(state.Feed.IsSubscribed(science.Id));
        Assert.Null(state.Feed.GetSubscription(science.Id));

        // Отключённая подписка хранит приоритет, но не включается от смены приоритета.
        state.Feed.Subscribe(tabloid.Id, 2);
        state.Feed.Unsubscribe(tabloid.Id);
        model.SelectRow(model.OutletRows[0].OutletId == tabloid.Id ? 0 : 1);
        Assert.Equal(3, model.CycleSubscriptionPriority(1));
        MediaSubscription? stored = state.Feed.GetSubscription(tabloid.Id);
        Assert.NotNull(stored);
        Assert.False(stored!.Enabled);
        Assert.Equal(3, stored.Priority);

        // Включение подписки — отдельное явное действие.
        Assert.True(model.ToggleSubscription());
        Assert.True(state.Feed.IsSubscribed(tabloid.Id));
    }

    [Fact]
    public void BookmarksTab_ShowsAllStoredBookmarks()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        const int extra = 100;
        for (int i = 0; i < extra; i++)
        {
            MediaArticle article = MediaTestKit.Article(tabloid, MediaEventKind.Supernova, (ulong)(1000 + i), 500);
            state.Feed.Add(article);
        }

        state.AdvanceTo(MediaReaderTestKit.LatestPublished(state) + 1L);
        var model = new MediaReaderModel(state);
        for (int i = 0; i < extra; i++)
        {
            model.Preferences.AddBookmark(state.Feed.CaptureArticles()[i].Id);
        }

        Assert.Equal(extra, model.BookmarkCount);
        model.SetTab(MediaReaderTab.Bookmarks);

        // До фикса вкладка закладок резалась лимитом ленты (64 строки) и часть закладок
        // становилась недостижимой ни мышью, ни клавиатурой.
        Assert.Equal(extra, model.Rows.Count);
        model.SelectRow(extra - 1);
        Assert.Equal(extra - 1, model.SelectedRow);
        Assert.NotNull(model.Detail);
    }

    [Fact]
    public void AlienText_TransliteratesUppercaseCyrillicToAscii()
    {
        const string title = "Сверхновая KX-9: ШОК! Тишина в эфире";
        string rendered = MediaReaderAlienText.Render(title, 42UL, MediaLanguage.SyndicateCode);

        Assert.NotEqual(string.Empty, rendered);
        foreach (char symbol in rendered)
        {
            // Контракт класса: только ASCII-графемы штатного шрифта Godot.
            Assert.True(symbol < 128, $"Не-ASCII символ в начертании: '{symbol}' в «{rendered}».");
        }

        // Регистр исходника не должен влиять на начертание (заглавная ищется по строчному ключу).
        Assert.Equal(
            MediaReaderAlienText.Render("сверхновая", 42UL, MediaLanguage.SyndicateCode),
            MediaReaderAlienText.Render("Сверхновая", 42UL, MediaLanguage.SyndicateCode));
        Assert.Equal(
            MediaReaderAlienText.Render("сверхновая", 42UL, MediaLanguage.Imperial),
            MediaReaderAlienText.Render("СВЕРХНОВАЯ", 42UL, MediaLanguage.Imperial));
    }

    [Fact]
    public void AlienText_KeepsDigitsAndPunctuation()
    {
        var builder = new StringBuilder();
        builder.Append(MediaReaderAlienText.Render("СИГНАЛ 42 — «ЭХО»", 7UL, MediaLanguage.Imperial));
        string rendered = builder.ToString();
        Assert.Contains("42", rendered, StringComparison.Ordinal);
        Assert.Contains("—", rendered, StringComparison.Ordinal);
        Assert.Contains("«", rendered, StringComparison.Ordinal);
    }
}