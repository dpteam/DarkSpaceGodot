using System.Collections.Generic;

namespace DarkSpace.Core.Arcade;

/// <summary>Общий контракт детерминированного матча сетевого аркадного стола.</summary>
internal interface IArcadeMatch
{
    /// <summary>Матч завершён.</summary>
    bool IsFinished { get; }

    /// <summary>PlayerId игрока, чей сейчас ход (0 — нет активного хода).</summary>
    int ActivePlayerId { get; }

    /// <summary>Открыто ли окно ставок.</summary>
    bool BettingOpen { get; }

    /// <summary>Текущий раунд (0-based).</summary>
    int RoundIndex { get; }

    /// <summary>Всего раундов.</summary>
    int RoundCount { get; }

    /// <summary>Остаток таймера, миллисекунды.</summary>
    int TimerMs { get; }

    /// <summary>Пытается применить ввод игрока; при отказе возвращает <see langword="false"/> и код ошибки.</summary>
    /// <param name="playerId">PlayerId игрока.</param>
    /// <param name="action">Действие.</param>
    /// <param name="value">Первый числовой аргумент (угол дротика и т. п.).</param>
    /// <param name="value2">Второй числовой аргумент (сила дротика и т. п.).</param>
    /// <param name="error">Код ошибки.</param>
    /// <returns><see langword="true"/>, если ввод принят.</returns>
    bool TryInput(int playerId, ArcadeInputAction action, double value, double value2, out string error);

    /// <summary>Продвигает матч на указанное целое время; возвращает <see langword="true"/>, если состояние изменилось.</summary>
    /// <param name="elapsedMs">Прошедшее время, миллисекунды.</param>
    /// <returns><see langword="true"/>, если были шаги/броски/переходы.</returns>
    bool Advance(int elapsedMs);

    /// <summary>Помечает игрока отключившимся; возвращает <see langword="true"/>, если запись изменилась.</summary>
    /// <param name="playerId">PlayerId игрока.</param>
    /// <returns><see langword="true"/>, если игрок был активен.</returns>
    bool MarkDisconnected(int playerId);

    /// <summary>Возвращает PlayerId победителей (несколько — ничья).</summary>
    /// <returns>Массив PlayerId.</returns>
    int[] GetWinners();

    /// <summary>Строит строки итоговой таблицы с именами игроков.</summary>
    /// <param name="tableSeats">Места стола (источник имён).</param>
    /// <returns>Строки результата.</returns>
    List<ArcadeResultScoreView> BuildResultScores(IReadOnlyList<ArcadeSeat> tableSeats);
}
