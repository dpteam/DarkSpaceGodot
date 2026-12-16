using System;
using DarkSpace.Core.Atmosphere;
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
/// <param name="Haze">Цвет атмосферной дымки перехода «полёт ↔ площадка» (из палитры планеты).</param>
/// <param name="EntryHeatColor">Цвет теплового тинта входа в атмосферу (из свечения/солнца планеты).</param>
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
    float SunLightEnergy,
    RgbColor Haze,
    RgbColor EntryHeatColor)
{
    /// <summary>
    /// Атмосферный паспорт планеты (состав, небо оптики, облака, опасности), из которого выведены
    /// небо/дымка/облачность. Пустое значение — облик только из палитры (совместимость 3-аргументного
    /// <see cref="From(PlanetPalette, LandingBiome, SurfaceSun)"/>).
    /// </summary>
    public LandingAtmosphereLook Atmosphere { get; init; } = LandingAtmosphereLook.Empty;

    /// <summary>Относительная яркость цвета (0..1) — для тестов и подсказок HUD.</summary>
    /// <param name="color">Цвет.</param>
    public static float Luminance(RgbColor color) => (0.299f * color.R) + (0.587f * color.G) + (0.114f * color.B);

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
            LandingBiome.Volcanic => 0.88f,
            LandingBiome.Ice => 0.82f,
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
        RgbColor groundColor = fog.Darkened(0.40f);
        RgbColor sunColor = new RgbColor(1.0f, 0.93f, 0.78f).Lerp(palette.Atmosphere, 0.18f);
        RgbColor sunLightColor = new RgbColor(1.0f, 0.94f, 0.84f).Lerp(palette.Atmosphere, 0.14f);
        float starDensity = Math.Clamp((1.0f - density) * 0.9f + 0.03f, 0.0f, 1.0f);
        float cloudAmount = Math.Clamp(palette.Clouds * 1.6f, 0.0f, 0.85f);
        float fogDensity = 0.006f + (0.006f * density);
        float day = (float)sun.Daylight01;
        float ambientEnergy = 0.62f * (0.30f + (0.70f * day));
        float sunLightEnergy = 1.35f * (0.08f + (0.92f * day));
        float emissiveStrength = palette.Emissive * 1.2f;

        switch (biome)
        {
            case LandingBiome.Volcanic:
                // Лавовый мир: общий свет тусклый и мрачный (пепельное небо, плотная дымка, погашенные
                // звёзды), но у горизонта — багровое зарево раскалённой лавы, а сама лава светится
                // (EmissiveStrength >> 1) и локально освещает скалы, площадку и скафандр.
                skyTop = palette.Deep.Darkened(0.45f).Lerp(palette.Land, 0.20f);
                skyHorizon = palette.EmissiveColor.Lerp(palette.Land, 0.50f).Darkened(0.15f);
                fog = palette.Land.Darkened(0.20f).Lerp(palette.EmissiveColor, 0.24f);
                groundColor = fog.Darkened(0.38f);
                sunColor = palette.EmissiveColor.Lerp(RgbColor.White, 0.35f);
                sunLightColor = palette.EmissiveColor.Lerp(new RgbColor(1.0f, 0.58f, 0.30f), 0.40f);
                starDensity = Math.Clamp(starDensity * 0.35f, 0.0f, 1.0f);
                cloudAmount = Math.Clamp(palette.Clouds * 1.6f, 0.10f, 0.32f);
                fogDensity = 0.014f;
                ambientEnergy = 0.36f * (0.35f + (0.65f * day));
                sunLightEnergy = 0.95f * (0.10f + (0.90f * day));
                // Скалы лишь подёрнуты багровым жаром (тёмный базальт с тлеющими прожилками);
                // по-настоящему ярко светится сама лава (жидкость, локальные источники, искры).
                emissiveStrength = Math.Max(emissiveStrength, palette.Emissive * 0.85f);
                break;

            case LandingBiome.Ice:
                // Ледяной мир: холодный яркий голубовато-белый облик, много света и облаков.
                skyTop = atmoTop.Lerp(new RgbColor(0.16f, 0.34f, 0.62f), 0.50f);
                skyHorizon = atmoHorizon.Lerp(new RgbColor(0.66f, 0.84f, 0.99f), 0.55f);
                fog = skyHorizon.Lerp(palette.Atmosphere, 0.45f);
                groundColor = fog.Darkened(0.30f);
                sunColor = new RgbColor(0.92f, 0.97f, 1.0f).Lerp(palette.Atmosphere, 0.30f);
                sunLightColor = new RgbColor(0.90f, 0.96f, 1.0f).Lerp(palette.Atmosphere, 0.22f);
                cloudAmount = Math.Clamp(palette.Clouds * 1.8f, 0.20f, 0.85f);
                fogDensity = 0.0045f;
                ambientEnergy = 0.70f * (0.30f + (0.70f * day));
                sunLightEnergy = 1.25f * (0.08f + (0.92f * day));
                break;

            case LandingBiome.Exotic:
                // Экзотический мир: фиолетово-пурпурное небо и кристаллическое свечение из палитры.
                skyTop = skyTop.Lerp(palette.Atmosphere.Darkened(0.30f), 0.45f);
                skyHorizon = skyHorizon.Lerp(palette.EmissiveColor.Lerp(palette.High, 0.35f), 0.35f);
                fog = fog.Lerp(palette.EmissiveColor, 0.16f);
                groundColor = fog.Darkened(0.42f);
                sunColor = new RgbColor(0.95f, 0.86f, 1.0f).Lerp(palette.Atmosphere, 0.40f);
                sunLightColor = new RgbColor(0.92f, 0.82f, 1.0f).Lerp(palette.Atmosphere, 0.30f);
                ambientEnergy = 0.58f * (0.30f + (0.70f * day));
                sunLightEnergy = 1.20f * (0.08f + (0.92f * day));
                emissiveStrength = palette.Emissive * 1.8f;
                break;
        }

        RgbColor accent = palette.Emissive > 0.0f
            ? palette.EmissiveColor
            : palette.Land.Lerp(palette.High, 0.5f);
        if (biome == LandingBiome.Volcanic)
        {
            // Скалы лавового мира — тёмный базальт с раскалёнными прожилками: акцент рельефа темнее
            // самого свечения (Emissive), поэтому свечение читается на тёмных склонах, а не заливает всё.
            accent = palette.EmissiveColor.Darkened(0.48f);
        }

        RgbColor haze = skyHorizon.Lerp(palette.Atmosphere, 0.30f);
        RgbColor entryHeatColor = palette.Emissive > 0.0f
            ? palette.EmissiveColor.Lerp(new RgbColor(1.0f, 0.55f, 0.22f), 0.40f)
            : sunColor.Lerp(new RgbColor(1.0f, 0.50f, 0.18f), 0.55f);
        return new LandingSurfaceLook(
            Low: palette.Deep,
            Mid: palette.Land,
            High: palette.High,
            Accent: accent,
            Emissive: palette.EmissiveColor,
            EmissiveStrength: emissiveStrength,
            SkyTop: skyTop,
            SkyHorizon: skyHorizon,
            Fog: fog,
            GroundColor: groundColor,
            SunColor: sunColor,
            SunLightColor: sunLightColor,
            StarDensity: starDensity,
            CloudAmount: cloudAmount,
            FogDensity: fogDensity,
            AmbientEnergy: ambientEnergy,
            SunLightEnergy: sunLightEnergy,
            Haze: haze,
            EntryHeatColor: entryHeatColor);
    }

    /// <summary>
    /// Строит визуальный облик поверхности с учётом состава атмосферы: небо/горизонт/закат/дымка —
    /// из <see cref="LandingAtmosphereLook"/> (оптика Венеры/Титана/Марса/льда/вулкана), облачность —
    /// из покрытия/плотности облачного слоя, прямой свет — с затенением дымкой. Рельеф, акцент и
    /// свечение остаются из палитры; при вакууме возвращается чисто палитровый облик.
    /// Детерминирован и не зависит от фазы посадки.
    /// </summary>
    /// <param name="palette">Палитра планеты.</param>
    /// <param name="biome">Биом площадки.</param>
    /// <param name="sun">Сторона дня в локальном кадре.</param>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static LandingSurfaceLook From(
        PlanetPalette palette,
        LandingBiome biome,
        SurfaceSun sun,
        LandingAtmosphereLook atmosphere)
    {
        LandingSurfaceLook look = From(palette, biome, sun);
        if (!atmosphere.HasAtmosphere)
        {
            // Вакуум: облаков и дымки нет, звёзды видны максимально (палитровый облик рельефа/неба
            // остаётся прежним). CloudAmount палитры исторически ненулевой — здесь он честно нулевой.
            return look with
            {
                CloudAmount = 0.0f,
                StarDensity = Math.Max(look.StarDensity, 0.85f),
                FogDensity = 0.0035f,
                Atmosphere = atmosphere,
            };
        }

        float day = (float)sun.Daylight01;
        // Пыль/пепел/фотодымка рассеивают свет сами: у «марсианского» мира пылевое облако
        // перекрывает голубой рэлей и даёт охристый горизонт, у вулкана — серо-пепельный,
        // у хлорного — жёлто-зелёный. Такие миры берут оттенок основного аэрозоля, а не палитры.
        bool particulate = atmosphere.CloudKind is AtmosphereCloudType.Dust
            or AtmosphereCloudType.VolcanicAsh
            or AtmosphereCloudType.MetalSilicate
            or AtmosphereCloudType.PhotochemicalHaze;
        RgbColor skyTop;
        RgbColor skyHorizon;
        if (atmosphere.CloudKind == AtmosphereCloudType.VolcanicAsh)
        {
            // Вулкан: тёмное пепельное небо, но у горизонта остаётся багровое зарево раскалённой
            // лавы из палитры (не превращаем мир в ровную серую пелену).
            RgbColor ash = atmosphere.CloudColor;
            skyTop = atmosphere.SkyTopFor(sun).Lerp(ash, 0.55f);
            skyHorizon = atmosphere.SkyHorizonFor(sun).Lerp(ash, 0.45f).Lerp(look.SkyHorizon, 0.40f);
        }
        else if (particulate)
        {
            RgbColor dustColor = atmosphere.CloudColor;
            skyTop = atmosphere.SkyTopFor(sun).Lerp(dustColor, 0.72f);
            skyHorizon = atmosphere.SkyHorizonFor(sun).Lerp(dustColor, 0.80f);
        }
        else
        {
            RgbColor paletteTop = look.SkyTop;
            RgbColor paletteHorizon = look.SkyHorizon;
            skyTop = atmosphere.SkyTopFor(sun).Lerp(paletteTop, (0.16f * (1.0f - day)) + 0.28f);
            skyHorizon = atmosphere.SkyHorizonFor(sun).Lerp(paletteHorizon, (0.14f * (1.0f - day)) + 0.28f);
        }
        // Дымка: оптический оттенок газа/аэрозоля, подмешанный к горизонту (чтобы тонкая ледяная
        // атмосфера не становилась «оранжевой» от тёплого оттенка микропримесей) и к палитре.
        RgbColor fog = atmosphere.HazeFor(sun).Lerp(skyHorizon, 0.30f).Lerp(look.Fog, 0.25f);
        RgbColor groundColor = fog.Darkened(0.40f);

        // Видимость → плотность дымки рельефа: 500 км (вакуум) ≈ 0.0035, 50 км ≈ 0.0045,
        // 1 км ≈ 0.011, 0.3 км и меньше ≈ 0.02…0.035. Верхняя граница не «съедает» площадку.
        float visibility = Math.Max(0.30f, atmosphere.VisibilityKm);
        float fogDensity = Math.Clamp(
            0.0035f + (0.008f / MathF.Pow(visibility, 0.6f)),
            0.0035f,
            0.035f);

        // Облачность: покрытие неба × плотность слоя. Непрозрачная пелена Венеры/пепла заливает небо,
        // а «90 % тонких водных облаков» не превращают ясный день в сплошной белый потолок:
        // неполные слои визуально разрежаются, LowSpec уменьшает число облачных блобов отдельно.
        float cloudCoverage = atmosphere.CloudCoverage01;
        if (atmosphere.CloudOpacity01 < 0.85f)
        {
            cloudCoverage *= 0.72f;
        }

        float cloudDensity = Math.Max(0.10f, atmosphere.CloudDensity01);
        float cloudAmount = Math.Clamp(
            cloudCoverage * (0.45f + (0.55f * cloudDensity)),
            0.0f,
            0.90f);

        // Дымка/пепел гасят прямой солнечный свет (Венера/вулкан), но не заливают сцену светом.
        float dimming = atmosphere.SunDimming01;
        RgbColor sunColor = look.SunColor.Lerp(atmosphere.Haze, dimming * 0.45f);
        RgbColor sunLightColor = look.SunLightColor.Lerp(atmosphere.Haze, dimming * 0.35f);
        float sunLightEnergy = look.SunLightEnergy * (1.0f - (0.55f * dimming));

        return new LandingSurfaceLook(
            look.Low,
            look.Mid,
            look.High,
            look.Accent,
            look.Emissive,
            look.EmissiveStrength,
            skyTop,
            skyHorizon,
            fog,
            groundColor,
            sunColor,
            sunLightColor,
            look.StarDensity,
            cloudAmount,
            fogDensity,
            look.AmbientEnergy,
            sunLightEnergy,
            atmosphere.HazeFor(sun),
            look.EntryHeatColor)
        {
            Atmosphere = atmosphere,
        };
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
    /// <summary>
    /// Атмосферный паспорт планеты: состав, цвет неба/горизонта/заката из оптики, облака, осадки,
    /// токсичность/коррозия/парник/радиация и требования к защите. Выводится детерминированно от
    /// сида/типа/биома и одинаков на всех стадиях посадки (read-only данные представления).
    /// </summary>
    public LandingAtmosphereLook Atmosphere { get; init; } = LandingAtmosphereLook.Empty;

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
    /// <param name="atmosphere">Готовый атмосферный паспорт (для тестов/переиспользования); при <see langword="null"/> генерируется.</param>
    public static LandingVisualIdentity Create(
        PlanetType type,
        ulong planetSeed,
        ulong siteSeed,
        LandingSiteKind siteKind,
        Vector3D worldToSun,
        SurfaceAnchor? anchor = null,
        int bodyIndex = -1,
        LandingAtmosphereLook? atmosphere = null)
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
        LandingAtmosphereLook atmosphereLook = atmosphere
            ?? LandingAtmosphereLook.Generate(planetSeed, type, biome);
        LandingSurfaceLook look = LandingSurfaceLook.From(palette, biome, sun, atmosphereLook);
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
            look)
        {
            Atmosphere = atmosphereLook,
        };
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
