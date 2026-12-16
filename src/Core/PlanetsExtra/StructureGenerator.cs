using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Детерминированный генератор структур и руин на поверхности планеты.
/// </summary>
/// <remarks>
/// <para>
/// Генерация stateless и зависит только от <c>(worldSeed, galaxyIndex, systemIndex, bodyIndex)</c>,
/// биома планеты, настроек <see cref="PlanetsExtraConfig"/> и каталога <see cref="StructureCatalog"/>.
/// Позиции лежат на сетке 0.5° и совместимы с посадочной сеткой, высота вычисляется через
/// <c>PlanetTerrain</c>. Никакие существующие генераторы мира не вызываются на запись.
/// </para>
/// <para>
/// Лут минеральных структур берётся из таблицы биомных ресурсов
/// (<c>BiomeResourceTable.RollNode</c>), поэтому находка соответствует биому планеты.
/// </para>
/// </remarks>
public static class StructureGenerator
{
    private const string DesignationLetters = "АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЭЮЯ";
    private const int DesignationMin = 100;
    private const int DesignationMaxExclusive = 1000;

    /// <summary>Минимальный шаг координатной сетки, градусы.</summary>
    public const double GridStepDeg = 0.5;

    /// <summary>
    /// Генерирует структуры для конкретной планеты, читая её тип из существующих генераторов
    /// (только чтение, состояние мира не меняется).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="bodyIndex">Индекс планеты в системе.</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Список структур (пустой для газового гиганта и при нулевых шансах).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<StructureInstance> GenerateForPlanet(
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
        return GenerateForBody(worldSeed, galaxyIndex, systemIndex, bodyIndex, planet.Type, effective);
    }

    /// <summary>
    /// Генерирует структуры для тела с явно заданным биомом (без обращения к генератору планет).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="bodyIndex">Индекс тела в системе (неотрицательный).</param>
    /// <param name="biome">Тип планеты (биом).</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Список структур; пустой, если биом не сажаемый (газовый гигант).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<StructureInstance> GenerateForBody(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        PlanetType biome,
        PlanetsExtraConfig? config = null)
    {
        PlanetsExtraConfig effective = config ?? PlanetsExtraConfig.Default;
        effective.Validate();
        RequireIndices(galaxyIndex, systemIndex, bodyIndex);
        var result = new List<StructureInstance>();
        if (!EnvironmentTable.IsLandable(biome) ||
            effective.MaxStructuresPerBody <= 0 ||
            effective.StructureChanceBasisPoints <= 0)
        {
            return result;
        }

        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong key = PlanetsExtraSeeds.PackBody(galaxyIndex, systemIndex, bodyIndex);
        for (int slot = 0; slot < effective.MaxStructuresPerBody; slot++)
        {
            int baseChance = effective.StructureChanceBasisPoints;
            int chance = slot == 0 || baseChance >= 10000 ? baseChance : baseChance / (4 * slot);
            if (chance <= 0)
            {
                continue;
            }

            ulong spawnHash = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Structure,
                key,
                PlanetsExtraSeeds.PurposeStructureSpawn,
                slot);
            if (PlanetsExtraSeeds.BasisPoints(spawnHash) >= chance)
            {
                continue;
            }

            ulong pickHash = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Structure,
                key,
                PlanetsExtraSeeds.PurposeStructurePick,
                slot);
            StructureDefinition? definition = PickWeighted(pickHash, biome, result);
            if (definition is null)
            {
                continue;
            }

            ulong seed = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Structure,
                key,
                PlanetsExtraSeeds.PurposeStructureInstanceSeed,
                slot);
            ulong id = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Structure,
                key,
                PlanetsExtraSeeds.PurposeStructureIdentity,
                slot);
            result.Add(CreateInstance(definition, galaxyIndex, systemIndex, bodyIndex, biome, slot, seed, id));
        }

        return result;
    }

    /// <summary>
    /// Создаёт локальный экземпляр структуры для посадочного участка поверхности без мировых индексов.
    /// </summary>
    /// <remarks>
    /// Используется представлением поверхности: возвращает полноценный <see cref="StructureInstance"/>
    /// из того же каталога и с тем же лутом, что и <see cref="GenerateForBody"/>, но координаты
    /// (широта/долгота/направление) не участвуют в размещении на участке — их задаёт
    /// <c>SurfaceSettlementPlanner</c>. Результат детерминирован от <paramref name="seed"/>,
    /// биома и необязательного предпочтительного типа.
    /// </remarks>
    /// <param name="biome">Тип планеты (биом).</param>
    /// <param name="seed">Детерминированный сид находки.</param>
    /// <param name="slot">Номер слота на участке (влияет на лут и обозначение).</param>
    /// <param name="preferredKind">Предпочтительный тип (например, заледеневшая руина на льду).</param>
    /// <returns>Экземпляр структуры или <see langword="null"/> для несажаемого биома.</returns>
    public static StructureInstance? CreateSurfaceSite(
        PlanetType biome,
        ulong seed,
        int slot = 0,
        StructureKind? preferredKind = null)
    {
        if (!EnvironmentTable.IsLandable(biome) || slot < 0)
        {
            return null;
        }

        StructureDefinition? definition = PickSurfaceDefinition(seed, biome, preferredKind);
        if (definition is null)
        {
            return null;
        }

        ulong id = PlanetsExtraSeeds.For(
            seed,
            PlanetsExtraDomain.Structure,
            0UL,
            PlanetsExtraSeeds.PurposeStructureIdentity,
            slot);
        return CreateInstance(definition, 0, 0, 0, biome, slot, seed, id);
    }

    /// <summary>Возвращает единичное направление от центра планеты по широте и долготе.</summary>
    /// <param name="latitudeDeg">Широта, градусы.</param>
    /// <param name="longitudeDeg">Долгота, градусы.</param>
    public static Vector3D DirectionFrom(double latitudeDeg, double longitudeDeg)
    {
        double latitude = latitudeDeg * (Math.PI / 180.0);
        double longitude = longitudeDeg * (Math.PI / 180.0);
        double cosLatitude = Math.Cos(latitude);
        return new Vector3D(
            cosLatitude * Math.Cos(longitude),
            cosLatitude * Math.Sin(longitude),
            Math.Sin(latitude));
    }

    private static StructureDefinition? PickSurfaceDefinition(
        ulong seed,
        PlanetType biome,
        StructureKind? preferredKind)
    {
        int totalWeight = 0;
        for (int i = 0; i < StructureCatalog.Structures.Count; i++)
        {
            StructureDefinition definition = StructureCatalog.Structures[i];
            if (StructureCatalog.SupportsBiome(definition, biome)
                && (!preferredKind.HasValue || definition.Kind == preferredKind.Value))
            {
                totalWeight += definition.Weight;
            }
        }

        if (totalWeight <= 0)
        {
            return preferredKind.HasValue
                ? PickSurfaceDefinition(seed, biome, null)
                : null;
        }

        int roll = (int)(seed % (ulong)totalWeight);
        for (int i = 0; i < StructureCatalog.Structures.Count; i++)
        {
            StructureDefinition definition = StructureCatalog.Structures[i];
            if (!StructureCatalog.SupportsBiome(definition, biome)
                || (preferredKind.HasValue && definition.Kind != preferredKind.Value))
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

    private static StructureDefinition? PickWeighted(
        ulong hash,
        PlanetType biome,
        IReadOnlyList<StructureInstance> existing)
    {
        int totalWeight = 0;
        for (int i = 0; i < StructureCatalog.Structures.Count; i++)
        {
            StructureDefinition definition = StructureCatalog.Structures[i];
            if (StructureCatalog.SupportsBiome(definition, biome) && !ContainsType(existing, definition.Id))
            {
                totalWeight += definition.Weight;
            }
        }

        if (totalWeight <= 0)
        {
            return null;
        }

        int roll = (int)(hash % (ulong)totalWeight);
        for (int i = 0; i < StructureCatalog.Structures.Count; i++)
        {
            StructureDefinition definition = StructureCatalog.Structures[i];
            if (!StructureCatalog.SupportsBiome(definition, biome) || ContainsType(existing, definition.Id))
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

    private static bool ContainsType(IReadOnlyList<StructureInstance> existing, string typeId)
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

    private static StructureInstance CreateInstance(
        StructureDefinition definition,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        PlanetType biome,
        int slot,
        ulong seed,
        ulong id)
    {
        var random = new DeterministicRandom(seed);
        string designation = CreateDesignation(random);
        string namePattern = definition.NamePatterns[random.NextInt(definition.NamePatterns.Count)];
        string name = string.Format(CultureInfo.InvariantCulture, namePattern, designation);
        string description = definition.Descriptions[random.NextInt(definition.Descriptions.Count)];
        string story = definition.Stories[random.NextInt(definition.Stories.Count)];
        StructureCondition condition = definition.Conditions[random.NextInt(definition.Conditions.Count)];

        int latitudeKey = random.NextInt(-180, 181);
        int longitudeKey = random.NextInt(-360, 361);
        double latitudeDeg = latitudeKey * GridStepDeg;
        double longitudeDeg = longitudeKey * GridStepDeg;
        Vector3D direction = DirectionFrom(latitudeDeg, longitudeDeg);

        double radiusMeters = Math.Round(
            random.NextDouble(definition.MinFootprintMeters, definition.MaxFootprintMeters),
            1);
        double heightMeters = Math.Round(
            random.NextDouble(definition.MinHeightMeters, definition.MaxHeightMeters),
            1);
        int researchValue = random.NextInt(definition.MinResearchValue, definition.MaxResearchValue + 1);

        (int lootItemId, int lootQuantity) = ResolveLoot(definition.LootKind, biome, seed, slot, random);
        IReadOnlyList<string> lootTexts = StructureCatalog.GetLootTexts(definition.LootKind);
        string lootText = string.Format(
            CultureInfo.InvariantCulture,
            lootTexts[random.NextInt(lootTexts.Count)],
            name);

        return new StructureInstance
        {
            Id = id,
            Seed = seed,
            TypeId = definition.Id,
            Name = name,
            Description = description,
            Story = story,
            Kind = definition.Kind,
            Condition = condition,
            Hazards = definition.Hazards,
            LootKind = definition.LootKind,
            LootItemId = lootItemId,
            LootQuantity = lootQuantity,
            LootText = lootText,
            ResearchValue = researchValue,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = bodyIndex,
            Biome = biome,
            SiteIndex = slot,
            LatitudeDeg = latitudeDeg,
            LongitudeDeg = longitudeDeg,
            Direction = direction,
            RadiusMeters = radiusMeters,
            HeightMeters = heightMeters,
        };
    }

    private static (int ItemId, int Quantity) ResolveLoot(
        StructureLootKind lootKind,
        PlanetType biome,
        ulong seed,
        int slot,
        DeterministicRandom random)
    {
        switch (lootKind)
        {
            case StructureLootKind.Scrap:
                return (ItemDefs.IronOreId, random.NextInt(8, 41));
            case StructureLootKind.Minerals:
            {
                BiomeResourceRoll? roll = BiomeResourceTable.RollNode(biome, seed, slot);
                if (roll is null)
                {
                    return (ItemDefs.IronOreId, random.NextInt(5, 16));
                }

                return (roll.ItemId, roll.Amount * random.NextInt(2, 6));
            }

            case StructureLootKind.ScienceData:
                return (0, random.NextInt(1, 4));
            case StructureLootKind.Artifacts:
                return (0, random.NextInt(1, 3));
            case StructureLootKind.Supplies:
            {
                int[] supplies = [ItemDefs.WaterId, ItemDefs.PlantFoodId, ItemDefs.OxygenCartridgeId];
                return (supplies[random.NextInt(supplies.Length)], random.NextInt(4, 21));
            }

            default:
                return (0, 0);
        }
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