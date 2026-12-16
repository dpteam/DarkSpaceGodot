using System;
using System.Collections.Generic;
using DarkSpace.Core.Encounters;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога встреч и сигналов бедствия: полнота, лор, инварианты и запрещённые API.</summary>
public sealed class EncounterCatalogTests
{
    [Fact]
    public void Catalog_HasMinimumCount_AndUniqueSlugIds()
    {
        Assert.True(EncounterCatalog.Count >= 8);
        Assert.Equal(9, EncounterCatalog.Count);
        Assert.Equal(EncounterCatalog.All.Count, EncounterCatalog.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (EncounterDefinition definition in EncounterCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Id));
            Assert.True(ids.Add(definition.Id), $"Дубликат id: {definition.Id}");
            AssertSlug(definition.Id);
        }
    }

    [Fact]
    public void Catalog_ContainsRequiredLoreTypes()
    {
        string[] required =
        {
            EncounterCatalog.MorningStarGhostId,
            EncounterCatalog.DistressSosId,
            EncounterCatalog.MissingShipId,
            EncounterCatalog.FaunaMigrationId,
            EncounterCatalog.PilgrimFlotillaId,
            EncounterCatalog.SyndicateSmugglersId,
            EncounterCatalog.OrderPatrolId,
            EncounterCatalog.TradeCaravanId,
            EncounterCatalog.StrangeProbeId,
        };

        foreach (string id in required)
        {
            EncounterDefinition? definition = EncounterCatalog.FindById(id);
            Assert.NotNull(definition);
            Assert.False(string.IsNullOrWhiteSpace(definition!.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.TelegraphText));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
        }

        Assert.Contains("Утренняя Звезда", EncounterCatalog.GetById(EncounterCatalog.MorningStarGhostId).Title);
        Assert.Contains("SOS", EncounterCatalog.GetById(EncounterCatalog.DistressSosId).Title);
        Assert.Contains("Пропавший", EncounterCatalog.GetById(EncounterCatalog.MissingShipId).Title);
        Assert.Contains("фауны", EncounterCatalog.GetById(EncounterCatalog.FaunaMigrationId).Title);
        Assert.Contains("Прихода", EncounterCatalog.GetById(EncounterCatalog.PilgrimFlotillaId).Title);
        Assert.Contains("Синдиката", EncounterCatalog.GetById(EncounterCatalog.SyndicateSmugglersId).Title);
        Assert.Contains("Ордена", EncounterCatalog.GetById(EncounterCatalog.OrderPatrolId).Title);
        Assert.Contains("караван", EncounterCatalog.GetById(EncounterCatalog.TradeCaravanId).Title.ToLowerInvariant());
        Assert.Contains("зонд", EncounterCatalog.GetById(EncounterCatalog.StrangeProbeId).Title);
    }

    [Fact]
    public void Catalog_CoversAllKindsRaritiesAnchorsChoiceKindsAndEffectKinds()
    {
        var kinds = new HashSet<EncounterKind>();
        var rarities = new HashSet<EncounterRarity>();
        var anchors = new HashSet<EncounterAnchor>();
        var choiceKinds = new HashSet<EncounterChoiceKind>();
        var effectKinds = new HashSet<EncounterEffectKind>();

        foreach (EncounterDefinition definition in EncounterCatalog.All)
        {
            kinds.Add(definition.Kind);
            rarities.Add(definition.Rarity);
            anchors.Add(definition.Anchor);
            foreach (EncounterChoiceDef choice in definition.Choices)
            {
                choiceKinds.Add(choice.Kind);
                foreach (EncounterOutcomeDef outcome in choice.Outcomes)
                {
                    foreach (EncounterEffect effect in outcome.Effects)
                    {
                        effectKinds.Add(effect.Kind);
                    }
                }
            }
        }

        Assert.Equal(Enum.GetValues<EncounterKind>().Length, kinds.Count);
        Assert.Equal(Enum.GetValues<EncounterRarity>().Length, rarities.Count);
        Assert.Equal(Enum.GetValues<EncounterAnchor>().Length, anchors.Count);
        Assert.Equal(Enum.GetValues<EncounterChoiceKind>().Length, choiceKinds.Count);
        Assert.Equal(Enum.GetValues<EncounterEffectKind>().Length, effectKinds.Count);
    }

    [Fact]
    public void Catalog_DefinitionsAndChoices_HaveValidInvariants()
    {
        bool hasJoke = false;
        bool hasDiscovery = false;
        foreach (EncounterDefinition definition in EncounterCatalog.All)
        {
            Assert.True(Enum.IsDefined(typeof(EncounterKind), definition.Kind));
            Assert.True(Enum.IsDefined(typeof(EncounterRarity), definition.Rarity));
            Assert.True(Enum.IsDefined(typeof(EncounterFaction), definition.Faction));
            Assert.True(Enum.IsDefined(typeof(EncounterAnchor), definition.Anchor));
            Assert.InRange(definition.Weight, 1, 100);
            Assert.InRange(definition.CooldownSeconds, 0, EncounterDefinition.MaxCooldownSeconds);
            Assert.InRange(definition.LifetimeSeconds, EncounterDefinition.MinLifetimeSeconds, EncounterDefinition.MaxLifetimeSeconds);
            Assert.True(double.IsFinite(definition.MinRadiusAu) && definition.MinRadiusAu > 0.0);
            Assert.True(double.IsFinite(definition.MaxRadiusAu) && definition.MaxRadiusAu >= definition.MinRadiusAu);
            Assert.True(double.IsFinite(definition.InteractionRadiusAu) && definition.InteractionRadiusAu > 0.0);
            Assert.True(double.IsFinite(definition.SignalRadiusAu) && definition.SignalRadiusAu > definition.InteractionRadiusAu);
            Assert.InRange(definition.Signature, 0, 100);
            Assert.InRange(definition.Choices.Count, EncounterDefinition.MinChoices, EncounterDefinition.MaxChoices);
            Assert.InRange(definition.TimeoutChoiceIndex, 0, definition.Choices.Count - 1);

            var choiceIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (EncounterChoiceDef choice in definition.Choices)
            {
                Assert.False(string.IsNullOrWhiteSpace(choice.Id));
                Assert.False(string.IsNullOrWhiteSpace(choice.Text));
                Assert.True(Enum.IsDefined(typeof(EncounterChoiceKind), choice.Kind));
                Assert.InRange(choice.RiskBasisPoints, 0, 10000);
                Assert.True(choiceIds.Add(choice.Id), $"Дубликат выбора {choice.Id} в {definition.Id}");
                Assert.InRange(choice.Outcomes.Count, EncounterChoiceDef.MinOutcomes, EncounterChoiceDef.MaxOutcomes);

                var outcomeIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (EncounterOutcomeDef outcome in choice.Outcomes)
                {
                    Assert.False(string.IsNullOrWhiteSpace(outcome.Id));
                    Assert.True(outcomeIds.Add(outcome.Id), $"Дубликат исхода {outcome.Id} в {definition.Id}.{choice.Id}");
                    Assert.InRange(outcome.Weight, EncounterOutcomeDef.MinWeight, EncounterOutcomeDef.MaxWeight);
                    Assert.NotEmpty(outcome.Effects);
                    Assert.False(string.IsNullOrWhiteSpace(outcome.SummaryText));
                    Assert.InRange(outcome.SummaryText.Length, 1, EncounterEffectLimits.MaxTextLength);

                    if (outcome.JokeText.Length > 0)
                    {
                        hasJoke = true;
                        Assert.InRange(outcome.JokeText.Length, 1, EncounterEffectLimits.MaxTextLength);
                    }

                    if (outcome.DiscoveryCode.Length > 0)
                    {
                        hasDiscovery = true;
                        AssertSlug(outcome.DiscoveryCode);
                    }

                    foreach (EncounterEffect effect in outcome.Effects)
                    {
                        Assert.True(Enum.IsDefined(typeof(EncounterEffectKind), effect.Kind));
                        Assert.False(string.IsNullOrWhiteSpace(effect.Code));
                        Assert.NotNull(effect.Text);
                        if (effect.Kind == EncounterEffectKind.ReputationDelta)
                        {
                            Assert.NotEqual(EncounterFaction.None, effect.Faction);
                        }

                        if (effect.Kind == EncounterEffectKind.Discovery)
                        {
                            Assert.False(string.IsNullOrWhiteSpace(effect.Text));
                        }
                    }
                }
            }
        }

        Assert.True(hasJoke, "В каталоге должна быть хотя бы одна шутка.");
        Assert.True(hasDiscovery, "В каталоге должно быть хотя бы одно открытие.");
    }

    [Fact]
    public void Catalog_FindById_NullAndUnknown_BehaveDefensively()
    {
        EncounterDefinition ghost = EncounterCatalog.GetById(EncounterCatalog.MorningStarGhostId);
        Assert.Same(ghost, EncounterCatalog.FindById(EncounterCatalog.MorningStarGhostId));
        Assert.Null(EncounterCatalog.FindById("no_such_encounter"));
        Assert.Throws<ArgumentNullException>(() => EncounterCatalog.FindById(null!));
        Assert.Throws<ArgumentNullException>(() => EncounterCatalog.GetById(null!));
        Assert.Throws<KeyNotFoundException>(() => EncounterCatalog.GetById("no_such_encounter"));
    }

    [Fact]
    public void Effect_ClampsValuesAndNormalizesText()
    {
        Assert.Equal(EncounterEffectLimits.MaxCreditsAbs, EncounterEffect.Credits(999999).Value);
        Assert.Equal(-EncounterEffectLimits.MaxCreditsAbs, EncounterEffect.Credits(-999999).Value);
        Assert.Equal(EncounterEffectLimits.MaxFuelAbs, EncounterEffect.Fuel(999).Value);
        Assert.Equal(-EncounterEffectLimits.MaxFuelAbs, EncounterEffect.Fuel(-999).Value);
        Assert.Equal(EncounterEffectLimits.MaxCargoAbs, EncounterEffect.Cargo(999).Value);
        Assert.Equal(-EncounterEffectLimits.MaxCargoAbs, EncounterEffect.Cargo(-999).Value);
        Assert.Equal(EncounterEffectLimits.MaxReputationAbs, EncounterEffect.Reputation(EncounterFaction.Order, 999).Value);
        Assert.Equal(-EncounterEffectLimits.MaxReputationAbs, EncounterEffect.Reputation(EncounterFaction.Order, -999).Value);
        Assert.Equal(EncounterEffectLimits.MaxHullDamage, EncounterEffect.HullDamage(999).Value);
        Assert.Equal(0, EncounterEffect.HullDamage(-50).Value);

        EncounterEffect notice = EncounterEffect.Notice("  " + new string('а', 400) + "  ");
        Assert.Equal(EncounterEffectKind.Notice, notice.Kind);
        Assert.Equal(EncounterEffectLimits.MaxTextLength, notice.Text.Length);
        Assert.Equal("notice", notice.Code);
        Assert.Equal(string.Empty, EncounterEffect.Notice(null!).Text);
        Assert.Equal(string.Empty, EncounterEffect.Joke(null!).Text);

        EncounterEffect discovery = EncounterEffect.Discovery(new string('x', 100));
        Assert.Equal(EncounterEffectLimits.MaxDiscoveryCodeLength, discovery.Text.Length);
        Assert.Equal("discovery", discovery.Code);
        Assert.Equal(string.Empty, EncounterEffect.Discovery(null!).Text);

        Assert.Equal("unknown", new EncounterEffect((EncounterEffectKind)99, 5).Code);
        Assert.Equal(0, new EncounterEffect((EncounterEffectKind)99, 5).Value);
        Assert.Equal(EncounterFaction.None, new EncounterEffect(EncounterEffectKind.ReputationDelta, 5, null, (EncounterFaction)99).Faction);
    }

    [Fact]
    public void CoreEncounterSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string encountersDir = System.IO.Path.Combine(root!, "src", "Core", "Encounters");
        string[] files = System.IO.Directory.GetFiles(encountersDir, "*.cs");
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

    private static void AssertSlug(string value)
    {
        Assert.False(string.IsNullOrEmpty(value));
        foreach (char c in value)
        {
            bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
            Assert.True(ok, $"Идентификатор должен быть ASCII-слагом: {value}");
        }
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
