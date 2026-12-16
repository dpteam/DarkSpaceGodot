using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Missions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты форматирования сроков контрактов и порогов предупреждения (общий код ядра и UI).</summary>
public sealed class MissionDeadlineTests
{
    private static MissionState Mission(double deadlineSeconds, double acceptedAt = 100.0) => new(
        new MissionOffer(
            0,
            MissionType.Delivery,
            "Доставка: «Нейростим» → Тест",
            "Брифинг",
            1,
            "Тест",
            0,
            4,
            500,
            7,
            deadlineSeconds,
            0.0,
            FactionType.EmpireOfDawn),
        MissionStatus.InTransit,
        acceptedAt,
        acceptedAt + deadlineSeconds,
        0.0);

    [Theory]
    [InlineData(0.0, "00:00")]
    [InlineData(5.0, "00:05")]
    [InlineData(59.5, "01:00")]
    [InlineData(65.0, "01:05")]
    [InlineData(300.0, "05:00")]
    [InlineData(600.0, "10:00")]
    [InlineData(-3.0, "00:00")]
    [InlineData(double.NaN, "00:00")]
    public void Format_IsMmSsAndRoundsUp(double seconds, string expected)
    {
        Assert.Equal(expected, MissionDeadline.Format(seconds));
    }

    [Theory]
    [InlineData(0.0, "0 с")]
    [InlineData(45.0, "45 с")]
    [InlineData(60.0, "1 мин")]
    [InlineData(90.0, "2 мин")]
    [InlineData(300.0, "5 мин")]
    [InlineData(420.0, "7 мин")]
    [InlineData(double.PositiveInfinity, "0 с")]
    public void FormatSpan_UsesMinutesForLongDeadlines(double seconds, string expected)
    {
        Assert.Equal(expected, MissionDeadline.FormatSpan(seconds));
    }

    [Fact]
    public void Describe_UsesBothFormatsForOffersAndRemaining()
    {
        Assert.Equal("срок 05:00 (≈5 мин)", MissionDeadline.Describe(300.0));
        Assert.Equal("осталось 01:05 (≈2 мин)", MissionDeadline.DescribeRemaining(65.0));
    }

    [Theory]
    [InlineData(600.0, 150.0, 60.0)]
    [InlineData(240.0, 60.0, 30.0)]
    [InlineData(60.0, 60.0, 30.0)]
    [InlineData(0.0, 60.0, 30.0)]
    [InlineData(double.NaN, 60.0, 30.0)]
    public void Thresholds_ScaleWithDeadlineButNeverBelowMinimum(
        double deadlineSeconds,
        double expectedWarning,
        double expectedUrgent)
    {
        Assert.Equal(expectedWarning, MissionDeadline.WarningThreshold(deadlineSeconds), precision: 9);
        Assert.Equal(expectedUrgent, MissionDeadline.UrgentThreshold(deadlineSeconds), precision: 9);
    }

    [Theory]
    [InlineData(500.0, 600.0, MissionDeadline.Level.Normal)]
    [InlineData(150.0, 600.0, MissionDeadline.Level.Warning)]
    [InlineData(60.0, 600.0, MissionDeadline.Level.Urgent)]
    [InlineData(0.0, 600.0, MissionDeadline.Level.Expired)]
    [InlineData(120.0, 300.0, MissionDeadline.Level.Normal)]
    [InlineData(75.0, 300.0, MissionDeadline.Level.Warning)]
    [InlineData(30.0, 300.0, MissionDeadline.Level.Urgent)]
    public void LevelFor_UsesFractionOfFullDeadline(
        double remainingSeconds,
        double deadlineSeconds,
        MissionDeadline.Level expected)
    {
        Assert.Equal(expected, MissionDeadline.LevelFor(remainingSeconds, deadlineSeconds));
    }

    [Fact]
    public void Remaining_UsesSimTimeAndNeverGoesNegative()
    {
        MissionState mission = Mission(300.0, acceptedAt: 100.0);
        Assert.Equal(300.0, MissionDeadline.Remaining(mission, 100.0), precision: 9);
        Assert.Equal(40.0, MissionDeadline.Remaining(mission, 360.0), precision: 9);
        Assert.Equal(0.0, MissionDeadline.Remaining(mission, 500.0), precision: 9);
        Assert.Throws<ArgumentNullException>(() => MissionDeadline.Remaining(null!, 0.0));
    }
}