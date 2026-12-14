using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты непрерывного свип-теста «сфера против отрезка» и выбора самого раннего контакта.</summary>
public sealed class CollisionSystemTests
{
    [Fact]
    public void SweepSphere_DirectHit_ReturnsImpactFractionAndNormal()
    {
        var p0 = new Vector3D(-5.0, 0.0, 0.0);
        var d = new Vector3D(10.0, 0.0, 0.0);
        Assert.True(CollisionSystem.SweepSphere(p0, d, 1.0, out double tHit, out Vector3D normal));
        V2TestKit.Close(0.4, tHit, 1e-12);
        V2TestKit.Close(-1.0, normal.X, 1e-12);
        V2TestKit.Close(0.0, normal.Y, 1e-12);
        V2TestKit.Close(0.0, normal.Z, 1e-12);
        V2TestKit.Close(1.0, normal.Length, 1e-12);
    }

    [Fact]
    public void SweepSphere_MissAndZeroStep_ReturnFalse()
    {
        Assert.False(CollisionSystem.SweepSphere(new Vector3D(-5.0, 2.0, 0.0), new Vector3D(10.0, 0.0, 0.0), 1.0, out _, out _));
        Assert.False(CollisionSystem.SweepSphere(new Vector3D(-5.0, 1.0 + 1e-9, 0.0), new Vector3D(10.0, 0.0, 0.0), 1.0, out _, out _));
        Assert.False(CollisionSystem.SweepSphere(new Vector3D(5.0, 0.0, 0.0), new Vector3D(10.0, 0.0, 0.0), 1.0, out _, out _));
        Assert.False(CollisionSystem.SweepSphere(new Vector3D(2.0, 0.0, 0.0), new Vector3D(0.0, 0.0, 0.0), 1.0, out _, out _));
    }

    [Fact]
    public void SweepSphere_GrazingAndStartingInside_AreHits()
    {
        // Касание поверхности: y = radius.
        Assert.True(CollisionSystem.SweepSphere(new Vector3D(-5.0, 1.0, 0.0), new Vector3D(10.0, 0.0, 0.0), 1.0, out double tTangency, out Vector3D tangentNormal));
        V2TestKit.Close(0.5, tTangency, 1e-12);
        V2TestKit.Close(0.0, tangentNormal.X, 1e-12);
        V2TestKit.Close(1.0, tangentNormal.Y, 1e-12);

        // Старт внутри сферы: t = 0, нормаль по начальной точке.
        Assert.True(CollisionSystem.SweepSphere(new Vector3D(0.0, 0.5, 0.0), new Vector3D(0.0, 0.0, 1.0), 1.0, out double tInside, out Vector3D insideNormal));
        V2TestKit.Close(0.0, tInside, 1e-15);
        V2TestKit.Close(0.0, insideNormal.X, 1e-12);
        V2TestKit.Close(1.0, insideNormal.Y, 1e-12);

        // Старт в центре: нормаль — детерминированный fallback Up.
        Assert.True(CollisionSystem.SweepSphere(Vector3D.Zero, new Vector3D(0.0, 0.0, 0.0), 1.0, out double tCenter, out Vector3D centerNormal));
        V2TestKit.Close(0.0, tCenter, 1e-15);
        Assert.Equal(ShipAxes.Up, centerNormal);
    }

    [Fact]
    public void SweepSphere_NoTunneling_ForSegmentManyRadiiLong()
    {
        // Отрезок длиной 100 радиусов за один тик: сфера радиуса 1 пересекается геометрически.
        var p0 = new Vector3D(-50.0, 0.2, 0.1);
        var d = new Vector3D(100.0, 0.0, 0.0);
        Assert.True(CollisionSystem.SweepSphere(p0, d, 1.0, out double tHit, out Vector3D normal));
        Assert.InRange(tHit, 0.0, 1.0);
        V2TestKit.Close(1.0, (p0 + (d * tHit)).Length, 1e-12);
        V2TestKit.Close(1.0, normal.Length, 1e-12);

        // Промах по касательной: проходим мимо на 1.0001 радиуса.
        Assert.False(CollisionSystem.SweepSphere(new Vector3D(-50.0, 1.0001, 0.0), d, 1.0, out _, out _));
    }

    [Fact]
    public void FindEarliest_DetectsMovingBody_WithRelativeSegment()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 1, hasStation: false);
        double t0 = 0.0;
        const double dt = 1.0;
        double t1 = t0 + dt;
        Vector3D bodyStart = model.BodyPosition(0, t0);
        Vector3D bodyEnd = model.BodyPosition(0, t1);
        double radius = model.ContactRadius(0);

        // Корабль стартует на 0.001 AU «выше» планеты по нормали и пролетает сквозь неё за тик.
        Vector3D normal = Vector3D.Cross(bodyStart, model.BodyVelocity(0, t0)).Normalized();
        Vector3D shipStart = bodyStart + (normal * (radius + 0.001));
        Vector3D shipEnd = bodyEnd - (normal * (radius + 0.001));
        Vector3D shipVelocity = (shipEnd - shipStart) * (1.0 / dt);

        Contact contact = CollisionSystem.FindEarliest(model, shipStart, shipEnd, shipVelocity, t0, t1);
        Assert.Equal(ContactKind.Planet, contact.Kind);
        Assert.Equal(0, contact.BodyIndex);
        Assert.InRange(contact.TimeOfImpact, 0.0, 1.0);
        V2TestKit.Close(radius, contact.Radius, 1e-15);
        Assert.True(contact.RelativeSpeed > 0.0);
        Assert.True(contact.ClosingSpeed > 0.0);
    }

    [Fact]
    public void FindEarliest_ReturnsNone_WhenNothingIntersects()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 2, hasStation: true);
        var start = new Vector3D(5.0, 5.0, 5.0);
        var end = new Vector3D(5.0, 5.0, 5.001);
        Contact contact = CollisionSystem.FindEarliest(model, start, end, Vector3D.Zero, 0.0, 0.1);
        Assert.Equal(ContactKind.None, contact.Kind);
        Assert.Equal(-1, contact.BodyIndex);
        Assert.Throws<ArgumentNullException>(() => CollisionSystem.FindEarliest(null!, start, end, Vector3D.Zero, 0.0, 0.1));
    }

    [Fact]
    public void FindEarliest_StarContact_AndStationContact_AreDetected()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 1, hasStation: true);
        double starRadius = model.StarRadius + ScaleModelV2.HullClearanceAu;
        Vector3D starStart = new(starRadius + 0.01, 0.0, 0.0);
        Vector3D starEnd = new(-starRadius - 0.01, 0.0, 0.0);
        Contact star = CollisionSystem.FindEarliest(model, starStart, starEnd, (starEnd - starStart), 0.0, 1.0);
        Assert.Equal(ContactKind.Star, star.Kind);
        Assert.Equal(-1, star.BodyIndex);
        V2TestKit.Close(starRadius, star.Radius, 1e-18);

        // Станция движется по орбите: целимся в её положение на конце тика, чтобы относительный
        // отрезок (корабль − станция) прошёл через центр сферы.
        double stationRadius = model.StationRadius + ScaleModelV2.HullClearanceAu;
        Vector3D stationStart = model.StationPosition(0.0);
        Vector3D stationEnd = model.StationPosition(1.0);
        Vector3D dir = new Vector3D(1.0, 0.0, 0.0);
        double gap = stationRadius + 0.001;
        Vector3D stStart = stationStart + (dir * gap);
        Vector3D stEnd = stationEnd - (dir * gap);
        Contact stationContact = CollisionSystem.FindEarliest(model, stStart, stEnd, stEnd - stStart, 0.0, 1.0);
        Assert.Equal(ContactKind.Station, stationContact.Kind);
        Assert.Equal(-1, stationContact.BodyIndex);
        V2TestKit.Close(stationRadius, stationContact.Radius, 1e-18);
        Assert.InRange(stationContact.TimeOfImpact, 0.0, 1.0);
    }

    [Fact]
    public void ContactRadii_IncludeHullClearance()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 2, hasStation: true);
        // Контактные радиусы заданы в модели: R + 20 м, станция 2 км + 20 м.
        V2TestKit.Close(model.BodyRadius(0) + 0.02 / ScaleModelV2.AuKm, model.ContactRadius(0), 1e-18);
        V2TestKit.Close((2.0 + 0.02) / ScaleModelV2.AuKm, model.StationRadius + ScaleModelV2.HullClearanceAu, 1e-18);
    }
}
