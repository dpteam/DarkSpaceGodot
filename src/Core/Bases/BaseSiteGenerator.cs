using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Bases;

/// <summary>
/// Детерминированный генератор площадок под базы.
/// </summary>
/// <remarks>
/// Результат зависит только от аргументов (<c>worldSeed</c>, индексы галактики/системы/тела, <c>anchor</c>
/// и тип планеты для планетарных площадок). Внутренние подсиды — производные через <see cref="SeedHelper"/>
/// с тегами <c>base-site</c>, <c>base-variant</c>, <c>base-layout</c>, <c>base-restrictions</c>,
/// <c>base-orbit</c>, <c>base-veins</c>, <c>base-hazards</c>; базовые 17 товаров, golden и снимок не
/// затрагиваются. Системный ГПСЧ и системное время не используются.
/// </remarks>
public static class BaseSiteGenerator
{
    /// <summary>Тег производного сида площадки.</summary>
    public const string SiteSeedTag = "base-site";

    /// <summary>Максимальное число слотов на участке (большой участок 3×3).</summary>
    public const int MaxSiteSlots = 9;

    /// <summary>Секунд в юлианском году (используется для периода Кеплера).</summary>
    public const double SecondsPerJulianYear = 31558149.76;

    /// <summary>Русская причина запрета строительства на газовом гиганте.</summary>
    public const string GasGiantRestrictionReason =
        "Газовые гиганты не подходят для баз: строить не на чем, а атмосфера сжимает всё до состояния сожаления.";

    /// <summary>Русская причина запрета строительства на звезде.</summary>
    public const string StarRestrictionReason =
        "Звёзды не подходят для баз: слишком жарко даже для отчётности.";

    private static readonly BaseResourceVeinEntry[] AsteroidVeinTable =
    {
        new(ItemDefs.IronOreId, 25, 55, 95, false, ToolTier.MkI),
        new(ItemDefs.NickelId, 20, 45, 85, false, ToolTier.MkI),
        new(ItemDefs.CopperId, 18, 45, 85, false, ToolTier.MkI),
        new(ItemDefs.QuartzId, 15, 40, 80, false, ToolTier.MkI),
        new(ItemDefs.IceId, 10, 40, 70, false, ToolTier.MkI),
        new(ItemDefs.RareEarthMetalsId, 7, 30, 60, true, ToolTier.MkIII),
        new(ItemDefs.CrystalsId, 5, 30, 55, true, ToolTier.MkII),
    };

    /// <summary>
    /// Генерирует космическую площадку (орбита, астероид или точка Лагранжа) — тип выбирается
    /// детерминированно из производного сида.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики (≥ 0).</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <param name="bodyIndex">Индекс тела/якоря (≥ 0).</param>
    /// <param name="anchor">Дополнительный якорь площадки у тела.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если любой индекс отрицателен.</exception>
    public static BaseSite GenerateOrbital(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        ulong anchor = 0)
    {
        ValidateIndices(galaxyIndex, systemIndex, bodyIndex, nameof(bodyIndex));

        ulong siteSeed = DeriveSiteSeed(worldSeed, galaxyIndex, systemIndex, bodyIndex, anchor);
        var variant = new DeterministicRandom(SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-variant")));
        int roll = variant.NextInt(100);
        BaseSiteKind kind;
        if (roll < 45)
        {
            kind = BaseSiteKind.Orbital;
        }
        else if (roll < 80)
        {
            kind = BaseSiteKind.Asteroid;
        }
        else
        {
            kind = BaseSiteKind.Lagrange;
        }

        return BuildSite(worldSeed, galaxyIndex, systemIndex, bodyIndex, anchor, siteSeed, kind, null, true, string.Empty);
    }

    /// <summary>
    /// Генерирует планетарную площадку. Для <see cref="PlanetType.GasGiant"/> возвращает площадку
    /// с <see cref="BaseSite.CanBuild"/> = <see langword="false"/> и русской причиной запрета.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики (≥ 0).</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <param name="bodyIndex">Индекс планеты (≥ 0).</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="anchor">Дополнительный якорь площадки на планете.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен или тип планеты неизвестен.</exception>
    public static BaseSite GeneratePlanetary(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        PlanetType planetType,
        ulong anchor = 0)
    {
        ValidateIndices(galaxyIndex, systemIndex, bodyIndex, nameof(bodyIndex));
        if (!Enum.IsDefined(typeof(PlanetType), planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Неизвестный тип планеты.");
        }

        ulong siteSeed = DeriveSiteSeed(worldSeed, galaxyIndex, systemIndex, bodyIndex, anchor);
        bool canBuild = planetType != PlanetType.GasGiant;
        string reason = canBuild ? string.Empty : GasGiantRestrictionReason;
        return BuildSite(
            worldSeed,
            galaxyIndex,
            systemIndex,
            bodyIndex,
            anchor,
            siteSeed,
            BaseSiteKind.Planetary,
            planetType,
            canBuild,
            reason);
    }

    /// <summary>
    /// Генерирует площадку-звезду: строительство на ней запрещено.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики (≥ 0).</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <param name="starIndex">Индекс звезды в системе (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если любой индекс отрицателен.</exception>
    public static BaseSite GenerateStar(ulong worldSeed, int galaxyIndex, int systemIndex, int starIndex)
    {
        ValidateIndices(galaxyIndex, systemIndex, starIndex, nameof(starIndex));

        ulong siteSeed = DeriveSiteSeed(worldSeed, galaxyIndex, systemIndex, starIndex, 0);
        ulong siteKey = SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-key"));
        double semiMajor = 0.05;
        var orbit = new BaseSiteOrbit(
            BaseOrbitMode.Kepler,
            semiMajor,
            0.0,
            0.0,
            0.0,
            0.0,
            0.0,
            Round0(KeplerPeriodSeconds(semiMajor)),
            0.0,
            0.0,
            "star");

        return new BaseSite
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = starIndex,
            Anchor = 0,
            SiteSeed = siteSeed,
            SiteKey = siteKey,
            Kind = BaseSiteKind.Star,
            Size = BaseSiteSize.Small,
            SiteClass = BaseSiteClass.Outpost,
            Slots = Array.Empty<BaseSlot>(),
            ResourceVeins = Array.Empty<BaseResourceVein>(),
            Hazards = Array.Empty<BaseHazard>(),
            Restrictions = new BaseSiteRestrictions(0, 0, 0, 0),
            Orbit = orbit,
            PlanetType = null,
            CanBuild = false,
            RestrictionReason = StarRestrictionReason,
        };
    }

    /// <summary>
    /// Универсальная точка входа: планетарная площадка при заданном <paramref name="planetType"/>,
    /// иначе космическая.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики (≥ 0).</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <param name="bodyIndex">Индекс тела (≥ 0).</param>
    /// <param name="anchor">Дополнительный якорь.</param>
    /// <param name="planetType">Тип планеты или <see langword="null"/> для космической площадки.</param>
    public static BaseSite Generate(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        ulong anchor = 0,
        PlanetType? planetType = null)
        => planetType.HasValue
            ? GeneratePlanetary(worldSeed, galaxyIndex, systemIndex, bodyIndex, planetType.Value, anchor)
            : GenerateOrbital(worldSeed, galaxyIndex, systemIndex, bodyIndex, anchor);

    /// <summary>Выводит детерминированный сид площадки из её параметров.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <param name="anchor">Дополнительный якорь.</param>
    public static ulong DeriveSiteSeed(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        ulong anchor)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(SiteSeedTag),
            unchecked((ulong)(uint)galaxyIndex),
            unchecked((ulong)(uint)systemIndex),
            unchecked((ulong)(uint)bodyIndex),
            anchor);

    /// <summary>Период кеплеровой орбиты в секундах для большой полуоси в а.е. (третий закон Кеплера).</summary>
    /// <param name="semiMajorAxisAu">Большая полуось, а.е. (больше 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если полуось не положительна или не конечна.</exception>
    public static double KeplerPeriodSeconds(double semiMajorAxisAu)
    {
        if (!double.IsFinite(semiMajorAxisAu) || semiMajorAxisAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(semiMajorAxisAu), semiMajorAxisAu, "Полуось должна быть положительной.");
        }

        return SecondsPerJulianYear * semiMajorAxisAu * Math.Sqrt(semiMajorAxisAu);
    }

    /// <summary>Возвращает число слотов для размера участка.</summary>
    /// <param name="size">Размер участка.</param>
    public static int GetSlotCount(BaseSiteSize size) => size switch
    {
        BaseSiteSize.Small => 4,
        BaseSiteSize.Medium => 6,
        BaseSiteSize.Large => 9,
        _ => 0,
    };

    private static BaseSite BuildSite(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        ulong anchor,
        ulong siteSeed,
        BaseSiteKind kind,
        PlanetType? planetType,
        bool canBuild,
        string restrictionReason)
    {
        ulong siteKey = SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-key"));
        BaseSiteSize size = RollSize(siteSeed);
        BaseSiteClass siteClass = size switch
        {
            BaseSiteSize.Small => BaseSiteClass.Outpost,
            BaseSiteSize.Medium => BaseSiteClass.Station,
            _ => BaseSiteClass.Fortress,
        };

        BaseSlot[] slots = BuildSlots(size);
        BaseSiteRestrictions restrictions = BuildRestrictions(siteSeed, kind);
        BaseSiteOrbit orbit = BuildOrbit(siteSeed, kind, bodyIndex, anchor);
        BaseResourceVein[] veins = BuildVeins(siteSeed, kind, planetType);
        BaseHazard[] hazards = BuildHazards(siteSeed, kind, planetType);

        return new BaseSite
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = bodyIndex,
            Anchor = anchor,
            SiteSeed = siteSeed,
            SiteKey = siteKey,
            Kind = kind,
            Size = size,
            SiteClass = siteClass,
            Slots = slots,
            ResourceVeins = veins,
            Hazards = hazards,
            Restrictions = restrictions,
            Orbit = orbit,
            PlanetType = planetType,
            CanBuild = canBuild,
            RestrictionReason = restrictionReason,
        };
    }

    private static BaseSiteSize RollSize(ulong siteSeed)
    {
        var random = new DeterministicRandom(SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-layout")));
        int roll = random.NextInt(100);
        if (roll < 45)
        {
            return BaseSiteSize.Small;
        }

        return roll < 85 ? BaseSiteSize.Medium : BaseSiteSize.Large;
    }

    private static BaseSlot[] BuildSlots(BaseSiteSize size)
    {
        int sections;
        int columns;
        switch (size)
        {
            case BaseSiteSize.Small:
                sections = 2;
                columns = 2;
                break;
            case BaseSiteSize.Medium:
                sections = 2;
                columns = 3;
                break;
            default:
                sections = 3;
                columns = 3;
                break;
        }

        var slots = new BaseSlot[sections * columns];
        int index = 0;
        for (int section = 0; section < sections; section++)
        {
            for (int column = 0; column < columns; column++)
            {
                slots[index] = new BaseSlot(
                    index,
                    section,
                    column,
                    column,
                    section,
                    section == 0 && column == 0);
                index++;
            }
        }

        return slots;
    }

    private static BaseSiteRestrictions BuildRestrictions(ulong siteSeed, BaseSiteKind kind)
    {
        var random = new DeterministicRandom(SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-restrictions")));
        int buildSpeed = random.NextInt(80, 121);
        int powerEfficiency = random.NextInt(80, 111);
        int defenseBonus = random.NextInt(0, 21);
        switch (kind)
        {
            case BaseSiteKind.Asteroid:
                buildSpeed -= 10;
                defenseBonus += 5;
                break;
            case BaseSiteKind.Lagrange:
                buildSpeed += 5;
                powerEfficiency += 5;
                break;
            case BaseSiteKind.Planetary:
                buildSpeed -= 5;
                break;
        }

        buildSpeed = Math.Clamp(buildSpeed, 50, 150);
        powerEfficiency = Math.Clamp(powerEfficiency, 50, 150);
        defenseBonus = Math.Clamp(defenseBonus, 0, 50);
        int slotCount = GetSlotCount(RollSize(siteSeed));
        return new BaseSiteRestrictions(buildSpeed, powerEfficiency, defenseBonus, slotCount);
    }

    private static BaseSiteOrbit BuildOrbit(ulong siteSeed, BaseSiteKind kind, int bodyIndex, ulong anchor)
    {
        var random = new DeterministicRandom(SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-orbit")));
        switch (kind)
        {
            case BaseSiteKind.Lagrange:
            {
                double semiMajor = Round2(0.5 + (random.NextDouble() * 10.0));
                int point = random.NextInt(1, 6);
                string tag = string.Create(CultureInfo.InvariantCulture, $"L{point}");
                return new BaseSiteOrbit(
                    BaseOrbitMode.LagrangePoint,
                    semiMajor,
                    0.0,
                    0.0,
                    0.0,
                    0.0,
                    0.0,
                    Round0(KeplerPeriodSeconds(semiMajor)),
                    0.0,
                    0.0,
                    tag);
            }
            case BaseSiteKind.Asteroid:
            {
                double semiMajor = Round2(0.5 + (random.NextDouble() * 12.0));
                double inclination = Round2(random.NextDouble() * 12.0);
                double latitude = Round2((random.NextDouble() * 160.0) - 80.0);
                double longitude = Round2((random.NextDouble() * 360.0) - 180.0);
                string tag = string.Create(CultureInfo.InvariantCulture, $"asteroid-{bodyIndex}-{anchor}");
                return new BaseSiteOrbit(
                    BaseOrbitMode.AsteroidFixed,
                    semiMajor,
                    0.0,
                    inclination,
                    0.0,
                    0.0,
                    0.0,
                    Round0(KeplerPeriodSeconds(semiMajor)),
                    latitude,
                    longitude,
                    tag);
            }
            case BaseSiteKind.Planetary:
            {
                double latitude = Round2((random.NextDouble() * 140.0) - 70.0);
                double longitude = Round2((random.NextDouble() * 360.0) - 180.0);
                string tag = string.Create(CultureInfo.InvariantCulture, $"lat={latitude.ToString("0.00", CultureInfo.InvariantCulture)};lon={longitude.ToString("0.00", CultureInfo.InvariantCulture)}");
                return new BaseSiteOrbit(
                    BaseOrbitMode.PlanetarySurface,
                    0.0,
                    0.0,
                    0.0,
                    0.0,
                    0.0,
                    0.0,
                    0.0,
                    latitude,
                    longitude,
                    tag);
            }
            default:
            {
                double semiMajor = Round2(0.4 + (random.NextDouble() * 34.6));
                double eccentricity = Round2(random.NextDouble() * 0.35);
                double inclination = Round2(random.NextDouble() * 25.0);
                double ascendingNode = Round2(random.NextDouble() * 360.0);
                double periapsis = Round2(random.NextDouble() * 360.0);
                double meanAnomaly = Round2(random.NextDouble() * 360.0);
                string tag = string.Create(CultureInfo.InvariantCulture, $"orbit-{bodyIndex}-{anchor}");
                return new BaseSiteOrbit(
                    BaseOrbitMode.Kepler,
                    semiMajor,
                    eccentricity,
                    inclination,
                    ascendingNode,
                    periapsis,
                    meanAnomaly,
                    Round0(KeplerPeriodSeconds(semiMajor)),
                    0.0,
                    0.0,
                    tag);
            }
        }
    }

    private static BaseResourceVein[] BuildVeins(ulong siteSeed, BaseSiteKind kind, PlanetType? planetType)
    {
        if (!planetType.HasValue && kind == BaseSiteKind.Asteroid)
        {
            var random = new DeterministicRandom(SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-veins")));
            int count = Math.Min(AsteroidVeinTable.Length, random.NextInt(2, 5));
            var chosen = new bool[AsteroidVeinTable.Length];
            var veins = new BaseResourceVein[count];
            for (int i = 0; i < count; i++)
            {
                int totalWeight = 0;
                for (int j = 0; j < AsteroidVeinTable.Length; j++)
                {
                    if (!chosen[j])
                    {
                        totalWeight += AsteroidVeinTable[j].Weight;
                    }
                }

                int pick = random.NextInt(0, totalWeight);
                int accumulated = 0;
                int chosenIndex = -1;
                for (int j = 0; j < AsteroidVeinTable.Length; j++)
                {
                    if (chosen[j])
                    {
                        continue;
                    }

                    accumulated += AsteroidVeinTable[j].Weight;
                    if (pick < accumulated)
                    {
                        chosenIndex = j;
                        break;
                    }
                }

                chosen[chosenIndex] = true;
                BaseResourceVeinEntry entry = AsteroidVeinTable[chosenIndex];
                int richness = random.NextInt(entry.MinRichness, entry.MaxRichness + 1);
                veins[i] = new BaseResourceVein(entry.ItemId, richness, entry.IsRare, entry.MinTier);
            }

            return veins;
        }

        if (planetType.HasValue && kind == BaseSiteKind.Planetary && EnvironmentTable.IsLandable(planetType.Value))
        {
            IReadOnlyList<BiomeHarvestEntry> entries = BiomeResourceTable.GetEntries(planetType.Value);
            if (entries.Count == 0)
            {
                return Array.Empty<BaseResourceVein>();
            }

            var random = new DeterministicRandom(SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-veins")));
            int count = Math.Min(entries.Count, random.NextInt(2, 5));
            var chosen = new bool[entries.Count];
            var veins = new BaseResourceVein[count];
            for (int i = 0; i < count; i++)
            {
                int totalWeight = 0;
                for (int j = 0; j < entries.Count; j++)
                {
                    if (!chosen[j])
                    {
                        totalWeight += entries[j].Weight;
                    }
                }

                int pick = random.NextInt(0, totalWeight);
                int accumulated = 0;
                int chosenIndex = -1;
                for (int j = 0; j < entries.Count; j++)
                {
                    if (chosen[j])
                    {
                        continue;
                    }

                    accumulated += entries[j].Weight;
                    if (pick < accumulated)
                    {
                        chosenIndex = j;
                        break;
                    }
                }

                chosen[chosenIndex] = true;
                BiomeHarvestEntry entry = entries[chosenIndex];
                int richness = entry.IsRare
                    ? random.NextInt(30, 61)
                    : random.NextInt(45, 96);
                veins[i] = new BaseResourceVein(entry.ItemId, richness, entry.IsRare, entry.MinTier);
            }

            return veins;
        }

        return Array.Empty<BaseResourceVein>();
    }

    private static BaseHazard[] BuildHazards(ulong siteSeed, BaseSiteKind kind, PlanetType? planetType)
    {
        BaseHazardKind[] candidates = GetHazardCandidates(kind, planetType);
        if (candidates.Length == 0)
        {
            return Array.Empty<BaseHazard>();
        }

        var random = new DeterministicRandom(SeedHelper.Combine(siteSeed, SeedHelper.FromString("base-hazards")));
        int count = Math.Min(candidates.Length, random.NextInt(1, 3));
        var chosen = new bool[candidates.Length];
        var hazards = new BaseHazard[count];
        for (int i = 0; i < count; i++)
        {
            int totalWeight = 0;
            for (int j = 0; j < candidates.Length; j++)
            {
                if (!chosen[j])
                {
                    totalWeight += 1;
                }
            }

            int pick = random.NextInt(0, totalWeight);
            int accumulated = 0;
            int chosenIndex = -1;
            for (int j = 0; j < candidates.Length; j++)
            {
                if (chosen[j])
                {
                    continue;
                }

                accumulated += 1;
                if (pick < accumulated)
                {
                    chosenIndex = j;
                    break;
                }
            }

            chosen[chosenIndex] = true;
            int severity = random.NextInt(15, 66);
            hazards[i] = new BaseHazard(candidates[chosenIndex], severity);
        }

        return hazards;
    }

    private static BaseHazardKind[] GetHazardCandidates(BaseSiteKind kind, PlanetType? planetType)
    {
        if (kind == BaseSiteKind.Star)
        {
            return Array.Empty<BaseHazardKind>();
        }

        if (kind == BaseSiteKind.Orbital)
        {
            return new[]
            {
                BaseHazardKind.RadiationBelt,
                BaseHazardKind.DebrisField,
                BaseHazardKind.PirateRaid,
                BaseHazardKind.SolarStorm,
                BaseHazardKind.IonStorm,
            };
        }

        if (kind == BaseSiteKind.Asteroid)
        {
            return new[]
            {
                BaseHazardKind.MeteorShower,
                BaseHazardKind.DebrisField,
                BaseHazardKind.PirateRaid,
                BaseHazardKind.ExtremeCold,
            };
        }

        if (kind == BaseSiteKind.Lagrange)
        {
            return new[]
            {
                BaseHazardKind.SolarStorm,
                BaseHazardKind.IonStorm,
                BaseHazardKind.PirateRaid,
            };
        }

        if (!planetType.HasValue)
        {
            return Array.Empty<BaseHazardKind>();
        }

        return planetType.Value switch
        {
            PlanetType.Rocky => new[] { BaseHazardKind.MeteorShower, BaseHazardKind.ExtremeCold, BaseHazardKind.PirateRaid },
            PlanetType.Desert => new[] { BaseHazardKind.ExtremeHeat, BaseHazardKind.MeteorShower, BaseHazardKind.PirateRaid },
            PlanetType.Oceanic => new[] { BaseHazardKind.PirateRaid, BaseHazardKind.IonStorm },
            PlanetType.Jungle => new[] { BaseHazardKind.PirateRaid, BaseHazardKind.IonStorm },
            PlanetType.Ice => new[] { BaseHazardKind.ExtremeCold, BaseHazardKind.MeteorShower },
            PlanetType.Volcanic => new[] { BaseHazardKind.Quake, BaseHazardKind.ExtremeHeat, BaseHazardKind.MeteorShower },
            PlanetType.Toxic => new[] { BaseHazardKind.ToxicAtmosphere, BaseHazardKind.PirateRaid },
            PlanetType.Radioactive => new[] { BaseHazardKind.RadiationBelt, BaseHazardKind.PirateRaid },
            PlanetType.Exotic => new[] { BaseHazardKind.IonStorm, BaseHazardKind.RadiationBelt, BaseHazardKind.PirateRaid },
            _ => Array.Empty<BaseHazardKind>(),
        };
    }

    private static void ValidateIndices(int galaxyIndex, int systemIndex, int bodyIndex, string bodyParamName)
    {
        if (galaxyIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(galaxyIndex), galaxyIndex, "Индекс галактики не может быть отрицательным.");
        }

        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }

        if (bodyIndex < 0)
        {
            throw new ArgumentOutOfRangeException(bodyParamName, bodyIndex, "Индекс тела не может быть отрицательным.");
        }
    }

    private static double Round2(double value) => Math.Round(value, 2);

    private static double Round0(double value) => Math.Round(value, 0);

    private readonly record struct BaseResourceVeinEntry(
        int ItemId,
        int Weight,
        int MinRichness,
        int MaxRichness,
        bool IsRare,
        ToolTier MinTier);
}
