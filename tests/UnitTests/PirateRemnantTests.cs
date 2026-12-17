using System;
using DarkSpace.Core.Sectants;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты пиратских остатков: мародёрство, чёрный рынок, миграция и респавн.</summary>
public sealed class PirateRemnantTests
{
    [Fact]
    public void Catalog_ValidatesAndCoversAllActivities()
    {
        Assert.True(PirateCatalog.Validate(out string? error), error);
        Assert.Equal(7, PirateCatalog.All.Count);
        for (int i = 0; i <= (int)PirateActivityKind.Respawn; i++)
        {
            PirateActivityDefinition def = PirateCatalog.Get((PirateActivityKind)i);
            Assert.Equal((PirateActivityKind)i, def.Kind);
            Assert.False(string.IsNullOrWhiteSpace(def.Name));
        }
    }

    [Fact]
    public void Create_HasFleetBasesAndBlackMarkets()
    {
        PirateSystem pirates = PirateSystem.Create(1UL);

        Assert.False(pirates.CanBeDestroyed);
        Assert.False(pirates.CanAlly);
        Assert.Equal(6, pirates.FleetStrength);
        PirateState state = pirates.CaptureState();
        Assert.Equal(3, state.BaseCount);
        Assert.Equal(2, state.BlackMarketCount);
        Assert.Equal(0, pirates.Raids);
    }

    [Fact]
    public void CannotDestroyOrAlly()
    {
        PirateSystem pirates = PirateSystem.Create(2UL);

        Assert.False(pirates.TryDestroy(out string destroyReason));
        Assert.False(pirates.TryAlly(out string allyReason));
        Assert.False(string.IsNullOrWhiteSpace(destroyReason));
        Assert.False(string.IsNullOrWhiteSpace(allyReason));
        Assert.Equal(-300, PirateCatalog.HostilityBaseline);
    }

    [Fact]
    public void Raid_ResultInvariants()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            PirateSystem pirates = PirateSystem.Create((ulong)seed);
            PirateRaidResult result = pirates.Execute(PirateActivityKind.RaidSettlement, 0, 1UL);

            if (!result.Success)
            {
                Assert.Equal(0, result.StolenCredits);
                Assert.Equal(0, result.StolenSpiceUnits);
                Assert.Equal(0, result.StolenArtifacts);
                Assert.Equal(0, result.SettlementDamage);
            }
            else
            {
                Assert.InRange(result.StolenCredits, 200, 800);
                Assert.InRange(result.SettlementDamage, 10, 40);
            }
        }
    }

    [Fact]
    public void SettlementRaid_CanSucceed_AcrossSeeds()
    {
        int successes = 0;
        for (int seed = 0; seed < 30; seed++)
        {
            PirateSystem pirates = PirateSystem.Create((ulong)seed);
            PirateRaidResult result = pirates.Execute(PirateActivityKind.RaidSettlement, 0, 1UL);
            if (result.Success)
            {
                successes++;
                Assert.True(result.StolenCredits > 0);
            }
        }

        Assert.True(successes > 0);
    }

    [Fact]
    public void RaidSpiceAndArtifact_UpdateStolenCounters()
    {
        bool spiceStolen = false;
        bool artifactStolen = false;
        for (int seed = 0; seed < 80; seed++)
        {
            PirateSystem pirates = PirateSystem.Create((ulong)seed);
            PirateRaidResult spice = pirates.Execute(PirateActivityKind.RaidSpice, 0, 1UL);
            if (spice.Success)
            {
                spiceStolen = true;
                Assert.InRange(spice.StolenSpiceUnits, 5, 20);
                Assert.True(pirates.StolenSpiceUnits >= spice.StolenSpiceUnits);
            }

            PirateRaidResult artifacts = pirates.Execute(PirateActivityKind.RaidArtifact, 0, 2UL);
            if (artifacts.Success && artifacts.StolenArtifacts > 0)
            {
                artifactStolen = true;
                Assert.Equal(1, artifacts.StolenArtifacts);
                Assert.Equal(1, pirates.StolenArtifacts);
            }
        }

        Assert.True(spiceStolen);
        Assert.True(artifactStolen);
    }

    [Fact]
    public void BlackMarket_SetsTradeImpact()
    {
        PirateSystem pirates = PirateSystem.Create(3UL);

        PirateRaidResult result = pirates.Execute(PirateActivityKind.BlackMarketTrade, 0, 1UL);

        Assert.True(result.Success);
        Assert.Equal(30, result.TradeImpactPermille);
        Assert.Equal(1, result.WantedRiskDelta);
        PirateTradeImpact impact = pirates.GetTradeImpact();
        Assert.True(impact.BlackMarketAvailable);
        Assert.Equal(30, impact.PriceBiasPermille);
        Assert.Equal(1000, impact.AvailabilityPermille);
        Assert.Equal(1, impact.WantedRisk);
    }

    [Fact]
    public void Migration_IncrementsWithoutTheft()
    {
        PirateSystem pirates = PirateSystem.Create(4UL);

        PirateRaidResult result = pirates.Execute(PirateActivityKind.Migration, 100, 1UL);

        Assert.True(result.Success);
        Assert.Equal(0, result.StolenCredits);
        Assert.Equal(1, pirates.Migrations);
        Assert.Equal(0, pirates.Raids);
    }

    [Fact]
    public void DefeatFleet_NeverZeroAndSchedulesRespawn()
    {
        PirateSystem pirates = PirateSystem.Create(5UL);
        Assert.False(pirates.DefeatFleet(0));

        bool suppressed = pirates.DefeatFleet(1000, second: 10);

        Assert.True(suppressed);
        Assert.Equal(1, pirates.FleetStrength);
        Assert.True(pirates.FleetStrength >= 1);
        Assert.Equal(1, pirates.Respawns);
        Assert.Equal(10L + new SectantConfig().PirateRespawnSeconds, pirates.CaptureState().RespawnAtSecond);
    }

    [Fact]
    public void AdvanceTo_RestoresFleet()
    {
        PirateSystem pirates = PirateSystem.Create(6UL);
        pirates.DefeatFleet(1000, second: 0);
        long respawnAt = pirates.CaptureState().RespawnAtSecond;

        Assert.False(pirates.AdvanceTo(respawnAt - 1));
        Assert.Equal(1, pirates.FleetStrength);
        Assert.True(pirates.AdvanceTo(respawnAt));
        Assert.Equal(5, pirates.FleetStrength);
        Assert.Equal(0L, pirates.CaptureState().RespawnAtSecond);
    }

    [Fact]
    public void TradeImpact_AfterRaid_AndWantedRiskClamps()
    {
        PirateSystem pirates = PirateSystem.Create(7UL);
        for (int i = 0; i < 10; i++)
        {
            pirates.Execute(PirateActivityKind.RaidResources, i, 1UL);
            PirateTradeImpact impact = pirates.GetTradeImpact();
            Assert.InRange(impact.PriceBiasPermille, -1000, 1000);
            Assert.InRange(impact.AvailabilityPermille, 0, 1000);
        }

        for (int i = 0; i < 10; i++)
        {
            pirates.Execute(PirateActivityKind.BlackMarketTrade, i, 1UL);
        }

        Assert.Equal(5, pirates.GetTradeImpact().WantedRisk);
    }

    [Fact]
    public void FromState_RoundTripAndNormalize()
    {
        PirateSystem pirates = PirateSystem.Create(8UL);
        pirates.Execute(PirateActivityKind.BlackMarketTrade, 0, 1UL);
        PirateSystem restored = PirateSystem.FromState(8UL, pirates.CaptureState());

        Assert.Equal(pirates.FleetStrength, restored.FleetStrength);
        Assert.Equal(pirates.Raids, restored.Raids);
        Assert.Equal(pirates.GetTradeImpact().WantedRisk, restored.GetTradeImpact().WantedRisk);

        var broken = new PirateState
        {
            FleetStrength = -5,
            BaseCount = 0,
            BlackMarketCount = -2,
            Raids = -3,
            StolenCredits = -10,
            RespawnAtSecond = -1,
            LastTradeImpactPermille = 5000,
            WantedRisk = 99,
        };
        broken.Normalize();

        Assert.Equal(1, broken.FleetStrength);
        Assert.Equal(1, broken.BaseCount);
        Assert.Equal(0, broken.BlackMarketCount);
        Assert.Equal(0, broken.Raids);
        Assert.Equal(0L, broken.StolenCredits);
        Assert.Equal(0L, broken.RespawnAtSecond);
        Assert.Equal(1000, broken.LastTradeImpactPermille);
        Assert.Equal(5, broken.WantedRisk);
    }
}