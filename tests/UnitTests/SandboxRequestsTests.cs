using System;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxRequestsTests
{
    [Fact]
    public void GrantCreditsAndArchiCoin_ClampToLimits()
    {
        SandboxRules rules = SandboxRules.CreateDefault();
        rules.MaxCreditsPerGrant = 100.0;
        rules.MaxGrantQuantity = 50;

        SandboxRequestResult credits = new SandboxGrant(
            SandboxGrantKind.Credits,
            string.Empty,
            500.0,
            "QA выдача").Validate(rules);
        SandboxRequestResult small = new SandboxGrant(
            SandboxGrantKind.Credits,
            string.Empty,
            50.0,
            "QA выдача").Validate(rules);
        SandboxRequestResult archi = new SandboxGrant(
            SandboxGrantKind.ArchiCoin,
            string.Empty,
            500.0,
            "QA выдача").Validate(rules);

        Assert.True(credits.Accepted);
        Assert.True(credits.Clamped);
        Assert.Equal(100.0, credits.EffectiveAmount);
        Assert.False(small.Clamped);
        Assert.Equal(50.0, small.EffectiveAmount);
        Assert.True(archi.Accepted);
        Assert.True(archi.Clamped);
        Assert.Equal(50.0, archi.EffectiveAmount);
    }

    [Fact]
    public void GrantItem_RequiresTargetAndQuantity()
    {
        SandboxRules rules = SandboxRules.CreateDefault();
        rules.MaxGrantQuantity = 1_000;

        SandboxRequestResult noTarget = new SandboxGrant(
            SandboxGrantKind.Item,
            string.Empty,
            1.0,
            "QA выдача").Validate(rules);
        SandboxRequestResult zero = new SandboxGrant(
            SandboxGrantKind.Item,
            "medkit",
            0.0,
            "QA выдача").Validate(rules);
        SandboxRequestResult clamped = new SandboxGrant(
            SandboxGrantKind.Item,
            "medkit",
            5_000.0,
            "QA выдача").Validate(rules);

        Assert.Equal(SandboxDenialReason.InvalidTarget, noTarget.Reason);
        Assert.Equal(SandboxDenialReason.InvalidAmount, zero.Reason);
        Assert.True(clamped.Accepted);
        Assert.True(clamped.Clamped);
        Assert.Equal(1_000.0, clamped.EffectiveAmount);
    }

    [Fact]
    public void AllRequests_RequireReason()
    {
        SandboxRules rules = SandboxRules.CreateDefault();
        ISandboxRequest[] requests =
        {
            new SandboxGrant(SandboxGrantKind.Item, "medkit", 1.0, string.Empty),
            new SandboxSpawn(SandboxSpawnKind.Item, "medkit", 1, string.Empty),
            new SandboxTeleport(SandboxTeleportKind.System, 0, 0, -1, string.Empty),
            new SandboxChangeSystem(0, 0, string.Empty),
            new SandboxUnlock(SandboxUnlockKind.Recipe, "medkit", string.Empty),
            new SandboxMissionSelection("mission-1", -1, string.Empty),
        };

        foreach (ISandboxRequest request in requests)
        {
            SandboxRequestResult result = request.Validate(rules);
            Assert.False(result.Accepted, request.GetType().Name);
            Assert.Equal(SandboxDenialReason.ReasonRequired, result.Reason);
        }
    }

    [Fact]
    public void Spawn_ClampsAndValidatesKind()
    {
        SandboxRules rules = SandboxRules.CreateDefault();
        rules.MaxSpawnCount = 10;

        SandboxRequestResult clamped = new SandboxSpawn(
            SandboxSpawnKind.Npc,
            "npc-1",
            100,
            "QA спавн").Validate(rules);
        SandboxRequestResult zero = new SandboxSpawn(
            SandboxSpawnKind.Npc,
            "npc-1",
            0,
            "QA спавн").Validate(rules);
        SandboxRequestResult invalidKind = new SandboxSpawn(
            (SandboxSpawnKind)99,
            "npc-1",
            1,
            "QA спавн").Validate(rules);

        Assert.True(clamped.Accepted);
        Assert.True(clamped.Clamped);
        Assert.Equal(10, clamped.EffectiveCount);
        Assert.Equal(SandboxDenialReason.InvalidCount, zero.Reason);
        Assert.Equal(SandboxDenialReason.InvalidRequest, invalidKind.Reason);
    }

    [Fact]
    public void Teleport_ValidatesBounds()
    {
        SandboxRules rules = SandboxRules.CreateDefault();

        SandboxRequestResult planetBad = new SandboxTeleport(
            SandboxTeleportKind.Planet,
            0,
            0,
            SandboxLimits.MaxPlanetIndex + 1,
            "QA телепорт").Validate(rules);
        SandboxRequestResult galaxyBad = new SandboxTeleport(
            SandboxTeleportKind.System,
            SandboxLimits.MaxGalaxyIndex + 1,
            0,
            -1,
            "QA телепорт").Validate(rules);
        SandboxRequestResult systemBad = new SandboxTeleport(
            SandboxTeleportKind.System,
            0,
            -1,
            -1,
            "QA телепорт").Validate(rules);
        SandboxRequestResult systemOk = new SandboxTeleport(
            SandboxTeleportKind.System,
            0,
            3,
            -1,
            "QA телепорт").Validate(rules);
        SandboxRequestResult planetOk = new SandboxTeleport(
            SandboxTeleportKind.Planet,
            4,
            7,
            2,
            "QA телепорт").Validate(rules);

        Assert.Equal(SandboxDenialReason.InvalidIndex, planetBad.Reason);
        Assert.Equal(SandboxDenialReason.InvalidIndex, galaxyBad.Reason);
        Assert.Equal(SandboxDenialReason.InvalidIndex, systemBad.Reason);
        Assert.True(systemOk.Accepted);
        Assert.True(planetOk.Accepted);
        Assert.Contains("планета 2", planetOk.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Unlock_RequiresFeaturesAndTarget()
    {
        SandboxRequestResult noFeature = new SandboxUnlock(
            SandboxUnlockKind.Recipe,
            "medkit",
            "QA контент").Validate(SandboxRules.None);
        SandboxRequestResult noTarget = new SandboxUnlock(
            SandboxUnlockKind.Recipe,
            string.Empty,
            "QA контент").Validate(SandboxRules.CreateDefault());
        SandboxRequestResult recipe = new SandboxUnlock(
            SandboxUnlockKind.Recipe,
            "medkit",
            "QA контент").Validate(SandboxRules.CreateDefault());
        SandboxRequestResult all = new SandboxUnlock(
            SandboxUnlockKind.AllContent,
            string.Empty,
            "QA контент").Validate(SandboxRules.CreateDefault());

        Assert.Equal(SandboxDenialReason.FeatureNotAllowed, noFeature.Reason);
        Assert.Equal(SandboxDenialReason.InvalidTarget, noTarget.Reason);
        Assert.True(recipe.Accepted);
        Assert.True(all.Accepted);
    }

    [Fact]
    public void MissionSelection_RequiresIdOrOffer()
    {
        SandboxRules rules = SandboxRules.CreateDefault();

        SandboxRequestResult empty = new SandboxMissionSelection(string.Empty, -1, "QA миссия").Validate(rules);
        SandboxRequestResult byOffer = new SandboxMissionSelection(string.Empty, 5, "QA миссия").Validate(rules);
        SandboxRequestResult byId = new SandboxMissionSelection("mission-1", -1, "QA миссия").Validate(rules);
        SandboxRequestResult offerBad = new SandboxMissionSelection("mission-1", 300, "QA миссия").Validate(rules);

        Assert.Equal(SandboxDenialReason.InvalidTarget, empty.Reason);
        Assert.True(byOffer.Accepted);
        Assert.Contains("#5", byOffer.Message, StringComparison.Ordinal);
        Assert.True(byId.Accepted);
        Assert.Contains("mission-1", byId.Message, StringComparison.Ordinal);
        Assert.Equal(SandboxDenialReason.InvalidIndex, offerBad.Reason);
    }

    [Fact]
    public void Validator_CombinesAuthorityAndFeature()
    {
        SandboxServerPolicy policy = SandboxServerPolicy.CreateSandboxServer("secret");
        SandboxRules defaultRules = SandboxRules.CreateDefault();
        var grant = new SandboxGrant(SandboxGrantKind.Credits, string.Empty, 10.0, "QA выдача");

        SandboxRequestResult single = SandboxRequestValidator.Validate(
            grant,
            defaultRules,
            SandboxAuthority.SinglePlayer(),
            SandboxServerPolicy.CreateDefault());
        SandboxRequestResult client = SandboxRequestValidator.Validate(
            grant,
            defaultRules,
            SandboxAuthority.RemoteClient(PlayerRole.Player, actorId: "client-2"),
            policy);
        SandboxRequestResult host = SandboxRequestValidator.Validate(
            grant,
            defaultRules,
            SandboxAuthority.ServerHost(),
            policy);
        SandboxRequestResult noFeature = SandboxRequestValidator.Validate(
            grant,
            new SandboxRules { Features = SandboxFeature.SpawnItems },
            SandboxAuthority.SinglePlayer(),
            SandboxServerPolicy.CreateDefault());

        Assert.True(single.Accepted);
        Assert.False(client.Accepted);
        Assert.Equal(SandboxDenialReason.RoleNotAllowed, client.Reason);
        Assert.True(host.Accepted);
        Assert.False(noFeature.Accepted);
        Assert.Equal(SandboxDenialReason.FeatureNotAllowed, noFeature.Reason);
    }
}