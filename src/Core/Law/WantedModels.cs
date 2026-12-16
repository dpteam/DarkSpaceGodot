using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Law;

/// <summary>Описание правонарушения, которое передаётся в систему розыска.</summary>
public sealed class WantedIncident
{
    /// <summary>Причина розыска.</summary>
    public WantedReason Reason { get; init; }

    /// <summary>Юрисдикция места.</summary>
    public LawJurisdictionKind Jurisdiction { get; init; } = LawJurisdictionKind.Frontier;

    /// <summary>Место правонарушения.</summary>
    public LawAreaKind Area { get; init; } = LawAreaKind.SystemSpace;

    /// <summary>Фракция, ведущая розыск (патруль/охрана); <see langword="null"/> — нейтральная запись.</summary>
    public FactionId? AuthorityFaction { get; init; }

    /// <summary>Пострадавшая фракция; <see langword="null"/> — потерпевшего нет.</summary>
    public FactionId? VictimFaction { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Метка места для журнала.</summary>
    public string LocationLabel { get; init; } = string.Empty;

    /// <summary>Число свидетелей.</summary>
    public int Witnesses { get; init; }

    /// <summary>Число камер наблюдения.</summary>
    public int Cameras { get; init; }

    /// <summary>Категория свидетеля (если известна).</summary>
    public WitnessKind WitnessKind { get; init; } = WitnessKind.None;

    /// <summary>Подтверждено ли правонарушение корабельным сканером.</summary>
    public bool ShipScannerConfirmed { get; init; }

    /// <summary>Есть ли рапорт фракции (патруль, ордер, донесение).</summary>
    public bool FactionReport { get; init; }

    /// <summary>Есть ли потерпевший: фракция, свидетель, камера или рапорт.</summary>
    public bool HasVictim => VictimFaction.HasValue || Witnesses > 0 || Cameras > 0 || FactionReport;
}

/// <summary>Результат записи правонарушения в систему розыска.</summary>
public sealed class WantedIncidentResult
{
    /// <summary>Статус записи.</summary>
    public WantedIncidentStatus Status { get; }

    /// <summary>Уровень розыска до инцидента.</summary>
    public int PreviousLevel { get; }

    /// <summary>Уровень розыска после инцидента.</summary>
    public int NewLevel { get; }

    /// <summary>Суммарный «жар» после инцидента.</summary>
    public long HeatMilli { get; }

    /// <summary>Прибавка «жара» в милли-единицах.</summary>
    public int HeatDeltaMilli { get; }

    /// <summary>Штраф, добавленный к задолженности, в кредитах.</summary>
    public int FineDeltaCredits { get; }

    /// <summary>Созданная запись доказательства или <see langword="null"/> при подавлении.</summary>
    public WantedEvidence? Evidence { get; }

    /// <summary>Пояснение для журнала/UI.</summary>
    public string Message { get; }

    internal WantedIncidentResult(
        WantedIncidentStatus status,
        int previousLevel,
        int newLevel,
        long heatMilli,
        int heatDeltaMilli,
        int fineDeltaCredits,
        WantedEvidence? evidence,
        string message)
    {
        Status = status;
        PreviousLevel = previousLevel;
        NewLevel = newLevel;
        HeatMilli = heatMilli;
        HeatDeltaMilli = heatDeltaMilli;
        FineDeltaCredits = fineDeltaCredits;
        Evidence = evidence;
        Message = message;
    }
}

/// <summary>Контекст станционного инцидента (где, кто и под чьей юрисдикцией).</summary>
public sealed class StationIncidentContext
{
    /// <summary>Юрисдикция станции.</summary>
    public LawJurisdictionKind Jurisdiction { get; init; } = LawJurisdictionKind.Frontier;

    /// <summary>Фракция-владелец станции; <see langword="null"/> — независимая станция.</summary>
    public FactionId? AuthorityFaction { get; init; }

    /// <summary>Пострадавшая фракция; <see langword="null"/> — потерпевший не фракция.</summary>
    public FactionId? VictimFaction { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Метка станции/места.</summary>
    public string LocationLabel { get; init; } = string.Empty;

    /// <summary>Дополнительные свидетели сверх правила.</summary>
    public int ExtraWitnesses { get; init; }

    /// <summary>Дополнительные камеры сверх правила.</summary>
    public int ExtraCameras { get; init; }

    /// <summary>Игровая секунда; <see langword="null"/> — текущая секунда системы.</summary>
    public long? Second { get; init; }
}

/// <summary>Результат станционного инцидента: паника, охрана, штраф и розыск.</summary>
public sealed class StationIncidentResult
{
    /// <summary>Правило инцидента из каталога.</summary>
    public StationIncidentRule Rule { get; }

    /// <summary>Началась ли паника среди NPC.</summary>
    public bool Panic { get; }

    /// <summary>Сколько охранников реагирует.</summary>
    public int GuardSpawnCount { get; }

    /// <summary>Штраф на месте в кредитах.</summary>
    public int FineCredits { get; }

    /// <summary>Результат записи в систему розыска.</summary>
    public WantedIncidentResult Incident { get; }

    internal StationIncidentResult(
        StationIncidentRule rule,
        bool panic,
        int guardSpawnCount,
        int fineCredits,
        WantedIncidentResult incident)
    {
        Rule = rule;
        Panic = panic;
        GuardSpawnCount = guardSpawnCount;
        FineCredits = fineCredits;
        Incident = incident;
    }
}

/// <summary>План реакции правоохранительной системы на текущий уровень розыска (данные для будущего UI/AI).</summary>
public sealed class WantedResponsePlan
{
    /// <summary>Уровень розыска.</summary>
    public int Level { get; }

    /// <summary>Название уровня.</summary>
    public string Title { get; }

    /// <summary>Описание реакции.</summary>
    public string Description { get; }

    /// <summary>Флаги реакции.</summary>
    public WantedResponseFlags Flags { get; }

    /// <summary>Плотность патрулей в permille.</summary>
    public int PatrolDensityPermille { get; }

    /// <summary>Интервал сканирования в секундах с учётом юрисдикции (0 — не сканируют).</summary>
    public int ScanIntervalSeconds { get; }

    /// <summary>Пора ли патрулю сканировать игрока на текущей секунде.</summary>
    public bool ScanDue { get; }

    /// <summary>Число кораблей погони.</summary>
    public int ChaseShipCount { get; }

    /// <summary>Текущая задолженность по штрафам (с учётом потолка уровня).</summary>
    public int FineDueCredits { get; }

    /// <summary>Сколько слотов груза конфискуют при задержании.</summary>
    public int ConfiscationSlots { get; }

    /// <summary>Срок заключения в секундах.</summary>
    public int PrisonSeconds { get; }

    /// <summary>Разрешена ли стыковка.</summary>
    public bool DockAccess { get; }

    /// <summary>Разрешён ли огонь на поражение.</summary>
    public bool LethalForce { get; }

    /// <summary>Остаток активного поиска в секундах.</summary>
    public int SearchWindowRemainingSeconds { get; }

    /// <summary>Скрыт ли игрок (укрытие/фронтир).</summary>
    public bool IsHidden { get; }

    /// <summary>Остаток «слепой зоны» после смены транспондера в секундах.</summary>
    public int TransponderGraceRemainingSeconds { get; }

    internal WantedResponsePlan(
        int level,
        string title,
        string description,
        WantedResponseFlags flags,
        int patrolDensityPermille,
        int scanIntervalSeconds,
        bool scanDue,
        int chaseShipCount,
        int fineDueCredits,
        int confiscationSlots,
        int prisonSeconds,
        bool dockAccess,
        bool lethalForce,
        int searchWindowRemainingSeconds,
        bool isHidden,
        int transponderGraceRemainingSeconds)
    {
        Level = level;
        Title = title;
        Description = description;
        Flags = flags;
        PatrolDensityPermille = patrolDensityPermille;
        ScanIntervalSeconds = scanIntervalSeconds;
        ScanDue = scanDue;
        ChaseShipCount = chaseShipCount;
        FineDueCredits = fineDueCredits;
        ConfiscationSlots = confiscationSlots;
        PrisonSeconds = prisonSeconds;
        DockAccess = dockAccess;
        LethalForce = lethalForce;
        SearchWindowRemainingSeconds = searchWindowRemainingSeconds;
        IsHidden = isHidden;
        TransponderGraceRemainingSeconds = transponderGraceRemainingSeconds;
    }
}

/// <summary>Контекст попытки сброса розыска (условия мира, кредиты, целевая юрисдикция).</summary>
public sealed class WantedResetContext
{
    /// <summary>Игровая секунда; <see langword="null"/> — текущая секунда системы.</summary>
    public long? Second { get; init; }

    /// <summary>Доступные кредиты игрока.</summary>
    public long Credits { get; init; }

    /// <summary>Находится ли игрок в укрытии (глубокий космос, схрон, тихая станция).</summary>
    public bool InHideout { get; init; }

    /// <summary>Есть ли чистая личность/транспондер для смены.</summary>
    public bool HasCleanTransponder { get; init; } = true;

    /// <summary>Целевая юрисдикция при уходе во фронтир.</summary>
    public LawJurisdictionKind TargetJurisdiction { get; init; } = LawJurisdictionKind.Frontier;

    /// <summary>Фракция, у которой просят амнистию/которой дают взятку.</summary>
    public FactionId? Faction { get; init; }
}

/// <summary>Итог попытки сброса розыска.</summary>
public sealed class WantedResetResult
{
    /// <summary>Использованный способ.</summary>
    public WantedResetMethod Method { get; }

    /// <summary>Статус попытки.</summary>
    public WantedResetStatus Status { get; }

    /// <summary>Шанс успеха в permille на момент попытки.</summary>
    public int ChancePermille { get; }

    /// <summary>Потраченные кредиты (даже при провале).</summary>
    public long CostCredits { get; }

    /// <summary>«Жар» до попытки.</summary>
    public long HeatBeforeMilli { get; }

    /// <summary>«Жар» после попытки.</summary>
    public long HeatAfterMilli { get; }

    /// <summary>Уровень до попытки.</summary>
    public int LevelBefore { get; }

    /// <summary>Уровень после попытки.</summary>
    public int LevelAfter { get; }

    /// <summary>Сработал ли риск (провал с последствиями).</summary>
    public bool RiskTriggered { get; }

    /// <summary>Пояснение для журнала/UI.</summary>
    public string Message { get; }

    internal WantedResetResult(
        WantedResetMethod method,
        WantedResetStatus status,
        int chancePermille,
        long costCredits,
        long heatBeforeMilli,
        long heatAfterMilli,
        int levelBefore,
        int levelAfter,
        bool riskTriggered,
        string message)
    {
        Method = method;
        Status = status;
        ChancePermille = chancePermille;
        CostCredits = costCredits;
        HeatBeforeMilli = heatBeforeMilli;
        HeatAfterMilli = heatAfterMilli;
        LevelBefore = levelBefore;
        LevelAfter = levelAfter;
        RiskTriggered = riskTriggered;
        Message = message;
    }
}

/// <summary>
/// Описание способа сброса розыска без выполнения попытки: цена, шанс, риск, кулдаун и причина отказа.
/// </summary>
/// <remarks>
/// Нужно слою представления (панель розыска), чтобы рисовать кнопки «с ценой/шансом/риском/кулдауном»
/// и честный отказ до нажатия. Состояние системы не меняется: это чистый запрос.
/// </remarks>
public sealed class WantedResetOption
{
    /// <summary>Способ сброса.</summary>
    public WantedResetMethod Method { get; }

    /// <summary>Доступен ли способ прямо сейчас (условия, кредиты и кулдаун выполнены).</summary>
    public bool Available { get; }

    /// <summary>Причина недоступности для UI; пустая строка, если способ доступен.</summary>
    public string Reason { get; }

    /// <summary>Статус отказа (<see langword="null"/>, если способ доступен).</summary>
    public WantedResetStatus? Rejection { get; }

    /// <summary>Шанс успеха в permille (0…1000).</summary>
    public int ChancePermille { get; }

    /// <summary>Стоимость попытки в кредитах (тратится даже при провале, если это предусмотрено правилами).</summary>
    public long CostCredits { get; }

    /// <summary>Остаток кулдауна в секундах (0 — кулдауна нет или он истёк).</summary>
    public int CooldownRemainingSeconds { get; }

    /// <summary>Есть ли риск: провал добавит новое доказательство и/или повысит розыск.</summary>
    public bool Risky { get; }

    /// <summary>Текст последствий провала для UI.</summary>
    public string RiskText { get; }

    /// <summary>Способ выполняется броском (иначе — детерминированное действие вроде срока/амнистии).</summary>
    public bool Rolled { get; }

    internal WantedResetOption(
        WantedResetMethod method,
        bool available,
        string reason,
        WantedResetStatus? rejection,
        int chancePermille,
        long costCredits,
        int cooldownRemainingSeconds,
        bool risky,
        string riskText,
        bool rolled)
    {
        Method = method;
        Available = available;
        Reason = reason;
        Rejection = rejection;
        ChancePermille = chancePermille;
        CostCredits = costCredits;
        CooldownRemainingSeconds = cooldownRemainingSeconds;
        Risky = risky;
        RiskText = riskText;
        Rolled = rolled;
    }
}

/// <summary>Результат продвижения часов системы розыска.</summary>
public sealed class WantedAdvanceResult
{
    /// <summary>Секунда до продвижения.</summary>
    public long FromSecond { get; }

    /// <summary>Запрошенная целевая секунда.</summary>
    public long TargetSecond { get; }

    /// <summary>Фактическая текущая секунда после продвижения.</summary>
    public long CurrentSecond { get; }

    /// <summary>Сколько «жара» затухло за шаг (милли-единицы).</summary>
    public long DecayedMilli { get; }

    /// <summary>Сколько записей доказательств истекло/затухло.</summary>
    public int ExpiredEvidence { get; }

    /// <summary>Уровень розыска после шага.</summary>
    public int Level { get; }

    /// <summary>Изменился ли уровень.</summary>
    public bool LevelChanged { get; }

    /// <summary>Освободился ли игрок из тюрьмы на этом шаге.</summary>
    public bool ReleasedFromPrison { get; }

    internal WantedAdvanceResult(
        long fromSecond,
        long targetSecond,
        long currentSecond,
        long decayedMilli,
        int expiredEvidence,
        int level,
        bool levelChanged,
        bool releasedFromPrison)
    {
        FromSecond = fromSecond;
        TargetSecond = targetSecond;
        CurrentSecond = currentSecond;
        DecayedMilli = decayedMilli;
        ExpiredEvidence = expiredEvidence;
        Level = level;
        LevelChanged = levelChanged;
        ReleasedFromPrison = releasedFromPrison;
    }
}

/// <summary>Независимый снимок состояния розыска для будущего UI/журнала.</summary>
public sealed class WantedSnapshot
{
    private readonly WantedEvidence[] _evidence;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Игровая секунда снимка.</summary>
    public long CurrentSecond { get; }

    /// <summary>Текущий уровень розыска.</summary>
    public int Level { get; }

    /// <summary>Суммарный «жар» в милли-единицах.</summary>
    public long HeatMilli { get; }

    /// <summary>Текущая юрисдикция.</summary>
    public LawJurisdictionKind Jurisdiction { get; }

    /// <summary>Состояние заключения.</summary>
    public PrisonStatus PrisonStatus { get; }

    /// <summary>Сколько сроков игрок уже отбыл.</summary>
    public int PrisonRecords { get; }

    /// <summary>Текущий транспондер.</summary>
    public ulong TransponderId { get; }

    /// <summary>Задолженность по штрафам.</summary>
    public int FineDueCredits { get; }

    /// <summary>Копии активных доказательств (от новых к старым).</summary>
    public IReadOnlyList<WantedEvidence> Evidence => new ReadOnlyCollection<WantedEvidence>(_evidence);

    /// <summary>План реакции на текущий уровень.</summary>
    public WantedResponsePlan Response { get; }

    internal WantedSnapshot(
        ulong worldSeed,
        long currentSecond,
        int level,
        long heatMilli,
        LawJurisdictionKind jurisdiction,
        PrisonStatus prisonStatus,
        int prisonRecords,
        ulong transponderId,
        int fineDueCredits,
        WantedEvidence[] evidence,
        WantedResponsePlan response)
    {
        WorldSeed = worldSeed;
        CurrentSecond = currentSecond;
        Level = level;
        HeatMilli = heatMilli;
        Jurisdiction = jurisdiction;
        PrisonStatus = prisonStatus;
        PrisonRecords = prisonRecords;
        TransponderId = transponderId;
        FineDueCredits = fineDueCredits;
        _evidence = evidence;
        Response = response;
    }
}
