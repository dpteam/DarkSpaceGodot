using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>
/// Сквозная проверка поверхности и планетных диковин: детерминированный участок с руинами
/// и поселением, локальный контакт/лут и сериализация получившихся данных через
/// <see cref="PlanetsExtraSaveState"/> (без запуска движка и без изменения снимка мира).
/// </summary>
public sealed class SurfaceSettlementIntegrationTests
{
    [Fact]
    public void SurfaceFeatures_RoundTripThroughPlanetsExtraSave_AndSession()
    {
        const ulong planetSeed = 0x51A7_1234UL;
        const ulong siteSeed = 0xC0FF_EE01UL;
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(
            planetSeed,
            PlanetType.Oceanic,
            1.0,
            siteSeed,
            LandingSiteKind.OpenGround,
            hasLife: true);
        Assert.Equal(SurfaceLayoutGenerator.PoiCount, layout.Points.Count);
        Assert.Equal(5, SurfaceInteraction.TotalCollectibles(layout));
        Assert.NotEmpty(layout.Features);

        List<StructureInstance> structures = layout.Features
            .Where(feature => feature.Structure is not null)
            .Select(feature => feature.Structure!)
            .ToList();
        List<SettlementInstance> settlements = layout.Features
            .Where(feature => feature.Settlement is not null)
            .Select(feature => feature.Settlement!)
            .ToList();
        Assert.NotEmpty(structures);
        Assert.NotEmpty(settlements);

        string json = PlanetsExtraSaveState.Capture(null, structures, settlements).ToJson();
        PlanetsExtraSaveState restored = PlanetsExtraSaveState.FromJson(json);
        Assert.Equal(structures.Count, restored.ToStructures().Count);
        Assert.Equal(settlements.Count, restored.ToSettlements().Count);

        var session = new SurfaceFeatureSession();
        SurfaceFeature settlement = layout.Features.First(feature => feature.IsSettlement);
        SurfaceFeatureInteraction contact = session.Interact(settlement);
        Assert.True(contact.FirstVisit);
        Assert.Equal(SurfaceFeatureStatus.Contacted, session.StatusOf(settlement.Id));
        Assert.NotEmpty(contact.Message);

        foreach (SurfaceFeature ruin in layout.Features.Where(feature => feature.IsRuin && feature.HasLoot))
        {
            SurfaceFeatureInteraction inspect = session.Interact(ruin);
            Assert.True(inspect.InspectedNow);
            SurfaceFeatureInteraction loot = session.Interact(ruin);
            Assert.True(loot.LootedNow);
            break;
        }

        Assert.NotEmpty(session.Journal);
        Assert.NotEmpty(session.LastJournalEntry);
    }

    [Fact]
    public void SurfaceFeatures_BiomeRuinAndSettlementReaction_AreCompatible()
    {
        const ulong planetSeed = 0x51A7_1234UL;
        const ulong siteSeed = 0xC0FF_EE01UL;

        SurfaceLayout ice = SurfaceLayoutGenerator.Create(
            planetSeed,
            PlanetType.Ice,
            1.0,
            siteSeed,
            LandingSiteKind.OpenGround,
            hasLife: false);
        SurfaceFeature? frozen = ice.Features.FirstOrDefault(
            feature => feature.IsRuin && feature.Structure?.Kind == StructureKind.FrozenRuin);
        Assert.NotNull(frozen);
        SurfaceFeature? dome = ice.Features.FirstOrDefault(feature => feature.IsSettlement);
        Assert.NotNull(dome);
        Assert.Equal(SettlementKind.DomeHabitat, dome!.Settlement!.Kind);
        Assert.NotEmpty(dome.ReactionLines);
        Assert.NotNull(dome.Disposition);

        SurfaceLayout volcanic = SurfaceLayoutGenerator.Create(
            planetSeed,
            PlanetType.Volcanic,
            1.0,
            siteSeed,
            LandingSiteKind.OpenGround,
            hasLife: false);
        Assert.Contains(
            volcanic.Features,
            feature => feature.IsRuin && feature.Structure?.Kind == StructureKind.BurntRuin);

        SurfaceLayout ocean = SurfaceLayoutGenerator.Create(
            planetSeed,
            PlanetType.Oceanic,
            1.0,
            siteSeed,
            LandingSiteKind.OpenGround,
            hasLife: true);
        Assert.Contains(
            ocean.Features,
            feature => feature.IsRuin && feature.Structure?.Kind == StructureKind.OvergrownRuin);
        SurfaceFeature tribalOrCity = ocean.Features.First(feature => feature.IsSettlement);
        Assert.NotNull(tribalOrCity.Settlement);
        Assert.NotEmpty(tribalOrCity.ReactionLines);
    }
}