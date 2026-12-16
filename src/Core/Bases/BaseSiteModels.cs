using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Bases;

/// <summary>Ресурсная жила на площадке базы.</summary>
/// <param name="ItemId">Идентификатор ресурса из <see cref="ItemDefs"/>.</param>
/// <param name="Richness">Богатство жилы 0..100 (влияет на выход добычи).</param>
/// <param name="IsRare">Редкий ресурс.</param>
/// <param name="RequiredTier">Минимальный тир буровой для добычи.</param>
public sealed record BaseResourceVein(
    int ItemId,
    int Richness,
    bool IsRare,
    ToolTier RequiredTier);

/// <summary>Опасность площадки с уровнем серьёзности.</summary>
/// <param name="Kind">Вид опасности.</param>
/// <param name="Severity">Серьёзность 0..100.</param>
public sealed record BaseHazard(BaseHazardKind Kind, int Severity);

/// <summary>Слот модуля на сетке участка базы.</summary>
/// <param name="Index">Порядковый индекс слота 0..SlotCount−1.</param>
/// <param name="Section">Номер секции (ряд сетки).</param>
/// <param name="Column">Номер колонки внутри секции.</param>
/// <param name="GridX">Координата X на сетке (равна колонке).</param>
/// <param name="GridY">Координата Y на сетке (равна секции).</param>
/// <param name="IsPrimary">Главный слот секции (удобная стартовая точка).</param>
public sealed record BaseSlot(
    int Index,
    int Section,
    int Column,
    int GridX,
    int GridY,
    bool IsPrimary);

/// <summary>Ограничения и множители площадки.</summary>
/// <param name="BuildSpeedPercent">Скорость постройки в процентах (100 — штатная).</param>
/// <param name="PowerEfficiencyPercent">КПД выработки энергии в процентах (100 — штатный).</param>
/// <param name="DefenseBonusPercent">Бонус защитных систем площадки в процентах.</param>
/// <param name="MaxModules">Максимальное число одновременно стоящих модулей (равно числу слотов).</param>
public sealed record BaseSiteRestrictions(
    int BuildSpeedPercent,
    int PowerEfficiencyPercent,
    int DefenseBonusPercent,
    int MaxModules);

/// <summary>
/// Координаты и орбита площадки как чистые данные (без вычислений и движковых типов).
/// </summary>
/// <param name="Mode">Способ задания положения.</param>
/// <param name="SemiMajorAxisAu">Большая полуось орбиты в а.е. (для Кеплера/астероида/Лагранжа).</param>
/// <param name="Eccentricity">Эксцентриситет орбиты 0..1.</param>
/// <param name="InclinationDeg">Наклонение орбиты, градусы.</param>
/// <param name="LongitudeOfAscendingNodeDeg">Долгота восходящего узла, градусы.</param>
/// <param name="ArgumentOfPeriapsisDeg">Аргумент перицентра, градусы.</param>
/// <param name="MeanAnomalyAtEpochDeg">Средняя аномалия на эпоху, градусы.</param>
/// <param name="OrbitalPeriodSeconds">Период обращения по третьему закону Кеплера, секунды (0 — не задан).</param>
/// <param name="LatitudeDeg">Широта точки на поверхности/локального базиса, градусы.</param>
/// <param name="LongitudeDeg">Долгота точки на поверхности/локального базиса, градусы.</param>
/// <param name="AnchorTag">Строковая метка привязки (L1..L5, asteroid-…, lat/lon и т.п.).</param>
public sealed record BaseSiteOrbit(
    BaseOrbitMode Mode,
    double SemiMajorAxisAu,
    double Eccentricity,
    double InclinationDeg,
    double LongitudeOfAscendingNodeDeg,
    double ArgumentOfPeriapsisDeg,
    double MeanAnomalyAtEpochDeg,
    double OrbitalPeriodSeconds,
    double LatitudeDeg,
    double LongitudeDeg,
    string AnchorTag);

/// <summary>
/// Детерминированная площадка под базу. Создаётся только <see cref="BaseSiteGenerator"/>.
/// </summary>
/// <remarks>
/// Площадка полностью задаётся параметрами генерации: мировой сид, индексы галактики/системы/тела,
/// якорь и (для планетарной) тип планеты. Все коллекции неизменяемы и упорядочены детерминированно.
/// </remarks>
public sealed record BaseSite
{
    /// <summary>Мировой сид.</summary>
    public required ulong WorldSeed { get; init; }

    /// <summary>Индекс галактики.</summary>
    public required int GalaxyIndex { get; init; }

    /// <summary>Индекс звёздной системы.</summary>
    public required int SystemIndex { get; init; }

    /// <summary>Индекс небесного тела/опорного объекта.</summary>
    public required int BodyIndex { get; init; }

    /// <summary>Дополнительный якорь площадки (выбирает конкретную точку у тела).</summary>
    public required ulong Anchor { get; init; }

    /// <summary>Производный сид площадки.</summary>
    public required ulong SiteSeed { get; init; }

    /// <summary>Детерминированный ключ площадки (для реестра и сохранений).</summary>
    public required ulong SiteKey { get; init; }

    /// <summary>Тип площадки.</summary>
    public required BaseSiteKind Kind { get; init; }

    /// <summary>Размер участка.</summary>
    public required BaseSiteSize Size { get; init; }

    /// <summary>Класс базы (форпост/станция/цитадель).</summary>
    public required BaseSiteClass SiteClass { get; init; }

    /// <summary>Слоты под модули на сетке участка.</summary>
    public required IReadOnlyList<BaseSlot> Slots { get; init; }

    /// <summary>Ресурсные жилы площадки.</summary>
    public required IReadOnlyList<BaseResourceVein> ResourceVeins { get; init; }

    /// <summary>Опасности площадки.</summary>
    public required IReadOnlyList<BaseHazard> Hazards { get; init; }

    /// <summary>Ограничения и множители площадки.</summary>
    public required BaseSiteRestrictions Restrictions { get; init; }

    /// <summary>Координаты/орбита площадки как данные.</summary>
    public required BaseSiteOrbit Orbit { get; init; }

    /// <summary>Тип планеты для планетарной площадки; <see langword="null"/> для космической.</summary>
    public PlanetType? PlanetType { get; init; }

    /// <summary>Можно ли строить базу на этой площадке.</summary>
    public required bool CanBuild { get; init; }

    /// <summary>Русская причина запрета строительства (пусто, если строить можно).</summary>
    public string RestrictionReason { get; init; } = string.Empty;

    /// <summary>Количество слотов под модули.</summary>
    public int SlotCount => Slots.Count;

    /// <summary>Есть ли у площадки опасность указанного вида.</summary>
    /// <param name="kind">Вид опасности.</param>
    public bool HasHazard(BaseHazardKind kind)
    {
        for (int i = 0; i < Hazards.Count; i++)
        {
            if (Hazards[i].Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Максимальная серьёзность опасностей площадки (0 — опасностей нет).</summary>
    public int MaxHazardSeverity
    {
        get
        {
            int max = 0;
            for (int i = 0; i < Hazards.Count; i++)
            {
                if (Hazards[i].Severity > max)
                {
                    max = Hazards[i].Severity;
                }
            }

            return max;
        }
    }
}
