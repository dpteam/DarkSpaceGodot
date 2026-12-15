namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда заказа в буфете станции «Усталый штурман»: «здесь» (списывает кредиты, пишет счётчики
/// смены и уведомление с репликой бармена) или «с собой» (то же плюс позиция в личный запас
/// <c>BuffetSnapshot.TakeawayItems</c>; борщ «Орбита» навынос недоступен).
/// </summary>
/// <param name="PlayerId">Идентификатор игрока-отправителя.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
/// <param name="ItemId">Стабильный id позиции меню (<see cref="Buffet.BarMenu"/>: 0 чай, 1 компот, 2 кофе, 3 рационы, 4 борщ).</param>
/// <param name="Takeaway"><see langword="true"/> — «с собой», <see langword="false"/> — «здесь».</param>
public sealed record BarOrderCommand(int PlayerId, long Sequence, int ItemId, bool Takeaway) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.BarOrder;
}
