using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Итоги рейса для оценки достижений: базовые поля из <see cref="RunSnapshot"/>
/// и абстрактные счётчики активностей (торговля, открытия, бой, кооп, станция).
/// </summary>
/// <remarks>
/// Модуль награды не требует изменения <see cref="RunSnapshot"/>: базовый рейс строится через
/// <see cref="FromSnapshot"/>, а дополнительные счётчики заполняются будущими фазами интеграции.
/// Активный рейс (<see cref="RunStatus.Active"/>) никогда не даёт рейсовых достижений.
/// </remarks>
public sealed record RunSummary
{
    /// <summary>Номер смены (0 для первой).</summary>
    public int RunIndex { get; init; }

    /// <summary>Детерминированный сид смены.</summary>
    public ulong RunSeed { get; init; }

    /// <summary>Статус смены.</summary>
    public RunStatus Status { get; init; } = RunStatus.Active;

    /// <summary>Длительность смены, с.</summary>
    public double ElapsedSeconds { get; init; }

    /// <summary>Заработано контрактами, кр.</summary>
    public double EarnedCredits { get; init; }

    /// <summary>Награды за выполненные контракты, кр.</summary>
    public double MissionRewardCredits { get; init; }

    /// <summary>Прибыль торговли за смену, кр.</summary>
    public double TradeProfitCredits { get; init; }

    /// <summary>Оборот торговли за смену (покупки + продажи), кр.</summary>
    public double TradeVolumeCredits { get; init; }

    /// <summary>Потрачено на заправку за смену, кр.</summary>
    public double RefuelSpentCredits { get; init; }

    /// <summary>Количество сделок купли/продажи за смену.</summary>
    public int TradesCount { get; init; }

    /// <summary>Битовая маска товаров, которыми торговали за смену.</summary>
    public uint TradedCommodityMask { get; init; }

    /// <summary>Выполнено контрактов.</summary>
    public int MissionsCompleted { get; init; }

    /// <summary>Провалено контрактов.</summary>
    public int MissionsFailed { get; init; }

    /// <summary>Из них провалено по дедлайну.</summary>
    public int MissionsExpired { get; init; }

    /// <summary>Из них расторгнуто игроком или сменой системы.</summary>
    public int MissionsAbandoned { get; init; }

    /// <summary>Изменение репутации у фракции системы (знаковое).</summary>
    public int ReputationDelta { get; init; }

    /// <summary>Выполнено редких контрактов-обёрток.</summary>
    public int RareContractsCompleted { get; init; }

    /// <summary>Открыто диковинок космоса за смену.</summary>
    public int CuriositiesDiscovered { get; init; }

    /// <summary>Открыто планет за смену.</summary>
    public int PlanetsDiscovered { get; init; }

    /// <summary>Прыжков за смену.</summary>
    public int JumpsMade { get; init; }

    /// <summary>Стыковок за смену.</summary>
    public int Dockings { get; init; }

    /// <summary>Посадок за смену.</summary>
    public int Landings { get; init; }

    /// <summary>Побед в бою за смену.</summary>
    public int CombatWins { get; init; }

    /// <summary>Пережито бедствий и станционных событий за смену.</summary>
    public int DisastersSurvived { get; init; }

    /// <summary>Эвакуаций за смену.</summary>
    public int Evacuations { get; init; }

    /// <summary>Число игроков в экипаже (1 — соло, 2+ — кооп).</summary>
    public int CoopPlayers { get; init; } = 1;

    /// <summary>Отправлено кооп-пингов за смену.</summary>
    public int CoopPings { get; init; }

    /// <summary>Оказано помощи экипажу за смену.</summary>
    public int CoopAssists { get; init; }

    /// <summary>Сыграна ли смена в рамках сходки недели.</summary>
    public bool GatheringPlayed { get; init; }

    /// <summary>Получено печатей признания за смену.</summary>
    public int RecognitionSeals { get; init; }

    /// <summary>Оставлено чаевых за смену, кр.</summary>
    public double TipsLeft { get; init; }

    /// <summary>Покупок в буфете за смену.</summary>
    public int BuffetVisits { get; init; }

    /// <summary>Сыграно партий в аркаду за смену.</summary>
    public int ArcadeGamesPlayed { get; init; }

    /// <summary>Побед в аркаде за смену.</summary>
    public int ArcadeWins { get; init; }

    /// <summary>Прочитано статей путеводителя за смену.</summary>
    public int GuideArticlesRead { get; init; }

    /// <summary>Сделано фото за смену.</summary>
    public int PhotosTaken { get; init; }

    /// <summary>Пройдено сюжетных вех за смену.</summary>
    public int StoryMilestones { get; init; }

    /// <summary>Услышано тихих сигналов за смену.</summary>
    public int QuietSignalsFound { get; init; }

    /// <summary>Закрыт ли рейс (не <see cref="RunStatus.Active"/>).</summary>
    public bool IsClosed => Status != RunStatus.Active;

    /// <summary>Ключ идентичности рейса (сид смены + номер смены) для защиты от повторного учёта.</summary>
    public string RunKey => $"{RunSeed}:{RunIndex}";

    /// <summary>
    /// Строит итоги рейса из существующего <see cref="RunSnapshot"/> без изменения снимка.
    /// Недоступные в снимке счётчики активностей остаются нулевыми.
    /// </summary>
    /// <param name="run">Снимок смены из «Полётного листа».</param>
    /// <returns>Итоги рейса с заполненными базовыми полями.</returns>
    /// <exception cref="System.ArgumentNullException">Если <paramref name="run"/> равен <see langword="null"/>.</exception>
    public static RunSummary FromSnapshot(RunSnapshot run)
    {
        System.ArgumentNullException.ThrowIfNull(run);
        return new RunSummary
        {
            RunIndex = run.RunIndex,
            RunSeed = run.RunSeed,
            Status = run.Status,
            ElapsedSeconds = run.ElapsedSeconds,
            EarnedCredits = run.EarnedCredits,
            MissionRewardCredits = run.MissionRewardCredits,
            TradeProfitCredits = run.TradeProfitCredits,
            RefuelSpentCredits = run.RefuelSpentCredits,
            MissionsCompleted = run.MissionsCompleted,
            MissionsFailed = run.MissionsFailed,
            MissionsExpired = run.MissionsExpired,
            MissionsAbandoned = run.MissionsAbandoned,
            ReputationDelta = run.ReputationDelta,
        };
    }
}
