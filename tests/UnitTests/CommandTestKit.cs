using DarkSpace.Core.Commands;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Tests.Unit;

internal static class CommandTestKit
{
    public const ulong WorldSeed = 0xC0FFEEUL;

    public static CommandContext Single(
        bool sandbox = true,
        bool confirmed = false,
        SandboxRules? rules = null,
        long second = 100L)
        => CommandContext.SinglePlayer(
            worldSeed: WorldSeed,
            second: second,
            sandbox: sandbox,
            confirmed: confirmed,
            rules: rules ?? SandboxRules.CreateDefault());

    public static CommandContext WithRole(
        PlayerRole role,
        bool sandbox = true,
        bool confirmed = false,
        SandboxRules? rules = null,
        long second = 100L)
        => new()
        {
            Authority = new SandboxAuthority(role, true, false, false, false, false, "qa", "QA"),
            Rules = (rules ?? SandboxRules.Everything).Sanitized(),
            Policy = SandboxServerPolicy.CreateDefault(),
            SandboxEnabled = sandbox,
            Confirmed = confirmed,
            GameSecond = second,
            WorldSeed = WorldSeed,
        };

    public static CommandContext Server(
        SandboxAuthority authority,
        SandboxServerPolicy policy,
        bool sandbox = true,
        bool confirmed = false,
        SandboxRules? rules = null,
        long second = 100L)
        => CommandContext.Server(
            authority,
            policy,
            worldSeed: WorldSeed,
            second: second,
            sandbox: sandbox,
            confirmed: confirmed,
            rules: rules);

    public static SandboxServerPolicy SandboxPolicy(string token = "secret-token")
        => SandboxServerPolicy.CreateSandboxServer(token);

    public static SandboxAuthority RemoteAdmin(bool hasToken = true)
        => SandboxAuthority.RemoteClient(
            PlayerRole.Admin,
            hasValidToken: hasToken,
            actorId: "admin-1",
            actorName: "Админ");
}