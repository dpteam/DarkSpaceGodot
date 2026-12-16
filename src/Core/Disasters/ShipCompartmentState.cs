namespace DarkSpace.Core.Disasters;

/// <summary>
/// Состояние одного отсека корабля: целостность, давление, кислород, температура,
/// радиация, пожар и герметизация. Изменяется только через <see cref="DisasterSystem"/>.
/// </summary>
public sealed class CompartmentState
{
    internal CompartmentState(ShipCompartmentKind kind, double ambientTemperature)
    {
        Kind = kind;
        Integrity = 100.0;
        Pressure = 100.0;
        Oxygen = 100.0;
        Temperature = ambientTemperature;
        Radiation = 0.0;
        Fire = 0.0;
        Sealed = false;
        ShieldingRemainingSeconds = 0.0;
    }

    /// <summary>Отсек.</summary>
    public ShipCompartmentKind Kind { get; }

    /// <summary>Целостность конструкции 0..100 (0 — отсек разрушен).</summary>
    public double Integrity { get; internal set; }

    /// <summary>Давление 0..100%.</summary>
    public double Pressure { get; internal set; }

    /// <summary>Кислород 0..100%.</summary>
    public double Oxygen { get; internal set; }

    /// <summary>Температура 0..150 °C.</summary>
    public double Temperature { get; internal set; }

    /// <summary>Радиация 0..100.</summary>
    public double Radiation { get; internal set; }

    /// <summary>Интенсивность пожара 0..100.</summary>
    public double Fire { get; internal set; }

    /// <summary>Отсек перекрыт (изолирован от распространения).</summary>
    public bool Sealed { get; internal set; }

    /// <summary>Остаток временного экранирования после дозиметрии, секунды.</summary>
    public double ShieldingRemainingSeconds { get; internal set; }

    /// <summary>Отсек разрушен (целостность ≤ 0).</summary>
    public bool Destroyed => Integrity <= 0.0;

    internal CompartmentState Clone()
    {
        return new CompartmentState(Kind, Temperature)
        {
            Integrity = Integrity,
            Pressure = Pressure,
            Oxygen = Oxygen,
            Temperature = Temperature,
            Radiation = Radiation,
            Fire = Fire,
            Sealed = Sealed,
            ShieldingRemainingSeconds = ShieldingRemainingSeconds,
        };
    }
}
