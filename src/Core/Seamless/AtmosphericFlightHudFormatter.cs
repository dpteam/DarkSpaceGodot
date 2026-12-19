using System;
using System.Globalization;

namespace DarkSpace.Core.Seamless;

/// <summary>Строки HUD реального полёта в атмосфере (русские, верхний регистр, для 640×480).</summary>
/// <param name="PhaseLine">Фаза и время полёта.</param>
/// <param name="AltitudeLine">Высота над рельефом и вертикальная скорость.</param>
/// <param name="SpeedLine">Скорость, угол траектории, тангаж и крен.</param>
/// <param name="AirLine">Среда: плотность, давление, температура и слой.</param>
/// <param name="HeatLine">Обшивка: температура, целостность, аблятор.</param>
/// <param name="LoadLine">Перегрузка и турбулентность.</param>
/// <param name="SiteLine">Площадка: расстояние, курс, LOD земли.</param>
/// <param name="WarningLine">Предупреждение (перегрев, разрушение, второй круг) или пустая строка.</param>
/// <param name="HintLine">Подсказка управления.</param>
public readonly record struct AtmosphericFlightHudLines(
    string PhaseLine,
    string AltitudeLine,
    string SpeedLine,
    string AirLine,
    string HeatLine,
    string LoadLine,
    string SiteLine,
    string WarningLine,
    string HintLine);

/// <summary>
/// Формирует строки HUD полёта в атмосфере из <see cref="AtmosphericFlightState"/>: чистая функция,
/// без движка и культуры системы (везде инвариантный формат).
/// </summary>
public static class AtmosphericFlightHudFormatter
{
    /// <summary>Строка подсказки управления для клавиатуры/геймпада (общая для всех пресетов).</summary>
    public const string ControlsHint =
        "МЫШЬ/СТИК — ТАНГАЖ · Q/E — КРЕН · SHIFT/CTRL — ТЯГА · G — ВТОРОЙ КРУГ";

    /// <summary>Собирает строки HUD для текущего состояния.</summary>
    /// <param name="state">Состояние полёта в атмосфере.</param>
    public static AtmosphericFlightHudLines Create(in AtmosphericFlightState state)
    {
        string phase = "ФАЗА: " + AtmosphericFlightPhases.Describe(state.Phase)
            + " · " + Format(state.TimeSeconds, "0.0") + " С";

        string altitude = "ВЫС " + FormatAltitude(state.AltitudeKm)
            + " · " + (state.VerticalSpeedMps >= 0.0 ? "СНИЖ " : "НАБОР ")
            + Format(Math.Abs(state.VerticalSpeedMps), "0") + " М/С · РЕЛЬЕФ " + Format(state.TerrainElevationKm * 1000.0, "0") + " М";

        string speed = "СКОР " + Format(state.SpeedMps, "0") + " М/С"
            + " · УГОЛ " + FormatSigned(state.FlightPathAngleDeg, "0")
            + "° · ТАНГАЖ " + FormatSigned(state.PitchDeg, "0")
            + "° · КРЕН " + FormatSigned(state.BankDeg, "0") + "°";

        string air = state.InAtmosphere
            ? "ВОЗДУХ " + Format(state.DensityKgM3, "0.000") + " КГ/М³"
                + " · " + Format(state.PressureKPa, "0.0") + " КПА"
                + " · " + Format(state.TemperatureK, "0") + " K"
                + " · " + LayerRu(state.Layer)
            : "ВАКУУМ: АТМОСФЕРЫ НЕТ";

        string heat = "ОБШИВКА " + Format(state.HullTemperatureK, "0") + " K"
            + " · ЦЕЛ " + Format(Math.Clamp(state.HullIntegrity01, 0.0, 1.0) * 100.0, "0") + "%"
            + " · АБЛЯТОР " + Format(Math.Max(0.0, state.AblatorMassKg), "0") + " КГ";

        string load = "ПЕРЕГРУЗКА " + Format(state.GForce, "0.0") + " G"
            + " · ТУРБУЛЕНТНОСТЬ " + Format(Math.Clamp(state.Turbulence01, 0.0, 1.0), "0.00")
            + " · НАПОР " + Format(state.DynamicPressureKPa, "0.0") + " КПА";

        string site = "ПЛОЩАДКА " + FormatDistance(state.DistanceToSiteKm)
            + " · КУРС " + Format(state.HeadingDeg, "0") + "°"
            + " · LOD " + (state.TerrainVisibleRadiusKm > 0.0
                ? (state.TerrainLodBand + 1) + "/" + state.TerrainLodBandCount
                : "—")
            + " · ЧАНКОВ " + state.TerrainChunkCount;

        return new AtmosphericFlightHudLines(
            phase,
            altitude,
            speed,
            air,
            heat,
            load,
            site,
            Warning(state),
            ControlsHint);
    }

    /// <summary>Предупреждение для HUD: разрушение, перегрев, второй круг или пустая строка.</summary>
    /// <param name="state">Состояние полёта в атмосфере.</param>
    public static string Warning(in AtmosphericFlightState state)
    {
        if (state.Phase == AtmosphericFlightPhase.Crashed || state.IsDestroyed)
        {
            return "КОРПУС РАЗРУШЕН";
        }

        if (state.IsOverheated)
        {
            return "ПЕРЕГРЕВ: ОТВЕРНИ НОС ОТ ПОТОКА И СБРОСЬ СКОРОСТЬ";
        }

        if (state.IsGoAround)
        {
            return "ВТОРОЙ КРУГ: НАБОР " + FormatAltitude(state.GoAroundTargetKm);
        }

        if (state.Phase == AtmosphericFlightPhase.Flare)
        {
            return "ВЫРАВНИВАНИЕ: ГАСИ СНИЖЕНИЕ, ДЕРЖИ КРЫЛЬЯ РОВНО";
        }

        if (state.TouchdownSpeedMps > 0.0 && AtmosphericFlightPhases.IsGrounded(state.Phase))
        {
            return "КАСАНИЕ " + Format(state.TouchdownSpeedMps, "0") + " М/С";
        }

        return string.Empty;
    }

    private static string FormatAltitude(double altitudeKm)
        => altitudeKm >= 1.0
            ? Format(altitudeKm, "0.00") + " КМ"
            : Format(altitudeKm * 1000.0, "0") + " М";

    private static string FormatDistance(double distanceKm)
        => distanceKm >= 1.0
            ? Format(distanceKm, "0.0") + " КМ"
            : Format(distanceKm * 1000.0, "0") + " М";

    private static string FormatSigned(double value, string format)
    {
        double safe = double.IsFinite(value) ? value : 0.0;
        string text = safe.ToString(format, CultureInfo.InvariantCulture);
        return safe >= 0.0 && text[0] != '-' ? "+" + text : text;
    }

    private static string Format(double value, string format)
        => (double.IsFinite(value) ? value : 0.0).ToString(format, CultureInfo.InvariantCulture);

    private static string LayerRu(DarkSpace.Core.Atmosphere.AtmosphereLayerKind layer) => layer switch
    {
        DarkSpace.Core.Atmosphere.AtmosphereLayerKind.Troposphere => "ТРОПОСФЕРА",
        DarkSpace.Core.Atmosphere.AtmosphereLayerKind.Stratosphere => "СТРАТОСФЕРА",
        DarkSpace.Core.Atmosphere.AtmosphereLayerKind.Mesosphere => "МЕЗОСФЕРА",
        DarkSpace.Core.Atmosphere.AtmosphereLayerKind.Thermosphere => "ТЕРМОСФЕРА",
        DarkSpace.Core.Atmosphere.AtmosphereLayerKind.Space => "КОСМОС",
        _ => "СЛОЙ ?",
    };
}
