namespace DarkSpace.Core.Simulation;

/// <summary>Наблюдаемое состояние посадки/взлёта в снимке мира.</summary>
/// <remarks>
/// Инварианты: <see cref="LandingPhase.None"/> — <see cref="BodyIndex"/> = −1 и остальные поля нулевые;
/// <see cref="LandingPhase.Descent"/>/<see cref="LandingPhase.Takeoff"/> — DockedBodyIndex = −1,
/// DockedStation = false, BodyIndex ≥ 0, Progress ∈ [0,1], AltitudeKm ≥ 0, EntryHeat ∈ [0,1];
/// <see cref="LandingPhase.Landed"/> — DockedBodyIndex = BodyIndex ≥ 0, Progress = 1, AltitudeKm = 0,
/// EntryHeat = 0, скорость и GForce = 0, SurfaceGravityG = PlanetData.Gravity.
/// </remarks>
/// <param name="Phase">Фаза посадки/взлёта.</param>
/// <param name="BodyIndex">Индекс планеты, либо -1 для None.</param>
/// <param name="Progress">Прогресс последовательности [0, 1] (Descent: t/8, Takeoff: t/4, Landed: 1).</param>
/// <param name="AltitudeKm">Высота над площадкой, км.</param>
/// <param name="EntryHeat">Нагрев обшивки [0, 1] (только Descent/Entry).</param>
/// <param name="SiteLatitudeDeg">Широта площадки, градусы.</param>
/// <param name="SiteLongitudeDeg">Долгота площадки, градусы.</param>
/// <param name="SiteHeadingDeg">Курс площадки, градусы.</param>
/// <param name="SiteKind">Тип площадки.</param>
/// <param name="SiteSeed">Сид площадки.</param>
/// <param name="SurfaceGravityG">Гравитация поверхности планеты в земных g.</param>
public sealed record LandingSnapshot(
    LandingPhase Phase,
    int BodyIndex,
    double Progress,
    double AltitudeKm,
    double EntryHeat,
    double SiteLatitudeDeg,
    double SiteLongitudeDeg,
    double SiteHeadingDeg,
    LandingSiteKind SiteKind,
    ulong SiteSeed,
    double SurfaceGravityG)
{
    /// <summary>Пустое состояние посадки (корабль не садится и не взлетает).</summary>
    public static LandingSnapshot None => new(
        LandingPhase.None,
        -1,
        0.0,
        0.0,
        0.0,
        0.0,
        0.0,
        0.0,
        LandingSiteKind.OpenGround,
        0UL,
        0.0);
}
