using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Surface;

/// <summary>Тип грунта под ногами колобка: определяет тембр шага, пыль/брызги и громкость.</summary>
public enum SurfaceGroundKind
{
    /// <summary>Камень/порода (каменистые, вулканические, токсичные и экзотические миры).</summary>
    Stone = 0,

    /// <summary>Песок/пыль (пустынные миры, дюны).</summary>
    Sand = 1,

    /// <summary>Лёд и наст (ледяные миры).</summary>
    Ice = 2,

    /// <summary>Трава/мох (джунглевые и океанические миры).</summary>
    Grass = 3,

    /// <summary>Вода (мелководье и разливы на мирах с океаном).</summary>
    Water = 4,

    /// <summary>Металл посадочной плиты (площадка и её окрестности).</summary>
    Metal = 5,

    /// <summary>Лава/расплав: горячо, шаг опасен (вулканические миры).</summary>
    Lava = 6,

    /// <summary>Кислота/токсичный разлив (токсичные и радиоактивные миры).</summary>
    Acid = 7,
}

/// <summary>
/// Чистое детерминированное определение типа грунта в точке участка по типу планеты, жидкости,
/// высоте рельефа и посадочной плите. Используется шагами (тембр/громкость), эффектами
/// (пыль/брызги/искры) и моделью шума/скрытности. Без Godot, без времени и без
/// <see cref="System.Random"/>.
/// </summary>
public static class SurfaceGroundModel
{
    /// <summary>Зазор над уровнем жидкости, ниже которого грунт считается жидким (мелководье), метры.</summary>
    public const double ShallowWaterDepthMeters = 0.05;

    /// <summary>Множитель громкости шага/шума для типа грунта (1.0 — камень).</summary>
    /// <param name="kind">Тип грунта.</param>
    public static double LoudnessFactor(SurfaceGroundKind kind) => kind switch
    {
        SurfaceGroundKind.Metal => 1.25,
        SurfaceGroundKind.Ice => 1.05,
        SurfaceGroundKind.Water => 1.35,
        SurfaceGroundKind.Acid => 1.30,
        SurfaceGroundKind.Lava => 1.45,
        SurfaceGroundKind.Grass => 0.72,
        SurfaceGroundKind.Sand => 0.66,
        _ => 1.0,
    };

    /// <summary>Опасен ли грунт для скафандра (лава/кислота): быстрый шаг поднимает риск.</summary>
    /// <param name="kind">Тип грунта.</param>
    public static bool IsHazardous(SurfaceGroundKind kind)
        => kind is SurfaceGroundKind.Lava or SurfaceGroundKind.Acid;

    /// <summary>Даёт ли грунт брызги (вода/кислота) вместо пыли.</summary>
    /// <param name="kind">Тип грунта.</param>
    public static bool IsSplash(SurfaceGroundKind kind)
        => kind is SurfaceGroundKind.Water or SurfaceGroundKind.Acid;

    /// <summary>Даёт ли грунт пыль/снежную взвесь при беге.</summary>
    /// <param name="kind">Тип грунта.</param>
    public static bool IsDusty(SurfaceGroundKind kind)
        => kind is SurfaceGroundKind.Sand or SurfaceGroundKind.Stone or SurfaceGroundKind.Grass;

    /// <summary>Короткое русское название грунта для HUD («лёд», «плита», «лава»).</summary>
    /// <param name="kind">Тип грунта.</param>
    public static string Title(SurfaceGroundKind kind) => kind switch
    {
        SurfaceGroundKind.Metal => "плита",
        SurfaceGroundKind.Ice => "лёд",
        SurfaceGroundKind.Sand => "песок",
        SurfaceGroundKind.Grass => "трава",
        SurfaceGroundKind.Water => "вода",
        SurfaceGroundKind.Lava => "лава",
        SurfaceGroundKind.Acid => "кислота",
        _ => "порода",
    };

    /// <summary>
    /// Тип грунта в локальной точке участка. Внутри посадочной плиты — металл; ниже уровня
    /// жидкости (мелководье/разлив) — вода/лава/кислота этой планеты; иначе — по типу планеты.
    /// </summary>
    /// <param name="layout">Участок поверхности.</param>
    /// <param name="x">Локальная координата X, метры.</param>
    /// <param name="z">Локальная координата Z, метры.</param>
    public static SurfaceGroundKind KindAt(SurfaceLayout layout, double x, double z)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!double.IsFinite(x) || !double.IsFinite(z))
        {
            return SurfaceGroundKind.Stone;
        }

        double radius = Math.Sqrt((x * x) + (z * z));
        if (radius <= layout.PadRadiusMeters)
        {
            return SurfaceGroundKind.Metal;
        }

        if (layout.Liquid != SurfaceLiquid.None
            && layout.HeightAt(x, z) <= layout.LiquidLevelMeters + ShallowWaterDepthMeters)
        {
            return layout.Liquid switch
            {
                SurfaceLiquid.Water => SurfaceGroundKind.Water,
                SurfaceLiquid.Lava => SurfaceGroundKind.Lava,
                SurfaceLiquid.Acid => SurfaceGroundKind.Acid,
                _ => SurfaceGroundKind.Stone,
            };
        }

        return KindForPlanet(layout.PlanetType, layout.SiteKind);
    }

    /// <summary>Тип грунта по типу планеты и типу площадки (без учёта жидкости и плиты).</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="siteKind">Тип посадочной площадки.</param>
    public static SurfaceGroundKind KindForPlanet(PlanetType planetType, LandingSiteKind siteKind)
    {
        if (siteKind == LandingSiteKind.Pad)
        {
            return SurfaceGroundKind.Metal;
        }

        return planetType switch
        {
            PlanetType.Ice => SurfaceGroundKind.Ice,
            PlanetType.Desert => SurfaceGroundKind.Sand,
            PlanetType.Jungle or PlanetType.Oceanic => SurfaceGroundKind.Grass,
            _ => SurfaceGroundKind.Stone,
        };
    }
}