using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Diagnostics;

/// <summary>
/// Приёмник <see cref="Log"/>, складывающий Info/Warning/Error в диагностический журнал.
/// </summary>
/// <remarks>
/// Регистрируется один раз (<see cref="Log.AddSink"/> игнорирует повторный тип) и не меняет
/// поведение существующих приёмников: <c>GodotLogSink</c> продолжает писать в консоль.
/// Debug-сообщения пропускаются, чтобы не забивать кольцо. Исходная категория сохраняется
/// в контексте как <c>источник=...</c>, а уровень/категория нормализуются
/// <see cref="DiagnosticLogMapper"/>.
/// </remarks>
public sealed class DiagnosticLogSink : ILogSink
{
    private readonly DiagnosticJournal _journal;

    /// <summary>Создаёт приёмник для указанного журнала.</summary>
    /// <param name="journal">Журнал, в который пишутся сообщения.</param>
    /// <exception cref="ArgumentNullException"><paramref name="journal"/> равен <see langword="null"/>.</exception>
    public DiagnosticLogSink(DiagnosticJournal journal)
    {
        _journal = journal ?? throw new ArgumentNullException(nameof(journal));
    }

    /// <inheritdoc />
    public void Write(LogLevel level, string category, string message)
    {
        if (level == LogLevel.Debug)
        {
            return;
        }

        DiagnosticCategory mapped = DiagnosticLogMapper.CategoryFor(category, message, level);
        DiagnosticLevel mappedLevel = DiagnosticLogMapper.LevelFor(level);
        var context = new[]
        {
            new KeyValuePair<string, string>("источник", category ?? string.Empty),
        };

        _journal.Append(mapped, mappedLevel, message ?? string.Empty, context: context);
    }
}

/// <summary>
/// Сопоставление существующих сообщений <see cref="Log"/> с категориями и уровнями журнала.
/// </summary>
/// <remarks>
/// Эвристика нужна, чтобы не переписывать сотни вызовов лога: источник и ключевые слова
/// сообщения определяют вкладку (сейв/сеть/рендер/события), а <see cref="LogLevel.Error"/>
/// всегда попадает в «ОШИБКИ».
/// </remarks>
public static class DiagnosticLogMapper
{
    /// <summary>Переводит уровень лога в уровень журнала.</summary>
    /// <param name="level">Уровень <see cref="Log"/>.</param>
    public static DiagnosticLevel LevelFor(LogLevel level) => level switch
    {
        LogLevel.Error => DiagnosticLevel.Error,
        LogLevel.Warning => DiagnosticLevel.Warning,
        _ => DiagnosticLevel.Info,
    };

    /// <summary>
    /// Определяет категорию журнала по источнику и тексту сообщения.
    /// </summary>
    /// <param name="source">Категория исходного лога (обычно имя системы).</param>
    /// <param name="message">Текст сообщения.</param>
    /// <param name="level">Уровень; ошибки всегда идут в <see cref="DiagnosticCategory.Error"/>.</param>
    /// <returns>Категория для вкладки журнала.</returns>
    public static DiagnosticCategory CategoryFor(string? source, string? message, LogLevel level)
    {
        if (level == LogLevel.Error)
        {
            return DiagnosticCategory.Error;
        }

        if (Contains(source, "save") || Contains(source, "slot")
            || Contains(message, "сохран") || Contains(message, "загруз")
            || Contains(message, "слот"))
        {
            return DiagnosticCategory.Save;
        }

        if (Contains(source, "net") || Contains(source, "relay") || Contains(source, "multiplayer")
            || Contains(source, "lobby") || Contains(source, "peer")
            || Contains(message, "сеть") || Contains(message, "сетев")
            || Contains(message, "соедин") || Contains(message, "дисконнект")
            || Contains(message, "disconnect") || Contains(message, "комнат"))
        {
            return DiagnosticCategory.Network;
        }

        if (Contains(source, "render") || Contains(source, "quality") || Contains(source, "lighting")
            || Contains(source, "visual") || Contains(source, "photo")
            || Contains(message, "рендер") || Contains(message, "качество")
            || Contains(message, "fps") || Contains(message, "gpu"))
        {
            return DiagnosticCategory.Render;
        }

        if (Contains(source, "event") || Contains(source, "sky") || Contains(source, "disaster")
            || Contains(source, "encounter") || Contains(source, "curiosit")
            || Contains(message, "событ") || Contains(message, "диковин"))
        {
            return DiagnosticCategory.Events;
        }

        return DiagnosticCategory.Game;
    }

    private static bool Contains(string? text, string fragment)
        => !string.IsNullOrEmpty(text) && text.Contains(fragment, StringComparison.OrdinalIgnoreCase);
}