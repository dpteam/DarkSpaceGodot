namespace DarkSpace.Core.Simulation;

/// <summary>
/// Наблюдаемое состояние внутрисистемного гиперпривода «Каскадёр» для снимка мира и HUD.
/// </summary>
/// <param name="Phase">Фаза привода (<see cref="CascadeDrivePhase"/>).</param>
/// <param name="ChargeProgress">Прогресс зарядки [0, 1] во время <see cref="CascadeDrivePhase.Charging"/>.</param>
/// <param name="Stage">Номер стадии транзита (0 вне транзита, 1..3 во время Stage1..Stage3).</param>
/// <param name="StageProgress">Прогресс текущей стадии [0, 1].</param>
/// <param name="CooldownRemainingSeconds">Остаток кулдауна, с.</param>
/// <param name="CooldownSeconds">Полная длительность кулдауна, с (константа).</param>
/// <param name="TargetKind">Тип цели, к которой готовится/выполняется прыжок.</param>
/// <param name="TargetBodyIndex">Индекс планеты-цели; для станции — -1.</param>
/// <param name="FuelCost">Стоимость прыжка в массе топлива (фиксируется при старте зарядки).</param>
/// <param name="Reason">Машиночитаемая причина последнего события/отказа/отмены.</param>
public sealed record CascadeDriveSnapshot(
    CascadeDrivePhase Phase,
    double ChargeProgress,
    int Stage,
    double StageProgress,
    double CooldownRemainingSeconds,
    double CooldownSeconds,
    NavigationTargetKind TargetKind,
    int TargetBodyIndex,
    double FuelCost,
    string Reason)
{
    /// <summary>Пустое (готовое, вне кулдауна) состояние «Каскадёра».</summary>
    public static CascadeDriveSnapshot None => new(
        CascadeDrivePhase.Idle,
        0.0,
        0,
        0.0,
        0.0,
        WorldSimulation.CascadeCooldownSeconds,
        NavigationTargetKind.None,
        -1,
        0.0,
        string.Empty);
}
