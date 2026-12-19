using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.UI;
using Xunit;
using Xunit.Sdk;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты подписей, карточки и маршрута планет-сирот для карты и HUD.</summary>
public sealed class PlanemoUiTextTests
{
    [Fact]
    public void TypeTitle_UsesCatalogAndFallsBackToId()
    {
        Assert.Equal("Ледяной странник", PlanemoUiText.TypeTitle("ice_wanderer"));
        Assert.Equal("Океан под коркой", PlanemoUiText.TypeTitle("subsurface_ocean"));
        Assert.Equal("nope", PlanemoUiText.TypeTitle("nope"));
        Assert.Equal("Планета-сирота", PlanemoUiText.TypeTitle(string.Empty));
    }

    [Fact]
    public void StatusLabels_CoverDiscoveryAndClaim()
    {
        Assert.Equal("не открыто", PlanemoUiText.FormatStatusLabel(discovered: false, claimed: false));
        Assert.Equal("открыто", PlanemoUiText.FormatStatusLabel(discovered: true, claimed: false));
        Assert.Equal("заявлено", PlanemoUiText.FormatStatusLabel(discovered: true, claimed: true));
        Assert.Equal("заявлено", PlanemoUiText.FormatStatusLabel(discovered: false, claimed: true));
    }

    [Fact]
    public void SignalLine_DependsOnFiftyFiftyOutcome()
    {
        PlanemoInstance payload = FindPlanemo(x => x.HasPayload);
        PlanemoInstance empty = FindPlanemo(x => !x.HasPayload);

        Assert.Contains("есть остаточная энергия", PlanemoUiText.FormatSignalLine(payload), StringComparison.Ordinal);
        Assert.Contains("не обнаружен", PlanemoUiText.FormatSignalLine(empty), StringComparison.Ordinal);
    }

    [Fact]
    public void FormatEta_UsesMinutesAndHours()
    {
        Assert.Equal("—", PlanemoUiText.FormatEta(double.NaN));
        Assert.Equal("—", PlanemoUiText.FormatEta(0.0));
        Assert.Equal("< 1 мин", PlanemoUiText.FormatEta(30.0));
        Assert.Equal("~2 мин", PlanemoUiText.FormatEta(120.0));
        Assert.Equal("~2.0 ч", PlanemoUiText.FormatEta(7200.0));
    }

    [Fact]
    public void FormatRouteLine_ContainsDistanceAndEta()
    {
        PlanemoInstance item = FindPlanemo(_ => true);
        PlanemoRoutePlan route = PlanemoRoute.Plan(
            item,
            Vector3D.Zero,
            item.VelocityAt(0.0),
            0.0,
            referenceSpeedAuPerSecond: 1.0);
        string line = PlanemoUiText.FormatRouteLine(route);

        Assert.Contains("а.е.", line, StringComparison.Ordinal);
        Assert.Contains("прибытие", line, StringComparison.Ordinal);
        Assert.Contains("дрейф", line, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatCardLines_HidesDetailsUntilScanned()
    {
        PlanemoInstance item = FindPlanemo(x => x.HasPayload);
        PlanemoRoutePlan route = PlanemoRoute.Plan(item, Vector3D.Zero, Vector3D.Zero, 0.0, 1.0);
        IReadOnlyList<string> lines = PlanemoUiText.FormatCardLines(item, entry: null, route);

        Assert.Contains("Неизвестный сигнал", lines[0], StringComparison.Ordinal);
        Assert.Contains(lines, line => line.StartsWith("Статус: не открыто", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("Награда:", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("СИГНАЛ:", StringComparison.Ordinal));
    }

    [Fact]
    public void FormatCardLines_ShowsSignalRewardAndDerivedData()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(x => x.HasPayload && x.IsLandable);
        Vector3D position = item.PositionAt(0.0);
        session.TryScanNearest(position, 0.0);
        PlanemoClaimOutcome outcome = session.TryClaimNearest(position, 5.0);
        Assert.True(outcome.IsClaimed);

        PlanemoRoutePlan route = PlanemoRoute.Plan(item, position, Vector3D.Zero, 5.0, 1.0);
        PlanemoSurveyResult survey = PlanemoSurvey.Evaluate(PlanetsExtraTestKit.DefaultWorldSeed, item, claimed: true);
        IReadOnlyList<string> lines = PlanemoUiText.FormatCardLines(
            item,
            session.Journal.GetEntry(item.Id),
            route,
            survey);

        Assert.Contains(lines, line => line.Contains("СИГНАЛ: есть", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("Награда: ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("Исследование: ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("Контракт: ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("Стоянка: ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("Посадка: ", StringComparison.Ordinal));
    }

    [Fact]
    public void ScanAndClaimToasts_ContainActionableText()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(x => x.IsLandable);
        Vector3D position = item.PositionAt(0.0);
        PlanemoScanOutcome scan = session.TryScanNearest(position, 0.0);
        string toast = PlanemoUiText.FormatScanToast(scan);
        Assert.Contains("ОТКРЫТО", toast, StringComparison.Ordinal);
        Assert.Contains(item.Name, toast, StringComparison.Ordinal);
        Assert.Contains("ОТКРЫТО", PlanemoUiText.FormatScanShortMessage(scan), StringComparison.Ordinal);

        PlanemoClaimOutcome claim = session.TryClaimNearest(position, 1.0);
        string claimToast = PlanemoUiText.FormatClaimToast(claim);
        Assert.True(
            claimToast.StartsWith("НАХОДКА", StringComparison.Ordinal)
            || claimToast.StartsWith("ПУСТО", StringComparison.Ordinal),
            claimToast);
        Assert.False(string.IsNullOrWhiteSpace(PlanemoUiText.FormatClaimShortMessage(claim)));
    }

    [Fact]
    public void DerivedLines_UseInvariantCulture()
    {
        CultureInfo original = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            PlanemoResearchReport research = new()
            {
                Value = 73,
                FieldId = "cryo_geology",
                FieldTitle = "криогеология",
                Notes = ["a", "b"],
            };
            PlanemoContractOffer contract = new()
            {
                Id = 1,
                Kind = PlanemoContractKind.Survey,
                Title = "Научная съёмка",
                Description = "d",
                PayoutCredits = 1234.0,
                DeadlineHours = 24,
                RequiredQuantity = 3,
            };
            PlanemoLandingSite landing = new()
            {
                LatitudeDeg = 12.5,
                LongitudeDeg = -73.5,
                HeadingDeg = 90.0,
                Direction = new Vector3D(0.0, 0.0, 1.0),
                ElevationKm = 0.1234,
                Seed = 7UL,
            };

            string researchLine = PlanemoUiText.FormatResearchLine(research);
            string contractLine = PlanemoUiText.FormatContractLine(contract);
            string landingLine = PlanemoUiText.FormatLandingLine(landing);
            Assert.Contains("73/100", researchLine, StringComparison.Ordinal);
            Assert.Contains("1234 кр", contractLine, StringComparison.Ordinal);
            Assert.Contains("12.5°ш", landingLine, StringComparison.Ordinal);
            Assert.Contains("-73.5°д", landingLine, StringComparison.Ordinal);
            Assert.Contains("123 м", landingLine, StringComparison.Ordinal);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = original;
        }
    }

    [Fact]
    public void FilterLabels_AreRussian()
    {
        Assert.Equal("все сигналы", PlanemoUiText.FormatMapFilterLabel(PlanemoMapFilter.All));
        Assert.Equal("окраина", PlanemoUiText.FormatMapFilterLabel(PlanemoMapFilter.Outskirts));
        Assert.Equal("дрейф", PlanemoUiText.FormatMapFilterLabel(PlanemoMapFilter.Drift));
        Assert.Equal("не открытые", PlanemoUiText.FormatMapFilterLabel(PlanemoMapFilter.Undiscovered));
        Assert.Equal("заявленные", PlanemoUiText.FormatMapFilterLabel(PlanemoMapFilter.Claimed));
    }

    [Fact]
    public void CorePlanemoUiText_DoesNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string file = Path.Combine(root!, "src", "Core", "UI", "PlanemoUiText.cs");
        Assert.True(File.Exists(file), "Нет файла PlanemoUiText.cs.");
        string text = File.ReadAllText(file);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };
        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, text, StringComparison.Ordinal);
        }
    }

    private static PlanemoInstance FindPlanemo(Func<PlanemoInstance, bool> predicate)
        => FindSession(predicate).Item;

    private static (PlanemoSession Session, PlanemoInstance Item) FindSession(
        Func<PlanemoInstance, bool> predicate)
    {
        for (int system = 0; system < 800; system++)
        {
            var session = new PlanemoSession();
            session.LoadSystem(PlanetsExtraTestKit.DefaultWorldSeed, 2, system, PlanetsExtraTestKit.ForcedConfig());
            for (int i = 0; i < session.Count; i++)
            {
                if (predicate(session.Planemos[i]))
                {
                    return (session, session.Planemos[i]);
                }
            }
        }

        throw new XunitException("Не нашлось подходящей планеты-сироты за 800 систем.");
    }

    private static string? FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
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