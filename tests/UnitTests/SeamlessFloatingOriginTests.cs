using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты floating origin: ячейки, перебазирование без дрейфа, точность double/float.</summary>
public sealed class SeamlessFloatingOriginTests
{
    [Fact]
    public void CellOf_FloorAndCellCenter_HandlesNegativeCoordinates()
    {
        var origin = new SeamlessFloatingOrigin(1.0);
        Assert.Equal((-1L, 0L, 0L), origin.CellOf(new Vector3D(-0.1, 0.0, 0.0)));
        Assert.Equal((0L, 0L, 0L), origin.CellOf(new Vector3D(0.0, 0.0, 0.0)));
        Assert.Equal((0L, 0L, 0L), origin.CellOf(new Vector3D(0.999, 0.0, 0.0)));
        Assert.Equal((1L, -2L, 3L), origin.CellOf(new Vector3D(1.0, -1.5, 3.2)));
        Assert.Equal(new Vector3D(-0.5, -1.5, 0.5), origin.CellCenterAu(-1, -2, 0));
        Assert.Equal((-1L, -1L, 1L), origin.CellOf(new Vector3D(-1.0, -1.0, 1.0)));

        var around = SeamlessFloatingOrigin.AroundCell(new Vector3D(40.31, -12.72, 5.93), 1.0e-4);
        Assert.Equal(around.CellOf(new Vector3D(40.31, -12.72, 5.93)), around.OriginCell);
        Assert.Equal(around.CellCenterAu(around.OriginCell.X, around.OriginCell.Y, around.OriginCell.Z), around.OriginAu);

        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessFloatingOrigin(0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessFloatingOrigin(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => origin.CellOf(new Vector3D(double.NaN, 0, 0)));
    }

    [Fact]
    public void RebaseForCamera_PreservesRelativeOffsets_WithoutDriftOrJump()
    {
        Vector3D camera = new(40.3, -12.7, 5.9);
        Vector3D objectA = camera + new Vector3D(0.001, -0.0005, 0.00025);
        Vector3D objectB = camera + new Vector3D(0.0, 0.0, 0.0) + (new Vector3D(0.6, 0.8, 0.0).Normalized() * SeamlessUnits.MetersToAu(250.0));
        SeamlessFloatingOrigin origin = SeamlessFloatingOrigin.AroundCell(camera, SeamlessFloatingOrigin.OrbitCellSizeAu);

        Vector3D oldOrigin = origin.OriginAu;
        Vector3D aRenderBefore = origin.SystemToRender(objectA);
        Vector3D bRenderBefore = origin.SystemToRender(objectB);

        Vector3D newCamera = camera + new Vector3D(0.0173, -0.0041, 0.0092);
        Assert.True(origin.TryRebaseForCamera(newCamera, out OriginShift shift));
        Assert.Equal(1, origin.RebaseCount);
        Assert.Equal(origin.OriginAu, shift.ToOriginAu);
        Assert.Equal(origin.OriginAu, origin.LastShift.ToOriginAu);
        Assert.True(shift.DeltaAu.Length > 0.0);

        Vector3D aRenderAfterShift = shift.ApplyToRenderPosition(aRenderBefore);
        Vector3D bRenderAfterShift = shift.ApplyToRenderPosition(bRenderBefore);
        Vector3D cameraRenderAfterShift = shift.ApplyToRenderPosition(newCamera - oldOrigin);
        Vector3D aRenderAfter = origin.SystemToRender(objectA);
        Vector3D bRenderAfter = origin.SystemToRender(objectB);
        Vector3D cameraRenderAfter = origin.SystemToRender(newCamera);

        AssertVectorEqual(aRenderAfter, aRenderAfterShift, 2e-14);
        AssertVectorEqual(bRenderAfter, bRenderAfterShift, 2e-14);
        AssertVectorEqual(cameraRenderAfter, cameraRenderAfterShift, 2e-14);
        AssertVectorEqual(shift.SystemToNewRenderPosition(objectA), aRenderAfter, 2e-14);

        // Расстояния между объектами и камерой сохраняются без дрейфа (double на 40 а.е., ~1 мм квант).
        double relativeErrorMeters = Math.Abs((aRenderAfter - bRenderAfter).Length - (objectA - objectB).Length)
            * SeamlessUnits.MetersPerAu;
        Assert.True(relativeErrorMeters < 5.0e-3, $"Дрейф относительного расстояния: {relativeErrorMeters:E3} м.");
        double cameraSeparationErrorMeters = Math.Abs(
            (aRenderAfter - cameraRenderAfter).Length - (objectA - newCamera).Length) * SeamlessUnits.MetersPerAu;
        Assert.True(cameraSeparationErrorMeters < 5.0e-3, $"Ошибка смещения от камеры: {cameraSeparationErrorMeters:E3} м.");
        AssertVectorEqual(objectA - objectB, aRenderAfter - bRenderAfter, 2e-14);

        // Возврат render-space в систему без накопления ошибки.
        AssertVectorEqual(objectA, origin.RenderToSystem(aRenderAfter), 2e-14);
        AssertVectorEqual(objectB, origin.RenderToSystem(bRenderAfter), 2e-14);
    }

    [Fact]
    public void Rebase_IsContinuousAcrossCellBoundary_AndIdempotentInSameCell()
    {
        const double cell = 1.0e-4;
        var origin = new SeamlessFloatingOrigin(cell);
        Vector3D objectSystem = new(39.5, -7.25, 3.125);

        // Камера у самой границы ячейки.
        (long cx, long cy, long cz) = origin.CellOf(new Vector3D(10.0, 4.0, -2.0));
        Vector3D boundary = origin.CellCenterAu(cx, cy, cz) + new Vector3D((cell * 0.5) - (cell * 1e-6), 0, 0);
        origin = SeamlessFloatingOrigin.AroundCell(boundary, cell);

        Vector3D oldOrigin = origin.OriginAu;
        Vector3D objectBefore = origin.SystemToRender(objectSystem);

        // Внутри той же ячейки перебазирования нет.
        Assert.False(origin.TryRebaseForCamera(boundary, out OriginShift zeroShift));
        Assert.Equal(Vector3D.Zero, zeroShift.DeltaAu);
        Assert.Equal(0, origin.RebaseCount);
        Assert.Null(origin.RebaseForCamera(boundary));

        Vector3D crossed = boundary + new Vector3D(cell * 2e-6, 0, 0);
        Assert.True(origin.TryRebaseForCamera(crossed, out OriginShift shift));
        Assert.Equal(1, origin.RebaseCount);
        Vector3D cameraAfter = origin.SystemToRender(crossed);
        Vector3D objectAfter = origin.SystemToRender(objectSystem);
        Vector3D cameraAfterShift = shift.ApplyToRenderPosition(crossed - oldOrigin);
        Vector3D objectAfterShift = shift.ApplyToRenderPosition(objectBefore);
        AssertVectorEqual(cameraAfter, cameraAfterShift, 2e-14);
        AssertVectorEqual(objectAfter, objectAfterShift, 2e-14);
        AssertVectorEqual(objectAfter - cameraAfter, objectAfterShift - cameraAfterShift, 2e-14);
        Assert.True(cameraAfter.Length < cell * 0.5);

        // Повторное перебазирование в то же начало — нулевой сдвиг, счётчик не растёт.
        OriginShift same = origin.RebaseTo(origin.OriginAu);
        Assert.Equal(Vector3D.Zero, same.DeltaAu);
        Assert.Equal(1, origin.RebaseCount);
        Assert.Equal(Vector3D.Zero, origin.LastShift.DeltaAu);
    }

    [Fact]
    public void Precision_DoubleSurvivesLargeDistances_AndFloatNeedsRebase()
    {
        Vector3D direction = new Vector3D(0.6, 0.8, 0.0).Normalized();
        double oneMeterAu = SeamlessUnits.MetersToAu(1.0);

        foreach (double distanceAu in new[] { 0.3, 10.0, 40.7 })
        {
            Vector3D basePosition = new Vector3D(distanceAu, -distanceAu * 0.75, distanceAu * 0.25);
            Vector3D shifted = basePosition + (direction * oneMeterAu);
            double measuredMeters = (shifted - basePosition).Length * SeamlessUnits.MetersPerAu;
            Assert.InRange(measuredMeters, 1.0 - 5.0e-3, 1.0 + 5.0e-3);

            // Без floating origin float на 40 а.е. теряет километры.
            double naiveFloatErrorMeters = RenderVector3F.FromAu(shifted).MaxErrorAu(shifted) * SeamlessUnits.MetersPerAu;
            if (distanceAu >= 40.0)
            {
                Assert.True(naiveFloatErrorMeters > 10_000.0, $"Ожидалась большая ошибка float, получено {naiveFloatErrorMeters} м.");
            }

            // С малой ячейкой интерьера float точен до долей миллиметра.
            var origin = new SeamlessFloatingOrigin(SeamlessFloatingOrigin.InteriorCellSizeAu);
            origin.RebaseToCellCenter(basePosition);
            Vector3D exactRender = origin.SystemToRender(shifted);
            double floatErrorMeters = origin.SystemToRenderFloat(shifted).MaxErrorAu(exactRender) * SeamlessUnits.MetersPerAu;
            Assert.True(floatErrorMeters < 1.0e-4, $"Ошибка float после rebase: {floatErrorMeters:E3} м на {distanceAu} а.е.");

            // Точность double-разности после rebase сохраняет метровое смещение.
            Vector3D baseRender = origin.SystemToRender(basePosition);
            double postRebaseMeters = (exactRender - baseRender).Length * SeamlessUnits.MetersPerAu;
            Assert.InRange(postRebaseMeters, 1.0 - 5.0e-3, 1.0 + 5.0e-3);
        }
    }

    [Fact]
    public void Transforms_RoundTripBetweenSystemAndRenderSpace()
    {
        var origin = new SeamlessFloatingOrigin(SeamlessFloatingOrigin.PlanetCellSizeAu);
        origin.RebaseTo(new Vector3D(-12.0, 33.5, 0.25));
        Quaternion orientation = Quaternion.FromAxisAngle(new Vector3D(1, 2, 3), 1.1);
        WorldTransform system = new(new Vector3D(-11.999, 33.501, 0.249), orientation);

        WorldTransform render = origin.SystemToRenderTransform(system);
        AssertVectorEqual(system.PositionAu - origin.OriginAu, render.PositionAu, 1e-15);
        Assert.Equal(orientation.Normalized(), render.Orientation);
        WorldTransform back = origin.RenderToSystemTransform(render);
        AssertVectorEqual(system.PositionAu, back.PositionAu, 1e-15);
        Assert.Equal(orientation.Normalized(), back.Orientation);

        OriginShift shift = origin.RebaseTo(new Vector3D(-10.0, 30.0, 1.0));
        WorldTransform shiftedRender = shift.ApplyToRenderTransform(render);
        WorldTransform expectedRender = origin.SystemToRenderTransform(system);
        AssertVectorEqual(expectedRender.PositionAu, shiftedRender.PositionAu, 1e-15);
        Assert.Equal(orientation.Normalized(), shiftedRender.Orientation);
    }

    private static void AssertVectorEqual(Vector3D expected, Vector3D actual, double tolerance)
    {
        double error = (expected - actual).Length;
        Assert.True(error <= tolerance, $"Ошибка вектора {error:E3} > {tolerance:E3}: ожидалось {expected}, получено {actual}.");
    }
}
