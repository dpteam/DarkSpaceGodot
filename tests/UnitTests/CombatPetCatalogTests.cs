using System;
using System.Collections.Generic;
using DarkSpace.Core.Pets;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CombatPetCatalogTests
{
    [Fact]
    public void Catalog_Definitions_ValidateAndCountsAreStable()
    {
        Assert.Equal(1, PetCatalog.CatalogVersion);
        Assert.Equal(16, PetCatalog.Definitions.Count);
        Assert.Equal(13, PetCatalog.BaseDefinitions.Count);
        Assert.Equal(3, PetCatalog.Definitions.Count - PetCatalog.BaseDefinitions.Count);
        foreach (PetDefinition definition in PetCatalog.Definitions)
        {
            definition.Validate();
            Assert.False(string.IsNullOrWhiteSpace(definition.Key));
            Assert.False(string.IsNullOrWhiteSpace(definition.Name));
            Assert.False(string.IsNullOrWhiteSpace(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.False(string.IsNullOrWhiteSpace(definition.Quirk));
            Assert.InRange(definition.Traits.Count, 1, 3);
            Assert.InRange(definition.Reactions.Count, 2, 4);
            Assert.NotEmpty(definition.Tags);
            Assert.True(definition.BasicAbility.Effects.Count >= 1);
            Assert.False(string.IsNullOrWhiteSpace(definition.BasicAbility.Id));
            if (definition.SpecialAbility is not null)
            {
                Assert.True(definition.Stats.SpecialCooldownSeconds > 0);
                Assert.NotEmpty(definition.SpecialAbility.Effects);
            }
            else
            {
                Assert.Equal(0, definition.Stats.SpecialCooldownSeconds);
            }
        }
    }

    [Fact]
    public void Catalog_KeysAndNamesAreUnique_AndSlugsValid()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        var titles = new HashSet<string>(StringComparer.Ordinal);
        var quirks = new HashSet<string>(StringComparer.Ordinal);
        foreach (PetDefinition definition in PetCatalog.Definitions)
        {
            Assert.True(keys.Add(definition.Key), $"дубликат ключа: {definition.Key}");
            Assert.True(names.Add(definition.Name), $"дубликат имени: {definition.Name}");
            Assert.True(titles.Add(definition.Title), $"дубликат названия: {definition.Title}");
            Assert.True(quirks.Add(definition.Quirk), $"дубликат фишки: {definition.Quirk}");
            Assert.True(PetDefinition.IsSlug(definition.Key), $"не слаг: {definition.Key}");
            Assert.Same(definition, PetCatalog.Find(definition.Key));
            Assert.Same(definition, PetCatalog.Find("  " + definition.Key.ToUpperInvariant() + "  "));
            Assert.Same(definition, PetCatalog.Get(definition.Key));
        }

        Assert.Null(PetCatalog.Find(null));
        Assert.Null(PetCatalog.Find(""));
        Assert.Null(PetCatalog.Find("no-such-pet"));
        Assert.Throws<KeyNotFoundException>(() => PetCatalog.Get("no-such-pet"));
    }

    [Fact]
    public void Catalog_RequiredPresets_HaveExpectedRolesAndAbilities()
    {
        PetDefinition cat = PetCatalog.Get(PetCatalog.DecoyCatId);
        Assert.Equal("Decoy Cat", cat.Name);
        Assert.Equal(PetArchetype.Decoy, cat.Archetype);
        Assert.NotNull(cat.SpecialAbility);
        Assert.True(cat.SpecialAbility!.HasEffectOn(PetEffectTarget.AllHostiles));
        Assert.Contains(cat.SpecialAbility.Effects, effect => effect.Kind == PetEffectKind.Taunt);
        Assert.True(cat.HasTrait(PetTrait.Playful));

        PetDefinition ducky = PetCatalog.Get(PetCatalog.DuckyDinoId);
        Assert.Equal("Ducky Dino", ducky.Name);
        Assert.Equal(PetArchetype.Brawler, ducky.Archetype);
        Assert.Equal(PetSize.Tiny, ducky.Size);
        Assert.Equal("quack", ducky.Appearance.SoundKey);
        Assert.NotNull(ducky.SpecialAbility);
        Assert.Contains(ducky.SpecialAbility!.Effects, effect => effect.Kind == PetEffectKind.Damage);
        Assert.Contains(ducky.SpecialAbility.Effects, effect => effect.Kind == PetEffectKind.Slow);
        Assert.Equal(PetCatalog.DuckyRexId, ducky.EvolutionKey);

        PetDefinition croco = PetCatalog.Get(PetCatalog.CrocoVileId);
        Assert.Equal("Croco Vile", croco.Name);
        Assert.True(croco.HasTrait(PetTrait.Aggressive));
        Assert.True(croco.HasTrait(PetTrait.Grumpy));
        Assert.NotNull(croco.SpecialAbility);
        Assert.Contains(croco.SpecialAbility!.Effects, effect => effect.Kind == PetEffectKind.Damage);
        Assert.Contains(croco.SpecialAbility.Effects, effect => effect.Kind == PetEffectKind.Fear);

        PetDefinition capybara = PetCatalog.Get(PetCatalog.NapCapybaraId);
        Assert.False(capybara.HasSpecial);
        Assert.Null(capybara.SpecialAbility);
        Assert.True(capybara.HasTag("noncombat"));
        Assert.True(capybara.HasTrait(PetTrait.Gluttonous));
    }

    [Fact]
    public void Catalog_CoversArchetypesRaritiesTraitsAndEffectKinds()
    {
        var archetypes = new HashSet<PetArchetype>();
        var rarities = new HashSet<PetRarity>();
        var traits = new HashSet<PetTrait>();
        var effects = new HashSet<PetEffectKind>();
        foreach (PetDefinition definition in PetCatalog.BaseDefinitions)
        {
            archetypes.Add(definition.Archetype);
            rarities.Add(definition.Rarity);
        }

        foreach (PetDefinition definition in PetCatalog.Definitions)
        {
            foreach (PetTrait trait in definition.Traits)
            {
                traits.Add(trait);
            }

            foreach (PetAbilityEffectDefinition effect in definition.BasicAbility.Effects)
            {
                effects.Add(effect.Kind);
            }

            if (definition.SpecialAbility is not null)
            {
                foreach (PetAbilityEffectDefinition effect in definition.SpecialAbility.Effects)
                {
                    effects.Add(effect.Kind);
                }
            }
        }

        foreach (PetArchetype value in Enum.GetValues<PetArchetype>())
        {
            Assert.Contains(value, archetypes);
        }

        foreach (PetRarity value in Enum.GetValues<PetRarity>())
        {
            Assert.Contains(value, rarities);
        }

        foreach (PetTrait value in Enum.GetValues<PetTrait>())
        {
            Assert.Contains(value, traits);
        }

        foreach (PetEffectKind value in Enum.GetValues<PetEffectKind>())
        {
            Assert.Contains(value, effects);
        }
    }

    [Fact]
    public void Catalog_StatsAppearanceAndNamesAreSane()
    {
        foreach (PetDefinition definition in PetCatalog.Definitions)
        {
            PetStats stats = definition.Stats;
            Assert.True(stats.MaxHealth > 0);
            Assert.True(stats.Damage > 0);
            Assert.True(stats.MoveSpeed > 0);
            Assert.True(stats.AttackRange > 0);
            Assert.InRange(stats.Armor, 0.0, PetStats.MaxArmor);
            Assert.True(stats.AttackCooldownSeconds > 0);
            Assert.True(stats.SpecialCooldownSeconds >= 0);
            Assert.True(stats.AggroRange > 0);

            PetAppearance appearance = definition.Appearance;
            Assert.True(PetAppearance.IsHexColor(appearance.PrimaryHex));
            Assert.True(PetAppearance.IsHexColor(appearance.SecondaryHex));
            Assert.True(PetAppearance.IsHexColor(appearance.AccentHex));
            Assert.True(appearance.HeightMeters > 0);
            Assert.True(appearance.LengthMeters > 0);
            Assert.True(appearance.WidthMeters > 0);
            Assert.InRange(appearance.LegCount, 0, 12);
            Assert.InRange(appearance.SpikeCount, 0, 32);
            Assert.False(string.IsNullOrWhiteSpace(appearance.BodyKind));
            Assert.False(string.IsNullOrWhiteSpace(appearance.SoundKey));

            Assert.Contains(definition.BasicAbility.Effects, effect =>
                effect.Kind == PetEffectKind.Damage && effect.Target == PetEffectTarget.Hostile);
        }

        Assert.False(PetAppearance.IsHexColor(null));
        Assert.False(PetAppearance.IsHexColor("123456"));
        Assert.False(PetAppearance.IsHexColor("#12345"));
        Assert.False(PetAppearance.IsHexColor("#GGGGGG"));
        Assert.True(PetAppearance.IsHexColor("#a0b1c2"));
    }

    [Fact]
    public void Catalog_EvolutionChainsResolve()
    {
        AssertEvolution(PetCatalog.DuckyDinoId, PetCatalog.DuckyRexId);
        AssertEvolution(PetCatalog.VoidPupId, PetCatalog.VoidHoundId);
        AssertEvolution(PetCatalog.MossTortoiseId, PetCatalog.MossElderId);

        Assert.Null(PetCatalog.Get(PetCatalog.DecoyCatId).EvolutionKey);
        Assert.Null(PetCatalog.Get(PetCatalog.NapCapybaraId).EvolutionKey);
        foreach (PetDefinition definition in PetCatalog.BaseDefinitions)
        {
            Assert.False(definition.IsEvolutionForm);
            Assert.Null(definition.EvolvesFrom);
        }

        foreach (PetDefinition definition in PetCatalog.Definitions)
        {
            if (definition.IsEvolutionForm)
            {
                Assert.NotNull(definition.EvolvesFrom);
                Assert.Null(definition.EvolutionKey);
                Assert.DoesNotContain(definition, PetCatalog.BaseDefinitions, ReferenceEqualityComparer.Instance);
            }
        }
    }

    [Fact]
    public void Catalog_SourcesAndNamePool_Valid()
    {
        Assert.Equal(5, PetCatalog.SourceDefinitions.Count);
        Assert.Equal(5, Enum.GetValues<PetSourceKind>().Length);
        foreach (PetSourceKind kind in Enum.GetValues<PetSourceKind>())
        {
            PetSourceDefinition source = PetCatalog.GetSource(kind);
            Assert.Equal(kind, source.Kind);
            source.Validate();
            Assert.Equal(4, source.RarityWeights.Count);
            Assert.True(source.WeightOf(PetRarity.Common) > 0);
            Assert.False(string.IsNullOrWhiteSpace(source.Title));
            Assert.False(string.IsNullOrWhiteSpace(source.Description));
        }

        Assert.True(PetCatalog.GetSource(PetSourceKind.StationPurchase).CanBuy);
        Assert.False(PetCatalog.GetSource(PetSourceKind.Egg).CanBuy);
        Assert.False(PetCatalog.GetSource(PetSourceKind.StrayFind).CanBuy);
        Assert.False(PetCatalog.GetSource(PetSourceKind.MissionReward).CanBuy);
        Assert.False(PetCatalog.GetSource(PetSourceKind.Rescue).CanBuy);

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (string name in PetCatalog.PetNames)
        {
            Assert.False(string.IsNullOrWhiteSpace(name));
            Assert.True(names.Add(name), $"дубликат имени в пуле: {name}");
        }

        Assert.True(PetCatalog.PetNames.Count >= 16);
    }

    [Fact]
    public void Catalog_InvalidDefinition_FailsValidation()
    {
        PetDefinition valid = PetCatalog.Get(PetCatalog.DuckyDinoId);
        var bad = new PetDefinition(
            "Bad Key",
            "Bad",
            "Плохой",
            "Описание",
            PetArchetype.Brawler,
            PetRarity.Common,
            PetSize.Tiny,
            valid.Appearance,
            valid.Stats,
            valid.BasicAbility,
            valid.SpecialAbility,
            valid.Traits,
            valid.Tags,
            "фишка",
            valid.Reactions);
        Assert.Throws<InvalidOperationException>(() => bad.Validate());

        var badStats = new PetStats(MaxHealth: 0, 5, 4, 1, 0, 1, 1, 5);
        Assert.Throws<InvalidOperationException>(() => badStats.Validate());
        var badArmor = new PetStats(10, 5, 4, 1, 0.99, 1, 1, 5);
        Assert.Throws<InvalidOperationException>(() => badArmor.Validate());
        var badAbility = new PetAbilityDefinition("x", "X", "Y", 1, 0);
        Assert.Throws<InvalidOperationException>(() => badAbility.Validate("тест"));
        var badEffect = new PetAbilityEffectDefinition(PetEffectKind.Slow, PetEffectTarget.Hostile, 1.5, 2);
        Assert.Throws<InvalidOperationException>(() => badEffect.Validate("тест"));
    }

    private static void AssertEvolution(string baseKey, string evolvedKey)
    {
        PetDefinition baseDef = PetCatalog.Get(baseKey);
        PetDefinition evolvedDef = PetCatalog.Get(evolvedKey);
        Assert.Equal(evolvedKey, baseDef.EvolutionKey);
        Assert.Equal(baseKey, evolvedDef.EvolvesFrom);
        Assert.InRange(baseDef.EvolutionLevel, 2, PetProgression.MaxLevel);
        Assert.Null(evolvedDef.EvolutionKey);
        Assert.Contains(baseDef, PetCatalog.BaseDefinitions, ReferenceEqualityComparer.Instance);
        Assert.DoesNotContain(evolvedDef, PetCatalog.BaseDefinitions, ReferenceEqualityComparer.Instance);
    }

    private sealed class ReferenceEqualityComparer : IEqualityComparer<PetDefinition>
    {
        public static ReferenceEqualityComparer Instance { get; } = new();

        public bool Equals(PetDefinition? x, PetDefinition? y) => ReferenceEquals(x, y);

        public int GetHashCode(PetDefinition obj) => 0;
    }
}
