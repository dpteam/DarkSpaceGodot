namespace DarkSpace.Core.Simulation;

/// <summary>Команда перезапуска загруженной прошивки бортового ПК «Архитектор-16» с начала.</summary>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record ComputerRunCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.ComputerRun;
}
