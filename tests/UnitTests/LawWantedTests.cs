using System;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Law;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты ядра розыска: уровни, причины, доказательства, затухание, патрули и станционные инциденты.</summary>
public sealed class LawWantedTests
{
    [Fact]
    public void Catalog_HasAllLevelsReasonsJurisdictionsAndStationRules()
    {
        Assert.Equal(Enum.GetValues<WantedReason>().Length, LawCatalog.ReasonProfiles.Count);
        Assert.Equal(Enum.GetValues<LawJurisdictionKind>().Length, LawCatalog.JurisdictionPolicies.Count);
        Assert.Equal(Enum.GetValues<StationIncidentKind>().Length, LawCatalog.StationIncidentRules.Count);
        Assert.Equal(7, LawCatalog.LevelRules.Count);

        foreach (WantedReason reason in Enum.GetValues<WantedReason>())
        {
            WantedReasonProfile profile = LawCatalog.GetReasonProfile(reason);
            Assert.Equal(reason, profile.Reason);
            Assert.True(profile.BaseSeverityMilli >= 1000);
            Assert.True(profile.BaseFineCredits > 0);
            Assert.True(profile.EvidenceLifetimeSeconds >= 60);
            Assert.False(string.IsNullOrWhiteSpace(profile.Title));
            Assert.False(string.IsNullOrWhiteSpace(profile.Description));
        }

        foreach (LawJurisdictionKind kind in Enum.GetValues<LawJurisdictionKind>())
        {
            LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(kind);
            Assert.Equal(kind, policy.Kind);
            Assert.InRange(policy.SeverityPermille, 100, 3000);
            Assert.InRange(policy.DecayPermille, 100, 3000);
            Assert.InRange(policy.FinePermille, 100, 3000);
            Assert.InRange(policy.ScanPermille, 100, 3000);
        }

        foreach (StationIncidentKind kind in Enum.GetValues<StationIncidentKind>())
        {
            StationIncidentRule rule = LawCatalog.GetStationRule(kind);
            Assert.Equal(kind, rule.Kind);
            Assert.True(rule.GuardSpawnCount >= 0);
            Assert.True(rule.FineCredits >= 0);
            Assert.False(string.IsNullOrWhiteSpace(rule.Description));
        }

        Assert.Equal(0, LawCatalog.LevelForHeat(0, 5));
        Assert.Equal(0, LawCatalog.LevelForHeat(7999, 5));
        Assert.Equal(1, LawCatalog.LevelForHeat(8000, 5));
        Assert.Equal(1, LawCatalog.LevelForHeat(24999, 5));
        Assert.Equal(2, LawCatalog.LevelForHeat(25000, 5));
        Assert.Equal(3, LawCatalog.LevelForHeat(60000, 5));
        Assert.Equal(4, LawCatalog.LevelForHeat(140000, 5));
        Assert.Equal(5, LawCatalog.LevelForHeat(300000, 5));
        Assert.Equal(5, LawCatalog.LevelForHeat(600000, 5));
        Assert.Equal(6, LawCatalog.LevelForHeat(600000, 6));
        Assert.Equal(0, LawCatalog.LevelForHeat(-500, 5));
        Assert.Equal("Преследуемый", LawCatalog.GetLevelTitle(3));
        Assert.Equal(25000, LawCatalog.HeatToNextLevel(1, 5));
        Assert.Equal(0, LawCatalog.HeatToNextLevel(5, 5));
    }

    [Fact]
    public void ReportIncident_ComputesSeverityFineAndLevel()
    {
        var system = new WantedSystem(42UL, startSecond: 100);
        Assert.Equal(0, system.Level);
        Assert.Equal(100L, system.CurrentSecond);

        var incident = new WantedIncident
        {
            Reason = WantedReason.UnauthorizedFire,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Area = LawAreaKind.StationInterior,
            GalaxyIndex = 1,
            SystemIndex = 2,
            LocationLabel = "  Док-3  ",
            Witnesses = 3,
            Cameras = 2,
        };

        // 8000 (база) × 0.8 (Фронтир) × 1660 (свидетели/камеры: 1000 + 3×140 + 2×120) = 10624.
        Assert.Equal(10624, system.GetIncidentSeverityMilli(incident));

        WantedIncidentResult result = system.ReportIncident(incident);
        Assert.Equal(WantedIncidentStatus.Recorded, result.Status);
        Assert.Equal(0, result.PreviousLevel);
        Assert.Equal(1, result.NewLevel);
        Assert.Equal(10624, result.HeatDeltaMilli);
        Assert.Equal(10624L, result.HeatMilli);
        Assert.Equal(225, result.FineDeltaCredits); // 250 × 0.9 (Фронтир)
        Assert.Equal(1, system.Level);
        Assert.Equal(1, system.IncidentCount);
        Assert.Equal(10624L, system.HeatMilli);
        Assert.Equal(225, system.FineDueCredits);
        WantedEvidence evidence = result.Evidence!;
        Assert.Equal(WantedEvidenceKind.Camera, evidence.Kind);
        Assert.NotEqual(WitnessKind.None, evidence.Witness);
        Assert.Equal("Док-3", evidence.LocationLabel);
        Assert.Equal(3, evidence.WitnessCount);
        Assert.Equal(2, evidence.CameraCount);
        Assert.Equal(100L, evidence.CreatedSecond);
        Assert.Equal(1900L, evidence.ExpiresSecond); // 100 + 1800
        Assert.Equal(evidence.BaseSeverityMilli, evidence.RemainingMilli);

        // Столичный мир строже: 8000 × 1.25 × 1.66 = 16600.
        var core = new WantedSystem(42UL);
        int coreSeverity = core.GetIncidentSeverityMilli(new WantedIncident
        {
            Reason = WantedReason.UnauthorizedFire,
            Jurisdiction = LawJurisdictionKind.CoreWorld,
            Witnesses = 3,
            Cameras = 2,
        });
        Assert.Equal(16600, coreSeverity);
        Assert.True(coreSeverity > system.GetIncidentSeverityMilli(incident));
    }

    [Fact]
    public void ReportIncident_JurisdictionSuppressionAndMitigation()
    {
        var system = new WantedSystem(7UL);

        // Беззаконие: контрабанда в пустоте без свидетелей/камер/рапорта подавляется.
        WantedIncidentResult suppressed = system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.Contraband,
            Jurisdiction = LawJurisdictionKind.Lawless,
            Area = LawAreaKind.SystemSpace,
            ShipScannerConfirmed = false,
        });
        Assert.Equal(WantedIncidentStatus.Suppressed, suppressed.Status);
        Assert.Null(suppressed.Evidence);
        Assert.Equal(0L, suppressed.HeatMilli);
        Assert.Equal(0, system.Level);
        Assert.Equal(1, system.SuppressedIncidentCount);
        Assert.Equal(0, system.IncidentCount);

        // Тот же инцидент с камерой записывается, но со смягчением (400‰ в беззаконии).
        WantedIncidentResult mitigated = system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.Contraband,
            Jurisdiction = LawJurisdictionKind.Lawless,
            Area = LawAreaKind.SystemSpace,
            Cameras = 1,
        });
        Assert.Equal(WantedIncidentStatus.Mitigated, mitigated.Status);
        Assert.NotNull(mitigated.Evidence);
        Assert.True(mitigated.HeatDeltaMilli > 0);
        // 12000 × 0.4 × 1.12 = 5376.
        Assert.Equal(5376, mitigated.HeatDeltaMilli);
        Assert.Equal(1, system.MitigatedIncidentCount);

        // Требование свидетелей/камер: станционное правонарушение без доказательств подавляется.
        var strict = new WantedSystem(8UL);
        WantedIncidentResult ignored = strict.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.UnauthorizedFire,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Area = LawAreaKind.StationInterior,
        });
        Assert.Equal(WantedIncidentStatus.Suppressed, ignored.Status);

        // Пиратская гавань игнорирует «безжертвенные» не-станционные дела.
        var haven = new WantedSystem(9UL);
        WantedIncidentResult pirate = haven.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.Smuggling,
            Jurisdiction = LawJurisdictionKind.PirateHaven,
            Area = LawAreaKind.SystemSpace,
        });
        Assert.Equal(WantedIncidentStatus.Suppressed, pirate.Status);
    }

    [Fact]
    public void StationIncidents_FirePanicFineGuardsAndNpcHit()
    {
        var system = new WantedSystem(123UL);

        StationIncidentResult fire = system.ApplyStationIncident(
            StationIncidentKind.WeaponDischarged,
            new StationIncidentContext
            {
                Jurisdiction = LawJurisdictionKind.Frontier,
                LocationLabel = "Буфет",
                Second = 0,
            });
        Assert.True(fire.Panic);
        Assert.Equal(2, fire.GuardSpawnCount);
        Assert.Equal(225, fire.FineCredits);
        Assert.Equal(WantedIncidentStatus.Recorded, fire.Incident.Status);
        Assert.Equal(1, fire.Incident.NewLevel);
        Assert.Equal(10624, fire.Incident.HeatDeltaMilli);
        Assert.Equal(450, system.FineDueCredits); // 225 штраф статьи + 225 штраф на месте
        Assert.Equal(1, system.Level);

        StationIncidentResult hit = system.ApplyStationIncident(
            StationIncidentKind.NpcHit,
            new StationIncidentContext
            {
                Jurisdiction = LawJurisdictionKind.Frontier,
                Second = 0,
            });
        Assert.True(hit.Panic);
        Assert.Equal(3, hit.GuardSpawnCount);
        Assert.Equal(540, hit.FineCredits);
        Assert.Equal(1, hit.Incident.PreviousLevel);
        Assert.Equal(2, hit.Incident.NewLevel);
        Assert.Equal(21600, hit.Incident.HeatDeltaMilli); // 15000 × 0.8 × 1.8
        Assert.Equal(2, system.Level);

        StationIncidentResult killed = system.ApplyStationIncident(
            StationIncidentKind.NpcKilled,
            new StationIncidentContext
            {
                Jurisdiction = LawJurisdictionKind.Frontier,
                Second = 0,
            });
        Assert.True(killed.Panic);
        Assert.Equal(5, killed.GuardSpawnCount);
        Assert.Equal(2250, killed.FineCredits);
        Assert.Equal(98880, killed.Incident.HeatDeltaMilli); // 60000 × 0.8 × 2.06
        Assert.Equal(3, killed.Incident.NewLevel);
        Assert.Equal(6030, system.FineDueCredits);
        Assert.Equal(4000, system.GetResponsePlan().FineDueCredits);
        Assert.Equal(3, system.Level);

        // Беззаконие: паники нет, свидетели и камеры обнуляются, инцидент подавляется.
        var lawless = new WantedSystem(124UL);
        StationIncidentResult quiet = lawless.ApplyStationIncident(
            StationIncidentKind.WeaponDischarged,
            new StationIncidentContext { Jurisdiction = LawJurisdictionKind.Lawless });
        Assert.False(quiet.Panic);
        Assert.Equal(0, quiet.GuardSpawnCount);
        Assert.Equal(0, quiet.FineCredits);
        Assert.Equal(WantedIncidentStatus.Suppressed, quiet.Incident.Status);
        Assert.Equal(0, lawless.Level);

        // Пиратская гавань: запись со смягчением, но без паники.
        var haven = new WantedSystem(125UL);
        StationIncidentResult calm = haven.ApplyStationIncident(
            StationIncidentKind.WeaponDischarged,
            new StationIncidentContext { Jurisdiction = LawJurisdictionKind.PirateHaven });
        Assert.False(calm.Panic);
        Assert.Equal(2, calm.GuardSpawnCount);
        Assert.Equal(150, calm.FineCredits); // 250 × 0.6
        Assert.Equal(WantedIncidentStatus.Mitigated, calm.Incident.Status);
        Assert.Equal(6640, calm.Incident.HeatDeltaMilli); // 8000 × 0.5 × 1.66
        Assert.Equal(0, haven.Level);
    }

    [Fact]
    public void Advance_DecaysOldestFirstExpiresEvidenceAndDropsLevel()
    {
        var system = new WantedSystem(55UL);
        // Фронтир по умолчанию, скрытность выключена: затухание 120 × 1.1 = 132/с.
        WantedIncidentResult first = system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.UnauthorizedFire,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 2,
        });
        Assert.Equal(8192, first.HeatDeltaMilli); // 8000 × 0.8 × 1.28
        Assert.Equal(1, system.Level);

        WantedAdvanceResult step = system.AdvanceTo(10);
        Assert.Equal(1320L, step.DecayedMilli);
        Assert.Equal(0, step.ExpiredEvidence);
        Assert.Equal(0, step.Level);
        Assert.True(step.LevelChanged);
        Assert.Equal(6872L, system.HeatMilli);

        WantedIncidentResult second = system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcAssault,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Cameras = 1,
        }, 10);
        Assert.Equal(13440, second.HeatDeltaMilli); // 15000 × 0.8 × 1.12
        Assert.Equal(1, system.Level);
        Assert.Equal(20312L, system.HeatMilli);

        WantedIncidentResult third = system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcAssault,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 1,
        }, 20);
        Assert.Equal(13680, third.HeatDeltaMilli); // 15000 × 0.8 × 1.14
        Assert.Equal(2, third.NewLevel);
        Assert.Equal(32672L, system.HeatMilli); // (6872 − 1320) + 13440 + 13680

        WantedAdvanceResult longStep = system.AdvanceTo(500);
        Assert.Equal(32672L, longStep.DecayedMilli);
        Assert.Equal(3, longStep.ExpiredEvidence);
        Assert.Equal(0, longStep.Level);
        Assert.Equal(0L, system.HeatMilli);
        Assert.Equal(0, system.EvidenceCount);
        Assert.Equal(0, system.FineDueCredits);

        // Назад время не идёт; отрицательная секунда — ошибка; дробный Tick без движения — no-op.
        WantedAdvanceResult backwards = system.AdvanceTo(100);
        Assert.Equal(500L, backwards.CurrentSecond);
        Assert.Equal(0L, backwards.DecayedMilli);
        Assert.Throws<ArgumentOutOfRangeException>(() => system.AdvanceTo(-1));
        Assert.Equal(500L, system.Tick(0).CurrentSecond);
        Assert.Equal(500L, system.Advance(double.NaN).CurrentSecond);
        Assert.Equal(500L, system.Tick(-50).CurrentSecond);
    }

    [Fact]
    public void ResponsePlan_FlagsScanPursuitFineAndDocking()
    {
        var system = new WantedSystem(321UL);
        WantedIncidentResult murder = system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
        });
        Assert.Equal(98880, murder.HeatDeltaMilli); // 60000 × 0.8 × 2.06
        Assert.Equal(3, system.Level);

        WantedResponsePlan plan = system.GetResponsePlan();
        Assert.Equal(3, plan.Level);
        Assert.Equal("Преследуемый", plan.Title);
        Assert.True(plan.Flags.HasFlag(WantedResponseFlags.PatrolScan));
        Assert.True(plan.Flags.HasFlag(WantedResponseFlags.Hail));
        Assert.True(plan.Flags.HasFlag(WantedResponseFlags.Fine));
        Assert.True(plan.Flags.HasFlag(WantedResponseFlags.Pursuit));
        Assert.False(plan.Flags.HasFlag(WantedResponseFlags.Confiscation));
        Assert.False(plan.Flags.HasFlag(WantedResponseFlags.Arrest));
        Assert.False(plan.LethalForce);
        Assert.Equal(2, plan.ChaseShipCount);
        Assert.Equal(0, plan.ConfiscationSlots);
        Assert.Equal(300, plan.PrisonSeconds);
        Assert.False(plan.DockAccess);
        Assert.Equal(2250, plan.FineDueCredits);
        Assert.Equal(1800, plan.SearchWindowRemainingSeconds);
        Assert.Equal(171, plan.ScanIntervalSeconds); // 120 / 0.7
        Assert.False(plan.ScanDue);
        Assert.False(system.TryConsumeScan());

        // Через 30 секунд патруль готов сканировать; после скана таймер сдвигается на 171 с.
        system.AdvanceTo(30);
        plan = system.GetResponsePlan();
        Assert.Equal(3, plan.Level);
        Assert.True(plan.ScanDue);
        Assert.True(system.TryConsumeScan());
        Assert.Equal(201L, system.NextScanSecond);
        Assert.False(system.GetResponsePlan().ScanDue);

        // Спустя достаточно времени розыск исчезает, стыковка снова разрешена.
        system.AdvanceTo(2000);
        WantedResponsePlan clean = system.GetResponsePlan();
        Assert.Equal(0, clean.Level);
        Assert.Equal(WantedResponseFlags.None, clean.Flags);
        Assert.Equal(0, clean.FineDueCredits);
        Assert.True(clean.DockAccess);
        Assert.Equal(0, clean.ChaseShipCount);
        Assert.Equal(0, clean.SearchWindowRemainingSeconds);

        WantedSnapshot snapshot = system.CaptureSnapshot();
        Assert.Equal(0, snapshot.Level);
        Assert.Empty(snapshot.Evidence);
        Assert.Equal(system.TransponderId, snapshot.TransponderId);
        Assert.Equal(system.WorldSeed, snapshot.WorldSeed);
    }

    [Fact]
    public void ResponsePlan_HigherLevelsAddConfiscationArrestAndLethalForce()
    {
        var system = new WantedSystem(777UL);
        system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.GuardAssault,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 4,
            Cameras = 3,
            FactionReport = true,
            AuthorityFaction = FactionId.EmpireOfDawn,
            VictimFaction = FactionId.EmpireOfDawn,
        });
        // 45000 × 0.8 × (1000 + 560 + 360 + 300 = 2220) / 1000 = 79920 → уровень 3.
        Assert.Equal(3, system.Level);

        system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
        });
        // +98880 → 178800 → уровень 4.
        Assert.Equal(4, system.Level);
        WantedResponsePlan level4 = system.GetResponsePlan();
        Assert.True(level4.Flags.HasFlag(WantedResponseFlags.Confiscation));
        Assert.False(level4.Flags.HasFlag(WantedResponseFlags.Arrest));
        Assert.Equal(4, level4.ConfiscationSlots);
        Assert.Equal(4, level4.ChaseShipCount);
        Assert.Equal(600, level4.PrisonSeconds);

        // Убийства с рапортом фракции (60000 × 0.8 × 2.36 = 113280 каждое) доводят до уровня 5.
        system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
            FactionReport = true,
        });
        Assert.Equal(4, system.Level); // 178800 + 113280 = 292080, ещё не 300000
        system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
            FactionReport = true,
        });
        Assert.Equal(5, system.Level); // 405360
        WantedResponsePlan level5 = system.GetResponsePlan();
        Assert.True(level5.Flags.HasFlag(WantedResponseFlags.Arrest));
        Assert.False(level5.LethalForce);
        Assert.Equal(8, level5.ConfiscationSlots);
        Assert.Equal(900, level5.PrisonSeconds);
        Assert.False(level5.DockAccess);

        // Уровень 6 включается только расширенной конфигурацией (0…5+).
        var extended = new WantedConfig { MaxLevel = 6 };
        var maxed = new WantedSystem(777UL, extended);
        // 60000 × 0.8 × 2.36 = 113280 → уровень 3.
        maxed.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
            FactionReport = true,
        });
        Assert.Equal(3, maxed.Level);
        // Каждое пиратство с рапортом добавляет 50000 × 0.8 × 2.36 = 94400.
        for (int i = 0; i < 5; i++)
        {
            maxed.ReportIncident(new WantedIncident
            {
                Reason = WantedReason.Piracy,
                Jurisdiction = LawJurisdictionKind.Frontier,
                Witnesses = 6,
                Cameras = 3,
                FactionReport = true,
            });
        }

        Assert.Equal(5, maxed.Level); // 113280 + 5 × 94400 = 585280
        maxed.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.Piracy,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
            FactionReport = true,
        });
        // 113280 + 6 × 94400 = 679680 → уровень 6.
        Assert.Equal(6, maxed.Level);
        Assert.True(maxed.GetResponsePlan().LethalForce);
        Assert.Equal(8, maxed.GetResponsePlan().ChaseShipCount);
        Assert.Equal(16, maxed.GetResponsePlan().ConfiscationSlots);
        Assert.Equal(1800, maxed.GetResponsePlan().PrisonSeconds);
    }

    [Fact]
    public void ArrestPrisonAndEscape()
    {
        var system = new WantedSystem(909UL);
        system.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
        });
        Assert.Equal(3, system.Level);
        Assert.Equal(2250, system.FineDueCredits);
        Assert.Equal(PrisonStatus.Free, system.PrisonStatus);

        int sentence = system.Arrest();
        Assert.Equal(300, sentence);
        Assert.Equal(PrisonStatus.Detained, system.PrisonStatus);
        Assert.Equal(300L, system.DetainedUntilSecond);
        Assert.False(system.GetResponsePlan().DockAccess);
        Assert.False(system.TryConsumeScan());

        WantedAdvanceResult stillDetained = system.AdvanceTo(299);
        Assert.False(stillDetained.ReleasedFromPrison);
        Assert.Equal(PrisonStatus.Detained, system.PrisonStatus);

        WantedAdvanceResult released = system.AdvanceTo(300);
        Assert.True(released.ReleasedFromPrison);
        Assert.Equal(PrisonStatus.Released, system.PrisonStatus);
        Assert.Equal(0, system.Level);
        Assert.Equal(0L, system.HeatMilli);
        Assert.Equal(0, system.EvidenceCount);
        Assert.Equal(0, system.FineDueCredits);
        Assert.True(system.GetResponsePlan().DockAccess);
        Assert.Null(system.EscapePrison());

        // Побег из-под стражи: усиливает розыск и помечает статус «сбежал».
        var runner = new WantedSystem(910UL);
        runner.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
        });
        Assert.Equal(300, runner.Arrest());
        WantedIncidentResult? escape = runner.EscapePrison();
        Assert.NotNull(escape);
        Assert.Equal(WantedIncidentStatus.Recorded, escape!.Status);
        Assert.Equal(WantedReason.PrisonEscape, escape.Evidence!.Reason);
        Assert.Equal(99840, escape.HeatDeltaMilli); // 80000 × 0.8 × 1.56
        Assert.Equal(PrisonStatus.Escaped, runner.PrisonStatus);
        Assert.Equal(4, runner.Level); // 98880 + 99840 = 198720
        Assert.Null(runner.EscapePrison());

        // Без уровня/срока задерживать не за что.
        var clean = new WantedSystem(911UL);
        Assert.Equal(0, clean.Arrest());
        Assert.Equal(PrisonStatus.Free, clean.PrisonStatus);
    }
}
