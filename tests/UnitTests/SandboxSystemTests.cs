using System;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxSystemTests
{
    [Fact]
    public void SinglePlayer_EnableAndDisable_WritesAudit()
    {
        var system = new SandboxSystem(
            5UL,
            SandboxAuthority.SinglePlayer("qa", "Тестер"),
            SandboxServerPolicy.CreateDefault());

        SandboxDecision enable = system.TryEnable(null, string.Empty, 10L);

        Assert.True(enable.Allowed);
        Assert.True(system.IsActive);
        Assert.True(system.Session.SaveFlag.IsSandbox);
        Assert.Equal("локальная песочница", system.Session.Reason);
        Assert.Equal(1, system.Audit.Count);
        Assert.True(system.Audit.Last!.Allowed);
        Assert.Equal(SandboxOperationKind.Enable, system.Audit.Last.Operation);

        SandboxDecision disable = system.TryDisable("QA закончил", 20L);

        Assert.True(disable.Allowed);
        Assert.False(system.IsActive);
        Assert.False(system.Session.SaveFlag.IsSandbox);
        Assert.Equal(20L, system.Session.DeactivatedAtSecond);
        Assert.Equal(2, system.Audit.Count);
        Assert.True(system.Audit.Last!.Allowed);
    }

    [Fact]
    public void ServerHost_NeedsEnabledPolicy()
    {
        var off = new SandboxSystem(
            5UL,
            SandboxAuthority.ServerHost("host-1", "Хост"),
            SandboxServerPolicy.CreateDefault());
        SandboxDecision denied = off.TryEnable(null, "QA песочница", 10L);

        var on = new SandboxSystem(
            5UL,
            SandboxAuthority.ServerHost("host-1", "Хост"),
            SandboxServerPolicy.CreateSandboxServer("secret"));
        SandboxDecision allowed = on.TryEnable(null, "QA песочница", 10L);

        Assert.False(denied.Allowed);
        Assert.Equal(SandboxDenialReason.ServerPolicyDisabled, denied.Reason);
        Assert.False(off.IsActive);
        Assert.True(allowed.Allowed);
        Assert.True(on.IsActive);
        Assert.True(on.Session.ServerAuthorized);
    }

    [Fact]
    public void ServerHost_RequiresReasonWhenPolicySaysSo()
    {
        var system = new SandboxSystem(
            5UL,
            SandboxAuthority.ServerHost("host-1", "Хост"),
            SandboxServerPolicy.CreateSandboxServer("secret"));

        SandboxDecision decision = system.TryEnable(null, string.Empty, 10L);

        Assert.False(decision.Allowed);
        Assert.Equal(SandboxDenialReason.ReasonRequired, decision.Reason);
        Assert.False(system.IsActive);
        Assert.Equal(1, system.Audit.Count);
        Assert.False(system.Audit.Last!.Allowed);
    }

    [Fact]
    public void RemoteAdmin_WithToken_CanEnableInSandboxRoom()
    {
        var system = new SandboxSystem(
            5UL,
            SandboxAuthority.RemoteClient(PlayerRole.Admin, hasValidToken: true, actorId: "admin-7", actorName: "Админ"),
            SandboxServerPolicy.CreateSandboxServer("secret"),
            roomCode: "AB12");

        SandboxDecision decision = system.TryEnable(null, "QA песочная комната", 10L);

        Assert.True(decision.Allowed);
        Assert.True(system.IsActive);
        Assert.True(system.Session.ServerAuthorized);
        Assert.Equal("AB12", system.Session.RoomCode);
        Assert.Equal(PlayerRole.Admin, system.Audit.Last!.Role);
        Assert.Equal(5UL, system.Audit.Last.WorldSeed);
        Assert.Empty(system.Session.Validate());
    }

    [Fact]
    public void Apply_WhenInactive_IsDeniedAndAudited()
    {
        var system = new SandboxSystem(
            5UL,
            SandboxAuthority.SinglePlayer("qa", "Тестер"),
            SandboxServerPolicy.CreateDefault());

        SandboxRequestResult result = system.TryApply(
            new SandboxGrant(SandboxGrantKind.Credits, string.Empty, 10.0, "QA выдача"),
            10L);

        Assert.False(result.Accepted);
        Assert.Equal(SandboxDenialReason.SandboxNotActive, result.Reason);
        Assert.Equal(1, system.Audit.Count);
        Assert.False(system.Audit.Last!.Allowed);
    }

    [Fact]
    public void Apply_Grant_WhenActive_IsAcceptedAuditedAndExportable()
    {
        var system = new SandboxSystem(
            5UL,
            SandboxAuthority.SinglePlayer("qa", "Тестер"),
            SandboxServerPolicy.CreateDefault());
        system.TryEnable(null, "QA песочница", 10L);

        SandboxRequestResult result = system.TryApply(
            new SandboxGrant(SandboxGrantKind.Credits, string.Empty, 100.0, "QA выдача"),
            30L);

        Assert.True(result.Accepted);
        Assert.Equal(100.0, result.EffectiveAmount);
        Assert.Equal(2, system.Audit.Count);
        Assert.True(system.Audit.Last!.Allowed);
        Assert.Equal(SandboxOperationKind.GrantCredits, system.Audit.Last.Operation);
        Assert.Equal(SandboxFeature.FreeCredits, system.Audit.Last.Feature);

        SandboxSessionState restoredSession = SandboxSessionState.FromJson(system.ExportSessionJson());
        SandboxAuditLog restoredAudit = SandboxAuditLog.FromJson(system.ExportAuditJson());
        Assert.Equal(system.Session.SessionId, restoredSession.SessionId);
        Assert.True(restoredSession.Active);
        Assert.Equal(2, restoredAudit.Count);
    }

    [Fact]
    public void FeatureToggle_ControlsWhetherRequestsAreAllowed()
    {
        var system = new SandboxSystem(
            5UL,
            SandboxAuthority.SinglePlayer("qa", "Тестер"),
            SandboxServerPolicy.CreateDefault());
        system.TryEnable(SandboxRules.None, "QA пустая песочница", 10L);

        SandboxRequestResult denied = system.TryApply(
            new SandboxGrant(SandboxGrantKind.Credits, string.Empty, 10.0, "QA выдача"),
            20L);
        SandboxDecision toggle = system.TrySetFeature(
            SandboxFeature.FreeCredits,
            enabled: true,
            "QA включил кредиты",
            30L);
        SandboxRequestResult allowed = system.TryApply(
            new SandboxGrant(SandboxGrantKind.Credits, string.Empty, 10.0, "QA выдача"),
            40L);

        Assert.False(denied.Accepted);
        Assert.Equal(SandboxDenialReason.FeatureNotAllowed, denied.Reason);
        Assert.True(toggle.Allowed);
        Assert.True(allowed.Accepted);
        Assert.True(system.Rules.Allows(SandboxFeature.FreeCredits));
        Assert.Equal(4, system.Audit.Count);
        Assert.False(system.Audit.Entries[1].Allowed);
        Assert.True(system.Audit.Entries[2].Allowed);
        Assert.True(system.Audit.Entries[3].Allowed);
    }
}