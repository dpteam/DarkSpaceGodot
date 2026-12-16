using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Тип осадков, выводимый из состава атмосферы и облачного профиля.</summary>
public enum AtmospherePrecipitationKind
{
    /// <summary>Осадков нет.</summary>
    None = 0,

    /// <summary>Кислотный дождь (серная/хлороводородная кислоты; на Венере испаряется, не долетая до поверхности).</summary>
    AcidRain = 1,

    /// <summary>Водный дождь.</summary>
    WaterRain = 2,

    /// <summary>Метановый дождь (Титан).</summary>
    MethaneRain = 3,

    /// <summary>Снег/ледяные кристаллы.</summary>
    Snow = 4,

    /// <summary>Выпадение вулканического пепла или металлосиликатной пыли.</summary>
    AshFall = 5,
}

/// <summary>Погодные явления и ветер, выведенные из состава и облаков (данные, не рендер).</summary>
public sealed record AtmosphereWeather
{
    /// <summary>Тип осадков.</summary>
    public AtmospherePrecipitationKind Precipitation { get; init; }

    /// <summary>Интенсивность осадков (0..1).</summary>
    public double PrecipitationIntensity01 { get; init; }

    /// <summary>Долетают ли осадки до поверхности (ложь, если испаряются в горячей атмосфере).</summary>
    public bool PrecipitationReachesSurface { get; init; }

    /// <summary>Коррозионны ли осадки (кислотный дождь).</summary>
    public bool PrecipitationCorrosive { get; init; }

    /// <summary>Активность молний (0..1).</summary>
    public double LightningActivity01 { get; init; }

    /// <summary>Общая интенсивность бурь (0..1).</summary>
    public double StormIntensity01 { get; init; }

    /// <summary>Риск пылевых/пепельных бурь (0..1).</summary>
    public double DustStormRisk01 { get; init; }

    /// <summary>Средняя скорость ветра у поверхности, м/с.</summary>
    public double WindSpeedMps { get; init; }

    /// <summary>Порывистость (максимальная скорость порыва), м/с.</summary>
    public double GustWindMps { get; init; }

    /// <summary>Покрытие неба облаками (0..1).</summary>
    public double CloudCoverage01 { get; init; }

    /// <summary>Есть ли осадки.</summary>
    public bool HasPrecipitation => Precipitation != AtmospherePrecipitationKind.None && PrecipitationIntensity01 > 0.0;

    /// <summary>Есть ли активная погода (осадки или заметная буря).</summary>
    public bool HasWeather => HasPrecipitation || StormIntensity01 >= 0.25;
}

/// <summary>
/// Детерминированный вывод осадков, молний, бурь и ветра из состава колонки и облачного профиля.
/// </summary>
/// <remarks>
/// Правила: пепел (≥ 0.2) и металлосиликатные облака (≥ 0.3) дают пеплопад; метановые облака при 60…120 К —
/// метановый дождь; сернокислотные облака — кислотный дождь (до поверхности не долетает при T ≥ 420 К);
/// водные облака при T ≥ 273 К — дождь (кислотный при заметных SO2/H2SO4/HCl), при 220…273 К — снег;
/// ледяные перистые облака в холодной тонкой атмосфере — слабый снег; HCl + H2O при давлении ≥ 40 кПа — кислотный дождь.
/// Молнии зависят от конвективной облачности и давления (плюс базовый шторм газовых гигантов).
/// Все вычисления детерминированы и не используют состояние и генераторы случайных чисел.
/// </remarks>
public static class AtmosphereWeatherModel
{
    /// <summary>Порог произведения покрытия и плотности для пеплопада.</summary>
    public const double AshFallThreshold = 0.2;

    /// <summary>Порог произведения покрытия и плотности для метанового дождя.</summary>
    public const double MethaneRainThreshold = 0.15;

    /// <summary>Порог произведения покрытия и плотности для кислотного дождя из кислотных облаков.</summary>
    public const double AcidRainThreshold = 0.2;

    /// <summary>Порог произведения покрытия и плотности для водного дождя/снега.</summary>
    public const double WaterCloudThreshold = 0.12;

    /// <summary>Порог произведения покрытия и плотности для снега из ледяных перистых облаков.</summary>
    public const double IceSnowThreshold = 0.03;

    /// <summary>Температура выше которой кислотный дождь испаряется, не долетая до поверхности, К.</summary>
    public const double AcidRainEvaporationK = 420.0;

    /// <summary>Минимальное давление для «Конвертора воздуха» и кислотного дождя из HCl, кПа.</summary>
    public const double HclAcidRainMinPressureKPa = 40.0;

    /// <summary>
    /// Выводит погоду из колонки; облачный профиль вычисляется автоматически.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <returns>Детерминированная погода.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    public static AtmosphereWeather Derive(AtmosphereColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return Derive(column, AtmosphereCloudModel.Derive(column));
    }

    /// <summary>Выводит погоду из колонки и облачного профиля.</summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <param name="clouds">Облачный профиль.</param>
    /// <returns>Детерминированная погода.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static AtmosphereWeather Derive(AtmosphereColumn column, AtmosphereCloudProfile clouds)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(clouds);
        AtmosphereColumn c = column.Clamped();
        if (c.IsAirless)
        {
            return new AtmosphereWeather();
        }

        AtmosphereComposition comp = c.Composition;
        double pressure = c.SurfacePressureKPa;
        double temperature = c.SurfaceTemperatureK;
        double fSO2 = comp.GetFraction(AtmosphereSpecies.SO2);
        double fH2SO4 = comp.GetFraction(AtmosphereSpecies.H2SO4);
        double fHCl = comp.GetFraction(AtmosphereSpecies.HCl);
        double fDust = comp.GetFraction(AtmosphereSpecies.Dust);
        double fAsh = comp.GetFraction(AtmosphereSpecies.Ash);
        double fSilicate = comp.GetFraction(AtmosphereSpecies.SilicateVapor);
        double fH2O = comp.GetFraction(AtmosphereSpecies.H2O);

        double acidProduct = Product(clouds, AtmosphereCloudType.SulfuricAcid);
        double waterProduct = Product(clouds, AtmosphereCloudType.Water);
        double methaneProduct = Product(clouds, AtmosphereCloudType.Methane);
        double ammoniaProduct = Product(clouds, AtmosphereCloudType.Ammonia);
        double dustProduct = Product(clouds, AtmosphereCloudType.Dust);
        double iceProduct = Product(clouds, AtmosphereCloudType.IceCirrus);
        double ashProduct = Product(clouds, AtmosphereCloudType.VolcanicAsh);
        double hazeProduct = Product(clouds, AtmosphereCloudType.PhotochemicalHaze);
        double metalProduct = Product(clouds, AtmosphereCloudType.MetalSilicate);

        AtmospherePrecipitationKind precipitation = AtmospherePrecipitationKind.None;
        double precipitationIntensity = 0.0;
        bool reachesSurface = false;
        bool corrosive = false;
        bool solid = c.HasSolidSurface;

        if (ashProduct >= AshFallThreshold)
        {
            precipitation = AtmospherePrecipitationKind.AshFall;
            precipitationIntensity = Clamp01(0.35 + (0.65 * ashProduct));
            reachesSurface = true;
        }
        else if (metalProduct >= 0.3)
        {
            precipitation = AtmospherePrecipitationKind.AshFall;
            precipitationIntensity = Clamp01(0.35 + (0.65 * metalProduct));
            reachesSurface = solid;
        }
        else if (methaneProduct >= MethaneRainThreshold && temperature >= 60.0 && temperature <= 120.0)
        {
            precipitation = AtmospherePrecipitationKind.MethaneRain;
            precipitationIntensity = Clamp01(0.25 + (0.75 * methaneProduct));
            reachesSurface = solid;
        }
        else if (acidProduct >= AcidRainThreshold)
        {
            precipitation = AtmospherePrecipitationKind.AcidRain;
            precipitationIntensity = Clamp01(0.25 + (0.75 * acidProduct));
            reachesSurface = solid && temperature < AcidRainEvaporationK;
            corrosive = true;
        }
        else if (waterProduct >= WaterCloudThreshold && solid && temperature >= 273.15 && temperature <= 345.0)
        {
            bool acidified = fSO2 >= 5.0e-5 || fH2SO4 >= 1.0e-5 || fHCl >= 1.0e-4;
            precipitation = acidified ? AtmospherePrecipitationKind.AcidRain : AtmospherePrecipitationKind.WaterRain;
            precipitationIntensity = Clamp01(0.2 + (0.8 * waterProduct));
            reachesSurface = true;
            corrosive = acidified;
        }
        else if (waterProduct >= WaterCloudThreshold && solid && temperature >= 220.0 && temperature < 273.15)
        {
            precipitation = AtmospherePrecipitationKind.Snow;
            precipitationIntensity = Clamp01(0.2 + (0.8 * waterProduct));
            reachesSurface = true;
        }
        else if (iceProduct >= IceSnowThreshold && solid && temperature < 255.0 && fH2O >= 1.0e-4)
        {
            precipitation = AtmospherePrecipitationKind.Snow;
            precipitationIntensity = Clamp01(0.08 + (2.0 * iceProduct));
            reachesSurface = temperature < 250.0;
        }
        else if (fHCl >= 0.02 && fH2O >= 0.005 && temperature <= AcidRainEvaporationK && pressure >= HclAcidRainMinPressureKPa && solid)
        {
            precipitation = AtmospherePrecipitationKind.AcidRain;
            precipitationIntensity = Clamp01(0.3 + (2.5 * fHCl));
            reachesSurface = temperature < AcidRainEvaporationK;
            corrosive = true;
        }

        double cloudiness = 0.0;
        for (int i = 0; i < clouds.Layers.Count; i++)
        {
            double opacity = clouds.Layers[i].Opacity01;
            if (opacity > cloudiness)
            {
                cloudiness = opacity;
            }
        }

        double convective = Math.Max(
            Math.Max(waterProduct * 0.9, methaneProduct),
            Math.Max(
                Math.Max(ammoniaProduct * 0.7, acidProduct * 0.55),
                Math.Max(Math.Max(ashProduct * 0.85, metalProduct * 0.6), dustProduct * 0.2)));
        double pressureFactor = Clamp01(pressure / HclAcidRainMinPressureKPa);
        double gasGiantBase = !solid && pressure > 10.0 ? 0.35 + (0.35 * ammoniaProduct) : 0.0;
        double lightning = Clamp01(
            (convective * pressureFactor * 1.1)
            + (0.15 * hazeProduct * pressureFactor)
            + (dustProduct * 0.08)
            + gasGiantBase);

        double baseWind = c.SurfaceWindMps;
        double windFactor = Clamp01(baseWind / 30.0);
        double storm = Clamp01((0.65 * cloudiness) + (0.35 * windFactor) + (solid ? 0.0 : 0.2));
        double windSpeed = baseWind * (1.0 + (0.6 * storm));
        double gust = windSpeed * (1.25 + (0.75 * storm));
        double dustStormRisk = Clamp01(
            (fDust * 180.0)
            + (fAsh * 60.0)
            + (fSilicate * 40.0)
            + (dustProduct * 0.5)
            + (ashProduct * 0.3)
            + (windFactor * 0.15));

        return new AtmosphereWeather
        {
            Precipitation = precipitation,
            PrecipitationIntensity01 = precipitationIntensity,
            PrecipitationReachesSurface = precipitation != AtmospherePrecipitationKind.None && reachesSurface,
            PrecipitationCorrosive = precipitation != AtmospherePrecipitationKind.None && corrosive,
            LightningActivity01 = lightning,
            StormIntensity01 = storm,
            DustStormRisk01 = dustStormRisk,
            WindSpeedMps = windSpeed,
            GustWindMps = gust,
            CloudCoverage01 = clouds.TotalCoverage01,
        };
    }

    private static double Product(AtmosphereCloudProfile clouds, AtmosphereCloudType kind)
    {
        double best = 0.0;
        for (int i = 0; i < clouds.Layers.Count; i++)
        {
            AtmosphereCloudLayer layer = clouds.Layers[i];
            if (layer.Kind != kind)
            {
                continue;
            }

            double product = layer.Coverage01 * layer.Density01;
            if (product > best)
            {
                best = product;
            }
        }

        return best;
    }

    private static double Clamp01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }
}
