using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Детерминированный планировщик случайных космических событий: из
/// <c>(worldSeed, окно времени, регион)</c> строит расписание событий по всей вселенной
/// и рядом с игроком.
/// </summary>
/// <remarks>
/// <para>
/// Генерация stateless: тот же мировой сид и то же окно всегда дают тот же список событий,
/// независимо от порядка вызовов, кадров, часов реального времени и встроенного ГПСЧ.
/// Глобальные события не зависят от региона и наблюдателя и идут даже там, где игрока нет;
/// локальные — дополнительный поток внутри региона.
/// </para>
/// <para>
/// События — производный слой A-Life: они не входят в <c>SimulationSnapshot</c>, не меняют
/// digest/golden и не влияют на экономику или физику до отдельной фазы интеграции.
/// </para>
/// </remarks>
public static class CosmicEventPlanner
{
    /// <summary>Максимальная длительность окна планирования, игровые секунды (30 суток).</summary>
    public const long MaxPlanWindowSeconds = CosmicEventPlanConfig.MaxWindowSeconds;

    /// <summary>
    /// Строит расписание космических событий для окна времени.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="window">Окно игрового времени.</param>
    /// <param name="config">Настройки планировщика; <see langword="null"/> — по умолчанию.</param>
    /// <param name="region">Регион локальных событий; <see langword="null"/> — только глобальные.</param>
    /// <param name="observer">Адрес наблюдателя (сохраняется в плане; на генерацию не влияет).</param>
    /// <returns>План с событиями в порядке начала (может быть пустым).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если окно слишком длинное или настройки некорректны.</exception>
    public static CosmicEventPlan Plan(
        ulong worldSeed,
        CosmicEventWindow window,
        CosmicEventPlanConfig? config = null,
        CosmicEventRegion? region = null,
        CosmicEventAddress? observer = null)
    {
        CosmicEventPlanConfig effective = config ?? CosmicEventPlanConfig.Default;
        effective.Validate();
        if (window.DurationSeconds > MaxPlanWindowSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                window.DurationSeconds,
                $"Окно планирования не может быть длиннее {MaxPlanWindowSeconds} с.");
        }

        ulong root = CosmicEventSeeds.Root(worldSeed);
        long firstBucket = effective.BucketIndexAt(window.StartSecond);
        long lastBucket = effective.BucketIndexAt(window.EndSecond - 1);
        var events = new List<CosmicEventInstance>(Math.Min(effective.MaxEventsPerPlan, 16));
        for (long bucket = firstBucket; bucket <= lastBucket; bucket++)
        {
            if (events.Count >= effective.MaxEventsPerPlan)
            {
                break;
            }

            CosmicEventInstance? global = BuildEvent(root, effective, bucket, false, null);
            if (global != null && window.Contains(global.StartSecond))
            {
                events.Add(global);
            }

            if (events.Count >= effective.MaxEventsPerPlan || region == null)
            {
                continue;
            }

            CosmicEventInstance? local = BuildEvent(root, effective, bucket, true, region);
            if (local != null && window.Contains(local.StartSecond))
            {
                events.Add(local);
            }
        }

        events.Sort(CompareByStartThenId);
        return new CosmicEventPlan(worldSeed, window, effective, region, observer, events);
    }

    /// <summary>
    /// Строит событие одного бакета (или <see langword="null"/>, если бросок пуст).
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Настройки планировщика.</param>
    /// <param name="bucketIndex">Номер бакета на глобальной сетке (≥ 0).</param>
    /// <param name="local">Строить локальное событие рядом с регионом.</param>
    /// <param name="region">Регион локальных событий (обязателен при <paramref name="local"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>
    /// или локальное событие запрошено без региона.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если настройки или номер бакета некорректны.</exception>
    public static CosmicEventInstance? BuildBucketEvent(
        ulong worldSeed,
        CosmicEventPlanConfig config,
        long bucketIndex,
        bool local,
        CosmicEventRegion? region = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        if (bucketIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bucketIndex), bucketIndex, "Номер бакета не может быть отрицательным.");
        }

        if (local && region == null)
        {
            throw new ArgumentNullException(nameof(region), "Для локального события нужен регион.");
        }

        return BuildEvent(CosmicEventSeeds.Root(worldSeed), config, bucketIndex, local, region);
    }

    private static CosmicEventInstance? BuildEvent(
        ulong root,
        CosmicEventPlanConfig config,
        long bucketIndex,
        bool local,
        CosmicEventRegion? region)
    {
        ulong regionKey = local && region != null
            ? CosmicEventSeeds.PackAddress(region.Center)
            : 0UL;
        int chance = local ? config.LocalChancePermille : config.GlobalChancePermille;
        if (chance <= 0)
        {
            return null;
        }

        ulong spawnHash = CosmicEventSeeds.For(
            root,
            regionKey,
            bucketIndex,
            local ? CosmicEventSeeds.PurposeLocalSpawn : CosmicEventSeeds.PurposeGlobalSpawn,
            0);
        if (CosmicEventSeeds.Permille(spawnHash) >= chance)
        {
            return null;
        }

        CosmicEventDefinition? definition = PickDefinition(root, regionKey, bucketIndex, local);
        if (definition == null)
        {
            return null;
        }

        CosmicEventAddress address = local && region != null
            ? BuildLocalAddress(root, regionKey, bucketIndex, definition, region)
            : BuildGlobalAddress(root, bucketIndex, definition);
        ulong instanceSeed = CosmicEventSeeds.For(
            root,
            regionKey,
            bucketIndex,
            CosmicEventSeeds.PurposeInstance,
            0);
        ulong identity = CosmicEventSeeds.For(
            root,
            regionKey,
            bucketIndex,
            CosmicEventSeeds.PurposeIdentity,
            0);
        var random = new DeterministicRandom(instanceSeed);
        long bucketStart = config.BucketStart(bucketIndex);
        long offset = random.NextLong(0L, config.BucketSeconds);
        long duration = random.NextLong(
            definition.MinDurationSeconds,
            definition.MaxDurationSeconds + 1L);
        long peakOffset = (long)Math.Round(
            duration * definition.PeakFraction,
            MidpointRounding.AwayFromZero);
        if (peakOffset >= duration)
        {
            peakOffset = duration - 1L;
        }

        if (peakOffset < 0L)
        {
            peakOffset = 0L;
        }

        double energy = definition.MinEnergy;
        if (definition.MaxEnergy > definition.MinEnergy)
        {
            energy = random.NextDouble(definition.MinEnergy, definition.MaxEnergy);
        }

        long start = bucketStart + offset;
        var instance = new CosmicEventInstance
        {
            Id = identity,
            TypeId = definition.Id,
            Kind = definition.Kind,
            Category = definition.Category,
            Rarity = definition.Rarity,
            Scale = definition.Scale,
            Cause = definition.Cause,
            Address = address,
            StartSecond = start,
            PeakSecond = start + peakOffset,
            EndSecond = start + duration,
            EnergyMagnitude = energy,
            Observability = definition.Observability,
            Consequences = definition.Consequences,
            DangerLevel = definition.DangerLevel,
            Seed = instanceSeed,
            Title = definition.Title,
            ScannerCode = definition.ScannerCode,
            ScannerLine = definition.ScannerLine,
            JournalText = definition.JournalText,
            HintText = definition.HintText,
        };
        instance.Validate();
        return instance;
    }

    private static CosmicEventDefinition? PickDefinition(
        ulong root,
        ulong regionKey,
        long bucketIndex,
        bool local)
    {
        int total = 0;
        for (int i = 0; i < CosmicEventCatalog.All.Count; i++)
        {
            CosmicEventDefinition definition = CosmicEventCatalog.All[i];
            if (IsCompatibleWithLocal(definition, local))
            {
                total += definition.Weight;
            }
        }

        if (total <= 0)
        {
            return null;
        }

        ulong pickHash = CosmicEventSeeds.For(
            root,
            regionKey,
            bucketIndex,
            CosmicEventSeeds.PurposePick,
            local ? 1 : 0);
        int roll = (int)(pickHash % (ulong)total);
        for (int i = 0; i < CosmicEventCatalog.All.Count; i++)
        {
            CosmicEventDefinition definition = CosmicEventCatalog.All[i];
            if (!IsCompatibleWithLocal(definition, local))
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

    private static bool IsCompatibleWithLocal(CosmicEventDefinition definition, bool local)
    {
        // Локальный поток — только события уровня «сектор и глубже»: галактические линзы
        // и события всей вселенной остаются в глобальном потоке.
        return !local || definition.AddressLevel >= CosmicEventAddressLevel.Sector;
    }

    private static CosmicEventAddress BuildGlobalAddress(
        ulong root,
        long bucketIndex,
        CosmicEventDefinition definition)
    {
        var random = new DeterministicRandom(
            CosmicEventSeeds.For(root, 0UL, bucketIndex, CosmicEventSeeds.PurposeAddress, 0));
        int cluster = random.NextInt(0, CosmicEventAddress.MaxClusterIndex + 1);
        int group = random.NextInt(0, CosmicEventAddress.MaxGroupIndex + 1);
        int galaxy = random.NextInt(0, CosmicEventAddress.MaxGalaxyIndex + 1);
        int sector = random.NextInt(0, CosmicEventAddress.MaxSectorIndex + 1);
        int system = random.NextInt(0, CosmicEventAddress.MaxSystemIndex + 1);
        int body = random.NextInt(0, CosmicEventAddress.MaxBodyIndex + 1);

        return definition.AddressLevel switch
        {
            CosmicEventAddressLevel.Universe => CosmicEventAddress.Universe(),
            CosmicEventAddressLevel.Cluster => new CosmicEventAddress(cluster, -1, -1, -1, -1, -1),
            CosmicEventAddressLevel.Group => new CosmicEventAddress(cluster, group, -1, -1, -1, -1),
            CosmicEventAddressLevel.Galaxy => new CosmicEventAddress(cluster, group, galaxy, -1, -1, -1),
            CosmicEventAddressLevel.Sector => new CosmicEventAddress(cluster, group, galaxy, sector, -1, -1),
            CosmicEventAddressLevel.System => new CosmicEventAddress(cluster, group, galaxy, sector, system, -1),
            _ => new CosmicEventAddress(cluster, group, galaxy, sector, system, body),
        };
    }

    private static CosmicEventAddress BuildLocalAddress(
        ulong root,
        ulong regionKey,
        long bucketIndex,
        CosmicEventDefinition definition,
        CosmicEventRegion region)
    {
        var random = new DeterministicRandom(
            CosmicEventSeeds.For(root, regionKey, bucketIndex, CosmicEventSeeds.PurposeAddress, 1));
        CosmicEventAddress center = region.Center;
        int cluster = center.ClusterIndex;
        int group = center.GroupIndex;
        int galaxy = center.GalaxyIndex;
        int sectorOffset = random.NextInt(-1, 2);
        int sector = center.SectorIndex >= 0
            ? Math.Clamp(center.SectorIndex + sectorOffset, 0, CosmicEventAddress.MaxSectorIndex)
            : random.NextInt(0, CosmicEventAddress.MaxSectorIndex + 1);
        int system = center.SystemIndex >= 0
            ? center.SystemIndex
            : random.NextInt(0, CosmicEventAddress.MaxSystemIndex + 1);
        int body = random.NextInt(0, CosmicEventAddress.MaxBodyIndex + 1);

        return definition.AddressLevel switch
        {
            CosmicEventAddressLevel.Sector => new CosmicEventAddress(cluster, group, galaxy, sector, -1, -1),
            CosmicEventAddressLevel.System => new CosmicEventAddress(cluster, group, galaxy, sector, system, -1),
            _ => new CosmicEventAddress(cluster, group, galaxy, sector, system, body),
        };
    }

    private static int CompareByStartThenId(CosmicEventInstance left, CosmicEventInstance right)
    {
        int start = left.StartSecond.CompareTo(right.StartSecond);
        return start != 0 ? start : left.Id.CompareTo(right.Id);
    }
}
