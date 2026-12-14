using DarkSpace.Core.Data;

namespace DarkSpace.Core.Simulation.Run;

/// <summary>
/// Наблюдаемое состояние смены и итоги «Полётного листа» (data-only запись снимка).
/// </summary>
/// <param name="RunIndex">Номер смены (0 для первой, увеличивается «Ещё рейс»).</param>
/// <param name="RunSeed">Детерминированный сид смены, производный от WorldSeed и RunIndex.</param>
/// <param name="Status">Статус смены.</param>
/// <param name="TimeLimitSeconds">Лимит времени смены, игровые секунды (900).</param>
/// <param name="TimeRemainingSeconds">Оставшееся время смены, с (0 после истечения).</param>
/// <param name="ElapsedSeconds">Прошедшее время смены, с.</param>
/// <param name="QuotaCredits">Квота смены по заработку с контрактов, кр.</param>
/// <param name="EarnedCredits">Заработано контрактами за смену, кр. (идёт в квоту).</param>
/// <param name="MissionRewardCredits">Сумма наград за выполненные контракты, кр.</param>
/// <param name="TradeProfitCredits">Чистая прибыль торговли за смену (продажи − закупки), кр.</param>
/// <param name="RefuelSpentCredits">Потрачено на заправку за смену, кр.</param>
/// <param name="MissionsCompleted">Выполнено контрактов.</param>
/// <param name="MissionsFailed">Провалено контрактов всего (просрочка + отказ + гибель/конец смены).</param>
/// <param name="MissionsExpired">Из них провалено по дедлайну/таймеру смены.</param>
/// <param name="MissionsAbandoned">Из них расторгнуто игроком или сменой системы.</param>
/// <param name="ReputationDelta">Изменение репутации у фракции системы за смену.</param>
/// <param name="Faction">Фракция системы (заказчик контрактов).</param>
/// <param name="FactionName">Русское имя фракции для «Полётного листа».</param>
/// <param name="RankTitle">Звание смены по числу выполненных контрактов.</param>
public sealed record RunSnapshot(
    int RunIndex,
    ulong RunSeed,
    RunStatus Status,
    double TimeLimitSeconds,
    double TimeRemainingSeconds,
    double ElapsedSeconds,
    double QuotaCredits,
    double EarnedCredits,
    double MissionRewardCredits,
    double TradeProfitCredits,
    double RefuelSpentCredits,
    int MissionsCompleted,
    int MissionsFailed,
    int MissionsExpired,
    int MissionsAbandoned,
    int ReputationDelta,
    FactionType Faction,
    string FactionName,
    string RankTitle);
