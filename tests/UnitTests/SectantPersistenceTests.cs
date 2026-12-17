using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Sectants;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сохранения, нормализации, детерминизма и запрещённых API модуля Сектантов.</summary>
public sealed class SectantPersistenceTests
{
    [Fact]
    public void JsonRoundTrip_IsByteIdentical()
    {
        SectantModule module = BuildBusyModule();

        string json = module.ToJson();
        SectantModule restored = SectantModule.ReadJson(json);
        string again = restored.ToJson();

        Assert.Equal(json, again);
    }

    [Fact]
    public void Restore_PreservesBehavior()
    {
        SectantModule module = BuildBusyModule();
        string json = module.ToJson();
        SectantModule restored = SectantModule.ReadJson(json);

        SectantActionResult left = module.Empire.ApplyAction(SectantActionKind.Aid);
        SectantActionResult right = restored.Empire.ApplyAction(SectantActionKind.Aid);
        Assert.Equal(left.Relation, right.Relation);
        Assert.Equal(left.Phase, right.Phase);
        Assert.Equal(module.Empire.Relation, restored.Empire.Relation);

        PirateRaidResult original = module.Pirates.Execute(PirateActivityKind.RaidSpice, 99, 7UL);
        PirateRaidResult copy = restored.Pirates.Execute(PirateActivityKind.RaidSpice, 99, 7UL);
        Assert.Equal(original.Success, copy.Success);
        Assert.Equal(original.StolenSpiceUnits, copy.StolenSpiceUnits);
    }

    [Fact]
    public void Json_IsCultureIndependent()
    {
        SectantModule module = BuildBusyModule();
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            string turkish = module.ToJson();
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            string english = module.ToJson();
            Assert.Equal(turkish, english);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void FromJson_RejectsEmptyAndBroken()
    {
        Assert.Throws<ArgumentNullException>(() => SectantSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => SectantSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SectantSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => SectantSaveState.FromJson("{ broken"));
    }

    [Fact]
    public void FromJson_RejectsFutureSchema()
    {
        string json = SectantModule.Create(1UL).ToJson();
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        string future = json.Replace(
            "\"schemaVersion\": 1",
            "\"schemaVersion\": 2",
            StringComparison.Ordinal);
        Assert.NotEqual(json, future);
        Assert.Throws<InvalidDataException>(() => SectantSaveState.FromJson(future));
    }

    [Fact]
    public void TryFromJson_ReturnsFalse()
    {
        Assert.False(SectantSaveState.TryFromJson(null, out SectantSaveState? nullState));
        Assert.Null(nullState);
        Assert.False(SectantSaveState.TryFromJson("{ broken", out SectantSaveState? brokenState));
        Assert.Null(brokenState);
        Assert.False(SectantModule.TryReadJson("{ broken", out SectantModule? module));
        Assert.Null(module);
    }

    [Fact]
    public void Restore_RejectsVersionMismatch()
    {
        var custom = new SectantConfig { ContentVersion = 2 };
        string json = SectantModule.Create(2UL, custom).ToJson();

        Assert.Throws<InvalidDataException>(() => SectantModule.ReadJson(json, new SectantConfig()));
        Assert.False(SectantModule.TryReadJson(json, out _, new SectantConfig()));
    }

    [Fact]
    public void Normalize_ClampsAndDropsUnknown()
    {
        var save = new SectantSaveState
        {
            WorldSeed = 5UL,
            Sectant = new SectantState
            {
                Relation = 99999,
                Aggression = -3,
                Eradicated = false,
                Allied = true,
                ActionCount = -1,
            },
            Pirates = new PirateState
            {
                FleetStrength = 0,
                BaseCount = -1,
                BlackMarketCount = 99,
                StolenCredits = -50,
                WantedRisk = 99,
            },
            Badges = new BadgeState
            {
                DistinctionPoints = -10,
                Degrees = new List<BadgeDegreeEntry>
                {
                    new() { BadgeId = "badge_unknown", Degree = 5 },
                    new() { BadgeId = "badge_warlord", Degree = 99 },
                },
            },
            Artifacts = new ArtifactState
            {
                StolenCount = -1,
                Records = new List<ArtifactRecord>
                {
                    new() { ArtifactId = "artifact_unknown" },
                },
            },
            Spice = new SpiceState
            {
                CreditsEarned = -10,
                Stock = new List<SpiceStockEntry>
                {
                    new() { SpiceId = "spice_unknown", Stock = 10 },
                },
            },
        };

        save.Normalize();

        Assert.Equal(SectantConfig.MaxRelation, save.Sectant.Relation);
        Assert.Equal(0, save.Sectant.Aggression);
        Assert.True(save.Sectant.Allied);
        Assert.Equal(SectantOutcomeKind.Allied, save.Sectant.Outcome);
        Assert.Equal(SectantEmpireCatalog.AllianceBadgeId, save.Sectant.AwardedBadgeId);
        Assert.Equal(1, save.Pirates.FleetStrength);
        Assert.Equal(1, save.Pirates.BaseCount);
        Assert.Equal(5, save.Pirates.WantedRisk);
        Assert.Equal(0L, save.Pirates.StolenCredits);
        Assert.Equal(0, save.Badges.DistinctionPoints);
        Assert.Equal(5, save.Badges.GetDegree("badge_warlord"));
        Assert.Equal(0, save.Badges.GetDegree("badge_unknown"));
        Assert.Equal(0, save.Artifacts.StolenCount);
        Assert.Empty(save.Artifacts.Records);
        Assert.Equal(0L, save.Spice.CreditsEarned);
        Assert.Empty(save.Spice.Stock);
    }

    [Fact]
    public void Determinism_TwoModulesProduceSameJson()
    {
        SectantModule first = BuildBusyModule();
        SectantModule second = BuildBusyModule();
        Assert.Equal(first.ToJson(), second.ToJson());

        SectantModule other = SectantModule.Create(999UL);
        Assert.NotEqual(first.ToJson(), other.ToJson());
    }

    [Fact]
    public void Module_TryReadJson_RoundTrip()
    {
        SectantModule module = BuildBusyModule();
        string json = module.ToJson();

        Assert.True(SectantModule.TryReadJson(json, out SectantModule? restored));
        Assert.NotNull(restored);
        Assert.Equal(json, restored!.ToJson());
        Assert.Equal(module.WorldSeed, restored.WorldSeed);
        Assert.Equal(module.Empire.Relation, restored.Empire.Relation);
        Assert.Equal(module.Badges.TotalPoints, restored.Badges.TotalPoints);
    }

    [Fact]
    public void CoreSectantSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string sectantsDir = Path.Combine(root!, "src", "Core", "Sectants");
        string[] files = Directory.GetFiles(sectantsDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static SectantModule BuildBusyModule()
    {
        SectantModule module = SectantModule.Create(0xDEADBEEFUL);
        module.Empire.ApplyAction(SectantActionKind.WeaponUse, second: 10);
        module.Empire.ApplyAction(SectantActionKind.Aid, second: 20);
        module.Pirates.Execute(PirateActivityKind.RaidSpice, 30, 1UL);
        module.Badges.Award("badge_merchant");
        module.Artifacts.ScanPlanet(7UL, alreadyExplored: false);
        module.Artifacts.TrySteal("artifact_science_folio", ArtifactOwnerKind.Empire, 7UL, 40);
        module.Spice.Harvest("spice_amber", 5);
        module.Spice.TryTrade("spice_amber", 2, sell: true, regionIndex: 0);
        return module;
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}