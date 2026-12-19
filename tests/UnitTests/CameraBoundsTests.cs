using System;
using DarkSpace.Core.Cameras;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистой модели границ камеры (Issue #3.24): сферический отступ от стен, безопасная
/// дистанция от головы и кламп по высоте между полом и потолком. Без Godot и физики.
/// </summary>
public class CameraBoundsTests
{
    // ---------------------------------------------------------------- сфера/луч от головы

    [Fact]
    public void CastDistance_SubtractsMargin_AndNeverExceedsRequested()
    {
        Assert.Equal(3.12, CameraCollisionModel.ResolveCastDistance(3.3, 1.0, 0.18), 12);
        Assert.Equal(1.47, CameraCollisionModel.ResolveCastDistance(3.3, 0.5, 0.18), 12);
        Assert.Equal(0.0, CameraCollisionModel.ResolveCastDistance(3.3, 0.0, 0.18), 12);

        // Доля безопасного хода ограничена 0..1, мусорные значения не растягивают камеру.
        Assert.Equal(3.12, CameraCollisionModel.ResolveCastDistance(3.3, 2.0, 0.18), 12);
        Assert.Equal(0.0, CameraCollisionModel.ResolveCastDistance(3.3, double.NaN, 0.18), 12);
        Assert.Equal(0.0, CameraCollisionModel.ResolveCastDistance(double.NaN, 1.0, 0.18), 12);
        Assert.Equal(0.0, CameraCollisionModel.ResolveCastDistance(-1.0, 1.0, 0.18), 12);

        // Отрицательный зазор не прибавляет длину.
        Assert.Equal(3.3, CameraCollisionModel.ResolveCastDistance(3.3, 1.0, -1.0), 12);
    }

    [Fact]
    public void CastDistance_IsMonotonic_AndStaysInsideWall()
    {
        // Регресс #3.24: при любой доле и любом попадании камера не выходит за стену.
        const double margin = 0.18;
        for (int i = 0; i <= 100; i++)
        {
            double fraction = i / 100.0;
            double allowed = CameraCollisionModel.ResolveCastDistance(3.3, fraction, margin);
            Assert.InRange(allowed, 0.0, 3.3);
            Assert.True(allowed <= (3.3 * fraction) + 1e-12);
        }
    }

    [Fact]
    public void HitDistance_SubtractsRadiusAndMargin_AndCanReachHead()
    {
        // Стена в метре: 1.0 - 0.18 - 0.12.
        Assert.Equal(0.70, CameraCollisionModel.ResolveHitDistance(3.3, 1.0, 0.18, 0.12), 12);

        // Стена ближе радиуса+зазора: камера в голове, а не за стеной.
        Assert.Equal(0.0, CameraCollisionModel.ResolveHitDistance(3.3, 0.25, 0.18, 0.12), 12);

        // Нет попадания — желаемая дистанция; стена дальше — тоже.
        Assert.Equal(3.3, CameraCollisionModel.ResolveHitDistance(3.3, 0.0, 0.18, 0.12), 12);
        Assert.Equal(3.3, CameraCollisionModel.ResolveHitDistance(3.3, 9.0, 0.18, 0.12), 12);

        // Ограничение желаемой дистанцией и мусорные входы.
        Assert.Equal(1.0, CameraCollisionModel.ResolveHitDistance(1.0, 9.0, 0.18, 0.12), 12);
        Assert.Equal(0.0, CameraCollisionModel.ResolveHitDistance(0.0, 1.0, 0.18, 0.12), 12);
        Assert.Equal(0.0, CameraCollisionModel.ResolveHitDistance(double.NaN, 1.0, 0.18, 0.12), 12);
    }

    [Fact]
    public void HitDistance_ForAnyWall_StaysOutsideGeometry()
    {
        // Свойство безопасности: камера всегда минимум на radius+margin от стены.
        const double margin = 0.18;
        const double radius = 0.12;
        for (int i = 1; i <= 200; i++)
        {
            double hit = i * 0.05;
            double allowed = CameraCollisionModel.ResolveHitDistance(3.3, hit, margin, radius);
            Assert.InRange(allowed, 0.0, 3.3);
            Assert.True(allowed <= Math.Max(0.0, hit - margin - radius) + 1e-12);
        }
    }

    [Fact]
    public void RadiusFromNearPlane_IsAtLeastMinimum_AndScalesWithNearClip()
    {
        Assert.Equal(CameraCollisionModel.MinCameraRadiusMeters, CameraCollisionModel.RadiusFromNearPlane(0.0, 1.5), 12);
        Assert.Equal(0.075, CameraCollisionModel.RadiusFromNearPlane(0.05, 1.5), 12);
        Assert.Equal(0.10, CameraCollisionModel.RadiusFromNearPlane(0.05, 2.0), 12);
        Assert.Equal(CameraCollisionModel.MinCameraRadiusMeters, CameraCollisionModel.RadiusFromNearPlane(double.NaN, 1.5), 12);
    }

    // ---------------------------------------------------------------- границы по высоте

    [Fact]
    public void ClampHeight_KeepsCameraBetweenFloorAndCeiling()
    {
        // Обычная комната: 3.9 м потолок, зазоры 0.16/0.14.
        Assert.Equal(1.3, CameraCollisionModel.ClampHeight(1.3, 0.0, 3.9, 0.16, 0.14), 12);
        Assert.Equal(0.16, CameraCollisionModel.ClampHeight(-2.0, 0.0, 3.9, 0.16, 0.14), 12);
        Assert.Equal(3.76, CameraCollisionModel.ClampHeight(9.0, 0.0, 3.9, 0.16, 0.14), 12);

        // Верхняя палуба лифта: пол не на нуле, кламп считается от фактического пола.
        Assert.Equal(3.16, CameraCollisionModel.ClampHeight(2.0, 3.0, 6.0, 0.16, 0.14), 12);

        // Отсутствующая граница (NaN/бесконечность) не режет камеру.
        Assert.Equal(1.3, CameraCollisionModel.ClampHeight(1.3, double.NaN, 3.9, 0.16, 0.14), 12);
        Assert.Equal(1.3, CameraCollisionModel.ClampHeight(1.3, 0.0, double.PositiveInfinity, 0.16, 0.14), 12);
        Assert.Equal(0.16, CameraCollisionModel.ClampHeight(double.NaN, 0.0, double.PositiveInfinity, 0.16, 0.14), 12);
    }

    [Fact]
    public void ClampHeight_HandlesTightCabin_WithoutInvertedRange()
    {
        // Тесная кабина/ниша: зазоры пересекаются — берём середину просвета, без исключения.
        Assert.Equal(0.11, CameraCollisionModel.ClampHeight(1.0, 0.0, 0.20, 0.16, 0.14), 12);

        // Нет ни пола, ни потолка — высота не меняется (свободное пространство/космос).
        Assert.Equal(1.0, CameraCollisionModel.ClampHeight(1.0, double.NaN, double.NaN, 0.16, 0.14), 12);
        Assert.Equal(0.0, CameraCollisionModel.ClampHeight(double.NaN, double.NaN, double.NaN, 0.16, 0.14), 12);
    }

    [Fact]
    public void ClampHeight_IsStable_ForDeterministicSequence()
    {
        double height = 1.3;
        double first = 0.0;
        double second = 0.0;
        for (int run = 0; run < 2; run++)
        {
            height = 1.3;
            for (int i = 0; i < 240; i++)
            {
                double target = (i % 7 == 0) ? 5.0 : -2.0;
                height = CameraCollisionModel.ClampHeight(target, 0.0, 3.9, 0.16, 0.14);
            }

            if (run == 0)
            {
                first = height;
            }
            else
            {
                second = height;
            }
        }

        Assert.Equal(first, second, 12);
    }
}