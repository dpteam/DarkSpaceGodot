using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Data;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Форматирование координат: все уровни, дистанция, направление и игровая дата.</summary>
public sealed class MediaAddressFormatterTests
{
    [Fact]
    public void Full_ContainsEveryHierarchyLevel()
    {
        string text = MediaAddressFormatter.FormatFull(MediaTestKit.Target, MediaTestKit.Observer, 1_000L);
        Assert.Contains("Вселенная", text, System.StringComparison.Ordinal);
        Assert.Contains("Скопление 0", text, System.StringComparison.Ordinal);
        Assert.Contains("Группа 0", text, System.StringComparison.Ordinal);
        Assert.Contains("Галактика 1", text, System.StringComparison.Ordinal);
        Assert.Contains("Сектор 2", text, System.StringComparison.Ordinal);
        Assert.Contains("Система KX-7", text, System.StringComparison.Ordinal);
        Assert.Contains("Тело KX-7 III", text, System.StringComparison.Ordinal);
        Assert.Contains("дистанция", text, System.StringComparison.Ordinal);
        Assert.Contains("направление", text, System.StringComparison.Ordinal);
        Assert.Contains("дата", text, System.StringComparison.Ordinal);
    }

    [Fact]
    public void Short_UsesCompactHierarchy()
    {
        string text = MediaAddressFormatter.FormatShort(MediaTestKit.Target, MediaTestKit.Observer, 1_000L);
        Assert.Contains("Скопление 0", text, System.StringComparison.Ordinal);
        Assert.Contains("Галактика 1", text, System.StringComparison.Ordinal);
        Assert.Contains("сектор 2", text, System.StringComparison.Ordinal);
        Assert.Contains("система KX-7", text, System.StringComparison.Ordinal);
        Assert.Contains("тело KX-7 III", text, System.StringComparison.Ordinal);
    }

    [Fact]
    public void UniverseAndGalaxyLevelsFormatWithoutChildren()
    {
        string universe = MediaAddressFormatter.FormatFull(CosmicEventAddress.Universe());
        Assert.Equal("Вселенная · id u", universe);
        string galaxy = MediaAddressFormatter.FormatFull(CosmicEventAddress.Galaxy(0, 1, 2));
        Assert.Contains("Галактика 2", galaxy, System.StringComparison.Ordinal);
        Assert.DoesNotContain("Система", galaxy, System.StringComparison.Ordinal);
    }

    [Fact]
    public void Canonical_ContainsExpandedAndMapCompatibleIds()
    {
        string text = MediaAddressFormatter.FormatCanonical(MediaTestKit.Target);
        Assert.Contains("u/c0/g0/x1/sec2/s7/b3", text, System.StringComparison.Ordinal);
        Assert.Contains("u/c0/g0/x1/s7", text, System.StringComparison.Ordinal);
    }

    [Fact]
    public void Distance_SamePlaceAndPositiveDistance()
    {
        Assert.Equal("на месте", MediaAddressFormatter.FormatDistance(MediaTestKit.Target, MediaTestKit.Target));
        CosmicEventAddress near = new(0, 0, 1, 2, 7, -1, new Vector3D(0.0, 0.0, 0.0));
        CosmicEventAddress far = new(0, 0, 1, 2, 7, -1, new Vector3D(10.0, 0.0, 0.0));
        Assert.Contains("10", MediaAddressFormatter.FormatDistance(near, far), System.StringComparison.Ordinal);
        Assert.Contains("св. лет", MediaAddressFormatter.FormatDistance(near, far), System.StringComparison.Ordinal);
    }

    [Fact]
    public void Direction_UsesDominantAxis()
    {
        CosmicEventAddress origin = new(0, 0, 1, 2, 7, -1, new Vector3D(0.0, 0.0, 0.0));
        Assert.Equal("к востоку", MediaAddressFormatter.FormatDirection(origin, new(0, 0, 1, 2, 7, -1, new Vector3D(10.0, 0.0, 0.0))));
        Assert.Equal("к западу", MediaAddressFormatter.FormatDirection(origin, new(0, 0, 1, 2, 7, -1, new Vector3D(-10.0, 0.0, 0.0))));
        Assert.Equal("к северу", MediaAddressFormatter.FormatDirection(origin, new(0, 0, 1, 2, 7, -1, new Vector3D(0.0, 10.0, 0.0))));
        Assert.Equal("к югу", MediaAddressFormatter.FormatDirection(origin, new(0, 0, 1, 2, 7, -1, new Vector3D(0.0, -10.0, 0.0))));
        Assert.Equal("вверх", MediaAddressFormatter.FormatDirection(origin, new(0, 0, 1, 2, 7, -1, new Vector3D(0.0, 0.0, 10.0))));
        Assert.Equal("вниз", MediaAddressFormatter.FormatDirection(origin, new(0, 0, 1, 2, 7, -1, new Vector3D(0.0, 0.0, -10.0))));
        Assert.Equal("на месте", MediaAddressFormatter.FormatDirection(origin, origin));
    }

    [Fact]
    public void FormatDate_UsesGameDaysAndInvariantPad()
    {
        Assert.Equal("День 0, 00:00", MediaAddressFormatter.FormatDate(0L));
        Assert.Equal("День 1, 01:01", MediaAddressFormatter.FormatDate(90_061L));
        Assert.Equal("Д12 14:05", MediaAddressFormatter.FormatDateShort(1_087_500L));
        Assert.Equal("День 0, 00:00", MediaAddressFormatter.FormatDate(-5L));
    }

    [Fact]
    public void FormatStamp_ContainsDateDistanceAndDirection()
    {
        string stamp = MediaAddressFormatter.FormatStamp(MediaTestKit.Target, MediaTestKit.Observer, 1_000L);
        Assert.Contains("День 0", stamp, System.StringComparison.Ordinal);
        Assert.Contains("св. лет", stamp, System.StringComparison.Ordinal);
        Assert.Contains("направление", stamp, System.StringComparison.Ordinal);
    }
}