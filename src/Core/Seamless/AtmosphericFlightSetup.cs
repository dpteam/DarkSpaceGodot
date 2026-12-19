using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Параметры сессии реального полёта в атмосфере: планета, площадка, стартовое состояние и
/// тюнинг модели. Всё — чистые данные, без движка, времени реального мира и ГПСЧ.
/// </summary>
/// <remarks>
/// Стартовое состояние по умолчанию — планирующий вход: высота
/// <see cref="StartAltitudeKm"/> над рельефом, вертикальная скорость
/// <see cref="StartVerticalSpeedMps"/> вниз и горизонтальная <see cref="StartHorizontalSpeedMps"/>
/// в сторону курса площадки. Ориентация строится по вектору скорости (нос по потоку, крылья в
/// горизонт), поэтому первый кадр совпадает с заходом, а не «падает камнем».
/// </remarks>
public sealed record AtmosphericFlightSetup
{
    /// <summary>Планета, над которой идёт полёт (сид рельефа, тип, гравитация).</summary>
    public required PlanetData Planet { get; init; }

    /// <summary>Посадочная площадка (направление, курс, высота рельефа, сид).</summary>
    public required LandingSite Site { get; init; }

    /// <summary>Радиус опорной сферы планеты, км (&gt; 0); 0 — взять из <c>ScaleModelV2</c>.</summary>
    public double PlanetRadiusKm { get; init; }

    /// <summary>Профиль атмосферы; <see langword="null"/> — из данных планеты.</summary>
    public AtmosphereProfile? Atmosphere { get; init; }

    /// <summary>Профиль корабля (масса, парусность, теплозащита); <see langword="null"/> — по умолчанию.</summary>
    public ShipAtmosphereProfile? Ship { get; init; }

    /// <summary>
    /// Производный сид турбулентности/порывов. Не влияет на <c>SimulationSnapshot</c> и golden:
    /// это отдельный сид представления (обычно сид планеты + сид площадки).
    /// </summary>
    public ulong Seed { get; init; }

    /// <summary>Стартовая высота над рельефом, км (≥ 0).</summary>
    public double StartAltitudeKm { get; init; } = 25.0;

    /// <summary>Стартовая вертикальная скорость снижения, м/с (≥ 0).</summary>
    public double StartVerticalSpeedMps { get; init; } = 60.0;

    /// <summary>Стартовая горизонтальная скорость, м/с (≥ 0).</summary>
    public double StartHorizontalSpeedMps { get; init; } = 150.0;

    /// <summary>Стартовый курс, градусы относительно севера; NaN — курс площадки.</summary>
    public double StartHeadingDeg { get; init; } = double.NaN;

    /// <summary>Максимальное ускорение маршевого двигателя, м/с²; 0 — авто (1.35·g, 8…60).</summary>
    public double MaxThrustAccelMps2 { get; init; }

    /// <summary>Предельная перегрузка от подъёмной силы, g (защита от «реактивного планера»).</summary>
    public double MaxLiftAccelG { get; init; } = 3.0;

    /// <summary>Площадь несущих поверхностей для подъёмной силы, м².</summary>
    public double LiftAreaM2 { get; init; } = 18.0;

    /// <summary>Коэффициент подъёмной силы (0 — чисто баллистический вход).</summary>
    public double LiftCoefficient { get; init; } = 0.55;

    /// <summary>Скорость тангажа, градусы/с.</summary>
    public double MaxPitchRateDegPerSec { get; init; } = 40.0;

    /// <summary>Скорость рыскания, градусы/с.</summary>
    public double MaxYawRateDegPerSec { get; init; } = 18.0;

    /// <summary>Скорость крена, градусы/с.</summary>
    public double MaxRollRateDegPerSec { get; init; } = 85.0;

    /// <summary>Амплитуда порывов турбулентности, м/с² (при <see cref="AtmosphericFlightState.Turbulence01"/> = 1).</summary>
    public double TurbulenceAccelMps2 { get; init; } = 2.6;

    /// <summary>Предельная скорость касания, м/с: выше — корпус разрушается.</summary>
    public double MaxTouchdownSpeedMps { get; init; } = 32.0;

    /// <summary>Торможение о грунт, 1/с (гасит горизонтальную скорость на поверхности).</summary>
    public double GroundFrictionPerSec { get; init; } = 5.0;

    /// <summary>Выравнивание крыльев в горизонт без ввода крена, 1/с (0 — выключено).</summary>
    public double LevelAssistPerSec { get; init; } = 0.9;

    /// <summary>Дополнительное сопротивление тормозных щитков (множитель к аэродинамическому).</summary>
    public double AirbrakeDragFactor { get; init; } = 1.8;

    /// <summary>Целевая высота второго круга по умолчанию, км.</summary>
    public double GoAroundAltitudeKm { get; init; } = 2.5;

    /// <summary>Высота (над рельефом), выше которой фаза — <see cref="AtmosphericFlightPhase.Entry"/>, км.</summary>
    public double EntryTopAltitudeKm { get; init; } = 20.0;

    /// <summary>Высота, ниже которой начинается заход на посадку, км.</summary>
    public double ApproachAltitudeKm { get; init; } = 1.2;

    /// <summary>Высота выравнивания перед касанием, км.</summary>
    public double FlareAltitudeKm { get; init; } = 0.06;

    /// <summary>Диапазон видимости земли на километр высоты (для LOD/стриминга террейна).</summary>
    public double TerrainViewFactor { get; init; } = 8.0;

    /// <summary>Масштаб качества LOD земли (1 — как в <see cref="SeamlessTerrainLodPolicy.Default"/>).</summary>
    public double TerrainLodDistanceScale { get; init; } = 1.0;

    /// <summary>Радиус опорной сферы с учётом значения по умолчанию из <c>ScaleModelV2</c>.</summary>
    public double ResolvedPlanetRadiusKm()
        => double.IsFinite(PlanetRadiusKm) && PlanetRadiusKm > 0.0
            ? PlanetRadiusKm
            : ScaleModelV2.Planet(Planet.Type).RadiusKm;

    /// <summary>Профиль атмосферы с учётом значения по умолчанию и клампов.</summary>
    public AtmosphereProfile ResolvedAtmosphere()
        => (Atmosphere ?? AtmosphereProfile.FromPlanet(Planet)).Clamped();

    /// <summary>Профиль корабля с клампами (масса, площади и коэффициенты в разумных пределах).</summary>
    public ShipAtmosphereProfile ResolvedShip() => (Ship ?? ShipAtmosphereProfile.Default).Clamped();

    /// <summary>Ускорение свободного падения у поверхности, м/с² (из профиля атмосферы/планеты).</summary>
    public double ResolvedSurfaceGravityMps2() => ResolvedAtmosphere().SurfaceGravityMps2;

    /// <summary>Максимальное ускорение тяги с учётом авто-значения (1.35·g, 8…60 м/с²).</summary>
    public double ResolvedMaxThrustAccelMps2()
    {
        double g = ResolvedSurfaceGravityMps2();
        return double.IsFinite(MaxThrustAccelMps2) && MaxThrustAccelMps2 > 0.0
            ? Math.Clamp(MaxThrustAccelMps2, 1.0, 400.0)
            : Math.Clamp(1.35 * g, 8.0, 60.0);
    }
}
