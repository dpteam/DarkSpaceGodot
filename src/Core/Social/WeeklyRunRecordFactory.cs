using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Core.Social;

/// <summary>
/// Фабрика записи о рейсе для локальной доски почёта из снимка мира.
/// </summary>
/// <remarks>
/// Чистая детерминированная функция без Godot и файлового ввода-вывода. Активная смена
/// не записывается; для закрытой смены вычисляются печать признания и сходка недели.
/// </remarks>
public static class WeeklyRunRecordFactory
{
    /// <summary>
    /// Создаёт запись о закрытом рейсе.
    /// </summary>
    /// <param name="snapshot">Снимок мира с итогами смены.</param>
    /// <param name="weekNumber">Абсолютный номер недели сходки.</param>
    /// <returns>Запись рейса или <see langword="null"/>, если снимок отсутствует или смена ещё активна.</returns>
    /// <exception cref="System.ArgumentOutOfRangeException">Если <paramref name="weekNumber"/> вне календарного диапазона.</exception>
    public static WeeklyRunRecord? CreateFromSnapshot(SimulationSnapshot? snapshot, int weekNumber)
    {
        if (snapshot is null || snapshot.Run.Status == RunStatus.Active)
        {
            return null;
        }

        RunSnapshot run = snapshot.Run;
        WeeklyGathering gathering = WeeklyGatheringGenerator.Generate(weekNumber, snapshot.WorldSeed);
        RecognitionSeal seal = RecognitionSealCatalog.Evaluate(run);
        return new WeeklyRunRecord
        {
            WorldSeed = snapshot.WorldSeed,
            RunSeed = run.RunSeed,
            RunIndex = run.RunIndex,
            WeekNumber = gathering.WeekNumber,
            WeekCode = gathering.Code,
            GatheringSeed = gathering.Seed,
            Status = run.Status,
            EarnedCredits = run.EarnedCredits,
            QuotaCredits = run.QuotaCredits,
            MissionRewardCredits = run.MissionRewardCredits,
            TradeProfitCredits = run.TradeProfitCredits,
            MissionsCompleted = run.MissionsCompleted,
            MissionsFailed = run.MissionsFailed,
            ElapsedSeconds = run.ElapsedSeconds,
            RankTitle = run.RankTitle,
            SealKind = seal.Kind,
        };
    }
}
