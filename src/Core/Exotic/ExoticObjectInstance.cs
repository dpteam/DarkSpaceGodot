using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Exotic;

/// <summary>
/// Экземпляр экзотического объекта в мире: определение из каталога, идентификатор и положение.
/// </summary>
/// <remarks>
/// <para>
/// Положение задаётся либо кеплеровой орбитой вокруг звезды/системы (<see cref="Orbit"/>),
/// либо фиксированной локальной позицией <see cref="LocalPositionAu"/> (например, объект-аномалия
/// в точке системы). Экземпляр неизменяем; позиция и скорость вычисляются чистыми функциями
/// <see cref="OrbitalMechanics"/> от времени.
/// </para>
/// <para>
/// <see cref="TimeOffsetSeconds"/> добавляется к времени при расчёте фазы вращения/вспышек
/// и передаётся в <see cref="ExoticPhysics.SampleAt(ExoticObjectDefinition, Vector3D, double)"/>.
/// Экземпляр не интегрирован в <c>WorldSimulation</c> и <c>SimulationSnapshot</c> Phase 0.
/// </para>
/// </remarks>
public sealed record ExoticObjectInstance
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра (для будущей генерации/вариаций).</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор определения из <see cref="ExoticCatalog"/>.</summary>
    public string DefinitionId { get; init; } = string.Empty;

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс звёздной системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Фиксированная локальная позиция в AU (используется, если <see cref="Orbit"/> равен <see langword="null"/>).</summary>
    public Vector3D LocalPositionAu { get; init; }

    /// <summary>Кеплерова орбита вокруг звезды/системы; <see langword="null"/> для фиксированной позиции.</summary>
    public OrbitData? Orbit { get; init; }

    /// <summary>Постоянный сдвиг времени для фазы вращения/вспышек, игровые секунды.</summary>
    public double TimeOffsetSeconds { get; init; }

    /// <summary>Есть ли у экземпляра кеплерова орбита.</summary>
    public bool HasOrbit => Orbit is not null;

    /// <summary>Определение объекта из каталога по <see cref="DefinitionId"/>.</summary>
    /// <exception cref="KeyNotFoundException">Если идентификатор отсутствует в каталоге.</exception>
    public ExoticObjectDefinition Definition => ExoticCatalog.Get(DefinitionId);

    /// <summary>Позиция экземпляра в инерциальной системе в момент времени <paramref name="timeSeconds"/>, AU.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D PositionAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        if (Orbit is not null)
        {
            return OrbitalMechanics.PositionAt(Orbit, timeSeconds);
        }

        return LocalPositionAu;
    }

    /// <summary>Скорость экземпляра в инерциальной системе в момент времени <paramref name="timeSeconds"/>, AU/с.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D VelocityAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        return Orbit is not null ? OrbitalMechanics.VelocityAt(Orbit, timeSeconds) : Vector3D.Zero;
    }

    /// <summary>Срез физики экземпляра в мировой точке и момент времени.</summary>
    /// <param name="worldPositionAu">Мировая позиция точки, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public ExoticSample SampleAt(Vector3D worldPositionAu, double timeSeconds)
        => ExoticPhysics.SampleAt(this, worldPositionAu, timeSeconds);

    private static void RequireFiniteTime(double timeSeconds, string parameterName)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(parameterName, timeSeconds, "Время должно быть конечным.");
        }
    }
}
