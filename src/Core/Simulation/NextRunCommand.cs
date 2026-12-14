namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда «Ещё рейс»: закрывает «Полётный лист» и запускает следующую смену (<c>RunIndex + 1</c>)
/// в том же мире с новой сменой, кораблём у станции и новыми контрактами.
/// </summary>
/// <param name="PlayerId">Идентификатор игрока-отправителя.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record NextRunCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.NextRun;
}
