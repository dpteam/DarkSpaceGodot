using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using Newtonsoft.Json;

namespace DarkSpace.Core.ALife;

/// <summary>Сохраняемое состояние трафик-леджера Phase 2a (простые DTO, без производных снимков).</summary>
public sealed class TrafficLedgerSaveData
{
    /// <summary>Текущая версия схемы трафик-леджера.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы структуры.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; set; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; set; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Секунда, до которой обработаны события леджера.</summary>
    public long LastSecond { get; set; }

    /// <summary>Узлы-системы в порядке возрастания упакованного ключа.</summary>
    public List<TrafficNodeSaveData> Nodes { get; set; } = new();

    /// <summary>Маршруты в порядке возрастания RouteId.</summary>
    public List<TrafficRouteSaveData> Routes { get; set; } = new();

    /// <summary>Отправления в пути в порядке (ArrivalSecond, ShipmentId).</summary>
    public List<TrafficShipmentSaveData> Shipments { get; set; } = new();

    /// <summary>Суммарный стартовый запас, единицы.</summary>
    public long InitialStockUnits { get; set; }

    /// <summary>Произведено, единицы.</summary>
    public long ProducedUnits { get; set; }

    /// <summary>Потреблено, единицы.</summary>
    public long ConsumedUnits { get; set; }

    /// <summary>Потеряно, единицы.</summary>
    public long LostUnits { get; set; }

    /// <summary>Потеряно кораблей.</summary>
    public long ShipsLost { get; set; }

    /// <summary>Всего шагов систем.</summary>
    public long TotalSystemSteps { get; set; }

    /// <summary>Всего доставок отправлений.</summary>
    public long TotalShipmentDeliveries { get; set; }

    /// <summary>Всего созданных отправлений.</summary>
    public long TotalShipmentsDispatched { get; set; }

    /// <summary>Заблокировано отправлений из-за лимита.</summary>
    public long BlockedDispatches { get; set; }
}

/// <summary>DTO узла-системы трафик-леджера.</summary>
public sealed class TrafficNodeSaveData
{
    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Имя системы.</summary>
    public string SystemName { get; set; } = string.Empty;

    /// <summary>Есть ли станция.</summary>
    public bool HasStation { get; set; }

    /// <summary>Тип экономики.</summary>
    public EconomyType Economy { get; set; }

    /// <summary>Контролирующая фракция.</summary>
    public FactionType Faction { get; set; }

    /// <summary>Безопасность, permille.</summary>
    public int SecurityPermille { get; set; }

    /// <summary>Пиратская активность, permille.</summary>
    public int PirateHeatPermille { get; set; }

    /// <summary>Активна ли система.</summary>
    public bool Active { get; set; }

    /// <summary>Секунда последнего шага.</summary>
    public long LastUpdatedSecond { get; set; }

    /// <summary>Секунда последнего визита.</summary>
    public long LastVisitedSecond { get; set; }

    /// <summary>Текущий запас по 17 товарам QQ23.</summary>
    public int[] Stock { get; set; } = Array.Empty<int>();

    /// <summary>Целевой запас по 17 товарам QQ23.</summary>
    public int[] Target { get; set; } = Array.Empty<int>();

    /// <summary>Отправлено отправлений.</summary>
    public long ShipmentsDeparted { get; set; }

    /// <summary>Прибыло отправлений.</summary>
    public long ShipmentsArrived { get; set; }

    /// <summary>Отправлено кораблей.</summary>
    public long ShipsDeparted { get; set; }

    /// <summary>Прибыло кораблей.</summary>
    public long ShipsArrived { get; set; }
}

/// <summary>DTO маршрута/потока трафик-леджера.</summary>
public sealed class TrafficRouteSaveData
{
    /// <summary>Идентификатор маршрута.</summary>
    public ulong RouteId { get; set; }

    /// <summary>Галактика-источник.</summary>
    public int FromGalaxyIndex { get; set; }

    /// <summary>Система-источник.</summary>
    public int FromSystemIndex { get; set; }

    /// <summary>Галактика-назначение.</summary>
    public int ToGalaxyIndex { get; set; }

    /// <summary>Система-назначение.</summary>
    public int ToSystemIndex { get; set; }

    /// <summary>Товар QQ23 или −1.</summary>
    public int CommodityId { get; set; }

    /// <summary>Тип потока.</summary>
    public TrafficFlowKind Kind { get; set; }

    /// <summary>Пропускная способность за шаг.</summary>
    public int CapacityPerStep { get; set; }

    /// <summary>Время в пути в шагах.</summary>
    public int TransitSteps { get; set; }

    /// <summary>Базовый риск, permille.</summary>
    public int RiskPermille { get; set; }

    /// <summary>Эффективный риск последнего шага, permille.</summary>
    public int EffectiveRiskPermille { get; set; }

    /// <summary>Поток последнего шага.</summary>
    public int FlowPerStep { get; set; }

    /// <summary>Корабли последнего шага.</summary>
    public int ShipsPerStep { get; set; }

    /// <summary>Активен ли маршрут.</summary>
    public bool Active { get; set; }

    /// <summary>Секунда последнего обновления.</summary>
    public long LastUpdatedSecond { get; set; }

    /// <summary>Счётчик отправлений маршрута.</summary>
    public long DispatchCounter { get; set; }

    /// <summary>Отправлено груза, единицы.</summary>
    public long TotalDispatchedUnits { get; set; }

    /// <summary>Доставлено груза, единицы.</summary>
    public long TotalDeliveredUnits { get; set; }

    /// <summary>Потеряно груза, единицы.</summary>
    public long TotalLostUnits { get; set; }

    /// <summary>Отправлено кораблей.</summary>
    public long TotalDispatchedShips { get; set; }

    /// <summary>Доставлено кораблей.</summary>
    public long TotalDeliveredShips { get; set; }

    /// <summary>Потеряно кораблей.</summary>
    public long TotalLostShips { get; set; }
}

/// <summary>DTO отправления трафика в пути.</summary>
public sealed class TrafficShipmentSaveData
{
    /// <summary>Идентификатор отправления.</summary>
    public ulong ShipmentId { get; set; }

    /// <summary>Идентификатор маршрута.</summary>
    public ulong RouteId { get; set; }

    /// <summary>Галактика-источник.</summary>
    public int FromGalaxyIndex { get; set; }

    /// <summary>Система-источник.</summary>
    public int FromSystemIndex { get; set; }

    /// <summary>Галактика-назначение.</summary>
    public int ToGalaxyIndex { get; set; }

    /// <summary>Система-назначение.</summary>
    public int ToSystemIndex { get; set; }

    /// <summary>Товар QQ23 или −1.</summary>
    public int CommodityId { get; set; }

    /// <summary>Тип потока.</summary>
    public TrafficFlowKind Kind { get; set; }

    /// <summary>Груз в пути, единицы.</summary>
    public int Units { get; set; }

    /// <summary>Корабли в пути.</summary>
    public int Ships { get; set; }

    /// <summary>Секунда отправления.</summary>
    public long DispatchSecond { get; set; }

    /// <summary>Секунда прибытия.</summary>
    public long ArrivalSecond { get; set; }
}

/// <summary>Сохраняемое состояние очереди новостей с задержкой доставки.</summary>
public sealed class NewsQueueSaveData
{
    /// <summary>Текущая версия схемы очереди новостей.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы структуры.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; set; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; set; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущая секунда очереди.</summary>
    public long ClockSeconds { get; set; }

    /// <summary>Известные события в порядке NewsId.</summary>
    public List<NewsEventSaveData> Events { get; set; } = new();

    /// <summary>Ожидающие доставки в порядке DeliveryId.</summary>
    public List<NewsDeliverySaveData> Pending { get; set; } = new();

    /// <summary>Доставленные записи в порядке DeliveryId.</summary>
    public List<NewsDeliverySaveData> Delivered { get; set; } = new();

    /// <summary>Всего доставлено записей.</summary>
    public long DeliveredTotal { get; set; }

    /// <summary>Сколько ожидающих записей отброшено по истечении срока.</summary>
    public long DroppedExpired { get; set; }

    /// <summary>Сколько дублей событий отклонено.</summary>
    public long DuplicateEvents { get; set; }

    /// <summary>Сколько дублей доставок отклонено.</summary>
    public long DuplicateDeliveries { get; set; }

    /// <summary>Сколько доставок отклонено из-за лимита очереди.</summary>
    public long RejectedDeliveries { get; set; }
}

/// <summary>DTO события очереди новостей.</summary>
public sealed class NewsEventSaveData
{
    /// <summary>Идентификатор события/новости.</summary>
    public ulong NewsId { get; set; }

    /// <summary>Секунда события.</summary>
    public long CreatedSecond { get; set; }

    /// <summary>Категория.</summary>
    public NewsCategory Category { get; set; }

    /// <summary>Код шаблона.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Текст новости.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Галактика-источник.</summary>
    public int SourceGalaxyIndex { get; set; }

    /// <summary>Система-источник.</summary>
    public int SourceSystemIndex { get; set; }

    /// <summary>Важность 0..1000.</summary>
    public int Importance { get; set; }

    /// <summary>Секунда устаревания.</summary>
    public long ExpireSecond { get; set; }
}

/// <summary>DTO доставки новости в систему/станцию.</summary>
public sealed class NewsDeliverySaveData
{
    /// <summary>Идентификатор доставки.</summary>
    public ulong DeliveryId { get; set; }

    /// <summary>Идентификатор события/новости.</summary>
    public ulong NewsId { get; set; }

    /// <summary>Секунда события.</summary>
    public long CreatedSecond { get; set; }

    /// <summary>Расчётная секунда доставки.</summary>
    public long DeliverSecond { get; set; }

    /// <summary>Фактическая секунда доставки (для ожидающих равно 0).</summary>
    public long DeliveredSecond { get; set; }

    /// <summary>Категория.</summary>
    public NewsCategory Category { get; set; }

    /// <summary>Код шаблона.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Текст новости.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Галактика-источник.</summary>
    public int SourceGalaxyIndex { get; set; }

    /// <summary>Система-источник.</summary>
    public int SourceSystemIndex { get; set; }

    /// <summary>Галактика-назначение.</summary>
    public int DestinationGalaxyIndex { get; set; }

    /// <summary>Система-назначение.</summary>
    public int DestinationSystemIndex { get; set; }

    /// <summary>Индекс станции-назначения (−1 — вся система).</summary>
    public int StationIndex { get; set; }

    /// <summary>Канал доставки.</summary>
    public NewsDeliveryChannel Channel { get; set; }

    /// <summary>Важность 0..1000.</summary>
    public int Importance { get; set; }

    /// <summary>Секунда устаревания.</summary>
    public long ExpireSecond { get; set; }

    /// <summary>Расстояние в «хопах» для расчёта задержки.</summary>
    public int HopDistance { get; set; }
}

/// <summary>DTO наблюдаемой системы директора.</summary>
public sealed class DirectorObservedSystemSaveData
{
    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Тип экономики.</summary>
    public EconomyType Economy { get; set; }

    /// <summary>Контролирующая фракция.</summary>
    public FactionType Faction { get; set; }

    /// <summary>Есть ли станция.</summary>
    public bool HasStation { get; set; }

    /// <summary>Имя системы.</summary>
    public string SystemName { get; set; } = string.Empty;
}

/// <summary>DTO активного сигнала дефицита директора.</summary>
public sealed class DirectorDeficitSignalSaveData
{
    /// <summary>Идентификатор сигнала.</summary>
    public ulong SignalId { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс станции.</summary>
    public int StationIndex { get; set; }

    /// <summary>Имя системы.</summary>
    public string SystemName { get; set; } = string.Empty;

    /// <summary>Идентификатор товара.</summary>
    public int CommodityId { get; set; }

    /// <summary>Имя товара.</summary>
    public string CommodityName { get; set; } = string.Empty;

    /// <summary>Целевой запас.</summary>
    public int TargetStock { get; set; }

    /// <summary>Текущий запас.</summary>
    public int Stock { get; set; }

    /// <summary>Отклонение от цели, permille.</summary>
    public int DeviationPermille { get; set; }

    /// <summary>Разрыв запаса, единицы.</summary>
    public int GapUnits { get; set; }

    /// <summary>Запрашиваемый объём, единицы.</summary>
    public int RequestedVolumeUnits { get; set; }

    /// <summary>Срочность, permille.</summary>
    public int UrgencyPermille { get; set; }

    /// <summary>Риск, permille.</summary>
    public int RiskPermille { get; set; }

    /// <summary>Награда, кредиты.</summary>
    public int RewardCredits { get; set; }

    /// <summary>Секунда создания.</summary>
    public long CreatedSecond { get; set; }

    /// <summary>Секунда обновления.</summary>
    public long UpdatedSecond { get; set; }

    /// <summary>Секунда устаревания.</summary>
    public long ExpiresSecond { get; set; }
}

/// <summary>
/// Сохраняемое состояние директора Phase 2a (трафик-леджер, очередь новостей, сигналы дефицита).
/// </summary>
/// <remarks>
/// Сериализуется в JSON инвариантной культуры; в <c>SaveGame</c> v1 не подключается.
/// Производные снимки для UI/рынка не сохраняются и пересчитываются из базы.
/// </remarks>
public sealed class WorldDirectorSaveState
{
    /// <summary>Текущая версия схемы состояния директора Phase 2a.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы структуры.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; set; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; set; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Был ли слой включён.</summary>
    public bool Enabled { get; set; }

    /// <summary>Внешние часы директора, игровые секунды.</summary>
    public long ClockSeconds { get; set; }

    /// <summary>Секунда последнего шага директора.</summary>
    public long LastDirectorStepSecond { get; set; }

    /// <summary>Ждут ли маршруты автоматической прокладки при следующем шаге.</summary>
    public bool RoutesPending { get; set; }

    /// <summary>Состояние трафик-леджера.</summary>
    public TrafficLedgerSaveData Ledger { get; set; } = new();

    /// <summary>Состояние очереди новостей.</summary>
    public NewsQueueSaveData News { get; set; } = new();

    /// <summary>Наблюдаемые системы в порядке ключа.</summary>
    public List<DirectorObservedSystemSaveData> ObservedSystems { get; set; } = new();

    /// <summary>Активные сигналы дефицита.</summary>
    public List<DirectorDeficitSignalSaveData> Signals { get; set; } = new();

    /// <summary>Всего шагов директора выполнено.</summary>
    public long DirectorStepsTotal { get; set; }

    /// <summary>Всего сигналов создано.</summary>
    public long SignalsCreatedTotal { get; set; }

    /// <summary>Всего сигналов снято (дефицит спал/устарел).</summary>
    public long SignalsResolvedTotal { get; set; }

    /// <summary>Сериализует состояние в детерминированную JSON-строку (инвариантная культура).</summary>
    /// <param name="state">Состояние директора.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(WorldDirectorSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или даёт null.</exception>
    public static WorldDirectorSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение директора A-Life.");
        }

        try
        {
            WorldDirectorSaveState? state = JsonConvert.DeserializeObject<WorldDirectorSaveState>(json, JsonSettings);
            if (state == null)
            {
                throw new InvalidDataException("Сохранение директора A-Life не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение директора A-Life повреждено.", ex);
        }
    }
}
