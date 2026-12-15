using System;
using System.Collections.Generic;
using DarkSpace.Core.Minigames;

namespace DarkSpace.Core.Arcade;

/// <summary>Публичное представление места за сетевым аркадным столом.</summary>
public sealed class ArcadeSeatView
{
    /// <summary>Индекс места (0..<see cref="ArcadeTableRules.MaxSeats"/>−1).</summary>
    public int SeatIndex { get; init; }

    /// <summary>PlayerId игрока комнаты (1 — хост, 2..4 — клиенты).</summary>
    public int PlayerId { get; init; }

    /// <summary>Отображаемое имя.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Занимает ли место хост комнаты.</summary>
    public bool IsHost { get; init; }

    /// <summary>Готовность в лобби стола.</summary>
    public bool Ready { get; init; }

    /// <summary>Связан ли игрок с комнатой (вышедший во время матча остаётся с флагом <c>false</c> до конца матча).</summary>
    public bool Connected { get; init; }

    /// <summary>Проголосовал ли игрок за реванш.</summary>
    public bool RematchVote { get; init; }

    /// <summary>Текущий счёт/банк игрока (очки змейки, сумма дартса или фишки 21).</summary>
    public int Score { get; init; }
}

/// <summary>Наблюдатель за столом (не занимает место и не управляет игрой).</summary>
public sealed class ArcadeObserverView
{
    /// <summary>PlayerId наблюдателя.</summary>
    public int PlayerId { get; init; }

    /// <summary>Имя наблюдателя.</summary>
    public string Name { get; init; } = string.Empty;
}

/// <summary>Клетка поля «Змейки» в сетевом состоянии.</summary>
public sealed class ArcadeGridPointView
{
    /// <summary>Столбец.</summary>
    public int X { get; init; }

    /// <summary>Строка.</summary>
    public int Y { get; init; }
}

/// <summary>Состояние змейки одного игрока в сетевом матче.</summary>
public sealed class ArcadeSnakeSeatView
{
    /// <summary>Индекс места.</summary>
    public int SeatIndex { get; init; }

    /// <summary>PlayerId игрока.</summary>
    public int PlayerId { get; init; }

    /// <summary>Очки.</summary>
    public int Score { get; init; }

    /// <summary>Съедено яблок.</summary>
    public int FoodEaten { get; init; }

    /// <summary>Статус <see cref="SnakeStatus"/> (0 — идёт, 1 — пауза, 2 — конец).</summary>
    public int Status { get; init; }

    /// <summary>Направление <see cref="SnakeDirection"/> (0 — вверх, 1 — вправо, 2 — вниз, 3 — влево).</summary>
    public int Direction { get; init; }

    /// <summary>Есть ли на поле яблоко.</summary>
    public bool HasFood { get; init; }

    /// <summary>Позиция яблока.</summary>
    public ArcadeGridPointView Food { get; init; } = new();

    /// <summary>Сегменты змейки: 0 — голова, последний — хвост.</summary>
    public List<ArcadeGridPointView> Body { get; init; } = new();

    /// <summary>Текущий интервал шага, миллисекунды.</summary>
    public int TickIntervalMs { get; init; }
}

/// <summary>Состояние одного игрока в сетевом «Дартсе колобка».</summary>
public sealed class ArcadeDartsSeatView
{
    /// <summary>Индекс места.</summary>
    public int SeatIndex { get; init; }

    /// <summary>PlayerId игрока.</summary>
    public int PlayerId { get; init; }

    /// <summary>Сумма очков за все броски матча.</summary>
    public int TotalScore { get; init; }

    /// <summary>Сумма текущего хода (или последнего завершённого хода).</summary>
    public int TurnScore { get; init; }

    /// <summary>Сколько дротиков брошено в текущем ходе (0..3).</summary>
    public int DartsInTurn { get; init; }

    /// <summary>Сколько ходов завершено.</summary>
    public int TurnsCompleted { get; init; }

    /// <summary>Лучший завершённый ход.</summary>
    public int BestTurnScore { get; init; }
}

/// <summary>Последний бросок дротика в сетевом матче.</summary>
public sealed class ArcadeDartsThrowView
{
    /// <summary>PlayerId бросившего.</summary>
    public int PlayerId { get; init; }

    /// <summary>Очки за бросок.</summary>
    public int Points { get; init; }

    /// <summary>Сектор (1..20, 25 — булл, 0 — промах).</summary>
    public int Sector { get; init; }

    /// <summary>Зона <see cref="DartRing"/> (0..5).</summary>
    public int Ring { get; init; }

    /// <summary>Фактический угол с разбросом, градусы.</summary>
    public double LandedAngleDegrees { get; init; }

    /// <summary>Фактический радиус в долях внешнего радиуса мишени.</summary>
    public double LandedRadius { get; init; }

    /// <summary>Сумма хода после броска.</summary>
    public int TurnScore { get; init; }

    /// <summary>Номер дротика в ходе (1..3).</summary>
    public int DartInTurn { get; init; }

    /// <summary>Завершил ли бросок ход.</summary>
    public bool TurnCompleted { get; init; }
}

/// <summary>Карта в сетевом состоянии «Очка 21».</summary>
public sealed class ArcadeCardView
{
    /// <summary>Масть (<see cref="CardSuit"/>, 0..3).</summary>
    public int Suit { get; init; }

    /// <summary>Достоинство 1..13 (1 — туз, 11 — валет, 12 — дама, 13 — король).</summary>
    public int Rank { get; init; }
}

/// <summary>Состояние руки/банка одного игрока в сетевом «Очке 21».</summary>
public sealed class ArcadeCardsSeatView
{
    /// <summary>Индекс места.</summary>
    public int SeatIndex { get; init; }

    /// <summary>PlayerId игрока.</summary>
    public int PlayerId { get; init; }

    /// <summary>Банк сессионных фишек.</summary>
    public int Chips { get; init; }

    /// <summary>Ставка текущего/следующего раунда.</summary>
    public int Bet { get; init; }

    /// <summary>Фаза раунда <see cref="TwentyOnePhase"/> (0 — ход игрока, 1 — раунд завершён).</summary>
    public int Phase { get; init; }

    /// <summary>Исход раунда <see cref="TwentyOneOutcome"/> (0 — идёт).</summary>
    public int Outcome { get; init; }

    /// <summary>Скрыта ли вторая карта дилера (в состоянии её нет, чтобы не раскрывать заранее).</summary>
    public bool DealerHoleHidden { get; init; }

    /// <summary>Сумма очков игрока.</summary>
    public int PlayerTotal { get; init; }

    /// <summary>Видимая сумма дилера.</summary>
    public int DealerVisibleTotal { get; init; }

    /// <summary>Сколько раундов завершено.</summary>
    public int RoundsPlayed { get; init; }

    /// <summary>Банк меньше минимальной ставки после раунда.</summary>
    public bool IsBankrupt { get; init; }

    /// <summary>Карты игрока.</summary>
    public List<ArcadeCardView> PlayerCards { get; init; } = new();

    /// <summary>Видимые карты дилера (при скрытой карте — только открытая).</summary>
    public List<ArcadeCardView> DealerCards { get; init; } = new();
}

/// <summary>
/// Полное хост-авторитетное состояние аркадного стола для UI (передаётся в <c>arcade_state</c>).
/// </summary>
public sealed class ArcadeTableView
{
    /// <summary>Идентификатор стола.</summary>
    public string TableId { get; init; } = string.Empty;

    /// <summary>Вид игры (<c>snake</c>/<c>darts</c>/<c>cards</c>).</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Фаза стола <see cref="ArcadeTablePhase"/> (0..3).</summary>
    public int Phase { get; init; }

    /// <summary>Монотонная ревизия состояния (клиент отбрасывает устаревшие).</summary>
    public int Revision { get; init; }

    /// <summary>Номер матча за столом (0 — первый, растёт после реванша).</summary>
    public int MatchIndex { get; init; }

    /// <summary>Детерминированный сид матча.</summary>
    public ulong MatchSeed { get; init; }

    /// <summary>Максимум мест за столом (2..4).</summary>
    public int MaxSeats { get; init; }

    /// <summary>PlayerId игрока, чей сейчас ход (0 — нет активного хода).</summary>
    public int ActivePlayerId { get; init; }

    /// <summary>Открыто ли окно ставок «Очка 21».</summary>
    public bool BettingOpen { get; init; }

    /// <summary>Текущий раунд (0-based).</summary>
    public int RoundIndex { get; init; }

    /// <summary>Всего раундов в матче (0 — не раундовая игра).</summary>
    public int RoundCount { get; init; }

    /// <summary>Остаток таймера хода/матча/ставок, миллисекунды (0 — нет таймера).</summary>
    public int TimerMs { get; init; }

    /// <summary>Занятые места (по возрастанию <see cref="ArcadeSeatView.SeatIndex"/>).</summary>
    public List<ArcadeSeatView> Seats { get; init; } = new();

    /// <summary>Наблюдатели.</summary>
    public List<ArcadeObserverView> Observers { get; init; } = new();

    /// <summary>PlayerId победителей завершённого матча (несколько — ничья).</summary>
    public List<int> WinnerPlayerIds { get; init; } = new();

    /// <summary>Состояния змеек (только для «Змейки»).</summary>
    public List<ArcadeSnakeSeatView> Snake { get; init; } = new();

    /// <summary>Состояния игроков «Дартса» (только для «Дартса»).</summary>
    public List<ArcadeDartsSeatView> Darts { get; init; } = new();

    /// <summary>Последний бросок «Дартса» (если был).</summary>
    public ArcadeDartsThrowView? LastDart { get; init; }

    /// <summary>Состояния рук «Очка 21» (только для «Очка 21»).</summary>
    public List<ArcadeCardsSeatView> Cards { get; init; } = new();
}

/// <summary>Строка итоговой таблицы результата матча.</summary>
public sealed class ArcadeResultScoreView
{
    /// <summary>PlayerId игрока.</summary>
    public int PlayerId { get; init; }

    /// <summary>Имя игрока.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Итоговый счёт/банк.</summary>
    public int Score { get; init; }
}

/// <summary>Итог завершённого матча (передаётся в <c>arcade_result</c>).</summary>
public sealed class ArcadeResultView
{
    /// <summary>Идентификатор стола.</summary>
    public string TableId { get; init; } = string.Empty;

    /// <summary>Вид игры (<c>snake</c>/<c>darts</c>/<c>cards</c>).</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Номер завершённого матча.</summary>
    public int MatchIndex { get; init; }

    /// <summary>Ревизия состояния, к которой относится результат.</summary>
    public int Revision { get; init; }

    /// <summary>PlayerId победителей (несколько — ничья).</summary>
    public List<int> WinnerPlayerIds { get; init; } = new();

    /// <summary>Итоговые счета всех участников матча.</summary>
    public List<ArcadeResultScoreView> Scores { get; init; } = new();
}

/// <summary>Проверка корректности представлений сетевых аркадных столов (защита от битых/чужих данных).</summary>
public static class ArcadeViewValidator
{
    /// <summary>Проверяет состояние стола на структурную корректность и лимиты.</summary>
    /// <param name="view">Состояние из сети.</param>
    /// <returns><see langword="true"/>, если состояние можно безопасно показывать.</returns>
    public static bool IsValid(ArcadeTableView? view)
    {
        if (view is null)
        {
            return false;
        }

        if (!ArcadeTableRules.IsValidTableId(view.TableId)
            || !ArcadeTableRules.TryParseKind(view.Kind, out _)
            || view.Phase is < (int)ArcadeTablePhase.Waiting or > (int)ArcadeTablePhase.Closed
            || view.Revision < 0
            || view.MatchIndex < 0
            || view.MaxSeats is < ArcadeTableRules.MinSeats or > ArcadeTableRules.MaxSeats
            || view.RoundIndex < 0
            || view.RoundCount < 0
            || view.TimerMs < 0)
        {
            return false;
        }

        if (view.Seats is null || view.Observers is null || view.WinnerPlayerIds is null
            || view.Snake is null || view.Darts is null || view.Cards is null)
        {
            return false;
        }

        if (view.Seats.Count > view.MaxSeats || view.Observers.Count > ArcadeTableRules.MaxObservers
            || view.WinnerPlayerIds.Count > view.MaxSeats
            || view.Snake.Count > view.MaxSeats || view.Darts.Count > view.MaxSeats || view.Cards.Count > view.MaxSeats)
        {
            return false;
        }

        var seatIndices = new HashSet<int>();
        var playerIds = new HashSet<int>();
        foreach (ArcadeSeatView seat in view.Seats)
        {
            if (seat is null
                || seat.SeatIndex < 0 || seat.SeatIndex >= view.MaxSeats
                || seat.PlayerId <= 0
                || seat.Score < 0
                || seat.Name is null)
            {
                return false;
            }

            if (!seatIndices.Add(seat.SeatIndex) || !playerIds.Add(seat.PlayerId))
            {
                return false;
            }
        }

        foreach (ArcadeObserverView observer in view.Observers)
        {
            if (observer is null || observer.PlayerId <= 0 || observer.Name is null || !playerIds.Add(observer.PlayerId))
            {
                return false;
            }
        }

        foreach (int winnerId in view.WinnerPlayerIds)
        {
            if (winnerId <= 0 || !playerIds.Contains(winnerId))
            {
                return false;
            }
        }

        foreach (ArcadeSnakeSeatView snake in view.Snake)
        {
            if (snake is null || snake.PlayerId <= 0 || snake.Score < 0 || snake.FoodEaten < 0
                || snake.Status is < 0 or > 2 || snake.Direction is < 0 or > 3
                || snake.Body is null || snake.Body.Count > SnakeRules.DefaultWidth * SnakeRules.DefaultHeight
                || snake.Food is null || snake.TickIntervalMs < SnakeRules.MinTickIntervalMs)
            {
                return false;
            }

            if (!IsValidGridPoint(snake.Food, SnakeRules.DefaultWidth, SnakeRules.DefaultHeight))
            {
                return false;
            }

            foreach (ArcadeGridPointView point in snake.Body)
            {
                if (point is null || !IsValidGridPoint(point, SnakeRules.DefaultWidth, SnakeRules.DefaultHeight))
                {
                    return false;
                }
            }
        }

        foreach (ArcadeDartsSeatView darts in view.Darts)
        {
            if (darts is null || darts.PlayerId <= 0 || darts.TotalScore < 0 || darts.TurnScore < 0
                || darts.DartsInTurn is < 0 or > DartsRules.DartsPerTurn
                || darts.TurnsCompleted < 0 || darts.BestTurnScore < 0)
            {
                return false;
            }
        }

        if (view.LastDart is { } last)
        {
            if (last.PlayerId <= 0 || last.Points < 0 || last.TurnScore < 0
                || last.DartInTurn is < 1 or > DartsRules.DartsPerTurn
                || !double.IsFinite(last.LandedAngleDegrees) || !double.IsFinite(last.LandedRadius)
                || last.LandedRadius < 0.0 || last.LandedRadius > 10.0)
            {
                return false;
            }
        }

        foreach (ArcadeCardsSeatView cards in view.Cards)
        {
            if (cards is null || cards.PlayerId <= 0 || cards.Chips < 0 || cards.Bet < 0
                || cards.Phase is not (0 or 1)
                || cards.Outcome is < 0 or > (int)TwentyOneOutcome.Push
                || cards.PlayerTotal < 0 || cards.DealerVisibleTotal < 0 || cards.RoundsPlayed < 0
                || cards.PlayerCards is null || cards.DealerCards is null
                || cards.PlayerCards.Count > 16 || cards.DealerCards.Count > 16)
            {
                return false;
            }

            foreach (ArcadeCardView card in cards.PlayerCards)
            {
                if (!IsValidCard(card))
                {
                    return false;
                }
            }

            foreach (ArcadeCardView card in cards.DealerCards)
            {
                if (!IsValidCard(card))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Проверяет итоговый результат матча.</summary>
    /// <param name="result">Результат из сети.</param>
    /// <returns><see langword="true"/>, если данные корректны.</returns>
    public static bool IsValid(ArcadeResultView? result)
    {
        if (result is null)
        {
            return false;
        }

        if (!ArcadeTableRules.IsValidTableId(result.TableId)
            || !ArcadeTableRules.TryParseKind(result.Kind, out _)
            || result.MatchIndex < 0
            || result.Revision < 0
            || result.WinnerPlayerIds is null || result.Scores is null
            || result.WinnerPlayerIds.Count > ArcadeTableRules.MaxSeats
            || result.Scores.Count > ArcadeTableRules.MaxSeats)
        {
            return false;
        }

        foreach (ArcadeResultScoreView score in result.Scores)
        {
            if (score is null || score.PlayerId <= 0 || score.Score < 0 || score.Name is null)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsValidGridPoint(ArcadeGridPointView point, int width, int height)
        => point.X >= 0 && point.X < width && point.Y >= 0 && point.Y < height;

    private static bool IsValidCard(ArcadeCardView? card)
        => card is not null && card.Suit is >= 0 and <= 3 && card.Rank is >= 1 and <= 13;
}
