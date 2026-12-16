using System;
using System.Collections.Generic;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты событий религиозной жизни: проповеди, слухи, расколы и летопись.</summary>
public sealed class ReligionEventsTests
{
    [Fact]
    public void GenerateEvents_IsDeterministic()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult, religionSeed: 15UL);
        ReligionOrg org = ReligionTestKit.SampleOrg(religion);
        List<ReligionEvent> first = ReligionEventGenerator.Generate(ReligionTestKit.WorldSeed, religion, org, 120L, 6);
        List<ReligionEvent> second = ReligionEventGenerator.Generate(ReligionTestKit.WorldSeed, religion, org, 120L, 6);
        Assert.Equal(6, first.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(Describe(first[i]), Describe(second[i]));
            Assert.Equal(religion.Id, first[i].ReligionId);
            Assert.Equal(religion.Name, first[i].ReligionName);
            Assert.Equal(org.OrgId, first[i].OrgId);
            Assert.Equal(120L, first[i].EpochDay);
        }
    }

    [Fact]
    public void GenerateEvent_ForEveryKind_ProducesFilledNormalizedEvent()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Polytheism, religionSeed: 3UL);
        ReligionOrg org = ReligionTestKit.SampleOrg(religion);
        foreach (ReligionEventKind kind in Enum.GetValues<ReligionEventKind>())
        {
            ReligionEvent evt = ReligionEventGenerator.GenerateEvent(
                ReligionTestKit.WorldSeed,
                religion,
                org,
                77L,
                2,
                kind);
            Assert.Equal(kind, evt.Kind);
            Assert.False(string.IsNullOrWhiteSpace(evt.Title));
            Assert.False(string.IsNullOrWhiteSpace(evt.Text));
            Assert.DoesNotContain("{", evt.Text, StringComparison.Ordinal);
            Assert.DoesNotContain("}", evt.Text, StringComparison.Ordinal);
            Assert.InRange(evt.Severity, 0, 1000);
            Assert.InRange(evt.FaithDelta, -1000, 1000);
            Assert.InRange(evt.ReputationDelta, -1000, 1000);
            Assert.False(string.IsNullOrWhiteSpace(evt.Id));
        }
    }

    [Fact]
    public void GenerateEvents_ClampsCountAndKeepsUniqueIds()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.VoidCult, religionSeed: 8UL);
        Assert.Single(ReligionEventGenerator.Generate(ReligionTestKit.WorldSeed, religion, null, 0L, 0));
        Assert.Single(ReligionEventGenerator.Generate(ReligionTestKit.WorldSeed, religion, null, 0L, -5));

        List<ReligionEvent> many = ReligionEventGenerator.Generate(ReligionTestKit.WorldSeed, religion, null, 5L, 1000);
        Assert.Equal(64, many.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (ReligionEvent evt in many)
        {
            Assert.True(ids.Add(evt.Id));
            Assert.Equal(0UL, evt.OrgId);
            Assert.Equal(string.Empty, evt.OrgName);
        }

        Assert.Throws<ArgumentNullException>(() => ReligionEventGenerator.Generate(1UL, null!, null, 0L, 1));
        Assert.Throws<ArgumentNullException>(() => ReligionEventGenerator.GenerateEvent(1UL, null!, null, 0L, 0));
    }

    [Fact]
    public void GenerateEvents_DoesNotMutateReligionOrOrganization()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 21UL);
        ReligionOrg org = ReligionTestKit.SampleOrg(religion);
        string religionJson = ReligionCodec.ToJson(religion);
        string orgJson = ReligionOrgCodec.ToJson(org);
        ReligionEventGenerator.Generate(ReligionTestKit.WorldSeed, religion, org, 300L, 20);
        Assert.Equal(religionJson, ReligionCodec.ToJson(religion));
        Assert.Equal(orgJson, ReligionOrgCodec.ToJson(org));
    }

    [Fact]
    public void EvaluateSchism_RejectsUnitedCommunities()
    {
        ReligionDef peaceful = ReligionTestKit.SampleReligion(ReligionArchetype.Syncretism, religionSeed: 6UL).Clone();
        peaceful.Purity = 100;
        peaceful.Militancy = 100;
        ReligionResult<ReligionEvent> result = ReligionEventGenerator.EvaluateSchism(
            ReligionTestKit.WorldSeed,
            peaceful,
            null,
            10L);
        Assert.False(result.Success);
        Assert.Equal(ReligionErrorCode.SchismNotAllowed, result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
        Assert.Null(result.Value);
        Assert.Throws<ArgumentNullException>(() => ReligionEventGenerator.EvaluateSchism(1UL, null!, null, 0L));
    }

    [Fact]
    public void EvaluateSchism_ForStrictFaiths_IsDeterministicAndCanTrigger()
    {
        int triggered = 0;
        for (ulong world = 1; world <= 20; world++)
        {
            ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, worldSeed: 1000UL + world, religionSeed: 5UL).Clone();
            religion.Purity = 1000;
            religion.Mysticism = 900;
            religion.Militancy = 900;

            ReligionResult<ReligionEvent> first = ReligionEventGenerator.EvaluateSchism(world, religion, null, 44L);
            ReligionResult<ReligionEvent> second = ReligionEventGenerator.EvaluateSchism(world, religion, null, 44L);
            Assert.Equal(first.Success, second.Success);
            Assert.Equal(first.Code, second.Code);
            if (first.Success)
            {
                triggered++;
                Assert.NotNull(first.Value);
                Assert.Equal(ReligionEventKind.Schism, first.Value!.Kind);
                Assert.True(first.Value.Severity >= 700);
                Assert.Equal(religion.Id, first.Value.ReligionId);
                Assert.Equal(second.Value!.Text, first.Value.Text);
            }
            else
            {
                Assert.Equal(ReligionErrorCode.SchismNotAllowed, first.Code);
                Assert.Null(first.Value);
            }
        }

        Assert.True(triggered >= 1, "Хотя бы один раскол должен сработать на строгой вере.");
    }

    [Fact]
    public void EventNormalize_FixesBrokenData()
    {
        var evt = new ReligionEvent
        {
            Kind = (ReligionEventKind)99,
            ReligionName = "  ",
            Title = " ",
            Text = "  текст  ",
            Severity = 9000,
            FaithDelta = -9000,
            ReputationDelta = 9000,
        };
        evt.Normalize(3);
        Assert.Equal(ReligionEventKind.Rumour, evt.Kind);
        Assert.Equal("вера", evt.ReligionName);
        Assert.Equal("Событие веры", evt.Title);
        Assert.Equal("текст", evt.Text);
        Assert.Equal(1000, evt.Severity);
        Assert.Equal(-1000, evt.FaithDelta);
        Assert.Equal(1000, evt.ReputationDelta);
        Assert.Equal("event-3", evt.Id);

        ReligionEvent copy = evt.Clone();
        copy.Title = "другое";
        Assert.NotEqual(copy.Title, evt.Title);
    }

    private static string Describe(ReligionEvent evt)
        => string.Join('|', evt.Id, evt.Kind.ToString(), evt.Title, evt.Text, evt.Severity.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
