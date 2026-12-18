using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты адаптера бесшовного полёта: якоря, floating origin, LOD, док/отстыковка, стриминг.</summary>
public sealed class SeamlessFlightRigTests
{
    private const double AuTolerance = 1.0e-12;
    private static readonly double PlanetRadiusAu = SeamlessUnits.KilometersToAu(6000.0);
    private static readonly double StationRadiusAu = SeamlessUnits.KilometersToAu(2.0);

    private static SeamlessFlightRig CreateRig(
        bool hasStation = true,
        int bodyCount = 2,
        double objectDistancePercent = 150,
        bool lowSpec = false)
    {
        var radii = new double[bodyCount];
        for (int i = 0; i < bodyCount; i++)
        {
            radii[i] = PlanetRadiusAu;
        }

        var settings = new WorldQualitySettings();
        settings.ObjectDistance = (int)objectDistancePercent;
        settings.ObjectDistance = Math.Clamp(settings.ObjectDistance, WorldQualitySettings.MinObjectDistance, WorldQualitySettings.MaxObjectDistance);
        SeamlessQualityBinding quality = SeamlessQualityBinding.Get(settings, lowSpec);
        return new SeamlessFlightRig(new SeamlessFlightRigOptions
        {
            StarRadiusAu = 0.01,
            StationRadiusAu = StationRadiusAu,
            HasStation = hasStation,
            StationHostBodyIndex = hasStation && bodyCount > 0 ? 0 : -1,
            BodyRadiiAu = radii,
            Quality = quality,
        });
    }

    private static Vector3D[] BodiesAt(double[] x, double[] y, double[] z)
    {
        var positions = new Vector3D[x.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = new Vector3D(x[i], y[i], z[i]);
        }

        return positions;
    }

    private static SeamlessFlightFrameInput Frame(
        double time,
        Vector3D ship,
        Vector3D[] bodies,
        Vector3D? station = null,
        bool docked = false,
        SeamlessScaleBand band = SeamlessScaleBand.System,
        Vector3D? star = null)
        => new(
            time,
            ship,
            new Vector3D(0.001, 0.0, -0.0005),
            Quaternion.Identity,
            star ?? Vector3D.Zero,
            bodies,
            station ?? new Vector3D(0.25, 0.0, 0.0),
            true,
            docked,
            band);

    [Fact]
    public void Constructor_BuildsAnchorHierarchy()
    {
        SeamlessFlightRig rig = CreateRig(bodyCount: 3);

        Assert.Equal(7, rig.Graph.AnchorCount); // корень + звезда + 3 планеты + станция + корабль
        Assert.Equal(AnchorKind.System, rig.Graph.GetAnchor(rig.Graph.SystemRootId).Kind);
        Assert.Equal(AnchorKind.Star, rig.Graph.GetAnchor(SeamlessFlightRig.StarAnchorId).Kind);
        Assert.Equal(rig.Graph.SystemRootId, rig.Graph.ParentOf(SeamlessFlightRig.StarAnchorId));
        for (int i = 0; i < 3; i++)
        {
            WorldAnchorId bodyId = SeamlessFlightRig.BodyAnchorId(i);
            Assert.Equal(AnchorKind.Planet, rig.Graph.GetAnchor(bodyId).Kind);
            Assert.Equal(SeamlessFlightRig.StarAnchorId, rig.Graph.ParentOf(bodyId));
        }

        Assert.Equal(AnchorKind.Station, rig.Graph.GetAnchor(SeamlessFlightRig.StationAnchorId).Kind);
        Assert.Equal(SeamlessFlightRig.BodyAnchorId(0), rig.Graph.ParentOf(SeamlessFlightRig.StationAnchorId));
        Assert.Equal(AnchorKind.Ship, rig.Graph.GetAnchor(SeamlessFlightRig.ShipAnchorId).Kind);
        Assert.Equal(rig.Graph.SystemRootId, rig.Graph.ParentOf(SeamlessFlightRig.ShipAnchorId));
        Assert.False(rig.HasState);
        Assert.False(rig.IsDocked);
        Assert.Throws<ArgumentOutOfRangeException>(() => SeamlessFlightRig.BodyAnchorId(-1));
    }

    [Fact]
    public void Update_SyncsAnchorsAndFocusRelativePositions()
    {
        SeamlessFlightRig rig = CreateRig();
        Vector3D ship = new(0.31, -0.12, 0.07);
        Vector3D[] bodies = BodiesAt(new[] { 0.30, 0.29 }, new[] { -0.11, -0.10 }, new[] { 0.06, 0.05 });
        Vector3D station = new(0.305, -0.118, 0.065);
        double time = 12.5;

        Assert.True(rig.Update(Frame(time, ship, bodies, station)));
        Assert.True(rig.HasState);
        Assert.False(rig.SkippedNonFinite);
        Assert.Equal(SeamlessScaleBand.System, rig.CurrentBand);
        Assert.Equal(1.0, rig.UnitsPerAu, 12);
        Assert.Equal(SeamlessFloatingOrigin.OrbitCellSizeAu, rig.CurrentCellSizeAu, 15);
        Assert.Equal(SeamlessScaleBand.System, rig.CurrentBand);

        Vector3D cellCenter = rig.OriginAu;
        Assert.True(Math.Abs(ship.X - cellCenter.X) <= (rig.CurrentCellSizeAu * 0.5) + 1e-15);
        Assert.True(Math.Abs(ship.Y - cellCenter.Y) <= (rig.CurrentCellSizeAu * 0.5) + 1e-15);
        Assert.True(Math.Abs(ship.Z - cellCenter.Z) <= (rig.CurrentCellSizeAu * 0.5) + 1e-15);
        AssertVectorClose(ship - rig.OriginAu, rig.FocusRenderAu, AuTolerance);
        AssertVectorClose(bodies[0] - rig.OriginAu, rig.AbsoluteRenderAu(bodies[0]), AuTolerance);

        for (int i = 0; i < bodies.Length; i++)
        {
            AssertVectorClose(bodies[i] - ship, rig.FocusRelativeAu(bodies[i]), AuTolerance);
            AssertVectorClose(bodies[i], rig.Graph.ResolveSystemTransform(SeamlessFlightRig.BodyAnchorId(i), time).PositionAu, AuTolerance);
        }

        AssertVectorClose(station, rig.Graph.ResolveSystemTransform(SeamlessFlightRig.StationAnchorId, time).PositionAu, AuTolerance);
        AssertVectorClose(ship, rig.Graph.ResolveSystemTransform(SeamlessFlightRig.ShipAnchorId, time).PositionAu, AuTolerance);
        AssertVectorClose(Vector3D.Zero, rig.Graph.ResolveSystemTransform(SeamlessFlightRig.StarAnchorId, time).PositionAu, AuTolerance);
        Assert.Equal(rig.Graph.SystemRootId, rig.Graph.ParentOf(SeamlessFlightRig.ShipAnchorId));
    }

    [Fact]
    public void Rebase_AcrossCells_PreservesRelativeOffsetsWithoutJumps()
    {
        SeamlessFlightRig rig = CreateRig();
        Vector3D[] bodies = BodiesAt(new[] { 4.0, -2.5 }, new[] { 0.5, 1.25 }, new[] { -3.0, 0.75 });
        Vector3D station = new(4.0, 0.5, -2.99);
        double time = 0.0;
        Vector3D ship = new(0.31, -0.12, 0.07);
        Assert.True(rig.Update(Frame(time, ship, bodies, station)));
        int rebaseBefore = rig.TotalRebaseCount;

        // Корабль уходит на 0.0012 а.е. (~12 ячеек орбитальной полосы) и возвращается обратно.
        const int steps = 240;
        Vector3D start = ship;
        for (int i = 1; i <= steps; i++)
        {
            double t = i / (double)steps;
            ship = new Vector3D(
                start.X + (0.0012 * Math.Sin(t * Math.PI)),
                start.Y + (0.0004 * t),
                start.Z - (0.0009 * t));
            time += 0.5;
            Assert.True(rig.Update(Frame(time, ship, bodies, station)));

            for (int b = 0; b < bodies.Length; b++)
            {
                Vector3D expected = bodies[b] - ship;
                Vector3D actual = rig.FocusRelativeAu(bodies[b]);
                AssertVectorClose(expected, actual, AuTolerance);
                // Позиция в абсолютном render-space тоже непрерывна относительно своего начала.
                AssertVectorClose(bodies[b] - rig.OriginAu, rig.AbsoluteRenderAu(bodies[b]), AuTolerance);
            }

            AssertVectorClose(station - ship, rig.FocusRelativeAu(station), AuTolerance);
            Assert.True(Math.Abs(rig.FocusRenderAu.X) <= (rig.CurrentCellSizeAu * 0.5) + 1e-15);
            Assert.True(Math.Abs(rig.FocusRenderAu.Y) <= (rig.CurrentCellSizeAu * 0.5) + 1e-15);
            Assert.True(Math.Abs(rig.FocusRenderAu.Z) <= (rig.CurrentCellSizeAu * 0.5) + 1e-15);
        }

        Assert.True(rig.TotalRebaseCount > rebaseBefore, "Ожидалось хотя бы одно перебазирование origin при переходе через ячейки.");
        Assert.True(rig.IsBodyVisible(0));
    }

    [Fact]
    public void BandChange_SwitchesCellSizeAndUnits()
    {
        SeamlessFlightRig rig = CreateRig();
        Vector3D[] bodies = BodiesAt(new[] { 0.30, 0.29 }, new[] { -0.11, -0.10 }, new[] { 0.06, 0.05 });
        Vector3D ship = new(0.31, -0.12, 0.07);
        Assert.True(rig.Update(Frame(1.0, ship, bodies, band: SeamlessScaleBand.System)));
        Assert.Equal(SeamlessFloatingOrigin.OrbitCellSizeAu, rig.CurrentCellSizeAu, 15);

        Assert.True(rig.Update(Frame(1.5, ship, bodies, band: SeamlessScaleBand.Planetary)));
        Assert.Equal(SeamlessScaleBand.Planetary, rig.CurrentBand);
        Assert.Equal(SeamlessFloatingOrigin.PlanetCellSizeAu, rig.CurrentCellSizeAu, 15);
        Assert.Equal(SeamlessUnits.AuKm, rig.UnitsPerAu, 6);
        Assert.True(Math.Abs(rig.FocusRenderAu.X) <= (rig.CurrentCellSizeAu * 0.5) + 1e-15);
        AssertVectorClose(bodies[0] - ship, rig.FocusRelativeAu(bodies[0]), AuTolerance);

        Assert.True(rig.Update(Frame(2.0, ship, bodies, band: SeamlessScaleBand.Local)));
        Assert.Equal(SeamlessScaleBand.Local, rig.CurrentBand);
        Assert.Equal(SeamlessFloatingOrigin.LandingCellSizeAu, rig.CurrentCellSizeAu, 15);
        Assert.Equal(SeamlessUnits.AuKm, rig.UnitsPerAu, 6);

        Assert.Equal(1.0, SeamlessFlightRig.UnitsPerAuForBand(SeamlessScaleBand.System), 12);
        Assert.Equal(SeamlessUnits.AuKm, SeamlessFlightRig.UnitsPerAuForBand(SeamlessScaleBand.Planetary), 6);
        Assert.Equal(SeamlessUnits.AuKm, SeamlessFlightRig.UnitsPerAuForBand(SeamlessScaleBand.Local), 6);
        Assert.Equal(SeamlessFloatingOrigin.OrbitCellSizeAu, SeamlessFlightRig.CellSizeAuForBand(SeamlessScaleBand.System), 15);
        Assert.Equal(SeamlessFloatingOrigin.PlanetCellSizeAu, SeamlessFlightRig.CellSizeAuForBand(SeamlessScaleBand.Planetary), 15);
        Assert.Equal(SeamlessFloatingOrigin.LandingCellSizeAu, SeamlessFlightRig.CellSizeAuForBand(SeamlessScaleBand.Local), 15);
    }

    [Fact]
    public void DockAndUndock_RebindShipUnderStation_PreservingTransform()
    {
        SeamlessFlightRig rig = CreateRig();
        Vector3D[] bodies = BodiesAt(new[] { 0.30, 0.29 }, new[] { -0.11, -0.10 }, new[] { 0.06, 0.05 });
        Vector3D ship = new(0.3075, -0.1175, 0.0612);
        Vector3D station = new(0.305, -0.118, 0.065);
        Quaternion orientation = Quaternion.FromAxisAngle(new Vector3D(0.0, 0.0, 1.0), 0.35);
        double time = 5.0;

        var dockedFrame = new SeamlessFlightFrameInput(
            time, ship, new Vector3D(0.001, 0.0, 0.0), orientation, Vector3D.Zero, bodies, station, true, true, SeamlessScaleBand.Planetary);
        Assert.True(rig.Update(dockedFrame));
        Assert.True(rig.IsDocked);
        Assert.Equal(AnchorKind.DockedShip, rig.Graph.GetAnchor(SeamlessFlightRig.ShipAnchorId).Kind);
        Assert.Equal(SeamlessFlightRig.StationAnchorId, rig.Graph.ParentOf(SeamlessFlightRig.ShipAnchorId));
        WorldTransform resolved = rig.Graph.ResolveSystemTransform(SeamlessFlightRig.ShipAnchorId, time);
        AssertVectorClose(ship, resolved.PositionAu, AuTolerance);
        AssertVectorClose(ship - station, rig.Graph.ResolveLocalTransform(SeamlessFlightRig.ShipAnchorId, SeamlessFlightRig.StationAnchorId, time).PositionAu, AuTolerance);

        // В доке корабль следует за станцией (локальный трансформ пересчитывается из симуляции).
        Vector3D ship2 = ship + new Vector3D(0.0001, 0.0, 0.00005);
        Vector3D station2 = station + new Vector3D(0.0001, 0.0, 0.00005);
        Assert.True(rig.Update(new SeamlessFlightFrameInput(
            time + 1.0, ship2, Vector3D.Zero, orientation, Vector3D.Zero, bodies, station2, true, true, SeamlessScaleBand.Planetary)));
        AssertVectorClose(ship2, rig.Graph.ResolveSystemTransform(SeamlessFlightRig.ShipAnchorId, time + 1.0).PositionAu, AuTolerance);
        Assert.True(rig.IsDocked);

        // Отстыковка: снова свободный Ship под корнем, позиция сохраняется, затем ведётся по симуляции.
        Vector3D ship3 = ship2 + new Vector3D(0.0002, 0.0001, 0.0);
        Assert.True(rig.Update(new SeamlessFlightFrameInput(
            time + 2.0, ship3, new Vector3D(0.01, 0.0, 0.0), orientation, Vector3D.Zero, bodies, station2, true, false, SeamlessScaleBand.Planetary)));
        Assert.False(rig.IsDocked);
        Assert.Equal(AnchorKind.Ship, rig.Graph.GetAnchor(SeamlessFlightRig.ShipAnchorId).Kind);
        Assert.Equal(rig.Graph.SystemRootId, rig.Graph.ParentOf(SeamlessFlightRig.ShipAnchorId));
        AssertVectorClose(ship3, rig.Graph.ResolveSystemTransform(SeamlessFlightRig.ShipAnchorId, time + 2.0).PositionAu, AuTolerance);
        Assert.True(rig.Graph.GetAnchor(SeamlessFlightRig.ShipAnchorId).HasExternalState);
        Assert.Equal(rig.Graph.SystemRootId, rig.Graph.ParentOf(SeamlessFlightRig.ShipAnchorId));
    }

    [Fact]
    public void DockWithoutStation_KeepsFreeShip()
    {
        SeamlessFlightRig rig = CreateRig(hasStation: false);
        Vector3D[] bodies = BodiesAt(new[] { 0.30, 0.29 }, new[] { -0.11, -0.10 }, new[] { 0.06, 0.05 });
        Assert.True(rig.Update(Frame(1.0, new Vector3D(0.31, -0.12, 0.07), bodies, docked: true)));

        Assert.False(rig.IsDocked);
        Assert.False(rig.Graph.Contains(SeamlessFlightRig.StationAnchorId));
        Assert.False(rig.IsStationVisible);
        Assert.Equal(AnchorKind.Ship, rig.Graph.GetAnchor(SeamlessFlightRig.ShipAnchorId).Kind);
    }

    [Fact]
    public void Lod_IsContinuousByDistance_AndCullsByObjectDistanceSetting()
    {
        SeamlessFlightRig rig = CreateRig(objectDistancePercent: 150);
        Vector3D nearShip = new(0.30, 0.0, 0.0);
        Vector3D[] nearBodies = BodiesAt(new[] { 0.3005, 0.20 }, new[] { 0.0, 0.0 }, new[] { 0.0, 0.0 });
        Assert.True(rig.Update(Frame(1.0, nearShip, nearBodies, new Vector3D(0.295, 0.0, 0.0))));
        SeamlessLodDecision nearDecision = rig.BodyLod(0);
        SeamlessLodDecision farDecision = rig.BodyLod(1);
        Assert.True(nearDecision.Visible);
        Assert.True(nearDecision.Detail > farDecision.Detail);
        Assert.True(nearDecision.BandIndex <= farDecision.BandIndex);
        Assert.InRange(nearDecision.Detail, 0.0, 1.0);
        Assert.InRange(nearDecision.BandBlend, 0.0, 1.0);
        Assert.True(rig.IsBodyVisible(0));
        Assert.True(rig.IsBodyVisible(1));
        Assert.Equal(150.0, rig.ObjectCullDistanceAu, 9);
        Assert.True(rig.StarLod.Visible);
        Assert.True(rig.ShipLod.Visible);
        Assert.True(rig.IsStationVisible);

        // Пользователь снизил дальность объектов: далёкая планета (40 а.е.) отсекается, близкая остаётся.
        SeamlessFlightRig shortRange = CreateRig(objectDistancePercent: 25);
        Vector3D[] wideBodies = BodiesAt(new[] { 0.3005, 40.0 }, new[] { 0.0, 0.0 }, new[] { 0.0, 0.0 });
        Vector3D farStation = new(40.0, 0.0, 0.0);
        Assert.True(shortRange.Update(Frame(1.0, nearShip, wideBodies, farStation)));
        Assert.Equal(25.0, shortRange.ObjectCullDistanceAu, 9);
        Assert.True(shortRange.IsBodyVisible(0));
        Assert.False(shortRange.IsBodyVisible(1));
        Assert.False(shortRange.IsStationVisible);

        // LowSpec не ухудшает дальность: даже с 35% из настроек отсечение не ближе 100 а.е.
        SeamlessFlightRig lowSpec = CreateRig(objectDistancePercent: 35, lowSpec: true);
        Assert.True(lowSpec.Update(Frame(1.0, nearShip, wideBodies, farStation)));
        Assert.Equal(100.0, lowSpec.ObjectCullDistanceAu, 9);
        Assert.True(lowSpec.IsBodyVisible(1));
    }

    [Fact]
    public void LowSpec_DoesNotHideBodiesVisibleAtDefaultQuality()
    {
        SeamlessFlightRig normal = CreateRig(bodyCount: 3, objectDistancePercent: 150, lowSpec: false);
        SeamlessFlightRig lowSpec = CreateRig(bodyCount: 3, objectDistancePercent: 35, lowSpec: true);
        Vector3D ship = new(0.30, 0.0, 0.0);
        Vector3D[] bodies = BodiesAt(new[] { 0.3005, 5.0, 39.0 }, new[] { 0.0, 0.0, 0.0 }, new[] { 0.0, 0.0, 0.0 });
        Vector3D station = new(0.295, 0.0, 0.0);

        Assert.True(normal.Update(Frame(1.0, ship, bodies, station)));
        Assert.True(lowSpec.Update(Frame(1.0, ship, bodies, station)));
        for (int i = 0; i < bodies.Length; i++)
        {
            Assert.True(normal.IsBodyVisible(i), $"Обычное качество: тело {i} должно быть видно.");
            Assert.True(lowSpec.IsBodyVisible(i), $"LowSpec: тело {i} не должно пропадать (как и раньше).");
            Assert.True(lowSpec.BodyLod(i).Detail > 0.0);
        }

        Assert.True(normal.IsStationVisible);
        Assert.True(lowSpec.IsStationVisible);
        Assert.True(lowSpec.ObjectCullDistanceAu >= 100.0);
        Assert.Equal(normal.UnitsPerAu, lowSpec.UnitsPerAu);
    }

    [Fact]
    public void NonFiniteInput_IsSkippedAndKeepsPreviousState()
    {
        SeamlessFlightRig rig = CreateRig();
        Vector3D[] bodies = BodiesAt(new[] { 0.30, 0.29 }, new[] { -0.11, -0.10 }, new[] { 0.06, 0.05 });
        Vector3D ship = new(0.31, -0.12, 0.07);
        Assert.True(rig.Update(Frame(1.0, ship, bodies)));
        Vector3D focusBefore = rig.FocusRenderAu;
        SeamlessLodDecision lodBefore = rig.BodyLod(0);

        Assert.False(rig.Update(Frame(2.0, new Vector3D(double.NaN, 0.0, 0.0), bodies)));
        Assert.True(rig.SkippedNonFinite);
        Assert.Equal(focusBefore, rig.FocusRenderAu);
        Assert.Equal(lodBefore, rig.BodyLod(0));
        Assert.True(rig.HasState);

        Vector3D[] badBodies = BodiesAt(new[] { 0.30, double.PositiveInfinity }, new[] { -0.11, 0.0 }, new[] { 0.06, 0.0 });
        Assert.False(rig.Update(Frame(3.0, ship, badBodies)));
        Assert.True(rig.SkippedNonFinite);
        Assert.Equal(focusBefore, rig.FocusRenderAu);

        Assert.True(rig.Update(Frame(4.0, ship, bodies)));
        Assert.False(rig.SkippedNonFinite);
    }

    [Fact]
    public void Update_UnknownScaleBand_ThrowsTypedExceptionAndKeepsState()
    {
        // Регресс: (SeamlessScaleBand)7 раньше падал IndexOutOfRangeException внутри Update,
        // потому что полоса индексировала массив полос без проверки диапазона.
        SeamlessFlightRig rig = CreateRig();
        Vector3D[] bodies = BodiesAt(new[] { 0.30, 0.29 }, new[] { -0.11, -0.10 }, new[] { 0.06, 0.05 });
        Vector3D ship = new(0.31, -0.12, 0.07);
        Assert.True(rig.Update(Frame(1.0, ship, bodies)));
        Vector3D focusBefore = rig.FocusRenderAu;
        SeamlessScaleBand bandBefore = rig.CurrentBand;
        int rebasesBefore = rig.RebaseCount;

        Assert.Throws<ArgumentOutOfRangeException>(
            () => rig.Update(Frame(2.0, ship, bodies, band: (SeamlessScaleBand)7)));

        Assert.Equal(focusBefore, rig.FocusRenderAu);
        Assert.Equal(bandBefore, rig.CurrentBand);
        Assert.Equal(rebasesBefore, rig.RebaseCount);
    }

    [Fact]
    public void Planner_RunsWithinBudgetAndTracksResidents()
    {
        SeamlessFlightRig rig = CreateRig(bodyCount: 3);
        Vector3D[] bodies = BodiesAt(new[] { 0.30, 0.29, 0.28 }, new[] { -0.11, -0.10, -0.09 }, new[] { 0.06, 0.05, 0.04 });
        Vector3D ship = new(0.31, -0.12, 0.07);
        Vector3D station = new(0.305, -0.118, 0.065);

        for (int i = 0; i < 20; i++)
        {
            Assert.True(rig.Update(Frame(i * 0.1, ship, bodies, station)));
        }

        Assert.NotNull(rig.LastPlan);
        SeamlessFramePlan plan = rig.LastPlan!;
        Assert.True(rig.PlannerFrameIndex >= 1);
        Assert.True(rig.PlannerFrameIndex < 20, "Планировщик должен вызываться по интервалу, а не каждый кадр.");
        Assert.True(plan.UsedObjects <= plan.Budget.MaxObjectsPerFrame);
        Assert.True(plan.UsedChunks <= plan.Budget.MaxChunksPerFrame);
        Assert.True(plan.UsedTriangles <= plan.Budget.MaxTrianglesPerFrame);
        Assert.True(plan.UsedMemoryBytes <= plan.Budget.MaxMemoryBytesPerFrame);
        Assert.True(rig.PlannerResidentCount > 0);
        Assert.True(rig.PlannerPendingCount >= 0);
        Assert.Equal(plan.Budget, rig.Quality.Budget);
        Assert.Contains(plan.ToUpdate, update => update.AnchorId == SeamlessFlightRig.ShipAnchorId);
    }

    [Fact]
    public void FixedStep_IsDeterministicAcrossTwoRigs()
    {
        SeamlessFlightRig first = CreateRig();
        SeamlessFlightRig second = CreateRig();
        Vector3D[] bodies = BodiesAt(new[] { 0.3005, 0.29 }, new[] { -0.11, -0.10 }, new[] { 0.06, 0.05 });
        Vector3D station = new(0.305, -0.118, 0.065);

        for (int i = 0; i < 60; i++)
        {
            double t = i * 0.25;
            Vector3D ship = new(0.31 + (t * 0.00001), -0.12, 0.07);
            Assert.True(first.Update(Frame(t, ship, bodies, station, band: SeamlessScaleBand.Planetary)));
            Assert.True(second.Update(Frame(t, ship, bodies, station, band: SeamlessScaleBand.Planetary)));
            Assert.Equal(first.OriginAu, second.OriginAu);
            Assert.Equal(first.FocusRenderAu, second.FocusRenderAu);
            Assert.Equal(first.BodyLod(0), second.BodyLod(0));
            Assert.Equal(first.BodyLod(1), second.BodyLod(1));
            Assert.Equal(first.IsBodyVisible(0), second.IsBodyVisible(0));
        }

        Assert.Equal(first.TotalRebaseCount, second.TotalRebaseCount);
        Assert.Equal(first.PlannerFrameIndex, second.PlannerFrameIndex);
    }

    private static void AssertVectorClose(Vector3D expected, Vector3D actual, double tolerance)
    {
        double dx = Math.Abs(expected.X - actual.X);
        double dy = Math.Abs(expected.Y - actual.Y);
        double dz = Math.Abs(expected.Z - actual.Z);
        Assert.True(
            dx <= tolerance && dy <= tolerance && dz <= tolerance,
            $"Ожидалось {expected}, получено {actual} (Δ=({dx:E2},{dy:E2},{dz:E2}), допуск {tolerance:E1}).");
    }
}
