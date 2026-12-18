using System;
using System.Collections.Generic;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Сервис достижений Phase 1: принимает игровые события, накапливает статистику и открывает достижения.
/// </summary>
/// <remarks>
/// <para>
/// Сервис — тонкая детерминированная обёртка над <see cref="RewardsSystem"/>: каждое событие
/// увеличивает ровно один (или несколько связанных) счётчик <see cref="PlayerStats"/> на заданную
/// величину и сразу вызывает <see cref="RewardsSystem.Evaluate"/>. Повторное событие не дублирует
/// уже открытое достижение (это гарантирует ядро), а прогресс и проценты считаются по сохранённой
/// статистике.
/// </para>
/// <para>
/// Время передаётся вызывающей стороной как игровая секунда; системные часы, случайность и культура
/// не используются. Закрытие смены обрабатывается через <see cref="CompleteRun"/>: рейсовые условия
/// проверяются по <see cref="RunSummary"/>, а накопленные событиями счётчики повторно не суммируются.
/// </para>
/// </remarks>
public sealed class AchievementService
{
    private readonly RewardsSystem _rewards;

    /// <summary>Создаёт пустой сервис достижений.</summary>
    public AchievementService()
        : this(new RewardsSystem())
    {
    }

    /// <summary>Создаёт сервис поверх готовой системы наград.</summary>
    /// <param name="rewards">Система наград.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="rewards"/> равен <see langword="null"/>.</exception>
    public AchievementService(RewardsSystem rewards)
    {
        ArgumentNullException.ThrowIfNull(rewards);
        _rewards = rewards;
    }

    /// <summary>Базовая система наград (статистика, разблокировки, косметика, записи).</summary>
    public RewardsSystem Rewards => _rewards;

    /// <summary>Копия накопленной статистики пилота.</summary>
    public PlayerStats Stats => _rewards.Stats;

    /// <summary>Количество разблокированных достижений.</summary>
    public int UnlockedCount => _rewards.UnlockedCount;

    /// <summary>Общее количество достижений каталога.</summary>
    public int TotalCount => AchievementCatalog.All.Count;

    /// <summary>Доля разблокированных достижений от 0 до 1 (для общего прогресса).</summary>
    public double CompletionRatio => TotalCount <= 0 ? 0.0 : (double)UnlockedCount / TotalCount;

    /// <summary>Проверяет, разблокировано ли достижение.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    public bool IsUnlocked(string? achievementId) => _rewards.IsUnlocked(achievementId);

    /// <summary>Возвращает игровую секунду разблокировки достижения или <see langword="null"/>.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    public long? GetUnlockedAtSecond(string? achievementId) => _rewards.GetUnlockedAtSecond(achievementId);

    /// <summary>Учитывает открытие диковинки космоса.</summary>
    /// <param name="count">Сколько диковинок открыто за событие (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordCuriosityDiscovered(int count = 1, long gameSecond = 0)
        => Mutate(s => s.CuriositiesDiscovered = PlayerStats.AddCounter(s.CuriositiesDiscovered, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>
    /// Учитывает находку диковинки одним событием: всегда открывает диковинку и, для планеты-аномалии,
    /// дополнительно планету. Оба счётчика и все новые разблокировки возвращаются одним результатом.
    /// </summary>
    /// <param name="planetAnomaly">Диковинка является планетой-аномалией.</param>
    /// <param name="count">Сколько находок за событие (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordCuriosityDiscovery(bool planetAnomaly, int count = 1, long gameSecond = 0)
    {
        long safe = PlayerStats.SanitizeInt(count);
        return Mutate(
            s =>
            {
                s.CuriositiesDiscovered = PlayerStats.AddCounter(s.CuriositiesDiscovered, safe);
                if (planetAnomaly)
                {
                    s.PlanetsDiscovered = PlayerStats.AddCounter(s.PlanetsDiscovered, safe);
                }
            },
            gameSecond);
    }

    /// <summary>Учитывает открытие планеты.</summary>
    /// <param name="count">Сколько планет открыто (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordPlanetDiscovered(int count = 1, long gameSecond = 0)
        => Mutate(s => s.PlanetsDiscovered = PlayerStats.AddCounter(s.PlanetsDiscovered, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает посадку на планету.</summary>
    /// <param name="count">Сколько посадок совершено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordLanding(int count = 1, long gameSecond = 0)
        => Mutate(s => s.Landings = PlayerStats.AddCounter(s.Landings, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает стыковку со станцией.</summary>
    /// <param name="count">Сколько стыковок совершено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordDocking(int count = 1, long gameSecond = 0)
        => Mutate(s => s.Dockings = PlayerStats.AddCounter(s.Dockings, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает прыжок между системами или галактиками.</summary>
    /// <param name="count">Сколько прыжков совершено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordJump(int count = 1, long gameSecond = 0)
        => Mutate(s => s.JumpsMade = PlayerStats.AddCounter(s.JumpsMade, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает выполненный контракт (включая редкие обёртки).</summary>
    /// <param name="rare">Является ли контракт редкой обёрткой.</param>
    /// <param name="count">Сколько контрактов выполнено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordMissionCompleted(bool rare = false, int count = 1, long gameSecond = 0)
    {
        int safe = count <= 0 ? 0 : count;
        return Mutate(
            s =>
            {
                s.MissionsCompleted = PlayerStats.AddCounter(s.MissionsCompleted, safe);
                if (rare)
                {
                    s.RareContractsCompleted = PlayerStats.AddCounter(s.RareContractsCompleted, safe);
                }
            },
            gameSecond);
    }

    /// <summary>Учитывает проваленный контракт.</summary>
    /// <param name="count">Сколько контрактов провалено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordMissionFailed(int count = 1, long gameSecond = 0)
        => Mutate(s => s.MissionsFailed = PlayerStats.AddCounter(s.MissionsFailed, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает награду за контракты (заработанные кредиты).</summary>
    /// <param name="credits">Сумма награды; отрицательные и нечисловые значения игнорируются.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordContractEarnedCredits(double credits, long gameSecond = 0)
        => Mutate(s => s.TotalEarnedCredits = PlayerStats.AddCounter(s.TotalEarnedCredits, PlayerStats.ToCounter(credits)), gameSecond);

    /// <summary>Учитывает прибыль торговли.</summary>
    /// <param name="credits">Прирост прибыли; отрицательные и нечисловые значения игнорируются.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordTradeProfit(double credits, long gameSecond = 0)
        => Mutate(s => s.TotalTradeProfitCredits = PlayerStats.AddCounter(s.TotalTradeProfitCredits, PlayerStats.ToCounter(credits)), gameSecond);

    /// <summary>Учитывает торговую сделку: оборот и товар в маске каталога.</summary>
    /// <param name="commodityId">Идентификатор товара из каталога (вне диапазона игнорируется в маске).</param>
    /// <param name="volumeCredits">Оборот сделки (покупка или продажа), кр.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordTradeDeal(int commodityId, double volumeCredits, long gameSecond = 0)
    {
        if (commodityId < 0 || commodityId >= CommodityCatalog.Count)
        {
            return RewardsEvaluationResult.Create(
                Array.Empty<AchievementDefinition>(),
                _rewards.UnlockedCount,
                NormalizeSecond(gameSecond));
        }

        return Mutate(
            s =>
            {
                s.TradeDeals = PlayerStats.AddCounter(s.TradeDeals, 1);
                s.TotalTradeVolumeCredits = PlayerStats.AddCounter(s.TotalTradeVolumeCredits, PlayerStats.ToCounter(volumeCredits));
                if (commodityId < 32)
                {
                    s.TradedCommodityMask |= 1u << commodityId;
                }
            },
            gameSecond);
    }

    /// <summary>Учитывает изменение репутации (знаковое).</summary>
    /// <param name="delta">Изменение репутации.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordReputationDelta(long delta, long gameSecond = 0)
        => Mutate(s => s.TotalReputationDelta = PlayerStats.AddSigned(s.TotalReputationDelta, delta), gameSecond);

    /// <summary>Учитывает пережитое бедствие или станционное событие.</summary>
    /// <param name="count">Сколько событий пережито (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordDisasterSurvived(int count = 1, long gameSecond = 0)
        => Mutate(s => s.DisastersSurvived = PlayerStats.AddCounter(s.DisastersSurvived, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает эвакуацию с поверхности после провала вылазки.</summary>
    /// <param name="count">Сколько эвакуаций пережито (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordEvacuation(int count = 1, long gameSecond = 0)
        => Mutate(s => s.Evacuations = PlayerStats.AddCounter(s.Evacuations, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает победу в бою.</summary>
    /// <param name="count">Сколько побед одержано (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordCombatWin(int count = 1, long gameSecond = 0)
        => Mutate(s => s.CombatWins = PlayerStats.AddCounter(s.CombatWins, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает отправленный кооп-пинг.</summary>
    /// <param name="count">Сколько пингов отправлено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordCoopPing(int count = 1, long gameSecond = 0)
        => Mutate(s => s.CoopPings = PlayerStats.AddCounter(s.CoopPings, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает помощь экипажу.</summary>
    /// <param name="count">Сколько раз оказана помощь (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordCoopAssist(int count = 1, long gameSecond = 0)
        => Mutate(s => s.CoopAssists = PlayerStats.AddCounter(s.CoopAssists, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает сыгранную сходку недели.</summary>
    /// <param name="count">Сколько сходок сыграно (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordGatheringPlayed(int count = 1, long gameSecond = 0)
        => Mutate(s => s.GatheringsPlayed = PlayerStats.AddCounter(s.GatheringsPlayed, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает полученную печать признания.</summary>
    /// <param name="count">Сколько печатей получено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordRecognitionSeal(int count = 1, long gameSecond = 0)
        => Mutate(s => s.RecognitionSealsEarned = PlayerStats.AddCounter(s.RecognitionSealsEarned, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает оставленные чаевые.</summary>
    /// <param name="credits">Сумма чаевых; отрицательные значения игнорируются.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordTips(double credits, long gameSecond = 0)
        => Mutate(s => s.TipsLeft = PlayerStats.AddCounter(s.TipsLeft, PlayerStats.ToCounter(credits)), gameSecond);

    /// <summary>Учитывает покупку в буфете.</summary>
    /// <param name="count">Сколько покупок сделано (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordBuffetVisit(int count = 1, long gameSecond = 0)
        => Mutate(s => s.BuffetVisits = PlayerStats.AddCounter(s.BuffetVisits, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает сыгранную партию в аркаде.</summary>
    /// <param name="count">Сколько партий сыграно (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordArcadeGamePlayed(int count = 1, long gameSecond = 0)
        => Mutate(s => s.ArcadeGamesPlayed = PlayerStats.AddCounter(s.ArcadeGamesPlayed, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает победу в аркаде.</summary>
    /// <param name="count">Сколько побед одержано (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordArcadeWin(int count = 1, long gameSecond = 0)
        => Mutate(s => s.ArcadeWins = PlayerStats.AddCounter(s.ArcadeWins, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает сделанный снимок в фото-режиме.</summary>
    /// <param name="count">Сколько снимков сделано (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordPhoto(int count = 1, long gameSecond = 0)
        => Mutate(s => s.PhotosTaken = PlayerStats.AddCounter(s.PhotosTaken, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает прочитанную статью путеводителя.</summary>
    /// <param name="count">Сколько статей прочитано (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordGuideArticleRead(int count = 1, long gameSecond = 0)
        => Mutate(s => s.GuideArticlesRead = PlayerStats.AddCounter(s.GuideArticlesRead, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает пройденную сюжетную веху.</summary>
    /// <param name="count">Сколько вех пройдено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordStoryMilestone(int count = 1, long gameSecond = 0)
        => Mutate(s => s.StoryMilestones = PlayerStats.AddCounter(s.StoryMilestones, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает услышанный тихий сигнал (секретная находка).</summary>
    /// <param name="count">Сколько сигналов услышано (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordQuietSignal(int count = 1, long gameSecond = 0)
        => Mutate(s => s.QuietSignalsFound = PlayerStats.AddCounter(s.QuietSignalsFound, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает попытку тарана чёрной дыры на полной скорости.</summary>
    /// <param name="count">Сколько попыток засчитано (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordBlackHoleRamTrick(int count = 1, long gameSecond = 0)
        => Mutate(s => s.BlackHoleRamTricks = PlayerStats.AddCounter(s.BlackHoleRamTricks, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает разбитый корабль (закрытая смена со статусом уничтожения).</summary>
    /// <param name="count">Сколько кораблей разбито (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordCrash(int count = 1, long gameSecond = 0)
        => Mutate(s => s.Crashes = PlayerStats.AddCounter(s.Crashes, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает взаимодействие с питомцем (игра или кормление).</summary>
    /// <param name="count">Сколько взаимодействий произошло (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordPetPetted(int count = 1, long gameSecond = 0)
        => Mutate(s => s.PetsPetted = PlayerStats.AddCounter(s.PetsPetted, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает открытие доски контрактов.</summary>
    /// <param name="count">Сколько раз доска открыта (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordContractBoardViewed(int count = 1, long gameSecond = 0)
        => Mutate(s => s.ContractBoardsViewed = PlayerStats.AddCounter(s.ContractBoardsViewed, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает озвученную TTS-реплику.</summary>
    /// <param name="count">Сколько реплик услышано (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordTtsLineHeard(int count = 1, long gameSecond = 0)
        => Mutate(s => s.TtsLinesHeard = PlayerStats.AddCounter(s.TtsLinesHeard, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>Учитывает впервые изученное инопланетное слово.</summary>
    /// <param name="count">Сколько новых слов изучено (не меньше нуля).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public RewardsEvaluationResult RecordAlienWordLearned(int count = 1, long gameSecond = 0)
        => Mutate(s => s.AlienWordsLearned = PlayerStats.AddCounter(s.AlienWordsLearned, PlayerStats.SanitizeInt(count)), gameSecond);

    /// <summary>
    /// Закрывает смену: проверяет рейсовые условия и обновляет историю смен (серии, дальние рейсы, кооп).
    /// </summary>
    /// <remarks>
    /// Счётчики, уже накопленные событиями (<c>Record*</c>), повторно не суммируются. Повторный
    /// вызов для той же пары <c>(RunSeed, RunIndex)</c> ничего не меняет и не дублирует награды.
    /// </remarks>
    /// <param name="run">Итоги закрытой смены.</param>
    /// <param name="gameSecond">Игровая секунда закрытия смены.</param>
    public RewardsEvaluationResult CompleteRun(RunSummary run, long gameSecond = 0)
        => _rewards.EvaluateClosedRun(run, gameSecond);

    /// <summary>Строит локальную доску почёта по текущей статистике.</summary>
    /// <param name="gameSecond">Игровая секунда для контекста.</param>
    public HonorBoard BuildBoard(long gameSecond = 0)
        => _rewards.BuildHonorBoard(new RewardsContext(_rewards.Stats, null, NormalizeSecond(gameSecond)));

    /// <summary>Сериализует состояние сервиса в JSON (схема наград v1).</summary>
    public string ToJson() => _rewards.ToJson();

    /// <summary>Создаёт сервис из сохранённого JSON; при ошибке — пустой сервис.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="service">Восстановленный сервис или новый пустой при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out AchievementService service)
    {
        if (RewardsSystem.TryFromJson(json, out RewardsSystem rewards))
        {
            service = new AchievementService(rewards);
            return true;
        }

        service = new AchievementService();
        return false;
    }

    /// <summary>Создаёт сервис из состояния наград.</summary>
    /// <param name="state">Нормализованное состояние наград.</param>
    public static AchievementService FromSaveState(RewardsSaveState state)
        => new(RewardsSystem.FromSaveState(state));

    private RewardsEvaluationResult Mutate(Action<PlayerStats> mutate, long gameSecond)
    {
        PlayerStats stats = _rewards.Stats;
        mutate(stats);
        return _rewards.Evaluate(new RewardsContext(stats, null, NormalizeSecond(gameSecond)));
    }

    private static long NormalizeSecond(long gameSecond) => gameSecond < 0 ? 0 : gameSecond;
}
