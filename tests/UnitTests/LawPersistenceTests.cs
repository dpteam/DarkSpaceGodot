using System;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Law;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON round-trip, клампов, устойчивости к битым данным и запрещённых API модуля розыска.</summary>
public sealed class LawPersistenceTests
{
    [Fact]
    public void Save_JsonRoundTripPreservesStateAndBehavior()
    {
        WantedSystem system = CreateRichSystem();
        string json = system.ToJson();
        Assert.False(string.IsNullOrWhiteSpace(json));
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"evidence\"", json, StringComparison.Ordinal);

        WantedSystem restored = WantedSystem.ReadJson(json);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(system.Level, restored.Level);
        Assert.Equal(system.HeatMilli, restored.HeatMilli);
        Assert.Equal(system.EvidenceCount, restored.EvidenceCount);
        Assert.Equal(system.TransponderId, restored.TransponderId);
        Assert.Equal(system.FineDueCredits, restored.FineDueCredits);
        Assert.Equal(system.CurrentSecond, restored.CurrentSecond);
        Assert.Equal(system.NextScanSecond, restored.NextScanSecond);
        Assert.Equal(system.Jurisdiction, restored.Jurisdiction);
        Assert.Equal(system.PrisonStatus, restored.PrisonStatus);
        Assert.Equal(system.PrisonRecords, restored.PrisonRecords);
        Assert.Equal(system.LastCrimeSecond, restored.LastCrimeSecond);
        Assert.Equal(system.QuietSinceSecond, restored.QuietSinceSecond);
        Assert.Equal(system.IncidentCount, restored.IncidentCount);
        Assert.Equal(system.SuppressedIncidentCount, restored.SuppressedIncidentCount);
        Assert.Equal(system.MitigatedIncidentCount, restored.MitigatedIncidentCount);
        Assert.Equal(system.GetResponsePlan().Flags, restored.GetResponsePlan().Flags);
        Assert.Equal(system.GetResponsePlan().ScanDue, restored.GetResponsePlan().ScanDue);
        Assert.Equal(system.GetResponsePlan().FineDueCredits, restored.GetResponsePlan().FineDueCredits);
        Assert.Equal(system.CaptureSnapshot().Evidence.Count, restored.CaptureSnapshot().Evidence.Count);

        // После восстановления обе системы ведут себя одинаково.
        system.AdvanceTo(5000);
        restored.AdvanceTo(5000);
        Assert.Equal(system.ToJson(), restored.ToJson());

        // Расширенная конфигурация также переживает round-trip.
        var config = new WantedConfig { MaxLevel = 6, PrisonSecondsPerLevel = 450 };
        var custom = new WantedSystem(222UL, config);
        custom.ReportIncident(new WantedIncident
        {
            Reason = WantedReason.NpcMurder,
            Jurisdiction = LawJurisdictionKind.Frontier,
            Witnesses = 6,
            Cameras = 3,
        });
        string customJson = custom.ToJson();
        WantedSystem customRestored = WantedSystem.ReadJson(customJson, config);
        Assert.Equal(customJson, customRestored.ToJson());
        Assert.Equal(custom.Level, customRestored.Level);

        // Несовместимые версии контента/правил отвергаются.
        var wrongConfig = new WantedConfig { RulesetVersion = 2 };
        Assert.Throws<InvalidDataException>(() => WantedSystem.ReadJson(customJson, wrongConfig));
    }

    [Fact]
    public void Save_JsonIsCultureIndependent()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            string russian = RunCultureScenario(CultureInfo.GetCultureInfo("ru-RU"));
            string english = RunCultureScenario(CultureInfo.GetCultureInfo("en-US"));
            string invariant = RunCultureScenario(CultureInfo.InvariantCulture);
            Assert.Equal(russian, english);
            Assert.Equal(russian, invariant);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void Save_NormalizesBrokenValuesAndClamps()
    {
        WantedSystem system = CreateRichSystem();
        WantedSaveState save = system.CaptureSave();
        int originalEvidenceCount = save.Evidence.Count;
        Assert.True(originalEvidenceCount >= 2);

        save.CurrentSecond = -50;
        save.Jurisdiction = (LawJurisdictionKind)77;
        save.PrisonStatus = (PrisonStatus)99;
        save.FineDueCredits = -100;
        save.PrisonRecords = -5;
        save.Incidents = -3;
        save.NextScanSecond = long.MaxValue / 2;
        save.BribeCooldownUntilSecond = -999;
        save.PrisonStatus = (PrisonStatus)99;
        save.Evidence[0].BaseSeverityMilli = 5000;
        save.Evidence[0].RemainingMilli = int.MaxValue;
        save.Evidence[0].LocationLabel = new string('x', 200);
        save.Evidence[0].GalaxyIndex = -5;
        save.Evidence[0].Reason = (WantedReason)999;
        save.Evidence.Add(null!);
        save.Evidence.Add(new WantedEvidence
        {
            EvidenceId = 0,
            Reason = WantedReason.NpcMurder,
            BaseSeverityMilli = 5000,
            RemainingMilli = 5000,
            CreatedSecond = 10,
            ExpiresSecond = 20,
        });
        save.Evidence.Add(save.Evidence[0].Clone());
        save.Evidence.Add(new WantedEvidence
        {
            EvidenceId = 987654321UL,
            Reason = WantedReason.NpcAssault,
            BaseSeverityMilli = 15000,
            RemainingMilli = 15000,
            CreatedSecond = 50,
            ExpiresSecond = 50,
        });

        string json = WantedSaveState.ToJson(save);
        WantedSaveState normalized = WantedSaveState.FromJson(json);

        Assert.Equal(0L, normalized.CurrentSecond);
        Assert.Equal(LawJurisdictionKind.Frontier, normalized.Jurisdiction);
        Assert.Equal(PrisonStatus.Free, normalized.PrisonStatus);
        Assert.Equal(0L, normalized.DetainedUntilSecond);
        Assert.Equal(0, normalized.FineDueCredits);
        Assert.Equal(0, normalized.PrisonRecords);
        Assert.Equal(0, normalized.Incidents);
        Assert.Equal(0L, normalized.BribeCooldownUntilSecond);
        Assert.InRange(normalized.NextScanSecond, 0L, WantedConfig.MaxTimerSeconds);

        // Дубликат и нулевой id отброшены, истёкшая запись — тоже.
        Assert.Equal(originalEvidenceCount, normalized.Evidence.Count);
        foreach (WantedEvidence evidence in normalized.Evidence)
        {
            Assert.True(evidence.EvidenceId != 0UL);
            Assert.True(evidence.RemainingMilli <= evidence.BaseSeverityMilli);
            Assert.InRange(evidence.RemainingMilli, 0, (int)WantedConfig.MaxHeatMilli);
            Assert.True(evidence.LocationLabel.Length <= 64);
            Assert.True(evidence.GalaxyIndex >= 0);
            Assert.True(evidence.ExpiresSecond > evidence.CreatedSecond);
            Assert.True(Enum.IsDefined(evidence.Reason));
        }

        WantedEvidence first = normalized.Evidence[0];
        Assert.Equal(WantedReason.Trespassing, first.Reason);
        Assert.Equal(5000, first.BaseSeverityMilli);
        Assert.Equal(5000, first.RemainingMilli);
        Assert.Equal(64, first.LocationLabel.Length);
        Assert.Equal(0, first.GalaxyIndex);

        // Система восстанавливается из нормализованного состояния и остаётся работоспособной.
        WantedSystem restored = WantedSystem.Restore(normalized);
        Assert.Equal(0L, restored.CurrentSecond);
        Assert.Equal(41000L, restored.HeatMilli);
        Assert.Equal(10L, restored.AdvanceTo(10).CurrentSecond);
    }

    [Fact]
    public void Save_BrokenJsonAndVersionErrors()
    {
        Assert.Throws<ArgumentNullException>(() => WantedSaveState.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => WantedSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => WantedSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => WantedSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => WantedSaveState.FromJson("{not json"));
        Assert.Throws<InvalidDataException>(() => WantedSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => WantedSaveState.FromJson("[]"));

        string valid = CreateRichSystem().ToJson();
        string wrongVersion = valid.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.NotEqual(valid, wrongVersion);
        Assert.Throws<InvalidDataException>(() => WantedSystem.ReadJson(wrongVersion));

        Assert.False(WantedSaveState.TryFromJson(null, out WantedSaveState? _));
        Assert.False(WantedSaveState.TryFromJson("{bad", out WantedSaveState? _));
        Assert.False(WantedSystem.TryReadJson("{bad", out WantedSystem? _));
        Assert.False(WantedSystem.TryReadJson(wrongVersion, out WantedSystem? _));
        Assert.True(WantedSaveState.TryFromJson(valid, out WantedSaveState? parsed));
        Assert.NotNull(parsed);
        Assert.True(WantedSystem.TryReadJson(valid, out WantedSystem? system));
        Assert.NotNull(system);

        Assert.Throws<ArgumentNullException>(() => WantedSystem.Restore(null!));
        WantedSaveState state = CreateRichSystem().CaptureSave();
        state.SchemaVersion = 7;
        Assert.Throws<InvalidDataException>(() => WantedSystem.Restore(state));
    }

    [Fact]
    public void Save_CapturedStateAndSnapshotAreIndependentCopies()
    {
        WantedSystem system = CreateRichSystem();
        WantedSaveState captured = system.CaptureSave();
        string capturedJson = WantedSaveState.ToJson(captured);

        // Мутация системы не меняет снятый DTO.
        system.ApplyStationIncident(
            StationIncidentKind.NpcKilled,
            new StationIncidentContext { Jurisdiction = LawJurisdictionKind.CoreWorld, Second = system.CurrentSecond + 5 });
        Assert.Equal(capturedJson, WantedSaveState.ToJson(captured));

        // Мутация DTO не меняет систему и её снимок.
        int evidenceCount = system.EvidenceCount;
        long heat = system.HeatMilli;
        captured.Evidence[0].RemainingMilli = 1;
        captured.Evidence.Clear();
        Assert.Equal(evidenceCount, system.EvidenceCount);
        Assert.Equal(heat, system.HeatMilli);

        WantedSnapshot snapshot = system.CaptureSnapshot();
        long snapshotSecond = snapshot.CurrentSecond;
        long snapshotHeat = snapshot.HeatMilli;
        int snapshotEvidence = snapshot.Evidence.Count;
        system.AdvanceTo(system.CurrentSecond + 5000);
        Assert.Equal(snapshotSecond, snapshot.CurrentSecond);
        Assert.Equal(snapshotHeat, snapshot.HeatMilli);
        Assert.Equal(snapshotEvidence, snapshot.Evidence.Count);
        Assert.Equal(0L, system.HeatMilli);
    }

    [Fact]
    public void CoreLawSources_DoNotUseSystemClockRandomGuidOrStringHash()
    {
        string? root = Phase2TestKit.FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string lawDirectory = Path.Combine(root!, "src", "Core", "Law");
        Assert.True(Directory.Exists(lawDirectory), "Не найдена папка src/Core/Law.");
        string[] files = Directory.GetFiles(lawDirectory, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        string[] forbidden =
        {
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

    private static string RunCultureScenario(CultureInfo culture)
    {
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        WantedSystem system = CreateRichSystem();
        system.TryReset(WantedResetMethod.Bribe, new WantedResetContext { Credits = 9000, Second = system.CurrentSecond });
        system.AdvanceTo(system.CurrentSecond + 60);
        return system.ToJson();
    }

    private static WantedSystem CreateRichSystem()
    {
        var system = new WantedSystem(4242UL);
        system.ApplyStationIncident(
            StationIncidentKind.WeaponDischarged,
            new StationIncidentContext
            {
                Jurisdiction = LawJurisdictionKind.Frontier,
                LocationLabel = "Буфет",
                Second = 0,
            });
        system.ApplyStationIncident(
            StationIncidentKind.NpcHit,
            new StationIncidentContext
            {
                Jurisdiction = LawJurisdictionKind.Frontier,
                LocationLabel = "Коридор",
                Second = 5,
            });
        system.ReportIncident(
            new WantedIncident
            {
                Reason = WantedReason.Contraband,
                Jurisdiction = LawJurisdictionKind.Frontier,
                Area = LawAreaKind.SystemSpace,
                GalaxyIndex = 2,
                SystemIndex = 9,
                LocationLabel = "Досмотр",
                ShipScannerConfirmed = true,
                FactionReport = true,
            },
            20);
        return system;
    }
}
