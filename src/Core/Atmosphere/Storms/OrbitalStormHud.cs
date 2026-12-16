using System;
using System.Globalization;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>
/// Тексты грозы для сканера/HUD: «гроза», сила, частота разрядов. Инвариантны к культуре,
/// не зависят от времени и не содержат скрытых шуток (это данные об опасности, а не лор).
/// </summary>
/// <remarks>
/// Урон в снимке не наносится: модуль только сообщает, что погода опасна (серия разрядов,
/// пылевая/пепловая буря), а решение принимает HUD/сканер или будущая модель урона.
/// </remarks>
public static class OrbitalStormHud
{
    /// <summary>Порог индекса опасности, выше которого строка считается опасной (красной).</summary>
    public const double DangerousThreshold = 0.35;

    /// <summary>Короткое слово силы грозы: «нет», «слабая», «умеренная», «сильная», «сверхбуря».</summary>
    /// <param name="risk01">Индекс опасности (0…1).</param>
    /// <returns>Слово силы.</returns>
    public static string StrengthWord(double risk01) => Clamp01(risk01) switch
    {
        < 0.10 => "нет",
        < 0.35 => "слабая",
        < 0.60 => "умеренная",
        < 0.82 => "сильная",
        _ => "сверхбуря",
    };

    /// <summary>Опасна ли погода для предупреждения на сканере/HUD.</summary>
    /// <param name="profile">Профиль грозы (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если индекс опасности выше порога.</returns>
    public static bool IsDangerous(OrbitalStormProfile? profile)
        => profile is not null && profile.Risk01 >= DangerousThreshold;

    /// <summary>Короткий бейдж для строки цели: «гроза 27/мин», «пылевая буря», «ясно» или пусто.</summary>
    /// <param name="profile">Профиль грозы (может быть <see langword="null"/>).</param>
    /// <returns>Бейдж без ведущего разделителя; пустая строка, если показывать нечего.</returns>
    public static string Badge(OrbitalStormProfile? profile)
    {
        if (profile is null || !profile.HasClouds)
        {
            return string.Empty;
        }

        if (profile.Kind == OrbitalStormKind.None)
        {
            return string.Empty;
        }

        if (profile is { Kind: OrbitalStormKind.Dust, Dust01: > 0.0 } dusted)
        {
            return string.Create(CultureInfo.InvariantCulture, $"пылевая буря {StrengthWord(dusted.Risk01)}");
        }

        if (profile is { Kind: OrbitalStormKind.Ash, Dust01: > 0.0 } ashed)
        {
            return string.Create(CultureInfo.InvariantCulture, $"пепловая буря {StrengthWord(ashed.Risk01)}");
        }

        if (profile.FlashesPerMinute <= 0.0)
        {
            return profile.IsActive
                ? string.Create(CultureInfo.InvariantCulture, $"буря {StrengthWord(profile.Risk01)}")
                : string.Empty;
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"гроза {profile.FlashesPerMinute:0}/мин");
    }

    /// <summary>Полная строка погоды для сканера: тип, сила, частота разрядов и число ячеек.</summary>
    /// <param name="profile">Профиль грозы (может быть <see langword="null"/>).</param>
    /// <returns>Строка без переводов строк; для вакуума/ясной погоды — честный «гроз нет».</returns>
    public static string Line(OrbitalStormProfile? profile)
    {
        if (profile is null || !profile.HasClouds)
        {
            return "ПОГОДА: гроз нет (нет облачного слоя)";
        }

        if (profile.FlashesPerMinute <= 0.0 && !profile.IsActive)
        {
            return "ПОГОДА: гроз нет (ясно)";
        }

        string kind = profile.Kind switch
        {
            OrbitalStormKind.Electric => "водная гроза",
            OrbitalStormKind.Acid => "кислотная гроза",
            OrbitalStormKind.Methane => "метановая гроза",
            OrbitalStormKind.Ammonia => "аммиачная гроза",
            OrbitalStormKind.Dust => "пылевая буря",
            OrbitalStormKind.Ash => "пепловая буря",
            OrbitalStormKind.Haze => "фотохимическая дымка",
            _ => "облачность",
        };

        int cells = profile.Cells.Count;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"ПОГОДА: {kind}, {StrengthWord(profile.Risk01)} · разряды {profile.FlashesPerMinute:0}/мин · ячеек {cells}");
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
