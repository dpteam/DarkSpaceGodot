using System;

namespace DarkSpace.Core.Curiosities;

/// <summary>
/// Настройки редкости и лимитов генератора диковинок.
/// </summary>
/// <remarks>
/// Значения по умолчанию подобраны так, чтобы диковинки оставались редкими находками:
/// в среднем около 15 % систем получают космический объект и около 3,5 % планет — аномалию,
/// при этом в одной системе не может быть больше <see cref="DefaultMaxTotalPerSystem"/> диковинок.
/// Шансы задаются в базисных пунктах 0..10000 (10000 = 100 %), что делает их целочисленными
/// и культуронезависимыми.
/// </remarks>
public sealed class CuriosityGenerationConfig
{
    /// <summary>Шанс появления первого космического объекта в системе по умолчанию (15 %).</summary>
    public const int DefaultSpaceObjectChanceBasisPoints = 1500;

    /// <summary>Шанс появления аномалии у одной планеты по умолчанию (3,5 %).</summary>
    public const int DefaultPlanetAnomalyChanceBasisPoints = 350;

    /// <summary>Максимум космических объектов в одной системе по умолчанию.</summary>
    public const int DefaultMaxSpaceObjectsPerSystem = 2;

    /// <summary>Максимум аномальных планет в одной системе по умолчанию.</summary>
    public const int DefaultMaxPlanetAnomaliesPerSystem = 2;

    /// <summary>Максимум всех диковинок в одной системе по умолчанию.</summary>
    public const int DefaultMaxTotalPerSystem = 4;

    /// <summary>Максимально допустимый лимит слотов в конфигурации (защита от случайного перебора).</summary>
    public const int MaxSupportedPerSystem = 64;

    /// <summary>Конфигурация по умолчанию с редкими находками и лимитами MVP.</summary>
    public static CuriosityGenerationConfig Default { get; } = new();

    /// <summary>Шанс появления первого космического объекта в системе, базисные пункты 0..10000.</summary>
    public int SpaceObjectChanceBasisPoints { get; init; } = DefaultSpaceObjectChanceBasisPoints;

    /// <summary>Шанс появления аномалии у каждой отдельной планеты, базисные пункты 0..10000.</summary>
    public int PlanetAnomalyChanceBasisPoints { get; init; } = DefaultPlanetAnomalyChanceBasisPoints;

    /// <summary>Максимум космических объектов в одной системе (0 — отключить).</summary>
    public int MaxSpaceObjectsPerSystem { get; init; } = DefaultMaxSpaceObjectsPerSystem;

    /// <summary>Максимум аномальных планет в одной системе (0 — отключить).</summary>
    public int MaxPlanetAnomaliesPerSystem { get; init; } = DefaultMaxPlanetAnomaliesPerSystem;

    /// <summary>Общий максимум диковинок в одной системе (0 — отключить генерацию).</summary>
    public int MaxTotalPerSystem { get; init; } = DefaultMaxTotalPerSystem;

    /// <summary>
    /// Проверяет корректность значений конфигурации.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Если шанс вне 0..10000 или лимит вне 0..<see cref="MaxSupportedPerSystem"/>.</exception>
    internal void Validate()
    {
        RequireChance(SpaceObjectChanceBasisPoints, nameof(SpaceObjectChanceBasisPoints));
        RequireChance(PlanetAnomalyChanceBasisPoints, nameof(PlanetAnomalyChanceBasisPoints));
        RequireLimit(MaxSpaceObjectsPerSystem, nameof(MaxSpaceObjectsPerSystem));
        RequireLimit(MaxPlanetAnomaliesPerSystem, nameof(MaxPlanetAnomaliesPerSystem));
        RequireLimit(MaxTotalPerSystem, nameof(MaxTotalPerSystem));
    }

    private static void RequireChance(int value, string parameterName)
    {
        if (value < 0 || value > 10000)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                "Шанс должен быть в диапазоне 0..10000 базисных пунктов.");
        }
    }

    private static void RequireLimit(int value, string parameterName)
    {
        if (value < 0 || value > MaxSupportedPerSystem)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                $"Лимит должен быть в диапазоне 0..{MaxSupportedPerSystem}.");
        }
    }
}
