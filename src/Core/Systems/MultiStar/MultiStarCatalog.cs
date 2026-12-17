using System;
using DarkSpace.Core.Lighting;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>Каталожные массы, радиусы, температуры и светимости звёзд (Солнце = 1).</summary>
/// <param name="SpectralType">Спектральный класс/тип.</param>
/// <param name="Kind">Природа/стадия звезды.</param>
/// <param name="TemperatureK">Эффективная температура, К.</param>
/// <param name="MassSolar">Масса, M☉.</param>
/// <param name="RadiusSolar">Радиус, R☉.</param>
/// <param name="LuminositySolar">Светимость, L☉ (Стефан — Больцман).</param>
public readonly record struct MultiStarStellarTemplate(
    MultiStarSpectralType SpectralType,
    MultiStarStarKind Kind,
    double TemperatureK,
    double MassSolar,
    double RadiusSolar,
    double LuminositySolar);

/// <summary>
/// Справочник звёздных параметров для кратных систем и единицы измерения.
/// </summary>
/// <remarks>
/// Светимость не задаётся независимо, а выводится из радиуса и температуры по закону
/// Стефана — Больцмана: <c>L = R² · (T / T☉)⁴</c> в единицах L☉. Это гарантирует внутреннюю
/// согласованность профиля и переиспользуется расчётом габитальных зон и освещения.
/// </remarks>
public static class MultiStarCatalog
{
    /// <summary>Радиус Солнца, км.</summary>
    public const double SolarRadiusKm = 695_700.0;

    /// <summary>Астрономическая единица, км (IAU 2012).</summary>
    public const double AuKm = 149_597_870.7;

    /// <summary>Радиус Солнца в AU.</summary>
    public const double SolarRadiusAu = SolarRadiusKm / AuKm;

    /// <summary>Эффективная температура Солнца, К.</summary>
    public const double SolarTemperatureK = 5772.0;

    /// <summary>Длина юлианского года, с.</summary>
    public const double JulianYearSeconds = 31_557_600.0;

    /// <summary>Минимальная допустимая масса звезды, M☉.</summary>
    public const double MinMassSolar = 0.05;

    /// <summary>Максимальная допустимая масса звезды (для валидации), M☉.</summary>
    public const double MaxMassSolar = 200.0;

    /// <summary>Минимальный эксцентриситет орбиты.</summary>
    public const double MinEccentricity = 0.0;

    /// <summary>Максимальный допустимый эксцентриситет орбиты (строго меньше 1).</summary>
    public const double MaxEccentricity = 0.99;

    /// <summary>Светимость по радиусу (R☉) и температуре (К), L☉.</summary>
    /// <param name="radiusSolar">Радиус в солнечных радиусах.</param>
    /// <param name="temperatureK">Температура, К.</param>
    public static double LuminosityFromRadiusTemperature(double radiusSolar, double temperatureK)
    {
        if (!double.IsFinite(radiusSolar) || !double.IsFinite(temperatureK) || radiusSolar <= 0.0 || temperatureK <= 0.0)
        {
            return 0.0;
        }

        double ratio = temperatureK / SolarTemperatureK;
        double ratio2 = ratio * ratio;
        return radiusSolar * radiusSolar * ratio2 * ratio2;
    }

    /// <summary>Возвращает каталоговые параметры для спектрального типа и стадии.</summary>
    /// <param name="spectralType">Спектральный тип.</param>
    /// <param name="kind">Стадия/природа звезды.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если значение перечисления неизвестно.</exception>
    public static MultiStarStellarTemplate Template(MultiStarSpectralType spectralType, MultiStarStarKind kind)
    {
        if (kind == MultiStarStarKind.WhiteDwarf || spectralType == MultiStarSpectralType.WhiteDwarf)
        {
            const double wdRadius = 0.012;
            const double wdTemperature = 12_000.0;
            return new MultiStarStellarTemplate(
                MultiStarSpectralType.WhiteDwarf,
                MultiStarStarKind.WhiteDwarf,
                wdTemperature,
                0.62,
                wdRadius,
                LuminosityFromRadiusTemperature(wdRadius, wdTemperature));
        }

        if (kind == MultiStarStarKind.NeutronStar || spectralType == MultiStarSpectralType.NeutronStar)
        {
            double nsRadius = 12.0 / SolarRadiusKm;
            const double nsTemperature = 600_000.0;
            return new MultiStarStellarTemplate(
                MultiStarSpectralType.NeutronStar,
                MultiStarStarKind.NeutronStar,
                nsTemperature,
                1.4,
                nsRadius,
                LuminosityFromRadiusTemperature(nsRadius, nsTemperature));
        }

        if (kind == MultiStarStarKind.BlackHole || spectralType == MultiStarSpectralType.BlackHole)
        {
            // Радиус Шварцшильда для 8 M☉ (≈ 24 км) в солнечных радиусах; температура/светимость нулевые.
            const double bhRadius = 24.0 / SolarRadiusKm;
            return new MultiStarStellarTemplate(
                MultiStarSpectralType.BlackHole,
                MultiStarStarKind.BlackHole,
                0.0,
                8.0,
                bhRadius,
                0.0);
        }

        (double mass, double radius, double temperature) = spectralType switch
        {
            MultiStarSpectralType.O => (24.0, 8.5, 38_000.0),
            MultiStarSpectralType.B => (9.0, 4.0, 22_000.0),
            MultiStarSpectralType.A => (2.2, 1.8, 9_000.0),
            MultiStarSpectralType.F => (1.35, 1.3, 6_800.0),
            MultiStarSpectralType.G => (1.0, 1.0, SolarTemperatureK),
            MultiStarSpectralType.K => (0.78, 0.75, 4_600.0),
            MultiStarSpectralType.M => (0.32, 0.33, 3_200.0),
            _ => throw new ArgumentOutOfRangeException(nameof(spectralType), spectralType, "Неизвестный спектральный тип."),
        };

        if (kind == MultiStarStarKind.Giant)
        {
            double radiusMultiplier = spectralType switch
            {
                MultiStarSpectralType.O => 1.5,
                MultiStarSpectralType.B => 2.0,
                MultiStarSpectralType.A => 4.0,
                MultiStarSpectralType.F => 6.0,
                MultiStarSpectralType.G => 10.0,
                MultiStarSpectralType.K => 12.0,
                _ => 20.0,
            };
            double temperatureFactor = spectralType is MultiStarSpectralType.M ? 0.95 : 0.9;
            radius *= radiusMultiplier;
            temperature *= temperatureFactor;
        }
        else if (kind != MultiStarStarKind.MainSequence)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неподдерживаемая природа звезды для данного спектрального типа.");
        }

        double luminosity = LuminosityFromRadiusTemperature(radius, temperature);
        return new MultiStarStellarTemplate(spectralType, kind, temperature, mass, radius, luminosity);
    }

    /// <summary>Подкласс 0..9 внутри спектрального класса по температуре.</summary>
    /// <param name="spectralType">Спектральный тип.</param>
    /// <param name="temperatureK">Эффективная температура, К.</param>
    public static int Subclass(MultiStarSpectralType spectralType, double temperatureK)
    {
        (double hot, double cool) = spectralType switch
        {
            MultiStarSpectralType.O => (50_000.0, 30_000.0),
            MultiStarSpectralType.B => (30_000.0, 10_000.0),
            MultiStarSpectralType.A => (10_000.0, 7_500.0),
            MultiStarSpectralType.F => (7_500.0, 6_000.0),
            MultiStarSpectralType.G => (6_000.0, 5_200.0),
            MultiStarSpectralType.K => (5_200.0, 3_700.0),
            MultiStarSpectralType.M => (3_700.0, 2_400.0),
            _ => (1.0, 1.0),
        };

        if (hot <= cool || !double.IsFinite(temperatureK))
        {
            return 0;
        }

        double normalized = (hot - temperatureK) / (hot - cool);
        return Math.Clamp((int)Math.Round(normalized * 9.0, MidpointRounding.AwayFromZero), 0, 9);
    }

    /// <summary>Буквенная метка спектрального класса.</summary>
    /// <param name="spectralType">Спектральный тип.</param>
    public static string SpectralLetter(MultiStarSpectralType spectralType) => spectralType switch
    {
        MultiStarSpectralType.O => "O",
        MultiStarSpectralType.B => "B",
        MultiStarSpectralType.A => "A",
        MultiStarSpectralType.F => "F",
        MultiStarSpectralType.G => "G",
        MultiStarSpectralType.K => "K",
        MultiStarSpectralType.M => "M",
        MultiStarSpectralType.WhiteDwarf => "DA",
        MultiStarSpectralType.NeutronStar => "NS",
        MultiStarSpectralType.BlackHole => "BH",
        _ => "?",
    };

    /// <summary>Спектральная метка с подклассом и классом светимости (например, G2V, K5III, DA, NS, BH).</summary>
    /// <param name="spectralType">Спектральный тип.</param>
    /// <param name="kind">Стадия/природа звезды.</param>
    /// <param name="temperatureK">Эффективная температура, К.</param>
    public static string SpectralLabel(MultiStarSpectralType spectralType, MultiStarStarKind kind, double temperatureK)
    {
        if (spectralType == MultiStarSpectralType.WhiteDwarf || kind == MultiStarStarKind.WhiteDwarf)
        {
            return "DA";
        }

        if (spectralType == MultiStarSpectralType.NeutronStar || kind == MultiStarStarKind.NeutronStar)
        {
            return "NS";
        }

        if (spectralType == MultiStarSpectralType.BlackHole || kind == MultiStarStarKind.BlackHole)
        {
            return "BH";
        }

        string suffix = kind == MultiStarStarKind.Giant ? "III" : "V";
        return SpectralLetter(spectralType) + Subclass(spectralType, temperatureK).ToString(System.Globalization.CultureInfo.InvariantCulture) + suffix;
    }

    /// <summary>
    /// Цвет излучения звезды как packed RGB (0xRRGGBB) по температуре чёрного тела.
    /// Для неположительной температуры возвращает чёрный.
    /// </summary>
    /// <param name="temperatureK">Эффективная температура, К.</param>
    public static uint TemperatureToRgb(double temperatureK)
    {
        if (!double.IsFinite(temperatureK) || temperatureK <= 0.0)
        {
            return 0x000000;
        }

        (byte r, byte g, byte b) = LightingRgb.FromBlackbodyKelvin(temperatureK).Normalized().ToSrgbBytes();
        return MultiStarPalette.Pack(r, g, b);
    }

    /// <summary>Проверяет, что значение спектрального типа определено в перечислении.</summary>
    /// <param name="value">Проверяемое значение.</param>
    public static bool IsDefinedSpectralType(MultiStarSpectralType value)
        => Enum.IsDefined(typeof(MultiStarSpectralType), value);
}
