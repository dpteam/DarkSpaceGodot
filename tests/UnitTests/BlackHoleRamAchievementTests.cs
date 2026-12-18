using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты достижения «Бонус за безумный трюк»: пороги полной скорости, отсутствие ложных
/// срабатываний, детерминизм, метки каталога и сохранение.
/// </summary>
public sealed class BlackHoleRamAchievementTests
{
    private const string AchievementId = "ach-trick-blackhole";

    private static readonly ulong BlackHoleSeed = FindWorldSeed(SpectralClass.BlackHole);

    private static readonly ulong OrdinaryStarSeed = FindWorldSeed(SpectralClass.G);

    [Fact]
    public void Rule_CountsOnlyFullSpeedDestroyingRamIntoBlackHole()
    {
        double max = ShipPhysicsProfile.Default.MaxSpeed;
        double boundary = max * BlackHoleRamRule.MinimumSpeedFraction;

        Assert.True(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, max, max, shipDestroyed: true));
        Assert.True(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, boundary, max, shipDestroyed: true));

        // Другая звезда, другой контакт, корабль цел — не трюк.
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.G, ContactKind.Star, max, max, shipDestroyed: true));
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Planet, max, max, shipDestroyed: true));
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Station, max, max, shipDestroyed: true));
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, max, max, shipDestroyed: false));

        // Ниже 90 % максимальной скорости — не «полная скорость».
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, boundary * 0.999, max, shipDestroyed: true));
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, 0.0, max, shipDestroyed: true));

        // Нечисловые и вырожденные входы безопасно отклоняются.
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, double.NaN, max, shipDestroyed: true));
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, double.PositiveInfinity, max, shipDestroyed: true));
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, max, double.NaN, shipDestroyed: true));
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, max, 0.0, shipDestroyed: true));
        Assert.False(BlackHoleRamRule.IsFullSpeedBlackHoleRam(
            SpectralClass.BlackHole, ContactKind.Star, max, -max, shipDestroyed: true));
    }

    [Fact]
    public void WorldSimulation_FullSpeedRamIntoBlackHole_CountsOnceAndDestroys()
    {
        var sim = new WorldSimulation(BlackHoleSeed)
        {
            FlightMode = FlightMode.Newtonian,
            ApproachAssistEnabled = false,
        };
        Assert.Equal(SpectralClass.BlackHole, sim.SystemModel.System.Star);
        Assert.Equal(0, sim.BlackHoleRamAttempts);

        double contact = sim.SystemModel.StarRadius + ScaleModelV2.HullClearanceAu;
        V2TestKit.PlaceAt(
            sim,
            new Vector3D(contact + 0.015, 0.0, 0.0),
            new Vector3D(-1.0, 0.0, 0.0),
            ShipPhysicsProfile.Default.MaxSpeed);

        sim.Advance(1.0);

        Assert.True(sim.Destroyed);
        Assert.Equal(1, sim.BlackHoleRamAttempts);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.True(snapshot.Destroyed);
        Assert.InRange(snapshot.Position.Length, sim.SystemModel.StarRadius, contact + 1e-7);
    }

    [Fact]
    public void WorldSimulation_AssistedApproachToBlackHole_DoesNotCount()
    {
        // Штатный полёт с ассист-лимитером: полный газ, но тормозная кривая не даёт
        // подойти к чёрной дыре на 90 % максимальной скорости — это не «безумный трюк».
        var sim = new WorldSimulation(BlackHoleSeed);
        double contact = sim.SystemModel.StarRadius + ScaleModelV2.HullClearanceAu;
        V2TestKit.PlaceAt(
            sim,
            new Vector3D(contact + 0.03, 0.0, 0.0),
            new Vector3D(-1.0, 0.0, 0.0),
            ShipPhysicsProfile.Default.MaxSpeed);

        int guard = 0;
        while (!sim.Destroyed && guard++ < 5000)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        Assert.True(sim.Destroyed);
        Assert.Equal(0, sim.BlackHoleRamAttempts);
    }

    [Fact]
    public void WorldSimulation_FullSpeedRamIntoOrdinaryStar_DoesNotCount()
    {
        var sim = new WorldSimulation(OrdinaryStarSeed)
        {
            FlightMode = FlightMode.Newtonian,
            ApproachAssistEnabled = false,
        };
        Assert.Equal(SpectralClass.G, sim.SystemModel.System.Star);
        double contact = sim.SystemModel.StarRadius + ScaleModelV2.HullClearanceAu;
        V2TestKit.PlaceAt(
            sim,
            new Vector3D(contact + 0.015, 0.0, 0.0),
            new Vector3D(-1.0, 0.0, 0.0),
            ShipPhysicsProfile.Default.MaxSpeed);

        sim.Advance(1.0);

        Assert.True(sim.Destroyed);
        Assert.Equal(0, sim.BlackHoleRamAttempts);
    }

    [Fact]
    public void WorldSimulation_BlackHoleRamIsDeterministic()
    {
        var first = new WorldSimulation(BlackHoleSeed)
        {
            FlightMode = FlightMode.Newtonian,
            ApproachAssistEnabled = false,
        };
        var second = new WorldSimulation(BlackHoleSeed)
        {
            FlightMode = FlightMode.Newtonian,
            ApproachAssistEnabled = false,
        };
        double contact = first.SystemModel.StarRadius + ScaleModelV2.HullClearanceAu;
        var start = new Vector3D(contact + 0.015, 0.0, 0.0);
        var nose = new Vector3D(-1.0, 0.0, 0.0);

        V2TestKit.PlaceAt(first, start, nose, ShipPhysicsProfile.Default.MaxSpeed);
        V2TestKit.PlaceAt(second, start, nose, ShipPhysicsProfile.Default.MaxSpeed);
        first.Advance(1.0);
        second.Advance(1.0);

        Assert.Equal(first.BlackHoleRamAttempts, second.BlackHoleRamAttempts);
        Assert.Equal(1, first.BlackHoleRamAttempts);
        Assert.Equal(
            SnapshotDigest.Compute(first.CaptureSnapshot()),
            SnapshotDigest.Compute(second.CaptureSnapshot()));
    }

    [Fact]
    public void Service_UnlocksOneShotAchievementAndSavesProgress()
    {
        var service = new AchievementService();
        Assert.False(service.IsUnlocked(AchievementId));

        RewardsEvaluationResult first = service.RecordBlackHoleRamTrick(1, 123);
        Assert.Contains(first.NewlyUnlocked, d => d.Id == AchievementId);
        Assert.Equal(1, service.Stats.BlackHoleRamTricks);
        Assert.Equal(123, service.GetUnlockedAtSecond(AchievementId));

        RewardsEvaluationResult repeat = service.RecordBlackHoleRamTrick(1, 200);
        Assert.Empty(repeat.NewlyUnlocked);
        Assert.Equal(2, service.Stats.BlackHoleRamTricks);
        Assert.Equal(123, service.GetUnlockedAtSecond(AchievementId));

        // Отрицательное событие не считается и не открывает достижение.
        RewardsEvaluationResult negative = service.RecordBlackHoleRamTrick(-5, 300);
        Assert.Empty(negative.NewlyUnlocked);
        Assert.Equal(2, service.Stats.BlackHoleRamTricks);

        string json = service.ToJson();
        Assert.True(AchievementService.TryFromJson(json, out AchievementService restored));
        Assert.True(restored.IsUnlocked(AchievementId));
        Assert.Equal(2, restored.Stats.BlackHoleRamTricks);
        Assert.Equal(123, restored.GetUnlockedAtSecond(AchievementId));
    }

    [Fact]
    public void Catalog_DefinitionHasExpectedLabelsCategoryAndProgress()
    {
        AchievementDefinition definition = RewardCatalog.Get(AchievementId)!;
        Assert.Equal("Бонус за безумный трюк", definition.Title);
        Assert.Equal(AchievementCategory.Survival, definition.Category);
        Assert.Equal(AchievementTier.Silver, definition.Tier);
        Assert.Equal(RewardKind.Record, definition.Reward.Kind);
        Assert.Equal("record_trick_blackhole", definition.Reward.Id);
        Assert.False(definition.IsSecret);
        Assert.True(definition.CountsTowardPlatinum);
        Assert.Single(definition.Clauses);
        Assert.Equal(AchievementScope.Lifetime, definition.Clauses[0].Scope);
        Assert.Equal(AchievementMetric.BlackHoleRamTricks, definition.Clauses[0].Metric);
        Assert.Equal(AchievementComparison.AtLeast, definition.Clauses[0].Comparison);
        Assert.Equal(1, definition.Clauses[0].Threshold);
        Assert.Empty(RewardCatalog.Validate());

        Assert.Equal("Выживание", AchievementText.CategoryName(definition.Category));
        Assert.Contains("ДОСТИЖЕНИЕ: Бонус за безумный трюк", AchievementText.FormatToastTitle(definition));
        Assert.Contains("Таран чёрной дыры", AchievementText.FormatToastReward(definition));

        AchievementProgress empty = AchievementEvaluator.Evaluate(definition, RewardsTestKit.Context());
        Assert.False(empty.IsSatisfied);
        Assert.Equal(0, empty.Current);
        Assert.Equal(1, empty.Target);
        Assert.Equal(0.0, empty.Ratio);

        RewardsContext satisfying = RewardsTestKit.Context(stats => stats.BlackHoleRamTricks = 1);
        Assert.True(AchievementEvaluator.IsSatisfied(definition, satisfying));
        Assert.True(AchievementEvaluator.Evaluate(definition, satisfying).IsCompleted);
    }

    private static ulong FindWorldSeed(SpectralClass star)
    {
        for (ulong seed = 0; seed < 4096; seed++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(seed, 0);
            StarSystemModel model = StarSystemModel.Create(galaxy, 0);
            if (model.System.Star == star)
            {
                return seed;
            }
        }

        throw new InvalidOperationException($"Не найден мировой сид со звездой {star}.");
    }
}