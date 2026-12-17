using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Stateless-планировщик появления хоррорных рас.
/// </summary>
/// <remarks>
/// <para>
/// Редкость выводится из <c>(worldSeed, SiteKey, slot)</c>, где <c>slot = now / SpawnSlotSeconds</c>.
/// Ночь, буря, руины и тип места умножают базовый шанс; безопасные зоны и защитное время
/// (<see cref="HorrorConfig.GraceSeconds"/>) исключают появление.
/// </para>
/// <para>
/// Метод не хранит состояние: кулдауны места/расы и лимиты ведёт <see cref="HorrorDirector"/>.
/// Одинаковые входные данные всегда дают одинаковый результат.
/// </para>
/// </remarks>
public static class HorrorSpawner
{
    /// <summary>Вычисляет шанс появления в слоте для места, промилле (0..1000).</summary>
    /// <param name="site">Описание места.</param>
    /// <param name="nowSeconds">Игровая секунда.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если место некорректно.</exception>
    public static int SpawnChancePermille(HorrorSiteDescriptor site, long nowSeconds, HorrorConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(site);
        site.Validate();
        HorrorConfig cfg = (config ?? HorrorConfig.Default).Normalize();
        if (!cfg.SpawnsEnabled)
        {
            return 0;
        }

        if (site.SafeZone && !cfg.AllowSafeZones)
        {
            return 0;
        }

        long now = Math.Max(0, nowSeconds);
        if (now < cfg.GraceSeconds)
        {
            return 0;
        }

        long chance = cfg.BaseSpawnChancePermille;
        chance = chance * cfg.ChanceMultiplierFor(site.Kind) / 1000L;
        if (site.Night)
        {
            chance = chance * cfg.NightChancePermille / 1000L;
        }

        if (site.Storm)
        {
            chance = chance * cfg.StormChancePermille / 1000L;
        }

        if (site.Ruins)
        {
            chance = chance * cfg.RuinsChancePermille / 1000L;
        }

        chance = Math.Clamp(chance, 0, cfg.MaxSpawnChancePermille);
        return (int)chance;
    }

    /// <summary>
    /// Пытается детерминированно породить хоррорную встречу в слоте.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="site">Описание места.</param>
    /// <param name="nowSeconds">Игровая секунда.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="encounter">Порождённая встреча или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если встреча порождена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если место некорректно.</exception>
    public static bool TryPlan(
        ulong worldSeed,
        HorrorSiteDescriptor site,
        long nowSeconds,
        HorrorConfig? config,
        out HorrorEncounter? encounter)
    {
        ArgumentNullException.ThrowIfNull(site);
        site.Validate();
        encounter = null;

        HorrorConfig cfg = (config ?? HorrorConfig.Default).Normalize();
        int chance = SpawnChancePermille(site, nowSeconds, cfg);
        if (chance <= 0)
        {
            return false;
        }

        long now = Math.Max(0, nowSeconds);
        long slot = now / cfg.SpawnSlotSeconds;
        ulong root = HorrorSeeds.Root(worldSeed, cfg.ContentVersion, cfg.RulesetVersion);
        ulong roll = HorrorSeeds.For(root, HorrorDomain.Schedule, site.SiteKey, HorrorSeeds.PurposeSpawnRoll, slot);
        if (HorrorSeeds.Permille(roll) >= chance)
        {
            return false;
        }

        HorrorRaceDefinition? race = PickRaceInternal(root, site, slot);
        if (race is null)
        {
            return false;
        }

        ulong seed = HorrorSeeds.For(root, HorrorDomain.Placement, site.SiteKey, HorrorSeeds.PurposeInstanceSeed, slot);
        ulong id = HorrorSeeds.For(root, HorrorDomain.Placement, site.SiteKey, HorrorSeeds.PurposeIdentity, slot);
        if (id == 0)
        {
            id = 1;
        }

        encounter = new HorrorEncounter(id, seed, race, site, now, cfg);
        return true;
    }

    /// <summary>
    /// Возвращает расу, которая может появиться в месте в текущем слоте, или <see langword="null"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="site">Описание места.</param>
    /// <param name="nowSeconds">Игровая секунда.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если место некорректно.</exception>
    public static HorrorRaceDefinition? PickRace(
        ulong worldSeed,
        HorrorSiteDescriptor site,
        long nowSeconds,
        HorrorConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(site);
        site.Validate();
        HorrorConfig cfg = (config ?? HorrorConfig.Default).Normalize();
        long slot = Math.Max(0, nowSeconds) / cfg.SpawnSlotSeconds;
        ulong root = HorrorSeeds.Root(worldSeed, cfg.ContentVersion, cfg.RulesetVersion);
        return PickRaceInternal(root, site, slot);
    }

    private static HorrorRaceDefinition? PickRaceInternal(ulong root, HorrorSiteDescriptor site, long slot)
    {
        ulong hash = HorrorSeeds.For(root, HorrorDomain.Schedule, site.SiteKey, HorrorSeeds.PurposeRacePick, slot);
        IReadOnlyList<HorrorRaceDefinition> races = HorrorCatalog.All;

        long total = 0;
        for (int i = 0; i < races.Count; i++)
        {
            long weight = WeightFor(races[i], site);
            if (weight > 0)
            {
                total += weight;
            }
        }

        if (total <= 0)
        {
            return null;
        }

        long roll = (long)(hash % (ulong)total);
        long accumulated = 0;
        for (int i = 0; i < races.Count; i++)
        {
            HorrorRaceDefinition race = races[i];
            long weight = WeightFor(race, site);
            if (weight <= 0)
            {
                continue;
            }

            accumulated += weight;
            if (roll < accumulated)
            {
                return race;
            }
        }

        return null;
    }

    private static long WeightFor(HorrorRaceDefinition race, HorrorSiteDescriptor site)
    {
        if (!race.SupportsSite(site.Kind) || !race.SupportsBiome(site.Biome))
        {
            return 0;
        }

        long weight = race.Weight;
        if (site.Night)
        {
            weight = weight * race.NightAffinityPermille / 1000L;
        }

        if (site.Storm)
        {
            weight = weight * race.StormAffinityPermille / 1000L;
        }

        return weight < 0 ? 0 : weight;
    }
}