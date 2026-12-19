using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Systems.Planets;
using Xunit;
using Xunit.Sdk;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты производных данных планет-сирот: исследования, контракты, стоянки, посадка и маршрут.</summary>
public sealed class PlanetsExtraPlanemoSurveyTests
{
    [Fact]
    public void Research_IsDeterministicAndInRange()
    {
        PlanemoInstance item = FindPlanemo(_ => true);
        PlanemoResearchReport first = PlanemoSurvey.Research(PlanetsExtraTestKit.DefaultWorldSeed, item);
        PlanemoResearchReport second = PlanemoSurvey.Research(PlanetsExtraTestKit.DefaultWorldSeed, item);

        Assert.Equal(first.Value, second.Value);
        Assert.Equal(first.FieldId, second.FieldId);
        Assert.Equal(first.FieldTitle, second.FieldTitle);
        Assert.Equal(first.Notes, second.Notes);
        Assert.InRange(first.Value, PlanemoSurvey.MinResearchValue, PlanemoSurvey.MaxResearchValue);
        Assert.False(string.IsNullOrWhiteSpace(first.FieldId));
        Assert.False(string.IsNullOrWhiteSpace(first.FieldTitle));
        Assert.Equal(2, first.Notes.Count);
        Assert.DoesNotContain("{0}", first.Notes[0], StringComparison.Ordinal);
        Assert.Contains(item.Name, first.Notes[0], StringComparison.Ordinal);
        Assert.Equal(first.Value >= PlanemoSurvey.PublishingThreshold, first.IsWorthPublishing);
    }

    [Fact]
    public void Research_ReactsToWorldSeedAndPlanemo()
    {
        (PlanemoInstance first, PlanemoInstance second) = FindTwoPlanemos();
        PlanemoResearchReport baseline = PlanemoSurvey.Research(PlanetsExtraTestKit.DefaultWorldSeed, first);
        PlanemoResearchReport changedWorld = PlanemoSurvey.Research(PlanetsExtraTestKit.DefaultWorldSeed ^ 0x77UL, first);
        PlanemoResearchReport changedPlanemo = PlanemoSurvey.Research(PlanetsExtraTestKit.DefaultWorldSeed, second);

        Assert.True(
            baseline != changedWorld || baseline != changedPlanemo,
            "Производные данные должны зависеть от сида мира и объекта.");
    }

    [Fact]
    public void Contract_IsOfferForPayloadAndNullForEmpty()
    {
        foreach (PlanemoInstance item in Collect(x => x.HasPayload, 6))
        {
            PlanemoContractOffer offer = Assert.IsType<PlanemoContractOffer>(
                PlanemoSurvey.Contract(PlanetsExtraTestKit.DefaultWorldSeed, item));
            Assert.InRange(offer.PayoutCredits, PlanemoSurvey.MinContractPayout, PlanemoSurvey.MaxContractPayout * 2.4);
            Assert.InRange(offer.DeadlineHours, 12, 72);
            Assert.True(offer.RequiredQuantity >= 1);
            Assert.False(string.IsNullOrWhiteSpace(offer.Title));
            Assert.Contains(item.Name, offer.Title, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(offer.Description));
            Assert.Equal(offer, PlanemoSurvey.Contract(PlanetsExtraTestKit.DefaultWorldSeed, item));
            Assert.NotEqual(0UL, offer.Id);
        }

        foreach (PlanemoInstance item in Collect(x => !x.HasPayload, 4))
        {
            Assert.Null(PlanemoSurvey.Contract(PlanetsExtraTestKit.DefaultWorldSeed, item));
        }
    }

    [Fact]
    public void BaseSite_IsDeterministicAndOnLandingGrid()
    {
        PlanemoInstance item = FindPlanemo(_ => true);
        PlanemoBaseSite first = PlanemoSurvey.BaseSite(PlanetsExtraTestKit.DefaultWorldSeed, item);
        PlanemoBaseSite second = PlanemoSurvey.BaseSite(PlanetsExtraTestKit.DefaultWorldSeed, item);

        Assert.Equal(first, second);
        Assert.False(string.IsNullOrWhiteSpace(first.Name));
        Assert.NotEqual(0UL, first.Id);
        Assert.Equal(0.0, first.LatitudeDeg % LandingSiteGenerator.GridStepDeg, 9);
        Assert.Equal(0.0, first.LongitudeDeg % LandingSiteGenerator.GridStepDeg, 9);
        Assert.InRange(first.LatitudeDeg, -90.0, 90.0);
        Assert.InRange(first.LongitudeDeg, -180.0, 180.0);
        Assert.Equal(0.0, first.HeadingDeg % 5.0, 9);
        Assert.True(first.SiteIndex >= 0);
    }

    [Fact]
    public void LandingSite_IsLandableOnlyAndCompatibleWithTerrain()
    {
        foreach (PlanemoInstance item in Collect(x => x.IsLandable, 6))
        {
            PlanemoLandingSite site = Assert.IsType<PlanemoLandingSite>(PlanemoSurvey.LandingSite(item));
            Assert.Equal(0.0, site.LatitudeDeg % LandingSiteGenerator.GridStepDeg, 9);
            Assert.Equal(0.0, site.LongitudeDeg % LandingSiteGenerator.GridStepDeg, 9);
            Assert.InRange(site.Direction.Length, 0.999999, 1.000001);
            Assert.InRange(site.ElevationKm, 0.0, PlanetTerrain.MaxElevationKm);
            Assert.InRange(site.HeadingDeg, 0.0, 359.0);
            Assert.Equal(site, PlanemoSurvey.LandingSite(item));

            PlanetData planet = PlanemoSurvey.SyntheticPlanet(item);
            Assert.Equal(item.Seed, planet.Seed);
            Assert.Equal(item.Biome, planet.Type);
            double elevation01 = PlanetTerrain.Elevation01(planet, site.Direction);
            if (!site.UsesPad)
            {
                Assert.Equal(elevation01 * PlanetTerrain.MaxElevationKm, site.ElevationKm, 9);
            }
            else
            {
                Assert.Equal(PlanetType.Oceanic, item.Biome);
                Assert.Equal(
                    LandingSiteGenerator.WaterMinElevation01 * PlanetTerrain.MaxElevationKm,
                    site.ElevationKm,
                    9);
            }
        }

        foreach (PlanemoInstance item in Collect(x => !x.IsLandable, 1))
        {
            Assert.Null(PlanemoSurvey.LandingSite(item));
        }
    }

    [Fact]
    public void Evaluate_AddsBaseOnlyWhenClaimed()
    {
        PlanemoInstance item = FindPlanemo(x => x.HasPayload && x.IsLandable);
        PlanemoSurveyResult fresh = PlanemoSurvey.Evaluate(PlanetsExtraTestKit.DefaultWorldSeed, item);
        PlanemoSurveyResult claimed = PlanemoSurvey.Evaluate(PlanetsExtraTestKit.DefaultWorldSeed, item, claimed: true);

        Assert.Null(fresh.BaseSite);
        Assert.NotNull(claimed.BaseSite);
        Assert.NotNull(claimed.LandingSite);
        Assert.Equal(fresh.Research.Value, claimed.Research.Value);
        Assert.Equal(fresh.Research.FieldId, claimed.Research.FieldId);
        Assert.Equal(fresh.Research.Notes, claimed.Research.Notes);
        Assert.Equal(fresh.Contract, claimed.Contract);
    }

    [Fact]
    public void Route_ReportsDistanceClosingAndEta()
    {
        PlanemoInstance item = FindPlanemo(_ => true);
        Vector3D target = item.PositionAt(0.0);

        // Корабль стоит на месте в точке цели: дистанция 0, ETA 0 (сближение).
        PlanemoRoutePlan onTarget = PlanemoRoute.Plan(item, target, Vector3D.Zero, 0.0, 1.0);
        Assert.Equal(0.0, onTarget.DistanceAu, 9);

        // Корабль в 2 а.е. от цели и движется с её скоростью: ETA = 2 / опорная скорость.
        Vector3D offset = new(2.0, 0.0, 0.0);
        PlanemoRoutePlan approach = PlanemoRoute.Plan(
            item,
            target + offset,
            item.VelocityAt(0.0),
            0.0,
            referenceSpeedAuPerSecond: 0.5);
        Assert.Equal(2.0, approach.DistanceAu, 6);
        Assert.False(approach.IsClosing);
        Assert.True(approach.HasEta);
        Assert.Equal(4.0, approach.EtaSeconds, 6);
        Assert.InRange(approach.TargetSpeedAuPerSecond, 0.0, double.MaxValue);

        // Летим к цели: скорость сближения положительна, ETA считается по ней.
        PlanemoRoutePlan closing = PlanemoRoute.Plan(
            item,
            target + offset,
            item.VelocityAt(0.0) + new Vector3D(-1.0, 0.0, 0.0),
            0.0,
            referenceSpeedAuPerSecond: 0.5);
        Assert.True(closing.IsClosing);
        Assert.Equal(1.0, closing.ClosingSpeedAuPerSecond, 6);
        Assert.Equal(2.0, closing.EtaSeconds, 6);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => PlanemoRoute.Plan(item, target, Vector3D.Zero, 0.0, referenceSpeedAuPerSecond: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PlanemoRoute.Plan(item, target, Vector3D.Zero, double.NaN));
    }

    [Fact]
    public void SurveyDomain_IsSeparatedFromPlanemoDomain()
    {
        const ulong worldSeed = PlanetsExtraTestKit.DefaultWorldSeed;
        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong planemoHash = PlanetsExtraSeeds.For(
            root,
            PlanetsExtraDomain.Planemo,
            PlanetsExtraSeeds.PackSystem(2, 5),
            PlanetsExtraSeeds.PurposePlanemoSpawn,
            0);
        ulong surveyHash = PlanetsExtraSeeds.For(
            root,
            PlanetsExtraDomain.Survey,
            PlanetsExtraSeeds.PackSystem(2, 5),
            PlanetsExtraSeeds.PurposeSurveyLandingSite,
            0);
        Assert.NotEqual(planemoHash, surveyHash);

        // Версии контента/правил входят в корневой сид: их изменение требует review golden.
        Assert.Equal(1, PlanetsExtraSeeds.ContentVersion);
        Assert.Equal(1, PlanetsExtraSeeds.RulesetVersion);
        Assert.Equal(
            DarkSpace.Core.Utils.SeedHelper.Combine(
                worldSeed,
                DarkSpace.Core.Utils.SeedHelper.FromString("planets-extra"),
                1UL,
                1UL),
            root);
    }

    private static PlanemoInstance FindPlanemo(Func<PlanemoInstance, bool> predicate)
        => Collect(predicate, 1)[0];

    private static (PlanemoInstance First, PlanemoInstance Second) FindTwoPlanemos()
    {
        IReadOnlyList<PlanemoInstance> items = Collect(_ => true, 2);
        return (items[0], items[1]);
    }

    private static IReadOnlyList<PlanemoInstance> Collect(Func<PlanemoInstance, bool> predicate, int count)
    {
        var result = new List<PlanemoInstance>(count);
        for (int system = 0; system < 800 && result.Count < count; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                2,
                system,
                PlanetsExtraTestKit.ForcedConfig());
            for (int i = 0; i < items.Count && result.Count < count; i++)
            {
                if (predicate(items[i]))
                {
                    result.Add(items[i]);
                }
            }
        }

        if (result.Count < count)
        {
            throw new XunitException($"Не нашлось {count} подходящих планет-сирот за 800 систем.");
        }

        return result;
    }
}