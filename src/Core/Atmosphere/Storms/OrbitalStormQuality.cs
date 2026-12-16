using System;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>Качественный тир грозового облачного слоя.</summary>
public enum OrbitalStormTier
{
    /// <summary>Слой выключен (самый слабый пресет).</summary>
    Off = 0,

    /// <summary>LowSpec/Potato: один редкий разряд, без объёма и теней, минимум октав.</summary>
    Low = 1,

    /// <summary>Easy/средние устройства: редкие серии, два слоя, без теней облаков.</summary>
    Medium = 2,

    /// <summary>High School/Steam Deck: 3 разряда, свечение, тени облаков на поверхности.</summary>
    High = 3,

    /// <summary>DPT Quantum PC2: максимум октав и слоёв, частые серии.</summary>
    Ultra = 4,
}

/// <summary>
/// Бюджет рендера грозового слоя: сколько октав/слоёв считать, сколько разрядов рисовать,
/// как часто и есть ли тени облаков на поверхности.
/// </summary>
/// <remarks>
/// <para>
/// Строится из пользовательских настроек качества мира (<see cref="WorldQualitySettings"/> через
/// <see cref="QualityRenderPlan"/>/<see cref="SeamlessRenderSettings"/>) и профиля устройства
/// (<c>PlatformProfile.LowSpec</c>), не мутируя настройки. Поля монотонны по тиру: следующий тир
/// не бывает дешевле предыдущего, а энергосбережение и LowSpec только снижают нагрузку.
/// </para>
/// <para>
/// «Объёмность» на сфере — не луч-марш по AABB (как в референсе владельца), а слои аналитического
/// шума и аддитивное свечение разряда: бюджет держим в единицах «октав шума на пиксель», а не шагов.
/// </para>
/// </remarks>
public readonly record struct OrbitalStormQuality
{
    /// <summary>Минимальное число октав шума облаков.</summary>
    public const int MinCloudOctaves = 2;

    /// <summary>Максимальное число октав шума облаков.</summary>
    public const int MaxCloudOctaves = 5;

    /// <summary>Максимальное число слоёв облаков (параллакс «объёма»).</summary>
    public const int MaxCloudLayers = 3;

    /// <summary>Максимум одновременных разрядов в кадре.</summary>
    public const int MaxBoltsPerFrame = 3;

    /// <summary>Слой выключен (нет ни облаков, ни разрядов).</summary>
    public static OrbitalStormQuality OffMode { get; } = new() { Tier = OrbitalStormTier.Off };

    /// <summary>Качественный тир.</summary>
    public OrbitalStormTier Tier { get; init; }

    /// <summary>Число октав шума облачного поля (2…5).</summary>
    public int CloudOctaves { get; init; }

    /// <summary>Число слоёв облаков (1…3).</summary>
    public int CloudLayers { get; init; }

    /// <summary>Рисовать ли тени облаков на поверхности (отдельный multiply-проход).</summary>
    public bool CloudShadows { get; init; }

    /// <summary>Максимум одновременных разрядов (0…3).</summary>
    public int MaxBolts { get; init; }

    /// <summary>Потолок частоты вспышек для этого тира, штук в минуту.</summary>
    public double MaxFlashesPerMinute { get; init; }

    /// <summary>Качество свечения: 0 — точка без ореола, 1 — ореол, 2 — ореол + засветка соседних облаков.</summary>
    public int GlowQuality { get; init; }

    /// <summary>Рисовать ли внутреннее свечение облака между разрядами.</summary>
    public bool SheetGlow { get; init; }

    /// <summary>Ширина разряда в долях пятна (больше — толще и «дешевле»).</summary>
    public double BoltWidth { get; init; }

    /// <summary>Непрозрачность тени облаков на поверхности (0 — тени выключены).</summary>
    public double ShadowStrength { get; init; }

    /// <summary>Включён ли слой вообще.</summary>
    public bool Enabled => Tier != OrbitalStormTier.Off && MaxBolts > 0;

    /// <summary>
    /// Строит бюджет из ползунков качества мира.
    /// </summary>
    /// <param name="atmosphereQuality">Качество атмосферы (0…3) — основной вход тира.</param>
    /// <param name="textureDetail">Детализация текстур (0…3): добирает октавы.</param>
    /// <param name="lowSpec">Профиль слабого устройства (<c>PlatformProfile.LowSpec</c>).</param>
    /// <param name="powerSaving">Энергосбережение: реже вспышки, меньше слоёв, без теней.</param>
    /// <returns>Нормализованный бюджет грозового слоя.</returns>
    public static OrbitalStormQuality From(
        int atmosphereQuality,
        int textureDetail,
        bool lowSpec,
        bool powerSaving)
    {
        int atmosphere = Math.Clamp(atmosphereQuality, WorldQualitySettings.MinAtmosphereQuality, WorldQualitySettings.MaxAtmosphereQuality);
        int texture = Math.Clamp(textureDetail, WorldQualitySettings.MinTextureDetail, WorldQualitySettings.MaxTextureDetail);
        OrbitalStormTier tier = lowSpec
            ? OrbitalStormTier.Low
            : atmosphere switch
            {
                0 => OrbitalStormTier.Low,
                1 => OrbitalStormTier.Medium,
                2 => OrbitalStormTier.High,
                _ => OrbitalStormTier.Ultra,
            };

        int octaves = Math.Clamp(
            MinCloudOctaves + ((atmosphere + texture + 1) / 3),
            MinCloudOctaves,
            MaxCloudOctaves);
        int layers = tier switch
        {
            OrbitalStormTier.Low => 1,
            OrbitalStormTier.Medium => 2,
            _ => 3,
        };
        bool shadows = tier >= OrbitalStormTier.High;
        int bolts = tier switch
        {
            OrbitalStormTier.Low => 1,
            OrbitalStormTier.Medium => 2,
            _ => MaxBoltsPerFrame,
        };
        double perMinute = tier switch
        {
            OrbitalStormTier.Low => 5.0,
            OrbitalStormTier.Medium => 14.0,
            OrbitalStormTier.High => 32.0,
            _ => 60.0,
        };
        int glow = tier switch
        {
            OrbitalStormTier.Low => 0,
            OrbitalStormTier.Medium => 1,
            _ => 2,
        };
        double boltWidth = tier switch
        {
            OrbitalStormTier.Low => 1.6,
            OrbitalStormTier.Medium => 1.25,
            _ => 1.0,
        };
        double shadowStrength = shadows ? 0.38 : 0.0;

        if (lowSpec)
        {
            // LowSpec не рисует тени облаков и свечение соседних облаков — только сам разряд.
            octaves = MinCloudOctaves;
            layers = 1;
            shadows = false;
            glow = 0;
            shadowStrength = 0.0;
            perMinute = Math.Min(perMinute, 4.0);
            boltWidth = 1.8;
        }

        if (powerSaving)
        {
            perMinute *= 0.5;
            layers = Math.Max(1, layers - 1);
            shadows = false;
            shadowStrength = 0.0;
            glow = Math.Min(glow, 1);
        }

        return new OrbitalStormQuality
        {
            Tier = tier,
            CloudOctaves = Math.Clamp(octaves, MinCloudOctaves, MaxCloudOctaves),
            CloudLayers = Math.Clamp(layers, 1, MaxCloudLayers),
            CloudShadows = shadows,
            MaxBolts = Math.Clamp(bolts, 0, MaxBoltsPerFrame),
            MaxFlashesPerMinute = Math.Clamp(perMinute, 0.0, OrbitalStormProfile.MaxFlashesPerMinute),
            GlowQuality = Math.Clamp(glow, 0, 2),
            SheetGlow = glow >= 1,
            BoltWidth = Math.Clamp(boltWidth, 0.6, 2.5),
            ShadowStrength = Math.Clamp(shadowStrength, 0.0, 0.6),
        };
    }

    /// <summary>
    /// Строит бюджет из готового плана рендера (<see cref="SeamlessRenderSettings"/>).
    /// </summary>
    /// <param name="plan">План рендера/генерации текущего пресета.</param>
    /// <returns>Нормализованный бюджет грозового слоя.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static OrbitalStormQuality From(SeamlessRenderSettings plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return From(plan.AtmosphereQuality, plan.TextureDetail, plan.LowSpec || plan.LowSpecShaders, plan.PowerSaving);
    }

    /// <summary>Компактное описание бюджета для журнала (без культуры, стабильный порядок полей).</summary>
    /// <returns>Строка вида «High: 4 окт, 3 слоя, 3 разряда, до 32/мин, тени 0.38».</returns>
    public string Describe()
        => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{Tier}: {CloudOctaves} окт, {CloudLayers} слоя, {MaxBolts} разряда, до {MaxFlashesPerMinute:0.#}/мин, тени {ShadowStrength:0.00}");
}
