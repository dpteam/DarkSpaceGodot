using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Реалистичная шкала звёздных систем V2 (вариант A+): <c>1 SU ≡ 1 AU</c> и сжатие времени κ.
/// </summary>
/// <remarks>
/// <para>
/// Длина — астрономические единицы (1 AU = 149 597 870.7 км, IAU 2012), время — игровые секунды,
/// гравитационные параметры — AU³/с². Один земной год (31 557 600 с) равен 600 игровым секундам,
/// поэтому κ = 365.25·86400 / 600 = 52 596. Кинематика согласована: скорость игры = κ · скорость СИ,
/// ускорение игры = κ² · ускорение СИ, μ игры = κ² · μ СИ. Законы Ньютона, Кеплера и Циолковского
/// выполняются точно в игровых единицах.
/// </para>
/// <para>
/// Отсюда μ☉ = 4π² AU³ / (600 с)² = 1.0966227112321509e-4 AU³/с². Массы звёзд и планет заданы
/// в массах Солнца; радиусы планет берутся из реальных километров по типу, плотность — по типу,
/// поэтому масса, μ, поверхностная гравитация и скорость убегания вычисляются, а не задаются случайно.
/// </para>
/// <para>
/// Отклонения от эскиза <c>docs/physics-fix-scale-landing.md</c> (в пользу физической корректности):
/// радиус чёрной дыры — 150 км в AU (в эскизе <c>Star()</c> терял множитель R☉ для компактных объектов);
/// <see cref="StationDockSpeedAu"/> = 0.05 км/с в физической эквивалентности, переведённые в AU/игровую
/// секунду (×κ), а не AU/физическую секунду; <see cref="MaxOrbit"/> = 40 AU (край системы Нептун/Койпер,
/// диапазон орбит 0.3–40 AU); <see cref="HillRadius"/> использует большую полуось (круговая оценка).
/// </para>
/// </remarks>
public static class ScaleModelV2
{
    /// <summary>Километров в одной астрономической единице (IAU 2012, точно).</summary>
    public const double AuKm = 149_597_870.7;

    /// <summary>Множитель сжатия времени κ: один земной год = 600 игровых секунд.</summary>
    public const double SecondsPerGameSecond = 52_596.0;

    /// <summary>Период землеподобной планеты на 1 AU вокруг G-звезды (игровые секунды).</summary>
    public const double EarthLikePeriodSeconds = 600.0;

    /// <summary>Гравитационный параметр Солнца μ☉ = 4π²·AU³ / (600 с)², AU³/с².</summary>
    public const double MuSun = 4.0 * Math.PI * Math.PI / (EarthLikePeriodSeconds * EarthLikePeriodSeconds);

    /// <summary>Радиус Солнца в километрах (средний, NASA).</summary>
    public const double SolarRadiusKm = 695_700.0;

    /// <summary>Радиус Солнца в AU (≈ 0.0046504673).</summary>
    public const double SolarRadiusAu = SolarRadiusKm / AuKm;

    /// <summary>Средний радиус Земли в километрах (6371.0 км).</summary>
    public const double EarthRadiusKm = 6_371.0;

    /// <summary>Средний радиус Земли в AU (≈ 4.2587505e-5).</summary>
    public const double EarthRadiusAu = EarthRadiusKm / AuKm;

    /// <summary>Экваториальный радиус Юпитера в километрах (71 492 км).</summary>
    public const double JupiterRadiusKm = 71_492.0;

    /// <summary>Радиус Юпитера в AU (≈ 4.7789450e-4).</summary>
    public const double JupiterRadiusAu = JupiterRadiusKm / AuKm;

    /// <summary>Отношение массы Земли к массе Солнца (GM⊕/GM☉).</summary>
    public const double EarthMassSolar = 3.0034896e-6;

    /// <summary>Масса Солнца в килограммах (для перевода плотностей в массы).</summary>
    public const double SolarMassKg = 1.98847e30;

    /// <summary>Гравитационный параметр Земли μ⊕ = μ☉·(M⊕/M☉), AU³/с².</summary>
    public const double MuEarth = MuSun * EarthMassSolar;

    /// <summary>Игровая «1 g»: поверхностная гравитация Земли μ⊕/R⊕² ≈ 0.1816013 AU/с² (≡ 9.82 м/с²).</summary>
    public const double StandardGravity = MuEarth / (EarthRadiusAu * EarthRadiusAu);

    /// <summary>Длина сглаживания гравитации, AU (150 км ≪ R⊕; вне тел ошибка поля пренебрежима).</summary>
    public const double GravitySoftening = 1.0e-6;

    /// <summary>Максимальная большая полуось орбиты планеты, AU (край системы).</summary>
    public const double MaxOrbit = 40.0;

    /// <summary>Минимальное отношение соседних больших полуосей (устойчивость по Хиллу).</summary>
    public const double MinOrbitRatio = 1.25;

    /// <summary>Максимальное отношение соседних больших полуосей до масштабирования под MaxOrbit.</summary>
    public const double MaxOrbitRatio = 2.1;

    /// <summary>Базовый коэффициент внутренней границы планетной системы: a_min ≥ 0.45·√(M★/M☉) AU.</summary>
    public const double InnerOrbitFactor = 0.45;

    /// <summary>Абсолютный минимум внутренней орбиты, AU (для компактных объектов).</summary>
    public const double InnerOrbitFloor = 0.01;

    /// <summary>Минимальная орбита станции в радиусах планеты-хозяина.</summary>
    public const double StationOrbitMinRadiusFactor = 1.25;

    /// <summary>Максимальная орбита станции в долях сферы Хилла планеты-хозяина.</summary>
    public const double StationOrbitMaxHillFactor = 0.5;

    /// <summary>Множитель орбиты станции для радиуса локального фрейма.</summary>
    public const double LocalFrameOrbitFactor = 2.5;

    /// <summary>Множитель радиуса планеты для радиуса локального фрейма.</summary>
    public const double LocalFramePlanetFactor = 8.0;

    /// <summary>Минимальная скорость подлёта у поверхности: v_floor = 0.05·R (1/с).</summary>
    public const double SurfaceFloorFactor = 0.05;

    /// <summary>Тормозное ускорение лимитера подлёта и суперкруиза, AU/с² (= F/m₀ корабля).</summary>
    public const double ApproachDecel = 0.0045;

    /// <summary>Радиус коридора посадки в радиусах планеты (DockCommand).</summary>
    public const double LandingApproachFactor = 40.0;

    /// <summary>Клиренс корпуса/шасси над поверхностью, км (20 м).</summary>
    public const double HullClearanceKm = 0.02;

    /// <summary>Клиренс корпуса/шасси над поверхностью, AU.</summary>
    public const double HullClearanceAu = HullClearanceKm / AuKm;

    /// <summary>Радиус станции, км (Coriolis ~2 км).</summary>
    public const double StationRadiusKm = 2.0;

    /// <summary>Радиус станции, AU (≈ 1.3369e-8).</summary>
    public const double StationRadiusAu = StationRadiusKm / AuKm;

    /// <summary>Док-зазор станции, км (0.25 км).</summary>
    public const double StationDockMarginKm = 0.25;

    /// <summary>Док-зазор станции, AU.</summary>
    public const double StationDockMarginAu = StationDockMarginKm / AuKm;

    /// <summary>Док-радиус станции (R_st + зазор = 2.25 км), AU.</summary>
    public const double StationDockRadiusAu = StationRadiusAu + StationDockMarginAu;

    /// <summary>Скорость у дока станции в физической эквивалентности, км/с.</summary>
    public const double StationDockSpeedKmPerSec = 0.05;

    /// <summary>Скорость у дока станции в AU/игровую секунду: 0.05 км/с × κ / AuKm ≈ 1.7577e-5.</summary>
    public const double StationDockSpeedAu = StationDockSpeedKmPerSec / AuKm * SecondsPerGameSecond;

    /// <summary>Радиус зоны guided capture станции, AU (7.5 млн км).</summary>
    public const double StationCaptureRadius = 0.05;

    /// <summary>Порог разрушения при ударе о станцию, AU/с (≈ 1.42 км/с физ.).</summary>
    public const double StationCrashSpeed = 0.0005;

    /// <summary>Минимальная посадочная скорость (справочно), км/с.</summary>
    public const double SurfaceMinSpeedKmPerSec = 0.05;

    /// <summary>Максимальная скорость суперкруиза, AU/с.</summary>
    public const double SupercruiseMaxSpeed = 1.0;

    /// <summary>Ускорение разгона/торможения суперкруиза, AU/с².</summary>
    public const double SupercruiseAcceleration = 4.0;

    /// <summary>
    /// Расход топлива в суперкруизе на полном газу, массы/с (0.01: полный бак 50 массы —
    /// 5000 с непрерывного полного газа; крейсерский ход автопилота на нулевом газе не тратит топливо).
    /// </summary>
    public const double SupercruiseFuelRate = 0.01;

    /// <summary>Нормированный зазор тормозного конверта для maxSpeed = 0.02 AU/с: v²/(2a) = 0.044444 AU.</summary>
    public const double BrakingEnvelopeClearance = 0.02 * 0.02 / (2.0 * ApproachDecel);

    /// <summary>Радиус звезды и её масса: (RadiusAu, MassSolar) по спектральному классу.</summary>
    /// <param name="star">Спектральный класс/тип звезды.</param>
    public static (double RadiusAu, double MassSolar) Star(SpectralClass star) => star switch
    {
        SpectralClass.O => (10.0 * SolarRadiusAu, 20.0),
        SpectralClass.B => (4.0 * SolarRadiusAu, 5.0),
        SpectralClass.A => (1.8 * SolarRadiusAu, 2.0),
        SpectralClass.F => (1.3 * SolarRadiusAu, 1.3),
        SpectralClass.G => (SolarRadiusAu, 1.0),
        SpectralClass.K => (0.78 * SolarRadiusAu, 0.75),
        SpectralClass.M => (0.35 * SolarRadiusAu, 0.4),
        SpectralClass.Binary => (1.2 * SolarRadiusAu, 1.6),
        SpectralClass.NeutronStar => (12.0 / AuKm, 1.4),
        SpectralClass.BlackHole => (150.0 / AuKm, 10.0),
        _ => (SolarRadiusAu, 1.0),
    };

    /// <summary>Радиус звезды в AU по спектральному классу.</summary>
    public static double StarRadius(SpectralClass star) => Star(star).RadiusAu;

    /// <summary>Масса звезды в массах Солнца по спектральному классу.</summary>
    public static double StarMassSolar(SpectralClass star) => Star(star).MassSolar;

    /// <summary>Гравитационный параметр звезды μ★ = (M★/M☉)·μ☉, AU³/с².</summary>
    public static double StarMu(SpectralClass star) => Star(star).MassSolar * MuSun;

    /// <summary>Поверхностная гравитация звезды μ★/R★², AU/с².</summary>
    public static double StarSurfaceGravity(SpectralClass star)
    {
        double radius = StarRadius(star);
        return StarMu(star) / (radius * radius);
    }

    /// <summary>Радиус (км) и плотность (кг/м³) планеты по её типу.</summary>
    /// <param name="type">Тип планеты.</param>
    public static (double RadiusKm, double DensityKgM3) Planet(PlanetType type) => type switch
    {
        PlanetType.GasGiant => (JupiterRadiusKm, 1240.0),
        PlanetType.Ice => (24_592.0, 1638.0),
        PlanetType.Oceanic => (EarthRadiusKm, 5514.0),
        PlanetType.Jungle => (7_008.0, 5200.0),
        PlanetType.Exotic => (7_645.0, 4800.0),
        PlanetType.Toxic => (6_052.0, 5240.0),
        PlanetType.Radioactive => (5_097.0, 5800.0),
        PlanetType.Volcanic => (4_460.0, 5200.0),
        PlanetType.Desert => (5_097.0, 4200.0),
        PlanetType.Rocky => (3_389.0, 3933.0),
        _ => (EarthRadiusKm, 5514.0),
    };

    /// <summary>Радиус планеты в AU по её типу.</summary>
    public static double PlanetRadiusAu(PlanetType type) => Planet(type).RadiusKm / AuKm;

    /// <summary>Плотность планеты, кг/м³.</summary>
    public static double PlanetDensityKgM3(PlanetType type) => Planet(type).DensityKgM3;

    /// <summary>Масса планеты в килограммах: M = ρ·(4/3)·π·R³.</summary>
    public static double PlanetMassKg(PlanetType type)
    {
        (double radiusKm, double density) = Planet(type);
        double radiusMeters = radiusKm * 1000.0;
        return density * (4.0 / 3.0) * Math.PI * radiusMeters * radiusMeters * radiusMeters;
    }

    /// <summary>Масса планеты в массах Солнца.</summary>
    public static double PlanetMassSolar(PlanetType type) => PlanetMassKg(type) / SolarMassKg;

    /// <summary>Гравитационный параметр планеты μ_p = μ☉·(M_p/M☉), AU³/с².</summary>
    public static double PlanetMu(PlanetType type) => MuSun * PlanetMassSolar(type);

    /// <summary>Поверхностная гравитация планеты g = μ_p/R², AU/с².</summary>
    public static double PlanetSurfaceGravity(PlanetType type)
    {
        double radius = PlanetRadiusAu(type);
        return PlanetMu(type) / (radius * radius);
    }

    /// <summary>Поверхностная гравитация планеты в земных g (g/g⊕).</summary>
    public static double PlanetSurfaceGravityG(PlanetType type)
        => PlanetSurfaceGravity(type) / StandardGravity;

    /// <summary>Скорость убегания с поверхности планеты √(2μ_p/R), AU/с.</summary>
    public static double PlanetEscapeSpeed(PlanetType type)
    {
        double radius = PlanetRadiusAu(type);
        return Math.Sqrt(2.0 * PlanetMu(type) / radius);
    }

    /// <summary>
    /// Радиус сферы Хилла планеты: R_H = a·∛(M_p / (3·M★)) (круговая оценка по большой полуоси).
    /// </summary>
    /// <param name="semiMajorAxisAu">Большая полуось орбиты планеты, AU.</param>
    /// <param name="planet">Тип планеты (определяет массу).</param>
    /// <param name="star">Спектральный класс звезды (определяет массу).</param>
    public static double HillRadius(double semiMajorAxisAu, PlanetType planet, SpectralClass star)
        => semiMajorAxisAu * Math.Cbrt(PlanetMassSolar(planet) / (3.0 * StarMassSolar(star)));

    /// <summary>Минимальная внутренняя граница орбит планет: max(10·R★, 0.01, 0.45·√(M★/M☉)) AU.</summary>
    public static double MinOrbitAu(SpectralClass star)
    {
        (double radius, double mass) = Star(star);
        return Math.Max(10.0 * radius, Math.Max(InnerOrbitFloor, InnerOrbitFactor * Math.Sqrt(mass)));
    }

    /// <summary>
    /// Большая полуось кеплеровой орбиты станции вокруг планеты-хозяина:
    /// a = clamp(∛(T²·μ_host/(4π²)), 1.25·R_host, 0.5·R_Hill).
    /// </summary>
    /// <param name="targetPeriodSeconds">Желаемый период, с.</param>
    /// <param name="hostMu">Гравитационный параметр планеты-хозяина, AU³/с².</param>
    /// <param name="hostRadiusAu">Радиус планеты-хозяина, AU.</param>
    /// <param name="hillRadiusAu">Радиус сферы Хилла планеты-хозяина, AU.</param>
    public static double StationOrbitRadius(double targetPeriodSeconds, double hostMu, double hostRadiusAu, double hillRadiusAu)
    {
        double cube = targetPeriodSeconds * targetPeriodSeconds * hostMu / (4.0 * Math.PI * Math.PI);
        double candidate = Math.Cbrt(cube);
        double min = StationOrbitMinRadiusFactor * hostRadiusAu;
        double max = Math.Max(min, StationOrbitMaxHillFactor * hillRadiusAu);
        return Math.Clamp(candidate, min, max);
    }

    /// <summary>Радиус локального фрейма планеты: max(2.5·a_станции, 8·R_планеты); 0 для a_станции — без станции.</summary>
    public static double LocalFrameRadius(double hostRadiusAu, double stationOrbitRadiusAu)
        => Math.Max(LocalFrameOrbitFactor * Math.Max(0.0, stationOrbitRadiusAu), LocalFramePlanetFactor * hostRadiusAu);

    /// <summary>Нормированный зазор тормозного конверта (c_norm = v²/(2·a)) для заданной максимальной скорости.</summary>
    public static double BrakingEnvelopeFor(double maxSpeed) => maxSpeed * maxSpeed / (2.0 * ApproachDecel);

    /// <summary>Переводит скорость AU/игровую секунду в физическую эквивалентность км/с.</summary>
    public static double PhysicalKmPerSecond(double auPerGameSecond)
        => auPerGameSecond / SecondsPerGameSecond * AuKm;

    /// <summary>Переводит ускорение AU/игровую секунду² в физическую эквивалентность м/с².</summary>
    public static double PhysicalMetersPerSecondSquared(double auPerGameSecond2)
        => auPerGameSecond2 / (SecondsPerGameSecond * SecondsPerGameSecond) * AuKm * 1000.0;

    /// <summary>Переводит километры в астрономические единицы.</summary>
    public static double KmToAu(double kilometers) => kilometers / AuKm;

    /// <summary>Переводит астрономические единицы в километры.</summary>
    public static double AuToKm(double au) => au * AuKm;
}
