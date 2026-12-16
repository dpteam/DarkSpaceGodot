using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Детерминированный генератор поселений по уровню развития с культурой, языком, экономикой,
/// локальной соцсетью и реакциями местных.
/// </summary>
/// <remarks>
/// <para>
/// Генерация stateless и зависит только от <c>(worldSeed, galaxyIndex, systemIndex, bodyIndex)</c>,
/// биома, наличия жизни и пояса астероидов, настроек <see cref="PlanetsExtraConfig"/> и каталога
/// <see cref="SettlementCatalog"/>. Системный ГПСЧ, часы, <c>Guid</c> и строковые хеши .NET
/// не используются.
/// </para>
/// <para>
/// Тип поселения выбирается среди совместимых с биомом и флагами (племена и современные города —
/// на живых умеренных мирах, купольные — в экстремальных условиях, летающие — на газовом гиганте,
/// орбитальные и астероидные колонии — вне поверхности, руины — на любой сажаемой планете).
/// Реакция местных выводится из технологического уровня, культуры и экономики.
/// </para>
/// </remarks>
public static class SettlementGenerator
{
    private const string DesignationLetters = "АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЭЮЯ";
    private const int DesignationMin = 100;
    private const int DesignationMaxExclusive = 1000;

    /// <summary>Минимальный радиус орбиты колонии, км.</summary>
    public const double MinOrbitRadiusKm = 4_000.0;

    /// <summary>Максимальный радиус орбиты колонии, км.</summary>
    public const double MaxOrbitRadiusKm = 85_000.0;

    /// <summary>
    /// Генерирует поселения для конкретной планеты, читая её тип и наличие жизни из существующих
    /// генераторов (только чтение, состояние мира не меняется).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="bodyIndex">Индекс планеты в системе.</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Список поселений (может быть пустым).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<SettlementInstance> GenerateForPlanet(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        PlanetsExtraConfig? config = null)
    {
        PlanetsExtraConfig effective = config ?? PlanetsExtraConfig.Default;
        effective.Validate();
        StarSystemData system = ResolveSystem(worldSeed, galaxyIndex, systemIndex);
        if (bodyIndex < 0 || bodyIndex >= system.PlanetCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bodyIndex),
                bodyIndex,
                $"Индекс планеты должен быть в диапазоне 0–{system.PlanetCount - 1}.");
        }

        PlanetData planet = PlanetGenerator.GeneratePlanet(system, bodyIndex);
        return GenerateForBody(
            worldSeed,
            galaxyIndex,
            systemIndex,
            bodyIndex,
            planet.Type,
            planet.HasLife,
            system.HasAsteroidBelt,
            effective);
    }

    /// <summary>
    /// Генерирует поселения для тела с явно заданными условиями (без обращения к генератору планет).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="bodyIndex">Индекс тела в системе (неотрицательный).</param>
    /// <param name="biome">Тип планеты (биом).</param>
    /// <param name="hasLife">Есть ли на планете жизнь (нужна для племён и современных городов).</param>
    /// <param name="hasAsteroidBelt">Есть ли в системе пояс астероидов (нужен для астероидных колоний).</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Список поселений; пустой, если ни один тип несовместим или шансы нулевые.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<SettlementInstance> GenerateForBody(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        PlanetType biome,
        bool hasLife,
        bool hasAsteroidBelt,
        PlanetsExtraConfig? config = null)
    {
        PlanetsExtraConfig effective = config ?? PlanetsExtraConfig.Default;
        effective.Validate();
        RequireIndices(galaxyIndex, systemIndex, bodyIndex);
        var result = new List<SettlementInstance>();
        if (effective.MaxSettlementsPerBody <= 0 || effective.SettlementChanceBasisPoints <= 0)
        {
            return result;
        }

        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong key = PlanetsExtraSeeds.PackBody(galaxyIndex, systemIndex, bodyIndex);
        for (int slot = 0; slot < effective.MaxSettlementsPerBody; slot++)
        {
            int baseChance = effective.SettlementChanceBasisPoints;
            int chance = slot == 0 || baseChance >= 10000 ? baseChance : baseChance / (4 * slot);
            if (chance <= 0)
            {
                continue;
            }

            ulong spawnHash = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Settlement,
                key,
                PlanetsExtraSeeds.PurposeSettlementSpawn,
                slot);
            if (PlanetsExtraSeeds.BasisPoints(spawnHash) >= chance)
            {
                continue;
            }

            ulong pickHash = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Settlement,
                key,
                PlanetsExtraSeeds.PurposeSettlementKindPick,
                slot);
            SettlementKindDefinition? definition = PickWeighted(
                pickHash,
                biome,
                hasLife,
                hasAsteroidBelt,
                result);
            if (definition is null)
            {
                continue;
            }

            ulong seed = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Settlement,
                key,
                PlanetsExtraSeeds.PurposeSettlementInstanceSeed,
                slot);
            ulong id = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Settlement,
                key,
                PlanetsExtraSeeds.PurposeSettlementIdentity,
                slot);
            ulong reactionHash = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Settlement,
                key,
                PlanetsExtraSeeds.PurposeSettlementReaction,
                slot);
            result.Add(CreateInstance(
                definition,
                galaxyIndex,
                systemIndex,
                bodyIndex,
                biome,
                slot,
                seed,
                id,
                reactionHash));
        }

        return result;
    }

    /// <summary>
    /// Создаёт локальный экземпляр поселения для посадочного участка поверхности.
    /// </summary>
    /// <remarks>
    /// Отличается от <see cref="GenerateForBody"/> только входом: мировые индексы не нужны,
    /// размещение на участке задаёт <c>SurfaceSettlementPlanner</c>. Орбитальные, астероидные
    /// и летающие города исключены — это наземный контакт. Тип выбирается среди совместимых
    /// с биомом и наличием жизни; <paramref name="preferredKind"/> задаёт желаемый уровень
    /// (племена/город/купол/руины), но при несовместимости берётся любой подходящий.
    /// Результат детерминирован от <paramref name="seed"/> и условий тела.
    /// </remarks>
    /// <param name="biome">Тип планеты (биом).</param>
    /// <param name="hasLife">Есть ли на планете жизнь.</param>
    /// <param name="hasAsteroidBelt">Есть ли пояс астероидов (для совместимости каталога).</param>
    /// <param name="seed">Детерминированный сид поселения и реакции.</param>
    /// <param name="slot">Номер слота на участке.</param>
    /// <param name="preferredKind">Предпочтительный тип поселения.</param>
    /// <returns>Экземпляр поселения или <see langword="null"/>, если нет совместимого типа.</returns>
    public static SettlementInstance? CreateSurfaceSite(
        PlanetType biome,
        bool hasLife,
        bool hasAsteroidBelt,
        ulong seed,
        int slot = 0,
        SettlementKind? preferredKind = null)
    {
        if (slot < 0 || !EnvironmentTable.IsLandable(biome))
        {
            return null;
        }

        SettlementKindDefinition? definition = PickSurfaceDefinition(
            seed,
            biome,
            hasLife,
            hasAsteroidBelt,
            preferredKind);
        if (definition is null)
        {
            return null;
        }

        ulong reactionHash = PlanetsExtraSeeds.For(
            seed,
            PlanetsExtraDomain.Settlement,
            0UL,
            PlanetsExtraSeeds.PurposeSettlementReaction,
            slot);
        ulong id = PlanetsExtraSeeds.For(
            seed,
            PlanetsExtraDomain.Settlement,
            0UL,
            PlanetsExtraSeeds.PurposeSettlementIdentity,
            slot);
        return CreateInstance(definition, 0, 0, 0, biome, slot, seed, id, reactionHash);
    }

    /// <summary>Проверяет совместимость типа поселения с условиями тела.</summary>
    /// <param name="definition">Описание типа поселения.</param>
    /// <param name="biome">Тип планеты.</param>
    /// <param name="hasLife">Есть ли жизнь.</param>
    /// <param name="hasAsteroidBelt">Есть ли пояс астероидов.</param>
    public static bool IsCompatible(
        SettlementKindDefinition definition,
        PlanetType biome,
        bool hasLife,
        bool hasAsteroidBelt)
    {
        if (definition.RequiresGasGiant)
        {
            return biome == PlanetType.GasGiant;
        }

        if (definition.RequiresAsteroidBelt)
        {
            return hasAsteroidBelt;
        }

        if (definition.IsOrbital)
        {
            return true;
        }

        if (!EnvironmentTable.IsLandable(biome))
        {
            return false;
        }

        if (definition.CompatibleBiomes.Count > 0 && !ContainsBiome(definition, biome))
        {
            return false;
        }

        if (definition.RequiresLife && !hasLife)
        {
            return false;
        }

        return true;
    }

    /// <summary>Возвращает диапазон населения для технологического уровня.</summary>
    /// <param name="techLevel">Технологический уровень.</param>
    public static (long Min, long Max) PopulationBand(SettlementTechLevel techLevel) => techLevel switch
    {
        SettlementTechLevel.Stone => (50L, 50_000L),
        SettlementTechLevel.Bronze => (1_000L, 200_000L),
        SettlementTechLevel.Industrial => (20_000L, 10_000_000L),
        SettlementTechLevel.Information => (100_000L, 500_000_000L),
        SettlementTechLevel.Interplanetary => (5_000_000L, 5_000_000_000L),
        SettlementTechLevel.Stellar => (100_000_000L, 100_000_000_000L),
        SettlementTechLevel.Architect => (500_000_000L, 2_000_000_000_000L),
        _ => (50L, 50_000L),
    };

    private static SettlementKindDefinition? PickSurfaceDefinition(
        ulong seed,
        PlanetType biome,
        bool hasLife,
        bool hasAsteroidBelt,
        SettlementKind? preferredKind)
    {
        int totalWeight = 0;
        for (int i = 0; i < SettlementCatalog.Kinds.Count; i++)
        {
            SettlementKindDefinition definition = SettlementCatalog.Kinds[i];
            if (IsSurfaceSettlement(definition)
                && (!preferredKind.HasValue || definition.Kind == preferredKind.Value)
                && IsCompatible(definition, biome, hasLife, hasAsteroidBelt))
            {
                totalWeight += definition.Weight;
            }
        }

        if (totalWeight <= 0)
        {
            return preferredKind.HasValue
                ? PickSurfaceDefinition(seed, biome, hasLife, hasAsteroidBelt, null)
                : null;
        }

        int roll = (int)(seed % (ulong)totalWeight);
        for (int i = 0; i < SettlementCatalog.Kinds.Count; i++)
        {
            SettlementKindDefinition definition = SettlementCatalog.Kinds[i];
            if (!IsSurfaceSettlement(definition)
                || (preferredKind.HasValue && definition.Kind != preferredKind.Value)
                || !IsCompatible(definition, biome, hasLife, hasAsteroidBelt))
            {
                continue;
            }

            roll -= definition.Weight;
            if (roll < 0)
            {
                return definition;
            }
        }

        return null;
    }

    private static bool IsSurfaceSettlement(SettlementKindDefinition definition)
        => !definition.IsOrbital && !definition.RequiresGasGiant && !definition.RequiresAsteroidBelt;

    private static bool ContainsBiome(SettlementKindDefinition definition, PlanetType biome)
    {
        for (int i = 0; i < definition.CompatibleBiomes.Count; i++)
        {
            if (definition.CompatibleBiomes[i] == biome)
            {
                return true;
            }
        }

        return false;
    }

    private static SettlementKindDefinition? PickWeighted(
        ulong hash,
        PlanetType biome,
        bool hasLife,
        bool hasAsteroidBelt,
        IReadOnlyList<SettlementInstance> existing)
    {
        int totalWeight = 0;
        for (int i = 0; i < SettlementCatalog.Kinds.Count; i++)
        {
            SettlementKindDefinition definition = SettlementCatalog.Kinds[i];
            if (IsCompatible(definition, biome, hasLife, hasAsteroidBelt) &&
                !ContainsType(existing, definition.Id))
            {
                totalWeight += definition.Weight;
            }
        }

        if (totalWeight <= 0)
        {
            return null;
        }

        int roll = (int)(hash % (ulong)totalWeight);
        for (int i = 0; i < SettlementCatalog.Kinds.Count; i++)
        {
            SettlementKindDefinition definition = SettlementCatalog.Kinds[i];
            if (!IsCompatible(definition, biome, hasLife, hasAsteroidBelt) ||
                ContainsType(existing, definition.Id))
            {
                continue;
            }

            roll -= definition.Weight;
            if (roll < 0)
            {
                return definition;
            }
        }

        return null;
    }

    private static bool ContainsType(IReadOnlyList<SettlementInstance> existing, string typeId)
    {
        for (int i = 0; i < existing.Count; i++)
        {
            if (string.Equals(existing[i].TypeId, typeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static SettlementInstance CreateInstance(
        SettlementKindDefinition definition,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        PlanetType biome,
        int slot,
        ulong seed,
        ulong id,
        ulong reactionHash)
    {
        var random = new DeterministicRandom(seed);
        string designation = CreateDesignation(random);
        string name = string.Format(
            CultureInfo.InvariantCulture,
            definition.NamePatterns[random.NextInt(definition.NamePatterns.Count)],
            designation);
        string description = definition.Descriptions[random.NextInt(definition.Descriptions.Count)];

        int techSpan = ((int)definition.MaxTechLevel - (int)definition.MinTechLevel) + 1;
        SettlementTechLevel techLevel = (SettlementTechLevel)(
            (int)definition.MinTechLevel + random.NextInt(techSpan));
        SettlementCulture culture = definition.Cultures[random.NextInt(definition.Cultures.Count)];
        long population = PickPopulation(definition, techLevel, random);
        EconomyType economy = PickEconomy(definition.Kind, culture);

        string languageName = Capitalize(GenerateWord(random, 2, 3) + SettlementCatalog.Endings[
            random.NextInt(SettlementCatalog.Endings.Count)]);
        string greeting = GenerateWord(random, 2, 3);
        string greetingTranslation = SettlementCatalog.Greetings[
            random.NextInt(SettlementCatalog.Greetings.Count)];
        string socialNetworkName = GenerateSocialNetworkName(random);
        string socialPurpose = SettlementCatalog.SocialPurposes[
            random.NextInt(SettlementCatalog.SocialPurposes.Count)];

        bool orbital = definition.IsOrbital;
        double latitudeDeg = 0.0;
        double longitudeDeg = 0.0;
        Vector3D direction = Vector3D.Zero;
        double orbitRadiusKm = 0.0;
        if (orbital)
        {
            orbitRadiusKm = Math.Round(
                random.NextDouble(MinOrbitRadiusKm, MaxOrbitRadiusKm),
                1);
        }
        else
        {
            // Координаты на сетке 0.5°: для наземных поселений — поверхность, для летающих — проекция
            // на верхнюю кромку облаков газового гиганта.
            latitudeDeg = random.NextInt(-180, 181) * StructureGenerator.GridStepDeg;
            longitudeDeg = random.NextInt(-360, 361) * StructureGenerator.GridStepDeg;
            direction = StructureGenerator.DirectionFrom(latitudeDeg, longitudeDeg);
        }

        SettlementReactionKind reactionKind = PickReactionKind(techLevel, culture, economy, reactionHash);
        SettlementReactionDefinition reaction = SettlementCatalog.GetReaction(reactionKind);
        IReadOnlyList<SettlementReactionLine> lines = BuildReactionLines(
            reaction,
            name,
            socialNetworkName,
            reactionHash);

        return new SettlementInstance
        {
            Id = id,
            Seed = seed,
            TypeId = definition.Id,
            Name = name,
            Description = description,
            Kind = definition.Kind,
            TechLevel = techLevel,
            Culture = culture,
            CultureName = SettlementCatalog.CultureDisplayName(culture),
            Economy = economy,
            Population = population,
            LanguageName = languageName,
            LanguageGreeting = greeting,
            LanguageGreetingTranslation = greetingTranslation,
            SocialNetworkName = socialNetworkName,
            SocialNetworkPurpose = socialPurpose,
            ReactionKind = reaction.Kind,
            Disposition = reaction.Disposition,
            ReputationDeltaHint = Math.Clamp(reaction.ReputationDeltaHint, -1000, 1000),
            ReactionLines = lines,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = bodyIndex,
            Biome = biome,
            SiteIndex = slot,
            IsRuin = definition.IsRuin,
            IsOrbital = orbital,
            LatitudeDeg = latitudeDeg,
            LongitudeDeg = longitudeDeg,
            Direction = direction,
            OrbitRadiusKm = orbitRadiusKm,
        };
    }

    private static long PickPopulation(
        SettlementKindDefinition definition,
        SettlementTechLevel techLevel,
        DeterministicRandom random)
    {
        if (definition.IsRuin)
        {
            return 0;
        }

        (long bandMin, long bandMax) = PopulationBand(techLevel);
        long low = Math.Max(definition.MinPopulation, bandMin);
        long high = Math.Min(definition.MaxPopulation, bandMax);
        if (high < low)
        {
            // Каталог подобран так, чтобы пересечение было непустым; запасной путь — население по типу.
            low = definition.MinPopulation;
            high = definition.MaxPopulation;
        }

        return random.NextLong(low, high + 1);
    }

    private static EconomyType PickEconomy(SettlementKind kind, SettlementCulture culture)
    {
        return kind switch
        {
            SettlementKind.Tribal => EconomyType.Agricultural,
            SettlementKind.ModernCity => culture switch
            {
                SettlementCulture.Guild or SettlementCulture.Corporate => EconomyType.Industrial,
                SettlementCulture.Theocracy => EconomyType.Religious,
                SettlementCulture.Caste => EconomyType.Agricultural,
                _ => EconomyType.Technocratic,
            },
            SettlementKind.SpacerMegacity => culture switch
            {
                SettlementCulture.Corporate or SettlementCulture.Guild => EconomyType.Industrial,
                SettlementCulture.Caste => EconomyType.Military,
                _ => EconomyType.Technocratic,
            },
            SettlementKind.DomeHabitat => culture switch
            {
                SettlementCulture.Guild => EconomyType.Industrial,
                SettlementCulture.Nomadic => EconomyType.Agricultural,
                _ => EconomyType.Technocratic,
            },
            SettlementKind.FloatingCity => culture switch
            {
                SettlementCulture.Caste => EconomyType.Military,
                SettlementCulture.Theocracy => EconomyType.Religious,
                SettlementCulture.Guild or SettlementCulture.Corporate => EconomyType.Industrial,
                _ => EconomyType.Technocratic,
            },
            SettlementKind.OrbitalColony => culture switch
            {
                SettlementCulture.Guild => EconomyType.Industrial,
                SettlementCulture.Caste => EconomyType.Military,
                _ => EconomyType.Technocratic,
            },
            SettlementKind.AsteroidColony => culture == SettlementCulture.Nomadic
                ? EconomyType.Pirate
                : EconomyType.Industrial,
            SettlementKind.RuinedSettlement => culture switch
            {
                SettlementCulture.Caste => EconomyType.Military,
                SettlementCulture.Corporate or SettlementCulture.Guild => EconomyType.Industrial,
                SettlementCulture.Theocracy => EconomyType.Religious,
                SettlementCulture.Nomadic => EconomyType.Pirate,
                _ => EconomyType.Technocratic,
            },
            _ => EconomyType.Technocratic,
        };
    }

    private static SettlementReactionKind PickReactionKind(
        SettlementTechLevel techLevel,
        SettlementCulture culture,
        EconomyType economy,
        ulong reactionHash)
    {
        if ((int)techLevel <= (int)SettlementTechLevel.Bronze)
        {
            return SettlementReactionKind.Primitives;
        }

        var allowed = new List<SettlementReactionKind>();
        if (techLevel >= SettlementTechLevel.Information)
        {
            allowed.Add(SettlementReactionKind.AwedNatives);
        }

        if (economy == EconomyType.Military || culture == SettlementCulture.Caste)
        {
            allowed.Add(SettlementReactionKind.MilitaryAlarm);
        }

        if (economy is EconomyType.Industrial or EconomyType.Agricultural or EconomyType.Technocratic)
        {
            allowed.Add(SettlementReactionKind.Traders);
        }

        if (techLevel >= SettlementTechLevel.Information &&
            culture is SettlementCulture.Guild or SettlementCulture.Corporate or SettlementCulture.Collective)
        {
            allowed.Add(SettlementReactionKind.Scientists);
        }

        if (culture == SettlementCulture.Theocracy)
        {
            allowed.Add(SettlementReactionKind.Pilgrims);
        }

        if (economy == EconomyType.Pirate || culture == SettlementCulture.Nomadic)
        {
            allowed.Add(SettlementReactionKind.Smugglers);
        }

        if (economy != EconomyType.Pirate)
        {
            allowed.Add(SettlementReactionKind.Bureaucrats);
        }

        if (allowed.Count == 0)
        {
            allowed.Add(SettlementReactionKind.Bureaucrats);
        }

        return allowed[(int)(reactionHash % (ulong)allowed.Count)];
    }

    private static IReadOnlyList<SettlementReactionLine> BuildReactionLines(
        SettlementReactionDefinition reaction,
        string settlementName,
        string socialNetworkName,
        ulong reactionHash)
    {
        int available = reaction.Lines.Count;
        if (available == 0)
        {
            return [];
        }

        int count = Math.Min(available, 2 + (int)((reactionHash >> 8) % 3UL));
        int start = (int)((reactionHash >> 16) % (ulong)available);
        var lines = new List<SettlementReactionLine>(count);
        for (int i = 0; i < count; i++)
        {
            SettlementReactionLine source = reaction.Lines[(start + i) % available];
            lines.Add(new SettlementReactionLine
            {
                SpeakerRole = source.SpeakerRole,
                Tone = source.Tone,
                Text = string.Format(CultureInfo.InvariantCulture, source.Text, socialNetworkName, settlementName),
            });
        }

        return lines;
    }

    private static string GenerateSocialNetworkName(DeterministicRandom random)
    {
        string stem = SettlementCatalog.SocialStems[random.NextInt(SettlementCatalog.SocialStems.Count)];
        string suffix = SettlementCatalog.SocialSuffixes[random.NextInt(SettlementCatalog.SocialSuffixes.Count)];
        string format = SettlementCatalog.SocialFormats[random.NextInt(SettlementCatalog.SocialFormats.Count)];
        return string.Format(CultureInfo.InvariantCulture, format, stem, suffix);
    }

    private static string GenerateWord(DeterministicRandom random, int minSyllables, int maxSyllables)
    {
        int count = random.NextInt(minSyllables, maxSyllables + 1);
        var builder = new StringBuilder(count * 2);
        for (int i = 0; i < count; i++)
        {
            builder.Append(SettlementCatalog.Consonants[random.NextInt(SettlementCatalog.Consonants.Count)]);
            builder.Append(SettlementCatalog.Vowels[random.NextInt(SettlementCatalog.Vowels.Count)]);
        }

        return builder.ToString();
    }

    private static string Capitalize(string word)
    {
        if (string.IsNullOrEmpty(word))
        {
            return word;
        }

        return char.ToUpperInvariant(word[0]) + word.Substring(1);
    }

    private static string CreateDesignation(DeterministicRandom random)
    {
        char letter = DesignationLetters[random.NextInt(DesignationLetters.Length)];
        int number = random.NextInt(DesignationMin, DesignationMaxExclusive);
        return string.Create(CultureInfo.InvariantCulture, $"{letter}-{number:000}");
    }

    private static StarSystemData ResolveSystem(ulong worldSeed, int galaxyIndex, int systemIndex)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
        if (systemIndex < 0 || systemIndex >= galaxy.StarCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(systemIndex),
                systemIndex,
                $"Индекс системы должен быть в диапазоне 0–{galaxy.StarCount - 1}.");
        }

        return StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
    }

    private static void RequireIndices(int galaxyIndex, int systemIndex, int bodyIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex > PlanemoGenerator.MaxGalaxyIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(galaxyIndex),
                galaxyIndex,
                $"Индекс галактики должен быть в диапазоне 0–{PlanemoGenerator.MaxGalaxyIndex}.");
        }

        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(systemIndex),
                systemIndex,
                "Индекс системы не может быть отрицательным.");
        }

        if (bodyIndex < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bodyIndex),
                bodyIndex,
                "Индекс тела не может быть отрицательным.");
        }
    }
}