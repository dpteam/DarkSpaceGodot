using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.UI.Net;

namespace DarkSpace.Gameplay.Ship;

// Текстовый чат полёта: настройка локального контекста («Вестник»/Галнет/бортовой ИИ) и
// обновление контекста чата по снимку (модельное время сводок, стыковка/отстыковка).
// Вся логика чата живёт в Core/Chat и CrewOverlay; здесь только минимальные хуки.
public partial class SystemFlightView
{
    /// <summary>
    /// Настраивает локальный чат после создания <c>CrewOverlay</c>: сид мира, имя пилота и
    /// приветствие «Вестника» в одиночном рейсе. В сети чат работает через <see cref="NetSession"/>.
    /// </summary>
    private void SetupFlightChatContext()
    {
        if (_crewOverlay is null)
        {
            return;
        }

        bool single = _netMode == NetSessionMode.Off;
        ulong seed = _worldSeed != 0UL ? _worldSeed : GameContext.GetOrCreate().WorldSeed;
        string name = single ? "Пилот" : _netSession?.LocalName ?? "Пилот";
        _crewOverlay.ConfigureLocalChat(seed, name, single);
    }

    /// <summary>
    /// Обновляет контекст чата по текущему снимку: модельное время для сводок «Вестника» и
    /// системные сообщения о стыковке/отстыковке. Вызывается раз в кадр из <c>_Process</c>.
    /// </summary>
    /// <param name="snapshot">Текущий снимок мира (может быть <see langword="null"/> до синхронизации).</param>
    private void UpdateFlightChat(SimulationSnapshot? snapshot)
    {
        if (_crewOverlay is null)
        {
            return;
        }

        if (_crewOverlay.ChatOpen && (_summaryOpen || _dockedHubOpen || _pauseOpen || _photoOpen || _leaving))
        {
            // Смена закрылась/открылась пауза или доковый хаб: не оставляем ввод чата поверх модалки.
            _crewOverlay.CloseChat();
        }

        double simTime = snapshot?.SimTime ?? 0.0;
        bool docked = snapshot?.DockedStation ?? false;
        _crewOverlay.UpdateFlightChat(simTime, docked);
    }
}
