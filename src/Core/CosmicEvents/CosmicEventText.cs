using System;
using System.Globalization;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Тексты космических событий для журнала, новостей, сканера и HUD.
/// </summary>
/// <remarks>
/// Все строки детерминированы: форматирование идёт в <see cref="CultureInfo.InvariantCulture"/>,
/// без обращения к текущей культуре, времени и локали. Поэтому журнал и новости совпадают
/// в одиночной игре, кооперативе и тестах.
/// </remarks>
public static class CosmicEventText
{
    /// <summary>Подпись редкости.</summary>
    /// <param name="rarity">Редкость.</param>
    public static string RarityLabel(CosmicEventRarity rarity) => rarity switch
    {
        CosmicEventRarity.Common => "ОБЫЧНОЕ",
        CosmicEventRarity.Uncommon => "НЕЧАСТОЕ",
        CosmicEventRarity.Rare => "РЕДКОЕ",
        CosmicEventRarity.Epic => "ЭПИЧЕСКОЕ",
        _ => "ЛЕГЕНДАРНОЕ",
    };

    /// <summary>Подпись категории.</summary>
    /// <param name="category">Категория.</param>
    public static string CategoryLabel(CosmicEventCategory category) => category switch
    {
        CosmicEventCategory.BlackHole => "ЧЁРНЫЕ ДЫРЫ",
        CosmicEventCategory.Stellar => "ЗВЁЗДЫ",
        CosmicEventCategory.GammaRay => "ГАММА-ВСПЛЕСКИ",
        CosmicEventCategory.Collision => "СТОЛКНОВЕНИЯ",
        CosmicEventCategory.Planetary => "ПЛАНЕТЫ",
        CosmicEventCategory.Pulsar => "ПУЛЬСАРЫ",
        CosmicEventCategory.Wanderer => "СТРАННИКИ",
        CosmicEventCategory.Civilization => "ЦИВИЛИЗАЦИЯ",
        CosmicEventCategory.Social => "ОБЩЕСТВО",
        CosmicEventCategory.Solar => "АКТИВНОСТЬ ЗВЕЗДЫ",
        CosmicEventCategory.Anomaly => "АНОМАЛИИ",
        CosmicEventCategory.Wormhole => "ЧЕРВОТОЧИНЫ",
        _ => "ТИШИНА",
    };

    /// <summary>Подпись масштаба.</summary>
    /// <param name="scale">Масштаб.</param>
    public static string ScaleLabel(CosmicEventScale scale) => scale switch
    {
        CosmicEventScale.Body => "ТЕЛО",
        CosmicEventScale.System => "СИСТЕМА",
        CosmicEventScale.Sector => "СЕКТОР",
        CosmicEventScale.Galaxy => "ГАЛАКТИКА",
        _ => "ВСЕЛЕННАЯ",
    };

    /// <summary>Подпись фазы события.</summary>
    /// <param name="phase">Фаза.</param>
    public static string PhaseLabel(CosmicEventPhase phase) => phase switch
    {
        CosmicEventPhase.Awaiting => "ОЖИДАНИЕ",
        CosmicEventPhase.BuildUp => "РАЗВИТИЕ",
        CosmicEventPhase.Peak => "ПИК",
        CosmicEventPhase.Decay => "СПАД",
        _ => "ПОСЛЕДСТВИЯ",
    };

    /// <summary>Подпись каналов наблюдаемости.</summary>
    /// <param name="observability">Флаги каналов.</param>
    public static string ObservabilityLabel(CosmicEventObservability observability)
    {
        if (observability == CosmicEventObservability.None)
        {
            return "НЕ НАБЛЮДАЕТСЯ";
        }

        var parts = new System.Collections.Generic.List<string>(4);
        if ((observability & CosmicEventObservability.Orbit) != 0)
        {
            parts.Add("ОРБИТА");
        }

        if ((observability & CosmicEventObservability.Sky) != 0)
        {
            parts.Add("НЕБО");
        }

        if ((observability & CosmicEventObservability.Instruments) != 0)
        {
            parts.Add("ПРИБОРЫ");
        }

        if ((observability & CosmicEventObservability.Rumors) != 0)
        {
            parts.Add("СЛУХИ");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Подпись видов последствий.</summary>
    /// <param name="kinds">Флаги последствий.</param>
    public static string ConsequenceLabel(CosmicEventConsequenceKind kinds)
    {
        if (kinds == CosmicEventConsequenceKind.None)
        {
            return "БЕЗ ПОСЛЕДСТВИЙ";
        }

        var parts = new System.Collections.Generic.List<string>(8);
        if ((kinds & CosmicEventConsequenceKind.OrbitShift) != 0)
        {
            parts.Add("ОРБИТЫ");
        }

        if ((kinds & CosmicEventConsequenceKind.MassChange) != 0)
        {
            parts.Add("МАССА");
        }

        if ((kinds & CosmicEventConsequenceKind.PriceShock) != 0)
        {
            parts.Add("ЦЕНЫ");
        }

        if ((kinds & CosmicEventConsequenceKind.PopulationChange) != 0)
        {
            parts.Add("НАСЕЛЕНИЕ");
        }

        if ((kinds & CosmicEventConsequenceKind.ReputationShift) != 0)
        {
            parts.Add("РЕПУТАЦИЯ");
        }

        if ((kinds & CosmicEventConsequenceKind.Loot) != 0)
        {
            parts.Add("ЛУТ");
        }

        if ((kinds & CosmicEventConsequenceKind.BoundaryChange) != 0)
        {
            parts.Add("ГРАНИЦЫ");
        }

        if ((kinds & CosmicEventConsequenceKind.DangerZone) != 0)
        {
            parts.Add("ОПАСНОСТЬ");
        }

        if ((kinds & CosmicEventConsequenceKind.SignalLoss) != 0)
        {
            parts.Add("СИГНАЛ");
        }

        if ((kinds & CosmicEventConsequenceKind.Radiation) != 0)
        {
            parts.Add("РАДИАЦИЯ");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Длительность в читаемом виде: «45 с», «12 мин», «3 ч», «2 сут».</summary>
    /// <param name="seconds">Секунды (неотрицательные).</param>
    public static string FormatDuration(long seconds)
    {
        if (seconds <= 0)
        {
            return "0 с";
        }

        if (seconds < 60L)
        {
            return seconds.ToString(CultureInfo.InvariantCulture) + " с";
        }

        if (seconds < 3_600L)
        {
            long minutes = (seconds + 59L) / 60L;
            return minutes.ToString(CultureInfo.InvariantCulture) + " мин";
        }

        if (seconds < 86_400L)
        {
            long hours = (seconds + 3_599L) / 3_600L;
            return hours.ToString(CultureInfo.InvariantCulture) + " ч";
        }

        long days = (seconds + 86_399L) / 86_400L;
        return days.ToString(CultureInfo.InvariantCulture) + " сут";
    }

    /// <summary>Игровое время в формате «T+3 ч 12 мин».</summary>
    /// <param name="seconds">Игровые секунды (неотрицательные).</param>
    public static string FormatGameTime(long seconds)
    {
        if (seconds <= 0)
        {
            return "T+0";
        }

        long days = seconds / 86_400L;
        long rest = seconds % 86_400L;
        long hours = rest / 3_600L;
        long minutes = rest % 3_600L / 60L;
        if (days > 0)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"T+{days} сут {hours} ч {minutes} мин");
        }

        return string.Create(CultureInfo.InvariantCulture, $"T+{hours} ч {minutes} мин");
    }

    /// <summary>Дистанция в световых годах/астрономических единицах.</summary>
    /// <param name="distanceLy">Расстояние, световые годы.</param>
    public static string FormatDistance(double distanceLy)
    {
        if (!double.IsFinite(distanceLy) || distanceLy < 0.0)
        {
            return "—";
        }

        if (distanceLy < 0.000_001)
        {
            return "0 св. лет";
        }

        if (distanceLy < 0.01)
        {
            double au = distanceLy * 63_241.077;
            return au.ToString("0.##", CultureInfo.InvariantCulture) + " а.е.";
        }

        if (distanceLy < 1_000.0)
        {
            return distanceLy.ToString("0.##", CultureInfo.InvariantCulture) + " св. лет";
        }

        return distanceLy.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ") + " св. лет";
    }

    /// <summary>Строка журнала по записи.</summary>
    /// <param name="entry">Запись журнала.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public static string LogLine(CosmicEventLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        string mark = entry.DangerLevel >= 4 ? "!!" : entry.DangerLevel >= 2 ? "!" : "·";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{mark} {FormatGameTime(entry.StartSecond)} · {entry.Title} · {entry.Address.FormatShort()} — {entry.Text}");
    }

    /// <summary>Строка наблюдения для сканера/журнала.</summary>
    /// <param name="observation">Наблюдение.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="observation"/> равен <see langword="null"/>.</exception>
    public static string ObservationLine(CosmicEventObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        string channels = ObservabilityLabel(observation.Channels);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"[{observation.ScannerCode}] {observation.Title} · {channels} · {FormatDistance(observation.DistanceLy)}");
    }

    /// <summary>Строка новости с точным адресом, временем и дистанцией.</summary>
    /// <param name="observation">Наблюдение.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="observation"/> равен <see langword="null"/>.</exception>
    public static string NewsLine(CosmicEventObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{observation.Title} · {observation.AddressText} · {FormatGameTime(observation.StartSecond)} · "
            + $"задержка {FormatDuration(observation.LightDelaySeconds)} · {FormatDistance(observation.DistanceLy)}");
    }
}
