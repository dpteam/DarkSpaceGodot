namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда расторгнуть активный контракт на станции (провал: репутация −3, счётчик провалов).
/// </summary>
/// <param name="PlayerId">Идентификатор игрока-отправителя.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record AbandonMissionCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.AbandonMission;
}
