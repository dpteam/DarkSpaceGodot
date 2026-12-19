namespace DarkSpace.Core.Seamless;

/// <summary>
/// Непрерывная фаза реального полёта в атмосфере (Phase 1B): от орбитального коридора через вход,
/// снижение, заход, выравнивание и касание до посадки, взлёта и возврата в космос.
/// </summary>
/// <remarks>
/// Фаза — подсказка для HUD: она выводится из физического состояния
/// (<see cref="AtmosphericFlightState.AltitudeKm"/>, вертикальной скорости, контакта с грунтом и флага
/// ухода на второй круг), а не задаёт его. Поэтому прерывание, второй круг и повторный заход не
/// создают «телепортов»: числовые поля состояния остаются непрерывными.
/// </remarks>
public enum AtmosphericFlightPhase
{
    /// <summary>Выше границы атмосферы (или выше коридора входа): полёт в космосе.</summary>
    Orbital = 0,

    /// <summary>Вход в атмосферу: плазменная засветка, нагрев обшивки, первое торможение.</summary>
    Entry = 1,

    /// <summary>Атмосферный полёт: управляемый самолётный спуск под горизонтом планеты.</summary>
    Descent = 2,

    /// <summary>Заход на посадку: малая высота, площадка в поле зрения.</summary>
    Approach = 3,

    /// <summary>Выравнивание перед касанием (малая высота, гашение вертикальной скорости).</summary>
    Flare = 4,

    /// <summary>Касание: грунт под корпусом, идёт торможение по поверхности.</summary>
    Touchdown = 5,

    /// <summary>Корабль стоит на поверхности.</summary>
    Landed = 6,

    /// <summary>Отрыв от поверхности: тяга превысила вес, корабль в воздухе у самой земли.</summary>
    Takeoff = 7,

    /// <summary>Набор высоты после взлёта до границы атмосферы.</summary>
    Ascent = 8,

    /// <summary>Уход на второй круг: прерванный заход с набором высоты.</summary>
    GoAround = 9,

    /// <summary>Разрушение: перегрев корпуса или удар о грунт выше предела.</summary>
    Crashed = 10,
}

/// <summary>Помощники по фазам атмосферного полёта: предикаты и русские подписи для HUD.</summary>
public static class AtmosphericFlightPhases
{
    /// <summary>Корабль в воздухе (не касается грунта и не разрушен).</summary>
    /// <param name="phase">Фаза полёта.</param>
    public static bool IsAirborne(AtmosphericFlightPhase phase)
        => phase is AtmosphericFlightPhase.Orbital or AtmosphericFlightPhase.Entry
            or AtmosphericFlightPhase.Descent or AtmosphericFlightPhase.Approach
            or AtmosphericFlightPhase.Flare or AtmosphericFlightPhase.Takeoff
            or AtmosphericFlightPhase.Ascent or AtmosphericFlightPhase.GoAround;

    /// <summary>Корабль на грунте (касание или стоянка).</summary>
    /// <param name="phase">Фаза полёта.</param>
    public static bool IsGrounded(AtmosphericFlightPhase phase)
        => phase is AtmosphericFlightPhase.Touchdown or AtmosphericFlightPhase.Landed;

    /// <summary>Полёт закончен (посадка выполнена или корабль разрушен).</summary>
    /// <param name="phase">Фаза полёта.</param>
    public static bool IsFinished(AtmosphericFlightPhase phase)
        => phase is AtmosphericFlightPhase.Landed or AtmosphericFlightPhase.Crashed;

    /// <summary>Русская подпись фазы для HUD (верхний регистр, без диакритики).</summary>
    /// <param name="phase">Фаза полёта.</param>
    public static string Describe(AtmosphericFlightPhase phase) => phase switch
    {
        AtmosphericFlightPhase.Orbital => "ОРБИТА",
        AtmosphericFlightPhase.Entry => "ВХОД В АТМОСФЕРУ",
        AtmosphericFlightPhase.Descent => "АТМОСФЕРНЫЙ ПОЛЁТ",
        AtmosphericFlightPhase.Approach => "ЗАХОД НА ПОСАДКУ",
        AtmosphericFlightPhase.Flare => "ВЫРАВНИВАНИЕ",
        AtmosphericFlightPhase.Touchdown => "КАСАНИЕ",
        AtmosphericFlightPhase.Landed => "НА ПОВЕРХНОСТИ",
        AtmosphericFlightPhase.Takeoff => "ОТРЫВ",
        AtmosphericFlightPhase.Ascent => "НАБОР ВЫСОТЫ",
        AtmosphericFlightPhase.GoAround => "ВТОРОЙ КРУГ",
        AtmosphericFlightPhase.Crashed => "КОРПУС РАЗРУШЕН",
        _ => "ПОЛЁТ",
    };

    /// <summary>Индекс для сортировки/отображения прогресса захода (0 — космос, 10 — разрушение).</summary>
    /// <param name="phase">Фаза полёта.</param>
    public static int Order(AtmosphericFlightPhase phase) => (int)phase;
}