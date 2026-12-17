using System;

namespace DarkSpace.Core.Sectants;

/// <summary>Прогресс знака отличия.</summary>
public readonly struct BadgeProgress
{
    /// <summary>Создаёт прогресс знака.</summary>
    public BadgeProgress(string badgeId, string name, int degree, int maxDegree, int points)
    {
        BadgeId = badgeId ?? string.Empty;
        Name = name ?? string.Empty;
        Degree = degree;
        MaxDegree = maxDegree;
        Points = points;
    }

    /// <summary>Идентификатор знака.</summary>
    public string BadgeId { get; }

    /// <summary>Название знака.</summary>
    public string Name { get; }

    /// <summary>Текущая степень (0 — не получен).</summary>
    public int Degree { get; }

    /// <summary>Максимальная степень.</summary>
    public int MaxDegree { get; }

    /// <summary>Накопленные баллы отличия.</summary>
    public int Points { get; }

    /// <summary>Знак получен до максимальной степени.</summary>
    public bool IsComplete => MaxDegree > 0 && Degree >= MaxDegree;

    /// <summary>Доля прогресса 0…1.</summary>
    public double Ratio => MaxDegree <= 0 ? 0.0 : Math.Clamp((double)Degree / MaxDegree, 0.0, 1.0);
}

/// <summary>Результат выдачи знака отличия.</summary>
public readonly struct BadgeAwardResult
{
    /// <summary>Создаёт результат выдачи.</summary>
    public BadgeAwardResult(
        string badgeId,
        string name,
        int previousDegree,
        int newDegree,
        int pointsAwarded,
        int totalPoints,
        BadgeRankInfo rank,
        bool changed,
        bool isExceptional)
    {
        BadgeId = badgeId ?? string.Empty;
        Name = name ?? string.Empty;
        PreviousDegree = previousDegree;
        NewDegree = newDegree;
        PointsAwarded = pointsAwarded;
        TotalPoints = totalPoints;
        Rank = rank;
        Changed = changed;
        IsExceptional = isExceptional;
    }

    /// <summary>Идентификатор знака.</summary>
    public string BadgeId { get; }

    /// <summary>Название знака.</summary>
    public string Name { get; }

    /// <summary>Степень до выдачи.</summary>
    public int PreviousDegree { get; }

    /// <summary>Степень после выдачи.</summary>
    public int NewDegree { get; }

    /// <summary>Начислено баллов отличия.</summary>
    public int PointsAwarded { get; }

    /// <summary>Всего баллов после выдачи.</summary>
    public int TotalPoints { get; }

    /// <summary>Ранг после выдачи.</summary>
    public BadgeRankInfo Rank { get; }

    /// <summary>Состояние изменилось (знак не был на максимуме).</summary>
    public bool Changed { get; }

    /// <summary>Особый знак с одной степенью.</summary>
    public bool IsExceptional { get; }

    /// <summary>Знак достиг максимальной степени.</summary>
    public bool IsComplete => NewDegree >= 1 && NewDegree == NewDegreeMax;

    private int NewDegreeMax => IsExceptional ? 1 : BadgeCatalog.DegreesPerBadge;
}

/// <summary>
/// Детерминированная система знаков отличия и рангов.
/// </summary>
/// <remarks>
/// Каждый знак имеет 5 степеней, кроме особых («Шулер», «Игра с огнём», «Искоренение зла»,
/// «Капитан»). Баллы отличия определяют ранг 1…10; повторная выдача на максимуме ничего
/// не меняет и не дублирует баллы.
/// </remarks>
public sealed class BadgeSystem
{
    private readonly BadgeState _state;

    private BadgeSystem(BadgeState state)
    {
        _state = state;
        _state.Normalize();
    }

    /// <summary>Создаёт систему с пустым состоянием.</summary>
    public static BadgeSystem Create() => new(new BadgeState());

    /// <summary>Восстанавливает систему из состояния.</summary>
    /// <param name="state">Состояние знаков.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BadgeSystem FromState(BadgeState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new BadgeSystem(state.Clone());
    }

    /// <summary>Возвращает нормализованную копию состояния.</summary>
    public BadgeState CaptureState() => _state.Clone();

    /// <summary>Накопленные баллы отличия.</summary>
    public int TotalPoints => _state.DistinctionPoints;

    /// <summary>Текущий ранг отличия.</summary>
    public BadgeRankInfo Rank => BadgeRanks.ForPoints(_state.DistinctionPoints);

    /// <summary>Возвращает достигнутую степень знака (0 — не получен).</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    public int GetDegree(string badgeId) => _state.GetDegree(badgeId);

    /// <summary>Возвращает прогресс знака.</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    public BadgeProgress GetProgress(string badgeId)
    {
        BadgeDefinition def = BadgeCatalog.Get(badgeId);
        int degree = _state.GetDegree(def.Id);
        return new BadgeProgress(def.Id, def.Name, degree, def.MaxDegree, _state.DistinctionPoints);
    }

    /// <summary>Выдаёт знак (повышает степень на 1) и начисляет баллы отличия.</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="badgeId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если знак неизвестен.</exception>
    public BadgeAwardResult Award(string badgeId)
    {
        BadgeDefinition def = BadgeCatalog.Get(badgeId);
        int previous = _state.GetDegree(def.Id);
        if (previous >= def.MaxDegree)
        {
            return new BadgeAwardResult(
                def.Id,
                def.Name,
                previous,
                previous,
                0,
                _state.DistinctionPoints,
                Rank,
                changed: false,
                def.IsExceptional);
        }

        int next = previous + 1;
        int points = def.PointsForDegree(next);
        _state.DistinctionPoints = Math.Min(
            BadgeState.MaxDistinctionPoints,
            _state.DistinctionPoints + points);
        _state.SetDegree(def.Id, next);
        return new BadgeAwardResult(
            def.Id,
            def.Name,
            previous,
            next,
            points,
            _state.DistinctionPoints,
            BadgeRanks.ForPoints(_state.DistinctionPoints),
            changed: true,
            def.IsExceptional);
    }

    /// <summary>Выдаёт знак, соответствующий событию; возвращает <see langword="null"/> без соответствия.</summary>
    /// <param name="kind">Событие.</param>
    public BadgeAwardResult? AwardEvent(BadgeEventKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестное событие знака.");
        }

        BadgeDefinition? def = BadgeCatalog.ForEvent(kind);
        return def is null ? null : Award(def.Id);
    }
}