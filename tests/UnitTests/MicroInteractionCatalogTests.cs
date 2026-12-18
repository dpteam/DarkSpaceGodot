using System;
using System.Collections.Generic;
using DarkSpace.Core.Interaction.MicroInteractions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Каталог микро-взаимодействий: размер, покрытие контекстов/триггеров, награды как данные,
/// ординарный поиск и валидация битых записей.
/// </summary>
public sealed class MicroInteractionCatalogTests
{
    [Fact]
    public void DefaultCatalog_HasCuratedSizeAndCoversAllContexts()
    {
        MicroInteractionCatalog catalog = MicroInteractionCatalog.Default;

        Assert.InRange(catalog.Count, 20, 30);
        Assert.Empty(catalog.Validate());

        foreach (MicroInteractionContext context in Enum.GetValues<MicroInteractionContext>())
        {
            Assert.True(catalog.ByContext(context).Count >= 6, context + " должен иметь минимум 6 взаимодействий");
        }
    }

    [Fact]
    public void DefaultCatalog_IdsAreUniqueAndOrdinal()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (MicroInteractionDefinition definition in MicroInteractionCatalog.Default.Items)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Id));
            Assert.True(ids.Add(definition.Id), "дублирующийся id: " + definition.Id);
            Assert.False(definition.Id.Contains(' ', StringComparison.Ordinal));
            Assert.True(definition.Id.Length <= MicroInteractionLimits.MaxIdLength);
        }
    }

    [Fact]
    public void DefaultCatalog_DefinitionsHavePromptFlavorAndRewardData()
    {
        MicroInteractionCatalog catalog = MicroInteractionCatalog.Default;
        var triggers = new HashSet<MicroInteractionTriggerKind>();
        var frequencies = new HashSet<MicroInteractionFrequency>();
        var rewardKinds = new HashSet<MicroRewardKind>();

        foreach (MicroInteractionDefinition definition in catalog.Items)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.ActionText));
            Assert.False(string.IsNullOrWhiteSpace(definition.ResultText));
            Assert.NotEmpty(definition.FlavorLines);
            Assert.All(definition.FlavorLines, line => Assert.False(string.IsNullOrWhiteSpace(line)));
            Assert.True(definition.CooldownSeconds >= 0);
            Assert.True(double.IsFinite(definition.UseRadiusMeters));
            Assert.True(definition.UseRadiusMeters > 0.0);

            triggers.Add(definition.Trigger);
            frequencies.Add(definition.Frequency);
            rewardKinds.Add(definition.Reward.Kind);

            if (definition.Reward.Kind != MicroRewardKind.None)
            {
                Assert.False(string.IsNullOrWhiteSpace(definition.Reward.Id));
                Assert.True(definition.Reward.Amount >= 0);
            }
        }

        Assert.Contains(MicroInteractionTriggerKind.Interact, triggers);
        Assert.Contains(MicroInteractionTriggerKind.Knock, triggers);
        Assert.Contains(MicroInteractionTriggerKind.Sit, triggers);
        Assert.Contains(MicroInteractionTriggerKind.Gaze, triggers);
        Assert.Contains(MicroInteractionTriggerKind.Proximity, triggers);

        Assert.Contains(MicroInteractionFrequency.Repeatable, frequencies);
        Assert.Contains(MicroInteractionFrequency.OncePerVisit, frequencies);
        Assert.Contains(MicroInteractionFrequency.OneShot, frequencies);

        Assert.Contains(MicroRewardKind.Mood, rewardKinds);
        Assert.Contains(MicroRewardKind.Social, rewardKinds);
        Assert.Contains(MicroRewardKind.Cosmetic, rewardKinds);
        Assert.Contains(MicroRewardKind.Insight, rewardKinds);
        Assert.Contains(MicroRewardKind.Consumable, rewardKinds);
    }

    [Fact]
    public void Find_IsOrdinalAndRejectsInvalidInput()
    {
        MicroInteractionCatalog catalog = MicroInteractionCatalog.Default;

        MicroInteractionDefinition? coffee = catalog.Find("station.coffee_vendor");
        Assert.NotNull(coffee);
        Assert.Equal(MicroInteractionContext.Station, coffee!.Context);
        Assert.Equal(MicroInteractionTriggerKind.Interact, coffee.Trigger);

        Assert.Null(catalog.Find("STATION.COFFEE_VENDOR"));
        Assert.Null(catalog.Find(" station.coffee_vendor"));
        Assert.Null(catalog.Find(string.Empty));
        Assert.Null(catalog.Find(null));
        Assert.Null(catalog.Find("station.nope"));

        Assert.True(catalog.IndexOf("station.coffee_vendor") > 0);
        Assert.Equal(-1, catalog.IndexOf("station.nope"));
        Assert.Equal(-1, catalog.IndexOf(null));
    }

    [Fact]
    public void ByContext_ReturnsOnlyRequestedContextInCatalogOrder()
    {
        MicroInteractionCatalog catalog = MicroInteractionCatalog.Default;
        foreach (MicroInteractionContext context in Enum.GetValues<MicroInteractionContext>())
        {
            IReadOnlyList<MicroInteractionDefinition> items = catalog.ByContext(context);
            Assert.NotEmpty(items);
            Assert.All(items, item => Assert.Equal(context, item.Context));

            for (int i = 1; i < items.Count; i++)
            {
                Assert.True(catalog.IndexOf(items[i - 1].Id) < catalog.IndexOf(items[i].Id));
            }
        }
    }

    [Fact]
    public void Validate_ReportsEmptyIdsDuplicateIdsAndBadNumbers()
    {
        var broken = new MicroInteractionCatalog(new[]
        {
            new MicroInteractionDefinition
            {
                Id = string.Empty,
                Context = MicroInteractionContext.Station,
                Title = string.Empty,
                ActionText = string.Empty,
                ResultText = string.Empty,
                CooldownSeconds = -5,
                UseRadiusMeters = 0.0,
                FlavorLines = Array.Empty<string>(),
            },
            new MicroInteractionDefinition
            {
                Id = "station.dup",
                Context = MicroInteractionContext.Station,
                Title = "A",
                ActionText = "A",
                ResultText = "A",
                FlavorLines = new[] { "a" },
                UseRadiusMeters = 1.0,
            },
            new MicroInteractionDefinition
            {
                Id = "station.dup",
                Context = MicroInteractionContext.Station,
                Title = "B",
                ActionText = "B",
                ResultText = "B",
                FlavorLines = new[] { "b" },
                UseRadiusMeters = 1.0,
            },
            new MicroInteractionDefinition
            {
                Id = "station.nan_radius",
                Context = MicroInteractionContext.Ship,
                Title = "C",
                ActionText = "C",
                ResultText = "C",
                FlavorLines = new[] { "c" },
                UseRadiusMeters = double.NaN,
                Reward = new MicroInteractionReward(MicroRewardKind.Cosmetic, 1, string.Empty, string.Empty),
            },
        });

        IReadOnlyList<string> problems = broken.Validate();

        Assert.Contains(problems, problem => problem.Contains("дублирующийся id", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Contains("пустой Title", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Contains("отрицательный кулдаун", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Contains("радиус", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Contains("нет FlavorLines", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Contains("пустой Id", StringComparison.Ordinal));
        Assert.True(problems.Count >= 7);
    }

    [Fact]
    public void Catalog_CopiesInputAndIsolatesFromCallerMutation()
    {
        var definitions = new List<MicroInteractionDefinition>
        {
            new()
            {
                Id = "test.one",
                Context = MicroInteractionContext.Station,
                Title = "T",
                ActionText = "A",
                ResultText = "R",
                FlavorLines = new[] { "f" },
                UseRadiusMeters = 1.0,
            },
        };

        var catalog = new MicroInteractionCatalog(definitions);
        definitions.Clear();

        Assert.Equal(1, catalog.Count);
        Assert.NotNull(catalog.Find("test.one"));
        Assert.NotNull(catalog.Find("test.one"));
    }
}