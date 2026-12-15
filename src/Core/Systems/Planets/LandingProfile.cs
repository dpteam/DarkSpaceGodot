using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Systems.Planets;

/// <summary>Отсчёт снижения (Descent) в момент времени t: прогресс, высота и нагрев.</summary>
/// <param name="Progress">Доля timelines [0, 1] от 8 секунд.</param>
/// <param name="AltitudeAu">Высота над поверхностью площадки, AU.</param>
/// <param name="AltitudeKm">Высота над поверхностью площадки, км.</param>
/// <param name="EntryHeat">Нагрев обшивки [0, 1] (0 — вне атмосферного входа).</param>
public readonly record struct DescentSample(double Progress, double AltitudeAu, double AltitudeKm, double EntryHeat);

/// <summary>Отсчёт взлёта (Takeoff) в момент времени t: прогресс, высота и нагрев.</summary>
/// <param name="Progress">Доля timeline [0, 1] от 4 секунд.</param>
/// <param name="AltitudeAu">Высота над поверхностью площадки, AU.</param>
/// <param name="AltitudeKm">Высота над поверхностью площадки, км.</param>
/// <param name="EntryHeat">Нагрев обшивки (при взлёте всегда 0).</param>
public readonly record struct TakeoffSample(double Progress, double AltitudeAu, double AltitudeKm, double EntryHeat);

/// <summary>
/// Профиль детерминированной посадки/взлёта (автопилот ядра) и пороги контактных скоростей.
/// </summary>
/// <remarks>
/// <para>
/// При κ = 52 596 свободное падение у поверхности Земли (g = 0.1816 AU/с²) пересекает радиус
/// за √(2R/g) ≈ 0.022 с (1.3 тика), поэтому ручной ньютоновский заход на посадку при 60 Гц
/// физически неразрешим. Посадка — явная детерминированная последовательность ядра:
/// Descent 8 с (Approach 0–2 с, Entry 2–4 с, Descent 4–6.5 с, Touchdown 6.5–8 с),
/// Takeoff 4 с (Liftoff 0–1 с, Ascent 1–2.5 с, Exit 2.5–4 с до 40R).
/// </para>
/// <para>
/// Цены: посадка списывает 1.5 массы топлива сразу, взлёт — 2.5 массы; DockCommand требует
/// резерва ≥ 4.0 массы, чтобы после посадки всегда можно было взлететь.
/// </para>
/// </remarks>
public static class LandingProfile
{
    /// <summary>Длительность снижения, игровые секунды.</summary>
    public const double DescentDuration = 8.0;

    /// <summary>Длительность взлёта, игровые секунды.</summary>
    public const double TakeoffDuration = 4.0;

    /// <summary>Начало касания (Touchdown), с.</summary>
    public const double TouchdownStart = 6.5;

    /// <summary>Конец входа в атмосферу (Entry), с.</summary>
    public const double EntryEnd = 4.0;

    /// <summary>Конец захода (Approach), с.</summary>
    public const double ApproachEnd = 2.0;

    /// <summary>Высота начала атмосферного входа, км.</summary>
    public const double EntryAltitudeKm = 100.0;

    /// <summary>Высота конца снижения (начала выравнивания), км.</summary>
    public const double DescentAltitudeKm = 25.0;

    /// <summary>Высота выравнивания (flare), км.</summary>
    public const double FlareAltitudeKm = 1.5;

    /// <summary>Стоимость посадки (списывается при старте снижения), масса топлива (0.75 после топливного ребаланса).</summary>
    public const double LandingFuelCost = 0.75;

    /// <summary>Стоимость взлёта (списывается при старте взлёта), масса топлива (1.25 после топливного ребаланса).</summary>
    public const double TakeoffFuelCost = 1.25;

    /// <summary>Максимальная относительная скорость мягкого касания (авто-посадка), AU/с (≈ 1.42 км/с физ.).</summary>
    public const double MaxTouchdownSpeed = 5.0e-4;

    /// <summary>Максимальная радиальная скорость мягкого касания, AU/с.</summary>
    public const double MaxTouchdownRadialSpeed = 2.5e-4;

    /// <summary>Порог разрушения при ударе о планету: выше — разрушение, ниже — отскок, AU/с (≈ 14.2 км/с физ.).</summary>
    public const double CrashSpeed = 5.0e-3;

    /// <summary>Коэффициент нагрева обшивки при входе в атмосферу по типу планеты (0..1).</summary>
    /// <param name="type">Тип планеты.</param>
    public static double AtmosphereFactor(PlanetType type) => type switch
    {
        PlanetType.Oceanic => 0.8,
        PlanetType.Jungle => 0.8,
        PlanetType.Toxic => 0.9,
        PlanetType.Volcanic => 0.7,
        PlanetType.Exotic => 0.65,
        PlanetType.Radioactive => 0.6,
        PlanetType.Desert => 0.45,
        PlanetType.Rocky => 0.35,
        PlanetType.Ice => 0.25,
        PlanetType.GasGiant => 1.0,
        _ => 0.5,
    };

    /// <summary>
    /// Отсчёт снижения: высота по субфазам Approach [0,2), Entry [2,4), Descent [4,6.5),
    /// Touchdown [6.5,8]; высоты клампятся по h0; прогресс = t/8; нагрев — только для Entry.
    /// </summary>
    /// <param name="t">Время от начала снижения, с.</param>
    /// <param name="startClearanceAu">Начальная высота над площадкой, AU.</param>
    /// <param name="planetRadiusAu">Радиус планеты, AU (не используется в высотах, оставлен для симметрии API).</param>
    /// <param name="type">Тип планеты (атмосфера для нагрева).</param>
    public static DescentSample SampleDescent(double t, double startClearanceAu, double planetRadiusAu, PlanetType type)
    {
        double time = Math.Clamp(t, 0.0, DescentDuration);
        double u = time / DescentDuration;

        double h0 = Math.Max(0.0, startClearanceAu);
        double hEntry = Math.Min(h0, EntryAltitudeKm / ScaleModelV2.AuKm);
        double hDescent = Math.Min(hEntry, DescentAltitudeKm / ScaleModelV2.AuKm);
        double hFlare = Math.Min(hDescent, FlareAltitudeKm / ScaleModelV2.AuKm);

        double altitude;
        if (time < ApproachEnd)
        {
            altitude = Lerp(h0, hEntry, Smooth(time / ApproachEnd));
        }
        else if (time < EntryEnd)
        {
            altitude = Lerp(hEntry, hDescent, Smooth((time - ApproachEnd) / (EntryEnd - ApproachEnd)));
        }
        else if (time < TouchdownStart)
        {
            altitude = Lerp(hDescent, hFlare, Smooth((time - EntryEnd) / (TouchdownStart - EntryEnd)));
        }
        else
        {
            altitude = Lerp(hFlare, 0.0, Smooth((time - TouchdownStart) / (DescentDuration - TouchdownStart)));
        }

        double heat = 0.0;
        if (hEntry > hDescent)
        {
            double bump = SmoothStep(0.0, 0.22, u) * (1.0 - SmoothStep(0.55, 1.0, u));
            heat = Math.Clamp(AtmosphereFactor(type) * bump, 0.0, 1.0);
        }

        return new DescentSample(u, altitude, altitude * ScaleModelV2.AuKm, heat);
    }

    /// <summary>
    /// Отсчёт взлёта: Liftoff [0,1) 0→1.5 км, Ascent [1,2.5) 1.5→100 км, Exit [2.5,4] 100 км→39R;
    /// прогресс = t/4; нагрев = 0.
    /// </summary>
    /// <param name="t">Время от начала взлёта, с.</param>
    /// <param name="planetRadiusAu">Радиус планеты, AU (конечная высота 39R).</param>
    /// <param name="type">Тип планеты (не используется, оставлен для симметрии API).</param>
    public static TakeoffSample SampleTakeoff(double t, double planetRadiusAu, PlanetType type)
    {
        double time = Math.Clamp(t, 0.0, TakeoffDuration);
        double u = time / TakeoffDuration;

        double hLiftoff = FlareAltitudeKm / ScaleModelV2.AuKm;
        double hAscent = EntryAltitudeKm / ScaleModelV2.AuKm;
        double hExit = Math.Max(hAscent, 39.0 * Math.Max(0.0, planetRadiusAu));

        double altitude;
        if (time < 1.0)
        {
            altitude = Lerp(0.0, hLiftoff, Smooth(time));
        }
        else if (time < 2.5)
        {
            altitude = Lerp(hLiftoff, hAscent, Smooth((time - 1.0) / 1.5));
        }
        else
        {
            altitude = Lerp(hAscent, hExit, Smooth((time - 2.5) / 1.5));
        }

        return new TakeoffSample(u, altitude, altitude * ScaleModelV2.AuKm, 0.0);
    }

    private static double Smooth(double u)
    {
        double x = Math.Clamp(u, 0.0, 1.0);
        return x * x * (3.0 - (2.0 * x));
    }

    private static double SmoothStep(double edge0, double edge1, double x)
    {
        if (edge1 <= edge0)
        {
            return x >= edge1 ? 1.0 : 0.0;
        }

        return Smooth((x - edge0) / (edge1 - edge0));
    }

    private static double Lerp(double a, double b, double t) => a + ((b - a) * t);
}
