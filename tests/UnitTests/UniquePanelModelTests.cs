using System;
using System.Collections.Generic;
using DarkSpace.Core.Unique;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Модель панели необычных механик: клампы долей/точек/сетки/серии и корректные данные для
/// самодраного PS1-оверлея 640×480.
/// </summary>
public sealed class UniquePanelModelTests
{
    [Fact]
    public void Clamped_ClampsGaugePointsStatsNotesAndGrid()
    {
        var model = new UniquePanelModel
        {
            Kind = (UniqueMechanicKind)99,
            Visual = UniquePanelVisual.EchoGrid,
            Tone = UniquePanelTone.Neutral,
            Title = new string('T', 200),
            Subtitle = new string('S', 300),
            GaugeFraction = 8.5,
            GaugeLabel = new string('G', 90),
            Footer = new string('F', 400),
            SeriesMid = -3.0,
            GridWidth = 500,
            GridHeight = 500,
            GridCells = new byte[] { 1, 2, 3 },
            GridRevealed = new bool[] { true },
            Focus = new UniquePanelPoint(double.NaN, 5.0),
            Path = new List<UniquePanelPoint>
            {
                new(-4.0, 9.0),
                new(0.5, 0.5),
                new(double.PositiveInfinity, -1.0),
            },
            Series = new[] { double.NaN, 2.0, -2.0, double.PositiveInfinity },
        };
        for (int i = 0; i < 20; i++)
        {
            model.Stats.Add(new UniquePanelStat { Label = "L" + i, Value = "V" + i });
            model.Notes.Add("note " + i);
        }

        UniquePanelModel clamped = model.Clamped();

        Assert.Equal(UniqueMechanicKind.GravitySlingshot, clamped.Kind);
        Assert.Equal(1.0, clamped.GaugeFraction);
        Assert.Equal(0.0, clamped.SeriesMid);
        Assert.InRange(clamped.Focus.X, 0.0, 1.0);
        Assert.InRange(clamped.Focus.Y, 0.0, 1.0);
        Assert.Equal(UniquePanelModel.MaxStats, clamped.Stats.Count);
        Assert.Equal(UniquePanelModel.MaxNotes, clamped.Notes.Count);
        Assert.Equal(64, clamped.Title.Length);
        Assert.Equal(96, clamped.Subtitle.Length);
        Assert.Equal(48, clamped.GaugeLabel.Length);
        Assert.Equal(120, clamped.Footer.Length);
        Assert.Equal(UniquePanelModel.MaxGridWidth, clamped.GridWidth);
        Assert.Equal(UniquePanelModel.MaxGridHeight, clamped.GridHeight);
        Assert.Equal(UniquePanelModel.MaxGridWidth * UniquePanelModel.MaxGridHeight, clamped.GridCells.Length);
        Assert.Equal(clamped.GridCells.Length, clamped.GridRevealed.Length);
        Assert.Equal(3, clamped.Path.Count);
        foreach (UniquePanelPoint point in clamped.Path)
        {
            Assert.InRange(point.X, 0.0, 1.0);
            Assert.InRange(point.Y, 0.0, 1.0);
        }

        Assert.Equal(4, clamped.Series.Length);
        foreach (double value in clamped.Series)
        {
            Assert.InRange(value, 0.0, 1.0);
        }

        Assert.Equal(0.5, clamped.Series[0]);
        Assert.Equal(0.5, clamped.Series[3]);
    }

    [Fact]
    public void NormalizeSeries_HandlesEmptyEqualAndInvalidValues()
    {
        Assert.Empty(UniquePanelModel.NormalizeSeries(null));
        Assert.Empty(UniquePanelModel.NormalizeSeries(Array.Empty<double>()));

        double[] flat = UniquePanelModel.NormalizeSeries(new[] { 5.0, 5.0, 5.0 });
        Assert.Equal(3, flat.Length);
        foreach (double value in flat)
        {
            Assert.Equal(0.5, value);
        }

        double[] mixed = UniquePanelModel.NormalizeSeries(new[] { double.NaN, 1.0, 3.0, double.PositiveInfinity });
        Assert.Equal(4, mixed.Length);
        Assert.Equal(0.5, mixed[0]);
        Assert.Equal(0.0, mixed[1]);
        Assert.Equal(1.0, mixed[2]);
        Assert.Equal(0.5, mixed[3]);
    }

    [Fact]
    public void NormalizeSeries_CapsLength()
    {
        var values = new double[UniquePanelModel.MaxSeriesPoints + 25];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = i;
        }

        Assert.Equal(UniquePanelModel.MaxSeriesPoints, UniquePanelModel.NormalizeSeries(values).Length);
    }

    [Fact]
    public void NormalizeValue_ClampsIndexAndHandlesFlatSeries()
    {
        Assert.Equal(0.5, UniquePanelModel.NormalizeValue(null, 0));
        Assert.Equal(0.5, UniquePanelModel.NormalizeValue(new[] { 2.0, 2.0 }, 5));
        Assert.Equal(0.0, UniquePanelModel.NormalizeValue(new[] { 1.0, 2.0, 3.0 }, -4));
        Assert.Equal(1.0, UniquePanelModel.NormalizeValue(new[] { 1.0, 2.0, 3.0 }, 99));
    }

    [Fact]
    public void SlingshotPanel_HasArcFocusAndTone()
    {
        GravitySlingshotRun success = new(seed: 1, difficulty: 1, variant: 1, 5000.0, 156.4, -1);
        UniquePanelModel model = success.ToPanelModel();

        Assert.Equal(UniqueMechanicKind.GravitySlingshot, model.Kind);
        Assert.Equal(UniquePanelVisual.SlingshotArc, model.Visual);
        Assert.Equal(UniquePanelTone.Good, model.Tone);
        Assert.Equal(33, model.Path.Count);
        Assert.InRange(model.Focus.X, 0.06, 0.94);
        Assert.InRange(model.Focus.Y, 0.06, 0.94);
        Assert.InRange(model.GaugeFraction, 0.0, 1.0);
        Assert.Equal(8, model.Stats.Count);
        Assert.NotEmpty(model.Notes);
        Assert.Equal(0, model.GridWidth);
        Assert.Empty(model.Series);

        GravitySlingshotRun crash = new(seed: 1, difficulty: 1, variant: 0, -5.0, 30.0, 1);
        UniquePanelModel crashModel = crash.ToPanelModel();
        Assert.Equal(UniquePanelTone.Bad, crashModel.Tone);
        Assert.Contains(crashModel.Notes, note => note.Contains("корпус", StringComparison.Ordinal));
    }

    [Fact]
    public void EchoPanel_HasGridWithRevealedCells()
    {
        EchoLocationRun run = new(seed: 21);
        int index = run.Map.CavityIndices[0];
        int x = index % EchoLocationMap.Width;
        int y = index / EchoLocationMap.Width;
        run.Ping(x, y);

        UniquePanelModel model = run.ToPanelModel();

        Assert.Equal(UniquePanelVisual.EchoGrid, model.Visual);
        Assert.Equal(EchoLocationMap.Width, model.GridWidth);
        Assert.Equal(EchoLocationMap.Height, model.GridHeight);
        Assert.Equal(EchoLocationMap.Width * EchoLocationMap.Height, model.GridCells.Length);
        Assert.Equal(model.GridCells.Length, model.GridRevealed.Length);
        Assert.True(model.GridRevealed[index]);
        Assert.Equal((byte)EchoTile.Cavity, model.GridCells[index]);
        Assert.InRange(model.GaugeFraction, 0.0, 1.0);
        Assert.NotEmpty(model.Stats);
        Assert.NotEmpty(model.Notes);
    }

    [Fact]
    public void TradePanel_HasSeriesAndMidLine()
    {
        TradeIntuitionRun run = new(seed: 22, difficulty: 2, variant: 1, horizonTicks: 4);
        TradeDirection direction = run.RealizedMovePercent >= 0.0
            ? TradeDirection.Bullish
            : TradeDirection.Bearish;
        run.Commit(direction, 2);

        UniquePanelModel model = run.ToPanelModel();

        Assert.Equal(UniquePanelVisual.TradeChart, model.Visual);
        Assert.Equal(5, model.Series.Length);
        Assert.InRange(model.SeriesMid, 0.0, 1.0);
        Assert.InRange(model.GaugeFraction, 0.0, 1.0);
        Assert.Contains(model.Stats, stat => stat.Label == "СТАВКА");
        Assert.Contains(model.Stats, stat => stat.Label == "ДВИЖЕНИЕ");
        Assert.NotEmpty(model.Notes);
    }
}
