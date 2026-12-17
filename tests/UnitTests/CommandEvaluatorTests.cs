using DarkSpace.Core.Commands;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты прав, песочницы, подтверждений и аудита команд.</summary>
public sealed class CommandEvaluatorTests
{
    [Fact]
    public void SinglePlayer_PlayerElevatedToHost_CanUseMoney()
    {
        var service = new CommandService();
        CommandInvocation invocation = service.Evaluate(
            "/money 1000",
            CommandTestKit.Single(confirmed: true));
        Assert.True(invocation.Allowed);
        Assert.Equal(PlayerRole.Host, invocation.EffectiveRole);
        Assert.Equal(CommandDecisionStatus.Allow, invocation.Decision.Status);
        Assert.Equal(CommandAuditKind.Economy, invocation.Decision.AuditKind);
    }

    [Fact]
    public void RemotePlayer_CannotUseMoney()
    {
        var service = new CommandService();
        SandboxAuthority player = SandboxAuthority.RemoteClient(
            PlayerRole.Player,
            actorId: "p1",
            actorName: "Игрок");
        CommandContext context = CommandTestKit.Server(
            player,
            CommandTestKit.SandboxPolicy(),
            confirmed: true);
        CommandInvocation invocation = service.Evaluate("/money 10", context);
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.RoleNotAllowed, invocation.Decision.Reason);
    }

    [Fact]
    public void AdminWithToken_CanSetRelationship()
    {
        var service = new CommandService();
        CommandContext context = CommandTestKit.Server(
            CommandTestKit.RemoteAdmin(),
            CommandTestKit.SandboxPolicy(),
            confirmed: true);
        CommandInvocation invocation = service.Evaluate("/setRelationship 500", context);
        Assert.True(invocation.Allowed);
        Assert.Equal(PlayerRole.Admin, invocation.EffectiveRole);
    }

    [Fact]
    public void Developer_CanUseDebugUi()
    {
        var service = new CommandService();
        CommandContext context = CommandTestKit.WithRole(
            PlayerRole.Developer,
            confirmed: true,
            rules: SandboxRules.Everything);
        CommandInvocation invocation = service.Evaluate("/debugUI on", context);
        Assert.True(invocation.Allowed);
        Assert.Equal(CommandAuditKind.Debug, invocation.Decision.AuditKind);
    }

    [Fact]
    public void SandboxDisabled_DeniesWorldCommand()
    {
        var service = new CommandService();
        CommandInvocation invocation = service.Evaluate(
            "/money 10",
            CommandTestKit.Single(sandbox: false, confirmed: true));
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.SandboxDisabled, invocation.Decision.Reason);
    }

    [Fact]
    public void MissingSandboxFeature_DeniesMoney()
    {
        var service = new CommandService();
        var rules = new SandboxRules { Features = SandboxFeature.Teleport };
        CommandInvocation invocation = service.Evaluate(
            "/money 10",
            CommandTestKit.Single(confirmed: true, rules: rules));
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.FeatureNotAllowed, invocation.Decision.Reason);
    }

    [Fact]
    public void MoneyRequiresConfirmation()
    {
        var service = new CommandService();
        CommandInvocation invocation = service.Evaluate(
            "/money 10",
            CommandTestKit.Single(confirmed: false));
        Assert.True(invocation.NeedsConfirmation);
        Assert.Equal(CommandDecisionStatus.NeedsConfirm, invocation.Decision.Status);
        Assert.Equal(CommandDenialReason.ConfirmationRequired, invocation.Decision.Reason);
    }

    [Fact]
    public void QueryAllowedWithoutSandbox()
    {
        var service = new CommandService();
        CommandInvocation invocation = service.Evaluate(
            "/listSpecies",
            CommandTestKit.Single(sandbox: false));
        Assert.True(invocation.Allowed);
        Assert.Equal(CommandDenialReason.None, invocation.Decision.Reason);
    }

    [Fact]
    public void DebugUiRequiresOverlayFeature()
    {
        var service = new CommandService();
        CommandContext context = CommandTestKit.WithRole(
            PlayerRole.Developer,
            confirmed: true,
            rules: SandboxRules.CreateDefault());
        CommandInvocation invocation = service.Evaluate("/debugUI on", context);
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.FeatureNotAllowed, invocation.Decision.Reason);
    }

    [Fact]
    public void HostCannotUseAdminCommand()
    {
        var service = new CommandService();
        CommandInvocation invocation = service.Evaluate(
            "/setRelationship 100",
            CommandTestKit.Single(confirmed: true));
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.RoleNotAllowed, invocation.Decision.Reason);
    }

    [Fact]
    public void ServerPolicyDisabled_DeniesHostCommand()
    {
        var service = new CommandService();
        CommandContext context = CommandTestKit.Server(
            SandboxAuthority.ServerHost(),
            SandboxServerPolicy.CreateDefault(),
            confirmed: true);
        CommandInvocation invocation = service.Evaluate("/money 10", context);
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.ServerPolicyDenied, invocation.Decision.Reason);
        Assert.Equal(SandboxDenialReason.ServerPolicyDisabled, invocation.Decision.SandboxReason);
    }

    [Fact]
    public void RemoteAdminWithoutToken_Denied()
    {
        var service = new CommandService();
        CommandContext context = CommandTestKit.Server(
            CommandTestKit.RemoteAdmin(hasToken: false),
            CommandTestKit.SandboxPolicy(),
            confirmed: true);
        CommandInvocation invocation = service.Evaluate("/money 10", context);
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.TokenRequired, invocation.Decision.Reason);
        Assert.Equal(SandboxDenialReason.TokenRequired, invocation.Decision.SandboxReason);
    }

    [Fact]
    public void Audit_RecordsAllowedDeniedAndConfirmation()
    {
        var service = new CommandService();
        service.Evaluate("/listSpecies", CommandTestKit.Single(sandbox: false, second: 10));
        service.Evaluate("/money 10", CommandTestKit.Single(second: 11));
        service.Evaluate("/money 10", CommandTestKit.Single(second: 12, confirmed: true));

        Assert.Equal(3, service.Audit.Entries.Count);
        Assert.True(service.Audit.Entries[0].Allowed);
        Assert.Equal(CommandDecisionStatus.NeedsConfirm, service.Audit.Entries[1].Status);
        Assert.Equal(CommandDenialReason.ConfirmationRequired, service.Audit.Entries[1].Reason);
        Assert.Equal(11L, service.Audit.Entries[1].GameSecond);
        Assert.True(service.Audit.Entries[2].Allowed);
        Assert.Equal("10", service.Audit.Entries[2].Arguments);
        Assert.Equal(service.Audit.Entries[2], service.Audit.Last);
    }

    [Fact]
    public void CatalogState_RecordsCountsAndRecentCommands()
    {
        var service = new CommandService();
        service.Evaluate("/listSpecies", CommandTestKit.Single(sandbox: false));
        service.Evaluate("/money 10", CommandTestKit.Single(confirmed: false));
        service.Evaluate("/money 10", CommandTestKit.Single(confirmed: true));

        Assert.Equal(3L, service.Catalog.TotalEvaluations);
        Assert.Equal(2L, service.Catalog.AllowedCount);
        Assert.Equal(0L, service.Catalog.DeniedCount);
        Assert.Equal(1L, service.Catalog.ConfirmationCount);
        Assert.Equal("money", service.Catalog.LastCommandKey);
        Assert.Equal("money", service.Catalog.RecentKeys[0]);
        Assert.Equal("listSpecies", service.Catalog.RecentKeys[1]);
    }

    [Fact]
    public void DisabledCommand_IsDenied()
    {
        var service = new CommandService();
        Assert.True(service.Catalog.Disable("money"));
        CommandInvocation invocation = service.Evaluate(
            "/money 10",
            CommandTestKit.Single(confirmed: true));
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.CommandDisabled, invocation.Decision.Reason);
    }

    [Fact]
    public void Invocation_CreatesSandboxAuditDraft()
    {
        var service = new CommandService();
        CommandInvocation invocation = service.Evaluate(
            "/money 100",
            CommandTestKit.Single(confirmed: true));
        SandboxAuditDraft draft = invocation.ToSandboxAuditDraft();
        Assert.Equal(SandboxOperationKind.GrantCredits, draft.Operation);
        Assert.Equal(SandboxFeature.FreeCredits, draft.Feature);
        Assert.True(draft.Allowed);
        Assert.Contains("/money 100", draft.Detail);
        Assert.Equal(CommandTestKit.WorldSeed, draft.WorldSeed);
        Assert.Equal(PlayerRole.Host, draft.Role);
    }

    [Fact]
    public void UnknownCommand_AuditKeepsReason()
    {
        var service = new CommandService();
        CommandInvocation invocation = service.Evaluate("/nope", CommandTestKit.Single());
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.UnknownCommand, invocation.Decision.Reason);
        Assert.Equal(string.Empty, service.Audit.Last!.CommandKey);
        Assert.Equal(CommandDenialReason.UnknownCommand, service.Audit.Last.Reason);
    }

    [Fact]
    public void ParseError_AuditKeepsCommandAndReason()
    {
        var service = new CommandService();
        CommandInvocation invocation = service.Evaluate(
            "/day 0",
            CommandTestKit.Single(confirmed: true));
        Assert.False(invocation.Allowed);
        Assert.Equal(CommandDenialReason.ArgumentOutOfRange, invocation.Decision.Reason);
        Assert.Equal("day", service.Audit.Last!.CommandKey);
        Assert.Equal("day", invocation.Parse.Key);
    }

    [Fact]
    public void ResolveEffectiveRole_SinglePlayerGetsHost()
    {
        Assert.Equal(
            PlayerRole.Host,
            CommandService.ResolveEffectiveRole(SandboxAuthority.SinglePlayer()));
        Assert.Equal(
            PlayerRole.Player,
            CommandService.ResolveEffectiveRole(
                SandboxAuthority.RemoteClient(PlayerRole.Player)));
        Assert.Equal(
            PlayerRole.Admin,
            CommandService.ResolveEffectiveRole(
                new SandboxAuthority(PlayerRole.Admin, true, false, false, false, false, "a", "A")));
    }

    }