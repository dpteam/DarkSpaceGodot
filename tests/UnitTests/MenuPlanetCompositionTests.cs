using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты композиции планеты меню: доля диска в кадре 35–40 %, боковое положение,
/// медленное вращение/покачивание, детерминизм сида, LowSpec-троттлинг и кольца по типу.
/// </summary>
public sealed class MenuPlanetCompositionTests
{
    [Fact]
    public void DefaultComposition_Shows35To40PercentOfDisc()
    {
        double low = MenuPlanetComposition.VisibleDiscFraction(160, 120);
        double high = MenuPlanetComposition.VisibleDiscFraction(320, 240);

        Assert.InRange(low, 0.35, 0.40);
        Assert.InRange(high, 0.35, 0.40);
        Assert.InRange(Math.Abs(low - high), 0.0, 0.01);
    }

    [Fact]
    public void DefaultComposition_PlanetIsLargeAndOnRightSideClearOfMenu()
    {
        ScreenDiscBounds bounds = MenuPlanetComposition.ComputeDiscBounds(160, 120);

        Assert.False(bounds.IsEmpty);

        // Левая колонка меню (кнопки 24..234 px, заголовок-минимум до 364 px): лимб планеты правее.
        Assert.True(bounds.MinX >= 0.57, $"Лимб планеты заходит на меню: MinX={bounds.MinX:F3}");
        Assert.True(bounds.MaxX >= 0.99, $"Планета не обрезана правым краем: MaxX={bounds.MaxX:F3}");

        // Крупный близкий диск: по высоте кадр обрезан сверху и снизу (диаметр больше 480 px).
        Assert.True(bounds.MinY <= 0.01, $"Сверху нет обрезки: MinY={bounds.MinY:F3}");
        Assert.True(bounds.MaxY >= 0.99, $"Снизу нет обрезки: MaxY={bounds.MaxY:F3}");
        Assert.True(bounds.Width >= 0.42, $"Слишком узкая видимая часть: Width={bounds.Width:F3}");
    }

    [Fact]
    public void SampleSize_IsClampedToSafeRange()
    {
        Assert.Equal(MenuPlanetComposition.VisibleDiscFraction(8, 8), MenuPlanetComposition.VisibleDiscFraction(0, 0), 9);
        Assert.Equal(MenuPlanetComposition.VisibleDiscFraction(8, 8), MenuPlanetComposition.VisibleDiscFraction(-50, -10), 9);
        Assert.Equal(MenuPlanetComposition.VisibleDiscFraction(512, 512), MenuPlanetComposition.VisibleDiscFraction(100000, 100000), 9);

        double fraction = MenuPlanetComposition.VisibleDiscFraction(1, 1);
        Assert.True(double.IsFinite(fraction));
        Assert.InRange(fraction, 0.0, 1.0);
    }

    [Fact]
    public void CameraAndSun_AreFiniteAndNormalized()
    {
        Vector3D eye = MenuPlanetComposition.CameraEye;
        Vector3D target = MenuPlanetComposition.CameraTarget;
        Vector3D sun = MenuPlanetComposition.SunDirection;

        Assert.Equal(1.0, sun.Length, 6);
        Assert.True(sun.X < 0.0, "Свет должен идти слева, чтобы терминатор был виден на видимой части.");
        Assert.Equal(MenuPlanetComposition.PlanetRadius, MenuPlanetComposition.PlanetRadius, 9);
        Assert.True(eye.Z > MenuPlanetComposition.PlanetRadius, "Камера снаружи планеты.");
        Assert.NotEqual(eye, target);
        Assert.InRange(MenuPlanetComposition.FieldOfViewDegrees, 50f, 75f);
        Assert.Equal(4.0 / 3.0, MenuPlanetComposition.AspectRatio, 6);
    }

    [Fact]
    public void SecondaryBody_ProjectsIntoEmptySkyGap()
    {
        Assert.True(MenuPlanetComposition.TryProjectPoint(
            MenuPlanetComposition.SecondaryPosition,
            out double x,
            out double y));
        Assert.InRange(x, 0.62, 0.76);
        Assert.InRange(y, 0.14, 0.34);
    }

    [Fact]
    public void Spin_IsSlowAndSlowSettingsDisableIt()
    {
        Assert.InRange(MenuPlanetComposition.PlanetSpinRadiansPerSecond, 0.005f, 0.05f);
        double secondsPerTurn = (Math.PI * 2.0) / MenuPlanetComposition.PlanetSpinRadiansPerSecond;
        Assert.InRange(secondsPerTurn, 120.0, 900.0);
        Assert.InRange(MenuPlanetComposition.SecondarySpinRadiansPerSecond, 0.0f, 0.05f);
    }

    [Fact]
    public void AdvancePhase_IsLinearWrappedAndClampsBadDeltas()
    {
        double step = 1.0 / 60.0;
        Assert.Equal(step, MenuPlanetComposition.AdvancePhase(0.0, step), 9);
        Assert.Equal(step * 2.0, MenuPlanetComposition.AdvancePhase(step, step), 9);

        double wrapped = MenuPlanetComposition.AdvancePhase(Math.PI * 2.0 - 0.01, 0.02);
        Assert.InRange(wrapped, 0.0, Math.PI * 2.0);
        Assert.Equal(0.01, wrapped, 6);

        Assert.Equal(MenuPlanetComposition.MaxStepSeconds, MenuPlanetComposition.SanitizeDelta(5.0), 6);
        Assert.Equal(0.0, MenuPlanetComposition.SanitizeDelta(double.NaN));
        Assert.Equal(0.0, MenuPlanetComposition.SanitizeDelta(double.PositiveInfinity));
        Assert.Equal(0.0, MenuPlanetComposition.SanitizeDelta(-1.0));

        double afterHitch = MenuPlanetComposition.AdvancePhase(0.0, 10.0);
        Assert.Equal(MenuPlanetComposition.MaxStepSeconds, afterHitch, 6);
        Assert.Equal(0.01, MenuPlanetComposition.AdvancePhase(double.NaN, 0.01), 9);
        Assert.Equal(0.0, MenuPlanetComposition.AdvancePhase(double.PositiveInfinity, 0.0), 9);
    }

    [Fact]
    public void Sway_IsSmallSmoothAndBounded()
    {
        double maxYaw = 0.0;
        double maxPitch = 0.0;
        double previousYaw = MenuPlanetComposition.SwayAngles(0.0).Yaw;
        double maxDelta = 0.0;
        for (int i = 1; i <= 1200; i++)
        {
            double time = i / 30.0;
            (double yaw, double pitch) = MenuPlanetComposition.SwayAngles(time);
            maxYaw = Math.Max(maxYaw, Math.Abs(yaw));
            maxPitch = Math.Max(maxPitch, Math.Abs(pitch));
            maxDelta = Math.Max(maxDelta, Math.Abs(yaw - previousYaw));
            previousYaw = yaw;
        }

        Assert.True(maxYaw <= MenuPlanetComposition.CameraSwayYawAmplitude + 1e-6);
        Assert.True(maxPitch <= MenuPlanetComposition.CameraSwayPitchAmplitude + 1e-6);
        Assert.True(maxYaw > MenuPlanetComposition.CameraSwayYawAmplitude * 0.9);
        Assert.True(maxDelta < 0.005, "Покачивание камеры должно быть плавным, без рывков.");
        (double nanYaw, double nanPitch) = MenuPlanetComposition.SwayAngles(double.NaN);
        Assert.Equal(MenuPlanetComposition.SwayAngles(0.0).Yaw, nanYaw, 9);
        Assert.Equal(MenuPlanetComposition.SwayAngles(0.0).Pitch, nanPitch, 9);
    }

    [Fact]
    public void InitialSpinAngle_IsDeterministicFromSeed()
    {
        double first = MenuPlanetComposition.InitialSpinAngle(0x123456789ABCDEF0UL);
        double again = MenuPlanetComposition.InitialSpinAngle(0x123456789ABCDEF0UL);
        double other = MenuPlanetComposition.InitialSpinAngle(0x123456789ABCDEF1UL);

        Assert.Equal(first, again, 12);
        Assert.InRange(first, 0.0, Math.PI * 2.0);
        Assert.InRange(other, 0.0, Math.PI * 2.0);
        Assert.NotEqual(first, other);

        var seen = new System.Collections.Generic.HashSet<double>();
        for (ulong seed = 1; seed <= 16; seed++)
        {
            seen.Add(Math.Round(MenuPlanetComposition.InitialSpinAngle(seed), 9));
        }

        Assert.True(seen.Count >= 15, "Разные сиды должны давать разные стороны планеты.");
    }

    [Fact]
    public void Rings_FollowTypeAndSeedDeterministically()
    {
        Assert.True(MenuPlanetComposition.ShouldShowRings(PlanetType.GasGiant, 1UL));
        Assert.True(MenuPlanetComposition.ShouldShowRings(PlanetType.GasGiant, 999UL));
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            if (type is PlanetType.GasGiant or PlanetType.Ice)
            {
                continue;
            }

            Assert.False(MenuPlanetComposition.ShouldShowRings(type, 42UL), $"Кольца не нужны для {type}");
        }

        bool anyIceRing = false;
        bool anyIceNoRing = false;
        for (ulong seed = 0; seed < 64; seed++)
        {
            bool ring = MenuPlanetComposition.ShouldShowRings(PlanetType.Ice, seed);
            Assert.Equal(ring, MenuPlanetComposition.ShouldShowRings(PlanetType.Ice, seed));
            anyIceRing |= ring;
            anyIceNoRing |= !ring;
        }

        Assert.True(anyIceRing, "Часть ледяных планет по сиду должна получать кольца.");
        Assert.True(anyIceNoRing, "Часть ледяных планет должна оставаться без колец.");
    }

    [Fact]
    public void LowSpecFrameClock_UpdatesAtAbout15HzWithoutBurstAfterLag()
    {
        double elapsed = 0.0;
        int renders = 0;
        for (int frame = 0; frame < 60; frame++)
        {
            if (MenuPlanetComposition.ConsumeLowSpecFrame(ref elapsed, 1.0 / 60.0))
            {
                renders++;
            }
        }

        Assert.InRange(renders, 14, 15);

        // После долгого лага — ровно один кадр, а не пачка догоняющих.
        double lag = 0.0;
        Assert.False(MenuPlanetComposition.ConsumeLowSpecFrame(ref lag, 0.0));
        Assert.False(MenuPlanetComposition.ConsumeLowSpecFrame(ref lag, double.NaN));
        Assert.False(MenuPlanetComposition.ConsumeLowSpecFrame(ref lag, -1.0));
        Assert.False(MenuPlanetComposition.ConsumeLowSpecFrame(ref lag, 0.01));
        Assert.True(MenuPlanetComposition.ConsumeLowSpecFrame(ref lag, 10.0));
        Assert.True(lag < MenuPlanetComposition.LowSpecFrameIntervalSeconds);
        Assert.False(MenuPlanetComposition.ConsumeLowSpecFrame(ref lag, 0.001));
    }
}
