namespace DarkSpace.Core.Simulation.Run;

/// <summary>Статус смены «Смена» (рейса).</summary>
public enum RunStatus
{
    /// <summary>Смена активна: таймер идёт, контракты принимаются.</summary>
    Active = 0,

    /// <summary>Квота выполнена: смена закрыта победой, доступен «Полётный лист».</summary>
    QuotaMet = 1,

    /// <summary>Время смены вышло: смена закрыта поражением.</summary>
    TimeExpired = 2,

    /// <summary>Корабль уничтожен: смена закрыта поражением.</summary>
    ShipDestroyed = 3,

    /// <summary>Смена прервана игроком: закрыта без выполнения квоты.</summary>
    Abandoned = 4,
}
