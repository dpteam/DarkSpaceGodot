using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Law;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Npc.Relations;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>
/// Интеграционные инварианты Phase 0 права и NPC: связка с фракциями только на чтение,
/// детерминизм полного сценария, инварианты «жара»/уровней, станционные правила, реакции и эффекты рас.
/// </summary>
public sealed class LawNpcInvariantsIntegrationTests
{
    [Fact]
    public void FactionAdapter_IsReadOnlyAndInfluencesWantedResponse()
    {
        FactionSystem factions = FactionSystem.Create(5150UL);
        string before = factions.ToJson();
        var wanted = new WantedSystem(5150UL, standings: new FactionSystemStandingSource(factions));

        wanted.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
            AuthorityFaction = FactionId.EmpireOfDawn,
            VictimFaction = FactionId.EmpireOfDawn,
        }, 0);
        wanted.ApplyStationIncident(StationIncidentKind.WeaponDischarged, new StationIncidentContext
        {
            Jurisdiction = LawJurisdictionKind.Frontier,
            AuthorityFaction = FactionId.EmpireOfDawn,
            Second = 4,
        });
        wanted.TryReset(WantedResetMethod.Bribe, new WantedResetContext
        {
            Credits = 9000,
            Faction = FactionId.EmpireOfDawn,
            Second = 5,
        });
        wanted.TryReset(WantedResetMethod.Amnesty, new WantedResetContext
        {
            Faction = FactionId.EmpireOfDawn,
            Second = 6,
        });
        wanted.AdvanceTo(100);
        _ = wanted.CaptureSnapshot();

        // Модуль права читает фракции, но никогда не меняет их состояние.
        Assert.Equal(before, factions.ToJson());
        Assert.Equal(50, factions.GetReputation(FactionId.EmpireOfDawn)); // стартовая репутация каталога
        Assert.Equal(0, factions.GetReputation(FactionId.OrderOfKeepers));

        // Высокая репутация у фракции-законодателя: выше чувствительность розыска (жар),
        // но ниже штраф и выше шанс взятки; состояние фракций снова не меняется.
        FactionSystem lowRep = FactionSystem.Create(5150UL);
        FactionSystem highRep = FactionSystem.Create(5150UL);
        highRep.ApplyReputation(FactionId.EmpireOfDawn, 750); // 50 + 750 = 800
        Assert.Equal(800, highRep.GetReputation(FactionId.EmpireOfDawn));
        string highBefore = highRep.ToJson();

        var lowWanted = new WantedSystem(1UL, standings: new FactionSystemStandingSource(lowRep));
        var highWanted = new WantedSystem(1UL, standings: new FactionSystemStandingSource(highRep));
        var crime = new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
            AuthorityFaction = FactionId.EmpireOfDawn,
            VictimFaction = FactionId.EmpireOfDawn,
        };
        lowWanted.ReportIncident(crime, 0);
        highWanted.ReportIncident(crime, 0);

        Assert.Equal(3, lowWanted.Level);
        Assert.Equal(3, highWanted.Level);
        Assert.Equal(99374L, lowWanted.HeatMilli); // 60000 × 0.8 × 2.06 × 1.005
        Assert.Equal(106790L, highWanted.HeatMilli); // 60000 × 0.8 × 2.06 × 1.08
        Assert.True(highWanted.HeatMilli > lowWanted.HeatMilli);
        Assert.Equal(2223, lowWanted.FineDueCredits); // 2250 × (1000 − 50/4)/1000
        Assert.Equal(1800, highWanted.FineDueCredits); // 2250 × (1000 − 800/4)/1000
        Assert.True(highWanted.FineDueCredits < lowWanted.FineDueCredits);

        var bribeContext = new WantedResetContext { Credits = 10000, Faction = FactionId.EmpireOfDawn };
        Assert.Equal(526, lowWanted.GetResetChance(WantedResetMethod.Bribe, bribeContext)); // 880 − 360 + 50/8
        Assert.Equal(620, highWanted.GetResetChance(WantedResetMethod.Bribe, bribeContext)); // 880 − 360 + 800/8
        Assert.True(highWanted.GetResetChance(WantedResetMethod.Bribe, bribeContext)
            > lowWanted.GetResetChance(WantedResetMethod.Bribe, bribeContext));
        Assert.Equal(4411L, lowWanted.GetResetCost(WantedResetMethod.Bribe, bribeContext)); // 600 + 2700 + 2223/2
        Assert.Equal(4200L, highWanted.GetResetCost(WantedResetMethod.Bribe, bribeContext)); // 600 + 2700 + 1800/2
        Assert.True(highWanted.GetResetCost(WantedResetMethod.Bribe, bribeContext)
            < lowWanted.GetResetCost(WantedResetMethod.Bribe, bribeContext));

        // Провал/успех попытки и амнистия не трогают фракционную систему.
        highWanted.TryReset(WantedResetMethod.Bribe, bribeContext);
        highWanted.TryReset(WantedResetMethod.Amnesty, new WantedResetContext { Faction = FactionId.EmpireOfDawn });
        Assert.Equal(highBefore, highRep.ToJson());
        Assert.Equal(800, highRep.GetReputation(FactionId.EmpireOfDawn));
        Assert.Equal(
            WantedResetStatus.Rejected,
            lowWanted.TryReset(WantedResetMethod.Amnesty, new WantedResetContext { Faction = FactionId.EmpireOfDawn }).Status);
    }

    [Fact]
    public void FullWorkflow_IsDeterministicAndSerializable()
    {
        string first = RunFullScenario();
        string second = RunFullScenario();
        Assert.Equal(first, second);
        Assert.Contains("\"schemaVersion\": 1", first, StringComparison.Ordinal);
        Assert.Contains("\"profiles\"", first, StringComparison.Ordinal);
        Assert.Contains("\"relations\"", first, StringComparison.Ordinal);
        Assert.True(first.Length > 2000);
    }

    [Fact]
    public void WantedInvariants_HoldAcrossLongScriptedTimeline()
    {
        var wanted = new WantedSystem(9001UL);
        WantedConfig config = wanted.Config;
        long second = 0;
        long heatBeforeAdvance = 0;

        for (int i = 0; i < 120; i++)
        {
            second += 7;
            switch (i % 4)
            {
                case 0:
                    var reason = (WantedReason)(i % Enum.GetValues<WantedReason>().Length);
                    var jurisdiction = (LawJurisdictionKind)(i % Enum.GetValues<LawJurisdictionKind>().Length);
                    wanted.ReportIncident(new WantedIncident
                    {
                        Reason = reason,
                        Jurisdiction = jurisdiction,
                        Area = (LawAreaKind)(i % Enum.GetValues<LawAreaKind>().Length),
                        AuthorityFaction = i % 2 == 0 ? FactionId.EmpireOfDawn : null,
                        VictimFaction = i % 3 == 0 ? FactionId.VoidSyndicate : null,
                        GalaxyIndex = i,
                        SystemIndex = i * 3,
                        LocationLabel = "Точка-" + i,
                        Witnesses = i % 4,
                        Cameras = i % 3,
                        ShipScannerConfirmed = i % 2 == 0,
                        FactionReport = i % 5 == 0,
                    }, second);
                    break;
                case 1:
                    wanted.ApplyStationIncident(
                        (StationIncidentKind)(i % Enum.GetValues<StationIncidentKind>().Length),
                        new StationIncidentContext
                        {
                            Jurisdiction = (LawJurisdictionKind)(i % Enum.GetValues<LawJurisdictionKind>().Length),
                            AuthorityFaction = i % 2 == 0 ? FactionId.EmpireOfDawn : null,
                            LocationLabel = "Станция-" + i,
                            Second = second,
                        });
                    break;
                case 2:
                    heatBeforeAdvance = wanted.HeatMilli;
                    WantedAdvanceResult advance = wanted.AdvanceTo(second + 11);
                    second = advance.CurrentSecond;
                    Assert.True(wanted.HeatMilli <= heatBeforeAdvance);
                    Assert.Equal(advance.Level, wanted.Level);
                    break;
                default:
                    wanted.TryReset(
                        (WantedResetMethod)(i % Enum.GetValues<WantedResetMethod>().Length),
                        new WantedResetContext
                        {
                            Second = second,
                            Credits = 8000,
                            InHideout = true,
                            TargetJurisdiction = LawJurisdictionKind.PirateHaven,
                            Faction = FactionId.EmpireOfDawn,
                        });
                    break;
            }

            Assert.InRange(wanted.Level, 0, config.MaxLevel);
            Assert.InRange(wanted.HeatMilli, 0L, WantedConfig.MaxHeatMilli);
            Assert.InRange(wanted.EvidenceCount, 0, config.MaxEvidenceRecords);
            Assert.InRange(wanted.FineDueCredits, 0, 2000000);
            Assert.InRange(wanted.PrisonRecords, 0, 1000);

            long sum = 0L;
            foreach (WantedEvidence evidence in wanted.Evidence)
            {
                Assert.InRange(evidence.RemainingMilli, 0, evidence.BaseSeverityMilli);
                Assert.True(evidence.ExpiresSecond > evidence.CreatedSecond);
                Assert.True(Enum.IsDefined(evidence.Reason));
                sum += evidence.RemainingMilli;
            }

            Assert.Equal(sum, wanted.HeatMilli);
            Assert.Equal(wanted.Level, LawCatalog.LevelForHeat(wanted.HeatMilli, config.MaxLevel, config.LevelThresholdsMilli));

            if (i % 17 == 0)
            {
                string json = wanted.ToJson();
                WantedSystem restored = WantedSystem.ReadJson(json);
                Assert.Equal(json, restored.ToJson());
                Assert.Equal(wanted.Level, restored.Level);
                Assert.Equal(wanted.HeatMilli, restored.HeatMilli);
            }
        }

        // Достаточно долгое время очищает розыск полностью.
        wanted.AdvanceTo(second + 100000);
        Assert.Equal(0, wanted.Level);
        Assert.Equal(0L, wanted.HeatMilli);
        Assert.Equal(0, wanted.EvidenceCount);
        Assert.NotEqual(PrisonStatus.Detained, wanted.PrisonStatus);
        Assert.Equal(0, wanted.FineDueCredits);
        Assert.True(wanted.GetResponsePlan().DockAccess);
    }

    [Fact]
    public void StationIncidents_NpcHitRaisesWantedUnlessSuppressedByJurisdiction()
    {
        foreach (LawJurisdictionKind jurisdiction in Enum.GetValues<LawJurisdictionKind>())
        {
            var system = new WantedSystem(1000UL + (uint)jurisdiction, startSecond: 10);
            long heatBefore = system.HeatMilli;
            StationIncidentResult result = system.ApplyStationIncident(
                StationIncidentKind.NpcHit,
                new StationIncidentContext
                {
                    Jurisdiction = jurisdiction,
                    AuthorityFaction = FactionId.EmpireOfDawn,
                    VictimFaction = FactionId.EmpireOfDawn,
                    LocationLabel = "Площадь",
                    Second = 10,
                });

            if (jurisdiction == LawJurisdictionKind.Lawless)
            {
                Assert.Equal(WantedIncidentStatus.Suppressed, result.Incident.Status);
                Assert.Equal(heatBefore, system.HeatMilli);
                Assert.Equal(0, result.FineCredits);
                Assert.Equal(0, result.GuardSpawnCount);
                Assert.False(result.Panic);
            }
            else
            {
                Assert.NotEqual(WantedIncidentStatus.Suppressed, result.Incident.Status);
                Assert.True(system.HeatMilli > heatBefore);
                Assert.True(result.Incident.HeatDeltaMilli > 0);
                // Паника зависит от строгости юрисдикции: в пиратской гавани (500‰) её нет.
                Assert.Equal(jurisdiction != LawJurisdictionKind.PirateHaven, result.Panic);
                Assert.True(result.GuardSpawnCount >= 3);
                Assert.True(result.FineCredits > 0);
                Assert.True(result.Incident.NewLevel >= result.Incident.PreviousLevel);
                Assert.NotEmpty(system.Evidence);
                Assert.Equal(WantedReason.NpcAssault, system.Evidence[0].Reason);
                Assert.Equal(
                    jurisdiction == LawJurisdictionKind.PirateHaven ? WantedIncidentStatus.Mitigated : WantedIncidentStatus.Recorded,
                    result.Incident.Status);
            }

            // Станционные инциденты не создают заключение и не ломают план реакции.
            WantedResponsePlan plan = system.GetResponsePlan();
            Assert.Equal(system.Level, plan.Level);
            Assert.InRange(plan.PatrolDensityPermille, 0, 1000);
            Assert.InRange(plan.FineDueCredits, 0, plan.Level == 0 ? 0 : 25000);
            Assert.InRange(plan.ChaseShipCount, 0, 8);
        }
    }

    [Fact]
    public void NpcDialogue_IsConsistentWithWantedReputationAndSerialization()
    {
        foreach (FactionId faction in Enum.GetValues<FactionId>())
        {
            foreach (NpcArchetype archetype in Enum.GetValues<NpcArchetype>())
            {
                NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
                {
                    WorldSeed = 606UL,
                    Faction = faction,
                    NpcSeed = (ulong)((int)faction * 100 + (int)archetype + 1),
                    Archetype = archetype,
                    RaceIndex = (int)faction,
                });

                // Розыск 5 уровня: только страх или вражда.
                IReadOnlyList<NpcDialogueLine> wantedLines = NpcDialogueSelector.Select(
                    profile,
                    new NpcDialogueContext
                    {
                        PlayerName = "Иван",
                        PlayerWantedLevel = 5,
                        Event = NpcEventKind.PlayerWanted,
                        MaxLines = 4,
                    });
                Assert.InRange(wantedLines.Count, 2, 4);
                NpcReaction wantedReaction = NpcReactionRules.Resolve(profile, new NpcSituation
                {
                    PlayerWantedLevel = 5,
                    Event = NpcEventKind.PlayerWanted,
                });
                Assert.True(wantedReaction.Kind is NpcReactionKind.Fearful or NpcReactionKind.Hostile);
                Assert.All(wantedLines, line =>
                {
                    Assert.False(string.IsNullOrWhiteSpace(line.Text));
                    Assert.DoesNotContain("{", line.Text, StringComparison.Ordinal);
                    Assert.DoesNotContain("{player}", line.Text, StringComparison.Ordinal);
                });

                // Помощь игрока всегда даёт тёплую реакцию, даже у ксенофоба.
                IReadOnlyList<NpcDialogueLine> helped = NpcDialogueSelector.Select(
                    profile,
                    new NpcDialogueContext
                    {
                        PlayerName = "Мария",
                        Event = NpcEventKind.PlayerHelped,
                        MaxLines = 3,
                    });
                Assert.Equal(3, helped.Count);
                Assert.Equal(NpcDialogueTone.Warm, helped[1].Tone);

                // Детерминизм и сохранение после JSON round-trip.
                IReadOnlyList<NpcDialogueLine> again = NpcDialogueSelector.Select(
                    profile,
                    new NpcDialogueContext
                    {
                        PlayerName = "Мария",
                        Event = NpcEventKind.PlayerHelped,
                        MaxLines = 3,
                    });
                Assert.Equal(helped.Select(l => l.Text), again.Select(l => l.Text));

                NpcProfile restored = NpcProfileCodec.FromJson(NpcProfileCodec.ToJson(profile));
                IReadOnlyList<NpcDialogueLine> restoredLines = NpcDialogueSelector.Select(
                    restored,
                    new NpcDialogueContext
                    {
                        PlayerName = "Мария",
                        Event = NpcEventKind.PlayerHelped,
                        MaxLines = 3,
                    });
                Assert.Equal(helped.Select(l => l.Text), restoredLines.Select(l => l.Text));
            }
        }
    }

    [Fact]
    public void RaceStanding_EffectsAreMonotonicClampedAndSurviveRoundTrip()
    {
        var system = new RaceRelationsSystem(1234UL);
        system.EnsureRace(0, "Люди", FactionId.EmpireOfDawn);
        system.SetStanding(0, 0, 0, 0, 0);
        RaceStandingEffects baseline = system.GetEffects(0);

        system.ApplyStanding(0, respect: 400, trust: 250);
        RaceStandingEffects respected = system.GetEffects(0);
        Assert.True(respected.PricePermille <= baseline.PricePermille);
        Assert.True(respected.MissionRewardPermille >= baseline.MissionRewardPermille);
        Assert.True(respected.WantedSensitivityPermille <= baseline.WantedSensitivityPermille);
        Assert.Equal(NpcDialogueTone.Warm, respected.DialogueTone);

        system.ApplyStanding(0, fear: 800);
        RaceStandingEffects feared = system.GetEffects(0);
        Assert.True(feared.WantedSensitivityPermille >= respected.WantedSensitivityPermille);
        Assert.True(feared.MissionRewardPermille <= respected.MissionRewardPermille);
        Assert.Equal(NpcDialogueTone.Fearful, feared.DialogueTone);

        system.ApplyStanding(0, 999999, 999999, 999999, 999999);
        RaceStanding standing = system.GetStanding(0);
        Assert.InRange(standing.Respect, -1000, 1000);
        Assert.InRange(standing.Authority, -1000, 1000);
        Assert.InRange(standing.Fear, 0, 1000);
        Assert.InRange(standing.Trust, -1000, 1000);
        RaceStandingEffects extreme = system.GetEffects(0);
        Assert.InRange(extreme.PricePermille, 700, 1600);
        Assert.InRange(extreme.MissionRewardPermille, 500, 1800);
        Assert.InRange(extreme.WantedSensitivityPermille, 400, 1600);
        Assert.Equal("Легенда", extreme.Title);

        string json = system.ToJson();
        RaceRelationsSystem restored = RaceRelationsSystem.ReadJson(json);
        Assert.Equal(json, restored.ToJson());
        RaceStandingEffects restoredEffects = restored.GetEffects(0);
        Assert.Equal(extreme.Title, restoredEffects.Title);
        Assert.Equal(extreme.PricePermille, restoredEffects.PricePermille);
        Assert.Equal(extreme.MissionRewardPermille, restoredEffects.MissionRewardPermille);
        Assert.Equal(extreme.WantedSensitivityPermille, restoredEffects.WantedSensitivityPermille);
        Assert.Equal(extreme.DialogueTone, restoredEffects.DialogueTone);
        Assert.Equal(extreme.MissionAccess, restoredEffects.MissionAccess);
        Assert.Equal(extreme.DockingAccess, restoredEffects.DockingAccess);
        Assert.Equal(extreme.TradeAccess, restoredEffects.TradeAccess);
    }

    [Fact]
    public void LawAndNpcSources_AreAutonomousFromEngineAndForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string lawDirectory = Path.Combine(root!, "src", "Core", "Law");
        string npcDirectory = Path.Combine(root!, "src", "Core", "Npc");
        Assert.True(Directory.Exists(lawDirectory));
        Assert.True(Directory.Exists(npcDirectory));

        string[] files = Directory.GetFiles(lawDirectory, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(npcDirectory, "*.cs", SearchOption.AllDirectories))
            .ToArray();
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "using Godot",
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string RunFullScenario()
    {
        var wanted = new WantedSystem(2024UL, standings: NeutralFactionStandingSource.Instance);
        wanted.ApplyStationIncident(StationIncidentKind.WeaponDischarged, new StationIncidentContext
        {
            Jurisdiction = LawJurisdictionKind.Frontier,
            LocationLabel = "Буфет",
            Second = 0,
        });
        wanted.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
            LocationLabel = "Жилой ярус",
        }, 10);
        wanted.AdvanceTo(40);
        wanted.TryReset(WantedResetMethod.Bribe, new WantedResetContext
        {
            Credits = 9000,
            Second = 40,
            Faction = FactionId.EmpireOfDawn,
        });
        wanted.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.Contraband,
            Jurisdiction = LawJurisdictionKind.Corporate,
            Area = LawAreaKind.SystemSpace,
            ShipScannerConfirmed = true,
            FactionReport = true,
            LocationLabel = "Досмотр",
        }, 50);
        wanted.AdvanceTo(80);
        int sentence = wanted.Arrest(80);
        wanted.AdvanceTo(100);

        List<NpcProfile> profiles = NpcProfileGenerator.GenerateBatch(new NpcGenerationRequest
        {
            WorldSeed = 2024UL,
            Faction = FactionId.GreatArchitectCult,
            NpcSeed = 9UL,
            RaceIndex = 1,
        }, 6);
        var profileState = new NpcProfileSaveState();
        profileState.Profiles.AddRange(profiles);
        profileState.Normalize();

        var relations = new RaceRelationsSystem(2024UL);
        relations.EnsureRace(0, "Люди", FactionId.EmpireOfDawn);
        relations.EnsureRace(1, "Аркани", FactionId.OrderOfKeepers);
        relations.SetRelation(0, 1, 450, 120);
        relations.ApplyStanding(0, 250, 100, 0, 200);
        relations.ApplyStanding(1, -200, 0, 300, -150);

        var dialogues = new StringBuilder();
        foreach (NpcProfile profile in profiles)
        {
            IReadOnlyList<NpcDialogueLine> lines = NpcDialogueSelector.Select(profile, new NpcDialogueContext
            {
                PlayerName = "Иван",
                PlayerStanding = 100,
                Event = NpcEventKind.FirstMeeting,
                MaxLines = 4,
            });
            dialogues.Append(profile.Name).Append(':').Append(string.Join("/", lines.Select(l => l.Text))).Append(';');
        }

        return wanted.ToJson()
            + "\n---\n" + NpcProfileSaveState.ToJson(profileState)
            + "\n---\n" + relations.ToJson()
            + "\n---\n" + sentence
            + "\n---\n" + dialogues;
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        for (int i = 0; i < 12 && directory is not null; i++)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
