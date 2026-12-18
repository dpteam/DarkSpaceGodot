using DarkSpace.Core.Computers;
using DarkSpace.Core.Simulation;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Ввод в телетерминал «Архитектор-16»: трансляция необработанных клавиш в <see cref="ComputerKeyCommand"/>.
/// </summary>
/// <remarks>
/// Вид не хранит текст команды: буфер ввода, эхо, история и страницы живут в детерминированном ядре.
/// Локальный флаг <c>_computerTyping</c> лишь решает, перехватывать ли печатные клавиши, чтобы они
/// не срабатывали как горячие клавиши панели (1-4, R, S, Enter).
/// </remarks>
public partial class SystemFlightView
{
    private bool _computerTyping;

    /// <summary>Обрабатывает клавиши терминала до проверки модальных окон.</summary>
    /// <param name="event">Событие ввода Godot.</param>
    /// <returns><c>true</c>, если событие обработано и помечено как принятое.</returns>
    private bool HandleComputerRawInput(InputEvent @event)
    {
        if (!_computerOpen || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return false;
        }

        if (key.PhysicalKeycode == Key.Pageup)
        {
            return SendComputerKey(Archi16Keys.PageUp);
        }

        if (key.PhysicalKeycode == Key.Pagedown)
        {
            return SendComputerKey(Archi16Keys.PageDown);
        }

        if (_computerTyping)
        {
            if (key.PhysicalKeycode == Key.Escape)
            {
                // Проброс Escape очищает строку в ядре; фокус снимет HandleComputerCommands.
                return SendComputerKey(Archi16Keys.Escape);
            }

            if (key.PhysicalKeycode is Key.Enter or Key.KpEnter)
            {
                return SendComputerKey(Archi16Keys.Enter);
            }

            if (key.PhysicalKeycode == Key.Backspace)
            {
                return SendComputerKey(Archi16Keys.Backspace);
            }

            if (key.PhysicalKeycode == Key.Up)
            {
                return SendComputerKey(Archi16Keys.HistoryPrevious);
            }

            if (key.PhysicalKeycode == Key.Down)
            {
                return SendComputerKey(Archi16Keys.HistoryNext);
            }

            if (key.CtrlPressed || key.AltPressed || key.MetaPressed)
            {
                return false;
            }

            uint symbol = (uint)key.Unicode;
            return symbol is >= 32 and <= 126 && SendComputerKey((int)symbol);
        }

        if (key.PhysicalKeycode == Key.T)
        {
            _computerTyping = true;
            GetViewport().SetInputAsHandled();
            return true;
        }

        if (key.PhysicalKeycode == Key.H)
        {
            return SendComputerKey(Archi16Keys.Help);
        }

        if (key.PhysicalKeycode == Key.B)
        {
            return SendComputerKey(Archi16Keys.Boot);
        }

        return false;
    }

    private bool SendComputerKey(int key)
    {
        SendCommand(new ComputerKeyCommand(1, _commandSequence++, key));
        GetViewport().SetInputAsHandled();
        return true;
    }
}