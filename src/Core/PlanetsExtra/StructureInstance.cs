using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Неизменяемый экземпляр процедурной структуры/руины на поверхности планеты.
/// </summary>
/// <remarks>
/// <para>
/// Координаты заданы на сетке 0.5° (широта −90…90, долгота −180…180) — той же, что использует
/// <c>LandingSiteGenerator</c>, поэтому структуру можно сопоставить с посадочной площадкой
/// и участком <c>SurfaceLayout</c>. <see cref="Direction"/> — единичное направление от центра планеты;
/// высота рельефа не хранится, а вычисляется через <see cref="PlanetTerrain"/> в точке структуры,
/// чтобы модуль оставался независимым от конкретной модели планеты.
/// </para>
/// <para>
/// Флаги <see cref="Discovered"/> и <see cref="Looted"/> — рантайм-состояние, а не результат генерации:
/// они сохраняются отдельно и по умолчанию <see langword="false"/>.
/// </para>
/// </remarks>
public sealed record StructureInstance
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор типа из <see cref="StructureCatalog"/>.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Процедурное имя/обозначение.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Описание внешнего вида.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Локальная история места.</summary>
    public string Story { get; init; } = string.Empty;

    /// <summary>Тип структуры.</summary>
    public StructureKind Kind { get; init; }

    /// <summary>Состояние структуры.</summary>
    public StructureCondition Condition { get; init; }

    /// <summary>Опасности структуры (набор флагов).</summary>
    public StructureHazard Hazards { get; init; }

    /// <summary>Вид лута.</summary>
    public StructureLootKind LootKind { get; init; }

    /// <summary>Идентификатор предмета лута из <c>ItemDefs</c>; 0 — предмета нет.</summary>
    public int LootItemId { get; init; }

    /// <summary>Количество единиц лута.</summary>
    public int LootQuantity { get; init; }

    /// <summary>Текст лута/предупреждения.</summary>
    public string LootText { get; init; } = string.Empty;

    /// <summary>Исследовательская ценность (0..100).</summary>
    public int ResearchValue { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс тела (планеты) в системе.</summary>
    public int BodyIndex { get; init; }

    /// <summary>Биом планеты (тип планеты).</summary>
    public PlanetType Biome { get; init; }

    /// <summary>Номер слота структуры на теле.</summary>
    public int SiteIndex { get; init; }

    /// <summary>Широта, градусы (−90…90).</summary>
    public double LatitudeDeg { get; init; }

    /// <summary>Долгота, градусы (−180…180).</summary>
    public double LongitudeDeg { get; init; }

    /// <summary>Единичное направление от центра планеты к структуре.</summary>
    public Vector3D Direction { get; init; }

    /// <summary>Радиус пятна застройки/зоны влияния, м.</summary>
    public double RadiusMeters { get; init; }

    /// <summary>Высота (для кратера — глубина) структуры, м.</summary>
    public double HeightMeters { get; init; }

    /// <summary>Структура уже обнаружена игроком.</summary>
    public bool Discovered { get; init; }

    /// <summary>Лут структуры уже изъят.</summary>
    public bool Looted { get; init; }

    /// <summary>Есть ли лут (вид лута не <see cref="StructureLootKind.None"/> и количество &gt; 0).</summary>
    public bool HasLoot => LootKind != StructureLootKind.None && LootQuantity > 0;

    /// <summary>Высота рельефа над опорной сферой планеты в точке структуры, км.</summary>
    /// <param name="planet">Данные планеты (сид рельефа).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public double SurfaceElevationKm(PlanetData planet) => PlanetTerrain.ElevationKm(planet, Direction);

    /// <summary>
    /// Позиция структуры на поверхности относительно центра планеты (R + рельеф) в AU.
    /// </summary>
    /// <param name="planet">Данные планеты (сид рельефа).</param>
    /// <param name="bodyRadiusAu">Опорный радиус планеты R, AU (положительный и конечный).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус планеты некорректен.</exception>
    public Vector3D SurfacePositionAu(PlanetData planet, double bodyRadiusAu)
    {
        ArgumentNullException.ThrowIfNull(planet);
        if (!double.IsFinite(bodyRadiusAu) || bodyRadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bodyRadiusAu),
                bodyRadiusAu,
                "Радиус планеты должен быть положительным и конечным.");
        }

        double radius = PlanetTerrain.SurfaceRadiusAu(bodyRadiusAu, planet, Direction);
        return Direction * radius;
    }

    /// <summary>Возвращает копию структуры с обновлёнными рантайм-флагами.</summary>
    /// <param name="discovered">Обнаружена ли структура.</param>
    /// <param name="looted">Изъят ли лут.</param>
    public StructureInstance WithState(bool discovered, bool looted)
        => this with { Discovered = discovered, Looted = looted };
}