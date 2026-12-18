using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Rover.Planets;

/// <summary>
/// Состояние ровера на конкретной планете: выгрузка, накопленная пыль, глубина бурения,
/// экспозиция опасностям и биомные навески. Оборачивает базовый <see cref="RoverState"/>,
/// не меняя его правил и сохранения Phase 0.
/// </summary>
/// <remarks>
/// <para>
/// Экземпляр создаётся через <see cref="Create"/>; изменять игровые поля снаружи нельзя —
/// только детерминированными операциями <see cref="RoverPlanetRules"/> (выгрузка, тик, возврат,
/// установка навески, очистка). Это тот же принцип «UI шлёт намерение — мир решает», что и в
/// остальной симуляции.
/// </para>
/// <para>
/// «Выгружен» (<see cref="Deployed"/>) — управляемое состояние в общей сцене мира: ровер
/// остаётся на поверхности у якоря площадки, а не переносится в отдельный уровень.
/// </para>
/// </remarks>
public sealed class RoverPlanetState
{
    /// <summary>Максимальная запылённость (доля 0..1).</summary>
    public const double MaxDustLoad01 = 1.0;

    /// <summary>Максимальное число циклов бурения, сохраняемое в состоянии.</summary>
    public const int MaxBurrowCycles = 1_000_000_000;

    private RoverPlanetState(PlanetType planetType, ulong siteSeed, RoverState rover)
    {
        PlanetType = planetType;
        SiteSeed = siteSeed;
        Rover = rover;
    }

    /// <summary>Тип планеты, на которой находится (или последней была) машина.</summary>
    public PlanetType PlanetType { get; internal set; }

    /// <summary>Сид посадочной площадки (источник детерминизма опасностей и пыли).</summary>
    public ulong SiteSeed { get; internal set; }

    /// <summary>Базовое состояние ровера Phase 0 (координаты, батарея, груз, апгрейды, бур).</summary>
    public RoverState Rover { get; }

    /// <summary>Выгружен ли ровер на поверхность (иначе — в ангаре у корабля).</summary>
    public bool Deployed { get; internal set; }

    /// <summary>Установленные биомные навески (битовая маска <see cref="RoverPlanetKit"/>).</summary>
    public RoverPlanetKit Kits { get; internal set; }

    /// <summary>Текущая запылённость 0..1 (растёт с пробегом, бурением и пыльными опасностями).</summary>
    public double DustLoad01 { get; internal set; }

    /// <summary>Глубина бурения в текущей точке, метры.</summary>
    public double BurrowDepthMeters { get; internal set; }

    /// <summary>Число завершённых циклов бурения в текущей точке.</summary>
    public int BurrowCycles { get; internal set; }

    /// <summary>Суммарное время под активными опасностями биома, секунды (за всё время службы).</summary>
    public double HazardExposureSeconds { get; internal set; }

    /// <summary>Внутренние часы состояния ровера, секунды (вход детерминированной волны опасностей).</summary>
    public double ElapsedSeconds { get; internal set; }

    /// <summary>Профиль текущего биома.</summary>
    public RoverPlanetProfile Profile => RoverPlanetCatalog.Get(PlanetType);

    /// <summary>Запылённость в процентах 0..100.</summary>
    public double DustPercent => Math.Clamp(DustLoad01, 0.0, MaxDustLoad01) * 100.0;

    /// <summary>Глубина бурения в сантиметрах.</summary>
    public double BurrowDepthCm => Math.Max(0.0, BurrowDepthMeters) * 100.0;

    /// <summary>
    /// Создаёт состояние ровера для планеты (по умолчанию — в ангаре, не выгружен).
    /// </summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="siteSeed">Сид площадки для детерминированных опасностей.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <param name="rover">Готовое состояние ровера; <see langword="null"/> — создать новое.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты не сажается.</exception>
    public static RoverPlanetState Create(
        PlanetType planetType,
        ulong siteSeed = 0UL,
        RoverConfig? config = null,
        RoverState? rover = null)
    {
        if (!RoverPlanetCatalog.IsLandable(planetType))
        {
            throw new ArgumentOutOfRangeException(
                nameof(planetType),
                planetType,
                "Ровер нельзя разместить на планете, где посадка запрещена.");
        }

        return new RoverPlanetState(planetType, siteSeed, rover ?? new RoverState(config));
    }

    /// <summary>Создаёт состояние для планеты из контекста (планета + площадка).</summary>
    /// <param name="context">Контекст планеты и посадочной площадки.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если планета не сажается.</exception>
    public static RoverPlanetState CreateForContext(RoverContext context, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Create(context.Planet.Type, context.Site.Seed, config);
    }

    /// <summary>
    /// Создаёт глубокую копию состояния (ровер и груз копируются, связь с оригиналом теряется).
    /// </summary>
    public RoverPlanetState Clone()
    {
        RoverPlanetState copy = new(PlanetType, SiteSeed, Rover.Clone())
        {
            Deployed = Deployed,
            Kits = Kits,
            DustLoad01 = DustLoad01,
            BurrowDepthMeters = BurrowDepthMeters,
            BurrowCycles = BurrowCycles,
            HazardExposureSeconds = HazardExposureSeconds,
            ElapsedSeconds = ElapsedSeconds,
        };
        return copy;
    }
}