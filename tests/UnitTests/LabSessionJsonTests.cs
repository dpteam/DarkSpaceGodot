using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DarkSpace.Core.Labs;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON результата/сохранения schema 1, нормализации, сервиса, реплея и детерминизма всех лабораторий.</summary>
public sealed class LabSessionJsonTests
{
    private static LabSessionConfig Config(LabKind kind, ulong seed, int difficulty = 1, double timeLimit = 30.0, int variant = 0)
        => new()
        {
            Kind = kind,
            Seed = seed,
            Difficulty = difficulty,
            TimeLimitSeconds = timeLimit,
            Variant = variant,
        };

    private static void SpectrometerSolve(SpectrometerLab lab, bool perfectCalibration)
    {
        double target = perfectCalibration ? lab.DriftNm : lab.DriftNm + (1.6 * lab.CalibrationToleranceNm);
        double clamped = Math.Clamp(target, -SpectrometerLab.CalibrationRangeNm, SpectrometerLab.CalibrationRangeNm);
        int steps = (int)Math.Round((clamped - lab.CalibrationNm) / SpectrometerLab.CalibrationStepNm, MidpointRounding.AwayFromZero);
        LabAction action = steps >= 0 ? LabAction.Right : LabAction.Left;
        for (int i = 0; i < Math.Abs(steps); i++)
        {
            Assert.True(lab.ApplyAction(action));
        }

        for (int i = 0; i < lab.CandidateCount; i++)
        {
            if (string.Equals(lab.CandidateElement.Id, lab.TargetElement.Id, StringComparison.Ordinal))
            {
                break;
            }

            Assert.True(lab.ApplyAction(LabAction.Down));
        }

        Assert.Equal(lab.TargetElement.Id, lab.CandidateElement.Id);
        Assert.True(lab.ApplyAction(LabAction.Primary));
        Assert.True(lab.IsFinished);
    }

    private static SpectrometerLab NewSpectrometer(LabService service, int difficulty = 1)
        => Assert.IsType<SpectrometerLab>(service.StartSession(LabKind.Spectrometer, difficulty));

    private static LabResult SolveSpectrometerThroughService(LabService service, int difficulty, bool perfectCalibration)
    {
        SpectrometerLab lab = NewSpectrometer(service, difficulty);
        SpectrometerSolve(lab, perfectCalibration);
        Assert.NotNull(service.CompleteActiveSession());
        Assert.Null(service.ActiveSession);
        Assert.NotNull(service.LastResult);
        return service.LastResult!;
    }

    [Fact]
    public void Result_JsonRoundtrip_IsStableAndSchema1()
    {
        var service = new LabService(101UL);
        LabResult result = SolveSpectrometerThroughService(service, 1, perfectCalibration: true);

        string json = result.ToJson();
        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"kind\": \"spectrometer\"", json);
        Assert.Contains("\"outcome\": \"success\"", json);
        Assert.Contains("\"discoveries\"", json);
        Assert.Contains("\"rewards\"", json);
        Assert.Contains("\"researchPoints\"", json);

        LabResult loaded = LabResult.FromJson(json);
        Assert.Equal(result.SchemaVersion, loaded.SchemaVersion);
        Assert.Equal(result.Kind, loaded.Kind);
        Assert.Equal(result.Seed, loaded.Seed);
        Assert.Equal(result.Difficulty, loaded.Difficulty);
        Assert.Equal(result.Variant, loaded.Variant);
        Assert.Equal(result.Outcome, loaded.Outcome);
        Assert.Equal(result.Score, loaded.Score);
        Assert.Equal(result.Frames, loaded.Frames);
        Assert.Equal(result.ElapsedSeconds, loaded.ElapsedSeconds, 10);
        Assert.Equal(result.Summary, loaded.Summary);
        Assert.Equal(result.Discoveries, loaded.Discoveries);
        Assert.Equal(result.Rewards.Count, loaded.Rewards.Count);
        for (int i = 0; i < result.Rewards.Count; i++)
        {
            Assert.Equal(result.Rewards[i].Kind, loaded.Rewards[i].Kind);
            Assert.Equal(result.Rewards[i].Id, loaded.Rewards[i].Id);
            Assert.Equal(result.Rewards[i].Amount, loaded.Rewards[i].Amount);
            Assert.Equal(result.Rewards[i].Description, loaded.Rewards[i].Description);
        }

        Assert.Equal(json, loaded.ToJson());

        Assert.True(LabResult.TryFromJson(json, out LabResult? tried));
        Assert.NotNull(tried);
        Assert.Equal(json, tried!.ToJson());
    }

    [Fact]
    public void Result_FromJson_RejectsInvalidInput()
    {
        Assert.Throws<ArgumentNullException>(() => LabResult.FromJson(null!));
        string[] invalid =
        {
            string.Empty,
            "   ",
            "{",
            "[]",
            "null",
            "{\"schemaVersion\":2,\"kind\":\"spectrometer\",\"outcome\":\"fail\"}",
            "{\"schemaVersion\":1,\"kind\":\"spectrometer\",\"outcome\":\"inProgress\"}",
            "{\"schemaVersion\":1,\"kind\":\"spectrometer\",\"outcome\":\"bogus\"}",
            "{\"schemaVersion\":1,\"kind\":\"spectrometer\"}",
            "{\"schemaVersion\":1,\"kind\":\"bogus\",\"outcome\":\"fail\"}",
            "{\"schemaVersion\":1,\"kind\":\"spectrometer\",\"outcome\":\"fail\",\"score\":\"много\"}",
            "{\"kind\":\"spectrometer\",\"outcome\":\"fail\"}",
        };
        foreach (string json in invalid)
        {
            Assert.Throws<InvalidDataException>(() => LabResult.FromJson(json));
            Assert.False(LabResult.TryFromJson(json, out LabResult? parsed));
            Assert.Null(parsed);
        }

        Assert.False(LabResult.TryFromJson(null, out _));
    }

    [Fact]
    public void Result_Normalize_ClampsAndFilters()
    {
        var result = new LabResult
        {
            Kind = (LabKind)99,
            Difficulty = 99,
            Variant = -10,
            Outcome = LabOutcome.InProgress,
            Score = -500,
            Frames = -10,
            ElapsedSeconds = double.NaN,
            Summary = new string('x', LabConstants.MaxTextLength + 50),
            Discoveries = null!,
            Rewards = null!,
        };
        string normalizedJson = result.ToJson();
        LabResult normalized = LabResult.FromJson(normalizedJson);
        Assert.Equal(LabKind.ParticleAccelerator, normalized.Kind);
        Assert.Equal(3, normalized.Difficulty);
        Assert.Equal(0, normalized.Variant);
        Assert.Equal(LabOutcome.Fail, normalized.Outcome);
        Assert.Equal(0, normalized.Score);
        Assert.Equal(0, normalized.Frames);
        Assert.Equal(0.0, normalized.ElapsedSeconds, 10);
        Assert.Equal(LabConstants.MaxTextLength, normalized.Summary.Length);
        Assert.Empty(normalized.Discoveries);
        Assert.Empty(normalized.Rewards);

        string json = """
        {
          "schemaVersion": 1,
          "kind": "spectrometer",
          "seed": 5,
          "difficulty": 99,
          "variant": -3,
          "outcome": "fail",
          "score": 99999,
          "frames": -50,
          "elapsedSeconds": 12345.678,
          "summary": "SUMMARY_PLACEHOLDER",
          "discoveries": ["spec_hydrogen", "spec_hydrogen", "unknown_id", "", null],
          "rewards": [
            { "kind": "researchPoints", "id": "research_points", "amount": -10, "description": "d" },
            { "kind": "hack", "id": "x", "amount": 1, "description": "d" },
            { "kind": "blueprint", "id": "", "amount": 1, "description": "d" },
            { "kind": "blueprint", "id": "unlock_acc_focus_magnet", "amount": 99999999, "description": "d" },
            null
          ]
        }
        """.Replace("SUMMARY_PLACEHOLDER", new string('y', 400), StringComparison.Ordinal);

        LabResult parsed = LabResult.FromJson(json);
        Assert.Equal(3, parsed.Difficulty);
        Assert.Equal(0, parsed.Variant);
        Assert.Equal(LabConstants.MaxScore, parsed.Score);
        Assert.Equal(0, parsed.Frames);
        Assert.Equal(LabConstants.MaxTimeLimitSeconds, parsed.ElapsedSeconds, 10);
        Assert.Equal(LabConstants.MaxTextLength, parsed.Summary.Length);
        Assert.Single(parsed.Discoveries);
        Assert.Equal("spec_hydrogen", parsed.Discoveries[0]);
        Assert.Equal(2, parsed.Rewards.Count);
        Assert.Equal(LabRewardKinds.ResearchPoints, parsed.Rewards[0].Kind);
        Assert.Equal(0, parsed.Rewards[0].Amount);
        Assert.Equal(LabRewardKinds.Blueprint, parsed.Rewards[1].Kind);
        Assert.Equal(LabConstants.MaxRewardAmount, parsed.Rewards[1].Amount);
    }

    [Fact]
    public void SaveState_JsonRoundtrip_IsStableAndSchema1()
    {
        var service = new LabService(777UL);
        SpectrometerLab spec = NewSpectrometer(service, 1);
        SpectrometerSolve(spec, perfectCalibration: true);
        Assert.False(service.ApplyActiveAction(LabAction.Up));

        // Активная сессия телеметрии с командами и кадрами.
        var telescope = Assert.IsType<TelescopeAstrometryLab>(service.StartSession(LabKind.TelescopeAstrometry, 2, variant: 3));
        Assert.True(service.ApplyActiveAction(LabAction.Secondary));
        Assert.True(service.ApplyActiveAction(LabAction.Up));
        for (int i = 0; i < 20; i++)
        {
            Assert.True(service.StepActiveFrame());
        }

        Assert.True(service.ApplyActiveAction(LabAction.Right));
        service.CaptureActiveSession();
        Assert.NotNull(service.State.ActiveSession);

        string json = service.State.ToJson();
        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"bestScores\"", json);
        Assert.Contains("\"discoveredIds\"", json);
        Assert.Contains("\"unlockedIds\"", json);
        Assert.Contains("\"activeSession\"", json);
        Assert.Contains("\"telescopeAstrometry\"", json);

        LabSaveState loaded = LabSaveState.FromJson(json);
        string json2 = loaded.ToJson();
        Assert.Equal(json, json2);
        Assert.Equal(service.State.TotalResearchPoints, loaded.TotalResearchPoints);
        Assert.Equal(service.State.BestScore, loaded.BestScore);
        Assert.Equal(service.State.SessionsStarted, loaded.SessionsStarted);
        Assert.Equal(service.State.DiscoveredIds, loaded.DiscoveredIds);
        Assert.Equal(service.State.UnlockedIds, loaded.UnlockedIds);
        Assert.Equal(service.State.History.Count, loaded.History.Count);
        Assert.NotNull(loaded.ActiveSession);
        Assert.Equal(telescope.Frame, loaded.ActiveSession!.Frame);
        Assert.Equal(telescope.ActionLog.Count, loaded.ActiveSession.Actions.Count);
        Assert.Equal(telescope.Config.Seed, loaded.ActiveSession.Config.Seed);

        Assert.True(LabSaveState.TryFromJson(json, out LabSaveState? tried));
        Assert.Equal(json, tried!.ToJson());
    }

    [Fact]
    public void SaveState_FromJson_RejectsInvalidVersionAndJson()
    {
        Assert.Throws<ArgumentNullException>(() => LabSaveState.FromJson(null!));
        string[] invalid =
        {
            string.Empty,
            "   ",
            "not json",
            "[]",
            "null",
            "{\"schemaVersion\":2}",
            "{\"schemaVersion\":1,\"rootSeed\":\"abc\"}",
            "{\"schemaVersion\":1,\"activeSession\":{\"config\":{\"kind\":\"bogus\"}}}",
            "{\"schemaVersion\":1,\"history\":[{\"schemaVersion\":1,\"outcome\":\"bogus\"}]}",
        };
        foreach (string json in invalid)
        {
            Assert.Throws<InvalidDataException>(() => LabSaveState.FromJson(json));
            Assert.False(LabSaveState.TryFromJson(json, out LabSaveState? state));
            Assert.Null(state);
        }

        Assert.False(LabSaveState.TryFromJson(null, out _));
    }

    [Fact]
    public void SaveState_Normalize_ClampsDedupesSortsAndTrims()
    {
        var service = new LabService(5UL);
        SpectrometerLab lab = NewSpectrometer(service, 1);
        Assert.True(lab.ApplyAction(LabAction.Primary));
        Assert.NotNull(service.CompleteActiveSession());
        string validResult = service.LastResult!.ToJson();

        var builder = new StringBuilder();
        builder.Append("{\"schemaVersion\":1,\"rootSeed\":11,\"sessionsStarted\":-5,\"totalResearchPoints\":20000000,\"bestScore\":5000,");
        builder.Append("\"bestScores\":[");
        builder.Append("{\"kind\":\"spectrometer\",\"bestScore\":5000,\"sessions\":-2,\"successes\":3,\"partials\":0,\"fails\":0},");
        builder.Append("{\"kind\":\"spectrometer\",\"bestScore\":1,\"sessions\":99}");
        builder.Append("],\"discoveredIds\":[\"spec_hydrogen\",\"spec_hydrogen\",\"bogus\"],");
        builder.Append("\"unlockedIds\":[\"unlock_spec_calibration_chart\",\"hack\",\"unlock_spec_calibration_chart\"],");
        builder.Append("\"history\":[");
        for (int i = 0; i < 40; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            builder.Append(validResult);
        }

        builder.Append("],\"activeSession\":{\"config\":{\"kind\":\"spectrometer\",\"seed\":9,\"difficulty\":99,\"timeLimitSeconds\":9999,\"variant\":-1},");
        builder.Append("\"frame\":99999,\"actions\":[{\"frame\":500,\"action\":\"right\"},{\"frame\":10,\"action\":\"left\"},{\"frame\":-5,\"action\":\"up\"}]}}");

        LabSaveState state = LabSaveState.FromJson(builder.ToString());
        Assert.Equal(1, state.SchemaVersion);
        Assert.Equal(0, state.SessionsStarted);
        Assert.Equal(LabConstants.MaxCounter, state.TotalResearchPoints);
        Assert.Equal(LabConstants.MaxScore, state.BestScore);
        Assert.Single(state.BestScores);
        Assert.Equal(LabKind.Spectrometer, state.BestScores[0].Kind);
        Assert.Equal(LabConstants.MaxScore, state.BestScores[0].BestScore);
        Assert.Equal(0, state.BestScores[0].Sessions);
        Assert.Equal(3, state.BestScores[0].Successes);
        Assert.Equal(new[] { "spec_hydrogen" }, state.DiscoveredIds);
        Assert.Equal(new[] { "unlock_spec_calibration_chart" }, state.UnlockedIds);
        Assert.Equal(LabConstants.MaxHistory, state.History.Count);
        Assert.NotNull(state.ActiveSession);
        Assert.Equal(3, state.ActiveSession!.Config.Difficulty);
        Assert.Equal(120.0, state.ActiveSession.Config.TimeLimitSeconds);
        Assert.Equal(0, state.ActiveSession.Config.Variant);
        Assert.Equal(state.ActiveSession.Config.MaxFrames, state.ActiveSession.Frame);
        Assert.Equal(3, state.ActiveSession.Actions.Count);
        Assert.Equal(0, state.ActiveSession.Actions[0].Frame);
        Assert.Equal(LabActionKind.Up, state.ActiveSession.Actions[0].Action);
        Assert.Equal(10, state.ActiveSession.Actions[1].Frame);
        Assert.Equal(LabActionKind.Left, state.ActiveSession.Actions[1].Action);
        Assert.Equal(500, state.ActiveSession.Actions[2].Frame);
        Assert.Equal(LabActionKind.Right, state.ActiveSession.Actions[2].Action);

        string normalizedAgain = state.ToJson();
        Assert.Equal(normalizedAgain, LabSaveState.FromJson(normalizedAgain).ToJson());
    }

    [Fact]
    public void Service_SeedsAndConfigClamping()
    {
        var service = new LabService(123UL);
        var same = new LabService(123UL);
        ulong seed0 = service.NextSeed(LabKind.Spectrometer);
        Assert.Equal(seed0, service.NextSeed(LabKind.Spectrometer));
        Assert.Equal(seed0, same.NextSeed(LabKind.Spectrometer));
        Assert.NotEqual(seed0, service.NextSeed(LabKind.ParticleAccelerator));
        Assert.NotEqual(seed0, service.NextSeed(LabKind.Spectrometer, variant: 1));

        LabSession session = service.StartSession(LabKind.Spectrometer, difficulty: 99, timeLimitSeconds: 9999.0, variant: -5);
        Assert.Equal(seed0, session.Seed);
        Assert.Equal(3, session.Difficulty);
        Assert.Equal(120.0, session.TimeLimitSeconds);
        Assert.Equal(0, session.Variant);
        Assert.Equal(LabConstants.MaxFrames, session.MaxFrames);
        Assert.Equal(1, service.State.SessionsStarted);
        Assert.True(service.HasActiveSession);
        Assert.NotEqual(seed0, service.NextSeed(LabKind.Spectrometer));

        Assert.Throws<InvalidOperationException>(() => service.StartSession(LabKind.Spectrometer));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.StartSession((LabKind)55));

        Assert.True(service.AbortActiveSession());
        Assert.False(service.AbortActiveSession());
        Assert.False(service.HasActiveSession);
        Assert.Null(service.LastResult);
        Assert.Empty(service.State.History);

        LabSession second = service.StartSession(LabKind.Spectrometer, difficulty: -7, timeLimitSeconds: 0.1, variant: 5000);
        Assert.Equal(1, second.Difficulty);
        Assert.Equal(5.0, second.TimeLimitSeconds);
        Assert.Equal(999, second.Variant);
        Assert.Equal(150, second.MaxFrames);
        Assert.Equal(2, service.State.SessionsStarted);
    }

    [Fact]
    public void Service_CommitSuccess_AppliesStateAndRewardHooksDataOnly()
    {
        var service = new LabService(101UL);
        SpectrometerLab lab = NewSpectrometer(service, 1);
        SpectrometerSolve(lab, perfectCalibration: true);
        Assert.True(lab.IsFinished);
        LabResult? result = service.CompleteActiveSession();
        Assert.Null(service.ActiveSession);
        Assert.NotNull(result);
        Assert.Equal(LabOutcome.Success, result!.Outcome);
        Assert.InRange(result.Score, 600, 1000);
        Assert.Single(service.State.History);
        Assert.Equal(result.Score, service.State.BestScore);
        Assert.Equal(result.Score, service.GetBestScore(LabKind.Spectrometer));

        LabBestScore? best = service.GetBest(LabKind.Spectrometer);
        Assert.NotNull(best);
        Assert.Equal(1, best!.Sessions);
        Assert.Equal(1, best.Successes);
        Assert.Equal(0, best.Partials);
        Assert.Equal(0, best.Fails);

        int expectedPoints = (100 * 1) + (result.Score >= LabRewardRules.HighScoreThreshold ? 50 : 0);
        Assert.Equal(expectedPoints, service.State.TotalResearchPoints);
        string discoveryId = "spec_" + lab.TargetElement.Id;
        Assert.Contains(discoveryId, service.State.DiscoveredIds);
        Assert.True(service.IsDiscovered(discoveryId));
        Assert.Contains(LabCatalog.Get(LabKind.Spectrometer).UnlockId, service.State.UnlockedIds);
        Assert.Contains(LabCatalog.Get(LabKind.Spectrometer).AchievementId, service.State.UnlockedIds);
        Assert.Equal(
            result.Score >= LabRewardRules.HighScoreThreshold,
            service.State.UnlockedIds.Contains(LabCatalog.Get(LabKind.Spectrometer).Tier2UnlockId));

        // Ресурсный гук — только данные: в состояние он не попадает.
        bool hasResourceHook = false;
        foreach (LabRewardHook hook in result.Rewards)
        {
            if (hook.Kind == LabRewardKinds.Resource && hook.Id == "research_data")
            {
                hasResourceHook = true;
                Assert.Equal(result.Score >= LabRewardRules.HighScoreThreshold ? 2 : 1, hook.Amount);
                Assert.DoesNotContain(hook.Id, service.State.UnlockedIds);
                Assert.DoesNotContain(hook.Id, service.State.DiscoveredIds);
            }
        }

        Assert.True(hasResourceHook);
        Assert.Contains(result.Rewards, static hook => hook.Kind == LabRewardKinds.ResearchPoints && hook.Id == "research_points");
        Assert.Contains(result.Rewards, static hook => hook.Kind == LabRewardKinds.Blueprint && hook.Id == "unlock_spec_calibration_chart");
        Assert.Contains(result.Rewards, static hook => hook.Kind == LabRewardKinds.Achievement && hook.Id == "ach_lab_spectrometer_first");
        Assert.Equal(
            result.Score >= LabRewardRules.HighScoreThreshold,
            result.Rewards.Exists(static hook => hook.Kind == LabRewardKinds.Blueprint && hook.Id == "unlock_spec_high_res_slit"));
    }

    [Fact]
    public void RewardRules_HighScoreGivesTier2AndBonus_LowScoreDoesNot()
    {
        var lowService = new LabService(1UL);
        LabSession lowSession = lowService.StartSession(LabKind.TelescopeAstrometry, 2);
        var lowResult = new LabResult
        {
            Kind = LabKind.TelescopeAstrometry,
            Outcome = LabOutcome.Success,
            Score = LabRewardRules.HighScoreThreshold - 1,
        };
        List<LabRewardHook> lowHooks = LabRewardRules.Build(lowSession, lowResult);
        Assert.Equal(4, lowHooks.Count);
        Assert.Equal(100 * 2, lowHooks[0].Amount);
        Assert.Equal(LabRewardKinds.Resource, lowHooks[1].Kind);
        Assert.Equal(1, lowHooks[1].Amount);
        Assert.Equal("unlock_astro_adaptive_optics", lowHooks[2].Id);
        Assert.Equal(LabRewardKinds.Achievement, lowHooks[3].Kind);

        var highResult = new LabResult
        {
            Kind = LabKind.TelescopeAstrometry,
            Outcome = LabOutcome.Success,
            Score = LabRewardRules.HighScoreThreshold,
        };
        List<LabRewardHook> highHooks = LabRewardRules.Build(lowSession, highResult);
        Assert.Equal(5, highHooks.Count);
        Assert.Equal((100 * 2) + 50, highHooks[0].Amount);
        Assert.Equal(2, highHooks[1].Amount);
        Assert.Contains(highHooks, static hook => hook.Kind == LabRewardKinds.Blueprint && hook.Id == "unlock_astro_deep_survey" && hook.Amount == 1);

        var partialResult = new LabResult
        {
            Kind = LabKind.TelescopeAstrometry,
            Outcome = LabOutcome.Partial,
            Score = 999,
        };
        List<LabRewardHook> partialHooks = LabRewardRules.Build(lowSession, partialResult);
        Assert.Single(partialHooks);
        Assert.Equal(LabRewardKinds.ResearchPoints, partialHooks[0].Kind);
        Assert.Equal(40 * 2, partialHooks[0].Amount);

        var failResult = new LabResult
        {
            Kind = LabKind.TelescopeAstrometry,
            Outcome = LabOutcome.Fail,
            Score = 0,
        };
        List<LabRewardHook> failHooks = LabRewardRules.Build(lowSession, failResult);
        Assert.Single(failHooks);
        Assert.Equal(10 * 2, failHooks[0].Amount);

        var progressResult = new LabResult
        {
            Kind = LabKind.TelescopeAstrometry,
            Outcome = LabOutcome.InProgress,
        };
        Assert.Empty(LabRewardRules.Build(lowSession, progressResult));
    }

    [Fact]
    public void Service_CommitPartialAndFail_GiveExpectedPointsWithoutUnlocks()
    {
        var service = new LabService(202UL);
        SpectrometerLab partialLab = NewSpectrometer(service, 2);
        SpectrometerSolve(partialLab, perfectCalibration: false);
        Assert.NotNull(service.CompleteActiveSession());
        Assert.NotNull(service.LastResult);
        Assert.Equal(LabOutcome.Partial, service.LastResult!.Outcome);
        Assert.InRange(service.LastResult.Score, 250, 500);
        Assert.Equal(40 * 2, service.State.TotalResearchPoints);
        Assert.Empty(service.State.DiscoveredIds);
        Assert.Empty(service.State.UnlockedIds);
        Assert.Equal(LabRewardKinds.ResearchPoints, service.LastResult.Rewards[0].Kind);
        Assert.Single(service.LastResult.Rewards);
        LabBestScore? best = service.GetBest(LabKind.Spectrometer);
        Assert.NotNull(best);
        Assert.Equal(1, best!.Partials);

        // Немедленное подтверждение неверного кандидата — провал.
        SpectrometerLab failLab = NewSpectrometer(service, 1);
        Assert.NotEqual(failLab.TargetElement.Id, failLab.CandidateElement.Id);
        Assert.True(service.ApplyActiveAction(LabAction.Primary));
        Assert.NotNull(service.LastResult);
        Assert.Equal(LabOutcome.Fail, service.LastResult!.Outcome);
        Assert.Equal((40 * 2) + 10, service.State.TotalResearchPoints);
        Assert.Empty(service.State.DiscoveredIds);
        Assert.Empty(service.State.UnlockedIds);
        best = service.GetBest(LabKind.Spectrometer);
        Assert.NotNull(best);
        Assert.Equal(2, best!.Sessions);
        Assert.Equal(1, best.Fails);
        Assert.Equal(2, service.State.History.Count);
    }

    [Fact]
    public void Service_HistoryIsCappedAndCountersAccumulate()
    {
        var service = new LabService(303UL);
        var seeds = new HashSet<ulong>();
        for (int i = 0; i < 35; i++)
        {
            LabSession session = service.StartSession(LabKind.Spectrometer, 1);
            Assert.True(seeds.Add(session.Seed));
            Assert.True(service.ApplyActiveAction(LabAction.Primary));
            Assert.NotNull(service.LastResult);
            Assert.Equal(LabOutcome.Fail, service.LastResult!.Outcome);
        }

        Assert.Equal(LabConstants.MaxHistory, service.State.History.Count);
        Assert.Equal(35, service.State.SessionsStarted);
        Assert.Equal(35 * 10, service.State.TotalResearchPoints);
        LabBestScore? best = service.GetBest(LabKind.Spectrometer);
        Assert.NotNull(best);
        Assert.Equal(35, best!.Sessions);
        Assert.Equal(0, best.Successes);
        Assert.Equal(0, best.Partials);
        Assert.Equal(35, best.Fails);
        Assert.True(best.BestScore >= 0 && best.BestScore <= 150);
        Assert.Single(service.State.BestScores);
        Assert.Equal(32, service.State.History.Count);
    }

    [Theory]
    [InlineData(LabKind.ParticleAccelerator)]
    [InlineData(LabKind.Spectrometer)]
    [InlineData(LabKind.ChemistryTitration)]
    [InlineData(LabKind.TelescopeAstrometry)]
    public void Service_ActiveSessionReplay_RestoresIdenticalStateAndResult(LabKind kind)
    {
        var service = new LabService(4242UL);
        LabSession original = service.StartSession(kind, difficulty: 2, variant: 1);
        ApplyScriptedPrelude(service, kind);
        Assert.NotNull(service.ActiveSession);
        LabSession active = service.ActiveSession!;
        int frame = active.Frame;
        int logCount = active.ActionLog.Count;
        string status = active.StatusText;

        service.CaptureActiveSession();
        string saved = service.State.ToJson();
        LabSaveState loadedState = LabSaveState.FromJson(saved);
        var restoredService = new LabService(loadedState);
        Assert.True(restoredService.RestoreActiveSession());
        LabSession restored = restoredService.ActiveSession!;
        Assert.Equal(kind, restored.Kind);
        Assert.Equal(active.Seed, restored.Seed);
        Assert.Equal(active.Difficulty, restored.Difficulty);
        Assert.Equal(active.Variant, restored.Variant);
        Assert.Equal(frame, restored.Frame);
        Assert.Equal(logCount, restored.ActionLog.Count);
        Assert.Equal(active.ElapsedSeconds, restored.ElapsedSeconds, 12);
        Assert.Equal(active.Outcome, restored.Outcome);
        Assert.Equal(active.Score, restored.Score);
        Assert.Equal(status, restored.StatusText);
        Assert.Equal(active.Summary, restored.Summary);

        if (active is ParticleAcceleratorLab accA && restored is ParticleAcceleratorLab accB)
        {
            Assert.Equal(accA.EnergyGeV, accB.EnergyGeV, 12);
            Assert.Equal(accA.BeamSpread, accB.BeamSpread, 12);
            Assert.Equal(accA.RfGainGeVPerSecond, accB.RfGainGeVPerSecond, 12);
            Assert.Equal(accA.FocusStrength, accB.FocusStrength, 12);
            Assert.Equal(accA.TargetEnergyGeV, accB.TargetEnergyGeV, 12);
            Assert.Equal(accA.BeamCurrent, accB.BeamCurrent, 12);
        }
        else if (active is TelescopeAstrometryLab telA && restored is TelescopeAstrometryLab telB)
        {
            Assert.Equal(telA.SimTimeDays, telB.SimTimeDays, 12);
            Assert.Equal(telA.PeriodEstimateDays, telB.PeriodEstimateDays, 12);
            Assert.Equal(telA.DepthEstimate, telB.DepthEstimate, 12);
            Assert.Equal(telA.Samples.Count, telB.Samples.Count);
            for (int i = 0; i < telA.Samples.Count; i++)
            {
                Assert.Equal(telA.Samples[i], telB.Samples[i]);
            }
        }
        else if (active is ChemistryTitrationLab chemA && restored is ChemistryTitrationLab chemB)
        {
            Assert.Equal(chemA.AddedVolumeMl, chemB.AddedVolumeMl, 12);
            Assert.Equal(chemA.CurrentPh, chemB.CurrentPh, 12);
            Assert.Equal(chemA.ValveLevel, chemB.ValveLevel);
        }
        else if (active is SpectrometerLab specA && restored is SpectrometerLab specB)
        {
            Assert.Equal(specA.CalibrationNm, specB.CalibrationNm, 12);
            Assert.Equal(specA.CandidateIndex, specB.CandidateIndex);
            Assert.Equal(specA.ScanCount, specB.ScanCount);
            Assert.Equal(specA.ObservedRawLinesNm, specB.ObservedRawLinesNm);
        }

        // Одинаковое продолжение: несколько кадров и завершающая команда Primary.
        for (int i = 0; i < 25; i++)
        {
            service.StepActiveFrame();
            restoredService.StepActiveFrame();
        }

        if (service.ActiveSession is not null)
        {
            service.ApplyActiveAction(LabAction.Secondary);
            restoredService.ApplyActiveAction(LabAction.Secondary);
            service.ApplyActiveAction(LabAction.Primary);
            restoredService.ApplyActiveAction(LabAction.Primary);
        }

        Assert.Null(service.ActiveSession);
        Assert.Null(restoredService.ActiveSession);
        Assert.NotNull(service.LastResult);
        Assert.NotNull(restoredService.LastResult);
        Assert.Equal(service.LastResult!.ToJson(), restoredService.LastResult!.ToJson());
        Assert.Equal(service.State.History.Count, restoredService.State.History.Count);
        Assert.Equal(service.State.TotalResearchPoints, restoredService.State.TotalResearchPoints);
        Assert.Equal(service.State.BestScore, restoredService.State.BestScore);
        Assert.Equal(service.State.UnlockedIds, restoredService.State.UnlockedIds);
        Assert.Equal(service.State.DiscoveredIds, restoredService.State.DiscoveredIds);
        Assert.Equal(service.State.ToJson(), restoredService.State.ToJson());
    }

    [Fact]
    public void Service_RestoreFinishedSnapshot_AutoCommits()
    {
        var state = new LabSaveState
        {
            SchemaVersion = 1,
            RootSeed = 9UL,
            ActiveSession = new LabActiveSession
            {
                Config = Config(LabKind.Spectrometer, 12345UL, 1, 30.0, 0),
                Frame = 3,
                Actions = new List<LabTimedAction> { new(0, LabActionKind.Primary) },
            },
        };
        var service = new LabService(state);
        Assert.True(service.RestoreActiveSession());
        Assert.Null(service.ActiveSession);
        Assert.NotNull(service.LastResult);
        Assert.Equal(LabOutcome.Fail, service.LastResult!.Outcome);
        Assert.Single(service.State.History);
        Assert.Null(service.State.ActiveSession);
        Assert.False(service.RestoreActiveSession());
        Assert.Null(service.ActiveSession);
    }

    [Fact]
    public void Session_TimeoutFinishBasicsAndActionLogCap()
    {
        LabSession lab = LabSessionFactory.Create(Config(LabKind.ChemistryTitration, 8UL, 1, 5.0, 0));
        Assert.Throws<InvalidOperationException>(() => lab.BuildResult());
        Assert.Equal(150, lab.MaxFrames);
        for (int i = 0; i < 149; i++)
        {
            lab.StepFrame();
        }

        Assert.False(lab.IsFinished);
        lab.StepFrame();
        Assert.True(lab.IsFinished);
        Assert.Equal(150, lab.Frame);
        Assert.True(lab.BuildResult().TryFromJsonSelf());
        int score = lab.Score;
        lab.StepFrame();
        Assert.Equal(150, lab.Frame);
        Assert.Equal(score, lab.Score);
        Assert.False(lab.ApplyAction(LabAction.Up));

        LabSession capped = LabSessionFactory.Create(Config(LabKind.Spectrometer, 9UL, 1, 30.0, 0));
        for (int i = 0; i < LabConstants.MaxLoggedActions; i++)
        {
            Assert.True(capped.ApplyAction(LabAction.Up));
        }

        Assert.Equal(LabConstants.MaxLoggedActions, capped.ActionLog.Count);
        int candidate = Assert.IsType<SpectrometerLab>(capped).CandidateIndex;
        Assert.False(capped.ApplyAction(LabAction.Up));
        Assert.Equal(candidate, Assert.IsType<SpectrometerLab>(capped).CandidateIndex);
    }

    [Fact]
    public void Factory_RestoreClampsFrameAndSanitizesActions()
    {
        LabSessionConfig config = Config(LabKind.Spectrometer, 55UL, 1, 30.0, 0);
        var garbage = new List<LabTimedAction?>
        {
            null,
            new LabTimedAction(-50, LabActionKind.Up),
            new LabTimedAction(999999, (LabActionKind)777),
            new LabTimedAction(20, LabActionKind.Right),
            new LabTimedAction(5, LabActionKind.Secondary),
        };
        LabSession restored = LabSessionFactory.Restore(config, 100, garbage!);
        Assert.Equal(900, config.MaxFrames);
        Assert.False(restored.IsFinished);
        Assert.Equal(100, restored.Frame);
        Assert.Equal(3, restored.ActionLog.Count);
        Assert.Equal(0, restored.ActionLog[0].Frame);
        Assert.Equal(LabActionKind.Up, restored.ActionLog[0].Action);
        Assert.Equal(5, restored.ActionLog[1].Frame);
        Assert.Equal(LabActionKind.Secondary, restored.ActionLog[1].Action);
        Assert.Equal(20, restored.ActionLog[2].Frame);
        Assert.Equal(LabActionKind.Right, restored.ActionLog[2].Action);

        LabSession clampedTimeout = LabSessionFactory.Restore(config, 999999, null);
        Assert.True(clampedTimeout.IsFinished);
        Assert.Equal(clampedTimeout.MaxFrames, clampedTimeout.Frame);
        Assert.NotEqual(LabOutcome.InProgress, clampedTimeout.Outcome);
        Assert.InRange(clampedTimeout.Score, 0, 400);

        LabSession empty = LabSessionFactory.Restore(config, -10, null);
        Assert.Equal(0, empty.Frame);
        Assert.Empty(empty.ActionLog);
        Assert.Throws<ArgumentNullException>(() => LabSessionFactory.Create(null!));
        Assert.Throws<ArgumentNullException>(() => LabSessionFactory.Restore(null!, 0, null));
    }

    [Theory]
    [InlineData(LabKind.ParticleAccelerator)]
    [InlineData(LabKind.Spectrometer)]
    [InlineData(LabKind.ChemistryTitration)]
    [InlineData(LabKind.TelescopeAstrometry)]
    public void AllLabs_SameSeedAndScript_GiveIdenticalResultJson_AndReplayFromScratch(LabKind kind)
    {
        LabSessionConfig config = Config(kind, 314159UL, 2, 30.0, 3);
        LabSession first = RunScript(config);
        LabSession second = RunScript(config);
        Assert.True(first.IsFinished);
        Assert.True(second.IsFinished);
        string json = first.BuildResult().ToJson();
        Assert.Equal(json, second.BuildResult().ToJson());
        Assert.Equal(LabResult.FromJson(json).ToJson(), json);

        LabSession replayed = LabSessionFactory.Restore(config, first.Frame, first.ActionLog);
        Assert.True(replayed.IsFinished);
        Assert.Equal(first.Frame, replayed.Frame);
        Assert.Equal(first.Outcome, replayed.Outcome);
        Assert.Equal(first.Score, replayed.Score);
        Assert.Equal(json, replayed.BuildResult().ToJson());

        LabSession differentSeed = RunScript(Config(kind, 271828UL, 2, 30.0, 3));
        Assert.True(differentSeed.IsFinished);
        string otherJson = differentSeed.BuildResult().ToJson();
        Assert.Contains("\"seed\": " + 314159UL.ToString(System.Globalization.CultureInfo.InvariantCulture), json);
        Assert.Contains("\"seed\": " + 271828UL.ToString(System.Globalization.CultureInfo.InvariantCulture), otherJson);
        Assert.NotEqual(json, otherJson);
    }

    [Fact]
    public void Catalog_IsValidAndConsistent()
    {
        Assert.Equal(4, LabCatalog.Count);
        Assert.Equal(4, LabCatalog.All.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < LabCatalog.Count; i++)
        {
            LabInfo info = LabCatalog.All[i];
            Assert.Equal((LabKind)i, info.Kind);
            Assert.Same(info, LabCatalog.Get(info.Kind));
            Assert.True(ids.Add(info.Id));
            Assert.False(string.IsNullOrWhiteSpace(info.Title));
            Assert.False(string.IsNullOrWhiteSpace(info.Subtitle));
            Assert.False(string.IsNullOrWhiteSpace(info.Description));
            Assert.False(string.IsNullOrWhiteSpace(info.ControlsHint));
            Assert.False(string.IsNullOrWhiteSpace(info.LowSpecHint));
            Assert.False(string.IsNullOrWhiteSpace(info.PrimaryLabel));
            Assert.False(string.IsNullOrWhiteSpace(info.SecondaryLabel));
            Assert.True(LabCatalog.IsKnownUnlock(info.UnlockId));
            Assert.True(LabCatalog.IsKnownUnlock(info.Tier2UnlockId));
            Assert.True(LabCatalog.IsKnownUnlock(info.AchievementId));
            Assert.NotEqual(info.UnlockId, info.Tier2UnlockId);
            Assert.NotEqual(info.UnlockId, info.AchievementId);
            Assert.False(string.IsNullOrWhiteSpace(LabCatalog.UnlockTitle(info.UnlockId)));
            Assert.False(LabCatalog.IsKnownUnlock("unknown_unlock"));
            Assert.False(LabCatalog.IsKnownUnlock(null));
            Assert.True(LabDiscoveryCatalog.ForKind(info.Kind).Count >= 3);
        }

        Assert.Equal("particle_accelerator", LabCatalog.Get((LabKind)999).Id);
        Assert.True(LabDiscoveryCatalog.TryGet("acc_quark_gluon", out LabDiscovery? discovery));
        Assert.NotNull(discovery);
        Assert.Equal(LabKind.ParticleAccelerator, discovery!.Kind);
        Assert.Equal("Кварк-глюонная плазма", LabDiscoveryCatalog.Title("acc_quark_gluon"));
        Assert.Equal("unknown", LabDiscoveryCatalog.Title("unknown"));
        Assert.False(LabDiscoveryCatalog.TryGet(null, out _));
        Assert.False(LabDiscoveryCatalog.TryGet("unknown", out _));
    }

    private static void ApplyScriptedPrelude(LabService service, LabKind kind)
    {
        switch (kind)
        {
            case LabKind.ParticleAccelerator:
                service.ApplyActiveAction(LabAction.Right);
                service.ApplyActiveAction(LabAction.Up);
                service.ApplyActiveAction(LabAction.Up);
                for (int i = 0; i < 18; i++)
                {
                    service.StepActiveFrame();
                }

                service.ApplyActiveAction(LabAction.Secondary);
                for (int i = 0; i < 7; i++)
                {
                    service.StepActiveFrame();
                }

                break;
            case LabKind.ChemistryTitration:
                service.ApplyActiveAction(LabAction.Up);
                for (int i = 0; i < 12; i++)
                {
                    service.StepActiveFrame();
                }

                service.ApplyActiveAction(LabAction.Down);
                service.ApplyActiveAction(LabAction.Secondary);
                service.ApplyActiveAction(LabAction.Secondary);
                break;
            case LabKind.Spectrometer:
                service.ApplyActiveAction(LabAction.Right);
                service.ApplyActiveAction(LabAction.Right);
                service.ApplyActiveAction(LabAction.Secondary);
                service.ApplyActiveAction(LabAction.Down);
                for (int i = 0; i < 9; i++)
                {
                    service.StepActiveFrame();
                }

                break;
            default:
                service.ApplyActiveAction(LabAction.Secondary);
                service.ApplyActiveAction(LabAction.Secondary);
                service.ApplyActiveAction(LabAction.Up);
                service.ApplyActiveAction(LabAction.Right);
                for (int i = 0; i < 23; i++)
                {
                    service.StepActiveFrame();
                }

                break;
        }
    }

    private static LabSession RunScript(LabSessionConfig config)
    {
        LabSession session = LabSessionFactory.Create(config);
        session.ApplyAction(LabAction.Up);
        session.ApplyAction(LabAction.Right);
        for (int i = 0; i < 12; i++)
        {
            session.StepFrame();
        }

        session.ApplyAction(LabAction.Secondary);
        session.ApplyAction(LabAction.Down);
        for (int i = 0; i < 10; i++)
        {
            session.StepFrame();
        }

        session.ApplyAction(LabAction.Primary);
        return session;
    }
}

internal static class LabTestExtensions
{
    public static bool TryFromJsonSelf(this LabResult result)
    {
        string json = result.ToJson();
        return LabResult.TryFromJson(json, out LabResult? parsed) && parsed is not null;
    }
}
