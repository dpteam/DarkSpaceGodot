namespace DarkSpace.Core.Simulation.Missions;

/// <summary>Тип контракта смены «Смена».</summary>
public enum MissionType
{
    /// <summary>Доставка виртуального груза на планету и возврат за расчётом.</summary>
    Delivery = 0,

    /// <summary>Разведка: снять показания в зоне сканирования планеты (или сесть на неё).</summary>
    Survey = 1,

    /// <summary>Снабжение: купить товар на станции, доставить его на планету и вернуться.</summary>
    Supply = 2,
}
