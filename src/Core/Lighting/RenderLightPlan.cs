using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;

namespace DarkSpace.Core.Lighting;

/// <summary>Качественный тир освещения слоя представления (не физической модели).</summary>
public enum LightingRenderTier
{
    /// <summary>Слабые устройства/LowSpec: один источник, упрощённый терминатор, без отражённого света и затмений.</summary>
    Low = 0,

    /// <summary>Средние устройства: два источника, отражённый свет и затмения, без лишних проходов.</summary>
    Medium = 1,

    /// <summary>High School/Steam Deck: до трёх источников, вторичное солнце в шейдерах, полный терминатор.</summary>
    High = 2,

    /// <summary>DPT Quantum PC2: до четырёх источников, максимальная детализация освещения.</summary>
    Ultra = 3,
}

/// <summary>
/// Бюджет освещения рендера: сколько звёзд/локальных источников передавать в шейдеры, нужны ли
/// отражённый свет и затмения, как часто обновлять юниформы и насколько мягким делать терминатор.
/// </summary>
/// <remarks>
/// <para>
/// Чистые данные без зависимости от движка. Строится из <see cref="FlightQualitySettings"/>
/// (совместимо с <c>FlightRenderQualityPlan</c>) и/или <see cref="OrbitalStormQuality"/>
/// (чтобы освещение не отставало от качества облаков), либо напрямую из чисел настроек.
/// </para>
/// <para>
/// LowSpec всегда даёт один звёздный источник и упрощённый терминатор; <c>PowerSaving</c> увеличивает
/// период обновления юниформ до двух кадров. Монотонность: следующий тир не дешевле предыдущего.
/// </para>
/// </remarks>
public readonly record struct LightingRenderBudget
{
    /// <summary>Явный конструктор без параметров нужен для инициализаторов свойств readonly record struct.</summary>
    public LightingRenderBudget()
    {
    }

    /// <summary>Минимальное число звёздных источников (LowSpec).</summary>
    public const int MinStarSources = 1;

    /// <summary>Максимальное число звёздных источников (тройные/кратные системы).</summary>
    public const int MaxStarSourcesLimit = 4;

    /// <summary>Максимальное число локальных источников (станция, корабли, эмиссия).</summary>
    public const int MaxLocalLightsLimit = 4;

    /// <summary>Минимальный период обновления фоновых юниформ (каждый кадр).</summary>
    public const int MinUniformUpdatePeriod = 1;

    /// <summary>Максимальный период обновления фоновых юниформ (энергосбережение — через кадр).</summary>
    public const int MaxUniformUpdatePeriod = 2;

    /// <summary>Бюджет LowSpec: один источник, без вторичного солнца, отражённого света и затмений.</summary>
    public static LightingRenderBudget LowSpec { get; } = Create(LightingRenderTier.Low, powerSaving: false, lowSpec: true);

    /// <summary>Эталонный бюджет High School (три источника, отражённый свет, затмения).</summary>
    public static LightingRenderBudget Default { get; } = Create(LightingRenderTier.High, powerSaving: false, lowSpec: false);

    /// <summary>Бюджет максимального качества (до четырёх источников).</summary>
    public static LightingRenderBudget Ultra { get; } = Create(LightingRenderTier.Ultra, powerSaving: false, lowSpec: false);

    /// <summary>Качественный тир.</summary>
    public LightingRenderTier Tier { get; init; } = LightingRenderTier.High;

    /// <summary>Сколько звёздных источников максимум передаётся в выборку/шейдеры (1..4).</summary>
    public int MaxStarSources { get; init; } = 3;

    /// <summary>Сколько локальных источников максимум передаётся в выборку (0..4).</summary>
    public int MaxLocalLights { get; init; } = 3;

    /// <summary>Учитывать отражённый свет планет, лун и колец.</summary>
    public bool ReflectedLightEnabled { get; init; } = true;

    /// <summary>Учитывать затмения/окклюзию звёзд телами.</summary>
    public bool EclipsesEnabled { get; init; } = true;

    /// <summary>Передавать локальные источники (станция/двигатель/фары) в выборку.</summary>
    public bool LocalLightsEnabled { get; init; } = true;

    /// <summary>Учитывать атмосферное ослабление и цвет сумерек.</summary>
    public bool AtmosphericScatterEnabled { get; init; } = true;

    /// <summary>Подмешивать закатный оттенок в терминатор/небо планет.</summary>
    public bool SunsetTintEnabled { get; init; } = true;

    /// <summary>Упрощённый терминатор (широкий и дешёвый) для слабых устройств.</summary>
    public bool SimplifiedTerminator { get; init; }

    /// <summary>Период обновления фоновых юниформ в кадрах (1 — каждый кадр, 2 — через кадр).</summary>
    public int UniformUpdatePeriod { get; init; } = MinUniformUpdatePeriod;

    /// <summary>Базовая доля отражённого света на ночной стороне (0..1) для шейдеров планет/облаков.</summary>
    public double NightBounceScale01 { get; init; } = 0.18;

    /// <summary>Множитель мягкости терминатора для униформы <c>terminator_softness</c> (1 — как в шейдере).</summary>
    public double TerminatorSoftness { get; init; } = 1.0;

    /// <summary>Есть ли вторичный звёздный источник (второе солнце) в шейдерах планет.</summary>
    public bool SupportsSecondaryStar => MaxStarSources >= 2;

    /// <summary>Передавать ли больше одного локального источника.</summary>
    public bool SupportsMultipleLocalLights => MaxLocalLights >= 2;

    /// <summary>
    /// Бюджет по числам настроек: LowSpec — Low, качество атмосферы 2 — High, 3 — Ultra; ниже — Medium/Low.
    /// </summary>
    /// <param name="lowSpec">Профиль слабого устройства.</param>
    /// <param name="powerSaving">Энергосбережение (период обновления 2).</param>
    /// <param name="atmosphereQuality">Качество атмосферы 0..3.</param>
    /// <param name="textureDetail">Детализация процедурных материалов 0..3 (сохраняется для совместимости).</param>
    /// <param name="shadows">Уровень теней 0..3 (сохраняется для совместимости; на тир не влияет).</param>
    public static LightingRenderBudget From(
        bool lowSpec,
        bool powerSaving,
        int atmosphereQuality,
        int textureDetail,
        int shadows)
    {
        _ = shadows;
        _ = textureDetail;
        LightingRenderTier tier;
        if (lowSpec)
        {
            tier = LightingRenderTier.Low;
        }
        else
        {
            int atmosphere = Math.Clamp(atmosphereQuality, 0, 3);
            tier = atmosphere switch
            {
                >= 3 => LightingRenderTier.Ultra,
                2 => LightingRenderTier.High,
                1 => LightingRenderTier.Medium,
                _ => LightingRenderTier.Low,
            };
        }

        return Create(tier, powerSaving, lowSpec);
    }

    /// <summary>Бюджет из готового плана качества полёта (<c>FlightRenderQualityPlan</c>).</summary>
    /// <param name="settings">План качества полёта.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="settings"/> равен <see langword="null"/>.</exception>
    public static LightingRenderBudget From(FlightQualitySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return From(
            settings.LowSpec,
            settings.PowerSaving,
            settings.AtmosphereQuality,
            settings.TextureDetail,
            settings.Shadows);
    }

    /// <summary>
    /// Бюджет из плана полёта и качества грозового слоя: освещение не должно быть дешевле облаков
    /// (иначе терминатор и молнии живут в разных тирах).
    /// </summary>
    /// <param name="settings">План качества полёта.</param>
    /// <param name="storm">Качество грозового облачного слоя.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="settings"/> равен <see langword="null"/>.</exception>
    public static LightingRenderBudget From(FlightQualitySettings settings, OrbitalStormQuality storm)
    {
        LightingRenderBudget flight = From(settings);
        if (settings.LowSpec)
        {
            return flight;
        }

        int stormTier = Math.Clamp((int)storm.Tier, (int)LightingRenderTier.Low, (int)LightingRenderTier.Ultra);
        int tier = Math.Max((int)flight.Tier, stormTier);
        return Create((LightingRenderTier)tier, settings.PowerSaving, lowSpec: false);
    }

    /// <summary>Компактное описание бюджета для журнала/документации (без культуры).</summary>
    public string Describe()
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Tier}: звёзд ≤{MaxStarSources}, локальных ≤{MaxLocalLights}, "
            + $"отражение {(ReflectedLightEnabled ? "да" : "нет")}, затмения {(EclipsesEnabled ? "да" : "нет")}, "
            + $"терминатор {(SimplifiedTerminator ? "упрощённый" : "полный")} x{TerminatorSoftness:0.00}, "
            + $"обновления 1/{UniformUpdatePeriod}");
    }

    private static LightingRenderBudget Create(LightingRenderTier tier, bool powerSaving, bool lowSpec)
    {
        int stars = tier switch
        {
            LightingRenderTier.Low => 1,
            LightingRenderTier.Medium => 2,
            LightingRenderTier.High => 3,
            _ => 4,
        };
        int locals = tier switch
        {
            LightingRenderTier.Low => 1,
            LightingRenderTier.Medium => 2,
            LightingRenderTier.High => 3,
            _ => 4,
        };
        bool full = tier >= LightingRenderTier.Medium;
        return new LightingRenderBudget
        {
            Tier = tier,
            MaxStarSources = stars,
            MaxLocalLights = locals,
            ReflectedLightEnabled = full,
            EclipsesEnabled = full,
            LocalLightsEnabled = true,
            AtmosphericScatterEnabled = true,
            SunsetTintEnabled = full,
            SimplifiedTerminator = tier == LightingRenderTier.Low,
            UniformUpdatePeriod = powerSaving || lowSpec ? MaxUniformUpdatePeriod : MinUniformUpdatePeriod,
            NightBounceScale01 = tier switch
            {
                LightingRenderTier.Low => 0.06,
                LightingRenderTier.Medium => 0.12,
                LightingRenderTier.High => 0.18,
                _ => 0.22,
            },
            TerminatorSoftness = tier == LightingRenderTier.Low ? 1.35 : 1.0,
        };
    }
}

/// <summary>Звёздный источник, подготовленный для слоя представления (цвет, энергия, направление).</summary>
public readonly record struct RenderStarLight
{
    /// <summary>Явный конструктор без параметров нужен для инициализаторов свойств readonly record struct.</summary>
    public RenderStarLight()
    {
    }

    /// <summary>Имя источника (совпадает с <see cref="StarLightSource.Name"/>).</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Исходное положение звезды в сцене, AU (для отражённого света и отладки).</summary>
    public Vector3D SourcePositionAu { get; init; }

    /// <summary>Единичное направление от наблюдателя на звезду.</summary>
    public Vector3D Direction { get; init; }

    /// <summary>Линейный цвет звезды (нормирован по максимуму).</summary>
    public LightingRgb Color { get; init; }

    /// <summary>Цветовая температура, К.</summary>
    public double ColorTemperatureK { get; init; }

    /// <summary>Относительная освещённость (1 — солнечный полдень на 1 AU) с активностью.</summary>
    public double RelativeIntensity { get; init; }

    /// <summary>Абсолютная освещённость, лк.</summary>
    public double IlluminanceLux { get; init; }

    /// <summary>Энергия для направленного света рендера (сжатая кривая, не физические ватты).</summary>
    public double Energy { get; init; }

    /// <summary>Видимость 0..1 (затмения/окклюзия).</summary>
    public double Visibility01 { get; init; }

    /// <summary>Расстояние от наблюдателя до центра звезды, AU.</summary>
    public double DistanceAu { get; init; }

    /// <summary>Угловой диаметр диска звезды, градусы.</summary>
    public double AngularDiameterDegrees { get; init; }

    /// <summary>Множитель активности звезды (мерцание/вспышки), 1 — спокойная звезда.</summary>
    public double Activity01 { get; init; }

    /// <summary>Главный (самый яркий) источник сцены.</summary>
    public bool IsPrimary { get; init; }
}

/// <summary>
/// Параметры освещения одной планеты для планетных шейдеров: главное/второе солнце, ambient,
/// ночная подсветка, цвет сумерек и мягкость терминатора.
/// </summary>
public readonly record struct RenderPlanetLighting
{
    /// <summary>Явный конструктор без параметров нужен для инициализаторов свойств readonly record struct.</summary>
    public RenderPlanetLighting()
    {
    }

    /// <summary>Бюджет, по которому построен план.</summary>
    public LightingRenderBudget Budget { get; init; }

    /// <summary>Звёздные источники планеты, отсортированные по убыванию яркости.</summary>
    public IReadOnlyList<RenderStarLight> Stars { get; init; } = Array.Empty<RenderStarLight>();

    /// <summary>Главный источник (или <see langword="null"/>, если света нет).</summary>
    public RenderStarLight? Primary { get; init; }

    /// <summary>Второй по яркости источник (второе солнце), если бюджет разрешает.</summary>
    public RenderStarLight? Secondary { get; init; }

    /// <summary>Цвет дополнительных источников (тройные системы), свёрнутых в подсветку.</summary>
    public LightingRgb AdditionalFillColor { get; init; }

    /// <summary>Суммарная относительная яркость дополнительных источников.</summary>
    public double AdditionalFillEnergy { get; init; }

    /// <summary>Цвет фонового/рассеянного ambient (абсолютный линейный RGB).</summary>
    public LightingRgb AmbientColor { get; init; }

    /// <summary>Яркость ambient (линейная светимость).</summary>
    public double AmbientEnergy { get; init; }

    /// <summary>Ночная подсветка (отражённый свет планеты/лун), 0..0.5.</summary>
    public double NightBounce { get; init; }

    /// <summary>Цвет ночной подсветки.</summary>
    public LightingRgb NightBounceColor { get; init; }

    /// <summary>Цвет заката/сумерек для шейдеров атмосферы и терминатора.</summary>
    public LightingRgb SunsetColor { get; init; }

    /// <summary>Сила закатного оттенка 0..1.</summary>
    public double SunsetStrength { get; init; }

    /// <summary>Фактор сумерек 0..1 (0 — день/глубокая ночь).</summary>
    public double Twilight01 { get; init; }

    /// <summary>Фактор дня 0..1 для поверхности/экспозиции.</summary>
    public double DayFactor01 { get; init; }

    /// <summary>Фаза суток по высоте главного светила.</summary>
    public DayPhase Phase { get; init; }

    /// <summary>Высота главного светила над локальной нормалью, градусы (0 без нормали).</summary>
    public double SunElevationDegrees { get; init; }

    /// <summary>Видимость главного светила 0..1 (затмения/окклюзия).</summary>
    public double EclipseVisibility01 { get; init; }

    /// <summary>Мягкость терминатора для униформы <c>terminator_softness</c>.</summary>
    public double TerminatorSoftness { get; init; } = 1.0;

    /// <summary>Есть ли вторичное солнце в шейдере.</summary>
    public bool HasSecondary => Secondary is not null;

    /// <summary>Есть ли свет у планеты.</summary>
    public bool HasLight => Primary is not null;

    /// <summary>Компактное описание плана для журнала/QA.</summary>
    public string Describe()
    {
        string primary = Primary is { } star
            ? string.Create(CultureInfo.InvariantCulture, $"{star.Name} {star.ColorTemperatureK:0} K, E {star.Energy:0.00}")
            : "нет";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"планета: {primary}, второе солнце {(HasSecondary ? "да" : "нет")}, "
            + $"день {DayFactor01:0.00}, ночная подсветка {NightBounce:0.00}, терминатор x{TerminatorSoftness:0.00}");
    }
}

/// <summary>
/// План освещения точки в космосе для слоя представления: звёзды, отражённый свет, локальные
/// источники, ambient, оттенок туманности и рекомендация экспозиции.
/// </summary>
/// <remarks>
/// <para>
/// Маппинг <see cref="StarLightProfile"/>/<see cref="CosmicLightingModel"/> → параметры рендера:
/// цвет — <see cref="StarLightProfile.Color"/>, температура — <see cref="StarLightProfile.ColorTemperatureK"/>,
/// относительная яркость — <see cref="StarLightProfile.RelativeIntensityAtAu"/>, энергия рендера —
/// сжатая кривая <see cref="StarEnergyFor"/> (кубический корень динамического диапазона, чтобы
/// O-звезда не выжигала экран, а M-звезда оставалась читаемой). Отражённый свет и локальные
/// источники берутся из вкладов <see cref="LightingSample"/> и нормируются в относительные величины.
/// </para>
/// <para>
/// Класс детерминирован: нет ГПСЧ, дат, культуры и зависимости от движка; одинаковый вход даёт одинаковый план.
/// </para>
/// </remarks>
public sealed record RenderLightPlan
{
    /// <summary>Эталонная энергия направленного света для G-звезды на 1 AU.</summary>
    public const double ReferenceStarEnergy = 2.0;

    /// <summary>Минимальная энергия рендера (ночная/далёкая звезда остаётся видимой).</summary>
    public const double MinStarEnergy = 0.35;

    /// <summary>Максимальная энергия рендера (защита от пересвета O-звёзд).</summary>
    public const double MaxStarEnergy = 5.0;

    /// <summary>Показатель сжатия динамического диапазона энергии звёзд.</summary>
    public const double StarEnergyExponent = 0.25;

    /// <summary>Бюджет, по которому построен план.</summary>
    public LightingRenderBudget Budget { get; init; }

    /// <summary>Звёздные источники, отсортированные по убыванию относительной яркости.</summary>
    public IReadOnlyList<RenderStarLight> Stars { get; init; } = Array.Empty<RenderStarLight>();

    /// <summary>Главный источник.</summary>
    public RenderStarLight? Primary { get; init; }

    /// <summary>Второй по яркости источник (второе солнце).</summary>
    public RenderStarLight? Secondary { get; init; }

    /// <summary>Цвет дополнительных источников, свёрнутых в подсветку.</summary>
    public LightingRgb AdditionalFillColor { get; init; }

    /// <summary>Суммарная относительная яркость дополнительных источников.</summary>
    public double AdditionalFillEnergy { get; init; }

    /// <summary>Цвет фонового/рассеянного ambient (абсолютный линейный RGB).</summary>
    public LightingRgb AmbientColor { get; init; } = LightingContext.DeepSpaceAmbient;

    /// <summary>Яркость ambient (линейная светимость).</summary>
    public double AmbientEnergy { get; init; } = LightingContext.DeepSpaceAmbient.Luminance;

    /// <summary>Ночная подсветка (отражённый свет), 0..0.5.</summary>
    public double NightBounce { get; init; }

    /// <summary>Цвет ночной подсветки.</summary>
    public LightingRgb NightBounceColor { get; init; } = LightingContext.DeepSpaceAmbient;

    /// <summary>Суммарная относительная яркость отражённого света.</summary>
    public double ReflectedIntensity { get; init; }

    /// <summary>Цвет отражённого света (нормированный).</summary>
    public LightingRgb ReflectedColor { get; init; } = LightingRgb.Zero;

    /// <summary>Суммарная относительная яркость локальных источников.</summary>
    public double LocalIntensity { get; init; }

    /// <summary>Цвет локальных источников (нормированный).</summary>
    public LightingRgb LocalColor { get; init; } = LightingRgb.Zero;

    /// <summary>Энергия для локальных OmniLight3D рендера (сжатая кривая).</summary>
    public double LocalEnergy { get; init; }

    /// <summary>Количество локальных вкладов в выборке.</summary>
    public int LocalSourceCount { get; init; }

    /// <summary>Цвет заката/сумерек (для неба и терминатора).</summary>
    public LightingRgb SunsetColor { get; init; } = AtmosphericLighting.SunsetSkyTint;

    /// <summary>Фактор сумерек 0..1.</summary>
    public double Twilight01 { get; init; }

    /// <summary>Цвет туманности для <c>space_sky</c> (оттенок по звезде).</summary>
    public LightingRgb NebulaColor { get; init; } = new(0.10, 0.20, 0.32);

    /// <summary>Второй цвет туманности для <c>space_sky</c>.</summary>
    public LightingRgb NebulaSecondaryColor { get; init; } = new(0.72, 0.16, 0.30);

    /// <summary>Тёплый/холодный баланс туманности 0..1.</summary>
    public double NebulaWarmth { get; init; } = 0.55;

    /// <summary>Яркость звёзд неба (<c>space_sky.star_brightness</c>).</summary>
    public double StarBrightness { get; init; } = 1.35;

    /// <summary>Рекомендуемая экспозиция EV100.</summary>
    public double ExposureEv { get; init; }

    /// <summary>Поправка экспозиции относительно солнечного полдня (положительная — ярче).</summary>
    public double ExposureCompensationEv { get; init; }

    /// <summary>Есть ли в точке свет.</summary>
    public bool HasLight { get; init; }

    /// <summary>Нет ни одного звёздного источника (чёрная дыра/пустое пространство).</summary>
    public bool IsStarless => Stars.Count == 0;

    /// <summary>Энергия рендера по относительной освещённости (сжатая кривая, не физические ватты).</summary>
    /// <param name="relativeIntensity">Относительная освещённость (1 — солнечный полдень на 1 AU).</param>
    public static double StarEnergyFor(double relativeIntensity)
    {
        double relative = double.IsFinite(relativeIntensity) ? Math.Max(0.0, relativeIntensity) : 0.0;
        if (!(relative > 0.0))
        {
            return 0.0;
        }

        double energy = ReferenceStarEnergy * Math.Pow(relative, StarEnergyExponent);
        return double.IsFinite(energy) ? Math.Clamp(energy, MinStarEnergy, MaxStarEnergy) : MinStarEnergy;
    }

    /// <summary>Энергия локального OmniLight по относительной яркости (презентационная кривая).</summary>
    /// <param name="relativeIntensity">Суммарная относительная яркость локальных источников.</param>
    public static double LocalEnergyFor(double relativeIntensity)
    {
        double relative = double.IsFinite(relativeIntensity) ? Math.Max(0.0, relativeIntensity) : 0.0;
        double energy = 0.30 + (220.0 * relative);
        return double.IsFinite(energy) ? Math.Clamp(energy, 0.0, 2.5) : 0.0;
    }

    /// <summary>Геометрическое альбедо планеты по типу (для отражённого света).</summary>
    /// <param name="type">Тип планеты.</param>
    public static double PlanetAlbedo(PlanetType type) => type switch
    {
        PlanetType.Oceanic => 0.30,
        PlanetType.Jungle => 0.25,
        PlanetType.Ice => 0.60,
        PlanetType.Desert => 0.35,
        PlanetType.Rocky => 0.12,
        PlanetType.GasGiant => 0.45,
        PlanetType.Volcanic => 0.08,
        PlanetType.Toxic => 0.20,
        PlanetType.Radioactive => 0.15,
        PlanetType.Exotic => 0.20,
        _ => 0.12,
    };

    /// <summary>Ширина терминатора для выборки день/ночь, градусы (LowSpec — шире).</summary>
    /// <param name="budget">Бюджет освещения.</param>
    public static double TwilightWidthDegrees(LightingRenderBudget budget)
        => budget.SimplifiedTerminator ? 12.0 : 6.0;

    /// <summary>
    /// Множитель эмиссионного свечения поверхности (лава, разломы, огни) от фактора дня: днём
    /// рассеянный свет «перебивает» свечение (×0.85), ночью оно читается сильнее (×1.15).
    /// </summary>
    /// <param name="dayFactor01">Фактор дня 0..1 из <see cref="RenderPlanetLighting.DayFactor01"/>.</param>
    public static double EmissiveNightScale(double dayFactor01)
    {
        double day = LightingMath.ClampFinite(dayFactor01, 0.0, 1.0, 0.0);
        return 0.85 + (0.30 * (1.0 - day));
    }

    /// <summary>
    /// Строит список звёздных источников плана без полной сцены: обратные квадраты, активность,
    /// затмения по окклюдерам/отражающим телам, сортировка и обрезка по бюджету.
    /// </summary>
    /// <param name="stars">Звёзды сцены.</param>
    /// <param name="observerAu">Позиция наблюдателя, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="budget">Бюджет освещения.</param>
    /// <param name="occludingBodies">Отражающие тела, заслоняющие звёзды (планеты/луны).</param>
    /// <param name="occluders">Дополнительные сферические окклюдеры.</param>
    /// <param name="excludeReflectorIndex">Индекс тела-наблюдателя, которое не должно заслонять само себя.</param>
    public static IReadOnlyList<RenderStarLight> MapStars(
        IReadOnlyList<StarLightSource>? stars,
        Vector3D observerAu,
        double timeSeconds,
        LightingRenderBudget budget,
        IReadOnlyList<ReflectedLightSource>? occludingBodies = null,
        IReadOnlyList<LightOccluder>? occluders = null,
        int excludeReflectorIndex = -1)
    {
        if (stars is null || stars.Count == 0)
        {
            return Array.Empty<RenderStarLight>();
        }

        Vector3D observer = LightingMath.IsFinite(observerAu) ? observerAu : Vector3D.Zero;
        double time = double.IsFinite(timeSeconds) ? timeSeconds : 0.0;
        int maxStars = Math.Clamp(budget.MaxStarSources, LightingRenderBudget.MinStarSources, LightingRenderBudget.MaxStarSourcesLimit);
        var mapped = new List<RenderStarLight>(Math.Min(stars.Count, maxStars + 2));
        for (int i = 0; i < stars.Count; i++)
        {
            StarLightSource? star = stars[i];
            StarLightProfile? profile = star?.Profile;
            if (star is null || profile is null || !star.IsEmitting)
            {
                continue;
            }

            Vector3D delta = star.PositionAu - observer;
            double distanceAu = LightingMath.SafeLength(delta);
            Vector3D direction = LightingMath.NormalizeOr(delta, new Vector3D(0.0, 1.0, 0.0));
            double activity = profile.Activity.ModulationFactor(time);
            double relative = profile.RelativeIntensityAtAu(distanceAu) * activity;
            if (!(relative > 0.0) || !double.IsFinite(relative))
            {
                continue;
            }

            LightingRgb color = profile.Color.Normalized();
            if (!(color.MaxChannel > LightingMath.Epsilon))
            {
                continue;
            }

            double visibility = budget.EclipsesEnabled
                ? StarVisibility(
                    observer,
                    direction,
                    distanceAu,
                    profile,
                    occludingBodies,
                    excludeReflectorIndex,
                    occluders)
                : 1.0;
            if (!(visibility > 0.0))
            {
                continue;
            }

            double distanceMeters = Math.Max(distanceAu * StarLightProfile.AuMeters, CosmicLightingModel.MinDistanceMeters);
            mapped.Add(new RenderStarLight
            {
                Name = star.Name,
                SourcePositionAu = star.PositionAu,
                Direction = direction,
                Color = color,
                ColorTemperatureK = profile.ColorTemperatureK,
                RelativeIntensity = relative,
                IlluminanceLux = profile.IlluminanceAtAu(distanceAu) * activity,
                Energy = StarEnergyFor(relative),
                Visibility01 = visibility,
                DistanceAu = distanceAu,
                AngularDiameterDegrees = profile.AngularDiameterDegrees(distanceMeters),
                Activity01 = activity,
                IsPrimary = false,
            });
        }

        SortStars(mapped);
        if (mapped.Count > maxStars)
        {
            mapped.RemoveRange(maxStars, mapped.Count - maxStars);
        }

        if (mapped.Count > 0)
        {
            mapped[0] = mapped[0] with { IsPrimary = true };
        }

        return mapped.Count == 0 ? Array.Empty<RenderStarLight>() : mapped;
    }

    /// <summary>
    /// Строит план освещения планеты для планетных шейдеров: главное/второе солнце, ambient,
    /// ночная подсветка и закатный оттенок. Затмения считаются по другим телам (само тело исключается).
    /// </summary>
    /// <param name="stars">Звёзды сцены.</param>
    /// <param name="bodyPositionAu">Позиция центра планеты, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="budget">Бюджет освещения.</param>
    /// <param name="atmosphere">Атмосфера планеты (или <see langword="null"/> для вакуума).</param>
    /// <param name="surfaceAltitudeKm">Высота точки над опорным уровнем атмосферы, км.</param>
    /// <param name="occludingBodies">Другие тела системы (для затмений).</param>
    /// <param name="selfReflectorIndex">Индекс самой планеты в списке тел (исключается из затмений).</param>
    /// <param name="surfaceNormal">Нормаль точки поверхности (нулевая — без день/ночь).</param>
    /// <param name="exposureBiasEv">Творческая поправка экспозиции, EV.</param>
    public static RenderPlanetLighting ForPlanet(
        IReadOnlyList<StarLightSource>? stars,
        Vector3D bodyPositionAu,
        double timeSeconds,
        LightingRenderBudget budget,
        AtmosphereProfile? atmosphere = null,
        double surfaceAltitudeKm = 0.0,
        IReadOnlyList<ReflectedLightSource>? occludingBodies = null,
        int selfReflectorIndex = -1,
        Vector3D surfaceNormal = default,
        double exposureBiasEv = 0.0)
    {
        IReadOnlyList<RenderStarLight> mapped = MapStars(
            stars,
            bodyPositionAu,
            timeSeconds,
            budget,
            occludingBodies,
            null,
            selfReflectorIndex);
        RenderStarLight? primary = mapped.Count > 0 ? mapped[0] : null;
        RenderStarLight? secondary = mapped.Count > 1 ? mapped[1] : null;
        if (!budget.SupportsSecondaryStar)
        {
            secondary = null;
        }

        LightingRgb fillColor = LightingRgb.Zero;
        double fillEnergy = 0.0;
        for (int i = 2; i < mapped.Count; i++)
        {
            fillColor += mapped[i].Color * mapped[i].RelativeIntensity;
            fillEnergy += mapped[i].RelativeIntensity;
        }

        bool hasNormal = LightingMath.IsFinite(surfaceNormal) && surfaceNormal.Length > LightingMath.Epsilon;
        Vector3D normal = hasNormal ? surfaceNormal.Normalized() : Vector3D.Zero;
        double elevation = hasNormal && primary is { } primaryStar
            ? Math.Asin(LightingMath.ClampCosine(Vector3D.Dot(normal, primaryStar.Direction))) * (180.0 / Math.PI)
            : 0.0;
        double dayFactor = hasNormal
            ? AtmosphericLighting.SurfaceDayFactor01(elevation, TwilightWidthDegrees(budget))
            : (primary is null ? 0.0 : 0.5);
        DayPhase phase = hasNormal
            ? AtmosphericLighting.PhaseForElevation(elevation)
            : (primary is null ? DayPhase.Night : DayPhase.Day);

        double altitude = LightingMath.ClampFinite(surfaceAltitudeKm, 0.0, 1.0e6, 0.0);
        AtmosphericTransfer transfer = atmosphere is not null
            ? AtmosphericLighting.Compute(atmosphere, altitude, elevation, budget.AtmosphericScatterEnabled)
            : AtmosphericTransfer.Vacuum;

        double primaryRelative = primary?.RelativeIntensity ?? 0.0;
        double skyDrive = transfer.SkyBrightness01
            * Math.Clamp(primaryRelative, 0.0, 1.0)
            * (0.35 + (0.65 * dayFactor));
        LightingRgb ambient = LightingContext.DeepSpaceAmbient;
        if (transfer.HasAtmosphere && skyDrive > 0.0)
        {
            ambient += transfer.SkyColor.Normalized() * (0.20 * skyDrive);
        }

        if (budget.AtmosphericScatterEnabled && transfer.HasAtmosphere)
        {
            double extinction = LightingMath.ClampFinite(transfer.Transmission.Luminance, 0.0, 1.0, 1.0);
            if (extinction < 1.0)
            {
                ambient = ambient * (0.55 + (0.45 * extinction));
            }
        }

        double nightBounce = double.IsFinite(budget.NightBounceScale01)
            ? budget.NightBounceScale01 * (0.40 + (0.60 * Math.Clamp(primaryRelative, 0.0, 1.0)))
            : 0.0;
        nightBounce = Math.Clamp(nightBounce, 0.0, 0.5);
        LightingRgb nightColor = primary is { } nightStar
            ? LightingRgb.Lerp(nightStar.Color, LightingContext.DeepSpaceAmbient.Normalized(), 0.35).Normalized()
            : LightingContext.DeepSpaceAmbient.Normalized();

        LightingRgb sunset = primary is { } sunsetStar
            ? LightingRgb.Lerp(
                sunsetStar.Color,
                AtmosphericLighting.SunsetSkyTint,
                transfer.HasAtmosphere ? 0.65 : 0.25).Normalized()
            : AtmosphericLighting.SunsetSkyTint;
        double sunsetStrength = transfer.HasAtmosphere
            ? Math.Clamp(0.45 + (0.55 * transfer.Twilight01), 0.45, 1.0)
            : 0.25;

        double exposureLux = Math.Max(primary?.IlluminanceLux ?? 0.0, 1.0e-4);
        double exposureEv = CosmicLightingModel.ExposureEvFor(exposureLux);
        double compensation = Math.Clamp(
            (CosmicLightingModel.SunNoonExposureEv - exposureEv) + exposureBiasEv,
            -20.0,
            30.0);

        return new RenderPlanetLighting
        {
            Budget = budget,
            Stars = mapped,
            Primary = primary,
            Secondary = secondary,
            AdditionalFillColor = fillColor.MaxChannel > LightingMath.Epsilon ? fillColor.Normalized() : LightingRgb.Zero,
            AdditionalFillEnergy = LightingMath.Safe(fillEnergy),
            AmbientColor = ambient,
            AmbientEnergy = LightingMath.Safe(ambient.Luminance),
            NightBounce = nightBounce,
            NightBounceColor = nightColor,
            SunsetColor = sunset,
            SunsetStrength = sunsetStrength,
            Twilight01 = transfer.Twilight01,
            DayFactor01 = dayFactor,
            Phase = phase,
            SunElevationDegrees = elevation,
            EclipseVisibility01 = primary?.Visibility01 ?? 0.0,
            TerminatorSoftness = LightingMath.ClampFinite(budget.TerminatorSoftness, 0.25, 3.0, 1.0),
        };
    }

    /// <summary>
    /// Строит план для точки наблюдения через <see cref="CosmicLightingModel"/>: звёзды, отражённый
    /// свет, локальные источники, затмения и атмосфера. Для многократных выборок в кадре удобнее
    /// держать один <see cref="CosmicLightingModel"/> и вызывать <see cref="FromSample"/>.
    /// </summary>
    /// <param name="stars">Звёзды сцены.</param>
    /// <param name="positionAu">Позиция наблюдателя, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="budget">Бюджет освещения.</param>
    /// <param name="atmosphere">Атмосфера точки (или <see langword="null"/> в вакууме).</param>
    /// <param name="surfaceAltitudeKm">Высота над опорным уровнем атмосферы, км.</param>
    /// <param name="reflectors">Отражающие тела (планеты/луны/кольца).</param>
    /// <param name="localLights">Локальные источники.</param>
    /// <param name="occluders">Дополнительные окклюдеры.</param>
    /// <param name="exposureBiasEv">Творческая поправка экспозиции, EV.</param>
    public static RenderLightPlan ForObserver(
        IReadOnlyList<StarLightSource>? stars,
        Vector3D positionAu,
        double timeSeconds,
        LightingRenderBudget budget,
        AtmosphereProfile? atmosphere = null,
        double surfaceAltitudeKm = 0.0,
        IReadOnlyList<ReflectedLightSource>? reflectors = null,
        IReadOnlyList<LocalLightSource>? localLights = null,
        IReadOnlyList<LightOccluder>? occluders = null,
        double exposureBiasEv = 0.0)
    {
        var context = new LightingContext
        {
            Stars = stars ?? Array.Empty<StarLightSource>(),
            Reflectors = reflectors ?? Array.Empty<ReflectedLightSource>(),
            LocalLights = localLights ?? Array.Empty<LocalLightSource>(),
            Occluders = occluders ?? Array.Empty<LightOccluder>(),
            Atmosphere = atmosphere,
            SurfaceAltitudeKm = surfaceAltitudeKm,
            Settings = SettingsFor(budget, exposureBiasEv),
        };
        LightingSample sample = new CosmicLightingModel(context).Sample(positionAu, Vector3D.Zero, timeSeconds);
        return FromSample(sample, budget);
    }

    /// <summary>
    /// Маппинг готовой выборки <see cref="CosmicLightingModel"/> в параметры рендера: звёздные вклады
    /// → цвет/энергия/направление, отражённые и локальные вклады → ночная подсветка/OmniLight,
    /// ambient/небо/сумерки → фон и туманность.
    /// </summary>
    /// <param name="sample">Выборка освещения.</param>
    /// <param name="budget">Бюджет освещения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="sample"/> равен <see langword="null"/>.</exception>
    public static RenderLightPlan FromSample(LightingSample sample, LightingRenderBudget budget)
    {
        ArgumentNullException.ThrowIfNull(sample);
        IReadOnlyList<LightContribution> contributions = sample.Contributions ?? Array.Empty<LightContribution>();
        int maxStars = Math.Clamp(budget.MaxStarSources, LightingRenderBudget.MinStarSources, LightingRenderBudget.MaxStarSourcesLimit);
        var stars = new List<RenderStarLight>(Math.Min(contributions.Count, maxStars + 2));
        LightingRgb reflectedColorSum = LightingRgb.Zero;
        double reflectedIntensity = 0.0;
        LightingRgb localColorSum = LightingRgb.Zero;
        double localIntensity = 0.0;
        int localCount = 0;
        for (int i = 0; i < contributions.Count; i++)
        {
            LightContribution contribution = contributions[i];
            if (contribution is null)
            {
                continue;
            }

            switch (contribution.Kind)
            {
                case LightContributionKind.Star:
                    if (stars.Count < maxStars && contribution.Intensity > 0.0)
                    {
                        stars.Add(new RenderStarLight
                        {
                            Name = contribution.Name,
                            Direction = contribution.Direction,
                            Color = contribution.Color.Normalized(),
                            ColorTemperatureK = stars.Count == 0 ? sample.DominantColorTemperatureK : 0.0,
                            RelativeIntensity = contribution.Intensity,
                            IlluminanceLux = contribution.IlluminanceLux,
                            Energy = StarEnergyFor(contribution.Intensity),
                            Visibility01 = contribution.Visibility01,
                            AngularDiameterDegrees = 0.0,
                            Activity01 = 1.0,
                            IsPrimary = false,
                        });
                    }

                    break;

                case LightContributionKind.Reflected:
                    reflectedColorSum += contribution.Color * contribution.Intensity;
                    reflectedIntensity += contribution.Intensity;
                    break;

                case LightContributionKind.Local:
                    if (budget.LocalLightsEnabled)
                    {
                        localColorSum += contribution.Color * contribution.Intensity;
                        localIntensity += contribution.Intensity;
                        localCount++;
                    }

                    break;
            }
        }

        SortStars(stars);
        if (stars.Count > 0)
        {
            stars[0] = stars[0] with { IsPrimary = true };
        }

        LightingRgb primaryColor = stars.Count > 0 ? stars[0].Color : sample.Color.Normalized();
        double primaryEnergy = stars.Count > 0 ? stars[0].Energy : StarEnergyFor(sample.Intensity);
        double primaryRelative = stars.Count > 0 ? stars[0].RelativeIntensity : sample.Intensity;
        double nightBounce = budget.NightBounceScale01
            * (0.40 + (0.60 * Math.Clamp(primaryRelative, 0.0, 1.0)))
            + (0.50 * Math.Clamp(reflectedIntensity, 0.0, 1.0));
        nightBounce = Math.Clamp(double.IsFinite(nightBounce) ? nightBounce : 0.0, 0.0, 0.5);
        LightingRgb nightColor = reflectedIntensity > LightingMath.Epsilon
            ? LightingRgb.Lerp(primaryColor, reflectedColorSum.Normalized(), 0.45).Normalized()
            : primaryColor;
        LightingRgb sunset = LightingRgb.Lerp(
            primaryColor,
            AtmosphericLighting.SunsetSkyTint,
            sample.Twilight01 > 0.05 ? 0.65 : 0.30).Normalized();
        double starBrightness = Math.Clamp(
            1.35 * (0.80 + (0.20 * Math.Clamp(primaryEnergy / ReferenceStarEnergy, 0.0, 4.0))),
            0.80,
            2.20);

        return new RenderLightPlan
        {
            Budget = budget,
            Stars = stars.Count == 0 ? Array.Empty<RenderStarLight>() : stars,
            Primary = stars.Count > 0 ? stars[0] : null,
            Secondary = budget.SupportsSecondaryStar && stars.Count > 1 ? stars[1] : null,
            AdditionalFillColor = stars.Count > 2 ? AdditionalFill(stars) : LightingRgb.Zero,
            AdditionalFillEnergy = SumAdditionalFillEnergy(stars),
            AmbientColor = sample.AmbientColor.Sanitized(),
            AmbientEnergy = LightingMath.Safe(sample.AmbientIntensity),
            NightBounce = nightBounce,
            NightBounceColor = nightColor,
            ReflectedIntensity = LightingMath.Safe(reflectedIntensity),
            ReflectedColor = reflectedIntensity > LightingMath.Epsilon ? reflectedColorSum.Normalized() : LightingRgb.Zero,
            LocalIntensity = LightingMath.Safe(localIntensity),
            LocalColor = localIntensity > LightingMath.Epsilon ? localColorSum.Normalized() : LightingRgb.Zero,
            LocalEnergy = LocalEnergyFor(localIntensity),
            LocalSourceCount = localCount,
            SunsetColor = sunset,
            Twilight01 = Math.Clamp(double.IsFinite(sample.Twilight01) ? sample.Twilight01 : 0.0, 0.0, 1.0),
            NebulaColor = NebulaColorFor(primaryColor, sample.AmbientColor, warm: IsWarmStar(stars.Count > 0 ? stars[0] : null)),
            NebulaSecondaryColor = NebulaSecondaryColorFor(primaryColor, sample.AmbientColor),
            NebulaWarmth = NebulaWarmthFor(stars.Count > 0 ? stars[0] : null, sample.Twilight01),
            StarBrightness = starBrightness,
            ExposureEv = LightingMath.Safe(sample.RecommendedExposureEv),
            ExposureCompensationEv = LightingMath.Safe(sample.ExposureCompensationEv),
            HasLight = sample.HasLight || stars.Count > 0 || reflectedIntensity > 0.0 || localIntensity > 0.0,
        };
    }

    /// <summary>Компактное описание плана для журнала/QA (без культуры).</summary>
    public string Describe()
    {
        string primary = Primary is { } star
            ? string.Create(CultureInfo.InvariantCulture, $"{star.Name} {star.ColorTemperatureK:0} K, E {star.Energy:0.00}")
            : "нет";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"звёзд {Stars.Count}, главная {primary}, отражено {ReflectedIntensity:0.0000}, "
            + $"локально {LocalIntensity:0.0000} ({LocalSourceCount}), ambient {AmbientEnergy:0.000}, "
            + $"ночная подсветка {NightBounce:0.00}, {Budget.Describe()}");
    }

    private static LightingSettings SettingsFor(LightingRenderBudget budget, double exposureBiasEv)
        => new()
        {
            TwilightWidthDegrees = TwilightWidthDegrees(budget),
            EnableAtmosphericScattering = budget.AtmosphericScatterEnabled,
            EnableEclipses = budget.EclipsesEnabled,
            EnableReflectedLight = budget.ReflectedLightEnabled,
            ExposureBiasEv = exposureBiasEv,
            MaxContributions = Math.Max(4, budget.MaxStarSources + budget.MaxLocalLights + 4),
        };

    private static double StarVisibility(
        Vector3D position,
        Vector3D toStarDirection,
        double starDistanceAu,
        StarLightProfile profile,
        IReadOnlyList<ReflectedLightSource>? occludingBodies,
        int excludeReflectorIndex,
        IReadOnlyList<LightOccluder>? occluders)
    {
        bool hasBodies = occludingBodies is { Count: > 0 };
        bool hasOccluders = occluders is { Count: > 0 };
        if (!hasBodies && !hasOccluders)
        {
            return 1.0;
        }

        double starDistanceMeters = Math.Max(starDistanceAu * StarLightProfile.AuMeters, CosmicLightingModel.MinDistanceMeters);
        double starAngular = profile.AngularRadiusRadians(starDistanceMeters);
        if (!(starAngular > 0.0) || starAngular >= Math.PI * 0.5)
        {
            return 1.0;
        }

        double visibility = 1.0;
        if (hasOccluders)
        {
            for (int i = 0; i < occluders!.Count && visibility > 0.0; i++)
            {
                LightOccluder occluder = occluders[i];
                visibility *= OccluderFactor(
                    position,
                    toStarDirection,
                    starDistanceAu,
                    starAngular,
                    occluder.PositionAu,
                    occluder.RadiusAu,
                    occluder.Transparency01);
            }
        }

        if (hasBodies)
        {
            for (int i = 0; i < occludingBodies!.Count && visibility > 0.0; i++)
            {
                if (i == excludeReflectorIndex)
                {
                    continue;
                }

                ReflectedLightSource body = occludingBodies[i];
                visibility *= OccluderFactor(
                    position,
                    toStarDirection,
                    starDistanceAu,
                    starAngular,
                    body.PositionAu,
                    body.IsRing ? 0.0 : body.RadiusAu,
                    0.0);
            }
        }

        return Math.Clamp(visibility, 0.0, 1.0);
    }

    private static double OccluderFactor(
        Vector3D position,
        Vector3D toStarDirection,
        double starDistanceAu,
        double starAngular,
        Vector3D occluderPosition,
        double occluderRadiusAu,
        double transparency)
    {
        if (!(occluderRadiusAu > 0.0) || occluderRadiusAu > LightOccluder.MaxRadiusAu || transparency >= 1.0)
        {
            return 1.0;
        }

        Vector3D delta = occluderPosition - position;
        double occluderDistanceAu = LightingMath.SafeLength(delta);
        if (!(occluderDistanceAu > LightingMath.Epsilon) || occluderDistanceAu >= starDistanceAu)
        {
            return 1.0;
        }

        Vector3D direction = LightingMath.NormalizeOr(delta, new Vector3D(0.0, 1.0, 0.0));
        double cosAngle = LightingMath.ClampCosine(Vector3D.Dot(toStarDirection, direction));
        if (cosAngle <= 0.0)
        {
            return 1.0;
        }

        double separation = Math.Acos(cosAngle);
        double occluderAngular = occluderDistanceAu <= occluderRadiusAu
            ? Math.PI * 0.5
            : Math.Asin(Math.Clamp(occluderRadiusAu / occluderDistanceAu, 0.0, 1.0));
        if (separation >= starAngular + occluderAngular)
        {
            return 1.0;
        }

        double coverage = CosmicLightingModel.DiscOverlapFraction(starAngular, occluderAngular, separation);
        double opacity = 1.0 - LightingMath.ClampFinite(transparency, 0.0, 1.0, 0.0);
        return Math.Clamp(1.0 - (coverage * opacity), 0.0, 1.0);
    }

    private static void SortStars(List<RenderStarLight> stars)
    {
        // Устойчивая сортировка вставками: детерминированный порядок при равных интенсивностях.
        for (int i = 1; i < stars.Count; i++)
        {
            RenderStarLight current = stars[i];
            int j = i - 1;
            while (j >= 0 && stars[j].RelativeIntensity < current.RelativeIntensity)
            {
                stars[j + 1] = stars[j];
                j--;
            }

            stars[j + 1] = current;
        }
    }

    private static LightingRgb AdditionalFill(IReadOnlyList<RenderStarLight> stars)
    {
        LightingRgb sum = LightingRgb.Zero;
        for (int i = 2; i < stars.Count; i++)
        {
            sum += stars[i].Color * stars[i].RelativeIntensity;
        }

        return sum.MaxChannel > LightingMath.Epsilon ? sum.Normalized() : LightingRgb.Zero;
    }

    private static double SumAdditionalFillEnergy(IReadOnlyList<RenderStarLight> stars)
    {
        double sum = 0.0;
        for (int i = 2; i < stars.Count; i++)
        {
            sum += stars[i].RelativeIntensity;
        }

        return LightingMath.Safe(sum);
    }

    private static bool IsWarmStar(RenderStarLight? star)
        => star is { } value && value.ColorTemperatureK > 0.0 && value.ColorTemperatureK < 4_800.0;

    private static LightingRgb NebulaColorFor(LightingRgb starColor, LightingRgb ambient, bool warm)
    {
        LightingRgb baseColor = new(0.10, 0.20, 0.32);
        LightingRgb tint = starColor.MaxChannel > LightingMath.Epsilon ? starColor.Normalized() : LightingRgb.White;
        if (warm)
        {
            tint = LightingRgb.Lerp(tint, new LightingRgb(0.55, 0.30, 0.18), 0.35);
        }

        LightingRgb color = LightingRgb.Lerp(baseColor, tint * 0.32, 0.18);
        color += ambient.Normalized() * 0.04;
        return color.Sanitized();
    }

    private static LightingRgb NebulaSecondaryColorFor(LightingRgb starColor, LightingRgb ambient)
    {
        LightingRgb baseColor = new(0.72, 0.16, 0.30);
        LightingRgb tint = starColor.MaxChannel > LightingMath.Epsilon ? starColor.Normalized() : LightingRgb.White;
        LightingRgb color = LightingRgb.Lerp(baseColor, tint * 0.75, 0.12);
        color += ambient.Normalized() * 0.03;
        return color.Sanitized();
    }

    private static double NebulaWarmthFor(RenderStarLight? star, double twilight01)
    {
        double baseWarmth = 0.55;
        if (star is { } value && value.ColorTemperatureK > 0.0)
        {
            baseWarmth += value.ColorTemperatureK < 4_800.0 ? 0.12 : (value.ColorTemperatureK > 10_000.0 ? -0.12 : 0.0);
        }

        baseWarmth += (double.IsFinite(twilight01) ? Math.Clamp(twilight01, 0.0, 1.0) : 0.0) * 0.05;
        return Math.Clamp(baseWarmth, 0.0, 1.0);
    }
}