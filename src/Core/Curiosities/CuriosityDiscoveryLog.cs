using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Curiosities;

/// <summary>
/// Журнал открытий и сканирований диковинок космоса с JSON round-trip для будущего сейва.
/// </summary>
/// <remarks>
/// <para>
/// Записи хранятся в <see cref="SortedDictionary{TKey, TValue}"/> по идентификатору экземпляра,
/// поэтому перечисление и JSON детерминированы и не зависят от порядка находок.
/// Повторное сканирование увеличивает счётчик <see cref="CuriosityDiscoveryEntry.ScanCount"/>
/// и обновляет время последнего сканирования, но не создаёт дубликат.
/// </para>
/// <para>
/// Формат JSON — инвариантная культура, <c>TypeNameHandling.None</c>; загрузка проверяет версию схемы,
/// дубликаты и корректность полей и бросает <see cref="InvalidDataException"/> на битых данных.
/// </para>
/// </remarks>
public sealed class CuriosityDiscoveryLog
{
    /// <summary>Текущая версия схемы JSON журнала открытий.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    private readonly SortedDictionary<ulong, CuriosityDiscoveryEntry> _entries = new();

    /// <summary>Число открытых диковинок в журнале.</summary>
    public int Count => _entries.Count;

    /// <summary>Записи журнала в порядке возрастания идентификатора экземпляра.</summary>
    public IReadOnlyList<CuriosityDiscoveryEntry> Entries
    {
        get
        {
            var list = new List<CuriosityDiscoveryEntry>(_entries.Count);
            foreach (KeyValuePair<ulong, CuriosityDiscoveryEntry> pair in _entries)
            {
                list.Add(pair.Value);
            }

            return list;
        }
    }

    /// <summary>Проверяет, открыта ли диковинка с заданным идентификатором.</summary>
    /// <param name="curiosityId">Идентификатор экземпляра.</param>
    public bool IsDiscovered(ulong curiosityId) => _entries.ContainsKey(curiosityId);

    /// <summary>Возвращает запись журнала по идентификатору или <see langword="null"/>.</summary>
    /// <param name="curiosityId">Идентификатор экземпляра.</param>
    public CuriosityDiscoveryEntry? GetEntry(ulong curiosityId)
        => _entries.TryGetValue(curiosityId, out CuriosityDiscoveryEntry? entry) ? entry : null;

    /// <summary>
    /// Отмечает диковинку как открытую без увеличения счётчика повторных сканирований.
    /// </summary>
    /// <param name="instance">Экземпляр диковинки.</param>
    /// <param name="gameSecond">Игровая секунда открытия (неотрицательная).</param>
    /// <returns>Истина, если запись создана впервые; ложь, если диковинка уже была открыта.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="gameSecond"/> отрицателен.</exception>
    public bool RecordDiscovery(CuriosityInstance instance, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(instance);
        RequireSecond(gameSecond);
        if (_entries.ContainsKey(instance.Id))
        {
            return false;
        }

        _entries.Add(
            instance.Id,
            new CuriosityDiscoveryEntry
            {
                Id = instance.Id,
                TypeId = instance.TypeId,
                Name = instance.Name,
                Kind = instance.Kind,
                Rarity = instance.Rarity,
                GalaxyIndex = instance.GalaxyIndex,
                SystemIndex = instance.SystemIndex,
                HostBodyIndex = instance.HostBodyIndex,
                DiscoveredAtSecond = gameSecond,
                ScanCount = 1,
                LastScanSecond = gameSecond,
            });
        return true;
    }

    /// <summary>
    /// Отмечает диковинку из снимка как открытую без увеличения счётчика повторных сканирований.
    /// </summary>
    /// <param name="snapshot">Снимок диковинки.</param>
    /// <param name="gameSecond">Игровая секунда открытия (неотрицательная).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="gameSecond"/> отрицателен.</exception>
    public bool RecordDiscovery(CuriositySnapshot snapshot, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return RecordDiscovery(snapshot.ToInstance(), gameSecond);
    }

    /// <summary>
    /// Записывает сканирование диковинки: при первом — создаёт запись, при повторном — увеличивает счётчик.
    /// </summary>
    /// <param name="instance">Экземпляр диковинки.</param>
    /// <param name="gameSecond">Игровая секунда сканирования (неотрицательная).</param>
    /// <returns>Результат сканирования, включая признак первой находки и текст награды.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="gameSecond"/> отрицателен.</exception>
    public CuriosityScanResult RecordScan(CuriosityInstance instance, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return RecordScanCore(
            instance.Id,
            instance.TypeId,
            instance.Name,
            instance.Kind,
            instance.Rarity,
            instance.GalaxyIndex,
            instance.SystemIndex,
            instance.HostBodyIndex,
            instance.RewardKind,
            instance.RewardText,
            gameSecond);
    }

    /// <summary>
    /// Записывает сканирование диковинки из снимка.
    /// </summary>
    /// <param name="snapshot">Снимок диковинки.</param>
    /// <param name="gameSecond">Игровая секунда сканирования (неотрицательная).</param>
    /// <returns>Результат сканирования.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="gameSecond"/> отрицателен.</exception>
    public CuriosityScanResult RecordScan(CuriositySnapshot snapshot, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return RecordScanCore(
            snapshot.Id,
            snapshot.TypeId,
            snapshot.Name,
            snapshot.Kind,
            snapshot.Rarity,
            snapshot.GalaxyIndex,
            snapshot.SystemIndex,
            snapshot.HostBodyIndex,
            snapshot.RewardKind,
            snapshot.RewardText,
            gameSecond);
    }

    /// <summary>Сериализует журнал в детерминированную JSON-строку (инвариантная культура).</summary>
    public string ToJson()
    {
        var document = new JsonLogDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            Entries = new List<JsonLogEntry>(_entries.Count),
        };
        foreach (KeyValuePair<ulong, CuriosityDiscoveryEntry> pair in _entries)
        {
            CuriosityDiscoveryEntry entry = pair.Value;
            document.Entries.Add(new JsonLogEntry
            {
                Id = entry.Id,
                TypeId = entry.TypeId,
                Name = entry.Name,
                Kind = entry.Kind,
                Rarity = entry.Rarity,
                GalaxyIndex = entry.GalaxyIndex,
                SystemIndex = entry.SystemIndex,
                HostBodyIndex = entry.HostBodyIndex,
                DiscoveredAtSecond = entry.DiscoveredAtSecond,
                ScanCount = entry.ScanCount,
                LastScanSecond = entry.LastScanSecond,
            });
        }

        return JsonConvert.SerializeObject(document, JsonSettings);
    }

    /// <summary>Десериализует журнал открытий из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Восстановленный журнал открытий.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, имеет неподдерживаемую схему или некорректные записи.</exception>
    public static CuriosityDiscoveryLog FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой журнал открытий диковинок.");
        }

        JsonLogDocument? document;
        try
        {
            document = JsonConvert.DeserializeObject<JsonLogDocument>(json, JsonSettings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Журнал открытий диковинок повреждён.", ex);
        }

        if (document == null)
        {
            throw new InvalidDataException("Журнал открытий диковинок не содержит данных.");
        }

        if (document.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы журнала открытий: {document.SchemaVersion}.");
        }

        if (document.Entries == null)
        {
            throw new InvalidDataException("Журнал открытий не содержит списка записей.");
        }

        var log = new CuriosityDiscoveryLog();
        foreach (JsonLogEntry? entry in document.Entries)
        {
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись в журнале открытий.");
            }

            ValidateEntry(entry);
            if (log._entries.ContainsKey(entry.Id))
            {
                throw new InvalidDataException($"Дубликат идентификатора диковинки в журнале: {entry.Id}.");
            }

            log._entries.Add(
                entry.Id,
                new CuriosityDiscoveryEntry
                {
                    Id = entry.Id,
                    TypeId = entry.TypeId!,
                    Name = entry.Name!,
                    Kind = entry.Kind,
                    Rarity = entry.Rarity,
                    GalaxyIndex = entry.GalaxyIndex,
                    SystemIndex = entry.SystemIndex,
                    HostBodyIndex = entry.HostBodyIndex,
                    DiscoveredAtSecond = entry.DiscoveredAtSecond,
                    ScanCount = entry.ScanCount,
                    LastScanSecond = entry.LastScanSecond,
                });
        }

        return log;
    }

    private CuriosityScanResult RecordScanCore(
        ulong id,
        string typeId,
        string name,
        CuriosityKind kind,
        CuriosityRarity rarity,
        int galaxyIndex,
        int systemIndex,
        int hostBodyIndex,
        CuriosityRewardKind rewardKind,
        string rewardText,
        long gameSecond)
    {
        RequireSecond(gameSecond);
        if (_entries.TryGetValue(id, out CuriosityDiscoveryEntry? existing))
        {
            CuriosityDiscoveryEntry updated = existing with
            {
                ScanCount = existing.ScanCount + 1,
                LastScanSecond = gameSecond,
            };
            _entries[id] = updated;
            return new CuriosityScanResult(id, false, updated.ScanCount, rewardKind, rewardText);
        }

        _entries.Add(
            id,
            new CuriosityDiscoveryEntry
            {
                Id = id,
                TypeId = typeId,
                Name = name,
                Kind = kind,
                Rarity = rarity,
                GalaxyIndex = galaxyIndex,
                SystemIndex = systemIndex,
                HostBodyIndex = hostBodyIndex,
                DiscoveredAtSecond = gameSecond,
                ScanCount = 1,
                LastScanSecond = gameSecond,
            });
        return new CuriosityScanResult(id, true, 1, rewardKind, rewardText);
    }

    private static void ValidateEntry(JsonLogEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.TypeId))
        {
            throw new InvalidDataException("Запись журнала открытий не содержит типа диковинки.");
        }

        if (string.IsNullOrWhiteSpace(entry.Name))
        {
            throw new InvalidDataException("Запись журнала открытий не содержит имени диковинки.");
        }

        if (!Enum.IsDefined(typeof(CuriosityKind), entry.Kind))
        {
            throw new InvalidDataException("Неизвестная категория диковинки в журнале открытий.");
        }

        if (!Enum.IsDefined(typeof(CuriosityRarity), entry.Rarity))
        {
            throw new InvalidDataException("Неизвестная редкость диковинки в журнале открытий.");
        }

        if (entry.GalaxyIndex < 0 || entry.SystemIndex < 0)
        {
            throw new InvalidDataException("Отрицательный индекс галактики или системы в журнале открытий.");
        }

        if (entry.HostBodyIndex < -1)
        {
            throw new InvalidDataException("Некорректный индекс планеты-хозяина в журнале открытий.");
        }

        if (entry.DiscoveredAtSecond < 0 || entry.LastScanSecond < 0)
        {
            throw new InvalidDataException("Отрицательное время открытия или сканирования в журнале.");
        }

        if (entry.ScanCount < 1)
        {
            throw new InvalidDataException("Счётчик сканирований должен быть положительным.");
        }

        if (entry.LastScanSecond < entry.DiscoveredAtSecond)
        {
            throw new InvalidDataException("Последнее сканирование раньше первого открытия.");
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

    private sealed class JsonLogDocument
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        public List<JsonLogEntry>? Entries { get; set; } = new();
    }

    private sealed class JsonLogEntry
    {
        public ulong Id { get; set; }

        public string? TypeId { get; set; }

        public string? Name { get; set; }

        public CuriosityKind Kind { get; set; }

        public CuriosityRarity Rarity { get; set; }

        public int GalaxyIndex { get; set; }

        public int SystemIndex { get; set; }

        public int HostBodyIndex { get; set; } = -1;

        public long DiscoveredAtSecond { get; set; }

        public int ScanCount { get; set; }

        public long LastScanSecond { get; set; }
    }
}
