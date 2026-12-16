using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Landing;

/// <summary>Биом посадочной площадки, определяющий визуальный стиль поверхности и 2D-пейзажа касания.</summary>
public enum LandingBiome
{
    /// <summary>Океанический мир (вода, зелёная суша).</summary>
    Oceanic = 0,

    /// <summary>Джунгли (леса и вода).</summary>
    Jungle = 1,

    /// <summary>Вулканический мир (лава, пепел).</summary>
    Volcanic = 2,

    /// <summary>Пустыня (песок, дюны).</summary>
    Desert = 3,

    /// <summary>Ледяной мир (снег и лёд).</summary>
    Ice = 4,

    /// <summary>Каменистый/бесплодный мир.</summary>
    Rocky = 5,

    /// <summary>Экзотический мир (кристаллы/фиолетовая флора).</summary>
    Exotic = 6,

    /// <summary>Токсичный мир (кислота, зелёный туман).</summary>
    Toxic = 7,

    /// <summary>Радиоактивный мир (кислота/свечение).</summary>
    Radioactive = 8,
}

/// <summary>Семейство 2D-шейдера пейзажа касания (<c>landing_*_terrain.gdshader</c>).</summary>
public enum LandingTerrainVisual
{
    /// <summary>Берег/океан: <c>landing_coast_terrain.gdshader</c>.</summary>
    Coast = 0,

    /// <summary>Лес: <c>landing_forest_terrain.gdshader</c>.</summary>
    Forest = 1,

    /// <summary>Красный/вулканический пейзаж: <c>landing_red_terrain.gdshader</c>.</summary>
    Red = 2,

    /// <summary>Песчаные дюны: <c>landing_sand_terrain.gdshader</c>.</summary>
    Sand = 3,

    /// <summary>Ледяной/лунный рельеф: <c>landing_moon_terrain.gdshader</c>, окрашенный палитрой планеты.</summary>
    IceMoon = 4,

    /// <summary>Бесплодный рельеф: <c>landing_barren_terrain.gdshader</c>, окрашенный палитрой планеты.</summary>
    Barren = 5,

    /// <summary>Горы/долины: <c>landing_mountain_terrain.gdshader</c>, окрашенный палитрой планеты.</summary>
    Mountain = 6,
}

/// <summary>
/// Положение солнца в локальном кадре поверхности: X — вправо, Y — вверх (радиальная нормаль),
/// Z — назад (нос корабля смотрит в −Z). Единый источник для неба, направленного света,
/// шейдера снижения и 2D-пейзажа касания — сторона дня совпадает с орбитальной 3D-сферой.
/// </summary>
/// <param name="LocalDirection">Единичное направление НА солнце в локальном кадре поверхности.</param>
public readonly record struct SurfaceSun(Vector3D LocalDirection)
{
    /// <summary>Запасное локальное направление (солнце впереди-справа и выше горизонта).</summary>
    public static Vector3D FallbackLocalDirection
        => new Vector3D(0.45, 0.55, -0.65).Normalized();

    /// <summary>Направление на солнце по умолчанию (если мировая сторона ещё не задана).</summary>
    public static SurfaceSun Default => new(FallbackLocalDirection);

    /// <summary>Высота солнца над горизонтом (Y компонента, −1…1).</summary>
    public double Elevation => LocalDirection.Y;

    /// <summary>Доля дневного света [0, 1] по высоте солнца (та же кривая, что в шейдерах неба/снижения).</summary>
    public double Daylight01 => SmoothStep(-0.15, 0.35, LocalDirection.Y);

    /// <summary>Находится ли площадка на дневной стороне планеты.</summary>
    public bool IsDaySide => LocalDirection.Y > 0.0;

    /// <summary>
    /// Проецирует мировое направление НА звезду в локальный кадр поверхности через базис якоря.
    /// Если направление или якорь не заданы, возвращает детерминированный запасной вариант.
    /// </summary>
    /// <param name="worldToSun">Мировое направление от планеты к звезде (нормализуется внутри).</param>
    /// <param name="anchor">Мировой якорь площадки (Up/Forward/Right); может быть <see langword="null"/>.</param>
    public static SurfaceSun Resolve(Vector3D worldToSun, SurfaceAnchor? anchor)
    {
        if (anchor is null || worldToSun.Length <= 1e-15)
        {
            return Default;
        }

        Vector3D dir = worldToSun.Normalized();
        // Локальные оси поверхности: X = Right, Y = Up, Z = назад = −Forward.
        var local = new Vector3D(
            Vector3D.Dot(dir, anchor.RightDirection),
            Vector3D.Dot(dir, anchor.UpDirection),
            -Vector3D.Dot(dir, anchor.ForwardDirection));
        if (local.Length <= 1e-12 || !(local.Length > 0.0) || double.IsNaN(local.Length))
        {
            return Default;
        }

        return new SurfaceSun(local.Normalized());
    }

    private static double SmoothStep(double edge0, double edge1, double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }

        double t = Math.Clamp((value - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - (2.0 * t));
    }
}

/// <summary>
/// Производные визуальные цвета поверхности (рельеф, небо, свет, дымка), выведенные из
/// <see cref="PlanetPalette"/> и стороны дня. Чистая логика — тестируется без Godot.
/// </summary>
/// <param name="Low">Нижний тон рельефа (равен <see cref="PlanetPalette.Deep"/>).</param>
/// <param name="Mid">Средний тон рельефа (равен <see cref="PlanetPalette.Land"/>).</param>
/// <param name="High">Светлый тон рельефа (равен <see cref="PlanetPalette.High"/>).</param>
/// <param name="Accent">Акцент биома (кристаллы/разметка).</param>
/// <param name="Emissive">Цвет свечения.</param>
/// <param name="EmissiveStrength">Сила свечения [0..~1.2].</param>
/// <param name="SkyTop">Зенит неба.</param>
/// <param name="SkyHorizon">Горизонт неба.</param>
/// <param name="Fog">Цвет дымки к горизонту.</param>
/// <param name="GroundColor">Цвет нижней полусферы неба.</param>
/// <param name="SunColor">Цвет солнца в небе.</param>
/// <param name="SunLightColor">Цвет направленного света.</param>
/// <param name="StarDensity">Плотность звёзд [0, 1].</param>
/// <param name="CloudAmount">Плотность облаков [0, 1].</param>
/// <param name="FogDensity">Плотность дымки рельефа.</param>
/// <param name="AmbientEnergy">Энергия фонового света.</param>
/// <param name="SunLightEnergy">Энергия направленного света (падает на ночной стороне).</param>
public readonly record struct LandingSurfaceLook(
    RgbColor Low,
    RgbColor Mid,
    RgbColor High,
    RgbColor Accent,
    RgbColor Emissive,
    float EmissiveStrength,
    RgbColor SkyTop,
    RgbColor SkyHorizon,
    RgbColor Fog,
    RgbColor GroundColor,
    RgbColor SunColor,
    RgbColor SunLightColor,
    float StarDensity,
    float CloudAmount,
    float FogDensity,
    float AmbientEnergy,
    float SunLightEnergy)
{
    /// <summary>
    /// Строит визуальный облик поверхности из палитры планеты, биома и стороны дня.
    /// Детерминирован: зависит только от аргументов.
    /// </summary>
    /// <param name="palette">Палитра планеты.</param>
    /// <param name="biome">Биом площадки.</param>
    /// <param name="sun">Сторона дня в локальном кадре.</param>
    public static LandingSurfaceLook From(PlanetPalette palette, LandingBiome biome, SurfaceSun sun)
    {
        float density = biome switch
        {
            LandingBiome.Oceanic or LandingBiome.Jungle => 1.00f,
            LandingBiome.Toxic => 0.92f,
            LandingBiome.Volcanic => 0.85f,
            LandingBiome.Ice => 0.78f,
            LandingBiome.Radioactive => 0.80f,
            LandingBiome.Exotic => 0.65f,
            LandingBiome.Desert => 0.62f,
            _ => 0.28f, // Rocky — разрежённая атмосфера/почти космос
        };

        RgbColor spaceTop = new(0.012f, 0.018f, 0.045f);
        RgbColor spaceHorizon = new(0.16f, 0.22f, 0.34f);
        RgbColor atmoTop = palette.Atmosphere.Lerp(palette.Deep, 0.35f).Darkened(0.35f);
        RgbColor atmoHorizon = palette.Atmosphere.Lerp(palette.High, 0.35f).Lightened(0.10f);
        RgbColor skyTop = spaceTop.Lerp(atmoTop, density);
        RgbColor skyHorizon = spaceHorizon.Lerp(atmoHorizon, density);
        RgbColor fog = skyHorizon.Lerp(palette.Land, 0.22f);
        RgbColor accent = palette.Emissive > 0.0f
            ? palette.EmissiveColor
            : palette.Land.Lerp(palette.High, 0.5f);
        float day = (float)sun.Daylight01;
        return new LandingSurfaceLook(
            Low: palette.Deep,
            Mid: palette.Land,
            High: palette.High,
            Accent: accent,
            Emissive: palette.EmissiveColor,
            EmissiveStrength: palette.Emissive * 1.2f,
            SkyTop: skyTop,
            SkyHorizon: skyHorizon,
            Fog: fog,
            GroundColor: fog.Darkened(0.40f),
            SunColor: new RgbColor(1.0f, 0.93f, 0.78f).Lerp(palette.Atmosphere, 0.18f),
            SunLightColor: new RgbColor(1.0f, 0.94f, 0.84f).Lerp(palette.Atmosphere, 0.14f),
            StarDensity: Math.Clamp((1.0f - density) * 0.9f + 0.03f, 0.0f, 1.0f),
            CloudAmount: Math.Clamp(palette.Clouds * 1.6f, 0.0f, 0.85f),
            FogDensity: 0.006f + (0.006f * density),
            AmbientEnergy: 0.62f * (0.30f + (0.70f * day)),
            SunLightEnergy: 1.35f * (0.08f + (0.92f * day)));
    }
}

/// <summary>
/// Единый визуальный «паспорт» посадки на планету: тип, палитра, биом, канонические сиды для
/// шейдеров снижения/касания/поверхности и сторона дня. Создаётся один раз из ядра/модели и
/// используется и <c>LandingOverlay</c>, и <c>SurfaceWorldView</c>, поэтому при заходе, снижении,
/// касании, на поверхности и взлёте показывается одна и та же планета.
/// </summary>
/// <param name="BodyIndex">Индекс тела в системе (или −1 для локального стенда).</param>
/// <param name="Type">Тип планеты.</param>
/// <param name="Biome">Биом площадки.</param>
/// <param name="TerrainVisual">Семейство 2D-шейдера касания.</param>
/// <param name="PlanetSeed">Сид планеты из ядра.</param>
/// <param name="SiteSeed">Сид посадочной площадки из ядра.</param>
/// <param name="SiteKind">Тип площадки (открытый грунт/платформа).</param>
/// <param name="Palette">Палитра планеты (единый источник цветов).</param>
/// <param name="VisualSeed">Канонический производный сид визуала (планета + площадка + тип).</param>
/// <param name="OverlaySeed">Сид для 2D-шейдеров снижения и касания.</param>
/// <param name="SkySeed01">Сид процедурного неба [0, 1).</param>
/// <param name="TerrainSeed01">Сид процедурной зернистости рельефа [0, 1).</param>
/// <param name="Sun">Сторона дня в локальном кадре поверхности.</param>
/// <param name="Look">Производные цвета поверхности/неба/света.</param>
public sealed record LandingVisualIdentity(
    int BodyIndex,
    PlanetType Type,
    LandingBiome Biome,
    LandingTerrainVisual TerrainVisual,
    ulong PlanetSeed,
    ulong SiteSeed,
    LandingSiteKind SiteKind,
    PlanetPalette Palette,
    ulong VisualSeed,
    double OverlaySeed,
    double SkySeed01,
    double TerrainSeed01,
    SurfaceSun Sun,
    LandingSurfaceLook Look)
{
    /// <summary>Метка канонического сида визуала посадки.</summary>
    public const string VisualSeedTag = "landing-visual-v1";

    /// <summary>Создаёт паспорт визуала по данным планеты и снимку посадки из ядра.</summary>
    /// <param name="planet">Данные планеты (тип, сид).</param>
    /// <param name="landing">Снимок посадки из ядра (BodyIndex, SiteSeed, SiteKind).</param>
    /// <param name="worldToSun">Мировое направление НА звезду из центра планеты.</param>
    /// <param name="anchor">Мировой якорь площадки для проекции стороны дня; может быть <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> или <paramref name="landing"/> равны <see langword="null"/>.</exception>
    public static LandingVisualIdentity Create(PlanetData planet, LandingSnapshot landing, Vector3D worldToSun, SurfaceAnchor? anchor)
    {
        ArgumentNullException.ThrowIfNull(planet);
        ArgumentNullException.ThrowIfNull(landing);
        return Create(planet.Type, planet.Seed, landing.SiteSeed, landing.SiteKind, worldToSun, anchor, landing.BodyIndex);
    }

    /// <summary>Создаёт паспорт визуала по типу/сидам планеты и площадки (без снимка ядра).</summary>
    /// <param name="type">Тип планеты.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="siteSeed">Сид площадки.</param>
    /// <param name="siteKind">Тип площадки.</param>
    /// <param name="worldToSun">Мировое направление НА звезду; при нулевом векторе берётся запасное.</param>
    /// <param name="anchor">Мировой якорь площадки; может быть <see langword="null"/>.</param>
    /// <param name="bodyIndex">Индекс тела (или −1).</param>
    public static LandingVisualIdentity Create(
        PlanetType type,
        ulong planetSeed,
        ulong siteSeed,
        LandingSiteKind siteKind,
        Vector3D worldToSun,
        SurfaceAnchor? anchor = null,
        int bodyIndex = -1)
    {
        LandingBiome biome = BiomeFor(type);
        LandingTerrainVisual terrainVisual = TerrainVisualFor(type);
        PlanetPalette palette = PlanetPalettes.For(type);
        ulong visualSeed = SeedHelper.Combine(
            planetSeed,
            SeedHelper.FromString(VisualSeedTag),
            siteSeed,
            (ulong)(uint)(int)type);
        double overlaySeed = (visualSeed % 4096UL) + ((((visualSeed >> 12) % 1000UL)) * 0.001);
        double skySeed01 = ((visualSeed >> 24) % 100000UL) / 100000.0;
        double terrainSeed01 = ((visualSeed >> 41) % 100000UL) / 100000.0;
        SurfaceSun sun = SurfaceSun.Resolve(worldToSun, anchor);
        LandingSurfaceLook look = LandingSurfaceLook.From(palette, biome, sun);
        return new LandingVisualIdentity(
            bodyIndex,
            type,
            biome,
            terrainVisual,
            planetSeed,
            siteSeed,
            siteKind,
            palette,
            visualSeed,
            overlaySeed,
            skySeed01,
            terrainSeed01,
            sun,
            look);
    }

    /// <summary>Биом по типу планеты (газовые гиганты не сажаются и трактуются как каменистые).</summary>
    /// <param name="type">Тип планеты.</param>
    public static LandingBiome BiomeFor(PlanetType type) => type switch
    {
        PlanetType.Oceanic => LandingBiome.Oceanic,
        PlanetType.Jungle => LandingBiome.Jungle,
        PlanetType.Volcanic => LandingBiome.Volcanic,
        PlanetType.Desert => LandingBiome.Desert,
        PlanetType.Ice => LandingBiome.Ice,
        PlanetType.Exotic => LandingBiome.Exotic,
        PlanetType.Toxic => LandingBiome.Toxic,
        PlanetType.Radioactive => LandingBiome.Radioactive,
        _ => LandingBiome.Rocky,
    };

    /// <summary>
    /// Семейство 2D-шейдера касания по типу планеты. Ледяной мир использует лунный рельеф,
    /// но он обязательно окрашивается ледяной палитрой (не остаётся серым «другим миром»).
    /// </summary>
    /// <param name="type">Тип планеты.</param>
    public static LandingTerrainVisual TerrainVisualFor(PlanetType type) => type switch
    {
        PlanetType.Oceanic => LandingTerrainVisual.Coast,
        PlanetType.Jungle => LandingTerrainVisual.Forest,
        PlanetType.Volcanic => LandingTerrainVisual.Red,
        PlanetType.Desert => LandingTerrainVisual.Sand,
        PlanetType.Ice => LandingTerrainVisual.IceMoon,
        PlanetType.Exotic => LandingTerrainVisual.Mountain,
        _ => LandingTerrainVisual.Barren,
    };
}
