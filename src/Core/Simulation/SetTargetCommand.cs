namespace DarkSpace.Core.Simulation;

/// <summary>Команда назначения цели в текущей системе: планеты или станции.</summary>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
/// <param name="BodyIndex">
/// Индекс планеты-цели (0..BodyCount−1); -1 — снять цель; <see cref="WorldSimulation.StationTargetIndex"/> (-2) —
/// выбрать целью космическую станцию текущей системы (если её нет, цель сбрасывается в -1).
/// </param>
public sealed record SetTargetCommand(int PlayerId, long Sequence, int BodyIndex) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.SetTarget;
}
