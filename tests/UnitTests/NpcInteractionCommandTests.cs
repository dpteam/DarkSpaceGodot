using DarkSpace.Core.Interaction;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сингл-команд: разбор, права, подтверждения, аудит (без выполнения).</summary>
public sealed class NpcInteractionCommandTests
{
    private static InteractionCommandContext Context(
        bool sandbox = true,
        bool confirmed = false,
        SandboxFeature features = SandboxFeature.All,
        long second = 500L)
        => new()
        {
            GameSecond = second,
            SandboxEnabled = sandbox,
            Confirmed = confirmed,
            EnabledFeatures = features,
            WorldSeed = NpcInteractionTestKit.WorldSeed,
        };

    [Fact]
    public void Parse_HelpAndGive()
    {
        InteractionCommandParseResult help = InteractionCommandParser.Parse("/help");
        InteractionCommandParseResult give = InteractionCommandParser.Parse("/give gold 5");
        Assert.True(help.IsCommand);
        Assert.Equal(InteractionCommandKind.Help, help.Kind);
        Assert.True(help.IsValid);
        Assert.Empty(help.Arguments);
        Assert.Equal(InteractionCommandKind.Give, give.Kind);
        Assert.True(give.IsValid);
        Assert.Equal(2, give.Arguments.Count);
    }

    [Fact]
    public void Parse_SupportsRussianAliasesAndQuotes()
    {
        InteractionCommandParseResult sandbox = InteractionCommandParser.Parse("/песочница on");
        InteractionCommandParseResult quoted = InteractionCommandParser.Parse("/give \"старый мануал\" 2");
        Assert.Equal(InteractionCommandKind.Sandbox, sandbox.Kind);
        Assert.True(sandbox.IsValid);
        Assert.Equal("старый мануал", quoted.Arguments[0]);
        Assert.Equal("2", quoted.Arguments[1]);
    }

    [Fact]
    public void Parse_UnknownCommandAndPlainText()
    {
        InteractionCommandParseResult unknown = InteractionCommandParser.Parse("/nope");
        InteractionCommandParseResult text = InteractionCommandParser.Parse("привет, NPC");
        Assert.True(unknown.IsCommand);
        Assert.Equal(InteractionCommandKind.Unknown, unknown.Kind);
        Assert.False(unknown.IsValid);
        Assert.False(text.IsCommand);
        Assert.Equal("не команда", text.Error);
    }

    [Fact]
    public void Parse_ValidatesArguments()
    {
        Assert.False(InteractionCommandParser.Parse("/give gold wrong").IsValid);
        Assert.False(InteractionCommandParser.Parse("/time 99").IsValid);
        Assert.False(InteractionCommandParser.Parse("/sandbox maybe").IsValid);
        Assert.False(InteractionCommandParser.Parse("/give").IsValid);
    }

    [Fact]
    public void Evaluate_HelpAndSeedAvailableToPlayer()
    {
        var service = new InteractionCommandService();
        InteractionActor player = new() { Role = PlayerRole.Player };
        InteractionCommandResult help = service.Evaluate("/help", player, Context(sandbox: false));
        InteractionCommandResult seed = service.Evaluate("/seed", player, Context(sandbox: false));
        Assert.True(help.Allowed);
        Assert.True(seed.Allowed);
    }

    [Fact]
    public void Evaluate_PlayerCannotGiveInMultiplayer()
    {
        var service = new InteractionCommandService();
        InteractionActor player = new() { Role = PlayerRole.Player, IsRemoteClient = true };
        InteractionCommandResult result = service.Evaluate("/give gold 5", player, Context(confirmed: true));
        Assert.False(result.Allowed);
        Assert.Equal(InteractionDenialReason.NotEnoughRights, result.DenialReason);
    }

    [Fact]
    public void Evaluate_GiveRequiresSandbox()
    {
        var service = new InteractionCommandService();
        InteractionCommandResult result = service.Evaluate(
            "/give gold 5",
            InteractionActor.Host(),
            Context(sandbox: false, confirmed: true));
        Assert.False(result.Allowed);
        Assert.Equal(InteractionDenialReason.SandboxDisabled, result.DenialReason);
    }

    [Fact]
    public void Evaluate_GiveRequiresConfirmation()
    {
        var service = new InteractionCommandService();
        InteractionCommandResult result = service.Evaluate(
            "/give gold 5",
            InteractionActor.Host(),
            Context());
        Assert.False(result.Allowed);
        Assert.Equal(InteractionCommandStatus.ConfirmationRequired, result.Status);
        Assert.True(result.RequiresConfirmation);
    }

    [Fact]
    public void Evaluate_HostCanGiveWhenSandboxAndConfirmed()
    {
        var service = new InteractionCommandService();
        InteractionCommandResult result = service.Evaluate(
            "/give gold 5",
            InteractionActor.Host(),
            Context(confirmed: true));
        Assert.True(result.Allowed);
        Assert.Equal(InteractionCommandStatus.Allowed, result.Status);
        Assert.Equal(InteractionDenialReason.None, result.DenialReason);
    }

    [Fact]
    public void Evaluate_FeatureFlagCanDisableGive()
    {
        var service = new InteractionCommandService();
        InteractionCommandResult result = service.Evaluate(
            "/give gold 5",
            InteractionActor.Host(),
            Context(confirmed: true, features: SandboxFeature.Teleport));
        Assert.False(result.Allowed);
        Assert.Equal(InteractionDenialReason.FeatureNotAllowed, result.DenialReason);
    }

    [Fact]
    public void Evaluate_SpawnNeedsAdminButAdminAllowed()
    {
        var service = new InteractionCommandService();
        InteractionCommandResult host = service.Evaluate(
            "/spawn npc",
            InteractionActor.Host(),
            Context(confirmed: true));
        InteractionCommandResult admin = service.Evaluate(
            "/spawn npc",
            InteractionActor.Admin(),
            Context(confirmed: true));
        Assert.False(host.Allowed);
        Assert.Equal(InteractionDenialReason.NotEnoughRights, host.DenialReason);
        Assert.True(admin.Allowed);
    }

    [Fact]
    public void Evaluate_AchievementProtectedFromPlayer()
    {
        var service = new InteractionCommandService();
        InteractionCommandResult denied = service.Evaluate(
            "/achievement first_steps",
            InteractionActor.SinglePlayer(),
            Context(confirmed: true));
        InteractionCommandResult sandbox = service.Evaluate(
            "/sandbox on",
            InteractionActor.SinglePlayer(),
            Context(sandbox: false, confirmed: true));
        Assert.False(denied.Allowed);
        Assert.Equal(InteractionDenialReason.NotEnoughRights, denied.DenialReason);
        Assert.True(sandbox.Allowed);
    }

    [Fact]
    public void Audit_RecordsDeniedAndAllowedOperations()
    {
        var service = new InteractionCommandService();
        service.Evaluate("/seed", InteractionActor.SinglePlayer(), Context(sandbox: false, second: 10));
        service.Evaluate("/spawn npc", InteractionActor.Host(), Context(confirmed: true, second: 11));
        Assert.Equal(2, service.Audit.Entries.Count);
        Assert.True(service.Audit.Entries[0].Allowed);
        Assert.False(service.Audit.Entries[1].Allowed);
        Assert.Equal(InteractionCommandKind.Spawn, service.Audit.Entries[1].Command);
        Assert.Equal(11L, service.Audit.Entries[1].GameSecond);
        Assert.Equal(service.Audit.Entries[1], service.Audit.Last);
    }

    [Fact]
    public void Catalog_AllCommandsDocumented()
    {
        Assert.NotEmpty(InteractionCommandCatalog.All);
        foreach (InteractionCommandDefinition definition in InteractionCommandCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Usage));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.NotNull(InteractionCommandCatalog.Find(definition.Name));
            Assert.NotEmpty(definition.Aliases);
        }
    }
}