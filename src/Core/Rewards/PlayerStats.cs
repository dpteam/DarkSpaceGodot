using System;
using System.Numerics;
using System.Text.Json.Serialization;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Накопленная статистика пилота для достижений и доски почёта.
/// </summary>
/// <remarks>
/// <para>
/// Все счётчики детерминированы и не зависят от системных часов, случайности или культуры.
/// Накопительные значения зажимаются в диапазон <c>[0, MaxCounter]</c>; знаковым остаётся только
/// <see cref="TotalReputationDelta"/>.
/// </para>
/// <para>
/// Маска торговавшихся товаров хранит объединение товаров по всем сменам; количество разных
/// товаров вычисляется как число установленных битов в пределах <see cref="CommodityCatalog.Count"/>.
/// </para>
/// </remarks>
public sealed class PlayerStats
{
    /// <summary>Верхний предел любого накопительного счётчика (защита от переполнения и мусора в JSON).</summary>
    public const long MaxCounter = 1_000_000_000_000L;

    private static readonly uint CommodityMaskLimit = CommodityCatalog.Count >= 32
        ? uint.MaxValue
        : (1u << CommodityCatalog.Count) - 1u;

    /// <summary>Всего выполнено контрактов.</summary>
    public long MissionsCompleted { get; set; }

    /// <summary>Всего провалено контрактов.</summary>
    public long MissionsFailed { get; set; }

    /// <summary>Закрытых смен (рейсов) всего.</summary>
    public long RunsPlayed { get; set; }

    /// <summary>Смен, закрытых выполнением квоты.</summary>
    public long RunsQuotaMet { get; set; }

    /// <summary>Чистых смен: есть выполненные контракты и нет провалов.</summary>
    public long CleanRuns { get; set; }

    /// <summary>Текущая серия чистых смен (сбрасывается закрытой сменой с провалом/без контрактов).</summary>
    public long CleanRunStreak { get; set; }

    /// <summary>Лучшая серия чистых смен.</summary>
    public long CleanRunStreakBest { get; set; }

    /// <summary>Заработано контрактами всего, кр.</summary>
    public long TotalEarnedCredits { get; set; }

    /// <summary>Наград за контракты всего, кр.</summary>
    public long TotalMissionRewardCredits { get; set; }

    /// <summary>Прибыли торговли всего, кр.</summary>
    public long TotalTradeProfitCredits { get; set; }

    /// <summary>Оборот торговли (покупки + продажи) всего, кр.</summary>
    public long TotalTradeVolumeCredits { get; set; }

    /// <summary>Сделок купли/продажи всего.</summary>
    public long TradeDeals { get; set; }

    /// <summary>Битовая маска товаров, которыми торговал пилот (бит = id товара).</summary>
    public uint TradedCommodityMask { get; set; }

    /// <summary>Лучший заработок контрактами за смену, кр.</summary>
    public long BestRunEarnedCredits { get; set; }

    /// <summary>Лучшая прибыль торговли за смену, кр.</summary>
    public long BestRunTradeProfitCredits { get; set; }

    /// <summary>Лучшие награды за контракты за смену, кр.</summary>
    public long BestRunMissionRewardCredits { get; set; }

    /// <summary>Открыто диковинок космоса всего.</summary>
    public long CuriositiesDiscovered { get; set; }

    /// <summary>Открыто планет всего.</summary>
    public long PlanetsDiscovered { get; set; }

    /// <summary>Дальних рейсов (600+ с с результатом) всего.</summary>
    public long LongHaulRuns { get; set; }

    /// <summary>Самая длинная закрытая смена, с.</summary>
    public long LongestRunSeconds { get; set; }

    /// <summary>Прыжков всего.</summary>
    public long JumpsMade { get; set; }

    /// <summary>Стыковок всего.</summary>
    public long Dockings { get; set; }

    /// <summary>Посадок всего.</summary>
    public long Landings { get; set; }

    /// <summary>Выполнено редких контрактов-обёрток всего.</summary>
    public long RareContractsCompleted { get; set; }

    /// <summary>Побед в бою всего.</summary>
    public long CombatWins { get; set; }

    /// <summary>Пережито бедствий и станционных событий всего.</summary>
    public long DisastersSurvived { get; set; }

    /// <summary>Эвакуаций после провала вылазки всего.</summary>
    public long Evacuations { get; set; }

    /// <summary>Кооперативных смен (2+ игрока) всего.</summary>
    public long CoopRuns { get; set; }

    /// <summary>Отправлено кооп-пингов всего.</summary>
    public long CoopPings { get; set; }

    /// <summary>Оказано помощи экипажу всего.</summary>
    public long CoopAssists { get; set; }

    /// <summary>Сыграно сходок всего.</summary>
    public long GatheringsPlayed { get; set; }

    /// <summary>Получено печатей признания всего.</summary>
    public long RecognitionSealsEarned { get; set; }

    /// <summary>Оставлено чаевых всего, кр.</summary>
    public long TipsLeft { get; set; }

    /// <summary>Покупок в буфете всего.</summary>
    public long BuffetVisits { get; set; }

    /// <summary>Сыграно партий в аркаду всего.</summary>
    public long ArcadeGamesPlayed { get; set; }

    /// <summary>Побед в аркаде всего.</summary>
    public long ArcadeWins { get; set; }

    /// <summary>Сделано фото в фото-режиме всего.</summary>
    public long PhotosTaken { get; set; }

    /// <summary>Прочитано статей путеводителя всего.</summary>
    public long GuideArticlesRead { get; set; }

    /// <summary>Пройдено сюжетных вех всего.</summary>
    public long StoryMilestones { get; set; }

    /// <summary>Услышано тихих сигналов всего.</summary>
    public long QuietSignalsFound { get; set; }

    /// <summary>Попыток тарана чёрной дыры на полной скорости всего.</summary>
    public long BlackHoleRamTricks { get; set; }
    /// <summary>Разбито кораблей (закрытых смен с уничтоженным кораблём).</summary>
    public long Crashes { get; set; }

    /// <summary>Взаимодействий с питомцем (игра/кормление) всего.</summary>
    public long PetsPetted { get; set; }

    /// <summary>Открытий доски контрактов всего.</summary>
    public long ContractBoardsViewed { get; set; }

    /// <summary>Услышано озвученных TTS-реплик всего.</summary>
    public long TtsLinesHeard { get; set; }

    /// <summary>Изучено инопланетных слов (первое открытие слова) всего.</summary>
    public long AlienWordsLearned { get; set; }

    /// <summary>Суммарное изменение репутации (знаковое).</summary>
    public long TotalReputationDelta { get; set; }

    /// <summary>Количество разных торговавшихся товаров (по маске).</summary>
    [JsonIgnore]
    public int DistinctCommoditiesTraded => BitOperations.PopCount(TradedCommodityMask & CommodityMaskLimit);

    /// <summary>Пустая ли статистика (все счётчики равны нулю).</summary>
    [JsonIgnore]
    public bool IsEmpty => !HasAnyNonZero();

    /// <summary>Верхний предел маски товаров (только для тестов и валидации).</summary>
    [JsonIgnore]
    public static uint MaxCommodityMask => CommodityMaskLimit;

    /// <summary>Возвращает глубокую копию статистики.</summary>
    public PlayerStats Clone() => new()
    {
        MissionsCompleted = MissionsCompleted,
        MissionsFailed = MissionsFailed,
        RunsPlayed = RunsPlayed,
        RunsQuotaMet = RunsQuotaMet,
        CleanRuns = CleanRuns,
        CleanRunStreak = CleanRunStreak,
        CleanRunStreakBest = CleanRunStreakBest,
        TotalEarnedCredits = TotalEarnedCredits,
        TotalMissionRewardCredits = TotalMissionRewardCredits,
        TotalTradeProfitCredits = TotalTradeProfitCredits,
        TotalTradeVolumeCredits = TotalTradeVolumeCredits,
        TradeDeals = TradeDeals,
        TradedCommodityMask = TradedCommodityMask,
        BestRunEarnedCredits = BestRunEarnedCredits,
        BestRunTradeProfitCredits = BestRunTradeProfitCredits,
        BestRunMissionRewardCredits = BestRunMissionRewardCredits,
        CuriositiesDiscovered = CuriositiesDiscovered,
        PlanetsDiscovered = PlanetsDiscovered,
        LongHaulRuns = LongHaulRuns,
        LongestRunSeconds = LongestRunSeconds,
        JumpsMade = JumpsMade,
        Dockings = Dockings,
        Landings = Landings,
        RareContractsCompleted = RareContractsCompleted,
        CombatWins = CombatWins,
        DisastersSurvived = DisastersSurvived,
        Evacuations = Evacuations,
        CoopRuns = CoopRuns,
        CoopPings = CoopPings,
        CoopAssists = CoopAssists,
        GatheringsPlayed = GatheringsPlayed,
        RecognitionSealsEarned = RecognitionSealsEarned,
        TipsLeft = TipsLeft,
        BuffetVisits = BuffetVisits,
        ArcadeGamesPlayed = ArcadeGamesPlayed,
        ArcadeWins = ArcadeWins,
        PhotosTaken = PhotosTaken,
        GuideArticlesRead = GuideArticlesRead,
        StoryMilestones = StoryMilestones,
        QuietSignalsFound = QuietSignalsFound,
        BlackHoleRamTricks = BlackHoleRamTricks,
        Crashes = Crashes,
        PetsPetted = PetsPetted,
        ContractBoardsViewed = ContractBoardsViewed,
        TtsLinesHeard = TtsLinesHeard,
        AlienWordsLearned = AlienWordsLearned,
        TotalReputationDelta = TotalReputationDelta,
    };

    /// <summary>
    /// Приводит все счётчики к допустимым значениям: отрицательные и нечисловые — к нулю,
    /// превышающие <see cref="MaxCounter"/> — к пределу, маску товаров — к известным битам.
    /// </summary>
    public void Normalize()
    {
        MissionsCompleted = ClampCounter(MissionsCompleted);
        MissionsFailed = ClampCounter(MissionsFailed);
        RunsPlayed = ClampCounter(RunsPlayed);
        RunsQuotaMet = ClampCounter(RunsQuotaMet);
        CleanRuns = ClampCounter(CleanRuns);
        CleanRunStreak = ClampCounter(CleanRunStreak);
        CleanRunStreakBest = ClampCounter(CleanRunStreakBest);
        if (CleanRunStreakBest < CleanRunStreak)
        {
            CleanRunStreakBest = CleanRunStreak;
        }

        TotalEarnedCredits = ClampCounter(TotalEarnedCredits);
        TotalMissionRewardCredits = ClampCounter(TotalMissionRewardCredits);
        TotalTradeProfitCredits = ClampCounter(TotalTradeProfitCredits);
        TotalTradeVolumeCredits = ClampCounter(TotalTradeVolumeCredits);
        TradeDeals = ClampCounter(TradeDeals);
        TradedCommodityMask &= CommodityMaskLimit;
        BestRunEarnedCredits = ClampCounter(BestRunEarnedCredits);
        BestRunTradeProfitCredits = ClampCounter(BestRunTradeProfitCredits);
        BestRunMissionRewardCredits = ClampCounter(BestRunMissionRewardCredits);
        CuriositiesDiscovered = ClampCounter(CuriositiesDiscovered);
        PlanetsDiscovered = ClampCounter(PlanetsDiscovered);
        LongHaulRuns = ClampCounter(LongHaulRuns);
        LongestRunSeconds = ClampCounter(LongestRunSeconds);
        JumpsMade = ClampCounter(JumpsMade);
        Dockings = ClampCounter(Dockings);
        Landings = ClampCounter(Landings);
        RareContractsCompleted = ClampCounter(RareContractsCompleted);
        CombatWins = ClampCounter(CombatWins);
        DisastersSurvived = ClampCounter(DisastersSurvived);
        Evacuations = ClampCounter(Evacuations);
        CoopRuns = ClampCounter(CoopRuns);
        CoopPings = ClampCounter(CoopPings);
        CoopAssists = ClampCounter(CoopAssists);
        GatheringsPlayed = ClampCounter(GatheringsPlayed);
        RecognitionSealsEarned = ClampCounter(RecognitionSealsEarned);
        TipsLeft = ClampCounter(TipsLeft);
        BuffetVisits = ClampCounter(BuffetVisits);
        ArcadeGamesPlayed = ClampCounter(ArcadeGamesPlayed);
        ArcadeWins = ClampCounter(ArcadeWins);
        PhotosTaken = ClampCounter(PhotosTaken);
        GuideArticlesRead = ClampCounter(GuideArticlesRead);
        StoryMilestones = ClampCounter(StoryMilestones);
        QuietSignalsFound = ClampCounter(QuietSignalsFound);
        BlackHoleRamTricks = ClampCounter(BlackHoleRamTricks);
        Crashes = ClampCounter(Crashes);
        PetsPetted = ClampCounter(PetsPetted);
        ContractBoardsViewed = ClampCounter(ContractBoardsViewed);
        TtsLinesHeard = ClampCounter(TtsLinesHeard);
        AlienWordsLearned = ClampCounter(AlienWordsLearned);
        TotalReputationDelta = ClampSigned(TotalReputationDelta);
    }

    /// <summary>
    /// Учитывает итоги закрытого рейса в накопительной статистике.
    /// </summary>
    /// <remarks>
    /// Активный рейс игнорируется. Отрицательные, нечисловые и бесконечные значения итогов
    /// безопасно трактуются как ноль; большие значения зажимаются к <see cref="MaxCounter"/>.
    /// Чистая серия растёт, если в смене есть выполненные контракты и нет провалов,
    /// и сбрасывается любой другой закрытой сменой.
    /// </remarks>
    /// <param name="run">Итоги закрытого рейса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="run"/> равен <see langword="null"/>.</exception>
    public void ApplyRun(RunSummary run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (!run.IsClosed)
        {
            return;
        }

        long completed = SanitizeInt(run.MissionsCompleted);
        long failed = SanitizeInt(run.MissionsFailed);
        long elapsedSeconds = ToCounter(run.ElapsedSeconds);
        long earned = ToCounter(run.EarnedCredits);
        long reward = ToCounter(run.MissionRewardCredits);
        long profit = ToCounter(run.TradeProfitCredits);
        long volume = ToCounter(run.TradeVolumeCredits);

        RunsPlayed = AddCounter(RunsPlayed, 1);
        if (run.Status == RunStatus.QuotaMet)
        {
            RunsQuotaMet = AddCounter(RunsQuotaMet, 1);
        }

        if (run.Status == RunStatus.ShipDestroyed)
        {
            Crashes = AddCounter(Crashes, 1);
        }

        MissionsCompleted = AddCounter(MissionsCompleted, completed);
        MissionsFailed = AddCounter(MissionsFailed, failed);

        bool clean = completed > 0 && failed == 0;
        if (clean)
        {
            CleanRuns = AddCounter(CleanRuns, 1);
            CleanRunStreak = AddCounter(CleanRunStreak, 1);
            if (CleanRunStreak > CleanRunStreakBest)
            {
                CleanRunStreakBest = CleanRunStreak;
            }
        }
        else
        {
            CleanRunStreak = 0;
        }

        TotalEarnedCredits = AddCounter(TotalEarnedCredits, earned);
        TotalMissionRewardCredits = AddCounter(TotalMissionRewardCredits, reward);
        TotalTradeProfitCredits = AddCounter(TotalTradeProfitCredits, profit);
        TotalTradeVolumeCredits = AddCounter(TotalTradeVolumeCredits, volume);
        TradeDeals = AddCounter(TradeDeals, SanitizeInt(run.TradesCount));
        TradedCommodityMask |= run.TradedCommodityMask & CommodityMaskLimit;

        if (earned > BestRunEarnedCredits)
        {
            BestRunEarnedCredits = earned;
        }

        if (profit > BestRunTradeProfitCredits)
        {
            BestRunTradeProfitCredits = profit;
        }

        if (reward > BestRunMissionRewardCredits)
        {
            BestRunMissionRewardCredits = reward;
        }

        bool hasResult = completed > 0 || earned > 0;
        if (hasResult && elapsedSeconds >= LongHaulMinSeconds)
        {
            LongHaulRuns = AddCounter(LongHaulRuns, 1);
        }

        if (elapsedSeconds > LongestRunSeconds)
        {
            LongestRunSeconds = elapsedSeconds;
        }

        CuriositiesDiscovered = AddCounter(CuriositiesDiscovered, SanitizeInt(run.CuriositiesDiscovered));
        PlanetsDiscovered = AddCounter(PlanetsDiscovered, SanitizeInt(run.PlanetsDiscovered));
        JumpsMade = AddCounter(JumpsMade, SanitizeInt(run.JumpsMade));
        Dockings = AddCounter(Dockings, SanitizeInt(run.Dockings));
        Landings = AddCounter(Landings, SanitizeInt(run.Landings));
        RareContractsCompleted = AddCounter(RareContractsCompleted, SanitizeInt(run.RareContractsCompleted));
        CombatWins = AddCounter(CombatWins, SanitizeInt(run.CombatWins));
        DisastersSurvived = AddCounter(DisastersSurvived, SanitizeInt(run.DisastersSurvived));
        Evacuations = AddCounter(Evacuations, SanitizeInt(run.Evacuations));
        if (SanitizeInt(run.CoopPlayers) >= 2)
        {
            CoopRuns = AddCounter(CoopRuns, 1);
        }

        CoopPings = AddCounter(CoopPings, SanitizeInt(run.CoopPings));
        CoopAssists = AddCounter(CoopAssists, SanitizeInt(run.CoopAssists));
        if (run.GatheringPlayed)
        {
            GatheringsPlayed = AddCounter(GatheringsPlayed, 1);
        }

        RecognitionSealsEarned = AddCounter(RecognitionSealsEarned, SanitizeInt(run.RecognitionSeals));
        TipsLeft = AddCounter(TipsLeft, ToCounter(run.TipsLeft));
        BuffetVisits = AddCounter(BuffetVisits, SanitizeInt(run.BuffetVisits));
        ArcadeGamesPlayed = AddCounter(ArcadeGamesPlayed, SanitizeInt(run.ArcadeGamesPlayed));
        ArcadeWins = AddCounter(ArcadeWins, SanitizeInt(run.ArcadeWins));
        PhotosTaken = AddCounter(PhotosTaken, SanitizeInt(run.PhotosTaken));
        GuideArticlesRead = AddCounter(GuideArticlesRead, SanitizeInt(run.GuideArticlesRead));
        StoryMilestones = AddCounter(StoryMilestones, SanitizeInt(run.StoryMilestones));
        QuietSignalsFound = AddCounter(QuietSignalsFound, SanitizeInt(run.QuietSignalsFound));
        TotalReputationDelta = AddSigned(TotalReputationDelta, run.ReputationDelta);
    }

    /// <summary>
    /// Сливает статистику поэлементно по максимуму (идемпотентно и коммутативно).
    /// </summary>
    /// <remarks>
    /// Используется для слияния снимков сохранения/резервных копий, а не для сложения двух разных
    /// прохождений. Повторный вызов с теми же данными не меняет результат.
    /// </remarks>
    /// <param name="other">Другая статистика.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public void MergeMax(PlayerStats other)
    {
        ArgumentNullException.ThrowIfNull(other);
        other.Normalize();
        MissionsCompleted = Math.Max(MissionsCompleted, other.MissionsCompleted);
        MissionsFailed = Math.Max(MissionsFailed, other.MissionsFailed);
        RunsPlayed = Math.Max(RunsPlayed, other.RunsPlayed);
        RunsQuotaMet = Math.Max(RunsQuotaMet, other.RunsQuotaMet);
        CleanRuns = Math.Max(CleanRuns, other.CleanRuns);
        CleanRunStreak = Math.Max(CleanRunStreak, other.CleanRunStreak);
        CleanRunStreakBest = Math.Max(CleanRunStreakBest, other.CleanRunStreakBest);
        TotalEarnedCredits = Math.Max(TotalEarnedCredits, other.TotalEarnedCredits);
        TotalMissionRewardCredits = Math.Max(TotalMissionRewardCredits, other.TotalMissionRewardCredits);
        TotalTradeProfitCredits = Math.Max(TotalTradeProfitCredits, other.TotalTradeProfitCredits);
        TotalTradeVolumeCredits = Math.Max(TotalTradeVolumeCredits, other.TotalTradeVolumeCredits);
        TradeDeals = Math.Max(TradeDeals, other.TradeDeals);
        TradedCommodityMask |= other.TradedCommodityMask & CommodityMaskLimit;
        BestRunEarnedCredits = Math.Max(BestRunEarnedCredits, other.BestRunEarnedCredits);
        BestRunTradeProfitCredits = Math.Max(BestRunTradeProfitCredits, other.BestRunTradeProfitCredits);
        BestRunMissionRewardCredits = Math.Max(BestRunMissionRewardCredits, other.BestRunMissionRewardCredits);
        CuriositiesDiscovered = Math.Max(CuriositiesDiscovered, other.CuriositiesDiscovered);
        PlanetsDiscovered = Math.Max(PlanetsDiscovered, other.PlanetsDiscovered);
        LongHaulRuns = Math.Max(LongHaulRuns, other.LongHaulRuns);
        LongestRunSeconds = Math.Max(LongestRunSeconds, other.LongestRunSeconds);
        JumpsMade = Math.Max(JumpsMade, other.JumpsMade);
        Dockings = Math.Max(Dockings, other.Dockings);
        Landings = Math.Max(Landings, other.Landings);
        RareContractsCompleted = Math.Max(RareContractsCompleted, other.RareContractsCompleted);
        CombatWins = Math.Max(CombatWins, other.CombatWins);
        DisastersSurvived = Math.Max(DisastersSurvived, other.DisastersSurvived);
        Evacuations = Math.Max(Evacuations, other.Evacuations);
        CoopRuns = Math.Max(CoopRuns, other.CoopRuns);
        CoopPings = Math.Max(CoopPings, other.CoopPings);
        CoopAssists = Math.Max(CoopAssists, other.CoopAssists);
        GatheringsPlayed = Math.Max(GatheringsPlayed, other.GatheringsPlayed);
        RecognitionSealsEarned = Math.Max(RecognitionSealsEarned, other.RecognitionSealsEarned);
        TipsLeft = Math.Max(TipsLeft, other.TipsLeft);
        BuffetVisits = Math.Max(BuffetVisits, other.BuffetVisits);
        ArcadeGamesPlayed = Math.Max(ArcadeGamesPlayed, other.ArcadeGamesPlayed);
        ArcadeWins = Math.Max(ArcadeWins, other.ArcadeWins);
        PhotosTaken = Math.Max(PhotosTaken, other.PhotosTaken);
        GuideArticlesRead = Math.Max(GuideArticlesRead, other.GuideArticlesRead);
        StoryMilestones = Math.Max(StoryMilestones, other.StoryMilestones);
        QuietSignalsFound = Math.Max(QuietSignalsFound, other.QuietSignalsFound);
        BlackHoleRamTricks = Math.Max(BlackHoleRamTricks, other.BlackHoleRamTricks);
        Crashes = Math.Max(Crashes, other.Crashes);
        PetsPetted = Math.Max(PetsPetted, other.PetsPetted);
        ContractBoardsViewed = Math.Max(ContractBoardsViewed, other.ContractBoardsViewed);
        TtsLinesHeard = Math.Max(TtsLinesHeard, other.TtsLinesHeard);
        AlienWordsLearned = Math.Max(AlienWordsLearned, other.AlienWordsLearned);
        TotalReputationDelta = Math.Max(TotalReputationDelta, other.TotalReputationDelta);
        Normalize();
    }

    /// <summary>Минимальная длительность смены для «дальнего рейса», с.</summary>
    public const long LongHaulMinSeconds = 600;

    /// <summary>Приводит неотрицательное значение к диапазону счётчика.</summary>
    internal static long ClampCounter(long value)
    {
        if (value < 0)
        {
            return 0;
        }

        return value > MaxCounter ? MaxCounter : value;
    }

    /// <summary>Приводит знаковое значение к диапазону <c>[-MaxCounter, MaxCounter]</c>.</summary>
    internal static long ClampSigned(long value)
    {
        if (value > MaxCounter)
        {
            return MaxCounter;
        }

        if (value < -MaxCounter)
        {
            return -MaxCounter;
        }

        return value;
    }

    /// <summary>Преобразует число с плавающей точкой в неотрицательный счётчик с отбрасыванием дробной части.</summary>
    internal static long ToCounter(double value)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            return 0;
        }

        if (value >= MaxCounter)
        {
            return MaxCounter;
        }

        return (long)Math.Floor(value);
    }

    internal static long SanitizeInt(int value) => value <= 0 ? 0 : value;

    internal static long AddCounter(long current, long delta)
    {
        if (current >= MaxCounter || delta <= 0)
        {
            return ClampCounter(current);
        }

        long room = MaxCounter - ClampCounter(current);
        return room <= delta ? MaxCounter : current + delta;
    }

    /// <summary>
    /// Прибавляет знаковое значение с насыщением на границах <c>[-MaxCounter, MaxCounter]</c>
    /// без переполнения <see cref="long"/>.
    /// </summary>
    /// <param name="current">Текущее значение (вне диапазона зажимается).</param>
    /// <param name="delta">Приращение (может быть любым, включая <see cref="long.MaxValue"/>).</param>
    internal static long AddSigned(long current, long delta)
    {
        long safeCurrent = ClampSigned(current);
        if (delta > 0)
        {
            // MaxCounter - delta не переполняется: delta <= long.MaxValue, а MaxCounter мало.
            return safeCurrent > MaxCounter - delta ? MaxCounter : safeCurrent + delta;
        }

        if (delta < 0)
        {
            // -MaxCounter - safeCurrent лежит в [-2*MaxCounter, 0], поэтому сравнение безопасно.
            return delta < -MaxCounter - safeCurrent ? -MaxCounter : safeCurrent + delta;
        }

        return safeCurrent;
    }

    private bool HasAnyNonZero()
        => MissionsCompleted != 0
            || MissionsFailed != 0
            || RunsPlayed != 0
            || RunsQuotaMet != 0
            || CleanRuns != 0
            || CleanRunStreak != 0
            || CleanRunStreakBest != 0
            || TotalEarnedCredits != 0
            || TotalMissionRewardCredits != 0
            || TotalTradeProfitCredits != 0
            || TotalTradeVolumeCredits != 0
            || TradeDeals != 0
            || TradedCommodityMask != 0
            || BestRunEarnedCredits != 0
            || BestRunTradeProfitCredits != 0
            || BestRunMissionRewardCredits != 0
            || CuriositiesDiscovered != 0
            || PlanetsDiscovered != 0
            || LongHaulRuns != 0
            || LongestRunSeconds != 0
            || JumpsMade != 0
            || Dockings != 0
            || Landings != 0
            || RareContractsCompleted != 0
            || CombatWins != 0
            || DisastersSurvived != 0
            || Evacuations != 0
            || CoopRuns != 0
            || CoopPings != 0
            || CoopAssists != 0
            || GatheringsPlayed != 0
            || RecognitionSealsEarned != 0
            || TipsLeft != 0
            || BuffetVisits != 0
            || ArcadeGamesPlayed != 0
            || ArcadeWins != 0
            || PhotosTaken != 0
            || GuideArticlesRead != 0
            || StoryMilestones != 0
            || QuietSignalsFound != 0
            || BlackHoleRamTricks != 0
            || Crashes != 0
            || PetsPetted != 0
            || ContractBoardsViewed != 0
            || TtsLinesHeard != 0
            || AlienWordsLearned != 0
            || TotalReputationDelta != 0;
}
