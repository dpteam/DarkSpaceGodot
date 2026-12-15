namespace DarkSpace.Core.Simulation;

/// <summary>Режим скорости корабля в ядре (импульс / суперкруиз / каскадный гиперпривод «Каскадёр»).</summary>
public enum FlightSpeedMode
{
    /// <summary>Обычный импульсный полёт (тяга F/m, максимум <see cref="DarkSpace.Core.Systems.Physics.ShipPhysicsProfile.MaxSpeed"/>).</summary>
    Impulse = 0,

    /// <summary>Детерминированный суперкруиз (1.0 AU/с, тормозной контур).</summary>
    Supercruise = 1,

    /// <summary>Внутрисистемный гиперпривод «Каскадёр»: зарядка или каскадный транзит (3 стадии).</summary>
    Cascade = 2,
}
