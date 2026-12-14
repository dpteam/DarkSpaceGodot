namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда взлёта с поверхности планеты.
/// </summary>
/// <remarks>
/// Применяется только в фазе <see cref="LandingPhase.Landed"/> при остатке топлива не менее
/// <see cref="DarkSpace.Core.Systems.Planets.LandingProfile.TakeoffFuelCost"/> (2.5 массы);
/// списывает 2.5 массы и запускает детерминированный взлёт 4 с до высоты 40R.
/// Иначе команда игнорируется.
/// </remarks>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record TakeOffCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.TakeOff;
}
