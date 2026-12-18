namespace DarkSpace.Core.Simulation;

/// <summary>Команда ввода клавиши в телетерминал бортового ПК «Архитектор-16».</summary>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
/// <param name="Key">Печатный ASCII (32..126) или служебный код из <c>Archi16Keys</c>.</param>
/// <remarks>
/// UI не хранит состояние терминала: он отправляет нажатия, а строку ввода, эхо, историю
/// и страницы ведёт детерминированное ядро. Поэтому набор команды воспроизводится в реплее.
/// </remarks>
public sealed record ComputerKeyCommand(int PlayerId, long Sequence, int Key) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.ComputerKey;
}