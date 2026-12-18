using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Landing;

/// <summary>
/// Правила стриминга/предсборки посадочного участка (без Godot): когда 3D-сцена поверхности должна
/// быть готова, чтобы стык «полёт ↔ площадка» не стоил ни одного кадра генерации.
/// </summary>
/// <remarks>
/// Раньше участок строился «под шторкой» на последних кадрах снижения (<c>progress ≥ 0.85</c>):
/// это работало только потому, что экран закрывала плотная дымка. Теперь дымка непрозрачной не
/// бывает (<see cref="LandingTransitionPolicy.MaxHazeOpacity"/>), поэтому участок обязан существовать
/// до первого кадра, где он виден (<see cref="LandingTransitionPolicy.DescentHandoffProgress"/>):
/// предсборка идёт в самом начале фазы <see cref="LandingPhase.Descent"/>, когда камера ещё в
/// 3D-мире полёта.
/// </remarks>
public static class LandingStreaming
{
    /// <summary>Прогресс Descent, с которого участок обязан быть готов (начало захода).</summary>
    public const double SurfacePrebuildProgress = 0.0;

    /// <summary>
    /// Нужно ли (до)строить 3D-сцену посадочного участка в этой фазе: всегда с первого кадра
    /// снижения — чтобы на стыке не было ни подвисания, ни «пустого» кадра.
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    public static bool ShouldPrebuildSurface(LandingPhase phase)
        => phase is LandingPhase.Descent or LandingPhase.Landed or LandingPhase.Takeoff;

    /// <summary>
    /// Достаточно ли прогресса фазы, чтобы участок считался предсобранным по правилу
    /// <see cref="SurfacePrebuildProgress"/> (для логов/диагностики захода).
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности [0, 1].</param>
    public static bool IsSurfacePrebuildDue(LandingPhase phase, double progress)
        => ShouldPrebuildSurface(phase)
            && (double.IsFinite(progress) ? progress >= SurfacePrebuildProgress : false);
}