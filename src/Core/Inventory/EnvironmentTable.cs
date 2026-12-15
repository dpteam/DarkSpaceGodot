using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Inventory;

/// <summary>Наблюдаемый профиль среды на поверхности планеты.</summary>
/// <param name="PlanetType">Тип планеты.</param>
/// <param name="IsLandable">Можно ли садиться (газовые гиганты — нет).</param>
/// <param name="Breathable">Пригодна ли атмосфера для «Конвертора воздуха».</param>
/// <param name="PressureKPa">Давление, кПа.</param>
/// <param name="BaseTemperatureC">Базовая температура типа/планеты, °C.</param>
/// <param name="TemperatureC">Эффективная температура с учётом дня/ночи и погоды, °C.</param>
/// <param name="GravityG">Гравитация в g.</param>
/// <param name="RadiationLevel">Уровень радиации 0..1.</param>
/// <param name="ToxicityLevel">Уровень токсичности 0..1.</param>
/// <param name="DustLevel">Уровень пыли 0..1 (фильтр снижает расход O2).</param>
/// <param name="OxygenDrainPerSecond">Расход кислорода скафандра, секунд в секунду.</param>
/// <param name="HeatingEnergyPerSecond">Требуемая энергия обогрева, единиц/с.</param>
/// <param name="CoolingEnergyPerSecond">Требуемая энергия охлаждения, единиц/с.</param>
/// <param name="Weather">Текущая погода.</param>
/// <param name="WeatherIntensity01">Интенсивность погоды 0..1.</param>
/// <param name="IsNight">Сейчас ночь.</param>
/// <param name="AtmosphereSummary">Краткое русское описание атмосферы.</param>
public sealed record EnvironmentProfile(
    PlanetType PlanetType,
    bool IsLandable,
    bool Breathable,
    double PressureKPa,
    double BaseTemperatureC,
    double TemperatureC,
    double GravityG,
    double RadiationLevel,
    double ToxicityLevel,
    double DustLevel,
    double OxygenDrainPerSecond,
    double HeatingEnergyPerSecond,
    double CoolingEnergyPerSecond,
    WeatherKind Weather,
    double WeatherIntensity01,
    bool IsNight,
    string AtmosphereSummary)
{
    /// <summary>Есть ли у планеты заметная атмосфера (давление ≥ 1 кПа).</summary>
    public bool HasAtmosphere => PressureKPa >= 1.0;

    /// <summary>Есть ли активная погода (не ясно).</summary>
    public bool HasWeather => Weather != WeatherKind.Clear && WeatherIntensity01 > 0;
}

/// <summary>
/// Детерминированные таблицы среды по типам планет, погоды и цикла дня/ночи.
/// </summary>
/// <remarks>
/// Все значения — чистые функции от типа планеты, её температуры/гравитации, сида площадки и
/// игрового времени. Внутри нет <c>System.Random</c>, <c>DateTime.Now</c> и тригонометрии.
/// </remarks>
public static class EnvironmentTable
{
    /// <summary>Порог холода, ниже которого скафандр тратит энергию на обогрев, °C.</summary>
    public const double ColdThresholdC = -10.0;

    /// <summary>Порог жары, выше которого скафандр тратит энергию на охлаждение, °C.</summary>
    public const double HotThresholdC = 45.0;

    /// <summary>Длительность цикла погоды в игровых секундах.</summary>
    public const int WeatherCycleSeconds = 90;

    private sealed record WeatherEntry(WeatherKind Kind, int Weight);

    private sealed record TypeProfile(
        double BaseTemperatureC,
        double PressureKPa,
        bool Breathable,
        double RadiationLevel,
        double ToxicityLevel,
        double DustLevel,
        double OxygenDrainPerSecond,
        double DefaultGravityG,
        double DayNightSwingC,
        WeatherEntry[] Weather,
        string AtmosphereSummary);

    private static readonly WeatherEntry[] NoWeather = Array.Empty<WeatherEntry>();

    private static readonly TypeProfile Rocky = new(
        -40, 0.3, false, 0.02, 0.0, 0.5, 1.0, 0.6, 35,
        new[] { new WeatherEntry(WeatherKind.Clear, 70), new WeatherEntry(WeatherKind.DustStorm, 30) },
        "Разреженная пыльная атмосфера; дышать нечем.");

    private static readonly TypeProfile Desert = new(
        55, 1.2, false, 0.02, 0.0, 0.8, 1.0, 0.8, 40,
        new[] { new WeatherEntry(WeatherKind.Clear, 55), new WeatherEntry(WeatherKind.DustStorm, 45) },
        "Разреженная пыльная атмосфера; дышать нечем.");

    private static readonly TypeProfile Oceanic = new(
        18, 101.3, true, 0.01, 0.0, 0.1, 0.5, 1.0, 10,
        new[] { new WeatherEntry(WeatherKind.Clear, 60), new WeatherEntry(WeatherKind.Rain, 40) },
        "Азотно-кислородная атмосфера, пригодная для конвертера.");

    private static readonly TypeProfile Jungle = new(
        28, 103.0, true, 0.01, 0.05, 0.2, 0.5, 1.0, 8,
        new[] { new WeatherEntry(WeatherKind.Clear, 55), new WeatherEntry(WeatherKind.Rain, 45) },
        "Влажная биосфера; конвертер работает, но душно.");

    private static readonly TypeProfile Ice = new(
        -120, 8.0, false, 0.03, 0.0, 0.3, 1.0, 0.65, 25,
        new[] { new WeatherEntry(WeatherKind.Clear, 40), new WeatherEntry(WeatherKind.Snowstorm, 60) },
        "Разреженная криоатмосфера; метели и обморожение.");

    private static readonly TypeProfile Volcanic = new(
        320, 250.0, false, 0.08, 0.4, 0.6, 1.0, 1.3, 25,
        new[] { new WeatherEntry(WeatherKind.Clear, 55), new WeatherEntry(WeatherKind.AshFall, 45) },
        "Горячая ядовитая атмосфера; пепел и лавовые трещины.");

    private static readonly TypeProfile Toxic = new(
        45, 220.0, false, 0.06, 0.8, 0.4, 1.0, 1.1, 15,
        new[] { new WeatherEntry(WeatherKind.Clear, 45), new WeatherEntry(WeatherKind.AcidRain, 35), new WeatherEntry(WeatherKind.ToxicFog, 20) },
        "Агрессивная кислотная атмосфера; без фильтра не выжить.");

    private static readonly TypeProfile Radioactive = new(
        -5, 15.0, false, 0.9, 0.0, 0.5, 1.0, 1.0, 20,
        new[] { new WeatherEntry(WeatherKind.Clear, 70), new WeatherEntry(WeatherKind.RadiationBurst, 30) },
        "Радиоактивная пылевая атмосфера; нужен антирад.");

    private static readonly TypeProfile Exotic = new(
        5, 60.0, false, 0.25, 0.25, 0.3, 1.0, 0.9, 30,
        new[] { new WeatherEntry(WeatherKind.Clear, 60), new WeatherEntry(WeatherKind.ExoticAnomaly, 40) },
        "Нестабильная аномальная атмосфера; законы физики вежливо уточняются.");

    private static readonly TypeProfile GasGiant = new(
        -140, 100_000.0, false, 0.2, 0.1, 1.0, 0.0, 2.5, 0, NoWeather,
        "Плотная газовая атмосфера; посадка запрещена.");

    /// <summary>Возвращает true, если планета данного типа сажается.</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static bool IsLandable(PlanetType planetType) => planetType != PlanetType.GasGiant;

    /// <summary>Возвращает true, если атмосфера типа в принципе пригодна для конвертера.</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static bool IsBreathable(PlanetType planetType) => GetProfile(planetType).Breathable;

    /// <summary>Возвращает длительность суточного цикла площадки (180–420 игровых секунд).</summary>
    /// <param name="siteSeed">Сид площадки/планеты.</param>
    public static int DayCycleSeconds(ulong siteSeed)
        => 180 + (int)(SeedHelper.Combine(siteSeed, "day-cycle") % 241UL);

    /// <summary>Определяет, ночь ли на площадке в данный момент.</summary>
    /// <param name="siteSeed">Сид площадки/планеты.</param>
    /// <param name="simSeconds">Игровое время, секунды.</param>
    public static bool IsNightAt(ulong siteSeed, double simSeconds)
    {
        double time = double.IsFinite(simSeconds) && simSeconds > 0 ? simSeconds : 0;
        int cycleSeconds = DayCycleSeconds(siteSeed);
        double offset = (SeedHelper.Combine(siteSeed, "day-phase") % 1000UL) / 1000.0;
        double phase = ((time / cycleSeconds) + offset) % 1.0;
        return phase >= 0.5;
    }

    /// <summary>Строит профиль среды по типу планеты, температуре и гравитации на заданный момент.</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="planetTemperatureC">Средняя температура планеты; NaN/∞ — табличная.</param>
    /// <param name="gravityG">Гравитация в g; ≤ 0/NaN — табличная.</param>
    /// <param name="siteSeed">Сид площадки/планеты.</param>
    /// <param name="simSeconds">Игровое время, секунды.</param>
    /// <param name="breathableOverride">Переопределение пригодности атмосферы (климатическая модель).</param>
    public static EnvironmentProfile Resolve(
        PlanetType planetType,
        double planetTemperatureC,
        double gravityG,
        ulong siteSeed,
        double simSeconds,
        bool? breathableOverride = null)
    {
        TypeProfile profile = GetProfile(planetType);
        bool landable = planetType != PlanetType.GasGiant;
        bool breathable = landable && (breathableOverride ?? profile.Breathable);
        double baseTemperature = double.IsFinite(planetTemperatureC) ? planetTemperatureC : profile.BaseTemperatureC;
        double gravity = double.IsFinite(gravityG) && gravityG > 0 ? gravityG : profile.DefaultGravityG;
        double time = double.IsFinite(simSeconds) && simSeconds > 0 ? simSeconds : 0;

        bool isNight = IsNightAt(siteSeed, time);
        WeatherRoll weather = ResolveWeather(profile, planetType, siteSeed, time);
        double dayNightDelta = isNight ? -profile.DayNightSwingC : profile.DayNightSwingC * 0.35;
        double temperature = baseTemperature + dayNightDelta + weather.TemperatureDeltaC;
        double radiation = Math.Clamp(profile.RadiationLevel + weather.RadiationDelta, 0, 1);
        double toxicity = Math.Clamp(profile.ToxicityLevel + weather.ToxicityDelta, 0, 1);
        double dust = Math.Clamp(profile.DustLevel + weather.DustDelta, 0, 1);

        double heating = temperature < ColdThresholdC
            ? Math.Min(4.0, (ColdThresholdC - temperature) * 0.012)
            : 0;
        double cooling = temperature > HotThresholdC
            ? Math.Min(4.0, (temperature - HotThresholdC) * 0.01)
            : 0;

        double oxygenDrain = landable ? profile.OxygenDrainPerSecond : 0;
        return new EnvironmentProfile(
            planetType,
            landable,
            breathable,
            profile.PressureKPa,
            baseTemperature,
            temperature,
            gravity,
            radiation,
            toxicity,
            dust,
            oxygenDrain,
            heating,
            cooling,
            weather.Kind,
            weather.Intensity01,
            isNight,
            profile.AtmosphereSummary);
    }

    /// <summary>Строит профиль среды с табличными температурой и гравитацией.</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="siteSeed">Сид площадки/планеты.</param>
    /// <param name="simSeconds">Игровое время, секунды.</param>
    /// <param name="breathableOverride">Переопределение пригодности атмосферы.</param>
    public static EnvironmentProfile Resolve(
        PlanetType planetType,
        ulong siteSeed,
        double simSeconds,
        bool? breathableOverride = null)
    {
        TypeProfile profile = GetProfile(planetType);
        return Resolve(planetType, profile.BaseTemperatureC, profile.DefaultGravityG, siteSeed, simSeconds, breathableOverride);
    }

    private static WeatherRoll ResolveWeather(
        TypeProfile profile,
        PlanetType planetType,
        ulong siteSeed,
        double simSeconds)
    {
        if (profile.Weather.Length == 0)
        {
            return new WeatherRoll(WeatherKind.Clear, 0, 0, 0, 0, 0);
        }

        long cycleIndex = (long)Math.Floor(simSeconds / WeatherCycleSeconds);
        ulong hash = SeedHelper.Combine(
            siteSeed,
            SeedHelper.FromString("weather"),
            unchecked((ulong)cycleIndex),
            (ulong)(uint)(int)planetType);

        int totalWeight = 0;
        for (int i = 0; i < profile.Weather.Length; i++)
        {
            totalWeight += profile.Weather[i].Weight;
        }

        int pick = (int)(hash % (ulong)totalWeight);
        int accumulated = 0;
        WeatherKind kind = WeatherKind.Clear;
        for (int i = 0; i < profile.Weather.Length; i++)
        {
            accumulated += profile.Weather[i].Weight;
            if (pick < accumulated)
            {
                kind = profile.Weather[i].Kind;
                break;
            }
        }

        double intensity = kind == WeatherKind.Clear ? 0 : 0.35 + ((hash >> 32) % 66UL) / 100.0;
        double tempDelta = kind switch
        {
            WeatherKind.DustStorm => -8.0 * intensity,
            WeatherKind.Snowstorm => -15.0 * intensity,
            WeatherKind.Rain => -3.0 * intensity,
            WeatherKind.AcidRain => -5.0 * intensity,
            WeatherKind.AshFall => 12.0 * intensity,
            WeatherKind.ToxicFog => 3.0 * intensity,
            WeatherKind.RadiationBurst => 5.0 * intensity,
            WeatherKind.ExoticAnomaly => 8.0 * intensity,
            _ => 0,
        };
        double radiationDelta = kind switch
        {
            WeatherKind.RadiationBurst => 0.35 * intensity,
            WeatherKind.ExoticAnomaly => 0.15 * intensity,
            _ => 0,
        };
        double toxicityDelta = kind switch
        {
            WeatherKind.AcidRain => 0.25 * intensity,
            WeatherKind.ToxicFog => 0.2 * intensity,
            WeatherKind.AshFall => 0.1 * intensity,
            WeatherKind.ExoticAnomaly => 0.1 * intensity,
            _ => 0,
        };
        double dustDelta = kind switch
        {
            WeatherKind.DustStorm => 0.3 * intensity,
            WeatherKind.AshFall => 0.2 * intensity,
            WeatherKind.Snowstorm => 0.1 * intensity,
            _ => 0,
        };
        return new WeatherRoll(kind, intensity, tempDelta, radiationDelta, toxicityDelta, dustDelta);
    }

    private static TypeProfile GetProfile(PlanetType planetType) => planetType switch
    {
        PlanetType.Rocky => Rocky,
        PlanetType.GasGiant => GasGiant,
        PlanetType.Ice => Ice,
        PlanetType.Oceanic => Oceanic,
        PlanetType.Volcanic => Volcanic,
        PlanetType.Toxic => Toxic,
        PlanetType.Radioactive => Radioactive,
        PlanetType.Desert => Desert,
        PlanetType.Jungle => Jungle,
        PlanetType.Exotic => Exotic,
        _ => Rocky,
    };

    private readonly record struct WeatherRoll(
        WeatherKind Kind,
        double Intensity01,
        double TemperatureDeltaC,
        double RadiationDelta,
        double ToxicityDelta,
        double DustDelta);
}
