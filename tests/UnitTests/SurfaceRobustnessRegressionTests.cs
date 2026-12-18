using System;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии подсистемы поверхности/вылазки: битые идентификаторы объектов не должны бросать
/// исключения, а HUD-формат времени не должен переполняться на больших остатках.
/// </summary>
public sealed class SurfaceRobustnessRegressionTests
{
    /// <summary>Битый/пустой идентификатор руины или поселения читается как «не осмотрен».</summary>
    [Fact]
    public void FeatureSession_StatusOfBrokenId_DoesNotThrow()
    {
        var session = new SurfaceFeatureSession();
        Assert.Equal(SurfaceFeatureStatus.Unexplored, session.StatusOf(null));
        Assert.Equal(SurfaceFeatureStatus.Unexplored, session.StatusOf(string.Empty));
        Assert.False(session.IsLooted(null));
        Assert.False(session.IsVisited(string.Empty));

        session.Reset();
        Assert.Equal(SurfaceFeatureStatus.Unexplored, session.StatusOf(null));
    }

    /// <summary>Объект без идентификатора можно осмотреть: статус пишется под пустым ключом, без исключений.</summary>
    [Fact]
    public void FeatureSession_InteractWithBrokenId_IsStableAndRepeatable()
    {
        var session = new SurfaceFeatureSession();
        var ruin = new SurfaceFeature { Id = null!, Kind = SurfaceFeatureKind.Ruin };
        SurfaceFeatureInteraction first = session.Interact(ruin);
        Assert.True(first.InspectedNow);
        Assert.Equal(SurfaceFeatureStatus.Inspected, session.StatusOf(string.Empty));
        SurfaceFeatureInteraction second = session.Interact(ruin);
        Assert.False(second.InspectedNow);
        Assert.Single(session.Journal);
    }

    /// <summary>Формат остатка смены не переполняется и не уходит в минус на больших значениях.</summary>
    [Fact]
    public void TimeRemaining_HugeOrBrokenValues_StayValid()
    {
        Assert.Equal("07:42", SurfaceHudFormatter.TimeRemaining(462.4));
        Assert.Equal("00:00", SurfaceHudFormatter.TimeRemaining(-1.0));
        Assert.Equal("00:00", SurfaceHudFormatter.TimeRemaining(double.NaN));
        Assert.Equal("00:00", SurfaceHudFormatter.TimeRemaining(double.NegativeInfinity));

        // Переполнение int раньше давало отрицательные минуты («-35791394:-8»).
        string big = SurfaceHudFormatter.TimeRemaining(3_000_000_000.0);
        Assert.DoesNotContain("-", big);
        Assert.Equal("1666666:39", big);

        Assert.Equal("1666666:39", SurfaceHudFormatter.TimeRemaining(double.MaxValue));
        Assert.Equal("1666666:39", SurfaceHudFormatter.TimeRemaining(SurfaceHudFormatter.MaxDisplaySeconds));
    }
}