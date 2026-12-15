using System;
using DarkSpace.Core.ALife;
using DarkSpace.Gameplay;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Сессионный журнал визитов «живой станции» для хаба (переживает «хаб → полёт → доковый хаб» и «Ещё рейс»).
/// </summary>
/// <remarks>
/// Журнал привязан к объекту <see cref="GameContext.Session"/>: новая игра/сброс сессии
/// (<see cref="GameContext.StartNew"/>/<see cref="GameContext.Reset"/>) создают новый объект сессии,
/// и журнал автоматически очищается. В сейв не пишется; при перезапуске игры визиты начинаются заново.
/// </remarks>
internal static class StationLivingSession
{
    private static object? _boundSession;
    private static LivingStationVisitLedger _ledger = new();

    /// <summary>Актуальный журнал визитов текущей игровой сессии.</summary>
    public static LivingStationVisitLedger Ledger
    {
        get
        {
            EnsureBound();
            return _ledger;
        }
    }

    private static void EnsureBound()
    {
        object? session = GameContext.Session;
        if (!ReferenceEquals(session, _boundSession))
        {
            _boundSession = session;
            _ledger = new LivingStationVisitLedger();
        }
    }
}
