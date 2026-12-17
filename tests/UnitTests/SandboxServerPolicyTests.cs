using System;
using System.IO;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxServerPolicyTests
{
    [Fact]
    public void DefaultPolicy_IsDisabledAndSafe()
    {
        SandboxServerPolicy policy = SandboxServerPolicy.CreateDefault();

        Assert.False(policy.Enabled);
        Assert.False(policy.AllowClientSelfEnable);
        Assert.True(policy.AllowSinglePlayer);
        Assert.True(policy.AllowSandboxRooms);
        Assert.True(policy.RequireAdminToken);
        Assert.False(policy.RequireTokenForHost);
        Assert.Equal(4, policy.MaxSandboxRooms);
        Assert.Equal(4, policy.MaxPlayersPerSandboxRoom);
        Assert.Equal(PlayerRole.Host, policy.MinimumServerRole);
        Assert.Empty(policy.AdminToken);
        Assert.Empty(policy.Validate());
        Assert.False(policy.EvaluateRoom(SandboxRoomKind.Sandbox, 0).Allowed);
        Assert.Equal(
            SandboxDenialReason.ServerPolicyDisabled,
            policy.EvaluateRoom(SandboxRoomKind.Sandbox, 0).Reason);
        Assert.True(policy.EvaluateRoom(SandboxRoomKind.Normal, 0).Allowed);
    }

    [Fact]
    public void CreateSandboxServer_EnablesAndMatchesToken()
    {
        SandboxServerPolicy policy = SandboxServerPolicy.CreateSandboxServer("secret-token", SandboxRules.Everything);

        Assert.True(policy.Enabled);
        Assert.True(policy.MatchesToken("secret-token"));
        Assert.False(policy.MatchesToken("secret-token "));
        Assert.False(policy.MatchesToken("wrong"));
        Assert.False(policy.MatchesToken(null));
        Assert.False(policy.MatchesToken(string.Empty));
        Assert.Equal(SandboxFeature.All, policy.DefaultRules.Features);

        SandboxRoomDecision room = policy.EvaluateRoom(SandboxRoomKind.Sandbox, 0);
        Assert.True(room.Allowed);
        Assert.Equal(policy.MaxPlayersPerSandboxRoom, room.MaxPlayers);
        SandboxRoomDecision full = policy.EvaluateRoom(
            SandboxRoomKind.Sandbox,
            policy.MaxSandboxRooms);
        Assert.False(full.Allowed);
        Assert.Equal(SandboxDenialReason.ServerLimitReached, full.Reason);
    }

    [Fact]
    public void Normalize_ClampsLimitsAndCleansLists()
    {
        var policy = new SandboxServerPolicy
        {
            Enabled = true,
            MaxSandboxRooms = -3,
            MaxPlayersPerSandboxRoom = 99,
            MinimumServerRole = (PlayerRole)99,
            AdminToken = "  token  ",
            AdminPlayerIds = { 2, 2, -1, 1 },
            AdminNames = { " Alice ", "alice", string.Empty },
            DefaultRules = new SandboxRules
            {
                Features = (SandboxFeature)(1 << 30),
                MaxSpawnCount = 0,
            },
        };

        policy.Normalize();

        Assert.Equal(1, policy.MaxSandboxRooms);
        Assert.Equal(SandboxServerPolicy.MaxPlayersLimit, policy.MaxPlayersPerSandboxRoom);
        Assert.Equal(PlayerRole.Host, policy.MinimumServerRole);
        Assert.Equal("token", policy.AdminToken);
        Assert.Equal(new[] { 2, 1 }, policy.AdminPlayerIds);
        Assert.Equal(new[] { "Alice" }, policy.AdminNames);
        Assert.Equal(SandboxFeature.None, policy.DefaultRules.Features);
        Assert.Equal(1, policy.DefaultRules.MaxSpawnCount);
        Assert.True(policy.IsAdminAllowlisted(1, null));
        Assert.True(policy.IsAdminAllowlisted(0, "alice"));
        Assert.False(policy.IsAdminAllowlisted(3, "bob"));
    }

    [Fact]
    public void Validate_ReportsUnsafeEnabledPolicy()
    {
        var policy = new SandboxServerPolicy
        {
            Enabled = true,
            MaxSandboxRooms = 0,
            MaxPlayersPerSandboxRoom = 0,
        };

        var issues = policy.Validate();

        Assert.Contains(issues, issue => issue.Contains("комнат", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issues, issue => issue.Contains("игроков", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issues, issue => issue.Contains("без токена", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Json_WithoutSecret_OmitsTokenButKeepsSettings()
    {
        SandboxServerPolicy policy = SandboxServerPolicy.CreateSandboxServer("secret-token");
        policy.MaxSandboxRooms = 9;
        policy.MaxPlayersPerSandboxRoom = 6;

        string json = SandboxServerPolicy.ToJson(policy);

        Assert.DoesNotContain("secret-token", json, StringComparison.Ordinal);
        Assert.Contains("\"enabled\": true", json, StringComparison.Ordinal);
        Assert.Contains("\"maxSandboxRooms\": 9", json, StringComparison.Ordinal);

        SandboxServerPolicy restored = SandboxServerPolicy.FromJson(json);
        Assert.True(restored.Enabled);
        Assert.Equal(9, restored.MaxSandboxRooms);
        Assert.Equal(6, restored.MaxPlayersPerSandboxRoom);
        Assert.Empty(restored.AdminToken);
    }

    [Fact]
    public void Json_WithSecret_RoundTripsTokenAndRejectsBrokenData()
    {
        SandboxServerPolicy policy = SandboxServerPolicy.CreateSandboxServer("secret-token");

        string json = SandboxServerPolicy.ToJson(policy, includeSecret: true);
        SandboxServerPolicy restored = SandboxServerPolicy.FromJson(json);

        Assert.Equal("secret-token", restored.AdminToken);
        Assert.True(restored.MatchesToken("secret-token"));
        Assert.Throws<ArgumentNullException>(() => SandboxServerPolicy.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => SandboxServerPolicy.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SandboxServerPolicy.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => SandboxServerPolicy.FromJson("{"));

        string future = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => SandboxServerPolicy.FromJson(future));
        Assert.False(SandboxServerPolicy.TryFromJson(null, out _));
        Assert.False(SandboxServerPolicy.TryFromJson("{", out _));
        Assert.False(SandboxServerPolicy.TryFromJson(future, out _));
    }
}