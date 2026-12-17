using System;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxPermissionsTests
{
    [Fact]
    public void Roles_HaveExpectedTitlesAndPermissionMaps()
    {
        Assert.Equal("Игрок", SandboxPermissions.Title(PlayerRole.Player));
        Assert.Equal("Хост", SandboxPermissions.Title(PlayerRole.Host));
        Assert.Equal("Администратор", SandboxPermissions.Title(PlayerRole.Admin));
        Assert.Equal("Разработчик", SandboxPermissions.Title(PlayerRole.Developer));
        Assert.True(SandboxPermissions.IsValidRole(PlayerRole.Developer));
        Assert.False(SandboxPermissions.IsValidRole((PlayerRole)99));

        Assert.Equal(SandboxPermission.None, SandboxPermissions.ForRole(PlayerRole.Player));
        Assert.True(SandboxPermissions.Has(PlayerRole.Host, SandboxPermission.EnableSandbox));
        Assert.True(SandboxPermissions.Has(PlayerRole.Host, SandboxPermission.Spawn));
        Assert.True(SandboxPermissions.Has(PlayerRole.Host, SandboxPermission.ViewAudit));
        Assert.False(SandboxPermissions.Has(PlayerRole.Host, SandboxPermission.ConfigureServer));
        Assert.True(SandboxPermissions.Has(PlayerRole.Admin, SandboxPermission.ConfigureServer));
        Assert.True(SandboxPermissions.Has(PlayerRole.Developer, SandboxPermission.All));

        var invalid = new SandboxAuthority((PlayerRole)99, false, false, true, true, true, "bad", "Bad");
        SandboxDecision invalidDecision = invalid.CheckEnable(
            SandboxServerPolicy.CreateSandboxServer("secret"));
        Assert.False(invalidDecision.Allowed);
        Assert.Equal(SandboxDenialReason.RoleNotAllowed, invalidDecision.Reason);
    }

    [Fact]
    public void SinglePlayer_PlayerCanEnableWithWarning()
    {
        SandboxAuthority authority = SandboxAuthority.SinglePlayer("qa", "Тестер");

        SandboxDecision decision = authority.CheckEnable(SandboxServerPolicy.CreateDefault());

        Assert.True(decision.Allowed);
        Assert.Equal(SandboxPermission.EnableSandbox, decision.Required);
        Assert.Contains("не учитываются", decision.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SinglePlayer_CanBeDisabledByPolicy()
    {
        var policy = new SandboxServerPolicy { AllowSinglePlayer = false };

        SandboxDecision decision = SandboxAuthority.SinglePlayer().CheckEnable(policy);

        Assert.False(decision.Allowed);
        Assert.Equal(SandboxDenialReason.ServerPolicyDisabled, decision.Reason);
    }

    [Fact]
    public void ServerHost_CannotEnableWhenPolicyIsOff()
    {
        SandboxDecision decision = SandboxAuthority.ServerHost().CheckEnable(SandboxServerPolicy.CreateDefault());

        Assert.False(decision.Allowed);
        Assert.Equal(SandboxDenialReason.ServerPolicyDisabled, decision.Reason);
    }

    [Fact]
    public void RemoteAdmin_NeedsTokenOrAllowlist()
    {
        SandboxServerPolicy policy = SandboxServerPolicy.CreateSandboxServer("secret");

        SandboxDecision noToken = SandboxAuthority.RemoteClient(PlayerRole.Admin)
            .CheckEnable(policy);
        SandboxDecision withToken = SandboxAuthority.RemoteClient(PlayerRole.Admin, hasValidToken: true)
            .CheckEnable(policy);
        SandboxDecision allowlisted = SandboxAuthority.RemoteClient(PlayerRole.Admin, isAllowlisted: true)
            .CheckEnable(policy);

        Assert.False(noToken.Allowed);
        Assert.Equal(SandboxDenialReason.TokenRequired, noToken.Reason);
        Assert.True(withToken.Allowed);
        Assert.True(allowlisted.Allowed);
    }

    [Fact]
    public void RemoteClient_CannotSelfEnableByDefaultButOptInWorks()
    {
        SandboxServerPolicy policy = SandboxServerPolicy.CreateSandboxServer("secret");

        SandboxDecision denied = SandboxAuthority.RemoteClient(PlayerRole.Player).CheckEnable(policy);
        Assert.False(denied.Allowed);
        Assert.Equal(SandboxDenialReason.RoleNotAllowed, denied.Reason);

        policy.AllowClientSelfEnable = true;
        SandboxDecision allowed = SandboxAuthority.RemoteClient(PlayerRole.Player).CheckEnable(policy);
        Assert.True(allowed.Allowed);
        Assert.Contains("явно разрешил", allowed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CheckSpawnTeleportAndFeature_RespectRulesAndPolicy()
    {
        SandboxAuthority host = SandboxAuthority.ServerHost();
        SandboxServerPolicy policy = SandboxServerPolicy.CreateSandboxServer("secret");

        SandboxDecision noSpawn = host.CanSpawn(policy, SandboxRules.None);
        SandboxDecision spawn = host.CanSpawn(policy, SandboxRules.CreateDefault());
        SandboxDecision noTeleport = host.CanTeleport(policy, SandboxRules.None);
        SandboxDecision teleport = host.CanTeleport(policy, SandboxRules.CreateDefault());
        SandboxDecision noFeature = host.CanUse(
            SandboxFeature.FreeCredits,
            SandboxRules.None,
            policy);
        SandboxDecision feature = host.CanUse(
            SandboxFeature.FreeCredits,
            SandboxRules.CreateDefault(),
            policy);

        Assert.Equal(SandboxDenialReason.FeatureNotAllowed, noSpawn.Reason);
        Assert.True(spawn.Allowed);
        Assert.Equal(SandboxDenialReason.FeatureNotAllowed, noTeleport.Reason);
        Assert.True(teleport.Allowed);
        Assert.Equal(SandboxDenialReason.FeatureNotAllowed, noFeature.Reason);
        Assert.True(feature.Allowed);
    }
}