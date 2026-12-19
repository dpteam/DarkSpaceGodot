using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Мгновенное состояние реального полёта в атмосфере (Phase 1B): всё, что нужно представлению,
/// HUD и тестам непрерывности, одним неизменяемым значением.
/// </summary>
/// <remarks>
/// Координаты — планетоцентрические километры в той же системе, что и симуляция
/// (<see cref="PositionKm"/> = направление × расстояние до центра). Плоские смещения
/// <see cref="EastKm"/>/<see cref="NorthKm"/> отсчитываются в касательной плоскости площадки, поэтому
/// «куда летим относительно площадки» не зависит от вращения планеты.
/// </remarks>
public readonly record struct AtmosphericFlightState
{
    /// <summary>Время полёта от начала сессии, с (сумма фиксированных шагов).</summary>
    public double TimeSeconds { get; init; }

    /// <summary>Число выполненных фиксированных шагов (детерминированный счётчик).</summary>
    public long Steps { get; init; }

    /// <summary>Фаза-подсказка для HUD (числовые поля непрерывны независимо от фазы).</summary>
    public AtmosphericFlightPhase Phase { get; init; }

    /// <summary>Планетоцентрическая позиция, км (<see cref="Direction"/> × <see cref="CenterRadiusKm"/>).</summary>
    public Vector3D PositionKm { get; init; }

    /// <summary>Единичное направление от центра планеты к кораблю.</summary>
    public Vector3D Direction { get; init; }

    /// <summary>Единичное направление носа корабля в планетоцентрических координатах.</summary>
    public Vector3D Forward { get; init; }

    /// <summary>Единичный «верх» корабля (для крена камеры и подъёмной силы) в планетоцентрических координатах.</summary>
    public Vector3D ShipUp { get; init; }

    /// <summary>Высота над рельефом в текущей точке, км (0 — корабль на грунте).</summary>
    public double AltitudeKm { get; init; }

    /// <summary>Высота рельефа над опорной сферой R в текущей точке, км.</summary>
    public double TerrainElevationKm { get; init; }

    /// <summary>Радиус поверхности (R + рельеф) в текущей точке, км.</summary>
    public double SurfaceRadiusKm { get; init; }

    /// <summary>Расстояние от центра планеты, км.</summary>
    public double CenterRadiusKm { get; init; }

    /// <summary>Широта подспутниковой точки, градусы.</summary>
    public double LatitudeDeg { get; init; }

    /// <summary>Долгота подспутниковой точки, градусы.</summary>
    public double LongitudeDeg { get; init; }

    /// <summary>Смещение на восток от посадочной площадки, км.</summary>
    public double EastKm { get; init; }

    /// <summary>Смещение на север от посадочной площадки, км.</summary>
    public double NorthKm { get; init; }

    /// <summary>Горизонтальное расстояние до площадки, км.</summary>
    public double DistanceToSiteKm { get; init; }

    /// <summary>Полная скорость, км/с.</summary>
    public double SpeedKmPerSec { get; init; }

    /// <summary>Полная скорость, м/с.</summary>
    public double SpeedMps { get; init; }

    /// <summary>Вертикальная скорость (положительная — снижение), м/с.</summary>
    public double VerticalSpeedMps { get; init; }

    /// <summary>Горизонтальная скорость, м/с.</summary>
    public double HorizontalSpeedMps { get; init; }

    /// <summary>Угол траектории: +90° — отвесно вниз, 0° — горизонтально, −90° — вверх.</summary>
    public double FlightPathAngleDeg { get; init; }

    /// <summary>Тангаж относительно местного горизонта, градусы (+ нос вверх).</summary>
    public double PitchDeg { get; init; }

    /// <summary>Крен относительно местной вертикали, градусы (+ правый крен, как в RotateCommand).</summary>
    public double BankDeg { get; init; }

    /// <summary>Курс относительно севера, градусы (0 — север, 90 — восток).</summary>
    public double HeadingDeg { get; init; }

    /// <summary>Плотность атмосферы на высоте, кг/м³.</summary>
    public double DensityKgM3 { get; init; }

    /// <summary>Статическое давление, кПа.</summary>
    public double PressureKPa { get; init; }

    /// <summary>Температура газа, К.</summary>
    public double TemperatureK { get; init; }

    /// <summary>Атмосферный слой высоты.</summary>
    public AtmosphereLayerKind Layer { get; init; }

    /// <summary>Корабль ниже границы атмосферы.</summary>
    public bool InAtmosphere { get; init; }

    /// <summary>Скоростной напор, кПа.</summary>
    public double DynamicPressureKPa { get; init; }

    /// <summary>Тепловой поток входа, Вт/м².</summary>
    public double HeatFluxWPerM2 { get; init; }

    /// <summary>Аэродинамическое торможение, м/с².</summary>
    public double DecelerationMps2 { get; init; }

    /// <summary>Перегрузка от торможения и тяги, g.</summary>
    public double GForce { get; init; }

    /// <summary>Турбулентность [0, 1].</summary>
    public double Turbulence01 { get; init; }

    /// <summary>Плазменная засветка [0, 1].</summary>
    public double PlasmaGlow01 { get; init; }

    /// <summary>Температура обшивки, К.</summary>
    public double HullTemperatureK { get; init; }

    /// <summary>Целостность корпуса [0, 1].</summary>
    public double HullIntegrity01 { get; init; }

    /// <summary>Остаток аблятора, кг.</summary>
    public double AblatorMassKg { get; init; }

    /// <summary>Тепловой поток выше предела обшивки (идёт урон/абляция).</summary>
    public bool IsOverheated { get; init; }

    /// <summary>Корабль разрушен (перегрев или удар о грунт).</summary>
    public bool IsDestroyed { get; init; }

    /// <summary>Корабль касается грунта (касание/стоянка/разгон по поверхности).</summary>
    public bool OnGround { get; init; }

    /// <summary>Активен уход на второй круг.</summary>
    public bool IsGoAround { get; init; }

    /// <summary>Целевая высота ухода на второй круг, км.</summary>
    public double GoAroundTargetKm { get; init; }

    /// <summary>Текущая тяга [0, 1] (для HUD и звука).</summary>
    public double Throttle01 { get; init; }

    /// <summary>Текущее положение тормозных щитков [0, 1].</summary>
    public double Airbrake01 { get; init; }

    /// <summary>Вертикальная перегрузка от турбулентности [−1, 1] (тряска HUD/камеры).</summary>
    public double BuffetUp { get; init; }

    /// <summary>Боковая перегрузка от турбулентности [−1, 1].</summary>
    public double BuffetRight { get; init; }

    /// <summary>Скорость последнего касания грунта, м/с (0 — касаний не было).</summary>
    public double TouchdownSpeedMps { get; init; }

    /// <summary>Радиус видимой/стримящейся земли по LOD, км (0 — земля не видна).</summary>
    public double TerrainVisibleRadiusKm { get; init; }

    /// <summary>Полоса LOD земли (0 — самая детальная).</summary>
    public int TerrainLodBand { get; init; }

    /// <summary>Число полос LOD земли в политике.</summary>
    public int TerrainLodBandCount { get; init; }

    /// <summary>Непрерывная детализация земли [0, 1] (1 — максимальная).</summary>
    public double TerrainDetail01 { get; init; }

    /// <summary>Сколько чанков земли держит бюджет в текущей полосе.</summary>
    public int TerrainChunkCount { get; init; }
}