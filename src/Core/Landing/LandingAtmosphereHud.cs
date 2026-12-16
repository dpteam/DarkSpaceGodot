using System;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Atmosphere;

namespace DarkSpace.Core.Landing;

/// <summary>
/// Чистые строки HUD поверхности по атмосферному паспорту <see cref="LandingAtmosphereLook"/>:
/// среда (состав/давление/температура), предупреждения об опасностях, требования к фильтрам и
/// «Конвертеру воздуха», жара/парник и радиационный фон. Без Godot, времени и состояния;
/// форматирование инвариантно к культуре (десятичная точка, пробелы, знаки).
/// </summary>
public static class LandingAtmosphereHud
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Строка среды: состав, давление и температура у поверхности.</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static string EnvironmentLine(in LandingAtmosphereLook atmosphere)
    {
        string pressure = Pressure(atmosphere.SurfacePressureKPa);
        string temperature = Temperature(atmosphere.SurfaceTemperatureC);
        if (!atmosphere.HasAtmosphere)
        {
            return $"СРЕДА · вакуум · {pressure} · {temperature}";
        }

        string composition = string.IsNullOrWhiteSpace(atmosphere.CompositionCode)
            ? "атмосфера"
            : atmosphere.CompositionCode;
        return $"СРЕДА · {composition} · {pressure} · {temperature}";
    }

    /// <summary>Строка опасностей: класс токсичности и честные индексы токсинов/коррозии/ожога/аэрозолей.</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static string HazardLine(in LandingAtmosphereLook atmosphere)
    {
        if (!atmosphere.HasAtmosphere)
        {
            return "ОПАСНО · вакуум · без герметичного скафандра дышать нечем";
        }

        if (atmosphere.IsBreathable)
        {
            string life = atmosphere.HabitabilityClass switch
            {
                AtmosphereHabitabilityClass.Habitable => "жизнь: пригодна",
                AtmosphereHabitabilityClass.Marginal => "жизнь: условно",
                _ => "жизнь: нет",
            };
            return $"ВОЗДУХ ПРИГОДЕН ДЛЯ ДЫХАНИЯ · {life}";
        }

        string title = atmosphere.ToxicityClass switch
        {
            AtmosphereToxicityClass.Lethal => "СМЕРТЕЛЬНАЯ АТМОСФЕРА",
            AtmosphereToxicityClass.Corrosive => "КОРРОЗИВНАЯ АТМОСФЕРА",
            AtmosphereToxicityClass.Toxic => "ТОКСИЧНАЯ АТМОСФЕРА",
            AtmosphereToxicityClass.Irritant => "РАЗДРАЖАЮЩАЯ АТМОСФЕРА",
            _ => "НЕПРИГОДНА ДЛЯ ДЫХАНИЯ",
        };
        var builder = new StringBuilder("ОПАСНО · ");
        builder.Append(title);
        AppendPercent(builder, " · токсины", atmosphere.Toxicity01);
        AppendPercent(builder, " · коррозия", atmosphere.Corrosivity01);
        AppendPercent(builder, " · ожог", atmosphere.RespiratoryBurn01);
        AppendPercent(builder, " · аэрозоли", atmosphere.ParticulateLoad01);
        if (atmosphere.HasAcidClouds)
        {
            builder.Append(" · кислотные облака");
        }

        return builder.ToString();
    }

    /// <summary>Строка требований к защите (фильтры, антикоррозия, «Конвертер воздуха», герметичность).</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static string RequirementsLine(in LandingAtmosphereLook atmosphere)
    {
        if (atmosphere.IsBreathable)
        {
            return "ЗАЩИТА · не требуется · воздух пригоден";
        }

        var builder = new StringBuilder("НУЖНЫ");
        bool any = false;
        AppendRequirement(builder, ref any, atmosphere.RequiresSealedSuit, "герметичный скафандр");
        AppendRequirement(builder, ref any, atmosphere.RequiresAirConverter, "конвертер воздуха");
        AppendRequirement(builder, ref any, atmosphere.RequiresAcidFilter, "кислотостойкий фильтр");
        AppendRequirement(builder, ref any, atmosphere.RequiresParticulateFilter, "фильтр частиц");
        AppendRequirement(builder, ref any, atmosphere.RequiresCorrosionProtection, "антикоррозийная защита");
        if (!any)
        {
            return atmosphere.SupportsAirConverter
                ? "ЗАЩИТА · конвертер воздуха возможен"
                : "ЗАЩИТА · герметичный скафандр";
        }

        return builder.ToString();
    }

    /// <summary>Строка температуры/жары и парникового разогрева.</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static string ThermalLine(in LandingAtmosphereLook atmosphere)
    {
        string label = atmosphere.SurfaceTemperatureC switch
        {
            >= 80.0f => "ЖАРА",
            <= -20.0f => "МОРОЗ",
            _ => "ТЕМПЕРАТУРА",
        };
        string greenhouse = GreenhouseClassLabel(atmosphere.GreenhouseClass);
        return $"{label} {Temperature(atmosphere.SurfaceTemperatureC)} · парник +{Number(atmosphere.GreenhouseDeltaK)} K ({greenhouse})";
    }

    /// <summary>Строка радиационного фона: экранирование и доля радиации, доходящая до поверхности.</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static string RadiationLine(in LandingAtmosphereLook atmosphere)
    {
        string level = atmosphere.RadiationTransmission01 switch
        {
            >= 0.60f => "фон высокий",
            >= 0.25f => "фон средний",
            _ => "фон низкий",
        };
        int transmission = (int)Math.Round(Math.Clamp(atmosphere.RadiationTransmission01, 0.0f, 1.0f) * 100.0f);
        int ultraviolet = (int)Math.Round(Math.Clamp(atmosphere.UltravioletAbsorption01, 0.0f, 1.0f) * 100.0f);
        return $"РАДИАЦИЯ · {level} · к поверхности {transmission}% · УФ {ultraviolet}%";
    }

    /// <summary>Строка погоды: осадки, молнии, ветер, риск пылевых бурь.</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static string WeatherLine(in LandingAtmosphereLook atmosphere)
    {
        var builder = new StringBuilder("ПОГОДА · ");
        if (atmosphere.HasPrecipitation)
        {
            builder.Append(atmosphere.Precipitation switch
            {
                AtmospherePrecipitationKind.AcidRain => atmosphere.PrecipitationReachesSurface
                    ? "кислотный дождь"
                    : "кислотный дождь (испаряется)",
                AtmospherePrecipitationKind.WaterRain => "дождь",
                AtmospherePrecipitationKind.MethaneRain => "метановый дождь",
                AtmospherePrecipitationKind.Snow => "снег",
                AtmospherePrecipitationKind.AshFall => "пеплопад",
                _ => "осадки",
            });
        }
        else
        {
            builder.Append(atmosphere.HasClouds ? "без осадков" : "ясно");
        }

        if (atmosphere.Lightning01 >= 0.15f)
        {
            builder.Append(" · молнии ").Append(Percent(atmosphere.Lightning01));
        }

        builder.Append(" · ветер ").Append(Number(atmosphere.WindSpeedMps)).Append(" м/с");
        if (atmosphere.DustStormRisk01 >= 0.35f)
        {
            builder.Append(" · пыльная буря ").Append(Percent(atmosphere.DustStormRisk01));
        }

        if (atmosphere.VisibilityKm <= 2.0f && atmosphere.HasAtmosphere)
        {
            builder.Append(" · видимость ").Append(Number(Math.Max(0.05f, atmosphere.VisibilityKm))).Append(" км");
        }

        return builder.ToString();
    }

    /// <summary>Короткое предупреждение для уведомления при выходе из корабля (одна строка).</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static string ShortWarning(in LandingAtmosphereLook atmosphere)
    {
        if (atmosphere.IsBreathable)
        {
            return "Атмосфера пригодна для дыхания.";
        }

        if (!atmosphere.HasAtmosphere)
        {
            return "Вакуум: работать только в герметичном скафандре.";
        }

        var builder = new StringBuilder();
        builder.Append(atmosphere.ToxicityClass switch
        {
            AtmosphereToxicityClass.Lethal => "Смертельная атмосфера",
            AtmosphereToxicityClass.Corrosive => "Коррозивная атмосфера",
            AtmosphereToxicityClass.Toxic => "Токсичная атмосфера",
            AtmosphereToxicityClass.Irritant => "Раздражающая атмосфера",
            _ => "Атмосфера непригодна для дыхания",
        });
        if (atmosphere.RequiresSealedSuit)
        {
            builder.Append(": герметичный скафандр обязателен.");
        }
        else if (atmosphere.RequiresAcidFilter || atmosphere.RequiresParticulateFilter)
        {
            builder.Append(": включите фильтры скафандра.");
        }
        else
        {
            builder.Append('.');
        }

        if (atmosphere.CloudOpacity01 >= 0.85f)
        {
            builder.Append(" Видимость почти нулевая.");
        }

        return builder.ToString();
    }

    /// <summary>Есть ли заметная опасность (для цвета строк и предупреждений HUD).</summary>
    /// <param name="atmosphere">Атмосферный паспорт планеты.</param>
    public static bool IsDangerous(in LandingAtmosphereLook atmosphere)
        => !atmosphere.IsBreathable
            && (atmosphere.ToxicityClass >= AtmosphereToxicityClass.Toxic
                || atmosphere.IsHot
                || atmosphere.IsRadiationHigh
                || atmosphere.RequiresSealedSuit
                || atmosphere.PrecipitationCorrosive);

    private static void AppendRequirement(StringBuilder builder, ref bool any, bool required, string label)
    {
        if (!required)
        {
            return;
        }

        builder.Append(" · ");
        builder.Append(label);
        any = true;
    }

    private static void AppendPercent(StringBuilder builder, string label, float value)
        => builder.Append(label).Append(' ').Append(Percent(value));

    private static string Percent(float value)
        => $"{(int)Math.Round(Math.Clamp(value, 0.0f, 1.0f) * 100.0f)}%";

    private static string Pressure(float kilopascals)
    {
        if (!float.IsFinite(kilopascals) || kilopascals <= 0.0f)
        {
            return "0 кПа";
        }

        if (kilopascals >= 250.0f)
        {
            return Number(kilopascals / 101.325f, "0.0") + " атм";
        }

        return kilopascals >= 10.0f
            ? Number(kilopascals, "0") + " кПа"
            : Number(kilopascals, "0.00") + " кПа";
    }

    private static string Temperature(float celsius)
        => Number(celsius, "+0;-0;0") + " °C";

    private static string GreenhouseClassLabel(AtmosphereGreenhouseClass kind) => kind switch
    {
        AtmosphereGreenhouseClass.Negligible => "нет",
        AtmosphereGreenhouseClass.Weak => "слабый",
        AtmosphereGreenhouseClass.Moderate => "умеренный",
        AtmosphereGreenhouseClass.Strong => "сильный",
        AtmosphereGreenhouseClass.Runaway => "неудержимый",
        _ => "неизвестно",
    };

    private static string Number(float value, string format = "0.#")
    {
        float finite = float.IsFinite(value) ? value : 0.0f;
        return finite.ToString(format, Invariant);
    }
}