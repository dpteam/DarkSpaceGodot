using System;
using System.Collections.Generic;
using DarkSpace.Core.Companion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты состояния «Фаната Архитектора»: редкость спавна (1 из 19), детерминизм от
/// <c>(worldSeed, systemIndex)</c>, тайники, вербовка, снимок для сохранения и помощники для тестов.
/// </summary>
public sealed class CompanionStateTests
{
    [Fact]
    public void SpawnRarity_IsCloseToExpected_Over10000Seeds()
    {
        const int total = 10000;
        ulong[] worldSeeds = { 0x1234UL, 0x4F4459414C555441UL };
        foreach (ulong worldSeed in worldSeeds)
        {
            int hits = 0;
            for (int system = 0; system < total; system++)
            {
                if (FanCompanionState.IsSpawnStation(worldSeed, system))
                {
                    hits++;
                }
            }

            double expected = total * FanCompanionState.SpawnProbability;
            Assert.InRange(hits, expected * 0.75, expected * 1.25);
            Assert.InRange(hits, 400, 660);
        }

        Assert.Equal(19, FanCompanionState.SpawnOneIn);
        Assert.Equal(1.0 / 19.0, FanCompanionState.SpawnProbability, 12);
    }

    [Fact]
    public void SpawnRoll_IsDeterministic_AndDependsOnSeedAndSystem()
    {
        for (int system = 0; system < 64; system++)
        {
            bool a = FanCompanionState.IsSpawnStation(0x51A7UL, system);
            bool b = FanCompanionState.IsSpawnStation(0x51A7UL, system);
            Assert.Equal(a, b);
        }

        ulong seedA = 0x51A7UL;
        ulong seedB = 0x51A8UL;
        bool anyDifference = false;
        for (int system = 0; system < 64; system++)
        {
            if (FanCompanionState.IsSpawnStation(seedA, system) != FanCompanionState.IsSpawnStation(seedB, system))
            {
                anyDifference = true;
                break;
            }
        }

        Assert.True(anyDifference, "Спавн должен зависеть от мирового сида.");
        Assert.Throws<ArgumentOutOfRangeException>(() => FanCompanionState.IsSpawnStation(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FanCompanionState.ResolveHideout(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FanCompanionState.ResolveHideoutIndex(1, -7));
    }

    [Fact]
    public void Hideouts_AreValid_AndDeterministic()
    {
        Assert.True(FanCompanionState.Hideouts.Count >= 12);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var rooms = new HashSet<string>(StringComparer.Ordinal);
        foreach (FanHideout hideout in FanCompanionState.Hideouts)
        {
            Assert.True(ids.Add(hideout.Id), $"Дубликат id тайника: {hideout.Id}.");
            Assert.False(string.IsNullOrWhiteSpace(hideout.RoomId));
            Assert.False(string.IsNullOrWhiteSpace(hideout.RoomTitle));
            Assert.False(string.IsNullOrWhiteSpace(hideout.SpotDescription));
            Assert.InRange(hideout.Position.X, -18.5, 18.5);
            Assert.InRange(hideout.Position.Z, -15.5, 15.5);
            Assert.Equal(0.0, hideout.Position.Y);
            Assert.False(double.IsNaN(hideout.YawRadians) || float.IsInfinity(hideout.YawRadians));
            rooms.Add(hideout.RoomId);
        }

        Assert.True(rooms.Count >= 8);
        Assert.Contains("concourse", rooms);
        Assert.Contains("chapel", rooms);
        Assert.Contains("bar", rooms);
        Assert.Contains("crew_quarters", rooms);

        for (int system = 0; system < 40; system++)
        {
            int index = FanCompanionState.ResolveHideoutIndex(0xABCDUL, system);
            Assert.Equal(index, FanCompanionState.ResolveHideoutIndex(0xABCDUL, system));
            FanHideout hideout = FanCompanionState.ResolveHideout(0xABCDUL, system);
            Assert.Equal(index, hideout.Index);
            Assert.Same(FanCompanionState.Hideouts[index], hideout);
        }

        var visited = new HashSet<int>();
        for (int system = 0; system < 1000; system++)
        {
            visited.Add(FanCompanionState.ResolveHideoutIndex(0xABCDUL, system));
        }

        Assert.True(visited.Count >= 10, $"Тайники распределены слишком узко: {visited.Count}.");
    }

    [Fact]
    public void TryFindAtStation_RevealsHideoutOnlyOnSpawn()
    {
        const ulong worldSeed = 0x51A7UL;
        int spawnIndex = FanCompanionState.FindSpawnSystemIndex(worldSeed);
        Assert.True(spawnIndex >= 0);
        Assert.True(FanCompanionState.IsSpawnStation(worldSeed, spawnIndex));

        int nonSpawnIndex = -1;
        for (int system = 0; system < 500; system++)
        {
            if (!FanCompanionState.IsSpawnStation(worldSeed, system))
            {
                nonSpawnIndex = system;
                break;
            }
        }

        Assert.True(nonSpawnIndex >= 0);

        var state = new FanCompanionState();
        Assert.False(state.Found);
        Assert.False(state.Recruited);
        Assert.Null(state.Hideout);
        Assert.Null(state.FoundSystemIndex);

        Assert.Null(state.TryFindAtStation(worldSeed, nonSpawnIndex));
        Assert.False(state.Found);
        Assert.Null(state.Hideout);

        FanHideout? found = state.TryFindAtStation(worldSeed, spawnIndex);
        Assert.NotNull(found);
        Assert.True(state.Found);
        Assert.False(state.Recruited);
        Assert.Equal(spawnIndex, state.FoundSystemIndex);
        Assert.Same(found, state.Hideout);
        Assert.Equal(FanCompanionState.ResolveHideoutIndex(worldSeed, spawnIndex), found!.Index);

        // Повторный вызов для той же станции идемпотентен.
        FanHideout? again = state.TryFindAtStation(worldSeed, spawnIndex);
        Assert.Same(found, again);
        Assert.False(string.IsNullOrWhiteSpace(found.SpotDescription));

        // Найденный, но не завербованный фанат остаётся в своём тайнике, а не появляется на другой станции.
        int secondSpawn = FanCompanionState.FindSpawnSystemIndex(worldSeed, spawnIndex + 1);
        Assert.True(secondSpawn > spawnIndex);
        Assert.Null(state.TryFindAtStation(worldSeed, secondSpawn));
        Assert.Equal(spawnIndex, state.FoundSystemIndex);

        Assert.Throws<ArgumentOutOfRangeException>(() => state.TryFindAtStation(worldSeed, -1));
    }

    [Fact]
    public void Recruit_RequiresFound_ThenFollowsForever()
    {
        var empty = new FanCompanionState();
        Assert.False(empty.Recruit());
        Assert.False(empty.Recruited);

        Assert.True(FanCompanionState.TryCreateSpawnState(0x777UL, out FanCompanionState state, out int systemIndex));
        Assert.True(systemIndex >= 0);
        Assert.True(state.Found);
        Assert.False(state.Recruited);
        Assert.NotNull(state.Hideout);
        Assert.NotNull(state.TryFindAtStation(0x777UL, systemIndex));

        Assert.True(state.Recruit());
        Assert.True(state.Recruited);
        Assert.False(state.Recruit());
        Assert.Null(state.TryFindAtStation(0x777UL, systemIndex));

        state.Reset();
        Assert.False(state.Found);
        Assert.False(state.Recruited);
        Assert.Null(state.Hideout);
        Assert.Null(state.FoundSystemIndex);
    }

    [Fact]
    public void Snapshot_RoundTrip_PreservesState_AndNormalizesInvalid()
    {
        Assert.True(FanCompanionState.TryCreateSpawnState(0x888UL, out FanCompanionState state, out int systemIndex));
        FanCompanionSnapshot emptySnapshot = new FanCompanionState().ToSnapshot();
        Assert.Equal(new FanCompanionSnapshot(false, false, -1, -1), emptySnapshot);
        Assert.Equal(new FanCompanionSnapshot(false, false, -1, -1), FanCompanionState.FromSnapshot(emptySnapshot).ToSnapshot());

        FanCompanionSnapshot foundSnapshot = state.ToSnapshot();
        Assert.True(foundSnapshot.Found);
        Assert.False(foundSnapshot.Recruited);
        Assert.Equal(systemIndex, foundSnapshot.FoundSystemIndex);
        Assert.Equal(state.Hideout!.Index, foundSnapshot.HideoutIndex);

        FanCompanionState restored = FanCompanionState.FromSnapshot(foundSnapshot);
        Assert.True(restored.Found);
        Assert.False(restored.Recruited);
        Assert.Equal(state.FoundSystemIndex, restored.FoundSystemIndex);
        Assert.Equal(state.Hideout.Id, restored.Hideout!.Id);
        Assert.Equal(foundSnapshot, restored.ToSnapshot());

        Assert.True(state.Recruit());
        FanCompanionSnapshot recruitedSnapshot = state.ToSnapshot();
        FanCompanionState restoredRecruited = FanCompanionState.FromSnapshot(recruitedSnapshot);
        Assert.True(restoredRecruited.Found);
        Assert.True(restoredRecruited.Recruited);
        Assert.Equal(state.Hideout.Id, restoredRecruited.Hideout!.Id);
        Assert.Equal(recruitedSnapshot, restoredRecruited.ToSnapshot());

        FanCompanionState broken = FanCompanionState.FromSnapshot(new FanCompanionSnapshot(true, true, 3, 999));
        Assert.False(broken.Found);
        Assert.False(broken.Recruited);
        Assert.Null(broken.Hideout);
        Assert.Equal(new FanCompanionSnapshot(false, false, -1, -1), broken.ToSnapshot());
    }

    [Fact]
    public void TestHelpers_FindGuaranteedSpawn_Deterministically()
    {
        for (ulong worldSeed = 0; worldSeed < 16; worldSeed++)
        {
            int first = FanCompanionState.FindSpawnSystemIndex(worldSeed);
            Assert.InRange(first, 0, 4095);
            Assert.True(FanCompanionState.IsSpawnStation(worldSeed, first));
            Assert.Equal(first, FanCompanionState.FindSpawnSystemIndex(worldSeed));

            int later = FanCompanionState.FindSpawnSystemIndex(worldSeed, first + 1);
            Assert.True(later > first);
            Assert.True(FanCompanionState.IsSpawnStation(worldSeed, later));

            int limited = FanCompanionState.FindSpawnSystemIndex(worldSeed, 0, 1);
            Assert.Equal(FanCompanionState.IsSpawnStation(worldSeed, 0) ? 0 : -1, limited);

            Assert.True(FanCompanionState.TryCreateSpawnState(worldSeed, out FanCompanionState state, out int systemIndex));
            Assert.Equal(first, systemIndex);
            Assert.True(state.Found);
            Assert.False(state.Recruited);
            Assert.NotNull(state.Hideout);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => FanCompanionState.FindSpawnSystemIndex(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FanCompanionState.FindSpawnSystemIndex(1, 0, 0));
    }
}
