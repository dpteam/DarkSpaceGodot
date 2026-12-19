using System;
using System.Globalization;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Готовая краткая сводка кратной системы для карточки карты/подсказки: иерархия, свет, зоны,
/// затмения и устойчивость в виде строк, уже квантованных в PS1-палитру.
/// </summary>
/// <remarks>
/// Отдельный производный слой: строится из <see cref="MultiStarSystem"/> и не зависит от симуляции,
/// поэтому его можно кэшировать в UI и пересчитывать только при смене выбранной системы.
/// Строки формируются в инвариантной культуре и детерминированы.
/// </remarks>
public sealed class MultiStarMapInfo
{
    /// <summary>Число светил.</summary>
    public int StarCount { get; init; }

    /// <summary>Иерархическая запись, например ((AB)C).</summary>
    public string Notation { get; init; } = string.Empty;

    /// <summary>Название конфигурации (ДВОЙНАЯ, ТРОЙНАЯ, ...).</summary>
    public string ConfigurationLabel { get; init; } = string.Empty;

    /// <summary>Подпись доминирующей звезды («A G2V»).</summary>
    public string DominantStarLabel { get; init; } = string.Empty;

    /// <summary>Полная масса системы, M☉.</summary>
    public double TotalMassSolar { get; init; }

    /// <summary>Полная светимость системы, L☉.</summary>
    public double TotalLuminositySolar { get; init; }

    /// <summary>Текст о габитальных зонах.</summary>
    public string ZoneText { get; init; } = string.Empty;

    /// <summary>Текст о ближайшем затмении.</summary>
    public string EclipseText { get; init; } = string.Empty;

    /// <summary>Одна строка про устойчивость и число предупреждений.</summary>
    public string StabilityText { get; init; } = string.Empty;

    /// <summary>Истина, если нет предупреждений уровня Warning/Error.</summary>
    public bool IsStable { get; init; }

    /// <summary>Есть ли ошибки устойчивости.</summary>
    public bool HasErrors { get; init; }

    /// <summary>Основной цвет сводки в палитре PS1.</summary>
    public MultiStarPaletteColor AccentColor { get; init; } = MultiStarPaletteColor.Cyan;

    /// <summary>
    /// Строит сводку для карточки. Затмения можно отключить (<paramref name="includeEclipses"/> = false)
    /// для дешёвого отображения в кадре; тогда <see cref="EclipseText"/> остаётся пустым.
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="includeEclipses">Считать ли ближайшее затмение (по умолчанию да).</param>
    /// <param name="timeSeconds">Начало окна затмений, с.</param>
    /// <returns>Сводка для карточки карты.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static MultiStarMapInfo Describe(MultiStarSystem system, bool includeEclipses = true, double timeSeconds = 0.0)
    {
        ArgumentNullException.ThrowIfNull(system);
        MultiStarStabilityReport report = MultiStarStability.Validate(system);
        int dominantIndex = DominantStarIndex(system);
        string dominant = dominantIndex >= 0
            ? system.Stars[dominantIndex].Id + " " + system.Stars[dominantIndex].SpectralLabel
            : "—";

        return new MultiStarMapInfo
        {
            StarCount = system.StarCount,
            Notation = system.HierarchyNotation,
            ConfigurationLabel = MultiStarSummary.ConfigurationLabel(system.HierarchyKind),
            DominantStarLabel = dominant,
            TotalMassSolar = system.TotalMassSolar,
            TotalLuminositySolar = system.TotalLuminositySolar,
            ZoneText = MultiStarSummary.HabitableZoneText(system),
            EclipseText = includeEclipses ? MultiStarSummary.NextEclipseText(system, timeSeconds) : string.Empty,
            StabilityText = string.Create(
                CultureInfo.InvariantCulture,
                $"{(report.IsStable ? "устойчива" : "неустойчива")} · предупр. {report.WarningCount} · ошибок {report.ErrorCount}"),
            IsStable = report.IsStable,
            HasErrors = report.HasErrors,
            AccentColor = report.HasErrors || !report.IsStable
                ? MultiStarPaletteColor.Red
                : (report.WarningCount > 0 ? MultiStarPaletteColor.Yellow : MultiStarPaletteColor.Cyan),
        };
    }

    /// <summary>Индекс самой яркой звезды системы (−1, если светящих звёзд нет).</summary>
    /// <param name="system">Кратная система.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static int DominantStarIndex(MultiStarSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        int index = -1;
        double best = 0.0;
        for (int i = 0; i < system.Stars.Count; i++)
        {
            double luminosity = system.Stars[i].LuminositySolar;
            if (luminosity > best)
            {
                best = luminosity;
                index = i;
            }
        }

        return index;
    }
}