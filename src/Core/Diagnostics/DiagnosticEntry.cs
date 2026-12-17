using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Diagnostics;

/// <summary>Категория записи внутриигрового диагностического журнала.</summary>
public enum DiagnosticCategory
{
    /// <summary>Игровой процесс: вход, система, стыковка, посадка, вылазка.</summary>
    Game,

    /// <summary>Сеть и кооп: подключение, потеря связи, роли, пинги.</summary>
    Network,

    /// <summary>Сохранения и загрузки.</summary>
    Save,

    /// <summary>Рендер, качество, освещение и производительность.</summary>
    Render,

    /// <summary>Космические события, директор событий и диковинки.</summary>
    Events,

    /// <summary>Ошибки любого источника; сообщение сохраняет исходную категорию в контексте.</summary>
    Error,
}

/// <summary>Уровень важности записи журнала.</summary>
public enum DiagnosticLevel
{
    /// <summary>Информационное сообщение.</summary>
    Info = 0,

    /// <summary>Предупреждение: игра продолжается, но что-то пошло не так.</summary>
    Warning = 1,

    /// <summary>Ошибка: операция не выполнена или состояние нарушено.</summary>
    Error = 2,
}

/// <summary>
/// Координаты события: вселенная → галактика → сектор → система → планета/тело.
/// </summary>
/// <remarks>
/// Поля необязательные: в меню и на станции часть координат неизвестна. Значения уже
/// очищены от приватного при записи в <see cref="DiagnosticJournal"/>.
/// </remarks>
public sealed record DiagnosticCoordinates(
    string? Galaxy = null,
    string? Sector = null,
    string? System = null,
    string? Planet = null)
{
    /// <summary>Пустые координаты (событие вне мира).</summary>
    public static DiagnosticCoordinates Empty { get; } = new();

    /// <summary>Есть ли хотя бы одно заполненное поле.</summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(Galaxy)
        && string.IsNullOrWhiteSpace(Sector)
        && string.IsNullOrWhiteSpace(System)
        && string.IsNullOrWhiteSpace(Planet);

    /// <summary>
    /// Собирает человекочитаемую строку координат для панели журнала.
    /// </summary>
    /// <returns>Например, «галактика 2 · система Сол · планета Земля» или пустая строка.</returns>
    public string ToDisplayText()
    {
        var builder = new StringBuilder(64);
        AppendPart(builder, "галактика", Galaxy);
        AppendPart(builder, "сектор", Sector);
        AppendPart(builder, "система", System);
        AppendPart(builder, "планета", Planet);
        return builder.ToString();
    }

    private static void AppendPart(StringBuilder builder, string title, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (builder.Length > 0)
        {
            builder.Append(" · ");
        }

        builder.Append(title).Append(' ').Append(value.Trim());
    }
}

/// <summary>
/// Одна запись диагностического журнала: игровое время, категория, уровень, сообщение,
/// координаты, контекст key=value и текст исключения для ошибок.
/// </summary>
/// <remarks>
/// Запись неизменяема. <see cref="Sequence"/> назначает журнал и использует для стабильной
/// сортировки и поиска изменений в UI; <see cref="TimeSeconds"/> — игровое/uptime-время,
/// переданное извне, поэтому журнал детерминирован в тестах.
/// </remarks>
public sealed record DiagnosticEntry
{
    /// <summary>Монотонный номер записи внутри журнала.</summary>
    public long Sequence { get; init; }

    /// <summary>Игровое время или uptime в секундах на момент записи.</summary>
    public double TimeSeconds { get; init; }

    /// <summary>Категория события.</summary>
    public DiagnosticCategory Category { get; init; } = DiagnosticCategory.Game;

    /// <summary>Уровень важности.</summary>
    public DiagnosticLevel Level { get; init; } = DiagnosticLevel.Info;

    /// <summary>Русское сообщение для игрока и отладки.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Координаты события, если известны.</summary>
    public DiagnosticCoordinates Coordinates { get; init; } = DiagnosticCoordinates.Empty;

    /// <summary>Поля контекста key=value в порядке добавления.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Context { get; init; }
        = Array.Empty<KeyValuePair<string, string>>();

    /// <summary>Текст исключения или стек вызовов для ошибок; иначе <see langword="null"/>.</summary>
    public string? Exception { get; init; }
}

/// <summary>Вспомогательные подписи категорий и уровней для UI и экспорта.</summary>
public static class DiagnosticTitles
{
    /// <summary>Короткая русская подпись категории (для вкладок 640×480).</summary>
    /// <param name="category">Категория.</param>
    public static string CategoryShort(DiagnosticCategory category) => category switch
    {
        DiagnosticCategory.Game => "ИГРА",
        DiagnosticCategory.Network => "СЕТЬ",
        DiagnosticCategory.Save => "СЕЙВ",
        DiagnosticCategory.Render => "РЕНДЕР",
        DiagnosticCategory.Events => "СОБЫТИЯ",
        DiagnosticCategory.Error => "ОШИБКИ",
        _ => "ИГРА",
    };

    /// <summary>Полная русская подпись категории.</summary>
    /// <param name="category">Категория.</param>
    public static string CategoryTitle(DiagnosticCategory category) => category switch
    {
        DiagnosticCategory.Game => "игра",
        DiagnosticCategory.Network => "сеть",
        DiagnosticCategory.Save => "сейв",
        DiagnosticCategory.Render => "рендер",
        DiagnosticCategory.Events => "события",
        DiagnosticCategory.Error => "ошибки",
        _ => "игра",
    };

    /// <summary>Короткая подпись уровня для строки журнала.</summary>
    /// <param name="level">Уровень.</param>
    public static string LevelShort(DiagnosticLevel level) => level switch
    {
        DiagnosticLevel.Info => "INFO",
        DiagnosticLevel.Warning => "WARN",
        DiagnosticLevel.Error => "ERR",
        _ => "INFO",
    };

    /// <summary>Форматирует время в секундах как <c>mm:ss</c> или <c>h:mm:ss</c>.</summary>
    /// <param name="seconds">Игровое время или uptime.</param>
    /// <returns>Инвариантная к культуре строка; отрицательные и NaN считаются нулём.</returns>
    public static string FormatTime(double seconds)
    {
        double safe = double.IsFinite(seconds) && seconds > 0.0 ? Math.Min(seconds, 359999.0) : 0.0;
        long total = (long)Math.Floor(safe);
        long hours = total / 3600;
        long minutes = total % 3600 / 60;
        long secs = total % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{secs:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes:00}:{secs:00}");
    }
}