using System;
using System.IO;
using DarkSpace.Core.Professions;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class ProfessionJsonTests
{
    [Fact]
    public void ProfessionJson_RoundTripsState()
    {
        ProfessionState state = ProfessionState.Create(ProfessionKind.Mechanic, 42);
        Assert.True(state.TryAddExperience(500, out _));
        Assert.True(state.TryAddSkillExperience(
            ProfessionSkillKind.Computers,
            240,
            ProfessionContext.Default,
            out _));

        string json = ProfessionJson.StateToJson(state);
        ProfessionState restored = ProfessionJson.StateFromJson(json);

        Assert.Equal(state.Profession, restored.Profession);
        Assert.Equal(state.Experience, restored.Experience);
        Assert.Equal(state.Level, restored.Level);
        Assert.Equal(state.SelectedAtSecond, restored.SelectedAtSecond);
        Assert.Equal(
            state.GetSkillExperience(ProfessionSkillKind.Computers),
            restored.GetSkillExperience(ProfessionSkillKind.Computers));
    }

    [Fact]
    public void ProfessionJson_IsDeterministicAndCamelCase()
    {
        ProfessionState state = ProfessionState.Create(ProfessionKind.Cook);
        string first = ProfessionJson.StateToJson(state);
        string second = ProfessionJson.StateToJson(state);
        Assert.Equal(first, second);
        Assert.Contains("\"schemaVersion\"", first, StringComparison.Ordinal);
        Assert.Contains("\"profession\"", first, StringComparison.Ordinal);
        Assert.Contains("\"experience\"", first, StringComparison.Ordinal);
    }

    [Fact]
    public void ProfessionJson_RejectsBrokenAndUnknownProfession()
    {
        Assert.Throws<InvalidDataException>(() => ProfessionJson.StateFromJson("{"));
        Assert.Throws<InvalidDataException>(() => ProfessionJson.StateFromJson("{}"));
        Assert.Throws<InvalidDataException>(() => ProfessionJson.StateFromJson(
            "{\"schemaVersion\":1,\"profession\":\"wizard\"}"));
        Assert.False(ProfessionJson.TryStateFromJson("{", out _));
        Assert.False(ProfessionJson.TryStateFromJson("{\"schemaVersion\":1,\"profession\":\"wizard\"}", out _));
    }

    [Fact]
    public void ProfessionJson_RejectsWrongSchemaVersion()
    {
        Assert.Throws<InvalidDataException>(() => ProfessionJson.StateFromJson(
            "{\"schemaVersion\":2,\"profession\":\"cook\"}"));
    }

    [Fact]
    public void ProfessionJson_TryHandlesEmpty()
    {
        Assert.False(ProfessionJson.TryStateFromJson(null, out ProfessionState? state));
        Assert.Null(state);
        Assert.False(ProfessionJson.TryStateFromJson("   ", out _));
    }

    [Fact]
    public void ProfessionJson_ClampsNegativeExperience()
    {
        ProfessionState state = ProfessionJson.StateFromJson(
            "{\"schemaVersion\":1,\"profession\":\"cook\",\"experience\":-100,\"selectedAtSecond\":-3}");
        Assert.Equal(0, state.Experience);
        Assert.Equal(0, state.SelectedAtSecond);
        Assert.Equal(1, state.Level);
    }

    [Fact]
    public void ProfessionJson_GuardsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => ProfessionJson.StateToJson(null!));
        Assert.Throws<ArgumentNullException>(() => ProfessionJson.StateFromJson(null!));
        Assert.Throws<ArgumentNullException>(() => ProfessionState.FromSaveState(null!));
    }
}