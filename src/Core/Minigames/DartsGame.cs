using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Minigames;

/// <summary>Зона попадания дротика на мишени.</summary>
public enum DartRing
{
    /// <summary>Мимо мишени (0 очков).</summary>
    Miss = 0,

    /// <summary>Малая зона сектора (×1).</summary>
    Single = 1,

    /// <summary>Внешнее кольцо удвоения (×2).</summary>
    Double = 2,

    /// <summary>Внутреннее кольцо утроения (×3).</summary>
    Triple = 3,

    /// <summary>Внешний булл (25 очков).</summary>
    OuterBull = 4,

    /// <summary>Внутренний булл / «яблочко» (50 очков).</summary>
    InnerBull = 5,
}

/// <summary>Итог хода из трёх дротиков относительно нормы <see cref="DartsRules.TurnScoreTarget"/>.</summary>
public enum DartsTurnOutcome
{
    /// <summary>Ход ещё не завершён.</summary>
    InProgress = 0,

    /// <summary>Сумма хода меньше нормы.</summary>
    BelowTarget = 1,

    /// <summary>Сумма хода ровно равна норме.</summary>
    OnTarget = 2,

    /// <summary>Сумма хода больше нормы.</summary>
    AboveTarget = 3,
}

/// <summary>Попадание дротика: сектор и зона.</summary>
/// <param name="Sector">Номер сектора 1..20; 25 — булл; 0 — промах.</param>
/// <param name="Ring">Зона попадания.</param>
public readonly record struct DartSegment(int Sector, DartRing Ring)
{
    /// <summary>Очки за попадание.</summary>
    public int Points => DartsRules.ScoreOf(Sector, Ring);
}

/// <summary>Параметры и результат одного броска дротика.</summary>
/// <param name="Segment">Куда попал дротик.</param>
/// <param name="AimAngleDegrees">Заданный игроком угол прицела (0° — центр сектора 20, по часовой).</param>
/// <param name="Power">Заданная игроком сила 0..1.</param>
/// <param name="LandedAngleDegrees">Фактический угол с детерминированным разбросом, [0;360).</param>
/// <param name="LandedRadius">Фактический радиус в долях внешнего радиуса мишени.</param>
/// <param name="Points">Начисленные очки.</param>
/// <param name="DartInTurn">Номер дротика в ходе (1..<see cref="DartsRules.DartsPerTurn"/>).</param>
/// <param name="TurnScore">Сумма хода после броска.</param>
/// <param name="TurnCompleted">Бросок завершил ход.</param>
/// <param name="Outcome">Итог хода (или <see cref="DartsTurnOutcome.InProgress"/>).</param>
public sealed record DartThrow(
    DartSegment Segment,
    double AimAngleDegrees,
    double Power,
    double LandedAngleDegrees,
    double LandedRadius,
    int Points,
    int DartInTurn,
    int TurnScore,
    bool TurnCompleted,
    DartsTurnOutcome Outcome);

/// <summary>Результат броска: новое состояние игры и детали броска.</summary>
/// <param name="Next">Состояние игры после броска.</param>
/// <param name="Throw">Детали броска.</param>
public sealed record DartsThrowResult(DartsGame Next, DartThrow Throw);

/// <summary>
/// Правила и геометрия мишени «Дартс колобка»: 20 секторов, кольца удвоения/утроения, булл,
/// дискретизированная физика броска (угол прицела + сила → радиус) и детерминированный разброс.
/// </summary>
public static class DartsRules
{
    /// <summary>Количество секторов мишени.</summary>
    public const int SectorCount = 20;

    /// <summary>Ширина сектора в градусах (360 / 20).</summary>
    public const double SectorArcDegrees = 18.0;

    /// <summary>Номер сектора для булла.</summary>
    public const int BullSector = 25;

    /// <summary>Дротиков в одном ходе.</summary>
    public const int DartsPerTurn = 3;

    /// <summary>Норма очков за ход из трёх дротиков (три одинарных «20»).</summary>
    public const int TurnScoreTarget = 60;

    /// <summary>Радиус внутреннего булла (доля внешнего радиуса мишени).</summary>
    public const double InnerBullRadius = 0.035;

    /// <summary>Радиус внешнего булла.</summary>
    public const double OuterBullRadius = 0.085;

    /// <summary>Внутренняя граница кольца утроения.</summary>
    public const double TripleInnerRadius = 0.56;

    /// <summary>Внешняя граница кольца утроения.</summary>
    public const double TripleOuterRadius = 0.64;

    /// <summary>Внутренняя граница кольца удвоения.</summary>
    public const double DoubleInnerRadius = 0.90;

    /// <summary>Внешняя граница мишени (и кольца удвоения).</summary>
    public const double DoubleOuterRadius = 1.0;

    /// <summary>Радиус при максимальной силе броска (1.2 — дальше мишени, промах).</summary>
    public const double MaxPowerRadius = 1.2;

    /// <summary>Максимальный детерминированный угловой разброс, градусы.</summary>
    public const double AngleJitterDegrees = 5.0;

    /// <summary>Максимальный детерминированный разброс радиуса.</summary>
    public const double RadialJitter = 0.03;

    /// <summary>Шаг изменения угла прицела клавишами, градусы.</summary>
    public const double AimStepDegrees = 3.0;

    /// <summary>Шаг изменения силы клавишами.</summary>
    public const double PowerStep = 0.05;

    /// <summary>Начальная сила броска (65% — одинарный сектор 20).</summary>
    public const double DefaultPower = 0.65;

    /// <summary>Начальный угол прицела (центр сектора 20).</summary>
    public const double DefaultAimDegrees = 0.0;

    private static readonly int[] SectorOrder = { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };

    /// <summary>Порядок секторов по часовой стрелке, начиная с верхнего «20».</summary>
    public static IReadOnlyList<int> Sectors => SectorOrder;

    /// <summary>Очки за попадание в сектор/зону.</summary>
    /// <param name="sector">Номер сектора (1..20, 25 для булла).</param>
    /// <param name="ring">Зона.</param>
    /// <returns>Очки.</returns>
    public static int ScoreOf(int sector, DartRing ring) => ring switch
    {
        DartRing.Miss => 0,
        DartRing.Single => sector,
        DartRing.Double => sector * 2,
        DartRing.Triple => sector * 3,
        DartRing.OuterBull => 25,
        DartRing.InnerBull => 50,
        _ => 0,
    };

    /// <summary>Нормализует угол в диапазон [0;360).</summary>
    /// <param name="degrees">Угол в градусах.</param>
    /// <returns>Нормализованный угол.</returns>
    public static double NormalizeAngle(double degrees)
    {
        if (!double.IsFinite(degrees))
        {
            return DefaultAimDegrees;
        }

        double normalized = degrees % 360.0;
        if (normalized < 0.0)
        {
            normalized += 360.0;
        }

        return normalized;
    }

    /// <summary>Индекс сектора (0..19) для угла: 0° — центр «20», далее по часовой стрелке.</summary>
    /// <param name="degrees">Угол в градусах.</param>
    /// <returns>Индекс в <see cref="Sectors"/>.</returns>
    public static int SectorIndexAtAngle(double degrees)
    {
        double normalized = NormalizeAngle(degrees);
        int index = (int)Math.Floor((normalized + (SectorArcDegrees / 2.0)) / SectorArcDegrees) % SectorCount;
        return index < 0 ? index + SectorCount : index;
    }

    /// <summary>Номер сектора (20, 1, 18, …) для угла.</summary>
    /// <param name="degrees">Угол в градусах.</param>
    /// <returns>Номер сектора 1..20.</returns>
    public static int SectorNumberAtAngle(double degrees) => SectorOrder[SectorIndexAtAngle(degrees)];

    /// <summary>Угол центра сектора по индексу (0 → 0°, 1 → 18°, …).</summary>
    /// <param name="sectorIndex">Индекс сектора 0..19.</param>
    /// <returns>Угол в градусах [0;360).</returns>
    public static double SectorCenterAngle(int sectorIndex)
    {
        int wrapped = ((sectorIndex % SectorCount) + SectorCount) % SectorCount;
        return wrapped * SectorArcDegrees;
    }

    /// <summary>Выравнивает угол по центру ближайшего сектора (для клавиши «выровнять прицел»).</summary>
    /// <param name="degrees">Текущий угол.</param>
    /// <returns>Угол центра ближайшего сектора.</returns>
    public static double SnapAngleToSectorCenter(double degrees)
        => SectorCenterAngle(SectorIndexAtAngle(degrees));

    /// <summary>Радиус попадания при заданной силе 0..1 (сила 1.0 → 1.2 внешнего радиуса, мимо).</summary>
    /// <param name="power">Сила броска.</param>
    /// <returns>Радиус в долях внешнего радиуса мишени.</returns>
    public static double RadiusForPower(double power)
    {
        double clamped = double.IsFinite(power) ? Math.Clamp(power, 0.0, 1.0) : 0.0;
        return clamped * MaxPowerRadius;
    }

    /// <summary>Зона мишени по радиусу (без учёта сектора).</summary>
    /// <param name="radius">Радиус в долях внешнего радиуса.</param>
    /// <returns>Зона; <see cref="DartRing.Miss"/> при выходе за мишень.</returns>
    public static DartRing RingAtRadius(double radius)
    {
        if (!double.IsFinite(radius) || radius < 0.0)
        {
            radius = 0.0;
        }

        if (radius <= InnerBullRadius)
        {
            return DartRing.InnerBull;
        }

        if (radius <= OuterBullRadius)
        {
            return DartRing.OuterBull;
        }

        if (radius <= TripleInnerRadius)
        {
            return DartRing.Single;
        }

        if (radius <= TripleOuterRadius)
        {
            return DartRing.Triple;
        }

        if (radius <= DoubleInnerRadius)
        {
            return DartRing.Single;
        }

        if (radius <= DoubleOuterRadius)
        {
            return DartRing.Double;
        }

        return DartRing.Miss;
    }

    /// <summary>Определяет попадание по углу и радиусу (без разброса).</summary>
    /// <param name="angleDegrees">Угол в градусах (0° — центр «20»).</param>
    /// <param name="radius">Радиус в долях внешнего радиуса.</param>
    /// <returns>Сектор и зона.</returns>
    public static DartSegment Resolve(double angleDegrees, double radius)
    {
        DartRing ring = RingAtRadius(radius);
        if (ring == DartRing.Miss)
        {
            return new DartSegment(0, DartRing.Miss);
        }

        if (ring is DartRing.InnerBull or DartRing.OuterBull)
        {
            return new DartSegment(BullSector, ring);
        }

        return new DartSegment(SectorNumberAtAngle(angleDegrees), ring);
    }
}

/// <summary>
/// Неизменяемая детерминированная игра «Дартс колобка»: 3 дротика в ходу, сегменты
/// single/double/triple/булл, разброс броска из сида, сравнение суммы хода с нормой 60.
/// </summary>
/// <remarks>
/// Бросок задаётся углом прицела (0° — центр сектора 20, по часовой стрелке) и силой 0..1.
/// Сила отображается в радиус <c>power × 1.2</c>; к углу и радиусу добавляется детерминированный
/// разброс ±5° и ±0.03 из <see cref="DeterministicRandom"/> (SplitMix64), поэтому при одинаковом
/// сиде и одинаковых бросках результат полностью воспроизводим. После третьего дротика ход
/// завершается и сравнивается с <see cref="DartsRules.TurnScoreTarget"/>; следующий бросок
/// автоматически начинает новый ход.
/// </remarks>
public sealed class DartsGame
{
    private const string SeedSalt = "minigames-darts";
    private const int MaxDartsPerTurn = 10;

    private DartsGame(
        ulong seed,
        ulong rngState,
        int dartsPerTurn,
        int turnTarget,
        int turnNumber,
        int dartsThrownInTurn,
        int currentTurnScore,
        int lastCompletedTurnScore,
        int bestTurnScore,
        int totalScore,
        int dartsThrown,
        int turnsCompleted)
    {
        Seed = seed;
        RngState = rngState;
        DartsPerTurn = dartsPerTurn;
        TurnTarget = turnTarget;
        TurnNumber = turnNumber;
        DartsThrownInTurn = dartsThrownInTurn;
        CurrentTurnScore = currentTurnScore;
        LastCompletedTurnScore = lastCompletedTurnScore;
        BestTurnScore = bestTurnScore;
        TotalScore = totalScore;
        DartsThrown = dartsThrown;
        TurnsCompleted = turnsCompleted;
    }

    /// <summary>Корневой сид серии.</summary>
    public ulong Seed { get; }

    /// <summary>Текущее состояние генератора разброса.</summary>
    public ulong RngState { get; }

    /// <summary>Сколько дротиков в одном ходе.</summary>
    public int DartsPerTurn { get; }

    /// <summary>Норма очков за ход.</summary>
    public int TurnTarget { get; }

    /// <summary>Номер текущего хода (с 1).</summary>
    public int TurnNumber { get; }

    /// <summary>Сколько дротиков уже брошено в текущем ходе (0..<see cref="DartsPerTurn"/>).</summary>
    public int DartsThrownInTurn { get; }

    /// <summary>Сумма очков текущего хода (сохраняется и после завершения хода).</summary>
    public int CurrentTurnScore { get; }

    /// <summary>Сумма последнего завершённого хода (0, если ходов ещё не было).</summary>
    public int LastCompletedTurnScore { get; }

    /// <summary>Лучший завершённый ход серии.</summary>
    public int BestTurnScore { get; }

    /// <summary>Сумма очков за все броски серии.</summary>
    public int TotalScore { get; }

    /// <summary>Всего брошено дротиков.</summary>
    public int DartsThrown { get; }

    /// <summary>Сколько ходов завершено.</summary>
    public int TurnsCompleted { get; }

    /// <summary>Ход завершён (брошены все дротики хода).</summary>
    public bool TurnComplete => DartsThrownInTurn >= DartsPerTurn;

    /// <summary>Итог текущего хода (или <see cref="DartsTurnOutcome.InProgress"/>).</summary>
    public DartsTurnOutcome CurrentOutcome => TurnComplete
        ? ClassifyTurn(CurrentTurnScore, TurnTarget)
        : DartsTurnOutcome.InProgress;

    /// <summary>
    /// Создаёт новую серию дартса. Результат детерминирован сидом и последовательностью бросков.
    /// </summary>
    /// <param name="seed">Корневой сид.</param>
    /// <param name="dartsPerTurn">Дротиков в ходу (1..10, по умолчанию 3).</param>
    /// <param name="turnTarget">Норма очков за ход (не меньше 0, по умолчанию 60).</param>
    /// <returns>Начальное состояние серии.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Некорректное число дротиков или отрицательная норма.</exception>
    public static DartsGame Create(ulong seed, int dartsPerTurn = DartsRules.DartsPerTurn, int turnTarget = DartsRules.TurnScoreTarget)
    {
        if (dartsPerTurn < 1 || dartsPerTurn > MaxDartsPerTurn)
        {
            throw new ArgumentOutOfRangeException(nameof(dartsPerTurn), dartsPerTurn, $"Число дротиков в ходу должно быть от 1 до {MaxDartsPerTurn}.");
        }

        if (turnTarget < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(turnTarget), turnTarget, "Норма хода не может быть отрицательной.");
        }

        ulong rngState = SeedHelper.Combine(seed, SeedSalt);
        return new DartsGame(
            seed,
            rngState,
            dartsPerTurn,
            turnTarget,
            turnNumber: 1,
            dartsThrownInTurn: 0,
            currentTurnScore: 0,
            lastCompletedTurnScore: 0,
            bestTurnScore: 0,
            totalScore: 0,
            dartsThrown: 0,
            turnsCompleted: 0);
    }

    /// <summary>
    /// Выполняет бросок дротика. Если предыдущий ход завершён, бросок начинает новый ход.
    /// Неконечные угол/сила заменяются безопасными значениями, сила зажимается в 0..1.
    /// </summary>
    /// <param name="aimAngleDegrees">Угол прицела в градусах (0° — центр сектора 20, по часовой).</param>
    /// <param name="power">Сила броска 0..1.</param>
    /// <returns>Новое состояние и детали броска.</returns>
    public DartsThrowResult Throw(double aimAngleDegrees, double power)
    {
        double safeAim = double.IsFinite(aimAngleDegrees) ? aimAngleDegrees : DartsRules.DefaultAimDegrees;
        double safePower = double.IsFinite(power) ? Math.Clamp(power, 0.0, 1.0) : 0.0;

        int turnNumber = TurnNumber;
        int baseScore = CurrentTurnScore;
        int dartIndex = DartsThrownInTurn;
        if (TurnComplete)
        {
            turnNumber++;
            baseScore = 0;
            dartIndex = 0;
        }

        var rng = new DeterministicRandom(RngState);
        double angleJitter = rng.NextDouble(-DartsRules.AngleJitterDegrees, DartsRules.AngleJitterDegrees);
        double radialJitter = rng.NextDouble(-DartsRules.RadialJitter, DartsRules.RadialJitter);
        ulong rngState = rng.State;

        double landedAngle = DartsRules.NormalizeAngle(safeAim + angleJitter);
        double landedRadius = Math.Max(0.0, DartsRules.RadiusForPower(safePower) + radialJitter);
        DartSegment segment = DartsRules.Resolve(landedAngle, landedRadius);
        int points = segment.Points;

        int turnScore = baseScore + points;
        int thrownInTurn = dartIndex + 1;
        bool completed = thrownInTurn >= DartsPerTurn;
        int lastCompleted = LastCompletedTurnScore;
        int best = BestTurnScore;
        int completedTurns = TurnsCompleted;
        if (completed)
        {
            lastCompleted = turnScore;
            best = Math.Max(best, turnScore);
            completedTurns++;
        }

        DartsTurnOutcome outcome = completed ? ClassifyTurn(turnScore, TurnTarget) : DartsTurnOutcome.InProgress;
        var next = new DartsGame(
            Seed,
            rngState,
            DartsPerTurn,
            TurnTarget,
            turnNumber,
            thrownInTurn,
            turnScore,
            lastCompleted,
            best,
            TotalScore + points,
            DartsThrown + 1,
            completedTurns);
        var info = new DartThrow(
            segment,
            DartsRules.NormalizeAngle(safeAim),
            safePower,
            landedAngle,
            landedRadius,
            points,
            dartIndex + 1,
            turnScore,
            completed,
            outcome);
        return new DartsThrowResult(next, info);
    }

    /// <summary>Начинает новую серию с тем же числом дротиков и нормой, но новым сидом.</summary>
    /// <param name="seed">Новый корневой сид.</param>
    /// <returns>Начальное состояние новой серии.</returns>
    public DartsGame Restart(ulong seed) => Create(seed, DartsPerTurn, TurnTarget);

    /// <summary>Классифицирует сумму завершённого хода относительно нормы.</summary>
    /// <param name="turnScore">Сумма хода.</param>
    /// <param name="target">Норма.</param>
    /// <returns>Итог хода.</returns>
    public static DartsTurnOutcome ClassifyTurn(int turnScore, int target)
    {
        if (turnScore < target)
        {
            return DartsTurnOutcome.BelowTarget;
        }

        return turnScore == target ? DartsTurnOutcome.OnTarget : DartsTurnOutcome.AboveTarget;
    }
}
