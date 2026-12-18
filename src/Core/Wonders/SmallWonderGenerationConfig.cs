using System;
using System.Globalization;

namespace DarkSpace.Core.Wonders;

/// <summary>
/// Настройки генерации площадки маленьких чудес: сколько чудес и в каком радиусе размещать.
/// </summary>
/// <remarks>
/// Позиции не важны для наблюдений; для точек интереса радиус площадки задаётся в единицах
/// пространства: а.е. в космосе, метры на станции и поверхности. Все значения проверяются
/// методом <see cref="Validate"/> до генерации, поэтому частично настроенный объект не может
/// повлиять на результат.
/// </remarks>
public sealed class SmallWonderGenerationConfig
{
    /// <summary>Минимальное число чудес на площадке.</summary>
    public const int MinWondersPerSite = 1;

    /// <summary>Максимальное число чудес на площадке.</summary>
    public const int MaxWondersPerSite = 6;

    /// <summary>Максимальный радиус площадки в космосе, а.е.</summary>
    public const double MaxSpaceRadiusAu = 48.0;

    /// <summary>Максимальный радиус площадки на станции или поверхности, метры.</summary>
    public const double MaxLocalRadiusMeters = 5000.0;

    /// <summary>Настройки по умолчанию: 3 чуда на площадке.</summary>
    public static SmallWonderGenerationConfig Default { get; } = new();

    /// <summary>Сколько чудес размещать на одной площадке.</summary>
    public int WondersPerSite { get; init; } = 3;

    /// <summary>Радиус площадки в космосе, а.е.</summary>
    public double SpaceRadiusAu { get; init; } = 2.0;

    /// <summary>Радиус площадки на станции, метры.</summary>
    public double StationRadiusMeters { get; init; } = 24.0;

    /// <summary>Радиус площадки на поверхности, метры.</summary>
    public double SurfaceRadiusMeters { get; init; } = 80.0;

    /// <summary>Проверяет все поля конфигурации.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если число чудес или радиус вне допустимых границ.</exception>
    public void Validate()
    {
        if (WondersPerSite < MinWondersPerSite || WondersPerSite > MaxWondersPerSite)
        {
            throw new ArgumentOutOfRangeException(
                nameof(WondersPerSite),
                WondersPerSite,
                string.Create(CultureInfo.InvariantCulture, $"Число чудес на площадке должно быть {MinWondersPerSite}–{MaxWondersPerSite}."));
        }

        RequireRadius(SpaceRadiusAu, MaxSpaceRadiusAu, nameof(SpaceRadiusAu));
        RequireRadius(StationRadiusMeters, MaxLocalRadiusMeters, nameof(StationRadiusMeters));
        RequireRadius(SurfaceRadiusMeters, MaxLocalRadiusMeters, nameof(SurfaceRadiusMeters));
    }

    /// <summary>Возвращает радиус площадки для пространства.</summary>
    /// <param name="realm">Пространство чуда.</param>
    /// <returns>Радиус в единицах площадки.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если пространство неизвестно.</exception>
    public double RadiusFor(SmallWonderRealm realm) => realm switch
    {
        SmallWonderRealm.Space => SpaceRadiusAu,
        SmallWonderRealm.Station => StationRadiusMeters,
        SmallWonderRealm.Surface => SurfaceRadiusMeters,
        _ => throw new ArgumentOutOfRangeException(nameof(realm), realm, "Неизвестное пространство маленького чуда."),
    };

    private static void RequireRadius(double value, double max, string parameterName)
    {
        if (!double.IsFinite(value) || value <= 0.0 || value > max)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                string.Create(CultureInfo.InvariantCulture, $"Радиус площадки должен быть положительным и не больше {max}."));
        }
    }
}
