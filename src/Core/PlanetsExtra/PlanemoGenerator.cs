using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Детерминированный генератор планет-сирот (планемо) по сиду мира, галактике и системе.
/// </summary>
/// <remarks>
/// <para>
/// Генерация полностью stateless и зависит только от <c>(worldSeed, galaxyIndex, systemIndex)</c>,
/// настроек <see cref="PlanetsExtraConfig"/> и каталога <see cref="PlanemoCatalog"/>. Она не использует
/// системный ГПСЧ, часы, <c>Guid</c>, строковые хеши .NET и тригонометрию: направления в пространстве
/// получаются детерминированным отбором точек в кубе, поэтому результат воспроизводим на любой платформе.
/// </para>
/// <para>
/// Порядок вывода <see cref="GenerateSystem"/>: сначала объекты окраины системы по слотам 0..N,
/// затем объекты межзвёздного дрейфа по слотам 0..M. Идентификаторы стабильны и не зависят от порядка вызовов.
/// </para>
/// <para>
/// Итог 50/50-броска определяется независимым хешем: при <see cref="PlanetsExtraConfig.PayloadChanceBasisPoints"/>
/// = 5000 объект получает полезную награду из <see cref="PlanemoCatalog.PayloadRewards"/> либо пустышку
/// (с возможной дополнительной опасностью) из <see cref="PlanemoCatalog.EmptyRewards"/>.
/// </para>
/// </remarks>
public static class PlanemoGenerator
{
    /// <summary>Максимальный индекс галактики (0–255).</summary>
    public const int MaxGalaxyIndex = 255;

    /// <summary>Минимальное расстояние от барицентра системы для объекта на окраине, AU (за поясом планет).</summary>
    public const double OutskirtsMinDistanceAu = 40.5;

    /// <summary>Максимальное расстояние от барицентра системы для объекта на окраине, AU.</summary>
    public const double OutskirtsMaxDistanceAu = 90.0;

    /// <summary>Минимальное расстояние от барицентра системы для межзвёздного дрейфа рядом с системой, AU.</summary>
    public const double InterstellarMinDistanceAu = 180.0;

    /// <summary>Максимальное расстояние от барицентра системы для межзвёздного дрейфа рядом с системой, AU.</summary>
    public const double InterstellarMaxDistanceAu = 520.0;

    /// <summary>Минимальная физическая скорость дрейфа на окраине системы, км/с.</summary>
    public const double OutskirtsMinDriftKmPerSecond = 0.2;

    /// <summary>Максимальная физическая скорость дрейфа на окраине системы, км/с.</summary>
    public const double OutskirtsMaxDriftKmPerSecond = 3.0;

    /// <summary>Минимальная физическая скорость межзвёздного дрейфа, км/с.</summary>
    public const double InterstellarMinDriftKmPerSecond = 1.0;

    /// <summary>Максимальная физическая скорость межзвёздного дрейфа, км/с.</summary>
    public const double InterstellarMaxDriftKmPerSecond = 8.0;

    private const int InterstellarSlotOffset = 1000;
    private const int DesignationMin = 100;
    private const int DesignationMaxExclusive = 1000;
    private const string DesignationLetters = "АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЭЮЯ";

    /// <summary>
    /// Генерирует все планеты-сироты, привязанные к системе: окраину и межзвёздный дрейф.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики (неотрицательный).</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — <see cref="PlanetsExtraConfig.Default"/>.</param>
    /// <returns>Упорядоченный список объектов (может быть пустым).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<PlanemoInstance> GenerateSystem(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        PlanetsExtraConfig? config = null)
    {
        PlanetsExtraConfig effective = config ?? PlanetsExtraConfig.Default;
        effective.Validate();
        RequireLocation(galaxyIndex, systemIndex);
        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong key = PlanetsExtraSeeds.PackSystem(galaxyIndex, systemIndex);
        var result = new List<PlanemoInstance>();
        AddAnchor(result, root, key, galaxyIndex, systemIndex, effective, PlanemoAnchor.SystemOutskirts);
        AddAnchor(result, root, key, galaxyIndex, systemIndex, effective, PlanemoAnchor.InterstellarDrift);
        return result;
    }

    /// <summary>
    /// Генерирует только планеты-сироты на окраине системы.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<PlanemoInstance> GenerateOutskirts(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        PlanetsExtraConfig? config = null)
    {
        PlanetsExtraConfig effective = config ?? PlanetsExtraConfig.Default;
        effective.Validate();
        RequireLocation(galaxyIndex, systemIndex);
        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong key = PlanetsExtraSeeds.PackSystem(galaxyIndex, systemIndex);
        var result = new List<PlanemoInstance>();
        AddAnchor(result, root, key, galaxyIndex, systemIndex, effective, PlanemoAnchor.SystemOutskirts);
        return result;
    }

    /// <summary>
    /// Генерирует только планеты-сироты в межзвёздном дрейфе рядом с системой.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<PlanemoInstance> GenerateInterstellar(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        PlanetsExtraConfig? config = null)
    {
        PlanetsExtraConfig effective = config ?? PlanetsExtraConfig.Default;
        effective.Validate();
        RequireLocation(galaxyIndex, systemIndex);
        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong key = PlanetsExtraSeeds.PackSystem(galaxyIndex, systemIndex);
        var result = new List<PlanemoInstance>();
        AddAnchor(result, root, key, galaxyIndex, systemIndex, effective, PlanemoAnchor.InterstellarDrift);
        return result;
    }

    private static void AddAnchor(
        List<PlanemoInstance> result,
        ulong root,
        ulong key,
        int galaxyIndex,
        int systemIndex,
        PlanetsExtraConfig config,
        PlanemoAnchor anchor)
    {
        bool interstellar = anchor == PlanemoAnchor.InterstellarDrift;
        int configuredMax = interstellar ? config.MaxPlanemosInterstellar : config.MaxPlanemosOnOutskirts;
        int chanceBase = interstellar
            ? config.PlanemoInterstellarChanceBasisPoints
            : config.PlanemoOutskirtsChanceBasisPoints;
        int remainingTotal = config.MaxPlanemosTotalPerSystem - result.Count;
        int maxSlots = Math.Min(configuredMax, remainingTotal);
        if (maxSlots <= 0 || chanceBase <= 0)
        {
            return;
        }

        int indexOffset = interstellar ? InterstellarSlotOffset : 0;
        for (int slot = 0; slot < maxSlots; slot++)
        {
            // Первый слот использует полный шанс, последующие — дробный, чтобы вторая находка была исключением.
            // При шансе 100 % слоты заполняются полностью (удобно для тестов и «гарантированных» зон).
            int chance = slot == 0 || chanceBase >= 10000 ? chanceBase : chanceBase / (4 * slot);
            if (chance <= 0)
            {
                continue;
            }

            int index = slot + indexOffset;
            ulong spawnHash = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Planemo,
                key,
                PlanetsExtraSeeds.PurposePlanemoSpawn,
                index);
            if (PlanetsExtraSeeds.BasisPoints(spawnHash) >= chance)
            {
                continue;
            }

            ulong pickHash = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Planemo,
                key,
                PlanetsExtraSeeds.PurposePlanemoPick,
                index);
            PlanemoDefinition? definition = PickWeightedPlanemo(pickHash, interstellar, result);
            if (definition is null)
            {
                continue;
            }

            ulong seed = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Planemo,
                key,
                PlanetsExtraSeeds.PurposePlanemoInstanceSeed,
                index);
            ulong id = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Planemo,
                key,
                PlanetsExtraSeeds.PurposePlanemoIdentity,
                index);
            ulong lootRoll = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Planemo,
                key,
                PlanetsExtraSeeds.PurposePlanemoLootRoll,
                index);
            ulong lootPick = PlanetsExtraSeeds.For(
                root,
                PlanetsExtraDomain.Planemo,
                key,
                PlanetsExtraSeeds.PurposePlanemoLootPick,
                index);
            result.Add(CreateInstance(
                definition,
                anchor,
                galaxyIndex,
                systemIndex,
                slot,
                seed,
                id,
                lootRoll,
                lootPick,
                config));
        }
    }

    private static PlanemoDefinition? PickWeightedPlanemo(
        ulong hash,
        bool interstellar,
        IReadOnlyList<PlanemoInstance> existing)
    {
        int totalWeight = 0;
        for (int i = 0; i < PlanemoCatalog.Planemos.Count; i++)
        {
            PlanemoDefinition definition = PlanemoCatalog.Planemos[i];
            if (!SupportsAnchor(definition, interstellar) || ContainsType(existing, definition.Id))
            {
                continue;
            }

            totalWeight += PlanemoCatalog.WeightOf(definition.Rarity);
        }

        if (totalWeight <= 0)
        {
            return null;
        }

        int roll = (int)(hash % (ulong)totalWeight);
        for (int i = 0; i < PlanemoCatalog.Planemos.Count; i++)
        {
            PlanemoDefinition definition = PlanemoCatalog.Planemos[i];
            if (!SupportsAnchor(definition, interstellar) || ContainsType(existing, definition.Id))
            {
                continue;
            }

            roll -= PlanemoCatalog.WeightOf(definition.Rarity);
            if (roll < 0)
            {
                return definition;
            }
        }

        return null;
    }

    private static bool SupportsAnchor(PlanemoDefinition definition, bool interstellar)
        => interstellar ? definition.AllowsInterstellar : definition.AllowsOutskirts;

    private static bool ContainsType(IReadOnlyList<PlanemoInstance> existing, string typeId)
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

    private static PlanemoInstance CreateInstance(
        PlanemoDefinition definition,
        PlanemoAnchor anchor,
        int galaxyIndex,
        int systemIndex,
        int slot,
        ulong seed,
        ulong id,
        ulong lootRoll,
        ulong lootPick,
        PlanetsExtraConfig config)
    {
        var random = new DeterministicRandom(seed);
        string designation = CreateDesignation(random);
        string namePattern = definition.NamePatterns[random.NextInt(definition.NamePatterns.Count)];
        string name = string.Format(CultureInfo.InvariantCulture, namePattern, designation);
        string description = definition.Descriptions[random.NextInt(definition.Descriptions.Count)];

        double radiusKm = Math.Round(random.NextDouble(definition.MinRadiusKm, definition.MaxRadiusKm), 2);
        double temperatureK = Math.Round(
            random.NextDouble(definition.MinTemperatureKelvin, definition.MaxTemperatureKelvin),
            1);
        double gravityG = Math.Round(random.NextDouble(definition.MinGravityG, definition.MaxGravityG), 3);

        bool radioactive = (definition.Hazards & PlanemoHazard.Radiation) != 0;
        double radiation = radioactive
            ? Math.Round(random.NextDouble(18.0, 420.0), 2)
            : Math.Round(random.NextDouble(0.05, 2.5), 2);

        bool geothermal = (definition.Hazards & PlanemoHazard.Geothermal) != 0;
        double geothermalFlux;
        if (geothermal)
        {
            geothermalFlux = Math.Round(random.NextDouble(1.5, 160.0), 3);
        }
        else if (definition.HasResidualHeat)
        {
            geothermalFlux = Math.Round(random.NextDouble(0.05, 0.9), 3);
        }
        else
        {
            geothermalFlux = 0.0;
        }

        bool interstellar = anchor == PlanemoAnchor.InterstellarDrift;
        double minDistance = interstellar ? InterstellarMinDistanceAu : OutskirtsMinDistanceAu;
        double maxDistance = interstellar ? InterstellarMaxDistanceAu : OutskirtsMaxDistanceAu;
        Vector3D positionDirection = NextUnitVector(random);
        double distanceAu = Math.Round(random.NextDouble(minDistance, maxDistance), 4);
        Vector3D position = positionDirection * distanceAu;

        Vector3D driftDirection = NextUnitVector(random);
        double minSpeed = interstellar ? InterstellarMinDriftKmPerSecond : OutskirtsMinDriftKmPerSecond;
        double maxSpeed = interstellar ? InterstellarMaxDriftKmPerSecond : OutskirtsMaxDriftKmPerSecond;
        double speedKmPerSecond = random.NextDouble(minSpeed, maxSpeed);
        double speedAuPerSecond = speedKmPerSecond / ScaleModelV2.AuKm * ScaleModelV2.SecondsPerGameSecond;
        Vector3D velocity = driftDirection * speedAuPerSecond;

        bool payload = PlanetsExtraSeeds.BasisPoints(lootRoll) < config.PayloadChanceBasisPoints;
        PlanemoRewardDefinition reward = PickReward(lootPick, payload, definition.Rarity);
        string rewardPattern = reward.TextPatterns[random.NextInt(reward.TextPatterns.Count)];
        string rewardText = string.Format(CultureInfo.InvariantCulture, rewardPattern, name);
        int quantity = reward.MaxQuantity > reward.MinQuantity
            ? random.NextInt(reward.MinQuantity, reward.MaxQuantity + 1)
            : reward.MinQuantity;

        return new PlanemoInstance
        {
            Id = id,
            Seed = seed,
            TypeId = definition.Id,
            RewardId = reward.Id,
            Anchor = anchor,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            SlotIndex = slot,
            Name = name,
            Description = description,
            Biome = definition.Biome,
            Rarity = definition.Rarity,
            Atmosphere = definition.Atmosphere,
            Hazards = definition.Hazards | reward.AddedHazards,
            HasResidualHeat = definition.HasResidualHeat,
            IsLandable = definition.IsLandable,
            RadiusKm = radiusKm,
            SurfaceGravityG = gravityG,
            SurfaceTemperatureKelvin = temperatureK,
            RadiationMillisievertsPerHour = radiation,
            GeothermalFluxWattsPerSquareMeter = geothermalFlux,
            Outcome = payload ? PlanemoOutcome.Payload : PlanemoOutcome.Empty,
            RewardKind = reward.Kind,
            RewardText = rewardText,
            RewardQuantity = quantity,
            RewardItemId = reward.LootItemId,
            PositionAu = position,
            VelocityAuPerSecond = velocity,
        };
    }

    private static PlanemoRewardDefinition PickReward(ulong hash, bool payload, PlanemoRarity rarity)
    {
        IReadOnlyList<PlanemoRewardDefinition> pool = payload
            ? PlanemoCatalog.PayloadRewards
            : PlanemoCatalog.EmptyRewards;
        int totalWeight = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].MinRarity <= rarity)
            {
                totalWeight += pool[i].Weight;
            }
        }

        if (totalWeight <= 0)
        {
            // Каталог гарантирует хотя бы одну запись Common; защита от повреждённого каталога.
            return pool[0];
        }

        int roll = (int)(hash % (ulong)totalWeight);
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].MinRarity > rarity)
            {
                continue;
            }

            roll -= pool[i].Weight;
            if (roll < 0)
            {
                return pool[i];
            }
        }

        return pool[0];
    }

    private static Vector3D NextUnitVector(DeterministicRandom random)
    {
        // Отбор в кубе без тригонометрии: детерминированно на любой платформе.
        for (int attempt = 0; attempt < 32; attempt++)
        {
            double x = random.NextDouble(-1.0, 1.0);
            double y = random.NextDouble(-1.0, 1.0);
            double z = random.NextDouble(-1.0, 1.0);
            double lengthSquared = (x * x) + (y * y) + (z * z);
            if (lengthSquared > 0.01 && lengthSquared <= 1.0)
            {
                double inverseLength = 1.0 / Math.Sqrt(lengthSquared);
                return new Vector3D(x * inverseLength, y * inverseLength, z * inverseLength);
            }
        }

        return new Vector3D(1.0, 0.0, 0.0);
    }

    private static string CreateDesignation(DeterministicRandom random)
    {
        char letter = DesignationLetters[random.NextInt(DesignationLetters.Length)];
        int number = random.NextInt(DesignationMin, DesignationMaxExclusive);
        return string.Create(CultureInfo.InvariantCulture, $"{letter}-{number:000}");
    }

    private static void RequireLocation(int galaxyIndex, int systemIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex > MaxGalaxyIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(galaxyIndex),
                galaxyIndex,
                $"Индекс галактики должен быть в диапазоне 0–{MaxGalaxyIndex}.");
        }

        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(systemIndex),
                systemIndex,
                "Индекс системы не может быть отрицательным.");
        }
    }
}