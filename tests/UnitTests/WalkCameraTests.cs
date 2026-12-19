using System;
using DarkSpace.Core.Cameras;
using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты камеры пешей прогулки в хабе станции и интерьере корабля: плавный переход 1-е/3-е лицо,
/// высота глаз, безопасная дистанция до стен, клампы, детерминизм и сохранение выбора на сессию.
/// </summary>
public class WalkCameraTests
{
    private const double Frame = 1.0 / 60.0;

    private static WalkCameraModel HubCamera() => new(WalkCameraProfile.StationHub);

    // ---------------------------------------------------------------- вид и переход

    [Fact]
    public void Camera_StartsThirdPerson_AndToggleBlendsSmoothly()
    {
        WalkCameraModel camera = HubCamera();
        Assert.Equal(WalkViewMode.ThirdPerson, camera.Mode);
        Assert.Equal(0.0, camera.ViewBlend01, 12);
        Assert.False(camera.Pose().IsFirstPersonView);
        Assert.Equal(WalkCameraProfile.StationHub.ThirdPersonDistanceMeters, camera.Pose().DistanceMeters, 12);

        Assert.True(camera.ToggleView());
        Assert.Equal(WalkViewMode.FirstPerson, camera.Mode);

        // Переход плавный, а не телепорт: за один кадр доля перехода мала.
        camera.Advance(Frame);
        Assert.InRange(camera.ViewBlend01, 0.001, 0.2);
        Assert.False(camera.Pose().IsFirstPersonView);

        for (int i = 0; i < 60; i++)
        {
            camera.Advance(Frame);
        }

        Assert.Equal(1.0, camera.ViewBlend01, 12);
        Assert.True(camera.Pose().IsFirstPersonView);
        Assert.Equal(0.0, camera.Pose().DistanceMeters, 12);

        // Обратно — тоже плавно и полностью (камера снова уходит за плечо).
        Assert.True(camera.ToggleView());
        camera.Advance(Frame);
        Assert.True(camera.ViewBlend01 < 1.0);
        for (int i = 0; i < 60; i++)
        {
            camera.Advance(Frame);
        }

        Assert.Equal(0.0, camera.ViewBlend01, 12);
        Assert.Equal(WalkCameraProfile.StationHub.ThirdPersonDistanceMeters, camera.Pose().DistanceMeters, 12);
    }

    [Fact]
    public void Camera_EyeHeightFovAndShoulder_LerpBetweenViews()
    {
        WalkCameraModel camera = HubCamera();
        WalkCameraProfile profile = camera.Profile;
        WalkCameraPose third = camera.Pose();
        Assert.Equal(profile.ThirdPersonPivotHeightMeters, third.PivotHeightMeters, 12);
        Assert.Equal(profile.ShoulderOffsetMeters, third.ShoulderOffsetMeters, 12);
        Assert.Equal(profile.ThirdPersonFovDegrees, third.FovDegrees, 12);
        Assert.Equal(profile.ThirdPersonNearMeters, third.NearPlaneMeters, 12);
        Assert.Equal(0.0, third.ForwardOffsetMeters, 12);

        camera.ToggleView();
        for (int i = 0; i < 9; i++)
        {
            // 9 кадров по 1/60 с — ровно половина перехода (TransitionSeconds = 0.30).
            camera.Advance(Frame);
        }

        Assert.Equal(0.5, camera.ViewBlend01, 12);
        WalkCameraPose half = camera.Pose();
        double expectedPivot = (profile.ThirdPersonPivotHeightMeters + profile.EyeHeightMeters) * 0.5;
        double expectedShoulder = profile.ShoulderOffsetMeters * 0.5;
        double expectedFov = (profile.ThirdPersonFovDegrees + profile.FirstPersonFovDegrees) * 0.5;
        Assert.Equal(expectedPivot, half.PivotHeightMeters, 6);
        Assert.Equal(expectedShoulder, half.ShoulderOffsetMeters, 6);
        Assert.Equal(expectedFov, half.FovDegrees, 6);

        for (int i = 0; i < 60; i++)
        {
            camera.Advance(Frame);
        }

        WalkCameraPose first = camera.Pose();
        Assert.Equal(profile.EyeHeightMeters, first.PivotHeightMeters, 12);
        Assert.Equal(0.0, first.ShoulderOffsetMeters, 12);
        Assert.Equal(profile.FirstPersonFovDegrees, first.FovDegrees, 12);
        Assert.Equal(profile.FirstPersonNearMeters, first.NearPlaneMeters, 12);
        Assert.Equal(profile.FirstPersonForwardOffsetMeters, first.ForwardOffsetMeters, 12);
        Assert.Equal(0.0, first.DistanceMeters, 12);
    }

    [Fact]
    public void Camera_SnapToMode_JumpedToSavedChoice()
    {
        WalkCameraModel camera = HubCamera();
        camera.ToggleView();
        camera.SnapToMode();
        Assert.Equal(WalkViewMode.FirstPerson, camera.Mode);
        Assert.Equal(1.0, camera.ViewBlend01, 12);
        Assert.True(camera.Pose().IsFirstPersonView);

        camera.SetView(WalkViewMode.ThirdPerson);
        camera.SnapToMode();
        Assert.Equal(0.0, camera.ViewBlend01, 12);
    }

    [Fact]
    public void Camera_IgnoresInvalidDelta_AndInvalidMode()
    {
        WalkCameraModel camera = HubCamera();
        camera.ToggleView();
        camera.Advance(double.NaN);
        camera.Advance(double.PositiveInfinity);
        camera.Advance(-1.0);
        camera.Advance(0.0);
        Assert.Equal(0.0, camera.ViewBlend01, 12);

        // «Режим вне enum» не ломает вид (возвращает false, режим не меняется).
        Assert.False(camera.SetView((WalkViewMode)42));
        Assert.Equal(WalkViewMode.FirstPerson, camera.Mode);
        Assert.False(camera.SetView(WalkViewMode.FirstPerson));
    }

    [Fact]
    public void Camera_LongFrameIsClampedToMaxStep()
    {
        WalkCameraModel camera = HubCamera();
        camera.ToggleView();
        camera.Advance(5.0);
        Assert.Equal(WalkCameraModel.MaxStepSeconds / WalkCameraModel.TransitionSeconds, camera.ViewBlend01, 12);

        camera.Advance(WalkCameraModel.MaxStepSeconds);
        camera.Advance(WalkCameraModel.MaxStepSeconds);
        camera.Advance(WalkCameraModel.MaxStepSeconds);
        Assert.Equal(1.0, camera.ViewBlend01, 12);
    }

    // ---------------------------------------------------------------- клампы и коллизии

    [Fact]
    public void Camera_PitchClamp_UsesProfileLimits()
    {
        WalkCameraModel camera = HubCamera();
        WalkCameraProfile profile = camera.Profile;
        Assert.Equal(profile.MaxPitchRadians, camera.ClampPitch(99.0), 12);
        Assert.Equal(profile.MinPitchRadians, camera.ClampPitch(-99.0), 12);
        Assert.Equal(0.42, camera.ClampPitch(0.42), 12);
        Assert.Equal(0.0, camera.ClampPitch(double.NaN), 12);
    }

    [Fact]
    public void Camera_CollisionDistance_ClampsToWallMarginAndMinimum()
    {
        // Стена в метре: камера отходит на дистанцию минус зазор.
        Assert.Equal(0.82, WalkCameraModel.ResolveCollisionDistance(3.3, 1.0, 0.18, 0.65), 12);

        // Issue #3.24, регресс: стена ближе «комфортного минимума» — камера прижимается к голове,
        // а не остаётся на 0.65 внутри стены (иначе видно внешнюю геометрию станции).
        Assert.Equal(0.12, WalkCameraModel.ResolveCollisionDistance(3.3, 0.30, 0.18, 0.65), 12);
        Assert.Equal(0.0, WalkCameraModel.ResolveCollisionDistance(3.3, 0.10, 0.18, 0.65), 12);

        // Радиус сферы камеры вычитается вместе с зазором: near-clip не залезает в стену.
        Assert.Equal(0.70, WalkCameraModel.ResolveCollisionDistance(3.3, 1.0, 0.18, 0.65, 0.12), 12);
        Assert.Equal(0.0, WalkCameraModel.ResolveCollisionDistance(3.3, 0.25, 0.18, 0.65, 0.12), 12);

        // Попадания нет (0/NaN): полная дистанция.
        Assert.Equal(3.3, WalkCameraModel.ResolveCollisionDistance(3.3, 0.0, 0.18, 0.65), 12);
        Assert.Equal(3.3, WalkCameraModel.ResolveCollisionDistance(3.3, double.NaN, 0.18, 0.65), 12);

        // Первое лицо: дистанции за плечом нет.
        Assert.Equal(0.0, WalkCameraModel.ResolveCollisionDistance(0.0, 1.0, 0.18, 0.65), 12);

        // Стена дальше желаемой дистанции не растягивает камеру.
        Assert.Equal(1.0, WalkCameraModel.ResolveCollisionDistance(1.0, 9.0, 0.18, 0.65), 12);
    }

    [Fact]
    public void Camera_DistanceSmoothing_PullsInImmediately_AndEasesBack()
    {
        // К стене — мгновенно: камера не проходит сквозь геометрию.
        Assert.Equal(0.4, WalkCameraModel.SmoothDistance(3.3, 0.4, Frame), 12);

        // Обратно — плавно, но сходится к цели.
        double distance = 0.4;
        double first = WalkCameraModel.SmoothDistance(distance, 3.3, Frame);
        Assert.InRange(first, 0.41, 3.29);
        for (int i = 0; i < 180; i++)
        {
            distance = WalkCameraModel.SmoothDistance(distance, 3.3, Frame);
        }

        Assert.Equal(3.3, distance, 3);

        // Нечисловой шаг не двигает камеру.
        Assert.Equal(0.4, WalkCameraModel.SmoothDistance(0.4, 3.3, double.NaN), 12);
    }

    [Fact]
    public void Camera_Deterministic_ForSameInputSequence()
    {
        WalkCameraModel first = HubCamera();
        WalkCameraModel second = HubCamera();
        first.ToggleView();
        second.ToggleView();

        for (int i = 0; i < 240; i++)
        {
            double dt = (i % 5 == 0) ? 1.0 / 30.0 : Frame;
            if (i == 120)
            {
                first.ToggleView();
                second.ToggleView();
            }

            first.Advance(dt);
            second.Advance(dt);
            Assert.Equal(first.Pose(), second.Pose());
        }
    }

    // ---------------------------------------------------------------- сохранение выбора сессии

    [Fact]
    public void Session_RemembersChoicePerLocation_AndRestoresIt()
    {
        var session = new WalkViewSession();
        Assert.Equal(WalkViewMode.ThirdPerson, session.Recall(WalkViewLocation.StationHub));
        Assert.Equal(WalkViewMode.ThirdPerson, session.Recall(WalkViewLocation.ShipInterior));

        WalkCameraModel hub = HubCamera();
        hub.ToggleView();
        session.Remember(WalkViewLocation.StationHub, hub);
        Assert.Equal(WalkViewMode.FirstPerson, session.Recall(WalkViewLocation.StationHub));
        Assert.Equal(WalkViewMode.ThirdPerson, session.Recall(WalkViewLocation.ShipInterior));

        // Новый экземпляр камеры (например, интерьер пересоздан) получает сохранённый вид.
        WalkCameraModel restoredHub = new(WalkCameraProfile.StationHub);
        Assert.True(session.Restore(WalkViewLocation.StationHub, restoredHub));
        Assert.Equal(WalkViewMode.FirstPerson, restoredHub.Mode);
        Assert.False(session.Restore(WalkViewLocation.StationHub, restoredHub));

        WalkCameraModel interior = new(WalkCameraProfile.ShipInterior);
        Assert.False(session.Restore(WalkViewLocation.ShipInterior, interior));
        Assert.Equal(WalkViewMode.ThirdPerson, interior.Mode);

        interior.ToggleView();
        session.Remember(WalkViewLocation.ShipInterior, interior);
        // Локации независимы: интерьер переключён, хаб остался в первом лице со своего переключения.
        Assert.Equal(WalkViewMode.FirstPerson, session.Recall(WalkViewLocation.ShipInterior));
        Assert.Equal(WalkViewMode.FirstPerson, session.Recall(WalkViewLocation.StationHub));

        var fresh = new WalkViewSession();
        fresh.Remember(WalkViewLocation.ShipInterior, interior);
        Assert.Equal(WalkViewMode.ThirdPerson, fresh.Recall(WalkViewLocation.StationHub));
        Assert.Equal(WalkViewMode.FirstPerson, fresh.Recall(WalkViewLocation.ShipInterior));
    }

    [Fact]
    public void Session_RejectsInvalidLocation_AndNullModel()
    {
        var session = new WalkViewSession();
        Assert.Throws<ArgumentOutOfRangeException>(() => session.Recall((WalkViewLocation)9));
        Assert.Throws<ArgumentNullException>(() => session.Remember(WalkViewLocation.StationHub, null!));
        Assert.Throws<ArgumentNullException>(() => session.Restore(WalkViewLocation.StationHub, null!));
    }

    [Fact]
    public void Profile_RejectsInvalidValues()
    {
        Assert.True(WalkCameraProfile.StationHub.IsValid);
        Assert.True(WalkCameraProfile.ShipInterior.IsValid);
        Assert.False(default(WalkCameraProfile).IsValid);

        WalkCameraProfile badFov = WalkCameraProfile.StationHub with { FirstPersonFovDegrees = 200.0 };
        Assert.False(badFov.IsValid);

        WalkCameraProfile badDistance = WalkCameraProfile.StationHub with { MinDistanceMeters = 9.0 };
        Assert.False(badDistance.IsValid);

        WalkCameraProfile badPitch = WalkCameraProfile.StationHub with { MinPitchRadians = 1.0, MaxPitchRadians = -1.0 };
        Assert.False(badPitch.IsValid);

        WalkCameraProfile badRadius = WalkCameraProfile.StationHub with { CameraRadiusMeters = 0.0 };
        Assert.False(badRadius.IsValid);

        WalkCameraProfile badCeiling = WalkCameraProfile.StationHub with { CeilingClearanceMeters = -0.1 };
        Assert.False(badCeiling.IsValid);

        Assert.Throws<ArgumentException>(() => new WalkCameraModel(default));
        Assert.Throws<ArgumentException>(() => new WalkCameraModel(badFov));
    }

    [Fact]
    public void Profiles_KeepHubAndInteriorCameraFeel()
    {
        // Профили сохраняют прежние ощущения камеры хаба и интерьера (никаких «телепортов»).
        Assert.Equal(3.3, WalkCameraProfile.StationHub.ThirdPersonDistanceMeters, 12);
        Assert.Equal(0.36, WalkCameraProfile.StationHub.ShoulderOffsetMeters, 12);
        Assert.Equal(1.30, WalkCameraProfile.StationHub.ThirdPersonPivotHeightMeters, 12);
        Assert.Equal(1.62, WalkCameraProfile.StationHub.EyeHeightMeters, 12);
        Assert.Equal(3.1, WalkCameraProfile.ShipInterior.ThirdPersonDistanceMeters, 12);
        Assert.Equal(0.34, WalkCameraProfile.ShipInterior.ShoulderOffsetMeters, 12);
        Assert.Equal(1.25, WalkCameraProfile.ShipInterior.ThirdPersonPivotHeightMeters, 12);
        Assert.Equal(1.62, WalkCameraProfile.ShipInterior.EyeHeightMeters, 12);

        // Первое лицо не поднимает камеру выше роста колобка (иначе видно «из потолка»).
        Assert.True(WalkCameraProfile.StationHub.EyeHeightMeters > WalkCameraProfile.StationHub.ThirdPersonPivotHeightMeters);
        Assert.True(WalkCameraProfile.ShipInterior.EyeHeightMeters > WalkCameraProfile.ShipInterior.ThirdPersonPivotHeightMeters);

        // Сфера камеры не меньше near-clip и есть запас под потолком: иначе стена/плита
        // попадает в кадр до отсечения (Issue #3.24).
        Assert.True(WalkCameraProfile.StationHub.CameraRadiusMeters >= WalkCameraProfile.StationHub.ThirdPersonNearMeters);
        Assert.True(WalkCameraProfile.ShipInterior.CameraRadiusMeters >= WalkCameraProfile.ShipInterior.ThirdPersonNearMeters);
        Assert.True(WalkCameraProfile.StationHub.CeilingClearanceMeters > 0.0);
        Assert.True(WalkCameraProfile.ShipInterior.CeilingClearanceMeters > 0.0);
    }

    // ---------------------------------------------------------------- HUD и контекст ввода

    [Fact]
    public void Hints_ShowCurrentViewMode_AndKey_ForEveryDevice()
    {
        Assert.Contains("вид 3-е", PromptFormatter.StationHint(InputDeviceKind.KeyboardMouse));
        Assert.Contains("вид 1-е", PromptFormatter.StationHint(InputDeviceKind.KeyboardMouse, firstPerson: true));
        Assert.Contains("[Z]", PromptFormatter.StationHint(InputDeviceKind.KeyboardMouse));
        Assert.Contains("вид 3-е", PromptFormatter.ShipInteriorHint(InputDeviceKind.KeyboardMouse));
        Assert.Contains("вид 1-е", PromptFormatter.ShipInteriorHint(InputDeviceKind.KeyboardMouse, firstPerson: true));

        foreach (InputDeviceKind device in Enum.GetValues<InputDeviceKind>())
        {
            string stationThird = PromptFormatter.StationHint(device);
            string stationFirst = PromptFormatter.StationHint(device, asciiOnly: false, firstPerson: true);
            string interiorThird = PromptFormatter.ShipInteriorHint(device);
            string interiorFirst = PromptFormatter.ShipInteriorHint(device, asciiOnly: false, firstPerson: true);

            foreach (string line in new[] { stationThird, stationFirst, interiorThird, interiorFirst })
            {
                Assert.False(string.IsNullOrWhiteSpace(line));
                Assert.DoesNotContain("{", line);
                Assert.True(line.Length <= 220, $"Слишком длинная подсказка ({line.Length}): {line}");
            }

            Assert.Contains("3-е", stationThird);
            Assert.Contains("1-е", stationFirst);
            Assert.Contains("3-е", interiorThird);
            Assert.Contains("1-е", interiorFirst);
            Assert.Contains("пауза", interiorThird);
        }

        // Геймпад: та же клавиша R3, что и на поверхности, без квадратных скобок клавиатуры.
        foreach (InputDeviceKind pad in new[] { InputDeviceKind.GamepadXbox, InputDeviceKind.GamepadPlayStation })
        {
            string line = PromptFormatter.StationHint(pad, firstPerson: true);
            Assert.Contains("R3", line);
            Assert.DoesNotContain("[", line);
            Assert.Contains("R3", PromptFormatter.ShipInteriorHint(pad));
        }
    }

    [Fact]
    public void Context_AllowsViewToggle_InHubAndShipInterior_ButNotInModals()
    {
        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.SurfaceView));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.SurfaceView));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.StationModal, InputAction.SurfaceView));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.MenuModal, InputAction.SurfaceView));

        // Клавиша вида — та же, что на поверхности (Z / R3), а не новая привязка.
        Assert.Equal("surface_view", InputAction.SurfaceView.ToActionName());
        Assert.Contains(
            BindingTable.GetAllDefaults(InputAction.SurfaceView),
            b => b.Device == BindingDevice.Keyboard && (KeyId)b.Code == KeyId.Z);
        Assert.Null(BindingTable.FindConflict(InputAction.SurfaceView, Binding.Key(KeyId.Z)));
    }
}
