using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Состояние якоря в системных координатах: позиция (а.е.), скорость (а.е./с) и ориентация.
/// </summary>
/// <param name="PositionAu">Позиция в инерциальной системе координат системы, а.е.</param>
/// <param name="VelocityAuPerSec">Скорость в инерциальной системе координат, а.е./с.</param>
/// <param name="Orientation">Ориентация в системе координат системы.</param>
public readonly record struct AnchorSystemState(
    Vector3D PositionAu,
    Vector3D VelocityAuPerSec,
    Quaternion Orientation)
{
    /// <summary>Состояние покоя в начале координат с единичной ориентацией.</summary>
    public static AnchorSystemState Zero => new(Vector3D.Zero, Vector3D.Zero, Quaternion.Identity);

    /// <summary>Создаёт состояние с заданной позицией, нулевой скоростью и единичной ориентацией.</summary>
    /// <param name="positionAu">Позиция, а.е.</param>
    public static AnchorSystemState AtRest(Vector3D positionAu)
        => new(positionAu, Vector3D.Zero, Quaternion.Identity);

    /// <summary>Проверяет конечность всех компонент состояния.</summary>
    public bool IsFinite
        => double.IsFinite(PositionAu.X) && double.IsFinite(PositionAu.Y) && double.IsFinite(PositionAu.Z)
            && double.IsFinite(VelocityAuPerSec.X) && double.IsFinite(VelocityAuPerSec.Y) && double.IsFinite(VelocityAuPerSec.Z)
            && double.IsFinite(Orientation.W) && double.IsFinite(Orientation.X)
            && double.IsFinite(Orientation.Y) && double.IsFinite(Orientation.Z);

    /// <summary>Возвращает трансформ позиции и ориентации этого состояния.</summary>
    public WorldTransform ToTransform() => new(PositionAu, Orientation.Normalized());

    /// <summary>Проверяет конечность и нормализует ориентацию.</summary>
    /// <exception cref="ArgumentException">Если компоненты состояния неконечны.</exception>
    public AnchorSystemState Validated()
    {
        if (!IsFinite)
        {
            throw new ArgumentException("Состояние якоря содержит неконечные компоненты.");
        }

        return this with { Orientation = Orientation.Normalized() };
    }
}
