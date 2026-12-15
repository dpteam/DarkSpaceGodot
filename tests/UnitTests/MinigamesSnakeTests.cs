using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DarkSpace.Core.Minigames;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированной «Змейки на Archi-16»: правила, коллизии, рост, пауза, рестарт, сиды.</summary>
public sealed class MinigamesSnakeTests
{
    private static readonly SnakeDirection[] AllDirections =
    {
        SnakeDirection.Up, SnakeDirection.Right, SnakeDirection.Down, SnakeDirection.Left,
    };

    [Fact]
    public void Rules_Constants_AndSpeedRamp()
    {
        Assert.Equal(24, SnakeRules.DefaultWidth);
        Assert.Equal(16, SnakeRules.DefaultHeight);
        Assert.Equal(10, SnakeRules.FoodScore);
        Assert.Equal(170, SnakeRules.TickIntervalFor(0));
        Assert.Equal(163, SnakeRules.TickIntervalFor(1));
        Assert.Equal(100, SnakeRules.TickIntervalFor(10));
        Assert.Equal(60, SnakeRules.TickIntervalFor(100));
        Assert.Equal(60, SnakeRules.TickIntervalFor(10000));
        Assert.Equal(170, SnakeRules.TickIntervalFor(-5));
        Assert.Equal(0, SnakeRules.ScoreFor(0));
        Assert.Equal(70, SnakeRules.ScoreFor(7));
        Assert.True(SnakeRules.IsOpposite(SnakeDirection.Up, SnakeDirection.Down));
        Assert.True(SnakeRules.IsOpposite(SnakeDirection.Left, SnakeDirection.Right));
        Assert.False(SnakeRules.IsOpposite(SnakeDirection.Up, SnakeDirection.Left));
        Assert.False(SnakeRules.IsOpposite(SnakeDirection.Right, SnakeDirection.Right));
    }

    [Fact]
    public void Create_IsDeterministic_AndProducesValidInitialState()
    {
        foreach (ulong seed in new ulong[] { 0UL, 1UL, 42UL, 0xA4CADE16D57A9E01UL, ulong.MaxValue })
        {
            SnakeGame first = SnakeGame.Create(seed);
            SnakeGame second = SnakeGame.Create(seed);
            Assert.Equal(seed, first.Seed);
            Assert.Equal(24, first.Width);
            Assert.Equal(16, first.Height);
            Assert.Equal(SnakeStatus.Running, first.Status);
            Assert.Equal(SnakeDirection.Right, first.Direction);
            Assert.Equal(0, first.Score);
            Assert.Equal(0, first.FoodEaten);
            Assert.Equal(SnakeRules.BaseTickIntervalMs, first.TickIntervalMs);
            Assert.Equal(3, first.Length);
            Assert.Equal(new GridPoint(12, 8), first.Head);
            Assert.Equal(new GridPoint(11, 8), first.Body[1]);
            Assert.Equal(new GridPoint(10, 8), first.Body[2]);
            Assert.True(first.HasFood);
            Assert.InRange(first.Food.X, 0, first.Width - 1);
            Assert.InRange(first.Food.Y, 0, first.Height - 1);
            Assert.DoesNotContain(first.Food, first.Body);
            Assert.Equal(first.Food, second.Food);
            Assert.Equal(first.Body.ToArray(), second.Body.ToArray());
            Assert.Equal(first.RngState, second.RngState);
            Assert.Equal(first.Direction, second.Direction);
        }
    }

    [Fact]
    public void Create_InvalidDimensions_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SnakeGame.Create(1UL, width: 4, height: 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => SnakeGame.Create(1UL, width: 10, height: 3));
        SnakeGame min = SnakeGame.Create(1UL, SnakeRules.MinWidth, SnakeRules.MinHeight);
        Assert.Equal(3, min.Length);
        Assert.Equal(SnakeRules.MinWidth, min.Width);
    }

    [Fact]
    public void FirstFood_VariesWithSeed_ButStaysDeterministic()
    {
        var foods = new HashSet<GridPoint>();
        for (ulong seed = 0; seed < 32; seed++)
        {
            GridPoint food = SnakeGame.Create(seed).Food;
            foods.Add(food);
            Assert.Equal(food, SnakeGame.Create(seed).Food);
        }

        Assert.True(foods.Count > 5, $"Ожидалось разнообразие яблок по сидам, получено {foods.Count}.");
    }

    [Fact]
    public void Step_MovesHead_KeepsLength_AndDoesNotGrowWithoutFood()
    {
        SnakeGame game = SnakeGame.Create(7UL);
        // Уводим яблоко с пути, чтобы проверять чистое движение: ищем сид с яблоком не на строке 8 справа.
        for (ulong seed = 100; seed < 200 && game.Food.Y == 8 && game.Food.X > 12; seed++)
        {
            game = SnakeGame.Create(seed);
        }

        GridPoint oldHead = game.Head;
        GridPoint expectedNext = new(oldHead.X + 1, oldHead.Y);
        bool eats = game.HasFood && game.Food == expectedNext;
        SnakeGame next = game.Step();
        Assert.Equal(SnakeStatus.Running, next.Status);
        Assert.Equal(expectedNext, next.Head);
        Assert.Equal(game.Length + (eats ? 1 : 0), next.Length);
        Assert.Equal(eats ? 10 : 0, next.Score);
        Assert.Equal(SnakeDirection.Right, next.Direction);
    }

    [Fact]
    public void QueueDirection_RejectsReversal_SameDirection_AndOverflow_ButChainsTurns()
    {
        SnakeGame game = SnakeGame.Create(3UL);
        SnakeGame reversed = game.QueueDirection(SnakeDirection.Left);
        Assert.Same(game, reversed);
        Assert.Empty(reversed.QueuedDirections);

        SnakeGame same = game.QueueDirection(SnakeDirection.Right);
        Assert.Same(game, same);

        SnakeGame queued = game.QueueDirection(SnakeDirection.Up);
        Assert.Single(queued.QueuedDirections);
        Assert.Equal(SnakeDirection.Up, queued.QueuedDirections[0]);

        // После Up разворот в Down запрещён, а Left разрешён (Right→Up→Left — не разворот).
        Assert.Same(queued, queued.QueueDirection(SnakeDirection.Down));
        SnakeGame chained = queued.QueueDirection(SnakeDirection.Left);
        Assert.Equal(new[] { SnakeDirection.Up, SnakeDirection.Left }, chained.QueuedDirections.ToArray());

        SnakeGame third = chained.QueueDirection(SnakeDirection.Down);
        Assert.Equal(3, third.QueuedDirections.Count);
        Assert.Same(third, third.QueueDirection(SnakeDirection.Right));
        Assert.Equal(3, third.QueuedDirections.Count);
        Assert.Equal(game.Food, third.Food);

        // Проверяем, что очередь реально исполняется по шагам.
        SnakeGame step1 = third.Step();
        Assert.Equal(SnakeDirection.Up, step1.Direction);
        Assert.Equal(new GridPoint(12, 7), step1.Head);
        Assert.Equal(2, step1.QueuedDirections.Count);

        SnakeGame step2 = step1.Step();
        Assert.Equal(SnakeDirection.Left, step2.Direction);
        Assert.Equal(new GridPoint(11, 7), step2.Head);
        Assert.Single(step2.QueuedDirections);

        SnakeGame step3 = step2.Step();
        Assert.Equal(SnakeDirection.Down, step3.Direction);
        Assert.Equal(new GridPoint(11, 8), step3.Head);
        Assert.Empty(step3.QueuedDirections);

        // Четвёртый шаг: без новых команд продолжает вниз.
        SnakeGame step4 = step3.Step();
        Assert.Equal(new GridPoint(11, 9), step4.Head);
    }

    [Fact]
    public void QueueDirection_IgnoredWhilePausedOrGameOver()
    {
        SnakeGame game = SnakeGame.Create(11UL);
        SnakeGame paused = game.TogglePause();
        Assert.Equal(SnakeStatus.Paused, paused.Status);
        Assert.Same(paused, paused.QueueDirection(SnakeDirection.Up));
        Assert.Same(paused, paused.Step());
        Assert.Equal(game.Head, paused.Head);

        SnakeGame resumed = paused.TogglePause();
        Assert.Equal(SnakeStatus.Running, resumed.Status);
        SnakeGame moved = resumed.QueueDirection(SnakeDirection.Up).Step();
        Assert.Equal(new GridPoint(12, 7), moved.Head);
    }

    [Fact]
    public void Step_IntoWall_EndsGame_AndFurtherStepsAreNoOps()
    {
        SnakeGame game = SnakeGame.Create(5UL);
        int steps = 0;
        while (!game.IsGameOver && steps < 50)
        {
            game = game.Step();
            steps++;
        }

        Assert.True(game.IsGameOver);
        Assert.False(game.Won);
        Assert.Equal(SnakeStatus.GameOver, game.Status);
        // Голова остаётся в последней допустимой клетке 23, а 12-й шаг — столкновение со стеной.
        Assert.Equal(23, game.Head.X);
        Assert.Equal(12, steps);
        Assert.Same(game, game.Step());
        Assert.Same(game, game.TogglePause());
        Assert.Same(game, game.QueueDirection(SnakeDirection.Up));
    }

    [Fact]
    public void EatingFood_IncreasesScoreAndLength_AndAccelerates()
    {
        SnakeGame game = SnakeGame.Create(21UL);
        int previousInterval = game.TickIntervalMs;
        for (int i = 0; i < 6; i++)
        {
            int lengthBefore = game.Length;
            int scoreBefore = game.Score;
            GridPoint foodBefore = game.Food;
            game = WalkTo(game, game.Food);
            Assert.Equal(i + 1, game.FoodEaten);
            Assert.Equal(scoreBefore + 10, game.Score);
            Assert.Equal(lengthBefore + 1, game.Length);
            Assert.Equal(SnakeRules.TickIntervalFor(i + 1), game.TickIntervalMs);
            Assert.True(game.TickIntervalMs < previousInterval);
            previousInterval = game.TickIntervalMs;
            Assert.True(game.HasFood);
            Assert.NotEqual(foodBefore, game.Food);
            Assert.DoesNotContain(game.Food, game.Body);
            Assert.Equal(game.Head, game.Body[0]);
            for (int b = 1; b < game.Body.Count; b++)
            {
                Assert.NotEqual(game.Body[b - 1], game.Body[b]);
                for (int c = 0; c < b; c++)
                {
                    Assert.NotEqual(game.Body[c], game.Body[b]);
                }
            }
        }

        Assert.Equal(60, game.Score);
        Assert.Equal(SnakeRules.ScoreFor(6), game.Score);
    }

    [Fact]
    public void Step_IntoOwnBody_EndsGame()
    {
        SnakeGame game = SnakeGame.Create(33UL);
        while (game.FoodEaten < 3 && !game.IsGameOver)
        {
            game = WalkTo(game, game.Food);
        }

        Assert.False(game.IsGameOver);
        Assert.True(game.Length >= 6);

        SnakeGame collision = FindSelfCollision(game);
        Assert.NotNull(collision);
        Assert.True(collision!.IsGameOver);
        Assert.False(collision.Won);
        Assert.Equal(SnakeStatus.GameOver, collision.Status);
        Assert.True(collision.FoodEaten >= 3);
        Assert.Equal(collision.Score, collision.FoodEaten * SnakeRules.FoodScore);
    }

    [Fact]
    public void Restart_ResetsState_WithRequestedSeed()
    {
        SnakeGame game = SnakeGame.Create(9UL);
        game = WalkTo(game, game.Food);
        Assert.Equal(1, game.FoodEaten);
        SnakeGame restarted = game.Restart(1234UL);
        SnakeGame fresh = SnakeGame.Create(1234UL);
        Assert.Equal(1234UL, restarted.Seed);
        Assert.Equal(0, restarted.Score);
        Assert.Equal(0, restarted.FoodEaten);
        Assert.Equal(SnakeStatus.Running, restarted.Status);
        Assert.Equal(3, restarted.Length);
        Assert.Equal(fresh.Food, restarted.Food);
        Assert.Equal(fresh.Head, restarted.Head);
        Assert.Equal(fresh.Body.ToArray(), restarted.Body.ToArray());
    }

    [Fact]
    public void Snake_IsCultureInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            string baseline = RunScriptedSnake(CultureInfo.InvariantCulture);
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            string turkish = RunScriptedSnake(CultureInfo.InvariantCulture);
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string german = RunScriptedSnake(CultureInfo.InvariantCulture);
            Assert.Equal(baseline, turkish);
            Assert.Equal(baseline, german);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private static string RunScriptedSnake(CultureInfo culture)
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = culture;
        try
        {
            SnakeGame game = SnakeGame.Create(0xA4CADE16D57A9E01UL);
            var parts = new List<string>();
            SnakeDirection[] script =
            {
                SnakeDirection.Up, SnakeDirection.Left, SnakeDirection.Down, SnakeDirection.Right,
                SnakeDirection.Down, SnakeDirection.Right, SnakeDirection.Up, SnakeDirection.Left,
            };
            foreach (SnakeDirection direction in script)
            {
                game = game.QueueDirection(direction).Step();
                parts.Add($"{game.Head.X}:{game.Head.Y}|{game.Food.X}:{game.Food.Y}|{game.Score}|{game.Length}|{game.Status}");
                if (game.IsGameOver)
                {
                    break;
                }
            }

            return string.Join(";", parts);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static SnakeGame WalkTo(SnakeGame game, GridPoint target, int maxSteps = 600)
    {
        for (int i = 0; i < maxSteps && !game.IsGameOver && game.Head != target; i++)
        {
            SnakeGame next = StepToward(game, target);
            if (ReferenceEquals(next, game))
            {
                break;
            }

            game = next;
        }

        return game;
    }

    private static SnakeGame StepToward(SnakeGame game, GridPoint target)
    {
        SnakeDirection? direction = FindFirstDirection(game, target);
        if (direction.HasValue)
        {
            SnakeGame queued = game.QueueDirection(direction.Value);
            SnakeGame next = queued.Step();
            if (!ReferenceEquals(next, queued) || !next.IsGameOver)
            {
                return next;
            }
        }

        foreach (SnakeDirection candidate in AllDirections)
        {
            if (SnakeRules.IsOpposite(candidate, game.Direction))
            {
                continue;
            }

            SnakeGame queued = game.QueueDirection(candidate);
            SnakeGame next = queued.Step();
            if (!next.IsGameOver)
            {
                return next;
            }
        }

        return game;
    }

    private static SnakeDirection? FindFirstDirection(SnakeGame game, GridPoint target)
    {
        if (game.Head == target)
        {
            return null;
        }

        var blocked = new HashSet<GridPoint>();
        // Хвост уходит при шаге (если не едим), поэтому для пути к яблоку он проходим;
        // для пути в свободную клетку считаем его занятым — консервативно и безопасно.
        int blockCount = target == game.Food ? game.Body.Count - 1 : game.Body.Count;
        for (int i = 0; i < blockCount; i++)
        {
            blocked.Add(game.Body[i]);
        }

        var queue = new Queue<GridPoint>();
        var firstMoves = new Dictionary<GridPoint, SnakeDirection>();
        var visited = new HashSet<GridPoint> { game.Head };
        queue.Enqueue(game.Head);
        while (queue.Count > 0)
        {
            GridPoint current = queue.Dequeue();
            foreach (SnakeDirection direction in AllDirections)
            {
                if (current.Equals(game.Head) && SnakeRules.IsOpposite(direction, game.Direction))
                {
                    continue;
                }

                GridPoint delta = SnakeRules.Delta(direction);
                var neighbor = new GridPoint(current.X + delta.X, current.Y + delta.Y);
                if (neighbor.X < 0 || neighbor.X >= game.Width || neighbor.Y < 0 || neighbor.Y >= game.Height)
                {
                    continue;
                }

                if (!visited.Add(neighbor))
                {
                    continue;
                }

                if (blocked.Contains(neighbor) && neighbor != target)
                {
                    continue;
                }

                SnakeDirection first = current.Equals(game.Head) ? direction : firstMoves[current];
                if (neighbor == target)
                {
                    return first;
                }

                firstMoves[neighbor] = first;
                queue.Enqueue(neighbor);
            }
        }

        return null;
    }

    private static SnakeGame FindSelfCollision(SnakeGame start)
    {
        SnakeGame game = start;
        for (int i = 0; i < 800 && !game.IsGameOver; i++)
        {
            if (TryStartSquareLoop(game, out SnakeGame? collision))
            {
                return collision!;
            }

            GridPoint target = PickFreeInteriorCell(game);
            SnakeGame next = StepToward(game, target);
            if (ReferenceEquals(next, game))
            {
                break;
            }

            game = next;
        }

        return null!;
    }

    private static bool TryStartSquareLoop(SnakeGame game, out SnakeGame? collision)
    {
        collision = null;
        GridPoint head = game.Head;
        SnakeDirection forward = game.Direction;
        SnakeDirection right = SnakeRules.RotateClockwise(forward);
        GridPoint deltaForward = SnakeRules.Delta(forward);
        GridPoint deltaRight = SnakeRules.Delta(right);
        var a = new GridPoint(head.X + deltaForward.X, head.Y + deltaForward.Y);
        var b = new GridPoint(a.X + deltaRight.X, a.Y + deltaRight.Y);
        var c = new GridPoint(head.X + deltaRight.X, head.Y + deltaRight.Y);
        foreach (GridPoint cell in new[] { a, b, c })
        {
            if (cell.X < 0 || cell.X >= game.Width || cell.Y < 0 || cell.Y >= game.Height)
            {
                return false;
            }

            if (game.Body.Contains(cell) || (game.HasFood && game.Food == cell))
            {
                return false;
            }
        }

        if (game.HasFood && game.Food == a)
        {
            return false;
        }

        // Движение вперёд, затем три поворота направо по квадрату 2×2 возвращает голову
        // в исходную клетку, которая к четвёртому шагу ещё принадлежит телу (длина ≥ 6).
        SnakeGame current = game.Step();
        if (current.IsGameOver)
        {
            return false;
        }

        for (int turn = 0; turn < 3; turn++)
        {
            SnakeGame queued = current.QueueDirection(SnakeRules.RotateClockwise(current.Direction));
            Assert.NotSame(current, queued);
            current = queued.Step();
            if (current.IsGameOver)
            {
                collision = current;
                return true;
            }
        }

        return false;
    }

    private static GridPoint PickFreeInteriorCell(SnakeGame game)
    {
        for (int y = 3; y < game.Height - 3; y++)
        {
            for (int x = 3; x < game.Width - 3; x++)
            {
                var cell = new GridPoint(x, y);
                if (!game.Body.Contains(cell) && (!game.HasFood || game.Food != cell))
                {
                    return cell;
                }
            }
        }

        for (int y = 0; y < game.Height; y++)
        {
            for (int x = 0; x < game.Width; x++)
            {
                var cell = new GridPoint(x, y);
                if (!game.Body.Contains(cell) && (!game.HasFood || game.Food != cell))
                {
                    return cell;
                }
            }
        }

        return game.Head;
    }
}
