using System;
using System.Collections.Generic;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Детерминизм читателя СМИ, инопланетные заголовки, TTS read-along и демонстрационный мир.
/// </summary>
public sealed class MediaReaderDeterminismTests
{
    [Fact]
    public void Demo_BuildsSixteenOutletsAndVersions()
    {
        MediaState state = MediaReaderDemo.CreateState();
        Assert.Equal(MediaReaderDemo.OutletCount, state.Outlets.Count);
        Assert.Equal(MediaReaderDemo.OutletCount, MediaOutletCatalog.Count);
        var kinds = new HashSet<MediaOutletKind>();
        for (int i = 0; i < state.Outlets.Count; i++)
        {
            Assert.True(kinds.Add(state.Outlets[i].Kind));
        }

        Assert.Equal(MediaReaderDemo.OutletCount, kinds.Count);
        Assert.True(state.Feed.ArticleCount > 0);

        var perEvent = new Dictionary<ulong, int>();
        MediaArticle[] articles = state.Feed.CaptureArticles();
        for (int i = 0; i < articles.Length; i++)
        {
            perEvent.TryGetValue(articles[i].EventId, out int count);
            perEvent[articles[i].EventId] = count + 1;
        }

        Assert.Contains(perEvent.Values, count => count >= 2);
    }

    [Fact]
    public void Demo_IsReproducibleAcrossInstances()
    {
        MediaState first = MediaReaderDemo.CreateState();
        MediaState second = MediaReaderDemo.CreateState();
        Assert.Equal(first.WorldSeed, second.WorldSeed);
        Assert.Equal(first.Outlets.Count, second.Outlets.Count);
        for (int i = 0; i < first.Outlets.Count; i++)
        {
            Assert.Equal(first.Outlets[i].Id, second.Outlets[i].Id);
            Assert.Equal(first.Outlets[i].Name, second.Outlets[i].Name);
            Assert.Equal(first.Outlets[i].Language, second.Outlets[i].Language);
        }

        MediaArticle[] firstArticles = first.Feed.CaptureArticles();
        MediaArticle[] secondArticles = second.Feed.CaptureArticles();
        Assert.Equal(firstArticles.Length, secondArticles.Length);
        for (int i = 0; i < firstArticles.Length; i++)
        {
            Assert.Equal(firstArticles[i].Id, secondArticles[i].Id);
            Assert.Equal(firstArticles[i].Title, secondArticles[i].Title);
            Assert.Equal(firstArticles[i].PublishedSecond, secondArticles[i].PublishedSecond);
        }

        var modelA = new MediaReaderModel(first);
        var modelB = new MediaReaderModel(second);
        Assert.Equal(MediaReaderTestKit.RowSignature(modelA), MediaReaderTestKit.RowSignature(modelB));
        Assert.Equal(modelA.Detail!.ReadAlong.TotalDurationMs, modelB.Detail!.ReadAlong.TotalDurationMs);
    }

    [Theory]
    [InlineData(0UL)]
    [InlineData(1UL)]
    [InlineData(0xA11E4D1A0001UL)]
    [InlineData(0xDEADBEEFUL)]
    [InlineData(0xFFFFFFFFFFFFFFFFUL)]
    public void Demo_WorksForAnySeed(ulong seed)
    {
        var state = MediaReaderDemo.CreateState(seed);
        Assert.Equal(MediaReaderDemo.OutletCount, state.Outlets.Count);
        Assert.True(state.Feed.ArticleCount > 0);
        var model = new MediaReaderModel(state);
        Assert.NotEmpty(model.Rows);
        Assert.NotNull(model.Detail);
        Assert.NotEmpty(model.Detail!.ReadAlong.Segments);

        var small = MediaReaderDemo.CreateState(seed, 4);
        Assert.Equal(4, small.Outlets.Count);
        Assert.True(small.Feed.ArticleCount > 0);
    }

    [Fact]
    public void Demo_DifferentSeedChangesOutlets()
    {
        MediaState first = MediaReaderDemo.CreateState();
        MediaState second = MediaReaderDemo.CreateState(MediaReaderDemo.DefaultWorldSeed + 1UL);
        bool different = false;
        for (int i = 0; i < Math.Min(first.Outlets.Count, second.Outlets.Count); i++)
        {
            if (first.Outlets[i].Id != second.Outlets[i].Id || !string.Equals(first.Outlets[i].Name, second.Outlets[i].Name, StringComparison.Ordinal))
            {
                different = true;
                break;
            }
        }

        Assert.True(different);
    }

    [Fact]
    public void Refresh_IsIdempotentAndStable()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        string before = MediaReaderTestKit.RowSignature(model);
        model.Refresh();
        model.Refresh();
        Assert.Equal(before, MediaReaderTestKit.RowSignature(model));
    }

    [Fact]
    public void IdenticalOperations_ProduceIdenticalRows()
    {
        MediaState first = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        MediaState second = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var modelA = new MediaReaderModel(first);
        var modelB = new MediaReaderModel(second);
        foreach (MediaReaderModel model in new[] { modelA, modelB })
        {
            model.CycleSort(1);
            model.CycleTopic(1);
            model.MoveSelection(1);
            model.CycleTitleMode();
        }

        Assert.Equal(MediaReaderTestKit.RowSignature(modelA), MediaReaderTestKit.RowSignature(modelB));
        Assert.Equal(MediaReaderPreferences.ToJson(modelA.Preferences), MediaReaderPreferences.ToJson(modelB.Preferences));
    }

    [Fact]
    public void AlienText_IsDeterministicAndPreservesWordCount()
    {
        const string title = "Сверхновая KX-9: тишина в эфире";
        string first = MediaReaderAlienText.Render(title, 42UL, MediaLanguage.SyndicateCode);
        string second = MediaReaderAlienText.Render(title, 42UL, MediaLanguage.SyndicateCode);
        string other = MediaReaderAlienText.Render(title, 43UL, MediaLanguage.SyndicateCode);
        string otherLanguage = MediaReaderAlienText.Render(title, 42UL, MediaLanguage.AlienChoir);
        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
        Assert.NotEqual(first, otherLanguage);
        Assert.Equal(MediaReadAlongBuilder.CountWords(title), MediaReadAlongBuilder.CountWords(first));
        Assert.Contains("KX-9", first, StringComparison.Ordinal);
        Assert.True(first.Length <= MediaReaderAlienText.MaxRenderedLength);
        Assert.Equal(string.Empty, MediaReaderAlienText.Render("   ", 1UL, MediaLanguage.Imperial));
        Assert.Equal("Код Синдиката", MediaReaderAlienText.LanguageLabel(MediaLanguage.SyndicateCode));
    }

    [Fact]
    public void AlienText_TruncatesLongTitles()
    {
        string longTitle = new string('ж', MediaReaderAlienText.MaxRenderedLength * 2);
        string rendered = MediaReaderAlienText.Render(longTitle, 5UL, MediaLanguage.Imperial);
        Assert.True(rendered.Length <= MediaReaderAlienText.MaxRenderedLength);
        Assert.EndsWith("…", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadAlong_SegmentsAreMonotonicAndSumToTotal()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        MediaReadAlongScript script = model.Detail!.ReadAlong;
        Assert.True(script.HasSpeech);
        Assert.Equal(MediaReadAlongSegmentKind.Headline, script.Segments[0].Kind);
        long expectedStart = 0L;
        long sum = 0L;
        for (int i = 0; i < script.Segments.Count; i++)
        {
            MediaReadAlongSegment segment = script.Segments[i];
            Assert.Equal(i, segment.Index);
            Assert.Equal(expectedStart, segment.StartMs);
            Assert.True(segment.DurationMs >= MediaReadAlongBuilder.MinSegmentMs);
            expectedStart += segment.DurationMs;
            sum += segment.DurationMs;
            Assert.False(string.IsNullOrWhiteSpace(segment.Text));
        }

        Assert.Equal(sum, script.TotalDurationMs);
        Assert.Equal(script.TotalDurationMs, script.Segments[^1].EndMs);
        Assert.True(script.WordCount > 0);
        Assert.Contains(script.Segments[0].Text, script.SpeechText, StringComparison.Ordinal);
        Assert.Equal(script.TotalDurationMs, MediaReadAlongBuilder.Build(model.Detail!.Article).TotalDurationMs);
    }

    [Fact]
    public void ReadAlong_SessionAdvancesFinishesAndRestarts()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        var session = new MediaReadAlongSession(model.Detail!.ReadAlong);
        Assert.False(session.IsPlaying);
        Assert.Equal(0L, session.ElapsedMs);
        session.TogglePlay();
        Assert.True(session.IsPlaying);
        Assert.Equal(0, session.CurrentIndex);

        session.Advance(0L);
        Assert.Equal(0L, session.ElapsedMs);
        session.Advance(-50L);
        Assert.Equal(0L, session.ElapsedMs);

        long half = model.Detail!.ReadAlong.Segments[0].DurationMs / 2L;
        session.Advance(half);
        Assert.Equal(half, session.ElapsedMs);
        Assert.Equal(MediaReadAlongSegmentKind.Headline, session.Current!.Kind);

        session.Seek(model.Detail!.ReadAlong.TotalDurationMs + 5_000L);
        Assert.True(session.IsFinished);
        Assert.Equal(1.0, session.Progress01, 6);
        Assert.Null(session.Current);

        session.TogglePlay();
        Assert.True(session.IsPlaying);
        Assert.Equal(0L, session.ElapsedMs);
        Assert.Equal(0, session.CurrentIndex);

        session.Advance(model.Detail!.ReadAlong.TotalDurationMs);
        Assert.True(session.IsFinished);
        Assert.False(session.IsPlaying);

        session.Reset();
        Assert.Equal(0L, session.ElapsedMs);
        Assert.False(session.IsPlaying);

        var empty = new MediaReadAlongSession(MediaReadAlongScript.Empty);
        empty.TogglePlay();
        Assert.False(empty.IsPlaying);
        Assert.True(empty.IsFinished);
    }

    [Fact]
    public void ReadAlong_EstimatesDurationsDeterministically()
    {
        Assert.Equal(0, MediaReadAlongBuilder.CountWords(null));
        Assert.Equal(3, MediaReadAlongBuilder.CountWords("  один два  три "));
        long shortText = MediaReadAlongBuilder.EstimateDurationMs("Да.");
        long longText = MediaReadAlongBuilder.EstimateDurationMs(
            "Очень длинное предложение с множеством слов, запятыми и точками. Оно должно читаться дольше.");
        Assert.True(shortText >= MediaReadAlongBuilder.MinSegmentMs);
        Assert.True(longText > shortText);
        Assert.Equal(longText, MediaReadAlongBuilder.EstimateDurationMs(
            "Очень длинное предложение с множеством слов, запятыми и точками. Оно должно читаться дольше."));
        Assert.Equal(MediaReadAlongBuilder.MinSegmentMs, MediaReadAlongBuilder.EstimateDurationMs(null));
    }
}
