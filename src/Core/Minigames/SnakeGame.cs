using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Minigames;

/// <summary>Направление движения змейки (порядок круговой: Up → Right → Down → Left).</summary>
public enum SnakeDirection
{
    /// <summary>Вверх (уменьшение Y).</summary>
    Up = 0,

    /// <summary>Вправо (увеличение X).</summary>
    Right = 1,

    /// <summary>Вниз (увеличение Y).</summary>
    Down = 2,

    /// <summary>Влево (уменьшение X).</summary>
    Left = 3,
}

/// <summary>Состояние партии «Змейка на Archi-16».</summary>
public enum SnakeStatus
{
    /// <summary>Игра идёт, шаги выполняются по таймеру.</summary>
    Running = 0,

    /// <summary>Пауза: шаги не выполняются, очередь направлений сохраняется.</summary>
    Paused = 1,

    /// <summary>Партия окончена (столкновение со стеной/хвостом или очищено всё поле).</summary>
    GameOver = 2,
}

/// <summary>Клетка целочисленной сетки змейки (X — столбец слева направо, Y — строка сверху вниз).</summary>
/// <param name="X">Столбец.</param>
/// <param name="Y">Строка.</param>
public readonly record struct GridPoint(int X, int Y);

/// <summary>
/// Правила и константы «Змейки на Archi-16». Чистые функции без состояния и без зависимости от Godot.
/// </summary>
public static class SnakeRules
{
    /// <summary>Ширина поля по умолчанию (24 клетки).</summary>
    public const int DefaultWidth = 24;

    /// <summary>Высота поля по умолчанию (16 клеток).</summary>
    public const int DefaultHeight = 16;

    /// <summary>Минимально допустимая ширина поля.</summary>
    public const int MinWidth = 8;

    /// <summary>Минимально допустимая высота поля.</summary>
    public const int MinHeight = 6;

    /// <summary>Начальная длина змейки (голова + 2 сегмента).</summary>
    public const int InitialLength = 3;

    /// <summary>Очки за одно съеденное яблоко.</summary>
    public const int FoodScore = 10;

    /// <summary>Интервал шага в начале партии, миллисекунды.</summary>
    public const int BaseTickIntervalMs = 170;

    /// <summary>Минимальный интервал шага после разгона, миллисекунды.</summary>
    public const int MinTickIntervalMs = 60;

    /// <summary>На сколько миллисекунд сокращается шаг за каждое съеденное яблоко.</summary>
    public const int SpeedUpPerFoodMs = 7;

    /// <summary>Максимум направлений в очереди (защита от «накрутки» поворотов).</summary>
    public const int MaxQueuedDirections = 3;

    /// <summary>Противоположны ли направления (разворот на 180° запрещён).</summary>
    /// <param name="first">Первое направление.</param>
    /// <param name="second">Второе направление.</param>
    /// <returns><see langword="true"/> для пар Up/Down и Left/Right.</returns>
    public static bool IsOpposite(SnakeDirection first, SnakeDirection second)
        => ((int)first + 2) % 4 == (int)second;

    /// <summary>Противоположное направление (разворот на 180°).</summary>
    /// <param name="direction">Исходное направление.</param>
    /// <returns>Противоположное направление.</returns>
    public static SnakeDirection OppositeOf(SnakeDirection direction) => (SnakeDirection)(((int)direction + 2) % 4);

    /// <summary>Поворот на 90° по часовой стрелке (Up → Right → Down → Left → Up).</summary>
    /// <param name="direction">Исходное направление.</param>
    /// <returns>Направление после поворота направо.</returns>
    public static SnakeDirection RotateClockwise(SnakeDirection direction) => (SnakeDirection)(((int)direction + 1) % 4);

    /// <summary>Смещение головы за один шаг в заданном направлении.</summary>
    /// <param name="direction">Направление.</param>
    /// <returns>Вектор смещения в клетках.</returns>
    public static GridPoint Delta(SnakeDirection direction) => direction switch
    {
        SnakeDirection.Up => new GridPoint(0, -1),
        SnakeDirection.Right => new GridPoint(1, 0),
        SnakeDirection.Down => new GridPoint(0, 1),
        SnakeDirection.Left => new GridPoint(-1, 0),
        _ => new GridPoint(0, 0),
    };

    /// <summary>Интервал шага при заданном числе съеденных яблок (линейный разгон с нижним пределом).</summary>
    /// <param name="foodEaten">Сколько яблок съедено.</param>
    /// <returns>Интервал в миллисекундах, не меньше <see cref="MinTickIntervalMs"/>.</returns>
    public static int TickIntervalFor(int foodEaten)
    {
        int eaten = Math.Max(0, foodEaten);
        int interval = BaseTickIntervalMs - (eaten * SpeedUpPerFoodMs);
        return Math.Max(MinTickIntervalMs, interval);
    }

    /// <summary>Счёт за заданное число съеденных яблок.</summary>
    /// <param name="foodEaten">Сколько яблок съедено.</param>
    /// <returns>Очки.</returns>
    public static int ScoreFor(int foodEaten) => Math.Max(0, foodEaten) * FoodScore;
}

/// <summary>
/// Неизменяемая детерминированная «Змейка на Archi-16»: сетка 24×16, яблоко выбирается
/// детерминированно из сида, очередь направлений без разворота на 180°, столкновения со стеной
/// и хвостом, счёт, ускорение, пауза и рестарт.
/// </summary>
/// <remarks>
/// Каждый метод возвращает новое состояние (или <see langword="this"/>, если действие недопустимо),
/// поэтому историю партии можно хранить и воспроизводить без побочных эффектов. Генерация яблока
/// использует только <see cref="DeterministicRandom"/> (SplitMix64) и обход свободных клеток
/// в фиксированном порядке (по строкам), поэтому не зависит от культуры/платформы.
/// </remarks>
public sealed class SnakeGame
{
    private const string SeedSalt = "minigames-snake";

    private readonly GridPoint[] _body;
    private readonly SnakeDirection[] _queue;

    private SnakeGame(
        ulong seed,
        int width,
        int height,
        GridPoint[] body,
        SnakeDirection direction,
        SnakeDirection[] queue,
        GridPoint food,
        bool hasFood,
        int score,
        int foodEaten,
        int tickIntervalMs,
        SnakeStatus status,
        bool won,
        ulong rngState)
    {
        Seed = seed;
        Width = width;
        Height = height;
        _body = body;
        _queue = queue;
        Direction = direction;
        Food = food;
        HasFood = hasFood;
        Score = score;
        FoodEaten = foodEaten;
        TickIntervalMs = tickIntervalMs;
        Status = status;
        Won = won;
        RngState = rngState;
    }

    /// <summary>Корневой сид партии.</summary>
    public ulong Seed { get; }

    /// <summary>Ширина поля в клетках.</summary>
    public int Width { get; }

    /// <summary>Высота поля в клетках.</summary>
    public int Height { get; }

    /// <summary>Сегменты змейки: индекс 0 — голова, последний — хвост.</summary>
    public IReadOnlyList<GridPoint> Body => _body;

    /// <summary>Текущее направление движения.</summary>
    public SnakeDirection Direction { get; }

    /// <summary>Очередь запланированных поворотов (следующий — индекс 0).</summary>
    public IReadOnlyList<SnakeDirection> QueuedDirections => _queue;

    /// <summary>Позиция яблока (неопределена, если <see cref="HasFood"/> = <see langword="false"/>).</summary>
    public GridPoint Food { get; }

    /// <summary>Есть ли на поле яблоко.</summary>
    public bool HasFood { get; }

    /// <summary>Текущий счёт.</summary>
    public int Score { get; }

    /// <summary>Сколько яблок съедено за партию.</summary>
    public int FoodEaten { get; }

    /// <summary>Текущий интервал шага, миллисекунды.</summary>
    public int TickIntervalMs { get; }

    /// <summary>Статус партии.</summary>
    public SnakeStatus Status { get; }

    /// <summary><see langword="true"/>, если поле очищено (все клетки заняты змейкой).</summary>
    public bool Won { get; }

    /// <summary>Текущее состояние генератора яблок (для детерминированного продолжения).</summary>
    public ulong RngState { get; }

    /// <summary>Длина змейки в клетках.</summary>
    public int Length => _body.Length;

    /// <summary>Клетка головы.</summary>
    public GridPoint Head => _body.Length > 0 ? _body[0] : default;

    /// <summary>Партия окончена.</summary>
    public bool IsGameOver => Status == SnakeStatus.GameOver;

    /// <summary>Партия на паузе.</summary>
    public bool IsPaused => Status == SnakeStatus.Paused;

    /// <summary>
    /// Создаёт новую партию: змейка из 3 клеток в центре поля смотрит вправо, яблоко ставится
    /// детерминированно по сиду.
    /// </summary>
    /// <param name="seed">Корневой сид (одинаковый сид даёт одинаковую партию).</param>
    /// <param name="width">Ширина поля (≥ <see cref="SnakeRules.MinWidth"/>).</param>
    /// <param name="height">Высота поля (≥ <see cref="SnakeRules.MinHeight"/>).</param>
    /// <returns>Начальное состояние.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Ширина или высота меньше допустимого минимума.</exception>
    public static SnakeGame Create(ulong seed, int width = SnakeRules.DefaultWidth, int height = SnakeRules.DefaultHeight)
    {
        if (width < SnakeRules.MinWidth)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, $"Ширина поля должна быть не меньше {SnakeRules.MinWidth}.");
        }

        if (height < SnakeRules.MinHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, $"Высота поля должна быть не меньше {SnakeRules.MinHeight}.");
        }

        int centerX = width / 2;
        int centerY = height / 2;
        var body = new GridPoint[SnakeRules.InitialLength];
        body[0] = new GridPoint(centerX, centerY);
        body[1] = new GridPoint(centerX - 1, centerY);
        body[2] = new GridPoint(centerX - 2, centerY);

        ulong rngState = SeedHelper.Combine(seed, SeedSalt);
        GridPoint food = default;
        bool hasFood = TrySpawnFood(body, width, height, ref rngState, out food);
        return new SnakeGame(
            seed,
            width,
            height,
            body,
            SnakeDirection.Right,
            Array.Empty<SnakeDirection>(),
            food,
            hasFood,
            score: 0,
            foodEaten: 0,
            tickIntervalMs: SnakeRules.BaseTickIntervalMs,
            SnakeStatus.Running,
            won: false,
            rngState);
    }

    /// <summary>
    /// Ставит направление в очередь. Разворот на 180°, повтор текущего/последнего направления
    /// и переполнение очереди игнорируются (возвращается <see langword="this"/>).
    /// </summary>
    /// <param name="direction">Желаемое направление.</param>
    /// <returns>Новое состояние с обновлённой очередью (или <see langword="this"/>).</returns>
    public SnakeGame QueueDirection(SnakeDirection direction)
    {
        if (Status != SnakeStatus.Running || !Enum.IsDefined(direction))
        {
            return this;
        }

        SnakeDirection reference = _queue.Length > 0 ? _queue[^1] : Direction;
        if (direction == reference || SnakeRules.IsOpposite(reference, direction))
        {
            return this;
        }

        if (_queue.Length >= SnakeRules.MaxQueuedDirections)
        {
            return this;
        }

        var queue = new SnakeDirection[_queue.Length + 1];
        Array.Copy(_queue, queue, _queue.Length);
        queue[^1] = direction;
        return new SnakeGame(
            Seed,
            Width,
            Height,
            _body,
            Direction,
            queue,
            Food,
            HasFood,
            Score,
            FoodEaten,
            TickIntervalMs,
            Status,
            Won,
            RngState);
    }

    /// <summary>
    /// Выполняет один шаг партии. Если партия не в статусе <see cref="SnakeStatus.Running"/>,
    /// возвращается <see langword="this"/>.
    /// </summary>
    /// <returns>Новое состояние после шага (движение, рост, столкновение или победа).</returns>
    public SnakeGame Step()
    {
        if (Status != SnakeStatus.Running)
        {
            return this;
        }

        SnakeDirection direction = _queue.Length > 0 ? _queue[0] : Direction;
        SnakeDirection[] queue;
        if (_queue.Length > 0)
        {
            queue = new SnakeDirection[_queue.Length - 1];
            Array.Copy(_queue, 1, queue, 0, queue.Length);
        }
        else
        {
            queue = Array.Empty<SnakeDirection>();
        }

        GridPoint delta = SnakeRules.Delta(direction);
        GridPoint head = _body[0];
        var nextHead = new GridPoint(head.X + delta.X, head.Y + delta.Y);
        if (nextHead.X < 0 || nextHead.X >= Width || nextHead.Y < 0 || nextHead.Y >= Height)
        {
            return Die(direction);
        }

        bool eats = HasFood && nextHead == Food;
        // Хвост уходит с клетки одновременно с шагом головы, поэтому в него можно войти,
        // если змейка не растёт на этом шаге.
        int collisionCount = eats ? _body.Length : _body.Length - 1;
        for (int i = 0; i < collisionCount; i++)
        {
            if (_body[i] == nextHead)
            {
                return Die(direction);
            }
        }

        int newLength = eats ? _body.Length + 1 : _body.Length;
        var body = new GridPoint[newLength];
        body[0] = nextHead;
        int copyCount = eats ? _body.Length : _body.Length - 1;
        Array.Copy(_body, 0, body, 1, copyCount);

        int foodEaten = eats ? FoodEaten + 1 : FoodEaten;
        int score = eats ? Score + SnakeRules.FoodScore : Score;
        int interval = SnakeRules.TickIntervalFor(foodEaten);
        ulong rngState = RngState;
        GridPoint food = Food;
        bool hasFood = HasFood;
        if (eats)
        {
            hasFood = TrySpawnFood(body, Width, Height, ref rngState, out food);
        }

        bool won = eats && !hasFood;
        SnakeStatus status = won ? SnakeStatus.GameOver : SnakeStatus.Running;
        return new SnakeGame(
            Seed,
            Width,
            Height,
            body,
            direction,
            queue,
            food,
            hasFood,
            score,
            foodEaten,
            interval,
            status,
            won,
            rngState);
    }

    /// <summary>Переключает паузу: Running → Paused и Paused → Running; для GameOver — no-op.</summary>
    /// <returns>Новое состояние (или <see langword="this"/>, если партия окончена).</returns>
    public SnakeGame TogglePause()
    {
        SnakeStatus status = Status switch
        {
            SnakeStatus.Running => SnakeStatus.Paused,
            SnakeStatus.Paused => SnakeStatus.Running,
            _ => Status,
        };
        if (status == Status)
        {
            return this;
        }

        return new SnakeGame(
            Seed,
            Width,
            Height,
            _body,
            Direction,
            _queue,
            Food,
            HasFood,
            Score,
            FoodEaten,
            TickIntervalMs,
            status,
            Won,
            RngState);
    }

    /// <summary>Начинает новую партию на том же поле с указанным сидом.</summary>
    /// <param name="seed">Сид новой партии.</param>
    /// <returns>Начальное состояние новой партии.</returns>
    public SnakeGame Restart(ulong seed) => Create(seed, Width, Height);

    private SnakeGame Die(SnakeDirection direction)
    {
        return new SnakeGame(
            Seed,
            Width,
            Height,
            _body,
            direction,
            Array.Empty<SnakeDirection>(),
            Food,
            HasFood,
            Score,
            FoodEaten,
            TickIntervalMs,
            SnakeStatus.GameOver,
            won: false,
            RngState);
    }

    private static bool TrySpawnFood(
        GridPoint[] body,
        int width,
        int height,
        ref ulong rngState,
        out GridPoint food)
    {
        var occupied = new bool[width * height];
        foreach (GridPoint segment in body)
        {
            occupied[(segment.Y * width) + segment.X] = true;
        }

        int freeCount = 0;
        for (int i = 0; i < occupied.Length; i++)
        {
            if (!occupied[i])
            {
                freeCount++;
            }
        }

        if (freeCount == 0)
        {
            food = default;
            return false;
        }

        var rng = new DeterministicRandom(rngState);
        int pick = rng.NextInt(freeCount);
        rngState = rng.State;
        int seen = 0;
        for (int i = 0; i < occupied.Length; i++)
        {
            if (occupied[i])
            {
                continue;
            }

            if (seen == pick)
            {
                food = new GridPoint(i % width, i / width);
                return true;
            }

            seen++;
        }

        // Недостижимо: pick всегда меньше freeCount.
        food = new GridPoint(0, 0);
        return false;
    }
}
