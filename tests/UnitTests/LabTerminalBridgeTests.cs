using System;
using DarkSpace.Core.Labs;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты моста научного терминала хаба: открытие/закрытие, применение наград завершённой сессии
/// (очки исследований, кредиты из научных данных, чертежи), защита от повторного начисления и
/// сохранение истории результатов через JSON.
/// </summary>
public sealed class LabTerminalBridgeTests
{
    private const ulong WorldSeed = 0x4C41425553455231UL; // "LABUSER1"

    [Fact]
    public void OpenClose_TogglesStateAndRaisesEventsOnce()
    {
        var bridge = new LabTerminalBridge(WorldSeed);
        int opened = 0;
        int closed = 0;
        bridge.Opened += () => opened++;
        bridge.Closed += () => closed++;

        Assert.False(bridge.IsOpen);
        Assert.True(bridge.Open());
        Assert.True(bridge.IsOpen);
        Assert.Equal(1, opened);

        Assert.False(bridge.Open());
        Assert.Equal(1, opened);

        Assert.True(bridge.Toggle());
        Assert.False(bridge.IsOpen);
        Assert.Equal(1, closed);

        Assert.False(bridge.Close());
        Assert.Equal(1, closed);
        Assert.True(bridge.Toggle());
        Assert.True(bridge.IsOpen);
        Assert.Equal(2, opened);
    }

    [Fact]
    public void RootSeed_IsDeterministicPerWorldAndForeignStateIsIgnored()
    {
        var first = new LabTerminalBridge(WorldSeed);
        var second = new LabTerminalBridge(WorldSeed);
        Assert.Equal(first.Service.State.RootSeed, second.Service.State.RootSeed);
        Assert.Equal(LabTerminalBridge.RootSeedFor(WorldSeed), first.Service.State.RootSeed);
        Assert.NotEqual(first.Service.State.RootSeed, LabTerminalBridge.RootSeedFor(WorldSeed + 1UL));

        var foreign = new LabSaveState
        {
            SchemaVersion = LabSaveState.CurrentSchemaVersion,
            RootSeed = 12345UL,
            TotalResearchPoints = 999,
        };
        foreign.History.Add(BuildResult(LabKind.Spectrometer, LabOutcome.Success, 500, seed: 7UL));

        var restored = new LabTerminalBridge(WorldSeed, foreign);
        Assert.Equal(LabTerminalBridge.RootSeedFor(WorldSeed), restored.Service.State.RootSeed);
        Assert.Equal(0, restored.Service.State.TotalResearchPoints);
        Assert.Equal(0, restored.HistoryCount);
    }

    [Fact]
    public void ApplyResult_AfterCompletedSession_AppliesRewardsOnce()
    {
        double banked = 0.0;
        var bridge = new LabTerminalBridge(WorldSeed, null, amount =>
        {
            banked += amount;
            return true;
        });
        bridge.Open();

        LabResult result = RunSuccessfulAcceleratorSession(bridge);
        Assert.Equal(LabOutcome.Success, result.Outcome);

        LabRewardApplication? application = bridge.ApplyResult(result);
        Assert.NotNull(application);
        Assert.True(application!.Applied);
        Assert.Equal(LabKind.ParticleAccelerator, application.Kind);
        Assert.Equal(result.Outcome, application.Outcome);
        Assert.Equal(result.Score, application.Score);

        Assert.InRange(application.ResearchPoints, 100, LabConstants.MaxCounter);
        Assert.InRange(application.ResearchData, 1, 4);
        Assert.Equal(application.ResearchData * LabTerminalBridge.CreditsPerResearchData, application.Credits, 9);
        Assert.True(application.CreditsApplied);
        Assert.Equal(application.Credits, banked, 9);
        Assert.Equal(application.Credits, bridge.TotalCreditsBanked, 9);
        Assert.Equal(application.ResearchPoints, bridge.TotalResearchPointsAwarded);

        LabInfo info = LabCatalog.Get(LabKind.ParticleAccelerator);
        Assert.Contains(info.UnlockId, application.Blueprints);
        Assert.True(bridge.Service.IsUnlocked(info.UnlockId));
        Assert.True(bridge.Service.State.TotalResearchPoints >= application.ResearchPoints);
        Assert.Equal(1, bridge.HistoryCount);
        Assert.Same(application, bridge.LastApplication);

        // Повторное применение того же результата не начисляет кредиты и не растит историю.
        LabRewardApplication? duplicate = bridge.ApplyResult(result);
        Assert.NotNull(duplicate);
        Assert.False(duplicate!.Applied);
        Assert.False(duplicate.CreditsApplied);
        Assert.Equal(application.Credits, banked, 9);
        Assert.Equal(application.Credits, bridge.TotalCreditsBanked, 9);
        Assert.Equal(1, bridge.HistoryCount);
        Assert.Equal(2, bridge.Applications.Count);

        // Очки исследований подтверждаются один раз: повторный отчёт не увеличивает счётчик.
        Assert.Equal(application.ResearchPoints, bridge.TotalResearchPointsAwarded);
    }

    [Fact]
    public void ApplyResult_WithoutCreditSink_ReportsCreditsButDoesNotBankThem()
    {
        var bridge = new LabTerminalBridge(WorldSeed);
        var result = BuildResult(LabKind.Spectrometer, LabOutcome.Success, 640, seed: 11UL);
        bridge.Service.State.UnlockedIds.Add(LabCatalog.Get(LabKind.Spectrometer).UnlockId);

        LabRewardApplication? application = bridge.ApplyResult(result);
        Assert.NotNull(application);
        Assert.True(application!.Applied);
        Assert.Equal(2, application.ResearchData);
        Assert.Equal(2 * LabTerminalBridge.CreditsPerResearchData, application.Credits, 9);
        Assert.False(application.CreditsApplied);
        Assert.Equal(0.0, bridge.TotalCreditsBanked, 9);
        Assert.Contains(LabCatalog.Get(LabKind.Spectrometer).UnlockId, application.Blueprints);
    }

    [Fact]
    public void ApplyResult_RejectsNullAndUnfinishedResults()
    {
        var bridge = new LabTerminalBridge(WorldSeed);
        Assert.Null(bridge.ApplyResult(null));
        Assert.Null(bridge.ApplyResult(new LabResult { Outcome = LabOutcome.InProgress }));
        Assert.Empty(bridge.Applications);
        Assert.Equal(0, bridge.HistoryCount);
    }

    [Fact]
    public void History_SurvivesJsonRoundTrip_AndRestoredBridgeAppliesNewResults()
    {
        double banked = 0.0;
        var bridge = new LabTerminalBridge(WorldSeed, null, amount =>
        {
            banked += amount;
            return true;
        });
        LabResult result = RunSuccessfulAcceleratorSession(bridge);
        LabRewardApplication application = Assert.IsType<LabRewardApplication>(bridge.ApplyResult(result));

        string json = bridge.ToJson();
        LabTerminalBridge restored = LabTerminalBridge.FromJson(json, WorldSeed, amount =>
        {
            banked += amount;
            return true;
        });

        Assert.Equal(1, restored.HistoryCount);
        Assert.Equal(bridge.Service.State.TotalResearchPoints, restored.Service.State.TotalResearchPoints);
        Assert.Equal(bridge.Service.State.BestScore, restored.Service.State.BestScore);
        Assert.Equal(bridge.Service.State.DiscoveredIds, restored.Service.State.DiscoveredIds);
        Assert.Equal(bridge.Service.State.UnlockedIds, restored.Service.State.UnlockedIds);
        Assert.Equal(result.Kind, restored.Service.State.History[0].Kind);
        Assert.Equal(result.Score, restored.Service.State.History[0].Score);
        Assert.Equal(application.Credits, banked, 9);

        // Восстановленный мост применяет новый результат ровно один раз, как и свежий.
        restored.Service.State.UnlockedIds.Add(LabCatalog.Get(LabKind.Spectrometer).UnlockId);
        LabResult fresh = BuildResult(LabKind.Spectrometer, LabOutcome.Success, 500, seed: 4242UL);
        double bankedBefore = banked;
        LabRewardApplication? freshApplication = restored.ApplyResult(fresh);
        Assert.NotNull(freshApplication);
        Assert.True(freshApplication!.Applied);
        Assert.True(freshApplication.CreditsApplied);
        Assert.Equal(bankedBefore + freshApplication.Credits, banked, 9);
        Assert.Equal(1, restored.HistoryCount);

        LabRewardApplication? duplicate = restored.ApplyResult(fresh);
        Assert.NotNull(duplicate);
        Assert.False(duplicate!.Applied);
        Assert.Equal(bankedBefore + freshApplication.Credits, banked, 9);
    }

    [Fact]
    public void History_IsClampedToSaveLimit()
    {
        var bridge = new LabTerminalBridge(WorldSeed);
        LabSaveState state = bridge.Service.State;
        for (int i = 0; i < LabConstants.MaxHistory + 8; i++)
        {
            state.History.Add(BuildResult(LabKind.ChemistryTitration, LabOutcome.Partial, 300 + i, (ulong)(100 + i)));
        }

        state.Normalize();
        var restored = new LabTerminalBridge(WorldSeed, state);
        Assert.Equal(LabConstants.MaxHistory, restored.HistoryCount);
    }

    [Fact]
    public void FormatApplication_UsesInvariantShortLine()
    {
        var application = new LabRewardApplication
        {
            Applied = true,
            Kind = LabKind.TelescopeAstrometry,
            Outcome = LabOutcome.Success,
            Score = 812,
            ResearchPoints = 150,
            ResearchData = 2,
            Credits = 50.0,
            CreditsApplied = true,
            Blueprints = new[] { LabCatalog.Get(LabKind.TelescopeAstrometry).UnlockId },
        };

        string line = LabTerminalBridge.FormatApplication(application);
        Assert.Contains("успех", line);
        Assert.Contains("812", line);
        Assert.Contains("+150", line);
        Assert.Contains("+50", line);
        Assert.Throws<ArgumentNullException>(() => LabTerminalBridge.FormatApplication(null!));
    }

    private static LabResult BuildResult(LabKind kind, LabOutcome outcome, int score, ulong seed)
    {
        LabInfo info = LabCatalog.Get(kind);
        var result = new LabResult
        {
            SchemaVersion = LabResult.CurrentSchemaVersion,
            Kind = kind,
            Seed = seed,
            Difficulty = 1,
            Outcome = outcome,
            Score = score,
            Frames = 120,
            ElapsedSeconds = 4.0,
            Summary = "Тестовый результат.",
        };
        result.Rewards.Add(new LabRewardHook
        {
            Kind = LabRewardKinds.ResearchPoints,
            Id = "research_points",
            Amount = outcome == LabOutcome.Success ? 100 : 40,
            Description = "Очки исследований",
        });
        if (outcome == LabOutcome.Success)
        {
            result.Rewards.Add(new LabRewardHook
            {
                Kind = LabRewardKinds.Resource,
                Id = "research_data",
                Amount = 2,
                Description = "Научные данные",
            });
            result.Rewards.Add(new LabRewardHook
            {
                Kind = LabRewardKinds.Blueprint,
                Id = info.UnlockId,
                Amount = 1,
                Description = info.UnlockTitle,
            });
        }

        return result.Clamped();
    }

    private static LabResult RunSuccessfulAcceleratorSession(LabTerminalBridge bridge)
    {
        LabService service = bridge.Service;
        var session = Assert.IsType<ParticleAcceleratorLab>(
            service.StartSession(LabKind.ParticleAccelerator, LabConstants.DefaultDifficulty));

        while (session.FocusStrength < 0.70 - 1e-9)
        {
            service.ApplyActiveAction(LabAction.Right);
        }

        double holdRf = Math.Round(0.35 / ParticleAcceleratorLab.RfGainStep, MidpointRounding.AwayFromZero)
            * ParticleAcceleratorLab.RfGainStep;
        for (int i = 0; i < 7; i++)
        {
            service.ApplyActiveAction(LabAction.Up);
        }

        bool ramping = true;
        for (int frame = 0; frame < session.MaxFrames && !session.IsFinished; frame++)
        {
            if (ramping && session.EnergyGeV >= session.TargetEnergyGeV)
            {
                ramping = false;
                service.ApplyActiveAction(LabAction.Secondary);
            }

            if (!ramping && session.EnergyGeV <= session.TargetEnergyGeV * (1.0 + (0.2 * session.EnergyToleranceRelative)))
            {
                double current = session.RfGainGeVPerSecond;
                if (current < holdRf - 1e-9)
                {
                    service.ApplyActiveAction(LabAction.Up);
                }
                else if (current > holdRf + 1e-9)
                {
                    service.ApplyActiveAction(LabAction.Down);
                }
            }

            if (session.BeamSpread > session.CollisionSpreadLimit * 0.75 && session.FocusStrength < 0.80)
            {
                service.ApplyActiveAction(LabAction.Right);
            }

            if (!ramping
                && session.EnergyErrorRelative <= session.EnergyToleranceRelative * 0.5
                && session.BeamSpread <= session.CollisionSpreadLimit * 0.7)
            {
                service.ApplyActiveAction(LabAction.Primary);
                break;
            }

            service.StepActiveFrame();
        }

        LabResult? result = service.LastResult;
        Assert.NotNull(result);
        Assert.Equal(LabOutcome.Success, result!.Outcome);
        Assert.Null(service.ActiveSession);
        return result;
    }
}