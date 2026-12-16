using System;
using System.Globalization;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Тексты событий неба для HUD, сканера, журнала и всплывающих уведомлений.
/// </summary>
/// <remarks>
/// Все строки — детерминированные (без обращения к культуре/времени/локали): форматирование
/// идёт в <see cref="CultureInfo.InvariantCulture"/>, поэтому HUD в сети и в реплее совпадает.
/// </remarks>
public static class SkyEventText
{
    /// <summary>Секторы неба относительно носа корабля (0° — по курсу, 90° — справа).</summary>
    private static readonly string[] DirectionLabels =
    {
        "ПО КУРСУ", "СПРАВА-ВПЕРЁДИ", "СПРАВА", "СПРАВА-СЗАДИ",
        "ЗА КОРМОЙ", "СЛЕВА-СЗАДИ", "СЛЕВА", "СЛЕВА-ВПЕРЕДИ",
    };

    /// <summary>Название направления по азимуту локального кадра площадки.</summary>
    /// <param name="azimuthDeg">Азимут, градусы (0 — по носу корабля).</param>
    public static string DirectionLabel(double azimuthDeg)
    {
        if (!double.IsFinite(azimuthDeg))
        {
            return "—";
        }

        double normalized = azimuthDeg % 360.0;
        if (normalized < 0.0)
        {
            normalized += 360.0;
        }

        int sector = (int)Math.Round(normalized / 45.0, MidpointRounding.AwayFromZero) % 8;
        return DirectionLabels[sector];
    }

    /// <summary>Подпись высоты над горизонтом.</summary>
    /// <param name="altitudeDeg">Высота, градусы.</param>
    public static string AltitudeLabel(double altitudeDeg)
    {
        if (!double.IsFinite(altitudeDeg))
        {
            return "—";
        }

        if (altitudeDeg < 8.0)
        {
            return "У ГОРИЗОНТА";
        }

        if (altitudeDeg < 30.0)
        {
            return "НИЗКО";
        }

        if (altitudeDeg < 65.0)
        {
            return "ВЫСОКО";
        }

        return "В ЗЕНИТЕ";
    }

    /// <summary>Подпись редкости.</summary>
    /// <param name="rarity">Редкость.</param>
    public static string RarityLabel(SkyEventRarity rarity) => rarity switch
    {
        SkyEventRarity.Common => "ОБЫЧНОЕ",
        SkyEventRarity.Uncommon => "НЕЧАСТОЕ",
        SkyEventRarity.Rare => "РЕДКОЕ",
        _ => "ИСКЛЮЧИТЕЛЬНОЕ",
    };

    /// <summary>Подпись типа последствий.</summary>
    /// <param name="consequence">Тип последствий.</param>
    public static string ConsequenceLabel(SkyConsequenceKind consequence) => consequence switch
    {
        SkyConsequenceKind.VisualOnly => "ТОЛЬКО ВИД",
        SkyConsequenceKind.Find => "НАХОДКА",
        SkyConsequenceKind.Danger => "ОПАСНОСТЬ",
        SkyConsequenceKind.Help => "ПОМОЩЬ",
        SkyConsequenceKind.Radiation => "РАДИАЦИЯ",
        _ => "ШУМ",
    };

    /// <summary>Подпись роли корабля.</summary>
    /// <param name="role">Роль.</param>
    public static string ShipRoleLabel(SkyEventShipRole role) => role switch
    {
        SkyEventShipRole.Trade => "ТОРГОВЕЦ",
        SkyEventShipRole.Patrol => "ПАТРУЛЬ",
        SkyEventShipRole.Pirate => "ПИРАТЫ",
        _ => "СЕКТАНТЫ",
    };

    /// <summary>Время в формате «12 с» / «2:05».</summary>
    /// <param name="seconds">Секунды (неотрицательные).</param>
    public static string FormatSeconds(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0.0)
        {
            return "0 с";
        }

        if (seconds < 60.0)
        {
            return Math.Ceiling(seconds).ToString("0", CultureInfo.InvariantCulture) + " с";
        }

        int total = (int)Math.Ceiling(seconds);
        int minutes = total / 60;
        int rest = total % 60;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{minutes.ToString(CultureInfo.InvariantCulture)}:{rest.ToString("00", CultureInfo.InvariantCulture)}");
    }

    /// <summary>
    /// Короткая строка неба для HUD: активное событие — с обратным отсчётом, будущее — с ожиданием.
    /// </summary>
    /// <param name="snapshot">Снимок события.</param>
    /// <param name="currentSeconds">Текущее игровое время, секунды.</param>
    public static string Line(SkyEventSnapshot snapshot, double currentSeconds)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        bool active = snapshot.IsActive && snapshot.Intensity01 > 0.01;
        string tail = active
            ? FormatSeconds(snapshot.RemainingSeconds)
            : "ЧЕРЕЗ " + FormatSeconds(Math.Max(0.0, snapshot.StartSeconds - currentSeconds));
        string title = snapshot.Title.ToUpperInvariant();
        string direction = DirectionLabel(snapshot.AzimuthDeg);
        string altitude = FormatAltitude(snapshot.AltitudeDeg);
        return $"НЕБО · {title} · {direction} {altitude} · {tail}";
    }

    /// <summary>Строка сканера: код, тип и последствия.</summary>
    /// <param name="snapshot">Снимок события.</param>
    public static string ScannerLine(SkyEventSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return $"[{snapshot.ScannerCode}] {snapshot.Title} · {ConsequenceLabel(snapshot.Consequence)}";
    }

    /// <summary>Подробная строка для тоста/журнала: что видно и что с этим делать.</summary>
    /// <param name="snapshot">Снимок события.</param>
    public static string ToastText(SkyEventSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        string prefix = snapshot.DangerLevel >= 2 ? "ОПАСНОСТЬ: " : "В НЕБЕ: ";
        return prefix + snapshot.Title + " — " + snapshot.HintText;
    }

    /// <summary>Строка журнала наблюдений (без времени: время хранится отдельно).</summary>
    /// <param name="snapshot">Снимок события.</param>
    public static string JournalLine(SkyEventSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return JournalLine(snapshot.Title, snapshot.JournalText, snapshot.AzimuthDeg, snapshot.AltitudeDeg, snapshot.StartSeconds, snapshot.DangerLevel);
    }

    /// <summary>Строка журнала наблюдений по сохранённой записи.</summary>
    /// <param name="title">Название события.</param>
    /// <param name="journalText">Текст записи.</param>
    /// <param name="azimuthDeg">Азимут, градусы.</param>
    /// <param name="altitudeDeg">Высота, градусы.</param>
    /// <param name="startSeconds">Игровое время начала, секунды.</param>
    /// <param name="dangerLevel">Уровень опасности.</param>
    public static string JournalLine(
        string title,
        string journalText,
        double azimuthDeg,
        double altitudeDeg,
        double startSeconds,
        int dangerLevel)
    {
        string mark = dangerLevel >= 2 ? "!" : "·";
        string clock = FormatSeconds(startSeconds);
        string direction = DirectionLabel(azimuthDeg);
        string altitude = FormatAltitude(altitudeDeg);
        return $"{mark} {clock} · {title} · {direction} {altitude} — {journalText}";
    }

    /// <summary>Высота в градусах с символом (для компактных строк).</summary>
    /// <param name="altitudeDeg">Высота, градусы.</param>
    public static string FormatAltitude(double altitudeDeg)
        => double.IsFinite(altitudeDeg)
            ? Math.Round(altitudeDeg, MidpointRounding.AwayFromZero)
                .ToString("0", CultureInfo.InvariantCulture) + "°"
            : "—°";
}