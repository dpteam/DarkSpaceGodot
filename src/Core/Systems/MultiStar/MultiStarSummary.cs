using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Сборка PS1-совместимой текстовой сводки кратной системы (без ассетов и движка).
/// </summary>
/// <remarks>
/// Строки формируются в инвариантной культуре и детерминированы; цвета задаются фиксированной
/// палитрой <see cref="MultiStarPaletteColor"/>, которую панель отображает без внешних ресурсов.
/// </remarks>
public static class MultiStarSummary
{
    /// <summary>Окно поиска ближайшего затмения в сводке/карточке, с (2 юлианских года).</summary>
    public const double SummaryEclipseWindowSeconds = 2.0 * MultiStarCatalog.JulianYearSeconds;

    /// <summary>Человекочитаемое название конфигурации иерархии.</summary>
    /// <param name="kind">Конфигурация.</param>
    public static string ConfigurationLabel(MultiStarHierarchyKind kind) => kind switch
    {
        MultiStarHierarchyKind.Binary => "ДВОЙНАЯ",
        MultiStarHierarchyKind.TrinaryChain => "ТРОЙНАЯ",
        MultiStarHierarchyKind.QuadrupleDoublePair => "ЧЕТВЕРНАЯ 2+2",
        MultiStarHierarchyKind.QuadrupleChain => "ЧЕТВЕРНАЯ ЦЕПОЧКА",
        MultiStarHierarchyKind.QuintuplePairPlusTrinary => "ПЯТЕРНАЯ ПАРА+ТРОЙНАЯ",
        MultiStarHierarchyKind.QuintupleChain => "ПЯТЕРНАЯ ЦЕПОЧКА",
        _ => "НЕИЗВЕСТНАЯ",
    };

    /// <summary>Название типа события расписания.</summary>
    /// <param name="kind">Тип события.</param>
    public static string EventKindLabel(EclipseEventKind kind) => kind switch
    {
        EclipseEventKind.Primary => "ОСНОВНОЕ ЗАТМЕНИЕ",
        EclipseEventKind.Secondary => "ВТОРИЧНОЕ ЗАТМЕНИЕ",
        EclipseEventKind.PlanetTransit => "ТРАНЗИТ ПЛАНЕТЫ",
        _ => "СОБЫТИЕ",
    };

    /// <summary>Цвет палитры, ближайший к цвету звезды (PS1-квантование).</summary>
    /// <param name="star">Звезда.</param>
    public static MultiStarPaletteColor StarPaletteColor(MultiStarStar star)
    {
        ArgumentNullException.ThrowIfNull(star);
        uint rgb = star.ColorRgb != 0 || star.TemperatureK <= 0.0
            ? star.ColorRgb
            : MultiStarCatalog.TemperatureToRgb(star.TemperatureK);
        if (rgb == 0)
        {
            return MultiStarPaletteColor.DarkGray;
        }

        return MultiStarPalette.Nearest(rgb);
    }

    /// <summary>
    /// Строит PS1-сводку системы. Если отчёт/расписание не переданы, они вычисляются детерминированно.
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="report">Отчёт устойчивости (необязательно).</param>
    /// <param name="events">Расписание затмений (необязательно).</param>
    /// <param name="lighting">Сводка освещения (необязательно).</param>
    /// <returns>Сводка для панели/подсказок.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static MultiStarDisplaySummary Build(
        MultiStarSystem system,
        MultiStarStabilityReport? report = null,
        IReadOnlyList<MultiStarEclipseEvent>? events = null,
        MultiStarLightingSummary? lighting = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        report ??= MultiStarStability.Validate(system);
        events ??= MultiStarEclipses.ComputeSchedule(system, 0.0, SummaryEclipseWindowSeconds, 32);

        string notation = system.HierarchyNotation;
        var summary = new MultiStarDisplaySummary
        {
            Title = "КРАТНАЯ СИСТЕМА " + notation,
            Subtitle = string.Create(
                CultureInfo.InvariantCulture,
                $"{ConfigurationLabel(system.HierarchyKind)} · {system.StarCount} СВЕТИЛ · M {system.TotalMassSolar:0.00} M☉ · L {system.TotalLuminositySolar:0.000} L☉"),
            HierarchyNotation = notation,
            StarCount = system.StarCount,
            AccentColor = report.HasErrors || !report.IsStable
                ? MultiStarPaletteColor.Red
                : (report.WarningCount > 0 ? MultiStarPaletteColor.Yellow : MultiStarPaletteColor.Cyan),
            StabilityText = string.Create(
                CultureInfo.InvariantCulture,
                $"{(report.IsStable ? "УСТОЙЧИВА" : "НЕУСТОЙЧИВА")} · предупр. {report.WarningCount} · инфо {report.InfoCount} · ошибок {report.ErrorCount}"),
        };

        summary.Lines.Add(new MultiStarSummaryLine
        {
            Text = "ИЕРАРХИЯ: " + notation + " · " + ConfigurationLabel(system.HierarchyKind),
            Color = MultiStarPaletteColor.Cyan,
        });

        for (int i = 0; i < system.Stars.Count; i++)
        {
            MultiStarStar star = system.Stars[i];
            summary.Lines.Add(new MultiStarSummaryLine
            {
                Text = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{star.Id} {star.SpectralLabel} · {star.MassSolar:0.00} M☉ · {star.RadiusSolar:0.###} R☉ · {star.TemperatureK:0} K · L {FormatLuminosity(star.LuminositySolar)}"),
                Color = StarPaletteColor(star),
            });
        }

        for (int i = 0; i < system.Orbits.Count; i++)
        {
            MultiStarOrbit orbit = system.Orbits[i];
            summary.Lines.Add(new MultiStarSummaryLine
            {
                Text = string.Create(
                    CultureInfo.InvariantCulture,
                    $"ОРБИТА {orbit.Id} · a {orbit.SemiMajorAxisAu:0.####} а.е. · e {orbit.Eccentricity:0.###} · P {FormatPeriod(orbit.PeriodYears)} · i {orbit.InclinationRadians * 180.0 / Math.PI:0.#}° · b1 {orbit.PrimaryBarycenterRadiusAu:0.####} / b2 {orbit.SecondaryBarycenterRadiusAu:0.####} а.е."),
                Color = orbit.IsEclipsingCandidate ? MultiStarPaletteColor.Yellow : MultiStarPaletteColor.LightBlue,
            });
        }

        MultiStarPaletteColor zoneColor = MultiStarPaletteColor.Green;
        string habitableText = HabitableZoneText(system);
        summary.HabitableZoneText = habitableText;
        summary.Lines.Add(new MultiStarSummaryLine
        {
            Text = "ГАБИТАЛЬНЫЕ ЗОНЫ: " + habitableText,
            Color = zoneColor,
        });

        MultiStarEclipseEvent? next = FindNextEvent(events, 0.0);
        summary.NextEclipseText = FormatNextEclipse(next);
        summary.Lines.Add(new MultiStarSummaryLine
        {
            Text = "ЗАТМЕНИЯ: " + summary.NextEclipseText,
            Color = next is null ? MultiStarPaletteColor.DarkGray : MultiStarPaletteColor.Orange,
        });

        if (lighting is not null)
        {
            summary.Lines.Add(new MultiStarSummaryLine
            {
                Text = string.Create(
                    CultureInfo.InvariantCulture,
                    $"СВЕТ: поток {lighting.TotalRelativeFlux:0.####} S⊕ · доминирует {DominantLabel(system, lighting.DominantStarIndex)}"),
                Color = MultiStarPaletteColor.Yellow,
            });
        }

        summary.Lines.Add(new MultiStarSummaryLine
        {
            Text = "УСТОЙЧИВОСТЬ: " + summary.StabilityText,
            Color = report.IsStable ? MultiStarPaletteColor.Green : MultiStarPaletteColor.Red,
        });

        return summary;
    }

    /// <summary>Находит первое событие с пиком не раньше указанного времени (или <see langword="null"/>).</summary>
    /// <param name="events">Расписание событий.</param>
    /// <param name="timeSeconds">Порог времени, с.</param>
    public static MultiStarEclipseEvent? FindNextEvent(IReadOnlyList<MultiStarEclipseEvent> events, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(events);
        for (int i = 0; i < events.Count; i++)
        {
            if (events[i].PeakSeconds >= timeSeconds)
            {
                return events[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Текст о ближайшем затмении системы начиная с указанного времени (окно сводки — 2 года).
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="sinceSeconds">Начало окна, с.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static string NextEclipseText(MultiStarSystem system, double sinceSeconds = 0.0)
    {
        ArgumentNullException.ThrowIfNull(system);
        List<MultiStarEclipseEvent> events = MultiStarEclipses.ComputeSchedule(
            system,
            sinceSeconds,
            SummaryEclipseWindowSeconds,
            8);
        return FormatNextEclipse(FindNextEvent(events, sinceSeconds));
    }

    private static string FormatNextEclipse(MultiStarEclipseEvent? next)
    {
        if (next is null)
        {
            return "в ближайшие 2 года нет";
        }

        double days = next.PeakSeconds / 86_400.0;
        double hours = next.DurationSeconds / 3_600.0;
        string target = next.Kind == EclipseEventKind.PlanetTransit
            ? "звезда " + next.BackStarIndex.ToString(CultureInfo.InvariantCulture)
            : next.OrbitId;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{EventKindLabel(next.Kind)} {target} · через {days:0.0} сут · длит. {hours:0.0} ч · спад {next.DimmingFraction * 100.0:0.0}%");
    }

    private static string DominantLabel(MultiStarSystem system, int starIndex)
    {
        if (starIndex < 0 || starIndex >= system.Stars.Count)
        {
            return "—";
        }

        MultiStarStar star = system.Stars[starIndex];
        return star.Id + " " + star.SpectralLabel;
    }

    /// <summary>
    /// Компактный текст о габитальных зонах системы (пустые зоны пропускаются).
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static string HabitableZoneText(MultiStarSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        var parts = new List<string>();
        for (int i = 0; i < system.Zones.Count; i++)
        {
            MultiStarPlanetZone zone = system.Zones[i];
            if (!zone.HasHabitableZone)
            {
                continue;
            }

            string state = zone.HabitableZoneFullyStable
                ? "устойчива"
                : (zone.HabitableZonePartiallyStable ? "частично" : "вне зоны");
            parts.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{zone.Label} {zone.HabitableZoneInnerAu:0.00}–{zone.HabitableZoneOuterAu:0.00} а.е. ({state})"));
        }

        return parts.Count == 0 ? "нет светящих звёзд" : string.Join("; ", parts);
    }

    private static string FormatLuminosity(double luminosity)
    {
        if (luminosity <= 0.0)
        {
            return "0";
        }

        return luminosity >= 100.0
            ? luminosity.ToString("0", CultureInfo.InvariantCulture)
            : luminosity.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static string FormatPeriod(double years)
    {
        if (years < 1.0)
        {
            double days = years * 365.25;
            return string.Create(CultureInfo.InvariantCulture, $"{days:0.##} сут");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{years:0.###} лет");
    }
}
