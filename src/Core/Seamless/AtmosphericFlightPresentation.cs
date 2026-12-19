using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;

namespace DarkSpace.Core.Seamless;

/// <summary>Настройки представления полёта в атмосфере (визуальное сжатие, камера, дымка).</summary>
/// <remarks>
/// Сцена посадочного участка — сжатая низкополигональная модель («диорама») площадки: сотни метров
/// меша изображают десятки километров рельефа. Поэтому реальная высота и смещение переводятся в
/// метры сцены гладкой монотонной кривой <c>max·d/(d+ref)</c> (Хилл), а не линейно: у земли камера
/// практически на кокпите, на 25 км — у верхней точки захода. Кривая непрерывна и обратима по
/// направлению (смещение сохраняет азимут), поэтому камера не «прыгает» при наборе/сбросе высоты.
/// </remarks>
public sealed record AtmosphericFlightPresentationSettings
{
    /// <summary>Максимальная визуальная высота над кокпитом, метры.</summary>
    public double AltitudeVisualMaxMeters { get; init; } = 900.0;

    /// <summary>Высота, на которой кривая высоты берёт половину максимума, км.</summary>
    public double AltitudeVisualRefKm { get; init; } = 0.8;

    /// <summary>Максимальное визуальное смещение от центра площадки, метры.</summary>
    public double LateralVisualMaxMeters { get; init; } = 220.0;

    /// <summary>Смещение, на котором кривая сдвига берёт половину максимума, км.</summary>
    public double LateralVisualRefKm { get; init; } = 3.0;

    /// <summary>Высота, к которой относится «плотная дымка у земли», км.</summary>
    public double FogFullAltitudeKm { get; init; } = 8.0;

    /// <summary>Высота, на которой небо становится космическим, км.</summary>
    public double SkySpaceAltitudeKm { get; init; } = 25.0;

    /// <summary>Базовый вертикальный FOV кабины, градусы.</summary>
    public double BaseFov { get; init; } = 72.0;

    /// <summary>Добавка FOV на скорости (на большой скорости мир «расширяется»), градусы.</summary>
    public double SpeedFovGain { get; init; } = 10.0;

    /// <summary>Скорость, при которой добавка FOV достигает максимума, м/с.</summary>
    public double SpeedFovReferenceMps { get; init; } = 900.0;

    /// <summary>Амплитуда тряски камеры от турбулентности, метры.</summary>
    public double ShakeMeters { get; init; } = 0.045;

    /// <summary>Амплитуда тряски камеры от турбулентности, радианы.</summary>
    public double ShakeRadians { get; init; } = 0.006;

    /// <summary>Настройки по умолчанию.</summary>
    public static AtmosphericFlightPresentationSettings Default => new();
}

/// <summary>
/// Чистый кадр представления полёта в атмосфере: поза камеры в локальном кадре площадки (метры),
/// крен, FOV, кадр перехода для сцены поверхности, тепловой тинт, плазма и амплитуды тряски.
/// </summary>
/// <param name="Camera">Поза камеры (позиция/взгляд/FOV) в кадре площадки: X — восток, Y — вверх, −Z — север.</param>
/// <param name="RollRadians">Крен камеры вокруг оси взгляда, радианы (правая система; для правого крена отрицательный).</param>
/// <param name="Transition">Кадр перехода для <c>SurfaceWorldView</c> (дымка, доля неба, солнце).</param>
/// <param name="HeatTint01">Доля теплового тинта входа [0, 1].</param>
/// <param name="PlasmaGlow01">Плазменная засветка [0, 1].</param>
/// <param name="ShakeMeters">Амплитуда позиционной тряски, метры.</param>
/// <param name="ShakeRadians">Амплитуда угловой тряски, радианы.</param>
/// <param name="VisualAltitudeMeters">Визуальная высота камеры над кокпитом, метры (для тестов/диагностики).</param>
/// <param name="ShakeRight">Знак боковой тряски [−1, 1] (из турбулентности, детерминированный).</param>
/// <param name="ShakeUp">Знак вертикальной тряски [−1, 1].</param>
public readonly record struct AtmosphericFlightFrame(
    LandingCameraPose Camera,
    double RollRadians,
    LandingTransitionFrame Transition,
    double HeatTint01,
    double PlasmaGlow01,
    double ShakeMeters,
    double ShakeRadians,
    double VisualAltitudeMeters,
    double ShakeRight,
    double ShakeUp);

/// <summary>
/// Перевод состояния полёта в атмосфере в кадр представления (камера, дымка, тепло). Чистые функции,
/// без движка: то же самое видят <c>SystemFlightView</c>, HUD и тесты.
/// </summary>
public static class AtmosphericFlightPresentation
{
    private const double DegreesToRadians = Math.PI / 180.0;

    /// <summary>Визуальная высота камеры над кокпитом по реальной высоте, метры (гладкая, монотонная).</summary>
    /// <param name="altitudeKm">Высота над рельефом, км (≥ 0).</param>
    /// <param name="settings">Настройки представления или <see langword="null"/>.</param>
    public static double VisualAltitudeMeters(double altitudeKm, AtmosphericFlightPresentationSettings? settings = null)
    {
        AtmosphericFlightPresentationSettings s = settings ?? AtmosphericFlightPresentationSettings.Default;
        double altitude = double.IsFinite(altitudeKm) ? Math.Max(0.0, altitudeKm) : 0.0;
        double refKm = Math.Max(1e-6, s.AltitudeVisualRefKm);
        return Math.Max(0.0, s.AltitudeVisualMaxMeters) * (altitude / (altitude + refKm));
    }

    /// <summary>
    /// Строит кадр представления из состояния полёта: позу камеры в кадре площадки, крен, дымку,
    /// долю космического неба, плазму, тепловой тинт и тряску.
    /// </summary>
    /// <param name="state">Состояние полёта в атмосфере.</param>
    /// <param name="settings">Настройки представления или <see langword="null"/>.</param>
    public static AtmosphericFlightFrame Evaluate(
        in AtmosphericFlightState state,
        AtmosphericFlightPresentationSettings? settings = null)
    {
        AtmosphericFlightPresentationSettings s = settings ?? AtmosphericFlightPresentationSettings.Default;
        double altitudeKm = double.IsFinite(state.AltitudeKm) ? Math.Max(0.0, state.AltitudeKm) : 0.0;
        double visualAltitude = VisualAltitudeMeters(altitudeKm, s);

        // Смещение от площадки: та же кривая Хилла, но по горизонтальному расстоянию, поэтому
        // направление («куда ушли от площадки») сохраняется.
        double east = double.IsFinite(state.EastKm) ? state.EastKm : 0.0;
        double north = double.IsFinite(state.NorthKm) ? state.NorthKm : 0.0;
        double distanceKm = Math.Sqrt((east * east) + (north * north));
        double lateralMax = Math.Max(0.0, s.LateralVisualMaxMeters);
        double lateralRef = Math.Max(1e-6, s.LateralVisualRefKm);
        double lateralMeters = lateralMax * (distanceKm / (distanceKm + lateralRef));
        double lateralScale = distanceKm > 1e-9 ? lateralMeters / distanceKm : 0.0;
        var position = new Vector3D(
            east * lateralScale,
            visualAltitude + LandingCameraRig.CockpitY,
            -north * lateralScale);

        // Направление взгляда — реальный нос корабля, переведённый из планетоцентрического кадра в
        // кадр площадки (X — восток, Y — вверх, −Z — север). Крен — собственный крен корабля.
        Vector3D up = SafeDirection(state.Direction);
        Vector3D eastBasis = HorizontalEast(up);
        Vector3D northBasis = Vector3D.Cross(up, eastBasis);
        Vector3D forwardWorld = SafeDirection(state.Forward, new Vector3D(0.0, -1.0, 0.0));
        var forward = new Vector3D(
            Vector3D.Dot(forwardWorld, eastBasis),
            Vector3D.Dot(forwardWorld, up),
            -Vector3D.Dot(forwardWorld, northBasis));
        forward = SafeDirection(forward, new Vector3D(0.0, 0.0, -1.0));

        double speedFraction = s.SpeedFovReferenceMps > 0.0
            ? Math.Clamp(state.SpeedMps / s.SpeedFovReferenceMps, 0.0, 1.0)
            : 0.0;
        double fov = s.BaseFov + (Math.Max(0.0, s.SpeedFovGain) * speedFraction * speedFraction);

        var camera = new LandingCameraPose(position, forward, fov);
        // Крен камеры — вокруг оси взгляда в правой системе: у правого крена горизонт уходит
        // против часовой стрелки, поэтому знак обратный крену корабля.
        double roll = double.IsFinite(state.BankDeg) ? -state.BankDeg * DegreesToRadians : 0.0;

        double fog01 = SmoothStep(0.0, Math.Max(1e-6, s.FogFullAltitudeKm), altitudeKm);
        double spaceBlend = SmoothStep(1.0, Math.Max(2.0, s.SkySpaceAltitudeKm), altitudeKm);
        LandingTransitionFrame transition = new(
            LandingRenderMode.Surface,
            LandingStageFor(state.Phase),
            1.0 - fog01,
            SurfaceVisible: true,
            FlightWorldVisible: false,
            SurfaceCamera01: fog01,
            HazeOpacity01: 0.0,
            AtmosphereBlend01: 1.0 - spaceBlend,
            SunBlend01: 1.0,
            InputLocked: false,
            Cancellable: true);

        double plasma = Clamp01(state.PlasmaGlow01);
        double heat = Math.Max(
            plasma,
            Clamp01((state.HullTemperatureK - 620.0) / 900.0));

        return new AtmosphericFlightFrame(
            camera,
            roll,
            transition,
            heat,
            plasma,
            Math.Max(0.0, s.ShakeMeters) * Math.Clamp(state.Turbulence01, 0.0, 1.0),
            Math.Max(0.0, s.ShakeRadians) * Math.Clamp(state.Turbulence01, 0.0, 1.0),
            visualAltitude,
            Math.Clamp(state.BuffetRight, -1.0, 1.0),
            Math.Clamp(state.BuffetUp, -1.0, 1.0));
    }

    /// <summary>Стадия HUD посадки, соответствующая фазе атмосферного полёта.</summary>
    /// <param name="phase">Фаза полёта.</param>
    public static LandingStage StageFor(AtmosphericFlightPhase phase) => LandingStageFor(phase);

    private static LandingStage LandingStageFor(AtmosphericFlightPhase phase) => phase switch
    {
        AtmosphericFlightPhase.Orbital => LandingStage.Approach,
        AtmosphericFlightPhase.Entry => LandingStage.Entry,
        AtmosphericFlightPhase.Descent => LandingStage.Descent,
        AtmosphericFlightPhase.Approach => LandingStage.Approach,
        AtmosphericFlightPhase.Flare => LandingStage.Touchdown,
        AtmosphericFlightPhase.Touchdown => LandingStage.Touchdown,
        AtmosphericFlightPhase.Landed => LandingStage.Landed,
        AtmosphericFlightPhase.Takeoff => LandingStage.Liftoff,
        AtmosphericFlightPhase.Ascent => LandingStage.Ascent,
        AtmosphericFlightPhase.GoAround => LandingStage.Ascent,
        AtmosphericFlightPhase.Crashed => LandingStage.None,
        _ => LandingStage.None,
    };

    private static Vector3D SafeDirection(Vector3D value, Vector3D? fallback = null)
    {
        double length = value.Length;
        if (length > 1e-9 && double.IsFinite(length))
        {
            return value * (1.0 / length);
        }

        return fallback ?? new Vector3D(0.0, 0.0, 1.0);
    }

    private static Vector3D HorizontalEast(Vector3D up)
    {
        Vector3D east = Vector3D.Cross(new Vector3D(0.0, 0.0, 1.0), up);
        return east.Length > 1e-6 ? east.Normalized() : new Vector3D(1.0, 0.0, 0.0);
    }

    private static double SmoothStep(double edge0, double edge1, double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }

        double t = Math.Clamp((value - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - (2.0 * t));
    }

    private static double Clamp01(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}
