using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Biosphere;

/// <summary>
/// Детерминированный генератор гигантской фауны гиперземель: травоядные, хищники и падальщики,
/// стада/стаи, миграции, размеры, агрессия/опасность, добыча и влияние на биомы/поселения.
/// </summary>
/// <remarks>
/// Для не-гиперземли возвращается пустая популяция. Все параметры выводятся из
/// <c>(worldSeed, planetSeed, biome)</c> через <see cref="BiosphereSeeds"/> и <see cref="DeterministicRandom"/>;
/// размеры и опасность масштабируются правилами <see cref="HyperEarthRules"/>.
/// </remarks>
public static class GiantFaunaGenerator
{
    /// <summary>Максимум стад по умолчанию.</summary>
    public const int DefaultMaxHerds = 4;

    /// <summary>Радиус области размещения стад, м.</summary>
    public const double PlacementHalfExtentMeters = 120.0;

    private static readonly string[] HerdEpithets =
    {
        "Северное",
        "Тихое",
        "Красное",
        "Каменное",
        "Ветреное",
        "Соляное",
        "Закатное",
    };

    /// <summary>
    /// Генерирует популяцию гигантской фауны для планеты.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="profile">Массовый профиль планеты.</param>
    /// <param name="maxHerds">Максимум стад (1..8).</param>
    /// <returns>Популяция гигантской фауны (пустая для не-гиперземли).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static GiantFaunaPopulation Generate(
        ulong worldSeed,
        ulong planetSeed,
        PlanetMassProfile profile,
        int maxHerds = DefaultMaxHerds)
    {
        ArgumentNullException.ThrowIfNull(profile);
        HyperEarthRules rules = HyperEarthClassifier.RulesFor(profile);
        if (!profile.IsHyperEarth)
        {
            return new GiantFaunaPopulation
            {
                Profile = profile,
                Rules = rules,
                Herds = Array.Empty<GiantFaunaInstance>(),
            };
        }

        int limit = Math.Clamp(maxHerds, 1, 8);
        ulong root = BiosphereSeeds.Root(worldSeed);
        ulong key = BiosphereSeeds.PackPlanet(planetSeed, (int)profile.Biome);
        var rng = new DeterministicRandom(BiosphereSeeds.For(root, BiosphereDomain.GiantFauna, key, BiosphereSeeds.PurposeFaunaPlacement, 0));
        int herdCount = limit == 1 ? 1 : Math.Clamp(2 + rng.NextInt(3), 2, limit);

        var definitions = new List<GiantFaunaDefinition>(herdCount);
        if (herdCount >= 1)
        {
            definitions.Add(PickRoleSpecies(rng, GiantFaunaRole.Herbivore, profile.Biome));
        }

        if (herdCount >= 2)
        {
            definitions.Add(PickRoleSpecies(rng, GiantFaunaRole.Predator, profile.Biome));
        }

        IReadOnlyList<GiantFaunaDefinition> all = GiantFaunaCatalog.ForBiome(profile.Biome);
        while (definitions.Count < herdCount)
        {
            definitions.Add(PickAnySpecies(rng, all, definitions));
        }

        var centers = new List<(double X, double Z)>();
        var herds = new List<GiantFaunaInstance>(herdCount);
        for (int i = 0; i < definitions.Count; i++)
        {
            GiantFaunaDefinition definition = definitions[i];
            ulong herdSeed = BiosphereSeeds.For(root, BiosphereDomain.GiantFauna, key, BiosphereSeeds.PurposeFaunaInstance, i) ^ rng.NextUInt64();
            var herdRng = new DeterministicRandom(herdSeed);
            (double x, double z) = PlaceCenter(rng, centers);
            centers.Add((x, z));
            herds.Add(BuildHerd(definition, i, x, z, herdSeed, herdRng, rules, profile));
        }

        return new GiantFaunaPopulation
        {
            Profile = profile,
            Rules = rules,
            Herds = herds,
        };
    }

    private static GiantFaunaDefinition PickRoleSpecies(DeterministicRandom rng, GiantFaunaRole role, PlanetType biome)
    {
        IReadOnlyList<GiantFaunaDefinition> candidates = GiantFaunaCatalog.ForRoleAndBiome(role, biome);
        return PickWeighted(rng, candidates);
    }

    private static GiantFaunaDefinition PickAnySpecies(
        DeterministicRandom rng,
        IReadOnlyList<GiantFaunaDefinition> all,
        List<GiantFaunaDefinition> used)
    {
        var unused = new List<GiantFaunaDefinition>();
        for (int i = 0; i < all.Count; i++)
        {
            bool already = false;
            for (int u = 0; u < used.Count; u++)
            {
                if (used[u].Id == all[i].Id)
                {
                    already = true;
                    break;
                }
            }

            if (!already)
            {
                unused.Add(all[i]);
            }
        }

        return PickWeighted(rng, unused.Count > 0 ? unused : all);
    }

    private static GiantFaunaDefinition PickWeighted(DeterministicRandom rng, IReadOnlyList<GiantFaunaDefinition> candidates)
    {
        int total = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            total += Math.Max(1, candidates[i].Weight);
        }

        int roll = rng.NextInt(Math.Max(1, total));
        int cumulative = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            cumulative += Math.Max(1, candidates[i].Weight);
            if (roll < cumulative)
            {
                return candidates[i];
            }
        }

        return candidates[candidates.Count - 1];
    }

    private static (double X, double Z) PlaceCenter(DeterministicRandom rng, List<(double X, double Z)> centers)
    {
        for (int attempt = 0; attempt < 24; attempt++)
        {
            double x = rng.NextDouble(-PlacementHalfExtentMeters, PlacementHalfExtentMeters);
            double z = rng.NextDouble(-PlacementHalfExtentMeters, PlacementHalfExtentMeters);
            bool ok = true;
            for (int i = 0; i < centers.Count; i++)
            {
                double dx = x - centers[i].X;
                double dz = z - centers[i].Z;
                if ((dx * dx) + (dz * dz) < 38.0 * 38.0)
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
            {
                return (x, z);
            }
        }

        return (rng.NextDouble(-PlacementHalfExtentMeters, PlacementHalfExtentMeters), rng.NextDouble(-PlacementHalfExtentMeters, PlacementHalfExtentMeters));
    }

    private static GiantFaunaInstance BuildHerd(
        GiantFaunaDefinition definition,
        int index,
        double x,
        double z,
        ulong herdSeed,
        DeterministicRandom rng,
        HyperEarthRules rules,
        PlanetMassProfile profile)
    {
        double sizeMultiplier = rules.FaunaSizeMultiplier;
        double length = Math.Min(140.0, Lerp(definition.LengthMinMeters, definition.LengthMaxMeters, rng.NextDouble()) * sizeMultiplier);
        double height = Math.Min(70.0, Lerp(definition.HeightMinMeters, definition.HeightMaxMeters, rng.NextDouble()) * sizeMultiplier);
        double mass = Math.Min(500_000.0, Lerp(definition.MassKgMin, definition.MassKgMax, rng.NextDouble()) * Math.Pow(sizeMultiplier, 1.5));
        int herdSize = rng.NextInt(definition.HerdMin, definition.HerdMax + 1);
        HerdBehavior behavior = definition.HerdBehavior;
        if (herdSize <= 1 && behavior is HerdBehavior.Herd or HerdBehavior.MigratoryHerd or HerdBehavior.Pack)
        {
            behavior = HerdBehavior.Solitary;
        }
        else if (herdSize <= 2 && behavior == HerdBehavior.Herd)
        {
            behavior = HerdBehavior.Family;
        }

        double aggression = Math.Clamp(
            definition.BaseAggression01 * (0.8 + (0.4 * rng.NextDouble())) * (0.9 + (0.15 * (profile.GravityG - 1.0))),
            0.0,
            1.0);
        double danger = Math.Clamp(
            definition.BaseDanger01 * (0.85 + (0.3 * rng.NextDouble())) * (0.9 + (0.25 * profile.GravityStress01)),
            0.0,
            1.0);
        double territoryRadius = definition.TerritoryRadiusMeters * (0.8 + (0.4 * rng.NextDouble())) * (1.0 + (0.15 * profile.GravityStress01));

        int periodDays = 0;
        var path = new List<GiantFaunaWaypoint>();
        if (definition.MigrationPattern != MigrationPattern.Sedentary)
        {
            periodDays = definition.MigrationPattern == MigrationPattern.Seasonal ? 360 : 270;
            int waypointCount = 3;
            double baseAngle = rng.NextDouble(0.0, Math.PI * 2.0);
            double ringRadius = 90.0 + (rng.NextDouble() * 130.0);
            for (int w = 0; w < waypointCount; w++)
            {
                double angle = baseAngle + (w * 2.0943951023931953);
                double px = Math.Clamp(x + (Math.Cos(angle) * ringRadius), -PlacementHalfExtentMeters * 2.0, PlacementHalfExtentMeters * 2.0);
                double pz = Math.Clamp(z + (Math.Sin(angle) * ringRadius), -PlacementHalfExtentMeters * 2.0, PlacementHalfExtentMeters * 2.0);
                path.Add(new GiantFaunaWaypoint(Math.Round(px, 1, MidpointRounding.AwayFromZero), Math.Round(pz, 1, MidpointRounding.AwayFromZero), w * (periodDays / waypointCount)));
            }
        }

        double grazing = Math.Clamp(
            definition.GrazingPressure01 * (0.75 + (0.25 * Math.Min(1.0, herdSize / 12.0))) * (0.9 + (0.2 * profile.GravityStress01)),
            0.0,
            1.0);
        double trampling = Math.Clamp(
            definition.Trampling01 * (0.8 + (0.2 * Math.Min(1.0, herdSize / 10.0))) * (0.9 + (0.25 * profile.GravityStress01)),
            0.0,
            1.0);
        double predation = Math.Clamp(definition.Predation01 * (0.85 + (0.25 * rng.NextDouble())), 0.0, 1.0);
        double dispersal = Math.Clamp(definition.SeedDispersal01 * (0.8 + (0.3 * rng.NextDouble())), 0.0, 1.0);
        double settlementThreat = Math.Clamp(
            definition.SettlementThreat01 * (0.8 + (0.35 * danger)) * (0.85 + (0.3 * profile.GravityStress01)),
            0.0,
            1.0);
        double modification = Math.Clamp((grazing * 0.5) + (trampling * 0.5) + (predation * 0.6) + (dispersal * 0.25), 0.0, 1.0);
        double hunters = Math.Clamp((danger * 0.55) + Math.Min(1.0, mass / 40_000.0) + (definition.HuntYieldMax / 80.0), 0.0, 1.0);
        int huntYield = Math.Max(1, (int)Math.Round(
            rng.NextInt(definition.HuntYieldMin, definition.HuntYieldMax + 1) * (1.0 + (0.25 * (sizeMultiplier - 1.0))),
            MidpointRounding.AwayFromZero));

        string impactSummary = BuildImpactSummary(definition.Role, grazing, trampling, predation, settlementThreat);
        var prey = new string[definition.PreyIds.Length];
        Array.Copy(definition.PreyIds, prey, definition.PreyIds.Length);
        string epithet = HerdEpithets[rng.NextInt(HerdEpithets.Length)];
        string name = $"{definition.NameRu} · {epithet} стадо №{index + 1}";

        return new GiantFaunaInstance
        {
            Id = $"fauna-{index}-{definition.Id}",
            SpeciesId = definition.Id,
            Name = name,
            Role = definition.Role,
            HerdBehavior = behavior,
            MigrationPattern = definition.MigrationPattern,
            IndividualCount = herdSize,
            LengthMeters = Math.Round(length, 2, MidpointRounding.AwayFromZero),
            HeightMeters = Math.Round(height, 2, MidpointRounding.AwayFromZero),
            MassKg = Math.Round(mass, 1, MidpointRounding.AwayFromZero),
            Aggression01 = Math.Round(aggression, 3, MidpointRounding.AwayFromZero),
            Danger01 = Math.Round(danger, 3, MidpointRounding.AwayFromZero),
            TerritoryCenterX = Math.Round(x, 2, MidpointRounding.AwayFromZero),
            TerritoryCenterZ = Math.Round(z, 2, MidpointRounding.AwayFromZero),
            TerritoryRadiusMeters = Math.Round(territoryRadius, 1, MidpointRounding.AwayFromZero),
            MigrationPath = path,
            MigrationPeriodDays = periodDays,
            Impact = new GiantFaunaImpact
            {
                GrazingPressure01 = Math.Round(grazing, 3, MidpointRounding.AwayFromZero),
                Trampling01 = Math.Round(trampling, 3, MidpointRounding.AwayFromZero),
                Predation01 = Math.Round(predation, 3, MidpointRounding.AwayFromZero),
                SeedDispersal01 = Math.Round(dispersal, 3, MidpointRounding.AwayFromZero),
                SettlementThreat01 = Math.Round(settlementThreat, 3, MidpointRounding.AwayFromZero),
                BiomeModification01 = Math.Round(modification, 3, MidpointRounding.AwayFromZero),
                AttractsHunters01 = Math.Round(hunters, 3, MidpointRounding.AwayFromZero),
                Summary = impactSummary,
            },
            PreyIds = prey,
            HuntItemId = definition.HuntItemId,
            HuntYield = huntYield,
            SoundId = definition.SoundId,
            Seed = herdSeed,
        };
    }

    private static string BuildImpactSummary(
        GiantFaunaRole role,
        double grazing,
        double trampling,
        double predation,
        double settlementThreat)
    {
        string roleText = role switch
        {
            GiantFaunaRole.Herbivore => "Травоядные прореживают кроны и разносят семена",
            GiantFaunaRole.Predator => "Хищники регулируют стада и опасны для поселений",
            _ => "Падальщики ускоряют круговорот и кружат у свалок",
        };
        string threatText = settlementThreat >= 0.45 ? "нужна охрана поселений" : "умеренная угроза поселениям";
        return $"{roleText}; выпас {grazing.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}, "
            + $"вытаптывание {trampling.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}, "
            + $"хищничество {predation.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}; {threatText}.";
    }

    private static double Lerp(double min, double max, double t) => min + ((max - min) * Math.Clamp(t, 0.0, 1.0));
}
