using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Encounters;

/// <summary>
/// Детерминированный генератор сигналов бедствия и встреч по сиду мира, галактике, системе и времени.
/// </summary>
/// <remarks>
/// <para>
/// Генерация полностью stateless: результат зависит от <c>(worldSeed, galaxyIndex, systemIndex, tickSeconds)</c>,
/// <see cref="EncounterDirectorConfig"/> и каталога <see cref="EncounterCatalog"/>. Системный ГПСЧ,
/// часы реального времени, <c>Guid</c> и строковые хеши .NET не используются.
/// </para>
/// <para>
/// Время разбивается на слоты шириной <see cref="EncounterDirectorConfig.SpawnSlotSeconds"/>; в каждом слоте
/// детерминированно разыгрывается шанс появления, затем взвешенный по редкости выбор типа (без повторов
/// типов внутри слота). Позиция привязывается к кеплеровой орбите вокруг звезды, статичной точке
/// системы или смещению от планеты-хозяина; для орбиты фаза выбирается так, чтобы в момент появления
/// встреча находилась в заданной детерминированной точке орбиты.
/// </para>
/// <para>
/// Изменение каталога или формул требует увеличить версии контента/правил в конфигурации.
/// </para>
/// </remarks>
public static class EncounterGenerator
{
    private const int SignatureJitter = 5;
    private const double MaxOrbitInclinationRadians = 0.18;
    private const double MaxOrbitEccentricity = 0.12;
    private const double FixedPointZFraction = 0.2;
    private const double MaxFixedPointZAu = 1.5;
    private const double PlanetOffsetMinAu = 0.4;
    private const double PlanetOffsetMaxAu = 2.6;
    private const double PlanetOffsetMaxZAu = 0.3;
    private const double DefaultPeriodFallbackSeconds = ScaleModelV2.EarthLikePeriodSeconds;

    /// <summary>
    /// Генерирует встречи системы, появляющиеся в слоте, содержащем <paramref name="tickSeconds"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="tickSeconds">Игровая секунда появления (отрицательные приводятся к 0).</param>
    /// <param name="config">Настройки; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Упорядоченный список встреч слота (может быть пустым).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы галактики/системы вне допустимого диапазона.</exception>
    public static IReadOnlyList<EncounterInstance> GenerateAt(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        long tickSeconds,
        EncounterDirectorConfig? config = null)
    {
        EncounterDirectorConfig effective = (config ?? new EncounterDirectorConfig()).Normalize();
        StarSystemData system = ResolveSystem(worldSeed, galaxyIndex, systemIndex);
        ulong root = EncounterSeeds.Root(worldSeed, effective.ContentVersion, effective.RulesetVersion);
        ulong key = EncounterSeeds.PackSystem(galaxyIndex, systemIndex);
        return GenerateAtCore(system, root, key, galaxyIndex, systemIndex, tickSeconds, effective);
    }

    /// <summary>
    /// Генерирует встречи для уже разрешённых данных системы (внутренний путь для директора).
    /// </summary>
    /// <param name="system">Данные системы.</param>
    /// <param name="root">Корневой сид встреч.</param>
    /// <param name="key">Упакованный ключ системы.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="tickSeconds">Игровая секунда появления (отрицательные приводятся к 0).</param>
    /// <param name="config">Нормализованные настройки.</param>
    internal static IReadOnlyList<EncounterInstance> GenerateAtCore(
        StarSystemData system,
        ulong root,
        ulong key,
        int galaxyIndex,
        int systemIndex,
        long tickSeconds,
        EncounterDirectorConfig config)
    {
        long tick = tickSeconds < 0 ? 0 : tickSeconds;
        long slot = tick / config.SpawnSlotSeconds;
        var result = new List<EncounterInstance>();
        if (config.SpawnChanceBasisPoints <= 0)
        {
            return result;
        }

        ulong spawnHash = EncounterSeeds.For(
            root,
            EncounterDomain.Schedule,
            key,
            EncounterSeeds.PurposeSpawnRoll,
            slot);
        if (EncounterSeeds.BasisPoints(spawnHash) >= config.SpawnChanceBasisPoints)
        {
            return result;
        }

        int count = 1;
        for (int i = 1; i < config.MaxEncountersPerSlot; i++)
        {
            // Дополнительные встречи в том же слоте редки: шанс делится на 4·i.
            int chance = config.SpawnChanceBasisPoints / (4 * i);
            if (chance <= 0)
            {
                break;
            }

            ulong extraHash = EncounterSeeds.For(
                root,
                EncounterDomain.Schedule,
                key,
                EncounterSeeds.PurposeExtraSpawn + (ulong)((i - 1) * 2),
                slot);
            if (EncounterSeeds.BasisPoints(extraHash) >= chance)
            {
                break;
            }

            count++;
        }

        var selectedTypeIds = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            ulong pickHash = EncounterSeeds.For(
                root,
                EncounterDomain.Schedule,
                key,
                EncounterSeeds.PurposeTypePick + (ulong)(i * 2),
                slot);
            EncounterDefinition? definition = PickWeightedType(pickHash, selectedTypeIds, config);
            if (definition is null)
            {
                continue;
            }

            selectedTypeIds.Add(definition.Id);
            ulong seed = EncounterSeeds.For(
                root,
                EncounterDomain.Placement,
                key,
                EncounterSeeds.PurposeInstanceSeed + (ulong)(i * 2),
                slot);
            ulong id = EncounterSeeds.For(
                root,
                EncounterDomain.Placement,
                key,
                EncounterSeeds.PurposeIdentity + (ulong)(i * 2),
                slot);
            result.Add(CreateInstance(
                definition,
                system,
                galaxyIndex,
                systemIndex,
                tick,
                seed,
                id == 0UL ? 1UL : id,
                config));
        }

        return result;
    }

    /// <summary>Разрешает данные системы и проверяет индексы галактики/системы.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне допустимого диапазона.</exception>
    internal static StarSystemData ResolveSystem(ulong worldSeed, int galaxyIndex, int systemIndex)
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

    /// <summary>Строит список вариантов выбора экземпляра из описания типа.</summary>
    /// <param name="definition">Описание типа встречи.</param>
    internal static EncounterChoice[] BuildChoices(EncounterDefinition definition)
    {
        var choices = new EncounterChoice[definition.Choices.Count];
        for (int i = 0; i < definition.Choices.Count; i++)
        {
            EncounterChoiceDef choice = definition.Choices[i];
            choices[i] = new EncounterChoice(i, choice.Id, choice.Kind, choice.Text, choice.RiskBasisPoints);
        }

        return choices;
    }

    private static EncounterDefinition? PickWeightedType(
        ulong hash,
        IReadOnlyList<string> selectedTypeIds,
        EncounterDirectorConfig config)
    {
        long totalWeight = 0;
        IReadOnlyList<EncounterDefinition> all = EncounterCatalog.All;
        for (int i = 0; i < all.Count; i++)
        {
            EncounterDefinition definition = all[i];
            if (!ContainsType(selectedTypeIds, definition.Id))
            {
                totalWeight += (long)definition.Weight * config.GetRarityWeight(definition.Rarity);
            }
        }

        if (totalWeight <= 0)
        {
            return null;
        }

        long roll = (long)(hash % (ulong)totalWeight);
        for (int i = 0; i < all.Count; i++)
        {
            EncounterDefinition definition = all[i];
            if (ContainsType(selectedTypeIds, definition.Id))
            {
                continue;
            }

            roll -= (long)definition.Weight * config.GetRarityWeight(definition.Rarity);
            if (roll < 0)
            {
                return definition;
            }
        }

        return null;
    }

    private static bool ContainsType(IReadOnlyList<string> typeIds, string typeId)
    {
        for (int i = 0; i < typeIds.Count; i++)
        {
            if (string.Equals(typeIds[i], typeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static EncounterInstance CreateInstance(
        EncounterDefinition definition,
        StarSystemData system,
        int galaxyIndex,
        int systemIndex,
        long tickSeconds,
        ulong seed,
        ulong id,
        EncounterDirectorConfig config)
    {
        var random = new DeterministicRandom(seed);
        double radius = Math.Round(random.NextDouble(definition.MinRadiusAu, definition.MaxRadiusAu), 8);
        int signature = Math.Clamp(
            definition.Signature + random.NextInt(-SignatureJitter, SignatureJitter + 1),
            0,
            100);

        double headingAngle = random.NextDouble(0.0, Math.Tau);
        double headingZ = random.NextDouble(-0.25, 0.25);
        Vector3D fixedHeading = new Vector3D(Math.Cos(headingAngle), Math.Sin(headingAngle), headingZ).Normalized();

        OrbitData? orbit = null;
        Vector3D fixedPosition = Vector3D.Zero;
        Vector3D localOffset = Vector3D.Zero;
        int hostBodyIndex = -1;

        switch (definition.Anchor)
        {
            case EncounterAnchor.StarOrbit:
                orbit = CreateOrbit(random, system, tickSeconds, seed, config);
                break;

            case EncounterAnchor.FixedPoint:
                fixedPosition = CreateFixedPosition(random, config);
                break;

            case EncounterAnchor.PlanetBody:
                hostBodyIndex = system.PlanetCount > 0
                    ? (int)(random.NextUInt64() % (ulong)system.PlanetCount)
                    : 0;
                localOffset = CreateLocalOffset(random);
                break;

            default:
                throw new InvalidOperationException("Неизвестная привязка встречи.");
        }

        return new EncounterInstance
        {
            Id = id,
            Seed = seed,
            TypeId = definition.Id,
            Title = definition.Title,
            Kind = definition.Kind,
            Rarity = definition.Rarity,
            Faction = definition.Faction,
            Anchor = definition.Anchor,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            HostBodyIndex = hostBodyIndex,
            Orbit = orbit,
            FixedPositionAu = fixedPosition,
            LocalOffsetAu = localOffset,
            FixedHeading = fixedHeading,
            RadiusAu = radius,
            SignalRadiusAu = definition.SignalRadiusAu,
            InteractionRadiusAu = definition.InteractionRadiusAu,
            Signature = signature,
            TelegraphText = definition.TelegraphText,
            SpawnedAtSecond = tickSeconds,
            ExpiresAtSecond = AddClamped(tickSeconds, definition.LifetimeSeconds),
            TimeoutChoiceIndex = definition.TimeoutChoiceIndex,
            Choices = BuildChoices(definition),
        };
    }

    private static OrbitData CreateOrbit(
        DeterministicRandom random,
        StarSystemData system,
        long tickSeconds,
        ulong seed,
        EncounterDirectorConfig config)
    {
        double inner = Math.Max(
            config.MinSpawnRadiusAu,
            ScaleModelV2.MinOrbitAu(system.Star) * 1.05);
        double outer = Math.Max(inner + 0.5, config.MaxSpawnRadiusAu);
        if (outer > ScaleModelV2.MaxOrbit)
        {
            outer = Math.Max(inner + 0.5, ScaleModelV2.MaxOrbit);
        }

        double semiMajorAxis = Math.Round(random.NextDouble(inner, outer), 6);
        double eccentricity = Math.Round(random.NextDouble(0.0, MaxOrbitEccentricity), 4);
        double inclination = Math.Round(
            random.NextDouble(-MaxOrbitInclinationRadians, MaxOrbitInclinationRadians),
            4);
        double node = Math.Round(random.NextDouble(0.0, Math.Tau), 4);
        double periapsis = Math.Round(random.NextDouble(0.0, Math.Tau), 4);
        double desiredAnomaly = Math.Round(random.NextDouble(0.0, Math.Tau), 4);

        double mu = ScaleModelV2.StarMu(system.Star);
        double period = Astro.OrbitalPeriod(mu, semiMajorAxis);
        if (!double.IsFinite(period) || period <= 0.0)
        {
            period = DefaultPeriodFallbackSeconds;
        }

        // M(t) = M0 + 2π·t/T; выбираем M0 так, чтобы в момент появления аномалия была desiredAnomaly.
        double meanAnomalyAtEpoch = WrapAngle(desiredAnomaly - ((Math.Tau * tickSeconds) / period));
        return new OrbitData(
            -1,
            semiMajorAxis,
            eccentricity,
            inclination,
            node,
            periapsis,
            meanAnomalyAtEpoch,
            period,
            seed);
    }

    private static Vector3D CreateFixedPosition(DeterministicRandom random, EncounterDirectorConfig config)
    {
        double angle = random.NextDouble(0.0, Math.Tau);
        double distance = Math.Round(random.NextDouble(config.MinSpawnRadiusAu, config.MaxSpawnRadiusAu), 6);
        double zRange = Math.Min(MaxFixedPointZAu, distance * FixedPointZFraction);
        double z = Math.Round(random.NextDouble(-zRange, zRange), 6);
        return new Vector3D(
            Math.Round(Math.Cos(angle) * distance, 6),
            Math.Round(Math.Sin(angle) * distance, 6),
            z);
    }

    private static Vector3D CreateLocalOffset(DeterministicRandom random)
    {
        double angle = random.NextDouble(0.0, Math.Tau);
        double distance = Math.Round(random.NextDouble(PlanetOffsetMinAu, PlanetOffsetMaxAu), 6);
        double z = Math.Round(random.NextDouble(-PlanetOffsetMaxZAu, PlanetOffsetMaxZAu), 6);
        return new Vector3D(
            Math.Round(Math.Cos(angle) * distance, 6),
            Math.Round(Math.Sin(angle) * distance, 6),
            z);
    }

    private static double WrapAngle(double angle)
    {
        double wrapped = angle % Math.Tau;
        return wrapped < 0.0 ? wrapped + Math.Tau : wrapped;
    }

    private static long AddClamped(long value, long delta)
    {
        if (delta <= 0)
        {
            return value;
        }

        return value > long.MaxValue - delta ? long.MaxValue : value + delta;
    }
}
