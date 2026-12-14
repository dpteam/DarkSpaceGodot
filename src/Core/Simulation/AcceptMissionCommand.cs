namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда принять контракт с доски станции.
/// </summary>
/// <remarks>
/// Доступна только при активной смене, на состыкованном со станцией корабле и при отсутствии
/// активного контракта. <see cref="OfferIndex"/> — абсолютный индекс из <c>MissionOffer.OfferIndex</c>
/// текущей доски (не путать со слотом 0..2).
/// </remarks>
/// <param name="PlayerId">Идентификатор игрока-отправителя.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
/// <param name="OfferIndex">Абсолютный индекс выбранного предложения (<c>MissionOffer.OfferIndex</c>).</param>
public sealed record AcceptMissionCommand(int PlayerId, long Sequence, int OfferIndex) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.AcceptMission;
}
