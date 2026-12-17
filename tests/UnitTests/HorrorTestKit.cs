using System;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие помощники тестов хоррорного модуля: принудительные настройки, места и плен.</summary>
internal static class HorrorTestKit
{
    /// <summary>Настройки, при которых встреча появляется в каждом слоте.</summary>
    public static HorrorConfig ForcedConfig(
        bool lethal = false,
        HorrorIntensity intensity = HorrorIntensity.Full,
        int stageSeconds = 10,
        int escapeBonus = 0,
        int maxFailedAttempts = 1)
        => new()
        {
            Intensity = intensity,
            GraceSeconds = 0,
            BaseSpawnChancePermille = 1000,
            MaxSpawnChancePermille = 10000,
            MinSpawnGapSeconds = 0,
            SiteCooldownSeconds = 0,
            RaceCooldownSeconds = 0,
            MaxActiveEncounters = 4,
            TracksSeconds = stageSeconds,
            WhisperSeconds = stageSeconds,
            AmbushSeconds = stageSeconds,
            ChaseSeconds = stageSeconds,
            LingerSeconds = 0,
            AllowLethalOutcomes = lethal,
            MaxFailedAttemptsBeforeDeath = maxFailedAttempts,
            EscapeBonusPermille = escapeBonus,
        };

    /// <summary>Создаёт описание обычного места.</summary>
    public static HorrorSiteDescriptor Site(
        ulong key = 7,
        HorrorSiteKind kind = HorrorSiteKind.PlanetSurface,
        HorrorBiome biome = HorrorBiome.Rocky,
        bool night = false,
        bool storm = false,
        bool ruins = false,
        bool safeZone = false)
        => new()
        {
            SiteKey = key,
            Kind = kind,
            Biome = biome,
            Night = night,
            Storm = storm,
            Ruins = ruins,
            SafeZone = safeZone,
            Label = "test-site",
        };

    /// <summary>Создаёт директор, гарантированно порождает встречу и возвращает её.</summary>
    public static HorrorEncounter Spawn(
        ulong worldSeed,
        out HorrorDirector director,
        HorrorConfig? config = null,
        HorrorSiteDescriptor? site = null,
        long atSecond = 3600)
    {
        HorrorConfig cfg = config ?? ForcedConfig();
        director = HorrorDirector.Create(worldSeed, cfg);
        director.AdvanceTo(atSecond);
        Assert.True(director.TrySpawn(site ?? Site(), out HorrorEncounter? encounter));
        Assert.NotNull(encounter);
        return encounter!;
    }

    /// <summary>Создаёт директор, встречу и переводит её в плен.</summary>
    public static HorrorCaptivity Capture(
        ulong worldSeed,
        out HorrorDirector director,
        HorrorConfig? config = null,
        HorrorSiteDescriptor? site = null)
    {
        HorrorEncounter encounter = Spawn(worldSeed, out director, config, site);
        director.AdvanceTo(encounter.SpawnedAtSecond + 10000);
        HorrorCaptivity? captivity = director.Capture(encounter);
        Assert.NotNull(captivity);
        return captivity!;
    }

    /// <summary>Ищет детерминированный плен с нужной расой среди первых сидов.</summary>
    public static HorrorCaptivity CaptureRace(
        string raceId,
        out HorrorDirector director,
        HorrorConfig? config = null,
        ulong fromSeed = 0)
    {
        for (ulong worldSeed = fromSeed; worldSeed < fromSeed + 500; worldSeed++)
        {
            HorrorEncounter encounter = Spawn(worldSeed, out HorrorDirector candidate, config);
            if (encounter.RaceId != raceId)
            {
                continue;
            }

            candidate.AdvanceTo(encounter.SpawnedAtSecond + 10000);
            HorrorCaptivity? captivity = candidate.Capture(encounter);
            if (captivity is not null)
            {
                director = candidate;
                return captivity;
            }
        }

        throw new InvalidOperationException($"Не удалось найти плен расы {raceId} на тестовых сидах.");
    }
}