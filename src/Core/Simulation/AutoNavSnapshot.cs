namespace DarkSpace.Core.Simulation;

/// <summary>
/// Наблюдаемое состояние детерминированной автонавигации для снимка мира и HUD.
/// </summary>
/// <param name="Active">Активна ли автонавигация сейчас.</param>
/// <param name="Phase">Текущая фаза (<see cref="AutoNavPhase"/>).</param>
/// <param name="TargetKind">Тип цели: планета или станция.</param>
/// <param name="TargetBodyIndex">Индекс планеты-цели; для станции — -1.</param>
/// <param name="DistanceAu">Текущее расстояние до центра цели, AU.</param>
/// <param name="Progress">Прогресс пути [0, 1] от стартовой дистанции до точки стоянки.</param>
/// <param name="EtaSeconds">Детерминированная оценка оставшегося времени, с (0 в покое/прибытии).</param>
/// <param name="FuelRequired">Оценка необходимого топлива на оставшийся путь, масса (включая резерв).</param>
/// <param name="FuelSufficient">Достаточно ли топлива для плана.</param>
/// <param name="Reason">Машиночитаемая причина последнего события/отказа/отмены (стабильный код).</param>
public sealed record AutoNavSnapshot(
    bool Active,
    AutoNavPhase Phase,
    NavigationTargetKind TargetKind,
    int TargetBodyIndex,
    double DistanceAu,
    double Progress,
    double EtaSeconds,
    double FuelRequired,
    bool FuelSufficient,
    string Reason)
{
    /// <summary>Пустое (неактивное) состояние автонавигации.</summary>
    public static AutoNavSnapshot None => new(
        false,
        AutoNavPhase.Idle,
        NavigationTargetKind.None,
        -1,
        0.0,
        0.0,
        0.0,
        0.0,
        true,
        string.Empty);
}
