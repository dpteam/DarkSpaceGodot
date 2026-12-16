using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.PlanetsExtra;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога и генератора поселений, соцсетей и реакций местных.</summary>
public sealed class PlanetsExtraSettlementTests
{
    private const int SampleBodies = 160;

    [Fact]
    public void Catalog_Kinds_HaveUniqueIdsAndValidRanges()
    {
        IReadOnlyList<SettlementKindDefinition> kinds = SettlementCatalog.Kinds;
        Assert.Equal(Enum.GetValues<SettlementKind>().Length, kinds.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (SettlementKindDefinition definition in kinds)
        {
            Assert.True(ids.Add(definition.Id), $"Дублирующийся id поселения: {definition.Id}.");
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.True(definition.MinTechLevel <= definition.MaxTechLevel);
            Assert.True(definition.MaxPopulation >= definition.MinPopulation);
            Assert.NotEmpty(definition.Cultures);
            Assert.NotEmpty(definition.NamePatterns);
            Assert.NotEmpty(definition.Descriptions);
            Assert.True(definition.Weight > 0);
            Assert.Same(definition, SettlementCatalog.FindKind(definition.Id));
            foreach (string pattern in definition.NamePatterns)
            {
                Assert.Contains("{0}", pattern);
            }
        }

        Assert.Null(SettlementCatalog.FindKind("nope"));
        Assert.Null(SettlementCatalog.FindKind(null));
    }

    [Fact]
    public void Catalog_Reactions_CoverAllKindsWithTwoToFourLines()
    {
        IReadOnlyList<SettlementReactionDefinition> reactions = SettlementCatalog.Reactions;
        Assert.Equal(Enum.GetValues<SettlementReactionKind>().Length, reactions.Count);
        foreach (SettlementReactionKind kind in Enum.GetValues<SettlementReactionKind>())
        {
            SettlementReactionDefinition definition = SettlementCatalog.GetReaction(kind);
            Assert.Equal(kind, definition.Kind);
            Assert.InRange(definition.Lines.Count, 2, 4);
            Assert.InRange(definition.ReputationDeltaHint, -1000, 1000);
            foreach (SettlementReactionLine line in definition.Lines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line.SpeakerRole));
                Assert.False(string.IsNullOrWhiteSpace(line.Text));
            }
        }

        // Ключевые маркеры реакций из ROADMAP.
        Assert.Contains(
            SettlementCatalog.GetReaction(SettlementReactionKind.Primitives).Lines,
            line => line.Text.Contains("демон", StringComparison.Ordinal));
        Assert.Contains(
            SettlementCatalog.GetReaction(SettlementReactionKind.AwedNatives).Lines,
            line => line.Text.Contains("{0}", StringComparison.Ordinal));
        Assert.Contains(
            SettlementCatalog.GetReaction(SettlementReactionKind.MilitaryAlarm).Lines,
            line => line.Text.Contains("в бой", StringComparison.Ordinal));
    }

    [Fact]
    public void Catalog_CulturesAndLanguageDictionaries_AreNonEmpty()
    {
        foreach (SettlementCulture culture in Enum.GetValues<SettlementCulture>())
        {
            Assert.False(string.IsNullOrWhiteSpace(SettlementCatalog.CultureDisplayName(culture)));
        }

        Assert.NotEmpty(SettlementCatalog.Consonants);
        Assert.NotEmpty(SettlementCatalog.Vowels);
        Assert.NotEmpty(SettlementCatalog.Endings);
        Assert.NotEmpty(SettlementCatalog.Greetings);
        Assert.NotEmpty(SettlementCatalog.SocialStems);
        Assert.NotEmpty(SettlementCatalog.SocialSuffixes);
        Assert.NotEmpty(SettlementCatalog.SocialFormats);
        Assert.NotEmpty(SettlementCatalog.SocialPurposes);
    }

    [Fact]
    public void Generator_SameSeedTwice_IsIdentical()
    {
        for (int body = 0; body < 6; body++)
        {
            IReadOnlyList<SettlementInstance> first = SettlementGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                1,
                body,
                PlanetType.Oceanic,
                hasLife: true,
                hasAsteroidBelt: true,
                PlanetsExtraTestKit.ForcedConfig());
            IReadOnlyList<SettlementInstance> second = SettlementGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                1,
                body,
                PlanetType.Oceanic,
                hasLife: true,
                hasAsteroidBelt: true,
                PlanetsExtraTestKit.ForcedConfig());
            Assert.Equal(
                PlanetsExtraTestKit.FormatSettlements(first),
                PlanetsExtraTestKit.FormatSettlements(second));
            Assert.NotEmpty(first);
        }
    }

    [Fact]
    public void Generator_DifferentSeed_Differs()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        string baseline = PlanetsExtraTestKit.FormatSettlement(Only(SettlementGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed, 0, 1, 0, PlanetType.Oceanic, true, false, config)));
        string other = PlanetsExtraTestKit.FormatSettlement(Only(SettlementGenerator.GenerateForBody(
            0xBADF00DUL, 0, 1, 0, PlanetType.Oceanic, true, false, config)));
        Assert.NotEqual(baseline, other);
    }

    [Fact]
    public void Generator_Tribal_IsPrimitiveAndOnlyOnLivingTemperateWorlds()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        var kinds = new HashSet<SettlementKind>();
        bool sawDemonLine = false;
        for (int body = 0; body < SampleBodies; body++)
        {
            foreach (SettlementInstance item in SettlementGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                2,
                body,
                PlanetType.Oceanic,
                hasLife: true,
                hasAsteroidBelt: false,
                config))
            {
                kinds.Add(item.Kind);
                if (item.Kind != SettlementKind.Tribal)
                {
                    continue;
                }

                Assert.Equal(SettlementReactionKind.Primitives, item.ReactionKind);
                Assert.Equal(SettlementDisposition.Fearful, item.Disposition);
                Assert.InRange((int)item.TechLevel, (int)SettlementTechLevel.Stone, (int)SettlementTechLevel.Bronze);
                Assert.InRange(item.Population, 80L, 20_000L);
                Assert.Equal(EconomyType.Agricultural, item.Economy);
                Assert.False(item.IsOrbital);
                Assert.Equal(1.0, item.Direction.Length, 9);
                Assert.Equal(0.0, item.OrbitRadiusKm);
                foreach (SettlementReactionLine line in item.ReactionLines)
                {
                    if (line.Text.Contains("демон", StringComparison.Ordinal))
                    {
                        sawDemonLine = true;
                    }
                }
            }
        }

        Assert.Contains(SettlementKind.Tribal, kinds);
        Assert.True(sawDemonLine, "У племён не встретилась реплика про демонов.");

        // Без жизни племён и современных городов быть не может.
        for (int body = 0; body < 40; body++)
        {
            foreach (SettlementInstance item in SettlementGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                2,
                body,
                PlanetType.Oceanic,
                hasLife: false,
                hasAsteroidBelt: false,
                config))
            {
                Assert.NotEqual(SettlementKind.Tribal, item.Kind);
                Assert.NotEqual(SettlementKind.ModernCity, item.Kind);
            }
        }
    }

    [Fact]
    public void Generator_DevelopedSettlements_HaveCoherentCultureAndSocialNetwork()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int awedCount = 0;
        for (int body = 0; body < SampleBodies; body++)
        {
            foreach (SettlementInstance item in SettlementGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                3,
                body,
                PlanetType.Rocky,
                hasLife: true,
                hasAsteroidBelt: true,
                config))
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Name));
                Assert.False(string.IsNullOrWhiteSpace(item.Description));
                Assert.False(string.IsNullOrWhiteSpace(item.CultureName));
                Assert.Equal(SettlementCatalog.CultureDisplayName(item.Culture), item.CultureName);
                Assert.False(string.IsNullOrWhiteSpace(item.LanguageName));
                Assert.True(char.IsUpper(item.LanguageName[0]));
                Assert.False(string.IsNullOrWhiteSpace(item.LanguageGreeting));
                Assert.False(string.IsNullOrWhiteSpace(item.LanguageGreetingTranslation));
                Assert.False(string.IsNullOrWhiteSpace(item.SocialNetworkName));
                Assert.Contains(item.SocialNetworkPurpose, SettlementCatalog.SocialPurposes);
                Assert.Contains(item.Culture, SettlementCatalog.FindKind(item.TypeId)!.Cultures);
                Assert.InRange(item.ReactionLines.Count, 2, 4);
                Assert.InRange(item.ReputationDeltaHint, -1000, 1000);
                Assert.False(item.Discovered);
                Assert.False(item.Visited);
                Assert.Equal(0, item.ReputationPermille);
                foreach (SettlementReactionLine line in item.ReactionLines)
                {
                    Assert.False(string.IsNullOrWhiteSpace(line.SpeakerRole));
                    Assert.False(string.IsNullOrWhiteSpace(line.Text));
                    Assert.DoesNotContain("{0}", line.Text);
                    Assert.DoesNotContain("{1}", line.Text);
                }

                if (item.ReactionKind == SettlementReactionKind.AwedNatives)
                {
                    Assert.True(item.TechLevel >= SettlementTechLevel.Information);
                    awedCount++;
                    bool mentionsNetwork = false;
                    foreach (SettlementReactionLine line in item.ReactionLines)
                    {
                        if (line.Text.Contains(item.SocialNetworkName, StringComparison.Ordinal))
                        {
                            mentionsNetwork = true;
                        }
                    }

                    Assert.True(mentionsNetwork, "Реакция развитых должна упоминать локальную соцсеть.");
                }
            }
        }

        Assert.True(awedCount > 0, "Не встретилось ни одного развитого поселения с реакцией «инопланетяне».");
    }

    [Fact]
    public void Generator_MilitaryAndCaste_ReactHostile()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int militaryAlarms = 0;
        bool sawMilitarized = false;
        bool sawBattleCry = false;
        foreach (SettlementInstance item in Sample(PlanetType.Rocky, hasLife: true, hasAsteroidBelt: true, config))
        {
            if (item.ReactionKind == SettlementReactionKind.MilitaryAlarm)
            {
                Assert.Equal(SettlementDisposition.Hostile, item.Disposition);
                Assert.Equal(-35, item.ReputationDeltaHint);
                Assert.True(item.TechLevel > SettlementTechLevel.Bronze);
                militaryAlarms++;
                foreach (SettlementReactionLine line in item.ReactionLines)
                {
                    if (line.Text.Contains("в бой", StringComparison.Ordinal))
                    {
                        sawBattleCry = true;
                    }
                }
            }

            if (item.Economy == EconomyType.Military || item.Culture == SettlementCulture.Caste)
            {
                sawMilitarized = true;
                // Военизированные/кастовые поселения никогда не реагируют как племена или контрабандисты.
                Assert.NotEqual(SettlementReactionKind.Primitives, item.ReactionKind);
                Assert.NotEqual(SettlementReactionKind.Smugglers, item.ReactionKind);
                Assert.NotEqual(SettlementReactionKind.Pilgrims, item.ReactionKind);
            }
        }

        Assert.True(sawMilitarized, "Не встретилось военизированных поселений.");
        Assert.True(militaryAlarms > 0, "Военизированные поселения ни разу не перешли в боевую реакцию.");
        Assert.True(sawBattleCry, "Не встретилась боевая реплика «в бой».");
    }

    [Fact]
    public void Generator_AllEightReactions_AreReachable()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        var observed = new HashSet<SettlementReactionKind>();
        foreach (SettlementInstance item in Sample(PlanetType.Rocky, hasLife: true, hasAsteroidBelt: true, config))
        {
            observed.Add(item.ReactionKind);
        }

        foreach (SettlementInstance item in Sample(PlanetType.Ice, hasLife: false, hasAsteroidBelt: false, config))
        {
            observed.Add(item.ReactionKind);
        }

        foreach (SettlementInstance item in Sample(PlanetType.GasGiant, hasLife: false, hasAsteroidBelt: false, config))
        {
            observed.Add(item.ReactionKind);
        }

        foreach (SettlementReactionKind kind in Enum.GetValues<SettlementReactionKind>())
        {
            Assert.Contains(kind, observed);
        }
    }

    [Fact]
    public void Generator_GasGiantHostsFloatingCitiesOfArchitectLevel()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int floating = 0;
        foreach (SettlementInstance item in Sample(PlanetType.GasGiant, hasLife: false, hasAsteroidBelt: false, config))
        {
            Assert.Contains(item.Kind, new[] { SettlementKind.FloatingCity, SettlementKind.OrbitalColony });
            if (item.Kind != SettlementKind.FloatingCity)
            {
                continue;
            }

            floating++;
            Assert.Equal("floating_city", item.TypeId);
            Assert.True(item.TechLevel >= SettlementTechLevel.Stellar);
            Assert.False(item.IsOrbital);
            Assert.Equal(1.0, item.Direction.Length, 9);
            Assert.InRange(item.Population, 1_000_000L, 800_000_000L);
            Assert.True(
                item.Name.Contains("Парящ", StringComparison.Ordinal) ||
                item.Name.Contains("облак", StringComparison.Ordinal) ||
                item.Name.Contains("Арка", StringComparison.Ordinal),
                $"Неожиданное имя летающего города: {item.Name}");
        }

        Assert.True(floating > 0, "На газовом гиганте не появился летающий город.");
    }

    [Fact]
    public void Generator_ExtremeWorldsHostDomesAndOrbitalColonies()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int domes = 0;
        foreach (SettlementInstance item in Sample(PlanetType.Toxic, hasLife: false, hasAsteroidBelt: false, config))
        {
            Assert.Contains(
                item.Kind,
                new[] { SettlementKind.DomeHabitat, SettlementKind.OrbitalColony, SettlementKind.SpacerMegacity, SettlementKind.RuinedSettlement });
            if (item.Kind != SettlementKind.DomeHabitat)
            {
                continue;
            }

            domes++;
            Assert.Equal("dome_habitat", item.TypeId);
            Assert.InRange(item.TechLevel, SettlementTechLevel.Information, SettlementTechLevel.Interplanetary);
            Assert.False(item.IsOrbital);
            Assert.InRange(item.Population, 4_000L, 6_000_000L);
        }

        Assert.True(domes > 0, "В экстремальных условиях не появилось купольное поселение.");
    }

    [Fact]
    public void Generator_OrbitalAndAsteroidColonies_RespectOrbitAndBelt()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int orbital = 0;
        int asteroid = 0;
        foreach (SettlementInstance item in Sample(PlanetType.Rocky, hasLife: false, hasAsteroidBelt: true, config))
        {
            if (!item.IsOrbital)
            {
                Assert.Equal(0.0, item.OrbitRadiusKm);
                Assert.Equal(1.0, item.Direction.Length, 9);
                continue;
            }

            Assert.InRange(item.OrbitRadiusKm, SettlementGenerator.MinOrbitRadiusKm, SettlementGenerator.MaxOrbitRadiusKm);
            Assert.Equal(0.0, item.LatitudeDeg);
            Assert.Equal(0.0, item.LongitudeDeg);
            Assert.Equal(Vector3D.Zero, item.Direction);
            if (item.Kind == SettlementKind.OrbitalColony)
            {
                orbital++;
                Assert.InRange(item.TechLevel, SettlementTechLevel.Interplanetary, SettlementTechLevel.Architect);
            }
            else if (item.Kind == SettlementKind.AsteroidColony)
            {
                asteroid++;
                Assert.InRange(item.TechLevel, SettlementTechLevel.Information, SettlementTechLevel.Interplanetary);
                Assert.InRange(item.Population, 400L, 25_000_000L);
            }
        }

        Assert.True(orbital > 0, "Не появилось орбитальных колоний.");
        Assert.True(asteroid > 0, "Не появилось астероидных колоний при наличии пояса.");

        foreach (SettlementInstance item in Sample(PlanetType.Rocky, hasLife: false, hasAsteroidBelt: false, config))
        {
            Assert.NotEqual(SettlementKind.AsteroidColony, item.Kind);
        }
    }

    [Fact]
    public void Generator_PopulationFollowsTechBandAndType()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int commercial = 0;
        int ruins = 0;
        int checkedSettlements = 0;
        foreach (PlanetType biome in new[] { PlanetType.Rocky, PlanetType.Oceanic, PlanetType.Ice })
        {
            bool hasLife = biome == PlanetType.Oceanic;
            foreach (SettlementInstance item in Sample(biome, hasLife, hasAsteroidBelt: true, config))
            {
                SettlementKindDefinition definition = SettlementCatalog.FindKind(item.TypeId)!;
                if (definition.IsRuin)
                {
                    Assert.Equal(SettlementKind.RuinedSettlement, item.Kind);
                    Assert.True(item.IsRuin);
                    Assert.Equal(0, item.Population);
                    ruins++;
                    continue;
                }

                Assert.False(item.IsRuin);
                (long bandMin, long bandMax) = SettlementGenerator.PopulationBand(item.TechLevel);
                long low = Math.Max(definition.MinPopulation, bandMin);
                long high = Math.Min(definition.MaxPopulation, bandMax);
                Assert.InRange(item.Population, low, high);
                checkedSettlements++;
                if (item.Kind == SettlementKind.SpacerMegacity)
                {
                    commercial++;
                    Assert.InRange(item.TechLevel, SettlementTechLevel.Interplanetary, SettlementTechLevel.Stellar);
                    Assert.InRange(item.Population, 60_000_000L, 45_000_000_000L);
                }
            }
        }

        Assert.True(checkedSettlements > 0);
        Assert.True(commercial > 0, "Не появилось мегаполисов космического уровня.");
        Assert.True(ruins > 0, "Не появилось руин поселений.");
    }

    [Fact]
    public void Generator_ModernCity_RequiresLifeAndInformationOrIndustrialTech()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int modern = 0;
        foreach (SettlementInstance item in Sample(PlanetType.Desert, hasLife: true, hasAsteroidBelt: false, config))
        {
            if (item.Kind != SettlementKind.ModernCity)
            {
                continue;
            }

            modern++;
            Assert.InRange(item.TechLevel, SettlementTechLevel.Industrial, SettlementTechLevel.Information);
            Assert.InRange(item.Population, 250_000L, 32_000_000L);
            Assert.False(item.IsOrbital);
        }

        Assert.True(modern > 0, "Не появилось современных городов на живом мире.");
    }

    [Fact]
    public void Generator_LimitsDuplicatesAndValidation()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        for (int body = 0; body < 40; body++)
        {
            IReadOnlyList<SettlementInstance> items = SettlementGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                4,
                body,
                PlanetType.Rocky,
                hasLife: true,
                hasAsteroidBelt: true,
                config);
            Assert.True(items.Count <= config.MaxSettlementsPerBody);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var ids = new HashSet<ulong>();
            foreach (SettlementInstance item in items)
            {
                Assert.True(seen.Add(item.TypeId), "Тип поселения повторяется на одном теле.");
                Assert.True(ids.Add(item.Id));
                Assert.True(item.Seed != 0UL);
                Assert.InRange(item.SiteIndex, 0, config.MaxSettlementsPerBody - 1);
            }
        }

        Assert.Empty(SettlementGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            0,
            PlanetType.Rocky,
            true,
            false,
            new PlanetsExtraConfig { SettlementChanceBasisPoints = 0 }));
        Assert.Empty(SettlementGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            0,
            PlanetType.Rocky,
            true,
            false,
            new PlanetsExtraConfig { MaxSettlementsPerBody = 0 }));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => SettlementGenerator.GenerateForBody(1UL, -1, 0, 0, PlanetType.Rocky, true, false));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SettlementGenerator.GenerateForBody(1UL, 0, 0, -1, PlanetType.Rocky, true, false));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SettlementGenerator.GenerateForBody(1UL, 0, 0, 0, PlanetType.Rocky, true, false, new PlanetsExtraConfig { SettlementChanceBasisPoints = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SettlementGenerator.GenerateForPlanet(PlanetsExtraTestKit.DefaultWorldSeed, 0, 0, 999));
    }

    [Fact]
    public void Generator_ForPlanet_MatchesForBody()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(PlanetsExtraTestKit.DefaultWorldSeed, 0);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, 0);
        bool sawAny = false;
        for (int body = 0; body < system.PlanetCount; body++)
        {
            PlanetData planet = PlanetGenerator.GeneratePlanet(system, body);
            IReadOnlyList<SettlementInstance> viaPlanet = SettlementGenerator.GenerateForPlanet(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                0,
                body,
                config);
            IReadOnlyList<SettlementInstance> viaBody = SettlementGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                0,
                body,
                planet.Type,
                planet.HasLife,
                system.HasAsteroidBelt,
                config);
            Assert.Equal(
                PlanetsExtraTestKit.FormatSettlements(viaPlanet),
                PlanetsExtraTestKit.FormatSettlements(viaBody));
            if (viaPlanet.Count > 0)
            {
                sawAny = true;
            }
        }

        Assert.True(sawAny, "В системе 0 не появилось ни одного поселения.");
    }

    [Fact]
    public void Settlement_WithStateAndReputation_ClampsValues()
    {
        SettlementInstance item = Only(SettlementGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            1,
            0,
            PlanetType.Oceanic,
            true,
            false,
            PlanetsExtraTestKit.ForcedConfig()));
        SettlementInstance updated = item.WithState(true, true).WithReputation(5000);
        Assert.True(updated.Discovered);
        Assert.True(updated.Visited);
        Assert.Equal(1000, updated.ReputationPermille);
        Assert.Equal(-1000, item.WithReputation(-9999).ReputationPermille);
        Assert.Equal(item.Id, updated.Id);
        Assert.Equal(item.ReactionLines.Count, updated.ReactionLines.Count);
    }

    [Fact]
    public void Generator_ReactionLines_NeverContainUnformattedPlaceholders()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        foreach (PlanetType biome in Enum.GetValues<PlanetType>())
        {
            foreach (SettlementInstance item in Sample(biome, hasLife: true, hasAsteroidBelt: true, config, bodies: 30))
            {
                foreach (SettlementReactionLine line in item.ReactionLines)
                {
                    Assert.DoesNotContain("{0}", line.Text);
                    Assert.DoesNotContain("{1}", line.Text);
                    Assert.Contains(line.SpeakerRole, new[]
                    {
                        "вождь", "шаман", "охотник", "оператор", "пресс-секретарь", "прохожий", "блогер",
                        "патрульный", "комендант", "оператор ПВО", "скупщик", "бармен", "караванщик",
                        "ксенобиолог", "лаборант", "завлаб", "пилигрим", "хранитель", "послушник",
                        "контрабандист", "главарь", "диспетчер", "клерк", "инспектор", "таможенник",
                    });
                }
            }
        }
    }

    private static List<SettlementInstance> Sample(
        PlanetType biome,
        bool hasLife,
        bool hasAsteroidBelt,
        PlanetsExtraConfig config,
        int bodies = SampleBodies)
    {
        var result = new List<SettlementInstance>();
        for (int body = 0; body < bodies; body++)
        {
            result.AddRange(SettlementGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                8,
                body,
                biome,
                hasLife,
                hasAsteroidBelt,
                config));
        }

        return result;
    }

    private static SettlementInstance Only(IReadOnlyList<SettlementInstance> items)
    {
        Assert.NotEmpty(items);
        return items[0];
    }
}