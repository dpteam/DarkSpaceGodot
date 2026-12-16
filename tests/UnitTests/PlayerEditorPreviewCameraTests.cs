using System;
using DarkSpace.Core.PlayerEditor;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты чистой орбитальной камеры 3D-превью редактора пилота: дефолтный ракурс,
/// нормализация yaw, клампы pitch/дистанции, зум, авто-вращение, сглаживание и устойчивость к NaN/∞.
/// </summary>
public sealed class PlayerEditorPreviewCameraTests
{
    [Fact]
    public void Defaults_AreNiceThreeQuarterFrontView_WithinLimits()
    {
        var camera = new PilotPreviewCamera();

        Assert.Equal(PilotPreviewCamera.DefaultYaw, camera.Yaw);
        Assert.Equal(PilotPreviewCamera.DefaultPitch, camera.Pitch);
        Assert.Equal(PilotPreviewCamera.DefaultDistance, camera.Distance);
        Assert.Equal(camera.TargetYaw, camera.Yaw);
        Assert.Equal(camera.TargetPitch, camera.Pitch);
        Assert.Equal(camera.TargetDistance, camera.Distance);
        Assert.True(camera.AutoRotate);
        Assert.True(PilotPreviewCamera.DefaultAutoRotate);
        Assert.InRange(camera.Yaw, -MathF.PI, MathF.PI);
        Assert.InRange(camera.Pitch, PilotPreviewCamera.MinPitch, PilotPreviewCamera.MaxPitch);
        Assert.InRange(camera.Distance, PilotPreviewCamera.MinDistance, PilotPreviewCamera.MaxDistance);
        Assert.InRange(PilotPreviewCamera.DefaultYaw, 0.3f, 1.1f);
        Assert.True(PilotPreviewCamera.DefaultDistance > 0.0f);
    }

    [Fact]
    public void OrbitOffset_MatchesSphericalCoordinates_AndShowsFrontAtZeroYaw()
    {
        var camera = new PilotPreviewCamera();
        camera.SetAutoRotate(false);
        camera.Reset();
        camera.OrbitBy(-PilotPreviewCamera.DefaultYaw, -PilotPreviewCamera.DefaultPitch);
        camera.SnapToTarget();
        Assert.Equal(0.0f, camera.Yaw, 0.0005f);
        Assert.Equal(0.0f, camera.Pitch, 0.0005f);

        (float fx, float fy, float fz) = camera.OrbitOffset();
        Assert.Equal(0.0f, fx, 0.001f);
        Assert.Equal(0.0f, fy, 0.001f);
        Assert.Equal(camera.Distance, fz, 0.001f);

        camera.OrbitBy(MathF.PI * 0.5f, 0.0f);
        camera.SnapToTarget();
        (float rx, float ry, float rz) = camera.OrbitOffset();
        Assert.Equal(camera.Distance, rx, 0.001f);
        Assert.Equal(0.0f, rz, 0.001f);
        Assert.Equal(0.0f, ry, 0.001f);

        camera.OrbitBy(-(MathF.PI * 0.5f), 0.5f);
        camera.SnapToTarget();
        (float px, float py, float pz) = camera.OrbitOffset();
        Assert.True(py > 0.0f);
        Assert.Equal(0.5f, MathF.Asin(py / camera.Distance), 0.001f);
        Assert.Equal(0.0f, px, 0.001f);
        Assert.True(pz > 0.0f);
    }

    [Fact]
    public void Reset_RestoresAnglesAndDistance_WithoutTouchingAutoRotate()
    {
        var camera = new PilotPreviewCamera();
        camera.SetAutoRotate(false);
        camera.OrbitBy(1.2f, -0.4f);
        camera.ZoomBy(4.0f);
        camera.Advance(0.2f);
        camera.SetAutoRotate(true);
        camera.SetAutoRotate(false);

        camera.Reset();

        Assert.Equal(PilotPreviewCamera.DefaultYaw, camera.Yaw);
        Assert.Equal(PilotPreviewCamera.DefaultPitch, camera.Pitch);
        Assert.Equal(PilotPreviewCamera.DefaultDistance, camera.Distance);
        Assert.Equal(camera.Yaw, camera.TargetYaw);
        Assert.Equal(camera.Pitch, camera.TargetPitch);
        Assert.Equal(camera.Distance, camera.TargetDistance);
        Assert.False(camera.AutoRotate);
    }

    [Theory]
    [InlineData(0.0f, 0.0f)]
    [InlineData(MathF.PI, -MathF.PI)]
    [InlineData(MathF.Tau, 0.0f)]
    [InlineData(-MathF.Tau, 0.0f)]
    [InlineData(3.5f, 3.5f - MathF.Tau)]
    [InlineData(-3.5f, -3.5f + MathF.Tau)]
    [InlineData(100.0f, 100.0f - (16.0f * MathF.Tau))]
    public void NormalizeAngle_WrapsIntoHalfOpenRange(float input, float expected)
    {
        float normalized = PilotPreviewCamera.NormalizeAngle(input);
        Assert.InRange(normalized, -MathF.PI, MathF.PI - 0.00001f);
        Assert.Equal(expected, normalized, 0.0005f);
        Assert.Equal(normalized, PilotPreviewCamera.NormalizeAngle(normalized), 0.00001f);
    }

    [Fact]
    public void NormalizeAngle_NonFinite_ReturnsZero_AndWrapDeltaTakesShortestPath()
    {
        Assert.Equal(0.0f, PilotPreviewCamera.NormalizeAngle(float.NaN));
        Assert.Equal(0.0f, PilotPreviewCamera.NormalizeAngle(float.PositiveInfinity));
        Assert.Equal(0.0f, PilotPreviewCamera.NormalizeAngle(float.NegativeInfinity));

        float shortest = PilotPreviewCamera.WrapAngleDelta((MathF.Tau) - 0.1f);
        Assert.Equal(-0.1f, shortest, 0.0005f);
        Assert.Equal(0.1f, PilotPreviewCamera.WrapAngleDelta(-((MathF.Tau) - 0.1f)), 0.0005f);
    }

    [Fact]
    public void Orbit_PitchIsClamped_AndYawIsNormalized()
    {
        var camera = new PilotPreviewCamera();
        camera.OrbitBy(0.0f, 99.0f);
        Assert.Equal(PilotPreviewCamera.MaxPitch, camera.TargetPitch);
        camera.OrbitBy(0.0f, -99.0f);
        Assert.Equal(PilotPreviewCamera.MinPitch, camera.TargetPitch);
        camera.Advance(0.25f, suspendAutoRotate: true);
        for (int i = 0; i < 20; i++)
        {
            camera.Advance(0.05f, suspendAutoRotate: true);
        }

        Assert.InRange(camera.Pitch, PilotPreviewCamera.MinPitch, PilotPreviewCamera.MaxPitch);
        Assert.Equal(PilotPreviewCamera.MinPitch, camera.Pitch, 0.001f);

        for (int i = 0; i < 100; i++)
        {
            camera.OrbitBy(0.9f, 0.0f);
            Assert.InRange(camera.TargetYaw, -MathF.PI, MathF.PI);
            Assert.True(float.IsFinite(camera.TargetYaw));
        }

        camera.Advance(0.1f, suspendAutoRotate: true);
        Assert.InRange(camera.Yaw, -MathF.PI, MathF.PI);
    }

    [Fact]
    public void Zoom_IsMultiplicativeAndClamped_BothDirections()
    {
        var camera = new PilotPreviewCamera();
        camera.SetAutoRotate(false);
        float start = camera.TargetDistance;

        camera.ZoomBy(1.0f);
        Assert.Equal(start * PilotPreviewCamera.ZoomStepFactor, camera.TargetDistance, 0.0001f);
        camera.ZoomBy(-1.0f);
        Assert.Equal(start, camera.TargetDistance, 0.0001f);

        camera.ZoomBy(100.0f);
        Assert.Equal(PilotPreviewCamera.MinDistance, camera.TargetDistance);
        camera.ZoomBy(-100.0f);
        Assert.Equal(PilotPreviewCamera.MaxDistance, camera.TargetDistance);

        for (int i = 0; i < 30; i++)
        {
            camera.Advance(0.05f, suspendAutoRotate: true);
        }

        Assert.Equal(PilotPreviewCamera.MaxDistance, camera.Distance, 0.001f);
        camera.ZoomBy(1.0f);
        for (int i = 0; i < 60; i++)
        {
            camera.Advance(0.05f, suspendAutoRotate: true);
        }

        Assert.True(camera.Distance < PilotPreviewCamera.MaxDistance);
        Assert.InRange(camera.Distance, PilotPreviewCamera.MinDistance, PilotPreviewCamera.MaxDistance);

        Assert.Equal(PilotPreviewCamera.MinDistance, PilotPreviewCamera.ClampDistance(-5.0f));
        Assert.Equal(PilotPreviewCamera.MaxDistance, PilotPreviewCamera.ClampDistance(99.0f));
        Assert.Equal(PilotPreviewCamera.DefaultPitch, PilotPreviewCamera.ClampPitch(float.NaN));
        Assert.Equal(PilotPreviewCamera.DefaultDistance, PilotPreviewCamera.ClampDistance(float.NaN));
    }

    [Fact]
    public void AutoRotate_IsSlowDeterministic_AndCanBeToggledOrSuspended()
    {
        var first = new PilotPreviewCamera();
        var second = new PilotPreviewCamera();
        first.Advance(0.1f);
        second.Advance(0.1f);
        Assert.Equal(first.TargetYaw, second.TargetYaw, 0.00001f);
        Assert.Equal(first.Yaw, second.Yaw, 0.00001f);
        Assert.NotEqual(PilotPreviewCamera.DefaultYaw, first.Yaw, 0.0001f);
        Assert.True(first.Yaw > PilotPreviewCamera.DefaultYaw);

        float beforeTarget = first.TargetYaw;
        float beforeYaw = first.Yaw;
        first.Advance(0.1f, suspendAutoRotate: true);
        Assert.Equal(beforeTarget, first.TargetYaw);
        Assert.NotEqual(beforeYaw, first.Yaw);

        Assert.False(first.ToggleAutoRotate());
        Assert.False(first.AutoRotate);
        float frozenTarget = first.TargetYaw;
        first.Advance(0.1f);
        Assert.Equal(frozenTarget, first.TargetYaw);
        Assert.True(first.ToggleAutoRotate());
        Assert.True(first.AutoRotate);

        var fresh = new PilotPreviewCamera();
        fresh.Advance(0.2f, suspendAutoRotate: true);
        float stepTarget = fresh.TargetYaw;
        fresh.Advance(PilotPreviewCamera.MaxDeltaSeconds * 10.0f, suspendAutoRotate: false);
        float maxStep = PilotPreviewCamera.AutoRotateSpeed * PilotPreviewCamera.MaxDeltaSeconds;
        float advanced = PilotPreviewCamera.WrapAngleDelta(fresh.TargetYaw - stepTarget);
        Assert.InRange(advanced, 0.0f, maxStep + 0.001f);
        Assert.InRange(PilotPreviewCamera.AutoRotateSpeed, 0.2f, 1.0f);
        Assert.True(PilotPreviewCamera.AutoRotateSpeed < PilotPreviewCamera.RotateSpeed);
    }

    [Fact]
    public void RotateInput_UsesSpeedAndClampsInput_AndSmoothingConverges()
    {
        var camera = new PilotPreviewCamera();
        camera.SetAutoRotate(false);
        camera.Reset();
        float targetBefore = camera.TargetYaw;
        camera.RotateInput(1.0f, 0.0f, 0.1f);
        Assert.Equal(
            PilotPreviewCamera.NormalizeAngle(targetBefore + (PilotPreviewCamera.RotateSpeed * 0.1f)),
            camera.TargetYaw,
            0.0005f);

        float targetAfter = camera.TargetYaw;
        camera.RotateInput(99.0f, 0.0f, 0.1f);
        float expected = PilotPreviewCamera.WrapAngleDelta(camera.TargetYaw - targetAfter);
        float step = PilotPreviewCamera.RotateSpeed * 0.1f;
        Assert.Equal(step, expected, 0.0005f);

        camera.RotateInput(0.0f, -1.0f, 0.1f);
        camera.Reset();
        camera.OrbitBy(0.8f, 0.3f);
        for (int i = 0; i < 80; i++)
        {
            camera.Advance(0.05f, suspendAutoRotate: true);
        }

        Assert.Equal(camera.TargetYaw, camera.Yaw, 0.001f);
        Assert.Equal(camera.TargetPitch, camera.Pitch, 0.001f);
        camera.SnapToTarget();
        Assert.Equal(camera.TargetYaw, camera.Yaw);
        Assert.Equal(camera.TargetPitch, camera.Pitch);
    }

    [Fact]
    public void AutoRotate_ToggleOff_FreezesTarget_StopsSmoothly_AtFrozenAngle_AndResumes()
    {
        var camera = new PilotPreviewCamera();
        for (int i = 0; i < 10; i++)
        {
            camera.Advance(0.05f);
        }

        float yawBefore = camera.Yaw;
        float targetBefore = camera.TargetYaw;
        float leadBefore = MathF.Abs(PilotPreviewCamera.WrapAngleDelta(targetBefore - yawBefore));
        Assert.True(leadBefore > 0.0f);

        // Тумблер (как и R/T/Y/L3) выключает авто-вращение и не сбрасывает ракурс.
        Assert.False(camera.ToggleAutoRotate());
        Assert.False(camera.AutoRotate);

        camera.Advance(0.05f);
        Assert.Equal(targetBefore, camera.TargetYaw);
        float firstStep = MathF.Abs(PilotPreviewCamera.WrapAngleDelta(camera.Yaw - yawBefore));
        Assert.True(firstStep > 0.0f);
        Assert.True(firstStep < leadBefore, "Камера должна плавно дотормозить к замороженной цели, без рывка на весь остаток.");

        for (int i = 0; i < 60; i++)
        {
            camera.Advance(0.05f);
        }

        Assert.Equal(targetBefore, camera.TargetYaw);
        Assert.Equal(camera.TargetYaw, camera.Yaw, 0.001f);
        float stoppedYaw = camera.Yaw;
        float stoppedPitch = camera.Pitch;
        float stoppedDistance = camera.Distance;

        // Пока вращение выключено, угол не дрейфует даже на длинных шагах времени.
        camera.Advance(0.25f);
        camera.Advance(0.25f);
        Assert.Equal(stoppedYaw, camera.Yaw, 0.00001f);
        Assert.Equal(stoppedPitch, camera.Pitch, 0.00001f);
        Assert.Equal(stoppedDistance, camera.Distance, 0.00001f);

        // Повторное включение продолжает вращение с того же места с прежней медленной скоростью.
        Assert.True(camera.ToggleAutoRotate());
        float resumeTarget = camera.TargetYaw;
        camera.Advance(0.1f);
        float resumeStep = PilotPreviewCamera.WrapAngleDelta(camera.TargetYaw - resumeTarget);
        Assert.Equal(PilotPreviewCamera.AutoRotateSpeed * 0.1f, resumeStep, 0.0005f);
        Assert.True(resumeStep > 0.0f);
    }

    [Fact]
    public void AutoRotate_Off_KeepsManualOrbitZoomAndPitch_AndToggleDoesNotResetView()
    {
        var camera = new PilotPreviewCamera();
        camera.SetAutoRotate(false);

        camera.OrbitBy(0.4f, 0.15f);
        camera.ZoomBy(2.0f);
        camera.RotateInput(1.0f, -0.5f, 0.1f);
        for (int i = 0; i < 60; i++)
        {
            camera.Advance(0.05f);
        }

        float yaw = camera.Yaw;
        float pitch = camera.Pitch;
        float distance = camera.Distance;
        Assert.NotEqual(PilotPreviewCamera.DefaultYaw, yaw);
        Assert.NotEqual(PilotPreviewCamera.DefaultDistance, distance);
        Assert.NotEqual(0.0f, pitch, 0.0001f);

        // Toggle (R/T/клик/Y) не трогает текущие углы, наклон и дистанцию — ни при выключении, ни при включении.
        Assert.True(camera.ToggleAutoRotate());
        Assert.Equal(yaw, camera.Yaw);
        Assert.Equal(pitch, camera.Pitch);
        Assert.Equal(distance, camera.Distance);

        Assert.False(camera.ToggleAutoRotate());
        Assert.Equal(yaw, camera.Yaw);
        Assert.Equal(pitch, camera.Pitch);
        Assert.Equal(distance, camera.Distance);

        // Ручная орбита и зум продолжают работать и при выключенном авто-вращении.
        camera.OrbitBy(0.3f, -0.1f);
        camera.ZoomBy(-1.0f);
        for (int i = 0; i < 60; i++)
        {
            camera.Advance(0.05f, suspendAutoRotate: true);
        }

        Assert.NotEqual(yaw, camera.Yaw, 0.001f);
        Assert.True(camera.Distance > distance);
        Assert.Equal(camera.TargetYaw, camera.Yaw, 0.001f);
        Assert.Equal(camera.TargetDistance, camera.Distance, 0.001f);
    }

    [Fact]
    public void AutoRotate_ToggleIsSingleSourceOfTruth_ForR_T_ClickAndGamepad()
    {
        var camera = new PilotPreviewCamera();
        Assert.True(camera.AutoRotate);

        // R, T, клик по тумблеру и геймпад-кнопка вызывают один и тот же ToggleAutoRotate:
        // состояния всегда согласованы, противоположного «второго» флага нет.
        for (int i = 0; i < 4; i++)
        {
            bool before = camera.AutoRotate;
            bool after = camera.ToggleAutoRotate();
            Assert.Equal(!before, after);
            Assert.Equal(after, camera.AutoRotate);
        }

        camera.SetAutoRotate(false);
        Assert.False(camera.AutoRotate);
        Assert.True(camera.ToggleAutoRotate());
        Assert.True(camera.AutoRotate);
        camera.SetAutoRotate(true);
        Assert.False(camera.ToggleAutoRotate());
        Assert.False(camera.AutoRotate);
        camera.SetAutoRotate(true);
        Assert.True(camera.AutoRotate);
    }

    [Fact]
    public void NonFiniteAndNegativeInputs_AreIgnored_StateStaysFinite()
    {
        var camera = new PilotPreviewCamera();
        camera.OrbitBy(float.NaN, float.PositiveInfinity);
        camera.ZoomBy(float.NaN);
        camera.ZoomBy(float.NegativeInfinity);
        camera.RotateInput(float.NaN, float.NaN, 0.1f);
        camera.RotateInput(1.0f, 1.0f, float.NaN);
        camera.RotateInput(1.0f, 1.0f, -1.0f);
        camera.Advance(float.NaN);
        camera.Advance(float.PositiveInfinity);
        camera.Advance(-1.0f);
        camera.Advance(0.0f);

        Assert.Equal(PilotPreviewCamera.DefaultYaw, camera.Yaw);
        Assert.Equal(PilotPreviewCamera.DefaultPitch, camera.Pitch);
        Assert.Equal(PilotPreviewCamera.DefaultDistance, camera.Distance);
        Assert.True(float.IsFinite(camera.Yaw));
        Assert.True(float.IsFinite(camera.Pitch));
        Assert.True(float.IsFinite(camera.Distance));

        camera.OrbitBy(2.0f, -2.0f);
        camera.ZoomBy(2.0f);
        for (int i = 0; i < 40; i++)
        {
            camera.Advance(0.05f);
        }

        (float x, float y, float z) = camera.OrbitOffset();
        Assert.True(float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z));
        Assert.True(camera.Distance >= PilotPreviewCamera.MinDistance);
        Assert.True(camera.Distance <= PilotPreviewCamera.MaxDistance);
        Assert.True(camera.Pitch >= PilotPreviewCamera.MinPitch);
        Assert.True(camera.Pitch <= PilotPreviewCamera.MaxPitch);
        Assert.True(camera.Yaw >= -MathF.PI && camera.Yaw < MathF.PI);
    }
}
