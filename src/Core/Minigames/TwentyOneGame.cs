using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Minigames;

/// <summary>Масть игральной карты.</summary>
public enum CardSuit
{
    /// <summary>Пики.</summary>
    Spades = 0,

    /// <summary>Червы.</summary>
    Hearts = 1,

    /// <summary>Бубны.</summary>
    Diamonds = 2,

    /// <summary>Трефы.</summary>
    Clubs = 3,
}

/// <summary>Фаза раунда «Очко 21».</summary>
public enum TwentyOnePhase
{
    /// <summary>Ход игрока: можно взять карту или остановиться.</summary>
    PlayerTurn = 0,

    /// <summary>Раунд завершён: дилер доиграл (или перебор/блекджек), ставка рассчитана.</summary>
    RoundOver = 1,
}

/// <summary>Исход раунда «Очко 21».</summary>
public enum TwentyOneOutcome
{
    /// <summary>Раунд ещё идёт.</summary>
    None = 0,

    /// <summary>Игрок победил по очкам.</summary>
    PlayerWin = 1,

    /// <summary>Натуральный блекджек игрока (21 с двух карт), выплата 3:2.</summary>
    PlayerBlackjack = 2,

    /// <summary>Дилер перебрал (&gt; 21) — победа игрока.</summary>
    DealerBust = 3,

    /// <summary>Дилер победил по очкам (или натуральный блекджек дилера).</summary>
    DealerWin = 4,

    /// <summary>Игрок перебрал (&gt; 21).</summary>
    PlayerBust = 5,

    /// <summary>Ничья — ставка возвращается.</summary>
    Push = 6,
}

/// <summary>Игральная карта: масть и достоинство 1..13 (1 — туз, 11 — валет, 12 — дама, 13 — король).</summary>
/// <param name="Suit">Масть.</param>
/// <param name="Rank">Достоинство 1..13.</param>
public readonly record struct PlayingCard(CardSuit Suit, int Rank);

/// <summary>
/// Правила «Очко 21» (блэкджек): стоимость карт, подсчёт суммы с тузами, выплаты, колода.
/// Чистые функции без зависимости от Godot и без форматирования по культуре.
/// </summary>
public static class TwentyOneRules
{
    /// <summary>Стартовый банк сессионных «фишек Аркады».</summary>
    public const int StartingChips = 100;

    /// <summary>Ставка по умолчанию.</summary>
    public const int DefaultBet = 10;

    /// <summary>Шаг изменения ставки.</summary>
    public const int BetStep = 10;

    /// <summary>Минимальная ставка.</summary>
    public const int MinBet = 10;

    /// <summary>Максимальная ставка.</summary>
    public const int MaxBet = 50;

    /// <summary>Целевое число очков (очко).</summary>
    public const int Blackjack = 21;

    /// <summary>С какой суммы дилер останавливается (стоит на любой 17, включая мягкую).</summary>
    public const int DealerStandTotal = 17;

    /// <summary>Количество достоинств в масти.</summary>
    public const int RanksPerSuit = 13;

    /// <summary>Количество мастей.</summary>
    public const int SuitCount = 4;

    /// <summary>Размер полной колоды (52 карты).</summary>
    public const int DeckSize = 52;

    /// <summary>Минимум карт в колоде перед раздачей, иначе колода пересобирается (детерминированно).</summary>
    public const int MinCardsBeforeDeal = 12;

    /// <summary>Стоимость карты: туз 11 (в сумме может стать 1), фигуры 10, остальные по номиналу.</summary>
    /// <param name="rank">Достоинство 1..13.</param>
    /// <returns>Стоимость карты.</returns>
    public static int CardValue(int rank)
    {
        if (rank <= 1)
        {
            return 11;
        }

        return rank >= 10 ? 10 : rank;
    }

    /// <summary>Сумма очков руки: тузы считаются за 11, пока сумма не превышает 21, иначе за 1.</summary>
    /// <param name="cards">Карты руки.</param>
    /// <returns>Лучшая сумма (может быть больше 21 при переборе).</returns>
    public static int Total(IReadOnlyList<PlayingCard> cards)
    {
        int total = 0;
        int aces = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            int rank = cards[i].Rank;
            if (rank == 1)
            {
                aces++;
                total += 1;
            }
            else
            {
                total += CardValue(rank);
            }
        }

        // Только один туз может считаться за 11: 11 + 11 уже даёт 22 > 21.
        if (aces > 0 && total + 10 <= Blackjack)
        {
            total += 10;
        }

        return total;
    }

    /// <summary>Натуральный блекджек: ровно две карты и сумма 21.</summary>
    /// <param name="cards">Карты руки.</param>
    /// <returns><see langword="true"/> для блекджека.</returns>
    public static bool IsBlackjack(IReadOnlyList<PlayingCard> cards)
        => cards.Count == 2 && Total(cards) == Blackjack;

    /// <summary>Выплата игроку с учётом того, что ставка уже списана в банк при раздаче.</summary>
    /// <param name="outcome">Исход раунда.</param>
    /// <param name="bet">Ставка раунда.</param>
    /// <returns>Сумма, возвращаемая игроку (0 — проигрыш ставки, bet — возврат, bet×2 — выигрыш 1:1, bet×2.5 — блекджек).</returns>
    public static int SettlementPayout(TwentyOneOutcome outcome, int bet)
    {
        if (bet <= 0)
        {
            return 0;
        }

        return outcome switch
        {
            TwentyOneOutcome.PlayerBlackjack => bet + ((bet * 3) / 2),
            TwentyOneOutcome.PlayerWin or TwentyOneOutcome.DealerBust => bet * 2,
            TwentyOneOutcome.Push => bet,
            _ => 0,
        };
    }

    /// <summary>Символьная метка достоинства: A, 2..10, J, Q, K (инвариантная культура).</summary>
    /// <param name="rank">Достоинство 1..13.</param>
    /// <returns>Строка метки.</returns>
    public static string RankLabel(int rank) => rank switch
    {
        1 => "A",
        11 => "J",
        12 => "Q",
        13 => "K",
        _ => rank.ToString("0", CultureInfo.InvariantCulture),
    };

    /// <summary>Буквенная метка масти (S/H/D/C) для текстового представления.</summary>
    /// <param name="suit">Масть.</param>
    /// <returns>Одна из строк «S», «H», «D», «C».</returns>
    public static string SuitLetter(CardSuit suit) => suit switch
    {
        CardSuit.Spades => "S",
        CardSuit.Hearts => "H",
        CardSuit.Diamonds => "D",
        CardSuit.Clubs => "C",
        _ => "?",
    };

    /// <summary>Создаёт полную упорядоченную колоду из 52 карт (масть → достоинство).</summary>
    /// <returns>Новая колода.</returns>
    public static PlayingCard[] CreateOrderedDeck()
    {
        var deck = new PlayingCard[DeckSize];
        int index = 0;
        for (int suit = 0; suit < SuitCount; suit++)
        {
            for (int rank = 1; rank <= RanksPerSuit; rank++)
            {
                deck[index++] = new PlayingCard((CardSuit)suit, rank);
            }
        }

        return deck;
    }

    /// <summary>Создаёт и перемешивает колоду детерминированно (Фишер — Йетс через <see cref="DeterministicRandom"/>).</summary>
    /// <param name="rng">Генератор (его состояние продвигается).</param>
    /// <returns>Перемешанная колода из 52 карт; верхняя карта — индекс 0.</returns>
    public static PlayingCard[] ShuffleDeck(DeterministicRandom rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        PlayingCard[] deck = CreateOrderedDeck();
        rng.Shuffle(deck);
        return deck;
    }
}

/// <summary>
/// Неизменяемая детерминированная карточная игра «Очко 21» против дилера «Архитектор-16»:
/// колода 52 карты перемешивается из сида, ставки — только сессионные «фишки Аркады»
/// (не кредиты и не снимок мира), ход игрока «взять/хватит», дилер добирает до 17,
/// блекджек платит 3:2, перебор проигрывает, ничья возвращает ставку.
/// </summary>
/// <remarks>
/// Ставка списывается с <see cref="Chips"/> при раздаче (банк раунда) и возвращается с выигрышем
/// в <see cref="TwentyOneOutcome"/> при завершении раунда. Все методы возвращают новое состояние;
/// одинаковый сид и одинаковая последовательность действий дают одинаковый результат.
/// </remarks>
public sealed class TwentyOneGame
{
    private const string SeedSalt = "minigames-21";

    private readonly PlayingCard[] _deck;
    private readonly PlayingCard[] _playerCards;
    private readonly PlayingCard[] _dealerCards;

    private TwentyOneGame(
        ulong seed,
        ulong rngState,
        PlayingCard[] deck,
        PlayingCard[] playerCards,
        PlayingCard[] dealerCards,
        int chips,
        int bet,
        TwentyOnePhase phase,
        TwentyOneOutcome outcome,
        int roundsPlayed,
        int wins,
        int losses,
        int pushes,
        int bestChips)
    {
        Seed = seed;
        RngState = rngState;
        _deck = deck;
        _playerCards = playerCards;
        _dealerCards = dealerCards;
        Chips = chips;
        Bet = bet;
        Phase = phase;
        Outcome = outcome;
        RoundsPlayed = roundsPlayed;
        Wins = wins;
        Losses = losses;
        Pushes = pushes;
        BestChips = bestChips;
    }

    /// <summary>Корневой сид сессии.</summary>
    public ulong Seed { get; }

    /// <summary>Текущее состояние генератора перемешивания.</summary>
    public ulong RngState { get; }

    /// <summary>Оставшиеся в колоде карты (верхняя — индекс 0).</summary>
    public IReadOnlyList<PlayingCard> Deck => _deck;

    /// <summary>Карты игрока.</summary>
    public IReadOnlyList<PlayingCard> PlayerCards => _playerCards;

    /// <summary>Карты дилера: индекс 0 — открытая, индекс 1 — закрытая (до конца хода игрока).</summary>
    public IReadOnlyList<PlayingCard> DealerCards => _dealerCards;

    /// <summary>Текущий банк сессионных фишек (ставка текущего раунда уже списана в банк раунда).</summary>
    public int Chips { get; }

    /// <summary>Текущая ставка раунда.</summary>
    public int Bet { get; }

    /// <summary>Фаза раунда.</summary>
    public TwentyOnePhase Phase { get; }

    /// <summary>Исход завершённого раунда (или <see cref="TwentyOneOutcome.None"/>).</summary>
    public TwentyOneOutcome Outcome { get; }

    /// <summary>Сколько раундов завершено.</summary>
    public int RoundsPlayed { get; }

    /// <summary>Сколько раундов выиграно (включая блекджек и перебор дилера).</summary>
    public int Wins { get; }

    /// <summary>Сколько раундов проиграно (включая перебор игрока).</summary>
    public int Losses { get; }

    /// <summary>Сколько раундов сыграно вничью.</summary>
    public int Pushes { get; }

    /// <summary>Лучший банк за сессию.</summary>
    public int BestChips { get; }

    /// <summary>Сумма очков игрока.</summary>
    public int PlayerTotal => TwentyOneRules.Total(_playerCards);

    /// <summary>Сумма очков дилера (с учётом всех карт; до конца хода игрока вторая карта скрыта).</summary>
    public int DealerTotal => TwentyOneRules.Total(_dealerCards);

    /// <summary>Видимая игроку сумма дилера: во время хода игрока учитывается только открытая карта.</summary>
    public int DealerVisibleTotal
        => Phase == TwentyOnePhase.PlayerTurn
            ? (_dealerCards.Length > 0 ? TwentyOneRules.CardValue(_dealerCards[0].Rank) : 0)
            : DealerTotal;

    /// <summary>Закрыта ли карта дилера (идёт ход игрока).</summary>
    public bool DealerHoleHidden => Phase == TwentyOnePhase.PlayerTurn;

    /// <summary>Можно ли начать следующий раунд (раунд завершён и фишек хватает на минимальную ставку).</summary>
    public bool CanNextRound => Phase == TwentyOnePhase.RoundOver && Chips >= TwentyOneRules.MinBet;

    /// <summary>Банк обнулён: раунд завершён, но фишек меньше минимальной ставки.</summary>
    public bool IsBankrupt => Phase == TwentyOnePhase.RoundOver && Chips < TwentyOneRules.MinBet;

    /// <summary>
    /// Создаёт новую сессию и сразу раздаёт первый раунд. Одинаковый сид даёт одинаковую колоду,
    /// раздачу и дальнейшие карты.
    /// </summary>
    /// <param name="seed">Корневой сид.</param>
    /// <param name="startingChips">Стартовый банк сессионных фишек (≥ <see cref="TwentyOneRules.MinBet"/>).</param>
    /// <param name="bet">Начальная ставка (зажимается в [MinBet; min(MaxBet, startingChips)]).</param>
    /// <returns>Состояние после раздачи первого раунда.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Стартовый банк меньше минимальной ставки.</exception>
    public static TwentyOneGame Create(
        ulong seed,
        int startingChips = TwentyOneRules.StartingChips,
        int bet = TwentyOneRules.DefaultBet)
    {
        if (startingChips < TwentyOneRules.MinBet)
        {
            throw new ArgumentOutOfRangeException(
                nameof(startingChips),
                startingChips,
                $"Стартовый банк должен быть не меньше {TwentyOneRules.MinBet}.");
        }

        ulong rngState = SeedHelper.Combine(seed, SeedSalt);
        var rng = new DeterministicRandom(rngState);
        PlayingCard[] deck = TwentyOneRules.ShuffleDeck(rng);
        rngState = rng.State;
        int clampedBet = ClampBet(bet, startingChips);
        var game = new TwentyOneGame(
            seed,
            rngState,
            deck,
            Array.Empty<PlayingCard>(),
            Array.Empty<PlayingCard>(),
            startingChips,
            clampedBet,
            TwentyOnePhase.PlayerTurn,
            TwentyOneOutcome.None,
            roundsPlayed: 0,
            wins: 0,
            losses: 0,
            pushes: 0,
            bestChips: startingChips);
        return game.Deal();
    }

    /// <summary>
    /// Игрок берёт карту. При переборе (&gt; 21) раунд сразу завершается поражением;
    /// в остальных случаях фаза остаётся <see cref="TwentyOnePhase.PlayerTurn"/>.
    /// </summary>
    /// <returns>Новое состояние (или <see langword="this"/>, если раунд уже завершён).</returns>
    public TwentyOneGame Hit()
    {
        if (Phase != TwentyOnePhase.PlayerTurn)
        {
            return this;
        }

        ulong rngState = RngState;
        List<PlayingCard> deck = new(_deck);
        EnsureDeck(deck, ref rngState);
        PlayingCard card = deck[0];
        deck.RemoveAt(0);
        var player = new PlayingCard[_playerCards.Length + 1];
        Array.Copy(_playerCards, player, _playerCards.Length);
        player[^1] = card;
        var next = new TwentyOneGame(
            Seed,
            rngState,
            deck.ToArray(),
            player,
            _dealerCards,
            Chips,
            Bet,
            TwentyOnePhase.PlayerTurn,
            TwentyOneOutcome.None,
            RoundsPlayed,
            Wins,
            Losses,
            Pushes,
            BestChips);
        if (next.PlayerTotal > TwentyOneRules.Blackjack)
        {
            return next.Settle(TwentyOneOutcome.PlayerBust);
        }

        return next;
    }

    /// <summary>
    /// Игрок останавливается: дилер открывает карты и добирает, пока сумма меньше 17,
    /// затем раунд рассчитывается и ставка возвращается с выигрышем.
    /// </summary>
    /// <returns>Новое состояние (или <see langword="this"/>, если раунд уже завершён).</returns>
    public TwentyOneGame Stand()
    {
        if (Phase != TwentyOnePhase.PlayerTurn)
        {
            return this;
        }

        ulong rngState = RngState;
        List<PlayingCard> deck = new(_deck);
        var dealer = new List<PlayingCard>(_dealerCards);
        while (TwentyOneRules.Total(dealer) < TwentyOneRules.DealerStandTotal)
        {
            EnsureDeck(deck, ref rngState);
            dealer.Add(deck[0]);
            deck.RemoveAt(0);
        }

        int playerTotal = PlayerTotal;
        int dealerTotal = TwentyOneRules.Total(dealer);
        TwentyOneOutcome outcome;
        if (dealerTotal > TwentyOneRules.Blackjack)
        {
            outcome = TwentyOneOutcome.DealerBust;
        }
        else if (playerTotal > dealerTotal)
        {
            outcome = TwentyOneOutcome.PlayerWin;
        }
        else if (playerTotal < dealerTotal)
        {
            outcome = TwentyOneOutcome.DealerWin;
        }
        else
        {
            outcome = TwentyOneOutcome.Push;
        }

        var next = new TwentyOneGame(
            Seed,
            rngState,
            deck.ToArray(),
            _playerCards,
            dealer.ToArray(),
            Chips,
            Bet,
            TwentyOnePhase.PlayerTurn,
            TwentyOneOutcome.None,
            RoundsPlayed,
            Wins,
            Losses,
            Pushes,
            BestChips);
        return next.Settle(outcome);
    }

    /// <summary>
    /// Изменяет ставку следующего раунда. Доступно только при завершённом раунде; значение
    /// зажимается в [MinBet; min(MaxBet, Chips)]. При банкротстве — no-op.
    /// </summary>
    /// <param name="bet">Желаемая ставка.</param>
    /// <returns>Новое состояние (или <see langword="this"/>, если ставка недоступна).</returns>
    public TwentyOneGame SetBet(int bet)
    {
        if (Phase != TwentyOnePhase.RoundOver || Chips < TwentyOneRules.MinBet)
        {
            return this;
        }

        int clamped = ClampBet(bet, Chips);
        if (clamped == Bet)
        {
            return this;
        }

        return new TwentyOneGame(
            Seed,
            RngState,
            _deck,
            _playerCards,
            _dealerCards,
            Chips,
            clamped,
            Phase,
            Outcome,
            RoundsPlayed,
            Wins,
            Losses,
            Pushes,
            BestChips);
    }

    /// <summary>
    /// Начинает следующий раунд с текущей ставкой (если фишек меньше ставки, но хватает на
    /// минимальную, ставится весь остаток). При банкротстве — no-op.
    /// </summary>
    /// <returns>Новое состояние после раздачи (или <see langword="this"/>).</returns>
    public TwentyOneGame NextRound()
    {
        if (Phase != TwentyOnePhase.RoundOver || Chips < TwentyOneRules.MinBet)
        {
            return this;
        }

        int bet = Math.Min(Bet, Chips);
        if (bet < TwentyOneRules.MinBet)
        {
            return this;
        }

        var prepared = new TwentyOneGame(
            Seed,
            RngState,
            _deck,
            Array.Empty<PlayingCard>(),
            Array.Empty<PlayingCard>(),
            Chips,
            bet,
            TwentyOnePhase.PlayerTurn,
            TwentyOneOutcome.None,
            RoundsPlayed,
            Wins,
            Losses,
            Pushes,
            BestChips);
        return prepared.Deal();
    }

    /// <summary>Начинает новую сессию (банк 100 фишек, ставка 10) с новым сидом.</summary>
    /// <param name="seed">Новый корневой сид.</param>
    /// <returns>Состояние после раздачи первого раунда.</returns>
    public TwentyOneGame Restart(ulong seed)
        => Create(seed, TwentyOneRules.StartingChips, TwentyOneRules.DefaultBet);

    private TwentyOneGame Deal()
    {
        ulong rngState = RngState;
        List<PlayingCard> deck = new(_deck);
        if (deck.Count < TwentyOneRules.MinCardsBeforeDeal)
        {
            var rng = new DeterministicRandom(rngState);
            deck = new List<PlayingCard>(TwentyOneRules.ShuffleDeck(rng));
            rngState = rng.State;
        }

        // Порядок раздачи: игрок, дилер, игрок, дилер.
        var player = new PlayingCard[2];
        var dealer = new PlayingCard[2];
        for (int round = 0; round < 2; round++)
        {
            player[round] = deck[0];
            deck.RemoveAt(0);
            dealer[round] = deck[0];
            deck.RemoveAt(0);
        }

        var dealt = new TwentyOneGame(
            Seed,
            rngState,
            deck.ToArray(),
            player,
            dealer,
            Chips - Bet,
            Bet,
            TwentyOnePhase.PlayerTurn,
            TwentyOneOutcome.None,
            RoundsPlayed,
            Wins,
            Losses,
            Pushes,
            BestChips);
        bool playerBlackjack = TwentyOneRules.IsBlackjack(player);
        bool dealerBlackjack = TwentyOneRules.IsBlackjack(dealer);
        if (playerBlackjack && dealerBlackjack)
        {
            return dealt.Settle(TwentyOneOutcome.Push);
        }

        if (playerBlackjack)
        {
            return dealt.Settle(TwentyOneOutcome.PlayerBlackjack);
        }

        if (dealerBlackjack)
        {
            return dealt.Settle(TwentyOneOutcome.DealerWin);
        }

        return dealt;
    }

    private TwentyOneGame Settle(TwentyOneOutcome outcome)
    {
        int payout = TwentyOneRules.SettlementPayout(outcome, Bet);
        int chips = Chips + payout;
        int wins = Wins;
        int losses = Losses;
        int pushes = Pushes;
        switch (outcome)
        {
            case TwentyOneOutcome.PlayerWin:
            case TwentyOneOutcome.PlayerBlackjack:
            case TwentyOneOutcome.DealerBust:
                wins++;
                break;
            case TwentyOneOutcome.DealerWin:
            case TwentyOneOutcome.PlayerBust:
                losses++;
                break;
            case TwentyOneOutcome.Push:
                pushes++;
                break;
        }

        return new TwentyOneGame(
            Seed,
            RngState,
            _deck,
            _playerCards,
            _dealerCards,
            chips,
            Bet,
            TwentyOnePhase.RoundOver,
            outcome,
            RoundsPlayed + 1,
            wins,
            losses,
            pushes,
            Math.Max(BestChips, chips));
    }

    private static void EnsureDeck(List<PlayingCard> deck, ref ulong rngState)
    {
        if (deck.Count > 0)
        {
            return;
        }

        var rng = new DeterministicRandom(rngState);
        deck.AddRange(TwentyOneRules.ShuffleDeck(rng));
        rngState = rng.State;
    }

    private static int ClampBet(int bet, int chips)
    {
        int maxAllowed = Math.Min(TwentyOneRules.MaxBet, chips);
        return Math.Clamp(bet, TwentyOneRules.MinBet, Math.Max(TwentyOneRules.MinBet, maxAllowed));
    }
}
