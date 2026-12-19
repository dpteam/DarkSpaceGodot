using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkSpace.Core.Station.Terminals;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессия Issue #3.21: каталог терминалов/ПК хаба, уникальные id, маппинг действий на панели
/// и доступность по службам станции. Тесты engine-free: не запускают Godot и не трогают golden.
/// </summary>
public sealed class HubTerminalCatalogTests
{
    private static readonly HubTerminalAction[] RequiredActions =
    {
        HubTerminalAction.Info,
        HubTerminalAction.Bank,
        HubTerminalAction.MissionBoard,
        HubTerminalAction.FlightSchedule,
        HubTerminalAction.Diagnostics,
        HubTerminalAction.Media,
        HubTerminalAction.Vending,
        HubTerminalAction.ShipRegistry,
        HubTerminalAction.NavigationMap,
        HubTerminalAction.Profile,
        HubTerminalAction.Pets,
    };

    [Fact]
    public void Catalog_HasUniqueStableIdsAndValidPlacements()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var actions = new HashSet<HubTerminalAction>();
        IReadOnlyList<HubTerminalDefinition> all = HubTerminalCatalog.All;
        Assert.NotEmpty(all);

        for (int i = 0; i < all.Count; i++)
        {
            HubTerminalDefinition definition = all[i];
            Assert.True(ids.Add(definition.Id), "Дублирующийся id терминала: " + definition.Id);
            Assert.True(actions.Add(definition.Action), "Действие продублировано: " + definition.Action);
            Assert.True(definition.IsValid(out string? error), definition.Id + ": " + error);
            Assert.Equal(i, definition.Order);
            Assert.StartsWith("[E] ", definition.Prompt, StringComparison.Ordinal);
            Assert.Equal(definition.Prompt, "[E] " + definition.PromptLabel);
        }

        Assert.Equal(HubTerminalCatalog.Count, all.Count);
    }

    [Fact]
    public void Catalog_CoversEveryInteractionRequestedByIssue()
    {
        for (int i = 0; i < RequiredActions.Length; i++)
        {
            HubTerminalAction action = RequiredActions[i];
            Assert.Contains(HubTerminalCatalog.All, definition => definition.Action == action);
        }
    }

    [Fact]
    public void Catalog_LookupIsCaseSensitiveAndRejectsUnknownIds()
    {
        HubTerminalDefinition? kiosk = HubTerminalCatalog.Get("info_kiosk");
        Assert.NotNull(kiosk);
        Assert.Equal(HubTerminalAction.Info, kiosk!.Action);
        Assert.True(HubTerminalCatalog.Contains("info_kiosk"));
        Assert.False(HubTerminalCatalog.Contains("INFO_KIOSK"));
        Assert.Null(HubTerminalCatalog.Get("INFO_KIOSK"));
        Assert.Null(HubTerminalCatalog.Get("no_such_terminal"));
        Assert.Null(HubTerminalCatalog.Get(null));
    }

    [Theory]
    [InlineData(HubTerminalAction.Bank, HubTerminalPresentation.CurrencyExchange)]
    [InlineData(HubTerminalAction.MissionBoard, HubTerminalPresentation.MissionBoardPanel)]
    [InlineData(HubTerminalAction.Media, HubTerminalPresentation.MediaReader)]
    [InlineData(HubTerminalAction.NavigationMap, HubTerminalPresentation.StationMap)]
    [InlineData(HubTerminalAction.Info, HubTerminalPresentation.SharedPanel)]
    [InlineData(HubTerminalAction.FlightSchedule, HubTerminalPresentation.SharedPanel)]
    [InlineData(HubTerminalAction.Diagnostics, HubTerminalPresentation.SharedPanel)]
    [InlineData(HubTerminalAction.Vending, HubTerminalPresentation.SharedPanel)]
    [InlineData(HubTerminalAction.ShipRegistry, HubTerminalPresentation.SharedPanel)]
    [InlineData(HubTerminalAction.Profile, HubTerminalPresentation.SharedPanel)]
    [InlineData(HubTerminalAction.Pets, HubTerminalPresentation.SharedPanel)]
    public void ActionMapping_ReusesExistingPanelsOnlyWhereExpected(HubTerminalAction action, HubTerminalPresentation expected)
    {
        Assert.Equal(expected, HubTerminalActions.PresentationOf(action));
        Assert.Equal(expected != HubTerminalPresentation.SharedPanel, HubTerminalActions.OpensExistingPanel(action));
    }

    [Fact]
    public void Availability_MinimalStationHidesServiceTerminals()
    {
        IReadOnlyList<HubTerminalDefinition> minimal = HubTerminalCatalog.Resolve(HubTerminalAvailability.Minimal);
        Assert.DoesNotContain(minimal, definition => definition.Id == "bank_atm");
        Assert.DoesNotContain(minimal, definition => definition.Id == "vending");
        Assert.DoesNotContain(minimal, definition => definition.Id == "pet_terminal");
        Assert.DoesNotContain(minimal, definition => definition.Id == "ship_registry");
        Assert.DoesNotContain(minimal, definition => definition.Id == "media_terminal");
        Assert.Contains(minimal, definition => definition.Id == "info_kiosk");
        Assert.Contains(minimal, definition => definition.Id == "flight_schedule");
    }

    [Fact]
    public void Availability_AllServicesShowWholeCatalog()
    {
        IReadOnlyList<HubTerminalDefinition> all = HubTerminalCatalog.Resolve(HubTerminalAvailability.All);
        Assert.Equal(HubTerminalCatalog.Count, all.Count);
        for (int i = 0; i < HubTerminalCatalog.Count; i++)
        {
            Assert.Equal(HubTerminalCatalog.All[i].Id, all[i].Id);
        }
    }

    [Fact]
    public void Availability_CombinedFlagsRequireEveryService()
    {
        var partial = new HubTerminalAvailability(
            Banking: true,
            Vending: false,
            Pets: true,
            ShipRegistry: false,
            Galnet: true);
        Assert.True(partial.Allows(HubTerminalRequirement.None));
        Assert.True(partial.Allows(HubTerminalRequirement.Banking));
        Assert.False(partial.Allows(HubTerminalRequirement.Vending));
        Assert.False(partial.Allows(HubTerminalRequirement.Banking | HubTerminalRequirement.Vending));
        Assert.True(partial.Allows(HubTerminalRequirement.Pets | HubTerminalRequirement.Galnet));
    }

    [Fact]
    public void Placements_StayInsideTheirZonesAndDoNotOverlap()
    {
        var stands = new List<(float X, float Z, string Id)>();
        for (int i = 0; i < HubTerminalCatalog.All.Count; i++)
        {
            HubTerminalDefinition definition = HubTerminalCatalog.All[i];
            if (definition.AlreadyRegistered)
            {
                continue;
            }

            if (definition.Zone == HubTerminalZone.Concourse)
            {
                Assert.InRange(definition.MountX, -6.0f, 6.0f);
                Assert.InRange(definition.MountZ, -7.0f, 5.0f);
                Assert.InRange(definition.StandX, -5.9f, 5.9f);
                Assert.InRange(definition.StandZ, -6.9f, 4.9f);
            }
            else
            {
                Assert.InRange(definition.MountX, 9.0f, 15.2f);
                Assert.InRange(definition.MountZ, -3.6f, 2.6f);
                Assert.InRange(definition.StandX, 9.1f, 15.1f);
                Assert.InRange(definition.StandZ, -3.5f, 2.5f);
            }

            for (int j = 0; j < stands.Count; j++)
            {
                float dx = definition.StandX - stands[j].X;
                float dz = definition.StandZ - stands[j].Z;
                Assert.True((dx * dx) + (dz * dz) >= 0.55f * 0.55f,
                    $"Точки {definition.Id} и {stands[j].Id} слишком близко: подсказки [E] будут перекрываться.");
            }

            stands.Add((definition.StandX, definition.StandZ, definition.Id));
        }

        Assert.Equal(10, stands.Count);
    }

    [Fact]
    public void Content_IsDeterministicAndNonEmptyForEveryAction()
    {
        HubTerminalContext context = HubTerminalContext.Default;
        for (int i = 0; i < RequiredActions.Length; i++)
        {
            HubTerminalAction action = RequiredActions[i];
            HubTerminalView first = HubTerminalContent.Build(action, context);
            HubTerminalView second = HubTerminalContent.Build(action, context);

            Assert.Equal(first.Title, second.Title);
            Assert.Equal(first.Status, second.Status);
            Assert.Equal(first.Pages.Count, second.Pages.Count);
            Assert.NotEmpty(first.Pages);
            for (int page = 0; page < first.Pages.Count; page++)
            {
                Assert.Equal(first.Pages[page].Heading, second.Pages[page].Heading);
                Assert.Equal(first.Pages[page].Lines, second.Pages[page].Lines);
                Assert.NotEmpty(first.Pages[page].Lines);
                Assert.All(first.Pages[page].Lines, line => Assert.False(string.IsNullOrWhiteSpace(line)));
            }
        }
    }

    [Fact]
    public void Content_ChangesWithWorldSeedButStaysStableForSameSeed()
    {
        HubTerminalContext a = HubTerminalContext.Default with { WorldSeed = 123UL };
        HubTerminalContext b = HubTerminalContext.Default with { WorldSeed = 987654321UL };

        string first = string.Join('|', HubTerminalContent.Build(HubTerminalAction.ShipRegistry, a).Pages[0].Lines);
        string same = string.Join('|', HubTerminalContent.Build(HubTerminalAction.ShipRegistry, a).Pages[0].Lines);
        string other = string.Join('|', HubTerminalContent.Build(HubTerminalAction.ShipRegistry, b).Pages[0].Lines);
        Assert.Equal(first, same);
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void Vending_PricesArePositiveAndMatchPages()
    {
        HubTerminalContext context = HubTerminalContext.Default;
        HubTerminalView view = HubTerminalContent.Build(HubTerminalAction.Vending, context);
        Assert.True(view.Pages.Count >= 4);
        for (int i = 0; i < view.Pages.Count; i++)
        {
            HubTerminalPage page = view.Pages[i];
            Assert.InRange(page.PriceCredits, 8, 34);
            Assert.Equal(page.PriceCredits, HubTerminalContent.PriceOf(HubTerminalAction.Vending, i, context));
        }

        Assert.Equal(0, HubTerminalContent.PriceOf(HubTerminalAction.Info, 0, context));
    }

    [Fact]
    public void Content_ClockUsesGameSecondsOnly()
    {
        Assert.Equal("00:00", HubTerminalContent.Clock(0.0));
        Assert.Equal("12:34", HubTerminalContent.Clock((12.0 * 3600.0) + (34.0 * 60.0)));
        Assert.Equal("00:00", HubTerminalContent.Clock(-59.0));
        Assert.Equal("00:00", HubTerminalContent.Clock(double.NaN));
    }

    [Fact]
    public void HubWiring_UsesCatalogForGeometryPanelsAndInteractables()
    {
        string hubTerminals = ReadSource("src/Gameplay/Station/StationHubView.Terminals.cs");
        Assert.Contains("HubTerminalCatalog.ForZone", hubTerminals, StringComparison.Ordinal);
        Assert.Contains("RegisterHubTerminalInteractables", hubTerminals, StringComparison.Ordinal);
        Assert.Contains("HubInteractableKind.HubTerminal", hubTerminals, StringComparison.Ordinal);
        Assert.Contains("TerminalAction = definition.Action", hubTerminals, StringComparison.Ordinal);

        string world = ReadSource("src/Gameplay/Station/StationHubView.World.cs");
        Assert.Contains("BuildConcourseTerminals(hall)", world, StringComparison.Ordinal);
        Assert.Contains("RegisterHubTerminalInteractables()", world, StringComparison.Ordinal);

        string rooms = ReadSource("src/Gameplay/Station/StationHubView.Rooms.cs");
        Assert.Contains("BuildGateHallTerminals(hall)", rooms, StringComparison.Ordinal);

        string controller = ReadSource("src/UI/Gameplay/Hub/StationHubController.cs");
        Assert.Contains("TryOpenHubTerminal(item)", controller, StringComparison.Ordinal);
        Assert.Contains("SetupHubTerminals();", controller, StringComparison.Ordinal);
        Assert.Contains("IsTerminalPanelOpen", controller, StringComparison.Ordinal);

        string panel = ReadSource("src/UI/Gameplay/Hub/HubTerminalPanel.cs");
        Assert.Contains("new Vector2(640f, 480f)", panel, StringComparison.Ordinal);
        Assert.Contains("InputAction.UiBack", panel, StringComparison.Ordinal);
        Assert.Contains("PurchaseRequested", panel, StringComparison.Ordinal);
    }

    [Fact]
    public void ForbiddenApis_AreAbsentFromTerminalSources()
    {
        string[] files =
        {
            "src/Core/Station/Terminals/HubTerminalCatalog.cs",
            "src/Core/Station/Terminals/HubTerminalContent.cs",
            "src/Core/Station/Terminals/HubTerminalDefinition.cs",
            "src/Gameplay/Station/StationHubView.Terminals.cs",
            "src/UI/Gameplay/Hub/HubTerminalPanel.cs",
            "src/UI/Gameplay/Hub/StationHubController.Terminals.cs",
        };
        string[] forbidden =
        {
            "new Random(",
            "DateTime.Now",
            "DateTime.UtcNow",
            "Guid.NewGuid",
            ".GetHashCode(",
            "Environment.TickCount",
        };

        for (int i = 0; i < files.Length; i++)
        {
            string source = ReadSource(files[i]);
            for (int j = 0; j < forbidden.Length; j++)
            {
                Assert.DoesNotContain(forbidden[j], source, StringComparison.Ordinal);
            }
        }
    }

    private static string ReadSource(string relativePath)
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Нет файла: " + path);
        return File.ReadAllText(path);
    }

    private static string FindRepoRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Path.GetDirectoryName(directory);
        }

        throw new InvalidOperationException("Не найден корень репозитория DarkSpace.sln.");
    }
}