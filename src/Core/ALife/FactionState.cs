using DarkSpace.Core.Data;

namespace DarkSpace.Core.ALife;

/// <summary>Детерминированная цель фракции (stub Phase 0, влияет на новости/политику в Phase 3).</summary>
public enum FactionGoal
{
    /// <summary>Экспансия.</summary>
    Expand = 0,

    /// <summary>Укрепление обороны.</summary>
    Fortify = 1,

    /// <summary>Торговля.</summary>
    Trade = 2,

    /// <summary>Паломничество/культурная цель.</summary>
    Pilgrimage = 3,

    /// <summary>Рейды/пиратство.</summary>
    Raid = 4,

    /// <summary>Восстановление после войны.</summary>
    Recover = 5,
}

/// <summary>
/// Мировое состояние фракции (4 экземпляра по <see cref="FactionType"/>).
/// </summary>
/// <remarks>
/// Не путать с личной репутацией игрока в <c>WorldSimulation</c>. Все значения целочисленные:
/// проценты/стабильность/агрессия — permille 0..1000, отношения — −1000..+1000 и симметричны.
/// </remarks>
public sealed class FactionState
{
    /// <summary>Число фракций в мире.</summary>
    public const int FactionCount = 4;

    /// <summary>Минимальное значение отношений.</summary>
    public const int MinRelation = -1000;

    /// <summary>Максимальное значение отношений.</summary>
    public const int MaxRelation = 1000;

    /// <summary>Верхняя граница военной силы/стабильности и прочих скаляров, permille/единицы.</summary>
    public const int MaxScalar = 1000;

    /// <summary>Идентификатор фракции.</summary>
    public FactionType Faction { get; init; }

    /// <summary>Условная казна, целые кредиты (не бухгалтерия, а ориентир для целей).</summary>
    public int Treasury { get; set; }

    /// <summary>Военная сила 0..1000.</summary>
    public int MilitaryStrength { get; set; }

    /// <summary>Внутренняя стабильность, permille 0..1000.</summary>
    public int StabilityPermille { get; set; }

    /// <summary>Склонность к конфликту, permille 0..1000.</summary>
    public int AggressionPermille { get; set; }

    /// <summary>Усталость от войны, permille 0..1000.</summary>
    public int WarWearinessPermille { get; set; }

    /// <summary>Текущая цель фракции.</summary>
    public FactionGoal Goal { get; set; }

    /// <summary>Симметричная матрица отношений 4×4, индексируется значением <see cref="FactionType"/> (−1000..+1000).</summary>
    public int[] Relations { get; set; } = new int[FactionCount];

    /// <summary>Игровая секунда последнего применённого шага фракции.</summary>
    public long LastStepSecond { get; set; }

    /// <summary>Возвращает отношение к другой фракции.</summary>
    /// <param name="other">Фракция-сосед.</param>
    /// <exception cref="System.ArgumentOutOfRangeException">Если индекс фракции вне диапазона.</exception>
    public int GetRelation(FactionType other)
    {
        int index = (int)other;
        if (index < 0 || index >= FactionCount)
        {
            throw new System.ArgumentOutOfRangeException(nameof(other), other, "Неизвестная фракция.");
        }

        return Relations[index];
    }

    /// <summary>Возвращает копию состояния (для двухфазного обновления/снимков).</summary>
    public FactionState Clone() => new()
    {
        Faction = Faction,
        Treasury = Treasury,
        MilitaryStrength = MilitaryStrength,
        StabilityPermille = StabilityPermille,
        AggressionPermille = AggressionPermille,
        WarWearinessPermille = WarWearinessPermille,
        Goal = Goal,
        Relations = (int[])Relations.Clone(),
        LastStepSecond = LastStepSecond,
    };
}
