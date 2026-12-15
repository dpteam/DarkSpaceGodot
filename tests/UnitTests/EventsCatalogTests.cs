using System;
using System.Collections.Generic;
using DarkSpace.Core.Events;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога карт «Чернильницы» и запрещённых API в исходниках событий.</summary>
public sealed class EventsCatalogTests
{
    [Fact]
    public void Catalog_HasAtLeastEightCards_WithUniqueIdsAndRequiredCards()
    {
        Assert.True(EventCatalog.Count >= 8);
        Assert.Equal(EventCatalog.Count, EventCatalog.All.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < EventCatalog.All.Count; i++)
        {
            EventCardDef card = EventCatalog.All[i];
            Assert.True(ids.Add(card.Id), $"Повторяющийся идентификатор карты: {card.Id}.");
            Assert.Same(card, EventCatalog.GetById(card.Id));
            Assert.Same(card, EventCatalog.FindById(card.Id));
        }

        EventCardDef inspector = EventCatalog.GetById(EventCatalog.InspectorId);
        Assert.Contains("Инспектор", inspector.Title, StringComparison.Ordinal);
        Assert.Equal(EventCategory.Check, inspector.Category);

        EventCardDef fuel = EventCatalog.GetById(EventCatalog.FuelSweatId);
        Assert.Equal("Топливная испарина", fuel.Title);
        Assert.Equal(EventCategory.Breakdown, fuel.Category);

        EventCardDef cargo = EventCatalog.GetById(EventCatalog.CargoShiftId);
        Assert.Equal("Груз поехал", cargo.Title);
        Assert.True(cargo.RequiresCargo);

        EventCardDef toll = EventCatalog.GetById(EventCatalog.BloodlessTollId);
        Assert.Equal("Бескровная пошлина", toll.Title);
        Assert.Equal(EventCategory.Market, toll.Category);

        Assert.Equal("Карантин в буфете", EventCatalog.GetById(EventCatalog.BuffetQuarantineId).Title);
        Assert.Equal("Метеоритная очередь", EventCatalog.GetById(EventCatalog.MeteorQueueId).Title);
        Assert.Equal("Забастовка грузчиков", EventCatalog.GetById(EventCatalog.DockerStrikeId).Title);
        Assert.Equal("Тихий пассажир", EventCatalog.GetById(EventCatalog.QuietPassengerId).Title);
    }

    [Fact]
    public void Catalog_CoversAllCategoriesRaritiesAndLocations()
    {
        var categories = new HashSet<EventCategory>();
        var rarities = new HashSet<EventRarity>();
        var severities = new HashSet<EventSeverity>();
        EventLocationMask allLocations = EventLocationMask.None;
        for (int i = 0; i < EventCatalog.All.Count; i++)
        {
            EventCardDef card = EventCatalog.All[i];
            categories.Add(card.Category);
            rarities.Add(card.Rarity);
            severities.Add(card.Severity);
            allLocations |= card.Locations;
        }

        foreach (EventCategory category in Enum.GetValues<EventCategory>())
        {
            Assert.Contains(category, categories);
        }

        foreach (EventRarity rarity in Enum.GetValues<EventRarity>())
        {
            Assert.Contains(rarity, rarities);
        }

        foreach (EventSeverity severity in Enum.GetValues<EventSeverity>())
        {
            Assert.Contains(severity, severities);
        }

        Assert.Equal(EventLocationMask.All, allLocations);
        Assert.Equal(EventLocationMask.Dock, EventCatalog.ToMask(EventLocation.Dock));
        Assert.Equal(EventLocationMask.Flight, EventCatalog.ToMask(EventLocation.Flight));
        Assert.Equal(EventLocationMask.Planet, EventCatalog.ToMask(EventLocation.Planet));
        Assert.Equal(EventLocationMask.Station, EventCatalog.ToMask(EventLocation.Station));
        Assert.Equal(EventLocationMask.None, EventCatalog.ToMask((EventLocation)99));
        Assert.Null(EventCatalog.FindById(null));
        Assert.Null(EventCatalog.FindById(string.Empty));
        Assert.Null(EventCatalog.FindById("no.such.card"));
        Assert.Throws<KeyNotFoundException>(() => EventCatalog.GetById("no.such.card"));
    }

    [Fact]
    public void Catalog_CardsHaveValidChoicesTimeoutsAndBoundedSafeEffects()
    {
        for (int i = 0; i < EventCatalog.All.Count; i++)
        {
            EventCardDef card = EventCatalog.All[i];
            Assert.False(string.IsNullOrWhiteSpace(card.Title));
            Assert.False(string.IsNullOrWhiteSpace(card.TelegraphText));
            Assert.NotEqual(EventLocationMask.None, card.Locations);
            Assert.InRange(card.Weight, 1, 100);
            Assert.InRange(card.DurationSeconds, EventCardDef.MinDurationSeconds, EventCardDef.MaxDurationSeconds);
            Assert.InRange(card.CooldownSeconds, 0, 3600);
            Assert.InRange(card.Choices.Count, EventCardDef.MinChoices, EventCardDef.MaxChoices);
            Assert.InRange(card.TimeoutChoiceIndex, 0, card.Choices.Count - 1);

            var choiceIds = new HashSet<string>(StringComparer.Ordinal);
            for (int c = 0; c < card.Choices.Count; c++)
            {
                EventChoiceDef choice = card.Choices[c];
                Assert.True(choiceIds.Add(choice.Id), $"Повторяющийся выбор {card.Id}.{choice.Id}.");
                Assert.False(string.IsNullOrWhiteSpace(choice.Id));
                Assert.False(string.IsNullOrWhiteSpace(choice.Text));
                Assert.NotEmpty(choice.Effects);
                int notices = 0;
                for (int e = 0; e < choice.Effects.Count; e++)
                {
                    EventEffect effect = choice.Effects[e];
                    Assert.False(string.IsNullOrEmpty(effect.Code));
                    switch (effect.Kind)
                    {
                        case EventEffectKind.CreditsDelta:
                            Assert.InRange(effect.Value, -EventEffectLimits.MaxCreditsAbs, EventEffectLimits.MaxCreditsAbs);
                            break;
                        case EventEffectKind.FuelDelta:
                            Assert.InRange(effect.Value, -EventEffectLimits.MaxFuelAbs, 0);
                            break;
                        case EventEffectKind.CargoShift:
                            Assert.InRange(effect.Value, 0, EventEffectLimits.MaxCargoShift);
                            break;
                        case EventEffectKind.DelaySeconds:
                            Assert.InRange(effect.Value, 0, EventEffectLimits.MaxDelaySeconds);
                            break;
                        case EventEffectKind.Notice:
                            Assert.Equal(0, effect.Value);
                            Assert.False(string.IsNullOrWhiteSpace(effect.Text));
                            Assert.True(effect.Text.Length <= EventEffectLimits.MaxTextLength);
                            notices++;
                            break;
                        default:
                            Assert.Fail($"Неизвестный вид последствия: {effect.Kind}.");
                            break;
                    }
                }

                Assert.Equal(1, notices);
                Assert.False(string.IsNullOrWhiteSpace(choice.SummaryText));
            }
        }
    }

    [Fact]
    public void RequiredCardChoices_HaveExpectedBoundedConsequences()
    {
        EventCardDef toll = EventCatalog.GetById(EventCatalog.BloodlessTollId);
        Assert.Equal(3, toll.Choices.Count);
        Assert.Equal("pay", toll.Choices[0].Id);
        Assert.Equal(-80, Aggregate(toll.Choices[0], EventEffectKind.CreditsDelta));
        Assert.Equal("give_cargo", toll.Choices[1].Id);
        Assert.Equal(2, Aggregate(toll.Choices[1], EventEffectKind.CargoShift));
        Assert.Equal("call_patrol", toll.Choices[2].Id);
        Assert.Equal(20, Aggregate(toll.Choices[2], EventEffectKind.DelaySeconds));
        Assert.Equal(2, toll.TimeoutChoiceIndex);

        EventCardDef fuel = EventCatalog.GetById(EventCatalog.FuelSweatId);
        Assert.Equal(-30, Aggregate(fuel.Choices[0], EventEffectKind.CreditsDelta));
        Assert.Equal(10, Aggregate(fuel.Choices[0], EventEffectKind.DelaySeconds));
        Assert.Equal(-5, Aggregate(fuel.Choices[1], EventEffectKind.FuelDelta));
        Assert.Equal(-9, Aggregate(fuel.Choices[2], EventEffectKind.FuelDelta));

        EventCardDef cargo = EventCatalog.GetById(EventCatalog.CargoShiftId);
        Assert.Equal(12, Aggregate(cargo.Choices[0], EventEffectKind.DelaySeconds));
        Assert.Equal(2, Aggregate(cargo.Choices[1], EventEffectKind.CargoShift));

        EventCardDef inspector = EventCatalog.GetById(EventCatalog.InspectorId);
        Assert.Equal(15, Aggregate(inspector.Choices[0], EventEffectKind.DelaySeconds));
        Assert.Equal(-60, Aggregate(inspector.Choices[1], EventEffectKind.CreditsDelta));
        Assert.Equal(-35, Aggregate(inspector.Choices[2], EventEffectKind.CreditsDelta));
    }

    [Fact]
    public void EffectFactory_ClampsValuesAndText()
    {
        Assert.Equal(-EventEffectLimits.MaxCreditsAbs, EventEffect.Credits(-99999).Value);
        Assert.Equal(EventEffectLimits.MaxCreditsAbs, EventEffect.Credits(99999).Value);
        Assert.Equal(EventEffectLimits.MaxFuelAbs, EventEffect.Fuel(500).Value);
        Assert.Equal(-EventEffectLimits.MaxFuelAbs, EventEffect.Fuel(-500).Value);
        Assert.Equal(0, EventEffect.CargoShift(-5).Value);
        Assert.Equal(EventEffectLimits.MaxCargoShift, EventEffect.CargoShift(999).Value);
        Assert.Equal(0, EventEffect.Delay(-1).Value);
        Assert.Equal(EventEffectLimits.MaxDelaySeconds, EventEffect.Delay(9999).Value);

        EventEffect notice = EventEffect.Notice("  " + new string('я', 500) + "  ");
        Assert.Equal(EventEffectKind.Notice, notice.Kind);
        Assert.Equal(0, notice.Value);
        Assert.Equal(EventEffectLimits.MaxTextLength, notice.Text.Length);
        Assert.Equal("notice", notice.Code);
        Assert.Equal("credits-delta", EventEffect.Credits(1).Code);
        Assert.Equal("fuel-delta", EventEffect.Fuel(-1).Code);
        Assert.Equal("cargo-shift", EventEffect.CargoShift(1).Code);
        Assert.Equal("delay-seconds", EventEffect.Delay(1).Code);
        Assert.Equal(string.Empty, EventEffect.Notice(null!).Text);
    }

    [Fact]
    public void CoreEventSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string eventsDir = System.IO.Path.Combine(root!, "src", "Core", "Events");
        string[] files = System.IO.Directory.GetFiles(eventsDir, "*.cs");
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
            "Godot",
            "Console.WriteLine",
        };
        foreach (string file in files)
        {
            string text = System.IO.File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static int Aggregate(EventChoiceDef choice, EventEffectKind kind)
    {
        int total = 0;
        for (int i = 0; i < choice.Effects.Count; i++)
        {
            if (choice.Effects[i].Kind == kind)
            {
                total += choice.Effects[i].Value;
            }
        }

        return total;
    }

    private static string? FindRepoRoot()
    {
        var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
