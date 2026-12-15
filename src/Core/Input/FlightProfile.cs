using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Input;

/// <summary>Профиль управления и физики, выбираемый перед запуском игры.</summary>
public enum FlightProfile
{
    /// <summary>Полёт вдоль продольной оси корабля с ограничением скорости.</summary>
    ClassicElite = 0,

    /// <summary>Инерционный полёт с независимой тягой по трём локальным осям.</summary>
    Frontier6DOF = 1,
}

/// <summary>Связь пользовательского профиля с моделью движения корабля.</summary>
public static class FlightProfileExtensions
{
    /// <summary>Возвращает режим симуляции. Неизвестные значения сохраняют классическую модель.</summary>
    public static FlightMode ToFlightMode(this FlightProfile profile) =>
        profile == FlightProfile.Frontier6DOF ? FlightMode.Newtonian : FlightMode.EliteAligned;
}
