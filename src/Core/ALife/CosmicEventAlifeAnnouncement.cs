using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Объявление о космическом событии в производном A-Life слое: точный адрес, время, каналы
/// наблюдаемости, контракт последствий и параметры новости.
/// </summary>
/// <remarks>
/// <para>
/// Объявление — производная презентационная запись. Оно не входит в снимок мира и не меняет
/// экономику/орбиты/население. Полная координата доступна через <see cref="Address"/>
/// (иерархические индексы и <c>PositionLy</c>), а её читаемая форма — через <see cref="AddressText"/>.
/// </para>
/// <para>
/// <see cref="NewsId"/> равен 0, если новость не публиковалась (нет <see cref="NewsQueue"/> или
/// запись восстановлена из журнала без идентификатора). <see cref="DeliverSecond"/> — секунда
/// доставки новости в основную систему-получатель с учётом задержки канала и задержки света.
/// </para>
/// </remarks>
public sealed record CosmicEventAlifeAnnouncement
{
    /// <summary>Идентификатор события.</summary>
    public required ulong EventId { get; init; }

    /// <summary>Идентификатор типа события.</summary>
    public required string TypeId { get; init; }

    /// <summary>Название события.</summary>
    public required string Title { get; init; }

    /// <summary>Тип события.</summary>
    public CosmicEventKind Kind { get; init; }

    /// <summary>Категория события.</summary>
    public CosmicEventCategory Category { get; init; }

    /// <summary>Редкость события.</summary>
    public CosmicEventRarity Rarity { get; init; }

    /// <summary>Пространственный масштаб события.</summary>
    public CosmicEventScale Scale { get; init; }

    /// <summary>Точный иерархический адрес события.</summary>
    public required CosmicEventAddress Address { get; init; }

    /// <summary>Секунда начала события (истинное время, не время наблюдения).</summary>
    public long StartSecond { get; init; }

    /// <summary>Секунда пика события.</summary>
    public long PeakSecond { get; init; }

    /// <summary>Секунда конца события (не включается).</summary>
    public long EndSecond { get; init; }

    /// <summary>Секунда, когда событие стало наблюдаемым (с учётом задержки света).</summary>
    public long ObservedSecond { get; init; }

    /// <summary>Каналы, по которым событие наблюдаемо.</summary>
    public CosmicEventObservability Channels { get; init; }

    /// <summary>Дистанция от наблюдателя, световые годы.</summary>
    public double DistanceLy { get; init; }

    /// <summary>Задержка света до наблюдателя, игровые секунды.</summary>
    public long LightDelaySeconds { get; init; }

    /// <summary>Уровень опасности 0..5.</summary>
    public int DangerLevel { get; init; }

    /// <summary>Контракт последствий или <see langword="null"/> для записи из журнала.</summary>
    public CosmicEventConsequence? Consequence { get; init; }

    /// <summary>Идентификатор новости в <see cref="NewsQueue"/> (0 — новость не публиковалась).</summary>
    public ulong NewsId { get; init; }

    /// <summary>Готовый текст новости (инвариантная культура).</summary>
    public string NewsText { get; init; } = string.Empty;

    /// <summary>Система-источник новости.</summary>
    public SystemKey SourceSystem { get; init; }

    /// <summary>Основная система-получатель новости.</summary>
    public SystemKey DestinationSystem { get; init; }

    /// <summary>Канал доставки основной новости.</summary>
    public NewsDeliveryChannel DeliveryChannel { get; init; }

    /// <summary>Расстояние в «хопах» для основной новости.</summary>
    public int HopDistance { get; init; }

    /// <summary>Секунда доставки основной новости (0 — новость не публиковалась).</summary>
    public long DeliverSecond { get; init; }

    /// <summary>Важность новости 0..1000.</summary>
    public int Importance { get; init; }

    /// <summary>Полный текст адреса для журнала и новостей.</summary>
    public string AddressText => Address.FormatFull();

    /// <summary>Публиковалась ли новость в очередь.</summary>
    public bool HasNews => NewsId != 0UL;
}