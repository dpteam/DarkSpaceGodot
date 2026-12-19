using System;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Расширение читателя: фильтры языка/владельца/предвзятости, репутация изданий, линия,
/// перевод, опровержения и наводки в карточке статьи.
/// </summary>
public sealed class MediaReaderExpansionTests
{
    [Fact]
    public void LanguageOwnerAndBiasFilters_LimitRows()
    {
        MediaState state = Scene(out MediaOutlet imperial, out MediaOutlet choir, out _, out _);
        var model = new MediaReaderModel(state);

        model.SetLanguage(MediaLanguage.AlienChoir);
        Assert.All(model.Rows, row => Assert.Equal(choir.Id, row.OutletId));
        Assert.Single(model.Rows);

        model.SetLanguage(null);
        model.SetOwnerFaction(FactionId.EmpireOfDawn);
        Assert.All(model.Rows, row => Assert.Equal(choir.Id, row.OutletId));

        model.SetOwnerFaction(null);
        model.SetBias(MediaBias.Sensational);
        Assert.All(model.Rows, row => Assert.Equal(imperial.Id, row.OutletId));

        model.SetBias(null);
        Assert.Equal(2, model.Rows.Count);
    }

    [Fact]
    public void FilterCycles_ReturnToAllValues()
    {
        MediaState state = Scene(out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.CycleLanguage(1);
        Assert.Equal(MediaLanguage.Imperial, model.Filter.Language);
        model.CycleLanguage(-1);
        Assert.Null(model.Filter.Language);

        model.CycleOwnerFaction(1);
        Assert.Equal(FactionId.OrderOfKeepers, model.Filter.OwnerFaction);
        model.CycleOwnerFaction(-1);
        Assert.Null(model.Filter.OwnerFaction);

        model.CycleBias(1);
        Assert.Equal(MediaBias.Objective, model.Filter.Bias);
        model.CycleBias(-1);
        Assert.Null(model.Filter.Bias);
    }

    [Fact]
    public void Detail_CarriesEditorialStandingAccessTranslationAndMission()
    {
        MediaState state = Scene(out _, out MediaOutlet choir, out _, out MediaArticle discovery);
        var model = new MediaReaderModel(state);
        model.SetOutletFilter(choir.Id);
        MediaReaderDetail detail = model.Detail!;

        Assert.Contains("Линия:", detail.EditorialLine, StringComparison.Ordinal);
        Assert.Contains("Надёжность", detail.StandingLine, StringComparison.Ordinal);
        Assert.Contains("Доступ:", detail.AccessLine, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(detail.Translation.SourceText));
        Assert.False(string.IsNullOrWhiteSpace(detail.Translation.SummaryLine));
        Assert.Contains("Наводка:", detail.MissionLine, StringComparison.Ordinal);
        Assert.Equal(discovery.Title, detail.Translation.SourceText);
    }

    [Fact]
    public void Detail_ShowsCorrectionLineForSameEvent()
    {
        MediaState state = Scene(out MediaOutlet imperial, out _, out MediaArticle war, out _);
        var generator = new MediaCorrectionGenerator(state.WorldSeed);
        MediaCorrection correction = generator.Build(war, imperial, state.ClockSecond, MediaCorrectionKind.Retraction);
        state.Feed.Add(generator.ToArticle(correction, war, imperial));
        var model = new MediaReaderModel(state);
        model.SetOutletFilter(imperial.Id);
        MediaArticle[] articles = state.Feed.CaptureArticles();
        int warRow = -1;
        for (int i = 0; i < model.Rows.Count; i++)
        {
            if (model.Rows[i].ArticleId == war.Id)
            {
                warRow = i;
            }
        }

        Assert.True(warRow >= 0);
        model.SelectRow(warRow);
        Assert.Contains("опровержение", model.Detail!.CorrectionLine, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OutletRows_CarryAccuracyAndAccess()
    {
        MediaState state = Scene(out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.SetTab(MediaReaderTab.Outlets);
        Assert.Equal(2, model.OutletRows.Count);
        for (int i = 0; i < model.OutletRows.Count; i++)
        {
            MediaReaderOutletRow row = model.OutletRows[i];
            Assert.InRange(row.Accuracy01, 0.0, 1.0);
            Assert.False(string.IsNullOrWhiteSpace(row.AccuracyLabel));
            Assert.False(string.IsNullOrWhiteSpace(row.AccessLabel));
            Assert.Contains(row.AccuracyLabel, row.Meta, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AlienMode_UsesTranslatorForRowsAndDetail()
    {
        MediaState state = Scene(out _, out MediaOutlet choir, out _, out _);
        var model = new MediaReaderModel(state);
        model.SetOutletFilter(choir.Id);
        model.CycleTitleMode();
        Assert.Equal(MediaReaderTitleMode.Alien, model.TitleMode);
        Assert.Equal(model.Detail!.Translation.AlienText, model.Detail!.AlienTitle);
        Assert.Equal(model.Detail!.Translation.AlienText, model.Rows[0].Title);
        Assert.True(model.Detail!.Translation.NeedsTranslator);
        Assert.Contains("переводчик", model.Detail!.Translation.SummaryLine, StringComparison.Ordinal);
    }

    private static MediaState Scene(
        out MediaOutlet imperial,
        out MediaOutlet choir,
        out MediaArticle war,
        out MediaArticle discovery)
    {
        imperial = MediaTestKit.Outlet(MediaOutletKind.Tabloid, FactionId.VoidSyndicate, index: 0) with
        {
            Language = MediaLanguage.Imperial,
            Bias = MediaBias.Sensational,
        };
        imperial.Validate();
        choir = MediaTestKit.Outlet(MediaOutletKind.ScienceJournal, FactionId.EmpireOfDawn, index: 1) with
        {
            Language = MediaLanguage.AlienChoir,
            Bias = MediaBias.Objective,
        };
        choir.Validate();
        var state = new MediaState(MediaTestKit.WorldSeed, 30_000L);
        state.AddOutlets(new[] { imperial, choir });
        war = MediaTestKit.Article(imperial, MediaEventKind.War, 31UL, 900);
        discovery = MediaTestKit.Article(choir, MediaEventKind.Discovery, 32UL, 700);
        state.Feed.AddRange(new[] { war, discovery });
        state.AdvanceTo(MediaReaderTestKit.LatestPublished(state) + 1L);
        return state;
    }
}