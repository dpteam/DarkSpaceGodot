using DarkSpace.Core.Surface;

namespace DarkSpace.Core.Simulation;

/// <summary>Намерение движения на поверхности. Положение и скорость вычисляет симуляция.</summary>
/// <param name="PlayerId">Идентификатор отправителя.</param>
/// <param name="Sequence">Порядковый номер команды отправителя.</param>
/// <param name="Input">Оси движения, направление камеры, бег и прыжок.</param>
public sealed record SurfaceMoveCommand(int PlayerId, long Sequence, SurfaceWalkInput Input) : IGameCommand
{
    /// <summary>Дискриминатор команды для сетевого протокола.</summary>
    public CommandType Type => CommandType.SurfaceMove;
}
