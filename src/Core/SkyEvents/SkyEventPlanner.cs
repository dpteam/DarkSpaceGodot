using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Детерминированный планировщик событий неба: из <c>(контекст планеты, окно времени)</c>
/// строит расписание метеоров, кораблей, спутников, сияний, бурь, приливов, затмений и обломков.
/// </summary>
/// <remarks>
/// <para>
/// Генерация stateless: тот же контекст и то же окно всегда дают тот же список событий, независимо
/// от порядка вызовов, кадров, часов реального времени и встроенного генератора псевдослучайных чисел.
/// События раскладываются по глобальной сетке слотов (см. <see cref="SkyEventPlanConfig"/>),
/// поэтому перекрывающиеся окна дают согласованные расписания на общем участке.
/// </para>
/// <para>
/// События — производный презентационный слой: они не входят в <c>SimulationSnapshot</c>,
/// не меняют digest/golden и не влияют на экономику или A-Life.
/// </para>
/// </remarks>
public static class SkyEventPlanner
{
    /// <summary>Максимальная длительность окна планирования, секунды (сутки).</summary>
    public const double MaxPlanWindowSeconds = 86400.0;

    /// <summary>Страховочный зазор внутри слота, секунды (окно события всегда короче слота).</summary>
    private const double SlotSafetyMarginSeconds = 2.0;

    /// <summary>
    /// Строит расписание событий неба для окна времени.
    /// </summary>
    /// <param name="context">Контекст планеты и наблюдателя.</param>
    /// <param name="window">Окно игрового времени.</param>
    /// <param name="config">Настройки планировщика; <see langword="null"/> — <see cref="SkyEventPlanConfig.Default"/>.</param>
    /// <returns>План с событиями в порядке начала (может быть пустым).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если контекст или настройки некорректны, окно слишком длинное.</exception>
    public static SkyEventPlan Plan(
        SkyEventPlanetContext context,
        SkyEventWindow window,
        SkyEventPlanConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        SkyEventPlanConfig effective = config ?? SkyEventPlanConfig.Default;
        context.Validate();
        effective.Validate();
        if (window.DurationSeconds > MaxPlanWindowSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                window.DurationSeconds,
                $"Окно планирования не может быть длиннее {MaxPlanWindowSeconds} с.");
        }

        long firstSlot = effective.SlotIndexAt(window.StartSeconds);
        long lastSlot = effective.SlotIndexAt(Math.BitDecrement(window.EndSeconds));
        var events = new List<SkyEventInstance>(MaxSlotsPerPlan(effective));
        for (long slot = firstSlot; slot <= lastSlot; slot++)
        {
            SkyEventInstance? item = BuildSlotEvent(context, effective, slot);
            if (item is null)
            {
                continue;
            }

            if (item.StartSeconds < window.StartSeconds || item.StartSeconds >= window.EndSeconds)
            {
                continue;
            }

            events.Add(item);
        }

        return new SkyEventPlan(context, effective, window, events);
    }

    /// <summary>
    /// Строит событие одного слота времени (или <see langword="null"/>, если слот пуст или событие
    /// невозможно в этих условиях).
    /// </summary>
    /// <param name="context">Контекст планеты.</param>
    /// <param name="config">Настройки планировщика.</param>
    /// <param name="slotIndex">Номер слота на глобальной сетке.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static SkyEventInstance? BuildSlotEvent(
        SkyEventPlanetContext context,
        SkyEventPlanConfig config,
        long slotIndex)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(config);
        context.Validate();
        config.Validate();

        ulong root = SkyEventSeeds.Root(context.WorldSeed);
        ulong systemKey = SkyEventSeeds.PackSystem(context.GalaxyIndex, context.SystemIndex);

        ulong spawnHash = SkyEventSeeds.For(root, systemKey, context.PlanetSeed, SkyEventSeeds.PurposeSpawn, slotIndex);
        if (SkyEventSeeds.BasisPoints(spawnHash) >= config.EventChanceBasisPoints)
        {
            return null;
        }

        SkyEventDefinition? definition = PickDefinition(context, root, systemKey, slotIndex);
        if (definition is null)
        {
            return null;
        }

        ulong seed = SkyEventSeeds.For(
            root,
            systemKey,
            context.PlanetSeed,
            SkyEventSeeds.PurposeInstanceSeed,
            slotIndex);
        ulong id = SkyEventSeeds.For(
            root,
            systemKey,
            context.PlanetSeed,
            SkyEventSeeds.PurposeIdentity,
            slotIndex);
        return CreateInstance(definition, context, config, slotIndex, seed, id);
    }

    /// <summary>Проверяет, возможно ли событие в данных условиях (биом, место, ночь, станция, пояс).</summary>
    /// <param name="definition">Описание типа события.</param>
    /// <param name="context">Контекст планеты.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static bool IsCompatible(SkyEventDefinition definition, SkyEventPlanetContext context)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(context);

        if (context.IsGround && context.PlanetType == PlanetType.GasGiant)
        {
            // На газовый гигант не садятся: наземных событий там быть не может.
            return false;
        }

        if ((definition.Sites & context.Site) == 0)
        {
            return false;
        }

        if ((definition.Biomes & context.Biome) == 0)
        {
            return false;
        }

        if (definition.RequiresNight && !context.IsNight)
        {
            return false;
        }

        if (definition.RequiresAtmosphere && !context.HasAtmosphere)
        {
            return false;
        }

        if (definition.RequiresSurfaceLiquid && !context.HasSurfaceLiquid)
        {
            return false;
        }

        if (definition.RequiresStation && !context.HasStation)
        {
            return false;
        }

        if (definition.RequiresAsteroidBelt && !context.HasAsteroidBelt)
        {
            return false;
        }

        return true;
    }

    /// <summary>Суммарный вес совместимых с контекстом типов (0 — событий быть не может).</summary>
    /// <param name="context">Контекст планеты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public static int CompatibleWeight(SkyEventPlanetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int total = 0;
        for (int i = 0; i < SkyEventCatalog.All.Count; i++)
        {
            SkyEventDefinition definition = SkyEventCatalog.All[i];
            if (IsCompatible(definition, context))
            {
                total += definition.Weight;
            }
        }

        return total;
    }

    private static SkyEventDefinition? PickDefinition(
        SkyEventPlanetContext context,
        ulong root,
        ulong systemKey,
        long slotIndex)
    {
        int total = 0;
        for (int i = 0; i < SkyEventCatalog.All.Count; i++)
        {
            SkyEventDefinition definition = SkyEventCatalog.All[i];
            if (IsCompatible(definition, context))
            {
                total += definition.Weight;
            }
        }

        if (total <= 0)
        {
            return null;
        }

        ulong pickHash = SkyEventSeeds.For(root, systemKey, context.PlanetSeed, SkyEventSeeds.PurposePick, slotIndex);
        int roll = (int)(pickHash % (ulong)total);
        for (int i = 0; i < SkyEventCatalog.All.Count; i++)
        {
            SkyEventDefinition definition = SkyEventCatalog.All[i];
            if (!IsCompatible(definition, context))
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

    private static SkyEventInstance CreateInstance(
        SkyEventDefinition definition,
        SkyEventPlanetContext context,
        SkyEventPlanConfig config,
        long slotIndex,
        ulong seed,
        ulong id)
    {
        var random = new DeterministicRandom(seed);
        double slotStart = slotIndex * config.SlotSeconds;
        double maxDuration = Math.Min(
            definition.MaxDuration,
            config.SlotSeconds - SlotSafetyMarginSeconds);
        double minDuration = Math.Min(definition.MinDuration, maxDuration);
        double duration = Math.Round(random.NextDouble(minDuration, maxDuration), 3);
        double latestOffset = Math.Max(0.0, config.SlotSeconds - duration - SlotSafetyMarginSeconds);
        double offset = Math.Round(random.NextDouble(0.0, latestOffset), 3);

        double altitude = Math.Round(
            random.NextDouble(definition.MinAltitudeDeg, definition.MaxAltitudeDeg),
            2);
        double azimuth = Math.Round(random.NextDouble(0.0, 360.0), 2);
        double brightness = Math.Clamp(
            definition.Brightness * random.NextDouble(0.85, 1.15),
            0.05,
            1.0);
        double speed = Math.Clamp(
            definition.AngularSpeedDegPerSec * random.NextDouble(0.75, 1.30),
            0.0,
            SkyEventDefinition.MaxAngularSpeedDegPerSec);
        double size = Math.Round(
            definition.AngularSizeDeg * random.NextDouble(0.80, 1.25),
            2);

        // Ближе к ночи ночные явления ярче: сияние и звёздопад на тёмном небе заметнее.
        double nightBoost = context.IsNight ? 1.0 : 0.75;

        return new SkyEventInstance
        {
            Id = id,
            TypeId = definition.Id,
            Kind = definition.Kind,
            Category = definition.Category,
            Rarity = definition.Rarity,
            Consequence = definition.Consequence,
            DangerLevel = definition.DangerLevel,
            StartSeconds = slotStart + offset,
            EndSeconds = slotStart + offset + duration,
            AzimuthDeg = azimuth,
            AltitudeDeg = altitude,
            Brightness = (float)Math.Clamp(brightness * nightBoost, 0.05, 1.0),
            AngularSpeedDegPerSec = speed,
            AngularSizeDeg = size,
            Seed = seed,
            Title = definition.Title,
            ScannerCode = definition.ScannerCode,
            ScannerLine = definition.ScannerLine,
            JournalText = definition.JournalText,
            HintText = definition.HintText,
            ShipRole = definition.ShipRole,
        };
    }

    private static int MaxSlotsPerPlan(SkyEventPlanConfig config)
    {
        double slots = MaxPlanWindowSeconds / config.SlotSeconds;
        return slots >= int.MaxValue ? int.MaxValue / 4 : (int)Math.Ceiling(slots) + 1;
    }
}