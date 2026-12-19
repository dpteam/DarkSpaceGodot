using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Population;

/// <summary>
/// Детерминированные правила демографии и расового состава населённых мест.
/// </summary>
/// <remarks>
/// <para>
/// План зависит только от <see cref="PopulationSiteRequest"/>: <c>(worldSeed, siteId/siteSeed, siteKind,
/// stationType, factionId, cultureId, religionId, techLevel, biome, atmosphere, wealth, trade, migration,
/// district, isClosed)</c>. Никаких системных часов, <see cref="System.Random"/>, <see cref="Guid"/>,
/// <c>GetHashCode</c> или строковых хешей платформы.
/// </para>
/// <para>
/// Культурные/политические/религиозные различия описываются бытом, календарями, пошлинами и
/// протоколами; «враждебные» группы — это криминальные или политически конфликтующие структуры,
/// а не расовая неприязнь. Крупные города/станции/столицы гарантированно многорасовые, маленькие
/// и закрытые поселения получают локальный состав.
/// </para>
/// </remarks>
public static class PopulationRules
{
    private const int MinSiteSeedSalt = 1;
    private const int MaxRaces = 8;
    private const int RaceSeedStride = 131;
    private const int PersonNamePoolSize = 8;

    /// <summary>Строит детерминированный демографический план населённого места.</summary>
    /// <param name="request">Параметры места; <see langword="null"/> недопустим.</param>
    /// <returns>Новый неизменяемый план населения.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static PopulationPlan BuildPlan(PopulationSiteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ulong root = PopulationSeeds.Root(request.WorldSeed);
        PopulationSiteRequest normalized = NormalizeRequest(request);
        ulong siteSeed = normalized.SiteSeed != 0UL ? normalized.SiteSeed : ComputeSiteSeed(normalized);
        string siteKey = BuildSiteKey(normalized, siteSeed);
        string siteName = BuildSiteName(normalized, siteKey);
        PopulationSizeClass sizeClass = ResolveSizeClass(normalized);
        int densityMultiplier = PopulationDensity.NormalizeMultiplier(normalized.ResidentMultiplier);
        int densityTierPermille = normalized.ResidentMultiplier == PopulationDensity.LegacyMultiplier
            ? 1000
            : PopulationDensity.TierPermille(normalized);
        int residentCount = PopulationDensity.ResidentCount(sizeClass, densityMultiplier, densityTierPermille);
        int floorCount = ResolveFloorCount(normalized.SiteKind, sizeClass);

        int[] raceWeights = BuildRaceWeights(normalized, sizeClass);
        int dominantIndex = PickWeighted(raceWeights, PopulationSeeds.For(root, PopulationSeedPurpose.DominantRace, siteSeed, 0L, 0));
        int targetRaces = ResolveRaceCount(normalized, sizeClass, siteSeed, root);
        var chosen = new List<int>(targetRaces) { dominantIndex };
        var remaining = new bool[MaxRaces];
        remaining[dominantIndex] = false;
        for (int i = 0; i < MaxRaces; i++)
        {
            remaining[i] = i != dominantIndex;
        }

        for (int pick = 1; pick < targetRaces; pick++)
        {
            var pickWeights = new int[MaxRaces];
            for (int i = 0; i < MaxRaces; i++)
            {
                pickWeights[i] = remaining[i] ? raceWeights[i] : 0;
            }

            int selected = PickWeighted(pickWeights, PopulationSeeds.For(root, PopulationSeedPurpose.MinorityRace, siteSeed, pick, 0));
            chosen.Add(selected);
            remaining[selected] = false;
        }

        int[] raceShares = AllocateRaceShares(normalized, sizeClass, chosen, raceWeights, root, siteSeed);
        var order = new List<int>(chosen.Count);
        for (int i = 0; i < chosen.Count; i++)
        {
            order.Add(i);
        }

        order.Sort((a, b) =>
        {
            int share = raceShares[b].CompareTo(raceShares[a]);
            return share != 0 ? share : a.CompareTo(b);
        });
        var sortedChosen = new List<int>(chosen.Count);
        var sortedShares = new int[chosen.Count];
        for (int i = 0; i < order.Count; i++)
        {
            sortedChosen.Add(chosen[order[i]]);
            sortedShares[i] = raceShares[order[i]];
        }

        chosen = sortedChosen;
        raceShares = sortedShares;
        var races = new List<PopulationRaceShare>(chosen.Count);
        for (int i = 0; i < chosen.Count; i++)
        {
            RaceArchetype archetype = (RaceArchetype)chosen[i];
            PopulationPresence presence = i == 0
                ? PopulationPresence.Local
                : ResolveMinorityPresence(normalized, sizeClass, raceShares[i], root, siteSeed, i);
            races.Add(BuildRaceShare(request.WorldSeed, archetype, chosen[i], raceShares[i], i == 0, presence, -1));
        }

        var cultures = BuildCultures(normalized, sizeClass, root, siteSeed);
        var factions = BuildFactions(normalized, sizeClass, root, siteSeed);
        var districts = BuildDistricts(normalized, sizeClass, floorCount, residentCount, races, root, siteSeed, siteKey);
        AttachRaceDistricts(races, districts);
        var enclaves = BuildEnclaves(normalized, sizeClass, races, districts, root, siteSeed, siteKey);
        var visitors = BuildVisitors(normalized, sizeClass, races, root, siteSeed);
        var tensions = BuildTensions(normalized, sizeClass, districts, root, siteSeed);
        var notables = BuildNotables(normalized, sizeClass, districts, visitors);
        return new PopulationPlan(
            root,
            siteSeed,
            normalized,
            siteKey,
            siteName,
            sizeClass,
            residentCount,
            densityMultiplier,
            densityTierPermille,
            floorCount,
            races.AsReadOnly(),
            cultures,
            factions,
            districts,
            enclaves,
            visitors,
            tensions,
            notables);
    }

    /// <summary>Вычисляет производный сид места из параметров запроса (без учёта <see cref="PopulationSiteRequest.SiteSeed"/>).</summary>
    /// <param name="request">Параметры места.</param>
    /// <returns>Ненулевой детерминированный сид.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static ulong ComputeSiteSeed(PopulationSiteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        PopulationSiteRequest n = NormalizeRequest(request);
        ulong seed = SeedHelper.Combine(
            n.WorldSeed,
            SeedHelper.FromString("population-site-v1"),
            SeedHelper.FromString(n.SiteId),
            (ulong)(uint)n.SiteKind,
            (ulong)(uint)n.StationType,
            (ulong)(uint)n.FactionId,
            (ulong)(uint)n.CultureId,
            (ulong)(uint)n.ReligionId,
            (ulong)(uint)n.TechLevel,
            (ulong)(uint)n.Biome,
            (ulong)(uint)n.Atmosphere,
            (ulong)(uint)n.Wealth,
            (ulong)(uint)n.Trade,
            (ulong)(uint)n.Migration,
            n.IsClosed ? 1UL : 0UL,
            (ulong)(uint)(n.PrimaryDistrictId + 1));
        return PopulationSeeds.NonZero(PopulationSeeds.Mix(seed ^ (ulong)MinSiteSeedSalt));
    }

    /// <summary>Нормализует запрос: клампит диапазоны и подставляет безопасные значения.</summary>
    /// <param name="request">Исходный запрос.</param>
    /// <returns>Новый нормализованный запрос (исходный не изменяется).</returns>
    public static PopulationSiteRequest NormalizeRequest(PopulationSiteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string siteId = Limit((request.SiteId ?? string.Empty).Trim(), 64);
        string siteName = Limit((request.SiteName ?? string.Empty).Trim(), 64);
        return new PopulationSiteRequest
        {
            WorldSeed = request.WorldSeed,
            SiteSeed = request.SiteSeed,
            SiteId = siteId,
            SiteName = siteName,
            SiteKind = Enum.IsDefined(request.SiteKind) ? request.SiteKind : PopulationSiteKind.Station,
            StationType = Enum.IsDefined(request.StationType) ? request.StationType : PopulationStationType.None,
            FactionId = Enum.IsDefined(request.FactionId) ? request.FactionId : FactionId.FreeTradersGuild,
            CultureId = Math.Clamp(request.CultureId, 0, 4095),
            ReligionId = Math.Clamp(request.ReligionId, 0, 4095),
            TechLevel = Math.Clamp(request.TechLevel, 0, 10),
            Biome = Enum.IsDefined(request.Biome) ? request.Biome : PlanetType.Rocky,
            Atmosphere = Enum.IsDefined(request.Atmosphere) ? request.Atmosphere : PopulationAtmosphere.Breathable,
            Wealth = Math.Clamp(request.Wealth, 0, 100),
            Trade = Math.Clamp(request.Trade, 0, 100),
            Migration = Math.Clamp(request.Migration, 0, 100),
            PrimaryDistrictId = Math.Clamp(request.PrimaryDistrictId, -1, 256),
            IsClosed = request.IsClosed,
            ResidentMultiplier = request.ResidentMultiplier <= 0
                ? PopulationDensity.DefaultMultiplier
                : Math.Clamp(request.ResidentMultiplier, PopulationDensity.MinMultiplier, PopulationDensity.MaxMultiplier),
        };
    }

    private static string BuildSiteKey(PopulationSiteRequest request, ulong seed)
    {
        if (request.SiteId.Length > 0)
        {
            return request.SiteId;
        }

        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"site-{request.SiteKind.ToString().ToLowerInvariant()}-{seed:X16}");
    }

    private static string BuildSiteName(PopulationSiteRequest request, string siteKey)
    {
        if (request.SiteName.Length > 0)
        {
            return request.SiteName;
        }

        string label = PopulationCatalog.SiteKindLabel(request.SiteKind);
        string shortKey = siteKey.Length <= 20 ? siteKey : siteKey[..20];
        return label + " «" + shortKey + "»";
    }

    private static PopulationSizeClass ResolveSizeClass(PopulationSiteRequest request)
    {
        int score = request.SiteKind switch
        {
            PopulationSiteKind.Capital => 92,
            PopulationSiteKind.City => 54,
            PopulationSiteKind.Station => 46,
            PopulationSiteKind.Settlement => 24,
            PopulationSiteKind.Outpost => 16,
            _ => 12,
        };
        score += request.Wealth / 5;
        score += request.Trade / 6;
        score += request.Migration / 8;
        score += request.StationType switch
        {
            PopulationStationType.TradeHub => 20,
            PopulationStationType.Military => 18,
            PopulationStationType.Research => 18,
            PopulationStationType.Religious => 14,
            PopulationStationType.Industrial => 14,
            PopulationStationType.Resort => 14,
            PopulationStationType.Mining => 8,
            _ => 0,
        };
        score += request.TechLevel * 2;
        if (request.IsClosed)
        {
            score -= 18;
        }

        if (request.SiteKind is PopulationSiteKind.Outpost or PopulationSiteKind.Settlement or PopulationSiteKind.Caravan)
        {
            score = Math.Min(score, 79);
        }

        if (request.SiteKind == PopulationSiteKind.Capital)
        {
            return PopulationSizeClass.Large;
        }

        if (request.SiteKind is PopulationSiteKind.Outpost or PopulationSiteKind.Caravan && score < 60)
        {
            return PopulationSizeClass.Small;
        }

        if (score >= 88)
        {
            return PopulationSizeClass.Large;
        }

        return score >= 44 ? PopulationSizeClass.Medium : PopulationSizeClass.Small;
    }

    private static int ResolveFloorCount(PopulationSiteKind kind, PopulationSizeClass size) => kind switch
    {
        PopulationSiteKind.Station => size switch
        {
            PopulationSizeClass.Large => 4,
            PopulationSizeClass.Medium => 3,
            _ => 2,
        },
        PopulationSiteKind.City => size == PopulationSizeClass.Small ? 1 : size == PopulationSizeClass.Medium ? 2 : 3,
        PopulationSiteKind.Capital => size == PopulationSizeClass.Large ? 4 : 3,
        PopulationSiteKind.Outpost => size == PopulationSizeClass.Small ? 1 : 2,
        _ => 1,
    };

    private static int[] BuildRaceWeights(PopulationSiteRequest request, PopulationSizeClass size)
    {
        int[] weights = { 70, 46, 40, 18, 40, 30, 36, 30 };

        switch (request.Biome)
        {
            case PlanetType.Desert:
            case PlanetType.Volcanic:
                weights[(int)RaceArchetype.Reptilian] += 75;
                weights[(int)RaceArchetype.Insectoid] += 14;
                weights[(int)RaceArchetype.Human] += 10;
                break;
            case PlanetType.Oceanic:
                weights[(int)RaceArchetype.Amphibious] += 85;
                weights[(int)RaceArchetype.Fungoid] += 12;
                break;
            case PlanetType.Jungle:
            case PlanetType.Toxic:
            case PlanetType.Radioactive:
                weights[(int)RaceArchetype.Fungoid] += 58;
                weights[(int)RaceArchetype.Insectoid] += 46;
                break;
            case PlanetType.Ice:
                weights[(int)RaceArchetype.Human] += 22;
                weights[(int)RaceArchetype.Cyborg] += 32;
                weights[(int)RaceArchetype.Synthetic] += 16;
                break;
            case PlanetType.GasGiant:
            case PlanetType.Exotic:
                weights[(int)RaceArchetype.EnergyBeing] += 88;
                weights[(int)RaceArchetype.Synthetic] += 30;
                break;
            case PlanetType.Rocky:
                weights[(int)RaceArchetype.Human] += 22;
                weights[(int)RaceArchetype.Cyborg] += 10;
                break;
        }

        if (request.SiteKind == PopulationSiteKind.Station)
        {
            weights[(int)RaceArchetype.Cyborg] += 22;
            weights[(int)RaceArchetype.Synthetic] += 22;
            weights[(int)RaceArchetype.Human] += 14;
            weights[(int)RaceArchetype.Amphibious] += 6;
        }
        else if (request.SiteKind is PopulationSiteKind.City or PopulationSiteKind.Capital)
        {
            weights[(int)RaceArchetype.Human] += 12;
            weights[(int)RaceArchetype.Reptilian] += 6;
        }

        switch (request.FactionId)
        {
            case FactionId.OrderOfKeepers:
                weights[(int)RaceArchetype.Human] += 20;
                weights[(int)RaceArchetype.Cyborg] += 16;
                weights[(int)RaceArchetype.Synthetic] += 28;
                break;
            case FactionId.VoidSyndicate:
                weights[(int)RaceArchetype.Human] += 16;
                weights[(int)RaceArchetype.Reptilian] += 22;
                weights[(int)RaceArchetype.Synthetic] += 22;
                break;
            case FactionId.EmpireOfDawn:
                weights[(int)RaceArchetype.Human] += 26;
                weights[(int)RaceArchetype.Cyborg] += 26;
                weights[(int)RaceArchetype.Reptilian] += 16;
                break;
            case FactionId.GreatArchitectCult:
                weights[(int)RaceArchetype.Human] += 20;
                weights[(int)RaceArchetype.EnergyBeing] += 32;
                weights[(int)RaceArchetype.Fungoid] += 20;
                weights[(int)RaceArchetype.Amphibious] += 10;
                break;
            case FactionId.FreeTradersGuild:
                weights[(int)RaceArchetype.Human] += 20;
                weights[(int)RaceArchetype.Amphibious] += 26;
                weights[(int)RaceArchetype.Reptilian] += 20;
                weights[(int)RaceArchetype.Synthetic] += 10;
                break;
            case FactionId.RustRaiders:
                weights[(int)RaceArchetype.Human] += 16;
                weights[(int)RaceArchetype.Reptilian] += 22;
                weights[(int)RaceArchetype.Cyborg] += 22;
                weights[(int)RaceArchetype.Insectoid] += 16;
                break;
        }

        switch (request.StationType)
        {
            case PopulationStationType.TradeHub:
                weights[(int)RaceArchetype.Amphibious] += 10;
                weights[(int)RaceArchetype.Reptilian] += 10;
                weights[(int)RaceArchetype.Human] += 10;
                break;
            case PopulationStationType.Military:
                weights[(int)RaceArchetype.Cyborg] += 18;
                weights[(int)RaceArchetype.Reptilian] += 10;
                break;
            case PopulationStationType.Religious:
                weights[(int)RaceArchetype.EnergyBeing] += 24;
                weights[(int)RaceArchetype.Fungoid] += 12;
                break;
            case PopulationStationType.Mining:
                weights[(int)RaceArchetype.Insectoid] += 20;
                weights[(int)RaceArchetype.Cyborg] += 12;
                break;
            case PopulationStationType.Research:
                weights[(int)RaceArchetype.Synthetic] += 26;
                weights[(int)RaceArchetype.Cyborg] += 12;
                break;
            case PopulationStationType.Frontier:
                weights[(int)RaceArchetype.Human] += 12;
                weights[(int)RaceArchetype.Cyborg] += 10;
                weights[(int)RaceArchetype.Reptilian] += 10;
                break;
            case PopulationStationType.Industrial:
                weights[(int)RaceArchetype.Cyborg] += 20;
                weights[(int)RaceArchetype.Insectoid] += 14;
                weights[(int)RaceArchetype.Synthetic] += 12;
                break;
            case PopulationStationType.Resort:
                weights[(int)RaceArchetype.Human] += 12;
                weights[(int)RaceArchetype.Amphibious] += 12;
                weights[(int)RaceArchetype.EnergyBeing] += 10;
                break;
        }

        switch (request.Atmosphere)
        {
            case PopulationAtmosphere.Vacuum:
            case PopulationAtmosphere.Toxic:
            case PopulationAtmosphere.Corrosive:
            case PopulationAtmosphere.HighPressure:
                weights[(int)RaceArchetype.Synthetic] += 22;
                weights[(int)RaceArchetype.Cyborg] += 16;
                weights[(int)RaceArchetype.Fungoid] += 10;
                break;
            case PopulationAtmosphere.Plasma:
                weights[(int)RaceArchetype.EnergyBeing] += 65;
                weights[(int)RaceArchetype.Synthetic] += 14;
                break;
            case PopulationAtmosphere.Subsurface:
                weights[(int)RaceArchetype.Amphibious] += 45;
                weights[(int)RaceArchetype.Fungoid] += 12;
                break;
            default:
                weights[(int)RaceArchetype.Human] += 10;
                break;
        }

        int culture = request.CultureId % 8;
        switch (culture)
        {
            case 0:
                weights[(int)RaceArchetype.Human] += 12;
                weights[(int)RaceArchetype.Cyborg] += 10;
                break;
            case 1:
                weights[(int)RaceArchetype.Cyborg] += 12;
                weights[(int)RaceArchetype.Synthetic] += 10;
                break;
            case 2:
                weights[(int)RaceArchetype.Human] += 8;
                weights[(int)RaceArchetype.Amphibious] += 12;
                break;
            case 3:
                weights[(int)RaceArchetype.Human] += 10;
                weights[(int)RaceArchetype.Cyborg] += 12;
                break;
            case 4:
                weights[(int)RaceArchetype.EnergyBeing] += 12;
                weights[(int)RaceArchetype.Human] += 8;
                break;
            case 5:
                weights[(int)RaceArchetype.Reptilian] += 12;
                weights[(int)RaceArchetype.Human] += 8;
                break;
            case 6:
                weights[(int)RaceArchetype.Synthetic] += 12;
                weights[(int)RaceArchetype.Human] += 8;
                break;
            default:
                weights[(int)RaceArchetype.Amphibious] += 12;
                weights[(int)RaceArchetype.Reptilian] += 10;
                break;
        }

        int religion = request.ReligionId % 6;
        if (religion == 1 || religion == 2)
        {
            weights[(int)RaceArchetype.Human] += 8;
            weights[(int)RaceArchetype.EnergyBeing] += 8;
        }
        else if (religion == 3)
        {
            weights[(int)RaceArchetype.Reptilian] += 8;
            weights[(int)RaceArchetype.Fungoid] += 8;
        }
        else if (religion == 4)
        {
            weights[(int)RaceArchetype.EnergyBeing] += 8;
            weights[(int)RaceArchetype.Synthetic] += 6;
        }

        // Чем выше миграция, тем ровнее распределение: меньше «генетического» перекоса.
        if (request.Migration >= 50)
        {
            int bonus = (request.Migration - 40) / 4;
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] += bonus;
            }
        }

        if (size == PopulationSizeClass.Large)
        {
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] += 6;
            }
        }

        for (int i = 0; i < weights.Length; i++)
        {
            if (weights[i] < 5)
            {
                weights[i] = 5;
            }
        }

        return weights;
    }

    private static int ResolveRaceCount(PopulationSiteRequest request, PopulationSizeClass size, ulong siteSeed, ulong root)
    {
        if (request.IsClosed && size == PopulationSizeClass.Small)
        {
            return 1;
        }

        if (request.SiteKind is PopulationSiteKind.Settlement or PopulationSiteKind.Outpost
            && request.Migration < 25 && request.Trade < 45)
        {
            return 1;
        }

        int min = size switch
        {
            PopulationSizeClass.Large => 3,
            PopulationSizeClass.Medium => 2,
            _ => 1,
        };

        if (request.SiteKind == PopulationSiteKind.Capital && !request.IsClosed)
        {
            min = Math.Max(min, 4);
        }

        if (request.SiteKind == PopulationSiteKind.Caravan && size == PopulationSizeClass.Small)
        {
            min = 2;
        }

        if (request.IsClosed)
        {
            min = Math.Max(1, min - 1);
        }

        int max = min + (size == PopulationSizeClass.Large ? 2 : size == PopulationSizeClass.Medium ? 1 : 0);
        if (request.Migration >= 60 || request.Trade >= 70)
        {
            max++;
        }

        if (request.IsClosed)
        {
            max = Math.Max(min, max - 1);
        }

        max = Math.Clamp(max, min, MaxRaces);
        if (max <= min)
        {
            return min;
        }

        int extra = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.RaceShare, siteSeed, 0L, 11),
            0,
            max - min + 1);
        return Math.Clamp(min + extra, 1, MaxRaces);
    }

    private static int[] AllocateRaceShares(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        List<int> chosen,
        int[] weights,
        ulong root,
        ulong siteSeed)
    {
        int count = chosen.Count;
        var shares = new int[count];
        if (count == 1)
        {
            shares[0] = 1000;
            return shares;
        }

        int dominantBase = size switch
        {
            PopulationSizeClass.Large => 480,
            PopulationSizeClass.Medium => 620,
            _ => 860,
        };
        int dominantSpan = size switch
        {
            PopulationSizeClass.Large => 180,
            PopulationSizeClass.Medium => 160,
            _ => 110,
        };
        int dominant = dominantBase + PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.RaceShare, siteSeed, 0L, 0),
            0,
            dominantSpan);
        dominant -= request.Migration / 8;
        dominant = Math.Clamp(dominant, 520, size == PopulationSizeClass.Small ? 960 : 760);
        if (request.IsClosed)
        {
            dominant = Math.Max(dominant, size == PopulationSizeClass.Small ? 930 : 720);
        }

        shares[0] = dominant;
        int remaining = 1000 - dominant;
        var minorityWeights = new int[count - 1];
        int totalWeight = 0;
        for (int i = 1; i < count; i++)
        {
            int weight = 20 + (weights[chosen[i]] / 4)
                + PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.RaceShare, siteSeed, i, 1),
                    0,
                    40);
            minorityWeights[i - 1] = weight;
            totalWeight += weight;
        }

        int[] allocated = AllocateInts(remaining, minorityWeights, Math.Min(24, remaining / Math.Max(1, count - 1)));
        for (int i = 1; i < count; i++)
        {
            shares[i] = allocated[i - 1];
        }

        if (shares[0] < 1)
        {
            shares[0] = 1;
        }

        NormalizeToSum(shares, 1000, count >= 1 ? 1 : 0);
        return shares;
    }

    /// <summary>
    /// Распределяет <paramref name="total"/> целых единиц по весам (метод наибольших остатков,
    /// минимум <paramref name="minEach"/> на элемент).
    /// </summary>
    /// <param name="total">Сумма распределения.</param>
    /// <param name="weights">Веса элементов (отрицательные считаются нулевыми).</param>
    /// <param name="minEach">Минимум на элемент.</param>
    /// <returns>Массив долей, сумма которого равна <paramref name="total"/>, если это позволяет минимум.</returns>
    public static int[] AllocateIntegerShares(int total, int[] weights, int minEach)
    {
        return AllocateInts(total, weights, minEach);
    }

    private static int[] AllocateInts(int total, int[] weights, int minEach)
    {
        int count = weights.Length;
        var result = new int[count];
        if (count == 0)
        {
            return result;
        }

        if (total <= 0)
        {
            return result;
        }

        int safeMin = Math.Max(0, minEach);
        if (safeMin * count > total)
        {
            safeMin = total / count;
        }

        int used = 0;
        int weightSum = 0;
        for (int i = 0; i < count; i++)
        {
            result[i] = safeMin;
            used += safeMin;
            weightSum += Math.Max(0, weights[i]);
        }

        int left = total - used;
        if (left <= 0)
        {
            return result;
        }

        if (weightSum <= 0)
        {
            for (int i = 0; i < left; i++)
            {
                result[i % count]++;
            }

            return result;
        }

        int assigned = 0;
        for (int i = 0; i < count; i++)
        {
            int add = (left * Math.Max(0, weights[i])) / weightSum;
            result[i] += add;
            assigned += add;
        }

        int rest = left - assigned;
        int cursor = 0;
        while (rest > 0)
        {
            result[cursor % count]++;
            cursor++;
            rest--;
        }

        return result;
    }

    private static void NormalizeToSum(int[] values, int targetSum, int minEach)
    {
        if (values.Length == 0)
        {
            return;
        }

        int sum = 0;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] < minEach)
            {
                values[i] = minEach;
            }

            sum += values[i];
        }

        int diff = targetSum - sum;
        int cursor = 0;
        while (diff != 0)
        {
            int index = cursor % values.Length;
            if (diff > 0)
            {
                values[index]++;
                diff--;
            }
            else if (values[index] > minEach)
            {
                values[index]--;
                diff++;
            }
            else
            {
                int guard = 0;
                while (values[index] <= minEach && guard < values.Length)
                {
                    cursor++;
                    index = cursor % values.Length;
                    guard++;
                }

                if (guard >= values.Length)
                {
                    break;
                }
            }

            cursor++;
        }
    }

    private static PopulationPresence ResolveMinorityPresence(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        int sharePermille,
        ulong root,
        ulong siteSeed,
        int index)
    {
        int roll = PopulationSeeds.Permille(
            PopulationSeeds.For(root, PopulationSeedPurpose.RaceShare, siteSeed, index, 7));
        if (size == PopulationSizeClass.Small && request.Migration < 35)
        {
            return PopulationPresence.Minority;
        }

        if (request.SiteKind == PopulationSiteKind.Capital && sharePermille >= 80 && roll < 350)
        {
            return PopulationPresence.Embassy;
        }

        if (request.Migration >= 40 && sharePermille >= 70 && roll < 520)
        {
            return PopulationPresence.Diaspora;
        }

        if (request.Trade >= 60 && roll < 260)
        {
            return PopulationPresence.Trader;
        }

        if (request.ReligionId > 0 && roll < 120)
        {
            return PopulationPresence.Pilgrim;
        }

        return PopulationPresence.Minority;
    }

    private static PopulationRaceShare BuildRaceShare(
        ulong worldSeed,
        RaceArchetype archetype,
        int raceIndex,
        int sharePermille,
        bool dominant,
        PopulationPresence presence,
        int preferredDistrictId)
    {
        int safeRaceIndex = (int)archetype;
        RaceData race = RaceGenerator.GenerateRace(worldSeed, archetype, safeRaceIndex);
        PopulationRaceProfile profile = PopulationCatalog.Race(archetype);
        var personNames = new List<string>(PersonNamePoolSize);
        ulong npcRoot = NpcSeeds.Root(worldSeed);
        for (int i = 0; i < PersonNamePoolSize; i++)
        {
            ulong nameSeed = SeedHelper.Combine(
                worldSeed,
                SeedHelper.FromString("population-person"),
                (ulong)(uint)archetype,
                (ulong)(uint)i);
            string value = NpcNameGenerator.GenerateName(npcRoot, nameSeed, FactionId.FreeTradersGuild, SettlementKind.OrbitalStation);
            if (!string.IsNullOrWhiteSpace(value) && !personNames.Contains(value))
            {
                personNames.Add(value);
            }
        }

        if (personNames.Count == 0)
        {
            personNames.Add(NpcNameGenerator.GenerateRaceName(npcRoot, safeRaceIndex));
        }

        string languageName = profile.LanguageTemplate + " «" + race.Name + "»";
        string note = PopulationCatalog.PresenceReason(presence);
        return new PopulationRaceShare(
            archetype,
            safeRaceIndex,
            race.Name,
            profile.Label,
            sharePermille,
            dominant,
            presence,
            (int)archetype,
            LanguageSeedFor(worldSeed, archetype, safeRaceIndex),
            string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"xeno-{(int)archetype}-{safeRaceIndex}"),
            languageName,
            profile.CultureNote,
            preferredDistrictId,
            personNames.AsReadOnly(),
            note);
    }

    /// <summary>
    /// Вычисляет сид языка расы, совместимый с языковым модулем (<c>SeedFor</c>): тот же
    /// множитель <c>archetype * 131 + raceIndex</c> и тег <c>"language"</c>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="archetype">Архетип расы.</param>
    /// <param name="raceIndex">Индекс расы (для населения совпадает с индексом архетипа).</param>
    public static ulong LanguageSeedFor(ulong worldSeed, RaceArchetype archetype, int raceIndex)
    {
        int safeIndex = Math.Max(0, raceIndex);
        ulong raceSeed = SeedHelper.Combine(
            worldSeed,
            "race",
            (ulong)(((int)archetype * RaceSeedStride) + safeIndex));
        return SeedHelper.Combine(raceSeed, SeedHelper.FromString("language"));
    }

    private static IReadOnlyList<PopulationCultureShare> BuildCultures(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        ulong root,
        ulong siteSeed)
    {
        int primaryId = request.CultureId % 8;
        var ids = new List<int> { request.CultureId };
        int secondaryCount = size == PopulationSizeClass.Large ? 2 : size == PopulationSizeClass.Medium ? 1 : 0;
        for (int i = 0; i < secondaryCount; i++)
        {
            int candidate = request.CultureId + 1 + PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.CultureShare, siteSeed, i, 0),
                0,
                7);
            int guard = 0;
            while (ids.Contains(candidate) && guard < 8)
            {
                candidate++;
                guard++;
            }

            ids.Add(candidate);
        }

        int primaryShare = size switch
        {
            PopulationSizeClass.Large => 560,
            PopulationSizeClass.Medium => 700,
            _ => 940,
        };
        primaryShare += PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.CultureShare, siteSeed, 0L, 3),
            0,
            size == PopulationSizeClass.Small ? 60 : 140);
        if (ids.Count == 1)
        {
            primaryShare = 1000;
        }

        var shares = new int[ids.Count];
        shares[0] = primaryShare;
        int remaining = 1000 - primaryShare;
        var weights = new int[ids.Count - 1];
        for (int i = 1; i < ids.Count; i++)
        {
            weights[i - 1] = 10 + PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.CultureShare, siteSeed, i, 1),
                0,
                90);
        }

        int[] allocated = AllocateInts(remaining, weights, 40);
        for (int i = 1; i < ids.Count; i++)
        {
            shares[i] = allocated[i - 1];
        }

        NormalizeToSum(shares, 1000, 40);
        var result = new List<PopulationCultureShare>(ids.Count);
        for (int i = 0; i < ids.Count; i++)
        {
            result.Add(new PopulationCultureShare(
                ids[i],
                PopulationCatalog.CultureName(ids[i]),
                shares[i],
                i == 0,
                PopulationCatalog.CultureNote(ids[i])));
        }

        return result.AsReadOnly();
    }

    private static IReadOnlyList<PopulationFactionShare> BuildFactions(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        ulong root,
        ulong siteSeed)
    {
        var order = new List<FactionId> { request.FactionId };
        int others = size == PopulationSizeClass.Large ? 3 : size == PopulationSizeClass.Medium ? 2 : (request.Trade >= 45 ? 1 : 0);
        if (request.IsClosed)
        {
            others = Math.Max(0, others - 1);
        }

        var weights = new List<int>();
        for (int i = 0; i < 6; i++)
        {
            FactionId faction = (FactionId)i;
            int weight = 20 + FactionWeight(request, faction);
            weights.Add(Math.Max(4, weight));
        }

        for (int pick = 0; pick < others; pick++)
        {
            var pickWeights = new int[6];
            for (int i = 0; i < 6; i++)
            {
                FactionId faction = (FactionId)i;
                bool exists = false;
                for (int j = 0; j < order.Count; j++)
                {
                    if (order[j] == faction)
                    {
                        exists = true;
                        break;
                    }
                }

                pickWeights[i] = exists ? 0 : weights[i];
            }

            FactionId selected = (FactionId)PickWeighted(
                pickWeights,
                PopulationSeeds.For(root, PopulationSeedPurpose.FactionShare, siteSeed, pick, 0));
            order.Add(selected);
        }

        int rulingShare = size switch
        {
            PopulationSizeClass.Large => 560,
            PopulationSizeClass.Medium => 680,
            _ => 920,
        };
        rulingShare += PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.FactionShare, siteSeed, 0L, 5),
            0,
            size == PopulationSizeClass.Small ? 80 : 120);
        if (order.Count == 1)
        {
            rulingShare = 1000;
        }

        var shares = new int[order.Count];
        shares[0] = rulingShare;
        var extraWeights = new int[order.Count - 1];
        for (int i = 1; i < order.Count; i++)
        {
            extraWeights[i - 1] = Math.Max(5, weights[(int)order[i]]);
        }

        int[] allocated = AllocateInts(1000 - rulingShare, extraWeights, 30);
        for (int i = 1; i < order.Count; i++)
        {
            shares[i] = allocated[i - 1];
        }

        NormalizeToSum(shares, 1000, 30);
        var result = new List<PopulationFactionShare>(order.Count);
        for (int i = 0; i < order.Count; i++)
        {
            FactionId faction = order[i];
            PopulationPresence presence = i == 0 ? PopulationPresence.Local : PopulationPresence.Minority;
            result.Add(new PopulationFactionShare(
                faction,
                PopulationCatalog.FactionName(faction),
                shares[i],
                i == 0,
                presence,
                i == 0 ? "основная администрация и представительство" : "община/контора при основном представительстве"));
        }

        return result.AsReadOnly();
    }

    private static int FactionWeight(PopulationSiteRequest request, FactionId faction)
    {
        int weight = faction == request.FactionId ? 180 : 0;
        switch (faction)
        {
            case FactionId.OrderOfKeepers:
                weight += request.ReligionId % 6 == 2 || request.StationType == PopulationStationType.Research ? 45 : 10;
                break;
            case FactionId.VoidSyndicate:
                weight += request.Trade >= 50 || request.StationType == PopulationStationType.Frontier ? 45 : 12;
                break;
            case FactionId.EmpireOfDawn:
                weight += request.StationType == PopulationStationType.Military ? 65 : 14;
                break;
            case FactionId.GreatArchitectCult:
                weight += request.ReligionId % 6 == 1 || request.StationType == PopulationStationType.Religious ? 65 : 14;
                break;
            case FactionId.FreeTradersGuild:
                weight += request.Trade >= 40 || request.StationType == PopulationStationType.TradeHub ? 55 : 16;
                break;
            case FactionId.RustRaiders:
                weight += request.StationType == PopulationStationType.Frontier
                    || request.SiteKind is PopulationSiteKind.Outpost or PopulationSiteKind.Caravan && request.Wealth < 45
                    ? 42
                    : 6;
                break;
        }

        return weight;
    }

    private static IReadOnlyList<PopulationDistrict> BuildDistricts(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        int floorCount,
        int residentCount,
        List<PopulationRaceShare> races,
        ulong root,
        ulong siteSeed,
        string siteKey)
    {
        var kinds = new List<PopulationDistrictKind> { PopulationDistrictKind.Transit };
        if (request.SiteKind is PopulationSiteKind.Station or PopulationSiteKind.Outpost)
        {
            kinds.Add(PopulationDistrictKind.Docking);
        }

        kinds.Add(PopulationDistrictKind.Market);
        kinds.Add(PopulationDistrictKind.Residential);

        bool hasTemple = request.ReligionId > 0
            || request.StationType == PopulationStationType.Religious
            || size != PopulationSizeClass.Small;
        bool hasTrade = request.StationType == PopulationStationType.TradeHub
            || request.Trade >= 55
            || request.FactionId == FactionId.FreeTradersGuild
            || request.SiteKind == PopulationSiteKind.Capital;
        bool hasIndustrial = request.StationType is PopulationStationType.Mining or PopulationStationType.Industrial
            || request.SiteKind is PopulationSiteKind.Outpost
            || (request.SiteKind is PopulationSiteKind.Station or PopulationSiteKind.City && size != PopulationSizeClass.Small);
        bool hasHarbor = races.Count > 1 && (request.Migration >= 35 || races.Count > 2 || size == PopulationSizeClass.Large);
        bool hasEmbassy = (request.SiteKind == PopulationSiteKind.Capital || size == PopulationSizeClass.Large)
            && request.Migration >= 35
            && !request.IsClosed;

        if (hasTrade)
        {
            kinds.Add(PopulationDistrictKind.TradeQuarter);
        }

        if (hasIndustrial)
        {
            kinds.Add(PopulationDistrictKind.Industrial);
        }

        if (hasTemple)
        {
            kinds.Add(PopulationDistrictKind.Temple);
        }

        if (hasHarbor)
        {
            kinds.Add(PopulationDistrictKind.HarborQuarters);
        }

        if (hasEmbassy)
        {
            kinds.Add(PopulationDistrictKind.Embassy);
        }

        // Стабильный порядок внутри места: без дублей, с учётом ёмкости по размеру.
        var ordered = new List<PopulationDistrictKind>(kinds.Count);
        for (int kind = 0; kind < 9; kind++)
        {
            PopulationDistrictKind candidate = (PopulationDistrictKind)kind;
            for (int i = 0; i < kinds.Count; i++)
            {
                if (kinds[i] == candidate && !ordered.Contains(candidate))
                {
                    ordered.Add(candidate);
                    break;
                }
            }
        }

        int maxDistricts = size switch
        {
            PopulationSizeClass.Large => 9,
            PopulationSizeClass.Medium => 6,
            _ => 4,
        };
        if (ordered.Count < 3)
        {
            if (!ordered.Contains(PopulationDistrictKind.Market))
            {
                ordered.Add(PopulationDistrictKind.Market);
            }

            if (!ordered.Contains(PopulationDistrictKind.Residential))
            {
                ordered.Add(PopulationDistrictKind.Residential);
            }
        }

        if (ordered.Count > maxDistricts)
        {
            ordered.RemoveRange(maxDistricts, ordered.Count - maxDistricts);
        }

        var weights = new int[ordered.Count];
        for (int i = 0; i < ordered.Count; i++)
        {
            PopulationDistrictTemplate template = PopulationCatalog.DistrictTemplate(ordered[i]);
            int weight = template.BaseShare;
            if (ordered[i] == PopulationDistrictKind.Market && request.Trade >= 60)
            {
                weight += 40;
            }

            if (ordered[i] == PopulationDistrictKind.Temple && (request.ReligionId > 0 || request.StationType == PopulationStationType.Religious))
            {
                weight += 30;
            }

            if (ordered[i] == PopulationDistrictKind.HarborQuarters && request.Migration >= 55)
            {
                weight += 30;
            }

            if (ordered[i] == PopulationDistrictKind.Embassy && request.SiteKind == PopulationSiteKind.Capital)
            {
                weight += 20;
            }

            weight += PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.District, siteSeed, i, 0),
                -10,
                21);
            weights[i] = Math.Max(20, weight);
        }

        int[] shares = AllocateInts(1000, weights, 20);
        NormalizeToSum(shares, 1000, 20);
        int[] districtSlots = AllocateInts(residentCount, shares, 1);
        var districts = new List<PopulationDistrict>(ordered.Count);
        int slotCursor = 0;
        int racialCount = races.Count;
        for (int i = 0; i < ordered.Count; i++)
        {
            PopulationDistrictTemplate template = PopulationCatalog.DistrictTemplate(ordered[i]);
            int racePick = PickDistrictRace(ordered[i], i, races, root, siteSeed, racialCount);
            PopulationRaceShare race = races[racePick];
            int floor = i < floorCount ? i : i % floorCount;
            string key = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{siteKey}:d{i}");
            districts.Add(new PopulationDistrict(
                i,
                key,
                siteKey,
                ordered[i],
                template.Name,
                template.Description,
                shares[i],
                race.Archetype,
                race.RaceName,
                floor,
                template.IsEnclave,
                slotCursor,
                districtSlots[i]));
            slotCursor += districtSlots[i];
        }

        return districts.AsReadOnly();
    }

    private static int PickDistrictRace(
        PopulationDistrictKind kind,
        int districtIndex,
        List<PopulationRaceShare> races,
        ulong root,
        ulong siteSeed,
        int racialCount)
    {
        if (districtIndex == 0)
        {
            return 0;
        }

        if (kind == PopulationDistrictKind.HarborQuarters && racialCount > 1)
        {
            return 1 + PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.District, siteSeed, districtIndex, 4),
                0,
                racialCount - 1);
        }

        if (kind == PopulationDistrictKind.Embassy && racialCount > 1)
        {
            return 1 + PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.District, siteSeed, districtIndex, 5),
                0,
                racialCount - 1);
        }

        // Ищем расу, у которой этот тип квартала — предпочитаемый.
        int offset = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.District, siteSeed, districtIndex, 3),
            0,
            racialCount);
        for (int i = 0; i < racialCount; i++)
        {
            int idx = (offset + i) % racialCount;
            PopulationRaceProfile profile = PopulationCatalog.Race(races[idx].Archetype);
            if (profile.PreferredDistrict == kind)
            {
                return idx;
            }
        }

        return 0;
    }

    private static void AttachRaceDistricts(List<PopulationRaceShare> races, IReadOnlyList<PopulationDistrict> districts)
    {
        var replacements = new List<PopulationRaceShare>(races.Count);
        for (int i = 0; i < races.Count; i++)
        {
            PopulationRaceShare race = races[i];
            int preferred = -1;
            for (int d = 0; d < districts.Count; d++)
            {
                PopulationDistrict district = districts[d];
                if (district.DominantRace == race.Archetype && (i == 0 || district.IsEnclave || district.Id > 0))
                {
                    preferred = district.Id;
                    break;
                }
            }

            if (preferred < 0)
            {
                for (int d = 0; d < districts.Count; d++)
                {
                    if (districts[d].DominantRace == race.Archetype)
                    {
                        preferred = districts[d].Id;
                        break;
                    }
                }
            }

            if (preferred == race.PreferredDistrictId)
            {
                replacements.Add(race);
                continue;
            }

            replacements.Add(new PopulationRaceShare(
                race.Archetype,
                race.RaceIndex,
                race.RaceName,
                race.Label,
                race.SharePermille,
                race.IsDominant,
                race.Presence,
                race.LanguageId,
                race.LanguageSeed,
                race.LanguageTag,
                race.LanguageName,
                race.CultureNote,
                preferred,
                race.PersonNames,
                race.Note));
        }

        races.Clear();
        races.AddRange(replacements);
    }

    private static IReadOnlyList<PopulationEnclave> BuildEnclaves(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        List<PopulationRaceShare> races,
        IReadOnlyList<PopulationDistrict> districts,
        ulong root,
        ulong siteSeed,
        string siteKey)
    {
        var result = new List<PopulationEnclave>();
        int harborDistrict = FindDistrict(districts, PopulationDistrictKind.HarborQuarters);
        int embassyDistrict = FindDistrict(districts, PopulationDistrictKind.Embassy);
        int templeDistrict = FindDistrict(districts, PopulationDistrictKind.Temple);
        int marketDistrict = FindDistrict(districts, PopulationDistrictKind.Market);
        int tradeDistrict = FindDistrict(districts, PopulationDistrictKind.TradeQuarter);

        if (harborDistrict >= 0)
        {
            for (int i = 1; i < races.Count; i++)
            {
                PopulationRaceShare race = races[i];
                if (race.Presence == PopulationPresence.Diaspora || race.Presence == PopulationPresence.Minority || race.Presence == PopulationPresence.Trader)
                {
                    AddEnclave(
                        result,
                        siteKey,
                        PopulationEnclaveKind.DiasporaQuarter,
                        race,
                        harborDistrict,
                        districts,
                        root,
                        siteSeed,
                        i);
                    if (result.Count >= 3)
                    {
                        break;
                    }
                }
            }
        }

        if (embassyDistrict >= 0 && races.Count > 1)
        {
            PopulationRaceShare race = races[1 + PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.Enclave, siteSeed, 1, 0),
                0,
                races.Count - 1)];
            AddEnclave(result, siteKey, PopulationEnclaveKind.Embassy, race, embassyDistrict, districts, root, siteSeed, 20);
        }

        if (templeDistrict >= 0)
        {
            int raceIndex = races.Count > 1 && (request.ReligionId > 0)
                ? 1 + PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.Enclave, siteSeed, 2, 0),
                    0,
                    races.Count - 1)
                : 0;
            AddEnclave(result, siteKey, PopulationEnclaveKind.Temple, races[raceIndex], templeDistrict, districts, root, siteSeed, 2);
        }

        if (marketDistrict >= 0)
        {
            int raceIndex = races.Count > 1
                ? 1 + PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.Enclave, siteSeed, 3, 0),
                    0,
                    races.Count - 1)
                : 0;
            AddEnclave(result, siteKey, PopulationEnclaveKind.Market, races[raceIndex], marketDistrict, districts, root, siteSeed, 3);
        }

        if (tradeDistrict >= 0 && (request.Trade >= 40 || size != PopulationSizeClass.Small))
        {
            int raceIndex = races.Count > 1
                ? 1 + PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.Enclave, siteSeed, 4, 0),
                    0,
                    races.Count - 1)
                : 0;
            AddEnclave(result, siteKey, PopulationEnclaveKind.TradeQuarter, races[raceIndex], tradeDistrict, districts, root, siteSeed, 4);
        }

        return result.AsReadOnly();
    }

    private static void AddEnclave(
        List<PopulationEnclave> result,
        string siteKey,
        PopulationEnclaveKind kind,
        PopulationRaceShare race,
        int districtId,
        IReadOnlyList<PopulationDistrict> districts,
        ulong root,
        ulong siteSeed,
        int salt)
    {
        string key = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{siteKey}:e{result.Count}");
        string districtKey = districtId >= 0 && districtId < districts.Count ? districts[districtId].Key : siteKey;
        int influence = 30 + PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.Enclave, siteSeed, salt, 1),
            0,
            51);
        string name = PopulationCatalog.EnclaveLabel(kind) + " «" + race.RaceName + "»";
        string description = kind switch
        {
            PopulationEnclaveKind.DiasporaQuarter => "Квартал общины: вывески на родном языке, общие трапезы и приём новых соседей.",
            PopulationEnclaveKind.Embassy => "Небольшое представительство: переговорщики, печати и вежливые споры о пошлинах.",
            PopulationEnclaveKind.Temple => "Храм общины: свечи, календарь обрядов и тихие часы по расписанию.",
            PopulationEnclaveKind.Market => "Рынок общины: специи, ремёсла и новости, которые приносят караваны.",
            _ => "Торговая контора общины: склады, накладные и посредники для дальних рейсов.",
        };
        result.Add(new PopulationEnclave(
            key,
            kind,
            race.Archetype,
            race.RaceName,
            districtId,
            districtKey,
            name,
            description,
            influence));
    }

    private static int FindDistrict(IReadOnlyList<PopulationDistrict> districts, PopulationDistrictKind kind)
    {
        for (int i = 0; i < districts.Count; i++)
        {
            if (districts[i].Kind == kind)
            {
                return districts[i].Id;
            }
        }

        return -1;
    }

    private static IReadOnlyList<PopulationVisitorGroup> BuildVisitors(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        List<PopulationRaceShare> races,
        ulong root,
        ulong siteSeed)
    {
        var result = new List<PopulationVisitorGroup>();
        int scale = size switch
        {
            PopulationSizeClass.Large => 3,
            PopulationSizeClass.Medium => 2,
            _ => 1,
        };

        bool pilgrim = request.ReligionId > 0
            || request.StationType == PopulationStationType.Religious
            || request.SiteKind == PopulationSiteKind.Capital
            || PopulationSeeds.Permille(PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, 0L, 0)) < 180;
        if (pilgrim)
        {
            PopulationRaceShare race = PickRace(races, root, siteSeed, 0);
            result.Add(new PopulationVisitorGroup(
                PopulationPresence.Pilgrim,
                race.Archetype,
                race.RaceName,
                1 + scale + PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, 0L, 2),
                    0,
                    4),
                "Паломники с дорожными свечами и списками имён.",
                "Идут к храму и тихому углу по календарю общины."));
        }

        bool traders = request.Trade >= 40
            || request.StationType == PopulationStationType.TradeHub
            || request.SiteKind == PopulationSiteKind.Caravan
            || PopulationSeeds.Permille(PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, 1L, 0)) < 260;
        if (traders)
        {
            PopulationRaceShare race = PickRace(races, root, siteSeed, 11);
            result.Add(new PopulationVisitorGroup(
                PopulationPresence.Trader,
                race.Archetype,
                race.RaceName,
                1 + scale + PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, 1L, 2),
                    0,
                    5),
                "Караванщики и посредники с опечатанными ящиками.",
                "Торговый обмен, закупка припасов и свежие новости из соседних узлов."));
        }

        bool seasonal = request.SiteKind is PopulationSiteKind.Settlement or PopulationSiteKind.City
            && request.Migration >= 30;
        seasonal = seasonal || (request.SiteKind == PopulationSiteKind.Settlement && request.Biome is PlanetType.Desert or PlanetType.Jungle or PlanetType.Oceanic);
        if (seasonal)
        {
            PopulationRaceShare race = PickRace(races, root, siteSeed, 22);
            result.Add(new PopulationVisitorGroup(
                PopulationPresence.Seasonal,
                race.Archetype,
                race.RaceName,
                2 + scale + PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, 2L, 2),
                    0,
                    8),
                "Сезонные работники и их семьи на время контракта.",
                "Сезонные смены на доках, фермах или шахтах."));
        }

        int rareChance = size switch
        {
            PopulationSizeClass.Large => 320,
            PopulationSizeClass.Medium => 180,
            _ => 90,
        };
        if (PopulationSeeds.Permille(PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, 3L, 0)) < rareChance)
        {
            PopulationRaceShare race = PickRace(races, root, siteSeed, 33);
            result.Add(new PopulationVisitorGroup(
                PopulationPresence.Rare,
                race.Archetype,
                race.RaceName,
                1,
                "Редкий визитёр с необычным багажом и старыми картами.",
                "Особое поручение или редкий обмен; держится в стороне от толпы."));
        }

        bool hostile = request.FactionId == FactionId.RustRaiders
            || request.StationType == PopulationStationType.Frontier
            || (request.SiteKind is PopulationSiteKind.Outpost or PopulationSiteKind.Caravan && request.Wealth < 45)
            || PopulationSeeds.Permille(PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, 4L, 0)) < 80;
        if (hostile && !request.IsClosed)
        {
            PopulationRaceShare race = PickRace(races, root, siteSeed, 44);
            result.Add(new PopulationVisitorGroup(
                PopulationPresence.Hostile,
                race.Archetype,
                race.RaceName,
                2 + scale + PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, 4L, 2),
                    0,
                    4),
                "Группа контрабандистов или рейдеров вне закона.",
                "Политический конфликт или криминальная схема; не связана с расой как таковой."));
        }

        return result.AsReadOnly();
    }

    private static PopulationRaceShare PickRace(List<PopulationRaceShare> races, ulong root, ulong siteSeed, int salt)
    {
        int weights = 0;
        int[] raceWeights = new int[races.Count];
        for (int i = 0; i < races.Count; i++)
        {
            int weight = Math.Max(1, races[i].SharePermille);
            raceWeights[i] = weight;
            weights += weight;
        }

        if (weights <= 0)
        {
            return races[0];
        }

        int pick = PickWeighted(
            raceWeights,
            PopulationSeeds.For(root, PopulationSeedPurpose.VisitorGroup, siteSeed, salt, 3));
        return races[Math.Clamp(pick, 0, races.Count - 1)];
    }

    private static IReadOnlyList<PopulationTension> BuildTensions(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        IReadOnlyList<PopulationDistrict> districts,
        ulong root,
        ulong siteSeed)
    {
        int count = size switch
        {
            PopulationSizeClass.Large => 3,
            PopulationSizeClass.Medium => 2,
            _ => 1,
        };
        var result = new List<PopulationTension>(count);
        var used = new List<int>();
        for (int i = 0; i < count; i++)
        {
            int topic = PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.Tension, siteSeed, i, 0),
                0,
                8);
            int guard = 0;
            while (used.Contains(topic) && guard < 8)
            {
                topic = (topic + 1) % 8;
                guard++;
            }

            used.Add(topic);
            PopulationDistrict district = districts[i % districts.Count];
            string text = PopulationCatalog.FormatTension(topic, district.Name);
            int severity = 20 + PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.Tension, siteSeed, i, 1),
                0,
                61);
            result.Add(new PopulationTension(
                PopulationCatalog.TensionTopic(topic),
                text,
                PopulationCatalog.TensionCategory(topic),
                severity));
        }

        return result.AsReadOnly();
    }

    private static IReadOnlyList<PopulationNotableKind> BuildNotables(
        PopulationSiteRequest request,
        PopulationSizeClass size,
        IReadOnlyList<PopulationDistrict> districts,
        IReadOnlyList<PopulationVisitorGroup> visitors)
    {
        var kinds = new List<PopulationNotableKind>();
        bool hasEmbassy = FindDistrict(districts, PopulationDistrictKind.Embassy) >= 0;
        bool hasTemple = FindDistrict(districts, PopulationDistrictKind.Temple) >= 0;
        bool hasRare = false;
        for (int i = 0; i < visitors.Count; i++)
        {
            if (visitors[i].Presence == PopulationPresence.Rare)
            {
                hasRare = true;
            }
        }

        if (hasEmbassy || request.SiteKind == PopulationSiteKind.Capital)
        {
            kinds.Add(PopulationNotableKind.Ambassador);
        }

        if (hasTemple || request.ReligionId > 0 || request.StationType == PopulationStationType.Religious)
        {
            kinds.Add(PopulationNotableKind.HighPriest);
        }

        if (hasRare)
        {
            kinds.Add(PopulationNotableKind.RareVisitor);
        }

        if (request.Trade >= 40 || request.FactionId is FactionId.VoidSyndicate or FactionId.RustRaiders
            || request.StationType == PopulationStationType.Frontier)
        {
            kinds.Add(PopulationNotableKind.Smuggler);
        }

        if (request.StationType == PopulationStationType.Military || request.FactionId == FactionId.EmpireOfDawn)
        {
            kinds.Add(PopulationNotableKind.Veteran);
        }

        if (request.StationType == PopulationStationType.Research || request.TechLevel >= 7 || request.CultureId % 8 == 6)
        {
            kinds.Add(PopulationNotableKind.Scholar);
        }

        if (request.StationType == PopulationStationType.Resort || request.Trade >= 60 || request.SiteKind == PopulationSiteKind.Capital)
        {
            kinds.Add(PopulationNotableKind.Performer);
        }

        if (kinds.Count == 0)
        {
            kinds.Add(PopulationNotableKind.Veteran);
            kinds.Add(PopulationNotableKind.Scholar);
        }

        return kinds.AsReadOnly();
    }

    /// <summary>Взвешенный выбор индекса по хешу (отрицательные/нулевые веса игнорируются).</summary>
    /// <param name="weights">Веса вариантов.</param>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <returns>Выбранный индекс; 0, если все веса нулевые.</returns>
    public static int PickWeighted(IReadOnlyList<int> weights, ulong hash)
    {
        ArgumentNullException.ThrowIfNull(weights);
        int total = 0;
        for (int i = 0; i < weights.Count; i++)
        {
            if (weights[i] > 0)
            {
                total += weights[i];
            }
        }

        if (total <= 0)
        {
            return 0;
        }

        int roll = PopulationSeeds.Range(hash, 0, total);
        for (int i = 0; i < weights.Count; i++)
        {
            int weight = weights[i];
            if (weight <= 0)
            {
                continue;
            }

            if (roll < weight)
            {
                return i;
            }

            roll -= weight;
        }

        return 0;
    }

    private static string Limit(string? value, int maxLength)
    {
        string text = (value ?? string.Empty).Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
