using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Diagnostics;

/// <summary>Формат файла диагностического журнала.</summary>
public enum DiagnosticExportFormat
{
    /// <summary>Читаемый текст для буфера обмена и файла <c>user://diagnostics-*.txt</c>.</summary>
    Text,

    /// <summary>JSON schema 1 для передачи разработчику.</summary>
    Json,
}

/// <summary>Приёмник файлов экспорта. Абстракция позволяет тестировать запись без файловой системы.</summary>
public interface IDiagnosticFileTarget
{
    /// <summary>Существует ли файл с таким именем (для уникальных имён экспорта).</summary>
    /// <param name="fileName">Имя внутри <c>user://</c> или полный путь.</param>
    bool Exists(string fileName);

    /// <summary>Пытается записать текст в файл.</summary>
    /// <param name="fileName">Имя внутри <c>user://</c> или полный путь.</param>
    /// <param name="content">Содержимое в UTF-8.</param>
    /// <param name="error">Описание ошибки или <see langword="null"/>.</param>
    /// <returns>Истина при успешной записи.</returns>
    bool TryWrite(string fileName, string content, out string? error);
}

/// <summary>Приёмник буфера обмена. В headless-режиме может быть недоступен.</summary>
public interface IDiagnosticClipboardTarget
{
    /// <summary>Пытается положить текст в буфер обмена.</summary>
    /// <param name="text">Многострочный текст журнала.</param>
    /// <param name="error">Описание ошибки или <see langword="null"/>.</param>
    /// <returns>Истина при успехе.</returns>
    bool TrySetText(string text, out string? error);
}

/// <summary>Результат экспорта файла журнала.</summary>
/// <param name="Success">Файл записан.</param>
/// <param name="FileName">Итоговое имя файла (пустое при ошибке).</param>
/// <param name="Error">Описание ошибки или <see langword="null"/>.</param>
public sealed record DiagnosticExportResult(bool Success, string FileName, string? Error)
{
    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="fileName">Имя записанного файла.</param>
    public static DiagnosticExportResult Ok(string fileName) => new(true, fileName, null);

    /// <summary>Создаёт результат с ошибкой.</summary>
    /// <param name="error">Описание ошибки.</param>
    public static DiagnosticExportResult Failed(string? error)
        => new(false, string.Empty, error ?? "Неизвестная ошибка экспорта.");
}

/// <summary>
/// Форматирование записей журнала для панели 640×480, буфера обмена и файлов экспорта.
/// </summary>
/// <remarks>
/// Без Godot-типов и системных часов: время берётся из записей. Все строки проходят повторное
/// маскирование приватного, дроби печатаются инвариантно к культуре, порядок записей сохраняется.
/// </remarks>
public static class DiagnosticFormatter
{
    /// <summary>Максимальная длина сообщения в одной строке экспорта.</summary>
    public const int MaxLineMessageLength = 320;

    /// <summary>Базовое имя файла экспорта без номера.</summary>
    public const string DefaultBaseName = "diagnostics";

    /// <summary>
    /// Форматирует одну запись в строку для списка/экспорта.
    /// </summary>
    /// <param name="entry">Запись.</param>
    /// <returns>Одна строка без перевода строки.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> равен <see langword="null"/>.</exception>
    public static string FormatEntry(DiagnosticEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var builder = new StringBuilder(160);
        builder.Append('[').Append(DiagnosticTitles.FormatTime(entry.TimeSeconds)).Append("] ");
        builder.Append(DiagnosticTitles.LevelShort(entry.Level)).Append(' ');
        builder.Append(DiagnosticTitles.CategoryShort(entry.Category)).Append(' ');
        builder.Append(DiagnosticMasking.Mask(entry.Message, MaxLineMessageLength));

        string coordinates = entry.Coordinates.ToDisplayText();
        if (coordinates.Length > 0)
        {
            builder.Append(" · ").Append(coordinates);
        }

        for (int i = 0; i < entry.Context.Count; i++)
        {
            builder.Append(' ').Append(entry.Context[i].Key).Append('=').Append(entry.Context[i].Value);
        }

        if (!string.IsNullOrWhiteSpace(entry.Exception))
        {
            builder.Append(" · ИСКЛЮЧЕНИЕ: ").Append(DiagnosticMasking.Mask(entry.Exception, 200));
        }

        return builder.ToString();
    }

    /// <summary>
    /// Собирает многострочный текст журнала с заголовком для копирования в буфер обмена.
    /// </summary>
    /// <param name="entries">Записи от старых к новым.</param>
    /// <param name="droppedCount">Счётчик вытесненных записей для заголовка.</param>
    /// <returns>Текст с переводами строк <c>\n</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entries"/> равен <see langword="null"/>.</exception>
    public static string ToText(IReadOnlyList<DiagnosticEntry> entries, long droppedCount = 0)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var builder = new StringBuilder(entries.Count * 96 + 128);
        builder.Append("Dark Space — диагностический журнал (schema ")
            .Append(DiagnosticJournalState.SchemaVersion.ToString(CultureInfo.InvariantCulture))
            .Append(")\n");
        builder.Append("Записей: ")
            .Append(entries.Count.ToString(CultureInfo.InvariantCulture))
            .Append(" · вытеснено: ")
            .Append(Math.Max(0, droppedCount).ToString(CultureInfo.InvariantCulture))
            .Append('\n');

        for (int i = 0; i < entries.Count; i++)
        {
            builder.Append(FormatEntry(entries[i])).Append('\n');
        }

        return builder.ToString().TrimEnd('\n');
    }

    /// <summary>Возвращает JSON schema 1 для набора записей.</summary>
    /// <param name="entries">Записи от старых к новым.</param>
    /// <param name="droppedCount">Счётчик вытесненных записей.</param>
    public static string ToJson(IReadOnlyList<DiagnosticEntry> entries, long droppedCount = 0)
        => DiagnosticJournalState.ToJson(entries, droppedCount);

    /// <summary>Пытается скопировать журнал в буфер обмена через абстракцию.</summary>
    /// <param name="entries">Записи от старых к новым.</param>
    /// <param name="clipboard">Приёмник буфера.</param>
    /// <param name="error">Описание ошибки или <see langword="null"/>.</param>
    /// <returns>Истина при успехе.</returns>
    /// <exception cref="ArgumentNullException">Аргумент равен <see langword="null"/>.</exception>
    public static bool TryCopy(
        IReadOnlyList<DiagnosticEntry> entries,
        IDiagnosticClipboardTarget clipboard,
        out string? error)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(clipboard);

        if (entries.Count == 0)
        {
            error = "Журнал пуст.";
            return false;
        }

        return clipboard.TrySetText(ToText(entries), out error);
    }

    /// <summary>
    /// Экспортирует журнал в файл через абстракцию, подбирая уникальное имя
    /// <c>diagnostics-NNN.txt</c> или <c>diagnostics-NNN.json</c>.
    /// </summary>
    /// <param name="entries">Записи от старых к новым.</param>
    /// <param name="target">Приёмник файлов.</param>
    /// <param name="format">Формат содержимого.</param>
    /// <param name="baseName">Базовое имя без расширения; <see langword="null"/> — <see cref="DefaultBaseName"/>.</param>
    /// <param name="droppedCount">Счётчик вытесненных записей для заголовка/JSON.</param>
    /// <returns>Результат с итоговым именем файла.</returns>
    /// <exception cref="ArgumentNullException">Аргумент равен <see langword="null"/>.</exception>
    public static DiagnosticExportResult Export(
        IReadOnlyList<DiagnosticEntry> entries,
        IDiagnosticFileTarget target,
        DiagnosticExportFormat format,
        string? baseName = null,
        long droppedCount = 0)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(target);

        if (entries.Count == 0)
        {
            return DiagnosticExportResult.Failed("Журнал пуст.");
        }

        string extension = format == DiagnosticExportFormat.Json ? ".json" : ".txt";
        string fileName = NextFileName(target, baseName, extension);
        string content = format == DiagnosticExportFormat.Json
            ? ToJson(entries, droppedCount)
            : ToText(entries, droppedCount);

        return target.TryWrite(fileName, content, out string? error)
            ? DiagnosticExportResult.Ok(fileName)
            : DiagnosticExportResult.Failed(error);
    }

    /// <summary>Подбирает первое свободное имя вида <c>diagnostics-001.txt</c>.</summary>
    /// <param name="target">Приёмник файлов.</param>
    /// <param name="baseName">Базовое имя или <see langword="null"/>.</param>
    /// <param name="extension">Расширение с точкой.</param>
    /// <returns>Свободное имя.</returns>
    public static string NextFileName(
        IDiagnosticFileTarget target,
        string? baseName,
        string extension)
    {
        ArgumentNullException.ThrowIfNull(target);
        string baseValue = string.IsNullOrWhiteSpace(baseName) ? DefaultBaseName : baseName.Trim();
        string ext = extension.StartsWith('.') ? extension : "." + extension;

        if (TrySplitSerial(baseValue, out string prefix, out int firstSerial))
        {
            for (int index = Math.Max(1, firstSerial); index <= 999; index++)
            {
                string candidate = prefix + "-" + index.ToString("000", CultureInfo.InvariantCulture) + ext;
                if (!target.Exists(candidate))
                {
                    return candidate;
                }
            }

            return baseValue + ext;
        }

        for (int index = 1; index <= 999; index++)
        {
            string candidate = baseValue + "-"
                + index.ToString("000", CultureInfo.InvariantCulture)
                + ext;
            if (!target.Exists(candidate))
            {
                return candidate;
            }
        }

        return baseValue + "-999" + ext;
    }

    private static bool TrySplitSerial(string value, out string prefix, out int serial)
    {
        prefix = value;
        serial = 0;
        int dash = value.LastIndexOf('-');
        if (dash <= 0 || value.Length - dash != 4)
        {
            return false;
        }

        string suffix = value[(dash + 1)..];
        if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)
            || parsed < 1 || parsed > 999)
        {
            return false;
        }

        prefix = value[..dash];
        serial = parsed;
        return true;
    }
}