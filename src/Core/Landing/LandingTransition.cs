using System;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Landing;

/// <summary>
/// Режим представления перехода «полёт ↔ поверхность»: какой 3D-мир является единственной
/// «картинкой планеты» в данный момент. Не зависит от Godot; используется <c>LandingOverlay</c>,
/// <c>SurfaceWorldView</c> и <c>SystemFlightView</c>.
/// </summary>
/// <remarks>
/// Отдельных полноэкранных 2D-пейзажей (шейдеров снижения/касания) больше нет: на всём протяжении
/// захода, касания, прогулки и взлёта показывается один и тот же 3D-мир — либо сцена полёта
/// (сфера планеты), либо 3D-сцена посадочной площадки (<c>SurfaceWorldView</c>) с той же палитрой,
/// сидом, солнцем и небом. Переключение между ними происходит ровно один раз в каждую сторону —
/// в фазе входа в атмосферу (Descent 0.25) и в начале выхода на орбиту (Takeoff 0.625) — под
/// атмосферной дымкой из палитры планеты, а не под пустой чёрной шторкой.
/// </remarks>
public enum LandingRenderMode
{
    /// <summary>3D-мир полёта: космос, орбита, планетарная сфера (до входа в атмосферу и после выхода на орбиту).</summary>
    Orbital = 0,

    /// <summary>3D-сцена посадочной площадки: снижение, касание, поверхность, ранний взлёт.</summary>
    Surface = 1,

    /// <summary>Возврат к 3D-миру полёта на взлёте (планета та же; кадр ещё под дымкой).</summary>
    OrbitalReturn = 2,
}

/// <summary>
/// Чистый кадр перехода посадки/взлёта: режим, видимость 3D-миров, высота посадочной камеры,
/// прозрачность атмосферной дымки и доля атмосферы. Единственный источник порогов для
/// <c>LandingOverlay</c>, <c>SurfaceWorldView</c> и <c>SystemFlightView</c>.
/// </summary>
/// <param name="Mode">Основной режим отображения (какой 3D-мир показывает планету).</param>
/// <param name="Stage">Стадия HUD/посадки.</param>
/// <param name="Progress01">Нормированный прогресс фазы [0, 1].</param>
/// <param name="SurfaceVisible">Показана ли 3D-сцена посадочной площадки.</param>
/// <param name="FlightWorldVisible">Показан ли 3D-мир полёта (сфера планеты, орбита, звёзды).</param>
/// <param name="SurfaceCamera01">Высота посадочной камеры: 0 — кокпит у площадки, 1 — высоко над площадкой (стык с полётом).</param>
/// <param name="HazeOpacity01">Прозрачность атмосферной дымки перехода [0, 1] (цвет — из палитры планеты).</param>
/// <param name="AtmosphereBlend01">Доля атмосферы [0, 1]: 0 — космос, 1 — плотная атмосфера/поверхность.</param>
/// <param name="InputLocked">Заблокирован ли ручной полётный ввод (автопилот/поверхность).</param>
/// <param name="Cancellable">Можно ли отменить заход на посадку.</param>
public readonly record struct LandingTransitionFrame(
    LandingRenderMode Mode,
    LandingStage Stage,
    double Progress01,
    bool SurfaceVisible,
    bool FlightWorldVisible,
    double SurfaceCamera01,
    double HazeOpacity01,
    double AtmosphereBlend01,
    bool InputLocked,
    bool Cancellable)
{
    /// <summary>Дымка полностью закрывает экран в этот кадр (3D-мир под ней можно не рисовать).</summary>
    public bool OverlayOpaque => HazeOpacity01 >= 1.0 - 1e-9;

    /// <summary>Дымка видна хотя бы частично (переходный кадр, а не пустая шторка).</summary>
    public bool HazeVisible => HazeOpacity01 > 1e-9;

    /// <summary>Нужно ли показывать 3D-сцену посадочного участка (она не скрыта под полной дымкой).</summary>
    public bool ShowsSurface3D => SurfaceVisible && !OverlayOpaque;

    /// <summary>Показывается ли 3D-мир полёта в этот кадр (он не скрыт под полной дымкой).</summary>
    public bool ShowsFlightWorld3D => FlightWorldVisible && !OverlayOpaque;
}

/// <summary>
/// Детерминированная политика переходов посадки/взлёта (без Godot): одна непрерывная 3D-планета
/// от захода до взлёта. Пороги стадий, стык «полёт ↔ 3D-площадка» и атмосферная дымка живут здесь,
/// поэтому представление и тесты остаются согласованными.
/// </summary>
/// <remarks>
/// Инварианты (проверяются unit-тестами):
/// <list type="bullet">
/// <item>в любой точке последовательности ровно один из миров (<see cref="LandingTransitionFrame.SurfaceVisible"/> /
/// <see cref="LandingTransitionFrame.FlightWorldVisible"/>) показывает планету;</item>
/// <item>стык «полёт → площадка» (Descent <see cref="DescentHandoffProgress"/>) и обратный стык
/// (Takeoff <see cref="TakeoffHandoffProgress"/>) приходятся на пик атмосферной дымки
/// (<see cref="LandingTransitionFrame.HazeOpacity01"/> = 1), поэтому подмена слоя не видна;</item>
/// <item>вне узких окон дымки (шириной ~1 с) дымка равна нулю: пустых затемнений и шторок нет;</item>
/// <item>высота посадочной камеры монотонно убывает на снижении (1 → 0) и монотонно растёт на взлёте
/// (0 → 1), в <see cref="LandingPhase.Landed"/> равна 0 (кокпит у площадки).</item>
/// </list>
/// </remarks>
public static class LandingTransitionPolicy
{
    /// <summary>Начало атмосферной дымки на входе в атмосферу (доля прогресса Descent).</summary>
    public const double DescentHazeStart = 0.20;

    /// <summary>
    /// Стык «3D-мир полёта → 3D-сцена площадки»: начало фазы Entry (2 с / 8 с = 0.25).
    /// Совпадает с концом окна отмены захода (<see cref="LandingPresentation.IsCancellable"/>).
    /// </summary>
    public const double DescentHandoffProgress = LandingPresentation.ApproachEndProgress;

    /// <summary>Конец проявления 3D-площадки из атмосферной дымки (доля прогресса Descent).</summary>
    public const double DescentHazeEnd = 0.345;

    /// <summary>Начало атмосферной дымки на взлёте (доля прогресса Takeoff).</summary>
    public const double TakeoffHazeStart = 0.56;

    /// <summary>
    /// Обратный стык «3D-площадка → 3D-мир полёта»: начало фазы Exit (2.5 с / 4 с = 0.625).
    /// </summary>
    public const double TakeoffHandoffProgress = LandingPresentation.AscentEndProgress;

    /// <summary>Конец проявления 3D-мира полёта из атмосферной дымки после взлёта (доля прогресса Takeoff).</summary>
    public const double TakeoffHazeEnd = 0.72;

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
                true,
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
                true,
                false,
                0.0,
                0.0,
                1.0,
                true,
                false);
        }

        LandingStage stage = LandingPresentation.StageFor(phase, p);
        return phase == LandingPhase.Descent
            ? EvaluateDescent(p, stage)
            : EvaluateTakeoff(p, stage);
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

    /// <summary>
    /// Высота посадочной камеры [0, 1] для фазы и прогресса: 0 — кокпит у площадки, 1 — верхняя
    /// точка захода/взлёта (стык с 3D-миром полёта).
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности.</param>
    public static double SurfaceCamera(LandingPhase phase, double progress)
        => Evaluate(phase, progress).SurfaceCamera01;

    private static LandingTransitionFrame EvaluateDescent(double p, LandingStage stage)
    {
        bool cancellable = LandingPresentation.IsCancellable(LandingPhase.Descent, p);
        // Атмосфера сгущается к входу (0.18..0.30) и остаётся плотной до касания.
        double atmosphere = SmoothStep(DescentHazeStart - 0.02, DescentHazeEnd - 0.045, p);
        if (p < DescentHandoffProgress)
        {
            // Заход: 3D-мир полёта (та же планета, что и на площадке); к стыку проявляется дымка.
            double haze = SmoothStep(DescentHazeStart, DescentHandoffProgress, p);
            return new LandingTransitionFrame(
                LandingRenderMode.Orbital,
                stage,
                p,
                false,
                true,
                1.0,
                haze,
                atmosphere,
                true,
                cancellable);
        }

        // Вход в атмосферу и далее: 3D-сцена площадки, камера плавно опускается к кокпиту.
        double camera = Clamp01((1.0 - p) / (1.0 - DescentHandoffProgress));
        double hazeOut = 1.0 - SmoothStep(DescentHandoffProgress, DescentHazeEnd, p);
        return new LandingTransitionFrame(
            LandingRenderMode.Surface,
            stage,
            p,
            true,
            false,
            camera,
            hazeOut,
            atmosphere,
            true,
            cancellable);
    }

    private static LandingTransitionFrame EvaluateTakeoff(double p, LandingStage stage)
    {
        double atmosphere = 1.0 - SmoothStep(TakeoffHazeStart - 0.01, TakeoffHazeEnd - 0.04, p);
        if (p < TakeoffHandoffProgress)
        {
            // Отрыв и набор высоты: та же 3D-площадка, камера поднимается; к стыку — дымка.
            double camera = Clamp01(p / TakeoffHandoffProgress);
            double haze = SmoothStep(TakeoffHazeStart, TakeoffHandoffProgress, p);
            return new LandingTransitionFrame(
                LandingRenderMode.Surface,
                stage,
                p,
                true,
                false,
                camera,
                haze,
                atmosphere,
                true,
                false);
        }

        // Выход на орбиту: 3D-мир полёта (планета та же), дымка рассеивается.
        double hazeOut = 1.0 - SmoothStep(TakeoffHandoffProgress, TakeoffHazeEnd, p);
        LandingRenderMode mode = hazeOut > 1e-9 ? LandingRenderMode.OrbitalReturn : LandingRenderMode.Orbital;
        return new LandingTransitionFrame(
            mode,
            stage,
            p,
            false,
            true,
            1.0,
            hazeOut,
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
