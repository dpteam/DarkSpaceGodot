namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда включения/выключения детерминированной автонавигации к выбранной цели (клавиша N в UI).
/// </summary>
/// <remarks>
/// <para>
/// Цель берётся из текущего выбора: планета (<see cref="SetTargetCommand"/>) или станция
/// (<c>SetTargetCommand</c> с <see cref="WorldSimulation.StationTargetIndex"/> = -2).
/// <see cref="Engage"/> = <see langword="true"/> запускает автопилот (идемпотентно, если уже активен),
/// <see langword="false"/> отменяет активную автонавигацию. Любой ручной ввод (тяга, вращение,
/// суперкруиз, «Каскадёр», смена цели, док/посадка/прыжок) автоматически прерывает автопилот.
/// </para>
/// </remarks>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
/// <param name="Engage"><see langword="true"/> — включить/подтвердить, <see langword="false"/> — отменить.</param>
public sealed record SetAutoNavigateCommand(int PlayerId, long Sequence, bool Engage) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.SetAutoNavigate;
}
