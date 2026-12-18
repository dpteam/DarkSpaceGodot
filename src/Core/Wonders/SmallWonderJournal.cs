using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.Wonders;

/// <summary>Сохранённая запись журнала об одном маленьком чуде.</summary>
public sealed class SmallWonderRecord
{
    internal SmallWonderRecord(string id)
    {
        Id = id;
    }

    /// <summary>Идентификатор чуда из каталога.</summary>
    public string Id { get; }

    /// <summary>Сколько раз чудо срабатывало.</summary>
    public int DiscoveredCount { get; internal set; }

    /// <summary>Игровая секунда первого срабатывания.</summary>
    public long FirstSeenSecond { get; internal set; }

    /// <summary>Игровая секунда последнего срабатывания.</summary>
    public long LastSeenSecond { get; internal set; }

    /// <summary>Выдана ли награда.</summary>
    public bool RewardClaimed { get; internal set; }

    /// <summary>Израсходовано ли одноразовое чудо.</summary>
    public bool OneShotConsumed { get; internal set; }

    /// <summary>Идентификатор выданной награды.</summary>
    public string RewardId { get; internal set; } = string.Empty;

    /// <summary>Подпись выданной награды на момент открытия.</summary>
    public string RewardTitle { get; internal set; } = string.Empty;

    /// <summary>Вид выданной награды.</summary>
    public SmallWonderRewardKind RewardKind { get; internal set; }
}

/// <summary>
/// Журнал маленьких чудес: открытия, одноразовое состояние и кулдауны, с детерминированным JSON.
/// </summary>
/// <remarks>
/// <para>
/// Журнал не зависит от движка и часов: время приходит только извне в секундах. Повторное
/// срабатывание чуда увеличивает счётчик, но не дублирует запись и награду. Одноразовые чудеса
/// после первого срабатывания помечаются <see cref="SmallWonderRecord.OneShotConsumed"/> и больше
/// не запускаются в этом мире.
/// </para>
/// <para>
/// JSON детерминирован: записи сериализуются в порядке идентификаторов (ordinal), схема
/// версионируется <see cref="CurrentSchemaVersion"/>. При разборе неизвестные идентификаторы
/// пропускаются ради совместимости, а структурно некорректные данные отклоняются
/// <see cref="InvalidDataException"/>.
/// </para>
/// </remarks>
public sealed class SmallWonderJournal
{
    /// <summary>Текущая версия схемы журнала.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число записей журнала (защита от раздутого JSON).</summary>
    public const int MaxRecords = 256;

    /// <summary>Максимальный счётчик срабатываний одной записи.</summary>
    public const int MaxDiscoveredCount = 100000;

    private readonly SortedDictionary<string, SmallWonderRecord> _records = new(StringComparer.Ordinal);

    /// <summary>Создаёт пустой журнал для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public SmallWonderJournal(ulong worldSeed)
    {
        WorldSeed = worldSeed;
    }

    /// <summary>Создаёт пустой журнал с нулевым мировым сидом.</summary>
    public SmallWonderJournal()
        : this(0UL)
    {
    }

    /// <summary>Мировой сид, к которому относится журнал.</summary>
    public ulong WorldSeed { get; private set; }

    /// <summary>Число записей журнала.</summary>
    public int Count => _records.Count;

    /// <summary>Записи журнала в порядке идентификаторов (ordinal).</summary>
    public IReadOnlyList<SmallWonderRecord> Records
    {
        get
        {
            var list = new List<SmallWonderRecord>(_records.Count);
            foreach (KeyValuePair<string, SmallWonderRecord> pair in _records)
            {
                list.Add(pair.Value);
            }

            return list;
        }
    }

    /// <summary>Идентификаторы израсходованных одноразовых чудес.</summary>
    public IReadOnlyList<string> ConsumedIds
    {
        get
        {
            var list = new List<string>();
            foreach (KeyValuePair<string, SmallWonderRecord> pair in _records)
            {
                if (pair.Value.OneShotConsumed)
                {
                    list.Add(pair.Key);
                }
            }

            return list;
        }
    }

    /// <summary>Открыто ли чудо хотя бы один раз.</summary>
    /// <param name="wonderId">Идентификатор чуда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="wonderId"/> равен <see langword="null"/>.</exception>
    public bool IsDiscovered(string wonderId)
    {
        ArgumentNullException.ThrowIfNull(wonderId);
        return _records.ContainsKey(wonderId);
    }

    /// <summary>Израсходовано ли одноразовое чудо.</summary>
    /// <param name="wonderId">Идентификатор чуда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="wonderId"/> равен <see langword="null"/>.</exception>
    public bool IsConsumed(string wonderId)
    {
        ArgumentNullException.ThrowIfNull(wonderId);
        return _records.TryGetValue(wonderId, out SmallWonderRecord? record) && record.OneShotConsumed;
    }

    /// <summary>Пытается получить запись журнала.</summary>
    /// <param name="wonderId">Идентификатор чуда.</param>
    /// <param name="record">Запись или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="wonderId"/> равен <see langword="null"/>.</exception>
    public bool TryGetRecord(string wonderId, out SmallWonderRecord? record)
    {
        ArgumentNullException.ThrowIfNull(wonderId);
        return _records.TryGetValue(wonderId, out record);
    }

    /// <summary>Полностью очищает журнал и задаёт новый мировой сид.</summary>
    /// <param name="worldSeed">Новый мировой сид.</param>
    public void Reset(ulong worldSeed)
    {
        _records.Clear();
        WorldSeed = worldSeed;
    }

    /// <summary>
    /// Пытается записать срабатывание чуда с учётом одноразовости, кулдауна и монотонности времени.
    /// </summary>
    /// <param name="definition">Описание чуда.</param>
    /// <param name="simTime">Игровое время, секунды (конечное и неотрицательное).</param>
    /// <returns>Результат попытки; успешный результат несёт признаки новой записи и награды.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если игровое время некорректно.</exception>
    public SmallWonderTriggerResult TryTrigger(SmallWonderDefinition definition, double simTime)
    {
        ArgumentNullException.ThrowIfNull(definition);
        long second = SmallWonderTime.GameSecond(simTime);

        if (!_records.TryGetValue(definition.Id, out SmallWonderRecord? record))
        {
            record = new SmallWonderRecord(definition.Id)
            {
                DiscoveredCount = 1,
                FirstSeenSecond = second,
                LastSeenSecond = second,
            };
            _records.Add(definition.Id, record);
            ApplyReward(definition, record);
            if (definition.OneShot)
            {
                record.OneShotConsumed = true;
            }

            return SmallWonderTriggerResult.Success(definition, second, journalEntryCreated: true, rewardGranted: true);
        }

        if (definition.OneShot && record.OneShotConsumed)
        {
            return SmallWonderTriggerResult.Reject(SmallWonderTriggerOutcome.Consumed, definition, second);
        }

        if (second < record.LastSeenSecond)
        {
            return SmallWonderTriggerResult.Reject(SmallWonderTriggerOutcome.TimeRegression, definition, second);
        }

        if (definition.CooldownSeconds > 0.0)
        {
            double readyAt = record.LastSeenSecond + definition.CooldownSeconds;
            if (second < readyAt)
            {
                return SmallWonderTriggerResult.Reject(
                    SmallWonderTriggerOutcome.OnCooldown,
                    definition,
                    second,
                    readyAt - second);
            }
        }

        if (record.DiscoveredCount >= MaxDiscoveredCount)
        {
            record.DiscoveredCount = MaxDiscoveredCount;
        }
        else
        {
            record.DiscoveredCount++;
        }

        record.LastSeenSecond = second;
        bool rewardGranted = ApplyReward(definition, record);
        if (definition.OneShot)
        {
            record.OneShotConsumed = true;
        }

        return SmallWonderTriggerResult.Success(definition, second, journalEntryCreated: false, rewardGranted);
    }

    /// <summary>Сериализует журнал в детерминированный JSON.</summary>
    public string ToJson()
    {
        var data = new SmallWonderJournalData
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = WorldSeed,
            Records = new List<SmallWonderRecordData>(_records.Count),
        };

        foreach (KeyValuePair<string, SmallWonderRecord> pair in _records)
        {
            SmallWonderRecord record = pair.Value;
            data.Records.Add(new SmallWonderRecordData
            {
                Id = record.Id,
                DiscoveredCount = record.DiscoveredCount,
                FirstSeenSecond = record.FirstSeenSecond,
                LastSeenSecond = record.LastSeenSecond,
                RewardClaimed = record.RewardClaimed,
                OneShotConsumed = record.OneShotConsumed,
                RewardId = record.RewardId,
                RewardTitle = record.RewardTitle,
                RewardKind = (int)record.RewardKind,
            });
        }

        return SmallWonderJson.SerializeJournal(data);
    }

    /// <summary>Восстанавливает журнал из JSON, созданного <see cref="ToJson"/>.</summary>
    /// <param name="json">JSON журнала.</param>
    /// <returns>Новый журнал.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён, схема несовместима или данные некорректны.</exception>
    public static SmallWonderJournal FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        SmallWonderJournalData data = SmallWonderJson.DeserializeJournal(json);
        if (data.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая схема журнала маленьких чудес: {data.SchemaVersion}.");
        }

        if (data.Records is null)
        {
            throw new InvalidDataException("Журнал маленьких чудес не содержит списка записей.");
        }

        if (data.Records.Count > MaxRecords)
        {
            throw new InvalidDataException($"Журнал маленьких чудес содержит больше {MaxRecords} записей.");
        }

        var journal = new SmallWonderJournal(data.WorldSeed);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < data.Records.Count; i++)
        {
            SmallWonderRecordData item = data.Records[i]
                ?? throw new InvalidDataException($"Запись журнала #{i} пуста.");
            string id = item.Id ?? string.Empty;
            if (id.Length == 0 || id.Length > SmallWonderDefinition.MaxIdLength)
            {
                throw new InvalidDataException($"Запись журнала #{i} содержит некорректный идентификатор.");
            }

            if (!seen.Add(id))
            {
                throw new InvalidDataException($"Дубликат идентификатора в журнале маленьких чудес: {id}.");
            }

            SmallWonderDefinition? definition = SmallWonderCatalog.Find(id);
            if (definition is null)
            {
                // Каталог может измениться между версиями: неизвестную запись пропускаем.
                continue;
            }

            if (item.DiscoveredCount < 1 || item.DiscoveredCount > MaxDiscoveredCount)
            {
                throw new InvalidDataException($"Запись «{id}» содержит некорректный счётчик срабатываний.");
            }

            if (item.FirstSeenSecond < 0 || item.LastSeenSecond < item.FirstSeenSecond)
            {
                throw new InvalidDataException($"Запись «{id}» содержит некорректные отметки времени.");
            }

            if (item.OneShotConsumed && !definition.OneShot)
            {
                throw new InvalidDataException($"Запись «{id}» помечена израсходованной, хотя чудо не одноразовое.");
            }

            if (!Enum.IsDefined(typeof(SmallWonderRewardKind), item.RewardKind))
            {
                throw new InvalidDataException($"Запись «{id}» содержит неизвестный вид награды.");
            }

            if (item.RewardClaimed && (string.IsNullOrWhiteSpace(item.RewardId) || string.IsNullOrWhiteSpace(item.RewardTitle)))
            {
                throw new InvalidDataException($"Запись «{id}» не содержит выданной награды.");
            }

            var record = new SmallWonderRecord(id)
            {
                DiscoveredCount = item.DiscoveredCount,
                FirstSeenSecond = item.FirstSeenSecond,
                LastSeenSecond = item.LastSeenSecond,
                RewardClaimed = item.RewardClaimed,
                OneShotConsumed = item.OneShotConsumed,
                RewardId = item.RewardClaimed ? item.RewardId : string.Empty,
                RewardTitle = item.RewardClaimed ? item.RewardTitle : string.Empty,
                RewardKind = (SmallWonderRewardKind)item.RewardKind,
            };
            journal._records.Add(id, record);
        }

        return journal;
    }

    private static bool ApplyReward(SmallWonderDefinition definition, SmallWonderRecord record)
    {
        if (record.RewardClaimed)
        {
            return false;
        }

        record.RewardClaimed = true;
        record.RewardId = definition.Reward.Id;
        record.RewardTitle = definition.Reward.Title;
        record.RewardKind = definition.Reward.Kind;
        return true;
    }
}
