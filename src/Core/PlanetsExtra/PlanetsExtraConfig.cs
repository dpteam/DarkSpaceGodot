using System;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Настройки редкости и лимитов генератора планетных диковин.
/// </summary>
/// <remarks>
/// <para>
/// Все шансы — целые базисные пункты 0..10000 (10000 = 100 %), поэтому они культуронезависимы
/// и не зависят от плавающей точки. Значения по умолчанию делают находки редкими:
/// планема появляется примерно у 12 % систем (и ещё 7 % — межзвёздный дрейф),
/// структура — в среднем у каждого второго слота поверхности, поселение — примерно в трети слотов.
/// </para>
/// <para>
/// <see cref="Validate"/> бросает <see cref="ArgumentOutOfRangeException"/> на заведомо некорректные
/// значения; <see cref="Clamped"/> возвращает копию, прижатую к поддерживаемым пределам, — используется
/// при чтении сейва и при сужении диапазонов вызывающим кодом.
/// </para>
/// </remarks>
public sealed class PlanetsExtraConfig
{
    /// <summary>Максимально поддерживаемое число слотов одного типа на систему/тело.</summary>
    public const int MaxSupportedSlots = 32;

    /// <summary>Шанс появления планеты-сироты на окраине системы по умолчанию (12 %).</summary>
    public const int DefaultPlanemoOutskirtsChanceBasisPoints = 1200;

    /// <summary>Шанс межзвёздного дрейфа рядом с системой по умолчанию (7 %).</summary>
    public const int DefaultPlanemoInterstellarChanceBasisPoints = 700;

    /// <summary>Шанс структуры/руины в слоте поверхности по умолчанию (60 %).</summary>
    public const int DefaultStructureChanceBasisPoints = 6000;

    /// <summary>Шанс поселения в слоте поверхности по умолчанию (30 %).</summary>
    public const int DefaultSettlementChanceBasisPoints = 3000;

    /// <summary>Вероятность полезной находки вместо пустышки по умолчанию (ровно 50 %).</summary>
    public const int DefaultPayloadChanceBasisPoints = 5000;

    private static readonly PlanetsExtraConfig DefaultValue = new();

    /// <summary>Настройки по умолчанию.</summary>
    public static PlanetsExtraConfig Default => DefaultValue;

    /// <summary>Шанс появления планеты-сироты на окраине системы (0..10000).</summary>
    public int PlanemoOutskirtsChanceBasisPoints { get; init; } = DefaultPlanemoOutskirtsChanceBasisPoints;

    /// <summary>Шанс появления планеты-сироты в межзвёздном дрейфе рядом с системой (0..10000).</summary>
    public int PlanemoInterstellarChanceBasisPoints { get; init; } = DefaultPlanemoInterstellarChanceBasisPoints;

    /// <summary>Максимум планет-сирот на окраине одной системы.</summary>
    public int MaxPlanemosOnOutskirts { get; init; } = 2;

    /// <summary>Максимум планет-сирот в межзвёздном дрейфе рядом с одной системой.</summary>
    public int MaxPlanemosInterstellar { get; init; } = 1;

    /// <summary>Общий максимум планет-сирот, привязанных к одной системе.</summary>
    public int MaxPlanemosTotalPerSystem { get; init; } = 3;

    /// <summary>Шанс структуры/руины в одном слоте поверхности (0..10000).</summary>
    public int StructureChanceBasisPoints { get; init; } = DefaultStructureChanceBasisPoints;

    /// <summary>Максимум структур на одном теле.</summary>
    public int MaxStructuresPerBody { get; init; } = 4;

    /// <summary>Шанс поселения в одном слоте поверхности (0..10000).</summary>
    public int SettlementChanceBasisPoints { get; init; } = DefaultSettlementChanceBasisPoints;

    /// <summary>Максимум поселений на одном теле (или в поясе/на орбите).</summary>
    public int MaxSettlementsPerBody { get; init; } = 2;

    /// <summary>Вероятность полезной находки у планеты-сироты (0..10000; 5000 — ровно 50/50).</summary>
    public int PayloadChanceBasisPoints { get; init; } = DefaultPayloadChanceBasisPoints;

    /// <summary>Проверяет корректность настроек.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если шанс вне 0..10000 или лимит вне 0..<see cref="MaxSupportedSlots"/>.</exception>
    public void Validate()
    {
        RequireChance(PlanemoOutskirtsChanceBasisPoints, nameof(PlanemoOutskirtsChanceBasisPoints));
        RequireChance(PlanemoInterstellarChanceBasisPoints, nameof(PlanemoInterstellarChanceBasisPoints));
        RequireChance(StructureChanceBasisPoints, nameof(StructureChanceBasisPoints));
        RequireChance(SettlementChanceBasisPoints, nameof(SettlementChanceBasisPoints));
        RequireChance(PayloadChanceBasisPoints, nameof(PayloadChanceBasisPoints));
        RequireLimit(MaxPlanemosOnOutskirts, nameof(MaxPlanemosOnOutskirts));
        RequireLimit(MaxPlanemosInterstellar, nameof(MaxPlanemosInterstellar));
        RequireLimit(MaxPlanemosTotalPerSystem, nameof(MaxPlanemosTotalPerSystem));
        RequireLimit(MaxStructuresPerBody, nameof(MaxStructuresPerBody));
        RequireLimit(MaxSettlementsPerBody, nameof(MaxSettlementsPerBody));
    }

    /// <summary>
    /// Возвращает копию настроек с полями, прижатыми к поддерживаемым пределам.
    /// </summary>
    /// <remarks>
    /// Клампы: шансы — в [0; 10000], лимиты — в [0; <see cref="MaxSupportedSlots"/>]. Метод идемпотентен.
    /// </remarks>
    public PlanetsExtraConfig Clamped()
    {
        return new PlanetsExtraConfig
        {
            PlanemoOutskirtsChanceBasisPoints = Math.Clamp(PlanemoOutskirtsChanceBasisPoints, 0, 10000),
            PlanemoInterstellarChanceBasisPoints = Math.Clamp(PlanemoInterstellarChanceBasisPoints, 0, 10000),
            MaxPlanemosOnOutskirts = Math.Clamp(MaxPlanemosOnOutskirts, 0, MaxSupportedSlots),
            MaxPlanemosInterstellar = Math.Clamp(MaxPlanemosInterstellar, 0, MaxSupportedSlots),
            MaxPlanemosTotalPerSystem = Math.Clamp(MaxPlanemosTotalPerSystem, 0, MaxSupportedSlots),
            StructureChanceBasisPoints = Math.Clamp(StructureChanceBasisPoints, 0, 10000),
            MaxStructuresPerBody = Math.Clamp(MaxStructuresPerBody, 0, MaxSupportedSlots),
            SettlementChanceBasisPoints = Math.Clamp(SettlementChanceBasisPoints, 0, 10000),
            MaxSettlementsPerBody = Math.Clamp(MaxSettlementsPerBody, 0, MaxSupportedSlots),
            PayloadChanceBasisPoints = Math.Clamp(PayloadChanceBasisPoints, 0, 10000),
        };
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
        if (value < 0 || value > MaxSupportedSlots)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                $"Лимит должен быть в диапазоне 0..{MaxSupportedSlots}.");
        }
    }
}