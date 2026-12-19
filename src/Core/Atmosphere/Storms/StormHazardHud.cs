using System;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>
/// Чистые строки HUD о влиянии грозы: видимость, болтанка, боковой ветер, предупреждение о разряде,
/// риск посадки и подсказка укрытия. Без Godot, времени и состояния; форматирование инвариантно
/// к культуре.
/// </summary>
public static class StormHazardHud
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Порог болтанки, ниже которого в строке пишется «слабая».</summary>
    public const double LightTurbulence01 = 0.18;

    /// <summary>Порог умеренной болтанки.</summary>
    public const double ModerateTurbulence01 = 0.40;

    /// <summary>Порог сильной болтанки.</summary>
    public const double StrongTurbulence01 = 0.68;

    /// <summary>Порог, с которого в строке HUD появляется боковой ветер, м/с.</summary>
    public const double CrosswindShowMps = 2.0;

    /// <summary>Слово силы болтанки: «нет», «слабая», «умеренная», «сильная», «жестокая».</summary>
    /// <param name="turbulence01">Интенсивность болтанки [0, 1].</param>
    public static string TurbulenceWord(double turbulence01) => Clamp01(turbulence01) switch
    {
        < LightTurbulence01 => "нет",
        < ModerateTurbulence01 => "слабая",
        < StrongTurbulence01 => "умеренная",
        < 0.86 => "сильная",
        _ => "жестокая",
    };

    /// <summary>Слово уровня предупреждения для HUD/озвучки.</summary>
    /// <param name="level">Уровень предупреждения.</param>
    public static string WarningWord(StormWarningLevel level) => level switch
    {
        StormWarningLevel.Advisory => "гроза",
        StormWarningLevel.Caution => "внимание",
        StormWarningLevel.Warning => "опасно",
        StormWarningLevel.Emergency => "критично",
        _ => "ясно",
    };

    /// <summary>
    /// Строка условий грозы для бокового HUD поверхности: видимость, болтанка, ветер и прогноз удара.
    /// </summary>
    /// <param name="hazard">Воздействие грозы.</param>
    /// <param name="profile">Профиль грозы (для частоты разрядов).</param>
    /// <returns>Строка без ведущего разделителя; пустая, если грозы нет.</returns>
    public static string SituationLine(in StormHazardSample hazard, in StormProfile profile)
    {
        if (!hazard.IsActive)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("ГРОЗА · видимость ");
        builder.Append(Percent(hazard.Visibility01));
        builder.Append(" · болтанка ").Append(TurbulenceWord(hazard.Turbulence01));
        if (hazard.CrosswindMps >= CrosswindShowMps)
        {
            builder.Append(" · ветер ").Append(MetersPerSecond(hazard.CrosswindMps));
        }

        if (profile.HasLightning)
        {
            builder.Append(" · ");
            builder.Append(StrikeForecast(hazard, profile));
        }

        if (hazard.IsNearStrike)
        {
            builder.Append(" · РАЗРЯД РЯДОМ");
        }

        if (hazard.DamagePerSecond01 > 0.0)
        {
            builder.Append(" · ПОПАДАНИЕ");
        }

        return builder.ToString();
    }

    /// <summary>Короткая строка риска для посадочного баннера (высота/видимость/заход).</summary>
    /// <param name="hazard">Воздействие грозы.</param>
    /// <param name="profile">Профиль грозы.</param>
    public static string LandingLine(in StormHazardSample hazard, in StormProfile profile)
    {
        if (!hazard.IsActive)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("ГРОЗА · видимость ");
        builder.Append(Percent(hazard.Visibility01));
        builder.Append(" · болтанка ").Append(TurbulenceWord(hazard.Turbulence01));
        if (hazard.GoAroundRecommended)
        {
            builder.Append(" · ЗАХОД РИСКОВАН");
        }

        if (profile.HasLightning && hazard.SecondsToNextStrike <= 6.0)
        {
            builder.Append(" · удар через ").Append(Seconds(hazard.SecondsToNextStrike));
        }

        return builder.ToString();
    }

    /// <summary>
    /// Действующее предупреждение/подсказка: попадание, уход на второй круг, разряд рядом,
    /// низкая видимость. Пустая строка, если предупреждать не о чем.
    /// </summary>
    /// <param name="hazard">Воздействие грозы.</param>
    public static string WarningLine(in StormHazardSample hazard)
    {
        if (!hazard.IsActive)
        {
            return string.Empty;
        }

        if (hazard.DamagePerSecond01 > 0.0)
        {
            return "ПОПАДАНИЕ РАЗРЯДА: целостность −" + Percent(hazard.DamagePerSecond01);
        }

        if (hazard.GoAroundRecommended)
        {
            return "СИЛЬНЫЙ ВЕТЕР: уйти на второй круг";
        }

        if (hazard.IsNearStrike)
        {
            return "РАЗРЯД РЯДОМ: укройтесь под навес или в корабль";
        }

        if (hazard.Visibility01 < StormHazardModel.LowVisibilityThreshold01)
        {
            return "НИЗКАЯ ВИДИМОСТЬ: включите фары и снизьте скорость";
        }

        if (hazard.SecondsToNextStrike <= StormHazardModel.ImminentStrikeSeconds)
        {
            return "РАЗРЯД ЧЕРЕЗ " + Seconds(hazard.SecondsToNextStrike).ToUpperInvariant();
        }

        return string.Empty;
    }

    /// <summary>Строка укрытия: тип защиты и остаточный риск.</summary>
    /// <param name="hazard">Воздействие грозы.</param>
    /// <param name="shelter">Текущее укрытие.</param>
    public static string ShelterLine(in StormHazardSample hazard, StormShelterKind shelter)
    {
        if (!hazard.IsActive)
        {
            return string.Empty;
        }

        string kind = shelter switch
        {
            StormShelterKind.Cockpit => "кабина корабля",
            StormShelterKind.Canopy => "навес площадки",
            StormShelterKind.Cave => "скальное укрытие",
            StormShelterKind.Deep => "глубина базы",
            _ => "открытая площадка",
        };
        var builder = new StringBuilder("УКРЫТИЕ: ");
        builder.Append(kind).Append(" · защита ").Append(Percent(hazard.Shelter01));
        return builder.ToString();
    }

    private static string StrikeForecast(in StormHazardSample hazard, in StormProfile profile)
    {
        double next = hazard.SecondsToNextStrike;
        if (double.IsFinite(next) && next <= StormHazardModel.WarningLeadSeconds)
        {
            return "удар через " + Seconds(next);
        }

        return "разряды " + (profile.StrikeRatePerMinute).ToString("0.#", Invariant) + "/мин";
    }

    private static string Percent(double value)
        => ((int)Math.Round(Clamp01(value) * 100.0)).ToString(Invariant) + "%";

    private static string Seconds(double seconds)
    {
        double value = double.IsFinite(seconds) ? Math.Max(seconds, 0.0) : 0.0;
        return value < 10.0
            ? value.ToString("0.0", Invariant) + " с"
            : value.ToString("0", Invariant) + " с";
    }

    private static string MetersPerSecond(double value)
        => (double.IsFinite(value) ? Math.Max(value, 0.0) : 0.0).ToString("0", Invariant) + " м/с";

    private static double Clamp01(double value) => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}