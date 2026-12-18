namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда отстыковки от космической станции: явный детерминированный старт из дока.
/// </summary>
/// <remarks>
/// <para>
/// Применяется только при <see cref="WorldSimulation.DockedStation"/> и не в транзите «Каскадёра».
/// Корабль остаётся в точке дока (смещение по нормали дока от центра станции) и получает нулевую
/// относительную скорость в локальном фрейме планеты-хозяина, поэтому со следующего тика работает
/// обычная физика полёта, а повторная стыковка (<see cref="DockStationCommand"/>) снова доступна.
/// </para>
/// <para>
/// Команда заменяет неявное снятие с дока микро-тягой в представлении: старт из хаба станции —
/// обычный интерактив в том же мире, без подмены сцены и без телепорта (позиция не меняется).
/// </para>
/// <para>Если корабль не в доке — команда игнорируется без уведомлений.</para>
/// </remarks>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record UndockStationCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.UndockStation;
}