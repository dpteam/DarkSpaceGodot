using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Animation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты детерминированной системы анимаций: кадры, длительности, правила переходов,
/// дочерние состояния, JSON schema 1 и режимы сервер/клиент.
/// </summary>
public sealed class AnimationDriverTests
{
    private const string TolerantJson = """
    {
      // Терпимый конфиг: комментарии, snake_case, числа строками, шорткаты.
      "schema_version": "1",
      "name": "door",
      "sequences": {
        "closed": {
          "frame_duration": "0.2",
          "frames": [
            { "type": "graphic", "id": "door_closed" },
            { "kind": "wire", "target": "door_power", "level": "0" },
            "graphic:door_closed_2"
          ],
          "durations": [0.1, 0.2, 0.3],
          "transitions": [
            { "target": "opening", "rules": [ { "kind": "requested", "frame": 1 } ] },
            "opening"
          ]
        },
        "opening": {
          "frames": [
            { "kind": "child_transition", "target": "closed", "start_frame": 1 },
            { "kind": "play_sound", "target": "door_servo", "volume": 0.5, "loop": true }
          ]
        }
      }
    }
    """;

    [Fact]
    public void Constructor_AppliesFirstFrame_AndLogsStart()
    {
        RecordingControl control = new();
        AnimationDriver driver = new(Door(), "closed", control);

        Assert.Equal("closed", driver.SequenceName);
        Assert.Equal(0, driver.CurrentFrame);
        Assert.Equal(0.0, driver.FrameTime);
        Assert.Equal(0.0, driver.Elapsed);
        Assert.False(driver.SequenceCompleted);
        Assert.Equal(new[] { "graphic:door_closed" }, control.Calls);

        IReadOnlyList<AnimationDriverEvent> events = driver.DrainEvents();
        Assert.Equal(AnimationDriverEventKind.SequenceStarted, events[0].Kind);
        Assert.Equal(AnimationDriverEventKind.FrameChanged, events[1].Kind);
        Assert.Empty(driver.PendingEvents);
    }

    [Fact]
    public void Step_AdvancesFramesByDurations_AndCompletes()
    {
        RecordingControl control = new();
        AnimationDriver driver = new(ThreeFrames(0.125), "play", control);

        AnimationStepResult first = driver.Step(0.125);
        Assert.Equal(1, first.FramesAdvanced);
        Assert.Equal(1, driver.CurrentFrame);
        Assert.Equal(0.125, driver.Elapsed, 12);

        AnimationStepResult second = driver.Step(0.1875);
        Assert.Equal(1, second.FramesAdvanced);
        Assert.Equal(2, driver.CurrentFrame);
        Assert.Equal(0.0625, driver.FrameTime, 12);
        Assert.Equal(0.3125, driver.Elapsed, 12);

        AnimationStepResult third = driver.Step(0.0625);
        Assert.True(third.Completed);
        Assert.True(driver.SequenceCompleted);
        Assert.Equal(2, driver.CurrentFrame);
        Assert.Equal(0.375, driver.Elapsed, 12);
    }

    [Fact]
    public void Step_PartialDuration_KeepsFrame()
    {
        RecordingControl control = new();
        AnimationDriver driver = new(ThreeFrames(0.2), "play", control);

        AnimationStepResult result = driver.Step(0.05);

        Assert.Equal(0, result.FramesAdvanced);
        Assert.Equal(0, driver.CurrentFrame);
        Assert.Equal(0.05, driver.FrameTime, 12);
        Assert.False(driver.SequenceCompleted);
    }

    [Fact]
    public void Step_Zero_DoesNotAdvanceTime()
    {
        RecordingControl control = new();
        AnimationDriver driver = new(ThreeFrames(0.1), "play", control);

        AnimationStepResult result = driver.Step(0.0);

        Assert.Equal(AnimationStepResult.None, result);
        Assert.Equal(0, driver.CurrentFrame);
        Assert.Equal(0.0, driver.Elapsed);
    }

    [Theory]
    [InlineData(-0.016)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Step_InvalidTimeStep_Throws(double timeStep)
    {
        AnimationDriver driver = new(ThreeFrames(0.1), "play", new RecordingControl());

        Assert.Throws<ArgumentOutOfRangeException>(() => driver.Step(timeStep));
    }

    [Fact]
    public void DurationOf_UsesListThenDefault_AndTotalSums()
    {
        AnimationSequence sequence = new()
        {
            Name = "mix",
            Frames = new[]
            {
                AnimationFrame.Graphic("a"),
                AnimationFrame.Graphic("b"),
                AnimationFrame.Graphic("c"),
            },
            Durations = new[] { 0.1, 0.2 },
            FrameDuration = 0.5,
        };

        Assert.Equal(0.1, sequence.DurationOf(0), 12);
        Assert.Equal(0.2, sequence.DurationOf(1), 12);
        Assert.Equal(0.5, sequence.DurationOf(2), 12);
        Assert.Equal(0.8, sequence.TotalDuration, 12);
        Assert.Throws<ArgumentOutOfRangeException>(() => sequence.DurationOf(3));

        AnimationSequence uniform = new()
        {
            Name = "uniform",
            Frames = new[] { AnimationFrame.Graphic("a"), AnimationFrame.Graphic("b") },
            FrameDuration = 0.25,
        };

        Assert.Equal(0.5, uniform.TotalDuration, 12);
    }

    [Fact]
    public void RequestedRule_TransitionsToTarget_AndConsumesRequest()
    {
        RecordingControl control = new();
        AnimationDriver driver = new(DoorWithRequest(), "closed", control);

        driver.RequestFrame(1);
        Assert.Equal(1, driver.RequestedFrame);

        AnimationStepResult result = driver.Step(0.0);

        Assert.Equal("opening", result.TransitionApplied);
        Assert.Equal("opening", driver.SequenceName);
        Assert.Equal(0, driver.CurrentFrame);
        Assert.Null(driver.RequestedFrame);
        Assert.Null(driver.DeferredTransition);
    }

    [Fact]
    public void RequestedFrame_WithoutRule_JumpsInsideSequence()
    {
        AnimationDriver driver = new(ThreeFrames(0.1), "play", new RecordingControl());

        driver.RequestFrame(2);
        AnimationStepResult result = driver.Step(0.0);

        Assert.True(result.RequestApplied);
        Assert.Null(result.TransitionApplied);
        Assert.Equal("play", driver.SequenceName);
        Assert.Equal(2, driver.CurrentFrame);
        Assert.Null(driver.RequestedFrame);
    }

    [Fact]
    public void RequestFrame_OutOfRange_Throws()
    {
        AnimationDriver driver = new(ThreeFrames(0.1), "play", new RecordingControl());

        Assert.Throws<ArgumentOutOfRangeException>(() => driver.RequestFrame(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.RequestFrame(3));
    }

    [Fact]
    public void CompletedRule_LoopsSequence()
    {
        AnimationDefinition definition = new()
        {
            Name = "loop",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "spin",
                    Frames = new[] { AnimationFrame.Graphic("a"), AnimationFrame.Graphic("b") },
                    FrameDuration = 0.1,
                    Transitions = new[]
                    {
                        AnimationTransition.Create("spin", AnimationRule.Completed()),
                    },
                },
            },
        };

        AnimationDriver driver = new(definition, "spin", new RecordingControl());
        AnimationStepResult result = driver.Step(0.2);

        Assert.True(result.Completed);
        Assert.Equal("spin", result.TransitionApplied);
        Assert.Equal("spin", driver.SequenceName);
        Assert.Equal(0, driver.CurrentFrame);
        Assert.False(driver.SequenceCompleted);
        Assert.Equal(0.2, driver.Elapsed, 12);
    }

    [Fact]
    public void ChildStateRule_WaitsForChildValue()
    {
        AnimationDefinition definition = new()
        {
            Name = "lift",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "wait",
                    Frames = new[] { AnimationFrame.Graphic("lift_wait") },
                    FrameDuration = 0.2,
                    Transitions = new[]
                    {
                        AnimationTransition.Create("done", AnimationRule.ChildState("car", 1.0)),
                    },
                },
                new AnimationSequence
                {
                    Name = "done",
                    Frames = new[] { AnimationFrame.Graphic("lift_done") },
                },
            },
        };

        AnimationDriver driver = new(definition, "wait", new RecordingControl());

        driver.ReportChildState("car", 0.4);
        Assert.Equal(0.4, driver.GetChildState("car"), 12);
        Assert.True(driver.TryGetChildState("car", out double reported));
        Assert.Equal(0.4, reported, 12);
        Assert.Null(driver.Step(0.1).TransitionApplied);
        Assert.Equal("wait", driver.SequenceName);

        driver.ReportChildState("car", 1.0);
        Assert.Equal("done", driver.Step(0.0).TransitionApplied);
        Assert.Equal("done", driver.SequenceName);
    }

    [Fact]
    public void ChildTransitionFrame_RequestsChild_OnServer()
    {
        RecordingControl control = new();
        AnimationDriver driver = new(WithChildTransition(), "open", control);

        Assert.Equal(new[] { "child:door:0" }, control.Calls);
        Assert.Contains(
            driver.DrainEvents(),
            e => e.Kind == AnimationDriverEventKind.ChildTransitionRequested && e.Target == "door");
    }

    [Fact]
    public void ChildTransitionFrame_DefersOnClient()
    {
        RecordingControl control = new();
        AnimationDriver driver = new(WithChildTransition(), "open", control, AnimationDriverMode.Client);

        Assert.Empty(control.Calls);
        Assert.Contains(
            driver.DrainEvents(),
            e => e.Kind == AnimationDriverEventKind.ChildTransitionDeferred && e.Target == "door");
    }

    [Fact]
    public void Frames_InvokeSoundGraphicWireAndStop_ThroughControl()
    {
        AnimationDefinition definition = new()
        {
            Name = "fx",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "beep",
                    Frames = new[]
                    {
                        AnimationFrame.Graphic("panel_a"),
                        AnimationFrame.PlaySound("beep", 0.5, loop: true),
                        AnimationFrame.Wire("power", 3.0),
                        AnimationFrame.StopSound("beep"),
                    },
                    FrameDuration = 0.1,
                },
            },
        };

        RecordingControl control = new();
        AnimationDriver driver = new(definition, "beep", control);

        driver.Step(0.1);
        driver.Step(0.1);
        driver.Step(0.1);

        Assert.Equal(
            new[]
            {
                "graphic:panel_a",
                "sound:beep:0.5:True",
                "wire:power:3",
                "stop:beep",
            },
            control.Calls);
    }

    [Fact]
    public void PlaySound_WithoutVolume_UsesDefaultVolume()
    {
        RecordingControl control = new();
        AnimationDefinition definition = new()
        {
            Name = "fx",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "hum",
                    Frames = new[] { AnimationFrame.PlaySound("hum") },
                },
            },
        };

        _ = new AnimationDriver(definition, "hum", control);

        Assert.Equal(new[] { "sound:hum:1:False" }, control.Calls);
    }

    [Fact]
    public void Client_DefersTransition_AndDoesNotSwitchSequence()
    {
        RecordingControl control = new();
        AnimationDriver driver = new(OpeningDoor(), "opening", control, AnimationDriverMode.Client);

        AnimationStepResult result = driver.Step(0.5);

        Assert.Equal("opening", driver.SequenceName);
        Assert.Equal("closed", driver.DeferredTransition);
        Assert.Equal("closed", result.TransitionDeferred);
        Assert.Null(result.TransitionApplied);

        int deferredEvents = 0;
        foreach (AnimationDriverEvent item in driver.DrainEvents())
        {
            if (item.Kind == AnimationDriverEventKind.TransitionDeferred)
            {
                deferredEvents++;
            }
        }

        Assert.Equal(1, deferredEvents);
        Assert.Empty(driver.DrainEvents());
    }

    [Fact]
    public void Client_EnterSequence_AppliesReplicatedState()
    {
        AnimationDefinition definition = AnimationDefinitionJson.FromJson(TolerantJson);
        AnimationDriver driver = new(definition, "closed", new RecordingControl(), AnimationDriverMode.Client);

        driver.Step(0.6);
        Assert.Equal("opening", driver.DeferredTransition);

        driver.EnterSequence("closed", 2);

        Assert.Equal("closed", driver.SequenceName);
        Assert.Equal(2, driver.CurrentFrame);
        Assert.Null(driver.DeferredTransition);
    }

    [Fact]
    public void Server_AppliesTransition_AndDoesNotCarryRemainingTime()
    {
        AnimationDriver driver = new(OpeningDoor(), "opening", new RecordingControl());

        AnimationStepResult result = driver.Step(5.0);

        Assert.Equal("closed", result.TransitionApplied);
        Assert.Equal("closed", driver.SequenceName);
        Assert.Equal(0, driver.CurrentFrame);
        Assert.Equal(0.0, driver.FrameTime);
    }

    [Fact]
    public void Json_TolerantParse_ReadsAliasesAndShortcuts()
    {
        AnimationDefinition definition = AnimationDefinitionJson.FromJson(TolerantJson);

        Assert.Equal(1, definition.SchemaVersion);
        Assert.Equal("door", definition.Name);
        Assert.Equal(2, definition.Sequences.Count);

        AnimationSequence closed = definition.RequireSequence("closed");
        Assert.Equal(0.2, closed.FrameDuration, 12);
        Assert.Equal(3, closed.FrameCount);
        Assert.Equal(new[] { 0.1, 0.2, 0.3 }, closed.Durations);
        Assert.Equal(0.6, closed.TotalDuration, 12);
        Assert.Equal(AnimationFrameKind.Graphic, closed.Frames[0].Kind);
        Assert.Equal("door_closed", closed.Frames[0].Target);
        Assert.Equal(AnimationFrameKind.Wire, closed.Frames[1].Kind);
        Assert.Equal(0.0, closed.Frames[1].Value, 12);
        Assert.Equal("door_closed_2", closed.Frames[2].Target);
        Assert.Equal(2, closed.Transitions.Count);
        Assert.Equal(AnimationRuleKind.Requested, closed.Transitions[0].Rules[0].Kind);
        Assert.Equal(1, closed.Transitions[0].Rules[0].Frame);
        Assert.Equal(AnimationRuleKind.Completed, closed.Transitions[1].Rules[0].Kind);

        AnimationSequence opening = definition.RequireSequence("opening");
        Assert.Equal(AnimationFrameKind.ChildTransition, opening.Frames[0].Kind);
        Assert.Equal("closed", opening.Frames[0].Target);
        Assert.Equal(1, opening.Frames[0].StartFrame);
        Assert.Equal(0.5, opening.Frames[1].Value, 12);
        Assert.True(opening.Frames[1].Loop);
        Assert.Equal(AnimationSequence.DefaultFrameDuration, opening.FrameDuration, 12);
    }

    [Fact]
    public void Json_RoundTrip_IsStable()
    {
        AnimationDefinition parsed = AnimationDefinitionJson.FromJson(TolerantJson);

        string first = AnimationDefinitionJson.ToJson(parsed);
        string second = AnimationDefinitionJson.ToJson(AnimationDefinitionJson.FromJson(first));

        Assert.Equal(first, second);
        Assert.Contains("\"schemaVersion\": 1", first);
        Assert.Contains("\"kind\": \"childTransition\"", first);
    }

    [Fact]
    public void Json_ArraySequences_AndRootSequence_AreSupported()
    {
        const string arrayJson = """
        {
          "schemaVersion": 1,
          "sequences": [
            {
              "name": "idle",
              "frames": [ { "kind": "graphic", "target": "idle_0" } ]
            }
          ]
        }
        """;

        const string rootJson = """
        {
          "name": "single",
          "frames": [ "sound:click" ]
        }
        """;

        AnimationDefinition arrayDefinition = AnimationDefinitionJson.FromJson(arrayJson);
        Assert.Single(arrayDefinition.Sequences);
        Assert.Equal("idle", arrayDefinition.Sequences[0].Name);

        AnimationDefinition rootDefinition = AnimationDefinitionJson.FromJson(rootJson);
        Assert.Single(rootDefinition.Sequences);
        Assert.Equal("single", rootDefinition.Sequences[0].Name);
        Assert.Equal(AnimationFrameKind.PlaySound, rootDefinition.Sequences[0].Frames[0].Kind);
        Assert.Equal("click", rootDefinition.Sequences[0].Frames[0].Target);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ \"schemaVersion\": 1, ")]
    [InlineData("{ \"schemaVersion\": 2, \"sequences\": [] }")]
    [InlineData("{ \"schemaVersion\": 1 }")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "frames": [ "graphic:a" ] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ { "kind": "dance", "target": "x" } ] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ { "kind": "graphic" } ] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ "graphic:a", "graphic:b" ], "durations": [0.1, 0.2, 0.3] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ "graphic:a" ], "durations": [-0.1] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ "graphic:a" ], "transitions": [ { "target": "b", "rules": [ { "kind": "completed" } ] } ] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ "graphic:a" ], "transitions": [ { "target": "a", "rules": [ { "kind": "requested", "frame": 5 } ] } ] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ "graphic:a" ] }, { "name": "A", "frames": [ "graphic:b" ] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ { "kind": "childTransition", "target": "nope" } ] } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "sequences": [ { "name": "a", "frames": [ "graphic:a" ], "transitions": [ { "target": "a", "rules": [] } ] } ] }""")]
    public void Json_InvalidData_ThrowsWithMessage(string json)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(
            () => AnimationDefinitionJson.FromJson(json));

        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public void Json_TryFromJson_DoesNotThrow()
    {
        Assert.True(AnimationDefinitionJson.TryFromJson(TolerantJson, out AnimationDefinition? parsed));
        Assert.NotNull(parsed);
        Assert.False(AnimationDefinitionJson.TryFromJson("{ broken", out AnimationDefinition? broken));
        Assert.Null(broken);
        Assert.False(AnimationDefinitionJson.TryFromJson(null, out AnimationDefinition? empty));
        Assert.Null(empty);
    }

    [Fact]
    public void Driver_Deterministic_AcrossIdenticalRuns()
    {
        AnimationDefinition definition = AnimationDefinitionJson.FromJson(TolerantJson);
        double[] steps = { 0.05, 0.05, 0.2, 0.0, 0.3, 0.7, 1.5, 0.1 };

        (AnimationDriver driver, RecordingControl control, List<AnimationDriverEvent> events) first = Run(definition, steps);
        (AnimationDriver driver, RecordingControl control, List<AnimationDriverEvent> events) second = Run(definition, steps);

        Assert.Equal(first.driver.SequenceName, second.driver.SequenceName);
        Assert.Equal(first.driver.CurrentFrame, second.driver.CurrentFrame);
        Assert.Equal(first.driver.FrameTime, second.driver.FrameTime, 15);
        Assert.Equal(first.driver.Elapsed, second.driver.Elapsed, 15);
        Assert.Equal(first.driver.SequenceCompleted, second.driver.SequenceCompleted);
        Assert.Equal(first.control.Calls, second.control.Calls);
        Assert.Equal(first.events, second.events);

        static (AnimationDriver Driver, RecordingControl Control, List<AnimationDriverEvent> Events) Run(
            AnimationDefinition definition,
            double[] steps)
        {
            RecordingControl control = new();
            AnimationDriver driver = new(definition, "closed", control);
            foreach (double step in steps)
            {
                driver.Step(step);
            }

            List<AnimationDriverEvent> events = new(driver.DrainEvents());
            return (driver, control, events);
        }
    }

    [Fact]
    public void Driver_RejectsUnknownStartSequence()
    {
        Assert.Throws<InvalidDataException>(
            () => new AnimationDriver(ThreeFrames(0.1), "missing", new RecordingControl()));
        Assert.Throws<ArgumentException>(
            () => new AnimationDriver(ThreeFrames(0.1), " ", new RecordingControl()));
    }

    [Fact]
    public void Driver_ChildStateValidation()
    {
        AnimationDriver driver = new(ThreeFrames(0.1), "play", new RecordingControl());

        Assert.Throws<ArgumentException>(() => driver.ReportChildState(" ", 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.ReportChildState("child", double.NaN));
        Assert.Equal(0.0, driver.GetChildState("unknown"), 12);
        Assert.False(driver.TryGetChildState("unknown", out _));

        driver.ReportChildState("child", 0.5);
        Assert.True(driver.ClearChildState("child"));
        Assert.False(driver.ClearChildState("child"));
    }

    [Fact]
    public void Definition_FindSequence_IsOrdinal()
    {
        AnimationDefinition definition = new()
        {
            Name = "case",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "Lower",
                    Frames = new[] { AnimationFrame.Graphic("a") },
                },
            },
        };

        Assert.NotNull(definition.FindSequence("Lower"));
        Assert.Null(definition.FindSequence("lower"));
        Assert.Null(definition.FindSequence(string.Empty));
        Assert.NotNull(definition.RequireSequence("Lower"));
        Assert.Throws<InvalidDataException>(() => definition.RequireSequence("lower"));
    }

    [Fact]
    public void StepResult_ReportsFramesAndCompletion()
    {
        AnimationDriver driver = new(ThreeFrames(0.1), "play", new RecordingControl());

        AnimationStepResult result = driver.Step(0.25);

        Assert.Equal(2, result.FramesAdvanced);
        Assert.False(result.Completed);
        Assert.Null(result.TransitionApplied);
        Assert.Null(result.TransitionDeferred);
        Assert.False(result.RequestApplied);
        Assert.Equal(2, driver.CurrentFrame);
        Assert.Equal(0.05, driver.FrameTime, 12);
    }

    private static AnimationDefinition Door()
    {
        return new AnimationDefinition
        {
            Name = "door",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "closed",
                    Frames = new[] { AnimationFrame.Graphic("door_closed") },
                },
            },
        };
    }

    private static AnimationDefinition ThreeFrames(double frameDuration)
    {
        return new AnimationDefinition
        {
            Name = "three",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "play",
                    Frames = new[]
                    {
                        AnimationFrame.Graphic("frame_0"),
                        AnimationFrame.Graphic("frame_1"),
                        AnimationFrame.Graphic("frame_2"),
                    },
                    FrameDuration = frameDuration,
                },
            },
        };
    }

    private static AnimationDefinition DoorWithRequest()
    {
        return new AnimationDefinition
        {
            Name = "door-request",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "closed",
                    Frames = new[] { AnimationFrame.Graphic("door_closed"), AnimationFrame.Graphic("door_ajar") },
                    FrameDuration = 0.1,
                    Transitions = new[]
                    {
                        AnimationTransition.Create("opening", AnimationRule.Requested(1)),
                    },
                },
                new AnimationSequence
                {
                    Name = "opening",
                    Frames = new[] { AnimationFrame.Graphic("door_opening") },
                    FrameDuration = 0.2,
                },
            },
        };
    }

    private static AnimationDefinition OpeningDoor()
    {
        return new AnimationDefinition
        {
            Name = "door",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "closed",
                    Frames = new[] { AnimationFrame.Graphic("door_closed") },
                    FrameDuration = 0.1,
                },
                new AnimationSequence
                {
                    Name = "opening",
                    Frames = new[] { AnimationFrame.Graphic("door_opening") },
                    FrameDuration = 0.2,
                    Transitions = new[]
                    {
                        AnimationTransition.Create("closed", AnimationRule.Completed()),
                    },
                },
            },
        };
    }

    private static AnimationDefinition WithChildTransition()
    {
        return new AnimationDefinition
        {
            Name = "child",
            Sequences = new[]
            {
                new AnimationSequence
                {
                    Name = "open",
                    Frames = new[]
                    {
                        AnimationFrame.ChildTransition("door"),
                        AnimationFrame.Graphic("open_done"),
                    },
                },
                new AnimationSequence
                {
                    Name = "door",
                    Frames = new[] { AnimationFrame.Graphic("door_open") },
                },
            },
        };
    }

    /// <summary>Фейковый канал вывода: пишет вызовы строками, чтобы проверять порядок.</summary>
    private sealed class RecordingControl : IAnimationControl
    {
        public List<string> Calls { get; } = new();

        public void PlaySound(string soundId, double volume, bool loop)
        {
            Calls.Add(string.Format(
                CultureInfo.InvariantCulture,
                "sound:{0}:{1}:{2}",
                soundId,
                volume,
                loop));
        }

        public void StopSound(string soundId)
        {
            Calls.Add($"stop:{soundId}");
        }

        public void SetGraphic(string graphicId)
        {
            Calls.Add($"graphic:{graphicId}");
        }

        public void SetWireLevel(string wireId, double level)
        {
            Calls.Add(string.Format(CultureInfo.InvariantCulture, "wire:{0}:{1}", wireId, level));
        }

        public void RequestChildTransition(string sequenceName, int startFrame)
        {
            Calls.Add($"child:{sequenceName}:{startFrame}");
        }
    }
}