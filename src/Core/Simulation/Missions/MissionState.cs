namespace DarkSpace.Core.Simulation.Missions;

/// <summary>
/// Наблюдаемое состояние активного контракта (data-only запись снимка).
/// </summary>
/// <param name="Offer">Предложение, на основе которого принят контракт.</param>
/// <param name="Status">Текущий статус активного контракта (Accepted/InTransit/ReadyToReport).</param>
/// <param name="AcceptedAtSimTime">Модельное время принятия контракта, с.</param>
/// <param name="DeadlineSimTime">Модельное время истечения срока контракта, с.</param>
/// <param name="ProgressSeconds">Накопленный прогресс сканирования для разведки, с (0..HoldSeconds).</param>
public sealed record MissionState(
    MissionOffer Offer,
    MissionStatus Status,
    double AcceptedAtSimTime,
    double DeadlineSimTime,
    double ProgressSeconds);
