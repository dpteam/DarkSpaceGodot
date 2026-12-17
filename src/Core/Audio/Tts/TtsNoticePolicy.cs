using System;
using System.Text;
using DarkSpace.Core.Simulation.Missions;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>
/// Преобразование уведомлений симуляции в очередь озвучки: приоритет по типу и коду события,
/// стабильный ключ дедупликации и очистка текста от служебных символов.
/// </summary>
/// <remarks>
/// Таблица кодов задаёт исключения из общего правила <see cref="NoticeKind"/>: топливо,
/// розыск и разрушение корабля критичны даже если ядро пометило их как <c>Warning</c>,
/// а редкие атмосферные реплики остаются флейвором. Логика чистая и детерминированная.
/// </remarks>
public static class TtsNoticePolicy
{
    /// <summary>Приоритет уведомления с учётом кода события.</summary>
    /// <param name="kind">Тип уведомления.</param>
    /// <param name="code">Машиночитаемый код (может быть пустым).</param>
    public static TtsPriority PriorityFor(NoticeKind kind, string? code)
    {
        if (!string.IsNullOrWhiteSpace(code) && IsCriticalCode(code))
        {
            return TtsPriority.Critical;
        }

        return kind switch
        {
            NoticeKind.Danger => TtsPriority.Critical,
            NoticeKind.Warning => TtsPriority.Important,
            NoticeKind.Success => TtsPriority.Important,
            _ => TtsPriority.Flavor,
        };
    }

    /// <summary>
    /// Категория события для расширенных настроек озвучки. Коды розыска (<c>wanted-*</c>)
    /// относятся к <see cref="TtsCategory.Wanted"/>, критические коды и <see cref="NoticeKind.Danger"/> —
    /// к <see cref="TtsCategory.FlightCritical"/>, предупреждения/успех и коды контрактов/заправки/
    /// взлёта — к <see cref="TtsCategory.FlightImportant"/>, остальные Info — к флейвору.
    /// Префиксы зарезервированных категорий (<c>horror-</c>/<c>fear-</c>, <c>diary-</c>/<c>media-</c>/<c>news-</c>,
    /// <c>npc-</c>/<c>dialogue-</c>) уже сейчас маршрутизируются в свои категории.
    /// </summary>
    /// <param name="kind">Тип уведомления.</param>
    /// <param name="code">Машиночитаемый код (может быть пустым).</param>
    public static TtsCategory CategoryFor(NoticeKind kind, string? code)
    {
        string normalized = string.IsNullOrWhiteSpace(code) ? string.Empty : code.Trim();
        if (normalized.StartsWith("wanted-", StringComparison.Ordinal))
        {
            return TtsCategory.Wanted;
        }

        if (normalized.StartsWith("horror-", StringComparison.Ordinal)
            || normalized.StartsWith("fear-", StringComparison.Ordinal))
        {
            return TtsCategory.HorrorFear;
        }

        if (normalized.StartsWith("diary-", StringComparison.Ordinal)
            || normalized.StartsWith("media-", StringComparison.Ordinal)
            || normalized.StartsWith("news-", StringComparison.Ordinal))
        {
            return TtsCategory.DiaryMedia;
        }

        if (normalized.StartsWith("npc-", StringComparison.Ordinal)
            || normalized.StartsWith("dialogue-", StringComparison.Ordinal))
        {
            return TtsCategory.NpcDialogue;
        }

        if (IsCriticalCode(normalized) || kind == NoticeKind.Danger)
        {
            return TtsCategory.FlightCritical;
        }

        if (kind is NoticeKind.Warning or NoticeKind.Success)
        {
            return TtsCategory.FlightImportant;
        }

        if (normalized.StartsWith("mission-", StringComparison.Ordinal)
            || normalized.StartsWith("refuel", StringComparison.Ordinal)
            || normalized.StartsWith("takeoff-", StringComparison.Ordinal)
            || normalized.StartsWith("station-dock", StringComparison.Ordinal))
        {
            return TtsCategory.FlightImportant;
        }

        return TtsCategory.FlightFlavor;
    }

    /// <summary>Критичный ли код события (топливо, розыск, разрушение, предупреждения о времени).</summary>
    /// <param name="code">Код события.</param>
    public static bool IsCriticalCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        string normalized = code.Trim();
        return normalized is "fuel-low" or "run-time-10" or "ship-destroyed" or "hull-critical"
            or "wanted-dock-refused" or "wanted-scan" or "storm-warning" or "cascade-denied"
            or "autonav-denied" or "takeoff-denied"
            || normalized.StartsWith("danger-", StringComparison.Ordinal);
    }

    /// <summary>Стабильный ключ дедупликации для уведомления.</summary>
    /// <param name="notice">Уведомление симуляции.</param>
    public static string KeyFor(SimulationNotice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        return string.IsNullOrWhiteSpace(notice.Code) ? "notice:" + notice.Id : "notice:" + notice.Code.Trim();
    }

    /// <summary>Готовит текст для синтеза: убирает управляющие символы, схлопывает пробелы.</summary>
    /// <param name="text">Исходный текст.</param>
    public static string Sanitize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        bool pendingSpace = false;
        foreach (char c in text)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace && builder.Length > 0)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        return builder.ToString().Trim();
    }
}

/// <summary>Короткие фиксированные фразы бортового компьютера (детерминированные, без культуры).</summary>
public static class TtsPhrases
{
    /// <summary>Стыковка завершена.</summary>
    public const string Docked = "Стыковка завершена.";

    /// <summary>Отстыковка.</summary>
    public const string Undocked = "Отстыковка. Свободный полёт.";

    /// <summary>Начало посадки.</summary>
    public const string LandingStarted = "Начинаю посадку.";

    /// <summary>Посадка выполнена.</summary>
    public const string Landed = "Посадка выполнена.";

    /// <summary>Взлёт начат.</summary>
    public const string TakeoffStarted = "Взлёт. Держите курс.";

    /// <summary>Взлёт выполнен.</summary>
    public const string TakeoffComplete = "Взлёт выполнен. Свободный полёт.";

    /// <summary>Быстрое сохранение запущено.</summary>
    public const string Saving = "Сохраняю игру.";

    /// <summary>Сохранение выполнено.</summary>
    public const string Saved = "Сохранение выполнено.";

    /// <summary>Сохранение не удалось.</summary>
    public const string SaveFailed = "Сохранение не удалось. Проверьте папку сохранений.";

    /// <summary>Загрузка сохранения.</summary>
    public const string Loading = "Загружаю сохранение.";

    /// <summary>Загрузка не удалась.</summary>
    public const string LoadFailed = "Загрузка не удалась.";

    /// <summary>Достижение разблокировано.</summary>
    /// <param name="title">Название достижения.</param>
    public static string Achievement(string title) => "Достижение: " + title + ".";

    /// <summary>Шаг ведения.</summary>
    /// <param name="step">Текст шага.</param>
    public static string Step(string step) => step;
}
