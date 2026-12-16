using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Alchemy;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты генератора процедурных ресурсов и генератора имён.</summary>
public sealed class AlchemyResourceTests
{
    private const ulong World = AlchemyTestKit.WorldSeed;

    [Fact]
    public void Generator_SameSeedTwice_IsIdentical()
    {
        for (ulong seed = 0; seed < 24; seed++)
        {
            ProceduralResource first = ProceduralResourceGenerator.Generate(World, seed);
            ProceduralResource second = ProceduralResourceGenerator.Generate(World, seed);
            Assert.Equal(AlchemyTestKit.FormatResource(first), AlchemyTestKit.FormatResource(second));
        }
    }

    [Fact]
    public void Generator_DifferentSeedsGiveDifferentIdentities()
    {
        var ids = new HashSet<ulong>();
        var slugs = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 0; seed < 64; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            Assert.True(ids.Add(resource.Id), $"Дублирующийся id ресурса для сида {seed}.");
            Assert.True(slugs.Add(resource.Slug), $"Дублирующийся slug ресурса для сида {seed}.");
        }

        Assert.Equal(64, ids.Count);
    }

    [Fact]
    public void Generator_UsesTwoOrThreeDistinctElements()
    {
        for (ulong seed = 0; seed < 80; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            Assert.InRange(resource.Elements.Count, AlchemyLimits.MinElements, AlchemyLimits.MaxElements);
            var seen = new HashSet<AlchemyElement>();
            foreach (AlchemyElement element in resource.Elements)
            {
                Assert.True(seen.Add(element), "Стихии ресурса не должны повторяться.");
                Assert.NotNull(ElementCatalog.Find(element));
            }

            Assert.Equal(resource.Elements[0], resource.PrimaryElement);
            Assert.Equal(resource.Elements[1], resource.SecondaryElement);
            Assert.Equal(resource.Elements.Count > 2, resource.HasTertiaryElement);
        }
    }

    [Fact]
    public void Generator_AllOriginsProduceValidResources()
    {
        foreach (AlchemyOrigin origin in Enum.GetValues<AlchemyOrigin>())
        {
            var options = new AlchemyGenerationOptions { Origin = origin, Biome = PlanetType.Rocky };
            for (ulong seed = 0; seed < 32; seed++)
            {
                ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed, options);
                AssertValidResource(resource);
                Assert.Equal(origin, resource.Origin);
            }
        }
    }

    [Fact]
    public void OriginProfiles_WeightsAndFieldsAreValid()
    {
        int count = 0;
        foreach (AlchemyOrigin origin in Enum.GetValues<AlchemyOrigin>())
        {
            AlchemyOriginProfile profile = AlchemyResourceCatalog.GetProfile(origin);
            count++;
            Assert.Equal(origin, profile.Origin);
            Assert.False(string.IsNullOrWhiteSpace(profile.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(profile.OriginDetail));
            Assert.Equal(AlchemyResourceCatalog.RarityWeightTotal, Sum(profile.RarityWeights));
            Assert.NotEmpty(profile.PreferredElements);
            Assert.NotEmpty(profile.PreferredSchools);
            Assert.True(profile.ValueMultiplier >= 1.0);
        }

        Assert.Equal(6, count);
        Assert.Throws<AlchemyException>(() => AlchemyResourceCatalog.GetProfile((AlchemyOrigin)99));
    }

    [Fact]
    public void Generator_ThreeElementResourcesOccurAndAreRarer()
    {
        IReadOnlyList<ProceduralResource> batch =
            ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Planet, null, 400);
        int two = 0;
        int three = 0;
        foreach (ProceduralResource resource in batch)
        {
            if (resource.Elements.Count == 2)
            {
                two++;
            }
            else if (resource.Elements.Count == 3)
            {
                three++;
            }
        }

        Assert.True(two > 0);
        Assert.True(three > 0);
        Assert.True(two > three, "Двухстихийные ресурсы должны встречаться чаще трёхстихийных.");
    }

    [Fact]
    public void Generator_RuinsAndArtifactPreferTheirElements()
    {
        IReadOnlyList<ProceduralResource> ruins =
            ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Ruins, null, 120);
        int ruinsHits = 0;
        foreach (ProceduralResource resource in ruins)
        {
            if (ContainsAny(resource, AlchemyElement.Time, AlchemyElement.Void, AlchemyElement.Metal, AlchemyElement.Earth))
            {
                ruinsHits++;
            }
        }

        Assert.True(ruinsHits > 72, $"Руины должны тяготеть к времени/пустоте/металлу: {ruinsHits}/120.");

        IReadOnlyList<ProceduralResource> artifacts =
            ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Artifact, null, 120);
        int artifactHits = 0;
        foreach (ProceduralResource resource in artifacts)
        {
            if (ContainsAny(resource, AlchemyElement.Aether, AlchemyElement.Light, AlchemyElement.Time, AlchemyElement.Void))
            {
                artifactHits++;
            }
        }

        Assert.True(artifactHits > 72, $"Артефакты должны тяготеть к эфиру/свету/времени: {artifactHits}/120.");
    }

    [Fact]
    public void Generator_BiomeInfluencesElements()
    {
        var volcanic = new AlchemyGenerationOptions { Origin = AlchemyOrigin.Biome, Biome = PlanetType.Volcanic };
        IReadOnlyList<ProceduralResource> hot = ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Biome, PlanetType.Volcanic, 120);
        int hotHits = 0;
        foreach (ProceduralResource resource in hot)
        {
            if (ContainsAny(resource, AlchemyElement.Fire, AlchemyElement.Earth))
            {
                hotHits++;
            }
        }

        Assert.True(hotHits > 72, $"Вулканический биом должен тяготеть к огню и земле: {hotHits}/120.");
        Assert.Equal(PlanetType.Volcanic, volcanic.Biome);

        IReadOnlyList<ProceduralResource> cold = ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Biome, PlanetType.Ice, 120);
        int coldHits = 0;
        foreach (ProceduralResource resource in cold)
        {
            if (ContainsAny(resource, AlchemyElement.Ice, AlchemyElement.Water))
            {
                coldHits++;
            }
        }

        Assert.True(coldHits > 72, $"Ледяной биом должен тяготеть ко льду и воде: {coldHits}/120.");
    }

    [Fact]
    public void Generator_OriginDetailReflectsBiome()
    {
        var withBiome = new AlchemyGenerationOptions { Origin = AlchemyOrigin.Biome, Biome = PlanetType.Volcanic };
        ProceduralResource resource = ProceduralResourceGenerator.Generate(World, 5, withBiome);
        Assert.Contains("Вулканический мир", resource.OriginDetail, StringComparison.Ordinal);
        Assert.Contains(" · ", resource.OriginDetail, StringComparison.Ordinal);

        var withoutBiome = new AlchemyGenerationOptions { Origin = AlchemyOrigin.DeepSpace };
        ProceduralResource deep = ProceduralResourceGenerator.Generate(World, 5, withoutBiome);
        Assert.DoesNotContain(" · ", deep.OriginDetail, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(deep.OriginDetail));
    }

    [Fact]
    public void Generator_RarityDistribution_IsTieredByProfile()
    {
        IReadOnlyList<ProceduralResource> batch =
            ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Planet, null, 1_000);
        var counts = new Dictionary<AlchemyRarity, int>();
        foreach (ProceduralResource resource in batch)
        {
            counts[resource.Rarity] = counts.TryGetValue(resource.Rarity, out int current) ? current + 1 : 1;
        }

        Assert.True(Get(counts, AlchemyRarity.Common) > Get(counts, AlchemyRarity.Uncommon));
        Assert.True(Get(counts, AlchemyRarity.Uncommon) > Get(counts, AlchemyRarity.Rare));
        Assert.True(Get(counts, AlchemyRarity.Rare) > Get(counts, AlchemyRarity.Legendary));
        Assert.True(Get(counts, AlchemyRarity.Common) > Get(counts, AlchemyRarity.Legendary));
    }

    [Fact]
    public void Generator_ValueAndEffectsGrowWithRarity()
    {
        IReadOnlyList<ProceduralResource> batch =
            ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Artifact, null, 1_024);
        double commonValue = 0.0;
        double rareValue = 0.0;
        double legendaryValue = 0.0;
        double commonEffects = 0.0;
        double legendaryEffects = 0.0;
        int common = 0;
        int rare = 0;
        int legendary = 0;
        foreach (ProceduralResource resource in batch)
        {
            switch (resource.Rarity)
            {
                case AlchemyRarity.Common:
                    commonValue += resource.UnitValue;
                    commonEffects += resource.Effects.Count;
                    common++;
                    break;
                case AlchemyRarity.Rare:
                    rareValue += resource.UnitValue;
                    rare++;
                    break;
                case AlchemyRarity.Legendary:
                    legendaryValue += resource.UnitValue;
                    legendaryEffects += resource.Effects.Count;
                    legendary++;
                    break;
            }
        }

        Assert.True(common > 0 && rare > 0 && legendary > 0);
        Assert.True(commonValue / common < rareValue / rare);
        Assert.True(rareValue / rare < legendaryValue / legendary);
        Assert.True(legendaryEffects / legendary > commonEffects / common);
    }

    [Fact]
    public void Generator_ForcedOptionsAreRespected()
    {
        var options = new AlchemyGenerationOptions
        {
            Origin = AlchemyOrigin.Laboratory,
            ElementCount = 3,
            ForcedRarity = AlchemyRarity.Legendary,
            ForcedSchool = AlchemySchool.Resonance,
        };
        for (ulong seed = 0; seed < 20; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed, options);
            Assert.Equal(AlchemyRarity.Legendary, resource.Rarity);
            Assert.Equal(AlchemySchool.Resonance, resource.School);
            Assert.Equal(3, resource.Elements.Count);
            AssertValidResource(resource);
        }
    }

    [Fact]
    public void Generator_InvalidOptionsThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProceduralResourceGenerator.Generate(
            World,
            0,
            new AlchemyGenerationOptions { ElementCount = 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProceduralResourceGenerator.Generate(
            World,
            0,
            new AlchemyGenerationOptions { ElementCount = 4 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProceduralResourceGenerator.Generate(
            World,
            0,
            new AlchemyGenerationOptions { Origin = (AlchemyOrigin)42 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProceduralResourceGenerator.Generate(
            World,
            0,
            new AlchemyGenerationOptions { Biome = (PlanetType)42 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProceduralResourceGenerator.GenerateBatch(
            World,
            AlchemyOrigin.Planet,
            null,
            -1));
    }

    [Fact]
    public void Generator_CompatibilityDataMatchesInventoryCatalog()
    {
        IReadOnlyList<ProceduralResource> batch =
            ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Planet, PlanetType.Rocky, 120);
        foreach (ProceduralResource resource in batch)
        {
            Assert.Equal(InventoryItemKind.Resource, resource.InventoryKind);
            Assert.Equal(AlchemyLimits.DefaultStack, resource.StackLimit);
            Assert.InRange(resource.UnitWeightKg, AlchemyLimits.MinUnitWeightKg, AlchemyLimits.MaxUnitWeightKg);
            if (resource.CompatibleItemId != 0)
            {
                Assert.True(ItemDefs.TryGet(resource.CompatibleItemId, out ItemDef? definition));
                Assert.NotNull(definition);
            }
        }
    }

    [Fact]
    public void Generator_EffectsComeFromSchoolAndElementPool()
    {
        foreach (AlchemySchool school in Enum.GetValues<AlchemySchool>())
        {
            var options = new AlchemyGenerationOptions { ForcedSchool = school };
            for (ulong seed = 0; seed < 20; seed++)
            {
                ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed, options);
                IReadOnlyList<AlchemyEffectDefinition> pool =
                    AlchemyResourceCatalog.EffectsFor(school, resource.ResultElement);
                foreach (AlchemyEffect effect in resource.Effects)
                {
                    bool inPool = false;
                    for (int i = 0; i < pool.Count; i++)
                    {
                        if (pool[i].Kind == effect.Kind)
                        {
                            inPool = true;
                            break;
                        }
                    }

                    Assert.True(inPool, $"Эффект {effect.Kind} не из пула школы {school}.");
                }
            }
        }
    }

    [Fact]
    public void Generator_TagsIncludeElementTags()
    {
        for (ulong seed = 0; seed < 60; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            foreach (AlchemyElement element in resource.Elements)
            {
                ElementTag tags = ElementCatalog.Get(element).Tags;
                Assert.True((resource.Tags & tags) == tags, "Теги ресурса должны включать теги всех стихий.");
            }
        }
    }

    [Fact]
    public void Generator_SnapshotRoundTripPreservesFields()
    {
        for (ulong seed = 0; seed < 32; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            AlchemyResourceSnapshot snapshot = resource.ToSnapshot();
            Assert.Equal(AlchemyTestKit.FormatResource(resource), AlchemyTestKit.FormatResource(snapshot.ToResource()));
            Assert.Equal(resource.Elements, snapshot.ToResource().Elements);
        }
    }

    [Fact]
    public void Generator_BatchIsDeterministic()
    {
        IReadOnlyList<ProceduralResource> first =
            ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Ruins, PlanetType.Toxic, 40);
        IReadOnlyList<ProceduralResource> second =
            ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Ruins, PlanetType.Toxic, 40);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(AlchemyTestKit.FormatResource(first[i]), AlchemyTestKit.FormatResource(second[i]));
        }

        Assert.Empty(ProceduralResourceGenerator.GenerateBatch(World, AlchemyOrigin.Planet, null, 0));
    }

    [Fact]
    public void Generator_EffectMagnitudeAggregatesKinds()
    {
        for (ulong seed = 0; seed < 40; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            foreach (AlchemyEffectKind kind in Enum.GetValues<AlchemyEffectKind>())
            {
                double expected = 0.0;
                foreach (AlchemyEffect effect in resource.Effects)
                {
                    if (effect.Kind == kind)
                    {
                        expected += effect.Magnitude01;
                    }
                }

                Assert.Equal(Math.Clamp(expected, 0.0, 1.0), resource.EffectMagnitude(kind), 6);
            }
        }
    }

    [Fact]
    public void Names_SameSeedIsRepeatable()
    {
        string first = AlchemyNameGenerator.Generate(987654321UL, AlchemyElement.Fire, AlchemyElement.Void, AlchemyForm.Essence);
        string second = AlchemyNameGenerator.Generate(987654321UL, AlchemyElement.Fire, AlchemyElement.Void, AlchemyForm.Essence);
        Assert.Equal(first, second);
        Assert.True(AlchemyTestKit.IsValidRussianName(first));
    }

    [Fact]
    public void Names_DifferentSeedsProduceDifferentNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 0; seed < 96; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            names.Add(resource.Name);
        }

        Assert.True(names.Count >= 70, $"Ожидалось разнообразие имён, получено {names.Count} из 96.");
        ProceduralResource first = ProceduralResourceGenerator.Generate(World, 1);
        ProceduralResource second = ProceduralResourceGenerator.Generate(World, 2);
        Assert.NotEqual(first.Name + first.Slug, second.Name + second.Slug);
    }

    [Fact]
    public void Names_AllElementsAndFormsProduceValidNames()
    {
        ulong seed = 1;
        foreach (AlchemyElement primary in Enum.GetValues<AlchemyElement>())
        {
            foreach (AlchemyElement secondary in Enum.GetValues<AlchemyElement>())
            {
                foreach (AlchemyForm form in Enum.GetValues<AlchemyForm>())
                {
                    string name = AlchemyNameGenerator.Generate(seed++, primary, secondary, form);
                    Assert.True(AlchemyTestKit.IsValidRussianName(name), $"Некорректное имя: «{name}».");
                    Assert.InRange(name.Length, AlchemyLimits.MinNameLength, AlchemyLimits.MaxNameLength);
                }
            }
        }
    }

    [Fact]
    public void Names_CoverAdjectiveCompoundAndGenitivePatterns()
    {
        bool adjective = false;
        bool compound = false;
        bool genitive = false;
        for (ulong seed = 0; seed < 200 && !(adjective && compound && genitive); seed++)
        {
            string name = AlchemyNameGenerator.Generate(seed, AlchemyElement.Fire, AlchemyElement.Void, AlchemyForm.Crystal);
            if (name.Contains(' ', StringComparison.Ordinal))
            {
                if (name.EndsWith("Пустоты", StringComparison.Ordinal))
                {
                    genitive = true;
                }
                else
                {
                    adjective = true;
                }
            }
            else
            {
                compound = true;
            }
        }

        Assert.True(adjective, "Не найден шаблон «прилагательное + существительное».");
        Assert.True(compound, "Не найден шаблон слитного сложения.");
        Assert.True(genitive, "Не найден шаблон «существительное + родительный падеж».");
    }

    [Fact]
    public void Names_AreCultureInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string german = AlchemyNameGenerator.Generate(4242UL, AlchemyElement.Ice, AlchemyElement.Metal, AlchemyForm.Ingot);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string russian = AlchemyNameGenerator.Generate(4242UL, AlchemyElement.Ice, AlchemyElement.Metal, AlchemyForm.Ingot);
            Assert.Equal(german, russian);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Names_InvalidArgumentsThrowTypedError()
    {
        AlchemyException elementError = Assert.Throws<AlchemyException>(() =>
            AlchemyNameGenerator.Generate(1, (AlchemyElement)99, AlchemyElement.Fire, AlchemyForm.Crystal));
        Assert.Equal(AlchemyErrorCode.UnknownElement, elementError.Code);
        AlchemyException formError = Assert.Throws<AlchemyException>(() =>
            AlchemyNameGenerator.Generate(1, AlchemyElement.Fire, AlchemyElement.Void, (AlchemyForm)99));
        Assert.Equal(AlchemyErrorCode.InvalidInput, formError.Code);
    }

    private static void AssertValidResource(ProceduralResource resource)
    {
        Assert.False(string.IsNullOrWhiteSpace(resource.Name));
        Assert.True(AlchemyTestKit.IsValidRussianName(resource.Name), $"Некорректное имя: «{resource.Name}».");
        Assert.InRange(resource.Name.Length, AlchemyLimits.MinNameLength, AlchemyLimits.MaxNameLength);
        Assert.InRange(resource.Elements.Count, AlchemyLimits.MinElements, AlchemyLimits.MaxElements);

        string expectedSlug = ProceduralResourceGenerator.CreateSlug(resource.Elements, resource.Id);
        Assert.Equal(expectedSlug, resource.Slug);
        Assert.StartsWith("alchemy-", resource.Slug, StringComparison.Ordinal);
        Assert.InRange(resource.Slug.Length, 1, AlchemyLimits.MaxSlugLength);
        foreach (char c in resource.Slug)
        {
            Assert.True(AlchemyTestKit.IsValidSlugChar(c));
        }

        ElementCombination combination = ElementCatalog.GetCombination(resource.Elements[0], resource.Elements[1])!;
        Assert.Equal(combination.Result, resource.ResultElement);

        Assert.NotEqual(ElementTag.None, resource.Tags);
        Assert.True(((int)resource.Tags & ~AlchemyLimits.AllTagsMask) == 0);
        Assert.InRange(resource.Effects.Count, 1, AlchemyLimits.MaxEffects);
        var kinds = new HashSet<AlchemyEffectKind>();
        foreach (AlchemyEffect effect in resource.Effects)
        {
            Assert.NotEqual(AlchemyEffectKind.None, effect.Kind);
            Assert.True(kinds.Add(effect.Kind), "Эффекты ресурса не должны повторяться.");
            Assert.InRange(effect.Magnitude01, 0.0, 1.0);
            Assert.False(string.IsNullOrWhiteSpace(effect.Text));
        }

        Assert.InRange(resource.UnitValue, AlchemyLimits.MinUnitValue, AlchemyLimits.MaxUnitValue);
        Assert.InRange(resource.DensityKgPerM3, AlchemyLimits.MinDensityKgPerM3, AlchemyLimits.MaxDensityKgPerM3);
        Assert.InRange(resource.Stability01, 0.0, 1.0);
        Assert.InRange(resource.Potency01, 0.0, 1.0);
        Assert.InRange(resource.Purity01, 0.0, 1.0);
        Assert.Equal(7, resource.HexColor.Length);
        Assert.Equal('#', resource.HexColor[0]);
        Assert.False(string.IsNullOrWhiteSpace(resource.OriginDetail));
        Assert.False(string.IsNullOrWhiteSpace(resource.Description));
        Assert.InRange(resource.OriginDetail.Length, 1, AlchemyLimits.MaxOriginDetailLength);
        Assert.InRange(resource.Description.Length, 1, AlchemyLimits.MaxDescriptionLength);
    }

    private static bool ContainsAny(ProceduralResource resource, params AlchemyElement[] elements)
    {
        foreach (AlchemyElement element in elements)
        {
            for (int i = 0; i < resource.Elements.Count; i++)
            {
                if (resource.Elements[i] == element)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int Sum(int[] values)
    {
        int total = 0;
        foreach (int value in values)
        {
            total += value;
        }

        return total;
    }

    private static int Get(Dictionary<AlchemyRarity, int> counts, AlchemyRarity rarity)
        => counts.TryGetValue(rarity, out int value) ? value : 0;
}