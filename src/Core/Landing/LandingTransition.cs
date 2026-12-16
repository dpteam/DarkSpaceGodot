using System;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Landing;

/// <summary>
/// Режим представления перехода «полёт ↔ атмосфера ↔ поверхность»: какие слои должны быть видны
/// и с какими весами. Не зависит от Godot; используется оверлеями и 3D-сценой сейчас, а в
/// бесшовном мире заменит дискретные переключения на плавные веса атмосферы/поверхности.
/// </summary>
public enum LandingRenderMode
{
    /// <summary>Обычный полёт/орбита (3D-мир без посадочных слоёв).</summary>
    Orbital = 0,

    /// <summary>Полноэкранный шейдер снижения/взлёта (<c>landing_descent.gdshader</c>).</summary>
    DescentOverlay = 1,

    /// <summary>Полноэкранный биомный пейзаж касания (<c>landing_*_terrain.gdshader</c>).</summary>
    TerrainOverlay = 2,

    /// <summary>3D-сцена посадочного участка (<c>SurfaceWorldView</c>).</summary>
    Surface = 3,

    /// <summary>Возврат в 3D-вид планеты/орбиты после взлёта (шторка сходит).</summary>
    OrbitalReturn = 4,
}

/// <summary>
/// Чистый кадр перехода посадки/взлёта: режим, видимость слоёв, прогресс шейдера, прозрачность
/// шторки и доля атмосферы. Единственный источник порогов для <c>LandingOverlay</c>,
/// <c>SystemFlightView</c> и будущего бесшовного рендера.
/// </summary>
/// <param name="Mode">Основной режим отображения.</param>
/// <param name="Stage">Стадия HUD/посадки.</param>
/// <param name="Progress01">Нормированный прогресс фазы [0, 1].</param>
/// <param name="DescentShaderVisible">Виден ли полноэкранный шейдер снижения.</param>
/// <param name="TerrainShaderVisible">Виден ли полноэкранный биомный пейзаж касания.</param>
/// <param name="SurfaceVisible">Видна ли 3D-сцена посадочного участка.</param>
/// <param name="ShaderProgress01">Прогресс шейдера снижения [0, 1] (0, если шейдер скрыт).</param>
/// <param name="CurtainOpacity01">Прозрачность чёрной шторки перехода [0, 1].</param>
/// <param name="AtmosphereBlend01">Доля атмосферы [0, 1]: 0 — космос, 1 — плотная атмосфера/поверхность.</param>
/// <param name="InputLocked">Заблокирован ли ручной полётный ввод (автопилот/поверхность).</param>
/// <param name="Cancellable">Можно ли отменить заход на посадку.</param>
public readonly record struct LandingTransitionFrame(
    LandingRenderMode Mode,
    LandingStage Stage,
    double Progress01,
    bool DescentShaderVisible,
    bool TerrainShaderVisible,
    bool SurfaceVisible,
    double ShaderProgress01,
    double CurtainOpacity01,
    double AtmosphereBlend01,
    bool InputLocked,
    bool Cancellable)
{
    /// <summary>Полностью ли посадочный оверлей перекрывает экран (3D-мир полёта можно не рисовать).</summary>
    public bool OverlayOpaque => DescentShaderVisible || TerrainShaderVisible;

    /// <summary>Нужно ли показывать 3D-сцену посадочного участка.</summary>
    public bool ShowsSurface3D => SurfaceVisible;

    /// <summary>Нужно ли показывать 3D-мир полёта (орбита/планета) позади перехода.</summary>
    public bool FlightWorldVisible => !OverlayOpaque && !SurfaceVisible;
}

/// <summary>
/// Детерминированная политика переходов посадки/взлёта: пороги шторок, шейдеров и 3D-поверхности
/// в одном месте (без Godot). Меняя пороги здесь, представление и тесты остаются согласованными;
/// при переходе к бесшовному миру <see cref="LandingTransitionFrame.AtmosphereBlend01"/> и
/// <see cref="LandingTransitionFrame.SurfaceVisible"/> можно напрямую подавать в атмосферный
/// рендер и стриминг рельефа вместо переключения полноэкранных слоёв.
/// </summary>
public static class LandingTransitionPolicy
{
    /// <summary>Начало шторки входа в атмосферу (доля прогресса Descent).</summary>
    public const double DescentFadeInStart = 0.22;

    /// <summary>Момент полного закрытия шторки входа (переключение на шейдер снижения).</summary>
    public const double DescentFadeInSwitch = 0.27;

    /// <summary>Конец проявления шейдера снижения из-под шторки.</summary>
    public const double DescentFadeInEnd = 0.30;

    /// <summary>Начало шкалы прогресса шейдера снижения.</summary>
    public const double DescentShaderStart = 0.25;

    /// <summary>Начало шторки перехода к пейзажу касания.</summary>
    public const double DescentTerrainFadeStart = 0.88;

    /// <summary>Момент переключения на пейзаж касания.</summary>
    public const double DescentTerrainSwitch = 0.92;

    /// <summary>Конец проявления пейзажа касания.</summary>
    public const double DescentTerrainFadeEnd = 0.97;

    /// <summary>
    /// Начало затемнения пейзажа касания перед переходом в 3D-сцену поверхности (Landed):
    /// шторка закрывается к прогрессу 1.0, поэтому подмена 2D-пейзажа на 3D-площадку не видна встык.
    /// </summary>
    public const double DescentTerrainFadeOutStart = 0.97;

    /// <summary>Конец показа 3D-поверхности на старте взлёта (далее шторка в шейдер).</summary>
    public const double TakeoffSurfaceEnd = 0.08;

    /// <summary>Момент переключения взлёта на шейдер снижения (обратная прокрутка).</summary>
    public const double TakeoffDescentStart = 0.13;

    /// <summary>Начало шторки выхода из шейдера на орбиту.</summary>
    public const double TakeoffFadeStart = 0.52;

    /// <summary>Момент переключения на 3D-вид орбиты (конец шейдера).</summary>
    public const double TakeoffShaderEnd = 0.625;

    /// <summary>Конец проявления 3D-вида орбиты после взлёта.</summary>
    public const double TakeoffFadeEnd = 0.70;

    /// <summary>Вычисляет кадр перехода по фазе ядра и прогрессу.</summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности (для Landed принудительно 1).</param>
    public static LandingTransitionFrame Evaluate(LandingPhase phase, double progress)
    {
        double p = double.IsFinite(progress) ? Math.Clamp(progress, 0.0, 1.0) : 0.0;
        if (phase == LandingPhase.None)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.Orbital,
                LandingStage.None,
                0.0,
                false,
                false,
                false,
                0.0,
                0.0,
                0.0,
                false,
                false);
        }

        if (phase == LandingPhase.Landed)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.Surface,
                LandingStage.Landed,
                1.0,
                false,
                false,
                true,
                0.0,
                0.0,
                1.0,
                true,
                false);
        }

        LandingStage stage = LandingPresentation.StageFor(phase, p);
        if (phase == LandingPhase.Descent)
        {
            return EvaluateDescent(p, stage);
        }

        return EvaluateTakeoff(p, stage);
    }

    /// <summary>Вычисляет кадр перехода по снимку посадки из ядра.</summary>
    /// <param name="landing">Снимок посадки.</param>
    public static LandingTransitionFrame Evaluate(LandingSnapshot landing)
    {
        ArgumentNullException.ThrowIfNull(landing);
        return Evaluate(landing.Phase, landing.Progress);
    }

    /// <summary>Доля атмосферы [0, 1] для фазы и прогресса (0 — космос, 1 — плотная атмосфера).</summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности.</param>
    public static double AtmosphereBlend(LandingPhase phase, double progress)
        => Evaluate(phase, progress).AtmosphereBlend01;

    private static LandingTransitionFrame EvaluateDescent(double p, LandingStage stage)
    {
        bool cancellable = LandingPresentation.IsCancellable(LandingPhase.Descent, p);
        double atmosphere = SmoothStep(LandingPresentation.ApproachEndProgress, LandingPresentation.EntryEndProgress, p);
        double shaderProgress = Clamp01((p - DescentShaderStart) / (1.0 - DescentShaderStart));
        if (p < DescentFadeInStart)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.Orbital,
                stage,
                p,
                false,
                false,
                false,
                0.0,
                0.0,
                atmosphere,
                true,
                cancellable);
        }

        if (p < DescentFadeInSwitch)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.Orbital,
                stage,
                p,
                false,
                false,
                false,
                0.0,
                SmoothStep(DescentFadeInStart, DescentFadeInSwitch, p),
                atmosphere,
                true,
                cancellable);
        }

        if (p < DescentFadeInEnd)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.DescentOverlay,
                stage,
                p,
                true,
                false,
                false,
                shaderProgress,
                1.0 - SmoothStep(DescentFadeInSwitch, DescentFadeInEnd, p),
                atmosphere,
                true,
                cancellable);
        }

        if (p < DescentTerrainFadeStart)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.DescentOverlay,
                stage,
                p,
                true,
                false,
                false,
                shaderProgress,
                0.0,
                atmosphere,
                true,
                cancellable);
        }

        if (p < DescentTerrainSwitch)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.DescentOverlay,
                stage,
                p,
                true,
                false,
                false,
                shaderProgress,
                SmoothStep(DescentTerrainFadeStart, DescentTerrainSwitch, p),
                atmosphere,
                true,
                cancellable);
        }

        if (p < DescentTerrainFadeEnd)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.TerrainOverlay,
                stage,
                p,
                false,
                true,
                false,
                0.0,
                1.0 - SmoothStep(DescentTerrainSwitch, DescentTerrainFadeEnd, p),
                atmosphere,
                true,
                cancellable);
        }

        return new LandingTransitionFrame(
            LandingRenderMode.TerrainOverlay,
            stage,
            p,
            false,
            true,
            false,
            0.0,
            SmoothStep(DescentTerrainFadeOutStart, 1.0, p),
            atmosphere,
            true,
            cancellable);
    }

    private static LandingTransitionFrame EvaluateTakeoff(double p, LandingStage stage)
    {
        double atmosphere = 1.0 - SmoothStep(LandingPresentation.AscentEndProgress, 1.0, p);
        double shaderProgress = Clamp01(1.0 - ((p - TakeoffDescentStart) / (TakeoffShaderEnd - TakeoffDescentStart)));
        if (p < TakeoffSurfaceEnd)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.Surface,
                stage,
                p,
                false,
                false,
                true,
                0.0,
                SmoothStep(0.0, TakeoffSurfaceEnd, p),
                atmosphere,
                true,
                false);
        }

        if (p < TakeoffDescentStart)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.DescentOverlay,
                stage,
                p,
                true,
                false,
                false,
                1.0,
                1.0 - SmoothStep(TakeoffSurfaceEnd, TakeoffDescentStart, p),
                atmosphere,
                true,
                false);
        }

        if (p < TakeoffFadeStart)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.DescentOverlay,
                stage,
                p,
                true,
                false,
                false,
                shaderProgress,
                0.0,
                atmosphere,
                true,
                false);
        }

        if (p < TakeoffShaderEnd)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.DescentOverlay,
                stage,
                p,
                true,
                false,
                false,
                shaderProgress,
                SmoothStep(TakeoffFadeStart, TakeoffShaderEnd, p),
                atmosphere,
                true,
                false);
        }

        if (p < TakeoffFadeEnd)
        {
            return new LandingTransitionFrame(
                LandingRenderMode.OrbitalReturn,
                stage,
                p,
                false,
                false,
                false,
                0.0,
                1.0 - SmoothStep(TakeoffShaderEnd, TakeoffFadeEnd, p),
                atmosphere,
                true,
                false);
        }

        return new LandingTransitionFrame(
            LandingRenderMode.Orbital,
            stage,
            p,
            false,
            false,
            false,
            0.0,
            0.0,
            atmosphere,
            true,
            false);
    }

    private static double SmoothStep(double edge0, double edge1, double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }

        double t = Clamp01((value - edge0) / (edge1 - edge0));
        return t * t * (3.0 - (2.0 * t));
    }

    private static double Clamp01(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}
