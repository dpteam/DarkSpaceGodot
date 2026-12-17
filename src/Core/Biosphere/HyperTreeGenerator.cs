using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Biosphere;

/// <summary>
/// Детерминированный генератор гипердеревьев для гиперземель: высота/ствол/крона,
/// многоярусные платформы, пещеры в стволе, уникальные ресурсы и симбиоз.
/// </summary>
/// <remarks>
/// Для планет, не являющихся гиперземлёй (<see cref="PlanetMassProfile.IsHyperEarth"/> = false),
/// возвращается пустая роща с правилами «не применяется». Сиды выводятся из
/// <c>(worldSeed, planetSeed, biome)</c> через <see cref="BiosphereSeeds"/>.
/// </remarks>
public static class HyperTreeGenerator
{
    /// <summary>Максимум гипердеревьев по умолчанию.</summary>
    public const int DefaultMaxTrees = 6;

    /// <summary>Радиус области размещения гипердеревьев, м.</summary>
    public const double PlacementHalfExtentMeters = 140.0;

    private static readonly string[] BonusResources =
    {
        "amber-heart",
        "crystal-pollen",
        "deep-nectar",
        "titan-amber",
    };

    /// <summary>
    /// Генерирует рощу гипердеревьев для планеты.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="profile">Массовый профиль планеты.</param>
    /// <param name="maxTrees">Максимум деревьев (1..12).</param>
    /// <returns>Роща гипердеревьев (пустая для не-гиперземли).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static HyperTreeGrove Generate(
        ulong worldSeed,
        ulong planetSeed,
        PlanetMassProfile profile,
        int maxTrees = DefaultMaxTrees)
    {
        ArgumentNullException.ThrowIfNull(profile);
        HyperEarthRules rules = HyperEarthClassifier.RulesFor(profile);
        HyperEarthBudget budget = HyperEarthBudgetCatalog.Get(FloraQualityTier.High);
        if (!profile.IsHyperEarth)
        {
            return new HyperTreeGrove
            {
                Profile = profile,
                Rules = rules,
                Trees = Array.Empty<HyperTreeInstance>(),
                Budget = budget,
            };
        }

        int limit = Math.Clamp(maxTrees, 1, 12);
        ulong root = BiosphereSeeds.Root(worldSeed);
        ulong key = BiosphereSeeds.PackPlanet(planetSeed, (int)profile.Biome);
        var rng = new DeterministicRandom(BiosphereSeeds.For(root, BiosphereDomain.HyperTree, key, BiosphereSeeds.PurposeHyperTreePlacement, 0));
        int treeCount = Math.Clamp(3 + rng.NextInt(3), 1, limit);
        IReadOnlyList<HyperTreeSpeciesDefinition> pool = HyperTreeCatalog.ForBiome(profile.Biome);
        var available = new List<HyperTreeSpeciesDefinition>(pool);
        var placedCenters = new List<(double X, double Z)>();
        var trees = new List<HyperTreeInstance>(treeCount);

        for (int index = 0; index < treeCount; index++)
        {
            HyperTreeSpeciesDefinition species = PickSpecies(rng, available);
            if (available.Count > 1)
            {
                available.Remove(species);
            }

            ulong treeSeed = BiosphereSeeds.For(root, BiosphereDomain.HyperTree, key, BiosphereSeeds.PurposeHyperTreeInstance, index) ^ rng.NextUInt64();
            var treeRng = new DeterministicRandom(treeSeed);
            (double x, double z) = PlacePoint(rng, placedCenters);
            placedCenters.Add((x, z));
            trees.Add(BuildTree(species, index, x, z, treeSeed, treeRng, rules, profile));
        }

        return new HyperTreeGrove
        {
            Profile = profile,
            Rules = rules,
            Trees = trees,
            Budget = budget,
        };
    }

    private static HyperTreeSpeciesDefinition PickSpecies(DeterministicRandom rng, List<HyperTreeSpeciesDefinition> candidates)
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

    private static (double X, double Z) PlacePoint(DeterministicRandom rng, List<(double X, double Z)> placed)
    {
        for (int attempt = 0; attempt < 32; attempt++)
        {
            double x = rng.NextDouble(-PlacementHalfExtentMeters, PlacementHalfExtentMeters);
            double z = rng.NextDouble(-PlacementHalfExtentMeters, PlacementHalfExtentMeters);
            bool ok = true;
            for (int i = 0; i < placed.Count; i++)
            {
                double dx = x - placed[i].X;
                double dz = z - placed[i].Z;
                if ((dx * dx) + (dz * dz) < 34.0 * 34.0)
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

    private static HyperTreeInstance BuildTree(
        HyperTreeSpeciesDefinition species,
        int index,
        double x,
        double z,
        ulong treeSeed,
        DeterministicRandom rng,
        HyperEarthRules rules,
        PlanetMassProfile profile)
    {
        double heightMultiplier = rules.HyperTreeHeightMultiplier;
        double height = Lerp(species.HeightMinMeters, species.HeightMaxMeters, rng.NextDouble()) * heightMultiplier;
        double trunkMultiplier = Math.Clamp(Math.Sqrt(heightMultiplier), 1.0, 1.6);
        double trunkDiameter = Lerp(species.TrunkDiameterMinMeters, species.TrunkDiameterMaxMeters, rng.NextDouble()) * trunkMultiplier;
        double crownRadius = Lerp(species.CrownRadiusMinMeters, species.CrownRadiusMaxMeters, rng.NextDouble()) * Math.Sqrt(heightMultiplier);
        double collisionRadius = (trunkDiameter * 0.5) + 0.6;
        double rootSpread = collisionRadius * (2.1 + (rng.NextDouble() * 0.7));
        double shadowRadius = crownRadius * (1.0 + (rng.NextDouble() * 0.15));
        double heightRounded = Math.Round(height, 1, MidpointRounding.AwayFromZero);
        double trunkRounded = Math.Round(trunkDiameter, 2, MidpointRounding.AwayFromZero);
        double crownRounded = Math.Round(crownRadius, 2, MidpointRounding.AwayFromZero);

        int tierCount = Math.Clamp(
            species.MinTiers + rng.NextInt(species.MaxTiers - species.MinTiers + 1),
            2,
            Math.Max(2, rules.MaxTiers));
        var tiers = BuildTiers(species, heightRounded, crownRounded, rootSpread, tierCount, rng);

        int cavityCap = Math.Max(1, rules.MaxCavitiesPerTree);
        int cavityCount = Math.Clamp(1 + rng.NextInt(cavityCap), 1, cavityCap);
        var cavities = BuildCavities(species, heightRounded, collisionRadius, cavityCount, rng);

        HyperTreeSymbiosis symbiosis = BuildSymbiosis(species, rng);
        var resources = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < species.UniqueResources.Length; i++)
        {
            if (seen.Add(species.UniqueResources[i]))
            {
                resources.Add(species.UniqueResources[i]);
            }
        }

        string bonus = BonusResources[rng.NextInt(BonusResources.Length)];
        if (seen.Add(bonus))
        {
            resources.Add(bonus);
        }

        int platformCount = 0;
        for (int i = 0; i < tiers.Count; i++)
        {
            if (tiers[i].IsWalkablePlatform)
            {
                platformCount++;
            }
        }

        char letter = "АБВГДЕЖЗИК"[rng.NextInt(10)];
        string name = $"{species.NameRu} №{index + 1}-{letter}";

        return new HyperTreeInstance
        {
            Id = "hypertree-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
            SpeciesId = species.Id,
            Name = name,
            X = Math.Round(x, 2, MidpointRounding.AwayFromZero),
            Z = Math.Round(z, 2, MidpointRounding.AwayFromZero),
            HeightMeters = heightRounded,
            TrunkDiameterMeters = trunkRounded,
            CrownRadiusMeters = crownRounded,
            CollisionRadiusMeters = Math.Round(collisionRadius, 2, MidpointRounding.AwayFromZero),
            RootSpreadMeters = Math.Round(rootSpread, 2, MidpointRounding.AwayFromZero),
            ShadowRadiusMeters = Math.Round(shadowRadius, 2, MidpointRounding.AwayFromZero),
            Tiers = tiers,
            Cavities = cavities,
            Symbiosis = symbiosis,
            UniqueResources = resources,
            EcosystemId = "hyper-grove-0",
            SettlementInfluenceRadiusMeters = Math.Round(crownRounded * 1.5, 1, MidpointRounding.AwayFromZero),
            CanSupportSettlement = heightRounded >= 100.0 && platformCount >= 2,
            BiomeImpact01 = Math.Round(
                Math.Clamp(0.45 + (0.4 * (crownRounded / 40.0)) + (0.1 * profile.GravityStress01), 0.0, 1.0),
                3,
                MidpointRounding.AwayFromZero),
            SoundId = species.SoundId,
            ScentId = species.ScentId,
            Seed = treeSeed,
        };
    }

    private static IReadOnlyList<HyperTreeTier> BuildTiers(
        HyperTreeSpeciesDefinition species,
        double height,
        double crownRadius,
        double rootSpread,
        int tierCount,
        DeterministicRandom rng)
    {
        var tiers = new List<HyperTreeTier>(tierCount);
        double trunkZone = height * 0.08;
        double canopySpan = height - trunkZone;
        bool hasPlatform = false;
        for (int i = 0; i < tierCount; i++)
        {
            double baseHeight = i == 0 ? 0.0 : trunkZone + (canopySpan * ((i - 1.0) / (tierCount - 1)));
            double topHeight = i == 0 ? trunkZone : trunkZone + (canopySpan * (i / (double)(tierCount - 1)));
            double progress = tierCount <= 1 ? 1.0 : i / (double)(tierCount - 1);
            HyperTreeTierKind kind;
            if (i == 0)
            {
                kind = HyperTreeTierKind.RootButtress;
            }
            else if (i == tierCount - 1)
            {
                kind = HyperTreeTierKind.UpperCanopy;
            }
            else
            {
                int roll = rng.NextInt(4);
                kind = roll switch
                {
                    0 => HyperTreeTierKind.LowerCanopy,
                    1 => HyperTreeTierKind.Platform,
                    2 => HyperTreeTierKind.MidCanopy,
                    _ => HyperTreeTierKind.HangingGarden,
                };
                if (kind == HyperTreeTierKind.Platform)
                {
                    hasPlatform = true;
                }
            }

            double band = 1.0 - (0.55 * progress);
            bool walkable = kind is HyperTreeTierKind.Platform or HyperTreeTierKind.RootButtress;
            double platformRadius = kind == HyperTreeTierKind.RootButtress
                ? rootSpread
                : crownRadius * species.PlatformRadiusFactor * band * (walkable ? 1.0 : 1.25);
            double canopyCover = kind == HyperTreeTierKind.RootButtress
                ? 0.25
                : Math.Clamp(0.55 + (0.4 * (1.0 - progress)), 0.0, 1.0);
            string microBiome = kind switch
            {
                HyperTreeTierKind.RootButtress => "корневой ярус: влажная почва и норы",
                HyperTreeTierKind.LowerCanopy => "нижний ярус: тень и подлесок",
                HyperTreeTierKind.MidCanopy => "средний ярус: эпифиты и гнёзда",
                HyperTreeTierKind.UpperCanopy => "верхний ярус: ветер и солнце",
                HyperTreeTierKind.Platform => "ходовая платформа: ветви-уступы и обзор",
                _ => "висячий сад: лианы, мхи и цветы",
            };
            string resource = species.UniqueResources[i % species.UniqueResources.Length];

            tiers.Add(new HyperTreeTier
            {
                Index = i,
                Kind = kind,
                BaseHeightMeters = Math.Round(baseHeight, 1, MidpointRounding.AwayFromZero),
                TopHeightMeters = Math.Round(Math.Min(height, topHeight), 1, MidpointRounding.AwayFromZero),
                PlatformRadiusMeters = Math.Round(Math.Max(0.5, platformRadius), 2, MidpointRounding.AwayFromZero),
                CanopyCover01 = Math.Round(canopyCover, 3, MidpointRounding.AwayFromZero),
                IsWalkablePlatform = walkable,
                MicroBiome = microBiome,
                ResourceId = resource,
                Description = $"{microBiome}; ресурс: {resource}.",
            });
        }

        // Гарантируем хотя бы одну ходовую платформу в средних ярусах, если её не выпало.
        if (!hasPlatform && tierCount >= 3)
        {
            int middle = tierCount / 2;
            HyperTreeTier current = tiers[middle];
            tiers[middle] = current with
            {
                Kind = HyperTreeTierKind.Platform,
                IsWalkablePlatform = true,
                MicroBiome = "ходовая платформа: ветви-уступы и обзор",
                Description = "ходовая платформа: ветви-уступы и обзор.",
            };
        }

        return tiers;
    }

    private static IReadOnlyList<HyperTreeCavity> BuildCavities(
        HyperTreeSpeciesDefinition species,
        double height,
        double collisionRadius,
        int count,
        DeterministicRandom rng)
    {
        var cavities = new List<HyperTreeCavity>(count);
        for (int i = 0; i < count; i++)
        {
            HyperTreeCavityKind kind = (HyperTreeCavityKind)rng.NextInt(5);
            double at = height * rng.NextDouble(0.18, 0.8);
            double radius = Math.Max(0.8, collisionRadius * rng.NextDouble(0.45, 0.85));
            double depth = radius * rng.NextDouble(1.2, 2.5);
            bool hasWater = kind == HyperTreeCavityKind.Cistern || (kind == HyperTreeCavityKind.Grotto && rng.NextBool(0.5));
            bool isShelter = kind != HyperTreeCavityKind.Hive || rng.NextBool(0.5);
            double hazardBase = kind switch
            {
                HyperTreeCavityKind.Hive => 0.45,
                HyperTreeCavityKind.Nest => 0.35,
                HyperTreeCavityKind.Grotto => 0.22,
                HyperTreeCavityKind.Cistern => 0.10,
                _ => 0.08,
            };
            string occupant = kind is HyperTreeCavityKind.Nest or HyperTreeCavityKind.Hive
                ? species.SymbiontFaunaIds[rng.NextInt(species.SymbiontFaunaIds.Length)]
                : string.Empty;
            string resource = species.UniqueResources[rng.NextInt(species.UniqueResources.Length)];
            string description = kind switch
            {
                HyperTreeCavityKind.Hollow => "Дупло в стволе: укрытие от ветра и хищников.",
                HyperTreeCavityKind.Nest => "Гнездо крупной фауны: тёплые перья/хитин и кости.",
                HyperTreeCavityKind.Cistern => "Цистерна с дождевой/соковой водой.",
                HyperTreeCavityKind.Grotto => "Грот с минеральными натёками и ресурсами.",
                _ => "Улей симбиотических насекомых/грибов.",
            };
            cavities.Add(new HyperTreeCavity
            {
                Id = "cavity-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Kind = kind,
                HeightMeters = Math.Round(at, 1, MidpointRounding.AwayFromZero),
                RadiusMeters = Math.Round(radius, 2, MidpointRounding.AwayFromZero),
                DepthMeters = Math.Round(depth, 2, MidpointRounding.AwayFromZero),
                IsShelter = isShelter,
                HasWater = hasWater,
                ResourceId = hasWater ? "water" : resource,
                OccupantFaunaId = occupant,
                Hazard01 = Math.Round(Math.Clamp(hazardBase * (0.85 + (0.3 * rng.NextDouble())), 0.0, 1.0), 3, MidpointRounding.AwayFromZero),
                Description = description,
            });
        }

        bool anyShelter = false;
        for (int i = 0; i < cavities.Count; i++)
        {
            anyShelter |= cavities[i].IsShelter;
        }

        if (!anyShelter && cavities.Count > 0)
        {
            cavities[0] = cavities[0] with { IsShelter = true };
        }

        return cavities;
    }

    private static HyperTreeSymbiosis BuildSymbiosis(HyperTreeSpeciesDefinition species, DeterministicRandom rng)
    {
        int partnerCount = Math.Min(species.SymbiontFaunaIds.Length, 2 + rng.NextInt(2));
        var partners = new List<string>(partnerCount);
        for (int i = 0; i < partnerCount; i++)
        {
            partners.Add(species.SymbiontFaunaIds[i]);
        }

        var epiphytes = new List<string>(species.EpiphyteSpeciesIds);
        string fungal = "glow_mushroom";
        for (int i = 0; i < epiphytes.Count; i++)
        {
            if (epiphytes[i].Contains("mushroom", StringComparison.Ordinal))
            {
                fungal = epiphytes[i];
                break;
            }
        }

        return new HyperTreeSymbiosis
        {
            PartnerFaunaIds = partners,
            EpiphyteSpeciesIds = epiphytes,
            FungalPartnerId = fungal,
            PollinationService01 = Math.Round(rng.NextDouble(0.55, 0.92), 3, MidpointRounding.AwayFromZero),
            SeedDispersal01 = Math.Round(rng.NextDouble(0.5, 0.88), 3, MidpointRounding.AwayFromZero),
            SoilEnrichment01 = Math.Round(rng.NextDouble(0.45, 0.82), 3, MidpointRounding.AwayFromZero),
            ShelterForFauna01 = Math.Round(rng.NextDouble(0.5, 0.92), 3, MidpointRounding.AwayFromZero),
            Description = "Гипердерево — экосистема: укрывает фауну, кормит эпифиты и грибы, разнообразит почву.",
        };
    }

    private static double Lerp(double min, double max, double t) => min + ((max - min) * Math.Clamp(t, 0.0, 1.0));
}
