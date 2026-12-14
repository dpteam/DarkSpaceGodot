namespace DarkSpace.Core.Simulation;

/// <summary>Команда остановки бортового ПК «Архитектор-16» (до следующего запуска).</summary>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record ComputerStopCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.ComputerStop;
}
