using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Rover;

/// <summary>Вход управления ровером на один фиксированный тик.</summary>
/// <param name="Throttle">Газ −1..1 (назад/вперёд).</param>
/// <param name="Steer">Поворот −1..1 (влево/вправо).</param>
/// <param name="Brake">Тормоз 0..1.</param>
/// <param name="Headlights">Включить фары.</param>
/// <param name="Drill">Удерживать бур (добыча на стоянке).</param>
public readonly record struct RoverInput(
    double Throttle,
    double Steer,
    double Brake,
    bool Headlights,
    bool Drill)
{
    /// <summary>Нейтральный ввод: ровер стоит, фары и бур выключены.</summary>
    public static RoverInput Idle => new(0.0, 0.0, 0.0, false, false);

    /// <summary>Приводит оси к допустимым диапазонам; нечисловые значения заменяются нулём.</summary>
    public RoverInput Clamped()
    {
        double throttle = double.IsFinite(Throttle) ? Math.Clamp(Throttle, -1.0, 1.0) : 0.0;
        double steer = double.IsFinite(Steer) ? Math.Clamp(Steer, -1.0, 1.0) : 0.0;
        double brake = double.IsFinite(Brake) ? Math.Clamp(Brake, 0.0, 1.0) : 0.0;
        return new RoverInput(throttle, steer, brake, Headlights, Drill);
    }
}

/// <summary>
/// Контекст движения ровера: планета и посадочная площадка (локальные км сайта).
/// </summary>
/// <remarks>
/// Гравитация берётся из <see cref="PlanetData.Gravity"/>; если значение нечисловое или
/// неположительное — из <see cref="ScaleModelV2.PlanetSurfaceGravityG"/> по типу планеты.
/// </remarks>
public sealed class RoverContext
{
    /// <summary>Создаёт контекст для планеты и площадки.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="site">Посадочная площадка (начало локальных координат).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если направление сайта нулевое.</exception>
    public RoverContext(PlanetData planet, LandingSite site)
    {
        ArgumentNullException.ThrowIfNull(planet);
        if (site.Direction.Length <= 1e-12)
        {
            throw new ArgumentException("Направление посадочной площадки не может быть нулевым.", nameof(site));
        }

        Planet = planet;
        Site = site;
        double fallback = ScaleModelV2.PlanetSurfaceGravityG(planet.Type);
        double gravity = double.IsFinite(planet.Gravity) && planet.Gravity > 0.0 ? planet.Gravity : fallback;
        GravityG = double.IsFinite(gravity) && gravity > 0.0 ? Math.Clamp(gravity, 0.01, 10.0) : 1.0;
    }

    /// <summary>Данные планеты.</summary>
    public PlanetData Planet { get; }

    /// <summary>Посадочная площадка.</summary>
    public LandingSite Site { get; }

    /// <summary>Гравитация поверхности в единицах земной g (всегда положительна).</summary>
    public double GravityG { get; }

    /// <summary>Опорный радиус планеты, км.</summary>
    public double PlanetRadiusKm => ScaleModelV2.Planet(Planet.Type).RadiusKm;

    /// <summary>Можно ли садиться на планету (газовые гиганты не сажаются).</summary>
    public bool IsLandable => EnvironmentTable.IsLandable(Planet.Type);
}

/// <summary>Состояние ровера Phase 0 (не интегрировано в снимок мира).</summary>
public sealed class RoverState
{
    /// <summary>Максимальная прочность корпуса и износ инструмента, проценты.</summary>
    public const double MaxDurabilityPercent = 100.0;

    /// <summary>Создаёт начальное состояние ровера с базовыми характеристиками.</summary>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public RoverState(RoverConfig? config = null)
    {
        RoverConfig resolved = config ?? RoverConfig.Default;
        resolved.Validate();
        BatteryCapacity = resolved.GetBatteryCapacity(RoverUpgrade.None);
        BatteryCharge = BatteryCapacity;
        HullPercent = MaxDurabilityPercent;
        DrillDurabilityPercent = MaxDurabilityPercent;
        ToolEnergyMax = 0.0;
        ToolEnergy = 0.0;
        Upgrades = RoverUpgrade.None;
        Condition = RoverCondition.Normal;
        Cargo = new ItemContainer(StorageKind.Rover, resolved.BaseCargoSlots, resolved.BaseCargoMaxWeightKg);
    }

    /// <summary>Локальная координата X (восток), км.</summary>
    public double X { get; set; }

    /// <summary>Локальная координата Z (юг), км.</summary>
    public double Z { get; set; }

    /// <summary>Высота над уровнем сайта по рельефу, км (Y вверх).</summary>
    public double Y { get; set; }

    /// <summary>Курс 0..360° (0° — север, 90° — восток).</summary>
    public double HeadingDeg { get; set; }

    /// <summary>Продольная скорость, км/ч (отрицательная — задний ход).</summary>
    public double SpeedKmH { get; set; }

    /// <summary>Продольный наклон по курсу (в гору положителен), градусы.</summary>
    public double PitchDeg { get; set; }

    /// <summary>Поперечный крен (правый борт выше — положителен), градусы.</summary>
    public double RollDeg { get; set; }

    /// <summary>Текущий заряд батареи, ед.</summary>
    public double BatteryCharge { get; set; }

    /// <summary>Ёмкость батареи, ед.</summary>
    public double BatteryCapacity { get; set; }

    /// <summary>Прочность корпуса 0..100, проценты.</summary>
    public double HullPercent { get; set; } = MaxDurabilityPercent;

    /// <summary>Прочность буровой навески 0..100, проценты.</summary>
    public double DrillDurabilityPercent { get; set; } = MaxDurabilityPercent;

    /// <summary>Заряд буфера энергии инструмента (бура), ед.</summary>
    public double ToolEnergy { get; set; }

    /// <summary>Максимальный заряд буфера инструмента (0 — навеска не установлена), ед.</summary>
    public double ToolEnergyMax { get; set; }

    /// <summary>Установленные апгрейды (битовая маска).</summary>
    public RoverUpgrade Upgrades { get; set; }

    /// <summary>Текущее состояние/режим ровера.</summary>
    public RoverCondition Condition { get; set; } = RoverCondition.Normal;

    /// <summary>Накопленный прогресс текущего цикла добычи, секунды.</summary>
    public double DrillProgressSeconds { get; set; }

    /// <summary>Число завершённых циклов добычи (входит в производный номер узла).</summary>
    public int DrillCycleCount { get; set; }

    /// <summary>Время непрерывного буксования, секунды.</summary>
    public double StuckTimerSeconds { get; set; }

    /// <summary>Горели ли фары в последнем тике.</summary>
    public bool HeadlightsOn { get; set; }

    /// <summary>Грузовой отсек ровера (совместим с <see cref="ItemContainer"/> Phase 0).</summary>
    public ItemContainer Cargo { get; internal set; }

    /// <summary>Заряд батареи в процентах 0..100.</summary>
    public double BatteryPercent
    {
        get
        {
            if (!(BatteryCapacity > 0.0) || !double.IsFinite(BatteryCapacity) || !double.IsFinite(BatteryCharge))
            {
                return 0.0;
            }

            return Math.Clamp((BatteryCharge / BatteryCapacity) * 100.0, 0.0, 100.0);
        }
    }

    /// <summary>Скорость по модулю, км/ч.</summary>
    public double AbsoluteSpeedKmH => Math.Abs(SpeedKmH);

    /// <summary>Число слотов грузового отсека.</summary>
    public int CargoSlots => Cargo.CapacitySlots;

    /// <summary>Текущий вес груза, кг.</summary>
    public double CargoWeightKg => Cargo.WeightKg;

    /// <summary>Установлен ли указанный апгрейд (или все флаги маски).</summary>
    /// <param name="upgrade">Проверяемый апгрейд/маска.</param>
    public bool HasUpgrade(RoverUpgrade upgrade)
        => upgrade != RoverUpgrade.None && (Upgrades & upgrade) == upgrade;

    /// <summary>Горизонтальное расстояние от корабля/сайта, км.</summary>
    public double DistanceFromShipKm => Math.Sqrt((X * X) + (Z * Z));

    /// <summary>Создаёт глубокую копию состояния (включая грузовой отсек).</summary>
    public RoverState Clone()
    {
        var copy = new RoverState(new RoverConfig
        {
            BaseCargoSlots = Cargo.CapacitySlots,
            BaseCargoMaxWeightKg = Cargo.MaxWeightKg,
            BaseBatteryCapacity = BatteryCapacity,
        })
        {
            X = X,
            Z = Z,
            Y = Y,
            HeadingDeg = HeadingDeg,
            SpeedKmH = SpeedKmH,
            PitchDeg = PitchDeg,
            RollDeg = RollDeg,
            BatteryCharge = BatteryCharge,
            BatteryCapacity = BatteryCapacity,
            HullPercent = HullPercent,
            DrillDurabilityPercent = DrillDurabilityPercent,
            ToolEnergy = ToolEnergy,
            ToolEnergyMax = ToolEnergyMax,
            Upgrades = Upgrades,
            Condition = Condition,
            DrillProgressSeconds = DrillProgressSeconds,
            DrillCycleCount = DrillCycleCount,
            StuckTimerSeconds = StuckTimerSeconds,
            HeadlightsOn = HeadlightsOn,
            Cargo = new ItemContainer(StorageKind.Rover, Cargo.CapacitySlots, Cargo.MaxWeightKg),
        };

        for (int i = 0; i < Cargo.CapacitySlots; i++)
        {
            copy.Cargo.LoadSlot(i, Cargo.GetSlot(i));
        }

        return copy;
    }
}

/// <summary>Результат операции ровера (апгрейд, ремонт, восстановление, зарядка, бур).</summary>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (для успеха — <see cref="RoverErrorCode.None"/>).</param>
/// <param name="Message">Русский текст причины/сообщения (пустой при успехе без сообщения).</param>
/// <param name="ItemId">Идентификатор добытого ресурса (для бура) или −1.</param>
/// <param name="Amount">Количество добытого/использованного (ремкомплекты) или 0.</param>
/// <param name="Delta">Изменение энергии/заряда (для зарядки) или 0.</param>
/// <param name="Progress01">Прогресс текущего цикла добычи 0..1.</param>
/// <param name="CycleCompleted">Завершён ли цикл добычи в этом вызове.</param>
public sealed record RoverResult(
    bool Success,
    RoverErrorCode Code,
    string Message,
    int ItemId = -1,
    int Amount = 0,
    double Delta = 0.0,
    double Progress01 = 0.0,
    bool CycleCompleted = false)
{
    /// <summary>Создаёт успешный результат.</summary>
    public static RoverResult Ok(
        int itemId = -1,
        int amount = 0,
        double delta = 0.0,
        double progress01 = 0.0,
        bool cycleCompleted = false,
        string message = "")
        => new(true, RoverErrorCode.None, message, itemId, amount, delta, progress01, cycleCompleted);

    /// <summary>Создаёт отказ с кодом и русским текстом причины.</summary>
    public static RoverResult Fail(RoverErrorCode code, string message, double progress01 = 0.0)
        => new(false, code, message, -1, 0, 0.0, progress01, false);
}

/// <summary>Итог одного фиксированного тика ровера.</summary>
/// <param name="Valid">Был ли тик применён (ложно для газового гиганта).</param>
/// <param name="Condition">Состояние ровера после тика.</param>
/// <param name="SpeedKmH">Скорость после тика, км/ч.</param>
/// <param name="BatteryCharge">Заряд батареи после тика, ед.</param>
/// <param name="BatteryUsed">Израсходовано батареи за тик (без учёта рекуперации), ед.</param>
/// <param name="BatteryRegen">Восстановлено рекуперацией на спуске, ед.</param>
/// <param name="DistanceKm">Пройденное за тик расстояние по модулю, км.</param>
/// <param name="SlopeDeg">Уклон в новой точке, градусы.</param>
/// <param name="PitchDeg">Продольный наклон, градусы.</param>
/// <param name="RollDeg">Поперечный крен, градусы.</param>
/// <param name="TerrainHeightKm">Высота рельефа относительно сайта, км.</param>
/// <param name="SlopeSpeedLimitKmH">Ограничение скорости на склоне, км/ч.</param>
/// <param name="HeadlightsOn">Горели ли фары в этом тике.</param>
/// <param name="HeadlightRangeMeters">Радиус света фар, м (0 — выключены).</param>
/// <param name="BoundaryReached">Достигнута ли граница участка.</param>
/// <param name="AtShip">Находится ли ровер в зоне возврата к кораблю.</param>
/// <param name="RolloverTriggered">Произошло ли опрокидывание в этом тике.</param>
/// <param name="Stuck">Находится ли ровер в состоянии «застрял».</param>
/// <param name="Drill">Результат работы бура в этом тике.</param>
/// <param name="Message">Текст события/отказа (пустой, если всё штатно).</param>
public sealed record RoverStepResult(
    bool Valid,
    RoverCondition Condition,
    double SpeedKmH,
    double BatteryCharge,
    double BatteryUsed,
    double BatteryRegen,
    double DistanceKm,
    double SlopeDeg,
    double PitchDeg,
    double RollDeg,
    double TerrainHeightKm,
    double SlopeSpeedLimitKmH,
    bool HeadlightsOn,
    double HeadlightRangeMeters,
    bool BoundaryReached,
    bool AtShip,
    bool RolloverTriggered,
    bool Stuck,
    RoverResult Drill,
    string Message)
{
    /// <summary>Создаёт недействительный результат (состояние не менялось).</summary>
    /// <param name="message">Причина отказа.</param>
    public static RoverStepResult Invalid(string message)
        => new(
            false,
            RoverCondition.Normal,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            false,
            0.0,
            false,
            false,
            false,
            false,
            RoverResult.Fail(RoverErrorCode.NotLandable, message),
            message);
}
