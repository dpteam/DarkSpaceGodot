namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда досрочно прервать активную смену (выход в меню/отказ от рейса): статус
/// <c>RunStatus.Abandoned</c>, активный контракт расторгается, «Полётный лист» доступен.
/// </summary>
/// <param name="PlayerId">Идентификатор игрока-отправителя.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
public sealed record AbandonRunCommand(int PlayerId, long Sequence) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.AbandonRun;
}
