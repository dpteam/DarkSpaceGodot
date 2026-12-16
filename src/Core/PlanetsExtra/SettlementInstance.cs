using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Неизменяемый экземпляр поселения на планете, орбите или в поясе астероидов.
/// </summary>
/// <remarks>
/// <para>
/// Данные включают тип, технологический уровень, население, экономику, культуру, язык,
/// локальную соцсеть и заготовленную реакцию местных (реплики, тон, отношение, подсказка репутации).
/// Всё выводится детерминированно от сида экземпляра.
/// </para>
/// <para>
/// Для наземных и летающих поселений заданы координаты на сетке 0.5° и <see cref="Direction"/>
/// (от центра планеты); для орбитальных и астероидных колоний — радиус орбиты в км, а
/// <see cref="Direction"/> равен нулевому вектору. Флаги <see cref="Discovered"/>,
/// <see cref="Visited"/> и <see cref="ReputationPermille"/> — рантайм-состояние.
/// </para>
/// </remarks>
public sealed record SettlementInstance
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор типа из <see cref="SettlementCatalog"/>.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Процедурное имя поселения.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Описание поселения.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Тип поселения.</summary>
    public SettlementKind Kind { get; init; }

    /// <summary>Технологический уровень.</summary>
    public SettlementTechLevel TechLevel { get; init; }

    /// <summary>Культурный уклад.</summary>
    public SettlementCulture Culture { get; init; }

    /// <summary>Отображаемое имя культуры.</summary>
    public string CultureName { get; init; } = string.Empty;

    /// <summary>Тип экономики поселения.</summary>
    public EconomyType Economy { get; init; }

    /// <summary>Население (0 для руин).</summary>
    public long Population { get; init; }

    /// <summary>Название языка.</summary>
    public string LanguageName { get; init; } = string.Empty;

    /// <summary>Приветствие на местном языке.</summary>
    public string LanguageGreeting { get; init; } = string.Empty;

    /// <summary>Приблизительный перевод приветствия.</summary>
    public string LanguageGreetingTranslation { get; init; } = string.Empty;

    /// <summary>Название локальной соцсети (аналога Reddit).</summary>
    public string SocialNetworkName { get; init; } = string.Empty;

    /// <summary>Назначение локальной соцсети.</summary>
    public string SocialNetworkPurpose { get; init; } = string.Empty;

    /// <summary>Тип реакции местных на игрока.</summary>
    public SettlementReactionKind ReactionKind { get; init; }

    /// <summary>Отношение местных к игроку.</summary>
    public SettlementDisposition Disposition { get; init; }

    /// <summary>Подсказка изменения репутации при первом контакте (−1000…+1000).</summary>
    public int ReputationDeltaHint { get; init; }

    /// <summary>Заготовленные реплики местных (2–4 штуки).</summary>
    public IReadOnlyList<SettlementReactionLine> ReactionLines { get; init; } = [];

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс тела (планеты) в системе.</summary>
    public int BodyIndex { get; init; }

    /// <summary>Биом планеты.</summary>
    public PlanetType Biome { get; init; }

    /// <summary>Номер слота поселения на теле.</summary>
    public int SiteIndex { get; init; }

    /// <summary>Руины покинутого поселения.</summary>
    public bool IsRuin { get; init; }

    /// <summary>Поселение находится на орбите (или в поясе астероидов), а не на поверхности.</summary>
    public bool IsOrbital { get; init; }

    /// <summary>Широта, градусы (−90…90); для орбитальных колоний 0.</summary>
    public double LatitudeDeg { get; init; }

    /// <summary>Долгота, градусы (−180…180); для орбитальных колоний 0.</summary>
    public double LongitudeDeg { get; init; }

    /// <summary>Единичное направление от центра планеты; для орбитальных колоний — нулевой вектор.</summary>
    public Vector3D Direction { get; init; }

    /// <summary>Радиус орбиты колонии, км (0 для наземных и летающих поселений).</summary>
    public double OrbitRadiusKm { get; init; }

    /// <summary>Радиус орбиты колонии, AU.</summary>
    public double OrbitRadiusAu => ScaleModelV2.KmToAu(OrbitRadiusKm);

    /// <summary>Поселение уже обнаружено игроком.</summary>
    public bool Discovered { get; init; }

    /// <summary>Игрок уже посещал поселение.</summary>
    public bool Visited { get; init; }

    /// <summary>Текущая репутация у поселения, промилле (−1000…+1000).</summary>
    public int ReputationPermille { get; init; }

    /// <summary>Возвращает копию с обновлёнными рантайм-флагами.</summary>
    /// <param name="discovered">Обнаружено ли поселение.</param>
    /// <param name="visited">Посещено ли поселение.</param>
    public SettlementInstance WithState(bool discovered, bool visited)
        => this with { Discovered = discovered, Visited = visited };

    /// <summary>Возвращает копию с репутацией, прижатой к диапазону −1000…+1000.</summary>
    /// <param name="reputationPermille">Новая репутация, промилле.</param>
    public SettlementInstance WithReputation(int reputationPermille)
        => this with { ReputationPermille = System.Math.Clamp(reputationPermille, -1000, 1000) };
}