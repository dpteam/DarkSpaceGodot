using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Minigames;

/// <summary>Идентификатор мини-игры аркадного автомата.</summary>
public enum ArcadeGameKind
{
    /// <summary>«Змейка на Archi-16».</summary>
    Snake = 0,

    /// <summary>«Дартс колобка».</summary>
    Darts = 1,

    /// <summary>«Очко 21».</summary>
    Cards = 2,
}

/// <summary>Детерминированные сиды для мини-игр.</summary>
public static class ArcadeSeeds
{
    /// <summary>Корневой сид сессии по умолчанию (фиксированный, чтобы партии воспроизводились).</summary>
    public const ulong DefaultRootSeed = 0xA4CADE16D57A9E01UL;

    private const string SnakeTag = "arcade-snake";
    private const string DartsTag = "arcade-darts";
    private const string CardsTag = "arcade-cards";

    /// <summary>
    /// Выводит сид партии из корневого сида сессии, вида игры и номера партии.
    /// Одинаковые аргументы всегда дают одинаковый сид; разные виды/номера — разные сиды.
    /// </summary>
    /// <param name="rootSeed">Корневой сид сессии.</param>
    /// <param name="kind">Вид игры.</param>
    /// <param name="roundIndex">Номер партии/серии этого вида (0, 1, 2, …).</param>
    /// <returns>Детерминированный сид партии.</returns>
    public static ulong ForGame(ulong rootSeed, ArcadeGameKind kind, int roundIndex)
    {
        string tag = kind switch
        {
            ArcadeGameKind.Snake => SnakeTag,
            ArcadeGameKind.Darts => DartsTag,
            ArcadeGameKind.Cards => CardsTag,
            _ => "arcade-unknown",
        };
        return SeedHelper.Combine(rootSeed, tag, unchecked((ulong)Math.Max(0, roundIndex)));
    }
}

/// <summary>
/// Сессионный счёт аркадного автомата: лучшие результаты трёх игр за один запуск панели
/// и детерминированные сиды партий. Ничего не сохраняет на диск, не меняет «Смену»,
/// кредиты мира или снимок — живёт только в памяти UI-сессии.
/// </summary>
public sealed class ArcadeSession
{
    private readonly int[] _roundCounters = new int[3];

    /// <summary>Создаёт новую сессию с указанным корневым сидом.</summary>
    /// <param name="rootSeed">Корневой сид сессии (по умолчанию <see cref="ArcadeSeeds.DefaultRootSeed"/>).</param>
    public ArcadeSession(ulong rootSeed = ArcadeSeeds.DefaultRootSeed)
    {
        RootSeed = rootSeed;
    }

    /// <summary>Корневой сид сессии.</summary>
    public ulong RootSeed { get; private set; }

    /// <summary>Лучший счёт «Змейки» за сессию.</summary>
    public int SnakeBestScore { get; private set; }

    /// <summary>Лучшая сумма хода (3 дротика) в «Дартсе» за сессию.</summary>
    public int DartsBestTurn { get; private set; }

    /// <summary>Лучший банк сессионных фишек в «Очко 21» за сессию.</summary>
    public int CardsBestChips { get; private set; }

    /// <summary>Сколько сидов уже выдано для указанного вида игры.</summary>
    /// <param name="kind">Вид игры.</param>
    /// <returns>Число выданных сидов.</returns>
    public int RoundsStarted(ArcadeGameKind kind) => _roundCounters[(int)kind];

    /// <summary>Выдаёт следующий детерминированный сид партии для указанного вида игры.</summary>
    /// <param name="kind">Вид игры.</param>
    /// <returns>Сид новой партии.</returns>
    public ulong NextSeed(ArcadeGameKind kind)
    {
        int index = (int)kind;
        if (index < 0 || index >= _roundCounters.Length)
        {
            index = 0;
        }

        int round = _roundCounters[index]++;
        return ArcadeSeeds.ForGame(RootSeed, (ArcadeGameKind)index, round);
    }

    /// <summary>Обновляет лучший счёт «Змейки», если значение больше текущего рекорда.</summary>
    /// <param name="score">Текущий счёт партии.</param>
    public void RecordSnakeScore(int score)
    {
        if (score > SnakeBestScore)
        {
            SnakeBestScore = score;
        }
    }

    /// <summary>Обновляет лучший ход «Дартса», если значение больше текущего рекорда.</summary>
    /// <param name="turnScore">Сумма завершённого хода из трёх дротиков.</param>
    public void RecordDartsTurn(int turnScore)
    {
        if (turnScore > DartsBestTurn)
        {
            DartsBestTurn = turnScore;
        }
    }

    /// <summary>Обновляет лучший банк «Очко 21», если значение больше текущего рекорда.</summary>
    /// <param name="chips">Текущий банк сессионных фишек.</param>
    public void RecordCardsChips(int chips)
    {
        if (chips > CardsBestChips)
        {
            CardsBestChips = chips;
        }
    }

    /// <summary>Сбрасывает рекорды и счётчики сидов; при необходимости меняет корневой сид.</summary>
    /// <param name="newRootSeed">Новый корневой сид; <see langword="null"/> — оставить прежний.</param>
    public void Reset(ulong? newRootSeed = null)
    {
        if (newRootSeed.HasValue)
        {
            RootSeed = newRootSeed.Value;
        }

        SnakeBestScore = 0;
        DartsBestTurn = 0;
        CardsBestChips = 0;
        Array.Clear(_roundCounters, 0, _roundCounters.Length);
    }
}
