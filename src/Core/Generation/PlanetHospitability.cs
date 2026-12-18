using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Generation;

/// <summary>
/// Класс опасности планеты для исследования: от мягкого мира до смертельной среды.
/// </summary>
public enum PlanetHazardClass
{
    /// <summary>Мягкая среда: живой умеренный мир, куда можно сесть без тяжёлого снаряжения.</summary>
    Mild = 0,

    /// <summary>Враждебная среда: посадка возможна, но требует снаряжения (холод, сухость, разряжённая атмосфера).</summary>
    Hostile = 1,

    /// <summary>Смертельная среда: лава, токсичная атмосфера, радиация, аномалия или газовый гигант без твёрдой поверхности.</summary>
    Lethal = 2,
}

/// <summary>
/// Оценка пригодности планеты для исследования.
/// </summary>
/// <param name="Hazard">Класс опасности среды.</param>
/// <param name="Habitability">Оценка обитаемости 0..100 (температура, жизнь, флора, фауна).</param>
/// <param name="IsTemperate">Умеренная температура и возможная посадка.</param>
/// <param name="IsEarthLike">Океанический/джунглевый мир с жизнью в умеренном диапазоне температур.</param>
public sealed record PlanetHospitabilityProfile(
    PlanetHazardClass Hazard,
    int Habitability,
    bool IsTemperate,
    bool IsEarthLike);

/// <summary>
/// Детерминированная оценка опасности и обитаемости планеты.
/// </summary>
/// <remarks>
/// <para>
/// Классификатор только читает <see cref="PlanetData"/>: те же входные данные всегда дают тот же
/// профиль, состояние мира не меняется. Он используется выбором стартовой системы, «безопасным
/// стартовым районом» и стартовой сводкой для HUD.
/// </para>
/// <para>
/// Границы температур — игровые допущения проекта (не астрофизика): «умеренно» считается
/// диапазон <see cref="TemperateMinCelsius"/>..<see cref="TemperateMaxCelsius"/>.
/// </para>
/// </remarks>
public static class PlanetHospitability
{
    /// <summary>Нижняя граница умеренной температуры поверхности, °C.</summary>
    public const double TemperateMinCelsius = -10.0;

    /// <summary>Верхняя граница умеренной температуры поверхности, °C.</summary>
    public const double TemperateMaxCelsius = 45.0;

    /// <summary>Оценивает планету по типу, температуре и наличию жизни.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <returns>Детерминированный профиль опасности и обитаемости.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static PlanetHospitabilityProfile Evaluate(PlanetData planet)
    {
        ArgumentNullException.ThrowIfNull(planet);

        bool temperate = planet.Type != PlanetType.GasGiant
            && planet.TemperatureCelsius is >= TemperateMinCelsius and <= TemperateMaxCelsius;
        bool earthLike = planet.HasLife
            && temperate
            && planet.Type is PlanetType.Oceanic or PlanetType.Jungle;

        return new PlanetHospitabilityProfile(
            Classify(planet),
            ScoreHabitability(planet),
            temperate,
            earthLike);
    }

    /// <summary>Возвращает класс опасности планеты.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static PlanetHazardClass Classify(PlanetData planet)
    {
        ArgumentNullException.ThrowIfNull(planet);

        return planet.Type switch
        {
            // Газовый гигант не даёт твёрдой поверхности — для вылазки это смертельный вариант.
            PlanetType.GasGiant => PlanetHazardClass.Lethal,
            PlanetType.Volcanic => PlanetHazardClass.Lethal,
            PlanetType.Toxic => PlanetHazardClass.Lethal,
            PlanetType.Radioactive => PlanetHazardClass.Lethal,
            PlanetType.Exotic => PlanetHazardClass.Lethal,
            PlanetType.Ice => PlanetHazardClass.Hostile,
            PlanetType.Oceanic => planet.HasLife ? PlanetHazardClass.Mild : PlanetHazardClass.Hostile,
            PlanetType.Jungle => planet.HasLife ? PlanetHazardClass.Mild : PlanetHazardClass.Hostile,
            PlanetType.Desert => planet.HasLife ? PlanetHazardClass.Mild : PlanetHazardClass.Hostile,
            PlanetType.Rocky => planet.HasLife ? PlanetHazardClass.Mild : PlanetHazardClass.Hostile,
            _ => PlanetHazardClass.Hostile,
        };
    }

    /// <summary>Возвращает русское название биома для сводки HUD.</summary>
    /// <param name="type">Тип планеты.</param>
    public static string BiomeTitle(PlanetType type) => type switch
    {
        PlanetType.Rocky => "каменный",
        PlanetType.GasGiant => "газовый гигант",
        PlanetType.Ice => "ледяной",
        PlanetType.Oceanic => "океанический",
        PlanetType.Volcanic => "вулканический",
        PlanetType.Toxic => "токсичный",
        PlanetType.Radioactive => "радиоактивный",
        PlanetType.Desert => "пустынный",
        PlanetType.Jungle => "джунглевый",
        _ => "аномальный",
    };

    /// <summary>Возвращает русское название класса опасности для сводки HUD.</summary>
    /// <param name="hazard">Класс опасности.</param>
    public static string HazardTitle(PlanetHazardClass hazard) => hazard switch
    {
        PlanetHazardClass.Mild => "мягкая",
        PlanetHazardClass.Hostile => "враждебная",
        _ => "смертельная",
    };

    private static int ScoreHabitability(PlanetData planet)
    {
        double score = planet.Type switch
        {
            PlanetType.Oceanic => 70.0,
            PlanetType.Jungle => 65.0,
            PlanetType.Rocky => 30.0,
            PlanetType.Desert => 25.0,
            PlanetType.Ice => 12.0,
            PlanetType.Exotic => 8.0,
            PlanetType.Toxic => 3.0,
            PlanetType.Volcanic => 2.0,
            PlanetType.Radioactive => 2.0,
            _ => 0.0,
        };

        if (planet.HasLife)
        {
            score += 18.0;
        }

        if (planet.HasFlora)
        {
            score += 6.0;
        }

        if (planet.HasAggressiveFauna)
        {
            score -= 8.0;
        }

        // Штраф за выход температуры за умеренный диапазон: 0.5 балла на градус, не больше 60.
        if (planet.TemperatureCelsius < TemperateMinCelsius)
        {
            score -= Math.Min(60.0, (TemperateMinCelsius - planet.TemperatureCelsius) * 0.5);
        }
        else if (planet.TemperatureCelsius > TemperateMaxCelsius)
        {
            score -= Math.Min(60.0, (planet.TemperatureCelsius - TemperateMaxCelsius) * 0.5);
        }

        return (int)Math.Round(Math.Clamp(score, 0.0, 100.0), MidpointRounding.AwayFromZero);
    }
}