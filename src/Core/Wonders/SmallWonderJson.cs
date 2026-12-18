using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Wonders;

/// <summary>DTO описания награды для JSON.</summary>
internal sealed class SmallWonderRewardData
{
    /// <summary>Вид награды (число перечисления).</summary>
    public int Kind { get; set; }

    /// <summary>Идентификатор токена награды.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Подпись награды.</summary>
    public string Title { get; set; } = string.Empty;
}

/// <summary>DTO описания маленького чуда для JSON.</summary>
internal sealed class SmallWonderDefinitionData
{
    /// <summary>Стабильный идентификатор чуда.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Каталожный номер.</summary>
    public string CatalogId { get; set; } = string.Empty;

    /// <summary>Пространство (число перечисления).</summary>
    public int Realm { get; set; }

    /// <summary>Редкость (число перечисления).</summary>
    public int Rarity { get; set; }

    /// <summary>Способ обнаружения (число перечисления).</summary>
    public int Trigger { get; set; }

    /// <summary>Одноразовость.</summary>
    public bool OneShot { get; set; }

    /// <summary>Кулдаун, секунды.</summary>
    public double CooldownSeconds { get; set; }

    /// <summary>Радиус срабатывания в единицах площадки.</summary>
    public double TriggerRadius { get; set; }

    /// <summary>Выдержка, секунды.</summary>
    public double DwellSeconds { get; set; }

    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Запись журнала.</summary>
    public string JournalLine { get; set; } = string.Empty;

    /// <summary>Пояснение поведения.</summary>
    public string BehaviorLine { get; set; } = string.Empty;

    /// <summary>Шутливая пометка.</summary>
    public string HumorLine { get; set; } = string.Empty;

    /// <summary>Награда.</summary>
    public SmallWonderRewardData Reward { get; set; } = new();
}

/// <summary>DTO сохранённой записи журнала маленьких чудес.</summary>
internal sealed class SmallWonderRecordData
{
    /// <summary>Идентификатор чуда.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Сколько раз чудо срабатывало.</summary>
    public int DiscoveredCount { get; set; }

    /// <summary>Игровая секунда первого срабатывания.</summary>
    public long FirstSeenSecond { get; set; }

    /// <summary>Игровая секунда последнего срабатывания.</summary>
    public long LastSeenSecond { get; set; }

    /// <summary>Выдана ли награда.</summary>
    public bool RewardClaimed { get; set; }

    /// <summary>Израсходовано ли одноразовое чудо.</summary>
    public bool OneShotConsumed { get; set; }

    /// <summary>Идентификатор выданной награды.</summary>
    public string RewardId { get; set; } = string.Empty;

    /// <summary>Подпись выданной награды на момент открытия.</summary>
    public string RewardTitle { get; set; } = string.Empty;

    /// <summary>Вид выданной награды.</summary>
    public int RewardKind { get; set; }
}

/// <summary>DTO сохранённого журнала маленьких чудес.</summary>
internal sealed class SmallWonderJournalData
{
    /// <summary>Версия схемы журнала.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Мировой сид, к которому относится журнал.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Записи журнала в порядке идентификаторов.</summary>
    public List<SmallWonderRecordData> Records { get; set; } = new();
}

/// <summary>
/// Детерминированный JSON для каталога и журнала маленьких чудес.
/// </summary>
/// <remarks>
/// Используется компактный формат без отступов, инвариантная культура и отключённое
/// определение типов. Порядок свойств задаётся объявлением DTO, поэтому одинаковые данные
/// всегда дают одинаковую строку.
/// </remarks>
internal static class SmallWonderJson
{
    private static readonly JsonSerializerSettings Settings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
        DateParseHandling = DateParseHandling.None,
        FloatParseHandling = FloatParseHandling.Double,
    };

    /// <summary>Сериализует каталог в JSON-массив.</summary>
    public static string SerializeCatalog(IReadOnlyList<SmallWonderDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var data = new List<SmallWonderDefinitionData>(definitions.Count);
        for (int i = 0; i < definitions.Count; i++)
        {
            data.Add(ToData(definitions[i]));
        }

        return JsonConvert.SerializeObject(data, Settings);
    }

    /// <summary>Разбирает и проверяет JSON-массив описаний чудес.</summary>
    public static IReadOnlyList<SmallWonderDefinition> DeserializeCatalog(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON каталога маленьких чудес.");
        }

        List<SmallWonderDefinitionData>? data;
        try
        {
            data = JsonConvert.DeserializeObject<List<SmallWonderDefinitionData>>(json, Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON каталога маленьких чудес повреждён.", ex);
        }

        if (data is null || data.Count == 0)
        {
            throw new InvalidDataException("JSON каталога маленьких чудес не содержит записей.");
        }

        if (data.Count < SmallWonderCatalog.MinCatalogSize || data.Count > SmallWonderCatalog.MaxCatalogSize)
        {
            throw new InvalidDataException(
                $"Каталог маленьких чудес должен содержать {SmallWonderCatalog.MinCatalogSize}–{SmallWonderCatalog.MaxCatalogSize} записей.");
        }

        var result = new List<SmallWonderDefinition>(data.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < data.Count; i++)
        {
            SmallWonderDefinitionData item = data[i] ?? throw new InvalidDataException($"Запись каталога #{i} пуста.");
            if (!ids.Add(item.Id))
            {
                throw new InvalidDataException($"Дубликат идентификатора чуда в каталоге: {item.Id}.");
            }

            try
            {
                result.Add(FromData(item));
            }
            catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or InvalidOperationException)
            {
                throw new InvalidDataException($"Запись каталога #{i} («{item.Id}») некорректна: {ex.Message}", ex);
            }
        }

        return result;
    }

    /// <summary>Сериализует журнал в JSON.</summary>
    public static string SerializeJournal(SmallWonderJournalData journal)
    {
        ArgumentNullException.ThrowIfNull(journal);
        return JsonConvert.SerializeObject(journal, Settings);
    }

    /// <summary>Разбирает JSON журнала без проверки предметных инвариантов.</summary>
    public static SmallWonderJournalData DeserializeJournal(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON журнала маленьких чудес.");
        }

        SmallWonderJournalData? journal;
        try
        {
            journal = JsonConvert.DeserializeObject<SmallWonderJournalData>(json, Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON журнала маленьких чудес повреждён.", ex);
        }

        return journal ?? throw new InvalidDataException("JSON журнала маленьких чудес не содержит данных.");
    }

    private static SmallWonderDefinitionData ToData(SmallWonderDefinition definition)
    {
        return new SmallWonderDefinitionData
        {
            Id = definition.Id,
            CatalogId = definition.CatalogId,
            Realm = (int)definition.Realm,
            Rarity = (int)definition.Rarity,
            Trigger = (int)definition.Trigger,
            OneShot = definition.OneShot,
            CooldownSeconds = definition.CooldownSeconds,
            TriggerRadius = definition.TriggerRadius,
            DwellSeconds = definition.DwellSeconds,
            Title = definition.Title,
            JournalLine = definition.JournalLine,
            BehaviorLine = definition.BehaviorLine,
            HumorLine = definition.HumorLine,
            Reward = new SmallWonderRewardData
            {
                Kind = (int)definition.Reward.Kind,
                Id = definition.Reward.Id,
                Title = definition.Reward.Title,
            },
        };
    }

    private static SmallWonderDefinition FromData(SmallWonderDefinitionData data)
    {
        if (data.Reward is null)
        {
            throw new InvalidDataException("Описание награды отсутствует.");
        }

        var reward = new SmallWonderReward(
            (SmallWonderRewardKind)data.Reward.Kind,
            data.Reward.Id,
            data.Reward.Title);
        return new SmallWonderDefinition(
            data.Id,
            data.CatalogId,
            (SmallWonderRealm)data.Realm,
            (SmallWonderRarity)data.Rarity,
            (SmallWonderTriggerKind)data.Trigger,
            data.OneShot,
            data.CooldownSeconds,
            data.TriggerRadius,
            data.DwellSeconds,
            data.Title,
            data.JournalLine,
            data.BehaviorLine,
            data.HumorLine,
            reward);
    }
}
