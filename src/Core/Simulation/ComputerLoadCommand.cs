namespace DarkSpace.Core.Simulation;

/// <summary>Команда загрузки встроенной прошивки в бортовой ПК «Архитектор-16».</summary>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
/// <param name="ProgramId">Идентификатор прошивки из каталога <c>Archi16Programs</c>; неизвестный игнорируется.</param>
public sealed record ComputerLoadCommand(int PlayerId, long Sequence, int ProgramId) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.ComputerLoad;
}
