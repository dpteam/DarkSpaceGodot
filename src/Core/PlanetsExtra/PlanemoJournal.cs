using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Запись журнала планет-сирот: открытие, сканирование, заявка и производные награды.</summary>
public sealed record PlanemoJournalEntry
{
    /// <summary>Стабильный идентификатор планеты-сироты.</summary>
    public ulong Id { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Номер слота в системе.</summary>
    public int SlotIndex { get; init; }

    /// <summary>Игровая секунда первого открытия.</summary>
    public long FirstSeenGameSecond { get; init; }

    /// <summary>Игровая секунда последнего сканирования.</summary>
    public long LastScanGameSecond { get; init; }

    /// <summary>Сколько раз объект сканировали.</summary>
    public int ScanCount { get; init; }

    /// <summary>Заявлена ли находка (забрана награда/поставлена база).</summary>
    public bool Claimed { get; init; }

    /// <summary>Игровая секунда заявки (0 — ещё не заявлена).</summary>
    public long ClaimedGameSecond { get; init; }

    /// <summary>Записаны ли исследовательские данные.</summary>
    public bool ResearchRecorded { get; init; }

    /// <summary>Записан ли контракт на находку.</summary>
    public bool ContractRecorded { get; init; }

    /// <summary>Поставлена ли стоянка/база.</summary>
    public bool BaseRecorded { get; init; }
}

/// <summary>
/// Журнал открытий и заявок планет-сирот с JSON round-trip для сейва и сети.
/// </summary>
/// <remarks>
/// <para>
/// Записи хранятся в <see cref="SortedDictionary{TKey, TValue}"/> по идентификатору, поэтому
/// перечисление и JSON детерминированы и не зависят от порядка встреч. Повторное сканирование
/// увеличивает счётчик, но не создаёт дубликат; флаги заявки и производных наград ставятся один раз.
/// </para>
/// <para>
/// Журнал не входит в <c>SimulationSnapshot</c> и golden-снимок: это сессионные открытия мира.
/// </para>
/// </remarks>
public sealed class PlanemoJournal
{
    /// <summary>Текущая версия схемы JSON журнала.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число сканирований одной планеты-сироты в журнале.</summary>
    public const int MaxScanCount = 1_000_000;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    private readonly SortedDictionary<ulong, PlanemoJournalEntry> _entries = new();

    /// <summary>Число записей журнала.</summary>
    public int Count => _entries.Count;

    /// <summary>Записи журнала в порядке возрастания идентификатора.</summary>
    public IReadOnlyList<PlanemoJournalEntry> Entries
    {
        get
        {
            var list = new List<PlanemoJournalEntry>(_entries.Count);
            foreach (KeyValuePair<ulong, PlanemoJournalEntry> pair in _entries)
            {
                list.Add(pair.Value);
            }

            return list;
        }
    }

    /// <summary>Открыта ли планета-сирота с заданным идентификатором.</summary>
    /// <param name="planemoId">Идентификатор экземпляра.</param>
    public bool IsDiscovered(ulong planemoId) => _entries.ContainsKey(planemoId);

    /// <summary>Заявлена ли находка с заданным идентификатором.</summary>
    /// <param name="planemoId">Идентификатор экземпляра.</param>
    public bool IsClaimed(ulong planemoId)
        => _entries.TryGetValue(planemoId, out PlanemoJournalEntry? entry) && entry.Claimed;

    /// <summary>Возвращает запись журнала или <see langword="null"/>.</summary>
    /// <param name="planemoId">Идентификатор экземпляра.</param>
    public PlanemoJournalEntry? GetEntry(ulong planemoId)
        => _entries.TryGetValue(planemoId, out PlanemoJournalEntry? entry) ? entry : null;

    /// <summary>
    /// Записывает сканирование: при первом — открытие, при повторном — счётчик и время.
    /// </summary>
    /// <param name="planemo">Экземпляр планеты-сироты.</param>
    /// <param name="gameSecond">Игровая секунда сканирования (неотрицательная).</param>
    /// <returns>Признак первого открытия и итоговый счётчик сканирований.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если игровая секунда отрицательна.</exception>
    public (bool IsNew, int ScanCount) RecordScan(PlanemoInstance planemo, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        RequireSecond(gameSecond);
        if (_entries.TryGetValue(planemo.Id, out PlanemoJournalEntry? existing))
        {
            int count = Math.Min(MaxScanCount, existing.ScanCount + 1);
            _entries[planemo.Id] = existing with
            {
                ScanCount = count,
                LastScanGameSecond = Math.Max(existing.LastScanGameSecond, gameSecond),
            };
            return (false, count);
        }

        _entries.Add(
            planemo.Id,
            new PlanemoJournalEntry
            {
                Id = planemo.Id,
                GalaxyIndex = planemo.GalaxyIndex,
                SystemIndex = planemo.SystemIndex,
                SlotIndex = planemo.SlotIndex,
                FirstSeenGameSecond = gameSecond,
                LastScanGameSecond = gameSecond,
                ScanCount = 1,
            });
        return (true, 1);
    }

    /// <summary>
    /// Записывает заявку находки и производные награды (исследование, контракт, стоянка).
    /// </summary>
    /// <param name="planemo">Экземпляр планеты-сироты.</param>
    /// <param name="gameSecond">Игровая секунда заявки (неотрицательная).</param>
    /// <param name="researchRecorded">Записаны ли исследовательские данные.</param>
    /// <param name="contractRecorded">Записан ли контракт.</param>
    /// <param name="baseRecorded">Поставлена ли стоянка.</param>
    /// <returns>Обновлённая запись журнала.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если игровая секунда отрицательна.</exception>
    /// <exception cref="InvalidOperationException">Если объект ещё не открыт сканированием.</exception>
    public PlanemoJournalEntry RecordClaim(
        PlanemoInstance planemo,
        long gameSecond,
        bool researchRecorded,
        bool contractRecorded,
        bool baseRecorded)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        RequireSecond(gameSecond);
        if (!_entries.TryGetValue(planemo.Id, out PlanemoJournalEntry? existing))
        {
            throw new InvalidOperationException(
                "Нельзя заявить находку планеты-сироты до первого сканирования.");
        }

        PlanemoJournalEntry updated = existing with
        {
            Claimed = true,
            // Время первой заявки не перезаписывается: повторная команда не «омолаживает» находку.
            ClaimedGameSecond = existing.Claimed ? existing.ClaimedGameSecond : gameSecond,
            ResearchRecorded = existing.ResearchRecorded || researchRecorded,
            ContractRecorded = existing.ContractRecorded || contractRecorded,
            BaseRecorded = existing.BaseRecorded || baseRecorded,
        };
        _entries[planemo.Id] = updated;
        return updated;
    }

    /// <summary>Сериализует журнал в детерминированную JSON-строку.</summary>
    public string ToJson()
    {
        var document = new JsonJournalDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            Entries = new List<JsonJournalEntry>(_entries.Count),
        };
        foreach (KeyValuePair<ulong, PlanemoJournalEntry> pair in _entries)
        {
            PlanemoJournalEntry entry = pair.Value;
            document.Entries.Add(new JsonJournalEntry
            {
                Id = entry.Id,
                GalaxyIndex = entry.GalaxyIndex,
                SystemIndex = entry.SystemIndex,
                SlotIndex = entry.SlotIndex,
                FirstSeenGameSecond = entry.FirstSeenGameSecond,
                LastScanGameSecond = entry.LastScanGameSecond,
                ScanCount = entry.ScanCount,
                Claimed = entry.Claimed,
                ClaimedGameSecond = entry.ClaimedGameSecond,
                ResearchRecorded = entry.ResearchRecorded,
                ContractRecorded = entry.ContractRecorded,
                BaseRecorded = entry.BaseRecorded,
            });
        }

        return JsonConvert.SerializeObject(document, JsonSettings);
    }

    /// <summary>Разбирает журнал из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, имеет чужую схему или некорректные записи.</exception>
    public static PlanemoJournal FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой журнал планет-сирот.");
        }

        JsonJournalDocument? document;
        try
        {
            document = JsonConvert.DeserializeObject<JsonJournalDocument>(json, JsonSettings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Журнал планет-сирот повреждён.", ex);
        }

        if (document == null)
        {
            throw new InvalidDataException("Журнал планет-сирот не содержит данных.");
        }

        if (document.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы журнала планет-сирот: {document.SchemaVersion}.");
        }

        if (document.Entries == null)
        {
            throw new InvalidDataException("Журнал планет-сирот не содержит списка записей.");
        }

        var journal = new PlanemoJournal();
        foreach (JsonJournalEntry? entry in document.Entries)
        {
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись в журнале планет-сирот.");
            }

            ValidateEntry(entry);
            if (journal._entries.ContainsKey(entry.Id))
            {
                throw new InvalidDataException($"Дубликат планеты-сироты в журнале: {entry.Id}.");
            }

            journal._entries.Add(
                entry.Id,
                new PlanemoJournalEntry
                {
                    Id = entry.Id,
                    GalaxyIndex = entry.GalaxyIndex,
                    SystemIndex = entry.SystemIndex,
                    SlotIndex = entry.SlotIndex,
                    FirstSeenGameSecond = entry.FirstSeenGameSecond,
                    LastScanGameSecond = entry.LastScanGameSecond,
                    ScanCount = Math.Min(MaxScanCount, Math.Max(1, entry.ScanCount)),
                    Claimed = entry.Claimed,
                    ClaimedGameSecond = entry.Claimed ? Math.Max(0L, entry.ClaimedGameSecond) : 0L,
                    ResearchRecorded = entry.ResearchRecorded,
                    ContractRecorded = entry.ContractRecorded,
                    BaseRecorded = entry.BaseRecorded,
                });
        }

        return journal;
    }

    /// <summary>Пытается разобрать журнал без исключения.</summary>
    /// <param name="json">JSON журнала.</param>
    /// <param name="journal">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON разобран и валиден.</returns>
    public static bool TryFromJson(string? json, out PlanemoJournal? journal)
    {
        journal = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            journal = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void ValidateEntry(JsonJournalEntry entry)
    {
        if (entry.GalaxyIndex < 0 || entry.SystemIndex < 0 || entry.SlotIndex < 0)
        {
            throw new InvalidDataException("Отрицательный индекс галактики, системы или слота в журнале.");
        }

        if (entry.FirstSeenGameSecond < 0 || entry.LastScanGameSecond < 0 || entry.ClaimedGameSecond < 0)
        {
            throw new InvalidDataException("Отрицательное время в журнале планет-сирот.");
        }

        if (entry.LastScanGameSecond < entry.FirstSeenGameSecond)
        {
            throw new InvalidDataException("Последнее сканирование раньше первого открытия.");
        }

        if (entry.ScanCount < 1)
        {
            throw new InvalidDataException("Счётчик сканирований должен быть положительным.");
        }

        if (entry.Claimed && entry.ClaimedGameSecond < entry.FirstSeenGameSecond)
        {
            throw new InvalidDataException("Заявка находки раньше её первого открытия.");
        }

        if (!entry.Claimed && (entry.ResearchRecorded || entry.ContractRecorded || entry.BaseRecorded))
        {
            throw new InvalidDataException("Производные награды записаны без заявки находки.");
        }
    }

    private static void RequireSecond(long gameSecond)
    {
        if (gameSecond < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(gameSecond),
                gameSecond,
                "Игровая секунда не может быть отрицательной.");
        }
    }

    private sealed class JsonJournalDocument
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        public List<JsonJournalEntry>? Entries { get; set; } = new();
    }

    private sealed class JsonJournalEntry
    {
        public ulong Id { get; set; }

        public int GalaxyIndex { get; set; }

        public int SystemIndex { get; set; }

        public int SlotIndex { get; set; }

        public long FirstSeenGameSecond { get; set; }

        public long LastScanGameSecond { get; set; }

        public int ScanCount { get; set; }

        public bool Claimed { get; set; }

        public long ClaimedGameSecond { get; set; }

        public bool ResearchRecorded { get; set; }

        public bool ContractRecorded { get; set; }

        public bool BaseRecorded { get; set; }
    }
}