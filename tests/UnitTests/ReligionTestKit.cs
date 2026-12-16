using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие детерминированные заготовки тестов религиозного модуля.</summary>
internal static class ReligionTestKit
{
    internal const ulong WorldSeed = 12345UL;

    internal static void AssertUnique(IEnumerable<string> values, string label)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string value in values)
        {
            Assert.False(string.IsNullOrWhiteSpace(value), $"{label}: пустое значение.");
            Assert.True(seen.Add(value), $"{label}: дубликат «{value}».");
        }
    }

    internal static void AssertUniqueEnum<T>(IEnumerable<T> values)
        where T : struct, Enum
    {
        var seen = new HashSet<T>();
        foreach (T value in values)
        {
            Assert.True(seen.Add(value), $"Дубликат значения перечисления {typeof(T).Name}.");
        }
    }

    internal static ReligionDef SampleReligion(
        ReligionArchetype archetype = ReligionArchetype.Monotheism,
        ulong worldSeed = WorldSeed,
        ulong religionSeed = 777UL,
        ulong citySeed = 55UL,
        int raceIndex = 3)
        => ReligionGenerator.Generate(new ReligionGenerationRequest
        {
            WorldSeed = worldSeed,
            ReligionSeed = religionSeed,
            RaceIndex = raceIndex,
            RaceName = "Аркани",
            Faction = FactionId.GreatArchitectCult,
            CitySeed = citySeed,
            Archetype = archetype,
        });

    internal static ReligionOrg SampleOrg(
        ReligionDef religion,
        ulong worldSeed = WorldSeed,
        ulong citySeed = 55UL,
        ulong orgSeed = 99UL,
        ReligionOrganizationKind? kind = null)
        => ReligionOrgGenerator.Generate(new ReligionOrgGenerationRequest
        {
            WorldSeed = worldSeed,
            Religion = religion,
            CitySeed = citySeed,
            OrgSeed = orgSeed,
            Kind = kind,
        });

    internal static RitualDef MakeRitual(RitualKind kind)
    {
        RitualTemplate template = ReligionCatalog.GetRitualTemplate(kind);
        var ritual = new RitualDef
        {
            Id = $"ritual-{(int)kind}",
            Kind = kind,
            Name = template.Name,
            Description = template.Description,
            MinPiety = template.MinPiety,
            MinParticipants = template.MinParticipants,
            MinGoods = template.MinGoods,
            MinCredits = template.MinCredits,
            MinSanctity = template.MinSanctity,
            NeedsTemple = template.NeedsTemple,
            NeedsHoliday = template.NeedsHoliday,
            CooldownDays = template.CooldownDays,
        };
        for (int i = 0; i < template.Effects.Count; i++)
        {
            ritual.Effects.Add(template.Effects[i].Clone());
        }

        return ritual;
    }

    internal static void EnsureRitual(ReligionDef religion, RitualKind kind)
    {
        religion.Rituals.Add(MakeRitual(kind));
        religion.Normalize();
    }

    internal static FaithProfile BelieverFor(
        ReligionDef religion,
        int devotion = 800,
        int doubt = 0,
        int tolerance = 500)
    {
        var profile = new FaithProfile
        {
            ProfileId = 42UL,
            Seed = 1UL,
            ReligionId = religion.Id,
            ReligionName = religion.Name,
            Devotion = devotion,
            Doubt = doubt,
            Tolerance = tolerance,
        };
        profile.Normalize();
        return profile;
    }

    internal static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, "src", "Core", "Religion")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Не удалось найти корень репозитория от каталога тестов.");
    }
}
