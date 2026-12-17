using System;
using System.Collections.Generic;
using DarkSpace.Core.Secrets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Каталог секретных систем: полнота, уникальность, состав «Солнечной системы» и «Рая»
/// Архитектора, доступ и заготовки будущих секретов.
/// </summary>
public sealed class SecretSystemCatalogTests
{
    [Fact]
    public void Catalog_HasTwoMainSystemsAndPlaceholders()
    {
        Assert.True(SecretSystemCatalog.Count >= 6, "В каталоге должно быть минимум 6 секретных систем.");
        Assert.Equal(SecretSystemKind.SolarSystem, SecretSystemCatalog.SolarSystem.Kind);
        Assert.Equal(SecretSystemKind.ArchitectParadise, SecretSystemCatalog.ArchitectParadise.Kind);
        Assert.NotEmpty(SecretSystemCatalog.Placeholders);
        Assert.All(SecretSystemCatalog.Placeholders, item => Assert.True(item.IsPlaceholder));
    }

    [Fact]
    public void Catalog_AllDefinitionsValidate()
    {
        foreach (SecretSystemDefinition definition in SecretSystemCatalog.All)
        {
            definition.Validate();
            foreach (SecretBodyDefinition body in definition.Bodies)
            {
                bool destroyConflict = (body.Protection & SecretBodyProtection.CannotDestroy) != 0
                    && (body.Protection & SecretBodyProtection.DestructionConsequence) != 0;
                bool terraformConflict = (body.Protection & SecretBodyProtection.CannotTerraform) != 0
                    && (body.Protection & SecretBodyProtection.TerraformConsequence) != 0;
                Assert.False(destroyConflict, $"Противоречивая защита разрушения у {body.Id}.");
                Assert.False(terraformConflict, $"Противоречивая защита терраформинга у {body.Id}.");
            }
        }
    }

    [Fact]
    public void Catalog_IdsKindsAndSlotsAreUnique()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<SecretSystemKind>();
        var slots = new HashSet<int>();
        foreach (SecretSystemDefinition definition in SecretSystemCatalog.All)
        {
            Assert.True(ids.Add(definition.Id), $"Дубликат id: {definition.Id}");
            Assert.True(kinds.Add(definition.Kind), $"Дубликат вида: {definition.Kind}");
            Assert.True(slots.Add(definition.SecretSlot), $"Дубликат слота: {definition.SecretSlot}");
        }

        var errors = new List<string>();
        Assert.True(SecretSystemCatalog.ValidateSlots(errors), string.Join("; ", errors));
    }

    [Fact]
    public void Catalog_ByIdAndByKindRoundTrip()
    {
        foreach (SecretSystemDefinition definition in SecretSystemCatalog.All)
        {
            Assert.Same(definition, SecretSystemCatalog.ById(definition.Id));
            Assert.Same(definition, SecretSystemCatalog.ByKind(definition.Kind));
        }

        Assert.Null(SecretSystemCatalog.ById(null));
        Assert.Null(SecretSystemCatalog.ById("  "));
        Assert.Null(SecretSystemCatalog.ById("no-such-secret"));
        Assert.Null(SecretSystemCatalog.ByKind((SecretSystemKind)99));
    }

    [Fact]
    public void SolarSystem_HasSunEarthMoonAndAllPlanets()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        Assert.Equal("Солнце", solar.StarName);
        Assert.Equal(12, solar.Bodies.Count);
        Assert.Equal(SecretBodyKind.Star, solar.Bodies[0].Kind);

        string[] expected =
        {
            "sun", "mercury", "venus", "earth", "moon", "mars",
            "asteroid-belt", "jupiter", "saturn", "uranus", "neptune", "pluto",
        };
        foreach (string bodyId in expected)
        {
            Assert.NotNull(solar.BodyById(bodyId));
        }

        Assert.Equal(SecretBodyKind.AsteroidBelt, solar.BodyById("asteroid-belt")!.Kind);
        Assert.Equal(SecretBodyKind.Moon, solar.BodyById("moon")!.Kind);
        Assert.True(solar.BodyById("earth")!.IsKeyBody);
        Assert.True(solar.BodyById("earth")!.IsSacred);
    }

    [Fact]
    public void SolarSystem_HasManifestDestinyAndHumanityAchievements()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        SecretAchievementDefinition? manifest = solar.AchievementById("secret-sol-manifest-destiny");
        SecretAchievementDefinition? humanity = solar.AchievementById("secret-sol-oh-humanity");
        Assert.NotNull(manifest);
        Assert.NotNull(humanity);
        Assert.Equal("Явное предначертание", manifest!.Title);
        Assert.Equal("О человечество!", humanity!.Title);
        Assert.Contains(solar.Rewards, reward => reward.AchievementId == manifest.Id);
        Assert.Contains(solar.Rewards, reward => reward.AchievementId == humanity.Id);
    }

    [Fact]
    public void SolarSystem_AccessNeedsRumorsAndCoordinates()
    {
        SecretAccessRule rule = SecretSystemCatalog.SolarSystem.Access;
        Assert.True(rule.Requires(SecretAccessGateKind.Rumors));
        Assert.True(rule.Requires(SecretAccessGateKind.Coordinates));
        Assert.Equal(3, rule.RequiredRumors);
        Assert.True(rule.AllowCheatFlag);
        Assert.False(rule.OneShot);
    }

    [Fact]
    public void Paradise_HasTemplesGardensGatesAndGuardians()
    {
        SecretSystemDefinition paradise = SecretSystemCatalog.ArchitectParadise;
        Assert.Contains(paradise.Bodies, body => body.Kind == SecretBodyKind.Temple);
        Assert.Contains(paradise.Bodies, body => body.Kind == SecretBodyKind.Garden);
        Assert.Contains(paradise.Bodies, body => body.Kind == SecretBodyKind.Gate);
        Assert.Contains(paradise.Bodies, body => body.Kind == SecretBodyKind.Guardian);
        Assert.Contains(paradise.Ties, tie => tie.Kind == SecretTieKind.Temple);
        Assert.Contains(paradise.Ties, tie => tie.Kind == SecretTieKind.QuietCargo);
        Assert.Contains(paradise.Ties, tie => tie.Kind == SecretTieKind.Sectants);
        Assert.Contains(paradise.Ties, tie => tie.Kind == SecretTieKind.Translators);
        Assert.Contains(paradise.Events, item => item.Kind == SecretEventKind.ArchitectRevelation);
    }

    [Fact]
    public void Paradise_AccessNeedsQuestItemAndRank()
    {
        SecretAccessRule rule = SecretSystemCatalog.ArchitectParadise.Access;
        Assert.True(rule.Requires(SecretAccessGateKind.Quest));
        Assert.True(rule.Requires(SecretAccessGateKind.Item));
        Assert.True(rule.Requires(SecretAccessGateKind.Rank));
        Assert.Equal("quiet-cargo-pilgrimage", rule.RequiredQuestId);
        Assert.Equal("quiet-candle", rule.RequiredItemId);
        Assert.Equal(3, rule.RequiredRank);
        Assert.True(rule.OneShot);
    }

    [Fact]
    public void Placeholders_HaveAccessGatesAndHiddenAddress()
    {
        foreach (SecretSystemDefinition placeholder in SecretSystemCatalog.Placeholders)
        {
            Assert.True(placeholder.IsPlaceholder);
            Assert.True(placeholder.SecretSlot < SecretSystemLocation.MaxSecretSlots);
            Assert.True(placeholder.Access.HasOrdinaryGates, $"Заготовка {placeholder.Id} должна иметь условия входа.");
            Assert.NotEqual(SecretConcealment.None, placeholder.Concealment);
        }
    }
}
