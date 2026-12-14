namespace DarkSpace.Core.Simulation;

/// <summary>Фаза детерминированной посадки/взлёта корабля в ядре симуляции.</summary>
public enum LandingPhase
{
    /// <summary>Корабль не участвует в посадке/взлёте (обычный полёт или стыковка со станцией).</summary>
    None = 0,

    /// <summary>Автопилот снижения 8 с: Approach → Entry → Descent → Touchdown.</summary>
    Descent = 1,

    /// <summary>Корабль на поверхности планеты (следует за орбитой планеты).</summary>
    Landed = 2,

    /// <summary>Автопилот взлёта 4 с: Liftoff → Ascent → Exit до 40R.</summary>
    Takeoff = 3,
}
