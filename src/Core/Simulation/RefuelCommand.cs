namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда заправить корабль на станции: полный бак за <c>ceil((MaxFuel − Fuel) × 2)</c> кредитов.
/// </summary>
/// <param name="PlayerId">Идентификатор игрока-отправителя.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record RefuelCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.Refuel;
}
