using System;

namespace DarkSpace.Core.Seamless;

/// <summary>Единица измерения расстояния для удобных фабрик и преобразований бесшовного мира.</summary>
public enum SeamlessDistanceUnit
{
    /// <summary>Астрономическая единица (1 а.е. = 149 597 870.7 км).</summary>
    AstronomicalUnit = 0,

    /// <summary>Километр.</summary>
    Kilometer = 1,

    /// <summary>Метр.</summary>
    Meter = 2,
}

/// <summary>
/// Согласованные единицы длины бесшовного мира. Каноническая внутренняя единица — а.е. (double).
/// </summary>
/// <remarks>
/// Константа <see cref="AuKm"/> совпадает с IAU 2012 и с <c>ScaleModelV2.AuKm</c>, но модуль
/// намеренно не зависит от остального ядра и может тестироваться автономно.
/// </remarks>
public static class SeamlessUnits
{
    /// <summary>Километров в одной астрономической единице (IAU 2012).</summary>
    public const double AuKm = 149_597_870.7;

    /// <summary>Метров в одном километре.</summary>
    public const double MetersPerKm = 1_000.0;

    /// <summary>Метров в одной астрономической единице.</summary>
    public const double MetersPerAu = AuKm * MetersPerKm;

    /// <summary>Переводит километры в астрономические единицы.</summary>
    /// <param name="kilometers">Расстояние в километрах.</param>
    public static double KilometersToAu(double kilometers) => kilometers / AuKm;

    /// <summary>Переводит астрономические единицы в километры.</summary>
    /// <param name="astronomicalUnits">Расстояние в а.е.</param>
    public static double AuToKilometers(double astronomicalUnits) => astronomicalUnits * AuKm;

    /// <summary>Переводит метры в астрономические единицы.</summary>
    /// <param name="meters">Расстояние в метрах.</param>
    public static double MetersToAu(double meters) => meters / MetersPerAu;

    /// <summary>Переводит астрономические единицы в метры.</summary>
    /// <param name="astronomicalUnits">Расстояние в а.е.</param>
    public static double AuToMeters(double astronomicalUnits) => astronomicalUnits * MetersPerAu;

    /// <summary>Переводит километры в метры.</summary>
    /// <param name="kilometers">Расстояние в километрах.</param>
    public static double KilometersToMeters(double kilometers) => kilometers * MetersPerKm;

    /// <summary>Переводит метры в километры.</summary>
    /// <param name="meters">Расстояние в метрах.</param>
    public static double MetersToKilometers(double meters) => meters / MetersPerKm;

    /// <summary>Переводит значение из указанной единицы в а.е.</summary>
    /// <param name="value">Значение в единицах <paramref name="unit"/>.</param>
    /// <param name="unit">Единица измерения.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если единица неизвестна.</exception>
    public static double ToAu(double value, SeamlessDistanceUnit unit) => unit switch
    {
        SeamlessDistanceUnit.AstronomicalUnit => value,
        SeamlessDistanceUnit.Kilometer => KilometersToAu(value),
        SeamlessDistanceUnit.Meter => MetersToAu(value),
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Неизвестная единица расстояния."),
    };

    /// <summary>Переводит значение из а.е. в указанную единицу.</summary>
    /// <param name="au">Расстояние в а.е.</param>
    /// <param name="unit">Целевая единица измерения.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если единица неизвестна.</exception>
    public static double FromAu(double au, SeamlessDistanceUnit unit) => unit switch
    {
        SeamlessDistanceUnit.AstronomicalUnit => au,
        SeamlessDistanceUnit.Kilometer => AuToKilometers(au),
        SeamlessDistanceUnit.Meter => AuToMeters(au),
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Неизвестная единица расстояния."),
    };
}
