using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.ALife;

/// <summary>Исход войны между двумя фракциями.</summary>
public enum WarOutcome
{
    /// <summary>Война продолжается.</summary>
    Ongoing = 0,

    /// <summary>Победила атакующая сторона.</summary>
    AttackerVictory = 1,

    /// <summary>Победила обороняющаяся сторона.</summary>
    DefenderVictory = 2,

    /// <summary>Перемирие без аннексий.</summary>
    WhitePeace = 3,
}

/// <summary>Наблюдаемая сводка войны A-Life (не входит в Phase 0 meta-digest).</summary>
/// <param name="WarId">Детерминированный идентификатор войны.</param>
/// <param name="Attacker">Атакующая фракция.</param>
/// <param name="Defender">Обороняющаяся фракция.</param>
/// <param name="StartSecond">Игровая секунда начала.</param>
/// <param name="Outcome">Исход войны.</param>
/// <param name="EndedSecond">Секунда завершения (0 для активной войны).</param>
/// <param name="AttackerScore">Очки атакующей стороны.</param>
/// <param name="DefenderScore">Очки обороняющейся стороны.</param>
/// <param name="IntensityPermille">Интенсивность 0..1000.</param>
/// <param name="Battles">Число проведённых сражений.</param>
/// <param name="FrontSystem">Текущая фронтовая система или <see langword="null"/>.</param>
/// <param name="IsBlockaded">Активна ли блокада фронта.</param>
/// <param name="CapturedSystems">Захваченные системы в детерминированном порядке.</param>
/// <param name="RefugeesMoved">Сколько условных беженцев перемещено.</param>
public sealed record WarSnapshot(
    ulong WarId,
    FactionType Attacker,
    FactionType Defender,
    long StartSecond,
    WarOutcome Outcome,
    long EndedSecond,
    int AttackerScore,
    int DefenderScore,
    int IntensityPermille,
    int Battles,
    SystemKey? FrontSystem,
    bool IsBlockaded,
    SystemKey[] CapturedSystems,
    int RefugeesMoved)
{
    /// <summary>Идёт ли война прямо сейчас.</summary>
    public bool IsActive => Outcome == WarOutcome.Ongoing;
}

/// <summary>Наблюдаемая сводка союза двух фракций.</summary>
/// <param name="First">Первая фракция (меньший enum).</param>
/// <param name="Second">Вторая фракция (больший enum).</param>
/// <param name="SinceSecond">Секунда заключения союза.</param>
/// <param name="CohesionPermille">Сплочённость союза 0..1000.</param>
public sealed record AllianceSnapshot(
    FactionType First,
    FactionType Second,
    long SinceSecond,
    int CohesionPermille);

/// <summary>Наблюдаемая сводка потока беженцев между системами.</summary>
/// <param name="FlowId">Детерминированный идентификатор потока.</param>
/// <param name="From">Система-источник.</param>
/// <param name="To">Система-убежище.</param>
/// <param name="Origin">Фракция-источник потока.</param>
/// <param name="WarId">Война, породившая поток.</param>
/// <param name="StartSecond">Секунда создания.</param>
/// <param name="MovedPopulation">Сколько условных беженцев перемещено.</param>
/// <param name="Active">Активен ли поток.</param>
public sealed record RefugeeFlowSnapshot(
    ulong FlowId,
    SystemKey From,
    SystemKey To,
    FactionType Origin,
    ulong WarId,
    long StartSecond,
    int MovedPopulation,
    bool Active);

/// <summary>Наблюдаемая сводка блокады фронтовой системы.</summary>
/// <param name="System">Заблокированная система.</param>
/// <param name="Attacker">Атакующая фракция.</param>
/// <param name="Defender">Обороняющаяся фракция.</param>
/// <param name="IntensityPermille">Интенсивность блокады 0..1000.</param>
/// <param name="SinceSecond">Секунда начала блокады.</param>
public sealed record BlockadeSnapshot(
    SystemKey System,
    FactionType Attacker,
    FactionType Defender,
    int IntensityPermille,
    long SinceSecond);

/// <summary>Военный заказ, производный от активной войны.</summary>
/// <param name="OrderId">Детерминированный идентификатор заказа.</param>
/// <param name="Buyer">Фракция-заказчик.</param>
/// <param name="Enemy">Противник.</param>
/// <param name="Destination">Система доставки (фронт).</param>
/// <param name="CommodityId">Идентификатор товара QQ23.</param>
/// <param name="CommodityName">Название товара.</param>
/// <param name="Volume">Объём, единицы.</param>
/// <param name="RewardCredits">Награда, кредиты.</param>
/// <param name="CreatedSecond">Секунда формирования заказа.</param>
/// <param name="ExpiresSecond">Секунда устаревания.</param>
/// <param name="BlockadeSupply">Связан ли заказ с прорывом блокады.</param>
public sealed record MilitaryOrder(
    ulong OrderId,
    FactionType Buyer,
    FactionType Enemy,
    SystemKey Destination,
    int CommodityId,
    string CommodityName,
    int Volume,
    int RewardCredits,
    long CreatedSecond,
    long ExpiresSecond,
    bool BlockadeSupply);

/// <summary>
/// Отдельный снимок слоя войн A-Life (не входит в <see cref="WorldMetaSnapshot"/> и его digest).
/// </summary>
/// <remarks>
/// Упорядочен детерминированно: войны — (StartSecond, WarId), союзы — пара фракций,
/// потоки — FlowId, заказы — (RewardCredits ↓, OrderId).
/// </remarks>
public sealed class WorldWarSnapshot
{
    /// <summary>Версия формата снимка войн.</summary>
    public const string FormatVersion = "darkspace-alife-wars-v1";

    /// <summary>Версия формата.</summary>
    public string Version { get; init; } = FormatVersion;

    /// <summary>Игровые секунды часов A-Life.</summary>
    public long ClockSeconds { get; init; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Включён ли слой войн.</summary>
    public bool Enabled { get; init; }

    /// <summary>Войны в детерминированном порядке.</summary>
    public WarSnapshot[] Wars { get; init; } = Array.Empty<WarSnapshot>();

    /// <summary>Активные союзы.</summary>
    public AllianceSnapshot[] Alliances { get; init; } = Array.Empty<AllianceSnapshot>();

    /// <summary>Потоки беженцев (включая завершённые).</summary>
    public RefugeeFlowSnapshot[] RefugeeFlows { get; init; } = Array.Empty<RefugeeFlowSnapshot>();

    /// <summary>Активные блокады.</summary>
    public BlockadeSnapshot[] Blockades { get; init; } = Array.Empty<BlockadeSnapshot>();

    /// <summary>Военные заказы, производные от активных войн.</summary>
    public MilitaryOrder[] MilitaryOrders { get; init; } = Array.Empty<MilitaryOrder>();
}

/// <summary>Внутреннее изменяемое состояние войны.</summary>
internal sealed class WarState
{
    public ulong WarId { get; init; }

    public FactionType Attacker { get; init; }

    public FactionType Defender { get; init; }

    public long StartSecond { get; init; }

    public long LastStepSecond { get; set; }

    public WarOutcome Outcome { get; set; }

    public long EndedSecond { get; set; }

    public int AttackerScore { get; set; }

    public int DefenderScore { get; set; }

    public int IntensityPermille { get; set; }

    public int Battles { get; set; }

    public SystemKey? FrontSystem { get; set; }

    public bool FrontCaptured { get; set; }

    public bool BlockadeActive { get; set; }

    public long BlockadeSinceSecond { get; set; }

    public int CapturesAttacker { get; set; }

    public int CapturesDefender { get; set; }

    public int RefugeesMoved { get; set; }

    public int NewsCount { get; set; }

    public bool IsActive => Outcome == WarOutcome.Ongoing;
}

/// <summary>Внутреннее состояние союза.</summary>
internal sealed class AllianceState
{
    public FactionType First { get; init; }

    public FactionType Second { get; init; }

    public long SinceSecond { get; set; }

    public int CohesionPermille { get; set; }
}

/// <summary>Внутреннее состояние потока беженцев.</summary>
internal sealed class RefugeeFlowState
{
    public ulong FlowId { get; init; }

    public SystemKey From { get; init; }

    public SystemKey To { get; init; }

    public FactionType Origin { get; init; }

    public ulong WarId { get; init; }

    public long StartSecond { get; init; }

    /// <summary>Секунда завершения потока (0 — поток ещё не завершён).</summary>
    public long EndSecond { get; set; }

    public int MovedPopulation { get; set; }

    public bool Active { get; set; }
}

/// <summary>Внутренняя запись о смене контроля системы по итогам войны.</summary>
internal sealed class WarCaptureState
{
    public SystemKey Key { get; init; }

    public FactionType Controller { get; init; }

    public ulong WarId { get; init; }

    public long Second { get; init; }
}