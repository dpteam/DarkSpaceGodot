using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Karaoke;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class KaraokeTests
{
    private const ulong SeedA = 0x4F4459414C555441UL;
    private const ulong SeedB = 0x1234567890ABCDEFUL;

    [Fact]
    public void Catalog_HasFiveLoreSongsWithLyricsAndJokes()
    {
        Assert.Equal(5, KaraokeCatalog.SongCount);
        Assert.Equal(5, KaraokeCatalog.Songs.Count);
        Assert.Equal(4, KaraokeCatalog.LaneCount);

        var ids = new HashSet<string>();
        foreach (KaraokeSongDefinition song in KaraokeCatalog.Songs)
        {
            Assert.False(string.IsNullOrWhiteSpace(song.Id));
            Assert.True(ids.Add(song.Id), $"duplicate song id {song.Id}");
            Assert.False(string.IsNullOrWhiteSpace(song.Title));
            Assert.False(string.IsNullOrWhiteSpace(song.Performer));
            Assert.False(string.IsNullOrWhiteSpace(song.Tagline));
            Assert.InRange(song.Bpm, 60, 180);
            Assert.True(song.LyricLines.Count >= 4);
            Assert.True(song.JokeLines.Count >= 2);
            Assert.Equal(16, song.MelodySemitones.Count);
            Assert.Equal(4, song.BassSemitones.Count);
            Assert.InRange(song.PickupChance, 0.0, 1.0);
            foreach (string line in song.LyricLines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line));
            }
        }

        Assert.Equal("Гимн Архитектору", KaraokeCatalog.Get(0).Title);
        Assert.Contains(KaraokeCatalog.Songs, s => s.Title == "Утро на «Утренней Звезде»");
        Assert.Contains(KaraokeCatalog.Songs, s => s.Title == "Буфет усталого штурмана");
        Assert.Contains(KaraokeCatalog.Songs, s => s.Title == "Шлюз 3");
        Assert.Contains(KaraokeCatalog.Songs, s => s.Title == "Приход идёт");
    }

    [Fact]
    public void Selection_NormalizesWrapsAndMovesByCircle()
    {
        Assert.Equal(0, KaraokeCatalog.NormalizeIndex(0));
        Assert.Equal(4, KaraokeCatalog.NormalizeIndex(-1));
        Assert.Equal(0, KaraokeCatalog.NormalizeIndex(5));
        Assert.Equal(1, KaraokeCatalog.NormalizeIndex(6));
        Assert.Equal(4, KaraokeCatalog.NormalizeIndex(-6));
        Assert.Equal(KaraokeCatalog.Get(0).Title, KaraokeCatalog.Get(5).Title);

        Assert.Equal(1, KaraokeCatalog.MoveSelection(0, 1));
        Assert.Equal(4, KaraokeCatalog.MoveSelection(0, -1));
        Assert.Equal(0, KaraokeCatalog.MoveSelection(4, 1));
        Assert.Equal(4, KaraokeCatalog.MoveSelection(0, -1));
        Assert.Equal(2, KaraokeCatalog.MoveSelection(0, 2));
        Assert.Equal(3, KaraokeCatalog.MoveSelection(0, -2));
    }

    [Fact]
    public void Chart_IsDeterministicAndDependsOnSeedStationAndSong()
    {
        KaraokeChart a1 = KaraokeCatalog.BuildChart(2, SeedA, 3, "Тихая Пристань");
        KaraokeChart a2 = KaraokeCatalog.BuildChart(2, SeedA, 3, "  тихая пристань ");
        AssertChartsEqual(a1, a2);

        KaraokeChart otherSeed = KaraokeCatalog.BuildChart(2, SeedB, 3, "Тихая пристань");
        Assert.NotEqual(a1.ChartSeed, otherSeed.ChartSeed);
        Assert.True(DiffersInNotes(a1, otherSeed), "another world seed should change note lanes/times");

        KaraokeChart otherStation = KaraokeCatalog.BuildChart(2, SeedA, 3, "Другая станция");
        Assert.NotEqual(a1.ChartSeed, otherStation.ChartSeed);
        Assert.True(DiffersInNotes(a1, otherStation), "another station should change the chart");

        KaraokeChart otherSystem = KaraokeCatalog.BuildChart(2, SeedA, 4, "Тихая пристань");
        Assert.NotEqual(a1.ChartSeed, otherSystem.ChartSeed);

        KaraokeChart otherSong = KaraokeCatalog.BuildChart(1, SeedA, 3, "Тихая пристань");
        Assert.NotEqual(a1.ChartSeed, otherSong.ChartSeed);
        Assert.Equal(1, otherSong.SongIndex);
        Assert.Equal("Утро на «Утренней Звезде»", otherSong.Song.Title);
    }

    [Fact]
    public void Chart_HasOrderedNotesLinesAndFormulaDuration()
    {
        for (int songIndex = 0; songIndex < KaraokeCatalog.SongCount; songIndex++)
        {
            KaraokeChart chart = KaraokeCatalog.BuildChart(songIndex, SeedA, 1, "ТИХАЯ ПРИСТАНЬ");
            KaraokeSongDefinition song = chart.Song;
            int expectedBeatMs = (int)Math.Round(60000.0 / song.Bpm, MidpointRounding.AwayFromZero);
            Assert.Equal(expectedBeatMs, chart.BeatMs);
            int totalBeats = KaraokeCatalog.LeadInBeats
                + (song.LyricLines.Count * KaraokeCatalog.BeatsPerLine)
                + KaraokeCatalog.OutroBeats;
            Assert.Equal((totalBeats * expectedBeatMs) + KaraokeCatalog.TailMs, chart.DurationMs);

            Assert.Equal(song.LyricLines.Count, chart.Lines.Count);
            Assert.True(chart.Notes.Count >= song.LyricLines.Count * KaraokeCatalog.BeatsPerLine);
            Assert.True(chart.Notes.Count <= song.LyricLines.Count * KaraokeCatalog.BeatsPerLine * 2);

            int previousTime = -1;
            for (int i = 0; i < chart.Notes.Count; i++)
            {
                KaraokeNote note = chart.Notes[i];
                Assert.Equal(i, note.Index);
                Assert.InRange(note.Lane, 0, KaraokeCatalog.LaneCount - 1);
                Assert.True(note.TimeMs > previousTime, "notes must be strictly ascending");
                Assert.True(note.TimeMs >= KaraokeCatalog.LeadInBeats * expectedBeatMs);
                Assert.True(note.TimeMs < chart.DurationMs);
                previousTime = note.TimeMs;
            }

            for (int i = 0; i < chart.Lines.Count; i++)
            {
                KaraokeLyricLine line = chart.Lines[i];
                Assert.Equal(i, line.Index);
                Assert.Equal(song.LyricLines[i], line.Text);
                int expectedStart = (KaraokeCatalog.LeadInBeats + (i * KaraokeCatalog.BeatsPerLine)) * expectedBeatMs;
                Assert.Equal(expectedStart, line.StartMs);
                Assert.Equal(expectedStart + (KaraokeCatalog.BeatsPerLine * expectedBeatMs), line.EndMs);
            }
        }
    }

    [Fact]
    public void HitWindows_MatchContractAndBoundaries()
    {
        Assert.Equal(KaraokeHitGrade.Perfect, KaraokeRules.GradeForDelta(0));
        Assert.Equal(KaraokeHitGrade.Perfect, KaraokeRules.GradeForDelta(55));
        Assert.Equal(KaraokeHitGrade.Perfect, KaraokeRules.GradeForDelta(-55));
        Assert.Equal(KaraokeHitGrade.Great, KaraokeRules.GradeForDelta(56));
        Assert.Equal(KaraokeHitGrade.Great, KaraokeRules.GradeForDelta(-56));
        Assert.Equal(KaraokeHitGrade.Great, KaraokeRules.GradeForDelta(110));
        Assert.Equal(KaraokeHitGrade.Great, KaraokeRules.GradeForDelta(-110));
        Assert.Equal(KaraokeHitGrade.Good, KaraokeRules.GradeForDelta(111));
        Assert.Equal(KaraokeHitGrade.Good, KaraokeRules.GradeForDelta(-111));
        Assert.Equal(KaraokeHitGrade.Good, KaraokeRules.GradeForDelta(170));
        Assert.Equal(KaraokeHitGrade.Good, KaraokeRules.GradeForDelta(-170));
        Assert.Equal(KaraokeHitGrade.OffBeat, KaraokeRules.GradeForDelta(171));
        Assert.Equal(KaraokeHitGrade.OffBeat, KaraokeRules.GradeForDelta(-171));
        Assert.Equal(KaraokeHitGrade.OffBeat, KaraokeRules.GradeForDelta(int.MinValue));

        Assert.Equal(1000, KaraokeRules.PointsFor(KaraokeHitGrade.Perfect));
        Assert.Equal(700, KaraokeRules.PointsFor(KaraokeHitGrade.Great));
        Assert.Equal(400, KaraokeRules.PointsFor(KaraokeHitGrade.Good));
        Assert.Equal(0, KaraokeRules.PointsFor(KaraokeHitGrade.Miss));
        Assert.Equal(0, KaraokeRules.PointsFor(KaraokeHitGrade.OffBeat));
        Assert.Equal(1.0, KaraokeRules.WeightFor(KaraokeHitGrade.Perfect));
        Assert.Equal(0.7, KaraokeRules.WeightFor(KaraokeHitGrade.Great));
        Assert.Equal(0.4, KaraokeRules.WeightFor(KaraokeHitGrade.Good));
        Assert.Equal(0.0, KaraokeRules.WeightFor(KaraokeHitGrade.Miss));

        Assert.Equal(0, KaraokeRules.ComboBonus(0));
        Assert.Equal(5, KaraokeRules.ComboBonus(1));
        Assert.Equal(150, KaraokeRules.ComboBonus(30));
        Assert.Equal(150, KaraokeRules.ComboBonus(31));
        Assert.Equal(150, KaraokeRules.ComboBonus(999));
        Assert.Equal(0, KaraokeRules.ComboBonus(-5));
    }

    [Fact]
    public void RankAndApplause_UseExactThresholds()
    {
        Assert.Equal(KaraokeRank.S, KaraokeRules.RankFor(100.0));
        Assert.Equal(KaraokeRank.S, KaraokeRules.RankFor(92.0));
        Assert.Equal(KaraokeRank.A, KaraokeRules.RankFor(91.99));
        Assert.Equal(KaraokeRank.A, KaraokeRules.RankFor(80.0));
        Assert.Equal(KaraokeRank.B, KaraokeRules.RankFor(79.99));
        Assert.Equal(KaraokeRank.B, KaraokeRules.RankFor(65.0));
        Assert.Equal(KaraokeRank.C, KaraokeRules.RankFor(64.99));
        Assert.Equal(KaraokeRank.C, KaraokeRules.RankFor(45.0));
        Assert.Equal(KaraokeRank.D, KaraokeRules.RankFor(44.99));
        Assert.Equal(KaraokeRank.D, KaraokeRules.RankFor(double.NaN));
        Assert.Equal(KaraokeRank.D, KaraokeRules.RankFor(double.PositiveInfinity)); // нечисловые значения → 0

        Assert.Equal(KaraokeApplause.Ovation, KaraokeRules.ApplauseFor(90.0, 20, 40));
        Assert.Equal(KaraokeApplause.Applause, KaraokeRules.ApplauseFor(90.0, 19, 40)); // мало комбо для овации
        Assert.Equal(KaraokeApplause.Applause, KaraokeRules.ApplauseFor(75.0, 0, 40));
        Assert.Equal(KaraokeApplause.Sparse, KaraokeRules.ApplauseFor(74.99, 40, 40));
        Assert.Equal(KaraokeApplause.Sparse, KaraokeRules.ApplauseFor(50.0, 0, 40));
        Assert.Equal(KaraokeApplause.Silence, KaraokeRules.ApplauseFor(49.99, 40, 40));
        Assert.Equal(KaraokeApplause.Silence, KaraokeRules.ApplauseFor(double.NaN, 40, 40));

        Assert.Equal("ОВАЦИЯ ЗАЛА!", KaraokeRules.ApplauseText(KaraokeApplause.Ovation));
        Assert.Equal("АПЛОДИСМЕНТЫ!", KaraokeRules.ApplauseText(KaraokeApplause.Applause));
        Assert.Equal("ЖИДКИЕ ХЛОПКИ", KaraokeRules.ApplauseText(KaraokeApplause.Sparse));
        Assert.Contains("ТИШИНА", KaraokeRules.ApplauseText(KaraokeApplause.Silence));
        Assert.NotEqual(KaraokeRules.RankTitle(KaraokeRank.S), KaraokeRules.RankTitle(KaraokeRank.D));
    }

    [Fact]
    public void Press_GradesByDeltaAndAwardsComboBonus()
    {
        KaraokeChart chart = KaraokeCatalog.BuildChart(0, SeedA, 0, "СТАНЦИЯ");
        var game = new KaraokeGame(chart);
        KaraokeNote first = chart.Notes[0];

        // Двигаемся точно к первой ноте.
        game.Tick(first.TimeMs);
        Assert.Equal(first.TimeMs, game.PositionMs);

        // Нажатие до окна (слишком рано) — «не в такт», комбо 0, кулдаун.
        var earlyGame = new KaraokeGame(chart);
        earlyGame.Tick(first.TimeMs - 400);
        KaraokeHitResult early = earlyGame.Press();
        Assert.Equal(KaraokeHitGrade.OffBeat, early.Grade);
        Assert.Equal(1, earlyGame.OffBeatCount);
        Assert.Equal(0, earlyGame.Score);
        Assert.False(early.IsHit);

        // Повторное нажатие в кулдауне — Ignored.
        KaraokeHitResult ignored = earlyGame.Press();
        Assert.Equal(KaraokeHitGrade.Ignored, ignored.Grade);
        Assert.Equal(1, earlyGame.OffBeatCount);

        // Точное попадание: 1000 + бонус min(1;30)*5 = 1005.
        KaraokeHitResult perfect = game.Press();
        Assert.Equal(KaraokeHitGrade.Perfect, perfect.Grade);
        Assert.Equal(0, perfect.NoteIndex);
        Assert.Equal(0, perfect.DeltaMs);
        Assert.Equal(1005, perfect.PointsAwarded);
        Assert.Equal(1, game.Combo);
        Assert.Equal(1005, game.Score);
        Assert.Equal(1, game.PerfectCount);
        Assert.Equal(1, game.NextNoteIndex);
        Assert.Equal(1, game.JudgedCount);
        Assert.False(perfect.ComboMilestone);

        // Следующая нота на +100 мс → Great (700 + 10).
        int deltaToSecond = chart.Notes[1].TimeMs + 100 - game.PositionMs;
        game.Tick(deltaToSecond);
        KaraokeHitResult great = game.Press();
        Assert.Equal(KaraokeHitGrade.Great, great.Grade);
        Assert.Equal(100, great.DeltaMs);
        Assert.Equal(710, great.PointsAwarded);
        Assert.Equal(2, game.Combo);

        // Третья нота на −150 мс → Good (400 + 15).
        int deltaToThird = chart.Notes[2].TimeMs - 150 - game.PositionMs;
        game.Tick(deltaToThird);
        KaraokeHitResult good = game.Press();
        Assert.Equal(KaraokeHitGrade.Good, good.Grade);
        Assert.Equal(-150, good.DeltaMs);
        Assert.Equal(415, good.PointsAwarded);
        Assert.Equal(3, game.Combo);
        Assert.Equal(1, game.PerfectCount);
        Assert.Equal(1, game.GreatCount);
        Assert.Equal(1, game.GoodCount);
        Assert.Equal(3, game.JudgedCount);
    }

    [Fact]
    public void Tick_AutoMissesPastWindowBreaksComboAndFinishesSong()
    {
        KaraokeChart chart = KaraokeCatalog.BuildChart(3, SeedA, 0, "СТАНЦИЯ");
        var game = new KaraokeGame(chart);
        KaraokeNote first = chart.Notes[0];
        KaraokeNote second = chart.Notes[1];

        // Попадаем в первую ноту, затем пропускаем вторую.
        game.Tick(first.TimeMs);
        Assert.Equal(KaraokeHitGrade.Perfect, game.Press().Grade);
        Assert.Equal(1, game.Combo);

        game.Tick(second.TimeMs + KaraokeRules.GoodWindowMs - game.PositionMs);
        Assert.Equal(1, game.Combo);
        Assert.Equal(0, game.MissCount); // окно ещё включительно

        KaraokeTickResult tick = game.Tick(1);
        Assert.Equal(1, tick.NewMisses);
        Assert.Equal(1, game.MissCount);
        Assert.Equal(0, game.Combo);
        Assert.False(tick.FinishedNow);

        // Догоняем до конца: оставшиеся ноты списываются в промахи, состояние Finished.
        KaraokeTickResult endTick = game.Tick(chart.DurationMs + 5000);
        Assert.True(endTick.FinishedNow);
        Assert.Equal(KaraokePlayState.Finished, game.State);
        Assert.Equal(chart.DurationMs, game.PositionMs);
        Assert.Equal(game.TotalNotes - 1, game.MissCount);
        Assert.Equal(game.TotalNotes, game.JudgedCount);
        Assert.Equal(1, game.PerfectCount);

        // После финиша тики и нажатия — no-op.
        Assert.Equal(default, game.Tick(1000));
        Assert.Equal(KaraokeHitGrade.Ignored, game.Press().Grade);

        // Отрицательный тик не откатывает время.
        var fresh = new KaraokeGame(chart);
        fresh.Tick(-500);
        Assert.Equal(0, fresh.PositionMs);
    }

    [Fact]
    public void FullPerfectRun_ReachesMaxScoreSOvationAndNewRecord()
    {
        KaraokeChart chart = KaraokeCatalog.BuildChart(4, SeedB, 2, "СТАНЦИЯ");
        var game = new KaraokeGame(chart);
        int expectedScore = 0;
        int combo = 0;
        int milestones = 0;
        foreach (KaraokeNote note in chart.Notes)
        {
            game.Tick(note.TimeMs - game.PositionMs);
            KaraokeHitResult hit = game.Press();
            Assert.Equal(KaraokeHitGrade.Perfect, hit.Grade);
            combo++;
            expectedScore += KaraokeRules.PerfectPoints + KaraokeRules.ComboBonus(combo);
            Assert.Equal(expectedScore, game.Score);
            if (combo % KaraokeRules.ComboMilestoneEvery == 0)
            {
                Assert.True(hit.ComboMilestone);
                milestones++;
            }
            else
            {
                Assert.False(hit.ComboMilestone);
            }
        }

        Assert.Equal(chart.Notes.Count / KaraokeRules.ComboMilestoneEvery, milestones);
        Assert.True(game.Tick(chart.DurationMs - game.PositionMs + 10).FinishedNow);
        KaraokeResult result = game.BuildResult();
        Assert.Equal(chart.Notes.Count, result.TotalNotes);
        Assert.Equal(chart.Notes.Count, result.PerfectCount);
        Assert.Equal(chart.Notes.Count, result.MaxCombo);
        Assert.Equal(0, result.MissCount);
        Assert.Equal(0, result.OffBeatCount);
        Assert.Equal(expectedScore, result.Score);
        Assert.Equal(100.0, result.AccuracyPercent, 6);
        Assert.Equal(KaraokeRank.S, result.Rank);
        Assert.Equal(KaraokeApplause.Ovation, result.Applause);
        Assert.Equal("ОВАЦИЯ ЗАЛА!", result.ApplauseText);
        Assert.False(string.IsNullOrWhiteSpace(result.Comment));
        Assert.Equal(chart.Song.Title, result.SongTitle);
        Assert.Equal(chart.ChartSeed, result.ChartSeed);

        var records = new KaraokeRecords();
        Assert.Equal(0, records.BestScore(4));
        Assert.True(records.Record(result));
        Assert.Equal(result.Score, records.BestScore(4));
        Assert.False(records.Record(result));
        Assert.True(records.Record(result with { Score = result.Score + 1 }));
        Assert.Equal(result.Score + 1, records.BestScore(4));
        Assert.Equal(0, records.BestScore(0));
        records.Reset();
        Assert.Equal(0, records.BestScore(4));
    }

    [Fact]
    public void AllMissedRun_IsSilentDAndDeterministicComment()
    {
        KaraokeChart chart = KaraokeCatalog.BuildChart(1, SeedA, 0, "СТАНЦИЯ");
        var game = new KaraokeGame(chart);
        game.Tick(chart.DurationMs + 1);
        KaraokeResult result = game.BuildResult();
        Assert.Equal(0, result.Score);
        Assert.Equal(0, result.MaxCombo);
        Assert.Equal(0, result.PerfectCount);
        Assert.Equal(chart.Notes.Count, result.MissCount);
        Assert.Equal(0.0, result.AccuracyPercent);
        Assert.Equal(KaraokeRank.D, result.Rank);
        Assert.Equal(KaraokeApplause.Silence, result.Applause);
        Assert.Equal(KaraokeCatalog.PickSongJoke(chart), result.Comment);
        Assert.Contains(result.Comment, chart.Song.JokeLines);
    }

    [Fact]
    public void MixedRun_ComputesWeightedAccuracyRankAndComboReset()
    {
        KaraokeChart chart = KaraokeCatalog.BuildChart(2, SeedA, 0, "СТАНЦИЯ");
        Assert.True(chart.Notes.Count >= 6);
        var game = new KaraokeGame(chart);

        // 1: Perfect, 2: Great (+100), 3: Good (−150), 4: пропуск, 5: Perfect, 6: OffBeat перед нотой.
        game.Tick(chart.Notes[0].TimeMs - game.PositionMs);
        Assert.Equal(KaraokeHitGrade.Perfect, game.Press().Grade);
        game.Tick(chart.Notes[1].TimeMs + 100 - game.PositionMs);
        Assert.Equal(KaraokeHitGrade.Great, game.Press().Grade);
        game.Tick(chart.Notes[2].TimeMs - 150 - game.PositionMs);
        Assert.Equal(KaraokeHitGrade.Good, game.Press().Grade);
        Assert.Equal(3, game.Combo);
        game.Tick(chart.Notes[3].TimeMs + KaraokeRules.GoodWindowMs + 1 - game.PositionMs);
        Assert.Equal(0, game.Combo);
        Assert.Equal(1, game.MissCount);
        game.Tick(chart.Notes[4].TimeMs - game.PositionMs);
        Assert.Equal(KaraokeHitGrade.Perfect, game.Press().Grade);
        Assert.Equal(1, game.Combo);

        // За 400 мс до шестой ноты — «не в такт» сбрасывает комбо.
        game.Tick(chart.Notes[5].TimeMs - 400 - game.PositionMs);
        KaraokeHitResult offBeat = game.Press();
        Assert.Equal(KaraokeHitGrade.OffBeat, offBeat.Grade);
        Assert.Equal(0, game.Combo);
        Assert.Equal(1, game.OffBeatCount);

        game.Tick(chart.DurationMs - game.PositionMs + 1);
        KaraokeResult result = game.BuildResult();
        double expectedWeight = 1.0 + 0.7 + 0.4 + 1.0;
        double expectedAccuracy = expectedWeight / chart.Notes.Count * 100.0;
        Assert.Equal(expectedAccuracy, result.AccuracyPercent, 6);
        Assert.Equal(chart.Notes.Count - 4, result.MissCount);
        Assert.Equal(1, result.OffBeatCount);
        Assert.Equal(3, result.MaxCombo);
    }

    [Fact]
    public void SameInputs_ProduceIdenticalResults_AndCultureInvariant()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            KaraokeResult first = RunScripted(SeedA, "ТИХАЯ ПРИСТАНЬ");
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            KaraokeResult second = RunScripted(SeedA, "ТИХАЯ ПРИСТАНЬ");
            Assert.Equal(first, second);
            Assert.Equal(first.Comment, second.Comment);
            Assert.Equal(first.Score, second.Score);
            Assert.Equal(first.AccuracyPercent, second.AccuracyPercent);

            KaraokeResult other = RunScripted(SeedB, "ТИХАЯ ПРИСТАНЬ");
            Assert.NotEqual(first.ChartSeed, other.ChartSeed);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static KaraokeResult RunScripted(ulong seed, string station)
    {
        KaraokeChart chart = KaraokeCatalog.BuildChart(3, seed, 1, station);
        var game = new KaraokeGame(chart);
        for (int i = 0; i < chart.Notes.Count; i++)
        {
            KaraokeNote note = chart.Notes[i];
            int offset = i % 3 == 0 ? 0 : (i % 3 == 1 ? 90 : -140);
            game.Tick(note.TimeMs + offset - game.PositionMs);
            if (i == 4)
            {
                continue; // пропуск
            }

            game.Press();
        }

        game.Tick(chart.DurationMs - game.PositionMs + 1);
        return game.BuildResult();
    }

    private static void AssertChartsEqual(KaraokeChart expected, KaraokeChart actual)
    {
        Assert.Equal(expected.SongIndex, actual.SongIndex);
        Assert.Equal(expected.ChartSeed, actual.ChartSeed);
        Assert.Equal(expected.BeatMs, actual.BeatMs);
        Assert.Equal(expected.DurationMs, actual.DurationMs);
        Assert.Equal(expected.Notes.Count, actual.Notes.Count);
        for (int i = 0; i < expected.Notes.Count; i++)
        {
            Assert.Equal(expected.Notes[i], actual.Notes[i]);
        }

        Assert.Equal(expected.Lines.Count, actual.Lines.Count);
        for (int i = 0; i < expected.Lines.Count; i++)
        {
            Assert.Equal(expected.Lines[i], actual.Lines[i]);
        }

        Assert.Equal(KaraokeCatalog.PickSongJoke(expected), KaraokeCatalog.PickSongJoke(actual));
    }

    private static bool DiffersInNotes(KaraokeChart a, KaraokeChart b)
    {
        if (a.Notes.Count != b.Notes.Count)
        {
            return true;
        }

        for (int i = 0; i < a.Notes.Count; i++)
        {
            if (a.Notes[i].TimeMs != b.Notes[i].TimeMs || a.Notes[i].Lane != b.Notes[i].Lane)
            {
                return true;
            }
        }

        return false;
    }
}
