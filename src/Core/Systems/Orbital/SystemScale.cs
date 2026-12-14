using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Фасад шкалы звёздной системы V2: реальные размеры в AU, единая точка истины для модели и рендера.
/// </summary>
/// <remarks>
/// <para>
/// Начиная с V2 (вариант A+ плана <c>docs/physics-fix-scale-landing.md</c>) 1 SU ≡ 1 AU, а все
/// физические величины (радиусы, гравитационные параметры, гравитация поверхностей) считаются
/// в <see cref="ScaleModelV2"/>. Имена сохранены для совместимости слоёв представления:
/// <see cref="StarRadius"/> возвращает радиус в AU, <see cref="PlanetRadius"/> — радиус в AU,
/// <see cref="GravitationalParameter"/> — μ★ в AU³/с².
/// </para>
/// <para>
/// Единицы: длина — AU, время — игровые секунды, μ — AU³/с², масса — массы Солнца.
/// </para>
/// </remarks>
public static class SystemScale
{
    /// <summary>Длина сглаживания гравитации, AU (1e-6 AU = 150 км ≪ R⊕).</summary>
    public const double GravitySoftening = ScaleModelV2.GravitySoftening;

    /// <summary>Зазор между поверхностью планеты и корпусом/шасси (HullClearance, AU = 20 м).</summary>
    public const double DockingMargin = ScaleModelV2.HullClearanceAu;

    /// <summary>Радиус станции, AU (2 км ≈ 1.3369e-8 AU).</summary>
    public const double StationRadius = ScaleModelV2.StationRadiusAu;

    /// <summary>Док-зазор станции, AU (0.25 км).</summary>
    public const double StationDockMargin = ScaleModelV2.StationDockMarginAu;

    /// <summary>Максимальная большая полуось орбиты планеты, AU (край системы).</summary>
    public const double MaxOrbit = ScaleModelV2.MaxOrbit;

    /// <summary>Тормозное ускорение лимитера подлёта, AU/с² (= F/m₀ корабля по умолчанию).</summary>
    public const double ApproachDecel = ScaleModelV2.ApproachDecel;

    /// <summary>Номинальная внутренняя граница орбит планет G-звезды (0.45 AU, Меркурий-подобная зона).</summary>
    public static readonly double InnerOrbit = ScaleModelV2.MinOrbitAu(SpectralClass.G);

    /// <summary>Радиус звезды по спектральному классу, AU (G ≈ 0.0046505 AU).</summary>
    /// <param name="star">Спектральный класс/тип звезды.</param>
    public static double StarRadius(SpectralClass star) => ScaleModelV2.StarRadius(star);

    /// <summary>Радиус планеты по её типу, AU (Earth-like ≈ 4.2588e-5 AU, Jupiter ≈ 4.7789e-4 AU).</summary>
    /// <param name="type">Тип планеты.</param>
    public static double PlanetRadius(PlanetType type) => ScaleModelV2.PlanetRadiusAu(type);

    /// <summary>Гравитационный параметр звезды μ★ = (M★/M☉)·μ☉, AU³/с².</summary>
    /// <param name="star">Спектральный класс/тип звезды.</param>
    public static double GravitationalParameter(SpectralClass star) => ScaleModelV2.StarMu(star);

    /// <summary>Радиус локального фрейма планеты: max(2.5·a_станции, 8·R_планеты).</summary>
    /// <param name="planetRadius">Радиус планеты, AU.</param>
    /// <param name="stationOrbitRadius">Большая полуось орбиты станции вокруг планеты, AU (0 — станции нет).</param>
    public static double LocalFrameRadius(double planetRadius, double stationOrbitRadius = 0.0)
        => ScaleModelV2.LocalFrameRadius(planetRadius, stationOrbitRadius);
}
