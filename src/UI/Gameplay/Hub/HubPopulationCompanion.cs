using System;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Population;
using DarkSpace.Core.Station.Crowd;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Мост между параметрами станционного хаба/мира и ядром населения Phase 1.
/// </summary>
/// <remarks>
/// Помогает интегратору собрать детерминированный <see cref="PopulationPlan"/> из тех же
/// входных данных, что и <c>StationNpcCatalog</c> (worldSeed, имя станции, тип планеты, система, смена),
/// открыть <see cref="PopulationRosterPanel"/> и наполнить <c>HubPresenceRoster</c> через
/// <see cref="HubPopulationAdapter"/>. Не изменяет существующий хаб и его тесты.
/// </remarks>
public static class HubPopulationCompanion
{
    /// <summary>Создаёт запрос населения для орбитальной/доковой станции.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="stationName">Название станции (пустое заменяется на «ТИХАЯ ПРИСТАНЬ»).</param>
    /// <param name="planetType">Тип планеты-хозяина.</param>
    /// <param name="systemIndex">Индекс системы (клампится в ≥ 0).</param>
    /// <param name="runIndex">Индекс смены (клампится в ≥ 0).</param>
    /// <param name="faction">Фракция станции.</param>
    public static PopulationSiteRequest CreateStationRequest(
        ulong worldSeed,
        string? stationName,
        PlanetType planetType,
        int systemIndex = 0,
        int runIndex = 0,
        FactionId faction = FactionId.FreeTradersGuild)
    {
        string rawName = (stationName ?? string.Empty).Trim();
        string displayName = rawName.Length == 0 ? "ТИХАЯ ПРИСТАНЬ" : rawName;
        int safeSystem = Math.Max(0, systemIndex);
        int safeRun = Math.Max(0, runIndex);
        string siteId = string.Create(
            CultureInfo.InvariantCulture,
            $"station:{displayName}:{safeSystem}:{safeRun}");
        PopulationStationType stationType = StationTypeFor(planetType, faction);
        return new PopulationSiteRequest
        {
            WorldSeed = worldSeed,
            SiteId = siteId,
            SiteName = displayName,
            SiteKind = PopulationSiteKind.Station,
            StationType = stationType,
            FactionId = faction,
            CultureId = stationType == PopulationStationType.TradeHub ? 2 : 1,
            ReligionId = 1,
            TechLevel = 7,
            Biome = planetType,
            Atmosphere = AtmosphereFor(planetType),
            Wealth = 55,
            Trade = stationType == PopulationStationType.TradeHub ? 72 : 55,
            Migration = stationType == PopulationStationType.Frontier ? 35 : 48,
        };
    }

    /// <summary>Строит детерминированный план населения станции.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="stationName">Название станции.</param>
    /// <param name="planetType">Тип планеты-хозяина.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="runIndex">Индекс смены.</param>
    /// <param name="faction">Фракция станции.</param>
    public static PopulationPlan BuildStationPlan(
        ulong worldSeed,
        string? stationName,
        PlanetType planetType,
        int systemIndex = 0,
        int runIndex = 0,
        FactionId faction = FactionId.FreeTradersGuild)
        => PopulationRules.BuildPlan(CreateStationRequest(worldSeed, stationName, planetType, systemIndex, runIndex, faction));

    /// <summary>
    /// Строит план процедурной 3D-толпы хаба, связанный с тем же <see cref="PopulationPlan"/>,
    /// что и панель населения: жители получают стабильные слоты населения.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="stationName">Название станции.</param>
    /// <param name="planetType">Тип планеты-хозяина.</param>
    /// <param name="density">Плотность толпы (0…200).</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="runIndex">Индекс смены.</param>
    /// <param name="faction">Фракция станции.</param>
    /// <returns>Детерминированный план толпы для <c>StationHubView</c>.</returns>
    public static StationCrowdPlan BuildCrowdPlan(
        ulong worldSeed,
        string? stationName,
        PlanetType planetType,
        int density = StationCrowdCatalog.MaxResidents,
        int systemIndex = 0,
        int runIndex = 0,
        FactionId faction = FactionId.FreeTradersGuild)
    {
        PopulationPlan population = BuildStationPlan(worldSeed, stationName, planetType, systemIndex, runIndex, faction);
        return StationCrowdPlan.BuildWithPopulation(worldSeed, density, population.SlotCount);
    }

    /// <summary>Создаёт запрос населения для города/поселения/столицы/аванпоста/каравана.</summary>
    /// <param name="kind">Тип места.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="siteId">Стабильный ключ места.</param>
    /// <param name="siteName">Название места.</param>
    /// <param name="biome">Биом.</param>
    /// <param name="atmosphere">Атмосфера/среда.</param>
    /// <param name="faction">Основная фракция.</param>
    /// <param name="wealth">Богатство 0…100.</param>
    /// <param name="trade">Торговля 0…100.</param>
    /// <param name="migration">Миграция 0…100.</param>
    /// <param name="cultureId">Индекс культуры.</param>
    /// <param name="religionId">Индекс религии.</param>
    /// <param name="isClosed">Закрытое/карантинное место.</param>
    public static PopulationSiteRequest CreateSiteRequest(
        PopulationSiteKind kind,
        ulong worldSeed,
        string siteId,
        string siteName,
        PlanetType biome = PlanetType.Rocky,
        PopulationAtmosphere atmosphere = PopulationAtmosphere.Breathable,
        FactionId faction = FactionId.FreeTradersGuild,
        int wealth = 50,
        int trade = 50,
        int migration = 25,
        int cultureId = 0,
        int religionId = 0,
        bool isClosed = false)
    {
        return new PopulationSiteRequest
        {
            WorldSeed = worldSeed,
            SiteId = siteId ?? string.Empty,
            SiteName = siteName ?? string.Empty,
            SiteKind = kind,
            FactionId = faction,
            CultureId = cultureId,
            ReligionId = religionId,
            TechLevel = kind is PopulationSiteKind.Settlement or PopulationSiteKind.Outpost ? 4 : 7,
            Biome = biome,
            Atmosphere = atmosphere,
            Wealth = wealth,
            Trade = trade,
            Migration = migration,
            IsClosed = isClosed,
        };
    }

    /// <summary>Строит список населения для панели/QA (до 96 участников, детерминированно по плану).</summary>
    /// <param name="plan">План населения.</param>
    /// <param name="maxMembers">Максимум участников (≤ 0 — все слоты плана).</param>
    public static PopulationRosterModel BuildRoster(PopulationPlan plan, int maxMembers = 96)
        => PopulationRosterModel.ForPlan(plan, maxMembers);

    /// <summary>Переводит тип планеты в характер среды для населения.</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static PopulationAtmosphere AtmosphereFor(PlanetType planetType) => planetType switch
    {
        PlanetType.Toxic => PopulationAtmosphere.Toxic,
        PlanetType.Radioactive => PopulationAtmosphere.Corrosive,
        PlanetType.GasGiant => PopulationAtmosphere.Plasma,
        PlanetType.Ice => PopulationAtmosphere.Thin,
        PlanetType.Volcanic => PopulationAtmosphere.HighPressure,
        PlanetType.Oceanic => PopulationAtmosphere.Subsurface,
        PlanetType.Desert => PopulationAtmosphere.Thin,
        _ => PopulationAtmosphere.Breathable,
    };

    /// <summary>Переводит тип планеты/фракцию в специализацию станции.</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="faction">Фракция.</param>
    public static PopulationStationType StationTypeFor(PlanetType planetType, FactionId faction)
    {
        if (faction == FactionId.RustRaiders)
        {
            return PopulationStationType.Frontier;
        }

        if (faction == FactionId.EmpireOfDawn)
        {
            return PopulationStationType.Military;
        }

        if (faction == FactionId.GreatArchitectCult)
        {
            return PopulationStationType.Religious;
        }

        if (faction == FactionId.OrderOfKeepers)
        {
            return PopulationStationType.Research;
        }

        if (faction == FactionId.FreeTradersGuild)
        {
            return PopulationStationType.TradeHub;
        }

        return planetType switch
        {
            PlanetType.Toxic or PlanetType.Volcanic or PlanetType.Radioactive => PopulationStationType.Mining,
            PlanetType.Ice => PopulationStationType.Research,
            _ => PopulationStationType.TradeHub,
        };
    }
}
