using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DarkSpace.Core.Diagnostics;

/// <summary>Результат импорта JSON-состояния журнала.</summary>
/// <param name="Success">Удалось ли прочитать состояние.</param>
/// <param name="Error">Русское описание ошибки или <see langword="null"/>.</param>
/// <param name="Imported">Сколько записей восстановлено.</param>
public sealed record DiagnosticJournalLoadResult(bool Success, string? Error, int Imported)
{
    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="imported">Число восстановленных записей.</param>
    public static DiagnosticJournalLoadResult Ok(int imported) => new(true, null, imported);

    /// <summary>Создаёт результат с ошибкой.</summary>
    /// <param name="error">Описание ошибки для панели/лога.</param>
    public static DiagnosticJournalLoadResult Failed(string error) => new(false, error, 0);
}

/// <summary>
/// JSON-состояние диагностического журнала (schema 1) для локального экспорта/импорта.
/// </summary>
/// <remarks>
/// Формат не входит в снимок мира и golden-тесты: это локальный диагностический файл.
/// Разбор терпим к мусору в отдельных записях (они пропускаются), но отвергает неизвестную
/// версию схемы и повреждённый JSON. Культура — инвариантная, <c>TypeNameHandling.None</c>.
/// </remarks>
public static class DiagnosticJournalState
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int SchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new()
    {
        Formatting = Formatting.Indented,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Ignore,
    };

    /// <summary>Сериализует текущее содержимое журнала в JSON schema 1.</summary>
    /// <param name="journal">Журнал.</param>
    /// <returns>JSON с массивом записей и счётчиком вытеснения.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="journal"/> равен <see langword="null"/>.</exception>
    public static string ToJson(DiagnosticJournal journal)
    {
        ArgumentNullException.ThrowIfNull(journal);
        return ToJson(journal.Snapshot(), journal.DroppedCount);
    }

    /// <summary>Сериализует набор записей в JSON schema 1.</summary>
    /// <param name="entries">Записи от старых к новым.</param>
    /// <param name="droppedCount">Счётчик вытесненных записей.</param>
    /// <returns>JSON-строка.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entries"/> равен <see langword="null"/>.</exception>
    public static string ToJson(IReadOnlyList<DiagnosticEntry> entries, long droppedCount = 0)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var state = new JournalDto
        {
            Schema = SchemaVersion,
            Dropped = Math.Max(0, droppedCount),
        };

        for (int i = 0; i < entries.Count; i++)
        {
            DiagnosticEntry entry = entries[i];
            var dto = new EntryDto
            {
                Sequence = entry.Sequence,
                Time = entry.TimeSeconds,
                Category = entry.Category.ToString(),
                Level = entry.Level.ToString(),
                Message = entry.Message,
                Galaxy = entry.Coordinates.Galaxy,
                Sector = entry.Coordinates.Sector,
                System = entry.Coordinates.System,
                Planet = entry.Coordinates.Planet,
                Exception = entry.Exception,
                Context = new List<string>(entry.Context.Count),
            };

            for (int c = 0; c < entry.Context.Count; c++)
            {
                dto.Context.Add(entry.Context[c].Key + "=" + entry.Context[c].Value);
            }

            state.Entries.Add(dto);
        }

        return JsonConvert.SerializeObject(state, Settings);
    }

    /// <summary>
    /// Загружает JSON-состояние в журнал, заменяя его содержимое. Исключения не пробрасываются:
    /// повреждённый файл возвращает <see cref="DiagnosticJournalLoadResult.Failed"/>.
    /// </summary>
    /// <param name="journal">Целевой журнал; при ошибке не меняется.</param>
    /// <param name="json">Текст файла.</param>
    /// <returns>Результат импорта с числом записей.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="journal"/> равен <see langword="null"/>.</exception>
    public static DiagnosticJournalLoadResult Import(DiagnosticJournal journal, string? json)
    {
        ArgumentNullException.ThrowIfNull(journal);

        if (string.IsNullOrWhiteSpace(json))
        {
            return DiagnosticJournalLoadResult.Failed("Пустой JSON диагностического журнала.");
        }

        JournalDto? state;
        try
        {
            state = JsonConvert.DeserializeObject<JournalDto>(json, Settings);
        }
        catch (JsonException ex)
        {
            return DiagnosticJournalLoadResult.Failed("Диагностический журнал повреждён: " + ex.Message);
        }

        if (state is null)
        {
            return DiagnosticJournalLoadResult.Failed("Диагностический журнал пуст.");
        }

        if (state.Schema != SchemaVersion)
        {
            return DiagnosticJournalLoadResult.Failed(
                $"Неподдерживаемая схема диагностического журнала: {state.Schema}.");
        }

        var entries = new List<DiagnosticEntry>(state.Entries.Count);
        for (int i = 0; i < state.Entries.Count; i++)
        {
            EntryDto? dto = state.Entries[i];
            if (dto is null)
            {
                continue;
            }

            string message = DiagnosticMasking.Mask(dto.Message);
            if (message.Length == 0)
            {
                continue;
            }

            entries.Add(new DiagnosticEntry
            {
                Sequence = dto.Sequence,
                TimeSeconds = NormalizeTime(dto.Time),
                Category = ParseCategory(dto.Category),
                Level = ParseLevel(dto.Level),
                Message = message,
                Coordinates = new DiagnosticCoordinates(
                    DiagnosticMasking.Mask(dto.Galaxy, 64),
                    DiagnosticMasking.Mask(dto.Sector, 64),
                    DiagnosticMasking.Mask(dto.System, 96),
                    DiagnosticMasking.Mask(dto.Planet, 96)),
                Context = ParseContext(dto.Context),
                Exception = string.IsNullOrWhiteSpace(dto.Exception)
                    ? null
                    : DiagnosticMasking.Mask(dto.Exception, 800),
            });
        }

        journal.Restore(entries, state.Dropped);
        return DiagnosticJournalLoadResult.Ok(entries.Count);
    }

    private static DiagnosticCategory ParseCategory(string? value)
        => Enum.TryParse(value, ignoreCase: true, out DiagnosticCategory category)
            ? category
            : DiagnosticCategory.Game;

    private static DiagnosticLevel ParseLevel(string? value)
        => Enum.TryParse(value, ignoreCase: true, out DiagnosticLevel level)
            ? level
            : DiagnosticLevel.Info;

    private static IReadOnlyList<KeyValuePair<string, string>> ParseContext(List<string>? items)
    {
        if (items is null || items.Count == 0)
        {
            return Array.Empty<KeyValuePair<string, string>>();
        }

        var context = new List<KeyValuePair<string, string>>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            string? item = items[i];
            if (string.IsNullOrWhiteSpace(item))
            {
                continue;
            }

            int separator = item.IndexOf('=');
            if (separator <= 0)
            {
                context.Add(new KeyValuePair<string, string>("ctx", item));
                continue;
            }

            context.Add(new KeyValuePair<string, string>(
                item[..separator],
                item[(separator + 1)..]));
        }

        return context;
    }

    private static double NormalizeTime(double value)
        => double.IsFinite(value) && value > 0.0 ? value : 0.0;

    private sealed class JournalDto
    {
        [JsonProperty("schema")]
        public int Schema { get; set; }

        [JsonProperty("dropped")]
        public long Dropped { get; set; }

        [JsonProperty("entries")]
        public List<EntryDto> Entries { get; } = new();
    }

    private sealed class EntryDto
    {
        [JsonProperty("sequence")]
        public long Sequence { get; set; }

        [JsonProperty("time")]
        public double Time { get; set; }

        [JsonProperty("category")]
        public string? Category { get; set; }

        [JsonProperty("level")]
        public string? Level { get; set; }

        [JsonProperty("message")]
        public string? Message { get; set; }

        [JsonProperty("galaxy")]
        public string? Galaxy { get; set; }

        [JsonProperty("sector")]
        public string? Sector { get; set; }

        [JsonProperty("system")]
        public string? System { get; set; }

        [JsonProperty("planet")]
        public string? Planet { get; set; }

        [JsonProperty("context")]
        public List<string> Context { get; set; } = new();

        [JsonProperty("exception")]
        public string? Exception { get; set; }
    }
}