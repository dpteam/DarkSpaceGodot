namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда стыковки (посадки) с целевой планетой.
/// </summary>
/// <remarks>
/// V2: применяется, если назначена цель, планета не газовый гигант, топлива хватает на посадку
/// и резерв взлёта (≥ 4.0 массы), корабль не в суперкруизе/доке/посадке и находится в коридоре
/// <see cref="DarkSpace.Core.Systems.Orbital.StarSystemModel.LandingApproachRadius"/> (40·R).
/// Запускает 8-секундное детерминированное снижение (Descent → Landed) со списанием 1.5 массы.
/// Иначе команда игнорируется.
/// </remarks>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record DockCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.Dock;
}
