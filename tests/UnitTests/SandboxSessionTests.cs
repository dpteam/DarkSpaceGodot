using System;
using System.IO;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxSessionTests
{
    [Fact]
    public void CreateDisabled_IsInactiveWithNormalFlag()
    {
        SandboxSessionState state = SandboxSessionState.CreateDisabled(5UL);

        Assert.Equal(SandboxMode.Off, state.Mode);
        Assert.False(state.Active);
        Assert.False(state.SaveFlag.IsSandbox);
        Assert.Empty(state.SaveFlag.Space);
        Assert.False(state.Isolation.IsFullyIsolated);
        Assert.Empty(state.Validate());
    }

    [Fact]
    public void CreateActivated_FillsSessionSaveFlagAndIsolation()
    {
        SandboxAuthority authority = SandboxAuthority.SinglePlayer("qa", "Тестер");

        SandboxSessionState state = SandboxSessionState.CreateActivated(
            5UL,
            authority,
            SandboxRules.CreateDefault(),
            120L,
            "проверка песочницы",
            serverAuthorized: false);

        Assert.Equal(SandboxMode.On, state.Mode);
        Assert.True(state.Active);
        Assert.True(SandboxSessionIds.IsValid(state.SessionId));
        Assert.Equal(authority.ActorId, state.ActorId);
        Assert.Equal(authority.ActorName, state.ActorName);
        Assert.Equal(120L, state.ActivatedAtSecond);
        Assert.True(state.SaveFlag.IsSandbox);
        Assert.Equal(state.SessionId, state.SaveFlag.SessionId);
        Assert.Equal(5UL, state.SaveFlag.WorldSeed);
        Assert.Equal(SandboxSaveSpace.Namespace, state.SaveFlag.Space);
        Assert.True(state.Isolation.IsFullyIsolated);
        Assert.Empty(state.Validate());
    }

    [Fact]
    public void SessionIds_AreDeterministicAndValid()
    {
        string first = SandboxSessionIds.Create(7UL, "qa", 10L);
        string same = SandboxSessionIds.Create(7UL, "qa", 10L);
        string otherActor = SandboxSessionIds.Create(7UL, "qa-2", 10L);
        string otherTime = SandboxSessionIds.Create(7UL, "qa", 11L);

        Assert.Equal(first, same);
        Assert.NotEqual(first, otherActor);
        Assert.NotEqual(first, otherTime);
        Assert.Equal(32, first.Length);
        Assert.True(SandboxSessionIds.IsValid(first));
        Assert.False(SandboxSessionIds.IsValid(null));
        Assert.False(SandboxSessionIds.IsValid("not-hex"));
    }

    [Fact]
    public void Normalize_RepairsTamperedActiveState()
    {
        SandboxSessionState state = SandboxSessionState.CreateActivated(
            5UL,
            SandboxAuthority.SinglePlayer("qa", "Тестер"),
            SandboxRules.CreateDefault(),
            120L,
            "проверка песочницы",
            serverAuthorized: false);
        state.Active = false;
        state.SessionId = string.Empty;
        state.SaveFlag = SandboxSaveFlag.Normal(5UL);
        state.Isolation = SandboxProgressIsolation.Normal;
        state.ActivatedAtSecond = -10L;
        state.DeactivatedAtSecond = -5L;
        state.Rules.Features |= (SandboxFeature)(1 << 30);
        state.Rules.MaxSpawnCount = 9_999;

        state.Normalize();

        Assert.True(state.Active);
        Assert.True(SandboxSessionIds.IsValid(state.SessionId));
        Assert.True(state.SaveFlag.IsSandbox);
        Assert.Equal(state.SessionId, state.SaveFlag.SessionId);
        Assert.Equal(SandboxSaveSpace.Namespace, state.SaveFlag.Space);
        Assert.True(state.Isolation.IsFullyIsolated);
        Assert.Equal(0L, state.ActivatedAtSecond);
        Assert.Equal(0L, state.DeactivatedAtSecond);
        Assert.Equal(SandboxFeature.None, state.Rules.Features & ~SandboxFeature.All);
        Assert.Equal(SandboxLimits.MaxSpawnCount, state.Rules.MaxSpawnCount);
        Assert.Empty(state.Validate());
    }

    [Fact]
    public void Json_RoundTripAndMigrationFromV0()
    {
        SandboxSessionState state = SandboxSessionState.CreateActivated(
            5UL,
            SandboxAuthority.SinglePlayer("qa", "Тестер"),
            SandboxRules.CreateDefault(),
            120L,
            "проверка песочницы",
            serverAuthorized: false);
        string json = SandboxSessionState.ToJson(state);
        SandboxSessionState restored = SandboxSessionState.FromJson(json);

        Assert.Equal(json, SandboxSessionState.ToJson(restored));
        Assert.Equal(state.SessionId, restored.SessionId);
        Assert.True(restored.Active);

        const string legacy = """
            {"schemaVersion":0,"mode":0,"active":true,"worldSeed":7,"actorId":"qa","actorName":"QA","actorRole":2,"activatedAtSecond":120,"reason":"миграция"}
            """;
        SandboxSessionState migrated = SandboxSessionState.FromJson(legacy);

        Assert.Equal(SandboxSessionState.CurrentSchemaVersion, migrated.SchemaVersion);
        Assert.True(migrated.Active);
        Assert.Equal(SandboxMode.On, migrated.Mode);
        Assert.True(SandboxSessionIds.IsValid(migrated.SessionId));
        Assert.True(migrated.SaveFlag.IsSandbox);
        Assert.True(migrated.Isolation.IsFullyIsolated);
        Assert.Empty(migrated.Validate());
    }

    [Fact]
    public void Json_RejectsFutureAndBrokenData()
    {
        SandboxSessionState state = SandboxSessionState.CreateDisabled(5UL);
        string json = SandboxSessionState.ToJson(state);
        string future = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);

        Assert.Throws<ArgumentNullException>(() => SandboxSessionState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => SandboxSessionState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SandboxSessionState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => SandboxSessionState.FromJson("{"));
        Assert.Throws<InvalidDataException>(() => SandboxSessionState.FromJson(future));
        Assert.False(SandboxSessionState.TryFromJson(null, out _));
        Assert.False(SandboxSessionState.TryFromJson("{", out _));
        Assert.False(SandboxSessionState.TryFromJson(future, out _));
    }
}