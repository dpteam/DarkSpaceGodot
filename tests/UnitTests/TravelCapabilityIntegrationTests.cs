using System;
using System.Linq;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.Travel;
using DarkSpace.Core.UniverseMap;
using Xunit;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты интеграции технологий путешествий: прогресс/анлоки, гейты дальности/топлива/технологии,
/// ETA/риск, исполнение прыжка и аддитивное сохранение профиля (golden не затрагивается).
/// </summary>
public sealed class TravelCapabilityIntegrationTests
{
    private const ulong Seed = 0x51A7UL;

    private static MapTravelOrder Order(
        UniverseNode from,
        NavigationTarget target,
        TravelCapability capability,
        double fuel = double.NaN,
        bool creative = false)
        => new()
        {
            Target = target,
            Capability = capability,
            Creative = creative,
            ShipNodeId = from.Id,
            GalaxyIndex = 0,
            SystemIndex = 0,
            CurrentFuel = fuel,
            Source = "test",
        };

    private static (UniverseMapModel Map, UniverseNode Star, UniverseNode Target) LocalRoute()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode star = map.GetSystem(0, 0)!;
        UniverseNode bubble = map.GetChildren(star)[0];
        UniverseNode target = map.GetChildren(bubble)[0];
        return (map, star, target);
    }

    [Fact]
    public void Progress_UnlockThresholds_AreDeterministicAndMonotonic()
    {
        var start = TravelProgress.Create(Seed, 100.0);
        Assert.Equal(JumpTech.Standard, TravelProgression.UnlockedTech(start));
        Assert.Equal(JumpTech.PartialLightCheat, TravelProgression.Evaluate(start).NextTech);

        var light = start with
        {
            CompletedJumps = TravelProgression.LightCheatJumps,
            SystemsVisited = TravelProgression.LightCheatSystems,
        };
        Assert.Equal(JumpTech.PartialLightCheat, TravelProgression.UnlockedTech(light));
        Assert.True(TravelProgression.CanSelect(light, JumpTech.PartialLightCheat));
        Assert.False(TravelProgression.CanSelect(light, JumpTech.PhysicsHack));

        var hack = light with
        {
            CompletedJumps = TravelProgression.PhysicsHackJumps,
            SystemsVisited = TravelProgression.PhysicsHackSystems,
            ResearchPoints = TravelProgression.PhysicsHackResearch,
        };
        Assert.Equal(JumpTech.PhysicsHack, TravelProgression.UnlockedTech(hack));
        TravelUnlockStatus max = TravelProgression.Evaluate(hack);
        Assert.True(max.IsMax);
        Assert.Empty(max.Requirements);
        Assert.Contains("предел скорости света снят", max.Message, StringComparison.Ordinal);

        // Повторный расчёт от тех же входов даёт тот же результат (детерминизм).
        Assert.Equal(TravelProgression.UnlockedTech(hack), TravelProgression.UnlockedTech(hack));
    }

    [Fact]
    public void Progress_Normalize_ClampsTechToUnlockedAndSurvivesBadJson()
    {
        var inflated = new TravelProgress
        {
            WorldSeed = Seed,
            Tech = JumpTech.PhysicsHack,
            Fuel = double.NaN,
            CompletedJumps = -5,
            SystemsVisited = -2,
            ResearchPoints = -1,
            DistanceLy = double.PositiveInfinity,
            SchemaVersion = 99,
        };
        TravelProgress safe = inflated.Normalized(Seed, out TravelProgressReport report);
        Assert.Equal(JumpTech.Standard, safe.Tech);
        Assert.Equal(0.0, safe.Fuel);
        Assert.Equal(0, safe.CompletedJumps);
        Assert.Equal(0, safe.SystemsVisited);
        Assert.Equal(0, safe.DistanceLy);
        Assert.Equal(TravelProgress.CurrentSchemaVersion, safe.SchemaVersion);
        Assert.True(report.SchemaClamped);
        Assert.True(report.FieldsSanitized);
        Assert.True(report.TechClamped);

        Assert.Throws<ArgumentOutOfRangeException>(() => TravelCapabilityCatalog.For((JumpTech)42));
    }

    [Fact]
    public void Progress_RecordJump_AndSyncExploration_AreMonotonic()
    {
        var progress = TravelProgress.Create(Seed, 50.0) with
        {
            CompletedJumps = TravelProgression.LightCheatJumps - 1,
            SystemsVisited = TravelProgression.LightCheatSystems - 1,
        };
        TravelProgress after = progress.RecordJump(1, 12.0, newSystems: 1, researchPoints: 1);
        Assert.Equal(TravelProgression.LightCheatJumps, after.CompletedJumps);
        Assert.Equal(TravelProgression.LightCheatSystems, after.SystemsVisited);
        Assert.Equal(JumpTech.PartialLightCheat, after.Tech);
        Assert.Equal(12.0, after.DistanceLy, 9);

        TravelProgress lower = after.SyncExploration(1, 0);
        Assert.Equal(after.SystemsVisited, lower.SystemsVisited);
        Assert.Equal(after.ResearchPoints, lower.ResearchPoints);

        TravelProgress higher = after.SyncExploration(9, 4);
        Assert.Equal(9, higher.SystemsVisited);
        Assert.Equal(4, higher.ResearchPoints);
    }

    [Fact]
    public void JumpPlanner_TechGate_DeniesIntergalacticRouteWithoutPhysicsHack()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode home = map.GetSystem(0, 0)!;
        UniverseNode otherGalaxy = map.GetSystem(12, 0)!;
        var progress = TravelProgress.Create(Seed, 10_000.0);
        MapTravelOrder order = Order(home, NavigationTarget.FromMapNode(otherGalaxy), progress.Capability, progress.Fuel);

        TravelJumpDecision decision = TravelJumpPlanner.Prepare(map, progress, order);
        Assert.False(decision.IsAllowed);
        Assert.Equal(NavigationDenialReason.TechLocked, decision.DenialReason);
        TravelGateCheck tech = Assert.Single(decision.Gates.Checks, c => c.Kind == TravelGateKind.Tech);
        Assert.False(tech.Allowed);
        Assert.Contains("Взлом физики", tech.Message, StringComparison.Ordinal);
        Assert.Equal(progress, decision.ProgressAfter);
    }

    [Fact]
    public void JumpPlanner_FuelGate_UsesReserveAndCurrentTank()
    {
        (UniverseMapModel map, UniverseNode star, UniverseNode target) = LocalRoute();
        var progress = TravelProgress.Create(Seed, 0.05);
        MapTravelOrder order = Order(star, NavigationTarget.FromMapNode(target), progress.Capability, progress.Fuel);

        TravelJumpDecision decision = TravelJumpPlanner.Prepare(map, progress, order);
        Assert.False(decision.IsAllowed);
        Assert.Equal(NavigationDenialReason.NoFuel, decision.DenialReason);
        TravelGateCheck fuel = Assert.Single(decision.Gates.Checks, c => c.Kind == TravelGateKind.Fuel);
        Assert.False(fuel.Allowed);
        Assert.Contains("топлив", fuel.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void JumpPlanner_AllowedRoute_DeductsFuelAndRecordsJump()
    {
        (UniverseMapModel map, UniverseNode star, UniverseNode target) = LocalRoute();
        var progress = TravelProgress.Create(Seed, 500.0);
        MapTravelOrder order = Order(star, NavigationTarget.FromMapNode(target), progress.Capability, progress.Fuel);

        TravelJumpDecision decision = TravelJumpPlanner.Prepare(map, progress, order);
        Assert.True(decision.Plan.IsFeasible);
        Assert.True(decision.IsAllowed);
        Assert.Equal(NavigationDenialReason.None, decision.DenialReason);
        Assert.True(decision.Plan.FuelCost > 0.0);
        Assert.Equal(500.0 - decision.Plan.FuelCost, decision.ProgressAfter.Fuel, 6);
        Assert.Equal(decision.Plan.JumpCount, decision.ProgressAfter.CompletedJumps);
        Assert.Equal(2, decision.ProgressAfter.SystemsVisited);
        Assert.Equal(decision.Plan.DistanceLy, decision.ProgressAfter.DistanceLy, 6);
        Assert.Null(decision.Gates.FirstDenied);
    }

    [Fact]
    public void Gates_CoverRangeTimeRiskAndCreativeBypass()
    {
        (UniverseMapModel map, UniverseNode star, UniverseNode target) = LocalRoute();
        NavigationTarget destination = NavigationTarget.FromMapNode(target);

        var rangeCap = new TravelCapability
        {
            Tech = JumpTech.Standard,
            JumpRangeLy = 0.1,
            FuelCapacity = 1000.0,
        };
        MapTravelOrder rangeOrder = Order(star, destination, rangeCap, 1000.0);
        TravelPlan rangePlan = TravelPlanner.Plan(map, rangeOrder);
        TravelGateReport range = TravelGateEvaluator.Evaluate(rangeOrder, rangePlan);
        Assert.False(range.IsAllowed);
        Assert.Equal(NavigationDenialReason.RangeExceeded, range.Reason);
        Assert.False(Assert.Single(range.Checks, c => c.Kind == TravelGateKind.Range).Allowed);

        var timeCap = new TravelCapability { Tech = JumpTech.Standard, MaxTravelSeconds = 1.0 };
        MapTravelOrder timeOrder = Order(star, destination, timeCap, 1000.0);
        TravelPlan timePlan = TravelPlanner.Plan(map, timeOrder);
        TravelGateReport time = TravelGateEvaluator.Evaluate(timeOrder, timePlan);
        Assert.Equal(NavigationDenialReason.TimeExceeded, time.Reason);
        Assert.False(Assert.Single(time.Checks, c => c.Kind == TravelGateKind.Time).Allowed);

        var riskCap = new TravelCapability
        {
            Tech = JumpTech.Standard,
            RiskPerJump = 0.5,
            MaxRisk = 0.2,
            FuelCapacity = 1000.0,
        };
        MapTravelOrder riskOrder = Order(star, destination, riskCap, 1000.0);
        TravelPlan riskPlan = TravelPlanner.Plan(map, riskOrder);
        TravelGateReport risk = TravelGateEvaluator.Evaluate(riskOrder, riskPlan);
        Assert.Equal(NavigationDenialReason.RiskTooHigh, risk.Reason);
        Assert.False(Assert.Single(risk.Checks, c => c.Kind == TravelGateKind.Risk).Allowed);

        var creativeProgress = TravelProgress.Create(Seed, 0.0);
        MapTravelOrder creativeOrder = Order(
            star,
            NavigationTarget.FromMapNode(map.GetSystem(12, 0)!),
            creativeProgress.Capability,
            creativeProgress.Fuel,
            creative: true);
        TravelJumpDecision creative = TravelJumpPlanner.Prepare(map, creativeProgress, creativeOrder);
        Assert.True(creative.IsAllowed);
        Assert.True(creative.Plan.IsCreative);
        Assert.Equal(creativeProgress, creative.ProgressAfter);
    }

    [Fact]
    public void Progress_JsonRoundTrip_IsInvariantAndRejectsFutureSchema()
    {
        var progress = new TravelProgress
        {
            WorldSeed = Seed,
            Tech = JumpTech.PhysicsHack,
            Fuel = 123.456,
            CompletedJumps = 12,
            SystemsVisited = 7,
            ResearchPoints = 4,
            DistanceLy = 987.654,
        };
        string json = progress.ToJson();
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"tech\":2", json, StringComparison.Ordinal);
        Assert.Contains("123.456", json, StringComparison.Ordinal);

        TravelProgress restored = TravelProgress.FromJson(json);
        Assert.Equal(progress.Tech, restored.Tech);
        Assert.Equal(progress.Fuel, restored.Fuel, 9);
        Assert.Equal(progress.CompletedJumps, restored.CompletedJumps);
        Assert.Equal(progress.SystemsVisited, restored.SystemsVisited);
        Assert.Equal(progress.ResearchPoints, restored.ResearchPoints);
        Assert.Equal(progress.DistanceLy, restored.DistanceLy, 9);

        string future = json.Replace("\"schemaVersion\":1", "\"schemaVersion\":99", StringComparison.Ordinal);
        Assert.Throws<System.IO.InvalidDataException>(() => TravelProgress.FromJson(future));
        Assert.False(TravelProgress.TryFromJson("{ не json", out TravelProgress? broken, out string error));
        Assert.Null(broken);
        Assert.NotEmpty(error);

        // Некорректная технология не роняет загрузку: нормализация откатывает к Standard.
        string brokenTech = "{\"worldSeed\":1,\"tech\":42,\"fuel\":5,\"completedJumps\":0,\"systemsVisited\":1,\"researchPoints\":0,\"distanceLy\":0,\"schemaVersion\":1}";
        TravelProgress safe = TravelProgress.FromJson(brokenTech);
        Assert.Equal(JumpTech.Standard, safe.Tech);
    }

    [Fact]
    public void SaveGame_TravelBlock_RoundTripsAndStaysBackwardCompatible()
    {
        TravelProgress progress = new TravelProgress
        {
            WorldSeed = Seed,
            Tech = JumpTech.PartialLightCheat,
            Fuel = 88.5,
            CompletedJumps = 5,
            SystemsVisited = 3,
            ResearchPoints = 1,
            DistanceLy = 42.0,
        };
        string json = progress.ToJson();

        SaveGame save = SaveGame.CreateNew("Пилот", Seed);
        Assert.Null(save.Travel);
        save.Travel = json;
        string serialized = SaveSerializer.ToJson(save);
        SaveGame? restored = SaveSerializer.FromJson(serialized);
        Assert.NotNull(restored);
        Assert.Equal(json, restored!.Travel);
        Assert.Equal(SaveGame.CurrentVersion, restored.Version);

        Assert.True(TravelProgress.TryFromJson(restored.Travel, out TravelProgress? loaded, out _));
        Assert.NotNull(loaded);
        Assert.Equal(progress.Tech, loaded!.Tech);
        Assert.Equal(progress.Fuel, loaded.Fuel, 9);

        string legacy = SaveSerializer.ToJson(SaveGame.CreateNew("Пилот", Seed));
        Assert.DoesNotContain("Travel", legacy, StringComparison.Ordinal);
        SaveGame? legacySave = SaveSerializer.FromJson(legacy);
        Assert.NotNull(legacySave);
        Assert.Null(legacySave!.Travel);
    }

    [Fact]
    public void TravelSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = System.IO.Path.Combine(root!, "src", "Core", "Travel");
        string[] files = System.IO.Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "HashCode.Combine",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };
        foreach (string file in files)
        {
            string text = System.IO.File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }

        Assert.Contains(files, f => f.EndsWith("TravelProgress.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("TravelProgression.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("TravelGates.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("TravelJumpPlanner.cs", StringComparison.Ordinal));
    }

    private static string? FindRepoRoot()
    {
        System.IO.DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}