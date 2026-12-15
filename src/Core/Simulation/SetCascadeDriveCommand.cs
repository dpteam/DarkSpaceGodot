namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда управления внутрисистемным гиперприводом «Каскадёр» (клавиша J в UI).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Engage"/> = <see langword="true"/> запускает 3.5-секундную зарядку (из импульса или
/// суперкруиза — суперкруиз автоматически сбрасывается), если выбрана цель (планета/станция),
/// корабль не в доке/посадке, не уничтожен, вне зоны масс-лока и топлива хватает на прыжок.
/// <see cref="Engage"/> = <see langword="false"/> во время зарядки отменяет её без расхода топлива;
/// во время каскадного транзита отмена невозможна (3 быстрые стадии по 0.2 с).
/// </para>
/// </remarks>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
/// <param name="Engage"><see langword="true"/> — запустить зарядку, <see langword="false"/> — отменить зарядку.</param>
public sealed record SetCascadeDriveCommand(int PlayerId, long Sequence, bool Engage) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.SetCascadeDrive;
}
