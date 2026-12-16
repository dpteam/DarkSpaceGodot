using System;
using System.Collections.Generic;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты матрицы отношений религий: базовые стойки, изменения, расколы и JSON.</summary>
public sealed class ReligionRelationsTests
{
    [Theory]
    [InlineData(1000, ReligionRelationKind.Allied)]
    [InlineData(600, ReligionRelationKind.Allied)]
    [InlineData(599, ReligionRelationKind.Friendly)]
    [InlineData(300, ReligionRelationKind.Friendly)]
    [InlineData(299, ReligionRelationKind.Neutral)]
    [InlineData(0, ReligionRelationKind.Neutral)]
    [InlineData(-99, ReligionRelationKind.Neutral)]
    [InlineData(-100, ReligionRelationKind.Cold)]
    [InlineData(-299, ReligionRelationKind.Cold)]
    [InlineData(-300, ReligionRelationKind.Hostile)]
    [InlineData(-599, ReligionRelationKind.Hostile)]
    [InlineData(-600, ReligionRelationKind.Anathema)]
    [InlineData(-1000, ReligionRelationKind.Anathema)]
    public void KindFromScore_UsesThresholds(int score, ReligionRelationKind expected)
    {
        Assert.Equal(expected, ReligionRelationsRules.KindFromScore(score));
    }

    [Fact]
    public void BaseScore_IsSymmetricAndInRange_ForAllPairs()
    {
        ReligionArchetype[] all = Enum.GetValues<ReligionArchetype>();
        foreach (ReligionArchetype first in all)
        {
            foreach (ReligionArchetype second in all)
            {
                int score = ReligionRelationsRules.BaseScore(first, second);
                Assert.InRange(score, -1000, 1000);
                Assert.Equal(score, ReligionRelationsRules.BaseScore(second, first));
            }
        }
    }

    [Fact]
    public void BaseScore_KeyArchetypePairs_HaveExpectedStances()
    {
        Assert.True(Kind(ReligionArchetype.Monotheism, ReligionArchetype.Monotheism) >= ReligionRelationKind.Cold);
        Assert.True(Kind(ReligionArchetype.ScientificAtheism, ReligionArchetype.ScientificAtheism) <= ReligionRelationKind.Friendly);
        Assert.True(Kind(ReligionArchetype.Monotheism, ReligionArchetype.Polytheism) >= ReligionRelationKind.Cold);
        Assert.True(Kind(ReligionArchetype.Monotheism, ReligionArchetype.ScientificAtheism) >= ReligionRelationKind.Cold);
        Assert.True(Kind(ReligionArchetype.ArchitectCult, ReligionArchetype.MachineCult) <= ReligionRelationKind.Friendly);
        Assert.True(Kind(ReligionArchetype.ArchitectCult, ReligionArchetype.VoidCult) >= ReligionRelationKind.Hostile);
        Assert.True(Kind(ReligionArchetype.Polytheism, ReligionArchetype.Syncretism) <= ReligionRelationKind.Friendly);
        Assert.True(Kind(ReligionArchetype.VoidCult, ReligionArchetype.MysteryCult) <= ReligionRelationKind.Friendly);
        Assert.True(Kind(ReligionArchetype.ArchitectCult, ReligionArchetype.PilgrimWay) <= ReligionRelationKind.Friendly);
        Assert.True(Kind(ReligionArchetype.AncestorCult, ReligionArchetype.HeroCult) <= ReligionRelationKind.Friendly);

        static ReligionRelationKind Kind(ReligionArchetype first, ReligionArchetype second)
            => ReligionRelationsRules.KindFromScore(ReligionRelationsRules.BaseScore(first, second));
    }

    [Fact]
    public void Build_ProducesSymmetricSortedMatrix_ForEveryPair()
    {
        ReligionDef[] religions =
        {
            ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 1UL),
            ReligionTestKit.SampleReligion(ReligionArchetype.Polytheism, religionSeed: 2UL),
            ReligionTestKit.SampleReligion(ReligionArchetype.MachineCult, religionSeed: 3UL),
            ReligionTestKit.SampleReligion(ReligionArchetype.VoidCult, religionSeed: 4UL),
            ReligionTestKit.SampleReligion(ReligionArchetype.Syncretism, religionSeed: 5UL),
        };

        ReligionRelations relations = ReligionRelations.Build(religions);
        Assert.Equal(10, relations.Count);
        for (int i = 0; i < relations.Count; i++)
        {
            ReligionRelationEntry entry = relations.Entries[i];
            Assert.True(entry.FirstId < entry.SecondId);
            Assert.False(entry.IsSchism);
            Assert.False(string.IsNullOrWhiteSpace(entry.Reason));
            Assert.InRange(entry.Score, -1000, 1000);
            Assert.Equal(entry.Kind, ReligionRelationsRules.KindFromScore(entry.Score));
            if (i > 0)
            {
                ReligionRelationEntry previous = relations.Entries[i - 1];
                bool ordered = previous.FirstId < entry.FirstId
                    || (previous.FirstId == entry.FirstId && previous.SecondId < entry.SecondId);
                Assert.True(ordered);
            }
        }

        ReligionRelationEntry? ab = relations.Get(religions[0].Id, religions[1].Id);
        ReligionRelationEntry? ba = relations.Get(religions[1].Id, religions[0].Id);
        Assert.NotNull(ab);
        Assert.Same(ab, ba);
        Assert.Null(relations.Get(religions[0].Id, religions[0].Id));
        Assert.Equal(ReligionRelationKind.Neutral, relations.GetKind(1UL, 2UL));
    }

    [Fact]
    public void Build_IsDeterministic()
    {
        ulong world = ReligionTestKit.WorldSeed;
        ReligionState first = ReligionStateFactory.Create(world);
        ReligionState second = ReligionStateFactory.Create(world);
        Assert.Equal(first.Relations.Count, second.Relations.Count);
        for (int i = 0; i < first.Relations.Count; i++)
        {
            Assert.Equal(first.Relations.Entries[i].FirstId, second.Relations.Entries[i].FirstId);
            Assert.Equal(first.Relations.Entries[i].SecondId, second.Relations.Entries[i].SecondId);
            Assert.Equal(first.Relations.Entries[i].Score, second.Relations.Entries[i].Score);
            Assert.Equal(first.Relations.Entries[i].Kind, second.Relations.Entries[i].Kind);
        }
    }

    [Fact]
    public void SetAndAdjust_ClampScore_AndRejectSelfOrMissingPair()
    {
        var relations = new ReligionRelations();
        Assert.True(relations.Set(10UL, 20UL, 5000, "дружба", 5L).Success);
        ReligionRelationEntry? entry = relations.Get(20UL, 10UL);
        Assert.NotNull(entry);
        Assert.Equal(10UL, entry!.FirstId);
        Assert.Equal(20UL, entry.SecondId);
        Assert.Equal(1000, entry.Score);
        Assert.Equal(ReligionRelationKind.Allied, entry.Kind);
        Assert.Equal(5L, entry.SinceDay);

        Assert.True(relations.Adjust(10UL, 20UL, -8000, "вражда", 6L).Success);
        Assert.Equal(-1000, relations.Get(10UL, 20UL)!.Score);
        Assert.Equal(ReligionRelationKind.Anathema, relations.Get(10UL, 20UL)!.Kind);
        Assert.Equal(6L, relations.Get(10UL, 20UL)!.SinceDay);

        ReligionResult self = relations.Set(10UL, 10UL, 100, "сам", 1L);
        Assert.False(self.Success);
        Assert.Equal(ReligionErrorCode.InvalidRelation, self.Code);
        Assert.False(string.IsNullOrWhiteSpace(self.Message));

        ReligionResult zero = relations.Set(0UL, 20UL, 100, "ноль", 1L);
        Assert.Equal(ReligionErrorCode.InvalidRelation, zero.Code);

        ReligionResult missing = relations.Adjust(10UL, 30UL, 10, "нет пары", 1L);
        Assert.Equal(ReligionErrorCode.InvalidRelation, missing.Code);
    }

    [Fact]
    public void MarkSchism_SetsAnathemaAndFlag()
    {
        var relations = new ReligionRelations();
        relations.Set(1UL, 2UL, 700, "союз", 0L);
        Assert.True(relations.MarkSchism(2UL, 1UL, 42L).Success);
        ReligionRelationEntry? entry = relations.Get(1UL, 2UL);
        Assert.NotNull(entry);
        Assert.True(entry!.IsSchism);
        Assert.Equal(ReligionRelationKind.Anathema, entry.Kind);
        Assert.True(entry.Score <= -700);
        Assert.Equal(42L, entry.SinceDay);
        Assert.Contains("схизма", entry.Reason, StringComparison.Ordinal);

        ReligionResult missing = relations.MarkSchism(1UL, 3UL, 1L);
        Assert.False(missing.Success);
        Assert.Equal(ReligionErrorCode.InvalidRelation, missing.Code);
    }

    [Fact]
    public void Normalize_DropsBrokenPairsDuplicatesAndClamps()
    {
        var empty = new ReligionRelations();
        empty.Normalize();
        Assert.Equal(0, empty.Count);

        var relations = new ReligionRelations();
        relations.Set(5UL, 3UL, 200, "a", 1L);
        relations.Set(4UL, 2UL, 900, "b", 2L);
        relations.Entries[0].Score = 5000;
        relations.Entries[1].Reason = "   ";
        relations.Normalize();
        Assert.Equal(2, relations.Count);
        Assert.Equal(2UL, relations.Entries[0].FirstId);
        Assert.Equal(4UL, relations.Entries[0].SecondId);
        Assert.Equal(1000, relations.Entries[0].Score);
        Assert.Equal(ReligionRelationKind.Allied, relations.Entries[0].Kind);
        Assert.Equal(3UL, relations.Entries[1].FirstId);
        Assert.Equal(5UL, relations.Entries[1].SecondId);
        Assert.Equal(string.Empty, relations.Entries[1].Reason);

        var broken = new ReligionRelationEntry(9UL, 9UL, 5000, (ReligionRelationKind)77, "", 0L);
        broken.Normalize();
        Assert.Equal(9UL, broken.FirstId);
        Assert.Equal(0UL, broken.SecondId);
        Assert.Equal(1000, broken.Score);
        Assert.Equal(ReligionRelationKind.Allied, broken.Kind);

        var entry = new ReligionRelationEntry(8UL, 3UL, 50, ReligionRelationKind.Allied, "  причина  ", 3L);
        entry.Normalize();
        Assert.Equal(3UL, entry.FirstId);
        Assert.Equal(8UL, entry.SecondId);
        Assert.Equal(ReligionRelationKind.Neutral, entry.Kind);
        Assert.Equal("причина", entry.Reason);
    }

    [Fact]
    public void Factory_SetsDiplomacyAlliesAndConflicts_FromMatrix()
    {
        ReligionState state = ReligionStateFactory.Create(ReligionTestKit.WorldSeed);
        Assert.Equal(6, state.Religions.Count);
        Assert.Equal(6, state.Organizations.Count);
        Assert.Equal(15, state.Relations.Count);
        foreach (ReligionOrg org in state.Organizations)
        {
            var seen = new HashSet<ulong>();
            foreach (ulong ally in org.Politics.Allies)
            {
                Assert.True(seen.Add(ally));
                Assert.Equal(ReligionRelationKind.Allied, state.Relations.GetKind(org.ReligionId, ally));
                Assert.DoesNotContain(ally, org.Politics.Conflicts);
            }

            for (int i = 1; i < org.Politics.Allies.Count; i++)
            {
                Assert.True(org.Politics.Allies[i - 1] < org.Politics.Allies[i]);
            }

            foreach (ulong conflict in org.Politics.Conflicts)
            {
                Assert.True(seen.Add(conflict));
                ReligionRelationKind kind = state.Relations.GetKind(org.ReligionId, conflict);
                Assert.True(kind is ReligionRelationKind.Hostile or ReligionRelationKind.Anathema);
            }
        }
    }

    [Fact]
    public void Clone_IsIndependent()
    {
        ReligionRelations relations = ReligionRelations.Build(new[]
        {
            ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 1UL),
            ReligionTestKit.SampleReligion(ReligionArchetype.VoidCult, religionSeed: 2UL),
        });
        ReligionRelations copy = relations.Clone();
        ulong first = relations.Entries[0].FirstId;
        ulong second = relations.Entries[0].SecondId;
        int originalScore = relations.Entries[0].Score;
        copy.Set(first, second, 999, "копия", 1L);
        Assert.Equal(originalScore, relations.Entries[0].Score);
        Assert.Equal(999, copy.Entries[0].Score);
    }
}
