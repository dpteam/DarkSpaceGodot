using System.Collections.Generic;
using DarkSpace.Core.Computers;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Buffet;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Simulation;

/// <summary>
/// Сериализуемый снимок состояния мира на некоторый тик.
/// </summary>
/// <remarks>
/// Снапшоты передаются от сервера клиентам (см. <c>DarkSpace.Core.Network</c>) и используются
/// для синхронизации. Снимок неизменяем и не содержит ссылок на изменяемое состояние мира.
/// </remarks>
/// <param name="WorldSeed">Мировой сид вселенной.</param>
/// <param name="Tick">Номер тика.</param>
/// <param name="SimTime">Модельное время симуляции в секундах.</param>
/// <param name="Position">Позиция корабля игрока в системе (3D, инерциальные AU).</param>
/// <param name="Velocity">Скорость корабля в активной системе отсчёта (3D, AU/с): инерциальная вне локального фрейма, относительно планеты-фрейма в EliteAligned; в доке/на поверхности — ноль.</param>
/// <param name="Speed">Скалярная скорость корабля в активной системе отсчёта: обычная (до 0.02 AU/с) или суперкруиза (до 1.0 AU/с, см. <c>Supercruise</c>).</param>
/// <param name="Orientation">Ориентация корабля (кватернион).</param>
/// <param name="AngularVelocity">Угловая скорость корабля (3D).</param>
/// <param name="GForce">Перегрузка в локальных осях корабля (вправо, вверх, вперёд) в единицах g.</param>
/// <param name="Thrust">Текущая команда тяги в локальной системе (вперёд/вбок/вверх).</param>
/// <param name="Rotation">Текущая команда вращения (тангаж/рыскание/крен).</param>
/// <param name="TargetBodyIndex">Индекс выбранной планеты-цели, либо -1.</param>
/// <param name="DockedBodyIndex">Индекс планеты, с которой корабль состыкован, либо -1.</param>
/// <param name="DockedStation">Состыкован ли корабль со станцией (доступен рынок).</param>
/// <param name="StationName">Название станции системы, либо пустая строка.</param>
/// <param name="TradeCargo">Торговый трюм (id товара → количество).</param>
/// <param name="Market">Котировки рынка станции (пусто, если станции нет).</param>
/// <param name="Credits">Баланс кредитов.</param>
/// <param name="Fuel">Остаток топлива (по массе).</param>
/// <param name="ShipMass">Текущая полная масса корабля.</param>
/// <param name="RemainingDeltaV">Остаток характеристической скорости (Δv).</param>
/// <param name="GalaxyIndex">Индекс текущей галактики.</param>
/// <param name="SystemIndex">Индекс текущей системы.</param>
/// <param name="SystemName">Название текущей системы.</param>
/// <param name="Economy">Тип экономики текущей системы.</param>
/// <param name="Faction">Контролирующая фракция текущей системы.</param>
/// <param name="Destroyed">Уничтожен ли корабль.</param>
/// <param name="Cargo">Содержимое трюма (id предмета → количество).</param>
/// <param name="ChatLog">Последние сообщения чата.</param>
/// <param name="Computer">Наблюдаемое состояние бортового ПК «Архитектор-16» (экран, регистры, заряд прыжка).</param>
/// <param name="Supercruise">Активен ли детерминированный суперкруиз (в снимке <see cref="Speed"/> тогда в AU/с до 1.0).</param>
/// <param name="Landing">Состояние посадки/взлёта (фаза, тело, прогресс, высота, площадка); добавлено в v5.</param>
/// <param name="Run">Состояние смены «Смена» и итоги «Полётного листа»; добавлено в v6.</param>
/// <param name="Mission">Активный контракт или <see langword="null"/>, если контракт не принят; добавлено в v6.</param>
/// <param name="MissionOffers">Текущая доска предложений контрактов (3 слота, абсолютные OfferIndex); добавлено в v6.</param>
/// <param name="Notices">Лента детерминированных уведомлений (старые → новые, ограничена MaxNotices); добавлено в v6.</param>
/// <param name="Reputation">Репутация игрока по всем фракциям; добавлено в v6.</param>
/// <param name="TradeCargoCapacity">Лимит торгового трюма в единицах товара; добавлено в v6.</param>
/// <param name="SpeedMode">Явный режим скорости: Impulse / Supercruise / Cascade; добавлено в v7.</param>
/// <param name="CascadeDrive">Состояние внутрисистемного гиперпривода «Каскадёр»; добавлено в v7.</param>
/// <param name="AutoNav">Состояние детерминированной автонавигации к выбранной цели; добавлено в v7.</param>
/// <param name="Buffet">Счётчики буфета «Усталый штурман» и личный запас «с собой»; добавлено в v8.</param>
public sealed record SimulationSnapshot(
    ulong WorldSeed,
    long Tick,
    double SimTime,
    Vector3D Position,
    Vector3D Velocity,
    double Speed,
    Quaternion Orientation,
    Vector3D AngularVelocity,
    Vector3D GForce,
    Vector3D Thrust,
    Vector3D Rotation,
    int TargetBodyIndex,
    int DockedBodyIndex,
    bool DockedStation,
    string StationName,
    IReadOnlyDictionary<int, int> TradeCargo,
    IReadOnlyList<DarkSpace.Core.Systems.Economy.CommodityQuote> Market,
    double Credits,
    double Fuel,
    double ShipMass,
    double RemainingDeltaV,
    int GalaxyIndex,
    int SystemIndex,
    string SystemName,
    EconomyType Economy,
    FactionType Faction,
    bool Destroyed,
    IReadOnlyDictionary<int, int> Cargo,
    IReadOnlyList<string> ChatLog,
    Archi16Snapshot Computer,
    bool Supercruise,
    LandingSnapshot Landing,
    RunSnapshot Run,
    MissionState? Mission,
    IReadOnlyList<MissionOffer> MissionOffers,
    IReadOnlyList<SimulationNotice> Notices,
    IReadOnlyDictionary<FactionType, int> Reputation,
    int TradeCargoCapacity,
    FlightSpeedMode SpeedMode,
    CascadeDriveSnapshot CascadeDrive,
    AutoNavSnapshot AutoNav,
    BuffetSnapshot Buffet)
{
    /// <summary>Снаряжение, состояние скафандра и текущая вылазка экипажа (v9).</summary>
    public ExpeditionSnapshot Expedition { get; init; } = ExpeditionSnapshot.Starter;
}
